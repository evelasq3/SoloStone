namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Today's Death Knight and the shared cards of the set's end.
    internal static class PoolDk
    {
        private static short Id(string id) => Of(id) is var i && i > 0 ? i : throw new ArgumentException(id);
        private static Def Card(string id) => D[Id(id)];

        static PoolDk() { }     // the counters below must exist before the first position is read
        // "friendly Undead died after your last turn"
        private static readonly int UndeadDied = K.New("undead died since own last turn", K.OwnEnd, (g, c) =>
            g.HistoryFacts.Query.Deaths(g.HistoryFacts.Query.SincePreviousTurnEnded(c.Id))
            .Any(f => f.ControllerId == c.Id && (f.Races.Contains(Race.UNDEAD) || f.Races.Contains(Race.ALL))) ? 1 : 0);
        private static readonly int Took = K.New("hero took damage this turn", K.Turn, (g, c) =>
            g.HistoryFacts.Query.HeroTookDamage(c.Id, g.HistoryFacts.Query.ThisTurn) ? 1 : 0);
        private static readonly int Changed = K.New("hero health changed this turn", K.Turn, (g, c) =>
            g.HistoryFacts.Query.HeroHealthChanged(c.Id, g.HistoryFacts.Query.ThisTurn) ? 1 : 0);
        private static readonly int StartHp = K.New("hero health as the turn began", K.Game, (g, c) =>
        {
            foreach (var f in g.HistoryFacts.Query.HealthChanges(g.HistoryFacts.Query.ThisTurn))
                if (f.ControllerId == c.Id) return f.OldHealth;
            return c.Hero.Health;
        });
        private static bool HealthChanged(Sim s, int side) => s.p[side].k[Changed] != 0 || s.p[side].hp != s.p[side].k[StartHp];

        /// Removes and returns a random living entry.
        private static int Pull(Sim s, ref Ids l) { int i = s.Roll(l.n), id = l[i]; l.RemoveAt(i); return id; }
        /// `count` different random living enemies, hit in one wave.
        private static void HitSome(Sim s, Ctx x, int count, int n)
        {
            var l = s.Living(s.Foes(x.side));
            var hit = new Ids();
            while (l.Any && hit.n < count) hit.Add(Pull(s, ref l));
            s.HurtAll(x, hit, n);
        }
        private static int SpendUpTo(Sim s, int side, int n)
        {
            n = Math.Min(n, s.p[side].k[K.Corpses]);
            if (n > 0) s.SpendCorpses(side, n);
            return Math.Max(0, n);
        }
        private static void SummonRandom(Sim s, Ctx x, in OfflinePoolFilter f)
        {
            if (s.Room(x.side) == 0) return;
            short c = s.Random(f, x.side, x.card);
            if (c > 0) s.Summon(x.side, c);
        }

        internal static void Register()
        {
            Library.Rule(Ev.TurnStart, (s, x, e) => { for (int i = 0; i < 2; i++) s.p[i].k[StartHp] = s.p[i].hp; });
            Library.Rule(Ev.Death, (s, x, e) => { if (D[e.card].Is(UNDEAD) || D[e.card].Is(ALL)) s.p[e.side].k[UndeadDied] = 1; });
            Library.Rule(Ev.Damage, (s, x, e) =>
            {
                if (e.who >= 0) return;
                var q = s.p[e.side];
                q.k[Took] = 1;
                if (q.hp != q.k[StartHp]) q.k[Changed] = 1;
            });
            Library.Rule(Ev.Heal, (s, x, e) => { if (e.who < 0) s.p[e.side].k[Changed] = 1; });
            // paid with Health
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (e.n > 0 && D[e.card].Pay == 1) s.p[e.side].k[Changed] = 1;
                for (int i = 0; i < 2; i++) if (s.p[i].hp != s.p[i].k[StartHp]) s.p[i].k[Changed] = 1;
            });
            Spells();
            Discovers();
            Minions();
            Weapons();
            Plague();
        }

        private static void Spells()
        {
            // Consumption: two different minions at once; a draw for each that died.
            Card("CORE_CATA_007").OnCast((s, x) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                var hit = new Ids();
                while (l.Any && hit.n < 2) hit.Add(Pull(s, ref l));
                s.ZapAll(x, hit, 3);
                int n = 0;
                foreach (int id in hit) if (!s.Alive(id)) n++;
                s.Settle();
                if (s.winner < 0) s.Draw(x.side, n);
            });
            Card("CORE_RLK_087").OnCast((s, x) =>
            {
                int best = -1, n = 0, at = 0;
                foreach (int id in s.Living(s.Mins(1 - x.side)))
                {
                    int a = s.AtkOf(id);
                    if (a > best) { best = a; n = 0; }
                    if (a == best && s.Roll(++n) == 0) at = id;
                }
                if (at != 0) s.Destroy(at);
            });
            // Tomb Guardians.
            short zombie = Id("RLK_118t3");
            D[zombie].Done();
            Card("CORE_RLK_118").OnCast((s, x) =>
            {
                int a = s.Summon(x.side, zombie), b = s.Summon(x.side, zombie);
                if (!s.SpendCorpses(x.side, 4)) return;
                if (a != 0) s.Key(a, REBORN);
                if (b != 0) s.Key(b, REBORN);
            });
            Card("CORE_RLK_712").OnCast((s, x) =>
            {
                int times = s.SpendCorpses(x.side, 2) ? 2 : 1;
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION)
                {
                    q.h[i].atk += (short)times;
                    q.h[i].hp += (short)times;
                }
            });
            // Corpse Farm.
            Card("CORE_WW_374").OnCast((s, x) =>
            {
                int n = SpendUpTo(s, x.side, 8);
                SummonRandom(s, x, OfflinePoolFilter.Random(type: CardType.MINION, minCost: n, maxCost: n));
            });
            Card("EDR_817").OnCast((s, x) =>
            {
                s.Draw(x.side, 2);
                short leech = Of("EDR_810t");
                s.Summon(x.side, leech);
                s.Summon(x.side, leech);
            });
            // Bone Flurry: one point after another, deaths in between.
            Card("JAIL_445").OnCast((s, x) =>
            {
                for (int burst = 0; burst < 2; burst++)
                {
                    if (burst == 1 && s.p[x.side].k[K.Died] == 0) break;
                    for (int i = s.Boost(x, 3); i > 0 && s.winner < 0; i--)
                    {
                        var l = s.Living(s.Foes(x.side));
                        if (!l.Any) break;
                        s.Hurt(x, s.Any(l), 1);
                        s.Settle();
                    }
                }
            });
            Card("TIME_611").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                var l = s.Living(s.Mins(1 - x.side));
                for (int i = 0; i < 2 && l.Any; i++) s.Freeze(Pull(s, ref l));
            });
            // Forgotten Millennium.
            var undead = OfflinePoolFilter.Random(type: CardType.MINION, race: Race.UNDEAD);
            Card("TIME_615").OnCast((s, x) =>
            {
                for (int n = Side.HandMax - s.p[x.side].nh; n > 0; n--)
                {
                    short c = s.Random(undead, x.side, x.card, PoolDestination.Hand);
                    if (c == 0) continue;
                    var h = Sim.Fresh(c);
                    if (D[c].Pay == 0) h.st |= Held.PAYHP;
                    s.ToHand(x.side, h);
                }
            });
            // Wave of Tar: the tax is an aura of the spell, lasting through the enemy's turn.
            short tax = Id("TLC_439e2"), wave = Id("TLC_439");
            D[wave].OnCast((s, x) => { s.ZapAll(x, s.Mins(1 - x.side), 2); s.AddFx(x.side, tax); });
            D[tax].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side != x.side && h.card > 0 && D[h.card].Type == Def.MINION
                ? cost + 2 : cost)
                .On(Ev.TurnEnd, (s, x, e) => { if (e.side != x.side) s.EndFx(x); });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                int wanted = c == g.CurrentPlayer ? g.Turn : g.Turn - 1;
                foreach (var f in g.HistoryFacts.Query.Casts())
                    if (f.ControllerId == c.Id && f.Turn == wanted && f.DefinitionKnown && f.Outcome == HistoryCastOutcome.Completed
                        && f.DbfId == Cards.FromId("TLC_439").AssetId && side.nx < Side.FxMax)
                        side.fx[side.nx++] = new Fx { code = tax, id = f.EntityId, order = f.EntityId };
            });
            // Cryosleep. Kindred: a Frost spell was played on the last own turn.
            Card("TLC_440").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                bool kin = false;
                for (int i = q.lastAt; i < q.turnAt; i++) { var d = D[q.play[i]]; kin |= d.Type == Def.SPELL && d.School == FROST; }
                s.Zap(x, x.target, 4);
                s.Draw(x.side);
                if (kin) s.Draw(x.side);
            });
            Card("RLK_024").OnCast((s, x) => s.Zap(x, x.target, 6));
            // Anti-Magic Shell (its enchantment is only stats and Elusive).
            Card("RLK_048").OnCast((s, x) => { foreach (int id in s.Mins(x.side)) s.Buff(id, 1, 1, ELUSIVE); });
            short riser = Id("RLK_008t");
            D[riser].Done();
            Card("RLK_060").OnCast((s, x) =>
            {
                for (int n = SpendUpTo(s, x.side, Math.Min(5, s.Room(x.side))); n > 0; n--) s.Summon(x.side,
                    riser);
            });
            Card("RLK_709").OnCast((s, x) => { s.ZapAll(x, s.Foes(x.side), 2); s.Draw(x.side); });
            // Bygone Echoes.
            var four = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4);
            Card("END_005").OnCast((s, x) =>
            {
                SummonRandom(s, x, four);
                if (s.SpendCorpses(x.side, 4)) SummonRandom(s, x, four);
                if (x.outcast) SummonRandom(s, x, four);
            });
            Card("END_014").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                if (x.target < 0 ? s.p[-1 - x.target].hp > 0 : s.Alive(x.target)) return;
                var l = s.Living(s.Mins(x.side));
                if (l.Any) s.Buff(s.Any(l), 3, 3);
            });
        }

        private static void Discovers()
        {
            var anySpell = OfflinePoolFilter.Discover(type: CardType.SPELL);
            Card("CORE_CATA_009").OnCast((s, x) => { s.Freeze(x.target); s.Discover(x, s.Pool(anySpell, x.side, x.card)); });
            Card("TIME_612").OnCast((s, x) => s.Discover(x, s.Pool(anySpell, x.side, x.card)));
            var frostRune = OfflinePoolFilter.Random(keyword: (Tag)2197);
            Card("RLK_025").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                if (s.Alive(x.target)) return;
                s.Destroy(x.target);       // it stays on the board while the question is open, but cannot act
                s.Discover(x, s.Pool(frostRune, x.side, x.card));
            });
            // Story of Umbra.
            var rattler = OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 5, keyword: Tag.DEATHRATTLE);
            Card("DINO_415").OnCast((s, x) => s.Discover(x, s.Pool(rattler, x.side, x.card, PoolDestination.Summon)))
                .OnPick((s, x, i) => { int id = s.Summon(x.side, s.pick[i]); if (id != 0) s.TriggerRattle(id); });
            // Rite of Atrocity: with 2 Corpses the offers carry Dark Gifts, and taking one pays.
            var kin = OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.UNDEAD);
            Card("EDR_811").OnCast((s, x) => s.Discover(x, s.Pool(kin, x.side, x.card), gifts: s.p[x.side].k[K.Corpses] >= 2))
                .OnPick((s, x, i) => { bool gift = s.pickGift[i] != 0; s.Take(x, i); if (gift) s.SpendCorpses(x.side, 2); });
            var minion = OfflinePoolFilter.Discover(type: CardType.MINION);
            Card("FIR_900").OnCast((s, x) => s.Discover(x, s.Pool(minion, x.side, x.card), gifts: true))
                .OnPick((s, x, i) => s.Take(x, i, -2));
            // Blood Clone.
            var fives = OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 5, maxCost: 5);
            Card("JAIL_451").OnCast((s, x) => s.Discover(x, s.Pool(fives, x.side, x.card))).OnPick((s, x, i) =>
            {
                short c = s.pick[i];
                s.Take(x, i);
                if (s.SpendCorpses(x.side, 5)) s.Summon(x.side, c);
            });
            // Paleomancy: with 5 Corpses all three offers come, without a question.
            var undead = OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.UNDEAD);
            Card("TLC_434").OnCast((s, x) =>
            {
                var pool = s.Pool(undead, x.side, x.card);
                if (s.p[x.side].k[K.Corpses] < 5) { s.Discover(x, pool); return; }
                var ask = x;
                ask.auto = false;
                if (!s.Discover(ask, pool)) return;
                int n = s.npick;
                short a = s.pick[0], b = s.pick[1], c = s.pick[2];
                s.npick = 0;
                s.SpendCorpses(x.side, 5);
                for (int i = 0; i < n; i++) s.Fire(new Evt { ev = Ev.Discover, side = x.side, srcCard = x.card });
                s.ToHand(x.side, a);
                if (n > 1) s.ToHand(x.side, b);
                if (n > 2) s.ToHand(x.side, c);
            });
            // Crypt Map: if the chosen card is played this turn, a second pick among the other two.
            short later = Id("TLC_435e"), map = Id("TLC_435");
            D[map].OnCast((s, x) => s.Discover(x, s.Pool(frostRune, x.side, x.card))).OnPick((s, x, i) =>
            {
                int others = 0, k = 0;
                for (int j = 0; j < 3; j++)
                    if (j != i) others |= s.pick[j] << 16 * k++;      // npick is 0 by now, the offers are still there
                int n = s.Take(x, i);
                if (n != 0 && others != 0) s.AddFx(x.side, later, d: n, d2: others);
            });
            D[later].ThisTurn().On(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nx; i++) if (q.fx[i].id == x.id)
                {
                    if (q.fx[i].d != e.who) return;
                    short a = (short)q.fx[i].d2, b = (short)(q.fx[i].d2 >> 16);
                    s.RemoveFxAt(x.side, i);
                    var ask = x;
                    ask.auto = false;
                    if (b > 0) s.Ask(ask, 0, a, b); else s.Ask(ask, 0, a);
                    return;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (c.AppliedEnchantments == null || !see) return;
                foreach (var e in c.AppliedEnchantments)
                {
                    if (e.Card.Id != "TLC_435e") continue;
                    int first = e[Tag.TAG_SCRIPT_DATA_NUM_2], second = e[Tag.TAG_SCRIPT_DATA_ENT_1];
                    for (int i = 0; i < side.nx; i++) if (side.fx[i].id == e.Id)
                    {
                        side.fx[i].d = e[Tag.TAG_SCRIPT_DATA_NUM_1];
                        side.fx[i].d2 = (first > 0 ? Of(g.IdEntityDic[first].Card) : 0)
                            | (second > 0 ? Of(g.IdEntityDic[second].Card) << 16 : 0);
                    }
                }
            });
        }

        private static void Minions()
        {
            // Gruesome Nightmare: a minion in hand or on the board (itself too) gets this minion's Attack.
            Card("CATA_161").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) l.Add(q.h[i].id);
                foreach (int id in s.Living(s.Mins(x.side))) l.Add(id);
                var c = x;
                c.n = s.On(x.id) ? s.M(x.id).Attack : D[x.card].Atk;
                if (l.Any) s.AskIds(c, 0, l);
            }).OnPick((s, x, i) =>
            {
                int id = s.pickId[i], n = s.On(x.id) ? s.M(x.id).Attack : x.n;
                if (s.On(id)) s.Buff(id, n, 0); else if (s.HandSlot(x.side, id) >= 0) s.H(x.side, id).atk += (short)n;
            });
            // Blackwing Experiment: d of the spell is the Attack it died with.
            short breath = Id("CATA_464t");
            Card("CATA_464").OnDeath((s, x) =>
            {
                var h = Sim.Fresh(breath);
                h.d = s.On(x.id) ? s.M(x.id).Attack : s.corpse.id == x.id ? s.corpse.Attack : D[x.card].Atk;
                s.ToHand(x.side, h);
            });
            D[breath].Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]).OnCast((s, x) => s.Zap(x, x.target, x.held.d));
            Card("CATA_469").On(Ev.Attack, (s, x, e) => { if (e.who == x.id && s.cur == x.side) s.Refill(x.side, s.AtkOf(x.id)); });
            // Death Metal Knight: paid with Health once the hero was healed this turn (the turn's end takes it back).
            short metal = Id("CORE_ETC_523");
            Library.TurnEnds.Add((s, _) =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card == metal) q.d[i].st &= unchecked((ushort)~Held.PAYHP);
                }
            });
            D[metal].InDeck(Ev.Heal, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Dk(x.side, x.id).st |= Held.PAYHP; })
                .InHand(Ev.Heal, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.H(x.side, x.id).st |= Held.PAYHP; })
                .InHand(Ev.HandAdd, (s, x, e) => { if (e.who == x.id && s.p[x.side].k[K.Healed] > 0) s.H(x.side, x.id).st |= Held.PAYHP; });
            Card("CORE_RLK_083").On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side) HitSome(s, x, 2, 1); });
            var unholy = OfflinePoolFilter.Random(keyword: Tag.COST_UNHOLY);
            Card("CORE_RLK_116").OnPlay((s, x) => { if (s.p[x.side].k[UndeadDied] != 0) s.Discover(x, s.Pool(unholy, x.side, x.card)); });
            Card("CORE_RLK_121").On(Ev.Death, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id
                    && (D[e.card].Is(UNDEAD) || D[e.card].Is(ALL))) s.Draw(x.side);
            });
            Card("CORE_RLK_505").OnPlay((s, x) =>
            {
                for (int n = SpendUpTo(s, x.side, 5); n > 0 && s.winner < 0; n--) HitSome(s, x, 1, 2);
            });
            short footman = Id("RLK_061t");
            Card("CORE_RLK_506").OnPlay((s, x) =>
            {
                for (int n = SpendUpTo(s, x.side, Math.Min(6, s.Room(x.side))); n > 0; n--)
                    s.Summon(x.side, footman);
            });
            Card("CORE_RLK_745").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.Alive(x.id) || s.Room(x.side) == 0 || !s.SpendCorpses(x.side, 4)) return;
                s.Copy(x.id, x.side, Math.Min(s.SlotOf(x.id) + 1, s.p[x.side].nb));
            });
            // Hollow Direhorn.
            Card("DINO_416").On(Ev.Death, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || !s.Alive(x.id) || !s.SpendCorpses(x.side, 3)) return;
                ref Min m = ref s.M(x.id);
                m.fl = m.fl & ~WASREBORN | REBORN;
            });
            // Hideous Husk (the Leech is written with Infested Breath).
            Card("EDR_810").OnPlay((s, x) =>
            {
                if (!s.On(x.id)) return;
                short leech = Of("EDR_810t");
                s.Summon(x.side, leech, s.SlotOf(x.id));
                if (s.On(x.id)) s.Summon(x.side, leech, s.SlotOf(x.id) + 1);
            });
            Card("EDR_815").On(Ev.AfterSummon, (s, x, e) =>
            {
                if (e.side != x.side && s.Alive(e.who)
                    && s.SpendCorpses(x.side, 2)) s.Hurt(x, e.who, 3);
            });
            // Nythendra: as many Beetles as its Attack; at the start of your turn what is left becomes one again.
            short nyth = Id("EDR_818"), beetle = Id("EDR_818t");
            D[nyth].OnDeath((s, x) =>
            {
                int n = s.On(x.id) ? s.M(x.id).Attack : s.corpse.id == x.id ? s.corpse.Attack : D[nyth].Atk;
                n = Math.Min(n, s.Room(x.side));
                for (int i = 0, at = Math.Min(s.Right(x), s.p[x.side].nb); i < n; i++) s.Summon(x.side, beetle, at + i);
            });
            D[beetle].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nb; i++) if (q.b[i].card == beetle && q.b[i].Here) { if (at < 0) at = i; n++; }
                if (n == 0) return;
                for (int i = q.nb - 1; i >= 0; i--) if (q.b[i].card == beetle && q.b[i].Here) s.Vanish(q.b[i].id);
                s.Summon(x.side, nyth, at, atk: n, hp: n);
            });
            short brood = Id("FIR_901t");
            Card("FIR_901").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool held = false;
                for (int i = 0; i < q.nh; i++) held |= q.h[i].Is(Held.GIFTED) && q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.MINION;
                if (!held) return;
                int at = s.Right(x);
                for (int i = 0; i < 2; i++) s.Summon(x.side, brood, Math.Min(at + i, q.nb));
            });
            // Volcoross: a choice among the sizes that can be paid.
            short ten = Id("FIR_951t2"), twenty = Id("FIR_951t3"), thirty = Id("FIR_951t4");
            D[ten].Done();
            D[twenty].Done();
            D[thirty].Done();
            Card("FIR_951").OnPlay((s, x) =>
            {
                int have = s.p[x.side].k[K.Corpses];
                if (have >= 30) s.Ask(x, 0, ten, twenty, thirty); else if (have >= 20) s.Ask(x, 0, ten, twenty);
                    else if (have >= 10) s.Ask(x, 0, ten);
            }).OnPick((s, x, i) =>
            {
                int n = s.pick[i] == ten ? 10 : s.pick[i] == twenty ? 20 : 30;
                if (s.On(x.id) && s.SpendCorpses(x.side, n)) s.Buff(x.id, n, n);
            });
            // Cryofrozen Champion.
            var legend = OfflinePoolFilter.Random(type: CardType.MINION, rarity: Rarity.LEGENDARY);
            Card("TIME_613").OnDeath((s, x) =>
            {
                short c = s.Random(legend, x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -1);
            });
            Card("TIME_614").AimsWhen(HealthChanged).OnPlay((s,
                x) => { if (x.target != 0 && HealthChanged(s, x.side)) s.Hurt(x, x.target, 6); });
            Card("TLC_401").OnDeath((s, x) => HitSome(s, x, 3, 6));
            // High Cultist Herenn: two Deathrattle minions out of the deck; the first attacks the second.
            Card("TLC_810").OnPlay((s, x) =>
            {
                int a = 0, b = 0;
                for (int k = 0; k < 2 && s.Room(x.side) > 0 && s.winner < 0; k++)
                {
                    var q = s.p[x.side];
                    int n = 0, at = -1;
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION && D[q.d[i].card].HasRattle
                        && s.Roll(++n) == 0) at = i;
                    if (at < 0) break;
                    var h = q.d[at];
                    s.RemoveDeck(x.side, at);
                    int id = s.Put(x.side, s.Body(h.card, h), Math.Min(s.Right(x) + k, q.nb));
                    if (k == 0) a = id; else b = id;
                    s.Settle();
                }
                if (a != 0 && b != 0 && s.Alive(a) && s.Alive(b) && s.M(a).Here && s.M(b).Here) s.Fight(a, b, false);
            });
            // Thassarian.
            Card("RLK_223").OnPlay((s, x) => HitSome(s, x, 1, 2)).OnDeath((s, x) => HitSome(s, x, 1, 2));
            Card("RLK_511").OnDeath((s, x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL && D[h.card].School == FROST));
            // Gnome Muncher.
            Card("RLK_720").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.Alive(x.id)) return;
                int low = int.MaxValue, n = 0, who = 0;
                foreach (int id in s.Living(s.Foes(x.side)))
                {
                    int hp = s.HpOf(id);
                    if (hp < low) { low = hp; n = 0; }
                    if (hp == low && s.Roll(++n) == 0) who = id;
                }
                if (who != 0) s.Fight(x.id, who, false);
            });
            // Skeletal Sidekick.
            Card("RLK_958").OnPlay((s, x) => { if (x.target != 0) s.Buff(x.target, 2, 0); });
            short dagger = Id("CS2_082");
            Card("END_002").OnDeath((s, x) => { var q = s.p[x.side]; if (q.wCard > 0) q.wAtk += 2; else s.Equip(x.side, dagger); });
            Card("END_019").OnPlay((s, x) => { if (s.p[x.side].k[Took] != 0) s.Buff(x.id, 3, 3); });
            Card("END_026").On(Ev.AfterCast, (s, x, e) => { if (e.side == x.side && e.other > 0) s.Draw(x.side); });
            var shadow = OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 6);
            Card("END_029").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                short c = s.Random(shadow, x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });
            // Winged Aberration.
            Card("END_032").OnCombo((s, x) =>
            {
                s.Overload(x.side, 2);
                s.BuffTurn(x.id, 0, IMMUNE);
                if (s.On(x.id)) s.Key(x.id, WINDFURY);
            });
        }

        private static void Weapons()
        {
            // Frostmourne: what it killed waits in the bag until the weapon breaks.
            short mourne = Id("CORE_RLK_086");
            D[mourne].On(Ev.Dealt, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side) || e.card != mourne || s.cur != x.side || e.other <= 0 || !s.On(e.other)
                    || s.Alive(e.other)) return;
                var m = s.M(e.other);
                if (!m.Minion) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nbag; i++) if (q.bagOf[i] == mourne && q.bag[i].id == e.other) return;
                s.Bag(x.side, mourne, new Held { id = e.other, card = m.card, fix = -1, d2 = Library.Tiered(m.card) ? m.d2 : 0 });
            }).OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nbag; )
                {
                    if (q.bagOf[i] != mourne) { i++; continue; }
                    var h = s.Unbag(x.side, i);
                    if (s.Room(x.side) > 0) s.Summon(x.side, h.card, tier: h.d2);
                }
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    if (q.wCard != mourne) for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == mourne) s.Unbag(side, i);
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                var w = c.Hero.Weapon;
                if (w == null || w.Card.Id != "CORE_RLK_086") return;
                foreach (var q in SabberStoneCore.Actions.PayloadRules.Entries(w, 31405))
                    if (side.nbag < Side.DeckMax)
                    {
                        var p = (SabberStoneCore.Model.Entities.IPlayable)q;
                        side.bagOf[side.nbag] = mourne;
                        side.bag[side.nbag++] = new Held { id = p.Id, card = Of(p.Card.Id), fix = -1 };
                    }
            });
            // Grotesque Runeblade: the runes of the card played before it.
            var unholy = new bool[N];
            var blood = new bool[N];
            for (int i = 1; i < N; i++)
            {
                var c = Cards.FromId(D[i].Id);
                if (c != null) { unholy[i] = c[(Tag)2198] > 0; blood[i] = c[(Tag)2196] > 0; }
            }
            Card("EDR_812").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nplay < 2 || q.wCard != x.card) return;
                short before = q.play[q.nplay - 2];
                if (unholy[before]) q.wAtk++;
                if (blood[before]) q.wDur++;
            });
        }

        /// Disguised Doctor, The Living Plague and their Blights.
        private static void Plague()
        {
            short blight = Id("JAIL_443t");
            D[blight].OnCast((s, x) => s.Hurt(x, Sim.Hero(x.side), 2))
                .OnDrawn((s, x) => { s.Hurt(x, Sim.Hero(x.side), 2); if (s.p[x.side].hp > 0) s.Draw(x.side); });
            Card("JAIL_442").OnDeath((s, x) => s.IntoDeck(x.side, blight, 4));
            Card("JAIL_442a").Done();
            Card("JAIL_442b").Done();
            Sim.BeforeAny = true;
            Card("JAIL_443").On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.who >= 0 || e.src != x.id) return;
                int n = s.amount;
                s.amount = 0;
                for (int i = 0; i < n; i++) s.IntoDeck(-1 - e.who, Sim.Fresh(blight), by: x.side);
            });
        }
    }
}
