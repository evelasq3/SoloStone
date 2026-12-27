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
        private static void Neutrals(Registration Register)
        {
            Register(60916, "DMF_044");
            Register(61298, "DMF_190");
            Register(61428, "DMF_532");
            Register(61622, "DMF_067", configure: PrizeVendor.Configure);
            Register(61151, "DMF_511", configure: FoxyFraud.Configure);
            Register(61972, "YOP_034", configure: RunawayBlackwing.Configure);
            Register(61939, "YOP_001", configure: card => IllidariStudies.Configure(card, "wild/YOP_001/v1"));
            Register(61625, "DMF_068", configure: card => card.Power = new Power { Trigger = ForgetfulRules.Trigger() });
            Register(61629, "DMF_070", configure: card => card.Tags[CombatRules.Cleave] = 1);
            Register(61620, "DMF_066", ComplexTask.Create(new DamageTask(4, EntityType.HERO), new DamageTask(4, EntityType.OP_HERO)));
            Register(61898, "DMF_091", ComplexTask.Create(new IncludeAdjacentTask(EntityType.SOURCE),
                new AddEnchantmentTask("DMF_091e2", EntityType.STACK)));
            Register(62046, "DMF_091e2", configure: Buff(1, 1));
            Register(61299, "DMF_191", configure: card => card.Power = new Power { DeathrattleTask = new SilenceTask(EntityType.ALLMINIONS) });
            Register(61676, "DMF_081", new CustomTask((g, c, s, t, stack) =>
            {
                var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c.Opponent);
                if (!pool.TryMinionsOfCost(4, out var choices) || choices.Count == 0) return;
                g.OnRandomHappened(true);
                Generic.DrawCard(c.Opponent, choices[g.Random.Next(choices.Count)]);
            }));
            Register(61580, "DMF_062", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.NumElementalsPlayedLastTurn > 0 && t is ICharacter victim)
                    victim.TakeDamage((IPlayable)s, 3);
            }), configure: card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (c, _) => c.NumElementalsPlayedLastTurn > 0;
            });
            Register(61626, "DMF_069", configure: card => card.Power = new Power
                { DeathrattleTask = DrawMatching(p => p is Minion, "DMF_069e") });
            Register(62045, "DMF_069e", configure: Buff(3, 3));
            Register(61672, "DMF_079", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.SecretZone.IsFull) return;
                var secrets = c.DeckZone.OfType<Spell>().Where(x => x.IsSecret && !c.SecretZone.HasSameCard(x.Card)).ToArray();
                if (secrets.Length == 0) return;
                g.OnRandomHappened(true);
                var secret = secrets[g.Random.Next(secrets.Length)];
                c.DeckZone.Remove(secret);
                Generic.CastAutomaticSpell(c, g, secret, null, 0);
            }));
            Register(62049, "DMF_125", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.HandZone.Count > 0 && !c.DeckZone.IsFull)
                {
                    int cost = c.HandZone.Min(x => x.Cost);
                    var low = c.HandZone.Where(x => x.Cost == cost).ToArray();
                    if (low.Length > 1) g.OnRandomHappened(true);
                    var chosen = low[low.Length == 1 ? 0 : g.Random.Next(low.Length)];
                    Generic.ShuffleIntoDeck(c, s, c.HandZone.Remove(chosen));
                }
                Generic.Draw(c);
            }));
            Register(61297, "DMF_189", BuffHand("DMF_189e", p => p is Minion));
            Register(62110, "DMF_189e", configure: Buff(2, 2));
            Register(60892, "DMF_202", new CustomTask((g, c, s, t, stack) =>
            {
                int count = c.HandZone.OfType<Minion>().Count();
                if (count > 0) new SummonTask("DMF_523t", count).Process(g, c, s, null, stack);
            }));
            Register(61243, "DMF_523t");
            Register(61235, "DMF_520", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && !m.Untouchable && m.IsRush),
                    SingleTask = new AddEnchantmentTask("DMF_520e", EntityType.TARGET)
                }
            });
            Register(61236, "DMF_520e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Attack_N(2)));
        }

        private static Action<Card> Buff(int attack, int health) => card =>
            BlackTemple.BlackTempleCards.ConfigureEnchant(card, false, Effects.Attack_N(attack), Effects.Health_N(health));

        private static ISimpleTask DrawMatching(Func<IPlayable, bool> predicate, string enchant = null) =>
            new CustomTask((g, c, s, t, stack) =>
            {
                var choices = c.DeckZone.Where(predicate).ToArray();
                if (choices.Length == 0) return;
                if (choices.Length > 1) g.OnRandomHappened(true);
                var choice = choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)];
                var drawn = Generic.Draw(c, choice);
                if (enchant != null && drawn != null && drawn.Zone == c.HandZone && predicate(drawn))
                    Generic.AddEnchantmentBlock(g, Cards.FromId(enchant), (IPlayable)s, drawn);
            });

        private static ISimpleTask BuffHand(string id, Func<IPlayable, bool> predicate)
        {
            return new CustomTask((g, c, s, t, stack) =>
            {
                var choices = c.HandZone.Where(predicate).ToArray();
                if (choices.Length == 0) return;
                if (choices.Length > 1) g.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(g, Cards.FromId(id), (IPlayable)s,
                    choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)]);
            });
        }
    }
}
