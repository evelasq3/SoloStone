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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.GreatDarkBeyond
{
    internal static class GdbPaladinPriestRogueCards
    {
        private static OfflinePoolFilter DiscoverDraenei =>
            OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DRAENEI);

        private static OfflinePoolFilter RandomThreeCostMinion =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 3, maxCost: 3);

        private static OfflinePoolFilter DiscoverComboMinion =>
            OfflinePoolFilter.Discover(type: CardType.MINION, keyword: GameTag.COMBO);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbf, string id, Action<Card> cfg = null) => GdbSharedRules.Register(register, dbf, id, cfg);

            // ======================== PALADIN (10) ========================

            // [GDB_137] Libram of Clarity (3) — Draw 2 minions. If this costs (0), give them +2/+1.
            Reg(111644, "GDB_137", card =>
            {
                card.PoweredUpWhen(GdbSharedRules.CostsZeroInHand);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller[GdbSharedRules.LibramDiscount]),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool zero = GdbSharedRules.PlayedForZero(s);
                        for (int i = 0; i < 2; i++)
                        {
                            var drawn = GdbSharedRules.DrawMatching(c, p => p is Minion);
                            if (drawn != null && zero && drawn.Zone == c.HandZone)
                                GdbSharedRules.GiveEnchant(g, s, drawn, "GDB_137e1");
                        }
                    })
                };
            });
            Reg(111887, "GDB_137e1", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1))
            });

            // [GDB_138] Libram of Divinity (4) — Give a minion +3/+3. If this costs (0), return this to your hand at the end of your turn.
            Reg(111647, "GDB_138", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.PoweredUpWhen(GdbSharedRules.CostsZeroInHand);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller[GdbSharedRules.LibramDiscount]),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m) GdbSharedRules.GiveEnchant(g, s, m, "GDB_138e");
                        if (GdbSharedRules.PlayedForZero(s))
                            GdbSharedRules.GiveEnchant(g, s, c, "GDB_138e2");
                    })
                };
            });
            Reg(111649, "GDB_138e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            Reg(115363, "GDB_138e2", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e) e.Remove();
                        GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId("GDB_138"));
                    })
                }
            });

            // [GDB_139] Libram of Faith (6) — Summon three 3/3 Draenei with Divine Shield. If this costs (0), give them Rush.
            Reg(111650, "GDB_139", card =>
            {
                card.PoweredUpWhen(GdbSharedRules.CostsZeroInHand);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller[GdbSharedRules.LibramDiscount]),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool zero = GdbSharedRules.PlayedForZero(s);
                        for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                        {
                            var draenei = GdbSharedRules.SummonCard(g, c, Cards.FromId("GDB_139t"), s);
                            if (zero && draenei != null && draenei.Zone == c.BoardZone)
                                draenei.IsRush = true;
                        }
                    })
                };
            });
            Reg(114045, "GDB_139t");

            // [GDB_140] Celestial Aura (6) — While you have exactly 1 minion in play, its Attack and Health are 10. Lasts 3 turns.
            register(111651, "GDB_140", card => AuraSpellRules.Declare(card, ticks: 3, clock: AuraSpellClock.OwnerEnd,
                aura: new Aura(AuraType.BOARD, Effects.SetAttack(10), Effects.SetMaxHealth(10))
                {
                    Condition = new SelfCondition(p => p.Controller.BoardZone.CountInteractable(m => !m.IsDead && !m.ToBeDestroyed) == 1),
                    Restless = true
                }));
            Reg(117898, "GDB_140e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetAttack(10), Effects.SetMaxHealth(10))
            });

            // [GDB_141] Yrel, Beacon of Hope (3, 3/3) — Rush. Deathrattle: Get three different Librams from an older timeline!
            Reg(111653, "GDB_141", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var id in new[] { "BT_025", "BT_011", "BT_024" })
                        GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId(id));
                })
            });

            // [GDB_144] Lumia (6, 9/9) — Lifesteal. After a hero takes damage, they become Immune for the rest of the turn.
            Reg(111918, "GDB_144", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.ALL,
                    Condition = new SelfCondition(p => p is Hero h && !h.IsImmune),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Hero h && !h.IsImmune) GdbSharedRules.GiveEnchant(g, s, h, "GDB_144e");
                    })
                }
            });
            Reg(114644, "GDB_144e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true }
            });

            // [GDB_462] Orbital Satellite (1) — Discover a Draenei. If you played an adjacent card this turn, Discover another.
            Reg(111310, "GDB_462", card =>
            {
                card.PoweredUpWhen(GdbSharedRules.AdjacentPlayedThisTurn);
                var deliver = new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = stack.Playables?.LastOrDefault();
                    if (chosen != null && chosen.Zone == c.SetasideZone)
                        Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/GDB_462/v1",
                        new DiscoverThenContinueTask(OrbitalSatelliteFirstOffers, DiscoverRealRules.PrepareDiscover),
                        deliver,
                        new DiscoverThenContinueTask(OrbitalSatelliteSecondOffers, DiscoverRealRules.PrepareDiscover),
                        deliver)
                };
            });

            // [GDB_721] Interstellar Wayfarer (4, 4/2) — Divine Shield. Battlecry and Deathrattle: Reduce the Cost of your Librams by (1) this game.
            var libramDiscountTask = new CustomTask((g, c, s, t, stack) =>
            {
                c[GdbSharedRules.LibramDiscount] = c[GdbSharedRules.LibramDiscount] + 1;
                GdbSharedRules.GiveEnchant(g, s, c, "GDB_726e");
            });
            Reg(110562, "GDB_721", card => card.Power = new Power
            {
                PowerTask = libramDiscountTask,
                DeathrattleTask = libramDiscountTask
            });

            // [GDB_726] Interstellar Starslicer (3, 3/2 weapon) — Battlecry and Deathrattle: Reduce the Cost of your Librams by (1) this game.
            Reg(110573, "GDB_726", card => card.Power = new Power
            {
                PowerTask = libramDiscountTask,
                DeathrattleTask = libramDiscountTask
            });
            Reg(110574, "GDB_726e", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [GDB_728] Interstellar Researcher (2, 2/2) — Battlecry and Spellburst: Draw a Libram.
            var drawLibram = new CustomTask((g, c, s, t, stack) => GdbSharedRules.DrawMatching(c, GdbSharedRules.IsLibram));
            Reg(110610, "GDB_728", card => card.Power = new Power
            {
                PowerTask = drawLibram,
                Trigger = SpellburstRules.AfterSpell(drawLibram)
            });

            // ======================== PRIEST (10) ========================

            // [GDB_439] Orbital Halo (2) — Give a minion +1/+1 and Divine Shield. Costs (0) if you played an adjacent card this turn.
            Reg(110835, "GDB_439", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.PoweredUpWhen(GdbSharedRules.AdjacentPlayedThisTurn);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => GdbSharedRules.AdjacentPlayedThisTurn(p) ? p.Card.Cost : 0),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        GdbSharedRules.GiveEnchant(g, s, m, "GDB_439e");
                        m.HasDivineShield = true;
                    })
                };
            });
            Reg(110836, "GDB_439e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // [GDB_440] Mystified To'cha (4, 4/2) — Battlecry: If the combined Health of both heroes is exactly 42, set your hero's Health to 42.
            Reg(110839, "GDB_440", card =>
            {
                card.PoweredUpWhen(CombinedHeroHealthIs42);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Hero.Health + c.Opponent.Hero.Health != 42) return;
                        GdbSharedRules.GiveEnchant(g, s, c.Hero, "GDB_440e", 42);
                    })
                };
            });
            Reg(110837, "GDB_440e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true }
            });

            // [GDB_441] Anchorite (3, 2/4) — Whenever another minion is Overhealed, give it that much extra Health.
            Reg(110840, "GDB_441", card => card.Power = new Power());
            Reg(114564, "GDB_441e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [GDB_442] K'ure, the Light Beyond (3, 3/3) — Spellburst: Summon a random 3-Cost minion. (Holy spells don't remove this Spellburst.)
            Reg(110842, "GDB_442", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpellKeptBy(GdbSharedRules.SchoolHoly, new CustomTask((g, c, s, t, stack) =>
                {
                    var pick = OfflineCardPools.Pick(g, RandomThreeCostMinion, c.HeroClass, 110842, PoolDestination.Summon, c);
                    GdbSharedRules.SummonCard(g, c, pick, s);
                }))
            });

            // [GDB_452] Shield of Askara (6, 4/8) — Taunt, Divine Shield, Lifesteal (pure keywords from facts).
            Reg(110973, "GDB_452");

            // [GDB_454] Overzealous Healer (1, 3/3) — Deathrattle: Restore #6 Health to the enemy hero. Spellburst: Silence this minion.
            Reg(111010, "GDB_454", card => card.Power = new Power
            {
                DeathrattleTask = new HealTask(6, EntityType.OP_HERO),
                Trigger = SpellburstRules.AfterSpell(new SilenceTask(EntityType.SOURCE))
            });

            // [GDB_455] Askara (4, 4/4) — Battlecry: The next two Draenei you play summon a copy of themselves.
            Reg(111020, "GDB_455", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_455e", EntityType.CONTROLLER)
            });
            Reg(111299, "GDB_455e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.DRAENEI)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment e) || e.Target != c || c.AppliedEnchantments?.Contains(e) != true) return;
                        if (!((t ?? g.CurrentEventData?.EventSource as IPlayable) is Minion played)) return;
                        // Consume charge BEFORE copy so reentrant summons/triggers cannot double-trigger.
                        int left = (e[GameTag.TAG_SCRIPT_DATA_NUM_2] > 0 ? e[GameTag.TAG_SCRIPT_DATA_NUM_2] : 2) - 1;
                        e[GameTag.TAG_SCRIPT_DATA_NUM_2] = left;
                        if (left <= 0) e.Remove();
                        if (played.Zone == c.BoardZone && !c.BoardZone.IsFull)
                            Generic.Copy(c, e, played, Zone.PLAY, zonePosition: played.ZonePosition + 1, preserveBoardMinionState: true);
                    })
                }
            });

            // [GDB_457] Lightspeed (2) — Echo. Give a minion +1/+2 and Rush.
            Reg(111076, "GDB_457", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        GdbSharedRules.GiveEnchant(g, s, m, "GDB_457e1");
                        m.IsRush = true;
                    })
                };
            });
            Reg(112445, "GDB_457e1", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2))
            });

            // [GDB_460] Divine Star (2) — Deal $3 damage to a minion. Give a random minion in your hand +3 Health.
            Reg(111300, "GDB_460", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var handMinions = c.HandZone.OfType<Minion>().ToArray();
                            if (handMinions.Length > 0)
                                GdbSharedRules.GiveEnchant(g, s, handMinions[g.Random.Next(handMinions.Length)], "GDB_460e2");
                        }))
                };
            });
            Reg(111656, "GDB_460e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(3)) });

            // [GDB_464] Gravity Lapse (0) — Set EVERY minion's Attack and Health to the lower of the two.
            Reg(111424, "GDB_464", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                    {
                        if (m.IsDead || m.ToBeDestroyed) continue;
                        int atk = m.AttackDamage, hp = m.Health;
                        if (atk > hp) GdbSharedRules.GiveEnchant(g, s, m, "GDB_464e", hp);
                        else if (hp > atk) GdbSharedRules.GiveEnchant(g, s, m, "GDB_464e2", atk);
                    }
                })
            });
            Reg(111665, "GDB_464e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true }
            });
            Reg(114563, "GDB_464e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true }
            });

            // ======================== ROGUE (6) ========================

            // [GDB_467] Quasar (8) — Shuffle your hand into your deck. Reduce the Cost of cards in your deck by (3).
            Reg(111602, "GDB_467", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var p in c.HandZone.GetAll().ToArray())
                    {
                        c.HandZone.Remove(p);
                        Generic.ShuffleIntoDeck(c, s, p);
                    }
                    foreach (var p in c.DeckZone.OfType<Playable>().ToArray())
                        CostRules.AddModifier(p, EffectOperator.SUB, 3);
                })
            });

            // [GDB_472] Talgath (3, 3/3) — Undamaged enemy minions take double damage. Combo: Get a Backstab.
            Reg(111925, "GDB_472", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, stack) =>
                    GdbSharedRules.AddGeneratedToHand(c, s, Cards.FromId("CORE_CS2_072")))
            });
            Reg(111923, "GDB_472e", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [GDB_870] Eredar Skulker (2, 1/3) — Combo and Spellburst: Gain +2 Attack and Stealth.
            var skulk = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(s is Minion me) || me.Zone != c.BoardZone) return;
                GdbSharedRules.GiveEnchant(g, s, me, "GDB_870e2");
                me.HasStealth = true;
            });
            Reg(111263, "GDB_870", card => card.Power = new Power
            {
                ComboTask = skulk,
                Trigger = SpellburstRules.AfterSpell(skulk)
            });
            Reg(115185, "GDB_870e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // [GDB_873] Lucky Comet (2) — Discover a Combo minion. The next one you play triggers its Combo twice.
            Reg(111292, "GDB_873", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_873/v1",
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        c[GdbSharedRules.NextComboTwice] = c[GdbSharedRules.NextComboTwice] + 1;
                        GdbSharedRules.GiveEnchant(g, s, c, "GDB_873e");
                    }),
                    new DiscoverThenContinueTask(LuckyCometOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen != null && chosen.Zone == c.SetasideZone)
                            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                    }))
            });
            Reg(111335, "GDB_873e", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [GDB_875] Spacerock Collector (1, 2/1) — Battlecry: Your next Combo card costs (1) less.
            Reg(111338, "GDB_875", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_875e", EntityType.CONTROLLER)
            });
            Reg(111339, "GDB_875e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p.Card[GameTag.COMBO] > 0)
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[GameTag.COMBO] > 0),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e) e.Remove();
                    })
                }
            });

            // [GDB_881] Pressure Points (3) — Deal $3 damage to a minion. Reduce the Cost of Combo cards in your hand by (1).
            Reg(111475, "GDB_881", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            foreach (var p in c.HandZone.OfType<Playable>().Where(x => x.Card[GameTag.COMBO] > 0).ToArray())
                                CostRules.AddModifier(p, EffectOperator.SUB, 1);
                        }))
                };
            });
        }

        private static bool CombinedHeroHealthIs42(IPlayable card) =>
            card != null && card.Controller.Hero.Health + card.Controller.Opponent.Hero.Health == 42;

        private static Card[] OrbitalSatelliteFirstOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, DiscoverDraenei, c.HeroClass, 111310, PoolDestination.Hand, controller: c);

        private static Card[] OrbitalSatelliteSecondOffers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            if (!GdbSharedRules.AdjacentPlayedThisTurn(source as IPlayable))
                return Array.Empty<Card>();
            return OfflineCardPools.SampleDistinct(g, DiscoverDraenei, c.HeroClass, 111310, PoolDestination.Hand, controller: c);
        }

        private static Card[] LuckyCometOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, DiscoverComboMinion, c.HeroClass, 111292, PoolDestination.Hand, controller: c);
    }
}
