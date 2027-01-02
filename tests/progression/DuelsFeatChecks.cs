using System.Xml.Linq;
using System.Xml.Serialization;
#if ENGINE_SOURCE
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
#endif
using EngineCards = SabberStoneCore.Model.Cards;

internal static class DuelsFeatChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { return; }
        throw new Exception("Expected rejection: " + message);
    }

    private static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    private static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    internal static void Run(string root)
    {
        CatalogAndRewardChecks();
        HistoryExtractionChecks();
        ProfessorAndFacultyChecks(root);
        CasualVsHeroicChecks(root);
        ExtracurricularChecks(root);
        IconicMomentsChecks(root);
        DebugPersistenceAndMigrationChecks(root);
        Console.WriteLine("PASS Duels Season 1 feats: 24 feats (505 pts), history fact extraction, 5-win professors + Faculty Meeting (#208), Heroic-only 12W (#216) & 12-0 (#219), extracurriculars, iconic moments (Quel'Delar forge, Early Dismissal, Dean's List, Roast Master), debug exclusion, claim/toast/reload, and V35->V36 upgrade");
    }

    private static void HistoryExtractionChecks()
    {
#if ENGINE_SOURCE
        const string sig = "PVPDR_SCH_Maget3";
        const string activeA = "LOOTA_840";
        const string activeB = "LOOTA_811";
        const string quelDelar = DuelsAchievements.ForgedQuelDelar;
        var activePool = new[] { activeA, activeB, quelDelar, sig }; // Include sig to prove signature exclusion.

        var game = new Game(new GameConfig {
            RandomSeed = 73, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList()
        });
        game.StartGame();
        void Play(string id)
        {
            var owner = game.CurrentPlayer;
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            var card = SabberStoneCore.Actions.Generic.DrawCard(owner, EngineCards.FromId(id));
            Check(game.Process(PlayCardTask.Any(owner, card)), owner.Name + " plays " + id);
        }
        // End P1 turn 1 so P2 goes and plays every treasure first; human facts must ignore opponent plays.
        Check(game.Process(EndTurnTask.Any(game.Player1)), "pass to opponent");
        foreach (string id in new[] { sig, activeA, activeB, quelDelar }) Play(id);
        var afterOpp = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(!afterOpp.PlayedSignatureTreasure && afterOpp.DistinctActiveTreasuresPlayed == 0 && !afterOpp.PlayedForgedQuelDelar,
            "Opponent playing signature, actives, and Quel'Delar must not credit human facts");

        // Pass back to P1. Play activeA TWICE -> DistinctActiveTreasuresPlayed must remain 1.
        Check(game.Process(EndTurnTask.Any(game.Player2)), "pass back to human");
        Play(activeA);
        Play(activeA);
        var afterRepeat = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(!afterRepeat.PlayedSignatureTreasure && afterRepeat.DistinctActiveTreasuresPlayed == 1 && !afterRepeat.PlayedForgedQuelDelar,
            "Playing the same Active Treasure twice counts as only 1 distinct active");

        // Play Signature Treasure -> sets PlayedSignatureTreasure but must NOT increment DistinctActiveTreasuresPlayed.
        Play(sig);
        var afterSig = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(afterSig.PlayedSignatureTreasure && afterSig.DistinctActiveTreasuresPlayed == 1 && !afterSig.PlayedForgedQuelDelar,
            "Signature Treasure sets PlayedSignatureTreasure without counting as a second Active Treasure");

        // Play a second distinct Active Treasure -> DistinctActiveTreasuresPlayed reaches 2.
        Play(activeB);
        var afterSecond = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(afterSecond.PlayedSignatureTreasure && afterSecond.DistinctActiveTreasuresPlayed == 2 && !afterSecond.PlayedForgedQuelDelar,
            "Second distinct Active Treasure advances DistinctActiveTreasuresPlayed to 2");

        // Play forged Quel'Delar -> sets PlayedForgedQuelDelar.
        Play(quelDelar);
        var afterQuel = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(afterQuel.PlayedSignatureTreasure && afterQuel.DistinctActiveTreasuresPlayed == 3
            && afterQuel.PlayedForgedQuelDelar && !afterQuel.CastRodOfRoasting && afterQuel.MaxPlayerTurns == 2,
            "Forged Quel'Delar sets PlayedForgedQuelDelar and Turn 2 reports MaxPlayerTurns=2");

        // Advance to Turn 4 (P1=4, P2=3) and then Turn 5 (P1=5, P2=4) to verify Early Dismissal boundary.
        while (DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool).MaxPlayerTurns < 4)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "advance toward turn 4");
        var atTurn4 = DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool);
        Check(atTurn4.MaxPlayerTurns == 4, "At Turn 4 boundary MaxPlayerTurns must be 4 (got " + atTurn4.MaxPlayerTurns + ")");
        // Advance through P2's Turn 4 -> still MaxPlayerTurns == 4, then P1's Turn 5 -> MaxPlayerTurns == 5.
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "pass to P2 turn 4");
        Check(DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool).MaxPlayerTurns == 4,
            "During P2 Turn 4 MaxPlayerTurns remains 4");
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "pass to P1 turn 5");
        Check(DuelsAchievements.ExtractFightFacts(game.HistoryFacts, game.Player1.Id, sig, activePool).MaxPlayerTurns == 5,
            "At P1 Turn 5 MaxPlayerTurns reaches 5");

        // Real Rod of Roasting (LOOTA_822): human casting sets CastRodOfRoasting even when Pyroblasts end the game mid-spell;
        // opponent casting must NOT credit human.
        static LocalDuelsFightFacts CastRod(int casterSeat)
        {
            var rodGame = new Game(new GameConfig {
                RandomSeed = 91, StartPlayer = casterSeat, Shuffle = false, SkipMulligan = true,
                History = true, Logging = false, FormatType = FormatType.FT_WILD,
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
                Player1Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList(),
                Player2Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList()
            });
            rodGame.StartGame();
            var owner = rodGame.CurrentPlayer;
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            var rod = SabberStoneCore.Actions.Generic.DrawCard(owner, EngineCards.FromId(DuelsAchievements.RodOfRoasting));
            Check(rodGame.Process(PlayCardTask.Any(owner, rod)), "caster plays Rod of Roasting");
            return DuelsAchievements.ExtractFightFacts(rodGame.HistoryFacts, rodGame.Player1.Id, sig, new[] { DuelsAchievements.RodOfRoasting });
        }
        var humanRod = CastRod(1);
        Check(humanRod.CastRodOfRoasting && humanRod.DistinctActiveTreasuresPlayed == 1 && humanRod.MaxPlayerTurns == 1,
            "Human casting Rod of Roasting records CastRodOfRoasting even when spell ends the match");
        var oppRod = CastRod(2);
        Check(!oppRod.CastRodOfRoasting && oppRod.DistinctActiveTreasuresPlayed == 0 && oppRod.MaxPlayerTurns == 1,
            "Opponent casting Rod of Roasting must not credit human CastRodOfRoasting");

        // Countered Rod of Roasting (Counterspell EX1_287) must NOT set CastRodOfRoasting.
        var counteredGame = new Game(new GameConfig {
            RandomSeed = 92, StartPlayer = 2, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 30).Select(EngineCards.FromId).ToList()
        });
        counteredGame.StartGame();
        counteredGame.Player2.BaseMana = 10; counteredGame.Player2.UsedMana = 0;
        var counterspell = SabberStoneCore.Actions.Generic.DrawCard(counteredGame.Player2, EngineCards.FromId("EX1_287"));
        Check(counteredGame.Process(PlayCardTask.Any(counteredGame.Player2, counterspell)), "opponent plays Counterspell");
        Check(counteredGame.Process(EndTurnTask.Any(counteredGame.Player2)), "pass to human");
        counteredGame.Player1.BaseMana = 10; counteredGame.Player1.UsedMana = 0;
        var counteredRod = SabberStoneCore.Actions.Generic.DrawCard(counteredGame.Player1, EngineCards.FromId(DuelsAchievements.RodOfRoasting));
        Check(counteredGame.Process(PlayCardTask.Any(counteredGame.Player1, counteredRod)), "human plays Rod into Counterspell");
        var afterCountered = DuelsAchievements.ExtractFightFacts(counteredGame.HistoryFacts, counteredGame.Player1.Id, sig, new[] { DuelsAchievements.RodOfRoasting });
        Check(!afterCountered.CastRodOfRoasting, "Countered Rod of Roasting must not credit Roast Master");
#endif
    }

    private static void CatalogAndRewardChecks()
    {
        var table = LocalAchievementFeatTable.Categories
            .Single(c => c.Id == "modes")
            .Subcategories.Single(s => s.Id == "duels");
        Check(table.Name == "Duels" && table.Rows.Count == 24 && table.Rows.Sum(r => r.Points) == 505,
            "Modes -> Duels must list 24 feats totalling 505 points");

        var catalog = table.Rows.Select(r => LocalAchievementCatalog.Get(r.Id)).ToArray();
        Check(catalog.All(row => row != null && DuelsAchievements.IsFeat(row.Id) && LocalAchievementCatalog.IsRunFeat(row.Id)),
            "Every Duels row must resolve as a run feat in the catalog");
        Check(catalog.Count(row => row.Reward.HeroSkinId != null) == 10
            && catalog.Count(row => row.Reward.CardBackId != 0) == 3
            && catalog.Where(row => row.Reward.ExpansionPackType == "SCHOLOMANCE").Sum(row => row.Reward.ExpansionPacks) == 22
            && catalog.Where(row => row.Reward.ExpansionPackType == "DARKMOON_FAIRE").Sum(row => row.Reward.ExpansionPacks) == 11
            && catalog.Sum(row => row.Reward.Gold) == 2050
            && catalog.Sum(row => row.Reward.Dust) == 800,
            "Duels feat reward totals must match approved economy (10 skins, 3 card backs, 22 Scholomance, 11 Darkmoon Faire, 2050g, 800d)");

        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog("duels-s1-mozaki"))
            .Contains("1 Scholomance Academy pack", StringComparison.Ordinal), "Scholomance pack reward text");
        Check(LocalAchievementPresentation.SavedRewardText(LocalAchievementGrantReceipt.FromCatalog(DuelsAchievements.Graduation))
            .Contains("3 Madness at the Darkmoon Faire packs", StringComparison.Ordinal), "Darkmoon Faire pack reward text");

        string repoRoot = TryFindRepoRoot();
        if (repoRoot != null)
        {
            string duelsPath = Path.Combine(repoRoot, "data", "runs", "duels", "duels-s1-v1.json");
            if (File.Exists(duelsPath))
            {
                NpcWorldJson.Parser = EmbeddedJson.Parse;
                var shipped = RunDefinition.Parse(File.ReadAllText(duelsPath));
                Check(shipped.Id == DuelsAchievements.Mode, "shipped Duels id matches DuelsAchievements.Mode");
                Check(shipped.ForgedTreasures.Contains(DuelsAchievements.ForgedQuelDelar), "shipped Duels forged treasure matches Quel'Delar id");
                Check(shipped.ActiveTreasuresFor("MAGE").Contains(DuelsAchievements.RodOfRoasting), "shipped Duels active pool contains Rod of Roasting");
                foreach (var hero in DuelsAchievements.Heroes)
                {
                    var cls = shipped.ClassStart(hero.Class);
                    Check(cls != null && cls.Hero == hero.HeroSkin && cls.HeroPowers.Count == DuelsAchievements.TripleMajorHeroPowersRequired,
                        "shipped Duels hero & 3 hero powers match for " + hero.Name);
                }
            }
        }
    }

    private static string TryFindRepoRoot()
    {
        for (string dir = AppContext.BaseDirectory; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "data", "runs", "duels", "duels-s1-v1.json"))) return dir;
        for (string dir = Environment.CurrentDirectory; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "data", "runs", "duels", "duels-s1-v1.json"))) return dir;
        return null;
    }

    internal static (RunDefinition Def, RunEngine Engine, DuelsMatchmaker Matchmaker) BuildFixture()
    {
        NpcWorldJson.Parser = EmbeddedJson.Parse;
        var neutralCards = new[] { "CS2_182", "CS2_189", "CS2_120", "CS2_121", "CS2_122", "EX1_015", "CS2_142", "CS2_147", "CS2_168", "CS2_172", "CS2_173", "CS2_179", "CS2_186", "CS2_187", "CS2_196" };
        string classEntries = string.Join(",\n", DuelsAchievements.Heroes.Select((h, i) => $@"    {{
      ""class"": ""{h.Class}"",
      ""hero"": ""{h.HeroSkin}"",
      ""heroPowers"": [""HP_{h.Slug}_1"", ""HP_{h.Slug}_2"", ""HP_{h.Slug}_3""],
      ""signatureTreasures"": [""SIG_{h.Slug}_1""],
      ""deck"": [""CS2_182"", ""CS2_189"", ""CS2_120""]
    }}"));
        string bucketEntries = string.Join(",\n", DuelsAchievements.Heroes.SelectMany(h => new[] {
            $@"    {{ ""id"": ""b-{h.Slug}-1"", ""title"": ""CS2_142"", ""class"": ""{h.Class}"", ""source"": ""fixture"", ""cards"": [""CS2_142"", ""CS2_147"", ""CS2_168"", ""EX1_015"", ""EX1_019"", ""EX1_066""] }}",
            $@"    {{ ""id"": ""b-{h.Slug}-2"", ""title"": ""CS2_172"", ""class"": ""{h.Class}"", ""source"": ""fixture"", ""cards"": [""CS2_172"", ""CS2_173"", ""CS2_179"", ""EX1_025"", ""EX1_046"", ""EX1_048""] }}",
            $@"    {{ ""id"": ""b-{h.Slug}-3"", ""title"": ""CS2_186"", ""class"": ""{h.Class}"", ""source"": ""fixture"", ""cards"": [""CS2_186"", ""CS2_187"", ""CS2_196"", ""EX1_055"", ""EX1_093"", ""EX1_399""] }}",
            $@"    {{ ""id"": ""b-{h.Slug}-4"", ""title"": ""CS2_197"", ""class"": ""{h.Class}"", ""source"": ""fixture"", ""cards"": [""CS2_197"", ""CS2_200"", ""CS2_201"", ""EX1_506"", ""EX1_508"", ""EX1_593""] }}"
        }));
        string duelsJson = $@"{{
  ""schema"": ""solostone.run/1"",
  ""id"": ""duels-s1"",
  ""version"": 1,
  ""name"": ""Wizard Duels Fixture"",
  ""source"": ""https://hearthstone.wiki.gg/wiki/Duels"",
  ""client"": {{ ""adventure"": 9971, ""mode"": 5, ""scenario"": 9972, ""wing"": 9973, ""serverKey"": 9974, ""clientKey"": 9975, ""board"": 1, ""bossCardBack"": 0 }},
  ""playerHealth"": {{ ""base"": 20, ""perWin"": 5, ""max"": 40, ""scalesWithMatches"": true }},
  ""fight"": {{ ""playerFirst"": false, ""bossCoin"": true }},
  ""singletonBundles"": true,
  ""duels"": {{ ""maxWins"": 12, ""maxLosses"": 3, ""rewardOnLoss"": true, ""simulatedOpponents"": true, ""startingDeckSize"": 3, ""singletonStartingDeck"": true, ""legalSets"": [2, 3], ""denylist"": [] }},
  ""rounds"": [
    {{ ""round"": 1, ""rewards"": [""passiveTreasure"", ""loot""] }},
    {{ ""round"": 2, ""rewards"": [""loot""] }},
    {{ ""round"": 3, ""rewards"": [""activeTreasure"", ""loot""] }},
    {{ ""round"": 4, ""rewards"": [""loot""] }},
    {{ ""round"": 5, ""rewards"": [""passiveTreasure"", ""loot""] }},
    {{ ""round"": 6, ""rewards"": [""loot""] }},
    {{ ""round"": 7, ""rewards"": [""activeTreasure"", ""loot""] }},
    {{ ""round"": 8, ""rewards"": [""loot""] }},
    {{ ""round"": 9, ""rewards"": [""loot""] }},
    {{ ""round"": 10, ""rewards"": [""loot""] }},
    {{ ""round"": 11, ""rewards"": [""loot""] }},
    {{ ""round"": 12, ""rewards"": [""loot""] }},
    {{ ""round"": 13, ""rewards"": [""loot""] }},
    {{ ""round"": 14, ""rewards"": [] }}
  ],
  ""classes"": [
{classEntries}
  ],
  ""bosses"": [],
  ""buckets"": [
{bucketEntries}
  ],
  ""treasures"": {{
    ""passive"": [""CS2_121"", ""CS2_122"", ""CS2_124"", ""CS2_131""],
    ""active"": [""CS2_213"", ""CS2_222"", ""CS2_125"", ""CS2_127"", ""CS2_226"", ""PVPDR_SCH_Active25""],
    ""forged"": [""PVPDR_SCH_Active25""],
    ""doubleStartingHealth"": []
  }}
}}";
        const string oppJson = @"{
  ""schema"": ""solostone.duels-opponents/1"",
  ""runId"": ""duels-s1"",
  ""version"": 1,
  ""personas"": [{ ""id"": ""p1"", ""name"": ""Test Opp"", ""personality"": ""veteran"", ""preferredStyles"": [""MIDRANGE""] }],
  ""archetypes"": [{ ""id"": ""a1"", ""class"": ""MAGE"", ""name"": ""Frost Mage"", ""style"": ""MIDRANGE"", ""heroPower"": ""HP_mozaki_1"", ""signatureTreasure"": ""SIG_mozaki_1"", ""deck"": [""CS2_182"", ""CS2_189"", ""CS2_120""] }]
}";
        var def = RunDefinition.Parse(duelsJson);
        var admission = RunAdmission.Evaluate(def, id => id.StartsWith("HP_", StringComparison.Ordinal) || id.StartsWith("SIG_", StringComparison.Ordinal) || Playable(id),
            id => id.StartsWith("HP_", StringComparison.Ordinal) || id.StartsWith("SIG_", StringComparison.Ordinal) || Labelled(id));
        var engine = new RunEngine(admission, allowIncomplete: false);
        var matchmaker = new DuelsMatchmaker(engine, DuelsOpponentCatalog.Parse(oppJson));
        _ = neutralCards;
        return (def, engine, matchmaker);
    }

    private static RunState DrainOffers(LocalProfile profile, RunEngine engine, RunState run)
    {
        while (run.Status == RunStatus.Active && run.Offer != null)
            run = profile.ChooseRunReward(engine, 0);
        return run;
    }

    private static RunState PlayMatch(LocalProfile profile, RunEngine engine, DuelsMatchmaker matchmaker,
        RunFightResult result, bool debugFight = false, LocalDuelsFightFacts facts = null)
    {
        var fight = profile.BeginDuelsFight(engine, matchmaker);
        return profile.ResolveRunFight(engine, fight.Id, result, out _, debugFight: debugFight, duelsFacts: facts);
    }

    private static HashSet<string> Earned(LocalProfile profile) =>
        profile.FeatsSnapshot().DuelsFeatUnlocks.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);

    private static int PackCount(LocalProfile profile, string packType) =>
        profile.PackInventory.FirstOrDefault(p => p.PackType == packType)?.Count ?? 0;

    private static void ProfessorAndFacultyChecks(string root)
    {
        var (_, engine, matchmaker) = BuildFixture();
        string path = Path.Combine(root, "duels-faculty.xml");
        using var profile = new LocalProfile(path);
        var starter = new[] { "CS2_182", "CS2_189", "CS2_120" };

        for (int idx = 0; idx < DuelsAchievements.Heroes.Length; idx++)
        {
            var hero = DuelsAchievements.Heroes[idx];
            string featId = DuelsAchievements.HeroFeat(hero.Slug);
            int scholoBefore = PackCount(profile, "SCHOLOMANCE");
            var run = profile.StartDuelsRun(engine, hero.Class, "HP_" + hero.Slug + "_1", "SIG_" + hero.Slug + "_1", starter, 100 + idx, heroic: false);
            for (int w = 1; w <= 4; w++)
            {
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                run = DrainOffers(profile, engine, run);
            }
            Check(!Earned(profile).Contains(featId) && !profile.OwnsHeroSkin(hero.HeroSkin),
                hero.Name + ": 4 wins must not unlock professor feat or skin");

            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            Check(Earned(profile).Contains(featId) && profile.OwnsHeroSkin(hero.HeroSkin),
                hero.Name + ": 5th win must immediately unlock professor feat and synthetic skin");

            var feats = LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot());
            var faculty = feats.Find(DuelsAchievements.AllFaculty);
            Check(faculty.Progress == idx + 1 && faculty.Quota == 10 && faculty.Earned == (idx == 9),
                "Faculty Meeting progress tracks " + (idx + 1) + "/10");

            if (idx < 9)
            {
                // First hero also unlocks No Copying! (+1 SCHOLOMANCE) if singleton; verify professor pack + optional singleton pack.
                Check(PackCount(profile, "SCHOLOMANCE") >= scholoBefore + 1 && !profile.OwnsCardBack(DuelsAchievements.FacultyCardBack),
                    hero.Name + ": Scholomance pack granted and Kel'Thuzad card back stays locked before all 10");
            }
            else
            {
                Check(Earned(profile).Contains(DuelsAchievements.AllFaculty)
                    && profile.OwnsCardBack(DuelsAchievements.FacultyCardBack)
                    && PackCount(profile, "SCHOLOMANCE") >= scholoBefore + 4,
                    "10th professor unlocks Faculty Meeting, Kel'Thuzad (#208) card back, and +3 Scholomance packs");
            }
            run = DrainOffers(profile, engine, run);
            profile.RetireRun(engine);
        }
    }

    private static void CasualVsHeroicChecks(string root)
    {
        var (_, engine, matchmaker) = BuildFixture();
        var starter = new[] { "CS2_182", "CS2_189", "CS2_120" };

        // 1. Casual 12-0: unlocks Tuition Waived at 7W (+300g), NEVER unlocks Show Me the Money / A Faire Fight (#216) / No Red Ink (#219).
        string casualPath = Path.Combine(root, "duels-casual-12-0.xml");
        using (var profile = new LocalProfile(casualPath))
        {
            var run = profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 201, heroic: false);
            int goldBeforeWin7 = 0;
            for (int w = 1; w <= 12; w++)
            {
                if (w == 7) goldBeforeWin7 = profile.StoredGoldBalance;
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                if (w == 6) Check(!Earned(profile).Contains(DuelsAchievements.Tuition), "Casual 6W does not unlock Tuition Waived");
                if (w == 7)
                    Check(Earned(profile).Contains(DuelsAchievements.Tuition)
                        && profile.StoredGoldBalance == goldBeforeWin7 + 300
                        && !Earned(profile).Contains(DuelsAchievements.HighStakes),
                        "Casual 7W unlocks Tuition Waived (+300g) and not Show Me the Money");
                run = DrainOffers(profile, engine, run);
            }
            Check(run.Status == RunStatus.Won && run.BossesDefeated == 12 && run.Losses == 0, "Casual 12-0 completed");
            Check(!Earned(profile).Contains(DuelsAchievements.Graduation)
                && !Earned(profile).Contains(DuelsAchievements.Flawless)
                && !profile.OwnsCardBack(DuelsAchievements.HeroicRunCardBack)
                && !profile.OwnsCardBack(DuelsAchievements.HeroicFlawlessCardBack),
                "Casual 12-0 must NOT grant Heroic-only A Faire Fight (#216) or No Red Ink (#219)");
        }

        // 2. Heroic 12-1: unlocks Show Me the Money at 7W (+250g + 2 DMF), A Faire Fight at 12W (#216 + 3 DMF), NOT No Red Ink (#219) or Tuition Waived.
        string heroic121Path = Path.Combine(root, "duels-heroic-12-1.xml");
        using (var profile = new LocalProfile(heroic121Path))
        {
            profile.GrantGoldForTest(1000);
            var run = profile.StartDuelsRun(engine, "PALADIN", "HP_turalyon_1", "SIG_turalyon_1", starter, 202, heroic: true);
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Lost);
            run = DrainOffers(profile, engine, run);
            int goldBeforeWin7 = 0, dmfBeforeWin7 = 0;
            int dmfBeforeWin12 = 0;
            for (int w = 1; w <= 12; w++)
            {
                if (w == 7) { goldBeforeWin7 = profile.StoredGoldBalance; dmfBeforeWin7 = PackCount(profile, "DARKMOON_FAIRE"); }
                if (w == 12) dmfBeforeWin12 = PackCount(profile, "DARKMOON_FAIRE");
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                if (w == 7)
                    Check(Earned(profile).Contains(DuelsAchievements.HighStakes)
                        && !Earned(profile).Contains(DuelsAchievements.Tuition)
                        && profile.StoredGoldBalance == goldBeforeWin7 + 250
                        && PackCount(profile, "DARKMOON_FAIRE") == dmfBeforeWin7 + 2,
                        "Heroic 7W unlocks Show Me the Money (+250g + 2 DMF) and not Tuition Waived");
                run = DrainOffers(profile, engine, run);
            }
            Check(Earned(profile).Contains(DuelsAchievements.Graduation)
                && profile.OwnsCardBack(DuelsAchievements.HeroicRunCardBack)
                && PackCount(profile, "DARKMOON_FAIRE") >= dmfBeforeWin12 + 3
                && !Earned(profile).Contains(DuelsAchievements.Flawless)
                && !profile.OwnsCardBack(DuelsAchievements.HeroicFlawlessCardBack),
                "Heroic 12-1 unlocks A Faire Fight (#216 + 3 DMF) but NOT No Red Ink (#219)");
        }

        // 3. Heroic 12-0: unlocks both A Faire Fight (#216) and No Red Ink (#219 + 500g).
        string heroic120Path = Path.Combine(root, "duels-heroic-12-0.xml");
        using (var profile = new LocalProfile(heroic120Path))
        {
            profile.GrantGoldForTest(1000);
            var run = profile.StartDuelsRun(engine, "WARRIOR", "HP_rattlegore_1", "SIG_rattlegore_1", starter, 203, heroic: true);
            for (int w = 1; w <= 12; w++)
            {
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                run = DrainOffers(profile, engine, run);
            }
            Check(Earned(profile).Contains(DuelsAchievements.Graduation)
                && Earned(profile).Contains(DuelsAchievements.Flawless)
                && profile.OwnsCardBack(DuelsAchievements.HeroicRunCardBack)
                && profile.OwnsCardBack(DuelsAchievements.HeroicFlawlessCardBack),
                "Heroic 12-0 unlocks both A Faire Fight (#216) and No Red Ink (#219)");
        }
    }

    private static void ExtracurricularChecks(string root)
    {
        var (_, engine, matchmaker) = BuildFixture();
        var starter = new[] { "CS2_182", "CS2_189", "CS2_120" };

        // 1. Sign Here, Please + Some Assembly Required (2 distinct actives vs Quel'Delar) + Triple Major.
        string path = Path.Combine(root, "duels-extra.xml");
        using (var profile = new LocalProfile(path))
        {
            var run = profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 301, heroic: false);
            // Loss with Signature Treasure must NOT unlock Sign Here, Please.
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Lost,
                facts: new LocalDuelsFightFacts { PlayedSignatureTreasure = true, DistinctActiveTreasuresPlayed = 2 });
            run = DrainOffers(profile, engine, run);
            Check(!Earned(profile).Contains(DuelsAchievements.SignHere) && !Earned(profile).Contains(DuelsAchievements.TwoForOne),
                "Losing a match never unlocks Sign Here, Please or Some Assembly Required");

            // Win without signature / with only 1 active does NOT unlock either.
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { PlayedSignatureTreasure = false, DistinctActiveTreasuresPlayed = 1 });
            run = DrainOffers(profile, engine, run);
            Check(!Earned(profile).Contains(DuelsAchievements.SignHere) && !Earned(profile).Contains(DuelsAchievements.TwoForOne),
                "Win with 0 signature and 1 active does not unlock Sign Here or Some Assembly Required");

            // Win with Signature Treasure + 2 distinct actives unlocks both!
            int scholoBefore = PackCount(profile, "SCHOLOMANCE");
            int dmfBefore = PackCount(profile, "DARKMOON_FAIRE");
            long dustBefore = profile.DustBalance;
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { PlayedSignatureTreasure = true, DistinctActiveTreasuresPlayed = 2 });
            Check(Earned(profile).Contains(DuelsAchievements.SignHere)
                && Earned(profile).Contains(DuelsAchievements.TwoForOne)
                && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 1
                && PackCount(profile, "DARKMOON_FAIRE") == dmfBefore + 2
                && profile.DustBalance == dustBefore + 200,
                "Clean win with Signature Treasure + 2 distinct actives unlocks Sign Here (+1 Scholo) and Some Assembly Required (+200d + 2 DMF)");
            run = DrainOffers(profile, engine, run);
            profile.RetireRun(engine);

            // Triple Major: Mozaki already won twice with HP_mozaki_1 -> progress must stay 1/3.
            Check(LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.TripleMajor).Progress == 1,
                "Repeating the same Hero Power stays at 1/3 for Triple Major");

            // Win with HP_mozaki_2 -> progress 2/3.
            profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_2", "SIG_mozaki_1", starter, 302, heroic: false);
            PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            profile.RetireRun(engine);
            Check(LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.TripleMajor).Progress == 2,
                "Second Hero Power on same hero advances Triple Major to 2/3");

            // Win with another hero's Hero Power must NOT complete Triple Major (still 2/3 max).
            profile.StartDuelsRun(engine, "ROGUE", "HP_lilian_1", "SIG_lilian_1", starter, 303, heroic: false);
            PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            profile.RetireRun(engine);
            Check(!Earned(profile).Contains(DuelsAchievements.TripleMajor)
                && LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.TripleMajor).Progress == 2,
                "Hero Power on a different hero does not combine toward Triple Major");

            // Win with HP_mozaki_3 -> unlocks Triple Major (+200d + 2 DMF)!
            long dustBeforeTriple = profile.DustBalance;
            int dmfBeforeTriple = PackCount(profile, "DARKMOON_FAIRE");
            profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_3", "SIG_mozaki_1", starter, 304, heroic: false);
            PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            Check(Earned(profile).Contains(DuelsAchievements.TripleMajor)
                && profile.DustBalance == dustBeforeTriple + 200
                && PackCount(profile, "DARKMOON_FAIRE") == dmfBeforeTriple + 2,
                "Third distinct Hero Power on Mozaki unlocks Triple Major (+200d + 2 DMF)");
            profile.RetireRun(engine);
        }

        // 2. Some Assembly Required via forged Quel'Delar alone.
        string qdPath = Path.Combine(root, "duels-queldelar.xml");
        using (var profile = new LocalProfile(qdPath))
        {
            profile.StartDuelsRun(engine, "HUNTER", "HP_slate_1", "SIG_slate_1", starter, 305, heroic: false);
            PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { DistinctActiveTreasuresPlayed = 1, PlayedForgedQuelDelar = true });
            Check(Earned(profile).Contains(DuelsAchievements.TwoForOne),
                "Playing forged Quel'Delar unlocks Some Assembly Required even with only 1 Active Treasure played");
        }

        // 3. Grading on a Curve (3 wins after 2nd loss): 10-2 -> 12-2 (2 wins) does NOT unlock; 0-2 -> 3-2 DOES unlock!
        string curvePath = Path.Combine(root, "duels-curve.xml");
        using (var profile = new LocalProfile(curvePath))
        {
            // 10 wins, then 2 losses, then 2 wins (12-2): WinsAfterSecondLoss == 2 -> must NOT unlock!
            var run = profile.StartDuelsRun(engine, "DRUID", "HP_omu_1", "SIG_omu_1", starter, 306, heroic: false);
            for (int w = 0; w < 10; w++) run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won));
            for (int l = 0; l < 2; l++) run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Lost));
            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won));
            Check(run.WinsAfterSecondLoss == 1 && LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.LastChance).Progress == 1,
                "1st win at 2 losses shows 1/3 live progress");
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            Check(run.Status == RunStatus.Won && run.BossesDefeated == 12 && run.Losses == 2 && run.WinsAfterSecondLoss == 2
                && !Earned(profile).Contains(DuelsAchievements.LastChance),
                "Finishing 12-2 with only 2 wins after 2nd loss does not unlock Grading on a Curve");

            // Fresh run: 0-2 -> 3-2 unlocks Grading on a Curve (+200g + 2 DMF)!
            run = profile.StartDuelsRun(engine, "PRIEST", "HP_illucia_1", "SIG_illucia_1", starter, 307, heroic: false);
            for (int l = 0; l < 2; l++) run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Lost));
            for (int w = 1; w <= 2; w++)
            {
                run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won));
                Check(!Earned(profile).Contains(DuelsAchievements.LastChance) && run.WinsAfterSecondLoss == w,
                    "Grading on a Curve waits until 3rd win after 2nd loss");
            }
            int goldBefore = profile.StoredGoldBalance;
            int dmfBefore = PackCount(profile, "DARKMOON_FAIRE");
            run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
            Check(run.WinsAfterSecondLoss == 3 && Earned(profile).Contains(DuelsAchievements.LastChance)
                && profile.StoredGoldBalance == goldBefore + 200
                && PackCount(profile, "DARKMOON_FAIRE") == dmfBefore + 2,
                "3rd win after 2nd loss unlocks Grading on a Curve (+200g + 2 DMF)");
        }

        // 4. No Copying! (singleton vs exact duplicate vs Core/Classic DeckCopyGroup reprint duplicate).
        string copyPath = Path.Combine(root, "duels-singleton.xml");
        using (var profile = new LocalProfile(copyPath))
        {
            // Run with duplicate Fireball across Classic + Core (CS2_029 + CORE_CS2_029) must NOT unlock No Copying!
            var run = profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", new[] { "CS2_029", "CS2_182", "CS2_189" }, 308, heroic: false);
            for (int w = 1; w <= 4; w++)
            {
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                run = DrainOffers(profile, engine, run);
            }
            // Inject Core reprint duplicate CORE_CS2_029 via deckAdditions on win 5.
            var fight5 = profile.BeginDuelsFight(engine, matchmaker);
            run = profile.ResolveRunFight(engine, fight5.Id, RunFightResult.Won, deckAdditions: new[] { "CORE_CS2_029" });
            Check(run.BossesDefeated == 5 && !Earned(profile).Contains(DuelsAchievements.OriginalWork),
                "Core/Classic reprint duplicate (CS2_029 + CORE_CS2_029) disqualifies No Copying!");
            run = DrainOffers(profile, engine, run);
            profile.RetireRun(engine);

            // Clean singleton run to 5 wins unlocks No Copying! (+200d + 1 Scholo).
            long dustBefore = profile.DustBalance;
            int scholoBefore = PackCount(profile, "SCHOLOMANCE");
            run = profile.StartDuelsRun(engine, "SHAMAN", "HP_fireheart_1", "SIG_fireheart_1", new[] { "CS2_182", "CS2_189", "CS2_120" }, 309, heroic: false);
            for (int w = 1; w <= 5; w++)
            {
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                if (w < 5)
                {
                    // Pick distinct buckets/cards so deck stays singleton.
                    while (run.Status == RunStatus.Active && run.Offer != null)
                    {
                        int pick = 0;
                        if (run.Offer.Kind == RunRewardKind.Loot)
                        {
                            var held = new HashSet<string>(run.Deck.Select(LocalCardCatalog.DeckCopyGroup), StringComparer.Ordinal);
                            for (int i = 0; i < run.Offer.Options.Count; i++)
                                if (run.Offer.Options[i].Cards.All(c => !held.Contains(LocalCardCatalog.DeckCopyGroup(c))))
                                { pick = i; break; }
                        }
                        run = profile.ChooseRunReward(engine, pick);
                    }
                }
            }
            // Note: Fireheart 5W also gives +1 Scholo, No Copying gives +200d + 1 Scholo.
            int deckUnique = run.Deck.Select(LocalCardCatalog.DeckCopyGroup).Distinct(StringComparer.Ordinal).Count();
            Check(deckUnique == run.Deck.Count, "singleton test run deck has no duplicates (" + deckUnique + "/" + run.Deck.Count + ")");
            Check(Earned(profile).Contains(DuelsAchievements.OriginalWork)
                && profile.DustBalance == dustBefore + 200
                && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 2,
                "5-win singleton deck unlocks No Copying! (+200d + 1 Scholo) alongside Fireheart (+1 Scholo)"
                + " [earned=" + Earned(profile).Contains(DuelsAchievements.OriginalWork)
                + ", dust=" + (profile.DustBalance - dustBefore)
                + ", scholo=" + (PackCount(profile, "SCHOLOMANCE") - scholoBefore) + "]");
        }
    }

    private static void IconicMomentsChecks(string root)
    {
        var (_, engine, matchmaker) = BuildFixture();
        var starter = new[] { "CS2_182", "CS2_189", "CS2_120" };

        // 1. A Blade Reforged: forging Quel'Delar via ChooseRunReward unlocks immediately (+300g + 2 Scholo + toast).
        // Build a minimal active pool containing Blade (LOOTA_842a), Hilt (LOOTA_842b), and 1 filler so both pieces are guaranteed offered.
        string forgeJson = $@"{{
  ""schema"": ""solostone.run/1"",
  ""id"": ""duels-s1"",
  ""version"": 1,
  ""name"": ""Wizard Duels Forge Fixture"",
  ""source"": ""https://hearthstone.wiki.gg/wiki/Duels"",
  ""client"": {{ ""adventure"": 9971, ""mode"": 5, ""scenario"": 9972, ""wing"": 9973, ""serverKey"": 9974, ""clientKey"": 9975, ""board"": 1, ""bossCardBack"": 0 }},
  ""playerHealth"": {{ ""base"": 20, ""perWin"": 5, ""max"": 40, ""scalesWithMatches"": true }},
  ""fight"": {{ ""playerFirst"": false, ""bossCoin"": true }},
  ""singletonBundles"": true,
  ""duels"": {{ ""maxWins"": 12, ""maxLosses"": 3, ""rewardOnLoss"": true, ""simulatedOpponents"": true, ""startingDeckSize"": 3, ""singletonStartingDeck"": true, ""legalSets"": [2, 3], ""denylist"": [] }},
  ""rounds"": [
    {{ ""round"": 1, ""rewards"": [""activeTreasure""] }},
    {{ ""round"": 2, ""rewards"": [""activeTreasure""] }},
    {{ ""round"": 3, ""rewards"": [] }}
  ],
  ""classes"": [{{
    ""class"": ""MAGE"", ""hero"": ""PVPDR_Hero_Mozaki"",
    ""heroPowers"": [""HP_mozaki_1"", ""HP_mozaki_2"", ""HP_mozaki_3""],
    ""signatureTreasures"": [""SIG_mozaki_1""],
    ""deck"": [""CS2_182"", ""CS2_189"", ""CS2_120""]
  }}],
  ""bosses"": [],
  ""buckets"": [
    {{ ""id"": ""b-m-1"", ""title"": ""CS2_142"", ""class"": ""MAGE"", ""source"": ""fixture"", ""cards"": [""CS2_142"", ""CS2_147"", ""CS2_168""] }},
    {{ ""id"": ""b-m-2"", ""title"": ""CS2_172"", ""class"": ""MAGE"", ""source"": ""fixture"", ""cards"": [""CS2_172"", ""CS2_173"", ""CS2_179""] }},
    {{ ""id"": ""b-m-3"", ""title"": ""CS2_186"", ""class"": ""MAGE"", ""source"": ""fixture"", ""cards"": [""CS2_186"", ""CS2_187"", ""CS2_196""] }}
  ],
  ""treasures"": {{
    ""passive"": [""CS2_121"", ""CS2_122"", ""CS2_124""],
    ""active"": [""LOOTA_842a"", ""LOOTA_842b"", ""CS2_213"", ""CS2_222"", ""PVPDR_SCH_Active25""],
    ""forged"": [""PVPDR_SCH_Active25""],
    ""doubleStartingHealth"": []
  }}
}}";
        var forgeDef = RunDefinition.Parse(forgeJson);
        var forgeEngine = new RunEngine(RunAdmission.Evaluate(forgeDef,
            id => id.StartsWith("HP_", StringComparison.Ordinal) || id.StartsWith("SIG_", StringComparison.Ordinal) || Playable(id),
            id => id.StartsWith("HP_", StringComparison.Ordinal) || id.StartsWith("SIG_", StringComparison.Ordinal) || Labelled(id)),
            allowIncomplete: false);
        var forgeMatchmaker = new DuelsMatchmaker(forgeEngine, DuelsOpponentCatalog.Parse(@"{
  ""schema"": ""solostone.duels-opponents/1"", ""runId"": ""duels-s1"", ""version"": 1,
  ""personas"": [{ ""id"": ""p1"", ""name"": ""Test Opp"", ""personality"": ""veteran"", ""preferredStyles"": [""MIDRANGE""] }],
  ""archetypes"": [{ ""id"": ""a1"", ""class"": ""MAGE"", ""name"": ""Frost Mage"", ""style"": ""MIDRANGE"", ""heroPower"": ""HP_mozaki_1"", ""signatureTreasure"": ""SIG_mozaki_1"", ""deck"": [""CS2_182"", ""CS2_189"", ""CS2_120""] }]
}"));

        static int FindOption(RunOffer offer, string cardId)
        {
            for (int i = 0; i < offer.Options.Count; i++)
                if (offer.Options[i].Cards.Contains(cardId)) return i;
            return -1;
        }

        string forgePath = Path.Combine(root, "duels-forge.xml");
        using (var profile = new LocalProfile(forgePath))
        {
            var run = profile.StartDuelsRun(forgeEngine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 501, heroic: false);
            run = PlayMatch(profile, forgeEngine, forgeMatchmaker, RunFightResult.Won);
            int firstIdx = FindOption(run.Offer, "LOOTA_842a");
            string secondPiece = "LOOTA_842b";
            if (firstIdx < 0) { firstIdx = FindOption(run.Offer, "LOOTA_842b"); secondPiece = "LOOTA_842a"; }
            Check(firstIdx >= 0, "Forge fixture must offer Blade or Hilt after match 1");
            run = profile.ChooseRunReward(forgeEngine, firstIdx);
            Check(!Earned(profile).Contains(DuelsAchievements.QuelDelar), "Picking only first piece must not unlock A Blade Reforged");

            run = PlayMatch(profile, forgeEngine, forgeMatchmaker, RunFightResult.Won);
            int secondIdx = FindOption(run.Offer, secondPiece);
            Check(secondIdx >= 0, "Forge fixture must offer missing piece after match 2");
            int goldBefore = profile.StoredGoldBalance;
            int scholoBefore = PackCount(profile, "SCHOLOMANCE");
            run = profile.ChooseRunReward(forgeEngine, secondIdx);
            Check(run.Deck.Contains(DuelsAchievements.ForgedQuelDelar)
                && Earned(profile).Contains(DuelsAchievements.QuelDelar)
                && profile.StoredGoldBalance == goldBefore + 300
                && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 2
                && profile.PendingNonMatchAchievementNoticeId == DuelsAchievements.QuelDelar,
                "Forging Quel'Delar via ChooseRunReward unlocks A Blade Reforged immediately (+300g + 2 Scholo + pending toast)");
        }

        // Debug run forge must NOT unlock A Blade Reforged.
        string debugForgePath = Path.Combine(root, "duels-debug-forge.xml");
        using (var profile = new LocalProfile(debugForgePath))
        {
            var run = profile.StartDuelsRun(forgeEngine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 502, heroic: false);
            run = PlayMatch(profile, forgeEngine, forgeMatchmaker, RunFightResult.Won, debugFight: true);
            int firstIdx = FindOption(run.Offer, "LOOTA_842a");
            string secondPiece = "LOOTA_842b";
            if (firstIdx < 0) { firstIdx = FindOption(run.Offer, "LOOTA_842b"); secondPiece = "LOOTA_842a"; }
            run = profile.ChooseRunReward(forgeEngine, firstIdx);
            run = PlayMatch(profile, forgeEngine, forgeMatchmaker, RunFightResult.Won);
            int secondIdx = FindOption(run.Offer, secondPiece);
            run = profile.ChooseRunReward(forgeEngine, secondIdx);
            Check(run.Deck.Contains(DuelsAchievements.ForgedQuelDelar) && !Earned(profile).Contains(DuelsAchievements.QuelDelar),
                "Forging Quel'Delar in a debug run must not unlock A Blade Reforged");
        }

        // 2. Early Dismissal (Turn <= 4 win) & Roast Master (Rod of Roasting win): boundaries, loss exclusion, debug exclusion.
        string combatPath = Path.Combine(root, "duels-iconic-combat.xml");
        using (var profile = new LocalProfile(combatPath))
        {
            var run = profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 503, heroic: false);
            // Default MaxPlayerTurns=0 and Turn 5 win must NOT unlock Early Dismissal.
            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { MaxPlayerTurns = 0 }));
            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { MaxPlayerTurns = 5 }));
            // Loss on Turn 4 and loss after Rod of Roasting must NOT unlock either feat.
            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Lost,
                facts: new LocalDuelsFightFacts { MaxPlayerTurns = 4, CastRodOfRoasting = true }));
            Check(!Earned(profile).Contains(DuelsAchievements.EarlyDismissal)
                && !Earned(profile).Contains(DuelsAchievements.RoastMaster),
                "Turn 0/5 wins and Turn 4/Rod losses must not unlock Early Dismissal or Roast Master");

            int goldBefore = profile.StoredGoldBalance;
            long dustBefore = profile.DustBalance;
            int scholoBefore = PackCount(profile, "SCHOLOMANCE");
            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { MaxPlayerTurns = 4 }));
            Check(Earned(profile).Contains(DuelsAchievements.EarlyDismissal)
                && profile.StoredGoldBalance == goldBefore + 200
                && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 1,
                "Clean Turn 4 Duels win unlocks Early Dismissal (+200g + 1 Scholo)");

            run = DrainOffers(profile, engine, PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { MaxPlayerTurns = 10, CastRodOfRoasting = true }));
            Check(Earned(profile).Contains(DuelsAchievements.RoastMaster)
                && profile.DustBalance == dustBefore + 200
                && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 3,
                "Clean Rod of Roasting win unlocks Roast Master (+200d + 2 Scholo)");
        }

        // 3. Dean's List (4,000 Rating in Casual or Heroic Duels + progress bar + debug exclusion).
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        LocalProfileData Read(string p) { using var s = File.OpenRead(p); return (LocalProfileData)serializer.Deserialize(s)!; }
        void Write(string p, LocalProfileData d) { using var s = File.Create(p); serializer.Serialize(s, d); }

        foreach (bool heroic in new[] { false, true })
        {
            // Debug win at 3,990 rating must NOT raise rating, unlock Dean's List, or grant rewards (including after reload).
            string debugRatingPath = Path.Combine(root, heroic ? "duels-rating-heroic-debug.xml" : "duels-rating-casual-debug.xml");
            using (var seed = new LocalProfile(debugRatingPath))
            {
                if (heroic) seed.GrantGoldForTest(1000);
                seed.StartDuelsRun(engine, "PALADIN", "HP_turalyon_1", "SIG_turalyon_1", starter, heroic ? 515 : 514, heroic: heroic);
            }
            var debugData = Read(debugRatingPath);
            var debugSlot = debugData.Runs.Single(r => r.Definition == DuelsAchievements.Mode);
            if (heroic) debugSlot.PaidRating = 3990; else debugSlot.CasualRating = 3990;
            Write(debugRatingPath, debugData);

            int debugGoldBefore, debugScholoBefore;
            using (var profile = new LocalProfile(debugRatingPath))
            {
                debugGoldBefore = profile.StoredGoldBalance;
                debugScholoBefore = PackCount(profile, "SCHOLOMANCE");
                PlayMatch(profile, engine, matchmaker, RunFightResult.Won, debugFight: true);
                int ratingAfter = heroic ? profile.DuelsPaidRating(engine.Definition) : profile.DuelsCasualRating(engine.Definition);
                Check(ratingAfter == 3990 && !Earned(profile).Contains(DuelsAchievements.DeansList)
                    && profile.StoredGoldBalance == debugGoldBefore
                    && PackCount(profile, "SCHOLOMANCE") == debugScholoBefore,
                    "Debug " + (heroic ? "Heroic" : "Casual") + " win at 3,990 must not raise rating or unlock Dean's List");
            }
            using (var reopened = new LocalProfile(debugRatingPath))
            {
                int ratingReloaded = heroic ? reopened.DuelsPaidRating(engine.Definition) : reopened.DuelsCasualRating(engine.Definition);
                Check(ratingReloaded == 3990 && !Earned(reopened).Contains(DuelsAchievements.DeansList)
                    && reopened.StoredGoldBalance == debugGoldBefore
                    && PackCount(reopened, "SCHOLOMANCE") == debugScholoBefore,
                    "Debug " + (heroic ? "Heroic" : "Casual") + " rating exclusion persists across reload");
            }

            // Clean win at 3,990 pushes rating >= 4,000 and unlocks Dean's List (+300g + 2 Scholo).
            string ratingPath = Path.Combine(root, heroic ? "duels-rating-heroic.xml" : "duels-rating-casual.xml");
            using (var seed = new LocalProfile(ratingPath))
            {
                if (heroic) seed.GrantGoldForTest(1000);
                seed.StartDuelsRun(engine, "PALADIN", "HP_turalyon_1", "SIG_turalyon_1", starter, heroic ? 505 : 504, heroic: heroic);
            }
            var data = Read(ratingPath);
            var slot = data.Runs.Single(r => r.Definition == DuelsAchievements.Mode);
            if (heroic) slot.PaidRating = 3990; else slot.CasualRating = 3990;
            Write(ratingPath, data);

            using (var profile = new LocalProfile(ratingPath))
            {
                var beforeFeat = LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.DeansList);
                Check(!beforeFeat.Earned && beforeFeat.Progress == 3990 && beforeFeat.Quota == 4000,
                    "Dean's List progress bar tracks rating below 4,000");

                int goldBefore = profile.StoredGoldBalance;
                int scholoBefore = PackCount(profile, "SCHOLOMANCE");
                PlayMatch(profile, engine, matchmaker, RunFightResult.Won);
                var afterFeat = LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.DeansList);
                Check(afterFeat.Earned && afterFeat.Progress == 4000
                    && profile.StoredGoldBalance == goldBefore + 300
                    && PackCount(profile, "SCHOLOMANCE") == scholoBefore + 2,
                    (heroic ? "Heroic" : "Casual") + " rating crossing 4,000 unlocks Dean's List (+300g + 2 Scholo)");
            }
        }
    }

    private static void DebugPersistenceAndMigrationChecks(string root)
    {
        var (_, engine, matchmaker) = BuildFixture();
        var starter = new[] { "CS2_182", "CS2_189", "CS2_120" };

        // 1. Debug run earns zero Duels feats, zero hp counters, zero skins.
        string debugPath = Path.Combine(root, "duels-debug.xml");
        using (var profile = new LocalProfile(debugPath))
        {
            var run = profile.StartDuelsRun(engine, "MAGE", "HP_mozaki_1", "SIG_mozaki_1", starter, 401, heroic: false);
            for (int w = 1; w <= 7; w++)
            {
                run = PlayMatch(profile, engine, matchmaker, RunFightResult.Won, debugFight: w == 1,
                    facts: new LocalDuelsFightFacts {
                        PlayedSignatureTreasure = true, DistinctActiveTreasuresPlayed = 2,
                        PlayedForgedQuelDelar = true, CastRodOfRoasting = true, MaxPlayerTurns = 3
                    });
                run = DrainOffers(profile, engine, run);
            }
            Check(Earned(profile).Count == 0 && !profile.OwnsHeroSkin("PVPDR_Hero_Mozaki")
                && LocalAchievementFeats.Create(profile.Achievements, profile.FeatsSnapshot()).Find(DuelsAchievements.TripleMajor).Progress == 0,
                "Debug Duels run must earn zero feats, zero skins, and zero Hero Power progress");
        }

        // 2. Claim, toast acknowledgement, and disk reload persistence.
        string persistPath = Path.Combine(root, "duels-persist.xml");
        using (var profile = new LocalProfile(persistPath))
        {
            profile.StartDuelsRun(engine, "ROGUE", "HP_lilian_1", "SIG_lilian_1", starter, 402, heroic: false);
            PlayMatch(profile, engine, matchmaker, RunFightResult.Won,
                facts: new LocalDuelsFightFacts { PlayedSignatureTreasure = true });
            Check(profile.PendingNonMatchAchievementNoticeId == DuelsAchievements.SignHere
                && profile.UnclaimedFeatCount == 1
                && profile.AcknowledgeNonMatchAchievementNotice(DuelsAchievements.SignHere)
                && profile.PendingNonMatchAchievementNoticeId == null
                && profile.ClaimFeat(DuelsAchievements.SignHere)
                && !profile.ClaimFeat(DuelsAchievements.SignHere)
                && profile.UnclaimedFeatCount == 0,
                "Duels feat toast acknowledgement and claim commit once");
        }
        using (var reopened = new LocalProfile(persistPath))
        {
            var feat = LocalAchievementFeats.Create(reopened.Achievements, reopened.FeatsSnapshot()).Find(DuelsAchievements.SignHere);
            Check(feat.Earned && !feat.Unclaimed && reopened.PendingNonMatchAchievementNoticeId == null,
                "Claimed Duels feat persists across reload");
        }

        // 3. Corrupt WinsAfterSecondLoss rejected by ValidateRuns.
        var serializer = new XmlSerializer(typeof(LocalProfileData));
        LocalProfileData Read(string p) { using var s = File.OpenRead(p); return (LocalProfileData)serializer.Deserialize(s)!; }
        void Write(string p, LocalProfileData d) { using var s = File.Create(p); serializer.Serialize(s, d); }

        string badCurvePath = Path.Combine(root, "duels-bad-curve.xml");
        File.Copy(persistPath, badCurvePath, true);
        var bad = Read(badCurvePath);
        bad.Runs.Single(r => r.Definition == DuelsAchievements.Mode).Run.WinsAfterSecondLoss = 1; // Losses == 0!
        Write(badCurvePath, bad);
        Reject(() => { using var _ = new LocalProfile(badCurvePath); }, "WinsAfterSecondLoss > 0 with Losses < 2 must be rejected");

        // 4. V35 -> V36 upgrade creates .v35.bak, backfills clean retained 5W run + clean historical class clears + retained HP counter,
        //    excludes debug clears, grants exact rewards once, and produces zero duplicate grants on a second reload.
        string v35Path = Path.Combine(root, "duels-v35-upgrade.xml");
        using (var seeded = new LocalProfile(v35Path))
        {
            seeded.GrantGoldForTest(111);
        }
        var legacy = Read(v35Path);
        legacy.Version = 35;
        legacy.DustBalance = 50;
        legacy.Runs.Add(new LocalRunSlot {
            Definition = DuelsAchievements.Mode,
            Difficulty = RunDifficulty.Normal,
            BestRunWins = 12,
            Wins = new() {
                new LocalRunClassWins { Class = "WARLOCK", Bosses = 5, Runs = 0, DebugRuns = 0 },
                new LocalRunClassWins { Class = "MAGE", Bosses = 12, Runs = 1, DebugRuns = 0 },
                new LocalRunClassWins { Class = "HUNTER", Bosses = 12, Runs = 1, DebugRuns = 1 }
            },
            Run = new LocalRunRecord {
                DefinitionVersion = 1, Status = "Active", Class = "WARLOCK", Hero = "PVPDR_Hero_Willow",
                HeroPower = "HP_willow_1", SignatureTreasure = "SIG_willow_1", Seed = 403,
                BossesDefeated = 5, Losses = 0, DebugRun = false,
                // Deliberate duplicate CS2_182 so only professor + Quel'Delar backfill triggers (not No Copying!).
                DeckSlots = new() {
                    new RunDeckSlot { SlotId = 1, CardId = "CS2_182" },
                    new RunDeckSlot { SlotId = 2, CardId = "CS2_182" },
                    new RunDeckSlot { SlotId = 3, CardId = "SIG_willow_1" },
                    new RunDeckSlot { SlotId = 4, CardId = DuelsAchievements.ForgedQuelDelar }
                },
                NextDeckSlotId = 5
            },
            CasualRating = 4150
        });
        Write(v35Path, legacy);
        var rawXml = XDocument.Load(v35Path);
        Check(rawXml.Root.Element("Version").Value == "35" && rawXml.Root.Element("DuelsFeatUnlocks") == null,
            "V35 fixture written cleanly without V36 Duels feat ledger");

        using (var upgraded = new LocalProfile(v35Path))
        {
            var earned = Earned(upgraded);
            var feats = LocalAchievementFeats.Create(upgraded.Achievements, upgraded.FeatsSnapshot());
            Check(File.Exists(v35Path + ".v35.bak")
                && upgraded.StoredGoldBalance == 111 + 300 + 300
                && upgraded.DustBalance == 50
                && earned.SetEquals(new[] { "duels-s1-willow", "duels-s1-mozaki", DuelsAchievements.QuelDelar, DuelsAchievements.DeansList })
                && upgraded.OwnsHeroSkin("PVPDR_Hero_Willow")
                && upgraded.OwnsHeroSkin("PVPDR_Hero_Mozaki")
                && !upgraded.OwnsHeroSkin("PVPDR_Hero_Slate")
                && PackCount(upgraded, "SCHOLOMANCE") == 6
                && feats.Find(DuelsAchievements.TripleMajor).Progress == 1
                && feats.Find(DuelsAchievements.DeansList).Progress == 4000,
                "V35 -> V36 upgrade creates .v35.bak, backfills retained 5W/Quel'Delar run + clean historical clear + 4150 rating + retained HP counter, excludes debug clear, and grants exact rewards");
        }
        Check(XDocument.Load(v35Path).Root.Element("Version").Value == LocalProfile.SaveVersion.ToString(),
            "Upgraded save persists SaveVersion " + LocalProfile.SaveVersion);

        // Second reload must grant nothing again.
        byte[] bytesAfterUpgrade = File.ReadAllBytes(v35Path);
        using (var reopened = new LocalProfile(v35Path))
        {
            Check(reopened.StoredGoldBalance == 111 + 300 + 300 && reopened.DustBalance == 50
                && PackCount(reopened, "SCHOLOMANCE") == 6
                && Earned(reopened).SetEquals(new[] { "duels-s1-willow", "duels-s1-mozaki", DuelsAchievements.QuelDelar, DuelsAchievements.DeansList }),
                "Second reload after V35 -> V36 upgrade grants no duplicate rewards");
        }
        Check(File.ReadAllBytes(v35Path).SequenceEqual(bytesAfterUpgrade),
            "Second reload after V35 -> V36 upgrade leaves save bytes unchanged");
    }
}
