namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Hunter and Demon Hunter cards of the meta.
    internal static class HunterDh
    {
        // Animal Companions: the tier and the three Beasts that replace Misha, Leokk and Huffer; extra summons (Talya).
        private static readonly int PetCost = K.New("companion cost", K.Game, (g, c) => c[(Tag)31070]);
        private static readonly int Pet0 = K.New("companion 1", K.Game, (g, c) => Pet(c, 31071));
        private static readonly int Pet1 = K.New("companion 2", K.Game, (g, c) => Pet(c, 31072));
        private static readonly int Pet2 = K.New("companion 3", K.Game, (g, c) => Pet(c, 31073));
        private static readonly int PetExtra = K.New("extra companions", K.Game, (g, c) => c[(Tag)31074]);
        private static readonly int Souls = K.New("void souls", K.Game, (g, c) => g.HistoryFacts.Query.Casts()
            .Count(q => q.ControllerId == c.Id && q.DefinitionKnown && q.DbfId == Cards.FromId("JAIL_732").AssetId
            && q.Outcome == HistoryCastOutcome.Completed));
        private static readonly int Centred = K.New("centred shot", K.Turn, null);
        private static readonly int KinNow = K.New("minion types this turn", K.Game, (g, c) => Types(g, c, false));
        private static readonly int KinLast = K.New("minion types last turn", K.Game, (g, c) => Types(g, c, true));
        private static int Pet(SabberStoneCore.Model.Entities.Controller c, int tag) => c[(Tag)tag] > 0
            ? Db.Of(Cards.FromAssetId(c[(Tag)tag])) : 0;

        private static short[] seeds, pets;

        internal static void Register()
        {
            Demons();
            Hunter();
            Companions();
        }

        private static void Demons()
        {
            // Gorishi Stingers.
            D[TLC_902].OnCast((s, x) => { s.ToHand(x.side, TLC_630t); s.ToHand(x.side, TLC_630t); });
            D[TLC_630t].OnCast((s, x) => { if (x.target != 0) s.Zap(x, x.target, 2); s.Summon(x.side, TLC_903t); });
            D[TLC_903t].Done();
            D[TLC_630].On(Ev.Damage, (s, x, e) => { if (e.who == x.id) s.ToHand(x.side, TLC_630t); });
            D[TLC_833].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Summon(x.side, TLC_903t); });

            D[CATA_526].OnCast((s, x) =>
            {
                var l = s.AllMinions(x.side);
                s.ZapAll(x, l, 1);
                int n = 0;
                foreach (int id in l) if (s.On(id) && !s.Alive(id)) n++;
                s.Settle();
                s.Draw(x.side, n);
            });

            // Outcast Discover; the next Outcast card is cheaper.
            D[CORE_YOP_001].OnCast((s, x) =>
            {
                if (!s.Discover(x, s.Pool(OfflinePoolFilter.Discover(keyword: Tag.OUTCAST), x.side, x.card))) s.AddFx(x.side, YOP_001e);
            })
                .OnPick((s, x, i) => { s.Take(x, i); s.AddFx(x.side, YOP_001e); });
            // Eye Beam's own "costs (1)" wins
            D[YOP_001e].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Outcast
                && !(h.card == CORE_BT_801 && s.Edge(side, h)) ? cost - 1 : cost)
                .On(Ev.PlayCard, (s, x, e) => { if (e.side == x.side && D[e.card].Outcast) s.EndFx(x); });

            // Dreadseeds sleep.
            seeds = new[] { Of("EDR_840t"), Of("EDR_840t1"), Of("EDR_840t2") };
            D[seeds[0]].OnWake((s, x) => s.BuffTurn(Sim.Hero(x.side), 3));
            D[seeds[1]].Done();
            D[seeds[2]].Done();
            D[EDR_840].OnCast((s, x) => { s.Draw(x.side); Seed(s, x.side); });
            D[EDR_820].Done();
            D[EDR_820a].OnCast((s, x) => { Seed(s, x.side); Seed(s, x.side); });
            D[EDR_820b].OnCast((s, x) => s.ZapAll(x, s.AllMinions(x.side), 2));

            D[JAIL_380].OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && !h.Is(Held.START)));

            D[JAIL_892].OnCast((s, x) =>
            {
                for (int i = x.outcast ? 2 : 1; i > 0; i--)
                {
                    if (x.target != 0) s.Zap(x, x.target, 2);
                    short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DEMONHUNTER,
                        type: CardType.SPELL), x.side, x.card, PoolDestination.Deck);
                    if (c > 0) s.IntoDeck(x.side, c);
                }
            });

            // Void Souls: each one cast makes the next bigger.
            D[JAIL_732].OnCast((s, x) =>
            {
                // Counted here: a countered one never happened.
                int n = Math.Min(10, 1 + s.p[x.side].k[Souls]);
                s.p[x.side].k[Souls]++;
                if (s.Room(x.side) == 0) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON, minCost: n,
                    maxCost: n), x.side, x.card);
                if (c > 0) s.Summon(x.side, c);
            });
            D[JAIL_891].OnCast((s, x) => { s.Zap(x, x.target, 3); if (!s.Alive(x.target)) s.ToHand(x.side, JAIL_732); });
            D[JAIL_730].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.ToHand(x.side, JAIL_732); });
            D[JAIL_733].OnDeath((s, x) => s.ToHand(x.side, JAIL_732));

            // Nespirah: a location that reopens after a Fel spell.
            // The target is for using it, not for playing it: asked only while one stands ready.
            D[CATA_527].OnUse((s, x) => s.Hurt(x, x.target, 1))
                .On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && D[e.card].School == FEL && s.On(x.id)) s.M(x.id).atkN = 0; })
                .OnDeath((s, x) => s.Summon(x.side, CATA_527t2, s.Right(x)));
            D[CATA_527t2].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side || D[e.card].School != FEL) return;
                short c = s.Random(s.Pool(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.NAGA), x.side,
                    x.card), d => d.Limbs == null);
                if (c > 0) { var h = Sim.Fresh(c); h.fix = 1; s.ToHand(x.side, h); }
            });

            // Horn of Feasting.
            D[DINO_136].OnCast((s, x) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    int id = s.Summon(x.side, DINO_136t);
                    if (id != 0 && x.outcast) s.BuffTurn(id, 0, ATTACKIMMUNE);
                }
            });
            D[DINO_136t].Done();

            D[CATA_530].OnCast((s, x) => { s.Herald(x); s.BuffTurn(Sim.Hero(x.side), 0, LIFESTEAL); });
            // The core's combat takes no keywords from the hero itself: lifesteal on the hero is paid here, as the hit lands.
            Library.Rule(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.src >= 0 || e.srcCard > 0 && D[e.srcCard].Type != Def.WEAPON) return;
                int side = -1 - e.src;
                var q = s.p[side];
                if (e.side == side || ((q.fl | q.tfl | q.afl) & LIFESTEAL) == 0 || e.srcCard > 0 && ((q.wFl | q.wtFl) & LIFESTEAL) != 0)
                    return;
                int was = s.amount;
                s.Mend(new Ctx { side = side, id = e.src, host = Host.Hero, auto = true }, e.src, was);
                s.amount = was;
            });
            // "Immune while attacking" for a turn is not among the keywords the bridge reads.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nb; i++)
                    if (g.IdEntityDic.TryGetValue(side.b[i].id, out var m) && m[Tag.IMMUNE_WHILE_ATTACKING] > 0)
                        side.b[i].tfl |= ATTACKIMMUNE;
            });
            D[CORE_BT_491].OnCast((s, x) => { s.Draw(x.side); if (x.outcast) s.Draw(x.side); });
            D[CATA_525].OnPlay((s, x) => s.Herald(x));

            // Resurrect and copy.
            D[EDR_891].OnDeath((s, x) => Raise(s, x, d => d.Cost <= 4));
            D[EDR_892].OnDeath((s, x) => Raise(s, x, d => d.Cost >= 5 && d.id != EDR_892));

            // Azshara: her tentacles give Attack as they arrive.
            D[CATA_151].WithAura((s, x) => s.Lend(Sim.Hero(x.side), 0, 0, WINDFURY));
            // (The engine's enchantment task also wipes the tentacle's recorded tier.)
            foreach (short t in new[] { CATA_151t, CATA_151t1 }) D[t].OnEnter((s, x) =>
            {
                s.BuffTurn(Sim.Hero(x.side), D[x.card].Num1 << s.M(x.id).d2);
                s.M(x.id).d2 = 0;
            });

            // Hive Map: play the pick this turn and also take one of the others. d: the other two, d2: the pick.
            D[TLC_900].OnCast((s, x) =>
            {
                var pool = s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 7), x.side, x.card);
                x.n = Math.Min(3, pool.Length);
                s.Discover(x, pool);
            }).OnPick((s, x, i) =>
            {
                short chosen = s.pick[i];
                int others = 0;
                for (int k = 0; k < x.n; k++) if (k != i) others = others << 16 | (ushort)s.pick[k];
                bool room = s.p[x.side].nh < Side.HandMax;
                s.Take(x, i);
                if (room && others != 0) s.AddFx(x.side, TLC_900e, d: Order(others), d2: chosen);
            });
            D[TLC_900e].ThisTurn().On(Ev.AfterPlay, (s, x, e) =>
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
                .Reads(e => Order(Named(e, e[Tag.TAG_SCRIPT_DATA_NUM_2]) << 16 | Named(e, e[Tag.TAG_SCRIPT_DATA_ENT_1])), e =>
                Named(e, e[Tag.TAG_SCRIPT_DATA_NUM_1]));

            D[TIME_449].OnCast((s, x) =>
            {
                s.BuffTurn(Sim.Hero(x.side), 4);
                var q = s.p[x.side];
                for (int i = 0; i < q.nd; i++) if (q.d[i].card <= 0 || D[q.d[i].card].Type == Def.MINION) return;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) q.h[i].atk += 4;
            });

            D[TIME_444].OnDeath((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DEMON,
                    scope: PoolScope.Past), x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });

            D[FIR_904].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side || D[e.card].School != FEL) return;
                s.Destroy(x.id);
                s.HurtAll(x, s.Foes(x.side), 2);
            });

            // Draw three, hand one over.
            D[JAIL_206].OnCast((s, x) =>
            {
                var l = new Ids();
                for (int i = 0; i < 3 && s.winner < 0; i++)
                {
                    int id = s.DrawOne(x.side);
                    if (id != 0 && s.HandSlot(x.side, id) >= 0) l.Add(id);
                }
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                var h = s.p[x.side].h[at];
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                s.ToHand(1 - x.side, h);
            });

            // Soul Immolation: a Hero Power that grows.
            D[JAIL_EVENT_101].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                if (q.power == JAIL_EVENT_101hp) q.pd++;
                else s.SetPower(x.side, JAIL_EVENT_101hp);
            });
            D[JAIL_EVENT_101hp].OnUse((s, x) =>
            {
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 2 + s.p[x.side].pd);
            }).On(Ev.Summon, (s, x, e) => { if (e.side == x.side && D[e.card].Is(DEMON)) s.p[x.side].powerUses = 0; })
                .Reads(e => e[(Tag)31293]);

            D[CORE_TTN_843].On(Ev.Draw, (s, x, e) => { if (e.side == x.side && e.n == 1) s.Summon(x.side, TTN_843t1, s.Right(x)); });
            D[TTN_843t1].Done();
        }

        private static void Hunter()
        {
            D[JAIL_877].OnUse((s, x) => s.Summon(x.side, JAIL_877t, s.Right(x))).NeedsRoom();
            D[JAIL_877t].OnDeath((s, x) => s.Draw(x.side));

            // The Windrunners: each repeats for each of the other two played.
            D[TIME_609].OnPlay((s, x) =>
            {
                for (int i = Sisters(s, x.side, TIME_609t1, TIME_609t2); i >= 0; i--) s.HurtAll(x,
                    s.Foes(x.side), 2);
            });
            D[TIME_609t1].OnPlay((s, x) => { x.n = 1 + Sisters(s, x.side, TIME_609, TIME_609t2); Spell(s, x); })
                .OnPick((s, x, i) => { s.Take(x, i); if (--x.n > 0) Spell(s, x); });
            D[TIME_609t2].OnPlay((s, x) =>
            {
                int n = 1 + Sisters(s, x.side, TIME_609, TIME_609t1);
                var q = s.p[x.side];
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION)
                {
                    q.d[i].atk += (short)n;
                    q.d[i].hp += (short)n;
                }
            });

            // A second copy of an enemy minion's Health is picked with a Dragon in hand.
            D[CATA_554].OnCast((s, x) =>
            {
                s.SetStats(x.target, -1, 1);
                var q = s.p[x.side];
                bool dragon = false;
                for (int i = 0; i < q.nh; i++) dragon |= q.h[i].card > 0 && D[q.h[i].card].Is(DRAGON);
                if (!dragon) return;
                var l = s.Living(s.Mins(1 - x.side));
                l.Remove(x.target);
                for (int i = l.n - 1; i >= 0; i--) if (s.M(l[i]).Has(STEALTH | IMMUNE | NOTARGET | ELUSIVE)) l.RemoveAt(i);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => s.SetStats(s.pickId[i], -1, 1));

            D[CORE_BAR_801].OnCast((s, x) => { if (x.target != 0) s.Zap(x, x.target, 1); s.Summon(x.side, BAR_035t); });
            D[BAR_035t].Done();

            // Tripwires: once now, twice more from the deck.
            D[JAIL_879].OnCast((s, x) => { Beast5(s, x); s.IntoDeck(x.side, JAIL_879t, 2); });
            D[JAIL_879t].OnCast(Beast5).OnDrawn((s, x) => { Beast5(s, x); s.Draw(x.side); });
            D[JAIL_881].OnCast((s, x) => { Volley(s, x); s.IntoDeck(x.side, JAIL_881t, 2); });
            D[JAIL_881t].OnCast(Volley).OnDrawn((s, x) => { Volley(s, x); s.Draw(x.side); });

            D[CATA_557].AimsWhen((s, side) => Plays(s, side, CATA_557) == 0).OnCast((s, x) =>
            {
                if (Plays(s, x.side, CATA_557) >= (x.auto ? 1 : 2)) { s.ZapAll(x, s.Foes(x.side), 3); return; }
                int t = x.target;
                if (t == 0 || !s.Alive(t)) t = s.AnyTarget(x.side, D[CATA_557]);
                if (t != 0) s.Zap(x, t, 3);
            });

            // Hero Power free with a small hand.
            D[TIME_606].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.POWER
                && s.p[side].nh <= 3 ? 0 : cost);

            // Exactly in the centre: noted while the mana is paid, when the card is still in the hand.
            D[TIME_600].InHand(Ev.Spend, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                if (q.nh % 2 == 1 && x.pos == q.nh / 2) q.k[Centred] = x.id; else if (q.k[Centred] == x.id) q.k[Centred] = 0;
            }).OnCast((s, x) => s.Zap(x, x.target, s.p[x.side].k[Centred] == x.id ? 5 : 3));

            D[JAIL_878].OnDeath((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1,
                    keyword: Tag.DEATHRATTLE), x.side, x.card);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });

            // Dragons to be.
            Grows(CATA_551, CATA_551t);
            D[CATA_551t].Done();
            Grows(CATA_552, CATA_552t);
            foreach (short c in new[] { CATA_552, CATA_552t }) D[c].OnPlay((s,
                x) => { if (x.target != 0 && s.On(x.id)) s.Hurt(x, x.target, s.M(x.id).Attack); });

            // Goldrinn: friendly Beasts deal double damage.
            Sim.BeforeAny = true;
            D[EDR_480].On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.srcCard <= 0 || !D[e.srcCard].Is(BEAST)) return;
                int side = s.SideOf(e.src);
                if (side < 0) side = 1 - e.side;
                if (side == x.side) s.amount *= 2;
            });

            D[TIME_601].OnPlay((s, x) => { for (int i = 3 - s.p[x.side].nh; i > 0; i--) s.Draw(x.side); });

            D[DINO_434].OnPlay((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1),
                    x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            })
                .OnDeath((s, x) =>
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: 1, maxCost: 1), x.side,
                        x.card, PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c);
                });

            D[EDR_261].OnCast((s, x) => s.Buff(x.target, 2, 2, 0, EDR_261e));
            D[EDR_261e].OnDeath((s, x) => { var l = s.Living(s.Mins(x.side)); if (l.Any) s.Buff(s.Any(l), 2, 2, 0, EDR_261e); });

            D[JAIL_882].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = q.nd;
                var l = new Held[Side.DeckMax];
                int k = 0;
                for (int i = 0; i < n; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.SPELL) l[k++] = q.d[i];
                s.together = 1;
                for (int i = 0; i < k; i++)
                {
                    var h = l[i];
                    h.id = 0;
                    h.st = (ushort)(h.st & ~Held.START | Held.NEW);
                    s.IntoDeck(x.side, h);
                }
                s.together = 0;
            }).OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL));

            D[JAIL_876].OnCast((s, x) => s.Buff(x.target, 0, 0, 0, JAIL_876e));
            D[JAIL_876e].OnDeath((s, x) =>
            {
                int at = s.Right(x);
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4),
                        x.side, x.card);
                    if (c > 0 && s.Summon(x.side, c, Math.Min(at, s.p[x.side].nb)) != 0) at++;
                }
            });

            Magmaw();
            Library.Layout(CATA_550, 1, 2, 3, 4, 5, 6);

            D[CORE_UNG_912].OnPlay((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION,
                    race: SabberStoneCore.Enums.Race.BEAST), x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });

            // The Food Chain: x.d has one bit for each of the four Attack values.
            D[TLC_830].On(Ev.PlayMinion, (s, x, e) =>
            {
                if (e.side != x.side || !D[e.card].Is(BEAST) || !s.On(e.who)) return;
                int a = s.M(e.who).Attack;
                if (a != 1 && a != 3 && a != 5 && a != 7) return;
                ref int d = ref s.D(x);
                d |= 1 << (a / 2);
                if (d != 15) return;
                s.EndFx(x);
                s.p[x.side].See(x.card);
                if (s.p[x.side].nh < Side.HandMax) s.ToHand(x.side, TLC_830t);
                    else s.Bag(x.side, 0, Sim.Fresh(TLC_830t));
            }).Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] | e[Tag.TAG_SCRIPT_DATA_NUM_2] << 1 | e[Tag.TAG_SCRIPT_DATA_NUM_3] << 2
                | e[Tag.TAG_SCRIPT_DATA_NUM_4] << 3);
            D[TLC_830t].OnPlay((s, x) => { x.n = 8; Shokk(s, x); })
                .OnPick((s, x, i) => { var h = Sim.Fresh(s.pick[i]); h.fix = 2; s.ToHand(x.side, h); x.n -= 2; Shokk(s, x); });

            D[TLC_823].OnCast((s, x) => { s.Zap(x, x.target, 3); s.AddFx(x.side, TLC_823e1); });
            D[TLC_823e1].ThisTurn().WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side
                && D[h.card].Type == Def.MINION && D[h.card].Is(BEAST) ? cost - 2 : cost)
                .On(Ev.PlayMinion, (s, x, e) => { if (e.side == x.side && D[e.card].Is(BEAST)) s.EndFx(x); });

            D[TLC_826].OnCast((s, x) => s.IntoDeck(x.side, UNG_920t2, 10));
            D[UNG_920t2].OnPlay((s, x) => s.Draw(x.side));

            // Kindred: a minion of a shared type was played on the last own turn.
            Library.Rule(Ev.PlayMinion, (s, x, e) => s.p[e.side].k[KinNow] |= D[e.card].Races);
            Library.TurnEnds.Add((s, side) => { var k = s.p[side].k; k[KinLast] = k[KinNow]; k[KinNow] = 0; });
            D[TLC_825].AimsWhen((s, side) => Kin(s, side, D[TLC_825]))
                .OnPlay((s, x) =>
                {
                    if (x.target != 0 && s.On(x.id) && Kin(s, x.side, D[TLC_825])) s.Hurt(x, x.target, s.M(x.id).Attack);
                });
            D[TLC_366].WithCost((Sim s, int side, ref Held h) => s.HandSlot(side, h.id) >= 0 && Kin(s, side, D[TLC_366]) ? -2 : 0);
        }

        private static void Companions()
        {
            pets = new[] { Of("NEW1_032"), Of("NEW1_033"), Of("NEW1_034") };
            D[pets[0]].Done();
            D[pets[2]].Done();
            D[pets[1]].WithAura((s, x) => { foreach (int id in s.Mins(x.side, x.id)) s.Lend(id, 1); });

            D[CORE_OG_211].OnCast((s, x) =>
            {
                for (int i = 2; i >= 0; i--) s.Summon(x.side, Roster(s, x.side, i));
                for (int k = s.p[x.side].k[PetExtra]; k > 0 && s.Room(x.side) > 0; k--) s.Summon(x.side, Roster(s, x.side, s.Roll(3)));
            });
            K.Veiled[Pet0] = K.Veiled[Pet1] = K.Veiled[Pet2] = true;
            Library.Guess.Add(GuessPets);
            D[MEND_300].OnCast((s, x) => { Upgrade(s, x, 1); s.Draw(x.side); });
            D[MEND_303].OnPlay((s, x) => Upgrade(s, x, 1));
            D[MEND_301].OnPlay((s, x) => Choose(s, x)).OnPick((s, x, i) =>
            {
                s.Summon(x.side, s.pick[i], s.Right(x));
                for (int k = s.p[x.side].k[PetExtra]; k > 0 && s.Room(x.side) > 0; k--) s.Summon(x.side, Roster(s, x.side, s.Roll(3)));
            });
            D[MEND_304].OnPlay((s, x) => s.p[x.side].k[PetExtra]++);
            D[MEND_307].OnCast((s, x) => { Upgrade(s, x, 2); Choose(s, x); }).OnPick((s, x, i) => s.Summon(x.side, s.pick[i]));

            // King of the Underbelly: the three chosen Beasts wait beside the deck.
            D[JAIL_831].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[8];
                int n = 0;
                for (int i = 0; i < q.nbag; i++) if (q.bagOf[i] == JAIL_831 && q.bag[i].card > 0 && n < 8
                    && Array.IndexOf(l, q.bag[i].card, 0, n) < 0) l[n++] = q.bag[i].card;
                if (n > 0) s.Discover(x, First(l, n), counts: false);
            }).OnPick((s, x, i) =>
            {
                var q = s.p[x.side];
                for (int k = 0; k < q.nbag; k++) if (q.bagOf[k] == JAIL_831
                    && q.bag[k].card == s.pick[i])
                {
                    s.Unbag(x.side, k);
                    var h = Sim.Fresh(s.pick[i]);
                    h.mod = -3;
                    s.ToHand(x.side, h);
                    return;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (!see) return;
                Beasts(side, SabberStoneCore.Actions.DeckbuildingRules.Remaining(c, "JAIL_831").Select(p => p.Card));
            });
        }
        internal static void Beasts(Side side, IEnumerable<Card> waiting)
        {
            for (int k = side.nbag - 1; k >= 0; k--) if (side.bagOf[k] == JAIL_831)
            {
                side.nbag--;
                for (int i = k; i < side.nbag; i++) { side.bag[i] = side.bag[i + 1]; side.bagOf[i] = side.bagOf[i + 1]; }
            }
            foreach (var card in waiting) if (side.nbag < Side.DeckMax)
            {
                side.bagOf[side.nbag] = JAIL_831;
                side.bag[side.nbag++] = new Held { card = Db.Of(card), fix = -1 };
            }
        }

        private static short Roster(Sim s, int side, int i) => s.p[side].k[PetCost] > 0
            ? (short)s.p[side].k[i == 0 ? Pet0 : i == 1 ? Pet1 : Pet2] : pets[i];
        // An enemy's new Beasts are not shown. Those of the right cost that have been on the board and that he did not play from the hand are taken for them,
        // whatever the real ones are: comparing with those would tell whether a secret one happens to be the same card.
        private static void GuessPets(Sim s, int me, Func<int, int> roll)
        {
            var q = s.p[1 - me];
            int cost = q.k[PetCost];
            if (cost <= 0) return;
            var pool = s.Pool(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.BEAST, minCost: cost,
                maxCost: cost), 1 - me, MEND_300, PoolDestination.Summon);
            if (pool.Length == 0) return;
            var known = new short[3];
            int n = 0;
            for (int i = 0; i < q.nb + q.ndead && n < 3; i++)
            {
                short c = i < q.nb ? q.b[i].card : q.dead[i - q.nb];
                if (Array.IndexOf(known, c, 0, n) < 0 && Array.IndexOf(pool, c) >= 0
                    && Array.IndexOf(q.play, c, 0, q.nplay) < 0) known[n++] = c;
            }
            for (int i = 0; i < 3; i++) q.k[i == 0 ? Pet0 : i == 1 ? Pet1 : Pet2] = i < n ? known[i] : pool[roll(pool.Length)];
        }
        private static void Upgrade(Sim s, Ctx x, int by)
        {
            var q = s.p[x.side];
            int cost = Math.Min(10, (q.k[PetCost] > 0 ? q.k[PetCost] : 3) + by);
            var pool = s.Pool(OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.BEAST, minCost: cost,
                maxCost: cost), x.side, x.card, PoolDestination.Summon);
            if (pool.Length == 0) return;
            q.k[Pet0] = s.Random(pool);
            q.k[Pet1] = s.Random(pool);
            q.k[Pet2] = s.Random(pool);
            q.k[PetCost] = cost;
        }
        // (Not a Discover to the engine: nothing that counts Discovers hears it.)
        private static void Choose(Sim s, Ctx x) => s.Ask(x, 0, Roster(s, x.side, 0), Roster(s, x.side, 1), Roster(s, x.side, 2));

        /// The budget of 99 limbs; a missing segment comes back when there is room.
        private static void Magmaw()
        {
            short[] body = { CATA_550t, CATA_550t2, CATA_550t3, CATA_550t4, CATA_550t5, CATA_550t6 };
            foreach (short b in body) D[b].OnDeath((s, x) => { var l = s.Living(s.Mins(x.side)); if (l.Any) s.Buff(s.Any(l), 2, 0); });
            D[CATA_550].OnEnter((s, x) =>
            {
                int n = 0;
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].d == x.id && Array.IndexOf(body, q.b[i].card) >= 0) n++;
                s.M(x.id).d = 99 - n;
            })
                .Reads(e => e.Zone?.Type == Zone.PLAY ? e[Tag.TAG_SCRIPT_DATA_NUM_1] : 0);
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nb; i++)
                    {
                        if (q.b[i].card != CATA_550 || !q.b[i].Text || (q.b[i].fl & DEAD) != 0 || q.b[i].hp <= 0) continue;
                        int id = q.b[i].id;
                        while (q.nb < 7 && s.On(id) && s.M(id).d > 0)
                        {
                            int seg = 0;
                            for (; seg < body.Length; seg++)
                            {
                                bool there = false;
                                for (int k = 0; k < q.nb; k++) there |= q.b[k].card == body[seg] && (q.b[k].fl & DEAD) == 0;
                                if (!there) break;
                            }
                            if (seg == body.Length) break;
                            int at = s.SlotOf(id) + 1;
                            while (at < q.nb && Array.IndexOf(body, q.b[at].card, 0, seg) >= 0) at++;
                            s.M(id).d--;
                            if (s.Summon(side, body[seg], at) == 0) break;
                        }
                    }
                }
            });
        }

        private static void Seed(Sim s, int side) { if (s.Room(side) > 0) s.Summon(side, s.Random(seeds)); }
        private static void Raise(Sim s, Ctx x, Func<Def, bool> fits)
        {
            var q = s.p[x.side];
            if (q.nb >= 7) return;
            int n = 0, at = -1;
            for (int i = 0; i < q.ndead; i++) if (D[q.dead[i]].HasRattle && fits(D[q.dead[i]]) && s.Roll(++n) == 0) at = i;
            if (at < 0) return;
            int id = s.Summon(x.side, q.dead[at], s.Right(x), tier: q.deadTier[at]);
            if (id != 0 && s.On(id)) s.Copy(id, x.side, s.SlotOf(id) + 1);
        }
        private static int Order(int two) { int a = two >> 16, b = two & 0xffff; return a > b ? b << 16 | a : two; }
        private static int Named(SabberStoneCore.Model.Entities.IEntity e, int id) => id > 0
            && e.Game.IdEntityDic.TryGetValue(id, out var p) ? Db.Of(p.Card) : 0;
        /// How often this player has played the card, this play included.
        private static int Plays(Sim s, int side, short card)
        {
            var q = s.p[side];
            int n = 0;
            for (int i = 0; i < q.nplay; i++) if (q.play[i] == card) n++;
            return n;
        }
        private static int Sisters(Sim s, int side, short a, short b) => (Plays(s, side, a) > 0 ? 1 : 0) + (Plays(s, side, b) > 0 ? 1 : 0);
        private static void Spell(Sim s, Ctx x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card));
        private static void Shokk(Sim s, Ctx x)
        {
            for (; x.n >= 4; x.n -= 2)
                if (s.Discover(x, s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Any, type: CardType.MINION,
                    race: SabberStoneCore.Enums.Race.BEAST, exactAttack: x.n), x.side, x.card))) return;
        }
        private static void Beast5(Sim s, Ctx x)
        {
            short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, maxCost: 5,
                race: SabberStoneCore.Enums.Race.BEAST), x.side, x.card);
            if (c > 0) s.Summon(x.side, c);
        }
        private static void Volley(Sim s, Ctx x)
        {
            int n = s.Boost(x, 4);
            for (int i = 0; i < n && s.winner < 0; i++)
            {
                var l = s.Living(s.Foes(x.side));
                if (!l.Any) return;
                s.Hurt(x, s.Any(l), 1);
                s.Settle();
            }
        }
        private static bool Kin(Sim s, int side, Def d)
        {
            int k = s.p[side].k[KinLast];
            return (k & d.Races) != 0
                || (k >> Def.RaceBit(ALL) & 1) != 0 && d.Races != 0;
        }
        /// The minion types a player played on a turn, from the engine's history. past: the last own turn that is over.
        private static int Types(SabberStoneCore.Model.Game g, SabberStoneCore.Model.Entities.Controller c, bool past)
        {
            int turn = g.Turn, mask = 0;
            if (past)
            {
                turn = 0;
                foreach (var t in g.HistoryFacts.Query.Events<TurnStartedFact>()) if (t.ControllerId == c.Id
                    && t.Turn < g.Turn) turn = t.Turn;
            }
            else if (c != g.CurrentPlayer) return 0;
            foreach (var play in g.HistoryFacts.Query.Plays()) if (play.ControllerId == c.Id && play.Turn == turn && play.DefinitionKnown
                && Db.Of(Cards.FromAssetId(play.DbfId)) is var i && i > 0 && D[i].Type == Def.MINION) mask |= D[i].Races;
            return mask;
        }
        private static void Grows(short from, short to) => D[from].InHand(Ev.AfterMinion, (s, x, e) =>
        {
            if (e.side != x.side || e.who == x.id || !D[e.card].Is(DRAGON)) return;
            int i = s.HandSlot(x.side, x.id);
            if (i >= 0) s.p[x.side].h[i].card = to;
        });
    }
}
