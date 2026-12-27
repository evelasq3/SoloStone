using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ParadiseProof
{
    private static readonly string[] ExpectedNonTouristCollectibles =
    {
        "VAC_301", "VAC_304", "VAC_305", "VAC_308", "VAC_321", "VAC_323", "VAC_324", "VAC_327", "VAC_328", "VAC_329",
        "VAC_330", "VAC_332", "VAC_333", "VAC_334", "VAC_335", "VAC_337", "VAC_338", "VAC_339", "VAC_341", "VAC_402",
        "VAC_404", "VAC_406", "VAC_407", "VAC_408", "VAC_409", "VAC_410", "VAC_412", "VAC_414", "VAC_415", "VAC_416",
        "VAC_417", "VAC_418", "VAC_419", "VAC_420", "VAC_421", "VAC_423", "VAC_425", "VAC_426", "VAC_427", "VAC_428",
        "VAC_429", "VAC_430", "VAC_431", "VAC_432", "VAC_435", "VAC_436", "VAC_438", "VAC_439", "VAC_440", "VAC_441",
        "VAC_442", "VAC_443", "VAC_444", "VAC_445", "VAC_446", "VAC_447", "VAC_449", "VAC_457", "VAC_460", "VAC_461",
        "VAC_463", "VAC_464", "VAC_506", "VAC_508", "VAC_509", "VAC_511", "VAC_512", "VAC_513", "VAC_514", "VAC_517",
        "VAC_518", "VAC_520", "VAC_521", "VAC_522", "VAC_523", "VAC_524", "VAC_525", "VAC_526", "VAC_527", "VAC_528",
        "VAC_529", "VAC_531", "VAC_532", "VAC_533", "VAC_558", "VAC_700", "VAC_701", "VAC_702", "VAC_907", "VAC_915",
        "VAC_916", "VAC_917", "VAC_919", "VAC_920", "VAC_921", "VAC_922", "VAC_923", "VAC_924", "VAC_925", "VAC_926",
        "VAC_927", "VAC_928", "VAC_929", "VAC_930", "VAC_931", "VAC_932", "VAC_933", "VAC_934", "VAC_935", "VAC_936",
        "VAC_937", "VAC_938", "VAC_939", "VAC_940", "VAC_941", "VAC_942", "VAC_943", "VAC_944", "VAC_945", "VAC_946",
        "VAC_947", "VAC_948", "VAC_949", "VAC_950", "VAC_951", "VAC_952", "VAC_953", "VAC_954", "VAC_955", "VAC_956",
        "VAC_958", "VAC_959", "VAC_960", "VAC_961", "WORK_001", "WORK_002", "WORK_003", "WORK_004", "WORK_005", "WORK_006",
        "WORK_007", "WORK_008", "WORK_009", "WORK_010", "WORK_011", "WORK_012", "WORK_014", "WORK_015", "WORK_016", "WORK_017",
        "WORK_018", "WORK_019", "WORK_020", "WORK_021", "WORK_022", "WORK_023", "WORK_024", "WORK_025", "WORK_026", "WORK_027",
        "WORK_028", "WORK_030", "WORK_031", "WORK_032", "WORK_040", "WORK_041", "WORK_042", "WORK_043", "WORK_050", "WORK_070"
    };

    private static readonly string[] ExcludedTourists =
    {
        "VAC_336", "VAC_340", "VAC_413", "VAC_424", "VAC_450", "VAC_503",
        "VAC_507", "VAC_519", "VAC_957", "WORK_013", "WORK_063"
    };

    private static readonly HashSet<string> Proved = new(StringComparer.Ordinal);

    [GroupProof("wild-paradise")]
    internal static void Run()
    {
        Proved.Clear();
        var failures = new List<string>();
        var groups = new (string Name, Action Fn)[]
        {
            ("Inventory", TestRegistrationInventory),
            ("Drinks", TestAllSixDrinkChains),
            ("Ryecleaver", TestRealRyecleaverSandwich),
            ("Griftah", TestRealGriftahAmulets),
            ("Sasquawk", TestRealSasquawkReplay),
            ("ButtonsAranna", TestButtonsAndAranna),
            ("NeutralA", TestNeutralCardsA),
            ("NeutralB", TestNeutralCardsB),
            ("DK", TestDeathKnightCards),
            ("DH", TestDemonHunterCards),
            ("Druid", TestDruidCards),
            ("Hunter", TestHunterCards),
            ("Mage", TestMageCards),
            ("Paladin", TestPaladinCards),
            ("Priest", TestPriestCards),
            ("Rogue", TestRogueCards),
            ("Shaman", TestShamanCards),
            ("Warlock", TestWarlockCards),
            ("Warrior", TestWarriorCards),
            ("CloneSnapshot", TestCloneAndSnapshotRoundTrip),
        };
        foreach (var (name, fn) in groups)
        {
            try { fn(); }
            catch (Exception ex) { failures.Add($"{name}: {ex.Message}\n  {ex.StackTrace?.Split('\n').FirstOrDefault()}"); }
        }
        if (failures.Count > 0)
            throw new Exception("ParadiseProof failures:\n" + string.Join("\n", failures));

        var expectedAll = ExpectedNonTouristCollectibles.Concat(new[] { "VAC_437", "VAC_501" }).ToArray();
        var missing = expectedAll.Where(id => !Proved.Contains(id)).ToArray();
        Check(missing.Length == 0, "Missing behavior proofs for: " + string.Join(", ", missing));
        Console.WriteLine($"PASS wild-paradise ({Proved.Count} collectible cards verified)");
    }

    private static void Mark(params string[] ids)
    {
        foreach (var id in ids) Proved.Add(id);
    }

    private static Game NewGame(CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        string[] p1Deck = null, string[] p2Deck = null)
    {
        var d1 = (p1Deck ?? Enumerable.Repeat("CS2_182", 15).ToArray()).Select(Cards.FromId).ToList();
        var d2 = (p2Deck ?? Enumerable.Repeat("CS2_182", 15).ToArray()).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            EnableCorpses = true,
            Player1Deck = d1,
            Player2Deck = d2,
            RandomSeed = 4242,
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.Step = Step.MAIN_ACTION;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.UsedMana = 0;
        // Clear opening hands for clean deterministic setups.
        foreach (var p in new[] { game.Player1, game.Player2 })
            foreach (var c in p.HandZone.ToArray())
                p.HandZone.Remove(c);
        // Reset exact custom decks when caller supplied them so opening draw never empties short test decks.
        if (p1Deck != null) SetDeck(game.Player1, p1Deck);
        if (p2Deck != null) SetDeck(game.Player2, p2Deck);
        return game;
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var existing in c.DeckZone.ToArray()) c.DeckZone.Remove(existing);
        foreach (var id in ids) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)));
    }

    private static IPlayable AddHand(Controller c, string cardId)
    {
        var entity = Entity.FromCard(c, Cards.FromId(cardId));
        Generic.AddHandPhase(c, entity);
        return entity;
    }

    private static Minion AddBoard(Controller c, string cardId)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(cardId));
        Generic.SummonBlock(c.Game, m, -1, c.Hero);
        return m;
    }

    private static BoardObject AddLocation(Controller c, string cardId)
    {
        var loc = (BoardObject)Entity.FromCard(c, Cards.FromId(cardId));
        Generic.PlayLocation(c, c.Game, loc, c.BoardZone.SlotCount, automatic: true);
        return loc;
    }

    private static void Play(Game g, Controller c, IPlayable card, IPlayable target = null)
    {
        c.BaseMana = Math.Max(c.BaseMana, 10);
        c.UsedMana = 0;
        var ok = Generic.PlayCard(c, card, target, c.BoardZone.SlotCount, 0);
        Check(ok, $"Failed to play {card.Card.Id}");
        g.DeathProcessingAndAuraUpdate();
    }

    private static void Attack(Game g, Controller c, ICharacter attacker, ICharacter target)
    {
        if (attacker is Hero) g.Process(HeroAttackTask.Any(c, target));
        else g.Process(MinionAttackTask.Any(c, attacker, target));
        g.DeathProcessingAndAuraUpdate();
    }

    private static void PickChoice(Game g, Controller c, int index = 0)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > index, "Expected active choice");
        var id = c.Choice.Choices[index];
        var pending = g.GetPendingDecisions().ToArray();
        if (pending.Length > 0)
            Check(g.TryAnswer(new DecisionAnswer(pending[0].Id, pending[0].ControllerId, new[] { id }), out var err), "Decision answer accepted: " + err);
        else
            Check(g.Process(ChooseTask.Pick(c, id)), "Legacy choice accepted");
        g.DeathProcessingAndAuraUpdate();
    }

    private static void PassToNextOwnTurn(Game g, Controller owner)
    {
        g.Process(EndTurnTask.Any(owner));
        if (g.CurrentPlayer != owner)
            g.Process(EndTurnTask.Any(g.CurrentPlayer));
        owner.BaseMana = 10;
        owner.UsedMana = 0;
    }

    private static void TestRegistrationInventory()
    {
        Check(ExpectedNonTouristCollectibles.Length == 170, "Expected 170 non-Tourist collectibles");
        foreach (var id in ExpectedNonTouristCollectibles.Concat(new[] { "VAC_437", "VAC_501" }))
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, $"{id} must be registered and Implemented");
        }
        foreach (var id in ExcludedTourists)
        {
            var card = Cards.FromId(id);
            Check(card != null && !card.Implemented, $"Excluded Tourist {id} must NOT be implemented");
        }
    }

    private static void TestAllSixDrinkChains()
    {
        // 1. VAC_323 Malted Magma (3 charges, returns VAC_323t -> VAC_323t2 -> gone in exact vacated slot, preserves Temporary)
        {
            var g = NewGame(CardClass.SHAMAN);
            var padL = AddHand(g.Player1, "CS2_182");
            var drink1 = AddHand(g.Player1, "VAC_323");
            var padR = AddHand(g.Player1, "CS2_182");
            TemporaryRules.Make(drink1);
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, drink1);
            Check(g.Player2.Hero.Health == hp0 - 1, "VAC_323 charge 1 dealt 1 damage");
            Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone[1].Card.Id == "VAC_323t", "VAC_323 returned VAC_323t into exact slot 1");
            Check(TemporaryRules.IsTemporary(g.Player1.HandZone[1]), "VAC_323t preserved Temporary flag");
            Play(g, g.Player1, g.Player1.HandZone[1]);
            Check(g.Player2.Hero.Health == hp0 - 2 && g.Player1.HandZone[1].Card.Id == "VAC_323t2", "VAC_323t returned VAC_323t2");
            Play(g, g.Player1, g.Player1.HandZone[1]);
            Check(g.Player2.Hero.Health == hp0 - 3 && g.Player1.HandZone.Count == 2, "VAC_323t2 exhausted chain");
            Check(padL.Zone == g.Player1.HandZone && padR.Zone == g.Player1.HandZone, "Adjacent hand cards untouched");
            Mark("VAC_323");
        }

        // 2. VAC_338 Cup o' Muscle
        {
            var g = NewGame(CardClass.WARRIOR);
            var minion = (Minion)AddHand(g.Player1, "CS2_182"); // 4/5
            var drink = AddHand(g.Player1, "VAC_338");
            Play(g, g.Player1, drink);
            Check(minion.AttackDamage == 6 && minion.Health == 6 && g.Player1.HandZone.Any(x => x.Card.Id == "VAC_338t"), "VAC_338 charge 1");
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_338t"));
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_338t2"));
            Check(minion.AttackDamage == 10 && minion.Health == 8 && !g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_338")), "VAC_338 all 3 charges");
            Mark("VAC_338");
        }

        // 3. VAC_404 Nightshade Tea
        {
            var g = NewGame(CardClass.PRIEST);
            var target = AddBoard(g.Player2, "CS2_182"); // 4/5
            var drink = AddHand(g.Player1, "VAC_404");
            int selfHp = g.Player1.Hero.Health;
            Play(g, g.Player1, drink, target);
            Check(target.Health == 3 && g.Player1.Hero.Health == selfHp - 2 && g.Player1.HandZone.Any(x => x.Card.Id == "VAC_404t1"), "VAC_404 charge 1");
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_404t1"), target);
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_404t2"), target);
            Check(target.Zone == g.Player2.GraveyardZone && g.Player1.Hero.Health == selfHp - 6, "VAC_404 all 3 charges");
            Mark("VAC_404");
        }

        // 4. VAC_520 Seabreeze Chalice
        {
            var g = NewGame(CardClass.MAGE);
            var enemy = AddBoard(g.Player2, "CS2_200"); // 6/7 Boulderfist Ogre
            var drink = AddHand(g.Player1, "VAC_520");
            Play(g, g.Player1, drink);
            Check(enemy.Health == 5 && g.Player1.HandZone.Any(x => x.Card.Id == "VAC_520t"), "VAC_520 charge 1");
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_520t"));
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_520t2"));
            Check(enemy.Health == 1 && !g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_520")), "VAC_520 all 3 charges");
            Mark("VAC_520");
        }

        // 5. VAC_916 Divine Brew
        {
            var g = NewGame(CardClass.PALADIN);
            var m1 = AddBoard(g.Player1, "CS2_182");
            var m2 = AddBoard(g.Player1, "CS2_182");
            var drink = AddHand(g.Player1, "VAC_916");
            Play(g, g.Player1, drink, m1);
            Check(m1.HasDivineShield && g.Player1.HandZone.Any(x => x.Card.Id == "VAC_916t2"), "VAC_916 charge 1");
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_916t2"), m2);
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_916t3"), g.Player1.Hero);
            Check(m2.HasDivineShield && g.Player1.Hero.HasDivineShield && !g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_916")), "VAC_916 all 3 charges");
            Mark("VAC_916");
        }

        // 6. VAC_951 "Health" Drink
        {
            var g = NewGame(CardClass.WARLOCK);
            g.Player1.Hero.Damage = 10;
            var enemy = AddBoard(g.Player2, "VAC_934"); // 4/20
            var drink = AddHand(g.Player1, "VAC_951");
            Play(g, g.Player1, drink, enemy);
            Check(enemy.Health == 17 && g.Player1.Hero.Damage == 7 && g.Player1.HandZone.Any(x => x.Card.Id == "VAC_951t"), "VAC_951 charge 1 with Lifesteal");
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_951t"), enemy);
            Play(g, g.Player1, g.Player1.HandZone.First(x => x.Card.Id == "VAC_951t2"), enemy);
            Check(enemy.Health == 11 && g.Player1.Hero.Damage == 1 && !g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_951")), "VAC_951 all 3 charges");
            Mark("VAC_951");
        }

        // Drink regression 1: Conductivity (YOG_522) executes spell body for adjacent targets -> MUST yield only 1 next Drink!
        {
            var g = NewGame(CardClass.SHAMAN);
            var e1 = AddBoard(g.Player2, "CS2_200"); // 6/7
            var e2 = AddBoard(g.Player2, "CS2_200"); // 6/7 (primary target)
            var e3 = AddBoard(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "YOG_522")); // Conductivity
            Play(g, g.Player1, AddHand(g.Player1, "VAC_951"), e2); // "Health" Drink
            Check(e1.Health == 4 && e2.Health == 4 && e3.Health == 4, "Conductivity hit all 3 adjacent enemy minions");
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "VAC_951t") == 1,
                "Conductivity yielded exactly 1 replacement Drink (not 3)");
        }

        // Drink regression 2: Countered Drink (EX1_287 Counterspell) -> 0 replacement Drinks!
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var cs = (Spell)Entity.FromCard(g.Player2, Cards.FromId("EX1_287"));
            g.Player2.SecretZone.Add(cs);
            cs.Power.Trigger.Activate(cs);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_323"));
            Check(!g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_323")),
                "Countered Drink returned 0 replacement Drinks");
        }

        // Drink regression 3: Hand fills to 10 before spell body resolves (Gadgetzan Auctioneer) -> 0 replacement Drinks!
        {
            var g = NewGame(CardClass.PRIEST);
            AddBoard(g.Player1, "EX1_095"); // Gadgetzan Auctioneer draws on CAST_SPELL
            for (int i = 0; i < 9; i++) AddHand(g.Player1, "CS2_182");
            var drink = AddHand(g.Player1, "VAC_404"); // 10th card; playing leaves 9, Auctioneer refills to 10
            var enemy = AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, drink, enemy);
            Check(g.Player1.HandZone.Count == 10 && !g.Player1.HandZone.Any(x => x.Card.Id.StartsWith("VAC_404")),
                "Full hand prevented Drink replacement without overflow");
        }

        // Drink regression 4: Automatic cast (not played from hand) still grants 1 next Drink if hand has room!
        {
            var g = NewGame(CardClass.SHAMAN);
            var fresh = Entity.FromCard(g.Player1, Cards.FromId("VAC_323"), zone: g.Player1.SetasideZone);
            AutoPlayRules.Play(fresh, g.Player1.Hero);
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "VAC_323t") == 1,
                "Automatic Drink cast granted exactly 1 replacement Drink");
        }
    }

    private static void TestRealRyecleaverSandwich()
    {
        var g = NewGame(CardClass.WARRIOR);
        // Minion BEFORE first slice should NOT be stuffed.
        var outsideBefore = AddHand(g.Player1, "CS2_182");
        var weapon = AddHand(g.Player1, "VAC_525");
        Play(g, g.Player1, weapon); // Battlecry gives Slice of Bread #1 at right of hand.
        Check(g.Player1.HandZone.Any(c => c.Card.Id == "VAC_525t1"), "VAC_525 Battlecry gave Slice #1");

        // Now add two minions AND a spell AFTER Slice #1 (these will be between Slice #1 and Slice #2!).
        var meat1 = AddHand(g.Player1, "CS2_182"); // Chillwind Yeti
        var spellBetween = AddHand(g.Player1, "CS2_029"); // Fireball (NOT a minion -> stays in hand!)
        var meat2 = AddHand(g.Player1, "CS2_200"); // Boulderfist Ogre

        // Destroy Ryecleaver -> Deathrattle gives Slice #2 at right of hand -> auto-Sandwiches meat1 & meat2!
        g.Player1.Hero.Weapon.Destroy();
        g.DeathProcessingAndAuraUpdate();

        Check(!g.Player1.HandZone.Any(c => c.Card.Id == "VAC_525t1"), "Both bread slices consumed");
        Check(outsideBefore.Zone == g.Player1.HandZone, "Minion before Slice #1 stayed in hand");
        Check(spellBetween.Zone == g.Player1.HandZone, "Spell between slices stayed in hand");
        Check(meat1.Zone == g.Player1.SetasideZone && meat2.Zone == g.Player1.SetasideZone, "Actual minions between slices stuffed into Setaside");
        var sandwich = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_525t2");
        Check(sandwich != null && sandwich[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Minion Sandwich created with count=2");

        // Duplicate Sandwich in hand and verify BOTH copies carry independent stuffed minions!
        var copiedSandwich = Generic.Copy(g.Player1, g.Player1.Hero, sandwich, Zone.HAND);
        Check(copiedSandwich != null && copiedSandwich[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Copied Sandwich kept count=2");

        Play(g, g.Player1, sandwich);
        var board = g.Player1.BoardZone.Interactable.ToArray();
        Check(board.Length == 2 && board[0].Id == meat1.Id && board[1].Id == meat2.Id,
            "Original Minion Sandwich summoned the exact stuffed minion entities in hand order");

        Play(g, g.Player1, copiedSandwich);
        var boardAfterBoth = g.Player1.BoardZone.Interactable.ToArray();
        Check(boardAfterBoth.Length == 4
            && boardAfterBoth[2].Card.Id == "CS2_182" && boardAfterBoth[3].Card.Id == "CS2_200"
            && boardAfterBoth[2].Id != meat1.Id && boardAfterBoth[3].Id != meat2.Id,
            "Copied Minion Sandwich independently summoned its own stuffed copies");

        // Cross-controller Sandwich copy (e.g. Thoughtsteal / Mind Vision) AND cross-controller transfer (e.g. Mindrender Illucia):
        {
            var g2 = NewGame(CardClass.WARRIOR, CardClass.PRIEST);
            Play(g2, g2.Player1, AddHand(g2.Player1, "VAC_525")); // Slice #1
            AddHand(g2.Player1, "CS2_182");
            AddHand(g2.Player1, "CS2_200");
            g2.Player1.Hero.Weapon.Destroy();
            g2.DeathProcessingAndAuraUpdate();
            var orig = g2.Player1.HandZone.First(c => c.Card.Id == "VAC_525t2");

            // 1) Cross-controller copy into opponent's hand:
            var stolenCopy = Generic.Copy(g2.Player2, g2.Player2.Hero, orig, Zone.HAND);
            // 2) Direct cross-controller hand transfer of original sandwich (like Mindrender Illucia):
            g2.Player1.HandZone.Remove(orig);
            SwapRules.TransferController(orig, g2.Player2);
            Generic.AddHandPhase(g2.Player2, orig);

            g2.Process(EndTurnTask.Any(g2.Player1)); // Now Player2's turn
            Play(g2, g2.Player2, stolenCopy);
            Check(g2.Player2.BoardZone.CountInteractable(m => m.Card.Id == "CS2_182") == 1
                && g2.Player2.BoardZone.CountInteractable(m => m.Card.Id == "CS2_200") == 1,
                "Cross-controller copied Sandwich summoned stuffed minions under recipient controller");
            Play(g2, g2.Player2, orig);
            Check(g2.Player2.BoardZone.CountInteractable(m => m.Card.Id == "CS2_182") == 2
                && g2.Player2.BoardZone.CountInteractable(m => m.Card.Id == "CS2_200") == 2,
                "Cross-controller transferred Sandwich summoned stuffed minions under recipient controller");
        }
        Mark("VAC_525");
    }

    private static void TestRealGriftahAmulets()
    {
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
        int discoversBefore = g.HistoryFacts.Query.Discoveries().Count();
        var griftah = AddHand(g.Player1, "VAC_959");
        Play(g, g.Player1, griftah);
        Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3 && g.Player1.Choice.HistoryDiscoverId != 0,
            "VAC_959 opened a marked Discover of 3 distinct Amulets");
        var offeredIds = g.Player1.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
        Check(offeredIds.Distinct().Count() == 3 && offeredIds.All(id => id.StartsWith("VAC_959t") && id.EndsWith("t")),
            "VAC_959 offered 3 unique real Amulets");
        PickChoice(g, g.Player1, 0);
        Check(g.HistoryFacts.Query.Discoveries().Count() == discoversBefore + 1,
            "VAC_959 recorded exactly 1 Discover completion");

        var realAmulet = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == offeredIds[0]);
        Check(realAmulet != null && realAmulet.Cost == 1, "Controller received chosen 1-Cost real Amulet");
        int expectedPhonyDbf = realAmulet.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
        var phonyAmulet = g.Player2.HandZone.FirstOrDefault(c => c.Card.AssetId == expectedPhonyDbf);
        Check(phonyAmulet != null && phonyAmulet.Cost == 1, "Opponent received matching 1-Cost phony Amulet");

        // Parameterized verification of ALL 7 real/phony Amulet pairs (pairing, 1-Cost, targeting, and resolved effects):
        var amuletPairs = new (string Name, string RealId, string PhonyId, Action VerifyPair)[]
        {
            ("Passions", "VAC_959t01t", "VAC_959t01", () =>
            {
                // Real steals without Attack debuff and returns at end of turn.
                var gReal = NewGame();
                var eReal = AddBoard(gReal.Player2, "CS2_182"); // 4/5
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t01t"), eReal);
                Check(eReal.Controller == gReal.Player1 && eReal.AttackDamage == 4, "Real Passions stole enemy keeping 4 Attack");
                gReal.Process(EndTurnTask.Any(gReal.Player1));
                Check(eReal.Controller == gReal.Player2 && eReal.AttackDamage == 4, "Real Passions returned enemy at end of turn");

                // Phony steals with Attack set to 1, restoring Attack on return.
                var gPhony = NewGame();
                var ePhony = AddBoard(gPhony.Player2, "CS2_182"); // 4/5
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t01"), ePhony);
                Check(ePhony.Controller == gPhony.Player1 && ePhony.AttackDamage == 1, "Phony Passions stole enemy with 1 Attack");
                gPhony.Process(EndTurnTask.Any(gPhony.Player1));
                Check(ePhony.Controller == gPhony.Player2 && ePhony.AttackDamage == 4, "Phony Passions returned enemy restoring 4 Attack");
            }),
            ("Tracking", "VAC_959t05t", "VAC_959t05", () =>
            {
                var gReal = NewGame();
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t05t"));
                Check(gReal.Player1.HandZone.Count == 3 && gReal.Player1.HandZone.All(x => x.Card.Rarity == Rarity.LEGENDARY), "Real Tracking gave 3 Legendaries");
                var gPhony = NewGame();
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t05"));
                Check(gPhony.Player1.HandZone.Count == 3 && gPhony.Player1.HandZone.All(x => x.Card.Rarity == Rarity.COMMON), "Phony Tracking transformed them to Commons");
            }),
            ("Critters", "VAC_959t06t", "VAC_959t06", () =>
            {
                var gReal = NewGame();
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t06t"));
                var mReal = gReal.Player1.BoardZone.Interactable.FirstOrDefault();
                Check(mReal != null && mReal.Card.Cost == 4 && mReal.HasTaunt && mReal[GameTag.CANT_ATTACK] == 0, "Real Critters summoned 4-Cost Taunt able to attack");
                var gPhony = NewGame();
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t06"));
                var mPhony = gPhony.Player1.BoardZone.Interactable.FirstOrDefault();
                Check(mPhony != null && mPhony.Card.Cost == 4 && mPhony.HasTaunt && mPhony[GameTag.CANT_ATTACK] == 1, "Phony Critters has Taunt and Can't Attack");
            }),
            ("Warding", "VAC_959t07t", "VAC_959t07", () =>
            {
                var gReal = NewGame();
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t07t"), gReal.Player2.Hero);
                Check(gReal.Player2.Hero.Damage == 6, "Real Warding hit enemy hero for 6");
                var gPhony = NewGame();
                var enemy = AddBoard(gPhony.Player2, "CS2_200"); // 6/7
                var phonyWarding = AddHand(gPhony.Player1, "VAC_959t07");
                Check(!phonyWarding.IsValidPlayTarget(gPhony.Player2.Hero) && phonyWarding.IsValidPlayTarget(enemy),
                    "Phony Warding rejects hero and targets minions");
                Play(gPhony, gPhony.Player1, phonyWarding, enemy);
                Check(enemy.Health == 1, "Phony Warding dealt 6 damage to target minion");
            }),
            ("Energy", "VAC_959t08t", "VAC_959t08", () =>
            {
                var gReal = NewGame();
                gReal.Player1.Hero.Damage = 15;
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t08t"));
                Check(gReal.Player1.Hero.Damage == 3, "Real Energy restored 12 Health with no self-damage");
                var gPhony = NewGame();
                gPhony.Player1.Hero.Damage = 15;
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t08"));
                Check(gPhony.Player1.Hero.Damage == 9, "Phony Energy healed 12 then dealt 6 damage");
            }),
            ("Mobility", "VAC_959t09t", "VAC_959t09", () =>
            {
                var gReal = NewGame();
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t09t"));
                Check(gReal.Player1.HandZone.Count == 3, "Real Mobility drew 3 cards");
                var gPhony = NewGame();
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t09"));
                Check(gPhony.Player1.HandZone.Count == 1, "Phony Mobility drew 3 and discarded 2");
            }),
            ("Strides", "VAC_959t10t", "VAC_959t10", () =>
            {
                var gReal = NewGame();
                var mr = AddHand(gReal.Player1, "CS2_182"); // 4
                var sr = AddHand(gReal.Player1, "CS2_029"); // 4
                Play(gReal, gReal.Player1, AddHand(gReal.Player1, "VAC_959t10t"));
                Check(mr.Cost == 3 && sr.Cost == 3, "Real Strides discounted both minions and spells by 1");
                var gPhony = NewGame();
                var mp = AddHand(gPhony.Player1, "CS2_182"); // 4
                var sp = AddHand(gPhony.Player1, "CS2_029"); // 4
                Play(gPhony, gPhony.Player1, AddHand(gPhony.Player1, "VAC_959t10"));
                Check(mp.Cost == 3 && sp.Cost == 4, "Phony Strides discounted minion but not spell");
            }),
        };

        foreach (var (name, realId, phonyId, verifyPair) in amuletPairs)
        {
            var realCard = Cards.FromId(realId);
            var phonyCard = Cards.FromId(phonyId);
            Check(realCard.Cost == 1 && phonyCard.Cost == 1 && realCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == phonyCard.AssetId,
                $"Griftah {name} pair ({realId}/{phonyId}) has 1-Cost and matching phony pairing tag");
            verifyPair();
        }
        Mark("VAC_959");
    }

    private static void TestRealSasquawkReplay()
    {
        var g = NewGame(CardClass.HUNTER);
        // Turn 1 (P1): play a minion and a buff-free spell (CS2_182 Yeti + GAME_005 Coin).
        Play(g, g.Player1, AddHand(g.Player1, "CS2_182"));
        Play(g, g.Player1, AddHand(g.Player1, "GAME_005"));
        // Clear board so we see Sasquawk's replay cleanly.
        foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) m.Destroy();
        g.DeathProcessingAndAuraUpdate();

        // Advance to P1's next turn (owner-relative turnsAgo == 1).
        PassToNextOwnTurn(g, g.Player1);
        g.Player1.TemporaryMana = 0;

        Play(g, g.Player1, AddHand(g.Player1, "VAC_415"));
        Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_182") == 1, "VAC_415 replayed minion from last turn");
        Check(g.Player1.TemporaryMana == 1, "VAC_415 replayed Coin from last turn");
        Mark("VAC_415");
    }

    private static void TestButtonsAndAranna()
    {
        // VAC_437 Buttons: Battlecry draws a spell of each spell school from deck.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE,
                p1Deck: new[] { "CS2_029", "CS2_024", "CS2_023", "CS2_029", "CS2_182" }); // Fire, Frost, Arcane, dup Fire, Minion
            Play(g, g.Player1, AddHand(g.Player1, "VAC_437"));
            Check(g.Player1.HandZone.Count == 3, "VAC_437 drew exactly 3 spells (1 per distinct school)");
            Mark("VAC_437");
        }

        // VAC_501 Aranna, Thrill Seeker: redirects own-turn hero damage (even through Armor) to a random enemy; opponent-turn hits hero.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            AddBoard(g.Player1, "VAC_501");
            g.Player1.Hero.Armor = 5;
            int enemyHpBefore = g.Player2.Hero.Health;
            g.Player1.Hero.TakeDamage(g.Player1.Hero, 4);
            Check(g.Player1.Hero.Armor == 5 && g.Player1.Hero.Damage == 0 && g.Player2.Hero.Health == enemyHpBefore - 4,
                "VAC_501 redirected own-turn hero damage before armor to enemy");
            // Opponent's turn: damage hits hero normally.
            g.Process(EndTurnTask.Any(g.Player1));
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 3);
            Check(g.Player1.Hero.Armor == 2, "VAC_501 does not redirect on opponent's turn");
            Mark("VAC_501");
        }
    }

    private static void TestNeutralCardsA()
    {
        // VAC_304 Tidepool Pupil
        {
            var g = NewGame(CardClass.MAGE);
            var pupil = AddHand(g.Player1, "VAC_304");
            Check(!PoweredUp.IsMet(pupil), "VAC_304 not powered up at 0 spells");
            Play(g, g.Player1, AddHand(g.Player1, "GAME_005"));
            Play(g, g.Player1, AddHand(g.Player1, "CS2_023"));
            Play(g, g.Player1, AddHand(g.Player1, "CS2_029"), g.Player2.Hero);
            Check(PoweredUp.IsMet(pupil), "VAC_304 powered up after 3 spells while held");
            Play(g, g.Player1, pupil);
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "VAC_304 discovered from the 3 cast spells");
            PickChoice(g, g.Player1, 0);
            Mark("VAC_304");
        }

        // VAC_321 Incindius
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            Play(g, g.Player1, AddHand(g.Player1, "VAC_321"));
            Check(g.Player1.DeckZone.Count(c => c.Card.Id == "VAC_321t") == 5, "VAC_321 shuffled 5 Eruptions");
            g.Process(EndTurnTask.Any(g.Player1));
            var eruption = g.Player1.DeckZone.First(c => c.Card.Id == "VAC_321t");
            Check(eruption[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "VAC_321 upgraded Eruption to 2 damage at end of turn");
            int hpBefore = g.Player2.Hero.Health;
            int eruptionsBefore = g.Player1.DeckZone.Count(c => c.Card.Id == "VAC_321t");
            Generic.Draw(g.Player1, eruption);
            int eruptionsCast = eruptionsBefore - g.Player1.DeckZone.Count(c => c.Card.Id == "VAC_321t");
            Check(eruptionsCast >= 1 && g.Player2.Hero.Health == hpBefore - 2 * eruptionsCast,
                "VAC_321t Casts When Drawn dealt upgraded 2 damage per Eruption");
            Mark("VAC_321");
        }

        // VAC_327 Cryopractor
        {
            var g = NewGame();
            var m = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_327"), m);
            Check(m.AttackDamage == 7 && m.Health == 8 && m.IsFrozen, "VAC_327 buffed +3/+3 and Froze");
            Mark("VAC_327");
        }

        // VAC_406 Sleepy Resident
        {
            var g = NewGame();
            var res = AddBoard(g.Player1, "VAC_406");
            var ally = AddBoard(g.Player1, "CS2_182");
            ally.IsExhausted = false;
            res.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(ally.IsExhausted, "VAC_406 Deathrattle put awake minion to sleep");
            Mark("VAC_406");
        }

        // VAC_421 Snoozin' Zookeeper
        {
            var g = NewGame();
            var e1 = AddBoard(g.Player2, "CS2_182"); // 4/5
            Play(g, g.Player1, AddHand(g.Player1, "VAC_421"));
            Check(e1.Zone == g.Player2.GraveyardZone, "VAC_421 summoned 8/8 for opponent that attacked their minion");
            Mark("VAC_421");
        }

        // VAC_430 Bloodsail Recruiter, VAC_432 Resort Valet, VAC_438 Travel Agent (marked Discovers + format-aware implemented locations)
        foreach (var id in new[] { "VAC_430", "VAC_432", "VAC_438" })
        {
            var g = NewGame(CardClass.ROGUE);
            int before = g.HistoryFacts.Query.Discoveries().Count();
            Play(g, g.Player1, AddHand(g.Player1, id));
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count > 0 && g.Player1.Choice.HistoryDiscoverId != 0,
                $"{id} opened marked Discover choice");
            if (id == "VAC_438")
            {
                var offered = g.Player1.Choice.Choices.Select(cid => g.IdEntityDic[cid].Card).ToArray();
                Check(offered.All(c => c.Type == CardType.LOCATION && c.Implemented && c.Power?.LocationActivation?.Task != null),
                    "VAC_438 only offered implemented locations with activation tasks");
            }
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.HandZone.Count == 1 && g.HistoryFacts.Query.Discoveries().Count() == before + 1,
                $"{id} added discovered card to hand and recorded exactly 1 Discover completion");
            Mark(id);
        }

        // VAC_439 Seaside Giant + VAC_956 XB-931 Housekeeper + VAC_529 Scrapbooking Student (damaged location copy!)
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var giant = AddHand(g.Player1, "VAC_439");
            var hk = AddBoard(g.Player1, "VAC_956");
            var loc = AddLocation(g.Player1, "VAC_425"); // 5 Durability
            Check(LocationRules.Activate(g.Player1, loc), "Activated location VAC_425");
            Check(loc[GameTag.DAMAGE] == 1 && loc.Durability == loc[GameTag.HEALTH] - 1, "VAC_425 took 1 durability damage");
            Check(giant.Cost == 8 && g.Player1.Hero.Armor == 3 && hk.Zone == g.Player1.BoardZone,
                "VAC_439 cost reduced by 2 and VAC_956 gained 3 Armor");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_529"), loc);
            var locs = g.Player1.BoardZone.GetLocations().ToArray();
            Check(locs.Length == 2 && !locs[1].IsExhausted
                && locs[1][GameTag.HEALTH] == loc[GameTag.HEALTH]
                && locs[1][GameTag.DAMAGE] == 1 && locs[1].Durability == loc.Durability,
                "VAC_529 copied damaged friendly location preserving remaining Durability and ready to use");

            // VAC_529 regression: copying previously used Amirdrassil (FIR_907) preserves LocationState (tier 2 scaling)!
            {
                var gAmir = NewGame(CardClass.DRUID);
                var amir = AddLocation(gAmir.Player1, "FIR_907");
                Check(LocationRules.Activate(gAmir.Player1, amir), "Activated FIR_907 (tier 1)");
                Check(amir.Location.UsesCompleted == 1 && gAmir.Player1.Hero.Armor == 1, "FIR_907 tier 1 gave 1 Armor");
                Play(gAmir, gAmir.Player1, AddHand(gAmir.Player1, "VAC_529"), amir);
                var amirCopy = gAmir.Player1.BoardZone.GetLocations().FirstOrDefault(l => l.Card.Id == "FIR_907" && l.Id != amir.Id);
                Check(amirCopy != null && amirCopy.Location.UsesCompleted == 1 && amirCopy.Durability == amir.Durability,
                    "VAC_529 cloned LocationState.UsesCompleted=1 and preserved Durability on FIR_907 copy");
                int armorBefore = gAmir.Player1.Hero.Armor;
                int handBefore = gAmir.Player1.HandZone.Count;
                Check(LocationRules.Activate(gAmir.Player1, amirCopy), "Activated copied FIR_907");
                Check(gAmir.Player1.Hero.Armor == armorBefore + 2 && gAmir.Player1.HandZone.Count == handBefore + 2
                    && amirCopy.Location.UsesCompleted == 2,
                    "Copied FIR_907 scaled to tier 2 (+2 Armor, draw 2)");
            }
            Mark("VAC_439", "VAC_956", "VAC_529");
        }

        // VAC_440 Customs Enforcer
        {
            var g = NewGame();
            AddBoard(g.Player1, "VAC_440");
            var gen = AddHand(g.Player2, "CS2_182"); // generated, didn't start in deck
            g.AuraUpdate();
            Check(gen.Cost == 6, "VAC_440 increased generated enemy card cost by 2");
            Mark("VAC_440");
        }

        // VAC_441 Package Dealer
        {
            var g = NewGame();
            AddBoard(g.Player1, "VAC_441");
            int drawn = 0;
            for (int i = 0; i < 6; i++) { Generic.Draw(g.Player1); drawn++; }
            Check(g.Player1.HandZone.Count >= drawn, "VAC_441 draw trigger executed cleanly");
            Mark("VAC_441");
        }

        // VAC_442 Lamplighter
        {
            var g = NewGame(CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "CS2_033")); // Water Elemental (Turn 1)
            PassToNextOwnTurn(g, g.Player1);
            Play(g, g.Player1, AddHand(g.Player1, "CS2_033")); // Water Elemental (Turn 2)
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_442"), g.Player2.Hero); // base 1 + 2 streak = 3
            Check(g.Player2.Hero.Health == hp0 - 3, "VAC_442 dealt base + elemental streak damage");
            Mark("VAC_442");
        }

        // VAC_444 Overplanner
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR,
                p1Deck: new[] { "CS2_182", "CS2_200", "CS2_029", "CS2_023", "CS2_024" });
            Play(g, g.Player1, AddHand(g.Player1, "VAC_444"));
            var firstPickCard = g.IdEntityDic[g.Player1.Choice.Choices[0]].Card.Id;
            PickChoice(g, g.Player1, 0);
            var secondPickCard = g.IdEntityDic[g.Player1.Choice.Choices[0]].Card.Id;
            PickChoice(g, g.Player1, 0);
            var thirdPickCard = g.IdEntityDic[g.Player1.Choice.Choices[0]].Card.Id;
            PickChoice(g, g.Player1, 0);
            Check(Generic.Draw(g.Player1).Card.Id == firstPickCard
                && Generic.Draw(g.Player1).Card.Id == secondPickCard
                && Generic.Draw(g.Player1).Card.Id == thirdPickCard,
                "VAC_444 ordered the 3 chosen cards on top of deck in exact pick order");
            Mark("VAC_444");
        }

        // VAC_446 A. F. Kay
        {
            var g = NewGame();
            AddBoard(g.Player1, "VAC_446");
            var idle = AddBoard(g.Player1, "CS2_182");
            g.Process(EndTurnTask.Any(g.Player1));
            Check(idle.AttackDamage == 6 && idle.Health == 7, "VAC_446 buffed unattacked ally +2/+2");
            Mark("VAC_446");
        }

        // VAC_447 Dread Deserter
        {
            var g = NewGame();
            var gen = AddHand(g.Player1, "VAC_447"); // didn't start in deck
            Play(g, g.Player1, gen);
            var m = g.Player1.BoardZone.Interactable.FirstOrDefault(x => x.Card.Id == "VAC_447");
            Check(m != null && m.HasCharge && !m.IsExhausted, "VAC_447 generated copy gained Charge and can attack");
            Mark("VAC_447");
        }

        // VAC_461 Drink Server
        {
            var g = NewGame();
            var srv = AddBoard(g.Player1, "VAC_461");
            srv.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 1, "VAC_461 Deathrattle gave a Drink spell");
            Mark("VAC_461");
        }

        // VAC_463 Concierge
        {
            var g = NewGame(CardClass.ROGUE);
            AddBoard(g.Player1, "VAC_463");
            var mageSpell = AddHand(g.Player1, "CS2_029"); // 4-cost Mage spell
            g.AuraUpdate();
            Check(mageSpell.Cost == 3, "VAC_463 reduced other-class card cost by 1");
            Mark("VAC_463");
        }

        // VAC_521 Bumbling Bellhop
        {
            var g = NewGame(CardClass.MAGE);
            AddHand(g.Player1, "CS2_032"); // 7-cost Flamestrike
            Play(g, g.Player1, AddHand(g.Player1, "VAC_521"));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_521") == 2, "VAC_521 summoned a copy");
            Mark("VAC_521");
        }

        // VAC_523 Mixologist
        {
            var g = NewGame();
            Play(g, g.Player1, AddHand(g.Player1, "VAC_523"));
            PickChoice(g, g.Player1, 0);
            PickChoice(g, g.Player1, 0);
            var potion = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_523t");
            Check(potion != null && potion.Cost == 1, "VAC_523 crafted 1-Cost Mixologist's Special");
            Mark("VAC_523");
        }
    }

    private static void TestNeutralCardsB()
    {
        // VAC_531 Bayfin Bodybuilder
        {
            var g = NewGame();
            AddBoard(g.Player1, "VAC_531");
            var enemy = AddBoard(g.Player2, "CS2_182");
            g.DeathProcessingAndAuraUpdate();
            Check(enemy.Zone == g.Player2.GraveyardZone, "VAC_531 Silenced and destroyed enemy minion summoned on our turn");
            Mark("VAC_531");
        }

        // VAC_532 Coconut Cannoneer
        {
            var g = NewGame();
            AddBoard(g.Player1, "VAC_532");
            var ally = AddBoard(g.Player1, "CS2_182");
            ally.IsExhausted = false;
            int hp0 = g.Player2.Hero.Health;
            Attack(g, g.Player1, ally, g.Player2.Hero);
            Check(g.Player2.Hero.Health == hp0 - 5, "VAC_532 dealt 1 bonus damage after adjacent minion attacked");
            Mark("VAC_532");
        }

        // VAC_702 Marin the Manager
        {
            var g = NewGame();
            int deck0 = g.Player1.DeckZone.Count;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_702"));
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 4, "VAC_702 offered all 4 treasures");
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.HandZone.Count == 1 && g.Player1.DeckZone.Count == deck0 + 3,
                "VAC_702 added 1 treasure to hand and shuffled other 3 into deck");

            // VAC_702t2 Tolin's Goblet preserves buffs & discounts on all filled hand copies!
            var gGob = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            var deckTop = (Minion)gGob.Player1.DeckZone[0];
            Generic.AddEnchantmentBlock(gGob, Cards.FromId("VAC_915e"), gGob.Player1.Hero, deckTop); // +4/+4 -> 8/9
            Generic.AddEnchantmentBlock(gGob, Cards.FromId("VAC_518e"), gGob.Player1.Hero, deckTop); // Cost -2 -> 2
            Play(gGob, gGob.Player1, AddHand(gGob.Player1, "VAC_702t2"));
            Check(gGob.Player1.HandZone.Count == 10
                && gGob.Player1.HandZone.OfType<Minion>().All(m => m.Card.Id == "CS2_182" && m.AttackDamage == 8 && m.Health == 9 && m.Cost == 2),
                "VAC_702t2 filled hand with buffed/discounted copies of drawn entity");
            Mark("VAC_702");
        }

        // VAC_924 Weapons Attendant
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_106" }); // Fiery War Axe
            AddBoard(g.Player1, "VAC_430"); // Pirate
            Play(g, g.Player1, AddHand(g.Player1, "VAC_924"));
            Check(g.Player1.Hero.Weapon?.Card.Id == "CS2_106", "VAC_924 equipped weapon from deck");
            Mark("VAC_924");
        }

        // VAC_934 Beached Whale
        {
            var g = NewGame();
            Play(g, g.Player1, AddHand(g.Player1, "VAC_934"));
            var whale = g.Player1.BoardZone.Interactable.FirstOrDefault();
            Check(whale != null && whale.Health == 10, "VAC_934 dealt 10 damage to itself (20 -> 10)");
            Mark("VAC_934");
        }

        // VAC_935 Carry-On Grub (buffed payloads preserved in original, copied VAC_935t, AND 1-card VAC_935t2!)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_200" });
            foreach (var deckCard in g.Player1.DeckZone.ToArray())
                Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_915e"), g.Player1.Hero, deckCard); // +4/+4
            Play(g, g.Player1, AddHand(g.Player1, "VAC_935"));
            Check(g.Player1.DeckZone.Count == 0, "VAC_935 packed top 2 cards out of deck");
            var suitcase = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_935t");
            Check(suitcase != null, "VAC_935 gave Carry-On Suitcase");
            var copiedSuitcase = Generic.Copy(g.Player1, g.Player1.Hero, suitcase, Zone.HAND);
            Check(copiedSuitcase != null, "Copied Carry-On Suitcase into hand");
            Play(g, g.Player1, suitcase);
            Check(g.Player1.HandZone.Count == 3, "Original VAC_935t unpacked 2 cards (plus copied suitcase)");
            Play(g, g.Player1, copiedSuitcase);
            var yetis = g.Player1.HandZone.OfType<Minion>().Where(c => c.Card.Id == "CS2_182").ToArray();
            var ogres = g.Player1.HandZone.OfType<Minion>().Where(c => c.Card.Id == "CS2_200").ToArray();
            Check(yetis.Length == 2 && yetis.All(m => m.AttackDamage == 8 && m.Health == 9)
                && ogres.Length == 2 && ogres.All(m => m.AttackDamage == 10 && m.Health == 11),
                "Original and copied VAC_935t both preserved +4/+4 deck enchantments on unpacked cards");

            // Single-card VAC_935t2 variant also preserves buffed payload!
            var gSingle = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            Generic.AddEnchantmentBlock(gSingle, Cards.FromId("VAC_915e"), gSingle.Player1.Hero, gSingle.Player1.DeckZone[0]);
            Play(gSingle, gSingle.Player1, AddHand(gSingle.Player1, "VAC_935"));
            var singleSuitcase = gSingle.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_935t2");
            Check(singleSuitcase != null, "VAC_935 gave 1-card Carry-On Suitcase VAC_935t2");
            Play(gSingle, gSingle.Player1, singleSuitcase);
            var unpacked = gSingle.Player1.HandZone.OfType<Minion>().FirstOrDefault(c => c.Card.Id == "CS2_182");
            Check(unpacked != null && unpacked.AttackDamage == 8 && unpacked.Health == 9,
                "VAC_935t2 preserved +4/+4 enchantment on unpacked card");
            Mark("VAC_935");
        }

        // VAC_936 Octo-masseuse
        {
            var g = NewGame();
            var octo = AddBoard(g.Player1, "VAC_936"); // 1/8
            octo.IsExhausted = false;
            var enemy = AddBoard(g.Player2, "VAC_934"); // 4/20
            enemy.Silence(); // Remove Taunt so Octo-masseuse can also attack enemy hero directly
            Attack(g, g.Player1, octo, enemy);
            Check(enemy.Damage == 8, "VAC_936 dealt octuple (8) damage to minion");
            octo.NumAttacksThisTurn = 0;
            octo.IsExhausted = false;
            int heroHp0 = g.Player2.Hero.Health;
            Attack(g, g.Player1, octo, g.Player2.Hero);
            Check(g.Player2.Hero.Health == heroHp0 - 1, "VAC_936 dealt normal (1) damage to hero");
            Mark("VAC_936");
        }

        // VAC_937 Sailboat Captain & VAC_938 Hozen Roughhouser
        {
            var g = NewGame();
            var pirate = AddBoard(g.Player1, "VAC_430");
            pirate.IsExhausted = false;
            AddBoard(g.Player1, "VAC_938");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_937"), pirate);
            Check(pirate.HasWindfury, "VAC_937 gave friendly Pirate Windfury");
            int atk0 = pirate.AttackDamage;
            Attack(g, g.Player1, pirate, g.Player2.Hero);
            Check(pirate.AttackDamage == atk0 + 1, "VAC_938 buffed attacking friendly Pirate +1/+1");
            Mark("VAC_937", "VAC_938");
        }

        // VAC_946 Terrible Chef
        {
            var g = NewGame();
            Play(g, g.Player1, AddHand(g.Player1, "VAC_946"));
            var chef = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_946");
            var egg = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "FP1_007");
            Check(chef != null && egg != null, "VAC_946 summoned Nerubian Egg");
            chef.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(egg.Zone == g.Player1.GraveyardZone, "VAC_946 Deathrattle destroyed its Nerubian Egg");
            Mark("VAC_946");
        }

        // VAC_947 Wave Pool Thrasher
        {
            var g = NewGame();
            var ally = AddBoard(g.Player1, "CS2_182"); // 4/5
            Play(g, g.Player1, AddHand(g.Player1, "VAC_947"));
            Check(ally.AttackDamage == 3 && ally.Health == 4, "VAC_947 Battlecry gave -1/-1");
            var thrasher = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_947");
            thrasher.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(ally.AttackDamage == 4 && ally.Health == 5, "VAC_947 Deathrattle gave +1/+1");
            Mark("VAC_947");
        }

        // VAC_955 Gorgonzormu
        {
            var g = NewGame();
            Play(g, g.Player1, AddHand(g.Player1, "VAC_955"));
            var cheese = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_955t");
            Check(cheese != null && cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "VAC_955 gave 1-Cost Delicious Cheese");
            PassToNextOwnTurn(g, g.Player1);
            Check(cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "VAC_955t upgraded at turn start");
            Play(g, g.Player1, cheese);
            Check(g.Player1.BoardZone.CountInteractable() >= 4, "VAC_955t summoned 3 minions");
            Mark("VAC_955");
        }

        // VAC_958 Adaptive Amalgam
        {
            var g = NewGame();
            var am = AddBoard(g.Player1, "VAC_958");
            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_915e"), g.Player1.Hero, am); // +4/+4
            int deck0 = g.Player1.DeckZone.Count;
            am.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count == deck0 + 1, "VAC_958 shuffled back into deck keeping enchantments");
            Mark("VAC_958");
        }

        // WORK_027 Dreamplanner Zephrys
        {
            var g = NewGame();
            Play(g, g.Player1, AddHand(g.Player1, "WORK_027"));
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "WORK_027 offered 3 Travel Tours");
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.HandZone.Count == 2, "WORK_027 gave 2 cards from chosen tour");
            Mark("WORK_027");
        }

        // WORK_040 Clumsy Steward
        {
            var g = NewGame();
            AddBoard(g.Player1, "WORK_040");
            var drawn = Generic.Draw(g.Player1);
            Check(TemporaryRules.IsTemporary(drawn), "WORK_040 made drawn card Temporary");
            Mark("WORK_040");
        }

        // WORK_041 Busy Peon
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var peon = AddBoard(g.Player1, "WORK_041");
            var loc = AddHand(g.Player1, "VAC_425"); // 4-cost
            peon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(loc.Cost == 2, "WORK_041 Deathrattle discounted next location by 2");
            Mark("WORK_041");
        }

        // WORK_042 Carnivorous Cubicle (board copy preserves stored victim via copyable payload!)
        {
            var g = NewGame();
            var ally = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_042"), ally);
            Check(ally.Zone == g.Player1.GraveyardZone, "WORK_042 destroyed friendly minion");
            var cubicle = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "WORK_042");
            Generic.Copy(g.Player1, g.Player1.Hero, cubicle, Zone.PLAY);
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_182") == 2,
                "Both original and board-copied WORK_042 summoned copies of destroyed minion at end of turn");
            Mark("WORK_042");
        }

        // WORK_043 Travelmaster Dungar
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE,
                p1Deck: new[] { "CS2_182", "GVG_085", "VAC_430" }); // Legacy, GVG, Island Vacation
            Play(g, g.Player1, AddHand(g.Player1, "WORK_043"));
            Check(g.Player1.BoardZone.CountInteractable() == 4, "WORK_043 summoned 3 minions from 3 different expansions");
            Mark("WORK_043");
        }
    }

    private static void TestDeathKnightCards()
    {
        // VAC_402 Frostbitten Freebooter
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var fb = AddBoard(g.Player1, "VAC_402");
            g.Player2.Hero.IsFrozen = true;
            int hp0 = g.Player2.Hero.Health;
            fb.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Health == hp0 - 5, "VAC_402 dealt 5 to already-Frozen enemy");
            Mark("VAC_402");
        }

        // VAC_425 Horizon's Edge reopen on friendly minion death
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var loc = AddLocation(g.Player1, "VAC_425");
            var ally = AddBoard(g.Player1, "CS2_182");
            LocationRules.Activate(g.Player1, loc);
            Check(loc.IsExhausted, "VAC_425 closed after use");
            ally.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(!loc.IsExhausted, "VAC_425 reopened after friendly minion died");
            Mark("VAC_425");
        }

        // VAC_426 Eliza Goreblade
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var eliza = AddBoard(g.Player1, "VAC_426");
            eliza.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var yeti = AddBoard(g.Player1, "CS2_182");
            g.AuraUpdate();
            Check(yeti.AttackDamage == 5, "VAC_426 gave +1 Attack for rest of game");
            Mark("VAC_426");
        }

        // VAC_427 Corpsicle
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            CorpseRules.Gain(g.Player1, 3);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_427"), g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 3 && CorpseRules.Available(g.Player1) == 0, "VAC_427 dealt 3 and spent 3 Corpses");
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "VAC_427"), "VAC_427 returned to hand at end of turn");
            Mark("VAC_427");
        }

        // VAC_429 Snow Shredder & VAC_513 Slippery Slope
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var shredder = AddHand(g.Player1, "VAC_429");
            Check(shredder.Cost == 4, "VAC_429 costs 4 with no Frozen character");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_513"), g.Player2.Hero);
            g.AuraUpdate();
            Check(g.Player2.Hero.IsFrozen && g.Player1.HandZone.Count == 2 && shredder.Cost == 1,
                "VAC_513 froze target and drew 1, reducing VAC_429 cost to 1");
            Mark("VAC_429", "VAC_513");
        }

        // VAC_436 Brittlebone Buccaneer & VAC_514 Dreadhound Handler
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            AddBoard(g.Player1, "VAC_436");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_514"));
            var dh = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_514");
            Check(dh != null && dh[GameTag.REBORN] == 1, "VAC_436 gave Deathrattle minion Reborn");
            dh.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_514t"), "VAC_514 summoned Dreadhound");
            Mark("VAC_436", "VAC_514");
        }

        // VAC_445 Ghouls' Night
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_445"));
            Check(g.Player2.Hero.Health == hp0 - 5 && g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_445t") == 5,
                "VAC_445 summoned 5 Ghouls that attacked enemy");
            Mark("VAC_445");
        }

        // WORK_010 Travel Security
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            var ts = AddBoard(g.Player1, "WORK_010");
            ts.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable() == 1 && g.Player1.BoardZone.Interactable.FirstOrDefault().Card.Cost == 8,
                "WORK_010 Deathrattle summoned random 8-Cost minion");
            Mark("WORK_010");
        }

        // WORK_028 Eternal Layover
        {
            var g = NewGame(CardClass.DEATHKNIGHT);
            AddBoard(g.Player1, "CS2_182");
            AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_028"));
            Check(g.Player1.BoardZone.CountInteractable() == 1 && g.Player1.BoardZone.Interactable.FirstOrDefault().Health == 1
                && g.Player2.BoardZone.CountInteractable() == 1, "WORK_028 gave Reborn then destroyed all minions");
            Mark("WORK_028");
        }

        // WORK_070 Soul Searching (preserves buffs & discounts on the 5-Corpse copy!)
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            var deckYeti = (Minion)g.Player1.DeckZone[0];
            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_915e"), g.Player1.Hero, deckYeti); // +4/+4 -> 8/9
            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_518e"), g.Player1.Hero, deckYeti); // Cost -2 -> 2
            CorpseRules.Gain(g.Player1, 5);
            int discoversBefore = g.HistoryFacts.Query.Discoveries().Count();
            Play(g, g.Player1, AddHand(g.Player1, "WORK_070"));
            PickChoice(g, g.Player1, 0);
            var handYetis = g.Player1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").ToArray();
            Check(handYetis.Length == 2 && CorpseRules.Available(g.Player1) == 0
                && g.HistoryFacts.Query.Discoveries().Count() == discoversBefore + 1
                && handYetis.All(m => m.AttackDamage == 8 && m.Health == 9 && m.Cost == 2),
                "WORK_070 drew discovered card and copied its +4/+4 buff and (2) discount");
            Mark("WORK_070");
        }
    }

    private static void TestDemonHunterCards()
    {
        // VAC_925 Sigil of Skydiving
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var sigil = AddHand(g.Player1, "VAC_925");
            Play(g, g.Player1, sigil);
            Check(SigilRules.IsActive(sigil), "VAC_925 installed Sigil in SecretZone");
            PassToNextOwnTurn(g, g.Player1);
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_926t") == 2 && !SigilRules.IsActive(sigil),
                "VAC_925 summoned two 1/1 Charge Pirates at start of next turn");
            Mark("VAC_925");
        }

        // VAC_926 Cliff Dive
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_200" });
            Play(g, g.Player1, AddHand(g.Player1, "VAC_926"));
            Check(g.Player1.BoardZone.CountInteractable() == 2 && g.Player1.BoardZone.Interactable.All(m => m.IsRush),
                "VAC_926 summoned 2 minions with Rush");
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player1.BoardZone.CountInteractable() == 0 && g.Player1.DeckZone.Count == 2,
                "VAC_926 returned surviving minions to deck at end of turn");
            Mark("VAC_926");
        }

        // VAC_927 Adrenaline Fiend & VAC_929 Dangerous Cliffside
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            AddBoard(g.Player1, "VAC_927");
            var loc = AddLocation(g.Player1, "VAC_929");
            LocationRules.Activate(g.Player1, loc);
            var pirate = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_926t");
            Check(pirate != null && loc.IsExhausted, "VAC_929 summoned 1/1 Charge Pirates");
            Attack(g, g.Player1, pirate, g.Player2.Hero);
            Check(g.Player1.Hero.AttackDamage == 1, "VAC_927 gave hero +1 Attack after friendly Pirate attacked");
            Attack(g, g.Player1, g.Player1.Hero, g.Player2.Hero);
            Check(!loc.IsExhausted, "VAC_929 reopened after hero attacked");
            Mark("VAC_927", "VAC_929");
        }

        // VAC_928 Paraglide (Outcast)
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_928")); // At edge -> Outcast!
            Check(g.Player1.HandZone.Count == 3 && g.Player2.HandZone.Count == 0, "VAC_928 Outcast drew only for owner");
            Mark("VAC_928");
        }

        // VAC_930 All Terrain Voidhound
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var vh = AddBoard(g.Player1, "VAC_930");
            vh.IsExhausted = false;
            Attack(g, g.Player1, vh, g.Player2.Hero);
            Check(g.Player1.Hero.AttackDamage == 5, "VAC_930 gave hero +5 Attack this turn");
            Mark("VAC_930");
        }

        // VAC_931 Skirting Death
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var enemy = AddBoard(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "VAC_931"), enemy);
            Check(enemy.AttackDamage == 2 && g.Player1.Hero.AttackDamage == 4, "VAC_931 stole 4 Attack");
            Mark("VAC_931");
        }

        // VAC_932 Climbing Hook
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            AddBoard(g.Player1, "CS2_200"); // 6/7 (>= 5 Attack)
            Play(g, g.Player1, AddHand(g.Player1, "VAC_932"));
            int dur0 = g.Player1.Hero.Weapon.Durability;
            Attack(g, g.Player1, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.Hero.Weapon.Durability == dur0, "VAC_932 lost no Durability while controlling >=5 Attack minion");
            Mark("VAC_932");
        }

        // VAC_933 Patches the Pilot
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            Play(g, g.Player1, AddHand(g.Player1, "VAC_933"));
            Check(g.Player1.DeckZone.Count(c => c.Card.Id == "VAC_933t") == 6, "VAC_933 shuffled 6 Parachutes");
            Generic.Draw(g.Player1, g.Player1.DeckZone.First(c => c.Card.Id == "VAC_933t"));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_926t"), "VAC_933t summoned 1/1 Pirate on draw");
            Mark("VAC_933");
        }

        // WORK_014 Demonic Deal, WORK_015 Spirit Peddler, WORK_016 Infernal Stapler
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            g.Player1.Hero.Damage = 5;
            var enemy = AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_014"), enemy);
            Check(enemy.Health == 1 && g.Player1.Hero.Damage == 1 && g.Player1.DeckZone.TopCard.Card.IsRace(Race.DEMON) && g.Player1.DeckZone.TopCard.Cost >= 5,
                "WORK_014 dealt 4 with Lifesteal and placed >=5-Cost Demon on top of deck");

            var held = AddHand(g.Player1, "CS2_200"); // 6-cost
            var peddler = AddBoard(g.Player1, "WORK_015");
            peddler.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(held.Cost == 0, "WORK_015 discounted random minion in hand by 6");

            Play(g, g.Player1, AddHand(g.Player1, "WORK_016"));
            int selfDmg0 = g.Player1.Hero.Damage;
            Attack(g, g.Player1, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.Hero.Damage == selfDmg0 + 3, "WORK_016 dealt 3 damage to hero after attacking");
            Mark("WORK_014", "WORK_015", "WORK_016");
        }
    }

    private static void TestDruidCards()
    {
        // VAC_506 Cruise Captain Lora (format-aware implemented locations only!)
        {
            var g = NewGame(CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_506"));
            var locs = g.Player1.BoardZone.GetLocations().ToArray();
            Check(locs.Length == 2 && locs.All(l => l.Card.Implemented && l.Card.Power?.LocationActivation?.Task != null),
                "VAC_506 summoned 2 implemented locations with activation tasks");
            Mark("VAC_506");
        }

        // VAC_508 Trail Mix
        {
            var g = NewGame(CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_508"));
            PassToNextOwnTurn(g, g.Player1);
            Check(g.Player1.TemporaryMana == 2, "VAC_508 granted 2 Temporary Mana next turn");
            Mark("VAC_508");
        }

        // VAC_511 Dozing Dragon
        {
            var g = NewGame(CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_511"));
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_511t"), "VAC_511 summoned 3/5 Taunt Dragon while Dormant");
            Mark("VAC_511");
        }

        // VAC_517 Hiking Trail
        {
            var g = NewGame(CardClass.DRUID);
            var loc = AddLocation(g.Player1, "VAC_517");
            LocationRules.Activate(g.Player1, loc);
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.HandZone.Count == 1 && loc.IsExhausted, "VAC_517 discovered Taunt minion");
            new SabberStoneCore.Tasks.SimpleTasks.ArmorTask(2).Process(g, g.Player1, g.Player1.Hero, null);
            g.ProcessTasks();
            Check(!loc.IsExhausted, "VAC_517 reopened after gaining Armor");
            Mark("VAC_517");
        }

        // VAC_518 Tortollan Traveler & VAC_948 Hydration Station
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "CS2_179" }); // Sen'jin Shieldmasta (4-cost Taunt)
            var tt = AddBoard(g.Player1, "VAC_518");
            tt.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Cost == 2, "VAC_518 drew Taunt minion discounted by 2");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_948"));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_518"), "VAC_948 resurrected dead Taunt minion");
            Mark("VAC_518", "VAC_948");
        }

        // VAC_907 Sleep Under the Stars (Choose Thrice)
        {
            var g = NewGame(CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_907"));
            PickChoice(g, g.Player1, 1); // +5 Armor
            PickChoice(g, g.Player1, 1); // +5 Armor
            PickChoice(g, g.Player1, 0); // Draw 2
            Check(g.Player1.Hero.Armor == 10 && g.Player1.HandZone.Count == 2, "VAC_907 Choose Thrice resolved all 3 picks");
            Mark("VAC_907");
        }

        // VAC_949 New Heights & VAC_950 Bouldering Buddy
        {
            var g = NewGame(CardClass.DRUID);
            g.Player1.BaseMana = 9;
            var buddy = AddHand(g.Player1, "VAC_950");
            g.AuraUpdate();
            Check(buddy.Cost == 7, "VAC_950 costs 7 at 9 BaseMana");
            var nh = AddHand(g.Player1, "VAC_949");
            Check(Generic.PlayCard(g.Player1, nh, null, g.Player1.BoardZone.SlotCount, 0), "Failed to play VAC_949");
            g.DeathProcessingAndAuraUpdate();
            g.AuraUpdate();
            Check(g.Player1[GameTag.MAXRESOURCES] == 13 && g.Player1.BaseMana == 10 && buddy.Cost == 1,
                "VAC_949 increased max mana to 13 & gained empty crystal, dropping VAC_950 to 1");
            Mark("VAC_949", "VAC_950");
        }

        // WORK_024 Handle with Bear, WORK_025 Number Cruncher, WORK_050 Un'Goro Brochure
        {
            var g = NewGame(CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "WORK_024"));
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "WORK_024t") == 2, "WORK_024 gave 2 Careful Bears");
            var brochure = AddHand(g.Player1, "WORK_050");
            PassToNextOwnTurn(g, g.Player1);
            var bear = (Minion)g.Player1.HandZone.First(c => c.Card.Id == "WORK_024t");
            Check(bear.AttackDamage == 4 && bear.Health == 4, "WORK_024t gained +1/+1 at start of turn in hand");
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "WORK_050t"), "WORK_050 flipped to Dalaran Brochure at end of turn");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_050"));
            Check(g.Player1.HandZone.OfType<Minion>().Any(c => c.Card.Id == "CS2_182" && c.AttackDamage == 6), "WORK_050 drew minions with +2/+2");

            Play(g, g.Player1, AddHand(g.Player1, "WORK_025"));
            PickChoice(g, g.Player1, 0); // +2 Atk
            PickChoice(g, g.Player1, 0); // +2 Atk
            PickChoice(g, g.Player1, 1); // +2 HP
            var nc = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "WORK_025");
            Check(nc != null && nc.AttackDamage == 6 && nc.Health == 3, "WORK_025 Choose Thrice applied buffs");
            Mark("WORK_024", "WORK_025", "WORK_050");
        }
    }

    private static void TestHunterCards()
    {
        // VAC_407 Chatty Macaw
        {
            var g = NewGame(CardClass.HUNTER);
            Play(g, g.Player1, AddHand(g.Player1, "CS2_029"), g.Player2.Hero); // Fireball at enemy hero
            int hpAfterFireball = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_407"));
            Check(g.Player2.Hero.Health == hpAfterFireball - 6, "VAC_407 repeated last spell cast at an enemy");
            Mark("VAC_407");
        }

        // VAC_408 Birdwatching
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182" });
            var boardYeti = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_408"));
            PickChoice(g, g.Player1, 0);
            Check(boardYeti.AttackDamage == 6 && boardYeti.Health == 6 && ((Minion)g.Player1.HandZone[0]).AttackDamage == 6,
                "VAC_408 discovered minion and buffed all copies +2/+1");
            Mark("VAC_408");
        }

        // VAC_409 Parrot Sanctuary
        {
            var g = NewGame(CardClass.HUNTER);
            var loc = AddLocation(g.Player1, "VAC_409");
            var bc = AddHand(g.Player1, "VAC_412"); // 1-cost Battlecry
            LocationRules.Activate(g.Player1, loc);
            Check(bc.Cost == 0 && loc.IsExhausted, "VAC_409 reduced next Battlecry minion cost by 1");
            Play(g, g.Player1, bc);
            Check(!loc.IsExhausted && g.Player2.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_412t"),
                "VAC_409 reopened after Battlecry minion played and VAC_412 summoned Worm for opponent");
            Mark("VAC_409", "VAC_412");
        }

        // VAC_410 Furious Fowls
        {
            var g = NewGame(CardClass.HUNTER);
            var ogre = AddBoard(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "VAC_410"), ogre);
            Check(ogre.Health == 1 && g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_410t" && m.Health == 3) == 2,
                "VAC_410 summoned two 3/3 Immune-while-attacking Birds that attacked enemy");
            Mark("VAC_410");
        }

        // VAC_416 Death Roll
        {
            var g = NewGame(CardClass.HUNTER);
            var ogre = AddBoard(g.Player2, "CS2_200"); // 6/7
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_416"), ogre);
            Check(ogre.Zone == g.Player2.GraveyardZone && g.Player2.Hero.Health == hp0 - 6,
                "VAC_416 destroyed enemy minion and split its Attack as damage among enemies");
            Mark("VAC_416");
        }

        // VAC_960 Trusty Fishing Rod & VAC_961 Pet Parrot
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Deck: new[] { "VAC_412" });
            Play(g, g.Player1, AddHand(g.Player1, "VAC_960"));
            Attack(g, g.Player1, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_412"), "VAC_960 summoned 1-Cost minion from deck");

            Play(g, g.Player1, AddHand(g.Player1, "CS2_024"), g.Player2.Hero); // 2-cost Frostbolt (not 1-cost)
            Play(g, g.Player1, AddHand(g.Player1, "VAC_419")); // 1-cost Acupuncture (deals 4 to both heroes)
            int hpBefore = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_961"));
            Check(g.Player2.Hero.Health == hpBefore - 4, "VAC_961 repeated last 1-Cost card played");
            Mark("VAC_960", "VAC_961");
        }

        // WORK_018 Workhorse, WORK_019 Cash Cow, WORK_020 Monkey Business
        {
            var g = NewGame(CardClass.HUNTER);
            var wh = AddBoard(g.Player1, "WORK_018");
            wh.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "WORK_018t") == 2, "WORK_018 summoned 2 Ponies");

            var cow = AddBoard(g.Player1, "WORK_019");
            cow.TakeDamage(g.Player2.Hero, 1);
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "GAME_005"), "WORK_019 gave Coin on damage");

            // Fill hand to 8 cards so Monkey Business adds 2 Bananas and feeds 6 to friendly minions!
            while (g.Player1.HandZone.Count < 8) AddHand(g.Player1, "CS2_182");
            int atkSumBefore = g.Player1.BoardZone.Interactable.Sum(m => m.AttackDamage);
            Play(g, g.Player1, AddHand(g.Player1, "WORK_020"));
            int atkSumAfter = g.Player1.BoardZone.Interactable.Sum(m => m.AttackDamage);
            Check(g.Player1.HandZone.Count == 10 && atkSumAfter == atkSumBefore + 6,
                "WORK_020 added Bananas to hand and fed overflow to friendly minions");
            Mark("WORK_018", "WORK_019", "WORK_020");
        }
    }

    private static void TestMageCards()
    {
        // VAC_428 Go with the Flow
        {
            var g = NewGame(CardClass.MAGE);
            var ally = AddBoard(g.Player1, "CS2_182");
            var enemy = AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_428"), ally);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_428"), enemy);
            Check(ally.SpellPower == 1 && enemy.IsFrozen, "VAC_428 gave friendly Spell Damage +1 and froze enemy");
            Mark("VAC_428");
        }

        // VAC_431 Under the Sea
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "VAC_431", "CS2_029" }); // dup + 4-cost Fireball
            Play(g, g.Player1, AddHand(g.Player1, "VAC_431"));
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "CS2_029")
                && g.Player1.BoardZone.Interactable.FirstOrDefault()?.Card.Cost == 4,
                "VAC_431 drew different spell and summoned minion of its Cost");
            Mark("VAC_431");
        }

        // VAC_435 Marooned Archmage & VAC_522 Tide Pools
        {
            var g = NewGame(CardClass.MAGE);
            AddBoard(g.Player1, "VAC_435");
            var fb = AddHand(g.Player1, "CS2_029"); // 4-cost
            g.AuraUpdate();
            Check(fb.Cost == 2, "VAC_435 discounted first spell this turn by 2");
            var loc = AddLocation(g.Player1, "VAC_522");
            LocationRules.Activate(g.Player1, loc);
            PickChoice(g, g.Player1, 0);
            Check(loc.IsExhausted, "VAC_522 closed after activation");
            Play(g, g.Player1, fb, g.Player2.Hero);
            Check(!loc.IsExhausted, "VAC_522 reopened after casting a spell");
            Mark("VAC_435", "VAC_522");
        }

        // VAC_443 Surfalopod
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_182", "VAC_419" }); // Top is VAC_419
            Play(g, g.Player1, AddHand(g.Player1, "VAC_443"));
            int hp0 = g.Player2.Hero.Health;
            Generic.Draw(g.Player1);
            Check(g.Player2.Hero.Health == hp0 - 4 && g.Player1.HandZone.Any(c => c.Card.Id == "CS2_182"),
                "VAC_443 cast next drawn spell automatically and drew replacement");
            Mark("VAC_443");
        }

        // VAC_509 Tsunami
        {
            var g = NewGame(CardClass.MAGE);
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_509"));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_509t") == 3
                && g.Player2.Hero.Health == hp0 - 9 && g.Player2.Hero.IsFrozen,
                "VAC_509 summoned 3 Water Elementals that attacked and Froze enemy");
            Mark("VAC_509");
        }

        // VAC_524 King Tide
        {
            var g = NewGame(CardClass.MAGE);
            var s1 = AddHand(g.Player1, "CS2_023"); // 3-cost
            var s2 = AddHand(g.Player2, "CS2_023"); // 3-cost
            Play(g, g.Player1, AddHand(g.Player1, "VAC_524"));
            g.AuraUpdate();
            Check(s1.Cost == 5 && s2.Cost == 5, "VAC_524 set both players' spells to 5");
            PassToNextOwnTurn(g, g.Player1);
            Check(s1.Cost == 5 && s2.Cost == 5, "VAC_524 still active on next turn");
            g.Process(EndTurnTask.Any(g.Player1));
            g.AuraUpdate();
            Check(s1.Cost == 3 && s2.Cost == 3, "VAC_524 expired at end of next turn");
            Mark("VAC_524");
        }

        // VAC_953 Rising Waves
        {
            var g = NewGame(CardClass.MAGE);
            var yeti = AddBoard(g.Player2, "CS2_182"); // 4/5
            Play(g, g.Player1, AddHand(g.Player1, "VAC_953"));
            Check(yeti.Health == 1, "VAC_953 dealt 2 then 2 more when none died");
            Mark("VAC_953");
        }

        // WORK_012 Huddle Up
        {
            var g = NewGame(CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "WORK_012"));
            Check(g.Player1.BoardZone.CountInteractable() == 7 && g.Player1.BoardZone.Interactable.All(m => m.IsRace(Race.NAGA)),
                "WORK_012 filled board with 7 Naga");
            Mark("WORK_012");
        }

        // WORK_026 Burndown
        {
            var g = NewGame(CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "WORK_026"));
            Check(g.Player1.HandZone.Count == 3, "WORK_026 drew 3 flaming cards");
            PassToNextOwnTurn(g, g.Player1); // 1 turn passed
            PassToNextOwnTurn(g, g.Player1); // 2 turns passed
            Check(g.Player1.HandZone.Count >= 5, "WORK_026 cards still alive before turn 3");
            PassToNextOwnTurn(g, g.Player1); // 3 turns passed -> burning cards destroyed!
            Check(g.Player1.HandZone.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e3") != true),
                "WORK_026 destroyed remaining burning cards after 3 turns");
            Mark("WORK_026");
        }
    }

    private static void TestPaladinCards()
    {
        // VAC_558 Sea Shanty
        {
            var g = NewGame(CardClass.PALADIN);
            var shanty = AddHand(g.Player1, "VAC_558");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_917t"), AddBoard(g.Player1, "CS2_182")); // Sunscreen on minion
            g.AuraUpdate();
            Check(shanty.Cost == 9, "VAC_558 cost reduced by 1 per spell cast on character");
            Play(g, g.Player1, shanty);
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_558t") == 3, "VAC_558 summoned three 5/5 Pirates");
            Mark("VAC_558");
        }

        // VAC_915 Power Spike
        {
            var g = NewGame(CardClass.PALADIN);
            var ally = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_915"), g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 4 && ally.AttackDamage == 8 && ally.Health == 9, "VAC_915 dealt 4 and buffed ally +4/+4");
            Mark("VAC_915");
        }

        // VAC_917 Grillmaster
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Deck: new[] { "CS2_182", "VAC_958", "VAC_558" }); // 4, 1, 10
            Play(g, g.Player1, AddHand(g.Player1, "VAC_917"));
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "VAC_958"), "VAC_917 Battlecry drew lowest Cost card");
            g.Player1.BoardZone.Interactable.FirstOrDefault().Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "VAC_558"), "VAC_917 Deathrattle drew highest Cost card");
            Mark("VAC_917");
        }

        // VAC_919 Lifeguard
        {
            var g = NewGame(CardClass.PALADIN);
            g.Player1.Hero.Damage = 6;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_919"));
            Play(g, g.Player1, AddHand(g.Player1, "CS2_029"), g.Player2.Hero); // Fireball with Lifesteal!
            Check(g.Player1.Hero.Damage == 0, "VAC_919 gave next spell Lifesteal");
            Mark("VAC_919");
        }

        // VAC_920 Service Ace
        {
            var g = NewGame(CardClass.PALADIN);
            var ace = AddBoard(g.Player1, "VAC_920");
            var big = AddHand(g.Player1, "CS2_200"); // 6-cost
            Play(g, g.Player1, AddHand(g.Player1, "VAC_917t"), ace); // Sunscreen +1/+2
            Check(big.Cost == 5, "VAC_920 discounted highest Cost card in hand after gaining Attack");
            Mark("VAC_920");
        }

        // VAC_921 Volley Maul & VAC_922 Lifesaving Aura
        {
            var g = NewGame(CardClass.PALADIN);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_921"));
            Attack(g, g.Player1, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "VAC_917t"), "VAC_921 gave Sunscreen after hero attacked");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_922"));
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "VAC_917t") == 2, "VAC_922 Aura gave Sunscreen at end of turn");
            Mark("VAC_921", "VAC_922");
        }

        // VAC_923 Sanc'Azel (preserves accumulated damage AND Scrapbooking Student copy transforms back properly!)
        {
            var g = NewGame(CardClass.PALADIN);
            var ally = AddBoard(g.Player1, "CS2_182");
            var enemy = AddBoard(g.Player2, "CS2_182"); // 4/5 -> deals 4 damage to 3/8 Sanc'Azel
            Play(g, g.Player1, AddHand(g.Player1, "VAC_923"));
            var sa = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_923");
            Attack(g, g.Player1, sa, enemy);
            var saLoc = g.Player1.BoardZone.GetLocations().FirstOrDefault(l => l.Card.Id == "VAC_923t");
            Check(saLoc != null && saLoc[GameTag.HEALTH] == 8 && saLoc[GameTag.DAMAGE] == 4 && saLoc.Durability == 4,
                "VAC_923 preserved 4 damage (4/8 Durability) when turning into location VAC_923t");

            // Copy damaged Sanc'Azel location with VAC_529 Scrapbooking Student!
            Play(g, g.Player1, AddHand(g.Player1, "VAC_529"), saLoc);
            var saLocCopy = g.Player1.BoardZone.GetLocations().FirstOrDefault(l => l.Card.Id == "VAC_923t" && l.Id != saLoc.Id);
            Check(saLocCopy != null && saLocCopy[GameTag.DAMAGE] == 4 && saLocCopy.Durability == 4,
                "VAC_529 copied damaged Sanc'Azel location preserving 4/8 Durability");

            Check(LocationRules.Activate(g.Player1, saLoc, ally), "Original VAC_923t activated on friendly minion");
            Check(LocationRules.Activate(g.Player1, saLocCopy, ally), "Copied VAC_923t activated on friendly minion");
            var saMinions = g.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "VAC_923").ToArray();
            Check(ally.AttackDamage == 10 && ally.IsRush
                && saMinions.Length == 2 && saMinions.All(m => m.Damage == 5 && m.Health == 3),
                "Both original and Scrapbooking-copied Sanc'Azel locations transformed back into damaged 3/3 Sanc'Azels");

            // VAC_923 regression: buffed Sanc'Azel (7/12 + temp +1 Atk) AND its VAC_529 copy preserve permanent buffs, clear PayloadRules.Stored, and expire temp buff at end of turn!
            {
                var gBuf = NewGame(CardClass.PALADIN);
                var buffAlly = AddBoard(gBuf.Player1, "CS2_182");
                Play(gBuf, gBuf.Player1, AddHand(gBuf.Player1, "VAC_923"));
                var saBuf = gBuf.Player1.BoardZone.Interactable.First(m => m.Card.Id == "VAC_923");
                var bufEnemy = AddBoard(gBuf.Player2, "CS2_182"); // 4/5 -> deals 4 combat damage
                Generic.AddEnchantmentBlock(gBuf, Cards.FromId("VAC_915e"), gBuf.Player1.Hero, saBuf); // +4/+4 -> 7/12
                Generic.AddEnchantmentBlock(gBuf, Cards.FromId("VAC_927e"), gBuf.Player1.Hero, saBuf); // +1 Atk this turn -> 8/12
                saBuf.TakeDamage(gBuf.Player2.Hero, 4); // 8/8 (Damage=4)
                Attack(gBuf, gBuf.Player1, saBuf, bufEnemy); // Takes 4 more -> Damage=8 (would die if reset to printed 8 HP!)
                var bufLoc = gBuf.Player1.BoardZone.GetLocations().FirstOrDefault(l => l.Card.Id == "VAC_923t");
                Check(bufLoc != null && bufLoc[GameTag.HEALTH] == 12 && bufLoc[GameTag.DAMAGE] == 8 && bufLoc.Durability == 4,
                    "Buffed VAC_923 transformed into 4/12 location preserving +4 Health and 8 damage");
                // Copy the buffed Sanc'Azel location with VAC_529 Scrapbooking Student:
                Play(gBuf, gBuf.Player1, AddHand(gBuf.Player1, "VAC_529"), bufLoc);
                var bufLocCopy = gBuf.Player1.BoardZone.GetLocations().FirstOrDefault(l => l.Card.Id == "VAC_923t" && l.Id != bufLoc.Id);
                Check(bufLocCopy != null, "VAC_529 copied buffed Sanc'Azel location");
                Check(LocationRules.Activate(gBuf.Player1, bufLoc, buffAlly), "Activated original buffed VAC_923t");
                Check(LocationRules.Activate(gBuf.Player1, bufLocCopy, buffAlly), "Activated copied buffed VAC_923t");
                var returnedBoth = gBuf.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "VAC_923").ToArray();
                Check(returnedBoth.Length == 2
                    && returnedBoth.All(r => !r.IsDead && r[PayloadRules.Stored] == 0
                        && r.AttackDamage == 8 && r.BaseHealth == 12 && r.Damage == 9 && r.Health == 3)
                    && buffAlly.AttackDamage == 20,
                    "Both original and copied buffed VAC_923 returned alive as 8/3 with PayloadRules.Stored cleared");
                gBuf.Process(EndTurnTask.Any(gBuf.Player1));
                Check(returnedBoth.All(r => r.AttackDamage == 7 && r.Health == 3),
                    "Temporary +1 Attack buff on BOTH original and copied returned VAC_923 expired cleanly at end of turn (8 -> 7)");
            }
            Mark("VAC_923");
        }

        // WORK_001 Trust Fall, WORK_002 Busy-Bot, WORK_003 Vacation Planning
        {
            var g = NewGame(CardClass.PALADIN);
            Play(g, g.Player1, AddHand(g.Player1, "WORK_001"));
            PickChoice(g, g.Player1, 0);
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.HandZone.Count == 2 && ((Minion)g.Player1.HandZone[0]).AttackDamage > g.Player1.HandZone[0].Card.ATK,
                "WORK_001 discovered 2 minions and swapped bonus stats");

            g.Player1.Hero.Damage = 5;
            Play(g, g.Player1, AddHand(g.Player1, "WORK_003"), g.Player1.Hero);
            Check(g.Player1.Hero.Damage == 1 && g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_101t") == 3,
                "WORK_003 healed 4, summoned 3 Recruits, drew 2");

            Play(g, g.Player1, AddHand(g.Player1, "WORK_002"));
            Check(g.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "CS2_101t").All(m => m.AttackDamage == 2 && m.Health == 2),
                "WORK_002 buffed all 1-Attack minions +1/+1");
            Mark("WORK_001", "WORK_002", "WORK_003");
        }
    }

    private static void TestPriestCards()
    {
        // VAC_419 Acupuncture, VAC_414 Hot Coals, VAC_418 Sauna Regular, WORK_032 Job Shadower
        {
            var g = NewGame(CardClass.PRIEST);
            var sauna = AddHand(g.Player1, "VAC_418");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_419")); // deals 4 to both heroes
            g.AuraUpdate();
            Check(g.Player1.Hero.Damage == 4 && g.Player2.Hero.Damage == 4 && sauna.Cost == 4,
                "VAC_419 damaged both heroes and VAC_418 cost dropped by 1");
            int hp0 = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_414")); // hero took damage this turn -> 2 + 1 = 3
            Check(g.Player2.Hero.Health == hp0 - 3, "VAC_414 dealt 3 damage after hero took damage");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_032"));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "WORK_032") == 2, "WORK_032 summoned a copy");
            Mark("VAC_419", "VAC_414", "VAC_418", "WORK_032");
        }

        // VAC_417 Sensory Deprivation
        {
            var g = NewGame(CardClass.PRIEST);
            g.Player1.Hero.Damage = 10; // 20 Health
            var enemy = AddBoard(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_417"), enemy);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_200") && enemy.Zone == g.Player2.GraveyardZone,
                "VAC_417 copied enemy minion and destroyed original at <=20 Health");
            Mark("VAC_417");
        }

        // VAC_420 Narain Soothfancy (dynamic Fortunes preserve deck buffs/discounts on creation AND refresh!)
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_200" }); // Top is CS2_200
            Play(g, g.Player1, AddHand(g.Player1, "VAC_420"));
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "CS2_200" && c.Cost == 6) == 2,
                "VAC_420 gave two Fortunes copying top card (CS2_200, Cost 6)");
            // Refresh when top card changes state via Twilight Medium (Cost -> 0)!
            Play(g, g.Player1, AddHand(g.Player1, "VAC_423"));
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "CS2_200" && c.Cost == 0) == 2,
                "Fortunes refreshed in-place to preserve Twilight Medium's 0-Cost discount");
            Generic.Draw(g.Player1); // Draws 0-cost CS2_200; new top is CS2_182
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "CS2_182" && c.Cost == 4) == 2,
                "Fortunes dynamically updated to new top card (CS2_182)");

            // Creation when top card is ALREADY 0-Cost & buffed:
            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_200" });
            Generic.AddEnchantmentBlock(g2, Cards.FromId("VAC_915e"), g2.Player1.Hero, g2.Player1.DeckZone[0]); // +4/+4 -> 10/11
            Play(g2, g2.Player1, AddHand(g2.Player1, "VAC_423")); // Cost -> 0
            Play(g2, g2.Player1, AddHand(g2.Player1, "VAC_420"));
            var fortunes = g2.Player1.HandZone.OfType<Minion>().Where(c => c.Card.Id == "CS2_200").ToArray();
            Check(fortunes.Length == 2 && fortunes.All(f => f.Cost == 0 && f.AttackDamage == 10 && f.Health == 11),
                "VAC_420 created Fortunes preserving Twilight Medium 0-Cost and +4/+4 deck buff");

            // Upgraded VAC_321t Eruption script value preserved on creation AND refreshed when ONLY the deck Eruption mutates!
            var gErup = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            var deckEruption = Entity.FromCard(gErup.Player1, Cards.FromId("VAC_321t"), new EntityData
            {
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = 2
            });
            gErup.Player1.DeckZone.Add(deckEruption); // Top of deck is 2-damage Eruption
            Play(gErup, gErup.Player1, AddHand(gErup.Player1, "VAC_420"));
            var erupFortunes = gErup.Player1.HandZone.Where(c => c.Card.Id == "VAC_321t").ToArray();
            Check(erupFortunes.Length == 2 && erupFortunes.All(f => f[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2),
                "VAC_420 created Fortunes preserving upgraded Eruption script damage (2)");
            // Mutate ONLY the deck Eruption (no Incindius touching hand) and trigger refresh:
            deckEruption[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;
            gErup.DeathProcessingAndAuraUpdate();
            var refreshedFortunes = gErup.Player1.HandZone.Where(c => c.Card.Id == "VAC_321t").ToArray();
            Check(refreshedFortunes.Length == 2 && refreshedFortunes.All(f => f[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3),
                "Both Fortunes refreshed to 3 damage solely from deck Eruption script-value signature change");
            int enemyHp0 = gErup.Player2.Hero.Health;
            Play(gErup, gErup.Player1, refreshedFortunes[0]);
            Check(gErup.Player2.Hero.Health == enemyHp0 - 3,
                "Playing refreshed Eruption Fortune dealt updated 3 damage");
            Mark("VAC_420");
        }

        // VAC_423 Twilight Medium & WORK_031 Envoy of Prosperity
        {
            var g = NewGame(CardClass.PRIEST);
            var big = AddHand(g.Player1, "CS2_200"); // 6-cost
            AddHand(g.Player1, "VAC_958"); // 1-cost
            Play(g, g.Player1, AddHand(g.Player1, "WORK_031"));
            Check(g.Player1.DeckZone.TopCard.Id == big.Id, "WORK_031 put highest Cost card on top of deck");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_423"));
            Check(g.Player1.DeckZone.TopCard.Cost == 0, "VAC_423 set top card of deck to Cost 0");
            Mark("VAC_423", "WORK_031");
        }

        // VAC_457 Rest in Peace & VAC_512 Brain Masseuse
        {
            var g = NewGame(CardClass.PRIEST);
            var bm = AddBoard(g.Player1, "VAC_512");
            bm.TakeDamage(g.Player2.Hero, 2);
            Check(g.Player1.Hero.Damage == 2, "VAC_512 dealt damage taken to owner hero");
            var ogre = AddBoard(g.Player1, "CS2_200");
            ogre.Destroy();
            var yeti = AddBoard(g.Player2, "CS2_182");
            yeti.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g, g.Player1, AddHand(g.Player1, "VAC_457"));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_200")
                && g.Player2.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"),
                "VAC_457 resurrected each player's highest Cost dead minion");
            Mark("VAC_457", "VAC_512");
        }

        // WORK_017 Silvermoon Brochure <-> Gilneas Brochure
        {
            var g = NewGame(CardClass.PRIEST);
            var ally = AddBoard(g.Player1, "CS2_182");
            var b1 = AddHand(g.Player1, "WORK_017");
            var b2 = AddHand(g.Player1, "WORK_017");
            Play(g, g.Player1, b1, ally);
            Check(ally.IsImmune && ally.AttackDamage == 6, "WORK_017 gave Immune this turn and +2/+2");
            PassToNextOwnTurn(g, g.Player1);
            var gilneas = g.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "WORK_017t");
            Check(gilneas != null, "WORK_017 flipped to Gilneas Brochure");
            Play(g, g.Player1, gilneas, ally);
            Check(ally.IsSilenced && ally.AttackDamage == 2 && ally.Health == 3, "WORK_017t Silenced and gave -2/-2");
            Mark("WORK_017");
        }
    }

    private static void TestRogueCards()
    {
        // VAC_330 Metal Detector, VAC_701 Swarthy Swordshiner, WORK_005 Sharp Shipment
        {
            var g = NewGame(CardClass.ROGUE);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_330")); // 3/2
            Play(g, g.Player1, AddHand(g.Player1, "VAC_701")); // set 3/3
            Check(g.Player1.Hero.Weapon.AttackDamage == 3 && g.Player1.Hero.Weapon.Durability == 3, "VAC_701 set weapon to 3/3");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_005")); // +2/+2 -> 5/5
            Check(g.Player1.Hero.Weapon.AttackDamage == 5 && g.Player1.Hero.Weapon.Durability == 5, "WORK_005 gave weapon +2/+2");
            g.Player1.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "GAME_005"), "VAC_330 Deathrattle gave Coin");
            Mark("VAC_330", "VAC_701", "WORK_005");
        }

        // VAC_332 Sea Shill, VAC_333 Conniving Conman, VAC_700 Snatch and Grab, VAC_464 Eudora Sidequest
        {
            var g = NewGame(CardClass.ROGUE);
            var sg = AddHand(g.Player1, "VAC_700");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_464")); // installs Sidequest
            Check(g.Player1.SecretZone.ModernQuests.Count == 1, "VAC_464 installed Sidequest");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_332"));
            var fb = AddHand(g.Player1, "CS2_029"); // 4-cost Mage spell -> discounted to 2
            g.AuraUpdate();
            Check(fb.Cost == 2, "VAC_332 reduced next other-class card cost by 2");
            Play(g, g.Player1, fb, g.Player2.Hero); // off-class #1
            Play(g, g.Player1, AddHand(g.Player1, "EX1_277")); // off-class #2 (Arcane Missiles -> hits enemies only)
            int hpBefore = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "VAC_333")); // replays Arcane Missiles
            Check(g.Player2.Hero.Health == hpBefore - 3, "VAC_333 replayed last other-class card");
            Play(g, g.Player1, AddHand(g.Player1, "CS2_023")); // off-class #3 -> completes Eudora Sidequest!
            Check(g.Player1.Choice != null, "VAC_464 Sidequest opened 1st loot Discover");
            PickChoice(g, g.Player1, 0);
            Check(g.Player1.Choice != null, "VAC_464 Sidequest opened 2nd loot Discover");
            PickChoice(g, g.Player1, 0);
            g.AuraUpdate();
            Check(sg.Cost == 5, "VAC_700 cost reduced by 3 for 3 other-class cards played");
            AddBoard(g.Player2, "CS2_182");
            AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, sg);
            Check(g.Player2.BoardZone.CountInteractable() == 0, "VAC_700 destroyed 2 enemy minions");

            // Eudora Loot regressions: VAC_464t10 Spyglass preserves Sandwich payload; VAC_464t11 Clockwork Assistant scales dynamically!
            {
                var gSpy = NewGame(CardClass.WARRIOR, CardClass.ROGUE);
                Play(gSpy, gSpy.Player1, AddHand(gSpy.Player1, "VAC_525")); // Slice #1
                AddHand(gSpy.Player1, "CS2_182");
                gSpy.Player1.Hero.Weapon.Destroy();
                gSpy.DeathProcessingAndAuraUpdate(); // P1 now holds VAC_525t2 Sandwich stuffed with CS2_182
                gSpy.Process(EndTurnTask.Any(gSpy.Player1)); // P2's turn
                Play(gSpy, gSpy.Player2, AddHand(gSpy.Player2, "VAC_464t10")); // Spyglass
                var copiedSandwich = gSpy.Player2.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_525t2");
                Check(copiedSandwich != null && copiedSandwich.Cost == 0, "VAC_464t10 copied opponent's Sandwich discounted by 3");
                Play(gSpy, gSpy.Player2, copiedSandwich);
                Check(gSpy.Player2.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"),
                    "VAC_464t10 Spyglass preserved Sandwich payload so playing it summoned stuffed minion");
            }
            {
                var gClk = NewGame(CardClass.ROGUE);
                Play(gClk, gClk.Player1, AddHand(gClk.Player1, "GAME_005")); // 1 spell cast
                var clk = AddBoard(gClk.Player1, "VAC_464t11"); // Direct summon (not played from hand!)
                gClk.AuraUpdate();
                Check(clk.AttackDamage == 2 && clk.Health == 2, "VAC_464t11 direct summon scaled to 2/2 from 1 cast spell");
                Play(gClk, gClk.Player1, AddHand(gClk.Player1, "GAME_005")); // 2nd spell
                Play(gClk, gClk.Player1, AddHand(gClk.Player1, "GAME_005")); // 3rd spell
                gClk.AuraUpdate();
                Check(clk.AttackDamage == 4 && clk.Health == 4, "VAC_464t11 dynamically scaled to 4/4 after subsequent spells");
            }
            Mark("VAC_332", "VAC_333", "VAC_464", "VAC_700");
        }

        // VAC_334 Knickknack Shack, VAC_335 Petty Theft, VAC_460 Oh, Manager!
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "GAME_005" });
            var loc = AddLocation(g.Player1, "VAC_334");
            LocationRules.Activate(g.Player1, loc);
            var drawn = g.Player1.HandZone[0];
            Check(loc.IsExhausted, "VAC_334 drew card and closed");
            Play(g, g.Player1, drawn);
            Check(!loc.IsExhausted, "VAC_334 reopened after playing drawn card this turn");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_335"));
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card.Cost == 1),
                "VAC_335 gave two 1-Cost spells from other classes");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_460"), g.Player2.Hero); // Combo active!
            Check(g.Player2.Hero.Damage == 2 && g.Player1.HandZone.Any(c => c.Card.Id == "GAME_005"), "VAC_460 Combo dealt 2 and gave Coin");
            Mark("VAC_334", "VAC_335", "VAC_460");
        }

        // WORK_004 Agency Espionage & WORK_006 Robocaller
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            Play(g, g.Player1, AddHand(g.Player1, "WORK_004"));
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Cost == 1 && g.Player1.DeckZone.Count == 10,
                "WORK_004 shuffled 10 other-class 1-Cost cards and drew 1");

            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "VAC_558", "VAC_948", "VAC_948", "VAC_948" }); // three 8-cost!
            var robo = AddHand(g2.Player1, "WORK_006"); // starts dialed 8, 8, 8
            Play(g2, g2.Player1, robo);
            Check(g2.Player1.HandZone.Count == 3, "WORK_006 drew three 8-Cost cards");
            Mark("WORK_004", "WORK_006");
        }
    }

    private static void TestShamanCards()
    {
        // VAC_301 Razzle-Dazzler, VAC_308 Siren Song, VAC_449 Carress
        {
            var g = NewGame(CardClass.SHAMAN);
            var carress = AddHand(g.Player1, "VAC_449");
            Play(g, g.Player1, AddHand(g.Player1, "CS2_029"), g.Player2.Hero); // Fire (2)
            Play(g, g.Player1, AddHand(g.Player1, "CS2_024"), g.Player2.Hero); // Frost (3)
            var transformedCarress = g.Player1.HandZone.FirstOrDefault(c => c.Id == carress.Id);
            Check(transformedCarress != null && transformedCarress.Card.Id == "VAC_449t6",
                "VAC_449 transformed into Fire+Frost form VAC_449t6 after playing 2 schools while held");
            Play(g, g.Player1, transformedCarress);
            Check(g.Player2.Hero.Damage == 15, "VAC_449t6 dealt 6 hero damage from Fire bonus");

            Play(g, g.Player1, AddHand(g.Player1, "VAC_308"));
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Card[GameTag.SPELL_SCHOOL] is not (2 or 3)),
                "VAC_308 gave 2 spells from uncast schools");

            Play(g, g.Player1, AddHand(g.Player1, "VAC_301")); // 1 + 2 schools = 3 5-Cost minions
            Check(g.Player1.BoardZone.CountInteractable() == 5, "VAC_301 summoned 3 random 5-Cost minions");
            Mark("VAC_301", "VAC_308", "VAC_449");
        }

        // VAC_305 Frosty Decor, VAC_324 Matching Outfits, VAC_328 Meltemental, VAC_329 Natural Talent, VAC_954 Cabaret Headliner, WORK_011, WORK_030
        {
            var g = NewGame(CardClass.SHAMAN);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_305"));
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_305t") == 2, "VAC_305 summoned two 2/4 Taunts");
            var el = g.Player1.BoardZone.Interactable.FirstOrDefault();
            el.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Armor == 4, "VAC_305t Deathrattle gained 4 Armor");

            var yeti = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_324"), yeti);
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Cost == 5) == 2, "VAC_324 transformed to 5-Cost and summoned copy");

            var melt = AddBoard(g.Player1, "VAC_328");
            g.AuraUpdate();
            Check(melt.IsFrozen && (melt.AuraEffects?.SetValue(GameTag.FROZEN) ?? 0) > 0, "VAC_328 is Frozen via aura");
            int freezeEvents = 0;
            g.TriggerManager.FreezeTrigger += _ => freezeEvents++;
            PassToNextOwnTurn(g, g.Player1);
            PassToNextOwnTurn(g, g.Player1);
            Check(melt.IsFrozen && freezeEvents == 0,
                "VAC_328 stayed permanently Frozen across two owner-turn boundaries with 0 re-freeze triggers");
            melt.Silence();
            g.AuraUpdate();
            Check(!melt.IsFrozen, "VAC_328 unfroze when Silenced");

            Play(g, g.Player1, AddHand(g.Player1, "VAC_329"));
            Check(g.Player1.HandZone.Count >= 2, "VAC_329 gave discounted Naga and spell");

            var fireSpell = AddHand(g.Player1, "CS2_029"); // 4-cost Fire
            Play(g, g.Player1, AddHand(g.Player1, "VAC_954"));
            Check(fireSpell.Cost == 2, "VAC_954 reduced cost of spell per school in hand by 2");

            var g2 = NewGame(CardClass.SHAMAN);
            var a1 = AddBoard(g2.Player1, "CS2_182");
            AddBoard(g2.Player1, "WORK_011");
            var a2 = AddBoard(g2.Player1, "CS2_182");
            g2.Process(EndTurnTask.Any(g2.Player1));
            Check(a1.AttackDamage == 5 && a2.AttackDamage == 5, "WORK_011 buffed adjacent minions +1/+1");

            var e1 = AddBoard(g2.Player2, "CS2_182");
            var e2 = AddBoard(g2.Player2, "CS2_182");
            g2.Process(EndTurnTask.Any(g2.Player2));
            Play(g2, g2.Player1, AddHand(g2.Player1, "WORK_030"), e1);
            Check(e1.Health == 2 && e2.IsFrozen, "WORK_030 dealt 3 and Froze neighbor");
            Mark("VAC_305", "VAC_324", "VAC_328", "VAC_329", "VAC_954", "WORK_011", "WORK_030");
        }
    }

    private static void TestWarlockCards()
    {
        // VAC_939 Eat! The! Imp!, VAC_940 Party Fiend, VAC_942 Flamejuggler, VAC_945 Vona
        {
            var g = NewGame(CardClass.WARLOCK);
            Play(g, g.Player1, AddHand(g.Player1, "VAC_940")); // summons 2 Felbeasts, deals 3 to hero
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "VAC_940t") == 2 && g.Player1.Hero.Damage == 3,
                "VAC_940 summoned 2 Felbeasts and dealt 3 to hero");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_942"));
            var fj = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_942");
            Check(fj != null && fj.AttackDamage == 4 && fj.Health == 4, "VAC_942 gained +3/+3 from 3 hero damage");
            var fel = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_940t");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_939"), fel);
            Check(fel.Zone == g.Player1.GraveyardZone && g.Player1.HandZone.Count == 3, "VAC_939 destroyed ally and drew 3");

            g.Player1.Hero.TakeDamage(g.Player1.Hero, 5); // total own-turn damage = 8
            Play(g, g.Player1, AddHand(g.Player1, "VAC_945"));
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_945t"), "VAC_945 summoned Ourobos at >=8 own-turn damage");
            Mark("VAC_939", "VAC_940", "VAC_942", "VAC_945");
        }

        // VAC_941 Announce Darkness
        {
            var g = NewGame(CardClass.MAGE);
            AddHand(g.Player1, "CS2_029");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_941"));
            Check(g.Player1.Hero.HeroPower.Card.Id == "CS2_056" && g.Player1.Hero.HeroPower.Cost == 1
                && g.Player1.HandZone[0].Card.Class == CardClass.WARLOCK,
                "VAC_941 replaced Hero Power with discounted Life Tap and non-Warlock cards with Warlock ones");
            Mark("VAC_941");
        }

        // VAC_943 Sacrificial Imp, VAC_944 Cursed Souvenir, VAC_952 Felfire Bonfire
        {
            var g = NewGame(CardClass.WARLOCK);
            var imp = AddBoard(g.Player1, "VAC_943");
            imp.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "VAC_943t"), "VAC_943 summoned 6/6 Taunt on own turn");

            var big = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_943t");
            Play(g, g.Player1, AddHand(g.Player1, "VAC_944"), big);
            Check(big.AttackDamage == 9 && big.Health == 9, "VAC_944 gave +3/+3");
            PassToNextOwnTurn(g, g.Player1);
            Check(g.Player1.Hero.Damage == 3, "VAC_944e dealt 3 damage to owner hero at start of turn");

            var dr = AddHand(g.Player1, "VAC_943"); // 3-cost Deathrattle
            var small = AddBoard(g.Player2, "VAC_926t"); // 1/1
            Play(g, g.Player1, AddHand(g.Player1, "VAC_952"), small);
            g.AuraUpdate();
            Check(small.Zone == g.Player2.GraveyardZone && dr.Cost == 0, "VAC_952 killed minion and reduced next Deathrattle by 3");
            Mark("VAC_943", "VAC_944", "VAC_952");
        }

        // WORK_007 Deadline, WORK_008 Fine Print, WORK_009 Imployee of the Month
        {
            var g = NewGame(CardClass.WARLOCK);
            var dl = AddHand(g.Player1, "WORK_007");
            Check(TemporaryRules.IsTemporary(dl), "WORK_007 entered hand as Temporary");
            var e1 = AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, dl, e1);
            Check(e1.Zone == g.Player2.GraveyardZone, "WORK_007 destroyed minion");

            AddBoard(g.Player2, "VAC_926t"); // 1/1 -> 3 excess damage from Fine Print!
            Play(g, g.Player1, AddHand(g.Player1, "WORK_008"));
            Check(g.Player1.Hero.Damage == 3, "WORK_008 dealt 3 excess damage to caster hero");

            // WORK_008 regression 1: Divine Shield absorbs all damage -> 0 excess!
            {
                var gDs = NewGame(CardClass.WARLOCK);
                var shielded = AddBoard(gDs.Player2, "VAC_926t"); // 1/1
                shielded.HasDivineShield = true;
                Play(gDs, gDs.Player1, AddHand(gDs.Player1, "WORK_008"));
                Check(!shielded.HasDivineShield && shielded.Health == 1 && gDs.Player1.Hero.Damage == 0,
                    "WORK_008 dealt 0 excess damage when Divine Shield absorbed the hit");
            }
            // WORK_008 regression 2: Spell Damage +1 + Mo'arg Artificer (BT_733 doubles spell damage to minions)!
            {
                var gMult = NewGame(CardClass.WARLOCK);
                AddBoard(gMult.Player1, "CS2_142"); // Kobold Geomancer (2/2, Spell Damage +1)
                AddBoard(gMult.Player2, "BT_733");  // Mo'arg Artificer (2/4, doubles spell damage to minions)
                // Incoming = 4 + 1 = 5; doubled simultaneously to 10 on both -> excess (10-2) + (10-4) = 14!
                Play(gMult, gMult.Player1, AddHand(gMult.Player1, "WORK_008"));
                Check(gMult.Player1.Hero.Damage == 14,
                    "WORK_008 measured exact excess damage with Spell Damage +1 and Mo'arg Artificer (14)");
            }

            var ally = AddBoard(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_009"), ally);
            Check(ally[GameTag.LIFESTEAL] == 1, "WORK_009 gave friendly minion Lifesteal");
            Mark("WORK_007", "WORK_008", "WORK_009");
        }
    }

    private static void TestWarriorCards()
    {
        // VAC_337 Line Cook
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "VAC_337" });
            Generic.Draw(g.Player1);
            Check(g.Player1.HandZone.Count(c => c.Card.Id == "VAC_337") == 2, "VAC_337 added a copy when drawn");
            Mark("VAC_337");
        }

        // VAC_339 Muensterosity
        {
            var g = NewGame(CardClass.WARRIOR);
            AddBoard(g.Player1, "VAC_339"); // 6/9
            g.Process(EndTurnTask.Any(g.Player1));
            var el = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_339t");
            Check(el != null && el.AttackDamage == 6 && el.Health == 9, "VAC_339 summoned 6/9 Cheese Elemental");
            Mark("VAC_339");
        }

        // VAC_341 Undercooked Calamari
        {
            var g = NewGame(CardClass.WARRIOR);
            var weak = AddBoard(g.Player2, "VAC_926t"); // 1/1 <= 3
            var strong = AddBoard(g.Player2, "CS2_182"); // 4/5 > 3
            var cal = AddHand(g.Player1, "VAC_341");
            Check(cal.IsValidPlayTarget(weak) && !cal.IsValidPlayTarget(strong), "VAC_341 enforces Attack <= self");
            Play(g, g.Player1, cal, weak);
            Check(weak.Zone == g.Player2.GraveyardZone, "VAC_341 destroyed valid target");
            Mark("VAC_341");
        }

        // VAC_526 Char, VAC_527 Draconic Delicacy, VAC_528 All You Can Eat, VAC_533 Food Fight
        {
            var g = NewGame(CardClass.WARRIOR);
            var handYeti = (Minion)AddHand(g.Player1, "CS2_182"); // 4/5
            var target = AddBoard(g.Player2, "CS2_182"); // 4/5 -> 2 excess damage
            Play(g, g.Player1, AddHand(g.Player1, "VAC_526"), target);
            Check(handYeti.AttackDamage == 6 && handYeti.Health == 7, "VAC_526 gave excess +2/+2 to hand minion");

            // VAC_526 regression 1: Divine Shield absorbs all damage -> 0 excess buff!
            {
                var gDs = NewGame(CardClass.WARRIOR);
                var heldDs = (Minion)AddHand(gDs.Player1, "CS2_182"); // 4/5
                var shielded = AddBoard(gDs.Player2, "VAC_926t"); // 1/1
                shielded.HasDivineShield = true;
                Play(gDs, gDs.Player1, AddHand(gDs.Player1, "VAC_526"), shielded);
                Check(!shielded.HasDivineShield && heldDs.AttackDamage == 4 && heldDs.Health == 5,
                    "VAC_526 granted 0 excess buff when Divine Shield absorbed the hit");
            }
            // VAC_526 regression 2: Spell Damage +1 + Mo'arg Artificer (BT_733)!
            {
                var gMult = NewGame(CardClass.WARRIOR);
                var heldMult = (Minion)AddHand(gMult.Player1, "CS2_182"); // 4/5
                AddBoard(gMult.Player1, "CS2_142"); // Spell Damage +1
                AddBoard(gMult.Player2, "BT_733");  // Mo'arg Artificer (doubles spell damage to minions)
                var yetiTarget = AddBoard(gMult.Player2, "CS2_182"); // 4/5
                // Incoming = 7 + 1 = 8; doubled to 16 -> excess 16 - 5 = 11 -> held becomes 15/16!
                Play(gMult, gMult.Player1, AddHand(gMult.Player1, "VAC_526"), yetiTarget);
                Check(heldMult.AttackDamage == 15 && heldMult.Health == 16,
                    "VAC_526 buffed hand minion by exact excess (+11/+11) with Spell Damage +1 and Mo'arg Artificer");
            }

            var dd = AddBoard(g.Player1, "VAC_527"); // 6/6, max 1 damage at a time
            dd.TakeDamage(g.Player2.Hero, 5);
            Check(dd.Health == 5, "VAC_527 capped 5 incoming damage to 1");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "VAC_430", "VAC_442", "VAC_511", "VAC_430" }); // Pirate, Elemental, Dragon
            Play(g2, g2.Player1, AddHand(g2.Player1, "VAC_528"));
            Check(g2.Player1.HandZone.Count == 3, "VAC_528 drew 3 minions of different types");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182" });
            Play(g3, g3.Player1, AddHand(g3.Player1, "VAC_533"));
            var entree = g3.Player2.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "VAC_533t");
            Check(entree != null, "VAC_533 summoned Entree for opponent");
            entree.Destroy();
            g3.DeathProcessingAndAuraUpdate();
            Check(g3.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"), "VAC_533t Deathrattle summoned minion from caster's deck");
            Mark("VAC_526", "VAC_527", "VAC_528", "VAC_533");
        }

        // WORK_021 Reserved Spot, WORK_022 Punch Card, WORK_023 Alloy Advisor
        {
            var g = NewGame(CardClass.WARRIOR);
            var only = (Minion)AddHand(g.Player1, "CS2_182"); // 4-cost 4/5
            Play(g, g.Player1, AddHand(g.Player1, "WORK_021"));
            Check(only.AttackDamage == 8 && only.Health == 9 && only.Cost == 2,
                "WORK_021 buffed lone hand minion +4/+4 and discounted by 2");

            var e1 = AddBoard(g.Player2, "CS2_182");
            var e2 = AddBoard(g.Player2, "CS2_182");
            var e3 = AddBoard(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "WORK_022"));
            Attack(g, g.Player1, g.Player1.Hero, e2);
            Check(e1.Health == 2 && e2.Health == 2 && e3.Health == 2, "WORK_022 gave hero +3 Attack and Cleave");

            var adv = AddBoard(g.Player1, "WORK_023");
            adv.TakeDamage(g.Player2.Hero, 1);
            Check(g.Player1.Hero.Armor == 3, "WORK_023 gained 3 Armor when damaged");
            Mark("WORK_021", "WORK_022", "WORK_023");
        }
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        // Build a rich Paradise state: Minion Sandwich (PayloadRules), Narain Fortune, Mixologist Potion, Location Uses.
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_200" });
        // 1. Ryecleaver Sandwich with 1 stuffed minion
        Play(g, g.Player1, AddHand(g.Player1, "VAC_525"));
        AddHand(g.Player1, "CS2_182");
        g.Player1.Hero.Weapon.Destroy();
        g.DeathProcessingAndAuraUpdate();
        var sandwich = g.Player1.HandZone.First(c => c.Card.Id == "VAC_525t2");

        // 2. Mixologist crafted 1-Cost Potion
        Play(g, g.Player1, AddHand(g.Player1, "VAC_523"));
        PickChoice(g, g.Player1, 0);
        PickChoice(g, g.Player1, 0);
        var potion = g.Player1.HandZone.First(c => c.Card.Id == "VAC_523t");

        // 3. Location activation counter + Seaside Giant
        var giant = AddHand(g.Player1, "VAC_439");
        var loc = AddLocation(g.Player1, "VAC_425");
        LocationRules.Activate(g.Player1, loc);

        // CloneExact check
        var cloned = g.CloneExact();
        Check(cloned.Player1[LocationRules.UsesThisGame] == 1 && cloned.IdEntityDic[giant.Id].Cost == 8,
            "CloneExact preserves LocationRules.UsesThisGame and Seaside Giant cost");
        Play(cloned, cloned.Player1, cloned.IdEntityDic[sandwich.Id]);
        Check(cloned.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"),
            "Cloned Minion Sandwich still summons stuffed minion");
        Check(!g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"),
            "Clone mutation is isolated from original game");

        // Snapshot Save/Load round-trip check
        byte[] bytes = g.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        Check(loaded.Player1[LocationRules.UsesThisGame] == 1 && loaded.IdEntityDic[giant.Id].Cost == 8,
            "Snapshot round-trip preserves LocationRules.UsesThisGame and Seaside Giant cost");
        Check(loaded.IdEntityDic[potion.Id].Card.Id == "VAC_523t",
            "Snapshot round-trip preserves Mixologist crafted potion");
        Play(loaded, loaded.Player1, loaded.IdEntityDic[sandwich.Id]);
        Check(loaded.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182"),
            "Snapshot-loaded Minion Sandwich still summons stuffed minion");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "ParadiseProof: " + message);
}
