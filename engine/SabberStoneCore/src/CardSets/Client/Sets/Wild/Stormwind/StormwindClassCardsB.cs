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
    internal static class StormwindClassCardsB
    {
        private static readonly string[] DisguiseHeroIds =
        {
            "HERO_01", "HERO_02", "HERO_04", "HERO_05", "HERO_06",
            "HERO_07", "HERO_08", "HERO_09", "HERO_10",
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ApplyPriest(register);
            ApplyRogue(register);
            ApplyShaman(register);
            ApplyWarlock(register);
            ApplyWarrior(register);
        }

        // ================================================================ PRIEST (7)
        private static void ApplyPriest(Action<int, string, Action<Card>> register)
        {
            // Defias Leper (DED_513) — Battlecry: If you're holding a Shadow spell, deal 2 damage.
            Reg(register, 65677, "DED_513", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_IF_AVAILABLE));
                card.PoweredUpWhen(HoldingShadowSpell);
                PoweredAim.Register(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is ICharacter target && c.HandZone.Any(x => IsSchool(x, SchoolShadow)))
                            Generic.DamageCharFunc((IPlayable)s, target, 2, false);
                    })
                };
            });

            // Copycat (DED_514) — Battlecry: Add a copy of the next card your opponent plays to your hand.
            Reg(register, 65678, "DED_514", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("DED_514e", EntityType.CONTROLLER) });
            Reg(register, 66341, "DED_514e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable played = t ?? g.CurrentEventData?.EventSource as IPlayable;
                            if (played != null) AddToHand(c, played.Card, s.Id);
                            RemoveEnchantmentTask.Task.Process(g, c, s, null);
                        })
                    }
                };
            });

            // Shadowcloth Needle (SW_012) — After you cast a Shadow spell, deal 1 damage to all enemies. Lose 1 Durability.
            Reg(register, 63732, "SW_012", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsSchool(p, SchoolShadow)),
                        SingleTask = ComplexTask.Create(
                            new DamageTask(1, EntityType.ENEMIES),
                            new CustomTask((g, c, s, t, stack) => LoseDurability(s)))
                    }
                };
            });

            // Call of the Grave (SW_440) — Discover a Deathrattle minion. If you have enough Mana to play it, trigger its Deathrattle.
            Reg(register, 64390, "SW_440", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/SW_440/v1",
                        new DiscoverThenContinueTask(CallOfTheGraveOffers),
                        new CustomTask(CallOfTheGraveResolve))
                };
            });

            // Twilight Deceptor (SW_444) — Battlecry: If any hero took damage this turn, draw a Shadow spell.
            Reg(register, 64419, "SW_444", card =>
            {
                card.PoweredUpWhen(AnyHeroDamagedThisTurn);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (HeroTookDamageThisTurn(g, c) || HeroTookDamageThisTurn(g, c.Opponent))
                            DrawMatching(g, c, p => IsSchool(p, SchoolShadow));
                    })
                };
            });

            // Psyfiend (SW_445) — After you cast a Shadow spell, deal 2 damage to each hero.
            Reg(register, 64425, "SW_445", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsSchool(p, SchoolShadow)),
                        SingleTask = new DamageTask(2, EntityType.HEROES)
                    }
                };
            });

            // Voidtouched Attendant (SW_446) — Both heroes take one extra damage from all sources.
            Reg(register, 64429, "SW_446", card => CombatRules.DeclareHeroExtraDamage(card, 1));
            Reg(register, 70898, "SW_446e");
        }

        private static bool HoldingShadowSpell(IPlayable p) => p.Controller.HandZone.Any(x => IsSchool(x, SchoolShadow));
        private static bool FriendlyHeroDamagedThisTurn(IPlayable p) => HeroTookDamageThisTurn(p.Game, p.Controller);
        private static bool AnyHeroDamagedThisTurn(IPlayable p) => HeroTookDamageThisTurn(p.Game, p.Controller) || HeroTookDamageThisTurn(p.Game, p.Controller.Opponent);
        private static bool HandIsFull(IPlayable p) => p.Controller.HandZone.IsFull;
        private static bool ControlsPirate(IPlayable p) => p.Controller.BoardZone.AnyInteractable(IsPirate);

        private static Card[] CallOfTheGraveOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && IsDeathrattleMinion(x)), 3);
        }

        private static void CallOfTheGraveResolve(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null) return;
            var added = AddToHand(c, chosen.Card, s.Id);
            if (added != null && c.RemainingMana >= added.Cost)
                TriggerDeathrattleOf(g, c, added);
        }

        // ================================================================ ROGUE (10)
        private static void ApplyRogue(Action<int, string, Action<Card>> register)
        {
            // Parrrley (DED_005) — Swap this for a card in your opponent's deck.
            Reg(register, 65598, "DED_005", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Opponent.DeckZone.Count == 0) return;
                        var taken = c.Opponent.DeckZone[g.Random.Next(c.Opponent.DeckZone.Count)];
                        c.Opponent.DeckZone.Remove(taken);
                        SwapRules.TransferController(taken, c);
                        if (c.HandZone.IsFull) c.GraveyardZone.Add(taken);
                        else Generic.AddHandPhase(c, taken);
                        Generic.ShuffleIntoDeck(c.Opponent, s, Entity.FromCard(c.Opponent, s.Card));
                    })
                };
            });

            // Edwin, Defias Kingpin (DED_510) — Battlecry: Draw a card. If you play it this turn, gain +2/+2 and repeat this effect.
            Reg(register, 65645, "DED_510", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = Generic.Draw(c);
                        if (drawn != null && drawn.Zone == c.HandZone && s is IPlayable self)
                            Give(g, s, self, "DED_510e", drawn.Id);
                    })
                };
            });
            Reg(register, 66684, "DED_510e", card =>
            {
                card.Power = new Power
                {
                    Enchant = new Enchant { IsOneTurnEffect = true },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            int playedId = g.CurrentEventData?.EventSource?.Id ?? 0;
                            if (playedId == 0 || playedId != e.ScriptTag1) return;
                            var edwin = e.Target as Minion;
                            e.Remove();
                            if (edwin == null || edwin.Zone != c.BoardZone || edwin.ToBeDestroyed)
                                return;
                            Give(g, edwin, edwin, "DED_510e2");
                            var next = Generic.Draw(c);
                            if (next != null && next.Zone == c.HandZone)
                                Give(g, edwin, edwin, "DED_510e", next.Id);
                        })
                    }
                };
            });
            RegEnchant(register, 66685, "DED_510e2", Effects.AttackHealth_N(2));

            // Maestra of the Masquerade (SW_050) — You start the game as a different class until you play a Rogue card.
            Reg(register, 64673, "SW_050", card =>
            {
                StartOfGameRules.Declare(card, MaestraStartOfGame, eligible: c => c.HeroClass == CardClass.ROGUE);
                StartOfGameRules.DeclarePreDeal(card, MaestraStartOfGame);
            });
            Reg(register, 64674, "SW_050e", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => CardClassRules.IsClassCard(p.Card, CardClass.ROGUE)),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Enchantment e)) return;
                            var realHero = Cards.FromAssetId(e.ScriptTag1);
                            var realPower = Cards.FromAssetId(e.ScriptTag2);
                            e.Remove();
                            if (realHero != null && realPower != null)
                                HeroSwapRules.ReplacePhaseHero(c, realHero, realPower, c.Hero.BaseHealth);
                        })
                    }
                };
            });

            // Counterfeit Blade (SW_310) — Battlecry: Get a copy of a random friendly Deathrattle minion that died this game.
            Reg(register, 64013, "SW_310", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var dead = FriendlyDeadMinions(g, c, f => f.HadDeathrattle || IsDeathrattleMinion(f.Definition.ReadDefinition()));
                        if (dead.Count > 0) AddToHand(c, dead[g.Random.Next(dead.Count)], s.Id);
                    })
                };
            });
            Reg(register, 66403, "SW_310e");

            // Garrote (SW_311) — Deal $2 damage to the enemy hero. Shuffle 3 Bleeds into your deck that deal $2 more when drawn.
            Reg(register, 64014, "SW_311", card =>
            {
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.OP_HERO, true),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var bleed = Cards.FromId("SW_311t");
                            for (int i = 0; i < 3; i++)
                                Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, bleed));
                        }))
                };
            });
            Reg(register, 64015, "SW_311t", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DamageTask(2, EntityType.OP_HERO, true),
                    TopdeckTask = ComplexTask.DrawAfter(new DamageTask(2, EntityType.OP_HERO, true))
                };
            });

            // Sketchy Information (SW_405) — Draw a Deathrattle card that costs (4) or less. Trigger its Deathrattle.
            Reg(register, 63955, "SW_405", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = DrawMatching(g, c, p => p.Card[GameTag.DEATHRATTLE] > 0 && p.Cost <= 4);
                        if (drawn != null) TriggerDeathrattleOf(g, c, drawn);
                    })
                };
            });

            // SI:7 Informant (SW_411) — Battlecry: Gain +1/+1 for each other SI:7 card you've played this game.
            Reg(register, 64031, "SW_411", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int currentIdx = -1;
                        for (int i = c.PlayHistory.Count - 1; i >= 0; i--)
                            if (c.PlayHistory[i].SourceId == s.Id) { currentIdx = i; break; }
                        int n = 0;
                        for (int i = 0; i < c.PlayHistory.Count; i++)
                            if (i != currentIdx && c.PlayHistory[i].SourceCard != null && IsSI7(c.PlayHistory[i].SourceCard)) n++;
                        if (n > 0) Give(g, s, (IPlayable)s, "SW_411e", n, n);
                    })
                };
            });
            Reg(register, 64032, "SW_411e", card =>
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } });

            // SI:7 Operative (SW_413) — Rush. After this attacks a minion, gain Stealth.
            Reg(register, 64034, "SW_413", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion),
                        SingleTask = new SetGameTagTask(GameTag.STEALTH, 1, EntityType.SOURCE)
                    }
                };
            });

            // SI:7 Assassin (SW_417) — Costs (1) less for each SI:7 card you've played this game. Combo: Destroy an enemy minion.
            Reg(register, 64163, "SW_417", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_FOR_COMBO, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.PlayHistory.Count(h => h.SourceCard != null && IsSI7(h.SourceCard))),
                    ComboTask = new DestroyTask(EntityType.TARGET)
                };
            });

            // Loan Shark (SW_434) — Battlecry: Give your opponent a Coin. Deathrattle: You get two.
            Reg(register, 64363, "SW_434", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => AddToHand(c.Opponent, Cards.FromId("GAME_005"), s.Id)),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var coin = Cards.FromId("GAME_005");
                        AddToHand(c, coin, s.Id);
                        AddToHand(c, coin, s.Id);
                    })
                };
            });
        }

        private static void MaestraStartOfGame(IPlayable source)
        {
            var c = source.Controller;
            var g = source.Game;
            source[StartOfGameRules.Pending] = -1;
            if (c.HeroClass != CardClass.ROGUE) return;
            var disguiseHero = Cards.FromId(DisguiseHeroIds[g.Random.Next(DisguiseHeroIds.Length)]);
            var disguisePower = disguiseHero != null ? Cards.GetHeroPower(disguiseHero[GameTag.HERO_POWER]) : null;
            if (disguiseHero == null || disguisePower == null) return;
            int realHeroDbf = c.Hero.Card.AssetId;
            int realPowerDbf = c.Hero.HeroPower?.Card.AssetId ?? c.Hero.Card[GameTag.HERO_POWER];
            HeroSwapRules.ReplacePhaseHero(c, disguiseHero, disguisePower, c.Hero.BaseHealth);
            Generic.AddEnchantmentBlock(g, Cards.FromId("SW_050e"), source, c, realHeroDbf, realPowerDbf);
        }

        // ================================================================ SHAMAN (11)
        private static void ApplyShaman(Action<int, string, Action<Card>> register)
        {
            // Brilliant Macaw (DED_509) — Battlecry: Repeat the last Battlecry you played.
            Reg(register, 65619, "DED_509", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var last = g.HistoryFacts.Query.Events<CardPlayedFact>()
                            .LastOrDefault(f => f.ControllerId == c.Id && f.EntityId != s.Id && f.DefinitionKnown
                                && f.Definition.DbfId != 65619 && HasBattlecry(f.Definition.ReadDefinition()));
                        if (last != null) RepeatBattlecry(g, c, s, last.Definition.ReadDefinition());
                    })
                };
            });

            // Suckerhook (DED_511) — At the end of your turn, transform your weapon into one that costs (1) more.
            Reg(register, 65655, "DED_511", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(c.Hero?.Weapon is Weapon w)) return;
                            int nextCost = w.Card.Cost + 1;
                            var next = RandomPoolCard(g, c, s, PoolDestination.Other,
                                x => x.Type == CardType.WEAPON && x.Cost == nextCost);
                            if (next != null) new WeaponTask(next.Id).Process(g, c, s, null);
                        })
                    }
                };
            });

            // Cookie the Cook (DED_522) — Lifesteal. Deathrattle: Equip a 2/3 Stirring Rod with Lifesteal.
            Reg(register, 65700, "DED_522", card =>
                card.Power = new Power { DeathrattleTask = new WeaponTask("DED_522t") });
            Reg(register, 66679, "DED_522t");

            // Auctionhouse Gavel (SW_025) — After your hero attacks, reduce the Cost of a Battlecry minion in your hand by (1).
            Reg(register, 64214, "SW_025", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                            BuffRandomInHand(g, c, s, p => IsBattlecryMinion(p.Card), "SW_025e"))
                    }
                };
            });
            RegEnchant(register, 65725, "SW_025e", Effects.ReduceCost(1));

            // Spirit Alpha (SW_026) — After you play a card with Overload, summon a 2/3 Spirit Wolf with Taunt.
            Reg(register, 64215, "SW_026", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(PlayedHadOverload),
                        SingleTask = new SummonTask("EX1_tk11", SummonSide.RIGHT)
                    }
                };
            });

            // Granite Forgeborn (SW_032) — Battlecry: Reduce the Cost of Elementals in your hand and deck by (1).
            Reg(register, 64320, "SW_032", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        GiveAll(g, s, c.HandZone.Concat(c.DeckZone).Where(p => p.Card.IsRace(Race.ELEMENTAL)), "SW_032e"))
                };
            });
            RegEnchant(register, 75699, "SW_032e", Effects.ReduceCost(1));

            // Canal Slogger (SW_033) — Rush, Lifesteal, Overload: (1)
            Reg(register, 64321, "SW_033");

            // Tiny Toys (SW_034) — Summon four random 5-Cost minions. Make them 2/2.
            Reg(register, 64355, "SW_034", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        for (int i = 0; i < 4 && !c.BoardZone.IsFull; i++)
                        {
                            var picked = RandomPoolCard(g, c, s, PoolDestination.Summon,
                                x => x.Type == CardType.MINION && x.Cost == 5);
                            if (picked == null) break;
                            var m = Summon(g, c, picked, s);
                            if (m != null && m.Zone == c.BoardZone) Give(g, s, m, "SW_034e");
                        }
                    })
                };
            });
            RegEnchant(register, 64358, "SW_034e", Effects.SetAttackHealth(2));

            // Charged Call (SW_035) — Discover a @-Cost minion and summon it. (Upgraded for each Overload card you played this game!)
            Reg(register, 64356, "SW_035", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("wild/SW_035/v1",
                        new DiscoverThenContinueTask(ChargedCallOffers),
                        new CustomTask(SummonFirstStack))
                };
            });

            // Investment Opportunity (SW_095) — Draw an Overload card.
            Reg(register, 66288, "SW_095", card =>
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DrawMatching(g, c, p => HasOverload(p.Card))) });

            // Bolner Hammerbeak (SW_115) — After you play a Battlecry minion, repeat the first Battlecry played this turn.
            Reg(register, 64774, "SW_115", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => IsBattlecryMinion(p.Card)),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var first = g.HistoryFacts.Query.Events<CardPlayedFact>(g.HistoryFacts.Query.ThisTurn)
                                .FirstOrDefault(f => f.ControllerId == c.Id && f.DefinitionKnown
                                    && HasBattlecry(f.Definition.ReadDefinition()));
                            if (first != null) RepeatBattlecry(g, c, s, first.Definition.ReadDefinition());
                        })
                    }
                };
            });
        }

        private static Card[] ChargedCallOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            int playedOverload = c.PlayHistory.Count(h => PlayEntryHadOverload(c, h));
            int targetCost = Math.Min(10, 1 + playedOverload);
            var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c).ClassAndNeutral(c.HeroClass);
            return PickDistinct(g, pool.Where(x => x.Implemented && x.Type == CardType.MINION && x.Cost == targetCost), 3);
        }

        private static void SummonFirstStack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen != null) Summon(g, c, chosen.Card, s);
        }

        // ================================================================ WARLOCK (9)
        private static void ApplyWarlock(Action<int, string, Action<Card>> register)
        {
            // Shadowblade Slinger (DED_503) — Battlecry: If you've taken damage this turn, deal that much to an enemy minion.
            Reg(register, 65604, "DED_503", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
                card.PoweredUpWhen(FriendlyHeroDamagedThisTurn);
                PoweredAim.Register(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int dmg = HeroDamageTakenThisTurn(g, c);
                        if (t is Minion m && dmg > 0)
                            Generic.DamageCharFunc((IPlayable)s, m, dmg, false);
                    })
                };
            });

            // Hullbreaker (DED_505) — Battlecry and Deathrattle: Draw a spell. Your hero takes damage equal to its Cost.
            ISimpleTask hullbreak = new CustomTask((g, c, s, t, stack) =>
            {
                var spell = DrawMatching(g, c, p => p is Spell);
                if (spell != null && spell.Cost > 0)
                    Generic.DamageCharFunc((IPlayable)s, c.Hero, spell.Cost, false);
            });
            Reg(register, 65606, "DED_505", card =>
                card.Power = new Power { PowerTask = hullbreak, DeathrattleTask = hullbreak });

            // Runed Mithril Rod (SW_003) — After you draw 4 cards, reduce the Cost of cards in your hand by (1). Lose 1 Durability.
            Reg(register, 63677, "SW_003", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            int count = s[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                            if (count < 4)
                            {
                                s[GameTag.TAG_SCRIPT_DATA_NUM_1] = count;
                                return;
                            }
                            s[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                            GiveAll(g, s, c.HandZone.ToList(), "SW_003e");
                            LoseDurability(s);
                        })
                    }
                };
            });
            RegEnchant(register, 63678, "SW_003e", Effects.ReduceCost(1));

            // Bloodbound Imp (SW_084) — Whenever this attacks, deal 2 damage to your hero.
            Reg(register, 64893, "SW_084", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DamageTask(2, EntityType.HERO)
                    }
                };
            });

            // Dark Alley Pact (SW_085) — Summon a Fiend with Taunt and stats equal to your hand size.
            Reg(register, 64894, "SW_085", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.BoardZone.IsFull) return;
                        int n = c.HandZone.Count;
                        var fiend = (Minion)Entity.FromCard(c, Cards.FromId("SW_085t"));
                        fiend.AttackDamage = n;
                        fiend.BaseHealth = n;
                        Generic.SummonBlock(g, fiend, -1, s);
                    })
                };
            });
            Reg(register, 67810, "SW_085t");

            // Demonic Assault (SW_088) — Reuse Core implementation.
            Reg(register, 64897, "SW_088", DemonicAssault.Configure);

            // Entitled Customer (SW_089) — Battlecry: Deal damage equal to your hand size to all other minions.
            Reg(register, 64898, "SW_089", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int n = c.HandZone.Count;
                        if (n <= 0) return;
                        var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(m => m.Id != s.Id && !m.IsDead && !m.ToBeDestroyed).ToList();
                        foreach (var m in others) Generic.DamageCharFunc((IPlayable)s, m, n, false);
                    })
                };
            });

            // Touch of the Nathrezim (SW_090) — Deal $2 damage to a minion. If it dies, restore #3 Health to your hero.
            Reg(register, 64899, "SW_090", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        Generic.DamageCharFunc((IPlayable)s, m, 2, true);
                        if (m.Health <= 0 || m.ToBeDestroyed || m.IsDead)
                            c.Hero.TakeHeal((IPlayable)s, 3);
                    })
                };
            });

            // Anetheron (SW_092) — Costs (1) if your hand is full.
            Reg(register, 64903, "SW_092", card =>
            {
                card.PoweredUpWhen(HandIsFull);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET, new SelfCondition(HandIsFull))
                };
            });
        }

        // ================================================================ WARRIOR (8)
        private static void ApplyWarrior(Action<int, string, Action<Card>> register)
        {
            // Man the Cannons (DED_518) — Deal $3 damage to a minion and $1 damage to all other minions.
            Reg(register, 65691, "DED_518", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m)) return;
                        Generic.DamageCharFunc((IPlayable)s, m, 3, true);
                        var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                            .Where(x => x != m && !x.IsDead && !x.ToBeDestroyed).ToList();
                        foreach (var other in others) Generic.DamageCharFunc((IPlayable)s, other, 1, true);
                    })
                };
            });

            // Defias Cannoneer (DED_519) — After your hero attacks, deal 2 damage to a random enemy twice.
            Reg(register, 65692, "DED_519", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new EnqueueTask(2, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2))
                    }
                };
            });

            // Cowardly Grunt (SW_021) — Deathrattle: Summon a minion from your deck.
            Reg(register, 64196, "SW_021", card =>
                card.Power = new Power { DeathrattleTask = new RecruitTask(1) });

            // Lothar (SW_024) — At the end of your turn, attack a random enemy minion. If it dies, gain +3/+3.
            Reg(register, 64199, "SW_024", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (!(s is Minion me) || me.Zone != c.BoardZone || me.IsDead || me.ToBeDestroyed) return;
                            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToList();
                            if (enemies.Count == 0) return;
                            var victim = enemies[g.Random.Next(enemies.Count)];
                            ForceAttack(g, me, victim);
                            if ((victim.Health <= 0 || victim.ToBeDestroyed || victim.IsDead || victim.Zone == c.Opponent.GraveyardZone)
                                && me.Zone == c.BoardZone && !me.IsDead && !me.ToBeDestroyed)
                                Give(g, me, me, "SW_024e");
                        })
                    }
                };
            });
            RegEnchant(register, 64360, "SW_024e", Effects.AttackHealth_N(3));

            // Shiver Their Timbers! (SW_027) — Deal $2 damage to a minion. If you control a Pirate, deal $5 instead.
            Reg(register, 64279, "SW_027", card =>
            {
                card.SetPlayRequirements(Reqs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
                card.PoweredUpWhen(ControlsPirate);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m)
                            Generic.DamageCharFunc((IPlayable)s, m, c.BoardZone.AnyInteractable(IsPirate) ? 5 : 2, true);
                    })
                };
            });

            // Harbor Scamp (SW_029) — Battlecry: Draw a Pirate.
            Reg(register, 64277, "SW_029", card =>
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => DrawMatching(g, c, IsPirate)) });

            // Cargo Guard (SW_030) — At the end of your turn, gain 3 Armor.
            Reg(register, 64278, "SW_030", card =>
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new ArmorTask(3) } });

            // Remote-Controlled Golem (SW_097) — After this takes damage, shuffle two Golem Parts into your deck.
            Reg(register, 65693, "SW_097", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var part = Cards.FromId("SW_097t");
                            Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, part));
                            Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, part));
                        })
                    }
                };
            });
            Reg(register, 65694, "SW_097t", card =>
            {
                card.Power = new Power
                {
                    PowerTask = new SummonTask("skele21"),
                    TopdeckTask = ComplexTask.DrawAfter(new SummonTask("skele21"))
                };
            });
        }
    }
}
