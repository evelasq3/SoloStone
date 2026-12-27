using System.Collections.Generic;
using System.Globalization;

internal static class RewardTrackText
{
    internal static string PendingSummary(int level) => "Level " + level.ToString(CultureInfo.InvariantCulture);

    internal static string Describe(TrackReward reward, string packName = null)
    {
        if (reward.Text != null) return reward.Text;
        var parts = new List<string>();
        if (reward.Packs > 0) parts.Add(Count(reward.Packs, packName == null ? "card pack" : packName + " pack"));
        if (reward.Gold > 0) parts.Add(Number(reward.Gold) + " Gold");
        if (reward.Dust > 0) parts.Add(Number(reward.Dust) + " Arcane Dust");
        if (reward.EpicTokens > 0) parts.Add(Token(reward.EpicTokens, "Epic"));
        if (reward.LegendaryTokens > 0) parts.Add(Token(reward.LegendaryTokens, "Legendary"));
        if (reward.SkinChoices.Count > 0) parts.Add("A hero skin of your choice");
        if (reward.HeroSkin != null) parts.Add("Hero skin");
        if (reward.CardBack > 0) parts.Add("Card back");
        if (reward.Coin > 0) parts.Add("Coin");
        return string.Join(", ", parts);
    }

    // Under the enlarged card of a level past the listed ones.
    internal static string BonusSummary(TrackReward reward, int lastListedLevel) =>
        "Earn a " + (reward.RandomCardPremium == 1 ? "Golden " : "") + "card for every level after " + Number(lastListedLevel);

    private static string Token(int count, string rarity) => count == 1 ? "Craft any " + rarity + " card for free" : "Craft any " + count + " " + rarity + " cards for free";
    private static string Count(int count, string noun) => Number(count) + " " + noun + (count == 1 ? "" : "s");
    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
