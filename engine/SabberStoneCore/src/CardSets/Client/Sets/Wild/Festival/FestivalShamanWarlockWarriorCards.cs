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
    internal static class FestivalShamanWarlockWarriorCards
    {
        private static readonly string[] Movements =
        {
            "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t6", "ETC_085t7", "ETC_085t8"
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbf, string id, Action<Card> cfg = null) => Register(register, dbf, id, cfg);

            // =========================== SHAMAN (12) ===========================

            // ETC_356 Altered Chord (5): Lifesteal. Deal $6 damage to a minion. Costs (3) less if you're Overloaded.
            R(92222, "ETC_356", card =>
            {
                Target(card);
                card.PoweredUpWhen(OverloadedReady);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => Overloaded(p.Controller) ? 3 : 0),
                    PowerTask = new DamageTask(6, EntityType.TARGET, true)
                };
            });

            // ETC_357 Brass Elemental (4, 3/3 Elemental): Rush, Divine Shield, Taunt, Windfury.
            R(92225, "ETC_357");

            // ETC_358 Saxophone Soloist (1, 1/2 Murloc): Battlecry: If you control no other minions, add a Saxophone Soloist to your hand.
            R(92227, "ETC_358", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (Soloist(c, s)) AddToHand(c, ((IPlayable)s).Card, s);
                });
            });

            // ETC_359 Flowrider (1, 2/1 Naga): Battlecry: If you're Overloaded, Discover a spell from your deck.
            R(92228, "ETC_359", card =>
            {
                card.PoweredUpWhen(OverloadedReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/ETC_359/v1",
                        new CustomTask((g, c, s, t, k) => k.Playables = Overloaded(c) ? new[] { (IPlayable)s } : Array.Empty<IPlayable>()),
                        new ConditionTask(EntityType.STACK, new SelfCondition(_ => true)),
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw, markDiscover: true))
                };
            });

            // ETC_362 JIVE, INSECT! (5): Transform a minion into Ragnaros the Firelord. Overload: (2)
            R(92232, "ETC_362", card =>
            {
                Target(card);
                card.Power = new Power { PowerTask = new TransformTask("EX1_298", EntityType.TARGET) };
            });

            // ETC_367 Melomania (0): Each time you play a minion this turn, add a random Shaman spell to your hand.
            R(92276, "ETC_367", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_367e", EntityType.CONTROLLER) });
            R(94806, "ETC_367e", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            IEntity origin = s is Enchantment me ? (IEntity)me.Creator ?? s : s;
                            var sp = RandomPoolCard(g, c, PoolDestination.Hand, origin, x => x.Type == CardType.SPELL && CardClassRules.IsClassCard(x, CardClass.SHAMAN));
                            if (sp != null) AddToHand(c, sp, s);
                        })
                    },
                    new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task })
            });

            // ETC_369 Chill Vibes (3): Restore #8 Health. Finale: Summon a 3/3 Elemental with Taunt.
            R(92325, "ETC_369", card =>
            {
                Target(card, anyCharacter: true);
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is ICharacter target) HealingRules.Heal((IPlayable)s, new[] { target }, 8);
                    if (FinaleRules.IsActive(s)) Summon(g, c, Cards.FromId("ETC_369t"), s);
                });
            });
            R(97075, "ETC_369t");

            // ETC_370 Pack the House (7): Summon a random 6, 5, 4, and 3-Cost minion. Overload: (2)
            R(92335, "ETC_370", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (int cost in new[] { 6, 5, 4, 3 })
                {
                    var m = RandomPoolCard(g, c, PoolDestination.Summon, s, x => x.Type == CardType.MINION && x.Cost == cost);
                    if (m != null) Summon(g, c, m, s);
                }
            }));

            // ETC_371 Inzah (5, 5/5): Battlecry: For the rest of the game, your Overload cards cost (1) less.
            R(92338, "ETC_371", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("ETC_371e1", EntityType.CONTROLLER) });
            R(102180, "ETC_371e1", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, "ETC_371e2") { Condition = new SelfCondition(p => p.Card[GameTag.OVERLOAD] > 0) }
            });
            R(98429, "ETC_371e2", card => Enchant(card, Effects.ReduceCost(1)));

            // ETC_813 Jazz Bass (3, 3/2 Weapon): Deathrattle: Your next spell costs (@) less. (Overload while equipped to improve!)
            R(90781, "ETC_813", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.OVERLOAD, TriggerSource.FRIENDLY),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int discount = Math.Max(1, Num1(s));
                    var actor = Enchantment.GetInstance(c, s as IPlayable, c, Cards.FromId("ETC_813e"));
                    CostRules.AddNextCardRule(c, cardType: CardType.SPELL, reduction: discount, enchantmentId: actor.Id);
                })
            });
            R(90791, "ETC_813e", card => Enchant(card));
            R(96984, "ETC_813e2", card => Enchant(card, Effects.ReduceCost(1)));

            // JAM_011 Horn of the Windlord (6, 3/4 Weapon): Windfury. Whenever your hero attacks a minion, set its stats to 3/3.
            R(95350, "JAM_011", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion m && Alive(m)) Buff(g, s, m, "JAM_011e");
                    })
                }
            });
            R(96980, "JAM_011e", card => Enchant(card, Effects.SetAttackHealth(3)));

            // JAM_012 Remixed Totemcarver (3, 3/2) + t..t4
            R(95454, "JAM_012");
            R(95455, "JAM_012t", card => card.Power = new Power { PowerTask = new SummonTask("ETC_105", SummonSide.RIGHT) });
            R(95826, "JAM_012t2", card => card.Power = new Power { PowerTask = new SummonTask("EX1_575", SummonSide.RIGHT) });
            R(95827, "JAM_012t3", card => card.Power = new Power { PowerTask = new SummonTask("EX1_565", SummonSide.RIGHT) });
            R(95828, "JAM_012t4", card => card.Power = new Power { PowerTask = new SummonTask("JAM_010", SummonSide.RIGHT) });
            FestivalHandRules.RegisterRemixed("JAM_012", "JAM_012t", "JAM_012t2", "JAM_012t3", "JAM_012t4");

            // =========================== WARLOCK (13) ===========================

            // ETC_034 Opera Soloist (5, 4/6 Demon): Battlecry: If you control no other minions, deal 3 damage to all enemy minions.
            R(87681, "ETC_034", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!Soloist(c, s)) return;
                    foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(Alive).ToArray())
                        enemy.TakeDamage((IPlayable)s, 3);
                });
            });

            // ETC_068 Baritone Imp (2, 2/2 Demon): Battlecry: Take Fatigue damage. Gain that much Attack and Health.
            R(90439, "ETC_068", card => SetPower(card, (g, c, s, t, k) =>
            {
                int dmg = Generic.TakeFatigue(c);
                if (dmg > 0 && s is Minion me && Alive(me)) Buff(g, me, me, "ETC_068e", dmg, dmg);
            }));
            R(90986, "ETC_068e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // ETC_069 Crescendo (2): Take Fatigue damage. Deal that much damage to all enemies.
            R(90440, "ETC_069", card => SetPower(card, (g, c, s, t, k) =>
            {
                int dmg = Generic.TakeFatigue(c);
                if (dmg <= 0) return;
                new DamageTask(dmg, EntityType.ENEMIES, true).Process(g, c, s, t, k);
            }));

            // ETC_070 Crazed Conductor (4, 3/4): Battlecry: Take Fatigue damage. Summon that many 3/3 Imps.
            R(90461, "ETC_070", card => SetPower(card, (g, c, s, t, k) =>
            {
                int dmg = Generic.TakeFatigue(c);
                for (int i = 0; i < dmg; i++) Summon(g, c, Cards.FromId("ETC_070t"), s);
            }));
            R(90988, "ETC_070t");

            // ETC_071 Rin, Orchestrator of Doom (5, 3/6): Taunt. Deathrattle: Both players draw 2 cards, discard 2 cards, and destroy the top 2 cards of their deck.
            R(90463, "ETC_071", card => SetDeathrattle(card, (g, c, s, t, k) =>
            {
                foreach (var p in new[] { c, c.Opponent })
                {
                    for (int i = 0; i < 2; i++) Generic.Draw(p);
                    for (int i = 0; i < 2 && p.HandZone.Count > 0; i++)
                        Generic.DiscardBlock(p, p.HandZone[g.Random.Next(p.HandZone.Count)]);
                    for (int i = 0; i < 2 && p.DeckZone.Count > 0; i++)
                        p.GraveyardZone.Add(p.DeckZone.Remove(p.DeckZone.TopCard));
                }
            }));

            // ETC_081 Void Virtuoso (1, 1/3 Demon): During your turn, your hero is Immune.
            R(90854, "ETC_081", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HERO, "ETC_081e")
                {
                    Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller),
                    Restless = true
                }
            });
            R(90987, "ETC_081e", card => Enchant(card, Effects.Immune));

            // ETC_082 Dirge of Despair (6): Deal $3 damage to a character. If it dies, summon a Demon from your deck.
            R(90993, "ETC_082", card =>
            {
                Target(card, anyCharacter: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not ICharacter target) return;
                    new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, target, k);
                    if (target.IsDead || target.ToBeDestroyed)
                        SummonFromDeck(g, c, s, p => p is Minion && p.Card.IsRace(Race.DEMON));
                });
            });

            // ETC_083 Demonic Dynamics (2): Discover 2 Demons. Finale: Give them +1/+2.
            R(90994, "ETC_083", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_083/v1",
                        DiscoverOf(DemonOffers),
                        new CustomTask(DeliverDemonWithFinaleBuff),
                        DiscoverOf(DemonOffers),
                        new CustomTask(DeliverDemonWithFinaleBuff))
                };
            });
            R(90995, "ETC_083e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // ETC_084 Felstring Harp (1, 0/3 Weapon): Whenever your hero would take damage on your turn, restore #2 Health instead. Lose 1 Durability.
            R(90996, "ETC_084", card => FestivalHandRules.RegisterHeroDamageReplacementWeapon(card, (hero, weapon, damage) =>
            {
                if (hero.Game.CurrentPlayer != hero.Controller) return false;
                LoseDurability(weapon);
                HealingRules.Heal(weapon, new[] { hero }, 2);
                return true;
            }));

            // ETC_085 Symphony of Sins (5): Discover and play a Movement. Shuffle the other 6 into your deck.
            R(91001, "ETC_085", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("client/ETC_085/v1",
                    DiscoverOf(MovementOffers),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        string pickedId = null;
                        IPlayable picked = null;
                        if (k?.Playables != null && k.Playables.Count > 0)
                        {
                            picked = k.Playables[k.Playables.Count - 1];
                            pickedId = picked.Card.Id;
                            k.Playables = Array.Empty<IPlayable>();
                        }
                        if (picked is Spell mov)
                        {
                            if (mov.Zone == c.SetasideZone) c.SetasideZone.Remove(mov);
                            AutoPlayRules.Play(mov, s);
                        }
                        foreach (string id in Movements)
                            if (!string.Equals(id, pickedId, StringComparison.Ordinal))
                                Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId(id)));
                    }))
            });
            R(91002, "ETC_085e", card => Enchant(card, Effects.ReduceCost(6)));
            R(94382, "ETC_085e2", card => Enchant(card, Effects.AttackHealth_N(6)));
            R(91963, "ETC_085t", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 6 && c.Opponent.DeckZone.Count > 0; i++)
                    c.Opponent.SetasideZone.Add(c.Opponent.DeckZone.Remove(c.Opponent.DeckZone.TopCard));
            }));
            R(91964, "ETC_085t2", card => SetPower(card, (g, c, s, t, k) =>
            {
                var minions = c.DeckZone.OfType<Minion>().ToArray();
                if (minions.Length == 0) return;
                int max = minions.Max(m => m.Cost);
                if (DrawWhere(g, c, p => p is Minion && p.Cost == max) is IPlayable drawn)
                    Buff(g, s, drawn, "ETC_085e");
            }));
            R(91965, "ETC_085t3", card => card.Power = new Power { PowerTask = new DamageTask(6, EntityType.ALL, true) });
            R(94743, "ETC_085t4", card => SetPower(card, (g, c, s, t, k) =>
            {
                var handM = c.HandZone.Where(p => p is Minion).ToArray();
                if (handM.Length > 0) Buff(g, s, handM[g.Random.Next(handM.Length)], "ETC_085e2");
                var deckM = c.DeckZone.Where(p => p is Minion).ToArray();
                if (deckM.Length > 0) Buff(g, s, deckM[g.Random.Next(deckM.Length)], "ETC_085e2");
                var boardM = c.BoardZone.Interactable.Where(Alive).ToArray();
                if (boardM.Length > 0) Buff(g, s, boardM[g.Random.Next(boardM.Length)], "ETC_085e2");
            }));
            R(92042, "ETC_085t6", card => card.Power = new Power { PowerTask = new DamageTask(6, EntityType.OP_HERO, true) });
            R(94744, "ETC_085t7", card => card.Power = new Power { PowerTask = new DrawTask(6) });
            R(94745, "ETC_085t8", card => card.Power = new Power { PowerTask = new SummonTask("ETC_t8t", SummonSide.SPELL) });
            R(94746, "ETC_t8t");

            // JAM_030 Fanottem, Lord of the Opera (30, 15/15): Taunt, Lifesteal. This card's Cost is equal to the amount of cards in your deck.
            R(95404, "JAM_030", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone.Count, EffectOperator.SET)
            });

            // JAM_031 Reverberations (3): Summon a copy of a minion. Each one dies after taking damage.
            R(98417, "JAM_031", card =>
            {
                Target(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m || !Alive(m)) return;
                    Minion copy = !c.BoardZone.IsFull ? Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true) as Minion : null;
                    Buff(g, s, m, "JAM_031e");
                    if (copy != null && Alive(copy))
                        Buff(g, s, copy, "JAM_031e");
                });
            });
            R(98418, "JAM_031e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Minion m && Alive(m))
                            m.Destroy();
                    })
                }
            });

            // JAM_032 Fiddlefire Imp (3, 3/3 Demon): Battlecry: Add a random Fire Mage and Fire Warlock spell to your hand.
            R(94852, "JAM_032", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var cls in new[] { CardClass.MAGE, CardClass.WARLOCK })
                {
                    var sp = RandomPoolCard(g, c, PoolDestination.Hand, s, x => x.Type == CardType.SPELL && x[SpellSchoolTag] == SchoolFire && CardClassRules.IsClassCard(x, cls));
                    if (sp != null) AddToHand(c, sp, s);
                }
            }));
            R(98828, "JAM_032e", card => Enchant(card));

            // =========================== WARRIOR (14) ===========================

            // ETC_035 Drum Soloist (5, 5/5 Dragon): Taunt. Battlecry: If you control no other minions, gain +2/+2 and Rush.
            R(87682, "ETC_035", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!Soloist(c, s) || s is not Minion me) return;
                    Buff(g, me, me, "ETC_035e");
                    me.IsRush = true;
                });
            });
            R(87683, "ETC_035e", card => Enchant(card, Effects.AttackHealth_N(2)));

            // ETC_121 Rock Master Voone (3, 4/3): Battlecry: Copy each minion of a different type in your hand.
            R(94248, "ETC_121", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in OfDifferentTypes(g, c.HandZone.Where(p => p is Minion), p => p.Card))
                    if (!c.HandZone.IsFull) Generic.Copy(c, s, m, Zone.HAND);
            }));

            // ETC_355 Razorfen Rockstar (1, 1/3 Quilboar): After you gain Armor, gain 2 more.
            R(91888, "ETC_355", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ARMOR)
                {
                    TriggerSource = TriggerSource.HERO,
                    Condition = new SelfCondition(p => p.Controller[FestivalHandRules.BonusArmorGaining] == 0),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || !Alive(me)) return;
                        c[FestivalHandRules.BonusArmorGaining] = 1;
                        try { c.Hero.GainArmor(me, 2); }
                        finally { c[FestivalHandRules.BonusArmorGaining] = 0; }
                    })
                }
            });

            // ETC_363 Verse Riff (1): Give your hero +2 Attack this turn. Gain 2 Armor. Finale: Play your last Riff.
            R(92266, "ETC_363", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    Buff(g, s, c.Hero, "ETC_363e");
                    c.Hero.GainArmor((IPlayable)s, 2);
                    RunLastRiffIfFinale(g, c, s);
                });
            });
            R(92269, "ETC_363e", card => OneTurn(card, Effects.Attack_N(2)));
            R(98716, "ETC_363e2", card => Enchant(card));

            // ETC_364 Chorus Riff (3): Draw a minion. Give it +3/+3. Finale: Play your last Riff.
            R(92267, "ETC_364", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (DrawWhere(g, c, p => p is Minion) is IPlayable drawn) Buff(g, s, drawn, "ETC_364e");
                    RunLastRiffIfFinale(g, c, s);
                });
            });
            R(97347, "ETC_364e", card => Enchant(card, Effects.AttackHealth_N(3)));

            // ETC_365 Bridge Riff (5): Summon a 3/4 Rocker with Taunt and a 4/3 with Rush. Finale: Play your last Riff.
            R(92268, "ETC_365", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    Summon(g, c, Cards.FromId("ETC_365t"), s);
                    Summon(g, c, Cards.FromId("ETC_365t2"), s);
                    RunLastRiffIfFinale(g, c, s);
                });
            });
            R(92271, "ETC_365t");
            R(92270, "ETC_365t2");

            // ETC_372 Roaring Applause (2): Draw a card. Repeat for each minion of a different type you control.
            R(92340, "ETC_372", card => SetPower(card, (g, c, s, t, k) =>
            {
                int n = 1 + OfDifferentTypes(g, c.BoardZone.Interactable.Where(Alive), m => m.Card).Count;
                for (int i = 0; i < n; i++) Generic.Draw(c);
            }));

            // ETC_408 Power Slider (3, 2/3): Rush. Battlecry: Gain +1/+1 for each minion of a different type you've played this game.
            R(90541, "ETC_408", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    int n = DifferentTypesPlayed(g, c, s);
                    for (int i = 0; i < n; i++) Buff(g, s, (IPlayable)s, "ETC_408e");
                });
            });
            R(98435, "ETC_408e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_417 Blackrock 'n' Roll (5): Give all minions in your deck Attack and Health equal to their Cost.
            R(90678, "ETC_417", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.DeckZone.Where(p => p is Minion).ToArray())
                    Buff(g, s, m, "ETC_417e", m.Cost, m.Cost);
            }));
            R(94247, "ETC_417e", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // ETC_520 Kodohide Drumkit (4, 3/2 Weapon): Deathrattle: Deal @ damage to all minions. (Gain Armor while equipped to improve!)
            R(90359, "ETC_520", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.ARMOR, TriggerSource.HERO),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int dmg = Math.Max(1, Num1(s));
                    foreach (var m in g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable).Where(Alive).ToArray())
                        m.TakeDamage((IPlayable)s, dmg);
                })
            });

            // JAM_013 Jam Session (2): Give a friendly minion +3/+3. Deal $1 damage to all other minions. Overload: (1)
            R(96628, "JAM_013", card =>
            {
                Target(card, friendly: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    Buff(g, s, m, "JAM_013e");
                    int dmg = SpellDamageRules.Amount((IPlayable)s, 1);
                    foreach (var other in g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable)
                        .Where(x => x.Id != m.Id && Alive(x)).ToArray())
                        other.TakeDamage((IPlayable)s, dmg);
                });
            });
            R(102169, "JAM_013e", card => Enchant(card, Effects.AttackHealth_N(3)));

            // JAM_014 Backstage Bouncer (4, 4/5 Beast): Taunt. Battlecry: Transform a friendly minion into a copy of this.
            R(94821, "JAM_014", card =>
            {
                Target(card, friendly: true, optional: true);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is Minion m && s is Minion me && m.Id != me.Id && Alive(m))
                        new TransformCopyTask().Process(g, c, m, me);
                });
            });

            // JAM_015 Remixed Tuning Fork (2, 2/2 Weapon) + t, t2, t3, t4
            R(95408, "JAM_015");
            R(95409, "JAM_015t", card => card.Power = new Power { PowerTask = new AddEnchantmentTask("JAM_015e", EntityType.SOURCE) });
            R(95416, "JAM_015e", card => Enchant(card, Effects.Attack_N(2)));
            R(95410, "JAM_015t2", card => card.Power = new Power { PowerTask = new ArmorTask(5) });
            R(95411, "JAM_015t3", card => card.Tags[CombatRules.Cleave] = 1);
            R(95412, "JAM_015t4", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/JAM_015t4/v1",
                    DiscoverOf(TauntMinionOffers),
                    new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
            });
            FestivalHandRules.RegisterRemixed("JAM_015", "JAM_015t", "JAM_015t2", "JAM_015t3", "JAM_015t4");

            // JAM_017 Through Fel and Flames (0): Give a minion Rush. Finale: And +1/+1.
            R(94820, "JAM_017", card =>
            {
                Target(card);
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    m.IsRush = true;
                    if (FinaleRules.IsActive(s)) Buff(g, s, m, "JAM_017e");
                });
            });
            R(98426, "JAM_017e", card => Enchant(card, Effects.AttackHealth_N(1)));
        }

        private static Card[] DemonOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.MINION && x.IsRace(Race.DEMON));

        private static void DeliverDemonWithFinaleBuff(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var picked = DeliverPickedToHand(c, k);
            if (picked != null && FinaleRules.IsActive(s))
                Buff(g, s, picked, "ETC_083e");
        }

        private static Card[] MovementOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            Sample(g, Movements.Select(Cards.FromId), 3);

        private static Card[] TauntMinionOffers(Game g, Controller c, IEntity s, TaskStack k) =>
            DiscoverPoolOffers(g, c, s, x => x.Type == CardType.MINION && x[GameTag.TAUNT] > 0);
    }
}
