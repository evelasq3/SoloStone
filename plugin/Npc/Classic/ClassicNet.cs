using System;
using System.IO;
using SoloStone.NeuralAi;

namespace SoloStone.ClassicAi
{
    internal sealed class ClassicNet
    {
        private const int PolicySize = 32;
        private int context, h1Size, h2Size, entitySize, listSize, globalSize, inputSize, wideSize;
        private float[] eMinion, eHand, eDeck, eSeen, eGlobal, eAction, bMinion, bHand, bDeck, bSeen, bGlobal;
        private float[] w1, b1, w2, b2, wValue, wPolicy, bPolicy, wSource, wTarget, wOut, wRoom, bRoom, wLook;
        private readonly float[][] wSelf = new float[3][], bSelf = new float[3][];
        private float bValue;

        internal ClassicNet(TextReader reader)
        {
            var numbers = new Numbers(reader);
            context = -numbers.Size();
            h1Size = numbers.Size(); h2Size = numbers.Size(); entitySize = numbers.Size();
            listSize = numbers.Size(); globalSize = numbers.Size();
            if (context <= 0) throw new InvalidDataException("Unsupported Classic network.");
            inputSize = entitySize * 3 + listSize * 2 + globalSize;
            wideSize = inputSize + 3 * entitySize;
            int e = entitySize;
            eMinion = numbers.Table(ClassicTable.MinionTable * e);
            eHand = numbers.Table(ClassicTable.HandTable * e);
            eDeck = numbers.Table(ClassicTable.DeckTable * listSize);
            eSeen = numbers.Table(ClassicTable.SeenTable * listSize);
            eGlobal = numbers.Table(ClassicTable.GlobalTable * globalSize);
            eAction = numbers.Table(ClassicTable.ActionTable * PolicySize);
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

        internal sealed class Pad
        {
            internal ClassicTable View;
            internal float[] Input, H1, H2, Entities, Policy, Source, Target, Room, Look, Again, Z;
            internal float[] Scale;
            internal int[] Rows;
            internal readonly bool[] HasSource = new bool[25], HasTarget = new bool[16];
            internal readonly int[] Action = new int[ClassicTable.ActionWidth];
        }

        internal Pad NewPad(ClassicTable view) => new Pad
        {
            View = view,
            Input = new float[wideSize], H1 = new float[h1Size], H2 = new float[h2Size],
            Entities = new float[24 * entitySize], Policy = new float[PolicySize], Source = new float[25 * PolicySize],
            Target = new float[16 * PolicySize], Room = new float[context], Look = new float[entitySize],
            Again = new float[entitySize], Z = new float[PolicySize],
            Scale = new float[wideSize + 64], Rows = new int[wideSize + 64],
        };

        private static void Sum(float[] to, int toAt, int m, float[] bias, float[] table, int[] ids, int first,
            int count, Pad pad)
        {
            Array.Copy(bias, 0, to, toAt, m);
            var rows = pad.Rows;
            for (int i = 0; i < count; i++) rows[i] = ids[first + i] * m;
            ClassicMath.AddRows(to, toAt, m, table, rows, count);
            ClassicMath.Relu(to, toAt, m);
        }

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

        internal float Value(Pad pad)
        {
            var view = pad.View;
            float[] x = pad.Input, ent = pad.Entities;
            int e = entitySize;
            Array.Clear(x, 0, wideSize);
            for (int side = 0; side < 2; side++)
            {
                int n = side == 0 ? view.OwnMinions : view.FoeMinions;
                for (int i = 0; i < n; i++)
                {
                    int slot = side * 7 + i, at = slot * e;
                    Sum(ent, at, e, bMinion, eMinion, view.Minion, slot * ClassicTable.MinionWidth,
                        view.MinionCount[slot], pad);
                    ClassicMath.Add(x, side * e, ent, at, e);
                }
            }
            for (int i = 0; i < view.HandCount; i++)
            {
                int at = (14 + i) * e;
                Sum(ent, at, e, bHand, eHand, view.Hand, i * ClassicTable.HandWidth, ClassicTable.HandWidth, pad);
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

        private void SecondLook(ClassicTable view, Pad pad)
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

        internal void Policy(int n, Action<int, int[]> describe, float[] to, Pad pad)
        {
            Array.Clear(pad.HasSource, 0, pad.HasSource.Length);
            Array.Clear(pad.HasTarget, 0, pad.HasTarget.Length);
            var d = pad.Action; var z = pad.Z;
            Dense(pad.H2, 0, h2Size, wPolicy, bPolicy, pad.Policy, 0, PolicySize, pad);
            float top = float.NegativeInfinity;
            for (int k = 0; k < n; k++)
            {
                describe(k, d);
                Array.Copy(pad.Policy, z, PolicySize);
                for (int i = 0; i < 4; i++)
                    if (d[i] != ClassicTable.ActionTable - 1)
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
