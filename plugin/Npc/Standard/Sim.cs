namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using SabberStoneCore.Enums;

    /// A whole game position and its rules. Copying one is cheap; nothing in it points at the rules engine.
    /// This file: actions, turns, targets, costs. Effects.cs: what cards do. Events.cs: triggers, deaths, questions.
    internal sealed partial class Sim
    {
        internal const int END = 0, PLAY = 1, ATTACK = 2, POWER = 3, PICK = 4, USE = 5, TRADE = 6, PREPARE = 7;
        internal const int HERO = 7, NONE = 31, MaxActs = 1024;
        internal static int Act(int type, int src = 0, int target = NONE, int sub = 0, int pos = 0) => type | src << 4 | target << 8
            | sub << 13 | pos << 17;
        internal static int TypeOf(int a) => a & 15;
        internal static int SrcOf(int a) => a >> 4 & 15;
        internal static int TargetOf(int a) => a >> 8 & 31;
        internal static int SubOf(int a) => a >> 13 & 15;
        internal static int PosOf(int a) => a >> 17 & 15;

        public readonly Side[] p = { new Side(), new Side() };
        public int turn, cur, winner = -1, orders = 10, ids = 100000;
        public ulong rng = 1;
        // the deck's last entry is its top (rules check); otherwise a deck has no known order and draws are random
        internal bool ordered;
        // cards the engine is known to have made: random picks try them first (rules check)
        internal short[] hint, hintGift;
        internal int nhint;

        internal void CopyFrom(Sim o)
        {
            step = o.step;
            p[0].CopyFrom(o.p[0]);
            p[1].CopyFrom(o.p[1]);
            turn = o.turn;
            cur = o.cur;
            winner = o.winner;
            orders = o.orders;
            ids = o.ids;
            rng = o.rng;
            ordered = o.ordered;
            first = o.first;
            npick = o.npick;
            pend = o.pend;
            Array.Copy(o.pick, pick, npick);
            Array.Copy(o.pickId, pickId, npick);
            Array.Copy(o.pickGift, pickGift, npick);
            nrest = o.nrest;
            Array.Copy(o.rest, rest, nrest);
            corpse = o.corpse;
            back = o.back;
            backAct = o.backAct;
            backUsed = o.backUsed;
            asks = o.asks;
            amount = o.amount;
            lsp = 0;
            nwave = 0;
            depth = work = together = 0;
            // What a line that broke off in the middle of a card's text may have left behind.
            hold = stopped = rising = doubling = false;
        }
        internal int first;         // the side that went first
        internal void Seed(ulong s) { rng = s * 0x9E3779B97F4A7C15UL ^ 0xD1B54A32D192ED03UL; if (rng == 0) rng = 1; Roll(2); Roll(2); }
        /// 0 .. n-1.
        // drew: something happened that depends on luck; viewer: a search for this player, who cannot see which card the other one draws
        internal bool drew;
        internal int viewer = -1;
        internal int Roll(int n)
        {
            if (n > 1) drew = true;
            rng ^= rng << 13;
            rng ^= rng >> 7;
            rng ^= rng << 17;
            return n <= 1 ? 0 : (int)((rng >> 11) % (ulong)n);
        }

        /// Is there a card on the board or in the hand of the player to act that the simulator has no rules for? One that is still in
        /// the own deck counts once it is drawn: until then the search takes it for a card without an effect.
        internal bool Unknown(out string which)
        {
            which = null;
            for (int s = 0; s < 2 && which == null; s++)
            {
                var x = p[s];
                for (int i = 0; i < x.nb; i++) if (!Db.D[x.b[i].card].Spent) Look(x.b[i].card, ref which);
                Look(x.power, ref which);
                if (x.wId != 0) Look(x.wCard, ref which);
                if (s == cur) for (int i = 0; i < x.nh; i++) Look(x.h[i].card, ref which, " in the hand");
            }
            return which != null;
        }
        private static void Look(short card, ref string which, string where = "")
        {
            if (card == 0 || !Db.D[card].Known) which = (card == 0 ? "?" : Db.D[card].Id) + where;
        }

        // ---- finding things ---------------------------------------------------------------------------------------------
        /// A hero's id.
        internal static int Hero(int side) => -1 - side;
        internal static bool IsHero(int id) => id == -1 || id == -2;
        private Min nobody;
        internal bool Find(int id, out int side, out int slot)
        {
            for (side = 0; side < 2; side++) { var x = p[side]; for (slot = 0; slot < x.nb; slot++) if (x.b[slot].id == id) return true; }
            side = slot = -1;
            return false;
        }
        /// Is this minion (or location) on the board?
        internal bool On(int id) => Find(id, out _, out _);
        /// The minion with this id. For one that is gone: a scratch copy whose changes are lost.
        internal ref Min M(int id) { if (Find(id, out int s, out int i)) return ref p[s].b[i]; nobody = default; return ref nobody; }
        /// The side a character is on, or -1.
        internal int SideOf(int id) => id < 0 ? -1 - id : Find(id, out int s, out _) ? s : -1;
        internal int SlotOf(int id) => Find(id, out _, out int i) ? i : -1;
        internal int HandSlot(int side, int id)
        {
            var x = p[side];
            for (int i = 0; i < x.nh; i++) if (x.h[i].id == id) return i;
            return -1;
        }

        /// Minions effects can see. side 0/1; or both: `side` first (AllMinions).
        internal Ids Mins(int side, int except = 0)
        {
            var l = new Ids();
            var x = p[side];
            for (int i = 0; i < x.nb; i++) if (x.b[i].Here && x.b[i].id != except) l.Add(x.b[i].id);
            return l;
        }
        internal Ids AllMinions(int side, int except = 0)
        {
            var l = Mins(side, except);
            foreach (int id in Mins(1 - side, except)) l.Add(id);
            return l;
        }
        /// Enemy hero first, then enemy minions.
        internal Ids Foes(int side) { var l = new Ids(); l.Add(Hero(1 - side)); foreach (int id in Mins(1 - side)) l.Add(id); return l; }
        internal Ids Friends(int side) { var l = new Ids(); l.Add(Hero(side)); foreach (int id in Mins(side)) l.Add(id); return l; }
        internal Ids Everyone(int side) { var l = Friends(side); foreach (int id in Foes(side)) l.Add(id); return l; }
        /// Still standing: not marked to die, health above zero.
        internal bool Alive(int id)
        {
            if (id < 0) return p[-1 - id].hp > 0;
            if (!Find(id, out int s, out int i)) return false;
            ref Min m = ref p[s].b[i];
            return m.Here && m.hp > 0 && (m.fl & Db.DEAD) == 0;
        }
        internal Ids Living(Ids l) { var r = new Ids(); foreach (int id in l) if (Alive(id)) r.Add(id); return r; }
        internal int Any(Ids l) => l.n == 0 ? 0 : l[Roll(l.n)];
        internal int CountOf(int side, short card)
        {
            int n = 0;
            var x = p[side];
            for (int i = 0; i < x.nb; i++) if (x.b[i].card == card && x.b[i].Text && (x.b[i].fl & Db.DEAD) == 0) n++;
            return n;
        }
        internal int CountRace(int side, int race, int except = 0)
        {
            int n = 0;
            foreach (int id in Mins(side, except)) if (Db.D[M(id).card].Is(race)) n++;
            return n;
        }
        internal bool Race(int id, int race) => Db.D[M(id).card].Is(race);
        internal int Room(int side) => 7 - p[side].nb;
        /// The minions next to this one.
        internal Ids Beside(int id)
        {
            var l = new Ids();
            if (!Find(id, out int s, out int i)) return l;
            var x = p[s];
            if (i > 0 && x.b[i - 1].Here) l.Add(x.b[i - 1].id);
            if (i + 1 < x.nb && x.b[i + 1].Here) l.Add(x.b[i + 1].id);
            return l;
        }

        // ---- numbers ----------------------------------------------------------------------------------------------------
        internal int HeroAtk(int side)
        {
            var x = p[side];
            return Math.Max(0, x.tmp + x.aAtk + (side == cur && x.wCard > 0 ? x.wAtk + x.wTmp + x.waAtk : 0));
        }
        internal int AtkOf(int id) => id < 0 ? HeroAtk(-1 - id) : M(id).Attack;
        internal int HpOf(int id) => id < 0 ? p[-1 - id].hp : M(id).hp;
        internal const int Endless = 20000;     // stands for infinite Attack
        internal int SpellPower(int side)
        {
            var x = p[side];
            int n = x.spellPower;
            for (int i = 0; i < x.nb; i++) if ((x.b[i].fl & (Db.DORMANT | Db.LOCATION)) == 0)
            {
                var d = Db.D[x.b[i].card];
                n += x.b[i].sp
                    + ((x.b[i].fl & Db.SILENCED) == 0 ? d.SpellPower : 0);
                if (d.Power_ != null && x.b[i].Text) n = d.Power_(this,
                    new Ctx { side = side, id = x.b[i].id, card = x.b[i].card, pos = i, host = Host.Min }, n);
            }
            for (int i = 0; i < x.nx; i++) if (Db.D[x.fx[i].code].Power_ is { } f) n = f(this,
                new Ctx { side = side, id = x.fx[i].id, card = x.fx[i].code, pos = i, host = Host.Fx }, n);
            if (x.wCard > 0)
            {
                n += Db.D[x.wCard].SpellPower;
                if (Db.D[x.wCard].Power_ is { } f) n = f(this, new Ctx { side = side, id = x.wId, card = x.wCard, host = Host.Weapon }, n);
            }
            return Math.Max(0, n);
        }

        // ---- costs ------------------------------------------------------------------------------------------------------
        internal static int Printed(in Held h) => h.fix >= 0 ? h.fix : Db.D[h.card].Cost;
        internal int Cost(int side, int i) => Cost(side, ref p[side].h[i]);
        internal int Cost(int side, ref Held h, bool inHand = true)
        {
            var d = Db.D[h.card];
            int c = Printed(h) + h.mod + h.tmod;
            if (d.Self != null) c += d.Self(this, side, ref h);
            // Effects in play change only the price of cards in a hand.
            for (int q = 0; q < 2; q++)
            {
                var x = p[q];
                if (!inHand)
                {
                    for (int j = 0; j < x.nx; j++)
                        if (Db.D[x.fx[j].code].DeckToo) c = Db.D[x.fx[j].code].Costs(this,
                            new Ctx { side = q, id = x.fx[j].id, card = x.fx[j].code, pos = j, host = Host.Fx }, side, ref h, c);
                    continue;
                }
                for (int j = 0; j < x.nb; j++)
                {
                    ref Min m = ref x.b[j];
                    if ((m.fl & (Db.DEAD | Db.DORMANT)) != 0) continue;
                    if (Db.D[m.card].Costs is { } f && m.Text) c = f(this,
                        new Ctx { side = q, id = m.id, card = m.card, pos = j, host = Host.Min }, side, ref h, c);
                    if (m.e0.code != 0) for (int e = 0; e < 4; e++) if (Db.D[m.E(e).code].Costs is { } g) c = g(this,
                        new Ctx { side = q, id = m.id, card = m.E(e).code, pos = j, index = (byte)e, host = Host.Ench }, side, ref h, c);
                }
                if (x.wCard > 0 && Db.D[x.wCard].Costs is { } w) c = w(this,
                    new Ctx { side = q, id = x.wId, card = x.wCard, host = Host.Weapon }, side, ref h, c);
                for (int j = 0; j < x.nx; j++) if (Db.D[x.fx[j].code].Costs is { } f) c = f(this,
                    new Ctx { side = q, id = x.fx[j].id, card = x.fx[j].code, pos = j, host = Host.Fx }, side, ref h, c);
            }
            return Math.Max(0, c);
        }
        internal int PowerCost(int side, bool second = false)
        {
            var x = p[side];
            short card = second ? x.power2 : x.power;
            var h = new Held { card = card, fix = -1 };
            int c = Db.D[card].Cost;
            if (Db.D[card].Self != null) c += Db.D[card].Self(this, side, ref h);
            for (int j = 0; j < x.nx; j++) if (Db.D[x.fx[j].code].Costs is { } f) c = f(this,
                new Ctx { side = side, id = x.fx[j].id, card = x.fx[j].code, pos = j, host = Host.Fx }, side, ref h, c);
            for (int q = 0; q < 2; q++) for (int j = 0; j < p[q].nb; j++) if (p[q].b[j].Text
                && Db.D[p[q].b[j].card].Costs is { } f) c = f(this,
                    new Ctx { side = q, id = p[q].b[j].id, card = p[q].b[j].card, pos = j, host = Host.Min }, side, ref h, c);
            return Math.Max(0, c);
        }
        private byte PayKind(in Held h) => p[cur].nx > 0 && HasFx(cur, C.EDR_489e1) ? (byte)4 : h.Is(Held.PAYHP) ? (byte)1
            : Db.D[h.card].Pay;
        private bool CanPay(int side, int cost, byte kind)
        {
            var x = p[side];
            switch (kind)
            {
                case 1: return x.hp > cost || cost == 0;
                case 2: return x.armor >= cost;
                case 3: return x.k[K.Corpses] >= cost;
                case 4: return cost <= 10;
                default: return x.mana >= cost;
            }
        }
        private void PayFor(int side, int cost, byte kind)
        {
            var x = p[side];
            switch (kind)
            {
                case 1: x.hp -= cost; return;
                case 4: p[1 - side].hp -= cost; Settle(); return;
                case 2: x.armor -= cost; return;
                case 3: SpendCorpses(side, cost); return;
                default: SpendMana(side, cost); return;
            }
        }
        internal void SpendMana(int side, int n)
        {
            var x = p[side];
            if (n <= 0) return;
            x.mana -= n;
            x.k[K.Spent] += n;
            Fire(new Evt { ev = Ev.Spend, side = side, n = n });
            if (x.mana == 0) Fire(new Evt { ev = Ev.LastMana, side = side, n = n });
        }

        // ---- targets ----------------------------------------------------------------------------------------------------
        private bool byBody;        // a minion's Choose One: its branches are spell cards, but the minion does the aiming
        internal bool CanAim(int side, Def d, int id)
        {
            if (id < 0)
            {
                int s = -1 - id;
                if ((d.Aim & Def.Heroes) == 0 && !((d.Aim & 128) != 0 && s != side)) return false;
                if ((d.Aim & (s == side ? Def.Mine : Def.Foe)) == 0) return false;
                if (s != side && ((p[s].fl | p[s].tfl | p[s].afl) & (Db.IMMUNE | Db.STEALTH)) != 0) return false;
                if ((d.Type == Def.SPELL && !byBody || d.Type == Def.POWER)
                    && ((p[s].fl | p[s].tfl | p[s].afl) & Db.ELUSIVE) != 0) return false;
            }
            else
            {
                if (!Find(id, out int s, out int i)) return false;
                ref Min m = ref p[s].b[i];
                if ((d.Aim & (s == side ? Def.Mine : Def.Foe)) == 0) return false;
                if ((m.fl & Db.LOCATION) != 0) { if ((d.Aim & Def.Locations) == 0 || (m.fl & Db.DEAD) != 0) return false; }
                else
                {
                    if ((d.Aim & Def.Minions) == 0 || !m.Here || (m.fl & Db.DEAD) != 0 && d.Type != Def.SPELL) return false;
                    if (s != side && m.Has(Db.STEALTH | Db.IMMUNE | Db.NOTARGET)) return false;
                    if ((d.Type == Def.SPELL && !byBody || d.Type == Def.POWER) && m.Has(Db.ELUSIVE)) return false;
                }
            }
            foreach (var (q, v) in d.Reqs)
                switch (q)
                {
                    case PlayReq.REQ_TARGET_MAX_ATTACK: if (AtkOf(id) > v) return false; break;
                    case PlayReq.REQ_TARGET_MIN_ATTACK: if (AtkOf(id) < v) return false; break;
                    case PlayReq.REQ_TARGET_WITH_RACE: if (id < 0 || !Race(id, v)) return false; break;
                    case PlayReq.REQ_DAMAGED_TARGET: if (id < 0 ? p[-1 - id].hp >= p[-1 - id].maxHp : M(id).hp >= M(id).max) return false;
                    break;
                    case PlayReq.REQ_UNDAMAGED_TARGET: if (id < 0 ? p[-1 - id].hp < p[-1 - id].maxHp : M(id).hp < M(id).max) return false;
                    break;
                    case PlayReq.REQ_MUST_TARGET_TAUNTER: if (id < 0 || !M(id).Has(Db.TAUNT)) return false; break;
                    case PlayReq.REQ_FROZEN_TARGET: if (id < 0 ? (p[-1 - id].fl & Db.FROZEN) == 0 : !M(id).Has(Db.FROZEN)) return false;
                    break;
                    case PlayReq.REQ_STEALTHED_TARGET: if (id < 0 || !M(id).Has(Db.STEALTH)) return false; break;
                    case PlayReq.REQ_LEGENDARY_TARGET: if (id < 0 || !Db.D[M(id).card].Elite) return false; break;
                    case PlayReq.REQ_TARGET_WITH_DEATHRATTLE: if (id < 0 || !M(id).Rattles) return false; break;
                }
            return d.AimIf == null || d.AimIf(this, side, id);
        }
        /// Everything the card could be aimed at now.
        internal Ids Targets(int side, Def d)
        {
            var l = new Ids();
            if ((d.Aim & (Def.Mine | Def.Foe)) == 0) return l;
            for (int q = 0; q < 2; q++)
            {
                int s = q == 0 ? side : 1 - side;
                if (CanAim(side, d, Hero(s))) l.Add(Hero(s));
                for (int i = 0; i < p[s].nb; i++) if (CanAim(side, d, p[s].b[i].id)) l.Add(p[s].b[i].id);
            }
            return l;
        }
        private bool WantsTarget(int side, Def d) => (d.Aim & (Def.Mine | Def.Foe)) != 0 && (d.AimWhen == null || d.AimWhen(this, side))
            && !(p[side].k[K.Cards] == 0 && Req(d, PlayReq.REQ_TARGET_FOR_COMBO) >= 0);
        internal static int Req(Def d, PlayReq q) { foreach (var (r, v) in d.Reqs) if (r == q) return v; return -1; }
        internal bool Playable(int side, Def d)
        {
            foreach (var (q, v) in d.Reqs)
                switch (q)
                {
                    case PlayReq.REQ_NUM_MINION_SLOTS: if (Room(side) < Math.Max(1, v)) return false; break;
                    case PlayReq.REQ_MINIMUM_ENEMY_MINIONS: if (Mins(1 - side).n < v) return false; break;
                    case PlayReq.REQ_MINIMUM_TOTAL_MINIONS: if (AllMinions(side).n < v) return false; break;
                    case PlayReq.REQ_HAND_NOT_FULL: if (p[side].nh >= Side.HandMax) return false; break;
                    case PlayReq.REQ_WEAPON_EQUIPPED: if (p[side].wCard <= 0) return false; break;
                    case PlayReq.REQ_MINIMUM_CORPSES: if (p[side].k[K.Corpses] < v) return false; break;
                    case PlayReq.REQ_FRIENDLY_MINION_DIED_THIS_GAME: if (p[side].ndead == 0) return false; break;
                    case PlayReq.REQ_MUST_PLAY_OTHER_CARD_FIRST: return false;
                }
            return d.Playable == null || d.Playable(this, side);
        }
        private static int Where(int side, int slot) => side * 8 + slot;
        private int Pack(int id) => id < 0 ? Where(-1 - id, HERO) : Find(id, out int s, out int i) ? Where(s, i) : NONE;
        internal int Unpack(int target) => target == NONE ? 0 : (target & 7) == HERO ? Hero(target >> 3) : p[target >> 3].b[target & 7].id;

        // ---- legal actions ----------------------------------------------------------------------------------------------
        internal int AttackLimit(in Min m) => m.Has(Db.MEGA) ? 4 : m.Has(Db.WINDFURY) ? 2 : 1;
        internal int HeroAttackLimit(int side)
        {
            var x = p[side];
            return ((x.fl | x.tfl | x.afl) & Db.WINDFURY) != 0 || x.wCard > 0
                && ((x.wFl | x.wtFl) & Db.WINDFURY) != 0 ? 2 : 1;
        }
        internal bool CanAttack(int side, int i)
        {
            ref Min m = ref p[side].b[i];
            if (!m.Here || m.Has(Db.FROZEN | Db.CANTATTACK) || (m.fl & Db.DEAD) != 0 || m.Attack <= 0
                || m.atkN >= AttackLimit(m)) return false;
            return (m.fl & Db.SICK) == 0 || m.Has(Db.CHARGE | Db.RUSH);
        }
        internal bool MinionsOnly(in Min m) => (m.fl & Db.SICK) != 0 && !m.Has(Db.CHARGE) || m.Has(Db.NOHERO);
        internal bool HeroCanAttack(int side)
        {
            var x = p[side];
            return ((x.fl | x.tfl | x.afl) & (Db.FROZEN | Db.CANTATTACK)) == 0
                && x.atkN < HeroAttackLimit(side) && HeroAtk(side) > 0;
        }
        internal bool Taunts(int side)
        {
            var x = p[side];
            for (int i = 0; i < x.nb; i++) if (x.b[i].Here && x.b[i].Has(Db.TAUNT) && !x.b[i].Has(Db.STEALTH | Db.IMMUNE)) return true;
            return false;
        }

        /// Writes the legal actions for the player to move; `END` first. Positions: only where they matter, else at the right end.
        internal int Legal(int[] to, bool everywhere = false)
        {
            int n = 0;
            if (npick > 0)
            {
                for (int i = 0; i < npick; i++)
                {
                    bool twin = false;
                    if (!everywhere) for (int j = 0; j < i; j++) twin |= pick[j] == pick[i] && pickGift[j] == pickGift[i] && pickId[i] == 0;
                    if (!twin) to[n++] = Act(PICK, i);
                }
                return n;
            }
            to[n++] = END;
            if (winner >= 0) return n;
            int me = cur;
            var x = p[me];
            var y = p[1 - me];
            for (int i = 0; i < x.nh && n < to.Length - 80; i++)
            {
                ref Held h = ref x.h[i];
                var d = Db.D[h.card];
                int cost = Cost(me, i);
                byte kind = PayKind(h);
                if (d.Tradeable && x.mana >= 1 && x.nd > 0) to[n++] = Act(TRADE, i);
                if ((d.Prepare || h.Is(Held.CANPREPARE)) && !h.Is(Held.PREPARED) && !h.Is(Held.PREPARING) && cost >= 1
                    && x.mana >= 1) to[n++] = Act(PREPARE, i);
                if ((h.st & (Held.PREPARING | Held.LOCKED)) != 0 || !CanPay(me, cost, kind)) continue;
                bool twin = false;
                if (!everywhere && !d.Outcast) for (int j = 0; j < i && !twin; j++) twin = Same(x.h[j], h);
                if (twin) continue;
                bool body = d.Type == Def.MINION || d.Type == Def.LOCATION;
                if (body && x.nb >= 7 && !d.EitherSide) continue;
                if (d.Secret && Secrets(me) >= 5 || d.Secret && HasFx(me, h.card) || d.Quest && Quests(me)) continue;
                if (!Playable(me, d) || (x.afl & Db.ONLYSPELLS) != 0 && d.Type != Def.SPELL || (x.afl & Db.ONLYMINIONS) != 0
                    && d.Type != Def.MINION) continue;
                int subs = d.ChooseOne ? Library.Branches(d) : 0;
                if (d.HandAim != null) n = Aimed(to, n, me, d, d.HandAim(h), i, 0, body, everywhere, true);
                else if (subs == 0) n = Aimed(to, n, me, d, d, i, 0, body, everywhere, d.HasCry || d.Type == Def.SPELL || d.Aim != 0);
                else for (int b = 1; b <= subs; b++)
                {
                    var part = Library.Branch(d, b);
                    if (Playable(me, part)) n = Aimed(to, n, me, d, part, i, b, body, everywhere, true);
                }
            }
            n = PowerActs(to, n, me, false);
            if (x.power2 > 0) n = PowerActs(to, n, me, true);
            bool taunt = (x.afl & Db.PASTTAUNT) == 0 && Taunts(1 - me);
            for (int i = -1; i < x.nb && n < to.Length - 10; i++)
            {
                if (i < 0 ? !HeroCanAttack(me) : !CanAttack(me, i)) continue;
                for (int j = 0; j < y.nb; j++) if (y.b[j].Here && !y.b[j].Has(Db.STEALTH | Db.IMMUNE) && (!taunt || y.b[j].Has(Db.TAUNT))
                    && (y.b[j].fl & Db.DEAD) == 0) to[n++] = Act(ATTACK, i < 0 ? HERO : i, Where(1 - me, j));
                if (!taunt && ((y.fl | y.tfl | y.afl) & (Db.IMMUNE | Db.STEALTH)) == 0
                    && (i < 0 ? ((x.fl | x.tfl | x.afl) & Db.NOHERO) == 0 && (x.wCard <= 0 || (x.wFl & Db.NOHERO) == 0)
                    : !MinionsOnly(x.b[i]))) to[n++] = Act(ATTACK, i < 0 ? HERO : i, Where(1 - me, HERO));
            }
            for (int i = 0; i < x.nb && n < to.Length - 20; i++)
            {
                ref Min m = ref x.b[i];
                var d = Db.D[m.card];
                if (d.Use == null || (m.fl & Db.DEAD) != 0) continue;
                if ((m.fl & Db.LOCATION) != 0) { if (m.atkN != 0 || m.hp <= 0) continue; } else if (!m.Text
                    || (m.fl & Db.USED) != 0) continue;
                if (!Playable(me, d) || (d.RoomFirst || d.RoomOf != null && d.RoomOf(m.d)) && x.nb >= 7 && m.hp != 1) continue;
                int subs = Library.Branches(d);
                for (int b = subs == 0 ? 0 : 1; b <= subs; b++)
                {
                    if (subs > 0 && (m.d2 >> b & 1) != 0) continue;
                    var part = subs == 0 ? d.AimOf != null ? d.AimOf(m.d) : d
                        : Library.Branch(d, b);
                    if (WantsTarget(me, part))
                    {
                        foreach (int t in Targets(me, part)) to[n++] = Act(USE, i, Pack(t), b);
                        if ((part.Aim & Def.Optional) != 0 && !Targets(me, part).Any) to[n++] = Act(USE, i, NONE, b);
                    }
                    else to[n++] = Act(USE, i, NONE, b);
                }
            }
            return n;
        }
        internal static bool Same(in Held a, in Held b) => a.card == b.card && a.mod == b.mod && a.fix == b.fix && a.atk == b.atk
            && a.hp == b.hp && a.fl == b.fl && a.d == b.d && a.d2 == b.d2 && a.e0.code == b.e0.code && a.e1.code == b.e1.code
            && ((a.st ^ b.st) & (Held.TEMP | Held.PREPARED | Held.PREPARING | Held.LOCKED | Held.PAYHP | Held.START | Held.FOREIGN)) == 0;
        private int PowerActs(int[] to, int n, int me, bool second)
        {
            var x = p[me];
            short card = second ? x.power2 : x.power;
            if (card <= 0) return n;
            var d = Db.D[card];
            if (d.Use == null || (second ? x.power2Uses : x.powerUses) > 0 || !CanPay(me, PowerCost(me, second), d.Pay)
                    || !Playable(me, d)) return n;
            int src = second ? 1 : 0;
            if (WantsTarget(me, d))
            {
                var l = Targets(me, d);
                foreach (int t in l) to[n++] = Act(POWER, src, Pack(t));
                if (l.Any || (d.Aim & Def.Must) != 0) return n;
            }
            to[n++] = Act(POWER, src);
            return n;
        }
        private int Aimed(int[] to, int n, int me, Def card, Def d, int i, int sub, bool body, bool everywhere, bool cry)
        {
            Ids l = default;
            bool none = true;
            byBody = card.Type == Def.MINION;
            if (cry && card.Type != Def.LOCATION && WantsTarget(me, d))
            {
                l = Targets(me, d);
                if (l.Any) none = false;
                else if ((d.Aim & Def.Must) != 0 && card.HandAim == null) { byBody = false; return n; }
            }
            byBody = false;
            for (int side = 0; side < (card.EitherSide ? 2 : 1); side++)
            {
                int owner = side == 0 ? me : 1 - me;
                if (body && p[owner].nb >= 7) continue;
                int s = card.EitherSide ? side + 1 : sub;
                int from = body ? p[owner].nb : 0, till = from;
                if (body && (everywhere || card.Adjacent || Library.PlacedBeside(this, owner))) from = 0;
                for (int pos = from; pos <= till; pos++)
                    if (none)
                    {
                        if (n < to.Length) to[n++] = Act(PLAY, i, NONE, s, pos);
                    }
                    else foreach (int t in l) if (n < to.Length) to[n++] = Act(PLAY, i, Pack(t), s, pos);
            }
            return n;
        }

        // ---- doing an action --------------------------------------------------------------------------------------------
        internal void Do(int a)
        {
            if (winner >= 0) return;
            int me = cur;
            var x = p[me];
            int target = Unpack(TargetOf(a));
            switch (TypeOf(a))
            {
                case END: EndTurn(); break;
                case PLAY: PlayCard(me, SrcOf(a), target, SubOf(a), PosOf(a)); break;
                case ATTACK: Fight(SrcOf(a) == HERO ? Hero(me) : x.b[SrcOf(a)].id, target, true); break;
                case POWER: UsePower(me, SrcOf(a) == 1, target); break;
                case PICK: if (pend.stage == RewindAsk) { Rewind(SrcOf(a) == 0); break; } Answer(SrcOf(a)); break;
                case USE: UseSlot(me, SrcOf(a), target, SubOf(a)); break;
                case TRADE:
                {
                    SpendMana(me, 1);
                    var h = x.h[SrcOf(a)];
                    RemoveHand(me, SrcOf(a));
                    h = new Held { id = h.id, card = h.card, fix = -1, mod = h.mod, st = (ushort)(h.st & (Held.START | Held.NEW)) };
                    DrawOne(me);
                    IntoDeck(me, h);
                    Settle();
                    break;
                }
                case PREPARE:
                {
                    ref Held h = ref x.h[SrcOf(a)];
                    int n = Math.Min(x.mana, Math.Max(1, Cost(me, SrcOf(a)) - 1));
                    h.mod -= (sbyte)(n + 1);
                    h.st |= Held.PREPARED | Held.PREPARING;
                    int id = h.id;
                    SpendMana(me, n);
                    Fire(new Evt { ev = Ev.Prepared, side = me, who = id, n = n, card = h.card });
                    Settle();
                    break;
                }
            }
            Drain();
        }
        internal bool HasFx(int side, short code)
        {
            var x = p[side];
            for (int i = 0; i < x.nx; i++) if (x.fx[i].code == code) return true;
            return false;
        }
        internal bool HasFxId(int side, int id)
        {
            var x = p[side];
            for (int i = 0; i < x.nx; i++) if (x.fx[i].id == id) return true;
            return false;
        }
        internal int CountFx(int side, short code)
        {
            int n = 0;
            var x = p[side];
            for (int i = 0; i < x.nx; i++) if (x.fx[i].code == code) n++;
            return n;
        }
        internal bool Quests(int side)
        {
            var x = p[side];
            for (int i = 0; i < x.nx; i++) if (Db.D[x.fx[i].code].Quest) return true;
            return false;
        }
        internal int Secrets(int side)
        {
            int n = 0;
            var x = p[side];
            for (int i = 0; i < x.nx; i++) if (Db.D[x.fx[i].code].Secret) n++;
            return n;
        }

        internal int step;          // counts plays; Held.born is the step in which a card came to the hand
        private void PlayCard(int me, int i, int target, int sub, int pos)
        {
            step++;
            var x = p[me];
            var h = x.h[i];
            var d = Db.D[h.card];
            if (d.Rewinds > 0 && back == null)
            {
                back = new Sim();
                back.CopyFrom(this);
                backAct = Act(PLAY, i, Pack(target), sub, pos);
            }
            int cost = Cost(me, i);
            byte kind = PayKind(h);
            var c = new Ctx { side = me, id = h.id, card = h.card, target = target, sub = sub, pos = pos, combo = x.k[K.Cards] > 0,
                outcast = d.Outcast && (i == 0 || i == x.nh - 1), held = h, paid = cost, host = d.Type == Def.MINION
                || d.Type == Def.LOCATION ? Host.Min : Host.None };
            PayFor(me, cost, kind);
            if (winner >= 0) return;
            if (kind == 4) for (int k = x.nx - 1; k >= 0; k--) if (x.fx[k].code == C.EDR_489e1) RemoveFxAt(me, k);
            if (i >= x.nh || x.h[i].id != h.id)
            {
                i = HandSlot(me, h.id);
                if (i < 0) return;
            }      // paying with Health can set off effects that move the hand
            RemoveHand(me, i);
            Join(me);
            x.k[K.Cards]++;
            if (!h.Is(Held.START | Held.KEPT) || d.Whole > 0) x.k[K.Foreign]++;
            if (x.nplay < Side.Hist) x.play[x.nplay++] = h.card;
            if (h.Is(Held.START) && !d.Secret) x.See(h.card);
            if (d.Overload > 0) Overload(me, d.Overload);
            var e = new Evt { side = me, who = h.id, card = h.card, n = cost, other = target };
            switch (d.Type)
            {
                case Def.MINION:
                case Def.LOCATION:
                {
                    int owner = d.EitherSide && sub == 2 ? 1 - me : me;
                    if (d.Type == Def.MINION) x.k[K.Minions]++;
                    var m = Body(h.card, h);
                    m.id = h.id;
                    m.order = ++orders;
                    Insert(owner, pos, m);
                    c.side = d.EitherSide ? owner : me;
                    e.ev = Ev.PlayCard;
                    Fire(e);
                    Refresh();
                    if (d.Type == Def.MINION)
                    {
                        Entered(owner, h.id);
                        e.ev = Ev.PlayMinion;
                        Fire(e);
                        Fire(new Evt { ev = Ev.Summon, side = owner, who = h.id, card = h.card });
                        var cry = d.ChooseOne && Library.Branch(d, sub) is { } part && part != d ? part.Cry ?? part.Cast : c.combo
                            && d.Combo != null ? d.Combo : d.Cry;
                        Push(new Rest { kind = Rest.Minion, x = c, e = e });
                        if (cry != null)
                        {
                            if (CryTwice(me) && d.HasCry || c.held.With(C.EDR_100t7e))
                            {
                                var again = c;
                                Push(new Rest { kind = Rest.Run, x = again, f = cry });
                            }
                            if (!(d.HasCry && Library.NoCries(this, me))) cry(this, c);
                        }
                    }
                    else Push(new Rest { kind = Rest.Other, x = c, e = e });
                    break;
                }
                case Def.SPELL:
                {
                    x.k[K.Spells]++;
                    stopped = false;
                    e.ev = Ev.PlayCard;
                    Fire(e);
                    e.ev = Ev.Cast;
                    Fire(e);
                    Push(new Rest { kind = Rest.Spell, x = c, e = e });
                    if (stopped) { stopped = false; break; }
                    if (h.card > 0 && d.School == Db.FEL) x.k[K.Fel]++;
                    if (h.With(C.TIME_211t1te) || h.With(C.JAIL_123e)) Push(new Rest { kind = Rest.Run, x = c, f = (s, y) =>
                        s.RunSpell(y, Db.D[y.card]) });
                    RunSpell(c, d);
                    break;
                }
                case Def.WEAPON:
                    e.ev = Ev.PlayCard; Fire(e); Equip(me, h.card, h); c.host = Host.Weapon; c.id = x.wId;
                        Push(new Rest { kind = Rest.Other, x = c, e = e });
                    {
                        var cry = c.combo && d.Combo != null ? d.Combo : d.Cry;
                        if (cry != null)
                        {
                            if (CryTwice(me) && d.HasCry) Push(new Rest { kind = Rest.Run, x = c, f = cry });
                            cry(this, c);
                        }
                    }
                    break;
                case Def.HERO:
                    e.ev = Ev.PlayCard; Fire(e); Become(me, h.card); Push(new Rest { kind = Rest.Other, x = c, e = e });
                    {
                        var cry = d.ChooseOne && Library.Branch(d, sub) is { } part && part != d ? part.Cry ?? part.Cast : d.Cry;
                        if (cry != null) { if (CryTwice(me)) Push(new Rest { kind = Rest.Run, x = c, f = cry }); cry(this, c); }
                    }
                    break;
            }
        }
        /// Kindred: a minion that shares a type with this one, or a spell of its school, was played on this player's last turn.
        internal bool Kindred(int side, short card)
        {
            var q = p[side];
            var a = Db.D[card];
            for (int i = q.lastAt; i < q.turnAt && i < q.nplay; i++)
            {
                if (q.play[i] <= 0) continue;
                var b = Db.D[q.play[i]];
                if (a.Type != b.Type) continue;
                if (a.Type == Def.MINION && a.Races != 0 && b.Races != 0 && ((a.Races & b.Races) != 0 || a.Is(Db.ALL) || b.Is(Db.ALL))
                    || a.Type == Def.SPELL && a.School >= 1 && a.School <= 7 && a.School == b.School) return true;
            }
            return false;
        }
        internal bool stopped;      // a Cast trigger may set it: the spell is countered
        internal bool CryTwice(int side) => ((p[side].afl) & Db.USED) != 0;     // an aura sets it with s.p[side].afl |= Db.USED
        /// The body of a spell, also for spells cast by other cards.
        private void RunSpell(Ctx c, Def d)
        {
            if (d.Secret || d.Quest || d.Sigil || d.Turns > 0
                && d.Cast == null) { AddFx(c.side, c.card, d.Turns, c.held.d, c.held.d2, c.id); d.Cast?.Invoke(this, c); return; }
            var part = d.ChooseOne ? Library.Branch(d, c.sub) : d;
            var f = c.combo && part.Combo != null ? part.Combo : part.Cast;
            f?.Invoke(this, c);
        }
        // ---- Rewind -----------------------------------------------------------------------------------------------------
        internal const int RewindAsk = -99;
        internal Sim back;
        private int backAct, backUsed;
        /// Once a Rewind card is done, its player may take everything back once and have it happen again with new luck.
        private void OfferRewind()
        {
            var h = back.p[back.cur].h[SrcOf(backAct)];
            if (winner >= 0 || backUsed >= (TypeOf(backAct) == PLAY ? Db.D[h.card].Rewinds : 1)) { back = null; backUsed = 0; return; }
            npick = 0;
            Offer(C.TIME_000tb);
            Offer(C.TIME_000ta);
            pend = new Ctx { side = cur, card = h.card, stage = RewindAsk };
        }
        private void Rewind(bool yes)
        {
            npick = 0;
            var b = back;
            int act = backAct, used = backUsed + 1;
            back = null;
            if (!yes) { backUsed = 0; return; }
            ulong luck = rng;
            CopyFrom(b);
            rng = luck;
            back = b;
            backAct = act;
            backUsed = used;
            if (TypeOf(act) == PLAY)
            {
                ref Held h = ref p[cur].h[SrcOf(act)];
                if (Library.Rewound.TryGetValue(h.card, out short next))
                {
                    h.card = next;
                    var kept = new Sim();
                    kept.CopyFrom(this);
                    kept.back = null;
                    back = kept;
                }
            }
            Do(act);
        }
        private void UsePower(int me, bool second, int target)
        {
            var x = p[me];
            short card = second ? x.power2 : x.power;
            var d = Db.D[card];
            if (d.Rewinds > 0 && back == null)
            {
                back = new Sim();
                back.CopyFrom(this);
                backAct = Act(POWER, second ? 1 : 0, Pack(target));
            }
            int cost = PowerCost(me, second);
            PayFor(me, cost, d.Pay);
            if (second) x.power2Uses++; else x.powerUses++;
            x.k[K.Powers]++;
            x.k[K.PowersTurn]++;
            var c = new Ctx { side = me, id = Hero(me), card = card, target = target, host = Host.Power, paid = cost };
            Push(new Rest { kind = Rest.Power, x = c, e = new Evt { ev = Ev.Power, side = me, card = card, other = target } });
            if (d.Written && Library.Again(this, me)) Push(new Rest { kind = Rest.Run, x = c,
                    f = (s, y) => { s.Settle(); if (s.winner < 0 && (y.target <= 0 || s.Alive(y.target))) Db.D[y.card].Use(s, y); } });
            d.Use(this, c);
        }
        private void UseSlot(int me, int i, int target, int sub)
        {
            ref Min m = ref p[me].b[i];
            var d = Db.D[m.card];
            var part = sub > 0 ? Library.Branch(d, sub) : d;
            var c = new Ctx { side = me, id = m.id, card = m.card, target = target, pos = i, sub = sub, host = Host.Min };
            if (m.Minion)
            {
                m.d2 |= 1 << sub;
                m.fl |= Db.USED;
                Push(new Rest { kind = Rest.Titan, x = c });
                (part.Use ?? part.Cast)(this, c);
                return;
            }
            c.n = m.hp;
            Push(new Rest { kind = Rest.Location, x = c });
            if (d.AimOf == null) m.atkN = 1;
            c.m = m.d;
            if ((d.RoomFirst || d.RoomOf != null && d.RoomOf(m.d)) && m.hp == 1) RemoveAt(me, i);
            d.Use(this, c);
        }

        // ---- turns ------------------------------------------------------------------------------------------------------
        internal void EndTurn()
        {
            int me = cur;
            Fire(new Evt { ev = Ev.TurnEnd, side = me });
            Settle();
            if (winner >= 0) return;
            Tick(me, 1);
            Tick(1 - me, 3);
            Settle();
            if (winner >= 0) return;
            var x = p[me];
            for (int i = x.nh - 1; i >= 0; i--) if (i < x.nh && x.h[i].Is(Held.TEMP)) Discard(me, i);  // may join two halves
            for (int k = 0; k < K.n; k++) if (K.Reset[k] == K.OwnEnd) x.k[k] = 0;
            Library.EndOfTurn(this, me);
            for (int s = 0; s < 2; s++) for (int i = p[s].nx - 1; i >= 0; i--)
                if (Db.D[p[s].fx[i].code].Brief) RemoveFxAt(s, i);
            for (int s = 0; s < 2; s++)
            {
                var q = p[s];
                q.tmp = 0;
                q.tfl = 0;
                q.wTmp = 0;
                q.wtFl = 0;
                for (int i = 0; i < q.nb; i++) { q.b[i].tmp = 0; q.b[i].tfl = 0; }
                for (int i = 0; i < q.nh; i++) { q.h[i].tmod = 0; q.h[i].st &= unchecked((ushort)~Held.PAYHP); }
            }
            for (int i = 0; i < x.nb; i++) if ((x.b[i].fl & Db.FROZEN) != 0 && x.b[i].atkN == 0
                && (x.b[i].fl & Db.SICK) == 0) x.b[i].fl &= ~Db.FROZEN;
            if ((x.fl & Db.FROZEN) != 0 && x.atkN == 0) x.fl &= ~Db.FROZEN;
            Refresh();
            Settle();
            if (winner >= 0) return;
            if (x.extraTurns > 0) { x.extraTurns--; StartTurn(me); } else StartTurn(1 - me);
        }
        internal void StartTurn(int me)
        {
            turn++;
            cur = me;
            if (turn >= 90) { winner = 2; return; }
            var x = p[me];
            var y = p[1 - me];
            for (int k = 0; k < K.n; k++) { if (K.Reset[k] == K.Turn) x.k[k] = y.k[k] = 0; else if (K.Reset[k] == K.OwnTurn) x.k[k] = 0; }
            x.lastAt = x.turnAt;
            x.turnAt = x.nplay;
            x.deadAt = x.ndead;
            y.deadAt = y.ndead;
            if (x.crystals < x.cap) x.crystals++;
            x.locked = x.owed;
            x.owed = 0;
            x.mana = Math.Max(0, x.crystals - x.locked);
            x.powerUses = x.power2Uses = 0;
            x.atkN = 0;
            y.atkN = 0;
            for (int i = 0; i < x.nb; i++)
            {
                ref Min m = ref x.b[i];
                m.fl &= ~(Db.SICK | Db.USED);
                if (m.atkN > 0) m.atkN--;
                if (m.Minion) m.atkN = 0;
            }
            for (int i = 0; i < y.nb; i++) if (y.b[i].Minion) y.b[i].atkN = 0;
            for (int i = 0; i < x.nh; i++) if (x.h[i].Is(Held.PREPARING)) x.h[i].st &= unchecked((ushort)~Held.PREPARING);
            Refresh();
            for (int i = 0; i < x.nb; i++) if ((x.b[i].fl & Db.DORMANT) != 0 && x.b[i].sleep > 0 && x.b[i].sleep < 255
                && --x.b[i].sleep == 0) Awaken(x.b[i].id);
            Tick(me, 4);
            if (winner >= 0) return;
            Fire(new Evt { ev = Ev.TurnStart, side = me });
            Tick(me, 2);
            Settle();
            if (winner >= 0) return;
            bool draws = true;
            for (int i = 0; i < x.nb; i++) if (x.b[i].Text && Db.D[x.b[i].card].NoTurnDraw) draws = false;
            if (draws && x.nd > 0) for (int i = 0; i < x.nx; i++) if (Db.D[x.fx[i].code].TurnDraw is { } instead)
            {
                draws = false;
                instead(this, new Ctx { side = me, id = x.fx[i].id, card = x.fx[i].code, host = Host.Fx });
                break;
            }
            if (draws) DrawOne(me);
            Settle();
        }
        private void Tick(int side, byte clock)
        {
            var x = p[side];
            for (int i = 0; i < x.nx; i++)
            {
                var d = Db.D[x.fx[i].code];
                if (d.Clock != clock || x.fx[i].code == 0 || x.fx[i].turns <= 0
                    || --x.fx[i].turns > 0) continue;
                var f = x.fx[i];
                RemoveFxAt(side, i--);
                d.Expire?.Invoke(this,
                    new Ctx { side = side, id = f.id, card = f.code, n = f.d, m = f.d2, host = Host.None, auto = true });
            }
        }
        /// Start of the first turn, after the mulligan.
        internal void Begin() { StartOfGame(); StartTurn(first); }
        internal void StartOfGame()
        {
            for (int s = 0; s < 2; s++)
            {
                int side = s == 0 ? first : 1 - first;
                var x = p[side];
                for (int pass = 0; pass < 2; pass++) for (int i = 0; i < (pass == 0 ? x.nh : x.nd); i++)
                {
                    var h = pass == 0 ? x.h[i]
                        : x.d[i];
                    if (h.card > 0 && Db.D[h.card].Start is { } f) f(this,
                        new Ctx { side = side, id = h.id, card = h.card, auto = true, held = h, host = pass == 0 ? Host.Hand : Host.Deck });
                }
            }
        }
    }
}
