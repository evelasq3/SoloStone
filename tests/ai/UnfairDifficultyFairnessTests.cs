using System.Globalization;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// Opt-in Unfair NPC difficulty fairness, privacy boundary, non-mutation, exact-hand ReplyModel,
// Counterspell baiting, and TurnPlanner ReplyK=1 reservation tests.
internal static class UnfairDifficultyFairnessTests
{
    private static void Check(bool condition, string message) => DriverTests.Check(condition, message);
    private const string SecretA = "EX1_295"; // Ice Block
    private const string SecretB = "EX1_289"; // Ice Barrier
    private const string Counterspell = "EX1_287"; // Counterspell

    private static readonly Budget FastGoldenBudget = new Budget(4000, 700, 150, 3, 2, 60, 6);
    private static readonly EmoteProfile QuietEmotes = new EmoteProfile(0, 60);
    private static readonly Personality NeutralPersonality = new Personality(0, 0, 0, 0, QuietEmotes, 0.35, 0, 99);
    private static readonly EvaluatorWeights BaseWeights = new EvaluatorWeights(1.1, 1.0, 2.2, 1.2, 1.8, 4.0, 0, 0, 0, 0, 0, 0);

    private static FairOptions GoldenOptions() => new FairOptions
    {
        TrackOwnDeck = true,
        MaterializeOwnDeckTriggers = true,
        RemoveOpponentSecrets = true
    };

    private static FairOptions UnfairOptions() => new FairOptions
    {
        TrackOwnDeck = true,
        MaterializeOwnDeckTriggers = true,
        RemoveOpponentSecrets = false,
        UnfairFullInfo = true
    };

    private static NpcProfile MakeProfile(string id, string planId, bool unfair = false)
    {
        var profile = new NpcProfile(id, 1, id, planId, "HERO_08", 0, NeutralPersonality, FastGoldenBudget, planId);
        return unfair ? profile.WithUnfairFullInfo(true) : profile;
    }

    private static DeckPlan MakePlan(string id) => new DeckPlan(
        id, id,
        Array.Empty<MatchupClasses>(),
        Array.Empty<MulliganRule>(),
        Array.Empty<CardRoleEntry>(),
        Array.Empty<HoldRule>(),
        Array.Empty<RemovalThreshold>(),
        Array.Empty<AggressionPoint>(),
        Array.Empty<PlanHint>(),
        Array.Empty<DiscoverPreference>(),
        Array.Empty<RewindPreference>(),
        BaseWeights);

    private static List<Card> PadDeck(IEnumerable<string> prefix, string filler)
    {
        var list = prefix.Select(id => Cards.FromId(id)).ToList();
        while (list.Count < 30) list.Add(Cards.FromId(filler));
        if (list.Count > 30) list = list.Take(30).ToList();
        return list;
    }

    private static Game CreateMatch(CardClass ownClass, int seat, IEnumerable<string> ownDeckSeed, IEnumerable<string> oppDeckSeed = null, int randomSeed = 17)
    {
        var ownCards = PadDeck(ownDeckSeed, "CS2_182");
        var oppCards = PadDeck(oppDeckSeed ?? Array.Empty<string>(), "CS2_200");
        var p1Class = seat == 1 ? ownClass : CardClass.MAGE;
        var p2Class = seat == 2 ? ownClass : CardClass.MAGE;
        var game = new Game(new GameConfig
        {
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (seat == 1 ? ownCards : oppCards).ToList(),
            Player2Deck = (seat == 2 ? ownCards : oppCards).ToList(),
            StartPlayer = 3 - seat, // Opponent acts first so they can play a real Secret on their turn.
            Shuffle = false,
            SkipMulligan = true,
            History = true,
            Logging = false,
            RandomSeed = randomSeed
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var c in player.HandZone.ToArray()) { player.HandZone.Remove(c); player.SetasideZone.Add(c); }
            player.BaseMana = 10;
            player.UsedMana = 0;
        }
        return game;
    }

    private static Controller PlayerBySeat(Game game, int seat) => game.Player1.PlayerId == seat ? game.Player1 : game.Player2;

    private static string Authority(Game game) =>
        string.Join("|", game.IdEntityDic.Values.OrderBy(e => e.Id).Select(e =>
            e.Id + ":" + e.Card.Id + ":" + e.Zone?.Type + ":" + e.ZonePosition + ":"
            + string.Join(",", e.NativeTags.OrderBy(t => (int)t.Key).Select(t => (int)t.Key + "=" + t.Value))))
        + "|p1deck:" + string.Join(",", game.Player1.DeckZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|p2deck:" + string.Join(",", game.Player2.DeckZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|p1hand:" + string.Join(",", game.Player1.HandZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|p2hand:" + string.Join(",", game.Player2.HandZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|p1sec:" + string.Join(",", game.Player1.SecretZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|p2sec:" + string.Join(",", game.Player2.SecretZone.Select(c => c.Id + ":" + c.Card.Id))
        + "|turn:" + game.Turn + "|seed:" + game.Seed + "|draws:" + game.RandomDraws + "|clone:" + game.NextCloneIndex;

    private static Game BuildHiddenTwin(Game source, int seat, string swapSecretTo = SecretB)
    {
        var twin = source.CloneExact(history: true);
        twin.PowerHistory.Full.AddRange(source.PowerHistory.Full);
        var own = PlayerBySeat(twin, seat);
        var opp = own.Opponent;

        string[] altOppHand = { "CS2_032", "EX1_414", "CS2_200", "CS2_029" };
        int idx = 0;
        foreach (var old in opp.HandZone.ToArray())
        {
            string nextId = altOppHand[idx++ % altOppHand.Length];
            if (nextId == old.Card.Id) nextId = "CS2_182";
            opp.HandZone.ChangeEntity(old, Entity.FromCard(opp, Cards.FromId(nextId), id: old.Id));
        }

        foreach (var sec in opp.SecretZone.Where(c => c.IsSecret).ToArray())
        {
            string nextSecret = sec.Card.Id == swapSecretTo ? SecretA : swapSecretTo;
            sec.ActivatedTrigger?.Remove();
            opp.SecretZone.Remove(sec);
            var replaced = Entity.FromCard(opp, Cards.FromId(nextSecret), zone: opp.SecretZone, id: sec.Id);
            replaced.Card.Power?.Trigger?.Activate(replaced);
        }

        foreach (var old in opp.DeckZone.ToArray())
            opp.DeckZone.ChangeEntity(old, Entity.FromCard(opp, Cards.FromId(old.Card.Id == "EX1_414" ? "CS2_182" : "EX1_414"), id: old.Id));

        twin.SetRandomSeed(918273);
        own.DeckZone.Shuffle();
        opp.DeckZone.Shuffle();
        return twin;
    }

    private static string DecisionSignature(GoldenDecision d) =>
        d.DriverKind + "|" + d.Stop + "|" + d.Action + "|"
        + d.Value.ToString("R", CultureInfo.InvariantCulture) + "|"
        + string.Join(";", d.Candidates.Select(c => c.Key + "=" + c.Value.ToString("R", CultureInfo.InvariantCulture)));

    internal static void Run()
    {
        UnfairFullInfoBoundaryAndNonMutation();
        Console.WriteLine("PASS unfair difficulty fairness: UnfairFullInfo boundary, non-mutation, exact-hand ReplyModel, Counterspell bait, TurnPlanner ReplyK=1, standard zero-leak");
    }

    // Opt-in UnfairFullInfo = true boundary, non-mutation of authoritative source, ReplyModel exact world,
    // Counterspell baiting, TurnPlanner ReplyK=1 reservation, and default UnfairFullInfo == false zero-leak guarantee.
    private static void UnfairFullInfoBoundaryAndNonMutation()
    {
        // Verify default flags are strictly false and WithUnfairFullInfo is immutable and preserved across copy helpers.
        Check(!new FairOptions().UnfairFullInfo, "Default FairOptions.UnfairFullInfo must be false");
        foreach (var catalogProfile in NpcCatalog.All)
            Check(!catalogProfile.UnfairFullInfo, "Catalog profile must default to UnfairFullInfo=false: " + catalogProfile.Id);
        var baseProfile = MakeProfile("npc.boundary", "plan.boundary", unfair: false);
        Check(!baseProfile.UnfairFullInfo, "New NpcProfile must default to UnfairFullInfo=false");
        var unfairProf = baseProfile.WithUnfairFullInfo(true);
        Check(!baseProfile.UnfairFullInfo && unfairProf.UnfairFullInfo, "WithUnfairFullInfo(true) must not mutate base profile");
        Check(!unfairProf.WithUnfairFullInfo(false).UnfairFullInfo && unfairProf.UnfairFullInfo, "WithUnfairFullInfo(false) must return fair copy");
        Check(unfairProf.WithFixes(new AiFixes()).UnfairFullInfo, "WithFixes must preserve UnfairFullInfo");
        Check(unfairProf.WithBudget(FastGoldenBudget).UnfairFullInfo, "WithBudget must preserve UnfairFullInfo");

        foreach (int seat in new[] { 1, 2 })
        {
            string[] ownOrderedDeck = { "CS2_231", "CS2_024", "CS2_182", "CS2_200", "CS2_032", "EX1_414" };
            string[] oppOrderedDeck = { "EX1_414", "CS2_032", "CS2_200", "CS2_182", "CS2_024", "CS2_231" };
            var game = CreateMatch(CardClass.MAGE, seat, ownOrderedDeck, oppOrderedDeck, randomSeed: 41);
            var opp = game.CurrentPlayer;
            var own = opp.Opponent;

            var oppIceBlock = Entity.FromCard(opp, Cards.FromId(SecretA), zone: opp.HandZone);
            Check(game.Process(PlayCardTask.Spell(opp, oppIceBlock)), "opp arms Ice Block");
            string[] realOppHand = { "CS2_029", "CS2_024", "EX1_414" };
            foreach (var hid in realOppHand) Entity.FromCard(opp, Cards.FromId(hid), zone: opp.HandZone);
            Check(game.Process(EndTurnTask.Any(opp)) && game.CurrentPlayer == own, "advance to own turn");

            foreach (var c in own.HandZone.ToArray()) { own.HandZone.Remove(c); own.SetasideZone.Add(c); }
            own.BaseMana = 10; own.UsedMana = 0;
            var fireball = Entity.FromCard(own, Cards.FromId("CS2_029"), zone: own.HandZone);
            Entity.FromCard(own, Cards.FromId("CS2_182"), zone: own.HandZone);
            opp.Hero.Damage = 24; // 6 HP left: Fireball triggers Ice Block if secret is live.

            string beforeAuth = Authority(game);
            byte[] beforeSnapshot = game.SaveSnapshot();
            string[] expectedOwnDeckIds = own.DeckZone.Select(c => c.Card.Id).ToArray();
            string[] expectedOppDeckIds = opp.DeckZone.Select(c => c.Card.Id).ToArray();

            var unfairView = FairBotState.Create(game, seat, 301, DeckStyle.Tempo, UnfairOptions());
            Check(unfairView.IsUnfairFullInfo, "Unfair view must report IsUnfairFullInfo == true");
            Check(unfairView.Facts.Opponent.Hand.All(c => !c.Unknown), "Unfair view must reveal opponent hand cards");
            Check(unfairView.Facts.Opponent.Hand.Select(c => c.CardId).SequenceEqual(realOppHand),
                "Unfair view opponent hand must match real authoritative hand order");
            Check(unfairView.Facts.OpponentSecretCount == 1 && unfairView.Facts.Opponent.SecretEntityIds.Count == 1,
                "Unfair view must expose opponent secret count and entity id");

            var unfairCopy = FairViewTests.Copy(unfairView);
            var unfairOwn = PlayerBySeat(unfairCopy, seat);
            var unfairOpp = unfairOwn.Opponent;
            Check(unfairOpp.SecretZone.Count(c => c.IsSecret && c.Card.Id == SecretA && c.ActivatedTrigger != null) == 1,
                "Unfair view must keep real opponent secret live and armed");
            Check(unfairOwn.DeckZone.Select(c => c.Card.Id).SequenceEqual(expectedOwnDeckIds),
                "Unfair view must preserve own deck order");
            Check(unfairOpp.DeckZone.Select(c => c.Card.Id).SequenceEqual(expectedOppDeckIds),
                "Unfair view must preserve opponent deck order");

            var reseeded = unfairView.WithArtificialSeed(7);
            Check(reseeded.IsUnfairFullInfo, "WithArtificialSeed must preserve IsUnfairFullInfo");
            Check(PlayerBySeat(FairViewTests.Copy(reseeded), seat).DeckZone.Select(c => c.Card.Id).SequenceEqual(expectedOwnDeckIds),
                "WithArtificialSeed on unfair view must preserve own deck order");

            var fbAction = unfairView.Actions.First(a => a.Source == fireball.Id && a.Target == opp.Hero.Id);
            var afterFbUnfair = unfairView.Apply(fbAction);
            Check(afterFbUnfair.IsUnfairFullInfo, "Apply must preserve IsUnfairFullInfo");
            Check(afterFbUnfair.Facts.Own.PlayState != PlayState.WON && afterFbUnfair.Facts.Opponent.Hero.Immune,
                "Unfair view must trigger real opponent Ice Block on lethal Fireball");

            var plan = MakePlan("plan.unfair." + seat);
            var unfairProfile = MakeProfile("npc.unfair." + seat, plan.Id, unfair: true);
            var unfairPilot = new GoldenPilot(unfairProfile, plan);
            var pilotUnfairView = unfairPilot.Options.FairViewFactory(game, seat, 301, DeckStyle.Tempo);
            Check(pilotUnfairView.IsUnfairFullInfo, "GoldenPilot with UnfairFullInfo profile must build unfair view");
            Check(pilotUnfairView.Facts.Opponent.Hand.Select(c => c.CardId).SequenceEqual(realOppHand),
                "GoldenPilot unfair view must reveal real opponent hand");
            var unfairDecision = unfairPilot.Decide(pilotUnfairView, new GoldenContext(game.Turn, 1, 301, unfairProfile, unfairPilot.PublicInputs));
            Check(pilotUnfairView.Actions.Any(a => a.Equals(unfairDecision.Action)), "Unfair GoldenPilot must return a legal action");

            Check(beforeAuth == Authority(game), "UnfairFullInfo view/search mutated authoritative game state");
            Check(beforeSnapshot.SequenceEqual(game.SaveSnapshot()), "UnfairFullInfo view/search mutated authoritative snapshot bytes");

            // Default FairOptions / standard GoldenPilot (UnfairFullInfo == false) must never leak hidden state.
            var stdProfile = MakeProfile("npc.std." + seat, plan.Id, unfair: false);
            var stdPilot = new GoldenPilot(stdProfile, plan);
            var fairView = stdPilot.Options.FairViewFactory(game, seat, 301, DeckStyle.Tempo);
            Check(!fairView.IsUnfairFullInfo, "Standard view must have IsUnfairFullInfo == false");
            Check(fairView.Facts.Opponent.Hand.All(c => c.Unknown && c.CardId == null),
                "Standard view leaked opponent hand identity");
            Check(!FairViewTests.Copy(fairView).IdEntityDic.Values.Any(c => c.Card.Id == SecretA),
                "Standard view leaked opponent secret identity");
            Check(fairView.Facts.OpponentSecretCount == 1, "Standard view must still track public secret count");
            var afterFbFair = fairView.Apply(fairView.Actions.First(a => a.Source == fireball.Id && a.Target == opp.Hero.Id));
            Check(afterFbFair.Facts.Own.PlayState == PlayState.WON, "Standard fair view removes opponent secrets");

            var twin = BuildHiddenTwin(game, seat, swapSecretTo: SecretB);
            var stdPilotTwin = new GoldenPilot(stdProfile, plan);
            var fairTwinView = stdPilotTwin.Options.FairViewFactory(twin, seat, 301, DeckStyle.Tempo);
            Check(FairViewTests.Fingerprint(fairView) == FairViewTests.Fingerprint(fairTwinView),
                "Standard mode leaked hidden hand/secret/deck into fair view");
            var stdDecA = stdPilot.Decide(fairView, new GoldenContext(game.Turn, 1, 301, stdProfile, stdPilot.PublicInputs));
            var stdDecB = stdPilotTwin.Decide(fairTwinView, new GoldenContext(twin.Turn, 1, 301, stdProfile, stdPilotTwin.PublicInputs));
            Check(DecisionSignature(stdDecA) == DecisionSignature(stdDecB), "Standard mode GoldenPilot leaked hidden info");
            Check(beforeAuth == Authority(game), "Standard search mutated authoritative game");
        }

        // ReplyModel on IsUnfairFullInfo == true (1 exact world against actual opponent hand) vs standard sampling.
        {
            var game = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_182", "CS2_200" }, new[] { "CS2_182", "CS2_200" }, randomSeed: 53);
            var opp = game.CurrentPlayer;
            var own = opp.Opponent;
            Entity.FromCard(opp, Cards.FromId("CS2_029"), zone: opp.HandZone);
            Entity.FromCard(opp, Cards.FromId("CS2_029"), zone: opp.HandZone);
            Check(game.Process(EndTurnTask.Any(opp)) && game.CurrentPlayer == own, "own turn for ReplyModel check");
            foreach (var c in own.HandZone.ToArray()) { own.HandZone.Remove(c); own.SetasideZone.Add(c); }
            own.BaseMana = 10; own.UsedMana = 0;
            own.Hero.Damage = 18; // 12 HP remaining -> double Fireball is exact lethal!

            string beforeReply = Authority(game);
            byte[] beforeReplyBytes = game.SaveSnapshot();

            var plan = MakePlan("plan.reply");
            var unfairProfile = MakeProfile("npc.reply.unfair", plan.Id, unfair: true);
            var fairProfile = MakeProfile("npc.reply.fair", plan.Id, unfair: false);
            var eval = DeckPlanEvaluator.ForProfile(plan, unfairProfile);

            var unfairLeaf = FairBotState.Create(game, 1, 401, DeckStyle.Tempo, UnfairOptions());
            var unfairReply = ReplyModel.Job(unfairLeaf, unfairProfile, 401, eval, replyNodes: 80, samples: 4);
            var unfairSched = new NodeScheduler(ReplyModel.NodeAllowance(1, 80, ownSecrets: false) + 32);
            unfairSched.Enqueue(unfairReply);
            while (!unfairReply.IsDone && !unfairSched.IsBudgetExhausted) unfairSched.Step(500);

            Check(unfairReply.IsDone, "Unfair ReplyModel job did not finish");
            Check(unfairReply.Samples.Count == 1 && unfairReply.Samples[0].Cards.Count == 0 && unfairReply.Samples[0].Weight == 1.0,
                "Unfair ReplyModel must evaluate exactly 1 exact world with empty sample overlay");
            Check(unfairReply.Survival.HasValue && unfairReply.Survival.Value == 0.0,
                "Unfair ReplyModel must detect guaranteed lethal against opponent's real double Fireball, got survival=" + unfairReply.Survival);
            Check(unfairReply.LethalWitnesses.Count == 1, "Unfair ReplyModel must record the verified lethal witness");

            var fairLeaf = FairBotState.Create(game, 1, 401, DeckStyle.Tempo, GoldenOptions());
            var fairReply = ReplyModel.Job(fairLeaf, fairProfile, 401, eval, replyNodes: 80, samples: 4);
            var fairSched = new NodeScheduler(ReplyModel.NodeAllowance(4, 80, ownSecrets: false) + 32);
            fairSched.Enqueue(fairReply);
            while (!fairReply.IsDone && !fairSched.IsBudgetExhausted) fairSched.Step(500);

            Check(fairReply.IsDone && fairReply.Samples.Count == 4, "Standard ReplyModel must sample K=4 worlds");
            Check((fairReply.Survival ?? 1.0) > unfairReply.Survival.Value,
                $"Standard ReplyModel survival ({fairReply.Survival}) should differ from unfair guaranteed lethal ({unfairReply.Survival})");

            var safeTwin = game.CloneExact(history: true);
            foreach (var old in safeTwin.Player2.HandZone.ToArray())
                safeTwin.Player2.HandZone.ChangeEntity(old, Entity.FromCard(safeTwin.Player2, Cards.FromId("CS2_182"), id: old.Id));

            var unfairSafeLeaf = FairBotState.Create(safeTwin, 1, 401, DeckStyle.Tempo, UnfairOptions());
            var unfairSafeReply = ReplyModel.Job(unfairSafeLeaf, unfairProfile, 401, eval, replyNodes: 80, samples: 4);
            var unfairSafeSched = new NodeScheduler(ReplyModel.NodeAllowance(1, 80, ownSecrets: false) + 32);
            unfairSafeSched.Enqueue(unfairSafeReply);
            while (!unfairSafeReply.IsDone && !unfairSafeSched.IsBudgetExhausted) unfairSafeSched.Step(500);
            Check(unfairSafeReply.IsDone && unfairSafeReply.LethalWitnesses.Count == 0 && (unfairSafeReply.Survival ?? 1.0) == 1.0,
                "Unfair ReplyModel must see no lethal when opponent actually holds Yetis");

            var fairSafeLeaf = FairBotState.Create(safeTwin, 1, 401, DeckStyle.Tempo, GoldenOptions());
            var fairSafeReply = ReplyModel.Job(fairSafeLeaf, fairProfile, 401, eval, replyNodes: 80, samples: 4);
            var fairSafeSched = new NodeScheduler(ReplyModel.NodeAllowance(4, 80, ownSecrets: false) + 32);
            fairSafeSched.Enqueue(fairSafeReply);
            while (!fairSafeReply.IsDone && !fairSafeSched.IsBudgetExhausted) fairSafeSched.Step(500);
            Check(BitConverter.DoubleToInt64Bits(fairReply.Value) == BitConverter.DoubleToInt64Bits(fairSafeReply.Value)
                && fairReply.Survival == fairSafeReply.Survival,
                "Standard ReplyModel must be invariant to opponent's actual hidden hand");

            Check(beforeReply == Authority(game) && beforeReplyBytes.SequenceEqual(game.SaveSnapshot()),
                "ReplyModel on UnfairFullInfo mutated authoritative source game");
        }

        // UnfairFullInfo GoldenPilot plays around a real opponent Counterspell to secure lethal,
        // while standard mode cannot see Counterspell and casts Fireball directly.
        {
            var game = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_182" }, new[] { "CS2_182" }, randomSeed: 61);
            var opp = game.CurrentPlayer;
            var own = opp.Opponent;
            var cs = Entity.FromCard(opp, Cards.FromId(Counterspell), zone: opp.HandZone);
            Check(game.Process(PlayCardTask.Spell(opp, cs)), "opp plays Counterspell");
            Check(game.Process(EndTurnTask.Any(opp)) && game.CurrentPlayer == own, "own turn vs Counterspell");
            foreach (var c in own.HandZone.ToArray()) { own.HandZone.Remove(c); own.SetasideZone.Add(c); }
            own.BaseMana = 10; own.UsedMana = 0;
            opp.Hero.Damage = 24; // 6 HP left
            var mirror = Entity.FromCard(own, Cards.FromId("CS2_027"), zone: own.HandZone);
            var fb = Entity.FromCard(own, Cards.FromId("CS2_029"), zone: own.HandZone);

            string beforeSecret = Authority(game);
            var plan = MakePlan("plan.secret-play");

            var unfairProfile = MakeProfile("npc.secret.unfair", plan.Id, unfair: true);
            var unfairPilot = new GoldenPilot(unfairProfile, plan);
            var unfairView = unfairPilot.Options.FairViewFactory(game, 1, 501, DeckStyle.Tempo);
            var unfairDec = unfairPilot.Decide(unfairView, new GoldenContext(game.Turn, 1, 501, unfairProfile, unfairPilot.PublicInputs));
            Check(unfairDec.Action.Source == mirror.Id,
                "UnfairFullInfo GoldenPilot should bait real Counterspell with Mirror Image before Fireball, got " + unfairDec.Action);

            var fairProfile = MakeProfile("npc.secret.fair", plan.Id, unfair: false);
            var fairPilot = new GoldenPilot(fairProfile, plan);
            var fairView = fairPilot.Options.FairViewFactory(game, 1, 501, DeckStyle.Tempo);
            var fairDec = fairPilot.Decide(fairView, new GoldenContext(game.Turn, 1, 501, fairProfile, fairPilot.PublicInputs));
            Check(fairDec.Action.Source == fb.Id && fairDec.Action.Target == opp.Hero.Id,
                "Standard fair GoldenPilot (removed opponent secret) should Fireball face directly, got " + fairDec.Action);

            Check(beforeSecret == Authority(game), "Secret-baiting UnfairFullInfo search mutated authoritative source");
        }

        // TurnPlannerJob under UnfairFullInfo = true must reserve targetReplyK == 1 (DiagnosticReplyK == 1)
        // even when profile.Budget.ReplyK == 14, and finish without falsely marking Result.Interrupted.
        {
            var game = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_182", "CS2_200" }, new[] { "CS2_182", "CS2_200" }, randomSeed: 67);
            var opp = game.CurrentPlayer;
            var own = opp.Opponent;
            Entity.FromCard(opp, Cards.FromId("CS2_029"), zone: opp.HandZone);
            Check(game.Process(EndTurnTask.Any(opp)) && game.CurrentPlayer == own, "own turn for TurnPlanner ReplyK check");
            foreach (var c in own.HandZone.ToArray()) { own.HandZone.Remove(c); own.SetasideZone.Add(c); }
            own.BaseMana = 6; own.UsedMana = 0;
            Entity.FromCard(own, Cards.FromId("CS2_182"), zone: own.HandZone);
            Entity.FromCard(own, Cards.FromId("CS2_024"), zone: own.HandZone);

            var plan = MakePlan("plan.unfair.replyk");
            var highKBudget = new Budget(28000, 7000, 500, replyK: 14, replyL: 6, replyR: 160, ownBeamWidth: 16);
            var unfairHighKProfile = new NpcProfile("npc.unfair.replyk", 1, "Unfair HighK", plan.Id, "HERO_08", 0,
                NeutralPersonality, highKBudget, plan.Id).WithUnfairFullInfo(true);
            var unfairView = FairBotState.Create(game, 1, 601, DeckStyle.Tempo, UnfairOptions());
            var job = TurnPlanner.Job(unfairView, unfairHighKProfile, plan, 601, cap: 7000);
            Check(job.DiagnosticReplyK == 1,
                "TurnPlannerJob under UnfairFullInfo must initialize DiagnosticReplyK == 1 even when Budget.ReplyK == 14, got " + job.DiagnosticReplyK);
            Check(job.DiagnosticReplyLimit == 6,
                "TurnPlannerJob under UnfairFullInfo with ReplyK=1 reservation must fit all 6 finalists at cap=7000, got " + job.DiagnosticReplyLimit);
            while (!job.IsDone) job.StepNode();
            Check(job.DiagnosticReplyK == 1,
                "TurnPlannerJob under UnfairFullInfo must keep DiagnosticReplyK == 1 after completion/refit, got " + job.DiagnosticReplyK);
            Check(!job.Result.Interrupted,
                "TurnPlannerJob under UnfairFullInfo must not mark Result.Interrupted simply because replyK (1) < Budget.ReplyK (14)");

            // Astra MEDIUM #1: low caps (800 and 1000 nodes) under UnfairFullInfo must never starve the own beam.
            foreach (int lowCap in new[] { 800, 1000 })
            {
                var lowJob = TurnPlanner.Job(unfairView, unfairHighKProfile, plan, 601, cap: lowCap);
                while (!lowJob.IsDone) lowJob.StepNode();
                Check(lowJob.Result.Line != null && lowJob.Result.Line.Any(a => a.Type != PlayerTaskType.END_TURN),
                    $"TurnPlannerJob under UnfairFullInfo at cap={lowCap} must expand actions instead of starving own beam; replyLimit={lowJob.DiagnosticReplyLimit} nodes={lowJob.Result.Nodes} line=[{string.Join(", ", lowJob.Result.Line ?? Array.Empty<BotAction>())}]");
                Check(lowJob.Result.Line.Select(a => a.ToString()).SequenceEqual(job.Result.Line.Select(a => a.ToString())),
                    $"TurnPlannerJob under UnfairFullInfo at cap={lowCap} diverged from cap=7000; cap7000=[{string.Join(", ", job.Result.Line)}] cap{lowCap}=[{string.Join(", ", lowJob.Result.Line)}]");
            }
        }

        // Astra MEDIUM #2: UnfairFullInfo skips policy replay, so friendly Secrets and Okani in hand
        // must not trigger NeedsActualReplay / MayNeedActualReplay or inflate reply reservations at cap=900.
        {
            var game = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_182", "CS2_200" }, new[] { "CS2_182", "CS2_200" }, randomSeed: 73);
            var opp = game.CurrentPlayer;
            var own = opp.Opponent;
            Check(game.Process(EndTurnTask.Any(opp)) && game.CurrentPlayer == own, "own turn for replay-reservation check");
            foreach (var c in own.HandZone.ToArray()) { own.HandZone.Remove(c); own.SetasideZone.Add(c); }
            own.BaseMana = 10; own.UsedMana = 0;
            Entity.FromCard(own, Cards.FromId(Counterspell), zone: own.SecretZone);
            Entity.FromCard(own, Cards.FromId("TSC_032"), zone: own.HandZone); // Blademaster Okani in hand
            Entity.FromCard(own, Cards.FromId("CS2_182"), zone: own.HandZone);

            var unfairView = FairBotState.Create(game, 1, 701, DeckStyle.Tempo, UnfairOptions());
            var fairView = FairBotState.Create(game, 1, 701, DeckStyle.Tempo, GoldenOptions());
            Check(!unfairView.NeedsActualReplay && !unfairView.MayNeedActualReplay,
                "UnfairFullInfo must disable NeedsActualReplay/MayNeedActualReplay even with friendly Secret");
            Check(fairView.NeedsActualReplay && fairView.MayNeedActualReplay,
                "Standard fair mode must still flag NeedsActualReplay/MayNeedActualReplay with friendly Secret");

            var plan = MakePlan("plan.unfair.no-replay-reserve");
            var unfairProfile = MakeProfile("npc.unfair.no-replay", plan.Id, unfair: true);
            var job900 = TurnPlanner.Job(unfairView, unfairProfile, plan, 701, cap: 900);
            Check(job900.DiagnosticReplyLimit >= 2,
                "UnfairFullInfo with friendly Secret + Okani in hand at cap=900 must keep >=2 finalists without replay reserve, got " + job900.DiagnosticReplyLimit);
        }

        // Astra MEDIUM #3: UnfairFullInfo continuation reuse keys must distinguish identical public states
        // whose ordered decks differ (e.g. after random insertion effects like Garrote), while standard fair keys stay identical.
        {
            var deckA = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_029", "CS2_182", "CS2_200" }, new[] { "CS2_182", "CS2_200", "CS2_029" }, randomSeed: 79);
            var deckB = CreateMatch(CardClass.MAGE, 1, new[] { "CS2_029", "CS2_182", "CS2_200" }, new[] { "CS2_182", "CS2_200", "CS2_029" }, randomSeed: 79);
            foreach (var g in new[] { deckA, deckB })
            {
                var opp = g.CurrentPlayer;
                Check(g.Process(EndTurnTask.Any(opp)), "advance to player 1 for deck-order key test");
                foreach (var p in new[] { g.Player1, g.Player2 })
                {
                    foreach (var c in p.DeckZone.ToArray()) { p.DeckZone.Remove(c); p.SetasideZone.Add(c); }
                }
            }
            // Same card multiset in both decks, opposite draw order on both sides.
            Entity.FromCard(deckA.Player1, Cards.FromId("CS2_029"), zone: deckA.Player1.DeckZone);
            Entity.FromCard(deckA.Player1, Cards.FromId("CS2_182"), zone: deckA.Player1.DeckZone);
            Entity.FromCard(deckA.Player2, Cards.FromId("CS2_200"), zone: deckA.Player2.DeckZone);
            Entity.FromCard(deckA.Player2, Cards.FromId("CS2_024"), zone: deckA.Player2.DeckZone);

            Entity.FromCard(deckB.Player1, Cards.FromId("CS2_182"), zone: deckB.Player1.DeckZone);
            Entity.FromCard(deckB.Player1, Cards.FromId("CS2_029"), zone: deckB.Player1.DeckZone);
            Entity.FromCard(deckB.Player2, Cards.FromId("CS2_024"), zone: deckB.Player2.DeckZone);
            Entity.FromCard(deckB.Player2, Cards.FromId("CS2_200"), zone: deckB.Player2.DeckZone);

            var plan = MakePlan("plan.unfair.deckorder");
            var unfairPilot = new GoldenPilot(MakeProfile("npc.unfair.deckorder", plan.Id, unfair: true), plan);
            var fairPilot = new GoldenPilot(MakeProfile("npc.fair.deckorder", plan.Id, unfair: false), plan);

            var unfairKeyA = unfairPilot.PlanKey(FairBotState.Create(deckA, 1, 801, DeckStyle.Tempo, UnfairOptions()));
            var unfairKeyB = unfairPilot.PlanKey(FairBotState.Create(deckB, 1, 801, DeckStyle.Tempo, UnfairOptions()));
            Check(unfairKeyA != unfairKeyB,
                "UnfairFullInfo PlanKey must differ when exact deck order differs on identical public states");

            var fairKeyA = fairPilot.PlanKey(FairBotState.Create(deckA, 1, 801, DeckStyle.Tempo, GoldenOptions()));
            var fairKeyB = fairPilot.PlanKey(FairBotState.Create(deckB, 1, 801, DeckStyle.Tempo, GoldenOptions()));
            Check(fairKeyA == fairKeyB,
                "Standard fair PlanKey must remain invariant to hidden deck order");
        }
    }
}
