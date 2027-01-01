using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Unique Caverns of Time (WONDERS, set 1898) cards and tokens.
    /// WON_091 (Totally Totems) is quarantined because CS2_058 (Strength Totem) is absent from facts/violet-hold-2026-09.json.
    /// References OpenHS-Server 0907834 (HsServer/WondersCardsGenHs2-5.cs, HeroCardsGenHs.cs) as rules reference only.
    /// </summary>
    internal static class WondersCards
    {
        private static readonly string[] TurtleIds = { "WON_013t", "WON_013t2", "WON_013t3", "WON_013t4" };
        private static readonly string[] EpochIds = { "WON_041t", "WON_041t2", "WON_041t3", "WON_041t4" };
        private static readonly string[] FutureLocationIds =
        {
            "WON_053t", "WON_053t2", "WON_053t3", "WON_053t4", "WON_053t5", "WON_053t6", "WON_053t7"
        };
        private static readonly string[] SparePartIds =
        {
            "PART_001", "PART_002", "PART_003", "PART_004", "PART_005", "PART_006", "PART_007"
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            // ------------------------------------------------------------ Druid
            // [WON_013] Rat Sensei — Battlecry and Deathrattle: Add two 1/1 Turtles with Taunt to your hand.
            ISimpleTask addTwoTurtles = new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    g.OnRandomHappened(true);
                    string turtleId = TurtleIds[g.Random.Next(TurtleIds.Length)];
                    Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(turtleId),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                }
            });
            Add(102532, "WON_013", card => card.Power = new Power { PowerTask = addTwoTurtles, DeathrattleTask = addTwoTurtles });
            Add(102533, "WON_013t");
            Add(102534, "WON_013t2");
            Add(102535, "WON_013t3");
            Add(102536, "WON_013t4");

            // [WON_014] Invigorate — Choose One: Gain an empty Mana Crystal; or Draw a card.
            ChooseOneOptions.Overrides["WON_014"] = new[] { "WON_014s", "WON_014s2" };
            Add(102537, "WON_014", card => card.Power = new Power());
            Add(102994, "WON_014s", card => card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                Generic.ChangeManaCrystal(c, 1, false);
            }) });
            Add(102996, "WON_014s2", card => card.Power = new Power { PowerTask = new DrawTask(1) });

            // [WON_015] Cenarion Hold — Location: Your next Choose One card this turn has both effects combined.
            Add(102538, "WON_015", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WON_015e"), (IPlayable)s, c, 0, 0, 0);
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102808, "WON_015e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.ADD, 1))
                {
                    RemoveTrigger = (TriggerType.TURN_END, null)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.ChooseOne),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // ------------------------------------------------------------ Hunter
            // [WON_026] Durnholde Imposter — Each turn in hand, transform into random 3-Cost minion that gains Poisonous.
            Add(102549, "WON_026", card => card.Power = new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, 3, "WON_026e", "WON_026e2") });
            Add(102810, "WON_026e", card => ConfigureImposterRecurrence(card, 3, "WON_026e", "WON_026e2"));
            Add(106570, "WON_026e2", card => card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)) });

            // [WON_027] Time-Lost Raptor — Echo. Battlecry: Adapt your Time-Lost Raptors.
            Add(102552, "WON_027", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var raptors = c.BoardZone.Interactable
                        .Where(m => m.Card.Name == s.Card.Name)
                        .Cast<IPlayable>().ToArray();
                    if (raptors.Length == 0) return;
                    var localStack = new TaskStack { Playables = raptors };
                    new AdaptTask(EntityType.STACK).Process(g, c, s, null, localStack);
                })
            });

            // [WON_028] Trial of the Jormungars — Summon copies of two Beasts in your deck that cost (3) or less.
            Add(102553, "WON_028", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var candidates = c.DeckZone
                            .Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.BEAST) && p.Cost <= 3)
                            .ToList();
                        for (int i = 0; i < 2 && candidates.Count > 0 && !c.BoardZone.IsFull; i++)
                        {
                            g.OnRandomHappened(true);
                            int idx = g.Random.Next(candidates.Count);
                            var pick = candidates[idx];
                            candidates.RemoveAt(idx);
                            Generic.Copy(c, s, pick, Zone.PLAY);
                        }
                    })
                };
            });

            // ------------------------------------------------------------ Mage
            // [WON_039] Black Morass Imposter — Each turn in hand, transform into random 2-Cost minion that gains Spell Damage +1.
            Add(102564, "WON_039", card => card.Power = new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, 2, "WON_039e", "WON_039e2") });
            Add(103106, "WON_039e", card => ConfigureImposterRecurrence(card, 2, "WON_039e", "WON_039e2"));
            Add(103107, "WON_039e2", card => card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) });

            // [WON_040] Disco at the End of Time — Cast 5 random Secrets from the past. At the start of your turn, destroy them.
            Add(102567, "WON_040", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var filter = new OfflinePoolFilter(PoolScope.Past, PoolClassMode.Any, type: CardType.SPELL, keyword: GameTag.SECRET);
                    var pool = OfflineCardPools.Candidates(g, c.HeroClass, filter, s.Card.AssetId, PoolDestination.Other, controller: c)
                        .GroupBy(x => x.Identity).Select(grp => grp.First())
                        .Where(x => !c.SecretZone.HasSameCard(x))
                        .ToList();
                    for (int i = 0; i < 5 && pool.Count > 0 && !c.SecretZone.IsFull; i++)
                    {
                        g.OnRandomHappened(true);
                        int idx = g.Random.Next(pool.Count);
                        var secretDef = pool[idx];
                        pool.RemoveAt(idx);
                        if (c.SecretZone.HasSameCard(secretDef)) continue;
                        var secret = (Spell)Entity.FromCard(c, secretDef,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        ComplexTask.PlaceSecret(secret);
                        if (secret.Zone == c.SecretZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WON_040e"), (IPlayable)s, c, secret.Id, 0, 0);
                    }
                })
            });
            Add(102819, "WON_040e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int secretId = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (secretId != 0 && g.IdEntityDic.TryGetValue(secretId, out var entity) && entity is Spell sec && sec.Zone == c.SecretZone)
                        {
                            c.SecretZone.Remove(sec);
                            c.GraveyardZone.Add(sec);
                        }
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            });

            // [WON_041] Chromie, Timehopper — Battlecry: Visit a Historical Epoch. Shuffle the others into your deck.
            Add(102568, "WON_041", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var offers = EpochIds.Select(Cards.FromId).ToArray();
                    Generic.CreateChoiceCards(c, s, null, ChoiceType.GENERAL, ChoiceAction.STACK, offers,
                        new CustomTask((g2, c2, s2, picked, st2) =>
                        {
                            if (picked == null) return;
                            picked.Card.Power?.PowerTask?.Process(g2, c2, picked, null, st2);
                            foreach (string eid in EpochIds)
                            {
                                var epochCard = Cards.FromId(eid);
                                if (epochCard == null || epochCard.IsSameCardAs(picked.Card)) continue;
                                var cardInDeck = Entity.FromCard(c2, epochCard,
                                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s2.Id });
                                Generic.ShuffleIntoDeck(c2, s2, cardInDeck, revealGenerated: true);
                            }
                        }));
                })
            });
            ISimpleTask darkPortal = new CustomTask((g, c, s, t, stack) =>
            {
                var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                    new OfflinePoolFilter(Loader.DatedRules.MatchScope, PoolClassMode.Any, type: CardType.MINION, rarity: Rarity.LEGENDARY),
                    s.Card.AssetId, PoolDestination.Hand, controller: c);
                if (pool.Count == 0) return;
                for (int i = 0; i < 2; i++)
                {
                    g.OnRandomHappened(true);
                    Generic.AddHandPhase(c, Entity.FromCard(c, pool[g.Random.Next(pool.Count)],
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                }
            });
            Add(103177, "WON_041t", card => card.Power = new Power { PowerTask = darkPortal, TopdeckTask = ComplexTask.DrawAfter(darkPortal) });
            ISimpleTask mountHyjal = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var m in c.BoardZone.Interactable.ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WON_041t2e"), (IPlayable)s, m, 0, 0, 0);
            });
            Add(103178, "WON_041t2", card => card.Power = new Power { PowerTask = mountHyjal, TopdeckTask = ComplexTask.DrawAfter(mountHyjal) });
            Add(103179, "WON_041t2e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            ISimpleTask durnholde = new CustomTask((g, c, s, t, stack) =>
            {
                var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                    new OfflinePoolFilter(Loader.DatedRules.MatchScope, PoolClassMode.Any, type: CardType.SPELL),
                    s.Card.AssetId, PoolDestination.Hand, controller: c);
                if (pool.Count == 0) return;
                for (int i = 0; i < 2; i++)
                {
                    g.OnRandomHappened(true);
                    Generic.AddHandPhase(c, Entity.FromCard(c, pool[g.Random.Next(pool.Count)],
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                }
            });
            Add(103180, "WON_041t3", card => card.Power = new Power { PowerTask = durnholde, TopdeckTask = ComplexTask.DrawAfter(durnholde) });
            ISimpleTask culling = new DamageTask(2, EntityType.ENEMIES, true);
            Add(103181, "WON_041t4", card => card.Power = new Power { PowerTask = culling, TopdeckTask = ComplexTask.DrawAfter(culling) });

            // ------------------------------------------------------------ Paladin
            // [WON_051] Timeless Blessing — Give four random minions in your hand +4/+4, +3/+3, +2/+2, and +1/+1.
            Add(102578, "WON_051", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var minions = c.HandZone.Where(p => p.Card.Type == CardType.MINION).ToList();
                    for (int bonus = 4; bonus >= 1 && minions.Count > 0; bonus--)
                    {
                        g.OnRandomHappened(true);
                        int idx = g.Random.Next(minions.Count);
                        var pick = minions[idx];
                        minions.RemoveAt(idx);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WON_051e"), (IPlayable)s, pick, bonus, bonus, 0);
                    }
                })
            });
            Add(102820, "WON_051e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // [WON_052] Bronze Dragonknight — Taunt. Battlecry: If this has 5 or more Attack, summon a copy of this.
            Add(102579, "WON_052", card =>
            {
                card.PoweredUpWhen(HasFiveOrMoreAttack);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Minion me && me.AttackDamage >= 5 && me.Zone == c.BoardZone && !c.BoardZone.IsFull)
                            Generic.Copy(c, s, me, Zone.PLAY);
                    })
                };
            });

            // [WON_053] Runi, Time Explorer — Battlecry: Discover a location from the FUTURE!
            Add(102580, "WON_053", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var pool = FutureLocationIds.ToList();
                    var picks = new List<Card>();
                    for (int i = 0; i < 3 && pool.Count > 0; i++)
                    {
                        g.OnRandomHappened(true);
                        int idx = g.Random.Next(pool.Count);
                        picks.Add(Cards.FromId(pool[idx]));
                        pool.RemoveAt(idx);
                    }
                    Generic.CreateChoiceCards(c, s, null, ChoiceType.GENERAL, ChoiceAction.HAND, picks.ToArray(), null);
                })
            });
            // Future Locations
            Add(102581, "WON_053t", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion chosen)) return;
                        int atk = chosen.AttackDamage;
                        var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m != chosen && m.AttackDamage < atk).ToArray();
                        foreach (var v in victims) v.ToBeDestroyed = true;
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102582, "WON_053t2", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    RequiresFreeSlot = true,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                            OfflinePoolFilter.Random(type: CardType.MINION, minCost: 3, maxCost: 3, scope: Loader.DatedRules.MatchScope),
                            s.Card.AssetId, PoolDestination.Summon, controller: c);
                        if (pool.Count > 0 && !c.BoardZone.IsFull)
                        {
                            g.OnRandomHappened(true);
                            var m = (Minion)Entity.FromCard(c, pool[g.Random.Next(pool.Count)],
                                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                            Generic.SummonEntry(g, m, -1, s);
                            if (m.Zone == c.BoardZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053t2e"), (IPlayable)s, m, 0, 0, 0);
                        }
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102824, "WON_053t2e", card => card.Power = new Power { Enchant = new Enchant(Effects.Charge) });
            Add(102583, "WON_053t3", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053te"), (IPlayable)s, c, 0, 0, 0);
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(106236, "WON_053t3e", card => card.Power = new Power());
            Add(103096, "WON_053te", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
                {
                    RemoveTrigger = (TriggerType.TURN_END, null)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[GameTag.BATTLECRY] == 1),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            Add(102584, "WON_053t4", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                            new OfflinePoolFilter(Loader.DatedRules.MatchScope, PoolClassMode.Exact, CardClass.PALADIN, CardType.SPELL, keyword: GameTag.SECRET),
                            s.Card.AssetId, PoolDestination.Other, controller: c)
                            .GroupBy(x => x.Identity).Select(grp => grp.First())
                            .Where(x => !c.SecretZone.HasSameCard(x)).ToList();
                        for (int i = 0; i < 3 && pool.Count > 0 && !c.SecretZone.IsFull; i++)
                        {
                            g.OnRandomHappened(true);
                            int idx = g.Random.Next(pool.Count);
                            var def = pool[idx];
                            pool.RemoveAt(idx);
                            if (c.SecretZone.HasSameCard(def)) continue;
                            var secret = (Spell)Entity.FromCard(c, def,
                                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                            ComplexTask.PlaceSecret(secret);
                        }
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102585, "WON_053t5", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                            new OfflinePoolFilter(Loader.DatedRules.MatchScope, PoolClassMode.Any, type: CardType.MINION, race: Race.DRAGON),
                            s.Card.AssetId, PoolDestination.Hand, controller: c);
                        if (pool.Count > 0)
                            for (int i = 0; i < 2; i++)
                            {
                                g.OnRandomHappened(true);
                                var dragon = Entity.FromCard(c, pool[g.Random.Next(pool.Count)],
                                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                                if (Generic.AddHandPhase(c, dragon))
                                    Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053t5e"), (IPlayable)s, dragon, 0, 0, 0);
                            }
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102826, "WON_053t5e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            Add(102586, "WON_053t6", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var a = Generic.Draw(c);
                        var b = Generic.Draw(c);
                        if (a != null && b != null && a != b && a.Zone == c.HandZone && b.Zone == c.HandZone)
                        {
                            int costA = a.Cost, costB = b.Cost;
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053t6e"), (IPlayable)s, a, costB, 0, 0);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053t6e"), (IPlayable)s, b, costA, 0, 0);
                        }
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102828, "WON_053t6e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });
            Add(102587, "WON_053t7", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    RequiresFreeSlot = true,
                    TargetCondition = (c, target) => target.Controller == c,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m && !c.BoardZone.IsFull)
                        {
                            var copy = Generic.Copy(c, s, m, Zone.PLAY);
                            if (copy != null && copy.Zone == c.BoardZone)
                                Generic.AddEnchantmentBlock(g, Cards.FromId("WON_053t7e"), (IPlayable)s, copy, 0, 0, 0);
                        }
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102829, "WON_053t7e", card => card.Power = new Power
            {
                Enchant = new Enchant(
                    Effects.Health_N(3),
                    Effects.TauntEff,
                    new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 1))
            });

            // ------------------------------------------------------------ Priest
            // [WON_064] Shadow Word: Forbid — Tradeable. Destroy a 4-Attack minion. Corrupt: Destroy ALL 4-Attack minions.
            Add(102598, "WON_064", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) => target is Minion m && m.AttackDamage == 4;
                card.Power = new Power
                {
                    PowerTask = new DestroyTask(EntityType.TARGET),
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Id != "WON_064ts"),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is IPlayable held) || held.Zone != c.HandZone || t == null) return;
                            int playedCost = t[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
                            if (playedCost <= held.Cost) return;
                            Generic.ChangeEntityBlock(c, held, Cards.FromId("WON_064ts"), false);
                        })
                    }
                };
            });
            Add(102599, "WON_064ts", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(m => m.AttackDamage == 4).ToArray();
                    foreach (var v in victims) v.ToBeDestroyed = true;
                })
            });

            // [WON_065] Ship's Chirurgeon — After you summon a minion, give it +1 Health.
            Add(102600, "WON_065", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    SingleTask = new AddEnchantmentTask("WON_065e", EntityType.TARGET)
                }
            });
            Add(102836, "WON_065e", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(1)) });

            // [WON_066] Murozond, Thief of Time — Battlecry: If your deck has no duplicates, Discover a Dragon.
            // Deal damage equal to its Cost to all other minions.
            Add(102601, "WON_066", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!SelfCondition.IsNoDupeInDeck.Eval((IPlayable)s)) return;
                    new DiscoverTask(DiscoverType.DRAGON, afterDiscoverTask: new CustomTask((g2, c2, s2, picked, st2) =>
                    {
                        int dmg = picked?.Cost ?? 0;
                        if (dmg <= 0) return;
                        var targets = c2.BoardZone.Interactable.Concat(c2.Opponent.BoardZone.Interactable)
                            .Where(m => m != s2).ToArray();
                        foreach (var m in targets) m.TakeDamage((IPlayable)s2, dmg);
                    })).Process(g, c, s, t, stack);
                })
            });

            // ------------------------------------------------------------ Rogue
            // [WON_077] Mount Hyjal Imposter — Each turn in hand, transform into random 4-Cost minion that gains Stealth.
            Add(102614, "WON_077", card => card.Power = new Power { Trigger = ImposterTrigger(TriggerActivation.HAND, 4, "WON_077e", "WON_077e2") });
            Add(103108, "WON_077e", card => ConfigureImposterRecurrence(card, 4, "WON_077e", "WON_077e2"));
            Add(102812, "WON_077e2", card => card.Power = new Power { Enchant = new Enchant(Effects.StealthEff) });

            // [WON_078] Jade Telegram — Look at 3 cards in your opponent's hand and shuffle one of them into their deck. Summon a Jade Golem.
            Add(102617, "WON_078", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var pool = c.Opponent.HandZone.ToList();
                    if (pool.Count == 0)
                    {
                        ComplexTask.SummonJadeGolem(SummonSide.SPELL).Process(g, c, s, null, stack);
                        return;
                    }
                    var offeredIds = new List<int>();
                    for (int i = 0; i < 3 && pool.Count > 0; i++)
                    {
                        g.OnRandomHappened(true);
                        int idx = g.Random.Next(pool.Count);
                        offeredIds.Add(pool[idx].Id);
                        pool.RemoveAt(idx);
                    }
                    c.Choice = new Choice(c)
                    {
                        ChoiceType = ChoiceType.GENERAL,
                        ChoiceAction = ChoiceAction.STACK,
                        Choices = offeredIds,
                        SourceId = s.Id,
                        AfterChooseTask = new CustomTask((g2, c2, s2, picked, st2) =>
                        {
                            if (picked != null && picked.Zone == c2.Opponent.HandZone)
                            {
                                c2.Opponent.HandZone.Remove(picked);
                                Generic.ShuffleIntoDeck(c2.Opponent, s2, picked);
                            }
                            ComplexTask.SummonJadeGolem(SummonSide.SPELL).Process(g2, c2, s2, null, st2);
                        })
                    };
                })
            });

            // [WON_079] The Scarab Lord — Battlecry: Summon a 0/1 Gong for your opponent. Combo: Gain Rush.
            ISimpleTask summonGong = new CustomTask((g, c, s, t, stack) =>
            {
                if (!c.Opponent.BoardZone.IsFull)
                    Generic.SummonEntry(g, (Minion)Entity.FromCard(c.Opponent, Cards.FromId("WON_079t"),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }), -1, s);
            });
            Add(102618, "WON_079", card => card.Power = new Power
            {
                PowerTask = summonGong,
                ComboTask = ComplexTask.Create(summonGong, new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is Minion me && me.Zone == c.BoardZone) me.IsRush = true;
                }))
            });
            Add(102620, "WON_079t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemy = c.Opponent;
                        while (!enemy.BoardZone.IsFull)
                            Generic.SummonEntry(g, (Minion)Entity.FromCard(enemy, Cards.FromId("WON_079t2"),
                                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }), -1, s);
                    })
                }
            });
            Add(102621, "WON_079t2");

            // ------------------------------------------------------------ Shaman
            // [WON_090] Pebbly Page — Battlecry: Draw an Overload card. You can't be Overloaded this turn.
            Add(102632, "WON_090", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var overloadCards = c.DeckZone.Where(p => p.Card.HasOverload).ToArray();
                    if (overloadCards.Length > 0)
                    {
                        g.OnRandomHappened(true);
                        var pick = overloadCards[g.Random.Next(overloadCards.Length)];
                        Generic.Draw(c, pick);
                    }
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WON_090e"), (IPlayable)s, c, 0, 0, 0);
                })
            });
            Add(102900, "WON_090e", card =>
            {
                Generic.DeclareOverloadSuppressorEnchantment(card);
                card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
            });

            // [WON_091] Totally Totems — QUARANTINED (CS2_058 Strength Totem missing from facts/violet-hold-2026-09.json).

            // [WON_092h] Al'Akir, the Winds of Time — Battlecry: Draw a Charge, Divine Shield, Taunt, and Windfury minion.
            Add(102634, "WON_092h", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var tag in new[] { GameTag.CHARGE, GameTag.DIVINE_SHIELD, GameTag.TAUNT, GameTag.WINDFURY })
                    {
                        var matches = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card[tag] > 0).ToArray();
                        if (matches.Length == 0) continue;
                        g.OnRandomHappened(true);
                        var pick = matches[g.Random.Next(matches.Length)];
                        Generic.Draw(c, pick);
                    }
                })
            });
            // [WON_092p] SWAT, INSECTS! — Give your hero Divine Shield. They gain +2 Attack and Windfury this turn.
            Add(102635, "WON_092p", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    c.Hero[GameTag.DIVINE_SHIELD] = 1;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WON_092e"), (IPlayable)s, c.Hero, 0, 0, 0);
                })
            });
            Add(102901, "WON_092e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Windfury),
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task }
            });

            // ------------------------------------------------------------ Warlock
            // [WON_103] Chamber of Viscidus — Location: Look at 3 cards in your hand and choose one to discard. Draw two cards.
            Add(102646, "WON_103", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var pool = c.HandZone.ToList();
                        if (pool.Count == 0)
                        {
                            Generic.Draw(c);
                            Generic.Draw(c);
                            s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                            return;
                        }
                        var offeredIds = new List<int>();
                        for (int i = 0; i < 3 && pool.Count > 0; i++)
                        {
                            g.OnRandomHappened(true);
                            int idx = g.Random.Next(pool.Count);
                            offeredIds.Add(pool[idx].Id);
                            pool.RemoveAt(idx);
                        }
                        c.Choice = new Choice(c)
                        {
                            ChoiceType = ChoiceType.GENERAL,
                            ChoiceAction = ChoiceAction.STACK,
                            Choices = offeredIds,
                            SourceId = s.Id,
                            AfterChooseTask = new CustomTask((g2, c2, s2, picked, st2) =>
                            {
                                if (picked != null && picked.Zone == c2.HandZone)
                                    Generic.DiscardBlock(c2, picked);
                                Generic.Draw(c2);
                                Generic.Draw(c2);
                            })
                        };
                        s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            Add(102840, "WON_103e");

            // [WON_104] Witch of the Arch-Thief — Battlecry: Summon a 1/3 Voidwalker with Taunt. If your opponent has more minions, repeat.
            Add(102647, "WON_104", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Card voidwalker = Cards.FromId("CS2_065");
                    // untouchable-ok: summon loop checks board capacity via MaxSize/IsFull
                    for (int i = 0; i < c.BoardZone.MaxSize && !c.BoardZone.IsFull; i++)
                    {
                        Generic.SummonEntry(g, (Minion)Entity.FromCard(c, voidwalker,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }), -1, s);
                        if (c.Opponent.BoardZone.CountInteractable() <= c.BoardZone.CountInteractable()) break;
                    }
                })
            });

            // ------------------------------------------------------------ Warrior
            // [WON_115] Blast from the Past — Get 2 Spare Parts. Summon two 1/1 Boom Bots. Shuffle a Bomb into your opponent's deck.
            Add(102659, "WON_115", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        g.OnRandomHappened(true);
                        Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(SparePartIds[g.Random.Next(SparePartIds.Length)]),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                    }
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        Generic.SummonEntry(g, (Minion)Entity.FromCard(c, Cards.FromId("GVG_110t"),
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }), -1, s);
                    var bomb = Entity.FromCard(c.Opponent, Cards.FromId("BOT_511t"),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.ShuffleIntoDeck(c.Opponent, s, bomb, revealGenerated: true);
                })
            });

            // [WON_116] Ivory Rook — Battlecry: Discover a Taunt minion. Gain Armor equal to its Cost.
            Add(102660, "WON_116", card => card.Power = new Power
            {
                PowerTask = new DiscoverTask(DiscoverType.TAUNT, afterDiscoverTask: new CustomTask((g, c, s, picked, stack) =>
                {
                    if (picked != null && picked.Card.Cost > 0)
                        c.Hero.GainArmor((IPlayable)s, picked.Card.Cost);
                }))
            });

            // ------------------------------------------------------------ Neutral
            // [WON_138] Shark Puncher — Deathrattle: Give a random friendly Pirate +2/+2.
            Add(102684, "WON_138", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var pirates = c.BoardZone.Interactable.Where(m => m != s && m.Card.IsRace(Race.PIRATE)).ToArray();
                    if (pirates.Length == 0) return;
                    g.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WON_138e"), (IPlayable)s, pirates[g.Random.Next(pirates.Length)], 0, 0, 0);
                })
            });
            Add(102797, "WON_138e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // [WON_139] Timeline Accelerator — Battlecry: Draw a Mech. It costs (2) less.
            Add(102685, "WON_139", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var mechs = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.MECHANICAL)).ToArray();
                    if (mechs.Length == 0) return;
                    g.OnRandomHappened(true);
                    var pick = mechs[g.Random.Next(mechs.Length)];
                    var drawn = Generic.Draw(c, pick);
                    if (drawn != null && drawn.Zone == c.HandZone && drawn is Playable playable)
                        CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                })
            });

            // [WON_140] Future Emissary — Battlecry: Reduce the Cost of all Dragons in your hand by (1). Give them +1/+1.
            Add(102686, "WON_140", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var dragons = c.HandZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DRAGON)).ToArray();
                    foreach (var d in dragons)
                    {
                        if (d is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 1);
                        Generic.AddEnchantmentBlock(g, Cards.FromId("WON_140e"), (IPlayable)s, d, 0, 0, 0);
                    }
                })
            });
            Add(102798, "WON_140e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // [WON_142] Menagerie Jug — Battlecry: Give 3 random friendly minions of different minion types +2/+2.
            Add(102688, "WON_142", card => card.Power = new Power { PowerTask = MenagerieMug.Buff("WON_142e", 3) });
            Add(102823, "WON_142e", card => card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // [WON_143] Infinite Amalgam — Inspire, Frenzy, Spellburst, Honorable Kill, and Overkill: Summon a random 1-Cost minion.
            ISimpleTask amalgamSummon = new CustomTask(SummonRandomOneCostMinion);
            Add(102689, "WON_143", card =>
            {
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.INSPIRE) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = amalgamSummon },
                        SpellburstRules.AfterSpell(amalgamSummon)),
                    OverkillTask = amalgamSummon
                };
                FrenzyRules.Register(card, OnInfiniteAmalgamFrenzy);
                HonorableKillRules.Register(card, OnInfiniteAmalgamHonorableKill);
            });

            // [WON_144] Eyestalk of C'Thun — Taunt, Lifesteal. Whenever your C'Thun gains Attack or Health, this does too (wherever it is).
            Add(102690, "WON_144", card =>
            {
                CthunRules.DeclareEyestalk(card);
                card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ZONE)
                {
                    TriggerActivation = TriggerActivation.HAND_OR_PLAY,
                    TriggerSource = TriggerSource.SELF,
                    RemoveAfterTriggered = true,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion eye)) return;
                        CthunRules.SyncEyestalk(g, c, (IPlayable)s, eye);
                    })
                }
            };
            });

            // [WON_146] Soridormi — Dormant for 2 turns. When this awakens, reduce the Cost of all Dragons in your hand by (4).
            Add(102692, "WON_146", card => card.Dormant = new DormantDefinition(2, null,
                onAwaken: new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var d in c.HandZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DRAGON)).ToArray())
                        if (d is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 4);
                })));
            Add(103085, "WON_146e");

            // [WON_345] Valstann Staghelm — Deathrattle: Summon a Taunt minion from your deck.
            Add(105693, "WON_345", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.BoardZone.IsFull) return;
                    var taunts = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card[GameTag.TAUNT] > 0).ToArray();
                    if (taunts.Length == 0) return;
                    g.OnRandomHappened(true);
                    var pick = (Minion)taunts[g.Random.Next(taunts.Length)];
                    c.DeckZone.Remove(pick);
                    Generic.SummonEntry(g, pick, -1, s);
                })
            });
        }

        private static bool HasFiveOrMoreAttack(IPlayable p) =>
            p is Minion m ? m.AttackDamage >= 5 : p.NativeTags.TryGetValue(GameTag.ATK, out int a) ? a >= 5 : p.Card.ATK >= 5;

        private static void SummonRandomOneCostMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1, scope: Loader.DatedRules.MatchScope),
                s.Card.AssetId, PoolDestination.Summon, controller: c);
            if (pool.Count == 0) return;
            g.OnRandomHappened(true);
            Generic.SummonEntry(g, (Minion)Entity.FromCard(c, pool[g.Random.Next(pool.Count)],
                new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }), -1, s);
        }

        private static void OnInfiniteAmalgamFrenzy(Game g, Controller c, Minion m, int dealt)
            => SummonRandomOneCostMinion(g, c, m, null, null);

        private static void OnInfiniteAmalgamHonorableKill(Game g, Controller c, IPlayable s, ICharacter target)
            => SummonRandomOneCostMinion(g, c, s, null, null);

        private static void ConfigureImposterRecurrence(Card card, int cost, string recurId, string bonusEnchantId)
        {
            card.CopyHandTrigger = true;
            card.ExpiresOnHandExit = true;
            card.Power = new Power
            {
                RetainInHeldForm = true,
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1),
                Trigger = ImposterTrigger(TriggerActivation.PLAY, cost, recurId, bonusEnchantId)
            };
        }

        private static Trigger ImposterTrigger(TriggerActivation activation, int cost, string recurId, string bonusEnchantId)
            => new Trigger(TriggerType.TURN_START)
            {
                TriggerActivation = activation,
                Condition = new SelfCondition(e => e is Enchantment || e.AppliedEnchantments?.Any(a => a.Card.Id == recurId) != true),
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var actor = s as Enchantment;
                    var held = actor == null ? (IPlayable)s : (IPlayable)actor.Target;
                    if (held.Zone != c.HandZone) return;
                    var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                        OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost, scope: Loader.DatedRules.MatchScope),
                        held.Card.AssetId, PoolDestination.Hand, controller: c);
                    if (pool.Count == 0) return;
                    g.OnRandomHappened(true);
                    var def = pool[g.Random.Next(pool.Count)];
                    var result = HandProgressRules.TransformHeld(held, def, actor);
                    if (result == null) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(bonusEnchantId), result, result, 0, 0, 0);
                    if (actor == null) HandProgressRules.EnrollHeldForm(result, recurId);
                })
            };
    }
}
