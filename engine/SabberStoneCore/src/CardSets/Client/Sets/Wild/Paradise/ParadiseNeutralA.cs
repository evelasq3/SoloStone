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
    internal static class ParadiseNeutralA
    {
        internal static void Apply(RegisterCard register)
        {
            // [VAC_304] Tidepool Pupil (2) — Battlecry: If you've cast 3 spells while holding this, Discover one of them.
            register(106306, "VAC_304", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(TidepoolReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/VAC_304/v1",
                        new DiscoverThenContinueTask(TidepoolOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen != null) AddToHand(c, s, chosen.Card);
                        }))
                };
            });

            // [VAC_321] Incindius (7) — At the end of your turn, upgrade your Eruptions. Battlecry: Shuffle 5 of them into your deck.
            register(106301, "VAC_321", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var eruption = Cards.FromId("VAC_321t");
                        for (int i = 0; i < 5; i++)
                        {
                            var e = Entity.FromCard(c, eruption, new EntityData
                            {
                                [GameTag.CREATOR] = s.Id,
                                [GameTag.DISPLAYED_CREATOR] = s.Id,
                                [GameTag.TAG_SCRIPT_DATA_NUM_1] = 1
                            });
                            Generic.ShuffleIntoDeck(c, s, e);
                        }
                    }),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            foreach (var p in c.HandZone.Concat(c.DeckZone).Where(p => p.Card.Id == "VAC_321t").ToArray())
                            {
                                int cur = p[GameTag.TAG_SCRIPT_DATA_NUM_1];
                                p[GameTag.TAG_SCRIPT_DATA_NUM_1] = (cur <= 0 ? 1 : cur) + 1;
                            }
                        })
                    }
                };
            });
            register(106364, "VAC_321t", card =>
            {
                var body = new CustomTask((g, c, s, t, k) =>
                {
                    int dmg = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    new DamageTask(dmg, EntityType.ENEMIES, true).Process(g, c, s, t, k);
                });
                card.Power = new Power
                {
                    PowerTask = body,
                    TopdeckTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var spell = (Spell)s;
                        new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                            new TaskStack { Playables = new List<IPlayable> { spell } });
                        g.CheckDeadHeroes();
                        if (g.State != State.COMPLETE) Generic.Draw(c);
                    })
                };
            });

            // [VAC_327] Cryopractor (3) — Battlecry: Give a minion +3/+3 and Freeze it.
            register(106529, "VAC_327", card =>
            {
                BattlecryMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("VAC_327e", EntityType.TARGET),
                        ComplexTask.Freeze(EntityType.TARGET))
                };
            });
            register(108339, "VAC_327e", card => Enchant(card, Effects.AttackHealth_N(3)));

            // [VAC_406] Sleepy Resident (4) — Taunt. Deathrattle: ALL other minions fall asleep.
            register(106542, "VAC_406", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m != s && !m.IsDead && !m.ToBeDestroyed).ToArray())
                        {
                            bool awake = !m.IsExhausted && m.Controller == g.CurrentPlayer;
                            if (m.Controller == g.CurrentPlayer && !m.HasCharge)
                            {
                                if (m.IsRush && m.NumAttacksThisTurn == 0)
                                {
                                    m.AttackableByRush = true;
                                    g.RushMinions.Add(m.Id);
                                }
                                else
                                {
                                    m.IsExhausted = true;
                                }
                            }
                            if (awake && (m.IsExhausted || m.AttackableByRush))
                                Buff(g, s, m, "VAC_406e");
                        }
                    })
                };
            });
            register(114000, "VAC_406e", card => OneTurnEnchant(card));

            // [VAC_421] Snoozin' Zookeeper (7) — Battlecry: Summon an 8/8 Beast for your opponent. It attacks all of their minions.
            register(106720, "VAC_421", card => SetPower(card, (g, c, s, t, k) =>
            {
                var beast = Summon(g, c.Opponent, Cards.FromId("VAC_421t"), s);
                if (beast == null) return;
                foreach (var m in c.Opponent.BoardZone.Interactable.Where(m => m != beast).ToArray())
                {
                    if (beast.IsDead || beast.ToBeDestroyed || beast.Zone != c.Opponent.BoardZone) break;
                    if (m.IsDead || m.ToBeDestroyed || m.Zone != c.Opponent.BoardZone) continue;
                    ForceAttack(beast, m);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));
            register(106721, "VAC_421t");

            // [VAC_430] Bloodsail Recruiter (2) — Battlecry: Discover a Pirate.
            register(107799, "VAC_430", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/VAC_430/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        DiscoverClassOrNeutral(g, c, s, x => x.Type == CardType.MINION && x.IsRace(Race.PIRATE)),
                        DiscoverRealRules.PrepareDiscover),
                    AddChosenToHand)
            });

            // [VAC_432] Resort Valet (4) — Battlecry: Discover a card from the newest expansion.
            register(107851, "VAC_432", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/VAC_432/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        var pool = CollectiblePool(g, c, s, PoolDestination.Hand)
                            .Where(x => x.Class == CardClass.NEUTRAL || CardClassRules.IsAllowedInDeck(x, c.HeroClass))
                            .ToList();
                        if (pool.Count == 0) return Array.Empty<Card>();
                        int newest = pool.Max(x => (int)x.Set);
                        var newestPool = pool.Where(x => (int)x.Set == newest).GroupBy(x => x.Identity).Select(gr => gr.First());
                        return Sample(g, newestPool, 3).ToArray();
                    }, DiscoverRealRules.PrepareDiscover),
                    AddChosenToHand)
            });

            // [VAC_438] Travel Agent (2) — Battlecry: Discover a location from any class.
            register(107928, "VAC_438", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/VAC_438/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        Sample(g, ImplementedLocations(g, c, s), 3).ToArray(),
                        DiscoverRealRules.PrepareDiscover),
                    AddChosenToHand)
            });

            // [VAC_439] Seaside Giant (10) — Costs (2) less for each time you've used a location this game.
            register(107929, "VAC_439", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 2 * p.Controller[LocationRules.UsesThisGame])
            });

            // [VAC_440] Customs Enforcer (3) — Enemy cards that didn't start in their deck cost (2) more.
            register(107931, "VAC_440", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2))
                    {
                        Condition = new SelfCondition(DidntStartInDeck)
                    }
                };
            });

            // [VAC_441] Package Dealer (6) — After you draw a card, 50% chance to draw another.
            register(107933, "VAC_441", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        g.OnRandomHappened(true);
                        if (g.Random.Next(100) < 50) Generic.Draw(c);
                    })
                }
            });

            // [VAC_442] Lamplighter (4) — Battlecry: Deal @ damage (Improved by each turn in a row you've played an Elemental).
            register(108328, "VAC_442", card =>
            {
                card.ConsumesHistory = true;
                BattlecryAny(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not ICharacter target) return;
                    int baseDmg = Math.Max(1, s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    int dmg = baseDmg + ElementalStreak(c, s.Id);
                    new DamageTask(dmg, EntityType.TARGET, false).Process(g, c, s, target, k);
                });
            });

            // [VAC_444] Overplanner (3) — Battlecry: Choose three cards from your deck to put on top in that order.
            register(108431, "VAC_444", card =>
            {
                var pickStep = StateTaskList.Suspendable("wild/VAC_444/pick/v1",
                    new DiscoverThenContinueTask(OverplanOffers),
                    new CustomTask(OverplanSavePick));
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/VAC_444/v1",
                        pickStep, pickStep, pickStep,
                        new CustomTask(OverplanFinalize))
                };
            });

            // [VAC_446] A. F. Kay (5) — At the end of your turn, give all other friendly minions that didn't attack +2/+2.
            register(108499, "VAC_446", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        foreach (var m in c.BoardZone.Interactable.Where(m => m != s && !m.IsDead && m.NumAttacksThisTurn == 0).ToArray())
                            Buff(g, s, m, "VAC_446e");
                    })
                }
            });
            register(109435, "VAC_446e", card => Enchant(card, Effects.AttackHealth_N(2)));

            // [VAC_447] Dread Deserter (6) — Has Charge if this didn't start in your deck.
            register(108612, "VAC_447", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.SELF, Effects.Charge) { Condition = new SelfCondition(DidntStartInDeck) },
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Minion me && DidntStartInDeck(me) && me.NumAttacksThisTurn == 0 && me.IsExhausted)
                                me.IsExhausted = false;
                        })
                    }
                };
            });

            // [VAC_461] Drink Server (2) — Deathrattle: Get a random Drink spell. (It has 3 uses!)
            register(109334, "VAC_461", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var drinkId = Pick(g, DrinkSpellIds);
                    if (drinkId != null) AddToHand(c, s, Cards.FromId(drinkId));
                })
            });

            // [VAC_463] Concierge (3) — Your cards from another class cost (1) less.
            register(109440, "VAC_463", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => IsFromAnotherClass(p.Controller, p.Card))
                }
            });

            // [VAC_521] Bumbling Bellhop (3) — Taunt. Battlecry: If you're holding a spell that costs (5) or more, summon a copy of this.
            register(106372, "VAC_521", card =>
            {
                card.PoweredUpWhen(HoldingFiveCostSpell);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (s is Minion me && me.Zone == c.BoardZone && !c.BoardZone.IsFull && HoldingFiveCostSpell(me))
                        Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
                });
            });

            // [VAC_523] Mixologist (3) — Battlecry: Craft a custom 1-Cost Potion.
            register(106374, "VAC_523", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/VAC_523/v1",
                        new DiscoverThenContinueTask((g, c, s, k) =>
                            Sample(g, AyaLotusKingpin.Ingredients.Select(Cards.FromId), 3).ToArray()),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen != null) k.Number1 = chosen.Card.AssetId;
                        }),
                        new DiscoverThenContinueTask((g, c, s, k) =>
                        {
                            if (k.Number1 == 0) return Array.Empty<Card>();
                            return Sample(g, AyaLotusKingpin.Ingredients.Select(Cards.FromId)
                                .Where(x => x.AssetId != k.Number1), 3).ToArray();
                        }),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var second = k.Playables?.LastOrDefault()?.Card;
                            if (k.Number1 == 0 || second == null || c.HandZone.IsFull) return;
                            var first = Cards.FromAssetId(k.Number1);
                            var potion = GeneratedDefinitionRules.Potion(first, second, "VAC_523t");
                            AddToHand(c, s, potion);
                        }))
                };
            });
            register(109439, "VAC_523t", card => card.Entourage = AyaLotusKingpin.Ingredients);

            // [VAC_529] Scrapbooking Student (5) — Battlecry: Summon a copy of a friendly location.
            register(106385, "VAC_529", card =>
            {
                card.Power = new Power
                {
                    BattlecryLocationTarget = LocationTargetKind.FriendlyLocation,
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is not BoardObject loc || loc.Controller != c || loc.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                        var copy = (BoardObject)Entity.FromCard(c, loc.Card, new EntityData
                        {
                            [GameTag.CREATOR] = s.Id,
                            [GameTag.DISPLAYED_CREATOR] = s.Id
                        });
                        copy[GameTag.HEALTH] = loc[GameTag.HEALTH];
                        copy[GameTag.DAMAGE] = loc[GameTag.DAMAGE];
                        copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = loc[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        copy[GameTag.TAG_SCRIPT_DATA_NUM_2] = loc[GameTag.TAG_SCRIPT_DATA_NUM_2];
                        PayloadRules.CopyState(loc, copy);
                        Generic.PlayLocation(c, g, copy, Math.Min(loc.ZonePosition + 1, c.BoardZone.SlotCount), automatic: true, preserveDurability: true);
                        if (copy.Zone == c.BoardZone)
                        {
                            copy.Location = loc.Location?.Clone() ?? new LocationState();
                            LocationRules.Reopen(copy);
                        }
                    })
                };
            });
        }

        private static readonly string[] DrinkSpellIds =
        {
            "VAC_323", "VAC_338", "VAC_404", "VAC_520", "VAC_916", "VAC_951"
        };

        private static readonly ISimpleTask AddChosenToHand = new CustomTask((g, c, s, t, k) =>
        {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen != null) AddToHand(c, s, chosen.Card);
        });

        private static bool DidntStartInDeck(IPlayable p) =>
            p?.Controller != null && !p.Game.HistoryFacts.Query.StartedInDeck(p.Id, p.Controller.Id);

        private static bool HoldingFiveCostSpell(IPlayable p) =>
            p?.Controller != null && p.Controller.HandZone.Any(c => c.Id != p.Id && c is Spell && c.Cost >= 5);

        private static List<Card> SpellsCastWhileHolding(IPlayable pupil)
        {
            var q = pupil.Game.HistoryFacts.Query;
            var res = q.Residences(pupil.Id, Zone.HAND).LastOrDefault();
            if (res.EntrySequence == 0) return new List<Card>();
            return q.Casts(res.Window)
                .Where(f => f.ControllerId == pupil.Controller.Id && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown)
                .Select(f => f.Definition.Materialize())
                .ToList();
        }

        private static bool TidepoolReady(IPlayable p) => SpellsCastWhileHolding(p).Count >= 3;

        private static Card[] TidepoolOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var spells = SpellsCastWhileHolding((IPlayable)s);
            if (spells.Count < 3) return Array.Empty<Card>();
            return spells.Take(3).GroupBy(x => x.Identity).Select(gr => gr.First()).ToArray();
        }

        private static Card[] OverplanOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var pickedIds = new HashSet<int>();
            if (k.Number1 > 0) pickedIds.Add(k.Number1);
            if (k.Number2 > 0) pickedIds.Add(k.Number2);
            if (k.Number3 > 0) pickedIds.Add(k.Number3);
            var eligible = c.DeckZone.Where(p => !pickedIds.Contains(p.Id))
                .GroupBy(p => p.Card.Identity).Select(gr => gr.First().Card);
            return Sample(g, eligible, 3).ToArray();
        }

        private static void OverplanSavePick(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var chosen = k.Playables?.LastOrDefault()?.Card;
            if (chosen == null) return;
            var pickedIds = new HashSet<int>();
            if (k.Number1 > 0) pickedIds.Add(k.Number1);
            if (k.Number2 > 0) pickedIds.Add(k.Number2);
            if (k.Number3 > 0) pickedIds.Add(k.Number3);
            var match = c.DeckZone.FirstOrDefault(p => !pickedIds.Contains(p.Id) && p.Card.IsSameCardAs(chosen));
            if (match == null) return;
            if (k.Number1 == 0) k.Number1 = match.Id;
            else if (k.Number2 == 0) k.Number2 = match.Id;
            else if (k.Number3 == 0) k.Number3 = match.Id;
        }

        private static void OverplanFinalize(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            // DeckZone.Add puts the card on top; add in reverse pick order so Number1 ends up on top.
            foreach (int id in new[] { k.Number3, k.Number2, k.Number1 })
            {
                if (id <= 0) continue;
                if (g.IdEntityDic.TryGetValue(id, out var card) && card.Zone == c.DeckZone)
                {
                    c.DeckZone.Remove(card);
                    c.DeckZone.Add(card);
                }
            }
        }
    }
}
