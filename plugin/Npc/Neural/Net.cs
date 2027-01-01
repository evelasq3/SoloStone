namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Tasks.PlayerTasks;

    internal sealed class Net
    {
        internal const int P = 64;
        private readonly int K, H1, H2, E, D, GW, Ctx, In, Wide, T;
        private const int R = View.N, StandardCounters = 96, WildCounters = 160;
        private readonly int[] counters;
        private readonly float[] tower, bTower, wUse;
        private readonly List<(float[] table, int first, int width)> uses = new List<(float[], int, int)>();
        private readonly Dictionary<string, int> wordPlace;
        private readonly HashSet<short> pool;
        private readonly float[] eMin, eHand, eDeck, eSeen, eDead, eGlob, eAct, bMin, bHand, bDeck, bSeen, bDead, bGlob,
            w1, b1, w2, b2, wv, bv, wc, bc, wSrc, wTgt, wOut;
        private readonly float[] wRoom, bRoom, wLook;
        private readonly float[][] wSelf = new float[3][], bSelf = new float[3][];

        internal Net(TextReader text, IReadOnlyList<string> words, IReadOnlyList<string> counterNames, HashSet<short> pool)
        {
            var r = new Numbers(text);
            K = r.Size();
            H1 = r.Size();
            H2 = r.Size();
            E = r.Size();
            D = r.Size();
            GW = r.Size();
            Ctx = r.Size();
            int featureCount = r.Size();
            const int minX = View.MinX, handX = View.HandX, actX = View.ActX;
            // Wild's file scales the cards that it learned later apart: a zero, then the count of the first part.
            bool wild = featureCount == 0;
            int prefix = wild ? r.Size() : featureCount;
            if (wild) featureCount = r.Size();
            int globX = View.CountAt + 2 * 8 * (wild ? WildCounters : StandardCounters);
            if (featureCount != words.Count || prefix <= 0 || prefix > featureCount)
                throw new InvalidDataException("The network was trained with other card features.");
            counters = View.Places(counterNames);
            this.pool = pool;
            wordPlace = CardWords.PlaceMap(words);
            In = E * 3 + D * 3 + GW;
            Wide = In + 3 * E;
            if (Wide > 2048 || H1 > 1024 || H2 > 512 || E > 256 || Ctx > 256)
                throw new InvalidDataException("The network is larger than the working memory.");
            int all = 0;
            void Use(float[] table, int first, int width) { uses.Add((table, first, width)); all += width; }
            eMin = new float[(R + minX) * E];
            eHand = new float[(R + handX) * E];
            eDeck = new float[(R + View.DeckX) * D];
            eSeen = new float[2 * R * D];
            eDead = new float[2 * R * D];
            eGlob = new float[(2 * R + globX) * GW];
            eAct = new float[(2 * R + actX) * P];
            Use(eMin, 0, E);
            Use(eHand, 0, E);
            Use(eDeck, 0, D);
            Use(eSeen, 0, D);
            Use(eSeen, R, D);
            Use(eDead, 0, D);
            Use(eDead, R, D);
            Use(eGlob, 0, GW);
            Use(eGlob, R, GW);
            Use(eAct, 0, P);
            Use(eAct, R + actX, P);
            T = all;
            float[] Table(int n)
            {
                r.Unit();
                return r.Table(n);
            }
            void Rest(float[] to, int rows, int width)
            {
                var own = Table((to.Length / width - rows) * width);
                Array.Copy(own, 0, to, rows * width, own.Length);
            }
            tower = new float[words.Count * K];
            Table(prefix * K).CopyTo(tower, 0);
            if (wild) Table((words.Count - prefix) * K).CopyTo(tower, prefix * K);
            bTower = Table(K);
            wUse = Table(K * T);
            Rest(eMin, R, E);
            Rest(eHand, R, E);
            Rest(eDeck, R, D);
            Rest(eGlob, 2 * R, GW);
            var act = Table(actX * P);
            Array.Copy(act, 0, eAct, R * P, act.Length);
            bMin = Table(E);
            bHand = Table(E);
            bDeck = Table(D);
            bSeen = Table(D);
            bDead = Table(D);
            bGlob = Table(GW);
            w1 = Table(Wide * H1);
            b1 = Table(H1);
            w2 = Table(H1 * H2);
            b2 = Table(H2);
            wv = Table(H2);
            bv = Table(1);
            wc = Table(H2 * P);
            bc = Table(P);
            wSrc = Table(E * P);
            wTgt = Table(E * P);
            wOut = Table(P);
            wRoom = Table(In * Ctx);
            bRoom = Table(Ctx);
            wLook = Table(Ctx * E);
            for (int k = 0; k < 3; k++) { wSelf[k] = Table(E * E); bSelf[k] = Table(E); }
            r.End();
            Catalog.Serve(this);
        }

        internal void BuildRow(short row, CardInfo info)
        {
            // The networks practised without Zilliax: an assembled one is told as its higher module.
            int part = info.Card == null || !DeckbuildingRules.IsZilliaxCard(info.Id) ? 0 : Math.Max(info.Card[GameTag.MODULAR_ENTITY_PART_1], info.Card[GameTag.MODULAR_ENTITY_PART_2]);
            short told = part == 0 ? (short)0 : Catalog.LookupRow(Cards.FromAssetId(part)?.Id);
            if (told == 0) told = row;
            else info = Catalog.At(told);
            FillRow(row, CardWords.FeaturesOf(info, wordPlace, pool.Contains(told)), new float[K], new float[T]);
        }

        private void FillRow(int row, int[] feats, float[] h, float[] o)
        {
            Array.Copy(bTower, h, K);
            foreach (int f in feats) Add(h, 0, tower, f * K, K);
            Relu(h, 0, K);
            Array.Clear(o, 0, T);
            for (int i = 0; i < K; i++) if (h[i] != 0) Axpy(h[i], wUse, i * T, o, T);
            int at = 0;
            foreach (var u in uses)
            {
                Array.Copy(o, at, u.table, (u.first + row) * u.width, u.width);
                at += u.width;
            }
        }

        internal sealed class Pad
        {
            internal readonly float[] x = new float[2048], h1 = new float[1024], h2 = new float[512], ent = new float[24 * 256],
                c = new float[P], src = new float[25 * P], tgt = new float[15 * P], nz = new float[2048], z = new float[P],
                none = new float[256], room = new float[256], look = new float[256], again = new float[256];
            internal readonly View view = new View();
            internal readonly short[] acts = new short[1024 * View.ActW], act = new short[View.ActW];
            internal readonly bool[] hasSrc = new bool[25], hasTgt = new bool[15];
            internal readonly int[] ix = new int[2048];
        }

        internal float Value(Game g, int v, SeatMemory mem, int oppSecrets, bool sampled, HashSet<int> pubEnemyHand, Pad pad)
        {
            pad.view.Read(g, v, mem, oppSecrets, sampled, pubEnemyHand, counters);
            return EvalView(pad);
        }

        internal float EvalView(Pad pad)
        {
            var view = pad.view;
            float[] x = pad.x, h1 = pad.h1, h2 = pad.h2, ent = pad.ent;
            Array.Clear(x, 0, Wide);
            for (int side = 0; side < 2; side++)
                for (int i = 0, n = side == 0 ? view.own : view.foe; i < n; i++)
                {
                    int slot = side * 7 + i;
                    Sum(ent, slot * E, bMin, eMin, view.min, slot * View.MinW, view.minN[slot], E);
                    Add(x, side * E, ent, slot * E, E);
                }
            for (int i = 0; i < view.nh; i++)
            {
                Sum(ent, (14 + i) * E, bHand, eHand, view.hand, i * View.HandW, view.handN[i], E);
                Add(x, 2 * E, ent, (14 + i) * E, E);
            }
            int p = 3 * E;
            Sum(x, p, bDeck, eDeck, view.deck, 0, view.nd, D);
            Sum(x, p + D, bSeen, eSeen, view.seen, 0, view.ns, D);
            Sum(x, p + 2 * D, bDead, eDead, view.dead, 0, view.nx, D);
            Sum(x, p + 3 * D, bGlob, eGlob, view.glob, 0, view.ng, GW);
            Dense(x, 0, In, wRoom, bRoom, pad.room, 0, Ctx, pad);
            Relu(pad.room, 0, Ctx);
            Dense(pad.room, 0, Ctx, wLook, pad.none, pad.look, 0, E, pad);
            for (int i = 0; i < 14 + view.nh; i++)
            {
                int kind = i < 7 ? 0 : i < 14 ? 1 : 2;
                if (kind == 0 && i >= view.own || kind == 1 && i - 7 >= view.foe) continue;
                Dense(ent, i * E, E, wSelf[kind], bSelf[kind], pad.again, 0, E, pad);
                Add(pad.again, 0, pad.look, 0, E);
                Relu(pad.again, 0, E);
                Array.Copy(pad.again, 0, ent, i * E, E);
                Add(x, In + kind * E, ent, i * E, E);
            }
            Dense(x, 0, Wide, w1, b1, h1, 0, H1, pad);
            Relu(h1, 0, H1);
            Dense(h1, 0, H1, w2, b2, h2, 0, H2, pad);
            Relu(h2, 0, H2);
            return 1 / (1 + (float)Math.Exp(-(Dot(h2, wv, H2) + bv[0])));
        }

        internal void Policy(Game g, List<PlayerTask> moves, int n, float[] to, Pad pad)
        {
            for (int k = 0; k < n; k++)
            {
                pad.view.Action(g, moves[k], pad.act);
                Array.Copy(pad.act, 0, pad.acts, k * View.ActW, View.ActW);
            }
            Array.Clear(pad.hasSrc, 0, pad.hasSrc.Length);
            Array.Clear(pad.hasTgt, 0, pad.hasTgt.Length);
            var d = pad.acts;
            float[] z = pad.z;
            Dense(pad.h2, 0, H2, wc, bc, pad.c, 0, P, pad);
            float top = float.NegativeInfinity;
            for (int k = 0; k < n; k++)
            {
                int at = k * View.ActW;
                Array.Copy(pad.c, z, P);
                for (int i = 0; i < 4; i++) if (d[at + i] >= 0) Add(z, 0, eAct, d[at + i] * P, P);
                int from = d[at + 4], t = d[at + 5];
                if (from > 0)
                {
                    if (!pad.hasSrc[from])
                    {
                        pad.hasSrc[from] = true;
                        Dense(pad.ent, (from - 1) * E, E, wSrc, pad.none, pad.src, from * P, P, pad);
                    }
                    Add(z, 0, pad.src, from * P, P);
                }
                if (t > 0)
                {
                    if (!pad.hasTgt[t])
                    {
                        pad.hasTgt[t] = true;
                        Dense(pad.ent, (t - 1) * E, E, wTgt, pad.none, pad.tgt, t * P, P, pad);
                    }
                    Add(z, 0, pad.tgt, t * P, P);
                }
                Relu(z, 0, P);
                float q = Dot(z, wOut, P);
                to[k] = q;
                if (q > top) top = q;
            }
            float total = 0;
            for (int k = 0; k < n; k++) total += to[k] = (float)Math.Exp(to[k] - top);
            for (int k = 0; k < n; k++) to[k] /= total;
        }

        private static void Fits(Array x, int at, int n)
        {
            if (at < 0 || n < 0 || at > x.Length - n)
                throw new IndexOutOfRangeException("the network was read outside its tables");
        }
        private static unsafe float Dot(float[] a, float[] b, int n)
        {
            Fits(a, 0, n); Fits(b, 0, n);
            float s = 0;
            fixed (float* p = a, q = b) for (int i = 0; i < n; i++) s += p[i] * q[i];
            return s;
        }
        private static unsafe void Add(float[] to, int o, float[] from, int f, int n)
        {
            Fits(to, o, n); Fits(from, f, n);
            fixed (float* p = &to[o], q = &from[f]) for (int i = 0; i < n; i++) p[i] += q[i];
        }
        private static unsafe void Axpy(float k, float[] from, int f, float[] to, int n)
        {
            Fits(from, f, n); Fits(to, 0, n);
            fixed (float* p = to, q = &from[f]) for (int i = 0; i < n; i++) p[i] += k * q[i];
        }
        private static unsafe void Relu(float[] x, int o, int n)
        {
            Fits(x, o, n);
            fixed (float* p = &x[o]) for (int i = 0; i < n; i++) if (p[i] < 0) p[i] = 0;
        }
        private static unsafe void Sum(float[] to, int o, float[] bias, float[] table, short[] ids, int first, int k, int m)
        {
            Fits(to, o, m); Fits(bias, 0, m); Fits(ids, first, k);
            for (int i = 0; i < k; i++) Fits(table, ids[first + i] * m, m);
            fixed (float* p = &to[o], b = bias, t = table) fixed (short* id = ids)
            {
                short* at = id + first;
                for (int i = 0; i < m; i++) p[i] = b[i];
                int j = 0;
                for (; j + 4 <= k; j += 4)
                {
                    float* q = t + at[j] * m, r = t + at[j + 1] * m, s = t + at[j + 2] * m, u = t + at[j + 3] * m;
                    for (int i = 0; i < m; i++) p[i] += q[i] + r[i] + s[i] + u[i];
                }
                for (; j < k; j++) { float* q = t + at[j] * m; for (int i = 0; i < m; i++) p[i] += q[i]; }
                for (int i = 0; i < m; i++) if (p[i] < 0) p[i] = 0;
            }
        }
        private static unsafe void Dense(float[] x, int f, int n, float[] t, float[] bias, float[] to, int o, int m, Pad pad)
        {
            Fits(x, f, n); Fits(t, 0, n * m); Fits(bias, 0, m); Fits(to, o, m); Fits(pad.nz, 0, n); Fits(pad.ix, 0, n);
            fixed (float* from = &x[f], w = t, b = bias, p = &to[o], nz = pad.nz) fixed (int* ix = pad.ix)
            {
                int k = 0;
                for (int i = 0; i < n; i++) if (from[i] != 0) { nz[k] = from[i]; ix[k++] = i * m; }
                for (int i = 0; i < m; i++) p[i] = b[i];
                int j = 0;
                for (; j + 4 <= k; j += 4)
                {
                    float c0 = nz[j], c1 = nz[j + 1], c2 = nz[j + 2], c3 = nz[j + 3];
                    float* q = w + ix[j], r = w + ix[j + 1], s = w + ix[j + 2], u = w + ix[j + 3];
                    for (int i = 0; i < m; i++) p[i] += c0 * q[i] + c1 * r[i] + c2 * s[i] + c3 * u[i];
                }
                for (; j < k; j++) { float c = nz[j]; float* q = w + ix[j]; for (int i = 0; i < m; i++) p[i] += c * q[i]; }
            }
        }
    }
}
