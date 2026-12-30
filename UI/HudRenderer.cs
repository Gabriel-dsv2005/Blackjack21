using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Core;
using Blackjack21.Graphics;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.UI;

public sealed class HudRenderer
{
    private readonly UiFont _font;
    public bool PointerOverUi { get; private set; }

    public HudRenderer(UiFont font)
    {
        _font = font;
    }

    public void UpdateInput(GameSession session, TableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw, int sh)
    {
        PointerOverUi = false;
        var mouse = Raylib.GetMousePosition();
        bool click = Raylib.IsMouseButtonPressed(MouseButton.Left);

        if (session.Phase == GamePhase.MainMenu)
        {
            PointerOverUi = true;
            UpdateMainMenuInput(session, audio, atmo, mouse, click);
            return;
        }

        if (session.Phase == GamePhase.KillSequence)
            return;

        if (session.Phase == GamePhase.BankOffer)
        {
            PointerOverUi = true;
            CheckHit(mouse, new Rectangle(sw * 0.5f - 314, sh * 0.5f + 60, 310, 52), click, audio, session.AcceptBankLoan);
            CheckHit(mouse, new Rectangle(sw * 0.5f + 10, sh * 0.5f + 60, 304, 52), click, audio, session.RefuseBankLoan);
            return;
        }

        if (session.Phase == GamePhase.GameOver)
        {
            PointerOverUi = true;
            CheckHit(mouse, new Rectangle(sw * 0.5f - 175, sh * 0.5f + 62, 350, 54), click, audio, session.StartNewMatch);
            return;
        }

        // Top-right Row 1: IA / Camera
        CheckHit(mouse, new Rectangle(sw - 346, 14, 178, 38), click, audio, session.CycleAiDifficulty);
        CheckHit(mouse, new Rectangle(sw - 162, 14, 148, 38), click, audio, table.CycleCamera);

        // Top-right Row 2: Audio
        CheckHit(mouse, new Rectangle(sw - 346, 58, 79, 32), click, audio, audio.ToggleSfx);
        CheckHit(mouse, new Rectangle(sw - 261, 58, 79, 32), click, audio, audio.ToggleVoice);
        CheckHit(mouse, new Rectangle(sw - 176, 58, 110, 32), click, audio, audio.ToggleMusic);
        if (audio.HasMusic)
            CheckHit(mouse, new Rectangle(sw - 60, 58, 46, 32), click, audio, audio.NextMusicTrack);

        // Top-right Row 3: Menu / Idioma / Luz
        CheckHit(mouse, new Rectangle(sw - 346, 96, 112, 30), click, audio, session.ReturnToMenu);
        CheckHit(mouse, new Rectangle(sw - 228, 96, 102, 30), click, audio, session.CycleLanguage);
        CheckHit(mouse, new Rectangle(sw - 120, 96, 106, 30), click, audio, atmo.CycleMode);

        // Badge de divida ativa
        if (session.Bank.HasActiveDebt)
        {
            var debtRect = new Rectangle(14, 144, 304, 62);
            if (Raylib.CheckCollisionPointRec(mouse, debtRect))
                PointerOverUi = true;

            if (session.Chips >= session.Bank.Debt && session.Phase is GamePhase.Betting or GamePhase.Resolution)
                CheckHit(mouse, new Rectangle(188, 157, 118, 36), click, audio, session.RepayBankDebt);
        }

        // Painel de carta selecionada
        if (session.InspectedCard is not null)
        {
            float cardY = session.Bank.HasActiveDebt ? 216 : 148;
            var cardPanel = new Rectangle(14, cardY, 196, 314);
            if (Raylib.CheckCollisionPointRec(mouse, cardPanel))
                PointerOverUi = true;

            var btnClose = new Rectangle(cardPanel.X + cardPanel.Width - 36, cardPanel.Y + 8, 28, 28);
            CheckHit(mouse, btnClose, click, audio, session.ClearCardSelection);

            if (session.SelectedPlayerCardIndex.HasValue && session.CanOrochimaruSwapNow)
            {
                var btnSwap = new Rectangle(cardPanel.X + 12, cardPanel.Y + 266, cardPanel.Width - 24, 36);
                CheckHit(mouse, btnSwap, click, audio, () => session.ActivateJoker(JokerType.Orochimaru));
            }
        }

        // Acoes centrais
        if (session.Phase == GamePhase.Betting)
        {
            float bx = sw * 0.5f - 342;
            float by = sh - 150;
            for (int i = 0; i < GameConfig.BetPresets.Length; i++)
            {
                int v = GameConfig.BetPresets[i];
                CheckHit(mouse, new Rectangle(bx + i * 88, by + 3, 80, 46), click, audio, () => session.SetBet(v));
            }
            CheckHit(mouse, new Rectangle(bx + 364, by, 316, 52), click, audio, session.StartRound);
        }
        else if (session.Phase == GamePhase.PlayerTurn)
        {
            float bx = sw * 0.5f - 284;
            float by = sh - 150;
            CheckHit(mouse, new Rectangle(bx, by, 184, 52), click, audio, session.PlayerHit);
            CheckHit(mouse, new Rectangle(bx + 194, by, 174, 52), click, audio, session.PlayerStand);
            if (session.CanDoubleDown)
                CheckHit(mouse, new Rectangle(bx + 378, by, 190, 52), click, audio, session.PlayerDoubleDown);
        }
        else if (session.Phase == GamePhase.Resolution)
        {
            CheckHit(mouse, new Rectangle(sw * 0.5f - 175, sh * 0.5f + 62, 350, 54), click, audio, session.ReturnToBetting);
        }

        // Barra dos Coringas
        float jw = Math.Min(232, (sw - 64) / 4f);
        float gap = 14;
        float startX = sw * 0.5f - (4 * jw + 3 * gap) * 0.5f;
        float jy = sh - 84;
        for (int i = 0; i < session.JokerSystem.Jokers.Count; i++)
        {
            var j = session.JokerSystem.Jokers[i];
            var rect = new Rectangle(startX + i * (jw + gap), jy, jw, 70);
            if (Raylib.CheckCollisionPointRec(mouse, rect))
            {
                PointerOverUi = true;
                if (click)
                    session.HandleJokerClick(j.Type);
            }
        }
    }

    private void UpdateMainMenuInput(GameSession session, AudioManager audio, HorrorAtmosphere atmo, Vector2 mouse, bool click)
    {
        if (session.HasActiveMatch)
        {
            CheckHit(mouse, new Rectangle(88, 186, 380, 40), click, audio, session.ResumeFromMenu);
            CheckHit(mouse, new Rectangle(88, 232, 380, 34), click, audio, session.StartNewMatch);
            CheckHit(mouse, new Rectangle(88, 272, 380, 38), click, audio, () => session.RequestOpenLan = true);
        }
        else
        {
            CheckHit(mouse, new Rectangle(88, 194, 380, 50), click, audio, session.StartFromMenu);
            CheckHit(mouse, new Rectangle(88, 254, 380, 46), click, audio, () => session.RequestOpenLan = true);
        }

        GameLanguage[] langs = [GameLanguage.Pt, GameLanguage.En, GameLanguage.De, GameLanguage.Ru];
        for (int i = 0; i < langs.Length; i++)
        {
            var chosen = langs[i];
            CheckHit(mouse, new Rectangle(88 + i * 97, 344, 89, 40), click, audio, () => session.SetLanguage(chosen));
        }

        CheckHit(mouse, new Rectangle(88, 398, 380, 42), click, audio, atmo.CycleMode);
        CheckHit(mouse, new Rectangle(88, 448, 380, 42), click, audio, session.CycleAiDifficulty);

        CheckHit(mouse, new Rectangle(88, 498, 102, 38), click, audio, audio.ToggleSfx);
        CheckHit(mouse, new Rectangle(198, 498, 102, 38), click, audio, audio.ToggleVoice);
        CheckHit(mouse, new Rectangle(308, 498, 112, 38), click, audio, audio.ToggleMusic);
        if (audio.HasMusic)
            CheckHit(mouse, new Rectangle(428, 498, 40, 38), click, audio, audio.NextMusicTrack);

        CheckHit(mouse, new Rectangle(88, 552, 380, 46), click, audio, () => session.RequestQuit = true);
    }

    public void Draw(GameSession session, SceneAssets assets, TableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw, int sh)
    {
        if (session.Phase == GamePhase.MainMenu)
        {
            DrawMainMenu(session, audio, atmo, sw, sh);
            if (session.StatusToastTimer > 0f && !string.IsNullOrEmpty(session.StatusToast))
                DrawToast(session.StatusToast, sw);
            return;
        }

        if (session.Phase == GamePhase.KillSequence)
        {
            DrawKillOverlay(session, sw, sh);
            return;
        }

        if (session.ShieldFlashTimer > 0f)
        {
            byte a = (byte)(session.ShieldFlashTimer * 105f);
            Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)255, (byte)204, (byte)78, a));
        }

        DrawTopLeftStats(session);
        if (session.Bank.HasActiveDebt)
            DrawBankDebtBadge(session);

        DrawDialogueBubble(session, sw);
        DrawTopRightControls(session, table, audio, atmo, sw);
        DrawScores(session, sw, sh);
        DrawActionBar(session, sw, sh);
        DrawJokerBar(session, table, sw, sh);

        if (session.InspectedCard is not null)
            DrawInspectedCardPanel(session, assets);

        if (session.ItachiPeekActive && session.Deck.PeekNext() is { } topCard)
            DrawItachiPreview(assets, topCard, sw);

        if (session.Phase == GamePhase.BankOffer)
            DrawBankOfferOverlay(session, sw, sh);
        else if (session.Phase == GamePhase.Resolution || session.Phase == GamePhase.GameOver)
            DrawOutcomeOverlay(session, sw, sh);

        if (session.StatusToastTimer > 0f && !string.IsNullOrEmpty(session.StatusToast))
            DrawToast(session.StatusToast, sw);

        if (!PointerOverUi && !string.IsNullOrEmpty(table.HoverTooltip))
            DrawHoverTooltip(table.HoverTooltip, sw, sh);
    }

    private void DrawMainMenu(GameSession session, AudioManager audio, HorrorAtmosphere atmo, int sw, int sh)
    {
        // Escurece suavemente a borda esquerda mantendo o KAI-21 nitido na direita
        Raylib.DrawRectangleGradientH(0, 0, (int)(sw * 0.62f), sh,
            new Color((byte)6, (byte)6, (byte)10, (byte)208),
            new Color((byte)6, (byte)6, (byte)10, (byte)0));

        var panel = new Rectangle(56, 76, 444, 568);
        DrawPanel(panel, atmo.Mode == HorrorMode.Nightmare ? GameConfig.AccentRed : GameConfig.PanelBorder);

        _font.DrawCentered("BLACKJACK 21", new Rectangle(panel.X + 16, 102, panel.Width - 32, 48), 42, GameConfig.AccentGold, FontWeight.Display);
        _font.DrawCentered($"KAI-21  •  {Loc.MenuSubtitle}", new Rectangle(panel.X + 16, 152, panel.Width - 32, 26), 17, GameConfig.AccentRed, FontWeight.Bold);

        if (session.HasActiveMatch)
        {
            DrawButton(new Rectangle(88, 186, 380, 40), Loc.MenuResume, GameConfig.AccentGreen, true, 19, true);
            DrawButton(new Rectangle(88, 232, 380, 34), Loc.MenuNewMatch, GameConfig.AccentAmber, true, 16, false);
            DrawButton(new Rectangle(88, 272, 380, 38), LanLoc.MenuLanBtn, GameConfig.AccentCyan, true, 17, false);
        }
        else
        {
            DrawButton(new Rectangle(88, 194, 380, 50), Loc.MenuPlay, GameConfig.AccentGreen, true, 21, true);
            DrawButton(new Rectangle(88, 254, 380, 46), LanLoc.MenuLanBtn, GameConfig.AccentCyan, true, 19, false);
        }

        _font.DrawCentered($"{Loc.MenuLanguageLabel}  •  {Loc.LanguageName}", new Rectangle(88, 316, 380, 22), 16, GameConfig.TextMuted, FontWeight.Bold);
        (GameLanguage lang, string code)[] langs =
        [
            (GameLanguage.Pt, "PT"),
            (GameLanguage.En, "EN"),
            (GameLanguage.De, "DE"),
            (GameLanguage.Ru, "RU")
        ];
        for (int i = 0; i < langs.Length; i++)
        {
            bool active = Loc.Current == langs[i].lang;
            DrawButton(new Rectangle(88 + i * 97, 344, 89, 40), langs[i].code,
                active ? GameConfig.AccentGold : GameConfig.TextMuted, true, 17, active);
        }

        DrawButton(new Rectangle(88, 398, 380, 42), Loc.LightBtn(atmo.Mode),
            atmo.Mode == HorrorMode.Nightmare ? GameConfig.AccentRed : GameConfig.AccentCyan, true, 18, false);
        DrawButton(new Rectangle(88, 448, 380, 42), Loc.AiBtn(session.Ai.Difficulty), GameConfig.AccentAmber, true, 18, false);

        DrawButton(new Rectangle(88, 498, 102, 38), Loc.SfxBtn(audio.SfxEnabled),
            audio.SfxEnabled ? GameConfig.AccentGreen : GameConfig.TextMuted, true, 16, audio.SfxEnabled);
        DrawButton(new Rectangle(198, 498, 102, 38), Loc.VoiceBtn(audio.VoiceEnabled),
            audio.VoiceEnabled ? GameConfig.AccentCyan : GameConfig.TextMuted, true, 16, audio.VoiceEnabled);
        DrawButton(new Rectangle(308, 498, 112, 38), Loc.MusicBtn(audio.MusicEnabled),
            audio.MusicEnabled && audio.HasMusic ? GameConfig.AccentGold : GameConfig.TextMuted, true, 16, audio.MusicEnabled && audio.HasMusic);
        DrawButton(new Rectangle(428, 498, 40, 38), audio.HasMusic ? ">>" : "--", GameConfig.AccentGold, audio.HasMusic, 16, false);

        DrawButton(new Rectangle(88, 552, 380, 46), Loc.MenuQuit, GameConfig.AccentRed, true, 18, false);

        float fs = FitFontSize(Loc.MenuFooter, 400, 15, FontWeight.Regular);
        _font.DrawCentered(Loc.MenuFooter, new Rectangle(76, 608, 404, 24), fs, GameConfig.TextMuted, FontWeight.Regular);
    }

    private void DrawTopLeftStats(GameSession session)
    {
        var box = new Rectangle(14, 14, 304, 122);
        DrawPanel(box, GameConfig.PanelBorder);
        _font.Draw(Loc.Chips, 28, 22, 16, GameConfig.TextMuted, FontWeight.Bold);
        _font.Draw($"{session.Chips}", 28, 40, 42, GameConfig.AccentGold, FontWeight.Display);

        int shownBet = session.ActiveBet > 0 && session.Phase is not GamePhase.Betting ? session.ActiveBet : session.SelectedBet;
        string betTxt = Loc.BetLabel(shownBet, session.KuramaActive && session.Phase is not GamePhase.Betting);
        _font.Draw(betTxt, 28, 94, FitFontSize(betTxt, 148, 19, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);

        _font.Draw(Loc.DeckLabel(session.Deck.Remaining), 182, 24, 16, GameConfig.TextMuted, FontWeight.Regular);
        _font.Draw(Loc.WinsLosses(session.Stats.Vitorias, session.Stats.Derrotas), 182, 54, 17, GameConfig.TextLight, FontWeight.Bold);
        _font.Draw(Loc.Streak(session.Stats.SequenciaAtual), 182, 88, 17, GameConfig.AccentGreen, FontWeight.Bold);
    }

    private void DrawBankDebtBadge(GameSession session)
    {
        bool urgent = session.Bank.RoundsLeft <= 1;
        float pulse = urgent ? (0.55f + 0.45f * MathF.Sin((float)Raylib.GetTime() * 8f)) : 1f;
        var border = new Color(GameConfig.AccentRed.R, GameConfig.AccentRed.G, GameConfig.AccentRed.B, (byte)(150 + 105 * pulse));

        DrawPanel(new Rectangle(14, 144, 304, 62), border);
        _font.Draw(Loc.DebtBadge(session.Bank.Debt), 28, 152, 18, GameConfig.AccentRed, FontWeight.Bold);
        string plazo = session.Bank.RoundsLeft <= 0 ? Loc.DebtDueNow : Loc.DebtRounds(session.Bank.RoundsLeft);
        _font.Draw(plazo, 28, 178, FitFontSize(plazo, 152, 16, FontWeight.Regular), urgent ? GameConfig.AccentAmber : GameConfig.TextMuted, FontWeight.Regular);

        bool canPay = session.Chips >= session.Bank.Debt && session.Phase is GamePhase.Betting or GamePhase.Resolution;
        DrawButton(new Rectangle(188, 157, 118, 36), Loc.BtnRepay, GameConfig.AccentGreen, canPay, 15, canPay);
    }

    private void DrawDialogueBubble(GameSession session, int sw)
    {
        float w = Math.Min(592, sw - 684);
        if (w < 260) w = 260;
        var box = new Rectangle(sw * 0.5f - w * 0.5f - 10, 14, w, 114);
        var moodCol = MoodColor(session.Dialogue.CurrentMood);
        DrawPanel(box, moodCol);

        Raylib.DrawCircle((int)box.X + 22, (int)box.Y + 23, 7f, moodCol);
        _font.Draw($"KAI-21  •  {Loc.MoodLabel(session.Dialogue.CurrentMood)}", box.X + 38, box.Y + 12, 17, moodCol, FontWeight.Bold);
        _font.DrawWrapped(session.Dialogue.VisibleText, box.X + 18, box.Y + 40, box.Width - 36, 19, 24, GameConfig.TextLight, FontWeight.Regular);
    }

    private void DrawTopRightControls(GameSession session, TableRenderer table, AudioManager audio, HorrorAtmosphere atmo, int sw)
    {
        DrawButton(new Rectangle(sw - 346, 14, 178, 38), Loc.AiBtn(session.Ai.Difficulty), GameConfig.AccentAmber, true, 16, false);
        DrawButton(new Rectangle(sw - 162, 14, 148, 38), $"{Loc.CameraLabel(table.CurrentCameraName)} [Tab]", GameConfig.AccentCyan, true, 16, false);

        DrawButton(new Rectangle(sw - 346, 58, 79, 32), Loc.SfxBtn(audio.SfxEnabled),
            audio.SfxEnabled ? GameConfig.AccentGreen : GameConfig.TextMuted, true, 15, audio.SfxEnabled);
        DrawButton(new Rectangle(sw - 261, 58, 79, 32), Loc.VoiceBtn(audio.VoiceEnabled),
            audio.VoiceEnabled ? GameConfig.AccentCyan : GameConfig.TextMuted, true, 15, audio.VoiceEnabled);
        DrawButton(new Rectangle(sw - 176, 58, 110, 32), Loc.MusicBtn(audio.MusicEnabled),
            audio.MusicEnabled && audio.HasMusic ? GameConfig.AccentGold : GameConfig.TextMuted, true, 15, audio.MusicEnabled && audio.HasMusic);
        DrawButton(new Rectangle(sw - 60, 58, 46, 32), audio.HasMusic ? ">>" : "--", GameConfig.AccentGold, audio.HasMusic, 16, false);

        DrawButton(new Rectangle(sw - 346, 96, 112, 30), Loc.BtnMenu, GameConfig.PanelBorder, true, 15, false);
        DrawButton(new Rectangle(sw - 228, 96, 102, 30), $"{Loc.ShortCode} [G]", GameConfig.AccentGold, true, 15, false);
        DrawButton(new Rectangle(sw - 120, 96, 106, 30), Loc.LightBtn(atmo.Mode),
            atmo.Mode == HorrorMode.Nightmare ? GameConfig.AccentRed : GameConfig.AccentCyan, true, 15, false);
    }

    private void DrawScores(GameSession session, int sw, int sh)
    {
        if (session.RobotHand.Count > 0)
        {
            bool holeHidden = session.RobotHand.Count >= 2 && session.RobotHand[1].FlipDeg > 45f;
            string label;
            if (holeHidden)
            {
                int upVal = session.RobotHand[0].Data.Tipo == "as" ? 11 : session.RobotHand[0].Data.ValorBaseBlackjack();
                label = $"KAI-21: {upVal} + ?";
            }
            else
            {
                var rs = BlackjackRules.Evaluate(session.RobotHand);
                label = $"KAI-21: {rs.Total}" + (rs.IsBust ? " (BUST)" : rs.IsSoft ? $" ({Loc.SoftTag})" : "");
            }

            var pill = new Rectangle(sw * 0.5f - 144, 138, 288, 44);
            DrawPanel(pill, new Color((byte)140, (byte)155, (byte)175, (byte)215));
            _font.DrawCentered(label, pill, FitFontSize(label, pill.Width - 20, 22, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
        }

        if (session.PlayerHand.Count > 0)
        {
            var ps = BlackjackRules.Evaluate(session.PlayerHand);
            string label = $"{Loc.You}: {ps.Total}" + (ps.IsBlackjack ? " (BJ!)" : ps.IsBust ? " (BUST)" : ps.IsSoft ? $" ({Loc.SoftTag})" : "");
            var pill = new Rectangle(sw * 0.5f - 150, sh - 208, 300, 46);
            DrawPanel(pill, ps.IsBust ? GameConfig.AccentRed : GameConfig.AccentGold);
            _font.DrawCentered(label, pill, FitFontSize(label, pill.Width - 20, 23, FontWeight.Bold), ps.IsBust ? GameConfig.AccentRed : GameConfig.AccentGold, FontWeight.Bold);
        }

        if (session.Phase == GamePhase.PlayerTurn && !string.IsNullOrEmpty(session.LastHint))
            _font.Draw(session.LastHint, 18, sh - 190, FitFontSize(session.LastHint, sw * 0.36f, 17, FontWeight.Regular), GameConfig.TextLight, FontWeight.Regular);
    }

    private void DrawActionBar(GameSession session, int sw, int sh)
    {
        if (session.Phase == GamePhase.Betting)
        {
            float bx = sw * 0.5f - 342;
            float by = sh - 150;
            for (int i = 0; i < GameConfig.BetPresets.Length; i++)
            {
                int v = GameConfig.BetPresets[i];
                bool enabled = v <= session.Chips;
                bool active = session.SelectedBet == v;
                DrawButton(new Rectangle(bx + i * 88, by + 3, 80, 46), $"{v}", active ? GameConfig.AccentGold : GameConfig.TextMuted, enabled, 20, active);
            }
            DrawButton(new Rectangle(bx + 364, by, 316, 52), Loc.BtnDeal, GameConfig.AccentGreen, session.Chips >= session.SelectedBet, 19, true);
        }
        else if (session.Phase == GamePhase.PlayerTurn)
        {
            float bx = sw * 0.5f - 284;
            float by = sh - 150;
            DrawButton(new Rectangle(bx, by, 184, 52), Loc.BtnHit, GameConfig.AccentGreen, !session.IsBusy, 19, !session.IsBusy);
            DrawButton(new Rectangle(bx + 194, by, 174, 52), Loc.BtnStand, GameConfig.AccentAmber, !session.IsBusy, 19, false);
            DrawButton(new Rectangle(bx + 378, by, 190, 52), Loc.BtnDouble, GameConfig.AccentCyan, session.CanDoubleDown, 19, false);
        }
    }

    private void DrawJokerBar(GameSession session, TableRenderer table, int sw, int sh)
    {
        float jw = Math.Min(232, (sw - 64) / 4f);
        float gap = 14;
        float startX = sw * 0.5f - (4 * jw + 3 * gap) * 0.5f;
        float jy = sh - 84;
        var mouse = Raylib.GetMousePosition();

        JokerState? hovered = null;

        for (int i = 0; i < session.JokerSystem.Jokers.Count; i++)
        {
            var j = session.JokerSystem.Jokers[i];
            var rect = new Rectangle(startX + i * (jw + gap), jy, jw, 70);
            bool uiHover = Raylib.CheckCollisionPointRec(mouse, rect);
            if (uiHover || table.HoveredJoker == j.Type) hovered = j;

            bool highlight = j.ActiveThisRound || uiHover || table.HoveredJoker == j.Type;
            var border = j.ActiveThisRound ? j.Accent : (j.Charges > 0 ? (highlight ? j.Accent : GameConfig.PanelBorder) : new Color((byte)90, (byte)95, (byte)104, (byte)170));
            DrawPanel(rect, border);

            string title = $"[{j.KeyNumber}] {Loc.JokerTitle(j.Type)}";
            _font.Draw(title, rect.X + 12, rect.Y + 9, FitFontSize(title, rect.Width - 62, 19, FontWeight.Bold),
                j.Charges > 0 || j.ActiveThisRound ? GameConfig.TextLight : GameConfig.TextMuted, FontWeight.Bold);
            string sub = j.ActiveThisRound
                ? Loc.ActiveTag
                : (session.Phase == GamePhase.Betting && j.Charges < j.MaxCharges ? Loc.RechargeTag(GameConfig.JokerRechargeCost) : Loc.JokerShort(j.Type));
            _font.Draw(sub, rect.X + 12, rect.Y + 38, FitFontSize(sub, rect.Width - 24, 16, FontWeight.Regular), j.ActiveThisRound ? j.Accent : GameConfig.TextMuted, FontWeight.Regular);

            for (int c = 0; c < j.MaxCharges; c++)
            {
                var dotCol = c < j.Charges ? j.Accent : new Color((byte)62, (byte)68, (byte)76, (byte)200);
                Raylib.DrawCircle((int)(rect.X + rect.Width - 18 - c * 18), (int)(rect.Y + 21), 6f, dotCol);
            }
        }

        if (hovered is not null)
        {
            float tw = Math.Min(780, sw - 40);
            var tip = new Rectangle(sw * 0.5f - tw * 0.5f, sh - 258, tw, 40);
            DrawPanel(tip, hovered.Accent);
            string desc = $"{Loc.JokerTitle(hovered.Type)}: {Loc.JokerDesc(hovered.Type)}";
            _font.DrawCentered(desc, tip, FitFontSize(desc, tip.Width - 24, 17, FontWeight.Regular), GameConfig.TextLight, FontWeight.Regular);
        }
    }

    private void DrawInspectedCardPanel(GameSession session, SceneAssets assets)
    {
        var card = session.InspectedCard!;
        float cardY = session.Bank.HasActiveDebt ? 216 : 148;
        var box = new Rectangle(14, cardY, 196, 314);
        var accent = session.SelectedPlayerCardIndex.HasValue ? GameConfig.AccentGold : GameConfig.AccentCyan;
        DrawPanel(box, accent);

        _font.Draw(session.InspectedOwner, box.X + 12, box.Y + 10, 16, accent, FontWeight.Bold);
        DrawButton(new Rectangle(box.X + box.Width - 36, box.Y + 8, 28, 28), "X", GameConfig.TextMuted, true, 15, false);

        var tex = assets.GetCardTexture(card.Data);
        Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, tex.Height),
            new Rectangle(box.X + 34, box.Y + 42, 128, 178), Vector2.Zero, 0f, Color.White);

        _font.DrawCentered(card.Data.Nome, new Rectangle(box.X + 6, box.Y + 224, box.Width - 12, 22), FitFontSize(card.Data.Nome, box.Width - 18, 17, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
        string valTxt = card.Data.Tipo == "as" ? Loc.CardValueAce : Loc.CardValuePts(card.Data.ValorBaseBlackjack());
        _font.DrawCentered(valTxt, new Rectangle(box.X + 6, box.Y + 244, box.Width - 12, 20), 16, GameConfig.TextMuted, FontWeight.Regular);

        if (session.SelectedPlayerCardIndex.HasValue && session.CanOrochimaruSwapNow)
            DrawButton(new Rectangle(box.X + 12, box.Y + 266, box.Width - 24, 36), Loc.BtnSwap, GameConfig.AccentPurple, true, 16, true);
    }

    private void DrawItachiPreview(SceneAssets assets, CartaDto topCard, int sw)
    {
        var box = new Rectangle(sw - 178, 138, 164, 248);
        DrawPanel(box, GameConfig.AccentCyan);
        _font.DrawCentered(Loc.NextCard, new Rectangle(box.X + 4, box.Y + 8, box.Width - 8, 22), FitFontSize(Loc.NextCard, box.Width - 14, 15, FontWeight.Bold), GameConfig.AccentCyan, FontWeight.Bold);

        var tex = assets.GetCardTexture(topCard);
        Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, tex.Height),
            new Rectangle(box.X + 20, box.Y + 34, 124, 174), Vector2.Zero, 0f, Color.White);
        _font.DrawCentered(topCard.Nome, new Rectangle(box.X + 4, box.Y + 214, box.Width - 8, 24), FitFontSize(topCard.Nome, box.Width - 14, 16, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
    }

    private void DrawBankOfferOverlay(GameSession session, int sw, int sh)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)10, (byte)4, (byte)6, (byte)176));
        var panel = new Rectangle(sw * 0.5f - 340, sh * 0.5f - 130, 680, 274);
        DrawPanel(panel, GameConfig.AccentRed);

        _font.DrawCentered(Loc.BankTitle, new Rectangle(panel.X + 16, panel.Y + 24, panel.Width - 32, 44), FitFontSize(Loc.BankTitle, panel.Width - 40, 34, FontWeight.Display), GameConfig.AccentGold, FontWeight.Display);
        string terms = Loc.BankOfferTerms(GameConfig.BankLoanAmount, session.Bank.NextLoanDebt, GameConfig.BankLoanInterestPercent);
        _font.DrawCentered(terms, new Rectangle(panel.X + 16, panel.Y + 78, panel.Width - 32, 30), FitFontSize(terms, panel.Width - 40, 19, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
        string meta = Loc.BankOfferMeta(GameConfig.BankLoanRounds, session.Bank.LoansRemaining, GameConfig.BankMaxLoansPerMatch);
        _font.DrawCentered(meta, new Rectangle(panel.X + 16, panel.Y + 114, panel.Width - 32, 26), FitFontSize(meta, panel.Width - 40, 17, FontWeight.Regular), GameConfig.TextMuted, FontWeight.Regular);
        _font.DrawCentered(Loc.BankWarning, new Rectangle(panel.X + 16, panel.Y + 144, panel.Width - 32, 24), FitFontSize(Loc.BankWarning, panel.Width - 40, 17, FontWeight.Bold), GameConfig.AccentRed, FontWeight.Bold);

        DrawButton(new Rectangle(sw * 0.5f - 314, sh * 0.5f + 60, 310, 52), Loc.BankAccept(GameConfig.BankLoanAmount), GameConfig.AccentGreen, true, 18, true);
        DrawButton(new Rectangle(sw * 0.5f + 10, sh * 0.5f + 60, 304, 52), Loc.BankRefuse, GameConfig.AccentRed, true, 18, false);
    }

    private void DrawKillOverlay(GameSession session, int sw, int sh)
    {
        if (session.KillTimer < 2.25f) return;

        float u = Math.Clamp((session.KillTimer - 2.25f) / 0.55f, 0f, 1f);
        byte alpha = (byte)(220 * u);
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)8, (byte)0, (byte)2, alpha));

        var red = new Color((byte)242, (byte)36, (byte)42, (byte)(255 * u));
        var white = new Color((byte)238, (byte)228, (byte)228, (byte)(235 * u));
        _font.DrawCentered(Loc.YouDied, new Rectangle(0, sh * 0.5f - 70, sw, 68), 48, red, FontWeight.Display);
        _font.DrawCentered(session.DeathReasonText, new Rectangle(0, sh * 0.5f + 8, sw, 34), 21, white, FontWeight.Bold);
    }

    private void DrawOutcomeOverlay(GameSession session, int sw, int sh)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color((byte)8, (byte)10, (byte)14, (byte)148));
        var panel = new Rectangle(sw * 0.5f - 320, sh * 0.5f - 118, 640, 256);

        if (session.Phase == GamePhase.GameOver)
        {
            DrawPanel(panel, GameConfig.AccentRed);
            _font.DrawCentered(Loc.GameOverTitle, new Rectangle(panel.X + 16, panel.Y + 26, panel.Width - 32, 46), 38, GameConfig.AccentRed, FontWeight.Display);
            _font.DrawCentered(session.DeathReasonText, new Rectangle(panel.X + 16, panel.Y + 78, panel.Width - 32, 28), FitFontSize(session.DeathReasonText, panel.Width - 40, 19, FontWeight.Bold), GameConfig.TextLight, FontWeight.Bold);
            string stats = Loc.StatsLine(session.Stats.Rodadas, session.Stats.MelhorSequencia, session.Stats.PicoFichas);
            _font.DrawCentered(stats, new Rectangle(panel.X + 16, panel.Y + 114, panel.Width - 32, 28), FitFontSize(stats, panel.Width - 40, 18, FontWeight.Regular), GameConfig.TextMuted, FontWeight.Regular);
            DrawButton(new Rectangle(sw * 0.5f - 175, sh * 0.5f + 62, 350, 54), Loc.BtnRestart, GameConfig.AccentGold, true, 20, true);
            return;
        }

        var col = session.LastDelta > 0 ? GameConfig.AccentGreen : session.LastDelta < 0 ? GameConfig.AccentRed : GameConfig.AccentAmber;
        DrawPanel(panel, col);
        string title = Loc.OutcomeTitle(session.Outcome);
        _font.DrawCentered(title, new Rectangle(panel.X + 16, panel.Y + 26, panel.Width - 32, 42), FitFontSize(title, panel.Width - 40, 34, FontWeight.Display), col, FontWeight.Display);

        _font.DrawCentered(Loc.DeltaChips(session.LastDelta), new Rectangle(panel.X + 16, panel.Y + 80, panel.Width - 32, 38), 32, GameConfig.TextLight, FontWeight.Display);

        var pScore = BlackjackRules.Evaluate(session.PlayerHand).Total;
        var rScore = BlackjackRules.Evaluate(session.RobotHand).Total;
        _font.DrawCentered($"{Loc.You}: {pScore}   ×   KAI-21: {rScore}", new Rectangle(panel.X + 16, panel.Y + 128, panel.Width - 32, 28), 21, GameConfig.TextMuted, FontWeight.Bold);

        DrawButton(new Rectangle(sw * 0.5f - 175, sh * 0.5f + 62, 350, 54), Loc.BtnNextRound, GameConfig.AccentGreen, true, 20, true);
    }

    private void DrawToast(string text, int sw)
    {
        float fs = FitFontSize(text, sw - 120, 19, FontWeight.Bold);
        float w = Math.Max(280, _font.Measure(text, fs, FontWeight.Bold).X + 44);
        var rect = new Rectangle(sw * 0.5f - w * 0.5f, 190, w, 40);
        DrawPanel(rect, GameConfig.AccentGold);
        _font.DrawCentered(text, rect, fs, GameConfig.AccentGold, FontWeight.Bold);
    }

    private void DrawHoverTooltip(string text, int sw, int sh)
    {
        var m = Raylib.GetMousePosition();
        float w = _font.Measure(text, 16, FontWeight.Bold).X + 26;
        float h = 32;
        float x = Math.Clamp(m.X + 16, 12, sw - w - 12);
        float y = Math.Clamp(m.Y - 38, 12, sh - h - 12);
        var rect = new Rectangle(x, y, w, h);
        DrawPanel(rect, GameConfig.AccentGold);
        _font.DrawCentered(text, rect, 16, GameConfig.TextLight, FontWeight.Bold);
    }

    private float FitFontSize(string text, float maxWidth, float preferredSize, FontWeight weight = FontWeight.Bold)
    {
        float s = preferredSize;
        while (s > 15f && _font.Measure(text, s, weight).X > maxWidth)
            s -= 1f;
        return s;
    }

    private void DrawButton(Rectangle rect, string text, Color accent, bool enabled, float fontSize, bool filled)
    {
        bool hover = enabled && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), rect);
        Color bg = !enabled
            ? new Color((byte)28, (byte)32, (byte)38, (byte)170)
            : filled
                ? new Color(accent.R, accent.G, accent.B, (byte)(hover ? 95 : 58))
                : new Color((byte)18, (byte)24, (byte)32, (byte)(hover ? 238 : 214));
        Color border = enabled ? accent : new Color((byte)90, (byte)96, (byte)106, (byte)140);

        Raylib.DrawRectangleRounded(rect, 0.22f, 8, bg);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.22f, 8, hover ? 2.2f : 1.5f, border);
        float fs = FitFontSize(text, rect.Width - 16, fontSize, FontWeight.Bold);
        _font.DrawCentered(text, rect, fs, enabled ? GameConfig.TextLight : GameConfig.TextMuted, FontWeight.Bold);
    }

    private static void DrawPanel(Rectangle rect, Color border)
    {
        Raylib.DrawRectangleRounded(rect, 0.16f, 8, GameConfig.PanelBg);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.16f, 8, 1.5f, border);
    }

    private void CheckHit(Vector2 mouse, Rectangle rect, bool click, AudioManager audio, Action onClick)
    {
        if (!Raylib.CheckCollisionPointRec(mouse, rect)) return;
        PointerOverUi = true;
        if (click)
        {
            audio.PlaySfx("ui_click", 0.55f);
            onClick();
        }
    }

    private static Color MoodColor(RobotMood mood) => mood switch
    {
        RobotMood.Thinking => GameConfig.AccentAmber,
        RobotMood.Confident => GameConfig.AccentGreen,
        RobotMood.Surprised => GameConfig.AccentPurple,
        RobotMood.Alert => GameConfig.AccentRed,
        _ => GameConfig.AccentCyan
    };
}