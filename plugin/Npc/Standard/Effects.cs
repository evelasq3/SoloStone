namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;

    /// What cards do. These are the words the card files are written in.
    internal sealed partial class Sim
    {
        // ---- damage and healing -----------------------------------------------------------------------------------------
        /// Extra combat damage in the same wave as the attack (for Library.Cleave).
        internal void Splash(Ctx x, int who, int n) => Land(x, SourceKeys(x), who, n, true);
        private struct Wave { public int src, who, n, side; public short card; public bool leech; }
        private readonly Wave[] wave = new Wave[64];
        private int nwave;
        internal int amount;        // a Shield/Before trigger may change it
        internal ulong SourceKeys(in Ctx x)
        {
            switch (x.host)
            {
                case Host.Min: case Host.Ench:
                    return x.id > 0 && Find(x.id, out int s, out int i) ? p[s].b[i].fl | p[s].b[i].tfl | p[s].b[i].afl : corpse.id == x.id
                        && x.id != 0 ? corpse.fl | corpse.tfl : 0;
                case Host.Weapon: case Host.WeaponEnch: return p[x.side].wFl | p[x.side].wtFl;
                case Host.Hero: return 0;
                default:
                {
                    var d = Db.D[x.card];
                    return d.Type == Def.SPELL || d.Type == Def.POWER ? d.Keys | x.held.fl | Library.SpellKeys(this, x) : 0;
                }
            }
        }
        /// Damage from the card, without Spell Damage. Returns what was dealt.
        internal int Hurt(Ctx x, int who, int n) { int got = Land(x, SourceKeys(x), who, n, false); Flush(); return got; }
        /// Spell damage: `n` plus Spell Damage.
        internal int Zap(Ctx x, int who, int n) => Hurt(x, who, Boost(x, n));
        internal int Boost(in Ctx x, int n) => Library.Multiply(this, x, n + SpellPower(x.side));
        /// One wave: every hit lands before anything reacts.
        internal int HurtAll(Ctx x, Ids who, int n)
        {
            ulong keys = SourceKeys(x);
            int got = 0;
            foreach (int id in who) got += Land(x, keys, id, n, false);
            Flush();
            return got;
        }
        internal int ZapAll(Ctx x, Ids who, int n) => HurtAll(x, who, Boost(x, n));
        /// `n` missiles of 1 (or `each`) damage at random living targets from `who`, one after another.
        internal void Missiles(Ctx x, Func<Ids> who, int n, int each = 1)
        {
            for (int i = 0; i < n && winner < 0; i++) { var l = Living(who()); if (!l.Any) return; Hurt(x, Any(l), each); }
        }

        private int Land(in Ctx x, ulong keys, int who, int n, bool combat)
        {
            if (n <= 0 || who == 0) return 0;
            if (who < 0)
            {
                int s = -1 - who;
                var h = p[s];
                ulong f = h.fl | h.tfl | h.afl;
                if ((f & Db.IMMUNE) != 0) return 0;
                if ((h.fl & Db.DIVINE) != 0) { h.fl &= ~Db.DIVINE; return 0; }
                amount = n;
                if (BeforeAny) Fire(new Evt { ev = Ev.Shield, side = s, who = who, n = -1, src = x.id, srcCard = x.card });
                n = amount;
                if (n <= 0) return 0;
                int soak = Math.Min(h.armor, n);
                h.armor -= soak;
                h.hp -= n - soak;
                h.k[K.Hurt] += n - soak;
                Note(x, who, n, s, (keys & Db.LIFESTEAL) != 0);
                return n;
            }
            if (!Find(who, out int side, out int i)) return 0;
            ref Min m = ref p[side].b[i];
            if (!m.Here || m.Has(Db.IMMUNE)) return 0;
            if ((m.fl & Db.DIVINE) != 0)
            {
                m.fl &= ~Db.DIVINE;
                Fire(new Evt { ev = Ev.Shield, side = side, who = who, card = m.card });
                return 0;
            }
            amount = n;
            if (BeforeAny)
            {
                Fire(new Evt { ev = Ev.Shield, side = side, who = who, n = -1, card = m.card, src = x.id, srcCard = x.card });
                n = amount;
                if (n <= 0 || !Find(who, out side, out i)) return 0;
            }
            ref Min v = ref p[side].b[i];
            v.hp -= (short)Math.Min(n, Endless);
            if ((keys & Db.POISON) != 0) v.fl |= Db.DEAD;
            Note(x, who, n, side, (keys & Db.LIFESTEAL) != 0);
            return n;
        }
        // some written card changes damage before it lands: it listens to Shield with n == -1 and sets s.amount
        internal static bool BeforeAny;
        private void Note(in Ctx x, int who, int n, int side, bool leech)
        {
            if (nwave < wave.Length)
                wave[nwave++] = new Wave { src = x.id == 0 ? Hero(x.side) : x.id, card = x.card, who = who, n = n, side = x.side,
                    leech = leech };
        }
        /// The attacker's Lifesteal heals before the defender strikes back.
        private void Leech()
        {
            int n = nwave;
            for (int i = 0; i < n; i++) if (wave[i].leech)
            {
                wave[i].leech = false;
                int s = wave[i].side;
                Mend(new Ctx { side = s, id = Hero(s), host = Host.Hero, auto = true }, Hero(s), wave[i].n);
            }
        }
        private void Flush()
        {
            if (nwave == 0) return;
            var l = new Wave[nwave];
            Array.Copy(wave, l, nwave);
            nwave = 0;
            foreach (var w in l)
            {
                int side = SideOf(w.who);
                if (side < 0) continue;
                short card = w.who < 0 ? (short)0 : M(w.who).card;
                Fire(new Evt { ev = Ev.Damage, side = side, who = w.who, n = w.n, src = w.src, srcCard = w.card, card = card,
                    other = w.side });
                Fire(new Evt { ev = Ev.Dealt, side = w.side, who = w.src, n = w.n, other = w.who, card = w.card, srcCard = card });
            }
            for (int s = 0; s < 2; s++)
            {
                int n = 0;
                foreach (var w in l) if (w.leech && w.side == s) n += w.n;
                if (n > 0) Mend(new Ctx { side = s, id = Hero(s), host = Host.Hero, auto = true }, Hero(s), n);
            }
        }
        /// Restore health. Returns what was really restored.
        internal int Mend(Ctx x, int who, int n)
        {
            if (n <= 0) return 0;
            int got;
            if (Lifebound(x.side)) { Hurt(x, who, n); return 0; }
            bool whole = who < 0 ? p[-1 - who].hp >= p[-1 - who].maxHp : On(who) && M(who).hp >= M(who).max;
            {
                Fire(new Evt { ev = Ev.Healing, side = x.side, who = who, n = n, src = x.id, srcCard = x.card });
                if (whole || winner >= 0 || who < 0 && (p[-1 - who].hp <= 0 || HasFx(2 + who, C.TLC_250e))) return 0;
            }
            if (who < 0)
            {
                int s = -1 - who;
                var h = p[s];
                got = Math.Min(n, h.maxHp - h.hp);
                if (got <= 0) return 0;
                h.hp += got;
                h.k[K.Healed] += got;
                Fire(new Evt { ev = Ev.Heal, side = s, who = who, n = got, src = x.id, srcCard = x.card,
                    other = x.side });
                return got;
            }
            if (!Find(who, out int side, out int i)) return 0;
            ref Min m = ref p[side].b[i];
            if (!m.Here) return 0;
            got = Math.Min(n, m.max - m.hp);
            if (got <= 0) return 0;
            m.hp += (short)got;
            Fire(new Evt { ev = Ev.Heal, side = side, who = who, n = got, card = m.card, src = x.id, srcCard = x.card, other = x.side });
            return got;
        }
        // Ruby Sanctum: the player's next heal deals damage instead, whatever it would have restored.
        private bool Lifebound(int side)
        {
            var q = p[side];
            for (int i = 0; i < q.nx; i++) if (q.fx[i].code == C.CATA_301e) { DropFx(side, C.CATA_301e); return true; }
            return false;
        }
        internal int MendAll(Ctx x, Ids who, int n)
        {
            int got = 0;
            if (n > 0 && who.Any && Lifebound(x.side))
            {
                foreach (int id in who) Hurt(x, id, n);
                return 0;
            }
            foreach (int id in who) got += Mend(x, id, n);
            return got;
        }
        internal void Armor(int side, int n)
        {
            if (n <= 0) return;
            p[side].armor += n;
            Fire(new Evt { ev = Ev.Armor, side = side, n = n });
        }

        // ---- changing minions -------------------------------------------------------------------------------------------
        /// Lasting +atk/+hp and keywords. `code`: an enchantment card whose Deathrattle or trigger the minion gains.
        internal void Buff(int id, int atk, int hp, ulong keys = 0, short code = 0, int d = 0, int n = 0)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            m.atk += (short)atk;
            m.max += (short)hp;
            if (hp > 0) m.hp += (short)hp; else if (m.hp > m.max) m.hp = m.max;
            m.fl |= keys;
            if (code > 0) m.Gain(code, d, n);
            if (atk > 0 || hp > 0)
            {
                short card = m.card;
                Fire(new Evt { ev = Ev.Gain, side = s, who = id, card = card, n = atk, other = hp });
            }
        }
        internal void BuffAll(Ids l, int atk, int hp, ulong keys = 0) { foreach (int id in l) Buff(id, atk, hp, keys); }
        /// Attack and keywords until the end of this turn; heroes too.
        internal void BuffTurn(int id, int atk, ulong keys = 0)
        {
            if (id < 0) { p[-1 - id].tmp += atk; p[-1 - id].tfl |= keys; return; }
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            m.tmp += (short)atk;
            m.tfl |= keys;
        }
        internal void SetStats(int id, int atk = -1, int hp = -1)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            if (atk >= 0) { m.atk = (short)atk; m.tmp = 0; }
            if (hp >= 0) { m.max = m.hp = (short)(hp + m.aHp); }
        }
        internal void Key(int id, ulong keys) { if (id < 0) p[-1 - id].fl |= keys; else M(id).fl |= keys; }
        internal void Freeze(int id)
        {
            if (id < 0)
            {
                if ((p[-1 - id].fl & Db.IMMUNE) == 0) p[-1 - id].fl |= Db.FROZEN;
                return;
            }
            ref Min m = ref M(id);
            if (m.Here) m.fl |= Db.FROZEN;
        }
        internal void Destroy(int id) { if (Find(id, out int s, out int i)) p[s].b[i].fl |= Db.DEAD; }
        internal void DestroyAll(Ids l) { foreach (int id in l) Destroy(id); }
        internal void Silence(int id)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            if (!m.Here) return;
            var d = Db.D[m.card];
            var gone = m;
            m.fl = m.fl & (Db.SICK | Db.DEAD | Db.USED | Db.WASREBORN) | Db.SILENCED;
            m.tfl = m.afl = 0;
            m.e0 = m.e1 = m.e2 = m.e3 = default;
            m.sp = 0;
            m.tmp = 0;
            m.d = m.d2 = 0;
            m.atk = d.Atk;
            short max = (short)(d.Hp + m.aHp);
            m.max = max;
            m.hp = Math.Min(m.hp, max);
            for (int k = 0; k < 4 && Find(id, out s, out i); k++) if (Db.D[gone.E(k).code].Lost is { } f) f(this,
                new Ctx { side = s, id = id, card = gone.E(k).code, pos = i, host = Host.Ench, auto = true });
            Refresh();
        }
        /// Sleeps for `turns` of its owner's turns (255: until something wakes it).
        internal void Sleep(int id, int turns)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            if (!m.Here || (m.fl & Db.DEAD) != 0 || m.hp <= 0) return;
            m.fl |= Db.DORMANT;
            m.sleep = (byte)Math.Min(255, turns);
            Refresh();
        }
        internal void Awaken(int id)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            if ((m.fl & Db.DORMANT) == 0) return;
            m.fl &= ~Db.DORMANT;
            m.fl |= Db.SICK;
            m.sleep = 0;
            m.atkN = 0;
            var d = Db.D[m.card];
            var c = new Ctx { side = s, id = id, card = m.card, pos = i, host = Host.Min, auto = true };
            Refresh();
            if ((m.fl & Db.SILENCED) == 0) d.Wake?.Invoke(this, c);
        }
        /// Turns it into another minion: new body, no memory. Keeps its place.
        internal void Transform(int id, short card, int atk = -1, int hp = -1)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min o = ref p[s].b[i];
            if ((o.fl & Db.DORMANT) != 0) return;
            if (Db.D[o.card].TurnsInto is { } other && (o.fl & Db.SILENCED) == 0
                    && Db.D[card].Type == Def.MINION)
            {
                card = other(this, s, card);
                if (!Find(id, out s, out i)) return;
                o = ref p[s].b[i];
            }
            var m = Body(card, new Held { card = card, fix = -1 });
            m.id = o.id;
            m.order = ++orders;
            m.fl |= Db.SICK;
            if (atk >= 0) m.atk = (short)atk;
            if (hp >= 0) m.hp = m.max = (short)hp;
            if (Db.D[card].Dormant != 0) { m.fl |= Db.DORMANT; m.sleep = (byte)(Db.D[card].Dormant < 0 ? 255 : Db.D[card].Dormant); }
            o = m;
            Refresh();
        }
        /// Back to its owner's hand (destroyed when the hand is full).
        internal void Bounce(int id, int mod = 0)
        {
            if (!Find(id, out int s, out int i)) return;
            ref Min m = ref p[s].b[i];
            if (!m.Minion) return;
            if (p[s].nh >= Side.HandMax) { m.fl |= Db.DEAD; return; }
            short card = m.card;
            RemoveAt(s, i);
            ToHand(s, new Held { id = id, card = card, fix = -1, mod = (sbyte)mod, st = Held.PUB });
            Refresh();
        }
        /// Moves a minion to the other board; it dies when there is no room.
        internal bool Steal(int id, int to)
        {
            if (!Find(id, out int s, out int i) || s == to) return false;
            if (p[to].nb >= 7) { p[s].b[i].fl |= Db.DEAD; return false; }
            var m = p[s].b[i];
            RemoveAt(s, i);
            m.fl |= Db.SICK;
            m.atkN = 0;
            m.order = ++orders;
            Insert(to, p[to].nb, m);
            Refresh();
            return true;
        }
        /// Into a deck, as a fresh card.
        internal void ShuffleMinion(int id, int toSide, Held h, int by = -1)
        {
            if (!Find(id, out int s, out int i)) return;
            RemoveAt(s, i);
            IntoDeck(toSide, h, by: by);
            Refresh();
        }
        internal void RemoveAt(int s, int i) { var x = p[s]; Array.Copy(x.b, i + 1, x.b, i, x.nb - i - 1); x.nb--; }
        private void Insert(int s, int at, Min m)
        {
            var x = p[s];
            at = Bits.Clamp(at, 0, x.nb);
            Array.Copy(x.b, at, x.b, at + 1, x.nb - at);
            x.b[at] = m;
            x.nb++;
        }
        /// Takes it off the board without dying.
        internal void Vanish(int id) { if (Find(id, out int s, out int i)) { RemoveAt(s, i); Refresh(); } }

        // ---- summoning --------------------------------------------------------------------------------------------------
        /// A body as it enters play from this hand card.
        internal Min Body(short card, in Held h)
        {
            var d = Db.D[card];
            var m = new Min { card = card, atk = (short)(d.Atk + h.atk), hp = (short)(d.Hp + h.hp), fl = d.Keys | h.fl,
                d = h.d, d2 = h.d2, e0 = h.e0, e1 = h.e1, e2 = h.e2 };
            m.max = m.hp;
            if (h.Is(Held.GIFTED)) m.fl |= Db.GIFTED;
            if (d.handMask != 0 && d.onMask == 0) m.d = m.d2 = 0;
            if (d.Type == Def.LOCATION) { m.fl |= Db.LOCATION; m.atk = 0; m.atkN = 0; } else m.fl |= Db.SICK;
            return m;
        }
        /// Room to the right of the source; its old place when it is gone. For cards that summon "next to" themselves, and Deathrattles.
        internal int Right(in Ctx x) => Find(x.id, out int s, out int i) && s == x.side ? i + 1 : x.host == Host.Min || x.host == Host.Ench
            ? Math.Min(x.pos, p[x.side].nb) : p[x.side].nb;
        /// Summons a card; at: slot, -1 the right end. tier: a Soldier's or limb's Herald tier. Returns its id, 0 without room.
        internal int Summon(int side, short card, int at = -1, int atk = -1, int hp = -1, ulong keys = 0, int tier = 0)
        {
            var m = Body(card, new Held { card = card, fix = -1 });
            if (atk >= 0) m.atk = (short)atk;
            if (hp >= 0) m.hp = m.max = (short)hp;
            m.fl |= keys;
            if (tier > 0) Scale(ref m, tier);
            return Put(side, m, at);
        }
        internal static void Scale(ref Min m, int tier)
        {
            var d = Db.D[m.card];
            int f = 1 << Math.Min(2, tier);
            m.atk += (short)(d.Atk * (f - 1));
            m.hp += (short)(d.Hp * (f - 1));
            m.max += (short)(d.Hp * (f - 1));
            m.d2 = tier;
        }
        /// Puts a prepared body into play.
        internal int Put(int side, Min m, int at = -1)
        {
            // Khadgar: twice as many for each one that stands before the first arrives.
            int extra = 0;
            if (!doubling) for (int i = 0; i < p[side].nb; i++) if (p[side].b[i].card == C.CORE_DAL_575 && p[side].b[i].Text
                && p[side].b[i].Here) extra = 2 * extra + 1;
            if (extra == 0) return PutOne(side, m, at);
            int id = PutOne(side, m, at);
            if (id == 0) return 0;
            doubling = true;
            for (int i = 1; i <= extra && On(id) && p[side].nb < 7; i++)
            {
                var twin = M(id);
                PutOne(side, twin, SlotOf(id) + i);
            }
            doubling = false;
            return id;
        }
        private bool doubling;
        private int PutOne(int side, Min m, int at)
        {
            var x = p[side];
            if (x.nb >= 7 || winner >= 0) return 0;
            m.id = ++ids;
            m.order = ++orders;
            m.atkN = 0;
            m.fl |= m.Minion
                ? Db.SICK : 0;
            Insert(side, at < 0 ? x.nb : at, m);
            int id = m.id;
            Refresh();
            Entered(side, id);
            Fire(new Evt { ev = Ev.Summon, side = side, who = id, card = m.card });
            if (On(id)) Fire(new Evt { ev = Ev.AfterSummon, side = side, who = id, card = m.card });
            return id;
        }
        /// Asleep, Colossal limbs, enter effects.
        private void Entered(int side, int id)
        {
            ref Min m = ref M(id);
            var d = Db.D[m.card];
            if (d.Dormant != 0 && (m.fl & Db.DORMANT) == 0)
            {
                m.fl |= Db.DORMANT;
                m.sleep = (byte)(d.Dormant < 0 ? 255 : d.Dormant);
                Refresh();
            }
            if (d.Limbs != null) Limbs(side, id, d);
            d.Enter?.Invoke(this, new Ctx { side = side, id = id, card = d.id, pos = SlotOf(id), host = Host.Min, auto = true });
        }
        private void Limbs(int side, int id, Def d)
        {
            int left = 0, right = 0, tier = Library.HeraldLimbs(d) ? Math.Min(2, p[side].k[K.Herald] / 2) : 0;
            for (int i = 0; i < d.Limbs.Length && Room(side) > 0; i++)
            {
                int at = SlotOf(id);
                if (at < 0) return;
                int to = Library.LimbSlot(d, i, at);
                if (to < 0) to = i % 2 == 0 ? at - left++
                    : at + 1 + right++;
                int limb = Summon(side, d.Limbs[i], Bits.Clamp(to, 0, p[side].nb), tier: tier);
                if (limb != 0) M(limb).d = id;
            }
        }
        /// A copy of a minion on the board, enchantments and damage included.
        internal int Copy(int id, int side, int at = -1, bool fresh = false)
        {
            if (!Find(id, out int s, out int i)) return 0;
            var m = p[s].b[i];
            if (fresh) return Summon(side, m.card, at);
            m.hp -= m.aHp;
            m.max -= m.aHp;
            m.aAtk = m.aHp = 0;
            m.afl = 0;
            m.fl &= ~(Db.DEAD | Db.USED);
            m.atkN = 0;
            return Put(side, m, at);
        }
        /// The Herald keyword: summons this player's Soldier and counts.
        internal int Herald(Ctx x)
        {
            var q = p[x.side];
            short soldier = 0;
            int cls = q.k[K.HeraldClass];
            if (Library.Soldier(cls) > 0) soldier = Library.Soldier(cls);
                else if (Library.Soldier(q.cls) > 0) { soldier = Library.Soldier(q.cls); q.k[K.HeraldClass] = q.cls; }
            else
            {
                var d = Db.D[x.card];
                if (Bits.Count((int)d.Classes) == 1
                    && Library.Soldier(d.Cls) > 0) soldier = Library.Soldier(d.Cls); else soldier = Library.Soldier(p[1 - x.side].cls);
            }
            if (soldier == 0) return 0;
            int tier = Math.Min(2, q.k[K.Herald] / 2), id = 0;
            if (q.nb < 7)
            {
                int at = Right(x);
                if (x.host == Host.Min && !Loc(x.id)) while (at < q.nb && q.b[at].card == soldier
                    && q.b[at].d == x.id && x.id != 0) at++;
                id = Summon(x.side, soldier, at, tier: tier);
                if (id != 0) M(id).d = x.id;
            }
            q.k[K.Herald]++;
            Fire(new Evt { ev = Ev.Herald, side = x.side, who = id, card = soldier, n = tier });
            return id;
        }
        private bool Loc(int id) => Find(id, out int s, out int i) && !p[s].b[i].Minion;
        internal void Imbue(int side, int times = 1)
        {
            var x = p[side];
            short power = Library.Blessing(x.cls);
            if (power == 0) return;
            for (int i = 0; i < times; i++) { x.k[K.Imbue]++; if (x.power != power) SetPower(side, power); x.pd = x.k[K.Imbue]; }
        }

        // ---- cards ------------------------------------------------------------------------------------------------------
        internal static Held Fresh(short card, ushort st = Held.NEW) => new Held { card = card, fix = -1, st = st };
        internal void Draw(int side, int n = 1) { for (int i = 0; i < n && winner < 0; i++) DrawOne(side); }
        /// Draws a card; returns the hand card's id, 0 when burned or the deck is empty (fatigue).
        internal int DrawOne(int side)
        {
            var x = p[side];
            if (x.nd == 0)
            {
                x.fatigue++;
                Hurt(new Ctx { side = side, host = Host.Hero, id = Hero(side), auto = true, m = -1 }, Hero(side), x.fatigue);
                return 0;
            }
            bool was = drew;
            int i = ordered ? x.nd - 1 : Roll(x.nd);
            if (viewer >= 0 && side != viewer) drew = was;
            if (!ordered && Library.TopKnown && x.d[x.nd - 1].Is(Held.PUB)) i = x.nd - 1;
            if (nhint > 0 && side == cur && Roll(8) != 0) for (int k = 0; k < nhint; k++) for (int j = 0; j < x.nd; j++)
                if (x.d[j].card == hint[k] && Roll(2) == 0) i = j;
            return Take(side, i);
        }
        /// Draws a random deck card that fits, or nothing.
        internal int DrawWhere(int side, Func<Held, bool> fits)
        {
            var x = p[side];
            int n = 0, at = -1;
            for (int i = 0; i < x.nd; i++) if (x.d[i].card > 0 && fits(x.d[i])
                && Roll(++n) == 0) at = i;
            if (nhint > 0 && n > 1 && Roll(8) != 0) for (int k = 0; k < nhint; k++) for (int i = 0; i < x.nd; i++)
                if (x.d[i].card == hint[k] && fits(x.d[i]) && Roll(2) == 0) at = i;
            return at < 0 ? 0 : Take(side, at);
        }
        internal int DeckSlot(int side, int id)
        {
            var x = p[side];
            for (int i = 0; i < x.nd; i++) if (x.d[i].id == id) return i;
            return -1;
        }
        /// The deck card with this id.
        internal ref Held Dk(int side, int id)
        {
            int i = DeckSlot(side, id);
            if (i >= 0) return ref p[side].d[i];
            none = default;
            none.fix = -1;
            return ref none;
        }
        /// Draws this deck card, if it is still there.
        internal int TakeId(int side, int id) { int i = DeckSlot(side, id); return i < 0 ? 0 : Take(side, i); }
        /// Draws the deck card at this place.
        internal int Take(int side, int i)
        {
            var x = p[side];
            var h = x.d[i];
            RemoveDeck(side, i);
            x.k[K.Drawn]++;
            if (x.nh >= Side.HandMax)
            {
                foreach (var f in Library.Overdraw) if (f(this, side, h)) return 0;
                if (h.Is(Held.START)) x.See(h.card);
                Fire(new Evt { ev = Ev.Draw, side = side, card = h.card, n = 0 });
                return 0;
            }
            int id = h.id = h.id != 0 ? h.id : ++ids;
            int free = Side.HandMax - x.nh;
            h.born = step;
            x.h[x.nh++] = h;
            Fire(new Evt { ev = Ev.HandAdd, side = side, who = id, card = h.card, n = 1 });
            Fire(new Evt { ev = Ev.Draw, side = side, who = id, card = h.card, n = 1 });
            Dream(side, id);
            if (h.card > 0)
            {
                var d = Db.D[h.card];
                if (d.Drawn != null)
                {
                    int at = HandSlot(side, id);
                    if (at >= 0)
                    {
                        if (d.Type == Def.SPELL) RemoveHand(side, at);
                        d.Drawn(this, new Ctx { side = side, id = id, card = h.card, auto = true, held = h });
                    }
                }
                if (d.Half1 > 0) Split(side,
                        id, free);
            }
            Join(side);
            return id;
        }
        /// Into a hand; false when it is full. Returns the card's id.
        internal int ToHand(int side, Held h)
        {
            var x = p[side];
            if (x.nh >= Side.HandMax) return 0;
            h.id = ++ids;
            int free = Side.HandMax - x.nh;
            h.born = step;
            x.h[x.nh++] = h;
            Fire(new Evt { ev = Ev.HandAdd, side = side, who = h.id, card = h.card, n = 0 });
            Dream(side, h.id);
            if (h.card > 0 && Db.D[h.card].Half1 > 0) Split(side, h.id, free);
            Join(side);
            return h.id;
        }
        /// The Sweet Dreams gift puts its card on top of the deck as soon as it is in the hand.
        private void Dream(int side, int id)
        {
            int i = HandSlot(side, id);
            if (i < 0 || !p[side].h[i].Is(Held.SWEET)) return;
            var h = p[side].h[i];
            h.st &= unchecked((ushort)~Held.SWEET);
            RemoveHand(side, i);
            IntoDeck(side, h, true);
        }
        internal int ToHand(int side, short card, int mod = 0) { var h = Fresh(card); h.mod = (sbyte)mod; return ToHand(side, h); }
        /// Puts a card aside for the card `of`; Unbag(side, i) takes it out again (it is not in any hand then: use ToHand).
        internal void Bag(int side, short of, Held h)
        {
            var x = p[side];
            if (x.nbag < Side.DeckMax) { x.bagOf[x.nbag] = of; x.bag[x.nbag++] = h; }
        }
        internal Held Unbag(int side, int i)
        {
            var x = p[side];
            var h = x.bag[i];
            x.nbag--;
            Array.Copy(x.bag, i + 1, x.bag, i, x.nbag - i);
            Array.Copy(x.bagOf, i + 1, x.bagOf, i, x.nbag - i);
            return h;
        }
        /// A random card put aside for `of`, or -1. Where the engine's result is known it is tried first.
        internal int Bagged(int side, short of)
        {
            var x = p[side];
            int n = 0, at = -1;
            for (int i = 0; i < x.nbag; i++) if (x.bagOf[i] == of && Roll(++n) == 0) at = i;
            if (nhint > 0 && n > 1 && Roll(8) != 0) for (int k = 0; k < nhint; k++) for (int i = 0; i < x.nbag; i++)
                if (x.bagOf[i] == of && x.bag[i].card == hint[k] && Roll(2) == 0) at = i;
            return at;
        }
        /// Is this hand card at the left or right end?
        internal bool Edge(int side, in Held h) { var x = p[side]; return x.nh > 0 && (x.h[0].id == h.id || x.h[x.nh - 1].id == h.id); }
        /// A quest makes `by` steps; at `goal` it is over and pays its reward card into the hand (as soon as there is room).
        internal void Step(Ctx x, int goal, short reward, int by = 1)
        {
            ref int d = ref D(x);
            d += by;
            if (d < goal) return;
            EndFx(x);
            p[x.side].See(x.card);
            if (p[x.side].nh < Side.HandMax) ToHand(x.side, reward); else Bag(x.side, 0, Fresh(reward));
        }
        internal ref Held H(int side, int id)
        {
            int i = HandSlot(side, id);
            if (i >= 0) return ref p[side].h[i];
            none = default;
            none.fix = -1;
            return ref none;
        }
        private Held none;
        internal void RemoveHand(int side, int i) { var x = p[side]; Array.Copy(x.h, i + 1, x.h, i, x.nh - i - 1); x.nh--; }
        internal void RemoveDeck(int side, int i) { var x = p[side]; Array.Copy(x.d, i + 1, x.d, i, x.nd - i - 1); x.nd--; }
        /// by: whose effect it is, where that is not the owner of the deck (-1).
        internal void IntoDeck(int side, Held h, bool top = false, int by = -1)
        {
            var x = p[side];
            if (x.nd >= Side.DeckMax) return;
            if (h.id == 0) h.id = ++ids;
            h.st &= unchecked((ushort)~(Held.PUB | Held.TEMP));
            if (top) h.st |= Held.PUB;
            int at = top ? x.nd : Roll(x.nd + 1);
            Array.Copy(x.d, at, x.d, at + 1, x.nd - at);
            x.d[at] = h;
            x.nd++;
            Fire(new Evt { ev = Ev.Shuffle, side = side, card = h.card, n = 1, other = by < 0 ? side : by });
        }
        internal void IntoDeck(int side, short card, int n = 1) { for (int i = 0; i < n; i++) IntoDeck(side, Fresh(card)); }
        internal void Discard(int side, int i)
        {
            var x = p[side];
            var h = x.h[i];
            RemoveHand(side, i);
            if (h.Is(Held.START) && h.card > 0) x.See(h.card);
            x.k[K.Discards]++;
            Fire(new Evt { ev = Ev.Discard, side = side, who = h.id, card = h.card });
            Join(side);
        }
        internal void Mill(int side, int n = 1)
        {
            var x = p[side];
            for (int k = 0; k < n && x.nd > 0; k++)
            {
                int i = ordered ? x.nd - 1 : Roll(x.nd);
                if (x.d[i].Is(Held.START) && x.d[i].card > 0) x.See(x.d[i].card);
                RemoveDeck(side, i);
            }
        }
        /// A Shatter card entering the hand falls into its halves, at both ends.
        private void Split(int side, int id, int free)
        {
            int i = HandSlot(side, id);
            if (i < 0) return;
            var x = p[side];
            var h = x.h[i];
            if (h.Is(Held.COMBINED)) return;
            var d = Db.D[h.card];
            bool both = free > 1 && x.nh < Side.HandMax;
            RemoveHand(side, i);
            var a = h;
            a.card = d.Half1;
            a.id = ++ids;
            var b = h;
            b.card = d.Half2;
            b.id = ++ids;
            a.st |= Held.NEW;
            b.st |= Held.NEW;
            Array.Copy(x.h, 0, x.h, 1, x.nh);
            x.h[0] = a;
            x.nh++;
            if (both) x.h[x.nh++] = b;
            Fire(new Evt { ev = Ev.HandAdd, side = side, who = a.id, card = a.card });
            if (both) Fire(new Evt { ev = Ev.HandAdd, side = side, who = b.id, card = b.card });
            Fire(new Evt { ev = Ev.Shatter, side = side, card = h.card, who = a.id, other = b.id });
        }
        /// Halves that touch become whole again.
        internal void Join(int side)
        {
            var x = p[side];
            for (int i = 0; i + 1 < x.nh; i++)
            {
                if (x.h[i].card <= 0 || x.h[i + 1].card <= 0) continue;
                short w = Db.D[x.h[i].card].Whole;
                if (w == 0 || Db.D[x.h[i + 1].card].Whole != w || x.h[i].card == x.h[i + 1].card) continue;
                var h = x.h[i];
                var o = x.h[i + 1];
                h.card = w;
                h.id = ++ids;
                h.st = (ushort)((h.st | o.st) & (Held.TEMP) | Held.COMBINED | Held.NEW);
                h.mod += o.mod;
                h.atk += o.atk;
                h.hp += o.hp;
                h.fl |= o.fl;
                if (o.e0.code != 0) h.Gain(o.e0.code, o.e0.d, o.e0.n);
                RemoveHand(side, i + 1);
                x.h[i] = h;
                i = -1;
            }
        }
        internal bool SpendCorpses(int side, int n)
        {
            var x = p[side];
            if (n <= 0) return true;
            if (x.k[K.Corpses] < n) return false;
            x.k[K.Corpses] -= n;
            Fire(new Evt { ev = Ev.Corpses, side = side, n = n });
            return true;
        }
        internal void GainCorpses(int side, int n) => p[side].k[K.Corpses] += CountOf(side, C.CORE_EDR_003) > 0 ? 2 * n : n;
        internal void Overload(int side, int n)
        {
            p[side].owed += n;
            p[side].k[K.Overloads] += n;
            Fire(new Evt { ev = Ev.Overload, side = side, n = n });
        }
        internal void GainMana(int side, int n) => p[side].mana += n;     // this turn only
        internal void Refill(int side, int n) => p[side].mana = Math.Min(Math.Max(p[side].mana, p[side].crystals - p[side].locked),
            p[side].mana + n);
        /// Mana Crystals, full or empty.
        internal void Ramp(int side, int n, bool full)
        {
            var x = p[side];
            int was = x.crystals;
            x.crystals = Bits.Clamp(was + n, 0, x.cap);
            if (full)
            {
                int more = Math.Max(0, x.crystals - was);
                x.mana += more
                    + Bits.Clamp(n - more, 0, Math.Max(0, x.crystals - x.locked - x.mana - more));
            }
            else if (n < 0) x.mana = Math.Min(x.mana,
                Math.Max(0, x.crystals - x.locked));
        }

        /// A random legal target for a card cast by an effect, or 0.
        internal int AnyTarget(int side, Def d) => (d.Aim & (Def.Mine | Def.Foe)) == 0 ? 0 : Any(Targets(side, d));
        /// An effect casts this spell for `side`: random target unless one is given, questions answered at random, no play triggers.
        /// ask: the player answers the spell's questions. sub: the chosen branch, 0 for a random one.
        internal void CastFor(int side, short card, int target = 0, Held h = default, bool ask = false, int sub = 0)
        {
            var d = Db.D[card];
            if (d.Type != Def.SPELL || winner >= 0) return;
            int n = Library.Branches(d);
            if (n > 0 && sub == 0) sub = 1
                + Roll(n);
            var part = Library.Branch(d, sub);
            if (target == 0 && (part.Aim & (Def.Mine | Def.Foe)) != 0)
            {
                target = AnyTarget(side, part);
                if (target == 0 && (part.Aim & Def.Must) != 0) return;
            }
            if ((d.Secret || d.Quest) && HasFx(side, card)) return;
            if (h.card == 0) h = Fresh(card);
            RunSpell(new Ctx { side = side, id = ++ids, card = card, target = target, sub = sub, held = h, auto = !ask }, d);
        }
        /// In OnUse of a location whose effect needs its board slot: on the last charge the location leaves now. True if it left.
        internal bool Retire(Ctx x) { if (x.n > 1 || !Find(x.id, out int s, out int i)) return false; RemoveAt(s, i); return true; }

        // ---- the hero ---------------------------------------------------------------------------------------------------
        internal void Equip(int side, short card, Held h = default, int atk = -1, int dur = -1)
        {
            var x = p[side];
            if (x.wCard > 0) BreakWeapon(side);
            var d = Db.D[card];
            if (h.card == 0) h = Fresh(card);
            x.wCard = card;
            x.wAtk = (short)(atk >= 0 ? atk : d.Atk + h.atk);
            x.wDur = (short)(dur >= 0 ? dur : d.Hp + h.hp);
            x.wTmp = x.waAtk = 0;
            x.wFl = d.Keys | h.fl;
            x.wtFl = 0;
            x.wId = ++ids;
            x.wOrder = ++orders;
            x.wd = h.d;
            x.wd2 = h.d2;
            x.w0 = h.e0;
            x.w1 = h.e1;
            Refresh();
            d.Equipped?.Invoke(this, new Ctx { side = side, id = x.wId, card = card, host = Host.Weapon, auto = true });
            Fire(new Evt { ev = Ev.Equip, side = side, who = x.wId, card = card });
        }
        /// Destroys the weapon at once; its Deathrattle runs.
        internal void BreakWeapon(int side)
        {
            var x = p[side];
            if (x.wCard <= 0) return;
            var c = new Ctx { side = side, id = x.wId, card = x.wCard, n = x.wd, m = x.wd2, host = Host.Weapon, auto = true,
                    dead = true };
            var a = x.w0;
            var b = x.w1;
            x.wCard = 0;
            x.wDur = x.wAtk = x.wTmp = x.waAtk = 0;
            x.w0 = x.w1 = default;
            Refresh();
            Db.D[c.card].Rattle?.Invoke(this, c);
            foreach (var e in new[] { a, b }) if (e.code != 0 && Db.D[e.code].Rattle is { } f)
            {
                var q = c;
                q.card = e.code;
                q.n = e.d;
                q.m = e.n;
                f(this, q);
            }
            x.wFl = x.wtFl = 0;
        }
        internal void SetPower(int side, short card)
        {
            var x = p[side];
            x.power = card;
            x.powerUses = 0;
            x.powerOrder = ++orders;
            x.pd = x.pd2 = 0;
        }
        /// A Hero card: armor and Hero Power.
        internal void Become(int side, short card)
        {
            var d = Db.D[card];
            var x = p[side];
            x.armor += Library.HeroArmor(d);
            x.k[K.Hurt] = 0;
            x.fl &= ~Db.FROZEN;
            x.tmp = 0;
            x.tfl = 0;
            if (Library.HeroPowerOf(d) is var w && w > 0) SetPower(side, w);
            if (d.Cls > 0 && d.Cls != Db.NEUTRAL) x.cls = d.Cls;
        }
        /// Adds something lasting beside the board: a secret, a quest, a timed or lasting effect on the player.
        internal ref Fx AddFx(int side, short code, int turns = 0, int d = 0, int d2 = 0, int id = 0)
        {
            var x = p[side];
            if (x.nx >= Side.FxMax) { spare = default; return ref spare; }
            x.fx[x.nx] = new Fx { code = code,
                turns = (short)turns, d = d, d2 = d2, id = id > 0 ? id : ++ids, order = ++orders };
            return ref x.fx[x.nx++];
        }
        private Fx spare;
        internal void RemoveFxAt(int side, int i) { var x = p[side]; Array.Copy(x.fx, i + 1, x.fx, i, x.nx - i - 1); x.nx--; }
        /// The running effect ends itself (a one-use effect, a finished quest).
        internal void EndFx(Ctx x)
        {
            var q = p[x.side];
            for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) { RemoveFxAt(x.side, i); return; }
        }
        internal void DropFx(int side, short code)
        {
            var q = p[side];
            for (int i = q.nx - 1; i >= 0; i--) if (q.fx[i].code == code) RemoveFxAt(side, i);
        }
        /// The running text's own number: a minion's d, an enchantment's d, a weapon's, an effect's, a hand card's.
        internal ref int D(in Ctx x)
        {
            var q = p[x.side];
            switch (x.host)
            {
                case Host.Min: if (Find(x.id, out int s, out int i)) return ref p[s].b[i].d; break;
                case Host.Ench: if (Find(x.id, out s, out i)) return ref p[s].b[i].E(x.index).d; break;
                case Host.Weapon: if (q.wId == x.id) return ref q.wd; break;
                case Host.WeaponEnch: return ref (x.index == 0 ? ref q.w0 : ref q.w1).d;
                case Host.Fx: for (i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) return ref q.fx[i].d; break;
                case Host.Hand: i = HandSlot(x.side, x.id); if (i >= 0) return ref q.h[i].d; break;
                case Host.HandEnch: i = HandSlot(x.side, x.id); if (i >= 0) return ref q.h[i].E(x.index).d; break;
                case Host.Power: return ref q.pd;
            }
            lost = 0;
            return ref lost;
        }
        private int lost;

        // ---- random cards and questions ---------------------------------------------------------------------------------
        /// The engine's own pool for this filter, as this player sees it. source: the card that asks (it leaves itself out where the engine does).
        internal short[] Pool(in OfflinePoolFilter filter, int side, short source = 0, PoolDestination to = PoolDestination.Hand) =>
            Pools.Get(filter, p[side].cls, source, to, p[side].groups);
        /// A pool of your own: every collectible card of the format that fits and may be made at random. name: one per `fits`.
        internal short[] Where(int side, string name, Func<Def, bool> fits) => Pools.Where(name, p[side].groups, fits);
        internal short Random(short[] pool)
        {
            if (pool.Length == 0) return 0;
            if (nhint > 0 && Roll(16) != 0)
            {
                int n = 0;
                short got = 0;
                for (int i = 0; i < nhint; i++) if (Array.IndexOf(pool, hint[i]) >= 0 && Roll(++n) == 0) got = hint[i];
                if (got != 0) return got;
            }
            return pool[Roll(pool.Length)];
        }
        internal short Random(in OfflinePoolFilter filter, int side, short source = 0, PoolDestination to = PoolDestination.Summon) =>
            Random(Pool(filter, side, source, to));
        internal short Random(short[] pool, Func<Def, bool> fits)
        {
            int n = 0;
            short got = 0;
            foreach (short c in pool) if (fits(Db.D[c]) && Roll(++n) == 0) got = c;
            if (nhint > 0 && Roll(16) != 0)
            {
                n = 0;
                for (int i = 0; i < nhint; i++) if (Array.IndexOf(pool, hint[i]) >= 0
                    && fits(Db.D[hint[i]]) && Roll(++n) == 0) got = hint[i];
            }
            return got;
        }
    }

    /// Random pools, taken from the engine's own pool rules and kept.
    internal static class Pools
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<(OfflinePoolFilter, int, short, PoolDestination, byte),
            short[]> kept = new System.Collections.Concurrent.ConcurrentDictionary<(OfflinePoolFilter, int, short, PoolDestination, byte),
            short[]>();
        private static Game game;
        private static readonly object gate = new object();
        internal static short[] Get(OfflinePoolFilter filter, int cls, short source, PoolDestination to, byte groups = 0) =>
            kept.GetOrAdd((filter, cls, source, to, groups), k =>
            {
                lock (gate)
                {
                    game ??= Db.Blank();
                    game.Player1.GenerationUnlocksOverride = (GenerationBans.Groups)k.Item5;
                    var l = new List<short>();
                    foreach (var c in OfflineCardPools.Candidates(game, (CardClass)k.Item2, k.Item1, k.Item3 > 0
                        ? Cards.FromId(Db.D[k.Item3].Id)?.AssetId ?? 0 : 0, k.Item4, controller: game.Player1))
                    {
                        short i = Db.Of(c);
                        if (i > 0) l.Add(i);
                    }
                    return l.ToArray();
                }
            });
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,
            short[]> own = new System.Collections.Concurrent.ConcurrentDictionary<string, short[]>();
        /// A pool of your own: every collectible card of the format that fits.
        internal static short[] Where(string name, byte groups, Func<Def, bool> fits) =>
            own.GetOrAdd(name + "/" + groups, _ =>
            {
                var l = new List<short>();
                for (int i = 1; i < Db.N; i++) if (Db.D[i].Standard && Db.D[i].Collectible && !Db.D[i].Never
                    && (Db.D[i].Group & ~groups) == 0
                    && fits(Db.D[i])) l.Add((short)i);
                return l.ToArray();
            });
    }
}
