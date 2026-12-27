using System;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

public static class BadlandsFairStateTests
{
    private static Game SingletonGame(CardClass p1Class, CardClass p2Class, int startPlayer = 1)
    {
        var deck = Cards.All
            .Where(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c.Class == CardClass.NEUTRAL)
            .GroupBy(c => c.Identity)
            .Select(gr => gr.First())
            .Take(30)
            .ToList();
        var game = new Game(new GameConfig
        {
            Player1Deck = deck,
            Player2Deck = deck.ToList(),
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            StartPlayer = startPlayer,
            Shuffle = false,
            SkipMulligan = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = 42
        });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var c in p.HandZone.ToArray()) { p.HandZone.Remove(c); p.SetasideZone.Add(c); }
            p.BaseMana = 10;
            p.UsedMana = 0;
        }
        return game;
    }

    public static void TestDragonNestDoesNotReofferAfterFairSimulation()
    {
        var game = SingletonGame(CardClass.DRUID, CardClass.MAGE);
        var rhea = Entity.FromCard(game.Player1, Cards.FromId("WW_824"), zone: game.Player1.HandZone);
        Check(game.Process(PlayCardTask.Minion(game.Player1, (Minion)rhea)), "play Rheastrasza");
        Check(game.Player1.BoardZone.Any(m => m.Card.Id == "WW_824t"), "Dragon Nest summoned");
        Check(game.Process(EndTurnTask.Any(game.Player1)), "end P1 turn");
        Check(game.Process(EndTurnTask.Any(game.Player2)), "start P1 next turn with Dragon Nest");
        Check(game.Player1.Choice != null, "Dragon Nest Discover choice opened");

        var view = FairBotState.Create(game, 1, 71, DeckStyle.Tempo);
        Check(view.HasPendingChoice, "fair view retains pending Dragon Nest choice");
        var pick = view.OrderedActions.First(a => a.Type == PlayerTaskType.CHOOSE);
        var settled = view.Apply(pick);
        Check(!settled.HasPendingChoice, "answering Dragon Nest in fair simulation must not re-offer same Nest");
    }

    public static void TestSkulkerBorrowedWeaponReturnsInFairProjectionBothSeats()
    {
        foreach (int seat in new[] { 1, 2 })
        {
            var game = SingletonGame(CardClass.ROGUE, CardClass.MAGE, startPlayer: 1);
            var weapon = Entity.FromCard(game.Player1, Cards.FromId("CS2_106"), zone: game.Player1.HandZone);
            Check(game.Process(PlayCardTask.Any(game.Player1, weapon)), "equip Fiery War Axe");
            var skulker = (Minion)Entity.FromCard(game.Player1, Cards.FromId("DEEP_012"), zone: game.Player1.HandZone);
            Check(game.Process(PlayCardTask.Minion(game.Player1, skulker)), "play Shadestone Skulker");
            Check(game.Player1.Hero.Weapon == null, "weapon borrowed by Skulker");

            // Give the viewing player a way to kill Skulker inside their fair simulation.
            if (seat == 2)
            {
                Check(game.Process(EndTurnTask.Any(game.Player1)), "end P1 turn for P2 view");
                game.Player2.BaseMana = 10;
                game.Player2.UsedMana = 0;
            }
            var killer = seat == 1 ? game.Player1 : game.Player2;
            var bolt = Entity.FromCard(killer, Cards.FromId("CS2_029"), zone: killer.HandZone);
            var view = FairBotState.Create(game, seat, 71, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true });
            var cast = view.Actions.First(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == bolt.Id && a.Target == skulker.Id);
            var after = view.Apply(cast);
            var p1Weapon = seat == 1 ? after.Facts.Own.Weapon : after.Facts.Opponent.Weapon;
            Check(p1Weapon != null && p1Weapon.CardId == "CS2_106",
                "seat " + seat + " fair projection must return borrowed Fiery War Axe when Skulker dies");
        }
    }

    public static void TestMirageReferenceSurvivesFairBotCompaction()
    {
        var game = SingletonGame(CardClass.PALADIN, CardClass.MAGE);
        // Add private setaside filler before Spirit so FairBotState compaction shifts entity IDs.
        for (int i = 0; i < 6; i++)
            Entity.FromCard(game.Player2, Cards.FromId("CS2_182"), zone: game.Player2.SetasideZone);
        var spirit = (Minion)Entity.FromCard(game.Player1, Cards.FromId("WW_337"), zone: game.Player1.HandZone);
        Check(game.Process(PlayCardTask.Minion(game.Player1, spirit)), "play Spirit of the Badlands");
        var origMirage = game.Player1.HandZone.Single(c => c.Card.Id == "WW_337t");
        var origEnch = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "WW_337e");
        Check(origEnch[GameTag.TAG_SCRIPT_DATA_NUM_1] == origMirage.Id, "initial Mirage link valid");

        var view = FairBotState.Create(game, 1, 71, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true });
        var projectedEnch = view.FingerprintGame.Player1.AppliedEnchantments.Single(e => e.Card.Id == "WW_337e");
        int refId = projectedEnch[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Check(view.FingerprintGame.IdEntityDic.ContainsKey(refId)
            && view.FingerprintGame.IdEntityDic[refId].Zone == view.FingerprintGame.Player1.HandZone
            && view.FingerprintGame.IdEntityDic[refId].Card.Id == "WW_337t",
            "Mirage WW_337e TAG_SCRIPT_DATA_NUM_1 must stay mapped to the Mirage in hand");

        // Exercise CanonicalizePrivateActors with compactVisible=true on the masked fair-view game
        // (matching the reply compaction path) and assert the referenced entity ID actually shifted.
        var sim = view.FingerprintGame.CloneExact();
        var compact = typeof(FairBotState).GetMethod("CanonicalizePrivateActors",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        compact.Invoke(null, new object[] { sim, new int[0], true });
        var compactEnch = sim.Player1.AppliedEnchantments.Single(e => e.Card.Id == "WW_337e");
        int compactRefId = compactEnch[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Check(compactRefId != origMirage.Id
            && sim.IdEntityDic.ContainsKey(compactRefId)
            && sim.IdEntityDic[compactRefId].Zone == sim.Player1.HandZone
            && sim.IdEntityDic[compactRefId].Card.Id == "WW_337t",
            "Mirage WW_337e TAG_SCRIPT_DATA_NUM_1 must remap when visible compaction shifts entity IDs");

        Check(sim.Process(EndTurnTask.Any(sim.Player1)), "end P1 turn in compacted simulation");
        // Put a real minion in the projected deck (unmasked simulation decks only contain EngineUnknown placeholders).
        Entity.FromCard(sim.Player1, Cards.FromId("CS2_182"), zone: sim.Player1.DeckZone);
        Check(sim.Process(EndTurnTask.Any(sim.Player2)), "end P2 turn in compacted simulation");
        Check(sim.Player1.AppliedEnchantments.Any(e => e.Card.Id == "WW_337e"),
            "WW_337e must survive into next own turn instead of removing itself on stale ID");
        Check(sim.Player1.HandZone.Any(c => c.Card.Id == "CS2_182"),
            "Mirage must transform into a deck minion on next own turn inside compacted simulation");
    }

    public static void TestCactusCutterReferenceSurvivesCompaction()
    {
        var game = SingletonGame(CardClass.SHAMAN, CardClass.MAGE);
        for (int i = 0; i < 6; i++)
            Entity.FromCard(game.Player2, Cards.FromId("CS2_182"), zone: game.Player2.SetasideZone);
        var spell = Entity.FromCard(game.Player1, Cards.FromId("CS2_029"), zone: game.Player1.DeckZone);
        var cutter = (Minion)Entity.FromCard(game.Player1, Cards.FromId("WW_327"), zone: game.Player1.HandZone);
        Check(game.Process(PlayCardTask.Minion(game.Player1, cutter)), "play Cactus Cutter");
        var origEnch = cutter.AppliedEnchantments.Single(e => e.Card.Id == "WW_327e");
        int origRef = origEnch[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Check(origRef == spell.Id, "initial Cactus Cutter link valid");

        var view = FairBotState.Create(game, 1, 71, DeckStyle.Tempo, new FairOptions { RemoveOpponentSecrets = true });
        var sim = view.FingerprintGame.CloneExact();
        var compact = typeof(FairBotState).GetMethod("CanonicalizePrivateActors",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        compact.Invoke(null, new object[] { sim, new int[0], true });
        var compactCutter = sim.Player1.BoardZone.Single(m => m.Card.Id == "WW_327");
        var compactEnch = compactCutter.AppliedEnchantments.Single(e => e.Card.Id == "WW_327e");
        int compactRef = compactEnch[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Check(compactRef != origRef
            && sim.IdEntityDic.ContainsKey(compactRef)
            && sim.IdEntityDic[compactRef].Zone == sim.Player1.HandZone
            && sim.IdEntityDic[compactRef].Card.Id == "CS2_029",
            "Cactus Cutter WW_327e TAG_SCRIPT_DATA_NUM_1 must remap when visible compaction shifts entity IDs");
    }
}
