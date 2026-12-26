namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;
    using Tag = SabberStoneCore.Enums.GameTag;

    /// One or two cards of every kind: location, sigil, quest, secret, Shatter, Choose One, Outcast, start of game, hand triggers, cost effects.
    internal static class Lead2
    {
        internal static void Register()
        {
            // Sigil: a spell without a Cast stays beside the board and listens.
            D[CATA_528].On(Ev.TurnStart, (s, x, e) => { if (e.side != x.side) return; s.EndFx(x); s.Summon(x.side, CATA_528t); });
            // Costs that depend on the position.
            D[JAIL_514].WithCost((Sim s, int side, ref Held h) => -s.p[side].nh).OnCast((s, x) => s.Draw(x.side, 3));
            D[CORE_BT_801].WithCost((Sim s, int side, ref Held h) => s.Edge(side, h) ? 1 - Sim.Printed(h) - h.mod : 0)
                .OnCast((s, x) => s.Zap(x, x.target, 3));
            D[CORE_SW_066].OnPlay((s, x) => s.Silence(x.target));
            D[CORE_EX1_169].OnCast((s, x) => s.GainMana(x.side, 1));
            D[CORE_EX1_145].OnCast((s, x) => s.AddFx(x.side, Of("EX1_145o")));
            D[Of("EX1_145o")].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) => side == x.side && D[h.card].Type == Def.SPELL
                ? cost - 2 : cost).On(Ev.Cast, (s, x, e) =>
                {
                    if (e.side == x.side) s.EndFx(x);
                }).ThisTurn();
            // Back at the end of the turn: the note on the player remembers it.
            D[END_025].OnCast((s, x) =>
            {
                s.Zap(x, x.target, 3);
                if (!s.Alive(x.target)) s.AddFx(x.side, END_025e, 0, x.held.Is(Held.START | Held.KEPT) ? 1 : 0);
            });
            D[END_025e].On(Ev.TurnEnd, (s, x, e) =>
            {
                bool own = s.D(x) == 1;
                s.EndFx(x);
                var h = Sim.Fresh(END_025);
                if (own) h.st |= Held.KEPT;
                s.ToHand(x.side, h);
            }).Reads(e => e is SabberStoneCore.Model.Entities.Enchantment { Creator: SabberStoneCore.Model.Entities.IPlayable bolt }
                && e.Game.HistoryFacts.Query.StartedInDeck(bolt.Id, bolt.Controller.Id) ? 1 : 0);
            // Counting while it is held: h.d is the mana spent.
            D[CATA_131].InHand(Ev.Spend, (s, x, e) => { if (e.side == x.side) s.D(x) += e.n; })
                .Reads(e => e is SabberStoneCore.Model.Entities.IPlayable p && p.Zone?.Type == Zone.HAND
                ? p.Game.HistoryFacts.Query.ManaSpentWhileHolding(p.Id, p.Controller.Id) : 0)
                .OnPlay((s, x) => { if (x.held.d >= 4) s.Ramp(x.side, 1, true); else s.GainMana(x.side, 1); });
            // A location.
            D[JAIL_511].OnUse((s, x) =>
            {
                int n = s.p[x.side].nh, id = s.Summon(x.side, JAIL_511t, s.Right(x), n, n);
                if (id == 0) return;
                if (n == 0) s.Destroy(id);
                s.Settle();
                var l = s.Living(s.Mins(1 - x.side));
                if (s.winner < 0 && s.Alive(id) && l.Any) s.Fight(id, s.Any(l), false);
            }).NeedsRoom();
            // Garona's three.
            D[TIME_875].OnPlay((s, x) =>
            {
                var q = s.p[1 - x.side];
                for (int i = 0; i < q.nh; i++) if (q.h[i].card == TIME_875t)
                {
                    s.RemoveHand(1 - x.side, i);
                    q.hp -= q.hp - q.hp / 2;
                    return;
                }
            });
            D[TIME_875t].OnStart((s, x) =>
            {
                var h = s.Dk(x.side, x.id);
                int i = s.DeckSlot(x.side, x.id);
                if (i < 0) return;
                s.RemoveDeck(x.side, i);
                s.IntoDeck(1 - x.side, h, by: x.side);
            })
                .OnPlay((s, x) =>
                {
                    s.Draw(x.side);
                    if (s.On(x.id) && s.M(x.id).card == TIME_875t) s.ShuffleMinion(x.id, x.side, Sim.Fresh(TIME_875t));
                });
            D[TIME_875t1].On(Ev.AfterAttack, (s, x, e) =>
            {
                if (e.who != Sim.Hero(x.side)) return;
                for (int k = 0; k < 2; k++) s.DrawWhere(k == 0 ? x.side : 1 - x.side, h => D[h.card].Legendary);
            });
            // Choose One: each branch is a card of its own.
            D[EDR_813a].OnCast((s, x) => { s.Summon(x.side, EDR_813at); s.Summon(x.side, EDR_813at); });
            D[EDR_813b].OnCast((s, x) => { if (s.SpendCorpses(x.side, 2)) s.Zap(x, x.target, 4); });
            D[EDR_813].Done();
            // First of its kind each turn.
            D[EDR_844].WithCosts((Sim s, Ctx x, int side, ref Held h, int cost) =>
            {
                if (side != x.side || !D[h.card].Is(DRAGON)) return cost;
                var q = s.p[side];
                if (s.cur == side) for (int i = q.turnAt; i < q.nplay; i++) if (D[q.play[i]].Is(DRAGON)) return cost;
                return 1;
            });
            D[JAIL_384].OnStart((s, x) =>
            {
                var q = s.p[x.side];
                var l = new short[80];
                int n = 0;
                for (int i = 0; i < q.nd; i++) if (q.d[i].id != x.id && D[q.d[i].card].Legendary) l[n++] = q.d[i].card;
                for (int i = 0; i < q.nh; i++) if (q.h[i].id != x.id && D[q.h[i].card].Legendary) l[n++] = q.h[i].card;
                for (int i = 0; i < n; i++) s.IntoDeck(x.side, l[i]);
            });
            // Overdrawn cards wait in the bag.
            D[JAIL_509].OnStart((s, x) => s.AddFx(x.side, JAIL_509e));
            D[JAIL_509e].Keep();
            Library.Overdraw.Add((s, side, h) => { if (!s.HasFx(side, JAIL_509e)) return false; s.Bag(side, JAIL_509e, h); return true; });
            Library.Quiet.Add(s =>
            {
                for (int side = 0; side < 2; side++) while (s.p[side].nh < Side.HandMax && s.p[side].nbag > 0
                    && s.Bagged(side, JAIL_509e) is var i && i >= 0) { var h = s.Unbag(side, i); h.mod--; s.ToHand(side, h); }
            });
            Bridge.Extra.Add((g, c, side, see) =>
            {
                foreach (var e in c.AppliedEnchantments ?? new System.Collections.Generic.List<SabberStoneCore.Model.Entities.Enchantment>())
                    if (e.Card.Id == "JAIL_509e") foreach (var p in SabberStoneCore.Actions.PayloadRules.Entries(e,
                        126701)) if (side.nbag < Side.DeckMax)
                        {
                            side.bagOf[side.nbag] = JAIL_509e;
                            side.bag[side.nbag++] = see
                                ? Bridge.Item((SabberStoneCore.Model.Entities.IPlayable)p, c) : new Held { fix = -1 };
                        }
            });
            // Extra Battlecries, Deathrattles, end of turn effects and Hero Power.
            D[TIME_064].WithAura((s, x) => s.p[x.side].afl |= USED);
            Library.Twice.Add((s, side) => s.CountOf(side, TIME_064) > 0);
            Library.ExtraRattles.Add((s, side) => s.CountOf(side, TIME_064) > 0 ? 1 : 0);
            // Colossal; the body follows its legs.
            D[CATA_139].On(Ev.Gain, (s, x, e) =>
            {
                if (e.side == x.side && Array.IndexOf(legs, e.card) >= 0) s.Buff(x.id, e.n, e.other);
            });
            Library.Layout(CATA_139, 1, 0, 2, -1);
            foreach (short leg in legs) D[leg].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Buff(x.id, 1, 1); });
            D[TLC_249].OnDeath((s, x) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var l = s.Living(s.Foes(x.side));
                    if (l.Any) s.Hurt(x, s.Any(l), 1);
                }
            });
            // Quests: x.d counts.
            Func<SabberStoneCore.Model.Entities.IEntity, int> steps = e => e is SabberStoneCore.Model.Entities.Spell p
                && p.Zone?.Type == Zone.SECRET ? p.QuestProgress : 0;
            D[TLC_602].On(Ev.TurnEnd, (s, x, e) => { if (e.side == x.side) s.Step(x, 10, TLC_602t); }).Reads(steps);
            D[TLC_460].On(Ev.Discover, (s, x, e) => { if (e.side == x.side) s.Step(x, 8, TLC_460t); }).Reads(steps);
            D[TLC_631].On(Ev.Damage, (s, x, e) =>
            {
                if (s.cur == x.side && e.n == 2 && e.side == 1 - x.side && e.other == x.side) s.Step(x,
                    12, TLC_631t);
            }).Reads(steps);
            // Shatter: the two halves are cards.
            Do drakes = (s, x) => { s.Summon(x.side, CATA_479t3); s.Summon(x.side, CATA_479t3); }, wings = (s, x) =>
                s.BuffAll(s.Mins(x.side), 1, 0, DIVINE);
            D[CATA_479t].OnCast(drakes);
            D[CATA_479t2].OnCast(wings);
            D[CATA_479].OnCast((s, x) => { drakes(s, x); wings(s, x); });
            D[CATA_489t].OnCast((s, x) => s.Zap(x, x.target, 4));
            D[CATA_489t2].OnCast((s, x) => s.ZapAll(x, s.Foes(x.side), 2));
            D[CATA_489].OnCast((s, x) => { s.Zap(x, x.target, 4); s.ZapAll(x, s.Foes(x.side), 2); });
            // Secrets: they listen on the enemy's turn and reveal themselves.
            D[CORE_EX1_610].On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side || e.other != Sim.Hero(x.side)) return;
                s.Reveal(x);
                s.ZapAll(x, s.Foes(x.side), 2);
                s.Settle();
            });
            D[CORE_EX1_611].On(Ev.Attack, (s, x, e) =>
            {
                if (e.side == x.side || e.who <= 0 || !s.Alive(e.who)) return;
                s.Reveal(x);
                s.Bounce(e.who, 2);
                s.defender = 0;
            });
            D[CORE_EX1_287].On(Ev.Cast, (s, x, e) => { if (e.side == x.side || s.stopped) return; s.Reveal(x); s.stopped = true; });
        }
        private static readonly short[] legs = { CATA_139t, CATA_139t2, CATA_139t3, CATA_139t4 };
    }
}
