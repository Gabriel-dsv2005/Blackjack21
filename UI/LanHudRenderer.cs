using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Core;
using Blackjack21.Graphics;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.UI;

public sealed class LanHudRenderer
{
    private readonly UiFont _font;
    public bool PointerOverUi { get; private set; }
    public string IpInput { get; set; } = "127.0.0.1";
    public string NameInput { get; set; } = Environment.UserName.Length > 12 ? Environment.UserName[..12] : Environment.UserName;
    private int _focusField; // 0=none, 1=name, 2=ip

    public bool RequestBackToMenu { get; set; }
    public bool RequestExitLanGame { get; set; }
    public bool RequestStartHost { get; set; }
    public bool RequestStartClient { get; set; }

    public LanHudRenderer(UiFont font) => _font = font;

    public void UpdateLobbyInput(LanNetwork net, AudioManager audio, int sw, int sh)
    {
        PointerOverUi = true;
        var m = Raylib.GetMousePosition();
        bool click = Raylib.IsMouseButtonPressed(MouseButton.Left);

        if (click)
        {
            if (Raylib.CheckCollisionPointRec(m, new Rectangle(sw * 0.5f - 280, 186, 560, 42))) _focusField = 1;
            else if (Raylib.CheckCollisionPointRec(m, new Rectangle(sw * 0.5f - 280, 340, 360, 42))) _focusField = 2;
            else _focusField = 0;
        }

        HandleTextTyping(_focusField == 1 ? 12 : 24, isIp: _focusField == 2);

        if (Raylib.IsKeyPressed(KeyboardKey.Enter) && _focusField == 2 && net.Role == LanRole.None)
            RequestStartClient = true;

        if (net.Role == LanRole.Host)
            CheckHit(m, new Rectangle(sw * 0.5f - 280, 244, 560, 50), click, audio, () => net.Disconnect());
        else
            CheckHit(m, new Rectangle(sw * 0.5f - 280, 244, 560, 50), click, audio, () => RequestStartHost = true);

        CheckHit(m, new Rectangle(sw * 0.5f + 92, 340, 188, 42), click, audio, () => RequestStartClient = true);

        var hosts = net.GetDiscoveredHosts();
        for (int i = 0; i < Math.Min(3, hosts.Count); i++)
        {
            var h = hosts[i];
            CheckHit(m, new Rectangle(sw * 0.5f - 280, 444 + i * 38, 560, 32), click, audio, () =>
            {
                IpInput = h.Ip;
                RequestStartClient = true;
            });
        }

        CheckHit(m, new Rectangle(sw * 0.5f - 140, sh - 88, 280, 46), click, audio, () => RequestBackToMenu = true);
    }

    public void DrawLobby(LanNetwork net, bool usingFallbackMap, int sw, int sh)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)6, (byte)8, (byte)12, (byte)150));
        var panel = new Rectangle(sw * 0.5f - 310, 74, 620, sh - 178);
        DrawPanel(panel, GameConfig.AccentGold);

        _font.DrawCentered(LanLoc.LobbyTitle, new Rectangle(panel.X + 16, 92, panel.Width - 32, 40), Fit(LanLoc.LobbyTitle, panel.Width - 36, 26, FontWeight.Display), GameConfig.AccentGold, FontWeight.Display);
        string ips = $"{LanLoc.LobbyLocalIps} {string.Join(", ", LanNetwork.GetLocalIPv4s())}  •  TCP {GameConfig.LanTcpPort}";
        _font.DrawCentered(ips, new Rectangle(panel.X + 16, 134, panel.Width - 32, 22), Fit(ips, panel.Width - 36, 16, FontWeight.Regular), GameConfig.TextMuted, FontWeight.Regular);

        _font.Draw(LanLoc.LobbyYourName, sw * 0.5f - 280, 164, 15, GameConfig.TextMuted, FontWeight.Bold);
        DrawInputBox(new Rectangle(sw * 0.5f - 280, 186, 560, 42), NameInput, _focusField == 1);

        if (net.Role == LanRole.Host)
            DrawButton(new Rectangle(sw * 0.5f - 280, 244, 560, 50), LanLoc.LobbyHostStop, GameConfig.AccentRed, true, 19, true);
        else
            DrawButton(new Rectangle(sw * 0.5f - 280, 244, 560, 50), LanLoc.LobbyHostBtn, GameConfig.AccentGreen, true, 19, true);

        _font.Draw(LanLoc.LobbyIpLabel, sw * 0.5f - 280, 316, 15, GameConfig.TextMuted, FontWeight.Bold);
        DrawInputBox(new Rectangle(sw * 0.5f - 280, 340, 360, 42), IpInput, _focusField == 2);
        DrawButton(new Rectangle(sw * 0.5f + 92, 340, 188, 42), LanLoc.LobbyJoinBtn, GameConfig.AccentCyan, true, 17, true);

        _font.Draw(LanLoc.LobbyFound, sw * 0.5f - 280, 412, 16, GameConfig.AccentGold, FontWeight.Bold);
        var hosts = net.GetDiscoveredHosts();
        if (hosts.Count == 0)
        {
            _font.Draw(LanLoc.LobbyNoRooms, sw * 0.5f - 280, 444, Fit(LanLoc.LobbyNoRooms, 560, 16, FontWeight.Regular), GameConfig.TextMuted, FontWeight.Regular);
        }
        else
        {
            for (int i = 0; i < Math.Min(3, hosts.Count); i++)
            {
                var h = hosts[i];
                DrawButton(new Rectangle(sw * 0.5f - 280, 444 + i * 38, 560, 32), $"{h.Name}  •  {h.Ip}:{h.Port}", GameConfig.AccentCyan, true, 16, false);
            }
        }

        if (!string.IsNullOrEmpty(net.StatusText))
            _font.DrawCentered(net.StatusText, new Rectangle(panel.X + 20, panel.Y + panel.Height - 54, panel.Width - 40, 24), Fit(net.StatusText, panel.Width - 44, 17, FontWeight.Bold), GameConfig.AccentAmber, FontWeight.Bold);
        if (usingFallbackMap)
            _font.DrawCentered(LanLoc.LobbyMapFallback, new Rectangle(panel.X + 20, panel.Y + panel.Height - 28, panel.Width - 40, 22), Fit(LanLoc.LobbyMapFallback, panel.Width - 44, 15, FontWeight.Regular), GameConfig.AccentRed, FontWeight.Regular);

        DrawButton(new Rectangle(sw * 0.5f - 140, sh - 88, 280, 46), LanLoc.LobbyBack, GameConfig.PanelBorder, true, 18, false);
    }

    public void UpdateGameInput(LanSession session, LanTableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw, int sh)
    {
        PointerOverUi = false;
        var m = Raylib.GetMousePosition();
        bool click = Raylib.IsMouseButtonPressed(MouseButton.Left);

        if (session.IsKillActive) return;

        if (session.Phase == LanPhase.BankOffer && session.BankOfferSlot == session.LocalSlot)
        {
            PointerOverUi = true;
            CheckHit(m, new Rectangle(sw * 0.5f - 314, sh * 0.5f + 60, 310, 52), click, audio, session.RequestAcceptLoan);
            CheckHit(m, new Rectangle(sw * 0.5f + 10, sh * 0.5f + 60, 304, 52), click, audio, session.RequestRefuseLoan);
            return;
        }

        if (session.Phase == LanPhase.GameOver)
        {
            PointerOverUi = true;
            if (session.IsHost)
                CheckHit(m, new Rectangle(sw * 0.5f - 260, sh * 0.5f + 62, 252, 52), click, audio, session.RequestRematch);
            CheckHit(m, new Rectangle(sw * 0.5f + 8, sh * 0.5f + 62, 252, 52), click, audio, () => RequestExitLanGame = true);
            return;
        }

        // Controles compactos topo-direito
        CheckHit(m, new Rectangle(sw - 240, 14, 118, 32), click, audio, session.CycleAiDifficulty);
        CheckHit(m, new Rectangle(sw - 116, 14, 102, 32), click, audio, table.CycleCamera);
        CheckHit(m, new Rectangle(sw - 240, 52, 70, 30), click, audio, audio.ToggleSfx);
        CheckHit(m, new Rectangle(sw - 164, 52, 70, 30), click, audio, audio.ToggleVoice);
        CheckHit(m, new Rectangle(sw - 88, 52, 74, 30), click, audio, audio.ToggleMusic);
        CheckHit(m, new Rectangle(sw - 240, 88, 72, 30), click, audio, () => RequestExitLanGame = true);
        CheckHit(m, new Rectangle(sw - 162, 88, 68, 30), click, audio, () => Loc.CycleLanguage());
        CheckHit(m, new Rectangle(sw - 88, 88, 74, 30), click, audio, atmo.CycleMode);

        // Quitar divida do jogador local
        if (session.LocalPlayer.Debt > 0 && session.LocalPlayer.Chips >= session.LocalPlayer.Debt &&
            session.Phase is LanPhase.Betting or LanPhase.Resolution)
        {
            float dx = session.LocalSlot == 1 ? 14 : 260;
            CheckHit(m, new Rectangle(dx + 124, 130, 112, 30), click, audio, session.RequestRepayLoan);
        }

        // Carta inspecionada
        if (session.InspectedCard is not null)
        {
            var cp = new Rectangle(14, 168, 186, 294);
            if (Raylib.CheckCollisionPointRec(m, cp)) PointerOverUi = true;
            CheckHit(m, new Rectangle(cp.X + cp.Width - 34, cp.Y + 8, 26, 26), click, audio, session.ClearSelection);
            if (session.SelectedLocalCardIndex.HasValue && session.CanLocalSwapNow)
                CheckHit(m, new Rectangle(cp.X + 12, cp.Y + 250, cp.Width - 24, 34), click, audio, () => session.RequestUseJoker(JokerType.Orochimaru));
        }

        // Barra de acoes
        if (session.Phase == LanPhase.Betting && !session.LocalPlayer.Ready)
        {
            float bx = sw * 0.5f - 342;
            float by = sh - 150;
            for (int i = 0; i < GameConfig.BetPresets.Length; i++)
            {
                int v = GameConfig.BetPresets[i];
                CheckHit(m, new Rectangle(bx + i * 88, by + 3, 80, 46), click, audio, () => session.RequestSetBet(v));
            }
            CheckHit(m, new Rectangle(bx + 364, by, 316, 52), click, audio, session.RequestToggleReady);
        }
        else if (session.IsLocalTurn)
        {
            float bx = sw * 0.5f - 284;
            float by = sh - 150;
            CheckHit(m, new Rectangle(bx, by, 184, 52), click, audio, session.RequestHit);
            CheckHit(m, new Rectangle(bx + 194, by, 174, 52), click, audio, session.RequestStand);
            if (session.CanLocalDouble)
                CheckHit(m, new Rectangle(bx + 378, by, 190, 52), click, audio, session.RequestDouble);
        }
        else if (session.Phase == LanPhase.Resolution)
        {
            CheckHit(m, new Rectangle(sw * 0.5f - 190, sh * 0.5f + 78, 380, 52), click, audio, session.RequestToggleReady);
        }

        // Coringas do jogador local
        float jw = Math.Min(232, (sw - 64) / 4f), gap = 14f, startX = sw * 0.5f - (4 * jw + 3 * gap) * 0.5f, jy = sh - 84;
        for (int i = 0; i < 4; i++)
        {
            var j = session.LocalJokers.Jokers[i];
            var rect = new Rectangle(startX + i * (jw + gap), jy, jw, 70);
            if (Raylib.CheckCollisionPointRec(m, rect))
            {
                PointerOverUi = true;
                if (click) session.HandleLocalJokerClick(j.Type);
            }
        }
    }

    public void DrawGame(LanSession session, SceneAssets assets, LanTableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw, int sh)
    {
        if (session.IsKillActive)
        {
            DrawKillOverlay(session, sw, sh);
            return;
        }
        if (session.ShieldFlashTimer > 0f)
            Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)255, (byte)204, (byte)78, (byte)(session.ShieldFlashTimer * 100f)));

        DrawPlayerCard(new Rectangle(14, 14, 236, 110), session.P1, 1, session);
        DrawPlayerCard(new Rectangle(260, 14, 236, 110), session.P2, 2, session);
        DrawDialogue(session, sw);
        DrawTopRight(session, table, audio, atmo, sw);
        DrawScores(session, sw, sh);
        DrawActionBar(session, sw, sh);
        DrawLocalJokers(session, table, sw, sh);

        if (session.InspectedCard is not null)
            DrawInspected(session, assets);

        if (session.LocalPlayer.ItachiActive && !string.IsNullOrEmpty(session.TopCardId) && session.GetCardById(session.TopCardId) is { } topDto)
            DrawItachiPeek(assets, topDto, sw);

        if (session.Phase == LanPhase.BankOffer) DrawBankOverlay(session, sw, sh);
        else if (session.Phase is LanPhase.Resolution or LanPhase.GameOver) DrawOutcomeOverlay(session, sw, sh);

        if (session.StatusToastTimer > 0f && !string.IsNullOrEmpty(session.StatusToast))
            DrawToast(session.StatusToast, sw);
        if (!PointerOverUi && !string.IsNullOrEmpty(table.HoverTooltip))
            DrawHoverTip(table.HoverTooltip, sw, sh);
    }

    private void DrawPlayerCard(Rectangle r, LanPlayerSnapshot p, int slot, LanSession s)
    {
        bool isTurn = (slot == 1 && s.Phase == LanPhase.P1Turn) || (slot == 2 && s.Phase == LanPhase.P2Turn);
        bool isMe = slot == s.LocalSlot;
        var accent = slot == 1 ? GameConfig.AccentCyan : GameConfig.AccentAmber;
        DrawPanel(r, isTurn ? accent : GameConfig.PanelBorder);

        string title = $"{(slot == 1 ? "P1" : "P2")} • {p.Name}" + (isMe ? $" ({LanLoc.YouBadge})" : "");
        _font.Draw(title, r.X + 10, r.Y + 8, Fit(title, r.Width - 20, 16, FontWeight.Bold), accent, FontWeight.Bold);
        _font.Draw($"{p.Chips}", r.X + 10, r.Y + 30, 34, GameConfig.AccentGold, FontWeight.Display);

        int bet = p.ActiveBet > 0 && s.Phase != LanPhase.Betting ? p.ActiveBet : p.SelectedBet;
        _font.Draw(Loc.BetLabel(bet, p.KuramaActive), r.X + 10, r.Y + 74, Fit(Loc.BetLabel(bet, p.KuramaActive), 138, 16, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
        _font.Draw(Loc.WinsLosses(p.Wins, p.Losses), r.X + 148, r.Y + 42, 15, GameConfig.TextMuted, FontWeight.Regular);

        if (s.Phase is LanPhase.Betting or LanPhase.Resolution)
            _font.Draw(p.Ready ? $"[{LanLoc.ReadyMark(true)}]" : "[...]", r.X + 162, r.Y + 74, 16, p.Ready ? GameConfig.AccentGreen : GameConfig.TextMuted, FontWeight.Bold);

        if (p.Debt > 0)
        {
            _font.Draw(Loc.DebtBadge(p.Debt), r.X + 10, r.Y + 118, 15, GameConfig.AccentRed, FontWeight.Bold);
            if (isMe && p.Chips >= p.Debt && s.Phase is LanPhase.Betting or LanPhase.Resolution)
                DrawButton(new Rectangle(r.X + 124, r.Y + 116, 112, 30), Loc.BtnRepay, GameConfig.AccentGreen, true, 15, true);
        }
    }

    private void DrawDialogue(LanSession s, int sw)
    {
        float w = Math.Max(260, sw - 508 - 252);
        var box = new Rectangle(508, 14, w, 110);
        string tag = s.Phase switch
        {
            LanPhase.Waiting => LanLoc.TurnWaiting,
            LanPhase.Betting => LanLoc.TurnBetting,
            LanPhase.P1Turn => LanLoc.TurnP1(s.P1.Name),
            LanPhase.P2Turn => LanLoc.TurnP2(s.P2.Name),
            LanPhase.RobotTurn => LanLoc.TurnRobot,
            LanPhase.Resolution => LanLoc.TurnRes,
            _ => "KAI-21"
        };
        DrawPanel(box, GameConfig.AccentGold);
        _font.Draw($"KAI-21  •  {tag}  •  {LanLoc.RoundTag(s.RoundNumber)}", box.X + 14, box.Y + 10, Fit($"KAI-21 • {tag} • {LanLoc.RoundTag(s.RoundNumber)}", box.Width - 28, 16, FontWeight.Bold), GameConfig.AccentGold, FontWeight.Bold);
        _font.DrawWrapped(s.Dialogue.VisibleText, box.X + 14, box.Y + 38, box.Width - 28, 18, 22, GameConfig.TextLight, FontWeight.Regular);
    }

    private void DrawTopRight(LanSession s, LanTableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw)
    {
        DrawButton(new Rectangle(sw - 240, 14, 118, 32), Loc.AiLabel(s.Ai.Difficulty), GameConfig.AccentAmber, s.IsHost, 15, false);
        DrawButton(new Rectangle(sw - 116, 14, 102, 32), $"{LanLoc.CamTag(table.CurrentCameraName)} [Tab]", GameConfig.AccentCyan, true, 15, false);
        DrawButton(new Rectangle(sw - 240, 52, 70, 30), audio.SfxEnabled ? "SFX" : "--", audio.SfxEnabled ? GameConfig.AccentGreen : GameConfig.TextMuted, true, 15, audio.SfxEnabled);
        DrawButton(new Rectangle(sw - 164, 52, 70, 30), audio.VoiceEnabled ? "VOZ" : "--", audio.VoiceEnabled ? GameConfig.AccentCyan : GameConfig.TextMuted, true, 15, audio.VoiceEnabled);
        DrawButton(new Rectangle(sw - 88, 52, 74, 30), audio.MusicEnabled ? "MÚS" : "--", audio.MusicEnabled ? GameConfig.AccentGold : GameConfig.TextMuted, true, 15, audio.MusicEnabled);
        DrawButton(new Rectangle(sw - 240, 88, 72, 30), LanLoc.LeaveBtn, GameConfig.AccentRed, true, 15, false);
        DrawButton(new Rectangle(sw - 162, 88, 68, 30), $"{Loc.ShortCode} [G]", GameConfig.AccentGold, true, 15, false);
        DrawButton(new Rectangle(sw - 88, 88, 74, 30), Loc.HorrorModeLabel(atmo.Mode), atmo.Mode == HorrorMode.Nightmare ? GameConfig.AccentRed : GameConfig.AccentCyan, true, 15, false);
    }

    private void DrawScores(LanSession s, int sw, int sh)
    {
        if (s.RobotHand.Count > 0)
        {
            string lbl = !s.RobotHoleRevealed && s.RobotHand.Count >= 2
                ? $"KAI-21: {(s.RobotHand[0].Data.Tipo == "as" ? 11 : s.RobotHand[0].Data.ValorBaseBlackjack())} + ?"
                : $"KAI-21: {BlackjackRules.Evaluate(s.RobotHand).Total}";
            var pill = new Rectangle(sw * 0.5f - 118, 134, 236, 40);
            DrawPanel(pill, new Color((byte)150, (byte)162, (byte)180, (byte)215));
            _font.DrawCentered(lbl, pill, 20, GameConfig.TextLight, FontWeight.Bold);
        }

        if (s.P1Hand.Count > 0)
        {
            var sc = BlackjackRules.Evaluate(s.P1Hand);
            var pill = new Rectangle(sw * 0.27f - 120, sh - 208, 240, 40);
            DrawPanel(pill, sc.IsBust ? GameConfig.AccentRed : GameConfig.AccentCyan);
            _font.DrawCentered($"{s.P1.Name}: {sc.Total}" + (sc.IsBust ? " (BUST)" : ""), pill, 20, sc.IsBust ? GameConfig.AccentRed : GameConfig.AccentCyan, FontWeight.Bold);
        }

        if (s.P2Hand.Count > 0)
        {
            var sc = BlackjackRules.Evaluate(s.P2Hand);
            var pill = new Rectangle(sw * 0.73f - 120, sh - 208, 240, 40);
            DrawPanel(pill, sc.IsBust ? GameConfig.AccentRed : GameConfig.AccentAmber);
            _font.DrawCentered($"{s.P2.Name}: {sc.Total}" + (sc.IsBust ? " (BUST)" : ""), pill, 20, sc.IsBust ? GameConfig.AccentRed : GameConfig.AccentAmber, FontWeight.Bold);
        }
    }

    private void DrawActionBar(LanSession s, int sw, int sh)
    {
        float by = sh - 150;
        if (s.Phase == LanPhase.Waiting)
        {
            var pill = new Rectangle(sw * 0.5f - 280, by, 560, 50);
            DrawPanel(pill, GameConfig.AccentAmber);
            _font.DrawCentered($"{LanLoc.LobbyWaitingClient}  ({string.Join(", ", LanNetwork.GetLocalIPv4s())})", pill, Fit($"{LanLoc.LobbyWaitingClient} ({string.Join(", ", LanNetwork.GetLocalIPv4s())})", pill.Width - 20, 18, FontWeight.Bold), GameConfig.AccentAmber, FontWeight.Bold);
        }
        else if (s.Phase == LanPhase.Betting)
        {
            if (s.LocalPlayer.Ready)
            {
                var pill = new Rectangle(sw * 0.5f - 240, by, 480, 50);
                DrawPanel(pill, GameConfig.AccentGreen);
                _font.DrawCentered(LanLoc.WaitOtherBet, pill, Fit(LanLoc.WaitOtherBet, pill.Width - 20, 18, FontWeight.Bold), GameConfig.AccentGreen, FontWeight.Bold);
            }
            else
            {
                float bx = sw * 0.5f - 342;
                for (int i = 0; i < GameConfig.BetPresets.Length; i++)
                {
                    int v = GameConfig.BetPresets[i];
                    DrawButton(new Rectangle(bx + i * 88, by + 3, 80, 46), $"{v}", s.LocalPlayer.SelectedBet == v ? GameConfig.AccentGold : GameConfig.TextMuted, v <= s.LocalPlayer.Chips, 20, s.LocalPlayer.SelectedBet == v);
                }
                DrawButton(new Rectangle(bx + 364, by, 316, 52), LanLoc.ReadyBtn(false), GameConfig.AccentGreen, true, 19, true);
            }
        }
        else if (s.IsLocalTurn)
        {
            float bx = sw * 0.5f - 284;
            DrawButton(new Rectangle(bx, by, 184, 52), Loc.BtnHit, GameConfig.AccentGreen, true, 19, true);
            DrawButton(new Rectangle(bx + 194, by, 174, 52), Loc.BtnStand, GameConfig.AccentAmber, true, 19, false);
            DrawButton(new Rectangle(bx + 378, by, 190, 52), Loc.BtnDouble, GameConfig.AccentCyan, s.CanLocalDouble, 19, false);
        }
        else if (s.Phase is LanPhase.P1Turn or LanPhase.P2Turn)
        {
            string who = s.Phase == LanPhase.P1Turn ? s.P1.Name : s.P2.Name;
            var pill = new Rectangle(sw * 0.5f - 220, by, 440, 48);
            DrawPanel(pill, GameConfig.PanelBorder);
            _font.DrawCentered(LanLoc.WaitOtherTurn(who), pill, 18, GameConfig.TextMuted, FontWeight.Bold);
        }
        else if (s.Phase == LanPhase.RobotTurn)
        {
            var pill = new Rectangle(sw * 0.5f - 200, by, 400, 48);
            DrawPanel(pill, GameConfig.AccentRed);
            _font.DrawCentered(LanLoc.WaitRobot, pill, 18, GameConfig.AccentRed, FontWeight.Bold);
        }
    }

    private void DrawLocalJokers(LanSession s, LanTableRenderer table, int sw, int sh)
    {
        float jw = Math.Min(232, (sw - 64) / 4f), gap = 14f, startX = sw * 0.5f - (4 * jw + 3 * gap) * 0.5f, jy = sh - 84;
        for (int i = 0; i < 4; i++)
        {
            var j = s.LocalJokers.Jokers[i];
            var rect = new Rectangle(startX + i * (jw + gap), jy, jw, 70);
            var border = j.ActiveThisRound ? j.Accent : (j.Charges > 0 ? GameConfig.PanelBorder : new Color((byte)85, (byte)90, (byte)98, (byte)165));
            DrawPanel(rect, table.HoveredLocalJoker == j.Type ? j.Accent : border);
            _font.Draw($"[{j.KeyNumber}] {Loc.JokerTitle(j.Type)}", rect.X + 12, rect.Y + 9, 18, j.Charges > 0 || j.ActiveThisRound ? GameConfig.TextLight : GameConfig.TextMuted, FontWeight.Bold);
            string sub = j.ActiveThisRound ? Loc.ActiveTag : (s.Phase == LanPhase.Betting && j.Charges < j.MaxCharges ? Loc.RechargeTag(GameConfig.JokerRechargeCost) : Loc.JokerShort(j.Type));
            _font.Draw(sub, rect.X + 12, rect.Y + 38, Fit(sub, rect.Width - 24, 15, FontWeight.Regular), j.ActiveThisRound ? j.Accent : GameConfig.TextMuted, FontWeight.Regular);
            for (int c = 0; c < j.MaxCharges; c++)
                Raylib.DrawCircle((int)(rect.X + rect.Width - 18 - c * 18), (int)(rect.Y + 21), 6f, c < j.Charges ? j.Accent : new Color((byte)62, (byte)68, (byte)76, (byte)200));
        }
    }

    private void DrawInspected(LanSession s, SceneAssets assets)
    {
        var c = s.InspectedCard!;
        var box = new Rectangle(14, 168, 186, 294);
        DrawPanel(box, s.SelectedLocalCardIndex.HasValue ? GameConfig.AccentGold : GameConfig.AccentCyan);
        _font.Draw(s.InspectedOwner, box.X + 12, box.Y + 10, 16, GameConfig.AccentGold, FontWeight.Bold);
        DrawButton(new Rectangle(box.X + box.Width - 34, box.Y + 8, 26, 26), "X", GameConfig.TextMuted, true, 15, false);
        var tex = assets.GetCardTexture(c.Data);
        Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, tex.Height), new Rectangle(box.X + 31, box.Y + 40, 124, 174), Vector2.Zero, 0f, Color.White);
        _font.DrawCentered(c.Data.Nome, new Rectangle(box.X + 6, box.Y + 218, box.Width - 12, 22), Fit(c.Data.Nome, box.Width - 18, 16, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
        if (s.SelectedLocalCardIndex.HasValue && s.CanLocalSwapNow)
            DrawButton(new Rectangle(box.X + 12, box.Y + 250, box.Width - 24, 34), Loc.BtnSwap, GameConfig.AccentPurple, true, 16, true);
    }

    private void DrawItachiPeek(SceneAssets assets, CartaDto top, int sw)
    {
        var box = new Rectangle(sw - 178, 132, 164, 240);
        DrawPanel(box, GameConfig.AccentCyan);
        _font.DrawCentered(Loc.NextCard, new Rectangle(box.X + 4, box.Y + 8, box.Width - 8, 22), 15, GameConfig.AccentCyan, FontWeight.Bold);
        var tex = assets.GetCardTexture(top);
        Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, tex.Height), new Rectangle(box.X + 20, box.Y + 34, 124, 172), Vector2.Zero, 0f, Color.White);
        _font.DrawCentered(top.Nome, new Rectangle(box.X + 4, box.Y + 210, box.Width - 8, 22), Fit(top.Nome, box.Width - 14, 15, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
    }

    private void DrawBankOverlay(LanSession s, int sw, int sh)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)10, (byte)4, (byte)6, (byte)176));
        var panel = new Rectangle(sw * 0.5f - 340, sh * 0.5f - 130, 680, 274);
        DrawPanel(panel, GameConfig.AccentRed);
        string who = s.BankOfferSlot == 1 ? s.P1.Name : s.P2.Name;
        _font.DrawCentered($"{Loc.BankTitle} — {who}", new Rectangle(panel.X + 16, panel.Y + 24, panel.Width - 32, 42), Fit($"{Loc.BankTitle} — {who}", panel.Width - 36, 30, FontWeight.Display), GameConfig.AccentGold, FontWeight.Display);
        int debt = GameConfig.BankLoanAmount + (GameConfig.BankLoanAmount * GameConfig.BankLoanInterestPercent) / 100;
        _font.DrawCentered(Loc.BankOfferTerms(GameConfig.BankLoanAmount, debt, GameConfig.BankLoanInterestPercent), new Rectangle(panel.X + 16, panel.Y + 78, panel.Width - 32, 28), 18, GameConfig.TextLight, FontWeight.Bold);
        _font.DrawCentered(Loc.BankWarning, new Rectangle(panel.X + 16, panel.Y + 124, panel.Width - 32, 26), 17, GameConfig.AccentRed, FontWeight.Bold);

        if (s.BankOfferSlot == s.LocalSlot)
        {
            DrawButton(new Rectangle(sw * 0.5f - 314, sh * 0.5f + 60, 310, 52), Loc.BankAccept(GameConfig.BankLoanAmount), GameConfig.AccentGreen, true, 18, true);
            DrawButton(new Rectangle(sw * 0.5f + 10, sh * 0.5f + 60, 304, 52), Loc.BankRefuse, GameConfig.AccentRed, true, 18, false);
        }
        else
        {
            _font.DrawCentered(LanLoc.BankWait(who), new Rectangle(panel.X + 16, sh * 0.5f + 68, panel.Width - 32, 34), 19, GameConfig.AccentAmber, FontWeight.Bold);
        }
    }

    private void DrawKillOverlay(LanSession s, int sw, int sh)
    {
        if (s.KillTimer < 2.25f) return;
        float u = Math.Clamp((s.KillTimer - 2.25f) / 0.55f, 0f, 1f);
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)8, (byte)0, (byte)2, (byte)(220 * u)));
        string victim = s.DeathVictimSlot == 1 ? s.P1.Name : s.P2.Name;
        _font.DrawCentered(Loc.YouDied, new Rectangle(0, sh * 0.5f - 70, sw, 68), 48, new Color((byte)242, (byte)36, (byte)42, (byte)(255 * u)), FontWeight.Display);
        _font.DrawCentered(LanLoc.VictimDeath(victim, s.LastDeathReason), new Rectangle(0, sh * 0.5f + 8, sw, 34), 21, new Color((byte)238, (byte)228, (byte)228, (byte)(235 * u)), FontWeight.Bold);
    }

    private void DrawOutcomeOverlay(LanSession s, int sw, int sh)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)8, (byte)10, (byte)14, (byte)155));
        var panel = new Rectangle(sw * 0.5f - 340, sh * 0.5f - 120, 680, 272);
        DrawPanel(panel, s.Phase == LanPhase.GameOver ? GameConfig.AccentRed : GameConfig.AccentGold);

        if (s.Phase == LanPhase.GameOver)
        {
            string victim = s.DeathVictimSlot == 1 ? s.P1.Name : s.P2.Name;
            _font.DrawCentered(Loc.GameOverTitle, new Rectangle(panel.X + 16, panel.Y + 24, panel.Width - 32, 42), 38, GameConfig.AccentRed, FontWeight.Display);
            _font.DrawCentered(LanLoc.VictimDeath(victim, s.LastDeathReason), new Rectangle(panel.X + 16, panel.Y + 78, panel.Width - 32, 28), 19, GameConfig.TextLight, FontWeight.Bold);
            if (s.IsHost)
                DrawButton(new Rectangle(sw * 0.5f - 260, sh * 0.5f + 62, 252, 52), LanLoc.RematchBtn, GameConfig.AccentGold, true, 19, true);
            else
                _font.DrawCentered(LanLoc.RematchWaitHost, new Rectangle(sw * 0.5f - 310, sh * 0.5f + 70, 310, 36), 16, GameConfig.TextMuted, FontWeight.Bold);
            DrawButton(new Rectangle(sw * 0.5f + 8, sh * 0.5f + 62, 252, 52), LanLoc.LeaveBtn, GameConfig.AccentRed, true, 19, false);
            return;
        }

        _font.DrawCentered($"KAI-21: {BlackjackRules.Evaluate(s.RobotHand).Total}", new Rectangle(panel.X + 16, panel.Y + 18, panel.Width - 32, 34), 24, GameConfig.TextMuted, FontWeight.Bold);

        DrawMiniResult(new Rectangle(panel.X + 24, panel.Y + 62, 304, 120), s.P1, BlackjackRules.Evaluate(s.P1Hand).Total, GameConfig.AccentCyan);
        DrawMiniResult(new Rectangle(panel.X + 352, panel.Y + 62, 304, 120), s.P2, BlackjackRules.Evaluate(s.P2Hand).Total, GameConfig.AccentAmber);

        DrawButton(new Rectangle(sw * 0.5f - 190, sh * 0.5f + 78, 380, 52), LanLoc.NextReady(s.P1.Ready, s.P2.Ready), GameConfig.AccentGreen, true, 18, !s.LocalPlayer.Ready);
    }

    private void DrawMiniResult(Rectangle r, LanPlayerSnapshot p, int total, Color accent)
    {
        var col = p.LastDelta > 0 ? GameConfig.AccentGreen : p.LastDelta < 0 ? GameConfig.AccentRed : GameConfig.AccentAmber;
        DrawPanel(r, col);
        _font.DrawCentered($"{p.Name}  ({total})", new Rectangle(r.X + 6, r.Y + 10, r.Width - 12, 26), 19, accent, FontWeight.Bold);
        _font.DrawCentered(LanLoc.ShortOutcome(p.Outcome), new Rectangle(r.X + 6, r.Y + 40, r.Width - 12, 32), 24, col, FontWeight.Display);
        _font.DrawCentered(Loc.DeltaChips(p.LastDelta), new Rectangle(r.X + 6, r.Y + 78, r.Width - 12, 26), 19, GameConfig.TextLight, FontWeight.Bold);
    }

    private void HandleTextTyping(int maxLen, bool isIp)
    {
        if (_focusField == 0) return;
        string cur = _focusField == 1 ? NameInput : IpInput;
        int key = Raylib.GetCharPressed();
        while (key > 0)
        {
            char ch = (char)key;
            bool ok = isIp ? (char.IsDigit(ch) || ch == '.') : (ch >= 32 && ch != '|');
            if (ok && cur.Length < maxLen) cur += ch;
            key = Raylib.GetCharPressed();
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && cur.Length > 0)
            cur = cur[..^1];
        if (_focusField == 1) NameInput = cur; else IpInput = cur;
    }

    private void DrawInputBox(Rectangle r, string value, bool focused)
    {
        Raylib.DrawRectangleRounded(r, 0.16f, 6, new Color((byte)10, (byte)14, (byte)20, (byte)238));
        Raylib.DrawRectangleRoundedLinesEx(r, 0.16f, 6, focused ? 2.2f : 1.4f, focused ? GameConfig.AccentCyan : GameConfig.PanelBorder);
        string show = focused && ((int)(Raylib.GetTime() * 2) % 2 == 0) ? value + "_" : value;
        _font.Draw(show, r.X + 12, r.Y + 10, 19, GameConfig.TextLight, FontWeight.Regular);
    }

    private void DrawToast(string text, int sw)
    {
        float fs = Fit(text, sw - 120, 18, FontWeight.Bold);
        float w = Math.Max(260, _font.Measure(text, fs, FontWeight.Bold).X + 40);
        var r = new Rectangle(sw * 0.5f - w * 0.5f, 182, w, 38);
        DrawPanel(r, GameConfig.AccentGold);
        _font.DrawCentered(text, r, fs, GameConfig.AccentGold, FontWeight.Bold);
    }

    private void DrawHoverTip(string text, int sw, int sh)
    {
        var m = Raylib.GetMousePosition();
        float w = _font.Measure(text, 16, FontWeight.Bold).X + 24;
        var r = new Rectangle(Math.Clamp(m.X + 16, 12, sw - w - 12), Math.Clamp(m.Y - 36, 12, sh - 44), w, 30);
        DrawPanel(r, GameConfig.AccentGold);
        _font.DrawCentered(text, r, 16, GameConfig.TextLight, FontWeight.Bold);
    }

    private float Fit(string text, float maxW, float pref, FontWeight w)
    {
        float s = pref;
        while (s > 14f && _font.Measure(text, s, w).X > maxW) s -= 1f;
        return s;
    }

    private void DrawButton(Rectangle rect, string text, Color accent, bool enabled, float fs, bool filled)
    {
        bool hov = enabled && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), rect);
        Color bg = !enabled ? new Color((byte)28, (byte)32, (byte)38, (byte)170)
            : filled ? new Color(accent.R, accent.G, accent.B, (byte)(hov ? 95 : 58))
            : new Color((byte)18, (byte)24, (byte)32, (byte)(hov ? 238 : 214));
        Raylib.DrawRectangleRounded(rect, 0.22f, 8, bg);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.22f, 8, hov ? 2.2f : 1.5f, enabled ? accent : new Color((byte)90, (byte)96, (byte)106, (byte)140));
        _font.DrawCentered(text, rect, Fit(text, rect.Width - 14, fs, FontWeight.Bold), enabled ? GameConfig.TextLight : GameConfig.TextMuted, FontWeight.Bold);
    }

    private static void DrawPanel(Rectangle r, Color border)
    {
        Raylib.DrawRectangleRounded(r, 0.16f, 8, GameConfig.PanelBg);
        Raylib.DrawRectangleRoundedLinesEx(r, 0.16f, 8, 1.5f, border);
    }

    private void CheckHit(Vector2 m, Rectangle r, bool click, AudioManager a, Action cb)
    {
        if (!Raylib.CheckCollisionPointRec(m, r)) return;
        PointerOverUi = true;
        if (click) { a.PlaySfx("ui_click", 0.55f); cb(); }
    }
}