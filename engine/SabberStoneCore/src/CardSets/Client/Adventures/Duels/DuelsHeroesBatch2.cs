using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    /// Duels Season 0 (Wizard Duels Early Access) Heroes Batch 2:
    /// Lilian, Slate, Willow, Fireheart, and Rattlegore — heroes, Season 0 Hero Powers, and Season 0 Signature Treasures.
    /// </summary>
    internal static class DuelsHeroesBatch2
    {
        private static readonly string[] BasicTotemIds = { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" };

        // Scholomance Academy cards that shuffle Soul Fragments into your deck (for retail Soulcial Studies).
        private static readonly HashSet<string> SoulFragmentCreators = new HashSet<string>(StringComparer.Ordinal)
        {
            "SCH_252", "SCH_307", "SCH_700", "SCH_701", "PVPDR_SCH_Warlockt4"
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ApplyLilian(register);
            ApplySlate(register);
            ApplyWillow(register);
            ApplyFireheart(register);
            ApplyRattlegore(register);
        }

        // =========================================================================
        // 6. Infiltrator Lilian (Rogue)
        // =========================================================================
        private static void ApplyLilian(Action<int, string, Action<Card>> register)
        {
            register(63477, "PVPDR_Hero_Lilian", DuelsCards.Plain);

            // Roguish Maneuvers (2): Equip a 1/2 Dagger. Combo: Equip a 2/2 Dagger instead.
            register(64694, "PVPDR_SCH_Roguep1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        string dagger = c.NumCardsPlayedThisTurn > 0 ? "AT_132_ROGUEt" : "CS2_082";
                        new WeaponTask(dagger).Process(g, c, s, t, stack);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Ace in the Hole (3): Add a copy of each card you played last turn to your hand.
            register(64951, "PVPDR_SCH_Roguet1", card => {
                card.ConsumesHistory = true;
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int prevTurn = g.Turn - 2;
                        if (prevTurn <= 0) return;
                        var played = g.HistoryFacts.Query.Plays()
                            .Where(f => f.ControllerId == c.Id && f.Turn == prevTurn && f.DefinitionKnown)
                            .Select(f => f.Definition.ReadDefinition())
                            .Where(def => def != null)
                            .ToList();
                        foreach (var def in played)
                        {
                            if (c.HandZone.IsFull) break;
                            DuelsCards.AddToHand(c, def, s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Deadly Weapons 101 (3): Give your weapon +2/+2. Combo: Also give it Poisonous.
            register(64992, "PVPDR_SCH_Roguet2e1", card => DuelsCards.Enchant(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));
            register(64994, "PVPDR_SCH_Roguet2e2", card => DuelsCards.Enchant(card, Effects.Attack_N(2), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 2)));
            register(64977, "PVPDR_SCH_Roguet2", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_WEAPON_EQUIPPED, 0 } });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var w = c.Hero?.Weapon;
                        if (w != null) DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Roguet2e2", s, w);
                    }),
                    ComboTask = new CustomTask((g, c, s, t, stack) => {
                        var w = c.Hero?.Weapon;
                        if (w == null) return;
                        DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Roguet2e2", s, w);
                        DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Roguet2e1", s, w);
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 7. Professor Slate (Hunter)
        // =========================================================================
        private static void ApplySlate(Action<int, string, Action<Card>> register)
        {
            register(63473, "PVPDR_Hero_Slate", DuelsCards.Plain);

            // Survival Training (2): Deal 2 damage to the enemy hero, then give a random friendly minion +1 Attack.
            register(65071, "PVPDR_SCH_Hunterp1e1", card => DuelsCards.Enchant(card, Effects.Attack_N(1)));
            register(64794, "PVPDR_SCH_Hunterp1", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        new DamageTask(2, EntityType.OP_HERO).Process(g, c, s, t, stack);
                        var friendly = c.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                        var chosen = DuelsCards.PickOne(g, friendly);
                        if (chosen != null)
                            DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Hunterp1e1", s, chosen);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Slate's Syringe (2): Steal up to 4 Attack and Health from an enemy minion. Give those stats to a random friendly Beast.
            register(63568, "PVPDR_036e", DuelsCards.Plain);
            register(63570, "PVPDR_036e2", DuelsCards.Plain);
            register(63567, "PVPDR_036", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion victim) || victim.Untouchable) return;
                        int stolenAtk = Math.Min(4, Math.Max(0, victim.AttackDamage));
                        int stolenHp = Math.Min(4, Math.Max(0, victim.Health));
                        if (stolenAtk > 0) victim.AttackDamage = Math.Max(0, victim.AttackDamage - stolenAtk);
                        if (stolenHp > 0) victim.BaseHealth = Math.Max(0, victim.BaseHealth - stolenHp);
                        g.DeathProcessingAndAuraUpdate();

                        var beasts = c.BoardZone.Interactable.Where(m => !m.IsDead && m.IsRace(Race.BEAST)).ToList();
                        var ally = DuelsCards.PickOne(g, beasts);
                        if (ally != null && (stolenAtk > 0 || stolenHp > 0))
                        {
                            if (stolenAtk > 0) ally.AttackDamage += stolenAtk;
                            // BaseHealth, not Health: the Health setter clears Damage, which would heal the Beast.
                            if (stolenHp > 0) ally.BaseHealth += stolenHp;
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Bonecrusher (6, 4/8): Rush. Deathrattle: Summon two other minions with Deathrattle that died this game.
            register(65088, "PVPDR_SCH_Huntert2", card => {
                card.Power = new Power {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                        var candidates = c.GraveyardZone.OfType<Minion>()
                            .Where(m => m.Id != s.Id && (m.Card.Deathrattle || m.HasDeathrattle))
                            .ToList();
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull && candidates.Count > 0; i++)
                        {
                            int idx = candidates.Count == 1 ? 0 : DuelsCards.Pick(g, candidates.Count);
                            var chosen = candidates[idx];
                            candidates.RemoveAt(idx);
                            DuelsCards.Summon(c, chosen.Card, s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 8. Archwitch Willow (Warlock)
        // =========================================================================
        private static void ApplyWillow(Action<int, string, Action<Card>> register)
        {
            register(63471, "PVPDR_Hero_Willow", DuelsCards.Plain);

            // Dark Arts (1): Look at 3 cards in your hand. Discard one, then draw a card.
            register(64210, "PVPDR_SCH_Warlockp2", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (c.HandZone.Count == 0)
                        {
                            Generic.Draw(c);
                            return;
                        }
                        var shown = DuelsCards.PickDistinct(g, c.HandZone.ToList(), 3);
                        var choiceIds = new List<int>(shown.Count);
                        foreach (var handCard in shown)
                        {
                            var offer = Entity.FromCard(c, handCard.Card, new EntityData {
                                { GameTag.CREATOR, s.Id },
                                { GameTag.DISPLAYED_CREATOR, s.Id },
                                { DiscoverRealRules.BoundEntity, handCard.Id }
                            }, c.SetasideZone);
                            choiceIds.Add(offer.Id);
                        }
                        Generic.CreateChoice(c, s, ChoiceType.GENERAL, ChoiceAction.HAND, choiceIds);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Soulcial Studies (Passive): Whenever you play a card that creates Soul Fragments, summon a 3/2 Flame Imp.
            register(64219, "PVPDR_SCH_Warlockp3", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (c.Hero?.HeroPower != s || c.BoardZone.IsFull) return;
                            var played = t ?? g.CurrentEventData?.EventSource;
                            if (played != null && SoulFragmentCreators.Any(id => played.Card.IsSameCardAs(Cards.FromId(id))))
                                DuelsCards.Summon(c, Cards.FromId("EX1_319"), s);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Impish Aid (3, 2/4): Whenever you summon a Demon, give it +2/+2.
            register(63580, "PVPDR_022e", card => DuelsCards.Enchant(card, Effects.Attack_N(2), Effects.Health_N(2)));
            register(63579, "PVPDR_022", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.SUMMON) {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if ((t ?? g.CurrentEventData?.EventSource) is Minion summoned
                                && summoned.Id != s.Id && summoned.IsRace(Race.DEMON) && !summoned.IsDead)
                            {
                                DuelsCards.ApplyEnchant(g, "PVPDR_022e", s, summoned);
                            }
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Killmox, the Banished One (7, 5/5): Rush. Lifesteal. +1/+1 for each card you discarded this game.
            // If this minion is discarded, return it to your hand.
            register(64972, "PVPDR_SCH_Warlockt2e", DuelsCards.Plain);
            register(64276, "PVPDR_SCH_Warlockt2", card => {
                card.Power = new Power {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.DISCARD) {
                            TriggerActivation = TriggerActivation.HAND,
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask((g, c, s, t, stack) => {
                                if (!c.HandZone.IsFull) DuelsCards.AddToHand(c, Cards.FromId("PVPDR_SCH_Warlockt2"), s);
                            })
                        },
                        new Trigger(TriggerType.AFTER_SUMMON) {
                            TriggerActivation = TriggerActivation.PLAY,
                            TriggerSource = TriggerSource.SELF,
                            SingleTask = new CustomTask((g, c, s, t, stack) => {
                                int discarded = c.NumDiscardedThisGame;
                                if (discarded > 0 && s is Minion killmox && !killmox.IsDead)
                                {
                                    killmox.AttackDamage += discarded;
                                    killmox.BaseHealth += discarded;
                                }
                            })
                        },
                        new Trigger(TriggerType.DISCARD) {
                            TriggerActivation = TriggerActivation.PLAY,
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = new CustomTask((g, c, s, t, stack) => {
                                if (s is Minion killmox && killmox.Zone == c.BoardZone && !killmox.IsDead)
                                {
                                    killmox.AttackDamage += 1;
                                    killmox.BaseHealth += 1;
                                }
                            })
                        })
                };
                DuelsCards.Plain(card);
            });

            // Demonology 101 (6): Destroy ALL minions. Add a Soul Fragment to your deck for each enemy minion destroyed.
            register(64405, "PVPDR_SCH_Warlockt4", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                        var friendlies = c.BoardZone.Interactable.Where(m => !m.IsDead).ToList();
                        foreach (var m in enemies) m.Destroy();
                        foreach (var m in friendlies) m.Destroy();
                        g.DeathProcessingAndAuraUpdate();

                        if (Cards.TryFromId("SCH_307t", out var soulFragment))
                        {
                            for (int i = 0; i < enemies.Count; i++)
                            {
                                var frag = Entity.FromCard(c, soulFragment, new EntityData {
                                    { GameTag.CREATOR, s.Id }, { GameTag.DISPLAYED_CREATOR, s.Id }
                                });
                                Generic.ShuffleIntoDeck(c, s as IPlayable ?? frag, frag, true);
                            }
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Demonizer (5, 4/4): Battlecry: Add @ Demon(s) to your hand. They cost (2) less. (Improves during run)
            register(67823, "PVPDR_SCH_Warlockt5e1", card => DuelsCards.Enchant(card, Effects.ReduceCost(2)));
            register(64406, "PVPDR_SCH_Warlockt5", card => {
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        int count = DuelsCards.ScriptCount(s, 1);
                        var pool = DuelsCards.RandomPool(g, cardDef => cardDef.Type == CardType.MINION && cardDef.IsRace(Race.DEMON), c);
                        for (int i = 0; i < count && !c.HandZone.IsFull; i++)
                        {
                            var picked = DuelsCards.PickOne(g, pool);
                            if (picked == null) break;
                            var added = DuelsCards.AddToHand(c, picked, s);
                            if (added != null)
                                DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Warlockt5e1", s, added);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 9. Instructor Fireheart (Shaman)
        // =========================================================================
        private static bool Overloaded(IPlayable source) => source.Controller.OverloadLocked > 0 || source.Controller.OverloadOwed > 0;

        private static void ApplyFireheart(Action<int, string, Action<Card>> register)
        {
            register(63475, "PVPDR_Hero_Fireheart", DuelsCards.Plain);

            // Totemic Power (2): Summon a random basic Totem. If you're Overloaded, summon a non-basic Totem instead.
            register(64791, "PVPDR_SCH_Shamanp1", card => {
                card.PoweredUpInPlayWhen(Overloaded);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (c.BoardZone.IsFull) return;
                        if (Overloaded((IPlayable)s))
                        {
                            var nonBasic = DuelsCards.RandomPool(g, cardDef => cardDef.Type == CardType.MINION
                                && cardDef.IsRace(Race.TOTEM) && !BasicTotemIds.Contains(cardDef.Id), c);
                            var picked = DuelsCards.PickOne(g, nonBasic);
                            if (picked != null) DuelsCards.Summon(c, picked, s);
                        }
                        else
                        {
                            var onBoard = new HashSet<string>(c.BoardZone.Interactable.Select(m => m.Card.Id), StringComparer.Ordinal);
                            var available = BasicTotemIds.Where(id => !onBoard.Contains(id)).ToList();
                            if (available.Count == 0) available = BasicTotemIds.ToList();
                            string id = DuelsCards.PickOne(g, available);
                            if (id != null) DuelsCards.Summon(c, Cards.FromId(id), s);
                        }
                    })
                };
                DuelsCards.Plain(card);
            });

            // Fluctuating Totem (2, 0/3 Totem): Stealth for 1 turn. At the end of your turn, evolve adjacent minions.
            register(65083, "PVPDR_SCH_Shamant2", card => {
                card.Power = new Power {
                    Trigger = TriggerLibrary.SpiritTrigger(new Trigger(TriggerType.TURN_END) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (!(s is Minion self) || self.Zone != c.BoardZone || self.IsDead) return;
                            var neighbors = c.BoardZone.Interactable
                                .Where(m => !m.IsDead && Math.Abs(m.ZonePosition - self.ZonePosition) == 1)
                                .ToList();
                            foreach (var neighbor in neighbors)
                                new TransformMinionTask(EntityType.TARGET, 1).Process(g, c, s, neighbor, stack);
                        })
                    })
                };
                DuelsCards.Plain(card);
            });
        }

        // =========================================================================
        // 10. Rattlegore (Warrior)
        // =========================================================================
        private static void ApplyRattlegore(Action<int, string, Action<Card>> register)
        {
            register(63478, "PVPDR_Hero_Rattlegore", DuelsCards.Plain);

            // No Guts, No Glory (1): Deal 1 damage to a minion. If it survives, give it +2 Attack. If it dies, gain 2 Armor.
            register(64793, "PVPDR_SCH_Warriorp1e", card => DuelsCards.Enchant(card, Effects.Attack_N(2)));
            register(64792, "PVPDR_SCH_Warriorp1", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power {
                    PowerTask = new CustomTask((g, c, s, t, stack) => {
                        if (!(t is Minion target)) return;
                        new DamageTask(1, EntityType.TARGET).Process(g, c, s, target, stack);
                        g.DeathProcessingAndAuraUpdate();
                        if (target.IsDead || target.Zone == target.Controller.GraveyardZone)
                            c.Hero.Armor += 2;
                        else
                            DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Warriorp1e", s, target);
                    })
                };
                DuelsCards.Plain(card);
            });

            // Auto-Armaments (4, 3/5): Whenever this takes damage, draw a minion and give it +1/+1.
            register(65336, "PVPDR_SCH_Warriort1e", card => DuelsCards.Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));
            register(64952, "PVPDR_SCH_Warriort1", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            var minions = c.DeckZone.OfType<Minion>().ToList();
                            var picked = DuelsCards.PickOne(g, minions);
                            if (picked == null) return;
                            Generic.Draw(c, picked);
                            if (picked.Zone == c.HandZone)
                                DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Warriort1e", s, picked);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });

            // Spiked Arms (4, 3/3 weapon): After you summon a minion, deal 1 damage to it and give it +2 Attack.
            register(65093, "PVPDR_SCH_Warriort2e1", card => DuelsCards.Enchant(card, Effects.Attack_N(2)));
            register(65091, "PVPDR_SCH_Warriort2", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                        TriggerSource = TriggerSource.MINIONS,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero?.Weapon),
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (!((t ?? g.CurrentEventData?.EventSource) is Minion summoned) || summoned.IsDead) return;
                            new DamageTask(1, EntityType.TARGET).Process(g, c, s, summoned, stack);
                            if (!summoned.IsDead)
                                DuelsCards.ApplyEnchant(g, "PVPDR_SCH_Warriort2e1", s, summoned);
                        })
                    }
                };
                DuelsCards.Plain(card);
            });
        }
    }
}
