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
    internal static class WhizbangMagePaladinCards
    {
        private static readonly string[] WisdomballSpellIds =
        {
            "CORE_CS2_023", "CS2_027", "CS2_022", "CS2_024", "CORE_CS2_029",
            "CORE_EX1_287", "CORE_EX1_289", "CORE_CS2_028", "EX1_277", "CS2_032"
        };

        private static bool WisdomballHelpful(Controller c, Card spell)
        {
            if (spell == null || !spell.Implemented) return false;
            if (spell.IsSecret) return !c.SecretZone.IsFull && !c.SecretZone.Any(up => up.Card.IsSameCardAs(spell));
            if (spell.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET))
                return c.Opponent.BoardZone.AnyInteractable(m => Alive(m) && !m.HasStealth && !m.CantBeTargetedBySpells);
            if (spell.Id is "CORE_CS2_028" or "CS2_032")
                return c.Opponent.BoardZone.AnyInteractable(Alive);
            return true;
        }

        private static bool DeckHasNoMinions(IPlayable card) => NoMinionsInDeck(card.Controller);

        private static bool CastHolySpellThisTurn(IPlayable card) =>
            CountHolySpellsCast(card.Game, card.Controller, thisTurnOnly: true) > 0;

        private static Card[] SpotTheDifferenceOffers(Game g, Controller c, IEntity s) =>
            DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Summon,
                x => x.Type == CardType.MINION && x.Cost == 3));

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // ========================== MAGE (13) ==========================

            // [MIS_107] Malfunction
            R(r, 105573, "MIS_107", card =>
            {
                card.PoweredUpWhen(DeckHasNoMinions);
                Power(card, (g, c, s, t, k) =>
                {
                    int hits = SpellDamageRules.Amount(s as IPlayable, NoMinionsInDeck(c) ? 6 : 3);
                    for (int i = 0; i < hits; i++)
                    {
                        var victim = Pick(g, c.Opponent.BoardZone.Interactable.Where(Alive));
                        if (victim == null) break;
                        victim.TakeDamage(s as IPlayable, 1);
                    }
                });
            });

            // [MIS_302] Buy One, Get One Freeze
            R(r, 108619, "MIS_302", card =>
            {
                Target(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion m)) return;
                    m.IsFrozen = true;
                    if (!c.BoardZone.IsFull && Generic.Copy(c, s, m, Zone.PLAY) is Minion copy && Alive(copy))
                        copy.IsFrozen = true;
                });
            });

            // [MIS_303] Darkmoon Magician
            R(r, 108620, "MIS_303", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Minion me) || !Alive(me) || t == null) return;
                        int targetCost = t.Card.Cost + 1;
                        var pool = AnyClassPool(g, c, s, PoolDestination.Other,
                            x => x.Type == CardType.SPELL && x.Cost == targetCost).ToArray();
                        var picked = Pick(g, pool);
                        if (picked == null) return;
                        var cast = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = me.Id });
                        AutoPlayRules.Play(cast, me);
                    })
                }
            });

            // [TOY_037] Hidden Objects
            R(r, 102449, "TOY_037", card => Power(card, new DecisionSpellTask("wild/TOY_037/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand, x => x.IsSecret)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var got = ClaimChosenToHand(c, k);
                    if (got != null) Buff(g, s, got, "TOY_037e");
                }))));
            R(r, 109226, "TOY_037e", card => Enchant(card, Effects.SetCost(1)));

            // [TOY_370] Triplewick Trickster
            R(r, 103266, "TOY_370", card => Power(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++) DamageRandomEnemy(g, c, s, 2);
            }));

            // [TOY_371] Manufacturing Error
            R(r, 103269, "TOY_371", card =>
            {
                card.PoweredUpWhen(DeckHasNoMinions);
                Power(card, (g, c, s, t, k) =>
                {
                    var drawn = new List<IPlayable>();
                    for (int i = 0; i < 3; i++)
                    {
                        var d = Generic.Draw(c);
                        if (d != null && d.Zone == c.HandZone) drawn.Add(d);
                    }
                    if (NoMinionsInDeck(c))
                        foreach (var d in drawn) Buff(g, s, d, "TOY_371e");
                });
            });
            R(r, 109527, "TOY_371e", card => Enchant(card, Effects.ReduceCost(3)));

            // [TOY_372] Yogg in the Box
            R(r, 103270, "TOY_372", card =>
            {
                card.PoweredUpWhen(DeckHasNoMinions);
                Power(card, (g, c, s, t, k) =>
                {
                    bool big = NoMinionsInDeck(c);
                    var pool = AnyClassPool(g, c, s, PoolDestination.Other,
                        x => x.Type == CardType.SPELL && (!big || x.Cost >= 5)).ToArray();
                    for (int i = 0; i < 5 && g.State != State.COMPLETE; i++)
                    {
                        var picked = Pick(g, pool);
                        if (picked == null) break;
                        var cast = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = s.Id });
                        AutoPlayRules.Play(cast, s);
                    }
                });
            });

            // [TOY_373] Puzzlemaster Khadgar + Magic Wisdomball (TOY_373t)
            R(r, 108515, "TOY_373", card => Power(card, new WeaponTask("TOY_373t")));
            R(r, 103271, "TOY_373t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Weapon ball) || c.Hero.Weapon != ball || ball.ToBeDestroyed) return;
                        var useful = WisdomballSpellIds.Select(Cards.FromId).Where(x => WisdomballHelpful(c, x)).ToArray();
                        var picked = Pick(g, useful);
                        if (picked != null)
                        {
                            var cast = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = ball.Id });
                            AutoPlayRules.Play(cast, ball, preferEnemies: true);
                        }
                        if (c.Hero.Weapon == ball && !ball.ToBeDestroyed) ball.Damage += 1;
                    })
                }
            });

            // [TOY_374] Spot the Difference
            R(r, 103347, "TOY_374", card =>
            {
                card.PoweredUpWhen(DeckHasNoMinions);
                Power(card, new DecisionSpellTask("wild/TOY_374/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => SpotTheDifferenceOffers(g, c, s), DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        ClaimChosenToBoard(g, c, s, k);
                        if (NoMinionsInDeck(c)) s[CombatRules.ScratchTag1] = 1;
                    }),
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        s[CombatRules.ScratchTag1] > 0 ? SpotTheDifferenceOffers(g, c, s) : Array.Empty<Card>(), DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (s[CombatRules.ScratchTag1] > 0) ClaimChosenToBoard(g, c, s, k);
                    })));
            });

            // [TOY_375] Sleet Skater + Mini (TOY_375t)
            void ConfigSleetSkater(Card card)
            {
                Target(card, enemy: true, optional: true);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion m)) return;
                    m.IsFrozen = true;
                    if (m.AttackDamage > 0) new ArmorTask(m.AttackDamage).Process(g, c, s, null);
                });
            }
            R(r, 103348, "TOY_375", ConfigSleetSkater);
            R(r, 103349, "TOY_375t", ConfigSleetSkater);

            // [TOY_376] Watercolor Artist
            R(r, 103350, "TOY_376", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, IsFrostSpell);
                if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "TOY_376e1");
            }));
            R(r, 106075, "TOY_376e", card => Enchant(card, Effects.ReduceCost(1)));
            R(r, 106076, "TOY_376e1", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is IPlayable held && held.Zone == c.HandZone && held.Cost > 0)
                            Buff(g, e, held, "TOY_376e");
                    })
                }
            });

            // [TOY_377] Frost Lich Cross-Stitch
            R(r, 103352, "TOY_377", card =>
            {
                Target(card, minion: false);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is ICharacter ch)) return;
                    int dmg = SpellDamageRules.Amount(s as IPlayable, 3);
                    ch.TakeDamage(s as IPlayable, dmg);
                    if (ch.IsDead || ch.ToBeDestroyed || ch.Health <= 0)
                        SummonCard(g, c, Cards.FromId("CS2_033"), s);
                });
            });

            // [TOY_378] The Galactic Projection Orb
            R(r, 103354, "TOY_378", card =>
            {
                card.ConsumesHistory = true;
                Power(card, (g, c, s, t, k) =>
                {
                    var byCost = g.HistoryFacts.Query.Casts()
                        .Where(f => f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player
                            && f.Outcome == HistoryCastOutcome.Completed
                            && f.EntityId != s.Id && f.DefinitionKnown)
                        .Select(f => f.Definition.ReadDefinition())
                        .Where(def => def.Type == CardType.SPELL && !def.IsSameCardAs(s.Card))
                        .GroupBy(def => def.Cost)
                        .OrderBy(grp => grp.Key)
                        .ToArray();
                    foreach (var grp in byCost)
                    {
                        if (g.State == State.COMPLETE) break;
                        var picked = Pick(g, grp);
                        if (picked == null) continue;
                        var cast = Entity.FromCard(c, picked, new EntityData { [GameTag.CREATOR] = s.Id });
                        AutoPlayRules.Play(cast, s, preferEnemies: true);
                    }
                });
            });

            // ========================== PALADIN (13) ==========================

            // [MIS_700] Whack-A-Gnoll
            R(r, 105499, "MIS_700", card => Power(card, new DecisionSpellTask("wild/MIS_700/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, PastCards(g, c, x => x.Type == CardType.WEAPON && CardClassRules.IsAllowedInDeck(x, CardClass.PALADIN))), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var got = ClaimChosenToHand(c, k);
                    if (got != null) Buff(g, s, got, "MIS_700e");
                }))));
            R(r, 114209, "MIS_700e", card => Enchant(card, Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // [MIS_709] Holy Glowsticks
            R(r, 105556, "MIS_709", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastHolySpellThisTurn);
                Target(card);
                card.Power = new Power
                {
                    PowerTask = new DamageTask(4, EntityType.TARGET, true),
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => CountHolySpellsCast(p.Game, p.Controller, thisTurnOnly: true) > 0))
                };
            });

            // [MIS_918] Flickering Lightbot + Gigantic (MIS_918t)
            void ConfigLightbot(Card card)
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => CountHolySpellsCast(p.Game, p.Controller, thisTurnOnly: false))
                };
            }
            R(r, 105281, "MIS_918", ConfigLightbot);
            R(r, 106663, "MIS_918t", ConfigLightbot);

            // [TOY_716] Flash Sale
            R(r, 105822, "TOY_716", card => Power(card, (g, c, s, t, k) =>
            {
                SummonCard(g, c, Cards.FromId("CORE_GVG_085"), s);
                foreach (var ally in c.BoardZone.Interactable.Where(Alive).ToArray())
                    Buff(g, s, ally, "TOY_716e");
            }));
            R(r, 105824, "TOY_716e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // [TOY_808] Crafter's Aura (timed Aura via native AuraSpellRules)
            R(r, 103629, "TOY_808", card => AuraSpellRules.Declare(card, ticks: 3, clock: AuraSpellClock.OwnerEnd,
                effect: new CustomTask((g, c, s, t, k) =>
                {
                    var pool = AnyClassPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 6).ToArray();
                    SummonCard(g, c, Pick(g, pool), s);
                })));

            // [TOY_809] Cardboard Golem
            R(r, 103630, "TOY_809", card => Power(card, (g, c, s, t, k) =>
            {
                var auras = c.SecretZone.Auras
                    .Concat(c.HandZone.OfType<Spell>())
                    .Concat(c.DeckZone.OfType<Spell>())
                    .Where(sp => sp.Card[(GameTag)3429] == 1)
                    .ToArray();
                foreach (var aura in auras)
                {
                    try { AuraSpellRules.Extend(aura, 1); }
                    catch (ArgumentException) { }
                }
            }));

            // [TOY_810] Painter's Virtue
            R(r, 103632, "TOY_810", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        foreach (var m in c.HandZone.OfType<Minion>().ToArray())
                            Buff(g, s, m, "TOY_810e");
                    })
                }
            });
            R(r, 105096, "TOY_810e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [TOY_811] Tigress Plushy + Mini (TOY_811t)
            R(r, 103633, "TOY_811");
            R(r, 103637, "TOY_811t");

            // [TOY_812] Pipsi Painthoof
            R(r, 103634, "TOY_812", card => Death(card, (g, c, s, t, k) =>
            {
                foreach (var kw in new[] { GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.TAUNT })
                {
                    if (c.BoardZone.IsFull) break;
                    var pick = Pick(g, c.DeckZone.OfType<Minion>().Where(m => m[kw] > 0 || m.Card[kw] > 0));
                    if (pick == null) continue;
                    c.DeckZone.Remove(pick);
                    Generic.SummonBlock(g, pick, -1, s);
                }
            }));

            // [TOY_813] Toy Captain Tarim + Mini (TOY_813t)
            void ConfigToyTarim(Card card)
            {
                Target(card, optional: true);
                Power(card, (g, c, s, t, k) =>
                {
                    if (s is Minion me && t is Minion m)
                        Buff(g, me, m, "TOY_813e3", me.AttackDamage, me.Health);
                });
            }
            R(r, 103635, "TOY_813", ConfigToyTarim);
            R(r, 104642, "TOY_813t", ConfigToyTarim);
            R(r, 104643, "TOY_813e3", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag });

            // [TOY_880] Wind-Up Enforcer
            R(r, 104796, "TOY_880", card =>
            {
                CombatRules.RegisterTradeUpgrade(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(s is Minion me)) return;
                    int copies = Math.Max(1, me[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    for (int i = 0; i < copies && !c.BoardZone.IsFull; i++)
                        Generic.Copy(c, s, me, Zone.PLAY);
                });
            });

            // [TOY_881] Fancy Packaging
            R(r, 104869, "TOY_881", card =>
            {
                Target(card, divineShield: true);
                Power(card, new AddEnchantmentTask("TOY_881e", EntityType.TARGET));
            });
            R(r, 112466, "TOY_881e", card => Enchant(card, Effects.Attack_N(2), Effects.Health_N(3)));

            // [TOY_882] Trinket Artist
            R(r, 104870, "TOY_882", card => Power(card, (g, c, s, t, k) =>
            {
                DrawWhere(g, c, p => p is Minion m && (m.HasDivineShield || m.Card[GameTag.DIVINE_SHIELD] > 0));
                DrawWhere(g, c, p => p is Spell && p.Card[(GameTag)3429] == 1);
            }));
        }
    }
}
