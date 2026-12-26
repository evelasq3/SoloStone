namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Shaman and neutral cards.
    internal static class ShamanNeutral
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static Ids AllMinions(Sim s, int side) { var l = s.Mins(side); foreach (int id in s.Mins(1 - side)) l.Add(id); return l; }
        private static void Gain(Sim s, int side, in OfflinePoolFilter filter, short source, int mod = 0)
        {
            short c = s.Random(filter, side, source, PoolDestination.Hand);
            if (c > 0) s.ToHand(side, c, mod);
        }

        private static readonly int Attacks = K.New("friendly attacks this game", K.Game, (g, c) =>
            g.HistoryFacts.Query.FriendlyAttacksReachedCombat(c.Id));

        /// A spell that becomes a minion after `3` spells are cast while it is held; h.d counts them.
        private static void Ripens(string id, string into)
        {
            short to = Of(into);
            Card(id).InHand(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side || x.held.born == s.step) return;
                ref Held h = ref s.H(x.side, x.id);
                if (++h.d >= 3) { h.card = to; h.d = 0; }
            }).Reads(e => e is SabberStoneCore.Model.Entities.IPlayable p && p.Zone?.Type == Zone.HAND
                ? Math.Max(0, 3 - p[Tag.TAG_SCRIPT_DATA_NUM_1]) : 0);
        }

        private static bool SharesRace(Def a, Def b) => a.Type == Def.MINION && b.Type == Def.MINION && a.Races != 0 && b.Races != 0
            && ((a.Races & b.Races) != 0 || a.Is(ALL) || b.Is(ALL));

        private static void Flight(Sim s, Ctx x)
        {
            var q = s.p[x.side];
            short first = 0;
            for (int k = 0; k < 2; k++)
            {
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++)
                {
                    short c = q.d[i].card;
                    if (c > 0 && D[c].Type == Def.MINION && D[c].Races != 0 && (first == 0 || !SharesRace(D[first], D[c]))
                        && s.Roll(++n) == 0)
                        at = i;
                }
                if (at < 0) return;
                first = q.d[at].card;
                int id = s.Take(x.side, at);
                if (id != 0) { ref Held h = ref s.H(x.side, id); h.atk++; h.hp++; }
            }
        }

        internal static void Register()
        {
            Card("CORE_GIL_531").OnPlay((s, x) => Gain(s, x.side,
                new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.SHAMAN, type: CardType.SPELL), x.card));
            Card("CATA_565").OnPlay((s, x) => s.Herald(x));
            // Al'Akir: two minions whose Cost is its Attack, at (1). Its hands are Soldiers' kin: d2 is the tier.
            Card("CATA_153").OnPlay((s, x) =>
            {
                int n = s.On(x.id) ? s.M(x.id).Attack : D[x.card].Atk + x.held.atk;
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: n, maxCost: n), x.side, x.card,
                        PoolDestination.Hand);
                    if (c > 0) { var h = Sim.Fresh(c); h.fix = 1; s.ToHand(x.side, h); }
                }
            });
            foreach (string id in new[] { "CATA_153t", "CATA_153t1" })
            {
                short hand = Of(id);
                D[hand].WithAura((s, x) =>
                {
                    int n = D[hand].Num1 << s.M(x.id).d2;
                    foreach (int o in s.Beside(x.id)) s.Lend(o, n);
                }).Beside().Reads(null, e => e[Tag.TAG_SCRIPT_DATA_NUM_1] >= 4 ? 2 : e[Tag.TAG_SCRIPT_DATA_NUM_1] >= 2 ? 1 : 0);
            }

            Card("CORE_WC_042").On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && D[e.card].Is(ELEMENTAL)) s.Buff(x.id, 1, 0);
            });
            Card("JAIL_802").On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && D[e.card].HasCry && s.On(e.who) && s.M(x.id).order < s.M(e.who).order
                    && s.SideOf(e.who) == x.side)
                    s.Buff(e.who, 1, 1);
            });
            Card("TIME_218").OnCast((s, x) => { s.Zap(x, x.target, 1); s.BuffTurn(Sim.Hero(x.side), 1); });
            Card("CATA_561").OnCast((s, x) => { s.Herald(x); for (int i = 0; i < 2; i++) s.ToHand(x.side, Of("CATA_561t")); });
            Card("CATA_561t").Done();
            Card("CORE_EX1_246").OnCast((s, x) => s.Transform(x.target, Of("hexfrog")));
            Card("hexfrog").Done();
            Card("JAIL_457").OnPlay((s, x) => s.BuffAll(s.Mins(x.side, x.id), 1, 1));
            Card("TIME_215").OnCast((s, x) => { s.ZapAll(x, AllMinions(s, x.side), 1); s.ToHand(x.side, Of("TIME_218")); });
            Card("CORE_EX1_259").OnCast((s, x) => s.ZapAll(x, s.Mins(1 - x.side), 3));
            Card("CORE_BOT_451").OnCast((s, x) =>
            {
                s.Summon(x.side, Of("BOT_102t"));
                s.Summon(x.side, Of("BOT_102t"));
            }).If((s, side) => s.Room(side) > 0);
            Card("BOT_102t").Done();
            Card("TIME_212").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 2);
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Zap(x, s.Any(l), 4);
            });
            Card("CORE_NEW1_020").On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side) s.HurtAll(x, AllMinions(s, x.side), 1); });
            Card("CORE_DMF_067").OnPlay((s, x) =>
            {
                s.Draw(x.side);
                s.Draw(1 - x.side);
            }).OnDeath((s, x) => { s.Draw(s.cur); s.Draw(1 - s.cur); });
            // Cult Neophyte: the tax ends with the opponent's turn.
            Card("CORE_SCH_713").OnPlay((s, x) => s.AddFx(1 - x.side, Of("SCH_713e")));
            Card("SCH_713e").WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.SPELL
                ? cost + 1 : cost).On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });
            Card("CATA_556").OnPlay((s, x) => Gain(s, x.side,
                OfflinePoolFilter.Random(type: CardType.MINION, maxCost: 3, race: SabberStoneCore.Enums.Race.DRAGON), x.card));
            Card("EDR_852").OnPlay((s, x) => s.Imbue(x.side));
            Card("EDR_492").OnPlay((s, x) => { for (int i = 0; i < 3; i++) s.Summon(x.side, Of("EDR_492t"), s.Right(x) + i); });
            Card("EDR_492t").Done();
            Card("CORE_ULD_191").OnPlay((s, x) => { if (x.target != 0) s.Buff(x.target, 0, 2); });
            Card("CORE_UNG_809").OnPlay((s, x) => s.ToHand(x.side, Of("UNG_809t1")));
            Card("UNG_809t1").Done();
            Card("CORE_SW_072").OnPlay((s, x) => s.BreakWeapon(1 - x.side));
            Card("EDR_889").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = new Ids();
                foreach (int id in s.Mins(x.side, x.id)) if (s.Alive(id) && D[s.M(id).card].Is(DRAGON)) l.Add(id);
                if (l.Any) s.Buff(s.Any(l), 1, 1);
            });
            Card("END_033").WithCost((Sim s, int side, ref Held h) =>
            {
                var q = s.p[side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].id != h.id && q.h[i].card > 0 && D[q.h[i].card].Is(DRAGON)) return -3;
                return 0;
            });

            // Muradin takes the High King's Hammer in hand: its bonus is remembered for the way back.
            short hammer = Of("TIME_209t");
            Card("TIME_209").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                Held h = default;
                bool found = false;
                for (int i = 0; i < q.nd && !found; i++) if (q.d[i].card == hammer) { h = q.d[i]; found = true; s.RemoveDeck(x.side, i); }
                for (int i = 0; i < q.nh && !found; i++) if (q.h[i].card == hammer) { h = q.h[i]; found = true; s.RemoveHand(x.side, i); }
                int atk, dur;
                if (found) { atk = D[hammer].Atk + h.atk; dur = D[hammer].Hp + h.hp; }
                else if (q.wCard == hammer) { atk = q.wAtk; dur = q.wDur; h.d = q.wd; q.wCard = 0; s.Refresh(); }
                else return;
                s.Buff(x.id, atk, dur, WINDFURY);
                if (s.On(x.id)) s.M(x.id).d = atk - D[hammer].Atk + 1;
            }).OnDeath((s, x) => { if (x.n > 0) { var h = Sim.Fresh(hammer); h.d = x.n - 1; h.atk = (short)h.d; s.ToHand(x.side, h); } })
                .Reads(e =>
                {
                    var l = SabberStoneCore.Actions.PayloadRules.Entries(e, 119647);
                    return l.Length > 0
                        ? l[0][Tag.ATK] - D[hammer].Atk + 1 : 0;
                });
            Card("TIME_209e").Done();
            Card("TIME_209t").OnDeath((s, x) => { var h = Sim.Fresh(hammer); h.d = x.n + 2; h.atk = (short)h.d; s.IntoDeck(x.side, h); })
                .Reads(Bonus);
            short avatar = Of("TIME_209t2e");
            Card("TIME_209t2").OnCast((s, x) =>
            {
                s.BuffTurn(x.target, 2);
                if (x.target < 0) s.AddFx(-1 - x.target, avatar); else s.Buff(x.target, 0, 0, 0, avatar);
            });
            D[avatar].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who == (x.host == Host.Fx ? Sim.Hero(x.side) : x.id)) s.HurtAll(x,
                    s.Foes(x.side), 2);
            })
                .On(Ev.TurnEnd, (s, x, e) => { if (x.host == Host.Fx) s.EndFx(x); else if (s.On(x.id)) s.M(x.id).Drop(avatar); });

            Library.Rule(Ev.AfterAttack, (s, x, e) => s.p[e.side].k[Attacks]++);
            Card("CATA_568").WithCost((Sim s, int side, ref Held h) => -s.p[side].k[Attacks]).OnCast((s, x) => s.Draw(x.side, 2));

            Card("TLC_482").OnPlay((s, x) =>
            {
                short cinder = Of("TLC_249");
                bool kin = s.Kindred(x.side, x.card);
                for (int i = 0; i < 2; i++) s.Summon(x.side, cinder);
                if (!kin) return;
                var l = new Ids();
                foreach (int id in s.Mins(x.side)) if (s.M(id).card == cinder) l.Add(id);
                foreach (int id in l) if (s.Alive(id)) s.TriggerRattle(id);
            });

            Card("CORE_GIL_836").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.BATTLECRY), x.side, x.card)))
                .OnPick((s, x, i) => s.Take(x, i, -1));
            Card("CAP_407").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 5), x.side, x.card)))
                .OnPick((s, x, i) => { var h = Sim.Fresh(s.pick[i]); h.st |= Held.CANPREPARE; s.ToHand(x.side, h); });

            // Low Security Wing: its minion is locked (the LOCKED mark) until another card is played.
            short locked = Of("JAIL_987e");
            Card("JAIL_987").OnUse((s, x) =>
            {
                short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.SHAMAN,
                    type: CardType.MINION), x.side, x.card, PoolDestination.Hand);
                if (c == 0) return;
                var h = Sim.Fresh(c);
                h.st |= Held.LOCKED;
                h.Gain(locked);
                s.ToHand(x.side, h);
            });
            D[locked].Keep();
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                var q = s.p[e.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].With(locked))
                {
                    ref Held h = ref q.h[i];
                    h.st &= unchecked((ushort)~Held.LOCKED);
                    if (h.e0.code == locked) { h.e0 = h.e1; h.e1 = h.e2; h.e2 = default; } else if (h.e1.code == locked)
                    {
                        h.e1 = h.e2;
                        h.e2 = default;
                    }
                    else h.e2 = default;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nh; i++)
                    if (side.h[i].With(locked)) side.h[i].st |= Held.LOCKED;
            });

            Card("DINO_406").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 4);
                s.Settle();
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nb; i++) if (q.b[i].Minion
                    && D[q.b[i].card].Is(ELEMENTAL)) l.Add(q.b[i].id);
                s.BuffAll(l, 1, 1);
            });

            Card("JAIL_801").OnCast((s, x) => s.Zap(x, x.target, 4));
            Ripens("JAIL_801", "JAIL_801t");
            Card("JAIL_801t").OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 4); });
            Card("JAIL_803").OnCast((s, x) => { s.Freeze(x.target); s.Draw(x.side, 2); });
            Ripens("JAIL_803", "JAIL_803t");
            Card("JAIL_803t").OnPlay((s, x) => { if (x.target != 0) s.Freeze(x.target); s.Draw(x.side, 2); });
            Card("JAIL_805").OnCast((s, x) => s.ZapAll(x, s.Mins(1 - x.side), 2));
            Ripens("JAIL_805", "JAIL_805t");
            Card("JAIL_805t").OnPlay((s, x) => s.HurtAll(x, s.Mins(1 - x.side), 2));

            // Ascendance: one Cost higher; the original comes back when the new one dies (d: which).
            short ascended = Of("CATA_567e");
            Card("CATA_567").OnCast((s, x) =>
            {
                foreach (int id in s.Mins(x.side))
                {
                    if (!s.Alive(id)) continue;
                    short old = s.M(id).card;
                    int cost = D[old].Cost;
                    if (cost < 10) cost++;
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost), x.side, x.card,
                        PoolDestination.Transform);
                    if (c == 0) continue;
                    s.Transform(id, c);
                    s.Buff(id, 0, 0, 0, ascended, old);
                }
            });
            D[ascended].OnDeath((s, x) => { if (x.n > 0) s.Summon(x.side, (short)x.n, s.Right(x)); })
                .Reads(e => Db.Of(Cards.FromAssetId(e[Tag.TAG_SCRIPT_DATA_NUM_1])));

            Card("JAIL_806").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool spells = false;
                for (int i = 0; i < q.nd; i++) spells |= q.d[i].Is(Held.START) && q.d[i].card > 0 && D[q.d[i].card].Type == Def.SPELL;
                for (int i = 0; i < q.nh; i++) spells |= q.h[i].Is(Held.START) && q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL;
                for (int i = 0; i < q.nseen; i++) spells |= D[q.seen[i]].Type == Def.SPELL;
                Gain(s, x.side, OfflinePoolFilter.Random(type: CardType.SPELL, minCost: 5), x.card, spells ? 0 : -5);
            });

            Card("TLC_222").OnCast(Flight);
            Card("TLC_222e").Done();

            // Tiny Pal: the weapon becomes the chosen ammunition, and asks again after each attack.
            short[] ammo = { Of("JAIL_458t1"), Of("JAIL_458t2"), Of("JAIL_458t3"), Of("JAIL_458t4") };
            Picked load = (s, x, i) => { if (s.p[x.side].wCard > 0 && s.p[x.side].wId == x.id) s.p[x.side].wCard = s.pick[i]; };
            // The weapon is not in the hero's hand until the first choice is made.
            Card("JAIL_458").OnPlay((s, x) => { s.p[x.side].wCard = 0; s.Refresh(); s.Ask(x, 0, ammo); })
                .OnPick((s, x, i) => { s.p[x.side].wCard = s.pick[i]; s.Refresh(); });
            for (int f = 0; f < 4; f++)
            {
                int form = f;
                short me = ammo[f];
                D[me].On(Ev.AfterAttack, (s, x, e) =>
                {
                    if (e.who != Sim.Hero(x.side)) return;
                    switch (form)
                    {
                        case 0:
                        {
                            var l = s.Living(s.Foes(x.side));
                            l.Remove(e.other);
                            for (int k = 0; k < 2 && l.Any; k++) { int t = s.Any(l); s.Freeze(t); l.Remove(t); }
                            break;
                        }
                        case 1: s.HurtAll(x, s.Foes(x.side), 1); break;
                        case 2:
                        {
                            short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 3, maxCost: 3), x.side, me);
                            if (c > 0) s.Summon(x.side, c, keys: TAUNT);
                            break;
                        }
                        case 3: Gain(s, x.side, OfflinePoolFilter.Random(type: CardType.MINION, keyword: Tag.BATTLECRY), me, -2); break;
                    }
                    s.Settle();
                    var q = s.p[x.side];
                    if (s.winner >= 0 || q.wId != x.id || q.wCard <= 0 || q.wDur <= 0) return;
                    var next = new short[3];
                    int n = 0;
                    foreach (short a in ammo) if (a != me) next[n++] = a;
                    x.auto = false;
                    s.Ask(x, 0, next);
                }).OnPick(load);
            }

            // Disguised Detective: the player who gets it pays the Overload.
            Library.Rule(Ev.TurnStart, (s, x, e) => { if (s.p[e.side].mana < 0) s.p[e.side].mana = 0; });
            Card("JAIL_452").OnPlay((s, x) =>
            {
                if (x.side == s.cur) { s.Overload(x.side, 1); return; }
                var me = s.p[s.cur];
                me.owed--;
                me.k[K.Overloads]--;
                s.Overload(x.side, 2);
            });

            short egg = Of("CATA_210");
            Card("JAIL_850").On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || !s.Alive(e.who) || s.SideOf(e.who) != x.side) return;
                s.Buff(e.who, 3, 3);
                s.Sleep(e.who, 1);
                if (!s.On(e.who)) return;
                ref Min m = ref s.M(e.who);
                m.Gain(Of("JAIL_850e"));
                if (m.card == egg) m.sleep = (byte)(D[egg].Num1 + m.d);        // the engine shows the Egg's own number as the turns left
            });
            // Its one turn is counted by the enchantment, not by the minion.
            short slammer = Of("JAIL_850e");
            Card("JAIL_850e2").Done();
            D[slammer].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || !s.On(x.id)) return;
                s.M(x.id).Drop(slammer);
                s.Awaken(x.id);
                if (s.M(x.id).card == egg) { s.M(x.id).d++; s.M(x.id).d2++; }
            });
            D[slammer].ActiveAlways = true;
            More();
        }

        private static readonly string[] Ysera = { "EX1_572", "VAN_EX1_572", "CORE_VAN_EX1_572", "CS3_033", "LEG_CS3_033", "DRG_320",
            "EDR_000", "Story_07_Ysera" };
        private static readonly int[] Classes = { DEATHKNIGHT, DRUID, HUNTER, MAGE, PALADIN, PRIEST, ROGUE, SHAMAN, WARLOCK, WARRIOR,
            DEMONHUNTER };
        private static bool Fire(short card) => card > 0 && D[card].Type == Def.SPELL && D[card].School == FIRE;

        private static void More()
        {
            // Mountain Map: playing the card found the same turn offers the two left over.
            short watch = Of("TLC_464e");
            Card("TLC_464").OnCast((s, x) =>
            {
                int played = 0;
                var q = s.p[x.side];
                for (int i = 0; i < q.nplay; i++)
                    if (D[q.play[i]].Type == Def.MINION) { if (D[q.play[i]].Is(ALL)) return; played |= D[q.play[i]].Races; }
                var pool = s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION), x.side, x.card);
                int types = 0;
                foreach (int race in new[] { BEAST, DEMON, DRAGON, ELEMENTAL, MECH, MURLOC, PIRATE, TOTEM, UNDEAD, NAGA,
                    QUILBOAR, DRAENEI }) types |= 1 << Def.RaceBit(race);
                types &= ~played;
                if (types == 0) return;
                int n = 0;
                foreach (short c in pool) if ((D[c].Races & types) != 0 || D[c].Is(ALL)) n++;
                var fit = new short[n];
                n = 0;
                foreach (short c in pool) if ((D[c].Races & types) != 0 || D[c].Is(ALL)) fit[n++] = c;
                s.Discover(x, fit);
            }).OnPick((s, x, i) =>
            {
                int id = s.Take(x, i);
                if (id == 0) return;
                int a = 0, b = 0;
                for (int k = 0; k < 3; k++) if (k != i) { if (a == 0) a = s.pick[k]; else b = s.pick[k]; }
                int selected = s.pick[i];
                if (a != 0) s.AddFx(x.side, watch, d: selected | a << 16, d2: b);
            });
            D[watch].On(Ev.AfterPlay, (s, x, e) =>
            {
                int both = s.D(x);
                if (e.side != x.side || e.card != (short)both) return;
                int other = 0;
                var q = s.p[x.side];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id) other = q.fx[i].d2;
                s.EndFx(x);
                x.auto = false;
                if (other != 0) s.Ask(x, 0, (short)(both >> 16), (short)other);
                    else s.Ask(x, 0, (short)(both >> 16));
            }).OnPick((s, x, i) => s.Take(x, i)).ThisTurn()
                .Reads(e =>
                {
                    int selected = Db.Of(Cards.FromAssetId(e[(Tag)32403]));
                    return selected | Offered(e, (Tag)32406) << 16;
                }, e => Offered(e, (Tag)32407));

            Card("TIME_013").On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side) return;
                x.auto = false;
                s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 4, scope: PoolScope.Past), x.side,
                    x.card));
            });

            // Shadowed Informant: h.d is the class it shows (0: its holder's).
            Card("CATA_614").InHand(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                ref Held h = ref s.H(x.side, x.id);
                int now = h.d != 0 ? h.d : s.p[x.side].cls, n = 0,
                    next = 0;
                foreach (int c in Classes) if (c != now && s.Roll(++n) == 0) next = c;
                h.d = next;
            }).Reads(e => InHand(e) ? e[Tag.TAG_SCRIPT_DATA_NUM_1] : 0)
                .OnPlay((s, x) =>
                {
                    int c = x.held.d != 0 ? x.held.d : s.p[x.side].cls;
                    s.Discover(x, s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: (CardClass)c,
                        type: CardType.SPELL),
                        x.side, x.card));
                });

            Card("TIME_213").InHand(Ev.Cast, (s, x, e) => { if (e.side == x.side && D[e.card].School == NATURE) s.D(x) = 1; })
                .Reads(e => InHand(e) ? e[Tag.TAG_SCRIPT_DATA_NUM_1] : 0)
                .OnPlay((s, x) => { if (x.held.d == 0) return; s.Buff(x.id, 1, 1); s.Draw(x.side); });

            // Flux Revenant: friendly Nature damage becomes +2/+1.
            Sim.BeforeAny = true;
            Card("TIME_214").On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.who != x.id || s.cur != x.side || s.amount <= 0 || e.srcCard <= 0 || D[e.srcCard].Type != Def.SPELL
                    || D[e.srcCard].School != NATURE) return;
                s.amount = 0;
                s.Buff(x.id, 2, 1);
            });

            Card("TIME_003").OnPlay((s, x) =>
            {
                int id = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                if (id != 0) { ref Held h = ref s.H(x.side, id); h.atk += 2; h.hp += 2; }
            });

            short sister = Of("DREAM_01");
            // Shaladrassil: h.d is set once a dearer card was paid for while it was held.
            Card("EDR_846").InHand(Ev.PlayCard, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id) return;
                ref Held h = ref s.H(x.side, x.id);
                if (e.n > s.Cost(x.side, ref h)) h.d = 1;
            })
                .Reads(e => InHand(e) ? e[(Tag)31266] : 0)
                .OnCast((s, x) =>
                {
                    var l = new short[5];
                    string[] ids = x.held.d != 0
                        ? new[] { "EDR_846t3", "EDR_846t4", "EDR_846t5", "EDR_846t2", "EDR_846t1" }
                        : new[] { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };
                    for (int i = 0; i < 5; i++) l[i] = Of(ids[i]);
                    for (int i = 4; i > 0; i--) { int j = s.Roll(i + 1); (l[i], l[j]) = (l[j], l[i]); }
                    foreach (short c in l) s.ToHand(x.side, c, c == sister ? -1 : 0);       // the engine hands this Sister out at (2)
                });
            Card("DREAM_01").Done();
            Card("DREAM_03").Done();
            Card("EDR_846t5").Done();
            short[] yseras = new short[Ysera.Length];
            for (int i = 0; i < yseras.Length; i++) yseras[i] = Of(Ysera[i]);
            Card("DREAM_02").OnCast((s, x) =>
            {
                var l = new Ids();
                foreach (int id in AllMinions(s, x.side)) if (Array.IndexOf(yseras, s.M(id).card) < 0) l.Add(id);
                l.Add(Sim.Hero(x.side));
                l.Add(Sim.Hero(1 - x.side));
                s.ZapAll(x, l, 5);
            });
            Card("DREAM_04").OnCast((s, x) => s.Bounce(x.target));
            short nightmare = Of("DREAM_05e");
            Card("DREAM_05").OnCast((s, x) => s.Buff(x.target, 5, 5, 0, nightmare, x.side));
            D[nightmare].On(Ev.TurnStart, (s, x, e) => { if (e.side == s.D(x)) s.Destroy(x.id); })
                .Reads(e => e is SabberStoneCore.Model.Entities.Enchantment n ? n.Controller.PlayerId - 1 : 0);
            Card("EDR_846t1").OnCast((s, x) => { s.Buff(x.target, 5, 5); if (s.On(x.target)) s.M(x.target).tfl |= IMMUNE; });
            Card("EDR_846t2").OnCast((s, x) =>
            {
                if (s.On(x.target)) s.ShuffleMinion(x.target, s.SideOf(x.target),
                    Sim.Fresh(s.M(x.target).card), x.side);
            });
            Card("EDR_846t3").WithAura((s, x) => s.Lend(Sim.Hero(x.side), 0, 0, ELUSIVE));
            Card("EDR_846t4").OnCast((s, x) =>
            {
                foreach (int id in s.Mins(1 - x.side)) if (Array.IndexOf(yseras, s.M(id).card) >= 0) s.Destroy(id);
                s.Settle();
                s.ZapAll(x, s.Living(s.Foes(x.side)), 5);
            });

            // Fyrakk: Fire spells worth 15, at enemies where they can be.
            short fyrakk = Of("FIR_959");
            Card("FIR_959").On(Ev.Shield, (s, x, e) => { if (e.n == -1 && e.who == x.id && Fire(e.srcCard)) s.amount = 0; })
                .OnPlay((s, x) =>
                {
                    int left = 15;
                    while (left > 0 && s.winner < 0)
                    {
                        var pool = s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 2, maxCost: 15).WithMaxCost(left),
                            x.side, fyrakk, PoolDestination.Other);
                        bool any = false;
                        foreach (short c in pool) any |= D[c].Cost > 0;
                        if (!any) break;
                        short got = s.Random(pool);
                        left -= D[got].Cost;
                        var d = D[got];
                        int target = 0;
                        if ((d.Aim & (Def.Mine | Def.Foe)) != 0)
                        {
                            var all = s.Targets(x.side, d);
                            var foes = new Ids();
                            foreach (int id in all) if (s.SideOf(id) != x.side) foes.Add(id);
                            target = s.Any(foes.Any ? foes : all);
                        }
                        s.CastFor(x.side, got, target);
                        s.Settle();
                    }
                });

            // The Egg counts its owner's turns: d, d2 are what the Whelp has gained.
            Card("CATA_210").On(Ev.TurnStart, (s, x, e) => { if (e.side != x.side) return; ref Min m = ref s.M(x.id); m.d++; m.d2++; })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] - 2, e => e[Tag.TAG_SCRIPT_DATA_NUM_2] - 1)
                .OnDeath((s, x) => s.Summon(x.side, Of("CATA_210t"), s.Right(x), D[Of("CATA_210t")].Atk + x.n, D[Of("CATA_210t")].Hp
                + x.m));
            Card("CATA_210t").Done();

            short[] adapt = { Of("UNG_999t3"), Of("UNG_999t8"), Of("UNG_999t2") };
            foreach (short option in adapt) D[option].Done();
            short spores = Of("UNG_999t2e");
            Card("TLC_245").OnPlay((s, x) => s.Ask(x, 0, adapt)).OnPick((s, x, i) =>
            {
                if (!s.On(x.id)) return;
                if (s.pick[i] == adapt[0]) s.Buff(x.id, 3, 0); else if (s.pick[i] == adapt[1]) s.Key(x.id, DIVINE);
                    else s.Buff(x.id, 0, 0, 0, spores);
            });
            D[spores].OnDeath((s, x) => { for (int i = 0; i < 2; i++) s.Summon(x.side, Of("UNG_999t2t1"), s.Right(x) + i); });
            Card("UNG_999t2t1").Done();

            short memory = Of("TLC_603e");
            Card("TLC_603").OnPlay((s, x) =>
            {
                int id = s.DrawOne(x.side);
                if (id != 0 && s.HandSlot(x.side, id) >= 0) s.Buff(x.id, 0, 0, 0, memory, id);
            });
            D[memory].OnDeath((s, x) => { int i = s.HandSlot(x.side, x.n); if (i >= 0) s.Discard(x.side, i); })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);

            // Briarspawn Drake: what its attack has over goes to the hero (d marks that attack).
            short drake = Of("EDR_453");
            Card("EDR_453").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (!l.Any || !s.Alive(x.id)) return;
                int target = s.Any(l);
                s.M(x.id).d = 1;
                s.Fight(x.id, target, false);
                if (s.On(x.id)) s.M(x.id).d = 0;
            });
            Library.Cleave += (s, c, target, hit) =>
            {
                if (c.card == drake && target > 0 && s.On(c.id) && s.M(c.id).d == 1 && s.On(target)
                    && s.M(target).hp < 0) s.Splash(c, Sim.Hero(1 - c.side), -s.M(target).hp);
            };

            short bones = Of("TLC_829t");
            Card("TLC_252").OnPlay((s, x) =>
            {
                if (!s.On(x.target)) return;
                var h = Sim.Fresh(bones);
                h.d = s.M(x.target).Attack;
                h.d2 = s.M(x.target).hp;
                s.Destroy(x.target);
                s.ToHand(x.side, h);
            });
            Card("TLC_829t").Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1], e => e[Tag.TAG_SCRIPT_DATA_NUM_2])
                .OnCast((s, x) => s.Buff(x.target, x.held.d, x.held.d2));

            // The Bulb: h.d is how often it has grown.
            short bulb = Of("MEND_100t");
            Card("MEND_100").OnPlay((s, x) => s.ToHand(x.side, bulb));
            Card("MEND_100t").InHand(Ev.TurnStart, (s, x, e) => { if (e.side == x.side && s.D(x) < 9) s.D(x)++; })
                .Reads(e => Math.Max(0, e[Tag.TAG_SCRIPT_DATA_NUM_1] - 1))
                .OnCast((s, x) =>
                {
                    int cost = 1 + x.held.d;
                    for (int i = 0; i < 3 && s.winner < 0; i++)
                    {
                        short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: cost, maxCost: cost), x.side, bulb,
                            PoolDestination.Other);
                        if (c > 0) s.CastFor(x.side, c);
                    }
                });

            short illusion = Of("EDR_260t");
            Card("EDR_260").OnDeath((s, x) => s.IntoDeck(x.side, illusion, 2));
            Card("EDR_260t").OnDrawn((s, x) =>
            {
                int at = s.HandSlot(x.side, x.id);
                if (at >= 0 && s.Room(x.side) > 0)
                {
                    var h = s.p[x.side].h[at];
                    s.RemoveHand(x.side, at);
                    s.Put(x.side, s.Body(illusion, h));
                }
                s.Draw(x.side);
            });

            // Impfernal: its Deathrattle also runs when it is overdrawn or discarded.
            short imp = Of("JAIL_398");
            Do burst = (s, x) =>
            {
                var l = new Ids();
                foreach (int id in AllMinions(s, x.side)) if (id != x.id) l.Add(id);
                l.Add(Sim.Hero(x.side));
                l.Add(Sim.Hero(1 - x.side));
                s.HurtAll(x, l, 3);
            };
            Card("JAIL_398").OnDeath(burst);
            Library.Overdraw.Add((s, side, h) =>
            {
                if (h.card == imp)
                {
                    burst(s, new Ctx { side = side, card = imp, auto = true });
                    s.Settle();
                }
                return false;
            });
            Library.Rule(Ev.Discard, (s, x, e) => { if (e.card == imp) burst(s, new Ctx { side = e.side, card = imp, auto = true }); });
        }
        private static bool InHand(SabberStoneCore.Model.Entities.IEntity e) => e is SabberStoneCore.Model.Entities.IPlayable p
            && p.Zone?.Type == Zone.HAND;
        private static int Offered(SabberStoneCore.Model.Entities.IEntity e, Tag tag) => e[tag] > 0
            && e.Game.IdEntityDic.TryGetValue(e[tag], out var card) ? Db.Of(card.Card) : 0;
        private static int Bonus(SabberStoneCore.Model.Entities.IEntity e)
        {
            var l = SabberStoneCore.Actions.PayloadRules.Entries(e,
                119647);
            return l.Length > 0 ? l[0][(Tag)32305] : 0;
        }
    }
}
