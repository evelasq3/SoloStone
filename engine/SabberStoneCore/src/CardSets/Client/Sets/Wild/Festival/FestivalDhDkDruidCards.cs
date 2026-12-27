using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.Wild.Festival.FestivalHelpers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Festival
{
    internal static class FestivalDhDkDruidCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbf, string id, Action<Card> cfg = null) => Register(register, dbf, id, cfg);

            // =========================== DEMON HUNTER (12) ===========================

            // ETC_026 Guitar Soloist (5, 4/3): Battlecry: If you control no other minions, draw a spell, a minion, and a weapon.
            R(87639, "ETC_026", card =>
            {
                card.PoweredUpWhen(SoloistHandReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (!Soloist(c, s)) return;
                    DrawWhere(g, c, p => p is Spell);
                    DrawWhere(g, c, p => p is Minion);
                    DrawWhere(g, c, p => p is Weapon);
                });
            });

            // ETC_200 Rush the Stage (3): Draw two Rush minions. They cost (1) less.
            R(97003, "ETC_200", card => SetPower(card, (g, c, s, t, k) =>
            {
                for (int i = 0; i < 2; i++)
                    if (DrawWhere(g, c, p => p is Minion && p.Card[GameTag.RUSH] > 0) is IPlayable drawn)
                        Buff(g, s, drawn, "ETC_200e");
            }));
            R(97004, "ETC_200e", card => Enchant(card, Effects.ReduceCost(1)));

            // ETC_394 Taste of Chaos (1): Deal $2 damage to a minion. Finale: Discover a Fel spell.
            R(96946, "ETC_394", card =>
            {
                Target(card);
                card.PoweredUpWhen(FinaleRules.IsReady);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ETC_394/v1",
                        new DamageTask(2, EntityType.TARGET, true),
                        DiscoverOf(FelSpellOffersIfFinale),
                        new CustomTask((g, c, s, t, k) => DeliverPickedToHand(c, k)))
                };
            });

            // ETC_398 Eye of Shadow (2, 2/3 Demon): Your hero has Lifesteal.
            R(96997, "ETC_398", card => card.Power = new Power { Aura = new Aura(AuraType.HERO, Effects.Lifesteal) });

            // ETC_399 Halveria Darkraven (4, 4/3): Rush. After a friendly Rush minion attacks, give your minions +1 Attack.
            R(96999, "ETC_399", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRush),
                    SingleTask = new CustomTask((g, c, s, t, k) => BuffAll(g, s, c.BoardZone.Interactable.Where(Alive), "ETC_399e"))
                }
            });
            R(97001, "ETC_399e", card => Enchant(card, Effects.Attack_N(1)));

            // ETC_400 Instrument Smasher (4, 3/6): Whenever your weapon is destroyed, equip a random Demon Hunter weapon.
            R(90441, "ETC_400", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Weapon && p[FestivalHandRules.ReplacedWeapon] == 0),
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Minion me || !Alive(me)) return;
                        var w = RandomPoolCard(g, c, PoolDestination.Summon, s, x => x.Type == CardType.WEAPON && CardClassRules.IsClassCard(x, CardClass.DEMONHUNTER));
                        if (w == null) return;
                        var weapon = (Weapon)Entity.FromCard(c, w, new EntityData { [GameTag.CREATOR] = s.Id });
                        weapon.Card.Power?.Aura?.Activate(weapon);
                        weapon.Card.Power?.Trigger?.Activate(weapon);
                        c.Hero.AddWeapon(weapon);
                    })
                }
            });

            // ETC_405 Glaivetar (4, 4/2 Weapon): Deathrattle: Draw @ cards. (Play Outcast cards while equipped to improve!)
            R(90532, "ETC_405", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.PLAY_CARD, TriggerSource.FRIENDLY, new SelfCondition(p => p.Card[GameTag.OUTCAST] > 0)),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int draws = Math.Max(1, Num1(s));
                    for (int i = 0; i < draws; i++) Generic.Draw(c);
                })
            });

            // ETC_410 Snakebite (2, 1/1 Naga): Rush. Battlecry: Gain +1/+1 for each minion that died this turn.
            R(90608, "ETC_410", card => SetPower(card, (g, c, s, t, k) =>
            {
                int died = c.NumFriendlyMinionsThatDiedThisTurn + c.Opponent.NumFriendlyMinionsThatDiedThisTurn;
                for (int i = 0; i < died; i++) Buff(g, s, (IPlayable)s, "ETC_410e");
            }));
            R(90609, "ETC_410e", card => Enchant(card, Effects.AttackHealth_N(1)));

            // ETC_411 SECURITY!! (2): Summon two 1/1 Illidari with Rush. Outcast: Summon one more.
            R(90612, "ETC_411", card => SetPower(card, (g, c, s, t, k) =>
            {
                int count = OutcastRules.PlayedFromEdge((IPlayable)s) ? 3 : 2;
                for (int i = 0; i < count; i++) Summon(g, c, Cards.FromId("BT_036t"), s);
            }));

            // ETC_413 Going Down Swinging (4): Give your hero +2 Attack and Immune this turn, then attack each enemy minion.
            R(90615, "ETC_413", card => SetPower(card, (g, c, s, t, k) =>
            {
                Buff(g, s, c.Hero, "ETC_413e");
                Buff(g, s, c.Hero, "ETC_413e2");
                foreach (var enemy in c.Opponent.BoardZone.Interactable.ToArray())
                {
                    if (c.Hero.IsDead || c.Hero.ToBeDestroyed) break;
                    if (!Alive(enemy)) continue;
                    ForcedAttack(c, c.Hero, enemy);
                }
            }));
            R(90623, "ETC_413e", card => OneTurn(card, Effects.Attack_N(2)));
            R(100924, "ETC_413e2", card => OneTurn(card, Effects.Immune));

            // JAM_016 Abyssal Bassist (7, 4/7 Demon): Taunt, Lifesteal. Costs (2) less for each weapon you've equipped this game.
            R(94819, "JAM_016", card =>
            {
                PayloadRules.DeclareWeaponEquipTracking(card);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 2 * FestivalHandRules.WeaponsEquippedCount(p.Controller))
                };
            });

            // JAM_018 Remixed Rhapsody (5): Deal $3 damage to all minions. Gains an extra effect in your hand that changes each turn.
            ISimpleTask rhapsodyDmg = new DamageTask(3, EntityType.ALLMINIONS, true);
            R(95856, "JAM_018", card => card.Power = new Power { PowerTask = rhapsodyDmg });
            R(95857, "JAM_018t", card => card.Power = new Power { PowerTask = ComplexTask.Create(rhapsodyDmg, new DrawTask(3)) });
            R(95860, "JAM_018t2", card => card.Power = new Power { PowerTask = ComplexTask.Create(rhapsodyDmg, rhapsodyDmg) });
            R(95861, "JAM_018t3", card => card.Power = new Power { PowerTask = ComplexTask.Create(rhapsodyDmg, new AddEnchantmentTask("JAM_018t3e", EntityType.HERO)) });
            R(98374, "JAM_018t3e", card => OneTurn(card, Effects.Attack_N(5)));
            R(95862, "JAM_018t4", card => card.Power = new Power { PowerTask = ComplexTask.Create(rhapsodyDmg, new SummonTask("JAM_018t5", SummonSide.SPELL)) });
            R(95863, "JAM_018t5");
            FestivalHandRules.RegisterRemixed("JAM_018", "JAM_018t", "JAM_018t2", "JAM_018t3", "JAM_018t4");

            // =========================== DEATH KNIGHT (9) ===========================

            // ETC_209 Hardcore Cultist (3, 2/1 Undead, 1F): Battlecry: Deal 2 damage. Finale: To all enemies.
            R(97528, "ETC_209", card =>
            {
                Target(card, anyCharacter: true, optional: true);
                card.PoweredUpWhen(FinaleRules.IsReady);
                PoweredAim.Register(card, whilePowered: false);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (FinaleRules.IsActive(s))
                    {
                        foreach (var enemy in Enemies(c))
                            enemy.TakeDamage((IPlayable)s, 2);
                    }
                    else if (t is ICharacter ch)
                    {
                        ch.TakeDamage((IPlayable)s, 2);
                    }
                });
            });

            // ETC_210 Climactic Necrotic Explosion (10, 1B/1F/1U): Lifesteal. Deal ${0} damage. Summon {1} {2}/{3} Souls. (Randomly improved by Corpses spent)
            R(97532, "ETC_210", card =>
            {
                Target(card, anyCharacter: true);
                FestivalHandRules.RegisterCorpseSpentUpgrade(card, UpgradeNecroticExplosion);
                SetPower(card, (g, c, s, t, k) =>
                {
                    int dmg = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    int souls = s[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    int atk = s[ScriptDataNum3];
                    int hp = s[ScriptDataNum4];
                    if (t is ICharacter target)
                        new DamageTask(dmg, EntityType.TARGET, true).Process(g, c, s, target, k);
                    for (int i = 0; i < souls; i++)
                        SummonWithStats(g, c, Cards.FromId("ETC_522t"), atk, hp, s);
                });
            });

            // ETC_423 Arcanite Ripper (3, 3/2 Weapon, 1B): Deathrattle: Summon a @/@ Lifesteal Undead. (Change your Health on your turn while equipped to improve!)
            R(91232, "ETC_423", card =>
            {
                FestivalHandRules.RegisterHeroHealthChangeWeapon(card, (g, c, w) =>
                {
                    if (g.CurrentPlayer == c) ImproveWeapon(w);
                });
                SetDeathrattle(card, (g, c, s, t, k) =>
                {
                    int stat = Math.Max(1, Num1(s));
                    SummonWithStats(g, c, Cards.FromId("ETC_423t"), stat, stat, s);
                });
            });
            R(91233, "ETC_423t");

            // ETC_424 Death Growl (1, 1U): Choose a minion. Spread its Deathrattle to adjacent minions.
            R(91251, "ETC_424", card =>
            {
                Target(card);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (t is not Minion m) return;
                    var neighbors = m.GetAdjacentMinions().Where(Alive).ToArray();
                    if (neighbors.Length == 0) return;
                    foreach (var adj in neighbors)
                        PayloadRules.GainDeathrattles(adj, m, "ETC_424e");
                });
            });
            R(102959, "ETC_424e", card => card.Power = new Power());

            // ETC_427 Harmonic Metal / ETC_427t Dissonant Metal (3, 1B): Give 4 random minions in hand +2/+2 / 2 random +4/+4.
            R(91412, "ETC_427", card => SetPower(card, (g, c, s, t, k) =>
                BuffAll(g, s, SampleEntities(g, c.HandZone.Where(p => p is Minion), 4), "ETC_427e")));
            R(91413, "ETC_427e", card => Enchant(card, Effects.AttackHealth_N(2)));
            R(91415, "ETC_427t", card => SetPower(card, (g, c, s, t, k) =>
                BuffAll(g, s, SampleEntities(g, c.HandZone.Where(p => p is Minion), 2), "ETC_427e2")));
            R(91416, "ETC_427e2", card => Enchant(card, Effects.AttackHealth_N(4)));
            FestivalHandRules.RegisterHarmonicPair("ETC_427", "ETC_427t");

            // ETC_428 Boneshredder (5, 5/4 Undead, 1U): Battlecry: Spend 5 Corpses to trigger and gain the Deathrattle of a random friendly minion that died this game.
            R(91493, "ETC_428", card =>
            {
                card.ConsumesHistory = true;
                PayloadRules.DeclareDeathCapture(card);
                card.PoweredUpWhen(BoneshredderReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    if (s is not Minion me || !Alive(me)) return;
                    PayloadRules.TriggerAndGainRandomDeathThisGame(me, "ETC_428e", () => CorpseRules.TrySpend(c, 5, s));
                });
            });
            R(91979, "ETC_428e", card => card.Power = new Power());

            // ETC_522 Screaming Banshee (5, 3/6 Undead, 1B): Lifesteal. After your hero gains Health, summon a Soul with that much Attack and Health.
            R(90481, "ETC_522", card =>
            {
                FestivalHandRules.RegisterHeroHealthGainMinion(card, (g, c, me, delta) =>
                    SummonWithStats(g, c, Cards.FromId("ETC_522t"), delta, delta, me));
            });
            R(90483, "ETC_522t");

            // ETC_523 Death Metal Knight (3, 3/4 Undead, 2B): Taunt. Costs Health instead of Mana if your hero was healed this turn.
            R(90484, "ETC_523", card =>
            {
                card.ConsumesHistory = true;
                card.HealthCostCondition = p => FestivalHandRules.HeroHealedThisTurn(p.Controller);
                card.PoweredUpWhen(HeroHealedReady);
            });

            // ETC_533 Mosh Pit (2, Location): Spend 3 Corpses to give a friendly minion Reborn.
            R(90648, "ETC_533", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, t) => t is Minion m && m.Controller == c && CorpseRules.Available(c) >= 3,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m && CorpseRules.TrySpend(c, 3, s))
                            m[GameTag.REBORN] = 1;
                    })
                }
            });

            // =========================== DRUID (12) ===========================

            // ETC_375 Peaceful Piper (1, 1/1): Choose One - Draw a Beast; or Discover one.
            ChooseOneOptions.Overrides["ETC_375"] = new[] { "ETC_375a", "ETC_375b" };
            R(94204, "ETC_375", card => card.Power = new Power());
            R(97387, "ETC_375a", card => SetPower(card, (g, c, s, t, k) => DrawWhere(g, c, p => p is Minion && p.Card.IsRace(Race.BEAST))));
            R(97388, "ETC_375b", card => card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.BEAST) });

            // ETC_376 Summer Flowerchild (5, 4/5): Battlecry: Draw two cards that cost (6) or more. Finale: They cost (1) less.
            R(94205, "ETC_376", card =>
            {
                card.PoweredUpWhen(FinaleRules.IsReady);
                SetPower(card, (g, c, s, t, k) =>
                {
                    bool finale = FinaleRules.IsActive(s);
                    for (int i = 0; i < 2; i++)
                        if (DrawWhere(g, c, p => p.Cost >= 6) is IPlayable drawn && finale)
                            Buff(g, s, drawn, "ETC_376e");
                });
            });
            R(98433, "ETC_376e", card => Enchant(card, Effects.ReduceCost(1)));

            // ETC_379 Harmonic Mood / ETC_379t Dissonant Mood (2): Hero +2 Atk / +4 Armor <-> +4 Atk / +2 Armor.
            R(94210, "ETC_379", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new AddEnchantmentTask("ETC_379e", EntityType.HERO), new ArmorTask(4))
            });
            R(94779, "ETC_379e", card => OneTurn(card, Effects.Attack_N(2)));
            R(94211, "ETC_379t", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new AddEnchantmentTask("ETC_379e2", EntityType.HERO), new ArmorTask(2))
            });
            R(94780, "ETC_379e2", card => OneTurn(card, Effects.Attack_N(4)));
            FestivalHandRules.RegisterHarmonicPair("ETC_379", "ETC_379t");

            // ETC_382 Free Spirit (1, 1/2 Beast): Battlecry and Deathrattle: Your Hero Power gains 1 more Armor this game.
            ISimpleTask freeSpirit = new CustomTask((g, c, s, t, k) => c[FestivalHandRules.HeroPowerExtraArmor] += 1);
            R(94218, "ETC_382", card => card.Power = new Power { PowerTask = freeSpirit, DeathrattleTask = freeSpirit });

            // ETC_384 Spread the Word (4): Draw 2 cards. Costs (1) less for each Attack your hero has.
            R(94225, "ETC_384", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.AttackDamage),
                PowerTask = new DrawTask(2)
            });

            // ETC_385 Groovy Cat (2, 2/1 Beast): Battlecry and Deathrattle: Your Hero Power gives your hero 1 more Attack this game.
            ISimpleTask groovyCat = new CustomTask((g, c, s, t, k) => c[FestivalHandRules.HeroPowerExtraAttack] += 1);
            R(94249, "ETC_385", card => card.Power = new Power { PowerTask = groovyCat, DeathrattleTask = groovyCat });

            // ETC_386 Zok Fogsnout (6, 6/6 Quilboar): Battlecry: Summon two {0}/{1} Quilboar with Taunt. (Improved by hero Attack & Armor gained this turn!)
            R(94250, "ETC_386", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, (g, c, s, t, k) =>
                {
                    int baseAtk = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    int baseHp = Math.Max(1, s[GameTag.TAG_SCRIPT_DATA_NUM_2]);
                    int armorThisTurn = g.HistoryFacts.Query.ArmorGainedAmount(c.Id, g.HistoryFacts.Query.OwnerTurnWindow(c.Id, 0));
                    int atk = baseAtk + c.Hero.AttackDamage;
                    int hp = baseHp + armorThisTurn;
                    for (int i = 0; i < 2; i++) SummonWithStats(g, c, Cards.FromId("ETC_386t"), atk, hp, s);
                });
            });
            R(97100, "ETC_386t");

            // ETC_387 Rhythm and Roots (4): Choose One (Secretly) - Summon three 5/5 Ancients in 2 turns; or 8/8 Giants in 4 turns.
            ChooseOneOptions.Overrides["ETC_387"] = new[] { "ETC_387b", "ETC_387c" };
            R(94251, "ETC_387", card => card.Power = new Power());
            R(97610, "ETC_387b", card => SetPower(card, (g, c, s, t, k) => StartRhythm(c, s, 2, 1)));
            R(97611, "ETC_387c", card => SetPower(card, (g, c, s, t, k) => StartRhythm(c, s, 4, 2)));
            R(97612, "ETC_387bt");
            R(97613, "ETC_387ct");
            R(94252, "ETC_387t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is not Spell rhythm || rhythm.Zone != c.SecretZone) return;
                        int total = rhythm[GameTag.QUEST_PROGRESS_TOTAL];
                        if (total <= 0) total = rhythm[GameTag.HIDDEN_CHOICE] == 2 ? 4 : 2;
                        int progress = rhythm[GameTag.QUEST_PROGRESS] + 1;
                        rhythm[GameTag.QUEST_PROGRESS] = progress;
                        if (progress < total) return;
                        string tokenId = rhythm[GameTag.HIDDEN_CHOICE] == 2 ? "ETC_387ct" : "ETC_387bt";
                        c.SecretZone.Remove(rhythm);
                        rhythm[GameTag.ZONE_POSITION] = 0;
                        c.GraveyardZone.Add(rhythm);
                        for (int i = 0; i < 3; i++) Summon(g, c, Cards.FromId(tokenId), rhythm);
                    })
                }
            });

            // ETC_388 Timber Tambourine (4, 2/3 Weapon): Deathrattle: Summon @ 5/5 Ancients. (Play cards that cost (5) or more while equipped to improve!)
            R(94381, "ETC_388", card => card.Power = new Power
            {
                Trigger = Improves(TriggerType.PLAY_CARD, TriggerSource.FRIENDLY, new SelfCondition(p => PlayedCost(p) >= 5)),
                DeathrattleTask = new CustomTask((g, c, s, t, k) =>
                {
                    int count = Math.Max(1, Num1(s));
                    for (int i = 0; i < count; i++) Summon(g, c, Cards.FromId("ETC_387bt"), s);
                })
            });

            // JAM_026 Popular Pixie (2, 2/3): Choose One - Refresh your Hero Power; or Your next one costs (0).
            ChooseOneOptions.Overrides["JAM_026"] = new[] { "JAM_026a", "JAM_026b" };
            R(95395, "JAM_026", card => card.Power = new Power());
            R(95400, "JAM_026a", card => SetPower(card, (g, c, s, t, k) =>
            {
                if (c.Hero.HeroPower is HeroPower hp)
                {
                    hp[GameTag.HEROPOWER_ACTIVATIONS_THIS_TURN] = 0;
                    hp.IsExhausted = false;
                }
            }));
            R(95403, "JAM_026b", card => SetPower(card, (g, c, s, t, k) =>
            {
                var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("JAM_026e"));
                CostRules.AddNextHeroPowerRule(c, setCost: 0, enchantmentId: actor.Id);
            }));
            R(95399, "JAM_026e", card => Enchant(card));

            // JAM_028 Blood Treant (5, 2/2): Costs Health instead of Mana.
            R(94798, "JAM_028", card => card.HealthCostCondition = _ => true);

            // JAM_029 Doomkin (6, 3/4): Battlecry: Take one of your opponent's empty Mana Crystals.
            R(98382, "JAM_029", card => SetPower(card, (g, c, s, t, k) =>
            {
                var op = c.Opponent;
                if (op.BaseMana <= 0) return;
                Generic.ChangeManaCrystal(op, -1, true);
                if (op.UsedMana > op.BaseMana) op.UsedMana = op.BaseMana;
                Generic.ChangeManaCrystal(c, 1, false);
            }));
        }

        private static Card[] FelSpellOffersIfFinale(Game g, Controller c, IEntity s, TaskStack k) =>
            FinaleRules.IsActive(s)
                ? DiscoverPoolOffers(g, c, s, x => x.Type == CardType.SPELL && x[SpellSchoolTag] == SchoolFel)
                : Array.Empty<Card>();

        private static void UpgradeNecroticExplosion(Game g, Controller c, IPlayable card)
        {
            bool soulsFull = card[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 7;
            GameTag chosen = g.Random.Next(soulsFull ? 3 : 4) switch
            {
                0 => GameTag.TAG_SCRIPT_DATA_NUM_1,
                1 => ScriptDataNum3,
                2 => ScriptDataNum4,
                _ => GameTag.TAG_SCRIPT_DATA_NUM_2
            };
            card[chosen] = card[chosen] + 1;
        }

        private static bool BoneshredderReady(IPlayable card) =>
            card != null && card.Zone == card.Controller.HandZone
            && CorpseRules.Available(card.Controller) >= 5
            && PayloadRules.HasDeathrattleDeathThisGame(card.Controller);

        private static void StartRhythm(Controller c, IEntity source, int turns, int hiddenChoice)
        {
            if (c.SecretZone.IsFull) return;
            var rhythm = (Spell)Entity.FromCard(c, Cards.FromId("ETC_387t"), new EntityData
            {
                [GameTag.HIDDEN_CHOICE] = hiddenChoice,
                [GameTag.QUEST_PROGRESS] = 0,
                [GameTag.QUEST_PROGRESS_TOTAL] = turns,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = turns,
                [GameTag.CREATOR] = source?.Id ?? 0
            });
            c.SecretZone.Add(rhythm);
            rhythm.Card.Power?.Trigger?.Activate(rhythm);
        }
    }
}
