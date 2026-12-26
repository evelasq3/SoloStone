namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Warlock and neutral cards.
    internal static class WarlockNeutral
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];

        internal static void Register()
        {
            Card("CATA_725").OnPlay((s, x) => s.Herald(x)).OnDeath((s, x) => s.Mend(x, Sim.Hero(x.side), 3));
            Card("JAIL_513").OnPlay((s, x) => s.Buff(x.id, 0, s.p[x.side].nh));
            // On the last charge the Soldier takes the Shrine's place, left of earlier ones.
            Card("CATA_492").OnUse((s, x) => { var y = x; if (!s.On(x.id)) y.id = 0; s.Herald(y); s.Draw(x.side); }).NeedsRoom();
            Card("JAIL_399").OnDeath((s, x) => { for (int i = 0; i < 2; i++) Bottom(s, x.side, Of("JAIL_399t1")); });
            Card("JAIL_399t1").Done();
            // The bottom three of the deck: known only where the deck keeps its order, else what was put there openly.
            Card("JAIL_510").OnCast((s, x) =>
            {
                s.DestroyAll(s.AllMinions(x.side));
                s.Settle();
                if (s.winner >= 0) return;
                var q = s.p[x.side];
                var ids = new int[3];
                int n = 0;
                for (int i = 0; i < q.nd && i < 3; i++) if (s.ordered || q.d[i].Is(Held.PUB)) ids[n++] = q.d[i].id;
                for (int tries = 0; n < Math.Min(3, q.nd) && tries < 40; tries++)
                {
                    var h = q.d[s.Roll(q.nd)];
                    if (!h.Is(Held.PUB) && Array.IndexOf(ids, h.id, 0, n) < 0) ids[n++] = h.id;
                }
                for (int k = 0; k < n && s.Room(x.side) > 0; k++)
                {
                    int i = s.DeckSlot(x.side, ids[k]);
                    if (i < 0) continue;
                    var h = q.d[i];
                    if (h.card <= 0 || D[h.card].Type != Def.MINION || !D[h.card].Is(DEMON)) continue;
                    s.RemoveDeck(x.side, i);
                    var m = s.Body(h.card, h);
                    s.Put(x.side, m);
                }
            });
            // The owner of the target draws.
            Card("FIR_954").OnCast((s, x) => { int owner = s.SideOf(x.target); s.Zap(x, x.target, 5); if (owner >= 0) s.Draw(owner); });
            Card("JAIL_515").OnCast((s, x) =>
            {
                int t = x.target;
                for (int k = 0; k < 20 && s.winner < 0 && t != 0 && s.On(t); k++)
                {
                    s.Zap(x, t, 2);
                    bool died = !s.Alive(t);
                    s.Settle();
                    if (!died) break;
                    var l = s.Living(s.Mins(1 - x.side));
                    t = l.Any ? s.Any(l) : 0;
                }
            });
            Card("TIME_031").OnCast((s, x) =>
            {
                var costs = new int[3];
                var ids = new int[Side.DeckMax];
                var was = new int[Side.DeckMax];
                for (int k = 0, n = 0; k < 3; k++)
                {
                    var q = s.p[x.side];
                    long used = 0;
                    for (int i = 0; i < n; i++) used |= 1L << Math.Min(63, costs[i]);
                    int m = q.nd;
                    for (int i = 0; i < m; i++) { ids[i] = q.d[i].id; was[i] = CostOf(q.d[i]); }
                    s.DrawWhere(x.side, h => (used >> Math.Min(63, CostOf(h)) & 1) == 0);
                    if (q.nd == m) break;
                    for (int i = 0; i < m; i++) if (s.DeckSlot(x.side, ids[i]) < 0) { costs[n++] = was[i]; break; }
                }
            });
            Card("EDR_485").OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION && CostOf(h) >= 7));
            Card("EDR_571").OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && CostOf(h) >= 5));
            Card("FIR_929").OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && D[h.card].School == FIRE));
            // Gained Deathrattles: the enchantment remembers whose text it is.
            Card("EDR_491").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = q.deadAt; i < q.ndead && s.On(x.id); i++)
                    if (D[q.dead[i]].Rattle != null) s.M(x.id).Gain(Of("EDR_491e"), q.dead[i]);
            });
            Card("EDR_491e").Reads(e => Db.Of(SabberStoneCore.Model.Cards.FromAssetId(e[Tag.TAG_SCRIPT_DATA_NUM_1]))).OnDeath((s, x) =>
            {
                if (x.n <= 0 || x.n >= N) return;
                var c = x;
                c.card = (short)x.n;
                c.n = c.m = 0;
                D[c.card].Rattle?.Invoke(s, c);
            });
            Card("DINO_131").OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++)
                    if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION && D[q.d[i].card].Is(BEAST) && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.d[at];
                s.RemoveDeck(x.side, at);
                var m = s.Body(h.card, h);
                int id = s.Put(x.side, m, s.Right(x));
                if (id != 0) s.Buff(id, 0, 0, LIFESTEAL);
            });
            // Each wave is one weaker; Spell Damage makes more waves.
            Card("CATA_491").OnCast((s, x) =>
            {
                for (int w = 0; w < 30 && s.winner < 0; w++)
                {
                    int n = s.Boost(x, 3 - w);
                    if (n <= 0) break;
                    s.HurtAll(x, s.AllMinions(x.side), n);
                    s.Settle();
                }
            });
            Card("DINO_132").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 5);
            });
            Card("CORE_EX1_312").OnCast((s, x) =>
            {
                for (int side = 0; side < 2; side++) for (int i = 0; i < s.p[side].nb; i++)
                    if ((s.p[side].b[i].fl & (DORMANT | UNTOUCHABLE)) == 0) s.Destroy(s.p[side].b[i].id);
            });
            Card("DINO_402").OnCast((s, x) =>
            {
                int t = x.target;
                if (!s.On(t)) return;
                s.SetStats(t, 1, 1);
                int room = s.Room(x.side);
                bool awake = (s.M(t).fl & DORMANT) == 0; // a copy of a minion that is awake does not fall asleep again
                for (int i = 0; i < room && s.Room(x.side) > 0 && s.Alive(t); i++)
                {
                    int c = s.Copy(t, x.side, s.SlotOf(t) + 1 + i);
                    if (awake && c != 0) { s.M(c).fl &= ~DORMANT; s.M(c).sleep = 0; s.Refresh(); }
                }
            });
            Card("JAIL_997").OnCast((s, x) =>
            {
                int t = x.target;
                if (!s.On(t) || !s.Alive(t)) return;
                if (s.SideOf(t) == x.side && D[s.M(t).card].Is(DEMON)) s.Buff(t, 3, 3); else s.Sleep(t, 2);
            });
            // Two of its owner's turn ends, the casting turn's first.
            Card("EDR_482").OnCast((s, x) => { s.Mend(x, Sim.Hero(x.side), 12); s.AddFx(x.side, Of("EDR_482e"), d: 2); });
            Card("EDR_482e").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int left = --s.D(x);
                if (left <= 0) s.EndFx(x);
                s.Zap(x, Sim.Hero(x.side), 3);
            }).Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);
            Card("TIME_027").OnCast((s, x) =>
            {
                int n = s.Boost(x, 6);
                s.IntoDeck(x.side, Of("TIME_025t"), 2);
                s.Missiles(x, () => s.Foes(x.side), n);
            });
            Card("TIME_025t").OnDrawn((s, x) => { s.Zap(x, Sim.Hero(x.side), 3); s.Draw(x.side); })
                .OnCast((s, x) => s.Zap(x, Sim.Hero(x.side), 3));
            Card("CORE_EX1_302").OnCast((s, x) => { s.Zap(x, x.target, 1); if (!s.Alive(x.target)) s.Draw(x.side); });
            Card("CORE_EX1_309").OnCast((s, x) => { s.Destroy(x.target); s.Mend(x, Sim.Hero(x.side), 3); });
            Card("EDR_654").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                    && q.h[i].Is(Held.GIFTED)) q.h[i].mod -= 2;
            });
            // Discover with a Dark Gift, then a copy of it (the copy does not go to the deck for Sweet Dreams).
            Card("FIR_924").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON), x.side, x.card),
                gifts: true)).OnPick((s, x, i) =>
                {
                    var h = Sim.Fresh(s.pick[i]);
                    if (s.pickGift[i] != 0) Gifts.Give(s, x.side, ref h, s.pickGift[i], true);
                    var copy = h;
                    copy.st &= unchecked((ushort)~Held.SWEET);
                    s.ToHand(x.side, h);
                    s.ToHand(x.side, copy);
                });
            // Wallow mirrors gifts given to its side, its own too.
            Card("EDR_487").InHand(Ev.Gift, (s, x, e) =>
            {
                if (e.side != x.side || e.card <= 0 || D[e.card].Type != Def.MINION) return;
                int i = s.HandSlot(x.side, x.id);
                if (i < 0) return;
                Mirror(ref s.p[x.side].h[i], e.srcCard);
                if (e.srcCard == EDR_100t8) { var h = s.p[x.side].h[i]; s.RemoveHand(x.side, i); s.IntoDeck(x.side, h, true); }
            }).InDeck(Ev.Gift, (s, x, e) =>
            {
                if (e.side != x.side || e.card <= 0 || D[e.card].Type != Def.MINION) return;
                int i = s.DeckSlot(x.side, x.id);
                if (i >= 0) Mirror(ref s.p[x.side].d[i], e.srcCard);
            });
            Card("CORE_NEW1_018").OnPlay((s, x) => { var q = s.p[x.side]; if (q.wCard > 0) s.Buff(x.id, q.wAtk + q.wTmp + q.waAtk, 0); });
            Card("CORE_NEW1_021").On(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) s.DestroyAll(s.AllMinions(x.side)); });
            Card("CORE_CFM_790").OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                if (s.Room(foe) == 0) return;
                var q = s.p[foe];
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.h[at];
                s.RemoveHand(foe, at);
                s.Join(foe);
                var m = s.Body(h.card, h);
                s.Put(foe, m);
            });
            Card("JAIL_030").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != x.id || !s.Alive(x.id)) return;
                s.Draw(x.side);
                s.Vanish(x.id);
            });
            Card("FIR_921").OnPlay((s, x) => { if (s.p[x.side].k[K.Imbue] >= 2) s.Draw(x.side, 2); });
            // Rewind is the core's; a Beast played last turn makes the pick cheaper.
            Card("CORE_EDR_004_2026").OnPlay((s, x) =>
                s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: SabberStoneCore.Enums.Race.BEAST), x.side,
                x.card), gifts: true)).OnPick((s, x, i) =>
                {
                    var q = s.p[x.side];
                    bool kin = false;
                    for (int k = q.lastAt; k < q.turnAt; k++) kin |= D[q.play[k]].Type == Def.MINION
                        && D[q.play[k]].Is(BEAST);
                    var h = Sim.Fresh(s.pick[i]);
                    if (s.pickGift[i] != 0) Gifts.Give(s, x.side, ref h, s.pickGift[i], true);
                    if (kin) h.mod--;
                    s.ToHand(x.side, h);
                });
            Def yore = Card("EDR_979");
            yore.ActiveAlways = true;
            yore.On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id)
                    || (s.M(x.id).fl & (DORMANT | SILENCED)) != DORMANT) return;
                s.Armor(x.side, 3);
                s.Draw(x.side);
            });
            Card("CORE_EX1_007").On(Ev.Damage, (s, x, e) => { if (e.who == x.id) s.Draw(x.side); });
            Card("FIR_958").OnDeath((s, x) => s.HurtAll(x, s.Foes(x.side), s.cur == x.side ? 1 : 4));
            Card("TLC_480").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side == x.side) foreach (int id in s.Mins(1 - x.side)) s.SetStats(id, 1,
                    1);
            });
            Card("CATA_111").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Is(DRAGON)) { s.Refill(x.side, 2); return; }
            });
            // Gemstone Hoarder remembers the card it threw away, not its buffs.
            Card("CATA_897").OnPlay((s, x) =>
            {
                var l = new Ids();
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                if (s.On(x.id)) s.M(x.id)
                    .Gain(Of("CATA_897e3"), s.p[x.side].h[at].card);
                s.Discard(x.side, at);
            });
            Card("CATA_897e3").Reads(e => e is SabberStoneCore.Model.Entities.Enchantment n ? Db.Of(n.CapturedCard) : 0)
                .OnDeath((s, x) => { if (x.n > 0 && x.n < N) s.ToHand(x.side, (short)x.n, -1); });
            Card("TIME_047").WithCost((Sim s, int side, ref Held h) => -s.p[1 - side].k[HeroHits]);
            Library.Rule(Ev.Damage, (s, x, e) => { if (e.who < 0) s.p[e.side].k[HeroHits]++; });
            // Either side: the neighbours are those where it landed.
            Card("JAIL_461").OnPlay((s, x) =>
            {
                int side = s.SideOf(x.id);
                if (side < 0) return;
                var l = new Ids();
                foreach (int id in s.Beside(x.id)) if (s.Alive(id) && s.M(id).Here) l.Add(id);
                if (l.Any) s.Destroy(s.Any(l));
            });
            Card("JAIL_998").OnPlay((s, x) => { if (x.target != 0) s.Buff(x.target, 2, 0, RUSH); });
            Card("CATA_999").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Hurt(x, Sim.Hero(1 - x.side), 4); });
            Card("BE_036").OnPlay((s, x) =>
            {
                var l = new Ids();
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                var q = s.p[x.side];
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                for (int k = 0; k < q.nh; k++) if (5 - Math.Abs(k - at) > 0) q.h[k].mod -= (sbyte)(5 - Math.Abs(k - at));
            });
            Card("JAIL_407").On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, keyword: Tag.BATTLECRY), x.side, x.card,
                        PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -2);
            });
            // City Chief Esho: every minion left in the deck shares a type.
            Card("TLC_110").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int common = -1;
                for (int i = 0; i < q.nd; i++)
                {
                    if (q.d[i].card <= 0) continue;
                    var d = D[q.d[i].card];
                    if (d.Type != Def.MINION || d.Is(ALL)) continue;
                    common = common == -1 ? d.Races : common & d.Races;
                    if (common == 0) return;
                }
                for (int i = 0; i < q.nb; i++) if (q.b[i].id != x.id && q.b[i].Minion) s.Buff(q.b[i].id, 2, 2);
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION)
                {
                    q.h[i].atk += 2;
                    q.h[i].hp += 2;
                }
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION)
                {
                    q.d[i].atk += 2;
                    q.d[i].hp += 2;
                }
            });
            Card("TIME_058").OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2,
                    maxCost: 2), x.side, x.card);
                if (c == 0) return;
                var m = s.Body(c, Sim.Fresh(c));
                m.fl |= DORMANT;
                m.sleep = 2;
                s.Put(x.side, m, s.Right(x));
            });
            Rafaams();
            Bridge.Extra.Add((g, c, side, see) => side.k[HeroHits] = g.HistoryFacts.Query.HeroDamageEventCount(c.Id,
                g.HistoryFacts.Query.ThisTurn));
        }

        private static readonly int HeroHits = K.New("enemy hero hits this turn", K.Turn, null);
        // The engine keeps damage facts only in games where some card asks for them, so this counter is read but not compared.

        private static void Rafaams()
        {
            var nine = new short[9];
            for (int i = 0; i < 9; i++) nine[i] = Of("TIME_005t" + (i + 1));
            short boss = Of("TIME_005"), sheep = Of("TIME_005t9t");
            bool Family(short c) => c > 0 && (c == boss || c == sheep || Array.IndexOf(nine, c) >= 0);
            bool Holding(Sim s, int side)
            {
                var q = s.p[side];
                for (int i = 0; i < q.nh; i++) if (Family(q.h[i].card)) return true;
                return false;
            }
            Ids Others(Sim s, Ctx x)
            {
                var l = new Ids();
                foreach (int id in s.AllMinions(x.side)) if (!Family(s.M(id).card)) l.Add(id);
                return l;
            }

            D[boss].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int got = 0;
                for (int i = 0; i < q.nplay; i++)
                {
                    int k = Array.IndexOf(nine, q.play[i]);
                    if (k >= 0) got |= 1 << k;
                }
                if (got == 511) s.p[1 - x.side].hp = 0;
            });
            Do draw = (s, x) => s.DrawWhere(x.side, h => Family(h.card));
            D[nine[0]].OnPlay(draw).OnDeath(draw);
            D[nine[1]].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (Family(q.h[i].card)) { q.h[i].atk += 2; q.h[i].hp += 2; }
                foreach (int id in s.Mins(x.side)) if (id != x.id && Family(s.M(id).card)) s.Buff(id, 2, 2);
            });
            // Up to three different Rafaams of the deck; the engine does not count this as a Discover.
            D[nine[2]].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var kinds = new short[12];
                int n = 0;
                for (int i = 0; i < q.nd && n < 12; i++) if (Family(q.d[i].card)
                        && Array.IndexOf(kinds, q.d[i].card, 0, n) < 0) kinds[n++] = q.d[i].card;
                if (n == 0) return;
                var offer = new short[Math.Min(3, n)];
                int got = 0;
                for (int h = 0; h < s.nhint && got < offer.Length; h++)
                {
                    int k = Array.IndexOf(kinds, s.hint[h], 0, n);
                    if (k >= 0) { offer[got++] = kinds[k]; kinds[k] = kinds[--n]; }
                }
                while (got < offer.Length) { int k = s.Roll(n); offer[got++] = kinds[k]; kinds[k] = kinds[--n]; }
                s.Ask(x, 0, offer);
            }).OnPick((s, x, i) => { short c = s.pick[i]; s.DrawWhere(x.side, h => h.card == c); });
            D[nine[3]].OnPlay((s, x) => s.Armor(x.side, Holding(s, x.side) ? 10 : 5));
            D[nine[4]].OnPlay((s, x) => { if (Holding(s, x.side) && s.On(x.id)) s.Copy(x.id, x.side); });
            D[nine[5]].OnPlay((s, x) => s.HurtAll(x, Others(s, x), 6));
            D[nine[6]].WithCost((Sim s, int side, ref Held h) =>
            {
                var q = s.p[side];
                int n = 0;
                for (int i = 0; i < q.nplay; i++) if (Family(q.play[i])) n++;
                return -n;
            });
            D[nine[7]].OnPlay((s, x) => s.AddFx(x.side, Of("TIME_005t8e")));
            Card("TIME_005t8e").WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && Family(h.card) ? cost - 3
                : cost).On(Ev.PlayCard, (s, x, e) => { if (e.side == x.side && Family(e.card)) s.EndFx(x); });
            D[nine[8]].OnPlay((s, x) => { foreach (int id in Others(s, x)) s.Transform(id, sheep); });
            D[sheep].Done();
        }

        private static int CostOf(in Held h) => Math.Max(0, (h.fix >= 0 ? h.fix : D[h.card].Cost) + h.mod);

        private static void Bottom(Sim s, int side, short card)
        {
            var x = s.p[side];
            if (x.nd >= Side.DeckMax) return;
            s.IntoDeck(side, Sim.Fresh(card), true);
            var h = x.d[x.nd - 1];
            Array.Copy(x.d, 0, x.d, 1, x.nd - 1);
            x.d[0] = h;
        }

        /// A Dark Gift's effect without telling anyone (Wallow's copy of it).
        private static void Mirror(ref Held h, short gift)
        {
            h.st |= Held.GIFTED;
            switch (gift)
            {
                case EDR_100t: h.atk += 3; h.fl |= LIFESTEAL; break;
                case EDR_100t1: h.atk += 2; h.hp += 2; h.fl |= ELUSIVE; break;
                case EDR_100t2: h.atk -= 2; h.mod -= 2; break;
                case EDR_100t3: h.hp += 4; h.fl |= TAUNT; break;
                case EDR_100t5: h.Gain(EDR_100t5e); break;
                case EDR_100t6: h.fl |= CHARGE; break;
                case EDR_100t7: h.Gain(EDR_100t7e);
                break;
                case EDR_100t8: h.atk += 4; h.hp += 5; break;
                case EDR_100t9: h.fl |= REBORN; h.Gain(EDR_100t9e); break;
                case EDR_100t13: h.fl |= DIVINE | WINDFURY; break;
            }
        }
    }
}
