namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Decisions;
    using SabberStoneCore.Model.Entities;
    using SabberStoneCore.Tasks.PlayerTasks;

    internal sealed class Search
    {
        private const double Explore = .6;
        private const double Untried = .1;
        private const int SureWin = 12;
        private const int MaxNodes = 400000, MaxDepth = 60, MaxActs = 512;
        private const int Ahead = 2, MaxAhead = 400;
        private const float Rare = .1f;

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

        private readonly Evaluator net;
        private readonly float certainty;
        private readonly Dictionary<ulong, Node> tree = new Dictionary<ulong, Node>();
        private readonly List<PlayerTask> moveTasks = new List<PlayerTask>(64);
        private readonly int[] moveKeys = new int[MaxActs];
        private readonly float[] prior = new float[MaxActs];
        private readonly List<(Node node, int k)> path = new List<(Node, int)>();
        private readonly HashSet<int> pubEnemyHand = new HashSet<int>();

        private FairBotState fairView;
        private Game rootGame;
        private SeatMemory memory;
        private int oppSecrets;
        private Belief belief;
        private Game line;
        private Node top;
        private bool[] usable;
        private int[] successful, freshKills;
        private int completed;
        private double completedValue;
        private int me, limit, dice, turn, lineSeed;

        internal Search(Evaluator net, float certainty) { this.net = net; this.certainty = certainty; }
        internal string Refusal { get; private set; }
        internal int Lines { get; private set; }
        internal int Broken { get; private set; }
        internal bool IsDone { get; private set; }
        internal double Win => Sure() >= 0 ? 1 : completed > 0 ? completedValue / completed : top.value;
        internal void Forget() => tree.Clear();

        internal void Begin(FairBotState view, int seat, Belief belief, int[] rootKeys, List<PlayerTask> rootTasks,
            bool[] usable, int n, int lines, int seed)
        {
            fairView = view;
            rootGame = view.FingerprintGame;
            memory = view.Memory;
            oppSecrets = view.Facts.OpponentSecretCount;
            this.belief = belief;
            this.usable = usable;
            me = seat;
            turn = rootGame.Turn;
            limit = lines;
            dice = seed;
            Lines = Broken = 0;
            successful = new int[n];
            freshKills = new int[n];
            completed = 0;
            completedValue = 0;
            Refusal = null;
            if (tree.Count > MaxNodes) tree.Clear();

            ulong key = Key(rootGame, me, memory, oppSecrets, false, null);
            if (!tree.TryGetValue(key, out top) || !Same(top.act, rootKeys, n))
            {
                top = Expand(rootGame, rootKeys, rootTasks, n, false, out _);
                tree[key] = top;
            }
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
            int move = Pick(top, true), z = unchecked(dice * 1000003 + top.attempts[move]++);
            path.Clear();
            Lines++;
            try
            {
                DealGame(z);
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
                if (Broken > 20 && Broken > Lines / 10)
                {
                    Refusal = Broken + " of " + Lines + " lines broke: " + error.Message;
                    IsDone = true;
                    return;
                }
            }
            IsDone = Settled();
        }

        private void DealGame(int seed)
        {
            lineSeed = seed;
            line = fairView.FingerprintGame.CloneForSimulation((long)(uint)seed);
            line.RedactNeuralSetup();
            belief.Sample(rootGame, me, memory, oppSecrets, seed,
                out var hand, out var deck, out var secrets,
                out var ownDeckUnknowns, out var ownHandUnknowns);

            var own = me == 0 ? line.Player1 : line.Player2;
            var enemy = me == 0 ? line.Player2 : line.Player1;

            pubEnemyHand.Clear();
            for (int i = 0; i < enemy.HandZone.Count; i++)
                if ((i == memory.Coin && Catalog.CoinCard != null)
                    || (i < memory.Returned.Length && memory.Returned[i] && !(enemy.HandZone[i] is Unknown)))
                    pubEnemyHand.Add(enemy.HandZone[i].Id);

            if (ownDeckUnknowns != null)
                for (int i = 0; i < ownDeckUnknowns.Length && i < own.DeckZone.Count; i++)
                    if (ownDeckUnknowns[i] != null) FairBotState.ReplaceUnknown(line, own, own.DeckZone[i], ownDeckUnknowns[i]);
            if (ownHandUnknowns != null)
                for (int i = 0; i < ownHandUnknowns.Length && i < own.HandZone.Count; i++)
                    if (ownHandUnknowns[i] != null) FairBotState.ReplaceUnknown(line, own, own.HandZone[i], ownHandUnknowns[i]);

            fairView.InstallGuess(line, me, hand, deck, secrets);
        }

        private bool Settled()
        {
            if (Lines >= limit) return true;
            if ((Lines & 7) == 7 && Sure() >= 0) return true;
            if (Lines <= 32 || (Lines & 15) != 0) return false;
            int a = 0, b = 0;
            for (int k = 0; k < successful.Length; k++)
                if (!usable[k]) continue;
                else if (successful[k] > a) { b = a; a = successful[k]; }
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

        internal int Lead
        {
            get
            {
                int best = Best(evaluatedOnly: true), next = 0;
                if (best < 0) return 0;
                for (int k = 0; k < usable.Length; k++) if (usable[k] && k != best) next = Math.Max(next, top.n[k]);
                return top.n[best] - next;
            }
        }

        internal int Best(bool evaluatedOnly)
        {
            if (Refusal != null) return -1;
            int best = Sure();
            if (best >= 0 && (!evaluatedOnly || successful[best] > 0)) return best;
            best = -1;
            for (int k = 0; k < top.act.Length; k++)
                if (usable[k] && (!evaluatedOnly || successful[k] > 0)
                    && (best < 0 || top.n[k] > top.n[best] || top.n[k] == top.n[best] && top.n[k] > 0 && top.w[k] > top.w[best]))
                    best = k;
            return best;
        }

        private void Policy(Game g, List<PlayerTask> tasks, int n)
        {
            net.Policy(g, tasks, n, prior);
            if (certainty == 1) return;
            double total = 0;
            for (int k = 0; k < n; k++) total += prior[k] = (float)Math.Pow(prior[k], certainty);
            for (int k = 0; k < n; k++) prior[k] = (float)(prior[k] / total);
        }

        private Node Expand(Game g, int[] keys, List<PlayerTask> tasks, int n, bool sampled, out double value)
        {
            var node = new Node { value = net.Value(g, me, memory, oppSecrets, sampled, sampled ? pubEnemyHand : null) };
            value = node.value;
            int cur = g.CurrentPlayer == g.Player1 ? 0 : 1;
            if (cur != me) { node.ended = true; return node; }
            node.act = new int[n];
            Array.Copy(keys, node.act, n);
            node.prior = new float[n];
            node.n = new int[n];
            node.attempts = new int[n];
            node.w = new double[n];
            node.kill = new int[n];
            if (n > 1) { Policy(g, tasks, n); Array.Copy(prior, node.prior, n); }
            else node.prior[0] = 1;
            return node;
        }

        private int Winner(Game g) =>
            g.State != State.COMPLETE ? -1
            : g.Player1.PlayState == PlayState.WON ? 0
            : g.Player2.PlayState == PlayState.WON ? 1 : 2;

        private bool SameTurnWin => Winner(line) == me && line.Turn == turn;

        private double Line(int first)
        {
            Node node = top;
            double v;
            while (true)
            {
                if (node.ended) { v = PlayOn(); break; }
                int k = first;
                if (path.Count != 0)
                {
                    k = Pick(node, false);
                    node.attempts[k]++;
                }
                path.Add((node, k));
                var task = Moves.ResolveKey(line, node.act[k]);
                if (task == null) { v = node.value; break; }
                PlayGame(task);

                int w = Winner(line);
                if (w >= 0) { v = w == me ? 1 : w == 2 ? .5 : 0; break; }

                ulong key = Key(line, me, memory, oppSecrets, true, pubEnemyHand);
                if (tree.TryGetValue(key, out var next))
                {
                    if (path.Count < MaxDepth) { node = next; continue; }
                    v = next.value;
                    break;
                }
                int n = NextOffer(line) ? 0 : Moves.List(line, moveTasks, moveKeys, MaxActs);
                if (n == 0) { v = net.Value(line, me, memory, oppSecrets, true, pubEnemyHand); break; }
                next = Expand(line, moveKeys, moveTasks, n, true, out v);
                tree[key] = next;
                break;
            }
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

        /// The game has already dealt the next offer of a card that asks twice (Branching Paths), but its player can't see it yet:
        /// the line ends with the first answer.
        private static bool NextOffer(Game g)
        {
            var choice = g.Player1.Choice ?? g.Player2.Choice;
            return choice?.Choices != null && choice.Choices.Any(id => g.IdEntityDic.TryGetValue(id, out var offer) && offer is Unknown);
        }

        private double PlayOn()
        {
            int until = line.Turn + Ahead;
            for (int step = 0; step < MaxAhead && Winner(line) < 0 && line.Turn < until; step++)
            {
                int n = NextOffer(line) ? 0 : Moves.List(line, moveTasks, moveKeys, MaxActs);
                if (n == 0) break;
                int k = 0;
                if (n > 1)
                {
                    int cur = line.CurrentPlayer == line.Player1 ? 0 : 1;
                    bool isMeTurn = cur == me;
                    int curOppSecrets = isMeTurn ? oppSecrets : (me == 0 ? line.Player1 : line.Player2).SecretZone.Count(z => z.IsSecret);
                    net.Value(line, cur, isMeTurn ? memory : null, curOppSecrets, true, isMeTurn ? pubEnemyHand : null);
                    Policy(line, moveTasks, n);
                    float max = 0, total = 0;
                    for (int i = 0; i < n; i++) max = Math.Max(max, prior[i]);
                    for (int i = 0; i < n; i++)
                    {
                        if (prior[i] < Rare * max) prior[i] = 0;
                        total += prior[i];
                    }
                    var rng = new Belief.Dice((ulong)(uint)unchecked(lineSeed * 997 + step * 31 + 17));
                    double r = (rng.Next(1 << 24) / (double)(1 << 24)) * total;
                    for (int i = 0; i < n; i++)
                    {
                        if (prior[i] <= 0) continue;
                        k = i;
                        r -= prior[i];
                        if (r <= 0) break;
                    }
                }
                PlayGame(moveTasks[k]);
            }
            int w = Winner(line);
            return w >= 0 ? w == me ? 1 : w == 2 ? .5 : 0
                : net.Value(line, me, memory, oppSecrets, true, pubEnemyHand);
        }

        private void PlayGame(PlayerTask task)
        {
            bool ok;
            if (task is ChooseTask choice && line.Resolution.HasSuspendedEffect)
            {
                var pending = line.GetPendingDecisions().Single(q => q.ControllerId == task.Controller.Id);
                ok = line.TryAnswer(new DecisionAnswer(pending.Id, task.Controller.Id, choice.Choices), out _);
            }
            else ok = line.Process(task);
            if (!ok) throw new InvalidOperationException("Rejected " + task);
        }

        private static void MarkFailed(Node node, int move)
        {
            if (node.failed == null) node.failed = new bool[node.act.Length];
            node.failed[move] = true;
        }

        private int Pick(Node node, bool atRoot)
        {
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
                double q = node.n[k] > 0 ? node.w[k] / node.n[k] : fresh;
                double u = q + weight * node.prior[k] / (1 + node.attempts[k]);
                if (u > high) { high = u; best = k; }
            }
            return best;
        }

        private static ulong Mix(ulong h, ulong x)
        {
            h ^= x + 0x9E3779B97F4A7C15UL + (h << 6) + (h >> 2);
            h *= 0xFF51AFD7ED558CCDUL;
            return h ^ (h >> 32);
        }

        internal static ulong Key(Game g, int v, SeatMemory mem, int secrets, bool sampled, HashSet<int> pubHand)
        {
            var p1 = g.Player1;
            var p2 = g.Player2;
            var me = v == 0 ? p1 : p2;
            var op = v == 0 ? p2 : p1;
            int cur = g.CurrentPlayer == p1 ? 0 : 1;
            bool hasChoice = me.Choice != null && me.Choice.ChoiceType != ChoiceType.MULLIGAN;
            ulong h = (ulong)(g.Turn * 4 + cur * 2 + (hasChoice ? 1 : 0)) + 7;

            for (int q = 0; q < 2; q++)
            {
                var x = q == 0 ? me : op;
                var hero = x.Hero;
                int fxCount = x.SecretZone.Count + (x.AppliedEnchantments?.Count ?? 0) + (hero.AppliedEnchantments?.Count ?? 0);
                if (q == 1 && !sampled)
                    fxCount = Math.Max(0, fxCount - op.SecretZone.Count(z => z.IsSecret) + secrets);

                h = Mix(h, (ulong)(uint)(hero.Health + 100)
                    | (ulong)(uint)hero.Armor << 10
                    | (ulong)(uint)Math.Max(0, x.RemainingMana) << 20
                    | (ulong)(uint)x.BaseMana << 26
                    | (ulong)(uint)x.HandZone.Count << 32
                    | (ulong)(uint)x.DeckZone.Count << 37
                    | (ulong)(uint)fxCount << 44
                    | (ulong)(uint)x.BoardZone.SlotCount << 48
                    | (ulong)(uint)Math.Min(15, hero.Fatigue) << 52
                    | (ulong)(uint)Math.Min(200, hero.BaseHealth) << 56);

                var wep = hero.Weapon;
                int wRow = wep != null ? Catalog.RowOf(wep.Card) : 0;
                int wAtk = wep != null ? Math.Max(0, wep.AttackDamage) : 0;
                int wDur = wep != null ? wep.Durability : 0;
                h = Mix(h, (uint)wRow
                    | (ulong)(uint)(wAtk + 64) << 16
                    | (ulong)(uint)wDur << 26
                    | (ulong)(uint)(hero.AttackDamage + 64) << 34
                    | (ulong)(uint)hero.NumAttacksThisTurn << 44
                    | (ulong)(uint)x.OverloadOwed << 48
                    | (ulong)(uint)Math.Min(3, Math.Max(0, x.NumTurnsLeft - 1)) << 58
                    | (ulong)(uint)(hero.HeroPower?.IsExhausted == true ? 1 : 0) << 60
                    | (ulong)(uint)(x.SecondaryHeroPower?.IsExhausted == true ? 1 : 0) << 61);

                ulong hfl = (hero.IsFrozen ? Catalog.FROZEN : 0UL)
                    | (hero.IsImmune ? Catalog.IMMUNE : 0UL)
                    | (hero.HasStealth ? Catalog.STEALTH : 0UL)
                    | (hero[GameTag.DIVINE_SHIELD] > 0 ? Catalog.DIVINE : 0UL)
                    | (hero[GameTag.CANT_ATTACK] > 0 ? Catalog.CANTATTACK : 0UL)
                    | (hero[GameTag.LIFESTEAL] > 0 ? Catalog.LIFESTEAL : 0UL)
                    | (hero[GameTag.WINDFURY] > 0 ? Catalog.WINDFURY : 0UL)
                    | (hero[GameTag.CANNOT_ATTACK_HEROES] > 0 ? Catalog.NOHERO : 0UL);
                h = Mix(h, hfl);

                int pRow = hero.HeroPower != null ? Catalog.RowOf(hero.HeroPower.Card) : 0;
                int p2Row = x.SecondaryHeroPower != null ? Catalog.RowOf(x.SecondaryHeroPower.Card) : 0;
                h = Mix(h, (uint)pRow | (ulong)(uint)p2Row << 16 | (ulong)(uint)(hero.HeroPower != null ? CostRules.EffectiveCost(hero.HeroPower) : 0) << 32);

                h = Mix(h, (ulong)(uint)x.NumCardsPlayedThisTurn
                    | (ulong)(uint)x.NumMinionsPlayedThisTurn << 8
                    | (ulong)(uint)x.NumSpellsPlayedThisGame << 16
                    | (ulong)(uint)x.NumFriendlyMinionsThatDiedThisTurn << 24
                    | (ulong)(uint)x.NumCardsDrawnThisTurn << 32
                    | (ulong)(uint)hero.DamageTakenThisTurn << 40
                    | (ulong)(uint)x.AmountHeroHealedThisTurn << 48
                    | (ulong)(uint)CorpseRules.Available(x) << 56);
                h = Mix(h, (ulong)(uint)x.NumDiscardedThisGame
                    | (ulong)(uint)x.NumFriendlyMinionsThatAttackedThisTurn << 8
                    | (ulong)(uint)x.NumTimesHeroPowerUsedThisGame << 16
                    | (ulong)(uint)x.HeroPowerActivationsThisTurn << 24
                    | (ulong)(uint)x.OverloadThisGame << 32
                    | (ulong)(uint)(QuestRules.HasPlayedQuest(x) ? 1 : 0) << 40
                    | (ulong)(uint)(HealingRules.RestoredHealthThisTurn(x) ? 1 : 0) << 41
                    | (ulong)(uint)HeraldRules.Count(x) << 44
                    | (ulong)(uint)ImbueRules.Count(x) << 52
                    | (ulong)(uint)x[HeraldRules.Profile] << 58);

                foreach (var z in x.SecretZone)
                {
                    if (q == 1 && z.IsSecret) h = Mix(h, 3UL);
                    else
                    {
                        int zr = Catalog.RowOf(z.Card);
                        int qp = z is Spell sp ? sp.QuestProgress : 0;
                        int d1 = PayloadRules.ReferencesEntity(z.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)
                            ? 0 : z[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (d1 > 200) d1 = 1;
                        h = Mix(h, (uint)zr | (ulong)(uint)qp << 16 | (ulong)(uint)(d1 & 0xFFFF) << 32);
                    }
                }
                if (x.AppliedEnchantments != null)
                    foreach (var e in x.AppliedEnchantments)
                        if (View.IsLiveEnchantment(e)) h = Mix(h, (ulong)(ushort)Catalog.RowOf(e.Card) | 0x80000000UL);
                if (hero.AppliedEnchantments != null)
                    foreach (var e in hero.AppliedEnchantments)
                        if (View.IsLiveEnchantment(e)) h = Mix(h, (ulong)(ushort)Catalog.RowOf(e.Card) | 0x90000000UL);

                for (int i = 0; i < x.BoardZone.SlotCount; i++)
                {
                    var slot = x.BoardZone.GetSlot(i);
                    int sRow = Catalog.RowOf(slot.Card);
                    if (slot is BoardObject loc)
                    {
                        h = Mix(h, (uint)sRow | (ulong)(uint)loc.Durability << 16 | (ulong)(uint)(loc.IsExhausted ? 1 : 0) << 26 | 1UL << 63);
                    }
                    else if (slot is SabberStoneCore.Model.Entities.Minion m)
                    {
                        ulong fl = Catalog.KeysOf(m);
                        if (m.CantBeTargetedBySpells) fl |= Catalog.ELUSIVE;
                        if (m.IsImmune) fl |= Catalog.IMMUNE;
                        if (m.IsFrozen) fl |= Catalog.FROZEN;
                        if (m.IsSilenced) fl |= Catalog.SILENCED;
                        if (m.CantAttackHeroes) fl |= Catalog.NOHERO;
                        if (m.CantAttack) fl |= Catalog.CANTATTACK; else fl &= ~Catalog.CANTATTACK;
                        if (m.HasCharge) fl |= Catalog.CHARGE;
                        if (m.IsDormant) fl |= Catalog.DORMANT;
                        h = Mix(h, (uint)sRow
                            | (ulong)(uint)(m.AttackDamage + 64) << 16
                            | (ulong)(uint)(m.Health + 64) << 26
                            | (ulong)(uint)(m.BaseHealth + 64) << 36
                            | (ulong)(uint)m.NumAttacksThisTurn << 46
                            | (ulong)(uint)Math.Max(0, m[GameTag.SPELLPOWER]) << 52
                            | (ulong)(uint)(m.IsExhausted ? 1 : 0) << 58);
                        h = Mix(h, fl);
                        if (m.AppliedEnchantments != null)
                            foreach (var e in m.AppliedEnchantments)
                                if (View.IsLiveEnchantment(e)) h = Mix(h, (uint)Catalog.RowOf(e.Card));
                    }
                }

                if (q == 0)
                {
                    for (int i = 0; i < x.HandZone.Count; i++) h = Mix(h, HashCard(x.HandZone[i]));
                    ulong deckBag = 0;
                    for (int i = 0; i < x.DeckZone.Count; i++) deckBag += HashCard(x.DeckZone[i]);
                    h = Mix(h, deckBag);
                }
                else
                {
                    for (int i = 0; i < x.HandZone.Count; i++)
                    {
                        var eh = x.HandZone[i];
                        if (!sampled && mem != null && i == mem.Coin && Catalog.CoinCard != null)
                            h = Mix(h, (ulong)(ushort)Catalog.RowOf(Catalog.CoinCard) + 5UL);
                        else
                        {
                            bool pub = View.IsPublicEnemyHand(eh, i, mem, sampled, pubHand) && !(eh is Unknown);
                            h = Mix(h, pub ? (ulong)(ushort)Catalog.RowOf(eh.Card) + 5UL : 4UL);
                        }
                    }
                }
                h = Mix(h, (ulong)(uint)x.GraveyardZone.Count | (ulong)(uint)x.PlayHistory.Count << 16);
            }

            if (hasChoice)
            {
                int askerRow = g.IdEntityDic.TryGetValue(me.Choice.SourceId, out var asker) ? Catalog.RowOf(asker.Card) : 0;
                h = Mix(h, (ulong)(uint)askerRow << 32 | (uint)me.Choice.ChoiceAction);
                foreach (int id in me.Choice.Choices)
                {
                    if (g.IdEntityDic.TryGetValue(id, out var ce))
                    {
                        int giftRow = ce[GameTag.DARK_GIFT_ENTITY] is int gid && gid > 0
                            && g.IdEntityDic.TryGetValue(gid, out var ge) ? Catalog.RowOf(ge.Card) : 0;
                        h = Mix(h, (ulong)(ushort)Catalog.RowOf(ce.Card) | (ulong)(uint)giftRow << 16);
                    }
                }
            }
            return h;
        }

        private static ulong HashCard(IPlayable c)
        {
            if (c is Unknown || c?.Card == null || c.Card.Type == CardType.INVALID) return 0xDEADBEEF;
            int row = Catalog.RowOf(c.Card);
            int d1 = PayloadRules.ReferencesEntity(c.Card, GameTag.TAG_SCRIPT_DATA_NUM_1)
                ? 0 : c[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (d1 > 200) d1 = 1;
            ulong h = Mix(11, (uint)row
                | (ulong)(uint)(CostRules.EffectiveCost(c) + 64) << 16
                | (ulong)(uint)(c[GameTag.ATK] + 64) << 26
                | (ulong)(uint)(c[GameTag.HEALTH] + 64) << 36
                | (ulong)(uint)(c[GameTag.DURABILITY] + 64) << 46);
            ulong more = Catalog.KeysOf(c) ^ (ulong)(uint)(d1 & 0xFFFF) << 40
                ^ (TemporaryRules.IsTemporary(c) ? 1UL << 32 : 0UL)
                ^ (c[GameTag.GHOSTLY] == 1 ? 1UL << 33 : 0UL)
                ^ (c[GameTag.PREPARED] != 0 ? 1UL << 34 : 0UL)
                ^ (c[GameTag.PREPARING] != 0 ? 1UL << 35 : 0UL)
                ^ ((uint)CostRules.PaymentKind(c) << 36);
            if (more != 0) h = Mix(h, more);
            if (c.AppliedEnchantments != null)
                foreach (var e in c.AppliedEnchantments)
                    if (View.IsLiveEnchantment(e)) h = Mix(h, (uint)Catalog.RowOf(e.Card));
            return h;
        }
    }
}
