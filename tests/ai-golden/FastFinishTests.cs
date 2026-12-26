using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// FastFinish (plugin/Npc/FastFinish.cs): search-free turn completion once the live turn budget is exhausted.
public static class FastFinishTests
{
    private static BotAction[] Legal(Game g) => g.Player1.Options().Select(BotAction.From).ToArray();
    private static BotAction Pick(Game g, out string kind) => FastFinish.Choose(View(g), Legal(g), out kind);
    private static Minion Stats(Minion m, int attack, int health)
    {
        m[GameTag.ATK] = attack;
        m.Damage = Math.Max(0, m.BaseHealth - health);
        return m;
    }

    public static void TestFastFinishNoTauntGoesFace()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 10;
        var croc = Board(g, true, "CS2_120", true);
        Board(g, false, "CS2_182");   // 4/5 Yeti: a 2/3 neither kills nor survives profitably
        var action = Pick(g, out string kind);
        Check(kind == FastFinish.Attack && action.Source == croc.Id && action.Target == g.Player2.Hero.Id, "no Taunt, no good trade: face, got " + action);
    }

    public static void TestFastFinishTauntMustBeHit()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 10;
        var yeti = Board(g, true, "CS2_182", true);
        var taunt = Board(g, false, "CS2_179");   // Sen'jin 3/5 Taunt: Yeti survives the chip
        Board(g, false, "CS2_120");
        var action = Pick(g, out string kind);
        Check(kind == FastFinish.Attack && action.Source == yeti.Id && action.Target == taunt.Id, "Taunt must be hit, got " + action);
        // A Taunt the attacker can neither survive nor clear is not suicided into.
        var h = Fixture(); h.Turn = 9; h.Player1.UsedMana = 10;
        Stats(Board(h, true, "CS2_120", true), 2, 1);
        Board(h, false, "CS2_179");
        Check(Pick(h, out string none) == null && none == FastFinish.None, "hopeless Taunt swing must be skipped");
        // Ready attackers that together clear the Taunt both swing.
        var k = Fixture(); k.Turn = 9; k.Player1.UsedMana = 10;
        Stats(Board(k, true, "CS2_120", true), 3, 1); Stats(Board(k, true, "CS2_120", true), 3, 1);
        var wall = Board(k, false, "CS2_179");
        var first = Pick(k, out string clear);
        Check(clear == FastFinish.Attack && first.Target == wall.Id, "attackers that clear the Taunt together must hit it");
    }

    public static void TestFastFinishTakesFavourableTrade()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 10;
        var yeti = Board(g, true, "CS2_182", true);
        var croc = Board(g, false, "CS2_120");    // 4/5 kills a 2/3 and survives
        var action = Pick(g, out string kind);
        Check(kind == FastFinish.Attack && action.Source == yeti.Id && action.Target == croc.Id, "favourable trade first, got " + action);
        // An even trade into a higher-value minion is taken too; into a cheaper one it is not (face instead).
        var h = Fixture(); h.Turn = 9; h.Player1.UsedMana = 10;
        var small = Stats(Board(h, true, "CS2_120", true), 2, 2);
        var big = Stats(Board(h, false, "CS2_182"), 4, 2);
        var even = Pick(h, out _);
        Check(even.Source == small.Id && even.Target == big.Id, "kill a higher-value minion, got " + even);
        var j = Fixture(); j.Turn = 9; j.Player1.UsedMana = 10;
        Stats(Board(j, true, "CS2_182", true), 2, 2);
        Stats(Board(j, false, "CS2_120"), 2, 2);
        Check(Pick(j, out _).Target == j.Player2.Hero.Id, "even trade into a cheaper minion: face");
    }

    public static void TestFastFinishNothingUsefulEndsTurn()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 10;
        Board(g, true, "CS2_182");                // exhausted
        Board(g, false, "CS2_120");
        Check(Pick(g, out string kind) == null && kind == FastFinish.None, "nothing useful: END_TURN (null, none)");
        // A pending choice is never answered by fast finish.
        Check(FastFinish.Choose(View(g), new[] { BotAction.From(ChooseTask.Pick(g.Player1, g.Player1.Hero.Id)) }, out string choice) == null
            && choice == null, "pending choice is left to the caller");
    }

    public static void TestFastFinishSpendsObviousMana()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 5;   // 5 mana left
        var yeti = Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), zone: g.Player1.HandZone);
        Entity.FromCard(g.Player1, Cards.FromId("CS2_120"), zone: g.Player1.HandZone);
        Entity.FromCard(g.Player1, Cards.FromId("CS2_029"), zone: g.Player1.HandZone);   // Fireball: spells are skipped
        var action = Pick(g, out string kind);
        Check(kind == FastFinish.Mana && action.Type == PlayerTaskType.PLAY_CARD && action.Source == yeti.Id, "highest-cost minion first, got " + action);
        // Mana left only for the hero power (Warrior Armor Up, untargeted): it is used.
        var h = Fixture(); h.Turn = 9; h.Player1.UsedMana = 8;
        var power = Pick(h, out string spent);
        Check(spent == FastFinish.Mana && power.Type == PlayerTaskType.HERO_POWER, "untargeted hero power, got " + power);
    }

    public static void TestFastFinishIsDeterministic()
    {
        string Line()
        {
            var g = Fixture(); g.Turn = 11; g.Player1.UsedMana = 4;
            Stats(Board(g, true, "CS2_120", true), 2, 2); Board(g, true, "CS2_182", true); Board(g, true, "CS2_120", true);
            Board(g, false, "CS2_120"); Stats(Board(g, false, "CS2_182"), 4, 2);
            Entity.FromCard(g.Player1, Cards.FromId("CS2_120"), zone: g.Player1.HandZone);
            return string.Join(";", Complete(g).Select(s => s.Kind + "=" + s.Action));
        }
        string first = Line(), second = Line();
        Check(first == second && first.Length > 0, "same position twice must give the same line: " + first + " vs " + second);
    }

    public static void TestFastFinishRescuesTargetedPlays()
    {
        foreach (var fixture in new[] { (Id: "EX1_019", Mana: 3, Friendly: true),  // Shattered Sun Cleric
            (Id: "CS2_087", Mana: 1, Friendly: true),                              // Blessing of Might
            (Id: "SW_108t", Mana: 1, Friendly: false) })                          // Second Flame
        {
            var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 10 - fixture.Mana;
            g.Player1.Hero.HeroPower.IsExhausted = true;
            var target = fixture.Friendly ? Board(g, true, "CS2_182") : Stats(Board(g, false, "CS2_182"), 4, 2);
            var card = Entity.FromCard(g.Player1, Cards.FromId(fixture.Id), zone: g.Player1.HandZone);
            var view = View(g); var legal = Legal(g);
            foreach (string reason in new[] { "clock-cut", "turn-nodes", FastFinish.Reason })
            {
                var action = FastFinish.Fallback(view, legal, reason, () => false, out string kind);
                Check(kind == FastFinish.Mana && action.Source == card.Id && action.Target == target.Id && legal.Contains(action),
                    reason + " must rescue legal targeted play " + fixture.Id + ", got " + action);
                Check(view.Apply(action).FallbackValue() > view.FallbackValue(), "rescued play must strictly improve: " + action);
                Check(action.Equals(FastFinish.Choose(view, legal.Reverse(), out _)), "targeted choice must be independent of option order");
            }
        }
    }

    public static void TestFastFinishRejectsSacrificeAndWorseRemoval()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 6;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        var body = Board(g, true, "CS2_182");
        for (int i = 0; i < 3; i++) Board(g, false, "CS2_120");
        var spell = Entity.FromCard(g.Player1, Cards.FromId("EX1_303"), zone: g.Player1.HandZone); // Shadowflame
        var view = View(g); var legal = Legal(g);
        var sacrifice = legal.Single(a => a.Source == spell.Id && a.Target == body.Id);
        var wiped = view.Apply(sacrifice);
        Check(wiped.FallbackValue() > view.FallbackValue() && !FastFinish.KeepsBoard(view.Facts, wiped.Facts), "profitable sacrifice fixture");
        Check(FastFinish.Choose(view, legal, out string kind) == null && kind == FastFinish.None, "must preserve friendly minion");

        var h = Fixture(); h.Turn = 9; h.Player1.UsedMana = 6;
        h.Player1.Hero.HeroPower.IsExhausted = true;
        var wisp = Board(h, false, "CS2_231");
        var fireball = Entity.FromCard(h.Player1, Cards.FromId("CS2_029"), zone: h.Player1.HandZone);
        view = View(h); legal = Legal(h);
        var removal = legal.Single(a => a.Source == fireball.Id && a.Target == wisp.Id);
        Check(view.Apply(removal).FallbackValue() < view.FallbackValue(), "strictly worse removal fixture");
        Check(FastFinish.Choose(view, legal, out kind) == null && kind == FastFinish.None, "must skip worse removal");
    }

    public static void TestFastFinishSkipsRandomTargetedSpell()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 9;
        var victim = Stats(Board(g, false, "CS2_182"), 4, 2);
        Board(g, false, "CS2_120"); Board(g, false, "CS2_120");
        var spell = Entity.FromCard(g.Player1, Cards.FromId("CATA_485"), zone: g.Player1.HandZone); // Sleet Storm
        var view = View(g); var legal = Legal(g);
        var action = legal.Single(a => a.Source == spell.Id && a.Target == victim.Id);
        var next = view.Apply(action);
        Check(next.FallbackValue() > view.FallbackValue() && MatchRecorder.RandomState(view.FingerprintGame) != MatchRecorder.RandomState(next.FingerprintGame),
            "profitable random removal fixture");
        Check(FastFinish.Choose(view, legal, out string kind) == null && kind == FastFinish.None, "must skip sampled random outcomes");
    }

    public static void TestFastFinishRejectsDoomingBuff()
    {
        var g = Fixture(); g.Turn = 9; g.Player1.UsedMana = 9;
        var body = Board(g, true, "CS2_182");
        var spell = Entity.FromCard(g.Player1, Cards.FromId("EX1_316"), zone: g.Player1.HandZone); // Power Overwhelming
        var view = View(g); var legal = Legal(g);
        var action = legal.Single(a => a.Source == spell.Id && a.Target == body.Id);
        var next = view.Apply(action);
        Check(next.FallbackValue() > view.FallbackValue() && next.Facts.Own.Board.Single().Doomed, "profitable delayed sacrifice fixture");
        Check(FastFinish.Choose(view, legal, out string kind) == null && kind == FastFinish.None, "must skip delayed friendly destruction");
    }

    public static void TestFastFinishRejectsRockbiterOnExhaustedMinion()
    {
        var g = Fixture(CardClass.SHAMAN); g.Turn = 9; g.Player1.UsedMana = 8;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        var yeti = Board(g, true, "CS2_182");
        var rockbiter = Entity.FromCard(g.Player1, Cards.FromId("CS2_045"), zone: g.Player1.HandZone);
        var view = View(g); var legal = Legal(g);
        var action = legal.Single(a => a.Source == rockbiter.Id && a.Target == yeti.Id);
        var next = view.Apply(action);
        Check(next.FallbackValue() > view.FallbackValue() && next.ExpiringAttack(yeti.Id) == 3,
            "Rockbiter must look profitable until its temporary attack expires");
        Check(FastFinish.Choose(view, legal, out string kind) == null && kind == FastFinish.None,
            "must skip Rockbiter when the target has no attack left");
        foreach (string reason in new[] { "clock-cut", "turn-nodes" })
        {
            var fallback = FastFinish.Fallback(view, legal, reason, () => true, out _);
            Check(fallback?.Type == PlayerTaskType.END_TURN, reason + " must skip Rockbiter with nodes available, got " + fallback);
        }
    }

    public static void TestFastFinishRejectsRockbiterWhenAttackLoses()
    {
        var g = Fixture(CardClass.SHAMAN); g.Turn = 9; g.Player1.UsedMana = 8;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        var wisp = Board(g, true, "CS2_231", true);
        var taunt = Board(g, false, "CS2_179"); // Sen'jin Shieldmasta, 3/5 Taunt
        var rockbiter = Entity.FromCard(g.Player1, Cards.FromId("CS2_045"), zone: g.Player1.HandZone);
        var view = View(g); var legal = Legal(g);
        var action = legal.Single(a => a.Source == rockbiter.Id && a.Target == wisp.Id);
        var next = view.Apply(action);
        Check(next.FallbackValue() > view.FallbackValue() && next.ExpiringAttack(wisp.Id) == 3
            && next.Actions.Any(a => a.Type == PlayerTaskType.MINION_ATTACK && a.Source == wisp.Id && a.Target == taunt.Id),
            "Rockbiter must look profitable and leave a legal 4/1 attack into 3/5 Taunt");
        Check(FastFinish.Choose(view, legal, out string kind) == null && kind == FastFinish.None,
            "must skip Rockbiter when FastFinish would decline the target's attack");
    }

    public static void TestFastFinishBoundsValidationOnCrowdedTauntBoard()
    {
        Game CrowdedBoard()
        {
            var g = Fixture(CardClass.SHAMAN); g.Turn = 9; g.Player1.UsedMana = 8;
            g.Player1.Hero.HeroPower.IsExhausted = true;
            for (int i = 0; i < 7; i++) Stats(Board(g, true, "CS2_231", true), 1, 1);
            for (int i = 0; i < 7; i++) Stats(Board(g, false, "CS2_179"), 3, 10);
            Entity.FromCard(g.Player1, Cards.FromId("CS2_045"), zone: g.Player1.HandZone);
            Entity.FromCard(g.Player1, Cards.FromId("CS2_045"), zone: g.Player1.HandZone);
            return g;
        }

        var g1 = CrowdedBoard(); var view1 = View(g1); var legal1 = Legal(g1);
        FastFinish.Choose(view1, legal1, out _);
        Check(view1.AppliedCount <= FastFinish.MaxChooseSimulations,
            "FastFinish.Choose exceeded simulation bound on 7v7 Taunt board: " + view1.AppliedCount);

        var g2 = CrowdedBoard(); var view2 = View(g2); var legal2 = Legal(g2);
        var job = new BoundedFallbackJob(view2, legal2, requireUsableTemporaryAttack: true);
        while (!job.IsDone)
        {
            int before = view2.AppliedCount;
            job.StepNode();
            Check(view2.AppliedCount - before <= 1,
                "BoundedFallbackJob.StepNode ran more than 1 simulation: " + (view2.AppliedCount - before));
        }
        Check(job.Truncated && view2.AppliedCount <= 16 + FastFinish.MaxValidationSimulations,
            "BoundedFallbackJob exceeded simulation bound on 7v7 Taunt board: " + view2.AppliedCount);

        var g3 = CrowdedBoard(); var view3 = View(g3); var legal3 = Legal(g3);
        int budget = 16;
        FastFinish.Fallback(view3, legal3, "clock-cut", () => budget-- > 0, out _);
        // BoundedFallback shares `budget` (<= 16 sims) and FastFinish.Choose caps itself (<= MaxChooseSimulations).
        Check(view3.AppliedCount <= 16 + FastFinish.MaxChooseSimulations,
            "FastFinish.Fallback exceeded simulation bound on 7v7 Taunt board: " + view3.AppliedCount);

        var g4 = CrowdedBoard(); var view4 = View(g4); var legal4 = Legal(g4);
        int spent = 0;
        BotDriver.BoundedFallback(view4, legal4, () => ++spent <= 64, out _, out _, requireUsableTemporaryAttack: true);
        Check(spent == view4.AppliedCount,
            $"BoundedFallback spend mismatch during validation: spent={spent}, applied={view4.AppliedCount}");
    }

    public static void TestFastFinishFallbackDoesNotTrustTruncatedEndTurn()
    {
        var g = Fixture(CardClass.MAGE); g.Turn = 9; g.Player1.UsedMana = 0;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        // Fill the board with 1 friendly minion so we have plenty of targeted removal/burn candidates,
        // plus 7 enemy Wisps and 3 spells that hit every target -> > 16 non-END_TURN candidates.
        // Every Fireball/Pyroblast on a 1/1 Wisp is worse than END_TURN? Actually check with a fresh board
        // where a free minion (0-cost Yeti) sits after 16 worse-than-END_TURN actions.
        Board(g, true, "CS2_231"); // exhausted, cannot attack
        for (int i = 0; i < 6; i++) Board(g, false, "CS2_231"); // 1/1 Wisps
        // Three high-value spells that lose value on 1/1 Wisps (6 targets each = 18 > 16 candidates).
        for (int i = 0; i < 3; i++) Entity.FromCard(g.Player1, Cards.FromId("CS2_029"), zone: g.Player1.HandZone);
        // One obvious 0-cost minion (Wait: ensure it is ordered AFTER the first 16 actions in OrderedActions).
        var yeti = Entity.FromCard(g.Player1, Cards.FromId("CS2_182"), zone: g.Player1.HandZone);
        yeti.Cost = 0;
        var view = View(g); var legal = Legal(g);
        var ordered = view.OrderedActions.Where(legal.Contains).GroupBy(a => a.WithoutPosition).Select(x => x.First())
            .Where(a => a.Type != PlayerTaskType.END_TURN).ToArray();
        Check(ordered.Length > 16, "fixture must have > 16 non-END_TURN candidates, got " + ordered.Length);
        var playable = ordered.Where(a => a.Source == yeti.Id).ToArray();
        var probe = new BoundedFallbackJob(view, legal);
        while (!probe.IsDone) probe.StepNode();
        Check(probe.Truncated && probe.IsDone, "fixture must truncate BoundedFallbackJob");
        // If Yeti happened to land in the first 16, filter it out of the legal order? No — check LocalBot.Score puts attacks/spells first:
        if (probe.Result.Type != PlayerTaskType.END_TURN)
        {
            // Force Yeti after the first 16 using worse-than-END_TURN actions only (all 18 Fireball-on-Wisp targets score below END_TURN).
            var first16Yeti = Array.FindIndex(ordered, a => a.Source == yeti.Id);
            Check(false, "fixture placed Yeti inside first 16 at index " + first16Yeti + " (result " + probe.Result + ")");
        }
        foreach (string reason in new[] { "clock-cut", "turn-nodes" })
        {
            var chosen = FastFinish.Fallback(view, legal, reason, () => true, out string kind);
            Check(kind == FastFinish.Mana && chosen.Source == yeti.Id,
                reason + " must not trust truncated END_TURN and should play Yeti, got " + chosen + " (kind=" + kind + ")");
        }
    }

    public static void TestGoldenMinimumSkipsRockbiterOnExhaustedMinion()
    {
        var g = Fixture(CardClass.SHAMAN); g.Turn = 9; g.Player1.UsedMana = 8;
        g.Player1.Hero.HeroPower.IsExhausted = true;
        Board(g, true, "CS2_182"); // exhausted Yeti
        Entity.FromCard(g.Player1, Cards.FromId("CS2_045"), zone: g.Player1.HandZone); // Rockbiter Weapon
        var view = View(g);
        var original = NpcCatalog.All[0];
        var profile = new NpcProfile(original.Id, original.Version, original.DisplayName, original.DeckId,
            original.HeroSkin, original.CardBack, original.Personality,
            new Budget(1000, 1000, 0, 1, 1, 1), original.PlanId);
        var job = new GoldenPilot(profile).Job(view, new GoldenContext(g.Turn, 1, 71, profile));
        while (job.Preparing) job.StepNode();
        var stopped = job.StopSearch(SearchStop.Clock) ?? job.StopValidation();
        Check(stopped.Action.Type == PlayerTaskType.END_TURN,
            "minimum answer spent Rockbiter Weapon on an exhausted minion: " + stopped.Action);
    }

    // Apply fast finish decisions on the authoritative game, a fresh fair view per decision (as live), until none.
    private static List<(string Kind, BotAction Action)> Complete(Game g)
    {
        var line = new List<(string, BotAction)>();
        for (int i = 0; i < 30; i++)
        {
            var action = Pick(g, out string kind);
            if (action == null) return line;
            line.Add((kind, action));
            Check(g.Process(action.Resolve(g.Player1.Options())), "fast finish action rejected: " + action);
        }
        throw new Exception("fast finish did not terminate");
    }

    // Live incident 2026-11-01 (Steam Deck, Mage NPC Biscuitzz, match 347aafe4, journal #144): turn 27, NPC at 12 HP with
    // three ready Malignant Horrors 2/2, 7 mana unspent (journal mana=USED/BASE 3/10), every line valued about -1M. After
    // three clock-interrupted searches the clock-cut fallback ended the turn with nodes=0. Board/hand from #143 `after:`.
    public static void TestFastFinishIncidentBiscuitTurn27()
    {
        var g = Fixture(CardClass.MAGE, CardClass.MAGE); g.Turn = 27;
        var npc = g.Player1; var human = g.Player2;
        npc.Hero.Damage = 18; npc.BaseMana = 10; npc.UsedMana = 3;
        var horrors = Enumerable.Range(0, 3).Select(_ => Stats(Board(g, true, "CORE_RLK_745", true), 2, 2)).ToArray();
        Stats(Board(g, true, "CATA_487"), 3, 4);
        Stats(Board(g, true, "CORE_BT_701"), 3, 1);
        foreach (var id in new[] { "TLC_334", "EDR_856", "CATA_484", "CATA_485", "SW_108t" })
            Entity.FromCard(npc, Cards.FromId(id), zone: npc.HandZone);
        var enemy = new[] { ("CS2_033", 3, 1), ("TIME_EVENT_998", 5, 3), ("END_031", 3, 3), ("CATA_304", 3, 8), ("EDR_890", 4, 2),
            ("TIME_036", 2, 4), ("TIME_861", 3, 3) }.Select(m => Stats(Board(g, false, m.Item1), m.Item2, m.Item3)).ToArray();
        for (int i = 0; i < 10; i++) Entity.FromCard(human, Cards.FromId("CS2_182"), zone: human.HandZone);
        Check(npc.RemainingMana == 7 && horrors.All(h => h.CanAttack) && npc.Hero.Health == 12, "incident fixture");

        var line = Complete(g);
        string text = string.Join(";", line.Select(s => s.Kind + "=" + s.Action));
        var attacked = new HashSet<int>(line.Where(s => s.Action.Type == PlayerTaskType.MINION_ATTACK).Select(s => s.Action.Source));
        Check(horrors.All(h => attacked.Contains(h.Id)), "all three ready 2/2s must attack before END_TURN: " + text);
        // The two even trades into higher-value minions (Nightmare Dragonkin 4/2, Water Elemental 3/1), the last 2/2 face.
        Check(line[0].Action.Target == enemy[4].Id && line[1].Action.Target == enemy[0].Id && line[2].Action.Target == human.Hero.Id,
            "incident attack order: " + text);
        // Then mana: every hand card is a spell or a Discover minion; the face Fireblast is the obvious spend.
        Check(line.Count == 4 && line[3].Kind == FastFinish.Mana && line[3].Action.Type == PlayerTaskType.HERO_POWER
            && line[3].Action.Target == human.Hero.Id && npc.RemainingMana < 7, "incident mana spend: " + text);
    }

    // Live 2026-11-01 (tater96 turn 17): a carved Treant ("Battlecry: Cast {0}", here Typhoon) is a minion that wipes the
    // board. Fast finish only attacks and makes positive-value plays: it never plays a carried-card minion, and a play
    // that removes or weakens a friendly minion is rejected even when the one-ply evaluation likes it.
    public static void TestFastFinishNeverPlaysBoardWipe()
    {
        var g = Fixture(CardClass.DRUID, CardClass.DEATHKNIGHT); g.Turn = 17; g.Player1.UsedMana = 8;
        for (int i = 0; i < 4; i++) Board(g, true, "CS2_182");          // exhausted: no attacks
        Board(g, false, "CS2_179");
        var typhoon = Cards.FromId("EDR_232");
        var treant = Entity.FromCard(g.Player1, Cards.FromId("MEND_046t"), zone: g.Player1.HandZone);
        // Exactly what Bashana's Battlecry does: the client reads tag 2 as the carved entity's id, never its dbfId.
        var carved = SabberStoneCore.Actions.PayloadRules.StoreCard(treant, 1, typhoon,
            SabberStoneCore.Actions.PayloadPolicy.Copy | SabberStoneCore.Actions.PayloadPolicy.Silence | SabberStoneCore.Actions.PayloadPolicy.ShowOwner);
        treant[GameTag.TAG_SCRIPT_DATA_NUM_1] = carved.Id;
        g.AuraUpdate();
        Check(treant[GameTag.TAG_SCRIPT_DATA_NUM_1] == carved.Id && carved.Id != typhoon.AssetId, "fixture displays the carved entity id");
        var view = View(g);
        Check(view.Facts.Own.Hand.Any(c => c.EntityId == treant.Id && FastFinish.CarriesCard(c)), "carved Treant shows its carried card to its owner");
        var action = FastFinish.Choose(view, Legal(g), out string kind);
        Check(action == null || action.Source != treant.Id, "fast finish played the carved Typhoon Treant: " + action);
        // The board guard alone: a wiped board is never an obvious play, whatever the evaluation says.
        var wiped = Fixture(CardClass.DRUID, CardClass.DEATHKNIGHT);
        Check(!FastFinish.KeepsBoard(view.Facts, View(wiped).Facts), "a play that removes friendly minions must be rejected");
        Check(FastFinish.KeepsBoard(view.Facts, view.Facts), "an unchanged board is kept");
    }
}
