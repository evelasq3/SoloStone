using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static ReplyTests;

public static class ConcealTests
{
    private const int Any = int.MaxValue;
    // A Miracle Rogue's derived combo weights and aggression.
    private static readonly DeckPlan Miracle = new DeckPlan("auto:miracle", DeckPlans.Miracle, null, null,
        new[] { new CardRoleEntry("EX1_095", CardRole.Refill) }, null, null,
        new[] { new AggressionPoint(1, Any, Any, .6), new AggressionPoint(1, Any, 12, 1.6), new AggressionPoint(1, 10, Any, .4), new AggressionPoint(1, 10, 8, 1.8) },
        null, null, null, new EvaluatorWeights(1.0, .8, 2.2, 1.2, 1.8, 1.5, 0, 0, 0, 1, 0, 0));
    private static Game Position()
    {
        var g = Fixture(CardClass.ROGUE, CardClass.PALADIN);
        while (g.Player1.DeckZone.Count > 13) g.Player1.DeckZone.Remove(g.Player1.DeckZone.First());
        while (g.Player2.DeckZone.Count > 15) g.Player2.DeckZone.Remove(g.Player2.DeckZone.First());
        g.Player1.Hero.HeroPower.IsExhausted = true;
        return g;
    }
    private static void CheckConceal(Game g, bool cast)
    {
        var conceal = Entity.FromCard(g.Player1, Cards.FromId("EX1_128"), zone: g.Player1.HandZone);
        var job = TurnPlanner.Job(View(g), InfiniteStatsTests.Elite(), Miracle, 71); Run(job);
        Check(job.Result.Line.Any(a => a.Source == conceal.Id) == cast, "Conceal: " + string.Join(";", job.Result.Line)
            + " of " + string.Join(", ", job.Result.Candidates.Select(c => c.Key + "=" + c.Value)));
    }
    // With Auctioneer out and 2 mana left, the bot ended its turn instead of drawing.
    public static void TestConcealIsCastWithAuctioneerOut()
    {
        var g = Position();
        g.Player1.BaseMana = g.Player2.BaseMana = 9; g.Player1.UsedMana = 7; g.Player1.Hero.Damage = 2; g.Player2.Hero.Damage = 9;
        for (int i = 0; i < 8; i++) Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), zone: g.Player2.HandZone);
        Board(g, true, "CS2_117", true); Board(g, true, "EX1_095");
        Board(g, false, "CS2_088").HasTaunt = true; Board(g, false, "EX1_058");
        CheckConceal(g, true);
    }
    // A lost bot cast Conceal with no minion in play.
    public static void TestLostTurnKeepsConcealOnEmptyBoard()
    {
        var g = Position(); g.Player1.Hero.Damage = 29;
        for (int i = 0; i < 3; i++) Board(g, false, "CS2_182", true);
        CheckConceal(g, false);
    }
}
