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

    /// Today's Standard Priest cards. Not written: CAP_800 (Reborn with full state), CATA_301 and TLC_821 (need a hook before healing).
    internal static class PoolPriest
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];

        internal static void Register()
        {
            Spells();
            Minions();
            Locations();
            Moons();
            Ghosts();
        }

        private static short Rnd(Sim s, Ctx x, OfflinePoolFilter f, PoolDestination to = PoolDestination.Summon) =>
            s.Random(f, x.side, x.card, to);

        private static void Spells()
        {
            Card("CORE_AT_055").OnCast((s, x) => s.Mend(x, x.target, 5));
            Card("CORE_CFM_604").OnCast((s, x) => { s.Mend(x, x.target, 12); s.Draw(x.side); });
            Card("CORE_CS1_112").OnCast((s, x) => { s.ZapAll(x, s.Mins(1 - x.side), 2); s.MendAll(x, s.Friends(x.side), 2); });
            Card("CORE_SW_442").OnCast((s, x) => s.Zap(x, x.target, 4));
            // Initiation: the copy is summoned while the dead one still takes its slot. A second cast finds only the corpse.
            Card("CORE_SCH_512").OnCast((s, x) =>
            {
                Min m;
                if (s.On(x.target)) { m = s.M(x.target); s.Zap(x, x.target, 4); if (s.Alive(x.target)) return; }
                else if (x.target > 0 && s.corpse.id == x.target) m = s.corpse; else return;
                s.Summon(x.side, m.card, tier: Library.IsSoldier(m.card) ? m.d2 : 0);
            });
            Card("DINO_428").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                s.SetStats(x.target, 8, 10);
                s.Key(x.target, LIFESTEAL);
                var l = s.Mins(1 - x.side, x.target);
                if (l.Any) s.Fight(s.Any(l), x.target, false);
            });
            Card("CATA_306").OnCast((s, x) => { if (!s.On(x.target)) return; s.Buff(x.target, 2, 3, ELUSIVE); s.Copy(x.target, x.side); });
            Card("CATA_306t1").OnCast((s, x) => s.Buff(x.target, 2, 3, ELUSIVE));
            Card("CATA_306t2").OnCast((s, x) => { if (s.On(x.target)) s.Copy(x.target, x.side); });
            Card("END_027").OnCast((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.MINION, race: Race.DRAGON, scope: PoolScope.Past), x.side, x.card),
                gifts: true));
            Card("TIME_447").OnCast((s, x) => { s.Key(x.target, DIVINE); HandHealth(s, x.side); });
            Card("TLC_815").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                bool kin = false;
                int school = D[x.card].School;
                for (int i = q.lastAt; i < q.turnAt; i++) kin |= D[q.play[i]].Type == Def.SPELL && D[q.play[i]].School == school;
                int times = 1;
                if (kin) { short twice = Of("TLC_251e"); times = s.HasFx(x.side, twice) ? 3 : 2; s.DropFx(x.side, twice); }
                for (int i = 0; i < times && s.Room(x.side) > 0; i++)
                {
                    short c = Rnd(s, x, OfflinePoolFilter.Random(type: CardType.MINION, minCost: 4, maxCost: 4));
                    if (c <= 0) continue;
                    int id = s.Summon(x.side, c);
                    if (id != 0) s.Key(id, TAUNT);
                }
            });
            Card("TLC_818").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                var raised = new Ids();
                for (int cost = 1; cost <= 3 && s.Room(x.side) > 0; cost++)
                {
                    // a Soldier costs double per tier
                    int n = 0, got = -1;
                    for (int i = 0; i < q.ndead; i++) if (D[q.dead[i]].Cost << q.deadTier[i] == cost && s.Roll(++n) == 0) got = i;
                    if (got < 0) continue;
                    int id = s.Summon(x.side, q.dead[got], tier: q.deadTier[got]);
                    if (id != 0) raised.Add(id);
                }
                foreach (int id in raised) if (s.On(id)) { s.Key(id, REBORN); s.M(id).fl &= ~WASREBORN; }
            });
            // Dark Terraforming: one wave, 1 less per slot away; a location ends that side.
            Card("BE_EVENT_102").OnCast((s, x) =>
            {
                if (!s.Find(x.target, out int side, out int at)) return;
                var q = s.p[side];
                int n = s.Boost(x, 5);
                var left = new Ids();
                var right = new Ids();
                for (int i = at - 1; i >= 0 && n - left.n - 1 > 0 && q.b[i].Minion; i--) left.Add(q.b[i].id);
                for (int i = at + 1; i < q.nb && n - right.n - 1 > 0 && q.b[i].Minion; i++) right.Add(q.b[i].id);
                s.Splash(x, x.target, n);
                for (int i = 0; i < Math.Max(left.n, right.n); i++)
                {
                    if (i < left.n) s.Splash(x, left[i], n - i - 1);
                    if (i < right.n) s.Splash(x, right[i], n - i - 1);
                }
                s.HurtAll(x, new Ids(), 0);      // lets the wave be heard
            });
            // Glade Ecologist's spell.
            Card("TLC_813").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                if (s.SideOf(x.target) == x.side) { s.Buff(x.target, 0, 2); return; }
                ref Min m = ref s.M(x.target);
                m.max -= 2;
                m.hp -= 2;
            });
        }

        private static void HandHealth(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION) q.h[i].hp += 2;
        }

        private static void Minions()
        {
            Card("CAP_803").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                int excess = 3 + 2 * s.CountFx(x.side, Of("CATA_216e")) - (q.maxHp - q.hp);
                s.Mend(x, Sim.Hero(x.side), 3);
                if (excess <= 0) return;
                var l = s.Living(s.Foes(x.side));
                if (l.Any) s.Hurt(x, s.Any(l), excess);
            });
            Card("CATA_304").OnPlay((s, x) => s.Hurt(x, x.id, 4));
            Card("CATA_305").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side && s.M(x.id).hp == s.M(x.id).max) s.Buff(x.id, 0, 3); });
            // Alexstrasza: the hero is set to 15; the next time it is at full Health, the enemy takes 15.
            short grant = Of("CATA_307e");
            Card("CATA_307").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.maxHp < 15) q.maxHp = 15;
                q.hp = 15;
                s.AddFx(x.side, grant);
                Full(s, x.side, grant);
            });
            D[grant].On(Ev.Heal, (s, x, e) => { if (e.who == Sim.Hero(x.side)) Full(s, x.side, grant); });
            // Full Health reached without a heal (Health set).
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++) if (s.HasFx(side, grant) && s.p[side].hp == s.p[side].maxHp)
                {
                    Full(s, side, grant);
                    s.Settle();
                }
            });

            Card("CORE_BAR_310").OnDeath((s, x) => s.MendAll(x, s.Friends(x.side), 8));
            int restored = K.New("restored health this turn", K.Turn, (g, c) => HealingRules.RestoredHealthThisTurn(c) ? 1 : 0);
            Library.Rule(Ev.Heal, (s, x, e) => s.p[e.other].k[restored] = 1);
            Card("CORE_BAR_313").OnPlay((s, x) => { if (s.p[x.side].k[restored] > 0) s.Buff(x.id, 3, 3); });
            // Calia: the highest printed Cost among the dead.
            Card("CORE_CATA_002").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int best = -1, n = 0, got = -1;
                for (int i = 0; i < q.ndead; i++)
                {
                    int c = D[q.dead[i]].Cost;
                    if (c > best) { best = c; n = 0; }
                    if (c == best && s.Roll(++n) == 0) got = i;
                }
                if (got >= 0) s.Summon(x.side, q.dead[got], tier: q.deadTier[got]);
            });
            Card("CORE_EX1_193").OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                int n = 0, at = -1;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && s.Roll(++n) == 0) at = i;
                if (at < 0) return;
                var h = q.d[at];
                h.id = 0;
                h.st = (ushort)(h.st & ~(Held.START | Held.PUB) | Held.NEW | Held.FOREIGN);
                s.ToHand(x.side, h);
            });
            Card("CORE_EX1_198").OnPlay((s, x) =>
            {
                if (!s.On(x.target)) return;
                int hp = s.HpOf(x.target);
                s.Destroy(x.target);
                if (s.On(x.id)) s.Buff(x.id, 0, hp);
            });
            Card("CORE_ICC_210").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var l = s.Living(s.Mins(x.side, x.id));
                if (l.Any) s.Buff(s.Any(l), 1, 1);
            });
            Card("CORE_ICC_214").OnDeath((s, x) => { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Destroy(s.Any(l)); });
            Card("CORE_RLK_814").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL && D[q.h[i].card].School == SHADOW)
                {
                    s.Buff(x.id, 1, 1);
                    return;
                }
            });
            Card("DINO_431").OnDeath((s, x) =>
            {
                short c = Rnd(s, x,
                    OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, keyword: GameTag.TAUNT));
                if (c > 0) s.Summon(x.side, c, s.Right(x));
            });
            Card("EDR_462").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                short c = Rnd(s, x, OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON),
                    PoolDestination.Hand);
                if (c > 0) s.ToHand(x.side, c);
            });
            Card("EDR_472").OnPlay((s, x) => { if (x.target != 0 && HoldsDear(s, x.side)) s.Hurt(x, x.target, 3); }).AimsWhen(HoldsDear);
            Card("FIR_777").OnPlay((s, x) => { if (s.p[x.side].k[K.PowersTurn] > 0) s.Buff(x.id, 3, 3); });
            Card("JAIL_434").OnDeath((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].Is(Held.FOREIGN)) q.h[i].mod--;
            });
            Card("JAIL_448").OnDeath((s, x) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    short c = Rnd(s, x, OfflinePoolFilter.Random(type: CardType.MINION, rarity: Rarity.LEGENDARY));
                    if (c <= 0) continue;
                    var h = Sim.Fresh(c);
                    h.fix = 1;
                    h.atk = (short)(1 - D[c].Atk);
                    h.hp = (short)(1 - D[c].Hp);
                    s.ToHand(x.side, h);
                }
            });
            Card("JAIL_942").Done().Keys |= CANTATTACK;      // the engine gives it by an aura; like a keyword, Silence takes it away
            Card("TIME_037").OnPlay((s, x) => { s.DrawWhere(x.side, h => D[h.card].Type == Def.MINION); HandHealth(s, x.side); });
            Card("TIME_427").OnPlay((s, x) => { if (s.On(x.target)) s.Hurt(x, x.target, s.HpOf(x.id)); });
            Card("TIME_429").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++)
                {
                    ref Held h = ref q.h[i];
                    if (h.card <= 0 || D[h.card].Type != Def.MINION) continue;
                    var d = D[h.card];
                    int v = Math.Max(d.Atk + h.atk, d.Hp + h.hp);
                    h.atk = (short)(v - d.Atk);
                    h.hp = (short)(v - d.Hp);
                }
            });
            Card("TIME_431").OnPlay((s, x) => { if (x.target != 0) s.Mend(x, x.target, s.HpOf(x.id)); });
            // Eternus: the Health of the copy in hand bounds the target.
            short eternus = Of("TIME_435");
            Card("TIME_435").OnPlay((s, x) => { if (s.On(x.target)) s.Steal(x.target, x.side); }).Aims(D[eternus].Aim, (s, side, id) =>
            {
                if (id < 0) return false;
                var q = s.p[side];
                int hp = 0;
                for (int i = 0; i < q.nh; i++) if (q.h[i].card == eternus) hp = Math.Max(hp, D[eternus].Hp + q.h[i].hp);
                return s.HpOf(id) <= hp;
            });
            Card("TLC_811").On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side && e.who > 0 && e.who != x.id) s.SetStats(e.who,
                    hp: s.HpOf(x.id));
            });
            Card("TLC_814").OnDeath((s, x) =>
            {
                for (int school = HOLY; school <= SHADOW; school++)
                {
                    short c = Rnd(s, x, OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: school), PoolDestination.Hand);
                    if (c > 0) s.ToHand(x.side, c);
                }
            });
            Card("TLC_819").WithCost((Sim s, int side, ref Held h) =>
            {
                if (side != s.cur || h.id == 0 || s.HandSlot(side, h.id) < 0) return 0;
                var q = s.p[side];
                bool holy = false, shadow = false;
                for (int i = q.turnAt; i < q.nplay; i++)
                {
                    var d = D[q.play[i]];
                    if (d.Type != Def.SPELL) continue;
                    holy |= d.School == HOLY;
                    shadow |= d.School == SHADOW;
                }
                return holy && shadow ? 1 - Sim.Printed(h) - h.mod : 0;
            });
            Card("TLC_820").OnDeath((s, x) => s.ToHand(x.side, Of("TLC_813")));
        }

        private static bool HoldsDear(Sim s, int side)
        {
            var q = s.p[side];
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.SPELL
                && s.Cost(side, i) >= 5) return true;
            return false;
        }

        private static void Full(Sim s, int side, short grant)
        {
            var q = s.p[side];
            if (q.hp != q.maxHp || q.hp <= 0) return;
            int n = s.CountFx(side, grant);
            if (n == 0) return;
            s.DropFx(side, grant);
            for (int i = 0; i < n; i++) s.Hurt(new Ctx { side = side, id = Sim.Hero(side), card = grant, host = Host.Hero, auto = true },
                Sim.Hero(1 - side), 15);
        }

        private static void Locations()
        {
            short present = Of("TIME_436t1"), future = Of("TIME_436t2");
            Card("TIME_436").NeedsRoom().OnUse((s, x) =>
            {
                short c = Rnd(s, x, OfflinePoolFilter.Random(CardType.MINION, minCost: 5, race: Race.DRAGON));
                if (c > 0) s.Summon(x.side, c, s.Right(x));
                Advance(s, x, present);
            });
            D[present].NeedsRoom().OnUse((s, x) => Dragons(s, x))
                .OnPick((s, x, i) => { s.Summon(x.side, s.pick[i], s.Right(x)); Advance(s, x, future); });
            D[future].NeedsRoom().OnUse((s, x) => Dragons(s, x))
                .OnPick((s, x, i) => { short c = s.pick[i]; s.Summon(x.side, c, s.Right(x)); s.Settle(); s.ToHand(x.side, c); });
        }

        // The engine spends the location only after the answer.
        private static void Dragons(Sim s, Ctx x)
        {
            if (s.On(x.id)) s.M(x.id).atkN = 0;
            s.Discover(x, s.Pool(OfflinePoolFilter.Discover(CardType.MINION, minCost: 5, race: Race.DRAGON), x.side, x.card,
                PoolDestination.Summon));
        }

        /// The location becomes its next stage; on the last charge it stays what it was.
        private static void Advance(Sim s, Ctx x, short next) { if (x.n > 1 && s.On(x.id)) s.M(x.id).card = next; }

        // ---- cards that wait for spells or turns --------------------------------------------------------------------------
        private static int Passed(IEntity e) => e is IPlayable p
            ? Math.Max(0, p.Card[GameTag.TAG_SCRIPT_DATA_NUM_1] - p[GameTag.TAG_SCRIPT_DATA_NUM_1]) : 0;

        /// d counts the spells cast while it is held; at the printed number the card becomes its Full Moon form.
        /// The Wish counts as a spell is cast; the others count a cast once it is done, and not the one that brought them.
        private static void Moon(string id, string full, Ev when)
        {
            short to = Of(full);
            Card(id).InHand(when, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id || when == Ev.AfterCast && x.held.born == s.step) return;
                int i = s.HandSlot(x.side, x.id);
                if (i < 0) return;
                ref Held h = ref s.p[x.side].h[i];
                if (++h.d >= D[h.card].Num1) { h.card = to; h.d = 0; h.mod = 0; }
            }).Reads(Passed);
        }

        private static void Moons()
        {
            Moon("EDR_460", "EDR_460t", Ev.Cast);
            Moon("EDR_461", "EDR_461t", Ev.AfterCast);
            Moon("FIR_918", "FIR_918t", Ev.AfterCast);
            Card("EDR_460").OnCast((s, x) => s.Zap(x, x.target, 6));
            Card("EDR_460t").OnCast((s, x) => s.Zap(x, x.target, 6));
            Card("EDR_461").OnCast((s, x) => Two(s, x, 3));
            Card("EDR_461t").OnCast((s, x) => Two(s, x, 6));
            Card("FIR_918").OnCast((s, x) => s.Buff(x.target, 3, 3));
            Card("FIR_918t").OnCast((s, x) => { s.Buff(x.target, 3, 3); s.ToHand(x.side, Of("FIR_918")); });

            // Smoldering Ascent: 1, 2, 3 over three of its owner's turns in hand, then it is discarded.
            Card("FIR_916").OnCast((s, x) => s.ZapAll(x, s.Mins(1 - x.side), 1 + x.held.d))
                .InHand(Ev.TurnEnd, (s, x, e) =>
                {
                    if (e.side != x.side) return;
                    int i = s.HandSlot(x.side, x.id);
                    if (i < 0) return;
                    if (s.p[x.side].h[i].d >= 2) s.Discard(x.side, i); else s.p[x.side].h[i].d++;
                }).Reads(e => e is IPlayable p && p.Zone?.Type == Zone.HAND ? Math.Max(0, p[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1) : 0);

            // Aviana: the third of its owner's turns that starts brings the Full Moon.
            short cycle = Of("EDR_895t"), moon = Of("EDR_895e");
            Card("EDR_895").OnPlay((s, x) => s.AddFx(x.side, cycle, d: 3));
            D[cycle].On(Ev.TurnStart, (s, x, e) =>
            {
                if (e.side != x.side || --s.D(x) > 0) return;
                s.AddFx(x.side, moon);
                s.EndFx(x);
            }).Reads(e => e[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            D[moon].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side ? 1 : cost);

            // Tyrande: the next 3 spells are cast a second time once the first is done. The note: the spell to repeat.
            short pull = Of("EDR_464e2");
            int repeat = K.NewNote("pull of the moon spell", K.Turn, null);
            Card("EDR_464").OnPlay((s, x) => s.AddFx(x.side, pull, d: 3));
            D[pull].Reads(e => e[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (e.card <= 0 || D[e.card].Type != Def.SPELL) return;
                var q = s.p[e.side];
                for (int i = q.nx - 1; i >= 0; i--) if (q.fx[i].code == pull)
                {
                    q.k[repeat] = e.who;
                    if (--q.fx[i].d <= 0) s.RemoveFxAt(e.side, i);
                }
            });
            Library.Rule(Ev.AfterCast, (s, x, e) =>
            {
                var q = s.p[e.side];
                if (q.k[repeat] == 0 || q.k[repeat] != e.who) return;
                q.k[repeat] = 0;
                s.CastFor(e.side, e.card, e.other, ask: true);
                s.Settle();
            });
        }

        private static void Two(Sim s, Ctx x, int cost)
        {
            for (int i = 0; i < 2; i++)
            {
                short c = Rnd(s, x,
                    OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost, maxCost: cost));
                if (c > 0) s.Summon(x.side, c);
            }
        }

        // ---- Follow the Ghosts ---------------------------------------------------------------------------------------------
        private static void Ghosts()
        {
            short follow = Of("CAP_802e1"), ghost = Of("CAP_802t");
            int playing = K.NewNote("following the ghosts played", K.Turn, null);
            D[follow].Keep();
            Card("CAP_802").OnCast((s, x) => Haunt(s, x.side, follow, ghost));
            // The hand card is gone before anyone hears of the play, so a note in the bag says which cards carry the effect.
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                var q = s.p[e.side];
                for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == follow
                    && q.bag[i].born == e.who) { q.k[playing]++; s.Unbag(e.side, i); }
            });
            Library.Rule(Ev.AfterPlay, (s, x, e) =>
            {
                var q = s.p[e.side];
                int n = q.k[playing];
                if (n == 0) return;
                q.k[playing] = 0;
                if (e.who > 0 && s.On(e.who)) while (s.M(e.who).Drop(follow)) { }
                for (int i = 0; i < n && s.winner < 0; i++) Haunt(s, e.side, follow, ghost);
            });
            Library.TurnEnds.Add((s, me) =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) while (q.h[i].With(follow)) Strip(ref q.h[i], follow);
                    for (int i = 0; i < q.nb; i++) while (q.b[i].Drop(follow)) { }
                }
            });
            Library.Quiet.Add(s => { for (int side = 0; side < 2; side++) Notes(s, s.p[side], side, follow); });
            Bridge.Extra.Add((g, c, side, see) => { if (see) Notes(null, side, 0, follow); });
        }

        private static void Haunt(Sim s, int side, short follow, short ghost)
        {
            s.Summon(side, ghost);
            var q = s.p[side];
            int n = 0, at = -1;
            for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && s.Cost(side, i) <= q.mana
                && s.Roll(++n) == 0) at = i;
            if (at < 0 || !q.h[at].Gain(follow)) return;
            var h = Sim.Fresh(follow);
            h.born = q.h[at].id;
            s.Bag(side, follow, h);
        }

        private static void Strip(ref Held h, short code)
        {
            if (h.e0.code == code)
            {
                h.e0 = h.e1;
                h.e1 = h.e2;
                h.e2 = default;
            }
            else if (h.e1.code == code) { h.e1 = h.e2; h.e2 = default; } else if (h.e2.code == code) h.e2 = default;
        }

        /// One note per effect on a hand card.
        private static void Notes(Sim s, Side q, int side, short follow)
        {
            for (int i = q.nbag - 1; i >= 0; i--) if (q.bagOf[i] == follow)
            {
                q.nbag--;
                Array.Copy(q.bag, i + 1, q.bag, i, q.nbag - i);
                Array.Copy(q.bagOf, i + 1, q.bagOf, i, q.nbag - i);
            }
            for (int i = 0; i < q.nh; i++)
                for (int k = 0; k < 3 && q.nbag < Side.DeckMax; k++)
                    if (q.h[i].E(k).code == follow)
                    {
                        var h = Sim.Fresh(follow);
                        h.born = q.h[i].id;
                        q.bagOf[q.nbag] = follow;
                        q.bag[q.nbag++] = h;
                    }
        }
    }
}
