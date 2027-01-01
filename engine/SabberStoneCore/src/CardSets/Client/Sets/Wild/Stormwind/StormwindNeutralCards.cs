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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind.StormwindModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind
{
    internal static class StormwindNeutralCards
    {
        internal static Power SwordAfterBoarDeaths(int needed) => new Power
        {
            DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
            {
                int deadBoars = FriendlyDeadMinions(g, c, f => f.Definition.ReadDefinition().Id == "SW_075").Count;
                if (deadBoars >= needed) new WeaponTask("SW_075t").Process(g, c, s, null);
            })
        };

        private static readonly string[] Adventurers =
        {
            "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4",
            "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8"
        };

        private static readonly string[] DungarPaths = { "SW_079t", "SW_079t2", "SW_079t3" };
        private static readonly int[] DungarTurns = { 1, 3, 5 };
        private static readonly string[] DungarConds = { "SW_079e4", "SW_079e5", "SW_079e6" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Mr. Smite (DED_006) — Your Pirates have Charge.
            Reg(register, 65599, "DED_006", card =>
            {
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, new Effect(GameTag.CHARGE, EffectOperator.SET, 1))
                    {
                        Condition = new SelfCondition(IsPirate)
                    }
                };
            });
            Reg(register, 70290, "DED_006e2");

            // Maddest Bomber (DED_521) — Battlecry: Deal 12 damage randomly split among all other characters.
            Reg(register, 65699, "DED_521", card =>
                card.Power = new Power { PowerTask = new EnqueueTask(12, ComplexTask.DamageRandomTargets(1, EntityType.ALL_NOSOURCE, 1)) });

            // Golakka Glutton (DED_523) — Battlecry: Destroy a Beast and gain +1/+1.
            Reg(register, 65702, "DED_523", card =>
            {
                card.SetPlayRequirements(ReqsWithRace(Race.BEAST, PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion beast)) return;
                        beast.Destroy();
                        Give(g, s, (IPlayable)s, "DED_523e");
                    })
                };
            });
            RegEnchant(register, 65703, "DED_523e", Effects.AttackHealth_N(1));

            // Multicaster (DED_524) — Battlecry: Draw a card for each different spell school you've cast this game.
            Reg(register, 65704, "DED_524", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int schools = g.HistoryFacts.Query.Casts()
                            .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                                && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool > 0)
                            .Select(f => f.SpellSchool).Distinct().Count();
                        for (int i = 0; i < schools; i++) Generic.Draw(c);
                    })
                };
            });

            // Goliath, Sneed's Masterpiece (DED_525) — Battlecry: Fire five rockets at enemy minions that deal 2 damage each. (You pick!)
            Reg(register, 65705, "DED_525", card =>
            {
                var steps = new List<ISimpleTask>(10);
                for (int i = 0; i < 5; i++)
                {
                    steps.Add(new SelectEntityThenContinueTask(
                        new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, cardType: CardType.MINION)));
                    steps.Add(EffectContext.Task(ctx =>
                    {
                        if (ctx.LastChosenEntityId != 0)
                            ctx.RunLegacy(GoliathRocketHit, ctx.LastChosenEntityId);
                        return TaskState.COMPLETE;
                    }));
                }
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("wild/DED_525/v1", steps.ToArray()) };
            });

            // Stubborn Suspect (SW_006) — Deathrattle: Summon a random 3-Cost minion.
            Reg(register, 63712, "SW_006", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var picked = RandomPoolCard(g, c, s, PoolDestination.Summon,
                            x => x.Type == CardType.MINION && x.Cost == 3);
                        if (picked != null) Summon(g, c, picked, s);
                    })
                };
            });

            // Two-Faced Investor (SW_036) — At the end of your turn, reduce the Cost of a card in your hand by (1). (50% chance to increase.)
            Reg(register, 64357, "SW_036", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var hand = c.HandZone.ToList();
                            if (hand.Count == 0) return;
                            var pick = hand[g.Random.Next(hand.Count)];
                            Give(g, s, pick, g.Random.Next(2) == 0 ? "SW_036e" : "SW_036e2");
                        })
                    }
                };
            });
            RegEnchant(register, 76127, "SW_036e", Effects.ReduceCost(1));
            RegEnchant(register, 76128, "SW_036e2", Effects.AddCost(1));

            // Stormwind Guard (SW_054) — Taunt. Battlecry: Give adjacent minions +1/+1.
            Reg(register, 64702, "SW_054", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion me) GiveAll(g, s, me.GetAdjacentMinions(), "SW_054e");
                    })
                };
            });
            RegEnchant(register, 64735, "SW_054e", Effects.AttackHealth_N(1));

            // Spice Bread Baker (SW_056) — Battlecry: Restore Health to your hero equal to your hand size.
            Reg(register, 64704, "SW_056", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.HandZone.Count > 0) c.Hero.TakeHeal((IPlayable)s, c.HandZone.Count);
                    })
                };
            });

            // Package Runner (SW_057) — Can only attack if you have at least 8 cards in hand.
            Reg(register, 64705, "SW_057", card =>
            {
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(new SelfCondition(p => p.Controller.HandZone.Count < 8), GameTag.CANT_ATTACK)
                };
            });

            // Deeprun Engineer (SW_059) — Battlecry: Discover a Mech. It costs (1) less.
            Reg(register, 64707, "SW_059", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/SW_059/v1",
                        new DiscoverThenContinueTask(DeeprunEngineerOffers),
                        new CustomTask(DeeprunEngineerAddDiscounted))
                };
            });
            RegEnchant(register, 71168, "SW_059e", Effects.ReduceCost(1));

            // Florist (SW_060) — At the end of your turn, reduce the Cost of a Nature spell in your hand by (1).
            Reg(register, 64708, "SW_060", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                            BuffRandomInHand(g, c, s, p => IsSchool(p, SchoolNature), "SW_060t"))
                    }
                };
            });
            RegEnchant(register, 64741, "SW_060t", Effects.ReduceCost(1));

            // Goldshire Gnoll (SW_062) — Rush. Costs (1) less for each other card in your hand.
            Reg(register, 64710, "SW_062", card =>
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count(x => x.Id != p.Id)) });

            // Battleground Battlemaster (SW_063) — Adjacent minions have Windfury.
            Reg(register, 64711, "SW_063", card =>
                card.Power = new Power { Aura = new AdjacentAura("SW_063e") });
            RegEnchant(register, 64742, "SW_063e", Effects.Windfury);

            // Northshire Farmer (SW_064) — Battlecry: Choose a friendly Beast. Shuffle three 3/3 copies into your deck.
            Reg(register, 64712, "SW_064", card =>
            {
                card.SetPlayRequirements(ReqsWithRace(Race.BEAST, PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion beast)) return;
                        for (int i = 0; i < 3; i++)
                        {
                            var copy = Entity.FromCard(c, beast.Card);
                            Generic.ShuffleIntoDeck(c, s, copy);
                            Give(g, s, copy, "SW_064e");
                        }
                    })
                };
            });
            RegEnchant(register, 66378, "SW_064e", Effects.SetAttackHealth(3));

            // Pandaren Importer (SW_065) — Battlecry: Discover a spell that didn't start in your deck.
            Reg(register, 64713, "SW_065", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/SW_065/v1",
                        new DiscoverThenContinueTask(PandarenImporterOffers),
                        new CustomTask(AddFirstStackToHand))
                };
            });

            // Mo'arg Forgefiend (SW_068) — Reuse Core implementation.
            Reg(register, 64716, "SW_068", MoargForgefiend.Configure);

            // Enthusiastic Banker (SW_069) — At the end of your turn, store a card from your deck. Deathrattle: Add the stored cards to your hand.
            Reg(register, 64717, "SW_069", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.DeckZone.Count == 0 || !(s is Minion me)) return;
                            var stored = c.DeckZone[g.Random.Next(c.DeckZone.Count)];
                            c.DeckZone.Remove(stored);
                            c.SetasideZone.Add(stored);
                            Give(g, me, me, "SW_069e", stored.Id);
                        })
                    }
                };
            });
            Reg(register, 64767, "SW_069e", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var e = (t as Enchantment) ?? (s as Enchantment);
                        if (e == null || e.ScriptTag1 == 0) return;
                        if (!g.IdEntityDic.TryGetValue(e.ScriptTag1, out var stored)) return;
                        if (c.HandZone.IsFull) return;
                        if (stored.Zone == c.SetasideZone && stored.Controller == c)
                        {
                            c.SetasideZone.Remove(stored);
                            Generic.AddHandPhase(c, stored);
                        }
                        else
                        {
                            AddToHand(c, stored.Card, e.Creator?.Id ?? 0);
                        }
                    })
                };
            });

            // Mailbox Dancer (SW_070) — Battlecry: Add a Coin to your hand. Deathrattle: Give your opponent one.
            Reg(register, 64718, "SW_070", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => AddToHand(c, Cards.FromId("GAME_005"), s.Id)),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) => AddToHand(c.Opponent, Cards.FromId("GAME_005"), s.Id))
                };
            });

            // Lion's Guard (SW_071) — Battlecry: If you have 15 or less Health, gain +2/+4 and Taunt.
            Reg(register, 64719, "SW_071", card =>
            {
                card.PoweredUpWhen(HeroAtOrBelow15);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Hero.Health <= 15) Give(g, s, (IPlayable)s, "SW_071e");
                    })
                };
            });
            RegEnchant(register, 64771, "SW_071e", Effects.Attack_N(2), Effects.Health_N(4), Effects.TauntEff);

            // Cheesemonger (SW_073) — Whenever your opponent casts a spell, add a random spell with the same Cost to your hand.
            Reg(register, 64721, "SW_073", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable cast = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (cast == null) return;
                            int cost = PlayedCostOf(g, cast);
                            var spell = RandomPoolCard(g, c, s, PoolDestination.Hand,
                                x => x.Type == CardType.SPELL && x.Cost == cost);
                            if (spell != null) AddToHand(c, spell, s.Id);
                        })
                    }
                };
            });

            // Nobleman (SW_074) — Battlecry: Create a Golden copy of a random card in your hand.
            Reg(register, 64722, "SW_074", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var hand = c.HandZone.ToList();
                        if (hand.Count == 0 || c.HandZone.IsFull) return;
                        var picked = hand[g.Random.Next(hand.Count)];
                        Generic.Copy(c, s, picked, Zone.HAND, initialize: copy => copy[GameTag.PREMIUM] = 1);
                    })
                };
            });

            // Elwynn Boar (SW_075) — Deathrattle: If you had 10 Elwynn Boars die this game, equip a 15/3 Sword of a Thousand Truths.
            Reg(register, 64723, "SW_075", card =>
            {
                card.Power = SwordAfterBoarDeaths(10);
            });
            Reg(register, 64772, "SW_075t", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            int prev = c.Opponent.BaseMana;
                            c.Opponent.BaseMana = 0;
                            c.Opponent.UsedMana = 0;
                            c.Opponent.TemporaryMana = 0;
                            g.Facts.BaseManaChanged(c.Opponent, prev, s);
                        })
                    }
                };
            });

            // City Architect (SW_076) — Battlecry: Summon two 0/5 Castle Walls with Taunt.
            Reg(register, 64724, "SW_076", card =>
                card.Power = new Power { PowerTask = ComplexTask.Repeat(new SummonTask("SW_076t", SummonSide.ALTERNATE), 2) });
            Reg(register, 65549, "SW_076t");

            // Stockades Prisoner (SW_077) — Starts Dormant. After you play 3 cards, this awakens.
            Reg(register, 64725, "SW_077", card =>
                card.Dormant = new DormantDefinition(turns: null, conditionId: "SW_077e"));
            Reg(register, 71353, "SW_077e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        DormantHelperAfterCounteredPlay = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e) || !(e.Target is Minion prisoner)
                                // untouchable-ok: checks the enchantment's own dormant prisoner directly
                                || prisoner.Zone != c.BoardZone || !prisoner.IsDormant || prisoner.IsSilenced
                                || t?.Id == prisoner.Id) return;
                            int rem = e[GameTag.TAG_SCRIPT_DATA_NUM_1];
                            if (rem <= 0) rem = 3;
                            rem--;
                            e[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                            prisoner[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                            if (rem <= 0) DormantRules.Awaken(prisoner);
                        })
                    }
                };
            });

            // Lady Prestor (SW_078) — Battlecry: Transform minions in your deck into random Dragons. (Keep stats and Cost.)
            Reg(register, 64726, "SW_078", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.DeckZone.OfType<Minion>().ToList())
                        {
                            var dragon = RandomPoolCard(g, c, s, PoolDestination.Deck,
                                x => x.Type == CardType.MINION && x.IsRace(Race.DRAGON));
                            if (dragon == null) break;
                            int atk = m.AttackDamage;
                            int hp = m.BaseHealth;
                            int cost = m.Cost;
                            var now = Generic.ChangeEntityBlock(c, m, dragon, true);
                            Give(g, s, now, "SW_078e", atk, hp);
                            Give(g, s, now, "SW_078e2", cost);
                        }
                    })
                };
            });
            Reg(register, 64776, "SW_078e", card =>
                card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.SetAttackHealthScriptTag });
            Reg(register, 66540, "SW_078e2", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });

            // Flightmaster Dungar (SW_079) — Battlecry: Choose a flightpath and go Dormant. Awaken with a bonus!
            Reg(register, 64727, "SW_079", card =>
            {
                card.Dormant = new DormantDefinition(turns: 0, conditionId: null, onAwaken: new CustomTask(DungarAwaken));
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/SW_079/v1",
                        new DiscoverThenContinueTask("SW_079t", "SW_079t2", "SW_079t3"),
                        new CustomTask(DungarChoosePath))
                };
            });
            Reg(register, 64917, "SW_079t");
            Reg(register, 64918, "SW_079t2");
            Reg(register, 64919, "SW_079t3");
            Reg(register, 64920, "SW_079te", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(register, 64921, "SW_079t2e", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(register, 64922, "SW_079t3e", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(register, 70194, "SW_079e4", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(register, 70195, "SW_079e5", card => card.Power = new Power { RetainEnchantmentActor = true });
            Reg(register, 70196, "SW_079e6", card => card.Power = new Power { RetainEnchantmentActor = true });

            // Cornelius Roame (SW_080) — At the start and end of each player's turn, draw a card.
            Reg(register, 64728, "SW_080", card =>
            {
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TURN_START) { EitherTurn = true, SingleTask = new DrawTask() },
                        new Trigger(TriggerType.TURN_END) { EitherTurn = true, SingleTask = new DrawTask() })
                };
            });

            // Varian, King of Stormwind (SW_081) — Battlecry: Draw a Rush minion to gain Rush. Repeat for Taunt and Divine Shield.
            Reg(register, 64729, "SW_081", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var kw in new[] { GameTag.RUSH, GameTag.TAUNT, GameTag.DIVINE_SHIELD })
                        {
                            if (DrawMatching(g, c, p => p is Minion && p.Card[kw] > 0) != null
                                && s is Minion me && me.Zone == c.BoardZone)
                            {
                                if (kw == GameTag.RUSH) me.IsRush = true;
                                else if (kw == GameTag.TAUNT) me.HasTaunt = true;
                                else if (kw == GameTag.DIVINE_SHIELD) me.HasDivineShield = true;
                            }
                        }
                    })
                };
            });

            // Encumbered Pack Mule (SW_306) — Taunt. When you draw this, add a copy of it to your hand.
            Reg(register, 64008, "SW_306", card =>
            {
                card.Power = new Power
                {
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.HandZone.IsFull) Generic.Copy(c, s, (IPlayable)s, Zone.HAND);
                    })
                };
            });

            // Peasant (SW_319) — At the start of your turn, draw a card.
            Reg(register, 64372, "SW_319", card =>
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new DrawTask() } });

            // Entrapped Sorceress (SW_400) — Battlecry: If you control a Quest, Discover a spell.
            Reg(register, 63821, "SW_400", card =>
            {
                card.PoweredUpWhen(ControlsAnyQuest);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/SW_400/v1",
                        new DiscoverThenContinueTask(EntrappedSorceressOffers),
                        new CustomTask(AddFirstStackToHand))
                };
            });

            // SI:7 Skulker (SW_418) — Stealth. Battlecry: The next card you draw costs (1) less.
            Reg(register, 64166, "SW_418", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_418e2", EntityType.CONTROLLER) });
            RegEnchant(register, 64684, "SW_418e", Effects.ReduceCost(1));
            Reg(register, 65548, "SW_418e2", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (drawn != null && drawn.Zone == c.HandZone) Give(g, s, drawn, "SW_418e");
                            RemoveEnchantmentTask.Task.Process(g, c, s, null);
                        })
                    }
                };
            });
        }

        private static bool HeroAtOrBelow15(IPlayable p) => p.Controller.Hero.Health <= 15;
        private static bool ControlsAnyQuest(IPlayable p) => QuestRules.ControlsQuest(p.Controller);

        private static readonly ISimpleTask GoliathRocketHit = new CustomTask((g, c, s, t, stack) =>
        {
            if (t is Minion m && !m.IsDead && !m.ToBeDestroyed)
            {
                Generic.DamageCharFunc((IPlayable)s, m, 2, false);
                g.DeathProcessingAndAuraUpdate();
            }
        });

        private static Card[] DeeprunEngineerOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && x.Type == CardType.MINION && x.IsRace(Race.MECHANICAL)), 3);
        }

        private static void DeeprunEngineerAddDiscounted(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null) return;
            var added = AddToHand(c, chosen.Card, s.Id);
            if (added != null) Give(g, s, added, "SW_059e");
        }

        private static Card[] PandarenImporterOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var started = new HashSet<int>(c.DeckCards.Select(x => x.Identity));
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && x.Type == CardType.SPELL && !started.Contains(x.Identity)), 3);
        }

        private static Card[] EntrappedSorceressOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (!QuestRules.ControlsQuest(c)) return Array.Empty<Card>();
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && x.Type == CardType.SPELL), 3);
        }

        private static void AddFirstStackToHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen != null) AddToHand(c, chosen.Card, s.Id);
        }

        private static void DungarChoosePath(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || !(s is Minion flyer) || flyer.Zone != c.BoardZone) return;
            int idx = Array.IndexOf(DungarPaths, chosen.Card.Id);
            if (idx < 0) return;
            flyer[GameTag.TAG_SCRIPT_DATA_NUM_2] = idx + 1;
            DormantRules.Make(flyer, DungarTurns[idx], DungarConds[idx], flyer);
        }

        private static void DungarAwaken(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion flyer)) return;
            int path = flyer[GameTag.TAG_SCRIPT_DATA_NUM_2];
            switch (path)
            {
                case 1:
                    Summon(g, c, Cards.FromId(Adventurers[g.Random.Next(Adventurers.Length)]), flyer);
                    break;
                case 2:
                    c.Hero.TakeHeal(flyer, 10);
                    break;
                case 3:
                    for (int i = 0; i < 12 && g.State != State.COMPLETE; i++)
                    {
                        var enemies = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.ToBeDestroyed)
                            .Cast<ICharacter>()
                            .Append(c.Opponent.Hero).ToList();
                        Generic.DamageCharFunc(flyer, enemies[g.Random.Next(enemies.Count)], 1, false);
                    }
                    break;
            }
        }
    }
}
