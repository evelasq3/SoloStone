using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.CardSets.Client.Adventures.SharedAdventure;
using SabberStoneCore.Config;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

public static class HighHealthBossTests
{
    private static readonly DeckPlan Midrange = new DeckPlan("vesh-test", "vesh-test",
        null, null, null, null, null, null, null, null, null,
        new EvaluatorWeights(.9, 1, 2.4, 1.2, 1.6, 2, 0, 0, 0, 1.5, 0, 0));

    public static void TestLifeUtilityAtBossHealth()
    {
        const double lowLife = .73;
        var scales = new Dictionary<string, double> { ["lowLife"] = lowLife };
        var method = typeof(DeckPlanEvaluator).GetMethod("LifeUtility", BindingFlags.Instance | BindingFlags.NonPublic);
        var utility = (Func<long, int, bool, double>)method.CreateDelegate(typeof(Func<long, int, bool, double>),
            new DeckPlanEvaluator(Midrange, new BrainOptions(scales)));
        var sqrtUtility = (Func<long, int, bool, double>)method.CreateDelegate(typeof(Func<long, int, bool, double>),
            new DeckPlanEvaluator(Midrange, new BrainOptions(scales, sqrtLife: true)));

        foreach (bool own in new[] { true, false }) {
            for (int life = 0; life <= 300; life++) {
                double value = utility(life, 1, own);
                if (life > 0) Check(value > utility(life - 1, 1, own), $"LifeUtility must increase at {life} HP");
                if (life <= 30) {
                    // With no aggression overrides, LifeUtility is the original curve minus its value at zero.
                    double expected = life - Math.Max(0, 12 - life) * (2 * lowLife) - (-12 * (2 * lowLife));
                    Check(BitConverter.DoubleToInt64Bits(value) == BitConverter.DoubleToInt64Bits(expected),
                        $"LifeUtility changed at {life} HP");
                }
                Check(BitConverter.DoubleToInt64Bits(sqrtUtility(life, 1, own))
                    == BitConverter.DoubleToInt64Bits(2 * Math.Sqrt(15.0 * life)), $"SqrtLife changed at {life} HP");
            }
            double normalLoss = utility(30, 1, own) - utility(27, 1, own);
            double bossLoss = utility(300, 1, own) - utility(297, 1, own);
            Check(bossLoss < .11 * normalLoss, $"3 HP cost {bossLoss} at 300 and {normalLoss} at 30");
        }
    }

    public static void TestAggressionAcrossEffectiveLifeBreakpoints()
    {
        const int any = int.MaxValue;
        var curve = new[] {
            new AggressionPoint(1, any, any, 1),
            new AggressionPoint(5, any, any, 1.5),
            new AggressionPoint(5, 30, any, .5),
            new AggressionPoint(5, any, 31, 2),
            new AggressionPoint(5, any, 29, 3),
        };
        var plan = new DeckPlan("life-test", "life-test", null, null, null, null, null, curve,
            null, null, null, new EvaluatorWeights(1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        var evaluator = new DeckPlanEvaluator(plan);
        var game = Fixture();
        game.Turn = 5;
        double Value(bool own, int life, int armor)
        {
            var hero = (own ? game.Player1 : game.Player2).Hero;
            hero.BaseHealth = life > 40 ? 300 : 40;
            hero.Damage = hero.BaseHealth - life;
            hero.Armor = armor;
            var view = View(game);
            Check((own ? view.Facts.Own : view.Facts.Opponent).EffectiveLife == life + armor, "effective life fixture");
            return (own ? 1 : -1) * evaluator.Evaluate(view.Facts);
        }
        double bend = 30 * Math.Log(31.0 / 30);
        foreach (bool own in new[] { true, false })
        {
            double at29 = Value(own, 29, 0), at30 = Value(own, 30, 0), at31 = Value(own, 31, 0);
            Check(Math.Abs(at30 - at29 - 2) < 1e-9, "HP 30 uses its own survival or enemy aggression band");
            Check(Math.Abs(at31 - at30 - bend * (own ? 1 : 2)) < 1e-9, "HP 31 joins the high-health curve");
            Check(Math.Abs(at29 - Value(own, 28, 0) - (own ? 2 : 3)) < 1e-9, "HP 29 uses its own survival or enemy aggression band");
            foreach (int total in new[] { 29, 30, 31, 40, 300 }) {
                Check(Math.Abs(Value(own, total, 0) - Value(own, total - 4, 4)) < 1e-9,
                    "Armor and health must have equal value at " + total);
            }
            Check(Value(own, 40, 0) > at31 && Value(own, 300, 0) > Value(own, 40, 0), "life value stays monotonic");
            game.Turn = 4;
            Check(Math.Abs(Value(own, 30, 0) - Value(own, 29, 0) - 1) < 1e-9, "aggression overrides start at turn five");
            game.Turn = 5;
        }
    }

    public static void TestVeshPlaysMurlocIntoTrade()
    {
        // This trade clears a small threat. Charging 3 full HP for it made passing score higher.
        var bluegill = Cards.FromId("CS2_173");
        var corsair = Cards.FromId("NEW1_025");
        var game = new Game(new GameConfig {
            Player1HeroCard = Cards.FromId("ULDA_Reno"), Player1HeroPower = Cards.FromId("ULDA_Reno_HP1"),
            Player2HeroCard = Cards.FromId("ULDA_BOSS_39h"), Player2HeroPower = Cards.FromId("ULDA_BOSS_39p1"),
            Player2StartingHealth = 300, PreOpeningSetup = g => AdventureHeroPowers.Activate(g.Player2),
            Player1Deck = Enumerable.Repeat(corsair, 12).ToList(), Player2Deck = Enumerable.Repeat(bluegill, 12).ToList(),
            StartPlayer = 1, ForceFirstPlayer = true, SkipMulligan = true, Shuffle = false, History = true, RandomSeed = 7,
        });
        game.StartGame();
        Check(game.Process(PlayCardTask.Any(game.Player1, game.Player1.HandZone.First())), "Reno plays Bloodsail Corsair");
        Check(game.Process(EndTurnTask.Any(game.Player1)), "Vesh's turn starts");
        var boss = game.Player2;
        boss.BaseMana = 2;
        Check(boss.Hero.Health == 300 && boss.Hero.IsImmune, "Vesh starts at 300 HP with Made of Murlocs active");

        const int seed = 71;
        var profile = NpcCatalog.All[0];
        var pilot = new GoldenPilot(profile, Midrange);
        var view = pilot.Options.FairViewFactory(game, boss.PlayerId, seed, DeckStyle.Tempo);
        var job = TurnPlanner.Job(view, profile, Midrange, seed);
        Run(job);
        var play = job.Result.Line.FirstOrDefault();
        Check(play?.Type == PlayerTaskType.PLAY_CARD && game.IdEntityDic[play.Source].Card.Id == bluegill.Id,
            "Vesh should play Bluegill Warrior: " + string.Join("; ", job.Result.Line));
        var trade = job.Result.Line.Skip(1).FirstOrDefault();
        Check(trade?.Type == PlayerTaskType.MINION_ATTACK && trade.Target == game.Player1.BoardZone.Single().Id,
            "Vesh should trade Bluegill Warrior into Bloodsail Corsair: " + string.Join("; ", job.Result.Line));
        Check(game.Process(play.Resolve(boss.Options())) && game.Process(trade.Resolve(boss.Options())), "Play and trade resolve");
        Check(boss.Hero.Health == 297 && boss.Hero.IsImmune && boss.BoardZone.Count == 0 && game.Player1.BoardZone.Count == 0,
            "The trade kills both minions and Vesh loses 3 HP through Immune");
    }
}
