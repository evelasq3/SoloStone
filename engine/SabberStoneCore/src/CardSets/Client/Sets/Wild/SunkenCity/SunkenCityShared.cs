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

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class SunkenCity
    {
        internal enum SpellSchool { NONE = 0, ARCANE = 1, FIRE = 2, FROST = 3, NATURE = 4, HOLY = 5, SHADOW = 6, FEL = 7 }

        internal const GameTag AbyssalCurseCountTag = (GameTag)31090;
        internal const GameTag OkaniCounterChoiceTag = (GameTag)31091;
        internal const GameTag NazjarCostDiscountTag = (GameTag)31092;
        internal const GameTag SirenExpectsSpellTag = (GameTag)31093;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ThroneOfTheTides(register);
            ClassCardsA(register);
            ClassCardsB(register);
            NeutralCards(register);
        }

        internal static bool HasPoisonousSpells(Controller controller) =>
            controller?.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_946e") == true;

        internal static void R(Action<int, string, Action<Card>> register, int dbf, string id, Action<Card> configure = null)
            => register(dbf, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
                if (card.Type == CardType.ENCHANTMENT && card.Power == null) card.Power = new Power();
            });

        internal static void Target(Card card, bool minion = false, bool optional = false, bool friendly = false, bool enemy = false)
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

        internal static void Power(Card card, ISimpleTask task) => card.Power = new Power { PowerTask = task };
        internal static void Death(Card card, ISimpleTask task) => card.Power = new Power { DeathrattleTask = task };
        internal static void Triggered(Card card, TriggerType type, TriggerSource origin, ISimpleTask task,
            TriggerActivation activation = TriggerActivation.PLAY, SelfCondition condition = null)
            => card.Power = new Power
            {
                Trigger = new Trigger(type)
                {
                    TriggerSource = origin,
                    TriggerActivation = activation,
                    Condition = condition,
                    SingleTask = task
                }
            };
        internal static void Enchant(Card card, params IEffect[] effects) => card.Power = new Power { Enchant = new Enchant(effects) };
        internal static IEffect Keyword(GameTag tag) => new Effect(tag, EffectOperator.SET, 1);
        internal static IEffect SpellDmg(int n) => new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, n);

        internal static void Buff(Game g, IEntity s, IEntity target, string id, int num1 = 0, int num2 = 0)
            => Generic.AddEnchantmentBlock(g, Cards.FromId(id), (IPlayable)s, target, num1, num2);
        internal static ISimpleTask Grant(string id, EntityType target) => new AddEnchantmentTask(id, target);
        internal static ISimpleTask Dmg(int n, EntityType target, bool spell = false) => new DamageTask(n, target, spell);

        internal static T Pick<T>(Game g, IEnumerable<T> candidates) where T : class
        {
            var a = candidates.ToArray();
            if (a.Length == 0) return null;
            if (a.Length > 1) g.OnRandomHappened(true);
            return a.Length == 1 ? a[0] : a[g.Random.Next(a.Length)];
        }

        internal static List<T> PickMany<T>(Game g, IEnumerable<T> candidates, int count) where T : class
        {
            var pool = candidates.ToList();
            var picked = new List<T>(Math.Min(count, pool.Count));
            while (picked.Count < count && pool.Count > 0)
            {
                if (pool.Count > 1) g.OnRandomHappened(true);
                int idx = pool.Count == 1 ? 0 : g.Random.Next(pool.Count);
                picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picked;
        }

        internal static bool Alive(Minion m) => m != null && m.Zone == m.Controller.BoardZone && !m.IsDead && !m.Untouchable;

        internal static bool IsUntouchableChar(ICharacter ch) => ch is Minion m && m.Untouchable;
        internal static IEnumerable<Minion> FriendlyMinions(Controller c) => c.BoardZone.Interactable.Where(Alive);
        internal static IEnumerable<Minion> EnemyMinions(Controller c) => c.Opponent.BoardZone.Interactable.Where(Alive);
        internal static IEnumerable<Minion> AllMinions(Controller c) => FriendlyMinions(c).Concat(EnemyMinions(c));
        internal static IEnumerable<ICharacter> Enemies(Controller c) => EnemyMinions(c).Cast<ICharacter>().Append(c.Opponent.Hero);
        internal static IEnumerable<ICharacter> Friendlies(Controller c) => FriendlyMinions(c).Cast<ICharacter>().Append(c.Hero);

        internal static bool IsRace(IPlayable p, Race race) => p?.Card != null && p.Card.IsRace(race);
        internal static bool IsRaceCard(Card c, Race race) => c != null && c.IsRace(race);
        internal static bool IsSchoolSpell(IPlayable p, SpellSchool school)
            => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == (int)school;
        internal static bool IsSchoolSpellCard(Card c, SpellSchool school)
            => c != null && c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == (int)school;

        internal static bool IsColossalCard(Card c)
            => c != null && c.Type == CardType.MINION && (c[(GameTag)2247] > 0 || c.ColossalAppendageIds != null && c.ColossalAppendageIds.Count > 0);

        internal static IPlayable Give(Controller c, IEntity s, Card card, int position = -1)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
            return Generic.AddHandPhaseAt(c, entity, position) ? entity : null;
        }

        internal static IPlayable SummonCard(Game g, Controller c, IEntity s, string cardId, int position = -1)
        {
            if (c.BoardZone.IsFull) return null;
            var m = (Minion)Entity.FromCard(c, Cards.FromId(cardId), new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.SummonBlock(g, m, position, s);
            return m;
        }

        // DeckZone index 0 is the bottom (DredgeRules.Offers uses DeckZone.Take(3)); Add() without index puts on top.
        internal static IPlayable PutOnBottom(Controller c, IEntity source, Card card)
        {
            if (card == null || c.DeckZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
            c.DeckZone.Add(entity, 0);
            return entity;
        }

        internal static void PutMinionOnBottom(Controller dest, Minion m, IEntity source)
        {
            if (m == null || m.Zone == null) return;
            var card = m.Card;
            var oldOwner = m.Controller;
            m.Zone.Remove(m);
            oldOwner.SetasideZone.Add(m);
            if (!dest.DeckZone.IsFull)
            {
                var copy = Entity.FromCard(dest, card, new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
                dest.DeckZone.Add(copy, 0);
            }
        }

        internal static IPlayable DrawWhere(Game g, Controller c, Func<IPlayable, bool> predicate, int count = 1)
        {
            IPlayable last = null;
            for (int i = 0; i < count; i++)
            {
                var match = Pick(g, c.DeckZone.Where(predicate));
                if (match == null) break;
                last = Generic.Draw(c, match);
                if (last == null) break;
            }
            return last;
        }

        internal static Minion SummonFromDeck(Game g, Controller c, IEntity source, Func<IPlayable, bool> predicate)
        {
            if (c.BoardZone.IsFull) return null;
            var match = Pick(g, c.DeckZone.Where(p => p is Minion && predicate(p)));
            if (!(match is Minion m)) return null;
            Generic.RemoveFromZone(c, m);
            Generic.SummonBlock(g, m, -1, source);
            return m;
        }

        internal static void DamageAll(IEntity source, IEnumerable<ICharacter> targets, int amount, bool isSpell = false)
        {
            if (amount <= 0) return;
            foreach (var ch in targets.ToArray())
            {
                if (ch != null && !ch.IsDead && !IsUntouchableChar(ch))
                    Generic.DamageCharFunc((IPlayable)source, ch, amount, isSpell);
            }
        }

        internal static void SplitDamage(Game g, Controller c, IEntity source, Func<IEnumerable<ICharacter>> pool, int hits, bool isSpell = false)
        {
            for (int i = 0; i < hits; i++)
            {
                var target = Pick(g, pool().Where(ch => ch != null && !ch.IsDead && !IsUntouchableChar(ch) && ch.Health > 0));
                if (target == null) return;
                Generic.DamageCharFunc((IPlayable)source, target, 1, isSpell);
            }
        }

        internal static IReadOnlyList<Card> RandomPool(Game g, Controller c, IEntity s, Func<Card, bool> filter)
            => Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(filter).ToArray();

        internal static IReadOnlyList<Card> ColossalPool(Game g, Controller c, IEntity s)
        {
            var pool = RandomPool(g, c, s, IsColossalCard);
            if (pool.Count >= 3) return pool;
            if (Loader.CampaignFormats.Past is { } fmt)
            {
                var mode = Loader.CampaignFormats.Mode(g);
                return Cards.All.Where(x => x.Collectible && x.Implemented && IsColossalCard(x) && fmt.IsCardLegal(x, mode)).ToArray();
            }
            return Cards.All.Where(x => x.Collectible && x.Implemented && IsColossalCard(x)).ToArray();
        }

        // Pure HistoryFacts Naga "while holding this" helpers (zero Wants scans, zero TAG_SCRIPT_DATA_ENT progress).
        internal static HistoryWindow LastHandWindow(IPlayable entity)
        {
            if (entity == null || entity.Id == 0) return new HistoryWindow(0, 0);
            var q = entity.Game?.HistoryFacts?.Query;
            if (q == null) return new HistoryWindow(0, 0);
            if (entity.Zone == entity.Controller?.HandZone)
            {
                var cur = q.Residence(entity.Id, Zone.HAND);
                if (!cur.WindowEmpty) return cur;
            }
            var res = q.Residences(entity.Id, Zone.HAND).LastOrDefault();
            return res.EntityId == entity.Id ? res.Window : new HistoryWindow(0, 0);
        }

        internal static SpellCastFact[] SpellsWhileHolding(IPlayable entity, SpellSchool? school = null)
        {
            var win = LastHandWindow(entity);
            if (win.WindowEmpty) return Array.Empty<SpellCastFact>();
            var q = entity.Game.HistoryFacts.Query;
            int owner = entity.Controller.Id;
            var startedIds = new HashSet<long>();
            foreach (var f in q.Casts(win))
            {
                if (f.ControllerId == owner
                    && f.EntityId != entity.Id
                    && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Started)
                    startedIds.Add(f.CastId);
            }
            if (startedIds.Count == 0) return Array.Empty<SpellCastFact>();
            return q.Casts(win).Where(f =>
                f.ControllerId == owner
                && f.EntityId != entity.Id
                && f.CasterKind == HistoryCastKind.Player
                && f.Outcome == HistoryCastOutcome.Completed
                && startedIds.Contains(f.CastId)
                && (!school.HasValue || f.SpellSchool == (int)school.Value)).ToArray();
        }

        internal static bool CastSpellWhileHolding(IPlayable entity) => SpellsWhileHolding(entity).Length >= 1;
        internal static int SpellsWhileHolding3Progress(IPlayable entity) => Math.Min(3, SpellsWhileHolding(entity).Length);
        internal static bool Cast3SpellsWhileHolding(IPlayable entity) => SpellsWhileHolding(entity).Length >= 3;
        internal static bool CastNatureWhileHolding(IPlayable entity) => SpellsWhileHolding(entity, SpellSchool.NATURE).Length >= 1;
        internal static bool CastHolyWhileHolding(IPlayable entity) => SpellsWhileHolding(entity, SpellSchool.HOLY).Length >= 1;
        internal static bool CastFelWhileHolding(IPlayable entity) => SpellsWhileHolding(entity, SpellSchool.FEL).Length >= 1;
        internal static bool CastShadowWhileHolding(IPlayable entity) => SpellsWhileHolding(entity, SpellSchool.SHADOW).Length >= 1;

        internal static bool PlayedNagaWhileHolding(IPlayable entity)
        {
            var win = LastHandWindow(entity);
            if (win.WindowEmpty) return false;
            var q = entity.Game.HistoryFacts.Query;
            int owner = entity.Controller.Id;
            return q.Plays(win).Any(f =>
                f.ControllerId == owner
                && f.EntityId != entity.Id
                && f.CardType == CardType.MINION
                && (f.Races.Contains(Race.NAGA) || f.Races.Contains(Race.ALL)));
        }

        internal static int PlayerSpellsCastThisTurn(Controller c)
            => c?.Game?.HistoryFacts?.Query?.PlayerCastsThisTurn(c.Id).Count() ?? 0;

        internal static int ManaSpentOnSpellsThisGame(Controller c)
        {
            var q = c?.Game?.HistoryFacts?.Query;
            if (q == null) return 0;
            return q.Plays().Where(f => f.ControllerId == c.Id && f.CardType == CardType.SPELL).Sum(f => Math.Max(0, f.PaidCost));
        }

        internal static int ManaSpentOnSchoolSpellsThisGame(Controller c, SpellSchool school)
        {
            var q = c?.Game?.HistoryFacts?.Query;
            if (q == null) return 0;
            return q.Plays().Where(f => f.ControllerId == c.Id && f.CardType == CardType.SPELL && f.SpellSchool == (int)school)
                .Sum(f => Math.Max(0, f.PaidCost));
        }

        // Dredge helpers wrapping native DredgeRules (battlecry or spell decision flow).
        internal static IPlayable ChosenDredgeEntity(Game game, TaskStack stack)
        {
            IPlayable offer = stack?.Playables?.LastOrDefault();
            return offer != null
                && game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out IPlayable chosen)
                ? chosen
                : null;
        }

        internal static ISimpleTask DredgeBattlecry(string proofId, Action<Game, Controller, IEntity, IPlayable> onPicked)
            => new DecisionBattlecryTask(proofId,
                DredgeRules.Choose(),
                DredgeRules.PutOnTop(),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = ChosenDredgeEntity(g, stack);
                    if (chosen != null) onPicked?.Invoke(g, c, s, chosen);
                }));

        internal static ISimpleTask DredgeSpell(string proofId, Action<Game, Controller, IEntity, IPlayable> onPicked)
            => new DecisionSpellTask(proofId,
                DredgeRules.Choose(),
                DredgeRules.PutOnTop(),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var chosen = ChosenDredgeEntity(g, stack);
                    if (chosen != null) onPicked?.Invoke(g, c, s, chosen);
                }));

        internal static DiscoverThenContinueTask ChooseOpponentDeckBottom() => new DiscoverThenContinueTask(
            (g, c, s, k) => c.Opponent.DeckZone.Take(3).Select(p => p.Card).ToArray(),
            (source, offer) =>
            {
                var c = source.Controller;
                int index = c.Choice.Choices.IndexOf(offer.Id);
                offer[Generic.PrivateDecisionOfferTag] = c.PlayerId;
                offer[DiscoverRealRules.BoundEntity] = c.Opponent.DeckZone[index].Id;
                DiscoverRealRules.CopyDisplay(offer, c.Opponent.DeckZone[index]);
            });

        internal static void GiveAbyssalCurse(Game g, Controller caster, Controller victim, IEntity source)
        {
            int nextDmg = victim.Hero[AbyssalCurseCountTag] + 1;
            victim.Hero[AbyssalCurseCountTag] = nextDmg;
            if (victim.HandZone.IsFull) return;
            var curse = Entity.FromCard(victim, Cards.FromId("TSC_955t"), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = nextDmg,
                [GameTag.TAG_SCRIPT_DATA_NUM_2] = 2
            });
            Generic.AddHandPhase(victim, curse);
        }

        internal static void GiveRandomPiranhaSwarmer(Controller c, IEntity s)
        {
            if (c.HandZone.IsFull) return;
            Give(c, s, Cards.FromId("TSC_638"));
        }

        internal static bool HasUnspentMana(Controller c) => c.RemainingMana > 0;

        // Remove temporary ATK buff enchantments without subtracting past a subsequent ATK SET (e.g. ULD_728e Subdue).
        internal static void RemoveTemporaryAttackBuffs(Minion me, string enchantId)
        {
            if (me?.AppliedEnchantments == null) return;
            int lastSetIdx = -1;
            for (int i = 0; i < me.AppliedEnchantments.Count; i++)
            {
                var enc = me.AppliedEnchantments[i];
                if (enc.Power?.Enchant?.Effects?.Any(eff => eff.Tag == GameTag.ATK && eff.Operator == EffectOperator.SET) == true)
                    lastSetIdx = i;
            }
            for (int i = me.AppliedEnchantments.Count - 1; i >= 0; i--)
            {
                var e = me.AppliedEnchantments[i];
                if (e.Card.Id != enchantId) continue;
                if (i > lastSetIdx)
                    e.Power.Enchant?.RemoveEffect(me);
                e.Remove();
            }
        }

        internal static void RefreshEmptyMana(Controller c, int amount)
        {
            if (amount <= 0) return;
            c.UsedMana = Math.Max(0, c.UsedMana - amount);
        }

        internal static void ConfigureDormantDiver(Card card, int turns = 1)
        {
            card.Dormant = new DormantDefinition(turns, "TSC_647e");
        }
    }
}
