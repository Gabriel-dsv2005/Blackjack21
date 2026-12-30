using Raylib_cs;

namespace Blackjack21.Config;

public static class GameConfig
{
    public const string CartasDir = @"C:\Users\gabrd\Pictures\Digitalizações\cartas_limpas";
    public const int WindowWidth = 1280;
    public const int WindowHeight = 720;
    public const string WindowTitle = "Blackjack 21 — KAI-21 (3D)";

    public const int LanTcpPort = 7777;
    public const int LanUdpPort = 7778;

    public const int StartingChips = 1000;
    public const int MinBet = 25;
    public const int MaxBet = 500;
    public const int DefaultBet = 50;
    public const int JokerRechargeCost = 150;
    public const int ReshuffleThreshold = 12;

    public const int BankLoanAmount = 500;
    public const int BankLoanInterestPercent = 25;
    public const int BankLoanRounds = 5;
    public const int BankMaxLoansPerMatch = 2;

    public static readonly int[] BetPresets = [25, 50, 100, 250];

    public static readonly Color BgVoid = new((byte)14, (byte)16, (byte)22, (byte)255);
    public static readonly Color PanelBg = new((byte)14, (byte)20, (byte)26, (byte)222);
    public static readonly Color PanelBorder = new((byte)196, (byte)158, (byte)76, (byte)215);
    public static readonly Color AccentGold = new((byte)238, (byte)196, (byte)96, (byte)255);
    public static readonly Color AccentCyan = new((byte)46, (byte)228, (byte)255, (byte)255);
    public static readonly Color AccentGreen = new((byte)56, (byte)222, (byte)132, (byte)255);
    public static readonly Color AccentRed = new((byte)242, (byte)76, (byte)86, (byte)255);
    public static readonly Color AccentAmber = new((byte)255, (byte)184, (byte)54, (byte)255);
    public static readonly Color AccentPurple = new((byte)204, (byte)112, (byte)255, (byte)255);
    public static readonly Color TextLight = new((byte)242, (byte)244, (byte)246, (byte)255);
    public static readonly Color TextMuted = new((byte)172, (byte)182, (byte)194, (byte)255);

    public static string ResolveCartasDir()
    {
        if (Directory.Exists(CartasDir)) return CartasDir;

        string cwdLocal = Path.Combine(Directory.GetCurrentDirectory(), "cartas_limpas");
        if (Directory.Exists(cwdLocal)) return cwdLocal;

        string baseLocal = Path.Combine(AppContext.BaseDirectory, "cartas_limpas");
        if (Directory.Exists(baseLocal)) return baseLocal;

        return CartasDir;
    }
}