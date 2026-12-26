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

    /// Cards whose text is put together while playing, cards that leave the game for a while, second Hero Powers.
    internal static class Hard
    {
        internal static readonly int
            Turns = K.New("turns taken", K.Game, (g, c) => g.HistoryFacts.Query.TurnsTaken(c.Id)),
            Cheaper = K.New("leylines cheaper", K.Game, (g, c) => c[(Tag)31120]),
            Again = K.New("leylines again", K.Game, (g, c) => c[(Tag)31121]),
            Stronger = K.New("leylines stronger", K.Game, (g, c) => c[(Tag)31122]);

        internal static void Register()
        {
            Library.Rule(Ev.TurnStart, (s, x, e) => s.p[e.side].k[Turns]++);
            Elise();
            Map();
            Kazakus();
            Leylines();
            Portals();
            Void();
            Powers();

            // Two quests at once; the halves of the reward become one in the hand.
            Func<IEntity, int> steps = e => e is Spell p && p.Zone?.Type == Zone.SECRET ? p.QuestProgress : 0;
            D[TLC_817].Quest = false;
            D[TLC_817].If((s, side) => !s.Quests(side) && s.p[side].nx <= Side.FxMax - 2).OnCast((s, x) =>
            {
                s.AddFx(x.side, Of("TLC_817t"));
                s.AddFx(x.side, Of("TLC_817t2"));
            });
            D[TLC_817].Opening = D[TLC_817].Never = true;
            D[Of("TLC_817t")].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side == x.side && D[e.card].School == HOLY) s.Step(x, 4, Of("TLC_817t3"));
            }).Reads(steps);
            D[Of("TLC_817t2")].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side == x.side && D[e.card].School == SHADOW) s.Step(x, 4, Of("TLC_817t4"));
            }).Reads(steps);
            Do again = (s, x) => { if (s.On(x.id)) s.Copy(x.id, x.side, s.p[x.side].nb); }, five = (s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 5);
            };
            D[Of("TLC_817t3")].OnPlay(again);
            D[Of("TLC_817t4")].OnDeath(five);
            D[Of("TLC_817t5")].OnPlay(again).OnDeath(five);
            Library.Rule(Ev.HandAdd, (s, x, e) =>
            {
                short a = Of("TLC_817t3"), b = Of("TLC_817t4");
                if (e.card != a && e.card != b) return;
                var q = s.p[e.side];
                int i = -1, j = -1;
                for (int k = 0; k < q.nh; k++) if (q.h[k].card == a) i = k; else if (q.h[k].card == b) j = k;
                if (i < 0 || j < 0) return;
                int at = Math.Min(i, j);
                s.RemoveHand(e.side, Math.Max(i, j));
                q.h[at] = Sim.Fresh(Of("TLC_817t5"));
                q.h[at].id = ++s.ids;
                q.h[at].born = s.step;
            });

            // Bashana Runetotem: three Treants (as many as fit) with Nature spells that cost as close to 12 together as the pool allows.
            D[MEND_046].OnPlay((s, x) =>
            {
                int n = Math.Min(3, Side.HandMax - s.p[x.side].nh);
                if (n == 0) return;
                var pool = s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 4), x.side, MEND_046);
                var many = new int[13];
                foreach (short c in pool) if (D[c].Cost <= 12) many[D[c].Cost]++;
                int[] cost = new int[3], got = new int[3];
                int best = -1;
                long ways = 0;
                double roll = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    if (pass == 1) { if (best < 0) return; roll = s.Roll(1 << 24) / (double)(1 << 24) * ways; ways = 0; }
                    bool done = false;
                    for (cost[0] = 0; cost[0] <= 12 && !done; cost[0]++)
                        for (cost[1] = 0; cost[1] <= (n > 1 ? 12 : 0) && !done; cost[1]++)
                            for (cost[2] = 0; cost[2] <= (n > 2 ? 12 : 0) && !done; cost[2]++)
                            {
                                long w = 1;
                                int sum = 0;
                                for (int i = 0; i < n; i++) { w *= many[cost[i]]; sum += cost[i]; }
                                if (w == 0 || sum > 12 || sum < best) continue;
                                if (pass == 0) { if (sum > best) { best = sum; ways = 0; } ways += w; } else
                                {
                                    ways += w;
                                    if (roll < ways) { cost.CopyTo(got, 0); done = true; }
                                }
                            }
                }
                for (int i = 0; i < n; i++)
                {
                    short c = 0;
                    int k = 0;
                    foreach (short p in pool) if (D[p].Cost == got[i] && s.Roll(++k) == 0) c = p;
                    var h = Sim.Fresh(MEND_046t);
                    h.d = c;
                    s.ToHand(x.side, h);
                }
            });
            // The Treant casts its spell (d) as a Battlecry: the spell's own target rules hold, a Choose One spell asks for the choice first.
            static bool Splits(Def d)
            {
                bool with = false, without = false;
                for (int b = 1; b <= Library.Branches(d); b++) if ((Library.Branch(d, b).Aim & (Def.Mine | Def.Foe)) != 0) with = true;
                    else without = true;
                return with && without;
            }
            static void Cast(Sim s, Ctx x, int sub, int target) => s.CastFor(x.side, (short)x.held.d, target, ask: true, sub: sub);
            D[MEND_046t].Reads(e => SabberStoneCore.Actions.PayloadRules.Entries(e, 1).FirstOrDefault() is { } spell ? Db.Of(spell.Card)
                : 0).OnPlay((s, x) =>
                {
                    var d = D[x.held.d];
                    int n = Library.Branches(d);
                    if (x.held.d <= 0) return;
                    if (n == 0) { Cast(s, x, 0, x.target); return; }
                    var l = new short[n];
                    for (int b = 1; b <= n; b++) l[b - 1] = Library.Branch(d, b).id;
                    s.Ask(x, 1, l);
                }).OnPick((s, x, i) =>
                {
                    if (x.stage == 2) { Cast(s, x, x.n, s.pickId[i]); return; }
                    var part = Library.Branch(D[x.held.d], i + 1);
                    x.n = i + 1;
                    if (x.target != 0 || !Splits(D[x.held.d]) || (part.Aim & (Def.Mine | Def.Foe)) == 0)
                    {
                        Cast(s, x, i + 1, x.target);
                        return;
                    }
                    var can = s.Targets(x.side, part);
                    if (can.Any) s.AskIds(x, 2, can);
                });
            D[MEND_046t].HandAim = h =>
            {
                var spell = D[Math.Max(0, h.d)];
                return Library.Branches(spell) == 0 ? spell : Splits(spell)
                    ? D[0] : Library.Branch(spell, 1);
            };
            D[TIME_617].NoTurnDraw = true;
            D[TIME_617].Done();
            // Hand of Infinity: no attacks on heroes; this turn its Attack is endless.
            D[END_012].OnPlay((s, x) => { var q = s.p[x.side]; if (q.wCard == END_012) q.wTmp = (short)(Sim.Endless - q.wAtk); })
                .WithAura((s, x) => s.p[x.side].afl |= NOHERO);
            D[Of("BE_EVENT_101e")].WithAura((s, x) => s.p[x.side].afl |= ONLYSPELLS).ThisTurn();
            D[Of("BE_EVENT_101")].OnCast((s, x) =>
            {
                for (int i = 0; i < 2; i++) s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL);
                s.Refill(x.side, 6);
                s.AddFx(x.side, Of("BE_EVENT_101e"));
            });
            D[CORE_BT_187].WithAura((s, x) => s.p[x.side].afl |= PASTTAUNT);
            // The next card costs the enemy's Health.
            D[EDR_489].OnPlay((s, x) => s.AddFx(x.side, EDR_489e1));
            D[EDR_489e1].Keep();

            // Two halves: cost, Attack and Health are shared out, an odd point goes to either.
            D[TIME_030].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int at = -1, n = 0;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.MINION && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.h[at];
                var d = D[h.card];
                int cost = s.Cost(x.side, at), atk = Math.Max(0, d.Atk + h.atk), hp = d.Hp + h.hp;
                int Part(int v) => v / 2 + (v % 2 != 0 ? s.Roll(2) : 0);
                int c1 = Part(cost), a1 = Part(atk), h1 = Part(hp);
                var other = h;
                Half(ref q.h[at], d, cost - c1, a1, h1);
                Half(ref other, d, c1, atk - a1, hp - h1);
                other.st = (ushort)(other.st & ~Held.START | Held.NEW);
                s.ToHand(x.side, other);
            });
        }
        private static void Half(ref Held h, Def d, int less, int atk, int hp)
        {
            h.mod -= (sbyte)less;
            h.atk = (short)(atk - d.Atk);
            h.hp = (short)(Math.Max(1, hp) - d.Hp);
        }

        // ---- Elise's location: its d holds the two abilities (1 to 7), the first in the low four bits ------------------------------------------
        private static readonly string[] bases = { "TLC_100t1", "TLC_100t2", "TLC_100t3" };
        private static void Elise()
        {
            var home = new short[3];
            for (int i = 0; i < 3; i++) home[i] = Of(bases[i]);
            var parts = new short[3][];
            for (int i = 0; i < 3; i++)
            {
                parts[i] = new short[i == 0 ? 6 : 7];
                for (int k = 0; k < parts[i].Length; k++) { parts[i][k] = Of("TLC_100t" + (i + 1) + (k + 1)); D[parts[i][k]].Done(); }
            }
            D[TLC_100].OnPlay((s, x) => { if ((s.p[x.side].groups & Side.TENCOSTS) != 0) s.Discover(x, home, counts: false); })
                .OnPick((s, x, i) =>
                {
                    if (x.stage == 0) { x.n = Array.IndexOf(home, s.pick[i]); s.Discover(x, parts[x.n], 1, counts: false); return; }
                    int kind = Array.IndexOf(parts[x.n], s.pick[i]) + 1;
                    if (x.stage == 1)
                    {
                        x.m = kind;
                        s.Discover(x, Array.FindAll(parts[x.n], c => c != parts[x.n][x.m - 1]), 2,
                            counts: false);
                        return;
                    }
                    var h = Sim.Fresh(home[x.n]);
                    h.d = x.m | kind << 4;
                    s.ToHand(x.side, h);
                });
            var friend = new Def { Type = Def.LOCATION, Aim = Def.Mine | Def.Minions | Def.Must };
            var nobody = new Def { Type = Def.LOCATION };
            bool Has(int d, int kind) => (d & 15) == kind || d >> 4 == kind;
            for (int t = 0; t < 3; t++)
            {
                int tier = t + 1, scale = t == 0 ? 1 : t == 1 ? 2 : 4;
                short moon = Of("TLC_100t" + tier + "2e");
                var d = D[home[t]];
                D[moon].WithSpellPower((s, x, n) => n + scale).On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });
                void Part(Sim s, ref Ctx x, int kind)       // x.paid: how many it has summoned; the next stands to their right
                {
                    switch (kind)
                    {
                        case 2: s.AddFx(x.side, moon); break;
                        case 4: foreach (int id in s.Mins(x.side)) s.BuffTurn(id, scale); s.BuffTurn(Sim.Hero(x.side), scale); break;
                        case 5:
                        {
                            for (int i = 0; i < scale && s.Room(x.side) > 0; i++)
                                if (s.Summon(x.side, TLC_101t, Next(s, x)) != 0) x.paid++;
                            break;
                        }
                        case 6: s.Armor(x.side, 3 * scale); break;
                        case 7: if (s.Alive(x.target) && s.SideOf(x.target) == x.side
                            && s.Room(x.side) > 0)
                        {
                            int id = s.Copy(x.target, x.side, Next(s, x));
                            if (id != 0) { s.SetStats(id, 2 * tier - 1, 2 * tier - 1); x.paid++; }
                        } break;
                    }
                }
                void Step(Sim s, Ctx x)       // x.stage: how many abilities are done; x.m: the abilities, x.n: charges before this use
                {
                    while (x.stage < 2)
                    {
                        int kind = x.stage == 0 ? x.m & 15 : x.m >> 4;
                        if (kind == 3)
                        {
                            if (s.Discover(x, s.Pool(OfflinePoolFilter.Discover(CardType.SPELL), x.side, x.card),
                                x.stage)) return;
                        }
                        else Part(s, ref x, kind);
                        x.stage++;
                    }
                    if (x.n == 1 && (Has(x.m, 5) || Has(x.m, 7))) for (int i = Library.RattleTimes(s, x.side); i > 0; i--) Fall(s, x);
                }
                void Fall(Sim s, Ctx x)
                {
                    if (Has(x.m, 1)) s.HurtAll(x, s.Foes(x.side), 2 * tier - 1);
                }     // the last use of one that needs a slot: it left before its effect, and falls after it
                d.OnUse(Step).OnPick((s, x, i) => { s.Take(x, i, tier == 1 ? -1 : tier == 2 ? -4 : -7); x.stage++; Step(s, x); })
                    .OnDeath((s, x) => { x.m = x.n; Fall(s, x); })
                    .Reads(e => Kind(e.Card[Tag.MODULAR_ENTITY_PART_1]) | Kind(e.Card[Tag.MODULAR_ENTITY_PART_2]) << 4);
                d.HasRattle = false;
                d.AimOf = v => Has(v, 7) ? friend : nobody;
                d.RoomOf = v => Has(v, 5) || Has(v, 7);
            }
            D[TLC_101t].Done();
        }
        private static int Next(Sim s, in Ctx x) => Math.Min((s.On(x.id) ? s.SlotOf(x.id) + 1 : x.pos) + x.paid, s.p[x.side].nb);
        private static int Kind(int dbf) { if (dbf == 0) return 0; string id = Cards.FromAssetId(dbf).Id; return id[id.Length - 1] - '0'; }

        // ---- Cultist Map: the note on the player holds the picked card's id and the two others (card numbers) ----------------------------------
        private static void Map()
        {
            short note = Of("TLC_515e");
            D[TLC_515].OnCast((s, x) => { s.DiscoverDeck(x, h => true); s.pend.m = s.npick; }).OnPick((s, x, i) =>
            {
                int a = 0, b = 0;
                for (int k = 0; k < 3; k++) if (k != i && k < x.m) { if (a == 0) a = s.pick[k]; else b = s.pick[k]; }
                int id = s.TakeId(x.side, s.pickId[i]);
                if (id != 0 && a != 0 && s.HandSlot(x.side, id) >= 0) s.AddFx(x.side, note, 0, id,
                    a | b << 16);
            });
            D[note].On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side != x.side || e.who != s.D(x)) return;
                int two = 0;
                for (int i = 0; i < s.p[x.side].nx; i++) if (s.p[x.side].fx[i].id == x.id) two = s.p[x.side].fx[i].d2;
                s.EndFx(x);
                int a = two & 65535, b = two >> 16;
                x.auto = false;
                x.card = note;
                s.DiscoverDeck(x, h => h.card == a || h.card == b);
            }).OnPick((s, x, i) => s.TakeId(x.side, s.pickId[i])).ThisTurn();
            D[note].ReadByCard = true;
            // The engine keeps old notes; only this turn's count, and only their owner knows them.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (!see || c != g.CurrentPlayer || c.AppliedEnchantments == null) return;
                foreach (var e in c.AppliedEnchantments)
                {
                    if (e.Card.Id != "TLC_515e" || e[DiscoverRealRules.WatchedTurn] != g.Turn || e[DiscoverRealRules.Pending] != 0
                        || side.nx >= Side.FxMax) continue;
                    int two = 0, n = 0;
                    foreach (var tag in new[] { DiscoverRealRules.RetainedFirst, DiscoverRealRules.RetainedSecond }) if (e[tag] != 0
                        && g.IdEntityDic.TryGetValue(e[tag], out var offer)) two |= Of(offer.Card) << 16 * n++;
                    if (n > 0 && c.HandZone.Any(h => h.Id == e[DiscoverRealRules.WatchedEntity]))
                        side.fx[side.nx++] = new Fx { code = note, id = e.Id, order = e.OrderOfPlay,
                            d = e[DiscoverRealRules.WatchedEntity], d2 = two };
                }
            });
        }

        // ---- Kazakus: a trial's d holds its two sentences (1 to 9) ------------------------------------------------------------------------------
        private static void Kazakus()
        {
            var part = new short[9];
            for (int i = 0; i < 9; i++) { part[i] = Of("CAP_405t" + (i + 1)); D[part[i]].Done(); }
            var length = new[] { Of("CAP_405tb1b"), Of("CAP_405tb2b"), Of("CAP_405tb3b") };
            var trial = new[] { Of("CAP_405tb1"), Of("CAP_405tb2"), Of("CAP_405tb3") };
            foreach (short c in length) D[c].Done();
            D[CAP_405].OnPlay((s, x) => s.Discover(x, part, counts: false)).OnPick((s, x, i) =>
            {
                if (x.stage == 0)
                {
                    x.n = Array.IndexOf(part, s.pick[i]) + 1;
                    s.Discover(x, Array.FindAll(part, c => c != part[x.n - 1]), 1, counts: false);
                    return;
                }
                if (x.stage == 1) { x.m = Array.IndexOf(part, s.pick[i]) + 1; s.Ask(x, 2, length); return; }
                var h = Sim.Fresh(trial[Array.IndexOf(length, s.pick[i])]);
                h.d = x.n | x.m << 4;
                s.ToHand(x.side, h);
            });
            Func<IEntity, int> both = e => Kind(e[Tag.MODULAR_ENTITY_PART_1]) | Kind(e[Tag.MODULAR_ENTITY_PART_2]) << 4;
            D[trial[0]].OnCast((s, x) => Judge(s, x, x.held.d)).Reads(both);
            D[trial[1]].Lasts(1, 4).OnExpire((s, x) => Judge(s, x, x.n)).Reads(both);
            D[trial[2]].Lasts(4, 4)
                .OnExpire((s, x) => Judge(s, x, x.n)).Reads(both);
        }
        private static void Judge(Sim s, Ctx x, int d)
        {
            Sentence(s, x, d & 15);
            s.Settle();
            if (s.winner >= 0) return;
            Sentence(s, x, d >> 4);
            s.Settle();
        }
        private static void Sentence(Sim s, Ctx x, int kind)
        {
            var q = s.p[x.side];
            switch (kind)
            {
                case 1:
                {
                    var all = s.AllMinions(x.side);
                    var left = all;
                    s.hold = true;
                    while (left.Any && s.winner < 0)
                    {
                        int id = s.Any(left);
                        left.Remove(id);
                        if (!s.Alive(id)) continue;
                        var l = s.Living(s.AllMinions(x.side));
                        l.Remove(id);
                        if (l.Any) s.Fight(id, s.Any(l), false);
                    }
                    s.hold = false;
                    break;
                }
                case 2: { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Steal(s.Any(l), x.side); break; }
                case 3:
                {
                    var o = s.p[1 - x.side];
                    for (int i = 0; i < 2 && o.nh > 0; i++)
                    {
                        int j = s.Roll(o.nh);
                        var h = o.h[j];
                        s.RemoveHand(1 - x.side, j);
                        h.st = (ushort)(h.st & ~Held.START | Held.FOREIGN);
                        s.ToHand(x.side, h);
                    }
                    break;
                }
                case 4: s.Draw(x.side, 3); break;
                case 5: s.BuffAll(s.Mins(x.side), 3, 3); for (int i = 0; i < q.nh; i++) if (Body(q.h[i]))
                {
                    q.h[i].atk += 3;
                    q.h[i].hp += 3;
                } break;
                case 6: for (int i = 0; i < 3; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 3,
                        maxCost: 3), x.side, CAP_405, PoolDestination.Summon);
                    if (c > 0) s.Summon(x.side, c);
                } break;
                case 7: for (int i = 0; i < q.nh; i++) if (Body(q.h[i])) q.h[i].mod -= 2; break;
                case 8: s.Mend(x, Sim.Hero(x.side), 12); break;
                case 9: s.Summon(x.side, Of("CORE_LOOT_368")); break;
            }
        }
        private static bool Body(in Held h) => h.card > 0 && D[h.card].Type == Def.MINION;

        // ---- Leylines ---------------------------------------------------------------------------------------------------------------------------
        private static void Leylines()
        {
            void Line(short card, Action<Sim, Ctx, int> once) => D[card].WithCost((Sim s, int side, ref Held h) => -s.p[side].k[Cheaper])
                .OnCast((s, x) =>
                {
                    int n = D[x.card].Num1 + s.p[x.side].k[Stronger], times = 1 + s.p[x.side].k[Again];
                    for (int i = 0; i < times && s.winner < 0; i++) { once(s, x, n); s.Settle(); }
                });
            Line(MEND_500, (s, x, n) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                if (!l.Any) return;
                int id = s.Any(l), hp = s.HpOf(id),
                    dealt = s.Zap(x, id, n);
                if (dealt > hp) s.Hurt(x, Sim.Hero(1 - x.side), dealt - hp);
            });
            Line(MEND_502, (s, x, n) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: n, maxCost: n), x.side, x.card,
                    PoolDestination.Summon);
                if (c > 0) s.Summon(x.side, c);
            });
            Line(MEND_504, (s, x, n) =>
            {
                int id = s.DrawOne(x.side);
                int i = id == 0 ? -1 : s.HandSlot(x.side, id);
                if (i >= 0) s.p[x.side].h[i].mod -= (sbyte)n;
            });
            var rows = new[] { Of("MEND_501"), Of("MEND_503"), Of("MEND_506") };
            var choice = new[] { Of("MEND_505t"), Of("MEND_505t2"), Of("MEND_505t3") };
            foreach (short c in choice) D[c].Done();
            K.Veiled[Cheaper] = K.Veiled[Again] = K.Veiled[Stronger] = true;
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                int[] sure = { 0, 0, 0 };
                int secret = 0;
                for (int i = 0; i < q.nplay; i++)
                {
                    short c = q.play[i];
                    if (c == MEND_505) secret++; else if (c == rows[0]) sure[0]++;
                    else if (c == rows[1]) sure[1]++; else if (c == rows[2]) sure[2]++;
                }
                if (secret == 0) return;
                for (int i = 0; i < secret; i++) { int k = roll(3); sure[k] += k == 1 ? 1 : 2; }
                q.k[Cheaper] = sure[0];
                q.k[Again] = sure[1];
                q.k[Stronger] = sure[2];
            });
            D[MEND_505].OnCast((s, x) =>
            {
                s.ToHand(x.side, MEND_500);
                s.ToHand(x.side, MEND_502);
                s.ToHand(x.side, MEND_504);
                s.Ask(x, 0, choice);
            })
                .OnPick((s, x, i) =>
                {
                    var k = s.p[x.side].k;
                    if (s.pick[i] == choice[0]) k[Again]++;
                else if (s.pick[i] == choice[1]) k[Cheaper] += 2; else k[Stronger] += 2;
                });
        }

        // ---- Broxigar: out of the game until the fourth Demon falls -----------------------------------------------------------------------------
        private static void Portals()
        {
            D[TIME_020].OnStart((s, x) => { int i = s.DeckSlot(x.side, x.id); if (i >= 0) s.RemoveDeck(x.side, i); });
            D[TIME_020].NeverOpening = D[TIME_020].Vanishes = true;
            D[TIME_875t].NeverOpening = true;
            var door = new short[4];
            for (int i = 0; i < 4; i++) door[i] = Of("TIME_020t" + (i + 2));
            D[TIME_020t1].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side) || e.other <= 0 || s.On(e.other)
                    && s.M(e.other).hp > 0 && (s.M(e.other).fl & DEAD) == 0) return;
                s.DrawWhere(x.side, h => Array.IndexOf(door, h.card) >= 0);
            });
            for (int i = 0; i < 4; i++)
            {
                short demon = Of("TIME_020t" + (i + 2) + "t"), next = i < 3 ? door[i + 1] : (short)0;
                D[door[i]].OnCast((s, x) => s.Summon(1 - x.side, demon));
                D[demon].OnDeath((s, x) =>
                {
                    int to = 1 - x.side;
                    if (next == 0) { s.ToHand(to, Sim.Fresh(TIME_020, Held.START)); return; }
                    s.Draw(to);
                    s.IntoDeck(to, Sim.Fresh(next), by: x.side);
                });
            }
        }

        // ---- Irida: the deck waits in the Void --------------------------------------------------------------------------------------------------
        private static void Void()
        {
            short gate = Of("JAIL_719e2");
            D[JAIL_719].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nd <= 1) return;
                int stays = s.Roll(q.nd);
                for (int i = q.nd - 1; i >= 0; i--) if (i != stays) s.Bag(x.side, gate, q.d[i]);
                var last = q.d[stays];
                q.nd = 1;
                q.d[0] = last;
                s.AddFx(x.side, gate);
            });
            D[gate].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                for (int k = 0; k < 2; k++)
                {
                    int i = s.Bagged(x.side, gate);
                    if (i < 0) break;
                    var h = s.Unbag(x.side, i);
                    h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                    s.ToHand(x.side, h);
                }
                if (s.Bagged(x.side, gate) < 0) s.EndFx(x);
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (c.AppliedEnchantments == null) return;
                foreach (var e in c.AppliedEnchantments) if (e.Card.Id == "JAIL_719e2") foreach (var p in PayloadRules.Entries(e,
                    1)) if (side.nbag < Side.DeckMax)
                    {
                        side.bagOf[side.nbag] = gate;
                        side.bag[side.nbag++] = see ? Whole(p, c)
                            : new Held { fix = -1, st = Held.NEW };
                    }
            });
        }

        private static Held Whole(IPlayable p, Controller c) { var h = Bridge.Item(p, c); if (D[h.card].Self != null) h.mod = 0; return h; }

        // ---- Hero Powers of their own -----------------------------------------------------------------------------------------------------------
        private static void Powers()
        {
            short kiss = Of("JAIL_446hp"), mug = Of("JAIL_800hp1"), zee = Of("JAIL_800hp2"), less = Of("JAIL_800e");
            D[JAIL_446].OnPlay((s, x) => { if (s.p[x.side].power2 == 0) { s.p[x.side].power2 = kiss; s.p[x.side].power2Uses = 0; } });
            D[kiss].Pays(3).Aims(Def.Mine | Def.Foe | Def.Minions | Def.Must).OnUse((s, x) => s.Buff(x.target, 3, 0));
            D[JAIL_800].OnStart((s, x) =>
            {
                var q = s.p[x.side];
                int minions = 0, spells = 0;
                for (int i = 0; i < q.nd + q.nh; i++)
                {
                    var h = i < q.nd ? q.d[i] : q.h[i - q.nd];
                    if (!h.Is(Held.START)) continue;
                    if (D[h.card].Type == Def.MINION) minions++; else if (D[h.card].Type == Def.SPELL) spells++;
                }
                if (minions == 1) { s.SetPower(x.side, mug); s.AddFx(x.side, less); }
                if (spells == 0) s.SetPower(x.side, zee);
            });
            D[mug].Done();
            D[less].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side
                && D[h.card].Type == Def.MINION && s.p[side].power == mug && s.p[side].k[Turns] >= 3 && s.p[side].k[K.Minions] == 0
                ? cost - 2 : cost);
            D[zee].WithAura((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                for (int i = 0; i < q.nplay; i++) if (q.play[i] > 0 && D[q.play[i]].Type == Def.MINION) n++;
                if (n > 0 && n % 5 == 0) q.afl |= USED;
            });
            // The Death Knight's Blessing: the first Undead played each turn.
        }
    }
}
