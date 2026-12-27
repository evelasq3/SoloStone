using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Badlands/Deepholm Excavate. The cumulative count and current mine depth live on the
    /// controller; they are independent of the number of treasures actually received.
    /// </summary>
    public static class ExcavateRules
    {
        internal const GameTag CountTag = (GameTag)34940;
        internal const GameTag NextTierTag = (GameTag)34941;
        internal const GameTag PendingBonesTag = (GameTag)34942;
        public static bool IsInternalTag(GameTag tag) => tag == CountTag || tag == NextTierTag || tag == PendingBonesTag;

        private static readonly IReadOnlyList<string>[] NeutralTiers = {
            Array.AsReadOnly(new[] { "WW_001t", "WW_001t2", "WW_001t3", "WW_001t4", "WW_001t18", "DEEP_999t1" }),
            Array.AsReadOnly(new[] { "WW_001t5", "WW_001t7", "WW_001t8", "WW_001t9", "WW_001t16", "DEEP_999t2" }),
            Array.AsReadOnly(new[] { "WW_001t11", "WW_001t12", "WW_001t13", "WW_001t14", "WW_001t17", "DEEP_999t3" })
        };

        private static readonly IReadOnlyDictionary<CardClass, IReadOnlyList<string>> ClassTreasures =
            new ReadOnlyDictionary<CardClass, IReadOnlyList<string>>(new Dictionary<CardClass, IReadOnlyList<string>> {
                [CardClass.DEATHKNIGHT] = Array.AsReadOnly(new[] { "WW_001t26" }),
                [CardClass.MAGE] = Array.AsReadOnly(new[] { "WW_001t24" }),
                [CardClass.PALADIN] = Array.AsReadOnly(new[] { "DEEP_999t4" }),
                [CardClass.ROGUE] = Array.AsReadOnly(new[] { "WW_001t23" }),
                [CardClass.SHAMAN] = Array.AsReadOnly(new[] { "DEEP_999t5" }),
                [CardClass.WARLOCK] = Array.AsReadOnly(new[] { "WW_001t25" }),
                [CardClass.WARRIOR] = Array.AsReadOnly(new[] { "WW_001t27" })
            });

        public static int Count(Controller controller) => controller[CountTag];
        public static bool Twice(Controller controller) => Count(controller) >= 2;
        public static int TierCount(CardClass heroClass) => ClassTreasures.ContainsKey(heroClass) ? 4 : 3;
        // Tier is zero-based: common=0, rare=1, epic=2, legendary=3.
        public static int NextTier(Controller controller) => controller[NextTierTag] % TierCount(controller.HeroClass);

        public static IReadOnlyList<string> Treasures(CardClass heroClass, int tier)
        {
            if (tier >= 0 && tier <= 2) return NeutralTiers[tier];
            if (tier == 3 && ClassTreasures.TryGetValue(heroClass, out var treasure)) return treasure;
            throw new ArgumentOutOfRangeException(nameof(tier));
        }

        /// <summary>Counts the excavation even if the generated treasure burns in a full hand.</summary>
        public static IPlayable Dig(Controller controller, IEntity source)
        {
            var game = controller.Game;
            int tier = NextTier(controller);
            var pool = Treasures(controller.HeroClass, tier);
            // Never emit an unimplemented treasure. Collectible producers are added only after all tiers are supported.
            foreach (string id in pool)
                if (!Cards.FromId(id).Implemented) throw new InvalidOperationException("Excavate treasure not implemented: " + id);
            if (pool.Count > 1) game.OnRandomHappened(true);
            var definition = Cards.FromId(pool[pool.Count == 1 ? 0 : game.Random.Next(pool.Count)]);
            var treasure = Entity.FromCard(controller, definition);
            if (source != null) treasure[GameTag.DISPLAYED_CREATOR] = source.Id;
            controller[CountTag] = checked(Count(controller) + 1);
            controller[NextTierTag] = (tier + 1) % TierCount(controller.HeroClass);
            bool entered = Generic.AddHandPhase(controller, treasure);
            int bones = controller[PendingBonesTag];
            controller[PendingBonesTag] = 0;
            for (int i = 0; i < bones && !controller.BoardZone.IsFull; i++)
                new SummonTask("WW_324").Process(game, controller, source ?? controller.Hero, null);
            // untouchable-ok: awakens Dormant Slagmaw (WW_375)
            foreach (var m in Enumerable.Range(0, controller.BoardZone.SlotCount).Select(controller.BoardZone.GetSlot).OfType<Minion>().Where(x => x.Card.Id == "WW_375" && x.IsDormant).ToArray())
                DormantRules.Accelerate(m, 2);
            return entered ? treasure : null;
        }
    }
}
