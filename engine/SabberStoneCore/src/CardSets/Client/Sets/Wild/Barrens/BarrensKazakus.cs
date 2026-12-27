using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Barrens
{
    /// <summary>
    /// Kazakus, Golem Shaper (BAR_079): 3-step custom Golem crafting using native DecisionBattlecryTask
    /// + DiscoverThenContinueTask, mirroring IgnisWeaponRules so snapshots and choice UI stay native.
    /// </summary>
    internal static class BarrensKazakus
    {
        private static readonly string[] Golems = { "BAR_079_m1", "BAR_079_m2", "BAR_079_m3" };

        private static readonly (string Herb, int DbfId, GameTag Keyword)[] KeywordHerbs =
        {
            ("BAR_079t4", 63644, GameTag.RUSH),
            ("BAR_079t5", 63645, GameTag.TAUNT),
            ("BAR_079t6", 63646, GameTag.DIVINE_SHIELD),
            ("BAR_079t7", 63647, GameTag.LIFESTEAL),
            ("BAR_079t8", 63648, GameTag.STEALTH),
            ("BAR_079t9", 63649, GameTag.POISONOUS),
        };

        private static readonly (string[] Herbs, int[] DbfIds)[] BattlecryHerbs =
        {
            (new[] { "BAR_079t10", "BAR_079t10b", "bar_079t10c" }, new[] { 63650, 68234, 68235 }), // Wildvine: +1/+1, +2/+2, +4/+4
            (new[] { "BAR_079t11", "BAR_079t11",  "BAR_079t11"  }, new[] { 63651, 63651, 63651 }), // Gromsblood: summon a copy
            (new[] { "BAR_079t12", "BAR_079t12b", "BAR_079t12c" }, new[] { 63652, 71655, 71659 }), // Icecap: Freeze 1/2/all enemies
            (new[] { "BAR_079t13", "BAR_079t13b", "BAR_079t13c" }, new[] { 63653, 63654, 63656 }), // Firebloom: 3 dmg to 1/2/all
            (new[] { "BAR_079t14", "BAR_079t14b", "BAR_079t14c" }, new[] { 63657, 63658, 63659 }), // Mageroyal: Spell Damage +1/+2/+4
            (new[] { "BAR_079t15", "BAR_079t15b", "BAR_079t15c" }, new[] { 63660, 63661, 63662 }), // Kingsblood: Draw 1/2/4
        };

        private static readonly string[] WildvineEnchants = { "BAR_079t10e", "BAR_079t10be", "BAR_079t10ce" };
        private static readonly int[] WildvineStats = { 1, 2, 4 };
        private static readonly int[] SpellDamageBonus = { 1, 2, 4 };
        private static readonly int[] DrawCount = { 1, 2, 4 };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            BarrensShared.Register(register, 62588, "BAR_079", ConfigureKazakus);

            BarrensShared.Register(register, 63666, "BAR_079_m1");
            BarrensShared.Register(register, 63667, "BAR_079_m2");
            BarrensShared.Register(register, 63668, "BAR_079_m3");

            foreach (var (herb, dbf, _) in KeywordHerbs)
                BarrensShared.Register(register, dbf, herb);

            var registered = new HashSet<string>(StringComparer.Ordinal);
            for (int h = 0; h < BattlecryHerbs.Length; h++)
            {
                for (int t = 0; t < 3; t++)
                {
                    string id = BattlecryHerbs[h].Herbs[t];
                    if (registered.Add(id))
                        BarrensShared.Register(register, BattlecryHerbs[h].DbfIds[t], id);
                }
            }

            BarrensShared.Register(register, 68236, "BAR_079t10e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));
            BarrensShared.Register(register, 68237, "BAR_079t10be", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));
            BarrensShared.Register(register, 68238, "BAR_079t10ce", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(4)));
        }

        private static void ConfigureKazakus(Card card)
        {
            card.PoweredUpWhen(NoFourCostInDeck);
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("barrens/kazakus/golem/v1",
                    new DiscoverThenContinueTask(GolemOffers), new CustomTask(SaveGolem),
                    new DiscoverThenContinueTask(KeywordOffers), new CustomTask(SaveKeyword),
                    new DiscoverThenContinueTask(BattlecryOffers), new CustomTask(FinishGolem))
            };
        }

        private static bool NoFourCostInDeck(IPlayable source) =>
            source?.Controller != null && !source.Controller.DeckZone.Any(p => p.Cost == 4);

        private static Card[] GolemOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            stack.Number = 0;
            stack.Number1 = 0;
            if (c.DeckZone.Any(p => p.Cost == 4)) return Array.Empty<Card>();
            return Golems.Select(Cards.FromId).ToArray();
        }

        private static void SaveGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            stack.Number = picked != null && Golems.Contains(picked.Id) ? picked.AssetId : 0;
        }

        private static Card[] KeywordOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (stack.Number == 0) return Array.Empty<Card>();
            return BarrensShared.PickDistinct(g, KeywordHerbs.Select(h => Cards.FromId(h.Herb)).ToList(), 3);
        }

        private static void SaveKeyword(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            stack.Number1 = picked != null && KeywordHerbs.Any(h => h.Herb == picked.Id) ? picked.AssetId : 0;
        }

        private static Card[] BattlecryOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (stack.Number == 0 || stack.Number1 == 0) return Array.Empty<Card>();
            var golem = Cards.FromAssetId(stack.Number);
            int tier = Array.IndexOf(Golems, golem.Id);
            if (tier < 0) return Array.Empty<Card>();
            var pool = BattlecryHerbs.Select(entry => Cards.FromId(entry.Herbs[tier])).ToList();
            return BarrensShared.PickDistinct(g, pool, 3);
        }

        private static void FinishGolem(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            if (stack.Number == 0 || stack.Number1 == 0 || picked == null) return;
            var body = Cards.FromAssetId(stack.Number);
            var keywordCard = Cards.FromAssetId(stack.Number1);
            int tier = Array.IndexOf(Golems, body.Id);
            if (tier < 0) return;

            var crafted = ComposeGolem(body, keywordCard, picked, tier);
            if (crafted == null) return;
            BarrensShared.AddCardToHand(c, s, crafted);
        }

        internal static Card ComposeGolem(Card body, Card keywordCard, Card battlecryCard, int tier)
        {
            int kwIndex = -1;
            for (int i = 0; i < KeywordHerbs.Length; i++)
                if (KeywordHerbs[i].Herb == keywordCard.Id) { kwIndex = i; break; }

            int bcIndex = -1;
            for (int i = 0; i < BattlecryHerbs.Length; i++)
                if (BattlecryHerbs[i].Herbs[tier] == battlecryCard.Id) { bcIndex = i; break; }

            if (kwIndex < 0 || bcIndex < 0) return null;

            body = Cards.FromId(body.Id);
            keywordCard = Cards.FromId(keywordCard.Id);
            battlecryCard = Cards.FromId(battlecryCard.Id);

            var tags = new Dictionary<GameTag, int>(body.Tags)
            {
                [KeywordHerbs[kwIndex].Keyword] = 1,
                [GameTag.MODULAR_ENTITY_PART_1] = keywordCard.AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = battlecryCard.AssetId
            };

            ISimpleTask battlecry = null;
            if (bcIndex == 4)
            {
                // Mageroyal: Spell Damage +1 / +2 / +4
                tags[GameTag.SPELLPOWER] = SpellDamageBonus[tier];
            }
            else
            {
                tags[GameTag.BATTLECRY] = 1;
                battlecry = BuildBattlecry(bcIndex, tier);
            }

            var raw = tags.Select(p => new Tag(p.Key, p.Value)).Concat(new[]
            {
                new Tag(GameTag.CARDNAME, body.Name),
                new Tag(GameTag.CARDTEXT, keywordCard.Text + " " + battlecryCard.Text)
            }).ToArray();

            var result = new Card(body.Id, body.AssetId, raw, new Dictionary<PlayReq, int>(),
                body.Entourage.ToArray(), body.RefTags.Select(p => new Tag(p.Key, p.Value)).ToArray(), preserveText: true);
            result.Implemented = true;
            result.ExcludeFromLegacyRandomPools = true;
            result.Power = battlecry != null ? new Power { PowerTask = battlecry } : new Power();
            return result;
        }

        internal static readonly (string Key, Action<Game, Controller, IEntity, IPlayable, TaskStack> Run)[] BattlecryRecipes =
        {
            ("barrens/kazakus/wildvine/t0/v1", WildvineT0),
            ("barrens/kazakus/wildvine/t1/v1", WildvineT1),
            ("barrens/kazakus/wildvine/t2/v1", WildvineT2),
            ("barrens/kazakus/gromsblood/v1", GromsbloodCopy),
            ("barrens/kazakus/icecap/t0/v1", IcecapT0),
            ("barrens/kazakus/icecap/t1/v1", IcecapT1),
            ("barrens/kazakus/icecap/all/v1", IcecapAll),
            ("barrens/kazakus/firebloom/t0/v1", FirebloomT0),
            ("barrens/kazakus/firebloom/t1/v1", FirebloomT1),
            ("barrens/kazakus/firebloom/all/v1", FirebloomAll),
        };

        private static ISimpleTask BuildBattlecry(int bcIndex, int tier) => (bcIndex, tier) switch
        {
            // Wildvine: Give your other minions +1/+1, +2/+2, +4/+4
            (0, 0) => new CustomTask(BattlecryRecipes[0].Run),
            (0, 1) => new CustomTask(BattlecryRecipes[1].Run),
            (0, 2) => new CustomTask(BattlecryRecipes[2].Run),
            // Gromsblood: Summon a copy of this
            (1, _) => new CustomTask(BattlecryRecipes[3].Run),
            // Icecap: Freeze 1 / 2 / all random enemy minions
            (2, 0) => new CustomTask(BattlecryRecipes[4].Run),
            (2, 1) => new CustomTask(BattlecryRecipes[5].Run),
            (2, 2) => new CustomTask(BattlecryRecipes[6].Run),
            // Firebloom: Deal 3 damage to 1 / 2 / all random enemy minions
            (3, 0) => new CustomTask(BattlecryRecipes[7].Run),
            (3, 1) => new CustomTask(BattlecryRecipes[8].Run),
            (3, 2) => new CustomTask(BattlecryRecipes[9].Run),
            // Kingsblood: Draw 1 / 2 / 4
            (5, 0) => new DrawTask(DrawCount[0]),
            (5, 1) => new DrawTask(DrawCount[1]),
            (5, 2) => new DrawTask(DrawCount[2]),
            _ => null
        };

        private static void WildvineT0(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => BuffOthers(g, c, s, 0);
        private static void WildvineT1(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => BuffOthers(g, c, s, 1);
        private static void WildvineT2(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => BuffOthers(g, c, s, 2);

        private static void BuffOthers(Game g, Controller c, IEntity s, int tier) =>
            BarrensShared.GiveAll(g, s, c.BoardZone.Interactable.Where(m => m.Id != s.Id && !m.IsDead), WildvineEnchants[tier]);

        private static void GromsbloodCopy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is Minion me && !c.BoardZone.IsFull)
                new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, me, stack);
        }

        private static void IcecapT0(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => FreezeRandom(g, c, 1);
        private static void IcecapT1(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => FreezeRandom(g, c, 2);

        private static void FreezeRandom(Game g, Controller c, int count)
        {
            foreach (var m in BarrensShared.PickRandomInteractable(g, c.Opponent.BoardZone.Interactable.Where(x => !x.IsFrozen), count))
                m.IsFrozen = true;
        }

        private static void IcecapAll(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var m in c.Opponent.BoardZone.Interactable.ToList())
                m.IsFrozen = true;
        }

        private static void FirebloomT0(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => FirebloomRandom(g, c, s, 1);
        private static void FirebloomT1(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) => FirebloomRandom(g, c, s, 2);

        private static void FirebloomRandom(Game g, Controller c, IEntity s, int count) =>
            BarrensShared.DamageWave((IPlayable)s, BarrensShared.PickRandomInteractable(g, c.Opponent.BoardZone.Interactable, count), 3, false);

        private static void FirebloomAll(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            BarrensShared.DamageWave((IPlayable)s, c.Opponent.BoardZone.Interactable, 3, false);
    }
}
