using System.Xml.Linq;

internal static class EraChecks
{
    private const string Today = "", Cataclysm = "cataclysm-35.0.0", Violet = "violet-hold-36.0.0";

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Era save: " + label);
    }

    private static string Id(string era) => era == Today ? null : era;

    private static void MoveTo(this LocalProfile save, string format)
    {
        var write = save.BeginMoveTo(format);
        if (write != null) save.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult());
    }

    private static void AcknowledgeMove(this LocalProfile save)
    {
        var write = save.BeginAcknowledgeMove();
        save.FinishProfileWrite(write, write.Task.GetAwaiter().GetResult());
    }

    internal static void Run()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            MoveGuards(dir.FullName);
            RetiredPack(dir.FullName);
            LegendOne(dir.FullName);
            NewSaves(dir.FullName);
            Tracks(dir.FullName);
            Invitations(dir.FullName);
            WhatAMoveLeaves(dir.FullName);
            PlayAcrossEras(dir.FullName);
        }
        finally { dir.Delete(true); }
    }

    private static void RetiredPack(string root)
    {
        string path;
        int gold;
        using (var profile = RewardTrackChecks.Open(Path.Combine(root, "retired"), out path))
        {
            profile.MoveTo(Cataclysm);
            profile.CommitChange(p => p.RewardTrack = new LocalRewardTrack { Xp = RewardTrackRules.Current.TotalXpAt(101) - 1 });
            Check(profile.ClaimTrackLevel(1), "Cataclysm pack awarded");
            profile.BeginNativePack("CATACLYSM");
            profile.CommitChange(p => { p.LastPack.Format = "retired"; return true; });
            RewardTrackChecks.Play(profile, "mage", "Won");
            gold = profile.Gold;
            Check(profile.Ledger.RewardTrack.DeferredBonuses.Single().Level == 101, "bonus queued before retirement");
        }
        var xml = XDocument.Load(path);
        xml.Root.Element("Format").Value = "retired";
        xml.Save(path);
        int expected = gold + RewardTrackRules.Current.RewardAt(101).Gold;
        using (var profile = new LocalProfile(path))
        {
            Check(profile.Format == null && profile.ActiveEra == null && profile.MissingFormat == "retired" && profile.Gold == gold, "a retired patch continues in today's game");
            profile.CompleteNativePackReveal(profile.PackSequence, profile.PendingPacks.SelectMany(p => p.Cards.Select(c => c.Key)));
            profile.AcknowledgeRewardPresentation(profile.History.Last().Id);
            profile.AcknowledgeMove();
            Check(profile.MissingFormat == null && profile.TrackLevel(null) == 1 && profile.TrackLevel("cataclysm") == 101, "told once, track kept");
            profile.MoveTo(Cataclysm);
        }
        using var reopened = new LocalProfile(path);
        Check(reopened.Gold == expected && reopened.Ledger.RewardTrack.Claimed.Contains(101)
            && reopened.Ledger.RewardTrack.DeferredBonuses.Count == 0, "retired bonus paid once");
        Console.WriteLine("PASS a patch that left the game continues in today's, and its era keeps its progress");
    }

    private static void MoveGuards(string root)
    {
        using var save = RewardTrackChecks.Open(Path.Combine(root, "guards"), out var path);
        void Refuse(string activity)
        {
            var before = File.ReadAllBytes(path);
            try { save.MoveTo(Cataclysm); throw new Exception("move allowed during " + activity); }
            catch (InvalidOperationException ex) { Check(!string.IsNullOrEmpty(ex.Message), "move refusal needs a reason"); }
            Check(save.Format == null && !save.HasVisited("cataclysm") &&
                before.SequenceEqual(File.ReadAllBytes(path)), "unchanged during " + activity);
        }

        var pending = save.BeginLaunch("mage", "priest", 1, _ => { });
        Refuse("pending match");
        save.Settle(pending.Id, "Won", 12, false, RewardTrackChecks.FullGame);
        Refuse("open reward");
        save.AcknowledgeRewardPresentation(pending.Id);
        var pack = save.BeginNativePack();
        Refuse("pack reveal");
        save.CompleteNativePackReveal(save.PackSequence, pack.Cards.Select(c => c.Key));
        save.MoveTo(Cataclysm);
        Check(save.Format == Cataclysm, "move after acknowledgement");
        Check(EraStartup.ReadFormat(path) == Cataclysm && EraStartup.ReadFormat(path + ".none") == null, "the next start reads the patch");
        string legacy = Path.Combine(root, "chosen", "profile.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(legacy));
        var slot = ProfileCatalog.Create(legacy, "Chosen", new ProfileOptions { GrindTier = GrindTiers.Default.Id, NpcDifficulty = NpcDifficultyIds.NewSaveDefault }, true);
        Check(ProfileCatalog.ExpectedStartupProfile(legacy, "run", null, null) == ProfileCatalog.ProfilePathForId(legacy, slot.Id), "the next start reads the chosen save");
        Console.WriteLine("PASS era move guards: pending match, open reward and open pack leave the file untouched");
    }

    private static string Progress(LocalProfile save)
    {
        var p = save.Ledger;
        return string.Join("|", save.Ladder.StarIndex, save.WildLadder.StarIndex, p.CasualRating, p.WildCasualRating,
            save.LadderSeason(), save.LadderSeason(LocalProfile.WildFormat), p.StandardSeasonResetMatch, p.WildSeasonResetMatch,
            p.SeasonCashIns.Count, p.RewardTrack?.Xp, p.ClaimedStandardStarter,
            string.Join(",", p.RewardTrack?.Claimed ?? new List<int>()),
            string.Join(",", save.Quests().Select(q => q.Id + ":" + q.Progress)),
            string.Join(",", p.LadderState?.FloorsRewarded ?? new List<string>()));
    }

    private static void PlayAcrossEras(string root)
    {
        string path, wild;
        using (var setup = RewardTrackChecks.Open(Path.Combine(root, "journey"), out path))
        {
            setup.ClaimStarter("player-core-mage");
            var deck = LocalDecks.Get("mage");
            setup.CommitChange(p => {
                foreach (var card in deck.CardIds.Where(id => !LocalCardCatalog.IsCore(id)).GroupBy(id => id))
                {
                    p.Collection.RemoveAll(c => c.Id == card.Key);
                    p.Collection.Add(new LocalCardCount { Id = card.Key, Count = card.Count(), Acquired = card.Count() });
                }
                return true;
            });
            wild = "custom:" + setup.CreateDraftFromCode("Wild", "HERO_08", deck.CardIds, null, LocalProfile.WildFormat).Id;
        }
        var eras = new[] { (Today, Violet), ("cataclysm", Cataclysm) };
        var states = new Dictionary<string, string>();
        int total = 0, seasonBack = 0;
        string skin = null;
        var awardedBacks = new HashSet<string>();
        for (int turn = 0; turn < 30; turn++)
        foreach (var (era, patch) in eras)
        {
            string format = era == Today && turn % 2 == 1 ? null : patch;
            using (var from = new LocalProfile(path)) from.MoveTo(format);
            using (var active = new LocalProfile(path))
            {
                Check(active.Format == format && active.ActiveEra == Id(era) && active.History.Count == total,
                    "format and shared history after move " + total);
                if (states.TryGetValue(era, out string expected))
                    Check(Progress(active) == expected, era + " restores its rank, season, quests, track and starter on turn " + turn);
                else
                {
                    Check(active.TrackLevel(Id(era)) == 1 && active.Ladder.StarIndex == 0 && active.WildLadder.StarIndex == 0
                        && QuestChecks.Six(active).All(q => q.Progress == 0) && active.StarterGroupClaimed(false) == (era == Today),
                        era + " starts fresh");
                }
                bool side = turn % 3 == 2;
                string mode = turn == 27 ? CasualRules.Mode : turn == 29 ? CasualRules.WildMode : side ? CasualRules.WildRanked : null;
                active.BeginLaunch(side ? wild : "mage", "priest", total + 1, null, null, null, null, mode, _ => { });
            }
            using (var waiting = new LocalProfile(path))
            {
                Check(waiting.Pending.EraId == Id(era), "pending match tagged for " + era);
                int xp = waiting.Ledger.RewardTrack?.Xp ?? 0;
                var result = turn >= 25 && era == Today ? "Lost" : "Won";
                var match = waiting.Settle(waiting.Pending.Id, result, 12, false, RewardTrackChecks.FullGame);
                Check(match.EraId == Id(era) && match.Track.XpBefore == xp && waiting.Ledger.RewardTrack.Xp == xp + match.Track.XpGained,
                    era + " pays only its own track");
                foreach (var tier in match.TierRewards ?? new List<LocalTierReward>())
                {
                    var pack = tier.Grants.Single(g => g.Kind == LocalTierGrantKind.Pack);
                    Check(pack.Ref == FairPackRules.Standard && pack.Count == TrackQuestRules.Current.ForMilestone(tier.MilestoneId).StandardPacks,
                        "one Standard pack grant per ranked quest in " + era);
                    foreach (var grant in tier.Grants)
                    {
                        Check(grant.Kind == LocalTierGrantKind.Pack || grant.Kind == LocalTierGrantKind.CardBack || grant.Kind == LocalTierGrantKind.Trophy || grant.Kind == LocalTierGrantKind.LegendDeck,
                            "only packs and ranked identity rewards for ranks");
                        if (grant.Kind == LocalTierGrantKind.CardBack)
                            Check(grant.Count == 1 && awardedBacks.Add(grant.Ref), tier.MilestoneId + " card back paid twice");
                    }
                }
            }
            using (var paid = new LocalProfile(path))
            {
                var match = paid.History.Last();
                var shown = LocalResultsReceipt.FromHistory(paid.History, match);
                int ranked = paid.History.Count(m => m.Mode == match.Mode && m.EraId == match.EraId);
                Check(!ArenaRules.IsRanked(match.Mode) || shown.LifetimeGamesAfter == ranked, "the results screen counts its own era");
                total++;
                Check(match.EraId == Id(era) && paid.History.Count == total, "saved receipt " + total);
                paid.AcknowledgeRewardPresentation(match.Id);
                if (turn == 12 && era == Today)
                {
                    Check(paid.ClaimTrackLevel(2), "one local claim");
                    skin = paid.RewardTrackView().Levels.Single(l => l.Level == 5).Cosmetic.HeroSkin;
                    Check(skin != null && paid.ClaimTrackCosmetic(5), "claim a skin in Violet Hold");
                }
                if (turn == 21 && era == "cataclysm")
                {
                    seasonBack = LocalShop.HistoricalBonusBacks.First(id => !paid.OwnsCardBack(id));
                    var chest = paid.CashInRank(cardBackId: seasonBack);
                    Check(chest.ResetMatchCount == paid.RankedHistory.Count && paid.LadderSeason() == 2 && paid.WildLadder.StarIndex > 0,
                        "season counts only Cataclysm Standard matches and leaves Wild alone");
                }
                states[era] = Progress(paid);
            }
        }
        using var final = new LocalProfile(path);
        var history = final.History;
        foreach (var (era, patch) in eras)
        {
            final.MoveTo(patch);
            Check(final.OwnsHeroSkin(skin) && final.OwnsCardBack(seasonBack), "parked cosmetics stay owned in " + era);
            Check(final.RewardTrackView().Levels.Single(l => l.Level == 5).CosmeticClaimed == (era == Today),
                "skin claim belongs only to Violet Hold");
            var played = history.Where(m => m.EraId == Id(era)).ToList();
            Check(played.Count == 30 && final.RankedHistory.Count == 19 && final.WildRankedHistory.Count == 9 &&
                final.CasualHistory.Count == 1 && final.WildCasualHistory.Count == 1, era + " local histories");
            Check(Progress(final) == states[era] && final.LadderSeason() == (era == "cataclysm" ? 2 : 1)
                && final.SeasonCashIns.Count == (era == "cataclysm" ? 1 : 0), era + " isolated season");
            var silver = played.Where(m => m.Mode == null && m.Track.Quests.Contains("ladder-silver-10")).Single();
            int index = silver.Track.Quests.IndexOf("ladder-silver-10");
            Check(silver.Track.QuestXpAmounts[index] == 0 && silver.TierRewards.Single(t => t.MilestoneId == "floor:silver-10")
                .Grants.Single(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == FairPackRules.Standard).Count == 20,
                "Silver 10 grants 20 Standard packs in " + era);
        }
        var silverBacks = history.Where(m => m.Mode == null).SelectMany(m => m.TierRewards)
            .Where(t => t.MilestoneId == "floor:silver-10").SelectMany(t => t.Grants)
            .Where(g => g.Kind == LocalTierGrantKind.CardBack).ToList();
        Check(silverBacks.Count == 1 && final.Ledger.OwnedCardBacks.Count(id => id.ToString() == silverBacks[0].Ref) == 1,
            "Silver 10 card back paid only once across eras");
        Console.WriteLine("PASS 60 interleaved matches with reloads, two ladders and tracks, Casual, Wild, quests, one season reset and one Silver 10 card back");
    }

    private static void LegendOne(string root)
    {
        string path = Path.Combine(root, "legend", "profile.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var options = new ProfileOptions { StartLegendOne = true, LegendRating = 3000 };
        using (var save = new LocalProfile(path, options))
        {
            save.PersistNewProfile(options);
            save.MoveTo(Cataclysm);
            Check(save.Ladder.StarIndex == LadderRules.LegendIndex && save.Ledger.Trophies.Count == 0, "a Legend #1 save starts there in every era");
            RewardTrackChecks.Play(save, "mage", "Won");
            Check(!save.History.Last().TierRewards.Any(tier => tier.MilestoneId.StartsWith("floor:")), "its floors aren't paid twice");
            save.MoveTo(null);
        }
        new LocalProfile(path, options).Dispose();
    }

    private static void NewSaves(string root)
    {
        string legacy = Path.Combine(root, "new", "profile.xml");
        Directory.CreateDirectory(Path.GetDirectoryName(legacy));
        foreach (string format in new[] { null, Cataclysm, Violet })
            foreach (bool cheats in new[] { false, true })
            {
                var options = new ProfileOptions { AllCards = cheats, AllDecks = cheats, AllCosmetics = cheats, StartLegendOne = cheats, LegendRating = cheats ? 3000 : 0 };
                string path = ProfileCatalog.ProfilePathForId(legacy, ProfileCatalog.Create(legacy, format + " " + cheats, options, false, format).Id);
                Check(EraStartup.ReadFormat(path) == format, "the next start reads where the new save begins");
                string expected;
                using (var save = new LocalProfile(path, options))
                {
                    Check(save.Format == format && save.ActiveEra == LocalCardCatalog.EraOf(format) && save.Ledger.OtherEras.Count == 0
                        && save.MovedFrom == null && save.Welcome != null, "a new save at " + format);
                    Check(save.Ladder.StarIndex == (cheats ? LadderRules.LegendIndex : 0), "its rank at " + format);
                    Check(EraHistory.Entries.All(entry => save.HasVisited(Id(entry.Era.Id == "violet-hold" ? Today : entry.Era.Id)) == (EraHistory.Entry(format ?? EraHistory.Today) == entry)),
                        "a new save at " + format + " has been in its own era only");
                    expected = Progress(save);
                    save.MoveTo(format == Cataclysm ? null : Cataclysm);
                    Check(save.Ladder.StarIndex == (cheats ? LadderRules.LegendIndex : 0), "the rank of the next era");
                    save.MoveTo(format);
                    Check(Progress(save) == expected, "a visit changed the era the save began in");
                }
                new LocalProfile(path, options).Dispose();
            }
        bool refused = false;
        try { ProfileCatalog.Create(legacy, "Unknown", new ProfileOptions(), false, "no-such-patch"); }
        catch (ArgumentException) { refused = true; }
        Check(refused && ProfileCatalog.List(legacy).All(slot => slot.Name != "Unknown"), "an unknown patch makes no save");
        Check(EraHistory.PatchOf(null, EraHistory.Entries.Last()) == EraHistory.Today && EraHistory.PatchOf(null, EraHistory.Entries.First()) == Cataclysm,
            "the starting points offered");
    }

    private static void Tracks(string root)
    {
        using var save = RewardTrackChecks.Open(Path.Combine(root, "tracks"), out _);
        var today = save.RewardTrackView();
        save.MoveTo(Violet);
        Check(save.RewardTrackView().Contents == today.Contents, "a past patch of today's era has today's track");
        save.MoveTo(Cataclysm);
        var view = save.RewardTrackView();
        var era = SabberStoneCore.Loader.CampaignFormats.Current.FormatById[LocalCardCatalog.LastFormatOf("cataclysm")];
        var cards = view.Levels.Where(l => l.Cosmetic != null).SelectMany(l => l.Cosmetic.Cards).ToList();
        Check(cards.Count > 0 && cards.All(card => era.SetOf(card.Id) == era.NewestSet), "the track pays its era's cards");
        save.MoveTo("cataclysm-35.6.2");
        Check(save.RewardTrackView().Contents == view.Contents, "a track is the same at every patch of its era");
        var claim = save.BeginClaimTrackLevel(1, out var packs);
        save.FinishProfileWrite(claim, claim.Task.GetAwaiter().GetResult());
        Check(packs.PackType == era.NewestSet, "the first pack is its era's");
        save.CommitChange(p => p.RewardTrack.Xp = RewardTrackRules.Current.TotalXpAt(101) - 1);
        var match = RewardTrackChecks.Play(save, "mage", "Won");
        Check(match.Track.LevelCards.Any() && match.Track.LevelCards.All(c => era.SetOf(c.Id) == era.NewestSet), "the bonus card is its era's");
        Console.WriteLine("PASS each era's track pays that era's cards and packs");
    }

    private static void Invitations(string root)
    {
        using var save = RewardTrackChecks.Open(Path.Combine(root, "invitations"), out var path);
        var today = save.RewardTrackView();
        Check(today.Levels.All(level => level.Reward.Invitation == null), "today's track leads nowhere");
        save.MoveTo(Cataclysm);
        var view = save.RewardTrackView();
        var offers = SabberStoneCore.Loader.CampaignFormats.Eras.First().Offers;
        Check(view.Contents != today.Contents && offers.Count == 8 && view.Levels.Where(level => level.Reward.Invitation != null)
            .Select(level => (level.Level, level.Reward.Invitation)).SequenceEqual(offers.Select(offer => (offer.Level, offer.To))), "each offer of the era is a level of its track");
        foreach (var offer in offers)
        {
            var usual = RewardTrackRules.Current.RewardAt(offer.Level);
            Check(usual.Gold + usual.Dust > 0 && usual.Packs == 0, "an invitation replaces gold or dust, level " + offer.Level);
        }
        save.CommitChange(p => p.RewardTrack = new LocalRewardTrack { Xp = RewardTrackRules.Current.TotalXpAt(12) });
        int gold = save.Gold, packs = Packs(save, FairPackRules.Standard);
        var claim = save.BeginClaimTrackLevel(12, out var paid);
        save.FinishProfileWrite(claim, claim.Task.GetAwaiter().GetResult());
        Check(paid.Invitation == "cataclysm-35.0.3" && save.Gold == gold && Packs(save, FairPackRules.Standard) == packs + 20, "an invitation pays 20 Standard packs");
        Check(save.BeginClaimTrackLevel(12, out _) == null, "an invitation pays once");
        save.MoveTo("cataclysm-35.6.2");
        Check(save.BeginClaimTrackLevel(12, out _) == null, "also at another patch of its era");
        Console.WriteLine("PASS a past era's track leads to its next patches and pays packs there");
    }

    private static int Packs(LocalProfile save, string type) => save.Ledger.UnopenedPacks.Where(pack => pack.PackType == type).Sum(pack => pack.Count);

    private static void WhatAMoveLeaves(string root)
    {
        using var save = RewardTrackChecks.Open(Path.Combine(root, "moved"), out var path);
        Check(save.MovedFrom == null && save.BeginAcknowledgeMove() == null, "nothing to tell before a move");
        save.MoveTo(Cataclysm);
        Check(save.MovedFrom == "" && System.Xml.Linq.XDocument.Load(path).Root.Element("MovedFrom") != null, "the save remembers that it came from today's game");
        save.AcknowledgeMove();
        Check(save.MovedFrom == null, "told once");
        save.MoveTo("cataclysm-35.0.3");
        Check(save.MovedFrom == Cataclysm, "a move between past patches");
        Console.WriteLine("PASS a move is told once");
    }
}
