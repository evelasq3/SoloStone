using System;
using BepInEx.Logging;

internal static class NativeJournal
{
    private static ManualLogSource log;
    private static LocalProfile Profile => NativeUIProbe.RewardProfile;

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        NativeRewardTrack.Source = () => Profile?.RewardTrackView();
        NativeQuestPage.Source = () => Profile?.Quests() ?? Array.Empty<QuestView>();
        NativeQuestPage.Chain = () => Profile?.LadderQuests() ?? Array.Empty<QuestView>();
    }

    private static LocalProfile.PendingProfileWrite pending;
    private static Action onSaved, onFailed;
    private static int generation;
    internal static bool Busy => pending != null;

    internal static void Save(LocalProfile.PendingProfileWrite write, Action saved, Action failed = null)
    {
        if (write == null) { failed?.Invoke(); return; }
        pending = write;
        generation = NativeAchievements.Generation;
        onSaved = saved;
        onFailed = failed;
    }

    internal static void Update()
    {
        if (pending?.Task.IsCompleted != true) return;
        var write = pending;
        var saved = onSaved;
        var failed = onFailed;
        pending = null;
        onSaved = onFailed = null;
        bool current = NativeAchievements.Active && generation == NativeAchievements.Generation
            && ReferenceEquals(write.Owner, Profile);
        try { write.Owner.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult()); }
        catch (Exception error)
        {
            write.Owner.AbortProfileWrite(write);
            log?.LogWarning("JOURNAL save: " + error);
            if (current)
            {
                failed?.Invoke();
                NativeProfileSelector.ShowError(error.Message);
            }
            return;
        }
        if (!current) return;
        try { saved(); }
        catch (Exception error) { log?.LogWarning("JOURNAL display: " + error); }
    }

    internal static void ShowReward(TrackReward paid)
    {
        void Refresh(Action action)
        {
            try { action(); }
            catch (Exception error) { log?.LogWarning("REWARD_TRACK projection: " + error.Message); }
        }
        if (paid.Gold > 0) Refresh(() => NativeShop.RefreshGold(true));
        if (paid.Dust > 0) Refresh(() => NativeCrafting.RefreshProfileDust(Profile));
        if (paid.Packs > 0) Refresh(NativeUIProbe.PublishBoosters);
        if (paid.Cards.Count > 0) Refresh(() => NativeUIProbe.ProjectTrackClaim(paid.Cards));
        if (paid.HeroSkin != null) Refresh(NativeUIProbe.RefreshHeroSkins);
        if (paid.Coin > 0) Refresh(NativeUIProbe.RefreshCoins);
        if (paid.CardBack > 0) Refresh(NativeUIProbe.RefreshCardBacks);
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
