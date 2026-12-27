using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Outcast eligibility belongs to one primary activation of the played entity.
    /// It lives in an internal entity tag, so clones and snapshots carry it; it is never history.
    /// </summary>
    public static class OutcastRules
    {
        // Inside Generic.IsDecisionInternalTag's 31001-31009 range: clone/snapshot data; >=1000 emits no tag-change history.
        // id: the primary power is running synchronously (or a decision Battlecry play is pending).
        // id|Parked: the primary power ended while its registered effect is suspended on a decision.
        //      Only that effect's own resumed cursor reads it; after-play/after-cast triggers that run
        //      before the answer (and recasts/copies of the same entity) see false.
        //      (Tag reads clamp negatives to 0, hence a high bit; entity ids stay far below it.)
        // Binding the value to the original id stops raw-tag copies from claiming that entity's play.
        internal const GameTag PlayedFromEdgeTag = (GameTag)31008;
        private const int Parked = 1 << 30;

        public static bool PlayedFromEdge(IPlayable source) => PrimaryMatches(source, PlayedFromEdgeTag);

        internal static bool PrimaryMatches(IPlayable source, GameTag tag)
        {
            if (source == null) return false;
            int value = source[tag];
            if (value == source.Id) return true;
            if (value != (source.Id | Parked)) return false;
            // Parked implies the primary's root effect is the only effect alive (RunEffect refuses a second root).
            var resolution = source.Game.Resolution;
            var effect = resolution.CurrentEffect;
            return effect != null && !resolution.HasSuspendedEffect && effect.SourceId == source.Id;
        }

        public static bool AtEdge(IPlayable source) => source.Card[GameTag.OUTCAST] == 1
            && source.Zone == source.Controller.HandZone
            && (source.ZonePosition == 0 || source.ZonePosition == source.Controller.HandZone.Count - 1);

        internal static void Capture(IPlayable source)
        {
            if (source.Card[GameTag.OUTCAST] == 1)
                Set(source, PlayedFromEdgeTag, AtEdge(source) ? source.Id : 0);
            if (source.Card[QuickdrawRules.Keyword] == 1)
                Set(source, QuickdrawRules.PrimaryTag, QuickdrawRules.Active(source) ? source.Id : 0);
        }

        /// <summary>The primary power returned: park eligibility for its own suspended continuation, else clear.</summary>
        internal static void EndPrimary(IPlayable source)
        {
            EndPrimary(source, PlayedFromEdgeTag);
            EndPrimary(source, QuickdrawRules.PrimaryTag);
        }

        private static void EndPrimary(IPlayable source, GameTag tag)
        {
            if (source[tag] != source.Id) return;
            var suspended = source.Game.Resolution.SuspendedEffect;
            // Nested frames inherit the root's source, so the top frame identifies the root activation.
            if (suspended != null && suspended.SourceId == source.Id) source[tag] = source.Id | Parked;
            else Clear(source, tag);
        }

        /// <summary>
        /// After an answer resumes a parked play: drain the tasks its continuation queued while it is live
        /// (the answer path would drain them next anyway), then re-park if it suspended again, else release.
        /// </summary>
        internal static void AfterResume(Game game, int sourceId)
        {
            if (!game.IdEntityDic.TryGetValue(sourceId, out var source)) return;
            bool edge = source[PlayedFromEdgeTag] == (sourceId | Parked);
            bool quickdraw = source[QuickdrawRules.PrimaryTag] == (sourceId | Parked);
            if (!edge && !quickdraw) return;
            if (edge) source[PlayedFromEdgeTag] = sourceId;
            if (quickdraw) source[QuickdrawRules.PrimaryTag] = sourceId;
            game.ProcessTasks();
            EndPrimary(source);
        }

        /// <summary>The suspended effect was cancelled (concede): release a parked play without running anything.</summary>
        internal static void EndContinuation(Game game, int sourceId)
        {
            if (!game.IdEntityDic.TryGetValue(sourceId, out var source)) return;
            if (source[PlayedFromEdgeTag] == (sourceId | Parked)) Clear(source, PlayedFromEdgeTag);
            if (source[QuickdrawRules.PrimaryTag] == (sourceId | Parked)) Clear(source, QuickdrawRules.PrimaryTag);
        }

        internal static void Clear(IPlayable source)
        {
            Clear(source, PlayedFromEdgeTag);
            Clear(source, QuickdrawRules.PrimaryTag);
        }

        private static void Clear(IPlayable source, GameTag tag)
        {
            int id = source.Id, value = source[tag] & ~Parked;
            if (value != id) return;
            // SummonCopyTask copies raw tags. Bind the marker to its original play, then clear those copies too.
            foreach (var pair in source.Game.IdEntityDic)
                if ((pair.Value[tag] & ~Parked) == id) pair.Value.NativeTags.Remove(tag);
        }

        private static void Set(IPlayable source, GameTag tag, int value)
        {
            if (source[tag] == value) return;
            if (value == 0) source.NativeTags.Remove(tag);
            else source[tag] = value;
        }
    }
}
