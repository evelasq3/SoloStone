using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using EngineGame = SabberStoneCore.Model.Game;

namespace SoloStone.ClassicAi
{
    // A whole-deck multiset from the registered list and known setup effects, with a separate residual
    // multiset when all slots are accounted for. Entity identities come only from the acting seat's offer.
    internal sealed class NeuralOpeningOffer : IGoldenMulliganView
    {
        public IReadOnlyList<GoldenMulliganCard> Offered { get; }
        public bool HasCoin { get; }
        public IReadOnlyList<string> OwnDeckIds { get; }
        public CardClass OpponentClass { get; }
        internal IReadOnlyList<string> RemainingDeckIds { get; }
        internal int RemainingCount { get; }
        internal int UnresolvedOpeningCards { get; }
        internal int OwnHealth { get; }
        internal int OpponentHealth { get; }
        internal int OpponentRemainingCount { get; }
        internal int OpponentHandCount { get; }

        internal NeuralOpeningOffer(IEnumerable<MulliganCard> offered, bool coin, IEnumerable<string> wholeDeck,
            CardClass opponentClass, int remainingCount, int ownHealth, int opponentHealth,
            int opponentRemainingCount, int opponentHandCount)
        {
            Offered = Array.AsReadOnly(offered.Select(c => new GoldenMulliganCard(c.EntityId, c.CardId, c.Cost)).ToArray());
            HasCoin = coin;
            OwnDeckIds = Array.AsReadOnly(wholeDeck.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            OpponentClass = opponentClass;
            RemainingCount = remainingCount;
            OwnHealth = ownHealth;
            OpponentHealth = opponentHealth;
            OpponentRemainingCount = opponentRemainingCount;
            OpponentHandCount = opponentHandCount;
            var draws = Offered.Where(c => c.CardId != "GAME_005").ToArray();
            UnresolvedOpeningCards = Math.Max(0, remainingCount + draws.Length - OwnDeckIds.Count);
            var remaining = OwnDeckIds.ToList();
            foreach (var draw in draws)
                if (!remaining.Remove(draw.CardId)) return;
            if (remaining.Count == remainingCount)
                RemainingDeckIds = remaining.AsReadOnly();
        }

        internal static NeuralOpeningOffer FromGame(EngineGame game, Controller seat, Choice choice, IEnumerable<string> main,
            IReadOnlyDictionary<string, string[]> sideboards)
        {
            var whole = main.ToList();
            if (whole.Contains(DeckbuildingRules.Beatrix) && sideboards != null
                && sideboards.TryGetValue(DeckbuildingRules.Beatrix, out var selected) && selected.Length == 1)
                whole.AddRange(Enumerable.Repeat(selected[0], 10));
            var cards = choice.Choices.Select(id => new MulliganCard(id,
                game.IdEntityDic[id].Card.Id, game.IdEntityDic[id].Card.Cost));
            var opponent = seat.Opponent;
            bool coin = seat != game.FirstPlayer;
            bool otherCoin = game.OpeningCoinEntityId != 0
                && game.IdEntityDic.TryGetValue(game.OpeningCoinEntityId, out var openingCoin)
                && openingCoin.Zone == opponent.HandZone;
            return new NeuralOpeningOffer(cards, coin, whole, opponent.Hero.Card.Class, seat.DeckZone.Count,
                seat.Hero.Health, opponent.Hero.Health, opponent.DeckZone.Count,
                opponent.HandZone.Count - (otherCoin ? 1 : 0));
        }

        internal bool Matches(NeuralOpeningOffer other) =>
            HasCoin == other.HasCoin && OpponentClass == other.OpponentClass
            && RemainingCount == other.RemainingCount && OwnHealth == other.OwnHealth
            && OpponentHealth == other.OpponentHealth && OpponentRemainingCount == other.OpponentRemainingCount
            && OpponentHandCount == other.OpponentHandCount && OwnDeckIds.SequenceEqual(other.OwnDeckIds)
            && Offered.Select(CardIdentity).SequenceEqual(other.Offered.Select(CardIdentity));

        private static (int, string, int) CardIdentity(GoldenMulliganCard card) => (card.EntityId, card.CardId, card.Cost);
    }
}
