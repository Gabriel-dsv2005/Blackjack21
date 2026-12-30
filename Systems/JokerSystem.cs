using Blackjack21.Config;
using Blackjack21.Models;

namespace Blackjack21.Systems;

public sealed class JokerSystem
{
    public List<JokerState> Jokers { get; } =
    [
        new()
        {
            Type = JokerType.Kurama,
            CardId = "coringa_01_kurama",
            Titulo = "Kurama",
            EfeitoCurto = "2x Prêmio",
            Descricao = "Dobra o lucro se você vencer esta rodada (sem dobrar a perda).",
            KeyNumber = 1,
            Accent = GameConfig.AccentRed,
            Charges = 1,
            MaxCharges = 2
        },
        new()
        {
            Type = JokerType.Orochimaru,
            CardId = "coringa_02_orochimaru",
            Titulo = "Orochimaru",
            EfeitoCurto = "Trocar Carta",
            Descricao = "Descarta sua última carta e compra outra do topo do baralho.",
            KeyNumber = 2,
            Accent = GameConfig.AccentPurple,
            Charges = 1,
            MaxCharges = 2
        },
        new()
        {
            Type = JokerType.Gaara,
            CardId = "coringa_03_gaara",
            Titulo = "Gaara",
            EfeitoCurto = "Escudo Bust",
            Descricao = "Anula o próximo estouro: descarta a carta acima de 21.",
            KeyNumber = 3,
            Accent = GameConfig.AccentAmber,
            Charges = 1,
            MaxCharges = 2
        },
        new()
        {
            Type = JokerType.Itachi,
            CardId = "coringa_04_itachi",
            Titulo = "Itachi",
            EfeitoCurto = "Espiar",
            Descricao = "Revela a carta oculta do robô e a próxima carta do baralho.",
            KeyNumber = 4,
            Accent = GameConfig.AccentCyan,
            Charges = 1,
            MaxCharges = 2
        }
    ];

    public JokerState Get(JokerType type) => Jokers.First(j => j.Type == type);
    public JokerState? FindByCardId(string id) => Jokers.FirstOrDefault(j => j.CardId == id);

    public void ResetForNewMatch()
    {
        foreach (var j in Jokers)
        {
            j.Charges = 1;
            j.ActiveThisRound = false;
            j.PulseTimer = 0f;
        }
    }

    public void ResetRoundFlags()
    {
        foreach (var j in Jokers)
            j.ActiveThisRound = false;
    }

    public void UpdateTimers(float dt)
    {
        foreach (var j in Jokers)
        {
            if (j.PulseTimer > 0f)
                j.PulseTimer = Math.Max(0f, j.PulseTimer - dt);
        }
    }

    public JokerState? RechargeRandomDepleted()
    {
        var depleted = Jokers.Where(j => j.Charges < j.MaxCharges).ToList();
        if (depleted.Count == 0) return null;
        var chosen = depleted[Random.Shared.Next(depleted.Count)];
        chosen.Charges++;
        chosen.PulseTimer = 1.4f;
        return chosen;
    }
}