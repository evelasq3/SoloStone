using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static ReplyTests;

// With a charge minion in hand and the opponent on 1 health, the bot played Knife Juggler and
// another minion as a proven win. The knife had two targets and hit the wrong one.
public static class RandomLethalTests
{
    private static Game Position(bool enemyMinion, bool charge)
    {
        var g = Fixture(CardClass.WARLOCK, CardClass.WARLOCK); g.Player2.Hero.Damage = 29; g.Player1.BaseMana = 5;
        Board(g, true, "NEW1_019"); if (enemyMinion) Board(g, false, "CS2_182");
        foreach (var id in charge ? new[] { "CS2_231", "CS2_124" } : new[] { "CS2_231" }) {
            var c = Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone); c.Cost = 3;
        }
        return g;
    }
    // The position is the same every time; only the random numbers differ.
    private static LethalJob[] Search(Game g) => Enumerable.Range(1, 60).Select(seed => {
        var view = FairBotState.Create(g, g.Player1.PlayerId, seed, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true });
        var job = LethalSolver.Job(view, 4000); Run(job, 1); return job;
    }).ToArray();

    public static void TestALuckyHitIsNotAProvenWin()
    {
        var found = Search(Position(true, false)).Count(j => j.Result.Outcome == LethalOutcome.Found);
        Check(found == 0, "a 50% knife was called a proven win " + found + " of 60 times");
    }
    public static void TestTheCertainWinIsFoundInstead()
    {
        var g = Position(true, true); int charger = g.Player1.HandZone.Last().Id;
        var jobs = Search(g);
        Check(jobs.All(j => j.Result.Outcome == LethalOutcome.Found), "the charge minion always wins");
        int lucky = jobs.Count(j => j.Result.Line.All(a => a.Source != charger));
        Check(lucky == 0, "the win relied on the knife " + lucky + " of 60 times");
    }
    // A certain win stays certain with a knife that does not matter, also with the small budgets of the recheck and the lower tiers.
    public static void TestAShortBudgetConfirmsALongWin()
    {
        foreach (int ready in new[] { 2, 3, 5 }) for (int seed = 1; seed <= 6; seed++) {
            var g = Fixture(CardClass.WARLOCK, CardClass.WARLOCK); g.Player1.BaseMana = 3;
            Board(g, true, "NEW1_019").IsExhausted = true; for (int i = 0; i < ready; i++) Board(g, true, "CS2_231", true); Board(g, false, "CS2_182");
            g.Player2.Hero.Damage = g.Player2.Hero.BaseHealth - (ready + 2);
            Entity.FromCard(g.Player1, Cards.FromId("CS2_173"), zone: g.Player1.HandZone).Cost = 2;
            FairBotState view() => FairBotState.Create(g, g.Player1.PlayerId, seed, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true });
            Check(view().Facts.Opponent.EffectiveLife == ready + 2, "fixture premise: health " + view().Facts.Opponent.EffectiveLife);
            int charged = 0; var recheck = new LethalJob(view(), GoldenDecisionJob.LethalRecheckNodes, () => charged++, null, immediate: true); Run(recheck, 1);
            Check(recheck.Result.Outcome == LethalOutcome.Found, "recheck, actions " + (ready + 2));
            Check(recheck.Result.Line.Count == ready + 2, "fixture premise: every attack is needed: " + recheck.Result.Line.Count);
            Check(charged <= GoldenDecisionJob.LethalRecheckNodes, "the extra samples are not charged to the turn: " + charged);
            var half = LethalSolver.Job(view(), 100); Run(half, 1);
            Check(half.Result.Outcome == LethalOutcome.Found, "small search, actions " + (ready + 2));
        }
    }
    public static void TestARandomHitWithOneTargetStaysAWin()
    {
        Check(Search(Position(false, false)).All(j => j.Result.Outcome == LethalOutcome.Found), "the knife can only hit the hero");
    }
}
