using System;
using System.Collections.Generic;
using BepInEx.Logging;

// Connects the active save's rewards track and quests to the Journal's pages.
internal static class NativeJournal
{
    private static ManualLogSource log;
    private static LocalProfile Profile => NativeUIProbe.RewardProfile;

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        NativeRewardTrack.Source = () => Profile?.RewardTrackView();
        NativeRewardTrack.Claimer = Claim;
        NativeRewardTrack.CosmeticClaimer = ClaimCosmetic;
        NativeQuestPage.Source = () => Profile?.Quests() ?? Array.Empty<QuestView>();
        NativeQuestPage.Chain = () => Profile?.LadderQuests() ?? Array.Empty<QuestView>();
        NativeQuestPage.Swap = (pool, slot) => Profile?.SwapQuest(pool, slot) == true;
    }

    private static TrackReward Claim(int level)
    {
        if (Profile?.ClaimTrackLevel(level, out var paid) != true) return null;
        ShowBalances();
        return paid;
    }

    private static TrackReward ClaimCosmetic(int level, string skin, string expectedOffer)
    {
        if (Profile?.PackRevealPending == true)
        {
            FinishPackFirst();
            return null;
        }
        if (Profile?.ClaimTrackCosmetic(level, skin, expectedOffer, out var paid) != true)
        {
            DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo { m_id = "SOLOSTONE_TRACK_OFFER_CHANGED", m_headerText = "Rewards Track",
                m_text = "This reward is no longer available. Reopen the Journal to refresh the rewards.", m_responseDisplay = AlertPopup.ResponseDisplay.OK });
            return null;
        }
        ShowBalances();
        foreach (var refresh in new Action[] { NativeUIProbe.AddNativePremiumGrants, NativeUIProbe.RefreshCosmetics })
            try { refresh(); }
            catch (Exception error) { log?.LogWarning("REWARD_TRACK cosmetics: " + error.Message); }
        return paid;
    }

    internal static void FinishPackFirst() =>
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo { m_id = "SOLOSTONE_TRACK_PACK_PENDING", m_headerText = "Journal",
            m_text = "Finish opening your packs first.", m_responseDisplay = AlertPopup.ResponseDisplay.OK });

    internal static void ShowBalances()
    {
        foreach (var refresh in new Action[] { NativeUIProbe.PublishBoosters, () => NativeShop.RefreshGold(true), () => NativeCrafting.RefreshProfileDust(Profile) })
            try { refresh(); }
            catch (Exception error) { log?.LogWarning("REWARD_TRACK projection: " + error.Message); }
    }
}
