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

    /// Druid and Mage cards of today's pool.
    internal static class PoolDruidMage
    {
        private static short Id(string id) => Of(id) is var i && i > 0 ? i : throw new ArgumentException(id);
        private static Def Card(string id) => D[Id(id)];
        private static OfflinePoolFilter Minions(int cost) => OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost);
        private static void SummonRandom(Sim s, Ctx x, in OfflinePoolFilter filter, int at = -1, ulong keys = 0)
        {
            short c = s.Random(filter, x.side, x.card);
            if (c > 0) s.Summon(x.side, c, at, keys: keys);
        }

        // Spell damage dealt this turn: every victim, armor and overkill included.
        private static readonly int SpellDamage = K.New("spell damage this turn", K.Turn, (g, c) =>
            g.HistoryFacts.Query.SpellDamageAmount(c.Id, g.HistoryFacts.Query.ThisTurn));

        internal static void Register()
        {
            MageSpells();
            MageMinions();
            DruidSpells();
            DruidMinions();
            TaughtSpells();
        }

        private static void MageSpells()
        {
            // Spellweaver's Brilliance.
            Library.Rule(Ev.Damage, (s, x, e) =>
            {
                if (e.n > 0 && e.srcCard > 0 && D[e.srcCard].Type == Def.SPELL) s.p[e.other].k[SpellDamage] += e.n;
            });
            Card("CATA_452").WithCost((Sim s, int side, ref Held h) => -s.p[side].k[SpellDamage])
                .OnCast((s, x) => s.Summon(x.side, Id("CATA_452t")));
            Card("CATA_452t").Done();
            // Sindragosa's Triumph: the excess is counted against the Health before the hit.
            Card("CATA_978").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int excess = Math.Max(0, s.Boost(x, 8) - s.HpOf(x.target));
                s.Zap(x, x.target, 8);
                var q = s.p[x.side];
                if (excess > 0 && q.nh > 0) q.h[s.Roll(q.nh)].mod -= (sbyte)Math.Min(excess, 100);
            });
            Card("CATA_978e").Done();
            Card("CORE_CS2_024").OnCast((s, x) => { s.Zap(x, x.target, 3); s.Freeze(x.target); });
            Card("CORE_CS2_029").OnCast((s, x) => s.Zap(x, x.target, 6));
            Card("CS2_029").OnCast((s, x) => s.Zap(x, x.target, 6));
            Card("CORE_CS2_032").OnCast((s, x) => s.ZapAll(x, s.Mins(1 - x.side), 5));

            // Tribute Dance: the target becomes a copy of a second minion.
            var dance = Card("DINO_414");
            dance.If((s, side) => Dancers(s, side, 0).n >= 2).OnCast((s, x) =>
            {
                var l = Dancers(s, x.side, x.target);
                if (s.On(x.target) && l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => Become(s, x.target, s.pickId[i]));

            // Divination.
            short[] wisps = new[] { "CS2_231", "CORE_CS2_231", "OG_195c", "GIL_553t", "GILA_BOSS_55t", "EDR_851t" }.Select(w => Of(w))
                .Where(w => w > 0).ToArray();
            var divination = Card("EDR_804");
            divination.Aims(divination.Aim, (s, side, id) => id > 0 && Array.IndexOf(wisps, s.M(id).card) >= 0)
                .OnCast((s, x) =>
                {
                    if (!s.On(x.target) || s.SideOf(x.target) != x.side) return;
                    s.Destroy(x.target);
                    s.Settle();
                    if (s.winner < 0) s.Draw(x.side, 3);
                });

            // Stellar Balance: a Moonfire and a Starfire that carry Spell Damage +1.
            short stellar = Id("EDR_874e");
            D[stellar].Keep();
            Card("EDR_874").OnCast((s, x) =>
            {
                foreach (string id in new[] { "CS2_008", "EX1_173" }) { var h = Sim.Fresh(Id(id)); h.Gain(stellar); s.ToHand(x.side, h); }
            });
            Library.Multipliers.Add((s, x, n) =>
            {
                if (x.held.card > 0 && x.held.card == x.card) for (int i = 0; i < 3; i++) if (x.held.E(i).code == stellar) n++;
                return n;
            });
            Card("CS2_008").OnCast((s, x) => s.Zap(x, x.target, 1));
            Card("EX1_173").OnCast((s, x) => { s.Zap(x, x.target, 5); s.Settle(); if (s.winner < 0) s.Draw(x.side); });

            Card("EDR_941").OnCast((s, x) => s.Zap(x, x.target, 1 + s.p[x.side].ndead));

            // Scorching Winds: a second hit only when a Fire spell was discarded and the target still stands.
            var fire = new Lazy<bool[]>(() =>
            {
                var old = new System.Collections.Generic.HashSet<int> { 286, 315, 394, 585, 864, 950, 974, 1004, 1087, 1640, 1927, 2284,
                    2289, 2323, 2330, 2359, 2432, 2480, 2539, 2541, 2678, 2864, 2874, 2997, 25271, 25396, 25401, 38413, 38935, 39715,
                    39747, 39854, 40005, 40066, 40297, 40316, 40317, 40498, 40500, 40545, 40546, 40938, 41151, 41159, 41690, 41878, 43407,
                    43411, 43412, 43414, 45271, 46286, 46425, 46437, 46715, 46953, 47251, 47414, 48393, 48824, 49333, 50086, 50120, 50122,
                    51161, 51371, 51530, 52703, 53823, 54429, 55101, 55250, 55276, 55858, 55859, 55860, 55861, 55935, 56170, 56173, 57316,
                    57483, 57484, 58970, 69501, 69502 };
                var l = new bool[N];
                for (int i = 1; i < N; i++)
                    if (D[i].Type == Def.SPELL) l[i] = D[i].School == FIRE || Cards.FromId(D[i].Id) is { } c && old.Contains(c.AssetId);
                return l;
            });
            Card("FIR_910").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                var q = s.p[x.side];
                int n = 0, at = -1;
                var burns = fire.Value;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && burns[q.h[i].card] && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                s.Discard(x.side, at);
                if (s.winner < 0 && (x.target < 0 || s.Alive(x.target))) s.Zap(x, x.target, 3);
            });

            // Semi-Stable Portal.
            Card("TIME_000").OnCast((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION), x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -3);
            });
            Card("TIME_000ta").Done();
            Card("TIME_000tb").Done();

            // Anomalize: the two bodies' numbers are dealt out anew, leaving as few dead and as few unchanged as can be.
            Card("TIME_859").OnCast((s, x) =>
            {
                int first = 0, second = 0;
                for (int k = 0; k < 2; k++)
                {
                    short c = s.Random(Minions(k == 0 ? 10 : 1), x.side, x.card);
                    if (c == 0) continue;
                    int id = s.Summon(x.side, c);
                    if (id != 0)
                    {
                        if (first == 0) first = id;
                        else second = id;
                    }
                    s.Settle();
                    if (s.winner >= 0) return;
                }
                if (second != 0 && !s.On(second)) second = 0;
                if (first != 0 && !s.On(first)) { first = second; second = 0; }
                if (first == 0) return;
                Scramble(s, second == 0 ? new[] { first } : new[] { first, second });
                s.Settle();
            });
            Card("TIME_859e").Done();

            // Unearthed Artifacts.
            // Mage's own counter (MageCards), looked up once it exists.
            int found = -1;
            Card("TLC_462").OnCast((s, x) =>
            {
                if (found < 0) found = Array.IndexOf(K.Name, "discovered this turn");
                SummonRandom(s, x, Minions(found >= 0 && s.p[x.side].k[found] > 0 ? 4 : 2));
            });
        }

        /// The minions Tribute Dance may pick (not `but`).
        private static Ids Dancers(Sim s, int side, int but)
        {
            var l = new Ids();
            for (int p = 0; p < 2; p++) for (int i = 0; i < s.p[p].nb; i++)
            {
                ref Min m = ref s.p[p].b[i];
                if (m.id != but && m.Here && (m.fl & DEAD) == 0 && m.hp > 0 && !m.Has(ELUSIVE)
                    && (p == side || !m.Has(STEALTH | NOTARGET | IMMUNE)))
                    l.Add(m.id);
            }
            return l;
        }
        private static void Become(Sim s, int id, int into)
        {
            if (!s.On(id) || !s.On(into)) return;
            Min m = s.M(into);
            m.hp -= m.aHp;
            m.max -= m.aHp;
            m.aAtk = m.aHp = 0;
            m.afl = 0;
            // The engine leaves the copy unable to attack even over a ready minion (Rush: minions only).
            ref Min o = ref s.M(id);
            m.fl = m.fl & ~DEAD | SICK;
            m.id = o.id;
            m.order = o.order;
            m.atkN = o.atkN;
            o = m;
            s.Refresh();
        }
        private static void Scramble(Sim s, int[] who)
        {
            int n = who.Length * 2;
            int[] v = new int[4], p = new int[4], best = new int[4];
            for (int i = 0; i < who.Length; i++) { v[2 * i] = s.AtkOf(who[i]); v[2 * i + 1] = s.M(who[i]).max; }
            int score = int.MaxValue, ties = 0, all = n == 4 ? 24 : 2;
            // Each different result is equally likely, however many orders give it.
            var seen = new long[24];
            int ns = 0;
            for (int k = 0; k < all; k++)
            {
                for (int i = 0; i < n; i++) p[i] = v[i];
                for (int i = 0, r = k; i < n - 1; i++) { int j = i + r % (n - i); r /= n - i; (p[i], p[j]) = (p[j], p[i]); }
                long key = 0;
                int dead = 0, same = 0;
                for (int i = 0; i < n; i++) { key = key * 1009 + p[i]; if (p[i] == v[i]) same++; if ((i & 1) == 1 && p[i] <= 0) dead++; }
                bool had = false;
                for (int i = 0; i < ns; i++) had |= seen[i] == key;
                if (had) continue;
                seen[ns++] = key;
                int now = dead * 10 + same;
                if (now < score) { score = now; ties = 0; }
                if (now == score && s.Roll(++ties) == 0) for (int i = 0; i < n; i++) best[i] = p[i];
            }
            for (int i = 0; i < who.Length; i++) s.SetStats(who[i], best[2 * i], best[2 * i + 1]);
        }

        private static void MageMinions()
        {
            // Conjuration Specialist: a spell in hand becomes two random ones of its Cost.
            Card("CATA_979").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.SPELL) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                int cost = Math.Max(0, s.Cost(x.side, at));
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                for (int k = 0; k < 2; k++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: cost,
                        maxCost: cost), x.side, x.card, PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c);
                }
            });

            Card("CORE_BOT_256").OnPlay((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                int n = s.p[x.side].nh;
                short c = s.Random(Minions(n), x.side, x.card);
                if (c > 0) s.Summon(x.side, c);
            });

            var mageSpells = new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.MAGE, type: CardType.SPELL);
            Card("CORE_EDR_001").OnPlay((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(mageSpells, x.side, x.card, PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c);
                }
            });

            short fireball = Id("CS2_029");
            Card("CORE_EX1_559").On(Ev.Cast, (s, x, e) => { if (e.side == x.side) s.ToHand(x.side, fireball); });

            // Forbidden Shrine: all the mana into a random spell of that Cost.
            Card("EDR_520").OnUse((s, x) =>
            {
                int mana = Math.Max(0, s.p[x.side].mana);
                s.SpendMana(x.side, mana);
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: mana, maxCost: mana), x.side, x.card,
                    PoolDestination.Summon);
                if (c > 0) s.CastFor(x.side, c);
            });

            Card("EDR_940").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                int n = 1;
                for (int i = 0; i < q.nb; i++) if (q.b[i].Here && D[q.b[i].card].Name == "Wisp") n++;
                s.Armor(x.side, n);
            });

            // Bootleg Alchemist: a hand card becomes a spell (5) dearer at its old Cost.
            Card("JAIL_313").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0) return;
                int cost = Math.Max(0, s.Cost(x.side, at));
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, minCost: cost + 5, maxCost: cost + 5), x.side, x.card,
                    PoolDestination.Transform);
                if (c == 0) return;
                var h = s.p[x.side].h[at];
                var now = new Held { id = h.id, card = c, fix = (sbyte)cost, born = h.born,
                    st = (ushort)(h.st & (Held.START | Held.FOREIGN | Held.TEMP | Held.NEW)) };
                if (D[c].Half1 > 0) { s.RemoveHand(x.side, at); s.ToHand(x.side, now); } else { s.p[x.side].h[at] = now; s.Join(x.side); }
            });
            Card("JAIL_313e").Done();

            // Timelooper Toki: the three spells are noted; when all of them were played, a new Toki comes.
            short loop = Id("TIME_861e1"), toki = Id("TIME_861");
            Card("TIME_861").OnPlay((s, x) =>
            {
                var ids = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL, scope: PoolScope.Past),
                        x.side, x.card, PoolDestination.Hand);
                    int id = c > 0 ? s.ToHand(x.side, c) : 0;
                    ids[i] = id > 0 ? id : 0xffff;
                }
                s.AddFx(x.side, loop, d: ids[0] | ids[1] << 16, d2: ids[2]);
            });
            D[loop].ReadByCard = true;
            D[loop].On(Ev.PlayCard, (s, x, e) =>
            {
                if (e.side != x.side || D[e.card].Type != Def.SPELL) return;
                var q = s.p[x.side];
                for (int k = 0; k < q.nx; k++)
                {
                    if (q.fx[k].id != x.id) continue;
                    ref Fx f = ref q.fx[k];
                    int a = f.d & 0xffff, b = f.d >> 16 & 0xffff, c = f.d2;
                    if (a == e.who) a = 0;
                    if (b == e.who) b = 0;
                    if (c == e.who) c = 0;
                    f.d = a | b << 16;
                    f.d2 = c;
                    if (a == 0 && b == 0 && c == 0) { s.EndFx(x); s.ToHand(x.side, toki); }
                    return;
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                foreach (var e in c.AppliedEnchantments ?? Enumerable.Empty<SabberStoneCore.Model.Entities.Enchantment>())
                {
                    if (e.Card.Id != "TIME_861e1" || side.nx >= Side.FxMax) continue;
                    int a = e[(Tag)32410] & 0xffff, b = e[(Tag)32411] & 0xffff, third = e[(Tag)32412] & 0xffff;
                    side.fx[side.nx++] = new Fx { code = loop, id = e.Id, order = e.OrderOfPlay, d = see ? a | b << 16 : -1, d2 = see
                        ? third : 0xffff };
                }
            });

            // Vault Breaker: d waits for the discovered card to reach the hand.
            short breaker = Id("TLC_483");
            D[breaker].On(Ev.Discover, (s, x, e) => { if (e.side == x.side) s.M(x.id).d = e.card > 0 ? e.card : -1; })
                .On(Ev.HandAdd, (s, x, e) =>
                {
                    int want = s.M(x.id).d;
                    if (want == 0 || e.side != x.side || want > 0 && e.card != want) return;
                    s.M(x.id).d = 0;
                    int at = s.HandSlot(x.side, e.who);
                    if (at >= 0) s.p[x.side].h[at].mod--;
                });
            Library.Quiet.Add(s =>
            {
                for (int p = 0; p < 2; p++) for (int i = 0; i < s.p[p].nb; i++)
                    if (s.p[p].b[i].card == breaker) s.p[p].b[i].d = 0;
            });
        }

        /// A Druid card held by another class discovers for the Druid.
        private static short[] FromDruid(Sim s, Ctx x, in OfflinePoolFilter filter) =>
            Pools.Get(filter, (int)CardClass.DRUID, x.card, PoolDestination.Hand, s.p[x.side].groups);
        private static Def Part(Def card, int sub) => Library.Branch(card, sub);
        private static void Many(Sim s, Ctx x, short card, int n) { for (int i = 0; i < n; i++) s.Summon(x.side, card); }
        private static bool NoMinionLastTurn(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = q.lastAt; i < q.turnAt; i++) if (D[q.play[i]].Type == Def.MINION) return false;
            return true;
        }
        /// Printed Cost; a Herald Soldier counts its tier.
        private static int TierCost(short card, int tier) => D[card].Cost << (Library.Tiered(card) ? Math.Min(2, Math.Max(0, tier)) : 0);
        private static void DrawSpell(Sim s, Ctx x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL);
        private static void DrawMinion(Sim s, Ctx x) => s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);

        private static void DruidSpells()
        {
            var druid = new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DRUID, type: CardType.SPELL);
            var nature = OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 4);

            Card("CORE_CS2_009").OnCast((s, x) => s.Buff(x.target, 2, 3, TAUNT));

            // Wrath and Power of the Wild: the two branches are the engine's own cards.
            var wrath = Card("CORE_EX1_154");
            wrath.Done();
            Part(wrath, 1).OnCast((s, x) => s.Zap(x, x.target, 3));
            Part(wrath, 2).OnCast((s, x) => { s.Zap(x, x.target, 1); s.Draw(x.side); });
            var power = Card("CORE_EX1_160");
            power.Done();
            for (int b = 1; b <= 2; b++)
            {
                var part = Part(power, b);
                if (part.Id.EndsWith("a")) part.OnCast((s, x) => s.Summon(x.side, Id("EX1_160t")));
                else part.OnCast((s, x) => s.BuffAll(s.Mins(x.side), 1, 1));
            }
            Card("EX1_160t").Done();
            D[Id("EX1_160be")].Done();

            Card("CORE_LOOT_309").OnCast((s, x) =>
            {
                s.Armor(x.side, 6);
                if (s.Room(x.side) == 0) return;
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION
                    && s.Cost(x.side, ref q.d[i], false) <= 4 && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.d[at];
                s.RemoveDeck(x.side, at);
                s.Put(x.side, s.Body(h.card, h));
            });

            var rage = Card("CORE_OG_047");
            rage.Done();
            for (int b = 1; b <= 2; b++)
            {
                var part = Part(rage, b);
                if (part.Id.EndsWith("a")) part.OnCast((s, x) => s.BuffTurn(Sim.Hero(x.side), 4));
                else part.OnCast((s, x) => s.Armor(x.side, 8));
            }

            short turtle = Id("SW_429t");
            D[turtle].Done();
            Card("CORE_SW_429").OnCast((s, x) => Many(s, x, turtle, 2));

            // Flipper Friends.
            var flippers = Card("CORE_TSC_650");
            flippers.Done();
            short orca = Id("TSC_650t"), otter = Id("TSC_650t4");
            D[orca].Done();
            D[otter].Done();
            for (int b = 1; b <= 2; b++)
            {
                var part = Part(flippers, b);
                if (part.Id.EndsWith("a")) part.OnCast((s, x) => s.Summon(x.side, orca));
                else part.OnCast((s, x) => Many(s, x, otter, 6));
            }

            Card("EDR_060").OnCast((s, x) => { s.Armor(x.side, 5); SummonRandom(s, x, Minions(5), keys: TAUNT); });

            Card("EDR_273").OnCast((s, x) => s.Discover(x,
                s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, keyword: Tag.CHOOSE_ONE), x.side, x.card)));

            // Reforestation: after three of its owner's turn ends in hand it does both.
            var forest = Card("EDR_843");
            short both = Id("EDR_843t1");
            forest.InHand(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                ref Held h = ref s.H(x.side, x.id);
                if (++h.d >= 3) { h.card = both; h.d = 0; }
            }).Reads(e => e is SabberStoneCore.Model.Entities.IPlayable p && p.Zone?.Type == Zone.HAND
                ? Math.Max(0, 3 - p[Tag.TAG_SCRIPT_DATA_NUM_1]) : 0);
            for (int b = 1; b <= 2; b++)
            {
                var part = Part(forest, b);
                if (part.Id.EndsWith("a")) part.OnCast(DrawSpell); else part.OnCast(DrawMinion);
            }
            D[both].OnCast((s, x) => { DrawSpell(s, x); DrawMinion(s, x); });

            Card("EDR_848").OnCast((s, x) =>
            {
                s.Mend(x, x.target, 6);
                for (int i = 0; i < 3; i++)
                {
                    short c = s.Random(druid, x.side, x.card, PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c);
                }
            });

            // Splintered Reality: the Treants grow by each friendly Treant that has died.
            var treants = new Lazy<bool[]>(() =>
            {
                var l = new bool[N];
                for (int i = 1; i < N; i++) l[i] = D[i].Type == Def.MINION
                    && Cards.FromId(D[i].Id) is { } c && c[(Tag)2831] == 1;
                return l;
            });
            short treant = Id("END_009t");
            D[Id("END_009e")].Done();
            Card("END_009").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                var tree = treants.Value;
                for (int i = 0; i < q.ndead; i++) if (tree[q.dead[i]]) n++;
                int a = s.Summon(x.side, treant), b = s.Summon(x.side, treant);
                if (n > 0) { s.Buff(a, n, n); s.Buff(b, n, n); }
            });

            Card("MEND_042").OnCast((s, x) =>
            {
                s.MendAll(x, s.Friends(x.side), 8);
                for (int i = 0; i < 2; i++) SummonRandom(s, x, Minions(8));
            });
            Card("MEND_043").OnCast((s, x) =>
            {
                for (int i = NoMinionLastTurn(s, x.side) ? 2 : 1; i > 0 && s.winner < 0; i--) { s.Draw(x.side); s.Armor(x.side, 3); }
            });

            // Contingency: the two bottom cards; a deck of no known order has no known bottom.
            Card("TIME_023").OnCast((s, x) =>
            {
                for (int i = 0; i < 2 && s.winner < 0; i++)
                {
                    if (s.p[x.side].nd == 0) s.Draw(x.side);
                else s.Take(x.side, s.ordered ? 0 : s.Roll(s.p[x.side].nd));
                }
            });

            // Alternate Reality: hand and deck become Choose One cards of the past, (1) cheaper.
            Card("TIME_707").OnCast((s, x) =>
            {
                var filter = OfflinePoolFilter.Random(keyword: Tag.CHOOSE_ONE, scope: PoolScope.Past);
                var q = s.p[x.side];
                int hand = q.nh, deck = q.nd;
                q.nh = 0;
                for (int i = 0; i < hand; i++)
                {
                    short c = s.Random(filter, x.side, x.card, PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c, -1);
                }
                for (int i = 0; i < deck; i++)
                {
                    short c = s.Random(filter, x.side, x.card, PoolDestination.Deck);
                    if (c == 0) continue;
                    var h = Sim.Fresh(c);
                    h.mod = -1;
                    h.id = q.d[i].id;
                    q.d[i] = h;
                }
                if (q.nd > 0) s.Fire(new Evt { ev = Ev.Shuffle, side = x.side, card = q.d[0].card, n = 1 });
            });

            // TREEEES!!!: all four arrive, then attack one by one.
            short attacker = Id("TLC_230t");
            D[attacker].Done();
            Card("TLC_230").OnCast((s, x) =>
            {
                var l = new Ids();
                for (int i = 0; i < 4; i++)
                {
                    int id = s.Summon(x.side, attacker);
                    if (id != 0) l.Add(id);
                    s.Settle();
                    if (s.winner >= 0) return;
                }
                foreach (int id in l) { if (!s.Alive(x.target) || s.winner >= 0) break; if (s.Alive(id)) s.Fight(id, x.target, false); }
            });

            D[Id("TLC_231e")].Done();
            Card("TLC_231").OnCast((s, x) =>
            {
                int id = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                if (id == 0 || s.HandSlot(x.side, id) < 0) return;
                ref Held h = ref s.H(x.side, id);
                if (D[h.card].Atk + h.atk < 5) return;
                h.hp += 5;
                s.Armor(x.side, 5);
            });

            // Life Cycle: destroyed, then a random minion of the same Cost takes the place.
            Card("TLC_235").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int owner = s.SideOf(x.target), at = s.SlotOf(x.target);
                int cost = TierCost(s.M(x.target).card, s.M(x.target).d2);
                s.Destroy(x.target);
                s.Settle();
                if (s.winner >= 0) return;
                short c = s.Random(Minions(cost), owner, x.card);
                if (c > 0) s.Summon(owner, c, Math.Min(at, s.p[owner].nb));
            });

            // Hybridization: a minion of each of the Costs 1 to 4.
            Card("TLC_236").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int school = D[x.card].School;
                bool kin = false;
                for (int i = q.lastAt; i < q.turnAt; i++) kin |= school != 0 && D[q.play[i]].Type == Def.SPELL
                    && D[q.play[i]].School == school;
                var got = new Ids();
                for (int cost = 1; cost <= 4; cost++)
                {
                    int n = 0, at = -1;
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION
                        && s.Cost(x.side, ref q.d[i], false) == cost && s.Roll(++n) == 0) at = i;
                    if (at >= 0) { int id = s.Take(x.side, at); if (id != 0) got.Add(id); }
                }
                if (kin) foreach (int id in got) if (s.HandSlot(x.side, id) >= 0) s.H(x.side, id).mod--;
            });
        }

        private static void DruidMinions()
        {
            var nature = OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 4);

            D[Id("CATA_130e")].Done();
            Card("CATA_130").On(Ev.LastMana, (s, x, e) => { if (e.side == x.side) s.Buff(x.id, 1, 1); });

            // Broodwatcher: d is the mana spent while it was held.
            short whelp = Id("CATA_132t");
            Card("CATA_132").InHand(Ev.Spend, (s, x, e) => { if (e.side == x.side) s.D(x) += e.n; })
                .Reads(e => e is SabberStoneCore.Model.Entities.IPlayable p && p.Zone?.Type == Zone.HAND
                ? p.Game.HistoryFacts.Query.ManaSpentWhileHolding(p.Id, p.Controller.Id) : 0)
                .OnPlay((s, x) =>
                {
                    if (x.held.d >= 8) { int at = s.Right(x); s.Summon(x.side, whelp, at); s.Summon(x.side, whelp, at + 1); }
                    else { s.ToHand(x.side, whelp); s.ToHand(x.side, whelp); }
                });

            D[Id("CATA_133e")].Done();
            Card("CATA_133").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.BuffAll(s.Mins(x.side, x.id), 1, 1); });

            // Wildwood Circle and its halves.
            short bark = Id("CATA_134t3"), grove = Id("CATA_134e");
            D[grove].OnDeath((s, x) => s.Summon(x.side, bark, s.Right(x)));
            void Grant(Sim s, Ctx x) { foreach (int id in s.Mins(x.side)) s.Buff(id, 0, 0, 0, grove); }
            Card("CATA_134").OnCast((s, x) => { Many(s, x, bark, 2); Grant(s, x); });
            Card("CATA_134t").OnCast((s, x) => Many(s, x, bark, 2));
            Card("CATA_134t2").OnCast(Grant);

            Card("CATA_EVENT_400").OnPlay((s, x) =>
            {
                int mana = Math.Max(0, s.p[x.side].mana);
                s.SpendMana(x.side, mana);
                short c = s.Random(Minions(mana), x.side, x.card);
                if (c > 0) s.Summon(x.side, c);
            });

            // Ulfar.
            short spirits = Id("CORE_CATA_006e");
            D[spirits].OnDeath((s, x) =>
            {
                if (s.Room(x.side) == 0) return;
                Min m = s.corpse.id == x.id ? s.corpse : s.M(x.id);
                SummonRandom(s, x, Minions(TierCost(m.card, m.d2)), s.Right(x));
            });
            Card("CORE_CATA_006").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].id != x.id && q.b[i].Minion) s.Buff(q.b[i].id, 0, 0, 0, spirits);
            });

            var boomkin = Card("CORE_ONY_018");
            boomkin.Done();
            for (int b = 1; b <= 2; b++)
            {
                var part = Part(boomkin, b);
                if (part.Id.EndsWith("t2")) part.Aims(Def.Mine | Def.Foe | Def.Minions | Def.Heroes | Def.Must)
                    .OnCast((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 4); });
                else part.OnCast((s, x) => s.Mend(x, Sim.Hero(x.side), 8));
            }

            short acorn = Id("SW_439t"), squirrel = Id("SW_439t2");
            D[squirrel].Done();
            Card("CORE_SW_439").OnDeath((s, x) => s.IntoDeck(x.side, acorn, 4));
            D[acorn].OnCast((s, x) => s.Summon(x.side, squirrel)).OnDrawn((s, x) => { s.Summon(x.side, squirrel); s.Draw(x.side); });

            Card("CORE_TRL_240").AimsWhen((s, side) => s.HeroAtk(side) > 0)
                .OnPlay((s, x) => { int n = s.HeroAtk(x.side); if (x.target != 0 && n > 0) s.Hurt(x, x.target, n); });

            Card("CORE_ULD_133").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side && s.p[x.side].mana > 0) s.Draw(x.side); });

            D[Id("DINO_421e")].Done();
            Card("DINO_421").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION)
                {
                    q.h[i].atk += 3;
                    q.h[i].hp += 3;
                }
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION)
                {
                    q.d[i].atk += 3;
                    q.d[i].hp += 3;
                }
            });

            // Forest Lord Cenarius: three choices, each done before the next.
            short dreams = Id("EDR_209a"), ancients = Id("EDR_209b"), ancient = Id("EDR_209t5");
            D[dreams].Done();
            D[ancients].Done();
            D[ancient].Done();
            D[Id("EDR_209e2")].Done();
            void Thrice(Sim s, Ctx x, int stage) => s.Ask(x, stage, dreams, ancients);
            Card("EDR_209").OnPlay((s, x) => Thrice(s, x, 0)).OnPick((s, x, i) =>
            {
                if (s.pick[i] == dreams) s.BuffAll(s.Mins(x.side, x.id), 1, 3); else s.Summon(x.side, ancient);
                s.Settle();
                if (s.winner < 0 && x.stage < 2) Thrice(s, x, x.stage + 1);
            });

            // Grove Shaper: the older Nature spells carry no school in the card list.
            short life = Id("EDR_271t");
            var natures = new Lazy<bool[]>(() =>
            {
                var old = new System.Collections.Generic.HashSet<int> { 51, 95, 137, 149, 151, 213, 233, 238, 239, 253, 254, 299, 301, 325,
                    381, 451, 459, 493, 505, 629, 766, 767, 773, 808, 836, 1124, 1802, 1809, 1832, 1925, 1976, 1995, 2001, 2006, 2009,
                    2041, 2176, 2177, 2387, 2612, 2620, 2659, 2789, 2791, 2792, 2793, 25395, 25398, 38262, 38266, 38289, 38329, 38652,
                    38654, 38655, 38724, 38934, 38938, 38940, 39712, 39714, 40402, 40455, 40523, 40694, 40991, 41081, 41094, 41206, 41207,
                    41212, 41407, 41521, 41834, 41879, 42011, 42168, 42648, 42656, 42665, 43282, 43288, 43289, 43290, 43331, 43332, 43333,
                    43361, 43362, 43363, 45828, 45904, 46067, 46303, 47063, 47152, 47222, 47553, 47887, 48051, 48161, 48524, 48607, 48798,
                    48819, 48820, 48821, 48837, 48860, 48862, 49052, 49231, 49246, 49275, 49995, 49997, 50042, 50997, 51140, 51187, 51373,
                    51769, 51773, 51775, 51779, 51781, 52148, 52421, 52819, 52821, 53576, 53578, 53579, 53978, 53979, 54001, 54128, 54160,
                    54400, 54405, 54833, 54922, 54965, 54971, 55035, 55036, 55039, 55040, 55041, 55052, 55778, 55779, 55780, 55784, 55789,
                    55790, 55791, 57587, 57993, 57994 };
                var l = new bool[N];
                for (int i = 1; i < N; i++) if (D[i].Type == Def.SPELL) l[i] = D[i].School == NATURE
                    || Cards.FromId(D[i].Id) is { } c && old.Contains(c.AssetId);
                return l;
            });
            // d: the play it entered in. One that a spell brought does not hear that spell.
            Card("EDR_271").OnEnter((s, x) => s.M(x.id).d = s.step + 1)
                .On(Ev.AfterCast, (s, x, e) =>
                {
                    if (e.side == x.side && natures.Value[e.card] && s.M(x.id).d != s.step
                        + 1) s.Summon(x.side, life, s.Right(x));
                });
            D[life].OnDeath((s, x) =>
            {
                short c = s.Random(nature, x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });

            // Dreambound Disciple: an effect on the player until the Hero Power is used.
            short bound = Id("EDR_847e");
            D[bound].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.POWER ? 0 : cost)
                .On(Ev.Power, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });
            Card("EDR_847").OnPlay((s, x) => s.AddFx(x.side, bound)).OnDeath((s, x) => s.AddFx(x.side, bound));

            // Charred Chameleon.
            D[Id("FIR_908e3")].Done();
            Card("FIR_908").AimsWhen((s, side) => s.p[side].k[K.PowersTurn] > 0)
                .OnPlay((s, x) => { if (x.target != 0 && s.p[x.side].k[K.PowersTurn] > 0) s.Buff(x.target, 1, 2, RUSH); });

            // Ash Worm: awake as soon as its board is full.
            var worm = Card("MEND_040");
            worm.ActiveAlways = true;
            void Stir(Sim s, Ctx x, Evt e) { if (s.p[x.side].nb >= 7 && (s.M(x.id).fl & DORMANT) != 0) s.Awaken(x.id); }
            worm.On(Ev.Summon, Stir).On(Ev.AfterPlay, Stir);
            D[Id("MEND_040e2")].Done();

            Card("MEND_041").OnPlay((s, x) => { if (NoMinionLastTurn(s, x.side)) s.Refill(x.side, 3); });

            // Tranquil Clearing: d is the turn ends of its player still to come, d2 who that is.
            short sleep = Id("MEND_044e3");
            D[Id("MEND_044e4")].Done();
            D[sleep].On(Ev.TurnEnd, (s, x, e) =>
            {
                ref Min m = ref s.M(x.id);
                ref Ench on = ref m.E(x.index);
                if (e.side != on.n) return;
                if (--on.d > 0) return;
                m.Drop(sleep);
                if (!m.With(sleep)) m.fl &= ~CANTATTACK;
            }).Reads(e => e[(Tag)32551], e => e is SabberStoneCore.Model.Entities.Enchantment a && a.Controller == a.Game.Player2 ? 1 : 0);
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nb; i++) if (side.b[i].With(sleep)) side.b[i].fl |= CANTATTACK;
            });
            Card("MEND_044").OnUse((s, x) =>
            {
                if (!s.On(x.target)) return;
                s.Buff(x.target, 0, 2, TAUNT);
                if (s.On(x.target)) s.Buff(x.target, 0, 0, CANTATTACK, sleep, s.cur == x.side ? 2 : 1, x.side);
            });

            Card("MEND_045").OnDeath((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON),
                    x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -2);
            });

            Card("TIME_033").OnPlay((s, x) =>
            {
                for (int i = 0; i < 2 && s.winner < 0; i++)
                {
                    short c = s.Random(nature, x.side, x.card, PoolDestination.Hand);
                    if (c > 0) s.CastFor(x.side, c);
                    s.Settle();
                }
            });

            D[Id("TIME_703e")].Done();
            Card("TIME_703").OnPlay((s, x) =>
            {
                if (s.p[x.side].hp > 10 || !s.On(x.id)) return;
                s.Buff(x.id, 5, 5);
                s.Copy(x.id, x.side, s.Right(x));
            });

            // Highborne Mentor: the Pupil's number is the spell it was taught.
            short pupil = Id("TIME_704t");
            var taught = D[pupil];
            taught.HandAim = h => D[h.d > 0 ? h.d : 0];     // untaught: nothing to aim at
            taught.Reads(e => System.Linq.Enumerable.FirstOrDefault(SabberStoneCore.Actions.PayloadRules.Entries(e, 1)) is { } spell
                ? Of(spell.Card.Id) : 0)
                .OnPlay((s, x) => { if (x.held.d > 0) s.CastFor(x.side, (short)x.held.d, x.target, ask: true); });
            Card("TIME_704").OnPlay((s, x) =>
            {
                x.n = s.ToHand(x.side, pupil);
                s.Discover(x, FromDruid(s, x, OfflinePoolFilter.Discover(type: CardType.SPELL, minCost: 7, scope: PoolScope.Past)));
            }).OnPick((s, x, i) => { if (x.n > 0 && s.HandSlot(x.side, x.n) >= 0) s.H(x.side, x.n).d = s.pick[i]; });

            // Krona: the five bottom cards.
            Card("TIME_705").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int left = Math.Min(5, q.nd);
                for (int i = 0; i < q.nd && left > 0; i++) if (s.ordered || s.Roll(q.nd - i) < left)
                {
                    q.d[i].fix = 1;
                    q.d[i].mod = 0;
                    left--;
                }
            });

            // Kaldorei Cultivator: two Beasts go under the deck, +5/+5.
            var beasts = OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.BEAST);
            D[Id("TIME_730e")].Done();
            void Under(Sim s, int side, short card)
            {
                var q = s.p[side];
                if (q.nd >= Side.DeckMax) return;
                s.IntoDeck(side, Sim.Fresh(card), true);
                var h = q.d[q.nd - 1];
                h.atk += 5;
                h.hp += 5;
                h.st &= unchecked((ushort)~Held.PUB);
                Array.Copy(q.d, 0, q.d, 1, q.nd - 1);
                q.d[0] = h;
            }
            Card("TIME_730").OnPlay((s, x) => s.Discover(x, s.Pool(beasts, x.side, x.card))).OnPick((s, x, i) =>
            {
                if (x.stage == 0) { x.n = s.pick[i]; s.Discover(x, s.Pool(beasts, x.side, x.card), 1); return; }
                short a = (short)x.n, b = s.pick[i];
                if (s.Roll(2) == 0) (a, b) = (b, a);
                Under(s, x.side, a);
                Under(s, x.side, b);
            });

            short seed = Id("TLC_234t"), petal = Id("TLC_234");
            D[petal].OnDeath((s, x) => s.Summon(x.side, seed, s.Right(x)));
            D[seed].OnDeath((s, x) => s.Summon(x.side, petal, s.Right(x)));

            short hatchling = Id("TLC_237t");
            D[hatchling].Done();
            Card("TLC_237").OnDeath((s, x) =>
            {
                int at = s.Right(x);
                for (int i = 0; i < 4; i++) s.Summon(x.side, hatchling, Math.Min(at + i, s.p[x.side].nb));
            });

            // Loh: your minions cost (5).
            short legend = Id("TLC_257e1");
            D[legend].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.MINION ? 5
                : cost);
            Card("TLC_257").OnPlay((s, x) => { if (!s.HasFx(x.side, legend)) s.AddFx(x.side, legend); });
        }

        /// The past Druid spells of Cost 7 or more that Highborne Mentor can teach.
        private static void TaughtSpells()
        {
            short Token(string id) { short t = Id(id); D[t].Done(); return t; }
            void Fill(Sim s, Ctx x, short card, int n) { for (int i = 0; i < n; i++) s.Summon(x.side, card); }
            short treant = Token("DAL_256t2"), drum = Token("ETC_373t"), elemental = Token("DEEP_028t"), ghoul = Token("ICC_085t"),
                wisp = Token("OG_195c"), whelp = Token("ONY_001t");
            foreach (var e in new[] { "EX1_183e", "OG_195e", "ETC_373be", "SCH_609e" }) Token(e);

            short again = Id("DAL_256ts");      // Twinspell
            Card("DAL_256ts").OnCast((s, x) => Fill(s, x, treant, 5));
            Card("DAL_256").OnCast((s, x) => { Fill(s, x, treant, 5); s.ToHand(x.side, again); });
            Card("DEEP_028").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                int gained = Math.Min(3, Math.Max(0, q.cap - q.crystals));
                s.Ramp(x.side, gained, false);
                if (gained < 3) Fill(s, x, elemental, 3 - gained);
            });
            // The engine's card list gives these two no branches until they are in play; name them.
            var circle = Card("ETC_373");
            circle.ChooseOne = true;
            circle.Done();
            Library.BranchesOf(circle.id, Id("ETC_373a"), Id("ETC_373b"));
            Card("ETC_373a").OnCast((s, x) => Fill(s, x, drum, 5));
            Card("ETC_373b")
                .OnCast((s, x) => s.BuffAll(s.Mins(x.side), 2, 4, TAUNT));
            var wisps = Card("OG_195");
            wisps.ChooseOne = true;
            wisps.Done();
            Library.BranchesOf(wisps.id, Id("OG_195a"), Id("OG_195b"));
            Card("OG_195a").OnCast((s, x) => Fill(s, x, wisp, 7));
            Card("OG_195b").OnCast((s, x) => s.BuffAll(s.Mins(x.side), 2, 2));
            Card("EX1_183").OnCast((s, x) => s.BuffAll(s.Mins(x.side), 2, 2, TAUNT));
            Card("GVG_033").OnCast((s, x) => { s.MendAll(x, s.Friends(x.side), 1000); s.MendAll(x, s.Friends(1 - x.side), 1000); });
            Card("ICC_085").OnCast((s, x) =>
            {
                s.Zap(x, x.target, 5);
                for (int i = 0; i < 5 && s.winner < 0; i++) s.Draw(x.side);
                s.Armor(x.side, 5);
                s.Summon(x.side, ghoul);
            });
            Card("ONY_021").OnCast((s, x) => Fill(s, x, whelp, 7));
            Card("SCH_609").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION)
                {
                    q.h[i].atk += 4;
                    q.h[i].hp += 4;
                }
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION)
                {
                    q.d[i].atk += 4;
                    q.d[i].hp += 4;
                }
                s.BuffAll(s.Mins(x.side), 4, 4);
            });
            short plant = Token("TSC_656t");
            Card("TSC_656").OnCast((s, x) =>
            {
                for (int i = 0; i < 3 && s.winner < 0; i++) s.Draw(x.side);
                int n = s.p[x.side].nh;
                if (s.winner < 0) s.Summon(x.side, plant, -1, n, n);
            });
            Card("ULD_273").OnCast((s, x) =>
            {
                s.MendAll(x, s.Friends(x.side), 5);
                s.MendAll(x, s.Friends(1 - x.side), 5);
                for (int i = 0; i < 5 && s.winner < 0; i++) s.Draw(x.side);
            });
        }
    }
}
