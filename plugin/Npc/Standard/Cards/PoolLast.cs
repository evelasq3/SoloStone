namespace SoloStone.StandardAi.CardFiles
{
    using System;
    using SabberStoneCore.Actions;
    using SabberStoneCore.Enums;
    using SabberStoneCore.Model;
    using static SoloStone.StandardAi.C;
    using static SoloStone.StandardAi.Db;

    /// Cards that random effects can make and that needed something new from the core.
    internal static class PoolLast
    {
        internal static void Register()
        {
            // Reborn as it was: Sim.Bury does it. The enchantment is what other minions get from it.
            D[CAP_800].Done();
            D[CAP_800e].Keep();

            // The next heal this turn deals damage: Sim.Mend asks for the effect.
            D[CATA_301e].ThisTurn();
            D[CATA_301].OnUse((s, x) => s.AddFx(x.side, CATA_301e));

            // Attacks whatever enemy its owner is about to heal, before the heal.
            D[TLC_821].On(Ev.Healing, (s, x, e) =>
            {
                if (e.side != x.side || !s.Alive(x.id) || !s.Alive(e.who) || (e.who < 0 ? -1 - e.who : s.SideOf(e.who)) == x.side
                    || s.p[x.side].hp <= 0)
                    return;
                s.Fight(x.id, e.who, false);
            });

            // The enemy hero cannot be healed until its owner's next turn: Sim.Mend asks for the effect.
            D[TLC_250].OnPlay((s, x) => s.AddFx(x.side, TLC_250e));
            D[TLC_250e].Keep().On(Ev.TurnStart, (s, x, e) => { if (e.side == x.side) s.EndFx(x); });

            // Whenever it gains stats, 1/1 more. Only on the board: what it gains in hand or deck tells nobody here.
            D[JAIL_330].On(Ev.Gain, (s, x, e) =>
            {
                if (e.who == x.id && !s.extra) { s.extra = true; s.Buff(x.id, 1, 1); s.extra = false; }
            });

            // Sim.Put doubles what is summoned beside it.
            D[CORE_DAL_575].Done();

            // Whether an enemy's card began in its deck is not for the other player to know: none, as far as it can tell.
            D[DINO_409].WithCost((Sim s, int side, ref Held h) => -s.p[side].k[K.Foreign]);
            K.Veiled[K.Foreign] = true;
            Library.Guess.Add((s, me, roll) => s.p[1 - me].k[K.Foreign] = 0);

            // Sim.PlayCard casts a marked spell twice.
            D[JAIL_123e].Done();
            D[JAIL_123].OnPlay((s, x) => s.Discover(x,
                s.Pool(OfflinePoolFilter.Discover(type: CardType.SPELL, minCost: 5), x.side, x.card))).OnPick((s, x, i) =>
                {
                    var h = Sim.Fresh(s.pick[i]);
                    h.Gain(JAIL_123e);
                    s.ToHand(x.side, h);
                });

            // Turned into something, it becomes a minion that costs 2 more than that.
            D[EDR_529].TurnsInto = (s, side, to) =>
            {
                int cost = D[to].Cost;
                short c = s.Random(OfflinePoolFilter.Random(type: CardType.MINION, minCost: cost >= 10 ? cost : Math.Min(10, cost + 2),
                    maxCost: cost >= 10 ? cost : Math.Min(10, cost + 2)), side, EDR_529, PoolDestination.Transform);
                return c > 0 ? c : to;
            };
            D[EDR_529].Done();

            // In place of the turn's draw: Discover a card of the own deck, 3 cheaper; the other two are gone.
            D[CATA_591].OnPlay((s, x) => { if (!s.HasFx(x.side, CATA_591e)) s.AddFx(x.side, CATA_591e); });
            D[CATA_591e].Keep().OnPick((s, x, i) =>
            {
                int id = s.pickId[i];
                for (int k = 0; k < s.offered; k++) if (k != i)
                {
                    int at = s.DeckSlot(x.side, s.pickId[k]);
                    if (at >= 0) s.RemoveDeck(x.side, at);
                }
                int card = s.TakeId(x.side, id);
                if (card != 0 && s.HandSlot(x.side, card) >= 0) s.H(x.side, card).mod -= 3;
            });
            D[CATA_591e].TurnDraw = (s, x) => s.DiscoverDeck(x, h => true);
        }
    }
}
