using System;
using System.Collections.Generic;
using System.Linq;

// NPC difficulty ids and copy (owner 2026-11-15), dependency-free so the save code and every suite that links LocalProfile can
// read them; the tuning lives in Npc/World/NpcDifficulty.cs. A save stores the id (LocalProfileData.NpcDifficulty, absent = Hard,
// every save made before the setting); each match stamps the level it was played on (LocalMatchRecord.NpcDifficulty).
public static class NpcDifficultyIds
{
    public const string Easy = "easy", Medium = "medium", Hard = "hard", Unfair = "unfair", Neural = "neural";
    public const string LegacyExtreme = "extreme";
    // Display order. Unfair is opt-in (sees your hidden cards; no intentional mistakes).
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Easy, Medium, Hard, Unfair, Neural });
    public const string Default = Hard;          // saves without the field
    public const string NewSaveDefault = Medium;  // the Create save form's starting choice

    public static bool IsKnown(string id) => id != null && (All.Contains(id) || id == LegacyExtreme);
    public static bool IsLocked(string id) => false;
    public static bool IsSelectable(string id) => IsKnown(id) && !IsLocked(id);
    // null = Default; legacy "extreme" maps to Unfair; an unknown id throws (a save naming one is refused, never silently changed).
    public static string Resolve(string id)
    {
        if (id == null) return Default;
        if (id == LegacyExtreme) return Unfair;
        if (!IsKnown(id)) throw new InvalidOperationException("Unknown NPC difficulty: " + id);
        return id;
    }

    internal static string ResolveStored(string id, bool neural)
    {
        if (id == Neural || (neural && id != Hard))
            throw new InvalidOperationException("Invalid stored NPC difficulty.");
        return neural ? Neural : Resolve(id);
    }

    public static string Name(string id)
    {
        switch (Resolve(id))
        {
            case Easy: return "Easy";
            case Medium: return "Medium";
            case Hard: return "Hard";
            case Neural: return "Neural";
            default: return "Unfair";
        }
    }

    // One line per row on the save and Options pages.
    public static string Summary(string id)
    {
        switch (Resolve(id))
        {
            case Easy: return "Relaxed: softer decks and beginner NPCs";
            case Medium: return "Balanced: a step below the full ladder";
            case Hard: return "The full ladder: strong decks, sharp NPCs";
            case Neural: return "The strongest fair NPCs. Hard where unsupported.";
            default: return "Sees your hidden cards; no intentional mistakes";
        }
    }
}
