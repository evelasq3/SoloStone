using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Barrens
{
    /// <summary>
    /// Shared native helpers for Forged in the Barrens + Wailing Caverns (THE_BARRENS, set 1525).
    /// </summary>
    internal static class BarrensShared
    {
        internal const int SchoolArcane = 1;
        internal const int SchoolFire = 2;
        internal const int SchoolFrost = 3;
        internal const int SchoolNature = 4;
        internal const int SchoolHoly = 5;
        internal const int SchoolShadow = 6;
        internal const int SchoolFel = 7;

        internal const int SecretPayloadKey = 1525879;

        internal static readonly string[] Adventurers =
        {
            "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4",
            "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8"
        };

        internal static readonly string[] DreamCards =
        {
            "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05"
        };

        internal static readonly string[] PoisonPool =
        {
            "CS2_074", "ICC_221", "BAR_318", "BAR_321"
        };

        private static readonly HashSet<string> PoisonIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "CS2_074", "CORE_CS2_074", "ICC_221", "BAR_318", "BAR_321", "YOP_015", "YOP_015t"
        };

        private static readonly HashSet<string> WatchPostIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "BAR_074", "BAR_075", "BAR_076"
        };

        internal static readonly SelfCondition IsNatureSpell =
            new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == SchoolNature);

        internal static readonly SelfCondition IsHolySpell =
            new SelfCondition(p => VeteranWarmedic.IsHoly(p));

        internal static readonly SelfCondition IsFrostSpell =
            new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == SchoolFrost);

        internal static readonly SelfCondition IsShadowSpell =
            new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == SchoolShadow);

        internal static readonly SelfCondition IsSpellCard =
            new SelfCondition(p => p.Card.Type == CardType.SPELL);

        internal static void Register(Action<int, string, Action<Card>> register, int dbfId, string id, Action<Card> configure = null)
        {
            register(dbfId, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
        }

        internal static void ConfigureEnchant(Card card, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) };

        internal static void ConfigureEnchant(Card card, bool oneTurn, params IEffect[] effects) =>
            card.Power = new Power { Enchant = new Enchant(effects) { IsOneTurnEffect = oneTurn } };

        internal static bool IsPoisonSpell(Card card) =>
            card != null && card.Type == CardType.SPELL && PoisonIds.Contains(card.Id);

        internal static bool IsWatchPost(Card card) =>
            card != null && (WatchPostIds.Contains(card.Id) || (card.Name != null && card.Name.IndexOf("Watch Post", StringComparison.Ordinal) >= 0));

        internal static bool IsFrenzyMinion(Card card) =>
            card != null && card.Type == CardType.MINION && card[FrenzyRules.FrenzyTag] == 1;

        internal static bool IsMinionCard(IPlayable playable) =>
            playable != null && playable.Card.Type == CardType.MINION;

        internal static Card RandomAdventurer(Game game)
        {
            int idx = game.Random.Next(Adventurers.Length);
            game.OnRandomHappened(true);
            return Cards.FromId(Adventurers[idx]);
        }

        internal static Card RandomDreamCard(Game game)
        {
            int idx = game.Random.Next(DreamCards.Length);
            game.OnRandomHappened(true);
            return Cards.FromId(DreamCards[idx]);
        }

        internal static Card RandomPoisonSpell(Game game)
        {
            var format = Loader.CampaignFormats.Past;
            var mode = Loader.CampaignFormats.Mode(game);
            var poisons = Loader.DatedRules.MatchScope == PoolScope.Standard ? PoisonPool.Append("YOP_015") : PoisonPool;
            var pool = poisons.Select(id => Loader.DatedRules.MatchScope == PoolScope.Standard && format?.IsPrintingLegal("CORE_" + id, mode) == true ? "CORE_" + id : id)
                .Where(id => (Loader.DatedRules.MatchScope == PoolScope.Wild || format?.IsPrintingLegal(id, mode) != false)
                    && Cards.TryFromId(id, out var c) && c.Implemented).ToArray();
            if (pool.Length == 0) return null;
            int idx = pool.Length == 1 ? 0 : game.Random.Next(pool.Length);
            if (pool.Length > 1) game.OnRandomHappened(true);
            return Cards.FromId(pool[idx]);
        }

        internal static Card RandomPoolCard(Game game, Controller controller, IEntity source, OfflinePoolFilter filter,
            PoolDestination destination = PoolDestination.Hand)
        {
            var picked = OfflineCardPools.Pick(game, filter, controller.HeroClass,
                source?.Card?.AssetId ?? 0, destination, controller);
            if (picked != null)
            {
                game.OnRandomHappened(true);
                return picked;
            }
            return null;
        }

        internal static Card[] DiscoverPoolOffers(Game game, Controller controller, IEntity source, OfflinePoolFilter filter,
            int count = 3, PoolDestination destination = PoolDestination.Hand)
        {
            var candidates = OfflineCardPools.Candidates(game, controller.HeroClass, filter,
                source?.Card?.AssetId ?? 0, destination, controller: controller);
            if (candidates.Count == 0) return Array.Empty<Card>();
            return PickDistinct(game, candidates, count);
        }

        internal static IPlayable DrawMatching(Game game, Controller controller, Func<IPlayable, bool> predicate)
        {
            var pool = controller.DeckZone.Where(predicate).ToArray();
            if (pool.Length == 0) return null;
            var chosen = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
            if (pool.Length > 1) game.OnRandomHappened(true);
            return Generic.Draw(controller, chosen);
        }

        internal static Minion SummonCard(Game game, Controller controller, IEntity source, Card card, int position = -1)
        {
            if (card == null || controller.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(controller, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            Generic.SummonBlock(game, minion, position, source);
            return minion;
        }

        internal static Minion SummonId(Game game, Controller controller, IEntity source, string cardId, int position = -1) =>
            SummonCard(game, controller, source, Cards.FromId(cardId), position);

        internal static IPlayable AddCardToHand(Controller controller, IEntity source, Card card)
        {
            if (card == null || controller.HandZone.IsFull) return null;
            var entity = Entity.FromCard(controller, card, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            Generic.AddHandPhase(controller, entity);
            return entity;
        }

        internal static List<Minion> PickRandomInteractable(Game game, IEnumerable<Minion> candidates, int count)
        {
            var pool = candidates.Where(m => m != null && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToList();
            var picked = new List<Minion>(Math.Min(count, pool.Count));
            while (picked.Count < count && pool.Count > 0)
            {
                int idx = pool.Count == 1 ? 0 : game.Random.Next(pool.Count);
                if (pool.Count > 1) game.OnRandomHappened(true);
                picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picked;
        }

        internal static void GiveAll(Game game, IEntity source, IEnumerable<IPlayable> targets, string enchantId, int num1 = -1)
        {
            var enchant = Cards.FromId(enchantId);
            var creator = source as IPlayable;
            foreach (var target in targets.ToArray())
            {
                if (target == null) continue;
                Generic.AddEnchantmentBlock(game, enchant, creator, target, num1);
            }
        }

        internal static void DamageWave(IPlayable source, IEnumerable<ICharacter> targets, int amount, bool spellDmg = false) =>
            DamageWaveCountKilled(source, targets, amount, spellDmg);

        /// <summary>
        /// Deals simultaneous damage inside a Frenzy wave and captures the lethal count
        /// BEFORE exiting the wave (so deferred Frenzy kills do not inflate the count).
        /// </summary>
        internal static int DamageWaveCountKilled(IPlayable source, IEnumerable<ICharacter> targets, int amount, bool spellDmg = false)
        {
            var list = targets.Where(t => t != null).ToList();
            if (list.Count == 0) return 0;
            using (FrenzyRules.EnterWave())
            {
                for (int i = 0; i < list.Count; i++)
                    Generic.DamageCharFunc(source, list[i], amount, spellDmg);
                return list.Count(t => t is Minion m ? (m.Health <= 0 || m.ToBeDestroyed) : t.IsDead);
            }
        }

        internal static void DamageWithExcess(IPlayable source, Minion target, int baseAmount, ICharacter excessRecipient, bool spellDmg = true)
        {
            if (source == null || target == null) return;
            bool immune = target.IsImmune;
            int healthBefore = target.Health;
            int effective = spellDmg ? SpellDamageRules.Amount(source, baseAmount) : baseAmount;
            Generic.DamageCharFunc(source, target, baseAmount, spellDmg);
            int excess = immune ? 0 : Math.Max(0, effective - healthBefore);
            if (excess > 0 && excessRecipient != null && !excessRecipient.IsDead)
                Generic.DamageCharFunc(source, excessRecipient, excess, false);
        }

        internal static void ForcedAttack(Game game, Minion attacker, ICharacter defender)
        {
            if (attacker == null || defender == null) return;
            if (attacker.IsDead || attacker.ToBeDestroyed || attacker.Zone != attacker.Controller.BoardZone) return;
            if (defender.IsDead || defender.ToBeDestroyed || (defender is Minion dm && dm.Untouchable)) return;
            if (attacker.AttackDamage <= 0) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, attacker.Controller, attacker, (IPlayable)defender);
        }

        internal static bool MatchesClass(Card card, CardClass heroClass) =>
            card != null && card.Class == heroClass;

        internal static ISimpleTask If(Func<Game, Controller, IEntity, bool> predicate, ISimpleTask task) =>
            new CustomTask((g, c, s, t, stack) =>
            {
                if (predicate(g, c, s)) task.Process(g, c, s, t, stack);
            });

        internal static void PutSecretIntoPlay(Game game, Controller controller, IEntity source, Card secretCard)
        {
            if (secretCard == null || !secretCard.IsSecret) return;
            if (controller.SecretZone.IsFull) return;
            if (controller.SecretZone.Any(s => s.Card.IsSameCardAs(secretCard))) return;
            var secret = (Spell)Entity.FromCard(controller, secretCard, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            controller.SecretZone.Add(secret);
        }

        internal static void RecruitMatching(Game game, Controller controller, IEntity source, Func<IPlayable, bool> predicate, int count = 1)
        {
            for (int i = 0; i < count && !controller.BoardZone.IsFull; i++)
            {
                var pool = controller.DeckZone.OfType<Minion>().Where(m => predicate(m)).ToArray();
                if (pool.Length == 0) return;
                var chosen = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
                if (pool.Length > 1) game.OnRandomHappened(true);
                Generic.RemoveFromZone(controller, chosen);
                Generic.SummonBlock(game, chosen, -1, source);
            }
        }

        internal static void SummonFromHand(Game game, Controller controller, IEntity source, Minion minion)
        {
            if (minion == null || controller.BoardZone.IsFull || minion.Zone != controller.HandZone) return;
            Generic.RemoveFromZone(controller, minion);
            Generic.SummonBlock(game, minion, -1, source);
        }

        internal static bool PlayedCostGreaterOrEqual(IPlayable card, int minCost) =>
            card != null && card.Cost >= minCost;

        internal static Card[] PickDistinct(Game game, IReadOnlyList<Card> pool, int count)
        {
            var list = pool.ToList();
            var picked = new List<Card>(Math.Min(count, list.Count));
            while (picked.Count < count && list.Count > 0)
            {
                int idx = list.Count == 1 ? 0 : game.Random.Next(list.Count);
                if (list.Count > 1) game.OnRandomHappened(true);
                picked.Add(list[idx]);
                list.RemoveAt(idx);
            }
            return picked.ToArray();
        }
    }
}
