using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model;

// The opening offer of a seat, as the shipped mulligan sees it.
internal sealed class Offer : IGoldenMulliganView
{
    public IReadOnlyList<GoldenMulliganCard> Offered { get; private set; }
    public bool HasCoin { get; private set; }
    public IReadOnlyList<string> OwnDeckIds { get; private set; }
    public SabberStoneCore.Enums.CardClass OpponentClass { get; private set; }

    internal static Offer Of(Game game, SabberStoneCore.Model.Entities.Controller seat, List<Card> deck)
        => new Offer
        {
            Offered = seat.Choice.Choices.Select(id => new GoldenMulliganCard(id, game.IdEntityDic[id].Card.Id,
                game.IdEntityDic[id].Card.Cost)).ToArray(),
            HasCoin = seat != game.FirstPlayer,
            OwnDeckIds = deck.Select(c => c.Id).ToArray(),
            OpponentClass = seat.Opponent.Hero.Card.Class,
        };

    // A written-down offer; the entity ids are 1, 2, ... in its order.
    internal static Offer Fixed(IEnumerable<string> offered, bool coin, IReadOnlyList<string> deck,
        SabberStoneCore.Enums.CardClass opponent)
        => new Offer
        {
            Offered = offered.Select((id, i) => new GoldenMulliganCard(i + 1, "VAN_" + id,
                Cards.FromId("VAN_" + id).Cost)).ToArray(),
            HasCoin = coin, OwnDeckIds = deck, OpponentClass = opponent,
        };
}
