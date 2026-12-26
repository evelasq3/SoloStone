using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SabberStoneCore.Enums;

namespace SoloStone.ClassicAi
{
    // An opening is only ever read from the immutable public offer. The main thread never joins inference.
    internal sealed class NeuralOpeningJob
    {
        internal const double WindowMilliseconds = 1000;
        private readonly MulliganView offer;
        private readonly Task<int[]> work;
        private int discarded;

        internal NeuralOpeningJob(MulliganView offer, CardClass ownClass, ClassicBrainSource source,
            double milliseconds = WindowMilliseconds, Func<double> clock = null)
        {
            this.offer = offer;
            clock = clock ?? (() => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency);
            double deadline = clock() + milliseconds;
            work = Task.Run(() =>
            {
                try
                {
                    if (Volatile.Read(ref discarded) != 0 || clock() >= deadline) return null;
                    var brain = source(out _);
                    if (brain == null || Volatile.Read(ref discarded) != 0 || clock() >= deadline) return null;
                    var keeps = ClassicAiPilot.Mulligan(brain, offer, ownClass)?.ToArray();
                    return Volatile.Read(ref discarded) == 0 && clock() < deadline ? keeps : null;
                }
                catch (Exception error) when (!(error is OutOfMemoryException)) { return null; }
            });
        }

        internal bool Finished => work.IsCompleted;
        internal void Discard() => Interlocked.Exchange(ref discarded, 1);

        internal IReadOnlyList<int> Take(MulliganView current)
        {
            // Closing this offer is final even if no result is available yet.
            if (Interlocked.Exchange(ref discarded, 1) != 0 || work.Status != TaskStatus.RanToCompletion)
                return null;
            if (offer.Coin != current.Coin || offer.OpponentClass != current.OpponentClass
                || !offer.OwnDeck.SequenceEqual(current.OwnDeck)
                || !offer.Offered.Select(CardIdentity).SequenceEqual(current.Offered.Select(CardIdentity)))
                return null;

            var result = work.GetAwaiter().GetResult();
            if (result == null) return null;
            var ids = new HashSet<int>(current.Offered.Where(c => c.CardId != "GAME_005").Select(c => c.EntityId));
            return result.Distinct().Count() == result.Length && result.All(ids.Contains) ? Array.AsReadOnly(result) : null;
        }

        private static (int, string, int) CardIdentity(MulliganCard card) => (card.EntityId, card.CardId, card.Cost);
    }
}
