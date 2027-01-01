namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using SabberStoneCore.Config;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Tasks.PlayerTasks;
    using SoloStone.ClassicAi;

    internal sealed class NeuralModel
    {
        private readonly Func<Evaluator> evaluator;
        internal readonly Meta Meta;
        internal NeuralModel(Func<Evaluator> evaluator, Meta meta) { this.evaluator = evaluator; Meta = meta; }
        internal Evaluator NewEvaluator() => evaluator();

        private static string[] Lines(string text) => text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        internal static NeuralModel LoadClassic(TextReader text, TextReader openings, IReadOnlyList<NpcDeckEntry> decks)
        {
            var net = new ClassicNet(text);
            var mulligan = new ClassicMulligan(openings);
            var meta = new Meta(decks, GenerationFormat.Classic, new string[0]);
            return new NeuralModel(() => new ClassicEvaluator(net, mulligan), meta);
        }

        internal static NeuralModel Load(TextReader text, string words, string counters,
            IReadOnlyList<NpcDeckEntry> decks, GenerationFormat mode)
        {
            var list = Lines(words);
            var meta = new Meta(decks, mode, list);
            var net = new Net(text, list, Lines(counters), meta.Pool);
            return new NeuralModel(() => new NetEvaluator(net), meta);
        }
    }

    internal sealed class NeuralPlayer : IClassicBrain
    {
        private const int MaxInTurn = 60;
        private const int MaxActs = 512;

        private readonly Evaluator net;
        private readonly Search search;
        private readonly Belief belief;
        private readonly List<PlayerTask> tasks = new List<PlayerTask>(64);
        private readonly int[] keys = new int[MaxActs];
        private readonly int lines;
        private int turn = -1, inTurn;

        internal NeuralPlayer(NeuralModel model, int lines, float certainty)
        {
            this.lines = lines;
            net = model.NewEvaluator();
            search = new Search(net, certainty);
            belief = new Belief(model.Meta);
        }

        public IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass) => net.Mulligan(view, ownClass);

        IClassicSearchJob IClassicBrain.Begin(FairBotState view, out string reason) => Begin(view, out reason);

        internal NeuralDecision Begin(FairBotState view, out string reason)
        {
            var game = view.FingerprintGame;
            int seat = game.Player1.PlayerId == view.Facts.Own.PlayerId ? 0 : 1;
            var me = seat == 0 ? game.Player1 : game.Player2;
            var legal = new HashSet<BotAction>(view.NeuralActions ?? view.Actions);
            if (legal.Count == 0) { reason = "no legal move in the view"; return null; }
            if (view.Memory == null) { reason = "a view without the seat's memory"; return null; }
            if (turn != game.Turn) { turn = game.Turn; inTurn = 0; search.Forget(); }

            int n = Moves.List(game, tasks, keys, MaxActs);
            if (n == 0) { reason = "no legal engine move"; return null; }

            var acts = new BotAction[n];
            var usable = new bool[n];
            int found = 0;
            for (int k = 0; k < n; k++)
            {
                var ba = BotAction.From(tasks[k]);
                if (!legal.Contains(ba)) continue;
                acts[k] = ba;
                usable[k] = true;
                found++;
            }
            if (found == 0) { reason = "no engine move is legal in the view"; return null; }
            if (me.Choice == null && ++inTurn > MaxInTurn && usable[0])
                for (int k = 1; k < n; k++) usable[k] = false;

            reason = null;
            var rootTasks = new List<PlayerTask>(tasks);
            var rootKeys = new int[n];
            Array.Copy(keys, rootKeys, n);
            int seed = (int)(Search.Key(game, seat, view.Memory, view.Facts.OpponentSecretCount, false, null) & 0x3FFFFFFF);
            view.Memory.OwnDeckGuess = belief.OwnDeck(game, me, view.Memory, new Belief.Dice((ulong)(uint)seed).Next);
            search.Begin(view, seat, belief, rootKeys, rootTasks, usable, n, lines, seed);
            return new NeuralDecision(search, acts, found == 1);
        }
    }

    internal sealed class NeuralDecision : IClassicSearchJob, IClassicSearchLead
    {
        private readonly Search search;
        private readonly BotAction[] acts;
        private readonly bool forced;

        internal NeuralDecision(Search search, BotAction[] acts, bool forced)
        {
            this.search = search;
            this.acts = acts;
            this.forced = forced;
        }

        public bool IsDone => forced || search.IsDone;
        public void Step() { if (!forced) search.Step(); }
        public BotAction Best => Choice(false);
        public BotAction BestEvaluated => Choice(!forced);
        private BotAction Choice(bool evaluatedOnly)
        {
            if (evaluatedOnly && search.Refusal != null) throw new NeuralDecisionFailure(search.Refusal);
            int k = search.Best(evaluatedOnly);
            return k < 0 ? null : acts[k];
        }
        public int Lead => search.Lead;
        public double Win => search.Win;
        public int Lines => search.Lines;
        internal int Broken => search.Broken;
    }
}
