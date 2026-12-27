using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>An immutable crafted weapon comprises an installed tier, one trait and one tier-specific power.
    /// A copy uses the same composed Card definition; saves serialize its graph of native tasks.</summary>
    public static class IgnisWeaponRules
    {
        private static readonly string[] Bodies = { "TTN_060t", "TTN_060t1", "TTN_060t2" };
        private static readonly string[] Traits = { "TTN_060t3", "TTN_060t4", "TTN_060t5", "TTN_060t6", "TTN_060t9" };
        private static readonly string[][] Powers =
        {
            new[] { "TTN_060t7", "TTN_060t8", "TTN_060t10", "TTN_060t12", "TTN_060t13" },
            new[] { "TTN_060t7t", "TTN_060t8t", "TTN_060t10t", "TTN_060t12t", "TTN_060t13t" },
            new[] { "TTN_060t7t1", "TTN_060t8t1", "TTN_060t10t1", "TTN_060t12t1", "TTN_060t13t1" }
        };

        public static bool IsCrafted(Card card) => card != null && Bodies.Contains(card.Id)
            && card[GameTag.MODULAR_ENTITY_PART_1] != 0 && card[GameTag.MODULAR_ENTITY_PART_2] != 0;

        public static Card Compose(Card body, Card trait, Card effect)
        {
            int tier = Array.IndexOf(Bodies, body?.Id);
            int traitIndex = Array.IndexOf(Traits, trait?.Id);
            if (tier < 0 || traitIndex < 0 || effect == null || !Powers[tier].Contains(effect.Id))
                throw new ArgumentException("A Runic weapon requires one valid trait and one matching tier power.");
            // Resolve canonical definitions. Do not trust an entity's temporary buffs or modified text.
            body = Cards.FromId(body.Id);
            trait = Cards.FromId(trait.Id);
            effect = Cards.FromId(effect.Id);
            int special = Array.IndexOf(Powers[tier], effect.Id);
            var tags = new Dictionary<GameTag, int>(body.Tags)
            {
                [GameTag.MODULAR_ENTITY_PART_1] = trait.AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = effect.AssetId
            };
            if (traitIndex == 0) tags[GameTag.POISONOUS] = 1;
            if (traitIndex == 1) tags[GameTag.LIFESTEAL] = 1;
            if (traitIndex == 2) tags[GameTag.WINDFURY] = 1;
            if (traitIndex == 3) tags[CombatRules.Cleave] = 1;
            if (traitIndex == 4) tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
            if (special == 0) tags[GameTag.DEATHRATTLE] = 1;
            if (special == 3) tags[GameTag.BATTLECRY] = 1;
            if (special is 1 or 2 or 4) tags[GameTag.TRIGGER_VISUAL] = 1;
            var requirements = new Dictionary<PlayReq, int>();
            if (special == 3) requirements[PlayReq.REQ_TARGET_IF_AVAILABLE] = 0;
            var raw = tags.Select(p => new Tag(p.Key, p.Value)).Concat(new[]
            {
                new Tag(GameTag.CARDNAME, body.Name), new Tag(GameTag.CARDTEXT, trait.Text + " " + effect.Text)
            }).ToArray();
            var result = new Card(body.Id, body.AssetId, raw, requirements, body.Entourage.ToArray(),
                body.RefTags.Select(p => new Tag(p.Key,p.Value)).ToArray(), preserveText: true);
            result.Implemented = true;
            result.ExcludeFromLegacyRandomPools = true;
            result.Power = new Power
            {
                Aura = trait.Power.Aura,
                Trigger = effect.Power.Trigger,
                PowerTask = effect.Power.PowerTask,
                DeathrattleTask = effect.Power.DeathrattleTask
            };
            return result;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Power power) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = power;
            });
            register(98520, "TTN_751", ConfigureIgnis);
            for (int i = 0; i < Bodies.Length; i++) Add(96479 + i, Bodies[i], new Power());
            int[] traitDbf = { 96486, 96488, 96489, 96490, 100075 };
            for (int i = 0; i < Traits.Length; i++)
                Add(traitDbf[i], Traits[i], i == 4 ? new Power
                {
                    Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1))
                } : new Power());

            var powerDbf = new[,] { { 96491, 96492, 100079, 100085, 100090 },
                { 100088, 100077, 100080, 100086, 100091 }, { 100089, 100078, 100081, 100087, 100092 } };
            for (int tier = 0; tier < 3; tier++)
            {
                int scale = 1 << tier;
                Add(powerDbf[tier,0], Powers[tier][0], new Power { DeathrattleTask = new DamageTask(scale, EntityType.ENEMIES) });
                Add(powerDbf[tier,1], Powers[tier][1], AfterAttack(new ArmorTask(2 * scale)));
                Add(powerDbf[tier,2], Powers[tier][2], AfterAttack(ComplexTask.Create(
                    new RandomMinionTask(GameTag.COST, 2 * scale), new SummonTask())));
                Add(powerDbf[tier,3], Powers[tier][3], new Power { PowerTask = new DamageTask(2 * (tier + 1), EntityType.TARGET) });
                Add(powerDbf[tier,4], Powers[tier][4], AfterAttack(new DrawTask(tier + 1)));
            }
        }

        private static bool IgnisReady(IPlayable source) => ForgeCardTask.HasForged(source.Controller);

        private static void ConfigureIgnis(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // Distinguish otherwise-identical boards with different Forge histories in canonical search/replay state.
            card.ConsumesHistory = true;
            card.PoweredUpWhen(IgnisReady);
            card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("titans/ignis/weapon/v1",
                    new DiscoverThenContinueTask(BaseOffers), new CustomTask(SaveBase),
                    new DiscoverThenContinueTask(TraitOffers), new CustomTask(SaveTrait),
                    new DiscoverThenContinueTask(EffectOffers), new CustomTask(Finish))
            };
        }

        private static Card[] BaseOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            stack.Number = stack.Number1 = 0;
            return ForgeCardTask.HasForged(c) ? Bodies.Select(Cards.FromId).ToArray() : Array.Empty<Card>();
        }
        private static void SaveBase(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            stack.Number = picked != null && Bodies.Contains(picked.Id) ? picked.AssetId : 0;
        }
        private static Card[] TraitOffers(Game g, Controller c, IEntity s, TaskStack stack)
            => stack.Number > 0 ? AssembleRules.Take(g, Traits.Select(Cards.FromId).ToList(), 3) : Array.Empty<Card>();
        private static void SaveTrait(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            stack.Number1 = picked != null && Traits.Contains(picked.Id) ? picked.AssetId : 0;
        }
        private static Card[] EffectOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (stack.Number == 0 || stack.Number1 == 0) return Array.Empty<Card>();
            var body = Cards.FromAssetId(stack.Number);
            int tier = Array.IndexOf(Bodies, body.Id);
            return tier >= 0 ? AssembleRules.Take(g, Powers[tier].Select(Cards.FromId).ToList(), 3) : Array.Empty<Card>();
        }
        private static void Finish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault()?.Card;
            if (stack.Number == 0 || stack.Number1 == 0 || picked == null) return;
            var body = Cards.FromAssetId(stack.Number);
            int tier = Array.IndexOf(Bodies, body.Id);
            if (tier < 0 || !Powers[tier].Contains(picked.Id)) return;
            var weapon = Compose(body, Cards.FromAssetId(stack.Number1), picked);
            Generic.AddHandPhase(c, Entity.FromCard(c, weapon, new EntityData
            {
                [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id
            }));
        }

        private static Power AfterAttack(ISimpleTask task) => new Power
        {
            Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = task
            }
        };
    }
}
