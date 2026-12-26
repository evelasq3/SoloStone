namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;

    /// An enchantment that does something by itself (a gained Deathrattle, a timer, a mark). Plain stats are already in the totals.
    internal struct Ench { public short code; public short n; public int d; }

    /// A slot on the board: a minion, or a location (flag LOCATION: hp is its durability, atkN 1 while it recovers).
    internal struct Min
    {
        public int id, order, d, d2;            // d, d2: the card's own numbers (quest-like counters, a remembered card)
        public ulong fl, tfl, afl;              // keywords and states: lasting, until end of turn, and from auras
        public short card, atk, hp, max, tmp, aAtk, aHp;   // tmp: Attack this turn only; a*: from auras (aHp is included in hp and max)
        public byte atkN, sleep, sp;            // attacks made this turn; turns left asleep; extra Spell Damage
        public Ench e0, e1, e2, e3;
        public readonly bool Has(ulong f) => ((fl | tfl | afl) & f) != 0;
        public readonly bool Text => (fl & (Db.SILENCED | Db.DORMANT)) == 0;
        public readonly int Attack => Math.Max(0, atk + tmp + aAtk);
        public readonly bool Minion => (fl & Db.LOCATION) == 0;
        /// A minion effects can see and touch.
        public readonly bool Here => (fl & (Db.LOCATION | Db.DORMANT | Db.UNTOUCHABLE)) == 0;
        [UnscopedRef] public ref Ench E(int i)
        {
            if (i == 0) return ref e0;
            if (i == 1) return ref e1;
            if (i == 2) return ref e2;
            return ref e3;
        }
        public bool Gain(short code, int d = 0, int n = 0)
        {
            for (int i = 0; i < 4; i++) if (E(i).code == 0) { E(i) = new Ench { code = code, d = d, n = (short)n }; return true; }
            return false;
        }
        public readonly bool With(short code) => e0.code == code || e1.code == code || e2.code == code || e3.code == code;
        public bool Drop(short code)
        {
            for (int i = 0; i < 4; i++) if (E(i).code == code) { for (; i < 3; i++) E(i) = E(i + 1); e3 = default; return true; }
            return false;
        }
        public readonly bool Rattles
        {
            get
            {
                if ((fl & Db.DORMANT) != 0) return false;
                if ((fl & Db.SILENCED) == 0 && Db.D[card].Rattle != null) return true;
                return e0.code != 0 && (Db.D[e0.code].Rattle != null || Db.D[e1.code].Rattle != null || Db.D[e2.code].Rattle != null
                    || Db.D[e3.code].Rattle != null);
            }
        }
    }

    /// A card in a hand or deck.
    internal struct Held
    {
        internal const ushort START = 1, TEMP = 2, PUB = 4, FOREIGN = 8, NEW = 16, PREPARED = 32, PREPARING = 64, COMBINED = 128,
            PAYHP = 256, GIFTED = 512, CANPREPARE = 1024, SWEET = 2048, LOCKED = 4096, KEPT = 8192;
        public int id, d, d2;                   // d, d2: the card's own numbers
        public int born;                        // s.step when it came to the hand
        public ulong fl;                        // keywords gained
        public short card, atk, hp;             // atk, hp: gained
        public sbyte mod, fix, tmod;            // cost = (fix >= 0 ? fix : printed) + mod + tmod; tmod: this turn only
        // START: began in this deck; TEMP: Temporary; PUB: both players know it; FOREIGN: from the other side; NEW: made this game; KEPT: another card in the body of one that began in the deck
        public ushort st;
        public Ench e0, e1, e2;
        public readonly bool Is(ushort f) => (st & f) != 0;
        [UnscopedRef] public ref Ench E(int i) { if (i == 0) return ref e0; if (i == 1) return ref e1; return ref e2; }
        public bool Gain(short code, int d = 0, int n = 0)
        {
            for (int i = 0; i < 3; i++) if (E(i).code == 0) { E(i) = new Ench { code = code, d = d, n = (short)n }; return true; }
            return false;
        }
        public readonly bool With(short code) => e0.code == code || e1.code == code || e2.code == code;
    }

    /// Something that lasts beside the board: a secret, quest, sigil, aura spell or an effect on the player.
    internal struct Fx { public short code, turns; public int id, order, d, d2; }

    /// A short list of entity ids, passed by value.
    internal unsafe struct Ids
    {
        private fixed int v[16];
        public int n;      // no InlineArray: the game's runtime does not have it
        public void Add(int id) { if (n < 16) v[n++] = id; }
        public readonly int this[int i] => v[i];
        public readonly bool Any => n > 0;
        public readonly bool Has(int id) { for (int i = 0; i < n; i++) if (v[i] == id) return true; return false; }
        public void RemoveAt(int i) { for (n--; i < n; i++) v[i] = v[i + 1]; }
        public void Remove(int id) { for (int i = 0; i < n; i++) if (v[i] == id) { RemoveAt(i); return; } }
        public readonly Walk GetEnumerator() => new Walk(this);
        internal struct Walk
        {
            private Ids l;
            private int i;
            public Walk(Ids l)
            {
                this.l = l;
                i = -1;
            }
            public bool MoveNext() => ++i < l.n;
            public readonly int Current => l[i];
        }
    }

    /// Named counters of one player. A new counter is copied, hashed, compared with the engine and shown to the network by itself.
    internal static class K
    {
        internal const int Max = 96;
        internal static int n;
        internal static readonly string[] Name = new string[Max];
        internal static readonly byte[] Reset = new byte[Max];
        internal static readonly Func<SabberStoneCore.Model.Game, SabberStoneCore.Model.Entities.Controller,
            int>[] Read = new Func<SabberStoneCore.Model.Game, SabberStoneCore.Model.Entities.Controller, int>[Max];
        // back to 0: Turn, whenever a turn starts; OwnTurn, when the owner's turn starts; OwnEnd, when the owner's turn ends
        internal const byte Game = 0, Turn = 1, OwnTurn = 2, OwnEnd = 3;
        /// reset: Game (never), Turn (every turn), OwnTurn, OwnEnd. read: the same number from the engine, from public facts only.
        /// Counters that hold an entity's or a card's number: the search and the network only learn whether they are set (entity numbers differ from game to game and tell of hidden cards).
        internal static readonly bool[] Note = new bool[Max];
        internal static int NewNote(string name, byte reset, Func<SabberStoneCore.Model.Game, SabberStoneCore.Model.Entities.Controller,
            int> read)
        {
            int i = New(name, reset, read);
            Note[i] = true;
            return i;
        }
        /// Veiled: an enemy's number that depends on a choice made in secret (Library.Guess fills it in every guessed world).
        internal static readonly bool[] Veiled = new bool[Max];
        internal static int Told(int k, int value, bool foe) => foe && Veiled[k] ? 0 : Note[k] && value != 0 ? 1 : value;
        internal static int New(string name, byte reset, Func<SabberStoneCore.Model.Game, SabberStoneCore.Model.Entities.Controller,
            int> read)
        {
            if (n == Max) throw new InvalidOperationException("too many counters");
            Name[n] = name;
            Reset[n] = reset;
            Read[n] = read;
            return n++;
        }

        // The core's own.
        internal static readonly int
            Cards = New("cards this turn", Turn, (g, c) => c == g.CurrentPlayer ? c.NumCardsPlayedThisTurn : 0),
            Minions = New("minions this turn", Turn, (g, c) => c == g.CurrentPlayer ? c.NumMinionsPlayedThisTurn : 0),
            Spells = New("spells this turn", Turn, (g, c) => c == g.CurrentPlayer
            ? Bridge.CountTurn(c, SabberStoneCore.Enums.CardType.SPELL) : 0),
            SpellsGame = New("spells this game", Game, (g, c) => c.NumSpellsPlayedThisGame),
            Died = New("friendly deaths this turn", Turn, (g, c) => c.NumFriendlyMinionsThatDiedThisTurn),
            Drawn = New("drawn this turn", Turn, (g, c) => c.NumCardsDrawnThisTurn),
            Hurt = New("hero damage this turn", OwnEnd, (g, c) => c.Hero.DamageTakenThisTurn),
            Healed = New("hero healing this turn", Turn, (g, c) => c.AmountHeroHealedThisTurn),
            Discards = New("discards this game", Game, (g, c) => c.NumDiscardedThisGame),
            Herald = New("heralds", Game, (g, c) => SabberStoneCore.Actions.HeraldRules.Count(c)),
            Imbue = New("imbues", Game, (g, c) => SabberStoneCore.Actions.ImbueRules.Count(c)),
            Corpses = New("corpses", Game, (g, c) => SabberStoneCore.Actions.CorpseRules.Available(c)),
            HeraldClass = New("herald class", Game, (g, c) => c[SabberStoneCore.Actions.HeraldRules.Profile]),
            Attacks = New("minion attacks this turn", Turn, (g, c) => c == g.CurrentPlayer ? c.NumFriendlyMinionsThatAttackedThisTurn : 0),
            Spent = New("mana spent this turn", Turn, (g, c) => c != g.CurrentPlayer ? 0 : g.HistoryFacts.Query.Payments()
            .Where(q => q.Turn == g.Turn && q.ControllerId == c.Id).Sum(q => q.Mana)),
            Powers = New("hero powers this game", Game, (g, c) => c.NumTimesHeroPowerUsedThisGame),
            PowersTurn = New("hero powers this turn", Turn, (g, c) => c == g.CurrentPlayer ? c.HeroPowerActivationsThisTurn : 0),
            Fel = New("fel spells this game", Game, (g, c) => g.HistoryFacts.Query.Casts()
            .Count(f => f.ControllerId == c.Id && f.SpellSchool == Db.FEL
            && f.Outcome == SabberStoneCore.Model.HistoryCastOutcome.Completed
            && (f.CasterKind == SabberStoneCore.Model.HistoryCastKind.Player
            || f.CasterKind == SabberStoneCore.Model.HistoryCastKind.Repeat))),
            Foreign = New("plays that did not start in the deck", Game, (g, c) => g.HistoryFacts.Query.Plays()
            .Count(f => f.ControllerId == c.Id && f.OriginKnown && !f.StartedInDeck)),
            Overloads = New("overload this game", Game, (g, c) => c.OverloadThisGame);
    }

    /// One player.
    internal sealed class Side
    {
        internal const int TENCOSTS = 128, HandMax = 10, DeckMax = 70, FxMax = 14, Hist = 90;
        public int hp = 30, maxHp = 30, armor, tmp, aAtk, atkN, mana, crystals, cap = 10, owed, locked, fatigue, extraTurns;
        public ulong fl, tfl, afl;
        public short wCard, wAtk, wDur, wTmp, waAtk;
        public ulong wFl, wtFl;
        public int wId, wOrder, wd, wd2;
        public Ench w0, w1;
        public short power;
        public int powerUses, powerOrder, pd, pd2;
        public short power2;
        public int power2Uses,
            p2d;     // uses this turn; pd: the Hero Power's own numbers
        public byte cls, groups;
        public int spellPower;     // spellPower: on the hero itself
        public int nb, nh, nd, nx;
        public readonly Min[] b = new Min[7];
        public readonly Held[] h = new Held[HandMax + 1];
        public readonly Held[] d = new Held[DeckMax];
        public readonly Fx[] fx = new Fx[FxMax];
        public readonly int[] k = new int[K.Max];
        /// Cards that wait somewhere else (Irida's Void, Godfrey's overdrawn cards); bagOf says whose they are.
        public int nbag;
        public readonly Held[] bag = new Held[DeckMax];
        public readonly short[] bagOf = new short[DeckMax];
        // What happened, oldest first. turnAt/lastAt/deadAt/deadLast: where this (own) turn's and the previous own turn's entries begin.
        public int nplay, ndead, nseen, turnAt, lastAt, deadAt;
        public readonly short[] play = new short[Hist], dead = new short[Hist],
            seen = new short[40];
        public readonly byte[] deadTier = new byte[Hist];
        internal void CopyFrom(Side o)
        {
            hp = o.hp;
            maxHp = o.maxHp;
            armor = o.armor;
            tmp = o.tmp;
            aAtk = o.aAtk;
            atkN = o.atkN;
            mana = o.mana;
            crystals = o.crystals;
            cap = o.cap;
            owed = o.owed;
            locked = o.locked;
            fatigue = o.fatigue;
            extraTurns = o.extraTurns;
            fl = o.fl;
            tfl = o.tfl;
            afl = o.afl;
            wCard = o.wCard;
            wAtk = o.wAtk;
            wDur = o.wDur;
            wTmp = o.wTmp;
            waAtk = o.waAtk;
            wFl = o.wFl;
            wtFl = o.wtFl;
            wId = o.wId;
            wOrder = o.wOrder;
            wd = o.wd;
            wd2 = o.wd2;
            w0 = o.w0;
            w1 = o.w1;
            power = o.power;
            powerUses = o.powerUses;
            powerOrder = o.powerOrder;
            pd = o.pd;
            pd2 = o.pd2;
            power2 = o.power2;
            power2Uses = o.power2Uses;
            p2d = o.p2d;
            cls = o.cls;
            groups = o.groups;
            spellPower = o.spellPower;
            nb = o.nb;
            nh = o.nh;
            nd = o.nd;
            nx = o.nx;
            Array.Copy(o.b, b, nb);
            Array.Copy(o.h, h, nh);
            Array.Copy(o.d, d, nd);
            Array.Copy(o.fx, fx, nx);
            Array.Copy(o.k, k, K.n);
            nbag = o.nbag;
            Array.Copy(o.bag, bag, nbag);
            Array.Copy(o.bagOf, bagOf, nbag);
            nplay = o.nplay;
            ndead = o.ndead;
            nseen = o.nseen;
            turnAt = o.turnAt;
            lastAt = o.lastAt;
            deadAt = o.deadAt;
            Array.Copy(o.play, play, nplay);
            Array.Copy(o.dead, dead, ndead);
            Array.Copy(o.deadTier, deadTier, ndead);
            Array.Copy(o.seen, seen, nseen);
        }
        public void See(short card) { if (nseen < seen.Length) seen[nseen++] = card; }
    }
}

#if !NET7_0_OR_GREATER
namespace System.Diagnostics.CodeAnalysis
{
    /// Only the compiler reads this: a struct's method may return a reference into the struct. .NET Framework does not bring it.
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Parameter)]
    internal sealed class UnscopedRefAttribute : Attribute { }
}
#endif
