// Matches from before the rewards track paid gold and dust when they settled. A match pending from then still does.
internal static class GoldReceipts
{
    internal static LocalMatchRecord PaysGold(this LocalProfile profile, LocalMatchRecord match)
    {
        profile.CommitChange(next => next.Pending.RewardVersion = LocalEconomy.ParticipationRewardVersion);
        match.RewardVersion = LocalEconomy.ParticipationRewardVersion;
        return match;
    }
}
