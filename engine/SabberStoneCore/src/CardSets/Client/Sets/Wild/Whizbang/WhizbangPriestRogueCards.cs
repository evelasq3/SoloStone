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
using static SabberStoneCore.CardSets.Client.Sets.Wild.WhizbangKit;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WhizbangPriestRogueCards
    {
        private const int RepackageKey = 105472;

        private static readonly string[] DustBunnyJunkIds =
        {
            "GAME_005", "WW_001t", "EX1_014t", "CS2_082"
        };

        private static bool ZarimiReady(IPlayable card) =>
            card.Controller[CombatRules.ScratchTag5] == 0
            && CountOtherDragonsPlayed(card.Game, card.Controller, card.Id) >= 8;

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // ========================== PRIEST (13) ==========================

            // [MIS_305] Delayed Product
            R(r, 108622, "MIS_305", card => Power(card, new DecisionSpellTask("wild/MIS_305/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Summon,
                        x => x.Type == CardType.MINION && x.Cost >= 8)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var summoned = ClaimChosenToBoard(g, c, s, k);
                    if (summoned != null && Alive(summoned))
                        DormantRules.Make(summoned, 2, "MIS_305e2", s);
                }))));
            R(r, 114211, "MIS_305e2", card => card.Power = new Power());

            // [MIS_714] Funhouse Mirror
            R(r, 105587, "MIS_714", card =>
            {
                Target(card, enemy: true);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion original) || !Alive(original) || c.BoardZone.IsFull) return;
                    if (Generic.Copy(c, s, original, Zone.PLAY) is Minion copy && Alive(copy) && Alive(original))
                        Generic.ForcedAttack(c, copy, original);
                });
            });

            // [MIS_919] Puppet Theatre (Location)
            R(r, 105282, "MIS_919", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(t is Minion m) || c.HandZone.IsFull) return;
                        var copy = Generic.Copy(c, s, m, Zone.HAND);
                        if (copy != null && copy.Zone == c.HandZone) Buff(g, s, copy, "MIS_919e");
                    }),
                    TargetCondition = (c, t) => t is Minion m && m.Controller == c.Opponent
                }
            });
            R(r, 114210, "MIS_919e", card => Enchant(card, Effects.SetAttack(1), Effects.SetMaxHealth(1), Effects.SetCost(1)));

            // [TOY_380] Clay Matriarch + Mini (TOY_380t) + Clay Whelp (TOY_380t2)
            void ConfigClayMatriarch(Card card) => Death(card, new SummonTask("TOY_380t2"));
            R(r, 103491, "TOY_380", ConfigClayMatriarch);
            R(r, 104572, "TOY_380t", ConfigClayMatriarch);
            R(r, 107774, "TOY_380t2");

            // [TOY_381] Papercraft Angel
            R(r, 103492, "TOY_381", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0))
            });

            // [TOY_382] Careless Crafter + Bandage (TOY_382t)
            R(r, 103493, "TOY_382", card => Death(card, new AddCardTo("TOY_382t", EntityType.HAND, 2)));
            R(r, 104566, "TOY_382t", card =>
            {
                Target(card, minion: false);
                Power(card, new HealTask(3, EntityType.TARGET));
            });

            // [TOY_383] Raza the Resealed
            R(r, 103494, "TOY_383", card =>
            {
                card.ConsumesHistory = true;
                Power(card, (g, c, s, t, k) =>
                {
                    var dead = g.HistoryFacts.Query.FriendlyDeaths(c.Id).ToArray();
                    foreach (var death in Sample(g, dead, 5))
                    {
                        if (c.DeckZone.IsFull) break;
                        ShuffleNew(c, s, death.Definition.ReadDefinition(), "TOY_383e2");
                    }
                });
            });
            R(r, 117387, "TOY_383e2", card => Enchant(card, Effects.SetCost(0)));

            // [TOY_384] Purifying Power
            R(r, 108518, "TOY_384", card => Power(card, (g, c, s, t, k) =>
            {
                var allies = c.BoardZone.Interactable.Where(Alive).ToArray();
                foreach (var m in allies) m.Silence();
                foreach (var m in allies) if (Alive(m)) Buff(g, s, m, "TOY_384e");
            }));
            R(r, 113216, "TOY_384e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // [TOY_385] Timewinder Zarimi
            R(r, 103529, "TOY_385", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(ZarimiReady);
                Power(card, (g, c, s, t, k) =>
                {
                    if (c[CombatRules.ScratchTag5] > 0) return;
                    if (CountOtherDragonsPlayed(g, c, s.Id) < 8) return;
                    c[CombatRules.ScratchTag5] = 1;
                    new ExtraTurnEffectTask().Process(g, c, s, null);
                });
            });

            // [TOY_387] Scale Replica
            R(r, 103531, "TOY_387", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (bool lowest in new[] { true, false })
                {
                    var dragons = c.DeckZone.Where(IsDragonCard).ToArray();
                    if (dragons.Length == 0) break;
                    int cost = lowest ? dragons.Min(p => p.Cost) : dragons.Max(p => p.Cost);
                    var pick = Pick(g, dragons.Where(p => p.Cost == cost));
                    if (pick != null) Generic.Draw(c, pick);
                }
            }));

            // [TOY_388] Chalk Artist
            R(r, 103566, "TOY_388", card => Power(card, (g, c, s, t, k) =>
            {
                if (!(DrawWhere(g, c, p => p is Minion) is Minion drawn) || drawn.Zone != c.HandZone) return;
                var pool = AnyClassPool(g, c, s, PoolDestination.Hand,
                    x => x.Type == CardType.MINION && x.Rarity == Rarity.LEGENDARY).ToArray();
                var legend = Pick(g, pool);
                if (legend == null) return;
                int atk = drawn.AttackDamage, hp = drawn.Health, cost = drawn.Cost;
                var changed = Generic.ChangeEntityBlock(c, drawn, legend, true);
                if (changed == null) return;
                Buff(g, s, changed, "TOY_388e2", atk, hp);
                Buff(g, s, changed, "TOY_388e3", cost);
            }));
            R(r, 108961, "TOY_388e2", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag });
            R(r, 108962, "TOY_388e3", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });

            // [TOY_714] Fly Off the Shelves
            R(r, 109662, "TOY_714", card => Power(card, (g, c, s, t, k) =>
            {
                int waves = 1 + c.HandZone.Count(IsDragonCard);
                int dmg = SpellDamageRules.Amount(s as IPlayable, 1);
                for (int i = 0; i < waves; i++)
                {
                    foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(Alive).ToArray())
                        enemy.TakeDamage(s as IPlayable, dmg);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));

            // [TOY_879] Repackage + Repackaged Box (TOY_879t)
            R(r, 105472, "TOY_879", card => Power(card, (g, c, s, t, k) =>
            {
                var minions = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(Alive).ToArray();
                var box = Entity.FromCard(c.Opponent, Cards.FromId("TOY_879t"), new EntityData
                {
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.DISPLAYED_CREATOR] = s.Id,
                    [GameTag.TAG_SCRIPT_DATA_NUM_1] = minions.Length,
                    [GameTag.USE_ALTERNATE_CARD_TEXT] = 1
                });
                foreach (var m in minions)
                {
                    PayloadRules.StoreCard(box, RepackageKey, m.Card, PayloadPolicy.Copy);
                    m.Controller.BoardZone.Remove(m);
                    m.Controller.SetasideZone.Add(m);
                }
                Generic.ShuffleIntoDeck(c.Opponent, s, box);
            }));
            R(r, 108611, "TOY_879t", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var entry in PayloadRules.Entries(s, RepackageKey))
                {
                    if (c.HandZone.IsFull) break;
                    GiveCard(c, s, entry.Card);
                }
            }));

            // ========================== ROGUE (13) ==========================

            // [MIS_706] Dust Bunny
            var dustJunk = new CustomTask((g, c, s, t, k) => GiveCard(c, s, Cards.FromId(Pick(g, DustBunnyJunkIds))));
            R(r, 105516, "MIS_706", card => card.Power = new Power { PowerTask = dustJunk, DeathrattleTask = dustJunk });

            // [MIS_708] Twisted Pack
            R(r, 105552, "MIS_708", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = OtherClassPool(g, c, s, PoolDestination.Hand, _ => true).ToArray();
                for (int i = 0; i < 5; i++) GiveTempCard(c, s, Pick(g, pool));
            }));

            // [MIS_903] Dubious Purchase
            R(r, 105142, "MIS_903", card => card.Power = new Power
            {
                PowerTask = new DrawTask(3),
                ComboTask = ComplexTask.Create(new DrawTask(3), new CustomTask((g, c, s, t, k) =>
                {
                    Pick(g, c.Opponent.BoardZone.Interactable.Where(Alive))?.Destroy();
                }))
            });

            // [TOY_505] Toy Boat
            R(r, 103164, "TOY_505", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = SelfCondition.IsRace(Race.PIRATE),
                    SingleTask = new DrawTask()
                }
            });

            // [TOY_510] Dig for Treasure
            R(r, 103341, "TOY_510", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, p => p is Minion);
                if (drawn != null && drawn.Card.IsRace(Race.PIRATE))
                    GiveCard(c, s, Cards.FromId("GAME_005"));
            }));

            // [TOY_511] Shoplifter Goldbeard
            R(r, 103343, "TOY_511", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = SelfCondition.IsRace(Race.PIRATE),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Minion me) || !Alive(me) || !(t is Minion pirate)
                            || pirate[CombatRules.ScratchTag1] == me.Id || c.BoardZone.IsFull) return;
                        if (!(Generic.Copy(c, s, pirate, Zone.PLAY, initialize: p => p[CombatRules.ScratchTag1] = me.Id) is Minion copy) || !Alive(copy)) return;
                        var enemy = Pick(g, AttackableEnemies(c));
                        if (enemy != null) Generic.ForcedAttack(c, copy, enemy);
                        if (Alive(copy)) copy.Destroy();
                    })
                }
            });

            // [TOY_512] The Crystal Cove (Location) + Coveted Crystals (TOY_512e) + Treasures Below (TOY_512e1)
            R(r, 103346, "TOY_512", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new AddEnchantmentTask("TOY_512e1", EntityType.CONTROLLER)
                }
            });
            R(r, 103626, "TOY_512e", card => Enchant(card, Effects.SetAttack(4), Effects.SetMaxHealth(4)));
            R(r, 106547, "TOY_512e1", card => card.Power = new Power
            {
                Enchant = new Enchant { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.SUMMON)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(t is Minion m) || !(s is Enchantment e)) return;
                        Buff(g, e, m, "TOY_512e");
                        e.Remove();
                    })
                }
            });

            // [TOY_514] Thistle Tea Set
            R(r, 103433, "TOY_514", card => Power(card, new DecisionSpellTask("wild/TOY_514/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, OtherClassPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.SPELL)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var got = ClaimChosenToHand(c, k);
                    if (got != null) GiveCard(c, s, got.Card);
                }))));

            // [TOY_515] Sonya Waterdancer + Fancy Footwork (TOY_515e3)
            R(r, 103434, "TOY_515", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is Minion me) || !Alive(me) || !(t is Minion played) || played.Id == me.Id) return;
                            if (PlayedCardCost(played) != 1) return;
                            var copy = GiveCard(c, s, played.Card);
                            if (copy != null && copy.Zone == c.HandZone) Buff(g, s, copy, "TOY_515e3");
                        })
                    }
                };
            });
            R(r, 106260, "TOY_515e3", card => Enchant(card, Effects.SetCost(0)));

            // [TOY_516] Bargain Bin Buccaneer
            R(r, 103488, "TOY_516", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Minion me && !c.BoardZone.IsFull) Generic.Copy(c, s, me, Zone.PLAY);
                })
            });

            // [TOY_519] Everything Must Go!
            R(r, 104864, "TOY_519", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsDrawnThisTurn),
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    var pool = AnyClassPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 4).ToArray();
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        SummonCard(g, c, Pick(g, pool), s);
                })
            });

            // [TOY_521] Sandbox Scoundrel + Mini (TOY_521t1) + On Sale! (TOY_521e)
            void ConfigScoundrel(Card card) => Power(card, (g, c, s, t, k) =>
            {
                var actor = Enchantment.GetInstance(c, s as IPlayable, c, Cards.FromId("TOY_521e"));
                CostRules.AddNextCardRule(c, reduction: 2, expiryTurn: g.Turn, enchantmentId: actor.Id);
            });
            R(r, 103603, "TOY_521", ConfigScoundrel);
            R(r, 104975, "TOY_521t1", ConfigScoundrel);
            R(r, 106545, "TOY_521e", card => OneTurnEnchant(card));

            // [TOY_522] Watercannon + Waterslider (TOY_522t)
            R(r, 103627, "TOY_522", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var pirate = SummonCard(g, c, Cards.FromId("TOY_522t"), s);
                        if (pirate == null || !Alive(pirate)) return;
                        var enemy = Pick(g, AttackableEnemies(c));
                        if (enemy != null) Generic.ForcedAttack(c, pirate, enemy);
                    })
                }
            });
            R(r, 107773, "TOY_522t");
        }
    }
}
