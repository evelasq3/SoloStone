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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Paradise.ParadiseModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Paradise
{
    internal static class ParadiseNeutralB
    {
        private static readonly string[] GriftahRealAmulets =
        {
            "VAC_959t01t", "VAC_959t05t", "VAC_959t06t", "VAC_959t07t",
            "VAC_959t08t", "VAC_959t09t", "VAC_959t10t"
        };

        private static readonly Dictionary<string, string[]> TravelTours = new Dictionary<string, string[]>
        {
            ["WORK_027t1"] = new[]
            {
                "EX1_259", "CS2_026", "CS2_032", "EX1_312", "CS2_093", "NEW1_007", "NEW1_004",
                "EX1_309", "EX1_303", "EX1_407", "EX1_334", "EX1_626", "EX1_197", "EX1_619",
                "CS2_028", "CS2_012", "CS1_112", "EX1_246", "CS2_022", "EX1_066", "EX1_622"
            },
            ["WORK_027t2"] = new[]
            {
                "EX1_323", "EX1_383", "CS1_113", "EX1_016", "EX1_573", "EX1_559", "EX1_354",
                "EX1_572", "NEW1_008", "EX1_298", "EX1_295", "EX1_144", "EX1_105", "EX1_250",
                "EX1_164", "CS2_077", "EX1_110", "EX1_411", "EX1_198"
            },
            ["WORK_027t3"] = new[]
            {
                "CS2_029", "CS2_024", "EX1_384", "CS2_011", "EX1_124", "EX1_238", "EX1_241",
                "CS2_039", "EX1_308", "EX1_408", "EX1_414", "EX1_116", "NEW1_010", "DS1_233",
                "CS2_045", "CS2_046", "EX1_567", "EX1_543", "EX1_279"
            },
        };

        internal static void Apply(RegisterCard register)
        {
            // [VAC_531] Bayfin Bodybuilder (5) — After a minion is summoned for your opponent during your turn, Silence and destroy it (cap 15/turn).
            register(106387, "VAC_531", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || g.CurrentPlayer != c) return;
                        var summoned = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                        if (summoned == null || summoned.Zone != c.Opponent.BoardZone || summoned.IsDead || summoned.ToBeDestroyed || summoned.Untouchable) return;
                        if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] != g.Turn)
                        {
                            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = g.Turn;
                            me[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
                        }
                        if (me[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 15) return;
                        me[GameTag.TAG_SCRIPT_DATA_NUM_2]++;
                        summoned.Silence();
                        summoned.Destroy();
                    })
                }
            });

            // [VAC_532] Coconut Cannoneer (2) — After an adjacent minion attacks, deal 1 damage to a random enemy.
            register(106388, "VAC_532", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || me.Zone != c.BoardZone) return;
                        var attacker = g.CurrentEventData?.EventSource as Minion;
                        if (attacker != null && me.GetAdjacentMinions().Contains(attacker))
                            RandomEnemyHits(g, c, s, 1, 1, false);
                    })
                }
            });

            // [VAC_702] Marin the Manager (7) — Battlecry: Choose a fantastic treasure. Shuffle the other 3 into your deck.
            register(106682, "VAC_702", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/VAC_702/v1",
                    new DiscoverThenContinueTask("VAC_702t2", "VAC_702t", "VAC_702t3", "VAC_702t4"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault()?.Card;
                        if (chosen == null) return;
                        AddToHand(c, s, chosen);
                        foreach (string id in new[] { "VAC_702t2", "VAC_702t", "VAC_702t3", "VAC_702t4" })
                        {
                            if (id == chosen.Id) continue;
                            var e = Entity.FromCard(c, Cards.FromId(id), new EntityData
                            {
                                [GameTag.CREATOR] = s.Id,
                                [GameTag.DISPLAYED_CREATOR] = s.Id
                            });
                            Generic.ShuffleIntoDeck(c, s, e);
                        }
                    }))
            });
            // Marin's 4 treasures:
            register(114400, "VAC_702t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/VAC_702t/v1",
                        new DiscoverThenContinueTask((g, c, s, k) =>
                            DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY),
                            DiscoverRealRules.PrepareDiscover),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault()?.Card;
                            if (chosen == null) return;
                            Summon(g, c, chosen, s);
                            Summon(g, c, chosen, s);
                        }))
                };
            });
            register(114402, "VAC_702t2", card => SetPower(card, (g, c, s, t, k) =>
            {
                var drawn = Generic.Draw(c);
                if (drawn == null) return;
                while (!c.HandZone.IsFull)
                {
                    if (Generic.Copy(c, s, drawn, Zone.HAND) == null) break;
                }
            }));
            register(114403, "VAC_702t3", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var drawn = Generic.Draw(c);
                    if (drawn is Playable p && drawn.Zone == c.HandZone)
                        CostRules.AddModifier(p, EffectOperator.SET, 1);
                }
            }));
            register(114404, "VAC_702t4", card => SetPower(card, (g, c, s, t, k) =>
            {
                var pool = CollectiblePool(g, c, s, PoolDestination.Hand)
                    .Where(x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY).ToList();
                if (pool.Count == 0) return;
                foreach (var held in c.HandZone.ToArray())
                {
                    var leg = Pick(g, pool);
                    if (leg == null) continue;
                    using (c.HandZone.BeginCardStateMutation())
                    {
                        var replaced = Generic.ChangeEntityBlock(c, held, leg, true);
                        if (replaced is Playable p) CostRules.AddModifier(p, EffectOperator.SUB, 1);
                    }
                }
            }));

            // [VAC_924] Weapons Attendant (6) — Battlecry: If you control another Pirate, equip a random weapon from your deck.
            register(106580, "VAC_924", card =>
            {
                card.PoweredUpWhen(ControlsPirate);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!c.BoardZone.AnyInteractable(m => m != s && !m.IsDead && m.IsRace(Race.PIRATE))) return;
                    var weapon = Pick(g, c.DeckZone.OfType<Weapon>());
                    if (weapon == null) return;
                    c.DeckZone.Remove(weapon);
                    weapon.Power?.Aura?.Activate(weapon);
                    weapon.Power?.Trigger?.Activate(weapon);
                    c.Hero.AddWeapon(weapon);
                });
            });

            // [VAC_934] Beached Whale (7) — Taunt. Battlecry: Deal 10 damage to this minion.
            register(106714, "VAC_934", card => card.Power = new Power
            {
                PowerTask = new DamageTask(10, EntityType.SOURCE)
            });

            // [VAC_935] Carry-On Grub (4) — Battlecry: Get a 1-Cost Suitcase. Pack the top 2 cards of your deck into it.
            register(106715, "VAC_935", card => SetPower(card, (g, c, s, t, k) =>
            {
                var packed = new List<IPlayable>();
                for (int i = 0; i < 2 && c.DeckZone.Count > 0; i++)
                {
                    var top = c.DeckZone.TopCard;
                    c.DeckZone.Remove(top);
                    packed.Add(top);
                }
                if (packed.Count == 0) return;
                var suitcase = AddToHand(c, s, Cards.FromId(packed.Count >= 2 ? "VAC_935t" : "VAC_935t2"));
                for (int i = 0; i < packed.Count; i++)
                {
                    if (suitcase != null)
                    {
                        PayloadRules.Retain(suitcase, SuitcasePayloadKey, packed[i], PayloadPolicy.Copy);
                        packed[i][PayloadRules.Value] = i;
                    }
                    c.SetasideZone.Add(packed[i]);
                }
            }));
            register(106717, "VAC_935e", card => card.Power = new Power());
            ISimpleTask unpackSuitcase = new CustomTask((g, c, s, t, k) =>
            {
                foreach (var p in PayloadRules.Entries(s, SuitcasePayloadKey).OrderBy(x => x[PayloadRules.Value]).ToArray())
                {
                    if (!c.HandZone.IsFull)
                        Generic.Copy(c, s, p, Zone.HAND, preserveCapturedState: true);
                }
            });
            register(106716, "VAC_935t", card => card.Power = new Power { PowerTask = unpackSuitcase });
            register(114077, "VAC_935t2", card => card.Power = new Power { PowerTask = unpackSuitcase });

            // [VAC_936] Octo-masseuse (4) — Deals octuple damage to minions.
            register(106718, "VAC_936", card =>
            {
                CombatRules.DeclareMinionDamageMultiplier(card, 8);
                card.Power = new Power();
            });

            // [VAC_937] Sailboat Captain (3) — Battlecry: Give a friendly Pirate Windfury.
            register(107114, "VAC_937", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0,
                    [PlayReq.REQ_TARGET_WITH_RACE] = (int)Race.PIRATE
                });
                card.Power = new Power { PowerTask = ComplexTask.WindFury(EntityType.TARGET) };
            });

            // [VAC_938] Hozen Roughhouser (3) — Whenever another friendly Pirate attacks, give it +1/+1.
            register(107181, "VAC_938", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.PIRATE)),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventSource is Minion attacker)
                            Buff(g, s, attacker, "VAC_938e");
                    })
                }
            });
            register(107182, "VAC_938e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [VAC_946] Terrible Chef (3) — Battlecry: Summon a 0/2 Nerubian Egg. Deathrattle: Destroy it.
            register(107822, "VAC_946", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (s is not Minion me) return;
                    var egg = Summon(g, c, Cards.FromId("FP1_007"), s, me.Zone == c.BoardZone ? me.ZonePosition + 1 : -1);
                    if (egg != null) me[GameTag.TAG_SCRIPT_DATA_NUM_1] = egg.Id;
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int eggId = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (eggId > 0 && g.IdEntityDic.TryGetValue(eggId, out var p) && p is Minion egg
                        && egg.Zone?.Type == Zone.PLAY && egg.Card.IsSameCardAs(Cards.FromId("FP1_007")) && !egg.ToBeDestroyed)
                        egg.Destroy();
                })
            });

            // [VAC_947] Wave Pool Thrasher (4) — Battlecry: Give all other minions -1/-1. Deathrattle: Give all other minions +1/+1.
            register(107824, "VAC_947", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m => m != s && !m.IsDead).ToArray())
                        Buff(g, s, m, "VAC_947e1");
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m => m != s && !m.IsDead).ToArray())
                        Buff(g, s, m, "VAC_947e2");
                })
            });
            register(107825, "VAC_947e1", card => Enchant(card, Effects.AttackHealth_N(-1)));
            register(107826, "VAC_947e2", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [VAC_955] Gorgonzormu (3) — Battlecry: Get a 2-Cost Cheese that summons three 1-Cost minions. It upgrades each turn.
            register(108346, "VAC_955", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    var cheese = AddToHand(c, s, Cards.FromId("VAC_955t"));
                    if (cheese != null && cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0)
                        cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                })
            });
            register(109395, "VAC_955t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        int cost = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                        for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                            Summon(g, c, RandomMinionOfCost(g, c, s, cost), s);
                    }),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            int cur = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                            if (cur < 10) s[GameTag.TAG_SCRIPT_DATA_NUM_1] = cur + 1;
                        })
                    }
                };
            });

            // [VAC_956] XB-931 Housekeeper (2) — After you use a location, gain 3 Armor. (Hooked via LocationRules.OnLocationUsed)
            register(108449, "VAC_956", card => card.Power = new Power());

            // [VAC_958] Adaptive Amalgam (1) — All types. Deathrattle: Shuffle this into your deck. It keeps any enchantments.
            register(108950, "VAC_958", card => card.Power = new Power
            {
                DeathrattleTask = SpecificTask.ImmortalPrelate
            });

            // [VAC_959] Griftah, Trusted Vendor (4) — Battlecry: Discover an amazing Amulet to give to both players. (Enemy gets phony!)
            register(108967, "VAC_959", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/VAC_959/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        Sample(g, GriftahRealAmulets.Select(Cards.FromId), 3).ToArray(),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var real = k.Playables?.LastOrDefault()?.Card;
                        if (real == null) return;
                        AddToHand(c, s, real);
                        int phonyDbf = real[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (phonyDbf > 0)
                        {
                            var phony = Cards.FromAssetId(phonyDbf);
                            if (phony != null) AddToHand(c.Opponent, s, phony);
                        }
                    }))
            });

            // Griftah's 7 Real + 7 Phony Amulets:
            var passionsReqs = new Dictionary<PlayReq, int>
            {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0,
                [PlayReq.REQ_MINION_TARGET] = 0,
                [PlayReq.REQ_ENEMY_TARGET] = 0,
                [PlayReq.REQ_NUM_MINION_SLOTS] = 1
            };
            ISimpleTask passionsTask = ComplexTask.Create(
                new ControlTask(EntityType.TARGET),
                new AddEnchantmentTask("VAC_959t01e", EntityType.TARGET));
            register(108978, "VAC_959t01t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>(passionsReqs));
                card.Power = new Power { PowerTask = passionsTask };
            });
            register(108974, "VAC_959t01", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>(passionsReqs));
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(passionsTask, new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m && m.AttackDamage != 1)
                            Buff(g, s, m, "VAC_959t01e2", 1 - m.AttackDamage);
                    }))
                };
            });
            register(108977, "VAC_959t01e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Charge, new Effect(GameTag.CONTROLLER_CHANGED_THIS_TURN, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment e) return;
                        var target = e.Target as Minion;
                        e.Remove();
                        if (target != null && target.Zone == target.Controller.BoardZone && !target.IsDead && !target.ToBeDestroyed)
                            new ControlTask(EntityType.TARGET, true).Process(g, target.Controller, e, target, k);
                    })
                }
            });
            register(108979, "VAC_959t01e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
            });

            // Amulet of Tracking: Real = 3 random Legendaries; Phony = 3 random Legendaries transformed into Commons.
            register(109035, "VAC_959t05t", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++)
                    AddToHand(c, s, RandomCard(g, c, s, PoolDestination.Hand, x => x.Rarity == Rarity.LEGENDARY));
            }));
            register(109034, "VAC_959t05", card => SetPower(card, (g, c, s, t, k) =>
            {
                var got = new List<IPlayable>();
                for (int i = 0; i < 3; i++)
                {
                    var p = AddToHand(c, s, RandomCard(g, c, s, PoolDestination.Hand, x => x.Rarity == Rarity.LEGENDARY));
                    if (p != null) got.Add(p);
                }
                foreach (var p in got)
                {
                    if (p.Zone != c.HandZone) continue;
                    var common = RandomCard(g, c, s, PoolDestination.Hand, x => x.Rarity == Rarity.COMMON);
                    if (common != null)
                        using (c.HandZone.BeginCardStateMutation())
                            Generic.ChangeEntityBlock(c, p, common, true);
                }
            }));

            // Amulet of Critters: Real = Summon random 4-Cost minion with Taunt; Phony = also Can't Attack.
            register(109037, "VAC_959t06t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, (g, c, s, t, k) =>
                {
                    var m = Summon(g, c, RandomMinionOfCost(g, c, s, 4), s);
                    if (m != null) m.HasTaunt = true;
                });
            });
            register(109036, "VAC_959t06", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, (g, c, s, t, k) =>
                {
                    var m = Summon(g, c, RandomMinionOfCost(g, c, s, 4), s);
                    if (m == null) return;
                    m.HasTaunt = true;
                    Buff(g, s, m, "VAC_959t06e");
                });
            });
            register(115992, "VAC_959t06e", card => Enchant(card, new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 1)));

            // Amulet of Warding: Real = Deal $6 damage (any target); Phony = Deal $6 damage to a minion.
            register(109039, "VAC_959t07t", card =>
            {
                TargetAny(card);
                card.Power = new Power { PowerTask = new DamageTask(6, EntityType.TARGET, true) };
            });
            register(109038, "VAC_959t07", card =>
            {
                TargetMinion(card);
                card.Power = new Power { PowerTask = new DamageTask(6, EntityType.TARGET, true) };
            });

            // Amulet of Energy: Real = Restore #12 to hero; Phony = Restore #12 to hero, then take $6 damage.
            register(109041, "VAC_959t08t", card => card.Power = new Power { PowerTask = new HealTask(12, EntityType.HERO) });
            register(109040, "VAC_959t08", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new HealTask(12, EntityType.HERO),
                    new DamageTask(6, EntityType.HERO, true))
            });

            // Amulet of Mobility: Real = Draw 3 cards; Phony = Draw 3 cards, discard 2 of them.
            register(109043, "VAC_959t09t", card => card.Power = new Power { PowerTask = new DrawTask(3) });
            register(109042, "VAC_959t09", card => SetPower(card, (g, c, s, t, k) =>
            {
                var drawn = new List<IPlayable>();
                for (int i = 0; i < 3; i++)
                {
                    var p = Generic.Draw(c);
                    if (p != null && p.Zone == c.HandZone) drawn.Add(p);
                }
                foreach (var p in Sample(g, drawn, 2))
                    if (p.Zone == c.HandZone) Generic.DiscardBlock(c, p);
            }));

            // Amulet of Strides: Real = Reduce Cost of all cards in hand by (1); Phony = except spells.
            register(109045, "VAC_959t10t", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var p in c.HandZone.ToArray()) GiveCostLess(g, s, p, 1);
            }));
            register(109044, "VAC_959t10", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var p in c.HandZone.Where(x => x is not Spell).ToArray()) GiveCostLess(g, s, p, 1);
            }));

            // [WORK_027] Dreamplanner Zephrys (3) — Battlecry: Choose a Travel Tour to get two potentially perfect cards from it.
            register(110796, "WORK_027", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/WORK_027/v1",
                    new DiscoverThenContinueTask("WORK_027t1", "WORK_027t2", "WORK_027t3"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var tour = k.Playables?.LastOrDefault()?.Card.Id;
                        if (tour == null || !TravelTours.TryGetValue(tour, out var ids)) return;
                        var pool = ids.Select(id => Cards.All.FirstOrDefault(x => x.Id == id)).Where(x => x != null && x.Implemented).ToList();
                        for (int i = 0; i < 2 && pool.Count > 0; i++)
                            AddToHand(c, s, Pick(g, pool));
                    }))
            });
            register(110820, "WORK_027t1");
            register(110821, "WORK_027t2");
            register(110822, "WORK_027t3");

            // [WORK_040] Clumsy Steward (3) — After ANY card is drawn, make it Temporary.
            register(110853, "WORK_040", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ALL,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (drawn != null && drawn.Zone == drawn.Controller.HandZone)
                            TemporaryRules.Make(drawn);
                    })
                }
            });

            // [WORK_041] Busy Peon (2) — Deathrattle: Your next location costs (2) less.
            register(110855, "WORK_041", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                    CostRules.AddNextCardRule(c, reduction: 2, cardType: CardType.LOCATION))
            });
            register(110856, "WORK_041e", card => card.Power = new Power());

            // [WORK_042] Carnivorous Cubicle (5) — Battlecry: Destroy a friendly minion. Summon a copy of it at the end of your turns.
            register(110858, "WORK_042", card =>
            {
                BattlecryFriendlyMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is not Minion m || s is not Minion me || m == me) return;
                        PayloadRules.StoreCard(me, CubiclePayloadKey, m.Card, PayloadPolicy.Copy | PayloadPolicy.Silence);
                        m.Destroy();
                        Buff(g, s, me, "WORK_042e", m.Id);
                    }),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            foreach (var stored in PayloadRules.Entries(s, CubiclePayloadKey))
                            {
                                if (c.BoardZone.IsFull) break;
                                Summon(g, c, stored.Card, s);
                            }
                        })
                    }
                };
            });
            register(113333, "WORK_042e", card => card.Power = new Power());

            // [WORK_043] Travelmaster Dungar (10) — Battlecry: Summon three minions from your deck that are from different expansions.
            register(110859, "WORK_043", card => SetPower(card, (g, c, s, t, k) =>
            {
                var sets = new HashSet<CardSet>();
                for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                {
                    var m = SummonFromDeck(g, c, s, p => !sets.Contains(p.Card.Set));
                    if (m == null) break;
                    sets.Add(m.Card.Set);
                }
            }));
        }

        private static bool ControlsPirate(IPlayable p) =>
            p?.Controller != null && p.Controller.BoardZone.AnyInteractable(m => m.Id != p.Id && !m.IsDead && m.IsRace(Race.PIRATE));
    }
}
