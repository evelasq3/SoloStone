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

namespace SabberStoneCore.CardSets.Client.Adventures.Duels
{
    /// <summary>
    /// Duels Season 1 (Darkmoon Faire + Mid-Season 1 Darkmoon Races) Hero Powers (<c>PVPDR_DMF_*p1</c>,
    /// <c>PVPDR_YOP_*P1</c>) and Signature Treasures (<c>PVPDR_DMF_*t*</c>, <c>PVPDR_YOP_*T*</c>, and the 5 dual-class
    /// Mid-Season 1 treasures). Built on native <see cref="CorruptRules"/>, <see cref="SpellburstRules"/>,
    /// <see cref="OutcastRules"/>, and <see cref="Sets.Wild.DarkmoonFaireCards.SpinWheelNow"/>.
    /// </summary>
    internal static class DuelsSeason1Heroes
    {
        private static readonly string[] PaladinBlessings = {
            "CS2_087", "CS2_092", "EX1_363", "SCH_138" // Might, Kings, Wisdom, Authority
        };
        private static readonly string[] RogueToxins = {
            "OG_080b", "OG_080c", "OG_080d", "OG_080e", "OG_080f" // Kingsblood, Bloodthistle, Briarthorn, Fadeleaf, Firebloom
        };
        private static readonly string[] DemonCompanions = {
            "SCH_600t1", "SCH_600t2", "SCH_600t3" // Reffuh, Shima, Kolek
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ApplyDemonHunter(register);
            ApplyDruid(register);
            ApplyHunter(register);
            ApplyMage(register);
            ApplyPaladin(register);
            ApplyPriest(register);
            ApplyRogue(register);
            ApplyShaman(register);
            ApplyWarlock(register);
            ApplyWarrior(register);
            ApplyDualClass(register);
        }

        // =========================================================================
        // 1. Demon Hunter (Stelina)
        // =========================================================================
        private static bool OutcastPlayed(IPlayable source) => OutcastRules.PlayedOutcastThisTurn(source.Controller);

        private static void ApplyDemonHunter(Action<int, string, Action<Card>> register)
        {
            // Outlander (1): If you played an Outcast card this turn, Discover a Fel Spell.
            register(66732, "PVPDR_DMF_DemonHunterp1e", DuelsCards.Plain);
            register(66729, "PVPDR_DMF_DemonHunterp1", card => {
                card.PoweredUpInPlayWhen(OutcastPlayed);
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!OutcastPlayed((IPlayable)s) || c.Choice != null) return;
                        var pool = DuelsCards.RandomPool(g, def => def.Type == CardType.SPELL && def[GameTag.SPELL_SCHOOL] == 7, c);
                        var offers = DuelsCards.PickDistinct(g, pool, 3).ToArray();
                        if (offers.Length == 0) return;
                        if (Generic.CreateChoiceCards(c, s, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null) && c.Choice != null)
                            foreach (int id in c.Choice.Choices) DiscoverRealRules.PrepareDiscover(s, g.IdEntityDic[id]);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Illidari Strike (2): Choose an enemy minion. Summon two 1/1 Illidari with Rush to attack it.
            register(67381, "PVPDR_YOP_DemonHunterP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_NUM_MINION_SLOTS, 1 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion enemy)) return;
                        Card token = Cards.FromId("BT_036t");
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        {
                            var illidari = DuelsCards.Summon(c, token, s);
                            if (illidari != null && !enemy.IsDead && enemy.Zone == c.Opponent.BoardZone)
                                Sets.Wild.BlackTemple.BlackTempleCards.ForceAttack(g, illidari, enemy);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Mo'arg Outcast (3, 3/4): After you play the left- or right-most card, replay it (targets chosen randomly).
            register(66750, "PVPDR_DMF_DemonHuntert1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone) return;
                            var played = (t ?? g.CurrentEventData?.EventSource) as IPlayable;
                            if (played == null || played.Id == s.Id || !OutcastRules.PlayedFromAnyEdge(played)) return;
                            DuelsCards.ReplayCard(g, c, s, played.Card);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Binding Chains (3): Three random enemy minions go Dormant for 2 turns.
            register(67383, "PVPDR_YOP_DemonHuntert1e1", DuelsCards.Plain);
            register(67382, "PVPDR_YOP_DemonHuntert1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                        for (int i = 0; i < 3 && enemies.Count > 0; i++)
                        {
                            int idx = enemies.Count == 1 ? 0 : DuelsCards.Pick(g, enemies.Count);
                            var chosen = enemies[idx];
                            enemies.RemoveAt(idx);
                            // DormantRules.Make sets the timed-dormant state (Mode/Remaining/EntryTurn) that
                            // TickControllerStart ticks; setting only the DORMANT tag never awakens.
                            DormantRules.Make(chosen, 2, null, s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Blade of Quickening (3, 2/2): Battlecry: Draw @ Outcast cards. They cost (1) less. (Improves during run)
            register(67385, "PVPDR_YOP_DemonHuntert2e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(1)));
            register(67386, "PVPDR_YOP_DemonHuntert2e2", card => DuelsCards.Enchant(card, Effects.Attack_N(1)));
            register(67384, "PVPDR_YOP_DemonHuntert2", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        for (int i = 0; i < count && !c.HandZone.IsFull; i++)
                        {
                            var match = c.DeckZone.FirstOrDefault(e => e.Card[GameTag.OUTCAST] == 1);
                            if (match == null) break;
                            Generic.Draw(c, match);
                            if (match.Zone == c.HandZone)
                                DuelsCards.ApplyEnchant(g, "PVPDR_YOP_DemonHuntert2e1", s, match);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 2. Druid (Omu)
        // =========================================================================
        private static void ApplyDruid(Action<int, string, Action<Card>> register)
        {
            // Invigorating Bloom (2): Reduce the Cost of cards in your hand that cost (5) or more by (1).
            register(66804, "PVPDR_DMF_Druidp1e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(1)));
            register(66803, "PVPDR_DMF_Druidp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        foreach (var hand in c.HandZone.ToList())
                            if (hand.Cost >= 5)
                                DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Druidp1e1", s, hand);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Harvest Time! (2): Destroy a minion, then summon two 1/1 Saplings for that minion's owner.
            register(67473, "PVPDR_YOP_DruidP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion victim)) return;
                        Controller owner = victim.Controller;
                        victim.Destroy();
                        // Settle the death first so a full board frees the slot for the Saplings.
                        g.DeathProcessingAndAuraUpdate();
                        Card sapling = Cards.FromId("EX1_158t");
                        for (int i = 0; i < 2 && !owner.BoardZone.IsFull; i++)
                            DuelsCards.Summon(owner, sapling, s);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Moonbeast (5, 4/6): At the end of your turn, add both Eclipse spells to your hand. Your Eclipse spells cost (0).
            register(66805, "PVPDR_DMF_Druidt1", card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(0)) {
                        Condition = new SelfCondition(p => p.Card.Id == "DMF_057" || p.Card.Id == "DMF_058"),
                        Restless = true
                    },
                    Trigger = new Trigger(TriggerType.TURN_END) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone) return;
                            DuelsCards.AddToHand(c, Cards.FromId("DMF_057"), s);
                            DuelsCards.AddToHand(c, Cards.FromId("DMF_058"), s);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Awakened Ancient (5, 5/5 Taunt): Battlecry: Draw @ cards, deal @ damage, and gain @ Armor. (Improves during run)
            register(67477, "PVPDR_YOP_DruidT1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int n = DuelsCards.ScriptCount(s, 1);
                        for (int i = 0; i < n; i++) Generic.Draw(c);
                        if (t is ICharacter target)
                            new DamageTask(n, EntityType.TARGET).Process(g, c, s, target, stack);
                        c.Hero.Armor += n;
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 3. Hunter (Slate)
        // =========================================================================
        private static void ApplyHunter(Action<int, string, Action<Card>> register)
        {
            // Death Games (2): Trigger a random friendly minion's Deathrattle.
            register(66733, "PVPDR_DMF_Hunterp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var drs = c.BoardZone.Interactable.Where(m => !m.IsDead && m.HasDeathrattle).ToList();
                        var picked = DuelsCards.PickOne(g, drs);
                        if (picked != null) new ActivateDeathrattleTask(EntityType.TARGET).Process(g, c, s, picked, stack);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Savage Secrets (Passive): After a friendly Secret is revealed, add a random 2-Cost Beast to your hand.
            register(67496, "PVPDR_YOP_HunterP1", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.SECRET_REVEALED) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (c.Hero?.HeroPower != s || c.HandZone.IsFull) return;
                            var pool = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.Cost == 2 && def.IsRace(Race.BEAST), c);
                            var picked = DuelsCards.PickOne(g, pool);
                            if (picked != null) DuelsCards.AddToHand(c, picked, s);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Stalking Pride (5): Summon a random Beast. Repeat for each Secret you've played this game.
            register(66737, "PVPDR_DMF_Huntert2", card => {
                card.ConsumesHistory = true;
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int secrets = g.HistoryFacts.Query.Plays().Count(f =>
                            f.ControllerId == c.Id && f.DefinitionKnown && f.Definition.ReadDefinition().IsSecret);
                        var pool = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.IsRace(Race.BEAST), c);
                        for (int i = 0; i < 1 + secrets && !c.BoardZone.IsFull; i++)
                        {
                            var picked = DuelsCards.PickOne(g, pool);
                            if (picked != null) DuelsCards.Summon(c, picked, s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Deathstrider (2, 1/1): Battlecry: Trigger @ random friendly minion's Deathrattle. (Improves during run)
            register(67518, "PVPDR_YOP_HunterT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        for (int i = 0; i < count; i++)
                        {
                            var drs = c.BoardZone.Interactable.Where(m => !m.IsDead && m.HasDeathrattle).ToList();
                            var picked = DuelsCards.PickOne(g, drs);
                            if (picked == null) break;
                            new ActivateDeathrattleTask(EntityType.TARGET).Process(g, c, s, picked, stack);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Carrot on a Stick (3, 3/2 Weapon): After you attack, give your Beasts +1/+1.
            register(67495, "PVPDR_YOP_HunterT2e", card => DuelsCards.Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));
            register(67494, "PVPDR_YOP_HunterT2", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero?.Weapon),
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            foreach (var m in c.BoardZone.Interactable.Where(x => !x.IsDead && x.IsRace(Race.BEAST)).ToList())
                                DuelsCards.ApplyEnchant(g, "PVPDR_YOP_HunterT2e", s, m);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 4. Mage (Mozaki)
        // =========================================================================
        private static void ApplyMage(Action<int, string, Action<Card>> register)
        {
            // Secret Studies (2): Draw a Secret.
            register(66767, "PVPDR_DMF_Magep1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var secret = c.DeckZone.FirstOrDefault(e => e.Card[GameTag.SECRET] == 1);
                        if (secret != null) Generic.Draw(c, secret);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Frost Shards (2): Deal $1 damage. Add a 2/1 Ice Shard that Freezes to your hand.
            register(67824, "PVPDR_YOP_MageP1e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(1)));
            register(71530, "PVPDR_YOP_MageP1m1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (g.CurrentEventData?.EventTarget is ICharacter victim && !victim.IsDead)
                                victim.IsFrozen = true;
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
            register(67434, "PVPDR_YOP_MageP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (t is ICharacter target)
                            new DamageTask(1, EntityType.TARGET).Process(g, c, s, target, stack);
                        DuelsCards.AddToHand(c, Cards.FromId("PVPDR_YOP_MageP1m1"), s);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Yogg-tastic Tasties (10): Spin the Wheel of Yogg-Saron. Costs (@) less. (Improves during run)
            register(70293, "PVPDR_YOP_MageT1t", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(x => !x.IsDead).ToList())
                            m.Destroy();
                    })
                };
                DuelsCards.Plain(card);
            });
            register(67437, "PVPDR_YOP_MageT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => Sets.Wild.DarkmoonFaireCards.SpinWheelNow(g, c, s)),
                    Aura = new AdaptiveCostEffect(p => Math.Max(0, p[GameTag.TAG_SCRIPT_DATA_NUM_1]))
                };
                DuelsCards.Plain(card);
            });

            // Embercaster (4, 3/4): Spellburst: Add 3 copies of the spell to your hand.
            register(67447, "PVPDR_YOP_MageT3", card => {
                card.Power = new Power {
                    Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) => {
                        var cast = t ?? g.CurrentEventData?.EventSource;
                        if (cast == null) return;
                        for (int i = 0; i < 3 && !c.HandZone.IsFull; i++)
                            DuelsCards.AddToHand(c, cast.Card, s);
                    }))
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 5. Paladin (Turalyon)
        // =========================================================================
        private static void ApplyPaladin(Action<int, string, Action<Card>> register)
        {
            // Bring on Recruits (2): Summon a 1/1 Silver Hand Recruit, then add one to your hand.
            register(66813, "PVPDR_DMF_Paladinp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        Card recruit = Cards.FromId("CS2_101t");
                        DuelsCards.Summon(c, recruit, s);
                        DuelsCards.AddToHand(c, recruit, s);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Modest Aspirations (2): Set a minion's Attack and Health to 3.
            register(67395, "PVPDR_YOP_PaladinP1e1", card => DuelsCards.Enchant(card, Effects.SetAttack(3), Effects.SetMaxHealth(3)));
            register(67394, "PVPDR_YOP_PaladinP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (t is Minion m) DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PaladinP1e1", s, m);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Men at Arms (4): For the rest of the game, your Silver Hand Recruits have +2/+2.
            register(66817, "PVPDR_DMF_Paladint1e2", card => DuelsCards.Enchant(card, Effects.Attack_N(2), Effects.Health_N(2)));
            register(66816, "PVPDR_DMF_Paladint1e", card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2), Effects.Health_N(2)) {
                        Condition = new SelfCondition(p => p.Card.Id == "CS2_101t"),
                        Restless = true
                    }
                };
                DuelsCards.Plain(card);
            });
            register(66815, "PVPDR_DMF_Paladint1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Paladint1e", s, c))
                };
                DuelsCards.Plain(card);
            });

            // Drocomurchanicas (4, 3/2 Weapon): Deathrattle: Draw a Dragon, Murloc, and Mech. They cost (3) less.
            register(66819, "PVPDR_DMF_Paladint2e", card => DuelsCards.Enchant(card, Effects.ReduceCost(3)));
            register(66818, "PVPDR_DMF_Paladint2", card => {
                card.Power = new Power {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                        foreach (var race in new[] { Race.DRAGON, Race.MURLOC, Race.MECHANICAL })
                        {
                            if (c.HandZone.IsFull) break;
                            var match = c.DeckZone.FirstOrDefault(e => e.Card.IsRace(race));
                            if (match == null) continue;
                            Generic.Draw(c, match);
                            if (match.Zone == c.HandZone)
                                DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Paladint2e", s, match);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Favored Racer (3, 3/3 Rush): Battlecry: Cast @ random Blessings on this minion. (Improves during run)
            register(67397, "PVPDR_YOP_PaladinT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(s is Minion self) || self.IsDead) return;
                        int count = DuelsCards.ScriptCount(s, 1);
                        for (int i = 0; i < count && !self.IsDead; i++)
                        {
                            string id = PaladinBlessings[DuelsCards.Pick(g, PaladinBlessings.Length)];
                            var spell = (Spell)Entity.FromCard(c, Cards.FromId(id), new EntityData {
                                { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                            });
                            Generic.CastAutomaticSpell(c, g, spell, self, 0);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Humble Blessings (3): Change the Attack, Health, and Cost of all your minions to 3 for the rest of the game.
            register(67399, "PVPDR_YOP_PaladinT3e2", card => DuelsCards.Enchant(card,
                Effects.SetCost(3), Effects.SetAttack(3), Effects.SetMaxHealth(3)));
            register(67400, "PVPDR_YOP_PaladinT3e3", card => DuelsCards.Enchant(card,
                Effects.SetCost(3), Effects.SetAttack(3), Effects.SetMaxHealth(3)));
            register(67398, "PVPDR_YOP_PaladinT3e1", card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.BOARD, Effects.SetAttack(3), Effects.SetMaxHealth(3)),
                    Trigger = new Trigger(TriggerType.ZONE) {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            var m = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                            if (m != null && m.Zone == c.HandZone && m.Controller == c
                                && !(m.AppliedEnchantments?.Any(e => e.Card.Id == "PVPDR_YOP_PaladinT3e2") ?? false))
                                DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PaladinT3e2", s, m);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
            register(67396, "PVPDR_YOP_PaladinT3", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PaladinT3e1", s, c);
                        foreach (var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>()).ToList())
                            DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PaladinT3e2", s, m);
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 6. Priest (Illucia)
        // =========================================================================
        private static void ApplyPriest(Action<int, string, Action<Card>> register)
        {
            // Mind Tether (Passive): After you cast a spell, deal 1 damage to the enemy hero.
            register(66739, "PVPDR_DMF_Priestp1", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (c.Hero?.HeroPower != s) return;
                            if ((t ?? g.CurrentEventData?.EventSource) is Spell)
                                new DamageTask(1, EntityType.TARGET).Process(g, c, s, c.Opponent.Hero, stack);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Call of Madness (1): Summon a 0/2 Voidfiend. It steals 1 Health from the enemy hero every turn.
            register(67989, "PVPDR_YOP_PriestP1m1e", card => DuelsCards.Enchant(card, Effects.Health_N(1)));
            register(67390, "PVPDR_YOP_PriestP1m1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TURN_END) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone || c.Opponent.Hero.IsDead) return;
                            c.Opponent.Hero.BaseHealth = Math.Max(0, c.Opponent.Hero.BaseHealth - 1);
                            DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PriestP1m1e", s, s);
                            g.DeathProcessingAndAuraUpdate();
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
            register(67389, "PVPDR_YOP_PriestP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DuelsCards.Summon(c, Cards.FromId("PVPDR_YOP_PriestP1m1"), s))
                };
                DuelsCards.Plain(card);
            });

            // Scion of the Deep (2, 2/4): The third spell you cast each turn costs Health instead of Mana.
            register(66741, "PVPDR_DMF_Priestt1", card => {
                card.ConsumesHistory = true;
                card.Power = new Power {
                    Aura = new Aura(AuraType.HAND, new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1)) {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL
                            && p.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Controller.Id && f.Turn == p.Game.Turn
                                && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed) == 2),
                        Restless = true
                    }
                };
                DuelsCards.Plain(card);
            });

            // Droplet of Insanity (3, 3/4): Spellburst: Add two Corrupt cards to your hand, then Corrupt them.
            register(66751, "PVPDR_DMF_Priestt2", card => {
                card.Power = new Power {
                    Trigger = SpellburstRules.AfterSpell(new CustomTask((g, c, s, t, stack) => {
                        var corruptPool = CorruptRules.CorruptibleAssetIds
                            .Select(id => Cards.All.FirstOrDefault(cardDef => cardDef.AssetId == id))
                            .Where(def => def != null && def.Collectible && def.Implemented)
                            .ToList();
                        for (int i = 0; i < 2 && !c.HandZone.IsFull && corruptPool.Count > 0; i++)
                        {
                            var baseCard = DuelsCards.PickOne(g, corruptPool);
                            if (baseCard != null && CorruptRules.TryCorruptId(baseCard.AssetId, out string corruptedId))
                                DuelsCards.AddToHand(c, Cards.FromId(corruptedId), s);
                        }
                    }))
                };
                DuelsCards.Plain(card);
            });

            // Shadow Word: Void (4): Destroy a minion and summon 0/2 Voidfiends equal to half its Health, rounded up.
            register(67392, "PVPDR_YOP_PriestT1e1", DuelsCards.Plain);
            register(67391, "PVPDR_YOP_PriestT1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion victim)) return;
                        int count = (Math.Max(0, victim.Health) + 1) / 2;
                        victim.Destroy();
                        // Settle the death first so a full board frees slots for the Voidfiends.
                        g.DeathProcessingAndAuraUpdate();
                        Card fiend = Cards.FromId("PVPDR_YOP_PriestP1m1");
                        for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                            DuelsCards.Summon(c, fiend, s);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Herald of the Scaled Ones (5, 4/6 Taunt): Battlecry: Add @ Dragons to your hand. They cost (2) less.
            register(68069, "PVPDR_YOP_PriestT2e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(2)));
            register(67393, "PVPDR_YOP_PriestT2", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        var dragons = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.IsRace(Race.DRAGON), c);
                        for (int i = 0; i < count && !c.HandZone.IsFull; i++)
                        {
                            var picked = DuelsCards.PickOne(g, dragons);
                            var added = picked != null ? DuelsCards.AddToHand(c, picked, s) : null;
                            if (added != null) DuelsCards.ApplyEnchant(g, "PVPDR_YOP_PriestT2e1", s, added);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 7. Rogue (Lilian)
        // =========================================================================
        private static void ApplyRogue(Action<int, string, Action<Card>> register)
        {
            // Connections (Passive): At the start of your turn, add a random 1-Cost minion to your hand.
            register(66731, "PVPDR_DMF_Roguep1m1", DuelsCards.Plain);
            register(66728, "PVPDR_DMF_Roguep1", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TURN_START) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (c.Hero?.HeroPower != s || c.HandZone.IsFull) return;
                            var pool = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.Cost == 1, c);
                            var picked = DuelsCards.PickOne(g, pool);
                            if (picked != null) DuelsCards.AddToHand(c, picked, s);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Vile Concoction (2): Give a minion Poisonous. Combo: Add a Toxin to your hand.
            register(68555, "PVPDR_YOP_RogueP1e", card => DuelsCards.OneTurnEnchant(card, Effects.StealthEff));
            register(67424, "PVPDR_YOP_RogueP1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (t is Minion m) m[GameTag.POISONOUS] = 1;
                        if (c.NumCardsPlayedThisTurn > 0 && !c.HandZone.IsFull)
                        {
                            string toxin = RogueToxins[DuelsCards.Pick(g, RogueToxins.Length)];
                            DuelsCards.AddToHand(c, Cards.FromId(toxin), s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Nerubian Peddler (2, 2/3): After a card is added to your hand, reduce its Cost by (2).
            register(66740, "PVPDR_DMF_Roguet1e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(2)));
            register(66738, "PVPDR_DMF_Roguet1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.ZONE) {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone) return;
                            var added = t as IPlayable ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (added != null && added.Zone == c.HandZone && added.Controller == c && added.Id != s.Id)
                                DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Roguet1e1", s, added);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Acquired Allies (3): Return a minion to its owner's hand and shuffle two copies of it into your deck.
            register(66783, "PVPDR_DMF_Roguet2", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion target)) return;
                        Card def = target.Card;
                        Generic.ReturnToHandBlock(target.Controller, target);
                        for (int i = 0; i < 2; i++)
                        {
                            var copy = Entity.FromCard(c, def, new EntityData {
                                { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                            });
                            Generic.ShuffleIntoDeck(c, s as IPlayable ?? copy, copy, true);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Green Tortollan Shell (3, 1/4): Battlecry: Return @ random enemy minions to their owner's hand.
            register(67425, "PVPDR_YOP_RogueT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        for (int i = 0; i < count; i++)
                        {
                            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                            var picked = DuelsCards.PickOne(g, enemies);
                            if (picked == null) break;
                            Generic.ReturnToHandBlock(picked.Controller, picked);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 8. Shaman (Fireheart)
        // =========================================================================
        private static void ApplyShaman(Action<int, string, Action<Card>> register)
        {
            // Ferocious Flurry (2): Gain +1 Attack and Windfury this turn.
            register(66755, "PVPDR_DMF_Shamanp1e", card => DuelsCards.OneTurnEnchant(card,
                Effects.Attack_N(1), new Effect(GameTag.WINDFURY, EffectOperator.SET, 1)));
            register(66754, "PVPDR_DMF_Shamanp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Shamanp1e", s, c.Hero))
                };
                DuelsCards.Plain(card);
            });

            // Stormcatcher (Passive): You can't be Overloaded.
            register(67459, "PVPDR_YOP_ShamanP1", card => {
                PassiveHeroPowerRules.Mark(card);
                var clearOverload = new CustomTask((g, c, s, t, stack) => {
                    if (c.Hero?.HeroPower != s) return;
                    c.OverloadOwed = 0;
                    c.OverloadLocked = 0;
                });
                card.Power = new Power {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = clearOverload },
                        new Trigger(TriggerType.OVERLOAD) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = clearOverload },
                        new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = clearOverload }
                    )
                };
                DuelsCards.Plain(card);
            });

            // Tempest's Fury (3, 2/3 Weapon): After your hero attacks, cast Lightning Bolt on a random enemy character.
            register(66763, "PVPDR_DMF_Shamant1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero?.Weapon),
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            var targets = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).Cast<ICharacter>().Append(c.Opponent.Hero).ToList();
                            var picked = DuelsCards.PickOne(g, targets);
                            if (picked == null) return;
                            var bolt = (Spell)Entity.FromCard(c, Cards.FromId("EX1_238"), new EntityData {
                                { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                            });
                            Generic.CastAutomaticSpell(c, g, bolt, picked, 0);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Invoke the Void (7): Summon two 7/7 Flamewreathed Faceless. Overload (4).
            register(66771, "PVPDR_DMF_Shamant2", card => {
                card.HasOverload = true;
                card.Overload = 4;
                card.Tags[GameTag.OVERLOAD] = 4;
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        Card faceless = Cards.FromId("OG_024");
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                            DuelsCards.Summon(c, faceless, s);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Payload Totem Specialist (3, 3/4): Battlecry: Add @ non-basic Totems to your hand. They cost (2) less.
            register(68556, "PVPDR_YOP_ShamanT1e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(2)));
            register(67460, "PVPDR_YOP_ShamanT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        // Non-basic Totems only (the basic four are CS2_050/051/052 and NEW1_009).
                        var totems = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.IsRace(Race.TOTEM)
                            && def.Id != "CS2_050" && def.Id != "CS2_051" && def.Id != "CS2_052" && def.Id != "NEW1_009", c);
                        for (int i = 0; i < count && !c.HandZone.IsFull; i++)
                        {
                            var picked = DuelsCards.PickOne(g, totems);
                            var added = picked != null ? DuelsCards.AddToHand(c, picked, s) : null;
                            if (added != null) DuelsCards.ApplyEnchant(g, "PVPDR_YOP_ShamanT1e1", s, added);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Chaos Storm (2): After you play a card with Overload this turn, add an Overload card to your hand.
            register(67465, "PVPDR_YOP_ShamanT2e1", card => {
                card.Power = new Power {
                    Trigger = DuelsCards.OneTurnTrigger(new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            var played = t ?? g.CurrentEventData?.EventSource;
                            if (played == null || played.Card[GameTag.OVERLOAD] <= 0 || c.HandZone.IsFull) return;
                            var pool = DuelsCards.RandomPool(g, def => def[GameTag.OVERLOAD] > 0, c);
                            var picked = DuelsCards.PickOne(g, pool);
                            if (picked != null) DuelsCards.AddToHand(c, picked, s);
                        })
                    })
                };
                DuelsCards.Plain(card);
            });
            register(67463, "PVPDR_YOP_ShamanT2", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DuelsCards.ApplyEnchant(g, "PVPDR_YOP_ShamanT2e1", s, c))
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 9. Warlock (Willow)
        // =========================================================================
        private static void ApplyWarlock(Action<int, string, Action<Card>> register)
        {
            // Demon Blood (2): Give a random Demon in your hand +3/+2.
            register(66808, "PVPDR_DMF_Warlockp1e", card => DuelsCards.Enchant(card, Effects.Attack_N(3), Effects.Health_N(2)));
            register(66807, "PVPDR_DMF_Warlockp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var demons = c.HandZone.OfType<Minion>().Where(m => m.IsRace(Race.DEMON)).ToList();
                        var picked = DuelsCards.PickOne(g, demons);
                        if (picked != null) DuelsCards.ApplyEnchant(g, "PVPDR_DMF_Warlockp1e", s, picked);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Gift of the Old Gods (4): Discover 2 Corrupt cards, then Corrupt them.
            register(66820, "PVPDR_DMF_Warlockt3", card => {
                ISimpleTask discoverCorrupt = new DiscoverThenContinueTask((g, c, s, stack) =>
                {
                    var pool = CorruptRules.CorruptibleAssetIds
                        .Select(id => Cards.All.FirstOrDefault(x => x.AssetId == id))
                        .Where(def => def != null && def.Collectible && def.Implemented && CorruptRules.TryCorruptId(def.AssetId, out _))
                        .ToList();
                    return DuelsCards.PickDistinct(g, pool, 3).ToArray();
                }, DiscoverRealRules.PrepareDiscover);
                ISimpleTask addCorrupted = new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = stack?.Playables?.FirstOrDefault();
                    if (chosen == null || c.HandZone.IsFull) return;
                    if (CorruptRules.TryCorruptId(chosen.Card.AssetId, out string corruptedId))
                        DuelsCards.AddToHand(c, Cards.FromId(corruptedId), s);
                });
                card.Power = new Power {
                    PowerTask = new DecisionSpellTask("duels/PVPDR_DMF_Warlockt3/v1",
                        discoverCorrupt, addCorrupted, discoverCorrupt, addCorrupted)
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 10. Warrior (Rattlegore)
        // =========================================================================
        private static void ApplyWarrior(Action<int, string, Action<Card>> register)
        {
            // Bruising (1): Force a friendly minion to attack a random enemy minion.
            register(66778, "PVPDR_DMF_Warriorp1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion attacker) || attacker.IsDead) return;
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                        var defender = DuelsCards.PickOne(g, enemies);
                        if (defender != null) Sets.Wild.BlackTemple.BlackTempleCards.ForceAttack(g, attacker, defender);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Magnetic Mines (Passive): At the end of your turn, if your hero has Armor, shuffle a Bomb into your opponent's deck.
            register(67416, "PVPDR_YOP_WarriorP1s1", card => {
                var bombDamage = new DamageTask(5, EntityType.HERO);
                card.Power = new Power {
                    PowerTask = bombDamage,
                    TopdeckTask = ComplexTask.DrawAfter(bombDamage)
                };
                DuelsCards.Plain(card);
            });
            register(67413, "PVPDR_YOP_WarriorP1", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TURN_END) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (c.Hero?.HeroPower != s || c.Hero.Armor <= 0) return;
                            var bomb = Entity.FromCard(c.Opponent, Cards.FromId("PVPDR_YOP_WarriorP1s1"), new EntityData {
                                { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                            });
                            Generic.ShuffleIntoDeck(c.Opponent, s as IPlayable ?? bomb, bomb, true);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Collector's Ire (6): Summon a Mech, Pirate, and Dragon from your deck.
            register(66800, "PVPDR_DMF_Warriort1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        foreach (var race in new[] { Race.MECHANICAL, Race.PIRATE, Race.DRAGON })
                        {
                            if (c.BoardZone.IsFull) break;
                            var match = c.DeckZone.OfType<Minion>().FirstOrDefault(m => m.IsRace(race));
                            if (match != null) RecruitFromDeck(g, c, match, s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Brewster, the Brutal (7, 5/7 Rush): After this minion attacks, summon a minion with Rush from your deck.
            register(66806, "PVPDR_DMF_Warriort2", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                            var match = c.DeckZone.OfType<Minion>().FirstOrDefault(m => m[GameTag.RUSH] == 1);
                            if (match != null) RecruitFromDeck(g, c, match, s);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Scrapmetal Demolitionist (5, 4/5): Battlecry: Gain 5 Armor. Shuffle @ Bombs into your opponent's deck.
            register(67421, "PVPDR_YOP_WarriorT1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        c.Hero.Armor += 5;
                        int count = DuelsCards.ScriptCount(s, 1);
                        Card bombCard = Cards.FromId("PVPDR_YOP_WarriorP1s1");
                        for (int i = 0; i < count; i++)
                        {
                            var bomb = Entity.FromCard(c.Opponent, bombCard, new EntityData {
                                { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                            });
                            Generic.ShuffleIntoDeck(c.Opponent, s as IPlayable ?? bomb, bomb, true);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 11. Mid-Season 1 Dual-Class Signature Treasures
        // =========================================================================
        private static void ApplyDualClass(Action<int, string, Action<Card>> register)
        {
            // Traktamer Aelessa (DH/Hunter, 5, 4/4): After your hero attacks, summon a random Demon Companion attacking the same target.
            register(67487, "PVPDR_YOP_DemHun", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                            var target = g.CurrentEventData?.EventTarget as ICharacter;
                            string id = DemonCompanions[DuelsCards.Pick(g, DemonCompanions.Length)];
                            var comp = DuelsCards.Summon(c, Cards.FromId(id), s);
                            if (comp != null && target != null && !target.IsDead)
                                Sets.Wild.BlackTemple.BlackTempleCards.ForceAttack(g, comp, target);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Zukara the Wild (Druid/Shaman, 5, 4/5): After you play a spell that costs (4) or more, cast it again.
            register(67462, "PVPDR_YOP_DruShaT1", card => {
                card.ConsumesHistory = true;
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone) return;
                            if ((t ?? g.CurrentEventData?.EventSource) is Spell spell
                                && DuelsCards.PlayedCost(spell) >= 4)
                                DuelsCards.ReplayCard(g, c, s, spell.Card);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Joras Thuldoom (Warlock/Priest, 3, 2/4 Rush): Whenever your Health changes on your turn, summon a copy of this minion.
            register(67492, "PVPDR_YOP_LocPriT1", card => {
                var copyTask = new CustomTask((g, c, s, t, stack) => {
                    if (s.Zone != c.BoardZone || c.BoardZone.IsFull || g.CurrentPlayer != c) return;
                    if (g.CurrentEventData?.EventTarget == c.Hero && g.CurrentEventData.EventNumber > 0)
                        new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, s as IPlayable, stack);
                });
                card.Power = new Power {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TAKE_DAMAGE) { TriggerSource = TriggerSource.HERO, SingleTask = copyTask },
                        new Trigger(TriggerType.HEAL) { TriggerSource = TriggerSource.HERO, SingleTask = copyTask }
                    )
                };
                DuelsCards.Plain(card);
            });

            // Britz Blazebucket (Rogue/Mage, 4, 3/4): After you play a spell, summon two random minions of the same Cost that die when they take damage.
            register(67455, "PVPDR_YOP_RogMagT1e", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                        TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s is Enchantment ench && ench.Target is Minion m && !m.IsDead) m.Destroy();
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
            register(67448, "PVPDR_YOP_RogMagT1", card => {
                card.ConsumesHistory = true;
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                            if (!((t ?? g.CurrentEventData?.EventSource) is Spell spell)) return;
                            int cost = Math.Max(0, DuelsCards.PlayedCost(spell));
                            var pool = DuelsCards.RandomPool(g, def => def.Type == CardType.MINION && def.Cost == cost, c);
                            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                            {
                                var picked = DuelsCards.PickOne(g, pool);
                                var summoned = picked != null ? DuelsCards.Summon(c, picked, s) : null;
                                if (summoned != null) DuelsCards.ApplyEnchant(g, "PVPDR_YOP_RogMagT1e", s, summoned);
                            }
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Su Leadfoot (Warrior/Paladin, 4, 4/4): After you summon a minion, it gains Divine Shield and Rush.
            register(67428, "PVPDR_YOP_WarPalT1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.SUMMON) {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (s.Zone != c.BoardZone) return;
                            if ((t ?? g.CurrentEventData?.EventSource) is Minion m && m.Id != s.Id && !m.IsDead)
                            {
                                m[GameTag.DIVINE_SHIELD] = 1;
                                m.IsRush = true;
                            }
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // Shared helpers
        // =========================================================================
        private static void RecruitFromDeck(Game g, Controller c, Minion m, IEntity source)
        {
            if (m == null || c.BoardZone.IsFull) return;
            c.DeckZone.Remove(m);
            Generic.SummonBlock(g, m, c.BoardZone.SlotCount, source);
        }
    }
}
