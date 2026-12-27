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
using static SabberStoneCore.CardSets.Client.Sets.Wild.Alterac.AlteracCards;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Alterac
{
    /// <summary>
    /// Neutral collectibles and tokens for Fractured in Alterac Valley + Onyxia's Lair.
    /// (Kazakusan ONY_005 lives in KazakusanCards.cs.)
    /// </summary>
    internal static class AlteracNeutralCards
    {
        private static bool PoweredDrekThar(IPlayable p) => p.Controller.DeckZone.OfType<Minion>().All(m => m.Cost < p.Cost);
        private static bool PoweredHoldingFrost(IPlayable p) => p.Controller.HandZone.Any(IsFrostSpell);
        private static bool PoweredTowerSergeant(IPlayable p) => p.Controller.BoardZone.Interactable.Count(m => m.Id != p.Id) >= 2;
        private static bool PoweredBunkerSergeant(IPlayable p) => p.Controller.Opponent.BoardZone.Interactable.Count() >= 2;
        private static bool PoweredStormpikeMarshal(IPlayable p) => p.Game.CurrentPlayer == p.Controller && DamageTakenOnOpponentLastTurn(p.Game, p.Controller) >= 5;
        private static bool PoweredLokholar(IPlayable p) => p.Controller.Hero.Health <= 15;
        private static bool PoweredVanndar(IPlayable p) => p.Controller.DeckZone.OfType<Minion>().All(m => m.Cost > p.Cost);
        private static bool PoweredHoldingDragon(IPlayable p) => p.Controller.HandZone.Any(x => x.Id != p.Id && x.Card.IsRace(Race.DRAGON));

        private static void HkGnomePrivate(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, s, "AV_121e");
        private static void HkCorporal(Game g, Controller c, IPlayable s, ICharacter t)
        {
            foreach (var m in FriendlyMinions(c))
                if (m.Id != s.Id && !m.IsDead) m.HasDivineShield = true;
        }
        private static void HkSneakyScout(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, c, "AV_123e");
        private static void HkDirewolfCommander(Game g, Controller c, IPlayable s, ICharacter t) => SummonCard(g, c, "AV_211t", s, PositionOf(s) + 1);
        private static void HkKnightCaptain(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, s, "AV_131e");
        private static void HkTrollCenturion(Game g, Controller c, IPlayable s, ICharacter t) => DamageCharacter(s, c.Opponent.Hero, 8);
        private static void HkFranticHippogryph(Game g, Controller c, IPlayable s, ICharacter t) { if (s is Minion m) m.HasWindfury = true; }
        private static void HkDrawCard(Game g, Controller c, IPlayable s, ICharacter t) => Generic.Draw(c);
        private static void FrenzyDrawCard(Game g, Controller c, Minion m, int dealt) => Generic.Draw(c);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // AV_100 Drek'Thar — Battlecry: If this costs more than every minion in your deck, summon one of those minions.
            Register(register, 66875, "AV_100", card =>
            {
                card.PoweredUpWhen(PoweredDrekThar);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var played = (IPlayable)s;
                        int cost = played[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] > 0 || played.Cost == 0
                            ? played.Cost : played.Cost;
                        var minions = c.DeckZone.OfType<Minion>().ToArray();
                        if (minions.Length > 0 && minions.All(m => m.Cost < cost))
                            SummonFromDeck(g, c, s, _ => true);
                    })
                };
            });

            // AV_101 Herald of Lokholar — Battlecry: Draw a Frost spell.
            Register(register, 66880, "AV_101", card =>
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DrawWhere(g, c, IsFrostSpell)) });

            // AV_102 Popsicooler — Deathrattle: Freeze two random enemy minions.
            Register(register, 66887, "AV_102", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                        FreezeAll(g, PickDistinct(g, EnemyMinions(c), 2), s))
                });

            // AV_112 Snowblind Harpy — Battlecry: If you're holding a Frost spell, gain 5 Armor.
            Register(register, 67352, "AV_112", card =>
            {
                card.PoweredUpWhen(PoweredHoldingFrost);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.HandZone.Any(IsFrostSpell))
                            c.Hero.GainArmor((IPlayable)s, 5);
                    })
                };
            });

            // AV_121 Gnome Private — Honorable Kill: Gain +2 Attack.
            Register(register, 70219, "AV_121", card =>
                SetHonorableKill(card, HkGnomePrivate));
            Enchant(register, 71423, "AV_121e", Effects.Attack_N(2));

            // AV_122 Corporal — Honorable Kill: Give your other minions Divine Shield.
            Register(register, 70220, "AV_122", card =>
                SetHonorableKill(card, HkCorporal));

            // AV_123 Sneaky Scout — Stealth. Honorable Kill: Your next Hero Power costs (0).
            Register(register, 70221, "AV_123", card =>
                SetHonorableKill(card, HkSneakyScout));
            Register(register, 70222, "AV_123e", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e)
                            CostRules.AddNextHeroPowerRule(c, setCost: 0, enchantmentId: e.Id);
                    }),
                    Trigger = new Trigger(TriggerType.INSPIRE)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                });

            // AV_124 Direwolf Commander — Honorable Kill: Summon a 2/2 Wolf with Stealth.
            Register(register, 70223, "AV_124", card =>
                SetHonorableKill(card, HkDirewolfCommander));

            // AV_125 Tower Sergeant — Battlecry: If you control at least 2 other minions, gain +2/+2.
            Register(register, 70225, "AV_125", card =>
            {
                card.PoweredUpWhen(PoweredTowerSergeant);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (FriendlyMinions(c).Count(m => m.Id != s.Id) >= 2)
                            GiveEnchant(g, s, s, "AV_125e");
                    })
                };
            });
            Enchant(register, 80081, "AV_125e", Effects.AttackHealth_N(2));

            // AV_126 Bunker Sergeant — Battlecry: If your opponent has 2 or more minions, deal 1 damage to all enemy minions.
            Register(register, 70226, "AV_126", card =>
            {
                card.PoweredUpWhen(PoweredBunkerSergeant);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = EnemyMinions(c);
                        if (enemies.Length < 2) return;
                        foreach (var m in enemies)
                            DamageCharacter((IPlayable)s, m, 1);
                    })
                };
            });

            // AV_127 Ice Revenant — Whenever you cast a Frost spell, gain +2/+2.
            Register(register, 70227, "AV_127", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(IsFrostSpell),
                        SingleTask = new AddEnchantmentTask("AV_127e", EntityType.SOURCE)
                    }
                });
            Enchant(register, 70229, "AV_127e", Effects.AttackHealth_N(2));

            // AV_128 Frozen Mammoth — Frozen until you cast a Fire spell.
            Register(register, 70228, "AV_128", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ZONE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Zone?.Type == Zone.PLAY
                            && p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_128e") != true),
                        SingleTask = new AddEnchantmentTask("AV_128e", EntityType.SOURCE)
                    }
                });
            Register(register, 72999, "AV_128e", card =>
            {
                CombatRules.DeclareFreezeLockEnchantment(card);
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(GameTag.FROZEN, EffectOperator.SET, 1)),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        FastExecution = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e) || !(e.Target is Minion m)) return;
                            var cast = (t as IPlayable) ?? (g.CurrentEventData?.EventSource as IPlayable);
                            if (cast == null || !IsFireSpell(cast)) return;
                            e.Remove();
                            m.IsFrozen = false;
                        })
                    }
                };
            });

            // AV_129 Blood Guard — Whenever this minion takes damage, give your minions +1 Attack.
            Register(register, 70231, "AV_129", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) => GiveAll(g, s, FriendlyMinions(c), "AV_129e"))
                    }
                });
            Enchant(register, 74939, "AV_129e", Effects.Attack_N(1));

            // AV_130 Legionnaire — Deathrattle: Give all minions in your hand +2/+2.
            Register(register, 70232, "AV_130", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                        GiveAll(g, s, c.HandZone.OfType<Minion>(), "AV_130e"))
                });
            Enchant(register, 70233, "AV_130e", Effects.AttackHealth_N(2));

            // AV_131 Knight-Captain — Battlecry: Deal 3 damage. Honorable Kill: Gain +3/+3.
            Register(register, 70234, "AV_131", card =>
            {
                BattlecryAny(card, new DamageTask(3, EntityType.TARGET));
                SetHonorableKill(card, HkKnightCaptain);
            });
            Enchant(register, 74919, "AV_131e", Effects.AttackHealth_N(3));

            // AV_132 Troll Centurion — Rush. Honorable Kill: Deal 8 damage to the enemy hero.
            Register(register, 70235, "AV_132", card =>
                SetHonorableKill(card, HkTrollCenturion));

            // AV_133 Icehoof Protector — Taunt. Freeze any character damaged by this minion.
            Register(register, 70236, "AV_133", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is ICharacter hit && !hit.IsDead)
                                FreezeTarget(g, hit, s);
                        })
                    }
                });

            // AV_134 Frostwolf Warmaster — Costs (1) less for each card you've played this turn.
            Register(register, 70238, "AV_134", card =>
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) });

            // AV_135 Stormpike Marshal — Taunt. If you took 5 or more damage on your opponent's turn, this costs (1).
            Register(register, 70239, "AV_135", card =>
            {
                card.PoweredUpWhen(PoweredStormpikeMarshal);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => p.Game.CurrentPlayer == p.Controller && DamageTakenOnOpponentLastTurn(p.Game, p.Controller) >= 5))
                };
            });

            // AV_136 Kobold Taskmaster — Battlecry: Add 2 Armor Scraps to your hand that give +2 Health to a minion.
            Register(register, 70240, "AV_136", card =>
                card.Power = new Power { PowerTask = new AddCardTo("AV_136t", EntityType.HAND, 2) });
            Register(register, 71424, "AV_136t", card => TargetMinion(card, new AddEnchantmentTask("AV_136e", EntityType.TARGET)));
            Enchant(register, 73746, "AV_136e", Effects.Health_N(2));

            // AV_137 Irondeep Trogg — After your opponent casts a spell, summon another Irondeep Trogg.
            Register(register, 70241, "AV_137", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new SummonTask("AV_137", SummonSide.RIGHT)
                    }
                });

            // AV_138 Grimtotem Bounty Hunter — Battlecry: Destroy an enemy Legendary minion.
            Register(register, 70243, "AV_138", card =>
                TargetedSpell(card, new DestroyTask(EntityType.TARGET),
                    PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET, PlayReq.REQ_LEGENDARY_TARGET));

            // AV_139 Abominable Lieutenant — At the end of your turn, eat a random enemy minion and gain its stats.
            Register(register, 70244, "AV_139", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var prey = EnemyMinions(c);
                            if (prey.Length == 0 || !(s is Minion me)) return;
                            var eaten = Pick(g, prey);
                            int atk = eaten.AttackDamage;
                            int hp = eaten.Health;
                            eaten.Destroy();
                            GiveEnchant(g, me, me, "AV_139e", atk, hp);
                        })
                    }
                });
            Register(register, 70251, "AV_139e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } });

            // AV_141t Lokholar the Ice Lord — Rush, Windfury. Costs (5) less if you have 15 Health or less.
            Register(register, 70255, "AV_141t", card =>
            {
                card.PoweredUpWhen(PoweredLokholar);
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Health <= 15 ? 5 : 0) };
            });

            // AV_142t Ivus, the Forest Lord — Battlecry: Spend the rest of your Mana and gain +2/+2, Rush, Divine Shield, or Taunt at random for each.
            Register(register, 70257, "AV_142t", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion me)) return;
                        int mana = c.RemainingMana;
                        if (mana <= 0) return;
                        c.UsedMana += mana;
                        string[] gifts = { "AV_142e", "AV_142e2", "AV_142e3", "AV_142e4" };
                        for (int i = 0; i < mana; i++)
                        {
                            string gift = Pick(g, gifts);
                            switch (gift)
                            {
                                case "AV_142e": me.AttackDamage += 2; me.BaseHealth += 2; break;
                                case "AV_142e2": me.IsRush = true; break;
                                case "AV_142e3": me.HasDivineShield = true; break;
                                case "AV_142e4": me.HasTaunt = true; break;
                            }
                        }
                    })
                });

            // AV_143 Korrak the Bloodrager — Deathrattle: If this wasn't Honorably Killed, resummon Korrak.
            Register(register, 70258, "AV_143", card =>
            {
                HonorableKillRules.DeclareTracksHonorablyKilled(card);
                PayloadRules.DeclareCaptureOnCopy(card);
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s[HonorableKillRules.HonorablyKilledTag] == 0)
                            SummonCard(g, c, "AV_143", s, Math.Min(PositionOf(s), c.BoardZone.SlotCount));
                    })
                };
            });

            // AV_215 Frantic Hippogryph — Rush. Honorable Kill: Gain Windfury.
            Register(register, 67217, "AV_215", card =>
                SetHonorableKill(card, HkFranticHippogryph));

            // AV_219 Ram Commander — Battlecry: Add two 1/1 Rams with Rush to your hand.
            Register(register, 67233, "AV_219", card =>
                card.Power = new Power { PowerTask = new AddCardTo("AV_219t", EntityType.HAND, 2) });
            Register(register, 67247, "AV_219t");

            // AV_222 Spammy Arcanist — Battlecry: Deal 1 damage to all other minions. If any die, repeat this.
            Register(register, 67237, "AV_222", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int round = 0; round < 30; round++)
                        {
                            var targets = AllMinions(c).Where(m => m.Id != s.Id && !m.IsDead).ToArray();
                            if (targets.Length == 0) return;
                            foreach (var m in targets) DamageCharacter((IPlayable)s, m, 1);
                            bool died = targets.Any(m => m.IsDead || m.Health <= 0);
                            g.DeathProcessingAndAuraUpdate();
                            if (!died) return;
                        }
                    })
                });

            // AV_223 Vanndar Stormpike — Battlecry: If this costs less than every minion in your deck, reduce their Cost by (3).
            Register(register, 67239, "AV_223", card =>
            {
                card.PoweredUpWhen(PoweredVanndar);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int cost = ((IPlayable)s).Cost;
                        var minions = c.DeckZone.OfType<Minion>().ToArray();
                        if (minions.Length > 0 && minions.All(m => m.Cost > cost))
                            GiveAll(g, s, minions, "AV_223e");
                    })
                };
            });
            Enchant(register, 75852, "AV_223e", Effects.ReduceCost(3));

            // AV_238 Gankster — Stealth. After your opponent plays a minion, attack it.
            Register(register, 67375, "AV_238", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventSource is Minion played && s is Minion me)
                                ForceAttack(g, c, me, played);
                        })
                    }
                });

            // AV_256 Reflecto Engineer — Battlecry: Swap the Attack and Health of all minions in both players' hands.
            Register(register, 79979, "AV_256", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var m in c.HandZone.OfType<Minion>().Concat(c.Opponent.HandZone.OfType<Minion>()).ToArray())
                            GiveEnchant(g, s, m, "AV_256e", m.Health, m.AttackDamage);
                    })
                });
            Register(register, 79980, "AV_256e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true } });

            // AV_309 Piggyback Imp — Deathrattle: Summon a 4/1 Imp.
            Register(register, 67753, "AV_309", card =>
                card.Power = new Power { DeathrattleTask = new SummonTask("AV_309t", SummonSide.DEATHRATTLE) });
            Register(register, 70303, "AV_309t");

            // AV_401 Stormpike Quartermaster — After you cast a spell, give a random minion in your hand +1/+1.
            Register(register, 70400, "AV_401", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var minions = c.HandZone.OfType<Minion>().ToArray();
                            if (minions.Length > 0) GiveEnchant(g, s, Pick(g, minions), "AV_401e");
                        })
                    }
                });
            Enchant(register, 70403, "AV_401e", Effects.AttackHealth_N(1));

            // AV_704 Humongous Owl — Deathrattle: Deal 8 damage to a random enemy.
            Register(register, 67927, "AV_704", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = EnemyCharacters(c);
                        if (enemies.Length > 0) DamageCharacter((IPlayable)s, Pick(g, enemies), 8);
                    })
                });

            // ONY_001 Onyxian Warder — Battlecry: If you're holding a Dragon, summon two 2/1 Whelps with Rush.
            Register(register, 71226, "ONY_001", card =>
            {
                card.PoweredUpWhen(PoweredHoldingDragon);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.HandZone.Any(x => x.Card.IsRace(Race.DRAGON))) return;
                        SummonCard(g, c, "ONY_001t", s);
                        SummonCard(g, c, "ONY_001t", s);
                    })
                };
            });

            // ONY_002 Gear Grubber — Taunt. If you end your turn with any unspent Mana, reduce this card's Cost by (1).
            Register(register, 71227, "ONY_002", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (c.RemainingMana > 0) GiveEnchant(g, s, s, "ONY_002e");
                        })
                    }
                });
            Enchant(register, 74940, "ONY_002e", Effects.ReduceCost(1));

            // ONY_003 Whelp Bonker — Frenzy and Honorable Kill: Draw a card.
            Register(register, 71228, "ONY_003", card =>
            {
                FrenzyRules.Register(card, FrenzyDrawCard);
                SetHonorableKill(card, HkDrawCard);
            });

            // ONY_004 Raid Boss Onyxia — Rush. Immune while you control a Whelp. Battlecry: Summon six 2/1 Whelps with Rush.
            Register(register, 71333, "ONY_004", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 6 && !c.BoardZone.IsFull; i++)
                            SummonCard(g, c, "ONY_001t", s);
                    }),
                    Aura = new Aura(AuraType.SELF, new Effect(GameTag.IMMUNE, EffectOperator.SET, 1))
                    {
                        Condition = new SelfCondition(p => p.Controller.BoardZone.Interactable.Any(IsWhelp))
                    }
                });

            // Shared token used by AV_124, AV_211, AV_360
            Register(register, 72718, "AV_211t");
        }
    }
}
