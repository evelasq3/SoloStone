using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed partial class LocalProfile
{
    private static readonly ConcurrentDictionary<string, Dictionary<QuestPoolKind, IReadOnlyList<QuestRule>>> offeredQuests =
        new ConcurrentDictionary<string, Dictionary<QuestPoolKind, IReadOnlyList<QuestRule>>>(StringComparer.Ordinal);
    private static IReadOnlyList<QuestRule> OfferedQuests(LocalProfileData profile, QuestPoolKind pool)
    {
        string format = TrackFormat(profile);
        return offeredQuests.GetOrAdd(format ?? "", _ => {
            var cards = LocalShop.StandardCollectionCards.Where(card => LocalCardCatalog.InSetAt(format, card.Id)).ToList();
            return new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly }.ToDictionary(kind => kind, kind => TrackQuestRules.Current.Offered(kind, cards, NewestCardSet(format)));
        })[pool];
    }

    private const string QuestName = "Ranked";

    private static int RollTrack(LocalProfileData profile, LocalRewardTrack track, int bound) =>
        FairPackRules.Roll((ulong)profile.PackSeed, track.Rolls++, EraPrefix(profile) + "rewards-track", bound);

    private static void DealQuests(LocalProfileData profile, LocalRewardTrack track)
    {
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
        {
            var quests = QuestsOf(track, pool);
            var offered = OfferedQuests(profile, pool);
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
        var free = OfferedQuests(profile, pool).Where(quest => !quest.Always && !held.Contains(quest.Id) && quest.Id != last).ToList();
        return new LocalTrackQuest { Id = free[RollTrack(profile, track, free.Count)].Id };
    }

    private static void SettleQuests(LocalProfileData next, LocalRewardTrack track, LocalMatchRecord match, LocalAchievementMatchEvidence evidence)
    {
        DealQuests(next, track);
        var played = new QuestMatch { Class = match.DeckHero == null ? null : LocalCoreProgression.ClassName(match.DeckHero), NewestSet = NewestCardSet(TrackFormat(next)),
            Won = match.Result == "Won", Ranked = ArenaRules.IsRanked(match.Mode), Evidence = evidence };
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
        {
            var quests = QuestsOf(track, pool);
            for (int slot = 0; slot < quests.Count; slot++)
            {
                var rule = TrackQuestRules.Current.Find(quests[slot].Id);
                if (!Advance(quests[slot], rule, played)) continue;
                RecordQuest(match.Track, rule.Id, RewardTrackRules.Current.AtPace(rule.Xp, match.GrindTier));
                quests[slot] = rule.Always ? new LocalTrackQuest { Id = rule.Id } : PickQuest(next, track, pool, rule.Id);
            }
        }
        track.DailySwapped = track.WeeklySwapped = false;
    }

    private static void SettleLadderQuests(LocalProfileData next, LocalMatchRecord match)
    {
        foreach (var tier in match.TierRewards ?? new List<LocalTierReward>())
        {
            var rule = TrackQuestRules.Current.ForMilestone(tier.MilestoneId);
            if (rule == null) continue;
            AddPacks(next, FairPackRules.Standard, rule.StandardPacks);
            tier.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Pack, Ref = FairPackRules.Standard, Count = rule.StandardPacks });
            RecordQuest(match.Track, rule.Id, 0);
        }
    }

    private static void RecordQuest(LocalTrackReceipt receipt, string id, int xp)
    {
        receipt.Quests.Add(id);
        receipt.QuestXpAmounts.Add(xp);
        receipt.QuestXp = checked(receipt.QuestXp + xp);
        receipt.XpGained = checked(receipt.XpGained + xp);
    }

    private const int ChainLength = 4;

    internal IReadOnlyList<QuestView> LadderQuests()
    {
        string mode = data.Matches.LastOrDefault(match => InEra(data, match) && match.Ladder != null)?.Mode;
        bool wild = mode == CasualRules.WildRanked, classic = mode == CasualRules.ClassicRanked;
        var state = wild ? data.WildLadderState : classic ? data.ClassicLadderState : data.LadderState;
        string Floor(MilestoneDefinition row) => !wild && !classic ? row.Id
            : (wild ? "wild-" : "classic-") + (row.Id == "legend" ? row.Id : row.Threshold.ToString(CultureInfo.InvariantCulture));
        var quests = MilestoneCatalog.Track.Milestones.Where(row => (row.Kind == "StarIndex" || !wild && !classic)
                && state?.FloorsRewarded.Contains(Floor(row)) != true)
            .Select(row => (Milestone: row, Rule: TrackQuestRules.Current.ForMilestone(row.Id))).Where(row => row.Rule != null).Take(ChainLength).ToList();
        return quests.Select((row, index) => {
            bool cardBack = !wild && (row.Milestone.Id == "legend" ? !OwnsCardBack(LegendCardBack)
                : !classic && row.Milestone.Grants.Any(grant => grant.Kind == "CardBack"));
            return new QuestView { Id = row.Rule.Number, Pool = QuestPoolKind.Ladder, Quota = row.Rule.Quota, StandardPacks = row.Rule.StandardPacks, Name = row.Rule.Name,
                Icons = new[] { row.Rule.Icon }, Waiting = index > 0, Next = index + 1 < quests.Count ? quests[index + 1].Rule.Number : 0,
                Progress = row.Milestone.Kind == "StarIndex" ? Math.Min(row.Rule.Quota, state?.BestStarIndex ?? 0) : 0,
                Text = row.Rule.LadderText(wild ? "Wild" : classic ? "Classic" : QuestName, cardBack) };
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

    internal PendingProfileWrite BeginSwapQuest(QuestPoolKind pool, int slot)
    {
        if (!CanSwap(DealtTrack(data), pool, slot)) return null;
        var next = Snapshot();
        var track = GetOrCreateTrack(next);
        DealQuests(next, track);
        var quests = QuestsOf(track, pool);
        quests[slot] = PickQuest(next, track, pool, quests[slot].Id);
        if (pool == QuestPoolKind.Daily) track.DailySwapped = true;
        else track.WeeklySwapped = true;
        return BeginProfileWrite(next);
    }

    private static bool CanSwap(LocalRewardTrack track, QuestPoolKind pool, int slot)
    {
        if (pool != QuestPoolKind.Daily && pool != QuestPoolKind.Weekly) return false;
        var quests = QuestsOf(track, pool);
        return !(pool == QuestPoolKind.Daily ? track.DailySwapped : track.WeeklySwapped) && slot >= 0 && slot < quests.Count
            && !TrackQuestRules.Current.Find(quests[slot].Id).Always;
    }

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

    internal QuestView FinishedQuest(int number)
    {
        var rule = TrackQuestRules.Current.Quests.FirstOrDefault(quest => quest.Number == number);
        return rule == null ? null : FinishedQuest(rule, RewardTrackRules.Current.AtPace(rule.Xp, data.GrindTier));
    }

    internal static QuestView FinishedQuest(QuestRule rule, int xp) => new QuestView {
        Id = rule.Number, Pool = rule.Pool, Progress = rule.Quota, Quota = rule.Quota, Xp = xp, StandardPacks = rule.StandardPacks, Name = rule.Name,
        Text = rule.Pool == QuestPoolKind.Ladder ? rule.LadderText(QuestName) : rule.TextFor(QuestName), Icons = new[] { rule.Icon }
    };

    private static string[] ClassIcons(IEnumerable<string> classes) => new[] { "Default" }.Concat(classes.Select(name => "Class_" + name.Replace(" ", ""))).ToArray();

    internal static bool ValidQuestAmounts(int total, IReadOnlyList<string> ids, IReadOnlyList<int> amounts, bool requireNames)
    {
        if (amounts == null || amounts.Count != ids.Count) return false;
        long sum = 0;
        for (int i = 0; i < ids.Count; i++)
        {
            int xp = amounts[i];
            if (xp < 0) return false;
            if (xp == 0) continue;
            var rule = TrackQuestRules.Current.Find(ids[i]);
            if (rule?.Pool == QuestPoolKind.Ladder || requireNames && rule == null) return false;
            sum += xp;
        }
        return sum == total;
    }

    internal static string QuestText(LocalTrackReceipt receipt)
    {
        string text = "";
        if (ValidQuestAmounts(receipt.QuestXp, receipt.Quests, receipt.QuestXpAmounts, requireNames: true))
        {
            for (int i = 0; i < receipt.Quests.Count; i++)
            {
                int xp = receipt.QuestXpAmounts[i];
                var rule = TrackQuestRules.Current.Find(receipt.Quests[i]);
                if (xp > 0) text += "\nQuest complete: " + rule.Name + ", " + xp + " XP";
                else if (rule?.Pool == QuestPoolKind.Ladder) text += "\nQuest complete: " + rule.Name;
            }
        }
        else if (receipt.QuestXp > 0) text += "\nQuests complete: " + receipt.QuestXp + " XP";
        return text;
    }
}
