using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static ReplyTests;

// Regression tests for Wild AI bugfixes salvaged without playbook dependencies:
// - Time Out! (TRL_302e) hero immunity in FairPlayer, PublicFaceDamage, PublicIncomingDamage, and GoldenPublicKey
// - Carnivorous Cube (LOOT_161e) double-copy valuation in DeathValue, measured Death, and board Held
// - ReplyModel ForReplyEndTurn SimulationFailureException fault handling
// - TurnLine.AttacksKey safe dictionary lookup
public static class WildAiSalvageTests
{
    private const int MasterCap = 7000;

    private static readonly IReadOnlyList<MatchupClasses> DefaultMatchups = Array.AsReadOnly(new[] {
        new MatchupClasses(Matchup.Aggro, CardClass.HUNTER, (CardClass)14, CardClass.SHAMAN),
        new MatchupClasses(Matchup.Midrange, CardClass.WARRIOR, CardClass.PALADIN, CardClass.ROGUE, CardClass.DEATHKNIGHT),
        new MatchupClasses(Matchup.Control, CardClass.MAGE, CardClass.PRIEST, CardClass.WARLOCK, CardClass.DRUID)
    });

    private static readonly string[] FillerPool = {
        "CS2_182", "CS2_120", "CS2_119", "CS2_231", "CS2_121", "CS2_200",
        "CS2_172", "CS2_141", "CS2_147", "CS2_131", "CS2_179", "CS2_186",
        "CS2_187", "CS2_189", "CS2_196", "CS2_197", "CS2_201", "CS2_213",
        "CS2_222", "CS2_226", "EX1_015", "EX1_019", "EX1_025", "EX1_028",
        "EX1_046", "EX1_048", "EX1_066", "EX1_082", "EX1_085", "EX1_093"
    };

    private static DeckPlan PlainPlan(string id, bool isControl = false, bool isCombo = false)
    {
        const int Any = int.MaxValue;
        EvaluatorWeights weights;
        AggressionPoint[] aggression;
        if (isControl)
        {
            weights = new EvaluatorWeights(1.1, .7, 2.2, 1.3, 1.4, 2.5, 0, 0, 0, 1, 0, 0);
            aggression = new[] {
                new AggressionPoint(1, Any, Any, .5),
                new AggressionPoint(8, Any, Any, 1.0),
                new AggressionPoint(1, Any, 10, 1.3),
                new AggressionPoint(1, 12, Any, .3),
                new AggressionPoint(1, 12, 6, 1.6)
            };
        }
        else if (isCombo)
        {
            weights = new EvaluatorWeights(1.0, .8, 2.2, 1.2, 1.8, 1.5, 0, 0, 0, 1, 0, 0);
            aggression = new[] {
                new AggressionPoint(1, Any, Any, .6),
                new AggressionPoint(1, Any, 12, 1.6),
                new AggressionPoint(1, 10, Any, .4),
                new AggressionPoint(1, 10, 8, 1.8)
            };
        }
        else
        {
            weights = new EvaluatorWeights(.9, 1.0, 2.4, 1.2, 1.6, 2, 0, 0, 0, 1.5, 0, 0);
            aggression = new[] {
                new AggressionPoint(1, Any, Any, .8),
                new AggressionPoint(7, Any, Any, 1.2),
                new AggressionPoint(1, Any, 12, 1.5),
                new AggressionPoint(1, 10, Any, .5),
                new AggressionPoint(1, 10, 8, 1.8)
            };
        }
        return new DeckPlan(id, id, DefaultMatchups, Array.Empty<MulliganRule>(),
            Array.Empty<CardRoleEntry>(), Array.Empty<HoldRule>(), Array.Empty<RemovalThreshold>(),
            aggression, Array.Empty<PlanHint>(), Array.Empty<DiscoverPreference>(), Array.Empty<RewindPreference>(),
            weights);
    }

    private static List<Card> PadDeck(IEnumerable<string> keepInDeck, int total = 30)
    {
        var list = new List<Card>();
        var reserved = new HashSet<string>(keepInDeck ?? Array.Empty<string>(), StringComparer.Ordinal);
        int idx = 0;
        while (list.Count < 6)
        {
            string f = FillerPool[idx++ % FillerPool.Length];
            if (!reserved.Contains(f)) list.Add(Cards.FromId(f));
        }
        if (keepInDeck != null)
            foreach (var id in keepInDeck) list.Add(Cards.FromId(id));
        while (list.Count < total) list.Add(Cards.FromId(FillerPool[idx++ % FillerPool.Length]));
        return list;
    }

    private static Game MakeWildGame(CardClass ownClass, CardClass enemyClass,
        IEnumerable<string> keepInOwnDeck = null, int mana = 10, int turn = 9,
        int ownLife = 30, int enemyLife = 30, bool exhaustHeroPower = false, int seed = 77)
    {
        var g = new Game(new GameConfig {
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = ownClass,
            Player2HeroClass = enemyClass,
            Player1Deck = PadDeck(keepInOwnDeck),
            Player2Deck = PadDeck(null),
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            History = true,
            Logging = false,
            RandomSeed = seed
        });
        g.StartGame();
        foreach (var p in new[] { g.Player1, g.Player2 })
            foreach (var c in p.HandZone.ToArray()) { p.HandZone.Remove(c); p.SetasideZone.Add(c); }
        g.Turn = turn;
        g.Player1.BaseMana = mana;
        g.Player1.UsedMana = 0;
        g.Player2.BaseMana = Math.Min(10, Math.Max(1, turn));
        g.Player2.UsedMana = 0;
        g.Player1.Hero.Damage = Math.Max(0, 30 - ownLife);
        g.Player2.Hero.Damage = Math.Max(0, 30 - enemyLife);
        if (exhaustHeroPower && g.Player1.Hero.HeroPower != null)
            g.Player1.Hero.HeroPower.IsExhausted = true;
        return g;
    }

    private static IPlayable AddHand(Game g, bool own, string cardId)
    {
        var p = own ? g.Player1 : g.Player2;
        return Entity.FromCard(p, Cards.FromId(cardId), zone: p.HandZone);
    }

    private static Minion AddBoard(Game g, bool own, string cardId, bool ready = true)
    {
        var p = own ? g.Player1 : g.Player2;
        var m = (Minion)Entity.FromCard(p, Cards.FromId(cardId), zone: p.BoardZone);
        m[GameTag.EXHAUSTED] = ready ? 0 : 1;
        m[GameTag.NUM_TURNS_IN_PLAY] = ready ? 1 : 0;
        m.IsExhausted = !ready;
        g.SummonedMinions.Clear();
        return m;
    }

    private static NpcProfile MasterProfile(AiFixes fixes = null)
    {
        var baseProf = NpcCatalog.All[0];
        var masterBudget = new Budget(28000, MasterCap, 500, 8, 3, 160, 16, false, 45, 55, null);
        return baseProf.WithBudget(masterBudget).WithFixes(fixes ?? new AiFixes());
    }

    private static FairBotState ProdView(Game g) => FairBotState.Create(g, 1, 71, DeckStyle.Tempo,
        new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true, ShowPublicCaptures = true, ShowOwnCarriedCards = true });

    private static PlannedTurn PlanMaster(Game g, DeckPlan plan, int seed = 71, IEnumerable<string> oppPlayed = null, AiFixes fixes = null)
    {
        var job = TurnPlanner.Job(ProdView(g), MasterProfile(fixes), plan, seed, MasterCap, oppPlayed);
        Run(job);
        return job.Result;
    }

    private static bool LinePlaysCard(Game g, IReadOnlyList<BotAction> line, string cardId)
    {
        foreach (var a in line)
            if (a.Type == PlayerTaskType.PLAY_CARD && g.IdEntityDic.TryGetValue(a.Source, out var e) && e.Card.Id == cardId)
                return true;
        return false;
    }

    private static Game FairGame(FairBotState state) =>
        (Game)typeof(FairBotState).GetField("game", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(state);

    // 1. Time Out! (TRL_302e) immunity must zero PublicFaceDamage/PublicIncomingDamage, distinguish GoldenPublicKey,
    // persist across opponent's turn, expire on caster's next turn, and make TurnPlanner play TRL_302 to survive lethal boards.
    public static void TestTimeOutImmunitySurvivesLethalBoard()
    {
        var plan = PlainPlan("salvage-timeout-survival", isCombo: true);
        var g = MakeWildGame(CardClass.PALADIN, CardClass.PRIEST,
            keepInOwnDeck: new[] { "CORE_EX1_619", "TRL_300", "GDB_142", "CS2_231" },
            mana: 6, turn: 12, ownLife: 6, enemyLife: 15, exhaustHeroPower: false, seed: 117);
        AddBoard(g, false, "CS2_200", ready: true); // 6/7 lethal attacker
        AddBoard(g, false, "SW_448", ready: true);  // 5/6 lethal attacker
        var timeOut = AddHand(g, true, "TRL_302");
        AddHand(g, true, "EX1_365");
        AddHand(g, true, "AV_343");
        AddHand(g, false, "CS2_182");

        var root = ProdView(g);
        var playTimeOut = root.Actions.Single(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == timeOut.Id);
        var after = root.Apply(playTimeOut);
        var eval = DeckPlanEvaluator.ForProfile(plan, MasterProfile());
        Check(after.Facts.Own.Hero.Immune && after.Facts.Own.HeroImmuneUntilNextTurn,
            "TRL_302 must set Hero.Immune and HeroImmuneUntilNextTurn");
        Check(DeckPlanEvaluator.PublicFaceDamage(after.Facts.Own, after.Facts.Opponent, after.Facts.CurrentPlayerId) == 0,
            "PublicFaceDamage must be 0 while HeroImmuneUntilNextTurn is active");
        Check(eval.PublicIncomingDamage(after.Facts) == 0,
            "PublicIncomingDamage must be 0 while HeroImmuneUntilNextTurn is active");
        Check(DeckPlanEvaluator.PublicBoardSurvives(after.Facts),
            "PublicBoardSurvives must be true while HeroImmuneUntilNextTurn is active");

        // Compare otherwise-identical immune states differing ONLY in HeroImmuneUntilNextTurn (TRL_302e).
        var gTimeOutEnch = g.CloneExact();
        Check(gTimeOutEnch.Process(PlayCardTask.Spell(gTimeOutEnch.Player1, gTimeOutEnch.Player1.HandZone.Single(c => c.Card.Id == "TRL_302"))),
            "fixture: cast TRL_302 on clone");
        var gNoEnch = gTimeOutEnch.CloneExact();
        gNoEnch.Player1.Hero.AppliedEnchantments.RemoveAll(e => e.Card.Id == "TRL_302e");
        gNoEnch.Player1.Hero[GameTag.IMMUNE] = 1;
        var vWithEnch = ProdView(gTimeOutEnch);
        var vNoEnch = ProdView(gNoEnch);
        Check(vWithEnch.Facts.Own.Hero.Immune && vNoEnch.Facts.Own.Hero.Immune
            && vWithEnch.Facts.Own.HeroImmuneUntilNextTurn && !vNoEnch.Facts.Own.HeroImmuneUntilNextTurn,
            "fixture: clones must share Hero.Immune=true while differing only in HeroImmuneUntilNextTurn");
        Check(GoldenPublicKey.For(vNoEnch, includeEffects: false) != GoldenPublicKey.For(vWithEnch, includeEffects: false),
            "GoldenPublicKey must distinguish HeroImmuneUntilNextTurn when Hero.Immune, mana, hand, and board are identical");

        // Immunity persists through opponent's turn and clears on caster's next turn.
        Check(gTimeOutEnch.Process(EndTurnTask.Any(gTimeOutEnch.Player1)), "fixture: end P1 turn after TRL_302");
        var onOppTurn = ProdView(gTimeOutEnch).Facts;
        Check(onOppTurn.Own.Hero.Immune && onOppTurn.Own.HeroImmuneUntilNextTurn,
            "TRL_302e immunity must persist through opponent's turn");
        Check(DeckPlanEvaluator.PublicFaceDamage(onOppTurn.Own, onOppTurn.Opponent, onOppTurn.CurrentPlayerId) == 0
            && eval.PublicIncomingDamage(onOppTurn) == 0 && DeckPlanEvaluator.PublicBoardSurvives(onOppTurn),
            "TRL_302e must zero public threat during opponent's turn");
        Check(gTimeOutEnch.Process(EndTurnTask.Any(gTimeOutEnch.Player2)), "fixture: end P2 turn");
        var onNextOwnTurn = ProdView(gTimeOutEnch).Facts;
        Check(!onNextOwnTurn.Own.Hero.Immune && !onNextOwnTurn.Own.HeroImmuneUntilNextTurn,
            "TRL_302e immunity must clear at the start of caster's next turn");
        Check(DeckPlanEvaluator.PublicFaceDamage(onNextOwnTurn.Own, onNextOwnTurn.Opponent, onNextOwnTurn.CurrentPlayerId) >= 11
            && !DeckPlanEvaluator.PublicBoardSurvives(onNextOwnTurn),
            "lethal board threat must return once TRL_302e expires on caster's next turn");

        var result = PlanMaster(g, plan);
        Check(LinePlaysCard(g, result.Line, "TRL_302"),
            "6 HP Paladin facing 11 lethal board attack must play TRL_302 (Time Out!) to survive; line=" + string.Join(";", result.Line));
    }

    // 2. Carnivorous Cube (LOOT_161e) must encode TWO full-health printed copies in legacy DeathValue,
    // measured Death (including swallowed Deathrattle chain and board-slot scaling), and board Held,
    // while scoring high-value targets far above 1-cost fillers without any artificial playbook bonus.
    public static void TestCarnivorousCubeDoubleCopyValuation()
    {
        FairBotState CubeState(string targetId, int extraBoardCount = 0)
        {
            var g = MakeWildGame(CardClass.WARLOCK, CardClass.WARRIOR, mana: 10, turn: 11, ownLife: 20, enemyLife: 28, exhaustHeroPower: true, seed: 601);
            var target = AddBoard(g, true, targetId, ready: false);
            var cube = AddHand(g, true, "LOOT_161");
            var playCube = g.Player1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && t.Source?.Id == cube.Id && t.ActionTarget?.Id == target.Id);
            Check(playCube != null && g.Process(playCube), "fixture: play Carnivorous Cube targeting " + targetId);
            for (int i = 0; i < extraBoardCount; i++) AddBoard(g, true, "CS2_231", ready: false);
            return ProdView(g);
        }

        var voidlordView = CubeState("CORE_LOOT_368");
        var fillerView = CubeState("CS2_189");
        var cubeCard = voidlordView.Facts.Own.Board.FirstOrDefault(m => m.CardId == "LOOT_161");
        Check(cubeCard != null, "Cube must be on board");
        var printedVoidlord = Cards.FromId("CORE_LOOT_368");
        Check(cubeCard.DeathValue.Bodies == 2 && cubeCard.DeathValue.Health == 2 * printedVoidlord.Health
            && cubeCard.DeathValue.Attack == 2 * printedVoidlord.ATK && cubeCard.DeathValue.Taunt == 2
            && cubeCard.DeathValue.Other == 0,
            "Cube legacy DeathValue must represent 2 exact full-health copies with no opaque Other fallback: bodies="
            + cubeCard.DeathValue.Bodies + " atk=" + cubeCard.DeathValue.Attack + " hp=" + cubeCard.DeathValue.Health + " other=" + cubeCard.DeathValue.Other);
        Check(cubeCard.Death != null && cubeCard.Death.Now.Bodies == 2
            && cubeCard.Death.Now.Health == 2 * printedVoidlord.Health
            && cubeCard.Death.Now.Attack == 2 * printedVoidlord.ATK
            && cubeCard.Death.Now.Taunt == 2
            && cubeCard.Death.Now.Other == 0
            && cubeCard.Death.Later.Bodies > 0,
            "Cube measured Death must encode 2 copies plus Voidlord's chained Deathrattle");
        Check(cubeCard.Held != null && cubeCard.Held.Count == 1 && cubeCard.Held[0] == "CORE_LOOT_368",
            "Cube Held must contain swallowed CORE_LOOT_368");

        var fillerCube = fillerView.Facts.Own.Board.FirstOrDefault(m => m.CardId == "LOOT_161");
        Check(fillerCube != null && fillerCube.Held != null && fillerCube.Held.Contains("CS2_189"),
            "Filler Cube Held must contain CS2_189");
        Check(GoldenPublicKey.For(voidlordView, includeEffects: false) != GoldenPublicKey.For(fillerView, includeEffects: false),
            "GoldenPublicKey must distinguish Cubes holding different minions");

        var eval = DeckPlanEvaluator.ForProfile(PlainPlan("salvage-cube-eval", isControl: true), MasterProfile());
        double voidlordDeath = eval.DeathValue(voidlordView.Facts.Own, voidlordView.Facts.Opponent);
        double fillerDeath = eval.DeathValue(fillerView.Facts.Own, fillerView.Facts.Opponent);
        Check(voidlordDeath > fillerDeath + 25.0,
            "Measured DeathValue for Cubed Voidlord must greatly exceed Cubed 1-cost filler: voidlord="
            + voidlordDeath.ToString("0.00") + " filler=" + fillerDeath.ToString("0.00"));

        // Board-slot awareness: a Cube holding a 2-copy minion on a full board (only 1 slot after Cube dies)
        // must score less DeathValue than on an open board where both copies fit.
        var openOgre = CubeState("CS2_200", extraBoardCount: 0);
        var fullOgre = CubeState("CS2_200", extraBoardCount: 6);
        Check(fullOgre.Facts.Own.Board.Count == 7, "fixture: full board with Cube");
        double openDeath = eval.DeathValue(openOgre.Facts.Own, openOgre.Facts.Opponent);
        double fullDeath = eval.DeathValue(fullOgre.Facts.Own, fullOgre.Facts.Opponent);
        Check(openDeath > fullDeath + 5.0,
            "Measured Death must scale Cube's 2-copy deathrattle down when only 1 board slot opens: open="
            + openDeath.ToString("0.00") + " full=" + fullDeath.ToString("0.00"));
    }

    // 3. With LOOT_161e double-copy valuation, TurnPlanner Cubes a damaged CORE_LOOT_368 Voidlord cleanly without any playbook.
    public static void TestCarnivorousCubePlaysOnDamagedVoidlord()
    {
        var plan = PlainPlan("salvage-cube-voidlord", isControl: true);
        var g = MakeWildGame(CardClass.WARLOCK, CardClass.WARRIOR, mana: 5, turn: 11, ownLife: 20, enemyLife: 28, exhaustHeroPower: true, seed: 107);
        var voidlord = AddBoard(g, true, "CORE_LOOT_368", ready: false);
        voidlord.Damage = 6; // Damaged 3/3 Voidlord
        AddHand(g, true, "LOOT_161"); // Carnivorous Cube (5)
        AddBoard(g, false, "CS2_182", ready: true);
        AddHand(g, false, "CS2_120");
        var res = PlanMaster(g, plan);
        Check(LinePlaysCard(g, res.Line, "LOOT_161"),
            "Warlock should play Carnivorous Cube on damaged CORE_LOOT_368 Voidlord; line=" + string.Join(";", res.Line));
    }

    // 4. ReplyJob must catch SimulationFailureException from ForReplyEndTurn(), report the fault, and finish cleanly.
    public static void TestReplyJobCatchesEndTurnSimulationFailure()
    {
        var g = MakeWildGame(CardClass.WARRIOR, CardClass.MAGE, mana: 10, turn: 9, ownLife: 25, enemyLife: 25, seed: 211);
        AddBoard(g, true, "CS2_182", ready: false);
        var leaf = ProdView(g);
        int faults = 0;
        leaf.FaultReporter = _ => faults++;
        var fairGame = FairGame(leaf);
        new Trigger(TriggerType.TURN_END) {
            SingleTask = new CustomTask((game, controller, source, target, stack) =>
                throw new InvalidOperationException("injected-end-turn-fault"))
        }.Activate(fairGame.Player1.BoardZone[0]);

        var plan = PlainPlan("salvage-reply-fault");
        var eval = DeckPlanEvaluator.ForProfile(plan, MasterProfile());
        var job = ReplyModel.Job(leaf, MasterProfile(), 71, eval, replyNodes: 40, samples: 2);
        Run(job);
        Check(job.IsDone, "ReplyJob must finish cleanly after ForReplyEndTurn SimulationFailureException");
        Check(faults == 1, "ReplyJob must report the ForReplyEndTurn SimulationFailureException once, got " + faults);
    }

    // 5. TurnLine.AttacksKey must format live attackers and fall back to id:0:0 when an attack action's source
    // entity is missing from Facts.Own.Board/Hero instead of throwing KeyNotFoundException.
    public static void TestTurnLineAttacksKeySafeLookup()
    {
        var g = MakeWildGame(CardClass.WARRIOR, CardClass.MAGE, mana: 10, turn: 9, ownLife: 25, enemyLife: 25, seed: 213);
        var yeti = AddBoard(g, true, "CS2_182", ready: true);
        var normalState = ProdView(g);
        var normalLine = new TurnLine { State = normalState };
        Check(normalLine.AttacksKey == yeti.Id + ":4:1",
            "expected normal AttacksKey " + yeti.Id + ":4:1, got " + normalLine.AttacksKey);

        // Cache Actions while yeti is on board, then remove yeti before Facts is materialized so Actions
        // references a source ID absent from Facts.Own.Board and Facts.Own.Hero.
        var missingState = ProdView(g);
        var cachedActions = missingState.Actions;
        Check(cachedActions.Any(a => TurnLine.IsAttack(a) && a.Source == yeti.Id),
            "fixture: missingState must cache yeti attack action");
        var fg = FairGame(missingState);
        var fairYeti = fg.Player1.BoardZone.Single(m => m.Id == yeti.Id);
        fg.Player1.BoardZone.Remove(fairYeti);
        var missingLine = new TurnLine { State = missingState };
        Check(missingLine.AttacksKey == yeti.Id + ":0:0",
            "AttacksKey must fall back safely to id:0:0 for missing attacker entity, got " + missingLine.AttacksKey);
    }
}
