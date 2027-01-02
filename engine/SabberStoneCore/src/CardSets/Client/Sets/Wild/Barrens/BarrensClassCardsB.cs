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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Barrens
{
    /// <summary>
    /// Forged in the Barrens + Wailing Caverns: Paladin, Priest, Rogue, Shaman, Warlock, and Warrior.
    /// </summary>
    internal static class BarrensClassCardsB
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Reg(int dbfId, string id, Action<Card> configure = null) => BarrensShared.Register(register, dbfId, id, configure);

            // ================================================================ Paladin
            // [BAR_550] Galloping Savior (1) — Secret: After your opponent plays three cards in a turn, summon a 3/4 Steed with Taunt.
            Reg(63323, "BAR_550", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p.Controller.NumCardsPlayedThisTurn == 3),
                    SingleTask = ComplexTask.Secret(new SummonTask("BAR_550t"))
                }
            });
            Reg(63324, "BAR_550t");

            // [BAR_871] Soldier's Caravan (1/3) — At the start of your turn, summon two 1/1 Silver Hand Recruits.
            Reg(63690, "BAR_871", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = ComplexTask.Repeat(new SummonTask("CS2_101t"), 2)
                }
            });

            // [BAR_873] Knight of Anointment (1/1) — Battlecry: Draw a Holy spell.
            Reg(62924, "BAR_873", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    BarrensShared.DrawMatching(g, c, p => VeteranWarmedic.IsHoly(p)))
            });

            // [BAR_875] Sword of the Fallen (1/2) — After your hero attacks, cast a Secret from your deck.
            Reg(62926, "BAR_875", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(SwordOfTheFallenTrigger)
                }
            });

            // [BAR_876] Northwatch Commander (3/4) — Battlecry: If you control a Secret, draw a minion.
            Reg(62927, "BAR_876", card =>
            {
                SecretRules.GlowsWithSecret(card);
                card.Power = new Power
                {
                    PowerTask = BarrensShared.If((g, c, s) => SecretRules.Controls(c),
                        new CustomTask((g, c, s, t, stack) => BarrensShared.DrawMatching(g, c, p => p is Minion)))
                };
            });

            // [BAR_878] Veteran Warmedic (3/5) — After you cast a Holy spell, summon a 2/2 Medic with Lifesteal.
            register(62933, "BAR_878", VeteranWarmedic.Configure);

            // [BAR_879] Cannonmaster Smythe (4/4) — Battlecry: Transform your Secrets into 3/3 Soldiers. They transform back when they die.
            Reg(62976, "BAR_879", card => card.Power = new Power { PowerTask = new CustomTask(CannonmasterSmythe) });
            Reg(62977, "BAR_879e", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask(RestoreSecretFromSoldier)
            });
            Reg(63327, "BAR_879t");

            // [BAR_881] Invigorating Sermon (4) — Give +1/+1 to all minions in your hand, deck, and battlefield.
            Reg(63079, "BAR_881", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    BarrensShared.GiveAll(g, s,
                        c.HandZone.Concat(c.DeckZone).Concat(c.BoardZone.Interactable).Where(BarrensShared.IsMinionCard),
                        "BAR_881e"))
            });
            Reg(65589, "BAR_881e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_902] Cariel Roame (4/3) — Rush, Divine Shield. Whenever this attacks, reduce the Cost of Holy spells in your hand by (1).
            Reg(62993, "BAR_902", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.GiveAll(g, s, c.HandZone.Where(p => VeteranWarmedic.IsHoly(p)), "BAR_902e"))
                }
            });
            Reg(62996, "BAR_902e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(1)));

            // [WC_032] Seedcloud Buckler (2/3) — Deathrattle: Give your minions Divine Shield.
            Reg(63099, "WC_032", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable)
                        m.HasDivineShield = true;
                })
            });

            // [WC_033] Judgment of Justice (1) — Secret: When an enemy minion attacks, set its Attack and Health to 1.
            Reg(62921, "WC_033", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventSource is Minion attacker)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WC_033e"), (IPlayable)s, attacker);
                    }))
                }
            });
            Reg(63326, "WC_033e", card => BarrensShared.ConfigureEnchant(card, Effects.SetAttackHealth(1)));

            // [WC_034] Party Up! (7) — Summon five 2/2 Adventurers with random bonus effects.
            Reg(63102, "WC_034", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 5 && !c.BoardZone.IsFull; i++)
                        BarrensShared.SummonCard(g, c, s, BarrensShared.RandomAdventurer(g));
                })
            });

            // ================================================================ Priest
            // [BAR_307] Void Flayer (3/4) — Battlecry: For each spell in your hand, deal 1 damage to a random enemy minion.
            Reg(62871, "BAR_307", card => card.Power = new Power { PowerTask = new CustomTask(VoidFlayer) });

            // [BAR_308] Power Word: Fortitude (8) — Give a minion +3/+5. Costs (1) less for each spell in your hand.
            Reg(62872, "BAR_308", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("BAR_308e", EntityType.TARGET),
                    Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count(x => x is Spell))
                };
            });
            Reg(62880, "BAR_308e", card => BarrensShared.ConfigureEnchant(card, Effects.Attack_N(3), Effects.Health_N(5)));

            // [BAR_309] Desperate Prayer (0) — Restore 5 Health to each hero.
            Reg(62873, "BAR_309", card => card.Power = new Power { PowerTask = new HealTask(5, EntityType.HEROES) });

            // [BAR_310] Lightshower Elemental (6/6) — Taunt. Deathrattle: Restore 8 Health to all friendly characters.
            register(62874, "BAR_310", LightshowerElemental.Configure);

            // [BAR_311] Devouring Plague (3) — Lifesteal. Deal $4 damage randomly split among all enemy minions.
            register(62875, "BAR_311", DevouringPlague.Configure);

            // [BAR_312] Soothsayer's Caravan (1/3) — At the start of your turn, copy a spell from your opponent's deck to your hand.
            Reg(62876, "BAR_312", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask(SoothsayersCaravanTrigger)
                }
            });

            // [BAR_313] Priest of An'she (5/5) — Taunt. Battlecry: If you've restored Health this turn, gain +3/+3.
            register(62877, "BAR_313", PriestOfAnshe.Configure);

            // [BAR_315] Serena Bloodfeather (1/1) — Battlecry: Choose an enemy minion. Steal Attack and Health from it until this has more.
            Reg(62879, "BAR_315", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SerenaBloodfeather) };
            });
            Reg(65593, "BAR_315e1", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } });
            Reg(65594, "BAR_315e2", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } });
            Reg(68228, "BAR_315e3", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } });
            Reg(68229, "BAR_315e4", card => card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } });

            // [BAR_735] Xyrella (4/4) — Battlecry: If you've restored Health this turn, deal that much damage to all enemy minions.
            Reg(63188, "BAR_735", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(RestoredThisTurn);
                card.Power = new Power { PowerTask = new CustomTask(Xyrella) };
            });

            // [WC_013] Devout Dungeoneer (2/3) — Battlecry: Draw a spell. If it's a Holy spell, reduce its Cost by (2).
            Reg(63346, "WC_013", card => card.Power = new Power { PowerTask = new CustomTask(DevoutDungeoneer) });
            Reg(65611, "WC_013e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [WC_014] Against All Odds (5) — Destroy ALL odd-Attack minions.
            Reg(63347, "WC_014", card => card.Power = new Power { PowerTask = new CustomTask(AgainstAllOdds) });

            // [WC_803] Cleric of An'she (1/2) — Battlecry: If you've restored Health this turn, Discover a spell from your deck.
            Reg(63464, "WC_803", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(RestoredThisTurn);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("barrens/WC_803/v1",
                        new DiscoverThenContinueTask(DiscoverSpellFromDeckIfHealed),
                        new CustomTask(DrawDiscoveredFromDeck))
                };
            });

            // ================================================================ Rogue
            // [BAR_316] Oil Rig Ambusher (4/4) — Battlecry: Deal 2 damage. If this entered your hand this turn, deal 4 instead.
            Reg(62887, "BAR_316", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(EnteredHandThisTurn);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(OilRigAmbusher) };
            });

            // [BAR_317] Field Contact (3/2) — After you play a Battlecry or Combo card, draw a card.
            Reg(62888, "BAR_317", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card[GameTag.BATTLECRY] > 0 || p.Card[GameTag.COMBO] > 0),
                    SingleTask = new DrawTask()
                }
            });

            // [BAR_318] Silverleaf Poison (1) — Give your weapon "After your hero attacks, draw a card."
            Reg(62889, "BAR_318", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_WEAPON_EQUIPPED, 0 } });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_318e", EntityType.WEAPON) };
            });
            Reg(62896, "BAR_318e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = new DrawTask() }
            });

            // [BAR_320] Efficient Octo-bot (1/4) — Frenzy: Reduce the Cost of cards in your hand by (1).
            Reg(62891, "BAR_320", card => FrenzyRules.Register(card, OctoBotFrenzy));
            Reg(62899, "BAR_320e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(1)));

            // [BAR_321] Paralytic Poison (1) — Give your weapon +1 Attack and "Your hero is Immune while attacking."
            Reg(62892, "BAR_321", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_WEAPON_EQUIPPED, 0 } });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_321e", EntityType.WEAPON) };
            });
            Reg(62900, "BAR_321e", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.ATK, EffectOperator.ADD, 1)),
                Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1))
            });

            // [BAR_322] Swinetusk Shank (2/2) — After you play a Poison, gain +1 Durability.
            Reg(62893, "BAR_322", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => BarrensShared.IsPoisonSpell(p.Card)),
                    SingleTask = new AddEnchantmentTask("BAR_322e", EntityType.SOURCE)
                }
            });
            Reg(62901, "BAR_322e", card => BarrensShared.ConfigureEnchant(card, new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // [BAR_323] Yoink! (1) — Discover a Hero Power and set its Cost to (0). Swap back after 2 uses.
            Reg(62894, "BAR_323", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("barrens/BAR_323/v1",
                    new DiscoverThenContinueTask(DiscoverOtherClassHeroPowers),
                    new CustomTask(YoinkFinish))
            });
            Reg(65738, "BAR_323e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetCost(0)),
                Trigger = new Trigger(TriggerType.INSPIRE)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(YoinkUseTick)
                }
            });

            // [BAR_324] Apothecary Helbrim (3/2) — Battlecry and Deathrattle: Add a random Poison to your hand.
            Reg(62895, "BAR_324", card => card.Power = new Power
            {
                PowerTask = new CustomTask(AddRandomPoison),
                DeathrattleTask = new CustomTask(AddRandomPoison)
            });

            // [BAR_552] Scabbs Cutterbutter (3/3) — Combo: The next two cards you play this turn cost (2) less.
            Reg(63517, "BAR_552", card => card.Power = new Power { ComboTask = new CustomTask(ScabbsCombo) });
            Reg(63518, "BAR_552o", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    RemoveTrigger = (TriggerType.TURN_END, null)
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(ScabbsUseTick)
                }
            });
            Reg(63519, "BAR_552e", card => BarrensShared.ConfigureEnchant(card, Effects.ReduceCost(2)));

            // [WC_015] Water Moccasin (2/5) — Stealth. Has Poisonous while you have no other minions.
            Reg(63357, "WC_015", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.SELF, new Effect(GameTag.POISONOUS, EffectOperator.ADD, 1))
                {
                    Condition = new SelfCondition(p => p.Controller.BoardZone.CountInteractable() == 1),
                    Restless = true
                }
            });

            // [WC_016] Shroud of Concealment (3) — Draw 2 minions. Any played this turn gain Stealth for 1 turn.
            Reg(63358, "WC_016", card => card.Power = new Power { PowerTask = new CustomTask(ShroudOfConcealment) });
            Reg(63698, "WC_016e", card => card.Power = new Power
            {
                Enchant = new Enchant { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerActivation = TriggerActivation.HAND_OR_PLAY,
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e && e.Target is Minion m)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WC_016e2"), m, m);
                    })
                }
            });
            Reg(71680, "WC_016e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.StealthEff),
                Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = RemoveEnchantmentTask.Task }
            });

            // [WC_017] Savory Deviate Delight (1) — Transform a minion in both players' hands into a Pirate or Stealth minion.
            Reg(63359, "WC_017", card => card.Power = new Power { PowerTask = new CustomTask(SavoryDeviateDelight) });

            // ================================================================ Shaman
            // [BAR_040] South Coast Chieftain (3/2) — Battlecry: If you control another Murloc, deal 2 damage.
            Reg(62515, "BAR_040", card =>
            {
                card.PoweredUpWhen(ControlsOtherMurloc);
                PoweredAim.Register(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(SouthCoastChieftain) };
            });

            // [BAR_041] Nofin Can Stop Us (3) — Give your minions +1/+1. Give your Murlocs an extra +1/+1.
            Reg(63069, "BAR_041", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable.ToList())
                        Generic.AddEnchantmentBlock(g, Cards.FromId(m.IsRace(Race.MURLOC) ? "BAR_041e2" : "BAR_041e"), (IPlayable)s, m);
                })
            });
            Reg(63075, "BAR_041e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));
            Reg(65327, "BAR_041e2", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(2)));

            // [BAR_043] Tinyfin's Caravan (1/3) — At the start of your turn, draw a Murloc.
            Reg(63071, "BAR_043", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.DrawMatching(g, c, p => p.Card.IsRace(Race.MURLOC)))
                }
            });

            // [BAR_045] Arid Stormer (2/5) — Battlecry: If you played an Elemental last turn, gain Rush and Windfury.
            Reg(63072, "BAR_045", card =>
            {
                card.PoweredUpWhen(ElementalLastTurn);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(SelfCondition.ElementalPlayedLastTurn,
                        new AddEnchantmentTask("BAR_045e", EntityType.SOURCE))
                };
            });
            Reg(63513, "BAR_045e", card => BarrensShared.ConfigureEnchant(card,
                new Effect(GameTag.RUSH, EffectOperator.SET, 1), Effects.Windfury));

            // [BAR_048] Bru'kan (5/4) — Nature Spell Damage +3 (wired in SpellDamageRules.Bonus).
            Reg(63074, "BAR_048", card => SpellDamageRules.DeclareMinionSchoolSpellPower(card, 4, 3));

            // [BAR_750] Earth Revenant (2/6) — Taunt. Battlecry: Deal 1 damage to all enemy minions.
            Reg(63508, "BAR_750", card => card.Power = new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS) });

            // [BAR_751] Spawnpool Forager (1/2) — Deathrattle: Summon a 1/1 Tinyfin.
            Reg(63509, "BAR_751", card => card.Power = new Power { DeathrattleTask = new SummonTask("BAR_751t") });
            Reg(63527, "BAR_751t");

            // [BAR_848] Lilypad Lurker (5/6) — Battlecry: If you played an Elemental last turn, transform an enemy minion into a 0/1 Frog with Taunt.
            Reg(63279, "BAR_848", card =>
            {
                card.PoweredUpWhen(ElementalLastTurn);
                PoweredAim.Register(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
                    { PlayReq.REQ_ENEMY_TARGET, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(SelfCondition.ElementalPlayedLastTurn,
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Minion m && m.Zone == c.Opponent.BoardZone && !m.Untouchable)
                                Generic.TransformBlock(m.Controller, Cards.FromId("hexfrog"), m);
                        }))
                };
            });

            // [BAR_860] Firemancer Flurgl (2/3) — After you play a Murloc, deal 1 damage to all enemies.
            Reg(63272, "BAR_860", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MURLOC)),
                    SingleTask = new DamageTask(1, EntityType.ENEMIES)
                }
            });

            // [WC_005] Primal Dungeoneer (2/3) — Battlecry: Draw a spell. If it's a Nature spell, also draw an Elemental.
            Reg(63331, "WC_005", card => card.Power = new Power { PowerTask = new CustomTask(PrimalDungeoneer) });

            // [WC_020] Perpetual Flame (2) — Deal $3 damage to a random enemy minion. If it dies, recast this. Overload: (1)
            Reg(63098, "WC_020", card => card.Power = new Power { PowerTask = new CustomTask(PerpetualFlame) });

            // [WC_042] Wailing Vapor (1/3) — After you play an Elemental, gain +1 Attack.
            register(63073, "WC_042", WailingVapor.Configure);

            // ================================================================ Warlock
            // [BAR_910] Grimoire of Sacrifice (1) — Destroy a friendly minion. Deal $2 damage to all enemy minions.
            Reg(63191, "BAR_910", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DestroyTask(EntityType.TARGET),
                        new DamageTask(2, EntityType.OP_MINIONS, spellDmg: true))
                };
            });

            // [BAR_911] Soul Rend (4) — Deal $5 damage to all minions. Destroy a card in your deck for each killed.
            Reg(63192, "BAR_911", card => card.Power = new Power { PowerTask = new CustomTask(SoulRend) });

            // [BAR_912] Apothecary's Caravan (1/3) — At the start of your turn, summon a 1-Cost minion from your deck.
            Reg(63193, "BAR_912", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        BarrensShared.RecruitMatching(g, c, s, p => p.Cost == 1, 1))
                }
            });

            // [BAR_913] Altar of Fire (1) — Destroy the top 3 cards of each deck.
            Reg(63211, "BAR_913", card => card.Power = new Power { PowerTask = new CustomTask(AltarOfFire) });

            // [BAR_915] Kabal Outfitter (3/3) — Battlecry and Deathrattle: Give another random friendly minion +1/+1.
            ISimpleTask outfit = new CustomTask((g, c, s, t, stack) =>
                BarrensShared.GiveAll(g, s,
                    BarrensShared.PickRandomInteractable(g, c.BoardZone.Interactable.Where(m => m.Id != s.Id), 1),
                    "BAR_915e"));
            Reg(63215, "BAR_915", card => card.Power = new Power { PowerTask = outfit, DeathrattleTask = outfit });
            Reg(63223, "BAR_915e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_916] Blood Shard Bristleback (3/3) — Lifesteal. Battlecry: If your deck contains 10 or fewer cards, deal 6 damage to a minion.
            Reg(63216, "BAR_916", card =>
            {
                card.PoweredUpWhen(TenOrFewerInDeck);
                PoweredAim.Register(card);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 },
                    { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BloodShardBristleback) };
            });

            // [BAR_917] Barrens Scavenger (6/6) — Taunt. Costs (1) while your deck has 10 or fewer cards.
            Reg(63217, "BAR_917", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone.Count <= 10 ? Math.Max(0, p.Card.Cost - 1) : 0)
            });

            // [BAR_918] Tamsin Roame (1/3) — Whenever you cast a Shadow spell that costs (1) or more, add a copy to your hand that costs (0).
            Reg(63218, "BAR_918", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == BarrensShared.SchoolShadow && BarrensShared.PlayedCostGreaterOrEqual(p, 1)),
                    SingleTask = new CustomTask(TamsinRoameTrigger)
                }
            });
            Reg(63235, "BAR_918e", card => BarrensShared.ConfigureEnchant(card, Effects.SetCost(0)));

            // [BAR_919] Neeru Fireblade (5/5) — Battlecry: If your deck is empty, open a portal that fills your board with 3/2 Imps each turn.
            Reg(63219, "BAR_919", card =>
            {
                card.PoweredUpWhen(DeckIsEmpty);
                card.Power = new Power
                {
                    PowerTask = BarrensShared.If((g, c, s) => c.DeckZone.Count == 0,
                        new SummonTask("BAR_919t"))
                };
            });
            Reg(65578, "BAR_919t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < Game.MAX_MINIONS_ON_BOARD && !c.BoardZone.IsFull; i++)
                            BarrensShared.SummonId(g, c, s, "BAR_914t3");
                    })
                }
            });

            // [WC_021] Unstable Shadow Blast (2) — Deal $6 damage to a minion. Excess damage hits your hero.
            Reg(63368, "WC_021", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m)
                            BarrensShared.DamageWithExcess((IPlayable)s, m, 6, c.Hero, spellDmg: true);
                    })
                };
            });

            // [WC_022] Final Gasp (1) — Deal $1 damage to a minion. If it dies, summon a 2/2 Adventurer with a random bonus effect.
            Reg(63369, "WC_022", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FinalGasp) };
            });

            // [WC_023] Stealer of Souls (2/6) — The first card you draw each turn costs Health instead of Mana.
            Reg(63370, "WC_023", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Controller.NumCardsDrawnThisTurn == 1),
                    SingleTask = new CustomTask(StealerOfSoulsTrigger)
                }
            });
            Reg(68233, "WC_023e", card => BarrensShared.ConfigureEnchant(card, new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1)));

            // ================================================================ Warrior
            // [BAR_334] Overlord Saurfang (5/4) — Battlecry: Resurrect 2 friendly Frenzy minions. Deal 1 damage to all other minions.
            Reg(63274, "BAR_334", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(OverlordSaurfang) };
            });

            // [BAR_840] Whirling Combatant (3/6) — Battlecry and Frenzy: Deal 1 damage to all other minions.
            Reg(63126, "BAR_840", card =>
            {
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE) };
                FrenzyRules.Register(card, WhirlingCombatantFrenzy);
            });

            // [BAR_841] Bulk Up (2) — Give a random Taunt minion in your hand +1/+1 and copy it.
            Reg(63130, "BAR_841", card => card.Power = new Power { PowerTask = new CustomTask(BulkUp) });
            Reg(63131, "BAR_841e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_843] Warsong Envoy (1/3) — Frenzy: Gain +1 Attack for each damaged character.
            Reg(63117, "BAR_843", card => FrenzyRules.Register(card, WarsongEnvoyFrenzy));

            // [BAR_844] Outrider's Axe (3/3) — After your hero attacks and kills a minion, draw a card.
            Reg(63118, "BAR_844", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion target && (target.IsDead || target.ToBeDestroyed || target.Health <= 0)),
                    SingleTask = new DrawTask()
                }
            });

            // [BAR_845] Rancor (4) — Deal $2 damage to all minions. Gain 2 Armor for each destroyed.
            Reg(63119, "BAR_845", card => card.Power = new Power { PowerTask = new CustomTask(Rancor) });

            // [BAR_846] Mor'shan Elite (4/4) — Taunt. Battlecry: If your hero attacked this turn, summon a copy of this.
            Reg(63124, "BAR_846", card =>
            {
                card.PoweredUpWhen(HeroAttackedThisTurn);
                card.Power = new Power
                {
                    PowerTask = BarrensShared.If((g, c, s) => HeroAttackedThisTurn((IPlayable)s),
                        new SummonCopyTask(EntityType.SOURCE))
                };
            });

            // [BAR_847] Rokara (2/3) — Rush. After a friendly minion attacks and survives, give it +1/+1.
            Reg(63125, "BAR_847", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && !m.IsDead && !m.ToBeDestroyed && m.Health > 0 && m.Zone == m.Controller.BoardZone),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventSource is Minion attacker
                            && attacker.Controller == c && !attacker.IsDead && !attacker.ToBeDestroyed
                            && attacker.Health > 0 && attacker.Zone == c.BoardZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_847e"), (IPlayable)s, attacker);
                    })
                }
            });
            Reg(63132, "BAR_847e", card => BarrensShared.ConfigureEnchant(card, Effects.AttackHealth_N(1)));

            // [BAR_896] Stonemaul Anchorman (4/6) — Rush. Frenzy: Draw a card.
            Reg(63701, "BAR_896", card => FrenzyRules.Register(card, StonemaulAnchormanFrenzy));
            Reg(65596, "BAR_896e", card => card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } });

            // [WC_025] Whetstone Hatchet (1/4) — After your hero attacks, give a minion in your hand +1 Attack.
            Reg(63374, "WC_025", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(WhetstoneHatchetTrigger)
                }
            });
            Reg(63378, "WC_025e", card => BarrensShared.ConfigureEnchant(card, Effects.Attack_N(1)));

            // [WC_026] Kresh, Lord of Turtling (3/9) — Frenzy: Gain 8 Armor. Deathrattle: Equip a 2/5 Turtle Spike.
            Reg(63375, "WC_026", card =>
            {
                card.Power = new Power { DeathrattleTask = new WeaponTask("WC_026t") };
                FrenzyRules.Register(card, KreshFrenzy);
            });
            Reg(63376, "WC_026t");
        }

        private static bool RestoredThisTurn(IPlayable source) =>
            source?.Controller != null && HealingRules.RestoredHealthThisTurn(source.Controller);

        private static bool EnteredHandThisTurn(IPlayable source)
        {
            if (source?.Controller == null || source.Zone != source.Controller.HandZone) return false;
            var entry = source.Game.HistoryFacts.Query.HandEntries(source.Game.HistoryFacts.Query.ThisTurn)
                .LastOrDefault(f => f.EntityId == source.Id);
            return entry != null;
        }

        private static bool ControlsOtherMurloc(IPlayable source) =>
            source?.Controller != null && source.Controller.BoardZone.AnyInteractable(m => m != source && m.IsRace(Race.MURLOC));

        private static bool ElementalLastTurn(IPlayable source) =>
            source?.Controller != null && source.Controller.NumElementalsPlayedLastTurn > 0;

        private static bool TenOrFewerInDeck(IPlayable source) =>
            source?.Controller != null && source.Controller.DeckZone.Count <= 10;

        private static bool DeckIsEmpty(IPlayable source) =>
            source?.Controller != null && source.Controller.DeckZone.Count == 0;

        private static bool HeroAttackedThisTurn(IPlayable source) =>
            source?.Controller != null && source.Controller.Hero.NumAttacksThisTurn > 0;

        private static void SwordOfTheFallenTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.SecretZone.IsFull) return;
            var secrets = c.DeckZone.OfType<Spell>()
                .Where(x => x.Card.IsSecret && !c.SecretZone.Any(z => z.Card.IsSameCardAs(x.Card)))
                .ToArray();
            if (secrets.Length == 0) return;
            var picked = secrets.Length == 1 ? secrets[0] : secrets[g.Random.Next(secrets.Length)];
            if (secrets.Length > 1) g.OnRandomHappened(true);
            Generic.RemoveFromZone(c, picked);
            c.SecretZone.Add(picked);
        }

        private static void CannonmasterSmythe(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var secret in c.SecretZone.Where(x => x.IsSecret).ToList())
            {
                if (c.BoardZone.IsFull) break;
                secret.ActivatedTrigger?.Remove();
                c.SecretZone.Remove(secret);
                var soldier = BarrensShared.SummonId(g, c, s, "BAR_879t");
                c.SetasideZone.Add(secret);
                if (soldier != null && soldier.Zone == c.BoardZone)
                {
                    PayloadRules.StoreCard(soldier, BarrensShared.SecretPayloadKey, secret.Card, PayloadPolicy.ShowOwner);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_879e"), (IPlayable)s, soldier, capturedCard: secret.Card);
                }
            }
        }

        private static void RestoreSecretFromSoldier(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            Card secretCard = null;
            if (t is Enchantment e && e.CapturedCard != null)
                secretCard = e.CapturedCard;
            else if (s is Minion m)
                secretCard = PayloadRules.Entries(m, BarrensShared.SecretPayloadKey).FirstOrDefault()?.Card;
            if (secretCard != null)
                BarrensShared.PutSecretIntoPlay(g, c, s, secretCard);
        }

        private static void VoidFlayer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int count = c.HandZone.Count(p => p is Spell);
            for (int i = 0; i < count; i++)
            {
                var picked = BarrensShared.PickRandomInteractable(g, c.Opponent.BoardZone.Interactable.Where(m => m.Health > 0), 1);
                if (picked.Count == 0) break;
                Generic.DamageCharFunc((IPlayable)s, picked[0], 1, false);
            }
        }

        private static void SoothsayersCaravanTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.Opponent.DeckZone.Where(p => p is Spell).ToArray();
            if (spells.Length == 0) return;
            var picked = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
            if (spells.Length > 1) g.OnRandomHappened(true);
            BarrensShared.AddCardToHand(c, s, picked.Card);
        }

        private static void SerenaBloodfeather(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion target) || !(s is Minion me)) return;
            int attack = 0;
            int health = 0;
            while (me.AttackDamage + attack <= target.AttackDamage - attack && target.AttackDamage - attack > 0) attack++;
            while (me.Health + health <= target.Health - health && target.Health - health > 0) health++;
            if (attack > 0)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e1"), me, me, attack);
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e3"), me, target, -attack);
            }
            if (health > 0)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e2"), me, me, health);
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e4"), me, target, -health);
                if (target.Health <= 0) target.ToBeDestroyed = true;
            }
        }

        private static void Xyrella(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int healed = HealingRules.RestoredHealthAmountThisTurn(c);
            if (healed <= 0) return;
            BarrensShared.DamageWave((IPlayable)s, c.Opponent.BoardZone.Interactable, healed, false);
        }

        private static void DevoutDungeoneer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = BarrensShared.DrawMatching(g, c, p => p is Spell);
            if (drawn != null && VeteranWarmedic.IsHoly(drawn))
                Generic.AddEnchantmentBlock(g, Cards.FromId("WC_013e"), (IPlayable)s, drawn);
        }

        private static void AgainstAllOdds(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                         .Where(x => Math.Abs(x.AttackDamage) % 2 == 1).ToList())
                m.Destroy();
        }

        private static Card[] DiscoverSpellFromDeckIfHealed(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (!HealingRules.RestoredHealthThisTurn(c)) return Array.Empty<Card>();
            var spells = c.DeckZone.Where(p => p is Spell)
                .GroupBy(p => p.Card.Identity)
                .Select(grp => grp.First().Card)
                .ToList();
            return BarrensShared.PickDistinct(g, spells, 3);
        }

        private static void DrawDiscoveredFromDeck(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.FirstOrDefault();
            stack.Playables.Clear();
            if (chosen == null) return;
            var inDeck = c.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
            if (inDeck != null)
                Generic.Draw(c, inDeck);
        }

        private static void OilRigAmbusher(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is ICharacter target)) return;
            var entry = g.HistoryFacts.Query.HandEntries(g.HistoryFacts.Query.ThisTurn)
                .LastOrDefault(f => f.EntityId == s.Id);
            int dmg = entry != null ? 4 : 2;
            Generic.DamageCharFunc((IPlayable)s, target, dmg, false);
        }

        private static void OctoBotFrenzy(Game g, Controller c, Minion me, int dealt) =>
            BarrensShared.GiveAll(g, me, c.HandZone, "BAR_320e");

        private static Card[] DiscoverOtherClassHeroPowers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = Cards.HeroCards()
                .Where(h => h.Collectible && h.Class != CardClass.INVALID && h.Class != CardClass.NEUTRAL && h.Class != c.HeroClass)
                .GroupBy(h => h.Class)
                .Select(grp => grp.First())
                .Select(h => h[GameTag.HERO_POWER] > 0 ? Cards.FromAssetId(h[GameTag.HERO_POWER]) : null)
                .Where(hp => hp != null && hp.Implemented)
                .GroupBy(hp => hp.Id)
                .Select(grp => grp.First())
                .ToList();
            return BarrensShared.PickDistinct(g, pool, 3);
        }

        private static void YoinkFinish(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.FirstOrDefault();
            stack.Playables.Clear();
            if (chosen == null || c.Hero.HeroPower == null) return;
            Card originalHp = c.Hero.HeroPower.Card;
            new ReplaceHeroPower(chosen.Card).Process(g, c, s, null);
            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_323e"), (IPlayable)s, c.Hero.HeroPower, 0, capturedCard: originalHp);
        }

        private static void YoinkUseTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment e)) return;
            int uses = e[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            e[GameTag.TAG_SCRIPT_DATA_NUM_1] = uses;
            if (uses < 2 || e.CapturedCard == null) return;
            Card original = e.CapturedCard;
            e.Remove();
            new ReplaceHeroPower(original).Process(g, c, s, null);
        }

        private static void AddRandomPoison(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            BarrensShared.AddCardToHand(c, s, BarrensShared.RandomPoisonSpell(g));

        private static void ScabbsCombo(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack) =>
            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_552o"), (IPlayable)s, c, 0);

        private static void ScabbsUseTick(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment e)) return;
            int used = e[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            e[GameTag.TAG_SCRIPT_DATA_NUM_1] = used;
            if (used >= 2) RemoveEnchantmentTask.Task.Process(g, c, s, null);
        }

        private static void ShroudOfConcealment(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                var drawn = BarrensShared.DrawMatching(g, c, p => p is Minion);
                if (drawn != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("WC_016e"), (IPlayable)s, drawn);
            }
        }

        private static void SavoryDeviateDelight(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var p in new[] { c, c.Opponent })
            {
                var minions = p.HandZone.OfType<Minion>().ToArray();
                if (minions.Length == 0) continue;
                var picked = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                if (minions.Length > 1) g.OnRandomHappened(true);
                var filter = OfflinePoolFilter.Union(
                    OfflinePoolFilter.Random(type: CardType.MINION, race: Race.PIRATE, scope: PoolScope.Wild),
                    OfflinePoolFilter.Random(type: CardType.MINION, keyword: GameTag.STEALTH, scope: PoolScope.Wild));
                var into = BarrensShared.RandomPoolCard(g, p, s, filter, PoolDestination.Hand);
                if (into != null)
                    Generic.ChangeEntityBlock(p, picked, into, true);
            }
        }

        private static void SouthCoastChieftain(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is ICharacter target && ControlsOtherMurloc((IPlayable)s))
                Generic.DamageCharFunc((IPlayable)s, target, 2, false);
        }

        private static void PrimalDungeoneer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var drawn = BarrensShared.DrawMatching(g, c, p => p is Spell);
            if (drawn is Spell && drawn.Card[GameTag.SPELL_SCHOOL] == BarrensShared.SchoolNature)
                BarrensShared.DrawMatching(g, c, p => p.Card.IsRace(Race.ELEMENTAL));
        }

        private static void PerpetualFlame(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 30) return;
            var picked = BarrensShared.PickRandomInteractable(g,
                c.Opponent.BoardZone.Interactable.Where(m => m.Health > 0 && !m.ToBeDestroyed), 1);
            if (picked.Count == 0) return;
            var m = picked[0];
            Generic.DamageCharFunc((IPlayable)s, m, 3, true);
            if (m.Health > 0 && !m.ToBeDestroyed) return;
            g.DeathProcessingAndAuraUpdate();
            if (!c.Opponent.BoardZone.AnyInteractable(x => x.Health > 0 && !x.ToBeDestroyed)) return;
            var recast = (Spell)Entity.FromCard(c, Cards.FromId("WC_020"), new EntityData
            {
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            recast[GameTag.TAG_SCRIPT_DATA_NUM_1] = s[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            Generic.CastAutomaticSpell(c, g, recast, null, 0);
        }

        private static void SoulRend(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var all = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToList();
            int killed = BarrensShared.DamageWaveCountKilled((IPlayable)s, all, 5, true);
            for (int i = 0; i < killed && c.DeckZone.Count > 0; i++)
                BurnTopCard(c, s);
        }

        private static void AltarOfFire(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var p in new[] { c, c.Opponent })
                for (int i = 0; i < 3 && p.DeckZone.Count > 0; i++)
                    BurnTopCard(p, s);
        }

        private static void BurnTopCard(Controller owner, IEntity source)
        {
            var top = owner.DeckZone.TopCard;
            if (top == null) return;
            Generic.RemoveFromZone(owner, top);
            owner.GraveyardZone.Add(top);
        }

        private static void BloodShardBristleback(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion m && c.DeckZone.Count <= 10)
                Generic.DamageCharFunc((IPlayable)s, m, 6, false);
        }

        private static void TamsinRoameTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable cast = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (cast == null || c.HandZone.IsFull) return;
            var copy = BarrensShared.AddCardToHand(c, s, cast.Card);
            if (copy != null && copy.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_918e"), (IPlayable)s, copy);
        }

        private static void FinalGasp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion m)) return;
            Generic.DamageCharFunc((IPlayable)s, m, 1, true);
            if (m.Health <= 0 || m.ToBeDestroyed)
            {
                g.DeathProcessingAndAuraUpdate();
                BarrensShared.SummonCard(g, c, s, BarrensShared.RandomAdventurer(g));
            }
        }

        private static void StealerOfSoulsTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            IPlayable drawn = t ?? g.CurrentEventData?.EventSource as IPlayable;
            if (drawn is Playable playable && drawn.Zone == c.HandZone)
            {
                var enchant = Enchantment.GetInstance(c, (IPlayable)s, drawn, Cards.FromId("WC_023e"));
                CostRules.AddPaymentOverride(playable, SabberStoneCore.Model.Costs.CostPaymentKind.Health, enchantmentId: enchant.Id);
            }
        }

        private static void OverlordSaurfang(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var dead = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(d => BarrensShared.IsFrenzyMinion(d.Definition.ReadDefinition()))
                .Select(d => d.Definition.ReadDefinition())
                .ToList();
            for (int i = 0; i < 2 && dead.Count > 0 && !c.BoardZone.IsFull; i++)
            {
                int idx = dead.Count == 1 ? 0 : g.Random.Next(dead.Count);
                if (dead.Count > 1) g.OnRandomHappened(true);
                BarrensShared.SummonCard(g, c, s, dead[idx]);
                dead.RemoveAt(idx);
            }
            BarrensShared.DamageWave((IPlayable)s,
                c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(x => x.Id != s.Id),
                1, false);
        }

        private static void WhirlingCombatantFrenzy(Game g, Controller c, Minion me, int dealt) =>
            BarrensShared.DamageWave(me,
                c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(x => x.Id != me.Id),
                1, false);

        private static void BulkUp(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var taunts = c.HandZone.Where(p => BarrensShared.IsMinionCard(p) && p.Card[GameTag.TAUNT] > 0).ToArray();
            if (taunts.Length == 0) return;
            var picked = taunts.Length == 1 ? taunts[0] : taunts[g.Random.Next(taunts.Length)];
            if (taunts.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_841e"), (IPlayable)s, picked);
            if (!c.HandZone.IsFull)
                new CopyTask(EntityType.TARGET, Zone.HAND).Process(g, c, s, picked);
        }

        private static void WarsongEnvoyFrenzy(Game g, Controller c, Minion me, int dealt)
        {
            int damaged = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Count(m => m.Damage > 0 && m.Health > 0)
                + (c.Hero.Damage > 0 ? 1 : 0)
                + (c.Opponent.Hero.Damage > 0 ? 1 : 0);
            if (damaged > 0)
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_896e"), me, me, damaged);
        }

        private static void Rancor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var all = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToList();
            int killed = BarrensShared.DamageWaveCountKilled((IPlayable)s, all, 2, true);
            if (killed > 0)
                c.Hero.GainArmor((IPlayable)s, killed * 2);
        }

        private static void StonemaulAnchormanFrenzy(Game g, Controller c, Minion me, int dealt) =>
            Generic.Draw(c);

        private static void WhetstoneHatchetTrigger(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.HandZone.Where(BarrensShared.IsMinionCard).ToArray();
            if (minions.Length == 0) return;
            var picked = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
            if (minions.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("WC_025e"), (IPlayable)s, picked);
        }

        private static void KreshFrenzy(Game g, Controller c, Minion me, int dealt) =>
            c.Hero.GainArmor(me, 8);
    }
}
