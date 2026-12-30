using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Blackjack21.Config;
using Blackjack21.Models;

namespace Blackjack21.Systems;

public sealed class LanNetwork : IDisposable
{
    private readonly ConcurrentQueue<LanCmd> _cmdQueue = new();
    private readonly ConcurrentQueue<LanSnapshot> _snapQueue = new();
    private readonly ConcurrentDictionary<string, LanDiscoveredHost> _discovered = new();
    private readonly object _writeLock = new();

    private CancellationTokenSource? _cts;
    private TcpListener? _listener;
    private TcpClient? _client;
    private StreamWriter? _writer;
    private UdpClient? _udpBeacon;
    private UdpClient? _udpListen;

    private string _hostName = "Host";
    private volatile bool _isConnected;
    private volatile bool _connecting;
    private volatile string _status = "";

    public LanRole Role { get; private set; } = LanRole.None;
    public bool IsConnected => _isConnected;
    public bool IsConnecting => _connecting;
    public string StatusText => _status;
    public bool PeerJustDisconnected { get; private set; }

    public IReadOnlyList<LanDiscoveredHost> GetDiscoveredHosts()
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-6);
        foreach (var kv in _discovered)
        {
            if (kv.Value.LastSeenUtc < cutoff)
                _discovered.TryRemove(kv.Key, out _);
        }
        return _discovered.Values.OrderBy(h => h.Name).ToList();
    }

    public static List<string> GetLocalIPv4s()
    {
        var ips = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string s = ua.Address.ToString();
                    if (!s.StartsWith("169.254.") && !ips.Contains(s))
                        ips.Add(s);
                }
            }
        }
        catch { }

        if (ips.Count == 0) ips.Add("127.0.0.1");
        return ips;
    }

    public void StartDiscoveryListener()
    {
        StopDiscoveryListener();
        try
        {
            var udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, GameConfig.LanUdpPort));
            _udpListen = udp;

            Task.Run(async () =>
            {
                while (_udpListen == udp)
                {
                    try
                    {
                        var res = await udp.ReceiveAsync();
                        string msg = Encoding.UTF8.GetString(res.Buffer);
                        if (!msg.StartsWith("BJ21|", StringComparison.Ordinal)) continue;
                        var parts = msg.Split('|');
                        if (parts.Length < 3) continue;
                        int port = int.TryParse(parts[2], out int p) ? p : GameConfig.LanTcpPort;
                        string ip = res.RemoteEndPoint.Address.ToString();
                        _discovered[ip] = new LanDiscoveredHost
                        {
                            Ip = ip,
                            Name = string.IsNullOrWhiteSpace(parts[1]) ? "Host" : parts[1],
                            Port = port,
                            LastSeenUtc = DateTime.UtcNow
                        };
                    }
                    catch
                    {
                        break;
                    }
                }
            });
        }
        catch
        {
            // Se outra instancia no mesmo PC ja escuta 7778, cliente ainda conecta por IP
        }
    }

    public void StopDiscoveryListener()
    {
        var u = _udpListen;
        _udpListen = null;
        try { u?.Close(); u?.Dispose(); } catch { }
    }

    public void StartHost(string hostName)
    {
        Disconnect();
        _hostName = string.IsNullOrWhiteSpace(hostName) ? "Host" : hostName.Trim();
        Role = LanRole.Host;
        _isConnected = false;
        _connecting = true;
        PeerJustDisconnected = false;
        _status = LanLoc.LobbyWaitingClient;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        try
        {
            _listener = new TcpListener(IPAddress.Any, GameConfig.LanTcpPort);
            _listener.Start(2);
        }
        catch (Exception ex)
        {
            _status = LanLoc.LobbyConnectError(ex.Message);
            Role = LanRole.None;
            _connecting = false;
            return;
        }

        // Beacon UDP para o Cliente descobrir automaticamente na rede local
        Task.Run(async () =>
        {
            try
            {
                _udpBeacon = new UdpClient { EnableBroadcast = true };
                var ep = new IPEndPoint(IPAddress.Broadcast, GameConfig.LanUdpPort);
                while (!token.IsCancellationRequested && !_isConnected)
                {
                    byte[] data = Encoding.UTF8.GetBytes($"BJ21|{_hostName.Replace('|', ' ')}|{GameConfig.LanTcpPort}");
                    try { await _udpBeacon.SendAsync(data, data.Length, ep); } catch { }
                    await Task.Delay(1000, token);
                }
            }
            catch { }
        }, token);

        // Aceita 1 cliente TCP
        Task.Run(async () =>
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var tcp = await _listener.AcceptTcpClientAsync(token);
                    tcp.NoDelay = true;
                    lock (_writeLock)
                    {
                        _client = tcp;
                        _writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                    }
                    _isConnected = true;
                    _connecting = false;
                    _status = "OK";
                    await ReadLoopAsync(tcp, isHost: true, token);
                    break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    _status = LanLoc.LobbyConnectError(ex.Message);
            }
            finally
            {
                if (!token.IsCancellationRequested && _isConnected)
                {
                    _isConnected = false;
                    PeerJustDisconnected = true;
                    _status = LanLoc.LobbyDisconnected;
                }
                _connecting = false;
            }
        }, token);
    }

    public void StartClient(string ip, string playerName)
    {
        Disconnect();
        Role = LanRole.Client;
        _isConnected = false;
        _connecting = true;
        PeerJustDisconnected = false;
        _status = LanLoc.LobbyConnecting;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        string cleanIp = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
        string cleanName = string.IsNullOrWhiteSpace(playerName) ? "P2" : playerName.Trim();

        Task.Run(async () =>
        {
            try
            {
                var tcp = new TcpClient { NoDelay = true };
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
                await tcp.ConnectAsync(cleanIp, GameConfig.LanTcpPort, timeoutCts.Token);

                lock (_writeLock)
                {
                    _client = tcp;
                    _writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                }

                _isConnected = true;
                _connecting = false;
                _status = "OK";

                SendCommand(new LanCmd { Action = "join", Text = cleanName });
                await ReadLoopAsync(tcp, isHost: false, token);
            }
            catch (OperationCanceledException)
            {
                if (!token.IsCancellationRequested)
                    _status = LanLoc.LobbyConnectError("timeout");
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    _status = LanLoc.LobbyConnectError(ex.Message);
            }
            finally
            {
                if (!token.IsCancellationRequested && _isConnected)
                    PeerJustDisconnected = true;
                _isConnected = false;
                _connecting = false;
            }
        }, token);
    }

    public void SendSnapshot(LanSnapshot snap)
    {
        if (Role != LanRole.Host || !_isConnected) return;
        SendJsonLine(JsonSerializer.Serialize(snap));
    }

    public void SendCommand(LanCmd cmd)
    {
        if (Role != LanRole.Client || !_isConnected) return;
        SendJsonLine(JsonSerializer.Serialize(cmd));
    }

    public bool TryDequeueCommand(out LanCmd cmd) => _cmdQueue.TryDequeue(out cmd!);
    public bool TryDequeueSnapshot(out LanSnapshot snap) => _snapQueue.TryDequeue(out snap!);

    public void ClearDisconnectFlag() => PeerJustDisconnected = false;

    private void SendJsonLine(string line)
    {
        try
        {
            lock (_writeLock)
            {
                _writer?.WriteLine(line);
            }
        }
        catch
        {
            if (_isConnected)
            {
                _isConnected = false;
                PeerJustDisconnected = true;
            }
        }
    }

    private async Task ReadLoopAsync(TcpClient tcp, bool isHost, CancellationToken token)
    {
        using var reader = new StreamReader(tcp.GetStream(), Encoding.UTF8);
        while (!token.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(token);
            if (line is null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                if (isHost)
                {
                    var cmd = JsonSerializer.Deserialize<LanCmd>(line);
                    if (cmd is not null) _cmdQueue.Enqueue(cmd);
                }
                else
                {
                    var snap = JsonSerializer.Deserialize<LanSnapshot>(line);
                    if (snap is not null) _snapQueue.Enqueue(snap);
                }
            }
            catch
            {
                // ignora linha malformada
            }
        }
    }

    public void Disconnect()
    {
        try { _cts?.Cancel(); } catch { }
        _cts?.Dispose();
        _cts = null;

        lock (_writeLock)
        {
            try { _writer?.Dispose(); } catch { }
            _writer = null;
            try { _client?.Close(); _client?.Dispose(); } catch { }
            _client = null;
        }

        try { _listener?.Stop(); } catch { }
        _listener = null;

        try { _udpBeacon?.Close(); _udpBeacon?.Dispose(); } catch { }
        _udpBeacon = null;

        while (_cmdQueue.TryDequeue(out _)) { }
        while (_snapQueue.TryDequeue(out _)) { }

        Role = LanRole.None;
        _isConnected = false;
        _connecting = false;
        PeerJustDisconnected = false;
    }

    public void Dispose()
    {
        StopDiscoveryListener();
        Disconnect();
    }
}