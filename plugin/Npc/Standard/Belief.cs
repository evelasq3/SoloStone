namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Enums;

    /// Beside: the Beasts chosen for King of the Underbelly. Beatrix's choice is in Cards ten times, as the rules put it into the deck.
    internal sealed class Deck { public byte Cls, Groups; public short[] Cards, Beside = Array.Empty<short>(); }

    /// The deck lists and card pools of today's Standard. The lists are public: a player may expect any of them from an enemy.
    internal static class Meta
    {
        /// Set once by the host: the text of decks-v1.json.
        internal static Func<string> ReadDecks { get; set; }
        internal static Deck[] Known;
        internal static short[] Any;                        // every card that random effects can make
        // per class: the cards of its lists, as often as they occur; the class cards that random effects can make
        internal static readonly short[][] Copies = new short[16][], Of = new short[16][];
        internal static readonly short[] Power = new short[16];
        private static readonly Dictionary<int, string> Powers = new Dictionary<int, string>
        {
            [Db.PRIEST] = "HERO_09bp", [Db.DRUID] = "HERO_06bp", [Db.MAGE] = "HERO_08bp", [Db.SHAMAN] = "HERO_02bp",
            [Db.WARLOCK] = "HERO_07bp", [Db.ROGUE] = "HERO_03bp",
            [Db.PALADIN] = "HERO_04bp", [Db.WARRIOR] = "HERO_01bp", [Db.HUNTER] = "HERO_05bp", [Db.DEMONHUNTER] = "HERO_10bp",
            [Db.DEATHKNIGHT] = "HERO_11bp",
        };
        private static readonly Lazy<IReadOnlyList<NpcDeckEntry>> decks = new Lazy<IReadOnlyList<NpcDeckEntry>>(() =>
            NpcDeckLibrary.Parse(ReadDecks()).Decks);
        private static readonly Lazy<bool> ready = new Lazy<bool>(Load);
        internal static IReadOnlyList<NpcDeckEntry> Decks() => decks.Value;
        internal static void Init() { _ = ready.Value; }
        internal static byte GroupsOf(short[] cards)
        {
            int g = 0;
            foreach (short c in cards) g |= Db.D[c].Group;
            if (cards.Select(c => Db.D[c].Cost).Distinct().Count() >= 10) g |= Side.TENCOSTS;
            return (byte)g;
        }

        private static bool Load()
        {
            Known = Decks().Where(e => e.Admitted).OrderBy(e => e.Id, StringComparer.Ordinal).Select(Read).ToArray();
            var real = Enumerable.Range(1, Db.Known - 1).Select(i => Db.D[i])
                .Where(d => d.Collectible && d.Standard && d.Type <= Def.LOCATION && d.Type != Def.POWER && !d.Quest).ToArray();
            Any = real.Where(d => !d.Never).Select(d => d.id).ToArray();
            foreach (var power in Powers)
            {
                int c = power.Key;
                Power[c] = Db.Of(power.Value);
                Of[c] = real.Where(d => (d.Classes >> c & 1) != 0 && !d.Never).Select(d => d.id).ToArray();
                Copies[c] = Known.Where(d => d.Cls == c).SelectMany(d => d.Cards).ToArray();
                if (Copies[c].Length == 0) Copies[c] = Of[c];
            }
            return true;
        }
        private static Deck Read(NpcDeckEntry e)
        {
            var cards = e.ExpandedCardIds().Select(id => Db.Of(id)).ToList();
            var deck = new Deck { Groups = GroupsOf(cards.ToArray()),
                Cls = (byte)(int)(CardClass)Enum.Parse(typeof(CardClass), e.Class.Replace("_", ""), true) };
            foreach (var board in e.Sideboards)
                if (board.Owner == "JAIL_397") cards.AddRange(Enumerable.Repeat(Db.Of(board.Cards[0].Id), 10));
                else deck.Beside = board.Cards.SelectMany(c => Enumerable.Repeat(Db.Of(c.Id), c.Count)).ToArray();
            deck.Cards = cards.OrderBy(c => c).ToArray();
            return deck;
        }
    }

    /// One player's guess of everything it cannot see. Deal() overwrites the opponent's hidden hand, deck and secrets and the order
    /// of both decks, without reading what was there.
    internal sealed class Belief
    {
        private const double Miss = .03;     // how much less likely a listed deck gets per shown card it does not contain
        private Deck[] decks;
        private double[] weight;
        private double total;
        private int seenAt = -1;
        private byte cls;
        private readonly short[] pool = new short[Side.DeckMax + 80];
        private int n;
        private readonly int[] have = new int[Db.N];
        private readonly Sim back = new Sim();

        internal void Reset() { seenAt = -1; decks = null; }
        internal void Update(Sim s, int me)
        {
            var op = s.p[1 - me];
            int stamp = op.nseen;
            byte now = Base(op);
            if (decks != null && stamp == seenAt && cls == now) return;
            seenAt = stamp;
            cls = now;
            decks = Meta.Known.Where(d => d.Cls == cls).ToArray();
            if (decks.Length == 0) decks = new[] { new Deck { Cls = cls, Cards = Array.Empty<short>() } };
            weight = new double[decks.Length];
            total = 0;
            for (int k = 0; k < decks.Length; k++)
            {
                double w = 1;
                Array.Clear(have, 0, have.Length);
                foreach (short c in decks[k].Cards) have[c]++;
                for (int i = 0; i < op.nseen; i++) if (--have[op.seen[i]] < 0) w *= Miss;
                total += weight[k] = w;
            }
        }
        private byte Base(Side op) => op.cls > 0 && op.cls < 16 && Meta.Copies[op.cls] != null ? op.cls : (byte)Db.MAGE;

        internal void Deal(Sim w, int me, int seed)
        {
            w.Seed((ulong)(uint)seed + 77);
            w.ordered = false;
            Fill(w, me, seed);
            // a pending Rewind: the position it would go back to hides the same cards
            if (w.back != null) { back.CopyFrom(w.back); back.ordered = false; Fill(back, me, seed); w.back = back; }
        }
        private void Fill(Sim w, int me, int seed)
        {
            var r = new Dice((ulong)(uint)seed * 31 + 5);
            var op = w.p[1 - me];
            double u = r.Next(1 << 24) / (double)(1 << 24) * total;
            int k = 0;
            for (; k < decks.Length - 1; k++) { u -= weight[k]; if (u <= 0) break; }
            // The guessed list, less what has been shown.
            n = 0;
            Array.Clear(have, 0, have.Length);
            for (int i = 0; i < op.nseen; i++) have[op.seen[i]]++;
            foreach (short c in decks[k].Cards) if (have[c] > 0) have[c]--; else if (!Db.D[c].Vanishes || w.turn <= 0) pool[n++] = c;
            var common = Meta.Copies[cls];
            var own = Meta.Of[cls];
            op.groups |= decks[k].Groups;
            if (n > 0 && r.Next(6) == 0) for (int i = 0; i < 3; i++) pool[r.Next(n)] = common[r.Next(common.Length)];
            for (int i = 0; i < op.nx; i++)
            {
                if (op.fx[i].code > 0 && !Db.D[op.fx[i].code].Secret) continue;
                int tries = 0;
                short got = 0;
                foreach (short c in own) if (Db.D[c].Secret && !Has(op, i, c) && r.Next(++tries) == 0) got = c;
                if (got == 0) foreach (short c in Meta.Any) if (Db.D[c].Secret && !Has(op, i, c) && r.Next(++tries) == 0) got = c;
                op.fx[i].code = got;
            }
            // Cards that were made during the game come from anywhere, mostly from the player's own class.
            short Made() { var from = r.Next(2) == 0 ? own : Meta.Any; return from[r.Next(from.Length)]; }
            int hidden = 0;
            for (int i = 0; i < op.nh; i++)
            {
                ref Held h = ref op.h[i];
                if (h.Is(Held.PUB)) continue;
                h = new Held { id = h.id, born = h.born, fix = -1, st = (ushort)(h.st & (Held.START | Held.NEW)) };
                if (h.Is(Held.START)) hidden++; else h.card = Made();
            }
            for (int i = op.nbag - 1; i >= 0; i--) if (op.bagOf[i] == C.JAIL_831) w.Unbag(1 - me, i);
            if (decks[k].Beside.Length > 0)
            {
                bool gone = false;
                for (int i = 0; i < op.nplay; i++) gone |= op.play[i] == C.JAIL_831;
                if (!gone) foreach (short c in decks[k].Beside) w.Bag(1 - me, C.JAIL_831, new Held { card = c, fix = -1 });
            }
            for (int i = 0; i < op.nbag; i++)
                if (op.bagOf[i] != 0 && op.bagOf[i] != C.JAIL_831 && op.bagOf[i] != C.CAP_806 && op.bagOf[i] != C.EDR_819)
                {
                    ref Held h = ref op.bag[i];
                    h = new Held { id = h.id, fix = -1, mod = h.mod, st = Held.NEW, card = common[r.Next(common.Length)] };
                }
            foreach (var f in Library.Guess) f(w, me, r.Next);
            while (n < hidden + op.nd && n < pool.Length) pool[n++] = r.Next(3) == 0 ? Made() : common[r.Next(common.Length)];
            while (n > hidden + op.nd) { int j = r.Next(n); pool[j] = pool[--n]; }
            for (int i = 0; i < op.nh; i++) if (!op.h[i].Is(Held.PUB) && op.h[i].Is(Held.START))
            {
                int j = r.Next(n);
                op.h[i].card = pool[j];
                pool[j] = pool[--n];
            }
            for (int i = 0; i < op.nd; i++)
                op.d[i] = new Held { id = op.d[i].id, card = i < n ? pool[i] : common[r.Next(common.Length)], fix = -1, st = Held.START };
        }
        private static bool Has(Side x, int until, int card)
        {
            for (int i = 0; i < until; i++) if (x.fx[i].code == card) return true;
            return false;
        }
        private struct Dice
        {
            private ulong s;
            public Dice(ulong seed)
            {
                s = seed * 0x9E3779B97F4A7C15UL ^ 0xA0761D6478BD642FUL;
                if (s == 0) s = 1;
                Next(2);
                Next(2);
            }
            public int Next(int n)
            {
                s ^= s << 13;
                s ^= s >> 7;
                s ^= s << 17;
                return n <= 1 ? 0
                    : (int)((s >> 11) % (ulong)n);
            }
        }
    }
}
