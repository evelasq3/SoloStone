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
    internal static class ParadisePriestRogueCards
    {
        private static readonly string[] EudoraLootPool =
        {
            "VAC_464t2", "VAC_464t3", "VAC_464t4", "VAC_464t5", "VAC_464t6", "VAC_464t7", "VAC_464t8",
            "VAC_464t9", "VAC_464t10", "VAC_464t11", "VAC_464t12", "VAC_464t14", "VAC_464t15", "VAC_464t16",
            "VAC_464t17", "VAC_464t18", "VAC_464t19", "VAC_464t20", "VAC_464t21", "VAC_464t22", "VAC_464t23",
            "VAC_464t24", "VAC_464t25", "VAC_464t26", "VAC_464t27", "VAC_464t28", "VAC_464t29", "VAC_464t30"
        };

        internal static void Apply(RegisterCard register)
        {
            // ======================== PRIEST ========================

            // [VAC_404] Nightshade Tea (1) — Drink chain: Deal $2 damage to a minion. Deal $2 damage to your hero. (3 Drinks)
            RegisterDrinkChain(register,
                106521, "VAC_404", 108856, "VAC_404t1", 108857, "VAC_404t2",
                TargetMinion,
                ComplexTask.Create(
                    new DamageTask(2, EntityType.TARGET, true),
                    new DamageTask(2, EntityType.HERO, true)));

            // [VAC_414] Hot Coals (3) — Deal $2 damage to all enemies. If your hero took damage this turn, deal $1 more.
            register(106640, "VAC_414", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(HeroTookDamageThisTurn);
                SetPower(card, (g, c, s, t, k) =>
                {
                    bool extra = HeroDamageThisTurn(c) > 0;
                    new DamageTask(2, EntityType.ENEMIES, true).Process(g, c, s, t, k);
                    if (extra) new DamageTask(1, EntityType.ENEMIES, true).Process(g, c, s, t, k);
                });
            });

            // [VAC_417] Sensory Deprivation (6) — Summon a copy of an enemy minion. If you have 20 or less Health, destroy the original.
            register(106705, "VAC_417", card =>
            {
                TargetEnemyMinion(card);
                card.PoweredUpWhen(AtOrBelowTwentyHealth);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    if (!c.BoardZone.IsFull) Generic.Copy(c, s, m, Zone.PLAY);
                    if (c.Hero.Health <= 20 && !m.ToBeDestroyed) m.Destroy();
                });
            });

            // [VAC_418] Sauna Regular (5) — Taunt. Costs (1) less for each time your hero has taken damage on your turn.
            register(106708, "VAC_418", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => HeroDamagedTimesOnOwnTurns(p.Controller)) };
            });
            register(115553, "VAC_418e", card => Enchant(card, Effects.ReduceCost(1)));

            // [VAC_419] Acupuncture (1) — Deal $4 damage to both heroes.
            register(106709, "VAC_419", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new DamageTask(4, EntityType.HERO, true),
                    new DamageTask(4, EntityType.OP_HERO, true))
            });

            // [VAC_420] Narain Soothfancy (4) — Battlecry: Get two Fortunes that are copies of the top card of your deck.
            register(106713, "VAC_420", card => SetPower(card, (g, c, s, t, k) =>
            {
                var topEntity = c.DeckZone.Count > 0 ? c.DeckZone.TopCard : null;
                var blank = Cards.FromId("VAC_420t");
                for (int i = 0; i < 2 && !c.HandZone.IsFull; i++)
                {
                    var fortune = topEntity != null
                        ? Generic.Copy(c, s, topEntity, Zone.HAND)
                        : AddToHand(c, s, blank);
                    if (fortune == null || fortune.Zone != c.HandZone) break;
                    CopyDeckScriptState(topEntity, fortune);
                    MarkFortune(g, (IPlayable)s, fortune, topEntity);
                }
            }));
            register(111585, "VAC_420e1", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                Enchant = new Enchant(new Effect((GameTag)438, EffectOperator.SET, 1))
            });
            register(111584, "VAC_420t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_LITERALLY_UNPLAYABLE] = 0 });
                card.Power = new Power();
            });

            // [VAC_423] Twilight Medium (5) — Taunt. Battlecry: Set the Cost of the top card of your deck to (0).
            register(106724, "VAC_423", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c.DeckZone.Count > 0) Buff(g, s, c.DeckZone.TopCard, "VAC_423e4");
            }));
            register(112255, "VAC_423e4", card => Enchant(card, Effects.SetCost(0)));

            // [VAC_457] Rest in Peace (3) — Each player summons their highest Cost minion that died this game.
            register(109260, "VAC_457", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    foreach (var who in new[] { c, c.Opponent })
                    {
                        if (who.BoardZone.IsFull) continue;
                        var dead = g.HistoryFacts.Query.FriendlyDeaths(who.Id).ToList();
                        if (dead.Count == 0) continue;
                        int top = dead.Max(d => d.Definition.ReadDefinition().Cost);
                        var pick = Pick(g, dead.Where(d => d.Definition.ReadDefinition().Cost == top));
                        if (pick != null) ComplexTask.SummonRecordedDeath(who, s, pick);
                    }
                });
            });

            // [VAC_512] Brain Masseuse (1) — Whenever this minion takes damage, also deal that amount to your hero.
            register(105815, "VAC_512", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        int amount = g.CurrentEventData?.EventNumber ?? 0;
                        if (amount > 0) new DamageTask(amount, EntityType.HERO, false).Process(g, c, s, null, k);
                    })
                }
            });

            // [WORK_017] Silvermoon Brochure (2) <-> [WORK_017t] Gilneas Brochure (2) (Flips each turn.)
            register(110771, "WORK_017", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("WORK_017e", EntityType.TARGET),
                        new AddEnchantmentTask("WORK_017e2", EntityType.TARGET)),
                    Trigger = BrochureFlipTrigger("WORK_017t")
                };
            });
            register(110770, "WORK_017e", card => OneTurnEnchant(card, new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)));
            register(112378, "WORK_017e2", card => Enchant(card, Effects.AttackHealth_N(2)));
            register(112379, "WORK_017t", card =>
            {
                TargetMinion(card);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SilenceTask(EntityType.TARGET),
                        new AddEnchantmentTask("WORK_017te", EntityType.TARGET)),
                    Trigger = BrochureFlipTrigger("WORK_017")
                };
            });
            register(112380, "WORK_017te", card => Enchant(card, Effects.AttackHealth_N(-2)));

            // [WORK_031] Envoy of Prosperity (2) — Battlecry: Put the highest Cost card in your hand on top of your deck.
            register(110849, "WORK_031", card => SetPower(card, (g, c, s, t, k) =>
            {
                var hand = c.HandZone.ToList();
                if (hand.Count == 0) return;
                int top = hand.Max(p => p.Cost);
                var chosen = Pick(g, hand.Where(p => p.Cost == top));
                if (chosen == null) return;
                c.HandZone.Remove(chosen);
                if (!c.DeckZone.IsFull) c.DeckZone.Add(chosen);
                else c.GraveyardZone.Add(chosen);
            }));

            // [WORK_032] Job Shadower (3) — Battlecry: If your hero took damage this turn, summon a copy of this.
            register(110850, "WORK_032", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(HeroTookDamageThisTurn);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (s is Minion me && me.Zone == c.BoardZone && !c.BoardZone.IsFull && HeroDamageThisTurn(c) > 0)
                        Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
                });
            });

            // ======================== ROGUE ========================

            // [VAC_330] Metal Detector (3, Weapon) — Deathrattle: Get a Coin.
            register(107753, "VAC_330", card => card.Power = new Power { DeathrattleTask = new AddCardTo("GAME_005", EntityType.HAND) });

            // [VAC_332] Sea Shill (3) — Battlecry: The next card you play from another class costs (2) less.
            register(107757, "VAC_332", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("VAC_332e", EntityType.CONTROLLER)
            });
            register(107758, "VAC_332e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => IsFromAnotherClass(p.Controller, p.Card))
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => IsFromAnotherClass(p.Controller, p.Card)),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // [VAC_333] Conniving Conman (4) — Battlecry: Replay the last card you played from another class.
            register(107759, "VAC_333", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    var last = g.HistoryFacts.Query.Plays()
                        .Where(f => f.EntityId != s.Id && PlayedFromAnotherClassPredicate(f, c))
                        .LastOrDefault();
                    if (last != null) RepeatCard(g, c, s, last.Definition.Materialize());
                });
            });

            // [VAC_334] Knickknack Shack (3, Location) — Draw a card. If you play it this turn, reopen this.
            register(107762, "VAC_334", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn == null || drawn.Zone != c.HandZone) return;
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1] = drawn.Id;
                        s[GameTag.TAG_SCRIPT_DATA_NUM_2] = g.Turn;
                    })
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (played == null || s is not BoardObject loc || loc.Zone != c.BoardZone) return;
                        if (loc[GameTag.TAG_SCRIPT_DATA_NUM_1] != played.Id || loc[GameTag.TAG_SCRIPT_DATA_NUM_2] != g.Turn) return;
                        loc[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        LocationRules.Reopen(loc);
                    })
                }
            });

            // [VAC_335] Petty Theft (1) — Get two random 1-Cost spells from other classes.
            register(107763, "VAC_335", card => SetPower(card, (g, c, s, t, k) =>
            {
                var pool = CollectiblePool(g, c, s, PoolDestination.Hand)
                    .Where(x => x.Type == CardType.SPELL && x.Cost == 1 && IsFromAnotherClass(c, x)).ToList();
                for (int i = 0; i < 2 && pool.Count > 0; i++)
                    AddToHand(c, s, Pick(g, pool));
            }));

            // [VAC_460] Oh, Manager! (2) — Deal $2 damage. Combo: Get a Coin.
            register(109324, "VAC_460", card =>
            {
                TargetAny(card);
                card.Power = new Power
                {
                    PowerTask = new DamageTask(2, EntityType.TARGET, true),
                    ComboTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, true),
                        new AddCardTo("GAME_005", EntityType.HAND))
                };
            });

            // [VAC_464] Treasure Hunter Eudora (4) — Battlecry: Go on a Sidequest to Discover amazing loot! Play 3 cards from other classes.
            register(109463, "VAC_464", card => SetPower(card, (g, c, s, t, k) =>
            {
                var hunt = Cards.FromId("VAC_464t");
                if (!QuestRules.CanInstall(c, hunt)) return;
                var sq = (Spell)Entity.FromCard(c, hunt, new EntityData
                {
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.DISPLAYED_CREATOR] = s.Id,
                    [GameTag.QUEST_PROGRESS_TOTAL] = 3
                });
                QuestRules.Install(sq);
            }));
            register(112025, "VAC_464t", card =>
            {
                Dragons.DragonsModules.ConfigureSidequest(card, 3, EudoraSidequestReward,
                    new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsFromAnotherClass(p.Controller, p.Card)),
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (s is Spell sq) QuestRules.Advance(sq);
                        })
                    });
            });
            RegisterEudoraLootTokens(register);

            // [VAC_700] Snatch and Grab (8) — Destroy two random enemy minions. Costs (1) less for each card you've played from another class.
            register(106681, "VAC_700", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                        .Count(f => PlayedFromAnotherClassPredicate(f, p.Controller))),
                    PowerTask = new CustomTask((g, c, s, t, k) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed);
                        foreach (var m in Sample(g, enemies, 2)) m.Destroy();
                    })
                };
            });

            // [VAC_701] Swarthy Swordshiner (3) — Battlecry: Set the Attack and Durability of your weapon to 3.
            register(106675, "VAC_701", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c.Hero.Weapon is not Weapon w) return;
                Buff(g, s, w, "VAC_701e");
                w.Damage = 0;
            }));
            register(111480, "VAC_701e", card => Enchant(card,
                Effects.SetAttack(3),
                new Effect(GameTag.DURABILITY, EffectOperator.SET, 3)));

            // [WORK_004] Agency Espionage (4) — Shuffle a card from each other class into your deck. They cost (1). Draw one.
            register(110754, "WORK_004", card => SetPower(card, (g, c, s, t, k) =>
            {
                var shuffled = new List<IPlayable>();
                foreach (var cls in HeroClasses)
                {
                    if (cls == c.HeroClass || c.DeckZone.IsFull) continue;
                    var picked = RandomCard(g, c, s, PoolDestination.Hand,
                        x => x.Class == cls && !CardClassRules.IsAllowedInDeck(x, c.HeroClass) && x.Class != CardClass.NEUTRAL);
                    if (picked == null) continue;
                    var entity = Entity.FromCard(c, picked, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Buff(g, s, entity, "WORK_004e");
                    Generic.ShuffleIntoDeck(c, s, entity);
                    shuffled.Add(entity);
                }
                var inDeck = shuffled.Where(p => p.Zone == c.DeckZone).ToList();
                if (inDeck.Count > 0) Generic.Draw(c, Pick(g, inDeck));
            }));
            register(110755, "WORK_004e", card => Enchant(card, Effects.SetCost(1)));

            // [WORK_005] Sharp Shipment (4) — Give your weapon +2/+2.
            register(110756, "WORK_005", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c.Hero.Weapon is Weapon w) Buff(g, s, w, "WORK_005e");
            }));
            register(117637, "WORK_005e", card => Enchant(card,
                Effects.Attack_N(2),
                new Effect(GameTag.DURABILITY, EffectOperator.ADD, 2)));

            // [WORK_006] Robocaller (3) — Battlecry: Draw an {0}, {1}, and {2}-Cost card. (Numbers dialed randomly each turn!)
            register(110757, "WORK_006", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var tag in new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, (GameTag)2889 })
                    {
                        int cost = s[tag];
                        DrawOne(g, c, p => p.Cost == cost);
                    }
                }),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        g.OnRandomHappened(true);
                        foreach (var tag in new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, (GameTag)2889 })
                            s[tag] = g.Random.Next(10);
                    })
                }
            });
        }

        private static bool HeroTookDamageThisTurn(IPlayable p) => p?.Controller != null && HeroDamageThisTurn(p.Controller) > 0;
        private static bool AtOrBelowTwentyHealth(IPlayable p) => p?.Controller?.Hero != null && p.Controller.Hero.Health <= 20;

        private static void MarkTailChoiceAsDiscover(Controller c)
        {
            var choice = c.Choice;
            while (choice?.NextChoice != null) choice = choice.NextChoice;
            if (choice != null && choice.HistoryDiscoverId == 0) c.Game.Facts.MarkDiscover(choice);
        }

        private static void EudoraSidequestReward(Spell sidequest)
        {
            var c = sidequest.Controller;
            var g = c.Game;
            var firstOffers = Sample(g, EudoraLootPool.Select(Cards.FromId), 3).ToArray();
            if (firstOffers.Length == 0) return;
            Generic.CreateChoiceCards(c, sidequest, null, ChoiceType.GENERAL, ChoiceAction.HAND, firstOffers,
                new CustomTask((g2, c2, s2, one, st1) =>
                {
                    var secondPool = EudoraLootPool.Select(Cards.FromId).Where(card => card != null && (one == null || !card.IsSameCardAs(one.Card)));
                    var secondOffers = Sample(g2, secondPool, 3).ToArray();
                    if (secondOffers.Length == 0)
                    {
                        TryForgeQuelDelar(g2, c2, s2);
                        return;
                    }
                    Generic.CreateChoiceCards(c2, s2, null, ChoiceType.GENERAL, ChoiceAction.HAND, secondOffers,
                        new CustomTask((g3, c3, s3, two, st2) => TryForgeQuelDelar(g3, c3, s3)));
                    MarkTailChoiceAsDiscover(c2);
                }));
            MarkTailChoiceAsDiscover(c);
        }

        private static void TryForgeQuelDelar(Game g, Controller c, IEntity source)
        {
            var blade = c.HandZone.Concat(c.DeckZone).FirstOrDefault(p => p.Card.Id == "VAC_464t29");
            var hilt = c.HandZone.Concat(c.DeckZone).FirstOrDefault(p => p.Card.Id == "VAC_464t30");
            if (blade == null || hilt == null) return;
            foreach (var piece in new[] { blade, hilt })
            {
                Generic.RemoveFromZone(c, piece);
                c.SetasideZone.Add(piece);
            }
            AddToHand(c, source, Cards.FromId("VAC_464t31"));
        }

        private static void RegisterEudoraLootTokens(RegisterCard register)
        {
            // [VAC_464t2] Necrotic Poison (2) — Destroy a minion.
            register(111940, "VAC_464t2", card => { TargetMinion(card); card.Power = new Power { PowerTask = new DestroyTask(EntityType.TARGET) }; });
            // [VAC_464t3] Mutating Injection (2) — Give a minion +4/+4 and Taunt.
            register(111941, "VAC_464t3", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    m.AttackDamage += 4; m.BaseHealth += 4; m.HasTaunt = true;
                });
            });
            // [VAC_464t4] The Exorcisor (1, Weapon) — Silence any minion attacked by this weapon.
            register(111942, "VAC_464t4", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion defender) defender.Silence();
                    })
                }
            });
            // [VAC_464t5] Pure Cold (5) — Deal $8 damage to the enemy hero, and Freeze it.
            register(111943, "VAC_464t5", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new DamageTask(8, EntityType.OP_HERO, true), ComplexTask.Freeze(EntityType.OP_HERO))
            });
            // [VAC_464t6] Bubba (5) — Battlecry: Summon six 1/1 Bloodhounds with Rush to attack an enemy minion.
            register(111944, "VAC_464t6", card =>
            {
                BattlecryEnemyMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    var hounds = new List<Minion>();
                    for (int i = 0; i < 6 && !c.BoardZone.IsFull; i++)
                    {
                        var m = Summon(g, c, Cards.FromId("EX1_538t"), s);
                        if (m != null) { m[GameTag.RUSH] = 1; hounds.Add(m); }
                    }
                    if (t is not Minion target) return;
                    foreach (var hound in hounds)
                    {
                        if (target.IsDead || target.ToBeDestroyed) break;
                        ForceAttack(hound, target);
                        g.DeathProcessingAndAuraUpdate();
                    }
                });
            });
            // [VAC_464t7] Holy Book (8) — Silence and destroy a minion. Summon a 10/10 copy of it.
            register(111945, "VAC_464t7", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    var proto = m.Card;
                    m.Silence();
                    m.Destroy();
                    var copy = Summon(g, c, proto, s);
                    if (copy != null) { copy.AttackDamage = 10; copy.BaseHealth = 10; copy.Damage = 0; }
                });
            });
            // [VAC_464t8] Crusty the Crustacean (3) — Battlecry: Destroy a minion. Gain its Attack and Health.
            register(111946, "VAC_464t8", card =>
            {
                BattlecryMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion victim || s is not Minion me || victim == me) return;
                    int atk = Math.Max(0, victim.AttackDamage), hp = Math.Max(0, victim.Health);
                    victim.Destroy();
                    me.AttackDamage += atk;
                    me.BaseHealth += hp;
                });
            });
            // [VAC_464t9] Looming Presence (3) — Draw 2 cards. Gain 4 Armor.
            register(111947, "VAC_464t9", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new DrawTask(2), new ArmorTask(4))
            });
            // [VAC_464t10] Spyglass (1) — Put a copy of a random card in your opponent's hand into yours. It costs (3) less.
            register(111948, "VAC_464t10", card => SetPower(card, (g, c, s, t, k) =>
            {
                var enemy = Pick(g, c.Opponent.HandZone);
                if (enemy == null || c.HandZone.IsFull) return;
                var got = Generic.Copy(c, s, enemy, Zone.HAND);
                if (got != null) GiveCostLess(g, s, got, 3);
            }));
            // [VAC_464t11] Clockwork Assistant (3) — Has +1/+1 for each spell you've cast this game.
            register(111949, "VAC_464t11", card =>
            {
                card.ConsumesHistory = true;
                Func<Playable, int> spellsCast = p => p.Game.HistoryFacts.Query.Casts()
                    .Count(f => f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed);
                card.Power = new Power
                {
                    Aura = new MultiAura(
                        new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, spellsCast),
                        new AdaptiveEffect(GameTag.HEALTH, EffectOperator.ADD, spellsCast))
                };
            });
            // [VAC_464t12] Puzzle Box (3) — Transform all minions into random ones that cost (3) more.
            register(111950, "VAC_464t12", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                {
                    var into = RandomMinionOfCost(g, c, s, m.Cost + 3);
                    if (into != null) Generic.TransformBlock(m.Controller, into, m);
                }
            }));
            // [VAC_464t14] Hyperblaster (3, Weapon) — Poisonous. Your hero is Immune while attacking.
            register(111951, "VAC_464t14", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1))
            });
            // [VAC_464t15] Gnomish Army Knife (5) — Give a minion Rush, Windfury, Divine Shield, Lifesteal, Poisonous, Taunt, and Stealth.
            register(111952, "VAC_464t15", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    m[GameTag.RUSH] = 1; m.HasWindfury = true; m.HasDivineShield = true;
                    m[GameTag.LIFESTEAL] = 1; m[GameTag.POISONOUS] = 1; m.HasTaunt = true; m.HasStealth = true;
                });
            });
            // [VAC_464t16] Wand of Disintegration (5) — Silence and destroy all enemy minions.
            register(111953, "VAC_464t16", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.Opponent.BoardZone.Interactable.ToArray()) { m.Silence(); m.Destroy(); }
            }));
            // [VAC_464t17] Staff of Scales (5) — Summon three 1/1 Snakes with Rush, Poisonous and Reborn.
            register(111954, "VAC_464t17", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                {
                    var m = Summon(g, c, Cards.FromId("EX1_554t"), s);
                    if (m != null) { m[GameTag.RUSH] = 1; m[GameTag.POISONOUS] = 1; m[GameTag.REBORN] = 1; }
                }
            }));
            // [VAC_464t18] Canopic Jars (3) — Give your minions "Deathrattle: Summon a random Legendary minion."
            register(111955, "VAC_464t18", card => SetPower(card, (g, c, s, t, k) =>
            {
                foreach (var m in c.BoardZone.Interactable.ToArray())
                    Buff(g, s, m, "ULD_180e");
            }));
            // [VAC_464t19] Ancient Reflections (4) — Choose a minion. Fill your board with 1/1 copies of it.
            register(111956, "VAC_464t19", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    while (!c.BoardZone.IsFull)
                    {
                        var copy = Generic.Copy(c, s, m, Zone.PLAY) as Minion;
                        if (copy == null) break;
                        copy.AttackDamage = 1; copy.BaseHealth = 1; copy.Damage = 0;
                    }
                });
            });
            // [VAC_464t20] Banana Split (5) — Give a friendly minion +2/+2. Summon two copies of it.
            register(111957, "VAC_464t20", card =>
            {
                TargetFriendlyMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    m.AttackDamage += 2; m.BaseHealth += 2;
                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                        Generic.Copy(c, s, m, Zone.PLAY);
                });
            });
            // [VAC_464t21] Dr. Boom's Boombox (4) — Summon 7 'Boom Bots'.
            register(111958, "VAC_464t21", card => card.Power = new Power { PowerTask = new SummonTask("GVG_110t", 7) });
            // [VAC_464t22] Wax Rager (3) — Deathrattle: Resummon this minion.
            register(111959, "VAC_464t22", card => card.Power = new Power { DeathrattleTask = new SummonTask("VAC_464t22") });
            // [VAC_464t23] Embers of Ragnaros (10) — Shoot three fireballs at random enemies that deal $8 damage each.
            register(111960, "VAC_464t23", card => SetPower(card, (g, c, s, t, k) =>
            {
                int dmg = SpellDamageRules.Amount((IPlayable)s, 8);
                for (int i = 0; i < 3; i++)
                {
                    var enemies = LivingEnemies(c);
                    if (enemies.Count == 0) break;
                    new DamageTask(dmg, EntityType.TARGET, false).Process(g, c, s, Pick(g, enemies), k);
                    g.DeathProcessingAndAuraUpdate();
                }
            }));
            // [VAC_464t24] Book of the Dead (14) — Deal $7 damage to all enemies. Costs (1) less for each minion that's died this game.
            register(111961, "VAC_464t24", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Deaths().Count()),
                    PowerTask = new DamageTask(7, EntityType.ENEMIES, true)
                };
            });
            // [VAC_464t25] Annoy-o Horn (8) — Fill your board with annoying minions.
            register(111963, "VAC_464t25", card => SetPower(card, (g, c, s, t, k) =>
            {
                var annoying = new[] { "GVG_085", "BOT_911", "BOT_218" };
                while (!c.BoardZone.IsFull)
                {
                    var id = Pick(g, annoying);
                    if (Summon(g, c, Cards.FromId(id), s) == null) break;
                }
            }));
            // [VAC_464t26] Grimmer Patron (3) — At the end of your turn, summon a copy of this minion.
            register(111964, "VAC_464t26", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && me.Zone == c.BoardZone && !c.BoardZone.IsFull)
                            Generic.Copy(c, s, me, Zone.PLAY, zonePosition: me.ZonePosition + 1);
                    })
                }
            });
            // [VAC_464t27] Beastly Beauty (3) — Rush. After this attacks a minion and survives, transform this into an 8/8.
            register(111965, "VAC_464t27", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && t is Minion && me.Zone == c.BoardZone && !me.IsDead && !me.ToBeDestroyed)
                            Generic.TransformBlock(c, Cards.FromId("VAC_464t27t"), me);
                    })
                }
            });
            register(116260, "VAC_464t27t");
            // [VAC_464t28] Vampiric Fangs (3) — Destroy a minion. Restore its Health to your hero.
            register(111966, "VAC_464t28", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    int hp = Math.Max(0, m.Health);
                    m.Destroy();
                    if (hp > 0) new HealTask(hp, EntityType.HERO).Process(g, c, s, null, k);
                });
            });
            // [VAC_464t29] Blade of Quel'Delar (1, Weapon)
            register(113391, "VAC_464t29");
            // [VAC_464t30] Hilt of Quel'Delar (1) — Give a minion +3/+3.
            register(113392, "VAC_464t30", card =>
            {
                TargetMinion(card);
                SetPower(card, (g, c, s, t, k) => { if (t is Minion m) { m.AttackDamage += 3; m.BaseHealth += 3; } });
            });
            // [VAC_464t31] Quel'Delar (6, Weapon) — After your hero attacks, deal 4 damage to all enemies.
            register(114911, "VAC_464t31", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new DamageTask(4, EntityType.ENEMIES, false)
                }
            });
            register(114913, "VAC_464t31t", card => SetPower(card, (g, c, s, t, k) => TryForgeQuelDelar(g, c, s)));
        }
    }
}
