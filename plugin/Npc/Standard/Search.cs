namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;

    /// Tree search over one's own turn, one line per Step(). Every line starts from a fresh guess of the hidden cards (Belief), walks
    /// the tree by the network's move scores and the results so far, and is valued by the network where it leaves the tree. An ended
    /// turn that lines reach again is played on through the enemy's answer and the own next turn first (PlayOn). Positions are keyed
    /// by what the searching player would see, so different move orders and equal draws share statistics. Nothing here depends on
    /// time or on the game's own dice.
    internal sealed class Search
    {
        private const double Explore = .6;       // weight of the network's move scores
        private const double Untried = .1;       // an untried move starts this far below its position's estimate
        private const int SureWin = 12;          // a move whose last lines, this many, all won this very turn is taken
        private const int MaxNodes = 400000, MaxDepth = 60;
        private const int Ahead = 2, MaxAhead = 400;      // turns that an ended turn is played on, the enemy's first; moves at most
        private const float Rare = .1f;          // moves scored below this share of the best are never played there

        private sealed class Node
        {
            public int[] act;
            public float[] prior;
            public int[] n;
            public int[] attempts;
            public double[] w;
            public int[] kill;
            public bool[] failed;
            public int visits;
            public double sum;
            public float value;
            public bool ended;
        }

        private readonly Net net;
        private readonly Action<Sim, Belief, int, int> prepareWorld;
        private readonly Net.Pad pad = new Net.Pad();
        private readonly Dictionary<ulong, Node> tree = new Dictionary<ulong, Node>();
        private readonly Sim world = new Sim();
        private readonly int[] legal = new int[Sim.MaxActs];
        private readonly float[] prior = new float[Sim.MaxActs];
        private readonly List<(Node node, int k)> path = new List<(Node, int)>();
        private Sim root;
        private Belief belief;
        private Node top;
        private bool[] usable;
        private int[] successful, freshKills;
        private int completed;
        private double completedValue;
        private int me, limit, dice, turn;

        internal Search(Net net, Action<Sim, Belief, int, int> prepareWorld = null)
        {
            this.net = net;
            this.prepareWorld = prepareWorld ?? ((world, belief, seat, seed) => belief.Deal(world, seat, seed));
        }
        internal int Lines { get; private set; }
        internal int Broken { get; private set; }      // lines that a mistake in a card's rules ended
        internal bool IsDone { get; private set; }
        /// The chance to win that the search sees.
        internal double Win => Sure() >= 0 ? 1 : completed > 0 ? completedValue / completed : top.value;
        internal float Value(Sim s, int v) => net.Value(s, v, pad);
        internal void Forget() => tree.Clear();

        /// root: the position with the player to act; usable: which of its n legal moves (Sim.Legal gave them) may be chosen.
        internal void Begin(Sim root, Belief belief, int[] moves, bool[] usable, int n, int lines, int seed)
        {
            this.root = root;
            this.belief = belief;
            this.usable = usable;
            me = root.cur;
            turn = root.turn;
            limit = lines;
            dice = seed;
            Lines = Broken = 0;
            successful = new int[n];
            freshKills = new int[n];
            completed = 0;
            completedValue = 0;
            if (tree.Count > MaxNodes) tree.Clear();
            ulong key = Key(root, me);
            if (!tree.TryGetValue(key, out top) || !Same(top.act, moves, n)) { top = Expand(root, out _); tree[key] = top; }
            IsDone = n == 1;
        }

        private static bool Same(int[] a, int[] b, int n)
        {
            if (a == null || a.Length != n) return false;
            for (int i = 0; i < n; i++) if (a[i] != b[i]) return false;
            return true;
        }

        internal void Step()
        {
            if (IsDone) return;
            // Every first move meets the same sequence of guessed worlds, so moves are compared on equal luck.
            int move = Pick(top, true), z = unchecked(dice * 1000003 + top.attempts[move]++);
            path.Clear();
            Lines++;
            // Failed worlds spend an attempt without contributing to the search statistics.
            try
            {
                world.CopyFrom(root);
                prepareWorld(world, belief, me, z);
                completedValue += Line(move);
                completed++;
                successful[move]++;
                freshKills[move] = SameTurnWin ? freshKills[move] + 1 : 0;
            }
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                Broken++;
                foreach (var (node, k) in path) MarkFailed(node, k);
                if (path.Count == 0) MarkFailed(top, move);
                // Often is another matter: then the estimate is worth nothing, and the usual AI takes over.
                if (Broken > 20 && Broken > Lines / 10) throw new InvalidOperationException(Broken + " of " + Lines + " lines broke: "
                    + error.Message, error);
            }
            IsDone = Settled();
        }

        // All lines played, a sure win, or no other move can catch up.
        private bool Settled()
        {
            if (Lines >= limit) return true;
            if ((Lines & 7) == 7 && Sure() >= 0) return true;
            if (Lines <= 32 || (Lines & 15) != 0) return false;
            int a = 0, b = 0;
            for (int k = 0; k < successful.Length; k++) if (!usable[k]) continue; else if (successful[k] > a)
            {
                b = a;
                a = successful[k];
            }
            else if (successful[k] > b) b = successful[k];
            return a - b > limit - Lines && successful[Best(evaluatedOnly: true)] == a;
        }
        private int Sure()
        {
            int take = -1;
            for (int k = 0; k < top.act.Length; k++)
                if (usable[k] && freshKills[k] >= SureWin && (take < 0 || freshKills[k] > freshKills[take])) take = k;
            return take;
        }

        /// The index of the best move so far: the most visited one.
        internal int Best(bool evaluatedOnly = false)
        {
            int best = Sure();
            if (best >= 0 && (!evaluatedOnly || successful[best] > 0)) return best;
            best = -1;
            for (int k = 0; k < top.act.Length; k++)
                if (usable[k] && (!evaluatedOnly || successful[k] > 0) && (best < 0 || top.n[k] > top.n[best] || top.n[k] == top.n[best] && top.n[k] > 0 && top.w[k] > top.w[best]))
                    best = k;
            return best;
        }

        private Node Expand(Sim s, out double value)
        {
            var node = new Node { value = Value(s, me) };
            value = node.value;
            if (s.cur != me) { node.ended = true; return node; }
            int n = s.Legal(legal);
            node.act = new int[n];
            Array.Copy(legal, node.act, n);
            node.prior = new float[n];
            node.n = new int[n];
            node.attempts = new int[n];
            node.w = new double[n];
            node.kill = new int[n];
            if (n > 1) { net.Policy(s, legal, n, prior, pad); Array.Copy(prior, node.prior, n); } else node.prior[0] = 1;
            return node;
        }

        private bool SameTurnWin => world.winner == me && world.turn == turn;

        private double Line(int first)
        {
            Node node = top;
            double v;
            while (true)
            {
                if (node.ended) { v = node.visits > 0 ? PlayOn() : node.value; node.visits++; node.sum += v; break; }
                int k = first;
                if (path.Count != 0)
                {
                    k = Pick(node, false);
                    node.attempts[k]++;
                }
                path.Add((node, k));
                world.Do(node.act[k]);
                if (world.winner >= 0) { v = world.winner == me ? 1 : world.winner == 2 ? .5 : 0; break; }
                ulong key = Key(world, me);
                if (tree.TryGetValue(key, out var next)) { if (path.Count < MaxDepth) { node = next; continue; } v = next.value; break; }
                next = Expand(world, out v);
                tree[key] = next;
                if (next.ended) { next.visits = 1; next.sum = v; }
                break;
            }
            // A win this very turn beats a very good position: a move whose last lines all won at once is followed up.
            bool won = SameTurnWin;
            foreach (var (at, k) in path)
            {
                at.failed = null;
                at.n[k]++;
                at.w[k] += v;
                at.visits++;
                at.sum += v;
                at.kill[k] = won ? at.kill[k] + 1 : 0;
            }
            return v;
        }

        // What becomes of an ended turn: both sides play on by the network's move scores, sampled but not from the long tail.
        private double PlayOn()
        {
            int until = world.turn + Ahead;
            for (int step = 0; step < MaxAhead && world.winner < 0 && world.turn < until; step++)
            {
                int n = world.Legal(legal), k = 0;
                if (n > 1)
                {
                    net.Value(world, world.cur, pad);
                    net.Policy(world, legal, n, prior, pad);
                    float max = 0, total = 0;
                    for (int i = 0; i < n; i++) max = Math.Max(max, prior[i]);
                    for (int i = 0; i < n; i++)
                    {
                        if (prior[i] < Rare * max) prior[i] = 0;
                        total += prior[i];
                    }
                    double r = world.Roll(1 << 24) / (double)(1 << 24) * total;
                    for (int i = 0; i < n; i++)
                    {
                        if (prior[i] <= 0) continue;
                        k = i;
                        r -= prior[i];
                        if (r <= 0) break;
                    }
                }
                world.Do(legal[k]);
            }
            return world.winner >= 0 ? world.winner == me ? 1 : world.winner == 2 ? .5 : 0 : Value(world, me);
        }

        private static void MarkFailed(Node node, int move)
        {
            if (node.failed == null) node.failed = new bool[node.act.Length];
            node.failed[move] = true;
        }

        private int Pick(Node node, bool atRoot)
        {
            // Retry a failed edge only after every currently usable edge has failed in this sweep.
            if (node.failed != null)
            {
                bool available = false;
                for (int k = 0; k < node.act.Length; k++)
                    if ((!atRoot || usable[k]) && !node.failed[k]) { available = true; break; }
                if (!available) node.failed = null;
            }
            int sure = -1;
            for (int k = 0; k < node.kill.Length; k++)
                if (node.failed?[k] != true && node.kill[k] > 0 && (!atRoot || usable[k]) && (sure < 0 || node.kill[k] > node.kill[sure])) sure = k;
            if (sure >= 0) return sure;
            double weight = Explore * Math.Sqrt(node.visits + 1), high = double.NegativeInfinity;
            int best = 0;
            double fresh = (node.visits > 0 ? node.sum / node.visits : node.value) - Untried;
            for (int k = 0; k < node.act.Length; k++)
            {
                if (node.failed?[k] == true || atRoot && !usable[k]) continue;
                double q = node.n[k] > 0 ? node.w[k] / node.n[k] : fresh, u = q + weight * node.prior[k] / (1 + node.attempts[k]);
                if (u > high) { high = u; best = k; }
            }
            return best;
        }

        private static ulong Mix(ulong h, ulong x)
        {
            h ^= x + 0x9E3779B97F4A7C15UL + (h << 6) + (h >> 2);
            h *= 0xFF51AFD7ED558CCDUL;
            return h ^ h >> 32;
        }
        // In order: hand and board order name the moves.
        /// The position as player v sees it, in one number.
        internal static ulong Key(Sim s, int v)
        {
            ulong h = (ulong)(s.turn * 4 + s.cur * 2 + (s.npick > 0 ? 1 : 0)) + 7;
            for (int q = 0; q < 2; q++)
            {
                var x = s.p[q == 0 ? v : 1 - v];
                h = Mix(h, (ulong)(uint)(x.hp + 100) | (ulong)(uint)x.armor << 10 | (ulong)(uint)x.mana << 20
                    | (ulong)(uint)x.crystals << 26 | (ulong)(uint)x.nh << 32 | (ulong)(uint)x.nd << 37 | (ulong)(uint)x.nx << 44
                    | (ulong)(uint)x.nb << 48 | (ulong)(uint)Math.Min(15, x.fatigue) << 52 | (ulong)(uint)Math.Min(200, x.maxHp) << 56);
                h = Mix(h, UnsignedBits(x.wCard) | (ulong)(uint)(x.wAtk + x.wTmp + 64) << 16 | (ulong)(uint)x.wDur << 26
                    | (ulong)(uint)(x.tmp + 64) << 34 | (ulong)(uint)x.atkN << 44 | (ulong)(uint)x.owed << 48
                    | (ulong)(uint)Math.Min(15, x.nbag) << 53 | (ulong)(uint)Math.Min(3, x.extraTurns) << 58
                    | (ulong)(uint)Math.Min(1, x.powerUses) << 60 | (ulong)(uint)Math.Min(1, x.power2Uses) << 61);
                h = Mix(h, x.fl ^ x.tfl << 28 ^ (x.wFl | x.wtFl) << 40);
                h = Mix(h, UnsignedBits(x.power) | (ulong)(uint)x.power2 << 16 | (ulong)(uint)x.pd << 32);
                h = Mix(h, (ulong)(uint)x.wd | (ulong)(uint)x.wd2 << 24 | (ulong)(uint)x.w0.code << 40);
                for (int k = 0; k < K.n; k++) if (x.k[k] != 0 && K.Told(k, x.k[k], q == 1) is var told && told != 0) h = Mix(h,
                    (ulong)(uint)told << 8 | (uint)k);
                for (int i = 0; i < x.nx; i++)
                {
                    ref Fx f = ref x.fx[i];
                    h = Mix(h, q == 1 && Db.D[f.code].Secret ? 3UL : UnsignedBits(f.code) | (ulong)(uint)f.turns << 16
                        | (ulong)(q == 1 && Db.D[f.code].Secretive ? 0 : Num(f.code, f.d)) << 32 | (ulong)Num(f.code, f.d2) << 48);
                }
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    h = Mix(h, UnsignedBits(m.card) | (ulong)(uint)(m.atk + 64) << 16
                        | (ulong)(uint)(m.tmp + 64) << 26 | (ulong)(uint)(m.hp + 64) << 36 | (ulong)(uint)(m.max + 64) << 46
                        | (ulong)(uint)m.atkN << 56 | (ulong)(uint)m.sp << 60);
                    h = Mix(h, m.fl ^ m.tfl << 24 ^ (ulong)m.sleep << 50);
                    if ((m.d | m.d2) != 0) h = Mix(h, (ulong)Num(m.card, m.d) << 20 | Num(m.card, m.d2));
                    if (m.e0.code != 0) h = Mix(h, UnsignedBits(m.e0.code) | (ulong)(uint)m.e1.code << 16
                                | (ulong)(uint)m.e2.code << 32 | (ulong)(uint)m.e3.code << 48);
                }
                if (q == 0)
                {
                    for (int i = 0; i < x.nh; i++) h = Mix(h, One(x.h[i]));
                    ulong left = 0;
                    for (int i = 0; i < x.nd; i++) left += One(x.d[i]);
                    h = Mix(h, left);     // the list that is left, not its order
                }
                else for (int i = 0; i < x.nh; i++) h = Mix(h, x.h[i].Is(Held.PUB) ? (ulong)(uint)x.h[i].card + 5 : 4);
                h = Mix(h, (ulong)(uint)x.ndead | (ulong)(uint)x.nplay << 16);
            }
            if (s.cur == v && s.npick > 0)
            {
                h = Mix(h, (ulong)(uint)s.pend.card << 32 | (uint)s.pend.stage);
                for (int i = 0; i < s.npick; i++) h = Mix(h, UnsignedBits(s.pick[i]) | (ulong)(uint)s.pickGift[i] << 16);
            }
            return h;
        }
        private static ulong UnsignedBits(int value) => unchecked((uint)value);

        // A card's own number, unless it is an entity id: those say nothing and differ from game to game.
        private static uint Num(int card, int d) => (uint)(Db.D[card].Data == null && d > 200 ? 1 : d) & 0xFFFF;
        private static ulong One(Held c)
        {
            ulong h = Mix(11, UnsignedBits(c.card) | (ulong)(byte)(c.mod + 64) << 16 | (ulong)(byte)(c.fix + 1) << 24
                | (ulong)(byte)(c.tmod + 64) << 32 | (ulong)(byte)(c.atk + 64) << 40 | (ulong)(byte)(c.hp + 64) << 48);
            ulong more = c.fl ^ (ulong)(uint)(c.st & (Held.TEMP | Held.PREPARED | Held.PREPARING | Held.LOCKED | Held.PAYHP
                | Held.CANPREPARE)) << 40;
            if (more != 0) h = Mix(h, more);
            if ((c.d | c.d2) != 0) h = Mix(h, (ulong)Num(c.card, c.d) << 20 | Num(c.card, c.d2));
            if (c.e0.code != 0) h = Mix(h, UnsignedBits(c.e0.code) | (ulong)(uint)c.e1.code << 16 | (ulong)(uint)c.e2.code << 32);
            return h;
        }
    }
}
