namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// The rest of the Hunter and Demon Hunter cards of today's Standard.
    internal static class PoolHunterDh
    {
        // Which minions were played on the owner's latest turn (two entity ids to a counter), for Untimely Death.
        private static readonly int Fresh0 = K.NewNote("minions just played a", K.OwnTurn, null);
        private static readonly int Fresh1 = K.NewNote("minions just played b", K.OwnTurn, null);
        private static readonly int Fresh2 = K.NewNote("minions just played c", K.OwnTurn, null);
        // Inside one action only.
        private static readonly int NiriDue = K.New("niri repeats", K.Turn, null);
        private static readonly int Slot0 = K.New("saucier slot a", K.Turn, null);
        private static readonly int Slot1 = K.New("saucier slot b", K.Turn, null);

        private static int KinLast, PetCost, Pet0, Pet1, Pet2, PetExtra;
        private static short[] seeds, companions;

        internal static void Register()
        {
            KinLast = Counter("minion types last turn");
            PetCost = Counter("companion cost");
            Pet0 = Counter("companion 1");
            Pet1 = Counter("companion 2");
            Pet2 = Counter("companion 3");
            PetExtra = Counter("extra companions");
            freshCounters = new[] { Fresh0, Fresh1, Fresh2 };
            companions = new[] { Of("NEW1_032"), Of("NEW1_033"), Of("NEW1_034") };
            seeds = new[] { Of("EDR_840t"), Of("EDR_840t1"), Of("EDR_840t2") };
            Hunter();
            DemonHunter();
        }
        private static int Counter(string name)
        {
            int i = Array.IndexOf(K.Name, name);
            if (i < 0) throw new InvalidOperationException("no counter " + name);
            return i;
        }

        private static void Hunter()
        {
            // Ebyssian: a played Dragon turns the held card into the big one; both give Dragons Rush.
            D[CATA_553].InHand(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || !D[e.card].Is(DRAGON)) return;
                int i = s.HandSlot(x.side, x.id);
                if (i >= 0) s.p[x.side].h[i].card = CATA_553t;
            });
            foreach (short c in new[] { CATA_553, CATA_553t }) D[c].OnPlay((s, x) => s.AddFx(x.side, CATA_553e));
            D[CATA_553e].WithAura((s, x) => { foreach (int id in s.Mins(x.side)) if (D[s.M(id).card].Is(DRAGON)) s.Lend(id, 0, 0, RUSH); });

            D[CATA_560].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nplay && s.Room(x.side) > 0; i++)
                {
                    var d = D[q.play[i]];
                    if (d.Type == Def.MINION && d.Cost == 1) s.Summon(x.side, d.id);
                }
            });

            D[CATA_566].OnPlay((s, x) =>
            {
                var l = new Ids();
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            })
                .OnPick((s, x, i) => { if (s.HandSlot(x.side, s.pickId[i]) >= 0) s.H(x.side, s.pickId[i]).Gain(CATA_566e); });
            D[CATA_566e].InHand(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) s.H(x.side, x.id).mod--; });

            D[CATA_820].OnCast((s, x) => { Tutor(s, x.side); Stock(s, x.side); });
            D[CATA_820t].OnCast((s, x) => Tutor(s, x.side));
            D[CATA_820t2].OnCast((s, x) => Stock(s, x.side));

            D[CORE_AT_062].OnCast((s, x) => { for (int i = 0; i < 3; i++) s.Summon(x.side, Of("CORE_FP1_011")); });
            D[Of("CORE_FP1_011")].OnDeath((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.BEAST), x.side, x.card,
                    PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });
            D[CORE_AV_337].OnDeath((s, x) =>
            {
                int at = s.Right(x);
                for (int i = 0; i < 2; i++) s.Summon(x.side, Of("AV_337t"), Math.Min(at + i, s.p[x.side].nb));
            });
            D[Of("AV_337t")].Done();
            D[CORE_BRM_013].OnCast((s, x) => { s.Zap(x, x.target, 3); if (s.p[x.side].nh == 0) s.Draw(x.side); });
            D[CORE_BT_201].OnDeath((s, x) =>
            {
                int n = x.dead ? s.corpse.Attack : s.M(x.id).Attack;
                s.Missiles(x, () => s.Foes(x.side), n);
            });
            D[CORE_DRG_256].On(Ev.Power, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 5);
            });
            D[CORE_DS1_185].OnCast((s, x) => s.Zap(x, x.target, 2));

            D[CORE_GIL_577].On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side == x.side || s.p[e.side].k[K.Cards] != 3 || s.Room(x.side) == 0) return;
                s.Reveal(x);
                s.Summon(x.side, Of("GIL_577t"));
            });
            D[Of("GIL_577t")].Done();

            D[CORE_NEW1_031].OnCast((s, x) => Companion(s, x, -1));
            D[CORE_TRL_111].OnPlay((s, x) => { if (s.CountRace(x.side, BEAST) > 0 && s.p[x.side].wId == x.id) s.p[x.side].wDur++; });
            D[CORE_TRL_900].OnPlay((s, x) => { for (int i = Side.HandMax - s.p[x.side].nh; i > 0; i--) s.ToHand(x.side, Of("TRL_348t")); });
            D[Of("TRL_348t")].Done();

            D[CORE_ULD_152].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side == x.side) return;
                var l = s.Living(s.Mins(e.side));
                if (!l.Any) return;
                s.Reveal(x);
                s.Destroy(s.Any(l));
            });

            D[DINO_403].OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int atk = 8 - s.M(x.target).Attack, hp = 8 - s.M(x.target).max, side = s.SideOf(x.target);
                short card = s.M(x.target).card;
                s.SetStats(x.target, 8, 8);
                s.Key(x.target, CHARGE);
                if (atk > 0 || hp > 0) s.Fire(new Evt { ev = Ev.Gain, side = side, who = x.target, card = card, n = Math.Max(0, atk),
                        other = Math.Max(0, hp) });
            });

            D[DINO_422].OnDeath((s, x) =>
            {
                int at = s.Right(x);
                var made = new Ids();
                int n = Math.Min(2, s.Room(x.side));
                for (int i = 0; i < n && s.Room(x.side) > 0; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.BEAST, minCost: 3,
                        maxCost: 3), x.side, x.card);
                    if (c == 0) continue;
                    int id = s.Summon(x.side, c, Math.Min(at, s.p[x.side].nb));
                    if (id != 0) { made.Add(id); at++; }
                    s.Settle();
                }
                foreach (int id in made)
                {
                    if (s.winner >= 0) return;
                    if (!s.Alive(id)) continue;
                    var l = s.Living(s.Foes(x.side));
                    if (!l.Any) return;
                    s.Fight(id, s.Any(l), false);
                }
            });

            D[EDR_014].OnPlay((s, x) =>
            {
                if (x.paid > 3) return;
                var l = s.Mins(1 - x.side);
                int n = Math.Min(2, l.n);
                var picked = new Ids();
                for (int i = 0; i < n; i++) { int k = s.Roll(l.n); picked.Add(l[k]); l.RemoveAt(k); }
                foreach (int id in picked)
                {
                    if (s.winner >= 0 || !s.On(x.id) || !s.Alive(x.id)) break;
                    if (!s.On(id) || !s.Alive(id)) continue;
                    s.Fight(x.id, id, false);
                }
            });

            D[EDR_262].OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                s.Zap(x, x.target, 3);
                if (s.Alive(x.target)) return;
                s.Settle();
                s.Summon(x.side, Of("EDR_850pe"));
            });
            D[EDR_263].Done();
            D[EDR_263a].OnCast((s, x) => s.Zap(x, Sim.Hero(1 - x.side), 4));
            D[EDR_263b].OnCast((s, x) => { s.Summon(x.side, Of("EDR_850pe")); s.Summon(x.side, Of("EDR_850pe")); });

            D[EDR_416].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Summon(x.side, EDR_416t); });
            D[EDR_416t].Done();

            D[EDR_481].OnPlay((s, x) => { if (s.On(x.id) && s.M(x.id).Attack >= 4) s.Copy(x.id, x.side, s.Right(x)); });

            D[EDR_853].On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && s.Room(x.side) > 0) Companion(s, x, s.Right(x)); });

            D[END_015].OnPlay((s, x) => { if (Kin(s, x.side, D[END_015])) Rattler(s, x); }).OnDeath(Rattler);

            D[FIR_909].OnCast((s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                var hit = new Ids();
                for (int i = 0; i < 3 && l.Any; i++) { int k = s.Roll(l.n); hit.Add(l[k]); l.RemoveAt(k); }
                s.ZapAll(x, hit, 2);
            });

            D[FIR_953].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != x.id || e.other <= 0 || !s.Alive(x.id)) return;
                s.Missiles(x, () => s.Foes(x.side), s.M(x.id).Attack);
            });

            D[FIR_960].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int best = 999, k = 0, at = -1;
                for (int i = 0; i < q.nh; i++)
                {
                    if (q.h[i].card <= 0 || !D[q.h[i].card].Is(BEAST)) continue;
                    int c = s.Cost(x.side, i);
                    if (c < best) { best = c; k = 0; }
                    if (c == best && s.Roll(++k) == 0) at = i;
                }
                if (at < 0) return;
                var h = q.h[at];
                h.id = 0;
                h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                s.ToHand(x.side, h);
            });

            D[JAIL_395].OnPlay((s, x) => { if (x.target != 0 && s.On(x.target) && s.M(x.target).Rattles) s.TriggerRattle(x.target); });

            D[JAIL_880].On(Ev.PlayMinion, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && s.On(e.who)
                    && s.M(e.who).Rattles) s.Key(e.who, RUSH);
            });

            D[MEND_302].OnPlay((s, x) =>
            {
                bool died = false;
                for (int i = 0; i < 3 && s.winner < 0; i++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (!l.Any) break;
                    int t = s.Any(l);
                    s.Hurt(x, t, 1);
                    if (t > 0 && !s.Alive(t)) died = true;
                }
                if (died) s.Missiles(x, () => s.Foes(x.side), 3);
            });

            D[MEND_305].OnCast((s, x) =>
            {
                if (x.target != 0) s.Buff(x.target, 2, 2);
                var q = s.p[x.side];
                int k = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.MINION && D[q.h[i].card].Is(BEAST) && s.Roll(++k) == 0) at = i;
                if (at >= 0) { q.h[at].atk += 2; q.h[at].hp += 2; }
            });

            D[TIME_042].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                while (q.nh > 0 && s.winner < 0) s.Discard(x.side, 0);
                s.ToHand(x.side, TIME_042t);
            });
            D[TIME_042t].OnCast((s, x) =>
            {
                if (s.On(x.target) && s.Alive(x.target)) s.Buff(x.target, 1, 1);
                s.ToHand(x.side, TIME_042t);
            });

            D[TIME_602].OnCast((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION,
                    race: SabberStoneCore.Enums.Race.BEAST, minCost: 3, maxCost: 3), x.side, x.card);
                if (c == 0) return;
                int id = s.Summon(x.side, c);
                if (id == 0) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any && s.On(id)) s.Fight(id, s.Any(l), false);
            });
            D[TIME_603].OnDeath((s, x) => { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Destroy(s.Any(l)); });
            D[TIME_605].OnPlay((s, x) => { if (s.On(x.id)) s.Copy(x.id, x.side, s.Right(x)); });

            // Untimely Death: the minion comes back once everything is over.
            Library.Rule(Ev.PlayMinion, (s, x, e) =>
            {
                var k = s.p[e.side].k;
                int id = e.who & 0xffff;
                foreach (int c in freshCounters)
                {
                    if ((k[c] & 0xffff) == 0)
                    {
                        k[c] |= id;
                        return;
                    }
                    if (k[c] >> 16 == 0) { k[c] |= id << 16; return; }
                }
            });
            D[TIME_620].On(Ev.Death, (s, x, e) =>
            {
                if (e.side != x.side || s.cur == x.side || !JustPlayed(s.p[x.side], e.who & 0xffff)) return;
                s.Reveal(x);
                s.AddFx(x.side, TIME_620, d: e.card, d2: e.n);
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++) for (int i = s.p[side].nx - 1; i >= 0; i--)
                    if (s.p[side].fx[i].code == TIME_620 && s.p[side].fx[i].d > 0)
                    {
                        short c = (short)s.p[side].fx[i].d;
                        int at = s.p[side].fx[i].d2;
                        s.RemoveFxAt(side, i);
                        s.Summon(side, c, Math.Min(at, s.p[side].nb));
                        s.Settle();
                    }
            });

            // Entity numbers differ between the engine and here, so these are read but not compared.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                side.k[Fresh0] = JustPlayed(g, c, 0);
                side.k[Fresh1] = JustPlayed(g, c, 2);
                side.k[Fresh2] = JustPlayed(g, c, 4);
            });

            // Whom each Timeway Warden holds. An entity number, so read but not compared.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nb; i++)
                    if (side.b[i].card == TIME_442 && g.IdEntityDic.TryGetValue(side.b[i].id, out var warden))
                        foreach (var one in SabberStoneCore.Actions.PayloadRules.Entries((SabberStoneCore.Model.Entities.IPlayable)warden,
                            1)) { side.b[i].d = one[SabberStoneCore.Actions.PayloadRules.Link]; break; }
            });

            // Silvermoon: each use moves on to the next age.
            Silvermoon(TIME_810, TIME_810t1, false, false);
            Silvermoon(TIME_810t1, TIME_810t2, true, false);
            Silvermoon(TIME_810t2, 0, true, true);

            D[TLC_822].On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                int k = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Is(BEAST) && s.Roll(++k) == 0) at = i;
                if (at >= 0) q.h[at].mod--;
            });

            // Odd Map: play the pick and also take one of the others. d: the other two, d2: the pick.
            D[TLC_824].OnCast((s, x) =>
            {
                var pool = s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.ControllerAndNeutral, type: CardType.MINION,
                    race: SabberStoneCore.Enums.Race.BEAST, attackParity: 1, discoverFallback: true), x.side, x.card);
                x.n = Math.Min(3, pool.Length);
                s.Discover(x, pool);
            }).OnPick((s, x, i) =>
            {
                short chosen = s.pick[i];
                int others = 0;
                for (int k = 0; k < x.n; k++) if (k != i) others = others << 16
                    | (ushort)s.pick[k];
                bool room = s.p[x.side].nh < Side.HandMax;
                s.Take(x, i);
                if (room && others != 0) s.AddFx(x.side, TLC_824e, d: Order(others), d2: chosen);
            });
            D[TLC_824e].ThisTurn().On(Ev.AfterPlay, (s, x, e) =>
            {
                var q = s.p[x.side];
                int others = 0, chosen = 0;
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) { others = q.fx[i].d; chosen = q.fx[i].d2; }
                if (e.side != x.side || e.card != chosen) return;
                s.EndFx(x);
                short a = (short)(others >> 16), b = (short)(others & 0xffff);
                x.auto = false;
                if (a > 0) s.Ask(x, 1, a, b); else s.Ask(x, 1, b);
            }).OnPick((s, x, i) => s.ToHand(x.side, s.pick[i]))
                .Reads(e => Order(Stored(e, 2, 0) << 16 | Stored(e, 2, 1)), e => Stored(e, 1, 0));

            D[TLC_827].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Buff(x.id, 1, 0); })
                .InHand(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.H(x.side, x.id).atk++; })
                .InDeck(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Dk(x.side, x.id).atk++; });

            D[TLC_828].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                foreach (int id in s.Mins(x.side)) if (D[s.M(id).card].Is(BEAST)) s.Buff(id, 2, 2);
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                    && D[q.h[i].card].Is(BEAST)) { q.h[i].atk += 2; q.h[i].hp += 2; }
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION
                    && D[q.d[i].card].Is(BEAST)) { q.d[i].atk += 2; q.d[i].hp += 2; }
            });

            // Niri: 1-Cost minions double, 1-Cost spells are cast again.
            D[TLC_836].On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && e.n == 1 && s.On(e.who)
                    && s.SideOf(e.who) == x.side) s.Buff(e.who, s.M(e.who).Attack, s.M(e.who).hp);
            })
                .On(Ev.Cast, (s, x, e) => { if (e.side == x.side && e.n == 1) s.p[x.side].k[NiriDue] = e.who; });
            Library.Rule(Ev.AfterCast, (s, x, e) =>
            {
                var k = s.p[e.side].k;
                if (k[NiriDue] != e.who || e.who == 0) return;
                k[NiriDue] = 0;
                s.CastFor(e.side, e.card, e.other, ask: true);
                // The engine counts the spell only once the repeat's question is answered.
                if (s.npick > 0) { k[K.SpellsGame]--; s.Then(x, (s, x) => s.p[x.side].k[K.SpellsGame]++); }
            });
        }

        private static void DemonHunter()
        {
            D[CATA_529].WithCost((Sim s, int side, ref Held h) => -s.p[side].k[K.Fel]);

            D[CATA_533].OnCast((s, x) =>
            {
                for (int i = 0; i < (x.outcast ? 2 : 1); i++)
                {
                    var l = s.Living(s.Mins(1 - x.side));
                    if (!l.Any) return;
                    var two = new Ids();
                    two.Add(l[0]);
                    two.Add(l[l.n - 1]);
                    s.ZapAll(x, two, 5);
                    if (x.outcast && i == 0) s.Settle();
                }
            });

            D[CATA_697].OnPlay((s, x) =>
            {
                var l = new Ids();
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL
                    && D[q.h[i].card].School == FEL) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            })
                .OnPick((s, x, i) =>
                {
                    int at = s.HandSlot(x.side, s.pickId[i]);
                    if (at < 0) return;
                    var h = s.p[x.side].h[at];
                    h.id = 0;
                    h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                    s.ToHand(x.side, h);
                });

            D[CATA_699].OnPlay((s, x) => { x.n = 3; Drain(s, x); }).OnPick((s, x, i) =>
            {
                int t = s.pickId[i];
                if (s.On(t))
                {
                    ref Min m = ref s.M(t);
                    int n = Math.Min(3, Math.Max(0, (int)m.hp));
                    if (n > 0) { m.max -= (short)n; m.hp -= (short)n; s.Buff(x.id, 0, n); }
                    s.Settle();
                }
                x.n--;
                Drain(s, x);
            });

            D[CORE_BT_035].OnCast((s, x) => { s.BuffTurn(Sim.Hero(x.side), 2); s.Draw(x.side); });
            D[CORE_BT_321].OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON), x.side, x.card)));
            D[CORE_BT_351].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Buff(x.id, 1, 0); });
            D[CORE_BT_416].OnPlay((s, x) => s.AddFx(x.side, Of("BT_416e")));
            D[Of("BT_416e")].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.MINION
                && D[h.card].Is(DEMON) ? cost - 2 : cost)
                .On(Ev.PlayMinion, (s, x, e) => { if (e.side == x.side && D[e.card].Is(DEMON)) s.EndFx(x); });
            D[CORE_BT_480].OnPlay((s, x) => { if (x.outcast) s.Draw(x.side); });
            D[CORE_BT_493].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Missiles(x, () => s.Foes(x.side), 6); });
            D[CORE_BT_510].On(Ev.AfterAttack, (s, x, e) => { if (e.other == x.id) s.HurtAll(x, s.Foes(x.side), 1); });

            D[CORE_CATA_001].WithAura((s, x) => s.Lend(Sim.Hero(x.side), 0, 0, IMMUNE)).OnPlay((s, x) => s.AddFx(x.side, CORE_CATA_001e));
            D[CORE_CATA_001e].ThisTurn().WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side
                && D[h.card].Type == Def.MINION && D[h.card].Is(DEMON) ? 0 : cost)
                .On(Ev.PlayMinion, (s, x, e) => { if (e.side == x.side && D[e.card].Is(DEMON)) s.EndFx(x); });

            D[CORE_TTN_866].On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Mins(1 - x.side);
                var order = new int[8];
                int n = 0;
                foreach (int id in l)
                {
                    int at = n++;
                    while (at > 0
                        && s.M(order[at - 1]).order > s.M(id).order) { order[at] = order[at - 1]; at--; }
                    order[at] = id;
                }
                for (int i = 0; i < n && s.winner < 0; i++)
                {
                    if (!s.On(x.id) || !s.Alive(x.id)) return;
                    if (s.On(order[i]) && s.Alive(order[i])) s.Fight(order[i], x.id, false);
                }
            });

            D[CORE_WC_701].OnDeath((s, x) => s.HurtAll(x, s.Mins(1 - x.side), 1));

            // Skittish Saucier: its hand slot is noted as the mana is paid, while it is still there.
            D[DINO_137].InHand(Ev.Spend, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var k = s.p[x.side].k;
                int note = (x.id & 0xfffff) << 4 | x.pos;
                if (k[Slot0] == 0 || k[Slot0] >> 4 == (x.id & 0xfffff)) k[Slot0] = note; else k[Slot1] = note;
            }).OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int id = x.id & 0xfffff, at = q.k[Slot0] >> 4 == id ? q.k[Slot0] & 15 : q.k[Slot1] >> 4 == id
                    ? q.k[Slot1] & 15 : -1;
                if (at < 0) return;
                for (int i = at - 1; i <= at; i++) if (i >= 0 && i < q.nh) q.h[i].mod--;
            });

            D[DINO_138].OnPlay((s, x) =>
            {
                if (!Kin(s, x.side, D[DINO_138])) return;
                var l = s.Mins(1 - x.side);
                if (!l.Any) return;
                var two = new Ids();
                two.Add(l[0]);
                if (l.n > 1) two.Add(l[l.n - 1]);
                s.HurtAll(x, two, 6);
            });

            D[EDR_421].On(Ev.AfterAttack, (s, x, e) => { if (e.who == x.id) s.D(x)++; })
                .OnDeath((s, x) => s.HurtAll(x, s.Foes(x.side), 1 + x.n))
                .Reads(e => Math.Max(0, e[Tag.TAG_SCRIPT_DATA_NUM_1] - 1));

            D[EDR_493].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++)
                {
                    var h = q.h[i];
                    if (h.card <= 0 || D[h.card].Type != Def.MINION) continue;
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON), x.side,
                        x.card, PoolDestination.Hand);
                    if (c == 0) continue;
                    var n = Sim.Fresh(c, h.st);
                    n.id = h.id;
                    n.born = h.born;
                    n.atk = (short)(D[h.card].Atk + h.atk - D[c].Atk);
                    n.hp = (short)(D[h.card].Hp + h.hp - D[c].Hp);
                    n.mod = (sbyte)(Sim.Printed(h) + h.mod - D[c].Cost);
                    q.h[i] = n;
                }
            });

            D[EDR_841].OnPlay((s, x) => { if (s.Room(x.side) > 0) s.Summon(x.side, s.Random(seeds), s.Right(x)); })
                .OnDeath((s, x) => { if (s.Room(x.side) > 0) s.Summon(x.side, s.Random(seeds), s.Right(x)); });

            D[EDR_842].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side) || s.SideOf(e.other) == x.side || e.other == 0) return;
                var l = s.Living(s.Foes(x.side));
                l.Remove(e.other);
                if (l.Any) s.Hurt(x, s.Any(l), s.HeroAtk(x.side));
            });

            D[EDR_882].OnCast((s, x) =>
            {
                var pool = s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 5, race: SabberStoneCore.Enums.Race.DEMON),
                    x.side, x.card);
                x.n = Math.Min(3, pool.Length);
                s.Discover(x, pool, gifts: true);
            }).OnPick((s, x, i) =>
            {
                var card = new short[2];
                var gift = new short[2];
                int n = 0;
                for (int k = 0; k < x.n && n < 2; k++) if (k != i) { card[n] = s.pick[k]; gift[n++] = s.pickGift[k]; }
                s.Take(x, i);
                // The two go in as one shuffle.
                int count = Array.IndexOf(K.Name, "shuffles into own deck"), before = s.p[x.side].k[count];
                for (int k = 0; k < n; k++)
                {
                    var h = Sim.Fresh(card[k]);
                    if (gift[k] != 0) Gifts.Give(s, x.side, ref h, gift[k], false);
                    s.IntoDeck(x.side, h);
                }
                if (s.p[x.side].k[count] > before + 1) s.p[x.side].k[count] = (short)(before + 1);
            });

            D[EDR_890].OnDeath((s, x) => { var q = s.p[x.side]; if (q.nh > 0) q.h[q.nh - 1].mod -= 2; });

            D[END_006].OnPlay((s, x) => { s.AddFx(x.side, END_006e, d: 2); s.BuffTurn(Sim.Hero(x.side), 3); });
            D[END_006e].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                s.BuffTurn(Sim.Hero(x.side), 3);
                ref int d = ref s.D(x);
                if (--d <= 0) s.EndFx(x);
            }).Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);

            D[FIR_902].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                s.EndFx(x);
                s.Missiles(x, () => s.Foes(x.side), s.Boost(x, 6));
            });

            D[FIR_952].OnPlay((s, x) =>
            {
                if (!s.Discover(x,
                    s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 7), x.side, x.card))) Cheapen(s, x.side);
            })
                .OnPick((s, x, i) => { s.Take(x, i); Cheapen(s, x.side); });

            D[JAIL_721].On(Ev.AfterSummon, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && D[e.card].Is(DEMON) && s.On(e.who)
                    && s.On(x.id)) { int atk = s.M(e.who).Attack, hp = s.M(e.who).hp; s.Buff(x.id, atk, hp); }
            });

            D[JAIL_734].OnPlay((s, x) => { if (s.p[x.side].nd == 0) s.Buff(x.id, 4, 4); else s.DiscoverDeck(x, h => true); })
                .OnPick((s, x, i) => s.TakeId(x.side, s.pickId[i]));

            D[JAIL_890].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => D[h.card].Type == Def.MINION ? cost + 2 : cost);

            D[TIME_021].OnPlay((s, x) => { if (x.outcast) s.AddFx(x.side, Of("BE_784e")); });
            D[Of("BE_784e")].WithAura((s, x) => s.Lend(Sim.Hero(x.side), 0, 0, IMMUNE))
                .On(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });

            D[TIME_022].WithCost((Sim s, int side, ref Held h) =>
            {
                for (int q = 0; q < 2; q++) for (int i = 0; i < s.p[q].nb; i++)
                    if ((s.p[q].b[i].fl & DORMANT) != 0) return -4;
                return 0;
            });

            D[TIME_441].OnCast((s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                var hit = new Ids();
                for (int i = 0; i < 2 && l.Any; i++) { int k = s.Roll(l.n); hit.Add(l[k]); l.RemoveAt(k); }
                s.ZapAll(x, hit, 4);
            });

            // Timeway Warden: d is who it holds.
            D[TIME_442].OnPlay((s, x) =>
            {
                int t = x.target;
                if (t <= 0 || !s.On(t) || !s.On(x.id) || s.SideOf(t) == x.side) return;
                s.Sleep(t, 255);
                if (s.On(t) && (s.M(t).fl & DORMANT) != 0) s.M(x.id).d = t;
            }).OnDeath((s, x) => { if (x.n != 0) s.Awaken(x.n); });

            D[TIME_443].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                bool attack = true;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card <= 0
                    || D[q.d[i].card].Type == Def.MINION) attack = false;
                var made = new Ids();
                int a = s.Summon(x.side, TIME_443t);
                if (a != 0) made.Add(a);
                s.Settle();
                a = s.Summon(x.side, TIME_443t2);
                if (a != 0) made.Add(a);
                s.Settle();
                if (!attack) return;
                foreach (int id in made)
                {
                    if (s.winner >= 0) return;
                    if (!s.On(id) || !s.Alive(id)) continue;
                    var foes = s.Living(s.Foes(x.side));
                    if (!foes.Any) return;
                    int low = 9999;
                    foreach (int f in foes) low = Math.Min(low, s.HpOf(f));
                    var l = new Ids();
                    foreach (int f in foes) if (s.HpOf(f) == low) l.Add(f);
                    s.Fight(id, s.Any(l), false);
                }
            });

            // The engine takes the charge when the question is asked; the core takes it after the answer.
            D[TIME_446].OnUse((s, x) =>
            {
                s.Discover(x, s.Pool(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON, minCost: 5),
                    x.side, x.card));
                if (s.npick > 0 && !s.Retire(x) && s.Find(x.id, out int q, out int at)) { s.p[q].b[at].hp--; s.p[q].b[at].atkN = 2; }
            }).OnPick((s, x, i) =>
            {
                if (s.Find(x.id, out int q, out int at)) s.p[q].b[at].hp++;
                s.Take(x, i);
                if (NoMinions(s, x.side)) s.AddFx(x.side, TIME_446e);
            });
            D[TIME_446e].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.MINION ? 1
                : cost)
                .On(Ev.PlayMinion, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });

            D[TIME_448].OnCast((s, x) => Look(s, x, 0)).OnPick((s, x, i) =>
            {
                s.Take(x, i);
                if (x.stage == 0) { Look(s, x, 1); return; }
                Alone(s, x.side);
            });

            D[TLC_633].Aims(D[TLC_633].Aim, (s, side, id) => id > 0 && D[s.M(id).card].Races != 0)
                .OnPlay((s, x) => { if (x.target != 0 && s.On(x.target)) s.Hurt(x, x.target, 6); });
            D[TLC_840].On(Ev.AfterAttack, (s, x, e) => { if (e.who == x.id) s.Hurt(x, Sim.Hero(1 - x.side), 2); });

            // Toru: the minions in hand go into jars; the jar remembers which.
            D[TLC_841].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++)
                {
                    var h = q.h[i];
                    if (h.card <= 0 || D[h.card].Type != Def.MINION) continue;
                    var n = Sim.Fresh(TLC_841t, (ushort)(h.st & ~(Held.PREPARED | Held.GIFTED | Held.CANPREPARE)));
                    n.id = h.id;
                    n.born = h.born;
                    n.Gain(TLC_841e, h.card);
                    q.h[i] = n;
                }
            });
            D[TLC_841t].Done();
            D[TLC_841e].OnDeath((s, x) => { if (x.n > 0) s.Summon(x.side, (short)x.n, s.Right(x)); }).Reads(Jarred).Secretive = true;
            // What the enemy's jars hold is not shown: any minion its class can have.
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                short[] any = null;
                for (int i = 0; i < q.nb; i++) for (int k = 0; k < 4; k++) if (q.b[i].E(k).code == TLC_841e)
                {
                    int cls = q.cls;
                    any ??= s.Where(1 - me, "jars of " + cls, d => d.Collectible && d.Standard && d.Written
                        && d.Type == Def.MINION && ((d.Classes >> cls & 1) != 0 || d.Cls == Db.NEUTRAL));
                    q.b[i].E(k).d = any.Length > 0 ? any[roll(any.Length)] : 0;
                }
            });

            D[TLC_901].OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int races = D[s.M(x.target).card].Races;
                var hit = new Ids();
                foreach (int id in s.AllMinions(x.side))
                {
                    int r = D[s.M(id).card].Races;
                    if (id == x.target || (r & races) != 0 || races != 0 && (r >> Def.RaceBit(ALL) & 1) != 0 || r != 0
                        && (races >> Def.RaceBit(ALL) & 1) != 0) hit.Add(id);
                }
                s.ZapAll(x, hit, 3);
            });

            D[TLC_903].OnPlay((s, x) => { if (Kin(s, x.side, D[TLC_903])) s.BuffTurn(Sim.Hero(x.side), 5); });

            D[CS3_020].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side) || e.other == 0 || s.SideOf(e.other) == x.side || !s.Alive(x.id)
                    || !s.Alive(e.other)) return;
                s.Fight(x.id, e.other, false);
            });
        }

        // ---- shared -----------------------------------------------------------------------------------------------------
        private static bool Kin(Sim s, int side, Def d)
        {
            int k = s.p[side].k[KinLast];
            return (k & d.Races) != 0
                || (k >> Def.RaceBit(ALL) & 1) != 0 && d.Races != 0;
        }
        private static void Companion(Sim s, Ctx x, int at)
        {
            var q = s.p[x.side];
            short Pick(int i) => q.k[PetCost] > 0 ? (short)q.k[i == 0 ? Pet0 : i == 1 ? Pet1 : Pet2] : companions[i];
            if (s.Room(x.side) > 0) s.Summon(x.side, Pick(s.Roll(3)), at);
            for (int k = q.k[PetExtra]; k > 0 && s.Room(x.side) > 0; k--) s.Summon(x.side, Pick(s.Roll(3)));
        }
        private static void Rattler(Sim s, Ctx x)
        {
            short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, keyword: Tag.DEATHRATTLE), x.side, x.card,
                PoolDestination.Hand);
            if (c > 0) s.ToHand(x.side, c, -2);
        }
        private static void Tutor(Sim s, int side) { for (int i = 0; i < 3; i++) s.DrawWhere(side, h => D[h.card].Type == Def.MINION); }
        private static void Stock(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) { q.h[i].atk += 2; q.h[i].hp += 2; }
        }
        private static void Cheapen(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL
                && D[q.h[i].card].School == FEL) q.h[i].mod--;
        }
        private static void Drain(Sim s, Ctx x)
        {
            if (x.n <= 0 || !s.On(x.id)) return;
            var l = s.Mins(1 - x.side);
            if (l.Any) s.AskIds(x, 0, l);
        }
        private static bool NoMinions(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nd; i++) if (q.d[i].card <= 0 || D[q.d[i].card].Type == Def.MINION) return false;
            return true;
        }
        private static void Look(Sim s, Ctx x, int stage)
        {
            if (!s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION), x.side, x.card), stage)) Alone(s, x.side);
        }
        private static void Alone(Sim s, int side)
        {
            if (!NoMinions(s, side)) return;
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) q.h[i].mod -= 2;
        }
        private static void Silvermoon(short now, short next, bool spill, bool lowest)
        {
            D[now].OnUse((s, x) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                if (lowest && l.Any)
                {
                    int low = 9999;
                    foreach (int id in l) low = Math.Min(low, s.HpOf(id));
                    for (int i = l.n - 1; i >= 0; i--) if (s.HpOf(l[i]) != low) l.RemoveAt(i);
                }
                if (l.Any)
                {
                    int t = s.Any(l), over = spill ? Math.Max(0, 5 - s.HpOf(t)) : 0;
                    s.Hurt(x, t, 5);
                    if (over > 0) s.Hurt(x, Sim.Hero(1 - x.side), over);
                }
                if (next != 0 && s.On(x.id)) s.M(x.id).card = next;
            });
        }
        private static int JustPlayed(SabberStoneCore.Model.Game g, SabberStoneCore.Model.Entities.Controller c, int skip)
        {
            int turn = g.Turn;
            if (c != g.CurrentPlayer)
            {
                turn = 0;
                foreach (var t in g.HistoryFacts.Query.Events<TurnStartedFact>())
                    if (t.ControllerId == c.Id && t.Turn < g.Turn) turn = t.Turn;
            }
            int n = 0, got = 0;
            foreach (var play in g.HistoryFacts.Query.Plays())
            {
                if (play.ControllerId != c.Id || play.Turn != turn || !play.DefinitionKnown
                    || Db.Of(Cards.FromAssetId(play.DbfId)) is var i && (i <= 0 || D[i].Type != Def.MINION)) continue;
                if (n >= skip && n < skip + 2) got |= (play.EntityId & 0xffff) << (n - skip) * 16;
                n++;
            }
            return got;
        }
        private static int[] freshCounters;
        private static bool JustPlayed(Side q, int id)
        {
            foreach (int c in freshCounters) if ((q.k[c] & 0xffff) == id
                || (int)((uint)q.k[c] >> 16) == id) return true;
            return false;
        }
        private static int Order(int two) { int a = two >> 16, b = two & 0xffff; return a > b ? b << 16 | a : two; }
        private static int Stored(SabberStoneCore.Model.Entities.IEntity e, int slot, int i)
        {
            var l = SabberStoneCore.Actions.PayloadRules.Entries((SabberStoneCore.Model.Entities.IPlayable)e, slot).ToList();
            return i < l.Count ? Db.Of(l[i].Card) : 0;
        }
        private static int Jarred(SabberStoneCore.Model.Entities.IEntity e)
        {
            foreach (var one in SabberStoneCore.Actions.PayloadRules.Entries((SabberStoneCore.Model.Entities.IPlayable)e,
                1)) return Db.Of(one.Card);
            return 0;
        }
    }
}
