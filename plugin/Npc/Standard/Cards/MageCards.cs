namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;
    using Race = SabberStoneCore.Enums.Race;

    /// Mage cards, and the neutral and shared cards of its decks.
    internal static class MageCards
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static void Get(Sim s, Ctx x, in OfflinePoolFilter f, int mod = 0)
        {
            short c = s.Random(f, x.side, x.card, PoolDestination.Hand);
            if (c > 0) s.ToHand(x.side, c, mod);
        }

        // Discovers this turn.
        private static readonly int Found = K.New("discovered this turn", K.Turn, (g, c) =>
            g.HistoryFacts.Query.Discoveries(g.HistoryFacts.Query.ThisTurn).Any(f => f.ControllerId == c.Id) ? 1 : 0);

        // Spell damage dealt this turn, Quests played, and what Leyline players have bought.
        private static readonly int SpellHit = K.New("dealt spell damage this turn", K.Turn, (g, c) =>
            g.HistoryFacts.Query.AnySpellDamage(c.Id, g.HistoryFacts.Query.ThisTurn) ? 1 : 0);
        private static readonly int Quested = K.New("played a quest", K.Game, (g, c) =>
            SabberStoneCore.Actions.QuestRules.HasPlayedQuest(c) ? 1 : 0);

        internal static void Register()
        {
            Library.Rule(Ev.Damage, (s, x, e) =>
            {
                if (e.n > 0 && e.srcCard > 0 && D[e.srcCard].Type == Def.SPELL) s.p[e.other].k[SpellHit] = 1;
            });
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (D[e.card].Quest || e.card == C.TLC_817 || e.card == C.TLC_EVENT_400) s.p[e.side].k[Quested] = 1;
            });
            Library.Rule(Ev.Discover, (s, x, e) => s.p[e.side].k[Found] = 1);
            // ---- simple spells and minions ------------------------------------------------------------------------------
            Card("END_007").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 1);
                s.BuffTurn(Sim.Hero(x.side), 1);
                s.Draw(x.side);
                s.Armor(x.side, 1);
            });
            Card("CATA_484").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: 1, maxCost: 1), x.side, x.card)));
            Card("END_004").WithCost((Sim s, int side, ref Held h) => -(s.p[0].k[K.Died] + s.p[1].k[K.Died]))
                .OnPlay((s, x) => s.Draw(x.side, 2));
            Card("CATA_485").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 2);
                s.Settle();
                if (s.winner >= 0) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Zap(x, s.Any(l), 1);
            });
            // The Skeleton Key: three spells and the refresh, which may hurt.
            Card("JAIL_319").OnCast(Key).OnPick((s, x, i) =>
            {
                if (s.pick[i] != Of("JAIL_319t"))
                {
                    s.Fire(new Evt { ev = Ev.Discover, side = x.side, card = s.pick[i], srcCard = x.card });
                    s.Take(x, i);
                    return;
                }
                if (s.Roll(5) == 0) s.Hurt(x, Sim.Hero(x.side), 5);
                s.Settle();
                if (s.winner < 0) Key(s, x);
            });
            Card("JAIL_319t").Done();
            Card("CORE_DRG_107").OnDeath((s, x) => s.ToHand(x.side, Of("EX1_277")));
            Card("EX1_277").OnCast((s, x) => s.Missiles(x, () => s.Foes(x.side), s.Boost(x, 3)));
            Card("JAIL_312").OnCast((s, x) => { for (int i = 0; i < 3; i++) s.ToHand(x.side, Of("EX1_277")); });
            Card("CORE_SW_108").OnCast((s, x) => { s.Zap(x, x.target, 2); s.ToHand(x.side, Of("SW_108t")); });
            Card("SW_108t").OnCast((s, x) => s.Zap(x, x.target, 2));
            Card("CORE_BAR_541").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 2);
                s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card));
            });
            Card("END_023").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                var l = s.Beside(x.target);
                l.Add(x.target);
                foreach (int id in l) s.Freeze(id);
                foreach (int id in l) if (s.M(id).hp < s.M(id).max) s.Destroy(id);
            });
            Card("CORE_CS2_023").OnCast((s, x) => s.Draw(x.side, 2));
            Card("CORE_CS2_028").OnCast((s, x) => { var l = s.Mins(1 - x.side); s.ZapAll(x, l, 2); foreach (int id in l) s.Freeze(id); });
            Card("CORE_BT_072").OnCast((s, x) => { s.Freeze(x.target); s.Summon(x.side, Of("CS2_033")); s.Summon(x.side, Of("CS2_033")); });
            Card("CS2_033").Done();
            Card("JAIL_125").OnCast((s, x) =>
            {
                s.Freeze(x.target);
                Get(s, x, OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 3));
            });

            // Vulcanos and its Plumes.
            Card("CATA_488").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Mins(x.side, x.id);
                foreach (int id in s.Mins(1 - x.side)) l.Add(id);
                s.HurtAll(x, l, 3);
            });
            Library.Layout(Of("CATA_488"), 1, 0);
            foreach (string plume in new[] { "CATA_488t", "CATA_488t2" })
                Card(plume).On(Ev.Damage, (s, x, e) =>
                {
                    if (e.who == x.id && e.n > 0) Get(s, x, OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 2), -3);
                });

            // ---- hand and history ---------------------------------------------------------------------------------------
            Card("END_016").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                var q = s.p[x.side];
                int best = -1, n = 0, at = -1;
                for (int i = 0; i < q.nh; i++)
                {
                    int c = s.Cost(x.side, i);
                    if (c > best) { best = c; n = 0; }
                    if (c == best && s.Roll(++n) == 0) at = i;
                }
                if (at >= 0) s.Discard(x.side, at);
            });
            Card("TIME_006").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int n = 1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && q.h[i].id != x.id && D[q.h[i].card].Is(DRAGON)) n = 2;
                for (int i = 0; i < n; i++) s.Summon(x.side, Of("TIME_006t1"));
            });
            Card("FIR_911").OnCast((s, x) => s.Draw(x.side, 1 + Math.Min(2, x.held.d)))
                .InHand(Ev.TurnEnd, (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    if (s.D(x) >= 2) { int at = s.HandSlot(x.side, x.id); if (at >= 0) s.Discard(x.side, at); } else s.D(x)++;
                }).Reads(Age);
            Card("TLC_364").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (!q.h[i].Is(Held.START)) q.h[i].mod--;
            });
            Card("TIME_855").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                var l = s.Foes(x.side);
                l.Remove(x.target);
                var two = new Ids();
                for (int i = 0; i < 2 && l.Any; i++) { int id = s.Any(l); l.Remove(id); two.Add(id); }
                s.ZapAll(x, two, 2);
            });
            // Alter Time: two Arcane spells from the past, (2) cheaper each.
            Card("TIME_857").OnCast(Alter).OnPick((s, x, i) => { s.Take(x, i, -2); if (x.stage == 0) { x.stage = 1; Alter(s, x); } });
            Card("TLC_365").WithCost((Sim s, int side, ref Held h) => s.p[side].k[Found] > 0 ? -D[h.card].Cost - h.mod : 0)
                .OnCast((s, x) => s.Zap(x, x.target, 3));
            Card("END_022").WithAura((s, x) => { ref Min m = ref s.M(x.id); m.sp = (byte)(m.hp < m.max ? 2 : 0); });
            // Archmage Kalec: the mark lies on each spell card.
            Card("CATA_458").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                short mark = Of("CATA_458e");
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL) q.h[i].Gain(mark);
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.SPELL) q.d[i].Gain(mark);
            });
            Card("CATA_458e").Keep();
            Library.Multipliers.Add((s, x, n) =>
            {
                short mark = Of("CATA_458e");
                if (x.held.card > 0 && x.held.card == x.card) for (int i = 0; i < 3; i++) if (x.held.E(i).code == mark) n++;
                return n;
            });

            // ---- Secrets and big summons --------------------------------------------------------------------------------
            Card("JAIL_321").OnPlay((s, x) =>
            {
                if (s.p[x.side].k[K.Spells] == 0) return;
                var pool = s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.MAGE, type: CardType.SPELL,
                    keyword: Tag.SECRET), x.side, x.card, PoolDestination.Other);
                short first = 0;
                for (int i = 0; i < 2; i++)
                {
                    short c = 0;
                    int n = 0;
                    foreach (short k in pool) if (k != first && !s.HasFx(x.side, k) && s.Roll(++n) == 0) c = k;
                    if (c == 0) continue;
                    first = c;
                    s.CastFor(x.side, c);
                }
            });
            Card("CORE_BAR_812").On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side || e.other <= 0 || s.SideOf(e.other) != x.side
                    || s.Room(x.side) == 0) return;
                s.Reveal(x);
                s.Summon(x.side, Of("CS2_033"));
            });
            Card("CORE_EX1_289").On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side || e.other != Sim.Hero(x.side)) return;
                s.Reveal(x);
                s.Armor(x.side, 8);
            });
            Card("CORE_LOOT_101").On(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side == x.side || !s.Alive(e.who)) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id
                    && s.M(e.who).order < q.fx[i].order) return;   // cast by that minion's own play: not for it
                s.Reveal(x);
                int hp = s.HpOf(e.who), n = s.Boost(x, 6);
                s.Hurt(x, e.who, Math.Min(hp, n));
                if (n > hp) s.Hurt(x, Sim.Hero(1 - x.side), n - hp);
            });
            Card("END_024").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side == x.side) return;
                int best = 0, n = 0, got = 0;
                foreach (int id in s.Living(s.Mins(1 - x.side)))
                {
                    int hp = s.HpOf(id);
                    if (hp > best) { best = hp; n = 0; }
                    if (hp == best && s.Roll(++n) == 0) got = id;
                }
                if (got == 0) return;
                s.Reveal(x);
                s.Hurt(x, got, 30000);
                s.Settle();
            });
            Card("JAIL_315").On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side || e.who <= 0 || !s.Alive(e.who)) return;
                s.Reveal(x);
                s.Transform(e.who, Of("CS2_tk1"));
                s.defender = 0;
            });
            Card("CS2_tk1").Done();
            Minions();
            Leylines();
            Card("JAIL_735").OnCast((s, x) =>
            {
                int n = s.p[x.side].k[K.Spells] - 1 >= 3 ? 2 : 1;   // it has counted itself
                for (int i = 0; i < n; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8),
                        x.side, x.card);
                    if (c > 0) s.Summon(x.side, c);
                }
            });
        }

        private static void Minions()
        {
            // Jailhouse Manastorm: one effect on the player that counts the copies.
            Card("JAIL_122").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                short fx = Of("JAIL_122e5");
                for (int i = 0; i < q.nx; i++) if (q.fx[i].code == fx) { q.fx[i].d++; return; }
                s.AddFx(x.side, fx, d: 1);
            });
            Card("JAIL_122e5").On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side) return;
                int n = s.D(x), cost = e.n;
                for (int i = 0; i < n && s.Room(x.side) > 0 && s.winner < 0; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost), x.side,
                        x.card);
                    if (c > 0) s.Summon(x.side, c);
                }
            }).Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]);
            Card("TLC_334").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: 8), x.side, x.card)))
                .OnPick((s, x, i) => { var h = Sim.Fresh(s.pick[i]); h.fix = 1; s.ToHand(x.side, h); });
            // Raincaller.
            Card("CATA_487").On(Ev.Damage, (s, x, e) =>
            {
                if (e.other != x.side || e.n <= 0 || e.srcCard <= 0 || D[e.srcCard].Type != Def.SPELL || s.M(x.id)
                    .With(Of("CATA_487e1"))) return;
                s.Buff(x.id, 0, 0, 0, Of("CATA_487e1"));
                s.Buff(x.id, 2, 0);
            });
            Card("CATA_487e1").On(Ev.TurnEnd, (s, x, e) => s.M(x.id).Drop(x.card));
            Card("TLC_226").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool kin = false;
                for (int i = q.lastAt; i < q.turnAt; i++) kin |= D[q.play[i]].Type == Def.MINION
                    && (D[q.play[i]].Races & D[x.card].Races) != 0;
                if (kin) s.Copy(x.id, x.side, s.Right(x));
            }).OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL));
            Card("FIR_913").On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side == x.side && D[e.card].School == 2) Get(s, x,
                    OfflinePoolFilter.Random(type: CardType.MINION, race: Race.ELEMENTAL), -3);
            });
            Card("DINO_429").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                s.SetStats(x.target, 1, 1);
                s.Buff(x.target, 0, 0, 0, Of("DINO_429e"));
            });
            Card("DINO_429e").OnDeath((s, x) => { var l = s.Mins(0); foreach (int id in s.Mins(1)) l.Add(id); s.HurtAll(x, l, 2); });
            Card("CATA_483").OnPlay((s, x) => { if (s.p[x.side].k[SpellHit] > 0) s.Copy(x.id, x.side, s.Right(x)); });
            Card("TLC_220").On(Ev.AfterSummon, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || !D[e.card].Is(ELEMENTAL)) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 3);
            });
            Card("TIME_858").OnPlay((s, x) =>
            {
                if (x.target <= 0 || !s.On(x.target)) return;
                int hp = s.HpOf(x.target),
                    got = s.Hurt(x, x.target, 5);
                for (int i = hp; i < got; i++) s.Draw(x.side);
            });
            Card("END_008").On(Ev.Power, (s, x, e) => { if (e.side == x.side) s.Refill(x.side, 2); });
            Card("END_010").Done();
            Card("END_010a").OnCast((s, x) =>
            {
                var l = s.Mins(0);
                foreach (int id in s.Mins(1)) l.Add(id);
                foreach (int id in l) if (id != x.id) s.SetStats(id, atk: 1);
            });
            Card("END_010b").OnCast((s, x) =>
            {
                var l = s.Mins(0);
                foreach (int id in s.Mins(1)) l.Add(id);
                foreach (int id in l) if (id != x.id) s.SetStats(id, hp: 1);
            });
            Card("END_013").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 1, maxCost: 1), x.side, x.card), gifts: true));
            Card("EDR_105").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 3, maxCost: 3), x.side, x.card), gifts: true));
            Card("EDR_102").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, rarity: Rarity.LEGENDARY), x.side, x.card), gifts: true));
            // Faceless Enigma: one Secret for each player.
            Card("TIME_860").OnPlay((s, x) =>
            {
                if (!s.Discover(x, s.Pool(OfflinePoolFilter.Random(type: CardType.SPELL, keyword: Tag.SECRET), x.side, x.card,
                    PoolDestination.Other), count: 2) || x.auto) return;
                var l = new short[s.npick];
                Array.Copy(s.pick, l, s.npick);
                x.n = l[0];
                x.m = l.Length > 1 ? l[1] : 0;
                s.Ask(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                short mine = s.pick[i], theirs = x.auto ? s.pick[1 - i] : (short)(mine == x.n ? x.m : x.n);
                s.CastFor(x.side, mine);
                if (theirs > 0) s.CastFor(1 - x.side, theirs);
            });
            Card("EDR_871").OnPlay((s, x) => { s.ToHand(x.side, Of("EDR_851t")); s.Imbue(x.side); });
            Card("EDR_851t").Done();
            Card("JAIL_379").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0
                    && D[q.d[i].card].Type == Def.SPELL && s.Roll(++n) == 0) at = i;
                if (at >= 0 && s.Cost(x.side, ref q.d[at], false) >= 5) s.Missiles(x, () => s.Mins(1 - x.side), 5);
            });
            Card("EDR_519").OnPlay((s, x) =>
            {
                s.Imbue(x.side);
                short power = s.p[x.side].power;
                var d = D[power];
                if (d.Use != null && !d.ChooseOne && d.Aim == 0) d.Use(s,
                    new Ctx { side = x.side, id = Sim.Hero(x.side), card = power, host = Host.Power });
            });
            Card("EDR_430").OnPlay((s, x) => { if (s.p[x.side].ndead >= 20) s.Missiles(x, () => s.Foes(x.side), 20); });
            Card("END_028").OnCast((s, x) =>
            {
                var l = s.Mins(0);
                foreach (int id in s.Mins(1)) l.Add(id);
                foreach (int id in l) if (s.AtkOf(id) <= 4) s.Destroy(id);
                s.Overload(x.side, 2 - D[x.card].Overload);
            });   // the card list says 1, the text 2
            Card("CORE_EX1_014").OnPlay((s, x) => { for (int i = 0; i < 2; i++) s.ToHand(1 - x.side, Of("EX1_014t")); });
            Card("EX1_014t").OnCast((s, x) => s.Buff(x.target, 1, 1));
            Card("EDR_860").AimsWhen((s, side) => s.p[side].k[K.Imbue] >= 2)
                .OnPlay((s, x) => { if (x.target != 0 && s.p[x.side].k[K.Imbue] >= 2) s.Hurt(x, x.target, 4); });
            Card("Core_UNG_072").OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.TAUNT), x.side, x.card)));
            Card("CORE_EX1_012").OnDeath((s, x) => s.Draw(x.side));
            Card("CORE_LOOT_413").OnDeath((s, x) => s.Armor(x.side, 3));
            // Inspector Murloc Holmes: d is the suspect; the watch lasts through their next turn.
            Card("JAIL_851").OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                var from = new int[Side.HandMax];
                int n = 0;
                for (int i = 0; i < q.nh; i++) from[n++] = q.h[i].id;
                var l = new Ids();
                for (int k = 0; k < 4 && n > 0; k++) { int j = s.Roll(n); l.Add(from[j]); from[j] = from[--n]; }
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => { if (s.pick[i] > 0) s.AddFx(x.side, Of("JAIL_851e"), d: s.pick[i]); });
            Card("JAIL_851e").On(Ev.PlayCard, (s, x, e) =>
            {
                if (e.side == x.side || s.cur != e.side || D[e.card].Name != D[s.D(x)].Name) return;
                s.EndFx(x);
                for (int k = 0; k < 3; k++) s.ToHand(x.side, GAME_005);
            }).On(Ev.TurnEnd, (s, x, e) => { if (e.side != x.side) s.EndFx(x); })
                .Reads(e => Of(SabberStoneCore.Model.Cards.FromAssetId(e[(Tag)32403])));
            short suspect = Of("JAIL_851e");
            D[suspect].Secretive = true;
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                var own = s.p[me];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].code == suspect) q.fx[i].d = own.nh > 0 ? own.h[roll(own.nh)].card : 0;
            });
            Card("CORE_KAR_061").OnPlay((s, x) =>
            {
                foreach (int race in new[] { BEAST, DRAGON, MURLOC }) s.DrawWhere(x.side, h =>
                    D[h.card].Is(race));
            });
            Card("TLC_987").AimsWhen((s, side) => s.p[side].k[Quested] > 0)
                .OnPlay((s, x) => { if (x.target != 0 && s.p[x.side].k[Quested] > 0) s.Hurt(x, x.target, 3); });
            // Sheltered Survivor: a hand card goes back as a fresh one, then a draw.
            Card("CATA_721").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l); else s.Draw(x.side);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at >= 0)
                {
                    var h = s.p[x.side].h[at];
                    s.RemoveHand(x.side, at);
                    s.IntoDeck(x.side, new Held { id = h.id, card = h.card, fix = -1, st = (ushort)(h.st & (Held.START | Held.NEW)) });
                    s.Join(x.side);
                }
                var q = s.p[x.side];
                for (int k = q.nd - 1; k > 0; k--)
                {
                    int j = s.Roll(k + 1);
                    (q.d[k], q.d[j]) = (q.d[j], q.d[k]);
                }   // the engine shuffles the whole deck
                s.Draw(x.side);
            });
            Card("EDR_971").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                s.Mend(x, Sim.Hero(x.side), 3);
                s.Mend(x, Sim.Hero(1 - x.side), 3);
            });
            Card("TIME_038").OnPlay((s, x) =>
            {
                for (int i = 0; i < 2 && s.Room(x.side) > 0; i++)
                {
                    short c = s.Random(new OfflinePoolFilter(PoolScope.Standard, PoolClassMode.Any, type: CardType.MINION,
                        rarity: Rarity.LEGENDARY), x.side, x.card);
                    if (c > 0) s.Summon(x.side, c, s.Right(x) + i);
                }
            });

            // Choices and odd ones.
            Card("TLC_461").OnPlay((s, x) =>
            {
                int m = s.p[x.side].mana;
                s.Discover(x, s.Pool(OfflinePoolFilter.Discover(minCost: m, maxCost: m), x.side, x.card));
            });
            // With both branches at once: Mage first, then Druid. A single branch picks under the parent's name too.
            Card("EDR_872").OnCast((s, x) => Spark(s, x, CardClass.MAGE))
                .OnPick((s, x, i) => { s.Take(x, i); if (x.sub <= 0 && x.stage == 0) { x.stage = 1; Spark(s, x, CardClass.DRUID); } });
            Card("EDR_872A").OnCast((s, x) => Spark(s, x, CardClass.MAGE));
            Card("EDR_872B").OnCast((s, x) => Spark(s, x, CardClass.DRUID));
            // Q'onzu: the spell, then where it goes.
            Card("EDR_517").OnPlay((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card)))
                .OnPick((s, x, i) =>
                {
                    if (x.stage == 0) { x.n = s.pick[i]; s.Ask(x, 1, Of("EDR_517A"), Of("EDR_517B")); }
                else if (s.pick[i] == Of("EDR_517A")) s.ToHand(x.side, (short)x.n);
                else s.IntoDeck(1 - x.side, Sim.Fresh((short)x.n), true);
                });
            Card("EDR_517A").Done();
            Card("EDR_517B").Done();
        }

        private static void Leylines()
        {
            Card("MEND_506").OnPlay((s, x) => s.p[x.side].k[Hard.Stronger]++);
            Card("MEND_501").OnPlay((s, x) => s.p[x.side].k[Hard.Cheaper]++)
                .OnDeath((s, x) => { int k = s.Roll(3); s.ToHand(x.side, Of(k == 0 ? "MEND_500" : k == 1 ? "MEND_502" : "MEND_504")); });
            Card("MEND_503").OnPlay((s, x) => s.p[x.side].k[Hard.Again]++);
        }

        private static void Spark(Sim s, Ctx x, CardClass of) =>
            s.Discover(x, s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: of, type: CardType.SPELL), x.side,
            x.card), x.stage);

        private static void Alter(Sim s, Ctx x) => s.Discover(x,
            s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 1, scope: PoolScope.Past), x.side, x.card), x.stage);

        private static int Age(SabberStoneCore.Model.Entities.IEntity e)
        {
            // Smoldering Grove: the owner turns it has already stayed through (the engine's SmolderingStrength.Magnitude - 1).
            if (!(e is SabberStoneCore.Model.Entities.IPlayable p) || p.Zone?.Type != Zone.HAND) return 0;
            var q = p.Game.HistoryFacts.Query;
            var entry = Bridge.Entry(q, p.Id);
            int me = p.Controller.Id;
            if (entry == null || entry.Turn == p.Game.Turn) return 0;
            int turns = q.OwnerTurnsStartedWhileHolding(p.Id, me);
            if (entry.ActiveControllerId == me && q.TurnsTaken(me) > turns) turns++;   // not dealt before the first turn
            if (p.Game.CurrentPlayer.Id == me) turns--;
            return Bits.Clamp(turns, 0, 2);
        }

        private static void Key(Sim s, Ctx x)
        {
            if (!s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card)) || x.auto) return;
            var l = new short[s.npick + 1];
            Array.Copy(s.pick, l, s.npick);
            l[s.npick] = Of("JAIL_319t");
            s.Ask(x, 0, l);
        }
    }
}
