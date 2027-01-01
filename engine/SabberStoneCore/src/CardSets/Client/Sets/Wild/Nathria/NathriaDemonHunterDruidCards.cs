using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static int RelicLevel(Controller c)
        {
            var entry = PayloadRules.Entries(c, RelicCountKey).FirstOrDefault();
            return entry != null ? entry[PayloadRules.Value] : 0;
        }

        private static void IncrementRelicLevel(Controller c)
        {
            var entry = PayloadRules.Entries(c, RelicCountKey).FirstOrDefault();
            if (entry == null)
            {
                entry = PayloadRules.StoreCard(c, RelicCountKey, Cards.FromId("REV_834"), 0);
                entry[PayloadRules.Value] = 1;
            }
            else
            {
                entry[PayloadRules.Value] = entry[PayloadRules.Value] + 1;
            }
        }

        private static int ConsumeRelicCasts(Controller c)
        {
            // Relic Vault ("The next Relic you play this turn casts twice") only applies to player plays,
            // never to automatic casts from Artificer Xy'mox or similar effects.
            if (c[AutoPlayRules.Active] != 0) return 1;
            var vault = c.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "REV_942e");
            if (vault == null) return 1;
            vault.Remove();
            return 2;
        }

        private static void AutoCastRelic(Controller c, IEntity source, string relicId)
        {
            var spell = Entity.FromCard(c, Cards.FromId(relicId), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            AutoPlayRules.Play(spell, source);
        }

        private static void ResolveRelic(Game g, Controller c, IEntity source, string relicId)
        {
            int level = 1 + RelicLevel(c);
            switch (relicId)
            {
                case "REV_834": // Relic of Extinction: deal $@ damage to a random enemy minion, twice.
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var victim = Pick(g, EnemyBoard(c));
                        if (victim == null) break;
                        new DamageTask(level, EntityType.TARGET, true).Process(g, c, source, victim);
                    }
                    break;
                }
                case "REV_943": // Relic of Phantasms: summon two @/@ Spirits.
                {
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                    {
                        var spirit = (Minion)Entity.FromCard(c, Cards.FromId("REV_943t"), new EntityData
                        {
                            [GameTag.CREATOR] = source.Id,
                            [GameTag.DISPLAYED_CREATOR] = source.Id
                        });
                        spirit.AttackDamage = level;
                        spirit.BaseHealth = level;
                        Generic.SummonBlock(g, spirit, -1, source);
                    }
                    break;
                }
                case "REV_508": // Relic of Dimensions: draw two cards and reduce their Cost by (@).
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn != null && drawn.Zone == c.HandZone)
                            Buff(g, source, drawn, "REV_508e", num1: level);
                    }
                    break;
                }
            }
            IncrementRelicLevel(c);
        }

        private static void ApplyDemonHunter(Action<int, string, Action<Card>> register)
        {
            // MAW_008 Sightless Magistrate: Battlecry: Both players draw until they have 5 cards.
            R(register, 79549, "MAW_008", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var player in new[] { c, c.Opponent })
                {
                    for (int guard = 0; player.HandZone.Count < 5 && guard < 10; guard++)
                        if (Generic.Draw(player) == null) break;
                }
            })));

            // MAW_012 / MAW_012t All Fel Breaks Loose: Summon a friendly Demon that died this game. Infuse (3 Demons): 3 instead.
            ISimpleTask FelBreaks(int count) => new CustomTask((g, c, s, t, k) =>
            {
                var demons = FriendlyDeadMinions(g, c, card => card.IsRace(Race.DEMON));
                foreach (var demon in PickDistinct(g, demons, count))
                    SummonCard(g, c, s, demon);
            });
            InfuseRules.Register("MAW_012", "MAW_012t", 3, filter: m => m.Card.IsRace(Race.DEMON));
            R(register, 79593, "MAW_012", card => SetPower(card, FelBreaks(1)));
            R(register, 79595, "MAW_012t", card => SetPower(card, FelBreaks(3)));

            // MAW_014 / MAW_014e2 Prosecutor Mel'tranix: Opponent can only play left- and right-most cards on their next turn.
            R(register, 79598, "MAW_014", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                Buff(g, s, c.Opponent, "MAW_014e2");
                PlayLockRules.PublishHand(c.Opponent);
            })));
            R(register, 86230, "MAW_014e2", card =>
            {
                PlayLockRules.DeclareCardLock(card, held =>
                    held.Zone == held.Controller.HandZone
                    && held.Controller.HandZone.Count > 2
                    && held.ZonePosition > 0
                    && held.ZonePosition < held.Controller.HandZone.Count - 1);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Enchantment e && e.Target is Controller victim && g.CurrentPlayer == victim)
                            {
                                e.Remove();
                                PlayLockRules.PublishHand(victim);
                            }
                        })
                    }
                };
            });

            // REV_506 / REV_506e Sinful Brand: Brand an enemy minion. Whenever it takes damage, deal 1 damage to enemy hero.
            R(register, 78111, "REV_506", card =>
            {
                Target(card, minion: true, enemy: true);
                SetPower(card, new AddEnchantmentTask("REV_506e", EntityType.TARGET));
            });
            R(register, 78116, "REV_506e", card => SetTrigger(card, TriggerType.TAKE_DAMAGE, TriggerSource.ENCHANTMENT_TARGET,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Enchantment e && e.Target is Minion branded)
                        new DamageTask(1, EntityType.TARGET, false).Process(g, e.Controller, e.Creator ?? e, branded.Controller.Hero, k);
                })));

            // REV_507 / REV_507e Dispose of Evidence: Hero +3 Attack this turn. Pick from 3 cards in hand to shuffle into deck.
            R(register, 78117, "REV_507", card => SetPower(card, new DecisionSpellTask("client/REV_507/v1",
                new AddEnchantmentTask("REV_507e", EntityType.HERO),
                new DiscoverThenContinueTask((g, c, s, k) => SampleOwnHand(g, c, s, DatedRules.DisposeOfEvidenceLimit), BindOwnHandOffer),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    var real = ResolveBoundEntity(g, chosen);
                    if (real != null && real.Zone == c.HandZone)
                        Generic.ShuffleIntoDeck(c, s, c.HandZone.Remove(real));
                }))));
            R(register, 78187, "REV_507e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true }
            });

            // REV_508 / REV_508e Relic of Dimensions
            R(register, 78122, "REV_508", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int casts = ConsumeRelicCasts(c); casts > 0; casts--) ResolveRelic(g, c, s, "REV_508");
            })));
            R(register, 84576, "REV_508e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.ReduceCost(1)) { UseScriptTag = true }
            });

            // REV_509 Magnifying Glaive: After your hero attacks, draw until you have 3 cards.
            R(register, 78123, "REV_509", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) =>
                {
                    for (int guard = 0; c.HandZone.Count < 3 && guard < 10; guard++)
                        if (Generic.Draw(c) == null) break;
                })));

            // REV_510 Kryxis the Voracious: Battlecry: Discard your hand. Deathrattle: Draw 3 cards.
            R(register, 78125, "REV_510", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var held in c.HandZone.ToArray()) Generic.DiscardBlock(c, held);
                }),
                DeathrattleTask = new DrawTask(3)
            });

            // REV_511 Bibliomite: Battlecry: Choose a card in your hand to shuffle into your deck.
            R(register, 78150, "REV_511", card => SetPower(card, new DecisionBattlecryTask("client/REV_511/v1",
                new DiscoverThenContinueTask((g, c, s, k) => SampleOwnHand(g, c, s, DatedRules.ChooseFromWholeHand ? c.HandZone.Count : 3), BindOwnHandOffer),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    var real = ResolveBoundEntity(g, chosen);
                    if (real != null && real.Zone == c.HandZone)
                        Generic.ShuffleIntoDeck(c, s, c.HandZone.Remove(real));
                }))));

            // REV_834 Relic of Extinction
            R(register, 78469, "REV_834", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int casts = ConsumeRelicCasts(c); casts > 0; casts--) ResolveRelic(g, c, s, "REV_834");
            })));

            // REV_943 / REV_943t Relic of Phantasms
            R(register, 77616, "REV_943", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int casts = ConsumeRelicCasts(c); casts > 0; casts--) ResolveRelic(g, c, s, "REV_943");
            })));
            R(register, 83743, "REV_943t");

            // REV_942 / REV_942e Relic Vault (Location): The next Relic you play this turn casts twice.
            R(register, 77615, "REV_942", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new AddEnchantmentTask("REV_942e", EntityType.CONTROLLER)
                }
            });
            R(register, 79594, "REV_942e", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                RemoveEnchantmentTask.Task));

            // REV_937 / REV_937t Artificer Xy'mox: Battlecry: Discover and cast a Relic. Infuse (5): Cast all three instead.
            InfuseRules.Register("REV_937", "REV_937t", 5);
            R(register, 77482, "REV_937", card => SetPower(card, new DecisionBattlecryTask("client/REV_937/v1",
                new DiscoverThenContinueTask("REV_834", "REV_943", "REV_508"),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen != null) AutoCastRelic(c, s, chosen.Card.Id);
                }))));
            R(register, 84549, "REV_937t", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var id in new[] { "REV_834", "REV_943", "REV_508" }) AutoCastRelic(c, s, id);
            })));
        }

        private static void ApplyDruid(Action<int, string, Action<Card>> register)
        {
            // MAW_024 / MAW_024e3 Dew Process: For the rest of the game, players draw an extra card at start of their turn.
            R(register, 79748, "MAW_024", card => SetPower(card, ComplexTask.Create(
                new AddEnchantmentTask("MAW_024e3", EntityType.CONTROLLER),
                new AddEnchantmentTask("MAW_024e3", EntityType.OP_CONTROLLER))));
            R(register, 86194, "MAW_024e3", card => SetTrigger(card, TriggerType.TURN_START, TriggerSource.ALL,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Enchantment e && e.Target is Controller owner && g.CurrentPlayer == owner)
                        Generic.Draw(owner);
                }), eitherTurn: true));

            // MAW_025 Attorney-at-Maw: Choose One - Silence a minion; or Give a minion Immune this turn.
            ChooseOneOptions.Overrides["MAW_025"] = new[] { "MAW_025a", "MAW_025b" };
            R(register, 79757, "MAW_025", card => card.Power = new Power());
            R(register, 79758, "MAW_025a", card =>
            {
                Target(card, minion: true, optional: true);
                SetPower(card, new SilenceTask(EntityType.TARGET));
            });
            R(register, 79759, "MAW_025b", card =>
            {
                Target(card, minion: true, optional: true);
                SetPower(card, new AddEnchantmentTask("MAW_025e", EntityType.TARGET));
            });
            R(register, 79761, "MAW_025e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)) { IsOneTurnEffect = true }
            });

            // MAW_026 / MAW_026e Incarceration: Choose a minion. It goes Dormant for 3 turns.
            R(register, 77488, "MAW_026", card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && Alive(m)) DormantRules.Make(m, 3, "MAW_026e", s);
                }));
            });
            R(register, 77489, "MAW_026e", card => card.Power = new Power());

            // REV_310 / REV_310e Death Blossom Whomper: Battlecry: Draw a Deathrattle minion and gain its Deathrattle.
            R(register, 77525, "REV_310", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, e => e is Minion && e.Card[GameTag.DEATHRATTLE] != 0);
                if (drawn != null && s is Minion whomper && Alive(whomper))
                    PayloadRules.GainDeathrattles(whomper, drawn, "REV_310e");
            })));
            R(register, 79986, "REV_310e", card => card.Power = new Power());

            // REV_311 / REV_311t / REV_311t2 Nightshade Bud: Choose One - Discover a minion from deck to summon; or a spell to cast.
            ChooseOneOptions.Overrides["REV_311"] = new[] { "REV_311t2", "REV_311t" };
            R(register, 77562, "REV_311", card => card.Power = new Power());
            R(register, 84432, "REV_311t2", card => SetPower(card, new DecisionSpellTask("client/REV_311t2/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.Select, markDiscover: true),
                new CustomTask((g, c, s, t, k) =>
                {
                    var real = ResolveBoundEntity(g, k.Playables?.LastOrDefault()) as Minion;
                    if (real != null && real.Zone == c.DeckZone && !c.BoardZone.IsFull)
                        Generic.SummonBlock(g, (Minion)c.DeckZone.Remove(real), -1, s);
                }))));
            R(register, 84430, "REV_311t", card => SetPower(card, new DecisionSpellTask("client/REV_311t/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Select, markDiscover: true),
                new CustomTask((g, c, s, t, k) =>
                {
                    var real = ResolveBoundEntity(g, k.Playables?.LastOrDefault()) as Spell;
                    if (real != null && real.Zone == c.DeckZone)
                    {
                        c.DeckZone.Remove(real);
                        AutoPlayRules.Play(real, s);
                    }
                }))));

            // REV_313 / REV_313e Planted Evidence: Discover a spell. It costs (2) less this turn.
            R(register, 77654, "REV_313", card => SetPower(card, new DecisionSpellTask("client/REV_313/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                        .Where(x => x.Type == CardType.SPELL && (x.Class == c.HeroClass || x.Class == CardClass.NEUTRAL)).ToArray();
                    return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null || c.HandZone.IsFull) return;
                    Generic.RemoveFromZone(c, chosen);
                    if (Generic.AddHandPhase(c, chosen) && chosen is Playable playable)
                        CostRules.AddModifier(playable, EffectOperator.SUB, 2, expiryTurn: g.Turn);
                }))));
            R(register, 77655, "REV_313e", card => SetEnchant(card, Effects.ReduceCost(2)));

            // REV_314 / REV_314e / REV_314t Topior the Shrubbagazzor: After you cast a Nature spell, summon a 3/3 Whelp with Rush.
            R(register, 77679, "REV_314", card => SetPower(card, new AddEnchantmentTask("REV_314e", EntityType.CONTROLLER)));
            R(register, 77680, "REV_314e", card => SetTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    var cast = t as Spell ?? g.CurrentEventData?.EventSource as Spell;
                    if (cast != null && cast.Card[GameTag.SPELL_SCHOOL] == SchoolNature)
                        SummonId(g, c, s, "REV_314t");
                })));
            R(register, 77703, "REV_314t");

            // REV_318 Widowbloom Seedsman: Battlecry: Draw a Nature spell. Gain an empty Mana Crystal.
            R(register, 77761, "REV_318", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                DrawWhere(g, c, e => e is Spell && e.Card[GameTag.SPELL_SCHOOL] == SchoolNature);
                if (c.BaseMana < 10)
                {
                    c.BaseMana++;
                    c.UsedMana++;
                }
            })));

            // REV_319 / REV_319e Sesselie of the Fae Court: Taunt. Deathrattle: Draw a minion. Reduce its Cost by (8).
            R(register, 78383, "REV_319", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, e => e is Minion);
                if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "REV_319e");
            })));
            R(register, 88977, "REV_319e", card => SetEnchant(card, Effects.ReduceCost(8)));

            // REV_333 Hedge Maze (Location): Trigger a friendly minion's Deathrattle.
            R(register, 78202, "REV_333", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c && m.HasDeathrattle,
                    Task = new ActivateDeathrattleTask(EntityType.TARGET)
                }
            });

            // REV_336 / REV_336t3 / REV_336t4 Plot of Sin (REV_336t2 Treant already registered in CastleNathriaLowRiskCards)
            InfuseRules.Register("REV_336", "REV_336t4", 5);
            R(register, 78261, "REV_336", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new SummonTask("REV_336t2", 2, SummonSide.SPELL));
            });
            R(register, 86776, "REV_336t4", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new SummonTask("REV_336t3", 2, SummonSide.SPELL));
            });
            R(register, 86214, "REV_336t3");

            // REV_365 Convoke the Spirits: Cast 8 random Druid spells (targets chosen randomly).
            R(register, 78509, "REV_365", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var pool = Cards.RandomPool(g, PoolDestination.Other, s, c).All
                    .Where(x => x.Type == CardType.SPELL && x.Class == CardClass.DRUID && !x.IsQuest).ToArray();
                for (int i = 0; i < 8 && pool.Length > 0 && g.State == State.RUNNING; i++)
                {
                    var chosen = Pick(g, pool);
                    if (chosen == null) break;
                    var spell = Entity.FromCard(c, chosen, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    AutoPlayRules.Play(spell, s);
                }
            })));
        }
    }
}
