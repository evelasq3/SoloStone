#if ENGINE_SOURCE
using System.Collections.Generic;
using System.Linq;
using EngineGame = SabberStoneCore.Model.Game;
using EngineCard = SabberStoneCore.Model.Card;
using EngineController = SabberStoneCore.Model.Entities.Controller;

// Must never hold a hidden card, an entity id, the order of a deck, or whether a drawn card began in the deck.
internal sealed class SeatMemory
{
    internal readonly IReadOnlyList<EngineCard> OwnList;
    internal readonly IReadOnlyList<EngineCard> OwnBeasts;
    internal readonly EngineCard OwnTen;
    internal string[] OwnDeckGuess;
    internal readonly bool[] Drawn;
    internal readonly bool[] Returned;
    internal readonly int Coin = -1;
    internal readonly HashSet<long> DrawnPlays = new HashSet<long>();

    internal static void AddTo(FairBotState view, EngineGame game)
    {
        if (game.HistoryFacts.RecordCount > FairBotState.RootHistoryLimit) return;
        bool one = game.Player1.PlayerId == view.Facts.Own.PlayerId;
        view.Memory = new SeatMemory(game, one ? game.Player1 : game.Player2, one ? game.Player2 : game.Player1);
    }

    // Not Controller.Opponent: asking for it writes to the match.
    private SeatMemory(EngineGame game, EngineController viewer, EngineController enemy)
    {
        OwnList = viewer.DeckCards.OrderBy(card => card.Id, System.StringComparer.Ordinal).ToArray();
        OwnBeasts = SabberStoneCore.Actions.DeckbuildingRules.Remaining(viewer, "JAIL_831").Select(p => p.Card).ToArray();
        OwnTen = SabberStoneCore.Actions.DeckbuildingRules.Remaining(viewer, "JAIL_397").FirstOrDefault()?.Card;
        var entries = game.HistoryFacts.Query.HandEntries().ToLookup(entry => entry.EntityId);
        int count = enemy.HandZone.Count;
        Drawn = new bool[count];
        Returned = new bool[count];
        for (int i = 0; i < count; i++)
        {
            int id = enemy.HandZone[i].Id;
            var entry = entries[id].LastOrDefault();
            bool made = entry != null && entry.FromZone != SabberStoneCore.Enums.Zone.DECK;
            Returned[i] = entry != null && entry.FromZone == SabberStoneCore.Enums.Zone.PLAY;
            bool coin = id == game.OpeningCoinEntityId && entry?.Sequence == game.OpeningCoinHandSequence
                && entry.ControllerId == enemy.Id;
            if (coin) Coin = i;
            Drawn[i] = !made && !coin;
        }
        foreach (var play in game.HistoryFacts.Query.Plays())
        {
            if (play.ControllerId != enemy.Id) continue;
            var entry = entries[play.EntityId].LastOrDefault(f => f.Sequence < play.Sequence);
            if (entry == null || entry.FromZone == SabberStoneCore.Enums.Zone.DECK)
                DrawnPlays.Add(play.PlayId);
        }
    }
}
#endif
