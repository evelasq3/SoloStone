namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// The most used cards of the meta; also the examples for the other files.
    internal static class Lead
    {
        internal static void Register()
        {
            D[CORE_UNG_205].OnPlay((s, x) => s.Freeze(x.target));
            D[CORE_CS2_062].OnCast((s, x) => s.ZapAll(x, s.Everyone(x.side), 3));
            D[CORE_ICC_055].OnCast((s, x) => s.Zap(x, x.target, 3));
            D[CATA_722].OnPlay((s, x) => s.Herald(x));

            // Nightmare Lord Xavius: the gift goes to the card in the deck, which is then drawn.
            D[EDR_856].OnPlay((s, x) => s.DiscoverDeck(x, h => D[h.card].Type == Def.MINION, gifts: true)).OnPick((s, x, i) =>
            {
                Gifts.Give(s, x.side, ref s.Dk(x.side, s.pickId[i]), s.pickGift[i], true);
                s.TakeId(x.side, s.pickId[i]);
            });

            // Ultraxion's discount lies on the player; Deathwings read it.
            D[CATA_497].OnPlay((s, x) => { int n = 1 + s.p[x.side].k[K.Herald]; s.Herald(x); s.AddFx(x.side, CATA_497e, d: n); });
            D[CATA_497e].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side
                && Array.IndexOf(deathwings, h.card) >= 0 ? cost - s.D(x) : cost).InDeckToo().Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);
            foreach (short option in cataclysms) D[option].Done();
            D[CATA_190h].OnPlay((s, x) =>
            {
                x.n = 1 << Math.Min(2, s.p[x.side].k[K.Herald] / 2);
                x.m = 0;
                Unleash(s, x);
            }).OnPick((s, x, i) =>
            {
                int which = Array.IndexOf(cataclysms, s.pick[i]);
                x.m |= 1 << which;
                x.n--;
                switch (which)
                {
                    case 0: s.Summon(x.side, CATA_190t14); break;
                    case 1:
                    {
                        int best = 0, k = 0, max = 0;
                        foreach (int id in s.Living(s.Mins(1 - x.side)))
                        {
                            int hp = s.HpOf(id);
                            if (hp > max) { max = hp; k = 0; }
                            if (hp == max && s.Roll(++k) == 0) best = id;
                        }
                        if (best != 0) s.Destroy(best);
                        break;
                    }
                    case 2: s.HurtAll(x, s.Mins(1 - x.side), 4); break;
                    case 3: s.together = 1; for (int j = 0; j < 5; j++)
                    {
                        short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DRAGON,
                            rarity: Rarity.LEGENDARY), x.side, CATA_190h, PoolDestination.Deck);
                        if (c == 0) break;
                        var h = Sim.Fresh(c);
                        h.fix = 1;
                        s.IntoDeck(x.side, h);
                    } s.together = 0; break;
                }
                s.Settle();
                if (s.winner < 0) Unleash(s, x);
            });

            D[DINO_411].OnPlay((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION && D[h.card].Atk + h.atk == 0));
            Stage(DINO_410, DINO_410t2);
            Stage(DINO_410t2, DINO_410t3);
            Stage(DINO_410t3, DINO_410t4);
            Stage(DINO_410t4, DINO_410t5);
            Stage(DINO_410t5, DINO_410t);

            // Endbringer Umbra: five of the Deathrattles that died, as if they lay at the right end.
            D[TLC_106].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[Side.Hist];
                int n = 0;
                for (int i = 0; i < q.ndead; i++) if (D[q.dead[i]].HasRattle) l[n++] = q.dead[i];
                for (int k = 0; k < 5 && n > 0 && s.winner < 0; k++)
                {
                    int j = s.Roll(n);
                    short c = l[j];
                    l[j] = l[--n];
                    D[c].Rattle?.Invoke(s, new Ctx { side = x.side, card = c, pos = s.p[x.side].nb, host = Host.Min, auto = true,
                        dead = true });
                    s.Settle();
                }
            });
            D[EDR_000].OnPlay((s, x) => s.Ramp(x.side, 3, true)).OnStart((s, x) => { s.p[0].cap += 5; s.p[1].cap += 5; });

            // Discover from the deck.
            D[TLC_451].OnCast((s, x) => s.DiscoverDeck(x, h => h.card != TLC_451)).OnPick((s, x, i) =>
            {
                int id = s.TakeId(x.side, s.pickId[i]);
                if (id != 0) s.H(x.side, id).st |= Held.TEMP;
            });
            D[CORE_DS1_184].OnCast((s, x) => s.DiscoverDeck(x, h => true)).OnPick((s, x, i) => s.TakeId(x.side, s.pickId[i]));

            D[END_020].OnCast((s, x) =>
            {
                s.Zap(x, x.target, 1);
                if (s.Alive(x.target)) s.Draw(x.side); else
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1), x.side, x.card);
                    if (c > 0) s.Summon(x.side, c);
                }
            });
            D[TLC_436].Done();

            D[CATA_190p].OnUse((s, x) => s.BuffTurn(Sim.Hero(x.side), 5));
            // Shadow of Demise: the note that keeps it changing stays with the card it became.
            D[CORE_RLK_567].If((s, side) => false).InHand(Ev.HandAdd, (s, x, e) =>
            {
                if (e.who == x.id && !s.H(x.side, x.id).With(RLK_567e2)) s.H(x.side, x.id).Gain(RLK_567e2);
            });
            D[RLK_567e2].InHand(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side || x.held.born == s.step) return;
                ref Held h = ref s.H(x.side, x.id);
                var now = Sim.Fresh(e.card, h.st);
                now.id = h.id;
                now.Gain(RLK_567e2);
                h = now;
            });

            // Sands of Time: any class, then only your own once rewound.
            D[TIME_EVENT_999].OnCast((s, x) => s.Discover(x,
                s.Where(x.side, "class spells", d => d.Type == Def.SPELL && d.Classes != 1 << NEUTRAL)));
            D[TIME_EVENT_999t].OnCast((s, x) =>
            {
                int c = s.p[x.side].cls;
                s.Discover(x, s.Where(x.side, "spells of " + c, d => d.Type == Def.SPELL && (d.Classes >> c & 1) != 0));
            });
            Library.Rewound[TIME_EVENT_999] = TIME_EVENT_999t;

            // Cursed Chains: until the end of the other player's next turn, and it cannot attack this turn.
            D[CATA_496].OnCast((s, x) => { if (s.Steal(x.target, x.side)) s.Buff(x.target, 0, 0, CANTATTACK, CATA_496e); });
            D[CATA_496e].OnLost((s, x) => s.Steal(x.id, 1 - x.side)).On(Ev.TurnEnd, (s, x, e) =>
            {
                ref Min m = ref s.M(x.id);
                if (e.side == x.side) { m.fl &= ~CANTATTACK; return; }
                m.Drop(CATA_496e);
                s.Steal(x.id, 1 - x.side);
            });

            D[END_011].Lasts(3, 2).On(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) s.GainMana(x.side, 1); });
            D[CATA_585].OnCast((s, x) =>
            {
                int hp = Math.Max(0, s.HpOf(x.target)), n = x.held.d != 0 ? x.held.d : D[CATA_585].Num1,
                    got = s.Zap(x, x.target, n);
                if (got > hp) { var h = Sim.Fresh(CATA_585); h.d = got - hp; s.ToHand(x.side, h); }
            })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] == D[CATA_585].Num1 ? 0 : e[Tag.TAG_SCRIPT_DATA_NUM_1]);
            D[JAIL_450].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Summon(x.side, Of("HERO_11bpt")); });
        }
        private static readonly short[] deathwings = { Of("NEW1_030"), Of("CORE_NEW1_030"), Of("OG_317"), Of("CORE_OG_317"), Of("DRG_026"),
            Of("CORE_DRG_026"), Of("CS3_036"), Of("CORE_CS3_036"), CATA_190h };
        private static readonly short[] cataclysms = { CATA_190t10, CATA_190t11, CATA_190t12, CATA_190t13 };
        private static void Unleash(Sim s, Ctx x)
        {
            if (x.n <= 0) return;
            var l = new short[4];
            int n = 0;
            for (int i = 0; i < 4; i++) if ((x.m >> i & 1) == 0) l[n++] = cataclysms[i];
            s.Ask(x, 0, First(l, n));
        }
        private static void Stage(short from, short to) => D[from].OnDeath((s, x) => s.Summon(x.side, to, s.Right(x)));
    }
}
