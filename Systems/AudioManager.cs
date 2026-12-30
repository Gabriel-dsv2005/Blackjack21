using Raylib_cs;

namespace Blackjack21.Systems;

public sealed class AudioManager : IDisposable
{
    private readonly Dictionary<string, Sound> _sfx = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sound> _voices = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _musicFiles = [];
    private readonly string? _audioDir;

    private Music _currentMusic;
    private bool _hasActiveMusic;
    private int _musicIndex;
    private bool _ready;
    private Sound? _lastVoice;
    private float _currentMusicGain;

    public string VoiceLanguage { get; private set; } = "pt";
    public bool SfxEnabled { get; set; } = true;
    public bool VoiceEnabled { get; set; } = true;
    public bool MusicEnabled { get; set; } = true;

    public float SfxVolume { get; set; } = 0.72f;
    public float VoiceVolume { get; set; } = 0.92f;
    public float MusicVolume { get; set; } = 0.34f;

    public bool HasMusic => _musicFiles.Count > 0;
    public bool HasAnyVoice => _voices.Count > 0;
    public string CurrentTrackName => HasMusic ? Path.GetFileNameWithoutExtension(_musicFiles[_musicIndex]) : "Sem música";

    public AudioManager()
    {
        try
        {
            Raylib.InitAudioDevice();
            _ready = Raylib.IsAudioDeviceReady();
        }
        catch
        {
            _ready = false;
        }

        if (!_ready) return;

        _currentMusicGain = MusicVolume;
        _audioDir = ResolveAudioDir();
        if (_audioDir is null) return;

        LoadWavFolder(Path.Combine(_audioDir, "sfx"), _sfx);
        SetVoiceLanguage("pt");
        ScanMusicFolder(Path.Combine(_audioDir, "musica"));

        if (_musicFiles.Count > 0)
            StartTrack(0);
    }

    public void SetVoiceLanguage(string langCode)
    {
        string normalized = (langCode ?? "pt").Trim().ToLowerInvariant();
        if (normalized is not ("pt" or "en" or "de" or "ru"))
            normalized = "pt";

        VoiceLanguage = normalized;
        if (!_ready || _audioDir is null) return;

        if (_lastVoice.HasValue)
        {
            Raylib.StopSound(_lastVoice.Value);
            _lastVoice = null;
        }

        foreach (var v in _voices.Values)
            Raylib.UnloadSound(v);
        _voices.Clear();

        string langFolder = Path.Combine(_audioDir, "vozes", normalized);
        if (Directory.Exists(langFolder))
            LoadWavFolder(langFolder, _voices);

        // Fallback para WAVs antigos na raiz caso a subpasta pt nao exista
        if (_voices.Count == 0 && normalized == "pt")
            LoadWavFolder(Path.Combine(_audioDir, "vozes"), _voices);

        Console.WriteLine($"[Audio] Vozes [{normalized.ToUpperInvariant()}]: {_voices.Count} carregadas.");
    }

    public void Update(float dt = 0.016f)
    {
        if (!_ready || !_hasActiveMusic) return;
        if (!MusicEnabled) return;

        Raylib.UpdateMusicStream(_currentMusic);

        bool voicePlaying = VoiceEnabled && _lastVoice.HasValue && Raylib.IsSoundPlaying(_lastVoice.Value);
        float targetVol = voicePlaying ? MusicVolume * 0.38f : MusicVolume;
        _currentMusicGain += (targetVol - _currentMusicGain) * Math.Min(1f, dt * 6f);
        Raylib.SetMusicVolume(_currentMusic, _currentMusicGain);

        float len = Raylib.GetMusicTimeLength(_currentMusic);
        float pos = Raylib.GetMusicTimePlayed(_currentMusic);
        if (len > 0.5f && pos >= len - 0.12f)
        {
            if (_musicFiles.Count == 1)
            {
                Raylib.StopMusicStream(_currentMusic);
                Raylib.PlayMusicStream(_currentMusic);
            }
            else
            {
                NextMusicTrack();
            }
        }
    }

    public void PlaySfx(string name, float volumeMul = 1.0f, float pitch = 1.0f)
    {
        if (!_ready || !SfxEnabled) return;
        if (!_sfx.TryGetValue(name, out var snd)) return;

        Raylib.SetSoundPitch(snd, Math.Clamp(pitch, 0.5f, 2.0f));
        Raylib.SetSoundVolume(snd, Math.Clamp(SfxVolume * volumeMul, 0.0f, 1.0f));
        Raylib.PlaySound(snd);
    }

    public bool TryPlayVoice(string category, int index)
    {
        if (!_ready || !VoiceEnabled) return true;
        string key = $"{category}_{index}";
        if (!_voices.TryGetValue(key, out var snd)) return false;

        if (_lastVoice.HasValue)
            Raylib.StopSound(_lastVoice.Value);

        Raylib.SetSoundVolume(snd, Math.Clamp(VoiceVolume, 0.0f, 1.0f));
        Raylib.PlaySound(snd);
        _lastVoice = snd;
        return true;
    }

    public void ToggleSfx() => SfxEnabled = !SfxEnabled;

    public void ToggleVoice()
    {
        VoiceEnabled = !VoiceEnabled;
        if (!VoiceEnabled && _ready && _lastVoice.HasValue)
            Raylib.StopSound(_lastVoice.Value);
    }

    public void ToggleMusic()
    {
        MusicEnabled = !MusicEnabled;
        if (!_ready || !_hasActiveMusic) return;

        if (MusicEnabled) Raylib.ResumeMusicStream(_currentMusic);
        else Raylib.PauseMusicStream(_currentMusic);
    }

    public void AdjustMusicVolume(float delta)
    {
        MusicVolume = Math.Clamp(MusicVolume + delta, 0.0f, 1.0f);
        _currentMusicGain = MusicVolume;
        if (_ready && _hasActiveMusic)
            Raylib.SetMusicVolume(_currentMusic, MusicVolume);
    }

    public void NextMusicTrack()
    {
        if (!_ready || _musicFiles.Count == 0) return;
        StartTrack((_musicIndex + 1) % _musicFiles.Count);
    }

    private void StartTrack(int index)
    {
        UnloadCurrentMusic();
        _musicIndex = index;
        string path = _musicFiles[_musicIndex];
        try
        {
            _currentMusic = Raylib.LoadMusicStream(path);
            _currentMusicGain = MusicVolume;
            Raylib.SetMusicVolume(_currentMusic, MusicVolume);
            Raylib.PlayMusicStream(_currentMusic);
            if (!MusicEnabled)
                Raylib.PauseMusicStream(_currentMusic);
            _hasActiveMusic = true;
        }
        catch
        {
            _hasActiveMusic = false;
        }
    }

    private void LoadWavFolder(string folder, Dictionary<string, Sound> target)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*.wav"))
        {
            try
            {
                string key = Path.GetFileNameWithoutExtension(file);
                target[key] = Raylib.LoadSound(file);
            }
            catch
            {
                // ignora invalidos
            }
        }
    }

    private void ScanMusicFolder(string folder)
    {
        if (!Directory.Exists(folder)) return;
        string[] exts = [".mp3", ".ogg", ".wav", ".flac"];
        foreach (var file in Directory.EnumerateFiles(folder).OrderBy(f => f))
        {
            if (exts.Contains(Path.GetExtension(file).ToLowerInvariant()))
                _musicFiles.Add(file);
        }
    }

    private static string? ResolveAudioDir()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (int i = 0; i < 5 && dir is not null; i++)
        {
            string c = Path.Combine(dir.FullName, "assets_audio");
            if (Directory.Exists(c)) return c;
            dir = dir.Parent;
        }
        dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string c = Path.Combine(dir.FullName, "assets_audio");
            if (Directory.Exists(c)) return c;
            dir = dir.Parent;
        }
        return null;
    }

    private void UnloadCurrentMusic()
    {
        if (!_hasActiveMusic) return;
        Raylib.StopMusicStream(_currentMusic);
        Raylib.UnloadMusicStream(_currentMusic);
        _hasActiveMusic = false;
    }

    public void Dispose()
    {
        if (!_ready) return;
        UnloadCurrentMusic();
        _lastVoice = null;
        foreach (var s in _sfx.Values) Raylib.UnloadSound(s);
        foreach (var v in _voices.Values) Raylib.UnloadSound(v);
        _sfx.Clear();
        _voices.Clear();
        Raylib.CloseAudioDevice();
        _ready = false;
    }
}