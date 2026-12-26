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

    /// Today's Warlock and Warrior cards.
    internal static class PoolWarlockWarrior
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static short shred;

        internal static void Register()
        {
            shred = Of("TIME_025t");
            Warlock();
            Warrior();
        }

        // ---- Warlock -------------------------------------------------------------------------------------------------------
        // Follow the Evidence: how many grants lie on hand cards (so that playing one can be noticed), and how many are due.
        private static readonly int Granted = K.New("evidence grants in hand", K.Game, (g, c) => c != g.CurrentPlayer ? 0
            : c.HandZone.Sum(h => h.AppliedEnchantments?.Count(e => e.Card.Id == "CAP_402e") ?? 0));
        private static readonly int Due = K.New("evidence due", K.Game, null);
        // Harsh Sentence waits for the other player's turn.
        private static readonly int Sentences = K.New("harsh sentences waiting", K.Game, (g, c) =>
        {
            int last = 0;
            foreach (var t in g.HistoryFacts.Query.Events<TurnStartedFact>()) if (t.ControllerId != c.Id) last = t.Turn;
            return g.HistoryFacts.Query.Plays().Count(f => f.ControllerId == c.Id && f.Turn > last && f.DefinitionKnown
                && f.DbfId == Cards.FromId("CAP_404").AssetId);
        });

        private static int Grants(Side q, short code)
        {
            int n = 0;
            for (int i = 0; i < q.nh; i++)
            {
                if (q.h[i].e0.code == code) n++;
                if (q.h[i].e1.code == code) n++;
                if (q.h[i].e2.code == code) n++;
            }
            return n;
        }
        private static void Drop(ref Held h, short code)
        {
            for (int k = 0; k < 3; k++) if (h.E(k).code == code) { for (; k < 2; k++) h.E(k) = h.E(k + 1); h.e2 = default; return; }
        }
        private static int Temps(Side q) { int n = 0; for (int i = 0; i < q.nh; i++) if (q.h[i].Is(Held.TEMP)) n++; return n; }
        private static void Summons(Sim s, Ctx x, short card, int n)
        {
            int at = s.Right(x);
            for (int i = 0; i < n; i++) if (s.Summon(x.side, card, Math.Min(at, s.p[x.side].nb)) != 0) at++;
        }
        private static void RandomDiscard(Sim s, int side) { var q = s.p[side]; if (q.nh > 0) s.Discard(side, s.Roll(q.nh)); }

        /// A random deck card that fits, or -1.
        private static int DeckPick(Sim s, int side, Func<Held, bool> fits)
        {
            var q = s.p[side];
            int n = 0, at = -1;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && fits(q.d[i]) && s.Roll(++n) == 0) at = i;
            if (s.nhint > 0 && n > 1 && s.Roll(8) != 0)
                for (int k = 0; k < s.nhint; k++)
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card == s.hint[k] && fits(q.d[i]) && s.Roll(2) == 0) at = i;
            return at;
        }

        private static bool CastShred(Sim s, Ctx x)
        {
            int at = DeckPick(s, x.side, h => h.card == shred);
            if (at < 0) return false;
            var h = s.p[x.side].d[at];
            s.RemoveDeck(x.side, at);
            s.CastFor(x.side, shred, h: h);
            s.Settle();
            return true;
        }

        private static void Warlock()
        {
            short imp = Of("CAP_400t2t"), evidence = Of("CAP_402e"), sentence = Of("CAP_404e"), roved = Of("CAP_406e");
            // Imp-formants: summoned for the other player when their owner draws them.
            D[imp].OnDrawn((s, x) =>
            {
                int at = s.HandSlot(x.side, x.id);
                if (at < 0) return;
                var h = s.p[x.side].h[at];
                s.RemoveHand(x.side, at);
                if (s.Room(1 - x.side) > 0) s.Put(1 - x.side, s.Body(imp, h));
                s.Draw(x.side);
            });
            Card("CAP_400").OnDeath((s, x) => ImpsIn(s, 1 - x.side, 2));
            Card("CAP_401").OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                int at = DeckPick(s, foe, h => h.card == imp);
                if (at < 0) return;
                var q = s.p[foe];
                var h = q.d[at];
                s.RemoveDeck(foe, at);
                h.atk += 2;
                h.hp += 2;
                h.st |= Held.PUB;
                q.d[q.nd++] = h;
            });
            Card("CAP_401e").Done();
            Card("CAP_402").OnCast(Evidence);
            D[evidence].Keep();
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                var q = s.p[e.side];
                if (q.k[Granted] == 0) return;
                int now = Grants(q, evidence);
                if (now < q.k[Granted]) q.k[Due] = q.k[Granted] - now;
                q.k[Granted] = now;
            });
            Library.Rule(Ev.AfterPlay, (s, x, e) =>
            {
                var q = s.p[e.side];
                int n = q.k[Due];
                if (n == 0) return;
                q.k[Due] = 0;
                if (e.who > 0 && s.On(e.who)) while (s.M(e.who).Drop(evidence)) { }
                for (int i = 0; i < n; i++) Evidence(s, new Ctx { side = e.side, id = e.who, card = evidence, auto = true });
            });
            Library.TurnEnds.Add((s, me) =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    if (q.k[Granted] == 0) continue;
                    for (int i = 0; i < q.nh; i++) while (q.h[i].With(evidence)) Drop(ref q.h[i], evidence);
                    for (int i = 0; i < q.nb; i++) while (q.b[i].With(evidence)) q.b[i].Drop(evidence);
                    q.k[Granted] = 0;
                    q.k[Due] = 0;
                }
            });
            Card("CAP_403").OnCast((s, x) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                for (int k = 0; k < 2 && l.Any; k++) { int i = s.Roll(l.n); s.Destroy(l[i]); l.RemoveAt(i); }
                s.Settle();
                if (s.winner >= 0) return;
                var q = s.p[1 - x.side];
                var kinds = new short[Side.DeckMax];
                int n = 0;
                for (int i = 0; i < q.nd; i++)
                    if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION && Array.IndexOf(kinds, q.d[i].card, 0, n) < 0)
                        kinds[n++] = q.d[i].card;
                if (n > 0) s.Discover(x, First(kinds, n));
            }).OnPick((s, x, i) =>
            {
                int foe = 1 - x.side;
                short c = s.pick[i];
                int at = DeckPick(s, foe, h => h.card == c);
                if (at < 0) return;
                var q = s.p[foe];
                var h = q.d[at];
                s.RemoveDeck(foe, at);
                h.st |= Held.PUB;
                q.d[q.nd++] = h;
            });
            Card("CAP_404").OnCast((s, x) => { ImpsIn(s, 1 - x.side, 2); s.p[x.side].k[Sentences]++; });
            Library.Rule(Ev.TurnStart, (s, x, e) =>
            {
                var q = s.p[1 - e.side];
                int n = q.k[Sentences];
                if (n == 0) return;
                q.k[Sentences] = 0;
                for (int i = 0; i < n; i++) s.AddFx(1 - e.side, sentence);
            });
            D[sentence].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side != x.side && D[h.card].Type == Def.MINION ? cost
                + 2 : cost)
                .On(Ev.TurnEnd, (s, x, e) => { if (e.side != x.side) s.EndFx(x); });
            Card("CAP_406").OnPlay((s, x) => s.AddFx(x.side, roved));
            D[roved].On(Ev.Summon, (s, x, e) => { if (e.side == x.side && e.card == imp) s.Buff(e.who, 2, 2); });
            Card("CAP_406e2").Done();

            Card("CATA_490").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            })
                .OnPick((s, x, i) => { int at = s.HandSlot(x.side, s.pickId[i]); if (at >= 0) s.Discard(x.side, at); });
            // Duke of Below: the engine adds the bonus to the body itself; d is what it has added.
            Card("CATA_493").OnEnter((s, x) =>
            {
                ref Min m = ref s.M(x.id);
                if ((m.fl & SILENCED) != 0) return;
                int n = 2 * s.p[x.side].k[K.Discards], more = n - m.d;
                m.d = n;
                m.atk += (short)more;
                m.max += (short)more;
                m.hp += (short)more;
            })
                .On(Ev.Discard, (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    ref Min m = ref s.M(x.id);
                    m.d += 2;
                    m.atk += 2;
                    m.max += 2;
                    m.hp += 2;
                })
                .Reads(e => e is Minion b ? b.AppliedEnchantments?.FirstOrDefault(a =>
                a.Card.Id == "CATA_493e")?[Tag.TAG_SCRIPT_DATA_NUM_1] ?? 0 : 0);
            var bound = Card("CATA_493e");
            bound.Done();
            bound.ReadByCard = true;
            Card("CATA_494").On(Ev.Discard, (s, x, e) =>
            {
                if (e.side == x.side && e.card > 0
                    && D[e.card].Type == Def.MINION) s.Summon(x.side, e.card, s.Right(x));
            });
            Card("CATA_498").OnCast((s, x) =>
            {
                var l = s.Mins(1 - x.side);
                var two = new Ids();
                for (int k = 0; k < 2 && l.Any; k++) { int i = s.Roll(l.n); two.Add(l[i]); l.RemoveAt(i); }
                s.ZapAll(x, two, D[x.card].Num1 + x.held.d);
            }).InHand(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.H(x.side, x.id).d++; })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] is var v && v > 0 ? Math.Max(0, v - e.Card[Tag.TAG_SCRIPT_DATA_NUM_1]) : 0);
            var acolytes = Card("CATA_499");
            short acolyte = acolytes.id;
            Do two1 = (s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1), x.side, acolyte);
                    if (c > 0) s.Summon(x.side, c);
                }
            };
            acolytes.OnCast(two1);
            Library.Rule(Ev.Discard, (s, x, e) =>
            {
                if (e.card == acolyte) two1(s,
                    new Ctx { side = e.side, id = e.who, card = acolyte, auto = true });
            });
            // Destructive Phoenix: the burning card goes after three of its owner's turn ends, this one included.
            short phoenix = Of("CATA_EVENT_001"), fire = Of("CATA_EVENT_001e");
            D[phoenix].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (!q.h[i].With(fire)) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            })
                .OnPick((s, x, i) => { int at = s.HandSlot(x.side, s.pickId[i]); if (at >= 0) s.p[x.side].h[at].Gain(fire, 3); });
            D[fire].Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_2]).InHand(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                if (--s.D(x) > 0) return;
                int at = s.HandSlot(x.side, x.id);
                if (at < 0) return;
                s.Discard(x.side, at);
                s.Settle();
                if (s.winner < 0 && s.Room(x.side) > 0) s.Summon(x.side, phoenix);
                s.Settle();
            });
            Library.Rule(Ev.PlayMinion, (s, x, e) => { if (s.On(e.who)) s.M(e.who).Drop(fire); });

            Card("CORE_BOT_222").OnCast((s, x) => { var l = new Ids(); l.Add(x.target); l.Add(Sim.Hero(x.side)); s.ZapAll(x, l, 4); });
            Card("CORE_EX1_310").OnPlay((s, x) => { RandomDiscard(s, x.side); RandomDiscard(s, x.side); });
            Card("CORE_EX1_319").OnPlay((s, x) => s.Hurt(x, Sim.Hero(x.side), 3));
            // Lord Jaraxxus and INFERNO!
            Card("CORE_EX1_323").OnPlay((s, x) => s.Equip(x.side, Of("EX1_323w")));
            Card("EX1_323w").Done();
            Card("EX1_tk33").OnUse((s, x) => s.Summon(x.side, Of("EX1_tk34")));
            Card("EX1_tk34").Done();
            Card("CORE_ICC_407").OnPlay((s, x) => s.Mill(1 - x.side));
            Card("CORE_LOOT_013").OnPlay((s, x) => s.Hurt(x, Sim.Hero(x.side), 2));
            short walker = Of("CS2_065");
            D[walker].Done();
            Card("CORE_LOOT_368").OnDeath((s, x) => Summons(s, x, walker, 3));
            Card("CORE_SCH_181").OnPlay((s, x) =>
            {
                int to = s.Right(x);
                var q = s.p[x.side];
                for (int zone = 0; zone < 2 && s.Room(x.side) > 0; zone++)
                {
                    if (zone == 0)
                    {
                        int n = 0, at = -1;
                        for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                            && D[q.h[i].card].Is(DEMON) && s.Roll(++n) == 0) at = i;
                        if (at < 0) continue;
                        var h = q.h[at];
                        s.RemoveHand(x.side, at);
                        s.Join(x.side);
                        var m = s.Body(h.card, h);
                        m.id = h.id;
                        if (s.Put(x.side, m, Math.Min(to, q.nb)) != 0) to++;
                    }
                    else
                    {
                        int at = DeckPick(s, x.side, h => D[h.card].Type == Def.MINION && D[h.card].Is(DEMON));
                        if (at < 0) continue;
                        var h = q.d[at];
                        s.RemoveDeck(x.side, at);
                        var m = s.Body(h.card, h);
                        m.id = h.id;
                        s.Put(x.side, m, Math.Min(to, q.nb));
                    }
                }
            });
            Card("CORE_SW_088").OnCast((s, x) => { s.Zap(x, x.target, 3); for (int i = 0; i < 2; i++) s.Summon(x.side, walker); });
            Card("CORE_ULD_165").OnPlay((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target)) return;
                int hp = s.M(x.target).hp;
                s.Destroy(x.target);
                s.Hurt(x, Sim.Hero(x.side), hp);
            });
            Card("CORE_WON_096").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(minCost: 1, maxCost: 1), x.side, x.card)));
            Card("CORE_YOD_026").OnDeath((s, x) =>
            {
                var l = s.Living(s.Mins(x.side, x.id));
                if (l.Any) s.Buff(s.Any(l), x.dead ? s.corpse.Attack : s.M(x.id).Attack, 0);
            });

            short delayed = Of("EDR_483e");
            Card("EDR_483").OnCast((s, x) => { s.Ramp(x.side, -1, false); s.AddFx(x.side, delayed, d: 2); });
            D[delayed].On(Ev.TurnStart, (s, x, e) => { if (e.side != x.side || --s.D(x) > 0) return; s.EndFx(x); s.Ramp(x.side, 2, true); })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);
            Card("EDR_488").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.DEATHRATTLE), x.side, x.card), gifts: true));
            short terror = Of("EDR_490t");
            D[terror].OnEnter((s, x) => s.Key(x.id, CANTATTACK));
            Card("EDR_490").Done();
            Card("EDR_490a").OnCast((s, x) => { s.Summon(x.side, terror); s.Summon(x.side, terror); });
            Card("EDR_490b").OnCast((s, x) => s.Destroy(x.target));
            // Hungering Ancient: one enchantment for each meal (the four slots of the fast copy hold four).
            short fed = Of("EDR_494e");
            Card("EDR_494").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int at = DeckPick(s, x.side, h => D[h.card].Type == Def.MINION);
                if (at < 0) return;
                var h = s.p[x.side].d[at];
                s.RemoveDeck(x.side, at);
                s.Buff(x.id, D[h.card].Atk + h.atk, D[h.card].Hp + h.hp, code: fed, d: h.card);
            });
            D[fed].Reads(e => e is Enchantment a ? Db.Of(a.CapturedCard) : 0)
                .OnDeath((s, x) => { if (x.n > 0 && x.n < N) s.ToHand(x.side, (short)x.n); });

            // Acolyte of Infinity: the marked card costs more than can be paid; the minion remembers which card.
            short infinite = Of("END_018e");
            D[infinite].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && h.With(infinite) ? int.MaxValue
                : cost);
            Card("END_018e2").Done();
            Card("END_018").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nh == 0) return;
                int at = s.Roll(q.nh);
                if (!q.h[at].With(infinite)) q.h[at].Gain(infinite);
                if (!s.HasFx(x.side, infinite)) s.AddFx(x.side, infinite);
                if (s.On(x.id)) s.M(x.id).d = q.h[at].id;
            }).OnDeath((s, x) => { int at = s.HandSlot(x.side, x.n); if (at >= 0) Drop(ref s.p[x.side].h[at], infinite); })
                .Reads(e =>
                {
                    if (e is not Minion m) return 0;
                    foreach (var h in m.Controller.HandZone) if (h.AppliedEnchantments?.Any(a =>
                        a.Card.Id == "END_018e" && a.Creator?.Id == m.Id) == true) return h.Id;
                    return 0;
                });
            // A minion forgets the card it marked once that card has left its owner's hand.
            short acolyteOfInfinity = Of("END_018");
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nb; i++) if (q.b[i].card == acolyteOfInfinity && q.b[i].d != 0
                        && s.HandSlot(side, q.b[i].d) < 0) q.b[i].d = 0;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                // Which card the enemy's minion marked, and whether it is still in the hand, is not shown.
                if (!see) for (int i = 0; i < side.nb; i++) if (side.b[i].card == acolyteOfInfinity) side.b[i].d = 0;
                if (see && c.HandZone.Any(h => h.AppliedEnchantments?.Any(a => a.Card.Id == "END_018e") == true)
                    && side.nx < Side.FxMax) side.fx[side.nx++] = new Fx { code = infinite, id = c.Hero.Id };
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++) if (s.HasFx(side, infinite)
                    && Grants(s.p[side], infinite) == 0) s.DropFx(side, infinite);
            });

            Card("FIR_955").On(Ev.Damage, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side) || s.cur != x.side) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 3);
            });

            // Ancient Augur: the choice is made in secret.
            short eyes = Of("JAIL_303e");
            Card("JAIL_303").OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                var all = new Ids();
                for (int i = 0; i < q.nh; i++) all.Add(q.h[i].id);
                var l = new Ids();
                for (int k = 0; k < 3 && all.Any; k++) { int i = s.Roll(all.n); l.Add(all[i]); all.RemoveAt(i); }
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => { if (s.On(x.id)) s.M(x.id).Gain(eyes, s.pickId[i]); });
            D[eyes].Secretive = true;
            D[eyes].Reads(e => e[(Tag)32400]).OnDeath((s, x) =>
            {
                int at = s.HandSlot(1 - x.side, x.n);
                if (at >= 0) s.Discard(1 - x.side, at);
            });
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                var mine = s.p[me];
                for (int i = 0; i < q.nb; i++) for (int k = 0; k < 4; k++) if (q.b[i].E(k).code == eyes) q.b[i].E(k).d = mine.nh > 0
                    ? mine.h[roll(mine.nh)].id : 0;
            });

            short moragg = Of("JAIL_906"), key = Of("JAIL_906e");
            D[moragg].OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                int at = DeckPick(s, x.side, h => D[h.card].Type == Def.MINION && D[h.card].Is(DEMON));
                if (at < 0) return;
                var h = s.p[x.side].d[at];
                s.RemoveDeck(x.side, at);
                var m = s.Body(h.card, h);
                m.id = h.id;
                int to = s.Right(x);
                int id = s.Put(x.side, m, to);
                if (id != 0) s.Buff(id, 0, 0, code: key);
            });
            D[key].OnDeath((s, x) => s.Summon(x.side, moragg, s.Right(x)));
            Card("TIME_008").OnPlay((s, x) => { RandomDiscard(s, x.side); RandomDiscard(s, 1 - x.side); });
            Card("TIME_025").OnPlay((s, x) => s.IntoDeck(x.side, shred, 2));
            Card("TIME_026").OnCast((s, x) => { s.BuffAll(s.Mins(x.side), 1, 1); s.IntoDeck(x.side, shred, 2); });
            Card("TIME_026e").Done();
            Card("TIME_028").OnPlay((s, x) => { if (CastShred(s, x) && s.On(x.id)) s.Buff(x.id, 3, 3); });
            Card("TIME_028e").Done();
            Card("TIME_029").OnPlay((s, x) =>
            {
                if (!CastShred(s, x) || s.winner >= 0) return;
                if (s.On(x.id)) s.Copy(x.id, x.side, s.Right(x)); else s.Summon(x.side, x.card);
            });
            // Chronogor: both players draw from the caster's deck.
            Card("TIME_032").OnPlay((s, x) =>
            {
                for (int who = 0; who < 2; who++)
                {
                    int to = who == 0 ? x.side : 1 - x.side;
                    for (int k = 0; k < 2 && s.winner < 0; k++)
                    {
                        var q = s.p[x.side];
                        if (q.nd == 0) break;
                        int best = 0, n = 0, at = -1;
                        for (int i = 0; i < q.nd; i++)
                        {
                            int c = Math.Max(0, Sim.Printed(q.d[i]) + q.d[i].mod);
                            if (n == 0 || (who == 0 ? c > best : c < best)) { best = c; n = 0; }
                            if (c == best && s.Roll(++n) == 0) at = i;
                        }
                        if (to == x.side) { s.Take(x.side, at); continue; }
                        var o = s.p[to];
                        if (o.nd >= Side.DeckMax) break;
                        var h = q.d[at];
                        s.RemoveDeck(x.side, at);
                        h.st &= unchecked((ushort)~Held.START);
                        h.st |= Held.NEW;
                        o.d[o.nd++] = h;
                        s.Take(to, o.nd - 1);
                    }
                }
            });
            Card("TLC_447").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                bool kin = false;
                for (int i = q.lastAt; i < q.turnAt; i++) kin |= D[q.play[i]].Type == Def.SPELL
                    && D[q.play[i]].School == D[x.card].School;
                s.Destroy(x.target);
                if (kin) s.ZapAll(x, s.AllMinions(x.side), 2);
            });
            Card("TLC_449").OnUse((s, x) =>
            {
                if (s.On(x.id)) s.M(x.id).atkN = 0;
                s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 1, maxCost: 1), x.side, x.card));
            })
                .OnPick((s, x, i) => { var h = Sim.Fresh(s.pick[i]); h.st |= Held.TEMP; s.ToHand(x.side, h); });
            // Spelunker: d is the number of Temporary cards in hand, so that playing one of them is noticed.
            short spelunk = Of("TLC_450e");
            Card("TLC_450").OnPlay((s, x) => s.AddFx(x.side, spelunk, d: Temps(s.p[x.side])));
            D[spelunk].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && h.Is(Held.TEMP)
                ? Math.Max(0, cost - 2) : cost)
                .On(Ev.PlayCard, (s, x, e) => { if (e.side == x.side && Temps(s.p[x.side]) < s.D(x)) s.EndFx(x); })
                .Reads(e => e is Enchantment a ? a.Controller.HandZone.Count(h => TemporaryRules.IsTemporary(h) || h[Tag.GHOSTLY] == 1)
                : 0);
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nx; i++) if (q.fx[i].code == spelunk) q.fx[i].d = Temps(q);
                }
            });
            Card("TLC_463").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool kin = false;
                var me = D[x.card];
                for (int i = q.lastAt; i < q.turnAt; i++)
                {
                    var d = D[q.play[i]];
                    kin |= d.Type == Def.MINION && d.Races != 0
                        && me.Races != 0 && ((d.Races & me.Races) != 0 || d.Is(ALL) || me.Is(ALL));
                }
                RandomDiscard(s, kin ? 1 - x.side : x.side);
            });
            short imps = Of("UNG_829t3");
            D[imps].Done();
            Card("TLC_466").Lasts(3, 1).On(Ev.TurnEnd,
                (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    RandomDiscard(s, x.side);
                    int n = s.Room(x.side);
                    for (int i = 0; i < n; i++) s.Summon(x.side, imps);
                });
            // Whispering Stone's spells keep their Health price past the turn end.
            short whispers = Of("TLC_467e");
            D[whispers].Keep();
            Card("TLC_467").OnDeath((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: FEL), x.side,
                        x.card, PoolDestination.Hand);
                    if (c == 0) continue;
                    var h = Sim.Fresh(c);
                    h.st |= Held.PAYHP;
                    h.Gain(whispers);
                    s.ToHand(x.side, h);
                }
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) if (q.h[i].With(whispers)) q.h[i].st |= Held.PAYHP;
                }
            });
            Card("TLC_469").OnDeath((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2),
                        x.side, x.card, PoolDestination.Hand);
                    if (c == 0) continue;
                    var h = Sim.Fresh(c);
                    h.st |= Held.TEMP;
                    s.ToHand(x.side, h);
                }
            });
            var beasts = new[] { Of("TLC_446t2"), Of("TLC_446t3"), Of("TLC_446t4") };
            foreach (short b in beasts) D[b].Done();
            Card("TLC_479").OnDeath((s, x) => s.Summon(x.side, beasts[s.Roll(3)], s.Right(x)));
        }

        // ---- Warrior -------------------------------------------------------------------------------------------------------
        // The minions a player played from hand on their latest own turn, for Chrono-Lord Epoch. No read function: these are
        // entity numbers, which the check cannot compare (new cards get other numbers here), so Bridge.Extra fills them in.
        private static readonly int[] Played = Enumerable.Range(0, 6)
            .Select(n => K.NewNote("minion played on own turn " + n, K.OwnTurn, null)).ToArray();

        private static void HandBuff(Sim s, int side, Func<Held, bool> fits, int atk, int hp)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && fits(q.h[i])) { q.h[i].atk += (short)atk; q.h[i].hp += (short)hp; }
        }
        private static Ids Hurting(Sim s, int side, int but = 0)
        {
            var l = new Ids();
            foreach (int id in s.Living(s.Mins(side, but))) if (s.M(id).hp < s.M(id).max) l.Add(id);
            return l;
        }
        private static int SummonPool(Sim s, Ctx x, OfflinePoolFilter f,
            int at = -1) { short c = s.Random(f, x.side, x.card, PoolDestination.Summon); return c > 0 ? s.Summon(x.side, c, at) : 0; }

        private static void Warrior()
        {
            short blaze = Of("CATA_586");
            D[blaze].On(Ev.Damage, (s, x, e) => { if (e.who == x.id && s.Alive(x.id)) s.Summon(x.side, blaze, s.Right(x)); })
                .OnDeath((s, x) => { var l = s.Living(s.Foes(x.side)); if (l.Any) s.Hurt(x, s.Any(l), 2); });
            short holding = Of("CATA_610e");
            D[holding].OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.h[at];
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                var m = s.Body(h.card, h);
                m.id = h.id;
                s.Put(x.side, m, s.Right(x));
            });
            Card("CATA_610").OnCast((s, x) => { if (s.On(x.target)) s.Buff(x.target, 0, 0, code: holding); });
            Card("CATA_EVENT_002").OnPlay((s, x) => { if (x.target != 0 && s.On(x.target) && FirePlayed(s, x.side)) s.Destroy(x.target); })
                .AimsWhen(FirePlayed);
            Card("CORE_AT_064").OnCast((s, x) => { s.Zap(x, x.target, 3); s.Armor(x.side, 3); });
            Card("CORE_BT_120").OnPlay((s, x) =>
            {
                for (int i = 0; i < 30 && s.winner < 0 && x.target != 0 && s.Alive(x.id)
                    && s.Alive(x.target) && s.SideOf(x.target) != x.side; i++) s.Fight(x.id, x.target, false);
            });
            Card("CORE_EX1_414").WithAura((s, x) => { ref Min m = ref s.M(x.id); if (m.hp < m.max) s.Lend(x.id, 6); });
            Card("CORE_OG_218").WithAura((s, x) => { ref Min m = ref s.M(x.id); if (m.hp < m.max) s.Lend(x.id, 3); });
            Card("CORE_EX1_604").On(Ev.Damage, (s, x, e) => { if (e.who > 0) s.Buff(x.id, 1, 0); });
            Card("CORE_LOOT_044").WithAura((s, x) => { var q = s.p[x.side]; q.waAtk = (short)(q.armor - q.wAtk); q.afl |= NOHERO; });
            Card("CORE_NX2_028").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                s.Armor(x.side, 4);
                s.Draw(x.side);
            });
            Card("CORE_OG_149").OnPlay((s, x) => { var l = s.AllMinions(x.side); l.Remove(x.id); s.HurtAll(x, l, 1); });
            var fourDrop = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4);
            Card("CORE_WON_337").OnCast((s, x) => { s.Armor(x.side, 4); SummonPool(s, x, fourDrop); });
            var tauntFind = OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.TAUNT);
            Card("CORE_WON_350").OnCast((s, x) => s.Discover(x, s.Pool(tauntFind, x.side, x.card)))
                .OnPick((s, x, i) => { var h = Sim.Fresh(s.pick[i]); h.atk += 1; h.hp += 2; s.ToHand(x.side, h); });
            Card("CORE_WW_329").OnPlay((s, x) => HandBuff(s, x.side, h => D[h.card].Type == Def.MINION
                && ((D[h.card].Keys | h.fl) & TAUNT) != 0, 2, 2));
            Card("DINO_400").On(Ev.Armor, (s, x, e) =>
            {
                if (e.side != x.side || !s.Alive(x.id)) return;
                s.Buff(x.id, 2, 2);
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Fight(x.id, s.Any(l), false);
            });
            var walls = new[] { 6, 4, 2 }.Select(c => OfflinePoolFilter.Random(type: CardType.MINION, minCost: c, maxCost: c,
                keyword: Tag.TAUNT)).ToArray();
            Card("DINO_433").OnCast((s, x) => { for (int i = 0; i < 3; i++) SummonPool(s, x, walls[i]); });

            // Clutch of Corruption: the egg remembers the Dragon (d) and hatches a plain copy.
            short egg = Of("EDR_454t");
            D[egg].Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] is var id && id > 0 && e.Game.IdEntityDic.TryGetValue(id, out var kept)
                && kept is SabberStoneCore.Model.Entities.IPlayable p ? Db.Of(p.Card) : 0)
                .OnDeath((s, x) => { if (x.n > 0 && x.n < N) s.Summon(x.side, (short)x.n, s.Right(x)); });
            Card("EDR_454").OnUse((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target) || s.Room(x.side) == 0) return;
                short c = s.M(x.target).card;
                int id = s.Summon(x.side, egg, s.Right(x));
                if (id != 0) s.M(id).d = c;
            })
                .NeedsRoom().Aims((D[Of("EDR_454")].Aim & ~Def.Foe) | Def.Mine, (s, side, id) => id > 0
                && (D[s.M(id).card].Is(DRAGON) || D[s.M(id).card].Is(ALL)));
            Card("EDR_455").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                var kinds = new short[64];
                int n = 0;
                for (int i = 0; i < q.ndead && n < 64; i++)
                {
                    short c = q.dead[i];
                    if ((D[c].Is(DRAGON) || D[c].Is(ALL)) && Array.IndexOf(kinds, c, 0, n) < 0) kinds[n++] = c;
                }
                if (n > 0) s.Discover(x, First(kinds, n));
            }).OnPick((s, x, i) => s.Summon(x.side, s.pick[i]));
            Card("EDR_459").OnPlay((s, x) => s.HurtAll(x, s.Mins(x.side, x.id), 3)).OnDeath((s, x) => s.HurtAll(x, s.Mins(1 - x.side), 3));
            short ysondre = Of("EDR_465");
            var dragons = OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON);
            D[ysondre].OnDeath((s, x) =>
            {
                int n = 0;
                for (int side = 0; side < 2; side++) for (int i = 0; i < s.p[side].ndead; i++)
                    if (s.p[side].dead[i] == ysondre) n++;
                int at = s.Right(x);
                for (int i = 0; i < n && s.Room(x.side) > 0; i++)
                    if (SummonPool(s, x, dragons, Math.Min(at, s.p[x.side].nb)) != 0) at++;
            });
            Card("EDR_468").OnPlay((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target)) return;
                s.Hurt(x, x.target, 1);
                s.Buff(x.target, 4, 0);
            });
            Card("EDR_468e1").Done();
            Card("EDR_471").On(Ev.Damage, (s, x, e) => { if (e.who != x.id) return; s.Armor(x.side, 1); s.Buff(x.id, 1, 0); });
            Card("EDR_471e").Done();
            Do blast = (s, x) => s.ZapAll(x, s.AllMinions(x.side), 1);
            Do grow = (s, x) => { if (x.target != 0 && s.On(x.target)) s.Buff(x.target, 2, 2); };
            Card("EDR_570").OnCast((s, x) => { blast(s, x); s.Settle(); grow(s, x); });
            Card("EDR_570A").OnCast(blast);
            Card("EDR_570B").OnCast(grow);
            Card("END_021").OnPlay((s, x) => HandBuff(s, x.side, h => D[h.card].Type == Def.MINION || D[h.card].Type == Def.WEAPON, 2, 0));
            // Keeper of Flame: the burning cards go at the third start of their owner's turn.
            short burning = Of("FIR_928e3");
            D[burning].Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1])
                .InHand(Ev.TurnStart, (s, x, e) =>
                {
                    if (e.side != x.side || --s.D(x) > 0) return;
                    int at = s.HandSlot(x.side, x.id);
                    if (at >= 0) { s.RemoveHand(x.side, at); s.Join(x.side); }
                });
            Card("FIR_928").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION)
                {
                    q.h[i].atk += 3;
                    q.h[i].hp += 3;
                    q.h[i].Gain(burning, 3);
                }
            });
            Library.Rule(Ev.PlayMinion, (s, x, e) =>
            {
                if (s.On(e.who)) s.M(e.who).Drop(burning);
                var q = s.p[e.side];
                if (e.side == s.cur) foreach (int k in Played) if (q.k[k] == 0) { q.k[k] = e.who; break; }
            });
            Card("FIR_956").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool gift = false;
                for (int i = 0; i < q.nh; i++) gift |= q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION && q.h[i].Is(Held.GIFTED);
                if (!gift) return;
                s.BuffTurn(Sim.Hero(x.side), 3);
                s.Armor(x.side, 6);
            });
            Card("JAIL_029").On(Ev.Damage, (s, x, e) => { if (e.who > 0 && e.side == x.side && s.Alive(e.who)) s.Buff(e.who, 1, 0); });
            static bool Deep(Sim s, int side) => s.p[side].nd >= 25;
            Card("JAIL_307").WithCost((Sim s, int side, ref Held h) => Deep(s, side) ? -2 : 0)
                .OnCast((s, x) => { for (int i = 0; i < 2 && s.winner < 0; i++) { s.ZapAll(x, s.AllMinions(x.side), 2); s.Settle(); } });
            Card("JAIL_311").WithAura((s, x) => { if (Deep(s, x.side)) s.Lend(x.id, 5); });
            Card("JAIL_376").OnDeath((s, x) => { foreach (int id in Hurting(s, x.side)) s.Buff(id, 1, 2); });
            Card("JAIL_387").OnCast((s, x) =>
            {
                HandBuff(s, x.side, h => D[h.card].Type == Def.MINION, 1, 1);
                HandBuff(s, x.side, h => D[h.card].Type == Def.MINION && D[h.card].Legendary, 2, 1);
            });
            Card("JAIL_455").OnPlay((s, x) =>
            {
                int side = s.On(x.id) ? s.SideOf(x.id) : x.side;
                for (int i = 0; i < 2 && s.winner < 0; i++) { s.HurtAll(x, s.Living(s.Mins(side, x.id)), 1); s.Settle(); }
            });
            Card("JAIL_455a").Done();
            Card("JAIL_455b").Done();
            Bridge.Extra.Add((g, c, side, see) =>
            {
                int last = 0;
                foreach (var t in g.HistoryFacts.Query.Events<TurnStartedFact>()) if (t.ControllerId == c.Id) last = t.Turn;
                int n = 0;
                foreach (var f in g.HistoryFacts.Query.Plays()) if (f.ControllerId == c.Id && f.Turn == last
                    && f.CardType == CardType.MINION && n < Played.Length) side.k[Played[n++]] = f.EntityId;
            });
            short epoch = Of("TIME_714");
            D[epoch].OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                var l = new Ids();
                for (int side = 0; side < 2; side++)
                    foreach (int id in s.Living(s.Mins(side))) foreach (int k in Played) if (q.k[k] == id) { l.Add(id); break; }
                foreach (int id in l) s.Destroy(id);
            });
            short slowed = Of("TIME_716e3");
            D[slowed].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type != Def.POWER ? cost + 1
                : cost).On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });
            Card("TIME_716").OnCast((s, x) => s.AddFx(1 - x.side, slowed));
            short tiger = Of("TIME_870t");
            Card("TIME_870").OnCast((s, x) =>
            {
                if (s.Room(x.side) > 0)
                {
                    int at = DeckPick(s, x.side, h => D[h.card].Type == Def.MINION);
                    if (at >= 0)
                    {
                        var h = s.p[x.side].d[at];
                        s.RemoveDeck(x.side, at);
                        var m = s.Body(h.card, h);
                        m.id = h.id;
                        s.Put(x.side, m);
                    }
                }
                s.Summon(1 - x.side, tiger);
            });
            Card("TIME_871").OnPlay((s, x) =>
            {
                int n = Hurting(s, 0).n + Hurting(s, 1).n;
                for (int i = 0; i < n && s.On(x.id); i++) s.Buff(x.id, 2, 2);
            });
            Card("TIME_871e").Done();
            var oneDrop = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1);
            Card("TIME_872").OnPlay((s, x) =>
            {
                for (int i = s.Room(1 - x.side); i > 0; i--)
                {
                    short c = s.Random(oneDrop, x.side, x.card, PoolDestination.Summon);
                    if (c == 0) break;
                    s.Summon(1 - x.side, c);
                }
            });
            Card("TLC_606").OnPlay((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target)) return;
                s.Hurt(x, x.target, 2);
                if (!s.Alive(x.target)) s.Armor(x.side, 5);
            });
            Card("TLC_620").OnCast((s, x) => { s.Armor(x.side, 3); s.Zap(x, x.target, s.p[x.side].armor); });
            short guard = Of("TLC_622t");
            D[guard].On(Ev.Damage, (s, x, e) => { if (e.who == x.id) s.Buff(x.id, 1, 0); });
            Card("TLC_622e").Done();
            Card("TLC_622").OnCast((s, x) => { s.Summon(x.side, guard); s.Summon(x.side, guard); });
            Card("TLC_623").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = Hurting(s, x.side, x.id);
                if (l.Any) s.Buff(s.Any(l), 2, 2);
            });
            Card("TLC_624").OnPlay((s, x) =>
            {
                var l = Hurting(s, x.side);
                int at = s.On(x.id) ? s.SlotOf(x.id) + 1 : s.p[x.side].nb;
                foreach (int id in l)
                {
                    if (s.Room(x.side) == 0) break;
                    int copy = s.Copy(id, x.side, Math.Min(at, s.p[x.side].nb));
                    if (copy != 0) { s.Key(copy, RUSH); at++; }
                }
            });
            // Story of Sulfuras: pd is the Hero Power that comes back after two uses.
            short hammer1 = Of("TLC_632t"), hammer2 = Of("TLC_632t2");
            Do insect = (s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 8);
                var q = s.p[x.side];
                if (q.power == hammer1) q.power = hammer2;
                    else if (q.power == hammer2 && q.pd > 0)
                    {
                        int uses = q.powerUses;
                        s.SetPower(x.side, (short)q.pd);
                        q.pd = Library.IsBlessing(q.power) ? q.k[K.Imbue] : 0;
                    }
            };
            Func<SabberStoneCore.Model.Entities.IEntity, int> saved = e => e[(Tag)31290] is var id && id > 0
                && e.Game.IdEntityDic.TryGetValue(id, out var was) && was is SabberStoneCore.Model.Entities.HeroPower hp ? Db.Of(hp.Card)
                : 0;
            D[hammer1].OnUse(insect).Reads(saved);
            D[hammer2].OnUse(insect).Reads(saved);
            Card("TLC_632").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int keep = q.power == hammer1 || q.power == hammer2 ? q.pd : q.power;
                s.SetPower(x.side, hammer1);
                q.pd = keep;
            });
        }

        private static bool FirePlayed(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = q.turnAt; i < q.nplay; i++) if (D[q.play[i]].Type == Def.SPELL && D[q.play[i]].School == FIRE) return true;
            return false;
        }

        /// Into the other player's deck. Not IntoDeck: their "shuffled into own deck" counter does not count these.
        private static void ImpsIn(Sim s, int side, int n)
        {
            var q = s.p[side];
            short imp = Of("CAP_400t2t");
            for (int k = 0; k < n && q.nd < Side.DeckMax; k++)
            {
                var h = Sim.Fresh(imp);
                h.id = ++s.ids;
                int at = s.Roll(q.nd + 1);
                Array.Copy(q.d, at, q.d, at + 1, q.nd - at);
                q.d[at] = h;
                q.nd++;
            }
        }

        private static void Evidence(Sim s, Ctx x)
        {
            int foe = 1 - x.side;
            ImpsIn(s, foe, 1);
            var q = s.p[x.side];
            int n = 0, at = -1;
            for (int i = 0; i < q.nh; i++) if (s.Cost(x.side, i) <= q.mana
                && s.Roll(++n) == 0) at = i;
            if (at >= 0) { q.h[at].Gain(Of("CAP_402e")); q.k[Granted] = Grants(q, Of("CAP_402e")); }
        }
    }
}
