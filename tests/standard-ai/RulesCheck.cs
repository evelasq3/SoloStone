using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SoloStone.StandardAi
{
    /// Plays random games in the rules engine and checks that the simulator reaches the same position after every action.
    internal static class RulesCheck
    {
        private sealed class Count { public long n, bad; public string sample; }
        private static readonly object gate = new object();
        private static string[] only = new string[0];
        private static int most = 600;

        /// More differences than this among the actions fail the check. Some always remain: long chains of chance, and faults of the
        /// engine that are not copied. They do not add up in a match, because the AI reads the engine's position before every move.
        private const double Allowed = 0.015;

        /// games, seed, mode, how many differences to print, cards under test, threads, one single game.
        /// mode "decks": two of the opponents' lists; "mixed": half of the cards replaced by any card the class can hold.
        /// Cards under test (ids with commas) are put into both decks and played rather than others.
        internal static bool Run(params string[] args)
        {
            string Arg(int i, string or) => args.Length > i ? args[i] : or;
            int games = int.Parse(Arg(0, "30")), seed = int.Parse(Arg(1, "1")), verbose = int.Parse(Arg(3, "5"));
            string mode = Arg(2, "decks");
            only = Arg(4, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            int jobs = int.Parse(Arg(5, "1")), one = int.Parse(Arg(6, "-1"));
            Db.Init();
            long steps = 0, alien = 0, bad = 0, badOptions = 0, chance = 0, broken = 0;
            var cards = new SortedDictionary<string, Count>(StringComparer.Ordinal);
            var options_ = new SortedDictionary<string, Count>(StringComparer.Ordinal);
            var byDeck = new SortedDictionary<string, Count>(StringComparer.Ordinal);
            var blind = new SortedDictionary<string, Count>(StringComparer.Ordinal);
            int shown = 0;
            Count Of(SortedDictionary<string, Count> d, string k) { if (!d.TryGetValue(k, out var c)) d[k] = c = new Count(); return c; }
            Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = jobs }, g =>
            {
                if (one >= 0 && g != one) return;
                var random = new Random(seed * 7919 + g);
                int[] to = new int[4096];
                var hints = new short[60];
                string[] duel;
                Game game;
                try { game = Start(random, mode, out duel); } catch (Exception e)
                {
                    lock (gate) Console.WriteLine("game " + g + " did not start: " + e.Message);
                    return;
                }
                Sim chain = null;
                Dictionary<int, int> ids = null;
                string trail = "";
                for (int step = 0; step < 400 && game.State != State.COMPLETE; step++)
                {
                    var acting = game.Player1.Choice != null ? game.Player1 : game.Player2.Choice != null ? game.Player2
                        : game.CurrentPlayer;
                    var options = acting.Options().Where(o => o.PlayerTaskType != PlayerTaskType.CONCEDE).ToList();
                    if (options.Count == 0) break;
                    // lost the thread inside a question: answer it unseen
                    if (acting.Choice != null && (chain == null || chain.npick == 0))
                    {
                        Matches.Submit(game, options[random.Next(options.Count)]);
                        chain = null;
                        continue;
                    }
                    var before = chain;
                    if (before == null)
                    {
                        try { before = Bridge.Read(game, -1); ids = null; } catch (Exception e)
                        {
                            lock (gate) if (broken++ < 5) Console.WriteLine("READ " + e);
                            break;
                        }
                    }
                    chain = null;
                    int n = before.Legal(to, true);
                    string wrong = null;
                    short about = 0;
                    var theirs = new Dictionary<PlayerTask, bool>();
                    foreach (var o in options) theirs[o] = false;
                    string Key(PlayerTask o) => o.PlayerTaskType + "/" + (o.HasSource && !(o is HeroPowerTask) ? o.Source.Id : 0) + "/"
                        + (o.ActionTarget?.Id ?? 0) + "/" + Math.Max(0, o.ChooseOne)
                        + (o is ChooseTask c ? "/" + string.Join(",", c.Choices.Select(q => game.IdEntityDic[q].Card.Id)) : "");
                    var left = new HashSet<string>(options.Select(Key));
                    for (int i = 0; i < n; i++)
                    {
                        var task = Bridge.Find(before, to[i], options, ids);
                        if (task == null)
                        {
                            wrong = "extra " + Bridge.Text(before, to[i]);
                            about = Source(before, to[i]);
                        }
                        else left.Remove(Key(task));
                    }
                    if (left.Count > 0)
                    {
                        var o = options.First(q => left.Contains(Key(q)));
                        wrong = "missing " + o.PlayerTaskType + " "
                            + (o.HasSource ? o.Source.Card.Name : o is HeroPowerTask ? acting.Hero.HeroPower.Card.Id : "")
                            + (o.Target != null ? " -> " + o.Target.Card.Name : "") + " #" + o.ChooseOne;
                    }
                    if (wrong != null && !Alien(before, before, hints, 0)
                        && !(options.Any(q => left.Contains(Key(q)) && q.HasSource && Db.Of(q.Source.Card) is var u && u > 0
                        && !Db.D[u].Written)) && !(about > 0 && !Db.D[about].Written)) lock (gate)
                        {
                            badOptions++;
                            var c = Of(options_, wrong);
                            if (c.n++ == 0) c.sample = "g" + g + " step " + step;
                        }
                    // Rather play than pass; and rather what is under test.
                    int a = 0;
                    PlayerTask pick = null;
                    int Weight(int q)
                    {
                        short c = Source(before, q);
                        return Sim.TypeOf(q) == Sim.END ? 1
                            : c > 0 && only.Contains(Db.D[c].Id) ? 40 : Sim.TypeOf(q) == Sim.ATTACK ? 4 : 6;
                    }
                    for (int tries = 0; tries < 20 && pick == null; tries++)
                    {
                        int sum = 0;
                        a = to[0];
                        for (int i = 0; i < n; i++)
                        {
                            int w = Weight(to[i]);
                            sum += w;
                            if (random.Next(sum) < w) a = to[i];
                        }
                        pick = Bridge.Find(before, a, options, ids);
                    }
                    if (pick == null) { Matches.Submit(game, options[random.Next(options.Count)]); continue; }
                    string text = Bridge.Text(before, a);
                    trail = trail.Length > 500 ? trail.Substring(trail.Length - 400) : trail;
                    trail += " > " + text;
                    int old = 0;
                    foreach (var e in game.IdEntityDic) old = Math.Max(old, e.Key);
                    try
                    {
                        if (!Matches.Submit(game, pick))
                        {
                            lock (gate)
                            {
                                var c = Of(options_, "engine rejected "
                                    + text.Split(new[] { " -> " }, StringSplitOptions.None)[0]);
                                c.n++;
                            }
                            continue;
                        }
                    }
                    catch (Exception e)
                    {
                        lock (gate)
                        {
                            var c = Of(options_, "ENGINE THREW on "
                                + text.Split(new[] { " -> " }, StringSplitOptions.None)[0] + ": " + e.GetType().Name);
                            if (c.n++ == 0) c.sample = "g" + g + " step " + step + " " + e.Message;
                        }
                        break;
                    }
                    Sim after;
                    try
                    {
                        after = Bridge.Read(game, -1);
                    }
                    catch (Exception e)
                    {
                        lock (gate) if (broken++ < 5) Console.WriteLine("READ " + e);
                        break;
                    }
                    Interlocked.Increment(ref steps);
                    // The cards the engine made, so that a random pool is not searched blindly.
                    int nh = 0;
                    void Hint(short c)
                    {
                        if (c > 0 && nh < hints.Length && Array.IndexOf(hints, c, 0, nh) < 0) hints[nh++] = c;
                    }
                    var gifts = new short[60];
                    for (int i = 0; i < after.npick; i++)
                    {
                        Hint(after.pick[i]);
                        gifts[Array.IndexOf(hints, after.pick[i], 0, nh)] = after.pickGift[i];
                    }
                    foreach (var e in game.IdEntityDic) if (e.Key > old) Hint(Bridge.Card(e.Value));
                    for (int s = 0; s < 2; s++)
                    {
                        for (int i = 0; i < after.p[s].nb; i++) if (!before.On(after.p[s].b[i].id)
                                    || before.M(after.p[s].b[i].id).card != after.p[s].b[i].card) Hint(after.p[s].b[i].card);
                        for (int i = Math.Max(0, before.p[s].nplay - 1); i < after.p[s].nh; i++) if (i < after.p[s].nh
                                        && before.HandSlot(s, after.p[s].h[i].id) < 0) Hint(after.p[s].h[i].card);
                    }
                    string first = null;
                    bool ok = false, luck = false;
                    var sim = new Sim();
                    int best = int.MaxValue, limit = most;
                    for (int r = 0; r < limit && !ok; r++)
                    {
                        sim.CopyFrom(before);
                        sim.hint = hints;
                        sim.hintGift = after.npick > 0 ? gifts : null;
                        sim.nhint = nh;
                        sim.Seed((ulong)(r + 1));
                        ulong was = sim.rng;
                        try { sim.Do(a); } catch (Exception e) { first = "THREW " + e; break; }
                        luck = sim.rng != was;
                        if (luck && r > 20 && !Close(sim, after)) continue;
                        string d = Bridge.Diff(sim, after);
                        if (d == null) ok = true;
                            else if (d.Length < best) { best = d.Length; first = d; }
                        if (!luck) break;
                    }
                    short who = Source(before, a);
                    string name = who == 0 ? Sim.TypeOf(a) == Sim.END ? "(end turn)" : "(attack)"
                        : (Sim.TypeOf(a) == Sim.ATTACK ? "attack " : Sim.TypeOf(a) == Sim.PICK ? "pick " : Sim.TypeOf(a) == Sim.USE
                        ? "use " : "") + Db.D[who].Id + " " + Db.D[who].Name;
                    if (!ok && !first.Contains("THREW") && (Strange(game) || Alien(before, after, hints, nh)
                        || Names(first, sim, after)))
                    {
                        Interlocked.Increment(ref alien);
                        lock (gate) foreach (string deck in duel) Of(blind, deck).bad++;
                        continue;
                    }
                    lock (gate)
                    {
                        var c = Of(cards, name);
                        c.n++;
                        foreach (string deck in duel) { var q = Of(byDeck, deck); q.n++; if (!ok) q.bad++; }
                        if (!ok)
                        {
                            c.bad++;
                            bad++;
                            if (luck) chance++;
                            if (c.bad <= 2 && (only.Length == 0 || first.Contains("THREW") || only.Any(o => name.Contains(o))
                                || Sim.TypeOf(a) == Sim.END || Sim.TypeOf(a) == Sim.ATTACK) && shown++ < verbose)
                            {
                                string Side(int s) => Bridge.Row(before, s) + " HAND "
                                    + string.Join(",", before.p[s].h.Take(before.p[s].nh)
                                    .Select(h => Bridge.Name(h.card) + (Db.D[h.card].Id == "MEND_046t" ? "{" + Db.D[h.d].Id + "}" : "")))
                                    + " W " + Bridge.Name(before.p[s].wCard) + " FX "
                                    + string.Join(",", before.p[s].fx.Take(before.p[s].nx).Select(f => Bridge.Name(f.code)));
                                Console.WriteLine("MISMATCH g" + g + " step " + step + " " + text + (luck ? " (random)" : "")
                                    + " (sim vs engine)\n   " + first + "\n   own: " + Side(before.cur) + "\n   foe: "
                                    + Side(1 - before.cur) + "\n   after:" + trail);
                            }
                        }
                    }
                    if (ok) { ids = Map(sim, after); if (ids != null) chain = sim; }
                }
            });
            Console.WriteLine("games " + games + ", actions " + steps + ", mismatches " + bad + " ("
                + (100.0 * bad / Math.Max(1, steps)).ToString("0.00") + "%, with chance involved " + chance + "), option mismatches "
                + badOptions + ", not judged because of unwritten cards " + alien + ", unreadable " + broken);
            Console.WriteLine("worst: " + string.Join("; ", cards.Where(c => c.Value.bad > 0).OrderByDescending(c => c.Value.bad).Take(60)
                .Select(c => c.Key + " " + c.Value.bad + "/" + c.Value.n)));
            if (only.Length > 0) Console.WriteLine("under test: "
                + string.Join("; ", only.Select(o => o + " " + cards.Where(c => c.Key.Contains(o + " ")).Sum(c => c.Value.n) + " times, "
                + cards.Where(c => c.Key.Contains(o + " ")).Sum(c => c.Value.bad) + " wrong")));
            if (mode == "real") foreach (var k in byDeck) Console.WriteLine("  deck " + k.Key + " actions " + k.Value.n + " wrong "
                + k.Value.bad + " (" + (100.0 * k.Value.bad / k.Value.n).ToString("0.00") + "%), not judged "
                + (blind.TryGetValue(k.Key, out var hid) ? hid.bad : 0));
            foreach (var k in options_.OrderByDescending(k => k.Value.n).Take(25)) Console.WriteLine("  options: " + k.Key + " x"
                + k.Value.n + " " + k.Value.sample);
            return steps > 50 * games && bad <= Allowed * steps && badOptions <= Allowed * steps && broken == 0;
        }
        /// Does an effect of an unwritten card lie on a player?
        private static bool Strange(Game g)
        {
            foreach (var c in new[] { g.Player1, g.Player2 }) foreach (var e in c.AppliedEnchantments
                ?? new List<SabberStoneCore.Model.Entities.Enchantment>()) if (Db.Of(e.Card) is var n && n > 0
                    && !Db.D[n].Written) return true;
            return false;
        }
        /// Does the difference name a card in a hand or deck that nobody has written?
        private static bool Names(string diff, Sim a,
            Sim b)
        {
            foreach (var q in new[] { a, b }) foreach (var x in q.p)
            {
                for (int i = 0; i < x.nh; i++) if (x.h[i].card > 0
                    && !Db.D[x.h[i].card].Written && diff.Contains(Db.D[x.h[i].card].Name)) return true;
                for (int i = 0; i < x.nd; i++) if (x.d[i].card > 0 && !Db.D[x.d[i].card].Written
                    && diff.Contains(Db.D[x.d[i].card].Name)) return true;
            }
            return false;
        }
        /// Is a card in play that nobody has written yet? Then a difference says nothing about the written ones.
        private static bool Alien(Sim a, Sim b, short[] made, int n)
        {
            bool No(short c) => c > 0 && !Db.D[c].Written && Db.D[c].Type != Def.ENCH;
            foreach (var q in new[] { a, b }) for (int s = 0; s < 2; s++)
            {
                var x = q.p[s];
                if (No(x.wCard) || No(x.power) || No(x.power2)) return true;
                for (int i = 0; i < x.nb; i++) if (No(x.b[i].card)) return true;
                for (int i = 0; i < x.nx; i++) if (No(x.fx[i].code)) return true;
                if (x.nplay > 0 && No(x.play[x.nplay - 1])) return true;
            }
            return false;
        }
        private static short Source(Sim s, int a)
        {
            var x = s.p[s.cur];
            int i = Sim.SrcOf(a);
            switch (Sim.TypeOf(a))
            {
                case Sim.PLAY: case Sim.TRADE: case Sim.PREPARE: return x.h[i].card;
                case Sim.USE: return x.b[i].card;
                case Sim.POWER: return i == 1 ? x.power2 : x.power;
                case Sim.PICK: return s.pend.card;
                case Sim.ATTACK: return i == Sim.HERO ? x.wCard : x.b[i].card;
                default: return 0;
            }
        }
        /// A cheap first look, before the full comparison.
        private static bool Close(Sim a, Sim b)
        {
            if (a.winner != b.winner) return false;
            if (a.winner >= 0) return true;
            if (a.npick != b.npick) return false;
            for (int s = 0; s < 2; s++)
            {
                var x = a.p[s];
                var y = b.p[s];
                if (x.hp != y.hp || x.armor != y.armor || x.nb != y.nb || x.nh != y.nh || x.nd != y.nd
                    || x.wCard != y.wCard) return false;
                for (int i = 0; i < x.nb; i++) if (x.b[i].card != y.b[i].card || x.b[i].hp != y.b[i].hp) return false;
                int sum = 0;
                for (int i = 0; i < x.nh; i++) sum += x.h[i].card - y.h[i].card;
                if (sum != 0) return false;
            }
            return true;
        }
        /// Which engine id stands behind each simulator id; null when hands or decks are in a different order.
        internal static Dictionary<int, int> Map(Sim sim, Sim after)
        {
            var map = new Dictionary<int, int>();
            for (int s = 0; s < 2; s++)
            {
                var x = sim.p[s];
                var y = after.p[s];
                for (int i = 0; i < x.nh; i++)
                {
                    if (Bridge.Text(sim, s, x.h[i]) != Bridge.Text(after, s, y.h[i])) return null;
                    map[x.h[i].id] = y.h[i].id;
                }
                for (int i = 0; i < x.nd; i++) if (x.d[i].card != y.d[i].card) return null; else map[x.d[i].id] = y.d[i].id;
                for (int i = 0; i < x.nb; i++) map[x.b[i].id] = y.b[i].id;
            }
            return map;
        }

        private static List<(byte cls, short[] cards, string id)> decks;
        private static Game Start(Random random, string mode, out string[] who)
        {
            lock (gate)
                if (decks == null)
                {
                    decks = new List<(byte, short[], string)>();
                    int whole = 0, total = 0;
                    foreach (var e in Matches.Decks.Values.Where(d => d.Admitted))
                    {
                        var l = e.ExpandedCardIds().Select(id => Db.Of(id))
                            .ToArray();
                        total++;
                        if (l.All(c => Db.D[c].Written)) whole++; else if (mode == "real") continue;
                        decks.Add(((byte)(int)(CardClass)Enum.Parse(typeof(CardClass), e.Class.Replace("_", ""), true), l, e.Id));
                    }
                    Console.WriteLine("decks with every card written: " + whole + " of " + total);
                }
            var a = decks[random.Next(decks.Count)];
            var b = decks[random.Next(decks.Count)];
            who = new[] { a.id, b.id };
            List<Card> Mix((byte cls, short[] cards, string id) d)
            {
                var pool = Enumerable.Range(1, Db.Known - 1)
                    .Where(i => Db.D[i].Collectible && Db.D[i].Written && Db.D[i].Standard && Db.D[i].Type <= Def.LOCATION
                    && Db.D[i].Type != Def.POWER && !Db.D[i].Quest && ((Db.D[i].Classes >> d.cls & 1) != 0 || Db.D[i].Cls == Db.NEUTRAL))
                    .ToArray();
                var l = d.cards.ToList();
                for (int i = 0; i < l.Count; i++) if (!Db.D[l[i]].Written || mode == "mixed"
                    && random.Next(2) == 0) l[i] = (short)pool[random.Next(pool.Length)];
                foreach (string id in only)
                {
                    short c = Db.Of(id);
                    if (c > 0) for (int k = 0; k < Math.Max(1, 6 / only.Length); k++) l[random.Next(l.Count)] = c;
                }
                return l.Select(c => Cards.FromId(Db.D[c].Id)).ToList();
            }
            var one = Mix(a);
            var two = Mix(b);
            Dictionary<string, string[]> Boards(List<Card> l)
            {
                var r = new Dictionary<string, string[]>();
                if (l.Any(c => c.Id == "JAIL_397")) { l.RemoveAll(c => c.Id == "JAIL_328"); r["JAIL_397"] = new[] { "JAIL_328" }; }
                if (l.Any(c => c.Id == "JAIL_831")) r["JAIL_831"] = new[] { "EDR_259", "EDR_489", "EDR_471" };
                return r.Count == 0 ? null
                    : r;
            }
            var left = Boards(one);
            var right = Boards(two);
            var game = new Game(new SabberStoneCore.Config.GameConfig { FormatType = FormatType.FT_STANDARD,
                PoolFormat = SabberStoneCore.Config.GenerationFormat.Standard, Player1HeroClass = (CardClass)a.cls,
                Player2HeroClass = (CardClass)b.cls, Player1Deck = one, Player2Deck = two, Player1Sideboards = left,
                Player2Sideboards = right, StartPlayer = random.Next(2) + 1, Shuffle = true, RandomSeed = random.Next(),
                SkipMulligan = true, History = false, Logging = false, EnableCorpses = true });
            game.StartGame();
            return game;
        }

    }

}
