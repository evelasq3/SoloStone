using System;
using System.Collections.Generic;
using System.Linq;

public sealed class NpcAiRequest
{
    public string Pool { get; }
    public string Mode { get; }
    public int Strength { get; }
    public bool UseNeural => Mode == NpcAiPolicy.Neural && NpcAiPolicy.SupportsNeural(Pool);

    internal NpcAiRequest(string pool, string mode, int strength)
    { Pool = pool; Mode = mode; Strength = strength; }
}

public readonly struct NpcAiTuning
{
    public int Lines { get; }
    public double SoftMilliseconds { get; }
    public double TurnMilliseconds { get; }
    public int WeakeningPercent { get; }

    internal NpcAiTuning(int lines, double softMilliseconds, double turnMilliseconds, int weakeningPercent)
    { Lines = lines; SoftMilliseconds = softMilliseconds; TurnMilliseconds = turnMilliseconds; WeakeningPercent = weakeningPercent; }
}

public static class NpcAiPolicy
{
    public const string Classic = "classic", VioletHold = "violet-hold", Wild = "wild", Other = "other";
    public const string Neural = "Neural", Heuristic = "Heuristic", DefaultMode = Heuristic;
    public const int MaxStrength = 100, DefaultStrength = 50, UnsetStrength = -1;
    public const int SuggestionMinimum = 5, SuggestionWindow = 24;

    public static bool SupportsNeural(string pool) =>
#if NPC_NETWORKS
        NetworkCatalog.For(pool) != null;
#else
        KnownPool(pool);
#endif
    internal static bool KnownPool(string pool) => pool == VioletHold || pool == Wild || pool == Classic;
    public static bool WantsNeural(string difficulty, string casualMode) => difficulty == NpcDifficultyIds.Neural || casualMode == Neural;
    public static bool ValidMode(string mode) => mode == Neural || mode == Heuristic;
    public static bool ValidStrength(int strength) => strength >= 1 && strength <= MaxStrength;

    public static NpcAiRequest Casual(string pool, string mode, int strength)
    {
        if (!ValidMode(mode)) throw new ArgumentException("Unknown Casual opponent mode.", nameof(mode));
        if (!ValidStrength(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
        return new NpcAiRequest(pool, mode, strength);
    }

    public static NpcAiRequest Ranked(string pool, string difficulty) =>
        difficulty == NpcDifficultyIds.Neural ? new NpcAiRequest(pool, Neural, MaxStrength) : null;

    public static NpcAiTuning Tune(string pool, int strength, bool spectated = false)
    {
        if (!SupportsNeural(pool)) throw new ArgumentException("No neural model for this card pool.", nameof(pool));
        if (!ValidStrength(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
        int maxLines = pool == Classic ? 4000 : 2000;
        double longest = spectated ? 4000 : 2000;
        double fraction = strength / (double)MaxStrength;
        return new NpcAiTuning(64 + (int)Math.Round((maxLines - 64) * fraction * fraction),
            75 + 575 * fraction * fraction + (longest - 650) * Math.Pow(fraction, 6), 6 * longest, Math.Max(0, 100 - (100 * strength / 65)));
    }

    public static int DecisionSeed(int matchSeed, int turn, int decisionIndex) =>
        StableSeed.Derive(matchSeed, 0x5745414b /* WEAK */, turn, decisionIndex);

    public static bool Weaken(int seed, int weakeningPercent) => StableSeed.Index(seed, 100) < weakeningPercent;

    public static int? Estimate(IEnumerable<(int Strength, string Result)> games)
    {
        var recent = games.Where(g => ValidStrength(g.Strength) && (g.Result == "Won" || g.Result == "Lost" || g.Result == "Tied"))
            .Reverse().Take(SuggestionWindow).ToArray();
        if (recent.Length < SuggestionMinimum) return null;
        double sum = 0, weight = 0, current = 1;
        foreach (var game in recent)
        {
            int step = game.Result == "Won" ? 8 : game.Result == "Lost" ? -8 : 0;
            sum += current * Math.Max(1, Math.Min(MaxStrength, game.Strength + step));
            weight += current;
            current *= .94;
        }
        return (int)Math.Round(sum / weight);
    }
}
