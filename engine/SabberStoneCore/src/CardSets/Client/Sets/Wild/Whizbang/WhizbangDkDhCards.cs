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
    internal static class WhizbangDkDhCards
    {
        private const int SilkStitchKey = 104632;
        private const int StitchensewKey = 104641;

        private static readonly string[] FirstEditionDhPool =
        {
            "TOY_913t1", "TOY_913t2", "TOY_913t3",
            "TOY_400t3", "TOY_400t4", "TOY_400t5", "TOY_400t6", "TOY_400t7", "TOY_400t8",
            "TOY_401t", "TOY_401t2"
        };

        private static void GiveStitch(Game g, IEntity source, Minion host, IEnumerable<Card> chain)
        {
            if (host == null || chain == null) return;
            var cards = chain.Where(x => x != null).ToArray();
            if (cards.Length == 0) return;
            var enchCard = Cards.FromId("TOY_830e");
            if (enchCard == null) return;
            var actor = Enchantment.GetInstance(host.Controller, source as IPlayable ?? host, host, enchCard);
            foreach (var card in cards)
                PayloadRules.StoreCard(actor, StitchensewKey, card, PayloadPolicy.Copy);
        }

        private static void HeadlessHorsemanBattlecry(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
            if (enemies.Length > 0)
            {
                int maxAtk = enemies.Max(m => m.AttackDamage);
                Pick(g, enemies.Where(m => m.AttackDamage == maxAtk))?.Destroy();
            }
            ShuffleNew(c, s, Cards.FromId("TOY_829t"));
        }

        private static bool HasFiveCorpses(IPlayable card) => CorpseRules.Available(card.Controller) >= 5;

        private static bool HasAnyDeckRune(IPlayable card) =>
            card.Controller.DeckCards.Any(x => x[GameTag.COST_BLOOD] > 0 || x[GameTag.COST_FROST] > 0 || x[GameTag.COST_UNHOLY] > 0);

        private static bool HeroAttackedThisTurn(IPlayable card) =>
            card.Controller.Hero.NumAttacksThisTurn > 0;

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // ========================== DEATH KNIGHT (13) ==========================

            // [MIS_006] Toysnatching Geist + Gigantic (MIS_006t)
            void ConfigToysnatchingGeist(Card card, string key) => Power(card, new DecisionBattlecryTask(key,
                new DiscoverThenContinueTask((g, c, s, k) =>
                    DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand,
                        x => x.Type == CardType.MINION && x.IsRace(Race.UNDEAD))), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var got = ClaimChosenToHand(c, k);
                    if (got != null && s is Minion me && me.AttackDamage > 0)
                        Buff(g, s, got, "MIS_006e1", me.AttackDamage);
                })));
            R(r, 106063, "MIS_006", card => ConfigToysnatchingGeist(card, "wild/MIS_006/v1"));
            R(r, 108614, "MIS_006t", card => ConfigToysnatchingGeist(card, "wild/MIS_006t/v1"));
            R(r, 108613, "MIS_006e1", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(0)) { UseScriptTag = true } });

            // [MIS_100] Helm of Humiliation
            R(r, 105511, "MIS_100", card =>
            {
                Target(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (t is Minion m) Buff(g, s, m, "MIS_100e");
                    var handMinion = Pick(g, c.HandZone.OfType<Minion>());
                    if (handMinion != null) Buff(g, s, handMinion, "MIS_100e1");
                });
            });
            R(r, 106659, "MIS_100e", card => Enchant(card, Effects.AttackHealth_N(-5)));
            R(r, 106660, "MIS_100e1", card => Enchant(card, Effects.AttackHealth_N(5)));

            // [MIS_101] Foamrender
            R(r, 105512, "MIS_101", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Weapon w && c.Hero.Weapon == w && CorpseRules.TrySpend(c, 3, w))
                            Buff(g, w, w, "MIS_101e");
                    })
                }
            });
            R(r, 105513, "MIS_101e", card => Enchant(card, new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // [TOY_821] Rambunctious Stuffy
            R(r, 104987, "TOY_821", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(IsFrostSpell),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me) && me[GameTag.REBORN] == 0)
                        {
                            me[GameTag.REBORN] = 1;
                            me[GameTag.HAS_BEEN_REBORN] = 0;
                        }
                    })
                }
            });

            // [TOY_822] Silk Stitching + Darkness Within (TOY_822e)
            R(r, 104632, "TOY_822", card =>
            {
                Target(card, friendly: true);
                Power(card, new DecisionSpellTask("wild/TOY_822/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Other,
                            x => x.Type == CardType.SPELL && x.Cost <= 4)), DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        var chosenCard = chosen.Card;
                        Generic.RemoveFromZone(c, chosen);
                        c.GraveyardZone.Add(chosen);
                        if (!(s is IPlayable silk) || !g.IdEntityDic.TryGetValue(silk.CardTarget, out var host)
                            || !(host is Minion minion) || !Alive(minion)) return;
                        var ench = Enchantment.GetInstance(c, silk, minion, Cards.FromId("TOY_822e"));
                        var stored = PayloadRules.StoreCard(ench, SilkStitchKey, chosenCard, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
                        ench[GameTag.TAG_SCRIPT_DATA_NUM_1] = stored.Id;
                    })));
            });
            R(r, 106495, "TOY_822e", card => Death(card, (g, c, s, t, k) =>
            {
                if (t == null) return;
                var stored = PayloadRules.Entries(t, SilkStitchKey).FirstOrDefault();
                if (stored == null) return;
                var cast = Entity.FromCard(c, stored.Card, new EntityData { [GameTag.CREATOR] = s.Id });
                AutoPlayRules.Play(cast, s);
            }));

            // [TOY_823] Rainbow Seamstress
            R(r, 104633, "TOY_823", card =>
            {
                card.PoweredUpWhen(HasAnyDeckRune);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(s is Minion me)) return;
                    if (c.DeckCards.Any(x => x[GameTag.COST_BLOOD] > 0)) me[GameTag.LIFESTEAL] = 1;
                    if (c.DeckCards.Any(x => x[GameTag.COST_FROST] > 0)) { me[GameTag.REBORN] = 1; me[GameTag.HAS_BEEN_REBORN] = 0; }
                    if (c.DeckCards.Any(x => x[GameTag.COST_UNHOLY] > 0)) me.IsRush = true;
                });
            });

            // [TOY_824] Darkthorn Quilter
            R(r, 104634, "TOY_824", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me) && me.AttackDamage > 0)
                            new EnqueueTask(me.AttackDamage, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1)).Process(g, c, s, null);
                    })
                }
            });

            // [TOY_825] Lesser Spinel Spellstone -> TOY_825t -> TOY_825t2
            void ConfigSpinel(Card card, string buffId, string nextId)
            {
                if (nextId != null)
                    card.HandProgress = new HandProgressDefinition(nextId, card[GameTag.TAG_SCRIPT_DATA_NUM_1], HandProgressMode.OwnerCorpsesGained);
                Power(card, (g, c, s, t, k) =>
                {
                    foreach (var undead in c.HandZone.Where(IsUndeadCard).ToArray())
                        Buff(g, s, undead, buffId);
                });
            }
            R(r, 105355, "TOY_825", card => ConfigSpinel(card, "TOY_825e", "TOY_825t"));
            R(r, 105356, "TOY_825t", card => ConfigSpinel(card, "TOY_825e2", "TOY_825t2"));
            R(r, 105357, "TOY_825t2", card => ConfigSpinel(card, "TOY_825e3", null));
            R(r, 104695, "TOY_825e", card => Enchant(card, Effects.AttackHealth_N(1)));
            R(r, 105358, "TOY_825e2", card => Enchant(card, Effects.AttackHealth_N(2)));
            R(r, 105359, "TOY_825e3", card => Enchant(card, Effects.AttackHealth_N(3)));

            // [TOY_826] Threads of Despair
            R(r, 104635, "TOY_826", card => Power(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(Alive).ToArray())
                    Buff(g, s, m, "TOY_826e");
            }));
            R(r, 104644, "TOY_826e", card => Death(card, new DamageTask(1, EntityType.ALLMINIONS)));

            // [TOY_827] Shambling Zombietank
            R(r, 104636, "TOY_827", card =>
            {
                card.PoweredUpWhen(HasFiveCorpses);
                Power(card, (g, c, s, t, k) =>
                {
                    if (s is Minion me && !c.BoardZone.IsFull && CorpseRules.TrySpend(c, 5, me))
                        Generic.Copy(c, s, me, Zone.PLAY);
                });
            });

            // [TOY_828] Amateur Puppeteer + Mini (TOY_828t)
            void ConfigAmateurPuppeteer(Card card) => Death(card, (g, c, s, t, k) =>
            {
                foreach (var undead in c.HandZone.Where(IsUndeadCard).ToArray())
                    Buff(g, s, undead, "TOY_828e4");
            });
            R(r, 104694, "TOY_828", ConfigAmateurPuppeteer);
            R(r, 105360, "TOY_828t", ConfigAmateurPuppeteer);
            R(r, 106221, "TOY_828e4", card => Enchant(card, Effects.AttackHealth_N(2)));

            // [TOY_829] The Headless Horseman + Head (TOY_829t) + Hero Powers (TOY_829hp3, TOY_829hp)
            R(r, 104637, "TOY_829", card => Power(card, HeadlessHorsemanBattlecry));
            R(r, 111901, "TOY_829t2", card => Power(card, HeadlessHorsemanBattlecry));
            R(r, 104638, "TOY_829t", card =>
            {
                var upgrade = new CustomTask((g, c, s, t, k) =>
                    new ReplaceHeroPower(Cards.FromId("TOY_829hp")).Process(g, c, s, null));
                card.Power = new Power { PowerTask = upgrade, TopdeckTask = ComplexTask.DrawAfter(upgrade) };
            });
            R(r, 109196, "TOY_829hp3", card =>
            {
                Target(card, minion: false);
                Power(card, new DamageTask(3, EntityType.TARGET));
            });
            R(r, 104639, "TOY_829hp", card =>
            {
                Target(card, minion: false);
                Power(card, (g, c, s, t, k) =>
                {
                    if (t is ICharacter ch) Generic.DamageCharFunc(s as IPlayable, ch, 3, false);
                    var offers = DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand,
                        x => x.Type == CardType.MINION && x.IsRace(Race.UNDEAD)));
                    if (offers.Length > 0 && c.Choice == null)
                    {
                        Generic.CreateChoiceCards(c, s, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
                        if (c.Choice != null)
                            foreach (int id in c.Choice.Choices)
                                DiscoverRealRules.PrepareDiscover(s, g.IdEntityDic[id]);
                    }
                });
            });

            // [TOY_830] Dr. Stitchensew + Stitched Toys (TOY_830e)
            R(r, 104641, "TOY_830", card => Power(card, new DecisionBattlecryTask("wild/TOY_830/v1",
                new DiscoverThenContinueTask((g, c, s, k) => DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 5)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var pick = k.Playables?.LastOrDefault();
                    if (pick != null)
                    {
                        PayloadRules.StoreCard(s, StitchensewKey, pick.Card, PayloadPolicy.Copy);
                        Generic.RemoveFromZone(c, pick);
                        c.GraveyardZone.Add(pick);
                    }
                }),
                new DiscoverThenContinueTask((g, c, s, k) => DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 3)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var pick = k.Playables?.LastOrDefault();
                    if (pick != null)
                    {
                        PayloadRules.StoreCard(s, StitchensewKey, pick.Card, PayloadPolicy.Copy);
                        Generic.RemoveFromZone(c, pick);
                        c.GraveyardZone.Add(pick);
                    }
                }),
                new DiscoverThenContinueTask((g, c, s, k) => DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 1)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var pick = k.Playables?.LastOrDefault();
                    if (pick != null)
                    {
                        PayloadRules.StoreCard(s, StitchensewKey, pick.Card, PayloadPolicy.Copy);
                        Generic.RemoveFromZone(c, pick);
                        c.GraveyardZone.Add(pick);
                    }
                    if (s is Minion doc)
                    {
                        var entries = PayloadRules.Entries(doc, StitchensewKey);
                        var chain = entries.Select(p => p.Card).ToArray();
                        foreach (var entry in entries) PayloadRules.Remove(entry);
                        GiveStitch(g, doc, doc, chain);
                    }
                }))));
            R(r, 106494, "TOY_830e", card => Death(card, (g, c, s, t, k) =>
            {
                if (!(t is Enchantment e)) return;
                var chain = PayloadRules.Entries(e, StitchensewKey).Select(entry => entry.Card).ToArray();
                if (chain.Length == 0) return;
                var summoned = SummonCard(g, c, chain[0], s);
                if (summoned != null && chain.Length > 1)
                    GiveStitch(g, s, summoned, chain.Skip(1));
            }));

            // ========================== DEMON HUNTER (13) ==========================

            // [MIS_102] Return Policy
            R(r, 105514, "MIS_102", card =>
            {
                card.ConsumesHistory = true;
                Power(card, new DecisionSpellTask("wild/MIS_102/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        var played = g.HistoryFacts.Query.Plays()
                            .Where(f => f.ControllerId == c.Id && f.DefinitionKnown)
                            .Select(f => f.Definition.ReadDefinition())
                            .Where(def => def[GameTag.DEATHRATTLE] > 0 && def.Power?.DeathrattleTask != null);
                        return DistinctOffers(g, played);
                    }, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var pick = k.Playables?.LastOrDefault();
                        if (pick == null) return;
                        var chosenCard = pick.Card;
                        ClaimChosenToHand(c, k);
                        TriggerCardDeathrattle(g, c, s, chosenCard);
                    })));
            });

            // [MIS_710] Sock Puppet Slitherspear
            R(r, 105559, "MIS_710", card => card.Power = new Power
            {
                Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => Math.Max(0, p.Controller.Hero.AttackDamage))
            });

            // [MIS_911] Gibbering Reject
            R(r, 105257, "MIS_911", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) => SummonCard(g, c, Cards.FromId("MIS_911"), s))
                }
            });

            // [TOY_028] Spirit of the Team
            R(r, 102381, "TOY_028", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && me.HasStealth) me.HasStealth = false;
                    })
                },
                Aura = new Aura(AuraType.HERO, "TOY_028e")
                {
                    Condition = SelfCondition.IsCurrentPlayer,
                    Restless = true
                }
            });
            R(r, 103183, "TOY_028e", card => Enchant(card, Effects.Attack_N(2)));

            // [TOY_640] Workshop Mishap
            R(r, 104507, "TOY_640", card =>
            {
                Target(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (!(t is Minion m) || !(s is Spell spell)) return;
                    if (OutcastRules.PlayedFromEdge(spell)) spell[GameTag.LIFESTEAL] = 1;
                    var neighbors = m.GetAdjacentMinions().Where(Alive).ToArray();
                    int total = SpellDamageRules.Amount(spell, 5);
                    int targetHp = m.Health;
                    int dealt = m.TakeDamage(spell, total);
                    int excess = Math.Max(0, dealt - targetHp);
                    if (excess > 0)
                        foreach (var n in neighbors)
                            if (Alive(n)) n.TakeDamage(spell, excess);
                });
            });

            // [TOY_641] Umpire's Grasp
            R(r, 104510, "TOY_641", card => Death(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, IsDemonCard);
                if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "TOY_641e");
            }));
            R(r, 104651, "TOY_641e", card => Enchant(card, Effects.ReduceCost(2)));

            // [TOY_642] Ball Hog
            var ballHog = new CustomTask((g, c, s, t, k) =>
            {
                var enemies = AttackableEnemies(c);
                if (enemies.Length == 0) return;
                int minHp = enemies.Min(ch => ch.Health);
                var target = Pick(g, enemies.Where(ch => ch.Health == minHp));
                target?.TakeDamage(s as IPlayable, 3);
            });
            R(r, 104511, "TOY_642", card => card.Power = new Power { PowerTask = ballHog, DeathrattleTask = ballHog });

            // [TOY_643] Blind Box
            R(r, 104514, "TOY_643", card => Power(card, new DecisionSpellTask("wild/TOY_643/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    if (!OutcastRules.PlayedFromEdge(s as IPlayable))
                    {
                        var pool = AnyClassPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x.IsRace(Race.DEMON)).ToArray();
                        for (int i = 0; i < 2; i++) GiveCard(c, s, Pick(g, pool));
                        return Array.Empty<Card>();
                    }
                    s[CombatRules.ScratchTag1] = 1;
                    return DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x.IsRace(Race.DEMON)));
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) => { if (s[CombatRules.ScratchTag1] > 0) ClaimChosenToHand(c, k); }),
                new DiscoverThenContinueTask((g, c, s, k) =>
                    s[CombatRules.ScratchTag1] > 0
                        ? DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.MINION && x.IsRace(Race.DEMON)))
                        : Array.Empty<Card>(), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) => { if (s[CombatRules.ScratchTag1] > 0) ClaimChosenToHand(c, k); }))));

            // [TOY_644] Red Card + Red Carded (Toy_644e1)
            R(r, 104515, "TOY_644", card =>
            {
                Target(card);
                Power(card, (g, c, s, t, k) =>
                {
                    if (t is Minion m && Alive(m)) DormantRules.Make(m, 2, "Toy_644e1", s);
                });
            });
            R(r, 112878, "Toy_644e1", card => card.Power = new Power());

            // [TOY_645] Lesser Opal Spellstone -> TOY_645t -> TOY_645t1
            void ConfigOpal(Card card, int draws, string nextId)
            {
                if (nextId != null)
                    card.HandProgress = new HandProgressDefinition(nextId, card[GameTag.TAG_SCRIPT_DATA_NUM_1], HandProgressMode.OwnerHeroAttacks);
                Power(card, new DrawTask(draws));
            }
            R(r, 104518, "TOY_645", card => ConfigOpal(card, 1, "TOY_645t"));
            R(r, 104966, "TOY_645t", card => ConfigOpal(card, 2, "TOY_645t1"));
            R(r, 104967, "TOY_645t1", card => ConfigOpal(card, 3, null));

            // [TOY_647] Magtheridon, Unreleased + Dormant tokens
            R(r, 104521, "TOY_647", card =>
            {
                card.Dormant = new DormantDefinition(2, "TOY_647e2", whileDormantId: "TOY_647e3");
            });
            R(r, 104968, "TOY_647e2", card => card.Power = new Power());
            R(r, 104969, "TOY_647e3", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        // untouchable-ok: Magtheridon's Dormant enchantment triggers only while its own host is Dormant
                        if (s is Enchantment e && e.Target is Minion mag && mag.IsDormant)
                            new DamageTask(3, EntityType.ENEMIES).Process(g, c, mag, null);
                    })
                }
            });

            // [TOY_652] Window Shopper + Mini (TOY_652t)
            void ConfigWindowShopper(Card card, string key)
            {
                card.ConsumesHistory = true;
                Power(card, new DecisionBattlecryTask(key,
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand,
                            x => x.Type == CardType.MINION && x.IsRace(Race.DEMON))), DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var got = ClaimChosenToHand(c, k);
                        if (got == null || !(s is Minion me)) return;
                        Buff(g, me, got, "TOY_652e", me.AttackDamage, me.Health);
                        Buff(g, me, got, "TOY_652e2", PlayedCardCost(me));
                    })));
            }
            R(r, 104652, "TOY_652", card => ConfigWindowShopper(card, "wild/TOY_652/v1"));
            R(r, 104654, "TOY_652t", card => ConfigWindowShopper(card, "wild/TOY_652t/v1"));
            R(r, 113316, "TOY_652e", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag });
            R(r, 113319, "TOY_652e2", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });

            // [TOY_913] Ci'Cigi + all 11 First-Edition DH tokens
            R(r, 103169, "TOY_913", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    GiveCard(c, s, Cards.FromId(Pick(g, FirstEditionDhPool)));
                    if (OutcastRules.PlayedFromEdge(s as IPlayable))
                    {
                        OutcastRules.Clear(s as IPlayable);
                        GiveCard(c, s, Cards.FromId(Pick(g, FirstEditionDhPool)));
                    }
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                    GiveCard(c, s, Cards.FromId(Pick(g, FirstEditionDhPool))))
            });
            R(r, 103174, "TOY_913t1"); // Aldrachi Warblades (Lifesteal)
            R(r, 103175, "TOY_913t2", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = new AddEnchantmentTask("BT_351e", EntityType.SOURCE) }
            });
            R(r, 103176, "TOY_913t3", card =>
            {
                Target(card, minion: false, optional: true);
                card.PoweredUpWhen(HeroAttackedThisTurn);
                PoweredAim.Register(card, whilePowered: true);
                Power(card, (g, c, s, t, k) =>
                {
                    if (c.Hero.NumAttacksThisTurn > 0 && t is ICharacter ch)
                        ch.TakeDamage(s as IPlayable, 4);
                });
            });
            R(r, 102323, "TOY_400t3", card => Power(card, ComplexTask.Create(new AddEnchantmentTask("TOY_400t3e", EntityType.HERO), new AddCardTo("TOY_400t3t", EntityType.HAND))));
            R(r, 102325, "TOY_400t3e", card => OneTurnEnchant(card, Effects.Attack_N(1)));
            R(r, 102326, "TOY_400t3t", card => Power(card, new AddEnchantmentTask("TOY_400t3e", EntityType.HERO)));
            R(r, 102327, "TOY_400t4", card =>
            {
                card.Dormant = new DormantDefinition(2, null, onAwaken: new EnqueueTask(10, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1)));
            });
            R(r, 102330, "TOY_400t5", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new EnqueueTask(6, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1)) }
            });
            R(r, 102331, "TOY_400t6", card => Power(card, (g, c, s, t, k) =>
            {
                int prevDbf = c.Hero.HeroPower?.Card.AssetId ?? 0;
                new ReplaceHeroPower(Cards.FromId("TOY_400t6p")).Process(g, c, s, null);
                if (c.Hero.HeroPower != null) c.Hero.HeroPower[CombatRules.ScratchTag1] = prevDbf;
            }));
            R(r, 102332, "TOY_400t6p", card =>
            {
                Target(card, minion: false);
                Power(card, (g, c, s, t, k) =>
                {
                    int prevDbf = s[CombatRules.ScratchTag1];
                    if (t is ICharacter ch) Generic.DamageCharFunc(s as IPlayable, ch, 5, false);
                    new ReplaceHeroPower(Cards.FromId("TOY_400t6p2")).Process(g, c, s, null);
                    if (c.Hero.HeroPower != null)
                    {
                        c.Hero.HeroPower[CombatRules.ScratchTag1] = prevDbf;
                        c.Hero.HeroPower.IsExhausted = true;
                    }
                });
            });
            R(r, 102333, "TOY_400t6p2", card =>
            {
                Target(card, minion: false);
                Power(card, (g, c, s, t, k) =>
                {
                    int prevDbf = s[CombatRules.ScratchTag1];
                    if (t is ICharacter ch) Generic.DamageCharFunc(s as IPlayable, ch, 5, false);
                    var restore = prevDbf > 0 ? Cards.FromAssetId(prevDbf) : Cards.FromId("HERO_10bp");
                    if (restore != null)
                    {
                        new ReplaceHeroPower(restore).Process(g, c, s, null);
                        if (c.Hero.HeroPower != null) c.Hero.HeroPower.IsExhausted = true;
                    }
                });
            });
            R(r, 102334, "TOY_400t7", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion && c.Hero.Weapon == s && c.Hero.Weapon.Durability > 0)
                            c.Hero.NumAttacksThisTurn = Math.Max(0, c.Hero.NumAttacksThisTurn - 1);
                    })
                }
            });
            R(r, 102335, "TOY_400t8", card =>
            {
                Target(card);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => OutcastRules.AtEdge(p) ? p.Card.Cost : 0),
                    PowerTask = new DamageTask(3, EntityType.TARGET, true)
                };
            });
            R(r, 102322, "TOY_401t", card => Power(card, (g, c, s, t, k) =>
            {
                bool outcast = OutcastRules.PlayedFromEdge(s as IPlayable);
                for (int i = 0; i < 3; i++)
                {
                    var drawn = Generic.Draw(c);
                    if (outcast && drawn != null && drawn.Zone == c.HandZone)
                        Buff(g, s, drawn, "BT_601e");
                }
            }));
            R(r, 102321, "TOY_401t2", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(WasPlayedFromHandEdge),
                        SingleTask = new DamageTask(1, EntityType.ENEMIES)
                    }
                };
            });
        }
    }
}
