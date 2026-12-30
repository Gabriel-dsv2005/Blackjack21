using Blackjack21.Models;

namespace Blackjack21.Systems;

public readonly record struct AiDecision(
    bool ShouldHit,
    float BustProbability,
    float TrueCount,
    string ReasonTag
);

public sealed class RobotAI
{
    public AiDifficulty Difficulty { get; set; } = AiDifficulty.Estrategista;

    public AiDifficulty CycleDifficulty()
    {
        Difficulty = Difficulty switch
        {
            AiDifficulty.Justo => AiDifficulty.Estrategista,
            AiDifficulty.Estrategista => AiDifficulty.Mestre,
            _ => AiDifficulty.Justo
        };
        return Difficulty;
    }

    public float CalculateBustProbability(HandScore score, DeckManager deck, IEnumerable<CartaDto> robotHand, IEnumerable<CartaDto> playerHand)
    {
        var counts = deck.BuildUnseenValueCounts(playerHand, robotHand);
        int totalLeft = 0;
        int bustCount = 0;

        for (int v = 2; v <= 11; v++)
        {
            int c = counts[v];
            if (c <= 0) continue;
            totalLeft += c;

            int add = v == 11 ? 1 : v;
            int newTotal = score.Total + add;
            if (newTotal > 21 && !score.IsSoft)
                bustCount += c;
            else if (newTotal - 10 > 21 && score.IsSoft)
                bustCount += c;
        }

        return totalLeft == 0 ? 1f : bustCount / (float)totalLeft;
    }

    public AiDecision DecideHit(
        HandScore robotScore,
        HandScore playerScore,
        DeckManager deck,
        IReadOnlyList<CartaDto> robotHand,
        IReadOnlyList<CartaDto> playerHand,
        bool playerUsedKurama)
    {
        float bustProb = CalculateBustProbability(robotScore, deck, robotHand, playerHand);
        var allVisible = playerHand.Concat(robotHand);
        float trueCount = deck.ComputeHiLoTrueCount(allVisible);

        if (!playerScore.IsBust && robotScore.Total < playerScore.Total)
            return new AiDecision(true, bustProb, trueCount, "chase_player");

        if (Difficulty == AiDifficulty.Justo)
        {
            bool hit = robotScore.Total < 17;
            return new AiDecision(hit, bustProb, trueCount, hit ? "classic_hit" : "classic_stand");
        }

        if (!playerScore.IsBust && robotScore.Total > playerScore.Total)
            return new AiDecision(false, bustProb, trueCount, "already_winning");

        if (!playerScore.IsBust && robotScore.Total == playerScore.Total)
        {
            if (robotScore.Total >= 20)
                return new AiDecision(false, bustProb, trueCount, "hold_tie_high");

            if (robotScore.IsSoft && robotScore.Total <= 17)
                return new AiDecision(true, bustProb, trueCount, "soft_push_improve");

            float riskTolerance = Difficulty == AiDifficulty.Mestre
                ? (playerUsedKurama ? 0.56f : 0.48f)
                : 0.42f;

            bool hit = robotScore.Total <= 16 && bustProb <= riskTolerance;
            return new AiDecision(hit, bustProb, trueCount, hit ? "ev_hit_tie" : "hold_tie");
        }

        bool fallbackHit = robotScore.Total < 17 || (robotScore.IsSoft && robotScore.Total == 17);
        return new AiDecision(fallbackHit, bustProb, trueCount, fallbackHit ? "safe_hit" : "safe_stand");
    }

    public string GetHintForPlayer(HandScore playerScore, CartaDto robotUpCard, DeckManager deck, IReadOnlyList<CartaDto> playerHand)
    {
        float pBust = CalculateBustProbability(playerScore, deck, [], playerHand);
        int upVal = robotUpCard.Tipo == "as" ? 11 : robotUpCard.ValorBaseBlackjack();

        if (playerScore.Total >= 19) return Loc.HintStrong;
        if (playerScore.Total <= 11) return Loc.HintZeroRisk;
        if (playerScore.IsSoft && playerScore.Total <= 17) return Loc.HintSoftAce;
        if (pBust > 0.62f && upVal <= 6) return Loc.HintHighBust(pBust);
        return Loc.HintBustChance(pBust);
    }
}