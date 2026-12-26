using System;
using System.Diagnostics;
using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SoloStone.ClassicAi
{
    // Intentional one-ply play spends the normal owner budget. The runner keeps its emergency fallback reserve.
    internal sealed class NeuralWeakeningJob : IGoldenDecisionJob, IBoundedOffloadDecision
    {
        private const int MaxNodes = 4;
        private readonly FairBotState view;
        private readonly BotAction[] legal;
        private int limit = MaxNodes;
        private double softMilliseconds = 40;
        private double started;
        private BoundedFallbackJob search;

        internal NeuralWeakeningJob(FairBotState view, BotAction[] legal)
        {
            this.view = view;
            this.legal = legal.ToArray();
        }

        public void LimitOwnerNodes(int remaining) => limit = Math.Min(limit, remaining);
        public void LimitSearchWindow(double milliseconds) =>
            softMilliseconds = Math.Min(softMilliseconds, Math.Max(0, milliseconds - 25));

        public void StepNode()
        {
            if (IsDone) return;
            if (search == null)
            {
                started = Now;
                search = new BoundedFallbackJob(view, legal);
            }
            if (!search.IsDone && search.Nodes < limit) search.StepNode();
            if (!search.IsDone && search.Nodes < limit && Now - started < softMilliseconds) return;
            // One action that cannot be simulated does not discard the others that were scored. With none scored, ending the
            // turn would not be deliberate weakness.
            if (search.SkippedAction && !search.ScoredAction)
                throw new NeuralDecisionFailure("policy weakening simulation failed");
            var best = search.Result;
            if (!search.IsDone && best?.Type == PlayerTaskType.END_TURN)
                best = FastFinish.Choose(view, legal, out _) ?? best;
            if (best == null || !legal.Contains(best))
                throw new NeuralDecisionFailure("no legal policy weakening action");
            Result = new GoldenDecision(best, 0, search.Nodes, 0, "Policy", ClassicAiPilot.PolicyWeakening, search.Compared, ClassicAiPilot.PolicyWeakening);
        }

        private static double Now => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency;
        public GoldenDecision Result { get; private set; }
        public bool IsDone => Result != null;
        public string LethalResult => "unavailable";
        public bool PlanReused => false;
    }
}
