using Blackjack21.Models;
using Raylib_cs;

namespace Blackjack21.Graphics;

public enum HorrorMode
{
    Classic = 0,
    Terror = 1,
    Nightmare = 2
}

public sealed class HorrorAtmosphere
{
    public HorrorMode Mode { get; private set; } = HorrorMode.Terror;
    public float Time { get; private set; }
    public float LampIntensity { get; private set; } = 2.05f;
    public float Danger { get; private set; }
    public float Blackout { get; private set; }
    public float Lightning { get; private set; }
    public float Glitch { get; private set; }
    public float Heartbeat { get; private set; }
    public float KillFlash { get; set; }

    public float HorrorFactor => Mode switch
    {
        HorrorMode.Classic => 0.0f,
        HorrorMode.Nightmare => 1.35f,
        _ => 1.0f
    };

    public string ModeLabel => Mode switch
    {
        HorrorMode.Classic => "Clássico",
        HorrorMode.Nightmare => "Pesadelo",
        _ => "Terror"
    };

    public Color VoidBg => Mode == HorrorMode.Classic
        ? new Color((byte)14, (byte)16, (byte)22, (byte)255)
        : new Color(
            (byte)Math.Clamp((int)(4 + Danger * 10), 0, 255),
            (byte)Math.Clamp((int)(5 + Lightning * 18), 0, 255),
            (byte)Math.Clamp((int)(9 + Lightning * 28), 0, 255),
            (byte)255);

    private float _nextFlickerIn = 4.5f;
    private float _flickerTimer;
    private float _nextLightningIn = 14.0f;
    private float _lightningTimer;
    private float _forcedBlackoutTimer;
    private float _heartPhase;
    private readonly Random _rng = Random.Shared;

    public void CycleMode()
    {
        Mode = (HorrorMode)(((int)Mode + 1) % 3);
        Console.WriteLine($"[Horror] Modo alterado para: {ModeLabel}");
    }

    public void SetMode(HorrorMode mode) => Mode = mode;

    public void TriggerPreviewScare()
    {
        _forcedBlackoutTimer = 0.72f;
        _flickerTimer = 0.85f;
        _lightningTimer = 0.36f;
        Glitch = 0.95f;
        Console.WriteLine("[Horror] Teste de apagao + relampago.");
    }

    public void Update(float dt, GamePhase phase, int chips, bool kuramaActive, float forcedDanger = 0f, float forcedBlackout = 0f)
    {
        Time += dt;

        if (Mode == HorrorMode.Classic)
        {
            LampIntensity = 1.65f + MathF.Sin(Time * 1.6f) * 0.06f;
            Danger = 0f;
            Blackout = 0f;
            Lightning = 0f;
            Glitch = 0f;
            Heartbeat = 0f;
            return;
        }

        // Calcula nivel de tensao conforme situacao da partida
        float chipRisk = chips < 350 ? Math.Clamp((350f - chips) / 350f, 0f, 0.78f) : 0f;
        float phaseRisk = phase switch
        {
            GamePhase.RobotTurn => 0.22f,
            GamePhase.GameOver => 0.95f,
            _ => 0f
        };
        float modeBase = Mode == HorrorMode.Nightmare ? 0.28f : 0.08f;
        float targetDanger = Math.Clamp(Math.Max(forcedDanger, modeBase + chipRisk + phaseRisk + (kuramaActive ? 0.14f : 0f)), 0f, 1f);
        Danger += (targetDanger - Danger) * Math.Min(1f, dt * 2.4f);

        // Agenda piscadas da lampada (mais frequentes no Pesadelo ou perigo alto)
        _nextFlickerIn -= dt;
        if (_nextFlickerIn <= 0f)
        {
            _flickerTimer = 0.18f + _rng.NextSingle() * (Mode == HorrorMode.Nightmare ? 0.55f : 0.38f);
            float baseWait = Mode == HorrorMode.Nightmare ? 3.2f : 5.8f;
            _nextFlickerIn = Math.Max(1.6f, baseWait - Danger * 2.4f) + _rng.NextSingle() * 4.2f;
        }

        // Agenda relampago frio pela janela a esquerda
        _nextLightningIn -= dt;
        if (_nextLightningIn <= 0f)
        {
            _lightningTimer = 0.28f + _rng.NextSingle() * 0.16f;
            _nextLightningIn = (Mode == HorrorMode.Nightmare ? 10f : 18f) + _rng.NextSingle() * 14f;
        }

        float lamp = (Mode == HorrorMode.Nightmare ? 1.85f : 2.15f) + MathF.Sin(Time * 2.1f) * 0.06f + MathF.Sin(Time * 11.7f) * 0.025f;
        float blackoutTarget = forcedBlackout;

        if (_flickerTimer > 0f)
        {
            _flickerTimer -= dt;
            float wave = MathF.Sin(Time * 54f) * MathF.Cos(Time * 37f);
            if (wave < -0.15f)
            {
                lamp *= 0.24f;
                blackoutTarget = Math.Max(blackoutTarget, 0.72f);
                Glitch = Math.Max(Glitch, 0.38f + Danger * 0.35f);
            }
            else if (wave < 0.25f)
            {
                lamp *= 0.58f;
                blackoutTarget = Math.Max(blackoutTarget, 0.28f);
            }
        }

        if (_forcedBlackoutTimer > 0f)
        {
            _forcedBlackoutTimer -= dt;
            lamp *= 0.08f;
            blackoutTarget = Math.Max(blackoutTarget, 0.96f);
        }

        if (_lightningTimer > 0f)
        {
            _lightningTimer -= dt;
            float flash = MathF.Abs(MathF.Sin(_lightningTimer * 28f)) * Math.Clamp(_lightningTimer * 3.8f, 0f, 1f);
            Lightning = Math.Clamp(flash, 0f, 1f);
        }
        else
        {
            Lightning = Math.Max(0f, Lightning - dt * 6f);
        }

        LampIntensity = lamp;
        Blackout += (blackoutTarget - Blackout) * Math.Min(1f, dt * 18f);
        Glitch = Math.Max(0f, Glitch - dt * 3.2f);

        // Duplo batimento cardiaco acelerando conforme o perigo sobe
        float bpm = 56f + Danger * 66f;
        _heartPhase = (_heartPhase + dt * (bpm / 60f)) % 1.0f;
        float beat1 = MathF.Exp(-MathF.Pow((_heartPhase - 0.14f) / 0.045f, 2f));
        float beat2 = MathF.Exp(-MathF.Pow((_heartPhase - 0.31f) / 0.055f, 2f)) * 0.70f;
        Heartbeat = Math.Clamp(beat1 + beat2, 0f, 1f);
    }
}