using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    public static class SouleatersScythe
    {
        internal const int SoulKey = 84245;
        // 25.4: resolves after other Start of Game effects. The pre-deal reservation never reveals or moves
        // the minions; in particular, the opening hand and mulligan cannot see them or the future Souls.
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(SoulKey, "RLK_214", card => {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                StartOfGameRules.Declare(card, Consume, priority: int.MaxValue);
                StartOfGameRules.DeclarePreDeal(card, Reserve);
            });
            register(84246, "RLK_214t", card => {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new DecisionSpellTask("client/RLK_214t/v1",
                    new DiscoverThenContinueTask(Offers, PrepareOffer),
                    new CustomTask(Release)) };
            });
        }

        private static void Reserve(IPlayable source)
        {
            var owner = source.Controller;
            var candidates = owner.DeckZone.OfType<Minion>()
                .Where(m => !StartOfGameRules.Excluded(m));
            foreach (var minion in Pick(source.Game, candidates, 3))
                minion[StartOfGameRules.ReservedForOpening] = source.Id;
        }

        private static IEnumerable<Minion> Pick(Game game, IEnumerable<Minion> candidates, int count)
        {
            var remaining = candidates.ToList();
            for (int i = 0; i < count && remaining.Count != 0; i++)
            {
                // Different definitions, not merely different physical copies.
                var distinct = remaining.GroupBy(m => m.Card.Identity).ToArray();
                var group = distinct[game.Random.Next(distinct.Length)].ToArray();
                var selected = group[game.Random.Next(group.Length)];
                yield return selected;
                remaining.RemoveAll(m => m.Card.Identity == selected.Card.Identity);
            }
        }

        public static IPlayable[] Souls(Controller controller) => PayloadRules.Entries(controller, SoulKey)
            .Where(e => e.Zone == controller.SetasideZone && e.Card.Type == CardType.MINION).ToArray();

        private static void Consume(IPlayable source)
        {
            var owner = source.Controller;
            var reserved = owner.Game.IdEntityDic.Values
                .Where(e => e[StartOfGameRules.ReservedForOpening] == source.Id).ToArray();
            foreach (var minion in reserved) minion.NativeTags.Remove(StartOfGameRules.ReservedForOpening);
            var consumed = reserved.OfType<Minion>()
                .Where(m => m.Controller == owner && m.Zone == owner.DeckZone)
                .GroupBy(m => m.Card.Identity).Select(g => g.First()).ToList();
            // Earlier Start of Game effects can displace a reserved minion. Refill from surviving original
            // deck minions only; neither generated additions (e.g. King Llane) nor another Scythe's
            // reservation can fill a slot. The original-deck fact is snapshot-safe.
            var already = new HashSet<int>(consumed.Select(m => m.Card.Identity));
            if (consumed.Count < 3)
                consumed.AddRange(Pick(source.Game, owner.DeckZone.OfType<Minion>().Where(m =>
                    source.Game.HistoryFacts.Query.StartedInDeck(m.Id, owner.Id)
                    && !StartOfGameRules.Excluded(m) && !already.Contains(m.Card.Identity)),
                    3 - consumed.Count));
            foreach (var minion in consumed)
            {
                owner.DeckZone.Remove(minion);
                PayloadRules.Retain(owner, SoulKey, minion);
                minion[PayloadRules.Policy] = (int)PayloadPolicy.ShowOwner;
                owner.SetasideZone.Add(minion);
                if (owner.Game.History)
                    owner.Game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.ShowEntity(minion));
            }
            foreach (var minion in consumed)
            {
                var soul = Entity.FromCard(owner, Cards.FromId("RLK_214t"),
                    new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.ShuffleIntoDeck(owner, source, soul, revealGenerated: true);
            }
        }

        private static Card[] Offers(Game game, Controller owner, IEntity source, TaskStack stack)
            => Souls(owner).GroupBy(e => e.Card.Identity).Select(g => g.First().Card).Take(3).ToArray();

        private static void PrepareOffer(IEntity source, IPlayable offer)
        {
            var original = Souls(source.Controller).First(e => e.Card.Identity == offer.Card.Identity);
            offer[DiscoverRealRules.BoundEntity] = original.Id;
            if (original[GameTag.PREMIUM] != 0) offer[GameTag.PREMIUM] = original[GameTag.PREMIUM];
            DiscoverRealRules.PrepareDiscover(source, offer);
        }

        private static void Release(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack.Playables?.LastOrDefault();
            if (offer == null) return;
            var original = Souls(owner).FirstOrDefault(e => e.Id == offer[DiscoverRealRules.BoundEntity]);
            if (original == null) return;
            // The selected actor is just a private choice display. Restore the original once, preserving
            // its entity identity and any attachments (including premium/cost) without stealing another
            // controller's pool when a Soul has been copied.
            original.NativeTags.Remove(PayloadRules.Owner);
            original.NativeTags.Remove(PayloadRules.Key);
            original.NativeTags.Remove(PayloadRules.Policy);
            original.NativeTags.Remove(PayloadRules.Stored);
            owner.SetasideZone.Remove(original);
            original[GameTag.ZONE] = (int)Zone.HAND;
            Generic.AddHandPhase(owner, original);
        }
    }
}
