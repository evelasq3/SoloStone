internal static class JournalActions
{
    internal static bool ClaimTrackLevel(this LocalProfile profile, int level) =>
        Finish(profile.BeginClaimTrackLevel(level, out _));

    internal static bool ClaimTrackCosmetic(this LocalProfile profile, int level, string choice = null) =>
        Finish(profile.BeginClaimTrackCosmetic(level, choice, null, out _));

    internal static bool ClaimTrackCosmetic(this LocalProfile profile, int level, string choice, string expectedOffer, out TrackReward paid) =>
        Finish(profile.BeginClaimTrackCosmetic(level, choice, expectedOffer, out paid));

    internal static bool ClaimFeat(this LocalProfile profile, string id) => Finish(profile.BeginClaimFeat(id));

    internal static bool SwapQuest(this LocalProfile profile, QuestPoolKind pool, int slot) =>
        Finish(profile.BeginSwapQuest(pool, slot));

    private static bool Finish(LocalProfile.PendingProfileWrite write)
    {
        if (write == null) return false;
        try { write.Owner.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult()); }
        catch { write.Owner.AbortProfileWrite(write); throw; }
        return true;
    }
}
