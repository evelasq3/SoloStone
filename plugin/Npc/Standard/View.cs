namespace SoloStone.StandardAi
{
    using System;
    using System.Linq;

    // What the network reads of a position: the numbers of table rows, per minion, per card in hand and for the rest of the table.
    // It reads nothing of the opponent's hidden cards, of any deck's order, and no entity id. The places of things are fixed by
    // the trained network: some belong to older games it also learned from and stay empty today (the jumps in `o` and `b` below).
    internal sealed class View
    {
        // Every table starts with one row per card (twice where a card can have two roles); the numbers follow.
        internal static int N => Db.Known;
        // where the numbers of today's game begin
        internal const int WasMinX = 96, WasHandX = 48, WasDeckX = 4, WasGlobX = 640, WasActX = 80;
        internal const int MinX = WasMinX + 64, HandX = WasHandX + 48, DeckX = WasDeckX + 4, CountAt = WasGlobX + 256, Counts = 96,
            GlobX = CountAt + 2 * Counts * 8, ActX = WasActX + 48;
        // behind the moves' own numbers: the card rows once more, as the card that asks or a gift
        internal static int ActTable => N + ActX;
        internal const int MinW = 26, HandW = 14, Mins = 14, Hands = 10, DeckMax = 48, SeenMax = 48, DeadMax = 40, GlobMax = 144;
        // of a move: four table rows, source slot, target slot (0 = none, slots from 1; hand from 15)
        internal const int ActW = 6;
        internal readonly short[] min = new short[Mins * MinW], hand = new short[Hands * HandW];      // minion slots: 0-6 own, 7-13 enemy
        internal readonly byte[] minN = new byte[Mins], handN = new byte[Hands];
        internal readonly short[] deck = new short[DeckMax], seen = new short[SeenMax], dead = new short[DeadMax],
            glob = new short[GlobMax];
        internal int own, foe, nh, nd, ns, nx, ng;

        private static short Row(int card) => (short)(card > 0 && card < Db.Known ? card : 0);

        // Where the network keeps each named counter of a player (K): its place in the list it was trained with.
        private static readonly int[] counter = new int[K.Max];
        internal static void Places(string[] names)
        {
            for (int k = 0; k < K.n; k++)
            {
                counter[k] = Array.IndexOf(names, K.Name[k]);
                if (counter[k] < 0 || counter[k] >= Counts)
                    throw new InvalidOperationException("The network has no place for the counter " + K.Name[k] + ".");
            }
        }

        private static int Step(int v) => v <= 0 ? -1 : v < 5 ? v - 1 : v < 7 ? 4 : v < 10 ? 5 : v < 15 ? 6 : 7;
        // Where the old eras keep a state of a minion; the others have places of their own.
        private static int Flag(int bit)
        {
            if (bit < 8) return bit;
            switch (1UL << bit)
            {
                case Db.RUSH: return 20;
                case Db.FROZEN: return 8;
                case Db.SILENCED: return 9;
                case Db.IMMUNE: return 16;
                case Db.NOHERO: return 17;
                default: return -1;
            }
        }
        private static readonly int[] flags = Enumerable.Range(0, 40).Select(Flag).ToArray();

        internal void Read(Sim s, int v)
        {
            var me = s.p[v];
            var op = s.p[1 - v];
            bool mine = s.cur == v;
            ns = nx = ng = 0;
            own = me.nb;
            foe = op.nb;
            nh = Math.Min(Hands, me.nh);
            nd = Math.Min(DeckMax - 4, me.nd);
            int ready = 0, threat = 0, taunts = 0;
            for (int side = 0; side < 2; side++)
            {
                int q = side == 0 ? v : 1 - v;
                var x = s.p[q];
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    int slot = side * 7 + i, at = slot * MinW, n = 0, a = m.Minion ? m.Attack : 0, b = N, far = N + WasMinX;
                    void T(ref int count, int value) { if (count < MinW) min[at + count++] = (short)value; }
                    ulong f = (m.fl | m.tfl | m.afl) & ~(Db.LOCATION | Db.DORMANT | Db.WASREBORN | Db.DEAD | Db.SICK);
                    // As in the network's first tables.
                    T(ref n, Row(m.card));
                    T(ref n, b + Math.Min(20, a));
                    b += 21;
                    T(ref n, b + Math.Min(25, Math.Max(0, (int)m.hp)));
                    b += 26;
                    T(ref n, b + side);
                    b += 2;
                    if (q == s.cur && m.Minion && s.CanAttack(q, i))
                    {
                        T(ref n, b);
                        if (s.MinionsOnly(m)) T(ref n, far); else if (side == 0) ready += a * Math.Max(0, s.AttackLimit(m) - m.atkN);
                    }
                    b++;
                    if (m.hp < m.max) T(ref n, b);
                    b++;
                    if (m.tmp > 0) T(ref n, b);
                    b++;
                    if (m.sp > 0) T(ref n, b);
                    b += 3;
                    if ((f & Db.LIFESTEAL) != 0) T(ref n, b);
                    b++;
                    if (m.Rattles) T(ref n, b);
                    b++;
                    f &= ~Db.LIFESTEAL;
                    if ((m.fl & Db.DORMANT) != 0) T(ref n, b + 18);
                    for (ulong g = f; g != 0; g &= g - 1)
                    {
                        int bit = Bits.Lowest(g);
                        if (bit < 40) T(ref n, flags[bit] >= 0 ? b + flags[bit] : far + 19 + bit);
                    }
                    // Today's own.
                    // a location: ready, or how long it recovers
                    if (!m.Minion) T(ref n, far + 1 + Math.Min(2, (int)m.atkN));
                    if ((m.fl & Db.DORMANT) != 0) T(ref n, far + 4 + (m.sleep == 255 ? 4 : Math.Min(3, (int)m.sleep)));
                    if (Db.D[m.card].Data != null || Library.Tiered(m.card))
                    {
                        int d = Library.Tiered(m.card) ? m.d2 : m.d;
                        T(ref n, far + 9 + (d < 0 ? 0 : d < 8 ? d : d < 12 ? 8 : 9));
                    }
                    if (m.e0.code > 0) T(ref n, Row(m.e0.code));
                    if (m.e1.code > 0) T(ref n, Row(m.e1.code));
                    if (m.e2.code > 0) T(ref n, Row(m.e2.code));
                    if (side == 1 && m.Here)
                    {
                        if (!m.Has(Db.FROZEN | Db.CANTATTACK | Db.NOHERO)) threat += a * s.AttackLimit(m);
                        if (m.Has(Db.TAUNT) && !m.Has(Db.STEALTH)) taunts += m.hp;
                    }
                    minN[slot] = (byte)n;
                }
            }
            for (int i = 0; i < nh; i++)
            {
                ref Held h = ref me.h[i];
                var d = Db.D[h.card];
                int at = i * HandW, n = 0, c = s.Cost(v, i), far = N + WasHandX;
                void T(ref int count, int value) { if (count < HandW) hand[at + count++] = (short)value; }
                T(ref n, Row(h.card));
                T(ref n, N + Math.Min(12, c));
                T(ref n, N + 13 + (mine ? c <= me.mana ? 1 : 0 : c <= Math.Min(me.cap, me.crystals + 1) - me.owed ? 3 : 2));
                int plus = h.atk + h.hp;
                if (plus != 0) T(ref n, N + 17 + Bits.Clamp(plus + 3, 0, 14));
                if (h.Is(Held.TEMP)) T(ref n, N + 40);
                if (d.Data != null) T(ref n, far + (h.d < 0 ? 0 : h.d < 8 ? h.d : h.d < 12 ? 8 : 9));
                far += 10;
                if (h.Is(Held.PREPARED)) T(ref n, far);
                if ((h.st & (Held.PREPARING | Held.LOCKED)) != 0) T(ref n, far + 1);
                if (h.Is(Held.PAYHP)) T(ref n, far + 2);
                if (h.Is(Held.GIFTED)) T(ref n, far + 3);
                if (h.Is(Held.FOREIGN)) T(ref n, far + 4);
                far += 5;
                bool edge = i == 0 || i == me.nh - 1;
                if (d.Outcast && edge) T(ref n, far);
                if (d.Half1 != 0 || d.Whole != 0) T(ref n, far + (edge ? 2 : 1));
                far += 3;
                if ((h.fl & Db.LIFESTEAL) != 0) T(ref n, far);
                if ((h.fl & ~Db.LIFESTEAL) != 0) T(ref n, far + 1);
                if (h.e0.code > 0) T(ref n, Row(h.e0.code));
                if (h.e1.code > 0) T(ref n, Row(h.e1.code));
                handN[i] = (byte)n;
            }
            int buffed = 0, cheap = 0, more = me.nd - nd;
            for (int i = 0; i < nd; i++)
            {
                ref Held h = ref me.d[i];
                deck[i] = Row(h.card);
                if (h.atk + h.hp > 0 || h.e0.code > 0) buffed++;
                if (h.mod < 0 || h.fix == 0) cheap++;
            }
            if (buffed > 0) deck[nd++] = (short)(N + (buffed > 5 ? 1 : 0));
            if (cheap > 0) deck[nd++] = (short)(N + WasDeckX + (cheap > 5 ? 1 : 0));
            if (more > 0) deck[nd++] = (short)(N + WasDeckX + 2);
            for (int i = 0; i < op.nseen && ns < SeenMax; i++) seen[ns++] = Row(op.seen[i]);
            for (int i = 0; i < op.nh && ns < SeenMax; i++) if (op.h[i].Is(Held.PUB) && op.h[i].card > 0) seen[ns++] = (short)(N
                + Row(op.h[i].card));
            for (int i = Math.Max(0, me.ndead - 24); i < me.ndead; i++) dead[nx++] = Row(me.dead[i]);
            for (int i = Math.Max(0, op.ndead - 16); i < op.ndead; i++) dead[nx++] = (short)(N + Row(op.dead[i]));
            int o = 2 * N;
            void G(int value, int size)
            {
                if (ng < GlobMax) glob[ng++] = (short)(o + (value < 0 ? 0 : value >= size ? size - 1 : value));
                o += size;
            }
            void B(bool value) { if (value && ng < GlobMax) glob[ng++] = (short)o; o++; }
            void Q(int card, int role) { if (card > 0 && ng < GlobMax) glob[ng++] = (short)(role * N + Row(card)); }
            int Count(int k, Side x) => K.Told(k, x.k[k], x == op);
            int myQuest = 0, theirQuest = 0;
            for (int i = 0; i < me.nx; i++) if (Db.D[me.fx[i].code].Quest) myQuest = 1 + Math.Min(10, (int)me.fx[i].d);
            for (int i = 0; i < op.nx; i++) if (Db.D[op.fx[i].code].Quest) theirQuest = 1
                        + (Db.D[op.fx[i].code].Secretive ? 0 : Math.Min(10, (int)op.fx[i].d));
            // The same facts in the same places as in the network's first tables; what today does not have reads as it does in an old game without it.
            int secrets = 0;
            for (int i = 0; i < op.nx; i++) if (Db.D[op.fx[i].code].Secret) secrets++;
            G(me.hp, 41);
            G(op.hp, 41);
            G(me.armor / 2, 16);
            G(op.armor / 2, 16);
            G(mine ? Math.Min(10, me.mana) : 11, 12);
            G(me.crystals, 11);
            G(op.crystals, 11);
            G(me.nh, 11);
            G(op.nh, 11);
            G(me.nd < 10 ? me.nd : 9 + me.nd / 5, 18);
            G(op.nd < 10 ? op.nd : 9 + op.nd / 5, 18);
            G(me.wCard <= 0 ? 0 : 1 + me.wAtk + me.wTmp + me.waAtk, 10);
            G(me.wCard <= 0 ? 0 : me.wDur, 9);
            G(op.wCard <= 0 ? 0 : 1 + op.wAtk + op.waAtk, 10);
            G(op.wCard <= 0 ? 0 : op.wDur, 9);
            if (mine && s.HeroCanAttack(v)) ready += s.HeroAtk(v);
            if (op.wCard > 0 && (op.fl & Db.FROZEN) == 0) threat += op.wAtk + op.waAtk;
            G(me.hp + me.armor - threat + 6, 32);
            G(op.hp + op.armor + taunts - ready + 4, 32);
            G(Math.Min(19, ready), 20);
            G(Math.Min(24, threat), 25);
            G(secrets, 6);
            G(me.owed, 6);
            G(s.turn / 4, 16);
            G(me.fatigue, 8);
            G(op.fatigue, 8);
            G(0, 14);
            G(0, 14);
            G(myQuest, 12);
            G(theirQuest, 12);
            G(0, 14);
            G(0, 14);
            G(0, 8);
            G(s.npick > 0 && mine ? 2 : 0, 40);
            G(0, 3);
            B(mine);
            B(mine && me.powerUses == 0);
            B(mine && Count(K.Cards, me) > 0);
            o += 3;
            B((me.fl & Db.FROZEN) != 0);
            B((op.fl & Db.FROZEN) != 0);
            B(mine && s.HeroCanAttack(v));
            o++;
            B(((op.fl | op.afl) & Db.IMMUNE) != 0);
            B(s.npick > 0);
            B(me.extraTurns > 0);
            B(op.extraTurns > 0);
            o += 12;
            G(mine ? s.PowerCost(v) : 0, 5);
            G(0, 3);
            G(0, 3);
            G(mine ? Count(K.Spells, me) : 0, 6);
            G(0, 6);
            G(Count(K.Powers, me) / 2, 8);
            G(0, 6);
            G(0, 5);
            G(0, 3);
            G(0, 3);
            G(Count(K.Died, me) + Count(K.Died, op), 6);
            G(mine ? Count(K.Cards, me) : 0, 6);
            Q(me.wCard, 0);
            Q(op.wCard, 1);
            Q(me.power, 0);
            Q(op.power, 1);
            // Today's own facts.
            o = 2 * N + WasGlobX;
            G(mine ? me.mana - 10 : 0, 6);
            G(me.crystals - 10, 5);
            G(op.crystals - 10, 5);
            G(op.owed, 6);
            G((me.maxHp - 20) / 5, 8);
            G((op.maxHp - 20) / 5, 8);
            G(s.SpellPower(v), 6);
            G(me.nbag, 8);
            G(op.nbag, 8);
            G(s.npick > 0 && mine ? 1 + Bits.Clamp(s.pend.stage, 0, 4) : 0, 6);
            B(mine && me.power2 > 0 && me.power2Uses == 0);
            B(((me.fl | me.tfl | me.afl) & Db.IMMUNE) != 0);
            B((op.fl & Db.STEALTH) != 0);
            B(me.cap > 10);
            B(op.cap > 10);
            B(true);      // the last: this is today's game
            Q(me.power2, 0);
            Q(op.power2, 1);
            if (s.npick > 0 && mine) Q(s.pend.card, 0);
            int fxAt = o;
            o += 2 * 10;
            int hidden = 0;
            for (int side = 0; side < 2; side++)
            {
                var x = side == 0 ? me : op;
                int far = 0;
                for (int i = 0; i < x.nx && i < 9; i++)
                {
                    ref Fx f = ref x.fx[i];
                    if (f.code <= 0 || side == 1 && Db.D[f.code].Secret) { hidden++; continue; }
                    Q(f.code, side);
                    if (Db.D[f.code].Data != null && !(side == 1 && Db.D[f.code].Secretive)) far = Math.Max(far, f.d);
                }
                if (far > 0
                            && ng < GlobMax) glob[ng++] = (short)(fxAt + side * 10 + Math.Min(9, far));
            }
            G(hidden, 6);
            if (o > 2 * N + CountAt) throw new InvalidOperationException("the view needs " + (o - 2 * N) + " facts");
            for (int side = 0; side < 2; side++)
            {
                var x = side == 0 ? me : op;
                for (int k = 0; k < K.n && ng < GlobMax; k++) if (counter[k] >= 0 && Step(K.Told(k, x.k[k], side == 1)) is var z
                    && z >= 0) glob[ng++] = (short)(2 * N + CountAt + (2 * counter[k] + side) * 8 + z);
            }
        }

        // ---- moves --------------------------------------------------------------------------------------------------------------------
        internal static void Action(Sim s, int a, short[] to)
        {
            int t = Sim.TargetOf(a), src = Sim.SrcOf(a), v = s.cur, x = N, far = N + WasActX, again = N + ActX, sub = Sim.SubOf(a);
            var me = s.p[v];
            short none = (short)(ActTable - 1);
            to[0] = to[1] = to[2] = to[3] = none;
            to[4] = to[5] = 0;
            void Slot(short[] z, int id)
            {
                for (int q = 0; q < 2; q++)
                {
                    var y = s.p[q];
                    for (int i = 0; i < y.nb; i++) if (y.b[i].id == id)
                    {
                        z[5] = (short)(1 + (q == v ? 0 : 7) + i);
                        return;
                    }
                }
                int h = s.HandSlot(v, id);
                if (h >= 0 && h < Hands) z[4] = (short)(15 + h);
            }
            void Part(short[] z, Def d)
            {
                if (sub == 0) return;
                var half = d.EitherSide ? d : Library.Branch(d, sub);
                z[1] = half != d
                    ? Row(half.id) : (short)(sub <= 2 ? x + sub : far + Math.Min(3, sub - 3));
            }
            switch (Sim.TypeOf(a))
            {
                case Sim.END: to[0] = (short)x; return;
                case Sim.PLAY:
                {
                    var d = Db.D[me.h[src].card];
                    to[0] = Row(d.id);
                    if (src < Hands) to[4] = (short)(15 + src);
                    Part(to, d);
                    if (d.Type == Def.MINION && me.nb > 0)
                    {
                        int pos = Sim.PosOf(a);
                        to[sub == 0 ? 1 : 3] = (short)(pos >= me.nb ? x + 3 : pos == 0 ? x + 4 : x + 5);
                        if (t == Sim.NONE && pos < me.nb) to[5] = (short)(1 + pos);
                    }      // no target: the new right-hand neighbour
                    break;
                }
                case Sim.POWER: to[0] = Row(src == 1 ? me.power2 : me.power); to[1] = (short)(x + 6 + Math.Min(2, sub)); break;
                case Sim.TRADE: to[0] = Row(me.h[src].card); to[1] = (short)(far + 4); if (src < Hands) to[4] = (short)(15 + src); break;
                case Sim.PREPARE: to[0] = Row(me.h[src].card); to[1] = (short)(far + 5); if (src < Hands) to[4] = (short)(15 + src); break;
                case Sim.USE:
                {
                    var d = Db.D[me.b[src].card];
                    to[0] = Row(d.id);
                    to[4] = (short)(1 + src);
                    to[3] = (short)(far + 6);
                    Part(to, d);
                    break;
                }
                case Sim.PICK:
                    to[0] = Row(s.pick[src]); to[1] = (short)(again + Row(s.pend.card));
                        if (s.pickGift[src] > 0) to[2] = (short)(again + Row(s.pickGift[src]));
                    to[3] = (short)(s.pend.stage == Sim.RewindAsk ? far + 7 + Math.Min(1, src) : s.pend.stage <= 0 ? x + 11 : far + 9
                        + Math.Min(4, s.pend.stage - 1)); if (s.pickId[src] > 0) Slot(to, s.pickId[src]); break;
                case Sim.ATTACK:
                    to[0] = (short)(src == Sim.HERO ? x + 40 : x + 41); if (src != Sim.HERO) to[4] = (short)(1 + src);
                    int mine = src == Sim.HERO ? s.HeroAtk(v) : me.b[src].Attack;
                    if ((t & 7) != Sim.HERO)
                    {
                        int hp = src == Sim.HERO ? me.hp + me.armor : me.b[src].hp;
                        ref Min m = ref s.p[t >> 3].b[t & 7];
                        bool kills = (mine >= m.hp || (src == Sim.HERO ? (me.wFl & Db.POISON) != 0 : me.b[src].Has(Db.POISON)))
                            && !m.Has(Db.DIVINE), dies = (m.Attack >= hp || src != Sim.HERO && m.Has(Db.POISON))
                            && !(src != Sim.HERO && me.b[src].Has(Db.DIVINE));
                        to[3] = (short)(x + 42 + (kills ? 1 : 0) + (dies ? 2 : 0));
                    }
                    else to[3] = (short)(mine >= s.p[t >> 3].hp + s.p[t >> 3].armor ? x + 47 : x + 46);
                    break;
            }
            if (t != Sim.NONE)
            {
                if ((t & 7) == Sim.HERO) to[2] = (short)(t >> 3 == v ? x + 48 : x + 49);
                else to[5] = (short)(1 + (t >> 3 == v ? 0 : 7) + (t & 7));
            }
        }
    }
}
