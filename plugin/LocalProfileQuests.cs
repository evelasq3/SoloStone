using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Completed quests add XP and are replaced in the settlement commit.
public sealed partial class LocalProfile
{
    private static readonly Lazy<Dictionary<QuestPoolKind, IReadOnlyList<QuestRule>>> offeredQuests = new Lazy<Dictionary<QuestPoolKind, IReadOnlyList<QuestRule>>>(() => {
        var cards = LocalShop.StandardCollectionCards.ToList();
        return new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly }.ToDictionary(pool => pool, pool => TrackQuestRules.Current.Offered(pool, cards, FairPackRules.NewestSet));
    });

    private const string QuestName = "Ranked";

    private static int RollTrack(LocalProfileData profile, LocalRewardTrack track, int bound) =>
        FairPackRules.Roll((ulong)profile.PackSeed, track.Rolls++, "rewards-track", bound);

    private static void DealQuests(LocalProfileData profile, LocalRewardTrack track)
    {
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
        {
            var quests = QuestsOf(track, pool);
            var offered = offeredQuests.Value[pool];
            int slots = TrackQuestRules.Current.Slots(pool);
            ReconcileQuestSlots(quests, offered, slots);
            while (quests.Count < slots) quests.Add(PickQuest(profile, track, pool, null));
        }
    }

    internal static void ReconcileQuestSlots(List<LocalTrackQuest> quests, IReadOnlyList<QuestRule> offered, int slots)
    {
        var saved = quests.GroupBy(quest => quest.Id).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var retained = offered.Where(rule => rule.Always)
            .Select(rule => saved.TryGetValue(rule.Id, out var quest) ? quest : new LocalTrackQuest { Id = rule.Id }).ToList();
        var optional = new HashSet<string>(offered.Where(rule => !rule.Always).Select(rule => rule.Id), StringComparer.Ordinal);
        retained.AddRange(quests.Where(quest => optional.Remove(quest.Id)).Take(slots - retained.Count));
        quests.Clear();
        quests.AddRange(retained);
    }

    private static List<LocalTrackQuest> QuestsOf(LocalRewardTrack track, QuestPoolKind pool) => pool == QuestPoolKind.Daily ? track.Daily : track.Weekly;

    private static LocalTrackQuest PickQuest(LocalProfileData profile, LocalRewardTrack track, QuestPoolKind pool, string last)
    {
        var held = QuestsOf(track, pool).Select(quest => quest.Id).ToList();
        var free = offeredQuests.Value[pool].Where(quest => !quest.Always && !held.Contains(quest.Id) && quest.Id != last).ToList();
        return new LocalTrackQuest { Id = free[RollTrack(profile, track, free.Count)].Id };
    }

    private static void SettleQuests(LocalProfileData next, LocalRewardTrack track, LocalMatchRecord match, LocalAchievementMatchEvidence evidence)
    {
        DealQuests(next, track);
        var played = new QuestMatch { Class = match.DeckHero == null ? null : LocalCoreProgression.ClassName(match.DeckHero), NewestSet = FairPackRules.NewestSet,
            Won = match.Result == "Won", Ranked = ArenaRules.IsRanked(match.Mode), Evidence = evidence };
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
        {
            var quests = QuestsOf(track, pool);
            for (int slot = 0; slot < quests.Count; slot++)
            {
                var rule = TrackQuestRules.Current.Find(quests[slot].Id);
                if (!Advance(quests[slot], rule, played)) continue;
                RecordQuestXp(match.Track, rule.Id, RewardTrackRules.Current.AtPace(rule.Xp, match.GrindTier));
                quests[slot] = rule.Always ? new LocalTrackQuest { Id = rule.Id } : PickQuest(next, track, pool, rule.Id);
            }
        }
        track.DailySwapped = track.WeeklySwapped = false;
    }

    // Reaching a floor of a ladder for the first time finishes its quest, however short the match was.
    private static void SettleLadderQuests(LocalMatchRecord match)
    {
        foreach (var tier in match.TierRewards ?? new List<LocalTierReward>())
        {
            var rule = TrackQuestRules.Current.ForMilestone(tier.MilestoneId);
            if (rule == null) continue;
            RecordQuestXp(match.Track, rule.Id, RewardTrackRules.Current.AtPace(rule.Xp, match.GrindTier));
        }
    }

    private static void RecordQuestXp(LocalTrackReceipt receipt, string id, int xp)
    {
        receipt.Quests.Add(id);
        receipt.QuestXpAmounts.Add(xp);
        receipt.QuestXp = checked(receipt.QuestXp + xp);
        receipt.XpGained = checked(receipt.XpGained + xp);
    }

    private const int ChainLength = 4;   // one row of the client's chain window

    // The next floors of the ladder played last, Standard before any. Only the first one is running.
    internal IReadOnlyList<QuestView> LadderQuests()
    {
        string mode = data.Matches.LastOrDefault(match => match.Ladder != null)?.Mode;
        bool wild = mode == CasualRules.WildRanked, classic = mode == CasualRules.ClassicRanked;
        var state = wild ? data.WildLadderState : classic ? data.ClassicLadderState : data.LadderState;
        string Floor(MilestoneDefinition row) => !wild && !classic ? row.Id
            : (wild ? "wild-" : "classic-") + (row.Id == "legend" ? row.Id : row.Threshold.ToString(CultureInfo.InvariantCulture));
        var quests = MilestoneCatalog.Track.Milestones.Where(row => (row.Kind == "StarIndex" || !wild && !classic)
                && state?.FloorsRewarded.Contains(Floor(row)) != true)
            .Select(row => (Milestone: row, Rule: TrackQuestRules.Current.ForMilestone(row.Id))).Where(row => row.Rule != null).Take(ChainLength).ToList();
        return quests.Select((row, index) => {
            bool cardBack = classic ? row.Milestone.Id == "legend" && ClassicLegendBackAvailable(data) : !wild && row.Milestone.Grants.Any(grant => grant.Kind == "CardBack");
            int xp = RewardTrackRules.Current.AtPace(row.Rule.Xp, data.GrindTier);
            return new QuestView { Id = row.Rule.Number, Pool = QuestPoolKind.Ladder, Quota = row.Rule.Quota, Xp = xp, Name = row.Rule.Name,
                Icons = new[] { row.Rule.Icon }, Waiting = index > 0, Next = index + 1 < quests.Count ? quests[index + 1].Rule.Number : 0,
                Progress = row.Milestone.Kind == "StarIndex" ? Math.Min(row.Rule.Quota, state?.BestStarIndex ?? 0) : 0,
                Text = row.Rule.LadderText(wild ? "Wild" : classic ? "Classic" : "Ranked", xp, cardBack) };
        }).ToList();
    }

    private static bool Advance(LocalTrackQuest quest, QuestRule rule, QuestMatch played)
    {
        int amount = played.Amount(rule);
        if (amount > 0 && rule.Count == QuestCount.ClassWins)
        {
            if (quest.Classes.Contains(played.Class)) amount = 0;
            else quest.Classes.Add(played.Class);
        }
        quest.Progress = (int)Math.Min(rule.Quota, (long)quest.Progress + amount);
        return quest.Progress >= rule.Quota;
    }

    // Swaps one quest for another: one of each kind between two matches.
    internal bool SwapQuest(QuestPoolKind pool, int slot)
    {
        if (!CanSwap(DealtTrack(data), pool, slot)) return false;
        var next = Snapshot();
        var track = GetOrCreateTrack(next);
        DealQuests(next, track);
        var quests = QuestsOf(track, pool);
        quests[slot] = PickQuest(next, track, pool, quests[slot].Id);
        if (pool == QuestPoolKind.Daily) track.DailySwapped = true;
        else track.WeeklySwapped = true;
        Commit(next);
        return true;
    }

    private static bool CanSwap(LocalRewardTrack track, QuestPoolKind pool, int slot)
    {
        if (pool != QuestPoolKind.Daily && pool != QuestPoolKind.Weekly) return false;
        var quests = QuestsOf(track, pool);
        return !(pool == QuestPoolKind.Daily ? track.DailySwapped : track.WeeklySwapped) && slot >= 0 && slot < quests.Count
            && !TrackQuestRules.Current.Find(quests[slot].Id).Always;
    }

    // The quests a save without progress sees are the ones its first match counts for: the deal depends only on the save.
    private static LocalRewardTrack DealtTrack(LocalProfileData profile)
    {
        var track = Copy(profile.RewardTrack) ?? new LocalRewardTrack();
        DealQuests(profile, track);
        return track;
    }

    internal IReadOnlyList<QuestView> Quests()
    {
        var track = DealtTrack(data);
        var views = new List<QuestView>();
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
            views.AddRange(QuestsOf(track, pool).Select((quest, slot) => {
                var rule = TrackQuestRules.Current.Find(quest.Id);
                return new QuestView { Id = rule.Number, Pool = pool, Slot = slot, Progress = quest.Progress, Quota = rule.Quota, Xp = RewardTrackRules.Current.AtPace(rule.Xp, data.GrindTier),
                    Name = rule.Name, Text = rule.TextFor(QuestName), Icons = rule.Classes == null ? new[] { rule.Icon } : ClassIcons(rule.Classes), CanSwap = CanSwap(track, pool, slot) };
            }));
        views.AddRange(LadderQuests().Take(1));
        return views;
    }

    internal QuestView FinishedQuest(int number) =>
        TrackQuestRules.Current.Finished(number, RewardTrackRules.Current, data.GrindTier, QuestName);

    internal static QuestView FinishedQuest(string id, int xp, bool wild, bool classic)
    {
        var rule = TrackQuestRules.Current.Find(id);
        string ladder = wild ? "Wild" : classic ? "Classic" : QuestName;
        return TrackQuestRules.Finished(rule, xp, rule.Pool == QuestPoolKind.Ladder ? ladder : QuestName);
    }

    private static string[] ClassIcons(IEnumerable<string> classes) => new[] { "Default" }.Concat(classes.Select(name => "Class_" + name.Replace(" ", ""))).ToArray();

    // Older receipts only have the total. A retired quest also makes the named breakdown unavailable.
    internal static bool CanDescribeQuestXp(int total, IReadOnlyList<string> ids, IReadOnlyList<int> amounts)
    {
        var rules = TrackQuestRules.Current;
        return amounts != null && amounts.Count == ids.Count && amounts.Sum(xp => (long)xp) == total
            && ids.Zip(amounts, (id, xp) => xp >= 0 && (xp == 0 || rules.Find(id) != null)).All(valid => valid);
    }

    internal static string QuestText(LocalTrackReceipt receipt)
    {
        string text = "";
        if (CanDescribeQuestXp(receipt.QuestXp, receipt.Quests, receipt.QuestXpAmounts))
        {
            for (int i = 0; i < receipt.Quests.Count; i++)
            {
                int xp = receipt.QuestXpAmounts[i];
                if (xp > 0) text += "\nQuest complete: " + TrackQuestRules.Current.Find(receipt.Quests[i]).Name + ", " + xp + " XP";
            }
        }
        else if (receipt.QuestXp > 0) text += "\nQuests complete: " + receipt.QuestXp + " XP";
        return text;
    }
}
