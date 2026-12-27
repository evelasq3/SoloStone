using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// An attack goes after a random effect when it can react to the result, and before it when it improves the odds.
public static class RandomFirstTests
{
    private static Game Position(int mana)
    {
        var g = Fixture(CardClass.PALADIN, CardClass.PALADIN);
        g.Player1.BaseMana = mana; g.Player1.UsedMana = 0; g.Player2.BaseMana = mana - 1;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        return g;
    }
    private static Entity Hand(Game g, string id) => (Entity)Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
    private static BotAction[] Plan(Game g, int seed)
    {
        // The seed of the view decides the simulated rolls.
        var view = FairBotState.Create(g, 1, seed, DeckStyle.Tempo,
            new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });
        var job = TurnPlanner.Job(view, InfiniteStatsTests.Elite(), DeckPlans.DragonWarrior, 71); Run(job);
        Check(job.Result.Candidates.Any(c => c.Key.Equals(job.Result.Line[0])), "the first action must be a candidate");
        return job.Result.Line.ToArray();
    }
    // For every simulated roll, all these plays come before (or after) the first attack of this minion.
    private static void CheckOrder(Game g, bool rollFirst, int attacker, params int[] rolls)
    {
        foreach (int seed in new[] { 71, 72, 73, 74, 75, 76 }) {
            var line = Plan(g, seed).ToList(); string text = "seed " + seed + ": " + string.Join(";", line);
            int last = line.FindLastIndex(a => !TurnLine.IsAttack(a) && rolls.Contains(a.Source)), attack = line.FindIndex(a => TurnLine.IsAttack(a) && a.Source == attacker);
            Check(rolls.All(r => line.Any(a => a.Source == r)), "fixture premise: every roll is played: " + text);
            // An attacker the simulated roll left without a target waits for the replan, so the line does not end the turn.
            bool waits = attack < 0 && line.Last().Type.ToString() != "END_TURN";
            Check(rollFirst ? waits || attack >= 0 && last < attack : attack >= 0 && attack < last, (rollFirst ? "roll first: " : "attack first: ") + text);
        }
    }
    // The Squire traded into a 3/1 before Knife Juggler's knife could kill it.
    public static void TestKnifeIsThrownBeforeTheTrade()
    {
        var g = Position(3);
        var squire = Board(g, true, "EX1_008", true); squire.HasDivineShield = false; Board(g, false, "NEW1_020").Damage = 1;
        Hand(g, "NEW1_019"); var worgen = Hand(g, "EX1_010");
        CheckOrder(g, true, squire.Id, worgen.Id);
    }
    // The same rule for a Battlecry, with no trigger on the board.
    public static void TestRandomBattlecryIsPlayedBeforeTheTrade()
    {
        var g = Position(3);
        var wisp = Board(g, true, "CS2_231", true); Board(g, false, "NEW1_020").Damage = 1;
        var flame = Hand(g, "AT_094");
        CheckOrder(g, true, wisp.Id, flame.Id);
    }
    // The Worgen died into a 3/3 before two knives and a buffed Juggler that could kill it alone.
    public static void TestKnivesAreThrownBeforeTheWorgenTrade()
    {
        var g = Position(4);
        var juggler = Board(g, true, "NEW1_019", true); juggler.AttackDamage = 1; var worgen = Board(g, true, "EX1_010", true); worgen.HasStealth = true;
        Board(g, false, "EX1_382"); g.Player2.Hero.Damage = 6;
        var wolf = Hand(g, "CS2_124"); var sergeant = Hand(g, "CS2_188");
        CheckOrder(g, true, worgen.Id, wolf.Id, sergeant.Id);
    }
    // The opposite case: killing the small minion first leaves the random removal only the big one.
    public static void TestTradeThatNarrowsTheRollStaysFirst()
    {
        var g = Fixture(CardClass.HUNTER, CardClass.PALADIN);
        g.Player1.BaseMana = 3; g.Player2.BaseMana = 3; g.Player1.Hero.HeroPower.IsExhausted = true;
        var raptor = Board(g, true, "CS2_172", true); Board(g, false, "CS2_231"); Board(g, false, "CS2_186");
        var shot = Hand(g, "EX1_617");
        CheckOrder(g, false, raptor.Id, shot.Id);
    }
    // A Discover played before the attacks opens a choice, and the attacks behind it would be lost.
    public static void TestAPlayThatOpensAChoiceStaysBehindTheAttacks()
    {
        var g = Fixture(CardClass.MAGE, CardClass.PALADIN); var wisp = Board(g, true, "CS2_231", true); Board(g, false, "CS2_182");
        var missiles = Hand(g, "EX1_277"); var discover = Hand(g, "UNG_941"); var root = View(g); int hero = g.Player2.Hero.Id;
        var attack = root.Actions.First(a => a.Source == wisp.Id && a.Target == hero); var state = root.Apply(attack);
        var roll = state.Actions.First(a => a.Source == missiles.Id); state = state.Apply(roll);
        var play = state.Actions.First(a => a.Source == discover.Id); Check(state.Apply(play).HasPendingChoice, "fixture premise: a choice opens");
        var line = new[] { attack, roll, play }; Check(RollOrder.Applies(root.Facts, line), "fixture premise: the order is compared");
        var order = new RollOrder(root, line, s => s.Facts.Opponent.EffectiveLife); while (order.Step()) {}
        Check(ReferenceEquals(order.Line, line), "the order changed to " + string.Join(";", order.Line));
    }
    // Nothing random: the searched order stays, and no attack is chosen again.
    public static void TestLineWithoutARollKeepsItsOrder()
    {
        var g = Position(3); var wisp = Board(g, true, "CS2_231", true); Board(g, false, "NEW1_020").Damage = 1; Hand(g, "CS2_120");
        var view = View(g); var trade = view.Actions.Single(a => a.Source == wisp.Id && a.Target != view.Facts.Opponent.Hero.EntityId);
        var play = view.Apply(trade).Actions.First(a => a.Type == PlayerTaskType.PLAY_CARD);
        var line = new[] { trade, play }; var evaluator = new DeckPlanEvaluator(DeckPlans.DragonWarrior);
        Check(RollOrder.Applies(view.Facts, line), "fixture premise: attack before a play");
        var order = new RollOrder(view, line, s => s.Evaluate(evaluator)); while (order.Step()) {}
        Check(ReferenceEquals(order.Line, line), "order changed without a roll: " + string.Join(";", order.Line));
    }
    // The order that looks better at once is not played when the opponent's replies then win more often.
    public static void TestAnOrderThatDiesMoreOftenIsRejected()
    {
        var g = Position(3); var wisp = Board(g, true, "CS2_231", true); Board(g, false, "NEW1_020").Damage = 1; var flame = Hand(g, "AT_094");
        var view = View(g); var trade = view.Actions.Single(a => a.Source == wisp.Id && a.Target != view.Facts.Opponent.Hero.EntityId);
        var play = view.Apply(trade).Actions.First(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == flame.Id);
        var line = new[] { trade, play }; var evaluator = new DeckPlanEvaluator(DeckPlans.DragonWarrior);
        // later: what the replies leave of the new order; null cannot be scored. budget: how many ends can be scored.
        RollOrder Order(double? later, bool risky, int budget = 99)
        {
            System.Collections.Generic.IEnumerable<bool> Score(TurnLine l)
            {
                if (later == null || budget-- <= 0) { yield return false; yield break; }
                l.Survival = TurnLine.IsAttack(l.Actions[0]) ? .7 : later; yield return true;
            }
            var order = new RollOrder(view, line, s => s.Evaluate(evaluator), Score, risky); while (order.Step()) {} return order;
        }
        Check(!ReferenceEquals(Order(.7, true).Line, line) && Order(.7, true).Survival == .7, "as safe: the play goes first");
        Check(!ReferenceEquals(Order(.9, true).Line, line), "safer: the play goes first");
        Check(ReferenceEquals(Order(.6, true).Line, line), "less safe: the searched order stays");
        Check(ReferenceEquals(Order(null, true).Line, line), "no budget to compare a turn that can lose: the searched order stays");
        Check(ReferenceEquals(Order(null, false).Line, line), "nothing compared: the searched order stays");
        Check(!ReferenceEquals(Order(1, false, 1).Line, line), "one roll compared, and safe: the play goes first");
        Check(ReferenceEquals(Order(1, true, 1).Line, line), "a turn that can lose needs every roll");
        Check(ReferenceEquals(Order(.6, false, 1).Line, line), "it dies on the only roll scored: the searched order stays");
        Check(ReferenceEquals(Order(.6, false, 3).Line, line), "less safe on the rolls compared: the searched order stays");
        Check(!ReferenceEquals(Order(1, true, 4).Line, line), "a safe order needs no score of the old one");
    }
    // A clock cut during the comparison keeps the searched line and does not call the search interrupted.
    public static void TestCutDuringTheComparisonKeepsTheVerdict()
    {
        var g = Position(3);
        Board(g, true, "EX1_008", true).HasDivineShield = false; Board(g, false, "NEW1_020").Damage = 1;
        Hand(g, "NEW1_019"); Hand(g, "EX1_010");
        var job = TurnPlanner.Job(View(g), InfiniteStatsTests.Elite(), DeckPlans.DragonWarrior, 71);
        while (!job.Settled) job.StepNode();
        Check(!job.IsDone, "fixture premise: the comparison runs"); job.StepNode();
        var result = job.StopSearch();
        Check(job.IsDone && !result.Interrupted && View(g).Actions.Contains(result.Line[0]), "verdict lost by the cut");
    }
}
