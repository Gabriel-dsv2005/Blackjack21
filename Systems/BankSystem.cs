using Blackjack21.Config;

namespace Blackjack21.Systems;

public sealed class BankSystem
{
    public int Debt { get; private set; }
    public int RoundsLeft { get; private set; }
    public int LoansTaken { get; private set; }

    public bool HasActiveDebt => Debt > 0;
    public int LoansRemaining => Math.Max(0, GameConfig.BankMaxLoansPerMatch - LoansTaken);
    public bool CanTakeLoan => !HasActiveDebt && LoansTaken < GameConfig.BankMaxLoansPerMatch;
    public int NextLoanDebt => GameConfig.BankLoanAmount + (GameConfig.BankLoanAmount * GameConfig.BankLoanInterestPercent) / 100;

    public void Reset()
    {
        Debt = 0;
        RoundsLeft = 0;
        LoansTaken = 0;
    }

    public int TakeLoan()
    {
        if (!CanTakeLoan) return 0;
        LoansTaken++;
        Debt = NextLoanDebt;
        RoundsLeft = GameConfig.BankLoanRounds;
        return GameConfig.BankLoanAmount;
    }

    public bool TryRepay(int currentChips, out int newChips)
    {
        newChips = currentChips;
        if (!HasActiveDebt || currentChips < Debt) return false;
        newChips = currentChips - Debt;
        Debt = 0;
        RoundsLeft = 0;
        return true;
    }

    // Retorna true na rodada de aviso final (RoundsLeft == 1)
    public bool TickRoundAfterResolution()
    {
        if (!HasActiveDebt) return false;
        RoundsLeft = Math.Max(0, RoundsLeft - 1);
        return RoundsLeft == 1;
    }
}