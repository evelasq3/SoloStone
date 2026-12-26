namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Tasks.PlayerTasks;
    using SoloStone.ClassicAi;

    // The one entry point of the Standard AI: one player per match and seat. It gets the shipped pilot's fair view and never the match itself.
    internal sealed class StandardPlayer : IClassicBrain
    {
        // Set once by the host (plugin: embedded resources; tests: files).
        internal static Func<TextReader> OpenNetwork { get; set; }
        internal static Func<string> ReadWords { get; set; }
        internal static Func<string> ReadCounters { get; set; }

        private const int KeepSamples = 24;       // guessed games per choice of opening cards
        private const int MaxInTurn = 60;         // moves in one turn before it is ended: a loop of free plays

        private static readonly Lazy<Net> net = new Lazy<Net>(Load);
        private readonly Search search;
        private readonly Belief belief;
        private readonly int[] moves = new int[Sim.MaxActs];
        private readonly int lines;
        private const int MostForQuestion = 150;     // milliseconds
        private int turn = -1, inTurn;
        // The position and move of the last decision: a question that the game asks now is found by doing that move again (Question).
        private Sim before;
        private int did;

        // the network loads the card table that Belief needs
        private StandardPlayer(int lines, Net other) { this.lines = lines; search = new Search(other ?? net.Value); belief = new Belief(); }

        // lines: how many search lines one decision may use. Throws if the network, its lists or the deck lists cannot be read;
        // they are read once per process.
        // other: a network to compare with the shipped one (tests).
        internal static StandardPlayer Create(int lines, Net other = null) => new StandardPlayer(lines, other);

        private static Net Load()
        {
            Db.Init();
            Meta.Init();
            View.Places(Lines(ReadCounters));
            using (var file = OpenNetwork()) return Read(file);
        }
        internal static Net Read(TextReader file) => new Net(file, Lines(ReadWords));
        private static string[] Lines(Func<string> read) => read().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        // Starts a decision. Null and a reason when the AI cannot play this position. Only the latest decision of a player is valid.
        IClassicSearchJob IClassicBrain.Begin(FairBotState view, out string reason) => Begin(view, out reason);
        internal StandardDecision Begin(FairBotState view, out string reason)
        {
            var game = view.FingerprintGame;
            int seat = game.Player1.PlayerId == view.Facts.Own.PlayerId ? 0 : 1;
            var me = seat == 0 ? game.Player1 : game.Player2;
            var legal = new HashSet<BotAction>(view.NeuralActions ?? view.Actions);
            if (legal.Count == 0) { reason = "no legal move in the view"; return null; }
            if (view.Memory == null) { reason = "a view without the seat's memory"; return null; }
            if (turn != game.Turn) { turn = game.Turn; inTurn = 0; search.Forget(); }
            var now = Bridge.See(game, seat, view.Memory, view.Facts.OpponentSecretCount);
            if (now.cur != seat) { reason = "not this seat's turn"; return null; }
            if (now.Unknown(out string card)) { reason = "a card without rules: " + card; return null; }
            Dictionary<int, int> ids = null;
            if (me.Choice != null)
            {
                now = Question(now, seat, out ids);
                if (now == null) { reason = "a question that was not found again: " + QuestionText(game, me); return null; }
            }
            var options = me.Options().Where(o => legal.Contains(BotAction.From(o))).ToList();
            int n = now.Legal(moves);
            var acts = new BotAction[n];
            var usable = new bool[n];
            int found = 0;
            for (int k = 0; k < n; k++)
            {
                var task = Bridge.Find(now, moves[k], options, ids);
                if (task == null) continue;
                acts[k] = BotAction.From(task);
                usable[k] = true;
                found++;
            }
            // Of several cards on offer, not one that the simulator has no rules for: it would end the AI's part of the match.
            if (now.pick.Take(now.npick).Any(c => Db.D[c].Known))
                for (int k = 0; k < n && found > 1; k++)
                    if (usable[k] && Sim.TypeOf(moves[k]) == Sim.PICK && !Db.D[now.pick[Sim.SrcOf(moves[k])]].Known)
                    {
                        usable[k] = false;
                        found--;
                    }
            if (found == 0) { reason = "no move of the simulator is legal in the view"; return null; }
            if (me.Choice == null && ++inTurn > MaxInTurn && usable[0]) for (int k = 1; k < n; k++) usable[k] = false;
            reason = null;
            belief.Update(now, seat);
            // The search's dice come from the visible position, never from the game's seed.
            search.Begin(now, belief, moves, usable, n, lines, Seed(now, seat));
            return new StandardDecision(this, search, now, moves, acts, found == 1);
        }
        private string QuestionText(SabberStoneCore.Model.Game game, SabberStoneCore.Model.Entities.Controller me) =>
            (game.IdEntityDic.TryGetValue(me.Choice.SourceId, out var asks) ? asks.Card.Id : "?")
            + (before == null ? " without a move before it" : " after " + Bridge.Text(before, did));
        private static int Seed(Sim g, int seat) => (int)(Search.Key(g, seat) & 0x3FFFFFFF);
        internal void Chosen(Sim position, int move) { before = before ?? new Sim(); before.CopyFrom(position); did = move; }

        // What the game asks says nothing about what follows the answer. So the last move is done again in the simulator, from the
        // position it was chosen in and with the offered cards given, until the visible outcome is the one on the table.
        // Null if it is not found. ids: simulator id to engine id.
        private Sim Question(Sim now, int seat, out Dictionary<int, int> ids)
        {
            ids = null;
            if (before == null) return null;
            string Offers(Sim q) => string.Join(",", q.pick.Take(q.npick).OrderBy(c => c));
            string wanted = Offers(now);
            bool Alike(Sim q) { for (int i = 0; i < q.npick; i++) if (q.pickId[i] == 0 != (now.pickId[i] == 0)) return false; return true; }
            Sim best = null, near = null, w = new Sim();
            int least = int.MaxValue, from = -1;
            bool dealt = false, told = false, given = now.pickId[0] != 0;
            ulong seed = Search.Key(now, seat);
            var hints = now.pick.Take(now.npick).ToArray();
            var gifts = now.pickGift.Take(now.npick).ToArray();
            // This runs on the game's main thread, a few milliseconds as a rule. The time only cuts what would be a visible jerk.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < 300 && clock.ElapsedMilliseconds < MostForQuestion; k++)
            {
                // a question about the enemy's hidden cards: with guessed ones
                w.CopyFrom(before);
                if (k >= 100 && near == null || dealt)
                {
                    dealt = true;
                    belief.Update(before, seat);
                    belief.Deal(w, seat, unchecked((int)seed + k));
                }
                // Cards that have a place but were never offered here: the guess about the own deck, then the hand, may lack them.
                if (from < 0 && given && k >= 40) from = 2 * seat + (k < 170 ? 1 : 0); else if (given && !told && k == 170) from = 2 * seat;
                if (from >= 0) Put(w.p[from >> 1], (from & 1) != 0, now, k);
                w.Seed(seed + (ulong)k * 77);
                w.hint = hints;
                w.hintGift = gifts;
                w.nhint = hints.Length;
                try { w.Do(did); } catch (Exception error) when (!(error is OutOfMemoryException)) { continue; }
                w.nhint = 0;
                w.hint = null;
                w.hintGift = null;
                if (w.npick != now.npick || w.cur != seat) continue;
                if (!told && w.pickId[0] != 0)
                {
                    int place = Whence(before, w.pickId[0]);
                    if (place < 0) place = Whence(w, w.pickId[0]);
                    if (place >= 0) { from = place; told = true; }
                }
                if (Offers(w) != wanted) { if (near == null && Alike(w)) { near = new Sim(); near.CopyFrom(w); } continue; }
                int cost = Bridge.Diff(w, now)?.Length ?? 0;
                if (cost < least) { least = cost; best = new Sim(); best.CopyFrom(w); }
                if (cost == 0) break;
            }
            // The same question with other cards (a pool that differs a little, or an unlikely offer): put the offered cards into it.
            if (best == null && near != null && now.pickId.Take(now.npick).All(id => id == 0))
            {
                best = near;
                for (int i = 0; i < now.npick; i++) { best.pick[i] = now.pick[i]; best.pickGift[i] = now.pickGift[i]; }
            }
            if (best == null) return null;
            ids = new Dictionary<int, int>();
            for (int s = 0; s < 2; s++)
            {
                var x = best.p[s];
                var y = now.p[s];
                for (int i = 0; i < x.nh && i < y.nh; i++) ids[x.h[i].id] = y.h[i].id;
                for (int i = 0; i < x.nb && i < y.nb; i++) ids[x.b[i].id] = y.b[i].id;
            }
            // Cards that were drawn for the question may have come in another order: the offered ones go by card, not by place.
            var taken = new bool[now.npick];
            for (int i = 0; i < best.npick; i++)
                for (int k = 0; k < now.npick; k++)
                {
                    if (taken[k] || now.pickId[k] == 0 || best.pickId[i] == 0 || best.pick[i] != now.pick[k]) continue;
                    taken[k] = true;
                    ids[best.pickId[i]] = now.pickId[k];
                    break;
                }
            return best;
        }

        // The place that offered cards come from: 2 * side, + 1 for the deck; -1 when it is neither a hand nor a deck.
        private static int Whence(Sim w, int id)
        {
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < w.p[s].nd; i++) if (w.p[s].d[i].id == id) return 2 * s + 1;
                for (int i = 0; i < w.p[s].nh; i++) if (w.p[s].h[i].id == id) return 2 * s;
            }
            return -1;
        }
        // The offered cards were in that hand or deck, whatever the guess about it said: those it lacks take the place of others.
        private static void Put(Side x, bool deck, Sim now, int attempt)
        {
            var cards = deck ? x.d : x.h;
            int n = deck ? x.nd : x.nh;
            var kept = new bool[n];
            var missing = new List<short>();
            for (int i = 0; i < now.npick; i++)
            {
                int at = -1;
                for (int k = 0; k < n && at < 0; k++) if (!kept[k] && cards[k].card == now.pick[i]) at = k;
                if (at < 0) missing.Add(now.pick[i]); else kept[at] = true;
            }
            for (int k = 0; k < n && missing.Count > 0; k++)
            {
                int at = (k + attempt) % n;
                if (kept[at] || (cards[at].st & Held.PUB) != 0) continue;
                cards[at] = new Held { id = cards[at].id, card = missing[0], fix = -1, st = cards[at].st };
                missing.RemoveAt(0);
            }
        }

        // Entity ids of the opening cards to keep: every choice is tried on the same guessed redraws and valued by the network.
        public IReadOnlyList<int> Mulligan(NeuralOpeningOffer view, CardClass ownClass)
        {
            var offered = view.Offered.Where(c => c.CardId != "GAME_005").ToList();
            var rest = view.RemainingDeckIds;
            if (rest == null || rest.Count > Side.DeckMax || offered.Count > 4
                || rest.Count(id => !Db.D[Db.Of(id)].NeverOpening) < offered.Count
                || view.OpponentHandCount < 0 || view.OpponentHandCount > 4
                || view.OpponentRemainingCount > Side.DeckMax)
                return null;

            int seat = view.HasCoin ? 1 : 0;
            var g = new Sim();
            var x = g.p[seat];
            var y = g.p[1 - seat];
            x.cls = (byte)ownClass;
            y.cls = (byte)view.OpponentClass;
            x.power = Meta.Power[x.cls];
            y.power = Meta.Power[y.cls];
            x.hp = x.maxHp = view.OwnHealth;
            y.hp = y.maxHp = view.OpponentHealth;
            foreach (var card in offered) x.h[x.nh++] = Opening(card.EntityId, card.CardId);
            foreach (string id in rest.OrderBy(id => Db.Of(id))) x.d[x.nd++] = Opening(++g.ids, id);
            x.groups = Meta.GroupsOf(x.h.Take(x.nh).Concat(x.d.Take(x.nd)).Select(h => h.card).ToArray());
            for (int i = 0; i < view.OpponentHandCount; i++)
                y.h[y.nh++] = new Held { id = ++g.ids, fix = -1, st = Held.START };
            for (int i = 0; i < view.OpponentRemainingCount; i++)
                y.d[y.nd++] = new Held { id = ++g.ids, fix = -1, st = Held.START };
            var second = g.p[1];
            second.h[second.nh++] = new Held { id = ++g.ids, card = C.GAME_005, fix = -1, st = Held.PUB | Held.NEW };
            belief.Update(g, seat);
            var world = new Sim();
            int best = 0, dice = Seed(g, seat);
            double top = -1;
            for (int mask = 0; mask < 1 << offered.Count; mask++)
            {
                double sum = 0;
                for (int k = 0; k < KeepSamples; k++)
                {
                    world.CopyFrom(g);
                    belief.Deal(world, seat, unchecked(dice * 7919 + k));
                    Swap(world, seat, offered.Count, mask);
                    world.Begin();
                    sum += search.Value(world, seat);
                }
                if (sum > top) { top = sum; best = mask; }
            }
            return offered.Where((c, i) => (best >> i & 1) != 0).Select(c => c.EntityId).ToList();
        }
        private static Held Opening(int id, string card)
        {
            short c = Db.Of(card);
            if (c == 0) throw new InvalidDataException("unknown card " + card);
            return new Held { id = id, card = c, fix = -1, st = Held.START };
        }
        // Replaces the opening cards not in `mask` from the shuffled deck, then shuffles them in.
        private static void Swap(Sim w, int me, int cards, int mask)
        {
            var x = w.p[me];
            var back = new short[4];
            int n = 0;
            for (int i = 0; i < cards; i++) if ((mask >> i & 1) == 0)
            {
                int j = w.Roll(x.nd);
                while (Db.D[x.d[j].card].NeverOpening) j = w.Roll(x.nd);
                back[n++] = x.h[i].card;
                x.h[i].card = x.d[j].card;
                x.d[j] = x.d[--x.nd];
            }
            for (int i = 0; i < n; i++) x.d[x.nd++] = new Held { id = ++w.ids, card = back[i], fix = -1, st = Held.START };
        }
    }

    // One decision, searched a line at a time.
    internal sealed class StandardDecision : IClassicSearchJob
    {
        private readonly StandardPlayer player;
        private readonly Search search;
        private readonly Sim position;
        private readonly int[] moves;
        private readonly BotAction[] acts;      // the view's action for each move, or null
        private readonly bool forced;

        internal StandardDecision(StandardPlayer player, Search search, Sim position, int[] moves, BotAction[] acts, bool forced)
        {
            this.player = player;
            this.search = search;
            this.position = position;
            this.moves = moves;
            this.acts = acts;
            this.forced = forced;
        }

        public bool IsDone => forced || search.IsDone;
        public void Step() { if (!forced) search.Step(); }
        // Legal in the view at any time after Begin. What it says last is what the player remembers as its move.
        public BotAction Best { get { int k = search.Best(); player.Chosen(position, moves[k]); return acts[k]; } }
        public BotAction BestEvaluated
        {
            get
            {
                int k = search.Best(evaluatedOnly: !forced);
                if (k < 0) return null;
                player.Chosen(position, moves[k]);
                return acts[k];
            }
        }
        public double Win => search.Win;
        internal int Usable => acts.Count(a => a != null);     // moves that the view offers, too (tests)
        public int Lines => search.Lines;
        public string Text => Bridge.Text(position, moves[search.Best()]) + (search.Broken > 0 ? " broken=" + search.Broken : "");
    }
}
