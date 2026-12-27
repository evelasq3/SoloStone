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
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class SunkenCity
    {
        private static void ClassCardsB(Action<int, string, Action<Card>> r)
        {
            DemonHunter(r);
            Rogue(r);
            Shaman(r);
            Warlock(r);
            Warrior(r);
        }

        private static bool HeroAttackedThisTurn(IPlayable p) => p.Controller.Hero.NumAttacksThisTurn > 0;
        private static bool HooktuskReady(IPlayable p) => p.Game.HistoryFacts.Query.Summons()
            .Count(f => f.ControllerId == p.Controller.Id && f.EntityId != p.Id && f.Races.Contains(Race.PIRATE)) >= 7;
        private static bool HasWeaponEquipped(IPlayable p) => p.Controller.Hero.Weapon != null;

        private static void DemonHunter(Action<int, string, Action<Card>> r)
        {
            // [TSC_006] Multi-Strike (2) — Give your hero +2 Attack this turn. They may attack an additional enemy minion.
            R(r, 71694, "TSC_006", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                Buff(g, s, c.Hero, "TSC_006e");
                Buff(g, s, c.Hero, "TSC_006e2");
                c.Hero.ExtraAttacksThisTurn += 1;
            })));
            R(r, 72601, "TSC_006e", card => Enchant(card, Effects.Attack_N(2)));
            R(r, 78101, "TSC_006e2");

            // [TSC_057] Azsharan Defector (4) 5/3 Rush — Deathrattle: Put a 'Sunken Defector' on the bottom of your deck.
            R(r, 72657, "TSC_057", card => Death(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_057t")))));
            R(r, 75064, "TSC_057t", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.SELF,
                new CustomTask((g, c, s, t, k) =>
                {
                    var victim = Pick(g, EnemyMinions(c));
                    if (victim != null) Generic.DamageCharFunc((IPlayable)s, victim, 5, false);
                })));

            // [TSC_058] Predation (2) — Deal 2 damage. Costs (0) if you played a Naga while holding this.
            R(r, 72984, "TSC_058", card =>
            {
                card.ConsumesHistory = true;
                Target(card);
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(_ => 0, EffectOperator.SET, new SelfCondition(PlayedNagaWhileHolding)),
                    PowerTask = Dmg(2, EntityType.TARGET, true)
                };
            });
            R(r, 76456, "TSC_058e", card => Enchant(card, Effects.SetCost(0)));

            // [TSC_217] Wayward Sage (2) 2/2 — Outcast: Reduce the Cost of the left and right-most cards in your hand by (1).
            R(r, 73721, "TSC_217", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!OutcastRules.PlayedFromEdge((IPlayable)s) || c.HandZone.Count == 0) return;
                var left = c.HandZone[0];
                var right = c.HandZone[c.HandZone.Count - 1];
                Buff(g, s, left, "TSC_217e");
                if (right.Id != left.Id) Buff(g, s, right, "TSC_217e");
            })));
            R(r, 73722, "TSC_217e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TSC_218] Lady S'theno (3) 2/4 — Immune while attacking. After you cast a spell, attack the lowest Health enemy.
            R(r, 73723, "TSC_218", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, k) => { if (s is Minion me) me.IsImmune = true; })
                    },
                    new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, k) => { if (s is Minion me) me.IsImmune = false; })
                    },
                    new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is Minion me) || !Alive(me)) return;
                            var pool = Enemies(c).ToArray();
                            if (pool.Length == 0) return;
                            int minHp = pool.Min(e => e.Health);
                            var victim = Pick(g, pool.Where(e => e.Health == minHp));
                            if (victim != null) Generic.ForcedAttack(c, me, victim, skipDeathPhase: false);
                        })
                    })
            });

            // [TSC_608] Abyssal Depths (3) — Draw your two lowest Cost minions.
            R(r, 71922, "TSC_608", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                {
                    var minions = c.DeckZone.Where(p => p is Minion).ToArray();
                    if (minions.Length == 0) return;
                    int minCost = minions.Min(m => m.Cost);
                    var pick = Pick(g, minions.Where(m => m.Cost == minCost));
                    if (pick != null) Generic.Draw(c, pick);
                }
            })));

            // [TSC_609] Coilskar Commander (6) 2/6 Taunt — Battlecry: If you've cast 3 spells while holding this, summon two copies of this.
            R(r, 71921, "TSC_609", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!Cast3SpellsWhileHolding((IPlayable)s) || !(s is Minion me)) return;
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
                }));
            });

            // [TSC_610] Glaiveshark (4) 4/3 — Battlecry: If your hero attacked this turn, deal 2 damage to all enemies.
            R(r, 71919, "TSC_610", card =>
            {
                card.PoweredUpWhen(HeroAttackedThisTurn);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (c.Hero.NumAttacksThisTurn > 0) DamageAll(s, Enemies(c), 2, false);
                }));
            });

            // [TSC_915] Bone Glaive (5) 4/2 weapon — Battlecry: Dredge.
            R(r, 72117, "TSC_915", card => Power(card, DredgeBattlecry("client/TSC_915/v1", null)));
        }

        private static void Rogue(Action<int, string, Action<Card>> r)
        {
            // [TSC_085] Cutlass Courier (3) 2/5 — After your hero attacks, draw a Pirate.
            R(r, 77208, "TSC_085", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) => DrawWhere(g, c, p => IsRace(p, Race.PIRATE)))));

            // [TSC_086] Swordfish (3) 2/3 weapon — Battlecry: Dredge. If it's a Pirate, give this weapon and the Pirate +2 Attack.
            R(r, 77210, "TSC_086", card => Power(card, DredgeBattlecry("client/TSC_086/v1", (g, c, s, chosen) =>
            {
                if (!IsRace(chosen, Race.PIRATE)) return;
                Buff(g, s, chosen, "TSC_086e");
                if (c.Hero.Weapon != null) Buff(g, s, c.Hero.Weapon, "TSC_086e");
            })));
            R(r, 77212, "TSC_086e", card => Enchant(card, Effects.Attack_N(2)));

            // [TSC_912] Azsharan Vessel (5) — Summon two 3/3 Pirates with Stealth. Put a 'Sunken Vessel' on the bottom of your deck.
            R(r, 72111, "TSC_912", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++) SummonCard(g, c, s, "TSC_912t3");
                PutOnBottom(c, s, Cards.FromId("TSC_912t"));
            })));
            R(r, 72112, "TSC_912t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++) SummonCard(g, c, s, "TSC_912t2");
            })));
            R(r, 72118, "TSC_912t2");
            R(r, 72579, "TSC_912t3");

            // [TSC_916] Gone Fishin' (1) — Dredge. Combo: Draw a card.
            R(r, 72119, "TSC_916", card => Power(card, DredgeSpell("client/TSC_916/v1", (g, c, s, chosen) =>
            {
                if (c.IsComboActive) Generic.Draw(c);
            })));

            // [TSC_932] Blood in the Water (6) — Deal 3 damage to an enemy. Summon a 5/5 Shark with Rush.
            R(r, 72473, "TSC_932", card =>
            {
                Target(card, enemy: true);
                Power(card, ComplexTask.Create(Dmg(3, EntityType.TARGET, true), new SummonTask("TSC_932t", SummonSide.SPELL)));
            });
            R(r, 72532, "TSC_932t");

            // [TSC_933] Bootstrap Sunkeneer (5) 4/4 — Combo: Put an enemy minion on the bottom of your opponent's deck.
            R(r, 72480, "TSC_933", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (c.IsComboActive && t is Minion m) PutMinionOnBottom(c.Opponent, m, s);
                }));
            });

            // [TSC_934] Pirate Admiral Hooktusk (7) 8/8 — Battlecry: If you've summoned 7 other Pirates this game, plunder the enemy!
            R(r, 72495, "TSC_934", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(HooktuskReady);
                Power(card, new DecisionBattlecryTask("client/TSC_934/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        HooktuskReady((IPlayable)s)
                            ? new[] { Cards.FromId("TSC_934t"), Cards.FromId("TSC_934t2"), Cards.FromId("TSC_934t3") }
                            : Array.Empty<Card>()),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var offer = k.Playables?.LastOrDefault();
                        if (offer == null) return;
                        switch (offer.Card.Id)
                        {
                            case "TSC_934t":
                                for (int i = 0; i < 5 && !c.HandZone.IsFull; i++)
                                {
                                    var stolen = Pick(g, c.Opponent.DeckZone);
                                    if (stolen == null) break;
                                    var cardDef = stolen.Card;
                                    c.Opponent.DeckZone.Remove(stolen);
                                    c.Opponent.SetasideZone.Add(stolen);
                                    Give(c, s, cardDef);
                                }
                                break;
                            case "TSC_934t2":
                                for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                                {
                                    var stolen = Pick(g, c.Opponent.HandZone);
                                    if (stolen == null) break;
                                    var cardDef = stolen.Card;
                                    c.Opponent.HandZone.Remove(stolen);
                                    c.Opponent.SetasideZone.Add(stolen);
                                    Give(c, s, cardDef);
                                }
                                break;
                            case "TSC_934t3":
                                var enemies = EnemyMinions(c).ToArray();
                                if (enemies.Length == 0 || c.BoardZone.IsFull) break;
                                int maxAtk = enemies.Max(m => m.AttackDamage);
                                var best = Pick(g, enemies.Where(m => m.AttackDamage == maxAtk));
                                if (best != null) new ControlTask(EntityType.TARGET).Process(g, c, s, best, k);
                                break;
                        }
                    })));
            });
            R(r, 77381, "TSC_934t");
            R(r, 77503, "TSC_934t2");
            R(r, 77504, "TSC_934t3");

            // [TSC_936] Swiftscale Trickster (6) 4/4 — Battlecry: Your next spell this turn costs (0).
            R(r, 72533, "TSC_936", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                CostRules.AddNextCardRule(c, cardType: CardType.SPELL, setCost: 0, expiryTurn: g.Turn);
                Buff(g, s, c, "TSC_936e");
            })));
            R(r, 72535, "TSC_936e", card => Triggered(card, TriggerType.TURN_END, TriggerSource.ALL,
                new CustomTask((g, c, s, t, k) => ((Enchantment)s).Remove())));

            // [TSC_963] Filletfighter (1) 3/1 — Battlecry: Deal 1 damage.
            R(r, 74890, "TSC_963", card =>
            {
                Target(card, optional: true);
                Power(card, Dmg(1, EntityType.TARGET));
            });
        }

        private static void Shaman(Action<int, string, Action<Card>> r)
        {
            // [TSC_630] Wrathspine Enchanter (7) 5/4 — Battlecry: Cast a copy of a Fire, Frost, and Nature spell in your hand (targets chosen randomly).
            R(r, 72415, "TSC_630", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var school in new[] { SpellSchool.FIRE, SpellSchool.FROST, SpellSchool.NATURE })
                {
                    var sp = Pick(g, c.HandZone.Where(p => IsSchoolSpell(p, school)));
                    if (sp == null) continue;
                    var copy = Entity.FromCard(c, sp.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    var target = Pick(g, copy.ValidPlayTargets);
                    new PlayTask(PlayType.SPELL, EntityType.TARGET).Process(g, c, s, target, new TaskStack { Playables = new[] { copy } });
                }
            })));

            // [TSC_631] Schooling (1) — Add three 1/1 Piranha Swarmers to your hand.
            R(r, 72416, "TSC_631", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++) GiveRandomPiranhaSwarmer(c, s);
            })));

            // [TSC_633] Piranha Poacher (3) 2/5 — At the end of your turn, add a 1/1 Piranha Swarmer to your hand.
            R(r, 72418, "TSC_633", card => Triggered(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) => GiveRandomPiranhaSwarmer(c, s))));

            // [TSC_635] Radiance of Azshara (3) 3/4 — Fire Spell Damage +2. Your Nature spells cost (1) less. After you cast a Frost spell, gain 3 Armor.
            R(r, 72423, "TSC_635", card =>
            {
                SpellDamageRules.DeclareMinionSchoolSpellPower(card, (int)SpellSchool.FIRE, 2);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => IsSchoolSpell(p, SpellSchool.NATURE))
                },
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => IsSchoolSpell(p, SpellSchool.FROST)),
                    SingleTask = new ArmorTask(3)
                }
                };
            });
            R(r, 72585, "TSC_635e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TSC_637] Scalding Geyser (1) — Deal 2 damage. Dredge.
            R(r, 72508, "TSC_637", card =>
            {
                Target(card);
                Power(card, new DecisionSpellTask("client/TSC_637/v1",
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is ICharacter ch) Generic.DamageCharFunc((IPlayable)s, ch, 2, true);
                    }),
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop()));
            });

            // [TSC_648] Coral Keeper (5) 3/4 — Battlecry: Summon a 3/3 Elemental for each spell school you've cast this game.
            R(r, 72973, "TSC_648", card =>
            {
                card.ConsumesHistory = true;
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    int schools = g.HistoryFacts.Query.Casts()
                        .Where(f => f.ControllerId == c.Id && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool > 0)
                        .Select(f => f.SpellSchool)
                        .Distinct()
                        .Count();
                    for (int i = 0; i < schools && !c.BoardZone.IsFull; i++)
                        SummonCard(g, c, s, "TSC_648t");
                }));
            });
            R(r, 73579, "TSC_648t");

            // [TSC_772] Azsharan Scroll (1) — Discover a Fire, Frost or Nature spell. Put a 'Sunken Scroll' on the bottom of your deck.
            R(r, 77209, "TSC_772", card => Power(card, new DecisionSpellTask("client/TSC_772/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var offers = new List<Card>();
                    foreach (var school in new[] { SpellSchool.FIRE, SpellSchool.FROST, SpellSchool.NATURE })
                    {
                        var pick = Pick(g, RandomPool(g, c, s, x => IsSchoolSpellCard(x, school)));
                        if (pick != null) offers.Add(pick);
                    }
                    return offers.ToArray();
                }),
                new CustomTask((g, c, s, t, k) =>
                {
                    var offer = k.Playables?.LastOrDefault();
                    if (offer != null && !c.HandZone.IsFull) Give(c, s, offer.Card);
                    PutOnBottom(c, s, Cards.FromId("TSC_772t"));
                }))));
            R(r, 77211, "TSC_772t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var school in new[] { SpellSchool.FIRE, SpellSchool.FROST, SpellSchool.NATURE })
                {
                    var pool = RandomPool(g, c, s, x => CardClassRules.IsClassCard(x, c.HeroClass) && IsSchoolSpellCard(x, school));
                    if (pool.Count == 0) pool = RandomPool(g, c, s, x => CardClassRules.IsClassCard(x, c.HeroClass) && IsSchoolSpellCard(x, school));
                    Give(c, s, Pick(g, pool));
                }
            })));

            // [TSC_922] Anchored Totem (2) 0/3 — After you summon a 1-Cost minion, give it +2/+1.
            R(r, 72314, "TSC_922", card => Triggered(card, TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF,
                new CustomTask((g, c, s, t, k) => { if (t is Minion m && m.Cost == 1) Buff(g, s, m, "TSC_922e"); })));
            R(r, 72599, "TSC_922e", card => Enchant(card, Effects.Attack_N(2), Effects.Health_N(1)));

            // [TSC_923] Bioluminescence (4) — Give your minions Spell Damage +1.
            R(r, 72316, "TSC_923", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in FriendlyMinions(c).ToArray()) Buff(g, s, m, "TSC_923e");
            })));
            R(r, 73825, "TSC_923e", card => Enchant(card, SpellDmg(1)));
        }

        private static void Warlock(Action<int, string, Action<Card>> r)
        {
            // [TSC_039] Azsharan Scavenger (2) 2/3 — Battlecry: Put a 'Sunken Scavenger' on the bottom of your deck.
            R(r, 72254, "TSC_039", card => Power(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_039t")))));
            R(r, 78672, "TSC_039t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in FriendlyMinions(c).Where(x => x.Id != s.Id && IsRace(x, Race.MURLOC))
                    .Concat(c.HandZone.Where(x => IsRace(x, Race.MURLOC)))
                    .Concat(c.DeckZone.Where(x => IsRace(x, Race.MURLOC))).ToArray())
                    Buff(g, s, m, "TSC_039te");
            })));
            R(r, 78674, "TSC_039te", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_614] Voidgill (2) 1/2 — Deathrattle: Give all Murlocs in your hand +1/+1.
            R(r, 71924, "TSC_614", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in c.HandZone.Where(x => IsRace(x, Race.MURLOC)).ToArray())
                    Buff(g, s, m, "TSC_614e");
            })));
            R(r, 71969, "TSC_614e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_753] Bloodscent Vilefin (3) 3/4 — Battlecry: Dredge. If it's a Murloc, change its Cost to Health instead of Mana.
            R(r, 76926, "TSC_753", card => Power(card, DredgeBattlecry("client/TSC_753/v1", (g, c, s, chosen) =>
            {
                if (IsRace(chosen, Race.MURLOC)) Buff(g, s, chosen, "TSC_753e");
            })));
            R(r, 80051, "TSC_753e", card => Enchant(card, Keyword(GameTag.CARD_COSTS_HEALTH)));

            // [TSC_924] Abyssal Wave (6) — Deal 4 damage to all minions. Give your opponent an Abyssal Curse.
            R(r, 72318, "TSC_924", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                DamageAll(s, AllMinions(c), 4, true);
                GiveAbyssalCurse(g, c, c.Opponent, s);
            })));

            // [TSC_925] Rock Bottom (1) — Summon a 1/1 Murloc, then Dredge. If it's also a Murloc, summon one more.
            R(r, 72320, "TSC_925", card => Power(card, new DecisionSpellTask("client/TSC_925/v1",
                new SummonTask("TSC_925t", SummonSide.SPELL),
                DredgeRules.Choose(),
                DredgeRules.PutOnTop(),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = ChosenDredgeEntity(g, k);
                    if (chosen != null && IsRace(chosen, Race.MURLOC))
                        SummonCard(g, c, s, "TSC_925t");
                }))));
            R(r, 73733, "TSC_925t");

            // [TSC_955] Sira'kess Cultist (3) 2/3 — Battlecry: Give your opponent an Abyssal Curse.
            R(r, 73436, "TSC_955", card => Power(card, new CustomTask((g, c, s, t, k) => GiveAbyssalCurse(g, c, c.Opponent, s))));
            R(r, 74927, "TSC_955t", card => Triggered(card, TriggerType.TURN_START, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is IPlayable curse) || curse.Zone != c.HandZone) return;
                    int dmg = Math.Max(1, curse[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    int dealt = Generic.DamageCharFunc(curse, c.Hero, dmg, true);
                    if (dealt > 0 && c.Opponent.BoardZone.AnyInteractable(m => m.Card.Id == "TSC_959" && !m.IsSilenced && !m.IsDead))
                        c.Opponent.Hero.TakeHeal(curse, dealt);
                    int left = curse[GameTag.TAG_SCRIPT_DATA_NUM_2] - 1;
                    curse[GameTag.TAG_SCRIPT_DATA_NUM_2] = left;
                    if (left <= 0) Generic.DiscardBlock(c, curse);
                }),
                activation: TriggerActivation.HAND));

            // [TSC_956] Dragged Below (3) — Deal 4 damage to a minion. Give your opponent an Abyssal Curse.
            R(r, 73442, "TSC_956", card =>
            {
                Target(card, minion: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m) Generic.DamageCharFunc((IPlayable)s, m, 4, true);
                    GiveAbyssalCurse(g, c, c.Opponent, s);
                }));
            });

            // [TSC_957] Chum Bucket (2) — Give all Murlocs in your hand +1/+1. Repeat for each Murloc you control.
            R(r, 73443, "TSC_957", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                int times = 1 + FriendlyMinions(c).Count(m => IsRace(m, Race.MURLOC));
                for (int i = 0; i < times; i++)
                    foreach (var m in c.HandZone.Where(x => IsRace(x, Race.MURLOC)).ToArray())
                        Buff(g, s, m, "TSC_957e");
            })));
            R(r, 73444, "TSC_957e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_959] Za'qul (5) 6/5 — Your Abyssal Curses heal you for the damage they deal. Battlecry: Give your opponent an Abyssal Curse.
            R(r, 73446, "TSC_959", card => Power(card, new CustomTask((g, c, s, t, k) => GiveAbyssalCurse(g, c, c.Opponent, s))));
            R(r, 89022, "TSC_959e");
            R(r, 89023, "TSC_959e2");
        }

        private static void Warrior(Action<int, string, Action<Card>> r)
        {
            // [TSC_913] Azsharan Trident (3) 3/2 weapon — Deathrattle: Put a 'Sunken Trident' on the bottom of your deck.
            R(r, 72113, "TSC_913", card => Death(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_913t")))));
            R(r, 72114, "TSC_913t", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) => DamageAll(s, EnemyMinions(c), 2, false))));

            // [TSC_917] Blackscale Brute (7) 5/6 Taunt — Battlecry: If you have a weapon equipped, summon a 5/6 Naga with Rush.
            R(r, 72120, "TSC_917", card =>
            {
                card.PoweredUpWhen(HasWeaponEquipped);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (c.Hero.Weapon != null) SummonCard(g, c, s, "TSC_917t");
                }));
            });
            R(r, 87697, "TSC_917t");

            // [TSC_939] Forged in Flame (2) — Destroy your weapon, then draw cards equal to its Attack.
            R(r, 72587, "TSC_939", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var w = c.Hero.Weapon;
                if (w == null) return;
                int atk = Math.Max(0, w.AttackDamage);
                w.Destroy();
                for (int i = 0; i < atk; i++) Generic.Draw(c);
            })));

            // [TSC_940] From the Depths (3) — Reduce the Cost of the bottom five cards in your deck by (3), then Dredge.
            R(r, 72588, "TSC_940", card => Power(card, new DecisionSpellTask("client/TSC_940/v1",
                new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var p in c.DeckZone.Take(5).ToArray())
                        Buff(g, s, p, "TSC_940e2");
                }),
                DredgeRules.Choose(),
                DredgeRules.PutOnTop())));
            R(r, 74747, "TSC_940e2", card => Enchant(card, Effects.ReduceCost(3)));

            // [TSC_941] Guard the City (2) — Gain 3 Armor. Summon a 2/3 Naga with Taunt.
            R(r, 72590, "TSC_941", card => Power(card, ComplexTask.Create(new ArmorTask(3), new SummonTask("TSC_941t", SummonSide.SPELL))));
            R(r, 74675, "TSC_941t");

            // [TSC_942] Obsidiansmith (2) 2/2 — Battlecry: Dredge. If it's a minion or a weapon, give it +1/+1.
            R(r, 72592, "TSC_942", card => Power(card, DredgeBattlecry("client/TSC_942/v1", (g, c, s, chosen) =>
            {
                if (chosen is Minion || chosen is Weapon) Buff(g, s, chosen, "TSC_942e");
            })));
            R(r, 72593, "TSC_942e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_943] Lady Ashvane (5) 4/5 — Battlecry: Give all weapons in your hand, deck, and battlefield +1/+1.
            R(r, 72594, "TSC_943", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var w in c.HandZone.Where(p => p is Weapon).Concat(c.DeckZone.Where(p => p is Weapon)).ToArray())
                    Buff(g, s, w, "TSC_943e");
                if (c.Hero.Weapon != null) Buff(g, s, c.Hero.Weapon, "TSC_943e");
            })));
            R(r, 72595, "TSC_943e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TSC_944] The Fires of Zin-Azshari (2) — Replace your deck with minions that cost (5) or more. They cost (5).
            R(r, 72632, "TSC_944", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                int count = c.DeckZone.Count;
                while (c.DeckZone.Count > 0) c.DeckZone.Remove(0);
                var pool = RandomPool(g, c, s, x => x.Type == CardType.MINION && x.Cost >= 5);
                for (int i = 0; i < count; i++)
                {
                    var pick = Pick(g, pool);
                    if (pick == null) break;
                    var e = Entity.FromCard(c, pick, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Buff(g, s, e, "TSC_944e");
                    c.DeckZone.Add(e);
                }
            })));
            R(r, 74893, "TSC_944e", card => Enchant(card, Effects.SetCost(5)));

            // [TSC_659] Trenchstalker (9) 8/9 — Battlecry: Attack three different random enemies.
            R(r, 74672, "TSC_659", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion me) || !Alive(me)) return;
                var targets = PickMany(g, Enemies(c), 3);
                foreach (var victim in targets)
                {
                    if (!Alive(me)) return;
                    if (!victim.IsDead && !IsUntouchableChar(victim)) Generic.ForcedAttack(c, me, victim, skipDeathPhase: false);
                }
            })));
        }
    }
}
