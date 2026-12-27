using System.Xml.Serialization;

internal static class AdventureFeatChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Run(string root)
    {
        RewardTextChecks();
        DalaranHeistChecks(root);
        DalaranHeistLiveChecks(root);
        TombsOfTerrorChecks(root);
        TombsOfTerrorLiveChecks(root);
        LegacyV30MigrationChecks(root);
        CoopChecks(root);
        Console.WriteLine("PASS Adventure & Co-op feats: Dalaran Heist (20), Tombs of Terror (16), Couch Co-op (1), V30 migration, rewards, skins, backs, debug exclusions, tie/escape rules, toasts, and paused hiding");
    }

    private static void RewardTextChecks()
    {
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("dalaran-heist-clear-mage"))
            .Contains("1 Rise of Shadows pack", StringComparison.Ordinal), "Dalaran pack text");
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("tombs-of-terror-finale-tekahn"))
            .Contains("3 Saviors of Uldum packs", StringComparison.Ordinal), "Tombs pack text");
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("dungeon-run-all-classes"))
            .Contains("5 Kobolds & Catacombs packs", StringComparison.Ordinal), "Dungeon Run pack text");
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("monster-hunt-all-heroes"))
            .Contains("4 The Witchwood packs", StringComparison.Ordinal), "Monster Hunt pack text");
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("coop-nefarian-rises"))
            .Contains("2 Wild packs", StringComparison.Ordinal), "Co-op pack text");
    }

    private static void DalaranHeistChecks(string root)
    {
        string path = Path.Combine(root, "dalaran-heist-feats.xml");
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        void Write(LocalProfileData data) { using var stream = File.Create(path); serializer.Serialize(stream, data); }
        LocalProfileData Read() { using var stream = File.OpenRead(path); return (LocalProfileData)serializer.Deserialize(stream)!; }
        LocalAchievementFeats Feats(LocalProfile profile) => LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot());

        LocalProfileData debugData;
        using (var profile = new LocalProfile(path))
        {
            Check(profile.FeatsSnapshot().DalaranHeistFeatUnlocks.Count == 0, "Fresh profile has no Dalaran feats");
            debugData = profile.FeatsSnapshot();
        }
        debugData.Runs.Add(new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 1, Bosses = 8 } },
            ChapterProgress = new() { new LocalRunChapterProgress { ChapterId = "dalaran-bank", Cleared = true } },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "DALA_Rakanishu", ChapterId = "dalaran-bank", DebugRun = true,
                BossesDefeated = 8,
                BossesFought = Enumerable.Range(1, 8).Select(i => "b" + i).Append("b8").ToList(),
                Defeated = Enumerable.Range(1, 8).Select(i => "b" + i).ToList()
            }
        });
        Write(debugData);
        using (var profile = new LocalProfile(path))
            Check(profile.FeatsSnapshot().DalaranHeistFeatUnlocks.Count == 0 && !profile.OwnsHeroSkin("DALA_Rakanishu"),
                "Debug Dalaran Heist clear earns no feats or skins");

        // One clean Normal Kirin Tor Citadel clear (12 rounds!) with a tie as Mage + all 9 heroes + all 5 chapters on Normal + Heroic.
        var normalSlot = new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = DalaranHeistAchievements.Heroes.Select(h => new LocalRunClassWins {
                Class = h.Class, Runs = h.Class == "MAGE" ? 3 : 1, Bosses = h.Class == "MAGE" ? 28 : 8
            }).ToList(),
            ChapterProgress = DalaranHeistAchievements.Chapters.Select(c => new LocalRunChapterProgress {
                ChapterId = c.Id, Cleared = true
            }).ToList(),
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "DALA_Rakanishu", ChapterId = "kirin-tor-citadel", DebugRun = false,
                BossesDefeated = 12,
                BossesFought = Enumerable.Range(1, 12).Select(i => "b" + i).Append("b12").ToList(),
                Defeated = Enumerable.Range(1, 12).Select(i => "b" + i).ToList()
            }
        };
        var heroicSlot = new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Heroic,
            Wins = new() { new LocalRunClassWins { Class = "ROGUE", Runs = 5, Bosses = 44 } },
            ChapterProgress = DalaranHeistAchievements.Chapters.Select(c => new LocalRunChapterProgress {
                ChapterId = c.Id, Cleared = true
            }).ToList()
        };
        var fullData = Read();
        fullData.Runs = new() { normalSlot, heroicSlot };
        Write(fullData);

        using (var profile = new LocalProfile(path))
        {
            var earned = profile.FeatsSnapshot().DalaranHeistFeatUnlocks.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.SetEquals(DalaranHeistAchievements.Feats().Select(f => f.Id)),
                "All 20 Dalaran Heist feats unlock across Normal/Heroic clears, including 12-round tie");
            Check(profile.OwnsCardBack(168) && profile.OwnsCardBack(169), "Dalaran Heist unlocks card backs 168 and 169");
            Check(DalaranHeistAchievements.Heroes.All(h => profile.OwnsHeroSkin(h.HeroSkin)),
                "All 9 Dalaran Heist henchmen hero skins unlocked");
            Check(new[] { "TB_EVILBRM_LazulH", "TB_EVILBRM_BoomH", "TB_EVILBRM_RafaamH", "DALA_BOSS_60h" }.All(profile.OwnsHeroSkin),
                "All 3 E.V.I.L. villains and Archmage Khadgar hero skins unlocked");
            Check(profile.PackInventory.Where(p => p.PackType == "DALARAN").Sum(p => p.Count) == 29,
                "Dalaran Heist feats grant expected total Rise of Shadows packs");
            var feats = Feats(profile);
            Check(feats.Categories.Single(c => c.Id == "modes").Subcategories.Any(s => s.Id == "dalaran-heist"),
                "Journal exposes Dalaran Heist subcategory under Modes");
            Check(profile.ClaimFeat(DalaranHeistAchievements.AllChapters) && !profile.ClaimFeat(DalaranHeistAchievements.AllChapters),
                "Dalaran Heist feat claims once");
        }

        // Paused Dalaran Heist hides its feats without losing rows.
        DungeonRunFeatChecks.WhilePaused(DalaranHeistAchievements.Mode, () =>
        {
            using var profile = new LocalProfile(path);
            var feats = Feats(profile);
            Check(feats.All.All(f => !DalaranHeistAchievements.IsFeat(f.Id))
                && profile.FeatsSnapshot().DalaranHeistFeatUnlocks.Count == 20,
                "Paused Dalaran Heist hides feats while retaining saved rows");
        });
    }

    private static void TombsOfTerrorChecks(string root)
    {
        string path = Path.Combine(root, "tombs-feats.xml");
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        void Write(LocalProfileData data) { using var stream = File.Create(path); serializer.Serialize(stream, data); }
        LocalProfileData Read() { using var stream = File.OpenRead(path); return (LocalProfileData)serializer.Deserialize(stream)!; }

        LocalProfileData finaleOnly;
        using (var profile = new LocalProfile(path))
        {
            Check(profile.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Count == 0, "Fresh profile has no Tombs feats");
            finaleOnly = profile.FeatsSnapshot();
        }

        // Regression guard: clearing Sanctum of the Sun (FixedClass=MAGE, Hero=ULDA_Explorers) MUST unlock Tekahn
        // and NOT falsely award Reno Jackson's Mage Explorer clear feat.
        finaleOnly.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 1, Bosses = 1 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = TombsOfTerrorAchievements.FinaleChapter, Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Explorers", ChapterId = TombsOfTerrorAchievements.FinaleChapter, DebugRun = false,
                BossesDefeated = 1,
                BossesFought = new() { "ulda-boss-67h" }, Defeated = new() { "ulda-boss-67h" }
            }
        });
        Write(finaleOnly);
        using (var profile = new LocalProfile(path))
        {
            var earned = profile.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.Contains("tombs-of-terror-finale-tekahn") && profile.OwnsHeroSkin("ULDA_BOSS_67h"),
                "Clearing Finale unlocks Tekahn Plague Lord feat and skin");
            Check(!earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE")) && !profile.OwnsHeroSkin("ULDA_Reno"),
                "Clearing Finale as ULDA_Explorers (FixedClass=MAGE) must NOT unlock Reno Jackson's Mage feat or skin");
        }

        // Full Normal + Heroic completion across all 4 Explorers and all 5 Plague Lords.
        var full = Read();
        full.Runs = new() {
            new LocalRunSlot {
                Definition = TombsOfTerrorAchievements.Mode,
                Difficulty = RunDifficulty.Normal,
                Wins = TombsOfTerrorAchievements.Explorers.Select(e => new LocalRunClassWins {
                    Class = e.Class, Runs = e.Class == "DRUID" ? 3 : 1, Bosses = e.Class == "DRUID" ? 24 : 8
                }).ToList(),
                Counters = TombsOfTerrorAchievements.Explorers.Select(e => new LocalRunCounter {
                    HeroId = e.HeroId, CounterId = "chapter-clears", Value = e.Class == "DRUID" ? 3 : 1
                }).ToList(),
                ChapterProgress = TombsOfTerrorAchievements.PlagueLords.Select(lord => new LocalRunChapterProgress {
                    ChapterId = lord.ChapterId, Cleared = true,
                    ClearLoadouts = lord.ChapterId == TombsOfTerrorAchievements.FinaleChapter
                        ? new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                        : TombsOfTerrorAchievements.Explorers.Select(e => new LocalRunClearLoadout { HeroId = e.HeroId }).ToList()
                }).ToList(),
                Run = new LocalRunRecord {
                    DefinitionVersion = 1, Status = "Won", HadTie = true,
                    Class = "DRUID", Hero = "ULDA_Elise", ChapterId = "lost-city", DebugRun = false,
                    BossesDefeated = 8,
                    BossesFought = Enumerable.Range(1, 8).Select(i => "b" + i).Append("b8").ToList(),
                    Defeated = Enumerable.Range(1, 8).Select(i => "b" + i).ToList()
                }
            },
            new LocalRunSlot {
                Definition = TombsOfTerrorAchievements.Mode,
                Difficulty = RunDifficulty.Heroic,
                Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 5, Bosses = 33 } },
                ChapterProgress = TombsOfTerrorAchievements.PlagueLords.Select(lord => new LocalRunChapterProgress {
                    ChapterId = lord.ChapterId, Cleared = true
                }).ToList()
            }
        };
        Write(full);
        using (var profile = new LocalProfile(path))
        {
            var earned = profile.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.SetEquals(TombsOfTerrorAchievements.Feats().Select(f => f.Id)),
                "All 16 Tombs of Terror feats unlock across Normal/Heroic clears");
            Check(profile.OwnsCardBack(178) && profile.OwnsCardBack(179), "Tombs of Terror unlocks card backs 178 and 179");
            Check(TombsOfTerrorAchievements.Explorers.All(e => profile.OwnsHeroSkin(e.HeroId)),
                "All 4 Explorer hero skins unlocked");
            Check(TombsOfTerrorAchievements.PlagueLords.All(l => profile.OwnsHeroSkin(l.HeroSkin)),
                "All 5 Plague Lord hero skins unlocked");
            var feats = LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot());
            Check(feats.Categories.Single(c => c.Id == "modes").Subcategories.Any(s => s.Id == "tombs-of-terror"),
                "Journal exposes Tombs of Terror subcategory under Modes");
        }
    }

    private static RunState PlayChapterToWin(LocalProfile profile, RunEngine engine, string chapterId, string cls, string hero,
        long seed, bool debugFirstFight = false, bool tieFirstFight = false, bool escapeNonLord = false, bool tieFinalBoss = false)
    {
        var chapter = engine.Definition.Chapter(chapterId) ?? throw new Exception("Missing chapter: " + chapterId);
        int scenario = chapter.Mission(engine.Difficulty);
        RunLoadout loadout = null;
        IReadOnlyList<string> starterDeck = null;
        if (engine.Definition.Id == TombsOfTerrorAchievements.Mode && !TombsCampaign.IsFinale(chapter))
        {
            var explorer = TombsCampaign.Explorers.Single(e => e.Hero == hero && e.Class == cls);
            starterDeck = new[] { explorer.RandomMarker };
            loadout = TombsCampaign.BuildLoadout(hero, engine.Difficulty, explorer.FirstDeck, starterDeck,
                explorer.Powers[0], explorer.Treasures[0]);
        }
        var state = profile.StartRun(engine, cls, hero, seed, scenario: scenario, loadout: loadout, starterDeck: starterDeck);
        int totalRounds = engine.Definition.RoundsFor(chapterId).Count;
        bool didEscape = false, didTieFinal = false;
        while (state.Status == RunStatus.Active)
        {
            if (state.Offer != null)
            {
                state = profile.ChooseRunReward(engine, 0);
                continue;
            }
            var fight = profile.BeginRunFight(engine);
            if (state.PendingTavernId != null)
            {
                state = profile.ResolveRunFight(engine, fight.Id, RunFightResult.Won);
                continue;
            }
            if (escapeNonLord && !didEscape && state.Round == 1 && state.Round < totalRounds)
            {
                didEscape = true;
                state = profile.ResolveRunFight(engine, fight.Id, RunFightResult.Escaped);
                continue;
            }
            if (tieFinalBoss && !didTieFinal && state.Round == totalRounds)
            {
                didTieFinal = true;
                state = profile.ResolveRunFight(engine, fight.Id, RunFightResult.Tied);
                continue;
            }
            bool tieNow = tieFirstFight && state.Round == 1 && state.BossesFought.Count == 1;
            bool debugNow = debugFirstFight && state.Round == 1;
            state = profile.ResolveRunFight(engine, fight.Id, tieNow ? RunFightResult.Tied : RunFightResult.Won,
                out _, debugFight: debugNow);
        }
        Check(state.Status == RunStatus.Won, "Expected chapter clear for " + chapterId);
        profile.MarkRunEndSeen(engine);
        return state;
    }

    private static void DalaranHeistLiveChecks(string root)
    {
        var definition = ShippedRuns.Enabled(DalaranHeistAchievements.Mode);
        var engine = new RunEngine(RunAdmission.Evaluate(definition, _ => true, _ => true));
        string path = Path.Combine(root, "dalaran-heist-live.xml");
        LocalAchievementFeats Feats(LocalProfile profile) => LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot());
        HashSet<string> Earned(LocalProfile profile) =>
            profile.FeatsSnapshot().DalaranHeistFeatUnlocks.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);

        using var profile = new LocalProfile(path);
        // Debug-clear Chapter 1 (dalaran-bank), then clean-clear Chapter 2 (violet-hold) with a tie.
        PlayChapterToWin(profile, engine, "dalaran-bank", "MAGE", "DALA_Rakanishu", 101, debugFirstFight: true);
        Check(Earned(profile).Count == 0 && !profile.OwnsHeroSkin("DALA_Rakanishu"),
            "Live debug Dalaran Heist clear earns no feats or skins");

        PlayChapterToWin(profile, engine, "violet-hold", "MAGE", "DALA_Rakanishu", 102, tieFirstFight: true);
        var earned = Earned(profile);
        Check(earned.Contains(DalaranHeistAchievements.ChapterFeat("violet-hold"))
            && earned.Contains(DalaranHeistAchievements.HeroFeat("MAGE"))
            && earned.Contains(DalaranHeistAchievements.AfterTie)
            && earned.Contains("dalaran-heist-chapter-violet-hold"),
            "Live clean Violet Hold clear after tie unlocks chapter, hero, and tie feats");
        Check(!earned.Contains(DalaranHeistAchievements.ChapterFeat("dalaran-bank")),
            "Mixed debug+clean Dalaran Heist clears must NOT leak debug-cleared dalaran-bank");
        Check(profile.OwnsHeroSkin("DALA_Rakanishu") && profile.OwnsHeroSkin("TB_EVILBRM_LazulH"),
            "Live clean Violet Hold clear grants Rakanishu and Madame Lazul skins");

        var feats = Feats(profile);
        Check(feats.Find(DalaranHeistAchievements.AllChapters).Progress == 1
            && feats.Find(DalaranHeistAchievements.AllHeroes).Progress == 1
            && feats.Find(DalaranHeistAchievements.HeroicAllChapters).Progress == 0
            && feats.Find(DalaranHeistAchievements.ThreeClears).Progress == 1,
            "Dalaran Heist RawProgress tracks clean chapter/hero/heroic/three-clear counts");

        string firstNotice = profile.PendingNonMatchAchievementNoticeId;
        Check(firstNotice != null && DalaranHeistAchievements.IsFeat(firstNotice)
            && profile.AcknowledgeNonMatchAchievementNotice(firstNotice)
            && profile.PendingNonMatchAchievementNoticeId != firstNotice,
            "Dalaran Heist non-match toast queue acknowledges one feat at a time");
    }

    private static void TombsOfTerrorLiveChecks(string root)
    {
        var definition = ShippedRuns.Enabled(TombsOfTerrorAchievements.Mode);
        var engine = new RunEngine(RunAdmission.Evaluate(definition, _ => true, _ => true));
        LocalAchievementFeats Feats(LocalProfile profile) => LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot());
        HashSet<string> Earned(LocalProfile profile) =>
            profile.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);

        // 1) Escape tavern replaces boss (BossesFought.Count > Defeated.Count) without a tie: must NOT unlock AfterTie.
        string escapePath = Path.Combine(root, "tombs-escape-live.xml");
        using (var profile = new LocalProfile(escapePath))
        {
            var run = PlayChapterToWin(profile, engine, "lost-city", "MAGE", "ULDA_Reno", 201, escapeNonLord: true);
            Check(run.BossesFought.Count > run.Defeated.Count && !run.HadTie,
                "Escape run appended a replacement boss without setting HadTie");
            var earned = Earned(profile);
            Check(earned.Contains("tombs-of-terror-lord-vesh")
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE")),
                "Clean Lost City clear unlocks Vesh and Reno feats");
            Check(!earned.Contains(TombsOfTerrorAchievements.AfterTie),
                "Hearthstone escape in Tombs of Terror must NOT falsely unlock Second Chance");
            string firstNotice = profile.PendingNonMatchAchievementNoticeId;
            Check(firstNotice != null && TombsOfTerrorAchievements.IsFeat(firstNotice)
                && profile.AcknowledgeNonMatchAchievementNotice(firstNotice)
                && profile.PendingNonMatchAchievementNoticeId != firstNotice,
                "Tombs of Terror non-match toast queue acknowledges one feat at a time");
        }

        // 2) Tie against checkpointed Plague Lord keeps the same boss (BossesFought.Count == Defeated.Count): MUST unlock AfterTie.
        string lordTiePath = Path.Combine(root, "tombs-lord-tie-live.xml");
        using (var profile = new LocalProfile(lordTiePath))
        {
            var run = PlayChapterToWin(profile, engine, "lost-city", "PALADIN", "ULDA_Finley", 202, tieFinalBoss: true);
            Check(run.BossesFought.Count == run.Defeated.Count && run.HadTie,
                "Plague Lord tie kept the same boss and set HadTie");
            var earned = Earned(profile);
            Check(earned.Contains(TombsOfTerrorAchievements.AfterTie)
                && earned.Contains("tombs-of-terror-lord-vesh")
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("PALADIN")),
                "Tying a checkpointed Plague Lord and winning MUST unlock Second Chance");
        }

        // 3) Mixed debug clears (4 prerequisite chapters with Reno on lost-city, 3x on lost-city) + clean Finale clear
        //    (ULDA_Explorers, FixedClass=MAGE): must unlock Tekahn only, NEVER any debug-cleared Plague Lord, Reno, or ThreeClears,
        //    and TombsExplorerClears for Reno must stay 0.
        string mixedPath = Path.Combine(root, "tombs-mixed-live.xml");
        using (var profile = new LocalProfile(mixedPath))
        {
            for (int i = 0; i < 3; i++)
                PlayChapterToWin(profile, engine, "lost-city", "MAGE", "ULDA_Reno", 300 + i, debugFirstFight: true);
            foreach (string chapter in new[] { "scorching-dunes", "tomb-of-the-watcher", "halls-of-origination" })
                PlayChapterToWin(profile, engine, chapter, "MAGE", "ULDA_Reno", 305, debugFirstFight: true);
            Check(Earned(profile).Count == 0, "Debug Tombs clears earn no feats");

            PlayChapterToWin(profile, engine, TombsOfTerrorAchievements.FinaleChapter, "MAGE", "ULDA_Explorers", 310);
            var earned = Earned(profile);
            Check(earned.Contains("tombs-of-terror-finale-tekahn") && profile.OwnsHeroSkin("ULDA_BOSS_67h"),
                "Clean Finale clear unlocks Tekahn feat and skin");
            Check(!earned.Contains("tombs-of-terror-lord-vesh")
                && !earned.Contains("tombs-of-terror-lord-kzrath")
                && !earned.Contains("tombs-of-terror-lord-xatma")
                && !earned.Contains("tombs-of-terror-lord-icarax")
                && !earned.Contains(TombsOfTerrorAchievements.AllChapters)
                && !earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && !earned.Contains(TombsOfTerrorAchievements.ThreeClears)
                && !profile.OwnsHeroSkin("ULDA_Reno"),
                "Debug Reno clears must NOT leak into Plague Lords, AllChapters, Reno, or ThreeClears after a clean Finale win");
            var snap = profile.FeatsSnapshot();
            var tombsNormal = snap.Runs.FirstOrDefault(s => s.Definition == TombsOfTerrorAchievements.Mode && s.Difficulty == RunDifficulty.Normal);
            var tombsHeroic = snap.Runs.FirstOrDefault(s => s.Definition == TombsOfTerrorAchievements.Mode && s.Difficulty == RunDifficulty.Heroic);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, tombsHeroic, "ULDA_Reno") == 0,
                "Debug Reno chapter-clears must NOT count in TombsExplorerClears");
            var feats = Feats(profile);
            Check(feats.Find(TombsOfTerrorAchievements.AllChapters).Progress == 1
                && feats.Find(TombsOfTerrorAchievements.AllHeroes).Progress == 0
                && feats.Find(TombsOfTerrorAchievements.HeroicAllChapters).Progress == 0
                && feats.Find(TombsOfTerrorAchievements.ThreeClears).Progress == 0,
                "Tombs RawProgress excludes debug chapter, Explorer, and clear counts");
        }

        // 4) Paused Tombs of Terror hides its feats while keeping saved rows.
        DungeonRunFeatChecks.WhilePaused(TombsOfTerrorAchievements.Mode, () =>
        {
            using var profile = new LocalProfile(mixedPath);
            var feats = Feats(profile);
            Check(feats.All.All(f => !TombsOfTerrorAchievements.IsFeat(f.Id))
                && profile.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Count == 1,
                "Paused Tombs of Terror hides feats while retaining saved rows");
        });
    }

    private static void LegacyV30MigrationChecks(string root)
    {
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        void Write(string path, LocalProfileData data) { using var stream = File.Create(path); serializer.Serialize(stream, data); }

        // 1) V30 mixed debug + clean save lacks DebugCleared/DebugClear/DebugValue; V31 migration must not promote debug history.
        string mixedPath = Path.Combine(root, "v30-mixed-migration.xml");
        LocalProfileData mixed;
        using (var profile = new LocalProfile(mixedPath))
            mixed = profile.FeatsSnapshot();
        mixed.Version = 30;
        mixed.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 2, DebugRuns = 1, Bosses = 9 } },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 3 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = TombsOfTerrorAchievements.FinaleChapter, Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Explorers", ChapterId = TombsOfTerrorAchievements.FinaleChapter, DebugRun = false,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-67h" }, Defeated = new() { "ulda-boss-67h" }
            }
        });
        Write(mixedPath, mixed);
        using (var upgraded = new LocalProfile(mixedPath))
        {
            var earned = upgraded.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.Contains("tombs-of-terror-finale-tekahn") && upgraded.OwnsHeroSkin("ULDA_BOSS_67h"),
                "V30 mixed migration preserves proven clean Finale clear (Tekahn)");
            Check(!earned.Contains("tombs-of-terror-lord-vesh")
                && !earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && !earned.Contains(TombsOfTerrorAchievements.ThreeClears)
                && !upgraded.OwnsHeroSkin("ULDA_Reno"),
                "V30 mixed migration marks ambiguous historical chapter/loadout/counter progress as debug");
            var tombsNormal = upgraded.FeatsSnapshot().Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 0,
                "V30 mixed migration keeps ambiguous Reno chapter-clears at 0");
        }

        // 2) V30 pre-existing Dungeon Run / Monster Hunt / Solo Brawl unlocks receive consumable rewards exactly once on upgrade.
        string legacyPath = Path.Combine(root, "v30-consumables-backfill.xml");
        LocalProfileData legacy;
        using (var profile = new LocalProfile(legacyPath))
            legacy = profile.FeatsSnapshot();
        legacy.Version = 30;
        legacy.GoldBalance = 0;
        legacy.DustBalance = 0;
        legacy.UnopenedPacks.Clear();
        string utc = "2026-12-20T00:00:00.0000000Z";
        legacy.DungeonRunFeatUnlocks = new() {
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-clear-mage", UnlockedUtc = utc, Shown = true },
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-boss-the-darkness", UnlockedUtc = utc, Shown = true }
        };
        legacy.MonsterHuntFeatUnlocks = new() {
            new LocalMonsterHuntFeatUnlock { Id = "monster-hunt-all-heroes", UnlockedUtc = utc, Shown = true }
        };
        legacy.SoloBrawlFeatUnlocks = new() {
            new LocalSoloBrawlFeatUnlock { Id = "solo-brawls-three-clears", UnlockedUtc = utc, Shown = true }
        };
        Write(legacyPath, legacy);
        using (var upgraded = new LocalProfile(legacyPath))
        {
            Check(upgraded.StoredGoldBalance == 350 && upgraded.DustBalance == 400
                && upgraded.PackInventory.Where(p => p.PackType == "LOOTAPALOOZA").Sum(p => p.Count) == 2
                && upgraded.PackInventory.Where(p => p.PackType == "GILNEAS").Sum(p => p.Count) == 4
                && upgraded.PackInventory.Where(p => p.PackType == "WILD").Sum(p => p.Count) == 2
                && upgraded.OwnsHeroSkin("LOOTA_BOSS_49h"),
                "V30->V31 upgrade grants newly attached gold, dust, packs, and boss skin for existing unlocks");
        }
        using (var reloaded = new LocalProfile(legacyPath))
        {
            Check(reloaded.StoredGoldBalance == 350 && reloaded.DustBalance == 400
                && reloaded.PackInventory.Where(p => p.PackType == "LOOTAPALOOZA").Sum(p => p.Count) == 2
                && reloaded.PackInventory.Where(p => p.PackType == "GILNEAS").Sum(p => p.Count) == 4
                && reloaded.PackInventory.Where(p => p.PackType == "WILD").Sum(p => p.Count) == 2,
                "Reloading upgraded save does not double-grant legacy consumables");
        }
        // Only the V31 track preview missed the original adventure feat grants.
        foreach (int version in new[] { 31, 32 })
        foreach (bool preview in new[] { false, true })
        {
            string label = "v" + version + (preview ? "-track-preview" : "-released");
            string path = Path.Combine(root, label + ".xml");
            legacy.Version = version;
            legacy.RewardTrack = preview ? new LocalRewardTrack() : null;
            Write(path, legacy);
            bool pay = version == 31 && preview;
            for (int opening = 1; opening <= 2; opening++)
            {
                using var upgraded = new LocalProfile(path);
                Check(upgraded.StoredGoldBalance == (pay ? 350 : 0) && upgraded.DustBalance == (pay ? 400 : 0)
                    && upgraded.UnopenedPacks == (pay ? 8 : 0),
                    label + " legacy feat consumables on opening " + opening);
            }
        }
        legacy.RewardTrack = null;

        // 3) V30 Tombs mixed-class save: 3 clean Elise clears + 1 debug Reno clear preserve Elise progress and block Reno.
        string tombsMixedPath = Path.Combine(root, "v30-tombs-mixed-class.xml");
        LocalProfileData tombsMixed;
        using (var profile = new LocalProfile(tombsMixedPath))
            tombsMixed = profile.FeatsSnapshot();
        tombsMixed.Version = 30;
        tombsMixed.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() {
                new LocalRunClassWins { Class = "DRUID", Runs = 3, DebugRuns = 0, Bosses = 24 },
                new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 1, Bosses = 8 }
            },
            Counters = new() {
                new LocalRunCounter { HeroId = "ULDA_Elise", CounterId = "chapter-clears", Value = 3 },
                new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 1 }
            },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "scorching-dunes", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "tomb-of-the-watcher", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "halls-of-origination", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Reno", ChapterId = "halls-of-origination", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-40h" }, Defeated = new() { "ulda-boss-40h" }
            }
        });
        Write(tombsMixedPath, tombsMixed);
        for (int pass = 0; pass < 2; pass++)
        {
            using var upgraded = new LocalProfile(tombsMixedPath);
            var earned = upgraded.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = upgraded.FeatsSnapshot().Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("DRUID"))
                && earned.Contains(TombsOfTerrorAchievements.ThreeClears)
                && earned.Contains("tombs-of-terror-lord-vesh")
                && earned.Contains("tombs-of-terror-lord-kzrath")
                && earned.Contains("tombs-of-terror-lord-xatma")
                && LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Elise") == 3
                && upgraded.OwnsHeroSkin("ULDA_Elise"),
                "V30 Tombs mixed-class migration preserves clean Elise clears, ThreeClears, and Lords 1-3 (pass " + pass + ")");
            Check(!earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && !earned.Contains("tombs-of-terror-lord-icarax")
                && LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 0
                && !upgraded.OwnsHeroSkin("ULDA_Reno"),
                "V30 Tombs mixed-class migration keeps debug Reno and Lord 4 blocked (pass " + pass + ")");
        }

        // 4) V30 Dalaran mixed-class save: clean Mage bank clear preserved while debug Warrior violet-hold clear blocked.
        string dalaranMixedPath = Path.Combine(root, "v30-dalaran-mixed-class.xml");
        LocalProfileData dalaranMixed;
        using (var profile = new LocalProfile(dalaranMixedPath))
            dalaranMixed = profile.FeatsSnapshot();
        dalaranMixed.Version = 30;
        dalaranMixed.Runs.Add(new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() {
                new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 0, Bosses = 8 },
                new LocalRunClassWins { Class = "WARRIOR", Runs = 1, DebugRuns = 1, Bosses = 8 }
            },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "dalaran-bank", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "DALA_Rakanishu" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "violet-hold", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "DALA_Chu" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "WARRIOR", Hero = "DALA_Chu", ChapterId = "violet-hold", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "dala-boss-1h" }, Defeated = new() { "dala-boss-1h" }
            }
        });
        Write(dalaranMixedPath, dalaranMixed);
        using (var upgraded = new LocalProfile(dalaranMixedPath))
        {
            var earned = upgraded.FeatsSnapshot().DalaranHeistFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.Contains(DalaranHeistAchievements.ChapterFeat("dalaran-bank"))
                && earned.Contains(DalaranHeistAchievements.HeroFeat("MAGE"))
                && upgraded.OwnsHeroSkin("DALA_Rakanishu"),
                "V30 Dalaran mixed-class migration preserves clean Mage and dalaran-bank feats");
            Check(!earned.Contains(DalaranHeistAchievements.ChapterFeat("violet-hold"))
                && !earned.Contains(DalaranHeistAchievements.HeroFeat("WARRIOR"))
                && !upgraded.OwnsHeroSkin("DALA_Chu"),
                "V30 Dalaran mixed-class migration keeps debug Warrior and violet-hold feats blocked");
        }

        // 5) V30 boundary balances saturate cleanly without exceeding validation caps or overflowing.
        string capPath = Path.Combine(root, "v30-boundary-cap.xml");
        LocalProfileData atCap;
        using (var profile = new LocalProfile(capPath))
            atCap = profile.FeatsSnapshot();
        atCap.Version = 30;
        atCap.GoldBalance = int.MaxValue - 10;
        atCap.DustBalance = long.MaxValue - 10;
        atCap.UnopenedPacks.Clear();
        atCap.UnopenedPacks.Add(new LocalPackCount { PackType = FairPackRules.Standard, Count = 1000000 });
        atCap.DungeonRunFeatUnlocks = new() {
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-clear-mage", UnlockedUtc = utc, Shown = true },
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-boss-the-darkness", UnlockedUtc = utc, Shown = true }
        };
        atCap.MonsterHuntFeatUnlocks = new() {
            new LocalMonsterHuntFeatUnlock { Id = "monster-hunt-all-heroes", UnlockedUtc = utc, Shown = true }
        };
        Write(capPath, atCap);
        using (var upgraded = new LocalProfile(capPath))
            Check(upgraded.StoredGoldBalance == int.MaxValue
                && upgraded.DustBalance == long.MaxValue
                && upgraded.PackInventory.Sum(p => (long)p.Count) == 1000000,
                "V30 boundary upgrade at 1,000,000 packs saturates gold/dust/packs without failing validation");
        using (var reloaded = new LocalProfile(capPath))
            Check(reloaded.StoredGoldBalance == int.MaxValue
                && reloaded.DustBalance == long.MaxValue
                && reloaded.PackInventory.Sum(p => (long)p.Count) == 1000000,
                "Reloading saturated V31 boundary save succeeds");

        string nearCapPath = Path.Combine(root, "v30-boundary-near-cap.xml");
        LocalProfileData nearCap;
        using (var profile = new LocalProfile(nearCapPath))
            nearCap = profile.FeatsSnapshot();
        nearCap.Version = 30;
        nearCap.UnopenedPacks.Clear();
        nearCap.UnopenedPacks.Add(new LocalPackCount { PackType = FairPackRules.Standard, Count = 999999 });
        nearCap.DungeonRunFeatUnlocks = new() {
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-clear-mage", UnlockedUtc = utc, Shown = true }
        };
        nearCap.MonsterHuntFeatUnlocks = new() {
            new LocalMonsterHuntFeatUnlock { Id = "monster-hunt-all-heroes", UnlockedUtc = utc, Shown = true }
        };
        Write(nearCapPath, nearCap);
        using (var upgraded = new LocalProfile(nearCapPath))
            Check(upgraded.PackInventory.Sum(p => (long)p.Count) == 1000000
                && upgraded.PackInventory.Where(p => p.PackType == "LOOTAPALOOZA").Sum(p => p.Count) == 1,
                "V30 upgrade at 999,999 packs grants exactly 1 pack to reach 1,000,000");

        // 6) Finding 1: V30 profile at currency/pack caps with clean Dalaran/Tombs progress and NO prior feat unlocks.
        string backfillCapPath = Path.Combine(root, "v30-backfill-run-feats-cap.xml");
        LocalProfileData backfillCap;
        using (var profile = new LocalProfile(backfillCapPath))
            backfillCap = profile.FeatsSnapshot();
        backfillCap.Version = 30;
        backfillCap.GoldBalance = int.MaxValue - 10;
        backfillCap.DustBalance = long.MaxValue - 10;
        backfillCap.UnopenedPacks.Clear();
        backfillCap.UnopenedPacks.Add(new LocalPackCount { PackType = FairPackRules.Standard, Count = 1000000 });
        backfillCap.Runs.Add(new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 0, Bosses = 8 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "dalaran-bank", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "DALA_Rakanishu" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won", HadTie = true,
                Class = "MAGE", Hero = "DALA_Rakanishu", ChapterId = "dalaran-bank", DebugRun = false,
                BossesDefeated = 1, BossesFought = new() { "dala-boss-1h" }, Defeated = new() { "dala-boss-1h" }
            }
        });
        backfillCap.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "DRUID", Runs = 1, DebugRuns = 0, Bosses = 8 } },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Elise", CounterId = "chapter-clears", Value = 1 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise", HeroPowerId = "ULDA_Elise_HP1" } }
                }
            }
        });
        Write(backfillCapPath, backfillCap);
        for (int pass = 0; pass < 2; pass++)
        {
            using var upgraded = new LocalProfile(backfillCapPath);
            var snap = upgraded.FeatsSnapshot();
            Check(snap.DalaranHeistFeatUnlocks.Any(r => r.Id == DalaranHeistAchievements.ChapterFeat("dalaran-bank"))
                && snap.DalaranHeistFeatUnlocks.Any(r => r.Id == DalaranHeistAchievements.HeroFeat("MAGE"))
                && snap.TombsOfTerrorFeatUnlocks.Any(r => r.Id == "tombs-of-terror-lord-vesh")
                && snap.TombsOfTerrorFeatUnlocks.Any(r => r.Id == TombsOfTerrorAchievements.ExplorerFeat("DRUID"))
                && upgraded.StoredGoldBalance == int.MaxValue
                && upgraded.DustBalance == long.MaxValue
                && upgraded.PackInventory.Sum(p => (long)p.Count) == 1000000,
                "Capped V30 save with unawarded Dalaran/Tombs feats backfills without overflowing (pass " + pass + ")");
        }

        // 7) Finding 2a: Zero-debug Tombs slot where GrantTestUnlocks synthesized Reno loadouts/counters after 10 Finale wins.
        string synthZeroDebugPath = Path.Combine(root, "v30-tombs-zero-debug-synth.xml");
        LocalProfileData synthZeroDebug;
        using (var profile = new LocalProfile(synthZeroDebugPath))
            synthZeroDebug = profile.FeatsSnapshot();
        synthZeroDebug.Version = 30;
        synthZeroDebug.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = TombsOfTerrorAchievements.Explorers.Select(e => new LocalRunClassWins {
                Class = e.Class, Runs = 10, DebugRuns = 0, Bosses = e.Class == "MAGE" ? 10 : 80
            }).ToList(),
            Counters = new() {
                new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 10 },
                new LocalRunCounter { HeroId = "ULDA_Elise", CounterId = "chapter-clears", Value = 10 }
            },
            ChapterProgress = TombsOfTerrorAchievements.PlagueLords.Take(4).Select(lord => new LocalRunChapterProgress {
                ChapterId = lord.ChapterId, Cleared = true,
                ClearLoadouts = new() {
                    new LocalRunClearLoadout { HeroId = "ULDA_Elise", HeroPowerId = "ULDA_Elise_HP1" },
                    new LocalRunClearLoadout { HeroId = "ULDA_Finley", HeroPowerId = "ULDA_Finley_HP1" },
                    new LocalRunClearLoadout { HeroId = "ULDA_Brann", HeroPowerId = "ULDA_Brann_HP1" },
                    new LocalRunClearLoadout { HeroId = "ULDA_Reno" } // synthetic GrantTestUnlocks loadout (no HeroPowerId)
                }
            }).ToList()
        });
        Write(synthZeroDebugPath, synthZeroDebug);
        using (var upgraded = new LocalProfile(synthZeroDebugPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var earned = snap.TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(!earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 0
                && !upgraded.OwnsHeroSkin("ULDA_Reno"),
                "Zero-debug Tombs slot blocks synthetic Reno loadout and counter after 10 MAGE wins");
            Check(earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("DRUID"))
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("PALADIN"))
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("HUNTER"))
                && earned.Contains("tombs-of-terror-lord-vesh")
                && earned.Contains("tombs-of-terror-lord-kzrath")
                && earned.Contains("tombs-of-terror-lord-xatma")
                && earned.Contains("tombs-of-terror-lord-icarax"),
                "Zero-debug Tombs slot preserves real DRUID/PALADIN/HUNTER loadouts and Lords 1-4");
        }

        // 8) Finding 2b: Unbacked counter for a 0-win class must not leak through slot-wide wins.
        string unbackedPath = Path.Combine(root, "v30-tombs-unbacked-counter.xml");
        LocalProfileData unbacked;
        using (var profile = new LocalProfile(unbackedPath))
            unbacked = profile.FeatsSnapshot();
        unbacked.Version = 30;
        unbacked.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "DRUID", Runs = 3, DebugRuns = 0, Bosses = 24 } },
            Counters = new() {
                new LocalRunCounter { HeroId = "ULDA_Brann", CounterId = "chapter-clears", Value = 3 }
            },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                }
            }
        });
        Write(unbackedPath, unbacked);
        using (var upgraded = new LocalProfile(unbackedPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Brann") == 0
                && !snap.TombsOfTerrorFeatUnlocks.Any(r => r.Id == TombsOfTerrorAchievements.ExplorerFeat("HUNTER")),
                "Unbacked Brann counter with 0 HUNTER wins yields 0 clears and no Hunter feat");
        }

        // 9) Finding 3: Clean Finale followed by debug Elise run preserves Tekahn via MAGE provenance while blocking Reno/Elise.
        string finalePreservedPath = Path.Combine(root, "v30-tombs-finale-clean-mage.xml");
        LocalProfileData finalePreserved;
        using (var profile = new LocalProfile(finalePreservedPath))
            finalePreserved = profile.FeatsSnapshot();
        finalePreserved.Version = 30;
        finalePreserved.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() {
                new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 0, Bosses = 1 },
                new LocalRunClassWins { Class = "DRUID", Runs = 1, DebugRuns = 1, Bosses = 8 }
            },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = TombsOfTerrorAchievements.FinaleChapter, Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "DRUID", Hero = "ULDA_Elise", ChapterId = "lost-city", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-39h" }, Defeated = new() { "ulda-boss-39h" }
            }
        });
        Write(finalePreservedPath, finalePreserved);
        using (var upgraded = new LocalProfile(finalePreservedPath))
        {
            var earned = upgraded.FeatsSnapshot().TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            Check(earned.Contains("tombs-of-terror-finale-tekahn") && upgraded.OwnsHeroSkin("ULDA_BOSS_67h"),
                "Clean Finale with clean MAGE tally preserves Tekahn after debug Elise run");
            Check(!earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && !earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("DRUID"))
                && !earned.Contains("tombs-of-terror-lord-vesh"),
                "Clean Finale does not grant Reno or leak to debug Elise");
        }

        // 10) Finding 4a: 3 clean Reno clears + retained debug Finale preserve Reno, ThreeClears, and 3 clears while blocking Tekahn.
        string renoDebugFinalePath = Path.Combine(root, "v30-tombs-reno-debug-finale.xml");
        LocalProfileData renoDebugFinale;
        using (var profile = new LocalProfile(renoDebugFinalePath))
            renoDebugFinale = profile.FeatsSnapshot();
        renoDebugFinale.Version = 30;
        renoDebugFinale.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 4, DebugRuns = 1, Bosses = 25 } },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 3 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno", HeroPowerId = "ULDA_Reno_HP1" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = TombsOfTerrorAchievements.FinaleChapter, Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Explorers", ChapterId = TombsOfTerrorAchievements.FinaleChapter, DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-67h" }, Defeated = new() { "ulda-boss-67h" }
            }
        });
        Write(renoDebugFinalePath, renoDebugFinale);
        using (var upgraded = new LocalProfile(renoDebugFinalePath))
        {
            var snap = upgraded.FeatsSnapshot();
            var earned = snap.TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && earned.Contains(TombsOfTerrorAchievements.ThreeClears)
                && LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 3
                && !earned.Contains("tombs-of-terror-finale-tekahn"),
                "3 clean Reno clears + retained debug Finale preserve Reno/ThreeClears and block Tekahn");
        }

        // 11) Finding 4b: 10 clean Reno clears on 1 chapter + debug Elise win preserve all 10 Reno clears.
        string renoTenOneChapterPath = Path.Combine(root, "v30-tombs-reno-ten-one-chapter.xml");
        LocalProfileData renoTenOneChapter;
        using (var profile = new LocalProfile(renoTenOneChapterPath))
            renoTenOneChapter = profile.FeatsSnapshot();
        renoTenOneChapter.Version = 30;
        renoTenOneChapter.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() {
                new LocalRunClassWins { Class = "MAGE", Runs = 10, DebugRuns = 0, Bosses = 80 },
                new LocalRunClassWins { Class = "DRUID", Runs = 1, DebugRuns = 1, Bosses = 8 }
            },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 10 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno", HeroPowerId = "ULDA_Reno_HP1" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "scorching-dunes", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "DRUID", Hero = "ULDA_Elise", ChapterId = "scorching-dunes", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-38h" }, Defeated = new() { "ulda-boss-38h" }
            }
        });
        Write(renoTenOneChapterPath, renoTenOneChapter);
        using (var upgraded = new LocalProfile(renoTenOneChapterPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var earned = snap.TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 10
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && earned.Contains(TombsOfTerrorAchievements.ThreeClears)
                && earned.Contains("tombs-of-terror-lord-vesh")
                && !earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("DRUID"))
                && !earned.Contains("tombs-of-terror-lord-kzrath"),
                "10 clean Reno clears on 1 chapter + debug Elise preserve 10 Reno clears and block Elise");
        }

        // 12) Finding 5: Multi-class wins whose sum exceeds int.MaxValue must not throw OverflowException.
        string overflowPath = Path.Combine(root, "v30-tombs-win-sum-overflow.xml");
        LocalProfileData overflow;
        using (var profile = new LocalProfile(overflowPath))
            overflow = profile.FeatsSnapshot();
        overflow.Version = 30;
        overflow.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() {
                new LocalRunClassWins { Class = "DRUID", Runs = int.MaxValue - 1, DebugRuns = 0, Bosses = int.MaxValue },
                new LocalRunClassWins { Class = "MAGE", Runs = 10, DebugRuns = 1, Bosses = 80 }
            },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Elise", CounterId = "chapter-clears", Value = 1 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Elise", HeroPowerId = "ULDA_Elise_HP1" } }
                }
            }
        });
        Write(overflowPath, overflow);
        using (var upgraded = new LocalProfile(overflowPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Elise") == 1
                && snap.TombsOfTerrorFeatUnlocks.Any(r => r.Id == TombsOfTerrorAchievements.ExplorerFeat("DRUID")),
                "Multi-class win sum exceeding int.MaxValue upgrades cleanly without OverflowException");
        }

        // 13) Corrupt negative pack count must be rejected by ValidateV14 rather than masked by legacy backfill.
        string corruptPackPath = Path.Combine(root, "v30-corrupt-negative-pack.xml");
        LocalProfileData corruptPack;
        using (var profile = new LocalProfile(corruptPackPath))
            corruptPack = profile.FeatsSnapshot();
        corruptPack.Version = 30;
        corruptPack.UnopenedPacks.Add(new LocalPackCount { PackType = "LOOTAPALOOZA", Count = -1 });
        corruptPack.DungeonRunFeatUnlocks = new() {
            new LocalDungeonRunFeatUnlock { Id = "dungeon-run-clear-mage", UnlockedUtc = utc, Shown = true }
        };
        Write(corruptPackPath, corruptPack);
        bool rejected = false;
        try { using var _ = new LocalProfile(corruptPackPath); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "V30 negative pack count is still rejected instead of masked to 0 by legacy backfill");

        // 14) 3 clean + 7 debug Reno clears on 1 chapter (latest run debug, no Finale) preserve 3 clean clears.
        string mixedRenoPath = Path.Combine(root, "v30-tombs-mixed-reno.xml");
        LocalProfileData mixedReno;
        using (var profile = new LocalProfile(mixedRenoPath))
            mixedReno = profile.FeatsSnapshot();
        mixedReno.Version = 30;
        mixedReno.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 10, DebugRuns = 7, Bosses = 80 } },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 10 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno", HeroPowerId = "ULDA_Reno_HP1" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Reno", ChapterId = "lost-city", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-39h" }, Defeated = new() { "ulda-boss-39h" }
            }
        });
        Write(mixedRenoPath, mixedReno);
        using (var upgraded = new LocalProfile(mixedRenoPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var earned = snap.TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 3
                && earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && earned.Contains(TombsOfTerrorAchievements.ThreeClears),
                "3 clean + 7 debug Reno clears on 1 chapter preserve 3 clean clears, Reno, and ThreeClears");
        }

        // 15) Clean Finale + 1 retained debug Reno win preserves Tekahn while keeping Reno and lord-vesh blocked.
        string cleanFinaleDebugRenoPath = Path.Combine(root, "v30-tombs-clean-finale-debug-reno.xml");
        LocalProfileData cleanFinaleDebugReno;
        using (var profile = new LocalProfile(cleanFinaleDebugRenoPath))
            cleanFinaleDebugReno = profile.FeatsSnapshot();
        cleanFinaleDebugReno.Version = 30;
        cleanFinaleDebugReno.Runs.Add(new LocalRunSlot {
            Definition = TombsOfTerrorAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 2, DebugRuns = 1, Bosses = 9 } },
            Counters = new() { new LocalRunCounter { HeroId = "ULDA_Reno", CounterId = "chapter-clears", Value = 1 } },
            ChapterProgress = new() {
                new LocalRunChapterProgress {
                    ChapterId = TombsOfTerrorAchievements.FinaleChapter, Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Explorers" } }
                },
                new LocalRunChapterProgress {
                    ChapterId = "lost-city", Cleared = true,
                    ClearLoadouts = new() { new LocalRunClearLoadout { HeroId = "ULDA_Reno", HeroPowerId = "ULDA_Reno_HP1" } }
                }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Won",
                Class = "MAGE", Hero = "ULDA_Reno", ChapterId = "lost-city", DebugRun = true,
                BossesDefeated = 1, BossesFought = new() { "ulda-boss-39h" }, Defeated = new() { "ulda-boss-39h" }
            }
        });
        Write(cleanFinaleDebugRenoPath, cleanFinaleDebugReno);
        using (var upgraded = new LocalProfile(cleanFinaleDebugRenoPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var earned = snap.TombsOfTerrorFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            var tombsNormal = snap.Runs.Single(s => s.Definition == TombsOfTerrorAchievements.Mode);
            Check(earned.Contains("tombs-of-terror-finale-tekahn") && upgraded.OwnsHeroSkin("ULDA_BOSS_67h"),
                "Clean Finale + retained debug Reno win preserves Tekahn");
            Check(!earned.Contains(TombsOfTerrorAchievements.ExplorerFeat("MAGE"))
                && !earned.Contains("tombs-of-terror-lord-vesh")
                && LocalProfile.TombsExplorerClears(tombsNormal, null, "ULDA_Reno") == 0,
                "Clean Finale + retained debug Reno win keeps Reno and lord-vesh blocked");
        }

        // 16) Dalaran cross-difficulty clears clamp instead of wrapping int.MaxValue + 1 negative.
        string dalaranOverflowPath = Path.Combine(root, "v30-dalaran-cross-difficulty-overflow.xml");
        LocalProfileData dalaranOverflow;
        using (var profile = new LocalProfile(dalaranOverflowPath))
            dalaranOverflow = profile.FeatsSnapshot();
        dalaranOverflow.Version = 30;
        dalaranOverflow.Runs.Add(new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = int.MaxValue, DebugRuns = 0, Bosses = int.MaxValue } }
        });
        dalaranOverflow.Runs.Add(new LocalRunSlot {
            Definition = DalaranHeistAchievements.Mode,
            Difficulty = RunDifficulty.Heroic,
            Wins = new() { new LocalRunClassWins { Class = "MAGE", Runs = 1, DebugRuns = 0, Bosses = 8 } }
        });
        Write(dalaranOverflowPath, dalaranOverflow);
        using (var upgraded = new LocalProfile(dalaranOverflowPath))
        {
            var snap = upgraded.FeatsSnapshot();
            var normal = snap.Runs.Single(s => s.Definition == DalaranHeistAchievements.Mode && s.Difficulty == RunDifficulty.Normal);
            var heroic = snap.Runs.Single(s => s.Definition == DalaranHeistAchievements.Mode && s.Difficulty == RunDifficulty.Heroic);
            var earned = snap.DalaranHeistFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            Check(DalaranHeistAchievements.Clears(normal, heroic, "MAGE") == int.MaxValue
                && earned.Contains(DalaranHeistAchievements.HeroFeat("MAGE"))
                && earned.Contains(DalaranHeistAchievements.ThreeClears),
                "Dalaran cross-difficulty clears clamp at int.MaxValue and unlock Mage + ThreeClears");
        }
    }

    private static void CoopChecks(string root)
    {
        string path = Path.Combine(root, "coop-feats.xml");
        using (var profile = new LocalProfile(path))
        {
            profile.RecordCoopWin(CoopAchievements.NefarianMode, debug: true);
            Check(profile.FeatsSnapshot().CoopFeatUnlocks.Count == 0 && !profile.OwnsHeroSkin(CoopAchievements.NefarianHeroSkin),
                "Debug co-op win earns no feats or Nefarian skin");
            profile.RecordCoopWin(CoopAchievements.NefarianMode);
            Check(profile.FeatsSnapshot().CoopFeatUnlocks.Select(r => r.Id).SequenceEqual(new[] { CoopAchievements.NefarianRises })
                && profile.OwnsHeroSkin(CoopAchievements.NefarianHeroSkin)
                && profile.PackInventory.Where(p => p.PackType == "WILD").Sum(p => p.Count) == 2,
                "First clean Nefarian Rises win grants feat, Nefarian skin, and 2 Wild packs");
            Check(profile.PendingNonMatchAchievementNoticeId == CoopAchievements.NefarianRises
                && profile.AcknowledgeNonMatchAchievementNotice(CoopAchievements.NefarianRises)
                && profile.PendingNonMatchAchievementNoticeId == null,
                "Co-op feat queues and acknowledges its non-match toast notice");
            profile.RecordCoopWin(CoopAchievements.NefarianMode);
            Check(profile.FeatsSnapshot().CoopFeatUnlocks.Count == 1
                && profile.PackInventory.Where(p => p.PackType == "WILD").Sum(p => p.Count) == 2,
                "Second clean Nefarian Rises win does not duplicate feat or grant extra packs");
            Check(profile.ClaimFeat(CoopAchievements.NefarianRises) && !profile.ClaimFeat(CoopAchievements.NefarianRises),
                "Co-op feat claims once");
        }
        using (var reloaded = new LocalProfile(path))
        {
            Check(reloaded.OwnsHeroSkin(CoopAchievements.NefarianHeroSkin)
                && reloaded.FeatsSnapshot().CoopFeatUnlocks.Count == 1
                && LocalAchievementFeats.Create(reloaded.Achievements, reloaded.FeatsSnapshot())
                    .Categories.Single(c => c.Id == "modes").Subcategories.Any(s => s.Id == "couch-coop"),
                "Co-op feat, stats, skin, and Modes subcategory survive reload");
        }
    }
}
