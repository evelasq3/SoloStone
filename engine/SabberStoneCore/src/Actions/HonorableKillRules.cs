using System;
using System.Collections.Concurrent;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Honorable Kill (tag 1920): fires on the active player's turn when resolved damage
    /// brings a target from positive health to exactly 0 HP (not overkill, not Poisonous-only,
    /// not Divine Shield pop, not fatigue). Recipes live in a static registry to preserve SnapshotSchema.
    /// </summary>
    public static class HonorableKillRules
    {
        private static readonly CardDefinitionSet TrackedHonorablyKilled = new CardDefinitionSet();
        internal static void DeclareTracksHonorablyKilled(Card card) => TrackedHonorablyKilled.Add(card);

        public const GameTag HonorableKillTag = (GameTag)1920;
        public const GameTag HonorablyKilledTag = (GameTag)32950;

        public static bool IsInternalTag(GameTag tag) => tag == HonorablyKilledTag;

        private static readonly ConcurrentDictionary<string, Action<Game, Controller, IPlayable, ICharacter>> Effects =
            new ConcurrentDictionary<string, Action<Game, Controller, IPlayable, ICharacter>>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, Action<Game, Controller, IPlayable, ICharacter>> ExactLethalEffects =
            new ConcurrentDictionary<string, Action<Game, Controller, IPlayable, ICharacter>>(StringComparer.Ordinal);

        public static void Register(Card card, Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            Register(card.Id, effect);
        }

        public static void RegisterExactLethal(Card card, Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (effect == null) throw new ArgumentNullException(nameof(effect));
            if (effect.Target != null)
                throw new ArgumentException("Exact lethal effects must be pure static methods.", nameof(effect));
            ExactLethalEffects[card.Id] = effect;
        }

        public static void Register(string cardId, Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            if (string.IsNullOrEmpty(cardId)) throw new ArgumentException("Card ID is required.", nameof(cardId));
            if (effect == null) throw new ArgumentNullException(nameof(effect));
            if (effect.Target != null)
                throw new ArgumentException("Honorable Kill effects must be pure static methods.", nameof(effect));
            Effects[cardId] = effect;
        }

        /// <summary>Returns true iff this resolved hit is exact lethal from damage (0 HP remaining).</summary>
        public static bool IsExactLethal(int healthBefore, int healthAfter, int healthDamage, bool healthReplaced, bool poisonFatal)
            => !healthReplaced && !poisonFatal && healthBefore > 0 && healthDamage > 0 && healthDamage == healthBefore && healthAfter == 0;

        internal static IDisposable RegisterScopedForTest(Card card, Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            string id = card.Id;
            bool had = Effects.TryGetValue(id, out var prev);
            Effects[id] = effect;
            return new RestoreScope(() => { if (had) Effects[id] = prev; else Effects.TryRemove(id, out _); });
        }

        private sealed class RestoreScope : IDisposable
        {
            private Action _restore;
            internal RestoreScope(Action restore) => _restore = restore;
            public void Dispose() { _restore?.Invoke(); _restore = null; }
        }

        internal static void OnDamageResolved(
            IPlayable source,
            ICharacter target,
            int healthBefore,
            int healthDamage,
            bool combat,
            bool healthReplaced,
            bool poisonFatal,
            bool fatigue,
            bool corpseHit)
        {
            if (fatigue || corpseHit || source == null || target == null) return;
            if (!IsExactLethal(healthBefore, target.Health, healthDamage, healthReplaced, poisonFatal)) return;

            if (!TrackedHonorablyKilled.IsEmpty && (TrackedHonorablyKilled.Includes(target.Card)
                || target.AppliedEnchantments?.Any(e => TrackedHonorablyKilled.Includes(e.CapturedCard)) == true))
                target[HonorablyKilledTag] = 1;

            var game = target.Game;
            IPlayable keywordSource = combat ? HeroSwapRules.ResolvePhaseHero(source) : source;
            if (combat && keywordSource is Hero hero && hero.Weapon != null && hero.Weapon[HonorableKillTag] == 1)
                keywordSource = hero.Weapon;

            if (keywordSource == null || keywordSource.Controller != game.CurrentPlayer) return;
            bool nativeSilenced = keywordSource is Minion m && m.IsSilenced;

            var controller = keywordSource.Controller;
            if (!nativeSilenced)
            {
                Action<Game, Controller, IPlayable, ICharacter> effect = null;
                if (keywordSource[HonorableKillTag] == 1)
                    Effects.TryGetValue(keywordSource.Card.Id, out effect);
                if (effect == null)
                    ExactLethalEffects.TryGetValue(keywordSource.Card.Id, out effect);
                if (effect != null)
                    Fire(game, controller, keywordSource, target, effect);
            }

            var enchants = keywordSource.AppliedEnchantments;
            if (enchants != null && enchants.Count > 0)
            {
                foreach (var ench in enchants.ToArray())
                {
                    if (ench.Power?.Enchant != null && Effects.TryGetValue(ench.Card.Id, out var enchEffect))
                        Fire(game, controller, keywordSource, target, enchEffect);
                }
            }
        }

        private static void Fire(Game game, Controller controller, IPlayable keywordSource, ICharacter target,
            Action<Game, Controller, IPlayable, ICharacter> effect)
        {
            bool opened = game.History && game.PowerHistory?.Enabled == true;
            if (opened)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, keywordSource.Id, "", 0, target.Id));
            try
            {
                effect(game, controller, keywordSource, target);
            }
            finally
            {
                if (opened)
                    game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }
    }
}
