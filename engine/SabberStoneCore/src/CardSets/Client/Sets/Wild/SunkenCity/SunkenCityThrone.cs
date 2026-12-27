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

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class SunkenCity
    {
        // Throne of the Tides (TID_*). TID_703 and TID_714 are already in ThroneOfTheTidesDredge.cs — do not duplicate!
        private static void ThroneOfTheTides(Action<int, string, Action<Card>> r)
        {
            // [TID_000] Spirit of the Tides (2) 2/2 — End of turn: if unspent Mana, gain +1/+2.
            R(r, 75558, "TID_000", card => Triggered(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) => { if (c.RemainingMana > 0) Buff(g, s, (IPlayable)s, "TID_000e"); })));
            R(r, 75559, "TID_000e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // [TID_001] Moonbeam (1) — Deal 1 damage to an enemy, twice.
            R(r, 76117, "TID_001", card =>
            {
                Target(card, enemy: true);
                Power(card, ComplexTask.Create(Dmg(1, EntityType.TARGET, true), Dmg(1, EntityType.TARGET, true)));
            });

            // [TID_002] Herald of Nature (3) 3/3 — Battlecry: If you've cast a Nature spell while holding this, give other minions +1/+1.
            R(r, 75560, "TID_002", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastNatureWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!CastNatureWhileHolding((IPlayable)s)) return;
                    foreach (var m in FriendlyMinions(c).Where(m => m.Id != s.Id).ToArray())
                        Buff(g, s, m, "TID_002e");
                }));
            });
            R(r, 75561, "TID_002e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TID_003] Tidelost Burrower (4) 4/4 — Battlecry: Dredge. If it's a Murloc, summon a 2/2 copy of it.
            R(r, 75586, "TID_003", card => Power(card, DredgeBattlecry("client/TID_003/v1", (g, c, s, chosen) =>
            {
                if (!IsRace(chosen, Race.MURLOC) || c.BoardZone.IsFull) return;
                var copy = (Minion)Entity.FromCard(c, chosen.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                Generic.SummonBlock(g, copy, -1, s);
                if (copy.Zone == c.BoardZone) Buff(g, s, copy, "TID_003e2");
            })));
            R(r, 76467, "TID_003e2", card => Enchant(card, Effects.SetAttack(2), Effects.SetMaxHealth(2)));

            // [TID_004] Clownfish (3) 3/2 — Battlecry: Your next two Murlocs cost (2) less.
            R(r, 75589, "TID_004", card => Power(card, new CustomTask((g, c, s, t, k) => Buff(g, s, c, "TID_004e", 2))));
            R(r, 77566, "TID_004e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion && IsRace(p, Race.MURLOC))
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Minion m && IsRace(m, Race.MURLOC)),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        int left = s[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1;
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1] = left;
                        if (left <= 0) ((Enchantment)s).Remove();
                    })
                }
            });
            R(r, 77567, "TID_004e2", card => Enchant(card, Effects.ReduceCost(2)));

            // [TID_005] Command of Neptulon (5) — Summon two 5/4 Elementals with Rush. Overload: (1)
            R(r, 75590, "TID_005", card => Power(card, ComplexTask.Repeat(new SummonTask("TID_005t", SummonSide.SPELL), 2)));
            R(r, 75591, "TID_005t");

            // [TID_074] Ancient Krakenbane (3) 3/3 — Battlecry: If you've cast 3 spells while holding this, deal 5 damage.
            R(r, 76224, "TID_074", card =>
            {
                card.ConsumesHistory = true;
                Target(card, optional: true);
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                PoweredAim.Register(card, whilePowered: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (Cast3SpellsWhileHolding((IPlayable)s) && t is ICharacter target)
                        Generic.DamageCharFunc((IPlayable)s, target, 5, false);
                }));
            });

            // [TID_075] Shellshot (3) — Deal 3 damage to a random enemy minion. Repeat with 1 less damage.
            R(r, 76225, "TID_075", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int dmg = 3; dmg > 0; dmg--)
                {
                    var victim = Pick(g, EnemyMinions(c));
                    if (victim == null) return;
                    Generic.DamageCharFunc((IPlayable)s, victim, dmg, true);
                }
            })));

            // [TID_077] Lightray (9) 5/5 Taunt — Costs (1) less for each Paladin card you've played this game.
            R(r, 76258, "TID_077", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                        .Count(f => f.ControllerId == p.Controller.Id && f.DefinitionKnown && CardClassRules.IsClassCard(f.Definition.ReadDefinition(), CardClass.PALADIN)))
                };
            });

            // [TID_078] Shattershambler (1) 1/3 — Battlecry: Your next Deathrattle minion costs (1) less, but immediately dies when played.
            R(r, 76259, "TID_078", card => Power(card, Grant("TID_078e", EntityType.CONTROLLER)));
            R(r, 89054, "TID_078e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Card.Deathrattle)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Minion m && m.Card.Deathrattle),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m && m.Card.Deathrattle) m.Destroy();
                        ((Enchantment)s).Remove();
                    })
                }
            });
            R(r, 89055, "TID_078e2", card => Enchant(card, Effects.ReduceCost(1)));

            // [TID_080] Inkveil Ambusher (2) 1/2 Stealth — Has +3 Attack and Immune while attacking.
            R(r, 76261, "TID_080", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ATTACK) { TriggerSource = TriggerSource.SELF, SingleTask = Grant("TID_080e2", EntityType.SOURCE) },
                    new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Minion me)
                                RemoveTemporaryAttackBuffs(me, "TID_080e2");
                        })
                    })
            });
            R(r, 79989, "TID_080e2", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Enchant = new Enchant(Effects.Attack_N(3))
            });

            // [TID_085] Herald of Light (3) 3/4 — Battlecry: If you've cast a Holy spell while holding this, restore 6 Health to all friendly characters.
            R(r, 76583, "TID_085", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastHolyWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!CastHolyWhileHolding((IPlayable)s)) return;
                    foreach (var ch in Friendlies(c).ToArray())
                        ch.TakeHeal((IPlayable)s, 6);
                }));
            });

            // [TID_098] Myrmidon (3) 3/4 — After you cast a spell on this minion, draw a card.
            R(r, 73427, "TID_098", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                new DrawTask()));

            // [TID_099] K9-0tron (2) 2/3 — Battlecry: Dredge. If it's a 1-Cost minion, summon it.
            R(r, 76223, "TID_099", card => Power(card, DredgeBattlecry("client/TID_099/v1", (g, c, s, chosen) =>
            {
                if (chosen is Minion m && m.Cost == 1 && !c.BoardZone.IsFull)
                {
                    Generic.RemoveFromZone(c, m);
                    Generic.SummonBlock(g, m, -1, s);
                }
            })));

            // [TID_700] Disarming Elemental (4) 4/4 — Battlecry: Dredge for your opponent. Set its Cost to (6).
            R(r, 74988, "TID_700", card => Power(card, new DecisionBattlecryTask("client/TID_700/v1",
                ChooseOpponentDeckBottom(),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = ChosenDredgeEntity(g, k);
                    if (chosen == null || chosen.Zone != c.Opponent.DeckZone) return;
                    c.Opponent.DeckZone.PutOnTop(chosen);
                    Buff(g, s, chosen, "TID_700e");
                }))));
            R(r, 78239, "TID_700e", card => Enchant(card, Effects.SetCost(6)));

            // [TID_704] Fossil Fanatic (2) 2/2 — After your hero attacks, draw a Fel spell.
            R(r, 75072, "TID_704", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) => DrawWhere(g, c, p => IsSchoolSpell(p, SpellSchool.FEL)))));

            // [TID_706] Herald of Chaos (3) 3/4 Lifesteal — Battlecry: If you've cast a Fel spell while holding this, gain Rush.
            R(r, 75552, "TID_706", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastFelWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (CastFelWhileHolding((IPlayable)s)) Buff(g, s, (IPlayable)s, "TID_706e");
                }));
            });
            R(r, 78498, "TID_706e", card => Enchant(card, Keyword(GameTag.RUSH)));

            // [TID_707] Submerged Spacerock (2) 2/2 — Deathrattle: Add two Arcane Mage spells to your hand. They are Temporary.
            R(r, 75555, "TID_707", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomPool(g, c, s, x => x.Type == CardType.SPELL && CardClassRules.IsClassCard(x, CardClass.MAGE) && x[GameTag.SPELL_SCHOOL] == (int)SpellSchool.ARCANE);
                for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                {
                    var picked = Pick(g, pool);
                    if (picked == null) break;
                    var entity = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    TemporaryRules.Make(entity);
                    Generic.AddHandPhase(c, entity);
                }
            })));
            R(r, 79605, "TID_707e");

            // [TID_708] Polymorph: Jellyfish (3) — Transform a minion into a 4/1 Jellyfish with Spell Damage +2.
            R(r, 75556, "TID_708", card =>
            {
                Target(card, minion: true);
                Power(card, new TransformTask("TID_708t", EntityType.TARGET));
            });
            R(r, 75557, "TID_708t");

            // [TID_709] Lady Naz'jar (5) 5/5 — While in your hand, transforms after you cast a Fire, Frost, or Arcane spell.
            void ConfigureNazjarShift(Card card)
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventSource is Spell sp
                            && (IsSchoolSpell(sp, SpellSchool.FIRE) || IsSchoolSpell(sp, SpellSchool.FROST) || IsSchoolSpell(sp, SpellSchool.ARCANE))),
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is IPlayable me) || me.Zone != c.HandZone || !(t is Spell sp)) return;
                            string next = IsSchoolSpell(sp, SpellSchool.ARCANE) ? "TID_709t"
                                : IsSchoolSpell(sp, SpellSchool.FIRE) ? "TID_709t2"
                                : IsSchoolSpell(sp, SpellSchool.FROST) ? "TID_709t3" : null;
                            var nextCard = next == null ? null : Cards.FromId(next);
                            if (nextCard == null || me.Card.IsSameCardAs(nextCard)) return;
                            Generic.ChangeEntityBlock(c, me, nextCard, true);
                        })
                    }
                };
            }
            R(r, 72024, "TID_709", ConfigureNazjarShift);
            R(r, 72032, "TID_709t", card =>
            {
                ConfigureNazjarShift(card);
                card.Power.PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var sp in c.HandZone.Where(p => p is Spell).ToArray())
                        Buff(g, s, sp, "TID_709e");
                });
            });
            R(r, 72033, "TID_709t2", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                ConfigureNazjarShift(card);
                card.Power.PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion victim)) return;
                    var adj = c.Opponent.BoardZone.Interactable
                        .Where(m => Alive(m) && m.Id != victim.Id && Math.Abs(m.ZonePosition - victim.ZonePosition) == 1)
                        .ToArray();
                    Generic.DamageCharFunc((IPlayable)s, victim, 5, false);
                    DamageAll(s, adj, 2, false);
                });
            });
            R(r, 72034, "TID_709t3", card =>
            {
                ConfigureNazjarShift(card);
                card.Power.PowerTask = new ArmorTask(8);
            });
            R(r, 78378, "TID_709e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TID_710] Snapdragon (3) 3/3 — Battlecry: Give all Battlecry minions in your deck +1/+1.
            R(r, 75579, "TID_710", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in c.DeckZone.Where(p => p is Minion && p.Card[GameTag.BATTLECRY] > 0).ToArray())
                    Buff(g, s, m, "TID_710e");
            })));
            R(r, 80542, "TID_710e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));

            // [TID_713] Bubbler (1) 2/4 — After this minion takes exactly one damage, destroy it.
            R(r, 71646, "TID_713", card => Triggered(card, TriggerType.TAKE_DAMAGE, TriggerSource.SELF,
                new DestroyTask(EntityType.SOURCE),
                condition: new SelfCondition(p => p.Game.CurrentEventData?.EventNumber == 1)));

            // [TID_715] Clash of the Colossals (3) — Add a random Colossal minion to both players' hands. Yours costs (2) less.
            R(r, 75633, "TID_715", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = ColossalPool(g, c, s);
                var mine = Give(c, s, Pick(g, pool));
                if (mine != null) Buff(g, s, mine, "TID_715e");
                Give(c.Opponent, s, Pick(g, pool));
            })));
            R(r, 75634, "TID_715e", card => Enchant(card, Effects.ReduceCost(2)));

            // [TID_716] Tidal Revenant (8) 5/8 — Battlecry: Deal 5 damage. Gain 8 Armor.
            R(r, 75635, "TID_716", card =>
            {
                Target(card, optional: true);
                Power(card, ComplexTask.Create(Dmg(5, EntityType.TARGET), new ArmorTask(8)));
            });

            // [TID_717] Herald of Shadows (3) 4/2 — Battlecry: If you've cast a Shadow spell while holding this, steal 2 Health from a minion.
            R(r, 73445, "TID_717", card =>
            {
                card.ConsumesHistory = true;
                Target(card, minion: true, optional: true);
                card.PoweredUpWhen(CastShadowWhileHolding);
                PoweredAim.Register(card, whilePowered: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!CastShadowWhileHolding((IPlayable)s) || !(t is Minion victim) || !(s is Minion me)) return;
                    bool same = victim.Controller == c;
                    Buff(g, s, victim, same ? "TID_717eb" : "TID_717e");
                    Buff(g, s, me, same ? "TID_717e2b" : "TID_717e2");
                }));
            });
            R(r, 74676, "TID_717e", card => Enchant(card, Effects.Health_N(-2)));
            R(r, 79578, "TID_717eb", card => Enchant(card, Effects.Health_N(-2)));
            R(r, 79577, "TID_717e2", card => Enchant(card, Effects.Health_N(2)));
            R(r, 79579, "TID_717e2b", card => Enchant(card, Effects.Health_N(2)));

            // [TID_718] Immolate (4) — Light every card in the opponent's hand on fire. In 3 turns, any still in hand are destroyed!
            R(r, 75637, "TID_718", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var def = Cards.FromId("TID_718e");
                var countdown = Enchantment.GetInstance(c, (IPlayable)s, c.Opponent, def, 3);
                def.Power.Trigger?.Activate(countdown);
                foreach (var h in c.Opponent.HandZone.ToArray())
                    Buff(g, s, h, "TID_718e2", countdown.Id);
            })));
            R(r, 75638, "TID_718e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentPlayer != c.Opponent) return;
                        if (--s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
                        int originId = s.Id;
                        foreach (var h in c.Opponent.HandZone.Where(p =>
                            p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2" && e[GameTag.TAG_SCRIPT_DATA_NUM_1] == originId) == true).ToArray())
                            Generic.DiscardBlock(c.Opponent, h);
                        ((Enchantment)s).Remove();
                    })
                }
            });
            R(r, 79479, "TID_718e2", card => card.Power = new Power { RetainEnchantmentActor = true });

            // [TID_719] Commander Ulthok (5) 7/7 — Battlecry: Your opponent's cards cost Health instead of Mana next turn.
            R(r, 75639, "TID_719", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var def = Cards.FromId("TID_719e");
                var ench = Enchantment.GetInstance(c.Opponent, (IPlayable)s, c.Opponent, def);
                def.Power.Aura?.Activate(ench);
                def.Power.Trigger?.Activate(ench);
            })));
            R(r, 75640, "TID_719e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Keyword(GameTag.CARD_COSTS_HEALTH)) { Restless = true, Condition = new SelfCondition(p => p != null) },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentPlayer == c) ((Enchantment)s).Remove();
                    })
                }
            });

            // [TID_744] Coilfang Constrictor (4) 5/4 — Battlecry: Look at 3 cards in your opponent's hand and choose one. It can't be played next turn.
            R(r, 85810, "TID_744", card => Power(card, new DecisionBattlecryTask("client/TID_744/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, DiscoverEntityAction.Select),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen != null && chosen.Zone == c.Opponent.HandZone)
                        PlayLockRules.LockHand(chosen, (IPlayable)s, "TID_744e", ownerEnds: 1);
                }))));
            R(r, 85812, "TID_744e", card => card.Power = new Power { Trigger = PlayLockRules.Expiry() });

            // [TID_920] Drown (4) — Put an enemy minion on the bottom of your deck.
            R(r, 80120, "TID_920", card =>
            {
                Target(card, minion: true, enemy: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m) PutMinionOnBottom(c, m, s);
                }));
            });

            // [TID_931] Jackpot! (2) — Add two random spells from other classes that cost (5) or more to your hand.
            R(r, 80121, "TID_931", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomPool(g, c, s, x => x.Type == CardType.SPELL && x.Cost >= 5 && x.Class != c.HeroClass && x.Class != CardClass.NEUTRAL);
                for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                    Give(c, s, Pick(g, pool));
            })));

            // [TID_949] Front Lines (9) — Summon a minion from each player's deck. Repeat until either side is full.
            R(r, 80117, "TID_949", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int guard = 0; guard < 14 && !c.BoardZone.IsFull && !c.Opponent.BoardZone.IsFull; guard++)
                {
                    var mine = SummonFromDeck(g, c, s, _ => true);
                    var theirs = SummonFromDeck(g, c.Opponent, s, _ => true);
                    if (mine == null && theirs == null) return;
                }
            })));
        }
    }
}
