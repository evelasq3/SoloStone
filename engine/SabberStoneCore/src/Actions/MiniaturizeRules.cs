using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Miniaturize (tag 3318) and Gigantify (tag 3399) form links.
    /// Uses an immutable table verified against facts/violet-hold-2026-09.json (24 links across 23 parents)
    /// rather than guessing ID suffixes at runtime.
    /// </summary>
    public static class MiniaturizeRules
    {
        public const GameTag MiniaturizeTag = (GameTag)3318;
        public const GameTag MiniTag = (GameTag)3319;
        public const GameTag GigantifyTag = (GameTag)3399;
        public const GameTag GiantTag = (GameTag)3400;
        internal const GameTag PendingFormsTag = (GameTag)33347;
        public static bool IsInternalTag(GameTag tag) => tag == PendingFormsTag;

        private static IReadOnlyDictionary<string, IReadOnlyList<string>> FormLinks =>
            CardSets.Client.WildModules.MiniaturizeLinks;

        public static IReadOnlyDictionary<string, IReadOnlyList<string>> AllLinks => FormLinks;

        public static IReadOnlyList<string> FormsFor(string cardId) =>
            cardId != null && FormLinks.TryGetValue(cardId, out var forms) ? forms : Array.Empty<string>();

        internal static void GiveForms(Controller owner, int creatorId, IReadOnlyList<string> forms)
        {
            if (owner == null || forms == null || forms.Count == 0) return;
            for (int i = 0; i < forms.Count; i++)
            {
                if (owner.HandZone.IsFull) return;
                if (!Cards.TryFromId(forms[i], out var copy) || copy == null) continue;
                Generic.AddHandPhase.Invoke(owner, Entity.FromCard(owner, copy,
                    new EntityData { { GameTag.DISPLAYED_CREATOR, creatorId } }));
            }
        }
    }
}
