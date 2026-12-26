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

    /// Paladin and Priest cards.
    internal static class PaladinPriest
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];

        internal static void Register()
        {
            Spells();
            Minions();
            Auras();
            Others();
        }

        // ---- plain spells -----------------------------------------------------------------------------------------------
        private static void Spells()
        {
            Card("CORE_EX1_197").OnCast((s, x) => { foreach (int id in s.AllMinions(x.side)) if (s.AtkOf(id) >= 5) s.Destroy(id); });
            Card("CATA_308")
                .WithCost((Sim s, int side, ref Held h) => InHand(s, side, h) && ControlsLegendary(s, side) ? 1 - Sim.Printed(h) - h.mod
                : 0)
                .OnCast((s, x) => s.ZapAll(x, s.AllMinions(x.side), 4));
            Card("CAP_801").OnCast((s, x) => { s.Buff(x.target, 2, 3, REBORN | TAUNT); s.M(x.target).fl &= ~WASREBORN; });
            Card("CORE_BT_292").OnCast((s, x) => { s.Buff(x.target, 2, 1); s.Draw(x.side); });
            Card("CORE_EX1_619").OnCast((s, x) => { foreach (int id in s.AllMinions(x.side)) s.SetStats(id, hp: 1); });
            Card("CORE_TRL_307").OnCast((s, x) => { s.Mend(x, x.target, 4); s.Draw(x.side); });
            Card("JAIL_377").OnCast((s, x) =>
            {
                int id = s.DrawOne(x.side);
                if (id != 0 && s.HandSlot(x.side, id) >= 0 && s.Cost(x.side, ref s.H(x.side, id)) <= 2) s.Draw(x.side);
            });
            Card("CORE_CS2_093").OnCast((s, x) => s.ZapAll(x, s.Foes(x.side), 2));
            Card("CORE_CS2_094").OnCast((s, x) => { s.Zap(x, x.target, 3); s.Draw(x.side); });
            Card("CORE_CS1_130").OnCast((s, x) => s.Zap(x, x.target, 3));
            Card("CORE_CS2_004").OnCast((s, x) => { s.Buff(x.target, 0, 2); s.Draw(x.side); });
            Card("JAIL_326").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int atk = s.AtkOf(x.target), hp = s.HpOf(x.target);
                var all = s.AllMinions(x.side);
                var da = new int[16];
                var dh = new int[16];
                for (int i = 0; i < all.n; i++)
                {
                    ref Min m = ref s.M(all[i]);
                    da[i] = atk - m.Attack;
                    dh[i] = hp - (m.max - m.aHp);
                    s.SetStats(all[i], atk, hp);
                }
                // A raised number is a gain to whoever watches for one (a Colossal body and its legs).
                for (int i = 0; i < all.n; i++) if ((da[i] > 0 || dh[i] > 0) && s.On(all[i]))
                {
                    var m = s.M(all[i]);
                    s.Fire(new Evt { ev = Ev.Gain, side = s.SideOf(all[i]), who = all[i], card = m.card, n = Math.Max(0, da[i]),
                        other = Math.Max(0, dh[i]) });
                }
            });
            Card("JAIL_940").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                short got = 0;
                for (int i = 0; i < q.ndead; i++) if (D[q.dead[i]].HasRattle && s.Roll(++n) == 0) got = q.dead[i];
                if (got != 0)
                    D[got].Rattle?.Invoke(s, new Ctx { side = x.side, card = got, pos = q.nb, host = Host.Min, auto = true, dead = true });
            });
            Card("EDR_463").Done();
            Card("EDR_463a").OnCast((s, x) => s.Destroy(x.target));
            Card("EDR_463b").OnCast((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2), x.side, x.card);
                if (c > 0) s.Summon(x.side, c);
            });
            Card("JAIL_941").OnCast((s, x) => { s.Mend(x, x.target, 4); s.ToHand(x.side, Of("JAIL_941t")); });
            Card("JAIL_941t").OnCast((s, x) => s.Zap(x, x.target, 4));
            Card("EDR_476").OnCast((s, x) => { s.ZapAll(x, s.Foes(x.side), 4); s.MendAll(x, s.Friends(x.side), 4); });
            Card("JAIL_913").OnCast((s, x) => s.Buff(x.target, 5, 5, LIFESTEAL));
            Card("MEND_802").OnCast((s, x) => { for (int i = 0; i < 2; i++) s.Summon(x.side, CS2_101t, keys: DIVINE); });
            Card("CORE_UNG_952").OnCast((s, x) => s.Buff(x.target, 2, 6, TAUNT, Of("UNG_952e")));
            Card("UNG_952e").OnDeath((s, x) => s.Summon(x.side, Of("UNG_810"), s.Right(x)));
            Card("CATA_302").OnCast((s, x) =>
            {
                if (s.On(x.target)) { ref Min m = ref s.M(x.target); s.Mend(x, x.target, m.max - m.aHp); }
                s.Draw(x.side);
            });
            // Ritual of Life: the found card stays in hand, a 2/3 copy is summoned.
            Card("DINO_426").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 3, maxCost: 3), x.side, x.card))).OnPick((s, x, i) =>
                {
                    short c = s.pick[i];
                    s.Take(x, i);
                    s.Summon(x.side, c, atk: 2, hp: 3);
                });
            Card("TLC_816").WithCost((Sim s, int side, ref Held h) =>
            {
                if (!InHand(s, side, h)) return 0;
                var q = s.p[side];
                bool mine = side == s.cur;
                int from = mine ? q.lastAt : q.turnAt, to = mine ? q.turnAt : q.nplay;
                for (int i = from; i < to; i++) { var d = D[q.play[i]]; if (d.Type == Def.SPELL && d.School == HOLY) return -2; }
                return 0;
            }).OnCast((s, x) => s.Draw(x.side, 2));
            // Devouring Plague: deaths are processed between the hits.
            Card("CORE_BAR_311").OnCast((s, x) =>
            {
                int n = s.Boost(x, 4);
                for (int i = 0; i < n && s.winner < 0; i++)
                {
                    var l = s.Living(s.Mins(1 - x.side));
                    if (!l.Any) return;
                    s.Hurt(x, s.Any(l), 1);
                    s.Settle();
                }
            });
            Card("TLC_835").OnCast((s, x) => { var q = s.p[x.side]; q.hp = q.maxHp = 40; });
            Card("EDR_251").OnCast((s, x) =>
            {
                s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && h.Is(Held.START));
                s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && !h.Is(Held.START));
            });
            Card("EDR_264").OnCast((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2), x.side, x.card);
                if (c > 0) { int id = s.Summon(x.side, c); if (id != 0) s.Key(id, TAUNT); }
                s.Imbue(x.side);
            });
            Card("CATA_303").OnCast((s, x) => { s.Zap(x, x.target, 5); if (!s.Alive(x.target)) s.Mend(x, Sim.Hero(1 - x.side), 5); });
            Card("TIME_433").OnCast((s, x) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                if (!l.Any) return;
                int id = s.Any(l);
                s.Silence(id);
                s.Destroy(id);
            });
        }

        /// A card's own discount works in the hand only; the deck keeps the plain price.
        private static bool InHand(Sim s, int side, in Held h) => h.id != 0 && s.HandSlot(side, h.id) >= 0;

        private static bool ControlsLegendary(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nb; i++) if ((q.b[i].fl & DORMANT) == 0 && D[q.b[i].card].Legendary) return true;
            if (q.wCard > 0 && D[q.wCard].Legendary) return true;
            // the engine does not look at auras
            for (int i = 0; i < q.nx; i++) { var d = D[q.fx[i].code]; if ((d.Secret || d.Quest) && d.Legendary) return true; }
            return false;
        }

        // ---- minions ----------------------------------------------------------------------------------------------------
        private static void Minions()
        {
            Card("JAIL_912").OnDeath((s, x) =>
            {
                s.Mend(x, Sim.Hero(x.side), 6);
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 6, maxCost: 6), x.side, x.card);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });
            // Kaldorei Priestess: -2 Attack until the other side's (the caster's) turn starts.
            Card("EDR_970").OnPlay((s, x) =>
            {
                short e = Of("EDR_970e");
                foreach (int id in s.Mins(1 - x.side)) s.Buff(id, -2, 0, 0, e);
                s.Imbue(x.side);
            });
            Card("EDR_970e").On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side == x.side) return;
                ref Min m = ref s.M(x.id);
                m.atk += 2;
                m.Drop(Of("EDR_970e"));
            });
            Card("CAP_804").OnPlay((s, x) =>
            {
                if (!s.On(x.target)) return;
                if ((s.M(x.target).fl & REBORN) != 0) s.Copy(x.target, x.side, s.Right(x)); else
                {
                    s.Key(x.target, REBORN);
                    s.M(x.target).fl &= ~WASREBORN;
                }
            });
            // Raith Van Geist: what was reborn waits in the bag as a note.
            Library.Rule(Ev.Summon, (s, x, e) =>
            {
                if (!s.rising || e.who <= 0 || !s.On(e.who)) return;
                ref Min m = ref s.M(e.who);
                if ((m.fl & WASREBORN) == 0) return;
                s.rising = false;
                var h = Sim.Fresh(m.card);
                h.d2 = Library.IsSoldier(m.card) ? m.d2 : 0;
                s.Bag(e.side, CAP_806, h);
            });
            Card("CAP_806").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var raised = new Ids();
                for (int i = 0, n = q.nbag; i < n && s.winner < 0; i++)
                {
                    if (q.bagOf[i] != CAP_806) continue;
                    if (s.Room(x.side) == 0) break;
                    int id = s.Summon(x.side, q.bag[i].card, tier: q.bag[i].d2);
                    if (id != 0) raised.Add(id);
                }
                foreach (int id in raised)
                {
                    if (s.winner >= 0) break;
                    if (!s.Alive(id)) continue;
                    var l = s.Living(s.Mins(1 - x.side));
                    if (!l.Any) break;
                    s.Fight(id, s.Any(l), false);
                }
            });
            Card("EDR_449").OnPlay((s, x) => s.Imbue(x.side));
            Card("JAIL_035").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Classes == 1 << NEUTRAL) return;
                int at = s.Right(x);
                for (int i = 0; i < 2; i++) s.Summon(x.side, x.card, at + i);
            });
            Card("TIME_019").OnPlay((s, x) => { if (HasAura(s, x.side)) s.HurtAll(x, s.Foes(x.side), 3); });
            Card("CATA_474").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: HOLY), x.side,
                    x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -3);
            });
            Card("JAIL_516").OnPlay((s, x) =>
            {
                var got = new Ids();
                int at = s.Right(x);
                for (int k = 0; k < 2 && s.Room(x.side) > 0; k++)
                {
                    int id = SummonFromDeck(s, x.side, at);
                    if (id == 0) break;
                    got.Add(id);
                    at = s.SlotOf(id) + 1;
                }
                foreach (int id in got) s.Buff(id, 0, 0, RUSH);
            });
            Card("CATA_475").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.HurtAll(x, s.Foes(x.side), 2); });
            Card("CATA_473").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                foreach (int id in s.Mins(x.side)) if (s.M(id).Has(DIVINE)) s.Buff(id, 3, 3);
                    else { ResetShield(s, x.side, id); s.Key(id, DIVINE); }
            });
            Card("JAIL_397").Done();
            // Toreth: a Divine Shield of its side breaks on the third hit. The hits so far lie in the bag, one note each (born: the minion).
            Card("EDR_258").Done();
            Library.Rule(Ev.Shield, (s, x, e) =>
            {
                if (e.n == -1 || e.who <= 0 || s.CountOf(e.side, EDR_258) == 0 || !s.On(e.who)) return;
                var q = s.p[e.side];
                int hits = 0;
                for (int i = 0; i < q.nbag; i++) if (q.bagOf[i] == EDR_258
                    && q.bag[i].born == e.who) hits++;
                if (hits < 2) { var h = Sim.Fresh(EDR_258); h.born = e.who; s.Bag(e.side, EDR_258, h); s.M(e.who).fl |= DIVINE; }
                else for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == EDR_258 && q.bag[i].born == e.who) s.Unbag(e.side, i);
            });
            Card("TIME_009").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int free = FreeSlots(s, x.side);
                var ids = new int[8];
                var kinds = new short[8];
                int n = 0;
                for (int i = 0; i < q.nd && n < free && n < 8; i++)
                {
                    short c = q.d[i].card;
                    if (c <= 0 || !IsAura(D[c]) || Array.IndexOf(kinds, c, 0, n) >= 0) continue;
                    kinds[n] = c;
                    ids[n++] = q.d[i].id;
                }
                for (int i = 0; i < n; i++)
                {
                    int at = s.DeckSlot(x.side, ids[i]);
                    if (at < 0) continue;
                    var h = q.d[at];
                    s.RemoveDeck(x.side, at);
                    s.AddFx(x.side, h.card, D[h.card].Turns, h.d, h.d2, h.id);
                }
            });
            Card("CATA_216").OnPlay((s, x) => s.AddFx(x.side, Of("CATA_216e")));
            Card("CATA_216e").Keep();
            // More healing. The extra is added to what was just restored; it only shows when the target still misses Health.
            Library.Rule(Ev.Heal, (s, x, e) =>
            {
                int by = e.other;
                var q = s.p[by];
                int bonus = 2 * s.CountFx(by, Of("CATA_216e"));
                bool twice = q.wCard > 0 && q.wCard == TIME_890t && e.srcCard > 0 && D[e.srcCard].Type == Def.SPELL;
                if (bonus == 0 && !twice) return;
                int side = 0, missing;
                if (e.who < 0)
                {
                    side = -1 - e.who;
                    missing = s.p[side].maxHp - s.p[side].hp;
                }
                else { if (!s.On(e.who)) return; ref Min o = ref s.M(e.who); missing = o.max - o.hp; }
                int add = Math.Min(bonus, missing);
                if (twice) add = Math.Min(e.n + 2 * add, missing);
                if (add <= 0) return;
                if (e.who < 0) { s.p[side].hp += add; s.p[side].k[K.Healed] += add; } else s.M(e.who).hp += (short)add;
            });
            Card("CATA_300").On(Ev.Heal, (s, x, e) =>
            {
                if (e.other != x.side || !s.Alive(x.id)) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Fight(x.id, s.Any(l), false);
            });
            foreach (string leg in new[] { "CATA_300t1", "CATA_300t2", "CATA_300t3" }) Card(leg).On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = new Ids();
                foreach (int id in s.Mins(x.side)) { ref Min m = ref s.M(id); if (m.hp < m.max && (m.fl & DEAD) == 0) l.Add(id); }
                if (s.p[x.side].hp < s.p[x.side].maxHp) l.Add(Sim.Hero(x.side));
                if (l.Any) s.Mend(x, s.Any(l), 3);
            });
            Card("TIME_890")
                .WithCost((Sim s, int side, ref Held h) => InHand(s, side, h) && s.CountOf(side, TIME_890t2) > 0 ? -Sim.Printed(h) - h.mod
                : 0)
                .OnPlay((s, x) =>
                {
                    var l = s.AllMinions(x.side, x.id);
                    foreach (int id in l) s.Silence(id);
                    foreach (int id in l) s.Destroy(id);
                });
            Card("TIME_890t")
                .WithCost((Sim s, int side, ref Held h) => InHand(s, side, h) && s.CountOf(side, TIME_890) > 0 ? -Sim.Printed(h) - h.mod
                : 0)
                .Done();
            Library.Multipliers.Add((s, x, n) => s.p[x.side].wCard == TIME_890t ? 2 * n : n);
            Card("TIME_890t2").NeedsRoom()
                .WithCost((Sim s, int side, ref Held h) => InHand(s, side, h) && s.p[side].wCard == TIME_890t ? -Sim.Printed(h) - h.mod : 0)
                .OnUse((s, x) =>
                {
                    int at = s.Right(x);
                    for (int i = 0; i < 2 && s.Room(x.side) > 0; i++)
                    {
                        short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8), x.side, TIME_890t2);
                        if (c <= 0) break;
                        int id = s.Summon(x.side, c, at);
                        if (id != 0) at = s.SlotOf(id) + 1;
                        s.Settle();
                    }
                });
            // Mind Sweeper, Unshackle Soul: they watch for a copy of an opponent's card. The note about which hand cards are such copies lies in the bag.
            Card("JAIL_432").InHand(Ev.PlayCard, Held432)
                .Reads(e => e is IPlayable p && p.Zone?.Type == Zone.HAND ? Math.Min(1, p[(GameTag)32309]) : 0)
                .OnPlay((s, x) => { if (x.held.d > 0) s.HurtAll(x, s.Mins(1 - x.side), 2); });
            Card("JAIL_433").InHand(Ev.PlayCard, Held432)
                .Reads(e => e is IPlayable p && p.Zone?.Type == Zone.HAND ? Math.Min(1, p[(GameTag)32309]) : 0)
                .WithCost((Sim s, int side, ref Held h) => InHand(s, side, h) && h.d > 0 ? 1 - Sim.Printed(h) - h.mod : 0)
                .OnCast((s, x) => s.Destroy(x.target));
            Card("JAIL_430").OnPlay((s, x) =>
            {
                while (s.winner < 0 && s.p[x.side].nh < Side.HandMax && s.p[x.side].nd > 0) s.Draw(x.side);
            });
        }

        /// A new Divine Shield starts with no hits.
        private static void ResetShield(Sim s, int side, int id)
        {
            var q = s.p[side];
            for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == EDR_258 && q.bag[i].born == id) s.Unbag(side, i);
        }

        private static void Held432(Sim s, Ctx x, Evt e)
        {
            if (e.side != x.side) return;
            var q = s.p[x.side];
            for (int i = 0; i < q.nbag; i++) if (q.bagOf[i] == JAIL_432 && q.bag[i].born == e.who) { s.H(x.side, x.id).d = 1; return; }
        }

        /// Does a card in this hand care which cards are copies of the opponent's?
        private static bool Watched(Side q)
        {
            for (int i = 0; i < q.nh; i++) if (q.h[i].card == JAIL_432
                || q.h[i].card == JAIL_433) return true;
            return false;
        }
        /// Room in the zone that secrets, sigils, quests and auras share.
        private static int FreeSlots(Sim s, int side)
        {
            var q = s.p[side];
            int n = 5;
            for (int i = 0; i < q.nx; i++) { var d = D[q.fx[i].code]; if (d.Secret || d.Quest || d.Sigil || IsAura(d)) n--; }
            return n;
        }
        private static bool IsAura(Def d) => d.Type == Def.SPELL && d.Turns > 0;
        private static bool HasAura(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nx; i++) if (IsAura(D[q.fx[i].code])) return true;
            return false;
        }
        /// A random minion of the deck that costs (2) or less, summoned at this slot.
        private static int SummonFromDeck(Sim s, int side, int at)
        {
            var q = s.p[side];
            int n = 0, got = -1;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION && s.Cost(side, ref q.d[i], false) <= 2
                && s.Roll(++n) == 0) got = i;
            if (got < 0) return 0;
            var h = q.d[got];
            s.RemoveDeck(side, got);
            var m = s.Body(h.card, h);
            return s.Put(side, m, at);
        }

        // ---- aura spells ------------------------------------------------------------------------------------------------
        private static void Auras()
        {
            Card("JAIL_327").Lasts(3).On(Ev.TurnEnd, (s, x,
                e) => { if (e.side == x.side && s.Room(x.side) > 0) SummonFromDeck(s, x.side, -1); });
            Card("TIME_700").Lasts(3).On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Summon(x.side, Of("TIME_700t")); });
            Card("TIME_700t").Done();
            Card("TIME_009t1").Lasts(3).On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.MendAll(x, s.Friends(x.side), 4); });
            Card("TIME_009t2").Lasts(3).On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Mins(x.side));
                if (!l.Any) return;
                int id = s.Any(l);
                ResetShield(s, x.side, id);
                s.Buff(id, 4, 4, DIVINE);
            });
            Card("TTN_851").Lasts(2, 3).WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side != x.side
                && D[h.card].Type == Def.SPELL ? cost + 1 : cost);
            foreach (string aura in new[] { "JAIL_327", "TIME_700", "TIME_009t1", "TIME_009t2", "TTN_851" }) Card(aura)
                .If((s, side) => FreeSlots(s, side) > 0);
        }

        // ---- weapons, locations, Hero Power, and things that need the bag ----------------------------------------------
        private static void Others()
        {
            Card("CATA_472").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, got = 0;
                for (int i = 0; i < q.nb; i++) if (EndsTurn(q.b[i]) && s.Roll(++n) == 0) got = q.b[i].id;
                if (got == 0) return;
                var e = new Evt { ev = Ev.TurnEnd, side = x.side };
                ref Min m = ref s.M(got);
                short card = m.card;
                var copy = m;
                int at = s.SlotOf(got);
                if ((copy.fl & SILENCED) == 0) D[card].on[(int)Ev.TurnEnd]?.Invoke(s,
                    new Ctx { side = x.side, id = got, card = card, pos = at, host = Host.Min, auto = true }, e);
                for (int k = 0; k < 4; k++)
                {
                    short c = copy.E(k).code;
                    if (c != 0) D[c].on[(int)Ev.TurnEnd]?.Invoke(s,
                        new Ctx { side = x.side, id = got, card = c, index = (byte)k, pos = at, host = Host.Ench, auto = true }, e);
                }
            });

            // Priest Blessing: a minion or a spell of the Priest that the mana left (plus the discount) can pay.
            Card("EDR_449p").OnUse((s, x) =>
            {
                var q = s.p[x.side];
                int max = q.pd + q.mana;
                var l = new short[2];
                int n = 0;
                for (int k = 0; k < 2; k++)
                {
                    var pool = s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.PRIEST, type: k == 0
                        ? CardType.MINION : CardType.SPELL), x.side);
                    int fit = 0;
                    short got = 0;
                    foreach (short c in pool) if (D[c].Cost <= max && s.Roll(++fit) == 0) got = c;
                    if (s.nhint > 0) foreach (short c in pool) for (int i = 0; i < s.nhint; i++) if (s.hint[i] == c
                        && D[c].Cost <= max) got = c;
                    if (got != 0) l[n++] = got;
                }
                s.Discover(x, First(l, n), count: 2);
            }).OnPick((s, x, i) =>
            {
                var h = Sim.Fresh(s.pick[i]);
                h.mod = (sbyte)-s.p[x.side].pd;
                h.st |= Held.TEMP;
                s.ToHand(x.side, h);
            });

            // Intertwined Fate: a copy from the own deck, then one from the opponent's.
            Card("TIME_432").OnCast((s, x) => { if (!s.DiscoverDeck(x, h => true)) EnemyDeck(s, x); }).OnPick((s, x, i) =>
            {
                if (x.stage == 0)
                {
                    var h = s.Dk(x.side, s.pickId[i]);
                    if (h.card == 0) h = Sim.Fresh(s.pick[i]);
                    h.id = 0;
                    h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                    s.ToHand(x.side, h);
                    EnemyDeck(s, x);
                }
                else
                {
                    var q = s.p[1 - x.side];
                    var h = Sim.Fresh(s.pick[i]);
                    for (int k = 0; k < q.nd; k++) if (q.d[k].card == s.pick[i]) { h = q.d[k]; break; }
                    h.id = 0;
                    h.st = (ushort)(h.st & ~(Held.START | Held.PUB) | Held.NEW | Held.FOREIGN);
                    s.ToHand(x.side, h);
                }
            });

            // Slime 'em!: the minions each Ectoplasm brings back lie in the bag under the spell's id.
            Card("CAP_805").OnCast((s, x) =>
            {
                var card = new short[14];
                var tier = new int[14];
                var count = new int[2];
                int n = 0;
                for (int k = 0; k < 2; k++)
                {
                    var q = s.p[k == 0 ? x.side : 1 - x.side];
                    for (int i = 0; i < q.nb; i++) if (q.b[i].Minion)
                    {
                        card[n] = q.b[i].card;
                        tier[n++] = Library.IsSoldier(q.b[i].card)
                            ? q.b[i].d2 : 0;
                        count[k]++;
                    }
                }
                foreach (int id in s.AllMinions(x.side)) s.Destroy(id);
                s.Settle();
                if (s.winner >= 0) return;
                for (int k = 0, at = 0; k < 2; at += count[k], k++)
                {
                    int side = k == 0 ? x.side : 1 - x.side;
                    if (s.p[side].nh >= Side.HandMax) continue;
                    int id = s.ToHand(side, CAP_805t);
                    if (id == 0) continue;
                    for (int i = at; i < at + count[k]; i++)
                    {
                        var h = Sim.Fresh(card[i]);
                        h.born = id;
                        h.d2 = tier[i];
                        s.Bag(side, CAP_805t, h);
                    }
                }
            });
            Card("CAP_805t").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nbag && s.winner < 0; i++)
                {
                    if (q.bagOf[i] != CAP_805t || q.bag[i].born != x.id || s.Room(x.side) == 0) continue;
                    s.Summon(x.side, q.bag[i].card, tier: q.bag[i].d2);
                }
            });

            // The bag's notes follow the hands.
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == EDR_258
                        && (!s.On(q.bag[i].born) || !s.M(q.bag[i].born).Has(DIVINE))) s.Unbag(side, i);
                    for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == CAP_805t && s.HandSlot(side, q.bag[i].born) < 0
                        || q.bagOf[i] == JAIL_432) s.Unbag(side, i);
                    if (Watched(q)) for (int i = 0; i < q.nh; i++) if (q.h[i].Is(Held.FOREIGN))
                    {
                        var h = Sim.Fresh(JAIL_432);
                        h.born = q.h[i].id;
                        s.Bag(side, JAIL_432, h);
                    }
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                var history = g.HistoryFacts.Query;
                foreach (var f in history.Reborns())
                {
                    if (f.ControllerId != c.Id || !f.DefinitionKnown || side.nbag >= Side.DeckMax) continue;
                    short card = Db.Of(Cards.FromAssetId(f.DbfId));
                    if (card == 0) continue;
                    var h = Sim.Fresh(card);
                    if (Library.IsSoldier(card))
                        foreach (var death in history.Deaths())
                            if (death.EntityId == f.EntityId) h.d2 = HeraldRules.FactorToTier(Math.Max(1, death.HeraldFactor));
                    side.bagOf[side.nbag] = CAP_806;
                    side.bag[side.nbag++] = h;
                }
                foreach (var slot in c.BoardZone.Slots)
                    if (slot is Minion m && m.HasDivineShield) for (int i = 0; i < Math.Min(2, m[(GameTag)31413])
                        && side.nbag < Side.DeckMax; i++)
                    {
                        var h = Sim.Fresh(EDR_258);
                        h.born = m.Id;
                        side.bagOf[side.nbag] = EDR_258;
                        side.bag[side.nbag++] = h;
                    }
                if (!see) return;
                // viewer < 0 keeps the deck in order: its copies keep the mark until they are drawn.
                for (int i = 0; i < side.nd && i < c.DeckZone.Count; i++) if (side.d[i].id == c.DeckZone[i].Id
                    && PayloadRules.CopiedFromOpponent(c.DeckZone[i])) side.d[i].st |= Held.FOREIGN;
                for (int i = 0; i < side.nh; i++)
                {
                    var e = c.HandZone[i];
                    if (PayloadRules.CopiedFromOpponent(e))
                    {
                        side.h[i].st |= Held.FOREIGN;
                        if (Watched(side) && side.nbag < Side.DeckMax)
                        {
                            var h = Sim.Fresh(JAIL_432);
                            h.born = e.Id;
                            side.bagOf[side.nbag] = JAIL_432;
                            side.bag[side.nbag++] = h;
                        }
                    }
                    if (side.h[i].card != CAP_805t) continue;
                    foreach (var note in e.AppliedEnchantments ?? new System.Collections.Generic.List<Enchantment>())
                    {
                        if (note.Card.Id != "CAP_805e" || note.CapturedCard == null || side.nbag >= Side.DeckMax) continue;
                        var h = Sim.Fresh(Db.Of(note.CapturedCard));
                        h.born = e.Id;
                        h.d2 = Library.IsSoldier(h.card)
                            ? HeraldRules.FactorToTier(Math.Max(1, note[HeraldRules.CapturedFactor])) : 0;
                        side.bagOf[side.nbag] = CAP_805t;
                        side.bag[side.nbag++] = h;
                    }
                }
            });
        }

        private static void EnemyDeck(Sim s, Ctx x)
        {
            var q = s.p[1 - x.side];
            var l = new short[Side.DeckMax];
            int n = 0;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && Array.IndexOf(l, q.d[i].card, 0, n) < 0) l[n++] = q.d[i].card;
            if (n > 0) s.Discover(x, First(l, n), 1);
        }

        private static bool EndsTurn(in Min m)
        {
            if (!m.Minion || (m.fl & (DORMANT | DEAD)) != 0 || m.hp <= 0) return false;
            if ((m.fl & SILENCED) == 0 && D[m.card].on[(int)Ev.TurnEnd] != null) return true;
            return m.e0.code != 0 && (D[m.e0.code].on[(int)Ev.TurnEnd] != null || D[m.e1.code].on[(int)Ev.TurnEnd] != null);
        }
    }
}
