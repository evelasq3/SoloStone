using System.Xml.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static class RewardTrackChecks
{
    private static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException("ASSERT FAILED: " + message); }

    private static bool Throws(Action body) { try { body(); return false; } catch (Exception) { return true; } }

    internal static readonly LocalRewardFacts FullGame = new LocalRewardFacts { ActiveTurns = 5, PlayMilliseconds = 9 * 60 * 1000 };

    internal static void Numbers()
    {
        var rules = RewardTrackRules.Current;
        Check(rules.ListedLevels == 100 && rules.LastLevel == 5000, "level count");
        Check(rules.TotalXpAt(1) == 0 && rules.TotalXpAt(2) == 100 && rules.TotalXpAt(4) == 350 && rules.TotalXpAt(100) == 155200 && rules.TotalXpAt(101) == 156700, "XP totals");
        Check(rules.LevelAt(0) == 1 && rules.LevelAt(99) == 1 && rules.LevelAt(100) == 2 && rules.LevelAt(155199) == 99 && rules.LevelAt(155200) == 100
            && rules.XpInLevel(250) == 50 && rules.XpToNext(1) == 100 && rules.XpToNext(99) == 2500 && rules.XpToNext(100) == 1500, "level from XP");
        int end = rules.TotalXpAt(rules.LastLevel);
        Check(rules.LevelAt(end + 100000) == rules.LastLevel && rules.XpInLevel(end + 500) == 0 && rules.XpToNext(rules.LastLevel) == 0, "the track ends");
        var listed = Enumerable.Range(1, 100).Select(rules.RewardAt).ToList();
        Check(listed.Sum(r => r.Packs) == 150 && listed.All(r => r.Packs == 0 || r.Packs == 5) && listed.Sum(r => r.Gold) == 18400 && listed.Sum(r => r.Dust) == 11500, "rewards up to level 100");
        Check(rules.PaceScale(GrindTiers.Relaxed6xId) == 3 && rules.PaceScale(GrindTiers.Standard2xId) == 1 && rules.PaceScale(GrindTiers.GrinderId) == 0.5
            && rules.PaceScale(GrindTiers.RetailId) == 0.25 && rules.PaceScale(null) == 1 && rules.PaceScale(GrindTiers.RelaxedId) == 3, "each pace scales the track");
        Check(rules.AtPace(75, GrindTiers.Relaxed6xId) == 225 && rules.AtPace(75, GrindTiers.GrinderId) == 38 && rules.AtPace(55, GrindTiers.RetailId) == 14 && rules.AtPace(0, GrindTiers.RetailId) == 0
            && rules.MatchXp("Won", 4, false, FullGame, GrindTiers.Relaxed6xId) == 225, "XP at each pace");
        Check(rules.RewardAt(101).Gold == 200 && rules.RewardAt(0) == null && rules.RewardAt(5000).Gold == 200 && rules.RewardAt(5001) == null, "rewards past the list");

        Check(rules.MatchXp("Won", 4, false, FullGame) == 75 && rules.MatchXp("Tied", 4, false, FullGame) == 55
            && rules.MatchXp("Lost", 9, false, FullGame) == 55, "full match XP");
        foreach (var tier in GrindTiers.Selectable)
        {
            var shortLoss = new LocalRewardFacts { ActiveTurns = 2, PlayMilliseconds = 10000 };
            Check(rules.MatchXp("Lost", 4, false, shortLoss, tier.Id) >= 1
                && rules.MatchXp("Lost", 4, false, new LocalRewardFacts(), tier.Id) == 0,
                "pace cannot round an earned point away or pay an ineligible loss: " + tier.Id);
        }
        foreach (string result in new[] { "Won", "Lost", "Tied", "Abandoned" })
            foreach (int turns in new[] { 0, 3, 4, 12 })
                foreach (int active in new[] { 0, 1, 2, 3, 5 })
                    foreach (int minutes in new[] { 0, 1, 5, 9 })
                    {
                        var facts = new LocalRewardFacts { ActiveTurns = active, PlayMilliseconds = minutes * 60000 };
                        var gold = LocalEconomy.RewardV7(result, turns, false, facts, 12345, GrindTiers.Standard);
                        Check((rules.MatchXp(result, turns, false, facts) > 0) == (gold.Gold + gold.Dust > 0),
                            "XP and gold agree: " + result + " " + turns + "/" + active + "/" + minutes);
                    }
        Check(Throws(() => RewardTrackRules.Parse("{\"schema\":1}")) && Throws(() => RewardTrackRules.Parse("[]")), "bad data is refused");
        string shipped;
        using (var reader = new StreamReader(typeof(RewardTrackRules).Assembly.GetManifestResourceStream(RewardTrackRules.ResourceName)!)) shipped = reader.ReadToEnd();
        var plain = RewardTrackRules.Parse(shipped.Replace("\"cosmetics\"", "\"unused\""));
        Check(RewardTrackRules.Parse(shipped.Replace("\"set\": 5", "\"set\": 9")).RewardAt(33).PackSet == 9, "a set by number");
        Check(Throws(() => RewardTrackRules.Parse(shipped.Replace("\"set\": 5", "\"set\": 0"))) && Throws(() => RewardTrackRules.Parse(shipped.Replace("\"set\": 5", "\"set\": \"other\"")))
            && Throws(() => RewardTrackRules.Parse(shipped.Replace("{ \"gold\": 200 }", "{ \"gold\": 200, \"set\": 2 }"))), "a set that means nothing is refused");
        Check(plain.Cosmetics.Count == 0 && !plain.CardLevels(new[] { "a" }, true).Any() && !plain.CardLevels(new[] { "a" }, false).Any(), "without cosmetics there is no second row");
    }

    internal static LocalProfile Open(string folder, out string path)
    {
        Directory.CreateDirectory(folder);
        string legacy = Path.Combine(folder, "profile.xml");
        var slot = ProfileCatalog.Create(legacy, "Track", new ProfileOptions { GrindTier = GrindTiers.Default.Id,
            NpcDifficulty = NpcDifficultyIds.NewSaveDefault }, false);
        path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        return new LocalProfile(path);
    }

    internal static LocalMatchRecord Play(LocalProfile profile, string deck, string result, string mode = null, LocalRewardFacts facts = null)
    {
        var pending = profile.BeginLaunch(deck, "priest", 7, null, null, null, null, mode, _ => { });
        var match = profile.Settle(pending.Id, result, 12, false, facts ?? FullGame);
        profile.AcknowledgeRewardPresentation(match.Id);
        return match;
    }

    internal static void Save(string root)
    {
        string folder = Path.Combine(root, "track-" + Guid.NewGuid().ToString("N")), path;
        using (var profile = Open(folder, out path))
        {
            var view = profile.RewardTrackView();
            Check(view.Level == 1 && view.Xp == 0 && view.Levels.Count == 600 && view.Levels.All(l => !l.Claimed), "a new save starts at level 1");
            Check(view.Levels[0].Reward.PackType == FairPackRules.NewestSet && view.Levels[1].Reward.PackType == null, "packs of the newest set");
            var sets = FairPackRules.PackTypes.Where(type => type != FairPackRules.Standard && type != FairPackRules.Classic
                && !FairPackRules.IsWildPackType(type)).OrderByDescending(type => type == FairPackRules.NewestSet)
                .ThenByDescending(FairPackRules.NativeBoosterId).ToList();
            Check(view.Levels[2].Reward.PackType == sets[1] && view.Levels[5].Reward.PackType == FairPackRules.Standard && view.Levels.Take(100).Where(l => l.Reward.Packs > 0).Select(l => l.Reward.PackType).Distinct().Count() == sets.Count + 1, "packs of every expansion in Standard, and Standard packs");
            Check(view.Levels.Where(l => l.Reward.Packs > 0).All(l => FairPackRules.NativeBoosterId(l.Reward.PackType) > 0), "the client knows every pack");
            Check(!File.ReadAllText(path).Contains("RewardTrack"), "nothing is stored before the track moves");

            int gold = profile.Gold, unopened = profile.UnopenedPacks;
            long dust = profile.DustBalance;
            var pending = profile.BeginLaunch("mage", "priest", 7, null, null, null, null, CasualRules.Mode, _ => { });
            byte[] beforeSettlement = File.ReadAllBytes(path);
            LocalProfile.CommitFaultHook = phase => { if (phase == "replace") throw new IOException("track settlement fault"); };
            try
            {
                Check(Throws(() => profile.Settle(pending.Id, "Won", 12, false, FullGame)), "a failed settlement propagates");
                Check(beforeSettlement.SequenceEqual(File.ReadAllBytes(path)) && profile.Pending?.Id == pending.Id
                    && profile.RewardTrackView().Xp == 0 && profile.History.Count == 0, "a failed settlement leaves XP and its receipt unchanged");
            }
            finally { LocalProfile.CommitFaultHook = null; }
            var win = profile.Settle(pending.Id, "Won", 12, false, FullGame);
            profile.AcknowledgeRewardPresentation(win.Id);
            Check(win.RewardVersion == LocalEconomy.TrackRewardVersion && win.Track.XpBefore == 0 && win.Track.XpGained == 75
                && win.Track.Quests.Count == 0, "a win pays XP");
            Check(win.Gold == 0 && win.DustReward == 0 && !win.PackReward && win.RivalGold == 0 && profile.Gold == gold && profile.DustBalance == dust
                && profile.UnopenedPacks == unopened, "a match pays no gold, dust or packs");
            Check(LocalRewardPresentation.Summary(win, profile).Body.StartsWith("Match reward: 75 XP"), "the results name the XP");
            Check(profile.RewardTrackView().Level == 1 && profile.RewardTrackView().Xp == 75, "level 1");

            var replay = profile.Settle(win.Id, "Won", 12, false, FullGame);
            Check(replay.Track.XpGained == 75 && profile.RewardTrackView().Xp == 75, "a settled match pays its XP once");

            Check(profile.ClaimTrackLevel(1) && profile.UnopenedPacks == unopened + 5, "level 1 pays packs");
            Check(!profile.ClaimTrackLevel(1) && profile.UnopenedPacks == unopened + 5, "a level pays once");
            Check(!profile.ClaimTrackLevel(2) && !profile.ClaimTrackLevel(0) && !profile.ClaimTrackLevel(500), "a level not reached pays nothing");
        }
        using (var profile = new LocalProfile(path))
        {
            Check(profile.RewardTrackView().Level == 1 && profile.RewardTrackView().Levels[0].Claimed && !profile.RewardTrackView().Levels[1].Claimed,
                "progress survives a restart");
            var empty = Play(profile, "rogue", "Lost", null, new LocalRewardFacts());
            Check(empty.Track.XpGained == 0 && QuestChecks.Six(profile).All(quest => quest.Progress <= 1), "a game without a move pays nothing and counts for no quest");

            Play(profile, "mage", "Lost");
            int gold = profile.Gold, unopened = profile.UnopenedPacks;
            Check(!profile.ClaimTrackLevel(1) && profile.ClaimTrackLevel(2) && profile.Gold == gold + 200 && profile.UnopenedPacks == unopened, "level 2 pays gold");
            var rules = RewardTrackRules.Current;
            profile.CommitChange(data => data.RewardTrack.Xp = rules.TotalXpAt(101) - 1);
            int before = profile.Gold;
            var last = Play(profile, "mage", "Won");
            int bonus = profile.RewardTrackView().Level - rules.ListedLevels;
            var paid = last.Track.LevelCards;
            Check(bonus > 0 && paid.Count == bonus && paid.All(card => card.Premium == 0 && card.Count > 0 && profile.OwnedCount(card.Id, 0) >= card.Count)
                && profile.Gold == before + 200 * bonus, "levels past the list pay a card and gold when reached");
            Check(LocalRewardPresentation.Summary(last, profile).Body.Contains("Rewards track level " + (rules.ListedLevels + bonus) + ": "), "the results show them");
            Check(profile.RewardTrackView().Levels.Skip(rules.ListedLevels).Take(bonus).All(level => level.Claimed) && !profile.ClaimTrackLevel(101), "a level past the list pays once");
            long dust = profile.DustBalance;
            int tokens = profile.CardTokens.Epic + profile.CardTokens.Legendary;
            gold = profile.Gold;
            unopened = profile.UnopenedPacks;
            var levels = new[] { 3, 4, 30, 100 };
            foreach (int level in levels) Check(profile.ClaimTrackLevel(level), "claim level " + level);
            Check(profile.Gold == gold + levels.Sum(level => rules.RewardAt(level).Gold)
                && profile.DustBalance == dust + levels.Sum(level => rules.RewardAt(level).Dust)
                && profile.UnopenedPacks == unopened + levels.Sum(level => rules.RewardAt(level).Packs)
                && profile.CardTokens.Epic + profile.CardTokens.Legendary == tokens, "listed claims pay the configured awards");
        }
        using (var profile = new LocalProfile(path))
        {
            int gold = profile.Gold;
            string pending = profile.BeginLaunch("mage", "priest", 9, _ => { }).Id;
            profile.MarkStarted(pending);
            Check(profile.Gold == gold, "no pay before the end");
        }
        using (var profile = new LocalProfile(path))
        {
            int level = profile.RewardTrackView().Level, xp = profile.RewardTrackView().Xp;
            profile.RecoverInterrupted();
            Check(profile.RewardTrackView().Level == level && profile.RewardTrackView().Xp == xp && profile.Pending == null, "an interrupted match pays no XP");
        }
    }

    private static void ParticipationAndRivalry(string root)
    {
        using var profile = Open(Path.Combine(root, "track-participation"), out string path);
        int gold = profile.Gold;
        long dust = profile.DustBalance;
        foreach (var (result, turns, conceded, facts, expected) in new[] {
            ("Won", 3, false, new LocalRewardFacts { ActiveTurns = 1 }, 0), ("Lost", 12, false, FullGame, 55),
            ("Lost", 6, true, new LocalRewardFacts { ActiveTurns = 3, PlayMilliseconds = 270000 }, 27),
            ("Lost", 1, true, new LocalRewardFacts(), 0)
        })
        {
            var pending = profile.Begin("mage", "priest", 73, null, null, null, CasualRules.Mode);
            var settled = profile.Settle(pending.Id, result, turns, conceded, facts);
            Check(settled.RewardVersion == 8 && settled.Track.XpGained - settled.Track.QuestXp == expected
                && settled.Gold == 0 && settled.DustReward == 0 && profile.Gold == gold && profile.DustBalance == dust,
                "the V8 receipt pays only eligible participation XP, including a partial loss or concede");
            profile.AcknowledgeRewardPresentation(pending.Id);
        }

        const string npc = "npc.n.track-rival";
        string matchId = null;
        int total = 0;
        foreach (string result in new[] { "Lost", "Lost", "Won", "Won" })
        {
            var pending = profile.Begin("mage", "npc-dragon-warrior", 79, npc, "npc-dragon-warrior", 1500);
            var settled = profile.Settle(pending.Id, result, 12, false, FullGame);
            Check(settled.Track.XpGained - settled.Track.QuestXp == (result == "Won" ? 75 : 55)
                && settled.RivalGold == 0 && profile.Gold == gold && profile.DustBalance == dust,
                "a V8 rivalry match earns XP without the legacy 50-gold grant");
            profile.AcknowledgeRewardPresentation(pending.Id);
            matchId = pending.Id;
            total = settled.Track.XpBefore + settled.Track.XpGained;
        }
        var ledger = profile.NpcRecord(npc);
        Check(ledger.Wins == 2 && ledger.Losses == 2 && !ledger.IsRival, "paying XP preserves the resolved rivalry");
        profile.Dispose();
        using var reopened = new LocalProfile(path);
        byte[] before = File.ReadAllBytes(path);
        var replay = reopened.Settle(matchId, "Won", 12, false, FullGame);
        Check(replay.RivalGold == 0 && replay.Track.XpBefore + replay.Track.XpGained == total
            && reopened.NpcRecord(npc).Wins == 2 && reopened.Gold == gold && before.SequenceEqual(File.ReadAllBytes(path)),
            "reopening and retrying the V8 rivalry cannot replay XP, currencies, or the record");
    }

    internal static void BonusCards(string root)
    {
        var rules = RewardTrackRules.Current;
        using var profile = Open(Path.Combine(root, "bonus-" + Guid.NewGuid().ToString("N")), out string path);
        var cards = FairPackRules.Eligible(FairPackRules.NewestSet, FairPackRules.RuleVersion).ToList();
        int end = 100 + 2 * cards.Count;
        Check(end < rules.LastLevel, "the track is long enough for the newest set");
        var gone = cards.First(card => card.Rarity == SabberStoneCore.Enums.Rarity.COMMON);
        profile.CommitChange(data => {
            data.Collection.RemoveAll(row => row.Id == gone.Id);
            data.Collection.Add(new LocalCardCount { Id = gone.Id, Acquired = 2 });
            data.RewardTrack = new LocalRewardTrack { Xp = rules.TotalXpAt(100) };
            return true;
        });
        Check(profile.RewardTrackView().Levels[100].Cosmetic.Text.StartsWith("A random card you are missing from ") && profile.RewardTrackView().Levels[100].Reward.Gold == 200, "the next level names what it pays");
        void Reach(int level) => profile.CommitChange(data => { data.RewardTrack.Xp = rules.TotalXpAt(level) - 1; return true; });
        Reach(end - 2);
        var all = Play(profile, "mage", "Lost");
        var paid = all.Track.LevelCards;
        Check(paid.Count == end - 102 && paid.TakeWhile(card => card.Premium == 0).Count() == cards.Count - 1 && paid.Skip(cards.Count - 1).All(card => card.Premium == 1), "every card, then every Golden card");
        foreach (int premium in new[] { 0, 1 })
        {
            var rarities = paid.Where(card => card.Premium == premium).Select(card => SabberStoneCore.Model.Cards.FromId(card.Id).Rarity).ToList();
            Check(!rarities.SequenceEqual(rarities.OrderBy(rarity => rarity)), "any rarity can come first");
        }
        Check(paid.All(card => card.Id != gone.Id || card.Premium == 1) && profile.OwnedCount(gone.Id, 0) == 0, "a disenchanted card does not come back");
        Check(paid.Where(card => card.Premium == 1).All(card => profile.DisenchantablePremiumCount(card.Id, 1) == card.Count), "the cards can be disenchanted");
        Check(all.Track.LevelGold == 200 * paid.Count && LocalProfile.PaidPages(all.Track).Count(page => page.Title == "Level Up!") == (paid.Count + 3) / 4 + 1, "four cards on a page, then the gold");
        int gold = profile.Gold;
        var left = profile.RewardTrackView().Levels[end - 2].Cosmetic;
        Check(left?.RandomCard != null && left.RandomCardPremium == 1 && RewardTrackText.BonusSummary(left, 100) == "Earn a Golden card for every level after 100", "one Golden card is left");
        Reach(end + 2);
        var rest = Play(profile, "mage", "Lost");
        Check(rest.Track.LevelCards.Count == 1 && rest.Track.LevelGold % 200 == 0 && rest.Track.LevelGold > 200 && profile.Gold == gold + rest.Track.LevelGold, "then only the gold");
        Check(profile.RewardTrackView().Levels[end + 5].Reward.Gold == 200 && profile.RewardTrackView().Levels.Skip(100).All(level => level.Cosmetic == null), "and the track says so");
        profile.Dispose();
        new LocalProfile(path).Dispose();
    }

    private static void ClaimDuringShutdown(string root)
    {
        var profile = Open(Path.Combine(root, "track-shutdown"), out string path);
        int packs = profile.UnopenedPacks;
        using (profile)
        {
            var write = profile.BeginClaimTrackLevel(1, out var reward);
            Check(write != null && reward.Packs == 5 && profile.HasCommitInFlight && profile.UnopenedPacks == packs,
                "a pending Journal claim does not change the visible balance");
            Check(Throws(() => profile.BeginClaimTrackLevel(1, out _)), "another click cannot reserve a second write");
        }
        using var reopened = new LocalProfile(path);
        Check(reopened.UnopenedPacks == packs + 5 && !reopened.ClaimTrackLevel(1),
            "closing the profile drains a pending claim and keeps its receipt");
    }

    private static void DrawerBadge(string folder)
    {
        using var profile = RewardTrackChecks.Open(folder, out _);
        Check(profile.HasUnclaimedTrackRewards, "Journal indicates free first reward before opening the track");
        Check(profile.ClaimTrackLevel(1), "claim level one");
        void Compare()
        {
            var view = profile.RewardTrackView();
            bool due = view.Levels.Any(r => r.Level <= view.Level && ((!r.Claimed && !r.AutomaticPending)
                || (r.Cosmetic != null && !r.CosmeticClaimed)));
            Check(profile.HasUnclaimedTrackRewards == due, "drawer matches both rows");
        }
        Compare();
        profile.CommitChange(p => { p.RewardTrack.Xp = RewardTrackRules.Current.TotalXpAt(5); return true; });
        Check(profile.HasUnclaimedTrackRewards, "drawer reacts to XP without opening");
        for (int n = 2; n <= 5; n++) Check(profile.ClaimTrackLevel(n), "claim free row");
        Compare();
        foreach (var row in profile.RewardTrackView().Levels.Where(r => r.Level <= 5 && r.Cosmetic != null))
        {
            Check(profile.HasUnclaimedTrackRewards, "second row lights the drawer");
            Check(profile.ClaimTrackCosmetic(row.Level, row.Cosmetic.SkinChoices.FirstOrDefault(), row.Cosmetic.Contents(), out _),
                "claim second row");
        }
        Check(!profile.HasUnclaimedTrackRewards, "last claim clears drawer");
    }

    internal static void Cosmetics(string root)
    {
        var rules = RewardTrackRules.Current;
        using var profile = Open(Path.Combine(root, "cosmetics-" + Guid.NewGuid().ToString("N")), out string path);
        List<TrackLevelView> Row() => profile.RewardTrackView().Levels.Take(100).Where(level => level.Cosmetic != null).ToList();
        string Shown() => string.Join(";", Row().Select(level => level.Level + ":" + RewardTrackText.Describe(level.Cosmetic) + level.Cosmetic.HeroSkin + level.Cosmetic.CardBack + "/" + level.Cosmetic.Coin));
        var row = Row();
        var newest = FairPackRules.Eligible(FairPackRules.NewestSet, FairPackRules.RuleVersion)
            .Concat(new[] { SabberStoneCore.Model.Cards.FromId("JAIL_407"), SabberStoneCore.Model.Cards.FromId("JAIL_850") }).ToList();
        foreach (int premium in new[] { 2, 3 })
        {
            var paid = row.SelectMany(level => level.Cosmetic.Cards).Where(card => card.Premium == premium).ToList();
            var all = newest.Where(card => premium == 2 ? LocalCardPremium.HasDiamond(card.Id, LocalClassRewards.ActiveMeta) : LocalCardPremium.HasSignature(card.Id, LocalClassRewards.ActiveMeta)).ToList();
            Check(paid.Count == (premium == 2 ? 6 : 51) && paid.Select(card => card.Id).Distinct().Count() == paid.Count
                && paid.All(card => !LocalCardCatalog.IsCore(card.Id)), "each premium card appears once and none are from Core");
            if (premium == 3) Check(new[] { "JAIL_407", "JAIL_850" }.All(id => paid.Any(card => card.Id == id)),
                "the two non-packable Signature cards appear on the track");
            Check(all.Count > 0 && paid.Select(card => card.Id).OrderBy(id => id).SequenceEqual(all.Select(card => card.Id).OrderBy(id => id)), "every card of quality " + premium + " once");
            Check(paid.All(card => card.Count == (SabberStoneCore.Model.Cards.FromId(card.Id).Rarity == SabberStoneCore.Enums.Rarity.LEGENDARY ? 1 : 2)), "all copies a deck can use");
        }
        Check(row.Last().Level == 100 && row.Last().Cosmetic.Cards.All(card => card.Premium == 2) && row.All(level => level.Level <= 100), "the row ends with a Diamond card");
        Check(row.Where(level => level.Level < 50).All(level => level.Cosmetic.Cards.All(card => card.Premium == 3 && SabberStoneCore.Model.Cards.FromId(card.Id).Rarity != SabberStoneCore.Enums.Rarity.LEGENDARY)), "legendary cards wait for the second half");
        Check(row.Count(level => level.Cosmetic.HeroSkin != null) == 8 && row.Count(level => level.Cosmetic.CardBack > 0) == 1 && row.Count(level => level.Cosmetic.Coin > 0) == 1, "skins, a card back and a coin");
        Check(row.Where(level => level.Cosmetic.HeroSkin != null).Select(level => level.Cosmetic.HeroSkin).Distinct().Count() == 8 && row.Where(level => level.Cosmetic.HeroSkin != null).All(level => !profile.OwnsHeroSkin(level.Cosmetic.HeroSkin)), "eight different skins the save does not own");

        Check(!profile.ClaimTrackCosmetic(5) && !profile.ClaimTrackCosmetic(1000) && !profile.ClaimTrackCosmetic(0), "a level not reached pays nothing");
        profile.CommitChange(data => { data.RewardTrack = new LocalRewardTrack { Xp = rules.TotalXpAt(100) }; return true; });
        string skin = row.Single(level => level.Level == 5).Cosmetic.HeroSkin;
        profile.CommitChange(data => { data.GoldBalance = 100000; return true; });
        string product = LocalShop.Default.Products.Single(item => item.HeroSkin == skin).Id;
        profile.Purchase(product, 1, profile.PurchasePrice(product), "track-skin-bought");
        string other = Row().Single(level => level.Level == 5).Cosmetic.HeroSkin;
        Check(other != skin && !profile.OwnsHeroSkin(other), "an owned skin is replaced");
        var formerOffer = row.Single(level => level.Level == 5).Cosmetic;
        var currentOffer = Row().Single(level => level.Level == 5).Cosmetic;
        Check(!profile.ClaimTrackCosmetic(5, null, formerOffer.Contents(), out var rejected) && rejected == null && !profile.OwnsHeroSkin(other)
            && !Row().Single(level => level.Level == 5).CosmeticClaimed, "a stale open row cannot claim a replacement the player has not seen");
        Check(profile.ClaimTrackCosmetic(5, null, currentOffer.Contents(), out var paidSkin) && paidSkin.HeroSkin == other
            && profile.OwnsHeroSkin(other) && !profile.ClaimTrackCosmetic(5), "a refreshed offer pays exactly the displayed skin once");
        Check(Row().Single(level => level.Level == 5).Cosmetic.HeroSkin == other && Row().Single(level => level.Level == 5).CosmeticClaimed, "a claimed level keeps showing what it gave");

        var choice = Row().Single(level => level.Cosmetic.SkinChoices.Count > 0);
        string pick = choice.Cosmetic.SkinChoices[3];
        Check(choice.Cosmetic.SkinChoices.Count == 11 && choice.Cosmetic.SkinChoices.Select(LocalShop.Default.HeroSkinClass).Distinct().Count() == 11, "a skin of eleven classes to choose from");
        Check(!profile.ClaimTrackCosmetic(choice.Level) && !profile.ClaimTrackCosmetic(choice.Level, skin) && profile.ClaimTrackCosmetic(choice.Level, pick) && profile.OwnsHeroSkin(pick), "one of them is the player's");
        string twin = newest.First(card => card.Rarity != SabberStoneCore.Enums.Rarity.LEGENDARY && LocalCardPremium.HasSignature(card.Id, LocalClassRewards.ActiveMeta)).Id;
        profile.CommitChange(data => { data.PremiumCollection.Add(new LocalCardCount { Id = twin, Premium = 3, Count = 1, Acquired = 1 }); return true; });
        LocalCrafting.TryGetPrice(twin, 3, out _, out int worth);
        var shared = Row().Single(level => level.Cosmetic.Cards.Any(card => card.Id == twin && card.Premium == 3));
        Check(shared.Cosmetic.Cards.Single(card => card.Id == twin).Count == 1 && worth > 0 && shared.Cosmetic.Dust == worth && RewardTrackText.Describe(shared.Cosmetic).Contains("Arcane Dust"), "a copy the save has is paid as dust");
        long dust = profile.DustBalance + worth; int gold = profile.Gold;
        foreach (var level in Row().Where(level => !level.CosmeticClaimed).ToList())
        {
            var held = level.Cosmetic.Cards.ToDictionary(card => card.Id, card => profile.OwnedCount(card.Id, card.Premium));
            Check(profile.ClaimTrackCosmetic(level.Level), "claim " + level.Level);
            Check(level.Cosmetic.Cards.All(card => profile.OwnedCount(card.Id, card.Premium) == held[card.Id] + card.Count)
                && (level.Cosmetic.HeroSkin == null || profile.OwnsHeroSkin(level.Cosmetic.HeroSkin)) && (level.Cosmetic.CardBack == 0 || profile.OwnsCardBack(level.Cosmetic.CardBack))
                && (level.Cosmetic.Coin == 0 || profile.OwnsCoin(level.Cosmetic.Coin)), "the level pays what it shows: " + level.Level);
        }
        Check(profile.DustBalance == dust && profile.Gold == gold && Row().All(level => level.CosmeticClaimed), "nothing else is paid");
        string after = Shown();
        profile.Dispose();
        using var again = new LocalProfile(path);
        Check(again.RewardTrackView().Levels.Count(level => level.CosmeticClaimed) == row.Count && string.Join(";", again.RewardTrackView().Levels.Take(100).Where(level => level.Cosmetic != null)
            .Select(level => level.Level + ":" + RewardTrackText.Describe(level.Cosmetic) + level.Cosmetic.HeroSkin + level.Cosmetic.CardBack + "/" + level.Cosmetic.Coin)) == after, "claims survive a restart");
    }

    internal static void PendingPack(string root)
    {
        var rules = RewardTrackRules.Current;
        using var profile = Open(Path.Combine(root, "pending-" + Guid.NewGuid().ToString("N")), out string path);
        profile.CommitChange(data => { data.RewardTrack = new LocalRewardTrack { Xp = rules.TotalXpAt(100) }; return true; });
        Check(profile.ClaimTrackLevel(1), "packs to open");
        profile.BeginNativePack(FairPackRules.NewestSet);
        int gold = profile.Gold;
        foreach (var level in profile.RewardTrackView().Levels.Take(100).Where(level => level.Cosmetic != null))
            Check(!profile.ClaimTrackCosmetic(level.Level), "no claim before the pack is opened");
        for (int level = 101; level <= 112; level++)
        {
            profile.CommitChange(data => { data.RewardTrack.Xp = Math.Max(data.RewardTrack.Xp, rules.TotalXpAt(level) - 1); return true; });
            var held = Play(profile, "mage", "Won");
            var full = profile.RewardTrackView();
            var journal = full.ForJournal();
            var pending = journal.Levels[level - 1];
            Check(journal.JournalSoftCap == 0 && journal.Levels.Count == journal.Level + 1
                && full.Levels.Count > journal.Levels.Count && full.Contents != journal.Contents
                && pending.Reward.Gold == 200 && pending.AutomaticPending && !profile.ClaimTrackLevel(level)
                && RewardTrackText.PendingSummary(level) == "Level " + level
                && RewardTrackText.Describe(pending.Reward) == "This bonus pays automatically after the pack reveal.",
                "the Journal keeps every deferred level visible with an inspectable gold icon and no claim");
            Check(held.Result == "Won" && held.Track.LevelCards.Count == 0 && held.Track.LevelGold == 0, "the match is saved and its level waits");
        }
        Check(profile.Gold == gold, "nothing is paid yet");
        Check(!profile.ClaimTrackLevel(101), "a deferred bonus level cannot be claimed for gold");
        var waiting = profile.RewardTrackView().ForJournal();
        foreach (var reachedEnd in Enumerable.Range(rules.LastLevel - 2, 3))
        {
            var finalRows = Enumerable.Range(1, rules.LastLevel).Select(n => new TrackLevelView { Level = n, AutomaticPending = n == reachedEnd }).ToArray();
            var end = new TrackView { Level = reachedEnd, Levels = finalRows, LastListedLevel = rules.ListedLevels }.ForJournal();
            Check(end.JournalSoftCap == 0 && end.Levels.Last().Level == Math.Min(rules.LastLevel, reachedEnd + 1),
                "keep the final node and at most one preview");
        }
        Check(waiting.Levels[100].AutomaticPending && !waiting.Levels[100].Claimed && waiting.Levels[100].Reward.Text.Contains("after the pack reveal")
            && waiting.Levels[waiting.Level].Cosmetic?.RandomCard != null && !waiting.Levels[waiting.Level].AutomaticPending,
            "the earned bonus waits, and the next unearned level still previews a card");
        int reached = profile.RewardTrackView().Level;
        int sequence = profile.PackSequence;
        var keys = profile.PendingPacks.SelectMany(pack => pack.Cards.Select(card => card.Key)).ToArray();
        var owned = profile.StoredOwnedCards.ToDictionary(card => LocalPackCard.ReceiptKey(card.Id, card.Premium), card => card.Count);
        int beforeXp = profile.RewardTrackView().Xp;
        profile.Dispose();
        using var resumed = new LocalProfile(path);
        Check(resumed.RewardTrackView().ForJournal().JournalSoftCap == waiting.JournalSoftCap,
            "the expanded Journal survives a restart with the pack open");
        byte[] beforeAck = File.ReadAllBytes(path);
        Check(Throws(() => resumed.CompleteNativePackReveal(sequence + 1, keys, out _))
            && resumed.PackRevealPending && beforeAck.SequenceEqual(File.ReadAllBytes(path)), "a stale acknowledgement cannot pay queued rewards");
        LocalProfile.CommitFaultHook = phase => { if (phase == "replace") throw new IOException("deferred bonus commit fault"); };
        try
        {
            Check(Throws(() => resumed.CompleteNativePackReveal(sequence, keys, out _)), "the failed acknowledgement propagates");
            Check(resumed.PackRevealPending && resumed.Gold == gold && beforeAck.SequenceEqual(File.ReadAllBytes(path)),
                "a failed acknowledgement keeps the reveal and deferred rewards together");
        }
        finally { LocalProfile.CommitFaultHook = null; }
        Check(resumed.CompleteNativePackReveal(sequence, keys, out var bonus), "acknowledge the reloaded pack");
        var cards = bonus.LevelCards.ToDictionary(card => LocalPackCard.ReceiptKey(card.Id, card.Premium), card => card.Count);
        Check(cards.Count == reached - 100 && bonus.LevelCards.All(card => card.Premium == 0 && card.Count > 0),
            "acknowledging awards one normal card playset per deferred level: " + cards.Count + " awards at level " + reached);
        var after = resumed.StoredOwnedCards.ToDictionary(card => LocalPackCard.ReceiptKey(card.Id, card.Premium), card => card.Count);
        Check(after.Where(pair => !pair.Key.Contains(":")).Sum(pair => pair.Value)
            == owned.Where(pair => !pair.Key.Contains(":")).Sum(pair => pair.Value) + cards.Values.Sum()
            && cards.All(pair => after.GetValueOrDefault(pair.Key) == owned.GetValueOrDefault(pair.Key) + pair.Value),
            "acknowledging adds exactly the deferred normal copies");
        var paidJournal = resumed.RewardTrackView().ForJournal();
        Check(paidJournal.JournalSoftCap == 0 && paidJournal.Levels.Count == reached + 1
            && paidJournal.Levels[reached - 1].Claimed && !paidJournal.Levels[reached - 1].AutomaticPending
            && resumed.RewardTrackView().JournalSoftCap == rules.ListedLevels,
            "after payout keep earned checkmarks and one preview in the Journal only");
        Check(bonus.LevelGold == 200 * (reached - 100) && resumed.Gold == gold + bonus.LevelGold
            && resumed.RewardTrackView().Levels.Skip(100).Take(reached - 100).All(level => level.Claimed && !level.AutomaticPending),
            "acknowledging pays and claims every deferred level");
        Check(!resumed.CompleteNativePackReveal(sequence, keys, out var replay) && replay == null, "the acknowledgement is idempotent");
        resumed.Dispose();
        using var reopened = new LocalProfile(path);
        var reloaded = reopened.StoredOwnedCards.ToDictionary(card => LocalPackCard.ReceiptKey(card.Id, card.Premium), card => card.Count);
        Check(!reopened.CompleteNativePackReveal(sequence, keys) && reopened.Gold == gold + bonus.LevelGold
            && reloaded.Count == after.Count && after.All(pair => reloaded.GetValueOrDefault(pair.Key) == pair.Value)
            && reopened.RewardTrackView().Xp == beforeXp, "reloading a paid acknowledgement preserves its exact grant and XP");
        VerifyDeferredProjectionRetry(reopened, cards);
        var again = Play(reopened, "mage", "Lost").Track;
        Check(again.LevelCards.Count == reopened.RewardTrackView().Level - reached, "the next match only pays new levels");
        Check(reopened.ClaimTrackCosmetic(reopened.RewardTrackView().Levels.First(level => level.Cosmetic?.Cards.Count > 0).Level), "claims work again");

    }

    private static void VerifyDeferredProjectionRetry(LocalProfile profile, IReadOnlyDictionary<string, int> grants)
    {
        var queue = new Queue<Action>();
        var native = new Dictionary<string, int>();
        int NativeCount(string id, int premium) => native.GetValueOrDefault(LocalPackCard.ReceiptKey(id, premium));
        var expected = NativeUIProjection.PackGrantDeltas(profile, grants, NativeCount);
        Check(expected.Length > 1, "the projection regression needs multiple awards");
        int attempts = 0;
        var errors = new List<Exception>();
        NativeUIProjection.ProjectDeferredPackCards(queue, () => true, () => {
            attempts++;
            foreach (var delta in NativeUIProjection.PackGrantDeltas(profile, grants, NativeCount))
            {
                string key = LocalPackCard.ReceiptKey(delta.Id, delta.Premium);
                native[key] = native.GetValueOrDefault(key) + delta.Count;
                if (attempts == 1) throw new InvalidOperationException("the native collection accepted only the first card");
            }
        }, errors.Add);
        Check(queue.Count == 1 && native.Count == 1, "partial delivery queues one retry for the next frame");
        queue.Dequeue()();
        Check(attempts == 2 && queue.Count == 0 && errors.Count == 0 && native.Count == expected.Length
            && expected.All(card => NativeCount(card.Id, card.Premium) == card.Count), "retry fills the missing cards without granting the first twice");
    }

    private static void InvalidDeferredQueue(string root)
    {
        var rules = RewardTrackRules.Current;
        int level = rules.ListedLevels + 1;
        int sequence, gold;
        string[] keys;
        using (var profile = Open(Path.Combine(root, "invalid-deferred-queue"), out string path))
        {
            profile.CommitChange(data => {
                data.GoldBalance = 1000;
                data.RewardTrack = new LocalRewardTrack { Xp = rules.TotalXpAt(level) - 1 };
                return true;
            });
            profile.BuyPack();
            var pack = profile.BeginNativePack();
            keys = pack.Cards.Select(card => card.Key).ToArray();
            sequence = profile.PackSequence;
            gold = profile.Gold;
            Check(Play(profile, "mage", "Won").Track.LevelGold == 0
                && profile.FeatsSnapshot().RewardTrack.DeferredBonuses.Single().Level == level, "a genuine receipt queues a reached bonus");
            string original = File.ReadAllText(path);
            foreach (bool revealPending in new[] { true, false })
            foreach (var (field, value) in new[] {
                ("Level", "1"), ("Level", (level + 1).ToString()), ("RequiredXp", (rules.TotalXpAt(level + 1)).ToString())
            })
            {
                var altered = System.Xml.Linq.XDocument.Parse(original);
                altered.Root.Element("PackRevealPending").Value = revealPending ? "true" : "false";
                altered.Descendants("LocalDeferredTrackBonus").Single().Element(field).Value = value;
                string invalid = Path.Combine(root, $"invalid-queue-{revealPending}-{field}-{value}.xml");
                altered.Save(invalid);
                byte[] unchanged = File.ReadAllBytes(invalid);
                InvalidOperationException failure = null;
                try { using var rejected = new LocalProfile(invalid); }
                catch (InvalidOperationException error) { failure = error; }
                Check(failure?.Message.Contains("rewards track", StringComparison.OrdinalIgnoreCase) == true
                    && unchanged.SequenceEqual(File.ReadAllBytes(invalid)), "an invalid queue cannot pay on load or consume a listed claim");
            }
            profile.Dispose();
            using var resumed = new LocalProfile(path);
            Check(resumed.CompleteNativePackReveal(sequence, keys, out var paid)
                && paid.LevelGold == rules.RewardAt(level).Gold && resumed.Gold == gold + paid.LevelGold
                && !resumed.CompleteNativePackReveal(sequence, keys), "the genuine queued bonus remains payable exactly once");
            int packs = resumed.UnopenedPacks;
            Check(resumed.ClaimTrackLevel(1) && resumed.UnopenedPacks == packs + 5
                && !resumed.ClaimTrackLevel(1), "the original free level stays claimable");
        }
    }

    private static void RecoverDeferredPack(string root)
    {
        var rules = RewardTrackRules.Current;
        int first = rules.ListedLevels + 1;
        string path;
        int gold, owned;
        using (var profile = Open(Path.Combine(root, "deferred-pack-recovery"), out path))
        {
            profile.CommitChange(data => { data.RewardTrack = new LocalRewardTrack { Xp = rules.TotalXpAt(first) - 1 }; return true; });
            Check(profile.ClaimTrackLevel(1), "the recovery fixture has a pack");
            profile.BeginNativePack(FairPackRules.NewestSet);
            Check(Play(profile, "mage", "Won").Track.LevelCards.Count == 0, "a completed level queues during the pack reveal");
            profile.CommitChange(data => { data.RewardTrack.Xp = rules.TotalXpAt(first + 1) - 1; return true; });
            Check(Play(profile, "mage", "Won").Track.LevelCards.Count == 0
                && profile.FeatsSnapshot().RewardTrack.DeferredBonuses.Count == 2, "two earned bonus levels are queued");
            gold = profile.Gold;
            owned = profile.StoredOwnedCards.Sum(card => card.Count);
        }
        var xml = System.Xml.Linq.XDocument.Load(path);
        xml.Root.Element("PackRevealPending").Value = "false";
        var deferred = xml.Root.Element("RewardTrack").Element("DeferredBonuses");
        deferred.Elements().Single(row => (int)row.Element("Level") == first + 1).Element("Set").Value = "retired-track-set";
        xml.Save(path);
        int after;
        using (var profile = new LocalProfile(path))
        {
            after = profile.StoredOwnedCards.Sum(card => card.Count);
            Check(!profile.PackRevealPending && profile.LastPack != null && profile.RewardTrackView().Levels[first - 1].Claimed
                && profile.Gold == gold + rules.RewardAt(first).Gold && after > owned, "with the reveal no longer pending, reopening pays the eligible queued card and gold");
            Check(profile.FeatsSnapshot().RewardTrack.DeferredBonuses.Single().Set == "retired-track-set", "an unavailable set remains queued");
        }
        using var reopened = new LocalProfile(path);
        Check(reopened.Gold == gold + rules.RewardAt(first).Gold && reopened.StoredOwnedCards.Sum(card => card.Count) == after
            && reopened.FeatsSnapshot().RewardTrack.DeferredBonuses.Count == 1, "a second reopen pays nothing twice");
    }

    internal static void SameNumber(string root)
    {
        using var profile = Open(Path.Combine(root, "ids-" + Guid.NewGuid().ToString("N")), out _);
        var shop = LocalShop.Default;
        var backs = shop.BonusCosmetics.Where(product => product.Kind == "CardBack").ToList();
        var coins = shop.Products.Where(product => product.Kind == "Coin" && !product.verify).ToList();
        int id = backs.Select(back => back.CardBack!.Value).First(back => coins.Any(coin => coin.Coin == back)
            && !profile.OwnsCoin(back) && !profile.OwnsCardBack(back));
        string backId = backs.Single(back => back.CardBack == id).Id;
        string coinId = coins.Single(coin => coin.Coin == id).Id;
        using var reader = new StreamReader(typeof(LocalShop).Assembly.GetManifestResourceStream("SoloStone.Shop.catalog-v1.json")!);
        var catalog = System.Text.Json.Nodes.JsonNode.Parse(reader.ReadToEnd())!;
        var products = catalog["Products"]!.AsArray();
        foreach (var product in products.Where(product => (string)product!["Kind"] is "CardBack" or "Coin"
            && (string)product["Id"] != backId && (string)product["Id"] != coinId).ToList())
            products.Remove(product);

        using var resource = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(catalog.ToJsonString()));
        var previousShop = LocalShop.TestOverride;
        LocalShop.TestOverride = LocalShop.Load(resource, () => shop.Library);
        try
        {
            var row = profile.RewardTrackView().Levels.Take(100).Where(level => level.Cosmetic != null).ToList();
            var back = row.Single(level => level.Cosmetic.CardBack == id);
            var coin = row.Single(level => level.Cosmetic.Coin == id);
            profile.CommitChange(data => {
                data.RewardTrack = new LocalRewardTrack { Xp = RewardTrackRules.Current.TotalXpAt(Math.Max(back.Level, coin.Level)) };
                return true;
            });
            Check(profile.ClaimTrackCosmetic(back.Level) && profile.OwnsCardBack(id)
                && !profile.OwnsCoin(id) && profile.ClaimTrackCosmetic(coin.Level) && profile.OwnsCoin(id),
                "a card back and a coin of the same number can each be claimed");
            Check(!profile.ClaimTrackCosmetic(back.Level) && !profile.ClaimTrackCosmetic(coin.Level),
                "the two claims each pay once");
        }
        finally { LocalShop.TestOverride = previousShop; }
    }

    internal static void Paces(string root)
    {
        var rules = RewardTrackRules.Current;
        var always = TrackQuestRules.Current.Quests.First(quest => quest.Always);
        string contents = null;
        foreach (var tier in GrindTiers.Selectable)
        {
            using var profile = Open(Path.Combine(root, "paces-" + Guid.NewGuid().ToString("N")), out _);
            profile.CommitChange(data => { data.GrindTier = tier.Id; return true; });
            Check(profile.Quests().All(quest => quest.Xp == rules.AtPace(TrackQuestRules.Current.Quests.Single(rule => rule.Number == quest.Id).Xp, tier.Id)), "quests show their XP at " + tier.Id);
            Play(profile, "mage", "Lost");
            profile.CommitChange(data => { data.RewardTrack.Weekly.Single(quest => quest.Id == always.Id).Progress = always.Quota - 1; return true; });
            var pending = profile.BeginLaunch("mage", "priest", 7, null, null, null, null, null, _ => { });
            var other = GrindTiers.Selectable.First(row => row != tier);
            Check(profile.SetGrindTier(other.Id), "pace changes during a match");
            int xp = profile.RewardTrackView().Xp, total = rules.TotalXpAt(profile.RewardTrackView().Level) + xp;
            var match = profile.Settle(pending.Id, "Won", 12, false, FullGame);
            profile.AcknowledgeRewardPresentation(match.Id);
            Check(match.Track.Quests.Contains(always.Id) && match.Track.QuestXp == match.Track.Quests.Sum(id => rules.AtPace(TrackQuestRules.Current.Find(id).Xp, tier.Id))
                && match.Track.XpGained == rules.AtPace(75, tier.Id) + match.Track.QuestXp && match.Track.XpBefore == total, "a match pays XP at the pace it was started at: " + tier.Id);
            Check(LocalRewardPresentation.Summary(match, profile).Body.Contains(always.Name + ", " + rules.AtPace(always.Xp, tier.Id) + " XP"), "the results name the XP a quest paid");
            Check(LocalPetXpEvent.TryFromTrack(LocalResultsReceipt.FromHistory(profile.History, match), out var bar) && rules.TotalXpAt(bar.Quests.Last().NewLevel) + bar.Quests.Last().NewXp == match.Track.XpBefore + match.Track.XpGained,
                "the XP bar ends where the save does");
            string Pays() => string.Join(";", profile.RewardTrackView().Levels.Take(100).Select(level => level.Reward.Packs + "/" + level.Reward.PackType + "/" + level.Reward.Gold + "/" + level.Reward.Dust));
            contents ??= Pays();
            Check(Pays() == contents, "every pace has the same track");
        }
    }

    private static void Upgrade(string root)
    {
        const string standardStarter = "player-core-mage";
        const string lifetimeOnly = "CATA_484";
        string path;
        long draft, nextDeckId, dust;
        int gold, packs;
        List<string> feats;
        using (var profile = Open(Path.Combine(root, "reward-track-upgrade"), out path))
        {
            var before = profile.PaysGold(profile.BeginLaunch("mage", "priest", 7, _ => { }));
            Check(profile.Settle(before.Id, "Won", 12, false, FullGame).Gold > 0, "a V7 match paid gold");
            profile.AcknowledgeRewardPresentation(before.Id);
            draft = profile.ClaimStarter(standardStarter).Id;
            nextDeckId = profile.NextCustomDeckId;
            profile.CommitChange(data => {
                data.ClaimedClassicStarter = "classic-mage";
                data.Collection.RemoveAll(card => card.Id == lifetimeOnly);
                data.Collection.Add(new LocalCardCount { Id = lifetimeOnly, Count = 0, Acquired = 2 });
                return true;
            });
            profile.PaysGold(profile.BeginLaunch("mage", "priest", 8, _ => { }));
            gold = profile.StoredGoldBalance;
            packs = profile.UnopenedPacks;
            dust = profile.DustBalance;
            feats = profile.Achievements.Unlocks.Select(row => row.Id + row.Unclaimed).ToList();
        }
        var oldXml = System.Xml.Linq.XDocument.Load(path);
        var retainedFields = new[] {
            "ClaimedClassicStarter", "ClaimedStandardStarter", "CoreGrants", "CoreScheduleVersion",
            "Collection", "PremiumCollection", "CustomDecks", "NextCustomDeckId", "PackCounters", "Purchases", "Pending"
        };
        Check(oldXml.Root.Element("CoreGrants").Elements().Any(), "the V29 fixture has a permanent Core grant");
        foreach (int version in new[] { 29, 30, 31, 32, 33, 34, 35, 36, 37 })
        {
            oldXml.Root.Element("Version").Value = version.ToString();
            string label = "V" + version;
            string backup = ".v" + version + ".bak";
            path = Path.Combine(Path.GetDirectoryName(path), "legacy-v" + version + ".xml");
            Check(oldXml.Root.Element("RewardTrack") == null && !oldXml.Descendants("Track").Any(), label + " predates the track");
            oldXml.Save(path);
            byte[] old = File.ReadAllBytes(path);
            using (var profile = new LocalProfile(path))
            {
                var migrated = System.Xml.Linq.XDocument.Load(path);
                Check(LocalProfile.SaveVersion == 38 && (int)migrated.Root.Element("Version") == 38, "upgrades to save schema V38");
                foreach (string field in retainedFields)
                    Check(System.Xml.Linq.XNode.DeepEquals(oldXml.Root.Element(field), migrated.Root.Element(field)), label + " migration preserves " + field);
                Check(profile.StoredGoldBalance == gold && profile.DustBalance == dust && profile.UnopenedPacks == packs
                    && profile.History.Count == 1 && profile.History[0].Track == null
                    && profile.Achievements.Unlocks.Select(row => row.Id + row.Unclaimed).SequenceEqual(feats), "the old save keeps its balances, feats and receipt");
                Check(profile.StarterGroupClaimed(false) && profile.StarterGroupClaimed(true) && profile.IsLoanerHidden("player-core-priest")
                    && profile.IsLoanerHidden("classic-priest") && profile.GetDraft(draft) != null && profile.NextCustomDeckId == nextDeckId
                    && profile.Acquired[lifetimeOnly] == 2 && profile.OwnedCount(lifetimeOnly, 0) == 0, "the old choices, draft, and lifetime ledger remain effective");
                Check(profile.RewardTrackView().Level == 1 && profile.RewardTrackView().Xp == 0
                    && QuestChecks.Six(profile).All(quest => quest.Progress == 0), "the track starts at level 1");
                string id = profile.Pending.Id;
                var pending = profile.Settle(id, "Won", 12, false, FullGame);
                int after = profile.StoredGoldBalance;
                Check(pending.Track == null && pending.RewardVersion == 7 && pending.Gold > 0
                    && after == gold + pending.Gold + pending.RivalGold && profile.RewardTrackView().Xp == 0, label + " pending match settles under V7");
                Check(profile.Settle(id, "Won", 12, false, FullGame).Gold == pending.Gold && profile.StoredGoldBalance == after,
                    "retrying the " + label + " pending match preserves its original payment");
                profile.AcknowledgeRewardPresentation(id);
                Check(Play(profile, "mage", "Won").Track.XpGained >= 75, "the next match pays XP");
            }
            Check(old.SequenceEqual(File.ReadAllBytes(path + backup)), label + " backup preserves the exact input bytes");
            new LocalProfile(path).Dispose();

            string invalidPath = Path.Combine(Path.GetDirectoryName(path), "v" + version + "-with-track-match.xml");
            var withTrackMatch = System.Xml.Linq.XDocument.Load(path);
            withTrackMatch.Root.Element("Version").Value = version.ToString();
            if (version >= 30) withTrackMatch.Root.Element("RewardTrack").Remove();
            withTrackMatch.Save(invalidPath);
            byte[] invalid = File.ReadAllBytes(invalidPath);
            string rejection = null;
            try { new LocalProfile(invalidPath).Dispose(); }
            catch (InvalidOperationException error) { rejection = error.Message; }
            string expected = "A rewards track match requires a V38 profile.";
            Check(rejection == expected
                && invalid.SequenceEqual(File.ReadAllBytes(invalidPath)) && !File.Exists(invalidPath + backup),
                label + " refuses an incompatible track match before any migration write");
            if (version >= 30)
            {
                withTrackMatch.Root.Element("Version").Value = LocalProfile.SaveVersion.ToString();
                withTrackMatch.Save(invalidPath);
                invalid = File.ReadAllBytes(invalidPath);
                rejection = null;
                try { new LocalProfile(invalidPath).Dispose(); }
                catch (InvalidOperationException error) { rejection = error.Message; }
                Check(rejection == "A settled rewards track match requires a rewards track ledger." && invalid.SequenceEqual(File.ReadAllBytes(invalidPath)),
                    "current saves cannot silently reset a settled rewards track with a missing ledger");
            }
        }
    }

    internal static void OldReceipts()
    {
        foreach (string result in new[] { "Won", "Lost", "Tied" })
            for (int seed = 0; seed < 200; seed++)
            {
                var facts = new LocalRewardFacts { ActiveTurns = seed % 7, PlayMilliseconds = seed * 4000 };
                var reward = LocalEconomy.RewardV7(result, seed % 9, seed % 11 == 0, facts, seed, GrindTiers.Default);
                bool pays = result == "Lost" || seed % 9 >= 4 && seed % 11 != 0;
                var win = LocalEconomy.RewardV6(result, 9, false, seed);
                int share = result == "Lost" ? Math.Min(facts.PlayMilliseconds, Math.Max(0, facts.ActiveTurns - 1) * 135000) : 540000;
                Check(reward.Gold == (pays ? (int)((long)GrindTiers.Default.Gold(win.Gold) * share / 540000) : 0)
                    && reward.Dust == (pays ? (int)((long)GrindTiers.Default.Dust(win.Dust) * share / 540000) : 0), "V7 pays as before: " + result + " " + seed);
            }
    }

    private static void CosmeticIdentity(string root)
    {
        using var profile = Open(Path.Combine(root, "cosmetic-identity"), out _);
        var row = profile.RewardTrackView().Levels.First(level => level.Cosmetic?.Cards.Count > 0);
        var card = row.Cosmetic.Cards.First();
        var other = profile.RewardTrackView().Levels.SelectMany(level => level.Cosmetic?.Cards ?? Array.Empty<LocalCardCount>())
            .First(item => item.Id != card.Id);
        void Save(string id, int premium, int count) => profile.CommitChange(data => {
            data.RewardTrack = new LocalRewardTrack { Xp = RewardTrackRules.Current.TotalXpAt(row.Level),
                Cosmetics = new List<LocalTrackCosmetic> { new LocalTrackCosmetic { Level = row.Level, Dust = 100,
                    Cards = new List<LocalCardCount> { new LocalCardCount { Id = id, Premium = premium, Count = count } } } } };
            return true;
        });
        Save(card.Id, card.Premium, 1);
        string first = profile.RewardTrackView().Contents;
        Save(other.Id, card.Premium, 1);
        string second = profile.RewardTrackView().Contents;
        Save(other.Id, other.Premium == 2 ? 3 : 2, 1);
        string third = profile.RewardTrackView().Contents;
        Save(other.Id, other.Premium == 2 ? 3 : 2, 2);
        Check(new[] { first, second, third, profile.RewardTrackView().Contents }.Distinct().Count() == 4,
            "card identity, quality and quantity each invalidate the native rows even with equal dust");
    }

    private static void RetiredCosmeticOffer(string root)
    {
        using var profile = Open(Path.Combine(root, "retired-cosmetic-offer"), out string path);
        var levels = profile.RewardTrackView().Levels.Take(100).ToList();
        var awarded = levels.SelectMany(level => level.Cosmetic?.Cards ?? Array.Empty<LocalCardCount>()).First();
        int levelNumber = levels.First(level => level.Cosmetic == null).Level;
        profile.CommitChange(data => {
            data.RewardTrack = new LocalRewardTrack {
                Xp = RewardTrackRules.Current.TotalXpAt(levelNumber),
                Cosmetics = { new LocalTrackCosmetic {
                    Level = levelNumber, Dust = 100,
                    Cards = { new LocalCardCount { Id = awarded.Id, Premium = awarded.Premium, Count = awarded.Count } }
                } }
            };
            return true;
        });
        profile.Dispose();
        using var reopened = new LocalProfile(path);
        var visible = reopened.RewardTrackView().Levels[levelNumber - 1];
        var card = visible.Cosmetic?.Cards.Single();
        Check(visible.CosmeticClaimed && visible.Cosmetic?.Dust == 100 && card?.Id == awarded.Id
            && card?.Premium == awarded.Premium && card?.Count == awarded.Count && !reopened.ClaimTrackCosmetic(levelNumber),
            "a previously awarded premium cosmetic still shows the exact grant even after its live offer is retired");
    }

    private static void RequiredQuestAmounts(string root)
    {
        string path;
        using (var profile = Open(Path.Combine(root, "quest-amounts-" + Guid.NewGuid().ToString("N")), out path))
        {
            profile.CommitChange(data => { data.RewardTrack = new LocalRewardTrack {
                Daily = new List<LocalTrackQuest> { new LocalTrackQuest { Id = "games-3", Progress = 2 } } }; return true; });
            Check(Play(profile, "mage", "Won").Track.QuestXpAmounts.SequenceEqual(new[] { 900 }), "a finished quest stores its XP");
        }
        using (var reopened = new LocalProfile(path))
            Check(LocalProfile.QuestText(reopened.History.Single().Track).Contains("Regular, 900 XP"), "the named reward survives a restart");
        void Reject(string name, Action<XElement> change)
        {
            var saved = XDocument.Load(path);
            change(saved.Descendants("Track").Single());
            string invalid = Path.Combine(Path.GetDirectoryName(path), name + ".xml");
            saved.Save(invalid);
            byte[] bytes = File.ReadAllBytes(invalid);
            string failure = null;
            try { new LocalProfile(invalid).Dispose(); }
            catch (InvalidOperationException error) { failure = error.Message; }
            Check(failure == "Invalid rewards track receipt." && bytes.SequenceEqual(File.ReadAllBytes(invalid)),
                name + " is refused without rewriting the save");
        }
        Reject("missing-amounts", row => row.Element("QuestXpAmounts").Remove());
        Reject("wrong-total", row => row.Element("QuestXpAmounts").Elements().Single().Value = "899");
        Reject("xp-for-packs", row => row.Element("Quests").Elements().Single().Value = "ladder-bronze-5");
    }

    private static void HistoricQuestXp()
    {
        var receipt = new LocalMatchRecord { Id = "historic-xp", RewardVersion = LocalEconomy.TrackRewardVersion, Result = "Won",
            Turns = 8, RewardFacts = FullGame, GrindTier = GrindTiers.GrinderId,
            Track = new LocalTrackReceipt { XpBefore = 25, XpGained = 1738, QuestXp = 1700,
                Quests = new List<string> { "ranked-wins-5", "retired-quest" }, QuestXpAmounts = new List<int> { 1250, 450 } } };
        var result = LocalResultsReceipt.FromHistory(new[] { receipt }, receipt);
        Check(LocalPetXpEvent.TryFromTrack(result, out var move), "committed track XP is presented");
        var rules = RewardTrackRules.Current;
        int Total(int level, int xp) => rules.TotalXpAt(level) + xp;
        Check(move.Quests.Length == 0 && Total(move.PreviousLevel, move.PreviousXp) == 25
            && Total(move.NewLevel, move.NewXp) == 1763, "a retired quest preserves the full paid XP on the bar");
        Check(LocalProfile.QuestText(receipt.Track).Contains("Quests complete: 1700 XP"), "the text uses committed quest XP as well");
        receipt.Track.Quests = new List<string> { "ranked-wins-5", "games-3" };
        result = LocalResultsReceipt.FromHistory(new[] { receipt }, receipt);
        Check(LocalPetXpEvent.TryFromTrack(result, out move) && Total(move.NewLevel, move.NewXp) == 63
            && move.Quests.Length == 2 && move.Quests[0].Quest.Xp == 1250 && move.Quests[1].Quest.Xp == 450
            && move.Quests[0].Quest.Progress == move.Quests[0].Quest.Quota && move.Quests[0].Quest.Progress == 5
            && Total(move.Quests[0].NewLevel, move.Quests[0].NewXp) == 1313
            && Total(move.Quests[1].NewLevel, move.Quests[1].NewXp) == 1763,
            "saved amounts drive each step when the live awards differ");
        Check(LocalProfile.QuestText(receipt.Track).Contains("Climb the Ladder, 1250 XP")
            && LocalProfile.QuestText(receipt.Track).Contains("Regular, 450 XP"), "named quest amounts come from the receipt");
        receipt.Track.QuestXpAmounts[0] = 900;
        result = LocalResultsReceipt.FromHistory(new[] { receipt }, receipt);
        Check(LocalPetXpEvent.TryFromTrack(result, out move) && move.Quests.Length == 0 && Total(move.NewLevel, move.NewXp) == 1763,
            "an inconsistent breakdown uses the committed total");

        receipt.GrindTier = GrindTiers.Default.Id;
        receipt.RewardFacts = new LocalRewardFacts();
        receipt.Turns = 3;
        receipt.Track.Quests = new List<string> { "ladder-bronze-5" };
        receipt.Track.QuestXpAmounts = new List<int> { 0 };
        receipt.Track.XpGained = receipt.Track.QuestXp = 0;
        var floor = new LocalTierReward { MilestoneId = "floor:bronze-5", FirstTime = true };
        floor.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Pack, Ref = FairPackRules.Standard, Count = 10 });
        receipt.TierRewards = new List<LocalTierReward> { floor };
        result = LocalResultsReceipt.FromHistory(new[] { receipt }, receipt);
        Check(!LocalPetXpEvent.TryFromTrack(result, out _) && !result.CanSkipEmptyRewards(false, receipt.RewardVersion)
            && LocalRewardPresentation.Summary(receipt).Body.Contains("Quest complete: The Climb, Part 1")
            && LocalRewardPresentation.TierRewardText(result.TierRewards).Contains("10 Standard packs"),
            "a short win can finish a ladder quest and award packs without moving the XP bar");

        receipt.Turns = 8;
        receipt.RewardFacts = FullGame;
        receipt.TierRewards.Clear();
        receipt.Track.Quests = new List<string> { "games-3", "games-druid-hunter-mage" };
        receipt.Track.QuestXpAmounts = new List<int> { 900, 1000 };
        receipt.Track.QuestXp = 1900;
        receipt.Track.XpGained = 1975;
        var capped = new LocalResultsReceipt { TrackXpBefore = rules.TotalXpAt(rules.LastLevel), TrackXpGained = receipt.Track.XpGained };
        Check(!capped.HasTrackXp && !capped.CanSkipEmptyRewards(true, LocalEconomy.TrackRewardVersion),
            "an Arena reward at the cap still needs its compact XP total");
        capped.TrackXpBefore -= capped.TrackXpGained;
        Check(capped.HasTrackXp, "the bar can reach the cap exactly");
        capped.TrackXpGained++;
        Check(!capped.HasTrackXp && !capped.CanSkipEmptyRewards(false, LocalEconomy.TrackRewardVersion)
            && !capped.CanSkipEmptyRewards(true, LocalEconomy.TrackRewardVersion),
            "overflow uses the compact total instead of clamping the last quest to zero");
        capped.TrackXpGained = 0;
        Check(capped.CanSkipEmptyRewards(true, LocalEconomy.TrackRewardVersion), "empty Arena results still skip the card");
        var ownership = new LocalProfileData();
        Check(LocalProfile.ClassicLegendBackAvailable(ownership), "Classic first offers the Legend back");
        ownership.OwnedCardBacks.Add(LocalProfile.LegendCardBack);
        Check(!LocalProfile.ClassicLegendBackAvailable(ownership), "Standard first suppresses the duplicate Legend offer");
        foreach (var mode in new[] { ArenaRules.Mode, CasualRules.WildRanked })
        {
            receipt.Mode = mode;
            var summary = LocalRewardPresentation.Summary(receipt);
            Check(LocalRewardPresentation.NoItemsText(summary) == "Total earned: 1975 XP" && summary.Body.StartsWith("Match reward: 75 XP"),
                "compact result includes all quests while details retain the base XP");
        }
        receipt.Track.Quests.Add("ladder-bronze-5");
        receipt.Track.QuestXpAmounts.Add(0);
        receipt.TierRewards.Add(floor);
        foreach (var (mode, id) in new[] { (CasualRules.WildRanked, "wild-15"), (CasualRules.ClassicRanked, "classic-15"), (null, "floor:bronze-5") })
        {
            receipt.Mode = mode;
            floor.MilestoneId = id;
            result = LocalResultsReceipt.FromHistory(new[] { receipt }, receipt);
            Check(LocalPetXpEvent.TryFromTrack(result, out move) && move.Quests.Length == 2
                && move.Quests[0].Quest.Name == "Regular" && move.Quests[0].Quest.Xp == 900
                && move.Quests[1].Quest.Name == "Wild and Wise" && move.Quests[1].Quest.Xp == 1000
                && Total(move.Quests[1].NewLevel, move.Quests[1].NewXp) == receipt.Track.XpBefore + receipt.Track.XpGained
                && LocalRewardPresentation.TierRewardText(result.TierRewards).Contains("10 Standard packs"),
                "only XP quests get bar steps while the floor has its own pack receipt on " + id);
        }
    }

    private static void FinishedQuestOwnership()
    {
        var tiles = new FinishedQuestTiles(991010000);
        int oldId = tiles.Register(new QuestView { Xp = 100, Progress = 3 });
        int oldNotifications = 0;
        var finishOld = tiles.OnFinished(() => oldNotifications++);
        tiles.Clear();
        Check(!tiles.TryGet(oldId, out _), "aborting a presentation removes its finished tiles");

        var next = new QuestView { Xp = 350, Progress = 5 };
        int nextId = tiles.Register(next);
        int newNotifications = 0;
        var finishNext = tiles.OnFinished(() => newNotifications++);
        Check(nextId == oldId, "the second presentation reuses the first finished tile id");
        finishOld();
        Check(oldNotifications == 1 && tiles.TryGet(nextId, out var visible) && ReferenceEquals(visible, next)
            && visible.Xp == 350 && visible.Progress == 5, "a late callback from the aborted bar preserves the new tile metadata");
        finishNext();
        Check(newNotifications == 1 && !tiles.TryGet(nextId, out _), "normal completion removes its own tiles");

        int terminalId = tiles.Register(new QuestView { Xp = 120 });
        var lateFinished = tiles.OnFinished(() => { });
        bool nativeTerminated = false;
        tiles.Terminate(() => {
            nativeTerminated = true;
            Check(!tiles.TryGet(terminalId, out _), "termination clears finished tiles before native code runs");
        });
        Check(nativeTerminated && !tiles.TryGet(terminalId, out _), "termination cleans up even when native never calls back");
        int replacement = tiles.Register(next);
        lateFinished();
        Check(tiles.TryGet(replacement, out var retained) && ReferenceEquals(retained, next),
            "a callback after termination cannot clear the replacement tiles");
    }

    private static void ResumeWildXpOnly(string root)
    {
        string id;
        int xp;
        string path;
        using (var profile = Open(Path.Combine(root, "wild-track-resume"), out path))
        {
            var cards = LocalDecks.Get("mage").CardIds;
            profile.CommitChange(data => {
                foreach (var group in cards.Where(card => !LocalCardCatalog.IsCore(card)).GroupBy(card => card))
                {
                    data.Collection.RemoveAll(card => card.Id == group.Key);
                    data.Collection.Add(new LocalCardCount { Id = group.Key, Count = group.Count(), Acquired = group.Count() });
                }
                return true;
            });
            var draft = profile.CreateDraftFromCode("Wild", "HERO_08", cards, null, LocalProfile.WildFormat);
            var pending = profile.Begin("custom:" + draft.Id, "priest", 17, null, null, null, CasualRules.WildMode);
            var match = profile.Settle(pending.Id, "Lost", 12, true, FullGame);
            id = match.Id;
            xp = match.Track.XpGained;
            Check(xp > 0 && !LocalProfile.ShouldDiscardUnavailableFormatPresentation(match, true, false),
                "a missing Wild catalog does not suppress the committed V8 XP-only result");
            match.Track.XpBefore = RewardTrackRules.Current.TotalXpAt(RewardTrackRules.Current.LastLevel);
            Check(!LocalProfile.ShouldDiscardUnavailableFormatPresentation(match, true, false),
                "the compact XP total at the cap requires no Wild catalog");
            match.Track.LevelGold = 200;
            Check(LocalProfile.ShouldDiscardUnavailableFormatPresentation(match, true, false),
                "the missing Wild catalog still suppresses a result with an item grant");
        }
        using var reopened = new LocalProfile(path);
        var saved = reopened.PendingRewardPresentation;
        var receipt = LocalResultsReceipt.FromHistory(reopened.History, saved);
        var flow = new LocalResultsFlow();
        int generation = flow.Begin(receipt, inHub: true);
        Check(saved.Id == id && receipt.TrackXpGained == xp && !receipt.HasItems
            && !receipt.CanSkipEmptyRewards(false, saved.RewardVersion)
            && flow.Phase == LocalResultsPhase.Boxes && !flow.CanAcknowledge,
            "Hub resume rebuilds XP-only Boxes without item assets or automatic acknowledgment");
        Check(LocalRewardPresentation.NoItemsText(LocalRewardPresentation.Summary(saved)).Contains(xp + " XP"),
            "the compact Hub result presents committed XP");
        Action continueResult = null;
        flow.PresentNoItems(continuation => { continueResult = continuation; return true; }, () => {
            Check(flow.Acknowledge(id, generation) && reopened.AcknowledgeRewardPresentation(id),
                "Continue acknowledges the pending result");
        });
        Check(continueResult != null && reopened.PendingRewardPresentation?.Id == id,
            "the XP result remains pending until Continue");
        continueResult();
        Check(reopened.PendingRewardPresentation == null && reopened.History.Last().Track.XpGained == xp,
            "Continue retires the presentation without changing XP history");
    }

    internal static void Run(string root)
    {
        CosmeticIdentity(root);
        RetiredCosmeticOffer(root);
        HistoricQuestXp();
        RequiredQuestAmounts(root);
        FinishedQuestOwnership();
        Numbers();
        OldReceipts();
        Upgrade(root);
        Save(root);
        ParticipationAndRivalry(root);
        ResumeWildXpOnly(root);
        Console.WriteLine("PASS Rewards Track migration and match settlement");
        BonusCards(root);
        Paces(root);
        ClaimDuringShutdown(root);
        DrawerBadge(Path.Combine(root, "badge"));
        Cosmetics(root);
        PendingPack(root);
        InvalidDeferredQueue(root);
        RecoverDeferredPack(root);
        SameNumber(root);
        QuestChecks.Run(root);
        Console.WriteLine("PASS Rewards Track migration, receipts, claims, pack recovery, cosmetics and quests");
    }
}
