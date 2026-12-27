using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// A wide turn has more lines than the search keeps. A free hit on the enemy hero must not be lost with the dropped ones.
public static class MissedHitTests
{
    // Spirit Wolf stayed home with the way to the hero open and no Secret in play.
    private static Game Position()
    {
        var g = Fixture(CardClass.SHAMAN, CardClass.DRUID); g.Turn = 19;
        g.Player1.BaseMana = 10; g.Player1.UsedMana = 0; g.Player2.BaseMana = 9;
        g.Player1.Hero.Damage = 15; g.Player2.Hero.Damage = 9;
        Board(g, true, "EX1_008", true); Board(g, true, "EX1_284", true); Board(g, true, "EX1_tk11", true); Board(g, true, "EX1_284", true);
        var cairne = Board(g, false, "EX1_110"); cairne.HasTaunt = false; cairne.AttackDamage = 4; cairne.BaseHealth = 5; cairne.Damage = 2; Board(g, false, "EX1_573"); Board(g, false, "EX1_573t"); Board(g, false, "EX1_573t");
        foreach (var id in new[] { "EX1_067", "CS2_042", "CS2_045", "EX1_258", "EX1_238" }) Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
        return g;
    }
    public static void TestNoFreeHitIsLeftWhenTheTurnEnds()
    {
        // Fewer kept lines drop the hit more often than the live width; the rule must hold for each.
        foreach (int width in new[] { 3, 4, 5, 6, 8, 10, 12 }) foreach (int seed in new[] { 71, 72 }) {
            var g = Position(); var profile = InfiniteStatsTests.Elite().WithBudget(new Budget(280000, 70000, 4000, 4, 4, 60, width));
            var view = FairBotState.Create(g, 1, seed, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });
            var state = view; string text = "width " + width + " seed " + seed + ": "; bool ended = false;
            // A plan may stop early to be made again there, as the pilot does.
            for (int plans = 0; plans < 12 && !ended; plans++) {
                var job = TurnPlanner.Job(state, profile, DeckPlans.DragonWarrior, 71); Run(job);
                foreach (var action in job.Result.Line) {
                    text += action + ";"; ended = action.Type == PlayerTaskType.END_TURN;
                    if (!ended) state = state.Apply(action);
                }
            }
            Check(ended, "the turn never ends: " + text);
            Check(!state.Facts.Opponent.Board.Any(c => c.Taunt), "fixture premise: no Taunt is left in the way: " + text);
            var missed = state.Actions.Where(a => a.Type == PlayerTaskType.MINION_ATTACK && a.Target == g.Player2.Hero.Id).ToArray();
            Check(missed.Length == 0, "the turn ends with a free hit left: " + string.Join(",", missed.Select(a => a.ToString())) + " after " + text);
        }
    }
}
