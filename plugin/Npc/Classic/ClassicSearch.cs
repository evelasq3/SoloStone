using System;
using System.Collections.Generic;

namespace SoloStone.ClassicAi
{
    // Tree search over one's own turn, one line per Step(). Every line starts from a fresh guess of the hidden cards,
    // walks the tree by the network's move scores and the results so far, and is valued by the network where it leaves
    // the tree. An ended turn that is visited again is played on through two turns by the network.
    // Positions are keyed by what the searching player sees, so different move orders and equal draws share statistics.
    // The tree is kept within a turn. Nodes and edges live in arrays that are reused, so a line makes no garbage.
    internal sealed class ClassicSearch
    {
        private const double Explore = 0.6;          // weight of the network's move scores
        private const double Untried = 0.1;          // an untried move starts this far below its position's estimate
        private const int PlayedOnTurns = 2;         // the enemy's turn and one's own
        private const float Tail = .1f;              // played-on turns never take moves under this share of the best
        private const int MaxDepth = 64, NodeLimit = 100000;
        // A move whose last lines all won within this turn is taken as a sure win: passing it up for a line that only
        // looks as good is what a person notices. 0 switches the rule off.
        internal int SureStreak = 12;
        internal bool SolveWins = true;              // look for a win this turn before searching (ClassicLethal)
        private readonly ClassicLethal lethal = new ClassicLethal();
        private int solved = -1;                     // the root move that wins for sure, or -1

        private struct Node
        {
            public int First, Count, Visits;         // its edges
            public double Sum;
            public float Value;                      // the network's estimate
            public bool Ended;                       // the turn has passed to the opponent
        }

        private readonly ClassicNet net;
        private readonly ClassicNet.Pad pad;
        private readonly ClassicSim world = new ClassicSim();
        private readonly Dictionary<ulong, int> tree = new Dictionary<ulong, int>(4096);
        private Node[] nodes = new Node[1024];
        private int[] edgeAction = new int[16384], edgeVisits = new int[16384];
        private int[] edgeStreak = new int[16384];      // lines in a row that won before the turn passed
        private float[] edgePrior = new float[16384];
        private double[] edgeWin = new double[16384];
        private int nodeCount, edgeCount;
        private readonly int[] legal = new int[ClassicSim.MaxActions];
        private readonly float[] prior = new float[ClassicSim.MaxActions];
        private readonly int[] path = new int[MaxDepth];      // edges walked by the current line
        private readonly int[] pathNode = new int[MaxDepth];

        // The decision in progress.
        private ClassicSim root;
        private ClassicBelief belief;
        private bool[] allowed = new bool[ClassicSim.MaxActions];
        private int top, me, budget, seed, choices;

        internal int Lines { get; private set; }
        internal bool IsDone { get; private set; }

        internal ClassicSearch(ClassicNet net)
        {
            this.net = net;
            pad = net.NewPad();
        }

        // Drops the tree (a new turn or match).
        internal void Forget()
        {
            tree.Clear();
            nodeCount = edgeCount = 0;
        }

        // The network's estimate of v's chance to win.
        internal float Value(ClassicSim s, int v) => net.Value(s, v, pad);

        // What player v sees, in order (hand and board order name the actions).
        internal static ulong Key(ClassicSim s, int v)
        {
            ulong h = (ulong)(s.Turn * 4 + s.Current * 2 + (s.PickCount > 0 ? 1 : 0)) + 7;
            for (int q = 0; q < 2; q++)
            {
                var x = s.P[q == 0 ? v : 1 - v];
                h = Mix(h, (ulong)(uint)(x.Hp + 100) | (ulong)(uint)x.Armor << 10 | (ulong)(uint)(x.Mana & 63) << 20
                    | (ulong)(uint)x.Crystals << 26 | (ulong)(uint)x.HandCount << 32 | (ulong)(uint)x.DeckCount << 37
                    | (ulong)(uint)x.SecretCount << 44 | (ulong)(uint)x.Power << 48 | (ulong)(uint)x.BoardCount << 53
                    | (ulong)(uint)Math.Min(15, x.Fatigue) << 57);
                h = Mix(h, (ulong)(uint)(x.WeaponCard + 1) | (ulong)(uint)x.WeaponAttack << 10
                    | (ulong)(uint)x.WeaponDurability << 20 | (ulong)(uint)x.TempAttack << 26
                    | (ulong)(uint)x.Attacks << 36 | (ulong)(uint)x.OverloadOwed << 40
                    | (ulong)(uint)Math.Min(15, x.Played) << 45 | Bit(x.Frozen, 50) | Bit(x.Immune, 51)
                    | Bit(x.PowerUsed, 52) | Bit(x.CommandingShout, 53) | Bit(x.Preparation, 54) | Bit(x.KirinTor, 55)
                    | Bit(x.FreeSpells, 56) | Bit(x.MinionsPlayed > 0, 57) | (ulong)(uint)Math.Min(7, x.Headcracks) << 58);
                for (int i = 0; i < x.BoardCount; i++)
                {
                    ref Minion m = ref x.Board[i];
                    h = Mix(h, (ulong)(ushort)m.Card | (ulong)(uint)(m.Attack + 64) << 10
                        | (ulong)(uint)m.TempAttack << 20 | (ulong)(uint)(m.Health + 64) << 28
                        | (ulong)(uint)(m.MaxHealth + 64) << 38 | (ulong)m.Attacks << 48 | (ulong)m.Wisdom0 << 52
                        | (ulong)m.Wisdom1 << 56 | (ulong)m.Nightmare << 60);
                    h = Mix(h, (ulong)(uint)m.Flags | (ulong)m.Corrupt << 16 | (ulong)m.Treants << 24
                        | (ulong)m.Ancestral << 32 | (ulong)m.SpellBonus << 40);
                }
                if (q != 0) continue;
                for (int i = 0; i < x.HandCount; i++)
                    h = Mix(h, (ulong)(uint)x.Hand[i].Card << 8 | (ulong)(byte)x.Hand[i].CostMod);
                for (int i = 0; i < x.SecretCount; i++) h = Mix(h, (ulong)(uint)x.Secrets[i]);
            }
            for (int i = 0; i < s.PickCount && s.Current == v; i++) h = Mix(h, (ulong)(uint)s.Picks[i]);
            return h;
        }

        private static ulong Bit(bool value, int at) => value ? 1UL << at : 0;

        private static ulong Mix(ulong h, ulong x)
        {
            h ^= x + 0x9E3779B97F4A7C15UL + (h << 6) + (h >> 2);
            h *= 0xFF51AFD7ED558CCDUL;
            return h ^ h >> 32;
        }

        // Starts a decision in `position` (the player to act searches; `position` must not change until it is over).
        // actions/count: its legal actions as LegalActions writes them; usable[k]: whether actions[k] may be chosen.
        internal void Begin(ClassicSim position, ClassicBelief beliefs, int[] actions, bool[] usable, int count,
            int lines, int diceSeed)
        {
            root = position; belief = beliefs; budget = lines; seed = diceSeed;
            me = position.Current;
            Lines = 0;
            if (nodeCount > NodeLimit) Forget();
            ulong key = Key(position, me);
            if (!tree.TryGetValue(key, out top) || !SameActions(top, actions, count))
            {
                top = Expand(position);
                tree[key] = top;
            }
            var node = nodes[top];
            choices = 0;
            for (int k = 0; k < node.Count; k++)
            {
                allowed[k] = k < count && usable[k];
                if (allowed[k]) choices++;
            }
            IsDone = choices <= 1 || budget <= 0;
            for (int k = 0; k < node.Count; k++) IsDone |= allowed[k] && Sure(node.First + k);
            solved = -1;
            if (SolveWins && !IsDone) lethal.Begin(position, beliefs, diceSeed);
        }

        private bool SameActions(int at, int[] actions, int count)
        {
            var node = nodes[at];
            if (node.Ended || node.Count != count) return false;
            for (int k = 0; k < count; k++) if (edgeAction[node.First + k] != actions[k]) return false;
            return true;
        }

        // One search line.
        internal void Step()
        {
            if (IsDone) return;
            if (SolveWins && !lethal.IsDone)
            {
                lethal.Step();
                if (lethal.Move >= 0) Solved(lethal.Move);
                return;
            }
            int move = Pick(top, true);
            // Every first move meets the same sequence of guessed worlds, so moves are compared on equal luck.
            world.CopyFrom(root);
            belief.Deal(world, me, unchecked(seed * 1000003 + edgeVisits[nodes[top].First + move]));
            Line(move);
            Lines++;
            if (Lines >= budget || Sure(nodes[top].First + move)) IsDone = true;
            else if (Lines > 32 && (Lines & 15) == 0) StopIfDecided();
        }

        private void Solved(int action)
        {
            var node = nodes[top];
            for (int k = 0; k < node.Count; k++)
                if (allowed[k] && edgeAction[node.First + k] == action) solved = k;
            IsDone = solved >= 0;
        }

        private bool Sure(int edge) => SureStreak > 0 && edgeStreak[edge] >= SureStreak;

        // Stops once no other move can catch up with the most visited one.
        private void StopIfDecided()
        {
            var node = nodes[top];
            int a = 0, b = 0;
            for (int k = 0; k < node.Count; k++)
            {
                if (!allowed[k]) continue;
                int n = edgeVisits[node.First + k];
                if (n > a) { b = a; a = n; }
                else if (n > b) b = n;
            }
            if (a - b > budget - Lines) IsDone = true;
        }

        // The index, among the root's actions, of the best one so far: a sure win, else the most visited, then the best
        // result, and before any line the network's favourite.
        internal int Best()
        {
            var node = nodes[top];
            if (solved >= 0) return solved;
            int best = -1;
            for (int k = 0; k < node.Count; k++)
            {
                if (!allowed[k]) continue;
                if (best < 0) { best = k; continue; }
                int e = node.First + k, b = node.First + best;
                if (Sure(e) != Sure(b))
                {
                    if (Sure(e)) best = k;
                }
                else if (edgeVisits[e] != edgeVisits[b])
                {
                    if (edgeVisits[e] > edgeVisits[b]) best = k;
                }
                else if (edgeVisits[e] > 0 ? edgeWin[e] > edgeWin[b] : edgePrior[e] > edgePrior[b]) best = k;
            }
            return best;
        }

        // The estimated chance to win.
        internal double Win
        {
            get
            {
                if (solved >= 0) return 1;
                var node = nodes[top];
                return node.Visits > 0 ? node.Sum / node.Visits : node.Value;
            }
        }

        private void Reserve(int edges)
        {
            if (nodeCount == nodes.Length) Array.Resize(ref nodes, nodes.Length * 2);
            if (edgeCount + edges <= edgeAction.Length) return;
            int size = Math.Max(edgeAction.Length * 2, edgeCount + edges);
            Array.Resize(ref edgeAction, size);
            Array.Resize(ref edgeVisits, size);
            Array.Resize(ref edgeStreak, size);
            Array.Resize(ref edgePrior, size);
            Array.Resize(ref edgeWin, size);
        }

        // Adds the node of a position, valued for the searching player.
        private int Expand(ClassicSim s)
        {
            float value = net.Value(s, me, pad);
            bool ended = s.Current != me;
            int n = ended ? 0 : s.LegalActions(legal);
            Reserve(n);
            int at = nodeCount++;
            nodes[at] = new Node { First = edgeCount, Count = n, Value = value, Ended = ended };
            if (n > 1) net.Policy(s, legal, n, prior, pad);      // the pad still holds this position
            else if (n == 1) prior[0] = 1;
            for (int k = 0; k < n; k++)
            {
                edgeAction[edgeCount] = legal[k];
                edgePrior[edgeCount] = prior[k];
                edgeVisits[edgeCount] = 0;
                edgeStreak[edgeCount] = 0;
                edgeWin[edgeCount] = 0;
                edgeCount++;
            }
            return at;
        }

        // Walks one line from the root, starting with its move `first`, and backs the result up.
        private void Line(int first)
        {
            int at = top, depth = 0;
            double v;
            bool wonNow = false;                              // won before the turn passed
            while (true)
            {
                if (nodes[at].Ended)
                {
                    v = nodes[at].Visits > 0 ? PlayOn() : nodes[at].Value;
                    nodes[at].Visits++;
                    nodes[at].Sum += v;
                    break;
                }
                if (nodes[at].Count == 0) { v = nodes[at].Value; break; }
                int k = depth == 0 ? first : Pick(at, false);
                int edge = nodes[at].First + k;
                pathNode[depth] = at;
                path[depth++] = edge;
                world.Do(edgeAction[edge]);
                if (world.Winner >= 0)
                {
                    v = Result();
                    wonNow = world.Winner == me && world.Current == me;
                    break;
                }
                ulong key = Key(world, me);
                if (tree.TryGetValue(key, out int next))
                {
                    if (depth < MaxDepth - 1) { at = next; continue; }
                    v = nodes[next].Value;
                    break;
                }
                next = Expand(world);
                tree[key] = next;
                v = nodes[next].Value;
                if (nodes[next].Ended) { nodes[next].Visits = 1; nodes[next].Sum = v; }
                break;
            }
            for (int i = 0; i < depth; i++)
            {
                edgeVisits[path[i]]++;
                edgeWin[path[i]] += v;
                edgeStreak[path[i]] = wonNow ? edgeStreak[path[i]] + 1 : 0;
                nodes[pathNode[i]].Visits++;
                nodes[pathNode[i]].Sum += v;
            }
        }

        private double Result() => world.Winner == me ? 1 : world.Winner == 2 ? .5 : 0;

        // Which of a node's moves to walk next.
        private int Pick(int at, bool atRoot)
        {
            var node = nodes[at];
            double reach = Explore * Math.Sqrt(node.Visits + 1), best = double.NegativeInfinity;
            double fresh = (node.Visits > 0 ? node.Sum / node.Visits : node.Value) - Untried;
            int got = 0;
            for (int k = 0; k < node.Count; k++)
            {
                if (atRoot && !allowed[k]) continue;
                int e = node.First + k, n = edgeVisits[e];
                double q = n > 0 ? edgeWin[e] / n : fresh, u = q + reach * edgePrior[e] / (1 + n);
                if (u > best) { best = u; got = k; }
            }
            return got;
        }

        // Plays both sides on with the network's move scores, each from its own view of the guessed world.
        private double PlayOn()
        {
            int until = world.Turn + PlayedOnTurns;
            for (int step = 0; step < 400 && world.Winner < 0 && world.Turn < until; step++)
            {
                int n = world.LegalActions(legal), k = 0;
                if (n > 1)
                {
                    net.Value(world, world.Current, pad);
                    net.Policy(world, legal, n, prior, pad);
                    k = Sample(n);
                }
                world.Do(legal[k]);
            }
            return world.Winner >= 0 ? Result() : net.Value(world, me, pad);
        }

        // A move drawn by its share, but not from the long tail.
        private int Sample(int n)
        {
            float max = 0, total = 0;
            for (int i = 0; i < n; i++) max = Math.Max(max, prior[i]);
            for (int i = 0; i < n; i++)
            {
                if (prior[i] < Tail * max) prior[i] = 0;
                total += prior[i];
            }
            double r = world.Roll(1 << 24) / (double)(1 << 24) * total;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (prior[i] <= 0) continue;
                k = i;
                r -= prior[i];
                if (r <= 0) break;
            }
            return k;
        }
    }
}
