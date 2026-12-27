using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>March of the Lich King: shared Undead death condition and the Four Horsemen.
    /// Existing Core, Path of Arthas and Astalor definitions remain the baseline.</summary>
    internal static class MarchLichKingDeathCards
    {
        private static readonly string[] Horsemen = { "NX2_034", "NX2_034t", "NX2_034t1", "NX2_034t2" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card => {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // Bone Flinger and Noxious Infiltrator: only request a target when an Undead death qualifies.
            Register(80091, "RLK_123", card => ConfigureDamageBattlecry(card, 2, false));
            Register(83942, "RLK_529", card => ConfigureDamageBattlecry(card, 1, true));

            // Unliving Champion and Nerubian Flyer use their printed token definitions.
            Register(84211, "RLK_909t", card => card.Power = new Power());
            Register(86147, "RLK_552", card => ConfigureSummonBattlecry(card, "RLK_909t", 2));
            Register(85650, "RLK_956t", card => card.Power = new Power());
            Register(85649, "RLK_956", card => ConfigureSummonBattlecry(card, "RLK_956t", 1));

            // Shadow Word: Undeath deals one damage event per target, with the normal spell-power modifier.
            Register(84206, "RLK_815", card => {
                Conditional(card);
                card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) =>
                    new DamageTask(UndeadDeathRules.Satisfied(c) ? 4 : 2, EntityType.ENEMIES, true)
                        .Process(g,c,s,t,stack)) };
            });

            Register(84586, "RLK_829", card => {
                Conditional(card);
                card.Power = new Power {
                    Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET, new SelfCondition(UndeadDeathRules.Satisfied)),
                    PowerTask = new DrawTask(2)
                };
            });

            Register(84857, "RLK_832", card => {
                Conditional(card);
                card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                    // Freeze the qualifying list before summoning: summon reactions may themselves create new deaths.
                    var deaths = UndeadDeathRules.SinceLastTurn(c).Where(f => f.DefinitionKnown).ToArray();
                    foreach (var death in deaths)
                    {
                        if (c.BoardZone.IsFull || g.State == State.COMPLETE) break;
                        ComplexTask.SummonRecordedDeath(c,s,death);
                    }
                }) };
            });

            // Rivendare creates the other three; a Horseman's Deathrattle checks distinct friendly death identities.
            Register(86725, Horsemen[0], card => card.Power = new Power {
                DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                    foreach (string id in Horsemen.Skip(1))
                    {
                        if (c.DeckZone.IsFull) break;
                        Generic.ShuffleIntoDeck(c,s,Entity.FromCard(c,Cards.FromId(id)),revealGenerated:true);
                    }
                }) });
            Register(86727, Horsemen[1], ConfigureHorseman);
            Register(86728, Horsemen[2], ConfigureHorseman);
            Register(86729, Horsemen[3], ConfigureHorseman);
        }

        private static void Conditional(Card card)
        {
            card.ConsumesHistory = true;
            card.PoweredUpWhen(UndeadDeathRules.Satisfied);
        }

        private static void ConfigureDamageBattlecry(Card card, int damage, bool minionOnly)
        {
            Conditional(card);
            var requirements = new Dictionary<PlayReq,int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } };
            if (minionOnly) requirements.Add(PlayReq.REQ_MINION_TARGET, 0);
            card.SetPlayRequirements(requirements);
            card.TargetingAvailabilityPredicate = (c, _) => UndeadDeathRules.Satisfied(c);
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (t != null && UndeadDeathRules.Satisfied(c))
                    new DamageTask(damage, EntityType.TARGET).Process(g,c,s,t,stack);
            }) };
        }

        private static void ConfigureSummonBattlecry(Card card, string token, int count)
        {
            Conditional(card);
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (UndeadDeathRules.Satisfied(c)) new SummonTask(token,count).Process(g,c,s,t,stack);
            }) };
        }

        private static void ConfigureHorseman(Card card)
        {
            card.ConsumesHistory = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                var dead = new HashSet<int>(g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                    .Select(f => f.Definition.ReadDefinition().Identity));
                if (Horsemen.All(id => dead.Contains(Cards.FromId(id).Identity)))
                    new DestroyTask(EntityType.OP_HERO).Process(g,c,s,t,stack);
            }) };
        }
    }
}
