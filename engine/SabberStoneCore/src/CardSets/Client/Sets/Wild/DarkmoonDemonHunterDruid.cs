using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class DarkmoonFaireCards
    {
        private static void DemonHunterDruid(Registration Register)
        {
            Register(61123, "DMF_217", configure: card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    { Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] > 0) }
            });
            Register(61125, "DMF_219", new AddEnchantmentTask("DMF_219e", EntityType.HERO));
            Register(62073, "DMF_219e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, true,
                Effects.Attack_N(4), Effects.Immune));
            Register(61127, "DMF_221", ComplexTask.Create(new IncludeAdjacentTask(EntityType.TARGET, true),
                new DamageTask(1, EntityType.STACK, spellDmg: true)), configure: MinionTarget);
            Register(61128, "DMF_222", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[GameTag.OUTCAST] > 0),
                    SingleTask = new AddEnchantmentTask("DMF_222e", EntityType.SOURCE)
                }
            });
            Register(61142, "DMF_222e", configure: Buff(1, 1));
            Register(61129, "DMF_223", configure: card => card.Power = new Power { DeathrattleTask = new SummonTask("DMF_223t", 2) });
            Register(61150, "DMF_223t");
            Register(61131, "DMF_225", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion victim)) return;
                new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                if (!victim.IsDead && !victim.ToBeDestroyed) return;
                var copy = Entity.FromCard(c, s.Card);
                TemporaryRules.Make(copy);
                Generic.AddHandPhase(c, copy);
            }), configure: MinionTarget);
            Register(61132, "DMF_226", configure: card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET,
                    new SelfCondition(p => p.Controller.Hero.AttackDamage >= 6))
            });
            Register(61133, "DMF_227", EffectContext.Task(ctx => ctx.PlayedFromEdge ?
                ctx.RunLegacy(new DamageTask(1, EntityType.ENEMIES)) : TaskState.COMPLETE));
            Register(61135, "DMF_229", new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = Generic.Draw(c);
                if (drawn?.Zone != c.HandZone) return;
                var mark = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("DMF_229e2"));
                mark[PayloadRules.Link] = drawn.Id;
                mark.Power.Trigger.Activate(mark);
            }));
            Register(61148, "DMF_229e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Attack_N(4), true));
            Register(63540, "DMF_229e2", configure: card =>
            {
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                Trigger.SurviveCounteredPlay(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment mark) || mark[PayloadRules.Link] != t?.Id) return;
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_229e"), mark.Creator, c.Hero);
                        mark.Remove();
                    })
                }};
            });
            Register(61137, "DMF_231", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.HandZone.Count == 0) return;
                var edges = new[] { c.HandZone.First(), c.HandZone.Last() };
                foreach (var edge in edges.Distinct()) Generic.Copy(c, s, edge, Zone.HAND);
            }));

            Register(61449, "DMF_057", ComplexTask.Create(new DamageTask(3, EntityType.TARGET, spellDmg: true),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var mark = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("DMF_057e"));
                    CostRules.AddNextCardRule(c, cardType: CardType.SPELL, expiryTurn: g.Turn, enchantmentId: mark.Id, reduction: 2);
                })), configure: MinionTarget);
            Register(61456, "DMF_057e", configure: card => card.Power = new Power());
            Register(61460, "DMF_059");
            Register(61461, "DMF_060", configure: card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => PlayerCasts(p.Controller)) };
            });
            Register(61650, "DMF_075a");
            Register(61651, "DMF_075a2");
            Register(61649, "DMF_075", new DecisionSpellTask("wild/DMF_075/v1",
                new CustomTask((g, c, s, t, stack) => stack.Number = Generic.Draw(c)?.Cost ?? -1),
                new DiscoverThenContinueTask((g, c, s, stack) => stack.Number < 0 || c.DeckZone.Count == 0
                    ? Array.Empty<Card>() : new[] { Cards.FromId("DMF_075a"), Cards.FromId("DMF_075a2") }),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Playables.Count != 1 || c.DeckZone.Count == 0) return;
                    bool more = stack.Playables[0].Card.Id == "DMF_075a";
                    int next = c.DeckZone.TopCard.Cost;
                    if (more ? next > stack.Number : next < stack.Number) Generic.Draw(c);
                })));
            Register(61604, "DMF_732", ComplexTask.Create(new ArmorTask(8), new RandomMinionTask(GameTag.COST, 8), new SummonTask()));
            Register(61605, "DMF_733", ComplexTask.Create(new AddCardTo("DMF_058", EntityType.HAND), new AddCardTo("DMF_057", EntityType.HAND)));
            Register(61606, "DMF_734", configure: card => card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Create(new RandomTask(1, EntityType.MINIONS),
                    new AddEnchantmentTask("DMF_734e", EntityType.STACK))
            });
            Register(67283, "DMF_734e", configure: card => card.Power = new Power { DeathrattleTask = new SummonTask("DMF_734") });
        }

        private static void MinionTarget(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
        }
    }
}
