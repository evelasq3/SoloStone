namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;
    using Race = SabberStoneCore.Enums.Race;

    /// Neutral cards of today's pool, second part.
    internal static class PoolNeutralB
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static void Get(Sim s, int side, in OfflinePoolFilter filter, short source)
        {
            short c = s.Random(filter, side, source, PoolDestination.Hand);
            if (c > 0) s.ToHand(side, c);
        }
        private static Ids HandMinions(Sim s, int side)
        {
            var l = new Ids();
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) l.Add(q.h[i].id);
            return l;
        }
        private static int RandomHandMinion(Sim s, int side)
        {
            var q = s.p[side];
            int n = 0, at = -1;
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION && s.Roll(++n) == 0) at = i;
            return at;
        }
        private static bool SharesType(Def a, Def b)
        {
            if (a.Type == Def.MINION && b.Type == Def.MINION)
                return a.Races != 0 && b.Races != 0 && ((a.Races & b.Races) != 0 || a.Is(ALL) || b.Is(ALL));
            return a.Type == Def.SPELL && b.Type == Def.SPELL && a.School >= 1 && a.School <= 7 && a.School == b.School;
        }

        // Eight Bonus Effects, in the engine's order.
        private static readonly ulong[] Bonus = { TAUNT, WINDFURY, DIVINE, POISON, ELUSIVE, RUSH, LIFESTEAL, REBORN };

        // The step at which the current turn began: cards that came to a hand since then have born >= it (Rat Burglar).
        private static readonly int TurnBegan = K.NewNote("turn began at step", K.Game, null);

        internal static void Register()
        {
            // ---- after / at the end of turn ------------------------------------------------------------------------------
            Card("EDR_254").On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && e.n > 0 && s.On(x.id)) s.Buff(x.id, e.n, 0); });

            var sprite = Card("EDR_469");
            sprite.ActiveAlways = true;
            sprite.On(Ev.Power, (s, x, e) => { if (e.side == x.side && s.On(x.id) && (s.M(x.id).fl & DORMANT) != 0) s.Awaken(x.id); });

            Card("EDR_470").On(Ev.Power, (s, x, e) => { if (e.side == x.side) s.Buff(x.id, 0, 2); });

            Card("EDR_484").On(Ev.Death, (s, x, e) => { if (e.who != x.id && s.On(x.id)) s.Buff(x.id, s.corpse.Attack, 0); });

            Card("EDR_495").OnDeath((s, x) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    int side = k == 0 ? x.side : 1 - x.side, at = RandomHandMinion(s, side);
                    if (at >= 0) { ref Held h = ref s.p[side].h[at]; h.atk = (short)Math.Max(h.atk - 2, -D[h.card].Atk); }
                }
            });

            Card("EDR_530").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side == x.side) Get(s, x.side, OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 4), x.card);
            });
            Card("EDR_572").OnDeath((s, x) =>
            {
                var got = new int[2];
                for (int i = 0; i < 2; i++) got[i] = s.DrawWhere(x.side, h => D[h.card].Is(DRAGON));
                foreach (int id in got) if (id != 0 && s.HandSlot(x.side, id) >= 0) s.H(x.side, id).mod--;
            });
            Card("EDR_849").On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || !s.On(e.who) || !s.Alive(e.who) || s.SideOf(e.who) != x.side) return;
                int slot = s.SlotOf(e.who);
                ref Min m = ref s.M(e.who);
                if (!m.Here) return;
                ulong has = m.fl | m.tfl | m.afl;
                if ((has & MEGA) != 0) has |= WINDFURY;
                var l = new ulong[8];
                int n = 0;
                foreach (ulong k in Bonus)
                    if ((has & k) == 0 && (k != RUSH || s.cur == x.side && m.atkN == 0 && !s.CanAttack(x.side, slot))) l[n++] = k;
                if (n == 0) return;
                ulong got = l[s.Roll(n)];
                m.fl |= got;
                if (got == REBORN) m.fl &= ~WASREBORN;
                s.Refresh();
            });
            Card("EDR_861").OnDeath((s, x) => { s.Ramp(x.side, 1, false); s.Ramp(1 - x.side, 1, false); });
            // The new cards are not seen by their owner: Bridge.Unshown needs "EDR_873" (a core file).
            Card("EDR_873").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var filter = new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DRUID);
                for (int i = 0; i < q.nd; i++)
                {
                    if (q.d[i].card <= 0 || D[q.d[i].card].Cls != NEUTRAL) continue;
                    short c = s.Random(filter, x.side, x.card, PoolDestination.Transform);
                    if (c == 0) continue;
                    int id = q.d[i].id;
                    q.d[i] = Sim.Fresh(c, (ushort)(Held.NEW | (q.d[i].st & Held.START)));
                    q.d[i].id = id;
                }
            });
            Card("EDR_942").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Key(Sim.Hero(x.side), DIVINE); });
            Bridge.TurnCosts.Add(Of("EDR_950e"));
            Card("EDR_950").OnPlay((s, x) =>
            {
                int id = s.DrawOne(x.side);
                if (id != 0 && s.HandSlot(x.side, id) >= 0) s.H(x.side, id).tmod--;
            });

            Card("EDR_978").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nd >= Side.DeckMax) return;
                var h = Sim.Fresh(x.card);
                h.fix = 1;
                s.IntoDeck(x.side, h, true);
                var last = q.d[q.nd - 1];
                Array.Copy(q.d, 0, q.d, 1, q.nd - 1);
                q.d[0] = last;
            });
            Card("EDR_999").OnPlay((s, x) => Get(s, x.side, OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC), x.card));

            Card("END_034").OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                var l = s.Living(s.Mins(foe));
                if (l.Any) s.Destroy(s.Any(l));
                var places = new Ids();
                var q = s.p[foe];
                for (int i = 0; i < q.nb; i++) if (!q.b[i].Minion && q.b[i].hp > 0 && (q.b[i].fl & DEAD) == 0) places.Add(q.b[i].id);
                if (places.Any) s.Destroy(s.Any(places));
                if (q.wCard > 0) q.wDur = 0;
            });
            Card("END_035").OnPlay((s, x) => { if (s.p[x.side].nd == 0) s.Mill(1 - x.side, 5); });
            Card("END_037").OnPlay((s, x) =>
            {
                var filter = OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON);
                for (int n = s.Room(x.side); n > 0 && s.Room(x.side) > 0 && s.winner < 0; n--)
                {
                    short c = s.Random(filter, x.side, x.card, PoolDestination.Summon);
                    if (c == 0) break;
                    s.Summon(x.side, c);
                }
                s.Mend(x, Sim.Hero(x.side), s.p[x.side].maxHp);
                s.p[1 - x.side].extraTurns++;
            });
            // The engine queues the next turns on the game (count in tag 32200, owners from tag 40000): the enemy's two, then the own one.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                int queued = 0;
                while (queued < g[(Tag)32200] && g[(Tag)(40000 + queued)] == c.Id) queued++;
                if (queued > 0) side.extraTurns = c == g.CurrentPlayer ? queued : queued - 1;
            });
            Card("FIR_940").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var costs = new int[Side.HandMax + 1];
                for (int i = 0; i < q.nh; i++)
                {
                    if (q.h[i].card <= 0) return;
                    costs[i] = s.Cost(x.side, i);
                    for (int k = 0; k < i; k++) if (costs[k] == costs[i]) return;
                }
                for (int i = 0; i < q.nh; i++) q.h[i].mod -= 2;
            });
            Card("JAIL_007").OnDeath((s, x) => s.HurtAll(x, s.Foes(x.side), 2));
            Card("JAIL_101").OnPlay((s, x) =>
            {
                int t = x.target;
                if (!s.On(t) || !s.On(x.id)) return;
                ref Min v = ref s.M(t);
                ulong has = v.fl | v.tfl | v.afl;
                if ((has & MEGA) != 0) has |= WINDFURY;
                ulong got = 0;
                int n = 0;
                foreach (ulong k in Bonus) if ((has & k) != 0) { got |= k; n++; }
                if (n == 0) return;
                v.fl &= ~got;
                v.tfl &= ~got;
                if ((got & WINDFURY) != 0) v.fl &= ~MEGA;
                ref Min me = ref s.M(x.id);
                me.fl |= got;
                if ((got & REBORN) != 0) me.fl &= ~WASREBORN;
                s.Buff(x.id, n, n);
                s.Refresh();
            });

            Card("JAIL_204").WithCost((Sim s, int side, ref Held h) => s.Mins(0).n + s.Mins(1).n == 0
                ? 2 - (Sim.Printed(h) + h.mod + h.tmod) : 0);

            // Rat Burglar: what came into the other hand during this turn.
            Library.Rule(Ev.TurnStart, (s, x, e) => { s.step++; s.p[0].k[TurnBegan] = s.p[1].k[TurnBegan] = s.step; });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                side.k[TurnBegan] = 0;
                var history = g.HistoryFacts.Query;
                for (int i = 0; i < side.nh && i < c.HandZone.Count; i++)
                {
                    var entry = Bridge.Entry(history, c.HandZone[i].Id);
                    side.h[i].born = entry != null && entry.ControllerId == c.Id && entry.Turn == g.Turn ? 0 : -1;
                }
            });
            Card("JAIL_205").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int foe = 1 - x.side;
                var q = s.p[foe];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].born >= q.k[TurnBegan]) l.Add(q.h[i].id);
                foreach (int id in l)
                {
                    int i = s.HandSlot(foe, id);
                    if (i < 0) continue;
                    var h = q.h[i];
                    s.RemoveHand(foe, i);
                    h.st &= unchecked((ushort)~(Held.PUB | Held.START));
                    h.st |= Held.NEW;
                    s.ToHand(x.side, h);
                    s.Join(foe);
                }
            });

            Card("JAIL_447").OnDeath((s, x) => s.ToHand(x.side, Of("JAIL_447t")));
            Card("JAIL_447t").OnCast((s, x) => s.Buff(x.target, 4, 4, RUSH));

            // Jailbird: every Prepare while it is held takes off as much as the prepared card lost.
            Card("JAIL_453").InHand(Ev.Prepared, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int i = s.HandSlot(x.side, x.id);
                if (i >= 0) s.p[x.side].h[i].mod -= (sbyte)(e.n + 1);
            });

            Card("JAIL_456").OnPlay((s, x) => { if (s.p[x.side].nd >= 25) s.Draw(x.side); });
            Card("JAIL_459").WithAura((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].Here) s.Lend(q.b[i].id, 0, 0, POISON);
            });

            Card("JAIL_460").OnDeath((s, x) => Get(s, x.side, OfflinePoolFilter.Random(type: CardType.WEAPON), x.card));
            Card("JAIL_462").OnPlay((s, x) =>
            {
                int a = s.DrawOne(x.side), b = s.DrawOne(x.side);
                bool Minion(int id) => id != 0 && s.HandSlot(x.side, id) >= 0 && D[s.H(x.side, id).card].Type == Def.MINION;
                if (Minion(a) && Minion(b) && s.On(x.id)) s.Key(x.id, CHARGE);
            });
            // Alarm-o-Matic: a fresh card goes to the other hand, the minion from there comes out in its place.
            Card("JAIL_502").On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id) || !s.Alive(x.id)) return;
                int foe = 1 - x.side, at = RandomHandMinion(s, foe);
                if (at < 0) return;
                var q = s.p[foe];
                var h = q.h[at];
                var bot = Sim.Fresh(x.card);
                bot.id = x.id;
                bot.born = s.step;
                int slot = s.SlotOf(x.id);
                s.Vanish(x.id);
                q.h[at] = bot;
                s.Put(x.side, s.Body(h.card, h), slot);
                s.Join(foe);
            });
            // Gullible Guard lets its player say Sorry: nothing on the board.
            Card("JAIL_703").OnDeath((s, x) => { });
            Card("JAIL_718").On(Ev.Cast, (s, x, e) => { if (e.side == x.side) s.Draw(x.side); });
            // Togwaggle: one pool, the player gets as many back as it had, each in the slot of a card it gave away.
            Card("JAIL_852").OnPlay((s, x) =>
            {
                var a = s.p[x.side];
                var b = s.p[1 - x.side];
                int na = a.nh, nb = b.nh;
                if (na == 0 || nb == 0) return;
                var pool = new int[2 * (Side.HandMax + 1)];
                int n = na + nb;
                for (int i = 0; i < n; i++) pool[i] = i;
                for (int i = 0; i < na; i++) { int j = i + s.Roll(n - i); (pool[i], pool[j]) = (pool[j], pool[i]); }
                var stays = new bool[Side.HandMax + 1];
                for (int i = 0; i < na; i++) if (pool[i] < na) stays[pool[i]] = true;
                for (int i = 0, k = 0; i < na; i++)
                {
                    if (stays[i]) continue;
                    while (k < na && pool[k] < na) k++;
                    if (k >= na) break;
                    int o = pool[k++] - na;
                    var h = a.h[i];
                    var t = b.h[o];
                    h.born = t.born = s.step;
                    a.h[i] = t;
                    b.h[o] = h;
                }
                s.Join(x.side);
                s.Join(1 - x.side);
            });
            Card("JAIL_883").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (s.On(x.id))
                {
                    ref Min m = ref s.M(x.id);
                    m.fl = m.fl & ~WASREBORN | REBORN;
                }
            });

            Zuramat();

            Card("CS2_029").OnCast((s, x) => s.Zap(x, x.target, 6));
            // Captured Archmage: the fifth one to die casts Fireball, and every one after it.
            Card("JAIL_974").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                for (int i = 0; i < q.ndead; i++) if (q.dead[i] == x.card) n++;
                if (x.dead) n--;
                if (n < 4) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.CastFor(x.side, Of("CS2_029"), s.Any(l));
            });
            Card("JAIL_986").OnPlay((s, x) =>
            {
                var pool = s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL), x.side, x.card);
                short got = 0;
                int n = 0, mana = s.p[x.side].mana;
                foreach (short c in pool) { var h = Sim.Fresh(c); if (s.Cost(x.side, ref h) <= mana && s.Roll(++n) == 0) got = c; }
                if (s.nhint > 0 && s.Roll(16) != 0)
                {
                    int k = 0;
                    for (int i = 0; i < s.nhint; i++)
                    {
                        short c = s.hint[i];
                        if (Array.IndexOf(pool, c) < 0) continue;
                        var h = Sim.Fresh(c);
                        if (s.Cost(x.side, ref h) <= mana && s.Roll(++k) == 0) got = c;
                    }
                }
                if (got > 0) s.ToHand(x.side, Sim.Fresh(got, (ushort)(Held.NEW | Held.TEMP)));
            });
            Card("TIME_002").OnPlay((s, x) =>
            {
                var f = new OfflinePoolFilter(classMode: PoolClassMode.Exact,
                    exactClass: (CardClass)s.p[x.side].cls, type: CardType.SPELL);
                for (int i = 0; i < 2; i++) Get(s, x.side, f, x.card);
            });
            Card("TIME_004").OnPlay((s, x) => { var l = s.Living(s.Foes(x.side)); if (l.Any) s.Hurt(x, s.Any(l), 7); });
            short pending = Of("TIME_024e2");
            Card("TIME_024").OnPlay((s, x) => { if (s.On(x.id)) s.M(x.id).Gain(pending); });
            Card("TIME_024e2").On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id)) return;
                s.M(x.id).Drop(pending);
                s.SetStats(x.id, Sim.Endless);
            });

            Card("TIME_035").OnDeath((s, x) => Get(s, x.side, OfflinePoolFilter.Random(keyword: (Tag)3934), x.card));
            Card("TIME_040").OnDeath((s, x) => Get(s, x.side,
                OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, maxCost: 5, scope: PoolScope.Past), x.card));
            Forefather();
            Card("TIME_046").Done();
            Card("TIME_048").OnPlay((s, x) => { int n = s.p[x.side].k[Hard.Turns]; if (n > 0) s.Buff(x.id, 0, n); });

            Card("TIME_049").On(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) Become(s, x, 5); });
            Card("TIME_055").On(Ev.Damage, (s, x, e) => { if (e.who == x.id) Become(s, x, 7); });
            Card("TIME_050").On(Ev.Damage, (s, x, e) =>
            {
                if (e.who != x.id || !s.Alive(x.id)) return;
                ref Min m = ref s.M(x.id);
                int atk = m.Attack, hp = m.hp;
                s.SetStats(x.id, hp, atk);
            });

            Card("TIME_051").OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, s.M(x.id).Attack, 0); });

            Card("TIME_052").OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, scope: PoolScope.Past),
                    x.side, x.card);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });
            Card("TIME_054").On(Ev.TurnEnd, (s, x, e) => s.ToHand(e.side, GAME_005));
            Card("TIME_057").OnPlay((s, x) =>
            {
                // The engine takes off every enchantment that only changes the cost, and the Double Battlecry gift, which changes nothing.
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++)
                    {
                        ref Held h = ref q.h[i];
                        h.mod = 0;
                        h.tmod = 0;
                        h.fix = -1;
                        for (int k = 0; k < 3; k++) if (h.E(k).code == EDR_100t7e) h.E(k) = default;
                    }
                }
            });

            Card("TIME_059").OnPlay((s, x) =>
            {
                int at = s.On(x.id) ? s.SlotOf(x.id) + 1 : s.p[x.side].nb;
                s.Summon(x.side, x.card, at);
                s.Summon(x.side, x.card, at + 1);
            });
            Sim.BeforeAny = true;
            Card("TIME_060").On(Ev.Shield, (s, x, e) => { if (e.n == -1 && e.who == x.id) s.amount *= 2; });
            Card("TIME_061").OnPlay((s, x) => Array.Reverse(s.p[x.side].d, 0, s.p[x.side].nd));
            Card("TIME_062").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Is(DRAGON)) { if (s.On(x.id)) s.Key(x.id, TAUNT | DIVINE); return; }
            });
            Nozdormu();
            Card("TIME_100").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) { q.h[i].atk++; q.h[i].hp++; }
            });

            Card("TIME_101").On(Ev.Shatter, (s, x, e) => { if (e.side == x.side) s.HurtAll(x, s.Mins(1 - x.side), 2); });
            short metaphysical = Of("TIME_102e");
            Card("TIME_102").OnPlay((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8), x.side, x.card,
                    PoolDestination.Hand);
                if (c == 0) return;
                var h = Sim.Fresh(c);
                h.Gain(metaphysical);
                s.ToHand(x.side, h);
            });
            Card("TIME_102e").InHand(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int i = s.HandSlot(x.side, x.id);
                if (i >= 0) s.p[x.side].h[i].mod--;
            });
            Chromie();
            Card("TIME_428").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side == x.side) foreach (int id in s.Mins(x.side, x.id)) s.Buff(id, 0, 1);
            });

            Card("TIME_434").OnDeath((s, x) =>
            {
                int shadow = s.Summon(x.side, Of("TIME_434t"), s.Right(x));
                if (shadow == 0) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any && s.On(shadow)) s.Fight(shadow, s.Any(l), false);
            });
            Card("TIME_720").OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 0, s.M(x.id).hp); });

            Card("TIME_EVENT_300").OnDeath((s, x) => s.Summon(x.side, Of("CORE_NEW1_021"), s.Right(x)));
            Card("TIME_EVENT_301").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int times = 1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                    && D[q.h[i].card].Is(DRAGON)) times++;
                for (int k = 0; k < times && s.winner < 0; k++)
                {
                    var l = new Ids();
                    foreach (int id in s.AllMinions(x.side)) if (id != x.id && s.Alive(id)) l.Add(id);
                    if (!l.Any) break;
                    s.Destroy(s.Any(l));
                    s.Settle();
                }
            });
            // Welcome Home! targets a location on either side. Unaimed casts choose among those locations.
            short resident = Of("TIME_EVENT_997e");
            Card("TIME_EVENT_997").Aims(Def.Mine | Def.Foe | Def.Locations | Def.Must, (s, side, id) => CanReopen(s, id))
                .OnCast((s, x) =>
                {
                    int target = x.target;
                    if (target == 0)
                    {
                        var locations = Reopenable(s);
                        if (!locations.Any) return;
                        target = s.Any(locations);
                    }
                    if (!CanReopen(s, target)) return;
                    ref Min m = ref s.M(target);
                    m.atkN = 0;
                    m.Gain(resident);
                });
            Card("TIME_EVENT_997e").OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(CardType.MINION, 3, 3), x.side, resident);
                if (c > 0) s.Summon(x.side, c, Math.Min(x.pos, s.p[x.side].nb));
            });

            Card("TLC_101").WithAura((s, x) => { if (s.M(x.id).hp < s.M(x.id).max) s.Lend(x.id, 3); });

            Torga();
            Card("TLC_107").OnPlay((s, x) => { if (s.Kindred(x.side, x.card) && s.On(x.id)) s.Key(x.id, RUSH); })
                .On(Ev.Attack, (s, x, e) =>
                {
                    if (e.who != x.id || e.other == 0) return;
                    s.Hurt(x, e.other, 3);
                    if (e.other > 0 && s.M(e.other).hp <= 0) { s.Destroy(e.other); s.M(x.id).atkN++; }
                });
            Card("TLC_109").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nd == 0) return;
                int at = s.ordered ? q.nd - 1 : s.Roll(q.nd);
                var h = q.d[at];
                if (h.card <= 0) return;
                var rarity = (Rarity)D[h.card].Rarity;
                if (h.Is(Held.START)) q.See(h.card);
                s.RemoveDeck(x.side, at);
                if (rarity == Rarity.COMMON || rarity == Rarity.RARE || rarity == Rarity.EPIC || rarity == Rarity.LEGENDARY) s.Discover(x,
                    s.Pool(OfflinePoolFilter.Discover(rarity: rarity), x.side, x.card));
            });

            // Choose one of the old Adapt options.
            short[] stego = { Of("UNG_999t6"), Of("UNG_999t13"), Of("UNG_999t14") };
            Card("TLC_242").OnPlay((s, x) => s.Ask(x, 0, stego)).OnPick((s, x, i) =>
            {
                if (!s.On(x.id)) return;
                if (s.pick[i] == stego[0]) s.Key(x.id, TAUNT); else if (s.pick[i] == stego[1]) s.Key(x.id, POISON); else s.Buff(x.id, 1, 1);
            });
            short[] ptera = { Of("UNG_999t10"), Of("UNG_999t5"), Of("UNG_999t7") };
            short hidden = Of("UNG_999t10e");
            Card("TLC_246").OnPlay((s, x) => s.Ask(x, 0, ptera)).OnPick((s, x, i) =>
            {
                if (!s.On(x.id)) return;
                if (s.pick[i] == ptera[1]) s.Key(x.id, ELUSIVE); else if (s.pick[i] == ptera[2]) s.Key(x.id, WINDFURY);
                    else s.Buff(x.id, 0, 0, STEALTH, hidden);
            });
            D[hidden].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id)) return;
                ref Min m = ref s.M(x.id);
                m.Drop(hidden);
                m.fl &= ~STEALTH;
            });
            foreach (short c in stego) D[c].Done();
            foreach (short c in ptera) D[c].Done();

            Card("TLC_243").OnPlay((s, x) => { if (s.Kindred(x.side, x.card) && s.On(x.id)) s.BuffTurn(x.id, 0, IMMUNE); });

            Card("TLC_244").OnDeath((s, x) => { int at = RandomHandMinion(s, 1 - x.side); if (at >= 0) s.p[1 - x.side].h[at].mod -= 2; });
            Illusionist();
        }

        private static bool CanReopen(Sim s, int id) => s.On(id) && CanReopen(s.M(id));

        private static bool CanReopen(in Min m) => (m.fl & LOCATION) != 0 && m.hp > 0 && (m.fl & DEAD) == 0;

        private static Ids Reopenable(Sim s)
        {
            var l = new Ids();
            for (int side = 0; side < 2; side++)
            {
                var q = s.p[side];
                for (int i = 0; i < q.nb; i++) if (CanReopen(q.b[i])) l.Add(q.b[i].id);
            }
            return l;
        }

        /// Transforms a minion that stays where it is, as ready as it was.
        private static void Become(Sim s, Ctx x, int cost)
        {
            if (!s.On(x.id) || !s.Alive(x.id)) return;
            short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost), x.side, x.card,
                    PoolDestination.Transform);
            if (c == 0) return;
            bool sick = (s.M(x.id).fl & SICK) != 0;
            byte attacks = s.M(x.id).atkN;
            s.Transform(x.id, c);
            if (!s.On(x.id)) return;
            ref Min m = ref s.M(x.id);
            if (!sick) m.fl &= ~SICK;
            m.atkN = attacks;
        }

        // Zuramat's Prison: the discarded cards are kept two to a number (d, d2), on the location and then on Zuramat.
        private static void Keep(ref int d, ref int d2, short card)
        {
            int cardIndex = card;
            if ((d & 0xFFFF) == 0) d |= cardIndex;
            else if (d >> 16 == 0) d |= cardIndex << 16;
            else if ((d2 & 0xFFFF) == 0) d2 |= cardIndex;
            else if (d2 >> 16 == 0) d2 |= cardIndex << 16;
        }
        private static int Stored(IEntity e, int half)
        {
            var l = PayloadRules.Entries(e, 126497);
            int n = 0;
            for (int i = 0; i < 2 && half * 2 + i < l.Length; i++) n |= Db.Of(l[half * 2 + i].Card) << 16 * i;
            return n;
        }
        private static void Zuramat()
        {
            short whisper = Of("JAIL_887t3"), freed = Of("JAIL_887t2");
            // On its last charge the location is off the board before the question, and Zuramat follows the Whisper.
            Card("JAIL_887").NeedsRoom().If((s, side) => s.p[side].nh > 0).Reads(e => Stored(e, 0), e => Stored(e, 1)).OnUse((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (!l.Any) return;
                if (s.On(x.id))
                {
                    ref Min m = ref s.M(x.id);
                    m.atkN = 0;
                    x.m = m.d;
                    x.n = m.d2;
                }
                else x.n = 0;      // gone already: c.m still holds its d, and three charges never fill d2
                s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                short card = s.p[x.side].h[at].card;
                int d = x.m, d2 = x.n;
                Keep(ref d, ref d2, card);
                bool there = s.On(x.id);
                if (there) { ref Min m = ref s.M(x.id); m.d = d; m.d2 = d2; }
                s.Discard(x.side, at);
                int spot = there ? s.SlotOf(x.id) + 1 : Math.Min(x.pos, s.p[x.side].nb);
                int w = s.Room(x.side) > 0
                    ? s.Summon(x.side, whisper, spot) : 0;
                if (!there)
                {
                    int id = s.Summon(x.side, freed, w != 0 ? s.SlotOf(w) + 1 : spot);
                    if (id != 0) { s.M(id).d = d; s.M(id).d2 = d2; }
                }
            }).OnDeath((s, x) =>
            {
                int id = s.Summon(x.side, freed, s.Right(x));
                if (id != 0) { s.M(id).d = x.n; s.M(id).d2 = x.m; }
            });
            Card("JAIL_887t2").Reads(e => Stored(e, 0), e => Stored(e, 1)).On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id)) return;
                var l = new short[4];
                ref Min m = ref s.M(x.id);
                int n = 0;
                for (int k = 0; k < 4; k++) { short c = (short)((k < 2 ? m.d : m.d2) >> 16 * (k & 1)); if (c > 0) l[n++] = c; }
                if (n == 0) return;
                int j = s.Roll(n);
                short card = l[j];
                m.d = m.d2 = 0;
                for (int k = 0; k < n; k++) if (k != j) Keep(ref m.d, ref m.d2, l[k]);
                var d = D[card];
                if (d.Type == Def.SPELL) s.CastFor(x.side, card);
                else if (d.Type == Def.MINION || d.Type == Def.LOCATION) { if (s.Room(x.side) > 0) s.Summon(x.side, card); }
                else if (d.Type == Def.WEAPON) s.Equip(x.side, card);
                else if (d.Type == Def.HERO) s.Become(x.side, card);
            });
        }

        // Futuristic Forefather: one of three is in the enemy hand.
        private static void Forefather()
        {
            Card("TIME_041").OnPlay((s, x) =>
            {
                var foe = s.p[1 - x.side];
                var l = new short[3];
                int n = 0;
                bool Held_(short c)
                {
                    for (int i = 0; i < foe.nh; i++) if (foe.h[i].card > 0
                        && D[foe.h[i].card].Name == D[c].Name) return true;
                    return false;
                }
                bool Taken(short[] had, int got, short c)
                {
                    for (int i = 0; i < got; i++) if (D[had[i]].Name == D[c].Name) return true;
                    return false;
                }
                void Add(short[] into, short c) => into[n++] = c;
                if (foe.nh > 0) { short c = foe.h[s.Roll(foe.nh)].card; if (c > 0) Add(l, c); }
                for (int h = 0; h < s.nhint && n < 3; h++) if (s.hint[h] > 0 && !Taken(l, n, s.hint[h]) && !Held_(s.hint[h])) Add(l,
                    s.hint[h]);
                for (int tries = 0; n < 3 && foe.nd > 0 && tries < 40; tries++)
                {
                    short c = foe.d[s.Roll(foe.nd)].card;
                    if (c > 0 && !Held_(c) && !Taken(l, n, c)) Add(l, c);
                }
                if (n < 3)
                {
                    var pool = s.Pool(OfflinePoolFilter.Random(), x.side, x.card);
                    for (int tries = 0; n < 3 && pool.Length > 0 && tries < 40; tries++)
                    {
                        short c = pool[s.Roll(pool.Length)];
                        if (!Held_(c) && !Taken(l, n, c)) Add(l, c);
                    }
                }
                if (n == 0) return;
                for (int i = n - 1; i > 0; i--) { int j = s.Roll(i + 1); (l[i], l[j]) = (l[j], l[i]); }
                s.Ask(x, 0, First(l, n));
            }).OnPick((s, x, i) =>
            {
                var foe = s.p[1 - x.side];
                string name = D[s.pick[i]].Name;
                for (int k = 0; k < foe.nh; k++) if (foe.h[k].card > 0
                    && D[foe.h[k].card].Name == name) { if (s.On(x.id)) s.Buff(x.id, 0, 4); return; }
            });

        }

        // Timelord Nozdormu: a card of the newest expansion wakes it a turn sooner.
        private static void Nozdormu()
        {
            int newest = Db.Blank().OfflinePools.NewestSetId;
            var isNew = new bool[N];
            for (int i = 1; i < N; i++) if (D[i].Type != Def.ENCH && Cards.FromId(D[i].Id) is { } c) isNew[i] = (int)c.Set == newest
                && c[(Tag)2088] == 0;
            var lord = Card("TIME_063");
            lord.ActiveAlways = true;
            lord.On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || e.card <= 0 || !isNew[e.card] || !s.On(x.id)) return;
                ref Min m = ref s.M(x.id);
                if ((m.fl & DORMANT) == 0 || m.sleep == 0 || m.sleep == 255) return;
                if (--m.sleep == 0) s.Awaken(x.id);
            });

        }

        // Chromie: for every card played, one more copy of it from the deck.
        private static void Chromie()
        {
            var same = new int[N];
            for (int i = 1; i < N; i++) if (Cards.FromId(D[i].Id) is { } c) same[i] = c.Identity;
            Card("TIME_103").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int plays = q.nplay;
                for (int k = 0; k < plays && s.winner < 0; k++)
                {
                    short card = q.play[k];
                    if (card <= 0) continue;
                    int n = 0, at = -1;
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && same[q.d[i].card] == same[card] && s.Roll(++n) == 0) at = i;
                    if (at >= 0) { s.Take(x.side, at); s.Settle(); }
                }
            });
        }

        private static void Torga()
        {
            var kin = new bool[N];
            for (int i = 1; i < N; i++) if (D[i].Type != Def.ENCH
                && Cards.FromId(D[i].Id) is { } c) kin[i] = c[(Tag)4028] == 1;
            Card("TLC_102").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && kin[q.d[i].card]
                    && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                Def first = D[q.d[at].card];
                s.Take(x.side, at);
                if (s.winner >= 0) return;
                s.DrawWhere(x.side, h => SharesType(D[h.card], first));
            });
        }

        // Bloodthistle Illusionist: the Ench's d is 1 on the copy that dies from any damage, n the pair. Only its owner knows.
        private static void Illusionist()
        {
            short mark = Of("EDR_780e1");
            Card("EDR_780").OnPlay((s, x) =>
            {
                if (!s.On(x.id) || s.Room(x.side) == 0) return;
                int copy = s.Copy(x.id, x.side, s.SlotOf(x.id) + 1);
                if (copy == 0) return;
                int which = s.Roll(2);
                if (s.On(x.id)) s.M(x.id).Gain(mark, which == 0 ? 1 : 0, (short)copy);
                if (s.On(copy)) s.M(copy).Gain(mark, which == 1 ? 1 : 0, (short)copy);
            });
            var def = D[mark];
            def.Secretive = true;
            def.Reads(e => e is Enchantment { Target: IPlayable host } && PayloadRules.Entries(host, NativeTailRules.IllusionKey)
                .Any(p => p[PayloadRules.Value] == 1) ? 1 : 0)
                .On(Ev.Damage, (s, x, e) => { if (e.who == x.id && s.D(x) == 1) s.Destroy(x.id); });
            // The enemy's copies: one of each pair, chosen anew in every imagined world. A lone one is the Illusion or not by chance.
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                for (int i = 0; i < q.nb; i++) for (int k = 0; k < 4; k++)
                {
                    if (q.b[i].E(k).code != mark) continue;
                    int pair = q.b[i].E(k).n;
                    int j = i + 1, at = -1;
                    for (; j < q.nb && at < 0; j++) for (int m = 0; m < 4; m++) if (q.b[j].E(m).code == mark
                        && q.b[j].E(m).n == pair && pair != 0) { at = m; break; }
                    bool earlier = false;
                    for (int p = 0; p < i; p++) for (int m = 0; m < 4; m++) earlier |= q.b[p].E(m).code == mark
                        && q.b[p].E(m).n == pair && pair != 0;
                    if (earlier) continue;
                    int first = roll(2);
                    q.b[i].E(k).d = first;
                    if (at >= 0) q.b[j - 1].E(at).d = 1 - first;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nb; i++) for (int k = 0; k < 4; k++)
                {
                    if (side.b[i].E(k).code != mark || !g.IdEntityDic.TryGetValue(side.b[i].id, out var body)) continue;
                    var entry = PayloadRules.Entries(body, NativeTailRules.IllusionKey).FirstOrDefault();
                    side.b[i].E(k).n = (short)(entry?[PayloadRules.Link] ?? 0);
                    if (!see) side.b[i].E(k).d = 0;
                }
            });
        }
    }
}
