namespace SoloStone.StandardAi.CardFiles
{
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.Db;

    /// Cards that no practised deck holds: another player's deck or a random effect can bring them.
    internal static class PoolRest
    {
        internal static void Register()
        {
            D[Of("EDR_226")].OnPlay((s, x) => { s.DrawWhere(x.side, h => D[h.card].Is(BEAST) || D[h.card].Is(ALL)); s.Imbue(x.side); });
            D[Of("EDR_227")].OnDeath((s, x) => s.Imbue(x.side));
            D[Of("EDR_231")].OnCast((s, x) => { s.Mend(x, x.target, 4); s.Draw(x.side); if (s.winner < 0) s.Imbue(x.side); });
            D[Of("EDR_451")].OnPlay((s, x) => s.Imbue(x.side)).OnDeath((s, x) => s.Imbue(x.side));
            D[Of("EDR_518")].OnPlay((s, x) =>
            {
                s.Imbue(x.side);
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => { if (s.HandSlot(x.side, s.pickId[i]) >= 0) s.H(x.side, s.pickId[i]).mod--; });
            D[Of("FP1_001")].OnDeath((s, x) => s.Mend(x, Sim.Hero(1 - x.side), 5));
            D[Of("EX1_029")].OnDeath((s, x) => s.Hurt(x, Sim.Hero(1 - x.side), 2));
            D[Of("EDR_800")].OnPlay((s, x) => s.Imbue(x.side));
            D[Of("END_001")].OnPlay((s, x) => s.Imbue(x.side));

            // Malorne: a Wild God; it costs (1) once the Hero Power was Imbued four times.
            var gods = new OfflinePoolFilter(type: CardType.MINION,
                cardIds: new[] { "EDR_031", "EDR_209", "EDR_421", "EDR_430", "EDR_480", "EDR_471", "EDR_527", "EDR_259", "EDR_489",
                "EDR_895", "EDR_819" });
            D[Of("EDR_888")].OnPlay((s, x) => s.Discover(x, s.Pool(gods, x.side, x.card))).OnPick((s, x, i) =>
            {
                var god = Sim.Fresh(s.pick[i]);
                if (s.p[x.side].k[K.Imbue] >= 4) god.fix = 1;
                s.ToHand(x.side, god);
            });

            D[Of("CATA_160")].OnPlay((s, x) => { int soldier = s.Herald(x); if (soldier != 0 && s.On(soldier)) s.Key(soldier, RUSH); });
            D[Of("CATA_580")].OnPlay((s, x) => s.Herald(x));

            short wyrm = Of("RLK_063t");
            D[wyrm].Done();
            D[Of("CORE_RLK_063")].OnCast((s, x) =>
            {
                s.Zap(x, x.target, 5);
                foreach (int id in s.Mins(1 - x.side)) s.Freeze(id);
                s.Summon(x.side, wyrm);
            });
            short ashes = Of("RLK_706e3");
            D[Of("CORE_RLK_706")].OnPlay((s, x) => s.AddFx(x.side, ashes));
            D[ashes].Keep().On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Hurt(x, Sim.Hero(1 - x.side), 3); });

            D[Of("TIME_852")].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) =>
            {
                if (side != x.side || D[h.card].Type != Def.SPELL || D[h.card].School != ARCANE) return cost;
                int dragons = 0;
                foreach (int id in s.Mins(side)) if (D[s.M(id).card].Is(DRAGON) || D[s.M(id).card].Is(ALL)) dragons++;
                return dragons > 1 ? cost - 2 : cost;
            });
            // Turns of 15 seconds when both decks hold it: nothing that changes a move.
            D[Of("CS3_035")].Done();
        }
    }
}
