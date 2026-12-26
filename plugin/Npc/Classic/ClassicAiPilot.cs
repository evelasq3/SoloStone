using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using SabberStoneCore.Enums;

namespace SoloStone.ClassicAi
{
    internal interface IClassicBrain
    {
        IClassicSearchJob Begin(FairBotState view, out string reason);
        IReadOnlyList<int> Mulligan(IGoldenMulliganView view, CardClass ownClass);
    }

    internal interface IClassicSearchJob
    {
        bool IsDone { get; }
        void Step();
        BotAction BestEvaluated { get; }
        double Win { get; }
        int Lines { get; }
        string Text { get; }
    }

    internal delegate IClassicBrain ClassicBrainSource(out string reason);

    internal sealed class NeuralDecisionFailure : InvalidOperationException
    {
        internal NeuralDecisionFailure(string reason) : base(reason) { }
    }

    internal sealed class NeuralMatchEvidence
    {
        private bool requestedMove, runtimeFallback;
        internal bool PlayedNeuralPolicy => requestedMove && !runtimeFallback;
        internal void MarkRuntimeFallback() => runtimeFallback = true;

        internal void Observe(GoldenDecision decision)
        {
            bool deliberateWeakening = decision.FallbackReason == ClassicAiPilot.PolicyWeakening;
            requestedMove |= decision.DriverKind == ClassicAiPilot.DriverKind || deliberateWeakening;
            runtimeFallback |= decision.DriverKind == "timeout" || decision.FallbackReason != null && !deliberateWeakening;
        }
    }

    // Only one step can access this match’s brain. An abandoned step retains the gate until it returns.
    internal sealed class ClassicAiPilot
    {
        internal const string DriverKind = "neural", PolicyWeakening = "policy-weakening";
        private readonly ClassicBrainSource source;
        private readonly int lines;
        private readonly double softMilliseconds;
        private readonly Func<double> clock;
        private int runningStep, invalidate;
        private IClassicBrain brain;

        internal ClassicAiPilot(ClassicBrainSource source, int lines, double softMilliseconds, Func<double> clock = null)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.lines = Math.Max(1, lines);
            this.softMilliseconds = softMilliseconds;
            this.clock = clock ?? (() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
        }

        // A heuristic action can change the question the model expected its last move to produce.
        internal void ObserveExternalAction() => Volatile.Write(ref invalidate, 1);

        internal IGoldenDecisionJob Begin(FairBotState view, IEnumerable<BotAction> legal) =>
            new Job(this, view, legal, lines, softMilliseconds, clock);

        private sealed class Job : IGoldenDecisionJob, IBoundedOffloadDecision, INpcThinkingCandidates
        {
            private readonly ClassicAiPilot pilot;
            private readonly FairBotState view;
            private readonly HashSet<BotAction> legal;
            private readonly Func<double> clock;
            private int limit;
            private double softMilliseconds;
            private IClassicSearchJob search;
            private int steps;
            private double started;
            private BotAction[] candidates = Array.Empty<BotAction>();

            internal Job(ClassicAiPilot pilot, FairBotState view, IEnumerable<BotAction> legal, int limit,
                double softMilliseconds, Func<double> clock)
            {
                this.pilot = pilot;
                this.view = view;
                this.legal = new HashSet<BotAction>(legal);
                this.limit = limit;
                this.softMilliseconds = softMilliseconds;
                this.clock = clock;
            }

            public void LimitOwnerNodes(int remaining) => limit = Math.Min(limit, remaining);
            public void LimitSearchWindow(double milliseconds) =>
                softMilliseconds = Math.Min(softMilliseconds, Math.Max(0, milliseconds - 25));

            public void StepNode()
            {
                if (IsDone) return;
                if (Interlocked.CompareExchange(ref pilot.runningStep, 1, 0) != 0)
                    throw new NeuralDecisionFailure("previous inference is still winding down");
                try { EvaluateStep(); }
                catch
                {
                    pilot.brain = null;
                    throw;
                }
                finally { Volatile.Write(ref pilot.runningStep, 0); }
            }

            private void EvaluateStep()
            {
                if (search == null)
                {
                    started = clock();
                    if (Interlocked.Exchange(ref pilot.invalidate, 0) != 0) pilot.brain = null;
                    if (view.Memory == null) throw new NeuralDecisionFailure("seat-memory-unavailable");
                    view.NeuralActions = view.OrderedActions.Where(legal.Contains).ToArray();
                    string reason = null;
                    if (pilot.brain == null) pilot.brain = pilot.source(out reason);
                    search = pilot.brain?.Begin(view, out reason);
                    if (search == null) throw new NeuralDecisionFailure(reason ?? "unsupported-position");
                }
                if (!search.IsDone && (steps == 0 || clock() - started < softMilliseconds))
                {
                    search.Step();
                    steps++;
                }
                bool exhausted = search.IsDone;
                bool softCut = clock() - started >= softMilliseconds;
                if (!exhausted && steps < limit && !softCut) return;
                // An evaluated single legal root move or proven Classic lethal can finish before a rollout.
                var best = search.BestEvaluated;
                if (best == null)
                    throw new NeuralDecisionFailure("no completed evaluation within the search budget");
                double win = search.Win;
                if (!legal.Contains(best) || double.IsNaN(win) || win < 0 || win > 1)
                    throw new NeuralDecisionFailure("no evaluated legal action");
                double value = (win - .5) * 100;
                var compared = new[] { new KeyValuePair<BotAction, double>(best, value) };
                candidates = new[] { best };
                Result = new GoldenDecision(best, value, search.Lines, 0,
                    exhausted ? "Exhausted" : softCut ? "SoftClock" : "Nodes", null, compared, DriverKind);
            }

            public bool IsDone => Result != null;
            public GoldenDecision Result { get; private set; }
            public string LethalResult => "unavailable";
            public bool PlanReused => false;
            public IReadOnlyList<BotAction> Candidates => candidates;
        }

        internal static IReadOnlyList<int> Mulligan(IClassicBrain brain, MulliganView view, CardClass ownClass) =>
            brain.Mulligan(new Offer(view), ownClass);

        private sealed class Offer : IGoldenMulliganView
        {
            public IReadOnlyList<GoldenMulliganCard> Offered { get; }
            public bool HasCoin { get; }
            public IReadOnlyList<string> OwnDeckIds { get; }
            public CardClass OpponentClass { get; }

            internal Offer(MulliganView view)
            {
                Offered = view.Offered.Select(c => new GoldenMulliganCard(c.EntityId, c.CardId, c.Cost)).ToArray();
                HasCoin = view.Coin;
                OwnDeckIds = view.OwnDeck;
                OpponentClass = view.OpponentClass;
            }
        }
    }
}
