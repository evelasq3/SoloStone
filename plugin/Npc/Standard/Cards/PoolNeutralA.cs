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

    /// Neutral cards of today's pool, first part.
    internal static class PoolNeutralA
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static bool Tribe(short card, int race) => card > 0 && (D[card].Is(race) || D[card].Is(ALL));
        // The price of a card in a deck as the engine reads it: its own hand discount does not apply there.
        private static int Listed(Sim s, int side, ref Held h)
        {
            var t = h;
            t.mod = (sbyte)(h.mod - (D[h.card].Self?.Invoke(s, side, ref t) ?? 0));
            return s.Cost(side, ref t, false);
        }
        private static void Gain(Sim s, int side, in OfflinePoolFilter filter, short source)
        {
            short c = s.Random(filter, side, source, PoolDestination.Hand);
            if (c > 0) s.ToHand(side, c);
        }

        /// "Your other ... have +a/+h."
        private static void Others(string id, int atk, int hp, int race = 0) =>
            Card(id).WithAura((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++)
                    if (q.b[i].id != x.id && q.b[i].Here && (race == 0 || Tribe(q.b[i].card, race))) s.Lend(q.b[i].id, atk, hp);
            });

        private static readonly OfflinePoolFilter Legends = OfflinePoolFilter.Random(type: CardType.MINION, rarity: Rarity.LEGENDARY);
        private static readonly OfflinePoolFilter LegendBeasts = OfflinePoolFilter.Random(type: CardType.MINION,
            race: SabberStoneCore.Enums.Race.BEAST, rarity: Rarity.LEGENDARY);
        private static readonly OfflinePoolFilter PastColossals = new OfflinePoolFilter(scope: PoolScope.Past, type: CardType.MINION,
            cardIds: new[] { "TSC_026", "TSC_029", "TSC_030", "TSC_216", "TSC_937", "TSC_639", "TSC_950", "TSC_219", "TSC_962", "TSC_660",
            "TID_711", "TID_712", "NX2_037" });
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<short[],
            short[]> noColossal = new System.Collections.Concurrent.ConcurrentDictionary<short[], short[]>();

        // ---- Menagerie Mug: the largest sets of up to three minions that can each be given a different type ------------------
        private static readonly int[] Types = { BEAST, DEMON, DRAGON, ELEMENTAL, MECH, MURLOC, PIRATE, TOTEM, QUILBOAR, NAGA, UNDEAD,
            DRAENEI };
        private static bool Assign(Sim s, in Ids set, int at, int used)
        {
            if (at == set.n) return true;
            short c = s.M(set[at]).card;
            for (int i = 0; i < Types.Length; i++)
                if ((used >> i & 1) == 0 && Tribe(c, Types[i]) && Assign(s, set, at + 1, used | 1 << i)) return true;
            return false;
        }
        private static void Mug(Sim s, Ctx x)
        {
            var l = new Ids();
            foreach (int id in s.Mins(x.side)) if (D[s.M(id).card].Races != 0) l.Add(id);
            int size = 0, n = 0, chosen = 0;
            for (int mask = 1; mask < 1 << l.n; mask++)
            {
                var set = new Ids();
                for (int i = 0; i < l.n; i++) if ((mask >> i & 1) != 0) set.Add(l[i]);
                if (set.n > 3 || set.n < size || !Assign(s, set, 0, 0)) continue;
                if (set.n > size) { size = set.n; n = 0; }
                if (s.Roll(++n) == 0) chosen = mask;
            }
            for (int i = 0; i < l.n; i++) if ((chosen >> i & 1) != 0) s.Buff(l[i], 1, 1);
        }

        // ---- Twisted Monstrosity: the two Bonus Effects it shows while it is held --------------------------------------------
        private static readonly ulong[] Bonus = { TAUNT, WINDFURY, DIVINE, POISON, ELUSIVE, RUSH, LIFESTEAL, REBORN };
        private static readonly Tag[] BonusTags = { Tag.TAUNT, Tag.WINDFURY, Tag.DIVINE_SHIELD, Tag.POISONOUS, (Tag)1211, Tag.RUSH,
            Tag.LIFESTEAL, Tag.REBORN };
        private static int Pair(SabberStoneCore.Model.Entities.IEntity e)
        {
            if (!(e is SabberStoneCore.Model.Entities.IPlayable p) || p.Zone?.Type != Zone.HAND) return 0;
            int a = Array.IndexOf(BonusTags, (Tag)e[(Tag)4161]), b = Array.IndexOf(BonusTags, (Tag)e[(Tag)4162]);
            return a < 0 || b < 0 ? 0 : a + 1 | (b + 1) << 4;
        }

        private static readonly int Paid = K.New("cost paid for the last card played", K.Game, (g, c) => g.HistoryFacts.Query.Plays()
            .LastOrDefault(f => f.ControllerId == c.Id)?.PaidCost ?? 0);
        private static readonly int Starting = K.New("cost of the starting minions", K.Game, (g, c) => MinionCost(c.DeckCards));
        private static int MinionCost(IEnumerable<Card> list) => list.Where(q => q.Type == CardType.MINION).Sum(q => q.Cost);
        internal static void StartingList(Side own, IEnumerable<Card> list) => own.k[Starting] = MinionCost(list);

        internal static void Register()
        {
            // ---- cards whose text needs no code ---------------------------------------------------------------------------
            Card("CATA_EVENT_401").Done();
            Card("CORE_BT_156").Done();
            Card("CATA_476t").Done();

            // ---- auras ----------------------------------------------------------------------------------------------------
            Others("CORE_CS2_122", 1, 0);
            Others("CORE_CS2_222", 1, 1);
            Others("CORE_EX1_507", 2, 0, MURLOC);
            Others("CORE_NEW1_027", 1, 1, PIRATE);
            Card("CORE_EX1_162").WithAura((s, x) => { foreach (int id in s.Beside(x.id)) s.Lend(id, 1); }).Beside();
            Card("CORE_UNG_928").WithAura((s, x) => { if (s.cur != x.side) s.Lend(x.id, 2); });
            Card("CORE_WON_351").WithAura((s, x) => { if (s.p[x.side].wCard > 0) s.Lend(x.id, 2); });
            Card("CATA_898").WithAura((s, x) => { foreach (int id in s.Mins(1 - x.side)) s.Lend(id, 0, 0, TAUNT); });
            Card("CATA_898e").Done();
            Card("CATA_613").WithAura((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].id != x.id && q.b[i].Here) return;
                s.Lend(x.id, 0, 0, IMMUNE);
            });
            Card("CORE_NEW1_022").WithCost((Sim s, int side, ref Held h) =>
            {
                var q = s.p[side];
                return q.wCard > 0 ? -Math.Max(0, q.wAtk + q.wTmp + q.waAtk) : 0;
            });

            // ---- Battlecries ----------------------------------------------------------------------------------------------
            Card("CATA_612").OnPlay((s, x) => s.Freeze(x.id));
            Card("CORE_CS2_188").OnPlay((s, x) => { if (x.target != 0) s.BuffTurn(x.target, 2); });
            Card("CORE_CS2_189").OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 1); });
            Card("CORE_UNG_084").OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 3); });
            Card("CORE_EX1_011").OnPlay((s, x) => { if (x.target != 0) s.Mend(x, x.target, 2); });
            Card("CORE_EX1_002").OnPlay((s, x) => { if (x.target != 0) s.Destroy(x.target); });
            Card("CORE_EX1_005").OnPlay((s, x) => { if (x.target != 0) s.Destroy(x.target); });
            Card("CORE_REV_023").Aims(Def.Foe | Def.Locations | Def.Optional).OnPlay((s, x) => { if (x.target != 0) s.Destroy(x.target); });
            Card("CORE_EX1_043").OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 0, s.p[x.side].nh); });
            Card("CORE_EX1_058").OnPlay((s, x) => { foreach (int id in s.Beside(x.id)) s.Key(id, TAUNT); }).Beside();
            Card("CORE_EX1_059").OnPlay((s, x) => { if (s.On(x.target)) s.SetStats(x.target, s.HpOf(x.target), s.AtkOf(x.target)); });
            Card("CORE_EX1_082").OnPlay((s, x) => s.Missiles(x, () => { var l = s.Everyone(x.side); l.Remove(x.id); return l; }, 3));
            Card("CORE_EX1_103").OnPlay((s, x) =>
            {
                foreach (int id in s.Mins(x.side, x.id)) if (Tribe(s.M(id).card, MURLOC)) s.Buff(id, 0, 2);
            });
            Card("CORE_EX1_189").OnPlay((s, x) => Gain(s, x.side, Legends, x.card));
            short scout = Of("EX1_506a");
            D[scout].Done();
            Card("CORE_EX1_506").OnPlay((s, x) => s.Summon(x.side, scout, s.Right(x)));
            Card("CORE_GIL_622").OnPlay((s, x) => { s.Hurt(x, Sim.Hero(1 - x.side), 3); s.Mend(x, Sim.Hero(x.side), 3); });
            Card("CORE_GIL_623").OnPlay((s, x) => { if (s.On(x.id)) s.Buff(x.id, 0, -s.p[1 - x.side].nh); });
            Card("CORE_KAR_062").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (Tribe(q.h[i].card, DRAGON))
                {
                    s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DRAGON),
                        x.side, x.card));
                    return;
                }
            });
            Card("CORE_LOE_039").OnPlay((s, x) =>
            {
                foreach (int id in s.Mins(x.side, x.id)) if (Tribe(s.M(id).card, MECH))
                {
                    s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: SabberStoneCore.Enums.Race.MECHANICAL),
                        x.side, x.card));
                    return;
                }
            });
            Card("CORE_REV_308").OnPlay((s, x) =>
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 2,
                    maxCost: 2), x.side, x.card, PoolDestination.Summon);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });
            Card("CORE_ULD_271").OnPlay((s, x) => s.Hurt(x, x.id, 3));
            Card("CORE_UNG_848").OnPlay((s, x) => { var l = s.AllMinions(x.side); l.Remove(x.id); s.HurtAll(x, l, 2); });
            Card("CORE_WON_141").OnPlay(Mug);
            Card("CS3_022").AimsWhen((s, side) => s.p[side].wCard > 0)
                .OnPlay((s, x) => { if (x.target != 0 && s.p[x.side].wCard > 0) s.Hurt(x, x.target, 2); });
            Card("DINO_419").OnPlay((s, x) => { if (x.target != 0) s.Buff(x.target, 2, 2, RUSH); });
            Card("DINO_419e").Done();
            short[] dreams = { Of("DREAM_01"), Of("DREAM_02"), Of("DREAM_03"), Of("DREAM_04"), Of("DREAM_05") };
            // The engine hands the Laughing Sister out at (2).
            Card("EDR_001").OnPlay((s, x) => { short c = s.Random(dreams); s.ToHand(x.side, c, c == dreams[0] ? -1 : 0); });
            Card("CATA_EVENT_000").OnPlay((s, x) => Gain(s, x.side, PastColossals, x.card));
            Card("CATA_EVENT_000e").Done();

            // Siamat: two of the four, one question after the other.
            short[] options = { Of("ULD_178a"), Of("ULD_178a2"), Of("ULD_178a3"), Of("ULD_178a4") };
            foreach (short o in options) D[o].Done();
            Card("CORE_ULD_178").OnPlay((s, x) => s.Ask(x, 0, options)).OnPick((s, x, i) =>
            {
                int which = Array.IndexOf(options, s.pick[i]);
                if (!s.On(x.id)) return;
                s.Key(x.id, which == 0 ? WINDFURY : which == 1 ? DIVINE : which == 2 ? TAUNT : RUSH);
                if (x.stage != 0) return;
                var rest = new short[3];
                int n = 0;
                foreach (short o in options) if (o != s.pick[i] && n < 3) rest[n++] = o;
                s.Ask(x, 1, rest.ToArray());
            });

            // Battlefield Blaster: the chosen spell carries the mark until it is cast.
            short blast = Of("CATA_209e");
            Card("CATA_209").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.SPELL) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => { if (s.HandSlot(x.side, s.pickId[i]) >= 0) s.H(x.side, s.pickId[i]).Gain(blast); });
            D[blast].Keep();
            Library.Multipliers.Add((s, x, n) =>
            {
                if (x.held.card > 0 && x.held.card == x.card) for (int i = 0; i < 3; i++)
                    if (x.held.E(i).code == blast) n++;
                return n;
            });

            // Blowtorch Saboteur: the tax lies on the opponent until they use a Hero Power.
            short tax = Of("DRG_403e");
            Card("CORE_DRG_403").OnPlay((s, x) => s.AddFx(1 - x.side, tax));
            D[tax].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && h.id == 0
                && (h.card == s.p[side].power || h.card == s.p[side].power2) ? cost + 2 : cost)
                .On(Ev.Power, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });

            // Steamcleaner and Warmaster Blackhorn: both decks.
            Card("CORE_REV_946").OnPlay((s, x) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    int side = k == 0 ? x.side : 1 - x.side;
                    var q = s.p[side];
                    for (int i = q.nd - 1; i >= 0; i--) if (!q.d[i].Is(Held.START)) s.RemoveDeck(side, i);
                }
            });
            Card("CATA_720").OnPlay((s, x) =>
            {
                for (int k = 0; k < 2; k++)
                {
                    int side = k == 0 ? x.side : 1 - x.side;
                    var q = s.p[side];
                    for (int i = q.nd - 1; i >= 0; i--) if (q.d[i].card > 0 && Listed(s, side, ref q.d[i]) <= 2) s.RemoveDeck(side, i);
                }
            });

            // Vyranoth: 50 Attack and 50 Health over the minions of the deck. What the enemy started with is hidden.
            K.Veiled[Starting] = true;
            Library.Guess.Add((s, me, roll) => s.p[1 - me].k[Starting] = 100);
            Card("CATA_213").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.k[Starting] != 100) return;
                var l = new int[Side.DeckMax];
                int n = 0;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION) l[n++] = i;
                if (n == 0) return;
                int basic = 50 / n, more = 50 % n;
                for (int stat = 0; stat < 2; stat++)
                    for (int k = 0, left = more; k < n; k++)
                    {
                        int add = basic;
                        if (left > 0 && s.Roll(n - k) < left) { add++; left--; }
                        if (stat == 0) q.d[l[k]].atk += (short)add; else q.d[l[k]].hp += (short)add;
                    }
            });
            Card("CATA_213e").Done();
            Card("CATA_213e2").Done();

            // War'loc: the next Murloc that costs (3) or less is paid with Health. The hand cards carry the mark while it does.
            short doom = Of("CATA_180e");
            Card("CATA_180").OnPlay((s, x) => { if (!s.HasFx(x.side, doom)) s.AddFx(x.side, doom); });
            D[doom].Keep();
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (e.n > 3 || !Tribe(e.card, MURLOC) || D[e.card].Type != Def.MINION || !s.HasFx(e.side, doom)) return;
                s.DropFx(e.side, doom);
                var q = s.p[e.side];
                for (int i = 0; i < q.nh; i++) if (Tribe(q.h[i].card, MURLOC)) q.h[i].st &= unchecked((ushort)~Held.PAYHP);
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    if (!s.HasFx(side, doom)) continue;
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++)
                    {
                        if (!Tribe(q.h[i].card, MURLOC) || D[q.h[i].card].Type != Def.MINION) continue;
                        if (s.Cost(side, i) <= 3) q.h[i].st |= Held.PAYHP; else q.h[i].st &= unchecked((ushort)~Held.PAYHP);
                    }
                }
            });

            // ---- Deathrattles ---------------------------------------------------------------------------------------------
            Card("CORE_EX1_096").OnDeath((s, x) => s.Draw(x.side));
            Card("CORE_SW_068").OnDeath((s, x) => s.Armor(x.side, 8));
            Card("EDR_110").OnDeath((s, x) => { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Hurt(x, s.Any(l), 1); });
            short baine = Of("EX1_110t");
            D[baine].Done();
            Card("CORE_EX1_110").OnDeath((s, x) => s.Summon(x.side, baine, s.Right(x), 5, 5));     // the Core printing keeps a 5/5 Baine
            Card("CORE_GVG_114").OnDeath((s, x) =>
            {
                short c = s.Random(Legends, x.side, x.card, PoolDestination.Summon);
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });
            Card("CATA_723").OnDeath((s, x) =>
            {
                int at = s.Right(x);
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4),
                        x.side, x.card, PoolDestination.Summon);
                    if (c > 0) s.Summon(x.side, c, at++);
                }
            });
            Card("CORE_AT_123").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (Tribe(q.h[i].card, DRAGON)) { s.HurtAll(x, s.AllMinions(x.side), 3); return; }
            });
            Card("CS3_024").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int best = -1, at = -1, n = 0;
                for (int i = 0; i < q.nd; i++)
                {
                    if (q.d[i].card <= 0 || D[q.d[i].card].Type != Def.MINION) continue;
                    int c = Listed(s, x.side, ref q.d[i]);
                    if (c > best) { best = c; n = 0; }
                    if (c == best && s.Roll(++n) == 0) at = i;
                }
                if (at >= 0) s.Take(x.side, at);
            });
            // Faceless Replicator: d is who dealt the last damage to it as it died.
            Card("CATA_185").On(Ev.Damage, (s, x, e) =>
            {
                if (e.who != x.id || !s.On(x.id)) return;
                ref Min m = ref s.M(x.id);
                if (m.hp <= 0 || (m.fl & DEAD) != 0) m.d = e.src;
            })
                .OnDeath((s, x) => { if (x.n > 0 && s.Alive(x.n)) s.Transform(x.n, x.card == Of("CATA_185") ? x.card : Of("CATA_185")); });
            // Beast Speaker Taka: d is the Beast it takes its stats from and brings back.
            Card("DINO_430").OnPlay((s, x) =>
            {
                var pool = s.Pool(LegendBeasts, x.side, x.card, PoolDestination.Summon);
                s.Discover(x, noColossal.GetOrAdd(pool, p => p.Where(c => D[c].Limbs == null && Cards.FromId(D[c].Id)[(Tag)2247] == 0)
                    .ToArray()));
            }).OnPick((s, x, i) =>
            {
                if (!s.On(x.id)) return;
                short c = s.pick[i];
                s.Buff(x.id, D[c].Atk, D[c].Hp);
                if (s.On(x.id)) s.M(x.id).d = c;
            })
                .OnDeath((s, x) => { if (x.n > 0) s.Summon(x.side, (short)x.n, s.Right(x)); })
                .Reads(e => { var l = SabberStoneCore.Actions.PayloadRules.Entries(e, 1); return l.Length > 0 ? Db.Of(l[0].Card) : 0; });
            Card("DINO_430e").Done();

            // Kindred: a minion type shared with a card of last turn.
            Card("DINO_435").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var me = D[x.card];
                bool kin = false;
                for (int i = q.lastAt; i < q.turnAt && !kin; i++)
                {
                    var o = D[q.play[i]];
                    kin = o.Type == Def.MINION && o.Races != 0
                        && ((o.Races & me.Races) != 0 || o.Is(ALL));
                }
                if (kin && s.On(x.id)) s.Copy(x.id, x.side, s.Right(x));
            });

            // ---- triggers -------------------------------------------------------------------------------------------------
            // Selfless Protector: one more from every source.
            Sim.BeforeAny = true;
            Card("CATA_208").On(Ev.Shield, (s, x, e) => { if (e.n == -1 && e.who == x.id && s.amount > 0) s.amount++; });
            Card("CORE_SW_068").Done();
            Card("CATA_476").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Summon(x.side, Of("CATA_476t"), s.Right(x)); });
            Card("CORE_EX1_509").On(Ev.Summon, (s, x, e) =>
            {
                if (e.side == x.side && e.who != x.id && Tribe(e.card, MURLOC)) s.Buff(x.id,
                    1, 0);
            });
            Card("CORE_GIL_534").On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Buff(x.id, 1, 1); });
            Card("CORE_GVG_103").On(Ev.TurnStart, (s, x, e) => s.Buff(x.id, 1, 0));
            Card("CORE_YOP_034").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Hurt(x, s.Any(l), 10);
            });
            Card("CS3_025").On(Ev.Attack, (s, x, e) =>
            {
                if (e.who != x.id) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) { q.h[i].atk++; q.h[i].hp++; }
            });
            Card("CORE_EX1_100").On(Ev.Cast, (s, x, e) =>
            {
                if (e.card > 0) s.ToHand(1 - e.side, Sim.Fresh(e.card, Held.NEW | Held.PUB));
            });
            // Merch Seller: the spell goes on top of the other deck.
            Card("CORE_ETC_111").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || s.p[1 - x.side].nd >= 60) return;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.SPELL), x.side, x.card, PoolDestination.Deck);
                if (c > 0) s.IntoDeck(1 - x.side, Sim.Fresh(c), true);
            });
            Card("CORE_SCH_717").On(Ev.Draw, (s, x, e) =>
            {
                if (e.side == x.side || e.n == 0) return;
                int i = s.HandSlot(e.side, e.who);
                if (i < 0) return;
                var h = s.p[e.side].h[i];
                h.id = 0;
                h.fix = 1;
                h.mod = 0;
                h.tmod = 0;
                h.st = Held.NEW;
                s.ToHand(x.side, h);
            });
            // Finja: two Murlocs from the deck when it has killed.
            Card("CORE_CFM_344").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != x.id || e.other <= 0 || !s.On(e.other) || !s.On(x.id) || s.M(e.other).hp > 0
                    && (s.M(e.other).fl & DEAD) == 0) return;
                var q = s.p[x.side];
                int at = s.Right(x);
                for (int k = 0; k < 2 && s.Room(x.side) > 0; k++)
                {
                    int n = 0, got = -1;
                    for (int i = 0; i < q.nd; i++) if (Tribe(q.d[i].card, MURLOC) && D[q.d[i].card].Type == Def.MINION
                        && s.Roll(++n) == 0) got = i;
                    if (got < 0) return;
                    var h = q.d[got];
                    s.RemoveDeck(x.side, got);
                    s.Put(x.side, s.Body(h.card, h), Math.Min(at++, q.nb));
                }
            });
            // Lake Thresher: the neighbours of its target are hit too.
            short thresher = Of("CORE_SCH_605");
            D[thresher].Done();
            Library.Cleave += (s, c, target, hit) =>
            {
                if (c.card == thresher && target > 0 && s.On(c.id)
                    && (s.M(c.id).fl & SILENCED) == 0) foreach (int id in s.Beside(target)) s.Splash(c, id, hit);
            };

            // Twisted Monstrosity: at the end of each of its holder's turns, another pair.
            // Its printed Taunt and Elusive are the first pair: a swap takes them away too. A card in hand only shows what it
            // has beyond the printed words, so the loss is applied when it is played.
            ulong printed = D[Of("CATA_206")].Keys;
            Card("CATA_206").InHand(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                ref Held h = ref s.H(x.side, x.id);
                int old = h.d != 0 ? h.d : 1 | 5 << 4, n = 0, a = 0,
                    b = 0;
                for (int i = 0; i < 8; i++) for (int j = i + 1; j < 8; j++) if (old != (i + 1 | (j + 1) << 4)
                    && old != (j + 1 | (i + 1) << 4) && s.Roll(++n) == 0) { a = i; b = j; }
                h.fl &= ~(Bonus[(old & 15) - 1] | Bonus[(old >> 4) - 1]);
                h.fl |= (Bonus[a] | Bonus[b]) & ~printed;
                h.d = a + 1 | (b + 1) << 4;
            }).Reads(Pair).OnPlay((s, x) =>
            {
                if (x.held.d != 0
                    && s.On(x.id)) s.M(x.id).fl &= ~(printed & ~(Bonus[(x.held.d & 15) - 1] | Bonus[(x.held.d >> 4) - 1]));
            });

            // ---- Gronn Giant ----------------------------------------------------------------------------------------------
            Library.Rule(Ev.PlayCard, (s, x, e) => s.p[e.side].k[Paid] = e.n);
            Card("CATA_616").WithCost((Sim s, int side, ref Held h) => -s.p[side].k[Paid]);

            Genn();
        }

        /// Genn: becomes the Worgen King while the rest of its hand is all even or all odd.
        private static void Genn()
        {
            short genn = Of("CATA_615"), king = Of("CATA_615t"), cheap = Of("CATA_615e");
            D[genn].Done();
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++)
                    {
                        if (q.h[i].card != genn) continue;
                        int odd = -1;
                        bool same = true;
                        for (int j = 0; j < q.nh && same; j++) if (j != i)
                        {
                            int p = s.Cost(side, j) & 1;
                            if (odd < 0) odd = p;
                            else same = odd == p;
                        }
                        if (same) q.h[i].card = king;
                    }
                }
            });
            short[] basic = { Of("CS1h_001"), Of("CS2_017"), Of("CS2_034"), Of("CS2_049"), Of("CS2_056"), Of("CS2_083b"), Of("CS2_101"),
                Of("CS2_102"), Of("DS1h_292"), Of("HERO_10bp"), Of("HERO_11bp") };
            string[] upgraded = { "AT_132_PRIEST", "AT_132_DRUID", "AT_132_MAGE", "AT_132_SHAMAN", "AT_132_WARLOCK", "AT_132_ROGUE",
                "AT_132_PALADIN", "AT_132_WARRIOR", "AT_132_HUNTER", "HERO_10bp2", "HERO_11bp2" };
            int[] classes = { PRIEST, DRUID, MAGE, SHAMAN, WARLOCK, ROGUE, PALADIN, WARRIOR, HUNTER, DEMONHUNTER, DEATHKNIGHT };
            short[] better = new short[upgraded.Length];
            for (int i = 0; i < better.Length; i++) better[i] = Of(upgraded[i]);
            D[king].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int at = Array.IndexOf(classes, (int)q.cls);
                // Only the class's own basic power is upgraded (either printing of it).
                if (at >= 0 && q.power > 0 && D[q.power].Id == D[basic[at]].Id) s.SetPower(x.side, better[at]);
                s.DropFx(x.side, cheap);
                if (q.power > 0 && D[q.power].Cost != 1) s.AddFx(x.side, cheap, d: q.power);
            });
            D[cheap].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && h.id == 0 && h.card == s.p[side].power
                && h.card == s.D(x) ? cost + 1 - D[h.card].Cost : cost).Reads(e => 0);
            D[cheap].ReadByCard = true;
            // The engine writes the Cost on the power itself and keeps no enchantment.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                var power = c.Hero.HeroPower;
                if (power == null || side.nx >= Side.FxMax || power[Tag.COST] != 1
                    || power.Card.Cost == 1) return;
                foreach (var play in g.HistoryFacts.Query.Plays()) if (play.ControllerId == c.Id && play.DefinitionKnown
                    && play.DbfId == 123397)
                {
                    side.fx[side.nx++] = new Fx { code = cheap, id = power.Id, order = power.OrderOfPlay,
                    d = side.power };
                    return;
                }
            });

            Card("AT_132_WARRIOR").OnUse((s, x) => s.Armor(x.side, 4));
            Card("AT_132_MAGE").OnUse((s, x) => s.Hurt(x, x.target, 2));
            Card("AT_132_PRIEST").OnUse((s, x) => s.Mend(x, x.target, 4));
            Card("AT_132_DRUID").OnUse((s, x) => { s.Armor(x.side, 2); s.BuffTurn(Sim.Hero(x.side), 2); });
            Card("AT_132_HUNTER").OnUse((s, x) => s.Hurt(x, Sim.Hero(1 - x.side), 3)).Aims(0);
            short recruit = Of("CS2_101t");
            Card("AT_132_PALADIN").OnUse((s, x) => { s.Summon(x.side, recruit); s.Summon(x.side, recruit); });
            Card("AT_132_WARLOCK").OnUse((s, x) => s.Draw(x.side));
            short dagger = Of("AT_132_ROGUEt");
            D[dagger].Done();
            Card("AT_132_ROGUE").OnUse((s, x) => s.Equip(x.side, dagger));
            // Three of the engine's four choice cards are shown (not a Discover); the usual totem of the choice arrives.
            short[] choices = { Of("AT_132_SHAMANa"), Of("AT_132_SHAMANb"), Of("AT_132_SHAMANc"), Of("AT_132_SHAMANd") },
                totems = { NEW1_009, CS2_050, CS2_051, CS2_052 };
            foreach (short choice in choices) D[choice].Done();
            Card("AT_132_SHAMAN").OnUse((s, x) =>
            {
                int skip = s.Roll(4);
                s.Ask(x, 0, choices[skip == 0 ? 1 : 0], choices[skip <= 1 ? 2 : 1], choices[skip <= 2 ? 3 : 2]);
            })
                .OnPick((s, x, i) => s.Summon(x.side, totems[Array.IndexOf(choices, s.pick[i])]));
            Card("HERO_10bp2").OnUse((s, x) => s.BuffTurn(Sim.Hero(x.side), 2));
            Card("HERO_11bp2").OnUse((s, x) => s.Summon(x.side, Of("HERO_11bpt"), atk: 2));
        }
    }
}
