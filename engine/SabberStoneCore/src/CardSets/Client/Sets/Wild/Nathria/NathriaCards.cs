using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    /// <summary>
    /// Murder at Castle Nathria + Maw and Disorder (REVENDRETH, set 1691) native Wild card scripts.
    /// Registered through WildModules so they never enter StandardSets or legacy random pools.
    /// Note: REV_018 (WildModernIconsCards), REV_307, REV_308, REV_351, REV_505, REV_845 (CastleNathriaLowRiskCards),
    /// and REV_990e (LocationCards) are already registered on main and are not duplicated here.
    /// </summary>
    internal static partial class NathriaCards
    {
        internal const int SchoolNature = 4;
        internal const int SchoolShadow = 6;
        internal const GameTag ImpTag = (GameTag)1965;

        // Private payload keys (positive integers scoped to Nathria rules; never leaked in packets).
        internal const int OwnHandSampleKey = 169101;
        internal const int DarkveinSpellKey = 169102;
        internal const int KidnapPayloadKey = 169103;
        internal const int HalkiasSoulKey = 169104;
        internal const int MurlocClueKey = 169105;
        internal const int RelicCountKey = 169106;
        internal const int NathanosDeathKey = 169107;

        internal static readonly string[] BasicTotems = { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" };
        internal static readonly string[] Wildseeds = { "REV_360t", "REV_360t1", "REV_360t2" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            LichKingGuessRules.Register();
            PayloadRules.RegisterDeathTrackingConsumer("MAW_011");
            PayloadRules.RegisterCopyTrackingConsumer("MAW_023");
            PayloadRules.RegisterCopyTrackingConsumer("REV_011");
            PayloadRules.RegisterCopyTrackingConsumer("REV_246");
            PayloadRules.RegisterEntityReferenceCard("MAW_011e", 19, referenceTag: true, namesPublicEntity: true);
            PayloadRules.RegisterEntityReferenceCard("REV_310e", 19, referenceTag: true, namesPublicEntity: true);
            PayloadRules.RegisterEntityReferenceCard("REV_373e", 19);
            PayloadRules.RegisterEntityReferenceCard("REV_828e", 23);
            TurnQueueRules.RegisterMulliganHandConsumer("REV_022");
            ApplyDemonHunter(register);
            ApplyDruid(register);
            ApplyHunter(register);
            ApplyMage(register);
            ApplyPaladin(register);
            ApplyPriest(register);
            ApplyRogue(register);
            ApplyShaman(register);
            ApplyWarlock(register);
            ApplyWarrior(register);
            ApplyNeutral(register);
        }

        internal static void R(Action<int, string, Action<Card>> register, int dbf, string id, Action<Card> configure = null)
        {
            register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
        }

        internal static void Target(Card card, bool minion = false, bool optional = false,
            bool friendly = false, bool enemy = false, bool nonSelf = false, Race? race = null)
        {
            var reqs = new Dictionary<PlayReq, int>
            {
                [optional ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY] = 0
            };
            if (minion) reqs[PlayReq.REQ_MINION_TARGET] = 0;
            if (friendly) reqs[PlayReq.REQ_FRIENDLY_TARGET] = 0;
            if (enemy) reqs[PlayReq.REQ_ENEMY_TARGET] = 0;
            if (nonSelf) reqs[PlayReq.REQ_NONSELF_TARGET] = 0;
            if (race.HasValue) reqs[PlayReq.REQ_TARGET_WITH_RACE] = (int)race.Value;
            card.SetPlayRequirements(reqs);
        }

        internal static void SetPower(Card card, ISimpleTask task) => card.Power = new Power { PowerTask = task };
        internal static void SetDeath(Card card, ISimpleTask task) => card.Power = new Power { DeathrattleTask = task };
        internal static void SetEnchant(Card card, params IEffect[] effects) => card.Power = new Power { Enchant = new Enchant(effects) };
        internal static void SetTrigger(Card card, TriggerType type, TriggerSource origin, ISimpleTask task,
            SelfCondition condition = null, bool eitherTurn = false)
        {
            card.Power = new Power
            {
                Trigger = new Trigger(type)
                {
                    TriggerSource = origin,
                    Condition = condition,
                    EitherTurn = eitherTurn,
                    SingleTask = task
                }
            };
        }

        internal static void Buff(Game g, IEntity source, IEntity target, string enchantId, int num1 = -1, int num2 = -1)
        {
            if (target == null) return;
            Generic.AddEnchantmentBlock(g, Cards.FromId(enchantId), source as IPlayable, target, num1, num2);
        }

        internal static bool Alive(Minion m) =>
            m != null && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.ToBeDestroyed && !m.Untouchable;

        internal static Minion[] FriendlyBoard(Controller c) => c.BoardZone.Interactable.Where(Alive).ToArray();
        internal static Minion[] EnemyBoard(Controller c) => c.Opponent.BoardZone.Interactable.Where(Alive).ToArray();
        internal static Minion[] AllBoard(Game g) =>
            g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable).Where(Alive).ToArray();

        internal static ICharacter[] EnemyChars(Controller c) =>
            c.Opponent.BoardZone.Interactable.Where(Alive).Cast<ICharacter>().Append(c.Opponent.Hero).ToArray();

        internal static bool IsImp(Card c) => c != null && c[ImpTag] != 0;
        internal static bool IsImp(IPlayable p) => p is Minion && IsImp(p.Card);
        internal static bool IsRecruit(IPlayable p) => p is Minion && p.Card.Name == "Silver Hand Recruit";
        internal static bool IsTotem(IPlayable p) => p is Minion m && m.Card.IsRace(Race.TOTEM);
        internal static bool IsNoNeutrals(IPlayable p) =>
            !p.Controller.DeckZone.Any(e => !(e is Unknown) && e.Card.Class == CardClass.NEUTRAL);

        internal static T Pick<T>(Game g, IEnumerable<T> candidates) where T : class
        {
            var a = candidates.ToArray();
            if (a.Length == 0) return null;
            if (a.Length > 1) g.OnRandomHappened(true);
            return a.Length == 1 ? a[0] : a[g.Random.Next(a.Length)];
        }

        internal static T[] ShuffleOrder<T>(Game g, IEnumerable<T> candidates)
        {
            var array = candidates.ToArray();
            if (array.Length <= 1) return array;
            g.OnRandomHappened(true);
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = g.Random.Next(i + 1);
                var tmp = array[i];
                array[i] = array[j];
                array[j] = tmp;
            }
            return array;
        }

        internal static T[] PickDistinct<T>(Game g, IEnumerable<T> candidates, int count)
        {
            var list = candidates.ToList();
            if (list.Count <= count) return list.ToArray();
            g.OnRandomHappened(true);
            var chosen = new T[count];
            for (int i = 0; i < count; i++)
            {
                int idx = g.Random.Next(list.Count);
                chosen[i] = list[idx];
                list.RemoveAt(idx);
            }
            return chosen;
        }

        internal static void MarkOpponentCopy(IPlayable copy, Controller opponent, int originalEntityId = 0)
        {
            if (copy == null || opponent == null) return;
            copy[PayloadRules.CopySourceController] = opponent.PlayerId;
            if (originalEntityId != 0) copy[PayloadRules.Link] = originalEntityId;
        }

        internal static IPlayable AddHandCard(Controller c, IEntity source, Card card,
            bool fromOpponent = false, int originalEntityId = 0)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            if (fromOpponent) MarkOpponentCopy(entity, c.Opponent, originalEntityId);
            return Generic.AddHandPhase(c, entity) ? entity : null;
        }

        internal static Minion SummonCard(Game g, Controller c, IEntity source, Card card, int position = -1)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            Generic.SummonBlock(g, minion, position, source);
            return minion;
        }

        internal static Minion SummonId(Game g, Controller c, IEntity source, string cardId, int position = -1) =>
            SummonCard(g, c, source, Cards.FromId(cardId), position);

        internal static void GainRush(Minion m)
        {
            if (m == null) return;
            m.IsRush = true;
            if (m.Zone == m.Controller.BoardZone && m.NumAttacksThisTurn == 0 && !m.HasCharge)
            {
                m.AttackableByRush = true;
                m.IsExhausted = false;
            }
        }

        internal static void GainCharge(Minion m)
        {
            if (m == null) return;
            m.HasCharge = true;
            if (m.Zone == m.Controller.BoardZone && m.NumAttacksThisTurn == 0)
            {
                m.IsExhausted = false;
                m.AttackableByRush = false;
            }
        }

        internal static void ForcedAttack(Minion attacker, ICharacter target)
        {
            if (attacker == null || target == null || !Alive(attacker)) return;
            if (target is Minion tm && !Alive(tm)) return;
            if (target is Hero th && th.Health <= 0) return;
            Generic.ForcedAttack(attacker.Controller, attacker, target, false);
        }

        internal static void CostShift(Game g, Controller owner, IEntity source, Minion m, int delta)
        {
            if (!Alive(m)) return;
            int desired = Math.Max(0, m.Card.Cost + delta);
            var all = Cards.RandomPool(g, PoolDestination.Transform, source, owner).All
                .Where(c => c.Type == CardType.MINION).ToArray();
            var pool = all.Where(c => c.Cost == desired).ToArray();
            if (pool.Length == 0 && desired > 0)
            {
                int closest = all.Select(c => c.Cost).OrderBy(cost => Math.Abs(cost - desired)).FirstOrDefault();
                pool = all.Where(c => c.Cost == closest).ToArray();
            }
            var chosen = Pick(g, pool);
            if (chosen != null) Generic.TransformBlock(owner, chosen, m);
        }

        internal static IPlayable DrawWhere(Game g, Controller c, Func<IPlayable, bool> predicate)
        {
            var matches = c.DeckZone.Where(e => !(e is Unknown) && predicate(e)).ToArray();
            var picked = Pick(g, matches);
            return picked != null ? Generic.Draw(c, picked) : null;
        }

        internal static void SummonRandomBasicTotem(Game g, Controller c, IEntity source, int position = -1)
        {
            var id = Pick(g, BasicTotems);
            if (id != null) SummonId(g, c, source, id, position);
        }

        internal static Card[] FriendlyDeadMinions(Game g, Controller c, Func<Card, bool> filter = null)
        {
            var dead = g.HistoryFacts.Query.Deaths()
                .Where(f => f.ControllerId == c.Id && f.DefinitionKnown)
                .Select(f => f.Definition.ReadDefinition())
                .Where(card => card.Type == CardType.MINION && (filter == null || filter(card)))
                .ToArray();
            return dead;
        }

        internal static Card[] DistinctCards(IEnumerable<Card> cards)
        {
            var seen = new HashSet<Card>(CardIdentity.Comparer);
            var result = new List<Card>();
            foreach (var c in cards)
                if (c != null && seen.Add(c)) result.Add(c);
            return result.ToArray();
        }

        /// <summary>Samples up to <paramref name="max"/> real cards from <paramref name="owner"/>'s hand,
        /// storing their entity IDs briefly in PayloadRules so <see cref="BindOwnHandOffer"/> binds each
        /// Discover offer to its exact physical hand card via <see cref="DiscoverRealRules.BoundEntity"/>.</summary>
        internal static Card[] SampleOwnHand(Game g, Controller owner, IEntity source, int max = 3)
        {
            foreach (var old in PayloadRules.Entries(owner, OwnHandSampleKey)) PayloadRules.Remove(old);
            var hand = owner.HandZone.Where(e => e.Id != source.Id).ToArray();
            var picked = PickDistinct(g, hand, max);
            foreach (var entity in picked)
            {
                var entry = PayloadRules.StoreCard(owner, OwnHandSampleKey, entity.Card, 0);
                entry[PayloadRules.Link] = entity.Id;
            }
            return picked.Select(e => e.Card).ToArray();
        }

        internal static void BindOwnHandOffer(IEntity source, IPlayable offer)
        {
            DiscoverRealRules.PrepareDiscover(source, offer);
            var entries = PayloadRules.Entries(source.Controller, OwnHandSampleKey);
            if (entries.Length > 0)
            {
                offer[DiscoverRealRules.BoundEntity] = entries[0][PayloadRules.Link];
                PayloadRules.Remove(entries[0]);
            }
        }

        internal static IPlayable ResolveBoundEntity(Game g, IPlayable chosen)
        {
            if (chosen == null) return null;
            int id = chosen[DiscoverRealRules.BoundEntity];
            return id != 0 && g.IdEntityDic.TryGetValue(id, out var actual) ? actual : chosen;
        }

        /// <summary>Suspicious card Battlecry helper using native LichKingGuessRules (real opponent turn-start guess).</summary>
        internal static Power SuspiciousBattlecry(string recipeKey, Func<Game, Controller, IEntity, Card[]> poolFn)
        {
            return new Power
            {
                PowerTask = new DecisionBattlecryTask(recipeKey,
                    new DiscoverThenContinueTask(
                        (g, c, s, k) => LichKingGuessRules.OfferFromPool(g, c, s, k, poolFn(g, c, s)),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask(LichKingGuessRules.Pick))
            };
        }

        /// <summary>Accusation helper: attaches the accusation enchantment with accuser's PlayerId in ScriptTag1.</summary>
        internal static void RegisterAccusation(Action<int, string, Action<Card>> register,
            int spellDbf, string spellId, int enchantDbf, string enchantId,
            TriggerType triggerType, Func<Game, Enchantment, IPlayable, bool> shouldDestroy)
        {
            R(register, spellDbf, spellId, card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && Alive(m))
                        Buff(g, s, m, enchantId, num1: c.PlayerId);
                }));
            });
            R(register, enchantDbf, enchantId, card =>
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(triggerType)
                    {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (!(s is Enchantment e) || !(e.Target is Minion accused) || !Alive(accused)) return;
                            if (shouldDestroy(g, e, t)) accused.Destroy();
                        })
                    }
                };
            });
        }
    }
}
