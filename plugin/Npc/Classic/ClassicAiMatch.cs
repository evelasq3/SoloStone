using System.Collections.Generic;
using System.Threading;
using SabberStoneCore.Enums;

namespace SoloStone.ClassicAi
{
    internal static class ClassicAiMatch
    {
        internal const int Lines = 4000;
        private static readonly System.Lazy<bool> Ready = new System.Lazy<bool>(() => { ClassicPlayer.Create(1); return true; });
        private static int warming;
        internal static void Warm()
        {
            if (Interlocked.Exchange(ref warming, 1) != 0) return;
            // Do not load the Classic card definitions unless the authentic catalog is available.
            _ = System.Threading.Tasks.Task.Run(() => { try { _ = Ready.Value; } catch (System.Exception error) when (!(error is System.OutOfMemoryException)) { } });
        }

        internal static IClassicBrain Brain(out string reason)
        {
            reason = null;
            _ = Ready.Value;
            return new Player(ClassicPlayer.Create(Lines));
        }

        internal static IClassicBrain ForPlayer(ClassicPlayer player) => new Player(player);


        private sealed class Player : IClassicBrain
        {
            private readonly ClassicPlayer player;
            internal Player(ClassicPlayer player) { this.player = player; }

            public IClassicSearchJob Begin(FairBotState view, out string reason)
            {
                var decision = player.Begin(view, out reason);
                return decision == null ? null : new Search(decision);
            }

            public IReadOnlyList<int> Mulligan(IGoldenMulliganView view, CardClass ownClass) => player.Mulligan(view, ownClass);
        }

        private sealed class Search : IClassicSearchJob
        {
            private readonly ClassicDecision decision;
            internal Search(ClassicDecision decision) { this.decision = decision; }
            public bool IsDone => decision.IsDone;
            public void Step() => decision.Step();
            public BotAction BestEvaluated => decision.IsDone || decision.Lines > 0 ? decision.Best : null;
            public double Win => decision.Win;
            public int Lines => decision.Lines;
            public string Text => decision.Text;
        }
    }
}
