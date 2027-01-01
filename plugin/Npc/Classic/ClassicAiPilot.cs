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
        IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass);
    }

    internal interface IClassicSearchJob
    {
        bool IsDone { get; }
        void Step();
        BotAction BestEvaluated { get; }
        double Win { get; }
        int Lines { get; }
    }

    internal interface IClassicSearchLead
    {
        int Lead { get; }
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

    internal sealed class ClassicAiPilot
    {
        private const double ShortDecision = 650, TurnPart = .25, Patience = .5;
        internal const string DriverKind = "neural", PolicyWeakening = "policy-weakening";
        private readonly ClassicBrainSource source;
        private readonly int lines;
        private readonly double softMilliseconds, turnMilliseconds;
        private readonly Func<double> clock;
        private int runningStep, invalidate;
        private IClassicBrain brain;
        private int spentTurn = -1;
        private double spent;

        internal ClassicAiPilot(ClassicBrainSource source, int lines, double softMilliseconds,
            double turnMilliseconds = double.PositiveInfinity, Func<double> clock = null)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.lines = Math.Max(1, lines);
            this.softMilliseconds = softMilliseconds;
            this.turnMilliseconds = turnMilliseconds;
            this.clock = clock ?? (() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
        }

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
                softMilliseconds = Math.Min(Part(milliseconds, 200), Math.Max(0, milliseconds - 25));

            private double Part(double left, double least) => Math.Min(softMilliseconds, Math.Max(least, left * TurnPart));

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
                    int turn = view.FingerprintGame.Turn;
                    if (pilot.spentTurn != turn) { pilot.spentTurn = turn; pilot.spent = 0; }
                    softMilliseconds = Part(pilot.turnMilliseconds - pilot.spent, ShortDecision);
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
                double elapsed = clock() - started;
                bool exhausted = search.IsDone, decided = !exhausted && Decided(elapsed);
                bool softCut = elapsed >= softMilliseconds;
                if (!exhausted && !decided && steps < limit && !softCut) return;
                var best = search.BestEvaluated;
                if (best == null)
                    throw new NeuralDecisionFailure("no completed evaluation within the search budget");
                double win = search.Win;
                if (!legal.Contains(best) || double.IsNaN(win) || win < 0 || win > 1)
                    throw new NeuralDecisionFailure("no evaluated legal action");
                pilot.spent += elapsed;
                double value = (win - .5) * 100;
                var compared = new[] { new KeyValuePair<BotAction, double>(best, value) };
                candidates = new[] { best };
                Result = new GoldenDecision(best, value, search.Lines, 0,
                    exhausted ? "Exhausted" : decided ? "Decided" : softCut ? "SoftClock" : "Nodes", null, compared, DriverKind);
            }

            private bool Decided(double elapsed)
            {
                if (double.IsPositiveInfinity(pilot.turnMilliseconds) || steps < 32 || (steps & 7) != 0 || !(search is IClassicSearchLead look)) return false;
                double left = Math.Min(limit - steps, steps * (softMilliseconds - elapsed) / Math.Max(1, elapsed));
                return look.Lead > Patience * left;
            }

            public bool IsDone => Result != null;
            public GoldenDecision Result { get; private set; }
            public string LethalResult => "unavailable";
            public bool PlanReused => false;
            public IReadOnlyList<BotAction> Candidates => candidates;
        }

    }
}
