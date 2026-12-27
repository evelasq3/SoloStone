using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// Keeper of the Grove silenced the enemy Ragnaros. His 8 damage was counted as an attack and as a turn effect, so a
// Silence looked like a free gain. Play-outs did not show that silencing was wrong there, so no test forbids it.
public static class FreedMinionTests
{
    private static readonly DeckPlan Control = new DeckPlan("freed-test", "freed-test", DeckPlans.DragonWarrior.MatchupClasses, new MulliganRule[0], new CardRoleEntry[0],
        new HoldRule[0], new RemovalThreshold[0], new[] { new AggressionPoint(1, int.MaxValue, int.MaxValue, .5), new AggressionPoint(8, int.MaxValue, int.MaxValue, 1) },
        new PlanHint[0], new DiscoverPreference[0], new RewindPreference[0], new EvaluatorWeights(1.1, .7, 2.2, 1.3, 1.4, 2.5, 0, 0, 0, 1, 0, 0));
    private static Game Position(string enemy, params string[] hand)
    {
        var g = Fixture(CardClass.DRUID, CardClass.DRUID); g.Turn = 13; g.Player1.UsedMana = 6; g.Player2.BaseMana = 8; g.Player1.Hero.Damage = 7;
        foreach (var id in hand) Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
        if (enemy != null) Board(g, false, enemy);
        return g;
    }
    private static int Silenced(Game g, params int[] targets)
    {
        var profile = InfiniteStatsTests.Elite(); var job = new TurnPlannerJob(View(g), profile, Control, 71, profile.Budget.PlanNodes, null); Run(job);
        return job.Result.Line.Count(a => a.Type == PlayerTaskType.PLAY_CARD && a.ChooseOne == 2 && g.IdEntityDic[a.Source].Card.Id == "EX1_166" && targets.Contains(a.Target));
    }
    private static double Silence(string id)
    {
        double Score(bool silenced) {
            var g = Fixture(); var m = Board(g, false, id); if (silenced) m.Silence();
            return new DeckPlanEvaluator(Control) { RecurringValue = true, DeathFixes = InfiniteStatsTests.Elite().Fixes }.Evaluate(View(g).Facts);
        }
        return Score(true) - Score(false);
    }

    public static void TestFreeingAnEvenAttackerIsNoGain() =>
        Check(Math.Abs(Silence("EX1_298")) < 1, "Ragnaros deals 8 a turn before and after a Silence: " + Silence("EX1_298"));
    public static void TestFreezingAnUnusedAttackIsNoGain()
    {
        double Score(string id, bool frozen) {
            var g = Fixture(); Board(g, false, id).IsFrozen = frozen;
            return new DeckPlanEvaluator(Control) { RecurringValue = true, DeathFixes = InfiniteStatsTests.Elite().Fixes }.Evaluate(View(g).Facts);
        }
        Check(Math.Abs(Score("EX1_298", true) - Score("EX1_298", false)) < 1e-9, "a frozen Ragnaros still deals his damage");
        Check(Score("CS2_182", true) > Score("CS2_182", false), "freezing an attacker still pays");
    }
    public static void TestAWorkingEffectIsStillSilenced()
    {
        Check(Silence("EX1_597") > 0, "an attacker with an end-of-turn effect loses the effect only");
    }
    public static void TestOwnNonAttackerIsFreed()
    {
        var g = Position(null, "EX1_166"); var own = Board(g, true, "EX1_045", true);
        Check(Silenced(g, own.Id) == 1, "Silence lets the bot's Ancient Watcher attack");
    }
}
