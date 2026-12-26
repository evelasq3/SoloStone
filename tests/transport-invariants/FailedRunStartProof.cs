using System.Reflection;

namespace TransportInvariants;

internal static class FailedRunStartProof
{
    internal static void Run()
    {
        SelfChecks.Check(!NpcWorldRuntime.Installed && NpcWorldRuntime.Active == null,
            "failed run start proof needs an idle NPC world");
        // Other corpus proofs bind this same process-wide ladder. Keep their binding, screen and match fields.
        var ladderState = typeof(LocalLadder).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(field => !field.IsInitOnly && !field.IsLiteral)
            .Select(field => (Field: field, Value: field.GetValue(null))).ToArray();
        var worldHooks = typeof(NpcWorldHooks).GetProperties(BindingFlags.Static | BindingFlags.Public)
            .Select(property => (Property: property, Value: property.GetValue(null))).ToArray();
        var matchStarter = ArenaMatchHook.MatchStarter;
        var draftLog = DraftRules.FallbackLog;
        var parser = NpcWorldJson.Parser;
        var knobPath = PlaytestQueue.KnobPath;
        var externalDecks = LocalDecks.ExternalDecks;
        var worldProfile = PlaytestQueue.WorldProfileResolver;
        var decorationLog = NpcWorldRuntime.DecorationLog;
        var difficultyLog = NpcWorldRuntime.DifficultyLog;
        try
        {
            PlaytestQueue.KnobPath = null;
            var engine = new RunEngine(RunAdmission.Evaluate(RunCatalog.ForScenario(2663), _ => true, _ => true));
            var player = LocalDecks.Get("player-core-mage");
            var opponent = LocalDecks.Get("player-core-paladin");
            var preference = new CasualOpponentPreference(deckKey: opponent.Id);
            var chosen = CasualOpponent.Entry(opponent.Id, opponent);

            void Ranked() => LocalLadder.StartSelected(player.Id, player, personal: false);
            void Casual() => LocalLadder.StartSelected(player.Id, player, personal: false, nativeMatchmaking: true,
                rematch: false, casual: true, arena: false, wild: false, casualOpponent: preference);

            CheckStart(engine, Ranked, null, refuseRetry: false);
            CheckStart(engine, Ranked, null, refuseRetry: true);
            InstallCasualWorld();
            CheckStart(engine, Casual, chosen, refuseRetry: false);
            CheckStart(engine, Casual, chosen, refuseRetry: true);
            CheckOpponentAi(player);
        }
        finally
        {
            NpcWorldRuntime.Uninstall();
            NpcWorldRuntime.DecorationLog = decorationLog;
            NpcWorldRuntime.DifficultyLog = difficultyLog;
            LocalDecks.ExternalDecks = externalDecks;
            PlaytestQueue.WorldProfileResolver = worldProfile;
            ArenaMatchHook.MatchStarter = matchStarter;
            DraftRules.FallbackLog = draftLog;
            NpcWorldJson.Parser = parser;
            PlaytestQueue.KnobPath = knobPath;
            foreach (var (field, value) in ladderState) field.SetValue(null, value);
            foreach (var (property, value) in worldHooks) property.SetValue(null, value);
        }
    }

    private static void CheckStart(RunEngine engine, Action start, NpcDeckEntry chosen, bool refuseRetry)
    {
        string mode = chosen == null ? "Ranked" : "chosen Casual";
        string root = Directory.CreateTempSubdirectory("failed-run-start-").FullName;
        string path = Path.Combine(root, "profile.xml");
        try
        {
            using var profile = new LocalProfile(path);
            LadderBinding.Bind(profile);
            LocalLadder.Ready();
            var definition = engine.Definition;
            profile.StartRun(engine, "MAGE", "HERO_08", 171);
            var fight = profile.BeginRunFight(engine);
            byte[] before = File.ReadAllBytes(path);
            bool refuseRollback = true;
            int refusedWrites = 0;
            NativeRunModes.RetryRollback = () =>
            {
                // Scope the fault to CancelRunFight. A later BeginLaunch is free to save if the marker gate lets it.
                LocalProfile.CommitFaultHook = phase =>
                {
                    if (phase != "replace" || !refuseRollback) return;
                    refusedWrites++;
                    throw new IOException("injected run rollback refusal");
                };
                try { profile.CancelRunFight(definition, fight.Id); }
                finally { LocalProfile.CommitFaultHook = null; }
            };

            // Model the failed native stage's first rollback attempt before the player returns to the picker.
            SelfChecks.Check(!NativeRunModes.FlushFailedStart() && refusedWrites == 1 && profile.RunFightUnderway(definition),
                mode + " fixture retains the failed fight after a refused rollback");
            var staged = new List<LocalMatchRecord>();
            ClientBridge.StageMatch = staged.Add;
            refuseRollback = refuseRetry;
            start();
            if (refuseRetry)
            {
                SelfChecks.Check(refusedWrites == 2 && staged.Count == 0 && profile.Pending == null
                    && LocalLadder.Screen == "Menu" && profile.RunFightUnderway(definition)
                    && File.ReadAllBytes(path).SequenceEqual(before),
                    mode + " cannot launch when this click's rollback save is refused");
                Console.WriteLine("PASS refused Dungeon Run rollback blocks " + mode + " start");
                return;
            }

            SelfChecks.Check(staged.Count == 1 && staged[0].Unstarted && profile.Pending?.Id == staged[0].Id
                && LocalLadder.Screen == "Starting" && !profile.RunFightUnderway(definition),
                mode + " first click after save recovery must commit and stage a match");
            var pending = profile.Pending;
            SelfChecks.Check(chosen == null
                ? !CasualRules.IsCasual(pending.Mode) && pending.ChosenOpponent == null
                : pending.Mode == CasualRules.Mode && pending.Opponent == chosen.Id && pending.NpcDeckId == chosen.Id
                    && pending.ChosenOpponent?.Name == chosen.Name && pending.ChosenOpponent.Class == chosen.Class,
                mode + " must stage the requested match and opponent preference");
            Console.WriteLine("PASS failed Dungeon Run rollback before " + mode + " start");
        }
        finally
        {
            ClientBridge.StageMatch = null;
            NativeRunModes.RetryRollback = null;
            LocalLadder.RewardPresentationComplete();
            Directory.Delete(root, true);
        }
    }

    // The real start path hands the match its opponent AI. Without it every neural opponent silently becomes the ordinary one.
    private static void CheckOpponentAi(LocalDeck player)
    {
        LocalMatchRecord Start(string what, bool casual, Action<LocalProfile> setup)
        {
            string root = Directory.CreateTempSubdirectory("opponent-ai-").FullName;
            LocalMatchRecord staged = null;
            try
            {
                using var profile = new LocalProfile(Path.Combine(root, "profile.xml"));
                LadderBinding.Bind(profile);
                LocalLadder.Ready();
                setup(profile);
                ClientBridge.StagedNpcAi = null;
                ClientBridge.StageMatch = record => staged = record;
                LocalLadder.StartSelected(player.Id, player, personal: false, nativeMatchmaking: true,
                    rematch: false, casual: casual, arena: false, wild: false);
                SelfChecks.Check(staged != null, what + " stages a match");
                return staged;
            }
            finally
            {
                ClientBridge.StageMatch = null;
                LocalLadder.RewardPresentationComplete();
                Directory.Delete(root, true);
            }
        }

        var hard = Start("Ranked Hard", false, profile => { profile.SetNpcDifficulty(NpcDifficultyIds.Hard); profile.SetCasualAi(NpcAiPolicy.Neural, 80); });
        SelfChecks.Check(ClientBridge.StagedNpcAi == null && !hard.ExtremeNpcDifficulty && hard.CasualAi == null,
            "Ranked Hard keeps the ordinary opponent, whatever the Casual setting");
        var extreme = Start("Ranked Extreme", false, profile => profile.SetNpcDifficulty(NpcDifficultyIds.Extreme));
        var request = ClientBridge.StagedNpcAi;
        SelfChecks.Check(request?.UseNeural == true && request.Pool == NpcAiPolicy.VioletHold && request.RankStars.HasValue
            && extreme.ExtremeNpcDifficulty && extreme.CasualAi == null, "Ranked Extreme starts the neural opponent at the save's rank");
        var neural = Start("Casual Neural", true, profile => profile.SetCasualAi(NpcAiPolicy.Neural, 80));
        request = ClientBridge.StagedNpcAi;
        SelfChecks.Check(request?.UseNeural == true && request.Pool == NpcAiPolicy.VioletHold && request.Strength == 80
            && !request.RankStars.HasValue && neural.CasualAi?.Mode == NpcAiPolicy.Neural && neural.CasualAi.Strength == 80
            && !neural.ExtremeNpcDifficulty, "Casual Neural starts the neural opponent at the dial's strength and records it");
        Start("Casual Heuristic", true, profile => profile.SetNpcDifficulty(NpcDifficultyIds.Extreme));
        SelfChecks.Check(ClientBridge.StagedNpcAi?.UseNeural != true, "Extreme does not reach a Casual Heuristic match");
        Console.WriteLine("PASS match start hands over the opponent AI for Ranked Extreme and Casual Neural only");
    }

    private static void InstallCasualWorld()
    {
        string Read(string resource)
        {
            using var stream = typeof(FailedRunStartProof).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidDataException("Missing NPC catalog: " + resource);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        NpcWorldJson.Parser = EmbeddedJson.Parse;
        var casual = CasualDeckCatalog.Parse(Read(CasualDeckCatalog.ResourceName));
        var decks = casual.MergeInto(NpcDeckLibrary.Parse(Read(NpcDeckLibrary.ResourceName)));
        var world = NpcWorld.Generate(new NpcWorldCatalogs(decks, SkillCatalog.Parse(Read(SkillCatalog.ResourceName)),
            PersonalityCatalog.Parse(Read(PersonalityCatalog.ResourceName)), NpcNotables.Parse(Read(NpcNotables.ResourceName)),
            NpcNameTables.Parse(Read(NpcNameTables.ResourceName)), NpcCosmeticPool.Parse(Read(NpcCosmeticPool.ResourceName))));
        NpcWorldRuntime.Install(world, new LadderMatchmaker(world));
        NpcWorldRuntime.InstallClientSeams(_ => null);
        NpcWorldRuntime.InstallCasual(casual);
    }
}
