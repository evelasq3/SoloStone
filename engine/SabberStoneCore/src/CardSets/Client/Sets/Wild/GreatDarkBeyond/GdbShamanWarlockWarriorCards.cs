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
    internal static class GdbShamanWarlockWarriorCards
    {
        private static OfflinePoolFilter DiscoverEightCostMinion =>
            OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 8, maxCost: 8);

        private static OfflinePoolFilter RandomOneCostMinion =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1);

        private static OfflinePoolFilter RandomTwoCostMinion =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2);

        private static OfflinePoolFilter RandomFiveCostMinion =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, maxCost: 5);

        private static OfflinePoolFilter RandomDemon =>
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON);

        private static OfflinePoolFilter DiscoverClassSpell =>
            OfflinePoolFilter.Discover(type: CardType.SPELL);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbf, string id, Action<Card> cfg = null) => GdbSharedRules.Register(register, dbf, id, cfg);

            // ======================== SHAMAN (10) ========================

            // [GDB_430] Asteroid (token, 1) — Casts When Drawn. Deal $@ damage to a random enemy.
            Reg(110737, "GDB_430", card =>
            {
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, GdbSharedRules.AsteroidDamage);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => GdbSharedRules.ResolveAsteroidHit(g, c, s)),
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        GdbSharedRules.ResolveAsteroidHit(g, c, s);
                        if (s is IPlayable asteroid)
                        {
                            if (asteroid.Zone == c.SetasideZone) c.SetasideZone.Remove(asteroid);
                            if (asteroid.Zone != c.GraveyardZone) c.GraveyardZone.Add(asteroid);
                        }
                        g.DeathProcessingAndAuraUpdate();
                        g.CheckDeadHeroes();
                        if (g.State != State.COMPLETE) Generic.Draw(c);
                    })
                };
            });

            // [GDB_434] Bolide Behemoth (4, 3/6) — Battlecry: Your Asteroids deal 1 more damage this game. Spellburst: Shuffle 3 of them into your deck.
            Reg(110743, "GDB_434", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    c[GdbSharedRules.AsteroidBonusTag] = c[GdbSharedRules.AsteroidBonusTag] + 1),
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                    GdbSharedRules.ShuffleAsteroids(c, s, 3)))
            });

            // [GDB_443] Cosmonaut (7, 5/5) — Battlecry: Discover a spell from your deck. Reduce its Cost by (5).
            Reg(110852, "GDB_443", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/GDB_443/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw, markDiscover: true),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen is Playable p && chosen.Zone == c.HandZone)
                            CostRules.AddModifier(p, EffectOperator.SUB, 5);
                    }))
            });

            // [GDB_444] Planetary Navigator (2, 3/2) — Battlecry: The next Draenei you play costs (2) less, but has Overload: (2).
            Reg(110865, "GDB_444", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    CostRules.AddNextCardRule(c, race: Race.DRAENEI, reduction: 2);
                    GdbSharedRules.GiveEnchant(g, s, c, "GDB_444e");
                })
            });
            Reg(110866, "GDB_444e", card => card.Power = GdbSharedRules.DraeneiFutureBuff((g, e, played) =>
            {
                var c = played.Controller;
                c.OverloadOwed += 2;
                c.OverloadThisGame += 2;
                g.TriggerManager.OnOverloadTrigger(played, 2);
            }));

            // [GDB_445] Meteor Storm (6) — Deal $5 damage to all minions. Shuffle 5 Asteroids into your deck.
            Reg(110872, "GDB_445", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new DamageTask(5, EntityType.ALLMINIONS, true),
                    new CustomTask((g, c, s, t, stack) => GdbSharedRules.ShuffleAsteroids(c, s, 5)))
            });

            // [GDB_447] Farseer Nobundo (5, 6/4) — Deathrattle: Open the Galaxy's Lens. It absorbs the power of the next spell you cast.
            Reg(110876, "GDB_447", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.IsFull) return;
                    int pos = s is Minion nobundo ? Math.Min(nobundo.LastBoardPosition, c.BoardZone.SlotCount) : -1;
                    var lens = (BoardObject)Entity.FromCard(c, Cards.FromId("GDB_136t"), new EntityData { [GameTag.CREATOR] = s.Id });
                    lens.Location.ConditionLocked = true;
                    c.BoardZone.Add(lens, pos);
                    lens.Power?.Trigger?.Activate(lens);
                })
            });

            // [GDB_136t] The Galaxy's Lens (5, Location, 2 Durability) — Spellburst: Absorb the spell's power! / Cast {0}.
            Reg(111894, "GDB_136t", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is BoardObject lens) || !(t is Spell spell)) return;
                    var stored = PayloadRules.StoreCard(lens, GdbSharedRules.LensAbsorbedSpellKey, spell.Card, PayloadPolicy.ShowAll);
                    lens[GameTag.TAG_SCRIPT_DATA_NUM_1] = stored.Id;
                    lens.Location.ConditionLocked = false;
                })),
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is BoardObject lens)) return;
                        var stored = PayloadRules.Entries(lens, GdbSharedRules.LensAbsorbedSpellKey).FirstOrDefault();
                        if (stored == null) return;
                        var copy = Entity.FromCard(c, stored.Card, new EntityData { [GameTag.CREATOR] = lens.Id });
                        AutoPlayRules.Play(copy, lens, preferEnemies: true);
                    })
                }
            });

            // [GDB_448] Murmur (9, 6/6) — Your Battlecry minions cost (1), but immediately die after being played.
            Reg(110881, "GDB_448", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.BATTLECRY] > 0)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.BATTLECRY] > 0),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if ((t ?? g.CurrentEventData?.EventSource as IPlayable) is Minion played
                            && played.Zone == c.BoardZone && !played.IsDead)
                            played.Destroy();
                    })
                }
            });
            Reg(119091, "GDB_448e");

            // [GDB_451] Triangulate (2) — Discover a different spell from your deck. Shuffle 3 copies of it into your deck.
            Reg(110968, "GDB_451", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_451/v1",
                    new DiscoverThenContinueTask(TriangulateOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = stack.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        var cardDef = chosen.Card;
                        if (chosen.Zone == c.SetasideZone) c.SetasideZone.Remove(chosen);
                        var deckMatch = c.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(cardDef));
                        if (deckMatch != null) Generic.Draw(c, deckMatch);
                        for (int i = 0; i < 3 && !c.DeckZone.IsFull; i++)
                            Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, cardDef, new EntityData { [GameTag.CREATOR] = s.Id }));
                    }))
            });

            // [GDB_479] Nebula (9) — Discover two 8-Cost minions to summon with Taunt and Elusive.
            var summonTauntElusive = new CustomTask((g, c, s, t, stack) =>
            {
                var chosen = stack.Playables?.LastOrDefault();
                if (chosen == null) return;
                var m = GdbSharedRules.SummonCard(g, c, chosen.Card, s);
                if (m != null && m.Zone == c.BoardZone)
                {
                    m[GameTag.TAUNT] = 1;
                    m.CantBeTargetedBySpells = true;
                }
            });
            Reg(114348, "GDB_479", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/GDB_479/v1",
                    new DiscoverThenContinueTask(NebulaOffers, DiscoverRealRules.PrepareDiscover),
                    summonTauntElusive,
                    new DiscoverThenContinueTask(NebulaOffers, DiscoverRealRules.PrepareDiscover),
                    summonTauntElusive)
            });

            // [GDB_864] First Contact (1, Overload 1) — Summon two random 1-Cost minions.
            Reg(111185, "GDB_864", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var pick = OfflineCardPools.Pick(g, RandomOneCostMinion, c.HeroClass, 111185, PoolDestination.Summon, c);
                        GdbSharedRules.SummonCard(g, c, pick, s);
                    }
                })
            });

            // [GDB_901] Ultraviolet Breaker (3, 3/2) — Battlecry: Deal 3 damage to an enemy minion. Shuffle 3 Asteroids into your deck.
            Reg(113677, "GDB_901", card =>
            {
                GdbSharedRules.TargetMinion(card, enemyOnly: true, optional: true);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion victim)
                            Generic.DamageCharFunc((IPlayable)s, victim, 3, false);
                        GdbSharedRules.ShuffleAsteroids(c, s, 3);
                    })
                };
            });

            // ======================== WARLOCK (7) ========================

            // [GDB_121] Foreboding Flame (2, 2/3) — Battlecry: Demons that didn't start in your deck cost (1) less this game.
            Reg(111133, "GDB_121", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new AddEnchantmentTask("GDB_121e", EntityType.CONTROLLER) };
            });
            Reg(114222, "GDB_121e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.DEMON)
                        && !p.Game.HistoryFacts.Query.StartedInDeck(p.Id, p.Controller.Id))
                }
            });

            // [GDB_122] Infernal Stratagem (3) — Give a minion +3/+3. If it's a Demon, your next one costs (2) less.
            Reg(111139, "GDB_122", card =>
            {
                GdbSharedRules.TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        GdbSharedRules.GiveEnchant(g, s, m, "GDB_122e");
                        if (m.IsRace(Race.DEMON))
                        {
                            var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("GDB_122e2"));
                            CostRules.AddNextCardRule(c, race: Race.DEMON, reduction: 2, enchantmentId: actor.Id);
                        }
                    })
                };
            });
            Reg(111274, "GDB_122e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            Reg(117947, "GDB_122e2", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [GDB_123] Abduction Ray (1) — Get a random Demon. Reduce its Cost by (2). Repeatable this turn.
            Reg(111169, "GDB_123", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var demon = OfflineCardPools.Pick(g, RandomDemon, c.HeroClass, 111169, PoolDestination.Hand, c);
                    var added = GdbSharedRules.AddGeneratedToHand(c, s, demon);
                    if (added is Playable p) CostRules.AddModifier(p, EffectOperator.SUB, 2);
                })
            });

            // [GDB_125] Healthstone (0, Tradeable) — Restore all damage your hero has taken this turn.
            Reg(111177, "GDB_125", card =>
            {
                card.ConsumesHistory = true;
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, HealthstoneProgress);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int taken = c.Hero.DamageTakenThisTurn;
                        if (taken > 0) c.Hero.TakeHeal((IPlayable)s, taken);
                    })
                };
            });

            // [GDB_126] Black Hole (8) — Destroy all minions except Demons.
            Reg(111178, "GDB_126", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(x => !x.IsRace(Race.DEMON) && !x.IsDead && !x.ToBeDestroyed).ToArray())
                        m.Destroy();
                })
            });

            // [GDB_127] K'ara, the Dark Star (3, 3/3) — Spellburst: Steal 2 Health from a random enemy. (Shadow spells don't remove this.)
            Reg(111179, "GDB_127", card => card.Power = new Power
            {
                Trigger = SpellburstRules.AfterSpellKeptBy(GdbSharedRules.SchoolShadow, new CustomTask((g, c, s, t, stack) =>
                {
                    var enemies = GdbSharedRules.LivingEnemies(c);
                    if (enemies.Length == 0) return;
                    var victim = enemies[g.Random.Next(enemies.Length)];
                    GdbSharedRules.GiveEnchant(g, s, victim, "GDB_127eb");
                    if (victim.Health <= 0 && victim is Minion vm) vm.Destroy();
                    if (s is Minion me && me.Zone == c.BoardZone && !me.IsDead)
                        GdbSharedRules.GiveEnchant(g, s, me, "GDB_127e2b");
                }))
            });
            Reg(114252, "GDB_127eb", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(-2)) });
            Reg(114250, "GDB_127e2b", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) });

            // [GDB_128] Archimonde (6, 6/6) — Battlecry: Summon every Demon you played this game that didn't start in your deck.
            Reg(111301, "GDB_128", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var playedDemons = g.HistoryFacts.Query.ForeignPlays(c.Id)
                            .Where(f => f.EntityId != s.Id
                                && f.CardType == CardType.MINION && GdbSharedRules.MatchesRace(f.Races, Race.DEMON)
                                && f.DefinitionKnown)
                            .ToArray();
                        foreach (var fact in playedDemons)
                        {
                            if (c.BoardZone.IsFull) break;
                            GdbSharedRules.SummonCard(g, c, fact.Definition.ReadDefinition(), s);
                        }
                    })
                };
            });

            // ======================== WARRIOR (10) ========================

            // [GDB_226] Hostile Invader (5, 3/5) — Battlecry, Spellburst, and Deathrattle: Deal 2 damage to all other minions.
            var invade = new CustomTask((g, c, s, t, stack) =>
            {
                var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => m != s && !m.IsDead && !m.ToBeDestroyed).ToArray();
                foreach (var m in others)
                    Generic.DamageCharFunc((IPlayable)s, m, 2, false);
            });
            Reg(110896, "GDB_226", card => card.Power = new Power
            {
                PowerTask = invade,
                DeathrattleTask = invade,
                Trigger = SpellburstRules.AfterSpell(invade)
            });

            // [GDB_227] Jettison (2) — Discover a spell. Spend 2 Armor to Discover another.
            Reg(110899, "GDB_227", card =>
            {
                card.PoweredUpWhen(HasTwoArmor);
                var deliver = new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = stack.Playables?.LastOrDefault();
                    if (chosen != null && chosen.Zone == c.SetasideZone)
                        Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
                });
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/GDB_227/v1",
                        new DiscoverThenContinueTask(JettisonFirstOffers, DiscoverRealRules.PrepareDiscover),
                        deliver,
                        new DiscoverThenContinueTask(JettisonSecondOffers, DiscoverRealRules.PrepareDiscover),
                        deliver)
                };
            });

            // [GDB_228] Captain's Log (4) — Draw 2 cards. Costs (1) less for each Draenei you control.
            Reg(110902, "GDB_228", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.CountInteractable(m => m.IsRace(Race.DRAENEI))),
                PowerTask = new DrawTask(2)
            });

            // [GDB_229] Expedition Sergeant (3, 3/4) — Battlecry: The next Draenei you play immediately attacks a random enemy.
            Reg(110904, "GDB_229", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_229e", EntityType.CONTROLLER)
            });
            Reg(110905, "GDB_229e", card => card.Power = GdbSharedRules.DraeneiAfterPlayBuff((g, e, played) =>
            {
                if (played.Zone != played.Controller.BoardZone || played.IsDead || played.ToBeDestroyed) return;
                var enemies = GdbSharedRules.AttackableEnemies(played.Controller);
                if (enemies.Length > 0)
                    Generic.ForcedAttack(played.Controller, played, enemies[g.Random.Next(enemies.Length)], skipDeathPhase: false);
            }));

            // [GDB_230] Stalwart Avenger (4, 7/2) — Immune while attacking. At the end of EACH turn, swap this minion's Attack and Health.
            Reg(110910, "GDB_230", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = new SwapAttackHealthTask(EntityType.SOURCE, "GDB_230e")
                }
            });
            Reg(110936, "GDB_230e");

            // [GDB_231] Crystalline Greatmace (2, 2/2 weapon) — After your hero attacks, give all Draenei in your hand +2 Attack.
            Reg(110911, "GDB_231", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.HandZone.OfType<Minion>().Where(x => x.IsRace(Race.DRAENEI)).ToArray())
                            GdbSharedRules.GiveEnchant(g, s, m, "GDB_231e");
                    })
                }
            });
            Reg(110913, "GDB_231e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // [GDB_232] Unyielding Vindicator (4, 5/4) — Battlecry: The next Draenei you play gives your hero its Attack for that turn.
            Reg(110914, "GDB_232", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("GDB_232e", EntityType.CONTROLLER)
            });
            Reg(110915, "GDB_232e", card => card.Power = GdbSharedRules.DraeneiAfterPlayBuff((g, e, played) =>
            {
                if (played.AttackDamage > 0)
                    GdbSharedRules.GiveEnchant(g, e, played.Controller.Hero, "GDB_232e2", played.AttackDamage);
            }));
            Reg(110916, "GDB_232e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
            });

            // [GDB_233] Dwarf Planet (10) — Fill your board with random 2-Cost minions that attack random enemies.
            Reg(110917, "GDB_233", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var summoned = new List<Minion>();
                    while (!c.BoardZone.IsFull)
                    {
                        var pick = OfflineCardPools.Pick(g, RandomTwoCostMinion, c.HeroClass, 110917, PoolDestination.Summon, c);
                        var m = GdbSharedRules.SummonCard(g, c, pick, s);
                        if (m == null) break;
                        summoned.Add(m);
                    }
                    foreach (var m in summoned)
                    {
                        if (g.State == State.COMPLETE || m.Zone != c.BoardZone || m.IsDead || m.ToBeDestroyed) continue;
                        var enemies = GdbSharedRules.AttackableEnemies(c);
                        if (enemies.Length > 0)
                            Generic.ForcedAttack(c, m, enemies[g.Random.Next(enemies.Length)], skipDeathPhase: false);
                    }
                })
            });

            // [GDB_234] Spore Empress Moldara (6, 6/7) — Start of Game: Shuffle 7 Replicating Spores into your deck. Battlecry: Cast one.
            Reg(110921, "GDB_234", card =>
            {
                StartOfGameRules.Declare(card, source =>
                {
                    var c = source.Controller;
                    var spore = Cards.FromId("GDB_234t");
                    for (int i = 0; i < 7 && !c.DeckZone.IsFull; i++)
                        Generic.ShuffleIntoDeck(c, source, Entity.FromCard(c, spore, new EntityData { [GameTag.CREATOR] = source.Id }));
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spore = Entity.FromCard(c, Cards.FromId("GDB_234t"), new EntityData { [GameTag.CREATOR] = s.Id });
                        AutoPlayRules.Play(spore, s);
                    })
                };
            });
            Reg(111919, "GDB_234t", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var stored = PayloadRules.Entries(c, GdbSharedRules.SporeStoredMinionKey);
                    foreach (var entry in stored)
                    {
                        if (c.BoardZone.IsFull) break;
                        GdbSharedRules.SummonCard(g, c, entry.Card, s);
                    }
                    var fresh = OfflineCardPools.Pick(g, RandomFiveCostMinion, c.HeroClass, 111919, PoolDestination.Summon, c);
                    if (fresh == null) return;
                    GdbSharedRules.SummonCard(g, c, fresh, s);
                    PayloadRules.StoreCard(c, GdbSharedRules.SporeStoredMinionKey, fresh, 0);
                })
            });

            // [GDB_235] Exarch Akama (5, 3/6) — After this attacks, all other friendly minions can attack again (except Exarch Akama).
            Reg(110922, "GDB_235", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.BoardZone.Interactable.Where(x => x != s && x.Card.Id != "GDB_235" && !x.IsDead && !x.ToBeDestroyed).ToArray())
                        {
                            if (m.NumAttacksThisTurn > 0) m.NumAttacksThisTurn--;
                            m.IsExhausted = false;
                        }
                    })
                }
            });
        }

        private static int HealthstoneProgress(IPlayable card) => card?.Controller?.Hero?.DamageTakenThisTurn ?? 0;

        private static bool HasTwoArmor(IPlayable card) => card != null && card.Controller.Hero.Armor >= 2;

        private static Card[] NebulaOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, DiscoverEightCostMinion, c.HeroClass, 114348, PoolDestination.Summon, controller: c);

        private static Card[] JettisonFirstOffers(Game g, Controller c, IEntity source, TaskStack stack) =>
            OfflineCardPools.SampleDistinct(g, DiscoverClassSpell, c.HeroClass, 110899, PoolDestination.Hand, controller: c);

        private static Card[] JettisonSecondOffers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            if (c.Hero.Armor < 2) return Array.Empty<Card>();
            c.Hero.Armor -= 2;
            return OfflineCardPools.SampleDistinct(g, DiscoverClassSpell, c.HeroClass, 110899, PoolDestination.Hand, controller: c);
        }

        private static Card[] TriangulateOffers(Game g, Controller c, IEntity source, TaskStack stack)
        {
            Card selfCard = (source as IPlayable)?.Card ?? Cards.FromId("GDB_451");
            return c.DeckZone.OfType<Spell>()
                .Where(p => selfCard == null || !p.Card.IsSameCardAs(selfCard))
                .GroupBy(p => p.Card.Identity)
                .Select(grp => grp.First().Card)
                .OrderBy(_ => g.Random.Next())
                .Take(3)
                .ToArray();
        }
    }
}
