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
        private static void ShamanWarlockWarrior(Registration Register)
        {
            Register(61224, "DMF_702", ComplexTask.Create(new DamageTask(3, EntityType.TARGET, spellDmg: true),
                new AddEnchantmentTask("DMF_702e", EntityType.HERO)), configure: MinionTarget);
            Register(61232, "DMF_702e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.Attack_N(3), true));
            Register(61226, "DMF_704", DrawMatching(p => p is Weapon));
            Register(61227, "DMF_705", configure: AfterHeroAttack(ComplexTask.Create(new RandomTask(1, EntityType.MINIONS),
                new AddEnchantmentTask("DMF_705e", EntityType.STACK))));
            Register(63225, "DMF_705e", configure: Buff(1, 1));
            Register(61228, "DMF_706", new CustomTask((g, c, s, t, stack) =>
                new SummonTask("DMF_706t", SelfCondition.HasMyHeroAttackedThisTurn.Eval((IPlayable)s) ? 2 : 1).Process(g, c, s, null, stack)),
                configure: card => { card.ConsumesHistory = true; NeedsSlot(card); });
            Register(63226, "DMF_706t");
            Register(61229, "DMF_707", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MURLOC)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = RandomCardTask.GetCardList(s, CardType.MINION, rarity: Rarity.LEGENDARY, controller: c);
                        if (pool.Count == 0) return;
                        g.OnRandomHappened(true);
                        Generic.DrawCard(c, pool[g.Random.Next(pool.Count)]);
                    })
                }
            });
            Register(61230, "DMF_708", configure: card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HERO, "DMF_708e")
                    { Restless = true, Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller) }
            });
            Register(61662, "DMF_708e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, false, Effects.Attack_N(2),
                new Effect(GameTag.WINDFURY, EffectOperator.ADD, 1)));
            Register(61663, "DMF_709", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>())
                            .Concat(c.BoardZone.Interactable).Where(m => m != s && m.IsRace(Race.TOTEM)).ToArray())
                            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_709e"), (IPlayable)s, m);
                    })
                }
            });
            Register(61664, "DMF_709e", configure: Buff(1, 1));

            Register(61202, "DMF_110", new CustomTask((g, c, s, t, stack) =>
            {
                var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => !m.IsRace(Race.DEMON)).Cast<IPlayable>().ToArray();
                new DamageTask(2, EntityType.STACK).Process(g, c, s, null, new TaskStack { Playables = victims });
            }));
            Register(61203, "DMF_111", new AddEnchantmentTask("DMF_111e", EntityType.TARGET),
                configure: card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON }
                }));
            Register(61881, "DMF_111e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, true,
                Effects.Attack_N(3), Effects.Lifesteal));
            Register(61205, "DMF_113", new CustomTask((g, c, s, t, stack) =>
            {
                var drawn = new List<IPlayable>();
                for (int i = 0; i < 2; i++)
                {
                    var choices = c.DeckZone.OfType<Minion>().ToArray();
                    if (choices.Length == 0) return;
                    if (choices.Length > 1) g.OnRandomHappened(true);
                    var pick = choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)];
                    var result = Generic.Draw(c, pick);
                    if (result != null) drawn.Add(result);
                }
                if (drawn.Count == 2 && drawn.All(x => x is Minion m && m.IsRace(Race.DEMON)))
                    foreach (var x in drawn.Where(x => x.Zone == c.HandZone))
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_113e"), (IPlayable)s, x);
            }));
            Register(61209, "DMF_113e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, Effects.ReduceCost(2)));
            Register(61206, "DMF_114");
            Register(61207, "DMF_115", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var owner in new[] { c, c.Opponent })
                {
                    int before = owner.BaseMana;
                    if (before == 0) continue;
                    owner.BaseMana = before - 1;
                    owner.UsedMana = Math.Max(0, owner.UsedMana - 1);
                    g.Facts.BaseManaChanged(owner, before, s);
                }
            }));
            Register(61648, "DMF_119", ComplexTask.Create(new CustomTask((g, c, s, t, stack) =>
            {
                if (c.HandZone.Count == 0) return;
                int cost = c.HandZone.Min(x => x.Cost);
                var choices = c.HandZone.Where(x => x.Cost == cost).ToArray();
                if (choices.Length > 1) g.OnRandomHappened(true);
                Generic.DiscardBlock(c, choices[choices.Length == 1 ? 0 : g.Random.Next(choices.Length)]);
            }), new AddEnchantmentTask("DMF_119e", EntityType.MINIONS)));
            Register(61883, "DMF_119e", configure: Buff(1, 1));
            Register(61884, "DMF_533", configure: card => card.Power = new Power { DeathrattleTask = new SummonTask("DMF_533t", 2) });
            Register(63273, "DMF_533t");

            Register(61237, "DMF_521", new WeaponTask("DMF_521t"));
            Register(62240, "DMF_521t");
            Register(61238, "DMF_522", new CustomTask((g, c, s, t, stack) =>
                SplitHits.Inline(g, c, s, SpellDamageRules.Amount((IPlayable)s, 5),
                    ComplexTask.DamageRandomTargets(1, EntityType.ALLMINIONS, 1), deathProcessing: false)));
            Register(61242, "DMF_523", configure: card => card.Power = new Power { DeathrattleTask = new AddCardTo("DMF_523t", EntityType.HAND, 2) });
            var tribes = new[] { Race.MECHANICAL, Race.DRAGON, Race.PIRATE };
            Register(61246, "DMF_524", configure: AfterHeroAttack(new CustomTask((g, c, s, t, stack) =>
            {
                var picked = new HashSet<IPlayable>();
                for (int slot = 0; slot < tribes.Length; slot++)
                {
                    var race = tribes[slot];
                    var choices = c.HandZone.Where(p => p is Minion m && m.IsRace(race) && !picked.Contains(p)).ToArray();
                    if (choices.Length == 0) continue;
                    if (choices.Length > 1 && slot + 1 < tribes.Length)
                    {
                        var later = tribes.Skip(slot + 1)
                            .Select(r => c.HandZone.Where(p => p is Minion m && m.IsRace(r) && !picked.Contains(p)).ToArray())
                            .ToArray();
                        var ranked = choices.Select(card =>
                        {
                            picked.Add(card);
                            int fillable = ComplexTask.FillableSlots(later, 0, picked);
                            picked.Remove(card);
                            return (Card: card, Slots: fillable);
                        }).ToArray();
                        int best = ranked.Max(x => x.Slots);
                        choices = ranked.Where(x => x.Slots == best).Select(x => x.Card).ToArray();
                    }
                    if (choices.Length > 1) g.OnRandomHappened(true);
                    var pick = choices.Length == 1 ? choices[0] : choices[g.Random.Next(choices.Length)];
                    picked.Add(pick);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_524e"), (IPlayable)s, pick);
                }
            })));
            Register(61247, "DMF_524e", configure: Buff(1, 1));
            Register(61248, "DMF_525", ComplexTask.DrawOneFromEachCategory(tribes
                .Select(race => new SelfCondition(p => p is Minion m && m.IsRace(race))).ToArray()));
            Register(61252, "DMF_528", configure: card => card.Power = new Power
                { Aura = new AdaptiveCostEffect(p => UniqueTribes(p.Controller)) });
            Register(61262, "DMF_529", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRush),
                    SingleTask = new DamageTask(2, EntityType.OP_HERO)
                }
            });
            Register(61263, "DMF_530", BuffHand("DMF_530e", p => p is Minion m && m.HasTaunt));
            Register(63566, "DMF_530e", configure: Buff(5, 5));
            Register(61426, "DMF_531", BuffHand("DMF_531e", p => p is Minion));
            Register(63160, "DMF_531e", configure: Buff(1, 1));
        }

        private static Action<Card> AfterHeroAttack(ISimpleTask task) => card => card.Power = new Power
        {
            Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = task }
        };

        private static int UniqueTribes(Controller owner)
        {
            var races = SpiritOfTheMountain.Types;
            var assigned = new Dictionary<Race, Minion>();
            bool Assign(Minion minion, HashSet<Race> seen)
            {
                foreach (var race in races)
                {
                    if (!minion.IsRace(race) || !seen.Add(race)) continue;
                    if (assigned.TryGetValue(race, out var other) && !Assign(other, seen)) continue;
                    assigned[race] = minion;
                    return true;
                }
                return false;
            }
            foreach (var m in owner.BoardZone.Interactable) Assign(m, new HashSet<Race>());
            return assigned.Count;
        }
    }
}
