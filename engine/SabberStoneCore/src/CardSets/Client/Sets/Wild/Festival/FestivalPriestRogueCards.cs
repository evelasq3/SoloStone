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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.Wild.Festival.FestivalHelpers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Festival
{
    internal static class FestivalPriestRogueCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbf, string id, Action<Card> cfg = null) => Register(register, dbf, id, cfg);

            // =========================== PRIEST (15) ===========================

            // ETC_305 Shadow Chord: Distort (3): Give a minion -5/-5. If it has 0 Attack, destroy it.
            R(90366, "ETC_305", card =>
            {
                Target(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    Buff(g, s, m, "ETC_305e");
                    if (m.AttackDamage <= 0 && Alive(m)) m.Destroy();
                });
            });
            R(94198, "ETC_305e", card => Enchant(card, Effects.AttackHealth_N(-5)));

            // ETC_312 Idol's Adoration (1, 0/2 Weapon): Your Hero Power costs (0). After you use it, lose 1 Durability.
            R(90681, "ETC_312", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)),
                Trigger = new Trigger(TriggerType.INSPIRE)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) => LoseDurability(s))
                }
            });
            R(92036, "ETC_312e", card => Enchant(card, Effects.SetCost(0)));

            // ETC_314 Harmonic Pop / ETC_314t Dissonant Pop (6): Deal $3 to all minions + 6/6 Popstar <-> $6 + 3/3 Popstar.
            R(90683, "ETC_314", card => SetPower(card, (g, c, s, t, k) =>
            {
                new DamageTask(3, EntityType.ALLMINIONS, true).Process(g, c, s, t, k);
                SummonWithStats(g, c, Cards.FromId("ETC_314t2"), 6, 6, s);
            }));
            R(97461, "ETC_314t", card => SetPower(card, (g, c, s, t, k) =>
            {
                new DamageTask(6, EntityType.ALLMINIONS, true).Process(g, c, s, t, k);
                SummonWithStats(g, c, Cards.FromId("ETC_314t2"), 3, 3, s);
            }));
            R(97459, "ETC_314t2");
            FestivalHandRules.RegisterHarmonicPair("ETC_314", "ETC_314t");

            // ETC_316 Fight Over Me (4): Choose two enemy minions. They fight! Add copies of any that die to your hand.
            R(90687, "ETC_316", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_MINIMUM_ENEMY_MINIONS, 2 }
                });
                card.PlayAvailabilityPredicate += (c, sp) =>
                    c.Opponent.BoardZone.Interactable.Count(m => Alive(m) && !m.CantBeTargetedBySpells && !m.CantBeTargetedByOpponents) >= 2;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_316/v1",
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.PlayTargetOrBoard, SelectorSide.Enemy,
                            cardType: CardType.MINION, groupKey: "fight", ifEmpty: EmptySelectorAction.StopRecipe)),
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                            cardType: CardType.MINION, groupKey: "fight", excludeEarlierPicks: true, ifEmpty: EmptySelectorAction.StopRecipe)),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var picks = g.Resolution.CurrentEffect.SelectedInGroup;
                            if (picks.Length != 2
                                || g.IdEntityDic[picks[0]] is not Minion first
                                || g.IdEntityDic[picks[1]] is not Minion second
                                || first.Id == second.Id || !Alive(first) || !Alive(second))
                                return;
                            ForcedAttack(first.Controller, first, second);
                            g.DeathProcessingAndAuraUpdate();
                            foreach (var m in new[] { first, second })
                                if (m.IsDead || m.Zone?.Type == Zone.GRAVEYARD)
                                    AddToHand(c, m.Card, s);
                        }))
                };
            });

            // ETC_332 Dreamboat (2, 1/2 Naga): Battlecry: Restore #3 Health to all other friendly minions. Gain +1/+1 for each one Overhealed.
            R(90952, "ETC_332", card => SetPower(card, (g, c, s, t, k) =>
            {
                var others = c.BoardZone.Interactable.Where(m => m.Id != s.Id && Alive(m)).Cast<ICharacter>().ToArray();
                int overhealed = HealingRules.HealAndCountOverheals((IPlayable)s, others, 3);
                for (int i = 0; i < overhealed; i++) Buff(g, s, (IPlayable)s, "ETC_332e");
            }));
            R(102181, "ETC_332e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_334 Heartbreaker Hedanis (4, 4/8): Battlecry: Deal 4 damage to this minion. Overheal: Deal 5 damage to a random enemy.
            R(90956, "ETC_334", card =>
            {
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.SOURCE) };
                OverhealRules.Register(card, HedanisOverheal);
            });

            // ETC_335 Love Everlasting (3): Your first spell each turn costs (2) less. Lasts until you don't play a spell on your turn.
            R(90959, "ETC_335", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_335e", EntityType.CONTROLLER) });
            R(90960, "ETC_335e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => p is Spell && !p.Controller.CardsPlayedThisTurn.Any(x => x.Type == CardType.SPELL)),
                    Restless = true
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && !c.CardsPlayedThisTurn.Any(x => x.Type == CardType.SPELL))
                            e.Remove();
                    })
                }
            });

            // ETC_338 Power Chord: Synchronize (2): Choose a minion. Add a copy of it to your hand. Finale: Give both +1/+2.
            R(91067, "ETC_338", card =>
            {
                Target(card);
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    bool finale = FinaleRules.IsActive(s);
                    var copy = AddToHand(c, m.Card, s);
                    if (!finale) return;
                    Buff(g, s, m, "ETC_338e");
                    if (copy != null) Buff(g, s, copy, "ETC_338e");
                });
            });
            R(91505, "ETC_338e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // ETC_339 Heartthrob (3, 2/5 Undead): Overheal: Summon a random minion with Cost equal to the amount Overhealed.
            R(91079, "ETC_339", card => OverhealRules.Register(card, HeartthrobOverheal));

            // ETC_449 Fan Club (1, Location): Restore #3 Health to all friendly characters.
            R(97403, "ETC_449", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        var friends = new ICharacter[] { c.Hero }.Concat(c.BoardZone.Interactable.Where(Alive)).ToArray();
                        HealingRules.Heal((IPlayable)s, friends, 3);
                    })
                }
            });

            // JAM_022 Deafen (1): Silence a minion. Combo: Also deal $2 damage to it.
            R(98377, "JAM_022", card =>
            {
                Target(card);
                card.Power = new Power
                {
                    PowerTask = new SilenceTask(EntityType.TARGET),
                    ComboTask = ComplexTask.Create(new SilenceTask(EntityType.TARGET), new DamageTask(2, EntityType.TARGET, true))
                };
            });

            // JAM_023 Plagiarizarrr (3, 4/3 Pirate): Battlecry: Get a copy of the top card of your opponent's deck.
            R(95825, "JAM_023", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c.Opponent.DeckZone.TopCard is IPlayable top && !c.HandZone.IsFull)
                    Generic.Copy(c, s, top, Zone.HAND);
            }));

            // JAM_024 Ambient Lightspawn (4, 3/4 Elemental): Finale and Overheal: Give another random friendly minion +2/+2.
            R(97579, "JAM_024", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s) && RandomFriendly(g, c, s) is Minion m)
                        Buff(g, s, m, "JAM_024e");
                });
                OverhealRules.Register(card, AmbientLightspawnOverheal);
            });
            R(98445, "JAM_024e", card => Enchant(card, Effects.AttackHealth_N(2)));

            // JAM_025 Funnel Cake (2): Restore #3 Health to a minion and its neighbors. For each one Overhealed, refresh a Mana Crystal.
            R(95394, "JAM_025", card =>
            {
                Target(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    var targets = new List<ICharacter> { m };
                    targets.AddRange(m.GetAdjacentMinions().Where(Alive));
                    int over = HealingRules.HealAndCountOverheals((IPlayable)s, targets, 3);
                    RefreshMana(c, over);
                });
            });

            // JAM_027 Fanboy (2, 2/2): Choose One - Give a friendly minion +2 Attack and Rush; or +2 Health and Lifesteal.
            ChooseOneOptions.Overrides["JAM_027"] = new[] { "JAM_027a", "JAM_027b" };
            R(98413, "JAM_027", card => card.Power = new Power());
            R(98414, "JAM_027a", card => { Target(card, friendly: true, optional: true); card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_027ae", EntityType.TARGET) }; });
            R(98628, "JAM_027ae", card => Enchant(card, Effects.Attack_N(2), Effects.Rush));
            R(98415, "JAM_027b", card => { Target(card, friendly: true, optional: true); card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_027be", EntityType.TARGET) }; });
            R(98629, "JAM_027be", card => Enchant(card, Effects.Health_N(2), Effects.Lifesteal));

            // =========================== ROGUE (13) ===========================

            // ETC_072 Beatboxer (3, 4/3 Mech): Combo: Deal 4 damage randomly split among all enemies.
            R(90561, "ETC_072", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var enemies = Enemies(c);
                        if (enemies.Length == 0) break;
                        enemies[g.Random.Next(enemies.Length)].TakeDamage((IPlayable)s, 1);
                    }
                })
            });

            // ETC_073 Rhyme Spinner (3, 1/3): Rush. Combo: Gain +1/+1 for each other Combo card you've played this game.
            R(90572, "ETC_073", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    ComboTask = new CustomTask((g, c, s, t, k) =>
                    {
                        int n = PriorPlays(g, c, s).Count(f => f.DefinitionKnown && f.Definition.ReadDefinition()?[GameTag.COMBO] > 0);
                        for (int i = 0; i < n; i++) Buff(g, s, (IPlayable)s, "ETC_073e");
                    })
                };
            });
            R(90576, "ETC_073e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_074 Mixtape (1): Discover a copy of a card your opponent played this game.
            R(90583, "ETC_074", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_074/v1",
                        DiscoverOf(MixtapeOffers),
                        new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
                };
            });

            // ETC_075 Mic Drop (3): Draw 2 cards. Finale: Give your weapon +2 Attack.
            R(90586, "ETC_075", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    bool finale = FinaleRules.IsActive(s);
                    for (int i = 0; i < 2; i++) Generic.Draw(c);
                    if (finale && c.Hero.Weapon is Weapon w) Buff(g, s, w, "ETC_075e");
                });
            });
            R(97861, "ETC_075e", card => Enchant(card, Effects.Attack_N(2)));

            // ETC_076 Breakdance (1): Return a friendly minion to your hand. Summon a Dancer with its stats and Rush.
            R(90591, "ETC_076", card =>
            {
                Target(card, friendly: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m || !Alive(m)) return;
                    int atk = m.AttackDamage, hp = m.Health;
                    Generic.ReturnToHandBlock(c, m);
                    SummonWithStats(g, c, Cards.FromId("ETC_076t"), atk, hp, s);
                });
            });
            R(90593, "ETC_076t");

            // ETC_077 Disc Jockey (2, 4/1 Mech): Combo: Add a random Combo card to your hand.
            R(90600, "ETC_077", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, k) =>
                {
                    var combo = RandomPoolCard(g, c, PoolDestination.Hand, s, x => x[GameTag.COMBO] > 0);
                    if (combo != null) AddToHand(c, combo, s);
                })
            });

            // ETC_078 MC Blingtron (5, 5/5 Mech): Battlecry: Both players equip 1/2 Microphones. Your opponent's increases all damage they take by 1!
            R(90603, "ETC_078", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new WeaponTask("ETC_078t2"), new WeaponTask("ETC_078t", true))
            });
            R(94858, "ETC_078t", card => card.Tags[FestivalHandRules.ExtraHeroDamageTaken] = 1);
            R(96957, "ETC_078t2");
            R(94859, "ETC_078e2", card => Enchant(card));

            // ETC_079 Bounce Around (ft. Garona) (3): Return all friendly minions to your hand. They cost (1) this turn.
            R(90606, "ETC_079", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.BoardZone.Interactable.Where(Alive).ToArray())
                    if (Generic.ReturnToHandBlock(c, m))
                        CostRules.SetCostThisTurn(m, 1);
            }));
            R(90983, "ETC_079e", card => OneTurn(card, Effects.SetCost(1)));

            // ETC_518 Record Scratcher (3, 3/2 Weapon): Deathrattle: Refresh @ Mana Crystals. (Play Combo cards while equipped to improve!)
            R(90356, "ETC_518", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.PLAY_CARD, TriggerSource.FRIENDLY, new SelfCondition(p => p.Card[GameTag.COMBO] > 0)),
                DeathrattleTask = new CustomTask((g, c, s, t, k) => RefreshMana(c, Math.Max(1, Num1(s))))
            });

            // ETC_717 Harmonic Hip Hop / ETC_717t Dissonant Hip Hop (2): Deal $1 damage + weapon +3 Atk <-> Deal $3 + weapon +1 Atk.
            R(88403, "ETC_717", card =>
            {
                Target(card, anyCharacter: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    new DamageTask(1, EntityType.TARGET, true).Process(g, c, s, t, k);
                    if (c.Hero.Weapon is Weapon w) Buff(g, s, w, "ETC_717e");
                });
            });
            R(88404, "ETC_717e", card => Enchant(card, Effects.Attack_N(3)));
            R(90921, "ETC_717t", card =>
            {
                Target(card, anyCharacter: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, t, k);
                    if (c.Hero.Weapon is Weapon w) Buff(g, s, w, "ETC_717te");
                });
            });
            R(90841, "ETC_717te", card => Enchant(card, Effects.Attack_N(1)));
            FestivalHandRules.RegisterHarmonicPair("ETC_717", "ETC_717t");

            // JAM_019 Rhythmdancer Risa (4, 3/5): Rush. After your hero attacks, return this to your hand and set its Cost to (1).
            R(94802, "JAM_019", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me) && Generic.ReturnToHandBlock(c, me))
                            Buff(g, me, me, "JAM_019e");
                    })
                }
            });
            R(94807, "JAM_019e", card => Enchant(card, Effects.SetCost(1)));

            // JAM_020 Tough Crowd (3, 2/1 Demon): Outcast: Return a minion to its owner's hand.
            R(95374, "JAM_020", card =>
            {
                Target(card, optional: true);
                PoweredAim.Register(card, whilePowered: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (OutcastRules.PlayedFromEdge((IPlayable)s) && t is Minion m && Alive(m))
                        Generic.ReturnToHandBlock(m.Controller, m);
                });
            });

            // JAM_021 One Hit Wonder (2, 2/1 Undead): Rush. Combo: Gain Poisonous.
            R(95377, "JAM_021", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Minion m) m[GameTag.POISONOUS] = 1;
                })
            });
        }

        private static void HedanisOverheal(Game g, Controller c, Minion self, int excess)
        {
            var enemies = Enemies(c);
            if (enemies.Length > 0)
                enemies[g.Random.Next(enemies.Length)].TakeDamage(self, 5);
        }

        private static void HeartthrobOverheal(Game g, Controller c, Minion self, int excess)
        {
            var pick = RandomPoolCard(g, c, PoolDestination.Summon, self, x => x.Type == CardType.MINION && x.Cost == excess);
            if (pick != null) Summon(g, c, pick, self);
        }

        private static void AmbientLightspawnOverheal(Game g, Controller c, Minion self, int excess)
        {
            if (RandomFriendly(g, c, self) is Minion m)
                Buff(g, self, m, "JAM_024e");
        }

        private static Card[] MixtapeOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            Sample(g, g.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == c.Opponent.Id && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition()), 3);
    }
}
