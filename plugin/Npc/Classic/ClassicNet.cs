using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SoloStone.ClassicAi
{
    // The network: small shared encoders for minions and cards, a second look at each card given the whole table, a
    // trunk, a win-chance output and a score per legal action. Loaded once per process and then read only.
    internal sealed class ClassicNet
    {
        private const int PolicySize = 32;
        private int context, h1Size, h2Size, entitySize, listSize, globalSize, inputSize, wideSize;
        private float[] eMinion, eHand, eDeck, eSeen, eGlobal, eAction, bMinion, bHand, bDeck, bSeen, bGlobal;
        private float[] w1, b1, w2, b2, wValue, wPolicy, bPolicy, wSource, wTarget, wOut, wRoom, bRoom, wLook;
        private readonly float[][] wSelf = new float[3][], bSelf = new float[3][];    // own minion, enemy minion, hand
        private float bValue;

        private static ClassicNet shared;

        // The network of ClassicPlayer.OpenNetwork, read on first use.
        internal static ClassicNet Shared(Func<TextReader> open)
        {
            if (shared != null) return shared;
            if (open == null) throw new InvalidOperationException("ClassicPlayer.OpenNetwork is not set.");
            using (var reader = open()) return shared = new ClassicNet(reader);
        }

        // The file: lines starting with # name the tables; the first other line is a header (what the weights are
        // divided by, then the sizes); every further line holds the whole numbers of one table row. A minus sign also ends
        // the number before it, which keeps the file shorter.
        private ClassicNet(TextReader reader)
        {
            var numbers = new Numbers(reader);
            context = -numbers.Size();
            h1Size = numbers.Size(); h2Size = numbers.Size(); entitySize = numbers.Size();
            listSize = numbers.Size(); globalSize = numbers.Size();
            if (context <= 0) throw new InvalidDataException("Unsupported Classic network.");
            inputSize = entitySize * 3 + listSize * 2 + globalSize;
            wideSize = inputSize + 3 * entitySize;
            int e = entitySize;
            eMinion = numbers.Table(ClassicView.MinionTable * e);
            eHand = numbers.Table(ClassicView.HandTable * e);
            eDeck = numbers.Table(ClassicView.DeckTable * listSize);
            eSeen = numbers.Table(ClassicView.SeenTable * listSize);
            eGlobal = numbers.Table(ClassicView.GlobalTable * globalSize);
            eAction = numbers.Table(ClassicView.ActionTable * PolicySize);
            bMinion = numbers.Table(e); bHand = numbers.Table(e); bDeck = numbers.Table(listSize);
            bSeen = numbers.Table(listSize); bGlobal = numbers.Table(globalSize);
            w1 = numbers.Table(wideSize * h1Size); b1 = numbers.Table(h1Size);
            w2 = numbers.Table(h1Size * h2Size); b2 = numbers.Table(h2Size);
            wValue = numbers.Table(h2Size); bValue = numbers.Table(1)[0];
            wPolicy = numbers.Table(h2Size * PolicySize); bPolicy = numbers.Table(PolicySize);
            wSource = numbers.Table(e * PolicySize); wTarget = numbers.Table(e * PolicySize);
            wOut = numbers.Table(PolicySize);
            wRoom = numbers.Table(inputSize * context); bRoom = numbers.Table(context);
            wLook = numbers.Table(context * e);
            for (int k = 0; k < 3; k++) { wSelf[k] = numbers.Table(e * e); bSelf[k] = numbers.Table(e); }
            numbers.End();
        }

        internal sealed class Numbers
        {
            private readonly TextReader reader;
            private float unit;
            private string line;
            private int at;
            private readonly Queue<int> sizes = new Queue<int>();

            internal Numbers(TextReader reader)
            {
                this.reader = reader;
                var header = Next();
                if (header == null) throw new InvalidDataException("Empty Classic network.");
                var parts = header.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                unit = float.Parse(parts[1], CultureInfo.InvariantCulture);
                for (int i = 2; i < parts.Length; i++)
                    sizes.Enqueue(int.Parse(parts[i], CultureInfo.InvariantCulture));
                line = "";
            }

            internal int Size() => sizes.Dequeue();

            // For a file whose tables are divided by numbers of their own: each stands before its table.
            internal void Unit()
            {
                if (!Value(out int own) || own <= 0) throw new InvalidDataException("The network is cut short.");
                unit = own;
            }

            private string Next()
            {
                string next;
                do next = reader.ReadLine();
                while (next != null && (next.Length == 0 || next[0] == '#'));
                return next;
            }

            private bool Value(out int value)
            {
                value = 0;
                while (true)
                {
                    while (at < line.Length && (line[at] == ' ' || line[at] == '\r')) at++;
                    if (at < line.Length) break;
                    line = Next();
                    at = 0;
                    if (line == null) { line = ""; return false; }
                }
                bool negative = line[at] == '-';
                if (negative) at++;
                int start = at;
                while (at < line.Length && line[at] >= '0' && line[at] <= '9') value = value * 10 + line[at++] - '0';
                if (at == start) throw new InvalidDataException("Bad number in the Classic network.");
                if (negative) value = -value;
                return true;
            }

            internal float[] Table(int n)
            {
                var table = new float[n];
                for (int i = 0; i < n; i++)
                {
                    if (!Value(out int value)) throw new InvalidDataException("The Classic network is cut short.");
                    table[i] = value / unit;
                }
                return table;
            }

            internal void End()
            {
                if (Value(out int _)) throw new InvalidDataException("The Classic network does not fit this program.");
            }
        }

        // The working memory of one searching player.
        internal sealed class Pad
        {
            internal readonly ClassicView View = new ClassicView();
            internal float[] Input, H1, H2, Entities, Policy, Source, Target, Room, Look, Again, Z;
            internal float[] Scale;
            internal int[] Rows;
            internal readonly bool[] HasSource = new bool[25], HasTarget = new bool[16];
            internal readonly int[] Action = new int[ClassicView.ActionWidth];
        }

        internal Pad NewPad() => new Pad
        {
            Input = new float[wideSize], H1 = new float[h1Size], H2 = new float[h2Size],
            Entities = new float[24 * entitySize], Policy = new float[PolicySize], Source = new float[25 * PolicySize],
            Target = new float[16 * PolicySize], Room = new float[context], Look = new float[entitySize],
            Again = new float[entitySize], Z = new float[PolicySize],
            Scale = new float[wideSize + 64], Rows = new int[wideSize + 64],
        };

        // to = relu(bias + the table rows named by ids).
        private static void Sum(float[] to, int toAt, int m, float[] bias, float[] table, int[] ids, int first,
            int count, Pad pad)
        {
            Array.Copy(bias, 0, to, toAt, m);
            var rows = pad.Rows;
            for (int i = 0; i < count; i++) rows[i] = ids[first + i] * m;
            ClassicMath.AddRows(to, toAt, m, table, rows, count);
            ClassicMath.Relu(to, toAt, m);
        }

        // to = bias + x * w, with w stored by input row. Zero inputs are skipped. A null bias is zero.
        private static void Dense(float[] x, int xAt, int n, float[] w, float[] bias, float[] to, int toAt, int m,
            Pad pad)
        {
            var rows = pad.Rows; var scale = pad.Scale;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                float v = x[xAt + i];
                if (v == 0) continue;
                scale[k] = v;
                rows[k++] = i * m;
            }
            if (bias == null) Array.Clear(to, toAt, m);
            else Array.Copy(bias, 0, to, toAt, m);
            ClassicMath.AddScaledRows(to, toAt, m, w, rows, scale, k);
        }

        // The chance (0..1) that player v wins, read from v's side of the table. Fills the pad for Policy.
        internal float Value(ClassicSim s, int v, Pad pad)
        {
            var view = pad.View;
            view.Read(s, v);
            float[] x = pad.Input, ent = pad.Entities;
            int e = entitySize;
            Array.Clear(x, 0, wideSize);
            for (int side = 0; side < 2; side++)
            {
                int n = side == 0 ? view.OwnMinions : view.FoeMinions;
                for (int i = 0; i < n; i++)
                {
                    int slot = side * 7 + i, at = slot * e;
                    Sum(ent, at, e, bMinion, eMinion, view.Minion, slot * ClassicView.MinionWidth,
                        view.MinionCount[slot], pad);
                    ClassicMath.Add(x, side * e, ent, at, e);
                }
            }
            for (int i = 0; i < view.HandCount; i++)
            {
                int at = (14 + i) * e;
                Sum(ent, at, e, bHand, eHand, view.Hand, i * ClassicView.HandWidth, ClassicView.HandWidth, pad);
                ClassicMath.Add(x, 2 * e, ent, at, e);
            }
            int p = 3 * e;
            Sum(x, p, listSize, bDeck, eDeck, view.Deck, 0, view.DeckCount, pad);
            Sum(x, p + listSize, listSize, bSeen, eSeen, view.Seen, 0, view.SeenCount, pad);
            Sum(x, p + 2 * listSize, globalSize, bGlobal, eGlobal, view.Global, 0, view.GlobalCount, pad);
            SecondLook(view, pad);
            Dense(x, 0, wideSize, w1, b1, pad.H1, 0, h1Size, pad);
            ClassicMath.Relu(pad.H1, 0, h1Size);
            Dense(pad.H1, 0, h1Size, w2, b2, pad.H2, 0, h2Size, pad);
            ClassicMath.Relu(pad.H2, 0, h2Size);
            return (float)(1 / (1 + Math.Exp(-(ClassicMath.Dot(pad.H2, wValue, h2Size) + bValue))));
        }

        // Every card again, now knowing the rest of the table.
        private void SecondLook(ClassicView view, Pad pad)
        {
            float[] x = pad.Input, ent = pad.Entities;
            int e = entitySize;
            Dense(x, 0, inputSize, wRoom, bRoom, pad.Room, 0, context, pad);
            ClassicMath.Relu(pad.Room, 0, context);
            Dense(pad.Room, 0, context, wLook, null, pad.Look, 0, e, pad);
            for (int i = 0; i < 14 + view.HandCount; i++)
            {
                int kind = i < 7 ? 0 : i < 14 ? 1 : 2;
                if (kind == 0 && i >= view.OwnMinions || kind == 1 && i - 7 >= view.FoeMinions) continue;
                Dense(ent, i * e, e, wSelf[kind], bSelf[kind], pad.Again, 0, e, pad);
                ClassicMath.Add(pad.Again, 0, pad.Look, 0, e);
                ClassicMath.Relu(pad.Again, 0, e);
                Array.Copy(pad.Again, 0, ent, i * e, e);
                ClassicMath.Add(x, inputSize + kind * e, ent, i * e, e);
            }
        }

        // The share of each of the n legal actions of the player to act (sums to 1); call right after
        // Value(s, s.Current, pad).
        internal void Policy(ClassicSim s, int[] actions, int n, float[] to, Pad pad)
        {
            Array.Clear(pad.HasSource, 0, pad.HasSource.Length);
            Array.Clear(pad.HasTarget, 0, pad.HasTarget.Length);
            var d = pad.Action; var z = pad.Z;
            Dense(pad.H2, 0, h2Size, wPolicy, bPolicy, pad.Policy, 0, PolicySize, pad);
            float top = float.NegativeInfinity;
            for (int k = 0; k < n; k++)
            {
                ClassicView.Action(s, actions[k], d);
                Array.Copy(pad.Policy, z, PolicySize);
                for (int i = 0; i < 4; i++)
                    if (d[i] != ClassicView.ActionTable - 1)
                        ClassicMath.Add(z, 0, eAction, d[i] * PolicySize, PolicySize);
                if (d[4] > 0) AddSlot(d[4], wSource, pad.Source, pad.HasSource, pad);
                if (d[5] > 0) AddSlot(d[5], wTarget, pad.Target, pad.HasTarget, pad);
                ClassicMath.Relu(z, 0, PolicySize);
                float q = ClassicMath.Dot(z, wOut, PolicySize);
                to[k] = q;
                if (q > top) top = q;
            }
            float total = 0;
            for (int k = 0; k < n; k++) total += to[k] = (float)Math.Exp(to[k] - top);
            for (int k = 0; k < n; k++) to[k] /= total;
        }

        // Adds what the source or target slot contributes to the action's score, computing it once per slot.
        private void AddSlot(int slot, float[] w, float[] cache, bool[] has, Pad pad)
        {
            if (!has[slot])
            {
                has[slot] = true;
                Dense(pad.Entities, (slot - 1) * entitySize, entitySize, w, null, cache, slot * PolicySize,
                    PolicySize, pad);
            }
            ClassicMath.Add(pad.Z, 0, cache, slot * PolicySize, PolicySize);
        }
    }
}
