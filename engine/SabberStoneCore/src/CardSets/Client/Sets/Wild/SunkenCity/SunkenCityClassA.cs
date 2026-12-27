using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class SunkenCity
    {
        private static void ClassCardsA(Action<int, string, Action<Card>> r)
        {
            Druid(r);
            Hunter(r);
            Mage(r);
            Paladin(r);
            Priest(r);
        }

        private static void Druid(Action<int, string, Action<Card>> r)
        {
            // [TSC_650] Flipper Friends (5) — Choose One (tokens TSC_650a/d/t/t4 live in CoreFlipperFriends.cs).
            SabberStoneCore.Loader.ChooseOneOptions.Overrides["TSC_650"] = new[] { "TSC_650a", "TSC_650d" };
            R(r, 73462, "TSC_650");

            // [TSC_651] Seaweed Strike (3) — Deal 4 damage to a minion. If you played a Naga while holding this, also give your hero +4 Attack this turn.
            R(r, 73464, "TSC_651", card =>
            {
                card.ConsumesHistory = true;
                Target(card, minion: true);
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m) Generic.DamageCharFunc((IPlayable)s, m, 4, true);
                    if (PlayedNagaWhileHolding((IPlayable)s)) Buff(g, s, c.Hero, "TSC_651e");
                }));
            });
            R(r, 79736, "TSC_651e", card => Enchant(card, Effects.Attack_N(4)));

            // [TSC_652] Green-Thumb Gardener (6) 4/5 — Battlecry: Refresh empty Mana Crystals equal to the Cost of the highest Cost spell in your hand.
            R(r, 73465, "TSC_652", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                int max = c.HandZone.Where(p => p is Spell).Select(p => p.Cost).DefaultIfEmpty(0).Max();
                RefreshEmptyMana(c, max);
            })));

            // [TSC_653] Bottomfeeder (1) 1/3 — Deathrattle: Add a Bottomfeeder to the bottom of your deck with permanent +2/+2.
            R(r, 73466, "TSC_653", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                var next = PutOnBottom(c, s, Cards.FromId("TSC_653"));
                if (next == null) return;
                int stacks = (s[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0 ? s[GameTag.TAG_SCRIPT_DATA_NUM_1] : 0) + 1;
                next[GameTag.TAG_SCRIPT_DATA_NUM_1] = stacks;
                Effects.Attack_N(2).ApplyTo(next);
                Effects.Health_N(2).ApplyTo(next);
                for (int i = 1; i < stacks; i++)
                {
                    Effects.Attack_N(2).ApplyTo(next);
                    Effects.Health_N(2).ApplyTo(next);
                }
            })));

            // [TSC_654] Aquatic Form (0) — Dredge. If you have the Mana to play the card this turn, draw it.
            R(r, 73774, "TSC_654", card => Power(card, DredgeSpell("client/TSC_654/v1", (g, c, s, chosen) =>
            {
                if (chosen.Zone == c.DeckZone && chosen.Cost <= c.RemainingMana)
                    Generic.Draw(c, chosen);
            })));

            // [TSC_657] Dozing Kelpkeeper (1) 4/5 — Rush. Starts Dormant. After you've cast 5 Mana worth of spells, awaken.
            R(r, 73712, "TSC_657", card =>
            {
                card.ConsumesHistory = true;
                card.Dormant = new DormantDefinition(null, "TSC_657e",
                    awakenCondition: new SelfCondition(p =>
                    {
                        var q = p.Game.HistoryFacts.Query;
                        long cp = DormantRules.SleepCheckpoint(p);
                        int spent = q.Plays().Where(f => f.Sequence > cp && f.ControllerId == p.Controller.Id && f.CardType == CardType.SPELL)
                            .Sum(f => Math.Max(0, f.PaidCost));
                        return spent >= 5;
                    }));
            });
            R(r, 73717, "TSC_657e");

            // [TSC_658] Hedra the Heretic (7) 4/5 — Battlecry: For each spell you've cast while holding this, summon a minion of that spell's Cost.
            R(r, 73713, "TSC_658", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastSpellWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var cast in SpellsWhileHolding((IPlayable)s))
                    {
                        if (c.BoardZone.IsFull) return;
                        int cost = cast.DefinitionKnown ? cast.Definition.ReadDefinition().Cost : -1;
                        if (cost < 0) continue;
                        var pool = RandomPool(g, c, s, x => x.Type == CardType.MINION && x.Cost == cost);
                        if (pool.Count == 0) continue;
                        var pick = Pick(g, pool);
                        if (pick != null) SummonCard(g, c, s, pick.Id);
                    }
                }));
            });

            // [TSC_927] Azsharan Gardens (1) — Give all minions in your hand +1/+1. Put a 'Sunken Gardens' on the bottom of your deck.
            R(r, 72336, "TSC_927", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in c.HandZone.Where(p => p is Minion).ToArray())
                    Buff(g, s, m, "TSC_927e");
                PutOnBottom(c, s, Cards.FromId("TSC_927t"));
            })));
            R(r, 75465, "TSC_927e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));
            R(r, 72337, "TSC_927t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in c.HandZone.Where(p => p is Minion)
                    .Concat(c.DeckZone.Where(p => p is Minion))
                    .Concat(FriendlyMinions(c)).ToArray())
                    Buff(g, s, m, "TSC_927e");
            })));
        }

        private static void Hunter(Action<int, string, Action<Card>> r)
        {
            // [TSC_023] Barbed Nets (1) — Deal 2 damage to an enemy. If you played a Naga while holding this, choose a second target.
            R(r, 71709, "TSC_023", card =>
            {
                card.ConsumesHistory = true;
                Target(card, enemy: true);
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                Power(card, new DecisionSpellTask("client/TSC_023/v1",
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is ICharacter first) Generic.DamageCharFunc((IPlayable)s, first, 2, true);
                        k.Number = PlayedNagaWhileHolding((IPlayable)s) ? 1 : 0;
                        g.Resolution.CurrentEffect.CapturedCandidateIds = k.Number == 1
                            ? Enemies(c).Where(ch => ch.Id != t?.Id).Select(ch => ch.Id).ToArray()
                            : Array.Empty<int>();
                    }),
                    new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.CapturedBoard, SelectorSide.Both, includeHeroes: true)),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        int secondId = g.Resolution.CurrentEffect.LastSelectionEntityId;
                        if (secondId != 0 && g.IdEntityDic.TryGetValue(secondId, out var second) && second is ICharacter ch && !ch.IsDead)
                            Generic.DamageCharFunc((IPlayable)s, ch, 2, true);
                    })));
            });

            // [TSC_070] Harpoon Gun (3) 3/2 weapon — After your hero attacks, Dredge. If it's a Beast, reduce its Cost by (2).
            R(r, 74755, "TSC_070", card => Triggered(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                AfterAttackRules.Register(74755,
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop(),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = ChosenDredgeEntity(g, k);
                        if (chosen != null && IsRace(chosen, Race.BEAST))
                            Effects.ReduceCost(2).ApplyTo(chosen);
                    }))));

            // [TSC_071] Twinbow Terrorcoil (4) 4/4 — Battlecry: If you've cast a spell while holding this, your next spell casts twice.
            R(r, 74881, "TSC_071", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastSpellWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (CastSpellWhileHolding((IPlayable)s)) Buff(g, s, c, "TSC_071e");
                }));
            });
            R(r, 74883, "TSC_071e", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Spell sp)) return;
                    ((Enchantment)s).Remove();
                    var copy = Entity.FromCard(c, sp.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    var target = sp.CardTarget != 0 && g.IdEntityDic.TryGetValue(sp.CardTarget, out var te) && te is ICharacter ch && !ch.IsDead ? ch : null;
                    new PlayTask(PlayType.SPELL, EntityType.TARGET).Process(g, c, s, target, new TaskStack { Playables = new[] { copy } });
                })));
            R(r, 74882, "TSC_071e2");

            // [TSC_072] Conch's Call (3) — Draw a Naga and a spell.
            R(r, 74884, "TSC_072", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                DrawWhere(g, c, p => p is Minion && IsRace(p, Race.NAGA));
                DrawWhere(g, c, p => p is Spell);
            })));

            // [TSC_073] Raj Naz'jan (2) 2/3 — After you cast a spell, deal damage equal to its Cost to the enemy Hero.
            R(r, 74886, "TSC_073", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Spell sp && sp.Cost > 0)
                        Generic.DamageCharFunc((IPlayable)s, c.Opponent.Hero, sp.Cost, false);
                })));

            // [TSC_929] Emergency Maneuvers (2) Secret — When a friendly minion dies, summon a copy of it. It's Dormant for 1 turn.
            R(r, 72340, "TSC_929", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    OrderDeathByPlay = true,
                    SingleTask = new CustomTask((g, c, secret, victim, k) =>
                    {
                        if (!(victim is Minion dead) || dead.Controller != c || c.BoardZone.IsFull) return;
                        var copy = (Minion)Entity.FromCard(c, dead.Card, new EntityData { [GameTag.CREATOR] = secret.Id, [GameTag.DISPLAYED_CREATOR] = secret.Id });
                        Generic.SummonBlock(g, copy, -1, secret);
                        DormantRules.Make(copy, 1, "TSC_647e", secret);
                    })
                }
            });
            R(r, 77245, "TSC_929t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    OrderDeathByPlay = true,
                    SingleTask = new CustomTask((g, c, secret, victim, k) =>
                    {
                        if (!(victim is Minion dead) || dead.Controller != c) return;
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        {
                            var copy = (Minion)Entity.FromCard(c, dead.Card, new EntityData { [GameTag.CREATOR] = secret.Id, [GameTag.DISPLAYED_CREATOR] = secret.Id });
                            Generic.SummonBlock(g, copy, -1, secret);
                            DormantRules.Make(copy, 1, "TSC_647e", secret);
                        }
                    })
                }
            });

            // [TSC_945] Azsharan Saber (4) 4/3 Rush — Deathrattle: Put a 'Sunken Saber' on the bottom of your deck.
            R(r, 72896, "TSC_945", card => Death(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_945t")))));
            R(r, 78159, "TSC_945t", card => Death(card, new CustomTask((g, c, s, t, k) => SummonFromDeck(g, c, s, p => IsRace(p, Race.BEAST)))));

            // [TSC_946] Urchin Spines (1) — Your spells this turn are Poisonous.
            R(r, 72897, "TSC_946", card => Power(card, Grant("TSC_946e", EntityType.CONTROLLER)));
            R(r, 74878, "TSC_946e", card => Triggered(card, TriggerType.TURN_END, TriggerSource.ALL,
                new CustomTask((g, c, s, t, k) => ((Enchantment)s).Remove())));
            R(r, 74877, "TSC_946e2");

            // [TSC_947] Naga's Pride (3) — Summon two 2/2 Lionfish. If you played a Naga while holding this, give them +1/+1.
            R(r, 72928, "TSC_947", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    bool boost = PlayedNagaWhileHolding((IPlayable)s);
                    for (int i = 0; i < 2; i++)
                    {
                        var fish = SummonCard(g, c, s, "TSC_947t");
                        if (boost && fish != null) Buff(g, s, fish, "TSC_947e");
                    }
                }));
            });
            R(r, 74880, "TSC_947e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(1)));
            R(r, 86800, "TSC_947t");
        }

        private static void Mage(Action<int, string, Action<Card>> r)
        {
            // [TSC_054] Mecha-Shark (3) 4/3 — After you summon a Mech, deal 3 damage randomly split among all enemies.
            R(r, 72649, "TSC_054", card => Triggered(card, TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF,
                new CustomTask((g, c, s, t, k) => SplitDamage(g, c, s, () => Enemies(c), 3)),
                condition: new SelfCondition(p => IsRace(p, Race.MECHANICAL))));

            // [TSC_055] Seafloor Gateway (3) — Draw a Mech. Reduce the Cost of Mechs in your hand by (1).
            R(r, 72650, "TSC_055", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                DrawWhere(g, c, p => IsRace(p, Race.MECHANICAL));
                foreach (var m in c.HandZone.Where(p => IsRace(p, Race.MECHANICAL)).ToArray())
                    Buff(g, s, m, "TSC_055e");
            })));
            R(r, 78120, "TSC_055e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TSC_056] Volcanomancy (2) — Choose a minion. When it dies, deal 3 damage to all other minions.
            R(r, 72651, "TSC_056", card =>
            {
                Target(card, minion: true);
                Power(card, Grant("TSC_056e", EntityType.TARGET));
            });
            R(r, 78671, "TSC_056e", card => Death(card, new CustomTask((g, c, s, t, k) =>
            {
                int deadId = s is Enchantment e ? e.Target?.Id ?? 0 : s.Id;
                DamageAll(s, AllMinions(c).Where(m => m.Id != deadId), 3, false);
            })));

            // [TSC_087] Commander Sivara (4) 3/5 — Battlecry: If you've cast 3 spells while holding this, add those spells back to your hand.
            R(r, 77609, "TSC_087", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    var casts = SpellsWhileHolding((IPlayable)s);
                    if (casts.Length < 3) return;
                    foreach (var cast in casts.Take(3))
                        if (cast.DefinitionKnown && !c.HandZone.IsFull)
                            Give(c, s, cast.Definition.Materialize());
                }));
            });

            // [TSC_620] Spitelash Siren (4) 2/5 — After you play a Naga, refresh 2 Mana Crystals (switch to spell); after you cast a spell, refresh 2 (switch to Naga).
            R(r, 71996, "TSC_620", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            var ev = (g.CurrentEventData?.EventSource ?? t) as Minion;
                            if (s[SirenExpectsSpellTag] != 0 || ev == null || ev.Id == s.Id || !IsRace(ev, Race.NAGA)) return;
                            RefreshEmptyMana(c, 2);
                            s[SirenExpectsSpellTag] = 1;
                        })
                    },
                    new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            var sp = (g.CurrentEventData?.EventSource ?? t) as Spell;
                            if (s[SirenExpectsSpellTag] != 1 || sp == null) return;
                            RefreshEmptyMana(c, 2);
                            s[SirenExpectsSpellTag] = 0;
                        })
                    })
            });

            // [TSC_642] Trench Surveyor (1) 1/2 — Battlecry: Dredge. If it's a Mech, draw it.
            R(r, 72925, "TSC_642", card => Power(card, DredgeBattlecry("client/TSC_642/v1", (g, c, s, chosen) =>
            {
                if (IsRace(chosen, Race.MECHANICAL) && chosen.Zone == c.DeckZone)
                    Generic.Draw(c, chosen);
            })));

            // [TSC_643] Spellcoiler (2) 2/3 — Battlecry: If you've cast a spell while holding this, Discover a spell.
            R(r, 72924, "TSC_643", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CastSpellWhileHolding);
                Power(card, new DecisionBattlecryTask("client/TSC_643/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        CastSpellWhileHolding((IPlayable)s)
                            ? PickMany(g, RandomPool(g, c, s, x => x.Type == CardType.SPELL), 3).ToArray()
                            : Array.Empty<Card>()),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var offer = k.Playables?.LastOrDefault();
                        if (offer != null && !c.HandZone.IsFull) Give(c, s, offer.Card);
                    })));
            });

            // [TSC_776] Azsharan Sweeper (3) 3/4 — Battlecry: Put a 'Sunken Sweeper' on the bottom of your deck.
            R(r, 77016, "TSC_776", card => Power(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_776t")))));
            R(r, 77017, "TSC_776t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomPool(g, c, s, x => x.Type == CardType.MINION && IsRaceCard(x, Race.MECHANICAL));
                for (int i = 0; i < 3 && !c.HandZone.IsFull; i++)
                {
                    var given = Give(c, s, Pick(g, pool));
                    if (given != null) Effects.ReduceCost(1).ApplyTo(given);
                }
            })));

            // [TSC_948] Gifts of Azshara (2) — Draw a card. If you played a Naga while holding this, do it again.
            R(r, 72929, "TSC_948", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    Generic.Draw(c);
                    if (PlayedNagaWhileHolding((IPlayable)s)) Generic.Draw(c);
                }));
            });
        }

        private static bool HoldingHolySpell(IPlayable p) =>
            p.Controller.HandZone.Any(h => h.Id != p.Id && IsSchoolSpell(h, SpellSchool.HOLY));

        private static void Paladin(Action<int, string, Action<Card>> r)
        {
            // [TSC_060] Shimmering Sunfish (3) 2/5 — Battlecry: If you're holding a Holy spell, gain Taunt and Divine Shield.
            R(r, 73431, "TSC_060", card =>
            {
                card.PoweredUpWhen(HoldingHolySpell);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion me) || !c.HandZone.Any(h => IsSchoolSpell(h, SpellSchool.HOLY))) return;
                    me.HasTaunt = true;
                    me.HasDivineShield = true;
                }));
            });

            // [TSC_061] The Garden's Grace (10) — Give a minion +4/+4 and Divine Shield. Costs (1) less for each Mana spent on Holy spells this game.
            R(r, 73434, "TSC_061", card =>
            {
                card.ConsumesHistory = true;
                Target(card, minion: true);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => ManaSpentOnSchoolSpellsThisGame(p.Controller, SpellSchool.HOLY)),
                    PowerTask = Grant("TSC_061e", EntityType.TARGET)
                };
            });
            R(r, 77864, "TSC_061e", card => Enchant(card, Effects.Attack_N(4), Effects.Health_N(4), Keyword(GameTag.DIVINE_SHIELD)));

            // [TSC_074] Kotori Lightblade (2) 2/3 — After you cast a Holy spell on this, cast it again on another friendly minion.
            R(r, 78113, "TSC_074", card => Triggered(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Spell sp) || !IsSchoolSpell(sp, SpellSchool.HOLY)) return;
                    var other = Pick(g, FriendlyMinions(c).Where(m => m.Id != s.Id));
                    if (other == null) return;
                    var copy = Entity.FromCard(c, sp.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    new PlayTask(PlayType.SPELL, EntityType.TARGET).Process(g, c, s, other, new TaskStack { Playables = new[] { copy } });
                })));

            // [TSC_076] Immortalized in Stone (7) — Summon a 4/8, 2/4, and 1/2 Elemental with Taunt (tokens live in CorePriestPaladinCards.cs).
            R(r, 80112, "TSC_076", card => Power(card, ComplexTask.Create(
                new SummonTask("TSC_076t3", SummonSide.SPELL),
                new SummonTask("TSC_076t2", SummonSide.SPELL),
                new SummonTask("TSC_076t", SummonSide.SPELL))));

            // [TSC_079] Radar Detector (2) — Scan the bottom 5 cards of your deck. Draw any Mechs found this way, then shuffle your deck.
            R(r, 76250, "TSC_079", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var bottom = c.DeckZone.Take(5).ToArray();
                foreach (var p in bottom)
                    if (IsRace(p, Race.MECHANICAL) && !c.HandZone.IsFull)
                        Generic.Draw(c, p);
                c.DeckZone.Shuffle();
            })));

            // [TSC_083] Seafloor Savior (2) 2/2 — Battlecry: Dredge. If it's a minion, give it this minion's Attack and Health.
            R(r, 77018, "TSC_083", card => Power(card, DredgeBattlecry("client/TSC_083/v1", (g, c, s, chosen) =>
            {
                if (!(chosen is Minion) || !(s is Minion me)) return;
                Buff(g, s, chosen, "TSC_083e");
                Effects.Attack_N(Math.Max(0, me.AttackDamage)).ApplyTo(chosen);
                Effects.Health_N(Math.Max(0, me.BaseHealth)).ApplyTo(chosen);
            })));
            R(r, 80795, "TSC_083e");

            // [TSC_644] Azsharan Mooncatcher (3) 4/2 Divine Shield — Battlecry: Put a 'Sunken Mooncatcher' on the bottom of your deck.
            R(r, 72926, "TSC_644", card => Power(card, new CustomTask((g, c, s, t, k) => PutOnBottom(c, s, Cards.FromId("TSC_644t")))));
            R(r, 74957, "TSC_644t", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                if (s is Minion me && !c.BoardZone.IsFull)
                    Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
            })));

            // [TSC_952] Holy Maki Roll (1) — Restore 2 Health. Repeatable this turn (tag 1114 NON_KEYWORD_ECHO already on card).
            R(r, 73424, "TSC_952", card =>
            {
                Target(card);
                Power(card, new HealTask(2, EntityType.TARGET));
            });
        }

        private static void Priest(Action<int, string, Action<Card>> r)
        {
            // [TSC_209] Whirlpool (8) — Destroy all minions and all copies of them (wherever they are).
            R(r, 72481, "TSC_209", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var targets = AllMinions(c).ToArray();
                var ids = new HashSet<int>(targets.Select(m => m.Card.Identity));
                foreach (var m in targets) m.Destroy();
                foreach (var pl in new[] { c, c.Opponent })
                {
                    foreach (var p in pl.HandZone.Where(x => ids.Contains(x.Card.Identity)).ToArray())
                        Generic.DiscardBlock(pl, p);
                    foreach (var p in pl.DeckZone.Where(x => ids.Contains(x.Card.Identity)).ToArray())
                    {
                        pl.DeckZone.Remove(p);
                        pl.GraveyardZone.Add(p);
                    }
                }
            })));

            // [TSC_210] Illuminate (0) — Dredge. If it's a spell, reduce its Cost by (3).
            R(r, 72482, "TSC_210", card => Power(card, DredgeSpell("client/TSC_210/v1", (g, c, s, chosen) =>
            {
                if (chosen is Spell) Effects.ReduceCost(3).ApplyTo(chosen);
            })));

            // [TSC_211] Whispers of the Deep (1) — Silence a friendly minion, then deal damage equal to its Attack randomly split among all enemy minions.
            R(r, 72483, "TSC_211", card =>
            {
                Target(card, minion: true, friendly: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m)) return;
                    m.Silence();
                    int baseDmg = Math.Max(0, m.AttackDamage);
                    int total = SpellDamageRules.Amount((IPlayable)s, baseDmg);
                    SplitDamage(g, c, s, () => EnemyMinions(c), total, isSpell: false);
                }));
            });

            // [TSC_212] Handmaiden (3) 2/3 — Battlecry: If you've cast 3 spells while holding this, draw 3 cards.
            R(r, 72484, "TSC_212", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(Cast3SpellsWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (Cast3SpellsWhileHolding((IPlayable)s))
                        for (int i = 0; i < 3; i++) Generic.Draw(c);
                }));
            });

            // [TSC_213] Queensguard (2) 1/2 — Battlecry: Gain +1/+1 for each spell you've cast this turn.
            R(r, 72485, "TSC_213", card =>
            {
                card.ConsumesHistory = true;
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    int n = PlayerSpellsCastThisTurn(c);
                    if (n <= 0 || !(s is Minion me)) return;
                    Buff(g, s, me, "TSC_213e");
                    Effects.Attack_N(n).ApplyTo(me);
                    Effects.Health_N(n).ApplyTo(me);
                }));
            });
            R(r, 73776, "TSC_213e");

            // [TSC_215] Serpent Wig (1) — Give a minion +1/+2. If you played a Naga while holding this, add a Serpent Wig to your hand.
            R(r, 72487, "TSC_215", card =>
            {
                card.ConsumesHistory = true;
                Target(card, minion: true);
                card.PoweredUpWhen(PlayedNagaWhileHolding);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m) Buff(g, s, m, "TSC_215e");
                    if (PlayedNagaWhileHolding((IPlayable)s)) Give(c, s, Cards.FromId("TSC_215"));
                }));
            });
            R(r, 73907, "TSC_215e", card => Enchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // [TSC_702] Switcheroo (5) — Draw 2 minions. Swap their Health.
            R(r, 80118, "TSC_702", card => Power(card, new CustomTask((g, c, s, t, k) =>
            {
                var a = DrawWhere(g, c, p => p is Minion) as Minion;
                var b = DrawWhere(g, c, p => p is Minion) as Minion;
                if (a == null || b == null) return;
                int ha = Math.Max(1, a.BaseHealth), hb = Math.Max(1, b.BaseHealth);
                Buff(g, s, a, "TSC_702e");
                Effects.SetMaxHealth(hb).ApplyTo(a);
                Buff(g, s, b, "TSC_702e");
                Effects.SetMaxHealth(ha).ApplyTo(b);
            })));
            R(r, 80119, "TSC_702e");

            // [TSC_775] Azsharan Ritual (4) — Silence a minion and summon a copy of it. Put a 'Sunken Ritual' on the bottom of your deck.
            R(r, 77374, "TSC_775", card =>
            {
                Target(card, minion: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m)
                    {
                        m.Silence();
                        if (!c.BoardZone.IsFull) SummonCard(g, c, s, m.Card.Id);
                    }
                    PutOnBottom(c, s, Cards.FromId("TSC_775t"));
                }));
            });
            R(r, 77378, "TSC_775t", card =>
            {
                Target(card, minion: true);
                Power(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m)) return;
                    m.Silence();
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++) SummonCard(g, c, s, m.Card.Id);
                }));
            });

            // [TSC_828] Priestess Valishj (1) 1/3 — Battlecry: Refresh an empty Mana Crystal for each spell you've cast this turn.
            R(r, 71945, "TSC_828", card =>
            {
                card.ConsumesHistory = true;
                Power(card, new CustomTask((g, c, s, t, k) => RefreshEmptyMana(c, PlayerSpellsCastThisTurn(c))));
            });
        }
    }
}
