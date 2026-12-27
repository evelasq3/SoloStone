using System;
using System.Collections.Concurrent;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Frenzy (tag 1637): fires the first time a minion survives positive damage.
    /// Recipes live in a static registry so SnapshotSchema and Power layouts remain unchanged.
    /// </summary>
    public static class FrenzyRules
    {
        /// <summary>FRENZY GameTag (distinct from CardSet.CORE_MODERN = 1637).</summary>
        public const GameTag FrenzyTag = (GameTag)1637;

        private static readonly ConcurrentDictionary<string, Action<Game, Controller, Minion, int>> Effects =
            new ConcurrentDictionary<string, Action<Game, Controller, Minion, int>>(StringComparer.Ordinal);

        [ThreadStatic] private static int _waveDepth;
        [ThreadStatic] private static System.Collections.Generic.List<(Minion Minion, IPlayable Source, int Dealt)> _deferred;

        /// <summary>
        /// Defers Frenzy callbacks until the surrounding simultaneous damage batch (AoE or combat) completes,
        /// while still clearing tag 1637 immediately so each Frenzy triggers at most once.
        /// </summary>
        internal static IDisposable EnterWave()
        {
            _waveDepth++;
            return new WaveScope();
        }

        private sealed class WaveScope : IDisposable
        {
            private bool _disposed;
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                if (--_waveDepth != 0) return;
                var pending = _deferred;
                _deferred = null;
                if (pending == null) return;
                for (int i = 0; i < pending.Count; i++)
                {
                    var (minion, source, dealt) = pending[i];
                    if (minion == null || minion.Zone != minion.Controller.BoardZone) continue;
                    if (minion.IsSilenced || minion.ToBeDestroyed || minion.Health <= 0) continue;
                    InvokeEffect(minion, source, dealt);
                }
            }
        }

        public static void Register(Card card, Action<Game, Controller, Minion, int> effect)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            Register(card.Id, effect);
        }

        public static void Register(string cardId, Action<Game, Controller, Minion, int> effect)
        {
            if (string.IsNullOrEmpty(cardId)) throw new ArgumentException("Card ID is required.", nameof(cardId));
            if (effect == null) throw new ArgumentNullException(nameof(effect));
            if (effect.Target != null)
                throw new ArgumentException("Frenzy effects must be pure static methods.", nameof(effect));
            Effects[cardId] = effect;
        }

        public static bool HasUnspent(Minion minion) =>
            minion != null && !minion.IsSilenced && minion[FrenzyTag] == 1;

        internal static IDisposable RegisterScopedForTest(Card card, Action<Game, Controller, Minion, int> effect)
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

        /// <summary>
        /// Checks Frenzy eligibility before clearing tag 1637, clears it before invoking the effect
        /// (preventing reentrant double-triggers), and ignores fatal/silenced/zero-damage hits.
        /// </summary>
        internal static void OnDamageSurvived(Minion minion, IPlayable source, int dealt)
        {
            if (minion == null || dealt <= 0) return;
            if (minion.Zone != minion.Controller.BoardZone) return;
            if (minion.IsSilenced || minion.ToBeDestroyed || minion.Health <= 0) return;
            if (minion[FrenzyTag] != 1) return;

            // Check eligibility before clearing; clear before invoking callback to block reentrancy.
            minion[FrenzyTag] = 0;

            if (!Effects.ContainsKey(minion.Card.Id)) return;

            if (_waveDepth > 0)
            {
                (_deferred ??= new System.Collections.Generic.List<(Minion, IPlayable, int)>()).Add((minion, source, dealt));
                return;
            }

            InvokeEffect(minion, source, dealt);
        }

        private static void InvokeEffect(Minion minion, IPlayable source, int dealt)
        {
            if (!Effects.TryGetValue(minion.Card.Id, out var effect)) return;

            var game = minion.Game;
            var controller = minion.Controller;
            bool opened = game.History && game.PowerHistory?.Enabled == true;
            if (opened)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, minion.Id, "", 0, source?.Id ?? 0));
            try
            {
                effect(game, controller, minion, dealt);
            }
            finally
            {
                if (opened)
                    game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }
    }
}
