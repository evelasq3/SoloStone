namespace SoloStone.NeuralAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Config;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;

    internal sealed class Meta
    {
        internal sealed class Deck { public byte Cls; public short[] Cards = Array.Empty<short>(); }

        internal readonly Deck[] Known;
        internal readonly HashSet<short> Pool;
        internal readonly short[] Any, AllSecrets;
        internal readonly short[][] Copies = new short[16][], Of = new short[16][], ClassSecrets = new short[16][];

        internal Meta(IReadOnlyList<NpcDeckEntry> decks, GenerationFormat mode, IEnumerable<string> words)
        {
            var blank = Catalog.Blank(mode, decks.FirstOrDefault(d => d.Admitted));
            IEnumerable<Card> Find(IEnumerable<string> ids) => ids.Select(id => Cards.TryFromId(id, out var c) ? c : null).Where(c => c != null);
            var candidates = Enumerable.Range(1, 14).SelectMany(c =>
                OfflineCardPools.Candidates(blank, (CardClass)c, new OfflinePoolFilter(), 0, PoolDestination.Hand)).Where(c => c.Implemented);
            var listed = Find(decks.SelectMany(d => d.ExpandedCardIds().Concat(d.Sideboards.SelectMany(s => s.Cards.Select(c => c.Id)))));
            var pool = candidates.Concat(listed).Distinct().ToArray();
            Catalog.Add(blank, pool.Concat(Find(words.Select(w => w.Substring(w.IndexOf(':') + 1)))));
            Pool = new HashSet<short>(pool.Select(c => Catalog.LookupRow(c.Id)));
            Known = decks.Where(e => e.Admitted).OrderBy(e => e.Id, StringComparer.Ordinal).Select(Read).ToArray();
            var real = Pool.OrderBy(row => row).Select(Catalog.At)
                .Where(d => d.Collectible && d.Type <= CardInfo.LOCATION && d.Type != CardInfo.POWER && !d.Quest && !d.Never).ToArray();
            Any = real.Select(d => d.Row).ToArray();
            AllSecrets = real.Where(d => d.Secret).Select(d => d.Row).ToArray();
            for (int c = 1; c < 16; c++)
            {
                if (Catalog.ClassPower[c] == null) continue;
                Of[c] = real.Where(d => (d.Classes >> c & 1) != 0).Select(d => d.Row).ToArray();
                if (Of[c].Length == 0) { Of[c] = null; continue; }
                Copies[c] = Known.Where(d => d.Cls == c).SelectMany(d => d.Cards).ToArray();
                if (Copies[c].Length == 0) Copies[c] = Of[c];
                ClassSecrets[c] = Of[c].Where(r => Catalog.Info[r].Secret).ToArray();
            }
        }

        private static Deck Read(NpcDeckEntry e)
        {
            var cards = e.ExpandedCardIds().Select(Catalog.LookupRow).Where(r => r > 0).OrderBy(r => r).ToArray();
            byte cls = (byte)(int)(CardClass)Enum.Parse(typeof(CardClass), e.Class.Replace("_", ""), true);
            return new Deck { Cls = cls, Cards = cards };
        }
    }

    internal sealed class Belief
    {
        private const double Miss = .03;
        private readonly Meta meta;
        internal Belief(Meta meta) { this.meta = meta; }
        private Meta.Deck[] decks;
        private double[] weight;
        private double total;
        private int seenStamp = -1;
        private byte cls;
        private readonly short[] seenBuf = new short[48];
        private readonly short[] pool = new short[160];
        private readonly int[] have = new int[32768];

        private int CollectEnemySeen(Game g, int seat, SeatMemory mem)
        {
            var players = new[] { g.Player1, g.Player2 };
            var enemy = players[1 - seat];
            int n = 0;
            foreach (var f in g.HistoryFacts.Query.Events<HistoryFact>())
            {
                if (f is CardPlayedFact p && p.ControllerId == enemy.Id && p.DefinitionKnown && n < seenBuf.Length)
                {
                    if (!mem.DrawnPlays.Contains(p.PlayId)) continue;
                    var card = Cards.FromAssetId(p.DbfId);
                    short row = Catalog.LookupRow(card?.Id);
                    if (row <= 0) continue;
                    if (View.NeverShown(g, card, p.EntityId)) continue;
                    seenBuf[n++] = row;
                }
            }
            return n;
        }

        internal void Update(Game g, int seat, SeatMemory mem)
        {
            var enemy = seat == 0 ? g.Player2 : g.Player1;
            int nseen = CollectEnemySeen(g, seat, mem);
            byte now = BaseClass(enemy.HeroClass);
            if (decks != null && nseen == seenStamp && cls == now) return;
            seenStamp = nseen;
            cls = now;
            decks = meta.Known.Where(d => d.Cls == cls).ToArray();
            if (decks.Length == 0) decks = new[] { new Meta.Deck { Cls = cls, Cards = Array.Empty<short>() } };
            weight = new double[decks.Length];
            total = 0;
            for (int k = 0; k < decks.Length; k++)
            {
                double w = 1;
                int lim = Math.Min(have.Length, Catalog.Used);
                Array.Clear(have, 0, lim);
                foreach (short c in decks[k].Cards) have[c]++;
                for (int i = 0; i < nseen; i++) if (--have[seenBuf[i]] < 0) w *= Miss;
                total += weight[k] = w;
            }
        }

        private byte BaseClass(CardClass cc)
        {
            int v = (int)cc;
            return v > 0 && v < 16 && meta.Copies[v] != null ? (byte)v : (byte)CardClass.MAGE;
        }

        private static bool IsUnknown(SabberStoneCore.Model.Entities.IPlayable c) => c is SabberStoneCore.Model.Entities.Unknown || c.Card == null
            || c.Card.Type == CardType.INVALID || string.IsNullOrEmpty(c.Card.Id);

        internal string[] OwnDeck(Game g, SabberStoneCore.Model.Entities.Controller me, SeatMemory mem, Func<int, int> pick)
        {
            string[] all = null;
            List<string> left = null;
            int tens = 0;
            for (int i = 0; i < me.DeckZone.Count; i++)
            {
                var c = me.DeckZone[i];
                if (!IsUnknown(c)) continue;
                if (all == null)
                {
                    all = new string[me.DeckZone.Count];
                    left = mem.OwnList.Select(card => card.Id).ToList();
                    tens = mem.OwnTen == null ? 0 : 10;
                    foreach (var e in g.IdEntityDic.Values)
                        if (e.Card != null && !(e is SabberStoneCore.Model.Entities.Unknown))
                            if (g.HistoryFacts.Query.KnownOrigin(e.Id, me.Id) == true) left.Remove(e.Card.Id);
                            else if (tens > 0 && e.Card.Id == mem.OwnTen.Id && e.Controller == me) tens--;
                }
                if (left.Count > 0 && g.HistoryFacts.Query.KnownOrigin(c.Id, me.Id) != false)
                {
                    int at = pick(left.Count);
                    all[i] = left[at];
                    left.RemoveAt(at);
                }
                else if (tens-- > 0) all[i] = mem.OwnTen.Id;
                else
                {
                    var any = meta.Of[(int)me.HeroClass] ?? meta.Any;
                    all[i] = Catalog.Info[any[pick(any.Length)]].Id;
                }
            }
            return all;
        }

        internal void Sample(Game g, int seat, SeatMemory mem, int oppSecrets, int seed,
            out string[] hand, out string[] deck, out string[] secrets,
            out string[] ownDeckUnknowns, out string[] ownHandUnknowns)
        {
            Update(g, seat, mem);
            var r = new Dice((ulong)(uint)seed * 31 + 5);
            var me = seat == 0 ? g.Player1 : g.Player2;
            var op = seat == 0 ? g.Player2 : g.Player1;
            int nseen = seenStamp;

            double u = r.Next(1 << 24) / (double)(1 << 24) * total;
            int k = 0;
            for (; k < decks.Length - 1; k++) { u -= weight[k]; if (u <= 0) break; }

            int n = 0;
            int lim = Math.Min(have.Length, Catalog.Used);
            Array.Clear(have, 0, lim);
            for (int i = 0; i < nseen; i++) have[seenBuf[i]]++;
            foreach (short c in decks[k].Cards)
                if (have[c] > 0) have[c]--;
                else if (n < pool.Length) pool[n++] = c;

            var common = meta.Copies[cls];
            var own = meta.Of[cls];
            if (n > 0 && r.Next(6) == 0)
                for (int i = 0; i < 3; i++) pool[r.Next(n)] = common[r.Next(common.Length)];

            short Made() { var from = r.Next(2) == 0 ? own : meta.Any; return from[r.Next(from.Length)]; }

            secrets = new string[oppSecrets];
            var usedSecrets = new short[oppSecrets];
            for (int i = 0; i < oppSecrets; i++)
            {
                short got = 0;
                int tries = 0;
                foreach (short s in meta.ClassSecrets[cls] ?? Array.Empty<short>())
                    if (!Contains(usedSecrets, i, s) && r.Next(++tries) == 0) got = s;
                if (got == 0)
                    foreach (short s in meta.AllSecrets)
                        if (!Contains(usedSecrets, i, s) && r.Next(++tries) == 0) got = s;
                usedSecrets[i] = got;
                secrets[i] = got > 0 ? Catalog.Info[got].Id : "";
            }

            int nh = op.HandZone.Count;
            hand = new string[nh];
            var isStartHidden = new bool[nh];
            int hiddenStart = 0;
            for (int i = 0; i < nh; i++)
            {
                bool pubCoin = i == mem.Coin && Catalog.CoinCard != null;
                bool pubReturned = i < mem.Returned.Length && mem.Returned[i] && !(op.HandZone[i] is SabberStoneCore.Model.Entities.Unknown);
                if (pubCoin) hand[i] = Catalog.CoinCard.Id;
                else if (pubReturned) hand[i] = op.HandZone[i].Card.Id;
                else if (i < mem.Drawn.Length && mem.Drawn[i]) { isStartHidden[i] = true; hiddenStart++; }
                else hand[i] = Catalog.Info[Made()].Id;
            }

            int nd = op.DeckZone.Count;
            while (n < hiddenStart + nd && n < pool.Length)
                pool[n++] = r.Next(3) == 0 ? Made() : common[r.Next(common.Length)];
            while (n > hiddenStart + nd)
            {
                int j = r.Next(n);
                pool[j] = pool[--n];
            }
            for (int i = 0; i < nh; i++)
            {
                if (!isStartHidden[i]) continue;
                int j = r.Next(n);
                hand[i] = Catalog.Info[pool[j]].Id;
                pool[j] = pool[--n];
            }
            deck = new string[nd];
            for (int i = 0; i < nd; i++)
                deck[i] = Catalog.Info[i < n ? pool[i] : common[r.Next(common.Length)]].Id;

            ownDeckUnknowns = OwnDeck(g, me, mem, r.Next);
            ownHandUnknowns = null;
            for (int i = 0; i < me.HandZone.Count; i++)
            {
                var c = me.HandZone[i];
                if (c is SabberStoneCore.Model.Entities.Unknown || c.Card == null || c.Card.Type == CardType.INVALID || string.IsNullOrEmpty(c.Card.Id))
                {
                    ownHandUnknowns = ownHandUnknowns ?? new string[me.HandZone.Count];
                    ownHandUnknowns[i] = Catalog.Info[meta.Any[r.Next(meta.Any.Length)]].Id;
                }
            }
        }

        private static bool Contains(short[] arr, int count, short val)
        {
            for (int i = 0; i < count; i++) if (arr[i] == val) return true;
            return false;
        }

        internal struct Dice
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
                return n <= 1 ? 0 : (int)((s >> 11) % (ulong)n);
            }
        }
    }
}
