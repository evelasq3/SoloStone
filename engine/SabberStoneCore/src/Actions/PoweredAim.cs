using System;
using System.Collections.Concurrent;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Cards that take a target only while their PoweredUp condition holds (or only while it does not).
    /// Glow (<see cref="PoweredUp"/>), targeting arrow, and effect share one static predicate,
    /// captured at play commitment so resolution outside hand keeps the same eligibility state.
    /// </summary>
    public static class PoweredAim
    {
        internal const GameTag CapturedPowered = (GameTag)33346;
        public static bool IsInternalTag(GameTag tag) => tag == CapturedPowered;

        private static readonly ConcurrentDictionary<string, bool> Rules = new ConcurrentDictionary<string, bool>();

        public static void Register(Card card, bool whilePowered = true) => Rules[card.Id] = whilePowered;

        internal static IDisposable RegisterScopedForTest(Card card, bool whilePowered = true)
        {
            string id = card.Id;
            bool had = Rules.TryGetValue(id, out bool prev);
            Rules[id] = whilePowered;
            return new RestoreScope(() => { if (had) Rules[id] = prev; else Rules.TryRemove(id, out _); });
        }

        private sealed class RestoreScope : IDisposable
        {
            private Action _restore;
            internal RestoreScope(Action restore) => _restore = restore;
            public void Dispose() { _restore?.Invoke(); _restore = null; }
        }

        /// <summary>Captures current hand PoweredUp eligibility before removing the played card from hand.</summary>
        internal static void CapturePlay(IPlayable entity)
        {
            if (entity?.Card == null || !Rules.ContainsKey(entity.Card.Id)) return;
            // Use positive markers (1 = unpowered, 2 = powered) because Entity clamps negative reads to 0.
            entity[CapturedPowered] = PoweredUp.IsMet(entity) ? 2 : 1;
        }

        internal static void FinishPlay(IPlayable entity)
        {
            if (entity != null && entity.NativeTags.ContainsKey(CapturedPowered))
                entity.NativeTags.Remove(CapturedPowered);
        }

        /// <summary>Shared resolution predicate: reads captured commitment state outside hand, live PoweredUp in hand.</summary>
        public static bool IsPowered(IPlayable entity)
        {
            if (entity == null) return false;
            if (entity.Zone == entity.Controller.HandZone) return PoweredUp.IsMet(entity);
            int captured = entity[CapturedPowered];
            return captured != 0 ? captured == 2 : PoweredUp.IsMet(entity);
        }

        /// <summary>Whether this card asks for no target in its current (or committed) state.</summary>
        public static bool Dropped(IPlayable entity)
        {
            if (entity?.Card == null) return false;
            return Rules.TryGetValue(entity.Card.Id, out bool whilePowered) && IsPowered(entity) != whilePowered;
        }
    }
}
