using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Core;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class TableRenderer
{
    private readonly record struct CamPreset(string Name, Vector3 Pos, Vector3 Target, float Fov);

    private readonly SceneAssets _assets;
    private readonly CardRenderer _cardRenderer;
    private readonly CamPreset[] _presets;

    private Camera3D _camera;
    private int _presetIndex;

    private float _orbitYaw;
    private float _orbitPitch;
    private float _zoomScale = 1.0f;
    private Vector3 _panOffset = Vector3.Zero;

    private float _robotYaw;
    private float _robotPitch;
    private float _robotBob;

    public JokerType? HoveredJoker { get; private set; }
    public int? HoveredPlayerCard { get; private set; }
    public int? HoveredRobotCard { get; private set; }
    public bool DeckHovered { get; private set; }
    public string HoverTooltip { get; private set; } = "";
    public string CurrentCameraName => _presets[_presetIndex].Name;

    public TableRenderer(SceneAssets assets)
    {
        _assets = assets;
        _cardRenderer = new CardRenderer(assets);

        var mesa = assets.Layout.Cameras.Mesa;
        var robo = assets.Layout.Cameras.Robo;

        var mesaPos = SceneLayout.ToVec3(mesa.Posicao, new Vector3(0f, 1.48f, 1.32f));
        var mesaTgt = SceneLayout.ToVec3(mesa.Alvo, new Vector3(0f, 0.80f, -0.05f));
        var roboPos = SceneLayout.ToVec3(robo.Posicao, new Vector3(0f, 1.32f, 1.18f));
        var roboTgt = SceneLayout.ToVec3(robo.Alvo, new Vector3(0f, 1.12f, -0.90f));

        _presets =
        [
            new CamPreset("Mesa",   mesaPos, mesaTgt, mesa.Fov),
            new CamPreset("Cartas", new Vector3(-0.02f, 1.30f, 0.78f), new Vector3(-0.02f, 0.76f, 0.14f), 42f),
            new CamPreset("KAI-21", roboPos, roboTgt, robo.Fov),
            new CamPreset("Geral",  new Vector3(0.0f, 2.02f, 1.98f), new Vector3(0.0f, 0.82f, -0.10f), 50f)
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
        ResetCameraOffset();
    }

    public void ResetCameraOffset()
    {
        _orbitYaw = 0f;
        _orbitPitch = 0f;
        _zoomScale = 1.0f;
        _panOffset = Vector3.Zero;
    }

    public void Update(float dt, GameSession session, bool pointerOverUi, HorrorAtmosphere? atmosphere = null)
    {
        float t = (float)Raylib.GetTime();

        if (session.Phase == GamePhase.MainMenu)
        {
            var menuPos = new Vector3(0.24f + MathF.Sin(t * 0.28f) * 0.16f, 1.34f + MathF.Sin(t * 0.42f) * 0.03f, 1.24f);
            var menuTgt = new Vector3(-0.34f, 1.02f, -0.58f);
            float km = Math.Min(1f, dt * 3.5f);
            _camera.Position = Vector3.Lerp(_camera.Position, menuPos, km);
            _camera.Target = Vector3.Lerp(_camera.Target, menuTgt, km);
            _camera.FovY += (43f - _camera.FovY) * km;

            _robotYaw = -10f + MathF.Sin(t * 0.65f) * 5.0f;
            _robotPitch = 2.0f + MathF.Cos(t * 0.5f) * 1.5f;
            _robotBob = MathF.Sin(t * 1.8f) * 0.008f;

            PushLighting(atmosphere, t);
            UpdateRaycast(session, blocked: true);
            return;
        }

        if (session.IsKillActive)
        {
            UpdateKillCamera(dt, session);
            if (atmosphere is not null)
            {
                _assets.Lighting.UpdateFrame(
                    _camera.Position,
                    new Vector3(0f, 1.92f, 0.05f),
                    atmosphere.LampIntensity,
                    atmosphere.Time,
                    atmosphere.Danger,
                    atmosphere.Blackout,
                    atmosphere.Lightning,
                    Math.Max(atmosphere.HorrorFactor, 1.0f));
            }
            UpdateRaycast(session, blocked: true);
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Tab) || Raylib.IsKeyPressed(KeyboardKey.C))
            CycleCamera();
        if (Raylib.IsKeyPressed(KeyboardKey.Z))
            ResetCameraOffset();

        if (Raylib.IsKeyDown(KeyboardKey.Q)) _orbitYaw -= dt * 1.45f;
        if (Raylib.IsKeyDown(KeyboardKey.E)) _orbitYaw += dt * 1.45f;
        _orbitYaw = Math.Clamp(_orbitYaw, -1.95f, 1.95f);

        bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
        bool orbiting = Raylib.IsMouseButtonDown(MouseButton.Right) && !shift;
        bool panning = Raylib.IsMouseButtonDown(MouseButton.Middle) || (Raylib.IsMouseButtonDown(MouseButton.Right) && shift);

        var mouseDelta = Raylib.GetMouseDelta();
        if (orbiting)
        {
            _orbitYaw = Math.Clamp(_orbitYaw - mouseDelta.X * 0.0065f, -1.95f, 1.95f);
            _orbitPitch = Math.Clamp(_orbitPitch + mouseDelta.Y * 0.0052f, -0.45f, 0.62f);
        }
        else if (panning)
        {
            var forward = _camera.Target - _camera.Position;
            forward.Y = 0f;
            if (forward.LengthSquared() < 0.0001f) forward = new Vector3(0f, 0f, -1f);
            forward = Vector3.Normalize(forward);
            var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));

            float panSpeed = 0.0018f * _zoomScale;
            _panOffset += (-right * mouseDelta.X + forward * mouseDelta.Y) * panSpeed;
            _panOffset.X = Math.Clamp(_panOffset.X, -1.15f, 1.15f);
            _panOffset.Z = Math.Clamp(_panOffset.Z, -0.95f, 0.95f);
        }

        if (!pointerOverUi)
        {
            float wheel = Raylib.GetMouseWheelMove();
            if (MathF.Abs(wheel) > 0.001f)
                _zoomScale = Math.Clamp(_zoomScale - wheel * 0.09f, 0.42f, 1.85f);
        }

        var preset = _presets[_presetIndex];
        var baseOffset = preset.Pos - preset.Target;
        float dist = Math.Max(0.45f, baseOffset.Length() * _zoomScale);
        float baseYaw = MathF.Atan2(baseOffset.X, baseOffset.Z);
        float horizDist = MathF.Sqrt(baseOffset.X * baseOffset.X + baseOffset.Z * baseOffset.Z);
        float basePitch = MathF.Atan2(baseOffset.Y, Math.Max(0.001f, horizDist));

        float yaw = baseYaw + _orbitYaw;
        float pitch = Math.Clamp(basePitch + _orbitPitch, 0.08f, 1.38f);

        var dstTgt = preset.Target + _panOffset;
        var offsetDir = new Vector3(
            MathF.Cos(pitch) * MathF.Sin(yaw),
            MathF.Sin(pitch),
            MathF.Cos(pitch) * MathF.Cos(yaw));
        var dstPos = dstTgt + offsetDir * dist;

        dstPos.X = Math.Clamp(dstPos.X, -2.7f, 2.7f);
        dstPos.Z = Math.Clamp(dstPos.Z, -2.7f, 2.7f);
        dstPos.Y = Math.Clamp(dstPos.Y, 0.85f, 2.85f);

        if (session.ScreenShake > 0f)
        {
            float s = session.ScreenShake * 0.022f;
            dstPos.X += (Random.Shared.NextSingle() - 0.5f) * s;
            dstPos.Y += (Random.Shared.NextSingle() - 0.5f) * s;
        }

        float k = Math.Min(1f, dt * 8.0f);
        _camera.Position = Vector3.Lerp(_camera.Position, dstPos, k);
        _camera.Target = Vector3.Lerp(_camera.Target, dstTgt, k);
        _camera.FovY += (preset.Fov - _camera.FovY) * k;

        var mood = session.Dialogue.CurrentMood;
        float targetYaw = mood switch
        {
            RobotMood.Thinking => MathF.Sin(t * 2.2f) * 4.5f,
            RobotMood.Surprised => MathF.Sin(t * 7.5f) * 3.0f,
            _ => MathF.Sin(t * 0.9f) * 1.8f
        };
        float targetPitch = mood switch
        {
            RobotMood.Thinking => 3.5f,
            RobotMood.Alert => 4.8f,
            RobotMood.Confident => -2.2f,
            _ => 0f
        };
        _robotYaw += (targetYaw - _robotYaw) * Math.Min(1f, dt * 6f);
        _robotPitch += (targetPitch - _robotPitch) * Math.Min(1f, dt * 6f);
        _robotBob = MathF.Sin(t * 2.1f) * 0.008f;

        PushLighting(atmosphere, t);
        UpdateRaycast(session, pointerOverUi || orbiting || panning);
    }

    private void PushLighting(HorrorAtmosphere? atmosphere, float t)
    {
        if (atmosphere is not null)
        {
            _assets.Lighting.UpdateFrame(
                _camera.Position,
                new Vector3(0f, 1.92f, 0.05f),
                atmosphere.LampIntensity,
                atmosphere.Time,
                atmosphere.Danger,
                atmosphere.Blackout,
                atmosphere.Lightning,
                atmosphere.HorrorFactor);
        }
        else
        {
            float lampPulse = 1.65f + MathF.Sin(t * 1.6f) * 0.06f;
            _assets.Lighting.UpdateFrame(_camera.Position, new Vector3(0f, 1.92f, 0.05f), lampPulse);
        }
    }

    private void UpdateKillCamera(float dt, GameSession session)
    {
        float kt = session.KillTimer;
        Vector3 dstPos;
        Vector3 dstTgt;
        float dstFov;

        if (kt < 0.65f)
        {
            dstPos = new Vector3(0f, 1.24f, 0.92f);
            dstTgt = new Vector3(0f, 1.15f, -0.78f);
            dstFov = 40f;
        }
        else if (kt < 1.55f)
        {
            float u = (kt - 0.65f) / 0.90f;
            dstPos = Vector3.Lerp(new Vector3(0f, 1.24f, 0.92f), new Vector3(0f, 1.20f, 0.72f), u);
            dstTgt = new Vector3(0f, 1.17f, -0.66f);
            dstFov = 38f;
        }
        else if (kt < 2.25f)
        {
            float u = (kt - 1.55f) / 0.70f;
            dstPos = new Vector3(0f, 1.19f, 0.68f);
            dstTgt = new Vector3(0f, 1.18f, -0.10f);
            dstFov = 38f + u * 18f;
        }
        else
        {
            float u = Math.Clamp((kt - 2.25f) / 0.90f, 0f, 1f);
            dstPos = Vector3.Lerp(new Vector3(0f, 1.19f, 0.68f), new Vector3(0.28f, 0.96f, 0.76f), u);
            dstTgt = Vector3.Lerp(new Vector3(0f, 1.18f, -0.10f), new Vector3(-0.35f, 1.05f, 0.0f), u);
            dstFov = 58f;
        }

        if (session.ScreenShake > 0f)
        {
            float s = session.ScreenShake * 0.042f;
            dstPos.X += (Random.Shared.NextSingle() - 0.5f) * s;
            dstPos.Y += (Random.Shared.NextSingle() - 0.5f) * s;
        }

        float k = Math.Min(1f, dt * 11f);
        _camera.Position = Vector3.Lerp(_camera.Position, dstPos, k);
        _camera.Target = Vector3.Lerp(_camera.Target, dstTgt, k);
        _camera.FovY += (dstFov - _camera.FovY) * k;
    }

    public void Draw3D(GameSession session, HorrorAtmosphere? atmosphere = null)
    {
        Raylib.BeginMode3D(_camera);

        Raylib.DrawModel(_assets.Sala, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Mesa, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Cadeiras, Vector3.Zero, 1f, Color.White);
        Raylib.DrawModel(_assets.Decoracao, Vector3.Zero, 1f, Color.White);

        DrawAnimatedRobot(session, atmosphere);
        DrawDeckPile(session);
        DrawFeltHighlights(session);

        foreach (var j in session.JokerSystem.Jokers)
        {
            if (j.StandCard is not null)
                _cardRenderer.DrawCard(j.StandCard, session.VersoDto);
        }

        foreach (var c in session.PlayerHand) _cardRenderer.DrawCard(c, session.VersoDto);
        foreach (var c in session.RobotHand) _cardRenderer.DrawCard(c, session.VersoDto);
        foreach (var c in session.FlyingDiscard) _cardRenderer.DrawCard(c, session.VersoDto);

        Raylib.EndMode3D();
    }

    private void DrawAnimatedRobot(GameSession session, HorrorAtmosphere? atmosphere)
    {
        var pivot = new Vector3(0f, 0f, -0.92f);
        bool kill = session.IsKillActive;
        bool scaryEyes = kill || (atmosphere is not null && atmosphere.Mode != HorrorMode.Classic
                         && (atmosphere.Danger > 0.50f || atmosphere.Blackout > 0.35f || session.Phase == GamePhase.MainMenu && atmosphere.Mode == HorrorMode.Nightmare));

        float shiftX = 0f;
        float shiftY = _robotBob;
        float shiftZ = 0f;
        float yaw = _robotYaw;
        float pitch = _robotPitch;
        float roll = 0f;
        float eyeRadius = scaryEyes ? 0.025f : 0.022f;

        if (kill)
        {
            float kt = session.KillTimer;
            if (kt < 0.65f)
            {
                pitch = 6f * (kt / 0.65f);
                yaw = MathF.Sin(kt * 26f) * 2.5f;
                eyeRadius = 0.030f;
            }
            else if (kt < 1.55f)
            {
                float u = (kt - 0.65f) / 0.90f;
                shiftY = 0.08f * u;
                shiftZ = 0.16f * u;
                yaw = MathF.Sin(kt * 48f) * 9.5f;
                roll = MathF.Cos(kt * 37f) * 4.5f;
                pitch = 6f + 6f * u;
                eyeRadius = 0.034f;
            }
            else
            {
                float u = Math.Clamp((kt - 1.55f) / 0.70f, 0f, 1f);
                float eased = u * u * u;
                shiftY = 0.08f - 0.05f * eased;
                shiftZ = 0.16f + 0.98f * eased;
                shiftX = MathF.Sin(kt * 62f) * 0.025f;
                yaw = MathF.Sin(kt * 55f) * 5.0f;
                roll = MathF.Cos(kt * 49f) * 3.5f;
                pitch = 12f + 4f * eased;
                eyeRadius = 0.036f + 0.012f * eased;
            }
        }

        var moodColor = scaryEyes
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
        Rlgl.Translatef(pivot.X + shiftX, pivot.Y + shiftY, pivot.Z + shiftZ);
        Rlgl.Rotatef(yaw, 0f, 1f, 0f);
        Rlgl.Rotatef(pitch, 1f, 0f, 0f);
        Rlgl.Rotatef(roll, 0f, 0f, 1f);
        Rlgl.Translatef(-pivot.X, -pivot.Y, -pivot.Z);

        Raylib.DrawModel(_assets.Robo, Vector3.Zero, 1f, Color.White);

        float pulse = 1.0f + MathF.Sin((float)Raylib.GetTime() * (scaryEyes ? 8.5f : 5.0f)) * 0.14f;
        Raylib.DrawSphere(new Vector3(-0.062f, 1.158f, -0.779f), eyeRadius * pulse, moodColor);
        Raylib.DrawSphere(new Vector3(+0.062f, 1.158f, -0.779f), eyeRadius * pulse, moodColor);
        Raylib.DrawSphere(new Vector3(0f, 0.76f, -0.790f), (kill ? 0.034f : 0.026f) * pulse, moodColor);
        Raylib.DrawSphere(new Vector3(0f, 1.40f, -0.94f), (kill ? 0.034f : 0.028f) * pulse, moodColor);

        Rlgl.PopMatrix();
    }

    private void DrawDeckPile(GameSession session)
    {
        if (session.Deck.Remaining <= 0) return;

        float scaleY = Math.Clamp(session.Deck.Remaining / (float)Math.Max(1, session.Deck.TotalCards), 0.04f, 1.0f);
        var basePos = session.DeckBasePos;
        bool activeHover = DeckHovered && session.Phase is GamePhase.PlayerTurn or GamePhase.Betting;
        var tint = activeHover ? new Color((byte)255, (byte)244, (byte)195, (byte)255) : Color.White;

        Raylib.DrawModelEx(_assets.BaralhoPilha, basePos, Vector3.UnitY, 0f, new Vector3(1f, scaleY, 1f), tint);
        _cardRenderer.DrawDeckTopBack(basePos, session.DeckHeightMax * scaleY, session.VersoDto);

        if (activeHover)
        {
            Raylib.DrawCubeWires(
                new Vector3(basePos.X, basePos.Y + session.DeckHeightMax * scaleY * 0.5f, basePos.Z),
                _cardRenderer.Width + 0.012f, session.DeckHeightMax * scaleY + 0.008f, _cardRenderer.Height + 0.012f,
                GameConfig.AccentGold);
        }
    }

    private void DrawFeltHighlights(GameSession session)
    {
        float y = _assets.Layout.Mesa.FeltroY + 0.001f;
        if (session.GaaraShieldActive)
        {
            var col = new Color(GameConfig.AccentAmber.R, GameConfig.AccentAmber.G, GameConfig.AccentAmber.B, (byte)125);
            Raylib.DrawCylinderWires(new Vector3(session.PlayerCenter.X, y, session.PlayerCenter.Z), 0.42f, 0.42f, 0.005f, 32, col);
        }
        if (session.KuramaActive)
        {
            var col = new Color(GameConfig.AccentRed.R, GameConfig.AccentRed.G, GameConfig.AccentRed.B, (byte)120);
            Raylib.DrawCylinderWires(new Vector3(session.PlayerCenter.X, y, session.PlayerCenter.Z), 0.46f, 0.46f, 0.005f, 32, col);
        }
    }

    private bool RayHitsCard(Ray ray, Card3D card, out float distance)
    {
        _cardRenderer.GetBaseWorldQuad(card, out var p0, out var p1, out var p2, out var p3);
        var h1 = Raylib.GetRayCollisionQuad(ray, p0, p1, p2, p3);
        if (h1.Hit)
        {
            distance = h1.Distance;
            return true;
        }
        var h2 = Raylib.GetRayCollisionQuad(ray, p3, p2, p1, p0);
        if (h2.Hit)
        {
            distance = h2.Distance;
            return true;
        }
        distance = float.MaxValue;
        return false;
    }

    private void UpdateRaycast(GameSession session, bool blocked)
    {
        HoveredJoker = null;
        HoveredPlayerCard = null;
        HoveredRobotCard = null;
        DeckHovered = false;
        HoverTooltip = "";

        foreach (var j in session.JokerSystem.Jokers)
            if (j.StandCard is not null) j.StandCard.IsHovered = false;
        foreach (var c in session.PlayerHand) c.IsHovered = false;
        foreach (var c in session.RobotHand) c.IsHovered = false;

        if (blocked) return;

        var ray = Raylib.GetScreenToWorldRay(Raylib.GetMousePosition(), _camera);
        float bestDist = float.MaxValue;
        int hitKind = 0;
        int hitIdx = -1;
        JokerType hitJoker = JokerType.Kurama;

        foreach (var j in session.JokerSystem.Jokers)
        {
            if (j.StandCard is null) continue;
            if (RayHitsCard(ray, j.StandCard, out float d) && d < bestDist)
            {
                bestDist = d;
                hitKind = 1;
                hitJoker = j.Type;
            }
        }

        for (int i = 0; i < session.PlayerHand.Count; i++)
        {
            if (RayHitsCard(ray, session.PlayerHand[i], out float d) && d < bestDist)
            {
                bestDist = d;
                hitKind = 2;
                hitIdx = i;
            }
        }

        for (int i = 0; i < session.RobotHand.Count; i++)
        {
            if (session.RobotHand[i].FlipDeg > 45f) continue;
            if (RayHitsCard(ray, session.RobotHand[i], out float d) && d < bestDist)
            {
                bestDist = d;
                hitKind = 3;
                hitIdx = i;
            }
        }

        if (session.Deck.Remaining > 0)
        {
            var dp = session.DeckBasePos;
            float dh = session.CurrentDeckHeight;
            var deckBox = new BoundingBox(
                new Vector3(dp.X - 0.078f, dp.Y, dp.Z - 0.105f),
                new Vector3(dp.X + 0.078f, dp.Y + dh + 0.02f, dp.Z + 0.105f));
            var hit = Raylib.GetRayCollisionBox(ray, deckBox);
            if (hit.Hit && hit.Distance < bestDist)
            {
                bestDist = hit.Distance;
                hitKind = 4;
            }
        }

        switch (hitKind)
        {
            case 1:
                HoveredJoker = hitJoker;
                var hj = session.JokerSystem.Get(hitJoker);
                if (hj.StandCard is not null) hj.StandCard.IsHovered = true;
                HoverTooltip = session.Phase == GamePhase.Betting && hj.Charges < hj.MaxCharges
                    ? Loc.TipJokerRecharge(hitJoker, GameConfig.JokerRechargeCost)
                    : Loc.TipJokerUse(hitJoker);
                break;

            case 2:
                HoveredPlayerCard = hitIdx;
                var pc = session.PlayerHand[hitIdx];
                pc.IsHovered = true;
                HoverTooltip = session.SelectedPlayerCardIndex == hitIdx
                    ? Loc.TipCardSelected(pc.Data.Nome)
                    : Loc.TipCardSelect(pc.Data.Nome);
                break;

            case 3:
                HoveredRobotCard = hitIdx;
                var rc = session.RobotHand[hitIdx];
                rc.IsHovered = true;
                HoverTooltip = Loc.TipCardInspect(rc.Data.Nome);
                break;

            case 4:
                DeckHovered = true;
                HoverTooltip = session.Phase == GamePhase.Betting
                    ? Loc.TipDeckDeal
                    : session.Phase == GamePhase.PlayerTurn
                        ? Loc.TipDeckHit(session.Deck.Remaining)
                        : Loc.TipDeckCount(session.Deck.Remaining);
                break;
        }

        if (!Raylib.IsMouseButtonPressed(MouseButton.Left)) return;

        switch (hitKind)
        {
            case 1: session.HandleJokerClick(hitJoker); break;
            case 2: session.SelectPlayerCard(hitIdx); break;
            case 3: session.InspectRobotCard(hitIdx); break;
            case 4: session.HandleDeckClick(); break;
            default: session.ClearCardSelection(); break;
        }
    }
}