using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using PegasusUtil;

// The Journal's own Quest page, offline: the client asks QuestManager for its rows of tiles, and gets the local quests.
// The ladder quests form a chain, with the active step first and later steps available on inspection.
// A quest's swap button answers locally too.
internal static class NativeQuestPage
{
    private const int FirstId = 991000000;
    private const int DailyPool = FirstId + 1, WeeklyPool = FirstId + 2, QuestIds = FirstId + 1000, FinishedQuestIds = FirstId + 10000;
    private static ManualLogSource log;
    private static readonly FinishedQuestTiles finished = new FinishedQuestTiles(FinishedQuestIds);
    internal static Func<IReadOnlyList<QuestView>> Source;
    internal static Func<IReadOnlyList<QuestView>> Chain;
    internal static Func<QuestPoolKind, int, bool> Swap;
    internal static bool Ready => Source != null && NativeRewardTrack.Ready;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        var rows = AccessTools.Method(typeof(QuestManager), "CreateActiveQuestsDataModel")
            ?? throw new MissingMethodException("QuestManager", "CreateActiveQuestsDataModel");
        var byId = AccessTools.Method(typeof(QuestManager), "CreateQuestDataModelById") ?? throw new MissingMethodException("QuestManager", "CreateQuestDataModelById");
        var state = AccessTools.Method(typeof(QuestManager), "GetPlayerQuestStateById") ?? throw new MissingMethodException("QuestManager", "GetPlayerQuestStateById");
        var reroll = AccessTools.Method(typeof(Hearthstone.Progression.QuestTile), "RerollQuest") ?? throw new MissingMethodException("QuestTile", "RerollQuest");
        foreach (string field in new[] { "m_isRerollAnimPlaying", "m_wasRerollSuccessful", "m_grantedQuestId" })
            if (AccessTools.Field(typeof(Hearthstone.Progression.QuestTile), field) == null) throw new MissingFieldException("QuestTile", field);
        harmony.Patch(byId, prefix: new HarmonyMethod(typeof(NativeQuestPage), nameof(LocalQuest)));
        harmony.Patch(reroll, prefix: new HarmonyMethod(typeof(NativeQuestPage), nameof(SwapLocally)));
        harmony.Patch(rows, prefix: new HarmonyMethod(typeof(NativeQuestPage), nameof(LocalRow)));
        harmony.Patch(state, prefix: new HarmonyMethod(typeof(NativeQuestPage), nameof(LocalState)));
    }

    private static bool LocalRow(QuestPool.QuestPoolType questPoolType, ref QuestListDataModel __result)
    {
        if (!Ready) return true;
        __result = new QuestListDataModel { BankedQuestCountMessage = "" };
        try
        {
            foreach (var quest in Row(questPoolType)) __result.Quests.Add(Tile(quest));
        }
        catch (Exception error) { log?.LogWarning("NATIVE_QUESTS row: " + error); }
        return false;
    }

    private static IEnumerable<QuestView> Row(QuestPool.QuestPoolType pool) => Source().Where(quest => PoolType(quest.Pool) == pool);

    private static QuestPool.QuestPoolType PoolType(QuestPoolKind pool) => pool == QuestPoolKind.Weekly ? QuestPool.QuestPoolType.WEEKLY
        : pool == QuestPoolKind.Daily ? QuestPool.QuestPoolType.DAILY : QuestPool.QuestPoolType.NONE;

    // The quests of one window at the start: the weekly ones, or the others.
    internal static QuestListDataModel Notice(bool weekly)
    {
        var list = new QuestListDataModel { BankedQuestCountMessage = "" };
        foreach (var quest in Source().Where(quest => quest.Pool == QuestPoolKind.Weekly == weekly)) list.Quests.Add(Tile(quest));
        return list;
    }

    internal static void ClearFinishedQuests() => finished.Clear();

    internal static void TerminateFinishedQuests(Action terminate) => finished.Terminate(terminate);

    internal static int RegisterFinishedQuest(QuestView quest) => finished.Register(quest);

    internal static Action OnFinishedQuests(Action finishedCallback) => finished.OnFinished(finishedCallback);

    // Also asked for the finished quests the XP bar shows after a match.
    private static bool LocalQuest(int questId, ref QuestDataModel __result)
    {
        if (!Ready) return true;
        if (finished.TryGet(questId, out var paid))
        {
            __result = Tile(paid, questId);
            return false;
        }
        var quest = Source().Concat(Chain()).FirstOrDefault(row => QuestIds + row.Id == questId) ?? NativeUIProbe.RewardProfile?.FinishedQuest(questId - QuestIds);
        if (quest == null) return true;
        __result = Tile(quest);
        return false;
    }

    // The chain's window asks whether the quest that was clicked is running.
    private static bool LocalState(int questId, ref PlayerQuestState __result)
    {
        if (!Ready || Source().All(row => QuestIds + row.Id != questId)) return true;
        __result = new PlayerQuestState { QuestId = questId, Status = (int)QuestManager.QuestStatus.ACTIVE };
        return false;
    }

    private static bool SwapLocally(Hearthstone.Progression.QuestTile __instance)
    {
        if (!Ready) return true;
        try
        {
            var widget = __instance.GetComponent<WidgetTemplate>();
            var model = widget?.GetDataModel<QuestDataModel>();
            var old = model == null ? null : Source().FirstOrDefault(quest => QuestIds + quest.Id == model.QuestId);
            if (old == null || !old.CanSwap || Swap?.Invoke(old.Pool, old.Slot) != true) return false;
            var next = Source().First(quest => quest.Pool == old.Pool && quest.Slot == old.Slot);
            // The tile plays its own swap: its animation ends by asking the client for the quest granted here.
            Tiles("m_wasRerollSuccessful").SetValue(__instance, true);
            Tiles("m_grantedQuestId").SetValue(__instance, QuestIds + next.Id);
            Tiles("m_isRerollAnimPlaying").SetValue(__instance, true);
            widget.TriggerEvent("CODE_REROLLED");
            (AccessTools.Field(typeof(QuestManager), "OnQuestRerollCountChanged")?.GetValue(QuestManager.Get()) as Delegate)?.DynamicInvoke(PoolId(old.Pool), 0);
        }
        catch (Exception error) { log?.LogWarning("NATIVE_QUESTS swap: " + error); }
        return false;
    }

    private static FieldInfo Tiles(string field) => AccessTools.Field(typeof(Hearthstone.Progression.QuestTile), field);
    private static int PoolId(QuestPoolKind pool) => pool == QuestPoolKind.Weekly ? WeeklyPool : DailyPool;

    private static DataModelList<string> IconList(string[] icons)
    {
        var list = new DataModelList<string>();
        foreach (string icon in icons) list.Add(icon);
        return list;
    }

    // A chain's tile has no XP plate: it shows a reward in the place of the picture.
    private static RewardListDataModel Rewards(QuestView quest)
    {
        var items = new DataModelList<RewardItemDataModel>();
        if (quest.Pool == QuestPoolKind.Ladder) items.Add(new RewardItemDataModel { ItemType = RewardItemType.REWARD_TRACK_XP, Quantity = quest.Xp });
        return new RewardListDataModel { Items = items, Description = "" };
    }

    private static QuestDataModel Tile(QuestView quest, int? id = null) => new QuestDataModel {
        QuestId = id ?? (QuestIds + quest.Id), PoolId = PoolId(quest.Pool), DisplayMode = QuestManager.QuestDisplayMode.Default,
        PoolType = PoolType(quest.Pool), IsChainQuest = quest.Pool == QuestPoolKind.Ladder, NextInChain = quest.Next == 0 ? 0 : QuestIds + quest.Next,
        Name = quest.Name, Description = quest.Text, ToastDescription = quest.Text,
        Icon = IconList(quest.Pool == QuestPoolKind.Ladder ? Array.Empty<string>() : quest.Icons), Progress = quest.Progress, Quota = quest.Quota,
        ProgressMessage = ProgressUtils.FormatProgressMessage(quest.Progress, quest.Quota), RerollCount = quest.CanSwap ? 1 : 0,
        Status = quest.Waiting ? QuestManager.QuestStatus.UNKNOWN : QuestManager.QuestStatus.ACTIVE, RewardTrackXp = quest.Xp,
        RewardTrackType = quest.Xp > 0 ? Global.RewardTrackType.GLOBAL : Global.RewardTrackType.NONE,
        Rewards = Rewards(quest),
        TimeUntilExpiration = "", TimeUntilNextQuest = "", DeepLink = ""
    };
}
