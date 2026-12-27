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
    internal static class GdbNeutralCards
    {
        private static OfflinePoolFilter DiscoverDemon =>
            OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DEMON);

        private static OfflinePoolFilter RandomCollectibleDemon =>
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON);

        private static OfflinePoolFilter RandomDraenei =>
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAENEI);

        private static OfflinePoolFilter RandomHolySpell =>
            OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: GdbSharedRules.SchoolHoly);

        private static OfflinePoolFilter DiscoverClassSpell =>
            OfflinePoolFilter.Discover(type: CardType.SPELL);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbf, string id, Action<Card> cfg = null) => GdbSharedRules.Register(register, dbf, id, cfg);

            // [GDB_129] Doommaiden (4, 4/4) — Battlecry: Draw a card from your opponent's deck. If you don't play it this turn, put it back.
            Reg(111303, "GDB_129", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    EnsureKiljaedenPortal(c.Opponent);
                    if (c.Opponent.DeckZone.IsEmpty) return;
                    var drawn = Generic.DrawFrom(c, c.Opponent);
                    if (drawn != null && drawn.Zone == c.HandZone)
                        GdbSharedRules.GiveEnchant(g, s, c, "GDB_129e", drawn.Id);
                })
            });
            Reg(114405, "GDB_129e", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (played != null && played.Id == e[GameTag.TAG_SCRIPT_DATA_NUM_1])
                            {
                                e[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                                e.Remove();
                            }
                        })
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            int cardId = e[GameTag.TAG_SCRIPT_DATA_NUM_1];
                            e.Remove();
                            if (cardId <= 0 || !g.IdEntityDic.TryGetValue(cardId, out var held) || held.Zone != c.HandZone) return;
                            var owner = c.Opponent;
                            c.HandZone.Remove(held);
                            SwapRules.TransferController(held, owner);
                            if (!owner.DeckZone.IsFull) owner.DeckZone.Add(held, 0);
                            else owner.GraveyardZone.Add(held);
                        })
                    })
            });

            // [GDB_131] Velen, Leader of the Exiled (7, 7/7) — Taunt. Deathrattle: Trigger the Battlecries and Deathrattles of all other Draenei you played this game.
            Reg(111306, "GDB_131", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c[GdbSharedRules.VelenDepthTag] >= 3) return;
                        c[GdbSharedRules.VelenDepthTag] = c[GdbSharedRules.VelenDepthTag] + 1;
                        try
                        {
                            var playedDraenei = g.HistoryFacts.Query.Plays()
                                .Where(f => f.ControllerId == c.Id && f.EntityId != s.Id
                                    && f.CardType == CardType.MINION && GdbSharedRules.MatchesRace(f.Races, Race.DRAENEI)
                                    && f.DefinitionKnown)
                                .ToArray();
                            foreach (var fact in playedDraenei)
                            {
                                if (g.State == State.COMPLETE) break;
                                var cardDef = fact.Definition.ReadDefinition();
                                if (cardDef.Power?.PowerTask != null)
                                {
                                    ICharacter autoTarget = PickAutoTarget(g, c, cardDef);
                                    if (cardDef.Power.PowerTask is DecisionBattlecryTask)
                                    {
                                        cardDef.Power.PowerTask.Process(g, c, s, autoTarget as IPlayable, new TaskStack());
                                    }
                                    else
                                    {
                                        g.TaskQueue.StartEvent();
                                        try
                                        {
                                            cardDef.Power.PowerTask.Process(g, c, s, autoTarget as IPlayable, new TaskStack());
                                            g.ProcessTasks();
                                        }
                                        finally { g.TaskQueue.EndEvent(); }
                                    }
                                }
                                if (g.State == State.COMPLETE) break;
                                if (cardDef.Power?.DeathrattleTask != null)
                                {
                                    IEntity drSource = g.IdEntityDic.TryGetValue(fact.EntityId, out var orig) ? orig : s;
                                    g.TaskQueue.StartEvent();
                                    try
                                    {
                                        cardDef.Power.DeathrattleTask.Process(g, c, drSource, null, new TaskStack());
                                        g.ProcessTasks();
                                    }
                                    finally { g.TaskQueue.EndEvent(); }
                                }
                            }
                        }
                        finally
                        {
                            int depth = c[GdbSharedRules.VelenDepthTag] - 1;
                            if (depth <= 0) c.NativeTags.Remove(GdbSharedRules.VelenDepthTag);
                            else c[GdbSharedRules.VelenDepthTag] = depth;
                        }
                    })
                };
            });

            // [GDB_132] Relentless Wrathguard (3, 4/2) — Battlecry: Deal 2 damage to an enemy minion. If it dies, Discover a Demon.
            Reg(111330, "GDB_132", card =>
            {
                GdbSharedRules.TargetMinion(card, enemyOnly: true, optional: true);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/GDB_132/v1",
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            stack.Flag = false;
                            if (!(t is Minion m)) return;
                            Generic.DamageCharFunc((IPlayable)s, m, 2, false);
                            stack.Flag = m.IsDead || m.ToBeDestroyed || m.Health <= 0;
                        }),
                        new DiscoverThenContinueTask(WrathguardOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables?.LastOrDefault();
                            if (chosen != null && chosen.Zone == c.SetasideZone)
                                Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                        }))
                };
            });

            // [GDB_142] The Ceaseless Expanse (100, 10/10) — Costs (1) less for each time a card was drawn, played, or destroyed. Battlecry: Destroy all other minions.
            Reg(111914, "GDB_142", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(CeaselessDiscount),
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(x => x != s && !x.IsDead && !x.ToBeDestroyed).ToArray())
                            m.Destroy();
                    })
                };
            });

            // [GDB_143] Nexus-Prince Shaffar (3, 3/3) — Spellburst: Give a minion in your hand +3/+3 and this Spellburst (unless it already has these effects).
            var shaffarBuff = new CustomTask((g, c, s, t, stack) =>
            {
                var candidates = c.HandZone.OfType<Minion>()
                    .Where(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_143e") != true)
                    .ToArray();
                if (candidates.Length == 0) return;
                var targetMinion = candidates[g.Random.Next(candidates.Length)];
                GdbSharedRules.GiveEnchant(g, s, targetMinion, "GDB_143e");
                var ench = targetMinion.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "GDB_143e");
                if (ench != null)
                {
                    ench.ActivatedTrigger?.Remove();
                    ench.NativeTags[Minion.PendingPrelateTrigger] = 1;
                }
            });
            Reg(111915, "GDB_143", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(shaffarBuff)
            });
            Reg(111916, "GDB_143e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3), new Effect(GameTag.SPELLBURST, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(_ => true),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment e) || !(e.Target is Minion holder)
                            || e[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0
                            || holder.Zone != c.BoardZone || holder.IsSilenced || holder.Untouchable
                            || holder.IsDead || holder.ToBeDestroyed) return;
                        e[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                        e.ActivatedTrigger?.Remove();
                        bool otherLiveSpellburst = holder.ActivatedTrigger is SpellburstRules.SpellburstTrigger
                            || holder.AppliedEnchantments?.Any(x => x != e && x.Card.Id == "GDB_143e" && x[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0) == true;
                        if (!otherLiveSpellburst) holder[GameTag.SPELLBURST] = 0;
                        shaffarBuff.Process(g, c, holder, t, stack);
                    })
                }
            });

            // [GDB_145] Kil'jaeden (7, 7/7) — Battlecry: Replace your deck with an endless portal of Demons. Each turn, they gain an additional +2/+2.
            Reg(112361, "GDB_145", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c[GdbSharedRules.KiljaedenPortalActive] != 0) return;
                    foreach (var p in c.DeckZone.ToArray())
                    {
                        c.DeckZone.Remove(p);
                        p[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                    }
                    c[GdbSharedRules.KiljaedenPortalActive] = 1;
                    GdbSharedRules.GiveEnchant(g, s, c, "GDB_145e");
                    RefillKiljaedenPortal(g, c, s);
                })
            });
            Reg(112362, "GDB_145e", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            int growth = e[GameTag.TAG_SCRIPT_DATA_NUM_2];
                            if ((t ?? g.CurrentEventData?.EventSource as IPlayable) is Minion drawn
                                && drawn.Zone == c.HandZone
                                && drawn.NativeTags.Remove(GdbSharedRules.KiljaedenPortalCard)
                                && drawn.IsRace(Race.DEMON) && growth > 0)
                                GdbSharedRules.GiveEnchant(g, e.Creator ?? (IEntity)drawn, drawn, "GDB_145e2", growth, growth);
                            RefillKiljaedenPortal(g, c, s);
                        })
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is Enchantment e) e[GameTag.TAG_SCRIPT_DATA_NUM_2] = e[GameTag.TAG_SCRIPT_DATA_NUM_2] + 2;
                        })
                    })
            });
            Reg(112363, "GDB_145e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [GDB_310] Ethereal Oracle (3, 2/3) — Spell Damage +1. Spellburst: Draw 2 spells.
            Reg(111972, "GDB_310", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                    GdbSharedRules.DrawMatchingCount(c, p => p is Spell, 2)))
            });

            // [GDB_311] Deep Space Curator (3, 2/4) — Spellburst: Get a random minion of the spell's Cost. Set its Cost to (0).
            Reg(111973, "GDB_311", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    IPlayable spell = t ?? g.CurrentEventData?.EventSource as IPlayable;
                    if (spell == null) return;
                    var latest = g.HistoryFacts.Query.LatestPlay(spell.Id);
                    int cost = latest != null ? latest.PaidCost : spell.Cost;
                    var filter = OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost);
                    var pick = OfflineCardPools.Pick(g, filter, c.HeroClass, 111973, PoolDestination.Hand, c);
                    var added = GdbSharedRules.AddGeneratedToHand(c, s, pick);
                    if (added is Playable p) CostRules.AddModifier(p, EffectOperator.SET, 0);
                }))
            });

            // [GDB_320] Eredar Brute (7, 5/6) — Taunt, Lifesteal. Costs (1) less for each enemy minion.
            Reg(111981, "GDB_320", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.CountInteractable())
            });

            // [GDB_321] Mutating Lifeform (5, 3/8, All) — After this survives damage, gain a random Bonus Effect.
            Reg(111982, "GDB_321", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    Condition = new SelfCondition(p => p is Minion m && m.Health > 0 && !m.ToBeDestroyed && !m.IsDead),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion me && me.Zone == c.BoardZone && !me.IsDead && !me.ToBeDestroyed)
                            BonusEffects.GiveRandom(me, me, 1);
                    })
                }
            });

            // [GDB_322] Lightfused Manasaber (6, 6/6) — Rush. Spellburst: Gain Divine Shield.
            Reg(111991, "GDB_322", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is Minion me && me.Zone == c.BoardZone) me.HasDivineShield = true;
                }))
            });

            // [GDB_330] Ur'zul Rager (3, 5/1) — Lifesteal. Spellburst: Attack a random enemy minion.
            Reg(112028, "GDB_330", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsDead || me.ToBeDestroyed) return;
                    var enemyMinions = GdbSharedRules.LivingEnemyMinions(c).Where(m => !m.HasStealth && !m.IsImmune).ToArray();
                    if (enemyMinions.Length > 0)
                        Generic.ForcedAttack(c, me, enemyMinions[g.Random.Next(enemyMinions.Length)], skipDeathPhase: false);
                }))
            });

            // [GDB_331] Splitting Spacerock (8, 8/8) — Deathrattle: Summon two 4/4 Splitting Boulders (-> 2/2 Stones -> 1/1 Pebbles).
            Reg(112029, "GDB_331", card => card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t1", 2, SummonSide.DEATHRATTLE) });
            Reg(112375, "GDB_331t1", card => card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t2", 2, SummonSide.DEATHRATTLE) });
            Reg(112376, "GDB_331t2", card => card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t3", 2, SummonSide.DEATHRATTLE) });
            Reg(112377, "GDB_331t3");

            // [GDB_333] Space Pirate (1, 2/1) — Deathrattle: Your next weapon costs (1) less.
            Reg(112049, "GDB_333", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("GDB_333e"));
                    CostRules.AddNextCardRule(c, cardType: CardType.WEAPON, reduction: 1, enchantmentId: actor.Id);
                })
            });
            Reg(116253, "GDB_333e", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [GDB_341] Red Giant (8, 8/8) — Costs (1) less for each adjacent card played while in hand.
            Reg(112062, "GDB_341", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p[GdbSharedRules.AdjacentPlayedCount])
            });

            // [GDB_343] Perplexing Anomaly (3, 2/5) — Rush, Taunt, Stealth (keywords from facts).
            Reg(112084, "GDB_343");

            // [GDB_435] Moonstone Mauler (2, 2/2) — Battlecry: Shuffle 3 Asteroids into your deck that deal @ damage to a random enemy when drawn.
            Reg(110744, "GDB_435", card =>
            {
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, GdbSharedRules.AsteroidDamage);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => GdbSharedRules.ShuffleAsteroids(c, s, 3))
                };
            });

            // [GDB_450] Ace Wayfinder (4, 4/4) — Battlecry: Gain two random Bonus Effects. The next Draenei you play gains them as well.
            Reg(110947, "GDB_450", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion me)) return;
                    var gained = new List<GameTag>();
                    for (int i = 0; i < 2; i++)
                    {
                        var eligible = BonusEffects.Eligible(me);
                        if (eligible.Length == 0) break;
                        var kw = eligible[g.Random.Next(eligible.Length)];
                        ApplyBonusKeyword(g, me, me, kw);
                        gained.Add(kw);
                    }
                    GdbSharedRules.GiveEnchant(g, me, c, "GDB_450e",
                        gained.Count > 0 ? (int)gained[0] : 0,
                        gained.Count > 1 ? (int)gained[1] : 0);
                })
            });
            Reg(110948, "GDB_450e", card => card.Power = GdbSharedRules.DraeneiFutureBuff((g, e, played) =>
            {
                int k1 = e[GameTag.TAG_SCRIPT_DATA_NUM_1];
                int k2 = e[GameTag.TAG_SCRIPT_DATA_NUM_2];
                if (k1 > 0) ApplyBonusKeyword(g, played, e.Creator ?? (IPlayable)played, (GameTag)k1);
                if (k2 > 0) ApplyBonusKeyword(g, played, e.Creator ?? (IPlayable)played, (GameTag)k2);
            }));

            // [GDB_461] Astral Vigilant (1, 1/2) — Battlecry: Get a copy of the last Draenei you played.
            Reg(111305, "GDB_461", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(HasPlayedDraenei);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var last = g.HistoryFacts.Query.Plays()
                            .Where(f => f.ControllerId == c.Id && f.EntityId != s.Id
                                && f.CardType == CardType.MINION && GdbSharedRules.MatchesRace(f.Races, Race.DRAENEI) && f.DefinitionKnown)
                            .LastOrDefault();
                        if (last != null)
                            GdbSharedRules.AddGeneratedToHand(c, s, last.Definition.ReadDefinition());
                    })
                };
            });

            // [GDB_463] Troubled Mechanic (2, 2/1) — Divine Shield. Spellburst: Draw a Draenei.
            Reg(111313, "GDB_463", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                    GdbSharedRules.DrawMatching(c, p => p is Minion m && m.IsRace(Race.DRAENEI))))
            });

            // [GDB_720] Starlight Wanderer (1, 2/1) — Battlecry: The next Draenei you play gains +2/+1.
            Reg(110559, "GDB_720", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_720e", EntityType.CONTROLLER)
            });
            Reg(110560, "GDB_720e", card => card.Power = GdbSharedRules.DraeneiFutureBuff((g, e, played) =>
                GdbSharedRules.GiveEnchant(g, e, played, "GDB_720e1")));
            Reg(110561, "GDB_720e1", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1))
            });

            // [GDB_722] Crimson Commander (3, 4/3) — Battlecry and Deathrattle: Give all Draenei in your hand +2/+1.
            var buffHandDraenei = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in c.HandZone.OfType<Minion>().Where(x => x.IsRace(Race.DRAENEI)).ToArray())
                    GdbSharedRules.GiveEnchant(g, s, m, "GDB_722e");
            });
            Reg(110564, "GDB_722", card => card.Power = new Power
            {
                PowerTask = buffHandDraenei,
                DeathrattleTask = buffHandDraenei
            });
            Reg(110565, "GDB_722e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1))
            });

            // [GDB_723] Hologram Operator (2, 3/2) — Battlecry: Get 3 random Temporary Draenei.
            Reg(110566, "GDB_723", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 3 && !c.HandZone.IsFull; i++)
                    {
                        var pick = OfflineCardPools.Pick(g, RandomDraenei, c.HeroClass, 110566, PoolDestination.Hand, c);
                        var added = GdbSharedRules.AddGeneratedToHand(c, s, pick);
                        if (added != null) TemporaryRules.Make(added);
                    }
                })
            });

            // [GDB_860] Starscale Constellar (5, 4/7) — Spellburst: Double this minion's Attack.
            Reg(111180, "GDB_860", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is Minion me && me.Zone == c.BoardZone && me.AttackDamage > 0)
                        GdbSharedRules.GiveEnchant(g, s, me, "GDB_860e", me.AttackDamage);
                }))
            });
            Reg(114071, "GDB_860e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true }
            });

            // [GDB_861] Stranded Spaceman (2, 2/3) — Battlecry: The next Draenei you play gains +2 Health and Rush.
            Reg(111181, "GDB_861", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_861e", EntityType.CONTROLLER)
            });
            Reg(110892, "GDB_861e", card => card.Power = GdbSharedRules.DraeneiFutureBuff((g, e, played) =>
                GdbSharedRules.GiveEnchant(g, e, played, "GDB_861e2")));
            Reg(114242, "GDB_861e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Health_N(2), new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            });

            // [GDB_862] Galactic Crusader (7, 3/9) — Taunt. Deathrattle: Get two random Holy spells. They cost (3) less.
            Reg(111182, "GDB_862", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                    {
                        var pick = OfflineCardPools.Pick(g, RandomHolySpell, c.HeroClass, 111182, PoolDestination.Hand, c);
                        var added = GdbSharedRules.AddGeneratedToHand(c, s, pick);
                        if (added is Playable p) CostRules.AddModifier(p, EffectOperator.SUB, 3);
                    }
                })
            });

            // [GDB_863] Lunar Trailblazer (5, 6/4) — Battlecry: Set the Cost of a random spell in your hand to this minion's Cost.
            Reg(111183, "GDB_863", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.HandZone.OfType<Spell>().ToArray();
                    if (spells.Length == 0 || !(s is IPlayable me)) return;
                    var picked = spells[g.Random.Next(spells.Length)];
                    var latest = g.HistoryFacts.Query.LatestPlay(me.Id);
                    int targetCost = latest != null ? latest.PaidCost : me.Cost;
                    GdbSharedRules.GiveEnchant(g, s, picked, "GDB_863e", targetCost);
                })
            });
            Reg(117948, "GDB_863e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true }
            });

            // [GDB_874] Astrobiologist (2, 2/2) — Battlecry: At the start of your next turn, Discover a spell.
            Reg(111412, "GDB_874", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_874e", EntityType.CONTROLLER)
            });
            Reg(111413, "GDB_874e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        IEntity src = s is Enchantment e ? (e.Creator ?? (IEntity)c.Hero) : s;
                        if (s is Enchantment enc) enc.Remove();
                        var offers = OfflineCardPools.SampleDistinct(g, DiscoverClassSpell, c.HeroClass, 111412, PoolDestination.Hand, controller: c);
                        if (offers.Length == 0) return;
                        Generic.CreateChoiceCards.Invoke(c, src, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
                        if (c.Choice != null)
                            foreach (int id in c.Choice.Choices)
                                DiscoverRealRules.PrepareDiscover(src, g.IdEntityDic[id]);
                    })
                }
            });

            // [GDB_877] Escape Pod (3, 2/1) — Rush. Deathrattle: Give adjacent minions +1/+1 and Rush.
            Reg(111410, "GDB_877", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion me)) return;
                    foreach (int slotIdx in new[] { me.LastBoardPosition - 1, me.LastBoardPosition })
                    {
                        if (slotIdx < 0 || slotIdx >= c.BoardZone.SlotCount) continue;
                        // untouchable-ok: adjacent board slots at Escape Pod's Deathrattle position; Untouchable skipped below
                        if (c.BoardZone.Slots[slotIdx] is Minion adj && !adj.Untouchable && !adj.IsDead && !adj.ToBeDestroyed)
                            GdbSharedRules.GiveEnchant(g, s, adj, "GDB_877e");
                    }
                })
            });
            Reg(111411, "GDB_877e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1), new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            });

            // [GDB_878] Braingill (2, 2/1) — Battlecry: Give your other Murlocs "Deathrattle: Draw a card."
            Reg(111415, "GDB_878", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Where(x => x != s && x.IsRace(Race.MURLOC)).ToArray())
                        GdbSharedRules.GiveEnchant(g, s, m, "GDB_878e");
                })
            });
            Reg(111416, "GDB_878e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
                DeathrattleTask = new DrawTask(1)
            });
        }

        private static bool HasPlayedDraenei(IPlayable card) =>
            card != null && card.Game.HistoryFacts.Query.Plays()
                .Any(f => f.ControllerId == card.Controller.Id && f.CardType == CardType.MINION && GdbSharedRules.MatchesRace(f.Races, Race.DRAENEI));

        private static int CeaselessDiscount(IPlayable card)
        {
            var q = card.Game.HistoryFacts.Query;
            int drawn = q.HandEntries().Count(f => f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw);
            int played = q.Plays().Count();
            int destroyed = q.Deaths().Count() + q.Events<CardBurnedFact>().Count() + q.Events<CardDiscardedFact>().Count();
            return drawn + played + destroyed;
        }

        private static Card[] WrathguardOffers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            if (!stack.Flag) return Array.Empty<Card>();
            return OfflineCardPools.SampleDistinct(g, DiscoverDemon, c.HeroClass, 111330, PoolDestination.Hand, controller: c);
        }

        internal static void EnsureKiljaedenPortal(Controller c)
        {
            if (c == null || c[GdbSharedRules.KiljaedenPortalActive] == 0 || !c.DeckZone.IsEmpty) return;
            var portal = c.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "GDB_145e");
            RefillKiljaedenPortal(c.Game, c, portal?.Creator ?? (IEntity)c.Hero);
        }

        private static void RefillKiljaedenPortal(Game g, Controller c, IEntity source)
        {
            while (c.DeckZone.Count < 30 && !c.DeckZone.IsFull)
            {
                var demon = OfflineCardPools.Pick(g, RandomCollectibleDemon, c.HeroClass, 112361, PoolDestination.Deck, c);
                if (demon == null) break;
                var entity = Entity.FromCard(c, demon, new EntityData { [GameTag.CREATOR] = source.Id });
                entity[GdbSharedRules.KiljaedenPortalCard] = 1;
                c.DeckZone.Add(entity);
            }
        }

        private static void ApplyBonusKeyword(Game g, Minion target, IPlayable source, GameTag keyword)
        {
            if (target == null) return;
            if (keyword == BonusEffects.Elusive)
            {
                target.CantBeTargetedBySpells = true;
            }
            else if (keyword == GameTag.RUSH) target.IsRush = true;
            else if (keyword == GameTag.WINDFURY) target.HasWindfury = true;
            else if (keyword == GameTag.TAUNT) target[GameTag.TAUNT] = 1;
            else if (keyword == GameTag.DIVINE_SHIELD) target.HasDivineShield = true;
            else if (keyword == GameTag.REBORN) { target[GameTag.REBORN] = 1; target[GameTag.HAS_BEEN_REBORN] = 0; }
            else target[keyword] = 1;
            target[BonusEffects.State] = 1;
        }

        private static ICharacter PickAutoTarget(Game g, Controller c, Card cardDef)
        {
            if (cardDef.PlayRequirements == null) return null;
            bool needsTarget = cardDef.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
                || cardDef.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE);
            if (!needsTarget) return null;
            bool enemyOnly = cardDef.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET);
            bool minionOnly = cardDef.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET);
            var pool = new List<ICharacter>();
            foreach (var m in c.Opponent.BoardZone.Interactable) if (!m.IsDead && !m.ToBeDestroyed) pool.Add(m);
            if (!minionOnly && !c.Opponent.Hero.IsDead) pool.Add(c.Opponent.Hero);
            if (!enemyOnly)
            {
                foreach (var m in c.BoardZone.Interactable) if (!m.IsDead && !m.ToBeDestroyed) pool.Add(m);
                if (!minionOnly && !c.Hero.IsDead) pool.Add(c.Hero);
            }
            return pool.Count > 0 ? pool[g.Random.Next(pool.Count)] : null;
        }
    }
}
