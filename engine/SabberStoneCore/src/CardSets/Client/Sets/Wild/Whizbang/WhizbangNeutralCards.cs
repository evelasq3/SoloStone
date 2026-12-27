using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    internal static class WhizbangNeutralCards
    {
        private static readonly string[] ToySoldierTokens =
        {
            "TOY_814t", "TOY_814t2", "TOY_814t3", "TOY_814t4",
            "TOY_814t5", "TOY_814t6", "TOY_814t7", "TOY_814t8"
        };

        private static readonly string[] RpsOptions = { "MIS_916a", "MIS_916b", "MIS_916c" };
        private const int NestingGolemKey = 105490;
        private const int FloppyHydraAtkKey = 105495;
        private const int FloppyHydraHpKey = 105496;

        private static readonly CustomTask ProGamerResolveTask = new CustomTask(ResolveProGamerOpponentPick);

        private static void ResolveProGamerOpponentPick(Game g, Controller opp, IEntity s, IPlayable pick, TaskStack st)
        {
            int mine = s != null ? s[GameTag.TAG_SCRIPT_DATA_NUM_1] : 0;
            if (s is Enchantment challenge) challenge.Remove();
            int theirs = pick == null ? 1 + g.Random.Next(3) : Array.IndexOf(RpsOptions, pick.Card.Id) + 1;
            if (theirs <= 0) theirs = 1;
            if (pick != null) { Generic.RemoveFromZone(opp, pick); opp.GraveyardZone.Add(pick); }
            if (mine <= 0 || theirs == mine) return;
            // Rock(1) < Paper(2) < Scissors(3) < Rock(1)
            var winner = (mine % 3) + 1 == theirs ? opp : opp.Opponent;
            Generic.Draw(winner);
            Generic.Draw(winner);
        }

        private static int CountGameplayDraws(Game g, int controllerId)
        {
            var firstTurn = g.HistoryFacts.Query.Events<TurnStartedFact>().FirstOrDefault();
            if (firstTurn == null) return 0;
            long startSeq = firstTurn.Sequence;
            return g.HistoryFacts.Query.HandEntries().Count(f =>
                f.Sequence >= startSeq && f.ControllerId == controllerId
                && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw));
        }

        private static void OnNostalgicGnomeExactLethal(Game g, Controller c, IPlayable source, ICharacter target) =>
            Generic.Draw(c);

        private static bool HoldingLocation(IPlayable card) =>
            card.Controller.BoardZone.HasLocations;

        private static bool NostalgicClownPowered(IPlayable card) =>
            card[CombatRules.ScratchTag1] > 0;

        private static bool CardGraderPowered(IPlayable card) =>
            card[CombatRules.ScratchTag1] > 0;

        internal static void Apply(Action<int, string, Action<Card>> r)
        {
            // [MIS_025] The Replicator-inator + Mini (MIS_025t) + Giant (MIS_025t1)
            void ConfigReplicator(Card card) => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me) && t is Minion played && played.Id != me.Id
                            && Alive(played) && played.AttackDamage == me.AttackDamage && !c.BoardZone.IsFull)
                            Generic.Copy(c, s, played, Zone.PLAY);
                    })
                }
            };
            R(r, 106232, "MIS_025", ConfigReplicator);
            R(r, 108628, "MIS_025t", ConfigReplicator);
            R(r, 108629, "MIS_025t1", ConfigReplicator);

            // [MIS_026] Puppetmaster Dorian
            R(r, 106673, "MIS_026", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Minion me) || !Alive(me)) return;
                        var drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (!(drawn is Minion) || drawn.Zone != c.HandZone || c.HandZone.IsFull) return;
                        var copy = Generic.Copy(c, s, drawn, Zone.HAND);
                        if (copy != null && copy.Zone == c.HandZone) Buff(g, s, copy, "MIS_026e");
                    })
                }
            });
            R(r, 106674, "MIS_026e", card => Enchant(card, Effects.SetAttack(1), Effects.SetMaxHealth(1), Effects.SetCost(1)));

            // [MIS_308] Explodineer
            R(r, 108980, "MIS_308", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) => ShuffleNew(c.Opponent, s, Cards.FromId("BOT_511t")))
                }
            });

            // [MIS_314] Building-Block Golem
            R(r, 109150, "MIS_314", card => Death(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == 1).ToArray();
                for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                    SummonCard(g, c, Pick(g, pool), s);
            }));

            // [MIS_916] Pro Gamer — Battlecry: Challenge your opponent to Rock-Paper-Scissors! Winner draws 2 cards.
            R(r, 105262, "MIS_916", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/MIS_916/v1",
                    new DiscoverThenContinueTask("MIS_916a", "MIS_916b", "MIS_916c"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var pick = k.Playables?.LastOrDefault();
                        int choice = pick == null ? 1 : Array.IndexOf(RpsOptions, pick.Card.Id) + 1;
                        if (choice <= 0) choice = 1;
                        if (pick != null) { Generic.RemoveFromZone(c, pick); c.GraveyardZone.Add(pick); }
                        Buff(g, s, c, "MIS_916e", choice, 0);
                    }))
            });
            R(r, 106676, "MIS_916a", card => Power(card, (g, c, s, t, k) => { }));
            R(r, 106677, "MIS_916b", card => Power(card, (g, c, s, t, k) => { }));
            R(r, 106678, "MIS_916c", card => Power(card, (g, c, s, t, k) => { }));
            R(r, 106680, "MIS_916e", card => card.Power = new Power
            {
                Enchant = new Enchant(),
                RetainEnchantmentActor = true,
                // Register the static continuation delegate in ContinuationRegistry for snapshot round-trips.
                PowerTask = ProGamerResolveTask,
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Enchantment challenge) || g.CurrentPlayer != c.Opponent
                            || challenge[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0
                            || challenge[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0)
                            return;
                        challenge[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                        var options = RpsOptions.Select(Cards.FromId).ToArray();
                        Generic.CreateChoiceCards(c.Opponent, challenge, null, ChoiceType.GENERAL, ChoiceAction.STACK, options, ProGamerResolveTask);
                    })
                }
            });

            // [TOY_000] Tar Slime
            R(r, 102337, "TOY_000", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, Effects.Attack_N(2))
                {
                    Condition = new SelfCondition(p => p.Game.CurrentPlayer != p.Controller),
                    Restless = true
                }
            });

            // [TOY_006] Scarab Keychain
            R(r, 102347, "TOY_006", card => Power(card, new DecisionBattlecryTask("wild/TOY_006/v1",
                new DiscoverThenContinueTask((g, c, s, k) => DistinctOffers(g, ClassOrNeutralPool(g, c, s, PoolDestination.Hand, x => x.Cost == 2)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) => ClaimChosenToHand(c, k)))));

            // [TOY_054] Card Grader
            R(r, 102472, "TOY_054", card =>
            {
                card.PoweredUpWhen(CardGraderPowered);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s.Zone == c.HandZone) s[CombatRules.ScratchTag1] = 1;
                        })
                    },
                    PowerTask = new DecisionBattlecryTask("wild/TOY_054/v1",
                        new ConditionTask(EntityType.SOURCE, new SelfCondition(CardGraderPowered)),
                        new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw, markDiscover: true))
                };
            });

            // [TOY_307] Sweetened Snowflurry + Mini (TOY_307t)
            void ConfigSnowflurry(Card card) => Power(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Hand, x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == FrostSchool).ToArray();
                for (int i = 0; i < 2; i++) GiveTempCard(c, s, Pick(g, pool));
            });
            R(r, 102784, "TOY_307", ConfigSnowflurry);
            R(r, 102785, "TOY_307t", ConfigSnowflurry);

            // [TOY_312] Nostalgic Gnome + Mini (TOY_312t)
            void ConfigNostalgicGnome(Card card) => HonorableKillRules.RegisterExactLethal(card, OnNostalgicGnomeExactLethal);
            R(r, 102799, "TOY_312", ConfigNostalgicGnome);
            R(r, 102800, "TOY_312t", ConfigNostalgicGnome);

            // [TOY_340] Nostalgic Initiate + Mini (TOY_340t1)
            void ConfigNostalgicInitiate(Card card) => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && Alive(me) && !me.IsSilenced && me[CombatRules.ScratchTag1] == 0)
                        {
                            me[CombatRules.ScratchTag1] = 1;
                            Buff(g, s, me, "TOY_340t");
                        }
                    })
                }
            };
            R(r, 103327, "TOY_340", ConfigNostalgicInitiate);
            R(r, 103329, "TOY_340t1", ConfigNostalgicInitiate);
            R(r, 103328, "TOY_340t", card => Enchant(card, Effects.AttackHealth_N(2)));

            // [TOY_341] Nostalgic Clown + Mini (TOY_341t)
            void ConfigNostalgicClown(Card card)
            {
                Target(card, minion: false, optional: true);
                card.ConsumesHistory = true;
                card.PoweredUpWhen(NostalgicClownPowered);
                PoweredAim.Register(card, whilePowered: true);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is IPlayable me && me.Zone == c.HandZone && t != null && t.Id != me.Id
                                && PlayedCardCost(t) > me.Cost)
                                me[CombatRules.ScratchTag1] = 1;
                        })
                    },
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s[CombatRules.ScratchTag1] > 0 && t is ICharacter ch)
                            ch.TakeDamage(s as IPlayable, 4);
                    })
                };
            }
            R(r, 103333, "TOY_341", ConfigNostalgicClown);
            R(r, 103334, "TOY_341t", ConfigNostalgicClown);

            // [TOY_386] Giftwrapped Whelp
            R(r, 103530, "TOY_386", card =>
            {
                card.PoweredUpWhen(LegacyPoweredUpRules.HoldingDragon);
                Power(card, (g, c, s, t, k) =>
                {
                    var dragon = Pick(g, c.HandZone.Where(p => p.Id != s.Id && p.Card.IsRace(Race.DRAGON)));
                    if (dragon == null) return;
                    Buff(g, s, dragon, "TOY_386e");
                    Buff(g, s, s, "TOY_386e");
                });
            });
            R(r, 107717, "TOY_386e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // [TOY_390] Clearance Promoter
            R(r, 103509, "TOY_390", card => Death(card, (g, c, s, t, k) =>
            {
                foreach (var sp in Sample(g, c.HandZone.Where(p => p is Spell), 2))
                    Buff(g, s, sp, "TOY_390e");
            }));
            R(r, 103510, "TOY_390e", card => Enchant(card, Effects.ReduceCost(1)));

            // [TOY_391] Caricature Artist
            R(r, 103520, "TOY_391", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, p => p is Minion && p.Cost >= 5);
                if (drawn != null && drawn.Zone == c.HandZone) Buff(g, s, drawn, "TOY_391e");
            }));
            R(r, 108379, "TOY_391e", card => card.Power = new Power { Enchant = new Enchant(), RetainEnchantmentActor = true });

            // [TOY_509] Wind-Up Musician
            R(r, 103340, "TOY_509", card =>
            {
                CombatRules.RegisterTradeUpgrade(card);
                Power(card, (g, c, s, t, k) =>
                {
                    int dmg = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    new DamageTask(dmg, EntityType.OP_MINIONS).Process(g, c, s, t, k);
                });
            });

            // [TOY_517] Plucky Paintfin
            R(r, 103547, "TOY_517", card => Power(card, (g, c, s, t, k) =>
                DrawWhere(g, c, p => p is Minion && p.Card[GameTag.RUSH] > 0)));

            // [TOY_518] Treasure Distributor
            R(r, 103548, "TOY_518", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                    Condition = SelfCondition.IsRace(Race.PIRATE),
                    SingleTask = new AddEnchantmentTask("TOY_518e", EntityType.TARGET)
                }
            });
            R(r, 107190, "TOY_518e", card => Enchant(card, Effects.Attack_N(1)));

            // [TOY_520] Observer of Mysteries
            R(r, 103549, "TOY_520", card => Power(card, (g, c, s, t, k) =>
            {
                var pool = AnyClassPool(g, c, s, PoolDestination.Other, x => x.IsSecret).ToArray();
                int placedCount = 0;
                for (int i = 0; i < 2 && !c.SecretZone.IsFull; i++)
                {
                    var valid = pool.Where(sec => !c.SecretZone.Any(up => up.Card.IsSameCardAs(sec))).ToArray();
                    var pick = Pick(g, valid);
                    if (pick == null) break;
                    var secret = (Spell)Entity.FromCard(c, pick, new EntityData { [GameTag.CREATOR] = s.Id }, c.SetasideZone);
                    secret[CombatRules.ScratchTag1] = s.Id;
                    Generic.CastSpell(c, g, secret, null, 0);
                    if (secret.Zone == c.SecretZone) placedCount++;
                }
                if (placedCount > 0)
                    Buff(g, s, c, "TOY_520e", s.Id);
            }));
            R(r, 108790, "TOY_520e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Enchantment e)) return;
                        int marker = e.ScriptTag1;
                        foreach (var sec in c.SecretZone.ToArray())
                        {
                            if (sec.Card.IsSecret && sec[CombatRules.ScratchTag1] == marker)
                            {
                                c.SecretZone.Remove(sec);
                                c.GraveyardZone.Add(sec);
                            }
                        }
                        e.Remove();
                    })
                }
            });

            // [TOY_528] Sing-Along Buddy (wired in RepeatRules.DoublesHeroPower)
            R(r, 104866, "TOY_528", card => card.Tags[RepeatRules.DoublesHeroPowerTag] = 1);

            // [TOY_530] Playhouse Giant
            R(r, 104976, "TOY_530", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => CountGameplayDraws(p.Game, p.Controller.Id))
                };
            });

            // [TOY_531] Li'Na, Shop Manager
            R(r, 104977, "TOY_531", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is Minion me) || !Alive(me) || t == null) return;
                            int cost = PlayedCardCost(t);
                            var pool = AnyClassPool(g, c, s, PoolDestination.Summon, x => x.Type == CardType.MINION && x.Cost == cost).ToArray();
                            if (pool.Length == 0) return;
                            for (int guard = 0; guard < 7 && !c.BoardZone.IsFull; guard++)
                                if (SummonCard(g, c, Pick(g, pool), s) == null) break;
                        })
                    }
                };
            });

            // [TOY_601] Factory Assemblybot + Mini (TOY_601t) + Copybot (TOY_601t2)
            void ConfigAssemblybot(Card card) => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var bot = SummonCard(g, c, Cards.FromId("TOY_601t2"), s);
                        if (bot == null || !Alive(bot)) return;
                        var enemy = Pick(g, AttackableEnemies(c));
                        if (enemy != null) Generic.ForcedAttack(c, bot, enemy);
                    })
                }
            };
            R(r, 103431, "TOY_601", ConfigAssemblybot);
            R(r, 103432, "TOY_601t", ConfigAssemblybot);
            R(r, 105497, "TOY_601t2");

            // [TOY_646] Messmaker
            R(r, 104519, "TOY_646", card => Death(card, new DamageTask(1, EntityType.ENEMIES)));

            // [TOY_670] Giggling Toymaker
            R(r, 105112, "TOY_670", card => Death(card, new SummonTask("CORE_GVG_085", 2)));

            // [TOY_703] Colifero the Artist
            R(r, 105522, "TOY_703", card => Power(card, (g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, p => p is Minion);
                if (drawn == null) return;
                var buffs = drawn.AppliedEnchantments?.Where(e => e.Card.Power?.Enchant != null)
                    .Select(e => (e.Card, e.ScriptTag1, e.ScriptTag2)).ToArray();
                foreach (var ally in c.BoardZone.Interactable.Where(m => m.Id != s.Id && Alive(m)).ToArray())
                {
                    int pos = ally.ZonePosition;
                    if (!Generic.TransformBlock(c, drawn.Card, ally)) continue;
                    var transformed = c.BoardZone.Interactable.FirstOrDefault(m => m.ZonePosition == pos);
                    if (buffs != null && transformed != null && Alive(transformed))
                        foreach (var (enchCard, n1, n2) in buffs)
                            Generic.AddEnchantmentBlock(g, enchCard, s as IPlayable, transformed, n1, n2);
                }
            }));

            // [TOY_814] Bucket of Soldiers + Toy Soldier tokens
            R(r, 103631, "TOY_814", card => Death(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 5 && !c.BoardZone.IsFull; i++)
                    SummonCard(g, c, Cards.FromId(Pick(g, ToySoldierTokens)), s);
            }));
            R(r, 103641, "TOY_814t");
            R(r, 105465, "TOY_814t2");
            R(r, 105466, "TOY_814t3");
            R(r, 105467, "TOY_814t4");
            R(r, 105468, "TOY_814t5");
            R(r, 105469, "TOY_814t6");
            R(r, 105470, "TOY_814t7");
            R(r, 105471, "TOY_814t8");

            // [TOY_820] Forgotten Animatronic
            R(r, 103628, "TOY_820", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Minion me) || !Alive(me)) return;
                        var targets = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m.Id != me.Id && Alive(m) && m.AttackDamage < me.AttackDamage);
                        var victim = Pick(g, targets);
                        victim?.Destroy();
                    })
                }
            });

            // [TOY_866] Corridor Sleeper + Creeping the Corridors (TOY_866e)
            R(r, 105100, "TOY_866", card =>
            {
                card.Dormant = new DormantDefinition(null, "TOY_866e", awakenCondition: new SelfCondition(_ => false));
            });
            R(r, 105101, "TOY_866e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS_EXCEPT_SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        // untouchable-ok: Corridor Sleeper's death-counter helper tracks its own Dormant state
                        if (!(s is Enchantment helper) || !(helper.Target is Minion sleeper) || !sleeper.IsDormant) return;
                        int rem = helper[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (rem <= 0) rem = 7;
                        rem--;
                        helper[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                        sleeper[GameTag.TAG_SCRIPT_DATA_NUM_1] = rem;
                        if (rem <= 0) DormantRules.Awaken(sleeper);
                    })
                }
            });

            // [TOY_878] Cosplay Contestant
            R(r, 105481, "TOY_878", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(s is Minion me) || !Alive(me) || !(t is Minion played)) return;
                        int pos = me.ZonePosition;
                        if (!Generic.TransformBlock(c, played.Card, me)) return;
                        var transformed = c.BoardZone.Interactable.FirstOrDefault(m => m.ZonePosition == pos);
                        if (transformed != null) Buff(g, transformed, transformed, "TOY_878e", 3, 4);
                    })
                }
            });
            R(r, 105482, "TOY_878e", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag });

            // [TOY_891] Workshop Janitor
            R(r, 105489, "TOY_891", card =>
            {
                card.PoweredUpWhen(HoldingLocation);
                Power(card, (g, c, s, t, k) =>
                {
                    if (c.BoardZone.HasLocations) { Generic.Draw(c); Generic.Draw(c); }
                });
            });

            // [TOY_893] Nesting Golem
            R(r, 105490, "TOY_893", card => Death(card, (g, c, s, t, k) =>
            {
                if (c.BoardZone.IsFull || !(s is Minion dead)) return;
                var storedLoss = PayloadRules.Entries(dead, NestingGolemKey).LastOrDefault();
                int prevLoss = storedLoss != null ? storedLoss[PayloadRules.Value] : 0;
                int nextLoss = prevLoss + 1;
                int nextAtk = Math.Max(0, dead.Card.ATK - nextLoss);
                int nextHp = dead.Card.Health - nextLoss;
                if (nextHp < 1) return;
                var golem = (Minion)Entity.FromCard(c, dead.Card, new EntityData
                {
                    [GameTag.CREATOR] = dead.Id,
                    [GameTag.DISPLAYED_CREATOR] = dead.Id
                });
                golem.AttackDamage = nextAtk;
                golem.BaseHealth = nextHp;
                PayloadRules.StoreValue(golem, NestingGolemKey, nextLoss, PayloadPolicy.Copy);
                Generic.SummonBlock(g, golem, -1, dead);
            }));

            // [TOY_894] Origami Frog, [TOY_895] Origami Crane, [TOY_896] Origami Dragon
            R(r, 105491, "TOY_894", card =>
            {
                Target(card, optional: true);
                Power(card, (g, c, s, t, k) => SwapMinionStats(g, s, s as Minion, t as Minion, "TOY_896e", true, false));
            });
            R(r, 105493, "TOY_895", card =>
            {
                Target(card, optional: true);
                Power(card, (g, c, s, t, k) => SwapMinionStats(g, s, s as Minion, t as Minion, "TOY_895e", false, true));
            });
            R(r, 105494, "TOY_896", card =>
            {
                Target(card, optional: true);
                Power(card, (g, c, s, t, k) => SwapMinionStats(g, s, s as Minion, t as Minion, "TOY_894e", true, true));
            });
            R(r, 105492, "TOY_894e", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag });
            R(r, 106491, "TOY_895e", card => card.Power = new Power { Enchant = Enchants.Enchants.SetHealthScriptTag });
            R(r, 106492, "TOY_896e", card => card.Power = new Power { Enchant = Enchants.Enchants.SetAttackScriptTag });

            // [TOY_897] Floppy Hydra
            R(r, 105495, "TOY_897", card => Death(card, (g, c, s, t, k) =>
            {
                if (!(s is Minion dead) || c.DeckZone.IsFull) return;
                var storedAtk = PayloadRules.Entries(dead, FloppyHydraAtkKey).LastOrDefault();
                var storedHp = PayloadRules.Entries(dead, FloppyHydraHpKey).LastOrDefault();
                int baseAtk = storedAtk != null && storedAtk[PayloadRules.Value] > 0 ? storedAtk[PayloadRules.Value] : dead.Card.ATK;
                int baseHp = storedHp != null && storedHp[PayloadRules.Value] > 0 ? storedHp[PayloadRules.Value] : dead.Card.Health;
                int nextAtk = Math.Min(int.MaxValue / 2, baseAtk * 2);
                int nextHp = Math.Min(int.MaxValue / 2, baseHp * 2);
                var copy = (Minion)Entity.FromCard(c, dead.Card, new EntityData
                {
                    [GameTag.CREATOR] = dead.Id,
                    [GameTag.DISPLAYED_CREATOR] = dead.Id
                });
                copy.AttackDamage = nextAtk;
                copy.BaseHealth = nextHp;
                PayloadRules.StoreValue(copy, FloppyHydraAtkKey, nextAtk, PayloadPolicy.Copy);
                PayloadRules.StoreValue(copy, FloppyHydraHpKey, nextHp, PayloadPolicy.Copy);
                Generic.ShuffleIntoDeck(c, dead, copy);
            }));

            // [TOY_943] Rumble Enthusiast
            R(r, 106092, "TOY_943", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(WasPlayedFromHandEdge),
                        SingleTask = new CustomTask((g, c, s, t, k) => DamageRandomEnemy(g, c, s, 1))
                    }
                };
            });

            // [TOY_960] Joymancer Jepetto
            R(r, 106697, "TOY_960", card =>
            {
                card.ConsumesHistory = true;
                Power(card, (g, c, s, t, k) =>
                {
                    foreach (var play in g.HistoryFacts.Query.Plays())
                    {
                        if (c.HandZone.IsFull) break;
                        if (play.ControllerId != c.Id || play.EntityId == s.Id || !play.DefinitionKnown) continue;
                        var def = play.Definition.ReadDefinition();
                        if (def.Type == CardType.MINION && (def.ATK == 1 || def.Health == 1))
                            GiveCard(c, s, def);
                    }
                });
            });
        }
    }
}
