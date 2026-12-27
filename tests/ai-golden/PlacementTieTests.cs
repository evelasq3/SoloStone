using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// Argent Squire went to the far left, away from the Dire Wolf Alpha that would have buffed it.
public static class PlacementTieTests
{
    private static Game Position(out Minion wolf, out IPlayable squire)
    {
        var g = Fixture(CardClass.WARLOCK, CardClass.PALADIN); g.Player1.BaseMana = 1; g.Player1.Hero.HeroPower.IsExhausted = true;
        Board(g, true, "EX1_319"); wolf = Board(g, true, "EX1_162"); Board(g, false, "CS2_117", true);
        squire = Entity.FromCard(g.Player1, Cards.FromId("EX1_008"), zone: g.Player1.HandZone); return g;
    }
    public static void TestExactTieTakesTheBetterPositionNow()
    {
        var g = Position(out _, out var squire); int id = squire.Id;
        TurnLine Line(int position, double before) => new TurnLine { Value = -80.98, ValueBeforeReply = before,
            Actions = { View(g).Actions.Single(a => a.Source == id && a.Position == position) } };
        var left = Line(0, 10); var beside = Line(2, 12.2);
        Check(TurnLine.Rank(new[] { left, beside }).First() == beside, "the position worth more before the reply");
        left.Value += .01;
        Check(TurnLine.Rank(new[] { left, beside }).First() == left, "a better score after the reply still decides");
    }
    public static void TestMinionLandsNextToAnAdjacentBuff()
    {
        var g = Position(out var wolf, out var squire);
        var profile = NpcCatalog.All[0];
        var job = new TurnPlannerJob(View(g), profile, DeckPlans.DragonWarrior, 71, profile.Budget.PlanNodes, null); Run(job);
        var play = job.Result.Line.SingleOrDefault(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == squire.Id);
        Check(play != null && play.Position == wolf.ZonePosition + 1, "Argent Squire right of Dire Wolf Alpha: " + string.Join(";", job.Result.Line));
    }
}
