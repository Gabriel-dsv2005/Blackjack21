namespace Blackjack21.Models;

public enum AppMode
{
    Solo,
    LanLobby,
    LanGame
}

public enum LanRole
{
    None,
    Host,
    Client
}

public enum LanPhase
{
    Waiting,
    Betting,
    Dealing,
    P1Turn,
    P2Turn,
    RobotTurn,
    Resolution,
    BankOffer,
    KillSequence,
    GameOver
}

public sealed class LanDiscoveredHost
{
    public string Ip { get; set; } = "";
    public string Name { get; set; } = "";
    public int Port { get; set; } = 7777;
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;
}

public sealed class LanCmd
{
    public string Action { get; set; } = "";
    public int Value { get; set; }
    public string Text { get; set; } = "";
}

public sealed class LanPlayerSnapshot
{
    public string Name { get; set; } = "Jogador";
    public int Chips { get; set; } = 1000;
    public int SelectedBet { get; set; } = 50;
    public int ActiveBet { get; set; }
    public int LastDelta { get; set; }
    public bool Ready { get; set; }
    public bool KuramaActive { get; set; }
    public bool GaaraActive { get; set; }
    public bool ItachiActive { get; set; }
    public int[] Charges { get; set; } = [1, 1, 1, 1];
    public int Debt { get; set; }
    public int RoundsLeft { get; set; }
    public int LoansTaken { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Streak { get; set; }
    public RoundOutcome Outcome { get; set; } = RoundOutcome.None;
    public List<string> Cards { get; set; } = [];
}

public sealed class LanSnapshot
{
    public LanPhase Phase { get; set; } = LanPhase.Waiting;
    public bool ClientConnected { get; set; }
    public LanPlayerSnapshot P1 { get; set; } = new();
    public LanPlayerSnapshot P2 { get; set; } = new();
    public List<string> RobotCards { get; set; } = [];
    public bool RobotHoleRevealed { get; set; }
    public int DeckRemaining { get; set; } = 52;
    public int DeckTotal { get; set; } = 52;
    public string TopCardId { get; set; } = "";
    public AiDifficulty AiDifficulty { get; set; } = AiDifficulty.Estrategista;
    public int BankOfferSlot { get; set; } // 0=nenhum, 1=P1, 2=P2
    public DeathReason DeathReason { get; set; } = DeathReason.None;
    public int DeathVictimSlot { get; set; } // 0=nenhum, 1=P1, 2=P2
    public string DialogueText { get; set; } = "";
    public RobotMood DialogueMood { get; set; } = RobotMood.Calm;
    public string Toast { get; set; } = "";
    public int ToastSeq { get; set; }
    public string SfxName { get; set; } = "";
    public float SfxPitch { get; set; } = 1.0f;
    public int SfxSeq { get; set; }
    public int RoundNumber { get; set; }
}