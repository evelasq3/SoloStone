using System;
using System.Collections.Generic;

namespace SoloStone.ClassicAi
{
    // A depth-first search for a sequence of own actions that wins this turn. It runs in one guessed world and accepts a
    // sequence only if it also wins in many others, so it sees nothing the player cannot and does not count on luck.
    // The tree search alone often misses such a win: with every move already near 100% nothing leads it down the line.
    internal sealed class ClassicLethal
    {
        private const int MaxDepth = 10, NodeLimit = 40000, Slice = 400, Worlds = 64, MaxRejected = 16;

        private sealed class Level
        {
            internal readonly ClassicSim Sim = new ClassicSim();
            internal readonly int[] Actions = new int[ClassicSim.MaxActions];
            internal int Count, Next;
        }

        private readonly Level[] levels = new Level[MaxDepth];
        private readonly ClassicSim world = new ClassicSim();
        private readonly int[] line = new int[MaxDepth];
        private readonly int[] legal = new int[ClassicSim.MaxActions];
        private readonly HashSet<ulong> seen = new HashSet<ulong>();
        private ClassicSim root;
        private ClassicBelief belief;
        private int me, seed, depth, at, nodes, rejected;

        internal bool IsDone { get; private set; } = true;
        // The first action of a sure win, or -1.
        internal int Move { get; private set; } = -1;

        // position: the player to act searches; it must not change until the search is over.
        internal void Begin(ClassicSim position, ClassicBelief beliefs, int diceSeed)
        {
            root = position; belief = beliefs; seed = diceSeed;
            me = position.Current;
            Move = -1;
            IsDone = false;
            nodes = rejected = 0;
            depth = 1;
            Restart();
        }

        private void Restart()
        {
            if (levels[0] == null) for (int i = 0; i < MaxDepth; i++) levels[i] = new Level();
            var first = levels[0];
            first.Sim.CopyFrom(root);
            belief.Deal(first.Sim, me, seed);
            seen.Clear();
            at = 0;
            Open(first);
        }

        // Looks at up to Slice more positions: sequences of one action first, then of two, and so on.
        internal void Step()
        {
            for (int left = Slice; left > 0 && !IsDone; left--)
            {
                var level = levels[at];
                if (level.Next >= level.Count)
                {
                    if (at > 0) at--;
                    else if (depth == MaxDepth) IsDone = true;
                    else
                    {
                        // Short wins first (no detours), then longer ones in bigger steps.
                        depth = depth < 4 ? depth + 1 : depth == 4 ? 7 : MaxDepth;
                        Restart();
                    }
                    continue;
                }
                int action = level.Actions[level.Next++];
                var next = at + 1 < MaxDepth ? levels[at + 1].Sim : world;
                next.CopyFrom(level.Sim);
                next.Do(action);
                line[at] = action;
                if (++nodes >= NodeLimit) IsDone = true;
                if (next.Winner == me)
                {
                    if (Certain(at + 1)) { Move = line[0]; IsDone = true; }
                    else if (++rejected >= MaxRejected) IsDone = true;
                }
                else if (next.Winner < 0 && at + 1 < depth
                    && seen.Add(ClassicSearch.Key(next, me) * 31 + (ulong)(depth - at)))
                    Open(levels[++at]);
            }
        }

        // The actions to try from a level's position, those aimed at the enemy hero first.
        private void Open(Level level)
        {
            int n = level.Sim.LegalActions(level.Actions), face = (1 - me) * 8 + ClassicSim.Hero;
            level.Count = 0;
            level.Next = 0;
            for (int i = 0; i < n; i++)
            {
                int action = level.Actions[i];
                if (ClassicSim.TypeOf(action) != ClassicSim.EndTurnType) level.Actions[level.Count++] = action;
            }
            for (int i = 0, front = 0; i < level.Count; i++)
            {
                int action = level.Actions[i];
                if (ClassicSim.TargetOf(action) != face) continue;
                level.Actions[i] = level.Actions[front];
                level.Actions[front++] = action;
            }
        }

        private bool Certain(int length)
        {
            for (int w = 0; w < Worlds; w++)
            {
                world.CopyFrom(root);
                belief.Deal(world, me, unchecked(seed * 31 + 101 + w));
                for (int i = 0; i < length && world.Winner < 0; i++)
                {
                    int n = world.LegalActions(legal);
                    if (Array.IndexOf(legal, line[i], 0, n) < 0) return false;
                    world.Do(line[i]);
                }
                if (world.Winner != me) return false;
            }
            return true;
        }
    }
}
