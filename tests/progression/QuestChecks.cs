using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class QuestChecks
{
    private static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException("ASSERT FAILED: " + message); }

    private static void Rules()
    {
        var rules = TrackQuestRules.Current;
        Check(rules.Find("deathrattles-10").Text == "Trigger {0} Deathrattles of minions.", "Last Words specifies minion Deathrattles");
        Check(rules.Quests.All(quest => quest.Pool == QuestPoolKind.Ladder ? quest.Xp == 0 && quest.StandardPacks > 0 : quest.Pool == QuestPoolKind.Daily ? quest.Xp >= 900 && quest.Xp <= 1500 : quest.Xp >= 1750 && quest.Xp <= 2500), "only daily and weekly quests award XP");
        Check(MilestoneCatalog.Track.Milestones.Select(row => rules.ForMilestone(row.Id).StandardPacks)
            .SequenceEqual(new[] { 10, 20, 20, 30, 30, 40, 40, 50, 50, 100, 100, 100 }),
            "each rank pays its pack count, including Legend, top 100 and rank 1");
        Check(rules.Quests.Where(quest => quest.Classes != null).SelectMany(quest => quest.Classes)
            .All(name => Enumerable.Range(1, 14).Select(hero => LocalCoreProgression.ClassName("HERO_" + hero.ToString("00"))).Contains(name)), "every class named by a quest can be played");
        var set = FairPackRules.NewestCardSet;
        var cards = LocalShop.StandardCollectionCards.ToList();
        foreach (var pool in new[] { QuestPoolKind.Daily, QuestPoolKind.Weekly })
        {
            var offered = rules.Offered(pool, cards, set);
            Check(offered.Count > rules.Slots(pool) + 1, "enough quests: " + pool);
            Check(offered.All(quest => quest.Card == null || cards.Count(card => quest.Card.Matches(card, set)) >= rules.CardsNeeded), "a quest needs enough cards");
            Check(offered.All(quest => !quest.TextFor("Ranked").Contains("{") && quest.TextFor("Ranked").EndsWith(".")), "quest texts");
        }
        Check(rules.Offered(QuestPoolKind.Daily, cards, set).Any(quest => quest.Id == "newest-minions-10")
            && rules.Offered(QuestPoolKind.Weekly, cards, set).Any(quest => quest.Id == "weekly-newest-75"), "the quests about the newest expansion are offered");
        bool elementals = cards.Count(card => card.IsRace(Race.ELEMENTAL)) >= rules.CardsNeeded;
        Check(rules.Offered(QuestPoolKind.Daily, cards, set).Any(quest => quest.Id == "elementals-12") == elementals, "no Elemental quest before there are Elementals");
    }

    internal static List<QuestView> Six(LocalProfile profile) => profile.Quests().Where(quest => quest.Pool != QuestPoolKind.Ladder).ToList();

    private static void Ladder(string root)
    {
        foreach (var milestone in MilestoneCatalog.Track.Milestones)
        {
            var rule = TrackQuestRules.Current.ForMilestone(milestone.Id);
            Check(rule?.Pool == QuestPoolKind.Ladder && (milestone.Kind != "StarIndex" || rule.Quota == milestone.Threshold), "every ladder reward has its quest: " + milestone.Id);
        }
        Check(TrackQuestRules.Current.ForMilestone("wild-75") == TrackQuestRules.Current.ForMilestone("floor:gold-5") && TrackQuestRules.Current.ForMilestone("classic-75").Id == "ladder-gold-5" && TrackQuestRules.Current.ForMilestone("classic-legend").Id == "ladder-legend", "the same quests on every ladder");

        using var profile = RewardTrackChecks.Open(Path.Combine(root, "ladder-quests-" + Guid.NewGuid().ToString("N")), out string path);
        QuestView Slot() => profile.Quests().Single(quest => quest.Pool == QuestPoolKind.Ladder);
        Check(Slot().Text == "Reach Bronze 5 in Ranked for 10 Standard packs." && Slot().Progress == 0 && Slot().Quota == 15 && Slot().Xp == 0 && Slot().StandardPacks == 10 && !Slot().CanSwap, "the first step");
        void Chain(string first, string when)
        {
            var chain = profile.LadderQuests();
            Check(chain[0].Id == Slot().Id && chain[0].Next == Slot().Next && chain[0].Text.StartsWith(first) && !chain[0].Waiting && chain.Skip(1).All(quest => quest.Waiting), "the chain starts with the quest that runs, " + when);
            Check(chain.Count == 4 && chain.Zip(chain.Skip(1), (quest, next) => quest.Next == next.Id).All(linked => linked) && chain.Last().Next == 0, "and names the three after it, " + when);
        }
        Chain("Reach Bronze 5", "at the start");
        int gold = profile.Gold, packs = profile.UnopenedPacks, kits = profile.DeckKits.Count, tokens = profile.CardTokens.Epic + profile.CardTokens.Legendary;
        long dust = profile.DustBalance;
        var steps = new List<LocalMatchRecord>();
        for (int i = 0; i < 80 && steps.Count < 3; i++)
        {
            var match = RewardTrackChecks.Play(profile, "mage", "Won");
            Check(match.Track.QuestXpAmounts.SequenceEqual(match.Track.Quests.Select(id => TrackQuestRules.Current.Find(id).Xp))
                && match.Track.QuestXp == match.Track.Quests.Sum(id => TrackQuestRules.Current.Find(id).Xp)
                && match.Track.XpGained == 75 + match.Track.QuestXp, "only daily and weekly quests contribute to XP");
            if (match.Track.Quests.Any(id => id.StartsWith("ladder-"))) steps.Add(match);
        }
        Check(steps.Count == 3 && steps.SelectMany(match => match.Track.Quests).Where(id => id.StartsWith("ladder-")).SequenceEqual(new[] { "ladder-bronze-5", "ladder-silver-10", "ladder-silver-5", "ladder-gold-10" }), "each floor finishes one quest, also two in one match: " + string.Join(";", steps.Select(match => string.Join(",", match.Track.Quests) + "@" + match.Ladder?.StarsAfter)));
        Check(Slot().Text == "Reach Gold 5 in Ranked for 30 Standard packs." && Slot().Progress >= 60, "then comes the next floor");
        Chain("Reach Gold 5", "after three steps");
        Check(profile.Gold == gold && profile.UnopenedPacks == packs + 80 && profile.DustBalance == dust && profile.DeckKits.Count == kits && profile.CardTokens.Epic + profile.CardTokens.Legendary == tokens, "four milestones pay exactly 80 packs without changing other balances");
        var floors = steps.SelectMany(match => match.TierRewards).ToList();
        Check(floors.Select(tier => tier.Grants.Single(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == FairPackRules.Standard).Count)
            .SequenceEqual(new[] { 10, 20, 20, 30 }), "multiple floors on a single win keep separate receipts");
        Check(floors.Where(tier => tier.Grants.Any(grant => grant.Kind == LocalTierGrantKind.CardBack)).Select(tier => tier.MilestoneId).SequenceEqual(new[] { "floor:silver-10", "floor:gold-10" })
            && floors.All(tier => tier.Grants.All(grant => grant.Kind != LocalTierGrantKind.Token)), "card backs stay on their floors");
        profile.CommitChange(data => {
            foreach (var card in LocalDecks.Get("mage").CardIds.Where(id => !LocalCardCatalog.IsCore(id)).GroupBy(id => id))
            {
                data.Collection.RemoveAll(row => row.Id == card.Key);
                data.Collection.Add(new LocalCardCount { Id = card.Key, Count = card.Count(), Acquired = card.Count() });
            }
            return true;
        });
        string deck = "custom:" + profile.CreateDraftFromCode("Wild", "HERO_08", LocalDecks.Get("mage").CardIds, null, LocalProfile.WildFormat).Id;
        LocalMatchRecord wild = null;
        for (int i = 0; i < 40 && wild?.Track.Quests.Contains("ladder-bronze-5") != true; i++) wild = RewardTrackChecks.Play(profile, deck, "Won", CasualRules.WildRanked);
        Check(wild.Track.Quests.Where(id => id.StartsWith("ladder-")).SequenceEqual(new[] { "ladder-bronze-5", "ladder-silver-10" })
            && profile.UnopenedPacks == packs + 110
            && wild.TierRewards.Select(t => t.Grants.Single(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == FairPackRules.Standard).Count)
                .SequenceEqual(new[] { 10, 20 }), "Wild pays its own Bronze and Silver milestones on one win");
        Check(Slot().Text.StartsWith("Reach Silver") && Slot().Text.Contains(" in Wild for "), "the slot follows the ladder played last: " + Slot().Text);
        Check(LocalRewardPresentation.Summary(steps[0], profile).Body.Contains("Quest complete: The Climb, Part 1")
            && LocalRewardPresentation.TierRewardText(steps[0].TierRewards).Contains("10 Standard packs"), "the results name the quest and its reward");
        profile.Dispose();
        using var reopened = new LocalProfile(path);
        Check(reopened.UnopenedPacks == packs + 110 && reopened.LadderQuests().First().StandardPacks == 20,
            "reloading preserves both ladders without paying again");
    }

    private static void Progress(string root)
    {
        var profile = RewardTrackChecks.Open(Path.Combine(root, "quests-" + Guid.NewGuid().ToString("N")), out string path);
        string Shown() => string.Join(",", profile.Quests().Select(quest => quest.Id + ":" + quest.Progress));
        Check(Six(profile).Count == 6 && Six(profile).Select(quest => quest.Id).Distinct().Count() == 6 && Shown() == Shown(), "three short and three long quests");
        string before = Shown();
        profile.Dispose();
        profile = new LocalProfile(path);
        Check(Shown() == before, "the first quests stay the same");

        var first = profile.Quests();
        Check(first.Where(quest => quest.Pool == QuestPoolKind.Weekly).First().Xp == 2500 && !first.First(quest => quest.Pool == QuestPoolKind.Weekly).CanSwap, "the Ranked quest stays");
        Check(profile.SwapQuest(QuestPoolKind.Daily, 1) && !profile.SwapQuest(QuestPoolKind.Daily, 2) && profile.SwapQuest(QuestPoolKind.Weekly, 2) && !profile.SwapQuest(QuestPoolKind.Weekly, 0), "one swap of each kind");
        var swapped = profile.Quests();
        Check(Enumerable.Range(0, 6).Where(i => swapped[i].Id != first[i].Id).SequenceEqual(new[] { 1, 5 }), "a swap changes one quest");

        RewardTrackChecks.Play(profile, "mage", "Lost");
        Check(profile.Quests().Any(quest => quest.Pool == QuestPoolKind.Daily && quest.CanSwap), "the swaps come back after a match");

        var finished = new List<LocalMatchRecord>();
        for (int i = 0; i < 30; i++)
        {
            var won = RewardTrackChecks.Play(profile, "mage", "Won");
            Check(Six(profile).Count == 6 && Six(profile).Select(quest => quest.Id).Distinct().Count() == 6 && profile.Quests().All(quest => quest.Progress < quest.Quota), "a finished quest is replaced");
            Check(won.Track.XpGained == 75 + won.Track.QuestXp && won.Track.QuestXp == won.Track.Quests.Sum(id => TrackQuestRules.Current.Find(id).Xp), "quests pay their XP");
            if (won.Track.Quests.Count > 0) finished.Add(won);
        }
        Check(finished.Count(done => done.Track.Quests.Contains("ranked-wins-5")) == 6, "five Ranked wins finish the Ranked quest every time");
        Check(LocalRewardPresentation.Summary(finished.First(done => done.Track.Quests.Contains("ranked-wins-5")), profile).Body.Contains("Quest complete: Climb the Ladder, 2500 XP"), "the results name a quest");
        string after = Shown();
        profile.Dispose();
        profile = new LocalProfile(path);
        Check(Shown() == after, "quests survive a restart");
        profile.Dispose();
    }

    private static void RetiredSlots(string root)
    {
        using var resource = typeof(TrackQuestRules).Assembly.GetManifestResourceStream(TrackQuestRules.ResourceName);
        using var reader = new StreamReader(resource);
        string catalog = reader.ReadToEnd();
        var previous = TrackQuestRules.Parse(catalog);
        var current = TrackQuestRules.Parse(catalog.Replace("\"dailySlots\": 3", "\"dailySlots\": 2").Replace("\"hero-power-5\"", "\"replacement-power-5\""));
        var saved = new List<LocalTrackQuest> {
            new LocalTrackQuest { Id = "hero-power-5", Progress = 3 },
            new LocalTrackQuest { Id = "games-3", Progress = 2 },
            new LocalTrackQuest { Id = "turns-20", Progress = 13, Classes = new List<string> { "Mage" } }
        };
        Check(previous.DailySlots == 3 && current.DailySlots == 2 && previous.Find(saved[0].Id) != null && current.Find(saved[0].Id) == null,
            "the updated catalog removes one slot and retires one held daily");
        LocalProfile.ReconcileQuestSlots(saved, current.Quests.Where(rule => rule.Pool == QuestPoolKind.Daily).ToList(), current.DailySlots);
        Check(saved.Select(quest => quest.Id).SequenceEqual(new[] { "games-3", "turns-20" }) && saved[0].Progress == 2 && saved[1].Progress == 13
            && saved[1].Classes.SequenceEqual(new[] { "Mage" }), "shrinking the pool keeps valid later slots and their full progress");

        using var profile = RewardTrackChecks.Open(Path.Combine(root, "retired-slots"), out _);
        profile.CommitChange(data => {
            data.RewardTrack = new LocalRewardTrack { Daily = new List<LocalTrackQuest> {
                new LocalTrackQuest { Id = "retired-first" },
                new LocalTrackQuest { Id = "games-3", Progress = 1 },
                new LocalTrackQuest { Id = "turns-20", Progress = 3 },
                new LocalTrackQuest { Id = "retired-overflow" }
            } };
            return true;
        });
        var offered = profile.Quests().Where(quest => quest.Pool == QuestPoolKind.Daily).ToList();
        Check(offered.Count == 3 && offered.Single(quest => quest.Name == "Regular").Progress == 1
            && offered.Single(quest => quest.Name == "Take Your Time").Progress == 3, "the Journal drops retired slots and keeps valid progress");
        RewardTrackChecks.Play(profile, "mage", "Won");
        var settled = profile.Quests().Where(quest => quest.Pool == QuestPoolKind.Daily).ToList();
        Check(settled.Count == 3 && settled.Single(quest => quest.Name == "Regular").Progress == 2, "settlement advances only reconciled slots");
    }

    internal static void Run(string root)
    {
        RetiredSlots(root);
        Rules();
        Ladder(root);
        Progress(root);
    }
}
