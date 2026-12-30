using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Core;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class LanTableRenderer
{
    private readonly record struct CamPreset(string Name, Vector3 Pos, Vector3 Target, float Fov);

    private readonly SceneAssets _assets;
    private readonly CardRenderer _cardRenderer;
    private readonly CamPreset[] _presets;
    private readonly Vector3 _robotPivot;

    private Camera3D _camera;
    private int _presetIndex;
    private float _orbitYaw, _orbitPitch, _zoomScale = 1f;
    private Vector3 _panOffset = Vector3.Zero;
    private float _robotYaw, _robotPitch, _robotBob;

    public JokerType? HoveredLocalJoker { get; private set; }
    public bool DeckHovered { get; private set; }
    public string HoverTooltip { get; private set; } = "";
    public string CurrentCameraName => _presets[_presetIndex].Name;

    public LanTableRenderer(SceneAssets assets)
    {
        _assets = assets;
        _cardRenderer = new CardRenderer(assets);
        _robotPivot = SceneLayout.ToVec3(assets.Layout.Ancoras.RoboPivotRaylib, new Vector3(0f, 0f, -0.96f));

        var mesa = assets.Layout.Cameras.Mesa;
        var robo = assets.Layout.Cameras.Robo;
        var p1 = assets.Layout.Cameras.Jogador1;
        var p2 = assets.Layout.Cameras.Jogador2;

        _presets =
        [
            new CamPreset("Mesa",   SceneLayout.ToVec3(mesa.Posicao, new Vector3(0f, 1.76f, 1.96f)), SceneLayout.ToVec3(mesa.Alvo, new Vector3(0f, 0.80f, -0.08f)), mesa.Fov),
            new CamPreset("P1",     SceneLayout.ToVec3(p1?.Posicao, new Vector3(-0.62f, 1.48f, 1.42f)), SceneLayout.ToVec3(p1?.Alvo, new Vector3(-0.52f, 0.80f, -0.02f)), p1?.Fov ?? 46f),
            new CamPreset("P2",     SceneLayout.ToVec3(p2?.Posicao, new Vector3(0.62f, 1.48f, 1.42f)), SceneLayout.ToVec3(p2?.Alvo, new Vector3(0.52f, 0.80f, -0.02f)), p2?.Fov ?? 46f),
            new CamPreset("KAI-21", SceneLayout.ToVec3(robo.Posicao, new Vector3(0f, 1.35f, 1.28f)), SceneLayout.ToVec3(robo.Alvo, new Vector3(0f, 1.12f, -0.96f)), robo.Fov),
            new CamPreset("Geral",  new Vector3(0f, 2.38f, 2.52f), new Vector3(0f, 0.84f, -0.18f), 52f)
        ];

        _camera = new Camera3D
        {
            Position = _presets[0].Pos,
            Target = _presets[0].Target,
            Up = Vector3.UnitY,
            FovY = _presets[0].Fov,
            Projection = CameraProjection.Perspective
        };
    }

    public void CycleCamera()
    {
        _presetIndex = (_presetIndex + 1) % _presets.Length;
        _orbitYaw = 0f; _orbitPitch = 0f; _zoomScale = 1f; _panOffset = Vector3.Zero;
    }

    public void Update(float dt, LanSession session, bool isLobby, bool pointerOverUi, HorrorAtmosphere atmo)
    {
        float t = (float)Raylib.GetTime();

        if (isLobby)
        {
            var lobbyPos = new Vector3(MathF.Sin(t * 0.25f) * 0.55f, 1.62f + MathF.Sin(t * 0.4f) * 0.04f, 1.88f);
            var lobbyTgt = new Vector3(0f, 1.02f, -0.68f);
            float km = Math.Min(1f, dt * 3f);
            _camera.Position = Vector3.Lerp(_camera.Position, lobbyPos, km);
            _camera.Target = Vector3.Lerp(_camera.Target, lobbyTgt, km);
            _camera.FovY += (48f - _camera.FovY) * km;
            _robotYaw = MathF.Sin(t * 0.6f) * 6f;
            _robotPitch = 2f;
            _robotBob = MathF.Sin(t * 1.8f) * 0.008f;
            PushLights(atmo);
            return;
        }

        if (session.IsKillActive)
        {
            UpdateKillCam(dt, session);
            _assets.Lighting.UpdateFrame(_camera.Position, new Vector3(0f, 1.98f, 0f), atmo.LampIntensity, atmo.Time, atmo.Danger, atmo.Blackout, atmo.Lightning, Math.Max(atmo.HorrorFactor, 1f));
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Tab) || Raylib.IsKeyPressed(KeyboardKey.C)) CycleCamera();
        if (Raylib.IsKeyPressed(KeyboardKey.Z)) { _orbitYaw = 0f; _orbitPitch = 0f; _zoomScale = 1f; _panOffset = Vector3.Zero; }
        if (Raylib.IsKeyDown(KeyboardKey.Q)) _orbitYaw -= dt * 1.4f;
        if (Raylib.IsKeyDown(KeyboardKey.E)) _orbitYaw += dt * 1.4f;

        bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
        bool orbiting = Raylib.IsMouseButtonDown(MouseButton.Right) && !shift;
        var md = Raylib.GetMouseDelta();
        if (orbiting)
        {
            _orbitYaw = Math.Clamp(_orbitYaw - md.X * 0.006f, -1.9f, 1.9f);
            _orbitPitch = Math.Clamp(_orbitPitch + md.Y * 0.005f, -0.4f, 0.6f);
        }
        if (!pointerOverUi)
        {
            float wh = Raylib.GetMouseWheelMove();
            if (MathF.Abs(wh) > 0.001f) _zoomScale = Math.Clamp(_zoomScale - wh * 0.09f, 0.45f, 1.85f);
        }

        var preset = _presets[_presetIndex];
        var baseOff = preset.Pos - preset.Target;
        float dist = Math.Max(0.45f, baseOff.Length() * _zoomScale);
        float yaw = MathF.Atan2(baseOff.X, baseOff.Z) + _orbitYaw;
        float pitch = Math.Clamp(MathF.Atan2(baseOff.Y, Math.Max(0.001f, MathF.Sqrt(baseOff.X * baseOff.X + baseOff.Z * baseOff.Z))) + _orbitPitch, 0.08f, 1.38f);
        var tgt = preset.Target + _panOffset;
        var pos = tgt + new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw)) * dist;
        pos.X = Math.Clamp(pos.X, -3.4f, 3.4f); pos.Z = Math.Clamp(pos.Z, -3.2f, 3.2f); pos.Y = Math.Clamp(pos.Y, 0.85f, 2.95f);

        if (session.ScreenShake > 0f)
        {
            float s = session.ScreenShake * 0.022f;
            pos.X += (Random.Shared.NextSingle() - 0.5f) * s;
            pos.Y += (Random.Shared.NextSingle() - 0.5f) * s;
        }

        float k = Math.Min(1f, dt * 8f);
        _camera.Position = Vector3.Lerp(_camera.Position, pos, k);
        _camera.Target = Vector3.Lerp(_camera.Target, tgt, k);
        _camera.FovY += (preset.Fov - _camera.FovY) * k;

        _robotYaw = session.Phase switch
        {
            LanPhase.P1Turn => -12f,
            LanPhase.P2Turn => +12f,
            _ => MathF.Sin(t * 0.9f) * 3f
        };
        _robotPitch = session.Dialogue.CurrentMood == RobotMood.Alert ? 5f : 0f;
        _robotBob = MathF.Sin(t * 2.1f) * 0.008f;

        PushLights(atmo);
        UpdateRaycast(session, pointerOverUi || orbiting);
    }

    private void UpdateKillCam(float dt, LanSession session)
    {
        float kt = session.KillTimer;
        var pos = kt < 1.55f ? new Vector3(0f, 1.24f, 0.92f) : new Vector3(0f, 1.19f, 0.72f);
        var tgt = new Vector3(0f, 1.16f, _robotPivot.Z + 0.25f);
        _camera.Position = Vector3.Lerp(_camera.Position, pos, Math.Min(1f, dt * 10f));
        _camera.Target = Vector3.Lerp(_camera.Target, tgt, Math.Min(1f, dt * 10f));
        _camera.FovY += ((kt < 1.55f ? 42f : 56f) - _camera.FovY) * Math.Min(1f, dt * 10f);
    }

    private void PushLights(HorrorAtmosphere atmo)
    {
        _assets.Lighting.UpdateFrame(_camera.Position, new Vector3(0f, 1.98f, 0f), atmo.LampIntensity, atmo.Time, atmo.Danger, atmo.Blackout, atmo.Lightning, atmo.HorrorFactor);
    }

    public void Draw3D(LanSession session, HorrorAtmosphere atmo)
    {
        Raylib.BeginMode3D(_camera);
        Raylib.DrawModel(_assets.Sala, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Mesa, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Cadeiras, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Decoracao, Vector3.Zero, 1f, Color.White);

        DrawRobot(session, atmo);
        DrawDeck(session);
        DrawFeltRings(session);

        foreach (var j in session.JokersP1.Jokers) if (j.StandCard is not null) _cardRenderer.DrawCard(j.StandCard, session.VersoDto);
        foreach (var j in session.JokersP2.Jokers) if (j.StandCard is not null) _cardRenderer.DrawCard(j.StandCard, session.VersoDto);
        foreach (var c in session.P1Hand) _cardRenderer.DrawCard(c, session.VersoDto);
        foreach (var c in session.P2Hand) _cardRenderer.DrawCard(c, session.VersoDto);
        foreach (var c in session.RobotHand) _cardRenderer.DrawCard(c, session.VersoDto);
        foreach (var c in session.FlyingDiscard) _cardRenderer.DrawCard(c, session.VersoDto);

        Raylib.EndMode3D();
    }

    private void DrawRobot(LanSession session, HorrorAtmosphere atmo)
    {
        bool kill = session.IsKillActive;
        bool scary = kill || (atmo.Mode != HorrorMode.Classic && (atmo.Danger > 0.48f || atmo.Blackout > 0.3f));
        float zShift = kill && session.KillTimer >= 1.55f ? Math.Clamp((session.KillTimer - 1.55f) / 0.7f, 0f, 1f) * 1.05f : 0f;
        float eyeR = kill ? 0.036f : scary ? 0.025f : 0.022f;

        var eyeCol = scary
            ? new Color((byte)255, (byte)16, (byte)18, (byte)255)
            : session.Dialogue.CurrentMood switch
            {
                RobotMood.Thinking => GameConfig.AccentAmber,
                RobotMood.Confident => GameConfig.AccentGreen,
                RobotMood.Surprised => GameConfig.AccentPurple,
                RobotMood.Alert => GameConfig.AccentRed,
                _ => GameConfig.AccentCyan
            };

        Rlgl.PushMatrix();
        Rlgl.Translatef(_robotPivot.X, _robotPivot.Y + _robotBob, _robotPivot.Z + zShift);
        Rlgl.Rotatef(_robotYaw, 0f, 1f, 0f);
        Rlgl.Rotatef(_robotPitch, 1f, 0f, 0f);
        Rlgl.Translatef(-_robotPivot.X, -_robotPivot.Y, -_robotPivot.Z);

        Raylib.DrawModel(_assets.Robo, Vector3.Zero, 1f, Color.White);

        float p = 1f + MathF.Sin((float)Raylib.GetTime() * (scary ? 8.5f : 5f)) * 0.14f;
        Raylib.DrawSphere(new Vector3(_robotPivot.X - 0.062f, 1.158f, _robotPivot.Z + 0.136f), eyeR * p, eyeCol);
        Raylib.DrawSphere(new Vector3(_robotPivot.X + 0.062f, 1.158f, _robotPivot.Z + 0.136f), eyeR * p, eyeCol);
        Raylib.DrawSphere(new Vector3(_robotPivot.X, 0.76f, _robotPivot.Z + 0.130f), (kill ? 0.034f : 0.026f) * p, eyeCol);
        Raylib.DrawSphere(new Vector3(_robotPivot.X, 1.40f, _robotPivot.Z - 0.020f), (kill ? 0.034f : 0.028f) * p, eyeCol);

        Rlgl.PopMatrix();
    }

    private void DrawDeck(LanSession session)
    {
        if (session.DeckRemaining <= 0) return;
        float sy = Math.Clamp(session.DeckRemaining / (float)Math.Max(1, session.DeckTotal), 0.04f, 1f);
        var bp = session.DeckBasePos;
        bool activeHover = DeckHovered && (session.IsLocalTurn || session.Phase is LanPhase.Betting or LanPhase.Resolution);
        Raylib.DrawModelEx(_assets.BaralhoPilha, bp, Vector3.UnitY, 0f, new Vector3(1f, sy, 1f), activeHover ? new Color((byte)255, (byte)244, (byte)195, (byte)255) : Color.White);
        _cardRenderer.DrawDeckTopBack(bp, session.DeckHeightMax * sy, session.VersoDto);
    }

    private void DrawFeltRings(LanSession session)
    {
        float y = _assets.Layout.Mesa.FeltroY + 0.0012f;
        if (session.Phase == LanPhase.P1Turn) Raylib.DrawCylinderWires(new Vector3(session.P1Center.X, y, session.P1Center.Z), 0.36f, 0.36f, 0.004f, 28, GameConfig.AccentCyan);
        if (session.Phase == LanPhase.P2Turn) Raylib.DrawCylinderWires(new Vector3(session.P2Center.X, y, session.P2Center.Z), 0.36f, 0.36f, 0.004f, 28, GameConfig.AccentAmber);
        if (session.P1.GaaraActive) Raylib.DrawCylinderWires(new Vector3(session.P1Center.X, y, session.P1Center.Z), 0.40f, 0.40f, 0.004f, 28, GameConfig.AccentAmber);
        if (session.P2.GaaraActive) Raylib.DrawCylinderWires(new Vector3(session.P2Center.X, y, session.P2Center.Z), 0.40f, 0.40f, 0.004f, 28, GameConfig.AccentAmber);
        if (session.P1.KuramaActive) Raylib.DrawCylinderWires(new Vector3(session.P1Center.X, y, session.P1Center.Z), 0.43f, 0.43f, 0.004f, 28, GameConfig.AccentRed);
        if (session.P2.KuramaActive) Raylib.DrawCylinderWires(new Vector3(session.P2Center.X, y, session.P2Center.Z), 0.43f, 0.43f, 0.004f, 28, GameConfig.AccentRed);
    }

    private bool RayHitsCard(Ray ray, Card3D card, out float d)
    {
        _cardRenderer.GetBaseWorldQuad(card, out var p0, out var p1, out var p2, out var p3);
        var h1 = Raylib.GetRayCollisionQuad(ray, p0, p1, p2, p3);
        if (h1.Hit) { d = h1.Distance; return true; }
        var h2 = Raylib.GetRayCollisionQuad(ray, p3, p2, p1, p0);
        if (h2.Hit) { d = h2.Distance; return true; }
        d = float.MaxValue; return false;
    }

    private void UpdateRaycast(LanSession session, bool blocked)
    {
        HoveredLocalJoker = null; DeckHovered = false; HoverTooltip = "";
        foreach (var j in session.JokersP1.Jokers) if (j.StandCard is not null) j.StandCard.IsHovered = false;
        foreach (var j in session.JokersP2.Jokers) if (j.StandCard is not null) j.StandCard.IsHovered = false;
        foreach (var c in session.P1Hand) c.IsHovered = false;
        foreach (var c in session.P2Hand) c.IsHovered = false;
        foreach (var c in session.RobotHand) c.IsHovered = false;
        if (blocked) return;

        var ray = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), _camera);
        float best = float.MaxValue;
        int kind = 0, idx = -1;
        JokerType hj = JokerType.Kurama;
        Card3D? otherCard = null;
        string otherOwner = "";

        foreach (var j in session.LocalJokers.Jokers)
        {
            if (j.StandCard is not null && RayHitsCard(ray, j.StandCard, out float d) && d < best)
            { best = d; kind = 1; hj = j.Type; }
        }
        var myHand = session.LocalHand;
        for (int i = 0; i < myHand.Count; i++)
        {
            if (RayHitsCard(ray, myHand[i], out float d) && d < best)
            { best = d; kind = 2; idx = i; }
        }
        var peerHand = session.LocalSlot == 1 ? session.P2Hand : session.P1Hand;
        string peerName = session.LocalSlot == 1 ? session.P2.Name : session.P1.Name;
        foreach (var c in peerHand)
        {
            if (RayHitsCard(ray, c, out float d) && d < best)
            { best = d; kind = 3; otherCard = c; otherOwner = peerName; }
        }
        foreach (var c in session.RobotHand)
        {
            if (c.FlipDeg <= 45f && RayHitsCard(ray, c, out float d) && d < best)
            { best = d; kind = 3; otherCard = c; otherOwner = "KAI-21"; }
        }
        if (session.DeckRemaining > 0)
        {
            var dp = session.DeckBasePos;
            var box = new BoundingBox(new Vector3(dp.X - 0.078f, dp.Y, dp.Z - 0.105f), new Vector3(dp.X + 0.078f, dp.Y + session.CurrentDeckHeight + 0.02f, dp.Z + 0.105f));
            var hit = Raylib.GetRayCollisionBox(ray, box);
            if (hit.Hit && hit.Distance < best) { best = hit.Distance; kind = 4; }
        }

        if (kind == 1)
        {
            HoveredLocalJoker = hj;
            var j = session.LocalJokers.Get(hj);
            if (j.StandCard is not null) j.StandCard.IsHovered = true;
            HoverTooltip = Loc.TipJokerUse(hj);
        }
        else if (kind == 2) { myHand[idx].IsHovered = true; HoverTooltip = Loc.TipCardSelect(myHand[idx].Data.Nome); }
        else if (kind == 3 && otherCard is not null) { otherCard.IsHovered = true; HoverTooltip = otherCard.Data.Nome; }
        else if (kind == 4) { DeckHovered = true; HoverTooltip = Loc.TipDeckCount(session.DeckRemaining); }

        if (!Raylib.IsMouseButtonPressed(MouseButton.Left)) return;
        if (kind == 1) session.HandleLocalJokerClick(hj);
        else if (kind == 2) session.SelectLocalCard(idx);
        else if (kind == 3 && otherCard is not null) session.InspectOtherCard(otherCard, otherOwner);
        else if (kind == 4) session.HandleDeckClick();
        else session.ClearSelection();
    }
}