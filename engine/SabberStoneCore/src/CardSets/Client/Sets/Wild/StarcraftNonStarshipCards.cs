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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Heroes of StarCraft mini-set (set 1935) non-Starship cards: Zerg, Protoss, and Neutral Grunty.
    /// Registered through WildModules so they stay out of StandardSets.
    /// Faction membership is read strictly from exported card tags (3457 Zerg, 3458 Terran, 3469 Protoss).
    /// </summary>
    internal static class StarcraftNonStarshipCards
    {
        internal const GameTag ZergTag = (GameTag)3457;
        internal const GameTag TerranTag = (GameTag)3458;
        internal const GameTag ProtossTag = (GameTag)3469;

        internal static readonly string[] CollectibleIds =
        {
            // Zerg (17)
            "SC_000", "SC_001", "SC_002", "SC_003", "SC_004", "SC_008", "SC_009", "SC_010",
            "SC_011", "SC_012", "SC_015", "SC_018", "SC_019", "SC_020", "SC_021", "SC_022", "SC_023",
            // Neutral (1)
            "SC_013",
            // Protoss (17)
            "SC_750", "SC_751", "SC_752", "SC_753", "SC_754", "SC_755", "SC_756", "SC_757",
            "SC_758", "SC_759", "SC_760", "SC_761", "SC_762", "SC_763", "SC_764", "SC_765", "SC_783"
        };

        private static readonly OfflinePoolFilter MurlocPool =
            new OfflinePoolFilter(Loader.DatedRules.MatchScope,
                classMode: PoolClassMode.Any, type: CardType.MINION, race: Race.MURLOC);

        internal static bool IsZergCard(Card card) => card != null && card[ZergTag] > 0;
        internal static bool IsTerranCard(Card card) => card != null && card[TerranTag] > 0;
        internal static bool IsProtossCard(Card card) => card != null && card[ProtossTag] > 0;

        internal static bool IsZerg(IEntity entity) => entity is IPlayable p && IsZergCard(p.Card);
        internal static bool IsTerran(IEntity entity) => entity is IPlayable p && IsTerranCard(p.Card);
        internal static bool IsProtoss(IEntity entity) => entity is IPlayable p && IsProtossCard(p.Card);

        private static bool IsTemplar(IEntity entity) =>
            entity is IPlayable p && (p.Card.Id == "SC_752" || p.Card.Id == "SC_765");

        private static bool AliveInteractable(Minion m) =>
            // untouchable-ok: helper explicitly excludes Untouchable and IsDormant minions
            m != null && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable && !m.IsDormant;

        private static ICharacter[] LivingEnemies(Controller c) =>
            c.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed)
                .Cast<ICharacter>()
                .Append(c.Opponent.Hero)
                .Where(ch => !ch.IsDead && !ch.ToBeDestroyed)
                .ToArray();

        private static void DealRandomEnemyHits(Game g, Controller c, IEntity s, int count, int damage)
        {
            for (int i = 0; i < count; i++)
            {
                var enemies = LivingEnemies(c);
                if (enemies.Length == 0) break;
                if (enemies.Length > 1) g.OnRandomHappened(true);
                var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                victim.TakeDamage((IPlayable)s, damage);
            }
        }

        private static void DamageAllEnemies(Controller c, IEntity s, int damage, bool spellDamage = false)
        {
            int amount = spellDamage ? Math.Max(0, damage + c.CurrentSpellPower) : damage;
            foreach (var enemy in LivingEnemies(c))
                enemy.TakeDamage((IPlayable)s, amount);
        }

        private static IPlayable AddCardToHand(Controller c, IEntity s, string cardId) =>
            AddCardToHand(c, s, Cards.FromId(cardId));

        private static IPlayable AddCardToHand(Controller c, IEntity s, Card card)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var created = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            return Generic.AddHandPhase.Invoke(c, created) ? created : null;
        }

        private static Minion SummonToken(Game g, Controller c, IEntity s, string cardId, int position = -1) =>
            SummonCard(g, c, s, Cards.FromId(cardId), position);

        private static Minion SummonCard(Game g, Controller c, IEntity s, Card card, int position = -1)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            Generic.SummonBlock.Invoke(g, minion, position, s);
            return minion.Zone == c.BoardZone ? minion : null;
        }

        private static IPlayable DrawMatching(Controller c, Func<IPlayable, bool> predicate)
        {
            var match = c.DeckZone.LastOrDefault(predicate);
            return match == null ? null : Generic.Draw(c, match);
        }

        internal static Card PickFactionCard(Game g, Controller c, IEntity s, CardType type,
            Func<Card, bool> predicate, PoolDestination destination = PoolDestination.Hand)
        {
            var pool = OfflineCardPools.Candidates(g, c.HeroClass,
                    new OfflinePoolFilter(Loader.DatedRules.MatchScope, classMode: PoolClassMode.Any, type: type),
                    s.Card.AssetId, destination, controller: c)
                .Where(predicate)
                .OrderBy(card => card.AssetId)
                .ToArray();
            if (pool.Length == 0) return null;
            if (pool.Length > 1) g.OnRandomHappened(true);
            return pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
        }

        private static bool WasPlayedForZero(Game g, Controller c, IEntity s)
        {
            var play = g.HistoryFacts.Query.Plays().LastOrDefault(f => f.EntityId == s.Id && f.ControllerId == c.Id);
            if (play != null) return play.PaidCost == 0;
            return s is IPlayable p && p.Cost == 0;
        }

        private static bool HasOtherFriendlyZerg(IPlayable p) =>
            p.Controller.BoardZone.Interactable.Any(m => m != p && IsZerg(m));

        private static bool HasFriendlyZerg(IPlayable p) =>
            p.Controller.BoardZone.Interactable.Any(IsZerg);

        private static bool IsZeroCost(IPlayable p) => p.Cost == 0;

        private static int RavageDamage(IPlayable p)
        {
            var c = p.Controller;
            int damage = 3 + (c?.BoardZone.Interactable.Count(m => !m.IsDead && IsZerg(m)) ?? 0);
            if (c?.Hero != null)
                damage = DamageArithmetic.Add(damage, c.Hero.HeroPowerDamage);
            int doubles = c?.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] ?? 0;
            if (doubles > 0)
                damage = DamageArithmetic.Double(damage, doubles);
            return Math.Max(0, damage);
        }

        private static int ColossusDamage(IPlayable p) =>
            1 + p.Game.HistoryFacts.Query.Casts()
                .Count(f => f.ControllerId == p.Controller.Id
                    && f.Outcome == HistoryCastOutcome.Completed
                    && f.DefinitionKnown
                    && IsProtossCard(f.Definition.ReadDefinition()));

        private static void ShiftLarva(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is IPlayable larva) || larva.Zone != c.HandZone) return;
            var next = PickFactionCard(g, c, larva, CardType.MINION,
                card => IsZergCard(card) && card.Id != "SC_003" && !card.IsSameCardAs(larva.Card),
                PoolDestination.Hand);
            if (next == null) return;
            var shifted = Generic.ChangeEntityBlock(c, larva, next, false);
            if (shifted != null && shifted.Zone == c.HandZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("SC_003te"), shifted, shifted);
        }

        private static void ResolveTemplarMerge(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion existing) || !(t is Minion played)) return;
            if (!AliveInteractable(existing) || !AliveInteractable(played) || existing == played) return;
            if (!IsTemplar(existing) || !IsTemplar(played)) return;

            Generic.RemoveMinionFromGame(played);
            int slot = existing.ZonePosition;
            Generic.RemoveMinionFromGame(existing);
            int clampedSlot = Math.Min(slot, c.BoardZone.SlotCount);
            SummonToken(g, c, existing, "SC_671t1", clampedSlot);
            g.DeathProcessingAndAuraUpdate();
        }

        private static void ApplyDoubleDamage(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.CurrentEventData != null && g.CurrentEventData.EventNumber > 0)
                g.CurrentEventData.EventNumber = DamageArithmetic.Double(g.CurrentEventData.EventNumber, 1);
        }

        private static void SafeEffectAttack(Game g, Controller c, Minion attacker, ICharacter victim)
        {
            var saved = g.CurrentEventData;
            try { Generic.AttackBlock(c, attacker, victim, true, false); }
            finally { g.CurrentEventData = saved; }
        }

        private static void SummonAndAttackRandomEnemies(Game g, Controller c, IEntity s, string tokenId, int count)
        {
            var summoned = new List<Minion>();
            for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
            {
                var m = SummonToken(g, c, s, tokenId);
                if (m != null) summoned.Add(m);
            }
            foreach (var attacker in summoned)
            {
                if (!AliveInteractable(attacker)) continue;
                var enemies = LivingEnemies(c);
                if (enemies.Length == 0) break;
                if (enemies.Length > 1) g.OnRandomHappened(true);
                var victim = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
                SafeEffectAttack(g, c, attacker, victim);
            }
        }

        private static bool HasEnemyMinionTarget(Controller c) =>
            c.Opponent.BoardZone.Interactable.Any(m =>
                !m.IsDead && !m.ToBeDestroyed && !m.HasStealth && !m.IsImmune && !m.CantBeTargetedByOpponents);

        private const int GruntyMurlocsKey = 34013;

        private static Minion NextAliveGruntyMurloc(Game g, Controller c, IEntity s)
        {
            foreach (var entry in PayloadRules.Entries(s, GruntyMurlocsKey))
            {
                int id = entry[PayloadRules.Value];
                if (g.IdEntityDic.TryGetValue(id, out var target)
                    && target is Minion m && AliveInteractable(m) && m.Controller == c && m[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0)
                    return m;
            }
            return null;
        }

        private sealed class GruntyGuardTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source,
                in IPlayable target, in TaskStack stack = null) =>
                NextAliveGruntyMurloc(game, controller, source) != null && HasEnemyMinionTarget(controller)
                    ? TaskState.COMPLETE
                    : TaskState.STOP;
        }

        private static void RegisterGrunty(Action<int, string, Action<Card>> register)
        {
            var summon = EffectContext.Task(ctx => ctx.RunLegacy(new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 4 && !c.BoardZone.IsFull; i++)
                {
                    var picked = OfflineCardPools.Pick(g, MurlocPool, c.HeroClass, 113249, PoolDestination.Summon, c);
                    if (picked == null) break;
                    var m = SummonCard(g, c, s, picked);
                    if (m != null)
                    {
                        m[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
                        PayloadRules.StoreValue(s, GruntyMurlocsKey, m.Id);
                    }
                }
                g.DeathProcessingAndAuraUpdate();
            })));

            var guard = EffectContext.Task(ctx => ctx.RunLegacy(new GruntyGuardTask()));

            var choose = new SelectEntityThenContinueTask(
                new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, cardType: CardType.MINION,
                    ifEmpty: EmptySelectorAction.StopRecipe));

            var shoot = EffectContext.Task(ctx =>
            {
                if (ctx.LastChosenEntityId == 0) return TaskState.STOP;
                return ctx.RunLegacy(new CustomTask((g, c, s, t, stack) =>
                {
                    var shooter = NextAliveGruntyMurloc(g, c, s);
                    if (shooter == null) return;
                    shooter[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                    if (t is Minion enemy && !enemy.IsDead && !enemy.ToBeDestroyed)
                    {
                        SafeEffectAttack(g, c, shooter, enemy);
                        g.DeathProcessingAndAuraUpdate();
                    }
                }), ctx.LastChosenEntityId);
            });

            register(113249, "SC_013", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/SC_013/v1",
                        summon,
                        guard, choose, shoot,
                        guard, choose, shoot,
                        guard, choose, shoot,
                        guard, choose, shoot)
                };
            });
        }

        private static Trigger ArchonMergeTrigger() =>
            new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.MINIONS,
                Condition = new SelfCondition(IsTemplar),
                SingleTask = new CustomTask(ResolveTemplarMerge)
            };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void R(int dbfId, string id, Action<Card> configure = null)
            {
                register(dbfId, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            void Target(Card card, bool minion = false, bool friendly = false, bool enemy = false, bool optional = false)
            {
                var reqs = new Dictionary<PlayReq, int>
                {
                    [optional ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY] = 0
                };
                if (minion) reqs[PlayReq.REQ_MINION_TARGET] = 0;
                if (friendly) reqs[PlayReq.REQ_FRIENDLY_TARGET] = 0;
                if (enemy) reqs[PlayReq.REQ_ENEMY_TARGET] = 0;
                card.SetPlayRequirements(reqs);
            }

            // =====================================================================
            // ZERG (17 collectible + tokens/enchantments)
            // =====================================================================

            // SC_000 Spawning Pool (1, Location, 2 dur): Get a 1/1 Zergling. Deathrattle: Your Zerg minions have Rush this turn.
            R(112799, "SC_000", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) => AddCardToHand(c, s, "SC_010"))
                },
                DeathrattleTask = new AddEnchantmentTask("SC_000te", EntityType.CONTROLLER)
            });
            R(112803, "SC_000te", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD, "SC_000te2") { Condition = new SelfCondition(IsZerg) },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            R(113656, "SC_000te2", card => card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            });

            // SC_001 Baneling Barrage (1, Spell): Get a 1/1 Baneling that explodes. If you control a Zerg minion, get another Baneling.
            R(112812, "SC_001", card =>
            {
                card.PoweredUpWhen(HasFriendlyZerg);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        AddCardToHand(c, s, "SC_019t");
                        if (c.BoardZone.Interactable.Any(IsZerg))
                            AddCardToHand(c, s, "SC_019t");
                    })
                };
            });
            // SC_019t Baneling (1, 1/1): Deathrattle: Deal damage equal to this minion's Attack to all enemy minions.
            R(113666, "SC_019t", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion me)) return;
                    int dmg = Math.Max(0, me.AttackDamage);
                    foreach (var enemy in c.Opponent.BoardZone.Interactable)
                        if (!enemy.IsDead && !enemy.ToBeDestroyed)
                            enemy.TakeDamage(me, dmg);
                })
            });

            // SC_002 Infestor (3, 4/2): Deathrattle: Your Zerg minions have +1 Attack for the rest of the game.
            R(112830, "SC_002", card => card.Power = new Power
            {
                DeathrattleTask = new AddEnchantmentTask("SC_002e", EntityType.CONTROLLER)
            });
            R(112832, "SC_002e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD, "SC_002e2") { Condition = new SelfCondition(IsZerg) }
            });
            R(113566, "SC_002e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1))
            });

            // SC_003 Hive Queen (3, 2/5): At the end of your turn, get a Larva that transforms into random Zerg minions.
            R(112834, "SC_003", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) => AddCardToHand(c, s, "SC_003t"))
                }
            });
            // SC_003t Larva (1, 1/1): Each turn this is in your hand, transform it into a random Zerg minion.
            R(113569, "SC_003t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask(ShiftLarva)
                }
            });
            R(113571, "SC_003te", card =>
            {
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    RetainInHeldForm = true,
                    Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.PLAY,
                        SingleTask = new CustomTask(ShiftLarva)
                    }
                };
            });

            // SC_004 Kerrigan, Queen of Blades (7, Hero, 5 Armor): Battlecry: Summon two 2/5 Hive Queens. Deal 3 damage to all enemies.
            R(112846, "SC_004", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    SummonToken(g, c, s, "SC_003");
                    SummonToken(g, c, s, "SC_003");
                    DamageAllEnemies(c, s, 3);
                })
            });
            // SC_004hp Ravage (2, Hero Power): Deal $@ damage randomly split among all enemies. (Improved by Zerg minions you control!)
            R(112847, "SC_004hp", card =>
            {
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, RavageDamage);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        DealRandomEnemyHits(g, c, s, RavageDamage((IPlayable)s), 1))
                };
            });

            // SC_008 Hydralisk (3, 4/2): Battlecry: Deal 2 damage to a random enemy. Repeat for each other Zerg minion you control.
            R(112859, "SC_008", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int hits = 1 + c.BoardZone.Interactable.Count(m => m != s && IsZerg(m));
                    DealRandomEnemyHits(g, c, s, hits, 2);
                })
            });

            // SC_009 Lurker (4, 2/6): After a friendly minion attacks, deal 1 damage to a random enemy (or 2 if your minion is a Zerg).
            R(112862, "SC_009", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool zerg = g.CurrentEventData?.EventSource is IPlayable attacker && IsZerg(attacker);
                        DealRandomEnemyHits(g, c, s, 1, zerg ? 2 : 1);
                    })
                }
            });

            // SC_010 Zergling (1, 1/1): Battlecry: Summon a 1/1 Zergling.
            R(112867, "SC_010", card => card.Power = new Power
            {
                PowerTask = new SummonTask("SC_010", SummonSide.RIGHT)
            });

            // SC_011 Creep Tumor (2, Objective Spell): Your Zerg minions have +1 Attack and Rush. Lasts 3 turns.
            R(112869, "SC_011", card =>
            {
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) =>
                {
                    if (s is IPlayable obj) obj.OngoingEffect?.Remove();
                }));
                card.Power.Aura = new Aura(AuraType.BOARD, "SC_011e") { Condition = new SelfCondition(IsZerg) };
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var installed = ObjectiveRules.Install((Spell)s);
                    if (installed != null && installed.OngoingEffect == null)
                    {
                        installed.Power.Aura.Activate(installed);
                        g.AuraUpdate();
                    }
                });
            });
            R(112871, "SC_011e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            });

            // SC_012 Roach (2, 2/2): When you draw this, get a copy of it. Battlecry: If you control another Zerg minion, gain +1/+2.
            R(112872, "SC_012", card =>
            {
                card.PoweredUpWhen(HasFriendlyZerg);
                card.Power = new Power
                {
                    TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.HandZone.IsFull)
                            Generic.Copy(c, s, (IPlayable)s, Zone.HAND);
                    }),
                    PowerTask = ComplexTask.Conditional(new SelfCondition(HasOtherFriendlyZerg),
                        new AddEnchantmentTask("SC_012e", EntityType.SOURCE))
                };
            });
            R(118189, "SC_012e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2))
            });

            // SC_015 Nydus Worm (3, Spell): Draw two Zerg cards. They cost (1) less.
            R(113576, "SC_015", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var drawn = DrawMatching(c, IsZerg);
                        if (drawn is Playable playable && drawn.Zone == c.HandZone)
                            CostRules.AddModifier(playable, EffectOperator.SUB, 1);
                    }
                })
            });

            // SC_018 Viper (4, 5/3): Battlecry: Summon a minion from your opponent's hand. Your other Zerg minions gain Reborn and attack it.
            R(113663, "SC_018", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var opponent = c.Opponent;
                    var handMinions = opponent.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                    if (handMinions.Length == 0 || opponent.BoardZone.IsFull) return;
                    if (handMinions.Length > 1) g.OnRandomHappened(true);
                    var chosen = handMinions.Length == 1 ? handMinions[0] : handMinions[g.Random.Next(handMinions.Length)];
                    if (!(opponent.HandZone.Remove(chosen) is Minion pulled)) return;
                    Generic.SummonBlock.Invoke(g, pulled, -1, s);
                    if (pulled.Zone != opponent.BoardZone) return;

                    foreach (var zerg in c.BoardZone.Interactable.Where(m => m != s && IsZerg(m)).ToArray())
                    {
                        zerg[GameTag.REBORN] = 1;
                        if (AliveInteractable(zerg) && AliveInteractable(pulled))
                            SafeEffectAttack(g, c, zerg, pulled);
                    }
                })
            });

            // SC_019 Ultralisk Cavern (3, Location, 3 dur): Deal 1 damage to all enemies. Deathrattle: Summon an 8/8 Ultralisk with Rush.
            R(113664, "SC_019", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) => DamageAllEnemies(c, s, 1))
                },
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var loc = s as BoardObject;
                    int slot = Math.Min(loc?.LastBoardPosition ?? c.BoardZone.SlotCount, c.BoardZone.SlotCount);
                    SummonToken(g, c, s, "SC_006", slot);
                })
            });
            // SC_006 Ultralisk (8, 8/8, Rush)
            R(112854, "SC_006");

            // SC_020 Consume (1, Spell): Remove 1 Durability from a friendly location to restore 8 Health to your hero.
            R(113667, "SC_020", card =>
            {
                card.PlayAvailabilityPredicate = (c, _) => LocationRules.FriendlyTargets(c).Length != 0;
                card.Power = new Power
                {
                    BattlecryLocationTarget = LocationTargetKind.FriendlyLocation,
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var loc = t as BoardObject
                            ?? (g.IdEntityDic.TryGetValue(((IPlayable)s).CardTarget, out var e) ? e as BoardObject : null);
                        if (loc == null && ((IPlayable)s).CardTarget == 0)
                        {
                            var friendly = LocationRules.FriendlyTargets(c);
                            if (friendly.Length != 0) loc = friendly[g.Random.Next(friendly.Length)];
                        }
                        if (!LocationRules.ValidFriendlyTarget(c, loc)) return;
                        loc[GameTag.DAMAGE] += 1;
                        if (loc.Durability <= 0) loc.Destroy();
                        g.DeathProcessingAndAuraUpdate();
                        new HealTask(8, EntityType.HERO).Process(g, c, s, null, stack);
                    })
                };
            });

            // SC_021 Evolution Chamber (2, Spell): Give your minions +1 Attack. Give your Zerg an extra +1/+1.
            R(113671, "SC_021", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    foreach (var m in c.BoardZone.Interactable)
                        Generic.AddEnchantmentBlock(g, Cards.FromId(IsZerg(m) ? "SC_021e" : "SC_021e2"), (IPlayable)s, m);
                })
            });
            R(113705, "SC_021e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1))
            });
            R(114028, "SC_021e2", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1))
            });

            // SC_022 Mutalisk (4, 5/2): Also damages minions next to whomever this attacks (and the enemy hero if a neighbor is missing).
            R(113672, "SC_022", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Minion me) || !(g.CurrentEventData?.EventTarget is Minion defender)) return;
                        int dmg = Math.Max(0, me.AttackDamage);
                        if (dmg <= 0) return;
                        var adjacent = defender.GetAdjacentMinions();
                        foreach (var next in adjacent)
                            if (!next.IsDead && !next.ToBeDestroyed)
                                next.TakeDamage(me, dmg);
                        if (adjacent.Length < 2 && !c.Opponent.Hero.IsDead)
                            c.Opponent.Hero.TakeDamage(me, dmg);
                    })
                }
            });

            // SC_023 Spine Crawler (2, 1/6, Taunt): Can't attack. Has +3 Attack if you control a location.
            R(113673, "SC_023", card =>
            {
                card.Power = new Power
                {
                    Aura = new MultiAura(
                        new AdaptiveEffect(new SelfCondition(_ => true), GameTag.CANT_ATTACK),
                        new Aura(AuraType.SELF, Effects.Attack_N(3))
                        {
                            Condition = new SelfCondition(p =>
                                p.Controller.BoardZone.HasLocations &&
                                p.Controller.BoardZone.GetLocations().Any(l => !l.ToBeDestroyed)),
                            Restless = true
                        })
                };
            });

            // =====================================================================
            // NEUTRAL (1 collectible)
            // =====================================================================

            // SC_013 Grunty (8, 3/4, Murloc): Battlecry: Summon four random Murlocs, then shoot them at enemy minions. (You pick the targets!)
            RegisterGrunty(register);

            // =====================================================================
            // PROTOSS (17 collectible + tokens/enchantments)
            // =====================================================================

            // SC_750 Chrono Boost (4, Spell): Draw 2 Protoss cards. Summon a 3/4 Zealot with Charge.
            R(113163, "SC_750", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2; i++) DrawMatching(c, IsProtoss);
                    SummonToken(g, c, s, "SC_751t");
                })
            });

            // SC_751 Warp Gate (4, Location, 3 dur): Your next Protoss minion costs (3) less.
            R(113164, "SC_751", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = new AddEnchantmentTask("SC_751e", EntityType.CONTROLLER)
                }
            });
            R(118200, "SC_751e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                {
                    Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && IsProtoss(p))
                },
                Trigger = new Trigger(TriggerType.PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(IsProtoss),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            // SC_751t Zealot (3, 3/4, Charge)
            R(113732, "SC_751t");

            // SC_752 Dark Templar (6, 5/3, Stealth): Battlecry: Destroy an enemy minion. Play another Templar to merge into an Archon!
            R(113165, "SC_752", card =>
            {
                Target(card, minion: true, enemy: true, optional: true);
                card.Power = new Power
                {
                    PowerTask = new DestroyTask(EntityType.TARGET),
                    Trigger = ArchonMergeTrigger()
                };
            });

            // SC_765 High Templar (6, 3/5): Battlecry: Deal 2 damage to all enemies. Play another Templar to merge into an Archon!
            R(113739, "SC_765", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => DamageAllEnemies(c, s, 2)),
                Trigger = ArchonMergeTrigger()
            });

            // SC_671t1 Archon (8, 8/8): At the end of your turn, deal 8 damage to the enemy hero and 2 damage to their minions.
            R(113202, "SC_671t1", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.Opponent.Hero.IsDead)
                            c.Opponent.Hero.TakeDamage((IPlayable)s, 8);
                        foreach (var enemy in c.Opponent.BoardZone.Interactable)
                            if (!enemy.IsDead && !enemy.ToBeDestroyed)
                                enemy.TakeDamage((IPlayable)s, 2);
                    })
                }
            });

            // SC_753 Photon Cannon (2, Spell): Deal 3 damage. If this kills a minion, your Protoss minions cost (1) less this game.
            R(113168, "SC_753", card =>
            {
                Target(card);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is ICharacter target)) return;
                        new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, target, stack);
                        if (target is Minion m && (m.IsDead || m.ToBeDestroyed || m.Health <= 0))
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SC_755e"), (IPlayable)s, c);
                    })
                };
            });

            // SC_754 Artanis (7, Hero, 5 Armor): Battlecry: Summon two 3/4 Zealots with Charge. Your Protoss minions cost (2) less this game.
            R(113171, "SC_754", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    SummonToken(g, c, s, "SC_751t");
                    SummonToken(g, c, s, "SC_751t");
                    Generic.AddEnchantmentBlock(g, Cards.FromId("SC_755e"), (IPlayable)s, c);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("SC_755e"), (IPlayable)s, c);
                })
            });
            // SC_754p Twin Blades (2, Hero Power): Give a friendly minion and your hero +1 Attack this turn and Divine Shield.
            R(113172, "SC_754p", card =>
            {
                Target(card, minion: true, friendly: true, optional: true);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Minion m && AliveInteractable(m))
                        {
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SC_754e"), (IPlayable)s, m);
                            m.HasDivineShield = true;
                        }
                        Generic.AddEnchantmentBlock(g, Cards.FromId("SC_754e"), (IPlayable)s, c.Hero);
                        c.Hero[GameTag.DIVINE_SHIELD] = 1;
                    })
                };
            });
            R(113734, "SC_754e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true }
            });

            // SC_755 Construct Pylons (0, Spell): Your next Protoss card this turn costs (2) less.
            R(113173, "SC_755", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("SC_755e2", EntityType.CONTROLLER)
            });
            // SC_755e Psionic Power: Your Protoss minions cost (1) less this game.
            R(113235, "SC_755e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && IsProtoss(p))
                }
            });
            // SC_755e2 Psionic Matrix: Your next Protoss card this turn costs (2) less.
            R(118197, "SC_755e2", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(IsProtoss)
                },
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(IsProtoss),
                        SingleTask = RemoveEnchantmentTask.Task
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    })
            });

            // SC_756 Carrier (12, 2/14, Mech): At the end of your turn, summon four 4/1 Interceptors that attack random enemies.
            R(113174, "SC_756", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                        SummonAndAttackRandomEnemies(g, c, s, "SC_756t", 4))
                }
            });
            // SC_756t Interceptor (2, 4/1, Mech)
            R(113175, "SC_756t");

            // SC_757 Hallucination (1, Spell): Summon a copy of a friendly Protoss minion. It takes double damage.
            R(113176, "SC_757", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0,
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0,
                    [PlayReq.REQ_MINION_TARGET] = 0,
                    [PlayReq.REQ_NUM_MINION_SLOTS] = 1
                });
                card.SourceTargetingPredicate = (src, target) => IsProtoss(target);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Minion m) || c.BoardZone.IsFull) return;
                        var copy = Generic.Copy(c, s, m, Zone.PLAY, zonePosition: m.ZonePosition + 1) as Minion;
                        if (copy != null && copy.Zone == c.BoardZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("SC_757e"), (IPlayable)s, copy);
                    })
                };
            });
            R(113737, "SC_757e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    FastExecution = true,
                    SingleTask = new CustomTask(ApplyDoubleDamage)
                }
            });

            // SC_758 Colossus (12, 9/4, Mech): Battlecry: Deal @ damage to all enemies, twice. (Improved by Protoss spells you cast this game!)
            R(113177, "SC_758", card =>
            {
                card.ConsumesHistory = true;
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, ColossusDamage);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int dmg = ColossusDamage((IPlayable)s);
                        DamageAllEnemies(c, s, dmg);
                        DamageAllEnemies(c, s, dmg);
                    })
                };
            });

            // SC_759 Shield Battery (2, Spell): Gain 6 Armor. Your next Protoss spell costs (2) less.
            R(113178, "SC_759", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new ArmorTask(6),
                    new AddEnchantmentTask("SC_759e", EntityType.CONTROLLER))
            });
            R(118216, "SC_759e", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL && IsProtoss(p))
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL && IsProtoss(p)),
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // SC_760 Resonance Coil (3, Spell): Deal 5 damage to a minion. Get a random Protoss spell.
            R(113181, "SC_760", card =>
            {
                Target(card, minion: true);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(5, EntityType.TARGET, true),
                        new CustomTask((g, c, s, t, stack) =>
                            AddCardToHand(c, s, PickFactionCard(g, c, s, CardType.SPELL, IsProtossCard))))
                };
            });

            // SC_761 Blink (2, Spell): Draw a Protoss minion. Combo: It costs (2) less.
            R(113192, "SC_761", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    DrawMatching(c, p => p.Card.Type == CardType.MINION && IsProtoss(p))),
                ComboTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var drawn = DrawMatching(c, p => p.Card.Type == CardType.MINION && IsProtoss(p));
                    if (drawn is Playable playable && drawn.Zone == c.HandZone)
                        CostRules.AddModifier(playable, EffectOperator.SUB, 2);
                })
            });

            // SC_762 Mothership (12, 10/10, Taunt, Mech): Battlecry and Deathrattle: Get two random Protoss minions.
            var twoProtoss = new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    AddCardToHand(c, s, PickFactionCard(g, c, s, CardType.MINION, IsProtossCard));
            });
            R(113203, "SC_762", card => card.Power = new Power
            {
                PowerTask = twoProtoss,
                DeathrattleTask = twoProtoss
            });

            // SC_763 Immortal (7, 5/8, Taunt, Divine Shield, Mech): Battlecry: Spend 4 Mana to double this minion's stats.
            R(113735, "SC_763", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (!(s is Minion me) || c.RemainingMana < 4) return;
                    Generic.SpendMana(c, me, 4);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("SC_763e"), me, me,
                        Math.Max(0, me.AttackDamage), Math.Max(0, me.Health), 0);
                })
            });
            R(118196, "SC_763e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });

            // SC_764 Sentry (2, 2/2, Lifesteal, Mech): Deathrattle: Your Protoss minions cost (1) less this game.
            R(113738, "SC_764", card => card.Power = new Power
            {
                DeathrattleTask = new AddEnchantmentTask("SC_755e", EntityType.CONTROLLER)
            });

            // SC_783 Void Ray (3, 3/2, Rush, Divine Shield, Mech): Battlecry: If this costs (0), gain +2/+2.
            R(113733, "SC_783", card =>
            {
                card.PoweredUpWhen(IsZeroCost);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => WasPlayedForZero(p.Game, p.Controller, p)),
                        new AddEnchantmentTask("SC_783e", EntityType.SOURCE))
                };
            });
            R(118198, "SC_783e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(2))
            });
        }
    }
}
