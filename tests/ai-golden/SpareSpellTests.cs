using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static ReplyTests;

// A spell that adds nothing to the chosen turn stays in hand.
public static class SpareSpellTests
{
    private static Game Position(CardClass own, CardClass enemy, int ownDeck, int enemyDeck)
    {
        var g = Fixture(own, enemy);
        while (g.Player1.DeckZone.Count > ownDeck) g.Player1.DeckZone.Remove(g.Player1.DeckZone.First());
        while (g.Player2.DeckZone.Count > enemyDeck) g.Player2.DeckZone.Remove(g.Player2.DeckZone.First());
        g.Player1.BaseMana = g.Player2.BaseMana = 10; g.Player1.UsedMana = 0;
        return g;
    }
    private static Entity Hand(Game g, string id) => (Entity)Entity.FromCard(g.Player1, Cards.FromId(id), zone: g.Player1.HandZone);
    private static Minion Minion(Game g, bool own, string id, int attack, int health, bool ready = true)
    {
        var m = Board(g, own, id, ready); m.AttackDamage = attack; if (m.Health > health) m.Damage = m.Health - health; return m;
    }
    // Runs the pass on this line, scored by replies like a finalist, and returns the sources it still plays.
    private static int[] Trim(Game g, params Func<FairBotState, BotAction>[] steps)
    {
        var root = View(g); var evaluator = new DeckPlanEvaluator(DeckPlans.DragonWarrior); var state = root; var line = new TurnLine();
        foreach (var step in steps) { var action = step(state); line.Actions.Add(action); state = state.Apply(action); }
        line.State = state;
        void Score(TurnLine l)
        {
            l.Value = l.State.Evaluate(evaluator); var job = ReplyModel.Job(l.State, NpcCatalog.All[0], 71, evaluator); Run(job);
            Check(!job.Survival.HasValue, "fixture premise: the reply does not kill"); l.Value = job.Value;
        }
        System.Collections.Generic.IEnumerable<bool> Steps(TurnLine l) { Score(l); yield return true; }
        Score(line);
        Check(SpareSpells.Applies(root.Facts, line.Actions), "fixture premise: a card is played");
        var pass = new SpareSpells(root, line, s => s.Evaluate(evaluator), Steps); while (pass.Step()) {}
        return pass.Line.Actions.Select(a => a.Source).ToArray();
    }
    // The passes after this one judge the turn that is played, not the one it replaced: WinningDraws weighs a draw against its survival.
    public static void TestThePlannerKeepsTheSurvivalOfTheShorterLine()
    {
        var g = Position(CardClass.DRUID, CardClass.MAGE, 10, 8); var war = Minion(g, true, "EX1_178", 5, 10); Minion(g, false, "CS2_182", 4, 5);
        var starfall = Hand(g, "NEW1_007"); var root = View(g); var evaluator = new DeckPlanEvaluator(DeckPlans.DragonWarrior);
        var cast = root.Actions.First(a => a.Source == starfall.Id && a.Target == war.Id); var state = root.Apply(cast);
        var end = state.Actions.First(a => a.Type == SabberStoneCore.Tasks.PlayerTasks.PlayerTaskType.END_TURN);
        var line = new TurnLine { State = state, EndTurnAction = end, Survival = .3 }; line.Actions.Add(cast);
        System.Collections.Generic.IEnumerable<bool> Score(TurnLine l) { l.Survival = .9; yield return true; }
        var profile = NpcCatalog.All[0]; var job = new TurnPlannerJob(root, profile, DeckPlans.DragonWarrior, 71, profile.Budget.PlanNodes, null);
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        System.Reflection.FieldInfo Field(string name) => typeof(TurnPlannerJob).GetField(name, hidden);
        job.Result.Line = new[] { cast, end }; job.Result.Candidates = new System.Collections.Generic.KeyValuePair<BotAction, double>[0];
        Field("verdict").SetValue(job, line); Field("spare").SetValue(job, new SpareSpells(root, line, s => s.Evaluate(evaluator), Score));
        var step = typeof(TurnPlannerJob).GetMethod("StepSpare", hidden);
        while (Field("spare").GetValue(job) != null) step.Invoke(job, null);
        Check(job.Result.Line.Single().Equals(end), "fixture premise: the spell is dropped");
        Check(((TurnLine)Field("verdict").GetValue(job)).Survival == .9, "the survival of the replaced line is still used");
    }
    private static Func<FairBotState, BotAction> Act(IEntity source, IEntity target = null) =>
        s => s.Actions.First(a => a.Source == source.Id && (target == null || a.Target == target.Id));

    // Conceal on an empty board, then Leeroy Jenkins.
    public static void TestDropsASpellThatChangesNothing()
    {
        var g = Position(CardClass.ROGUE, CardClass.PALADIN, 12, 15);
        var leeroy = Hand(g, "EX1_116"); var conceal = Hand(g, "EX1_128"); var enemy = Minion(g, false, "CS2_182", 4, 5);
        Check(Trim(g, Act(conceal), Act(leeroy), Act(leeroy, enemy)).SequenceEqual(new[] { leeroy.Id, leeroy.Id }), "Conceal on an empty board");
        // Cards right of the spell only move up in hand.
        g = Position(CardClass.ROGUE, CardClass.PALADIN, 12, 15); conceal = Hand(g, "EX1_128"); Hand(g, "EX1_144"); var sap = Hand(g, "EX1_581"); enemy = Minion(g, false, "CS2_182", 4, 5);
        Check(Trim(g, Act(conceal), Act(sap, enemy)).SequenceEqual(new[] { sap.Id }), "Conceal left of another card");
    }
    public static void TestKeepsASpellThatHelpsALaterStep()
    {
        var g = Position(CardClass.ROGUE, CardClass.PALADIN, 12, 15);
        var conceal = Hand(g, "EX1_128"); var combo = Hand(g, "EX1_124"); var enemy = Minion(g, false, "CS2_182", 4, 4);
        Check(Trim(g, Act(conceal), Act(combo, enemy)).Contains(conceal.Id), "Conceal turns on the Combo that kills the Yeti");
        g = Position(CardClass.ROGUE, CardClass.PALADIN, 12, 15); Board(g, true, "EX1_095"); conceal = Hand(g, "EX1_128");
        Check(Trim(g, Act(conceal)).Contains(conceal.Id), "Conceal draws a card");
    }
    // The deck keeps its size, but every card in it is another one.
    public static void TestKeepsASpellThatReplacesTheDeck()
    {
        var g = Position(CardClass.WARRIOR, CardClass.MAGE, 12, 15); var explore = Hand(g, "UNG_922");
        Check(!DeckPlanEvaluator.ChangesNothing(View(g), View(g).Actions.First(a => a.Source == explore.Id)), "Explore Un'Goro changes the deck");
    }
    // Conceal is left out first. The line without it must be scored again, with Conceal in hand, before Sap is compared.
    public static void TestALineIsScoredAgainAfterASpellIsLeftOut()
    {
        var g = Position(CardClass.ROGUE, CardClass.PALADIN, 12, 15); var sap = Hand(g, "EX1_581"); var conceal = Hand(g, "EX1_128"); var enemy = Minion(g, false, "CS2_182", 4, 5);
        var root = View(g); var line = new TurnLine(); var state = root;
        foreach (var step in new[] { Act(sap, enemy), Act(conceal) }) { var action = step(state); line.Actions.Add(action); state = state.Apply(action); }
        line.State = state;
        double Value(FairBotState s) => s.Facts.Own.Hand.Count + (s.Facts.Opponent.Board.Count == 0 ? 1.5 : 0);
        System.Collections.Generic.IEnumerable<bool> Score(TurnLine l) { l.Value = Value(l.State); yield return true; }
        line.Value = Value(state);
        // At first sight every spell looks better in hand; the score decides.
        var pass = new SpareSpells(root, line, s => s.Facts.Own.Hand.Count, Score); while (pass.Step()) {}
        Check(pass.Line.Actions.Select(a => a.Source).SequenceEqual(new[] { sap.Id }), "Sap stays, Conceal goes: " + string.Join(";", pass.Line.Actions));
    }
    // The Quest stays in play under the id it had in hand.
    public static void TestKeepsAQuest()
    {
        var g = Position(CardClass.DEMONHUNTER, CardClass.MAGE, 12, 15); var quest = Hand(g, "TLC_631");
        Check(Trim(g, Act(quest)).Contains(quest.Id), "the started Quest");
    }
    // The end of the turn looks the same with and without a Sigil, so it was left out as useless.
    public static void TestKeepsASpellThatWaitsForTheNextTurn()
    {
        foreach (string id in new[] { "CATA_528", "DINO_405" }) {
            var g = Position(CardClass.DEMONHUNTER, CardClass.MAGE, 12, 15); var waiting = Hand(g, id);
            Check(Trim(g, Act(waiting)).Contains(waiting.Id), id + " takes effect later");
        }
    }
    // A spell without an effect can still draw out Counterspell before the spell that matters.
    public static void TestKeepsBaitForASecret()
    {
        foreach (bool secret in new[] { false, true }) {
            var g = Position(CardClass.ROGUE, CardClass.MAGE, 12, 15); var enemy = Minion(g, false, "CS2_182", 4, 5);
            if (secret) Entity.FromCard(g.Player2, Cards.FromId("EX1_287"), zone: g.Player2.SecretZone);
            var conceal = Hand(g, "EX1_128"); var kill = Hand(g, "CS2_076");
            Check(Trim(g, Act(conceal), Act(kill, enemy)).Contains(conceal.Id) == secret, "secret=" + secret);
        }
    }
    // Starfall hit the bot's own Ancient of War.
    public static void TestDropsASpellThatOnlyHurtsItsOwner()
    {
        foreach (bool own in new[] { false, true }) {
            var g = Position(CardClass.DRUID, CardClass.MAGE, 10, 8);
            var war = Minion(g, true, "EX1_178", 5, 10); var enemy = Minion(g, false, "CS2_182", 4, 5);
            var starfall = Hand(g, "NEW1_007");
            Func<FairBotState, BotAction> cast = s => s.Actions.First(a => a.Source == starfall.Id && a.Target == (own ? war : enemy).Id);
            Check(Trim(g, cast).Contains(starfall.Id) != own, own ? "Starfall on its own Ancient" : "Starfall that kills a Yeti");
        }
    }
}
