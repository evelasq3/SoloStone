using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// A final hit that only some of the opponent's possible Secrets stop.
public static class SecretLethalTests
{
    // An attacking deck prices each point of damage to a low opponent highly, as the derived Hound Pack plan does.
    private static readonly DeckPlan Aggressive = new DeckPlan("auto:aggressive", DeckPlans.Miracle, null, null, null, null, null,
        new[] { new AggressionPoint(1, int.MaxValue, int.MaxValue, 1.6), new AggressionPoint(1, int.MaxValue, 12, 2.6) },
        null, null, null, new EvaluatorWeights(1.0, .8, 2.2, 1.2, 1.8, 1.5, 0, 0, 0, 1, 0, 0));
    private static Game Position(string secret, int life, params string[] attackers)
    {
        var g = Fixture(CardClass.HUNTER, CardClass.MAGE);
        g.Player1.BaseMana = 5; g.Player1.UsedMana = 4; g.Player2.BaseMana = 5;
        g.Player2.Hero.Damage = 30 - life;
        // Played from hand, so the bot knows only that a Mage Secret is in play.
        var hidden = Entity.FromCard(g.Player2, Cards.FromId(secret), zone: g.Player2.HandZone);
        g.CurrentPlayer = g.Player2; Check(g.Process(PlayCardTask.Spell(g.Player2, (Spell)hidden)), "fixture: Secret played");
        g.CurrentPlayer = g.Player1; Check(g.Player2.SecretZone.Count == 1, "fixture: Secret in play");
        foreach (var id in attackers) Board(g, true, id, true);
        return g;
    }
    // Mages that usually run Ice Block, as in Classic: the likeliest Secret is the one that stops the kill.
    private static void CheckAllAttack(Game g) => CheckPlan(g, true, "EX1_295", "EX1_295", "EX1_289", "EX1_287", "CS2_029", "CS2_029");
    private static void CheckPlan(Game g, bool attack, params string[] mage)
    {
        var decks = new[] { new PopulationDeck("mage", CardClass.MAGE, mage) };
        NpcWorldHooks.ClassicPopulation = () => decks;
        try { CheckPlan(g, attack); } finally { NpcWorldHooks.ClassicPopulation = null; }
    }
    private static void CheckPlan(Game g, bool attack)
    {
        var view = View(g); var attackers = g.Player1.BoardZone.Where(m => m.CanAttack).Select(m => m.Id).ToArray();
        var job = TurnPlanner.Job(view, InfiniteStatsTests.Elite(), Aggressive, 71); Run(job);
        var line = job.Result.Line; string text = string.Join(";", line) + " of " + string.Join(", ", job.Result.Candidates.Select(c => c.Key + "=" + c.Value));
        if (attack) Check(attackers.All(id => line.Any(a => a.Source == id)), "an attacker stayed home: " + text);
        else Check(!line.Any(a => attackers.Contains(a.Source)), "the attack loses to the likely Secret: " + text);
    }
    // The last 2 damage stayed home against an unknown Mage Secret.
    public static void TestLastHitIsMadeIntoAnUnknownSecret() => CheckAllAttack(Position("EX1_289", 2, "CS2_171"));
    public static void TestWholeLethalIsMadeIntoAnUnknownSecret() => CheckAllAttack(Position("EX1_289", 6, "EX1_028", "CS2_171"));
    public static void TestIceBlockIsStillAttacked() => CheckAllAttack(Position("EX1_295", 2, "CS2_171"));
    // These Mages run Vaporize and no other Secret. It would remove the only Taunt in front of 8 damage at 5 health.
    public static void TestBlockerIsKeptFromALikelyVaporize()
    {
        var g = Position("EX1_594", 2, "CS2_179"); g.Player1.Hero.Damage = 25; Board(g, false, "CS2_162", true); Board(g, false, "CS2_120", true);
        CheckPlan(g, false, "EX1_594", "EX1_594", "CS2_029", "CS2_029");
    }
    // A turn that some reply punishes has a score far below zero, which was read as a finished game.
    public static void TestLastHitIsAddedInDangerToo()
    {
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var decks = new[] { new PopulationDeck("mage", CardClass.MAGE, new[] { "EX1_295", "EX1_295", "EX1_289", "EX1_287", "CS2_029", "CS2_029" }) };
        NpcWorldHooks.ClassicPopulation = () => decks;
        try {
            var job = new TurnPlannerJob(View(ExactLethalWithABigBoard()), InfiniteStatsTests.Elite(), Aggressive, 71, InfiniteStatsTests.Elite().Budget.PlanNodes, null); Run(job);
            var beam = (TurnBeam)typeof(TurnPlannerJob).GetField("beam", hidden).GetValue(job);
            int Added(TurnLine win, double value, double? survival)
            {
                var best = new TurnLine { Actions = win.Actions.Take(win.Actions.Count - 1).ToList(), Value = value, Survival = survival };
                return ((TurnLine)typeof(TurnPlannerJob).GetMethod("ExtendWithFinalHit", hidden).Invoke(job, new object[] { best })).Actions.Count - best.Actions.Count;
            }
            var stopped = beam.ScoredLeaves.Where(n => n.UnverifiedWin && n.Actions.Count > 0 && Added(n, 0, null) == 1).ToArray();
            Check(stopped.Length > 0, "fixture premise: the last hit is added to a safe turn");
            Check(stopped.All(n => Added(n, -999965, .07) == 1), "the last hit is added to a turn in danger");
            Check(stopped.All(n => Added(n, 1000000, null) == 0), "a won turn stays as it is");
        } finally { NpcWorldHooks.ClassicPopulation = null; }
    }
    // The whole turn: 4 + 3 + 5 + 2 damage against 14 health.
    public static void TestExactLethalWithABigBoardKeepsItsLastHit() => CheckAllAttack(ExactLethalWithABigBoard());
    private static Game ExactLethalWithABigBoard()
    {
        var g = Position("EX1_289", 14, "CS2_182", "CS2_124", "EX1_399", "CS2_171");
        foreach (var m in g.Player1.BoardZone) if (m.Card.Id == "EX1_399") m.AttackDamage = 5; else if (m.Card.Id == "CS2_171") m.AttackDamage = 2;
        Board(g, true, "CS2_182"); Board(g, true, "CS2_187");
        foreach (var id in new[] { "EX1_534", "EX1_617", "EX1_538", "CS2_119" }) Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
        for (int i = 0; i < 7; i++) Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), zone: g.Player2.HandZone);
        return g;
    }
}
