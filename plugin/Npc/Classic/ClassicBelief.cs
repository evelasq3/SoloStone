using System;
using System.Collections.Generic;
using System.IO;

namespace SoloStone.ClassicAi
{
    // Inside the namespace, so that these names win over the game client's own global types (Card, Entity, ...).
    using SabberStoneCore.Enums;
    using static SoloStone.ClassicAi.ClassicCards;

    // One player's guess of everything it cannot see, from the public lists of Classic decks. Deal() overwrites the
    // opponent's hidden hand, deck and Secrets without reading what was there.
    // Constructed: the opponent plays one of the lists. Arena: a drafted deck matches no list, so every hidden card is
    // drawn by how often the card appears in the Arena lists of the opponent's class.
    internal sealed class ClassicBelief
    {
        private sealed class List
        {
            internal byte Class;
            internal short[] Cards;
            internal bool HasSecret;
        }

        private sealed class Meta
        {
            internal readonly System.Collections.Generic.List<List> All = new System.Collections.Generic.List<List>();
            // By class: every card copy in the lists (so a card's frequency), and the class's Secrets.
            internal readonly Dictionary<byte, short[]> Copies = new Dictionary<byte, short[]>();
            internal readonly Dictionary<byte, short[]> Secrets = new Dictionary<byte, short[]>();
            // Arena, by class: each card's weight, by table index; zero for a card the class cannot have.
            internal readonly Dictionary<byte, int[]> Drafted = new Dictionary<byte, int[]>();
        }

        private static Meta shared, sharedArena;
        private const double Miss = .03;     // how much less likely a list gets per shown card it does not contain
        // Arena weights: each copy in the lists counts this much, and every legal card has at least 1.
        private const int CopyWeight = 20;

        private readonly Meta meta;
        private readonly System.Collections.Generic.List<List> lists = new System.Collections.Generic.List<List>();
        private double[] weight = new double[64];
        private double total;
        private int stamp = -1;
        private byte cls;
        private readonly short[] pool = new short[128];
        private int size;
        private readonly int[] have = new int[Count];

        private readonly bool arena;
        private readonly int[] weighted, upTo;       // Arena: weights less what was shown, and their running sums
        private int drawTotal;

        // arena: readDecks gives the Arena lists (arena-classic-decks-v1.json).
        internal ClassicBelief(Func<string> readDecks, bool arena = false)
        {
            this.arena = arena;
            if (arena)
            {
                if (sharedArena == null) sharedArena = LoadArena(readDecks);
                meta = sharedArena;
                weighted = new int[Count];
                upTo = new int[Count];
                return;
            }
            if (shared == null) shared = Load(readDecks);
            meta = shared;
        }

        private static Meta LoadArena(Func<string> readDecks)
        {
            if (readDecks == null) throw new InvalidOperationException("ClassicPlayer.ReadArenaDecks is not set.");
            var result = new Meta();
            foreach (CardClass heroClass in Classes)
            {
                byte c = (byte)heroClass;
                var table = result.Drafted[c] = new int[Count];
                var secrets = new System.Collections.Generic.List<short>();
                for (short i = 0; i < Count; i++)
                {
                    if (!Collectible[i] || Class[i] != c && Class[i] != (byte)CardClass.NEUTRAL) continue;
                    table[i] = 1;
                    if (Secret[i]) secrets.Add(i);
                }
                result.Secrets[c] = secrets.ToArray();
            }
            var root = NpcWorldJson.Object(NpcWorldJson.Parse(readDecks()));
            foreach (object value in NpcWorldJson.List(root, "decks"))
            {
                var deck = NpcWorldJson.Object(value);
                if (!Enum.TryParse(NpcWorldJson.Text(deck, "class"), true, out CardClass heroClass)) continue;
                if (!result.Drafted.TryGetValue((byte)heroClass, out var table)) continue;
                foreach (object row in NpcWorldJson.List(deck, "cards"))
                {
                    var card = NpcWorldJson.Object(row);
                    if (TryIndex(NpcWorldJson.Text(card, "id"), out short entry) && table[entry] > 0)
                        table[entry] += CopyWeight * NpcWorldJson.Integer(card, "count");
                }
            }
            return result;
        }

        private static readonly CardClass[] Classes =
        {
            CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE,
            CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR,
        };

        private static Meta Load(Func<string> readDecks)
        {
            if (readDecks == null) throw new InvalidOperationException("ClassicPlayer.ReadDecks is not set.");
            var result = new Meta();
            var root = NpcWorldJson.Object(NpcWorldJson.Parse(readDecks()));
            foreach (object value in NpcWorldJson.List(root, "decks"))
            {
                var deck = NpcWorldJson.Object(value);
                if (NpcWorldJson.Text(deck, "admission") != "admitted") continue;
                if (!Enum.TryParse(NpcWorldJson.Text(deck, "class"), true, out CardClass heroClass)) continue;
                var cards = new System.Collections.Generic.List<short>();
                bool secret = false;
                foreach (object row in NpcWorldJson.List(deck, "cards"))
                {
                    var card = NpcWorldJson.Object(row);
                    // A card outside the table is left out; the list still tells what else the deck holds.
                    if (!TryIndex(NpcWorldJson.Text(card, "id"), out short entry)) continue;
                    for (int i = NpcWorldJson.Integer(card, "count"); i > 0; i--) cards.Add(entry);
                    secret |= Secret[entry];
                }
                cards.Sort();
                if (cards.Count == 0) continue;
                result.All.Add(new List { Class = (byte)heroClass, Cards = cards.ToArray(), HasSecret = secret });
            }
            foreach (CardClass heroClass in Classes)
            {
                byte c = (byte)heroClass;
                var copies = new System.Collections.Generic.List<short>();
                foreach (var list in result.All) if (list.Class == c) copies.AddRange(list.Cards);
                var secrets = new System.Collections.Generic.List<short>();
                var any = new System.Collections.Generic.List<short>();
                for (short i = 0; i < Count; i++)
                {
                    if (!Collectible[i] || Class[i] != c && Class[i] != (byte)CardClass.NEUTRAL) continue;
                    any.Add(i);
                    if (Secret[i]) secrets.Add(i);
                }
                result.Copies[c] = copies.Count > 0 ? copies.ToArray() : any.ToArray();
                result.Secrets[c] = secrets.ToArray();
            }
            return result;
        }

        // Weighs the lists of the opponent's class by how well they explain what it has shown.
        internal void Update(ClassicSim s, int me)
        {
            var op = s.P[1 - me];
            int now = op.SeenCount * 8 + op.SecretCount;
            if (now == stamp && cls == op.Class) return;
            stamp = now;
            cls = op.Class;
            if (arena) { Weigh(op); return; }
            lists.Clear();
            foreach (var list in meta.All) if (list.Class == cls) lists.Add(list);
            if (weight.Length < lists.Count) weight = new double[lists.Count];
            total = 0;
            for (int k = 0; k < lists.Count; k++)
            {
                double w = 1;
                Array.Clear(have, 0, have.Length);
                foreach (short c in lists[k].Cards) have[c]++;
                for (int i = 0; i < op.SeenCount; i++)
                {
                    int c = op.Seen[i];
                    bool deckCard = Collectible[c] && (Class[c] == cls || Class[c] == (byte)CardClass.NEUTRAL);
                    if (deckCard && --have[c] < 0) w *= Miss;
                }
                if (op.SecretCount > 0 && !lists[k].HasSecret) w *= Miss;
                total += weight[k] = w;
            }
        }

        // Arena: the class's table less the copies shown, as running sums to draw from.
        private void Weigh(Side op)
        {
            if (!meta.Drafted.TryGetValue(cls, out var table)) table = meta.Drafted[(byte)CardClass.MAGE];
            Array.Copy(table, weighted, Count);
            for (int i = 0; i < op.SeenCount; i++)
            {
                int c = op.Seen[i];
                if (weighted[c] > 1) weighted[c] = Math.Max(1, weighted[c] - CopyWeight);
            }
            drawTotal = 0;
            for (int i = 0; i < Count; i++) upTo[i] = drawTotal += weighted[i];
        }

        // Arena: one card, any number of copies.
        private short Draw(ClassicSim w)
        {
            int r = w.Roll(drawTotal);
            int low = 0, high = Count - 1;
            while (low < high)
            {
                int mid = (low + high) >> 1;
                if (upTo[mid] > r) high = mid;
                else low = mid + 1;
            }
            return (short)low;
        }

        private void DealDrafted(ClassicSim w, Side op)
        {
            // Face-down Secrets differ from each other.
            var secrets = SecretsFor(w, op);
            for (int i = 0; i < op.SecretCount; i++)
            {
                int sum = 0;
                foreach (short c in secrets) if (!Holds(op, i, c)) sum += Math.Max(1, weighted[c]);
                op.Secrets[i] = secrets[0];
                if (sum == 0) continue;
                int r = w.Roll(sum);
                foreach (short c in secrets)
                {
                    if (Holds(op, i, c)) continue;
                    r -= Math.Max(1, weighted[c]);
                    if (r < 0) { op.Secrets[i] = c; break; }
                }
            }
            for (int i = 0; i < op.HandCount; i++)
            {
                if (op.Hand[i].Public) continue;
                op.Hand[i].Card = Draw(w);
                op.Hand[i].CostMod = 0;
            }
            for (int i = 0; i < op.DeckCount; i++) op.Deck[i] = Draw(w);
        }

        // Fills in the hidden cards of w for one possible world; the same seed gives the same world.
        internal void Deal(ClassicSim w, int me, int seed)
        {
            w.Seed((ulong)(uint)seed + 77);
            var op = w.P[1 - me];
            w.UnorderedDecks = true;                    // the order of both decks is unknown
            if (arena) { DealDrafted(w, op); return; }
            var common = meta.Copies[cls];
            // One of the lists, less what has been shown.
            size = 0;
            if (lists.Count > 0)
            {
                double r = w.Roll(1 << 24) / (double)(1 << 24) * total;
                int k = 0;
                for (; k < lists.Count - 1; k++) { r -= weight[k]; if (r <= 0) break; }
                Array.Clear(have, 0, have.Length);
                for (int i = 0; i < op.SeenCount; i++) have[op.Seen[i]]++;
                foreach (short c in lists[k].Cards)
                    if (have[c] > 0) have[c]--;
                    else pool[size++] = c;
            }
            // Now and then a few cards the list does not have.
            if (size > 0 && w.Roll(6) == 0)
                for (int i = 0; i < 3; i++) pool[w.Roll(size)] = common[w.Roll(common.Length)];
            DealSecrets(w, op);
            int hidden = 0;
            for (int i = 0; i < op.HandCount; i++) if (!op.Hand[i].Public) hidden++;
            int needed = Math.Min(pool.Length, hidden + op.DeckCount);
            while (size < needed) pool[size++] = common[w.Roll(common.Length)];
            while (size > needed) { int j = w.Roll(size); pool[j] = pool[--size]; }
            for (int i = 0; i < op.HandCount; i++)
            {
                if (op.Hand[i].Public || size == 0) continue;
                int j = w.Roll(size);
                op.Hand[i].Card = pool[j];
                op.Hand[i].CostMod = 0;
                pool[j] = pool[--size];
            }
            for (int i = 0; i < op.DeckCount; i++) op.Deck[i] = i < size ? pool[i] : common[w.Roll(common.Length)];
        }

        private void DealSecrets(ClassicSim w, Side op)
        {
            for (int i = 0; i < op.SecretCount; i++)
            {
                int got = -1, n = 0;
                for (int j = 0; j < size; j++)
                    if (Secret[pool[j]] && !Holds(op, i, pool[j]) && w.Roll(++n) == 0) got = j;
                if (got >= 0)
                {
                    op.Secrets[i] = pool[got];
                    pool[got] = pool[--size];
                    continue;
                }
                var any = SecretsFor(w, op);
                int tries = 0;
                do op.Secrets[i] = any[w.Roll(any.Length)];
                while (Holds(op, i, op.Secrets[i]) && ++tries < 20);
            }
        }

        // The Secrets the opponent may hold. A class without any took them from the other player's deck (Thoughtsteal,
        // Mind Vision).
        private short[] SecretsFor(ClassicSim w, Side op)
        {
            if (meta.Secrets.TryGetValue(cls, out var own) && own.Length > 0) return own;
            var other = w.P[op == w.P[0] ? 1 : 0];
            if (meta.Secrets.TryGetValue(other.Class, out var taken) && taken.Length > 0) return taken;
            return meta.Secrets[(byte)CardClass.MAGE];
        }

        private static bool Holds(Side x, int until, int card)
        {
            for (int i = 0; i < until; i++) if (x.Secrets[i] == card) return true;
            return false;
        }
    }
}
