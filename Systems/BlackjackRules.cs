using Blackjack21.Models;

namespace Blackjack21.Systems;

public static class BlackjackRules
{
    public static HandScore Evaluate(IEnumerable<Card3D> cards)
        => Evaluate(cards.Select(c => c.Data));

    public static HandScore Evaluate(IEnumerable<CartaDto> cards)
    {
        int total = 0;
        int ases = 0;
        int count = 0;

        foreach (var c in cards)
        {
            count++;
            if (c.Tipo == "as")
            {
                ases++;
                total += 11;
            }
            else
            {
                total += c.ValorBaseBlackjack();
            }
        }

        int asesComo11 = ases;
        while (total > 21 && asesComo11 > 0)
        {
            total -= 10;
            asesComo11--;
        }

        bool isSoft = asesComo11 > 0 && total <= 21;
        bool isBlackjack = count == 2 && total == 21;
        bool isBust = total > 21;

        return new HandScore(total, isSoft, isBlackjack, isBust, count);
    }

    public static int GetHiLoTag(CartaDto card)
    {
        if (card.Tipo == "as" || card.Tipo == "figura" || card.Numero == 10)
            return -1;
        int n = card.Numero ?? 0;
        if (n is >= 2 and <= 6)
            return +1;
        return 0;
    }

    public static int CalculateReturn(RoundOutcome outcome, int activeBet, bool kuramaActive)
    {
        int mult = kuramaActive ? 2 : 1;
        return outcome switch
        {
            RoundOutcome.Push => activeBet,
            RoundOutcome.PlayerWin or RoundOutcome.RobotBust => activeBet + activeBet * mult,
            RoundOutcome.PlayerBlackjack or RoundOutcome.PlayerFiveCardWin =>
                activeBet + (int)MathF.Ceiling(activeBet * 1.5f) * mult,
            _ => 0
        };
    }

    public static string OutcomeTitle(RoundOutcome outcome) => outcome switch
    {
        RoundOutcome.PlayerBlackjack => "BLACKJACK NATURAL!",
        RoundOutcome.PlayerFiveCardWin => "5 CARTAS! VITÓRIA ESPECIAL!",
        RoundOutcome.PlayerWin => "VOCÊ VENCEU!",
        RoundOutcome.RobotBust => "ROBÔ ESTOUROU! VITÓRIA!",
        RoundOutcome.Push => "EMPATE (APOSTA DEVOLVIDA)",
        RoundOutcome.PlayerBust => "ESTOUROU (PASSOU DE 21)",
        RoundOutcome.RobotWin => "KAI-21 VENCEU",
        _ => ""
    };
}