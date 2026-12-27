using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static ReplyTests;

// A combo Freeze Mage spent both Frostbolts, an Ice Lance, both Fireballs and Pyroblast on minions.
public static class BurnReserveTests
{
    private const int Any = int.MaxValue;
    private static HoldRule Reserve(string id, double damage) => new HoldRule(HoldCondition.BurnReserve, damage, new[] { id });
    // The plan AutoDeckPlan derives for a combo burn deck; without the reserve it is the plan that spent the burn on minions.
    private static DeckPlan Combo(bool reserve)
    {
        var holds = new[] { new HoldRule(HoldCondition.ThreatOrLethal, 2, new[] { "CS2_029", "CS2_031", "EX1_279" }) };
        if (reserve) holds = holds.Concat(new[] { Reserve("CS2_024", 3), Reserve("CS2_031", 4), Reserve("CS2_029", 6), Reserve("EX1_279", 10) }).ToArray();
        return new DeckPlan("auto:burn", "burn", null, null, null, holds, null,
            new[] { new AggressionPoint(1, Any, Any, .6), new AggressionPoint(1, Any, 12, 1.6), new AggressionPoint(1, 10, Any, .4), new AggressionPoint(1, 10, 8, 1.8) },
            null, null, null, new EvaluatorWeights(1.0, .8, 2.2, 1.2, 1.8, 1.5, 0, 0, 0, 1, 0, 0));
    }
    private static readonly string[] Burn = { "CS2_024", "CS2_031", "CS2_029", "EX1_279" };
    private static Game Position(int mana, int enemyMana, int enemyHand, params string[] hand)
    {
        var g = Fixture(CardClass.MAGE, CardClass.PALADIN);
        g.Player1.BaseMana = mana; g.Player2.BaseMana = enemyMana;
        foreach (var id in hand) Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
        for (int i = 0; i < enemyHand; i++) Entity.FromCard(g.Player2, Cards.FromId("CS2_182"), zone: g.Player2.HandZone);
        return g;
    }
    private static string[] BurnPlayed(Game g, bool reserve)
    {
        var hand = g.Player1.HandZone.ToDictionary(c => c.Id, c => c.Card.Id);
        var job = TurnPlanner.Job(View(g), InfiniteStatsTests.Elite(), Combo(reserve), 71); Run(job);
        return job.Result.Line.Where(a => hand.TryGetValue(a.Source, out var id) && Burn.Contains(id)).Select(a => hand[a.Source]).ToArray();
    }
    private static void KeepsBurn(Game g, string where)
    {
        var before = BurnPlayed(g, false); var after = BurnPlayed(g, true);
        Check(before.Length > 0, where + ": fixture no longer spends burn without the reserve");
        Check(after.Length == 0, where + ": burn spent on a minion: " + string.Join(",", after));
    }
    public static void TestTurnSixKeepsBurnFromMidsizeMinion()
    {
        var g = Position(6, 5, 7, "EX1_279", "EX1_007", "EX1_289", "CS2_029", "CS2_029", "EX1_295");
        g.Player2.Hero.Damage = 4; Board(g, true, "EX1_015", true); Board(g, false, "EX1_558");
        KeepsBurn(g, "Harrison");
    }
    public static void TestEveryHeldBurnCopyCounts()
    {
        double Value(bool reserve, params string[] hand)
        {
            var g = Position(5, 5, 0, hand); Board(g, false, "CS2_179");
            return new DeckPlanEvaluator(Combo(reserve)).Evaluate(View(g).Facts);
        }
        double Gain(params string[] hand) => Value(true, hand) - Value(false, hand);
        Check(System.Math.Abs(Gain("CS2_029", "CS2_029", "EX1_279") - 22) < 1e-6, "each copy is reserved beside a 5-health minion");
        Check(System.Math.Abs(Gain("EX1_279") - 10) < 1e-6 && Gain("EX1_007") == 0, "only burn is reserved");
    }
    public static void TestFatalDamageSecretStopsThreatPenalty()
    {
        double Threatened(string secret)
        {
            var g = Position(5, 5, 0); g.Player1.Hero.Damage = 25;
            for (int i = 0; i < 2; i++) Board(g, false, "CS2_182", true);
            Entity.FromCard(g.Player1, Cards.FromId(secret), zone: g.Player1.SecretZone);
            return new DeckPlanEvaluator(Combo(false)).Evaluate(View(g).Facts);
        }
        // Same cost, so the same secret value: the whole difference is the 200-point threat penalty.
        Check(System.Math.Abs(Threatened("EX1_295") - Threatened("EX1_287") - 200) < 1e-6, "Ice Block survives the threatened turn, Counterspell does not");
        // In a reply the penalty returns once the Secret is spent: only Ice Block's loss costs those 200 points.
        double Lost(string secret)
        {
            double Reply(bool spent)
            {
                var g = Position(5, 5, 0); g.Player1.Hero.Damage = 25;
                for (int i = 0; i < 2; i++) Board(g, false, "CS2_182", true);
                Entity.FromCard(g.Player1, Cards.FromId(secret), zone: g.Player1.SecretZone);
                var leaf = View(g);
                if (spent) g.Player1.SecretZone.Remove(g.Player1.SecretZone.First());
                var state = View(g); var ended = state.Apply(state.Actions.Single(a => a.Type == SabberStoneCore.Tasks.PlayerTasks.PlayerTaskType.END_TURN));
                return new DeckPlanEvaluator(Combo(false)).ReplyValue(ended.Determinize(new[] { "CS2_182" }, 91).ForReply().Facts, leaf.Facts, leaf.Facts.Own.Hand);
            }
            return Reply(false) - Reply(true);
        }
        Check(System.Math.Abs(Lost("EX1_295") - Lost("EX1_287") - 200) < 1e-6, "spent Ice Block restores the penalty: " + Lost("EX1_295") + "/" + Lost("EX1_287"));
        var protects = Cards.All.Where(c => c.IsSecret && c.Type == CardType.SPELL && DeckPlanEvaluator.PreventsFatalDamage(c.Id)).Select(c => c.Name).Distinct().ToArray();
        Check(protects.Length > 0 && protects.All(n => n == "Ice Block"), "fatal-damage secrets: " + string.Join(", ", protects));
    }
}
