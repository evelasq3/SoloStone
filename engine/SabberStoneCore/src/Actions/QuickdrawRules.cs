using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Eligibility is tied to a particular hand entry and primary play, never to the definition.</summary>
    public static class QuickdrawRules
    {
        public const GameTag Keyword = (GameTag)2905;
        internal const GameTag PrimaryTag = (GameTag)31012;
        private static readonly Dictionary<int, ISimpleTask> Standalone = new();
        private static readonly HashSet<int> UntargetedWhenFresh = new();

        internal static void DeclareUntargetedMode(Card card) => UntargetedWhenFresh.Add(card.AssetId);
        internal static bool RequiresTarget(IPlayable source, Card definition) => definition.MustHaveTargetToPlay
            && (!UntargetedWhenFresh.Contains(definition.AssetId) || !(Active(source) || Played(source)));

        // A separate Quickdraw clause is not a Battlecry; a modifier to an existing Battlecry stays in its power.
        internal static void Declare(Card card, ISimpleTask task) => Standalone[card.AssetId] = task;
        internal static void Enqueue(Minion minion, IPlayable target)
        {
            if (Played(minion) && Standalone.TryGetValue(minion.Card.AssetId, out var task))
                minion.Game.TaskQueue.Enqueue(task, minion.Controller, minion, target);
        }

        public static bool Active(IPlayable source)
        {
            if (source == null || source.Card[Keyword] != 1
                || source.Zone != source.Controller.HandZone || source.Game.CurrentPlayer != source.Controller)
                return false;
            var query = source.Game.HistoryFacts.Query;
            var start = query.Events<TurnStartedFact>(query.ThisTurn).LastOrDefault();
            // Mulligan and opening-hand entries precede the first turn boundary.
            if (start == null) return false;
            return query.HandEntries(query.ThisTurn).Any(entry =>
                entry.EntityId == source.Id && entry.ControllerId == source.Controller.Id && entry.Sequence > start.Sequence);
        }

        /// <summary>Only the paid primary play, including its own suspended continuation, gets Quickdraw.</summary>
        public static bool Played(IPlayable source) => OutcastRules.PrimaryMatches(source, PrimaryTag) && !RepeatRules.IsRepeating(source);
    }
}
