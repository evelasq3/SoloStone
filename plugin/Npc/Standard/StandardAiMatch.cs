using System;
using System.Threading;
using System.Threading.Tasks;
using SoloStone.ClassicAi;

namespace SoloStone.StandardAi
{
    internal static class StandardAiMatch
    {
        internal const int Lines = 2000;
        internal const string TrainedPool = "violet-hold";
        private static readonly Lazy<bool> Ready = new Lazy<bool>(() => { StandardPlayer.Create(1); return true; });
        private static int warming;

        internal static void Warm()
        {
            if (Interlocked.Exchange(ref warming, 1) != 0) return;
            _ = Task.Run(() => { try { _ = Ready.Value; } catch (Exception error) when (!(error is OutOfMemoryException)) { } });
        }

        internal static IClassicBrain Brain(out string reason)
        {
            reason = null;
            _ = Ready.Value;
            return StandardPlayer.Create(Lines);
        }

    }
}
