using System;
using System.IO;

namespace SoloStone.ClassicAi
{
    // Which opening cards to keep, from a small network of its own (data/npc/classic-ai-mulligan.txt) that was taught by
    // the results of played games. It reads what a player knows at that moment: the own list, the offer, the enemy's
    // class and the seat. A set of kept cards scores the sum of each card's value, a term for each pair of them and one
    // for their number; the best set is kept.
    internal sealed class ClassicMulligan
    {
        private const int Classes = 16;
        private readonly int cards, embed, context, hidden, pair;
        private readonly float[] deckRows, cardRows, toContext, contextBias, toHidden, hiddenBias, toCard, cardBias,
            toCount, countBias;

        private static ClassicMulligan shared;

        // The file is read once per process.
        internal static ClassicMulligan Shared(Func<TextReader> open)
        {
            if (shared != null) return shared;
            try
            {
                using (var reader = open()) shared = new ClassicMulligan(reader);
            }
            catch (InvalidDataException error)
            {
                // The number reader is the main network's and names that one.
                throw new InvalidDataException("classic-ai-mulligan.txt cannot be read: " + error.Message, error);
            }
            return shared;
        }

        internal ClassicMulligan(TextReader reader)
        {
            var numbers = new ClassicNet.Numbers(reader);
            cards = numbers.Size(); embed = numbers.Size(); context = numbers.Size();
            hidden = numbers.Size(); pair = numbers.Size();
            deckRows = numbers.Table(cards * embed);
            cardRows = numbers.Table(cards * embed);
            toContext = numbers.Table((embed + Classes + 1) * context);
            contextBias = numbers.Table(context);
            toHidden = numbers.Table((2 * embed + context) * hidden);
            hiddenBias = numbers.Table(hidden);
            toCard = numbers.Table(hidden * (1 + pair));
            cardBias = numbers.Table(1 + pair);
            toCount = numbers.Table(context * 5);
            countBias = numbers.Table(5);
            numbers.End();
        }

        // The set to keep, bit i for offer[i]; -1 if a card is newer than the table. deck: the whole list, the offered
        // cards included. offer: three or four cards, without the Coin.
        internal int Keep(short[] deck, short[] offer, byte enemyClass, int seat)
        {
            int deckCount = deck.Length, offered = offer.Length;
            for (int i = 0; i < deckCount; i++) if (deck[i] >= cards) return -1;
            for (int i = 0; i < offered; i++) if (offer[i] >= cards) return -1;

            var inputs = new float[embed + Classes + 1];
            for (int i = 0; i < deckCount; i++)
                for (int e = 0; e < embed; e++) inputs[e] += deckRows[deck[i] * embed + e] / 10;
            inputs[embed + (enemyClass & (Classes - 1))] = 1;
            inputs[embed + Classes] = seat;
            var around = Layer(inputs, toContext, contextBias, true);

            // Each offered card, seen beside the whole offer and the context.
            var cardInputs = new float[2 * embed + context];
            for (int i = 0; i < offered; i++)
                for (int e = 0; e < embed; e++) cardInputs[embed + e] += cardRows[offer[i] * embed + e];
            Array.Copy(around, 0, cardInputs, 2 * embed, context);
            var values = new float[offered][];
            for (int i = 0; i < offered; i++)
            {
                Array.Copy(cardRows, offer[i] * embed, cardInputs, 0, embed);
                values[i] = Layer(Layer(cardInputs, toHidden, hiddenBias, true), toCard, cardBias, false);
            }
            var count = Layer(around, toCount, countBias, false);

            int best = 0;
            double top = double.NegativeInfinity;
            for (int mask = 0; mask < 1 << offered; mask++)
            {
                double score = 0;
                int kept = 0;
                for (int i = 0; i < offered; i++)
                {
                    if ((mask >> i & 1) == 0) continue;
                    kept++;
                    score += values[i][0];
                    for (int j = 0; j < i; j++)
                        if ((mask >> j & 1) != 0)
                            for (int p = 1; p <= pair; p++) score += values[i][p] * values[j][p];
                }
                score += count[kept];
                if (score > top) { top = score; best = mask; }
            }
            return best;
        }

        // bias + x * w, with w stored by input row.
        private static float[] Layer(float[] x, float[] w, float[] bias, bool relu)
        {
            int m = bias.Length;
            var to = (float[])bias.Clone();
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] == 0) continue;
                for (int j = 0; j < m; j++) to[j] += x[i] * w[i * m + j];
            }
            if (relu)
                for (int j = 0; j < m; j++) if (to[j] < 0) to[j] = 0;
            return to;
        }
    }
}
