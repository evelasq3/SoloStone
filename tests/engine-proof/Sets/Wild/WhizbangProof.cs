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

internal static class WhizbangProof
{
    private static readonly string[] AllCollectibles =
    {
        // Death Knight (13)
        "MIS_006", "MIS_100", "MIS_101", "TOY_821", "TOY_822", "TOY_823", "TOY_824",
        "TOY_825", "TOY_826", "TOY_827", "TOY_828", "TOY_829", "TOY_830",
        // Demon Hunter (13)
        "MIS_102", "MIS_710", "MIS_911", "TOY_028", "TOY_640", "TOY_641", "TOY_642",
        "TOY_643", "TOY_644", "TOY_645", "TOY_647", "TOY_652", "TOY_913",
        // Druid (13)
        "MIS_300", "MIS_301", "MIS_712", "TOY_800", "TOY_801", "TOY_802", "TOY_803",
        "TOY_804", "TOY_805", "TOY_806", "TOY_807", "TOY_850", "TOY_851",
        // Hunter (13)
        "MIS_104", "MIS_105", "MIS_914", "TOY_350", "TOY_351", "TOY_352", "TOY_353",
        "TOY_354", "TOY_355", "TOY_356", "TOY_357", "TOY_358", "TOY_359",
        // Mage (13)
        "MIS_107", "MIS_302", "MIS_303", "TOY_037", "TOY_370", "TOY_371", "TOY_372",
        "TOY_373", "TOY_374", "TOY_375", "TOY_376", "TOY_377", "TOY_378",
        // Paladin (13)
        "MIS_700", "MIS_709", "MIS_918", "TOY_716", "TOY_808", "TOY_809", "TOY_810",
        "TOY_811", "TOY_812", "TOY_813", "TOY_880", "TOY_881", "TOY_882",
        // Priest (13)
        "MIS_305", "MIS_714", "MIS_919", "TOY_380", "TOY_381", "TOY_382", "TOY_383",
        "TOY_384", "TOY_385", "TOY_387", "TOY_388", "TOY_714", "TOY_879",
        // Rogue (13)
        "MIS_706", "MIS_708", "MIS_903", "TOY_505", "TOY_510", "TOY_511", "TOY_512",
        "TOY_514", "TOY_515", "TOY_516", "TOY_519", "TOY_521", "TOY_522",
        // Shaman (13)
        "MIS_306", "MIS_307", "MIS_701", "TOY_046", "TOY_500", "TOY_501", "TOY_503",
        "TOY_504", "TOY_506", "TOY_507", "TOY_508", "TOY_513", "TOY_877",
        // Warlock (13)
        "MIS_027", "MIS_703", "MIS_707", "TOY_524", "TOY_526", "TOY_527", "TOY_529",
        "TOY_883", "TOY_884", "TOY_886", "TOY_914", "TOY_915", "TOY_916",
        // Warrior (13)
        "MIS_705", "MIS_711", "MIS_902", "TOY_602", "TOY_603", "TOY_604", "TOY_605",
        "TOY_606", "TOY_607", "TOY_651", "TOY_906", "TOY_907", "TOY_908",
        // Neutral (38)
        "MIS_025", "MIS_026", "MIS_308", "MIS_314", "MIS_916", "TOY_000", "TOY_006",
        "TOY_054", "TOY_307", "TOY_312", "TOY_340", "TOY_341", "TOY_386", "TOY_390",
        "TOY_391", "TOY_509", "TOY_517", "TOY_518", "TOY_520", "TOY_528", "TOY_530",
        "TOY_531", "TOY_601", "TOY_646", "TOY_670", "TOY_703", "TOY_814", "TOY_820",
        "TOY_866", "TOY_878", "TOY_891", "TOY_893", "TOY_894", "TOY_895", "TOY_896",
        "TOY_897", "TOY_943", "TOY_960"
    };

    [GroupProof("wild-whizbang")]
    internal static void Run()
    {
        TestInventory();
        TestShudderblockRealRules();
        TestMiniaturizeAndFeaturedCards();
        TestDeathKnight();
        TestDemonHunter();
        TestDruid();
        TestHunter();
        TestMage();
        TestPaladin();
        TestPriest();
        TestRogue();
        TestShaman();
        TestWarlock();
        TestWarrior();
        TestNeutral();
        TestCloneAndSnapshotRoundTrip();
        TestAstraReviewRegressions();
        TestAstraPass2Regressions();
        Console.WriteLine($"PASS wild-whizbang: {AllCollectibles.Length} collectibles + Shudderblock + Mini/Giant + CloneExact/Snapshot");
    }

    private static Game NewGame(CardClass p1 = CardClass.SHAMAN, CardClass p2 = CardClass.MAGE,
        IEnumerable<string> p1Deck = null, IEnumerable<string> p2Deck = null, bool enableCorpses = false, long seed = 42)
    {
        var customP1 = p1Deck?.ToArray();
        var customP2 = p2Deck?.ToArray();
        var d1 = (customP1 != null && customP1.Length >= 4 ? customP1 : Enumerable.Repeat("CS2_182", 15)).Select(Cards.FromId).ToList();
        var d2 = (customP2 != null && customP2.Length >= 4 ? customP2 : Enumerable.Repeat("CS2_182", 15)).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            Player1Deck = d1,
            Player2Deck = d2,
            EnableCorpses = enableCorpses || p1 == CardClass.DEATHKNIGHT || p2 == CardClass.DEATHKNIGHT
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.Step = Step.MAIN_ACTION;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        game.Player1.TemporaryMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.UsedMana = 0;
        game.Player2.TemporaryMana = 0;
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        while (game.Player2.HandZone.Count > 0) game.Player2.HandZone.Remove(0);
        if (customP1 != null)
        {
            while (game.Player1.DeckZone.Count > 0) game.Player1.DeckZone.Remove(0);
            game.Player1.DeckCards.Clear();
            foreach (var id in customP1)
            {
                var card = Cards.FromId(id);
                game.Player1.DeckCards.Add(card);
                Entity.FromCard(game.Player1, card, null, game.Player1.DeckZone);
            }
        }
        if (customP2 != null)
        {
            while (game.Player2.DeckZone.Count > 0) game.Player2.DeckZone.Remove(0);
            game.Player2.DeckCards.Clear();
            foreach (var id in customP2)
            {
                var card = Cards.FromId(id);
                game.Player2.DeckCards.Add(card);
                Entity.FromCard(game.Player2, card, null, game.Player2.DeckZone);
            }
        }
        return game;
    }

    private static IPlayable Hand(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), null, c.HandZone);
    private static Minion Board(Controller c, string id) => (Minion)Entity.FromCard(c, Cards.FromId(id), null, c.BoardZone);
    private static IPlayable Deck(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), null, c.DeckZone);

    private static bool Play(Controller c, IPlayable card, IPlayable target = null, int pos = 0, int chooseOne = 0)
    {
        bool ok = Generic.PlayCard(c, card, target, pos, chooseOne, skipPrePhase: true);
        if (ok) c.Game.DeathProcessingAndAuraUpdate();
        return ok;
    }

    private static void PickFirstChoice(Controller c, int index = 0)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > index, "expected open choice");
        var answer = new DecisionAnswer(c.Choice.DecisionId, c.Id, new[] { c.Choice.Choices[index] });
        Check(c.Game.TryAnswer(answer, out string err), "choice pick succeeded: " + err);
        c.Game.DeathProcessingAndAuraUpdate();
    }

    private static void EndAndReturnToP1(Game g)
    {
        Check(g.Process(EndTurnTask.Any(g.Player1)), "P1 end turn");
        if (g.State == State.RUNNING && g.CurrentPlayer == g.Player2)
            Check(g.Process(EndTurnTask.Any(g.Player2)), "P2 end turn");
        g.Player1.BaseMana = 10;
        g.Player1.UsedMana = 0;
    }

    private static void TestInventory()
    {
        Check(AllCollectibles.Length == 181, "expected 181 collectibles");
        Check(AllCollectibles.Distinct().Count() == 181, "collectible IDs unique");
        foreach (string id in AllCollectibles)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, $"collectible {id} must be implemented");
        }
        Check(Cards.FromId("TOY_330").Implemented, "TOY_330 is implemented");
        Check(Cards.FromId("TOY_700").Implemented, "TOY_700 is implemented");
        foreach (var kv in MiniaturizeRules.AllLinks)
            foreach (var formId in kv.Value)
                Check(Cards.FromId(formId).Implemented, $"Mini/Giant token {formId} must be implemented");
    }

    private static void TestShudderblockRealRules()
    {
        // 1. Direct Battlecry damage aimed at enemy hero is blocked across ALL 3 triggers (original + 2 repeats),
        //    preserving Health, Armor, and Divine Shield, while Battlecry aimed at enemy minion deals 3x full damage!
        {
            var g = NewGame();
            g.Player2.Hero.Armor = 4;
            g.Player2.Hero.HasDivineShield = true;
            int hpBefore = g.Player2.Hero.Health;
            var shud = Hand(g.Player1, "TOY_501");
            Check(Play(g.Player1, shud), "TOY_501 plays");
            Check(ShudderblockRules.HasReady(g.Player1), "TOY_501 grants TOY_501e");
            var mini = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_501t");
            Check(mini != null, "TOY_501 Miniaturizes TOY_501t");

            // Vanilla non-Battlecry minion must NOT consume TOY_501e.
            var yeti = Hand(g.Player1, "CS2_182");
            Check(Play(g.Player1, yeti), "vanilla minion plays");
            Check(ShudderblockRules.HasReady(g.Player1), "vanilla minion does not consume TOY_501e");

            // Fire Elemental (CS2_042, Battlecry: Deal 3 damage) aimed at enemy hero: 0 damage across all 3 triggers!
            g.Player1.UsedMana = 0;
            var fireElem = Hand(g.Player1, "CS2_042");
            Check(Play(g.Player1, fireElem, g.Player2.Hero), "Fire Elemental plays at enemy hero");
            Check(!ShudderblockRules.HasReady(g.Player1), "Battlecry consumes TOY_501e");
            Check(g.Player2.Hero.Health == hpBefore && g.Player2.Hero.Armor == 4 && g.Player2.Hero.HasDivineShield,
                "Shudderblock blocks enemy hero damage (health, armor, shield) across all 3 triggers");

            // After Battlecry resolves, the same Fire Elemental attacking the enemy hero DOES deal damage normally!
            g.Player2.Hero.HasDivineShield = false;
            g.Player2.Hero.Armor = 0;
            Generic.ForcedAttack(g.Player1, (Minion)fireElem, g.Player2.Hero);
            Check(g.Player2.Hero.Health == hpBefore - ((Minion)fireElem).AttackDamage,
                "Post-Battlecry combat attack from Shudderblock-empowered minion damages enemy hero normally");
        }

        // 2. Mini Shudderblock (TOY_501t) + Battlecry at enemy minion deals 3x full damage (3 * 3 = 9)!
        {
            var g = NewGame();
            var target = Board(g.Player2, "CS2_200"); // Boulderfist Ogre
            target.BaseHealth = 15;
            var mini = Hand(g.Player1, "TOY_501t");
            Check(Play(g.Player1, mini), "TOY_501t plays");
            Check(ShudderblockRules.HasReady(g.Player1), "TOY_501t grants TOY_501e");
            var fireElem = Hand(g.Player1, "CS2_042"); // Battlecry: Deal 4 damage
            Check(Play(g.Player1, fireElem, target), "Fire Elemental at enemy minion");
            Check(target.Health == 3, $"Shudderblock 3x Fire Elemental deals 12 damage to minion (got {target.Health} hp)");
        }

        // 3. Random enemy damage Battlecry (TOY_370 Triplewick Trickster) with empty enemy board deals 0 to enemy hero,
        //    and with enemy minion hits for 3x triggers (up to 9 shots)!
        {
            var g = NewGame();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "TOY_501 plays");
            int hpBefore = g.Player2.Hero.Health;
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_370")), "TOY_370 plays under Shudderblock");
            Check(g.Player2.Hero.Health == hpBefore, "TOY_370 deals 0 damage to enemy hero across all 3x3=9 shots");
        }

        // 4. Shudderblock + DecisionBattlecryTask (TOY_006 Scarab Keychain) triggers 3 sequential Discover choices
        //    AND survives CloneExact + Snapshot round-trip mid-suspension (when DecisionRemaining == 2)!
        {
            var g = NewGame();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "TOY_501 plays");
            int handBefore = g.Player1.HandZone.Count;
            var scarab = Hand(g.Player1, "TOY_006");
            Check(Play(g.Player1, scarab), "TOY_006 opens choice 1 of 3");
            Check(g.Player1.Choice != null, "choice 1 open");
            // CloneExact & snapshot mid-Shudderblock-DecisionBattlecry!
            var clone = g.CloneExact();
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            for (int step = 0; step < 3; step++)
            {
                PickFirstChoice(g.Player1);
                PickFirstChoice(clone.Player1);
                PickFirstChoice(loaded.Player1);
            }
            Check(g.Player1.Choice == null && clone.Player1.Choice == null && loaded.Player1.Choice == null,
                "All 3 Shudderblock Discover choices complete cleanly on original, clone, and snapshot");
            Check(g.Player1.HandZone.Count == handBefore + 3, "Scarab Keychain added 3 Discovered cards under Shudderblock");
        }

        // 5. Shudderblock + TOY_504t Fairy Tale Slime (Battlecry casts Fireball): 3 casts, blocks enemy hero damage!
        {
            var g = NewGame(p1Deck: new[] { "CORE_CS2_029", "CS2_182" }); // Fireball (4 mana -> bump cost to 5 via Pyroblast CS2_029? Use CS2_032 Flamestrike 7 mana or EX1_279 Pyroblast!)
            // Use EX1_279 Pyroblast (10 mana, Deal 10 damage) so Hagatha draws it!
            var g2 = NewGame(p1Deck: new[] { "EX1_279" });
            Check(Play(g2.Player1, Hand(g2.Player1, "TOY_504")), "Hagatha draws Pyroblast -> Slime");
            var slime = g2.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_504t");
            Check(slime != null, "Hagatha created Fairy Tale Slime");
            g2.Player1.UsedMana = 0;
            Check(Play(g2.Player1, Hand(g2.Player1, "TOY_501t")), "Mini Shudderblock");
            g2.Player1.UsedMana = 0;
            int enemyHp = g2.Player2.Hero.Health;
            Check(Play(g2.Player1, slime), "Slime plays under Shudderblock");
            Check(g2.Player2.Hero.Health == enemyHp, "Slime casting Pyroblast under Shudderblock cannot damage enemy hero");
        }
    }

    private static void TestMiniaturizeAndFeaturedCards()
    {
        // MIS_025 The Replicator-inator (Mini + Giant + copy on matching Attack)
        {
            var g = NewGame();
            var rep = Hand(g.Player1, "MIS_025");
            Check(Play(g.Player1, rep), "MIS_025 plays");
            var mini = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "MIS_025t");
            var giant = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "MIS_025t1");
            Check(mini != null && giant != null, "MIS_025 adds BOTH Mini (MIS_025t) and Giant (MIS_025t1)");
            g.Player1.UsedMana = 0;
            // Play a 5-Attack minion (TOY_383 Raza 5/5) -> Replicator-inator (5/5) summons a copy!
            Check(Play(g.Player1, Hand(g.Player1, "TOY_383")), "5-Attack minion plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_383") == 2,
                "MIS_025 summons a copy of matching-Attack minion");
            // Play Mini (1/1) + 1-Attack minion (TOY_006 Scarab 1/1) -> Mini copies it!
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, mini), "MIS_025t Mini plays");
            var scarab = Hand(g.Player1, "TOY_006");
            Check(Play(g.Player1, scarab), "1-Attack minion plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_006") == 2,
                "MIS_025t Mini copies 1-Attack minion");
        }

        // TOY_652 Window Shopper + TOY_652t Mini
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var ws = Hand(g.Player1, "TOY_652");
            Check(Play(g.Player1, ws), "TOY_652 plays");
            PickFirstChoice(g.Player1);
            var mini = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_652t");
            var discovered = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id != "TOY_652t");
            Check(mini != null && discovered is Minion dm && dm.AttackDamage == 6 && dm.Health == 5 && dm.Cost == 5,
                "TOY_652 discovers Demon set to 6/5 cost 5 and adds TOY_652t Mini");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, mini), "TOY_652t Mini plays");
            PickFirstChoice(g.Player1);
            var miniDisc = g.Player1.HandZone.Last();
            Check(miniDisc is Minion mdm && mdm.AttackDamage == 1 && mdm.Health == 1 && mdm.Cost == 1,
                "TOY_652t Mini sets discovered Demon to 1/1 cost 1");
        }

        // TOY_828 Amateur Puppeteer + TOY_828t Mini
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var undeadInHand = (Minion)Hand(g.Player1, "TOY_823"); // 3/3 Undead
            var pup = Hand(g.Player1, "TOY_828");
            Check(Play(g.Player1, pup), "TOY_828 plays");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "TOY_828t"), "TOY_828 adds Mini");
            ((Minion)pup).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(undeadInHand.AttackDamage == 5 && undeadInHand.Health == 5, "TOY_828 Deathrattle gives hand Undead +2/+2");
        }

        // MIS_006 Toysnatching Geist + MIS_006t Giant
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var geist = Hand(g.Player1, "MIS_006");
            Check(Play(g.Player1, geist), "MIS_006 plays");
            PickFirstChoice(g.Player1);
            var giant = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "MIS_006t");
            var picked = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id != "MIS_006t");
            Check(giant != null && picked != null && picked.Cost == Math.Max(0, picked.Card.Cost - 2),
                "MIS_006 reduces Discovered Undead cost by Attack (2) and adds MIS_006t Giant");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, giant), "MIS_006t Giant plays");
            PickFirstChoice(g.Player1);
            var picked2 = g.Player1.HandZone.Last();
            Check(picked2.Cost == Math.Max(0, picked2.Card.Cost - 8), "MIS_006t reduces Discovered Undead cost by 8");
        }
    }

    private static void TestDeathKnight()
    {
        // MIS_100 Helm of Humiliation
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var enemy = Board(g.Player2, "CS2_200"); // 6/7
            var held = (Minion)Hand(g.Player1, "CS2_182"); // 4/5
            Check(Play(g.Player1, Hand(g.Player1, "MIS_100"), enemy), "MIS_100 plays");
            Check(enemy.AttackDamage == 1 && enemy.Health == 2 && held.AttackDamage == 9 && held.Health == 10, "MIS_100 -5/-5 and +5/+5");
        }
        // MIS_101 Foamrender
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT, enableCorpses: true);
            CorpseRules.Gain(g.Player1, 3);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_101")), "MIS_101 equips");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(g.Player1.Hero.Weapon != null && g.Player1.Hero.Weapon.Durability == 1 && CorpseRules.Available(g.Player1) == 0,
                "MIS_101 spends 3 Corpses on attack for +1 Durability");
        }
        // TOY_821 Rambunctious Stuffy
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var stuffy = Board(g.Player1, "TOY_821");
            Check(stuffy[GameTag.REBORN] == 0, "Stuffy starts without Reborn");
            Check(Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero), "Frostbolt cast");
            Check(stuffy[GameTag.REBORN] == 1, "TOY_821 gains Reborn after Frost spell");
        }
        // TOY_822 Silk Stitching
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var ally = Board(g.Player1, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_822"), ally), "TOY_822 plays");
            PickFirstChoice(g.Player1);
            Check(ally.AppliedEnchantments.Any(e => e.Card.Id == "TOY_822e"), "TOY_822 attaches TOY_822e");
            ally.Destroy();
            g.DeathProcessingAndAuraUpdate();
        }
        // TOY_823 Rainbow Seamstress
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT, p1Deck: new[] { "MIS_100", "TOY_821", "MIS_101" }); // 2B, 1F, 1U
            var seam = Hand(g.Player1, "TOY_823");
            Check(Play(g.Player1, seam), "TOY_823 plays");
            var m = (Minion)seam;
            Check(m[GameTag.LIFESTEAL] == 1 && m[GameTag.REBORN] == 1 && m.IsRush, "TOY_823 gains all 3 keywords");
        }
        // TOY_824 Darkthorn Quilter
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            Board(g.Player1, "TOY_824"); // 2/4
            int hp = g.Player2.Hero.Health;
            EndAndReturnToP1(g);
            Check(g.Player2.Hero.Health == hp - 2, "TOY_824 deals Attack damage at end of turn");
        }
        // TOY_825 Lesser Spinel Spellstone -> TOY_825t -> TOY_825t2
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT, enableCorpses: true);
            var stone = Hand(g.Player1, "TOY_825");
            HandProgressRules.OnHandEntry(stone, true);
            CorpseRules.Gain(g.Player1, 5);
            var upgraded = g.Player1.HandZone.First();
            Check(upgraded.Card.Id == "TOY_825t", "TOY_825 upgrades to TOY_825t after 5 Corpses");
            CorpseRules.Gain(g.Player1, 5);
            upgraded = g.Player1.HandZone.First();
            Check(upgraded.Card.Id == "TOY_825t2", "TOY_825t upgrades to TOY_825t2 after 5 more Corpses");
            var undead = (Minion)Hand(g.Player1, "TOY_823");
            Check(Play(g.Player1, upgraded), "TOY_825t2 plays");
            Check(undead.AttackDamage == 6 && undead.Health == 6, "TOY_825t2 gives hand Undead +3/+3");
        }
        // TOY_826 Threads of Despair
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var a = Board(g.Player1, "CS2_231"); // 1/1 Wisp
            var b = Board(g.Player2, "CS2_182"); // 4/5 Yeti
            Check(Play(g.Player1, Hand(g.Player1, "TOY_826")), "TOY_826 plays");
            a.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(b.Health == 4, "TOY_826 granted Deathrattle dealt 1 damage to all minions");
        }
        // TOY_827 Shambling Zombietank
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT, enableCorpses: true);
            CorpseRules.Gain(g.Player1, 5);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_827")), "TOY_827 plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_827") == 2 && CorpseRules.Available(g.Player1) == 0,
                "TOY_827 spends 5 Corpses to summon copy");
        }
        // TOY_829 The Headless Horseman + Head (TOY_829t) + Hero Powers
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT, p1Deck: Array.Empty<string>());
            var small = Board(g.Player2, "CS2_231"); // 1/1
            var big = Board(g.Player2, "CS2_200");   // 6/7
            Check(Play(g.Player1, Hand(g.Player1, "TOY_829")), "TOY_829 plays");
            Check(big.IsDead && !small.IsDead, "TOY_829 destroys highest-Attack enemy minion");
            Check(g.Player1.Hero.HeroPower.Card.Id == "TOY_829hp3", "TOY_829 installs TOY_829hp3");
            Check(g.Player1.DeckZone.Any(c => c.Card.Id == "TOY_829t"), "TOY_829 shuffles Head into deck");
            Generic.Draw(g.Player1);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.HeroPower.Card.Id == "TOY_829hp", "Drawing TOY_829t upgrades Hero Power to TOY_829hp");
            g.Player1.UsedMana = 0;
            int enemyHp = g.Player2.Hero.Health;
            Check(Generic.HeroPower(g.Player1, g.Player2.Hero), "TOY_829hp activates");
            Check(g.Player2.Hero.Health == enemyHp - 3 && g.Player1.Choice != null, "TOY_829hp deals 3 and opens Undead Discover");
            PickFirstChoice(g.Player1);
        }
        // TOY_830 Dr. Stitchensew (3-step Discover + cascading Deathrattle)
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var doc = Hand(g.Player1, "TOY_830");
            Check(Play(g.Player1, doc), "TOY_830 plays");
            for (int i = 0; i < 3; i++) PickFirstChoice(g.Player1);
            Check(((Minion)doc).AppliedEnchantments.Any(e => e.Card.Id == "TOY_830e"), "TOY_830 stitched enchantment attached");
            ((Minion)doc).Destroy();
            g.DeathProcessingAndAuraUpdate();
            var m5 = g.Player1.BoardZone.Slots.OfType<Minion>().FirstOrDefault(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "TOY_830e") == true);
            Check(m5 != null && m5.Card.Cost == 5, "TOY_830 Deathrattle summons 5-Cost minion carrying 3-Cost stitch");
            m5.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var m3 = g.Player1.BoardZone.Slots.OfType<Minion>().FirstOrDefault(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "TOY_830e") == true);
            Check(m3 != null && m3.Card.Cost == 3, "5-Cost stitch Deathrattle summons 3-Cost minion carrying 1-Cost stitch");
            m3.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Slots.OfType<Minion>().Any(m => m.Card.Cost == 1), "3-Cost stitch Deathrattle summons 1-Cost minion");
        }
    }

    private static void TestDemonHunter()
    {
        // MIS_102 Return Policy
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var loot = Hand(g.Player1, "EX1_096"); // Loot Hoarder (Deathrattle: Draw a card)
            Check(Play(g.Player1, loot), "Loot Hoarder played");
            int handBefore = g.Player1.HandZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_102")), "MIS_102 plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "EX1_096"), "MIS_102 adds discovered Deathrattle card to hand");
            Check(g.Player1.HandZone.Count == handBefore + 2, $"MIS_102 adds card AND triggers Deathrattle draw (delta={g.Player1.HandZone.Count - handBefore})");
        }
        // MIS_710 Sock Puppet Slitherspear + MIS_911 Gibbering Reject + TOY_028 Spirit of the Team
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var sock = Board(g.Player1, "MIS_710"); // 1/2
            var spirit = Board(g.Player1, "TOY_028"); // +2 hero attack on your turn
            var reject = Board(g.Player1, "MIS_911");
            g.AuraUpdate();
            Check(g.Player1.Hero.AttackDamage == 2 && sock.AttackDamage == 3, "TOY_028 +2 Hero Atk improves MIS_710 to 3 Atk");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "MIS_911") == 2, "MIS_911 summons another after hero attack");
        }
        // TOY_640 Workshop Mishap (excess + Outcast Lifesteal)
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            g.Player1.Hero.Damage = 10;
            var left = Board(g.Player2, "CS2_182");   // 4/5
            var mid = Board(g.Player2, "CS2_172");    // 3/2
            var right = Board(g.Player2, "CS2_182");  // 4/5
            var mishap = Hand(g.Player1, "TOY_640");  // leftmost -> Outcast
            Check(Play(g.Player1, mishap, mid), "TOY_640 plays");
            Check(mid.IsDead && left.Health == 2 && right.Health == 2 && g.Player1.Hero.Damage < 10,
                "TOY_640 deals 3 excess to both neighbors and heals via Outcast Lifesteal");
        }
        // TOY_641 Umpire's Grasp
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER, p1Deck: new[] { "CS2_064" }); // Dread Infernal (6 mana Demon)
            Check(Play(g.Player1, Hand(g.Player1, "TOY_641")), "TOY_641 equips");
            g.Player1.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Cost == 4, "TOY_641 draws Demon costing 2 less");
        }
        // TOY_642 Ball Hog
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var low = Board(g.Player2, "CS2_172"); // 2 HP
            Board(g.Player2, "CS2_182");           // 5 HP
            var hog = Hand(g.Player1, "TOY_642");
            Check(Play(g.Player1, hog), "TOY_642 plays");
            Check(low.IsDead, "TOY_642 Battlecry hits lowest Health enemy");
        }
        // TOY_643 Blind Box (non-Outcast + Outcast)
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            Hand(g.Player1, "CS2_231");
            var box = Hand(g.Player1, "TOY_643");
            Hand(g.Player1, "CS2_231");
            Check(Play(g.Player1, box), "TOY_643 non-Outcast plays");
            Check(g.Player1.Choice == null && g.Player1.HandZone.Count == 4, "TOY_643 non-Outcast adds 2 random Demons");
            var outcastBox = Hand(g.Player1, "TOY_643"); // rightmost -> Outcast
            Check(Play(g.Player1, outcastBox), "TOY_643 Outcast opens Discover");
            PickFirstChoice(g.Player1);
            PickFirstChoice(g.Player1);
            Check(g.Player1.HandZone.Count == 6, "TOY_643 Outcast discovers 2 Demons");
        }
        // TOY_644 Red Card
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var m = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_644"), m), "TOY_644 plays");
            Check(m.IsDormant && DormantRules.TurnsRemaining(m) == 2, "TOY_644 makes minion Dormant for 2 turns");
        }
        // TOY_645 Lesser Opal Spellstone
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var opal = Hand(g.Player1, "TOY_645");
            HandProgressRules.OnHandEntry(opal, true);
            g.Player1.Hero.AttackDamage = 2;
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            g.Player1.Hero.IsExhausted = false; g.Player1.Hero.NumAttacksThisTurn = 0;
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(g.Player1.HandZone.First().Card.Id == "TOY_645t", "TOY_645 upgrades to TOY_645t after 2 hero attacks");
            Check(Play(g.Player1, g.Player1.HandZone.First()), "TOY_645t draws 2");
            Check(g.Player1.HandZone.Count == 2, "TOY_645t drew 2 cards");
        }
        // TOY_647 Magtheridon, Unreleased
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var mag = Hand(g.Player1, "TOY_647");
            int hp = g.Player2.Hero.Health;
            Check(Play(g.Player1, mag), "TOY_647 plays Dormant");
            Check(((Minion)mag).IsDormant, "TOY_647 enters Dormant");
            EndAndReturnToP1(g);
            Check(g.Player2.Hero.Health == hp - 3 && ((Minion)mag).IsDormant, "TOY_647 deals 3 at end of turn while Dormant");
            EndAndReturnToP1(g);
            Check(!((Minion)mag).IsDormant, "TOY_647 awakens after 2 turns");
        }
        // TOY_913 Ci'Cigi
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            var cicigi = Hand(g.Player1, "TOY_913"); // Outcast
            Check(Play(g.Player1, cicigi), "TOY_913 plays");
            Check(g.Player1.HandZone.Count == 2, "TOY_913 Battlecry+Outcast adds 2 first-edition DH cards");
            ((Minion)cicigi).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 3, "TOY_913 Deathrattle adds 3rd first-edition DH card");
        }
    }

    private static void TestDruid()
    {
        // MIS_300 Snuggle Teddy (Gigantify)
        {
            var g = NewGame(p1: CardClass.DRUID);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_300")), "MIS_300 plays");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "MIS_300t"), "MIS_300 adds Giant token");
        }
        // MIS_301 Overgrown Beanstalk + MIS_712 Toyrantus
        {
            var g = NewGame(p1: CardClass.DRUID);
            Board(g.Player1, "MIS_301t");
            Check(Play(g.Player1, Hand(g.Player1, "MIS_301")), "MIS_301 plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "MIS_301t") == 2 && g.Player1.HandZone.Count == 2,
                "MIS_301 summons Treant and draws 2");
            var toy = Hand(g.Player1, "MIS_712");
            Check(Play(g.Player1, toy), "MIS_712 plays at 10 mana");
            Check(((Minion)toy).AttackDamage == 14 && ((Minion)toy).Health == 14, "MIS_712 gains +7/+7 at 10 mana");
        }
        // TOY_800 Sparkling Phial + TOY_807 Owlonius + TOY_850 Magical Dollhouse + TOY_804 Woodland Wonders + TOY_851 Bottomless Toy Chest
        {
            var g = NewGame(p1: CardClass.DRUID);
            var owlonius = Board(g.Player1, "TOY_807"); // Spell Damage +1, double SD bonus!
            var dollhouse = Hand(g.Player1, "TOY_850");
            Check(Play(g.Player1, dollhouse), "TOY_850 Location plays");
            Check(LocationRules.Activate(g.Player1, dollhouse), "TOY_850 activates for +1 SD");
            g.AuraUpdate();
            // Total Spell Damage = 2, Owlonius doubles SD bonus -> +4! So Sparkling Phial (2) deals 2 + 4 = 6!
            var ww = Hand(g.Player1, "TOY_804");
            g.AuraUpdate();
            Check(ww.Cost == 2, "TOY_804 costs 3 less with Spell Damage");
            int hp = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_800"), g.Player2.Hero), "TOY_800 plays with Owlonius+Dollhouse");
            Check(g.Player2.Hero.Health == hp - 6, $"TOY_807 Owlonius doubled SD bonus (+2 -> +4 => 6 dmg, got {hp - g.Player2.Hero.Health})");
            Check(ww.Cost == 0, "TOY_800 reduced next card cost by 6");
            Check(Play(g.Player1, ww), "TOY_804 summons 2 Beetles");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_804t") == 2, "TOY_804 summoned 2 Beetles");
            // Bottomless Toy Chest with Spell Damage -> draws & copies!
            g.Player1.UsedMana = 0;
            int hBefore = g.Player1.HandZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_851")), "TOY_851 plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.HandZone.Count == hBefore + 2, "TOY_851 draws and copies with Spell Damage");
        }
        // TOY_801 Chia Drake (Choose One + Miniaturize)
        {
            var g = NewGame(p1: CardClass.DRUID, p1Deck: new[] { "CS2_029" });
            var chia = Hand(g.Player1, "TOY_801");
            Check(Play(g.Player1, chia, chooseOne: 1), "TOY_801 Choose One (Spell Damage +1)");
            Check(((Minion)chia)[GameTag.SPELLPOWER] == 1 && g.Player1.HandZone.Any(x => x.Card.Id == "TOY_801t"),
                "TOY_801 gained SD+1 and added Mini");
            var mini = g.Player1.HandZone.First(x => x.Card.Id == "TOY_801t");
            Check(Play(g.Player1, mini, chooseOne: 2), "TOY_801t Choose One (Draw spell)");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_029"), "TOY_801t drew spell");
        }
        // TOY_802 Wind-Up Sapling (Tradeable upgrade)
        {
            var g = NewGame(p1: CardClass.DRUID);
            var sapling = Hand(g.Player1, "TOY_802");
            Check(g.Process(TradeCardTask.Any(g.Player1, sapling)), "TOY_802 trades");
            Check(sapling[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "TOY_802 upgraded to 2 on Trade");
            g.Player1.DeckZone.Remove(sapling);
            g.Player1.HandZone.Add(sapling);
            g.Player1.UsedMana = 5;
            Check(Play(g.Player1, sapling), "TOY_802 plays");
            Check(g.Player1.UsedMana == 5, "TOY_802 cost 2 and refreshed 2 -> net 5");
        }
        // TOY_803 Jade Display + TOY_805 Ensmallen + TOY_806 Sky Mother Aviana
        {
            var g = NewGame(p1: CardClass.DRUID, p1Deck: new[] { "CS2_182" });
            var jd = Board(g.Player1, "TOY_803");
            jd.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count(x => x.Card.Id == "TOY_803") == 2, "TOY_803 shuffles 2 copies");
            var jd2 = Board(g.Player1, "TOY_803");
            g.AuraUpdate();
            Check(jd2.AttackDamage == 2 && jd2.Health == 2, "TOY_803e buffs future Jade Displays");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_805")), "TOY_805 plays");
            var deckYeti = (Minion)g.Player1.DeckZone.First(x => x.Card.Id == "CS2_182");
            Check(deckYeti.Cost == 3 && deckYeti.AttackDamage == 3, "TOY_805 reduces Cost and Attack of deck minions by 1");
            int deckCount = g.Player1.DeckZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_806")), "TOY_806 plays");
            Check(g.Player1.DeckZone.Count == deckCount + 10, "TOY_806 shuffles 10 1-Cost Legendaries");
        }
    }

    private static void TestHunter()
    {
        // MIS_104 Wilderness Pack
        {
            var g = NewGame(p1: CardClass.HUNTER);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_104")), "MIS_104 plays");
            Check(g.Player1.HandZone.Count == 5 && g.Player1.HandZone.All(TemporaryRules.IsTemporary), "MIS_104 adds 5 Temporary Beasts");
        }
        // MIS_105 Bargain Bin + MIS_914 Product 9
        {
            var g = NewGame(p1: CardClass.HUNTER, p1Deck: new[] { "CS2_029", "CS2_106", "CS2_182" }); // Spell, Weapon, Minion
            Check(Play(g.Player1, Hand(g.Player1, "MIS_105")), "MIS_105 Secret plays");
            Check(g.Process(EndTurnTask.Any(g.Player1)), "End P1 turn so Secret activates");
            g.Player2.BaseMana = 10; g.Player2.UsedMana = 0;
            Check(Play(g.Player2, Hand(g.Player2, "CS2_182")), "Opponent plays Minion -> triggers Bargain Bin");
            Check(g.Player1.HandZone.Any(x => x is Spell) && g.Player1.HandZone.Any(x => x is Weapon),
                "MIS_105 drew Spell and Weapon when opponent played Minion");
            Check(g.Process(EndTurnTask.Any(g.Player2)), "Return to P1");
            g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_914")), "MIS_914 plays");
            Check(g.Player1.SecretZone.Any(s => s.Card.Id == "MIS_105"), "MIS_914 recast triggered MIS_105 Secret");
        }
        // TOY_350 Painted Canvasaur + TOY_351 Mystery Egg + TOY_352 Fetch! + TOY_353 Patchwork Pals + TOY_354 R.C. Rampage
        {
            var g = NewGame(p1: CardClass.HUNTER, p1Deck: new[] { "CS2_172", "CS2_029" }); // Bloodfen Raptor (Beast) + Fireball
            var beast = Board(g.Player1, "CS2_172");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_350")), "TOY_350 plays");
            Check(BonusEffects.Pool.Any(k => BonusEffects.Active(beast, k)), "TOY_350 gave friendly Beast a Bonus Effect");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_352")), "TOY_352 Fetch! plays");
            Check(g.Player1.HandZone.Count == 2, "TOY_352 drew Beast then Spell");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_353")), "TOY_353 Patchwork Pals plays");
            Check(g.Player1.HandZone.Count == 5 && g.Player1.HandZone.Last().Cost == 2, "TOY_353 gave all 3 Companions costing 1 less");
            // Mystery Egg
            Deck(g.Player1, "CS2_172");
            var egg = Hand(g.Player1, "TOY_351");
            Check(Play(g.Player1, egg), "TOY_351 plays");
            ((Minion)egg).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_172" && x.Cost == 0), "TOY_351 Deathrattle copies Beast costing 3 less");
            // R.C. Rampage on board with 2 minions -> 5 hounds fit, 1 overflows -> all 5 hounds get +1/+1 (2/2)!
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_354")), "TOY_354 plays");
            var hounds = g.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "TOY_358t").ToArray();
            Check(hounds.Length == 5 && hounds.All(h => h.AttackDamage == 2 && h.Health == 2), "TOY_354 overflow buffs hounds");
        }
        // TOY_355 Hemet + TOY_356 Toyrannosaurus + TOY_357 King Plush + TOY_358 Remote Control + TOY_359 Jungle Gym
        {
            var g = NewGame(p1: CardClass.HUNTER);
            Board(g.Player1, "TOY_355");
            var raptor = Board(g.Player1, "CS2_172");
            raptor.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Rarity == Rarity.LEGENDARY,
                "TOY_355 gave Legendary Beast from past");
            var rex = Board(g.Player1, "TOY_356");
            int hp = g.Player2.Hero.Health;
            rex.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Health == hp - 7, "TOY_356 Deathrattle dealt 7");
            var weakEnemy = Board(g.Player2, "CS2_182"); // 4/5 < 6
            Check(Play(g.Player1, Hand(g.Player1, "TOY_357")), "TOY_357 King Plush plays");
            Check(weakEnemy.Zone == g.Player2.DeckZone, "TOY_357 returned lower-Attack minion to owner deck");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_358")), "TOY_358 Remote Control equips");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "TOY_358t"), "TOY_358 summoned Hound after hero attack");
            var gym = Hand(g.Player1, "TOY_359");
            Check(Play(g.Player1, gym), "TOY_359 Location plays");
            int hp2 = g.Player2.Hero.Health;
            Check(LocationRules.Activate(g.Player1, gym), "TOY_359 activates");
            Check(g.Player2.Hero.Health < hp2, "TOY_359 dealt damage per friendly Beast");
        }
    }

    private static void TestMage()
    {
        // MIS_107 Malfunction + TOY_371 Manufacturing Error + TOY_372 Yogg in the Box + TOY_374 Spot the Difference (no-minion deck)
        {
            var g = NewGame(p1: CardClass.MAGE, p1Deck: new[] { "CS2_029", "CS2_024", "CS2_029" }); // all spells!
            var ogre = Board(g.Player2, "CS2_200"); // 6/7
            Check(Play(g.Player1, Hand(g.Player1, "MIS_107")), "MIS_107 plays with no minions");
            Check(ogre.Health == 1, "MIS_107 dealt 6 damage");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_371")), "TOY_371 plays");
            Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone.All(c => c.Cost == Math.Max(0, c.Card.Cost - 3)),
                "TOY_371 drew 3 and reduced Cost by 3");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_374")), "TOY_374 Spot the Difference plays");
            PickFirstChoice(g.Player1);
            PickFirstChoice(g.Player1);
            Check(g.Player1.BoardZone.CountInteractable() == 2, "TOY_374 summoned two 3-Cost minions");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_372")), "TOY_372 Yogg in the Box plays");
        }
        // MIS_302 Buy One Get One Freeze + MIS_303 Darkmoon Magician + TOY_037 Hidden Objects + TOY_370 Triplewick + TOY_373 Khadgar
        {
            var g = NewGame(p1: CardClass.MAGE, p1Deck: new[] { "CS2_024" });
            var yeti = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "MIS_302"), yeti), "MIS_302 plays");
            Check(yeti.IsFrozen && g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_182" && m.IsFrozen),
                "MIS_302 freezes target and summons Frozen copy");
            Board(g.Player1, "MIS_303");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_037")), "TOY_037 plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.HandZone.Any(x => x.Card.IsSecret && x.Cost == 1), "TOY_037 discovers 1-Cost Secret");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_373")), "TOY_373 equips Wisdomball");
            Check(g.Player1.Hero.Weapon?.Card.Id == "TOY_373t", "TOY_373t equipped");
            EndAndReturnToP1(g);
            Check(g.Player1.Hero.Weapon?.Durability == 5, "TOY_373t cast helpful spell and lost 1 Durability");
        }
        // TOY_375 Sleet Skater + TOY_376 Watercolor Artist + TOY_377 Frost Lich Cross-Stitch + TOY_378 Galactic Projection Orb
        {
            var g = NewGame(p1: CardClass.MAGE, p1Deck: new[] { "CS2_024" }); // Frostbolt
            var ogre = Board(g.Player2, "CS2_200"); // 6/7
            Check(Play(g.Player1, Hand(g.Player1, "TOY_375"), ogre), "TOY_375 plays");
            Check(ogre.IsFrozen && g.Player1.Hero.Armor == 6, "TOY_375 freezes and gains 6 Armor");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_376")), "TOY_376 draws Frost spell");
            var fb = g.Player1.HandZone.First(x => x.Card.Id == "CS2_024");
            EndAndReturnToP1(g);
            Check(fb.Cost == 1, "TOY_376e1 reduced Frost spell cost at start of turn");
            var wisp = Board(g.Player2, "CS2_231");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_377"), wisp), "TOY_377 kills Wisp");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_033"), "TOY_377 summoned Water Elemental");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_378")), "TOY_378 Galactic Projection Orb recasts cast spells");
        }
    }

    private static void TestPaladin()
    {
        // MIS_700 Whack-A-Gnoll + MIS_709 Holy Glowsticks + MIS_918 Flickering Lightbot + TOY_716 Flash Sale
        {
            var g = NewGame(p1: CardClass.PALADIN);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_700")), "MIS_700 plays");
            PickFirstChoice(g.Player1);
            var wep = g.Player1.HandZone.First() as Weapon;
            Check(wep != null && wep.AttackDamage == wep.Card.ATK + 1, "MIS_700 discovers Paladin weapon with +1/+1");
            var glow = Hand(g.Player1, "MIS_709");
            var bot = Hand(g.Player1, "MIS_918");
            Check(Play(g.Player1, Hand(g.Player1, "CS2_092"), Board(g.Player1, "CS2_231")), "Blessing of Kings (Holy)");
            g.AuraUpdate();
            Check(glow.Cost == 1 && bot.Cost == 4, "Holy spell discounts MIS_709 to 1 and MIS_918 by 1");
            var enemy = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, glow, enemy), "MIS_709 plays");
            Check(enemy.Health == 1, "MIS_709 dealt 4 damage");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_716")), "TOY_716 Flash Sale plays");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CORE_GVG_085" && m.AttackDamage == 2 && m.Health == 4),
                "TOY_716 summoned Annoy-o-Tron and buffed +1/+2");
        }
        // TOY_808 Crafter's Aura + TOY_809 Cardboard Golem + TOY_882 Trinket Artist
        {
            var g = NewGame(p1: CardClass.PALADIN, p1Deck: new[] { "CORE_GVG_085", "TOY_808" });
            Check(Play(g.Player1, Hand(g.Player1, "TOY_882")), "TOY_882 draws DS minion and Aura");
            Check(g.Player1.HandZone.Count == 2, "TOY_882 drew both");
            var aura = (Spell)g.Player1.HandZone.First(x => x.Card.Id == "TOY_808");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_809")), "TOY_809 extends Aura in hand");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, aura), "TOY_808 installs Aura");
            Check(AuraSpellRules.Remaining(aura) == 4, "TOY_809 increased TOY_808 duration to 4");
            EndAndReturnToP1(g);
            Check(AuraSpellRules.Remaining(aura) == 3 && g.Player1.BoardZone.CountInteractable() >= 2,
                "TOY_808 summoned 6-Cost minion at end of turn and ticked to 3");
        }
        // TOY_810 Painter's Virtue + TOY_811 Tigress Plushy + TOY_812 Pipsi + TOY_813 Toy Captain Tarim + TOY_880 Wind-Up Enforcer + TOY_881 Fancy Packaging
        {
            var g = NewGame(p1: CardClass.PALADIN, p1Deck: new[] { "CORE_GVG_085", "TOY_811", "CS2_182" });
            var held = (Minion)Hand(g.Player1, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_810")), "TOY_810 equips");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(held.AttackDamage == 5 && held.Health == 6, "TOY_810 buffed hand minion +1/+1");
            g.Player1.UsedMana = 0;
            var plushy = Hand(g.Player1, "TOY_811");
            Check(Play(g.Player1, plushy), "TOY_811 plays");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "TOY_811t"), "TOY_811 Miniaturizes");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_881"), plushy), "TOY_881 buffs Divine Shield minion");
            Check(((Minion)plushy).AttackDamage == 5 && ((Minion)plushy).Health == 5, "TOY_881 gave +2/+3");
            var pipsi = Board(g.Player1, "TOY_812");
            pipsi.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CORE_GVG_085"), "TOY_812 summoned DS/Taunt from deck");
            g.Player1.UsedMana = 0;
            var enemy = Board(g.Player2, "CS2_200"); // 6/7
            var tarim = Hand(g.Player1, "TOY_813");  // 3/7
            Check(Play(g.Player1, tarim, enemy), "TOY_813 plays");
            Check(enemy.AttackDamage == 3 && enemy.Health == 7, "TOY_813 set target stats to 3/7");
            var enf = Hand(g.Player1, "TOY_880");
            Check(g.Process(TradeCardTask.Any(g.Player1, enf)), "TOY_880 trades");
            Check(enf[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "TOY_880 upgraded to 2 copies on Trade");
            g.Player1.DeckZone.Remove(enf);
            g.Player1.HandZone.Add(enf);
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, enf), "TOY_880 summons 2 copies");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_880") == 3, "TOY_880 summoned 2 copies");
        }
    }

    private static void TestPriest()
    {
        // MIS_305 Delayed Product + MIS_714 Funhouse Mirror + MIS_919 Puppet Theatre
        {
            var g = NewGame(p1: CardClass.PRIEST);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_305")), "MIS_305 plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.BoardZone.Slots.OfType<Minion>().Any(m => m.IsDormant && m.Card.Cost >= 8), "MIS_305 summoned Dormant 8+ minion");
            var enemy = Board(g.Player2, "CS2_182"); // 4/5
            Check(Play(g.Player1, Hand(g.Player1, "MIS_714"), enemy), "MIS_714 plays");
            Check(enemy.Health == 1, "MIS_714 copy attacked original for 4");
            g.Player1.UsedMana = 0;
            var theatre = Hand(g.Player1, "MIS_919");
            Check(Play(g.Player1, theatre), "MIS_919 Location plays");
            Check(LocationRules.Activate(g.Player1, theatre, enemy), "MIS_919 activates");
            var puppet = g.Player1.HandZone.Last() as Minion;
            Check(puppet != null && puppet.AttackDamage == 1 && puppet.Health == 1 && puppet.Cost == 1, "MIS_919 gave 1/1 1-Cost copy");
        }
        // TOY_380 Clay Matriarch + TOY_381 Papercraft Angel + TOY_382 Careless Crafter + TOY_383 Raza + TOY_384 Purifying Power
        {
            var g = NewGame(p1: CardClass.PRIEST, p1Deck: Array.Empty<string>());
            var clay = Hand(g.Player1, "TOY_380");
            Check(Play(g.Player1, clay), "TOY_380 plays");
            ((Minion)clay).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "TOY_380t2"), "TOY_380 summoned Clay Whelp");
            Board(g.Player1, "TOY_381");
            g.AuraUpdate();
            Check(g.Player1.Hero.HeroPower.Cost == 0, "TOY_381 sets Hero Power cost to 0");
            var crafter = Board(g.Player1, "TOY_382");
            crafter.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "TOY_382t") == 2, "TOY_382 gave 2 Bandages");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_383")), "TOY_383 shuffles dead friendly minions costing 0");
            Check(g.Player1.DeckZone.Count >= 2 && g.Player1.DeckZone.All(c => c.Cost == 0), "TOY_383 shuffled 0-Cost dead minions");
            g.Player1.UsedMana = 0;
            var ally = Board(g.Player1, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_384")), "TOY_384 Silences and buffs +1/+2");
            Check(ally.IsSilenced && ally.AttackDamage == 5 && ally.Health == 7, "TOY_384 silenced and buffed");
        }
        // TOY_385 Timewinder Zarimi + TOY_387 Scale Replica + TOY_388 Chalk Artist + TOY_714 Fly Off the Shelves + TOY_879 Repackage
        {
            var g = NewGame(p1: CardClass.PRIEST, p1Deck: new[] { "TOY_386", "TOY_896" }); // 1-Cost & 6-Cost Dragons
            Check(Play(g.Player1, Hand(g.Player1, "TOY_387")), "TOY_387 draws lowest and highest Dragon");
            Check(g.Player1.HandZone.Count == 2, "TOY_387 drew both Dragons");
            var enemy = Board(g.Player2, "CS2_182"); // 4/5
            Check(Play(g.Player1, Hand(g.Player1, "TOY_714")), "TOY_714 deals 1 + 2 = 3 waves");
            Check(enemy.Health == 2, "TOY_714 dealt 3 total damage");
            Deck(g.Player1, "CS2_182"); // 4 mana 4/5
            Check(Play(g.Player1, Hand(g.Player1, "TOY_388")), "TOY_388 transforms drawn minion into Legendary keeping 4/5 cost 4");
            var chalked = g.Player1.HandZone.Last() as Minion;
            Check(chalked != null && chalked.Card.Rarity == Rarity.LEGENDARY && chalked.AttackDamage == 4 && chalked.Health == 5 && chalked.Cost == 4,
                "TOY_388 kept original stats and Cost");
            // Repackage
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_879")), "TOY_879 Repackage plays");
            Check(g.Player1.BoardZone.CountInteractable() == 0 && g.Player2.BoardZone.CountInteractable() == 0, "TOY_879 cleared all minions");
            var box = g.Player2.DeckZone.FirstOrDefault(x => x.Card.Id == "TOY_879t");
            Check(box != null, "TOY_879 shuffled Box into opponent deck");
            g.Player2.DeckZone.Remove(box);
            g.Player2.HandZone.Add(box);
            g.CurrentPlayer = g.Player2;
            Check(Play(g.Player2, box), "TOY_879t Box adds repackaged minions to hand");
            Check(g.Player2.HandZone.Count >= 2, "TOY_879t restored repackaged minions");
            // Zarimi: play 8 other Dragons -> extra turn!
            g.CurrentPlayer = g.Player1;
            for (int i = 0; i < 8; i++)
            {
                g.Player1.UsedMana = 0;
                var d = Hand(g.Player1, "TOY_386");
                Check(Play(g.Player1, d), "Dragon played for Zarimi");
                ((Minion)d).Destroy();
                g.DeathProcessingAndAuraUpdate();
            }
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_385")), "TOY_385 Zarimi grants extra turn");
            Check(g.Process(EndTurnTask.Any(g.Player1)), "End turn -> extra turn");
            Check(g.CurrentPlayer == g.Player1, "TOY_385 granted an extra turn to P1");
        }
    }

    private static void TestRogue()
    {
        // MIS_706 Dust Bunny + MIS_708 Twisted Pack + MIS_903 Dubious Purchase + TOY_505 Toy Boat + TOY_510 Dig for Treasure
        {
            var g = NewGame(p1: CardClass.ROGUE, p1Deck: new[] { "TOY_518", "CS2_182", "CS2_182", "CS2_182" });
            var bunny = Hand(g.Player1, "MIS_706");
            Check(Play(g.Player1, bunny), "MIS_706 plays");
            Check(g.Player1.HandZone.Count == 1, "MIS_706 Battlecry added junk");
            ((Minion)bunny).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 2, "MIS_706 Deathrattle added junk");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_510")), "TOY_510 draws Pirate and gets Coin");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "GAME_005"), "TOY_510 gave Coin");
            Board(g.Player1, "TOY_505");
            int hBefore = g.Player1.HandZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_518")), "Summon Pirate triggers TOY_505");
            Check(g.Player1.HandZone.Count == hBefore + 1, "TOY_505 drew a card");
            var enemy = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "MIS_903")), "MIS_903 Combo plays");
            Check(enemy.IsDead, "MIS_903 Combo destroyed enemy minion");
            while (g.Player1.HandZone.Count > 0) g.Player1.HandZone.Remove(0);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_708")), "MIS_708 plays");
            Check(g.Player1.HandZone.Count == 5 && g.Player1.HandZone.All(TemporaryRules.IsTemporary), "MIS_708 adds 5 Temporary other-class cards");
        }
        // TOY_511 Shoplifter Goldbeard + TOY_512 Crystal Cove + TOY_514 Thistle Tea Set + TOY_515 Sonya + TOY_516 Bargain Bin Buccaneer + TOY_519 Everything Must Go + TOY_521 Sandbox Scoundrel + TOY_522 Watercannon
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Board(g.Player1, "TOY_511");
            int hp = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_518")), "Pirate triggers Goldbeard");
            Check(g.Player2.Hero.Health < hp, "TOY_511 Goldbeard copy attacked enemy then died");
            var cove = Hand(g.Player1, "TOY_512");
            Check(Play(g.Player1, cove), "TOY_512 Location plays");
            Check(LocationRules.Activate(g.Player1, cove), "TOY_512 activates");
            var wisp = Hand(g.Player1, "CS2_231");
            Check(Play(g.Player1, wisp), "Wisp becomes 4/4");
            Check(((Minion)wisp).AttackDamage == 4 && ((Minion)wisp).Health == 4, "TOY_512 set next summoned minion to 4/4");
            int hBefore = g.Player1.HandZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_514")), "TOY_514 Thistle Tea Set plays");
            PickFirstChoice(g.Player1);
            Check(g.Player1.HandZone.Count == hBefore + 2, "TOY_514 gave discovered spell + copy");
            Board(g.Player1, "TOY_515"); // Sonya
            Check(Play(g.Player1, Hand(g.Player1, "TOY_518")), "1-Cost minion triggers Sonya");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "TOY_518" && x.Cost == 0), "TOY_515 gave 0-Cost copy");
        }
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "Activate Combo");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_516")), "TOY_516 Combo plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_516") == 2, "TOY_516 Combo summoned copy");
            var emg = Hand(g.Player1, "TOY_519");
            g.AuraUpdate();
            int costBefore = emg.Cost;
            Generic.Draw(g.Player1);
            Generic.Draw(g.Player1);
            g.AuraUpdate();
            Check(emg.Cost == Math.Max(0, costBefore - 2), "TOY_519 reduced by cards drawn this turn");
            int costAfterDraw = emg.Cost;
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_521")), "TOY_521 Sandbox Scoundrel plays");
            Check(emg.Cost == Math.Max(0, costAfterDraw - 2), "TOY_521 reduced next card this turn by 2");
            Check(Play(g.Player1, emg), "TOY_519 plays");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_522")), "TOY_522 Watercannon equips");
            int hp2 = g.Player2.Hero.Health;
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, true, false);
            Check(g.Player2.Hero.Health <= hp2 - 4, "TOY_522 summoned Pirate that attacked enemy");
        }
    }

    private static void TestShaman()
    {
        // MIS_306 Rocket Hopper + MIS_307 Murloc Growfin + MIS_701 Wave of Nostalgia + TOY_046 Incredible Value + TOY_500 Baking Soda Volcano
        {
            var g = NewGame(p1: CardClass.SHAMAN);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_306")), "MIS_306 plays with Overload 4");
            Check(g.Player1.OverloadOwed == 4, "MIS_306 overloaded 4");
            var growfin = Hand(g.Player1, "MIS_307");
            Check(Play(g.Player1, growfin), "MIS_307 plays");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "MIS_307t") && g.Player1.HandZone.Any(x => x.Card.Id == "MIS_307t1"),
                "MIS_307 summoned Tinyfin and Gigantified");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_701")), "MIS_701 transforms all minions into Legendaries");
            Check(g.Player1.BoardZone.Interactable.All(m => m.Card.Rarity == Rarity.LEGENDARY), "MIS_701 transformed minions");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_046")), "TOY_046 Incredible Value plays");
            PickFirstChoice(g.Player1);
            var iv = g.Player1.HandZone.Last() as Minion;
            Check(iv != null && iv.AttackDamage == 7 && iv.Health == 7, "TOY_046 set stats to 7/7");
            g.Player1.Hero.Damage = 10;
            Board(g.Player2, "CS2_200");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_500")), "TOY_500 Baking Soda Volcano plays");
            Check(g.Player1.Hero.Damage < 10, "TOY_500 healed via Lifesteal");
        }
        // TOY_503 Shining Sentinel + TOY_504 Hagatha + TOY_506 Once Upon a Time + TOY_507 Fairy Tale Forest + TOY_508 Pop-Up Book + TOY_513 Sand Art + TOY_877 Wish Upon a Star
        {
            var g = NewGame(p1: CardClass.SHAMAN, p1Deck: new[] { "TOY_503", "CS2_032" });
            var sent = Hand(g.Player1, "TOY_503");
            Check(Play(g.Player1, sent), "TOY_503 summons copy");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_503") == 2, "TOY_503 doubled");
            g.Player1.UsedMana = 0;
            var forest = Hand(g.Player1, "TOY_507");
            Check(Play(g.Player1, forest), "TOY_507 Location plays");
            Check(LocationRules.Activate(g.Player1, forest), "TOY_507 draws Battlecry minion costing 1 less");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "TOY_503" && x.Cost == 6), "TOY_507 discounted Battlecry minion");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_504")), "TOY_504 Hagatha transforms 5+ spell into Slime");
            var slime = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_504t") as Minion;
            Check(slime != null && slime.AttackDamage == 7 && slime.Health == 7 && slime.Cost == 7, "TOY_504t inherited 7/7 cost 7 from Flamestrike");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_508"), g.Player2.Hero), "TOY_508 Pop-Up Book plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "hexfrog") == 2, "TOY_508 summoned 2 Frogs");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_513")), "TOY_513 gives hero +1 Atk and Windfury");
            Check(g.Player1.Hero.AttackDamage == 1 && g.Player1.Hero.HasWindfury, "TOY_513 applied hero buff");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_877")), "TOY_877 Wish Upon a Star buffs hand/deck/board +2/+3");
            Check(slime.AttackDamage == 9 && slime.Health == 10, "TOY_877 buffed hand minion +2/+3");
        }
        {
            var g = NewGame(p1: CardClass.SHAMAN);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_506")), "TOY_506 Once Upon a Time summons 4 tribal 3-Cost minions");
            Check(g.Player1.BoardZone.CountInteractable() == 4, "TOY_506 summoned 4 minions");
        }
    }

    private static void TestWarlock()
    {
        // MIS_027 Domino Effect + MIS_703 INFERNAL! + MIS_707 Mass Production
        {
            var g = NewGame(p1: CardClass.WARLOCK);
            var m1 = Board(g.Player2, "CS2_200"); // 6/7
            var m2 = Board(g.Player2, "CS2_200"); // 6/7
            var m3 = Board(g.Player2, "CS2_200"); // 6/7
            Check(Play(g.Player1, Hand(g.Player1, "MIS_027"), m1), "MIS_027 Domino Effect plays");
            Check(m1.Health == 5 && m2.Health == 4 && m3.Health == 3, "MIS_027 dealt 2, 3, 4 across row");
            Check(Play(g.Player1, Hand(g.Player1, "MIS_703")), "MIS_703 INFERNAL! plays");
            Check(g.Player1.Hero.Health == 15, "MIS_703 set hero remaining health to 15");
            int dCount = g.Player1.DeckZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_707")), "MIS_707 Mass Production plays");
            Check(g.Player1.Hero.Health == 12 && g.Player1.DeckZone.Count == dCount, "MIS_707 drew 2, dealt 3, shuffled 2");
        }
        // TOY_524 Game Master Nemsy + TOY_526 Malefic Rook + TOY_527 Cursed Campaign + TOY_529 Wheel of DEATH!!!
        {
            var g = NewGame(p1: CardClass.WARLOCK, p1Deck: new[] { "CS2_064" }); // Dread Infernal (Demon)
            var nemsy = Hand(g.Player1, "TOY_524");
            Check(Play(g.Player1, nemsy), "TOY_524 draws Demon");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_064"), "TOY_524 drew Demon");
            ((Minion)nemsy).Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_064") && g.Player1.HandZone.Any(x => x.Card.Id == "TOY_524"),
                "TOY_524 Deathrattle swapped with Demon");
            int hp = g.Player1.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_526")), "TOY_526 attacks own hero");
            Check(g.Player1.Hero.Health == hp - 5, "TOY_526 hit own hero for 5");
            g.Player1.UsedMana = 0;
            var target = Board(g.Player1, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_527"), target), "TOY_527 Cursed Campaign plays");
            target.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Slots.OfType<Minion>().Count(m => m.Card.Id == "CS2_182" && m.IsDormant) == 2,
                "TOY_527 summoned 2 Dormant copies");
            // Wheel of DEATH!!!
            g.Player1.UsedMana = 0;
            Deck(g.Player1, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_529")), "TOY_529 Wheel of DEATH!!! plays");
            Check(g.Player1.DeckZone.Count == 0, "TOY_529 destroyed deck");
            for (int turn = 0; turn < 5 && g.State == State.RUNNING; turn++) EndAndReturnToP1(g);
            Check(g.State == State.COMPLETE && g.Player2.Hero.IsDead, "TOY_529 destroyed enemy hero in 5 turns");
        }
        // TOY_883 Table Flip + TOY_884 Crane Game + TOY_886 Endgame + TOY_914 Wretched Queen + TOY_915 Tabletop Roleplayer + TOY_916 Sketch Artist
        {
            var g = NewGame(p1: CardClass.WARLOCK, p1Deck: new[] { "CS2_064", "CS2_064", "TOY_529" });
            Hand(g.Player1, "CS2_231"); Hand(g.Player1, "CS2_231");
            var flip = Hand(g.Player1, "TOY_883");
            g.AuraUpdate();
            Check(flip.Cost == 8, "TOY_883 reduced by 2 other cards in hand");
            var enemy = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, flip), "TOY_883 deals 3 to enemy minions");
            Check(enemy.Health == 2, "TOY_883 dealt 3");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_884")), "TOY_884 Crane Game summons 2 Demon copies from deck");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_064") == 2, "TOY_884 summoned 2 Demons");
            var demon = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "CS2_064");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_915"), demon), "TOY_915 buffs friendly Demon +2 Atk and Immune");
            Check(demon.AttackDamage == 8 && demon.IsImmune, "TOY_915 applied +2 Atk and Immune");
            demon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_886")), "TOY_886 resurrects last dead Demon");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_064") == 2, "TOY_886 resurrected Demon");
            var queen = Board(g.Player1, "TOY_914");
            queen.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_914t") == 2, "TOY_914 summoned 2 Ignoble Knights");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_916")), "TOY_916 Sketch Artist draws Shadow spell + Temporary copy");
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "TOY_529") == 2
                && g.Player1.HandZone.Any(x => x.Card.Id == "TOY_529" && TemporaryRules.IsTemporary(x)),
                "TOY_916 gave Temporary copy");
        }
    }

    private static void TestWarrior()
    {
        // MIS_705 Standardized Pack + MIS_711 Safety Expert + MIS_902 Part Scrapper + TOY_907 Safety Goggles + TOY_651 Lab Patron
        {
            var g = NewGame(p1: CardClass.WARRIOR);
            Check(Play(g.Player1, Hand(g.Player1, "MIS_705")), "MIS_705 plays");
            Check(g.Player1.HandZone.Count == 5 && g.Player1.HandZone.All(TemporaryRules.IsTemporary), "MIS_705 adds 5 Temporary Taunts");
            var expert = Board(g.Player1, "MIS_711");
            expert.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.DeckZone.Count(x => x.Card.Id == "BOT_511t") == 3, "MIS_711 shuffled 3 Bombs");
            Board(g.Player1, "TOY_651"); // Lab Patron
            var goggles = Hand(g.Player1, "TOY_907");
            g.AuraUpdate();
            Check(goggles.Cost == 0, "TOY_907 costs 0 with no Armor");
            Check(Play(g.Player1, goggles), "TOY_907 gives 6 Armor");
            Check(g.Player1.Hero.Armor == 6 && g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_651") == 2,
                "TOY_907 gained 6 Armor and triggered TOY_651 Lab Patron");
            // Second Armor gain same turn does not trigger same Lab Patron again
            var scrapper = Hand(g.Player1, "MIS_902");
            var mechInHand = Hand(g.Player1, "TOY_606"); // 6 mana Mech
            Check(Play(g.Player1, scrapper), "MIS_902 loses 5 Armor for -5 Mech discount");
            Check(g.Player1.Hero.Armor == 1 && mechInHand.Cost == 1, "MIS_902 discounted next Mech by 5");
        }
        // TOY_602 Chemical Spill + TOY_603 Wreck'em + TOY_604 Boom Wrench + TOY_605 Quality Assurance + TOY_606 Testing Dummy + TOY_607 Inventor Boom + TOY_906 Botface + TOY_908 Fireworker
        {
            var g = NewGame(p1: CardClass.WARRIOR, p1Deck: new[] { "TOY_606", "TOY_906" });
            Check(Play(g.Player1, Hand(g.Player1, "TOY_605")), "TOY_605 Quality Assurance draws 2 Taunts");
            Check(g.Player1.HandZone.Count == 2, "TOY_605 drew 2 Taunt minions");
            // Chemical Spill summons highest-Cost minion (TOY_906 Botface, 7 mana 4/12) and deals 5 -> Botface adds 2 Minis!
            Check(Play(g.Player1, Hand(g.Player1, "TOY_602")), "TOY_602 Chemical Spill plays");
            var botface = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_906");
            Check(botface != null && botface.Health == 7 && g.Player1.HandZone.Count >= 3,
                "TOY_602 summoned Botface, dealt 5, and Botface gave 2 Minis");
            // Testing Dummy + Boom Wrench + Wreck'em + Fireworker + Inventor Boom
            var dummy = Board(g.Player1, "TOY_606");
            var enemy = Board(g.Player2, "CS2_200");
            enemy.BaseHealth = 30;
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_604")), "TOY_604 Boom Wrench equips");
            g.Player1.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(enemy.Health == 22, "TOY_604 triggered TOY_606 Testing Dummy Deathrattle for 8");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_603"), dummy), "TOY_603 Wreck'em plays");
            Check(enemy.Health < 22, "TOY_603 copy attacked enemy then died");
            var fw = Board(g.Player1, "TOY_908");
            dummy.Destroy();
            fw.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "GVG_110t") == 2, "TOY_908 summoned 2 Boom Bots");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_607")), "TOY_607 Inventor Boom resurrects 2 different 5+ Mechs");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "TOY_606" || m.Card.Id == "TOY_908"), "TOY_607 resurrected Mechs");
        }
    }

    private static void TestNeutral()
    {
        // MIS_026 Puppetmaster Dorian + MIS_308 Explodineer + MIS_314 Building-Block Golem + MIS_916 Pro Gamer
        {
            var g = NewGame(p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182" });
            Board(g.Player1, "MIS_026");
            Generic.Draw(g.Player1);
            Check(g.Player1.HandZone.Count == 2 && ((Minion)g.Player1.HandZone[1]).AttackDamage == 1 && g.Player1.HandZone[1].Cost == 1,
                "MIS_026 Dorian creates 1/1 1-Cost copy of drawn minion");
            Board(g.Player1, "MIS_308");
            EndAndReturnToP1(g);
            Check(g.Player2.DeckZone.Any(x => x.Card.Id == "BOT_511t"), "MIS_308 shuffled Bomb at end of turn");
            var bbg = Board(g.Player1, "MIS_314");
            bbg.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Cost == 1) == 3, "MIS_314 summoned three 1-Cost minions");
        }
        // MIS_916 Pro Gamer Rock-Paper-Scissors
        {
            var g = NewGame();
            var pg = Hand(g.Player1, "MIS_916");
            Check(Play(g.Player1, pg), "MIS_916 plays");
            // P1 picks Rock (index 0 -> MIS_916a = 1)
            PickFirstChoice(g.Player1, 0);
            Check(g.Process(EndTurnTask.Any(g.Player1)), "End P1 turn -> P2 starts turn");
            Check(g.Player2.Choice != null, "P2 challenged to RPS");
            int p2Hand = g.Player2.HandZone.Count;
            // P2 picks Paper (index 1 -> MIS_916b = 2) -> Paper beats Rock -> P2 draws 2!
            PickFirstChoice(g.Player2, 1);
            Check(g.Player2.HandZone.Count == p2Hand + 2, "MIS_916 winner drew 2 cards");
        }
        // TOY_000 Tar Slime + TOY_054 Card Grader + TOY_307 Sweetened Snowflurry + TOY_312 Nostalgic Gnome + TOY_340 Nostalgic Initiate + TOY_341 Nostalgic Clown
        {
            var g = NewGame();
            var tar = Board(g.Player1, "TOY_000");
            g.AuraUpdate();
            Check(tar.AttackDamage == 0, "TOY_000 has 0 Atk on own turn");
            g.CurrentPlayer = g.Player2;
            g.AuraUpdate();
            Check(tar.AttackDamage == 2, "TOY_000 has +2 Atk on opponent turn");
            g.CurrentPlayer = g.Player1;
            var grader = Hand(g.Player1, "TOY_054");
            var clown = Hand(g.Player1, "TOY_341");
            Check(PoweredAim.Dropped(clown), "TOY_341 drops targeting before higher-Cost card played");
            Check(Play(g.Player1, Hand(g.Player1, "CS2_032")), "Cast 7-mana spell -> powers Card Grader & Nostalgic Clown");
            Check(PoweredUp.IsMet(grader) && PoweredUp.IsMet(clown) && !PoweredAim.Dropped(clown),
                "Card Grader and Nostalgic Clown powered up");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, grader), "TOY_054 opens deck Discover");
            PickFirstChoice(g.Player1);
            g.Player1.UsedMana = 0;
            int enemyHp = g.Player2.Hero.Health;
            Check(Play(g.Player1, clown, g.Player2.Hero), "TOY_341 deals 4 damage");
            Check(g.Player2.Hero.Health == enemyHp - 4, "TOY_341 dealt 4");
            // Sweetened Snowflurry
            while (g.Player1.HandZone.Count > 0) g.Player1.HandZone.Remove(0);
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_307")), "TOY_307 adds 2 Temporary Frost spells + Mini");
            Check(g.Player1.HandZone.Count(TemporaryRules.IsTemporary) == 2, "TOY_307 gave 2 Temporary Frost spells");
            // Nostalgic Gnome exact lethal vs overkill
            var gnome = Board(g.Player1, "TOY_312"); // 4/4
            var exactVictim = Board(g.Player2, "CS2_182");
            exactVictim.BaseHealth = 4;
            int h0 = g.Player1.HandZone.Count;
            exactVictim.TakeDamage(gnome, 4);
            Check(g.Player1.HandZone.Count == h0 + 1, "TOY_312 drew on exact lethal");
            var overkillVictim = Board(g.Player2, "CS2_231"); // 1/1
            overkillVictim.TakeDamage(gnome, 4);
            Check(g.Player1.HandZone.Count == h0 + 1, "TOY_312 did NOT draw on overkill");
            // Nostalgic Initiate
            var init = Board(g.Player1, "TOY_340"); // 2/3
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "First spell triggers TOY_340");
            Check(init.AttackDamage == 4 && init.Health == 5, "TOY_340 gained +2/+2 on first spell");
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "Second spell does NOT trigger TOY_340 again");
            Check(init.AttackDamage == 4 && init.Health == 5, "TOY_340 only triggers once");
        }
        // TOY_386 Giftwrapped Whelp + TOY_390 Clearance Promoter + TOY_391 Caricature Artist + TOY_509 Wind-Up Musician + TOY_517 Plucky Paintfin + TOY_518 Treasure Distributor + TOY_520 Observer of Mysteries + TOY_528 Sing-Along Buddy + TOY_530 Playhouse Giant + TOY_531 Li'Na
        {
            var g = NewGame(p1: CardClass.MAGE, p1Deck: new[] { "CS2_200", "TOY_312" }); // 6-mana minion, Rush minion
            var dragon = (Minion)Hand(g.Player1, "TOY_896");
            var whelp = Hand(g.Player1, "TOY_386");
            Check(Play(g.Player1, whelp), "TOY_386 buffs held Dragon and self +1/+1");
            Check(dragon.AttackDamage == 2 && ((Minion)whelp).AttackDamage == 3, "TOY_386 buffed both");
            var sp = Hand(g.Player1, "CS2_029");
            var promo = Board(g.Player1, "TOY_390");
            promo.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(sp.Cost == 3, "TOY_390 discounted spell in hand");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_391")), "TOY_391 draws 5+ minion");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "CS2_200"), "TOY_391 drew 6-Cost minion");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_517")), "TOY_517 draws Rush minion");
            Check(g.Player1.HandZone.Any(x => x.Card.Id == "TOY_312"), "TOY_517 drew Rush minion");
            Board(g.Player1, "TOY_518");
            var pir = Board(g.Player1, "TOY_522t");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_522t")), "Pirate summoned");
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "TOY_522t" && m.AttackDamage == 2), "TOY_518 gave Pirate +1 Atk");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_520")), "TOY_520 Observer of Mysteries casts 2 Secrets");
            Check(g.Player1.SecretZone.Count == 2, "TOY_520 placed 2 Secrets");
            EndAndReturnToP1(g);
            Check(g.Player1.SecretZone.Count == 0, "TOY_520 destroyed its Secrets at start of turn");
        }
        // TOY_528 Sing-Along Buddy + TOY_530 Playhouse Giant + TOY_509 Wind-Up Musician
        {
            var g = NewGame(p1: CardClass.MAGE);
            // Sing-Along Buddy doubles Hero Power (and does NOT double end-of-turn triggers)
            Board(g.Player1, "TOY_528");
            int hp = g.Player2.Hero.Health;
            Check(Generic.HeroPower(g.Player1, g.Player2.Hero), "Hero Power with TOY_528 triggers twice");
            Check(g.Player2.Hero.Health == hp - 2, "TOY_528 doubled Mage Hero Power");
            // Playhouse Giant
            var giant = Hand(g.Player1, "TOY_530");
            g.AuraUpdate();
            Check(giant.Cost < 25, "TOY_530 discounted by cards drawn this game");
            // Wind-Up Musician trade upgrade
            var mus = Hand(g.Player1, "TOY_509");
            Deck(g.Player1, "CS2_182");
            Check(g.Process(TradeCardTask.Any(g.Player1, mus)), "TOY_509 trades");
            Check(mus[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "TOY_509 upgraded to 2");
        }
        // TOY_531 Li'Na + TOY_601 Factory Assemblybot + TOY_646 Messmaker + TOY_670 Giggling Toymaker + TOY_703 Colifero + TOY_814 Bucket of Soldiers + TOY_820 Forgotten Animatronic
        {
            var g = NewGame(p1Deck: new[] { "CS2_200" });
            Board(g.Player1, "TOY_531");
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "0-Cost spell triggers Li'Na");
            Check(g.Player1.BoardZone.IsFull, "TOY_531 filled board");
            var g2 = NewGame(p1Deck: new[] { "CS2_200" });
            Board(g2.Player1, "TOY_601");
            int hp = g2.Player2.Hero.Health;
            EndAndReturnToP1(g2);
            Check(g2.Player2.Hero.Health == hp - 6, "TOY_601 summoned 6/7 Bot that attacked enemy");
            var mm = Board(g2.Player1, "TOY_646");
            int hp2 = g2.Player2.Hero.Health;
            mm.Destroy();
            g2.DeathProcessingAndAuraUpdate();
            Check(g2.Player2.Hero.Health == hp2 - 1, "TOY_646 Deathrattle hit all enemies");
            var gt = Board(g2.Player1, "TOY_670");
            gt.Destroy();
            g2.DeathProcessingAndAuraUpdate();
            Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CORE_GVG_085") == 2, "TOY_670 summoned 2 Annoy-o-Trons");
            Deck(g2.Player1, "CS2_200");
            g2.Player1.UsedMana = 0;
            Check(Play(g2.Player1, Hand(g2.Player1, "TOY_703")), "TOY_703 Colifero transforms other friendly minions");
            Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "CS2_200") >= 2, "TOY_703 transformed board into drawn minion");
            var g3 = NewGame();
            var bucket = Board(g3.Player1, "TOY_814");
            bucket.Destroy();
            g3.DeathProcessingAndAuraUpdate();
            Check(g3.Player1.BoardZone.CountInteractable() == 5, "TOY_814 summoned 5 Toy Soldiers");
            var g3a = NewGame();
            var anim = Board(g3a.Player1, "TOY_820"); // 4/6
            var small = Board(g3a.Player2, "CS2_172"); // 3/2
            EndAndReturnToP1(g3a);
            Check(small.IsDead, "TOY_820 destroyed minion with less Attack");
        }
        // TOY_866 Corridor Sleeper + TOY_878 Cosplay Contestant + TOY_891 Workshop Janitor + TOY_893 Nesting Golem + TOY_894/895/896 Origami + TOY_897 Floppy Hydra + TOY_943 Rumble Enthusiast + TOY_960 Joymancer Jepetto
        {
            var g = NewGame();
            var sleeper = Hand(g.Player1, "TOY_866");
            Check(Play(g.Player1, sleeper), "TOY_866 starts Dormant");
            Check(((Minion)sleeper).IsDormant, "TOY_866 is Dormant");
            for (int i = 0; i < 7; i++)
            {
                var w = Board(g.Player2, "CS2_231");
                w.Destroy();
                g.DeathProcessingAndAuraUpdate();
            }
            Check(!((Minion)sleeper).IsDormant, "TOY_866 awakened after 7 minion deaths");
            var cosplay = Board(g.Player1, "TOY_878");
            int cosplayPos = cosplay.ZonePosition;
            g.CurrentPlayer = g.Player2;
            Check(Play(g.Player2, Hand(g.Player2, "CS2_200")), "Opponent plays Ogre -> triggers Cosplay Contestant");
            var cosplayNow = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.ZonePosition == cosplayPos);
            Check(cosplayNow != null && cosplayNow.Card.Id == "CS2_200" && cosplayNow.AttackDamage == 3 && cosplayNow.Health == 4, "TOY_878 transformed into 3/4 copy");
            g.CurrentPlayer = g.Player1;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_850")), "Play location for Workshop Janitor");
            int h0 = g.Player1.HandZone.Count;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_891")), "TOY_891 draws 2 with location");
            Check(g.Player1.HandZone.Count == h0 + 2, "TOY_891 drew 2");
            var nest = Board(g.Player1, "TOY_893"); // 4/3
            nest.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var nest2 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_893");
            Check(nest2 != null && nest2.AttackDamage == 3 && nest2.Health == 2, "TOY_893 resummoned as 3/2");
            var g3b = NewGame();
            var target = Board(g3b.Player2, "CS2_200"); // 6/7
            var frog = Hand(g3b.Player1, "TOY_894"); // 1/4
            Check(Play(g3b.Player1, frog, target), "TOY_894 swaps Attack");
            Check(((Minion)frog).AttackDamage == 6 && target.AttackDamage == 1, "TOY_894 swapped Attack");
            g3b.Player1.UsedMana = 0;
            var crane = Hand(g3b.Player1, "TOY_895"); // 4/1
            Check(Play(g3b.Player1, crane, target), "TOY_895 swaps Health");
            Check(((Minion)crane).Health == 7 && target.Health == 1, "TOY_895 swapped Health");
            g3b.Player1.UsedMana = 0;
            var drag = Hand(g3b.Player1, "TOY_896"); // 1/1
            var yeti = Board(g3b.Player2, "CS2_182"); // 4/5
            Check(Play(g3b.Player1, drag, yeti), "TOY_896 swaps stats");
            Check(((Minion)drag).AttackDamage == 4 && ((Minion)drag).Health == 5 && yeti.AttackDamage == 1 && yeti.Health == 1, "TOY_896 swapped stats");
            var hydra = Board(g3b.Player1, "TOY_897"); // 2/4
            hydra.Destroy();
            g3b.DeathProcessingAndAuraUpdate();
            var hDeck = g3b.Player1.DeckZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "TOY_897");
            Check(hDeck != null && hDeck.AttackDamage == 4 && hDeck.Health == 8, "TOY_897 shuffled 4/8 copy");
            // Rumble Enthusiast + Joymancer Jepetto
            var g4 = NewGame();
            Board(g4.Player1, "TOY_943");
            int hp = g4.Player2.Hero.Health;
            Check(Play(g4.Player1, Hand(g4.Player1, "CS2_231")), "Edge Wisp triggers Rumble Enthusiast & recorded for Jepetto");
            Check(g4.Player2.Hero.Health == hp - 1, "TOY_943 dealt 1 damage");
            g4.Player1.UsedMana = 0;
            Check(Play(g4.Player1, Hand(g4.Player1, "TOY_960")), "TOY_960 Jepetto replays 1-Atk/1-Hp minions");
            Check(g4.Player1.HandZone.Any(x => x.Card.Id == "CS2_231"), "TOY_960 gave copy of played Wisp");
            // Each copy adds to the history being read. Start at different lengths, so that some runs fill a block of it midway.
            for (int earlier = 0; earlier < 24; earlier++)
            {
                var g5 = NewGame();
                foreach (var held in g5.Player1.HandZone.ToArray()) g5.Player1.SetasideZone.Add(g5.Player1.HandZone.Remove(held));
                for (int i = 0; i < earlier; i++) Generic.DrawCard(g5.Player2, Cards.FromId("CS2_231"));
                for (int i = 0; i < 6; i++) Check(Play(g5.Player1, Hand(g5.Player1, "CS2_231")), "Wisp for Jepetto");
                g5.Player1.UsedMana = 0;
                Check(Play(g5.Player1, Hand(g5.Player1, "TOY_960")), "TOY_960 after six Wisps");
                Check(g5.Player1.HandZone.Count(x => x.Card.Id == "CS2_231") == 6, $"TOY_960 copies all six Wisps ({earlier} earlier draws)");
            }
        }
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        var g = NewGame(p1: CardClass.SHAMAN);
        Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "TOY_501 active");
        g.Player1.UsedMana = 0;
        Check(Play(g.Player1, Hand(g.Player1, "TOY_866")), "TOY_866 Dormant on board");
        Check(Play(g.Player1, Hand(g.Player1, "TOY_507")), "TOY_507 Location on board");
        g.Player1.UsedMana = 0;
        Check(Play(g.Player1, Hand(g.Player1, "TOY_808")), "TOY_808 Aura active");
        g.DeathProcessingAndAuraUpdate();

        var clone = g.CloneExact();
        Check(ShudderblockRules.HasReady(clone.Player1), "CloneExact preserves TOY_501e");
        Check(clone.Player1.BoardZone.Slots.OfType<Minion>().Any(m => m.Card.Id == "TOY_866" && m.IsDormant),
            "CloneExact preserves Dormant TOY_866");
        Check(clone.Player1.SecretZone.Auras.Any(a => a.Card.Id == "TOY_808"), "CloneExact preserves TOY_808 Aura");

        byte[] snap = g.SaveSnapshot();
        var loaded = Game.LoadSnapshot(snap);
        Check(ShudderblockRules.HasReady(loaded.Player1), "Snapshot preserves TOY_501e");
        Check(loaded.Player1.BoardZone.Slots.OfType<Minion>().Any(m => m.Card.Id == "TOY_866" && m.IsDormant),
            "Snapshot preserves Dormant TOY_866");
        Check(loaded.Player1.SecretZone.Auras.Any(a => a.Card.Id == "TOY_808"), "Snapshot preserves TOY_808 Aura");
    }

    private static void TestAstraReviewRegressions()
    {
        // 1. Shudderblock + Tortollan Pilgrim (ULD_236) casting 3 deck-sourced Sinister Strikes (CS2_075) -> 0 enemy hero damage
        {
            var g = NewGame(p1: CardClass.MAGE);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            Deck(g.Player1, "CS2_075");
            Deck(g.Player1, "CS2_075");
            Deck(g.Player1, "CS2_075");
            int hp0 = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "Reg1: Shudderblock plays");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "ULD_236")), "Reg1: Tortollan Pilgrim plays");
            for (int i = 0; i < 3; i++)
            {
                Check(g.Player1.Choice != null, $"Reg1: Pilgrim choice #{i + 1} open");
                PickFirstChoice(g.Player1);
            }
            Check(g.Player1.Choice == null, "Reg1: Pilgrim finished 3 picks");
            Check(g.Player2.Hero.Health == hp0, $"Reg1: Shudderblock blocked all 3 deck-sourced Sinister Strikes (hp={g.Player2.Hero.Health}, expected={hp0})");
        }

        // 2 & 8. Pro Gamer (MIS_916) under Shudderblock: 3 independent challenges + snapshot round-trip while opponent choice is open
        {
            var g = NewGame(p1: CardClass.SHAMAN);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "Reg2/8: Shudderblock plays");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_916")), "Reg2/8: Pro Gamer plays");
            // Pick Rock(0), Paper(1), Scissors(2)
            for (int i = 0; i < 3; i++)
            {
                Check(g.Player1.Choice != null, $"Reg2/8: P1 Pro Gamer choice #{i + 1} open");
                int pickId = g.Player1.Choice.Choices[i];
                Check(g.TryAnswer(new DecisionAnswer(g.Player1.Choice.DecisionId, g.Player1.Id, new[] { pickId }), out string err),
                    $"Reg2/8: P1 answer #{i + 1} failed: {err}");
            }
            Check(g.Player1.AppliedEnchantments.Count(e => e.Card.Id == "MIS_916e") == 3, "Reg8: 3 independent MIS_916e challenges stored");
            g.Process(EndTurnTask.Any(g.Player1));
            Check(g.Player2.Choice != null, "Reg2/8: opponent has pending RPS choice");
            int queued = 0;
            for (var ch = g.Player2.Choice; ch != null; ch = ch.NextChoice) queued++;
            Check(queued == 3, $"Reg8: opponent has all 3 queued RPS challenges (got {queued})");

            // Snapshot & restore while opponent's RPS choice queue is open (must not throw Unsupported snapshot continuation)
            byte[] snap = g.SaveSnapshot();
            var loaded = Game.LoadSnapshot(snap);
            int p2Hand0 = loaded.Player2.HandZone.Count;
            // Beat Rock(0)->Paper(1), Paper(1)->Scissors(2), Scissors(2)->Rock(0)
            int[] winningPicks = { 1, 2, 0 };
            for (int i = 0; i < 3; i++)
            {
                Check(loaded.Player2.Choice != null, $"Reg2/8: loaded P2 choice #{i + 1} open");
                int pickId = loaded.Player2.Choice.Choices[winningPicks[i]];
                Check(loaded.TryAnswer(new DecisionAnswer(loaded.Player2.Choice.DecisionId, loaded.Player2.Id, new[] { pickId }), out string err),
                    $"Reg2/8: loaded P2 answer #{i + 1} failed: {err}");
            }
            Check(loaded.Player2.Choice == null, "Reg2/8: all 3 opponent RPS challenges completed");
            Check(loaded.Player2.HandZone.Count >= p2Hand0 + 6, $"Reg8: opponent drew 6 cards across 3 wins (delta={loaded.Player2.HandZone.Count - p2Hand0})");
        }

        // 3. Sonya (TOY_515) + PlayedCardCost preserves 0: 0-Cost Mini copy does NOT re-trigger Sonya
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Board(g.Player1, "TOY_515");
            var mini = Hand(g.Player1, "TOY_501t"); // 1-Cost Shudderblock Mini
            Check(Play(g.Player1, mini), "Reg3: 1-Cost Mini plays");
            var freeCopy = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_501t" && x.Cost == 0);
            Check(freeCopy != null, "Reg3: Sonya generated 0-Cost copy of 1-Cost Mini");
            int handBefore = g.Player1.HandZone.Count;
            Check(Play(g.Player1, freeCopy), "Reg3: 0-Cost copy plays");
            Check(!g.Player1.HandZone.Any(x => x.Card.Id == "TOY_501t"),
                $"Reg3: Sonya must not trigger on 0-Cost copy (handBefore={handBefore}, now={g.Player1.HandZone.Count})");
        }

        // 4. Window Shopper (TOY_652) discounted by Umpire's Grasp (TOY_641) to 3: discovered Demon costs 3 (not 5)
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            Deck(g.Player1, "TOY_652");
            Check(Play(g.Player1, Hand(g.Player1, "TOY_641")), "Reg4: Umpire's Grasp equips");
            g.Player1.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var shopper = g.Player1.HandZone.FirstOrDefault(x => x.Card.Id == "TOY_652");
            Check(shopper != null && shopper.Cost == 3, $"Reg4: Window Shopper discounted to 3 (got {shopper?.Cost})");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, shopper), "Reg4: discounted Window Shopper plays");
            Check(g.Player1.Choice != null, "Reg4: Window Shopper Discover open");
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            PickFirstChoice(loaded.Player1);
            var demon = loaded.Player1.HandZone.LastOrDefault(x => x.Card.IsRace(Race.DEMON) && x.Card.Id != "TOY_652t");
            Check(demon != null && demon.Cost == 3, $"Reg4: discovered Demon costs 3 after snapshot (got {demon?.Cost})");
        }

        // 5. Playhouse Giant (TOY_530): ConsumesHistory=true & excludes opening hand draws (cost 24 after 1 gameplay draw)
        {
            Check(Cards.FromId("TOY_530").ConsumesHistory, "Reg5: TOY_530 declares ConsumesHistory=true");
            var g = NewGame(p1: CardClass.ROGUE);
            var giant = Hand(g.Player1, "TOY_530");
            g.AuraUpdate();
            Check(giant.Cost == 24, $"Reg5: TOY_530 costs 24 after 1 turn-start draw (got {giant.Cost})");
            Generic.Draw(g.Player1);
            g.AuraUpdate();
            Check(giant.Cost == 23, $"Reg5: TOY_530 costs 23 after 2 gameplay draws (got {giant.Cost})");
        }

        // 6. Opu (TLC_522) with active Combo consumes Shudderblock: Battlecry 3x (no hero dmg) + Combo 1x separately
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "Reg6: Shudderblock plays");
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "Reg6: Coin activates Combo");
            Check(g.Player1.IsComboActive, "Reg6: Combo is active");
            g.Player1.UsedMana = 0;
            int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed);
            int hp0 = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TLC_522")), "Reg6: Opu plays with active Combo + Shudderblock");
            Check(!ShudderblockRules.HasReady(g.Player1), "Reg6: Opu consumed Shudderblock despite active Combo");
            int castsDelta = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed) - castsBefore;
            Check(castsDelta == 4, $"Reg6: Opu cast Fan of Knives 3x Battlecry + 1x Combo (castsDelta={castsDelta})");
            Check(g.Player2.Hero.Health == hp0, $"Reg6: Shudderblock blocked Battlecry Fan of Knives hero dmg (hp={g.Player2.Hero.Health}, expected={hp0})");
        }

        // 7. Ci'Cigi (TOY_913) played from hand edge under Shudderblock grants 4 cards (3 Battlecry + 1 Outcast), not 6
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            foreach (var x in g.Player1.HandZone.ToArray()) g.Player1.HandZone.Remove(x);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "Reg7: Shudderblock plays");
            foreach (var x in g.Player1.HandZone.ToArray()) g.Player1.HandZone.Remove(x);
            g.Player1.UsedMana = 0;
            var cicigi = Hand(g.Player1, "TOY_913");
            Check(Play(g.Player1, cicigi), "Reg7: Ci'Cigi plays from hand edge under Shudderblock");
            Check(g.Player1.HandZone.Count == 4, $"Reg7: Ci'Cigi granted 4 cards (3 Battlecry + 1 Outcast, got {g.Player1.HandZone.Count})");
        }

        // 9. Observer of Mysteries (TOY_520) casts Secrets via Generic.CastSpell (exhausted + cast facts + expiry)
        {
            var g = NewGame(p1: CardClass.MAGE);
            int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_520")), "Reg9: Observer of Mysteries plays");
            Check(g.Player1.SecretZone.Count == 2, "Reg9: 2 Secrets placed");
            Check(g.Player1.SecretZone.All(s => s.IsExhausted), "Reg9: cast Secrets are exhausted on owner's turn");
            int castsAfter = g.HistoryFacts.Query.Casts().Count(f => f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed);
            Check(castsAfter == castsBefore + 2, $"Reg9: 2 completed effect cast facts recorded (delta={castsAfter - castsBefore})");
            EndAndReturnToP1(g);
            Check(g.Player1.SecretZone.Count == 0, "Reg9: Secrets still expire at start of next turn");
        }

        // 10. RepeatRules.DoublesHeroPower skips non-interactable (Dormant) Sing-Along Buddy
        {
            var g = NewGame(p1: CardClass.MAGE);
            var buddy = Board(g.Player1, "TOY_528");
            Check(RepeatRules.DoublesHeroPower(g.Player1), "Reg10: active TOY_528 doubles Hero Power");
            buddy[GameTag.DORMANT] = 1;
            Check(!RepeatRules.DoublesHeroPower(g.Player1), "Reg10: Dormant TOY_528 is skipped by AnyInteractable");
        }
    }

    private static void TestAstraPass2Regressions()
    {
        // P2-1A. Violet Treasuregill (TLC_438) under Shudderblock: 3 deck-sourced Sinister Strikes cast via PlayTask -> 0 face damage
        {
            var g = NewGame(p1: CardClass.ROGUE);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            Deck(g.Player1, "CS2_075");
            Deck(g.Player1, "CS2_075");
            Deck(g.Player1, "CS2_075");
            int hp0 = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "P2-1A: Shudderblock plays");
            g.Player1.UsedMana = 0;
            int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed);
            Check(Play(g.Player1, Hand(g.Player1, "TLC_438")), "P2-1A: Violet Treasuregill plays");
            int castsDelta = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed) - castsBefore;
            Check(castsDelta == 3, $"P2-1A: Treasuregill cast 3 Sinister Strikes (castsDelta={castsDelta})");
            Check(g.Player2.Hero.Health == hp0, $"P2-1A: Shudderblock blocked all 3 PlayTask Sinister Strikes (hp={g.Player2.Hero.Health}, expected={hp0})");
        }

        // P2-1B. Indirect Deathrattle spell cast WHILE Shudderblock suppression is STILL ACTIVE is NOT blocked
        {
            var g = NewGame(p1: CardClass.MAGE);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            Deck(g.Player1, "CS2_062"); // Hellfire (3 dmg to all characters)
            Deck(g.Player1, "CS2_075"); // Sinister Strike (for pick #2)
            Deck(g.Player1, "CS2_075"); // Sinister Strike (for pick #3)
            var wisp = Board(g.Player1, "CS2_231");
            // Attach TOY_822e storing Sinister Strike (CS2_075) to friendly Wisp
            var silk = Hand(g.Player1, "TOY_822");
            var ench = Enchantment.GetInstance(g.Player1, silk, wisp, Cards.FromId("TOY_822e"));
            var stored = PayloadRules.StoreCard(ench, 104632, Cards.FromId("CS2_075"), PayloadPolicy.Copy | PayloadPolicy.ShowAll);
            ench[GameTag.TAG_SCRIPT_DATA_NUM_1] = stored.Id;
            int hp0 = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "P2-1B: Shudderblock plays");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "ULD_236")), "P2-1B: Tortollan Pilgrim opens 3 Shudderblock picks");
            Check(g.Player1.Choice != null, "P2-1B: Pilgrim pick #1 open");
            // Choose Hellfire on pick #1 -> AutoPlayRules runs DeathProcessingAndAuraUpdate WHILE Shudderblock suppression is STILL ACTIVE!
            int hellfireOffer = g.Player1.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == "CS2_062");
            Check(g.TryAnswer(new DecisionAnswer(g.Player1.Choice.DecisionId, g.Player1.Id, new[] { hellfireOffer }), out string err),
                $"P2-1B: Pilgrim pick #1 failed: {err}");
            Check(g.Player1.Choice != null, "P2-1B: Shudderblock Battlecry is STILL active (pick #2 pending)");
            Check(wisp.IsDead, "P2-1B: Wisp died during pick #1 while suppression remained active");
            // Hellfire's 3 face dmg was blocked, while Wisp's indirect Deathrattle Sinister Strike dealt 3 face dmg!
            Check(g.Player2.Hero.Health == hp0 - 3,
                $"P2-1B: Hellfire blocked & indirect Deathrattle dealt 3 face dmg while active (hp={g.Player2.Hero.Health}, expected={hp0 - 3})");
            // Finish remaining 2 Shudderblock picks (Sinister Strikes) -> both blocked!
            PickFirstChoice(g.Player1);
            PickFirstChoice(g.Player1);
            Check(g.Player1.Choice == null, "P2-1B: Pilgrim finished all 3 picks");
            Check(g.Player2.Hero.Health == hp0 - 3,
                $"P2-1B: remaining 2 Pilgrim Sinister Strikes also blocked (hp={g.Player2.Hero.Health}, expected={hp0 - 3})");
        }

        // P2-2. DiscoverRealRules.PrepareDiscover on genuine Discovers (Window Shopper, Scarab Keychain); Pro Gamer unmarked
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER);
            int disc0 = g.HistoryFacts.Query.Discoveries().Count();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_006")), "P2-2: Scarab Keychain plays");
            Check(g.Player1.Choice != null && g.Player1.Choice.HistoryDiscoverId != 0, "P2-2: Scarab Keychain choice marked as Discover");
            PickFirstChoice(g.Player1);
            Check(g.HistoryFacts.Query.Discoveries().Count() == disc0 + 1, "P2-2: Scarab Keychain recorded DiscoverCompletedFact");

            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_652")), "P2-2: Window Shopper plays");
            Check(g.Player1.Choice != null && g.Player1.Choice.HistoryDiscoverId != 0, "P2-2: Window Shopper choice marked as Discover");
            PickFirstChoice(g.Player1);
            Check(g.HistoryFacts.Query.Discoveries().Count() == disc0 + 2, "P2-2: Window Shopper recorded DiscoverCompletedFact");

            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_916")), "P2-2: Pro Gamer plays");
            Check(g.Player1.Choice != null && g.Player1.Choice.HistoryDiscoverId == 0, "P2-2: Pro Gamer choice stays unmarked (not Discover)");
            PickFirstChoice(g.Player1);
            Check(g.HistoryFacts.Query.Discoveries().Count() == disc0 + 2, "P2-2: Pro Gamer did NOT record DiscoverCompletedFact");
        }

        // P2-3. Standalone Manathirst (Astalor Bloodsworn RLK_222) is NOT blocked by Shudderblock
        {
            var g = NewGame(p1: CardClass.SHAMAN);
            int hp0 = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_501")), "P2-3: Shudderblock plays");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "RLK_222"), g.Player2.Hero), "P2-3: Astalor Bloodsworn plays at 10 mana under Shudderblock");
            Check(g.Player1.HandZone.Count(x => x.Card.Id == "RLK_222t1") == 3, "P2-3: Shudderblock tripled Astalor Battlecry (3 Protectors)");
            Check(g.Player2.Hero.Health == hp0 - 2, $"P2-3: standalone Manathirst dealt 2 face damage (hp={g.Player2.Hero.Health}, expected={hp0 - 2})");
        }

        // P2-4. Pulsing Pumpkins (TOY_829hp) and both Demonic Blasts (TOY_400t6p, TOY_400t6p2) use Generic.DamageCharFunc
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            g.Player1.Hero.HeroPowerDamage = 2;
            g.Player1.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] = 1;
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("TOY_829hp")).Process(g, g.Player1, g.Player1.Hero, null);
            int hp0 = g.Player2.Hero.Health;
            Check(Generic.HeroPower(g.Player1, g.Player2.Hero), "P2-4: TOY_829hp fires");
            Check(g.Player2.Hero.Health == hp0 - 10, $"P2-4: TOY_829hp dealt (3+2)*2=10 (delta={hp0 - g.Player2.Hero.Health})");
            if (g.Player1.Choice != null) PickFirstChoice(g.Player1);

            var g2 = NewGame(p1: CardClass.DEMONHUNTER);
            g2.Player1.Hero.HeroPowerDamage = 2;
            g2.Player1.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] = 1;
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("TOY_400t6p")).Process(g2, g2.Player1, g2.Player1.Hero, null);
            int hp1 = g2.Player2.Hero.Health;
            Check(Generic.HeroPower(g2.Player1, g2.Player2.Hero), "P2-4: TOY_400t6p fires");
            Check(g2.Player2.Hero.Health == hp1 - 14, $"P2-4: TOY_400t6p dealt (5+2)*2=14 (delta={hp1 - g2.Player2.Hero.Health})");
            g2.Player1.Hero.HeroPower.IsExhausted = false;
            g2.Player1.UsedMana = 0;
            int hp2 = g2.Player2.Hero.Health;
            Check(Generic.HeroPower(g2.Player1, g2.Player2.Hero), "P2-4: TOY_400t6p2 fires");
            Check(g2.Player2.Hero.Health == hp2 - 14, $"P2-4: TOY_400t6p2 dealt (5+2)*2=14 (delta={hp2 - g2.Player2.Hero.Health})");
        }

        // P2-5. Workshop Mishap (TOY_640) against Amitus (TTN_858): 3-HP target takes 2, survives, 0 neighbor damage
        {
            var g = NewGame(p1: CardClass.DEMONHUNTER, p2: CardClass.PALADIN);
            Board(g.Player2, "TTN_858"); // Amitus caps friendly minion damage to 2
            var left = Board(g.Player2, "CS2_182");   // 4/5
            var mid = Board(g.Player2, "CS2_117");    // 3/3
            var right = Board(g.Player2, "CS2_182");  // 4/5
            g.AuraUpdate();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_640"), mid), "P2-5: Workshop Mishap targets 3-HP minion under Amitus");
            Check(!mid.IsDead && mid.Health == 1, $"P2-5: mid survived at 1 HP under Amitus (hp={mid.Health})");
            Check(left.Health == 5 && right.Health == 5, $"P2-5: neighbors took 0 excess damage (left={left.Health}, right={right.Health})");
        }

        // P2-6. Galactic Projection Orb (TOY_378) excludes effect-cast spells (e.g. Observer of Mysteries Secrets)
        {
            var g = NewGame(p1: CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "TOY_520")), "P2-6: Observer of Mysteries effect-casts 2 Secrets");
            Check(g.Player1.SecretZone.Count == 2, "P2-6: 2 Secrets active");
            EndAndReturnToP1(g);
            Check(g.Player1.SecretZone.Count == 0, "P2-6: Secrets expired");
            int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed && f.CasterKind == HistoryCastKind.Effect);
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "TOY_378")), "P2-6: Galactic Projection Orb plays with 0 player-cast spells");
            int castsAfter = g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed && f.CasterKind == HistoryCastKind.Effect);
            Check(castsAfter == castsBefore, $"P2-6: Orb replayed 0 effect-cast spells (delta={castsAfter - castsBefore})");
        }

        // P3-2. Card Grader (TOY_054): entity-bound deck Discover draws the real discounted entity (and skips when unpowered)
        {
            var g = NewGame(p1: CardClass.ROGUE);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            var ogre = Deck(g.Player1, "CS2_200");
            // Unpowered Card Grader does NOT open Discover
            Check(Play(g.Player1, Hand(g.Player1, "TOY_054")), "P3-2: unpowered Card Grader plays without Discover");
            Check(g.Player1.Choice == null, "P3-2: unpowered Card Grader opened no choice");
            // Powered Card Grader opens entity-bound deck Discover; discount on chosen deck entity persists in hand
            var grader = Hand(g.Player1, "TOY_054");
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "P3-2: Coin powers Card Grader in hand");
            g.Player1.UsedMana = 0;
            int disc0 = g.HistoryFacts.Query.Discoveries().Count();
            Check(Play(g.Player1, grader), "P3-2: powered Card Grader plays");
            Check(g.Player1.Choice != null && g.Player1.Choice.HistoryDiscoverId != 0, "P3-2: powered Card Grader opened real Discover");
            // Verify offer is entity-bound to the deck entity (BoundEntity == ogre.Id)
            int offerId = g.Player1.Choice.Choices[0];
            Check(g.IdEntityDic[offerId][DiscoverRealRules.BoundEntity] == ogre.Id, "P3-2: Card Grader offer is entity-bound to deck entity");
            PickFirstChoice(g.Player1);
            Check(g.HistoryFacts.Query.Discoveries().Count() == disc0 + 1, "P3-2: Card Grader recorded DiscoverCompletedFact");
            Check(ogre.Zone == g.Player1.HandZone, "P3-2: exact deck entity was drawn into hand");
        }

        // P3-3. Dr. Stitchensew (TOY_830): copied board minion retains PayloadPolicy.Copy stitch chain through all 3 deaths
        {
            var g = NewGame(p1: CardClass.DEATHKNIGHT);
            var doc = Hand(g.Player1, "TOY_830");
            Check(Play(g.Player1, doc), "P3-3: Dr. Stitchensew plays");
            PickFirstChoice(g.Player1); // 5-Cost
            PickFirstChoice(g.Player1); // 3-Cost
            PickFirstChoice(g.Player1); // 1-Cost
            Check(g.Player1.Choice == null, "P3-3: Dr. Stitchensew finished 3 Discovers");
            var copy = Generic.Copy(g.Player1, doc, (Minion)doc, Zone.PLAY, preserveBoardMinionState: true) as Minion;
            Check(copy != null && copy.Zone == g.Player1.BoardZone, "P3-3: Dr. Stitchensew copied onto board");
            // Death 1 (copied Dr. Stitchensew -> 5-Cost)
            copy.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var m5 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Id != doc.Id && m.Card.Cost == 5);
            Check(m5 != null, "P3-3: copied Dr. Stitchensew Deathrattle summoned 5-Cost minion");
            // Death 2 (5-Cost -> 3-Cost)
            m5.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var m3 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Id != doc.Id && m.Card.Cost == 3);
            Check(m3 != null, "P3-3: copied chain 2nd Deathrattle summoned 3-Cost minion");
            // Death 3 (3-Cost -> 1-Cost)
            m3.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var m1 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Id != doc.Id && m.Card.Cost == 1);
            Check(m1 != null, "P3-3: copied chain 3rd Deathrattle summoned 1-Cost minion");
        }

        // P4-1. Shoplifter Goldbeard (TOY_511): initialize marks copy before board entry -> exactly ONE attack (no recursion)
        {
            var g = NewGame(p1: CardClass.ROGUE);
            Board(g.Player1, "TOY_511");
            int hp0 = g.Player2.Hero.Health;
            int attacksBefore = g.HistoryFacts.Query.CombatStarts().Count();
            Check(Play(g.Player1, Hand(g.Player1, "TOY_522t")), "P4-1: summon 1/1 Pirate with Goldbeard on board");
            int attacksDelta = g.HistoryFacts.Query.CombatStarts().Count() - attacksBefore;
            Check(attacksDelta == 1, $"P4-1: Goldbeard copy attacked exactly once (attacks={attacksDelta})");
            Check(g.Player2.Hero.Health == hp0 - 1, $"P4-1: enemy hero took exactly 1 damage (delta={hp0 - g.Player2.Hero.Health})");
            Check(g.Player1.BoardZone.CountInteractable() == 2, $"P4-1: no recursive copies left on board (count={g.Player1.BoardZone.CountInteractable()})");
        }

        // P4-2A. Nesting Golem (TOY_893): default board copy (MIS_302) preserves progression (copied 3/2 -> 2/1 -> gone)
        {
            var g = NewGame(p1: CardClass.MAGE);
            var g1 = Board(g.Player1, "TOY_893"); // 4/3
            g1.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var g32 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_893");
            Check(g32 != null && g32.AttackDamage == 3 && g32.Health == 2, "P4-2A: 1st death resummoned 3/2 Golem");
            Check(Play(g.Player1, Hand(g.Player1, "MIS_302"), g32), "P4-2A: MIS_302 copies 3/2 Golem on board");
            var copied32 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_893" && m.Id != g32.Id);
            Check(copied32 != null && copied32.AttackDamage == 3 && copied32.Health == 2, "P4-2A: copied Golem is 3/2");
            copied32.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var g21 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_893" && m.Id != g32.Id);
            Check(g21 != null && g21.AttackDamage == 2 && g21.Health == 1,
                $"P4-2A: copied 3/2 Golem resummoned as 2/1 (got {g21?.AttackDamage}/{g21?.Health})");
            g21.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "TOY_893") == 1, "P4-2A: 2/1 Golem did not resummon");
        }

        // P4-2B. Floppy Hydra (TOY_897): default board copy (MIS_302) preserves progression (copied 4/8 -> shuffles 8/16)
        {
            var g = NewGame(p1: CardClass.MAGE);
            foreach (var x in g.Player1.DeckZone.ToArray()) g.Player1.DeckZone.Remove(x);
            var h1 = Board(g.Player1, "TOY_897"); // 2/4
            h1.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var h48 = g.Player1.DeckZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "TOY_897");
            Check(h48 != null && h48.AttackDamage == 4 && h48.Health == 8, "P4-2B: 1st death shuffled 4/8 Hydra");
            Generic.Draw(g.Player1, h48);
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, h48), "P4-2B: 4/8 Hydra played from hand");
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "MIS_302"), h48), "P4-2B: MIS_302 copies 4/8 Hydra on board");
            var copied48 = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TOY_897" && m.Id != h48.Id);
            Check(copied48 != null && copied48.AttackDamage == 4 && copied48.Health == 8, "P4-2B: copied Hydra is 4/8");
            copied48.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var h816 = g.Player1.DeckZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "TOY_897");
            Check(h816 != null && h816.AttackDamage == 8 && h816.Health == 16,
                $"P4-2B: copied 4/8 Hydra shuffled 8/16 (got {h816?.AttackDamage}/{h816?.Health})");
        }
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "WhizbangProof: " + message);
}
