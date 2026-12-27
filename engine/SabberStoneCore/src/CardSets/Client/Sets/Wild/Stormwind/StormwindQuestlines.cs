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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind.StormwindModules;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Stormwind
{
    internal static class StormwindQuestlines
    {
        // Private per-stage tracking tags inside QuestRules.IsInternalTag (33060..33079).
        private const GameTag TrackSlot0 = (GameTag)33070;
        private const GameTag TrackSlot1 = (GameTag)33071;
        private const GameTag TrackSlot2 = (GameTag)33072;
        private const GameTag TrackSlot3 = (GameTag)33073;
        private const GameTag TrackSlot4 = (GameTag)33074;
        private const GameTag TrackMask = (GameTag)33075;
        private const GameTag HunterQuestRunId = (GameTag)33077;

        private static readonly string[] SpyGizmos = { "SW_052t4", "SW_052t5", "SW_052t6", "SW_052t7", "SW_052t8_t" };
        private static readonly int[] MageSchools = { SchoolFire, SchoolFrost, SchoolArcane };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            RegisterWarriorQuestline(register);
            RegisterShamanQuestline(register);
            RegisterDemonHunterQuestline(register);
            RegisterRogueQuestline(register);
            RegisterWarlockQuestline(register);
            RegisterPaladinQuestline(register);
            RegisterHunterQuestline(register);
            RegisterDruidQuestline(register);
            RegisterPriestQuestline(register);
            RegisterMageQuestline(register);
        }

        private static void RegisterStage(Action<int, string, Action<Card>> register, int dbfId, string id,
            Trigger trigger = null, Action<Spell> customReward = null)
        {
            Reg(register, dbfId, id, card =>
            {
                int goal = card[GameTag.QUEST_PROGRESS_TOTAL];
                int rewardDbf = card[GameTag.QUEST_REWARD_DATABASE_ID];
                string rewardId = Cards.FromAssetId(rewardDbf)?.Id ?? id;
                QuestDefinition.Register(new QuestDefinition(dbfId, goal, QuestRewardKind.CardToHand, rewardId));
                if (customReward != null)
                    QuestRules.RegisterCustomReward(dbfId, customReward);
                if (trigger != null)
                    card.Power = new Power { Trigger = trigger };
            });
        }

        // ---------------------------------------------------------------- Warrior: Raid the Docks (SW_028)
        private static void RegisterWarriorQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger PlayPirate() => new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(IsPirate),
                SingleTask = new CustomTask((g, c, s, t, stack) => QuestRules.Advance((Spell)s))
            };

            RegisterStage(register, 64280, "SW_028", PlayPirate(),
                spell => DrawMatching(spell.Game, spell.Controller, p => p is Weapon));
            RegisterStage(register, 64281, "SW_028t", PlayPirate(), spell =>
            {
                var g = spell.Game;
                var c = spell.Controller;
                for (int i = 0; i < 2; i++)
                {
                    var targets = c.Opponent.BoardZone.Interactable
                        .Where(m => !m.IsDead && !m.ToBeDestroyed)
                        .Cast<ICharacter>()
                        .Append(c.Opponent.Hero).ToList();
                    var victim = targets[g.Random.Next(targets.Count)];
                    Generic.DamageCharFunc(spell, victim, 2, true);
                }
            });
            RegisterStage(register, 64282, "SW_028t2", PlayPirate());

            // Cap'n Rokara (SW_028t5)
            Reg(register, 67551, "SW_028t5", card =>
                card.Power = new Power { PowerTask = new SummonTask("SW_028t6", SummonSide.RIGHT) });

            // The Juggernaut (SW_028t6) — Untouchable permanent.
            Reg(register, 71431, "SW_028t6", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new CustomTask(JuggernautStartOfTurn)
                    }
                };
            });
        }

        private static void JuggernautStartOfTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!c.BoardZone.IsFull)
            {
                var pirate = RandomPoolCard(g, c, s, PoolDestination.Summon,
                    x => x.Type == CardType.MINION && x.IsRace(Race.PIRATE));
                if (pirate != null) Summon(g, c, pirate, s);
            }
            var weapon = RandomPoolCard(g, c, s, PoolDestination.Other,
                x => x.Type == CardType.WEAPON && CardClassRules.IsClassCard(x, CardClass.WARRIOR));
            if (weapon != null) new WeaponTask(weapon.Id).Process(g, c, s, null);
            for (int i = 0; i < 2; i++)
            {
                var enemies = c.Opponent.BoardZone.Interactable
                    .Where(m => !m.IsDead && !m.ToBeDestroyed)
                    .Cast<ICharacter>()
                    .Append(c.Opponent.Hero).ToList();
                Generic.DamageCharFunc((IPlayable)s, enemies[g.Random.Next(enemies.Count)], 2, false);
            }
        }

        // ---------------------------------------------------------------- Shaman: Command the Elements (SW_031)
        private static void RegisterShamanQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger PlayOverload() => new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(PlayedHadOverload),
                SingleTask = new CustomTask((g, c, s, t, stack) => QuestRules.Advance((Spell)s))
            };

            RegisterStage(register, 64322, "SW_031", PlayOverload(), spell => UnlockOverload(spell.Controller));
            RegisterStage(register, 64323, "SW_031t", PlayOverload(),
                spell => Summon(spell.Game, spell.Controller, Cards.FromId("SW_031t8"), spell));
            RegisterStage(register, 64324, "SW_031t2", PlayOverload());

            Reg(register, 68136, "SW_031t8"); // Living Earth (3/3 Taunt Elemental)
            Reg(register, 67752, "SW_031t7", card => // Stormcaller Bru'kan
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_031t7e", EntityType.CONTROLLER) });
            Reg(register, 70170, "SW_031t7e", card =>
            {
                card.Power = new Power { RetainEnchantmentActor = true };
                RepeatRules.DeclareAllSpellsTwice(card);
            });
        }

        // ---------------------------------------------------------------- Demon Hunter: Final Showdown (SW_039)
        private static void RegisterDemonHunterQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger DrawsThisTurn() => new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask(FinalShowdownOnDraw)
            };

            RegisterStage(register, 64375, "SW_039", DrawsThisTurn(), FinalShowdownDiscountDrawn);
            RegisterStage(register, 64376, "SW_039t", DrawsThisTurn(), FinalShowdownDiscountDrawn);
            RegisterStage(register, 65243, "SW_039t3", DrawsThisTurn());
            QuestRules.RegisterTurnEndReset(64375, FinalShowdownResetTurn);
            QuestRules.RegisterTurnEndReset(64376, FinalShowdownResetTurn);
            QuestRules.RegisterTurnEndReset(65243, FinalShowdownResetTurn);

            RegEnchant(register, 65244, "SW_039te", Effects.ReduceCost(1));   // Fast Moves
            RegEnchant(register, 67557, "SW_039t3_te", Effects.ReduceCost(2)); // Ludicrous Speed

            // Demonslayer Kurtrus (SW_039t3_t)
            Reg(register, 67541, "SW_039t3_t", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_039t2e", EntityType.CONTROLLER) });

            // Faster Moves (SW_039t2e) — Controller rest-of-game draw discount
            Reg(register, 64796, "SW_039t2e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(KurtrusOnDraw)
                    }
                };
            });
        }

        private static void FinalShowdownOnDraw(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Spell stage)) return;
            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
            int slot = stage.QuestProgress;
            if (drawn != null && slot >= 0 && slot < 5)
                stage[(GameTag)((int)TrackSlot0 + slot)] = drawn.Id;
            QuestRules.Advance(stage, 1);
        }

        private static void FinalShowdownResetTurn(Spell stage)
        {
            if (stage == null || stage.QuestProgress == 0) return;
            stage.QuestProgress = 0;
            for (int i = 0; i < 5; i++)
                stage.NativeTags.Remove((GameTag)((int)TrackSlot0 + i));
        }

        private static void FinalShowdownDiscountDrawn(Spell stage)
        {
            var g = stage.Game;
            var c = stage.Controller;
            var seen = new HashSet<int>();
            for (int i = 0; i < 5; i++)
            {
                int id = stage[(GameTag)((int)TrackSlot0 + i)];
                if (id == 0 || !seen.Add(id)) continue;
                if (g.IdEntityDic.TryGetValue(id, out var card) && card.Controller == c && card.Zone == c.HandZone)
                    Give(g, stage, card, "SW_039te");
            }
        }

        private static void KurtrusOnDraw(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (drawn != null && drawn.Zone == c.HandZone)
                Give(g, s, drawn, "SW_039t3_te");
        }

        // ---------------------------------------------------------------- Rogue: Find the Imposter (SW_052)
        private static void RegisterRogueQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger PlaySI7() => new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => IsSI7(p.Card)),
                SingleTask = new CustomTask((g, c, s, t, stack) => QuestRules.Advance((Spell)s))
            };

            RegisterStage(register, 64678, "SW_052", PlaySI7(), AddRandomSpyGizmo);
            RegisterStage(register, 64679, "SW_052t", PlaySI7(), AddRandomSpyGizmo);
            RegisterStage(register, 64680, "SW_052t2", PlaySI7());

            // Spymaster Scabbs (SW_052t3)
            Reg(register, 65436, "SW_052t3", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (string id in SpyGizmos)
                            AddToHand(c, Cards.FromId(id), s.Id);
                    })
                };
            });

            // SW_052t4 Fizzflash Distractor
            Reg(register, 66408, "SW_052t4", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new ReturnHandTask(EntityType.TARGET),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t != null && t.Zone == t.Controller.HandZone)
                                PlayLockRules.LockHand(t, (IPlayable)s, "SW_052t4e", ownerEnds: 1);
                        }))
                };
            });
            Reg(register, 67731, "SW_052t4e", card => card.Power = new Power { Trigger = PlayLockRules.Expiry() });

            // SW_052t5 Spy-o-matic
            Reg(register, 66411, "SW_052t5", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/SW_052t5/v1",
                        new DiscoverThenContinueTask(SpyOMaticOffers),
                        new CustomTask(SpyOMaticPutOnTop))
                };
            });

            // SW_052t6 Noggen-Fog Generator
            Reg(register, 66412, "SW_052t6", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("SW_052t6e", EntityType.TARGET),
                        new SetGameTagTask(GameTag.STEALTH, 1, EntityType.TARGET))
                };
            });
            RegEnchant(register, 75157, "SW_052t6e", Effects.Attack_N(2));

            // SW_052t7 Hidden Gyroblade
            Reg(register, 67602, "SW_052t7", card =>
            {
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                        if (enemies.Count > 0 && s is Weapon blade)
                            Generic.DamageCharFunc(blade, enemies[g.Random.Next(enemies.Count)], blade.AttackDamage, false);
                    })
                };
            });

            // SW_052t8_t Undercover Mole
            Reg(register, 70130, "SW_052t8_t", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var opClass = c.Opponent.HeroClass;
                            var picked = RandomPoolCard(g, c, s, PoolDestination.Hand, x => CardClassRules.IsClassCard(x, opClass));
                            if (picked != null) AddToHand(c, picked, s.Id);
                        })
                    }
                };
            });
        }

        private static void AddRandomSpyGizmo(Spell spell)
        {
            string id = SpyGizmos[spell.Game.Random.Next(SpyGizmos.Length)];
            AddToHand(spell.Controller, Cards.FromId(id), spell.Id);
        }

        private static Card[] SpyOMaticOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            PickDistinct(g, c.Opponent.DeckZone.Select(p => p.Card), 3);

        private static void SpyOMaticPutOnTop(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null) return;
            var deckCard = c.Opponent.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
            if (deckCard == null) return;
            c.Opponent.DeckZone.Remove(deckCard);
            c.Opponent.DeckZone.Add(deckCard);
        }

        // ---------------------------------------------------------------- Warlock: The Demon Seed (SW_091)
        private static void RegisterWarlockQuestline(Action<int, string, Action<Card>> register)
        {
            void OnSelfDamage(Spell stage, int dealt)
            {
                if (stage.Game.CurrentPlayer == stage.Controller && dealt > 0)
                    QuestRules.Advance(stage, dealt);
            }

            QuestRules.RegisterHeroDamageListener(64900, OnSelfDamage);
            QuestRules.RegisterHeroDamageListener(64901, OnSelfDamage);
            QuestRules.RegisterHeroDamageListener(65160, OnSelfDamage);

            RegisterStage(register, 64900, "SW_091", customReward: spell =>
                Generic.DamageCharFunc(spell, spell.Controller.Opponent.Hero, 3, true));
            RegisterStage(register, 64901, "SW_091t", customReward: spell =>
                Generic.DamageCharFunc(spell, spell.Controller.Opponent.Hero, 3, true));
            RegisterStage(register, 65160, "SW_091t3");

            // Blightborn Tamsin (SW_091t4)
            Reg(register, 67547, "SW_091t4", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_091t5", EntityType.CONTROLLER) });
            Reg(register, 67548, "SW_091t5", card =>
            {
                card.Power = new Power { RetainEnchantmentActor = true };
                CombatRules.DeclareHeroDamageRedirectToOpponentHero(card);
            });
        }

        // ---------------------------------------------------------------- Paladin: Rise to the Occasion (SW_313)
        private static void RegisterPaladinQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger PlayDiff1Cost() => new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask(PaladinQuestOnPlay)
            };

            RegisterStage(register, 64308, "SW_313", PlayDiff1Cost(),
                spell => new WeaponTask("CS2_091").Process(spell.Game, spell.Controller, spell, null));
            RegisterStage(register, 64309, "SW_313t", PlayDiff1Cost(), spell =>
            {
                var c = spell.Controller;
                var hp = c.Hero?.HeroPower;
                if (hp == null) return;
                Card upgraded = null;
                if (SpecificTask.ExtraUpgradedHeroPowers.TryGetValue(hp.Card.Id, out var extraId))
                    upgraded = Cards.FromId(extraId);
                else if (hp.Card[(GameTag)1086] > 0)
                    upgraded = Cards.FromAssetId(hp.Card[(GameTag)1086]);
                if (upgraded != null)
                    new ReplaceHeroPower(upgraded).Process(spell.Game, c, spell, null);
            });
            RegisterStage(register, 64310, "SW_313t2", PlayDiff1Cost());

            RegEnchant(register, 78089, "SW_313e1", Effects.ReduceCost(1));
            Reg(register, 67610, "SW_313t4", card => // Lightborn Cariel
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_313t4e", EntityType.CONTROLLER) });
            Reg(register, 67611, "SW_313t4e", card =>
            {
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, "SW_313t4ee")
                    {
                        Condition = SelfCondition.IsSilverHandRecruit
                    }
                };
            });
            RegEnchant(register, 67612, "SW_313t4ee", Effects.AttackHealth_N(2));
        }

        private static void PaladinQuestOnPlay(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Spell stage)) return;
            IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (played == null || played.Id == stage.Id) return;
            if (PlayedCostOf(g, played) != 1) return;
            int identity = played.Card.Identity;
            for (int i = 0; i < 3; i++)
            {
                var tag = (GameTag)((int)TrackSlot0 + i);
                int existing = stage[tag];
                if (existing == identity) return;
                if (existing == 0)
                {
                    stage[tag] = identity;
                    QuestRules.Advance(stage, 1);
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- Hunter: Defend the Dwarven District (SW_322)
        private static void RegisterHunterQuestline(Action<int, string, Action<Card>> register)
        {
            ISimpleTask OnSpellDamage(IPlayable listener, DamageResolvedFact fact)
            {
                if (!(listener is Spell stage) || fact.Amount <= 0) return null;
                var lastDamage = stage.Game.HistoryFacts.Query.Damage().LastOrDefault();
                int castKey;
                if (lastDamage != null)
                {
                    if (lastDamage.SourceKind != CardType.SPELL) return null;
                    castKey = lastDamage.CastId > 0
                        ? checked(((int)lastDamage.CastId << 1) | 1)
                        : lastDamage.SourceId << 1;
                }
                else if (stage.Game.CurrentEventData?.EventSource is Spell src)
                {
                    castKey = src.Id << 1;
                }
                else
                {
                    return null;
                }

                var c = stage.Controller;
                if (stage.Card.AssetId == 64637 && c[HunterQuestRunId] != stage.Id)
                {
                    c[HunterQuestRunId] = stage.Id;
                    for (int i = 0; i < 7; i++)
                        c.NativeTags.Remove((GameTag)((int)TrackSlot0 + i));
                }

                int emptySlot = -1;
                for (int i = 0; i < 7; i++)
                {
                    int seen = c[(GameTag)((int)TrackSlot0 + i)];
                    if (seen == castKey) return null;
                    if (seen == 0 && emptySlot < 0) emptySlot = i;
                }
                if (emptySlot >= 0)
                    c[(GameTag)((int)TrackSlot0 + emptySlot)] = castKey;
                return new CustomTask((g, ctrl, s, t, stack) => QuestRules.Advance((Spell)s, 1));
            }

            QuestRules.RegisterDamageListener(64637, OnSpellDamage);
            QuestRules.RegisterDamageListener(64635, OnSpellDamage);
            QuestRules.RegisterDamageListener(64636, OnSpellDamage);

            RegisterStage(register, 64637, "SW_322", customReward: spell =>
                new AddEnchantmentTask("SW_322e3", EntityType.CONTROLLER).Process(spell.Game, spell.Controller, spell, null));
            RegisterStage(register, 64635, "SW_322t", customReward: spell =>
            {
                if (spell.Controller.Hero?.HeroPower != null)
                    Give(spell.Game, spell, spell.Controller.Hero.HeroPower, "SW_322e");
            });
            RegisterStage(register, 64636, "SW_322t2");

            RegEnchant(register, 65471, "SW_322e", Effects.SetCost(0));
            Reg(register, 70127, "SW_322e3", card =>
                card.Power = new Power { Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.STEADY_SHOT_CAN_TARGET, EffectOperator.SET, 1)) });

            // Tavish, Master Marksman (SW_322t4)
            Reg(register, 67560, "SW_322t4", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_322e2", EntityType.CONTROLLER) });
            Reg(register, 67561, "SW_322e2", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.Hero?.HeroPower != null) c.Hero.HeroPower.IsExhausted = false;
                        })
                    }
                };
            });
        }

        // ---------------------------------------------------------------- Druid: Lost in the Park (SW_428)
        private static void RegisterDruidQuestline(Action<int, string, Action<Card>> register)
        {
            void OnHeroAttack(IPlayable listener, int delta)
            {
                if (listener is Spell stage && delta > 0)
                    QuestRules.Advance(stage, delta);
            }

            QuestRules.RegisterHeroAttackListener(64291, OnHeroAttack);
            QuestRules.RegisterHeroAttackListener(64333, OnHeroAttack);
            QuestRules.RegisterHeroAttackListener(64335, OnHeroAttack);

            RegisterStage(register, 64291, "SW_428", customReward: spell =>
                new ArmorTask(5).Process(spell.Game, spell.Controller, spell, null));
            RegisterStage(register, 64333, "SW_428t", customReward: spell =>
            {
                new ArmorTask(5).Process(spell.Game, spell.Controller, spell, null);
                Generic.Draw(spell.Controller);
            });
            RegisterStage(register, 64335, "SW_428t2");

            // Guff the Tough (SW_428t4)
            Reg(register, 67884, "SW_428t4", card =>
            {
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("SW_428t4e", EntityType.HERO),
                        new ArmorTask(8))
                };
            });
            RegOneTurnEnchant(register, 67889, "SW_428t4e", Effects.Attack_N(8));
        }

        // ---------------------------------------------------------------- Priest: Seek Guidance (SW_433)
        private static void DiscoverFromYourDeck(Spell spell)
        {
            SabberStoneCore.CardSets.Client.Core2026.Tracking.DiscoverFromDeck.Process(spell.Game, spell.Controller, spell, null);
            if (spell.Controller.Choice != null)
                spell.Game.Facts.MarkDiscover(spell.Controller.Choice);
        }

        private static void RegisterPriestQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger PlayCosts(params int[] costs) => new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Spell stage)) return;
                    IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                    if (played == null || played.Id == stage.Id) return;
                    int cost = PlayedCostOf(g, played);
                    int idx = Array.IndexOf(costs, cost);
                    if (idx < 0) return;
                    int bit = 1 << idx;
                    int mask = stage[TrackMask];
                    if ((mask & bit) != 0) return;
                    stage[TrackMask] = mask | bit;
                    QuestRules.Advance(stage, 1);
                })
            };

            RegisterStage(register, 64349, "SW_433", PlayCosts(2, 3, 4), DiscoverFromYourDeck);
            RegisterStage(register, 64350, "SW_433t", PlayCosts(5, 6), DiscoverFromYourDeck);
            RegisterStage(register, 64352, "SW_433t2", PlayCosts(7, 8));

            // Xyrella, the Sanctified (SW_433t3)
            Reg(register, 65723, "SW_433t3", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var shard = Entity.FromCard(c, Cards.FromId("SW_433t3a"), new EntityData { [GameTag.CREATOR] = s.Id });
                        Generic.ShuffleIntoDeck(c, s, shard);
                    })
                };
            });

            // Purified Shard (SW_433t3a)
            Reg(register, 70897, "SW_433t3a", card =>
                card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_HERO) });
        }

        // ---------------------------------------------------------------- Mage: Sorcerer's Gambit (SW_450)
        private static void RegisterMageQuestline(Action<int, string, Action<Card>> register)
        {
            Trigger CastSchool() => new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask(MageQuestOnCast)
            };

            RegisterStage(register, 64488, "SW_450", CastSchool(),
                spell => DrawMatching(spell.Game, spell.Controller, p => p is Spell));
            RegisterStage(register, 64490, "SW_450t", CastSchool(), spell =>
            {
                var g = spell.Game;
                var c = spell.Controller;
                var pool = Cards.RandomPool(g, PoolDestination.Hand, spell, c);
                var offers = PickDistinct(g, pool.ClassAndNeutral(c.HeroClass)
                    .Where(x => x.Implemented && x.Type == CardType.SPELL && Array.IndexOf(MageSchools, x[GameTag.SPELL_SCHOOL]) >= 0), 3);
                if (offers.Length == 0) return;
                if (Generic.CreateChoiceCards(c, spell, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null))
                    g.Facts.MarkDiscover(c.Choice);
            });
            RegisterStage(register, 64491, "SW_450t2", CastSchool());

            // Arcanist Dawngrasp (SW_450t4)
            Reg(register, 67550, "SW_450t4", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("SW_450t4e", EntityType.CONTROLLER) });
            Reg(register, 67552, "SW_450t4e", card =>
                card.Power = new Power { Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3)) });
        }

        private static void MageQuestOnCast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Spell stage)) return;
            IPlayable cast = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (!(cast is Spell)) return;
            int school = cast.Card[GameTag.SPELL_SCHOOL];
            int idx = Array.IndexOf(MageSchools, school);
            if (idx < 0) return;
            int bit = 1 << idx;
            int mask = stage[TrackMask];
            if ((mask & bit) != 0) return;
            stage[TrackMask] = mask | bit;
            QuestRules.Advance(stage, 1);
        }
    }
}
