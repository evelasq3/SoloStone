namespace SoloStone.StandardAi
{
    using System;
    using SabberStoneCore.Model;

    /// What is left to do of an action while a question is open or a Battlecry repeats.
    internal struct Rest
    {
        internal const byte Run = 0, Minion = 1, Spell = 2, Other = 3, Power = 4, Location = 5, Titan = 6;
        public byte kind;
        public Ctx x;
        public Evt e;
        public Do f;
    }

    /// Triggers, auras, deaths, combat and questions.
    internal sealed partial class Sim
    {
        // ---- triggers ---------------------------------------------------------------------------------------------------
        private struct Ear { public Host host; public int side, id, order; public short card; public byte index; }
        private Ear[] ears = new Ear[256];
        private int lsp;
        private int depth;
        // What happened since the position was copied. Two cards that set each other off without end must not hold up the game:
        // the search drops such a line. An ordinary one stays far below.
        private const int MostWork = 20000;
        internal int work;
        private void Work() { if (++work > MostWork) throw new InvalidOperationException("this goes on without end"); }
        /// Tells everyone who listens, in order of play.
        internal void Fire(in Evt e)
        {
            if (winner >= 0) return;
            Work();
            ulong mask = 1UL << (int)e.ev;
            if ((Db.RuleMask & mask) != 0)
                foreach (var (ev, rule) in Db.Rules) if (ev == e.ev) rule(this, new Ctx { side = e.side, auto = true }, e);
            if (depth > 40) return;
            int from = lsp;
            if (ears.Length - lsp < 120) Array.Resize(ref ears, ears.Length * 2);
            for (int s = 0; s < 2; s++)
            {
                var x = p[s];
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    var d = Db.D[m.card];
                    bool asleep = (m.fl & Db.DORMANT) != 0;
                    if ((d.onMask & mask) != 0 && (m.fl & Db.SILENCED) == 0 && (!asleep || d.ActiveAlways))
                        ears[lsp++] = new Ear { host = Host.Min, side = s, id = m.id, order = m.order, card = m.card };
                    if (m.e0.code != 0) for (int k = 0; k < 4; k++)
                    {
                        short c = m.E(k).code;
                        if (c != 0 && (Db.D[c].onMask & mask) != 0 && (!asleep || Db.D[c].ActiveAlways))
                            ears[lsp++] = new Ear { host = Host.Ench, side = s, id = m.id, order = m.order, card = c, index = (byte)k };
                    }
                }
                if (x.wCard > 0)
                {
                    if ((Db.D[x.wCard].onMask & mask) != 0)
                        ears[lsp++] = new Ear { host = Host.Weapon, side = s, id = x.wId, order = x.wOrder, card = x.wCard };
                    if (x.w0.code != 0 && (Db.D[x.w0.code].onMask & mask) != 0)
                        ears[lsp++] = new Ear { host = Host.WeaponEnch, side = s, id = x.wId, order = x.wOrder, card = x.w0.code };
                    if (x.w1.code != 0 && (Db.D[x.w1.code].onMask & mask) != 0)
                        ears[lsp++] = new Ear { host = Host.WeaponEnch, side = s, id = x.wId, order = x.wOrder, card = x.w1.code,
                            index = 1 };
                }
                for (int i = 0; i < x.nx; i++)
                {
                    var d = Db.D[x.fx[i].code];
                    if ((d.onMask & mask) != 0 && !(d.Secret && cur == s))
                        ears[lsp++] = new Ear { host = Host.Fx, side = s, id = x.fx[i].id, order = x.fx[i].order, card = x.fx[i].code };
                }
                if (x.power > 0 && (Db.D[x.power].onMask & mask) != 0)
                    ears[lsp++] = new Ear { host = Host.Power, side = s, id = Hero(s), order = x.powerOrder, card = x.power };
                for (int i = 0; i < x.nh; i++)
                {
                    short c = x.h[i].card;
                    if (c <= 0) continue;
                    if ((Db.D[c].handMask & mask) != 0) ears[lsp++] = new Ear { host = Host.Hand, side = s, id = x.h[i].id, order = 1 << 20
                        | i, card = c };
                    if (x.h[i].e0.code != 0) for (int k = 0; k < 3; k++)
                    {
                        short q = x.h[i].E(k).code;
                        if (q != 0 && (Db.D[q].handMask & mask) != 0) ears[lsp++] = new Ear { host = Host.HandEnch, side = s,
                            id = x.h[i].id, order = 1 << 20 | i, card = q, index = (byte)k };
                    }
                }
                if ((Library.DeckMask & mask) != 0) for (int i = 0; i < x.nd && lsp < ears.Length - 40; i++) if (x.d[i].card > 0
                    && (Db.D[x.d[i].card].deckMask & mask) != 0) ears[lsp++] = new Ear { host = Host.Deck, side = s, id = x.d[i].id,
                    order = 1 << 21 | i, card = x.d[i].card };
            }
            int n = lsp - from;
            if (n == 0) return;
            for (int i = from + 1; i < lsp; i++)
            {
                var t = ears[i];
                int j = i - 1;
                while (j >= from && ears[j].order > t.order) { ears[j + 1] = ears[j]; j--; }
                ears[j + 1] = t;
            }
            depth++;
            for (int i = from; i < from + n && winner < 0; i++)
            {
                var a = ears[i];
                var x = p[a.side];
                var c = new Ctx { side = a.side, id = a.id, card = a.card, index = a.index,
                    host = a.host, auto = true };
                var d = Db.D[a.card];
                Hook f = d.on[(int)e.ev];
                switch (a.host)
                {
                    case Host.Min: case Host.Ench:
                    {
                        if (!Find(a.id, out c.side, out c.pos)) continue;
                        ref Min m = ref p[c.side].b[c.pos];
                        if (a.host == Host.Min ? m.card != a.card || (m.fl & Db.SILENCED) != 0 : m.E(a.index).code != a.card) continue;
                        break;
                    }
                    case Host.Weapon: case Host.WeaponEnch: if (x.wId != a.id || x.wCard <= 0) continue; break;
                    case Host.Fx:
                    {
                        bool there = false;
                        for (int k = 0; k < x.nx; k++) there |= x.fx[k].id == a.id;
                        if (!there) continue;
                        break;
                    }
                    case Host.Hand: case Host.HandEnch:
                    {
                        int k = HandSlot(a.side, a.id);
                        if (k < 0) continue;
                        c.pos = k;
                        c.held = x.h[k];
                        f = d.inHand[(int)e.ev];
                        break;
                    }
                    case Host.Deck:
                    {
                        bool there = false;
                        for (int k = 0; k < x.nd && !there; k++) if (x.d[k].id == a.id)
                        {
                            there = true;
                            c.pos = k;
                            c.held = x.d[k];
                        }
                        if (!there) continue;
                        f = d.inDeck[(int)e.ev];
                        break;
                    }
                    case Host.Power: if (x.power != a.card) continue; break;
                }
                f(this, c, e);
                if (e.ev == Ev.TurnEnd && a.side == e.side && winner < 0 && a.host != Host.Hand && a.host != Host.HandEnch
                    && a.host != Host.Deck)
                {
                    bool twice = Library.Again(this, a.side);
                    if (!twice && a.host == Host.Min) foreach (var g in Library.TwiceMinions) twice |= g(this, a.side);
                    if (!twice) continue;
                    Settle();
                    if (winner < 0 && (a.host == Host.Fx ? HasFxId(a.side, a.id) : a.host != Host.Min && a.host != Host.Ench
                        || On(a.id) && (M(a.id).fl & Db.DEAD) == 0 && M(a.id).hp > 0)) f(this, c, e);
                }
            }
            depth--;
            lsp = from;
        }
        /// A secret shows itself: off the board, counted.
        internal void Reveal(Ctx x) { EndFx(x); p[x.side].See(x.card); }

        // ---- auras ------------------------------------------------------------------------------------------------------
        private readonly short[] was = new short[14];
        /// Recomputes everything that auras give.
        internal void Refresh()
        {
            bool any = false;
            for (int s = 0; s < 2 && !any; s++)
            {
                var x = p[s];
                for (int i = 0; i < x.nb && !any; i++)
                {
                    any = Db.D[x.b[i].card].Aura != null || x.b[i].aAtk != 0 || x.b[i].aHp != 0
                        || x.b[i].afl != 0;
                    if (!any && x.b[i].e0.code != 0) for (int k = 0; k < 4; k++)
                        any |= Db.D[x.b[i].E(k).code].Aura != null;
                }
                any |= x.aAtk != 0 || x.afl != 0 || x.waAtk != 0 || x.wCard > 0
                    && Db.D[x.wCard].Aura != null || x.power > 0 && Db.D[x.power].Aura != null;
                for (int i = 0; i < x.nx && !any; i++) any = Db.D[x.fx[i].code].Aura != null;
            }
            if (!any) return;
            for (int s = 0; s < 2; s++)
            {
                var x = p[s];
                x.aAtk = 0;
                x.afl = 0;
                x.waAtk = 0;
                for (int i = 0; i < x.nb; i++) { was[s * 7 + i] = x.b[i].aHp; x.b[i].aAtk = x.b[i].aHp = 0; x.b[i].afl = 0; }
            }
            for (int s = 0; s < 2; s++)
            {
                var x = p[s];
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    if ((m.fl & (Db.DORMANT | Db.DEAD)) != 0 && (m.fl & Db.DORMANT) != 0) continue;
                    var c = new Ctx { side = s, id = m.id, card = m.card, pos = i, host = Host.Min, auto = true };
                    if ((m.fl & Db.SILENCED) == 0) Db.D[m.card].Aura?.Invoke(this, c);
                    if (m.e0.code != 0) for (int k = 0; k < 4; k++) if (Db.D[m.E(k).code].Aura is { } f)
                    {
                        c.card = m.E(k).code;
                        c.index = (byte)k;
                        c.host = Host.Ench;
                        f(this, c);
                    }
                }
                if (x.wCard > 0) Db.D[x.wCard].Aura?.Invoke(this,
                    new Ctx { side = s, id = x.wId, card = x.wCard, host = Host.Weapon, auto = true });
                if (x.power > 0) Db.D[x.power].Aura?.Invoke(this,
                    new Ctx { side = s, id = Hero(s), card = x.power, host = Host.Power, auto = true });
                for (int i = 0; i < x.nx; i++) Db.D[x.fx[i].code].Aura?.Invoke(this,
                    new Ctx { side = s, id = x.fx[i].id, card = x.fx[i].code, pos = i, host = Host.Fx, auto = true });
            }
            for (int s = 0; s < 2; s++)
            {
                var x = p[s];
                for (int i = 0; i < x.nb; i++)
                {
                    ref Min m = ref x.b[i];
                    int more = m.aHp - was[s * 7 + i];
                    if (more == 0) continue;
                    m.max += (short)more;
                    if (more > 0) m.hp += (short)more; else m.hp = Math.Min(m.hp, m.max);
                }
            }
        }
        /// For aura code only: what an aura gives this minion or hero right now.
        internal void Lend(int id, int atk, int hp = 0, ulong keys = 0)
        {
            if (id < 0) { p[-1 - id].aAtk += atk; p[-1 - id].afl |= keys; return; }
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            m.aAtk += (short)atk;
            m.aHp += (short)hp;
            m.afl |= keys;
        }

        // ---- deaths -----------------------------------------------------------------------------------------------------
        internal bool hold;         // while true nobody is buried: for texts that let several attacks happen in one go
        internal Min corpse;        // the minion whose death is being told
        private struct Gone { public Min m; public int side, slot; }
        /// Buries the dead until nobody dies: called by the core after every step; a card calls it only where the engine does in the middle of its text.
        internal void Settle()
        {
            if (hold) return;
            for (int round = 0; round < 60; round++)
            {
                if (CheckHeroes()) return;
                Work();
                Refresh();
                int n = 0;
                Gone[] dead = null;
                for (int s = 0; s < 2; s++)
                {
                    var x = p[s];
                    if (x.wCard > 0 && x.wDur <= 0) { BreakWeapon(s); n = -1; break; }
                    for (int i = 0; i < x.nb; i++) if (x.b[i].hp <= 0 && (x.b[i].fl & Db.DORMANT) == 0
                        || (x.b[i].fl & Db.DEAD) != 0) { dead ??= new Gone[14]; dead[n++] = new Gone { m = x.b[i], side = s, slot = i }; }
                }
                if (n < 0) continue;
                if (n == 0) return;
                Array.Sort(dead, 0, n, byOrder);
                for (int k = 0; k < n; k++)
                {
                    var g = dead[k];
                    var x = p[g.side];
                    int i = 0;
                    while (i < x.nb && x.b[i].id != g.m.id) i++;
                    if (i < x.nb) RemoveAt(g.side, i);
                    if (!g.m.Minion) continue;
                    x.k[K.Died]++;
                    if (x.ndead < Side.Hist)
                    {
                        x.deadTier[x.ndead] = (byte)(Library.IsSoldier(g.m.card) ? g.m.d2 : 0);
                        x.dead[x.ndead++] = g.m.card;
                    }
                    GainCorpses(g.side, Library.NoCorpse(g.m.card) ? 0 : 1);
                }
                Refresh();
                for (int k = 0; k < n && winner < 0; k++)
                {
                    var g = dead[k];
                    corpse = g.m;
                    if (g.m.Minion) Fire(new Evt { ev = Ev.Death, side = g.side, who = g.m.id, card = g.m.card, n = g.slot });
                    corpse = g.m;
                    Rattle(g.m, g.side, g.slot, true);
                }
                for (int k = 0; k < n && winner < 0; k++)
                {
                    var g = dead[k];
                    if (!g.m.Minion || (g.m.fl & Db.REBORN) == 0 || (g.m.fl & Db.WASREBORN) != 0
                        || p[g.side].nb >= 7) continue;
                    var m = Body(g.m.card, new Held { card = g.m.card, fix = -1 });
                    // The Persisting Horror gift: back as it was, at full Health.
                    if (g.m.With(C.EDR_100t9e) || g.m.With(C.CAP_800e) || g.m.card == C.CAP_800 && (g.m.fl & Db.SILENCED) == 0)
                    {
                        m = g.m;
                        m.hp = m.max = (short)(m.max - m.aHp);
                        m.aHp = m.aAtk = m.tmp = 0;
                        m.afl = m.tfl = 0;
                        m.fl = m.fl & ~(Db.DEAD | Db.FROZEN | Db.REBORN | Db.USED) | Db.WASREBORN;
                        m.fl |= Db.D[m.card].Keys & (Db.DIVINE | Db.STEALTH);
                        m.Drop(C.EDR_100t9e);
                        rising = true;
                        Put(g.side, m, Math.Min(g.slot, p[g.side].nb));
                        rising = false;
                        continue;
                    }
                    if (Library.IsSoldier(g.m.card) && g.m.d2 > 0) Scale(ref m, g.m.d2);
                    m.hp = 1;
                    m.fl = m.fl & ~Db.REBORN | Db.WASREBORN;
                    rising = true;
                    Put(g.side, m, Math.Min(g.slot, p[g.side].nb));
                    rising = false;
                }
            }
        }
        internal int together;      // 1: the different cards that now go into the deck are one shuffle (back to 0 after them)
        internal bool extra;        // a stat gain that must not cause itself again
        internal bool rising;       // the minion being summoned comes back by Reborn
        private static readonly System.Collections.Generic.IComparer<Gone> byOrder = System.Collections.Generic.Comparer<Gone>.Create((a,
            b) => a.m.order.CompareTo(b.m.order));
        /// Runs a minion's Deathrattles: its own text and gained ones. dead: it really died (else: triggered while it stands).
        internal void Rattle(Min m, int side, int slot, bool dead)
        {
            if ((m.fl & Db.DORMANT) != 0) return;
            var c = new Ctx { side = side, id = m.id, card = m.card, pos = slot, n = m.d, m = m.d2, host = Host.Min, auto = true,
                dead = dead };
            int times = Library.RattleTimes(this, side);
            for (int t = 0; t < times; t++)
            {
                if ((m.fl & Db.SILENCED) == 0) Db.D[m.card].Rattle?.Invoke(this, c);
                if (m.e0.code != 0) for (int k = 0; k < 4 && winner < 0; k++)
                {
                    var e = m.E(k);
                    if (e.code != 0 && Db.D[e.code].Rattle is { } f)
                    {
                        var q = c;
                        q.card = e.code;
                        q.n = e.d;
                        q.m = e.n;
                        q.index = (byte)k;
                        q.host = Host.Ench;
                        f(this, q);
                    }
                }
            }
        }
        /// "Trigger a minion's Deathrattle".
        internal void TriggerRattle(int id) { if (Find(id, out int s, out int i)) Rattle(p[s].b[i], s, i, false); }
        private bool CheckHeroes()
        {
            if (winner >= 0) return true;
            for (int s = 0; s < 2; s++) if (p[s].hp <= 0 && Library.Saved != null) Library.Saved(this, s);
            bool a = p[0].hp <= 0, b = p[1].hp <= 0;
            if (!a && !b) return false;
            winner = a && b ? 2 : a ? 1 : 0;
            npick = nrest = 0;
            return true;
        }

        // ---- combat -----------------------------------------------------------------------------------------------------
        internal int defender;      // an Attack trigger may redirect the attack; 0 cancels it
        internal void Fight(int who, int target, bool counts)
        {
            int me = SideOf(who);
            if (me < 0) return;
            var x = p[me];
            if (who < 0) x.fl &= ~Db.STEALTH;
            defender = target;
            Fire(new Evt { ev = Ev.Attack, side = me, who = who, other = target, card = who < 0 ? (short)0 : M(who).card });
            target = defender;
            int foe = SideOf(target);
            if (winner >= 0) return;
            bool Falls(int id) => id < 0 ? p[-1 - id].hp <= 0
                : (M(id).fl & Db.DEAD) != 0;
            if (target == 0 || foe < 0 || SideOf(who) < 0 || Falls(who) || Falls(target)) { Settle(); return; }
            if (counts) { if (who < 0) x.atkN++; else M(who).atkN++; }
            int hit = AtkOf(who), back = target < 0 ? 0 : AtkOf(target);
            if (target < 0) back = HeroAtk(foe);
            var c = Fighter(who, me);
            var d = Fighter(target, foe);
            int dealt = Land(c, SourceKeys(c), target, hit, true);
            Leech();
            if (dealt > 0 && who > 0 && M(who).Has(Db.FREEZES)) Freeze(target);
            if (back > 0 && (who > 0 ? !M(who).Has(Db.ATTACKIMMUNE) : ((x.fl | x.tfl | x.afl) & Db.ATTACKIMMUNE) == 0))
            {
                int got = Land(d,
                    SourceKeys(d), who, back, true);
                if (got > 0 && target > 0 && M(target).Has(Db.FREEZES)) Freeze(who);
            }
            Library.Cleave?.Invoke(this, c, target, hit);
            Flush();
            if (who > 0 && On(who)) { ref Min m = ref M(who); m.fl &= ~Db.STEALTH; m.tfl &= ~Db.STEALTH; }
            if (who < 0 && x.wCard > 0 && ((x.wFl | x.wtFl) & Db.IMMUNE) == 0) x.wDur--;
            if (who > 0 && me == cur) x.k[K.Attacks]++;
            Fire(new Evt { ev = Ev.AfterAttack, side = me, who = who, other = target, n = dealt, card = who < 0 ? (short)0
                : M(who).card });
            Settle();
        }
        private Ctx Fighter(int id, int side)
        {
            if (id > 0) return new Ctx { side = side, id = id, card = M(id).card, host = Host.Min,
            auto = true, pos = SlotOf(id) };
            var x = p[side];
            bool blade = x.wCard > 0 && side == cur;
            return new Ctx { side = side, id = id, card = blade ? x.wCard : (short)0, host = blade ? Host.Weapon : Host.Hero,
                auto = true };
        }

        // ---- questions --------------------------------------------------------------------------------------------------
        internal const int MaxPick = 12;
        internal int npick;
        internal readonly short[] pick = new short[MaxPick], pickGift = new short[MaxPick];
        internal readonly int[] pickId = new int[MaxPick];
        internal Ctx pend;
        internal int offered;      // how many there were, for the card that takes the answer
        internal int nrest;
        private readonly Rest[] rest = new Rest[8];
        private void Push(Rest r) { if (nrest < rest.Length) rest[nrest++] = r; }
        /// Runs `f` once the open question (if any) is answered and its card is done.
        internal void Then(Ctx x, Do f) { if (npick == 0) f(this, x); else Push(new Rest { kind = Rest.Run, x = x, f = f }); }

        /// Discover: up to three different cards from the pool. The answer goes to the card's OnPick (s.pick[i] is the card), or to the hand when it has none.
        /// Where no player can answer, a random one is taken at once. gifts: each offer carries a Dark Gift. counts: false for a choice that is no Discover for quests and the like.
        internal bool Discover(Ctx x, short[] pool, int stage = 0, bool gifts = false, int count = 3, bool counts = true)
        {
            x.stage = stage;
            if (pool.Length == 0) return false;
            npick = 0;
            int tries = 0;
            if (nhint > 0) for (int i = 0; i < nhint && npick < count; i++) if (Array.IndexOf(pool, hint[i]) >= 0
                && Array.IndexOf(pick, hint[i], 0, npick) < 0) Offer(hint[i]);
            while (npick < Math.Min(count, pool.Length) && tries++ < 200)
            {
                short c = pool[Roll(pool.Length)];
                if (Array.IndexOf(pick, c, 0, npick) < 0) Offer(c);
            }
            if (gifts) Gifts.Deal(this, x);
            asks = counts;
            return Asked(x);
        }
        /// Offers exactly these cards.
        internal bool Ask(Ctx x, int stage, params short[] cards)
        {
            x.stage = stage;
            npick = 0;
            foreach (short c in cards) if (npick < MaxPick) Offer(c);
            asks = false;
            return Asked(x);
        }
        /// Offers things that exist: hand cards or minions, by id (s.pickId[i]).
        internal bool AskIds(Ctx x, int stage, Ids l)
        {
            x.stage = stage;
            npick = 0;
            foreach (int id in l)
            {
                if (npick >= MaxPick) break;
                short c = On(id) ? M(id).card : HandSlot(x.side, id) >= 0
                    ? H(x.side, id).card : H(1 - x.side, id).card;
                Offer(c);
                pickId[npick - 1] = id;
            }
            asks = false;
            return Asked(x);
        }
        /// Discover among the cards of this player's own deck (up to three different ones). s.pickId[i] is the deck card: s.TakeId(side, id) draws it, s.Dk(side, id) is the card itself.
        internal bool DiscoverDeck(Ctx x, Func<Held, bool> fits, int stage = 0, bool gifts = false, int count = 3)
        {
            x.stage = stage;
            npick = 0;
            var q = p[x.side];
            var kinds = new short[Side.DeckMax];
            int n = 0;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && fits(q.d[i]))
            {
                short c = q.d[i].card;
                bool had = false;
                for (int k = 0; k < n; k++) had |= kinds[k] == c;
                if (!had) kinds[n++] = c;
            }
            if (nhint > 0) for (int h = 0; h < nhint && npick < count; h++) for (int k = 0; k < n; k++)
                if (kinds[k] == hint[h]) { Offer(kinds[k]); kinds[k] = kinds[--n]; }
            while (n > 0 && npick < count) { int k = Roll(n); Offer(kinds[k]); kinds[k] = kinds[--n]; }
            for (int o = 0; o < npick; o++)
            {
                int k = 0;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card == pick[o] && fits(q.d[i]) && Roll(++k) == 0) pickId[o] = q.d[i].id;
            }
            if (gifts) Gifts.Deal(this, x);
            asks = true;
            return Asked(x);
        }
        internal void Offer(short card, int id = 0, short gift = 0)
        {
            pick[npick] = card;
            pickId[npick] = id;
            pickGift[npick] = gift;
            npick++;
        }
        private bool Asked(Ctx x)
        {
            if (npick == 0) return false;
            pend = x;
            if (!x.auto) return true;
            if (asks) Fire(new Evt { ev = Ev.Discover, side = x.side, srcCard = x.card, card = 0 });
            var (a, b, c) = ((short[])pick.Clone(), (int[])pickId.Clone(), (short[])pickGift.Clone());
            int i = Roll(npick), n = npick;
            offered = n;
            npick = 0;
            Array.Copy(a, pick, n);
            Array.Copy(b, pickId, n);
            Array.Copy(c, pickGift, n);
            Choose(x, i);
            return true;
        }
        private void Choose(Ctx x, int i) { var d = Db.D[x.card]; if (d.Pick != null) d.Pick(this, x, i); else Take(x, i); }
        /// The usual answer: the chosen card (with its gift) goes to the hand.
        internal int Take(Ctx x, int i, int mod = 0)
        {
            var h = Fresh(pick[i]);
            h.mod = (sbyte)mod;
            if (pickGift[i] != 0) Gifts.Give(this, x.side, ref h, pickGift[i], true);
            return ToHand(x.side, h);
        }
        private bool asks;      // the open question is a Discover
        private void Answer(int i)
        {
            var x = pend;
            offered = npick;
            npick = 0;
            if (asks) Fire(new Evt { ev = Ev.Discover, side = x.side, card = pick[i], srcCard = x.card, other = pickId[i] });
            Choose(x, i);
        }

        private void Drain()
        {
            while (npick == 0 && nrest > 0 && winner < 0)
            {
                var r = rest[--nrest];
                switch (r.kind)
                {
                    case Rest.Run: r.f(this, r.x); break;
                    case Rest.Minion:
                    {
                        Settle();
                        if (winner >= 0) break;
                        r.e.ev = Ev.AfterMinion;
                        Fire(r.e);
                        r.e.ev = Ev.AfterPlay;
                        Fire(r.e);
                        if (On(r.e.who)) Fire(new Evt { ev = Ev.AfterSummon, side = r.x.side, who = r.e.who, card = r.e.card });
                        Settle();
                        break;
                    }
                    case Rest.Spell: p[r.x.side].k[K.SpellsGame]++; Settle(); if (winner >= 0) break; r.e.ev = Ev.AfterCast; Fire(r.e);
                    r.e.ev = Ev.AfterPlay; Fire(r.e); Settle(); break;
                    case Rest.Other: Settle(); if (winner >= 0) break; r.e.ev = Ev.AfterPlay; Fire(r.e); Settle(); break;
                    case Rest.Power: Settle(); Fire(r.e); Settle(); break;
                    case Rest.Location:
                    {
                        if (Find(r.x.id, out int s, out int i))
                        {
                            ref Min m = ref p[s].b[i];
                            if (m.hp > 0) m.hp--;
                            m.atkN = 2;
                            if (m.hp <= 0) m.fl |= Db.DEAD;
                        }
                        Settle();
                        Fire(new Evt { ev = Ev.Location, side = r.x.side, who = r.x.id, card = r.x.card, other = r.x.target });
                        Settle();
                        break;
                    }
                    case Rest.Titan: Settle(); break;
                }
            }
            if (winner >= 0) { npick = nrest = 0; return; }
            if (npick == 0)
            {
                for (int s = 0; s < 2; s++) while (p[s].nh < Side.HandMax && Bagged(s, 0) is var due && due >= 0) ToHand(s,
                    Unbag(s, due));
                foreach (var f in Library.Quiet) f(this);
                Refresh();
            }
            if (npick == 0 && back != null) OfferRewind();
        }
    }
}
