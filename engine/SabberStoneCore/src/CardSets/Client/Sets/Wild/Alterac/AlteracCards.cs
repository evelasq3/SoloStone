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

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Alterac
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair (ALTERAC_VALLEY, set 1626).
    /// Native engine implementation using HonorableKillRules, ObjectiveRules, HeroSwapRules,
    /// BoardZone.Interactable, DecisionBattlecryTask / DecisionSpellTask, and HistoryFacts.
    /// The 12 previously ported cards (AV_118, AV_200, AV_202..AV_206, AV_261, AV_265, AV_269,
    /// AV_316, ONY_021) remain in their existing modules.
    /// </summary>
    internal static class AlteracCards
    {
        internal const int ArcaneSchool = 1;
        internal const int FireSchool = 2;
        internal const int FrostSchool = 3;
        internal const int NatureSchool = 4;
        internal const int HolySchool = 5;
        internal const int ShadowSchool = 6;
        internal const int FelSchool = 7;

        internal const GameTag WhelpTag = (GameTag)2355;
        internal const GameTag SI7Tag = (GameTag)1678;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            AlteracNeutralCards.Apply(register);
            AlteracClassCardsA.Apply(register);
            AlteracClassCardsB.Apply(register);
            KazakusanCards.Apply(register);
        }

        internal static void Register(Action<int, string, Action<Card>> register, int dbfId, string id, Action<Card> configure = null)
        {
            register(dbfId, id, card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            });
        }

        internal static void Enchant(Action<int, string, Action<Card>> register, int dbfId, string id, params IEffect[] effects)
            => Register(register, dbfId, id, card => card.Power = new Power { Enchant = new Enchant(effects) });

        internal static void OneTurnEnchant(Action<int, string, Action<Card>> register, int dbfId, string id, params IEffect[] effects)
            => Register(register, dbfId, id, card =>
            {
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power { Enchant = new Enchant(effects) { IsOneTurnEffect = true } };
            });

        internal static void Spell(Card card, ISimpleTask task)
            => card.Power = new Power { PowerTask = task };

        internal static void TargetedSpell(Card card, ISimpleTask task, params PlayReq[] reqs)
        {
            var dict = new Dictionary<PlayReq, int>();
            for (int i = 0; i < reqs.Length; i++) dict[reqs[i]] = 0;
            card.SetPlayRequirements(dict);
            card.Power = new Power { PowerTask = task };
        }

        internal static void TargetAny(Card card, ISimpleTask task)
            => TargetedSpell(card, task, PlayReq.REQ_TARGET_TO_PLAY);

        internal static void TargetMinion(Card card, ISimpleTask task)
            => TargetedSpell(card, task, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);

        internal static void BattlecryAny(Card card, ISimpleTask task)
            => TargetedSpell(card, task, PlayReq.REQ_TARGET_IF_AVAILABLE);

        internal static void BattlecryMinion(Card card, ISimpleTask task)
            => TargetedSpell(card, task, PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET);

        internal static void SetHonorableKill(Card card, Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            card.Tags[HonorableKillRules.HonorableKillTag] = 1;
            HonorableKillRules.Register(card, effect);
        }

        internal static bool IsSpellSchool(Card card, int school)
            => card != null && card.Type == CardType.SPELL && card[GameTag.SPELL_SCHOOL] == school;

        internal static bool IsSpellSchool(IPlayable p, int school)
            => p is Spell && IsSpellSchool(p.Card, school);

        internal static bool IsFrostSpell(IPlayable p) => IsSpellSchool(p, FrostSchool);
        internal static bool IsFireSpell(IPlayable p) => IsSpellSchool(p, FireSchool);
        internal static bool IsFelSpell(IPlayable p) => IsSpellSchool(p, FelSchool);
        internal static bool IsHolySpell(IPlayable p) => IsSpellSchool(p, HolySchool);
        internal static bool IsShadowSpell(IPlayable p) => IsSpellSchool(p, ShadowSchool);

        internal static bool HasClass(Card card, CardClass cls)
        {
            if (card == null) return false;
            if (card.Class == cls) return true;
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return mask != 0 && (mask & (1 << ((int)cls - 1))) != 0;
        }

        internal static bool IsFromAnotherClass(Card card, Controller c)
            => card != null && !HasClass(card, c.HeroClass) && !HasClass(card, CardClass.NEUTRAL);

        internal static bool IsWhelp(Minion m)
            => m != null && (m.Card[WhelpTag] > 0 || (m.Card.Name != null && m.Card.Name.IndexOf("Whelp", StringComparison.OrdinalIgnoreCase) >= 0));

        internal static bool IsSI7(Card card)
            => card != null && (card[SI7Tag] > 0 || (card.Name != null && card.Name.StartsWith("SI:7", StringComparison.Ordinal)));

        internal static Minion[] FriendlyMinions(Controller c)
            => c.BoardZone.Interactable.ToArray();

        internal static Minion[] EnemyMinions(Controller c)
            => c.Opponent.BoardZone.Interactable.ToArray();

        internal static Minion[] AllMinions(Controller c)
            => c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray();

        internal static ICharacter[] EnemyCharacters(Controller c)
        {
            var list = new List<ICharacter>();
            if (c.Opponent.Hero != null && !c.Opponent.Hero.IsDead) list.Add(c.Opponent.Hero);
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead) list.Add(m);
            return list.ToArray();
        }

        internal static ICharacter[] AllCharacters(Controller c)
        {
            var list = new List<ICharacter>();
            if (c.Hero != null && !c.Hero.IsDead) list.Add(c.Hero);
            if (c.Opponent.Hero != null && !c.Opponent.Hero.IsDead) list.Add(c.Opponent.Hero);
            foreach (var m in c.BoardZone.Interactable)
                if (!m.IsDead) list.Add(m);
            foreach (var m in c.Opponent.BoardZone.Interactable)
                if (!m.IsDead) list.Add(m);
            return list.ToArray();
        }

        internal static T Pick<T>(Game g, IReadOnlyList<T> items)
        {
            if (items == null || items.Count == 0) return default;
            if (items.Count == 1) return items[0];
            g.OnRandomHappened(true);
            return items[g.Random.Next(items.Count)];
        }

        internal static List<T> PickDistinct<T>(Game g, IEnumerable<T> source, int count)
        {
            var pool = source.ToList();
            var picked = new List<T>();
            while (picked.Count < count && pool.Count > 0)
            {
                int idx = pool.Count == 1 ? 0 : g.Random.Next(pool.Count);
                if (pool.Count > 1) g.OnRandomHappened(true);
                picked.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picked;
        }

        internal static IPlayable DrawWhere(Game g, Controller c, Func<IPlayable, bool> predicate)
        {
            var matches = c.DeckZone.Where(predicate).ToArray();
            if (matches.Length == 0) return null;
            var chosen = Pick(g, matches);
            return Generic.Draw(c, chosen);
        }

        internal static Minion SummonCard(Game g, Controller c, Card card, IEntity source, int position = -1)
        {
            if (card == null || c.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = source?.Id ?? 0 });
            Generic.SummonBlock(g, minion, position < 0 ? c.BoardZone.SlotCount : position, source);
            return minion.Zone == c.BoardZone ? minion : null;
        }

        internal static Card TryCard(string id) => Cards.TryFromId(id, out var card) ? card : null;

        internal static Minion SummonCard(Game g, Controller c, string cardId, IEntity source, int position = -1)
            => TryCard(cardId) is Card card ? SummonCard(g, c, card, source, position) : null;

        internal static Minion SummonFromDeck(Game g, Controller c, IEntity source, Func<IPlayable, bool> predicate)
        {
            if (c.BoardZone.IsFull) return null;
            var matches = c.DeckZone.Where(p => p is Minion && predicate(p)).Cast<Minion>().ToArray();
            if (matches.Length == 0) return null;
            var chosen = Pick(g, matches);
            if (!Generic.RemoveFromZone(c, chosen)) return null;
            Generic.SummonBlock(g, chosen, c.BoardZone.SlotCount, source);
            return chosen.Zone == c.BoardZone ? chosen : null;
        }

        internal static Minion SummonFromHand(Game g, Controller c, IEntity source, Minion minion)
        {
            if (minion == null || c.BoardZone.IsFull) return null;
            if (!Generic.RemoveFromZone(c, minion)) return null;
            Generic.SummonBlock(g, minion, c.BoardZone.SlotCount, source);
            return minion.Zone == c.BoardZone ? minion : null;
        }

        internal static void FreezeTarget(Game g, ICharacter target, IEntity source)
        {
            if (target != null && !target.IsDead && target.Zone?.Type == Zone.PLAY)
                g.Facts.Freeze(target, source);
        }

        internal static void FreezeAll(Game g, IEnumerable<ICharacter> targets, IEntity source)
        {
            foreach (var ch in targets.ToArray())
                FreezeTarget(g, ch, source);
        }

        internal static void DamageCharacter(IPlayable source, ICharacter target, int amount, bool spellDamage = false)
        {
            if (target == null || target.IsDead || amount <= 0) return;
            int total = spellDamage && source is Spell
                ? amount + source.Controller.CurrentSpellPower
                : amount;
            target.TakeDamage(source, total);
        }

        internal static void SplitDamage(Game g, Controller c, IPlayable source, int total, bool minionsOnly, bool spellDamage = false)
        {
            int hits = spellDamage && source is Spell
                ? total + c.CurrentSpellPower
                : total;
            for (int i = 0; i < hits; i++)
            {
                var pool = minionsOnly ? EnemyMinions(c).Cast<ICharacter>().Where(x => !x.IsDead && x.Health > 0).ToArray()
                    : EnemyCharacters(c).Where(x => !x.IsDead && x.Health > 0).ToArray();
                if (pool.Length == 0) return;
                var target = Pick(g, pool);
                target.TakeDamage(source, 1);
            }
        }

        internal static int PositionOf(IEntity entity) => (entity as IPlayable)?.ZonePosition ?? 0;

        internal static void GiveEnchant(Game g, IEntity source, IEntity target, string enchantId, int num1 = -1, int num2 = -1, int entityId = 0, Card capturedCard = null)
        {
            if (target == null) return;
            var def = TryCard(enchantId);
            if (def == null) return;
            IPlayable creator = source as IPlayable;
            Generic.AddEnchantmentBlock(in g, in def, in creator, target, num1, num2, entityId, capturedCard);
        }

        internal static void GiveAll(Game g, IEntity source, IEnumerable<IEntity> targets, string enchantId)
        {
            var def = TryCard(enchantId);
            if (def == null) return;
            IPlayable creator = source as IPlayable;
            foreach (var target in targets.ToArray())
                Generic.AddEnchantmentBlock(in g, in def, in creator, target);
        }

        internal static IPlayable AddToHand(Controller c, Card card, IEntity creator = null)
        {
            if (card == null || c.HandZone.IsFull) return null;
            var entity = Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = creator?.Id ?? 0 });
            return Generic.AddHandPhase(c, entity) ? entity : null;
        }

        internal static IPlayable AddToHand(Controller c, string cardId, IEntity creator = null)
            => TryCard(cardId) is Card card ? AddToHand(c, card, creator) : null;

        internal static void ForceAttack(Game g, Controller c, Minion attacker, Minion defender)
        {
            if (attacker == null || defender == null) return;
            if (attacker.IsDead || defender.IsDead || attacker.Zone != c.BoardZone || defender.Zone != c.Opponent.BoardZone) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, attacker, defender);
        }

        internal static void CastSpellEffect(Game g, Controller c, IEntity source, Card spellCard, bool randTarget = true, IPlayable explicitTarget = null, bool enemiesOnly = false)
        {
            if (spellCard == null || spellCard.Type != CardType.SPELL) return;
            var entity = Entity.FromCard(c, spellCard, new EntityData
            {
                [GameTag.CREATOR] = source?.Id ?? 0,
                [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0
            });
            IPlayable target = explicitTarget;
            if (target == null && enemiesOnly && spellCard.PlayRequirements.Count > 0)
            {
                bool minionOnly = spellCard.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET);
                var pool = minionOnly
                    ? EnemyMinions(c).Cast<IPlayable>().ToArray()
                    : EnemyCharacters(c).Cast<IPlayable>().ToArray();
                target = pool.Length > 0 ? Pick(g, pool) : null;
            }
            new PlayTask(PlayType.SPELL, randTarget: target == null && randTarget)
                .Process(g, c, source, target, new TaskStack { Playables = new[] { entity } });
            g.DeathProcessingAndAuraUpdate();
        }

        internal static void CastSpellFromZone(Game g, Controller c, IEntity source, Spell spell)
        {
            if (spell == null) return;
            if (!Generic.RemoveFromZone(c, spell)) return;
            new PlayTask(PlayType.SPELL, randTarget: true)
                .Process(g, c, source, null, new TaskStack { Playables = new[] { spell } });
            g.DeathProcessingAndAuraUpdate();
        }

        internal static void PlayCardForFree(Game g, Controller c, IEntity source, Card card)
        {
            if (card == null) return;
            if (card.Type == CardType.SPELL)
            {
                CastSpellEffect(g, c, source, card, randTarget: true);
            }
            else if (card.Type == CardType.MINION)
            {
                SummonCard(g, c, card, source);
            }
            else if (card.Type == CardType.WEAPON)
            {
                new WeaponTask(card.Id).Process(g, c, source, null);
            }
        }

        internal static bool CanHoldSecret(Controller c, Card secretCard)
            => secretCard != null && secretCard.IsSecret && !c.SecretZone.IsFull
               && !c.SecretZone.Any(s => s.Card.IsSameCardAs(secretCard));

        internal static void CastSecretFromDeck(Game g, Controller c, IEntity source)
        {
            if (c.SecretZone.IsFull) return;
            var secrets = c.DeckZone.OfType<Spell>().Where(sp => sp.IsSecret && CanHoldSecret(c, sp.Card)).ToArray();
            if (secrets.Length == 0) return;
            var chosen = Pick(g, secrets);
            CastSpellFromZone(g, c, source, chosen);
        }

        internal static void TriggerCardDeathrattle(Game g, Controller c, IPlayable card)
        {
            var task = card?.Card.Power?.DeathrattleTask;
            if (card == null || task == null) return;
            int repeats = DeathrattleRules.Repeats(c, card);
            for (int i = 0; i < repeats; i++)
                task.Process(g, c, card, null);
        }

        internal static void SummonCompanions(Game g, Controller c, IEntity source, int count)
        {
            string[] ids = { "NEW1_034", "NEW1_033", "NEW1_032" };
            for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
            {
                var picked = Pick(g, ids);
                SummonCard(g, c, picked, source);
            }
        }

        internal static readonly ISimpleTask StopTask =
            SabberStoneCore.EffectSystem.EffectContext.Task(_ => TaskState.STOP);

        internal static Card[] DiscoverPool(Game g, Controller c, IEntity source, PoolDestination destination, Func<Card, bool> predicate)
        {
            var pool = Cards.RandomPool(g, destination, source, c).All;
            var result = new List<Card>();
            for (int i = 0; i < pool.Count; i++)
            {
                var card = pool[i];
                if (predicate(card)) result.Add(card);
            }
            return result.ToArray();
        }

        internal static Card[] DiscoverOffers(Game g, Controller c, IEntity source, PoolDestination destination, Func<Card, bool> predicate, int count = 3)
            => PickDistinct(g, DiscoverPool(g, c, source, destination, predicate), count).ToArray();

        internal static int DamageTakenOnOpponentLastTurn(Game g, Controller c)
        {
            if (g.Turn <= 1 || c.Hero == null) return 0;
            int prevTurn = g.Turn - 1;
            return g.HistoryFacts.Query.Damage()
                .Where(f => f.Turn == prevTurn && f.VictimControllerId == c.Id && f.VictimId == c.Hero.Id)
                .Sum(f => f.HealthDamage);
        }

        internal static void DeclareTurnEndObjective(Card card, ISimpleTask effect)
            => ObjectiveRules.Declare(card, 3, effect, ownerEnd: true, everyTick: true);

        internal static void DeclarePassiveObjective(Card card, IAura aura = null, Trigger extraTrigger = null)
        {
            ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) => { }), ownerEnd: false, everyTick: false);
            card.Power.Aura = aura;
            if (extraTrigger != null)
                card.Power.Trigger = extraTrigger;
        }
    }
}
