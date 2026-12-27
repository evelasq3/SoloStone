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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Paradise.ParadiseModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Paradise
{
    internal static class ParadiseDruidHunterCards
    {
        internal static void Apply(RegisterCard register)
        {
            // ======================== DRUID ========================

            // [VAC_506] Cruise Captain Lora (6) — Battlecry: Summon 2 random locations.
            register(105546, "VAC_506", card => SetPower(card, (g, c, s, t, k) =>
            {
                var locations = ImplementedLocations(g, c, s);
                for (int i = 0; i < 2 && !c.BoardZone.IsFull && locations.Count > 0; i++)
                {
                    var loc = Pick(g, locations);
                    if (loc != null) SummonLocation(g, c, loc, s);
                }
            }));

            // [VAC_508] Trail Mix (2) — Gain 2 Mana Crystals next turn only.
            register(105795, "VAC_508", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("VAC_508e", EntityType.CONTROLLER)
            });
            register(105796, "VAC_508e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        c.TemporaryMana += 2;
                        if (s is Enchantment e) e.Remove();
                    })
                }
            });

            // [VAC_511] Dozing Dragon (5) — Dormant for 2 turns. While Dormant, summon a 3/5 Dragon with Taunt at the end of your turn.
            register(105810, "VAC_511", card =>
            {
                card.Dormant = new DormantDefinition(2, "VAC_511e2", "VAC_511e");
                card.Power = new Power();
            });
            register(105811, "VAC_511e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Minion me && me.Zone == c.BoardZone && !c.BoardZone.IsFull)
                            Summon(g, c, Cards.FromId("VAC_511t"), me, Math.Min(me.ZonePosition + 1, c.BoardZone.SlotCount));
                    })
                }
            });
            register(108946, "VAC_511e2", card => card.Power = new Power());
            register(108947, "VAC_511t");

            // [VAC_517] Hiking Trail (3, Location) — Discover a Taunt minion. After you gain Armor, reopen this.
            register(105891, "VAC_517", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = StateTaskList.Suspendable("wild/VAC_517/v1",
                        new DiscoverThenContinueTask((g, c, s, k) =>
                            DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.MINION && x[GameTag.TAUNT] > 0),
                            DiscoverRealRules.PrepareDiscover),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen != null) AddToHand(c, s, chosen.Card);
                        }))
                },
                Trigger = ReopenLocationTrigger(TriggerType.ARMOR)
            });

            // [VAC_518] Tortollan Traveler (3) — Taunt. Deathrattle: Draw another Taunt minion. Reduce its Cost by (2).
            register(105892, "VAC_518", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var drawn = DrawOne(g, c, p => p is Minion m && m.HasTaunt && !p.Card.IsSameCardAs(s.Card));
                    if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "VAC_518e");
                })
            });
            register(111933, "VAC_518e", card => Enchant(card, Effects.ReduceCost(2)));

            // [VAC_907] Sleep Under the Stars (8) — Choose Thrice - Draw 2 cards; Gain 5 Armor; Refresh 3 Mana Crystals.
            register(105813, "VAC_907", card =>
            {
                var choice = StateTaskList.Suspendable("wild/VAC_907/choice/v1",
                    new DiscoverThenContinueTask("VAC_907t1", "VAC_907t2", "VAC_907t3"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var picked = k.Playables?.LastOrDefault()?.Card.Id;
                        if (picked == "VAC_907t1") new DrawTask(2).Process(g, c, s, null, k);
                        else if (picked == "VAC_907t2") new ArmorTask(5).Process(g, c, s, null, k);
                        else if (picked == "VAC_907t3") c.UsedMana = Math.Max(0, c.UsedMana - 3);
                    }));
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/VAC_907/v1", choice, choice, choice)
                };
            });
            register(111996, "VAC_907t1", card => card.Power = new Power { PowerTask = new DrawTask(2) });
            register(111997, "VAC_907t2", card => card.Power = new Power { PowerTask = new ArmorTask(5) });
            register(111998, "VAC_907t3", card => SetPower(card, (g, c, s, t, k) => c.UsedMana = Math.Max(0, c.UsedMana - 3)));

            // [VAC_948] Hydration Station (8) — Resurrect three of your different highest Cost Taunt minions.
            register(107856, "VAC_948", card =>
            {
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, (g, c, s, t, k) =>
                {
                    var dead = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                        .Where(f => f.Definition.ReadDefinition()[GameTag.TAUNT] > 0)
                        .GroupBy(f => f.Definition.ReadDefinition().Identity)
                        .Select(gr => gr.First())
                        .OrderByDescending(f => f.Definition.ReadDefinition().Cost)
                        .ToList();
                    var groupedByCost = dead.GroupBy(f => f.Definition.ReadDefinition().Cost)
                        .OrderByDescending(gr => gr.Key);
                    int summoned = 0;
                    foreach (var tier in groupedByCost)
                    {
                        foreach (var death in Sample(g, tier, 3 - summoned))
                        {
                            if (c.BoardZone.IsFull || summoned >= 3) break;
                            ComplexTask.SummonRecordedDeath(c, s, death);
                            summoned++;
                        }
                        if (summoned >= 3 || c.BoardZone.IsFull) break;
                    }
                });
            });

            // [VAC_949] New Heights (3) — Increase your maximum Mana by 3 and gain an empty Mana Crystal.
            register(107891, "VAC_949", card => SetPower(card, (g, c, s, t, k) =>
            {
                int curMax = c[GameTag.MAXRESOURCES] > 0 ? c[GameTag.MAXRESOURCES] : Controller.MaxResources;
                c[GameTag.MAXRESOURCES] = Math.Min(99, curMax + 3);
                Generic.ChangeManaCrystal(c, 1, false);
            }));

            // [VAC_950] Bouldering Buddy (7) — Rush, Taunt. Costs (1) if you have at least 10 Mana Crystals.
            register(107892, "VAC_950", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET, new SelfCondition(p => p.Controller.BaseMana >= 10))
            });

            // [WORK_024] Handle with Bear (2) — Get two 3/3 Bears with Taunt. Each turn they are in your hand, they gain +1/+1.
            register(110786, "WORK_024", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Repeat(new AddCardTo("WORK_024t", EntityType.HAND), 2)
            });
            register(110787, "WORK_024t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, k) => Buff(g, s, s, "WORK_024te", 1, 1))
                }
            });
            register(110788, "WORK_024te", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [WORK_025] Number Cruncher (4) — Rush, Taunt. Choose Thrice - Gain +2 Attack; or +2 Health.
            register(110789, "WORK_025", card =>
            {
                var choice = StateTaskList.Suspendable("wild/WORK_025/choice/v1",
                    new DiscoverThenContinueTask("WORK_025a", "WORK_025b"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var picked = k.Playables?.LastOrDefault()?.Card.Id;
                        if (picked == "WORK_025a") Buff(g, s, s, "WORK_025ae");
                        else if (picked == "WORK_025b") Buff(g, s, s, "WORK_025be");
                    }));
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/WORK_025/v1", choice, choice, choice)
                };
            });
            register(110790, "WORK_025a", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("WORK_025ae", EntityType.TARGET) });
            register(110791, "WORK_025ae", card => Enchant(card, Effects.Attack_N(2)));
            register(110792, "WORK_025b", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("WORK_025be", EntityType.TARGET) });
            register(110793, "WORK_025be", card => Enchant(card, Effects.Health_N(2)));

            // [WORK_050] Un'Goro Brochure (4) <-> [WORK_050t] Dalaran Brochure (4) (Flips each turn.)
            register(110882, "WORK_050", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = DrawOne(g, c, p => p is Minion);
                        if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "WORK_050e");
                    }
                }),
                Trigger = BrochureFlipTrigger("WORK_050t")
            });
            register(112388, "WORK_050e", card => Enchant(card, Effects.AttackHealth_N(2)));
            register(112389, "WORK_050t", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = DrawOne(g, c, p => p is Spell);
                        if (drawn != null && drawn.Zone == c.HandZone) GiveCostLess(g, s, drawn, 1);
                    }
                }),
                Trigger = BrochureFlipTrigger("WORK_050")
            });

            // ======================== HUNTER ========================

            // [VAC_407] Chatty Macaw (3) — Battlecry: Repeat the last spell you cast at an enemy (at a random enemy if possible).
            register(106571, "VAC_407", card => SetPower(card, (g, c, s, t, k) =>
            {
                var last = c.PlayHistory.LastOrDefault(h =>
                    h.SourceCard?.Type == CardType.SPELL && h.TargetController == c.Opponent.PlayerId && h.TargetCard != null);
                if (last.SourceCard != null) RepeatCard(g, c, s, last.SourceCard, preferEnemies: true);
            }));

            // [VAC_408] Birdwatching (2) — Discover a minion from your deck. Give all copies of it +2/+1 (wherever they are).
            register(106574, "VAC_408", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/VAC_408/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.Select, markDiscover: true),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        var pickedCard = chosen.Card;
                        if (chosen.Zone == c.DeckZone) Generic.Draw(c, chosen);
                        foreach (var copy in c.HandZone.Concat(c.DeckZone)
                            .Concat(c.BoardZone.Interactable.Cast<IPlayable>())
                            .Where(p => p.Card.IsSameCardAs(pickedCard)).ToArray())
                            Buff(g, s, copy, "VAC_408e");
                    }))
            });
            register(114951, "VAC_408e", card => Enchant(card, Effects.Attack_N(2), Effects.Health_N(1)));

            // [VAC_409] Parrot Sanctuary (2, Location) — Your next Battlecry minion costs (1) less. After you play a Battlecry minion, reopen this.
            register(106576, "VAC_409", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new AddEnchantmentTask("VAC_409e", EntityType.CONTROLLER)
                },
                Trigger = ReopenLocationTrigger(TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY,
                    new SelfCondition(p => p.Card[GameTag.BATTLECRY] > 0))
            });
            register(114950, "VAC_409e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.BATTLECRY] > 0)
                },
                Trigger = new Trigger(TriggerType.PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.BATTLECRY] > 0),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // [VAC_410] Furious Fowls (6) — Choose an enemy. Summon two 3/3 Birds with Immune while attacking to attack it.
            register(106585, "VAC_410", card =>
            {
                TargetEnemy(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not ICharacter target) return;
                    var birds = new List<Minion>();
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var m = Summon(g, c, Cards.FromId("VAC_410t"), s);
                        if (m != null) birds.Add(m);
                    }
                    foreach (var bird in birds)
                    {
                        if (target.IsDead || target.ToBeDestroyed) break;
                        ForceAttack(bird, target);
                        g.DeathProcessingAndAuraUpdate();
                    }
                });
            });
            register(107903, "VAC_410t", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1))
            });

            // [VAC_412] Catch of the Day (1) — Rush. Battlecry: Summon a 2/1 Worm for your opponent.
            register(106636, "VAC_412", card => SetPower(card, (g, c, s, t, k) =>
                Summon(g, c.Opponent, Cards.FromId("VAC_412t"), s)));
            register(109325, "VAC_412t");

            // [VAC_415] Sasquawk (7) — Battlecry: Repeat each card you played last turn (owner-relative turn window).
            register(106671, "VAC_415", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    var q = g.HistoryFacts.Query;
                    if (q.TurnsTaken(c.Id) < 2) return;
                    var lastTurn = q.OwnerTurnWindow(c.Id, turnsAgo: 1);
                    var played = q.Plays(lastTurn)
                        .Where(f => f.ControllerId == c.Id && f.DefinitionKnown && f.CardType != CardType.HERO_POWER)
                        .Select(f => f.Definition.Materialize())
                        .ToList();
                    foreach (var replayed in Sample(g, played, played.Count))
                        RepeatCard(g, c, s, replayed);
                });
            });

            // [VAC_416] Death Roll (5) — Destroy an enemy minion. Deal damage equal to its Attack randomly split among all enemies.
            register(106679, "VAC_416", card =>
            {
                TargetEnemyMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion victim) return;
                    int atk = Math.Max(0, victim.AttackDamage);
                    victim.Destroy();
                    g.DeathProcessingAndAuraUpdate();
                    if (atk > 0) RandomEnemyHits(g, c, s, atk, 1, true);
                });
            });

            // [VAC_960] Trusty Fishing Rod (3, Weapon) — After your hero attacks, summon a 1-Cost minion from your deck.
            register(109323, "VAC_960", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                        SummonFromDeck(g, c, s, p => p.Cost == 1))
                }
            });

            // [VAC_961] Pet Parrot (2) — Battlecry: Repeat the last 1-Cost card you played.
            register(109326, "VAC_961", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    var last = g.HistoryFacts.Query.Plays()
                        .Where(f => f.ControllerId == c.Id && f.EntityId != s.Id && f.PaidCost == 1 && f.DefinitionKnown)
                        .LastOrDefault();
                    if (last != null) RepeatCard(g, c, s, last.Definition.Materialize());
                });
            });

            // [WORK_018] Workhorse (3) — Deathrattle: Summon two 2/1 Ponies.
            register(110772, "WORK_018", card => card.Power = new Power { DeathrattleTask = new SummonTask("WORK_018t", 2) });
            register(112395, "WORK_018t");

            // [WORK_019] Cash Cow (5) — Taunt. Whenever this takes damage, get a Coin.
            register(110775, "WORK_019", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new AddCardTo("GAME_005", EntityType.HAND)
                }
            });

            // [WORK_020] Monkey Business (4) — Add 8 Bananas to your hand. Any that can't fit are randomly fed to friendly minions in play.
            register(110776, "WORK_020", card => SetPower(card, (g, c, s, t, k) =>
            {
                var banana = Cards.FromId("EX1_014t");
                for (int i = 0; i < 8; i++)
                {
                    if (!c.HandZone.IsFull)
                    {
                        AddToHand(c, s, banana);
                        continue;
                    }
                    var ally = Pick(g, c.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
                    if (ally != null) Buff(g, s, ally, "EX1_014te");
                }
            }));
        }
    }
}
