using System;
using System.IO;
using SoloStone.NeuralAi;

namespace SoloStone.ClassicAi
{
    internal sealed class ClassicMulligan
    {
        private const int Classes = 16;
        private readonly int cards, embed, context, hidden, pair;
        private readonly float[] deckRows, cardRows, toContext, contextBias, toHidden, hiddenBias, toCard, cardBias,
            toCount, countBias;

        internal ClassicMulligan(TextReader reader)
        {
            var numbers = new Numbers(reader);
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
