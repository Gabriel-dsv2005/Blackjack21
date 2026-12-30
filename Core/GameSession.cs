using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.Core;

public sealed class GameSession
{
    private sealed class ScheduledAction
    {
        public float Remaining;
        public required Action Callback;
    }

    public const float KillDuration = 3.9f;

    public SceneLayout Layout { get; }
    public DeckManager Deck { get; }
    public JokerSystem JokerSystem { get; } = new();
    public BankSystem Bank { get; } = new();
    public RobotAI Ai { get; } = new();
    public DialogueSystem Dialogue { get; } = new();
    public GameStats Stats { get; } = new();

    public GamePhase Phase { get; private set; } = GamePhase.MainMenu;
    public RoundOutcome Outcome { get; private set; } = RoundOutcome.None;
    public DeathReason LastDeathReason { get; private set; } = DeathReason.None;
    public bool RequestQuit { get; set; }
    public bool RequestOpenLan { get; set; }
    public bool HasActiveMatch => _startedMatch && _phaseBeforeMenu != GamePhase.GameOver;

    public int Chips { get; private set; } = GameConfig.StartingChips;
    public int SelectedBet { get; private set; } = GameConfig.DefaultBet;
    public int ActiveBet { get; private set; }
    public int LastDelta { get; private set; }

    public bool KuramaActive { get; private set; }
    public bool GaaraShieldActive { get; private set; }
    public bool ItachiPeekActive { get; private set; }
    public bool RobotMasterSwapUsed { get; private set; }
    public bool IsBusy => _schedule.Count > 0;

    public float ScreenShake { get; private set; }
    public float ShieldFlashTimer { get; private set; }
    public float OutcomeBannerTimer { get; private set; }
    public string StatusToast { get; private set; } = "";
    public float StatusToastTimer { get; private set; }
    public string LastHint { get; private set; } = "";

    public float KillTimer { get; private set; }
    public float KillDanger { get; private set; }
    public float KillBlackout { get; private set; }
    public float KillFlash { get; private set; }
    public bool IsKillActive => Phase == GamePhase.KillSequence;
    public float KillProgress => IsKillActive ? Math.Clamp(KillTimer / KillDuration, 0f, 1f) : 0f;

    public string DeathReasonText => Loc.DeathReasonText(LastDeathReason);

    public Card3D? InspectedCard { get; private set; }
    public int? SelectedPlayerCardIndex { get; private set; }
    public string InspectedOwner { get; private set; } = "";

    public List<Card3D> PlayerHand { get; } = [];
    public List<Card3D> RobotHand { get; } = [];
    public List<Card3D> FlyingDiscard { get; } = [];

    public Vector3 DeckBasePos { get; }
    public Vector3 DiscardPos { get; }
    public Vector3 PlayerCenter { get; }
    public Vector3 RobotCenter { get; }
    public float DeckHeightMax { get; }

    private readonly List<ScheduledAction> _schedule = [];
    private readonly CartaDto _versoDto;
    private readonly AudioManager? _audio;
    private GamePhase _phaseBeforeMenu = GamePhase.Betting;
    private bool _startedMatch;
    private float _robotThinkPulse;
    private bool _killLungeSfxPlayed;
    private bool _killImpactSfxPlayed;

    public GameSession(CartasCatalogo catalogo, SceneLayout layout, AudioManager? audio = null)
    {
        Layout = layout;
        _audio = audio;
        var playable = catalogo.Cartas.Where(c => c.IsJogavel).ToList();
        Deck = new DeckManager(playable);
        _versoDto = catalogo.Cartas.First(c => c.Tipo == "verso");

        DeckBasePos = SceneLayout.ToVec3(layout.Ancoras.BaralhoBaseRaylib, new Vector3(-0.48f, 0.76f, -0.02f));
        DiscardPos = SceneLayout.ToVec3(layout.Ancoras.DescarteRaylib, new Vector3(-0.68f, 0.76f, -0.02f));
        PlayerCenter = SceneLayout.ToVec3(layout.Ancoras.MaoJogadorCentroRaylib, new Vector3(-0.06f, 0.7612f, 0.26f));
        RobotCenter = SceneLayout.ToVec3(layout.Ancoras.MaoRoboCentroRaylib, new Vector3(0.0f, 0.7612f, -0.26f));
        DeckHeightMax = layout.Ancoras.BaralhoAlturaMax;

        Dialogue.LineSpoken += (cat, idx) =>
        {
            if (_audio is null) return;
            if (!_audio.TryPlayVoice(cat, idx))
                _audio.PlaySfx("robot_blip", 0.32f, 0.95f + Random.Shared.NextSingle() * 0.14f);
        };

        InitJokerStandCards(catalogo);
        Loc.SetLanguage(GameLanguage.Pt);
        Dialogue.SetLanguage(Loc.Code);
        _audio?.SetVoiceLanguage(Loc.Code);
        Dialogue.Say("intro", RobotMood.Calm);
    }

    public CartaDto VersoDto => _versoDto;
    public float CurrentDeckHeight => DeckHeightMax * Math.Clamp(Deck.Remaining / (float)Math.Max(1, Deck.TotalCards), 0.04f, 1.0f);
    public Vector3 DeckTopSpawnPos => new(DeckBasePos.X, DeckBasePos.Y + CurrentDeckHeight + 0.004f, DeckBasePos.Z);
    public float RobotThinkPulse => _robotThinkPulse;

    public bool CanOrochimaruSwapNow =>
        Phase == GamePhase.PlayerTurn && !IsBusy && PlayerHand.Count > 0 && JokerSystem.Get(JokerType.Orochimaru).Charges > 0;

    private void InitJokerStandCards(CartasCatalogo catalogo)
    {
        foreach (var j in JokerSystem.Jokers)
        {
            var dto = catalogo.Cartas.FirstOrDefault(c => c.Id == j.CardId);
            var slot = Layout.Ancoras.Coringas.FirstOrDefault(s => s.Id == j.CardId);
            if (dto is null || slot is null) continue;

            var pos = SceneLayout.ToVec3(slot.PosicaoRaylib, new Vector3(0.3f, 0.855f, 0.01f));
            j.StandCard = new Card3D(dto, pos, 0f)
            {
                TiltXDeg = slot.RotacaoXGraus,
                GlowColor = j.Accent
            };
        }
    }

    public void SetLanguage(GameLanguage lang)
    {
        Loc.SetLanguage(lang);
        Dialogue.SetLanguage(Loc.Code);
        _audio?.SetVoiceLanguage(Loc.Code);

        if (Phase is GamePhase.MainMenu or GamePhase.Betting)
            Dialogue.Say("intro", RobotMood.Calm);
        else
            ShowToast(Loc.ToastLangChanged);
    }

    public void CycleLanguage()
    {
        SetLanguage(Loc.CycleLanguage());
    }

    public void StartFromMenu()
    {
        if (HasActiveMatch)
        {
            ResumeFromMenu();
            return;
        }
        _startedMatch = true;
        _phaseBeforeMenu = GamePhase.Betting;
        Phase = GamePhase.Betting;
        _audio?.PlaySfx("shuffle", 0.72f);
        Dialogue.Say("intro", RobotMood.Calm);
    }

    public void ResumeFromMenu()
    {
        if (Phase != GamePhase.MainMenu) return;
        Phase = _phaseBeforeMenu;
    }

    public void ReturnToMenu()
    {
        if (Phase is GamePhase.MainMenu or GamePhase.KillSequence) return;
        _phaseBeforeMenu = Phase;
        Phase = GamePhase.MainMenu;
    }

    public void Update(float dt)
    {
        Dialogue.Update(dt);
        JokerSystem.UpdateTimers(dt);

        if (StatusToastTimer > 0f) StatusToastTimer = Math.Max(0f, StatusToastTimer - dt);

        if (Phase == GamePhase.MainMenu)
        {
            foreach (var j in JokerSystem.Jokers)
                j.StandCard?.Update(dt);
            return;
        }

        if (Phase == GamePhase.KillSequence)
        {
            UpdateKillSequence(dt);
            return;
        }

        if (ScreenShake > 0f) ScreenShake = Math.Max(0f, ScreenShake - dt * 4.5f);
        if (ShieldFlashTimer > 0f) ShieldFlashTimer = Math.Max(0f, ShieldFlashTimer - dt * 2.2f);
        if (OutcomeBannerTimer > 0f) OutcomeBannerTimer = Math.Max(0f, OutcomeBannerTimer - dt);
        if (KillFlash > 0f && Phase != GamePhase.GameOver) KillFlash = Math.Max(0f, KillFlash - dt * 2.5f);

        if (Phase == GamePhase.RobotTurn) _robotThinkPulse += dt * 4f;
        else _robotThinkPulse = 0f;

        if (_schedule.Count > 0)
        {
            var due = new List<Action>();
            for (int i = _schedule.Count - 1; i >= 0; i--)
            {
                _schedule[i].Remaining -= dt;
                if (_schedule[i].Remaining <= 0f)
                {
                    due.Add(_schedule[i].Callback);
                    _schedule.RemoveAt(i);
                }
            }
            for (int i = due.Count - 1; i >= 0; i--)
                due[i]();
        }

        foreach (var c in PlayerHand) c.Update(dt);
        foreach (var c in RobotHand) c.Update(dt);
        foreach (var j in JokerSystem.Jokers)
        {
            if (j.StandCard is null) continue;
            j.StandCard.IsActiveGlow = j.ActiveThisRound || j.PulseTimer > 0f;
            j.StandCard.IsDimmed = j.Charges <= 0 && !j.ActiveThisRound;
            j.StandCard.Scale = 1f + j.StandCard.HoverAmount * 0.09f;
            j.StandCard.Update(dt);
        }

        for (int i = FlyingDiscard.Count - 1; i >= 0; i--)
        {
            FlyingDiscard[i].Update(dt);
            if (!FlyingDiscard[i].IsMoving)
                FlyingDiscard.RemoveAt(i);
        }

        UpdateHint();
    }

    public void AcceptBankLoan()
    {
        if (Phase != GamePhase.BankOffer) return;
        int amount = Bank.TakeLoan();
        if (amount <= 0)
        {
            TriggerKillSequence(DeathReason.BankruptMaxLoans);
            return;
        }

        Chips += amount;
        SelectedBet = Math.Clamp(GameConfig.DefaultBet, GameConfig.MinBet, Chips);
        if (Chips > Stats.PicoFichas) Stats.PicoFichas = Chips;
        Phase = GamePhase.Betting;

        _audio?.PlaySfx("chip_clink", 0.90f, 0.78f);
        Dialogue.Say("bank_loan_taken", RobotMood.Alert);
        ShowToast(Loc.ToastLoanTaken(amount, Bank.Debt));
    }

    public void RefuseBankLoan()
    {
        if (Phase != GamePhase.BankOffer) return;
        TriggerKillSequence(DeathReason.RefusedBank);
    }

    public void RepayBankDebt()
    {
        if (Phase is not (GamePhase.Betting or GamePhase.Resolution)) return;
        if (!Bank.TryRepay(Chips, out int remaining))
        {
            _audio?.PlaySfx("bust_buzz", 0.45f, 1.2f);
            ShowToast(Loc.ToastNeedChips(Bank.Debt));
            return;
        }

        Chips = remaining;
        if (SelectedBet > Chips && Chips >= GameConfig.MinBet)
            SelectedBet = Math.Max(GameConfig.MinBet, (Chips / 25) * 25);

        _audio?.PlaySfx("cash_win", 0.85f, 1.05f);
        Dialogue.Say("bank_paid", RobotMood.Calm);
        ShowToast(Loc.ToastDebtPaid);
    }

    public void TriggerKillSequence(DeathReason reason)
    {
        _schedule.Clear();
        ClearCardSelection();
        LastDeathReason = reason;
        Phase = GamePhase.KillSequence;
        KillTimer = 0f;
        KillDanger = 1.0f;
        KillBlackout = 0.88f;
        KillFlash = 0.0f;
        _killLungeSfxPlayed = false;
        _killImpactSfxPlayed = false;

        _audio?.PlaySfx("joker_kurama", 0.95f, 0.52f);
        Dialogue.Say("death_kill", RobotMood.Alert);
    }

    private void UpdateKillSequence(float dt)
    {
        KillTimer += dt;

        if (KillTimer < 0.65f)
        {
            KillDanger = 1.0f;
            KillBlackout = 0.88f;
            KillFlash = 0.0f;
            ScreenShake = 0.16f;
        }
        else if (KillTimer < 1.55f)
        {
            KillDanger = 1.0f;
            KillBlackout = MathF.Sin(KillTimer * 44f) > 0.1f ? 0.92f : 0.24f;
            KillFlash = 0.08f;
            ScreenShake = 0.28f;
        }
        else if (KillTimer < 2.25f)
        {
            if (!_killLungeSfxPlayed)
            {
                _killLungeSfxPlayed = true;
                _audio?.PlaySfx("bust_buzz", 1.0f, 0.52f);
                _audio?.PlaySfx("gaara_block", 0.95f, 0.55f);
            }
            float u = (KillTimer - 1.55f) / 0.70f;
            KillDanger = 1.0f;
            KillBlackout = 0.18f * (1f - u);
            KillFlash = u * 0.75f;
            ScreenShake = 0.48f + u * 0.95f;
        }
        else if (KillTimer < KillDuration)
        {
            if (!_killImpactSfxPlayed)
            {
                _killImpactSfxPlayed = true;
                _audio?.PlaySfx("cash_loss", 1.0f, 0.50f);
                _audio?.PlaySfx("bust_buzz", 1.0f, 0.50f);
            }
            float u = (KillTimer - 2.25f) / (KillDuration - 2.25f);
            KillDanger = 1.0f;
            KillBlackout = 0.98f;
            KillFlash = Math.Clamp(1.0f - u * 0.62f, 0.36f, 1.0f);
            ScreenShake = Math.Max(0f, 0.85f * (1f - u * 1.4f));
        }
        else
        {
            KillDanger = 0.95f;
            KillBlackout = 0.42f;
            KillFlash = 0.20f;
            ScreenShake = 0f;
            Phase = GamePhase.GameOver;
        }
    }

    public void SelectPlayerCard(int index)
    {
        if (Phase is GamePhase.MainMenu or GamePhase.KillSequence or GamePhase.BankOffer) return;
        if (index < 0 || index >= PlayerHand.Count) return;

        if (SelectedPlayerCardIndex == index)
        {
            ClearCardSelection();
            return;
        }

        ClearSelectionFlags();
        SelectedPlayerCardIndex = index;
        var card = PlayerHand[index];
        card.IsSelected = true;
        card.GlowColor = GameConfig.AccentGold;
        InspectedCard = card;
        InspectedOwner = Loc.YourHand;
        _audio?.PlaySfx("ui_click", 0.50f, 1.15f);
    }

    public void InspectRobotCard(int index)
    {
        if (Phase is GamePhase.MainMenu or GamePhase.KillSequence or GamePhase.BankOffer) return;
        if (index < 0 || index >= RobotHand.Count) return;
        var card = RobotHand[index];
        if (card.FlipDeg > 45f) return;

        if (ReferenceEquals(InspectedCard, card))
        {
            ClearCardSelection();
            return;
        }

        ClearSelectionFlags();
        SelectedPlayerCardIndex = null;
        card.IsSelected = true;
        card.GlowColor = GameConfig.AccentCyan;
        InspectedCard = card;
        InspectedOwner = "KAI-21";
        _audio?.PlaySfx("ui_click", 0.50f, 0.95f);
    }

    public void ClearCardSelection()
    {
        ClearSelectionFlags();
        SelectedPlayerCardIndex = null;
        InspectedCard = null;
        InspectedOwner = "";
    }

    private void ClearSelectionFlags()
    {
        foreach (var c in PlayerHand) c.IsSelected = false;
        foreach (var c in RobotHand) c.IsSelected = false;
    }

    public void HandleDeckClick()
    {
        if (Phase == GamePhase.PlayerTurn && !IsBusy) PlayerHit();
        else if (Phase == GamePhase.Betting) StartRound();
    }

    public void HandleJokerClick(JokerType type)
    {
        if (Phase == GamePhase.PlayerTurn) ActivateJoker(type);
        else if (Phase == GamePhase.Betting) BuyJokerRecharge(type);
    }

    public void HandleKeyboard()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.G))
        {
            CycleLanguage();
            return;
        }

        if (Phase == GamePhase.MainMenu)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                StartFromMenu();
            else if (Raylib.IsKeyPressed(KeyboardKey.Escape) && HasActiveMatch)
                ResumeFromMenu();
            else if (Raylib.IsKeyPressed(KeyboardKey.F))
                CycleAiDifficulty();
            return;
        }

        if (Phase != GamePhase.KillSequence && Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            ReturnToMenu();
            return;
        }

        bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
        if (shift && Raylib.IsKeyPressed(KeyboardKey.K) && Phase != GamePhase.KillSequence)
        {
            TriggerKillSequence(DeathReason.TestPreview);
            return;
        }

        if (Phase == GamePhase.KillSequence)
        {
            if (KillTimer > 2.4f && (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter)))
            {
                KillFlash = 0.20f;
                KillBlackout = 0.42f;
                Phase = GamePhase.GameOver;
            }
            return;
        }

        if (Phase == GamePhase.BankOffer)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                AcceptBankLoan();
            else if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
                RefuseBankLoan();
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.F))
            CycleAiDifficulty();

        if (Raylib.IsKeyPressed(KeyboardKey.R) && Phase == GamePhase.GameOver)
        {
            StartNewMatch();
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.B) && Bank.HasActiveDebt && Chips >= Bank.Debt &&
            Phase is GamePhase.Betting or GamePhase.Resolution)
        {
            RepayBankDebt();
            return;
        }

        if (Phase == GamePhase.Betting)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd))
                AdjustBet(25);
            if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract))
                AdjustBet(-25);
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                StartRound();
            return;
        }

        if (Phase == GamePhase.Resolution)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                ReturnToBetting();
            return;
        }

        if (Phase == GamePhase.PlayerTurn && !IsBusy)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.H)) PlayerHit();
            else if (Raylib.IsKeyPressed(KeyboardKey.S)) PlayerStand();
            else if (Raylib.IsKeyPressed(KeyboardKey.D)) PlayerDoubleDown();
            else if (Raylib.IsKeyPressed(KeyboardKey.One)) ActivateJoker(JokerType.Kurama);
            else if (Raylib.IsKeyPressed(KeyboardKey.Two)) ActivateJoker(JokerType.Orochimaru);
            else if (Raylib.IsKeyPressed(KeyboardKey.Three)) ActivateJoker(JokerType.Gaara);
            else if (Raylib.IsKeyPressed(KeyboardKey.Four)) ActivateJoker(JokerType.Itachi);
        }
    }

    public void AdjustBet(int delta)
    {
        if (Phase != GamePhase.Betting) return;
        SetBet(SelectedBet + delta);
    }

    public void SetBet(int value)
    {
        if (Phase != GamePhase.Betting) return;
        int maxAllowed = Math.Min(GameConfig.MaxBet, Math.Max(GameConfig.MinBet, Chips));
        int next = Math.Clamp(value, Math.Min(GameConfig.MinBet, Chips), maxAllowed);
        if (next != SelectedBet)
            _audio?.PlaySfx("chip_clink", 0.7f, 0.94f + Random.Shared.NextSingle() * 0.16f);
        SelectedBet = next;
        if (SelectedBet >= 200)
            Dialogue.Say("bet_high", RobotMood.Surprised);
    }

    public void CycleAiDifficulty()
    {
        var diff = Ai.CycleDifficulty();
        string key = diff switch
        {
            AiDifficulty.Justo => "ai_mode_justo",
            AiDifficulty.Mestre => "ai_mode_mestre",
            _ => "ai_mode_estrategista"
        };
        Dialogue.Say(key, diff == AiDifficulty.Mestre ? RobotMood.Alert : RobotMood.Calm);
        ShowToast(Loc.AiBtn(diff));
    }

    public void BuyJokerRecharge(JokerType type)
    {
        if (Phase != GamePhase.Betting) return;
        var j = JokerSystem.Get(type);
        if (j.Charges >= j.MaxCharges || Chips < GameConfig.JokerRechargeCost) return;

        Chips -= GameConfig.JokerRechargeCost;
        j.Charges++;
        j.PulseTimer = 1.2f;
        _audio?.PlaySfx("chip_clink", 0.85f, 1.15f);
        Dialogue.Say("buy_charge", RobotMood.Thinking);
        ShowToast(Loc.ToastBuyCharge(type, GameConfig.JokerRechargeCost));
    }

    public void StartNewMatch()
    {
        _schedule.Clear();
        ClearCardSelection();
        DiscardTableCards();
        Deck.ResetAndShuffle();
        JokerSystem.ResetForNewMatch();
        Bank.Reset();

        _startedMatch = true;
        _phaseBeforeMenu = GamePhase.Betting;

        Chips = GameConfig.StartingChips;
        SelectedBet = GameConfig.DefaultBet;
        ActiveBet = 0;
        LastDelta = 0;
        Outcome = RoundOutcome.None;
        LastDeathReason = DeathReason.None;
        RobotMasterSwapUsed = false;
        KillTimer = 0f;
        KillDanger = 0f;
        KillBlackout = 0f;
        KillFlash = 0f;

        Stats.Rodadas = 0;
        Stats.Vitorias = 0;
        Stats.Derrotas = 0;
        Stats.Empates = 0;
        Stats.Blackjacks = 0;
        Stats.SequenciaAtual = 0;
        Stats.MelhorSequencia = 0;
        Stats.PicoFichas = GameConfig.StartingChips;

        Phase = GamePhase.Betting;
        _audio?.PlaySfx("shuffle", 0.8f);
        Dialogue.Say("intro", RobotMood.Calm);
    }

    public void StartRound()
    {
        if (Phase != GamePhase.Betting || Chips < SelectedBet || SelectedBet <= 0) return;

        _schedule.Clear();
        ClearCardSelection();
        DiscardTableCards();
        JokerSystem.ResetRoundFlags();

        KuramaActive = false;
        GaaraShieldActive = false;
        ItachiPeekActive = false;
        Outcome = RoundOutcome.None;
        LastDelta = 0;

        ActiveBet = SelectedBet;
        Chips -= ActiveBet;

        if (Deck.EnsureCards(GameConfig.ReshuffleThreshold))
        {
            _audio?.PlaySfx("shuffle", 0.9f);
            Dialogue.Say("reshuffle", RobotMood.Thinking);
            ShowToast(Loc.ToastReshuffled);
        }
        else if ((Bank.HasActiveDebt || Chips < 300) && Random.Shared.NextSingle() < 0.45f)
        {
            _audio?.PlaySfx("chip_clink", 0.85f, 0.84f);
            Dialogue.Say("horror_tension", RobotMood.Alert);
        }
        else
        {
            _audio?.PlaySfx("chip_clink", 0.85f, 0.96f);
            Dialogue.Say("deal", RobotMood.Calm);
        }

        Phase = GamePhase.Dealing;

        Schedule(0.10f, () => DealCardTo(PlayerHand, PlayerCenter, faceUp: true));
        Schedule(0.36f, () => DealCardTo(RobotHand, RobotCenter, faceUp: true));
        Schedule(0.62f, () => DealCardTo(PlayerHand, PlayerCenter, faceUp: true));
        Schedule(0.88f, () => DealCardTo(RobotHand, RobotCenter, faceUp: false));
        Schedule(1.32f, CheckInitialNaturals);
    }

    public void ReturnToBetting()
    {
        if (Phase != GamePhase.Resolution) return;
        ClearCardSelection();
        DiscardTableCards();
        JokerSystem.ResetRoundFlags();
        KuramaActive = false;
        GaaraShieldActive = false;
        ItachiPeekActive = false;
        Outcome = RoundOutcome.None;

        if (Bank.HasActiveDebt && Bank.RoundsLeft <= 0)
        {
            if (Bank.TryRepay(Chips, out int remaining))
            {
                Chips = remaining;
                _audio?.PlaySfx("cash_win", 0.80f, 0.92f);
                Dialogue.Say("bank_paid", RobotMood.Calm);
                ShowToast(Loc.ToastBankAutoPaid);
            }
            else
            {
                TriggerKillSequence(DeathReason.DebtDefault);
                return;
            }
        }

        if (Chips < GameConfig.MinBet)
        {
            if (Bank.HasActiveDebt)
            {
                TriggerKillSequence(DeathReason.DebtDefault);
                return;
            }
            if (Bank.CanTakeLoan)
            {
                Phase = GamePhase.BankOffer;
                _audio?.PlaySfx("robot_blip", 0.85f, 0.55f);
                Dialogue.Say("bank_offer", RobotMood.Alert);
                return;
            }
            TriggerKillSequence(DeathReason.BankruptMaxLoans);
            return;
        }

        if (SelectedBet > Chips)
            SelectedBet = Math.Max(GameConfig.MinBet, (Chips / 25) * 25);

        Phase = GamePhase.Betting;
    }

    public void PlayerHit()
    {
        if (Phase != GamePhase.PlayerTurn || IsBusy) return;
        DealCardTo(PlayerHand, PlayerCenter, faceUp: true);
        Schedule(0.42f, () => EvaluateAfterPlayerDraw(fromDoubleDown: false));
    }

    public void PlayerStand()
    {
        if (Phase != GamePhase.PlayerTurn || IsBusy) return;
        var score = BlackjackRules.Evaluate(PlayerHand);
        Dialogue.Say(score.Total >= 18 ? "player_stand_high" : "player_stand_low", RobotMood.Thinking);
        BeginRobotTurn();
    }

    public bool CanDoubleDown =>
        Phase == GamePhase.PlayerTurn && !IsBusy && PlayerHand.Count == 2 && Chips >= ActiveBet;

    public void PlayerDoubleDown()
    {
        if (!CanDoubleDown) return;
        Chips -= ActiveBet;
        ActiveBet *= 2;
        _audio?.PlaySfx("chip_clink", 0.95f, 1.08f);
        Dialogue.Say("player_double", RobotMood.Alert);
        ShowToast(Loc.ToastDoubled(ActiveBet));
        DealCardTo(PlayerHand, PlayerCenter, faceUp: true);
        Schedule(0.50f, () => EvaluateAfterPlayerDraw(fromDoubleDown: true));
    }

    public void ActivateJoker(JokerType type)
    {
        if (Phase != GamePhase.PlayerTurn || IsBusy) return;
        var joker = JokerSystem.Get(type);
        if (joker.Charges <= 0)
        {
            _audio?.PlaySfx("bust_buzz", 0.35f, 1.3f);
            ShowToast(Loc.ToastNoCharges(type));
            return;
        }

        switch (type)
        {
            case JokerType.Kurama:
                if (KuramaActive) return;
                KuramaActive = true;
                joker.Charges--;
                joker.ActiveThisRound = true;
                joker.PulseTimer = 1.6f;
                ScreenShake = 0.25f;
                _audio?.PlaySfx("joker_kurama", 0.9f);
                Dialogue.Say("joker_kurama", RobotMood.Alert);
                ShowToast(Loc.ToastKuramaOn);
                break;

            case JokerType.Orochimaru:
                if (PlayerHand.Count == 0) return;
                int targetIdx = SelectedPlayerCardIndex.HasValue && SelectedPlayerCardIndex.Value < PlayerHand.Count
                    ? SelectedPlayerCardIndex.Value
                    : PlayerHand.Count - 1;
                string replacedName = PlayerHand[targetIdx].Data.Nome;
                joker.Charges--;
                joker.ActiveThisRound = true;
                joker.PulseTimer = 1.2f;
                _audio?.PlaySfx("joker_orochimaru", 0.88f);
                Dialogue.Say("joker_orochimaru", RobotMood.Surprised);
                ShowToast(Loc.ToastOrochiSwap(replacedName));
                SwapCardAt(PlayerHand, PlayerCenter, targetIdx);
                Schedule(0.62f, () => EvaluateAfterPlayerDraw(fromDoubleDown: false));
                break;

            case JokerType.Gaara:
                if (GaaraShieldActive) return;
                GaaraShieldActive = true;
                joker.Charges--;
                joker.ActiveThisRound = true;
                joker.PulseTimer = 1.4f;
                _audio?.PlaySfx("joker_gaara", 0.9f);
                Dialogue.Say("joker_gaara", RobotMood.Thinking);
                ShowToast(Loc.ToastGaaraOn);
                break;

            case JokerType.Itachi:
                if (ItachiPeekActive) return;
                ItachiPeekActive = true;
                joker.Charges--;
                joker.ActiveThisRound = true;
                joker.PulseTimer = 1.6f;
                _audio?.PlaySfx("joker_itachi", 0.88f);
                if (RobotHand.Count >= 2 && RobotHand[1].FlipDeg > 90f)
                {
                    RobotHand[1].IsPeeked = true;
                    RobotHand[1].FlipTo(0f, 0.35f);
                }
                Dialogue.Say("joker_itachi", RobotMood.Surprised);
                ShowToast(Loc.ToastItachiOn);
                break;
        }
    }

    private void CheckInitialNaturals()
    {
        var pScore = BlackjackRules.Evaluate(PlayerHand);
        var rScore = BlackjackRules.Evaluate(RobotHand);

        if (pScore.IsBlackjack || rScore.IsBlackjack)
        {
            RevealRobotHoleCard();
            Schedule(0.55f, () =>
            {
                if (pScore.IsBlackjack && rScore.IsBlackjack) FinishRound(RoundOutcome.Push);
                else if (pScore.IsBlackjack) FinishRound(RoundOutcome.PlayerBlackjack);
                else FinishRound(RoundOutcome.RobotWin);
            });
            return;
        }

        Phase = GamePhase.PlayerTurn;
    }

    private void EvaluateAfterPlayerDraw(bool fromDoubleDown)
    {
        var score = BlackjackRules.Evaluate(PlayerHand);
        if (score.IsBust)
        {
            if (GaaraShieldActive)
            {
                GaaraShieldActive = false;
                JokerSystem.Get(JokerType.Gaara).ActiveThisRound = false;
                ShieldFlashTimer = 1.0f;
                ScreenShake = 0.45f;
                _audio?.PlaySfx("gaara_block", 0.95f);
                var removed = PlayerHand[^1];
                if (ReferenceEquals(InspectedCard, removed)) ClearCardSelection();
                PlayerHand.RemoveAt(PlayerHand.Count - 1);
                if (SelectedPlayerCardIndex >= PlayerHand.Count) ClearCardSelection();
                FlyToDiscard(removed);
                RelayoutHand(PlayerHand, PlayerCenter);
                Dialogue.Say("joker_gaara_triggered", RobotMood.Surprised);
                ShowToast(Loc.ToastGaaraSaved);

                if (fromDoubleDown)
                    Schedule(0.55f, BeginRobotTurn);
                return;
            }

            ScreenShake = 0.55f;
            RevealRobotHoleCard();
            FinishRound(RoundOutcome.PlayerBust);
            return;
        }

        if (score.CardCount >= 5)
        {
            RevealRobotHoleCard();
            FinishRound(RoundOutcome.PlayerFiveCardWin);
            return;
        }

        if (score.Total == 21 || fromDoubleDown)
        {
            if (score.Total == 21) ShowToast(Loc.Toast21);
            Schedule(0.42f, BeginRobotTurn);
            return;
        }

        Dialogue.Say(score.Total >= 18 ? "player_hit_tension" : "player_hit_safe",
            score.Total >= 18 ? RobotMood.Alert : RobotMood.Calm);
    }

    private void BeginRobotTurn()
    {
        Phase = GamePhase.RobotTurn;
        RevealRobotHoleCard();
        Schedule(0.68f, ExecuteRobotStep);
    }

    private void ExecuteRobotStep()
    {
        var rScore = BlackjackRules.Evaluate(RobotHand);
        var pScore = BlackjackRules.Evaluate(PlayerHand);

        if (rScore.IsBust)
        {
            if (Ai.Difficulty == AiDifficulty.Mestre && !RobotMasterSwapUsed && Deck.Remaining > 0)
            {
                RobotMasterSwapUsed = true;
                ScreenShake = 0.35f;
                _audio?.PlaySfx("joker_orochimaru", 0.8f);
                Dialogue.Say("robot_master_swap", RobotMood.Alert);
                ShowToast(Loc.ToastMasterSwap);
                SwapCardAt(RobotHand, RobotCenter, RobotHand.Count - 1);
                Schedule(0.85f, ExecuteRobotStep);
                return;
            }

            ScreenShake = 0.38f;
            FinishRound(RoundOutcome.RobotBust);
            return;
        }

        var decision = Ai.DecideHit(
            rScore, pScore, Deck,
            RobotHand.Select(c => c.Data).ToList(),
            PlayerHand.Select(c => c.Data).ToList(),
            KuramaActive);

        if (decision.ShouldHit && RobotHand.Count < 6)
        {
            Dialogue.Say("robot_hit", RobotMood.Thinking);
            DealCardTo(RobotHand, RobotCenter, faceUp: true);
            Schedule(0.85f, ExecuteRobotStep);
            return;
        }

        if (rScore.Total > pScore.Total) FinishRound(RoundOutcome.RobotWin);
        else if (rScore.Total < pScore.Total) FinishRound(RoundOutcome.PlayerWin);
        else FinishRound(RoundOutcome.Push);
    }

    private void FinishRound(RoundOutcome outcome)
    {
        Outcome = outcome;
        Phase = GamePhase.Resolution;
        OutcomeBannerTimer = 0.6f;

        int payout = BlackjackRules.CalculateReturn(outcome, ActiveBet, KuramaActive);
        Chips += payout;
        LastDelta = payout - ActiveBet;
        Stats.Rodadas++;
        if (Chips > Stats.PicoFichas) Stats.PicoFichas = Chips;

        bool debtWarning = Bank.TickRoundAfterResolution();
        JokerState? recharged = null;
        bool won = outcome is RoundOutcome.PlayerWin or RoundOutcome.PlayerBlackjack or RoundOutcome.PlayerFiveCardWin or RoundOutcome.RobotBust;
        if (won)
        {
            Stats.Vitorias++;
            Stats.SequenciaAtual++;
            if (Stats.SequenciaAtual > Stats.MelhorSequencia) Stats.MelhorSequencia = Stats.SequenciaAtual;
            if (outcome == RoundOutcome.PlayerBlackjack) Stats.Blackjacks++;

            if (outcome is RoundOutcome.PlayerBlackjack or RoundOutcome.PlayerFiveCardWin)
                _audio?.PlaySfx("blackjack_fanfare", 0.95f);
            else
                _audio?.PlaySfx("cash_win", 0.92f);

            if (Stats.SequenciaAtual % 2 == 0)
            {
                recharged = JokerSystem.RechargeRandomDepleted();
                if (recharged is not null)
                    ShowToast(Loc.ToastRecharge(Stats.SequenciaAtual, recharged.Type));
            }
        }
        else if (outcome == RoundOutcome.Push)
        {
            Stats.Empates++;
            _audio?.PlaySfx("chip_clink", 0.7f, 1.0f);
        }
        else
        {
            Stats.Derrotas++;
            Stats.SequenciaAtual = 0;
            _audio?.PlaySfx(outcome == RoundOutcome.PlayerBust ? "bust_buzz" : "cash_loss", 0.85f);
        }

        if (debtWarning && Chips >= GameConfig.MinBet)
            ShowToast(Loc.ToastDebtWarning(Bank.Debt));

        Schedule(0.24f, () =>
        {
            if (debtWarning)
            {
                Dialogue.Say("bank_debt_warning", RobotMood.Alert);
                return;
            }
            if (recharged is not null)
            {
                Dialogue.Say("recharge", RobotMood.Surprised);
                return;
            }
            switch (outcome)
            {
                case RoundOutcome.PlayerBlackjack: Dialogue.Say("player_bj", RobotMood.Surprised); break;
                case RoundOutcome.PlayerFiveCardWin: Dialogue.Say("player_five_card", RobotMood.Surprised); break;
                case RoundOutcome.RobotBust: Dialogue.Say("robot_bust", RobotMood.Alert); break;
                case RoundOutcome.PlayerWin: Dialogue.Say("player_win", RobotMood.Surprised); break;
                case RoundOutcome.Push: Dialogue.Say("push", RobotMood.Calm); break;
                case RoundOutcome.PlayerBust: Dialogue.Say("player_bust", RobotMood.Confident); break;
                case RoundOutcome.RobotWin: Dialogue.Say("robot_win", RobotMood.Confident); break;
            }
        });
    }

    private void RevealRobotHoleCard()
    {
        if (RobotHand.Count >= 2 && RobotHand[1].FlipDeg > 45f)
        {
            _audio?.PlaySfx("card_flip", 0.78f, 0.96f + Random.Shared.NextSingle() * 0.10f);
            RobotHand[1].FlipTo(0f, 0.34f);
        }
    }

    private void DealCardTo(List<Card3D> hand, Vector3 center, bool faceUp, int? insertIndex = null)
    {
        _audio?.PlaySfx("card_deal", 0.75f, 0.94f + Random.Shared.NextSingle() * 0.14f);
        var dto = Deck.Draw();
        var card = new Card3D(dto, DeckTopSpawnPos, 180f)
        {
            YawDeg = 0f,
            TiltXDeg = 0f
        };
        int idx = insertIndex.HasValue ? Math.Clamp(insertIndex.Value, 0, hand.Count) : hand.Count;
        hand.Insert(idx, card);
        RelayoutHand(hand, center, targetFlipNew: faceUp ? 0f : 180f, newCardIndex: idx);
    }

    private void SwapCardAt(List<Card3D> hand, Vector3 center, int index)
    {
        if (index < 0 || index >= hand.Count) return;
        var old = hand[index];
        if (ReferenceEquals(InspectedCard, old)) ClearCardSelection();
        hand.RemoveAt(index);
        FlyToDiscard(old);
        RelayoutHand(hand, center);
        Schedule(0.18f, () =>
        {
            int insertAt = Math.Clamp(index, 0, hand.Count);
            DealCardTo(hand, center, faceUp: true, insertIndex: insertAt);
        });
    }

    private void RelayoutHand(List<Card3D> hand, Vector3 center, float? targetFlipNew = null, int newCardIndex = -1)
    {
        int n = hand.Count;
        if (n == 0) return;
        float spacing = Math.Min(Layout.Carta.EspacamentoMao, n <= 1 ? 0f : 0.72f / (n - 1));
        for (int i = 0; i < n; i++)
        {
            float offset = (i - (n - 1) * 0.5f) * spacing;
            float yLift = i * 0.0005f;
            var dst = new Vector3(center.X + offset, center.Y + yLift, center.Z);
            float yaw = MathF.Sin((i + 1) * 2.1f) * 2.2f;

            if (i == newCardIndex && targetFlipNew.HasValue)
                hand[i].MoveTo(dst, 0.38f, 0.14f, targetFlipNew.Value, yaw, 0f);
            else
                hand[i].MoveTo(dst, 0.24f, 0.025f, null, yaw, 0f);
        }
    }

    private void DiscardTableCards()
    {
        if (PlayerHand.Count > 0 || RobotHand.Count > 0)
            _audio?.PlaySfx("card_discard", 0.52f, 0.96f);
        foreach (var c in PlayerHand) FlyToDiscard(c);
        foreach (var c in RobotHand) FlyToDiscard(c);
        PlayerHand.Clear();
        RobotHand.Clear();
    }

    private void FlyToDiscard(Card3D card)
    {
        Deck.Discard(card.Data);
        var jitter = new Vector3((Random.Shared.NextSingle() - 0.5f) * 0.014f, 0.012f, (Random.Shared.NextSingle() - 0.5f) * 0.014f);
        card.IsPeeked = false;
        card.IsSelected = false;
        card.MoveTo(DiscardPos + jitter, 0.34f, 0.16f, 180f, (Random.Shared.NextSingle() - 0.5f) * 16f, 0f);
        FlyingDiscard.Add(card);
    }

    private void UpdateHint()
    {
        if (Phase == GamePhase.PlayerTurn && RobotHand.Count >= 1)
        {
            var pScore = BlackjackRules.Evaluate(PlayerHand);
            LastHint = Ai.GetHintForPlayer(pScore, RobotHand[0].Data, Deck, PlayerHand.Select(c => c.Data).ToList());
        }
        else
        {
            LastHint = "";
        }
    }

    private void ShowToast(string msg)
    {
        StatusToast = msg;
        StatusToastTimer = 2.6f;
    }

    private void Schedule(float delay, Action action)
        => _schedule.Add(new ScheduledAction { Remaining = delay, Callback = action });
}