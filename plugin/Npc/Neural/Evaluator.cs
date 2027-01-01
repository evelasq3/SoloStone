namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Tasks.PlayerTasks;
    using SoloStone.ClassicAi;

    internal abstract class Evaluator
    {
        private const int KeepSamples = 24;

        internal abstract float Value(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand);
        internal abstract void Policy(Game g, List<PlayerTask> moves, int n, float[] to);

        internal sealed class Opening
        {
            internal bool First;
            internal CardClass OwnClass, OpponentClass;
            internal int OwnHealth, OpponentHealth, OpponentHand, OpponentDeck, Hand, Deck;
            internal readonly short[] HandRows = new short[5], DeckRows = new short[75];
        }
        protected abstract float Value(Opening position);
        internal virtual IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass)
        {
            var offered = view.Offered.Where(c => c.CardId != Catalog.CoinCard?.Id).ToList();
            var rest = view.RemainingDeckIds;
            if (rest == null || rest.Count > 70 || offered.Count > 4 || rest.Count < offered.Count
                || view.OpponentHandCount < 0 || view.OpponentHandCount > 4 || view.OpponentRemainingCount > 70)
                return null;
            short Row(string id) => Cards.TryFromId(id, out var c) ? Catalog.RowOf(c) : (short)0;
            var offeredRows = offered.Select(c => Row(c.CardId)).ToArray();
            var restRows = rest.Select(Row).OrderBy(row => row).ToArray();
            if (offeredRows.Contains((short)0) || restRows.Contains((short)0)) return null;

            int dice = 17;
            foreach (short r in offeredRows) dice = unchecked(dice * 31 + r);
            foreach (short r in restRows) dice = unchecked(dice * 31 + r);
            dice = unchecked(dice * 31 + (view.HasCoin ? 1 : 0) + (int)view.OpponentClass * 7 + view.OwnHealth * 13 + view.OpponentHealth * 19);
            dice &= 0x3FFFFFFF;

            var o = new Opening
            {
                First = !view.HasCoin, OwnClass = ownClass, OpponentClass = view.OpponentClass, OwnHealth = view.OwnHealth,
                OpponentHealth = view.OpponentHealth, OpponentHand = view.OpponentHandCount, OpponentDeck = view.OpponentRemainingCount,
            };
            var returned = new short[4];
            int bestMask = 0;
            double bestSum = -1;
            for (int mask = 0; mask < 1 << offered.Count; mask++)
            {
                double sum = 0;
                for (int sample = 0; sample < KeepSamples; sample++)
                {
                    var rng = new Belief.Dice((ulong)(uint)unchecked(dice * 7919 + sample));
                    Array.Copy(restRows, o.DeckRows, restRows.Length);
                    Array.Copy(offeredRows, o.HandRows, offeredRows.Length);
                    o.Deck = restRows.Length;
                    o.Hand = offeredRows.Length;
                    int back = 0;
                    for (int i = 0; i < o.Hand; i++)
                    {
                        if ((mask >> i & 1) != 0) continue;
                        int j = rng.Next(o.Deck);
                        returned[back++] = o.HandRows[i];
                        o.HandRows[i] = o.DeckRows[j];
                        o.DeckRows[j] = o.DeckRows[--o.Deck];
                    }
                    for (int i = 0; i < back; i++) o.DeckRows[o.Deck++] = returned[i];
                    Array.Sort(o.DeckRows, 0, o.Deck);
                    if (view.HasCoin && Catalog.CoinCard != null) o.HandRows[o.Hand++] = Catalog.RowOf(Catalog.CoinCard);
                    sum += Value(o);
                }
                if (sum > bestSum) { bestSum = sum; bestMask = mask; }
            }
            return offered.Where((c, i) => (bestMask >> i & 1) != 0).Select(c => c.EntityId).ToList();
        }
    }

    internal sealed class NetEvaluator : Evaluator
    {
        private readonly Net net;
        private readonly Net.Pad pad;
        internal NetEvaluator(Net net) { this.net = net; pad = new Net.Pad(); }

        internal override float Value(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand) =>
            net.Value(g, v, mem, oppSecrets, sampled, pubEnemyHand, pad);
        internal override void Policy(Game g, List<PlayerTask> moves, int n, float[] to) => net.Policy(g, moves, n, to, pad);
        protected override float Value(Opening o)
        {
            short Power(CardClass c) => (int)c > 0 && (int)c < 16 ? Catalog.ClassPowerRow[(int)c] : (short)0;
            pad.view.ReadOpening(o.First ? 0 : 1, o.OwnHealth, o.OpponentHealth, o.HandRows, o.Hand,
                o.DeckRows, o.Deck, o.OpponentHand, o.OpponentDeck, Power(o.OwnClass), Power(o.OpponentClass));
            return net.EvalView(pad);
        }
    }
}
