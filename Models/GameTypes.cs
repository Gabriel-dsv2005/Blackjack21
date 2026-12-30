using Raylib_cs;

namespace Blackjack21.Models;

public enum GameLanguage
{
    Pt = 0,
    En = 1,
    De = 2,
    Ru = 3
}

public enum GamePhase
{
    MainMenu,
    Betting,
    Dealing,
    PlayerTurn,
    RobotTurn,
    Resolution,
    BankOffer,
    KillSequence,
    GameOver
}

public enum DeathReason
{
    None,
    RefusedBank,
    DebtDefault,
    BankruptMaxLoans,
    TestPreview
}

public enum RoundOutcome
{
    None,
    PlayerWin,
    PlayerBlackjack,
    PlayerFiveCardWin,
    RobotWin,
    PlayerBust,
    RobotBust,
    Push
}

public enum RobotMood
{
    Calm,
    Thinking,
    Confident,
    Surprised,
    Alert
}

public enum AiDifficulty
{
    Justo,
    Estrategista,
    Mestre
}

public enum JokerType
{
    Kurama = 0,
    Orochimaru = 1,
    Gaara = 2,
    Itachi = 3
}

public readonly record struct HandScore(
    int Total,
    bool IsSoft,
    bool IsBlackjack,
    bool IsBust,
    int CardCount
);

public sealed class JokerState
{
    public JokerType Type { get; init; }
    public string CardId { get; init; } = "";
    public string Titulo { get; init; } = "";
    public string EfeitoCurto { get; init; } = "";
    public string Descricao { get; init; } = "";
    public int KeyNumber { get; init; }
    public Color Accent { get; init; }
    public int Charges { get; set; } = 1;
    public int MaxCharges { get; init; } = 2;
    public bool ActiveThisRound { get; set; }
    public float PulseTimer { get; set; }
    public Card3D? StandCard { get; set; }
}

public sealed class GameStats
{
    public int Rodadas { get; set; }
    public int Vitorias { get; set; }
    public int Derrotas { get; set; }
    public int Empates { get; set; }
    public int Blackjacks { get; set; }
    public int SequenciaAtual { get; set; }
    public int MelhorSequencia { get; set; }
    public int PicoFichas { get; set; } = 1000;
}