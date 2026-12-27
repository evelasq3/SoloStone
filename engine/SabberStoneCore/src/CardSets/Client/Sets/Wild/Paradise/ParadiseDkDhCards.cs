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
    internal static class ParadiseDkDhCards
    {
        internal static void Apply(RegisterCard register)
        {
            // ======================== DEATH KNIGHT ========================

            // [VAC_402] Frostbitten Freebooter (3) — Deathrattle: Freeze 3 random enemies. Any that were already Frozen take 5 damage instead.
            register(106497, "VAC_402", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var picked = Sample(g, LivingEnemies(c), 3)
                        .Select(ch => (Target: ch, WasFrozen: ch.IsFrozen)).ToList();
                    foreach (var (target, wasFrozen) in picked)
                    {
                        if (target.IsDead || target.ToBeDestroyed) continue;
                        if (wasFrozen)
                            new DamageTask(5, EntityType.TARGET, false).Process(g, c, s, target, k);
                        else
                            ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, target, k);
                    }
                })
            });

            // [VAC_425] Horizon's Edge (4, Location) — Deal 3 damage randomly split among all enemies. After a friendly minion dies, reopen this.
            register(107719, "VAC_425", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask((g, c, s, t, k) => RandomEnemyHits(g, c, s, 3, 1, false))
                },
                Trigger = ReopenLocationTrigger(TriggerType.DEATH, TriggerSource.MINIONS_EXCEPT_SELF)
            });

            // [VAC_426] Eliza Goreblade (4) — Deathrattle: For the rest of the game, your minions have +1 Attack.
            register(107720, "VAC_426", card => card.Power = new Power
            {
                DeathrattleTask = new AddEnchantmentTask("VAC_426e", EntityType.CONTROLLER)
            });
            register(108860, "VAC_426e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD, "VAC_426e2")
            });
            register(110459, "VAC_426e2", card => Enchant(card, Effects.Attack_N(1)));

            // [VAC_427] Corpsicle (2) — Deal $3 damage. Spend 3 Corpses to return this to your hand at the end of your turn.
            register(107775, "VAC_427", card =>
            {
                TargetAny(card);
                card.PoweredUpWhen(HasThreeCorpses);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            if (CorpseRules.TrySpend(c, 3, s))
                                Buff(g, s, c, "VAC_427e");
                        }))
                };
            });
            register(111611, "VAC_427e", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        AddToHand(c, s, Cards.FromId("VAC_427"));
                        if (s is Enchantment e) e.Remove();
                    })
                }
            });

            // [VAC_429] Snow Shredder (4) — Costs (1) if a character is Frozen.
            register(107790, "VAC_429", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                    new SelfCondition(p => AllLivingCharacters(p.Controller).Any(ch => ch.IsFrozen)))
            });

            // [VAC_436] Brittlebone Buccaneer (2) — Whenever you play a Deathrattle minion, give it Reborn.
            register(107920, "VAC_436", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var played = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Minion;
                        if (played != null && played != s) played[GameTag.REBORN] = 1;
                    })
                }
            });

            // [VAC_437] Buttons (4) — (Tourist off-class deckbuilding excluded.) Battlecry: Draw a spell of each spell school.
            register(107926, "VAC_437", card => SetPower(card, (g, c, s, t, k) =>
            {
                var schools = c.DeckZone.Where(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] > 0)
                    .Select(p => p.Card[GameTag.SPELL_SCHOOL]).Distinct().ToList();
                foreach (int school in Sample(g, schools, schools.Count))
                    DrawOne(g, c, p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == school);
            }));

            // [VAC_445] Ghouls' Night (4) — Summon five 1/1 Ghouls that attack random enemies.
            register(108436, "VAC_445", card => SetPower(card, (g, c, s, t, k) =>
            {
                var ghouls = new List<Minion>();
                for (int i = 0; i < 5 && !c.BoardZone.IsFull; i++)
                {
                    var m = Summon(g, c, Cards.FromId("VAC_445t"), s);
                    if (m != null) ghouls.Add(m);
                }
                foreach (var ghoul in ghouls)
                {
                    if (ghoul.IsDead || ghoul.ToBeDestroyed || ghoul.Zone != c.BoardZone) continue;
                    var enemies = LivingEnemies(c);
                    if (enemies.Count == 0) break;
                    ForceAttack(ghoul, Pick(g, enemies));
                    g.DeathProcessingAndAuraUpdate();
                }
            }));
            register(108437, "VAC_445t");

            // [VAC_513] Slippery Slope (2) — Freeze a character. Draw a card for each Frozen character.
            register(105854, "VAC_513", card =>
            {
                TargetAny(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is ICharacter target) ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, target, k);
                    int frozen = AllLivingCharacters(c).Count(ch => ch.IsFrozen);
                    for (int i = 0; i < frozen; i++) Generic.Draw(c);
                });
            });

            // [VAC_514] Dreadhound Handler (2) — Rush. Deathrattle: Summon a 1/1 Dreadhound with Reborn.
            register(105855, "VAC_514", card => card.Power = new Power { DeathrattleTask = new SummonTask("VAC_514t") });
            register(111484, "VAC_514t");

            // [WORK_010] Travel Security (6) — Taunt. Deathrattle: Summon a random 8-Cost minion.
            register(110762, "WORK_010", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                    Summon(g, c, RandomMinionOfCost(g, c, s, 8), s))
            });

            // [WORK_028] Eternal Layover (4) — Give ALL minions Reborn, then destroy all minions.
            register(112372, "WORK_028", card => SetPower(card, (g, c, s, t, k) =>
            {
                var all = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                foreach (var m in all) m[GameTag.REBORN] = 1;
                foreach (var m in all) if (!m.ToBeDestroyed) m.Destroy();
            }));

            // [WORK_070] Soul Searching (2) — Discover a card from your deck. Spend 5 Corpses to copy it.
            register(111485, "WORK_070", card =>
            {
                card.PoweredUpWhen(HasFiveCorpses);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/WORK_070/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Select, markDiscover: true),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var chosen = k.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            if (chosen.Zone == c.DeckZone) Generic.Draw(c, chosen);
                            if (CorpseRules.TrySpend(c, 5, s) && !c.HandZone.IsFull)
                                Generic.Copy(c, s, chosen, Zone.HAND);
                        }))
                };
            });
            register(117643, "WORK_070e", card => card.Power = new Power());

            // ======================== DEMON HUNTER ========================

            // [VAC_501] Aranna, Thrill Seeker (5) — (Tourist off-class deckbuilding excluded.) Damage your hero takes on your turn is redirected to a random enemy.
            register(105540, "VAC_501", card =>
            {
                CombatRules.DeclareHeroDamageRedirect(card);
                card.Power = new Power();
            });

            // [VAC_925] Sigil of Skydiving (2) — At the start of your next turn, summon two 1/1 Pirates with Charge.
            register(106582, "VAC_925", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = SigilRules.FireThenRetire(new SummonTask("VAC_926t", 2))
                    }.Activate((IPlayable)s, asAncillary: ((IPlayable)s).ActivatedTrigger != null);
                })
            });

            // [VAC_926] Cliff Dive (6) — Summon 2 minions from your deck and give them Rush. They go back at the end of your turn.
            register(106583, "VAC_926", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                {
                    var m = SummonFromDeck(g, c, s, p => true);
                    if (m != null) Buff(g, s, m, "VAC_926e");
                }
            }));
            register(111677, "VAC_926e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Rush),
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Minion m && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed)
                        {
                            var owner = m.Controller;
                            owner.BoardZone.Remove(m);
                            m.Reset();
                            Generic.ShuffleFromBoardIntoDeck(owner, e, m);
                        }
                    })
                }
            });
            register(107830, "VAC_926t");

            // [VAC_927] Adrenaline Fiend (2) — After a friendly Pirate attacks, give your hero +1 Attack this turn.
            register(106584, "VAC_927", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.PIRATE)),
                    SingleTask = new CustomTask((g, c, s, t, k) => Buff(g, s, c.Hero, "VAC_927e"))
                }
            });
            register(109441, "VAC_927e", card => OneTurnEnchant(card, Effects.Attack_N(1)));

            // [VAC_928] Paraglide (3) — Both players draw 3 cards. Outcast: Only you do.
            register(106591, "VAC_928", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++) Generic.Draw(c);
                if (!OutcastRules.PlayedFromEdge((IPlayable)s))
                    for (int i = 0; i < 3; i++) Generic.Draw(c.Opponent);
            }));

            // [VAC_929] Dangerous Cliffside (4, Location) — Summon two 1/1 Pirates with Charge. After your hero attacks, reopen this.
            register(106614, "VAC_929", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    RequiresFreeSlot = true,
                    Task = new SummonTask("VAC_926t", 2)
                },
                Trigger = ReopenLocationTrigger(TriggerType.AFTER_ATTACK, TriggerSource.HERO)
            });

            // [VAC_930] All Terrain Voidhound (7) — Whenever this attacks, give your hero +5 Attack this turn.
            register(106615, "VAC_930", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) => Buff(g, s, c.Hero, "VAC_930e", 5))
                }
            });
            register(115883, "VAC_930e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
            });

            // [VAC_931] Skirting Death (3) — Choose a minion. This turn, your hero steals 4 Attack from it.
            register(106616, "VAC_931", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    int stolen = Math.Min(4, Math.Max(0, m.AttackDamage));
                    Buff(g, s, m, "VAC_931e");
                    if (stolen > 0) Buff(g, s, c.Hero, "VAC_931e1", stolen);
                });
            });
            register(106617, "VAC_931e", card => OneTurnEnchant(card, Effects.Attack_N(-4)));
            register(110684, "VAC_931e1", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
            });

            // [VAC_932] Climbing Hook (6, Weapon) — Doesn't lose Durability while you control a minion with 5 or more Attack.
            register(106618, "VAC_932", card =>
            {
                CombatRules.DeclareWeaponKeepsDurability(card, w =>
                    w.Controller.BoardZone.AnyInteractable(m => !m.IsDead && m.AttackDamage >= 5));
                card.Power = new Power();
            });
            register(106619, "VAC_932e", card => card.Power = new Power());

            // [VAC_933] Patches the Pilot (1) — Battlecry: Shuffle six Parachutes into your deck that summon a 1/1 Pirate with Charge when drawn.
            register(106620, "VAC_933", card => SetPower(card, (g, c, s, t, k) =>
            {
                var chute = Cards.FromId("VAC_933t");
                for (int i = 0; i < 6; i++)
                {
                    var e = Entity.FromCard(c, chute, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Generic.ShuffleIntoDeck(c, s, e);
                }
            }));
            register(106621, "VAC_933t", card => card.Power = new Power
            {
                PowerTask = new SummonTask("VAC_926t"),
                TopdeckTask = new CustomTask((g, c, s, t, k) =>
                {
                    var spell = (Spell)s;
                    new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                        new TaskStack { Playables = new List<IPlayable> { spell } });
                    g.CheckDeadHeroes();
                    if (g.State != State.COMPLETE) Generic.Draw(c);
                })
            });

            // [WORK_014] Demonic Deal (2) — Lifesteal. Deal $4 damage to a minion. Put a random Demon that costs (5) or more on top of your deck.
            register(110767, "WORK_014", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(4, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, k) =>
                        {
                            var demon = RandomCard(g, c, s, PoolDestination.Hand,
                                x => x.Type == CardType.MINION && x.IsRace(Race.DEMON) && x.Cost >= 5);
                            if (demon != null && !c.DeckZone.IsFull)
                            {
                                var e = Entity.FromCard(c, demon, new EntityData
                                {
                                    [GameTag.CREATOR] = s.Id,
                                    [GameTag.DISPLAYED_CREATOR] = s.Id
                                });
                                c.DeckZone.Add(e);
                            }
                        }))
                };
            });

            // [WORK_015] Spirit Peddler (6) — Rush. Deathrattle: Reduce the Cost of a random minion in your hand by (6).
            register(110768, "WORK_015", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var m = Pick(g, c.HandZone.Where(p => p is Minion));
                    if (m != null) Buff(g, s, m, "WORK_015e");
                })
            });
            register(111554, "WORK_015e", card => Enchant(card, Effects.ReduceCost(6)));

            // [WORK_016] Infernal Stapler (3, Weapon) — After your hero attacks, deal 3 damage to your hero.
            register(110769, "WORK_016", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new DamageTask(3, EntityType.HERO)
                }
            });
        }

        private static bool HasThreeCorpses(IPlayable p) => CorpseRules.Available(p.Controller) >= 3;
        private static bool HasFiveCorpses(IPlayable p) => CorpseRules.Available(p.Controller) >= 5;
    }
}
