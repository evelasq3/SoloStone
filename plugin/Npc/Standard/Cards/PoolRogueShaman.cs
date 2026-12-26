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

    /// Today's Standard: Rogue and Shaman cards.
    internal static class PoolRogueShaman
    {
        private static Def Card(string id) => D[Of(id) is var i && i > 0 ? i : throw new ArgumentException(id)];
        private static OfflinePoolFilter OtherClass(CardType type, int minCost = -1, int maxCost = -1) =>
            minCost < 0 ? new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: type)
            : maxCost < 0 ? new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: type, minCost: minCost)
            : new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: type, minCost: minCost, maxCost: maxCost);
        private static OfflinePoolFilter MinionCost(int min, int max) =>
            OfflinePoolFilter.Random(type: CardType.MINION, minCost: min, maxCost: max);

        private static readonly int NextMana = K.New("mana next turn", K.Game, (g, c) => c[(Tag)32810]);
        private static readonly int Followed = K.NewNote("follow grant played", K.Game, null);
        private static readonly int EndsTurn = K.New("slice and dice ends the turn", K.Game, null);
        private static readonly int Burned = K.NewNote("card that just burned", K.Turn, null);
        private static int shuffleCounter = -1;
        // The counter of another card file: looked up when first needed, after all files have registered theirs.
        private static int Shuffles
        {
            get { if (shuffleCounter < 0) shuffleCounter = Array.IndexOf(K.Name, "shuffles into own deck"); return shuffleCounter; }
        }

        private static short[] locks;

        internal static void Register()
        {
            Rogue();
            Shaman();
        }

        // ---- shared -----------------------------------------------------------------------------------------------------
        /// Takes a random card of the pool into the hand.
        private static int Gain(Sim s, int side, in OfflinePoolFilter filter, short source, int mod = 0)
        {
            short c = s.Random(filter, side, source, PoolDestination.Hand);
            return c > 0 ? s.ToHand(side, c, mod) : 0;
        }
        /// A copy of a card in the other player's hand, with what was done to it.
        private static void CopyFromFoe(Sim s, int side, Held h)
        {
            if (h.card <= 0) return;
            h.id = 0;
            h.st = (ushort)(h.st & ~(Held.START | Held.PUB) | Held.NEW | Held.FOREIGN);
            s.ToHand(side, h);
        }
        /// "Can't be played": the lock is a note on the card (d: the owner's turn ends it lasts); the LOCKED mark.
        private static void Lock(ref Held h, short code, int ends) { if (h.Gain(code, ends)) h.st |= Held.LOCKED; }
        private static bool Locked(in Held h) => h.With(locks[0]) || h.With(locks[1]) || h.With(locks[2]);
        private static void Drop(ref Held h, int slot)
        {
            if (slot == 0) { h.e0 = h.e1; h.e1 = h.e2; } else if (slot == 1) h.e1 = h.e2;
            h.e2 = default;
        }
        /// A spell cast by an effect: the engine locks its Overload too.
        private static void Cast(Sim s, int side, short card, int target = 0, Held h = default, int sub = 0)
        {
            if (D[card].Overload > 0) s.Overload(side, D[card].Overload);
            s.CastFor(side, card, target, h, sub: sub);
        }
        /// A card played by an effect: no Battlecry, a spell gets random targets (enemies first if asked).
        private static void AutoPlay(Sim s, int side, short card, Held h, bool enemies)
        {
            if (card <= 0 || s.winner >= 0) return;
            var d = D[card];
            if (d.Type == Def.SPELL)
            {
                int n = Library.Branches(d), sub = n > 0 ? 1 + s.Roll(n) : 0, target = 0;
                if (enemies)
                {
                    var all = s.Targets(side, Library.Branch(d, sub));
                    var foes = new Ids();
                    foreach (int id in all) if (s.SideOf(id) != side) foes.Add(id);
                    if (foes.Any) target = s.Any(foes);
                }
                Cast(s, side, card, target, h, sub);
            }
            else if (d.Type == Def.MINION || d.Type == Def.LOCATION) { if (s.Room(side) > 0) s.Put(side, s.Body(card, h)); }
            else if (d.Type == Def.WEAPON) s.Equip(side, card, h);
            else if (d.Type == Def.HERO) s.Become(side, card);
        }

        // ---- Rogue ------------------------------------------------------------------------------------------------------
        private static void Rogue()
        {
            // Follow the Footsteps: the Stealth minion carries the effect until the turn ends; playing it asks again.
            short follow = CAP_002e;
            var stealth = OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.STEALTH);
            D[CAP_002].OnCast((s, x) => s.Discover(x, s.Pool(stealth, x.side, x.card))).OnPick((s, x, i) => Grant(s, x, i, follow));
            D[follow].OnPick((s, x, i) => Grant(s, x, i, follow)).Keep();
            Library.Rule(Ev.PlayCard, (s, x, e) => { if (s.On(e.who) && s.M(e.who).With(follow)) s.p[e.side].k[Followed] = e.who; });
            Library.Rule(Ev.AfterPlay, (s, x, e) =>
            {
                var q = s.p[e.side];
                if (q.k[Followed] == 0 || q.k[Followed] != e.who) return;
                q.k[Followed] = 0;
                if (s.On(e.who)) s.M(e.who).Drop(follow);
                var c = new Ctx { side = e.side, id = e.who, card = follow, host = Host.None };
                s.Discover(c, s.Pool(stealth, e.side, CAP_002));
            });
            Library.TurnEnds.Add((s, me) =>
            {
                for (int side = 0; side < 2; side++)
                {
                    var q = s.p[side];
                    for (int i = 0; i < q.nh; i++) if (q.h[i].With(follow))
                    {
                        ref Held h = ref q.h[i];
                        Drop(ref h, h.e0.code == follow ? 0 : h.e1.code == follow ? 1 : 2);
                    }
                }
            });

            // Tricks of the Trade: h.d notes that a Stealthed minion attacked while it was held.
            Card("CAP_006").InHand(Ev.Attack, (s, x, e) => { if (e.who > 0 && s.M(e.who).Has(STEALTH)) s.H(x.side, x.id).d = 1; })
                .Reads(e => e[Tag.TAG_SCRIPT_DATA_NUM_1]).OnCast((s, x) => s.Zap(x, x.target, x.held.d > 0 ? 3 : 1));

            // Stolen Power: a whole Shatter card of another class.
            Card("CATA_202").OnCast((s, x) =>
            {
                short c = s.Random(new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, keyword: (Tag)4239), x.side, x.card,
                    PoolDestination.Hand);
                if (c > 0) { var h = Sim.Fresh(c); h.st |= Held.COMBINED; s.ToHand(x.side, h); }
            });

            // Cards that cannot be played for a while (Daze, Renferal, Emerald Bounty).
            locks = new short[] { Of("CATA_215e"), Of("EDR_526e"), Of("EDR_234e2") };
            foreach (short code in locks) D[code].Reads(e => e[(Tag)32551]).Keep();
            Library.TurnEnds.Add((s, me) =>
            {
                var q = s.p[me];
                for (int i = 0; i < q.nh; i++)
                {
                    ref Held h = ref q.h[i];
                    if (!Locked(h)) continue;
                    for (int k = 2; k >= 0; k--)
                    {
                        short c = h.E(k).code;
                        if (c != locks[0] && c != locks[1] && c != locks[2]) continue;
                        if (--h.E(k).d <= 0) { Drop(ref h, k); if (!Locked(h)) h.st &= unchecked((ushort)~Held.LOCKED); }
                    }
                }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                for (int i = 0; i < side.nh; i++) if (Locked(side.h[i])) side.h[i].st |= Held.LOCKED;
            });

            // Daze: back to the hand, locked for the owner's next turn.
            Card("CATA_215").OnCast((s, x) =>
            {
                if (!s.On(x.target)) return;
                int owner = s.SideOf(x.target), had = s.p[owner].nh;
                s.Bounce(x.target);
                if (s.p[owner].nh > had) Lock(ref s.p[owner].h[s.p[owner].nh - 1], locks[0], s.cur == owner ? 2 : 1);
            });

            // Iso'rath: the two cards wait in the other player's bag; born names the Iso'rath that holds them.
            short iso = Of("CATA_481");
            D[iso].OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                for (int i = 0; i < 2 && s.p[foe].nh > 0; i++)
                {
                    int j = s.Roll(s.p[foe].nh);
                    var h = s.p[foe].h[j];
                    s.RemoveHand(foe, j);
                    s.Join(foe);
                    h.born = x.id;
                    s.Bag(foe, iso, h);
                }
                s.Sleep(x.id, 2);
            }).OnDeath((s, x) =>
            {
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < s.p[side].nbag; i++)
                        if (s.p[side].bagOf[i] == iso && s.p[side].bag[i].born == x.id)
                        {
                            var h = x.dead ? s.Unbag(side, i--) : s.p[side].bag[i];
                            h.born = 0;
                            h.id = 0;
                            s.ToHand(side, h);
                        }
            });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++)
                    for (int i = s.p[side].nbag - 1; i >= 0; i--)
                        if (s.p[side].bagOf[i] == iso && !s.On(s.p[side].bag[i].born)) s.Unbag(side, i);
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                // side's bag: what an Iso'rath of the other player holds of this one.
                var foe = c == g.Player1 ? g.Player2 : g.Player1;
                foreach (var slot in foe.BoardZone.Slots)
                {
                    if (!(slot is Minion m) || m.Card.Id != "CATA_481") continue;
                    foreach (var entry in SabberStoneCore.Actions.PayloadRules.Entries(m, 1))
                    {
                        if (entry[SabberStoneCore.Actions.PayloadRules.Recipient] != c.Id || side.nbag >= Side.DeckMax) continue;
                        var h = see ? Bridge.Item(entry, c) : new Held { fix = -1 };
                        h.born = m.Id;
                        if (D[h.card].Half1 > 0) h.st |= Held.COMBINED;
                        side.bagOf[side.nbag] = iso;
                        side.bag[side.nbag++] = h;
                    }
                }
            });

            // Chaos Supplicant.
            Card("CATA_786").On(Ev.AfterCast, (s, x, e) =>
            {
                if (e.side != x.side) return;
                short c = s.Random(OtherClass(CardType.SPELL, e.n, e.n), x.side, x.card, PoolDestination.Other);
                if (c > 0) Cast(s, x.side, c);
            });

            D[CORE_BOT_576].OnCombo((s, x) => { if (x.target != 0) s.Buff(x.target, 4, 0); }).Done();
            D[CORE_CFM_781].On(Ev.Attack, (s, x, e) =>
            {
                if (e.who == x.id) Gain(s, x.side, new OfflinePoolFilter(classMode: PoolClassMode.OtherClass), x.card);
            });
            D[CORE_CS2_074].OnCast((s, x) => { var q = s.p[x.side]; if (q.wCard > 0) q.wAtk += 2; });
            D[CORE_CS2_076].OnCast((s, x) => s.Destroy(x.target));
            // A weapon's Deathrattle is run once by the core, so the repeats are counted here.
            D[CORE_DAL_720].OnDeath((s, x) =>
            {
                for (int t = Library.RattleTimes(s, x.side); t > 0; t--)
                {
                    var l = s.Living(s.Mins(x.side));
                    if (l.Any) s.Bounce(s.Any(l), -2);
                }
            });
            // Foxy Fraud.
            short foxy = Of("DMF_511e");
            D[CORE_DMF_511].OnPlay((s, x) => s.AddFx(x.side, foxy));
            D[foxy].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].HasCombo ? cost - 2 : cost)
                .On(Ev.PlayCard, (s, x, e) => { if (e.side == x.side && D[e.card].HasCombo) s.EndFx(x); }).ThisTurn();
            short bandit = Of("EX1_131t");
            D[CORE_EX1_131].OnCombo((s, x) => s.Summon(x.side, bandit, s.Right(x))).Done();
            D[bandit].Done();
            D[CORE_EX1_134].OnCombo((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 3); }).Done();
            D[CORE_EX1_278].OnCast((s, x) => { s.Zap(x, x.target, 1); s.Draw(x.side); });
            D[CORE_KAR_069].OnPlay((s, x) => Gain(s, x.side, new OfflinePoolFilter(classMode: PoolClassMode.OtherClass), x.card));
            D[CORE_TID_931].OnCast((s, x) => { for (int i = 0; i < 2; i++) Gain(s, x.side, OtherClass(CardType.SPELL, 5), x.card); });
            D[CORE_ULD_280].OnDeath((s, x) => { var l = s.Living(s.Mins(1 - x.side)); if (l.Any) s.Bounce(s.Any(l)); });

            // Mirrex: in hand it turns into a 3/4 copy, at (3), of each minion the other player plays.
            short mirrex = Of("DINO_407"), reflecting = Of("DINO_407e"), shifting = Of("TIME_876e");
            D[mirrex].InHand(Ev.HandAdd, (s, x, e) =>
            {
                if (e.who != x.id) return;
                ref Held h = ref s.H(x.side, x.id);
                if (!h.With(reflecting)) h.Gain(reflecting);
            });
            D[reflecting].InHand(Ev.AfterMinion, (s, x, e) =>
            {
                if (e.side == x.side || e.card <= 0) return;
                ref Held h = ref s.H(x.side, x.id);
                var d = D[e.card];
                var now = Sim.Fresh(e.card, (ushort)(h.st & (Held.START | Held.NEW | Held.PUB)));
                now.id = h.id;
                now.born = h.born;
                now.atk = (short)(3 - d.Atk);
                now.hp = (short)(4 - d.Hp);
                now.fix = 3;
                now.Gain(reflecting);
                h = now;
            });
            // The note of a held form does not survive the play.
            Library.Rule(Ev.PlayCard, (s, x, e) =>
            {
                if (s.On(e.who))
                {
                    ref Min m = ref s.M(e.who);
                    m.Drop(reflecting);
                    m.Drop(shifting);
                }
            });

            // Costume Merchant.
            var masks = new OfflinePoolFilter(classMode: PoolClassMode.OtherClass,
                cardIds: new[] { "DINO_402", "DINO_403", "DINO_428", "DINO_429", "DINO_432" });
            Card("DINO_427").OnPlay((s, x) => Gain(s, x.side, masks, x.card)).OnCombo((s, x) => Gain(s, x.side, masks, x.card, -2));

            Library.Overdraw.Insert(0, (s, side, h) => { s.p[side].k[Burned] = h.card; return false; });
            // Tricky Satyr: the cheapest card of the other hand.
            Card("EDR_521").OnPlay((s, x) =>
            {
                int foe = 1 - x.side, best = 1000, n = 0, at = -1;
                for (int i = 0; i < s.p[foe].nh; i++)
                {
                    int c = s.Cost(foe, i);
                    if (c < best) { best = c; n = 0; }
                    if (c == best && s.Roll(++n) == 0) at = i;
                }
                if (at >= 0) CopyFromFoe(s, x.side, s.p[foe].h[at]);
            });
            // Mimicry.
            Card("EDR_522").OnCast((s, x) =>
            {
                int foe = 1 - x.side;
                var got = new Held[2];
                for (int i = 0; i < 2; i++)
                {
                    s.p[foe].k[Burned] = 0;
                    int id = s.DrawOne(foe), at = id == 0 ? -1 : s.HandSlot(foe, id);
                    got[i] = at >= 0 ? s.p[foe].h[at] : s.p[foe].k[Burned] > 0 ? Sim.Fresh((short)s.p[foe].k[Burned]) : default;
                }
                for (int i = 0; i < 2; i++) CopyFromFoe(s, x.side, got[i]);
            });
            Card("EDR_523").OnCast((s, x) =>
            {
                if (!s.On(x.target) || s.SideOf(x.target) != x.side) return;
                int had = s.p[x.side].nh;
                s.Bounce(x.target);
                if (s.p[x.side].nh > had) s.Summon(x.side, Of("EDR_523t"));
            });
            // Shadowcloaked Assailant.
            Card("EDR_524").OnPlay((s, x) =>
            {
                int foe = 1 - x.side;
                var q = s.p[x.side];
                var o = s.p[foe];
                if (o.nd >= Side.DeckMax) return;
                int n = 0, at = -1;
                for (int i = 0; i < o.nh; i++)
                {
                    if (o.h[i].card <= 0) continue;
                    bool same = false;
                    for (int j = 0; j < q.nh && !same; j++) same = q.h[j].card > 0 && D[q.h[j].card].Name == D[o.h[i].card].Name;
                    if (same && s.Roll(++n) == 0) at = i;
                }
                if (at < 0) return;
                var h = Sim.Fresh(o.h[at].card, (ushort)(o.h[at].st & Held.START));
                s.RemoveHand(foe, at);
                s.Join(foe);
                int counter = Shuffles, before = counter < 0 ? 0 : o.k[counter];
                s.IntoDeck(foe, h);
                if (counter >= 0) o.k[counter] = before;
            });
            // Barbed Thorn: a weapon's Choose One reaches its Battlecry as x.sub.
            short thorns = Of("EDR_525e");
            Card("EDR_525").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                if (q.wCard <= 0) return;
                // No branch named means both.
                if (x.sub != 2) q.wtFl |= POISON;
                if (x.sub != 1 && q.w0.code != thorns) { var e = new Ench { code = thorns }; if (q.w0.code == 0) q.w0 = e; else q.w1 = e; }
            });
            Card("EDR_525A").Done();
            Card("EDR_525B").Done();
            // Read back from the engine, the poison is still one of this turn.
            Bridge.Extra.Add((g, c, side, see) =>
            {
                var blade = c.Hero.Weapon;
                if (blade == null) return;
                foreach (var one in g.OneTurnEffects) if (one.entityId == blade.Id
                    && one.effect.Tag == Tag.POISONOUS) { side.wFl &= ~POISON; side.wtFl |= POISON; return; }
            });
            D[thorns].OnDeath((s, x) => { for (int t = Library.RattleTimes(s, x.side); t > 0; t--) s.HurtAll(x, s.Foes(x.side), 2); });
            // Renferal: one card more for every time it was played.
            short renferal = Of("EDR_526");
            D[renferal].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var o = s.p[1 - x.side];
                int count = 0;
                for (int i = 0; i < q.nplay; i++) if (q.play[i] == renferal) count++;
                for (int k = Math.Max(1, count); k > 0; k--)
                {
                    int n = 0, at = -1;
                    for (int i = 0; i < o.nh; i++) if (!Locked(o.h[i]) && s.Roll(++n) == 0) at = i;
                    if (at < 0) return;
                    Lock(ref o.h[at], locks[1], 1);
                }
            });
            // Twisted Webweaver.
            Card("EDR_540").On(Ev.PlayMinion, (s, x, e) =>
            {
                if (e.side != x.side || e.who == x.id) return;
                var q = s.p[x.side];
                int n = 0;
                string name = D[e.card].Name;
                for (int i = 0; i < q.nplay; i++) if (D[q.play[i]].Type == Def.MINION && D[q.play[i]].Name == name) n++;
                if (n >= 2) s.Draw(x.side);
            });
            // Harbinger of the Blighted. Only Sim.Bounce puts a card into a hand with exactly the PUB mark: that is "from the battlefield".
            var two = MinionCost(2, 2);
            Card("EDR_781").InHand(Ev.HandAdd, (s, x, e) =>
            {
                if (e.who != x.id || s.H(x.side, x.id).st != Held.PUB) return;
                for (int i = 0; i < 2 && s.Room(x.side) > 0; i++)
                {
                    short c = s.Random(two, x.side, x.card, PoolDestination.Summon);
                    if (c > 0) s.Summon(x.side, c);
                }
            });
            // Everburning Phoenix.
            short everburning = Of("FIR_919e"), phoenix = Of("FIR_919");
            D[phoenix].WithCost((Sim s, int side, ref Held h) => side == s.cur ? -s.p[side].k[K.Cards] : 0)
                .OnDeath((s, x) => s.AddFx(x.side, everburning));
            D[everburning].On(Ev.TurnEnd, (s, x, e) => { s.EndFx(x); s.ToHand(x.side, phoenix); });
            // Smoke Bomb.
            var smoke = OfflinePoolFilter.Union(OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.COMBO),
                OfflinePoolFilter.Discover(type: CardType.MINION, keyword: Tag.BATTLECRY), stealth);
            Card("FIR_920").OnCast((s, x) => s.Discover(x, s.Pool(smoke, x.side, x.card), gifts: true));
            Card("FIR_922").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0 && D[q.h[i].card].Type == Def.MINION
                    && q.h[i].Is(Held.GIFTED)) { q.wAtk += 3; return; }
            });
            // Slice and Dice: the turn ends once the card is completely over.
            short slice = Of("JAIL_500");
            D[slice].OnCast((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[Side.Hist];
                int n = 0;
                for (int i = q.turnAt; i < q.nplay; i++) if (q.play[i] != slice) l[n++] = q.play[i];
                for (int i = n - 1; i > 0; i--) { int j = s.Roll(i + 1); short t = l[i]; l[i] = l[j]; l[j] = t; }
                for (int i = 0; i < n && s.winner < 0; i++) { AutoPlay(s, x.side, l[i], Sim.Fresh(l[i]), true); s.Settle(); }
                if (x.side == s.cur) s.p[x.side].k[EndsTurn] = 1;
            });
            Library.Quiet.Add(s => { var k = s.p[s.cur].k; if (k[EndsTurn] == 0 || s.winner >= 0) return; k[EndsTurn] = 0; s.EndTurn(); });
            // Thief's Tools.
            Card("JAIL_706").OnCast((s, x) =>
            {
                for (int i = 0; i < 2; i++) Gain(s, x.side,
                    OfflinePoolFilter.Random(type: CardType.SPELL, minCost: 4, maxCost: 4), x.card, -2);
            });
            // Defias Wannabe.
            Card("JAIL_909").OnCombo((s, x) => { int n = s.p[x.side].k[K.Cards] - 1; if (n > 0) s.Buff(x.id, n, n); }).Done();
            // Royal Informant: x.n is the looked-at card.
            short mitigate = Of("TIME_036t");
            Card("TIME_036").OnPlay((s, x) =>
            {
                var o = s.p[1 - x.side];
                if (o.nh == 0 || o.h[o.nh - 1].card <= 0) return;
                x.n = o.h[o.nh - 1].id;
                s.Ask(x, 0, o.h[o.nh - 1].card, mitigate);
            }).OnPick((s, x, i) =>
            {
                int foe = 1 - x.side, at = s.HandSlot(foe, x.n);
                if (at < 0) return;
                if (s.pick[i] == mitigate) s.p[foe].h[at].mod += 2; else CopyFromFoe(s, x.side, s.p[foe].h[at]);
            });
            D[mitigate].Done();
            // Deja Vu: different cards of the other hand.
            Card("TIME_039").OnCast((s, x) =>
            {
                var o = s.p[1 - x.side];
                var l = new short[Side.HandMax + 1];
                int n = 0;
                for (int i = 0; i < o.nh; i++)
                {
                    short c = o.h[i].card;
                    if (c <= 0) continue;
                    bool had = false;
                    for (int k = 0; k < n; k++) had |= l[k] == c;
                    if (!had) l[n++] = c;
                }
                if (n > 0) s.Discover(x, First(l, n));
            }).OnPick((s, x, i) =>
            {
                var o = s.p[1 - x.side];
                int n = 0, at = -1;
                for (int k = 0; k < o.nh; k++) if (o.h[k].card == s.pick[i] && s.Roll(++n) == 0) at = k;
                if (at >= 0) CopyFromFoe(s, x.side, o.h[at]);
            });
            Card("TIME_710").OnCombo((s, x) => { if (s.On(x.id)) s.Copy(x.id, x.side, s.Right(x)); }).Done();
            Card("TIME_712").OnCast((s, x) => s.Destroy(x.target)).OnCombo((s, x) =>
            {
                s.Destroy(x.target);
                short c = s.Random(MinionCost(8, 8), x.side, x.card, PoolDestination.Summon);
                if (c > 0) s.Summon(x.side, c);
            });
            Card("TIME_770").OnCast((s, x) =>
            {
                var l = new Ids();
                for (int i = 0; i < 2; i++)
                {
                    int id = s.DrawOne(x.side);
                    if (id != 0 && s.HandSlot(x.side, id) >= 0) l.Add(id);
                }
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) => { int at = s.HandSlot(x.side, s.pickId[i]); if (at >= 0) s.p[x.side].h[at].mod -= 2; });
            // Shapeshifter: at the start of its owner's turn, a minion of the other hand.
            short shifter = Of("TIME_876");
            Hook shift = (s, x, e) =>
            {
                if (e.side != x.side) return;
                ref Held h = ref s.H(x.side, x.id);
                if (x.host == Host.Hand && h.With(shifting)) return;
                var o = s.p[1 - x.side];
                int n = 0;
                short got = 0;
                for (int i = 0; i < o.nh; i++) if (o.h[i].card > 0 && D[o.h[i].card].Type == Def.MINION
                    && s.Roll(++n) == 0) got = o.h[i].card;
                if (got == 0) return;
                var now = Sim.Fresh(got, (ushort)(h.st & (Held.START | Held.NEW | Held.PUB)));
                now.id = h.id;
                now.born = h.born;
                now.Gain(shifting);
                h = now;
            };
            D[shifter].InHand(Ev.TurnStart, shift);
            D[shifting].InHand(Ev.TurnStart, shift);
            // Merchant of Legend: the two others go into the deck, as one shuffle.
            var legends = OfflinePoolFilter.Discover(type: CardType.MINION, rarity: Rarity.LEGENDARY);
            Card("TLC_514").OnPlay((s, x) => s.Discover(x, s.Pool(legends, x.side, x.card))).OnPick((s, x, i) =>
            {
                var others = new short[2];
                int n = 0;
                for (int j = 0; j < 3; j++) if (j != i && s.pick[j] > 0) others[n++] = s.pick[j];
                s.Take(x, i);
                var q = s.p[x.side];
                int counter = Shuffles, before = counter >= 0 ? q.k[counter] : 0;
                for (int j = 0; j < n; j++) s.IntoDeck(x.side, others[j]);
                if (counter >= 0 && q.k[counter] > before + 1) q.k[counter] = before + 1;
            });
            Card("TLC_516").OnPlay((s, x) => Weaponsmith(s, x, 0)).OnCombo((s, x) => Weaponsmith(s, x, 2));
            Card("TLC_519").OnCast((s, x) =>
            {
                bool again = s.Kindred(x.side, x.card);
                short spitter = Of("TLC_519t");
                s.Summon(x.side, spitter);
                if (again) s.Summon(x.side, spitter);
            });
            Card("TLC_520").WithCost((Sim s, int side, ref Held h) => Shuffles is var i && i >= 0 ? -s.p[side].k[i] : 0).Done();
            // Eyes in the Sky: three cards of the other deck, one goes on top.
            Card("TLC_521").OnPlay((s, x) =>
            {
                var o = s.p[1 - x.side];
                var at = new int[Side.DeckMax];
                int n = 0;
                for (int i = 0; i < o.nd; i++) if (o.d[i].card > 0) at[n++] = i;
                int m = Math.Min(3, n);
                if (m == 0) return;
                var cards = new short[m];
                for (int k = 0; k < m; k++)
                {
                    int j = s.Roll(n);
                    for (int h = 0; h < s.nhint && s.Roll(8) != 0; h++) for (int l = 0; l < n; l++) if (o.d[at[l]].card == s.hint[h]
                        && Array.IndexOf(cards, s.hint[h]) < 0) j = l;
                    cards[k] = o.d[at[j]].card;
                    at[j] = at[--n];
                }
                s.Ask(x, 0, cards);
            }).OnPick((s, x, i) =>
            {
                int foe = 1 - x.side;
                var o = s.p[foe];
                int n = 0, at = -1;
                for (int k = 0; k < o.nd; k++) if (o.d[k].card == s.pick[i] && s.Roll(++n) == 0) at = k;
                if (at < 0) return;
                var h = o.d[at];
                s.RemoveDeck(foe, at);
                h.st |= Held.PUB;
                o.d[o.nd++] = h;
            });
        }
        private static void Grant(Sim s, Ctx x, int i, short follow)
        {
            int id = s.Take(x, i);
            if (id != 0 && s.HandSlot(x.side, id) >= 0) s.H(x.side, id).Gain(follow);
        }
        private static void Weaponsmith(Sim s, Ctx x, int atk)
        {
            short c = s.Random(OtherClass(CardType.WEAPON), x.side, x.card, PoolDestination.Hand);
            if (c <= 0) return;
            var h = Sim.Fresh(c);
            h.atk = (short)atk;
            s.ToHand(x.side, h);
        }

        // ---- Shaman -----------------------------------------------------------------------------------------------------
        private static void Shaman()
        {
            // Cloudstrider takes a spell into its Deathrattle. Which one is the owner's secret.
            short overcast = Of("CATA_563e2");
            Card("CATA_563").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new Ids();
                for (int i = 0; i < q.nh; i++) if (q.h[i].card > 0
                    && D[q.h[i].card].Type == Def.SPELL && s.Cost(x.side, i) <= 4) l.Add(q.h[i].id);
                if (l.Any) s.AskIds(x, 0, l);
            }).OnPick((s, x, i) =>
            {
                int at = s.HandSlot(x.side, s.pickId[i]);
                if (at < 0 || !s.On(x.id)) return;
                short c = s.p[x.side].h[at].card;
                s.RemoveHand(x.side, at);
                s.Join(x.side);
                s.Buff(x.id, 0, 0, 0, overcast, c);
            });
            D[overcast].OnDeath((s, x) => { if (x.n > 0) Cast(s, x.side, (short)x.n); })
                .Reads(e => Db.Of(Cards.FromAssetId(e[Tag.TAG_SCRIPT_DATA_NUM_1]))).Secretive = true;
            Library.Guess.Add((s, me, roll) =>
            {
                var q = s.p[1 - me];
                short[] spells = null;
                for (int i = 0; i < q.nb; i++) for (int k = 0; k < 4; k++) if (q.b[i].E(k).code == overcast)
                {
                    int cls = q.cls;
                    spells ??= s.Where(1 - me, "cheap spells of " + cls, d => d.Type == Def.SPELL && d.Cost <= 4
                        && (d.Classes >> cls & 1) != 0);
                    q.b[i].E(k).d = spells.Length > 0 ? spells[roll(spells.Length)] : 0;
                }
            });
            Card("CATA_564").OnPlay((s, x) => { if (x.target != 0) s.Buff(x.target, 0, 0, MEGA | NOHERO); });
            Card("CATA_569").OnCast((s, x) =>
            {
                for (int cost = 3; cost >= 1; cost--)
                {
                    short c = s.Random(MinionCost(cost, cost), x.side, x.card, PoolDestination.Summon);
                    if (c > 0) s.Summon(x.side, c);
                }
            });
            // Morchok: draws until ten mana of discount are used up.
            Card("CATA_570").OnPlay((s, x) =>
            {
                int left = 10;
                for (int guard = 0; left > 0 && s.p[x.side].nd > 0 && guard < 70 && s.winner < 0; guard++)
                {
                    int id = s.DrawOne(x.side), at = id == 0 ? -1 : s.HandSlot(x.side, id);
                    if (at < 0) continue;
                    int cost = s.Cost(x.side, at), off = Math.Min(cost, left);
                    s.p[x.side].h[at].mod -= (sbyte)off;
                    left -= cost - s.Cost(x.side, at);
                }
            });
            Card("CATA_724").Overload = 3;
            Card("CATA_724").OnDeath((s, x) => { var q = s.p[x.side]; q.mana += q.locked; q.locked = 0; q.owed = 0; });
            D[CORE_AT_052].Done();
            var eight = OfflinePoolFilter.Discover(type: CardType.MINION, minCost: 8, maxCost: 8);
            D[CORE_AV_107].OnCast((s, x) => s.Discover(x, s.Pool(eight, x.side, x.card, PoolDestination.Summon)))
                .OnPick((s, x, i) => { int id = s.Summon(x.side, s.pick[i]); if (id != 0 && s.On(id)) s.Freeze(id); });
            // Rehgar: the neighbours of an attacker count, also when it dies in the attack.
            short bolt = CORE_EX1_238;
            D[CORE_CATA_004].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who <= 0 || e.side != x.side) return;
                if (e.who == x.id || s.SideOf(e.who) == x.side && Math.Abs(s.SlotOf(e.who) - s.SlotOf(x.id)) == 1) s.ToHand(x.side, bolt);
            });
            D[CORE_CS2_042].OnPlay((s, x) => { if (x.target != 0) s.Hurt(x, x.target, 4); });
            D[CORE_CS2_053].OnCast((s, x) =>
            {
                int id = s.DrawOne(x.side), at = id == 0 ? -1 : s.HandSlot(x.side, id);
                if (at >= 0) s.p[x.side].h[at].mod -= 3;
            });
            D[bolt].OnCast((s, x) => s.Zap(x, x.target, 3));
            D[CORE_EX1_250].Overload = 2;
            D[CORE_EX1_250].Done();
            D[CORE_LOOT_373].OnCast((s, x) =>
            {
                for (int i = 0; i < 12 && s.winner < 0; i++)
                {
                    var l = new Ids();
                    var q = s.p[x.side];
                    if (q.hp < q.maxHp) l.Add(Sim.Hero(x.side));
                    foreach (int id in s.Mins(x.side)) if (s.Alive(id) && s.M(id).hp < s.M(id).max) l.Add(id);
                    if (!l.Any) return;
                    s.Mend(x, s.Any(l), 1);
                }
            });
            short elemental = Of("OG_031a");
            D[CORE_OG_031].OnDeath((s, x) => { for (int t = Library.RattleTimes(s, x.side); t > 0; t--) s.Summon(x.side, elemental); });
            D[elemental].Done();
            // Krag'wa: the spells of the last own turn.
            D[CORE_TRL_345].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[Side.Hist];
                int n = 0;
                for (int i = q.lastAt; i < q.turnAt && i < q.nplay; i++) if (q.play[i] > 0
                    && D[q.play[i]].Type == Def.SPELL) l[n++] = q.play[i];
                while (n > 0) { int k = s.Roll(n); s.ToHand(x.side, l[k]); l[k] = l[--n]; }
            });
            var mixed = OfflinePoolFilter.Random(type: CardType.MINION, multipleMinionTypes: true);
            Card("DINO_412").On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) Gain(s, x.side, mixed, x.card); });
            Card("DINO_413").OnPlay((s, x) =>
            {
                var l = s.Living(s.Mins(1 - x.side));
                var two = new Ids();
                for (int i = 0; i < 2 && l.Any; i++) { int id = s.Any(l); l.Remove(id); two.Add(id); }
                bool kin = s.Kindred(x.side, x.card);
                s.HurtAll(x, two, 2);
                if (kin) foreach (int id in two) if (s.On(id)) s.Freeze(id);
            });
            // Ohn'ahra: the top three cards of the deck are played.
            Card("EDR_031").On(Ev.TurnEnd, (s, x, e) =>
            {
                if (e.side != x.side) return;
                var q = s.p[x.side];
                for (int i = 0; i < 3 && q.nd > 0 && s.winner < 0; i++)
                {
                    int at = s.ordered || q.d[q.nd - 1].Is(Held.PUB) ? q.nd - 1 : s.Roll(q.nd);
                    var h = q.d[at];
                    if (h.card > 0 && D[h.card].Type == Def.MINION && s.Room(x.side) == 0) { s.Take(x.side, at); continue; }
                    s.RemoveDeck(x.side, at);
                    if (h.card > 0 && h.Is(Held.START)) q.See(h.card);
                    AutoPlay(s, x.side, h.card, h, false);
                    s.Settle();
                }
            });
            Card("EDR_230").OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                int n = 0;
                if (s.ordered)
                {
                    for (int i = q.nd - 1; i >= 0 && n < 3; i--) if (q.d[i].card > 0
                        && D[q.d[i].card].Type == Def.MINION) { q.d[i].atk += 4; q.d[i].hp += 4; n++; }
                    return;
                }
                var l = new int[Side.DeckMax];
                int m = 0;
                for (int i = 0; i < q.nd; i++) if (q.d[i].card > 0 && D[q.d[i].card].Type == Def.MINION) l[m++] = i;
                for (; n < 3 && m > 0; n++) { int k = s.Roll(m); q.d[l[k]].atk += 4; q.d[l[k]].hp += 4; l[k] = l[--m]; }
            });
            // Typhoon.
            Card("EDR_232").OnCast((s, x) =>
            {
                var ids = new int[14];
                int n = 0;
                for (int k = 0; k < 2; k++) foreach (int id in s.Mins(k == 0 ? x.side
                    : 1 - x.side)) if (s.M(id).Minion) ids[n++] = id;   // Dormant minions stay
                // The history counts one shuffle of the caster's into the caster's own deck, and none for the other player.
                int counter = Shuffles, mine = counter < 0 ? 0 : s.p[x.side].k[counter], theirs = counter < 0 ? 0
                    : s.p[1 - x.side].k[counter];
                for (int i = 0; i < n; i++)
                {
                    if (!s.On(ids[i])) continue;
                    short card = s.M(ids[i]).card;
                    int to = s.Roll(2);
                    if (s.p[to].nd >= Side.DeckMax) { s.Vanish(ids[i]); continue; }
                    s.ShuffleMinion(ids[i], to, Sim.Fresh(card), x.side);
                }
                if (counter < 0) return;
                s.p[1 - x.side].k[counter] = theirs;
                if (s.p[x.side].k[counter] > mine) s.p[x.side].k[counter] = mine + 1;
            });
            // Spirits of the Forest.
            short wolf = Of("EX1_tk11"), falcon = Of("EDR_233t2");
            Card("EDR_233").Done();
            Card("EDR_233a").OnCast((s, x) => { for (int i = 0; i < 3; i++) s.Summon(x.side, wolf); });
            Card("EDR_233b").OnCast((s, x) => { for (int i = 0; i < 2; i++) s.Summon(x.side, falcon); });
            D[wolf].Done();
            // Emerald Bounty.
            Card("EDR_234").OnCast((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    int id = s.DrawOne(x.side), at = id == 0 ? -1 : s.HandSlot(x.side, id);
                    if (at >= 0) Lock(ref s.p[x.side].h[at], locks[2], 2);
                }
            });
            short merithra = Of("EDR_238");
            D[merithra].OnPlay((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[Side.Hist];
                int n = 0;
                for (int i = 0; i < q.ndead; i++)
                {
                    short c = q.dead[i];
                    if (c <= 0 || D[c].Cost < 8 || D[c].Name == D[merithra].Name) continue;
                    bool had = false;
                    for (int k = 0; k < n; k++) had |= D[l[k]].Name == D[c].Name;
                    if (!had) l[n++] = c;
                }
                int to = s.Right(x);
                while (n > 0 && s.Room(x.side) > 0) { int k = s.Roll(n); s.Summon(x.side, l[k], to++); l[k] = l[--n]; }
            });
            Card("EDR_477").WithCost((Sim s, int side, ref Held h) => -s.p[side].k[K.Powers]).Done();
            Card("END_030").WithCost((Sim s, int side, ref Held h) => -s.p[side].k[K.Overloads]).Done();
            Card("FIR_778").OnDeath((s, x) => s.HurtAll(x, s.Mins(1 - x.side), 9));
            Card("FIR_923").OnCast((s, x) =>
            {
                var q = s.p[x.side];
                bool big = false;
                for (int i = 0; i < q.nh && !big; i++) big = q.h[i].card > 0
                    && s.Cost(x.side, i) >= 8;
                var l = s.Living(s.Mins(1 - x.side));
                if (l.Any) s.Zap(x, s.Any(l), big ? 8 : 4);
            });
            // Emberscarred Whelp: one more Mana on the next turn.
            var five = OfflinePoolFilter.Discover(minCost: 5, maxCost: 5);
            Card("FIR_927").OnPlay((s, x) => { if (!s.Discover(x, s.Pool(five, x.side, x.card))) s.p[x.side].k[NextMana]++; })
                .OnPick((s, x, i) => { s.Take(x, i); s.p[x.side].k[NextMana]++; });
            Library.Rule(Ev.TurnStart, (s, x, e) =>
            {
                var k = s.p[e.side].k;
                if (k[NextMana] == 0) return;
                s.GainMana(e.side, k[NextMana]);
                k[NextMana] = 0;
            });
            Card("JAIL_EVENT_102").OnCast((s, x) =>
            {
                var cheap = MinionCost(2, 2);
                for (int k = 0; k < 2; k++)
                {
                    int side = k == 0 ? x.side : 1 - x.side;
                    for (int i = 0; i < 2; i++)
                    {
                        short c = s.Random(cheap, x.side, x.card, PoolDestination.Summon);
                        if (c > 0 && s.Room(side) > 0) { s.Summon(side, c); s.Settle(); }
                    }
                }
                var l = s.Living(s.Mins(x.side));
                foreach (int id in l)
                {
                    if (!s.Alive(id)) continue;
                    short old = s.M(id).card;
                    int cost = D[old].Cost * (Library.IsSoldier(old) ? 1 << s.M(id).d2 : 1) + 1;
                    short c = s.Random(MinionCost(cost, cost), x.side, x.card, PoolDestination.Transform);
                    if (c > 0) s.Transform(id, c);
                    s.Settle();
                }
            });
            // Instant Multiverse: twelve Mana of minions.
            Card("TIME_014").Overload = 3;
            Card("TIME_014").OnCast((s, x) =>
            {
                int left = 12;
                for (int guard = 0; left > 0 && s.Room(x.side) > 0 && guard < 14 && s.winner < 0; guard++)
                {
                    short c = s.Random(MinionCost(0, left), x.side, x.card, PoolDestination.Summon);
                    if (c == 0 || s.Summon(x.side, c) == 0) break;
                    left -= D[c].Cost;
                }
            });
            Card("TIME_216").OnCast((s, x) => { s.Zap(x, x.target, 5); if (s.Alive(x.target)) s.Draw(x.side, 2); });
            // Stormrook: an own Nature spell brings a 5-Cost minion instead of hurting it.
            Sim.BeforeAny = true;
            var fives = MinionCost(5, 5);
            Card("TIME_217").On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.who != x.id || s.cur != x.side || s.amount <= 0 || e.srcCard <= 0 || D[e.srcCard].Type != Def.SPELL
                    || D[e.srcCard].School != NATURE) return;
                s.amount = 0;
                short c = s.Random(fives, x.side, x.card, PoolDestination.Summon);
                if (c > 0) s.Summon(x.side, c, s.SlotOf(x.id) + 1);
            });
            // Sizzling Cinders.
            short cinder = Of("TLC_249");
            D[cinder].OnDeath((s, x) =>
            {
                for (int i = 0; i < 2 && s.winner < 0; i++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (l.Any) s.Hurt(x, s.Any(l), 1);
                }
            });
            Card("TLC_221").OnCast((s, x) =>
            {
                int n = s.Zap(x, x.target, 3);
                s.Settle();
                for (int i = 0; i < n && s.Room(x.side) > 0 && s.winner < 0; i++) s.Summon(x.side, cinder);
            });
            // Volcanic Thrasher: the drawn spell hits 2 harder.
            short volcanic = Of("TLC_223e");
            D[volcanic].Keep();
            Library.Multipliers.Add((s, x, n) => x.held.e0.code == 0 ? n : n + (x.held.e0.code == volcanic ? 2 : 0)
                + (x.held.e1.code == volcanic ? 2 : 0) + (x.held.e2.code == volcanic ? 2 : 0));
            Card("TLC_223").OnPlay((s, x) =>
            {
                bool kin = s.Kindred(x.side, x.card);
                int id = s.DrawWhere(x.side, h => D[h.card].Type == Def.SPELL
                    && D[h.card].School == FIRE);
                if (kin && id != 0 && s.HandSlot(x.side, id) >= 0) s.H(x.side, id).Gain(volcanic);
            });
            Card("TLC_224").On(Ev.Cast, (s, x, e) =>
            {
                if (e.side == x.side && D[e.card].School == FIRE && e.n > 0) s.Buff(x.id, e.n, e.n);
            });
            Card("TLC_225").OnDeath((s, x) => s.Summon(x.side, cinder, s.Right(x)));
            Card("TLC_227").OnCast((s, x) =>
            {
                for (int i = 0; i < 3 && s.winner < 0; i++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (!l.Any) return;
                    int low = int.MaxValue, n = 0, at = 0;
                    foreach (int id in l)
                    {
                        int hp = s.HpOf(id);
                        if (hp < low) { low = hp; n = 0; }
                        if (hp == low && s.Roll(++n) == 0) at = id;
                    }
                    s.Zap(x, at, 2);
                }
            });
            // Bralma Searstone: damage from own Elementals. A source that is gone from the board is told by whom it hits.
            Card("TLC_228").On(Ev.Shield, (s, x, e) =>
            {
                if (e.n != -1 || e.srcCard <= 0 || !D[e.srcCard].Is(ELEMENTAL) && !D[e.srcCard].Is(ALL)
                    || D[e.srcCard].Type != Def.MINION) return;
                int from = e.src == 0 ? -1 : s.SideOf(e.src);
                if (from == x.side || from < 0 && e.side != x.side) s.amount++;
            });
            D[Of("CS3_007")].Done();
        }
    }
}
