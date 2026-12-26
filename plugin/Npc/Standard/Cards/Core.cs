namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;

    /// Hero Powers, Blessings, Soldiers and other cards every deck can meet.
    internal static class Core
    {
        private static Def Card(short c) => D[c];
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        internal static readonly OfflinePoolFilter Dragons = OfflinePoolFilter.Random(type: CardType.MINION,
            race: SabberStoneCore.Enums.Race.DRAGON);

        internal static void Register()
        {
            Card(GAME_005).OnCast((s, x) => s.GainMana(x.side, 1));

            // Basic Hero Powers.
            Card("CS2_102").OnUse((s, x) => s.Armor(x.side, 2));
            Card("CS2_049").OnUse((s, x) =>
            {
                var l = new short[4];
                int n = 0;
                foreach (short t in totems) if (s.CountOf(x.side, t) == 0) l[n++] = t;
                if (n > 0) s.Summon(x.side, s.Random(First(l, n)));
            }).If((s, side) => { foreach (short t in totems) if (s.CountOf(side, t) == 0) return true; return false; });
            Card("CS2_083b").OnUse((s, x) => s.Equip(x.side, Of("CS2_082")));
            Card("CS2_101").OnUse((s, x) => s.Summon(x.side, CS2_101t));
            Card("DS1h_292").OnUse((s, x) => s.Hurt(x, Sim.Hero(1 - x.side), 2)).Aims(0);
            Card("CS2_017").OnUse((s, x) => { s.BuffTurn(Sim.Hero(x.side), 1); s.Armor(x.side, 1); });
            Card("CS2_056").OnUse((s, x) => { s.Hurt(x, Sim.Hero(x.side), 2); s.Draw(x.side); });
            Card("CS2_034").OnUse((s, x) => s.Hurt(x, x.target, 1));
            Card("CS1h_001").OnUse((s, x) => s.Mend(x, x.target, 2));
            Card("HERO_10bp").OnUse((s, x) => s.BuffTurn(Sim.Hero(x.side), 1));
            Card("HERO_11bp").OnUse((s, x) => s.Summon(x.side, Of("HERO_11bpt"), keys: 0));
            Card(CS2_052).Done();

            foreach (var (now, old) in new[] { ("CS2_102", "HERO_01bp"), ("CS2_034", "HERO_08bp") })
            {
                var a = Card(now);
                var b = Card(old);
                b.Use = a.Use;
                b.Playable = a.Playable;
                b.Aim = a.Aim;
                b.Written = true;
            }
            Card("HERO_11bpt").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Destroy(x.id); });

            Card(NEW1_009).On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.MendAll(x, s.Mins(x.side), 1); });
            // Soldiers: their Herald tier is in d2; the number is doubled for each tier.
            Card(CATA_780t).OnEnter((s, x) =>
            {
                int n = D[CATA_780t].Num1 << s.M(x.id).d2;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: n, maxCost: n), x.side, x.card,
                    PoolDestination.Hand);
                if (c > 0) { var h = Sim.Fresh(c); h.st |= Held.PAYHP; s.ToHand(x.side, h); }
            });
            Card(CATA_525t).OnEnter((s, x) => s.BuffTurn(Sim.Hero(x.side), D[CATA_525t].Num1 << s.M(x.id).d2));
            Card(CATA_158t).OnEnter((s, x) =>
            {
                int n = D[CATA_158t].Num1 << s.M(x.id).d2;
                short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.SPELL), x.side, x.card,
                    PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -n);
            });
            Card(CATA_565t).WithAura((s, x) =>
            {
                int n = D[CATA_565t].Num1 << s.M(x.id).d2;
                foreach (int id in s.Beside(x.id)) s.Lend(id, n);
            }).Beside();
            Card(CATA_580t).OnDeath((s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), D[CATA_580t].Num1 << x.m);
            });
            Card(CATA_725t).On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int i = s.SlotOf(x.id);
                if (i < 0 || i + 1 >= s.p[x.side].nb) return;
                int right = s.p[x.side].b[i + 1].id;
                if (!s.M(right).Here || !s.Alive(right)) return;
                int n = D[CATA_725t].Num1 << s.M(x.id).d2;
                s.Destroy(right);
                s.Buff(x.id, n, n);
            }).Beside();

            // Blessings: s.p[side].pd is how often this player imbued.
            Card(EDR_847p).OnUse((s, x) =>
            {
                int n = s.p[x.side].pd;
                s.Summon(x.side, Of("EDR_847pt2"), atk: n, hp: n);
            }).If((s, side) => s.Room(side) > 0);
            Card(EDR_850p).OnUse((s, x) =>
            {
                var q = s.p[x.side];
                int k = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Is(BEAST) && s.Roll(++k) == 0) at = i;
                if (at >= 0) { q.h[at].atk += (short)q.pd; q.h[at].mod -= (sbyte)q.pd; }
            });
            Card(EDR_851p).OnUse((s, x) =>
            {
                int n = s.p[x.side].pd;
                for (int i = 0; i < n && s.Room(x.side) > 0; i++) s.Summon(x.side, EDR_851t);
                s.Missiles(x, () => s.Foes(x.side), n);
            });
            Card(EDR_445p).OnUse((s, x) => s.IntoDeck(x.side, EDR_445pt3, 2));
            Card(EDR_448p).OnUse((s, x) =>
            {
                int cost = Math.Min(10, D[s.M(x.target).card].Cost + s.p[x.side].pd);
                short c = 0;
                for (; cost >= 0 && c == 0; cost--)
                    c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost), x.side, 0,
                        PoolDestination.Transform);
                if (c > 0) s.Transform(x.target, c);
            });
            Card(EDR_449p).Done();
            Card(END_000p).Done();
            Card(END_003p).Done();   // written with the other Imbue cards

            D[Of("TIME_856")].SpellPower = 2;   // its data say 1, an aura of the player adds the other point
            // Dark Gifts that act by themselves.
            Card(EDR_100t5e).On(Ev.PlayMinion, (s, x, e) =>
            {
                if (e.who != x.id || s.Room(x.side) == 0) return;
                int id = s.Copy(x.id, x.side, s.Right(x));
                if (id != 0) s.SetStats(id, 2, 2);
            });
            Card(EDR_100t7e).Keep();
            Card(EDR_100t9e).Keep();
        }
        private static readonly short[] totems = { CS2_050, CS2_051, CS2_052, NEW1_009 };
    }
}
