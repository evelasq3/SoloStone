using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TotallyTotemsProof
{
    private static readonly string[] ExpectedOrder =
    {
        "CS2_051", "CS2_050", "CS2_052", "CS2_058", "NEW1_009"
    };

    [GroupProof("totally-totems")]
    internal static void Run()
    {
        MetadataAndBasicPowerUnchanged();
        EmptyBoardSummonsAllFiveInOrderAndOverloads();
        FiveMinionBoardFitsOnlyFirstTwoAndOverloads();
        SevenMinionBoardBlocksHandCastAndForcedCastOverloads();
        StrengthTotemEndOfTurnSingleMultipleSilencedAloneUntouchable();
        CloneAndSnapshotRoundTrip();
        NpcAiPlaysTotallyTotemsCleanly();
        Console.WriteLine("PASS totally-totems: WON_091, CS2_058, CS2_058e, clone/snapshot, and NPC AI play verified");
    }

    private static void MetadataAndBasicPowerUnchanged()
    {
        var spell = Cards.FromId("WON_091");
        Check(spell != null && spell.Implemented && spell.AssetId == 102633, "WON_091 implemented with dbf 102633");
        Check(spell.Cost == 4 && spell.Type == CardType.SPELL && spell.Class == CardClass.SHAMAN, "WON_091 cost/type/class");
        Check(spell.HasOverload && spell.Overload == 1 && spell[GameTag.OVERLOAD] == 1, "WON_091 has Overload (1)");
        Check(spell.PlayRequirements != null
            && spell.PlayRequirements.TryGetValue(PlayReq.REQ_NUM_MINION_SLOTS, out int slots) && slots == 1,
            "WON_091 requires REQ_NUM_MINION_SLOTS = 1");

        var totem = Cards.FromId("CS2_058");
        Check(totem != null && totem.Implemented && totem.AssetId == 62320, "CS2_058 implemented with dbf 62320");
        Check(!totem.Collectible && totem.Cost == 1 && totem.ATK == 0 && totem.Health == 2
            && totem.IsRace(Race.TOTEM) && totem.Class == CardClass.SHAMAN && (int)totem.Set == 1635,
            "CS2_058 metadata matches pinned 37.0 export and LEGACY set");

        var buff = Cards.FromId("CS2_058e");
        Check(buff != null && buff.Implemented && buff.AssetId == 62321, "CS2_058e implemented with dbf 62321");
        Check(!buff.Collectible && buff.Type == CardType.ENCHANTMENT && (int)buff.Set == 1635,
            "CS2_058e metadata matches pinned 37.0 export and LEGACY set");

        var power = Cards.FromId("CS2_049");
        Check(power != null && power.Entourage != null && power.Entourage.Length == 4
            && !power.Entourage.Contains("CS2_058"),
            "CS2_049 Totemic Call remains unchanged with 4-totem entourage");
    }

    private static void EmptyBoardSummonsAllFiveInOrderAndOverloads()
    {
        var g = NewGame(seed: 11);
        var p1 = g.Player1;
        var spell = AddHand(p1, "WON_091");
        PlaySpell(g, p1, spell);

        Check(p1.BoardZone.Select(m => m.Card.Id).SequenceEqual(ExpectedOrder),
            "empty board summons all 5 totems in retail order: " + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
        Check(p1.RemainingMana == 6, "WON_091 consumes 4 mana");
        Check(p1.OverloadOwed == 1, "WON_091 owes 1 Overload");

        // Advance through P2 back to P1 to verify Overload locks 1 crystal.
        g.Process(EndTurnTask.Any(p1));
        g.Process(EndTurnTask.Any(g.Player2));
        Check(p1.OverloadLocked == 1 && p1.OverloadOwed == 0, "Overload (1) locks 1 mana crystal next turn");
    }

    private static void FiveMinionBoardFitsOnlyFirstTwoAndOverloads()
    {
        var g = NewGame(seed: 12);
        var p1 = g.Player1;
        for (int i = 0; i < 5; i++)
            Summon(p1, "CS2_182");
        var spell = AddHand(p1, "WON_091");
        PlaySpell(g, p1, spell);

        Check(p1.BoardZone.Count == 7, "5-minion board caps at 7 minions");
        var summoned = p1.BoardZone.Skip(5).Select(m => m.Card.Id).ToArray();
        Check(summoned.SequenceEqual(new[] { "CS2_051", "CS2_050" }),
            "5-minion board summons only Stoneclaw and Searing: " + string.Join(",", summoned));
        Check(p1.OverloadOwed == 1, "5-minion board still owes Overload (1)");
    }

    private static void SevenMinionBoardBlocksHandCastAndForcedCastOverloads()
    {
        var g = NewGame(seed: 13);
        var p1 = g.Player1;
        for (int i = 0; i < 7; i++)
            Summon(p1, "CS2_182");
        var spell = AddHand(p1, "WON_091");
        var options = g.CurrentPlayer.Options(false);
        Check(!options.Any(o => o.PlayerTaskType == PlayerTaskType.PLAY_CARD && o.Source?.Id == spell.Id),
            "7-minion board blocks playing WON_091 from hand (REQ_NUM_MINION_SLOTS = 1)");

        // Forced/automatic cast (e.g. random spell cast) on a full board summons 0 and does not crash.
        var forced = (Spell)Entity.FromCard(p1, Cards.FromId("WON_091"), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        p1.GraveyardZone.Add(forced);
        int before = p1.BoardZone.Count;
        int overloadBefore = p1.OverloadOwed;
        Generic.CastAutomaticSpell(p1, g, forced, null, 0);
        Check(p1.BoardZone.Count == before && before == 7, "forced cast on 7-minion board summons 0 minions");
        Check(p1.OverloadOwed == overloadBefore + 1,
            $"forced cast on 7-minion board still applies Overload (1) (got {p1.OverloadOwed - overloadBefore})");
    }

    private static void StrengthTotemEndOfTurnSingleMultipleSilencedAloneUntouchable()
    {
        // 1. Single other friendly minion receives +1 Attack deterministically.
        {
            var g = NewGame(seed: 21);
            var p1 = g.Player1;
            var totem = Summon(p1, "CS2_058");
            var yeti = Summon(p1, "CS2_182"); // 4/5
            var enemy = Summon(g.Player2, "CS2_182");
            g.Process(EndTurnTask.Any(p1));
            Check(totem.AttackDamage == 0, "Strength Totem does not buff itself");
            Check(yeti.AttackDamage == 5, "single friendly minion gets +1 Attack");
            Check(yeti.AppliedEnchantments != null && yeti.AppliedEnchantments.Any(e => e.Card.Id == "CS2_058e"),
                "CS2_058e enchantment applied");
            Check(enemy.AttackDamage == 4, "enemy minion is never buffed");
        }

        // 2. Multiple friendly minions: exactly 1 other friendly gets +1 Attack; hits distinct targets across seeds.
        {
            var buffedIndices = new HashSet<int>();
            for (int seed = 1; seed <= 30; seed++)
            {
                var g = NewGame(seed: seed);
                var p1 = g.Player1;
                var totem = Summon(p1, "CS2_058");
                var allies = new[] { Summon(p1, "CS2_182"), Summon(p1, "CS2_182"), Summon(p1, "CS2_182") };
                g.Process(EndTurnTask.Any(p1));
                Check(totem.AttackDamage == 0, $"seed {seed}: totem never buffs itself");
                int delta = allies.Sum(m => m.AttackDamage - 4);
                Check(delta == 1, $"seed {seed}: exactly one other friendly minion buffed (delta={delta})");
                for (int i = 0; i < allies.Length; i++)
                    if (allies[i].AttackDamage == 5) buffedIndices.Add(i);
            }
            Check(buffedIndices.Count >= 2, "random pick hits multiple distinct friendly minions across seeds");
        }

        // 3. Silenced Strength Totem does not trigger.
        {
            var g = NewGame(seed: 22);
            var p1 = g.Player1;
            var totem = Summon(p1, "CS2_058");
            var yeti = Summon(p1, "CS2_182");
            totem.Silence();
            g.Process(EndTurnTask.Any(p1));
            Check(yeti.AttackDamage == 4 && totem.AttackDamage == 0, "silenced Strength Totem does not trigger");
        }

        // 4. Alone on board: cleanly no-op.
        {
            var g = NewGame(seed: 23);
            var p1 = g.Player1;
            var totem = Summon(p1, "CS2_058");
            var enemy = Summon(g.Player2, "CS2_182");
            g.Process(EndTurnTask.Any(p1));
            Check(totem.AttackDamage == 0 && enemy.AttackDamage == 4, "alone Strength Totem does nothing");
        }

        // 5. Only Untouchable (Dormant) friendly minion: skipped cleanly via BoardZone.Interactable.
        {
            var g = NewGame(seed: 24);
            var p1 = g.Player1;
            var totem = Summon(p1, "CS2_058");
            var sleeper = Summon(p1, "CS2_182");
            sleeper[GameTag.DORMANT] = 1;
            Check(sleeper.Untouchable, "test fixture minion is Untouchable");
            g.Process(EndTurnTask.Any(p1));
            Check(sleeper.AttackDamage == 4 && totem.AttackDamage == 0, "Strength Totem skips Untouchable minions");
        }
    }

    private static void CloneAndSnapshotRoundTrip()
    {
        var g = NewGame(seed: 31);
        var p1 = g.Player1;
        var spell = AddHand(p1, "WON_091");

        // Pre-cast clone & snapshot equivalence.
        var cloneBefore = g.CloneExact(history: true);
        var snapBefore = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        foreach (var branch in new[] { g, cloneBefore, snapBefore })
        {
            var s = branch.Player1.HandZone.Single(e => e.Id == spell.Id);
            PlaySpell(branch, branch.Player1, s);
            branch.Process(EndTurnTask.Any(branch.Player1));
        }
        string expected = Canonical.State(g);
        Check(Canonical.State(cloneBefore) == expected, "CloneExact matches after WON_091 + Strength Totem turn end");
        Check(Canonical.State(snapBefore) == expected, "SaveSnapshot/LoadSnapshotWithPools matches after WON_091 + Strength Totem turn end");

        // Mid-board snapshot round-trip with CS2_058 and buffed minion already in play.
        var midSnap = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
        Check(Canonical.State(midSnap) == expected, "snapshot preserves CS2_058 + CS2_058e state");
    }

    private static void NpcAiPlaysTotallyTotemsCleanly()
    {
        if (NpcWorldJson.Parser == null) NpcWorldJson.Parser = text => MiniJSON.Json.Deserialize(text);
        var g = NewGame(seed: 41);
        var p2 = g.Player2;
        g.Process(EndTurnTask.Any(g.Player1));
        p2.BaseMana = 4;
        p2.UsedMana = 0;
        p2.OverloadLocked = 0;
        p2.OverloadOwed = 0;
        ClearHand(p2);
        var spell = AddHand(p2, "WON_091");

        var budget = new Budget(50000, 15000, 2000, 10, 6, 80, 15, false, 45, 55);
        var personality = new Personality(0, 0, 0, 0, null, 0.5, 0, 0);
        string planId = NpcCatalog.All[0].PlanId;
        var profile = new NpcProfile("totems-fixture", 1, "totems-fixture", "npc-totems", null, 41, personality, budget, planId);
        var plan = DeckPlans.ForId(planId);
        var pilot = new GoldenPilot(profile, plan);
        var view = pilot.Options.FairViewFactory(g, 2, 41, DeckStyle.Value);
        var job = TurnPlanner.Job(view, profile, plan, 41, 10000, pilot.PublicInputs.OpponentPlayed, pilot.PublicInputs);
        int steps = 0;
        while (!job.IsDone && steps++ < 20000) job.StepNode();
        Check(job.IsDone, "NPC planner terminates cleanly with WON_091 in hand");
        var line = job.Result.Line;
        Check(line.Any(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == spell.Id),
            "NPC AI chooses to play WON_091 on empty 4-mana board: " + string.Join(";", line));

        foreach (var act in line)
        {
            var match = g.CurrentPlayer.Options(false).FirstOrDefault(o =>
                o.PlayerTaskType == act.Type
                && (o.Source?.Id ?? 0) == act.Source
                && (o.ActionTarget?.Id ?? 0) == act.Target);
            Check(match != null, $"NPC action is legal on live game: {act}");
            g.Process(match);
            if (act.Type == PlayerTaskType.END_TURN) break;
        }
        Check(p2.BoardZone.Count == 5 && p2.BoardZone.Any(m => m.Card.Id == "CS2_058"),
            "NPC AI playing WON_091 summons all 5 totems including Strength Totem");
        Check(p2.OverloadLocked == 1 || p2.OverloadOwed == 1,
            "NPC AI playing WON_091 applies Overload (1)");
    }

    private static Game NewGame(int seed)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            SkipCoin = true,
            Shuffle = false,
            RandomSeed = seed,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            History = true,
            Logging = false,
            Player1HeroCard = Cards.FromId("HERO_02"),
            Player2HeroCard = Cards.FromId("HERO_02"),
            Player1Deck = deck,
            Player2Deck = new List<Card>(deck)
        });
        game.StartGame();
        game.Process(ChooseTask.Mulligan(game.Player1, new List<int>()));
        game.Process(ChooseTask.Mulligan(game.Player2, new List<int>()));
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        game.Player1.OverloadLocked = 0;
        game.Player1.OverloadOwed = 0;
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        return game;
    }

    private static void ClearHand(Controller controller)
    {
        foreach (var card in controller.HandZone.ToArray())
            controller.HandZone.Remove(card);
    }

    private static IPlayable AddHand(Controller controller, string cardId)
    {
        var entity = Entity.FromCard(controller, Cards.FromId(cardId), new EntityData { [GameTag.ZONE] = (int)Zone.HAND });
        controller.HandZone.Add(entity);
        return entity;
    }

    private static Minion Summon(Controller controller, string cardId)
    {
        var minion = (Minion)Entity.FromCard(controller, Cards.FromId(cardId), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        controller.BoardZone.Add(minion);
        return minion;
    }

    private static void PlaySpell(Game game, Controller controller, IPlayable spell)
    {
        var task = controller.Options(false).FirstOrDefault(o =>
            o.PlayerTaskType == PlayerTaskType.PLAY_CARD && o.Source?.Id == spell.Id);
        Check(task != null, $"spell {spell.Card.Id} is playable from hand");
        game.Process(task);
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "TotallyTotems: " + message);
}
