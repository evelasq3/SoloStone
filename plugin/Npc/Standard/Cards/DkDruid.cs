namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using System.Linq;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// Death Knight and Druid.
    internal static class DkDruid
    {
        private static short Id(string id) => Of(id) is var i && i > 0 ? i : throw new ArgumentException(id);
        private static Def Card(string id) => D[Id(id)];
        private static OfflinePoolFilter Minions(int cost) => OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost);
        private static void SummonRandom(Sim s, Ctx x, OfflinePoolFilter filter, int at = -1, ulong keys = 0)
        {
            short c = s.Random(filter, x.side, x.card);
            if (c > 0) s.Summon(x.side, c, at, keys: keys);
        }

        internal static void Register()
        {
            Spells();
            Minions_();
            Talanji();
            More();
            Rest_();
            Azshara();
            Onyxia();
        }

        private static void Spells()
        {
            // Waveshaping: the pick is drawn, the other offers go to the bottom (index 0 of an ordered deck).
            Card("TIME_701").OnCast((s, x) => s.DiscoverDeck(x, h => true)).OnPick((s, x, i) =>
            {
                var q = s.p[x.side];
                for (int k = 0; k < s.npick || k < i; k++)
                {
                    if (k == i) continue;
                    int at = s.DeckSlot(x.side, s.pickId[k]);
                    if (at < 0) continue;
                    var h = q.d[at];
                    Array.Copy(q.d, 0, q.d, 1, at);
                    q.d[0] = h;
                }
                s.TakeId(x.side, s.pickId[i]);
            });
            // Soulrest Ceremony.
            short soulrest = Id("DINO_417e");
            Card("DINO_417").OnCast((s, x) => { foreach (int id in s.Mins(x.side)) s.Buff(id, 1, 0, RUSH, soulrest); });
            D[soulrest].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Destroy(x.id); });
            // Ebb and Flow: d is set once a minion is played while it is held.
            Card("TIME_702").InHand(Ev.PlayMinion, (s, x, e) => { if (e.side == x.side) s.D(x) = 1; })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1])
                .OnCast((s, x) => { s.Zap(x, x.target, 3); if (x.held.d != 0) s.Armor(x.side, 5); });
            // Horn of Plenty.
            Card("EDR_270").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, spellSchool: 4), x.side, x.card)))
                .OnPick((s, x, i) => s.Take(x, i, -2));
            // Talanji's Last Stand.
            short wish = Id("CATA_471e");
            Card("CATA_471").OnCast((s, x) => { foreach (int id in s.Mins(x.side)) s.Buff(id, 0, 0, 0, wish); });
            D[wish].OnDeath((s, x) => SummonRandom(s, x, Minions(4), s.Right(x)));
            Card("CORE_EDR_002").OnCast((s, x) => s.Buff(x.target, 0, 0, POISON));
            Card("JAIL_441").OnCast((s, x) => { s.Zap(x, x.target, 3); s.p[x.side].powerUses = 0; s.p[x.side].k[K.PowersTurn] = 0; });
            // Infested Breath and its Leech (the Leech steals 1, plus 1 per Hideous Husk).
            short leech = Id("EDR_810t"), husk = Id("EDR_810");
            Card("EDR_814").OnCast((s, x) => { s.Zap(x, x.target, 2); s.Summon(x.side, leech); });
            D[leech].On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side || !s.Alive(x.id)) return;
                var foes = s.Living(s.Foes(x.side));
                if (!foes.Any) return;
                int low = int.MaxValue, n = 0, who = 0;
                foreach (int id in foes)
                {
                    int hp = s.HpOf(id);
                    if (hp < low) { low = hp; n = 0; }
                    if (hp == low && s.Roll(++n) == 0) who = id;
                }
                int amount = Math.Max(0, Math.Min(1 + s.CountOf(x.side, husk), low));
                if (who < 0) { var q = s.p[1 - x.side]; q.maxHp -= amount; q.hp -= amount; }
                else { ref Min m = ref s.M(who); m.max -= (short)amount; m.hp -= (short)amount; }
                var me = s.p[x.side];
                me.maxHp += amount;
                me.hp += amount;
            });
            // Memoriam Manifest: the dearest dead Undead (a heralded Soldier counts its tier).
            Card("TIME_616").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                if (s.Room(x.side) == 0) return;
                int best = -1, n = 0, at = -1;
                for (int i = 0; i < q.ndead; i++)
                {
                    var d = D[q.dead[i]];
                    if (!d.Is(UNDEAD) && !d.Is(ALL)) continue;
                    int cost = d.Cost << Math.Min(2, (int)q.deadTier[i]);
                    if (cost > best) { best = cost; n = 0; }
                    if (cost == best && s.Roll(++n) == 0) at = i;
                }
                if (at >= 0) s.Summon(x.side, q.dead[at], tier: q.deadTier[at]);
            });
        }

        private static void Minions_()
        {
            Card("RLK_708").OnPlay((s, x) => s.Draw(x.side)).OnDeath((s, x) => s.Draw(x.side));
            // Amirdrassil: d is the number the next use has (0 before the first).
            Card("FIR_907").Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1] > 1 ? e[Tag.TAG_SCRIPT_DATA_NUM_1] : 0).OnUse((s, x) =>
            {
                int n = Math.Max(1, s.M(x.id).d);
                s.M(x.id).d = n + 1;
                int at = s.SlotOf(x.id);
                if (!s.Retire(x)) at++;
                if (s.Room(x.side) > 0) SummonRandom(s, x, Minions(n), at);
                s.Armor(x.side, n);
                s.Draw(x.side, n);
                s.Refill(x.side, n);
            });
            // Tower of Ghouls.
            short ghoul = Id("HERO_11bpt");
            Card("JAIL_440").On(Ev.Damage, (s, x, e) =>
            {
                if (e.who != x.id) return;
                int at = s.Right(x);
                for (int i = 0; i < 2; i++) s.Summon(x.side, ghoul, Math.Min(at + i, s.p[x.side].nb));
            });
            // Sawbones.
            Card("JAIL_444").OnPlay((s, x) =>
            {
                var l = s.Living(s.Mins(x.side, x.id));
                foreach (int id in l) s.Destroy(id);
                s.Settle();
                for (int i = 0; i < l.n && s.winner < 0; i++) { s.Draw(x.side); s.Refill(x.side, 1); }
            });
            // Emergency Surgery: all four arrive first, then attack one by one.
            short nurse = Id("JAIL_454t");
            Card("JAIL_454").OnCast((s, x) =>
            {
                var l = new Ids();
                for (int i = 0; i < 4; i++) { int id = s.Summon(x.side, nurse); if (id != 0) l.Add(id); }
                foreach (int id in l) { if (!s.Alive(x.target) || s.winner >= 0) break; if (s.Alive(id)) s.Fight(id, x.target, false); }
            });
            D[nurse].Done();
            Card("JAIL_202").WithAura((s, x) => { if (s.cur == x.side) s.Lend(Sim.Hero(x.side), 1); });
            // Staff of Trickery: the discount is the hero's Attack as it was when the attack ended.
            var druid = new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DRUID);
            Card("JAIL_875").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                var c = x;
                c.n = s.HeroAtk(x.side);
                c.auto = false;
                s.Discover(c, s.Pool(druid, x.side, x.card));
            }).OnPick((s, x, i) => s.Take(x, i, -x.n));
        }

        private static void Talanji()
        {
            short bwon = Id("TIME_619t"), power = Id("TIME_619e"), longevity = Id("TIME_619e2"), speed = Id("TIME_619e3");
            short[] options = { Id("TIME_619t3"), Id("TIME_619t4"), Id("TIME_619t5") };
            var boons = new[] { (power, TAUNT), (longevity, LIFESTEAL), (speed, RUSH) };
            ulong Granted(Sim s, int side) { ulong k = 0; foreach (var (fx, key) in boons) if (s.HasFx(side, fx)) k |= key; return k; }
            foreach (var (fx, key) in boons)
            {
                ulong k = key;
                D[fx].Keep().WithAura((s, x) =>
                {
                    var q = s.p[x.side];
                    for (int i = 0; i < q.nb; i++) if (q.b[i].card == bwon) s.Lend(q.b[i].id, 0, 0, k);
                });
            }
            void Give(Sim s, Ctx x, int i)
            {
                int which = Array.IndexOf(options, s.pick[i]);
                if (which < 0) return;
                s.AddFx(x.side, boons[which].Item1);
                s.Refresh();
            }
            void Choose(Sim s, Ctx x) => s.Ask(x, 0, options[0], options[1], options[2]);
            Card("TIME_619").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                bool died = false;
                for (int i = 0; i < q.ndead; i++) died |= q.dead[i] == bwon;
                if (died) s.Summon(x.side, bwon); else s.DrawWhere(x.side, h => h.card == bwon);
                s.Then(x, Choose);
            }).OnPick(Give);
            Card("TIME_619t2").OnCast((s, x) => { s.ZapAll(x, s.Foes(x.side), 2); if (s.p[1 - x.side].hp > 0) Choose(s, x); }).OnPick(Give);
            foreach (short o in options) D[o].Done();
            // The boons' aura also marks Bwonsamdi in a hand; the engine gets to it once no question is open.
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                {
                    ulong k = 0;
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) if (q.h[i].card == bwon) q.h[i].fl |= k != 0 ? k : k = Granted(s, side);
                }
            });
            D[bwon].OnDeath((s, x) =>
            {
                int cost = 4 + 2 * (s.CountFx(x.side, power) + s.CountFx(x.side, longevity) + s.CountFx(x.side, speed));
                if (s.Room(x.side) > 0) SummonRandom(s, x, Minions(cost), s.Right(x), Granted(s, x.side));
            });
        }

        private static readonly int HeroAttacks = K.New("hero attacks this game", K.Game, (g, c) => g.HistoryFacts.Query.AttacksFinished()
            .Where(f => f.ControllerId == c.Id && f.AttackerType == CardType.HERO && f.ReachedCombat).Select(f => f.AttackId).Distinct()
            .Count());

        private static void More()
        {
            var druid = new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.DRUID);
            // Secret Ingredient.
            Card("JAIL_201").Done();
            Card("JAIL_201a").OnCast((s, x) => s.BuffTurn(Sim.Hero(x.side), 2));
            Card("JAIL_201b").OnCast((s, x) =>
            {
                short c = s.Random(druid, x.side, x.card, PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });
            Card("JAIL_872").On(Ev.AfterAttack, (s, x, e) => { if (e.who == Sim.Hero(x.side)) s.Draw(x.side); });
            // Merithra: d is the mana spent while it was held.
            var dragons = OfflinePoolFilter.Random(type: CardType.MINION, race: SabberStoneCore.Enums.Race.DRAGON);
            Card("CATA_140").InHand(Ev.Spend, (s, x, e) => { if (e.side == x.side) s.D(x) += e.n; })
                .Reads(e => e is SabberStoneCore.Model.Entities.IPlayable p && p.Zone?.Type == Zone.HAND
                ? p.Game.HistoryFacts.Query.ManaSpentWhileHolding(p.Id, p.Controller.Id) : 0)
                .OnPlay((s, x) =>
                {
                    for (int n = Sim_HandRoom(s, x.side); n > 0; n--)
                    {
                        short c = s.Random(dragons, x.side, x.card, PoolDestination.Hand);
                        if (c == 0) continue;
                        var h = Sim.Fresh(c);
                        if (x.held.d >= 25) h.fix = 1;
                        s.ToHand(x.side, h);
                    }
                });
            short ossodon = Id("TLC_443t");
            Card("TLC_443").OnDeath((s, x) => s.Summon(x.side, ossodon, s.Right(x)));
            D[ossodon].Done();
            // Falric: the doubled Corpses are the core's (GainCorpses).
            var spends = new bool[N];
            for (int i = 1; i < N; i++) { var c = Cards.FromId(D[i].Id); spends[i] = c != null && c[Tag.CORPSE_SPENDER] != 0; }
            Card("CORE_EDR_003").OnPlay((s, x) => s.DrawWhere(x.side, h => spends[h.card]));
            Card("TLC_EVENT_402").OnDeath((s, x) => s.DestroyAll(s.AllMinions(x.side)));
            Arrival();
            var blood = OfflinePoolFilter.Random(keyword: (Tag)2196);
            Card("CORE_RLK_066").OnPlay((s, x) => { if (s.SpendCorpses(x.side, 1)) s.Discover(x, s.Pool(blood, x.side, x.card)); });
            Card("CATA_780").OnPlay((s, x) => s.Herald(x));
            // Husk: a lasting grant on the player; it spends up to 20 Corpses when the hero would die.
            short eternal = Id("TIME_618e");
            Card("TIME_618").OnPlay((s, x) => { if (!s.HasFx(x.side, eternal)) s.AddFx(x.side, eternal); });
            D[eternal].Keep();
            Library.Saved += (s, side) =>
            {
                if (s.p[side].hp > 0 || !s.HasFx(side, eternal)) return;
                s.DropFx(side, eternal);
                int paid = Math.Min(20, s.p[side].k[K.Corpses]);
                if (paid > 0 && s.SpendCorpses(side, paid)) s.p[side].hp = s.p[side].maxHp = paid;     // the engine sets maximum Health too
            };
            Card("CATA_156").OnCast((s, x) => { s.Herald(x); s.ZapAll(x, s.Mins(1 - x.side), 4); });
            // Infest the Scullery.
            Library.Rule(Ev.AfterAttack, (s, x, e) => { if (e.who < 0) s.p[e.side].k[HeroAttacks]++; });
            Card("JAIL_200").OnCast((s, x) =>
            {
                int n = 2 + s.p[x.side].k[HeroAttacks];
                for (int i = 0; i < 2; i++) if (s.Room(x.side) > 0) SummonRandom(s, x, Minions(n));
            });
            // Widow's Bite, Feast, Banquet.
            short feast = Id("JAIL_436t"), banquet = Id("JAIL_436t2");
            Card("JAIL_436").OnCast((s, x) => { s.BuffTurn(Sim.Hero(x.side), 1); s.Armor(x.side, 1); s.ToHand(x.side, feast); });
            D[feast].OnCast((s, x) => { s.BuffTurn(Sim.Hero(x.side), 2); s.Armor(x.side, 2); s.ToHand(x.side, banquet); });
            D[banquet].OnCast((s, x) => { s.BuffTurn(Sim.Hero(x.side), 4); s.Armor(x.side, 4); });
            Card("CATA_467").On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                var l = s.Mins(x.side);
                if (l.Any) s.Buff(s.Any(l), 2, 0);
            });
            Card("RLK_707").OnCast((s, x) => s.BuffAll(s.Mins(x.side), s.SpendCorpses(x.side, 5) ? 3 : 1, 0));
            // Azshara's Triumph.
            var expensive = OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8);
            Card("CATA_136").OnCast((s, x) =>
            {
                s.together = 1;
                for (int i = 0; i < 5; i++)
                {
                    short c = s.Random(expensive, x.side, x.card, PoolDestination.Hand);
                    if (c == 0) continue;
                    var h = Sim.Fresh(c);
                    h.atk = D[c].Atk;
                    h.hp = D[c].Hp;
                    s.IntoDeck(x.side, h);
                }
                s.together = 0;
            });
            // Raven Idol.
            Card("Core_LOE_115").Done();
            Card("LOE_115a").OnCast((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION), x.side, x.card)));
            Card("LOE_115b").OnCast((s, x) => s.Discover(x, s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL), x.side, x.card)));
            short golem = Id("CATA_135t");
            Card("CATA_135").OnCast((s, x) =>
            {
                int a = s.Summon(x.side, golem), b = s.Summon(x.side, golem), mana = Math.Max(0, s.p[x.side].mana);
                s.SpendMana(x.side, mana);
                if (mana > 0) { s.Buff(a, mana, mana); s.Buff(b, mana, mana); }
            });
            D[golem].Done();
            // Chef Neth'rek: after five of your turns, 10 Mana.
            short soup = Id("JAIL_860e");
            Card("JAIL_860").OnStart((s, x) =>
            {
                var q = s.p[x.side];
                if (s.HasFx(x.side, soup)) return;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card <= 0 || D[q.d[i].card].Cost > 3) return;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card <= 0 || D[q.h[i].card].Cost > 3 && q.h[i].card != GAME_005) return;
                s.AddFx(x.side, soup, 5);
            });
            D[soup].Lasts(5, 1).OnExpire((s, x) => { var q = s.p[x.side]; q.crystals = q.mana = 10; q.locked = 0; });
            Card("JAIL_866").OnCast((s, x) =>
            {
                bool big = s.p[x.side].crystals >= 10;
                int a = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION), b = s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                if (!big) return;
                foreach (int id in new[] { a, b }) if (id != 0 && s.HandSlot(x.side, id) >= 0)
                {
                    ref Held h = ref s.H(x.side, id);
                    h.atk += 3;
                    h.hp += 3;
                }
            });
            Card("JAIL_507").OnPlay((s, x) =>
            {
                int cost = s.p[x.side].crystals >= 10 ? 6 : 2;
                SummonRandom(s, x, OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost, keyword: Tag.TAUNT),
                    s.Right(x));
            });
            // Living Roots.
            short sapling = Id("AT_037t");
            Card("CORE_AT_037").Done();
            Card("AT_037a").OnCast((s, x) => s.Zap(x, x.target, 2));
            Card("AT_037b").OnCast((s, x) => { s.Summon(x.side, sapling); s.Summon(x.side, sapling); });
            D[sapling].Done();
            short longneck = Id("DINO_130t");
            Card("DINO_130").OnDeath((s, x) => { s.Summon(x.side, longneck, s.Right(x)); s.BuffAll(s.Mins(x.side), 1, 1); });
            D[longneck].Done();
            // Ravenous Flock.
            short flock = Id("TLC_232e"), hatchling = Id("TLC_237t");
            Card("TLC_232").OnCast((s, x) => s.AddFx(x.side, flock));
            D[flock].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side) return;
                s.EndFx(x);
                for (int i = 0; i < 3; i++) s.Summon(x.side, hatchling);
            });
            D[hatchling].Done();
            Card("CATA_138").OnCast((s, x) => { int n = s.Mins(x.side).n; s.Buff(x.target, n, n); });
            Card("TLC_233").OnPlay((s, x) =>
            {
                foreach (int id in s.Mins(x.side, x.id)) if (s.M(id).Attack <= 2) s.Buff(id, 1, 1, TAUNT);
            });
            // Overheat.
            Card("FIR_906").OnCast((s, x) =>
            {
                s.BuffAll(s.Mins(x.side), 1, 1);
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL && D[q.h[i].card].School == NATURE
                    && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                s.Discard(x.side, at);
                s.BuffAll(s.Mins(x.side), 1, 1);
            });
            Card("DINO_432").OnCast((s, x) => { s.SetStats(x.target, 5, 4); s.Key(x.target, STEALTH); s.Draw(x.side, 2); });
            Card("RLK_503").OnPlay((s, x) => s.GainCorpses(x.side, 1));
            Card("EDR_816").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.BuffAll(s.Mins(x.side, x.id), 1, 0); });
            short footman = Id("RLK_061t");
            Card("RLK_061").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side == x.side && s.Alive(x.id) && s.Room(x.side) > 0
                    && s.SpendCorpses(x.side, 1)) s.Summon(x.side, footman);
            });
            D[footman].Done();
        }

        private static int Sim_HandRoom(Sim s, int side) => Side.HandMax - s.p[side].nh;

        /// Arrival of the Old Gods.
        private static void Arrival()
        {
            short watch = Id("BE_EVENT_100e");
            Card("BE_EVENT_100").OnCast((s, x) =>
            {
                for (int i = 0; i < 2; i++) s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION);
                s.Refill(x.side, 5);
                s.AddFx(x.side, watch);
            });
            D[watch].WithAura((s, x) => s.p[x.side].afl |= ONLYMINIONS).ThisTurn();
        }

        private static void Rest_()
        {
            // Dread Raptor. Kindred: a Beast or Undead was played on this player's last turn.
            Card("TLC_432").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION && D[q.d[i].card].HasRattle
                    && s.Cost(x.side, ref q.d[i], false) <= 3 && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                bool kindred = false;
                int own = D[x.card].Races;
                for (int i = q.lastAt; i < q.turnAt; i++)
                {
                    var d = D[q.play[i]];
                    if (d.Type == Def.MINION && ((d.Races & own) != 0 || d.Is(ALL))) kindred = true;
                }
                int id = s.Take(x.side, at);
                if (!kindred || id == 0 || s.HandSlot(x.side, id) < 0) return;
                ref Held h = ref s.H(x.side, id);
                h.fix = 0;
                h.mod = 0;
                h.tmod = 0;
            });
            short drake = Id("CATA_465t");
            Card("CATA_465").OnCast((s, x) =>
            {
                var l = new Ids();
                for (int i = 0; i < 5; i++) { int id = s.Summon(x.side, drake); if (id != 0) l.Add(id); }
                if (s.SpendCorpses(x.side, 8)) foreach (int id in l) s.Key(id, RUSH);
            });
            D[drake].Done();
            Card("CORE_RLK_062").OnPlay((s, x) =>
            {
                if (!s.On(x.id)) return;
                int at = s.SlotOf(x.id);
                for (int i = 0; i < 2; i++) s.Copy(x.id, x.side, Math.Min(at + i + 1, s.p[x.side].nb));
            });
            Card("CORE_RLK_657").OnPlay((s, x) => s.Armor(x.side, 6)).OnDeath((s, x) => s.Armor(x.side, 6));
            // Finality, and the passive Blessing it imbues: the first Undead played each turn gains Attack.
            Card("END_003").OnCast((s, x) => { s.DrawWhere(x.side, h => D[h.card].Is(UNDEAD) || D[h.card].Is(ALL)); s.Imbue(x.side, 2); });
            int undead = K.New("undead played under the Blessing", K.Turn, (g, c) => c[(Tag)31020] == g.Turn ? 1 : 0);
            Card("END_003p").On(Ev.PlayMinion, (s, x, e) =>
            {
                if (e.side != x.side || !D[e.card].Is(UNDEAD) && !D[e.card].Is(ALL)) return;
                if (s.p[x.side].k[undead] == 0 && ++s.p[x.side].k[undead] > 0) s.Buff(e.who, s.p[x.side].pd, 0);
            });
            // Shadows of Yesterday: each Shade gets two different Bonus Effects.
            short shade = Id("TIME_610t2");
            var bonus = new[] { TAUNT, WINDFURY, DIVINE, POISON, ELUSIVE, RUSH, LIFESTEAL, REBORN };
            Card("TIME_610").OnCast((s, x) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    int id = s.Summon(x.side, shade);
                    if (id == 0) continue;
                    int a = s.Roll(bonus.Length), b = s.Roll(bonus.Length - 1);
                    if (b >= a) b++;
                    s.Key(id, bonus[a] | bonus[b]);
                }
            });
            D[shade].Done();
            // Ursoc: what it killed in combat waits in the bag (d: which Ursoc) and comes back with its Deathrattle.
            short ursoc = Id("EDR_819");
            Card("EDR_819").OnPlay((s, x) =>
            {
                var l = s.Living(s.AllMinions(x.side, x.id));
                while (l.Any && s.winner < 0 && s.Alive(x.id))
                {
                    int id = s.Any(l);
                    l.Remove(id);
                    if (s.Alive(id) && !s.M(id).Has(IMMUNE)) s.Fight(x.id, id, false);
                }
            }).On(Ev.Dealt, (s, x, e) =>
            {
                if (e.who != x.id || s.cur != x.side || e.other <= 0 || !s.On(e.other) || s.Alive(e.other)) return;
                var m = s.M(e.other);
                if (!m.Minion) return;
                var q = s.p[x.side];
                for (int i = 0; i < q.nbag; i++) if (q.bagOf[i] == ursoc && q.bag[i].id == e.other) return;
                s.Bag(x.side, ursoc, new Held { id = e.other, card = m.card, fix = -1, d = x.id, d2 = Library.Tiered(m.card) ? m.d2 : 0 });
            }).OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int at = s.Right(x);
                for (int i = 0; i < q.nbag && s.Room(x.side) > 0; i++)
                    if (q.bagOf[i] == ursoc && q.bag[i].d == x.id
                        && s.Summon(x.side, q.bag[i].card, Math.Min(at, q.nb), tier: q.bag[i].d2) != 0) at++;
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                    for (int i = s.p[side].nbag - 1; i >= 0; i--) if (s.p[side].bagOf[i] == ursoc
                        && !s.On(s.p[side].bag[i].d)) s.Unbag(side, i);
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                foreach (var m in c.BoardZone)
                    if (m.Card.Id == "EDR_819")
                        foreach (var q in SabberStoneCore.Actions.PayloadRules.Entries(m, 31405))
                            if (side.nbag < Side.DeckMax)
                            {
                                var p = (SabberStoneCore.Model.Entities.IPlayable)q;
                                side.bagOf[side.nbag] = ursoc;
                                side.bag[side.nbag++] = new Held { id = p.Id, card = Of(p.Card.Id),
                                    fix = -1, d = m.Id };
                            }
            });
        }

        /// Lady Azshara: one of her two locations is empowered, the other destroyed, wherever they are.
        private static void Azshara()
        {
            short well = Id("TIME_211t1"), city = Id("TIME_211t2"), wellUp = Id("TIME_211t1t"), cityUp = Id("TIME_211t2t"),
                lady = Id("TIME_211");
            void Empower(Sim s, int side, short keep, short up, short lose, short lost)
            {
                var q = s.p[side];
                for (int i = q.nh - 1; i >= 0; i--) if (q.h[i].card == keep) q.h[i].card = up;
                    else if (q.h[i].card == lose || q.h[i].card == lost) s.RemoveHand(side, i);
                for (int i = q.nd - 1; i >= 0; i--) if (q.d[i].card == keep) q.d[i].card = up;
                    else if (q.d[i].card == lose || q.d[i].card == lost) s.RemoveDeck(side, i);
                for (int i = 0; i < q.nb; i++) if (q.b[i].card == keep) q.b[i].card = up;
                    else if (q.b[i].card == lose || q.b[i].card == lost) s.Destroy(q.b[i].id);
            }
            D[lady].Done();
            Card("TIME_211a").OnCast((s, x) => Empower(s, x.side, city, cityUp, well, wellUp));
            Card("TIME_211b").OnCast((s, x) => Empower(s, x.side, well, wellUp, city, cityUp));
            var spells = OfflinePoolFilter.Random(type: CardType.SPELL);
            D[well].OnUse((s, x) =>
            {
                for (int n = Side.HandMax - s.p[x.side].nh; n > 0; n--)
                {
                    short c = s.Random(spells, x.side, lady, PoolDestination.Hand);
                    if (c == 0) break;
                    var h = Sim.Fresh(c);
                    h.st |= Held.TEMP;
                    s.ToHand(x.side, h);
                }
            });
            D[wellUp].OnUse((s, x) =>
            {
                for (int n = Side.HandMax - s.p[x.side].nh; n > 0; n--)
                {
                    short c = s.Random(spells, x.side, lady, PoolDestination.Hand);
                    if (c == 0) break;
                    var h = Sim.Fresh(c);
                    h.st |= Held.TEMP;
                    h.Gain(TIME_211t1te);
                    s.ToHand(x.side, h);      // cast twice: Sim.PlayCard
                }
            });
            D[TIME_211t1te].Done();
            // A location's target is asked for when it is used, not when it is played: ask only while one stands ready.
            Test Stands(short card) => (s, side) =>
            {
                var q = s.p[side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].card == card && q.b[i].atkN == 0 && q.b[i].hp > 0) return true;
                return false;
            };
            // The copy arrives to the right of the location, or where it stood on its last charge.
            int Place(Sim s, Ctx x) => s.On(x.id) ? s.SlotOf(x.id) + 1 : x.pos;
            D[city].Aims(Def.Mine | Def.Minions | Def.Must).AimsWhen(Stands(city)).NeedsRoom()
                .OnUse((s, x) => s.Copy(x.target, x.side, Place(s, x)));
            D[cityUp].Aims(Def.Mine | Def.Minions | Def.Must).AimsWhen(Stands(cityUp)).NeedsRoom().OnUse((s, x) =>
            {
                int id = s.Copy(x.target, x.side, Place(s, x));
                if (id != 0) s.Buff(id, s.M(id).Attack, s.M(id).hp);
            });
        }

        /// Arisen Onyxia and its wings. Health lost by damage is turned round just before it lands; Health paid for a card just after.
        private static void Onyxia()
        {
            short queen = Id("CATA_155");
            bool First(Sim s, Ctx x)
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nb; i++) if (q.b[i].card == queen && q.b[i].Text
                    && (q.b[i].fl & DEAD) == 0) return q.b[i].id == x.id;
                return false;
            }
            Sim.BeforeAny = true;
            D[queen].On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.who != Sim.Hero(x.side) || s.cur != x.side || !First(s, x)) return;
                var q = s.p[x.side];
                int lost = s.amount - Math.Min(q.armor, s.amount);
                if (lost <= 0) return;
                q.maxHp += lost;
                q.hp += 2 * lost;
            })
            // d: mana was spent for the card being played, so it was not paid with Health.
                .On(Ev.Spend, (s, x, e) => { if (e.side == x.side) s.D(x) = 1; })
                .On(Ev.Power, (s, x, e) => s.D(x) = 0).On(Ev.Prepared, (s, x, e) => s.D(x) = 0).On(Ev.AfterPlay, (s, x, e) => s.D(x) = 0)
                .On(Ev.PlayCard, (s, x, e) =>
                {
                    if (e.side != x.side || e.who == x.id || e.n <= 0 || s.D(x) != 0 || D[e.card].Pay > 1 || s.cur != x.side
                        || !First(s, x)) return;
                    var q = s.p[x.side];
                    q.maxHp += e.n;
                    q.hp += 2 * e.n;
                });
            foreach (string id in new[] { "CATA_155t", "CATA_155t1" })
            {
                short wing = Id(id);
                D[wing].OnEnter((s, x) =>
                {
                    int n = D[wing].Num1 << s.M(x.id).d2;
                    short c = s.Random(Minions(n), x.side, x.card, PoolDestination.Hand);
                    if (c > 0) { var h = Sim.Fresh(c); h.st |= Held.PAYHP; s.ToHand(x.side, h); }
                    if (s.On(x.id)) s.M(x.id).d2 = 0;      // the engine keeps the stats, not the tier
                });
            }
        }
    }
}
