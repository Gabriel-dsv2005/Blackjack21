using System.Numerics;
using Blackjack21.Config;
using Blackjack21.Models;
using Blackjack21.Systems;
using Raylib_cs;

namespace Blackjack21.Core;

public sealed class LanSession
{
    private sealed class ScheduledAction
    {
        public float Remaining;
        public required Action Callback;
    }

    public const float KillDuration = 3.9f;

    public SceneLayout Layout { get; }
    public LanNetwork Net { get; }
    public DeckManager Deck { get; }
    public RobotAI Ai { get; } = new();
    public DialogueSystem Dialogue { get; } = new();
    public CartaDto VersoDto { get; }

    public JokerSystem JokersP1 { get; } = new();
    public JokerSystem JokersP2 { get; } = new();
    public BankSystem BankP1 { get; } = new();
    public BankSystem BankP2 { get; } = new();

    public LanPlayerSnapshot P1 { get; } = new() { Name = "Host" };
    public LanPlayerSnapshot P2 { get; } = new() { Name = "P2" };

    public LanPhase Phase { get; private set; } = LanPhase.Waiting;
    public bool IsHost => Net.Role == LanRole.Host;
    public int LocalSlot => IsHost ? 1 : 2;
    public LanPlayerSnapshot LocalPlayer => LocalSlot == 1 ? P1 : P2;
    public JokerSystem LocalJokers => LocalSlot == 1 ? JokersP1 : JokersP2;
    public List<Card3D> LocalHand => LocalSlot == 1 ? P1Hand : P2Hand;

    public bool IsLocalTurn =>
        !IsBusy && ((LocalSlot == 1 && Phase == LanPhase.P1Turn) || (LocalSlot == 2 && Phase == LanPhase.P2Turn));

    public bool CanLocalDouble =>
        IsLocalTurn && LocalHand.Count == 2 && LocalPlayer.Chips >= LocalPlayer.ActiveBet;

    public bool CanLocalSwapNow =>
        IsLocalTurn && LocalHand.Count > 0 && LocalJokers.Get(JokerType.Orochimaru).Charges > 0;

    public bool ClientConnected { get; private set; }
    public bool RobotHoleRevealed { get; private set; }
    public int DeckRemaining { get; private set; } = 52;
    public int DeckTotal { get; private set; } = 52;
    public string TopCardId { get; private set; } = "";
    public int BankOfferSlot { get; private set; }
    public DeathReason LastDeathReason { get; private set; } = DeathReason.None;
    public int DeathVictimSlot { get; private set; }
    public int RoundNumber { get; private set; }

    public List<Card3D> P1Hand { get; } = [];
    public List<Card3D> P2Hand { get; } = [];
    public List<Card3D> RobotHand { get; } = [];
    public List<Card3D> FlyingDiscard { get; } = [];

    public Vector3 DeckBasePos { get; }
    public Vector3 DiscardPos { get; }
    public Vector3 P1Center { get; }
    public Vector3 P2Center { get; }
    public Vector3 RobotCenter { get; }
    public float DeckHeightMax { get; }

    public Card3D? InspectedCard { get; private set; }
    public int? SelectedLocalCardIndex { get; private set; }
    public string InspectedOwner { get; private set; } = "";

    public float ScreenShake { get; private set; }
    public float ShieldFlashTimer { get; private set; }
    public string StatusToast { get; private set; } = "";
    public float StatusToastTimer { get; private set; }

    public float KillTimer { get; private set; }
    public float KillDanger { get; private set; }
    public float KillBlackout { get; private set; }
    public float KillFlash { get; private set; }
    public bool IsKillActive => Phase == LanPhase.KillSequence;

    public float CurrentDeckHeight =>
        DeckHeightMax * Math.Clamp(DeckRemaining / (float)Math.Max(1, DeckTotal), 0.04f, 1.0f);
    public Vector3 DeckTopSpawnPos => new(DeckBasePos.X, DeckBasePos.Y + CurrentDeckHeight + 0.004f, DeckBasePos.Z);

    private readonly Dictionary<string, CartaDto> _byId;
    private readonly List<ScheduledAction> _schedule = [];
    private readonly AudioManager? _audio;

    private bool _dirty;
    private float _heartbeatTimer;
    private bool _robotMasterSwapUsed;
    private bool _killLungeSfx;
    private bool _killImpactSfx;
    private int _toastSeq;
    private int _sfxSeq;
    private int _lastClientToastSeq;
    private int _lastClientSfxSeq;
    private string _lastSfxName = "";
    private float _lastSfxPitch = 1f;
    private string _lastDialogueSent = "";

    public LanSession(CartasCatalogo catalogo, SceneLayout layout, LanNetwork net, AudioManager? audio = null)
    {
        Layout = layout;
        Net = net;
        _audio = audio;

        var playable = catalogo.Cartas.Where(c => c.IsJogavel).ToList();
        _byId = catalogo.Cartas.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        Deck = new DeckManager(playable);
        DeckTotal = Deck.TotalCards;
        DeckRemaining = Deck.Remaining;
        VersoDto = catalogo.Cartas.First(c => c.Tipo == "verso");

        DeckBasePos = SceneLayout.ToVec3(layout.Ancoras.BaralhoBaseRaylib, new Vector3(-0.11f, 0.76f, -0.04f));
        DiscardPos = SceneLayout.ToVec3(layout.Ancoras.DescarteRaylib, new Vector3(0.11f, 0.76f, -0.04f));
        P1Center = SceneLayout.ToVec3(layout.Ancoras.MaoJogadorCentroRaylib, new Vector3(-0.64f, 0.7612f, 0.27f));
        P2Center = SceneLayout.ToVec3(layout.Ancoras.MaoJogador2CentroRaylib, new Vector3(0.64f, 0.7612f, 0.27f));
        RobotCenter = SceneLayout.ToVec3(layout.Ancoras.MaoRoboCentroRaylib, new Vector3(0.0f, 0.7612f, -0.29f));
        DeckHeightMax = layout.Ancoras.BaralhoAlturaMax;

        InitJokerCards(catalogo);
        Dialogue.SetLanguage(Loc.Code);
        Dialogue.SetDirect(LanLoc.WelcomeVault, RobotMood.Calm);
    }

    public bool IsBusy => _schedule.Count > 0;

    public CartaDto? GetCardById(string id) => _byId.TryGetValue(id, out var d) ? d : null;

    private void InitJokerCards(CartasCatalogo catalogo)
    {
        float[] defP1 = [-0.94f, -0.76f, -0.58f, -0.40f];
        float[] defP2 = [0.40f, 0.58f, 0.76f, 0.94f];
        for (int i = 0; i < 4; i++)
        {
            var j1 = JokersP1.Jokers[i];
            var dto = catalogo.Cartas.FirstOrDefault(c => c.Id == j1.CardId);
            var s1 = Layout.Ancoras.Coringas.FirstOrDefault(s => s.Id == j1.CardId);
            if (dto is not null)
            {
                var p1Pos = s1 is not null
                    ? SceneLayout.ToVec3(s1.PosicaoRaylib, new Vector3(defP1[i], 0.855f, -0.04f))
                    : new Vector3(defP1[i], 0.855f, -0.04f);
                j1.StandCard = new Card3D(dto, p1Pos, 0f) { TiltXDeg = s1?.RotacaoXGraus ?? 55f, GlowColor = j1.Accent };
            }

            var j2 = JokersP2.Jokers[i];
            var s2 = Layout.Ancoras.CoringasP2?.FirstOrDefault(s => s.Id == j2.CardId);
            if (dto is not null)
            {
                var p2Pos = s2 is not null
                    ? SceneLayout.ToVec3(s2.PosicaoRaylib, new Vector3(defP2[i], 0.855f, -0.04f))
                    : new Vector3(defP2[i], 0.855f, -0.04f);
                j2.StandCard = new Card3D(dto, p2Pos, 0f) { TiltXDeg = s2?.RotacaoXGraus ?? 55f, GlowColor = j2.Accent };
            }
        }
    }

    public void InitMatchNames(string localName)
    {
        string clean = string.IsNullOrWhiteSpace(localName) ? (IsHost ? "Host" : "P2") : localName.Trim();
        if (IsHost)
        {
            P1.Name = clean;
            P2.Name = "P2";
            ResetMatchState();
            Phase = LanPhase.Waiting;
            Dialogue.SetDirect(LanLoc.WelcomeVault, RobotMood.Calm);
            _dirty = true;
        }
        else
        {
            P2.Name = clean;
            Phase = LanPhase.Waiting;
        }
    }

    public void Update(float dt)
    {
        Dialogue.Update(dt);
        JokersP1.UpdateTimers(dt);
        JokersP2.UpdateTimers(dt);
        if (StatusToastTimer > 0f) StatusToastTimer = Math.Max(0f, StatusToastTimer - dt);

        if (Phase == LanPhase.KillSequence)
        {
            UpdateKillAnim(dt);
        }
        else
        {
            if (ScreenShake > 0f) ScreenShake = Math.Max(0f, ScreenShake - dt * 4.5f);
            if (ShieldFlashTimer > 0f) ShieldFlashTimer = Math.Max(0f, ShieldFlashTimer - dt * 2.2f);
        }

        if (IsHost)
        {
            while (Net.TryDequeueCommand(out var cmd))
                ProcessClientCommand(cmd);

            if (Net.IsConnected && !ClientConnected)
            {
                ClientConnected = true;
                _dirty = true;
            }
            else if (!Net.IsConnected && ClientConnected)
            {
                ClientConnected = false;
                Phase = LanPhase.Waiting;
                PushToast(LanLoc.LobbyDisconnected);
                _dirty = true;
            }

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
                for (int i = due.Count - 1; i >= 0; i--) due[i]();
            }

            _heartbeatTimer += dt;
            if (_dirty || _heartbeatTimer >= 0.25f)
            {
                _dirty = false;
                _heartbeatTimer = 0f;
                Net.SendSnapshot(BuildSnapshot());
            }
        }
        else
        {
            while (Net.TryDequeueSnapshot(out var snap))
                ApplySnapshot(snap);
        }

        foreach (var c in P1Hand) c.Update(dt);
        foreach (var c in P2Hand) c.Update(dt);
        foreach (var c in RobotHand) c.Update(dt);
        UpdateJokerCards(JokersP1, dt);
        UpdateJokerCards(JokersP2, dt);

        for (int i = FlyingDiscard.Count - 1; i >= 0; i--)
        {
            FlyingDiscard[i].Update(dt);
            if (!FlyingDiscard[i].IsMoving) FlyingDiscard.RemoveAt(i);
        }
    }

    private static void UpdateJokerCards(JokerSystem sys, float dt)
    {
        foreach (var j in sys.Jokers)
        {
            if (j.StandCard is null) continue;
            j.StandCard.IsActiveGlow = j.ActiveThisRound || j.PulseTimer > 0f;
            j.StandCard.IsDimmed = j.Charges <= 0 && !j.ActiveThisRound;
            j.StandCard.Scale = 1f + j.StandCard.HoverAmount * 0.09f;
            j.StandCard.Update(dt);
        }
    }

    public void HandleKeyboard()
    {
        if (Phase == LanPhase.KillSequence) return;

        if (Raylib.IsKeyPressed(KeyboardKey.F) && IsHost)
            CycleAiDifficulty();

        if (Phase == LanPhase.GameOver)
        {
            if (IsHost && (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter)))
                RequestRematch();
            return;
        }

        if (Phase == LanPhase.BankOffer && BankOfferSlot == LocalSlot)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                RequestAcceptLoan();
            else if (Raylib.IsKeyPressed(KeyboardKey.Backspace))
                RequestRefuseLoan();
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.B) && LocalPlayer.Debt > 0 && LocalPlayer.Chips >= LocalPlayer.Debt &&
            Phase is LanPhase.Betting or LanPhase.Resolution)
        {
            RequestRepayLoan();
            return;
        }

        if (Phase == LanPhase.Betting)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Up) || Raylib.IsKeyPressed(KeyboardKey.Equal)) RequestSetBet(LocalPlayer.SelectedBet + 25);
            if (Raylib.IsKeyPressed(KeyboardKey.Down) || Raylib.IsKeyPressed(KeyboardKey.Minus)) RequestSetBet(LocalPlayer.SelectedBet - 25);
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter)) RequestToggleReady();
            return;
        }

        if (Phase == LanPhase.Resolution)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Space) || Raylib.IsKeyPressed(KeyboardKey.Enter))
                RequestToggleReady();
            return;
        }

        if (IsLocalTurn)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.H)) RequestHit();
            else if (Raylib.IsKeyPressed(KeyboardKey.S)) RequestStand();
            else if (Raylib.IsKeyPressed(KeyboardKey.D)) RequestDouble();
            else if (Raylib.IsKeyPressed(KeyboardKey.One)) RequestUseJoker(JokerType.Kurama);
            else if (Raylib.IsKeyPressed(KeyboardKey.Two)) RequestUseJoker(JokerType.Orochimaru);
            else if (Raylib.IsKeyPressed(KeyboardKey.Three)) RequestUseJoker(JokerType.Gaara);
            else if (Raylib.IsKeyPressed(KeyboardKey.Four)) RequestUseJoker(JokerType.Itachi);
        }
    }

    // ---- Acoes chamadas pela UI local (Host executa; Cliente envia TCP) ----

    public void CycleAiDifficulty()
    {
        if (!IsHost) return;
        var diff = Ai.CycleDifficulty();
        PushToast(Loc.AiBtn(diff));
        _dirty = true;
    }

    public void RequestSetBet(int value)
    {
        if (IsHost) SetBetInternal(1, value);
        else Net.SendCommand(new LanCmd { Action = "bet", Value = value });
    }

    public void RequestToggleReady()
    {
        if (IsHost) ToggleReadyInternal(1);
        else Net.SendCommand(new LanCmd { Action = "ready" });
    }

    public void RequestHit()
    {
        if (IsHost) HitInternal(1);
        else Net.SendCommand(new LanCmd { Action = "hit" });
    }

    public void RequestStand()
    {
        if (IsHost) StandInternal(1);
        else Net.SendCommand(new LanCmd { Action = "stand" });
    }

    public void RequestDouble()
    {
        if (IsHost) DoubleInternal(1);
        else Net.SendCommand(new LanCmd { Action = "double" });
    }

    public void RequestUseJoker(JokerType type)
    {
        int cardIdx = SelectedLocalCardIndex ?? -1;
        if (IsHost) UseJokerInternal(1, type, cardIdx);
        else Net.SendCommand(new LanCmd { Action = "joker", Value = (int)type, Text = cardIdx.ToString() });
    }

    public void RequestBuyRecharge(JokerType type)
    {
        if (IsHost) BuyChargeInternal(1, type);
        else Net.SendCommand(new LanCmd { Action = "buy_charge", Value = (int)type });
    }

    public void RequestAcceptLoan()
    {
        if (IsHost) AcceptLoanInternal(1);
        else Net.SendCommand(new LanCmd { Action = "loan_accept" });
    }

    public void RequestRefuseLoan()
    {
        if (IsHost) RefuseLoanInternal(1);
        else Net.SendCommand(new LanCmd { Action = "loan_refuse" });
    }

    public void RequestRepayLoan()
    {
        if (IsHost) RepayLoanInternal(1);
        else Net.SendCommand(new LanCmd { Action = "loan_repay" });
    }

    public void RequestRematch()
    {
        if (!IsHost) return;
        ResetMatchState();
        Phase = ClientConnected ? LanPhase.Betting : LanPhase.Waiting;
        PlayBothSfx("shuffle", 0.85f);
        Dialogue.SetDirect(LanLoc.WelcomeVault, RobotMood.Calm);
        _dirty = true;
    }

    public void HandleDeckClick()
    {
        if (IsLocalTurn) RequestHit();
        else if (Phase is LanPhase.Betting or LanPhase.Resolution) RequestToggleReady();
    }

    public void HandleLocalJokerClick(JokerType type)
    {
        if (IsLocalTurn) RequestUseJoker(type);
        else if (Phase == LanPhase.Betting) RequestBuyRecharge(type);
    }

    public void SelectLocalCard(int index)
    {
        var hand = LocalHand;
        if (index < 0 || index >= hand.Count) return;
        if (SelectedLocalCardIndex == index)
        {
            ClearSelection();
            return;
        }
        ClearSelectionFlags();
        SelectedLocalCardIndex = index;
        hand[index].IsSelected = true;
        hand[index].GlowColor = GameConfig.AccentGold;
        InspectedCard = hand[index];
        InspectedOwner = LocalPlayer.Name;
        _audio?.PlaySfx("ui_click", 0.50f, 1.15f);
    }

    public void InspectOtherCard(Card3D card, string owner)
    {
        if (card.FlipDeg > 45f) return;
        if (ReferenceEquals(InspectedCard, card))
        {
            ClearSelection();
            return;
        }
        ClearSelectionFlags();
        SelectedLocalCardIndex = null;
        card.IsSelected = true;
        card.GlowColor = GameConfig.AccentCyan;
        InspectedCard = card;
        InspectedOwner = owner;
        _audio?.PlaySfx("ui_click", 0.50f, 0.95f);
    }

    public void ClearSelection()
    {
        ClearSelectionFlags();
        SelectedLocalCardIndex = null;
        InspectedCard = null;
        InspectedOwner = "";
    }

    private void ClearSelectionFlags()
    {
        foreach (var c in P1Hand) c.IsSelected = false;
        foreach (var c in P2Hand) c.IsSelected = false;
        foreach (var c in RobotHand) c.IsSelected = false;
    }

    // ---- Processamento no Host ----

    private void ProcessClientCommand(LanCmd cmd)
    {
        switch (cmd.Action)
        {
            case "join":
                P2.Name = string.IsNullOrWhiteSpace(cmd.Text) ? "P2" : cmd.Text.Trim();
                ClientConnected = true;
                if (Phase == LanPhase.Waiting)
                {
                    ResetMatchState();
                    Phase = LanPhase.Betting;
                }
                Dialogue.SetDirect(LanLoc.P2Joined(P2.Name), RobotMood.Surprised);
                PlayBothSfx("chip_clink", 1.05f);
                PushToast(LanLoc.P2Joined(P2.Name));
                _dirty = true;
                break;
            case "bet": SetBetInternal(2, cmd.Value); break;
            case "ready": ToggleReadyInternal(2); break;
            case "hit": HitInternal(2); break;
            case "stand": StandInternal(2); break;
            case "double": DoubleInternal(2); break;
            case "joker":
                int ci = int.TryParse(cmd.Text, out int v) ? v : -1;
                if (cmd.Value is >= 0 and <= 3) UseJokerInternal(2, (JokerType)cmd.Value, ci);
                break;
            case "buy_charge":
                if (cmd.Value is >= 0 and <= 3) BuyChargeInternal(2, (JokerType)cmd.Value);
                break;
            case "loan_accept": AcceptLoanInternal(2); break;
            case "loan_refuse": RefuseLoanInternal(2); break;
            case "loan_repay": RepayLoanInternal(2); break;
        }
    }

    private void ResetMatchState()
    {
        _schedule.Clear();
        ClearSelection();
        DiscardAllTableCards();
        Deck.ResetAndShuffle();
        DeckRemaining = Deck.Remaining;
        DeckTotal = Deck.TotalCards;
        TopCardId = "";
        JokersP1.ResetForNewMatch();
        JokersP2.ResetForNewMatch();
        BankP1.Reset();
        BankP2.Reset();
        RoundNumber = 0;
        RobotHoleRevealed = false;
        BankOfferSlot = 0;
        DeathVictimSlot = 0;
        LastDeathReason = DeathReason.None;
        _robotMasterSwapUsed = false;
        KillTimer = 0f; KillDanger = 0f; KillBlackout = 0f; KillFlash = 0f;

        ResetPlayer(P1);
        ResetPlayer(P2);
        SyncJokerArrays();
        SyncBankArrays();
    }

    private static void ResetPlayer(LanPlayerSnapshot p)
    {
        p.Chips = GameConfig.StartingChips;
        p.SelectedBet = GameConfig.DefaultBet;
        p.ActiveBet = 0;
        p.LastDelta = 0;
        p.Ready = false;
        p.KuramaActive = false;
        p.GaaraActive = false;
        p.ItachiActive = false;
        p.Charges = [1, 1, 1, 1];
        p.Debt = 0;
        p.RoundsLeft = 0;
        p.LoansTaken = 0;
        p.Wins = 0;
        p.Losses = 0;
        p.Streak = 0;
        p.Outcome = RoundOutcome.None;
        p.Cards.Clear();
    }

    private void SetBetInternal(int slot, int value)
    {
        if (Phase != LanPhase.Betting) return;
        var p = slot == 1 ? P1 : P2;
        if (p.Ready) return;
        int maxAllowed = Math.Min(GameConfig.MaxBet, Math.Max(GameConfig.MinBet, p.Chips));
        int next = Math.Clamp(value, Math.Min(GameConfig.MinBet, p.Chips), maxAllowed);
        if (next != p.SelectedBet)
        {
            p.SelectedBet = next;
            PlayBothSfx("chip_clink", 0.96f);
            _dirty = true;
        }
    }

    private void ToggleReadyInternal(int slot)
    {
        var p = slot == 1 ? P1 : P2;
        if (Phase == LanPhase.Betting)
        {
            p.Ready = !p.Ready;
            PlayBothSfx("ui_click", 1.0f);
            if (P1.Ready && P2.Ready)
                StartRoundHost();
            _dirty = true;
        }
        else if (Phase == LanPhase.Resolution)
        {
            p.Ready = true;
            PlayBothSfx("ui_click", 1.0f);
            if (P1.Ready && P2.Ready)
                AdvanceAfterResolution();
            _dirty = true;
        }
    }

    private void StartRoundHost()
    {
        _schedule.Clear();
        ClearSelection();
        DiscardAllTableCards();
        JokersP1.ResetRoundFlags();
        JokersP2.ResetRoundFlags();

        P1.Ready = false; P2.Ready = false;
        P1.KuramaActive = false; P1.GaaraActive = false; P1.ItachiActive = false; P1.Outcome = RoundOutcome.None; P1.LastDelta = 0;
        P2.KuramaActive = false; P2.GaaraActive = false; P2.ItachiActive = false; P2.Outcome = RoundOutcome.None; P2.LastDelta = 0;
        RobotHoleRevealed = false;
        RoundNumber++;

        P1.SelectedBet = Math.Clamp(P1.SelectedBet, Math.Min(GameConfig.MinBet, P1.Chips), P1.Chips);
        P2.SelectedBet = Math.Clamp(P2.SelectedBet, Math.Min(GameConfig.MinBet, P2.Chips), P2.Chips);
        P1.ActiveBet = P1.SelectedBet; P1.Chips -= P1.ActiveBet;
        P2.ActiveBet = P2.SelectedBet; P2.Chips -= P2.ActiveBet;

        if (Deck.EnsureCards(GameConfig.ReshuffleThreshold))
        {
            PlayBothSfx("shuffle", 1.0f);
            Dialogue.Say("reshuffle", RobotMood.Thinking);
            PushToast(Loc.ToastReshuffled);
        }
        else
        {
            PlayBothSfx("chip_clink", 0.94f);
            Dialogue.Say("deal", RobotMood.Calm);
        }

        Phase = LanPhase.Dealing;
        _dirty = true;

        Schedule(0.10f, () => DealTo(P1Hand, P1Center, true));
        Schedule(0.32f, () => DealTo(P2Hand, P2Center, true));
        Schedule(0.54f, () => DealTo(RobotHand, RobotCenter, true));
        Schedule(0.76f, () => DealTo(P1Hand, P1Center, true));
        Schedule(0.98f, () => DealTo(P2Hand, P2Center, true));
        Schedule(1.20f, () => DealTo(RobotHand, RobotCenter, false));
        Schedule(1.62f, CheckInitialNaturals);
    }

    private void CheckInitialNaturals()
    {
        var rScore = BlackjackRules.Evaluate(RobotHand);
        var p1Score = BlackjackRules.Evaluate(P1Hand);
        var p2Score = BlackjackRules.Evaluate(P2Hand);

        if (rScore.IsBlackjack || (p1Score.IsBlackjack && p2Score.IsBlackjack))
        {
            RevealRobotHole();
            Schedule(0.55f, FinishRound);
            return;
        }

        if (p1Score.IsBlackjack)
        {
            Dialogue.Say("player_bj", RobotMood.Surprised);
            Phase = LanPhase.P2Turn;
        }
        else
        {
            Phase = LanPhase.P1Turn;
        }
        _dirty = true;
    }

    private void HitInternal(int slot)
    {
        if (IsBusy || !IsSlotTurn(slot)) return;
        var hand = slot == 1 ? P1Hand : P2Hand;
        var center = slot == 1 ? P1Center : P2Center;
        DealTo(hand, center, true);
        Schedule(0.42f, () => EvaluateAfterDraw(slot, fromDouble: false));
    }

    private void StandInternal(int slot)
    {
        if (IsBusy || !IsSlotTurn(slot)) return;
        var s = BlackjackRules.Evaluate(slot == 1 ? P1Hand : P2Hand);
        Dialogue.Say(s.Total >= 18 ? "player_stand_high" : "player_stand_low", RobotMood.Thinking);
        AdvanceTurnAfter(slot);
    }

    private void DoubleInternal(int slot)
    {
        if (IsBusy || !IsSlotTurn(slot)) return;
        var p = slot == 1 ? P1 : P2;
        var hand = slot == 1 ? P1Hand : P2Hand;
        if (hand.Count != 2 || p.Chips < p.ActiveBet) return;

        p.Chips -= p.ActiveBet;
        p.ActiveBet *= 2;
        PlayBothSfx("chip_clink", 1.08f);
        Dialogue.Say("player_double", RobotMood.Alert);
        PushToast($"{p.Name}: {Loc.ToastDoubled(p.ActiveBet)}");
        DealTo(hand, slot == 1 ? P1Center : P2Center, true);
        _dirty = true;
        Schedule(0.50f, () => EvaluateAfterDraw(slot, fromDouble: true));
    }

    private void UseJokerInternal(int slot, JokerType type, int cardIndex)
    {
        if (IsBusy || !IsSlotTurn(slot)) return;
        var p = slot == 1 ? P1 : P2;
        var jSys = slot == 1 ? JokersP1 : JokersP2;
        var hand = slot == 1 ? P1Hand : P2Hand;
        var center = slot == 1 ? P1Center : P2Center;
        var j = jSys.Get(type);

        if (j.Charges <= 0)
        {
            PlayBothSfx("bust_buzz", 1.25f);
            return;
        }

        switch (type)
        {
            case JokerType.Kurama:
                if (p.KuramaActive) return;
                p.KuramaActive = true;
                j.Charges--; j.ActiveThisRound = true; j.PulseTimer = 1.6f;
                ScreenShake = 0.25f;
                PlayBothSfx("joker_kurama", 1.0f);
                Dialogue.Say("joker_kurama", RobotMood.Alert);
                PushToast($"{p.Name}: {Loc.ToastKuramaOn}");
                break;

            case JokerType.Orochimaru:
                if (hand.Count == 0) return;
                int idx = cardIndex >= 0 && cardIndex < hand.Count ? cardIndex : hand.Count - 1;
                string oldName = hand[idx].Data.Nome;
                j.Charges--; j.ActiveThisRound = true; j.PulseTimer = 1.2f;
                PlayBothSfx("joker_orochimaru", 1.0f);
                Dialogue.Say("joker_orochimaru", RobotMood.Surprised);
                PushToast($"{p.Name}: {Loc.ToastOrochiSwap(oldName)}");
                SwapCardAt(hand, center, idx);
                SyncJokerArrays();
                _dirty = true;
                Schedule(0.62f, () => EvaluateAfterDraw(slot, fromDouble: false));
                return;

            case JokerType.Gaara:
                if (p.GaaraActive) return;
                p.GaaraActive = true;
                j.Charges--; j.ActiveThisRound = true; j.PulseTimer = 1.4f;
                PlayBothSfx("joker_gaara", 1.0f);
                Dialogue.Say("joker_gaara", RobotMood.Thinking);
                PushToast($"{p.Name}: {Loc.ToastGaaraOn}");
                break;

            case JokerType.Itachi:
                if (p.ItachiActive) return;
                p.ItachiActive = true;
                j.Charges--; j.ActiveThisRound = true; j.PulseTimer = 1.6f;
                PlayBothSfx("joker_itachi", 1.0f);
                RevealRobotHole(isPeek: true);
                Dialogue.Say("joker_itachi", RobotMood.Surprised);
                PushToast($"{p.Name}: {Loc.ToastItachiOn}");
                break;
        }

        SyncJokerArrays();
        _dirty = true;
    }

    private void BuyChargeInternal(int slot, JokerType type)
    {
        if (Phase != LanPhase.Betting) return;
        var p = slot == 1 ? P1 : P2;
        var jSys = slot == 1 ? JokersP1 : JokersP2;
        var j = jSys.Get(type);
        if (j.Charges >= j.MaxCharges || p.Chips < GameConfig.JokerRechargeCost) return;

        p.Chips -= GameConfig.JokerRechargeCost;
        j.Charges++;
        j.PulseTimer = 1.2f;
        SyncJokerArrays();
        PlayBothSfx("chip_clink", 1.15f);
        PushToast($"{p.Name}: {Loc.ToastBuyCharge(type, GameConfig.JokerRechargeCost)}");
        _dirty = true;
    }

    private void AcceptLoanInternal(int slot)
    {
        if (Phase != LanPhase.BankOffer || BankOfferSlot != slot) return;
        var p = slot == 1 ? P1 : P2;
        var bank = slot == 1 ? BankP1 : BankP2;
        int amt = bank.TakeLoan();
        if (amt <= 0)
        {
            TriggerKill(slot, DeathReason.BankruptMaxLoans);
            return;
        }
        p.Chips += amt;
        p.SelectedBet = Math.Clamp(GameConfig.DefaultBet, GameConfig.MinBet, p.Chips);
        SyncBankArrays();
        BankOfferSlot = 0;
        PlayBothSfx("chip_clink", 0.78f);
        Dialogue.Say("bank_loan_taken", RobotMood.Alert);
        PushToast($"{p.Name}: {Loc.ToastLoanTaken(amt, bank.Debt)}");
        ContinueBankChecks(slot + 1);
    }

    private void RefuseLoanInternal(int slot)
    {
        if (Phase != LanPhase.BankOffer || BankOfferSlot != slot) return;
        TriggerKill(slot, DeathReason.RefusedBank);
    }

    private void RepayLoanInternal(int slot)
    {
        if (Phase is not (LanPhase.Betting or LanPhase.Resolution)) return;
        var p = slot == 1 ? P1 : P2;
        var bank = slot == 1 ? BankP1 : BankP2;
        if (!bank.TryRepay(p.Chips, out int rem)) return;

        p.Chips = rem;
        if (p.SelectedBet > p.Chips && p.Chips >= GameConfig.MinBet)
            p.SelectedBet = Math.Max(GameConfig.MinBet, (p.Chips / 25) * 25);
        SyncBankArrays();
        PlayBothSfx("cash_win", 1.05f);
        Dialogue.Say("bank_paid", RobotMood.Calm);
        PushToast($"{p.Name}: {Loc.ToastDebtPaid}");
        _dirty = true;
    }

    private void EvaluateAfterDraw(int slot, bool fromDouble)
    {
        var p = slot == 1 ? P1 : P2;
        var hand = slot == 1 ? P1Hand : P2Hand;
        var center = slot == 1 ? P1Center : P2Center;
        var jSys = slot == 1 ? JokersP1 : JokersP2;
        var score = BlackjackRules.Evaluate(hand);

        if (score.IsBust)
        {
            if (p.GaaraActive)
            {
                p.GaaraActive = false;
                jSys.Get(JokerType.Gaara).ActiveThisRound = false;
                ShieldFlashTimer = 1.0f;
                ScreenShake = 0.42f;
                PlayBothSfx("gaara_block", 1.0f);
                var rem = hand[^1];
                if (ReferenceEquals(InspectedCard, rem)) ClearSelection();
                hand.RemoveAt(hand.Count - 1);
                FlyToDiscard(rem);
                RelayoutHand(hand, center);
                Dialogue.Say("joker_gaara_triggered", RobotMood.Surprised);
                PushToast($"{p.Name}: {Loc.ToastGaaraSaved}");
                _dirty = true;
                if (fromDouble) Schedule(0.55f, () => AdvanceTurnAfter(slot));
                return;
            }

            ScreenShake = 0.48f;
            PlayBothSfx("bust_buzz", 0.90f);
            PushToast($"{p.Name}: BUST!");
            AdvanceTurnAfter(slot);
            return;
        }

        if (score.CardCount >= 5 || score.Total == 21 || fromDouble)
        {
            Schedule(0.45f, () => AdvanceTurnAfter(slot));
            return;
        }

        Dialogue.Say(score.Total >= 18 ? "player_hit_tension" : "player_hit_safe",
            score.Total >= 18 ? RobotMood.Alert : RobotMood.Calm);
        _dirty = true;
    }

    private void AdvanceTurnAfter(int slot)
    {
        if (slot == 1)
        {
            var p2Score = BlackjackRules.Evaluate(P2Hand);
            if (p2Score.IsBlackjack)
                BeginRobotTurn();
            else
                Phase = LanPhase.P2Turn;
        }
        else
        {
            BeginRobotTurn();
        }
        _dirty = true;
    }

    private void BeginRobotTurn()
    {
        Phase = LanPhase.RobotTurn;
        RevealRobotHole();
        var s1 = BlackjackRules.Evaluate(P1Hand);
        var s2 = BlackjackRules.Evaluate(P2Hand);
        if (s1.IsBust && s2.IsBust)
        {
            Schedule(0.55f, FinishRound);
            return;
        }
        Schedule(0.68f, ExecuteRobotStep);
    }

    private void ExecuteRobotStep()
    {
        var rScore = BlackjackRules.Evaluate(RobotHand);
        var s1 = BlackjackRules.Evaluate(P1Hand);
        var s2 = BlackjackRules.Evaluate(P2Hand);

        if (rScore.IsBust)
        {
            if (Ai.Difficulty == AiDifficulty.Mestre && !_robotMasterSwapUsed && Deck.Remaining > 0)
            {
                _robotMasterSwapUsed = true;
                ScreenShake = 0.35f;
                PlayBothSfx("joker_orochimaru", 1.0f);
                Dialogue.Say("robot_master_swap", RobotMood.Alert);
                PushToast(Loc.ToastMasterSwap);
                SwapCardAt(RobotHand, RobotCenter, RobotHand.Count - 1);
                _dirty = true;
                Schedule(0.85f, ExecuteRobotStep);
                return;
            }
            ScreenShake = 0.38f;
            FinishRound();
            return;
        }

        // Alvo: melhor mao nao-estourada entre P1 e P2
        var target = (!s1.IsBust && (s2.IsBust || s1.Total >= s2.Total)) ? s1 : s2;
        var allPlayerCards = P1Hand.Concat(P2Hand).Select(c => c.Data).ToList();
        var decision = Ai.DecideHit(rScore, target, Deck, RobotHand.Select(c => c.Data).ToList(), allPlayerCards, P1.KuramaActive || P2.KuramaActive);

        if (decision.ShouldHit && RobotHand.Count < 6)
        {
            Dialogue.Say("robot_hit", RobotMood.Thinking);
            DealTo(RobotHand, RobotCenter, true);
            Schedule(0.82f, ExecuteRobotStep);
            return;
        }

        FinishRound();
    }

    private void FinishRound()
    {
        var rScore = BlackjackRules.Evaluate(RobotHand);
        SettlePlayer(P1, BankP1, JokersP1, BlackjackRules.Evaluate(P1Hand), rScore);
        SettlePlayer(P2, BankP2, JokersP2, BlackjackRules.Evaluate(P2Hand), rScore);
        SyncJokerArrays();
        SyncBankArrays();

        P1.Ready = false;
        P2.Ready = false;
        Phase = LanPhase.Resolution;

        bool anyWin = P1.LastDelta > 0 || P2.LastDelta > 0;
        PlayBothSfx(anyWin ? "cash_win" : "cash_loss", 0.96f);
        Dialogue.Say(anyWin ? "player_win" : "robot_win", anyWin ? RobotMood.Surprised : RobotMood.Confident);
        _dirty = true;
    }

    private static void SettlePlayer(LanPlayerSnapshot p, BankSystem bank, JokerSystem jSys, HandScore ps, HandScore rs)
    {
        RoundOutcome outc;
        if (ps.IsBust) outc = RoundOutcome.PlayerBust;
        else if (ps.IsBlackjack && rs.IsBlackjack) outc = RoundOutcome.Push;
        else if (ps.IsBlackjack) outc = RoundOutcome.PlayerBlackjack;
        else if (rs.IsBlackjack) outc = RoundOutcome.RobotWin;
        else if (ps.CardCount >= 5) outc = RoundOutcome.PlayerFiveCardWin;
        else if (rs.IsBust) outc = RoundOutcome.RobotBust;
        else if (ps.Total > rs.Total) outc = RoundOutcome.PlayerWin;
        else if (ps.Total < rs.Total) outc = RoundOutcome.RobotWin;
        else outc = RoundOutcome.Push;

        p.Outcome = outc;
        int ret = BlackjackRules.CalculateReturn(outc, p.ActiveBet, p.KuramaActive);
        p.Chips += ret;
        p.LastDelta = ret - p.ActiveBet;
        _ = bank.TickRoundAfterResolution();

        bool won = outc is RoundOutcome.PlayerWin or RoundOutcome.PlayerBlackjack or RoundOutcome.PlayerFiveCardWin or RoundOutcome.RobotBust;
        if (won)
        {
            p.Wins++;
            p.Streak++;
            if (p.Streak % 2 == 0)
                jSys.RechargeRandomDepleted();
        }
        else if (outc != RoundOutcome.Push)
        {
            p.Losses++;
            p.Streak = 0;
        }
    }

    private void AdvanceAfterResolution()
    {
        ClearSelection();
        DiscardAllTableCards();
        JokersP1.ResetRoundFlags();
        JokersP2.ResetRoundFlags();
        P1.Ready = false; P2.Ready = false;
        P1.KuramaActive = false; P1.GaaraActive = false; P1.ItachiActive = false;
        P2.KuramaActive = false; P2.GaaraActive = false; P2.ItachiActive = false;
        RobotHoleRevealed = false;
        ContinueBankChecks(1);
    }

    private void ContinueBankChecks(int startSlot)
    {
        for (int slot = startSlot; slot <= 2; slot++)
        {
            var p = slot == 1 ? P1 : P2;
            var bank = slot == 1 ? BankP1 : BankP2;

            if (bank.HasActiveDebt && bank.RoundsLeft <= 0)
            {
                if (bank.TryRepay(p.Chips, out int rem))
                {
                    p.Chips = rem;
                    PushToast($"{p.Name}: {Loc.ToastBankAutoPaid}");
                }
                else
                {
                    TriggerKill(slot, DeathReason.DebtDefault);
                    return;
                }
            }

            if (p.Chips < GameConfig.MinBet)
            {
                if (bank.HasActiveDebt)
                {
                    TriggerKill(slot, DeathReason.DebtDefault);
                    return;
                }
                if (bank.CanTakeLoan)
                {
                    BankOfferSlot = slot;
                    Phase = LanPhase.BankOffer;
                    PlayBothSfx("robot_blip", 0.55f);
                    Dialogue.Say("bank_offer", RobotMood.Alert);
                    SyncBankArrays();
                    _dirty = true;
                    return;
                }
                TriggerKill(slot, DeathReason.BankruptMaxLoans);
                return;
            }
        }

        SyncBankArrays();
        BankOfferSlot = 0;
        Phase = LanPhase.Betting;
        _dirty = true;
    }

    private void TriggerKill(int victimSlot, DeathReason reason)
    {
        _schedule.Clear();
        ClearSelection();
        DeathVictimSlot = victimSlot;
        LastDeathReason = reason;
        Phase = LanPhase.KillSequence;
        KillTimer = 0f; KillDanger = 1f; KillBlackout = 0.88f; KillFlash = 0f;
        _killLungeSfx = false; _killImpactSfx = false;
        PlayBothSfx("joker_kurama", 0.52f);
        Dialogue.Say("death_kill", RobotMood.Alert);
        _dirty = true;
    }

    private void UpdateKillAnim(float dt)
    {
        KillTimer += dt;
        if (KillTimer < 0.65f) { KillDanger = 1f; KillBlackout = 0.88f; KillFlash = 0f; ScreenShake = 0.16f; }
        else if (KillTimer < 1.55f)
        {
            KillDanger = 1f;
            KillBlackout = MathF.Sin(KillTimer * 44f) > 0.1f ? 0.92f : 0.24f;
            KillFlash = 0.08f; ScreenShake = 0.28f;
        }
        else if (KillTimer < 2.25f)
        {
            if (!_killLungeSfx) { _killLungeSfx = true; _audio?.PlaySfx("bust_buzz", 1f, 0.52f); _audio?.PlaySfx("gaara_block", 0.95f, 0.55f); }
            float u = (KillTimer - 1.55f) / 0.70f;
            KillDanger = 1f; KillBlackout = 0.18f * (1f - u); KillFlash = u * 0.75f; ScreenShake = 0.48f + u * 0.95f;
        }
        else if (KillTimer < KillDuration)
        {
            if (!_killImpactSfx) { _killImpactSfx = true; _audio?.PlaySfx("cash_loss", 1f, 0.50f); }
            float u = (KillTimer - 2.25f) / (KillDuration - 2.25f);
            KillDanger = 1f; KillBlackout = 0.98f; KillFlash = Math.Clamp(1f - u * 0.62f, 0.36f, 1f); ScreenShake = Math.Max(0f, 0.85f * (1f - u * 1.4f));
        }
        else
        {
            KillDanger = 0.95f; KillBlackout = 0.42f; KillFlash = 0.20f; ScreenShake = 0f;
            if (IsHost) { Phase = LanPhase.GameOver; _dirty = true; }
        }
    }

    private bool IsSlotTurn(int slot) => (slot == 1 && Phase == LanPhase.P1Turn) || (slot == 2 && Phase == LanPhase.P2Turn);

    private void RevealRobotHole(bool isPeek = false)
    {
        RobotHoleRevealed = true;
        if (RobotHand.Count >= 2 && RobotHand[1].FlipDeg > 45f)
        {
            if (isPeek) RobotHand[1].IsPeeked = true;
            PlayBothSfx("card_flip", 0.98f);
            RobotHand[1].FlipTo(0f, 0.34f);
        }
        _dirty = true;
    }

    private void DealTo(List<Card3D> hand, Vector3 center, bool faceUp, int? insertAt = null)
    {
        PlayBothSfx("card_deal", 0.95f + Random.Shared.NextSingle() * 0.14f);
        var dto = Deck.Draw();
        DeckRemaining = Deck.Remaining;
        var card = new Card3D(dto, DeckTopSpawnPos, 180f);
        int idx = insertAt.HasValue ? Math.Clamp(insertAt.Value, 0, hand.Count) : hand.Count;
        hand.Insert(idx, card);
        RelayoutHand(hand, center, faceUp ? 0f : 180f, idx);
        _dirty = true;
    }

    private void SwapCardAt(List<Card3D> hand, Vector3 center, int index)
    {
        if (index < 0 || index >= hand.Count) return;
        var old = hand[index];
        if (ReferenceEquals(InspectedCard, old)) ClearSelection();
        hand.RemoveAt(index);
        FlyToDiscard(old);
        RelayoutHand(hand, center);
        Schedule(0.18f, () => DealTo(hand, center, true, Math.Clamp(index, 0, hand.Count)));
    }

    private void RelayoutHand(List<Card3D> hand, Vector3 center, float? newFlip = null, int newIdx = -1)
    {
        int n = hand.Count;
        if (n == 0) return;
        float spacing = Math.Min(Layout.Carta.EspacamentoMao, n <= 1 ? 0f : 0.54f / (n - 1));
        for (int i = 0; i < n; i++)
        {
            float offset = (i - (n - 1) * 0.5f) * spacing;
            var dst = new Vector3(center.X + offset, center.Y + i * 0.0005f, center.Z);
            float yaw = MathF.Sin((i + 1) * 2.1f) * 2.2f;
            if (i == newIdx && newFlip.HasValue)
                hand[i].MoveTo(dst, 0.36f, 0.14f, newFlip.Value, yaw, 0f);
            else
                hand[i].MoveTo(dst, 0.24f, 0.025f, null, yaw, 0f);
        }
    }

    private void DiscardAllTableCards()
    {
        foreach (var c in P1Hand) FlyToDiscard(c);
        foreach (var c in P2Hand) FlyToDiscard(c);
        foreach (var c in RobotHand) FlyToDiscard(c);
        P1Hand.Clear(); P2Hand.Clear(); RobotHand.Clear();
    }

    private void FlyToDiscard(Card3D card)
    {
        if (IsHost) Deck.Discard(card.Data);
        var j = new Vector3((Random.Shared.NextSingle() - 0.5f) * 0.014f, 0.012f, (Random.Shared.NextSingle() - 0.5f) * 0.014f);
        card.IsPeeked = false; card.IsSelected = false;
        card.MoveTo(DiscardPos + j, 0.34f, 0.16f, 180f, (Random.Shared.NextSingle() - 0.5f) * 16f, 0f);
        FlyingDiscard.Add(card);
    }

    private void SyncJokerArrays()
    {
        for (int i = 0; i < 4; i++)
        {
            P1.Charges[i] = JokersP1.Jokers[i].Charges;
            P2.Charges[i] = JokersP2.Jokers[i].Charges;
        }
    }

    private void SyncBankArrays()
    {
        P1.Debt = BankP1.Debt; P1.RoundsLeft = BankP1.RoundsLeft; P1.LoansTaken = BankP1.LoansTaken;
        P2.Debt = BankP2.Debt; P2.RoundsLeft = BankP2.RoundsLeft; P2.LoansTaken = BankP2.LoansTaken;
    }

    private void PushToast(string msg)
    {
        StatusToast = msg;
        StatusToastTimer = 2.6f;
        _toastSeq++;
    }

    private void PlayBothSfx(string name, float pitch = 1f)
    {
        _audio?.PlaySfx(name, 0.80f, pitch);
        _lastSfxName = name;
        _lastSfxPitch = pitch;
        _sfxSeq++;
    }

    private void Schedule(float delay, Action cb) => _schedule.Add(new ScheduledAction { Remaining = delay, Callback = cb });

    // ---- Serializacao / Espelho no Cliente ----

    private LanSnapshot BuildSnapshot()
    {
        P1.Cards = P1Hand.Select(c => c.Data.Id).ToList();
        P2.Cards = P2Hand.Select(c => c.Data.Id).ToList();
        bool showTop = P1.ItachiActive || P2.ItachiActive;
        return new LanSnapshot
        {
            Phase = Phase,
            ClientConnected = ClientConnected,
            P1 = P1,
            P2 = P2,
            RobotCards = RobotHand.Select(c => c.Data.Id).ToList(),
            RobotHoleRevealed = RobotHoleRevealed,
            DeckRemaining = Deck.Remaining,
            DeckTotal = Deck.TotalCards,
            TopCardId = showTop ? (Deck.PeekNext()?.Id ?? "") : "",
            AiDifficulty = Ai.Difficulty,
            BankOfferSlot = BankOfferSlot,
            DeathReason = LastDeathReason,
            DeathVictimSlot = DeathVictimSlot,
            DialogueText = Dialogue.FullText,
            DialogueMood = Dialogue.CurrentMood,
            Toast = StatusToast,
            ToastSeq = _toastSeq,
            SfxName = _lastSfxName,
            SfxPitch = _lastSfxPitch,
            SfxSeq = _sfxSeq,
            RoundNumber = RoundNumber
        };
    }

    private void ApplySnapshot(LanSnapshot s)
    {
        bool enteringKill = s.Phase == LanPhase.KillSequence && Phase != LanPhase.KillSequence;
        Phase = s.Phase;
        ClientConnected = s.ClientConnected;
        CopyPlayer(P1, s.P1); CopyPlayer(P2, s.P2);
        RobotHoleRevealed = s.RobotHoleRevealed;
        DeckRemaining = s.DeckRemaining;
        DeckTotal = Math.Max(1, s.DeckTotal);
        TopCardId = s.TopCardId;
        Ai.Difficulty = s.AiDifficulty;
        BankOfferSlot = s.BankOfferSlot;
        LastDeathReason = s.DeathReason;
        DeathVictimSlot = s.DeathVictimSlot;
        RoundNumber = s.RoundNumber;

        for (int i = 0; i < 4; i++)
        {
            JokersP1.Jokers[i].Charges = P1.Charges.Length > i ? P1.Charges[i] : 1;
            JokersP2.Jokers[i].Charges = P2.Charges.Length > i ? P2.Charges[i] : 1;
        }
        JokersP1.Get(JokerType.Kurama).ActiveThisRound = P1.KuramaActive;
        JokersP1.Get(JokerType.Gaara).ActiveThisRound = P1.GaaraActive;
        JokersP1.Get(JokerType.Itachi).ActiveThisRound = P1.ItachiActive;
        JokersP2.Get(JokerType.Kurama).ActiveThisRound = P2.KuramaActive;
        JokersP2.Get(JokerType.Gaara).ActiveThisRound = P2.GaaraActive;
        JokersP2.Get(JokerType.Itachi).ActiveThisRound = P2.ItachiActive;

        SyncHand(P1Hand, P1.Cards, P1Center, hideHole: false);
        SyncHand(P2Hand, P2.Cards, P2Center, hideHole: false);
        SyncHand(RobotHand, s.RobotCards, RobotCenter, hideHole: !RobotHoleRevealed);

        if (enteringKill)
        {
            KillTimer = 0f; KillDanger = 1f; KillBlackout = 0.88f; KillFlash = 0f;
            _killLungeSfx = false; _killImpactSfx = false;
        }

        if (!string.IsNullOrEmpty(s.DialogueText) && s.DialogueText != _lastDialogueSent)
        {
            _lastDialogueSent = s.DialogueText;
            Dialogue.SetDirect(s.DialogueText, s.DialogueMood);
        }

        if (s.ToastSeq != _lastClientToastSeq)
        {
            _lastClientToastSeq = s.ToastSeq;
            if (!string.IsNullOrEmpty(s.Toast)) { StatusToast = s.Toast; StatusToastTimer = 2.6f; }
        }

        if (s.SfxSeq != _lastClientSfxSeq)
        {
            _lastClientSfxSeq = s.SfxSeq;
            if (!string.IsNullOrEmpty(s.SfxName)) _audio?.PlaySfx(s.SfxName, 0.80f, s.SfxPitch);
        }
    }

    private static void CopyPlayer(LanPlayerSnapshot dst, LanPlayerSnapshot src)
    {
        dst.Name = src.Name; dst.Chips = src.Chips; dst.SelectedBet = src.SelectedBet; dst.ActiveBet = src.ActiveBet;
        dst.LastDelta = src.LastDelta; dst.Ready = src.Ready;
        dst.KuramaActive = src.KuramaActive; dst.GaaraActive = src.GaaraActive; dst.ItachiActive = src.ItachiActive;
        dst.Charges = src.Charges; dst.Debt = src.Debt; dst.RoundsLeft = src.RoundsLeft; dst.LoansTaken = src.LoansTaken;
        dst.Wins = src.Wins; dst.Losses = src.Losses; dst.Streak = src.Streak; dst.Outcome = src.Outcome;
        dst.Cards = src.Cards;
    }

    private void SyncHand(List<Card3D> hand, List<string> ids, Vector3 center, bool hideHole)
    {
        if (ids.Count == 0 && hand.Count > 0)
        {
            foreach (var c in hand) FlyToDiscard(c);
            hand.Clear();
            return;
        }

        var wanted = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        for (int i = hand.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(hand[i].Data.Id))
            {
                if (ReferenceEquals(InspectedCard, hand[i])) ClearSelection();
                FlyToDiscard(hand[i]);
                hand.RemoveAt(i);
            }
        }

        bool changed = false;
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            int existing = hand.FindIndex(c => c.Data.Id == id);
            if (existing >= 0)
            {
                if (existing != i)
                {
                    var card = hand[existing];
                    hand.RemoveAt(existing);
                    hand.Insert(Math.Clamp(i, 0, hand.Count), card);
                    changed = true;
                }
            }
            else if (_byId.TryGetValue(id, out var dto))
            {
                var card = new Card3D(dto, DeckTopSpawnPos, 180f);
                hand.Insert(Math.Clamp(i, 0, hand.Count), card);
                bool faceUp = !(hideHole && i == 1);
                RelayoutHand(hand, center, faceUp ? 0f : 180f, Math.Clamp(i, 0, hand.Count - 1));
                changed = false;
            }
        }

        if (changed) RelayoutHand(hand, center);

        for (int i = 0; i < hand.Count; i++)
        {
            float targetFlip = (hideHole && i == 1) ? 180f : 0f;
            if (!hand[i].IsMoving && MathF.Abs(hand[i].FlipDeg - targetFlip) > 10f)
                hand[i].FlipTo(targetFlip, 0.34f);
        }
    }
}