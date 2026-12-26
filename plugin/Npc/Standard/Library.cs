namespace SoloStone.StandardAi
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using SabberStoneCore.Model.Entities;

    /// Finds the card files and holds the few tables that belong to a mechanic, not to a card.
    internal static class Library
    {
        internal static ulong DeckMask;
        internal static bool TopKnown = true;
        private static readonly Dictionary<short, short[]> branches = new Dictionary<short, short[]>();
        private static readonly Dictionary<short, int[]> layout = new Dictionary<short, int[]>();
        private static readonly HashSet<short> heraldLimbs = new HashSet<short>();
        private static short[] soldier = new short[16], blessing = new short[16];
        /// What a card turns into when it is rewound.
        internal static readonly Dictionary<short, short> Rewound = new Dictionary<short, short>();
        // Card files may add to these.
        internal static Action<Sim, int> Saved;                             // a hero at 0 Health may be saved: set hp above 0
        // extra targets of an attack: (s, attacker, defender, damage); use s.Splash
        internal static Action<Sim, Ctx, int, int> Cleave;
        // spell damage after Spell Damage
        internal static readonly List<Func<Sim, Ctx, int, int>> Multipliers = new List<Func<Sim, Ctx, int, int>>();
        // keywords a player's spells have (Lifesteal)
        internal static readonly List<Func<Sim, Ctx, ulong>> SpellGrants = new List<Func<Sim, Ctx, ulong>>();
        // how many more times Deathrattles run
        internal static readonly List<Func<Sim, int, int>> ExtraRattles = new List<Func<Sim, int, int>>();
        // a card drawn into a full hand: true when it is kept somewhere
        internal static readonly List<Func<Sim, int, Held, bool>> Overdraw = new List<Func<Sim, int, Held, bool>>();
        /// What the enemy (the other side of `me`) has chosen in secret: overwritten with a guess from public facts, never read. roll(n): 0 .. n-1.
        internal static readonly List<Action<Sim, int, Func<int, int>>> Guess = new List<Action<Sim, int, Func<int, int>>>();
        // when an action is completely over and no question is open
        internal static readonly List<Action<Sim>> Quiet = new List<Action<Sim>>();
        // quiet clean-up at the end of a turn
        internal static readonly List<Action<Sim, int>> TurnEnds = new List<Action<Sim, int>>();

        internal static void Register()
        {
            // Ordinal file-type order fixes counter allocation and the order of registered hooks.
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.Core).TypeHandle);
            CardFiles.Core.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.DkDruid).TypeHandle);
            CardFiles.DkDruid.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.Hard).TypeHandle);
            CardFiles.Hard.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.HunterDh).TypeHandle);
            CardFiles.HunterDh.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.Lead).TypeHandle);
            CardFiles.Lead.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.Lead2).TypeHandle);
            CardFiles.Lead2.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.Leftovers).TypeHandle);
            CardFiles.Leftovers.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.MageCards).TypeHandle);
            CardFiles.MageCards.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PaladinPriest).TypeHandle);
            CardFiles.PaladinPriest.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolDk).TypeHandle);
            CardFiles.PoolDk.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolDruidMage).TypeHandle);
            CardFiles.PoolDruidMage.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolHunterDh).TypeHandle);
            CardFiles.PoolHunterDh.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolLast).TypeHandle);
            CardFiles.PoolLast.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolNeutralA).TypeHandle);
            CardFiles.PoolNeutralA.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolNeutralB).TypeHandle);
            CardFiles.PoolNeutralB.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolPaladin).TypeHandle);
            CardFiles.PoolPaladin.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolPriest).TypeHandle);
            CardFiles.PoolPriest.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolRest).TypeHandle);
            CardFiles.PoolRest.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolRogueShaman).TypeHandle);
            CardFiles.PoolRogueShaman.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.PoolWarlockWarrior).TypeHandle);
            CardFiles.PoolWarlockWarrior.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.RogueWarrior).TypeHandle);
            CardFiles.RogueWarrior.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.ShamanNeutral).TypeHandle);
            CardFiles.ShamanNeutral.Register();
            RuntimeHelpers.RunClassConstructor(typeof(CardFiles.WarlockNeutral).TypeHandle);
            CardFiles.WarlockNeutral.Register();
            for (int i = 1; i < Db.N; i++) DeckMask |= Db.D[i].deckMask;
            foreach (var (ev, _) in Db.Rules) Db.RuleMask |= 1UL << (int)ev;
        }
        /// A rule that always listens (for counters): Library.Rule(Ev.Cast, (s, x, e) => s.p[e.side].k[MyCounter]++).
        internal static void Rule(Ev e, Hook f) => Db.Rules.Add((e, f));
        internal static void Layout(short card, params int[] slots) => layout[card] = slots;
        internal static void BranchesOf(short card, params short[] parts) { branches[card] = parts; }

        internal static int Branches(Def d) => branches.TryGetValue(d.id, out var b) ? b.Length : 0;
        internal static Def Branch(Def d, int sub) => sub > 0 && branches.TryGetValue(d.id, out var b) && sub <= b.Length
            ? Db.D[b[sub - 1]] : d;
        internal static bool PlacedBeside(Sim s, int side)
        {
            var x = s.p[side];
            for (int i = 0; i < x.nb; i++) if (Db.D[x.b[i].card].Adjacent) return true;
            return false;
        }
        internal static bool NoCries(Sim s, int side) => false;
        internal static void EndOfTurn(Sim s, int side) { foreach (var f in TurnEnds) f(s, side); }
        internal static int Multiply(Sim s, in Ctx x, int n) { foreach (var f in Multipliers) n = f(s, x, n); return n; }
        internal static ulong SpellKeys(Sim s, in Ctx x) { ulong k = 0; foreach (var f in SpellGrants) k |= f(s, x); return k; }
        /// Does this player's Hero Power and end of turn run twice?
        internal static bool Again(Sim s, int side) { foreach (var f in Twice) if (f(s, side)) return true; return false; }
        // Hero Power and every end of turn effect
        internal static readonly List<Func<Sim, int, bool>> Twice = new List<Func<Sim, int, bool>>();
        // only minions' end of turn effects
        internal static readonly List<Func<Sim, int, bool>> TwiceMinions = new List<Func<Sim, int, bool>>();
        internal static bool HeraldLimbs(Def d) => heraldLimbs.Contains(d.id);
        internal static int LimbSlot(Def d, int i, int at) => layout.TryGetValue(d.id, out var l) ? at + l[i] : -1;
        internal static short Soldier(int cls) => cls > 0 && cls < 16 ? soldier[cls] : (short)0;
        internal static bool IsSoldier(short card) => card > 0 && Array.IndexOf(soldier, card) >= 0;
        internal static bool Tiered(short card) => IsSoldier(card) || limbs.Contains(card);
        private static readonly HashSet<short> limbs = new HashSet<short>();
        internal static short Blessing(int cls) => blessing[cls];
        internal static bool IsBlessing(short card) => card > 0 && Array.IndexOf(blessing, card) >= 0;
        internal static bool NoCorpse(short card) => noCorpse.Contains(card);
        private static readonly HashSet<short> noCorpse = new HashSet<short>();
        internal static int RattleTimes(Sim s, int side) { int n = 1; foreach (var f in ExtraRattles) n += f(s, side); return n; }
        private static readonly Dictionary<short, (int, short)> heroes = new Dictionary<short, (int, short)>();
        internal static int HeroArmor(Def d) => heroes.TryGetValue(d.id, out var h) ? h.Item1 : 0;
        internal static short HeroPowerOf(Def d) => heroes.TryGetValue(d.id, out var h) ? h.Item2 : (short)0;

        /// Facts the engine keeps outside the card's own tags.
        internal static void Prepare()
        {
            soldier[1] = C.CATA_780t;
            soldier[14] = C.CATA_525t;
            soldier[7] = C.CATA_158t;
            soldier[8] = C.CATA_565t;
            soldier[9] = C.CATA_725t;
            soldier[10] = C.CATA_580t;
            blessing[2] = C.EDR_847p;
            blessing[3] = C.EDR_850p;
            blessing[4] = C.EDR_851p;
            blessing[5] = C.EDR_445p;
            blessing[8] = C.EDR_448p;
            blessing[6] = C.EDR_449p;
            blessing[7] = C.END_000p;
            blessing[1] = C.END_003p;
            var game = Db.Blank();
            for (int i = 1; i < Db.N; i++)
            {
                var d = Db.D[i];
                var c = Cards.FromId(d.Id);
                if (c == null) continue;
                if (SabberStoneCore.Actions.EitherSideRules.Supports(c)) { d.EitherSide = true; d.ChooseOne = false; }
                if (d.Limbs != null && c[(GameTag)4538] != 0) { heraldLimbs.Add(d.id); foreach (short l in d.Limbs) limbs.Add(l); }
                if (c[(GameTag)2217] != 0) noCorpse.Add(d.id);
                if (d.Type == Def.HERO) heroes[d.id] = (c[GameTag.ARMOR], Db.Of(Cards.FromAssetId(c[GameTag.HERO_POWER])));
                if (i < Db.Known && d.Type <= Def.LOCATION && d.Type != Def.POWER)
                    try
                    {
                        if (Entity.FromCard(game.Player1, c, null,
                            game.Player1.SetasideZone) is Playable q) d.Pay = SabberStoneCore.Actions.CostRules.PaymentKind(q) switch { SabberStoneCore.Model.Costs.CostPaymentKind.Health => (byte)1, SabberStoneCore.Model.Costs.CostPaymentKind.Armor => (byte)2, SabberStoneCore.Model.Costs.CostPaymentKind.Corpses => (byte)3, _ => (byte)0 };
                    }
                    catch (Exception) { }
                if (d.ChooseOne && i < Db.Known)
                    try
                    {
                        var parts = Entity.FromCard(game.Player1, c, null, game.Player1.SetasideZone).ChooseOnePlayables;
                        if (parts != null) branches[d.id] = parts.Select(q => Db.Of(q.Card)).ToArray();
                    }
                    catch (Exception) { d.ChooseOne = false; }
            }
        }
    }

    internal static class Facts { internal static void Adjust() => Library.Prepare(); }

    /// Dark Gifts: what each does to a hand card or minion.
    internal static class Gifts
    {
        internal static readonly short[] All = { C.EDR_100t, C.EDR_100t1, C.EDR_100t2, C.EDR_100t3, C.EDR_100t5, C.EDR_100t6, C.EDR_100t7,
            C.EDR_100t8, C.EDR_100t9, C.EDR_100t13 };
        private static bool Fits(short gift, ulong keys, int atk, bool cry) => gift switch
        {
            C.EDR_100t => (keys & Db.LIFESTEAL) == 0, C.EDR_100t1 => (keys & Db.ELUSIVE) == 0, C.EDR_100t2 => atk >= 3, C.EDR_100t3 =>
            (keys & Db.TAUNT) == 0, C.EDR_100t6 => (keys & Db.CHARGE) == 0 && atk >= 1,
            C.EDR_100t7 => cry, C.EDR_100t9 => (keys & Db.REBORN) == 0, C.EDR_100t13 => (keys & (Db.DIVINE | Db.WINDFURY)) == 0, _ => true
        };
        /// A different gift for each offer.
        internal static void Deal(Sim s, Ctx x)
        {
            var used = new short[Sim.MaxPick];
            int n = 0;
            for (int i = 0; i < s.npick; i++)
            {
                var d = Db.D[s.pick[i]];
                if (d.Type != Def.MINION) continue;
                short got = 0;
                int k = 0;
                foreach (short g in All) if (!Has(used, n, g) && Fits(g, d.Keys, d.Atk, d.HasCry) && s.Roll(++k) == 0) got = g;
                if (s.hintGift != null) for (int j = 0; j < s.nhint; j++) if (s.hint[j] == s.pick[i]
                        && s.hintGift[j] > 0) got = s.hintGift[j];
                s.pickGift[i] = got;
                if (got != 0) used[n++] = got;
            }
        }
        private static bool Has(short[] l, int n, short g) { for (int i = 0; i < n; i++) if (l[i] == g) return true; return false; }
        /// Any fitting gift for this hand card.
        internal static bool Random(Sim s, int side, ref Held h)
        {
            var d = Db.D[h.card];
            if (d.Type != Def.MINION) return false;
            short got = 0;
            int k = 0;
            foreach (short g in All) if (Fits(g, d.Keys | h.fl, d.Atk + h.atk, d.HasCry)
                && s.Roll(++k) == 0) got = g;
            if (got == 0) return false;
            Give(s, side, ref h, got, false);
            return true;
        }
        internal static bool Random(Sim s, int id)
        {
            ref Min m = ref s.M(id);
            var d = Db.D[m.card];
            short got = 0;
            int k = 0;
            foreach (short g in All) if (Fits(g, m.fl | m.tfl | m.afl, m.Attack, d.HasCry) && s.Roll(++k) == 0) got = g;
            if (got == 0) return false;
            Give(s, id, got);
            return true;
        }
        internal static void Give(Sim s, int side, ref Held h, short gift, bool chosen)
        {
            h.st |= Held.GIFTED;
            int id = h.id;
            switch (gift)
            {
                case C.EDR_100t: h.atk += 3; h.fl |= Db.LIFESTEAL; break;
                case C.EDR_100t1: h.atk += 2; h.hp += 2; h.fl |= Db.ELUSIVE;
                break;
                case C.EDR_100t2: h.atk -= 2; h.mod -= 2; break;
                case C.EDR_100t3: h.hp += 4; h.fl |= Db.TAUNT; break;
                case C.EDR_100t5: h.Gain(C.EDR_100t5e); break;
                case C.EDR_100t6: h.fl |= Db.CHARGE; break;
                case C.EDR_100t7: h.Gain(C.EDR_100t7e); break;
                case C.EDR_100t8: h.atk += 4; h.hp += 5; if (chosen) h.st |= Held.SWEET;
                break;
                case C.EDR_100t9: h.fl |= Db.REBORN; h.Gain(C.EDR_100t9e); break;
                case C.EDR_100t13: h.fl |= Db.DIVINE
                    | Db.WINDFURY; break;
            }
            s.Fire(new Evt { ev = Ev.Gift, side = side, who = id, card = h.card, srcCard = gift });
        }
        internal static void Give(Sim s, int id, short gift)
        {
            s.M(id).fl |= Db.GIFTED;
            switch (gift)
            {
                case C.EDR_100t: s.Buff(id, 3, 0, Db.LIFESTEAL); break;
                case C.EDR_100t1: s.Buff(id, 2, 2, Db.ELUSIVE); break;
                case C.EDR_100t2: s.Buff(id, -2, 0); break;
                case C.EDR_100t3: s.Buff(id, 0, 4, Db.TAUNT); break;
                case C.EDR_100t5: s.Buff(id, 0, 0, 0, C.EDR_100t5e); break;
                case C.EDR_100t6: s.Buff(id, 0, 0, Db.CHARGE); break;
                case C.EDR_100t7: s.Buff(id, 0, 0, 0, C.EDR_100t7e); break;
                case C.EDR_100t8: s.Buff(id, 4, 5); break;
                case C.EDR_100t9: s.Buff(id, 0, 0, Db.REBORN, C.EDR_100t9e); break;
                case C.EDR_100t13: s.Buff(id, 0, 0, Db.DIVINE | Db.WINDFURY); break;
            }
            s.Fire(new Evt { ev = Ev.Gift, side = s.SideOf(id), who = id, card = s.M(id).card, srcCard = gift });
        }
    }
}
