using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsSmallCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbf, string id, Action<Card> configure) => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
                configure(card);
            });
            Register(100015, "WW_325", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(QuickdrawRules.Active);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });
                card.Power.PowerTask = new DamageTask(4, EntityType.TARGET, true);
                card.Power.Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET,
                    new SelfCondition(QuickdrawRules.Active));
            });
            Register(102152, "DEEP_002", card => card.Power.PowerTask = new CustomTask((g,c,s,t,k) =>
            {
                if (c.BoardZone.IsFull) return;
                var companions = new[] { "DEEP_002t", "DEEP_002t2", "DEEP_002t3" };
                g.OnRandomHappened(true);
                new SummonTask(companions[g.Random.Next(companions.Length)]).Process(g,c,s,t,k);
            }));
            Register(102153, "DEEP_002t", card => card.Power.Aura =
                new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsSpell });
            Register(102154, "DEEP_002t2", card => card.SetPrintedSpellPower(2));
            Register(102155, "DEEP_002t3", card => {});
            Register(102254, "DEEP_014", card => card.Power.Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new DrawTask()
            });
            Register(102422, "DEEP_023", card => card.Power.Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new HealTask(2, EntityType.FRIENDS)
            });
            Register(102059, "WW_090", card => card.Power.PowerTask =
                ComplexTask.Create(new DamageTask(6, EntityType.ALLMINIONS, true), new SummonTask("WW_090t")));
            Register(102060, "WW_090t", card => {});
            Register(100101, "WW_331", card => card.Power.DeathrattleTask = new AddCardTo("WW_331t", EntityType.HAND));
            Register(100103, "WW_332", card => card.Power.DeathrattleTask = new AddCardTo("WW_331t", EntityType.OP_DECK, 2));
            Register(100102, "WW_331t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_TO_PLAY] = 0 });
                card.Power.PowerTask = new CustomTask((g,c,s,t,k) =>
                {
                    int amount=SpellDamageRules.Amount((IPlayable)s,0);
                    if(amount>0)new DamageTask(amount,EntityType.TARGET).Process(g,c,s,t,k);
                });
            });
            Register(100121, "WW_336", card =>
            {
                card.Power.Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.CountInteractable());
                card.Power.PowerTask = new DamageTask(3,EntityType.ENEMIES,true);
            });
            Register(101162, "WW_366", card =>
                card.Power.Aura = new AdaptiveCostEffect(p => Math.Max(0,p.Controller.HandZone.Count-(p.Zone==p.Controller.HandZone?1:0))));
            Register(101482, "WW_382", card => { card.HasOverload = true; card.Overload = 2; card.Tags[GameTag.OVERLOAD] = 2; });
            Register(100230, "WW_342", card => card.Power.PowerTask = new CustomTask((g,c,s,t,k) =>
            {
                int count = c.HandZone.Count;
                for (int i=0; i<count; i++) new AddEnchantmentTask("WW_342e", EntityType.SOURCE).Process(g,c,s,t,k);
            }));
            Register(100233, "WW_342e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(1)));
            Register(100284, "WW_344", card => card.Power.DeathrattleTask = new CustomTask((g,c,s,t,k) =>
            {
                var spells = c.DeckZone.Where(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 5).ToArray();
                if (spells.Length == 0) return;
                if (spells.Length > 1) g.OnRandomHappened(true);
                Generic.Draw(c,spells[g.Random.Next(spells.Length)]);
            }));
            Register(100553, "WW_351", card => card.Power.PowerTask =
                ComplexTask.Create(new DrawMinionTask(Race.BEAST,1,true),new AddEnchantmentTask("WW_351e",EntityType.STACK)));
            Register(100554, "WW_351e", card => card.Power.Enchant = new Enchant(Effects.ReduceCost(3)));
            Register(102161, "DEEP_005", card => card.Power.DeathrattleTask = new CustomTask((g,c,s,t,k) =>
            {
                var candidates = Cards.RandomPool(g, PoolDestination.Summon, s,c).All
                    .Where(x => x.Type == CardType.MINION && x.Cost <= 3 && x[GameTag.DEATHRATTLE] != 0).ToArray();
                if (candidates.Length == 0) return;
                for (int i=0; i<2 && !c.BoardZone.IsFull; i++)
                {
                    if (candidates.Length > 1) g.OnRandomHappened(true);
                    new SummonTask(SummonSide.DEATHRATTLE,candidates[g.Random.Next(candidates.Length)]).Process(g,c,s,t,k);
                }
            }));
        }
    }
}
