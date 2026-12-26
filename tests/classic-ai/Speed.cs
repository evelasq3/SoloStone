using System;
using System.Diagnostics;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// Speed and garbage on a mid-game position: two seats of the AI play a match with few lines up to turn 9.
internal static class Speed
{
    internal static void Run(int lines)
    {
        var random = new Random(8);
        var game = Matches.Start(CardClass.DRUID, CardClass.WARRIOR, Matches.RandomDeck(CardClass.DRUID, random),
            Matches.RandomDeck(CardClass.WARRIOR, random), 1, 21, false);
        var quick = new[] { ClassicPlayer.Create(100), ClassicPlayer.Create(100) };
        var options = Matches.Options();
        while (game.State != State.COMPLETE && game.Turn < 9)
        {
            var view = Matches.View(game, options);
            var move = quick[game.CurrentPlayer == game.Player1 ? 0 : 1].Begin(view, out string why);
            if (move == null) throw new InvalidOperationException(why);
            while (!move.IsDone) move.Step();
            var best = move.Best;
            foreach (var task in game.CurrentPlayer.Options())
                if (best.Equals(BotAction.From(task))) { game.Process(task); break; }
        }

        var player = ClassicPlayer.Create(lines);
        var position = Matches.View(game, options);
        // Once to warm up, then measured.
        for (int round = 0; round < 3; round++)
        {
            var clock = Stopwatch.StartNew();
            var decision = player.Begin(position, out string reason);
            if (decision == null) throw new InvalidOperationException(reason);
            double begin = clock.Elapsed.TotalMilliseconds;
            long before = GC.GetAllocatedBytesForCurrentThread();
            double worst = 0, last = begin;
            while (!decision.IsDone)
            {
                decision.Step();
                double now = clock.Elapsed.TotalMilliseconds;
                worst = Math.Max(worst, now - last);
                last = now;
            }
            long garbage = GC.GetAllocatedBytesForCurrentThread() - before;
            int done = Math.Max(1, decision.Lines);
            Console.WriteLine("Begin " + begin.ToString("F1") + " ms; " + decision.Lines + " lines in "
                + (last - begin).ToString("F0") + " ms (" + (1000 * decision.Lines / (last - begin)).ToString("F0")
                + " lines/s, worst " + worst.ToString("F1") + " ms); garbage " + garbage + " bytes, "
                + ((double)garbage / done).ToString("F2") + " a line");
        }
        Evaluations(game);
    }

    private static void Evaluations(SabberStoneCore.Model.Game game)
    {
        var sim = new ClassicSim();
        string reason = ClassicBridge.Read(game, sim, -1);
        if (reason != null) throw new InvalidOperationException(reason);
        var search = new ClassicSearch(ClassicNet.Shared(ClassicPlayer.OpenNetwork));
        var clock = Stopwatch.StartNew();
        float sum = 0;
        int n = 0;
        for (; clock.Elapsed.TotalSeconds < 2; n++) sum += search.Value(sim, sim.Current);
        Console.WriteLine((n / clock.Elapsed.TotalSeconds).ToString("F0") + " evaluations/s (value "
            + (sum / n).ToString("F3") + ")");
    }
}
