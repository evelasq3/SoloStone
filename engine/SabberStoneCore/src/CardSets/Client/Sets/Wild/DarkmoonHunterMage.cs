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
        private static void HunterMage(Registration Register)
        {
            Register(61690, "DMF_084", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var death in ComplexTask.PickDeathrattles(c, 3))
                {
                    if (c.BoardZone.IsFull) break;
                    ComplexTask.SummonRecordedDeath(c, s, death);
                }
            }), configure: card => { card.ConsumesHistory = true; NeedsSlot(card); });
            Register(61699, "DMF_085", configure: card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    SplitHits.Inline(g, c, s, 4, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2), deathProcessing: false))
            });
            Register(61700, "DMF_086", new CustomTask((g, c, s, t, stack) =>
                new SummonTask("DMF_086e", 1 + c.SecretZone.Count(x => x.Card.IsSecret)).Process(g, c, s, null, stack)),
                configure: NeedsSlot);
            Register(61701, "DMF_086e");
            Register(61839, "DMF_088", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = AfterAttackRules.Register(61839, Secrets(), CastSecret())
                }
            });
            Register(61682, "DMF_122", new DecisionBattlecryTask("wild/DMF_122/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var choices = SecretPool(c, s, excludeActive: false);
                    return choices.Length > 3 ? DiscoverTask.GetChoices(new[] { choices }, 3, g.Random) : choices;
                }, DiscoverRealRules.PrepareDiscover), TakeOffer()));
            Register(61683, "DMF_123", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    Condition = new SelfCondition(p => p.Controller.BoardZone.Interactable.Count() >= 2 && !p.Controller.BoardZone.IsFull),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        g.OnRandomHappened(true);
                        new SummonTask(new[] { "NEW1_032", "NEW1_033", "NEW1_034" }[g.Random.Next(3)]).Process(g, c, s, null, stack);
                    }))
                }
            });
            Register(61176, "DMF_100", new AddCardTo("DMF_100t", EntityType.HAND, 2));
            Register(61583, "DMF_100t");
            Register(61178, "DMF_102", configure: card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
                    {
                        Restless = true,
                        Condition = new SelfCondition(p => p.Card.IsSecret &&
                            !p.Game.HistoryFacts.Query.Plays().Any(h => h.ControllerId == p.Controller.Id &&
                                h.Turn == p.Game.Turn && h.DefinitionKnown && h.Definition.ReadDefinition().IsSecret))
                    }
                };
            });
            Register(61179, "DMF_103", new CustomTask((g, c, s, t, stack) =>
                SplitHits.Inline(g, c, s, SpellDamageRules.Amount((IPlayable)s, 10),
                    ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: false)));
            Register(61180, "DMF_104", new CustomTask((g, c, s, t, stack) =>
                new SummonTask("DMF_104t", 1 + c.NumElementalsPlayedLastTurn).Process(g, c, s, null, stack)),
                configure: NeedsSlot);
            Register(61695, "DMF_104t");
            Register(61584, "DMF_106", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.SecretZone.Any(x => x.Card.IsSecret) && !c.BoardZone.IsFull)
                    Generic.Copy(c, s, (IPlayable)s, Zone.PLAY, preserveBoardMinionState: true);
            }));
            Register(61585, "DMF_107", configure: card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true, TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(p =>
                        {
                            var history = p.Game.HistoryFacts.Query;
                            return !history.HeroTookDamage(p.Controller.Id, history.ThisTurn);
                        }),
                        SingleTask = ComplexTask.Secret(new DrawTask(3))
                    }
                };
            });
            Register(61589, "DMF_109", new CustomTask((g, c, s, t, stack) =>
            {
                int count = 1 + c[CombatRules.SecretTriggeredCount];
                new DrawTask(count).Process(g, c, s, null, stack);
            }));
        }

        private static ISimpleTask TakeOffer() => new CustomTask((g, c, s, t, stack) =>
        {
            foreach (var choice in stack.Playables)
                if (Generic.RemoveFromZone(c, choice)) Generic.AddHandPhase(c, choice);
            stack.Playables.Clear();
        });

        private static void NeedsSlot(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
        }
    }
}
