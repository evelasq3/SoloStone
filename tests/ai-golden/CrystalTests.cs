using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// Wild Growth stayed in hand on turns 3 and 5 for a hero power, and Nourish took three cards over two crystals on turn 9.
public static class CrystalTests
{
    private static Game Position(int crystals, params string[] hand)
    {
        var g = Fixture(CardClass.DRUID, CardClass.PALADIN); g.Turn = 2 * crystals - 1;
        g.Player1.BaseMana = crystals; g.Player2.BaseMana = crystals - 1;
        foreach (var id in hand) {
            var card = Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
            // The Classic costs.
            if (id == "CS2_013") card[GameTag.COST] = 2; else if (id == "EX1_164") card[GameTag.COST] = 5;
        }
        return g;
    }
    private static TurnPlannerJob Plan(Game g)
    {
        var profile = NpcCatalog.All[0];
        var job = new TurnPlannerJob(View(g), profile, DeckPlans.DragonWarrior, 71, profile.Budget.PlanNodes, null); Run(job);
        return job;
    }
    private static bool Plays(Game g, string id, int choice = 0) => Plan(g).Result.Line.Any(a => a.Type == PlayerTaskType.PLAY_CARD
        && g.IdEntityDic[a.Source].Card.Id == id && (choice == 0 || a.ChooseOne == choice));

    public static void TestWildGrowthOnTurnThree() =>
        Check(Plays(Position(2, "CS2_013", "CS2_182", "CS2_182", "CS2_012", "EX1_166"), "CS2_013"), "Wild Growth with two crystals");
    public static void TestWildGrowthOnTurnFive()
    {
        var g = Position(3, "CS2_013", "CS2_182", "CS2_182", "CS2_012", "EX1_166"); Board(g, false, "CS2_101t", true);
        Check(Plays(g, "CS2_013"), "Wild Growth with three crystals");
    }
    public static void TestNourishTakesTheCrystals()
    {
        var g = Position(5, "EX1_164", "CS2_182", "CS2_200", "EX1_166", "CS2_182", "CS2_200", "EX1_166");
        Check(Plays(g, "EX1_164", 1), "Nourish for two crystals with a full hand of expensive cards");
    }
    public static void TestLateRampIsNotOvervalued()
    {
        double Gain(int crystals) { var g = Position(crystals); double before = DeckPlanEvaluator.ExtraCrystals(View(g).Facts.Own, View(g).Facts, true);
            g.Player1.BaseMana++; return DeckPlanEvaluator.ExtraCrystals(View(g).Facts.Own, View(g).Facts, true) - before; }
        Check(Gain(10) == 0 && Gain(8) < Gain(5) && Gain(5) < Gain(2), "a crystal is worth less the later it comes, and nothing at ten");
        var late = Position(9, "CS2_013", "CS2_200", "CS2_182"); late.Turn = 17;
        Check(Plays(late, "CS2_200"), "nine mana develops a minion before anything else");
    }
    public static void TestEndingTheTurnKeepsTheValueOfExtraCrystals()
    {
        foreach (int extra in new[] { 1, 3 }) {
            var g = Position(6); g.Player1.BaseMana += extra; g.Player2.BaseMana += extra;
            var before = View(g).Facts; var after = View(g).ForReplyEndTurn().Facts;
            Check(Math.Abs(DeckPlanEvaluator.ExtraCrystals(before.Own, before, true) - DeckPlanEvaluator.ExtraCrystals(after.Own, after, true)) < 1e-9, "own crystals");
            Check(Math.Abs(DeckPlanEvaluator.ExtraCrystals(before.Opponent, before, true) - DeckPlanEvaluator.ExtraCrystals(after.Opponent, after, false)) < 1e-9, "opponent's crystals");
        }
    }
    public static void TestOrdinaryTurnsAreNotRamp()
    {
        for (int crystals = 1; crystals < 10; crystals++) {
            var f = View(Position(crystals)).Facts;
            Check(Math.Abs(DeckPlanEvaluator.ExtraCrystals(f.Own, f, true)) < 1e-9 && Math.Abs(DeckPlanEvaluator.ExtraCrystals(f.Opponent, f, true)) < 1e-9,
                "no value for the normal crystals of turn " + f.Turn);
        }
    }
}
