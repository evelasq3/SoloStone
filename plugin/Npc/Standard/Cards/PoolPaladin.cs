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

    /// Today's Paladin cards (and the neutral Un'Goro ones of the same batch).
    internal static class PoolPaladin
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];

        internal static void Register()
        {
            Spells();
            Minions();
            Recruits();
            Neutrals();
            Runi();
        }

        // ---- shared -----------------------------------------------------------------------------------------------------
        /// Sets both numbers; a raised one is a gain to whoever watches for one (a Colossal body and its legs).
        private static void Set(Sim s, int id, int n)
        {
            if (!s.On(id)) return;
            ref Min m = ref s.M(id);
            int atk = Math.Max(0, n - m.Attack), hp = Math.Max(0, n - (m.max - m.aHp));
            s.SetStats(id, n, n);
            if ((atk > 0 || hp > 0) && s.On(id))
                s.Fire(new Evt { ev = Ev.Gain, side = s.SideOf(id), who = id, card = s.M(id).card, n = atk, other = hp });
        }

        /// Room in the zone that secrets, sigils, quests, auras and objectives share.
        private static int FreeSlots(Sim s, int side)
        {
            var q = s.p[side];
            int n = 5;
            for (int i = 0; i < q.nx; i++)
            {
                var d = D[q.fx[i].code];
                if (d.Secret || d.Quest || d.Sigil || d.Type == Def.SPELL && d.Turns > 0) n--;
            }
            return n;
        }

        private static bool SharesRace(Def a, Def b) => a.Type == Def.MINION && b.Type == Def.MINION && a.Races != 0 && b.Races != 0
            && ((a.Races & b.Races) != 0 || a.Is(ALL) || b.Is(ALL));

        private static readonly ulong[] BonusKeys = { TAUNT, WINDFURY, DIVINE, POISON, ELUSIVE, RUSH, LIFESTEAL, REBORN };
        /// Random Bonus Effects, never one the minion already has; Rush only for one that could not attack anyway.
        private static void Bonus(Sim s, int id, int count)
        {
            var l = new ulong[8];
            for (int k = 0; k < count; k++)
            {
                if (!s.Find(id, out int side, out int i)) return;
                var m = s.p[side].b[i];
                if ((m.fl & UNTOUCHABLE) != 0) return;
                int n = 0;
                foreach (ulong key in BonusKeys)
                    if (!m.Has(key) && (key != RUSH || s.cur == side && m.atkN == 0 && !s.CanAttack(side, i))) l[n++] = key;
                if (n == 0) return;
                ulong got = l[s.Roll(n)];
                s.Buff(id, 0, 0, got);
                if (got == REBORN) s.M(id).fl &= ~WASREBORN;
            }
        }

        private static void Gain(Sim s, int side, in OfflinePoolFilter filter, short source, int mod = 0)
        {
            short c = s.Random(filter, side, source, PoolDestination.Hand);
            if (c > 0) s.ToHand(side, c, mod);
        }

        // ---- spells and what they leave ----------------------------------------------------------------------------------
        private static void Spells()
        {
            // Sandfury Aura.
            Card("CATA_480").Lasts(3).If((s, side) => FreeSlots(s, side) > 0);
            short sandfury = Of("CATA_480");
            Library.TwiceMinions.Add((s, side) => s.HasFx(side, sandfury));

            // Gelbin's Triumph: the longer time waits on the card (d), goes with it into play and is added to the clock there.
            var auras = new[] { "TTN_851", "TIME_700", "END_011", "CATA_480", "JAIL_327", "BE_146" };
            var gelbin = new OfflinePoolFilter(type: CardType.SPELL, cardIds: auras);
            Card("CATA_621").OnCast((s, x) =>
            {
                short c = s.Random(gelbin, x.side, x.card, PoolDestination.Hand);
                if (c > 0) { var h = Sim.Fresh(c); h.d = 1; s.ToHand(x.side, h); }
            });
            var longer = auras.Select(a => Of(a)).Where(a => a > 0).ToArray();
            foreach (short a in longer)
            {
                var d = D[a];
                d.Data = e => e is IPlayable p && (p.Zone?.Type == Zone.HAND || p.Zone?.Type == Zone.DECK) ? p[(Tag)32500] : 0;
            }
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nx; i++) if (q.fx[i].d > 0 && Array.IndexOf(longer, q.fx[i].code) >= 0)
                    {
                        q.fx[i].turns += (short)q.fx[i].d;
                        q.fx[i].d = 0;
                    }
                }
            });

            Card("CORE_GVG_061").OnCast((s, x) =>
            {
                for (int i = 0; i < 3; i++) s.Summon(x.side, CS2_101t);
                s.Equip(x.side, Of("CS2_091"));
            });
            Card("CS2_091").Done();
            Card("CORE_KAR_077").OnCast((s, x) =>
            {
                s.Buff(x.target, 2, 2);
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2, maxCost: 2), x.side, x.card);
                if (c > 0) s.Summon(x.side, c);
            });
            Card("CORE_TSC_076").OnCast((s, x) =>
            {
                s.Summon(x.side, Of("TSC_076t3"));
                s.Summon(x.side, Of("TSC_076t2"));
                s.Summon(x.side, Of("TSC_076t"));
            });
            Card("TSC_076t3").Done();
            Card("TSC_076t2").Done();
            Card("TSC_076t").Done();

            // Hatching Ceremony: an objective that pays at the end of the owner's next turn. Clock 5: nothing ticks it but itself.
            short hatch = Of("DINO_405");
            D[hatch].Sigil = true;
            D[hatch].Clock = 5;
            D[hatch].OnCast((s, x) => { var q = s.p[x.side]; for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) q.fx[i].turns = 2; })
                .On(Ev.TurnEnd, (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    var q = s.p[x.side];
                    for (int i = 0; i < q.nx; i++)
                    {
                        if (q.fx[i].id != x.id || q.fx[i].d == s.turn) continue;
                        q.fx[i].d = s.turn;
                        if (--q.fx[i].turns > 0) return;
                        s.RemoveFxAt(x.side, i);
                        foreach (int id in s.Mins(x.side)) s.Buff(id, 2, 2);
                        return;
                    }
                }).If((s, side) => FreeSlots(s, side) > 0);
            Card("DINO_405e").Done();

            Card("DINO_424").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, rarity: Rarity.LEGENDARY), x.side, x.card))).OnPick((s, x, i) =>
                {
                    if (s.Room(x.side) == 0) return;
                    int id = s.Summon(x.side, s.pick[i]);
                    if (id != 0) Set(s, id, 10);
                });
            Card("DINO_424e").Done();

            Card("EDR_252").OnCast((s, x) =>
            {
                if (s.Find(x.target, out int side, out _))
                {
                    int n = side == x.side ? 3 : 1;
                    Set(s, x.target, n);
                }
            });
            Card("EDR_252e").Done();
            Card("EDR_252e1").Done();

            Card("EDR_255").OnCast((s, x) =>
            {
                var low = new int[8];
                for (int k = 0; k < 2 && s.winner < 0; k++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (!l.Any) return;
                    int best = int.MaxValue, n = 0;
                    foreach (int id in l) { int hp = s.HpOf(id); if (hp < best) { best = hp; n = 0; } if (hp == best) low[n++] = id; }
                    s.Zap(x, low[s.Roll(n)], 5);
                }
            });

            // Smoldering Strength: d counts the owner's turns it has lasted in hand.
            short smolder = Of("FIR_914");
            D[smolder].OnCast((s, x) => { int n = 1 + x.held.d; s.Buff(x.target, n, n); })
                .InHand(Ev.TurnEnd, (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    int i = s.HandSlot(x.side, x.id);
                    if (i < 0) return;
                    if (s.p[x.side].h[i].d >= 2) s.Discard(x.side, i); else s.p[x.side].h[i].d++;
                })
                .Reads(e => e is IPlayable p && p.Zone?.Type == Zone.HAND ? Math.Max(0, p[Tag.TAG_SCRIPT_DATA_NUM_1] - 1) : 0);
            Card("FIR_914e").Done();

            // Searing Reflection: the copy keeps the hand card's enchantments, then is set to 8/8.
            Card("FIR_941").OnCast((s, x) =>
            {
                int id = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                if (id == 0) return;
                int i = s.HandSlot(x.side, id);
                if (i < 0 || s.Room(x.side) == 0) return;
                var h = s.p[x.side].h[i];
                var m = s.Body(h.card, h);
                m.atk = 8;
                m.hp = m.max = 8;
                m.fl |= DIVINE;
                s.Put(x.side, m);
            });
            Card("FIR_941e1").Done();

            Card("MEND_805").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = q.deadAt; i < q.ndead; i++)
                {
                    short c = q.dead[i];
                    if (c <= 0) continue;
                    var h = Sim.Fresh(c);
                    h.atk = 3;
                    h.hp = 3;
                    s.ToHand(x.side, h);
                }
            });
            Card("MEND_805e").Done();

            Card("TIME_016").OnCast((s, x) => s.Discover(x,
                s.Pool(new OfflinePoolFilter(PoolScope.Past, PoolClassMode.Exact, CardClass.PALADIN, CardType.MINION,
                race: Race.MECHANICAL), x.side, x.card))).OnPick((s, x, i) =>
                {
                    var h = Sim.Fresh(s.pick[i]);
                    h.atk = 5;
                    h.hp = 5;
                    s.ToHand(x.side, h);
                });
            Card("TIME_016e").Done();

            Card("TIME_018").OnCast((s, x) =>
            {
                int cost = 0;
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 5), x.side, x.card,
                        PoolDestination.Hand);
                    if (c <= 0) continue;
                    int id = s.ToHand(x.side, c);
                    int at = id != 0 ? s.HandSlot(x.side, id) : -1;
                    cost += at >= 0 ? s.Cost(x.side, at) : D[c].Cost;
                }
                s.Mend(x, Sim.Hero(x.side), cost);
            });

            // Ready the Fleet.
            Card("TLC_441").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                var kind = D[s.M(x.target).card];
                foreach (int id in s.Mins(x.side)) if (id == x.target || SharesRace(D[s.M(id).card], kind)) s.Buff(id, 1, 2);
            });
            Card("TLC_441e2").Done();

            Card("TLC_444").OnCast((s, x) => Bonus(s, x.target, 3));

            Card("TLC_477").OnCast((s, x) => s.Buff(x.target, 4, 4, 0, Of("TLC_477e")));
            Card("TLC_477e").OnDeath((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4), x.side, x.card);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });

            // Submerged Map: the other two offers ride on the found card (and on its body), and are offered again when it is played this turn.
            short map = Of("TLC_442"), note = Of("TLC_442e");
            D[map].OnCast((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.MURLOC), x.side,
                x.card))).OnPick((s, x, i) =>
                {
                    int others = 0, shift = 0;
                    for (int k = 0; k < 3; k++) if (k != i) { others |= s.pick[k] << shift; shift += 16; }
                    int id = s.Take(x, i);
                    int at = s.HandSlot(x.side, id);
                    if (at >= 0) s.p[x.side].h[at].Gain(note, others);
                });
            D[note].ReadByCard = true;
            D[note].Data = e => 0;
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (e.who <= 0 || !s.On(e.who)) return;
                ref Min m = ref s.M(e.who);
                if (!m.With(note)) return;
                for (int k = 0; k < 4; k++) if (m.E(k).code == note)
                {
                    int d = m.E(k).d;
                    m.Drop(note);
                    s.AddFx(e.side, note, 0, d, e.who);
                    break;
                }
            });
            D[note].On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                int d = 0;
                bool mine = false;
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) { d = q.fx[i].d; mine = q.fx[i].d2 == e.who; }
                if (!mine) return;
                s.EndFx(x);
                var y = x;
                y.auto = false;
                s.Ask(y, 0, (short)(d & 0xFFFF), (short)(d >> 16));
            });
            D[note].InHand(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                ref Held h = ref s.H(x.side, x.id);
                if (h.e0.code == note) { h.e0 = h.e1; h.e1 = h.e2; h.e2 = default; } else if (h.e1.code == note)
                {
                    h.e1 = h.e2;
                    h.e2 = default;
                }
                else if (h.e2.code == note) h.e2 = default;
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (!see || c.AppliedEnchantments == null) return;
                foreach (var e in c.AppliedEnchantments)
                {
                    if (e.Card.Id != "TLC_442e") continue;
                    for (int i = 0; i < side.nh; i++)
                    {
                        if (side.h[i].id != e[Tag.TAG_SCRIPT_DATA_NUM_1]) continue;
                        int others = 0, shift = 0;
                        foreach (int id in new[] { e[Tag.TAG_SCRIPT_DATA_NUM_2], e[Tag.TAG_SCRIPT_DATA_ENT_1] }) if (id != 0
                            && g.IdEntityDic.TryGetValue(id, out var o)) { others |= Of(o.Card) << shift; shift += 16; }
                        side.h[i].Gain(note, others);
                    }
                }
            });
        }

        // ---- minions, weapons and the location ---------------------------------------------------------------------------
        private static void Minions()
        {
            // Chamber of Aspects. Using it needs a minion in hand; playing it does not, so the condition sits on the part that is used.
            short chamber = Of("CATA_477");
            var closed = new Def { Type = Def.LOCATION, Aim = Def.Mine | Def.Minions | Def.Must, AimWhen = (s, side) =>
                !HoldsMinion(s, side), AimIf = (s, side, id) => false };
            var open = D[chamber];
            open.OnUse((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at >= 0) { s.p[x.side].h[at].atk += 2; s.p[x.side].h[at].hp += 2; }
            });
            open.AimOf = v => closed;
            Card("CATA_477e").Done();

            Card("CATA_478").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id) || s.Room(x.side) == 0) return;
                var m = s.M(x.id);
                int id = s.Summon(x.side, Of("CATA_478t"), s.Right(x), atk: m.Attack, hp: m.hp);
                if (id != 0 && m.hp <= 0) s.Destroy(id);
            });

            Card("CORE_BAR_878").On(Ev.AfterCast, (s, x,
                e) => { if (e.side == x.side && D[e.card].School == HOLY) s.Summon(x.side, Of("BAR_878t"), s.Right(x)); });
            Card("BAR_878t").Done();
            Card("CORE_CFM_753").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) { q.h[i].atk++; q.h[i].hp++; }
            });
            Card("CORE_EX1_362").OnPlay((s, x) => { if (x.target != 0 && s.On(x.target)) s.Key(x.target, DIVINE); });
            Card("CORE_EX1_383").OnDeath((s, x) => s.Equip(x.side, Of("EX1_383t")));
            Card("EX1_383t").Done();
            Card("CORE_GVG_059").OnPlay((s, x) => { var l = s.Mins(x.side); if (l.Any) s.Key(s.Any(l), DIVINE | TAUNT); });
            Card("CORE_KAR_057").OnPlay((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card)))
                .OnPick((s, x, i) =>
                {
                    short c = s.pick[i];
                    s.Take(x, i);
                    s.Mend(x, Sim.Hero(x.side), D[c].Cost);
                });
            Card("CORE_ONY_022").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 5), x.side, x.card), counts: false));
            Card("CORE_SW_047").On(Ev.Shield, (s, x, e) =>
            {
                if (e.side != x.side || e.who <= 0 || e.n == -1) return;
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION && s.Roll(++n) == 0) at = i;
                if (at >= 0) { q.h[at].atk += 5; q.h[at].hp += 5; }
            });

            Card("DINO_404").OnPlay((s, x) =>
            {
                if (s.Kindred(x.side, x.card)) foreach (int id in s.Mins(x.side, x.id)) s.Buff(id, 0, 0,
                    RUSH);
            });

            Card("EDR_253").On(Ev.AfterAttack, (s, x, e) => { if (e.side == x.side && e.who == Sim.Hero(x.side)) s.Draw(x.side); });

            Card("EDR_256").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool any = false;
                for (int i = 0; i < q.nd; i++) any |= q.d[i].card > 0 && !q.d[i].Is(Held.START);
                if (!any) return;
                s.DrawWhere(x.side, h => !h.Is(Held.START));
                s.Buff(x.id, 2, 2);
            });
            Card("EDR_256e").Done();

            // Lightmender.
            Card("EDR_257").Done();
            Card("EDR_257a").OnCast((s, x) => s.Buff(x.id, 3, 0, DIVINE));
            Card("EDR_257b").OnCast((s, x) => s.Buff(x.id, 0, 3, LIFESTEAL));
            Card("EDR_257ae").Done();
            Card("EDR_257be").Done();

            // Ursol: the spell is taken from hand into an aura that casts it at the end of its owner's turns (d: the spell, d2: its number).
            short ursol = Of("EDR_259e1");
            Card("EDR_259").OnPlay((s, x) =>
            {
                if (FreeSlots(s, x.side) <= 0) return;
                var q = s.p[x.side];
                int best = -1, n = 0, at = -1;
                for (int i = 0; i < q.nh; i++)
                {
                    if (q.h[i].card <= 0 || D[q.h[i].card].Type != Def.SPELL) continue;
                    int c = s.Cost(x.side, i);
                    if (c > best) { best = c; n = 0; }
                    if (c == best && s.Roll(++n) == 0) at = i;
                }
                if (at < 0) return;
                var h = q.h[at];
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                s.AddFx(x.side, ursol, D[ursol].Turns, h.card, h.d);
            });
            D[ursol].Lasts(3).On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id && q.fx[i].d > 0)
                {
                    var h = Sim.Fresh((short)q.fx[i].d);
                    h.d = q.fx[i].d2;
                    s.CastFor(x.side, h.card, 0, h);
                    return;
                }
            }).Reads(e => { var l = PayloadRules.Entries((IPlayable)e, 1); return l.Length > 0 ? Of(l[0].Card) : 0; });
            D[ursol].Secretive = true;
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                for (int i = 0; i < q.nx; i++)
                {
                    if (q.fx[i].code != ursol) continue;
                    var pool = s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact,
                        exactClass: CardClass.PALADIN, type: CardType.SPELL), 1 - me);
                    q.fx[i].d = pool.Length > 0 ? pool[roll(pool.Length)] : 0;
                    q.fx[i].d2 = 0;
                }
            });

            Card("FIR_961").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL
                    && s.Cost(x.side, i) >= 5) { if (s.On(x.id)) s.Key(x.id, DIVINE | LIFESTEAL); return; }
            });

            Card("JAIL_118").OnPlay((s, x) =>
            {
                for (int k = 0; k < 2; k++)
                    foreach (int id in s.Mins(k == 0 ? x.side : 1 - x.side))
                    {
                        var d = D[s.M(id).card];
                        if (d.Cls != PALADIN && (d.Classes >> PALADIN & 1) == 0) s.Destroy(id);
                    }
            });

            Card("JAIL_328").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Cls == NEUTRAL) return;
                Gain(s, x.side, new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.PALADIN), x.card, -2);
            });

            Card("JAIL_329").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.side != x.side || e.who != Sim.Hero(x.side)) return;
                foreach (int id in s.Mins(x.side))
                {
                    var d = D[s.M(id).card];
                    if (d.Cls == PALADIN || (d.Classes >> PALADIN & 1) != 0) s.Buff(id, 2, 2);
                }
            });
            Card("JAIL_329e").Done();

            Card("TIME_015").OnPlay((s, x) => { s.Mend(x, Sim.Hero(x.side), 3); s.Key(Sim.Hero(x.side), DIVINE); });
            Card("TIME_017").OnDeath((s, x) => s.Summon(x.side, Of("GVG_079"), s.Right(x)));
            Card("GVG_079").Done();

            // PMM Infinitizer: the ban on attacking heroes lasts until the turn ends.
            Card("TIME_043").OnPlay((s, x) =>
            {
                if (x.target == 0 || !s.On(x.target)) return;
                Set(s, x.target, 8);
                if (s.On(x.target)) s.M(x.target).tfl |= NOHERO;
            });
            Card("TIME_043e2").Done();
            Card("TIME_043e").Done();

            // Gnomeregan: three stages of one location.
            short present = Of("TIME_044t1"), future = Of("TIME_044t2"), leper = Of("TIME_044t1e");
            void Stage(string id, int stage, short next) => Card(id).OnUse((s, x) =>
            {
                s.Buff(x.target, 2, 1);
                if (stage > 0) s.Buff(x.target, 0, 0, 0, leper);
                if (stage == 2 && s.On(x.target)) s.Key(x.target, DIVINE);
                if (next > 0 && x.n > 1 && s.On(x.id)) s.M(x.id).card = next;
            });
            Stage("TIME_044", 0, present);
            Stage("TIME_044t1", 1, future);
            Stage("TIME_044t2", 2, 0);
            D[leper].OnDeath((s, x) => s.Hurt(x, Sim.Hero(1 - x.side), 2));
            Card("TIME_044e").Done();

            Card("TLC_240").OnDeath((s, x) =>
            {
                int at = s.Right(x);
                for (int i = 0; i < 3; i++)
                {
                    int id = s.Summon(x.side, Of(i == 0 ? "TLC_240t" : i == 1 ? "TLC_240t2" : "TLC_240t3"), at);
                    if (id == 0) continue;
                    Bonus(s, id, 1);
                    at++;
                }
            });

            // Ido of the Threshfleet: each one that stands keeps a Call the Threshfleet in its owner's hand.
            short ido = Of("TLC_241"), call = Of("TLC_241t");
            Card("TLC_241").Done();
            D[call].OnCast((s, x) => { if (!s.On(x.target)) return; s.Buff(x.target, 2, 2); s.Key(x.target, DIVINE); });
            Card("TLC_241e").Done();
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    int want = s.CountOf(side, ido), have = 0;
                    bool hidden = false;
                    for (int i = 0; i < q.nh; i++) { if (q.h[i].card == call) have++; hidden |= q.h[i].card == 0; }
                    for (int i = q.nh - 1; i >= 0 && have > want && !hidden; i--) if (q.h[i].card == call)
                    {
                        s.RemoveHand(side, i);
                        s.Join(side);
                        have--;
                        i = Math.Min(i, q.nh);
                    }
                    while (have < want && !hidden && q.nh < Side.HandMax) { s.ToHand(side, call); have++; }
                }
            });
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                int want = s.CountOf(1 - me, ido);
                for (int i = 0; i < want && i < q.nh; i++) { q.h[i].card = call; }
            });

            // Hot Spring Glider.
            short weee = Of("TLC_428e");
            Card("TLC_428").OnPlay((s, x) => s.AddFx(x.side, weee, 0, s.Kindred(x.side, x.card) ? 1 : 0));
            D[weee].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.MINION
                && (D[h.card].Is(MURLOC) || D[h.card].Is(ALL)) ? cost - 1 : cost)
                .On(Ev.PlayMinion, (s, x, e) =>
                {
                    if (e.side != x.side || !D[e.card].Is(MURLOC) && !D[e.card].Is(ALL)) return;
                    if (s.D(x) == 1 && s.On(e.who)) s.Key(e.who, DIVINE);
                    s.EndFx(x);
                }).Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);

            // Creature of the Sacred Cave.
            Card("TLC_430").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                int n = 0;
                short got = 0;
                for (int i = q.turnAt; i < q.nplay; i++)
                {
                    short c = q.play[i];
                    if (c > 0 && D[c].Type == Def.SPELL && D[c].School == HOLY && s.Roll(++n) == 0) got = c;
                }
                if (got != 0) s.CastFor(x.side, got, s.On(x.id) && s.Targets(x.side, D[got]).Has(x.id) ? x.id : 0);
            });

            // Violet Treasuregill.
            Card("TLC_438").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.SPELL
                    && s.Cost(x.side, ref q.d[i], false) <= 2 && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.d[at];
                s.RemoveDeck(x.side, at);
                s.CastFor(x.side, h.card, s.On(x.id) && s.Targets(x.side, D[h.card]).Has(x.id) ? x.id : 0, h);
            });
        }

        /// Runi: the minions in hand wait in the bag until the second turn start of their owner, then come back +5/+5.
        private static void Runi()
        {
            short later = Of("TIME_EVENT_998e1");
            Card("TIME_EVENT_998").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                for (int i = 0; i < q.nh; i++)
                {
                    if (q.h[i].card <= 0 || D[q.h[i].card].Type != Def.MINION) continue;
                    var h = q.h[i];
                    s.RemoveHand(x.side, i);
                    s.Join(x.side);
                    s.Bag(x.side, later, h);
                    i--;
                    n++;
                }
                if (n > 0) s.AddFx(x.side, later, 2, n);
            });
            D[later].Lasts(2, 4).OnExpire((s, x) =>
            {
                var q = s.p[x.side];
                int left = x.n;
                for (int i = 0; i < q.nbag && left > 0; i++)
                {
                    if (q.bagOf[i] != later) continue;
                    var h = s.Unbag(x.side, i);
                    i--;
                    left--;
                    if (h.card > 0) { h.atk += 5; h.hp += 5; }
                    s.ToHand(x.side, h);
                }
            }).Reads(e => SabberStoneCore.Actions.PayloadRules.Entries(e, 121676).Length);
            Card("TIME_EVENT_998e2").Done();
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (c.AppliedEnchantments == null) return;
                foreach (var e in c.AppliedEnchantments)
                {
                    if (e.Card.Id != "TIME_EVENT_998e1") continue;
                    foreach (var p in SabberStoneCore.Actions.PayloadRules.Entries(e, 121676).OrderBy(p => p[(Tag)32305]))
                        if (side.nbag < Side.DeckMax)
                        {
                            side.bagOf[side.nbag] = later;
                            side.bag[side.nbag++] = see
                                ? Bridge.Item((IPlayable)p, c) : new Held { fix = -1, st = Held.NEW };
                        }
                }
            });
        }

        private static bool HoldsMinion(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) return true;
            return false;
        }

        // ---- Silver Hand Recruits ---------------------------------------------------------------------------------------
        private static void Recruits()
        {
            // The auras and Redeemer take tag 3444 == 1, the Savior's Health takes any value of it: both as the engine does.
            var recruit = new bool[N];
            var named = new bool[N];
            for (int i = 1; i < N; i++)
            {
                if (D[i].Id == "CS2_101t") recruit[i] = named[i] = true;
                else if (D[i].Type == Def.MINION && SabberStoneCore.Model.Cards.FromId(D[i].Id) is { } c
                    && c[(Tag)3444] != 0) { named[i] = true; recruit[i] = c[(Tag)3444] == 1; }
            }
            short might = Of("MEND_800e"), resilience = Of("MEND_801e"), emboldened = Of("MEND_803e");

            // MEND_800 and MEND_803 are auras of the player: the board gets them from the aura, a hand or deck card shows no change (Bridge takes it off).
            void Aura(short code, int atk, int hp) => D[code].WithAura((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (recruit[q.b[i].card] && q.b[i].Minion) s.Lend(q.b[i].id, atk, hp);
            });
            Aura(might, 1, 0);
            Aura(emboldened, 1, 1);
            Card("MEND_800").OnDeath((s, x) => { s.AddFx(x.side, might); s.Refresh(); });
            Card("MEND_803").OnPlay((s, x) => { s.AddFx(x.side, emboldened); s.Refresh(); });
            Card("MEND_800e2").Done();
            Card("MEND_803e2").Done();

            // MEND_801 is a lasting +1 Health given once to every Recruit, wherever it is; d2 counts what a Recruit has had.
            short grant = Of("MEND_801e2");
            D[resilience].Keep();
            void Held1(Sim s, ref Held h, int n)
            {
                if (h.card <= 0 || !named[h.card] || h.d2 >= n) return;
                while (h.d2 < n) { h.d2++; h.hp++; h.Gain(grant); }
            }
            void Board1(Sim s, int id, int n)
            {
                if (!s.On(id)) return;
                if (!named[s.M(id).card]) return;
                while (s.On(id) && s.M(id).d2 < n) { s.M(id).d2++; s.Buff(id, 0, 1, 0, grant); }
            }
            Card("MEND_801").On(Ev.Shield, (s, x, e) =>
            {
                if (e.who != x.id || e.n == -1) return;
                s.AddFx(x.side, resilience);
                int n = s.CountFx(x.side, resilience);
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) Held1(s, ref q.h[i], n);
                for (int i = 0; i < q.nd; i++) Held1(s, ref q.d[i], n);
                foreach (int id in s.Mins(x.side)) Board1(s, id, n);
            });
            Card("MEND_801e2").Done();
            Library.Rule(Ev.Summon, (s, x, e) => { if (e.card > 0 && named[e.card]) Board1(s, e.who, s.CountFx(e.side, resilience)); });
            Library.Rule(Ev.HandAdd, (s, x, e) =>
            {
                if (e.card <= 0 || !named[e.card]) return;
                int n = s.CountFx(e.side, resilience);
                if (n == 0) return;
                int i = s.HandSlot(e.side, e.who);
                if (i < 0) return;
                Held1(s, ref s.p[e.side].h[i], n);
            });
            for (int i = 1; i < N; i++) if (named[i] && D[i].Data2 == null)
            {
                D[i].Data2 = e => e is IPlayable p
                    ? p[(Tag)(p.Controller.PlayerId == 1 ? 31287 : 31289)] : 0;
            }
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (!see || c.AppliedEnchantments == null) return;
                int atk = 0, hp = 0;
                foreach (var e in c.AppliedEnchantments)
                {
                    if (e.Card.Id == "MEND_800e") atk++;
                    else if (e.Card.Id == "MEND_803e") { atk++; hp++; }
                }
                if (atk == 0) return;
                for (int i = 0; i < side.nh; i++) if (side.h[i].card > 0 && recruit[side.h[i].card])
                {
                    side.h[i].atk -= (short)atk;
                    side.h[i].hp -= (short)hp;
                }
            });

            Card("MEND_804").OnPlay((s, x) =>
            {
                foreach (int id in s.Mins(x.side))
                {
                    var m = s.M(id);
                    if (recruit[m.card]) s.Buff(id, m.atk + m.tmp, m.hp, TAUNT);
                }
            });
            Card("MEND_804e").Done();

            Card("MEND_900").OnCast((s, x) =>
            {
                for (int i = 0; i < 4 && s.winner < 0; i++) { s.Summon(x.side, CS2_101t); s.Settle(); }
                for (int i = 0; i < 4; i++) s.ToHand(x.side, CS2_101t);
            });
        }

        // ---- neutral minions --------------------------------------------------------------------------------------------
        private static void Neutrals()
        {
            // Primal Sabretooth: a copy of the minion it killed.
            Card("TLC_247").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != x.id || e.other <= 0 || !s.On(e.other)) return;
                var m = s.M(e.other);
                if ((m.fl & DEAD) != 0 || m.hp <= 0) s.ToHand(x.side, m.card);
            });

            // Petrified Ogre.
            var petrified = D[Of("TLC_253")];
            petrified.ActiveAlways = true;
            petrified.On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id) || (s.M(x.id).fl & DORMANT) == 0) return;
                if (s.Roll(2) == 0) s.Awaken(x.id); else { ref Min m = ref s.M(x.id); m.atk += 2; m.hp += 2; m.max += 2; }
            });
            Card("TLC_253e").Done();
            Card("TLC_253e1").Done();
            Card("TLC_253e2").Done();

            // Tortollan Storyteller: the largest set of friendly minions with different types.
            int[] races = { BEAST, DEMON, DRAGON, ELEMENTAL, MECH, MURLOC, PIRATE, TOTEM, QUILBOAR, NAGA, UNDEAD, DRAENEI };
            Card("TLC_254").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                var ids = new int[7];
                var card = new short[7];
                int n = 0;
                for (int i = 0; i < q.nb; i++) if (q.b[i].Minion && D[q.b[i].card].Races != 0)
                {
                    ids[n] = q.b[i].id;
                    card[n++] = q.b[i].card;
                }
                int best = 0, ties = 0, got = 0;
                for (int mask = 1; mask < 1 << n; mask++)
                {
                    int size = Bits.Count((int)mask);
                    if (size < best || !Assignable(card, n, mask, 0, 0, races)) continue;
                    if (size > best) { best = size; ties = 0; }
                    if (s.Roll(++ties) == 0) got = mask;
                }
                for (int i = 0; i < n; i++) if ((got >> i & 1) != 0) s.Buff(ids[i], 1, 1);
            });
            Card("TLC_254e").Done();

            Card("TLC_255").OnPlay((s, x) =>
            {
                int more = s.p[1 - x.side].crystals - s.p[x.side].crystals;
                if (more > 0) s.Ramp(x.side, more, false);
            });
            Card("TLC_256").On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && s.On(x.id)) s.Key(x.id, DIVINE); });
            Card("TLC_427").OnPlay((s, x) => s.ToHand(x.side, Of("WW_001t")));
            Card("WW_001t").OnCast((s, x) => s.Zap(x, x.target, 3));
            Card("TLC_429").OnPlay((s, x) =>
            {
                if (!s.Kindred(x.side, x.card)) return;
                int at = s.Right(x);
                for (int i = 0; i < 2; i++) s.Summon(x.side, Of("TLC_429t"), at + i);
            });
            Card("TLC_454").OnPlay((s, x) =>
            {
                bool kin = s.Kindred(x.side, x.card);
                var l = s.Mins(1 - x.side);
                if (!l.Any) return;
                int best = kin ? -1 : int.MaxValue, n = 0, got = 0;
                foreach (int id in l)
                {
                    int a = s.AtkOf(id);
                    if (kin ? a > best : a < best) { best = a; n = 0; }
                    if (a == best && s.Roll(++n) == 0) got = id;
                }
                s.Destroy(got);
            });

            short tendrils = Of("TLC_465e");
            void Tendrils(Sim s, Ctx x)
            {
                var l = s.Living(s.Mins(x.side, x.id));
                if (!l.Any) return;
                int id = s.Any(l);
                Bonus(s, id, 1);
                s.Buff(id, 0, 0, 0, tendrils);
            }
            Card("TLC_465").OnDeath(Tendrils);
            D[tendrils].OnDeath(Tendrils);

            Card("TLC_468").OnDeath((s, x) =>
            {
                int at = s.Right(x);
                s.Summon(x.side, Of("TLC_468t1"), at);
                s.Summon(x.side, Of("TLC_468t2"), at + 1);
            });
            Card("TLC_605").WithAura((s, x) => { if (s.cur != x.side) s.Lend(x.id, 6); });
            Card("TLC_621").OnDeath((s, x) => s.Mill(x.side, 3));

            // Ravenous Devilsaur.
            Card("TLC_829").OnPlay((s, x) =>
            {
                bool kin = s.Kindred(x.side, x.card);
                if (x.target == 0 || !s.On(x.target)) return;
                int atk = s.AtkOf(x.target), hp = s.HpOf(x.target);
                s.Destroy(x.target);
                if (kin) s.Buff(x.id, atk, Math.Max(0, hp));
            });
            Card("TLC_829te").Done();
            Card("TLC_829te2").Done();

            // Pterrordax Egg: the hatchling takes 1 Health from every other minion.
            Card("TLC_831").OnDeath((s, x) =>
            {
                int got = s.Summon(x.side, Of("TLC_831t"), s.Right(x));
                if (got == 0) return;
                var l = s.Mins(x.side, got);
                foreach (int id in s.Mins(1 - x.side)) l.Add(id);
                foreach (int id in l)
                {
                    if (!s.On(id)) continue;
                    ref Min m = ref s.M(id);
                    if (m.hp <= 0) continue;
                    m.hp--;
                    m.max--;
                    if (m.hp <= 0) m.fl |= DEAD;
                    s.Buff(got, 0, 1);
                }
            });
            Card("TLC_831e").Done();
            Card("TLC_831e2").Done();

            // Cloud Serpent: a copy of another Elemental or Dragon in hand.
            Card("TLC_888").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++)
                {
                    short c = q.h[i].card;
                    if (c > 0 && D[c].Type == Def.MINION && (D[c].Is(ELEMENTAL) || D[c].Is(DRAGON) || D[c].Is(ALL))
                        && s.Roll(++n) == 0) at = i;
                }
                if (at < 0 || q.nh >= Side.HandMax) return;
                var h = q.h[at];
                h.st = (ushort)(h.st & ~(Held.START | Held.PUB) | Held.NEW);
                s.ToHand(x.side, h);
            });
        }

        private static bool Assignable(short[] card, int n, int mask, int i, int used, int[] races)
        {
            while (i < n && (mask >> i & 1) == 0) i++;
            if (i >= n) return true;
            var d = D[card[i]];
            for (int k = 0; k < races.Length; k++) if ((used >> k & 1) == 0 && (d.Is(races[k]) || d.Is(ALL))
                && Assignable(card, n, mask, i + 1, used | 1 << k, races)) return true;
            return false;
        }
    }
}
