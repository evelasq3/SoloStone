using System;
using System.Threading;
using SoloStone.ClassicAi;

internal static class NeuralTwinWorker
{
    internal static GoldenDecision Run(FairBotState view, IClassicBrain model, int lines)
    {
        var pilot = new ClassicAiPilot((out string reason) => { reason = null; return model; }, lines, double.PositiveInfinity);
        return Run(view, pilot);
    }

    internal static GoldenDecision Run(FairBotState view, ClassicAiPilot pilot)
    {
        var search = pilot.Begin(view, view.OrderedActions);
        var worker = (BackgroundDecisionJob)BackgroundDecisionJob.WrapIfEligible(search, false, true, null, null);
        worker.StartOffload(4000, false, 4000);
        try
        {
            if (!SpinWait.SpinUntil(() => !worker.OffloadRunning, 4500))
                throw new TimeoutException("Twin inference did not finish.");
            worker.PollOffload();
            return worker.Result ?? throw new InvalidOperationException("Twin worker did not publish a result.");
        }
        finally { worker.StopOffload(); }
    }
}
