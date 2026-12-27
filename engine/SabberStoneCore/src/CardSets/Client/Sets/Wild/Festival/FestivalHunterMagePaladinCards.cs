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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Festival.FestivalHelpers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Festival
{
    internal static class FestivalHunterMagePaladinCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbf, string id, Action<Card> cfg = null) => Register(register, dbf, id, cfg);

            // =========================== HUNTER (12) ===========================

            // ETC_028 Harmonica Soloist (3, 4/2): Battlecry: If you control no other minions, Discover and cast a Secret.
            R(87642, "ETC_028", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/ETC_028/v1",
                        DiscoverOf(SecretOffersIfSoloist),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            if (k?.Playables == null || k.Playables.Count == 0) return;
                            var picked = k.Playables[k.Playables.Count - 1];
                            k.Playables = Array.Empty<IPlayable>();
                            if (picked is Spell secret && c.SecretZone.CanPlay(secret))
                            {
                                if (secret.Zone == c.SetasideZone) c.SetasideZone.Remove(secret);
                                AutoPlayRules.Play(secret, s);
                            }
                        }))
                };
            });

            // ETC_201 Bunch of Bananas (1) -> ETC_201t -> ETC_201t2
            foreach (var (dbf, id, nextId) in new[] { (96996, "ETC_201", "ETC_201t"), (97434, "ETC_201t", "ETC_201t2"), (97435, "ETC_201t2", (string)null) })
            {
                string after = nextId;
                R(dbf, id, card =>
                {
                    Target(card);
                    SetPower(card, (g, c, s, t, k) =>
                    {
                        if (t is Minion m) Buff(g, s, m, "ETC_201e");
                        if (after != null) AddToHand(c, Cards.FromId(after), s);
                    });
                });
            }
            R(97433, "ETC_201e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_207 Barrel of Monkeys (2) -> ETC_207t -> ETC_207t2 (summons CS2_127 Silverback Patriarch 1/4 Taunt)
            foreach (var (dbf, id, nextId) in new[] { (97362, "ETC_207", "ETC_207t"), (97440, "ETC_207t", "ETC_207t2"), (97441, "ETC_207t2", (string)null) })
            {
                string after = nextId;
                R(dbf, id, card => SetPower(card, (g, c, s, t, k) =>
                {
                    Summon(g, c, Cards.FromId("CS2_127"), s);
                    if (after != null) AddToHand(c, Cards.FromId(after), s);
                }));
            }

            // ETC_208 Stranglethorn Heart (8): Tradeable. Resurrect all friendly Beasts that cost (5) or more.
            R(97363, "ETC_208", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    var deadBeasts = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                        .Where(f => { var d = f.Definition.ReadDefinition(); return d != null && d.IsRace(Race.BEAST) && d.Cost >= 5; }).ToArray();
                    foreach (var death in deadBeasts)
                    {
                        if (c.BoardZone.IsFull) break;
                        ComplexTask.SummonRecordedDeath(c, s, death);
                    }
                });
            });

            // ETC_831 Thornmantle Musician (1, 1/3 Quilboar): Finale: The next Beast you summon gets +1/+1.
            R(91494, "ETC_831", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s)) Buff(g, s, c, "ETC_831e");
                });
            });
            R(91501, "ETC_831e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment e || t is not Minion beast) return;
                        Buff(g, e.Creator ?? (IEntity)c.Hero, beast, "ETC_831e1");
                        e.Remove();
                    })
                }
            });
            R(93891, "ETC_831e1", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_832 Jungle Jammer (4, 4/2 Weapon): Deathrattle: Summon a random @-Cost Beast. (Cast spells while equipped to improve!)
            R(91495, "ETC_832", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int cost = Math.Max(1, Num1(s));
                    var beast = RandomPoolCard(g, c, PoolDestination.Summon, s, x => x.Type == CardType.MINION && x.Cost == cost && x.IsRace(Race.BEAST));
                    if (beast != null) Summon(g, c, beast, s);
                })
            });

            // ETC_833 Arrow Smith (2, 2/3 Naga): After you cast a spell, deal 1 damage to the lowest Health enemy.
            R(91496, "ETC_833", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var enemies = Enemies(c);
                        if (enemies.Length == 0) return;
                        int minHp = enemies.Min(e => e.Health);
                        var lowest = enemies.Where(e => e.Health == minHp).ToArray();
                        lowest[g.Random.Next(lowest.Length)].TakeDamage((IPlayable)s, 1);
                    })
                }
            });

            // ETC_836 Mister Mukla (6, 10/10 Beast): Rush. Battlecry: Fill your opponent's hand with Bananas.
            R(91498, "ETC_836", card => SetPower(card, (g, c, s, t, k) =>
            {
                var banana = Cards.FromId("EX1_014t");
                while (!c.Opponent.HandZone.IsFull) AddToHand(c.Opponent, banana, s);
            }));

            // ETC_838 Big Dreams (5): Summon the highest Cost Beast from your hand. It goes Dormant for 2 turns.
            R(92296, "ETC_838", card => SetPower(card, (g, c, s, t, k) =>
            {
                var beasts = c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0 || c.BoardZone.IsFull) return;
                int maxCost = beasts.Max(m => m.Cost);
                var top = beasts.Where(m => m.Cost == maxCost).ToArray();
                var chosen = top[g.Random.Next(top.Length)];
                c.HandZone.Remove(chosen);
                Generic.SummonBlock(g, chosen, -1, s);
                if (chosen.Zone == c.BoardZone) DormantRules.Make(chosen, 2, "ETC_838e2", s);
            }));
            R(95095, "ETC_838e2", card => Enchant(card));

            // ETC_840 Banjosaur (10, 5/6 Beast): Rush. Whenever this attacks, draw a Beast and gain its stats.
            R(92328, "ETC_840", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (DrawWhere(g, c, p => p is Minion && p.Card.IsRace(Race.BEAST)) is Minion beast && s is Minion me)
                            Buff(g, me, me, "ETC_840e", beast.AttackDamage, beast.Health);
                    })
                }
            });
            R(94027, "ETC_840e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // JAM_003 Hidden Meaning (2, Secret): When your opponent ends their turn with no Mana, summon a random 3-Cost minion.
            R(96618, "JAM_003", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller.Opponent && p.Controller.Opponent.RemainingMana == 0),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                    {
                        var m = RandomPoolCard(g, c, PoolDestination.Summon, s, x => x.Type == CardType.MINION && x.Cost == 3);
                        if (m != null) Summon(g, c, m, s);
                    }))
                }
            });

            // JAM_004 Hollow Hound (6, 3/4 Undead/Beast): Lifesteal, Rush. Also damages minions next to whomever this attacks.
            R(94735, "JAM_004", card => card.Tags[CombatRules.Cleave] = 1);

            // =========================== MAGE (13) ===========================

            // ETC_029 Keyboard Soloist (4, 2/4 Naga): Battlecry: If you control no other minions, summon two 1/2 Amps with Spell Damage +1.
            R(87648, "ETC_029", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!Soloist(c, s)) return;
                    for (int i = 0; i < 2; i++) Summon(g, c, Cards.FromId("ETC_029t"), s);
                });
            });
            R(87653, "ETC_029t");

            // ETC_205 Volume Up (4): Draw 3 spells. Finale: Discover a copy of one.
            R(97360, "ETC_205", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_205/v1",
                        new CustomTask((g, c, s, t, k) =>
                        {
                            for (int i = 0; i < 3; i++)
                                if (DrawWhere(g, c, p => p is Spell) is IPlayable drawn)
                                    PayloadRules.Store(s, 1, drawn);
                        }),
                        DiscoverOf(VolumeUpOffersIfFinale),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            if (k?.Playables != null && k.Playables.Count > 0 && !c.HandZone.IsFull)
                            {
                                var picked = k.Playables[k.Playables.Count - 1];
                                k.Playables = Array.Empty<IPlayable>();
                                var stored = PayloadRules.Entries(s, 1)
                                    .FirstOrDefault(e => e.Card.Identity == picked.Card.Identity);
                                if (stored != null)
                                    Generic.Copy(c, s, stored, Zone.HAND, preserveCapturedState: true);
                                else
                                    DeliverPickedToHand(c, new TaskStack { Playables = new[] { picked } });
                            }
                            PayloadRules.Clear(s);
                        }))
                };
            });

            // ETC_206 Infinitize the Maxitude (2): Discover a spell. Reduce its Cost by (1). Finale: Return this to your hand at end of turn.
            R(97361, "ETC_206", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_206/v1",
                        DiscoverOf(MageDiscoverSpellOffers),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var picked = DeliverPickedToHand(c, k);
                            if (picked != null) Buff(g, s, picked, "ETC_206e2");
                            if (FinaleRules.IsActive(s)) Buff(g, s, c, "ETC_206e");
                        }))
                };
            });
            R(97845, "ETC_206e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        AddToHand(c, Cards.FromId("ETC_206"), s);
                        if (s is Enchantment e) e.Remove();
                    })
                }
            });
            R(104589, "ETC_206e2", card => Enchant(card, Effects.ReduceCost(1)));

            // ETC_395 DJ Manastorm (9, 8/8): Battlecry: Set the Cost of spells in your hand to (0). After you cast one, the others cost (1) more.
            R(96992, "ETC_395", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var spell in c.HandZone.Where(p => p is Spell).ToArray())
                {
                    spell[FestivalHandRules.ManastormGroup] = s.Id;
                    Buff(g, s, spell, "ETC_395e");
                }
            }));
            R(96993, "ETC_395e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetCost(0)),
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Enchantment e || e.Target is not IPlayable mine || mine.Zone != c.HandZone) return;
                        if (g.CurrentEventData?.EventSource is not IPlayable cast || cast.Id == mine.Id) return;
                        int grp = mine[FestivalHandRules.ManastormGroup];
                        if (grp == 0 || cast[FestivalHandRules.ManastormGroup] != grp) return;
                        Buff(g, e.Creator ?? (IEntity)c.Hero, mine, "ETC_395e2");
                    })
                }
            });
            R(103121, "ETC_395e2", card => Enchant(card, Effects.AddCost(1)));

            // ETC_521 Cosmic Keyboard (2, 0/3 Weapon): After you cast a spell, summon an Elemental with stats equal to its Cost. Lose 1 Durability.
            R(90368, "ETC_521", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventSource is not IPlayable cast) return;
                        int stat = PlayedCost(cast);
                        SummonWithStats(g, c, Cards.FromId("ETC_521t"), stat, stat, s, allowZeroHealth: true);
                        LoseDurability(s);
                    })
                }
            });
            R(90542, "ETC_521t");

            // ETC_528 Lightshow (3): Shoot @ beams at enemies that each deal $2 damage. Your future Lightshows shoot one more beam.
            R(90534, "ETC_528", card => SetPower(card, (g, c, s, t, k) =>
            {
                int baseBeams = Math.Max(2, ((IPlayable)s).Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                int beams = baseBeams + c[FestivalHandRules.LightshowsCast];
                for (int i = 0; i < beams; i++)
                {
                    var enemies = Enemies(c);
                    if (enemies.Length == 0) break;
                    var target = enemies[g.Random.Next(enemies.Length)];
                    new DamageTask(2, EntityType.TARGET, true).Process(g, c, s, target, k);
                    g.DeathProcessingAndAuraUpdate();
                }
                c[FestivalHandRules.LightshowsCast] += 1;
                foreach (var other in c.HandZone.Concat(c.DeckZone).Where(p => p.Card.Id == "ETC_528").ToArray())
                    other[GameTag.TAG_SCRIPT_DATA_NUM_1] = baseBeams + c[FestivalHandRules.LightshowsCast];
            }));

            // ETC_532 Rewind (2): Discover a copy of another spell you've cast this game.
            R(90592, "ETC_532", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_532/v1",
                        DiscoverOf(RewindOffers),
                        new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
                };
            });

            // ETC_534 Holotechnician (3, 3/4): After ANY minion takes exactly 1 damage, destroy it.
            R(90671, "ETC_534", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber == 1),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m && Alive(m)) m.Destroy();
                    })
                }
            });

            // ETC_535 Synthesize (1): Add a random 1, 2, and 3-Cost Elemental to your hand.
            R(90738, "ETC_535", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (int cost in new[] { 1, 2, 3 })
                {
                    var elem = RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.MINION && x.Cost == cost && x.IsRace(Race.ELEMENTAL));
                    if (elem != null) AddToHand(c, elem, s);
                }
            }));

            // ETC_536 Audio Splitter (2, 3/2 Mech): Deathrattle: Copy the highest Cost spell in your hand.
            R(90856, "ETC_536", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                if (c.HandZone.IsFull) return;
                var spells = c.HandZone.Where(p => p is Spell).ToArray();
                if (spells.Length == 0) return;
                int max = spells.Max(p => p.Cost);
                var top = spells.Where(p => p.Cost == max).ToArray();
                Generic.Copy(c, s, top[g.Random.Next(top.Length)], Zone.HAND);
            }));

            // JAM_000 Remixed Dispense-o-bot (3, 3/3 Mech) + t, t2, t3, t4
            R(94727, "JAM_000");
            R(94728, "JAM_000t", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                    if (RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.SPELL && x[SpellSchoolTag] == SchoolFrost) is Card sp)
                        AddToHand(c, sp, s);
            }));
            R(94729, "JAM_000t2", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                    if (RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.MINION && x.IsRace(Race.MECHANICAL)) is Card m)
                        AddToHand(c, m, s);
            }));
            R(94730, "JAM_000t3", card => SetPower(card, (g, c, s, t, k) =>
            {
                var coin = Cards.FromId("GAME_005");
                for (int i = 0; i < 2; i++) AddToHand(c, coin, s);
            }));
            R(94732, "JAM_000t4", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                    if (RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.SPELL && x[GameTag.SECRET] > 0 && CardClassRules.IsClassCard(x, CardClass.MAGE)) is Card sec)
                        AddToHand(c, sec, s);
            }));
            FestivalHandRules.RegisterRemixed("JAM_000", "JAM_000t", "JAM_000t2", "JAM_000t3", "JAM_000t4");

            // JAM_001 Costumed Singer (1, 1/1): At the end of your turn, draw a Secret.
            R(95336, "JAM_001", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) => DrawWhere(g, c, p => p is Spell sp && sp.IsSecret))
                }
            });

            // JAM_002 Star Power (5): Deal $5 damage to a random enemy minion. Repeat this with 1 less damage.
            R(96627, "JAM_002", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int dmg = 5; dmg > 0; dmg--)
                {
                    var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
                    if (enemies.Length == 0) break;
                    new DamageTask(dmg, EntityType.TARGET, true).Process(g, c, s, enemies[g.Random.Next(enemies.Length)], k);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));

            // =========================== PALADIN (12) ===========================

            // ETC_317 Disco Maul (3, 3/2 Weapon): Deathrattle: Give a random friendly minion +@/+@. (Play minions while equipped to improve!)
            R(90688, "ETC_317", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.PLAY_MINION, TriggerSource.FRIENDLY),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int stat = Math.Max(1, Num1(s));
                    if (RandomFriendly(g, c) is Minion m) Buff(g, s, m, "ETC_317e", stat, stat);
                })
            });
            R(97303, "ETC_317e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // ETC_318 Boogie Down (3): Summon two 1-Cost minions from your deck. Finale: Summon another.
            R(90689, "ETC_318", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    int n = FinaleRules.IsActive(s) ? 3 : 2;
                    for (int i = 0; i < n; i++) SummonFromDeck(g, c, s, p => p.Cost == 1);
                });
            });

            // ETC_320 Spotlight (2): Tradeable. Convert a friendly Divine Shield into a 5/5 Elemental.
            R(90694, "ETC_320", card =>
            {
                Target(card, friendly: true, anyCharacter: true);
                card.SourceTargetingPredicate += (s, t) => t is Character ch && ch.HasDivineShield;
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Character ch || !ch.HasDivineShield) return;
                    ch.HasDivineShield = false;
                    Summon(g, c, Cards.FromId("ETC_320t"), s);
                });
            });
            R(94029, "ETC_320t");

            // ETC_321 Annoy-o-Troupe (9, 3/6 Mech): Taunt, Divine Shield. Deathrattle: Summon three 1/2 Mechs with Taunt and Divine Shield.
            R(90695, "ETC_321", card => card.Power = new Power
            {
                DeathrattleTask = new SummonTask("CORE_GVG_085", 3, SummonSide.DEATHRATTLE)
            });

            // ETC_324 Jitterbug (4, 4/3 Beast): Divine Shield. After a friendly character loses Divine Shield, draw a card.
            R(90698, "ETC_324", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DrawTask()
                }
            });

            // ETC_328 Lead Dancer (6, 4/2): Deathrattle: Summon a minion from your deck with less Attack than this minion.
            R(90941, "ETC_328", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                int atk = s is Minion me ? me.AttackDamage : 0;
                SummonFromDeck(g, c, s, p => p is Minion m && m.AttackDamage < atk);
            }));

            // ETC_329 Kangor, Dancing King (5, 3/3): Lifesteal. Deathrattle: Swap this with a minion from your hand and give it Lifesteal.
            R(90944, "ETC_329", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                var hand = c.HandZone.OfType<Minion>().ToArray();
                if (hand.Length == 0 || c.BoardZone.IsFull || s is not Minion kangor) return;
                var swap = hand[g.Random.Next(hand.Length)];
                c.HandZone.Remove(swap);
                AddToHand(c, kangor.Card, kangor);
                Generic.SummonBlock(g, swap, -1, kangor);
                if (swap.Zone == c.BoardZone) swap[GameTag.LIFESTEAL] = 1;
            }));

            // ETC_330 Starlight Groove (3): Give your hero Divine Shield. For the rest of the game, playing a Holy spell refreshes it.
            R(90945, "ETC_330", card => SetPower(card, (g, c, s, t, k) =>
            {
                c.Hero.HasDivineShield = true;
                if (c.AppliedEnchantments?.Any(e => e.Card.Id == "ETC_330e1") != true)
                    Buff(g, s, c, "ETC_330e1");
            }));
            R(94755, "ETC_330e1", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[SpellSchoolTag] == SchoolHoly),
                    SingleTask = new CustomTask((g, c, s, t, k) => c.Hero.HasDivineShield = true)
                }
            });

            // ETC_337 Funkfin (3, 2/2 Murloc): Divine Shield. Your minions with Divine Shield have +2 Attack.
            R(91066, "ETC_337", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD, "ETC_337e")
                {
                    Condition = new SelfCondition(p => p is Minion m && m.HasDivineShield),
                    Restless = true
                }
            });
            R(97128, "ETC_337e", card => Enchant(card, Effects.Attack_N(2)));

            // ETC_506 Harmonic Disco / ETC_506t Dissonant Disco (5): Discover a 5-Cost minion, summon with +1/+1 <-> 1-Cost with +5/+5.
            R(88580, "ETC_506", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/ETC_506/v1",
                    DiscoverOf(Disco5Offers),
                    new CustomTask((g, c, s, t, k) => SummonPickedWithBuff(g, c, s, k, "ETC_506e")))
            });
            R(88557, "ETC_506e", card => Enchant(card, Effects.AttackHealth_N(1)));
            R(88555, "ETC_506t", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/ETC_506t/v1",
                    DiscoverOf(Disco1Offers),
                    new CustomTask((g, c, s, t, k) => SummonPickedWithBuff(g, c, s, k, "ETC_506te")))
            });
            R(88581, "ETC_506te", card => Enchant(card, Effects.AttackHealth_N(5)));
            FestivalHandRules.RegisterHarmonicPair("ETC_506", "ETC_506t");

            // JAM_009 Dance Floor (2, Location): Give your minions Rush.
            R(98411, "JAM_009", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, k) => BuffAll(g, s, c.BoardZone.Interactable.Where(Alive), "JAM_009e"))
                }
            });
            R(101583, "JAM_009e", card => Enchant(card, Effects.Rush));

            // JAM_010 Jukebox Totem (2, 0/4 Totem): At the end of your turn, summon a 1/1 Silver Hand Recruit.
            R(95345, "JAM_010", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new SummonTask("CS2_101t", SummonSide.RIGHT) }
            });
        }

        private static Card[] SecretOffersIfSoloist(Game g, Controller c, IEntity s, TaskStack k) =>
            Soloist(c, s)
                ? DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL && x[GameTag.SECRET] > 0)
                : Array.Empty<Card>();

        private static Card[] VolumeUpOffersIfFinale(Game g, Controller c, IEntity s, TaskStack k)
        {
            if (!FinaleRules.IsActive(s))
                return Array.Empty<Card>();
            var entries = PayloadRules.Entries(s, 1);
            if (entries.Length == 0) return Array.Empty<Card>();
            return Sample(g, entries.Select(e => e.Card), 3);
        }

        private static Card[] MageDiscoverSpellOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL);

        private static Card[] RewindOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var castSpells = g.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == c.Id
                    && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed
                    && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition())
                .Where(d => d != null && d.Type == CardType.SPELL && d.Identity != s.Card.Identity);
            return Sample(g, castSpells, 3);
        }

        private static Card[] Disco5Offers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.MINION && x.Cost == 5, dest: PoolDestination.Summon);

        private static Card[] Disco1Offers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.MINION && x.Cost == 1, dest: PoolDestination.Summon);

        private static void SummonPickedWithBuff(Game g, Controller c, IEntity s, TaskStack k, string enchantId)
        {
            if (k?.Playables == null || k.Playables.Count == 0) return;
            var picked = k.Playables[k.Playables.Count - 1];
            k.Playables = Array.Empty<IPlayable>();
            if (picked is not Minion m || c.BoardZone.IsFull) return;
            if (m.Zone == c.SetasideZone) c.SetasideZone.Remove(m);
            else if (m.Zone != null) Generic.RemoveFromZone(m.Controller, m);
            Generic.SummonBlock(g, m, -1, s);
            if (m.Zone == c.BoardZone) Buff(g, s, m, enchantId);
        }
    }
}
