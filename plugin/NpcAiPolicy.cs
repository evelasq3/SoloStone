using System;
using System.Collections.Generic;
using System.Linq;

// Match-start snapshot. The worker can read this without looking at profile settings or ladder state.
public sealed class NpcAiRequest
{
    public string Pool { get; }
    public string Mode { get; }
    public int Strength { get; }
    public int? RankStars { get; }
    public bool UseNeural => Mode == NpcAiPolicy.Neural && NpcAiPolicy.SupportsNeural(Pool);

    internal NpcAiRequest(string pool, string mode, int strength, int? rankStars)
    { Pool = pool; Mode = mode; Strength = strength; RankStars = rankStars; }
}

public readonly struct NpcAiTuning
{
    public int Lines { get; }
    public double SoftMilliseconds { get; }
    public int WeakeningPercent { get; }

    internal NpcAiTuning(int lines, double softMilliseconds, int weakeningPercent)
    { Lines = lines; SoftMilliseconds = softMilliseconds; WeakeningPercent = weakeningPercent; }
}

public static class NpcAiPolicy
{
    public const string Classic = "classic", VioletHold = "violet-hold", Wild = "wild", Other = "other";
    public const string Neural = "Neural", Heuristic = "Heuristic", DefaultMode = Heuristic;
    public const int MaxStrength = 100, DefaultStrength = 50, UnsetStrength = -1;
    public const int SuggestionMinimum = 5, SuggestionWindow = 24;

    public static bool SupportsNeural(string pool) => pool == Classic || pool == VioletHold;
    public static bool WantsNeural(string difficulty, string casualMode) => difficulty == NpcDifficultyIds.Extreme || casualMode == Neural;
    public static bool ValidMode(string mode) => mode == Neural || mode == Heuristic;
    public static bool ValidStrength(int strength) => strength >= 0 && strength <= MaxStrength;

    public static NpcAiRequest Casual(string pool, string mode, int strength)
    {
        if (!ValidMode(mode)) throw new ArgumentException("Unknown Casual opponent mode.", nameof(mode));
        if (!ValidStrength(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
        return new NpcAiRequest(pool, mode, strength, null);
    }

    // Only the constructed Ranked Extreme queue requests a neural pilot. A fallback keeps the Ranked encounter.
    public static NpcAiRequest Ranked(string pool, string difficulty, int starIndex, int legendIndex)
    {
        if (difficulty != NpcDifficultyIds.Extreme) return null;
        if (legendIndex <= 0) throw new ArgumentOutOfRangeException(nameof(legendIndex));
        if (starIndex < 0 || starIndex > legendIndex) throw new ArgumentOutOfRangeException(nameof(starIndex));
        return new NpcAiRequest(pool, Neural, 36 + 64 * starIndex / legendIndex, starIndex);
    }

    public static NpcAiTuning Tune(NpcAiRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        var tuning = Tune(request.Pool, request.Strength);
        return request.RankStars.HasValue ? new NpcAiTuning(tuning.Lines, tuning.SoftMilliseconds, 0) : tuning;
    }

    // Provisional search parameters. Benchmarks use these same knobs so each pool can be tuned against measured outcomes.
    public static NpcAiTuning Tune(string pool, int strength)
    {
        if (!SupportsNeural(pool)) throw new ArgumentException("No neural model for this card pool.", nameof(pool));
        if (!ValidStrength(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
        int maxLines = pool == Classic ? 4000 : 2000;
        double fraction = strength / (double)MaxStrength;
        return new NpcAiTuning(64 + (int)Math.Round((maxLines - 64) * fraction * fraction),
            75 + 575 * fraction * fraction, Math.Max(0, 100 - (100 * strength / 65)));
    }

    // A decision's own dice. The match seed keeps two matches from weakening the same decisions of the same turns.
    public static int DecisionSeed(int matchSeed, int turn, int decisionIndex) =>
        StableSeed.Derive(matchSeed, 0x5745414b /* WEAK */, turn, decisionIndex);

    public static bool Weaken(int seed, int weakeningPercent) => StableSeed.Index(seed, 100) < weakeningPercent;

    // Each eligible game contributes its strength, with a small step toward a more even game after a win or loss.
    public static int? Estimate(IEnumerable<(int Strength, string Result)> games)
    {
        var recent = games.Where(g => ValidStrength(g.Strength) && (g.Result == "Won" || g.Result == "Lost" || g.Result == "Tied"))
            .Reverse().Take(SuggestionWindow).ToArray();
        if (recent.Length < SuggestionMinimum) return null;
        double sum = 0, weight = 0, current = 1;
        foreach (var game in recent)
        {
            int step = game.Result == "Won" ? 8 : game.Result == "Lost" ? -8 : 0;
            sum += current * Math.Max(0, Math.Min(MaxStrength, game.Strength + step));
            weight += current;
            current *= .94;
        }
        return (int)Math.Round(sum / weight);
    }
}
