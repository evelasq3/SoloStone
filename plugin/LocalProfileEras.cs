using System;
using System.Collections.Generic;
using System.Linq;

public sealed class LocalEraProgress
{
    public string EraId;
    public string LastFormat;
    public LocalLadderState LadderState, WildLadderState;
    public int LadderRuleVersion, WildLadderRuleVersion;
    public LocalLadderCalibration LadderCalibration, WildLadderCalibration;
    public double? CasualRating, WildCasualRating;
    public int StandardSeason, WildSeason, StandardSeasonResetMatch, WildSeasonResetMatch;
    public List<LocalSeasonCashIn> SeasonCashIns = new List<LocalSeasonCashIn>();
    public List<LocalTrophy> Trophies = new List<LocalTrophy>();
    public string ClaimedStandardStarter;
    public List<string> HiddenLoaners = new List<string>();
    public LocalRewardTrack RewardTrack;
}

public sealed partial class LocalProfile
{
    internal string Format => data.Format;
    internal string ActiveEra => data.ActiveEra;
    internal string LastFormat(string era) => era == data.ActiveEra ? data.Format : data.OtherEras.SingleOrDefault(row => row.EraId == era)?.LastFormat;
    internal bool HasVisited(string era) => era == data.ActiveEra || data.OtherEras.Any(row => row.EraId == era);
    internal int TrackLevel(string era) => RewardTrackRules.Current.LevelAt(
        (era == data.ActiveEra ? data.RewardTrack : data.OtherEras.SingleOrDefault(row => row.EraId == era)?.RewardTrack)?.Xp ?? 0);

    internal static bool InEra(LocalProfileData profile, LocalMatchRecord match) => match?.EraId == profile.ActiveEra;

    private static string EraPrefix(LocalProfileData profile) => profile.ActiveEra == null ? "" : profile.ActiveEra + ":";

    internal string MoveBlock => data.Pending != null || RunFightUnderway(data) ? "Finish the current match first."
        : data.PackRevealPending ? "Finish the pack reveal first."
        : data.PendingRewardPresentationId != null ? "Finish the pending reward first." : null;

    internal PendingProfileWrite BeginMoveTo(string format)
    {
        if (format != null && !LocalCardCatalog.IsPastFormat(format)) throw new ArgumentException("Unknown patch: " + format);
        if (MoveBlock != null) throw new InvalidOperationException(MoveBlock);
        if (format == data.Format) return null;
        var next = Snapshot();
        Activate(next, LocalCardCatalog.EraOf(format), profileOptions);
        next.Format = format;
        next.MovedFrom = data.Format ?? "";
        return BeginProfileWrite(next);
    }

    private static void StartAt(LocalProfileData fresh, string format)
    {
        if (format == null) return;
        if (!LocalCardCatalog.IsPastFormat(format)) throw new ArgumentException("Unknown patch: " + format);
        Activate(fresh, LocalCardCatalog.EraOf(format), null);
        fresh.OtherEras.Clear();
        fresh.Format = format;
    }

    internal string MovedFrom => data.MovedFrom;

    private static bool RestoreEra(LocalProfileData profile, ProfileOptions options)
    {
        bool missing = profile.Format != null && !LocalCardCatalog.IsPastFormat(profile.Format);
        string era = missing ? null : LocalCardCatalog.EraOf(profile.Format);
        if (!missing && era == profile.ActiveEra) return false;
        if (missing) { profile.MissingFormat = profile.Format; profile.Format = null; }
        profile.Pending = null;
        Activate(profile, era, options);
        return true;
    }

    internal string MissingFormat => data.MissingFormat;
    internal PendingProfileWrite BeginAcknowledgeMove()
    {
        if (data.MissingFormat == null && data.MovedFrom == null) return null;
        var next = Snapshot();
        next.MissingFormat = next.MovedFrom = null;
        return BeginProfileWrite(next);
    }

    internal IReadOnlyList<LocalCustomDeck> HiddenDecks => data.CustomDecks.Where(deck => WaitingDecks.Contains(deck.Id)).Select(Copy).ToList();
    internal int ClosedPacks => data.UnopenedPacks.Where(pack => !FairPackRules.CanOpen(pack.PackType)).Sum(pack => pack.Count);

    private static LocalEraProgress Park(LocalProfileData p) => new LocalEraProgress {
        EraId = p.ActiveEra, LastFormat = p.Format,
        LadderState = p.LadderState, WildLadderState = p.WildLadderState,
        LadderRuleVersion = p.LadderRuleVersion, WildLadderRuleVersion = p.WildLadderRuleVersion,
        LadderCalibration = p.LadderCalibration, WildLadderCalibration = p.WildLadderCalibration,
        CasualRating = p.CasualRating, WildCasualRating = p.WildCasualRating,
        StandardSeason = p.StandardSeason, WildSeason = p.WildSeason,
        StandardSeasonResetMatch = p.StandardSeasonResetMatch, WildSeasonResetMatch = p.WildSeasonResetMatch,
        SeasonCashIns = p.SeasonCashIns.Where(receipt => receipt.Format != ClassicFormat).ToList(),
        Trophies = p.Trophies,
        ClaimedStandardStarter = p.ClaimedStandardStarter,
        HiddenLoaners = p.HiddenLoaners.Where(IsStandardStarter).ToList(),
        RewardTrack = p.RewardTrack
    };
    private static bool IsStandardStarter(string key) => key.StartsWith(StarterLoanerPrefix, StringComparison.Ordinal);

    // Rows are never changed in place: a snapshot shares them, so the era being entered gets copies.
    private static void Activate(LocalProfileData p, string era, ProfileOptions options)
    {
        if (era == p.ActiveEra) return;
        var row = p.OtherEras.SingleOrDefault(other => other.EraId == era);
        p.OtherEras = p.OtherEras.Where(other => other != row).Append(Park(p)).ToList();
        row = row ?? NewEra(era, options);
        p.ActiveEra = era;
        p.LadderState = Copy(row.LadderState); p.WildLadderState = Copy(row.WildLadderState);
        p.LadderRuleVersion = row.LadderRuleVersion; p.WildLadderRuleVersion = row.WildLadderRuleVersion;
        p.LadderCalibration = row.LadderCalibration; p.WildLadderCalibration = row.WildLadderCalibration;
        p.CasualRating = row.CasualRating; p.WildCasualRating = row.WildCasualRating;
        p.StandardSeason = row.StandardSeason; p.WildSeason = row.WildSeason;
        p.StandardSeasonResetMatch = row.StandardSeasonResetMatch; p.WildSeasonResetMatch = row.WildSeasonResetMatch;
        p.SeasonCashIns = p.SeasonCashIns.Where(receipt => receipt.Format == ClassicFormat).Concat(row.SeasonCashIns.Select(SeasonCopy)).ToList();
        p.Trophies = row.Trophies.Select(Copy).ToList();
        p.ClaimedStandardStarter = row.ClaimedStandardStarter;
        p.HiddenLoaners = p.HiddenLoaners.Where(key => !IsStandardStarter(key)).Concat(row.HiddenLoaners).ToList();
        p.RewardTrack = Copy(row.RewardTrack);
    }

    private static LocalEraProgress NewEra(string era, ProfileOptions options)
    {
        var row = new LocalEraProgress { EraId = era };
        if (options?.StartLegendOne == true) row.LadderState = LegendOneState(LocalLadderMilestones
            .EvaluateCreation(LadderRules.LegendIndex, 1, MilestoneCatalog.V1).Select(reward => reward.MilestoneId));
        return row;
    }

    private static void ValidateEras(LocalProfileData profile, double legendRating)
    {
        var rows = profile.OtherEras;
        if (rows == null || rows.Any(row => row?.SeasonCashIns == null || row.Trophies == null || row.HiddenLoaners == null)
            || rows.Select(row => row.EraId ?? "").Append(profile.ActiveEra ?? "").Distinct().Count() != rows.Count + 1
            || rows.Select(row => row.LastFormat).Append(profile.Format).Append(profile.MissingFormat).Append(profile.MovedFrom == "" ? null : profile.MovedFrom).Concat(rows.Select(row => row.EraId))
                .Append(profile.ActiveEra).Any(id => id != null && !LocalShop.ValidId(id))
            || profile.Pending != null && !InEra(profile, profile.Pending)
            || profile.Matches.Any(match => match?.EraId != profile.ActiveEra && rows.All(row => row.EraId != match?.EraId)))
            throw new InvalidOperationException("Invalid era progress.");
        foreach (var row in rows)
        {
            var view = profile.View();
            Activate(view, row.EraId, null);
            if (!ValidClaim(view.ClaimedStandardStarter, StarterLoanerPrefix) || !view.HiddenLoaners.All(IsStarterLoanerShape)
                || view.RewardTrack == null && view.Matches.Any(match => InEra(view, match) && match?.RewardVersion == LocalEconomy.TrackRewardVersion && match.Result != "Abandoned"))
                throw new InvalidOperationException("Invalid era progress.");
            ValidateRewardTrack(view.RewardTrack);
            ValidateLadder(view, legendRating);
        }
        var trophies = rows.SelectMany(row => row.Trophies).Concat(profile.Trophies ?? Enumerable.Empty<LocalTrophy>()).ToList();
        if (trophies.Any(trophy => trophy == null) || trophies.Select(trophy => trophy.Id).Distinct().Count() != trophies.Count)
            throw new InvalidOperationException("Duplicate rank trophy.");
    }
}
