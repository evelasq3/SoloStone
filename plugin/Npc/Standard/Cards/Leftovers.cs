namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Morchie, Watfin, Titanographer Osk and Storm the Gates.
    internal static class Leftovers
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];

        internal static void Register()
        {
            // Not written: "your Rewinds keep both outcomes". The core takes a Rewind back as a whole.
            Card("END_036").OnPlay((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Random(keyword: (Tag)3934), x.side, x.card)));
            Watfin();
            Osk();
            Storm();
        }

        // As the engine, one of the three offers is an altered copy (JAIL_EVENT_100t); picking it gives Watfin +1/+1. Approximated:
        // the copy changes Cost, Attack, Health or nothing visible to the sim (a type or name change), one time in five each.
        private static readonly int Altered = K.NewNote("watfin altered card", K.Game, null);

        private static void Watfin()
        {
            short mask = Of("JAIL_EVENT_100t");
            Card("JAIL_EVENT_100").OnPlay((s, x) =>
            {
                var pool = s.Pool(OfflinePoolFilter.Discover(CardType.MINION), x.side, x.card);
                if (!s.Discover(x, pool) || x.auto) return;
                int at = -1;
                for (int i = 0; i < s.npick && at < 0; i++)
                {
                    bool shown = false;
                    for (int h = 0; h < s.nhint; h++) shown |= s.hint[h] == s.pick[i];
                    if (s.nhint > 0 && !shown) at = i;
                }
                if (s.nhint == 0 || Array.IndexOf(s.hint, mask, 0, s.nhint) < 0 || at < 0) at = s.Roll(s.npick);
                s.p[x.side].k[Altered] = s.pick[at];
                s.pick[at] = mask;
            }).OnPick((s, x, i) =>
            {
                short card = s.pick[i];
                var h = Sim.Fresh(card);
                if (card == mask)
                {
                    short original = (short)s.p[x.side].k[Altered];
                    if (original > 0) h = Sim.Fresh(original);
                    if (s.On(x.id) && s.Alive(x.id)) s.Buff(x.id, 1, 1);
                    switch (s.Roll(5)) { case 0: if (D[h.card].Cost > 0) h.mod--; break; case 1: h.atk++; break; case 2: h.hp++; break; }
                }
                s.ToHand(x.side, h);
            });
            // The engine's altered card stands for its original, in hand and on the board.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (c.Choice != null)
                    foreach (int id in c.Choice.Choices)
                        if (g.IdEntityDic[id] is var e && Of(e.Card) == mask && Original(e) is var was && was > 0) side.k[Altered] = was;
                for (int i = 0; i < side.nh; i++) if (side.h[i].card == mask && Original(c.HandZone[i]) is var o && o > 0)
                {
                    side.h[i].card = o;
                    side.h[i].atk += (short)(D[mask].Atk - D[o].Atk);
                    side.h[i].hp += (short)(D[mask].Hp - D[o].Hp);
                    side.h[i].fl &= ~D[o].Keys;
                }
                for (int i = 0; i < side.nb; i++)
                    if (side.b[i].card == mask && c.BoardZone.GetSlot(i) is { } m && Original(m) is var o && o > 0) side.b[i].card = o;
            });
        }
        private static short Original(SabberStoneCore.Model.Entities.IPlayable p) => p.Card[Tag.MODULAR_ENTITY_PART_1] is var id && id > 0
            ? Of(SabberStoneCore.Model.Cards.FromAssetId(id)) : (short)0;

        // ---- Titanographer Osk: a different Battlecry each of its owner's turns in hand ------------------------------------
        private static readonly int Tendrils = K.New("chaotic tendrils", K.Game, (g, c) => c[(Tag)33903]);

        private static void Osk()
        {
            var forms = new short[31];
            int n = 0;
            for (int i = 1; i <= 35; i++) if (i < 10 || i >= 13 && i != 25) forms[n++] = Of("TLC_452t" + i);
            Hook roll = (s, x, e) => { int at = s.HandSlot(x.side, x.id); if (at >= 0) s.p[x.side].h[at].card = s.Random(forms); };
            Hook turn = (s, x, e) => { if (e.side == x.side) roll(s, x, e); };
            Card("TLC_452").InHand(Ev.HandAdd, (s, x, e) =>
            {
                if (e.who == x.id && e.side == x.side) roll(s, x, e);
            }).InHand(Ev.TurnStart, turn);
            foreach (short f in forms) D[f].InHand(Ev.TurnStart, turn).Done();

            Def Form(int i) => Card("TLC_452t" + i);
            void Many(Sim s, Ctx x, string id, int k) { short c = Of(id); for (int i = 0; i < k; i++) s.Summon(x.side, c); }
            Form(1).OnPlay((s, x) =>
            {
                int t = x.target;
                if (t == 0 || !s.On(t)) return;
                int hp = Math.Max(0, s.HpOf(t));
                s.Destroy(t);
                if (s.On(x.id)) s.Buff(x.id, 0, hp);
                s.p[x.side].maxHp += hp;
                s.p[x.side].hp += hp;
            });
            Form(2).OnPlay((s, x) => s.AddFx(x.side, Of("TTN_737e")));
            // The next spell: cheaper until it is cast, stronger while it resolves. The entry's number is that spell.
            Card("TTN_737e").WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.SPELL
                && s.D(x) == 0 ? cost - 3 : cost)
                .On(Ev.Cast, (s, x, e) => { if (e.side == x.side && s.D(x) == 0) s.D(x) = e.who; })
                .On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && s.D(x) == e.who) s.EndFx(x); });
            short chill = Of("TTN_737e");
            Library.Multipliers.Add((s, x, v) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].code == chill && q.fx[i].d == x.id) v += 3;
                return v;
            });
            Form(3).OnPlay((s, x) => Many(s, x, "TTN_737t2", 2));
            Form(4).OnPlay((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.DEATHRATTLE),
                x.side, x.card))).OnPick((s, x, i) => s.Take(x, i, -3));
            Form(5).OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) q.h[i].mod -= 2;
            });
            Form(6).OnPlay((s, x) => Many(s, x, "TTN_862t4", 4));
            Form(7).OnPlay((s, x) => { while (s.p[x.side].nh < Side.HandMax && s.p[x.side].nd > 0 && s.winner < 0) s.Draw(x.side); });
            Form(8).OnPlay((s, x) => s.Mend(x, Sim.Hero(x.side), s.p[x.side].maxHp - s.p[x.side].hp));
            Form(9).OnPlay((s, x) => s.Refill(x.side, 20));
            Form(13).OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 5); });
            Form(14).OnPlay((s, x) =>
            {
                if (s.Secrets(x.side) >= 5) return;
                var pool = s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.MAGE, type: CardType.SPELL,
                    keyword: Tag.SECRET), x.side, x.card, PoolDestination.Other);
                var sim = s;
                int side = x.side;
                short c = s.Random(pool, d => !sim.HasFx(side, d.id));
                if (c > 0) s.CastFor(x.side, c);
            });
            // Enemy cards cost more for their next turn.
            Form(15).OnPlay((s, x) => s.AddFx(1 - x.side, Of("TTN_075t2e")));
            Card("TTN_075t2e").WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side ? cost + 1 : cost)
                .On(Ev.TurnEnd, (s, x, e) =>
                {
                    if (e.side == x.side) s.EndFx(x);
                });
            Form(16).OnPlay((s, x) => { foreach (int id in s.Mins(1 - x.side)) s.SetStats(id, 2, 2); });
            Form(17).OnPlay((s, x) => { foreach (int id in s.Mins(x.side)) if (id != x.id) s.Buff(id, 2, 2); });
            Form(18).OnPlay((s, x) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    int id = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                    int at = id > 0 ? s.HandSlot(x.side, id) : -1;
                    if (at < 0) continue;
                    ref Held c = ref s.p[x.side].h[at];
                    c.atk = (short)(2 - D[c.card].Atk);
                    c.hp = (short)(2 - D[c.card].Hp);
                    c.fix = 2;
                    c.mod = 0;
                }
            });
            Def copy = Form(19).OnPlay((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target)) return;
                bool awake = (s.M(x.target).fl & DORMANT) == 0;
                int id = s.Copy(x.target, x.side);
                if (id == 0) return;
                if (awake) { s.M(id).fl &= ~DORMANT; s.M(id).sleep = 0; }
                s.Buff(id, 2, 2);
            });
            var titans = new System.Collections.Generic.HashSet<short>();
            for (short i = 1; i < N; i++) if (SabberStoneCore.Model.Cards.FromId(D[i].Id) is { } tc
                    && tc[(Tag)2772] != 0) titans.Add(i);
            copy.AimIf = (s, side, id) => id > 0 && !titans.Contains(s.M(id).card);
            Form(20).OnPlay((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 6, maxCost: 6), x.side, x.card);
                if (c > 0) s.Summon(x.side, c, keys: TAUNT | LIFESTEAL);
            });
            // The target is the first of the two; the second is asked for. A repeat finds the target gone and asks for both.
            Form(21).OnPlay((s, x) =>
            {
                var l = new Ids();
                foreach (int id in s.Mins(1 - x.side)) if (id != x.target) l.Add(id);
                if (x.target != 0 && s.On(x.target)) { x.n = x.target; if (l.Any) s.AskIds(x, 0, l); else s.Vanish(x.target); }
                else if (l.Any) s.AskIds(x, 1, l);
            }).OnPick((s, x, i) =>
            {
                int got = s.pickId[i];
                if (x.stage == 1)
                {
                    x.n = got;
                    var l = new Ids();
                    foreach (int id in s.Mins(1 - x.side)) if (id != got) l.Add(id);
                    if (l.Any) { s.AskIds(x, 0, l); return; }
                    s.Vanish(got);
                    return;
                }
                s.Vanish(x.n);
                s.Vanish(got);
            });
            Form(22).OnPlay((s, x) =>
            {
                if (s.On(x.id)) s.Buff(x.id, 2, 1);
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 4);
            });
            Form(23).OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 1, 2); s.Draw(x.side); });
            Form(24).OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 0, 3, ELUSIVE); });
            Form(26).OnPlay((s, x) => { if (x.target != 0 && x.target != x.id) s.Hurt(x, x.target, 20); });
            Form(27).OnPlay((s, x) =>
            {
                foreach (int id in s.Foes(x.side)) s.Hurt(x, id, 3);
                s.Mend(x, Sim.Hero(x.side), 6);
                foreach (int id in s.Mins(x.side)) s.Mend(x, id, 6);
            });
            Form(28).OnPlay((s, x) => Many(s, x, "TTN_960t5", 2));
            Form(29).OnPlay((s, x) => { foreach (int id in s.AllMinions(x.side)) if (id != x.id) s.Vanish(id); });
            Form(30).OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 0, 5); s.Armor(x.side, 5); });
            Form(31).OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 5, 0); s.BuffTurn(Sim.Hero(x.side), 5); });
            Form(32).OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 2, 2); s.DrawWhere(x.side, h => D[h.card].Type == Def.WEAPON); });
            Form(33).OnPlay((s, x) => { short c = Of("YOG_514"); while (s.p[x.side].nh < Side.HandMax && s.ToHand(x.side, c) != 0) { } });
            // Each enemy minion, in order of play, attacks another one.
            Form(34).OnPlay((s, x) =>
            {
                var ids = new int[7];
                var at = new int[7];
                int k = 0;
                foreach (int id in s.Mins(1 - x.side)) { ids[k] = id; at[k++] = s.M(id).order; }
                Array.Sort(at, ids, 0, k);
                for (int i = 0; i < k && s.winner < 0; i++)
                {
                    int a = ids[i];
                    if (!s.On(a) || !s.Alive(a) || s.SideOf(a) == x.side) continue;
                    var l = new Ids();
                    foreach (int id in s.Living(s.Mins(1 - x.side))) if (id != a) l.Add(id);
                    if (l.Any) s.Fight(a, s.Any(l), false);
                }
            });
            Form(35).OnPlay((s, x) => { if (x.target != 0 && s.On(x.target)) s.Steal(x.target, x.side); });
            Card("YOG_514").OnPlay((s, x) =>
            {
                int tier = Math.Min(10, 1 + s.p[x.side].k[Tendrils]);
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: tier, maxCost: tier), x.side, x.card,
                    PoolDestination.Other);
                if (c > 0) s.CastFor(x.side, c);
                s.p[x.side].k[Tendrils] = Math.Min(9, s.p[x.side].k[Tendrils] + 1);
            });
        }

        // ---- Storm the Gates --------------------------------------------------------------------------------------------
        // The Zombeast is the engine's ICC_828t with both parts' Cost, stats and keywords, and each part's text as an
        // enchantment. Approximated: a part's cost and hand effects are lost, and so is Spell Damage.
        private static void Storm()
        {
            short quest = Of("TLC_EVENT_400"), beast = Of("ICC_828t");
            D[beast].Races |= 1 << Def.RaceBit(BEAST) | 1 << Def.RaceBit(UNDEAD);
            D[beast].OnPlay((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short part = x.held.E(i).code;
                    if (part <= 0) continue;
                    var d = D[part];
                    if (d.Cry == null) continue;
                    var c = x;
                    c.card = part;
                    if ((d.Aim & (Def.Mine | Def.Foe)) != 0) c.target = x.auto ? s.AnyTarget(x.side, d)
                        : x.target != 0 && s.CanAim(x.side, d, x.target) ? x.target : 0;
                    d.Cry(s, c);
                }
            });
            // The Zombeast is aimed as its parts are. With two in hand, either may be offered the other's targets.
            D[beast].Aims(Def.Mine | Def.Foe | Def.Minions | Def.Heroes, (s, side, id) => AimsAt(s, side, beast, id));
            D[beast].AimWhen = (s, side) => AimsAt(s, side, beast, 0);
            D[quest].OnCast((s, x) => s.AddFx(x.side, quest, id: x.id)).If((s, side) => !s.HasFx(side, quest) && s.Secrets(side) < 5)
                .On(Ev.AfterMinion, (s, x, e) =>
                {
                    if (e.side != x.side || e.card <= 0 || !D[e.card].Is(BEAST) && !D[e.card].Is(UNDEAD) && !D[e.card].Is(ALL)) return;
                    ref int done = ref s.D(x);
                    if (++done < 3) return;
                    s.EndFx(x);
                    s.p[x.side].See(quest);
                    var ask = x;
                    ask.auto = false;
                    var first = Offers(s, x.side, true);
                    if (first.Length > 0) s.Ask(ask, 0, first);
                })
                .Reads(e => e is SabberStoneCore.Model.Entities.Spell p && p.Zone?.Type == Zone.SECRET ? p.QuestProgress : 0)
                .OnPick((s, x, i) =>
                {
                    s.Fire(new Evt { ev = Ev.Discover, side = x.side, card = s.pick[i], srcCard = quest });
                    if (x.stage == 0)
                    {
                        x.n = s.pick[i];
                        var second = Offers(s, x.side, false);
                        if (second.Length > 0) s.Ask(x, 1, second);
                        return;
                    }
                    var a = D[x.n];
                    var b = D[s.pick[i]];
                    var h = Sim.Fresh(beast);
                    var t = D[beast];
                    h.atk = (short)(a.Atk + b.Atk - t.Atk);
                    h.hp = (short)(a.Hp + b.Hp - t.Hp);
                    h.fl = (a.Keys | b.Keys) & ~t.Keys;
                    h.fix = (sbyte)(a.Cost + b.Cost);
                    h.mod = -3;
                    h.Gain(a.id);
                    h.Gain(b.id);
                    s.ToHand(x.side, h);
                });
            // A part with Cleave: the attack also hits the defender's neighbours.
            Library.Cleave += (s, c, target, hit) =>
            {
                if (c.card != beast || target <= 0 || !s.On(c.id) || !s.Find(target, out int side, out int slot)) return;
                ref Min m = ref s.M(c.id);
                bool cleave = false;
                for (int i = 0; i < 4; i++)
                {
                    short part = m.E(i).code;
                    if (part > 0 && D[part].Type == Def.MINION)
                            cleave |= SabberStoneCore.Model.Cards.FromId(D[part].Id)[(Tag)31366] != 0;
                }
                if (!cleave) return;
                var ids = new Ids();
                int n = 0;
                foreach (int id in s.Mins(side)) { if (n == slot - 1 || n == slot + 1) ids.Add(id); n++; }
                foreach (int id in ids) s.Splash(c, id, hit);
            };
            // The parts of a Zombeast the engine made. The engine also lists a sidequest twice to the bridge; keep one.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = side.nx - 1; i > 0; i--) if (side.fx[i].code == quest)
                {
                    bool twice = false;
                    for (int j = 0; j < i; j++) twice |= side.fx[j].code == quest && side.fx[j].id == side.fx[i].id;
                    if (twice) { for (int j = i; j < side.nx - 1; j++) side.fx[j] = side.fx[j + 1]; side.nx--; }
                }
                for (int i = 0; i < side.nh; i++) if (side.h[i].card == beast) Parts(c.HandZone[i], out side.h[i].e0.code,
                    out side.h[i].e1.code);
                for (int i = 0; i < side.nb; i++) if (side.b[i].card == beast && c.BoardZone.GetSlot(i) is { } m
                    && !(m is SabberStoneCore.Model.Entities.Minion { IsSilenced: true })) Parts(m, out side.b[i].e0.code,
                        out side.b[i].e1.code);
            });
        }
        /// Whether a part of a Zombeast in hand takes a target (id 0), or takes this one.
        private static bool AimsAt(Sim s, int side, short beast, int id)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++)
                for (int k = 0; k < 2 && q.h[i].card == beast; k++)
                {
                    short part = q.h[i].E(k).code;
                    if (part <= 0 || (D[part].Aim & (Def.Mine | Def.Foe)) == 0) continue;
                    if (id == 0 || s.CanAim(side, D[part], id)) return true;
                }
            return false;
        }
        private static void Parts(SabberStoneCore.Model.Entities.IPlayable p, out short first, out short second)
        {
            int a = p.Card[Tag.MODULAR_ENTITY_PART_1], b = p.Card[Tag.MODULAR_ENTITY_PART_2];
            first = a > 0 ? Of(SabberStoneCore.Model.Cards.FromAssetId(a)) : (short)0;
            second = b > 0
                ? Of(SabberStoneCore.Model.Cards.FromAssetId(b)) : (short)0;
        }

        /// Three Beasts of up to 5 Cost, Hunter or neutral: with text (Standard) for the first part, without (Wild) for the second.
        private static short[] Offers(Sim s, int side, bool text)
        {
            var scope = text ? PoolScope.Standard : PoolScope.Wild;
            var all = s.Pool(new OfflinePoolFilter(scope, type: CardType.MINION, maxCost: 5, race: SabberStoneCore.Enums.Race.BEAST,
                anyOf: new[] {
                new OfflinePoolFilter(scope, PoolClassMode.Exact, CardClass.HUNTER),
                new OfflinePoolFilter(scope, PoolClassMode.Exact, CardClass.NEUTRAL) }), side, Of("TLC_EVENT_400"), PoolDestination.Other);
            var fit = new System.Collections.Generic.List<short>();
            foreach (short c in all)
            {
                var card = SabberStoneCore.Model.Cards.FromId(D[c].Id);
                if ((card.Power?.PowerTask != null || card.Power?.DeathrattleTask != null || card.Power?.Trigger != null
                    || card.Power?.Aura != null) == text) fit.Add(c);
            }
            var offer = new short[Math.Min(3, fit.Count)];
            int got = 0;
            for (int h = 0; h < s.nhint && got < offer.Length; h++) if (fit.Remove(s.hint[h])) offer[got++] = s.hint[h];
            while (got < offer.Length) { int k = s.Roll(fit.Count); offer[got++] = fit[k]; fit.RemoveAt(k); }
            return offer;
        }
    }
}
