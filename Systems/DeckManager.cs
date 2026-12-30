using Blackjack21.Models;

namespace Blackjack21.Systems;

public sealed class DeckManager
{
    private readonly List<CartaDto> _drawPile = [];
    private readonly List<CartaDto> _discardPile = [];
    private readonly Random _rng = Random.Shared;

    public int Remaining => _drawPile.Count;
    public int Discarded => _discardPile.Count;
    public int TotalCards { get; }

    public DeckManager(IEnumerable<CartaDto> playableCards)
    {
        var list = playableCards.ToList();
        TotalCards = list.Count;
        _drawPile.AddRange(list);
        Shuffle(_drawPile);
    }

    public void ResetAndShuffle()
    {
        _drawPile.AddRange(_discardPile);
        _discardPile.Clear();
        Shuffle(_drawPile);
    }

    public bool EnsureCards(int minRemaining)
    {
        if (_drawPile.Count >= minRemaining)
            return false;

        ResetAndShuffle();
        return true;
    }

    public CartaDto Draw()
    {
        if (_drawPile.Count == 0)
            ResetAndShuffle();

        int last = _drawPile.Count - 1;
        var card = _drawPile[last];
        _drawPile.RemoveAt(last);
        return card;
    }

    public CartaDto? PeekNext()
    {
        if (_drawPile.Count == 0) return null;
        return _drawPile[^1];
    }

    public void Discard(CartaDto card) => _discardPile.Add(card);

    public IReadOnlyList<CartaDto> DiscardPile => _discardPile;

    /// <summary>
    /// Conta cartas ainda não vistas (para estatística honesta da IA sem saber a ordem do topo).
    /// </summary>
    public int[] BuildUnseenValueCounts(IEnumerable<CartaDto> knownVisibleCards, IEnumerable<CartaDto> aiOwnCards)
    {
        var counts = new int[12]; // índices 2..11 (11 = Ás)
        foreach (var c in _drawPile)
        {
            int val = c.Tipo == "as" ? 11 : c.ValorBaseBlackjack();
            if (val is >= 2 and <= 11) counts[val]++;
        }

        // Mantém a interface aberta para futuras expansões usando apenas cartas realmente fora da mão conhecida
        _ = knownVisibleCards;
        _ = aiOwnCards;
        return counts;
    }

    public float ComputeHiLoTrueCount(IEnumerable<CartaDto> visibleCards)
    {
        int running = 0;
        foreach (var c in visibleCards)
            running += BlackjackRules.GetHiLoTag(c);
        foreach (var c in _discardPile)
            running += BlackjackRules.GetHiLoTag(c);

        float decksLeft = Math.Max(0.25f, _drawPile.Count / 52f);
        return running / decksLeft;
    }

    private void Shuffle(List<CartaDto> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}