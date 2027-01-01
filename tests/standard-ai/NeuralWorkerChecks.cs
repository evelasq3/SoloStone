using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

internal static class NeuralWorkerChecks
{
    private static double Now() => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency;

    internal static void Run()
    {
        var low = NpcAiPolicy.Tune(NpcAiPolicy.VioletHold, 1);
        var high = NpcAiPolicy.Tune(NpcAiPolicy.VioletHold, 100);
        Check(low.Lines < high.Lines && low.SoftMilliseconds < high.SoftMilliseconds
            && low.WeakeningPercent == 99 && high.WeakeningPercent == 0, "search strength limits");
        Check(high.SoftMilliseconds == 2000 && high.TurnMilliseconds == 12000 && NpcAiPolicy.Tune(NpcAiPolicy.VioletHold, 100, spectated: true)
            is var watched && watched.SoftMilliseconds == 4000 && watched.TurnMilliseconds == 24000, "a spectated match thinks twice as long");
        var normals = Enumerable.Repeat(Cards.FromId("CS2_231"), 30).ToList();
        var game = new Game(new GameConfig { RandomSeed = 12, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = normals, Player2Deck = normals.ToList(), StartPlayer = 1, Shuffle = false, SkipMulligan = true });
        game.StartGame();
        var view = Matches.View(game, game.CurrentPlayer, 3, DeckStyle.Value);
        var end = BotAction.From(EndTurnTask.Any(game.CurrentPlayer));

        int main = Thread.CurrentThread.ManagedThreadId;
        int ran = 0;
        var completed = Wrap(view, end, new Search(end, () =>
        {
            Check(Thread.CurrentThread.ManagedThreadId != main, "inference runs off thread");
            Interlocked.Increment(ref ran);
        }), nodes: 2);
        Start(completed);
        Wait(() => completed.IsDone);
        Check(completed.Result.Action.Equals(end) && completed.Result.Stop == "Nodes" && ran == 2,
            "node budget produces a legal, deliberate completion");
        Check(completed.WorkerOwnerNodes == 2, "worker charges each expansion");
        Check(completed.StopSearch(SearchStop.Clock) == completed.Result && !completed.LastStopCutWork,
            "completed publication wins against a later watchdog");
        Check(completed.StopValidation() == completed.Result && !completed.LastStopCutWork,
            "a validation cutoff cannot discard a completed publication");

        var root = Wrap(view, end, new Search(end, terminalAtRoot: true));
        Start(root);
        Wait(() => root.IsDone);
        Check(root.Result.Action.Equals(end) && root.Result.Stop == "Exhausted" && root.Result.Nodes == 0,
            "one legal move evaluated at the root needs no rollout");

        long now = 0;
        var soft = Wrap(view, end, new Search(end, () => Interlocked.Add(ref now, 20)), soft: 10,
            clock: () => Interlocked.Read(ref now));
        Start(soft);
        Wait(() => soft.IsDone);
        Check(soft.Result.Stop == "SoftClock" && soft.Result.FallbackReason == null,
            "soft clock publishes an evaluated action");

        ThinkingTime(view, end);

        now = 0;
        var overdue = Wrap(view, end, new Search(end, () => Interlocked.Add(ref now, 80)),
            soft: 10, clock: () => Interlocked.Read(ref now));
        overdue.StartOffload(50, false, 50);
        Wait(() => !overdue.OffloadRunning);
        bool timedOut = false;
        try { overdue.PollOffload(); }
        catch (BoundedOffloadTimeout) { timedOut = true; }
        Check(timedOut && overdue.Result == null && !overdue.IsDone,
            "a completed calculation beyond the watchdog is never a soft result");

        using (var entered = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim())
        {
            var late = Wrap(view, end, new Search(end, () => { entered.Set(); release.Wait(2000); }));
            Start(late);
            Check(entered.Wait(2000), "watchdog fixture entered inference");
            try { Check(late.StopSearch(SearchStop.Clock) == null && late.LastStopCutWork,
                "watchdog returns no action while inference is unfinished"); }
            finally { release.Set(); }
            Wait(() => !late.OffloadRunning);
            Check(late.Result == null && !late.IsDone, "abandoned result is stale");
        }

        using (var entered = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim())
        {
            var cancelled = Wrap(view, end, new Search(end, () => { entered.Set(); release.Wait(2000); }));
            Start(cancelled);
            Check(entered.Wait(2000), "cancel fixture entered inference");
            try
            {
                cancelled.StopOffload();
                Check(cancelled.WorkerOwnerNodes == 1, "a blocked inference keeps its reserved owner node");
            }
            finally { release.Set(); }
            Check(cancelled.Result == null && !cancelled.IsDone, "cancelled decision is discarded");
        }

        using (var beforeReservation = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim())
        {
            var search = new Search(end);
            var worker = Wrap(view, end, search, watchdogClock: () =>
            {
                if (Thread.CurrentThread.ManagedThreadId != main && search.Lines == 1 && !beforeReservation.IsSet)
                {
                    beforeReservation.Set();
                    release.Wait(2000);
                }
                return Now();
            });
            Start(worker);
            var task = (System.Threading.Tasks.Task)typeof(BackgroundDecisionJob)
                .GetField("worker", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(worker);
            Check(beforeReservation.Wait(2000), "worker reached the clock check before its second reservation");
            try
            {
                worker.StopOffload();
                Check(worker.WorkerOwnerNodes == 1, "abandonment observes the first reservation");
            }
            finally { release.Set(); }
            Check(task.Wait(2000), "abandoned worker returned");
            Check(worker.WorkerOwnerNodes == 1 && worker.Result == null, "abandonment prevents a late reservation");
        }

        int instances = 0;
        var pilot = new ClassicAiPilot((out string reason) =>
        {
            reason = null;
            instances++;
            return new Brain(new Search(end, terminalAtRoot: true));
        }, 10, 500);
        pilot.Begin(view, new[] { end }).StepNode();
        pilot.Begin(view, new[] { end }).StepNode();
        Check(instances == 1, "the pilot reuses the same search for a sequence of moves");
        pilot.ObserveExternalAction();
        pilot.Begin(view, new[] { end }).StepNode();
        Check(instances == 2, "after an external action the next decision gets a fresh search");
        StaleRunnerDrops(view, end);
        WithRunner(view, end, null, "unsupported-position");
        WithRunner(view, end, new Search(end, completesLine: false), "no completed evaluation within the search budget");
        WithRunner(view, end, new Search(end, terminalAtRoot: true, win: double.NaN), "no evaluated legal action");
        WithRunner(view, end, new Search(end, () => throw new InvalidOperationException("planted-fault")), "planted-fault");
        WithRunner(view, end, new Search(BotAction.From(HeroPowerTask.Any(game.CurrentPlayer, game.CurrentPlayer.Hero))),
            "no evaluated legal action");
        HandOff(view, end);
        HandedOverPass(view, end);
        NodeRate(view, end);
        Check(!NpcAiPolicy.WantsNeural(NpcDifficultyIds.Hard, NpcAiPolicy.Heuristic) && NpcAiPolicy.WantsNeural(NpcDifficultyIds.Neural, NpcAiPolicy.Heuristic)
            && NpcAiPolicy.WantsNeural(NpcDifficultyIds.Medium, NpcAiPolicy.Neural), "only a save that uses a neural opponent loads the networks");
        bool[] Pattern(int match) => Enumerable.Range(1, 40).Select(i => NpcAiPolicy.Weaken(NpcAiPolicy.DecisionSeed(match, 2, i), 50)).ToArray();
        Check(Pattern(7).SequenceEqual(Pattern(7)) && !Pattern(7).SequenceEqual(Pattern(8)), "each match weakens its own decisions");
        var evidence = new NeuralMatchEvidence();
        Check(!evidence.PlayedNeuralPolicy, "a match without an applied decision does not count");
        evidence.Observe(new GoldenDecision(end, 0, 0, 0, "Forced", ClassicAiPilot.PolicyWeakening, null, "fallback"));
        Check(evidence.PlayedNeuralPolicy, "a low-strength match may use the requested policy without neural inference");
        evidence.Observe(completed.Result);
        Check(evidence.PlayedNeuralPolicy, "a neural result with deliberate weakening counts");
        evidence.Observe(new GoldenDecision(end, 0, 0, 0, "Forced", "clock-cut", null, "fallback"));
        Check(!evidence.PlayedNeuralPolicy, "runtime fallback excludes the match from neural strength history");
        var timedOutEvidence = new NeuralMatchEvidence();
        timedOutEvidence.Observe(completed.Result);
        timedOutEvidence.Observe(new GoldenDecision(end, 0, 0, 0, "Forced", null, null, "timeout"));
        Check(!timedOutEvidence.PlayedNeuralPolicy, "a committed timeout excludes the match from neural strength history");
        OpeningWorker();
        WeakeningWorker(game, view, end);
        Coin(game, view);
        Console.WriteLine("PASS neural search limits, bounded worker results, watchdog, fault, cancellation, and Coin provenance");
    }

    private static void OpeningWorker()
    {
        int main = Thread.CurrentThread.ManagedThreadId;
        var cards = new List<MulliganCard> { new MulliganCard(3, "CS2_231", 0), new MulliganCard(5, "GAME_005", 0) };
        var deck = new List<string> { "CS2_231" };
        var offer = new NeuralOpeningOffer(cards, true, deck, CardClass.WARRIOR, 0, 30, 30, 27, 3);
        cards.Clear();
        deck.Clear();

        var finished = new NeuralOpeningJob(offer, CardClass.MAGE, (out string reason) =>
        {
            reason = null;
            return new OpeningBrain(view =>
            {
                Check(Thread.CurrentThread.ManagedThreadId != main, "mulligan model inference runs off the caller thread");
                Check(view.Offered.Count == 2 && view.OwnDeckIds.Count == 1, "the worker receives the immutable original offer");
                return new[] { view.Offered[0].EntityId };
            });
        });
        Wait(() => finished.Finished);
        Check(finished.Take(offer)?.SequenceEqual(new[] { 3 }) == true && finished.Take(offer) == null,
            "a current legal opening result can be taken exactly once");

        var stale = new NeuralOpeningJob(offer, CardClass.MAGE, (out string reason) =>
        {
            reason = null;
            return new OpeningBrain(_ => new[] { 3 });
        });
        Wait(() => stale.Finished);
        Check(stale.Take(new NeuralOpeningOffer(offer.Offered.Select(c => new MulliganCard(c.EntityId, c.CardId, c.Cost)), false,
            offer.OwnDeckIds, offer.OpponentClass, 0, 30, 30, 27, 3)) == null,
            "an offer whose seat or contents changed rejects a previously published result");

        var discarded = new NeuralOpeningJob(offer, CardClass.MAGE, (out string reason) =>
        {
            reason = null;
            return new OpeningBrain(_ => new[] { 3 });
        });
        Wait(() => discarded.Finished);
        discarded.Discard();
        Check(discarded.Take(offer) == null, "a discarded opening is unusable even after the worker finished");

        long now = 0;
        var late = new NeuralOpeningJob(offer, CardClass.MAGE, (out string reason) =>
        {
            reason = null;
            return new OpeningBrain(_ => { Interlocked.Exchange(ref now, 80); return new[] { 3 }; });
        }, 50, () => Interlocked.Read(ref now));
        Wait(() => late.Finished);
        Check(late.Take(offer) == null, "late completed opening inference uses the heuristic");

        using (var entered = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim())
        {
            var busy = new NeuralOpeningJob(offer, CardClass.MAGE, (out string reason) =>
            {
                reason = null;
                return new OpeningBrain(_ => { entered.Set(); release.Wait(2000); return new[] { 3 }; });
            });
            Check(entered.Wait(2000), "opening fixture entered model");
            try { Check(busy.Take(offer) == null && !busy.Finished, "a blocked model cannot hold the opening"); }
            finally { release.Set(); }
            Wait(() => busy.Finished);
            Check(busy.Take(offer) == null, "abandoned opening cannot land later");
        }
    }

    private static void WeakeningWorker(Game game, FairBotState view, BotAction end)
    {
        var actions = view.Actions;
        int applied = 0, fallback = 0;
        var profile = NpcCatalog.All[0];
        var runner = new NpcTurnRunner(profile, "neural-weakening", Now, () => applied < 2,
            () => new GoldenContext(game.Turn, applied + 1, 31, profile),
            _ => BackgroundDecisionJob.WrapIfEligible(new NeuralWeakeningJob(view, actions), false, true, null, null),
            _ => { fallback++; return new GoldenDecision(end, 0, 0, 0, "Forced", "test", null); },
            decision =>
            {
                Check(actions.Contains(decision.Action) && !decision.Action.Equals(end),
                    "a useful zero-cost play survives each weakening decision");
                Check(decision.FallbackReason == ClassicAiPilot.PolicyWeakening, "deliberate weakness is reported separately");
                applied++;
            }, () => true);
        runner.Start();
        runner.RunSynchronously();
        Check(applied == 2 && fallback == 0, "both deliberate one-ply decisions completed");
        int reserve = 0;
        while (runner.SpendFallbackNode()) reserve++;
        Check(reserve == 16, "deliberate weakness leaves all sixteen emergency fallback nodes");

        var hidden = new NotSupportedException("Private historical test entity");
        var broken = new SimulationFailureException(end, new InvalidOperationException("planted engine fault"));
        foreach (Exception error in new Exception[] { hidden, broken })
        {
            var partial = FairBotState.Create(game, game.CurrentPlayer.PlayerId, 5, DeckStyle.Value,
                new FairOptions { FallbackEvaluator = new SkippingEvaluator(error, 1) });
            var skipped = new NeuralWeakeningJob(partial, partial.Actions);
            while (!skipped.IsDone) skipped.StepNode();
            Check(!skipped.Result.Action.Equals(end) && skipped.Result.DriverKind == ClassicAiPilot.PolicyWeakening,
                "one action that cannot be simulated does not discard the scored ones: " + error.GetType().Name);

            var none = FairBotState.Create(game, game.CurrentPlayer.PlayerId, 5, DeckStyle.Value,
                new FairOptions { FallbackEvaluator = new SkippingEvaluator(error, int.MaxValue) });
            var empty = new NeuralWeakeningJob(none, none.Actions);
            bool refused = false;
            try { while (!empty.IsDone) empty.StepNode(); }
            catch (NeuralDecisionFailure) { refused = true; }
            Check(refused, "a turn end is not deliberate weakness when no action was scored: " + error.GetType().Name);
        }

        var fault = FairBotState.Create(game, game.CurrentPlayer.PlayerId, 5, DeckStyle.Value,
            new FairOptions { FallbackEvaluator = new FailingEvaluator() });
        var work = (BackgroundDecisionJob)BackgroundDecisionJob.WrapIfEligible(
            new NeuralWeakeningJob(fault, fault.Actions), false, true, null, null);
        Start(work);
        Wait(() => !work.OffloadRunning);
        bool failed = false;
        try { work.PollOffload(); }
        catch (InvalidOperationException error) when (error.Message == "planted weakening fault") { failed = true; }
        Check(failed && work.Result == null, "failed one-ply evaluation cannot claim intentional weakness");
    }

    private sealed class FailingEvaluator : IStateEvaluator
    {
        public double Evaluate(FairFacts facts) => throw new InvalidOperationException("planted weakening fault");
    }

    private sealed class SkippingEvaluator : IStateEvaluator
    {
        private readonly Exception error;
        private readonly int failing;
        private int calls;
        internal SkippingEvaluator(Exception error, int failing) { this.error = error; this.failing = failing; }
        public double Evaluate(FairFacts facts) => calls++ == 0 ? 0 : calls - 2 < failing ? throw error : 5;
    }

    private sealed class OpeningBrain : IClassicBrain
    {
        private readonly Func<IGoldenMulliganView, IReadOnlyList<int>> mulligan;
        internal OpeningBrain(Func<IGoldenMulliganView, IReadOnlyList<int>> mulligan) { this.mulligan = mulligan; }
        public IClassicSearchJob Begin(FairBotState view, out string reason) => throw new NotSupportedException();
        public IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass) => mulligan(view);
    }

    private static void Coin(Game game, FairBotState original)
    {
        var enemy = game.Player2;
        Check(original.Memory.Coin >= 0 && enemy.HandZone[original.Memory.Coin].Id == game.OpeningCoinEntityId,
            "the public opening actor is the Coin");
        var hidden = enemy.HandZone.First(c => c.Id != game.OpeningCoinEntityId);
        hidden.Card = Cards.FromId("GAME_005");
        var twin = Matches.View(game, game.Player1, 3, DeckStyle.Value);
        Check(twin.Memory.Coin == original.Memory.Coin
            && twin.Memory.Drawn.SequenceEqual(original.Memory.Drawn), "a planted hidden Coin carries no opening provenance");
        var opening = enemy.HandZone[original.Memory.Coin];
        enemy.HandZone.Remove(opening);
        enemy.HandZone.Add(opening);
        var enteredAgain = Matches.View(game, game.Player1, 3, DeckStyle.Value);
        Check(enteredAgain.Memory.Coin < 0, "a later hand entry cannot inherit the opening-deal provenance");
    }

    private static void StaleRunnerDrops(FairBotState view, BotAction end)
    {
        using (var entered = new ManualResetEventSlim())
        using (var release = new ManualResetEventSlim())
        {
            bool current = true;
            int actions = 0, fallbacks = 0;
            var profile = NpcCatalog.All[0];
            var worker = Wrap(view, end, new Search(end, () => { entered.Set(); release.Wait(2000); }));
            var runner = new NpcTurnRunner(profile, "neural-stale", Now, () => current,
                () => new GoldenContext(1, 1, 12, profile), _ => worker,
                _ => { fallbacks++; return new GoldenDecision(end, 0, 0, 0, "Forced", "test", null); },
                _ => actions++, () => true);
            runner.Start();
            runner.Tick(true);
            runner.Tick();
            Check(entered.Wait(2000), "current decision entered inference");
            try { current = false; runner.Tick(); }
            finally { release.Set(); }
            Check(!runner.Active && actions == 0 && fallbacks == 0,
                "an obsolete decision does not dispatch a neural or heuristic action");
        }
    }

    private static void WithRunner(FairBotState view, BotAction end, Search search, string fallback)
    {
        var profile = NpcCatalog.All[0];
        bool acted = false;
        var runner = new NpcTurnRunner(profile, "neural-link", Now, () => !acted,
            () => new GoldenContext(1, 1, 12, profile), _ => Wrap(view, end, search),
            reason =>
            {
                Check(reason.Contains(fallback), "expected bounded fallback " + fallback + ", got " + reason);
                return new GoldenDecision(end, 0, 0, 0, "Forced", reason, null, "fallback");
            },
            decision => acted = decision.Action.Equals(end) && decision.DriverKind == "fallback", () => true);
        runner.Start();
        runner.RunSynchronously();
        Check(acted, "runner takes the authorized heuristic fallback");
    }

    private static void HandOff(FairBotState view, BotAction end)
    {
        foreach (bool secondFails in new[] { false, true })
        {
            var profile = NpcCatalog.All[0];
            int begun = 0, handedOff = 0, fallbacks = 0, acted = 0;
            NpcTurnRunner runner = null;
            runner = new NpcTurnRunner(profile, "neural-handoff", Now, () => acted < 1,
                () => new GoldenContext(1, 1, 12, profile),
                _ => Wrap(view, end, ++begun == 1 || secondFails ? null : new Search(end)),
                reason => { fallbacks++; return new GoldenDecision(end, 0, 0, 0, "Forced", reason, null, "fallback"); },
                _ => acted++, () => true, beginAgain: error => error is NeuralDecisionFailure && handedOff++ == 0);
            runner.Start();
            runner.RunSynchronously();
            Check(begun == 2 && acted == 1 && fallbacks == (secondFails ? 1 : 0) && runner.Decisions == 1,
                "a failed neural decision begins again with the other pilot, and a second failure uses the fallback");
            int reserve = 0;
            while (runner.SpendFallbackNode()) reserve++;
            Check(reserve == 16, "a handoff leaves the emergency nodes");
        }
    }

    private static void HandedOverPass(FairBotState view, BotAction end)
    {
        var profile = NpcCatalog.All[0];
        var other = view.Actions.First(a => !a.Equals(end));
        int begun = 0;
        var reasons = new List<string>();
        BotAction played = null;
        NpcTurnRunner runner = null;
        runner = new NpcTurnRunner(profile, "neural-handoff-pass", Now, () => played == null,
            () => new GoldenContext(1, 1, 12, profile),
            _ => ++begun == 1 ? Wrap(view, end, null) : (IGoldenDecisionJob)new UnvalidatedPass(end),
            reason =>
            {
                reasons.Add(reason);
                Check(runner.SpendFallbackNode(), "the fallback after a handoff has nodes to look for a play");
                return new GoldenDecision(other, 0, 1, 0, "Forced", reason, null, "fallback");
            },
            decision => played = decision.Action, () => true, beginAgain: error => error is NeuralDecisionFailure && begun == 1);
        runner.Start();
        runner.RunSynchronously();
        Check(begun == 2 && other.Equals(played) && reasons.SequenceEqual(new[] { "turn-nodes" }) && runner.Decisions == 1,
            "an unvalidated turn end after a handoff is replaced once: " + string.Join(",", reasons) + " " + played);
    }

    private sealed class UnvalidatedPass : IGoldenDecisionJob
    {
        private readonly BotAction end;
        internal UnvalidatedPass(BotAction end) { this.end = end; }
        public void StepNode()
        {
            Result = new GoldenDecision(end, 0, 1, 0, nameof(SearchStop.Nodes), null, null);
            Result.SearchInfo.UnvalidatedPrimaryPass = true;
        }
        public GoldenDecision Result { get; private set; }
        public bool IsDone => Result != null;
        public string LethalResult => "none";
        public bool PlanReused => false;
    }

    private static void ThinkingTime(FairBotState view, BotAction end)
    {
        double now = 0;
        Search search = null;
        ClassicAiPilot Pilot(double turnMilliseconds) => new ClassicAiPilot((out string reason) => { reason = null; return new Brain(search); },
            2000, 2000, turnMilliseconds, () => now);
        GoldenDecision Decide(ClassicAiPilot pilot, int lead, double window = double.PositiveInfinity)
        {
            pilot.ObserveExternalAction();
            search = new Search(end, () => now += 10, lines: 2000, lead: lead);
            var job = pilot.Begin(view, new[] { end });
            ((IBoundedOffloadDecision)job).LimitSearchWindow(window);
            while (!job.IsDone) job.StepNode();
            return job.Result;
        }
        var free = Pilot(1e9);
        Check(Decide(free, 0) is var close && close.Nodes == 200 && close.Stop == "SoftClock", "a close choice gets its whole time");
        // 75 lines ahead: half of the lines left, once 56 have been played, is 72.
        Check(Decide(free, 75) is var clear && clear.Nodes == 56 && clear.Stop == "Decided", "a clear choice ends early, not after " + clear.Nodes);
        Check(Decide(Pilot(double.PositiveInfinity), 75).Nodes == 200, "a fixed number of lines is played out");
        Check(new[] { 20000, 4500, 1000, 300 }.Select(window => Decide(free, 0, window).Nodes).SequenceEqual(new[] { 200, 113, 25, 20 }),
            "a turn that must end soon leaves time for its other moves");
        var longTurn = Pilot(12000);
        var used = Enumerable.Range(0, 20).Select(_ => Decide(longTurn, 0).Nodes).ToArray();
        Check(used[0] == 200 && used.Zip(used.Skip(1), (a, b) => a >= b).All(ok => ok) && used.Last() == 65 && used.Sum() < 2000,
            "a long turn shortens its later decisions: " + string.Join(" ", used));
    }

    private static void NodeRate(FairBotState view, BotAction end)
    {
        var profile = NpcCatalog.All[0];
        GoldenDecision played = null;
        long now = 0;
        double Clock() => Interlocked.Read(ref now);
        var pilot = new ClassicAiPilot((out string reason) =>
        {
            reason = null;
            return new Brain(new Search(end, () => Interlocked.Add(ref now, 2), lines: 60));
        }, 60, 5000, clock: Clock);
        var runner = new NpcTurnRunner(profile, "neural-rate", Clock, () => played == null,
            () => new GoldenContext(1, 1, 12, profile),
            _ => BackgroundDecisionJob.WrapIfEligible(pilot.Begin(view, new[] { end }), false, true, null, null),
            reason => throw new InvalidOperationException("unexpected fallback " + reason),
            decision => played = decision, () => true);
        runner.Start();
        runner.RunSynchronously();
        Check(played?.Nodes >= 50 && runner.SearchMilliseconds >= 50, "the neural decision was long enough to be measured");
        Check(runner.NodeRate == 0, "neural lines do not set the ordinary planner's node rate");
    }

    private static BackgroundDecisionJob Wrap(FairBotState view, BotAction end, Search search, int nodes = 4,
        double soft = 500, Func<double> clock = null, Func<double> watchdogClock = null)
    {
        var pilot = new ClassicAiPilot((out string reason) => { reason = null; return new Brain(search); }, 10, soft, clock: clock);
        var raw = pilot.Begin(view, new[] { end });
        var job = (BackgroundDecisionJob)BackgroundDecisionJob.WrapIfEligible(raw, false, true, null, null);
        job.ConfigureOffload(watchdogClock ?? clock ?? Now, nodes, 0);
        return job;
    }

    private static void Start(BackgroundDecisionJob job) => job.StartOffload(1000, false, 1000);

    private static void Wait(Func<bool> done) => Check(SpinWait.SpinUntil(done, 2000), "worker did not finish in two seconds");

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private sealed class Brain : IClassicBrain
    {
        private readonly Search search;
        internal Brain(Search search) { this.search = search; }
        public IClassicSearchJob Begin(FairBotState view, out string reason)
        {
            reason = search == null ? "unsupported-position" : null;
            return search;
        }
        public IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass) => throw new NotSupportedException();
    }

    private sealed class Search : IClassicSearchJob, IClassicSearchLead
    {
        private readonly Action step;
        private readonly bool terminalAtRoot, completesLine;
        private readonly int lines;
        internal Search(BotAction best, Action step = null, bool terminalAtRoot = false, bool completesLine = true, double win = .5, int lines = 10, int lead = 0)
        { Best = best; this.step = step; this.terminalAtRoot = terminalAtRoot; this.completesLine = completesLine; Win = win; this.lines = lines; Lead = lead; }
        public int Lead { get; }
        public bool IsDone => terminalAtRoot || Lines >= lines;
        public void Step() { step?.Invoke(); Lines++; }
        private BotAction Best { get; }
        public BotAction BestEvaluated => terminalAtRoot || Lines > 0 && completesLine ? Best : null;
        public double Win { get; }
        public int Lines { get; private set; }
    }
}
