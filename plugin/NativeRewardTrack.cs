using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using PegasusShared;
using PegasusUtil;
using NativeTrack = Hearthstone.Progression.RewardTrack;

internal static class NativeRewardTrack
{
    private const int FirstId = 990000000, TrackId = FirstId + 1, LevelIds = FirstId + 1000, ListIds = FirstId + 10000, ItemIds = FirstId + 20000,
        TokenSetIds = FirstId + 30000;
    private static ManualLogSource log;
    private static string installed, bonusSummary;
    private static LocalProfile installedOwner;
    private static NativeTrack installedTrack;
    private static ConditionalWeakTable<RewardTrackNodeRewardsDataModel, object> displayedLevels =
        new ConditionalWeakTable<RewardTrackNodeRewardsDataModel, object>();
    private static int lastListed;
    private static Dictionary<int, TrackReward> cosmeticOffers = new Dictionary<int, TrackReward>();
    private static ConditionalWeakTable<RewardTrackNodeRewardsDataModel, TrackReward> displayedOffers =
        new ConditionalWeakTable<RewardTrackNodeRewardsDataModel, TrackReward>();
    private static Dictionary<int, TrackReward> invitations = new Dictionary<int, TrackReward>();
    private static Dictionary<int, string> pendingBonuses = new Dictionary<int, string>();

    internal static Func<TrackView> Source;

    private static NativeTrack Track => RewardTrackManager.Get()?.GetRewardTrack(Global.RewardTrackType.GLOBAL);
    internal static bool Ready => installedOwner != null && ReferenceEquals(installedOwner, NativeUIProbe.RewardProfile)
        && ReferenceEquals(installedTrack, Track) && Track?.RewardTrackId == TrackId;
    internal static int Unclaimed => Ready ? Track.TrackDataModel.Unclaimed : 0;
    internal static string Name => Ready ? Track.TrackDataModel.Name : "";

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        var claim = AccessTools.Method(typeof(RewardTrackItemClaimListener), "ClaimReward")
            ?? throw new MissingMethodException("RewardTrackItemClaimListener", "ClaimReward");
        var page = AccessTools.Method(typeof(RewardTrackDisplay), "Awake") ?? throw new MissingMethodException("RewardTrackDisplay", "Awake");
        var second = AccessTools.Method(typeof(ProgressUtils), "HasOwnedRewardTrackPaidType", new[] { typeof(RewardTrackDbfRecord), typeof(RewardTrackPaidType) })
            ?? throw new MissingMethodException("ProgressUtils", "HasOwnedRewardTrackPaidType");
        var node = AccessTools.Method(typeof(RewardTrackFactory), nameof(RewardTrackFactory.CreateRewardTrackNodeRewardsDataModel)) ?? throw new MissingMethodException("RewardTrackFactory", "CreateRewardTrackNodeRewardsDataModel");
        var apply = AccessTools.Method(typeof(NativeTrack), "ApplyRewardTrackStateToNodes", Type.EmptyTypes)
            ?? throw new MissingMethodException("RewardTrack", "ApplyRewardTrackStateToNodes");
        DustGlow.Initialize(harmony);
        harmony.Patch(apply, postfix: new HarmonyMethod(typeof(NativeRewardTrack), nameof(RestorePendingNodes)));
        harmony.Patch(node, postfix: new HarmonyMethod(typeof(NativeRewardTrack), nameof(DescribeNode)));
        harmony.Patch(second, prefix: new HarmonyMethod(typeof(NativeRewardTrack), nameof(SecondRowIsOpen)));
        harmony.Patch(page, postfix: new HarmonyMethod(typeof(NativeRewardTrack), nameof(DressPage)));
        harmony.Patch(claim, prefix: new HarmonyMethod(typeof(NativeRewardTrack), nameof(ClaimLocally)));
    }

    internal static bool Refresh(bool journal = false)
    {
        var view = Source?.Invoke();
        if (view == null || Track == null) return false;
        if (journal) view = view.ForJournal();
        if (installed != view.Contents || !Ready) Install(view);
        ApplyState(view);
        return true;
    }

    private static void ApplyState(TrackView view)
    {
        var state = new PlayerRewardTrackState { RewardTrackId = TrackId, IsActiveRewardTrack = true, Level = view.Level, Xp = view.Xp };
        state.TrackLevel.AddRange(view.Levels.Select(level => new PlayerRewardTrackLevelState {
            Level = level.Level, FreeRewardStatus = (int)(level.Claimed || level.AutomaticPending ? NativeTrack.RewardStatus.ACKED : NativeTrack.RewardStatus.UNKNOWN),
            PaidRewardStatus = (int)(level.CosmeticClaimed ? NativeTrack.RewardStatus.ACKED : NativeTrack.RewardStatus.UNKNOWN), PaidPremiumRewardStatus = 0
        }));
        Track.HandleRewardTrackStateUpdate(state);
        Track.TrackDataModel.SeasonLastSeen = Track.TrackDataModel.Season;
    }

    private static void Install(TrackView view)
    {
        installed = null;
        installedOwner = null;
        displayedLevels = new ConditionalWeakTable<RewardTrackNodeRewardsDataModel, object>();
        if (Track.IsValid) Track.Reset();
        displayedOffers = new ConditionalWeakTable<RewardTrackNodeRewardsDataModel, TrackReward>();
        GameDbf.RewardTrack.RemoveRecordsWhere(row => row.ID == TrackId);
        GameDbf.RewardTrackLevel.RemoveRecordsWhere(row => row.RewardTrackId == TrackId);
        GameDbf.RewardList.RemoveRecordsWhere(row => row.ID >= ListIds && row.ID < ItemIds);
        GameDbf.RewardItem.RemoveRecordsWhere(row => row.ID >= ItemIds && row.ID < TokenSetIds);
        Add(GameDbf.RewardTrack, new RewardTrackDbfRecord(), TrackId, "NAME", Text(view.Name), "VERSION", 1, "SEASON", 1,
            "REWARD_TRACK_TYPE", (int)Global.RewardTrackType.GLOBAL, "LEVEL_CAP_SOFT", view.JournalSoftCap);
        int lists = ListIds, items = ItemIds;
        int List(TrackReward reward)
        {
            int list = lists++;
            Add(GameDbf.RewardList, new RewardListDbfRecord(), list, "DESCRIPTION", Text(Describe(reward)), "CHOOSE_ONE", reward.SkinChoices.Count > 0);
            foreach (var item in Items(reward)) Add(GameDbf.RewardItem, item, items++, "REWARD_LIST_ID", list);
            return list;
        }
        foreach (var level in view.Levels)
        {
            var row = Set(new RewardTrackLevelDbfRecord(), "REWARD_TRACK_ID", TrackId, "LEVEL", level.Level, "XP_NEEDED", level.XpToNext, "FREE_REWARD_LIST", List(level.Reward));
            if (level.Cosmetic != null) Set(row, "PAID_REWARD_LIST", List(level.Cosmetic));
            Add(GameDbf.RewardTrackLevel, row, LevelIds + level.Level);
        }
        invitations = view.Levels.Where(level => level.Reward.Invitation != null).ToDictionary(level => level.Level, level => level.Reward);
        cosmeticOffers = view.Levels.Where(level => level.Cosmetic != null).ToDictionary(level => level.Level, level => level.Cosmetic);
        pendingBonuses = view.Levels.Where(level => level.AutomaticPending).ToDictionary(level => level.Level, level => level.Reward.Text);
        var bonus = view.Levels.SelectMany(level => new[] { level.Cosmetic, level.Reward }).FirstOrDefault(reward => reward?.RandomCard != null);
        bonusSummary = bonus == null ? null : RewardTrackText.BonusSummary(bonus, view.LastListedLevel);
        lastListed = view.LastListedLevel;
        installedTrack = Track;
        installedOwner = NativeUIProbe.RewardProfile;
        installed = view.Contents;
        log?.LogInfo("NATIVE_REWARD_TRACK installed levels=" + view.Levels.Count);
    }

    private static IEnumerable<RewardItemDbfRecord> Items(TrackReward reward)
    {
        if (reward.Packs > 0)
            yield return Item(RewardItem.RewardType.BOOSTER, reward.Packs, "BOOSTER", FairPackRules.NativeBoosterId(reward.PackType));
        if (reward.Gold > 0) yield return Item(RewardItem.RewardType.GOLD, reward.Gold);
        if (reward.Dust > 0) yield return Item(RewardItem.RewardType.DUST, reward.Dust);
        if (reward.RandomCard != null)
            yield return Item(RewardItem.RewardType.RANDOM_CARD, 1, "RANDOM_CARD_BOOSTER_CARD_SET", TokenSet((TAG_RARITY)(int)reward.RandomCard), "CARD_PREMIUM_LEVEL", reward.RandomCardPremium);
        if (reward.EpicTokens > 0)
            yield return Item(RewardItem.RewardType.RANDOM_CARD, reward.EpicTokens, "RANDOM_CARD_BOOSTER_CARD_SET", TokenSet(TAG_RARITY.EPIC));
        if (reward.LegendaryTokens > 0)
            yield return Item(RewardItem.RewardType.RANDOM_CARD, reward.LegendaryTokens, "RANDOM_CARD_BOOSTER_CARD_SET", TokenSet(TAG_RARITY.LEGENDARY));
        foreach (string skin in reward.HeroSkin == null ? reward.SkinChoices : new[] { reward.HeroSkin })
            yield return Item(RewardItem.RewardType.HERO_SKIN, 1, "CARD", GameUtils.TranslateCardIdToDbId(skin));
        if (reward.CardBack > 0) yield return Item(RewardItem.RewardType.CARD_BACK, 1, "CARD_BACK", reward.CardBack);
        if (reward.Coin > 0) yield return Item(RewardItem.RewardType.CUSTOM_COIN, 1, "CUSTOM_COIN", reward.Coin);
        foreach (var card in reward.Cards)
            yield return Item(RewardItem.RewardType.CARD, card.Count, "CARD", GameUtils.TranslateCardIdToDbId(card.Id), "CARD_PREMIUM_LEVEL", card.Premium);
    }

    private static string Describe(TrackReward reward) =>
        RewardTrackText.Describe(reward, reward.Packs == 0 ? null : GameDbf.Booster.GetRecord(FairPackRules.NativeBoosterId(reward.PackType))?.Name?.GetString());

    internal static RewardListDataModel RewardList(TrackReward reward)
    {
        var list = new RewardListDataModel { Items = new DataModelList<RewardItemDataModel>(), Description = Describe(reward) };
        foreach (var item in Items(reward).SelectMany(row => RewardFactory.CreateRewardItemDataModel(row))) list.Items.Add(item);
        return list;
    }

    private static RewardItemDbfRecord Item(RewardItem.RewardType type, int quantity, params object[] more) =>
        Set(Set(new RewardItemDbfRecord(), "REWARD_TYPE", (int)type, "QUANTITY", quantity), more);

    // The client draws a random card of a rarity from a set row; a craft token has no picture of its own.
    private static int TokenSet(TAG_RARITY rarity)
    {
        int id = TokenSetIds + (int)rarity;
        if (GameDbf.BoosterCardSet.GetRecord(id) == null) Add(GameDbf.BoosterCardSet, new BoosterCardSetDbfRecord(), id, "RARITY", (int)rarity);
        return id;
    }

    private static T Set<T>(T row, params object[] columns) where T : DbfRecord
    {
        for (int i = 0; i < columns.Length; i += 2) row.SetVar((string)columns[i], columns[i + 1]);
        return row;
    }

    private static void Add<T>(Dbf<T> table, T row, int id, params object[] columns) where T : DbfRecord, new()
    {
        row.SetID(id);
        table.AddRecord(Set(row, columns));
    }

    private static DbfLocValue Text(string text)
    {
        var value = new DbfLocValue(true);
        value.SetString(text);
        return value;
    }

    private static bool SecondRowIsOpen(RewardTrackDbfRecord rewardTrackRecord, RewardTrackPaidType paidType, ref bool __result)
    {
        if (rewardTrackRecord?.ID != TrackId || paidType != RewardTrackPaidType.RTPT_PAID) return true;
        __result = true;
        return false;
    }

    private static bool ClaimLocally(RewardTrackItemClaimListener __instance, bool chooseOne)
    {
        try
        {
            var widget = __instance.GetComponent<WidgetTemplate>();
            var node = widget?.GetDataModel<RewardTrackNodeRewardsDataModel>();
            if (node == null || node.RewardTrackId != TrackId) return !Ready;
            if (!Ready || NativeJournal.Busy || !displayedLevels.TryGetValue(node, out _)) return false;
            LocalProfile.PendingProfileWrite write = null;
            bool second = node.PaidType == RewardTrackPaidType.RTPT_PAID;
            TrackReward paid = null;
            if (second)
            {
                if (displayedOffers.TryGetValue(node, out var offer) && chooseOne == (offer.SkinChoices.Count > 0))
                {
                    int picked = chooseOne ? (widget.GetDataModel<EventDataModel>()?.Payload as RewardItemDataModel)?.AssetId ?? 0 : 0;
                    string skin = picked == 0 ? null : GameUtils.TranslateDbIdToCardId(GameDbf.RewardItem.GetRecord(picked)?.Card ?? 0);
                    if (installedOwner.PackRevealPending) { NativeJournal.FinishPackFirst(); return false; }
                    write = installedOwner.BeginClaimTrackCosmetic(node.Level, skin, offer.Contents(), out paid);
                }
                if (write == null)
                {
                    DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo { m_id = "SOLOSTONE_TRACK_OFFER_CHANGED", m_headerText = "Rewards Track",
                        m_text = "This reward is no longer available. Reopen the Journal to refresh the rewards.", m_responseDisplay = AlertPopup.ResponseDisplay.OK });
                    // Rebuilt on the next entry: a refresh now can replace models still bound to the open Journal.
                    installed = null;
                    return false;
                }
            }
            // The client routes an earned, unchecked node to ClaimReward even with IsClaimable off.
            else if (node.PaidType == RewardTrackPaidType.RTPT_FREE && pendingBonuses.TryGetValue(node.Level, out var reason))
            {
                DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo { m_id = "SOLOSTONE_TRACK_WAITING",
                    m_headerText = RewardTrackText.PendingSummary(node.Level), m_text = reason, m_responseDisplay = AlertPopup.ResponseDisplay.OK });
                return false;
            }
            else if (node.PaidType == RewardTrackPaidType.RTPT_FREE)
                write = installedOwner.BeginClaimTrackLevel(node.Level, out paid);
            int level = node.Level;
            NativeJournal.Save(write, () => PresentClaim(paid, level));
        }
        catch (Exception error) { log?.LogWarning("NATIVE_REWARD_TRACK claim: " + error); }
        return false;
    }

    private static void PresentClaim(TrackReward paid, int level)
    {
        NativeJournal.ShowReward(paid);
        if (paid.Invitation != null) EraSwitch.Invite(paid.Invitation);
        ApplyState(Source().ForJournal());
        installed = null;
        string title = GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_REWARD_SCROLL_TITLE", level);
        var scroll = new RewardScrollDataModel { DisplayName = title, Description = Describe(paid),
            RewardList = RewardList(paid), WillFavoriteItem = false };
        scroll.AllowGoToCollection = scroll.AllowQuickEquip = false;
        var presenter = RewardTrackManager.Get().GetRewardPresenter();
        presenter.EnqueueReward(scroll, null);
        if (!presenter.IsShowingReward()) ShowNext();
    }

    // Page changes and state updates copy ACKED back into the visible nodes after creation.
    private static void RestorePendingNodes(NativeTrack __instance)
    {
        if (pendingBonuses.Count == 0 || __instance.RewardTrackId != TrackId) return;
        var nodes = __instance.NodesDataModel?.Nodes;
        if (nodes == null) return;
        for (int i = 0; i < nodes.Count; i++)
        {
            var free = nodes[i]?.FreeRewards;
            if (free != null && pendingBonuses.ContainsKey(free.Level)) ShowPending(free);
        }
    }

    private static void ShowPending(RewardTrackNodeRewardsDataModel node)
    {
        node.Summary = RewardTrackText.PendingSummary(node.Level);
        node.IsClaimed = false;
        node.IsClaimable = false;
    }

    private static void DescribeNode(RewardTrackNodeRewardsDataModel __result)
    {
        if (__result?.RewardTrackId != TrackId) return;
        displayedLevels.GetValue(__result, _ => new object());
        if (__result.PaidType == RewardTrackPaidType.RTPT_PAID && cosmeticOffers.TryGetValue(__result.Level, out var offer))
        {
            displayedOffers.Remove(__result);
            displayedOffers.Add(__result, offer);
        }
        if (__result.PaidType == RewardTrackPaidType.RTPT_FREE && invitations.TryGetValue(__result.Level, out var invitation))
        {
            __result.Summary = EraHistory.Label(invitation.Invitation);
            __result.Items = new RewardListDataModel { Description = Describe(invitation), Items = new DataModelList<RewardItemDataModel> {
                new RewardItemDataModel { ItemType = RewardItemType.REWARD_TRACK_XP, Quantity = 1 } } };
            return;
        }
        // Past the listed levels the client words every reward as an amount of gold.
        if (__result.Level <= lastListed) return;
        if (__result.PaidType == RewardTrackPaidType.RTPT_FREE && pendingBonuses.ContainsKey(__result.Level))
            ShowPending(__result);
        else if (__result.Items?.Items?.FirstOrDefault()?.ItemType == RewardItemType.RANDOM_CARD)
            __result.Summary = bonusSummary;
    }

    private static void DressPage(RewardTrackDisplay __instance)
    {
        if (!Ready) return;
        __instance.transform.Find("Root/FrameUI/RewardTrackShopButton")?.gameObject.SetActive(false);
        var line = __instance.transform.Find("Root/FrameUI/TrackReset_Text")?.GetComponent(DeckLayout.MenuTextType);
        if (line != null) ProfileFormKit.SetText(line, Name);
    }

    private static readonly FieldInfo ScrollHidden = AccessTools.Field(typeof(RewardScroll), "OnRewardScrollHidden");

    // The client's presenter hears of a hidden scroll only through the callback it sets as the scroll shows.
    internal static bool DismissScroll()
    {
        if (RewardTrackManager.Get()?.GetRewardPresenter().IsShowingReward() != true) return false;
        var scroll = NativePetHost.FindScroll();
        if (scroll != null && ScrollHidden?.GetValue(scroll) != null) scroll.Hide();
        return true;
    }

    private static void ShowNext() => RewardTrackManager.Get()?.GetRewardPresenter().ShowNextReward(ShowNext);
}
