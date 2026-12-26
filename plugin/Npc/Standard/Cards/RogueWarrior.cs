namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Rogue and Warrior cards of the meta.
    internal static class RogueWarrior
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static OfflinePoolFilter Minions(Race race) => OfflinePoolFilter.Random(type: CardType.MINION, race: race);

        // Aya replaces the player's Coins (the engine keeps the definition on the player).
        private static readonly int Coins = K.NewNote("coin replacement", K.Game, (g, c) => c[(Tag)32318] is var v && v > 0
            ? Db.Of(Cards.FromAssetId(v)) : 0);
        private static short CoinOf(Sim s, int side) => s.p[side].k[Coins] > 0 ? (short)s.p[side].k[Coins] : GAME_005;
        private static void Coin(Sim s, int side, int n = 1) { for (int i = 0; i < n; i++) s.ToHand(side, CoinOf(s, side)); }
        private static bool[] coins;

        private static readonly int TwoMana = K.New("cards played for 2 mana", K.Game, (g, c) => g.HistoryFacts.Query.Payments()
            .Count(f => f.ControllerId == c.Id && f.ActionKind == HistoryPaymentKind.Play && f.Mana == 2 && f.Health == 0));
        private static readonly int Shuffles = K.New("shuffles into own deck", K.Game, (g, c) =>
            g.HistoryFacts.Query.Events<ShuffleOperationFact>().Where(f => f.ControllerId == c.Id && f.DestinationControllerId == c.Id)
            .Select(f => f.OperationId).Distinct().Count());
        private static readonly int LastShuffle = K.NewNote("last shuffle", K.Game, null),
            NewShuffle = K.New("that was a new shuffle", K.Game, null);
        // Warptooth: the friendly characters hurt on this turn (filled by the reader from the history), and that one is due.
        private static readonly int Hurt0 = K.NewNote("hurt 0", K.Turn, null), Hurt1 = K.NewNote("hurt 1", K.Turn, null),
            Hurt2 = K.NewNote("hurt 2", K.Turn, null), Hurt3 = K.NewNote("hurt 3", K.Turn, null),
            Due = K.New("warptooth due", K.Game, null);

        // Kindred: was a Dragon played on the player's last finished turn? (the turn counters of the history start over for a player who is read again)
        private static readonly int DragonNow = K.New("dragons this turn", K.Game, (g, c) => c == g.CurrentPlayer
            ? DragonPlays(g, c, g.Turn) : 0);
        private static readonly int DragonLast = K.New("dragons last turn", K.Game, (g, c) =>
        {
            int last = 0;
            foreach (var t in g.HistoryFacts.Query.Events<TurnStartedFact>()) if (t.ControllerId == c.Id && t.Turn < g.Turn) last = t.Turn;
            return last == 0 ? 0 : DragonPlays(g, c, last);
        });
        private static int DragonPlays(Game g, Controller c, int turn) => g.HistoryFacts.Query.Plays()
            .Count(f => f.ControllerId == c.Id && f.Turn == turn && f.DefinitionKnown && Db.Of(Cards.FromAssetId(f.DbfId)) is var i
            && i > 0 && D[i].Type == Def.MINION && (D[i].Is(DRAGON) || D[i].Is(ALL)));

        internal static void Register()
        {
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                var d = D[e.card];
                if (d.Type == Def.MINION && (d.Is(DRAGON) || d.Is(ALL))) s.p[e.side].k[DragonNow]++;
            });
            Library.Rule(Ev.TurnEnd, (s, x, e) => { var k = s.p[e.side].k; k[DragonLast] = k[DragonNow]; k[DragonNow] = 0; });

            coins = new bool[N];
            for (int i = 1; i < N; i++)
            {
                var c = Cards.FromId(D[i].Id);
                coins[i] = c != null && (c[(Tag)2088] == 1 || c.AssetId == 1746 || c.AssetId == 58596);
            }

            // ---- spells -------------------------------------------------------------------------------------------------
            D[Of("FIR_939")].OnCast((s, x) =>
            {
                s.Zap(x, x.target, 2);
                if (x.target > 0 && !s.Alive(x.target)) s.Destroy(x.target);
                s.Discover(x, s.Pool(new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.WARRIOR,
                    type: CardType.MINION), x.side, x.card), gifts: true);
            });
            D[CATA_785].OnCast((s, x) => s.Herald(x)).OnCombo((s, x) =>
            {
                s.Herald(x);
                if (x.target != 0) s.Zap(x, x.target, 3);
            }).AimsWhen((s, side) => s.p[side].k[K.Cards] > 0);
            D[CORE_EX1_129].OnCast((s, x) => { s.ZapAll(x, s.Mins(1 - x.side), 1); s.Draw(x.side); });
            D[Of("CATA_582")].OnCast((s, x) => { s.ZapAll(x, AllMinions(s), 1); s.BuffTurn(Sim.Hero(x.side), 3); });
            D[Of("CORE_EX1_606")].OnCast((s, x) => { s.Armor(x.side, 5); s.Draw(x.side); });
            D[Of("CAP_105")].OnCast((s, x) =>
            {
                if (!s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.PIRATE), x.side, x.card)))
                    Cannons(s, x.side);
            }).OnPick((s, x, i) => { s.Take(x, i); Cannons(s, x.side); });
            D[CORE_CS2_072].OnCast((s, x) => s.Zap(x, x.target, 2));
            D[Of("CATA_EVENT_402")].OnCast((s, x) => { s.Destroy(x.target); Coin(s, 1 - x.side); }).OnCombo((s, x) =>
            {
                s.Destroy(x.target);
                Coin(s, 1 - x.side);
                Coin(s, x.side);
            });
            D[Of("CORE_EX1_391")].OnCast((s, x) => { s.Zap(x, x.target, 2); if (s.Alive(x.target)) s.Draw(x.side); });
            D[Of("TIME_715")].WithCost((Sim s, int side, ref Held h) =>
            {
                int n = 0;
                var q = s.p[1 - side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].Minion && (q.b[i].fl & UNTOUCHABLE) == 0) n++;
                return -n;
            }).OnCast((s, x) => s.Draw(x.side, 2));
            D[Of("CATA_581")].OnCast((s, x) =>
            {
                var l = AllMinions(s);
                int n = 1 + s.SpellPower(x.side);
                for (int q = 0; q < 2; q++) for (int i = 0; i < s.p[q].nb; i++) if (s.p[q].b[i].Minion) n++;
                s.HurtAll(x, l, n);
            });
            D[Of("CORE_CS2_108")].OnCast((s, x) => s.Destroy(x.target));
            // Tokens with the legendary frame count, so the rarity rule of the core is replaced.
            var last = D[Of("CATA_203")];
            last.Reqs.RemoveAll(r => r.Item1 == PlayReq.REQ_LEGENDARY_TARGET);
            last.OnCast((s, x) => s.Destroy(x.target)).Aims(last.Aim, (s, side, id) => id > 0 && D[s.M(id).card].Legendary);
            // Nightmare Fuel: copies of minions in the other deck, each weighted by how often it is there.
            D[Of("EDR_528")].OnCast((s, x) => Fuel(s, x, false)).OnCombo((s, x) => Fuel(s, x, true));
            // Follow the Fuse: the shot, then a playable Pirate takes the text over until the turn ends.
            short fuse = Of("CAP_101e");
            D[Of("CAP_101")].OnCast(Fuse);
            D[fuse].Keep();
            Library.Rule(Ev.AfterPlay, (s, x, e) =>
            {
                if (e.who <= 0 || !s.On(e.who) || !s.M(e.who).With(fuse)) return;
                s.M(e.who).Drop(fuse);
                Fuse(s, new Ctx { side = e.side, id = e.who, card = fuse, host = Host.Min, pos = s.SlotOf(e.who), auto = true });
            });
            Library.TurnEnds.Add((s, me) =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) if (q.h[i].With(fuse)) Drop(ref q.h[i], fuse);
                    for (int i = 0; i < q.nb; i++) if (q.b[i].With(fuse)) q.b[i].Drop(fuse);
                }
            });
            D[Of("CAP_102")].OnCast((s, x) => { s.Draw(x.side, 2); Cannons(s, x.side); });
            D[Of("END_000")].OnCast((s, x) => { s.Zap(x, x.target, 2); s.Imbue(x.side); });
            D[Of("TIME_711")].OnCast((s, x) => Flashback(s, x, 0)).OnCombo((s, x) => Flashback(s, x, 1));
            D[Of("JAIL_474")].OnCast((s, x) =>
            {
                int n = s.p[x.side].k[TwoMana];
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8), x.side, x.card,
                        PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c, -Math.Min(n, 100));
                }
            });
            Library.Rule(Ev.PlayCard, (s, x, e) => { if (e.n == 2 && D[e.card].Pay == 0) s.p[e.side].k[TwoMana]++; });
            D[Of("CAP_001")].OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                s.Buff(x.target, 3, 0);
                if (!s.M(x.target).Has(STEALTH)) return;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Zap(x, s.Any(l), s.M(x.target).Attack);
            });
            D[Of("TIME_001")].OnCast((s, x) =>
            {
                for (int i = 0; i < 3 && s.winner < 0; i++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (!l.Any) break;
                    s.Zap(x, s.Any(l), 2);
                    s.Settle();
                }
            });
            // Shuffles are counted once per card effect, however many cards it puts in; a Trade is none.
            Library.Rule(Ev.Shuffle, (s, x, e) =>
            {
                var q = s.p[e.side];
                q.k[NewShuffle] = 0;
                if (e.side != e.other || D[e.card].Tradeable) return;
                if (q.nd > 0 && q.d[q.nd - 1].card == e.card
                    && q.d[q.nd - 1].Is(Held.PUB)) return;      // put on top (Sweet Dreams), not shuffled
                int key = (s.turn * 1000 + s.step) * 32768 + e.card;
                if (q.k[LastShuffle] == key || s.together > 1) return;
                if (s.together == 1) s.together = 2;
                q.k[LastShuffle] = key;
                q.k[NewShuffle] = 1;
                q.k[Shuffles]++;
            });
            D[Of("TLC_517")].OnCast((s, x) => s.Zap(x, x.target, 1 + s.p[x.side].k[Shuffles]));
            D[Of("TLC_513")].On(Ev.Shuffle, (s, x, e) =>
            {
                if (e.side == x.side && s.p[x.side].k[NewShuffle] > 0) s.Step(x, 5,
                    Of("TLC_513t"));
            })
                .Reads(e => e is SabberStoneCore.Model.Entities.Spell p && p.Zone?.Type == Zone.SECRET ? p.QuestProgress : 0);
            D[Of("TLC_518")].OnCast((s, x) => s.IntoDeck(x.side, Of("TLC_513t2"), 3));
            D[Of("JAIL_225")].OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                short c = s.M(x.target).card;
                int id = x.target;
                s.Zap(x, id, 3);
                if (!s.Alive(id)) { var h = Sim.Fresh(c); h.fix = 2; Alone(s, x.side); s.IntoDeck(x.side, h); }
            });
            D[Of("EDR_531")].OnCast((s, x) => { if (!s.Alive(x.target)) return; s.Destroy(x.target); s.Armor(x.side, 8); });
            D[Of("TIME_873")].OnCast((s, x) => { s.Armor(x.side, 10); for (int i = 0; i < 2; i++) s.Summon(1 - x.side, Of("TIME_873t")); });
            D[Of("TLC_601")].OnCast((s, x) =>
            {
                for (int i = 0; i < 5 && s.p[x.side].armor > 0 && s.winner < 0; i++)
                {
                    s.p[x.side].armor--;
                    s.ZapAll(x, AllMinions(s), 1);
                    s.Settle();
                }
            });
            D[Of("TIME_750")].OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                    && s.Cost(x.side, i) >= 5) { s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION); return; }
            });
            D[Of("JAIL_386")].OnCast((s, x) => { s.Armor(x.side, 2); s.IntoDeck(x.side, Of("JAIL_386t"), 5); });
            D[Of("JAIL_386t")].OnCast((s, x) => s.Armor(x.side, 2)).OnDrawn((s, x) => { s.Armor(x.side, 2); s.Draw(x.side); });

            // ---- minions ------------------------------------------------------------------------------------------------
            short warp = Of("JAIL_421");
            D[warp].Done();
            Library.Rule(Ev.Damage, (s, x, e) =>
            {
                if (e.side != s.cur) return;
                var k = s.p[e.side].k;
                int who = e.who;
                if (k[Hurt0] != who && k[Hurt1] != who && k[Hurt2] != who && k[Hurt3] != who)
                {
                    if (k[Hurt0] == 0) k[Hurt0] = who;
                    else if (k[Hurt1] == 0) k[Hurt1] = who; else if (k[Hurt2] == 0) k[Hurt2] = who; else if (k[Hurt3] == 0) k[Hurt3] = who;
                }
                if (k[Hurt3] != 0 && Waits(s.p[e.side], warp)) k[Due] = 1;
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    if (q.k[Due] == 0) continue;
                    for (int i = 0; i < q.nh && q.nb < 7; i++) if (q.h[i].card == warp)
                    {
                        var h = q.h[i];
                        s.RemoveHand(side, i--);
                        var m = s.Body(warp, h);
                        m.id = h.id;
                        s.Put(side, m);
                    }
                    for (int i = 0; i < q.nd && q.nb < 7; i++) if (q.d[i].card == warp)
                    {
                        var h = q.d[i];
                        s.RemoveDeck(side, i--);
                        s.Put(side, s.Body(warp, h));
                    }
                    if (!Waits(q, warp)) q.k[Due] = 0;
                }
                s.Settle();
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                if (c != g.CurrentPlayer) return;
                int n = 0;
                var had = new int[4];
                foreach (var f in g.HistoryFacts.Query.Damage(g.HistoryFacts.Query.ThisTurn))
                {
                    if (n == 4) break;
                    if (f.Amount <= 0 || f.VictimControllerId != c.Id) continue;
                    int who = f.VictimId == c.Hero.Id ? Sim.Hero(c == g.Player1 ? 0 : 1) : f.VictimId;
                    if (Array.IndexOf(had, who, 0, n) < 0) had[n++] = who;
                }
                side.k[Hurt0] = had[0];
                side.k[Hurt1] = had[1];
                side.k[Hurt2] = had[2];
                side.k[Hurt3] = had[3];
            });
            // Agent of the Old Ones: the chosen card becomes a Coin.
            D[Of("CATA_200")].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) l.Add(q.h[i].id);
                s.AskIds(x, 0, l);
            })
                .OnPick((s, x, i) =>
                {
                    int at = s.HandSlot(x.side, s.pickId[i]);
                    if (at < 0) return;
                    var h = Sim.Fresh(CoinOf(s, x.side), (ushort)(Held.NEW | s.p[x.side].h[at].st & Held.TEMP
                        | (s.p[x.side].h[at].Is(Held.START | Held.KEPT) ? Held.KEPT : 0)));
                    h.id = s.pickId[i];
                    h.born = s.step;
                    s.p[x.side].h[at] = h;
                });
            D[Of("JAIL_720")].OnDeath((s, x) => Coin(s, x.side));
            D[Of("CAP_003")].On(Ev.AfterAttack, (s, x, e) => { if (e.who == x.id) s.Draw(x.side); });
            D[Of("CAP_005")].On(Ev.Attack, (s, x, e) =>
            {
                if (e.side != x.side || e.who <= 0 || !s.M(e.who).Has(STEALTH)) return;
                var q = s.p[x.side];
                if (q.nh > 0) q.h[s.Roll(q.nh)].mod -= 3;
            });
            D[Of("CAP_000")].On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side && e.who > 0 && s.M(e.who).Has(STEALTH)) s.Buff(e.who, 2,
                    2);
            });
            // Cannonmaster and the Cannoneers. Captain Crowley adds a shot.
            D[Of("CAP_107")].OnPlay((s, x) => s.ToHand(x.side, Of("CAP_107t")));
            D[Of("CAP_107t")].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) Fire(s, x.side, x.id); });
            D[Of("CAP_106")].OnPlay((s, x) =>
            {
                int a = s.Summon(x.side, Of("CAP_107t"), s.Right(x));
                if (a != 0) s.Summon(x.side, Of("CAP_107t"), s.SlotOf(a) + 1);
            });
            // Blastpowder Engineer: Pirates hit one harder on their owner's turn.
            short powder = Of("CAP_104");
            Sim.BeforeAny = true;
            D[powder].On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || s.cur != x.side || e.srcCard <= 0 || !D[e.srcCard].Is(PIRATE)) return;
                int from = e.src == 0 ? -1 : s.SideOf(e.src);
                if (from == x.side || from < 0 && e.side != x.side) s.amount++;
            });
            // Coins: counterfeits of every kind. Which kind an enemy took is known once one has been played.
            var kinds = new[] { Of("JAIL_504t"), Of("JAIL_504t2"), Of("JAIL_504t3") };
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                if (q.k[Coins] == 0) return;
                short c = 0;
                for (int i = 0; i < q.nplay; i++) if (Array.IndexOf(kinds, q.play[i]) >= 0) c = q.play[i];
                q.k[Coins] = c != 0 ? c
                    : kinds[roll(3)];
            });
            D[Of("JAIL_504")].OnPlay((s, x) => s.Ask(x, 0, Of("JAIL_504t"), Of("JAIL_504t2"), Of("JAIL_504t3"))).OnPick((s, x, i) =>
            {
                var q = s.p[x.side];
                q.k[Coins] = s.pick[i];
                for (int k = 0; k < q.nh; k++) if (q.h[k].card == GAME_005) q.h[k].card = s.pick[i];
                Coin(s, x.side, 3);
            });
            var golems = new short[30];
            for (int i = 0; i < 30; i++) golems[i] = Of("CFM_712_t" + (i + 1).ToString("00"));
            int jade = K.New("jade golems", K.Game, (g, c) => c.JadeGolem);
            foreach (short g in golems) if (g > 0) D[g].Done();
            Card("JAIL_504t").OnCast((s, x) =>
            {
                s.GainMana(x.side, 1);
                int n = s.p[x.side].k[jade]++;
                s.Summon(x.side, golems[Math.Min(n, 29)]);
            });
            Card("JAIL_504t2").OnCast((s, x) =>
            {
                s.GainMana(x.side, 1);
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Zap(x, s.Any(l), 2);
            });
            // Kazakus Potion: two different parts, d and d2 count them from 1. Only Heart of Fire (part 1) takes a target, which must then be chosen.
            string[] parts = { "CFM_621t2", "CFM_621t3", "CFM_621t4", "CFM_621t5", "CFM_621t6", "CFM_621t8", "CFM_621t9", "CFM_621t10",
                "CFM_621t37" };
            var asset = parts.Select(id => Cards.FromId(id).AssetId).ToArray();
            var potion = Card("JAIL_504t3p");
            potion.Reads(e => e is IPlayable p ? Array.IndexOf(asset, p.Card[Tag.MODULAR_ENTITY_PART_1]) + 1 : 0, e => e is IPlayable p
                ? Array.IndexOf(asset, p.Card[Tag.MODULAR_ENTITY_PART_2]) + 1 : 0);
            short fire = Of("CFM_621t2"), demon = Of("CFM_621_m4");
            D[demon].Done();
            potion.HandAim = h => D[h.d == 1 || h.d2 == 1 ? fire : (short)0];
            potion.OnCast((s, x) => { Part(s, x, x.held.d); Part(s, x, x.held.d2); });
            void Part(Sim s, Ctx x, int part)
            {
                switch (part)
                {
                    case 1: if (x.target != 0) s.Zap(x, x.target, 3); break;
                    case 2: s.Armor(x.side, 4); break;
                    case 3: s.ZapAll(x, s.AllMinions(x.side), 2); break;
                    case 4: { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Freeze(s.Any(l)); break; }
                    case 5: s.BuffAll(s.Mins(x.side), 0, 2); break;
                    case 6: s.Draw(x.side); break;
                    case 7:
                    {
                        short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON), x.side, Of("JAIL_504"),
                            PoolDestination.Hand);
                        if (c > 0) s.ToHand(x.side, c);
                        break;
                    }
                    case 8: s.Summon(x.side, demon); break;
                    case 9:
                    {
                        var q = s.p[x.side];
                        if (q.ndead == 0 || q.nb >= 7) break;
                        int at = s.Roll(q.ndead);
                        s.Summon(x.side, q.dead[at], tier: q.deadTier[at]);
                        break;
                    }
                }
            }
            Card("JAIL_504t3").OnCast((s, x) =>
            {
                s.GainMana(x.side, 1);
                int a = s.Roll(9), b = s.Roll(8);
                if (b >= a) b++;
                var h = Sim.Fresh(potion.id);
                h.d = a + 1;
                h.d2 = b + 1;
                s.ToHand(x.side, h);
            });
            D[Of("TLC_522")].OnPlay(Fan).OnCombo((s, x) => { Fan(s, x); s.Settle(); Fan(s, x); })
                .OnDeath(Fan);      // with Combo the engine casts it twice
            D[Of("CATA_201")].OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                int[] l = new int[7], o = new int[7];
                int n = 0;
                for (int i = 0; i < q.nb; i++) if (q.b[i].Minion)
                {
                    int j = n++;
                    while (j > 0 && o[j - 1] > q.b[i].order) { o[j] = o[j - 1]; l[j] = l[j - 1]; j--; }
                    o[j] = q.b[i].order;
                    l[j] = q.b[i].id;
                }
                for (int i = 0; i < n; i++) s.Bounce(l[i]);
            });
            D[Of("CAP_004")].OnDeath((s, x) => s.Draw(1 - x.side, 2));
            D[Of("CAP_004a")].Done();
            D[Of("CAP_004b")].Done();
            D[Of("EDR_456")].OnPlay((s, x) =>
            {
                if (HoldsDragon(s, x.side)) s.Discover(x,
                    s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DRAGON), x.side, x.card), gifts: true);
            });
            D[Of("EDR_457")].OnPlay((s, x) => { if (HoldsDragon(s, x.side)) s.Equip(x.side, Of("EDR_457t")); });
            D[Of("EDR_457t")].Done();
            D[Of("TIME_034")].OnPlay((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    short c = s.Random(OfflinePoolFilter.Random(type: CardType.WEAPON), x.side, x.card,
                        PoolDestination.Other);
                    if (c > 0) s.Equip(i == 0 ? x.side : 1 - x.side, c);
                }
                var q = s.p[x.side];
                if (q.wCard > 0) { q.wAtk++; q.wDur++; }
            });
            D[Of("TLC_600")].WithCost((Sim s, int side, ref Held h) => s.p[side].k[DragonLast] > 0 ? -2 : 0)
                .OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 5); s.Armor(x.side, 5); });
            D[Of("TIME_713")].OnPlay((s, x) => s.Summon(1 - x.side, Of("TIME_713t")));
            D[Of("TIME_713t")].OnDeath((s, x) => { var q = s.p[1 - x.side]; while (q.nh < Side.HandMax) Coin(s, 1 - x.side); });
            D[Of("EDR_527")].OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                if (q.nd == 0) return;
                var cards = new short[q.nd];
                for (int i = 0; i < q.nd; i++) cards[i] = q.d[i].card;
                while (s.p[x.side].nh < Side.HandMax)
                {
                    short c = s.Random(cards);
                    if (c <= 0) break;
                    int n = 0, at = 0;
                    for (int i = 0; i < q.nd; i++) if (q.d[i].card == c && s.Roll(++n) == 0) at = i;
                    var h = q.d[at];
                    h.id = 0;
                    h.st = Held.NEW;
                    h.mod -= 3;
                    if (s.ToHand(x.side, h) == 0) break;
                }
            });
            D[Of("CATA_158")].OnDeath((s, x) => s.Herald(x));
            // Sinestra: her wings bring spells of other classes, and those are cast twice.
            short sinestra = Of("CATA_154");
            Library.Layout(sinestra, 1, 0);
            D[sinestra].On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side || D[e.card].Cls == NEUTRAL || (D[e.card].Classes >> s.p[x.side].cls & 1) != 0) return;
                s.CastFor(x.side, e.card, e.other);      // a target the first cast killed is kept, not replaced
            });
            foreach (short wing in new[] { Of("CATA_154t"), Of("CATA_154t1") })
                D[wing].OnEnter((s, x) =>
                {
                    int n = Math.Max(1, D[x.card].Num1) << s.M(x.id).d2;
                    short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.SPELL), x.side, x.card,
                        PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c, -n);
                    if (s.On(x.id)) s.M(x.id).d2 = 0;
                });
            D[Of("CORE_DRG_024")].OnPlay((s, x) =>
            {
                short c = s.Random(Minions(Race.PIRATE), x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });
            // Picklock: cost, stats and damage are the mana left; h.d is that number plus one while it is in a hand.
            short pick = Of("JAIL_501");
            D[pick].WithCost((Sim s, int side, ref Held h) => Math.Max(1, s.p[side].mana) - D[h.card].Cost)
                .Reads(e => e[(Tag)31262])
                .OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, x.held.d > 0 ? x.held.d - 1 : Math.Max(1, x.paid)); });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) if (q.h[i].card == pick)
                    {
                        int now = Math.Max(1, q.mana), had = q.h[i].d > 0 ? q.h[i].d - 1 : D[pick].Atk;
                        q.h[i].atk += (short)(now - had);
                        q.h[i].hp += (short)(now - had);
                        q.h[i].d = now + 1;
                    }
                }
            });
            // Lotus Troublemaker: one shot more for every 2-mana card played while it waits.
            Hook count = (s, x, e) =>
            {
                if (e.side != x.side || e.n != 2 || e.who == x.id || D[e.card].Pay != 0) return;
                if (x.host == Host.Hand) s.H(x.side, x.id).d++; else s.Dk(x.side, x.id).d++;
            };
            D[Of("JAIL_470")].InHand(Ev.PlayCard, count).InDeck(Ev.PlayCard, count)
                .Reads(e => e is IPlayable p && (p.Zone?.Type == Zone.HAND || p.Zone?.Type == Zone.DECK)
                ? p.Game.HistoryFacts.Query.TwoManaPlaysWhileInHandOrDeck(p.Id, p.Controller.Id) : 0)
                .OnPlay((s, x) =>
                {
                    for (int i = 0; i <= x.held.d && s.winner < 0; i++)
                    {
                        var l = s.Living(s.Foes(x.side));
                        if (!l.Any) return;
                        s.Hurt(x, s.Any(l), 1);
                        s.Settle();
                    }
                });
            D[Of("DINO_408")].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.nh == 0) return;
                var h = q.h[0];
                s.RemoveHand(x.side, 0);
                s.Join(x.side);
                Alone(s, x.side);
                s.IntoDeck(x.side,
                    new Held { id = h.id, card = h.card, fix = -1, st = (ushort)(h.st & (Held.START | Held.NEW)) });
            })
                .OnDeath((s, x) => s.Draw(x.side, 2 * Library.RattleTimes(s, x.side)));      // the core runs a weapon's Deathrattle once
            // Master Dusk, his Ninjas and his Hero Power.
            short ninja = Of("TLC_513t2"), shell = Of("TLC_513e2");
            D[ninja].OnDrawn((s, x) =>
            {
                int at = s.HandSlot(x.side, x.id);
                if (at < 0) return;
                var h = s.p[x.side].h[at];
                s.RemoveHand(x.side, at);
                if (s.Room(x.side) > 0) { var m = s.Body(ninja, h); m.id = h.id; s.Put(x.side, m); }
                s.Draw(x.side);
            });
            D[Of("TLC_513t")].OnPlay((s, x) =>
            {
                if (!s.HasFx(x.side, shell)) s.AddFx(x.side, shell);
                for (int i = 0; i < 2; i++) s.Summon(x.side, ninja);
            });
            D[shell].On(Ev.Death, (s, x, e) =>
            {
                if (e.side == x.side && e.card == ninja)
                {
                    Alone(s, x.side);
                    s.IntoDeck(x.side, ninja);
                }
            });
            D[Of("TLC_513hp")].OnUse((s, x) => { for (int i = 0; i < 2; i++) s.DrawWhere(x.side, h => !h.Is(Held.START)); });
            // The Blood Fighters: each one's Deathrattle brings another from the hand.
            short logosh = Of("TIME_850"), broll = Of("TIME_850t"), valeera = Of("TIME_850t1");
            Do fighter = (s, x) =>
            {
                var q = s.p[x.side];
                if (q.nb >= 7) return;
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if ((q.h[i].card == logosh || q.h[i].card == broll || q.h[i].card == valeera)
                    && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.h[at];
                int to = s.Right(x);
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                var m = s.Body(h.card, h);
                m.id = h.id;
                int id = s.Put(x.side, m, to);
                if (id == 0) return;
                s.Buff(id, 5, 5, x.card == broll ? TAUNT : x.card == valeera ? ELUSIVE : 0);
                if (x.card != logosh || !s.Alive(id)) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Fight(id, s.Any(l), false);
            };
            D[logosh].OnDeath(fighter);
            D[broll].OnDeath(fighter);
            D[valeera].OnDeath(fighter);
            // Rampaging Hound: every enemy minion attacks it, oldest first.
            D[Of("JAIL_435")].OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                var q = s.p[foe];
                int[] l = new int[7], o = new int[7];
                int n = 0;
                for (int i = 0; i < q.nb; i++) if (q.b[i].Here)
                {
                    int j = n++;
                    while (j > 0 && o[j - 1] > q.b[i].order) { o[j] = o[j - 1]; l[j] = l[j - 1]; j--; }
                    o[j] = q.b[i].order;
                    l[j] = q.b[i].id;
                }
                for (int i = 0; i < n && s.winner < 0; i++) { if (!s.Alive(x.id)) break; if (s.Alive(l[i])) s.Fight(l[i], x.id, false); }
            });
            D[Of("DINO_401")].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != x.id || e.other <= 0 || s.SideOf(e.other) == x.side) return;
                int other = e.other;
                s.Settle();
                var l = s.Mins(1 - x.side);
                l.Remove(other);
                s.HurtAll(x, l, s.On(x.id) ? s.M(x.id).Attack : D[x.card].Atk);
            });

            // ---- weapons, locations, Hero Power -------------------------------------------------------------------------
            D[Of("TLC_478")].On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.HurtAll(x, AllMinions(s), 1); });
            D[Of("JAIL_503")].WithCost((Sim s, int side, ref Held h) =>
            {
                int n = 0;
                var q = s.p[side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && coins[q.h[i].card]) n++;
                return -n;
            })
                    .OnDeath((s, x) => s.Draw(x.side, Library.RattleTimes(s, x.side)));
            D[Of("CAP_103")].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                short cannon = Of("CAP_107t");
                foreach (int id in s.Mins(x.side)) if (s.On(id) && s.M(id).card == cannon && s.M(id).Text && s.Alive(id)) Fire(s, x.side,
                    id);
            });
            // Bulwark of Azzinoth takes the hit itself.
            D[Of("CORE_BT_781")].On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.who != Sim.Hero(x.side) || s.p[x.side].wDur <= 0
                    || s.amount <= 0) return;
                s.amount = 0;
                s.p[x.side].wDur--;
            });
            D[Of("CATA_584")].OnUse((s, x) =>
            {
                var q = s.p[x.side];
                int n = 3;
                for (int i = q.turnAt; i < q.nplay; i++) if (D[q.play[i]].Type == Def.SPELL
                    && D[q.play[i]].School == FIRE) { n = 6; break; }
                s.Missiles(x, () => s.Foes(x.side), n);
            });
            // A location's target belongs to its use; the core also asks for it when the card is played, so it is only there while one can be used.
            short depths = Of("CORE_REV_990");
            D[depths].OnUse((s, x) => { s.Buff(x.target, 2, 0); s.Hurt(x, x.target, 1); })
                .Aims(D[depths].Aim & ~(Def.Must | Def.Optional),
                (s, side, id) =>
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nb; i++) if (q.b[i].card == depths && q.b[i].atkN <= 1
                        && q.b[i].hp > 0) return true;
                    return false;
                });
            D[Of("END_000p")].OnUse((s, x) =>
            {
                int n = s.p[x.side].pd;
                short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.MINION), x.side, x.card,
                    PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c, -n);
            })
                .If((s, side) => s.p[side].nh < Side.HandMax);
        }

        /// The next card put into this deck is an effect of its own, even when it looks like the last one.
        private static void Alone(Sim s, int side) => s.p[side].k[LastShuffle] = 0;
        private static Ids AllMinions(Sim s) { var l = s.Mins(0); foreach (int id in s.Mins(1)) l.Add(id); return l; }
        private static bool HoldsDragon(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                && D[q.h[i].card].Is(DRAGON)) return true;
            return false;
        }
        private static bool Waits(Side q, short card)
        {
            for (int i = 0; i < q.nh; i++) if (q.h[i].card == card) return true;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card == card) return true;
            return false;
        }
        private static void Drop(ref Held h, short code)
        {
            if (h.e0.code == code)
            {
                h.e0 = h.e1;
                h.e1 = h.e2;
                h.e2 = default;
            }
            else if (h.e1.code == code) { h.e1 = h.e2; h.e2 = default; } else if (h.e2.code == code) h.e2 = default;
        }
        private static void Cannons(Sim s, int side) { for (int i = 0; i < 2; i++) s.Summon(side, Of("CAP_107t")); }
        private static void Fire(Sim s, int side, int id)
        {
            int shots = 1 + s.CountOf(side, Of("CAP_106"));
            for (int i = 0; i < shots && s.winner < 0; i++)
            {
                var l = s.Living(s.Foes(side));
                if (!l.Any) return;
                s.Hurt(new Ctx { side = side, id = id, card = Of("CAP_107t"), host = Host.Min, pos = s.SlotOf(id), auto = true }, s.Any(l),
                    1);
                s.Settle();
            }
        }
        private static void Fan(Sim s, Ctx x) => s.CastFor(x.side, CORE_EX1_129);
        private static void Fuse(Sim s, Ctx x)
        {
            var l = s.Living(s.Foes(x.side));
            if (l.Any) s.Zap(x, s.Any(l), 2);
            s.Settle();
            if (s.winner >= 0) return;
            var q = s.p[x.side];
            int n = 0, at = -1;
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Is(PIRATE)
                && s.Cost(x.side, i) <= q.mana && s.Roll(++n) == 0) at = i;
            if (at >= 0) q.h[at].Gain(Of("CAP_101e"));
        }
        private static void Fuel(Sim s, Ctx x, bool gifts)
        {
            var q = s.p[1 - x.side];
            int n = 0;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0
                && D[q.d[i].card].Type == Def.MINION) n++;
            var l = new short[n];
            n = 0;
            for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0
                && D[q.d[i].card].Type == Def.MINION) l[n++] = q.d[i].card;
            s.Discover(x, l, gifts: gifts);
        }
        private static void Flashback(Sim s, Ctx x, int atk)
        {
            for (int i = 0; i < 2; i++)
            {
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 1, maxCost: 1, scope: PoolScope.Past), x.side,
                    x.card, PoolDestination.Summon);
                if (c <= 0) continue;
                int id = s.Summon(x.side, c);
                if (id != 0 && atk > 0) s.Buff(id, atk, 0);
            }
        }
    }
}
