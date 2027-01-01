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
    internal static class ParadiseShamanWarlockWarriorCards
    {
        private static readonly (int School, string Marker)[] CarressSchools =
        {
            (1, "Draw 2 cards"),
            (2, "enemy hero"),
            (3, "Freeze"),
            (4, "Taunt"),
            (5, "Restore"),
            (6, "Destroy"),
            (7, "all enemy minions"),
        };

        private static readonly (int Dbf, string Id)[] CarressForms =
        {
            (111622, "VAC_449t"), (111623, "VAC_449t1"), (111624, "VAC_449t2"), (111626, "VAC_449t3"),
            (111627, "VAC_449t4"), (111628, "VAC_449t5"), (111629, "VAC_449t6"), (111630, "VAC_449t7"),
            (111631, "VAC_449t8"), (111632, "VAC_449t9"), (111633, "VAC_449t10"), (111634, "VAC_449t11"),
            (111635, "VAC_449t12"), (111636, "VAC_449t13"), (111637, "VAC_449t14"), (111638, "VAC_449t15"),
            (111639, "VAC_449t16"), (111640, "VAC_449t17"), (111641, "VAC_449t18"), (111642, "VAC_449t19"),
            (111643, "VAC_449t20")
        };

        internal static void Apply(RegisterCard register)
        {
            // ======================== SHAMAN ========================

            // [VAC_301] Razzle-Dazzler (7) — Battlecry: Summon a random 5-Cost minion. Repeat for each spell school you've cast this game.
            register(106303, "VAC_301", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    int n = 1 + SpellSchoolsCast(c).Count;
                    for (int i = 0; i < n && !c.BoardZone.IsFull; i++)
                        Summon(g, c, RandomMinionOfCost(g, c, s, 5), s);
                });
            });

            // [VAC_305] Frosty Décor (5) — Summon two 2/4 Elementals with Taunt and "Deathrattle: Gain 4 Armor".
            register(106307, "VAC_305", card => card.Power = new Power { PowerTask = new SummonTask("VAC_305t", 2) });
            register(109353, "VAC_305t", card => card.Power = new Power { DeathrattleTask = new ArmorTask(4) });

            // [VAC_308] Siren Song (2) — Get two random spells from spell schools you haven't cast this game.
            register(106310, "VAC_308", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    var cast = SpellSchoolsCast(c);
                    var unusedSchools = Enumerable.Range(1, 7).Where(sc => !cast.Contains(sc)).ToList();
                    foreach (int school in Sample(g, unusedSchools, 2))
                    {
                        var spell = RandomCard(g, c, s, PoolDestination.Hand,
                            x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == school);
                        if (spell != null) AddToHand(c, s, spell);
                    }
                });
            });

            // [VAC_323] Malted Magma (2) — Drink chain: Deal $1 damage to all enemies. (3 Drinks)
            RegisterDrinkChain(register,
                106532, "VAC_323", 108858, "VAC_323t", 108859, "VAC_323t2",
                null,
                new DamageTask(1, EntityType.ENEMIES, true));

            // [VAC_324] Matching Outfits (4) — Transform a minion into a random one that costs (1) more, then summon a copy of it.
            register(106535, "VAC_324", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    var into = RandomMinionOfCost(g, c, s, m.Cost + 1);
                    if (into == null) return;
                    var owner = m.Controller;
                    var transformed = Generic.ChangeEntityBlock(owner, m, into, true) as Minion;
                    if (transformed != null && !c.BoardZone.IsFull)
                        Generic.Copy(c, s, transformed, Zone.PLAY);
                });
            });

            // [VAC_328] Meltemental (3) — Taunt. This is permanently Frozen.
            register(106534, "VAC_328", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, new Effect(GameTag.FROZEN, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) => { if (s is Minion m && !m.IsSilenced) m.IsFrozen = true; })
                }
            });

            // [VAC_329] Natural Talent (3) — Get a random Naga and a random spell. They cost (2) less.
            register(106536, "VAC_329", card => SetPower(card, (g, c, s, t, k) =>
            {
                var naga = RandomCard(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x.IsRace(Race.NAGA));
                var spell = RandomCard(g, c, s, PoolDestination.Hand, x => x.Type == CardType.SPELL);
                foreach (var got in new[] { naga, spell })
                {
                    var added = AddToHand(c, s, got);
                    if (added != null) GiveCostLess(g, s, added, 2);
                }
            }));

            // [VAC_449] Carress, Cabaret Star (3) — While in your hand, play two different spell schools to transform.
            register(108964, "VAC_449", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] > 0),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not IPlayable me || me.Zone != c.HandZone) return;
                        var spell = (t ?? g.CurrentEventData?.EventSource as IPlayable) as Spell;
                        if (spell == null) return;
                        int school = spell.Card[GameTag.SPELL_SCHOOL];
                        if (school <= 0 || school > 15) return;
                        int bit = 1 << school;
                        int mask = me[GameTag.TAG_SCRIPT_DATA_NUM_2];
                        if ((mask & bit) != 0) return;
                        mask |= bit;
                        me[GameTag.TAG_SCRIPT_DATA_NUM_2] = mask;
                        var seen = new List<int>();
                        for (int sc = 1; sc <= 15; sc++)
                            if ((mask & (1 << sc)) != 0) seen.Add(sc);
                        me[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Min(seen.Count, 2);
                        if (seen.Count < 2) return;
                        var pair = new HashSet<int> { seen[0], seen[1] };
                        Card matchedForm = null;
                        foreach (var (_, formId) in CarressForms)
                        {
                            var candidate = Cards.FromId(formId);
                            if (candidate != null && CarressSchoolsOf(candidate).ToHashSet().SetEquals(pair))
                            {
                                matchedForm = candidate;
                                break;
                            }
                        }
                        if (matchedForm != null)
                        {
                            using (c.HandZone.BeginCardStateMutation())
                                Generic.ChangeEntityBlock(c, me, matchedForm, true);
                        }
                    })
                }
            });
            register(111625, "VAC_449e1", card => Enchant(card, Effects.AttackHealth_N(2)));
            foreach (var (dbf, formId) in CarressForms)
            {
                register(dbf, formId, card =>
                {
                    var schools = CarressSchoolsOf(card);
                    SetPower(card, (g, c, s, t, k) =>
                    {
                        foreach (int sc in schools) ApplyCarressBonus(g, c, s, sc);
                    });
                });
            }

            // [VAC_954] Cabaret Headliner (4) — Battlecry: Reduce the Cost of a spell of each school in your hand by (2).
            register(108338, "VAC_954", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var grp in c.HandZone.Where(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] > 0)
                    .GroupBy(p => p.Card[GameTag.SPELL_SCHOOL]).ToArray())
                {
                    var nonzero = grp.Where(p => p.Cost > 0).ToList();
                    var pick = Pick(g, nonzero.Count > 0 ? nonzero : grp.ToList());
                    if (pick != null) Buff(g, s, pick, "VAC_954e1");
                }
            }));
            register(111648, "VAC_954e1", card => Enchant(card, Effects.ReduceCost(2)));

            // [WORK_011] Hydration Totem (2) — At the end of your turn, give adjacent minions +1/+1.
            register(110763, "WORK_011", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || me.Zone != c.BoardZone) return;
                        foreach (var neighbor in me.GetAdjacentMinions())
                            Buff(g, s, neighbor, "WORK_011e");
                    })
                }
            });
            register(110764, "WORK_011e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [WORK_030] Icecrown Brochure (2) <-> [WORK_030t] Blackrock Brochure (2) (Flips each turn.)
            register(110848, "WORK_030", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is not Minion m) return;
                        var neighbors = m.GetAdjacentMinions();
                        new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, m, k);
                        foreach (var n in neighbors)
                            if (!n.IsDead && !n.ToBeDestroyed) ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, n, k);
                    }),
                    Trigger = BrochureFlipTrigger("WORK_030t")
                };
            });
            register(110847, "WORK_030t", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is not Minion m) return;
                        var neighbors = m.GetAdjacentMinions();
                        new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, m, k);
                        foreach (var n in neighbors)
                            if (!n.IsDead && !n.ToBeDestroyed) new DamageTask(1, EntityType.TARGET, true).Process(g, c, s, n, k);
                    }),
                    Trigger = BrochureFlipTrigger("WORK_030")
                };
            });

            // ======================== WARLOCK ========================

            // [VAC_939] Eat! The! Imp! (2) — Destroy a friendly minion to draw 3 cards.
            register(107796, "VAC_939", card =>
            {
                TargetFriendlyMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new DestroyTask(EntityType.TARGET), new DrawTask(3))
                };
            });

            // [VAC_940] Party Fiend (1) — Battlecry: Summon two 1/1 Felbeasts. Deal 3 damage to your hero.
            register(107797, "VAC_940", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new SummonTask("VAC_940t", 2), new DamageTask(3, EntityType.HERO))
            });
            register(107798, "VAC_940t");

            // [VAC_941] Announce Darkness (1) — Replace your Hero Power and non-Warlock cards with Warlock ones. They cost (1) less.
            register(107807, "VAC_941", card => SetPower(card, (g, c, s, t, k) =>
            {
                new ReplaceHeroPower(Cards.FromId("CS2_056")).Process(g, c, s, null, k);
                if (c.Hero.HeroPower is HeroPower hp)
                {
                    hp[GameTag.HEROPOWER_ACTIVATIONS_THIS_TURN] = 0;
                    hp.IsExhausted = false;
                    Buff(g, s, hp, "VAC_941e");
                }
                var pool = CollectiblePool(g, c, s, PoolDestination.Hand)
                    .Where(x => x.Class == CardClass.WARLOCK).ToList();
                if (pool.Count == 0)
                {
                    if (Loader.CampaignFormats.Past is { } fmt)
                    {
                        var mode = Loader.CampaignFormats.Mode(g);
                        pool = Cards.All.Where(x => x.Collectible && x.Class == CardClass.WARLOCK && fmt.IsCardLegal(x, mode)).ToList();
                    }
                    else
                    {
                        pool = Cards.All.Where(x => x.Collectible && x.Class == CardClass.WARLOCK).ToList();
                    }
                }
                if (pool.Count == 0) return;
                foreach (var p in c.HandZone.Where(x => !CardClassRules.IsAllowedInDeck(x.Card, CardClass.WARLOCK) || x.Card.Class == CardClass.NEUTRAL).ToArray())
                {
                    using (c.HandZone.BeginCardStateMutation())
                    {
                        var now = Generic.ChangeEntityBlock(c, p, Pick(g, pool), true);
                        if (now != null) Buff(g, s, now, "VAC_941e");
                    }
                }
                foreach (var p in c.DeckZone.Where(x => !CardClassRules.IsAllowedInDeck(x.Card, CardClass.WARLOCK) || x.Card.Class == CardClass.NEUTRAL).ToArray())
                {
                    var now = Generic.ChangeEntityBlock(c, p, Pick(g, pool), true);
                    if (now != null) Buff(g, s, now, "VAC_941e");
                }
            }));
            register(109460, "VAC_941e", card => Enchant(card, Effects.ReduceCost(1)));

            // [VAC_942] Fearless Flamejuggler (2) — Battlecry: Gain stats equal to the damage your hero has taken this turn.
            register(107812, "VAC_942", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    int n = HeroDamageThisTurn(c);
                    if (n > 0 && s is Minion me) Buff(g, me, me, "VAC_942e", n, n);
                });
            });
            register(109709, "VAC_942e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [VAC_943] Sacrificial Imp (3) — Deathrattle: If it's your turn, summon a 6/6 Imp with Taunt.
            register(107813, "VAC_943", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (g.CurrentPlayer == c) Summon(g, c, Cards.FromId("VAC_943t"), s);
                })
            });
            register(107814, "VAC_943t");

            // [VAC_944] Cursed Souvenir (2) — Give a minion +3/+3 and "At the start of your turn, deal 3 damage to your hero."
            register(107815, "VAC_944", card =>
            {
                TargetMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("VAC_944e", EntityType.TARGET) };
            });
            register(107817, "VAC_944e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(3)),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Minion m && m.Zone == m.Controller.BoardZone && g.CurrentPlayer == m.Controller)
                            new DamageTask(3, EntityType.HERO, false).Process(g, m.Controller, m, null, k);
                    })
                }
            });

            // [VAC_945] Party Planner Vona (6) — Battlecry: If you've taken 8 damage on your turns, summon Ourobos.
            register(107816, "VAC_945", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(VonaReady);
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, VonaProgress);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (DamageTakenOnOwnTurns(c) >= 8) Summon(g, c, Cards.FromId("VAC_945t"), s);
                });
            });
            register(107818, "VAC_945e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
                DeathrattleTask = new SummonTask("VAC_945t")
            });
            register(110862, "VAC_945t", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    var target = Pick(g, c.HandZone.Where(p => p is Minion));
                    if (target != null) Buff(g, s, target, "VAC_945e");
                })
            });

            // [VAC_951] "Health" Drink (3) — Drink chain: Lifesteal. Deal $3 damage to a minion. (3 Drinks)
            RegisterDrinkChain(register,
                107923, "VAC_951", 111600, "VAC_951t", 111601, "VAC_951t2",
                TargetMinion,
                new DamageTask(3, EntityType.TARGET, true));

            // [VAC_952] Felfire Bonfire (4) — Deal $4 damage to a minion. If it dies, your next Deathrattle minion costs (3) less.
            register(107925, "VAC_952", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    new DamageTask(4, EntityType.TARGET, true).Process(g, c, s, m, k);
                    if (m.IsDead || m.ToBeDestroyed || m.Health <= 0)
                        Buff(g, s, c, "VAC_952e");
                });
            });
            register(115824, "VAC_952e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                {
                    Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle)
                },
                Trigger = new Trigger(TriggerType.PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            register(115825, "VAC_952e2", card => Enchant(card, Effects.ReduceCost(3)));

            // [WORK_007] Deadline (2) — Tradeable, Temporary. Destroy a minion.
            register(110759, "WORK_007", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    HandEntryTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is IPlayable p && !TemporaryRules.IsTemporary(p)) TemporaryRules.Make(p);
                    }),
                    PowerTask = new DestroyTask(EntityType.TARGET)
                };
            });

            // [WORK_008] Fine Print (4) — Deal $4 damage to all minions. (Excess damage hits your hero.)
            register(110760, "WORK_008", card => SetPower(card, (g, c, s, t, k) =>
            {
                var minions = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                    .Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                int excess = DealSpellDamageAndMeasureExcess(g, (IPlayable)s, minions, 4);
                if (excess > 0) new DamageTask(excess, EntityType.HERO, false).Process(g, c, s, null, k);
            }));

            // [WORK_009] Imployee of the Month (2) — Battlecry: Give a friendly minion Lifesteal.
            register(110761, "WORK_009", card =>
            {
                BattlecryFriendlyMinion(card);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("Work_009e", EntityType.TARGET) };
            });
            register(117639, "Work_009e", card => Enchant(card, Effects.Lifesteal));

            // ======================== WARRIOR ========================

            // [VAC_337] Line Cook (3) — Tradeable, Taunt. When you draw this, get a copy of it.
            register(107766, "VAC_337", card => card.Power = new Power
            {
                TopdeckTask = new CustomTask((g, c, s, t, k) =>
                {
                    if (!c.HandZone.IsFull) Generic.Copy(c, s, (IPlayable)s, Zone.HAND);
                })
            });

            // [VAC_338] Cup o' Muscle (1) — Drink chain: Give a minion in your hand +2/+1. (3 Drinks)
            RegisterDrinkChain(register,
                107767, "VAC_338", 110330, "VAC_338t", 110331, "VAC_338t2",
                null,
                new CustomTask((g, c, s, t, k) =>
                {
                    var m = Pick(g, c.HandZone.Where(p => p is Minion));
                    if (m != null) Buff(g, s, m, "VAC_338e");
                }));
            register(107768, "VAC_338e", card => Enchant(card, Effects.Attack_N(2), Effects.Health_N(1)));

            // [VAC_339] Muensterosity (9) — Taunt. At the end of your turn, summon an Elemental with stats equal to this minion's.
            register(107769, "VAC_339", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || me.Zone != c.BoardZone || c.BoardZone.IsFull) return;
                        var el = Summon(g, c, Cards.FromId("VAC_339t"), s);
                        if (el != null)
                        {
                            el.AttackDamage = Math.Max(0, me.AttackDamage);
                            el.BaseHealth = Math.Max(1, me.Health);
                            el.Damage = 0;
                        }
                    })
                }
            });
            register(109192, "VAC_339t");

            // [VAC_341] Undercooked Calamari (4) — Battlecry: Destroy an enemy minion with Attack less than or equal to this minion's.
            register(107771, "VAC_341", card =>
            {
                BattlecryEnemyMinion(card);
                card.SourceTargetingPredicate = (src, target) =>
                    target is Minion m && m.AttackDamage <= (src is Minion me ? me.AttackDamage : src.Card.ATK);
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) };
            });

            // [VAC_525] The Ryecleaver (5, Weapon) — REAL hand bread-position sandwich implementation!
            // Battlecry and Deathrattle: Get a Slice of Bread. (Get 2 to Sandwich any minions in between!)
            ISimpleTask giveSlice = new CustomTask((g, c, s, t, k) =>
            {
                AddToHand(c, s, Cards.FromId("VAC_525t1"));
                CombineBreadInHand(c, s);
            });
            register(106377, "VAC_525", card => card.Power = new Power
            {
                PowerTask = giveSlice,
                DeathrattleTask = giveSlice
            });
            register(106378, "VAC_525e", card => card.Power = new Power());
            register(109194, "VAC_525t1", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_LITERALLY_UNPLAYABLE] = 0 });
                card.Power = new Power();
            });
            register(109195, "VAC_525t2", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, (g, c, s, t, k) =>
                {
                    var stuffed = PayloadRules.Entries(s, SandwichPayloadKey)
                        .OfType<Minion>()
                        .OrderBy(m => m[PayloadRules.Value])
                        .ToArray();
                    foreach (var m in stuffed)
                    {
                        if (c.BoardZone.IsFull) break;
                        if (m.Zone?.Type != Zone.SETASIDE) continue;
                        m.Zone.Remove(m);
                        if (m.Controller != c) SwapRules.TransferController(m, c);
                        m[PayloadRules.Stored] = 0;
                        m[PayloadRules.Owner] = 0;
                        m[PayloadRules.Key] = 0;
                        m[PayloadRules.Value] = 0;
                        Generic.SummonBlock(g, m, -1, s);
                    }
                });
            });

            // [VAC_526] Char (4) — Deal $7 damage to a minion. Give a random minion in your hand stats equal to the excess damage.
            register(106379, "VAC_526", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    int excess = DealSpellDamageAndMeasureExcess(g, (IPlayable)s, new[] { m }, 7);
                    if (excess <= 0) return;
                    var inHand = Pick(g, c.HandZone.Where(p => p is Minion));
                    if (inHand != null) Buff(g, s, inHand, "VAC_526e", excess, excess);
                });
            });
            register(106380, "VAC_526e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // [VAC_527] Draconic Delicacy (8) — Rush, Elusive. Can only take 1 damage at a time.
            register(106381, "VAC_527", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData != null && g.CurrentEventData.EventNumber > 1)
                            g.CurrentEventData.EventNumber = 1;
                    })
                }
            });

            // [VAC_528] All You Can Eat (3) — Draw three minions of different minion types.
            register(106382, "VAC_528", card => SetPower(card, (g, c, s, t, k) =>
            {
                var usedRaces = new HashSet<Race>();
                int drawnCount = 0;
                var shuffled = Sample(g, c.DeckZone.Where(p => p is Minion), c.DeckZone.Count);
                foreach (var p in shuffled)
                {
                    if (drawnCount >= 3 || p.Zone != c.DeckZone) break;
                    var races = p.Card.Races;
                    if (races.Count == 0) continue;
                    // Pick a minion type not yet drawn (ALL counts as any unused type).
                    bool isAll = races.Contains(Race.ALL);
                    Race chosenRace = isAll
                        ? Enum.GetValues(typeof(Race)).Cast<Race>().FirstOrDefault(r => r != Race.INVALID && r != Race.ALL && !usedRaces.Contains(r))
                        : races.FirstOrDefault(r => r != Race.INVALID && !usedRaces.Contains(r));
                    if (chosenRace == Race.INVALID) continue;
                    usedRaces.Add(chosenRace);
                    Generic.Draw(c, p);
                    drawnCount++;
                }
            }));

            // [VAC_533] Food Fight (3) — Summon a 0/4 Entrée for your opponent. When it dies, summon a minion from your deck.
            register(106390, "VAC_533", card => SetPower(card, (g, c, s, t, k) =>
                Summon(g, c.Opponent, Cards.FromId("VAC_533t"), s)));
            register(106391, "VAC_533t", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                    SummonFromDeck(g, c.Opponent, s, p => true))
            });

            // [WORK_021] Reserved Spot (3) — Give a random minion in your hand +4/+4. If it's the only one there, reduce its Cost by (2).
            register(110780, "WORK_021", card =>
            {
                card.PoweredUpWhen(ExactlyOneMinionInHand);
                SetPower(card, (g, c, s, t, k) =>
                {
                    var minions = c.HandZone.Where(p => p is Minion).ToList();
                    if (minions.Count == 0) return;
                    bool alone = minions.Count == 1;
                    var target = Pick(g, minions);
                    if (target == null) return;
                    Buff(g, s, target, "WORK_021e");
                    if (alone) GiveCostLess(g, s, target, 2);
                });
            });
            register(117638, "WORK_021e", card => Enchant(card, Effects.AttackHealth_N(4)));

            // [WORK_022] Punch Card (3) — Give your hero +3 Attack and "Also damages adjacent minions" this turn.
            register(110783, "WORK_022", card => SetPower(card, (g, c, s, t, k) => Buff(g, s, c.Hero, "WORK_022e")));
            register(110784, "WORK_022e", card => OneTurnEnchant(card,
                Effects.Attack_N(3),
                new Effect(CombatRules.Cleave, EffectOperator.SET, 1)));

            // [WORK_023] Alloy Advisor (4) — Taunt. Whenever this takes damage, gain 3 Armor.
            register(110785, "WORK_023", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new ArmorTask(3)
                }
            });
        }

        private static bool VonaReady(IPlayable p) => p?.Controller != null && DamageTakenOnOwnTurns(p.Controller) >= 8;
        private static int VonaProgress(IPlayable p) => p?.Controller == null ? 0 : Math.Min(8, DamageTakenOnOwnTurns(p.Controller));
        private static bool ExactlyOneMinionInHand(IPlayable p) => p?.Controller != null && p.Controller.HandZone.Count(x => x is Minion) == 1;

        private static List<int> CarressSchoolsOf(Card form) =>
            CarressSchools
                .Select(x => (x.School, At: form.Text?.IndexOf(x.Marker, StringComparison.Ordinal) ?? -1))
                .Where(x => x.At >= 0)
                .OrderBy(x => x.At)
                .Select(x => x.School)
                .ToList();

        private static void ApplyCarressBonus(Game g, Controller c, IEntity s, int school)
        {
            switch (school)
            {
                case 1: new DrawTask(2).Process(g, c, s, null); break;
                case 2: new DamageTask(6, EntityType.OP_HERO, false).Process(g, c, s, null); break;
                case 3:
                    foreach (var m in Sample(g, c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed), 3))
                        ComplexTask.Freeze(EntityType.TARGET).Process(g, c, s, m);
                    break;
                case 4:
                    if (s is Minion me && me.Zone == c.BoardZone) { Buff(g, s, me, "VAC_449e1"); me.HasTaunt = true; }
                    break;
                case 5: new HealTask(6, EntityType.HERO).Process(g, c, s, null); break;
                case 6:
                    foreach (var m in Sample(g, c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed), 2))
                        m.Destroy();
                    break;
                case 7:
                    new DamageTask(2, EntityType.OP_MINIONS, false).Process(g, c, s, null);
                    break;
            }
        }
    }
}
