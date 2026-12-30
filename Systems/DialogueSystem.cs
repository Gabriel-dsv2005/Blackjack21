using System.Text.Json;
using Blackjack21.Models;

namespace Blackjack21.Systems;

public sealed class DialogueSystem
{
    public event Action<string, int>? LineSpoken;

    public string CurrentLanguage { get; private set; } = "pt";
    public string FullText { get; private set; } = "";
    public string VisibleText { get; private set; } = "";
    public RobotMood CurrentMood { get; private set; } = RobotMood.Calm;

    private Dictionary<string, string[]> _lines = FallbackLines;
    private readonly Dictionary<string, int> _lastIndex = new();
    private readonly Random _rng = Random.Shared;

    private float _charTimer;
    private int _visibleChars;
    private const float CharsPerSecond = 44f;

    public DialogueSystem()
    {
        SetLanguage("pt");
    }

    public void SetLanguage(string langCode)
    {
        string normalized = (langCode ?? "pt").Trim().ToLowerInvariant();
        if (normalized is not ("pt" or "en" or "de" or "ru"))
            normalized = "pt";

        CurrentLanguage = normalized;
        _lastIndex.Clear();
        _lines = LoadLinesFromJson($"dialogos_{normalized}.json")
                 ?? LoadLinesFromJson("dialogos_kai21.json")
                 ?? FallbackLines;
    }

    public void Say(string category, RobotMood mood)
    {
        if (!_lines.TryGetValue(category, out var pool) || pool.Length == 0)
            return;

        int idx = _rng.Next(pool.Length);
        if (pool.Length > 1 && _lastIndex.TryGetValue(category, out int prev) && idx == prev)
            idx = (idx + 1) % pool.Length;
        _lastIndex[category] = idx;

        SetDirect(pool[idx], mood);
        LineSpoken?.Invoke(category, idx);
    }

    public void SetDirect(string text, RobotMood mood)
    {
        FullText = text;
        VisibleText = "";
        _visibleChars = 0;
        _charTimer = 0f;
        CurrentMood = mood;
    }

    public void Update(float dt)
    {
        if (_visibleChars >= FullText.Length) return;

        _charTimer += dt * CharsPerSecond;
        int next = Math.Min(FullText.Length, (int)_charTimer);
        if (next != _visibleChars)
        {
            _visibleChars = next;
            VisibleText = FullText[.._visibleChars];
        }
    }

    private static Dictionary<string, string[]>? LoadLinesFromJson(string fileName)
    {
        try
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 5 && dir is not null; i++)
            {
                string p = Path.Combine(dir.FullName, "assets_audio", "vozes", fileName);
                if (File.Exists(p))
                    return JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(p));
                dir = dir.Parent;
            }
            dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 6 && dir is not null; i++)
            {
                string p = Path.Combine(dir.FullName, "assets_audio", "vozes", fileName);
                if (File.Exists(p))
                    return JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(p));
                dir = dir.Parent;
            }
        }
        catch
        {
            // ignora erro e cai no fallback
        }
        return null;
    }

    private static readonly Dictionary<string, string[]> FallbackLines = new()
    {
        ["intro"] = ["Bem-vindo à mesa. Sou KAI-21. Faça sua aposta!"],
        ["deal"] = ["Distribuindo as cartas."],
        ["robot_win"] = ["Ponto para a máquina!"],
        ["player_win"] = ["Jogada limpa! Essa rodada foi sua."],
        ["push"] = ["Empate exato!"]
    };
}