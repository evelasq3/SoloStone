using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static Card[] BuildHolmesClue(Game g, Controller c, IEntity s, TaskStack k,
            int clueIndex, Card real, IEnumerable<Card> validAnswers)
        {
            if (real == null) return Array.Empty<Card>();
            var forbidden = new HashSet<Card>(CardIdentity.Comparer) { real };
            if (validAnswers != null)
                foreach (var answer in validAnswers)
                    if (answer != null) forbidden.Add(answer);
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                .Where(x => !forbidden.Contains(x) && x.Type == real.Type
                    && (x.Class == c.Opponent.HeroClass || x.Class == CardClass.NEUTRAL)).ToArray();
            if (pool.Length < 2)
                pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(x => !forbidden.Contains(x)).ToArray();
            var fakes = PickDistinct(g, pool, 2).ToList();
            g.OnRandomHappened(true);
            fakes.Insert(g.Random.Next(fakes.Count + 1), real);
            var entry = PayloadRules.StoreCard(c, MurlocClueKey, real, 0);
            entry[PayloadRules.Value] = clueIndex;
            return fakes.ToArray();
        }

        private static void PrepareHolmesClue(IEntity source, IPlayable offer)
        {
            DiscoverRealRules.PrepareDiscover(source, offer);
            var latest = PayloadRules.Entries(source.Controller, MurlocClueKey)
                .OrderBy(e => e[PayloadRules.Value]).LastOrDefault();
            if (latest != null && offer.Card.IsSameCardAs(latest.Card))
                offer[DiscoverRealRules.CorrectAnswer] = 1;
        }

        private static bool CheckHolmesAnswer(Controller c, TaskStack k)
        {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen == null || chosen[DiscoverRealRules.CorrectAnswer] != 1)
            {
                k.Flag = false;
                foreach (var e in PayloadRules.Entries(c, MurlocClueKey)) PayloadRules.Remove(e);
                return false;
            }
            return true;
        }

        private static void ApplyNeutral(Action<int, string, Action<Card>> register)
        {
            // MAW_004 Soul Seeker: Battlecry: Swap this with a random minion from your opponent's deck.
            R(register, 79546, "MAW_004", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion me) || !Alive(me)) return;
                var theirs = Pick(g, c.Opponent.DeckZone.OfType<Minion>());
                if (theirs == null) return;
                int pos = me.ZonePosition;
                c.Opponent.DeckZone.Remove(theirs);
                c.BoardZone.Remove(me);
                me.Reset();
                SwapRules.TransferController(me, c.Opponent);
                Generic.ShuffleIntoDeck(c.Opponent, s, me);
                SwapRules.TransferController(theirs, c);
                Generic.SummonBlock(g, theirs, pos, s);
            })));

            // MAW_031 Afterlife Attendant: Your Infuse cards also Infuse while in your deck. (Handled natively in InfuseRules.)
            R(register, 79778, "MAW_031", card =>
            {
                InfuseRules.DeclareDeckInfuseEnabler(card);
                card.Power = new Power();
            });

            // MAW_032 Tight-Lipped Witness: Secrets can't be revealed. (Handled natively in SecretRules.Suppressed.)
            R(register, 79779, "MAW_032", card =>
            {
                SecretRules.DeclareSecretSuppressor(card);
                card.Power = new Power();
            });

            // MAW_033 / MAW_033t Sylvanas, the Accused: Battlecry: Destroy an enemy minion. Infuse (7): Take control of it instead.
            InfuseRules.Register("MAW_033", "MAW_033t", 7);
            R(register, 79780, "MAW_033", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                SetPower(card, new DestroyTask(EntityType.TARGET));
            });
            R(register, 79781, "MAW_033t", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                SetPower(card, new ControlTask(EntityType.TARGET));
            });

            // MAW_034 The Jailer: Battlecry: Destroy your deck. This minion gains Immune.
            R(register, 79782, "MAW_034", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var entry in c.DeckZone.ToArray())
                    if (!DrawReplacementRules.DestroyOffboard(entry))
                        c.GraveyardZone.Add(c.DeckZone.Remove(entry));
                if (s is Minion jailer && Alive(jailer)) jailer.IsImmune = true;
            })));

            // REV_012 / REV_012t Bog Beast: Taunt. Deathrattle: Summon a 2/4 Muckmare with Taunt.
            R(register, 79557, "REV_012", card => SetDeath(card, new SummonTask("REV_012t", SummonSide.DEATHRATTLE)));
            R(register, 79558, "REV_012t");

            // REV_013 / REV_013t Stoneborn Accuser: Infuse (5): Gain "Battlecry: Deal 5 damage."
            InfuseRules.Register("REV_013", "REV_013t", 5);
            R(register, 79559, "REV_013", card => card.Power = new Power());
            R(register, 79561, "REV_013t", card =>
            {
                Target(card, optional: true, nonSelf: true);
                SetPower(card, new DamageTask(5, EntityType.TARGET, false));
            });

            // REV_014 Red Herring: Taunt. Your non-Red Herring minions have Stealth.
            R(register, 79562, "REV_014", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, Effects.StealthAuraEff)
                {
                    Condition = new SelfCondition(p => p.Card.Name != "Red Herring")
                }
            });

            // REV_015 / REV_015t Masked Reveler: Rush. Deathrattle: Summon a 2/2 copy of another minion in your deck.
            R(register, 79563, "REV_015", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                if (c.BoardZone.IsFull) return;
                var donor = Pick(g, c.DeckZone.OfType<Minion>().Where(m => !m.Card.IsSameCardAs(s.Card)));
                if (donor == null) return;
                var copy = SummonCard(g, c, s, donor.Card);
                if (copy != null) Buff(g, s, copy, "REV_015t");
            })));
            R(register, 79564, "REV_015t", card => SetEnchant(card, Effects.SetAttack(2), Effects.SetMaxHealth(2)));

            // REV_016 Crooked Cook: At end of turn, if you dealt 3 or more damage to the enemy hero, draw a card.
            R(register, 79581, "REV_016", card =>
            {
                card.ConsumesHistory = true;
                SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY, new CustomTask((g, c, s, t, k) =>
                {
                    int dealt = g.HistoryFacts.Query.Damage(g.HistoryFacts.Query.ThisTurn)
                        .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Opponent.Id)
                        .Sum(f => f.Amount);
                    if (dealt >= 3) Generic.Draw(c);
                }));
            });

            // REV_017 / REV_017t / REV_017e Insatiable Devourer: Battlecry: Devour an enemy minion and gain its stats. Infuse (5): And its neighbors.
            ISimpleTask Devour(bool neighbors) => new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion me) || !(t is Minion victim) || !Alive(me) || !Alive(victim)) return;
                var eaten = new List<Minion> { victim };
                if (neighbors) eaten.AddRange(victim.GetAdjacentMinions().Where(Alive));
                int atk = eaten.Sum(m => Math.Max(0, m.AttackDamage));
                int hp = eaten.Sum(m => Math.Max(0, m.Health));
                foreach (var m in eaten) m.Destroy();
                if (atk > 0 || hp > 0) Buff(g, s, me, "REV_017e", num1: atk, num2: hp);
            });
            InfuseRules.Register("REV_017", "REV_017t", 5);
            R(register, 79584, "REV_017", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                SetPower(card, Devour(false));
            });
            R(register, 79585, "REV_017t", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                SetPower(card, Devour(true));
            });
            R(register, 93489, "REV_017e", card => card.Power = new Power
            {
                Enchant = Enchants.Enchants.AddAttackHealthScriptTag
            });

            // REV_019 / REV_019t Famished Fool: Battlecry: Draw a card. Infuse (4): Draw 3 instead.
            InfuseRules.Register("REV_019", "REV_019t", 4);
            R(register, 79932, "REV_019", card => SetPower(card, new DrawTask(1)));
            R(register, 79933, "REV_019t", card => SetPower(card, new DrawTask(3)));

            // REV_020 Dinner Performer: Battlecry: Summon a random minion from your deck that you can afford to play.
            R(register, 79992, "REV_020", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (c.BoardZone.IsFull) return;
                var picked = Pick(g, c.DeckZone.OfType<Minion>().Where(m => m.Cost <= c.RemainingMana));
                if (picked == null) return;
                c.DeckZone.Remove(picked);
                Generic.SummonBlock(g, picked, -1, s);
            })));

            // REV_021 Kael'thas Sinstrider: Every third minion you play each turn costs (0).
            R(register, 79934, "REV_021", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Game.CurrentPlayer == p.Controller && p.Controller.NumMinionsPlayedThisTurn % 3 == 2)
                }
            });

            // REV_022 Murloc Holmes: Battlecry: Solve 3 Clues about your opponent's cards to get copies of them.
            R(register, 79935, "REV_022", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, new DecisionBattlecryTask("client/REV_022/v1",
                    new CustomTask((g, c, s, t, k) =>
                    {
                        k.Flag = true;
                        foreach (var e in PayloadRules.Entries(c, MurlocClueKey)) PayloadRules.Remove(e);
                    }),
                    // Clue 1: Card from opponent's frozen opening hand (via TurnQueueRules.CaptureMulliganHand)
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        var opening = TurnQueueRules.MulliganHand(c.Opponent).Where(card => card != null).ToArray();
                        var valid = opening.Length > 0 ? opening
                            : c.Opponent.HandZone.Where(e => !(e is Unknown)).Select(e => e.Card).ToArray();
                        if (valid.Length == 0)
                            valid = c.Opponent.DeckZone.Where(e => !(e is Unknown)).Select(e => e.Card).ToArray();
                        var real = Pick(g, valid);
                        if (real == null) { k.Flag = false; return Array.Empty<Card>(); }
                        return BuildHolmesClue(g, c, s, k, 1, real, valid);
                    }, PrepareHolmesClue),
                    new CustomTask((g, c, s, t, k) => { if (k.Flag) CheckHolmesAnswer(c, k); }),
                    // Clue 2: Card in opponent's current hand
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        if (!k.Flag) return Array.Empty<Card>();
                        var handCards = c.Opponent.HandZone.Where(e => !(e is Unknown)).Select(e => e.Card).ToArray();
                        var real = Pick(g, handCards);
                        if (real == null) { k.Flag = false; foreach (var e in PayloadRules.Entries(c, MurlocClueKey)) PayloadRules.Remove(e); return Array.Empty<Card>(); }
                        return BuildHolmesClue(g, c, s, k, 2, real, handCards);
                    }, PrepareHolmesClue),
                    new CustomTask((g, c, s, t, k) => { if (k.Flag) CheckHolmesAnswer(c, k); }),
                    // Clue 3: Card in opponent's deck
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        if (!k.Flag) return Array.Empty<Card>();
                        var deckCards = c.Opponent.DeckZone.Where(e => !(e is Unknown)).Select(e => e.Card).ToArray();
                        var real = Pick(g, deckCards);
                        if (real == null) { k.Flag = false; foreach (var e in PayloadRules.Entries(c, MurlocClueKey)) PayloadRules.Remove(e); return Array.Empty<Card>(); }
                        return BuildHolmesClue(g, c, s, k, 3, real, deckCards);
                    }, PrepareHolmesClue),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (!k.Flag || !CheckHolmesAnswer(c, k)) return;
                        var solved = PayloadRules.Entries(c, MurlocClueKey).ToArray();
                        foreach (var entry in solved)
                        {
                            AddHandCard(c, s, entry.Card, fromOpponent: true);
                            PayloadRules.Remove(entry);
                        }
                    })));
            });

            // REV_023 Demolition Renovator: reuse native DemolitionRenovator.Configure.
            register(79990, "REV_023", DemolitionRenovator.Configure);

            // REV_238 Theotar, the Mad Duke: Battlecry: Discover a card in each player's hand and swap them.
            R(register, 76984, "REV_238", card => SetPower(card, new DecisionBattlecryTask("client/REV_238/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    if (c.HandZone.Count == 0 || c.Opponent.HandZone.Count == 0) return Array.Empty<Card>();
                    return SampleOwnHand(g, c, s, 3);
                }, BindOwnHandOffer),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    k.Number = chosen != null ? chosen[DiscoverRealRules.BoundEntity] : 0;
                }),
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    if (k.Number <= 0 || c.Opponent.HandZone.Count == 0) return Array.Empty<Card>();
                    foreach (var old in PayloadRules.Entries(c, OwnHandSampleKey)) PayloadRules.Remove(old);
                    var picked = PickDistinct(g, c.Opponent.HandZone.ToArray(), 3);
                    foreach (var e in picked)
                    {
                        var entry = PayloadRules.StoreCard(c, OwnHandSampleKey, e.Card, 0);
                        entry[PayloadRules.Link] = e.Id;
                    }
                    return picked.Select(e => e.Card).ToArray();
                }, BindOwnHandOffer),
                new CustomTask((g, c, s, t, k) =>
                {
                    if (k.Number <= 0) return;
                    var theirs = ResolveBoundEntity(g, k.Playables?.LastOrDefault());
                    if (theirs == null || theirs.Zone != c.Opponent.HandZone) return;
                    if (!g.IdEntityDic.TryGetValue(k.Number, out var mine) || mine.Zone != c.HandZone) return;
                    SwapRules.TransferHandCard(mine, c.Opponent, s, exchange: theirs);
                }))));

            // REV_251 Sinrunner: Deathrattle: Destroy a random enemy minion.
            R(register, 77308, "REV_251", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var victim = Pick(g, EnemyBoard(c));
                if (victim != null) victim.Destroy();
            })));

            // REV_338 / REV_338e Dredger Staff: Battlecry: Give minions in your hand +1 Health.
            R(register, 78373, "REV_338", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in c.HandZone.OfType<Minion>().Where(x => x.Id != s.Id).ToArray())
                    Buff(g, s, m, "REV_338e");
            })));
            R(register, 87071, "REV_338e", card => SetEnchant(card, Effects.Health_N(1)));

            // REV_370 Party Crasher: Battlecry: Choose an enemy minion. Throw a random minion from your hand at it.
            R(register, 78547, "REV_370", card =>
            {
                Target(card, minion: true, optional: true, enemy: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion prey) || !Alive(prey) || c.BoardZone.IsFull) return;
                    var thrown = Pick(g, c.HandZone.OfType<Minion>().Where(m => m.Id != s.Id));
                    if (thrown == null) return;
                    c.HandZone.Remove(thrown);
                    Generic.SummonBlock(g, thrown, -1, s);
                    if (Alive(thrown) && Alive(prey)) ForcedAttack(thrown, prey);
                }));
            });

            // REV_375 / REV_375t Stoneborn General: Rush. Deathrattle: Summon an 8/8 Gravewing with Rush.
            R(register, 79532, "REV_375", card => SetDeath(card, new SummonTask("REV_375t", SummonSide.DEATHRATTLE)));
            R(register, 79533, "REV_375t");

            // REV_377 Invitation Courier: After a card is added to your hand from another class, copy it.
            R(register, 79535, "REV_377", card => SetTrigger(card, TriggerType.ZONE, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion courier) || !Alive(courier) || t == null || t.Zone != c.HandZone) return;
                    if (t[GameTag.CREATOR] == s.Id) return; // never copy our own copy
                    var cls = t.Card.Class;
                    if (cls == c.HeroClass || cls == CardClass.NEUTRAL || cls == CardClass.INVALID) return;
                    AddHandCard(c, s, t.Card);
                })));

            // REV_378 / REV_378e Forensic Duster: Battlecry: Your opponent's minions cost (1) more next turn.
            R(register, 79784, "REV_378", card => SetPower(card, new AddEnchantmentTask("REV_378e", EntityType.OP_CONTROLLER)));
            R(register, 85056, "REV_378e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1))
                {
                    Condition = SelfCondition.IsMinion
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Controller victim && g.CurrentPlayer == victim)
                            e.Remove();
                    })
                }
            });

            // REV_837 Muck Plumber: ALL minions cost (2) more.
            R(register, 78133, "REV_837", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HANDS, Effects.AddCost(2))
                {
                    Condition = SelfCondition.IsMinion
                }
            });

            // REV_839 / REV_839e Sinstone Totem: At end of your turn, gain +1 Health.
            R(register, 78532, "REV_839", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                new AddEnchantmentTask("REV_839e", EntityType.SOURCE)));
            R(register, 79580, "REV_839e", card => SetEnchant(card, Effects.Health_N(1)));

            // REV_841 / REV_841e Anonymous Informant: Battlecry: The next Secret you play costs (0).
            R(register, 79486, "REV_841", card => SetPower(card, new AddEnchantmentTask("REV_841e", EntityType.CONTROLLER)));
            R(register, 86904, "REV_841e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = SelfCondition.IsSecret,
                    RemoveTrigger = (TriggerType.PLAY_CARD, SelfCondition.IsSecret)
                }
            });

            // REV_843 / REV_843t / REV_843e Sinfueled Golem: Infuse (3): Gain stats equal to the Attack of the minions that Infused this.
            InfuseRules.Register("REV_843", "REV_843t", 3, attackSumEnchantId: "REV_843e");
            R(register, 79928, "REV_843", card => card.Power = new Power());
            R(register, 79929, "REV_843t", card => card.Power = new Power());
            R(register, 79982, "REV_843e", card => card.Power = new Power
            {
                Enchant = Enchants.Enchants.AddAttackHealthScriptTag
            });

            // REV_900 Scuttlebutt Ghoul: Taunt. Battlecry: If you control a Secret, summon a copy of this.
            R(register, 75868, "REV_900", card =>
            {
                SecretRules.GlowsWithSecret(card);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (SecretRules.Controls(c) && s is Minion ghoul && Alive(ghoul) && !c.BoardZone.IsFull)
                        Generic.Copy(c, s, ghoul, Zone.PLAY, preserveBoardMinionState: true);
                }));
            });

            // REV_901 Dispossessed Soul: Battlecry: If you control a location, Discover a copy of a card in your deck.
            static bool ControlsLocation(IPlayable card) => card.Controller.BoardZone.HasLocations;
            R(register, 75876, "REV_901", card =>
            {
                card.PoweredUpWhen(ControlsLocation);
                SetPower(card, new DecisionBattlecryTask("client/REV_901/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        if (!c.BoardZone.HasLocations) return Array.Empty<Card>();
                        return PickDistinct(g, DistinctCards(c.DeckZone.Where(e => !(e is Unknown)).Select(e => e.Card)), 3);
                    }, DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen != null) AddHandCard(c, s, chosen.Card);
                    })));
            });

            // REV_906 / REV_906t Sire Denathrius: Lifesteal. Battlecry: Deal 5 damage amongst enemies. Endlessly Infuse (2): Deal 1 more.
            ISimpleTask DenathriusDamage(bool infused) => new CustomTask((g, c, s, t, k) =>
            {
                int total = infused ? Math.Max(6, s[GameTag.TAG_SCRIPT_DATA_NUM_2]) : 5;
                for (int i = 0; i < total; i++)
                {
                    var victim = Pick(g, EnemyChars(c).Where(ch => ch.Health > 0));
                    if (victim == null) break;
                    new DamageTask(1, EntityType.TARGET, false).Process(g, c, s, victim, k);
                }
            });
            InfuseRules.Register("REV_906", "REV_906t", 2);
            InfuseRules.Register("REV_906t", "REV_906t", 2, endless: true);
            R(register, 75881, "REV_906", card => SetPower(card, DenathriusDamage(false)));
            R(register, 77222, "REV_906t", card => SetPower(card, DenathriusDamage(true)));

            // REV_916 Creepy Painting: After another minion dies, become a copy of it.
            R(register, 76968, "REV_916", card => SetTrigger(card, TriggerType.DEATH, TriggerSource.ALL_MINIONS_EXCEPT_SELF,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Minion painting && Alive(painting) && t is Minion dead && dead.Id != painting.Id)
                        Generic.TransformBlock(c, dead.Card, painting);
                })));

            // REV_945 Sketchy Stranger: Battlecry: Discover a Secret from another class.
            R(register, 77714, "REV_945", card => SetPower(card, new DecisionBattlecryTask("client/REV_945/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                        .Where(x => x.IsSecret && x.Class != c.HeroClass && x.Class != CardClass.NEUTRAL).ToArray();
                    return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen != null && !c.HandZone.IsFull)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                    }
                }))));

            // REV_946 Steamcleaner: reuse native Steamcleaner.Configure.
            register(78079, "REV_946", Steamcleaner.Configure);

            // REV_956 / REV_956t Priest of the Deceased: Taunt. Infuse (3): Gain +2/+2 (REV_956t is 4/5 Taunt).
            InfuseRules.Register("REV_956", "REV_956t", 3);
            R(register, 78153, "REV_956", card => card.Power = new Power());
            R(register, 78436, "REV_956t", card => card.Power = new Power());

            // REV_957 / REV_957t Murlocula: Lifesteal. Infuse (4): This costs (0) (REV_957t is 0-cost 3/4 Lifesteal).
            InfuseRules.Register("REV_957", "REV_957t", 4);
            R(register, 78155, "REV_957", card => card.Power = new Power());
            R(register, 79536, "REV_957t", card => card.Power = new Power());

            // REV_960 / REV_960e Ashen Elemental: Battlecry: Whenever your opponent draws a card next turn, they take 2 damage.
            R(register, 78375, "REV_960", card => SetPower(card, new AddEnchantmentTask("REV_960e", EntityType.OP_CONTROLLER)));
            R(register, 78385, "REV_960e", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Enchantment e && e.Target is Controller victim && t?.Controller == victim && g.CurrentPlayer == victim)
                                new DamageTask(2, EntityType.TARGET, false).Process(g, e.Controller, e, victim.Hero, k);
                        })
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Enchantment e && e.Target is Controller victim && g.CurrentPlayer == victim)
                                e.Remove();
                        })
                    })
            });
        }
    }
}
