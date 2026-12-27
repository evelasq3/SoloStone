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
    /// Demon Hunter, Druid, Hunter, Mage, and Paladin cards for Alterac Valley + Onyxia's Lair.
    /// </summary>
    internal static class AlteracClassCardsA
    {
        private static readonly string[] ImprovedSecrets =
            { "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7", "AV_113t8", "AV_113t9" };

        private static Card[] TavishSecretPool(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var active = new HashSet<string>(c.SecretZone.Select(x => x.Card.Id), StringComparer.Ordinal);
            var pool = ImprovedSecrets.Where(id => !active.Contains(id)).Select(TryCard).Where(x => x != null).ToArray();
            return PickDistinct(g, pool, 3).ToArray();
        }

        private static void CastPickedSecret(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack?.Playables?.FirstOrDefault();
            if (picked == null) return;
            var card = picked.Card;
            Generic.RemoveFromZone(c, picked);
            if (CanHoldSecret(c, card))
                CastSpellEffect(g, c, s, card, randTarget: true);
            stack.Playables.Clear();
        }

        [ThreadStatic]
        private static bool _doublingSaidan;

        private static bool PoweredWardenOfChains(IPlayable p) => p.Controller.HandZone.Any(x => x.Id != p.Id && x.Card.IsRace(Race.DEMON) && x.Cost >= 5);
        private static bool PoweredHeroHealedThisTurn(IPlayable p) => p.Controller.AmountHeroHealedThisTurn > 0;

        private static void HkDreadprisonGlaive(Game g, Controller c, IPlayable s, ICharacter t)
        {
            if (c.Hero.AttackDamage > 0)
                DamageCharacter(s, c.Opponent.Hero, c.Hero.AttackDamage);
        }
        private static void HkKeenReflex(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, c.Hero, "ONY_014e");
        private static void HkMulverickAura(Game g, Controller c, IPlayable s, ICharacter t) => SummonCard(g, c, "AV_293t", s, PositionOf(s) + 1);
        private static void HkCastSecretFromDeck(Game g, Controller c, IPlayable s, ICharacter t) => CastSecretFromDeck(g, c, s);
        private static void HkBloodseeker(Game g, Controller c, IPlayable s, ICharacter t) => GiveEnchant(g, s, s, "AV_244e");
        private static void HkDragonbaneShot(Game g, Controller c, IPlayable s, ICharacter t) => AddToHand(c, "ONY_010", s);
        private static void HkSiphonMana(Game g, Controller c, IPlayable s, ICharacter t) => GiveAll(g, s, c.HandZone.OfType<Spell>(), "AV_212e");
        private static void HkBrasswing(Game g, Controller c, IPlayable s, ICharacter t) => c.Hero.TakeHeal(s, 4);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ================================================================ DEMON HUNTER
            // AV_209 Dreadprison Glaive — Weapon 1/3. Honorable Kill: Deal damage equal to your hero's Attack to the enemy hero.
            Register(register, 67204, "AV_209", card =>
                SetHonorableKill(card, HkDreadprisonGlaive));

            // AV_262 Warden of Chains — Taunt. Battlecry: If you're holding a Demon that costs (5) or more, gain +1/+2.
            Register(register, 67887, "AV_262", card =>
            {
                card.PoweredUpWhen(PoweredWardenOfChains);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.HandZone.Any(x => x.Card.IsRace(Race.DEMON) && x.Cost >= 5))
                            GiveEnchant(g, s, s, "AV_262e2");
                    })
                };
            });
            Enchant(register, 71376, "AV_262e2", Effects.Attack_N(1), Effects.Health_N(2));

            // AV_264 Sigil of Reckoning — At the start of your next turn, summon a random Demon from your hand.
            Register(register, 67892, "AV_264", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var demons = c.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON)).ToArray();
                            if (demons.Length > 0) SummonFromHand(g, c, s, Pick(g, demons));
                            SigilRules.Retire.Process(g, c, s, t, stack);
                        })
                    }
                });

            // AV_267 Caria Felsoul — Battlecry: Transform into a 6/6 copy of a Demon in your deck.
            Register(register, 68061, "AV_267", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion me) || me.Zone != c.BoardZone) return;
                        var demons = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON)).ToArray();
                        if (demons.Length == 0) return;
                        var now = Generic.ChangeEntityBlock(c, me, Pick(g, demons).Card, true);
                        if (now != null) GiveEnchant(g, s, now, "AV_267e2");
                    })
                });
            Enchant(register, 71364, "AV_267e2", Effects.SetAttackHealth(6));

            // AV_661 Field of Strife — Objective: Your minions have +1 Attack. Lasts 3 turns.
            Register(register, 72549, "AV_661", card =>
                DeclarePassiveObjective(card, aura: new Aura(AuraType.BOARD, Effects.Attack_N(1))));
            Enchant(register, 72551, "AV_661e2", Effects.Attack_N(1));

            // ONY_014 Keen Reflex — Deal $1 damage to all minions. Honorable Kill: Gain +1 Attack this turn.
            Register(register, 71237, "ONY_014", card =>
            {
                Spell(card, new DamageTask(1, EntityType.ALLMINIONS, true));
                SetHonorableKill(card, HkKeenReflex);
            });
            OneTurnEnchant(register, 71260, "ONY_014e", Effects.Attack_N(1));

            // ONY_016 Wings of Hate (Rank 1/2/3) — Summon two / three / four 1/1 Felwings.
            Register(register, 71239, "ONY_016", card => Spell(card, new SummonTask("BT_922t", 2, SummonSide.SPELL)));
            Register(register, 72808, "ONY_016t", card => Spell(card, new SummonTask("BT_922t", 3, SummonSide.SPELL)));
            Register(register, 72809, "ONY_016t2", card => Spell(card, new SummonTask("BT_922t", 4, SummonSide.SPELL)));
            RankedSpellRules.Register("ONY_016", "ONY_016t", "ONY_016t2");

            // ONY_036 Razorglaive Sentinel — After you play the left or right-most card in your hand, draw a card.
            Register(register, 68262, "ONY_036", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(OutcastRules.PlayedFromEdge),
                        SingleTask = new DrawTask()
                    }
                });

            // ================================================================ DRUID
            // AV_210 Pathmaker — Battlecry: Cast the other choice from the last Choose One spell you've cast.
            Register(register, 67207, "AV_210", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var castDefs = g.HistoryFacts.Query.Casts()
                            .Where(f => f.ControllerId == c.Id && f.EntityId != s.Id && f.DefinitionKnown)
                            .Select(f => f.Definition.ReadDefinition())
                            .Where(d => d != null && d.Type == CardType.SPELL)
                            .ToArray();
                        for (int i = castDefs.Length - 1; i >= 0; i--)
                        {
                            var chosen = castDefs[i];
                            foreach (var parent in Cards.All)
                            {
                                if (parent.Type != CardType.SPELL || !parent.ChooseOne) continue;
                                Card[] opts;
                                try { opts = SabberStoneCore.Loader.ChooseOneOptions.Resolve(parent); }
                                catch { continue; }
                                if (opts == null || opts.Length < 2) continue;
                                if (opts[0].Id == chosen.Id) { CastSpellEffect(g, c, s, opts[1], randTarget: true); return; }
                                if (opts[1].Id == chosen.Id) { CastSpellEffect(g, c, s, opts[0], randTarget: true); return; }
                            }
                        }
                    })
                };
            });
            Register(register, 67208, "AV_210e");

            // AV_211 Dire Frostwolf — Stealth. Deathrattle: Summon a 2/2 Wolf with Stealth.
            Register(register, 67209, "AV_211", card =>
                card.Power = new Power { DeathrattleTask = new SummonTask("AV_211t", SummonSide.DEATHRATTLE) });

            // AV_291 Frostsaber Matriarch — Taunt. Costs (1) less for each Beast you've summoned this game.
            Register(register, 70247, "AV_291", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                        .Count(f => f.ControllerId == p.Controller.Id && f.DefinitionKnown && f.Definition.ReadDefinition().IsRace(Race.BEAST)))
                };
            });

            // AV_292 Heart of the Wild — Give a minion +2/+2, then give your Beasts +1/+1.
            Register(register, 70249, "AV_292", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (t is Minion m) GiveEnchant(g, s, m, "AV_292e");
                GiveAll(g, s, FriendlyMinions(c).Where(x => x.Card.IsRace(Race.BEAST)), "AV_292e2");
            })));
            Enchant(register, 70250, "AV_292e", Effects.AttackHealth_N(2));
            Enchant(register, 74750, "AV_292e2", Effects.AttackHealth_N(1));

            // AV_293 Wing Commander Mulverick — Rush. Your minions have "Honorable Kill: Summon a 2/2 Wyvern with Rush."
            Register(register, 70292, "AV_293", card =>
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, "AV_293e") });
            Register(register, 71349, "AV_293e", card =>
            {
                card.Power = new Power { Enchant = new Enchant(new Effect(HonorableKillRules.HonorableKillTag, EffectOperator.SET, 1)), RetainEnchantmentActor = true };
                SetHonorableKill(card, HkMulverickAura);
            });
            Register(register, 71263, "AV_293t");

            // AV_294 Clawfury Adept — Battlecry: Give all other friendly characters +1 Attack this turn.
            Register(register, 70295, "AV_294", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var targets = new List<IEntity> { c.Hero };
                        targets.AddRange(FriendlyMinions(c).Where(m => m.Id != s.Id));
                        GiveAll(g, s, targets, "AV_294e");
                    })
                });
            OneTurnEnchant(register, 70296, "AV_294e", Effects.Attack_N(1));

            // AV_295 Capture Coldtooth Mine — Choose One - Draw your lowest Cost card; or Draw your highest Cost card.
            Register(register, 70320, "AV_295");
            Register(register, 70321, "AV_295a", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (c.DeckZone.Count == 0) return;
                int low = c.DeckZone.Min(p => p.Cost);
                DrawWhere(g, c, p => p.Cost == low);
            })));
            Register(register, 70322, "AV_295b", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (c.DeckZone.Count == 0) return;
                int high = c.DeckZone.Max(p => p.Cost);
                DrawWhere(g, c, p => p.Cost == high);
            })));

            // AV_296 Pride Seeker — Battlecry: Your next Choose One card costs (2) less.
            Register(register, 70333, "AV_296", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("AV_296e", EntityType.CONTROLLER) });
            Register(register, 70334, "AV_296e", card =>
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = new SelfCondition(p => p.Card.ChooseOne) },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.ChooseOne),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                });
            Enchant(register, 72974, "AV_296e2", Effects.ReduceCost(2));

            // AV_360 Frostwolf Kennels — Objective: At the end of your turn, summon a 2/2 Wolf with Stealth. Lasts 3 turns.
            Register(register, 73528, "AV_360", card =>
                DeclareTurnEndObjective(card, new SummonTask("AV_211t", SummonSide.SPELL)));

            // ONY_018 Boomkin — Choose One - Restore 8 Health to your hero; or Deal 4 damage. (ONY_018t/t2 registered in CoreBoomkin.cs)
            SabberStoneCore.Loader.ChooseOneOptions.Overrides["ONY_018"] = new[] { "ONY_018t", "ONY_018t2" };
            Register(register, 71241, "ONY_018", card =>
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 }));

            // ONY_019 Raid Negotiator — Battlecry: Discover a Choose One card. It has both effects combined.
            Register(register, 71242, "ONY_019", card =>
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/ONY_019/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                            DiscoverOffers(g, c, s, PoolDestination.Hand,
                                x => x.ChooseOne && x[GameTag.CHOOSE_BOTH] == 0 && (HasClass(x, c.HeroClass) || HasClass(x, CardClass.NEUTRAL)))),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var picked = stack?.Playables?.FirstOrDefault();
                            if (picked != null && Generic.RemoveFromZone(c, picked) && Generic.AddHandPhase(c, picked))
                                GiveEnchant(g, s, picked, "ONY_019e");
                            stack?.Playables?.Clear();
                        }))
                });
            Enchant(register, 71336, "ONY_019e", new Effect(GameTag.CHOOSE_BOTH, EffectOperator.SET, 1));

            // ================================================================ HUNTER
            // AV_113 Beaststalker Tavish — Hero. Battlecry: Discover and cast 2 Improved Secrets.
            Register(register, 67803, "AV_113", card =>
            {
                card.Tags[GameTag.HERO_POWER] = 67807;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/AV_113/v1",
                        new DiscoverThenContinueTask(TavishSecretPool),
                        new CustomTask(CastPickedSecret),
                        new DiscoverThenContinueTask(TavishSecretPool),
                        new CustomTask(CastPickedSecret))
                };
            });
            Register(register, 67807, "AV_113p", card =>
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SummonCompanions(g, c, s, 1)) });

            // Improved Secrets
            Register(register, 67804, "AV_113t1", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        Condition = SelfCondition.IsProposedDefender(CardType.HERO),
                        SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.ENEMIES, true))
                    }
                });
            Register(register, 67805, "AV_113t2", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.OP_MINIONS,
                        SingleTask = ComplexTask.Create(
                            new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                            new FlagTask(true, ComplexTask.Secret(new ReturnHandTask(EntityType.TARGET), new AddEnchantmentTask("AV_113t2e", EntityType.TARGET))))
                    }
                });
            Enchant(register, 67806, "AV_113t2e", Effects.AddCost(4));
            Register(register, 67808, "AV_113t3", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(p => !p.Controller.BoardZone.IsFull
                            && p.Game.CurrentEventData?.EventTarget is Minion defender && defender.Controller == p.Controller),
                        SingleTask = ComplexTask.Create(
                            new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                            new FlagTask(true, ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                                new SummonTask("AV_113t3t2", Math.Min(3, c.BoardZone.FreeSpace)).Process(g, c, s, t, stack)))))
                    }
                });
            Register(register, 75069, "AV_113t3t2");
            Register(register, 70207, "AV_113t7", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(p => !p.Controller.BoardZone.IsFull
                            && p.Game.CurrentEventData?.EventTarget is Minion defender && defender.Controller == p.Controller),
                        SingleTask = ComplexTask.Create(
                            new ConditionTask(EntityType.SOURCE, new SelfCondition(p => !p.Controller.BoardZone.IsFull
                                && p.Game.CurrentEventData?.EventTarget is Minion defender
                                && defender.Controller == p.Controller && defender.Zone == p.Controller.BoardZone && !defender.IsDead)),
                            new FlagTask(true, ComplexTask.Secret(
                                new CustomTask((g, c, s, t, stack) =>
                                {
                                    if (c.BoardZone.IsFull) return;
                                    if (!(g.CurrentEventData?.EventTarget is Minion target)
                                        || target.Controller != c || target.Zone != c.BoardZone || target.IsDead) return;
                                    for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
                                    {
                                        var copy = (Minion)Generic.Copy(c, s, target, Zone.PLAY);
                                        if (copy != null && copy.Zone == c.BoardZone)
                                        {
                                            copy.AttackDamage = 3;
                                            copy.BaseHealth = 3;
                                            copy.Damage = 0;
                                        }
                                    }
                                }))))
                    }
                });
            Register(register, 70208, "AV_113t8", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        Condition = new SelfCondition(p => p.Controller.BoardZone.Interactable.Count() >= 2 && !p.Controller.BoardZone.IsFull),
                        SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) => SummonCompanions(g, c, s, 2)))
                    }
                });
            Register(register, 71468, "AV_113t9", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        FastExecution = true,
                        SingleTask = ComplexTask.Secret(
                            new SetGameTagTask(GameTag.CANT_PLAY, 1, EntityType.TARGET),
                            new FuncNumberTask((IPlayable p) => { Trigger.InvalidateAll(p.Game); return 0; }),
                            new CustomTask((g, c, s, t, stack) =>
                            {
                                if (t == null || c.Opponent.HandZone.IsFull) return;
                                var back = AddToHand(c.Opponent, t.Card, s);
                                if (back != null) GiveEnchant(g, s, back, "AV_113t9e");
                            }))
                    }
                });
            Enchant(register, 71469, "AV_113t9e", Effects.AddCost(2));

            // AV_147 Dun Baldar Bunker — Objective: At the end of your turn, draw a Secret and set its Cost to (1). Lasts 3 turns.
            Register(register, 71321, "AV_147", card =>
                DeclareTurnEndObjective(card, new CustomTask((g, c, s, t, stack) =>
                {
                    var drawn = DrawWhere(g, c, p => p is Spell sp && sp.IsSecret);
                    if (drawn != null) GiveEnchant(g, s, drawn, "AV_147e");
                })));
            Enchant(register, 72817, "AV_147e", Effects.SetCost(1));

            // AV_224 Spring the Trap — Deal $3 damage to a minion and cast a Secret from your deck. Honorable Kill: Cast 2.
            Register(register, 67241, "AV_224", card =>
            {
                TargetMinion(card, ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask((g, c, s, t, stack) => CastSecretFromDeck(g, c, s))));
                SetHonorableKill(card, HkCastSecretFromDeck);
            });

            // AV_226 Ice Trap — Secret: When your opponent casts a spell, return it to their hand instead. It costs (1) more.
            Register(register, 67243, "AV_226", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        FastExecution = true,
                        SingleTask = ComplexTask.Secret(
                            new SetGameTagTask(GameTag.CANT_PLAY, 1, EntityType.TARGET),
                            new FuncNumberTask((IPlayable p) => { Trigger.InvalidateAll(p.Game); return 0; }),
                            new CustomTask((g, c, s, t, stack) =>
                            {
                                if (t == null || c.Opponent.HandZone.IsFull) return;
                                var back = AddToHand(c.Opponent, t.Card, s);
                                if (back != null) GiveEnchant(g, s, back, "AV_226e");
                            }))
                    }
                });
            Enchant(register, 67813, "AV_226e", Effects.AddCost(1));

            // AV_244 Bloodseeker — Weapon 2/2. Honorable Kill: Gain +1/+1.
            Register(register, 67574, "AV_244", card =>
                SetHonorableKill(card, HkBloodseeker));
            Enchant(register, 67814, "AV_244e", Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1));

            // AV_333 Revive Pet — Discover a friendly Beast that died this game. Summon it.
            Register(register, 70103, "AV_333", card =>
            {
                card.ConsumesHistory = true;
                Spell(card, new DecisionSpellTask("wild/AV_333/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) =>
                        PickDistinct(g, g.HistoryFacts.Query.Deaths()
                            .Where(f => f.ControllerId == c.Id && f.DefinitionKnown && f.Definition.ReadDefinition().IsRace(Race.BEAST))
                            .Select(f => f.Definition.ReadDefinition()).GroupBy(x => x.Id).Select(grp => grp.First()), 3).ToArray()),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var picked = stack?.Playables?.FirstOrDefault();
                        if (picked != null && !c.BoardZone.IsFull)
                        {
                            Generic.RemoveFromZone(c, picked);
                            SummonCard(g, c, picked.Card, s);
                        }
                        stack?.Playables?.Clear();
                    })));
            });

            // AV_334 Stormpike Battle Ram — Rush. Deathrattle: Your next Beast costs (2) less.
            Register(register, 70104, "AV_334", card =>
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("AV_334e", EntityType.CONTROLLER) });
            Register(register, 70110, "AV_334e", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is Enchantment e)
                            CostRules.AddNextCardRule(c, race: Race.BEAST, enchantmentId: e.Id, reduction: 2);
                    }),
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.BEAST)),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                });
            Enchant(register, 72661, "AV_334e2", Effects.ReduceCost(2));

            // AV_335 Ram Tamer — Battlecry: If you control a Secret, gain +1/+1 and Stealth.
            Register(register, 70105, "AV_335", card =>
            {
                SecretRules.GlowsWithSecret(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (SecretRules.Controls(c)) GiveEnchant(g, s, s, "AV_335e");
                    })
                };
            });
            Enchant(register, 70111, "AV_335e", Effects.Attack_N(1), Effects.Health_N(1), Effects.StealthEff);

            // AV_336 Wing Commander Ichman — Battlecry: Summon a Beast from your deck and give it Rush. If it kills a minion this turn, repeat.
            Register(register, 70106, "AV_336", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var beast = SummonFromDeck(g, c, s, p => p.Card.IsRace(Race.BEAST));
                        if (beast != null) GiveEnchant(g, s, beast, "AV_336e");
                    })
                });
            Register(register, 70112, "AV_336e", card =>
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Rush),
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_ATTACK)
                        {
                            TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                if (!(s is Enchantment e) || e[GameTag.TAG_SCRIPT_DATA_NUM_2] > 0) return;
                                if (g.CurrentEventData?.EventTarget is Minion defender && (defender.IsDead || defender.Health <= 0))
                                {
                                    e[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                                    var next = SummonFromDeck(g, c, e.Target ?? s, p => p.Card.IsRace(Race.BEAST));
                                    if (next != null) GiveEnchant(g, e.Target ?? s, next, "AV_336e");
                                }
                            })
                        },
                        new Trigger(TriggerType.TURN_END)
                        {
                            EitherTurn = true,
                            SingleTask = new CustomTask((g, c, s, t, stack) => { if (s is Enchantment e) e[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1; })
                        })
                });

            // AV_337 Mountain Bear — Taunt. Deathrattle: Summon two 2/4 Cubs with Taunt. (AV_337t already registered)
            Register(register, 70245, "AV_337", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int pos = Math.Min(PositionOf(s), c.BoardZone.SlotCount);
                        SummonCard(g, c, "AV_337t", s, pos);
                        SummonCard(g, c, "AV_337t", s, Math.Min(pos + 1, c.BoardZone.SlotCount));
                    })
                });

            // ONY_008 Furious Howl — Draw a card. Repeat until you have at least 3 cards.
            Register(register, 71231, "ONY_008", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 12; i++)
                {
                    if (c.DeckZone.IsEmpty && i > 0) return;
                    Generic.Draw(c);
                    if (c.HandZone.Count >= 3 || c.Hero.IsDead) return;
                }
            })));

            // ONY_009 Pet Collector — Battlecry: Summon a Beast from your deck that costs (5) or less.
            Register(register, 71232, "ONY_009", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        SummonFromDeck(g, c, s, p => p.Card.IsRace(Race.BEAST) && p.Cost <= 5))
                });

            // ONY_010 Dragonbane Shot — Deal $2 damage. Honorable Kill: Add a Dragonbane Shot to your hand.
            Register(register, 71233, "ONY_010", card =>
            {
                TargetAny(card, new DamageTask(2, EntityType.TARGET, true));
                SetHonorableKill(card, HkDragonbaneShot);
            });
            Enchant(register, 74986, "ONY_010e", Effects.ReduceCost(1));

            // ================================================================ MAGE
            // AV_114 Shivering Sorceress — Battlecry: Reduce the Cost of the highest Cost spell in your hand by (1).
            Register(register, 67871, "AV_114", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spells = c.HandZone.OfType<Spell>().ToArray();
                        if (spells.Length == 0) return;
                        int top = spells.Max(p => p.Cost);
                        var highest = spells.Where(p => p.Cost == top).ToArray();
                        GiveEnchant(g, s, Pick(g, highest), "AV_114e");
                    })
                });
            Enchant(register, 67872, "AV_114e", Effects.ReduceCost(1));

            // AV_115 Amplified Snowflurry — Battlecry: Your next Hero Power costs (0) and Freezes the target.
            Register(register, 67873, "AV_115", card =>
                card.Power = new Power { PowerTask = new AddEnchantmentTask("AV_115e5", EntityType.CONTROLLER) });
            Register(register, 75840, "AV_115e5", card =>
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)),
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TARGET)
                        {
                            TriggerSource = TriggerSource.HERO_POWER,
                            SingleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                if (g.CurrentEventData?.EventTarget is ICharacter target && !target.IsDead)
                                    FreezeTarget(g, target, s);
                            })
                        },
                        new Trigger(TriggerType.INSPIRE)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = RemoveEnchantmentTask.Task
                        })
                });

            // AV_116 Arcane Brilliance — Add a copy of a 7, 8, 9, and 10-Cost spell in your deck to your hand.
            Register(register, 67874, "AV_116", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                for (int cost = 7; cost <= 10; cost++)
                {
                    int n = cost;
                    var spells = c.DeckZone.OfType<Spell>().Where(p => p.Cost == n).ToArray();
                    if (spells.Length > 0 && !c.HandZone.IsFull)
                        Generic.Copy(c, s, Pick(g, spells), Zone.HAND);
                }
            })));

            // AV_212 Siphon Mana — Deal $2 damage. Honorable Kill: Reduce the Cost of spells in your hand by (1).
            Register(register, 67210, "AV_212", card =>
            {
                TargetAny(card, new DamageTask(2, EntityType.TARGET, true));
                SetHonorableKill(card, HkSiphonMana);
            });
            Enchant(register, 67285, "AV_212e", Effects.ReduceCost(1));

            // AV_218 Mass Polymorph — Transform all minions into 1/1 Sheep.
            Register(register, 67224, "AV_218", card => Spell(card, new TransformTask("AV_218t", EntityType.ALLMINIONS)));
            Register(register, 72677, "AV_218t");

            // AV_282 Build a Snowman / Snowbrute / Snowgre
            void ConfigureFreezeOnDamage(Card card) => card.Power = new Power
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
            };
            Register(register, 70005, "AV_282", card => Spell(card, ComplexTask.Create(new SummonTask("AV_282t", SummonSide.SPELL), new AddCardTo("AV_282t2", EntityType.HAND))));
            Register(register, 70006, "AV_282t", ConfigureFreezeOnDamage);
            Register(register, 70007, "AV_282t2", card => Spell(card, ComplexTask.Create(new SummonTask("AV_282t3", SummonSide.SPELL), new AddCardTo("AV_282t4", EntityType.HAND))));
            Register(register, 70008, "AV_282t3", ConfigureFreezeOnDamage);
            Register(register, 70009, "AV_282t4", card => Spell(card, new SummonTask("AV_282t5", SummonSide.SPELL)));
            Register(register, 70010, "AV_282t5", ConfigureFreezeOnDamage);

            // AV_283 Rune of the Archmage — Cast 20 Mana worth of Mage spells at enemies.
            Register(register, 70011, "AV_283", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                int left = 20;
                for (int guard = 0; left > 0 && guard < 40; guard++)
                {
                    int fits = left;
                    var pool = DiscoverPool(g, c, s, PoolDestination.Other, x => x.Type == CardType.SPELL && HasClass(x, CardClass.MAGE) && x.Cost >= 1 && x.Cost <= fits);
                    if (pool.Length == 0 || c.Hero.IsDead || c.Opponent.Hero.IsDead) return;
                    var spell = Pick(g, pool);
                    left -= spell.Cost;
                    CastSpellEffect(g, c, s, spell, randTarget: true, enemiesOnly: true);
                }
            })));

            // AV_284 Balinda Stonehearth — Battlecry: Draw 2 spells. Swap their Costs with this minion's stats.
            Register(register, 70015, "AV_284", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion me)) return;
                        var drawn = new List<IPlayable>();
                        for (int i = 0; i < 2; i++)
                            if (DrawWhere(g, c, p => p is Spell) is IPlayable sp) drawn.Add(sp);
                        if (drawn.Count >= 1)
                        {
                            int cost = drawn[0].Cost, atk = me.AttackDamage;
                            GiveEnchant(g, me, drawn[0], "AV_284e", atk);
                            GiveEnchant(g, me, me, "AV_284e2", cost);
                        }
                        if (drawn.Count >= 2)
                        {
                            int cost = drawn[1].Cost, hp = me.Health;
                            GiveEnchant(g, me, drawn[1], "AV_284e", hp);
                            GiveEnchant(g, me, me, "AV_284e3", cost);
                        }
                    })
                });
            Register(register, 75815, "AV_284e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });
            Register(register, 81871, "AV_284e2", card => card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } });
            Register(register, 81874, "AV_284e3", card => card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true } });

            // AV_290 Iceblood Tower — Objective: At the end of your turn, cast another spell from your deck. Lasts 3 turns.
            Register(register, 70204, "AV_290", card =>
                DeclareTurnEndObjective(card, new CustomTask((g, c, s, t, stack) =>
                {
                    var spells = c.DeckZone.OfType<Spell>().Where(sp => sp.Card.Id != "AV_290").ToArray();
                    if (spells.Length > 0) CastSpellFromZone(g, c, s, Pick(g, spells));
                })));

            // ONY_006 Deep Breath — Deal $@ damage to a minion and its neighbors. (Improved by number of other spells in your hand.)
            Register(register, 71229, "ONY_006", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                int baseDmg = Math.Max(1, s.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                int dmg = baseDmg + c.HandZone.Count(p => p is Spell && p.Id != s.Id);
                var targets = new List<Minion> { m };
                if (m.Zone?.Type == Zone.PLAY)
                    targets.AddRange(m.GetAdjacentMinions().Where(x => !x.IsDead && !x.Untouchable));
                foreach (var x in targets) DamageCharacter((IPlayable)s, x, dmg, spellDamage: true);
            })));

            // ONY_007 Haleh, Matron Protectorate — After you cast a spell, deal 4 damage randomly split among all enemies.
            Register(register, 71230, "ONY_007", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((g, c, s, t, stack) => SplitDamage(g, c, (IPlayable)s, 4, minionsOnly: false))
                    }
                });

            // ONY_029 Drakefire Amulet — Tradeable. Discover 2 Dragons. Summon them.
            Register(register, 71290, "ONY_029", card => Spell(card, new DecisionSpellTask("wild/ONY_029/v1",
                new DiscoverThenContinueTask((g, c, s, stack) =>
                    DiscoverOffers(g, c, s, PoolDestination.Summon,
                        x => x.Type == CardType.MINION && x.IsRace(Race.DRAGON) && (HasClass(x, c.HeroClass) || HasClass(x, CardClass.NEUTRAL)))),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var picked = stack?.Playables?.FirstOrDefault();
                    if (picked != null && !c.BoardZone.IsFull) { Generic.RemoveFromZone(c, picked); SummonCard(g, c, picked.Card, s); }
                    stack?.Playables?.Clear();
                }),
                new DiscoverThenContinueTask((g, c, s, stack) =>
                    DiscoverOffers(g, c, s, PoolDestination.Summon,
                        x => x.Type == CardType.MINION && x.IsRace(Race.DRAGON) && (HasClass(x, c.HeroClass) || HasClass(x, CardClass.NEUTRAL)))),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var picked = stack?.Playables?.FirstOrDefault();
                    if (picked != null && !c.BoardZone.IsFull) { Generic.RemoveFromZone(c, picked); SummonCard(g, c, picked.Card, s); }
                    stack?.Playables?.Clear();
                }))));

            // ================================================================ PALADIN
            // AV_213 Vitality Surge — Draw a minion. Restore Health to your hero equal to its Cost.
            Register(register, 67211, "AV_213", card => Spell(card, new CustomTask((g, c, s, t, stack) =>
            {
                var minions = c.DeckZone.OfType<Minion>().ToArray();
                if (minions.Length == 0) return;
                var chosen = Pick(g, minions);
                int cost = chosen.Cost;
                Generic.Draw(c, chosen);
                if (cost > 0) c.Hero.TakeHeal((IPlayable)s, cost);
            })));

            // AV_338 Hold the Bridge — Give a minion +2/+1 and Divine Shield. It gains Lifesteal until end of turn.
            Register(register, 70260, "AV_338", card => TargetMinion(card, ComplexTask.Create(
                new AddEnchantmentTask("AV_338e", EntityType.TARGET),
                new AddEnchantmentTask("AV_338e2", EntityType.TARGET))));
            Enchant(register, 74887, "AV_338e", Effects.Attack_N(2), Effects.Health_N(1), new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1));
            OneTurnEnchant(register, 74888, "AV_338e2", Effects.Lifesteal);

            // AV_339 Templar Captain — Rush. After this attacks a minion, summon a 5/5 Defender with Taunt.
            Register(register, 70262, "AV_339", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion),
                        SingleTask = new SummonTask("AV_342t", SummonSide.RIGHT)
                    }
                });

            // AV_340 Brasswing — At the end of your turn, deal 2 damage to all enemies. Honorable Kill: Restore 4 Health to your hero.
            Register(register, 70261, "AV_340", card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            foreach (var e in EnemyCharacters(c)) DamageCharacter((IPlayable)s, e, 2);
                        })
                    }
                };
                SetHonorableKill(card, HkBrasswing);
            });

            // AV_341 Cavalry Horn — Weapon 3/2. Deathrattle: Summon the lowest Cost minion in your hand.
            Register(register, 70264, "AV_341", card =>
                card.Power = new Power
                {
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var minions = c.HandZone.OfType<Minion>().ToArray();
                        if (minions.Length == 0) return;
                        int low = minions.Min(m => m.Cost);
                        SummonFromHand(g, c, s, Pick(g, minions.Where(m => m.Cost == low).ToArray()));
                    })
                });

            // AV_342 Protect the Innocent — Summon a 5/5 Defender with Taunt. If your hero was healed this turn, summon another.
            Register(register, 70263, "AV_342", card =>
            {
                card.PoweredUpWhen(PoweredHeroHealedThisTurn);
                Spell(card, new CustomTask((g, c, s, t, stack) =>
                {
                    SummonCard(g, c, "AV_342t", s);
                    if (c.AmountHeroHealedThisTurn > 0) SummonCard(g, c, "AV_342t", s);
                }));
            });
            Register(register, 71151, "AV_342t");

            // AV_343 Stonehearth Vindicator — Battlecry: Draw a spell that costs (3) or less. It costs (0) this turn.
            Register(register, 70265, "AV_343", card =>
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = DrawWhere(g, c, p => p is Spell && p.Cost <= 3);
                        if (drawn is Playable playable)
                        {
                            CostRules.SetCostThisTurn(playable, 0);
                            GiveEnchant(g, s, playable, "AV_343e");
                        }
                    })
                });
            OneTurnEnchant(register, 71152, "AV_343e", Effects.SetCost(0));

            // AV_344 Dun Baldar Bridge — Objective: After you summon a minion, give it +2/+2. Lasts 3 turns.
            Register(register, 72807, "AV_344", card =>
                DeclarePassiveObjective(card, extraTrigger: new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventSource is Minion m && m.Zone == c.BoardZone)
                            GiveEnchant(g, s, m, "AV_344e");
                    })
                }));
            Enchant(register, 72819, "AV_344e", Effects.AttackHealth_N(2));

            // AV_345 Saidan the Scarlet — Rush. Whenever this minion gains Attack or Health, double that amount (wherever this is).
            Register(register, 72810, "AV_345", card =>
            {
                StatGainRules.DeclareListener(card, (owner, ev) =>
                {
                    if (_doublingSaidan || ev.Sender != owner) return;
                    if (ev.Attack <= 0 && ev.Health <= 0) return;
                    _doublingSaidan = true;
                    try
                    {
                        if (ev.Attack > 0) owner.AttackDamage += ev.Attack;
                        if (ev.Health > 0) owner.BaseHealth += ev.Health;
                    }
                    finally { _doublingSaidan = false; }
                });
            });

            // ONY_020 Stormwind Avenger — After you cast a spell on this minion, it gains +2 Attack.
            Register(register, 71244, "ONY_020", card =>
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                        SingleTask = new AddEnchantmentTask("ONY_020e", EntityType.SOURCE)
                    }
                });
            Enchant(register, 71256, "ONY_020e", Effects.Attack_N(2));

            // ONY_022 Battle Vicar — Battlecry: Discover a Holy spell.
            Register(register, 71248, "ONY_022", card =>
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("wild/ONY_022/v1",
                        new DiscoverThenContinueTask((g, c, s, stack) =>
                            DiscoverOffers(g, c, s, PoolDestination.Hand,
                                x => IsSpellSchool(x, HolySchool) && (HasClass(x, c.HeroClass) || HasClass(x, CardClass.NEUTRAL)))),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var picked = stack?.Playables?.FirstOrDefault();
                            if (picked != null && Generic.RemoveFromZone(c, picked))
                                Generic.AddHandPhase(c, picked);
                            stack?.Playables?.Clear();
                        }))
                });

            // ONY_027 Ring of Courage — Tradeable. Give a minion +1/+1. Repeat for each enemy minion.
            Register(register, 71253, "ONY_027", card => TargetMinion(card, new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion m)) return;
                int times = 1 + EnemyMinions(c).Length;
                for (int i = 0; i < times; i++) GiveEnchant(g, s, m, "ONY_027e");
            })));
            Enchant(register, 71663, "ONY_027e", Effects.AttackHealth_N(1));
        }
    }
}
