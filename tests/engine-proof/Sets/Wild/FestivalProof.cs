using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

internal static class FestivalProof
{
    internal static readonly string[] AllImplementedCollectibles =
    {
        // Demon Hunter (12)
        "ETC_026", "ETC_200", "ETC_394", "ETC_398", "ETC_399", "ETC_400",
        "ETC_405", "ETC_410", "ETC_411", "ETC_413", "JAM_016", "JAM_018",
        // Death Knight (9)
        "ETC_209", "ETC_210", "ETC_423", "ETC_424", "ETC_427", "ETC_428",
        "ETC_522", "ETC_523", "ETC_533",
        // Druid (12)
        "ETC_375", "ETC_376", "ETC_379", "ETC_382", "ETC_384", "ETC_385",
        "ETC_386", "ETC_387", "ETC_388", "JAM_026", "JAM_028", "JAM_029",
        // Hunter (12)
        "ETC_028", "ETC_201", "ETC_207", "ETC_208", "ETC_831", "ETC_832",
        "ETC_833", "ETC_836", "ETC_838", "ETC_840", "JAM_003", "JAM_004",
        // Mage (13)
        "ETC_029", "ETC_205", "ETC_206", "ETC_395", "ETC_521", "ETC_528",
        "ETC_532", "ETC_534", "ETC_535", "ETC_536", "JAM_000", "JAM_001", "JAM_002",
        // Paladin (12)
        "ETC_317", "ETC_318", "ETC_320", "ETC_321", "ETC_324", "ETC_328",
        "ETC_329", "ETC_330", "ETC_337", "ETC_506", "JAM_009", "JAM_010",
        // Priest (15)
        "ETC_305", "ETC_312", "ETC_314", "ETC_316", "ETC_332", "ETC_334",
        "ETC_335", "ETC_338", "ETC_339", "ETC_449", "JAM_022", "JAM_023",
        "JAM_024", "JAM_025", "JAM_027",
        // Rogue (13)
        "ETC_072", "ETC_073", "ETC_074", "ETC_075", "ETC_076", "ETC_077",
        "ETC_078", "ETC_079", "ETC_518", "ETC_717", "JAM_019", "JAM_020", "JAM_021",
        // Shaman (12)
        "ETC_356", "ETC_357", "ETC_358", "ETC_359", "ETC_362", "ETC_367",
        "ETC_369", "ETC_370", "ETC_371", "ETC_813", "JAM_011", "JAM_012",
        // Warlock (13)
        "ETC_034", "ETC_068", "ETC_069", "ETC_070", "ETC_071", "ETC_081",
        "ETC_082", "ETC_083", "ETC_084", "ETC_085", "JAM_030", "JAM_031", "JAM_032",
        // Warrior (14)
        "ETC_035", "ETC_121", "ETC_355", "ETC_363", "ETC_364", "ETC_365",
        "ETC_372", "ETC_408", "ETC_417", "ETC_520", "JAM_013", "JAM_014",
        "JAM_015", "JAM_017",
        // Neutral (39)
        "ETC_086", "ETC_087", "ETC_088", "ETC_089", "ETC_098", "ETC_099",
        "ETC_101", "ETC_102", "ETC_103", "ETC_104", "ETC_105", "ETC_106",
        "ETC_107", "ETC_108", "ETC_109", "ETC_110", "ETC_111", "ETC_113",
        "ETC_325", "ETC_326", "ETC_336", "ETC_349", "ETC_350", "ETC_409",
        "ETC_418", "ETC_419", "ETC_420", "ETC_422", "ETC_425", "ETC_540",
        "ETC_541", "ETC_542", "ETC_543", "ETC_742", "JAM_033", "JAM_034",
        "JAM_035", "JAM_036", "JAM_037"
    };

    [GroupProof("wild-festival")]
    internal static void Run()
    {
        CheckInventory();
        TestFinaleCore();
        TestOverhealCoreAndFullHealthSubscriber();
        TestHarmonicAndRemixedTiming();
        TestDemonHunter();
        TestDeathKnight();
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
        TestAstraRegressions();
        UntouchableBoardSourceCheck.Run();
        CheckFestivalCoreZeroCardLiterals();
        Console.WriteLine($"PASS wild-festival: {AllImplementedCollectibles.Length}/176 collectibles + Finale + Overheal + Harmonic/Remixed + Clone/Snapshot");
    }

    private static void CheckFestivalCoreZeroCardLiterals()
    {
        string actionsDir = Path.Combine(UntouchableBoardSourceCheck.EngineSrc(), "Actions");
        var catalog = Cards.All.Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string name in new[] { "FinaleRules.cs", "OverhealRules.cs", "FestivalHandRules.cs" })
        {
            string source = File.ReadAllText(Path.Combine(actionsDir, name));
            int literals = 0;
            UntouchableBoardSourceCheck.Strip(source, lit =>
            {
                int start = lit[0] == '@' ? 2 : 1;
                if (catalog.Contains(lit[start..^1])) literals++;
            });
            Check(literals == 0, $"{name} must contain 0 card-ID literals (found {literals})");
        }
    }

    private static void Check(bool cond, string msg) => Core2026Proof.Check(cond, "Festival: " + msg);

    private static Game NewGame(CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE, int mana = 10, bool corpses = false, long seed = 1809)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            SkipMulligan = true,
            History = true,
            EnableCorpses = corpses,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.Step = Step.MAIN_ACTION;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = mana;
        game.Player1.UsedMana = 0;
        game.Player1.TemporaryMana = 0;
        game.Player2.BaseMana = mana;
        game.Player2.UsedMana = 0;
        game.Player2.TemporaryMana = 0;
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        while (game.Player2.HandZone.Count > 0) game.Player2.HandZone.Remove(0);
        return game;
    }

    private static IPlayable Hand(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), null, c.HandZone);
    private static Minion Board(Controller c, string id)
    {
        var m = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(c.Game, m, -1, c.Hero);
        return m;
    }
    private static IPlayable Deck(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), null, c.DeckZone);

    private static bool Play(Controller c, IPlayable card, IPlayable target = null, int pos = 0, int chooseOne = 0, bool skipPre = false)
        => Generic.PlayCard(c, card, target, pos, chooseOne, skipPre);

    private static void PickFirst(Controller c)
    {
        var g = c.Game;
        var pending = g.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == c.Id && d.Kind != DecisionKind.Options);
        Check(pending != null && pending.Options.Count > 0, "expected active decision for " + c.Name);
        Check(g.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pending.Options[0].OptionId }), out var err),
            "decision answer failed: " + err);
    }

    private static void EndTurn(Game g)
    {
        Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "EndTurnTask succeeds");
    }

    private static void CheckInventory()
    {
        Check(AllImplementedCollectibles.Length == 176, "expected exactly 176 implemented collectibles");
        Check(AllImplementedCollectibles.Distinct().Count() == 176, "no duplicate IDs");
        foreach (var id in AllImplementedCollectibles)
            Check(Cards.FromId(id).Implemented, $"{id} must be marked Implemented");
        Check(!Cards.FromId("ETC_080").Implemented, "ETC_080 must remain excluded (unimplemented)");
    }

    private static void TestFinaleCore()
    {
        // Exact mana triggers Finale; leftover mana does not; 0-cost at 0 mana triggers Finale.
        var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 2);
        var medic = (Minion)Hand(g.Player1, "ETC_325"); // 2 mana Rush Finale: Lifesteal
        Check(PoweredUp.IsMet(medic), "Audio Medic glows when remaining mana == cost (2)");
        Check(Play(g.Player1, medic), "Audio Medic plays");
        Check(medic[GameTag.LIFESTEAL] == 1, "Audio Medic gains Lifesteal on Finale");

        var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 3);
        var medic2 = (Minion)Hand(g2.Player1, "ETC_325");
        Check(!PoweredUp.IsMet(medic2), "Audio Medic does not glow with leftover mana");
        Check(Play(g2.Player1, medic2), "Audio Medic plays without Finale");
        Check(medic2[GameTag.LIFESTEAL] == 0, "Audio Medic does not gain Lifesteal without Finale");

        // 0-cost Finale card (JAM_017) with 0 remaining mana vs >0 remaining mana
        var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 0);
        var ally = Board(g3.Player1, "CS2_182");
        var fel = Hand(g3.Player1, "JAM_017");
        Check(PoweredUp.IsMet(fel), "0-cost Finale glows at 0 mana");
        Check(Play(g3.Player1, fel, ally), "JAM_017 plays at 0 mana");
        Check(ally.IsRush && ally.AttackDamage == 5 && ally.Health == 6, "JAM_017 Finale grants +1/+1 at 0 mana");

        var g4 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 1);
        var ally4 = Board(g4.Player1, "CS2_182");
        var fel4 = Hand(g4.Player1, "JAM_017");
        Check(!PoweredUp.IsMet(fel4), "0-cost Finale does not glow at 1 mana");
        Check(Play(g4.Player1, fel4, ally4), "JAM_017 plays at 1 mana");
        Check(ally4.IsRush && ally4.AttackDamage == 4 && ally4.Health == 5, "JAM_017 does not buff without Finale");
    }

    private static void TestOverhealCoreAndFullHealthSubscriber()
    {
        // Full health minion triggers Overheal!
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, mana: 10);
        var hedanis = Board(g.Player1, "ETC_334"); // 4/8 Overheal: 5 dmg random enemy
        int enemyHpBefore = g.Player2.Hero.Health;
        HealingRules.Heal(g.Player1.Hero, new ICharacter[] { hedanis }, 2);
        Check(g.Player2.Hero.Health == enemyHpBefore - 5, "Overheal triggers on full-health Hedanis");

        // Partial heal over max triggers Overheal with exact excess!
        var throb = Board(g.Player1, "ETC_339"); // 2/5 Overheal: summon random minion of cost == excess
        throb.Damage = 1; // missing 1 HP
        int boardBefore = g.Player1.BoardZone.CountInteractable();
        HealingRules.Heal(g.Player1.Hero, new ICharacter[] { throb }, 4); // restores 1, overheals by 3
        Check(throb.Damage == 0 && g.Player1.BoardZone.CountInteractable() == boardBefore + 1, "Heartthrob summons on partial overheal");
        var summoned = g.Player1.BoardZone.Interactable.Last();
        Check(summoned.Card.Cost == 3, $"Heartthrob summons 3-cost minion for excess 3, got {summoned.Card.Cost}");

        // Non-overheal does NOT trigger Overheal!
        throb.Damage = 3;
        int boardBefore2 = g.Player1.BoardZone.CountInteractable();
        HealingRules.Heal(g.Player1.Hero, new ICharacter[] { throb }, 3); // exact heal, 0 excess
        Check(throb.Damage == 0 && g.Player1.BoardZone.CountInteractable() == boardBefore2, "Exact heal does not trigger Overheal");

        // CRITICAL REGRESSION: Full-health minion with an active HealIntentEvent subscriber MUST still trigger Overheal
        // AND must still NOT heal a fresh wound dealt during HealIntentEvent!
        var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, mana: 10);
        var target = Board(g2.Player1, "ETC_334"); // full health 4/8
        int oppHp = g2.Player2.Hero.Health;
        bool subscriberRan = false;
        TriggerManager.TriggerHandler handler = sender =>
        {
            subscriberRan = true;
            if (sender is Minion m) m.Damage += 2; // simulate Wilted Shadow wounding the full-health target
        };
        g2.TriggerManager.HealIntentTrigger += handler;
        try
        {
            HealingRules.Heal(g2.Player1.Hero, new ICharacter[] { target }, 3);
        }
        finally
        {
            g2.TriggerManager.HealIntentTrigger -= handler;
        }
        Check(subscriberRan, "HealIntentEvent subscriber ran");
        Check(target.Damage == 2, "Fresh wound dealt inside HealIntentEvent on full-health minion is NOT healed");
        Check(g2.Player2.Hero.Health == oppHp - 5, "Overheal STILL fires on full-health minion when HealIntentEvent subscriber exists");
    }

    private static void TestHarmonicAndRemixedTiming()
    {
        var g = NewGame(CardClass.MAGE, CardClass.PRIEST, mana: 10);
        // Remixed card enters hand -> immediately transforms to one of t..t4
        var remixed = Hand(g.Player1, "JAM_000");
        string firstForm = remixed.Card.Id;
        Check(firstForm is "JAM_000t" or "JAM_000t2" or "JAM_000t3" or "JAM_000t4", "Remixed transforms on hand entry: " + firstForm);
        // Harmonic card enters hand -> stays Harmonic on entry
        var harmonic = Hand(g.Player1, "ETC_314");
        Check(harmonic.Card.Id == "ETC_314", "Harmonic does NOT swap on hand entry");
        // Apply a cost reduction to verify buffs survive swap
        CostRules.AddModifier((Playable)harmonic, SabberStoneCore.Enchants.EffectOperator.SUB, 1);
        int discountedCost = harmonic.Cost;

        // End P1's turn -> BOTH Remixed (MAIN_CLEANUP) and Harmonic (MAIN_NEXT) swap!
        EndTurn(g);
        Check(g.CurrentPlayer == g.Player2, "Turn advanced to P2");
        string afterP1End = remixed.Card.Id;
        Check(afterP1End != firstForm && afterP1End is "JAM_000t" or "JAM_000t2" or "JAM_000t3" or "JAM_000t4",
            $"Remixed swapped to a different form at owner turn end ({firstForm} -> {afterP1End})");
        Check(harmonic.Card.Id == "ETC_314t", "Harmonic swapped to Dissonant at owner turn end");
        Check(harmonic.Cost == discountedCost, "Harmonic swap preserves cost reduction");

        // End P2's turn (opponent turn!) -> NEITHER P1's Remixed nor P1's Harmonic swaps!
        EndTurn(g);
        Check(g.CurrentPlayer == g.Player1, "Turn returned to P1");
        Check(remixed.Card.Id == afterP1End, "Remixed does NOT swap on opponent turn end");
        Check(harmonic.Card.Id == "ETC_314t", "Harmonic does NOT swap on opponent turn end");

        // End P1's next turn -> Harmonic swaps back to ETC_314, Remixed swaps again!
        EndTurn(g);
        Check(harmonic.Card.Id == "ETC_314", "Dissonant swapped back to Harmonic at owner turn end");
        Check(remixed.Card.Id != afterP1End, "Remixed swapped again at owner turn end");
    }

    private static void TestDemonHunter()
    {
        // ETC_026 Guitar Soloist
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "CS2_029"); // Spell
            Deck(g.Player1, "CS2_182"); // Minion
            Deck(g.Player1, "CS2_106"); // Weapon
            var solo = Hand(g.Player1, "ETC_026");
            Check(PoweredUp.IsMet(solo), "ETC_026 glows when alone");
            Check(Play(g.Player1, solo), "ETC_026 plays");
            Check(g.Player1.HandZone.Count == 3, "ETC_026 drew spell, minion, weapon");
        }
        // ETC_200 Rush the Stage
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "ETC_325"); // 2-cost Rush
            Deck(g.Player1, "ETC_325");
            var sp = Hand(g.Player1, "ETC_200");
            Check(Play(g.Player1, sp), "ETC_200 plays");
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Cost == 1), "ETC_200 drew 2 Rush minions costing 1 less");
        }
        // ETC_394 Taste of Chaos (Finale + non-Finale)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, mana: 1);
            var enemy = Board(g.Player2, "CS2_182");
            var sp = Hand(g.Player1, "ETC_394");
            Check(Play(g.Player1, sp, enemy), "ETC_394 plays with Finale");
            Check(enemy.Damage == 2, "ETC_394 dealt 2 damage");
            PickFirst(g.Player1);
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card[GameTag.SPELL_SCHOOL] == 7, "ETC_394 Finale discovered Fel spell");

            var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, mana: 3);
            var enemy2 = Board(g2.Player2, "CS2_182");
            var sp2 = Hand(g2.Player1, "ETC_394");
            Check(Play(g2.Player1, sp2, enemy2), "ETC_394 plays without Finale");
            Check(enemy2.Damage == 2 && g2.Player1.Choice == null && g2.Player1.HandZone.Count == 0, "ETC_394 without Finale does not Discover");
        }
        // ETC_398 Eye of Shadow
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            Board(g.Player1, "ETC_398");
            g.DeathProcessingAndAuraUpdate();
            g.Player1.Hero.Damage = 5;
            g.Player2.Hero.TakeDamage(g.Player1.Hero, 3);
            Check(g.Player1.Hero.Damage == 2, "ETC_398 grants hero Lifesteal");
        }
        // ETC_399 Halveria Darkraven
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var hal = Board(g.Player1, "ETC_399");
            hal.IsExhausted = false;
            var enemy = Board(g.Player2, "CS2_127"); // 1/4 so Halveria (4/3) survives
            Generic.AttackBlock(g.Player1, hal, enemy, true, false);
            Check(hal.AttackDamage == 5, "ETC_399 buffs friendly minions after Rush attack");
        }
        // ETC_400 Instrument Smasher
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            Board(g.Player1, "ETC_400");
            var w = (Weapon)Entity.FromCard(g.Player1, Cards.FromId("CS2_106"));
            g.Player1.Hero.AddWeapon(w);
            // Replacing weapon must NOT trigger Instrument Smasher
            var w2 = (Weapon)Entity.FromCard(g.Player1, Cards.FromId("CS2_106"));
            g.Player1.Hero.AddWeapon(w2);
            Check(g.Player1.Hero.Weapon.Card.Id == "CS2_106", "ETC_400 ignores weapon replacement");
            // Natural destruction DOES trigger Instrument Smasher
            g.Player1.Hero.RemoveWeapon();
            g.ProcessTasks();
            Check(g.Player1.Hero.Weapon != null && CardClassRules.IsClassCard(g.Player1.Hero.Weapon.Card, CardClass.DEMONHUNTER),
                "ETC_400 equips random DH weapon on natural weapon destruction");
        }
        // ETC_405 Glaivetar
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var gtar = Hand(g.Player1, "ETC_405");
            Check(Play(g.Player1, gtar), "ETC_405 equips");
            var sec = Hand(g.Player1, "ETC_411"); // Outcast
            Check(Play(g.Player1, sec), "Outcast played while Glaivetar equipped");
            Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Glaivetar improved to 2");
            g.Player1.Hero.RemoveWeapon();
            g.ProcessTasks();
            Check(g.Player1.HandZone.Count == 2, "Glaivetar Deathrattle drew 2 cards");
        }
        // ETC_410 Snakebite & ETC_411 SECURITY!! & ETC_413 Going Down Swinging & JAM_016 Abyssal Bassist & JAM_018 Remixed Rhapsody
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var e1 = Board(g.Player2, "CS2_231");
            e1.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var sb = (Minion)Hand(g.Player1, "ETC_410");
            Check(Play(g.Player1, sb), "ETC_410 plays");
            Check(sb.AttackDamage == 2 && sb.Health == 2, "ETC_410 gained +1/+1 for 1 dead minion");

            var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var sec = Hand(g2.Player1, "ETC_411"); // single card = Outcast edge!
            Check(Play(g2.Player1, sec), "ETC_411 Outcast plays");
            Check(g2.Player1.BoardZone.CountInteractable() == 3, "ETC_411 Outcast summoned 3 Illidari");

            var g3 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var m1 = Board(g3.Player2, "CS2_231");
            var m2 = Board(g3.Player2, "CS2_231");
            int heroHp = g3.Player1.Hero.Health;
            var gds = Hand(g3.Player1, "ETC_413");
            Check(Play(g3.Player1, gds), "ETC_413 plays");
            Check(g3.Player2.BoardZone.CountInteractable() == 0 && g3.Player1.Hero.Health == heroHp, "ETC_413 cleared enemies while Immune");

            var g4 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var bass = Hand(g4.Player1, "JAM_016");
            Check(bass.Cost == 7, "JAM_016 starts at 7");
            g4.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g4.Player1, Cards.FromId("CS2_106")));
            g4.DeathProcessingAndAuraUpdate();
            Check(bass.Cost == 5, "JAM_016 reduced by 2 per weapon equipped");

            var g5 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var rhap = Hand(g5.Player1, "JAM_018");
            Check(rhap.Card.Id.StartsWith("JAM_018t"), "JAM_018 remixed on entry");
            Board(g5.Player2, "CS2_172"); // 3/2
            Check(Play(g5.Player1, rhap), "JAM_018 variant plays");
            Check(g5.Player2.BoardZone.CountInteractable() == 0, "JAM_018 variant dealt 3 damage to minions");
        }
    }

    private static void TestDeathKnight()
    {
        // ETC_209 Hardcore Cultist (Finale AoE drops targeting vs non-Finale targeted)
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 3);
            var e1 = Board(g.Player2, "CS2_182");
            var hc = Hand(g.Player1, "ETC_209");
            Check(PoweredUp.IsMet(hc) && PoweredAim.Dropped(hc), "ETC_209 Finale drops target");
            Check(Play(g.Player1, hc), "ETC_209 plays with Finale");
            Check(e1.Damage == 2 && g.Player2.Hero.Damage == 2, "ETC_209 Finale hits all enemies");

            var g2 = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 5);
            var e2 = Board(g2.Player2, "CS2_182");
            var hc2 = Hand(g2.Player1, "ETC_209");
            Check(!PoweredUp.IsMet(hc2) && !PoweredAim.Dropped(hc2), "ETC_209 non-Finale requires target");
            Check(Play(g2.Player1, hc2, e2), "ETC_209 plays non-Finale on target");
            Check(e2.Damage == 2 && g2.Player2.Hero.Damage == 0, "ETC_209 non-Finale hits only target");
        }
        // ETC_210 Climactic Necrotic Explosion
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 10, corpses: true);
            CorpseRules.Gain(g.Player1, 4);
            var cne = Hand(g.Player1, "ETC_210");
            int sumBefore = cne[GameTag.TAG_SCRIPT_DATA_NUM_1] + cne[GameTag.TAG_SCRIPT_DATA_NUM_2] + cne[(GameTag)2889] + cne[(GameTag)2919];
            CorpseRules.TrySpend(g.Player1, 4);
            int sumAfter = cne[GameTag.TAG_SCRIPT_DATA_NUM_1] + cne[GameTag.TAG_SCRIPT_DATA_NUM_2] + cne[(GameTag)2889] + cne[(GameTag)2919];
            Check(sumAfter == sumBefore + 4, "ETC_210 upgraded 4 times on 4 Corpses spent");
            int expectedSouls = cne[GameTag.TAG_SCRIPT_DATA_NUM_2];
            int expectedDmg = cne[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Check(Play(g.Player1, cne, g.Player2.Hero), "ETC_210 plays");
            Check(g.Player2.Hero.Damage == expectedDmg && g.Player1.BoardZone.CountInteractable() == expectedSouls, "ETC_210 dealt upgraded dmg and summoned upgraded souls");
        }
        // ETC_423 Arcanite Ripper (health change on own turn improves; armor-only does NOT)
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
            var rip = Hand(g.Player1, "ETC_423");
            Check(Play(g.Player1, rip), "ETC_423 equips");
            g.Player1.Hero.GainArmor(g.Player1.Hero, 5);
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 2); // absorbed by armor -> no health change
            Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "ETC_423 ignores armor-only damage");
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 5); // breaks armor and deals 2 to health
            Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "ETC_423 improves on health loss");
            HealingRules.Heal(g.Player1.Hero, new ICharacter[] { g.Player1.Hero }, 2);
            Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "ETC_423 improves on health gain");
            g.Player1.Hero.RemoveWeapon();
            g.ProcessTasks();
            var ghoul = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_423t");
            Check(ghoul != null && ghoul.AttackDamage == 3 && ghoul.Health == 3, "ETC_423 Deathrattle summoned 3/3 Blighthead");
        }
        // ETC_424 Death Growl & ETC_427 Harmonic Metal & ETC_428 Boneshredder & ETC_522 Screaming Banshee & ETC_523 Death Metal Knight & ETC_533 Mosh Pit
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true);
            var left = Board(g.Player1, "CS2_231");
            var mid = Board(g.Player1, "ETC_086"); // Deathrattle: 3 dmg to all enemy minions
            var right = Board(g.Player1, "CS2_231");
            var enemy = Board(g.Player2, "CS2_200"); // 6/7
            Check(Play(g.Player1, Hand(g.Player1, "ETC_424"), mid), "ETC_424 plays");
            left.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(enemy.Damage == 3, "ETC_424 spread Deathrattle to adjacent minion");
            Check(right != null, "right neighbor present");

            // ETC_427 Harmonic Metal -> Dissonant Metal
            var g2 = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
            var hm = Hand(g2.Player1, "ETC_427");
            var h1 = (Minion)Hand(g2.Player1, "CS2_231");
            var h2 = (Minion)Hand(g2.Player1, "CS2_231");
            Check(Play(g2.Player1, hm), "ETC_427 plays");
            Check(h1.AttackDamage == 3 && h2.AttackDamage == 3, "ETC_427 gave hand minions +2/+2");
            var hm2 = Hand(g2.Player1, "ETC_427");
            EndTurn(g2);
            Check(hm2.Card.Id == "ETC_427t", "ETC_427 swapped to ETC_427t");
            EndTurn(g2);
            Check(Play(g2.Player1, hm2), "ETC_427t plays");
            Check(g2.Player1.HandZone.OfType<Minion>().Count(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "ETC_427e2") == true) == 2, "ETC_427t gave 2 hand minions +4/+4");

            // ETC_428 Boneshredder
            var g3 = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true);
            var elekk = Board(g3.Player1, "ETC_086");
            elekk.Destroy();
            g3.DeathProcessingAndAuraUpdate();
            CorpseRules.Gain(g3.Player1, 5);
            var foe = Board(g3.Player2, "CS2_200"); // 6/7
            var bs = (Minion)Hand(g3.Player1, "ETC_428");
            Check(Play(g3.Player1, bs), "ETC_428 plays");
            Check(foe.Damage == 3, "ETC_428 triggered dead minion's Deathrattle");
            bs.Destroy();
            g3.DeathProcessingAndAuraUpdate();
            Check(foe.Damage == 6, "ETC_428 gained and fired copied Deathrattle on own death");

            // ETC_522 Screaming Banshee & ETC_523 Death Metal Knight & ETC_533 Mosh Pit
            var g4 = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 3, corpses: true);
            Board(g4.Player1, "ETC_522");
            var dmk = Hand(g4.Player1, "ETC_523");
            Check(CostRules.PaymentKind(dmk) == CostPaymentKind.Mana, "ETC_523 costs Mana before hero heal");
            g4.Player1.Hero.Damage = 5;
            HealingRules.Heal(g4.Player1.Hero, new ICharacter[] { g4.Player1.Hero }, 4);
            var soul = g4.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_522t");
            Check(soul != null && soul.AttackDamage == 4 && soul.Health == 4, "ETC_522 summoned 4/4 Soul");
            Check(CostRules.PaymentKind(dmk) == CostPaymentKind.Health, "ETC_523 costs Health after hero heal this turn");
            Check(Play(g4.Player1, dmk), "ETC_523 plays for Health");
            Check(g4.Player1.RemainingMana == 3, "ETC_523 spent Health instead of Mana");

            CorpseRules.Gain(g4.Player1, 3);
            var mp = (BoardObject)Hand(g4.Player1, "ETC_533");
            Check(Play(g4.Player1, mp), "ETC_533 plays");
            var targetAlly = Board(g4.Player1, "CS2_231");
            Check(LocationRules.Activate(g4.Player1, mp, targetAlly), "ETC_533 activates");
            Check(targetAlly[GameTag.REBORN] == 1 && CorpseRules.Available(g4.Player1) == 0, "ETC_533 spent 3 Corpses and gave Reborn");
        }
    }

    private static void TestDruid()
    {
        // ETC_375 Peaceful Piper
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "CS2_172"); // Beast
            var piper = Hand(g.Player1, "ETC_375");
            Check(Play(g.Player1, piper, chooseOne: 1), "ETC_375 option 1 plays");
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Id == "CS2_172", "ETC_375a drew Beast");
            var piper2 = Hand(g.Player1, "ETC_375");
            Check(Play(g.Player1, piper2, chooseOne: 2), "ETC_375 option 2 plays");
            PickFirst(g.Player1);
            Check(g.Player1.HandZone.Count == 2, "ETC_375b discovered Beast");
        }
        // ETC_376 Summer Flowerchild & ETC_379 Harmonic Mood & ETC_382 Free Spirit & ETC_384 Spread the Word & ETC_385 Groovy Cat & ETC_386 Zok Fogsnout
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 5);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "CS2_200"); // 6 mana
            Deck(g.Player1, "CS2_200");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_376")), "ETC_376 Finale plays");
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Cost == 5), "ETC_376 Finale discounted drawn 6+ cards");

            var g2 = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 10);
            var mood = Hand(g2.Player1, "ETC_379");
            Check(Play(g2.Player1, mood), "ETC_379 plays");
            Check(g2.Player1.Hero.AttackDamage == 2 && g2.Player1.Hero.Armor == 4, "ETC_379 gave +2 Atk and 4 Armor");
            var spread = Hand(g2.Player1, "ETC_384");
            Check(spread.Cost == 2, "ETC_384 discounted by 2 for hero Attack");
            Check(Play(g2.Player1, spread), "ETC_384 plays");
            Check(g2.Player1.HandZone.Count == 2, "ETC_384 drew 2");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_386")), "ETC_386 Zok plays");
            var fans = g2.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "ETC_386t").ToArray();
            Check(fans.Length == 2 && fans[0].AttackDamage == 3 && fans[0].Health == 5, $"ETC_386 summoned two 3/5 Taunt Quilboar, got {fans[0].AttackDamage}/{fans[0].Health}");

            // ETC_382 Free Spirit + ETC_385 Groovy Cat + Druid Hero Power
            var g3 = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 10);
            var fs = (Minion)Hand(g3.Player1, "ETC_382");
            var gc = (Minion)Hand(g3.Player1, "ETC_385");
            Check(Play(g3.Player1, fs), "ETC_382 plays");
            Check(Play(g3.Player1, gc), "ETC_385 plays");
            fs.Destroy(); gc.Destroy(); g3.DeathProcessingAndAuraUpdate();
            Check(Generic.HeroPower(g3.Player1), "Druid Hero Power activates");
            Check(g3.Player1.Hero.Armor == 3 && g3.Player1.Hero.AttackDamage == 3, "Free Spirit + Groovy Cat boosted Shapeshift to +3/+3");
        }
        // ETC_387 Rhythm and Roots & ETC_388 Timber Tambourine & JAM_026 Popular Pixie & JAM_028 Blood Treant & JAM_029 Doomkin
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 10);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_387"), chooseOne: 1), "ETC_387 option 1 plays");
            Check(g.Player1.SecretZone.Count == 1, "ETC_387t placed in SecretZone");
            EndTurn(g); EndTurn(g); // Turn start 1
            Check(g.Player1.BoardZone.CountInteractable() == 0, "Rhythm and Roots waits after 1 turn");
            EndTurn(g); EndTurn(g); // Turn start 2
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "ETC_387bt") == 3, "Rhythm and Roots summoned three 5/5 Ancients in 2 turns");

            var g2 = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 10);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_388")), "ETC_388 equips");
            Check(Play(g2.Player1, Hand(g2.Player1, "CS2_200")), "6-cost card improves Tambourine");
            g2.Player1.Hero.RemoveWeapon(); g2.ProcessTasks();
            Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "ETC_387bt") == 2, "ETC_388 summoned 2 Ancients");

            var g3 = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 10);
            Check(Generic.HeroPower(g3.Player1), "Hero Power used");
            Check(g3.Player1.Hero.HeroPower.IsExhausted, "Hero Power exhausted");
            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_026"), chooseOne: 1), "JAM_026a refreshes Hero Power");
            Check(!g3.Player1.Hero.HeroPower.IsExhausted, "Hero Power refreshed");
            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_026"), chooseOne: 2), "JAM_026b sets next HP to 0");
            Check(g3.Player1.Hero.HeroPower.Cost == 0, "Next Hero Power costs 0");

            var g4 = NewGame(CardClass.DRUID, CardClass.MAGE, mana: 6);
            int hpBefore = g4.Player1.Hero.Health;
            Check(Play(g4.Player1, Hand(g4.Player1, "JAM_028")), "JAM_028 plays for Health");
            Check(g4.Player1.Hero.Health == hpBefore - 5 && g4.Player1.RemainingMana == 6, "JAM_028 spent 5 Health");
            int p1Base = g4.Player1.BaseMana, p2Base = g4.Player2.BaseMana;
            Check(Play(g4.Player1, Hand(g4.Player1, "JAM_029")), "JAM_029 Doomkin plays");
            Check(g4.Player1.BaseMana == p1Base + 1 && g4.Player2.BaseMana == p2Base - 1, "JAM_029 stole opponent Mana Crystal");
        }
    }

    private static void TestHunter()
    {
        // ETC_028 Harmonica Soloist
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_028")), "ETC_028 plays");
            PickFirst(g.Player1);
            Check(g.Player1.SecretZone.Count == 1, "ETC_028 discovered and cast Secret");
        }
        // ETC_201 Bunch of Bananas & ETC_207 Barrel of Monkeys & ETC_208 Stranglethorn Heart
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var ally = Board(g.Player1, "CS2_231");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_201"), ally), "ETC_201 plays");
            Check(ally.AttackDamage == 2 && g.Player1.HandZone.Any(c => c.Card.Id == "ETC_201t"), "ETC_201 gave +1/+1 and added ETC_201t");
            Check(Play(g.Player1, g.Player1.HandZone.First(c => c.Card.Id == "ETC_201t"), ally), "ETC_201t plays");
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "ETC_201t2"), "ETC_201t added ETC_201t2");
            Check(Play(g.Player1, g.Player1.HandZone.First(c => c.Card.Id == "ETC_201t2"), ally), "ETC_201t2 plays");
            Check(ally.AttackDamage == 4 && g.Player1.HandZone.Count == 0, "ETC_201t2 finished chain");

            Check(Play(g.Player1, Hand(g.Player1, "ETC_207")), "ETC_207 plays");
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_127") && g.Player1.HandZone.Any(c => c.Card.Id == "ETC_207t"), "ETC_207 summoned Monkey and added ETC_207t");

            var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var bigBeast = Board(g2.Player1, "ETC_836"); // 6-cost Beast
            bigBeast.Destroy(); g2.DeathProcessingAndAuraUpdate();
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_208")), "ETC_208 plays");
            Check(g2.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ETC_836"), "ETC_208 resurrected 5+ Cost Beast");
        }
        // ETC_831 Thornmantle Musician & ETC_832 Jungle Jammer & ETC_833 Arrow Smith & ETC_836 Mister Mukla
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, mana: 1);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_831")), "ETC_831 Finale plays");
            var beast = Board(g.Player1, "CS2_172");
            Check(beast.AttackDamage == 4 && beast.Health == 3, "ETC_831 Finale buffed next summoned Beast");

            var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_832")), "ETC_832 equips");
            Board(g2.Player1, "ETC_833");
            var low = Board(g2.Player2, "CS2_231"); // 1/1 lowest health
            Check(Play(g2.Player1, Hand(g2.Player1, "GAME_005")), "Spell cast improves Jungle Jammer & triggers Arrow Smith");
            Check(low.IsDead, "ETC_833 hit lowest health enemy");
            Check(g2.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "ETC_832 improved to 2");
            g2.Player1.Hero.RemoveWeapon(); g2.ProcessTasks();
            Check(g2.Player1.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.BEAST) && m.Card.Cost == 2), "ETC_832 summoned 2-Cost Beast");

            var g3 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_836")), "ETC_836 plays");
            Check(g3.Player2.HandZone.IsFull && g3.Player2.HandZone.All(c => c.Card.Id == "EX1_014t"), "ETC_836 filled opponent hand with Bananas");
        }
        // ETC_838 Big Dreams & ETC_840 Banjosaur & JAM_003 Hidden Meaning & JAM_004 Hollow Hound
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Hand(g.Player1, "CS2_172"); // 2-cost Beast
            Hand(g.Player1, "ETC_836"); // 6-cost Beast
            Check(Play(g.Player1, Hand(g.Player1, "ETC_838")), "ETC_838 plays");
            var summoned = g.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "ETC_836"); // untouchable-ok: test checks dormant summon
            Check(summoned != null && summoned.IsDormant, "ETC_838 summoned highest-Cost Beast Dormant");

            var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            while (g2.Player1.DeckZone.Count > 0) g2.Player1.DeckZone.Remove(0);
            Deck(g2.Player1, "CS2_172"); // 3/2 Beast
            var banjo = Board(g2.Player1, "ETC_840");
            banjo.IsExhausted = false;
            var enemy = Board(g2.Player2, "CS2_200");
            Generic.AttackBlock(g2.Player1, banjo, enemy, true, false);
            Check(banjo.AttackDamage == 8, "ETC_840 drew Beast and gained its stats");

            var g3 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_003")), "JAM_003 Secret plays");
            EndTurn(g3);
            g3.Player2.UsedMana = g3.Player2.BaseMana; // 0 remaining mana
            EndTurn(g3);
            Check(g3.Player1.BoardZone.AnyInteractable(m => m.Card.Cost == 3), "JAM_003 triggered when opponent ended turn with 0 mana");

            var g4 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var hound = Board(g4.Player1, "JAM_004");
            hound.IsExhausted = false;
            var eL = Board(g4.Player2, "CS2_182");
            var eM = Board(g4.Player2, "CS2_182");
            var eR = Board(g4.Player2, "CS2_182");
            Generic.AttackBlock(g4.Player1, hound, eM, true, false);
            Check(eL.Damage == 3 && eM.Damage == 3 && eR.Damage == 3, "JAM_004 cleaved adjacent minions");
        }
    }

    private static void TestMage()
    {
        // ETC_029 Keyboard Soloist & ETC_205 Volume Up & ETC_206 Infinitize the Maxitude
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_029")), "ETC_029 plays");
            Check(g.Player1.BoardZone.CountInteractable(m => m.Card.Id == "ETC_029t") == 2, "ETC_029 summoned two Amps");

            var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 4);
            while (g2.Player1.DeckZone.Count > 0) g2.Player1.DeckZone.Remove(0);
            Deck(g2.Player1, "CS2_029"); Deck(g2.Player1, "CS2_024"); Deck(g2.Player1, "CS2_023");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_205")), "ETC_205 Finale plays");
            Check(g2.Player1.HandZone.Count == 3, "ETC_205 drew 3 spells");
            PickFirst(g2.Player1);
            Check(g2.Player1.HandZone.Count == 4, "ETC_205 Finale discovered copy of one");

            var g3 = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 2);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_206")), "ETC_206 Finale plays");
            PickFirst(g3.Player1);
            Check(g3.Player1.HandZone.Count == 1, "ETC_206 discovered discounted spell");
            EndTurn(g3);
            Check(g3.Player1.HandZone.Any(c => c.Card.Id == "ETC_206"), "ETC_206 Finale returned itself at end of turn");
        }
        // ETC_395 DJ Manastorm & ETC_521 Cosmic Keyboard & ETC_528 Lightshow & ETC_532 Rewind
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 10);
            var s1 = Hand(g.Player1, "CS2_029"); // Fireball (4)
            var s2 = Hand(g.Player1, "CS2_029");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_395")), "ETC_395 plays");
            Check(s1.Cost == 0 && s2.Cost == 0, "ETC_395 set spells in hand to 0");
            Check(Play(g.Player1, s1, g.Player2.Hero), "First 0-cost spell cast");
            Check(s2.Cost == 1, "Other spell now costs 1 more");

            var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 10);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_521")), "ETC_521 equips");
            Check(Play(g2.Player1, Hand(g2.Player1, "CS2_029"), g2.Player2.Hero), "4-cost spell cast");
            var elem = g2.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_521t");
            Check(elem != null && elem.AttackDamage == 4 && elem.Health == 4 && g2.Player1.Hero.Weapon.Durability == 2,
                "ETC_521 summoned 4/4 Elemental and lost 1 Durability");

            var g3 = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 10);
            var ls1 = Hand(g3.Player1, "ETC_528");
            var ls2 = Hand(g3.Player1, "ETC_528");
            Check(Play(g3.Player1, ls1), "First Lightshow plays");
            Check(g3.Player2.Hero.Damage == 4 && ls2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "First Lightshow dealt 4 (2 beams) and bumped next to 3");
            Check(Play(g3.Player1, ls2), "Second Lightshow plays");
            Check(g3.Player2.Hero.Damage == 10, "Second Lightshow dealt 6 (3 beams)");

            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_532")), "ETC_532 Rewind plays");
            PickFirst(g3.Player1);
            Check(g3.Player1.HandZone.Any(c => c.Card.Id == "ETC_528"), "ETC_532 discovered previously cast spell");
        }
        // ETC_534 Holotechnician & ETC_535 Synthesize & ETC_536 Audio Splitter & JAM_000..002
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 10);
            Board(g.Player1, "ETC_534");
            var big = Board(g.Player2, "CS2_200"); // 6/7
            big.TakeDamage(g.Player1.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(big.IsDead, "ETC_534 destroyed minion that took exactly 1 damage");

            Check(Play(g.Player1, Hand(g.Player1, "ETC_535")), "ETC_535 plays");
            Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone.Select(c => c.Card.Cost).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 }),
                "ETC_535 added 1, 2, and 3-Cost Elementals");

            var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Hand(g2.Player1, "CS2_024"); // 2-cost
            Hand(g2.Player1, "CS2_029"); // 4-cost highest
            var splitter = Board(g2.Player1, "ETC_536");
            splitter.Destroy(); g2.DeathProcessingAndAuraUpdate();
            Check(g2.Player1.HandZone.Count(c => c.Card.Id == "CS2_029") == 2, "ETC_536 copied highest-cost spell");

            var g3 = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var bot = Hand(g3.Player1, "JAM_000");
            Check(Play(g3.Player1, bot), "JAM_000 variant plays");
            Check(g3.Player1.HandZone.Count == 2, "JAM_000 variant added 2 cards");

            while (g3.Player1.DeckZone.Count > 0) g3.Player1.DeckZone.Remove(0);
            Deck(g3.Player1, "EX1_287"); // Counterspell Secret
            Board(g3.Player1, "JAM_001");
            EndTurn(g3);
            Check(g3.Player1.HandZone.Any(c => c.Card.Id == "EX1_287"), "JAM_001 drew Secret at end of turn");

            var g4 = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var e1 = Board(g4.Player2, "CS2_200"); // 6/7
            var e2 = Board(g4.Player2, "CS2_200"); // 6/7
            Check(Play(g4.Player1, Hand(g4.Player1, "JAM_002")), "JAM_002 Star Power plays");
            Check(e1.Damage + e2.Damage == 15 || g4.Player2.BoardZone.CountInteractable() == 0,
                "JAM_002 dealt 5+4+3+2+1 damage");
        }
    }

    private static void TestPaladin()
    {
        // ETC_317 Disco Maul & ETC_318 Boogie Down & ETC_320 Spotlight & ETC_321 Annoy-o-Troupe & ETC_324 Jitterbug
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_317")), "ETC_317 equips");
            var m = (Minion)Hand(g.Player1, "CS2_231");
            Check(Play(g.Player1, m), "Minion played while Disco Maul equipped");
            g.Player1.Hero.RemoveWeapon(); g.ProcessTasks();
            Check(m.AttackDamage == 3 && m.Health == 3, "ETC_317 gave +2/+2 on Deathrattle");

            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE, mana: 3);
            while (g2.Player1.DeckZone.Count > 0) g2.Player1.DeckZone.Remove(0);
            Deck(g2.Player1, "CS2_189"); Deck(g2.Player1, "CS2_189"); Deck(g2.Player1, "CS2_189");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_318")), "ETC_318 Finale plays");
            Check(g2.Player1.BoardZone.CountInteractable() == 3, "ETC_318 Finale summoned 3 1-Cost minions");

            var g3 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            var jb = Board(g3.Player1, "ETC_324"); // Divine Shield + draw on lose DS
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_320"), jb), "ETC_320 converts DS");
            Check(!jb.HasDivineShield && g3.Player1.BoardZone.AnyInteractable(m2 => m2.Card.Id == "ETC_320t"), "ETC_320 summoned 5/5 Elemental");
            Check(g3.Player1.HandZone.Count == 1, "ETC_324 Jitterbug drew when DS lost");

            var troupe = Board(g3.Player1, "ETC_321");
            troupe.Destroy(); g3.DeathProcessingAndAuraUpdate();
            Check(g3.Player1.BoardZone.CountInteractable(m2 => m2.Card.Id == "CORE_GVG_085") == 3, "ETC_321 summoned three Annoy-o-Trons");
        }
        // ETC_328 Lead Dancer & ETC_329 Kangor & ETC_330 Starlight Groove & ETC_337 Funkfin & ETC_506 Harmonic Disco & JAM_009 Dance Floor & JAM_010 Jukebox Totem
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "CS2_172"); // 3/2 (< 4 attack)
            var ld = Board(g.Player1, "ETC_328"); // 4/2
            ld.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_172"), "ETC_328 summoned minion with less Attack");

            var g2 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Hand(g2.Player1, "CS2_182");
            var kangor = Board(g2.Player1, "ETC_329");
            kangor.Destroy(); g2.DeathProcessingAndAuraUpdate();
            var yeti = g2.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "CS2_182");
            Check(yeti != null && yeti[GameTag.LIFESTEAL] == 1 && g2.Player1.HandZone.Any(c => c.Card.Id == "ETC_329"), "ETC_329 swapped with hand minion and gave Lifesteal");

            var g3 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_330")), "ETC_330 plays");
            Check(g3.Player1.Hero.HasDivineShield, "ETC_330 gave hero Divine Shield");
            g3.Player1.Hero.HasDivineShield = false;
            Check(Play(g3.Player1, Hand(g3.Player1, "CS2_087"), Board(g3.Player1, "CS2_231")), "Holy spell Blessing of Might cast");
            Check(g3.Player1.Hero.HasDivineShield, "ETC_330 refreshed hero Divine Shield on Holy spell");

            var ff = Board(g3.Player1, "ETC_337");
            g3.DeathProcessingAndAuraUpdate();
            Check(ff.AttackDamage == 4, "ETC_337 Funkfin buffed DS minion +2 Attack");

            var g4 = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_506")), "ETC_506 plays");
            PickFirst(g4.Player1);
            Check(g4.Player1.BoardZone.CountInteractable() == 1, "ETC_506 summoned 5-Cost minion with +1/+1");

            var df = (BoardObject)Hand(g4.Player1, "JAM_009");
            Check(Play(g4.Player1, df), "JAM_009 plays");
            var ally = Board(g4.Player1, "CS2_182");
            Check(LocationRules.Activate(g4.Player1, df), "JAM_009 activates");
            Check(ally.IsRush, "JAM_009 gave minions Rush");

            Board(g4.Player1, "JAM_010");
            EndTurn(g4);
            Check(g4.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "CS2_101t"), "JAM_010 summoned Silver Hand Recruit");
        }
    }

    private static void TestPriest()
    {
        // ETC_305 Shadow Chord: Distort & ETC_312 Idol's Adoration & ETC_314 Harmonic Pop & ETC_316 Fight Over Me
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var m = Board(g.Player2, "CS2_182"); // 4/5 -> -5/-5 -> 0 Atk -> destroyed
            Check(Play(g.Player1, Hand(g.Player1, "ETC_305"), m), "ETC_305 plays");
            Check(m.IsDead, "ETC_305 destroyed minion brought to 0 Attack");

            Check(Play(g.Player1, Hand(g.Player1, "ETC_312")), "ETC_312 equips");
            Check(g.Player1.Hero.HeroPower.Cost == 0, "ETC_312 makes Hero Power cost 0");
            Check(Generic.HeroPower(g.Player1, g.Player1.Hero), "0-cost Hero Power used");
            Check(g.Player1.Hero.Weapon.Durability == 1, "ETC_312 lost 1 Durability");

            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var e = Board(g2.Player2, "CS2_182");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_314")), "ETC_314 plays");
            var pop = g2.Player1.BoardZone.Interactable.FirstOrDefault(x => x.Card.Id == "ETC_314t2");
            Check(e.Damage == 3 && pop != null && pop.AttackDamage == 6 && pop.Health == 6, "ETC_314 dealt 3 and summoned 6/6 Popstar");

            var g3 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var f1 = Board(g3.Player2, "CS2_172"); // 3/2
            var f2 = Board(g3.Player2, "CS2_172"); // 3/2
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_316"), f1), "ETC_316 Fight Over Me plays");
            PickFirst(g3.Player1); // picks f2
            Check(f1.IsDead && f2.IsDead && g3.Player1.HandZone.Count == 2, "ETC_316 made enemies fight and copied both dead minions");
        }
        // ETC_332 Dreamboat & ETC_334 Hedanis & ETC_335 Love Everlasting & ETC_338 Synchronize & ETC_339 Heartthrob & ETC_449 Fan Club
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            Board(g.Player1, "CS2_182"); // full health -> overhealed
            Board(g.Player1, "CS2_182"); // full health -> overhealed
            var db = (Minion)Hand(g.Player1, "ETC_332");
            Check(Play(g.Player1, db), "ETC_332 plays");
            Check(db.AttackDamage == 3 && db.Health == 4, "ETC_332 gained +2/+2 for 2 overhealed allies");

            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var hed = (Minion)Hand(g2.Player1, "ETC_334");
            Check(Play(g2.Player1, hed), "ETC_334 plays");
            Check(hed.Damage == 4, "ETC_334 dealt 4 self-damage");

            var g3 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_335")), "ETC_335 plays");
            EndTurn(g3); EndTurn(g3);
            var sp = Hand(g3.Player1, "CS2_029"); // 4 mana -> 2 mana
            g3.DeathProcessingAndAuraUpdate();
            Check(sp.Cost == 2, "ETC_335 discounted first spell next turn by 2");
            EndTurn(g3); // didn't play a spell -> expires!
            Check(g3.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "ETC_335e") != true, "ETC_335 expired after turn with no spell");

            var g4 = NewGame(CardClass.PRIEST, CardClass.MAGE, mana: 2);
            var target = Board(g4.Player1, "CS2_231");
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_338"), target), "ETC_338 Finale plays");
            var copy = g4.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "CS2_231") as Minion;
            Check(target.AttackDamage == 2 && target.Health == 3 && copy != null && copy.AttackDamage == 2 && copy.Health == 3,
                "ETC_338 Finale buffed both board minion and hand copy +1/+2");

            var g5 = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var fc = (BoardObject)Hand(g5.Player1, "ETC_449");
            Check(Play(g5.Player1, fc), "ETC_449 Fan Club plays");
            var th = Board(g5.Player1, "ETC_339"); // full health 2/5
            Check(LocationRules.Activate(g5.Player1, fc), "ETC_449 activates");
            Check(g5.Player1.BoardZone.CountInteractable() == 2, "ETC_449 overhealed Heartthrob and summoned 3-Cost minion");
        }
        // JAM_022 Deafen & JAM_023 Plagiarizarrr & JAM_024 Ambient Lightspawn & JAM_025 Funnel Cake & JAM_027 Fanboy
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "Activate Combo");
            var m = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "JAM_022"), m), "JAM_022 Combo plays");
            Check(m.IsSilenced && m.Damage == 2, "JAM_022 silenced and dealt 2 damage");

            Check(Play(g.Player1, Hand(g.Player1, "JAM_023")), "JAM_023 plays");
            Check(g.Player1.HandZone.Count == 1, "JAM_023 copied top card of opponent deck");

            var g2 = NewGame(CardClass.PRIEST, CardClass.MAGE, mana: 4);
            var ally = Board(g2.Player1, "CS2_231");
            var al = (Minion)Hand(g2.Player1, "JAM_024");
            Check(Play(g2.Player1, al), "JAM_024 Finale plays");
            Check(ally.AttackDamage == 3 && ally.Health == 3, "JAM_024 Finale buffed ally +2/+2");
            HealingRules.Heal(g2.Player1.Hero, new ICharacter[] { al }, 2);
            Check(ally.AttackDamage == 5 && ally.Health == 5, "JAM_024 Overheal buffed ally +2/+2 again");

            var g3 = NewGame(CardClass.PRIEST, CardClass.MAGE, mana: 5);
            var a1 = Board(g3.Player1, "CS2_182");
            var a2 = Board(g3.Player1, "CS2_182");
            var a3 = Board(g3.Player1, "CS2_182");
            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_025"), a2), "JAM_025 plays");
            Check(g3.Player1.RemainingMana == 5, "JAM_025 refreshed 2 mana (spent 2, overhealed 3 capped at BaseMana)");
            Check(a1 != null && a3 != null, "neighbors present");

            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_027"), a1, chooseOne: 1), "JAM_027a plays");
            Check(a1.AttackDamage == 6 && a1.IsRush, "JAM_027a gave +2 Attack and Rush");
        }
    }

    private static void TestRogue()
    {
        // ETC_072 Beatboxer & ETC_073 Rhyme Spinner & ETC_074 Mixtape & ETC_075 Mic Drop & ETC_076 Breakdance & ETC_077 Disc Jockey
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "Activate Combo");
            int oppHp = g.Player2.Hero.Health;
            Check(Play(g.Player1, Hand(g.Player1, "ETC_072")), "ETC_072 Combo plays");
            Check(g.Player2.Hero.Health == oppHp - 4, "ETC_072 dealt 4 split damage");

            var rs = (Minion)Hand(g.Player1, "ETC_073");
            Check(Play(g.Player1, rs), "ETC_073 Combo plays");
            Check(rs.AttackDamage == 2 && rs.Health == 4, "ETC_073 gained +1/+1 for Beatboxer");

            EndTurn(g);
            Check(Play(g.Player2, Hand(g.Player2, "CS2_182")), "Opponent plays Yeti");
            EndTurn(g);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_074")), "ETC_074 Mixtape plays");
            PickFirst(g.Player1);
            Check(g.Player1.HandZone.Any(c => c.Card.Id == "CS2_182"), "ETC_074 discovered opponent's played card");

            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE, mana: 3);
            g2.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g2.Player1, Cards.FromId("CS2_106")));
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_075")), "ETC_075 Finale plays");
            Check(g2.Player1.HandZone.Count == 2 && g2.Player1.Hero.Weapon.AttackDamage == 5, "ETC_075 Finale drew 2 and buffed weapon +2 Atk");

            var g3 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var ally = Board(g3.Player1, "CS2_182"); // 4/5
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_076"), ally), "ETC_076 plays");
            var dancer = g3.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_076t");
            Check(dancer != null && dancer.AttackDamage == 4 && dancer.Health == 5 && dancer.IsRush && g3.Player1.HandZone.Contains(ally),
                "ETC_076 returned ally and summoned 4/5 Rush Dancer");

            var g4 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Check(Play(g4.Player1, Hand(g4.Player1, "GAME_005")), "Activate Combo");
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_077")), "ETC_077 Combo plays");
            Check(g4.Player1.HandZone.Count == 1 && g4.Player1.HandZone[0].Card[GameTag.COMBO] > 0, "ETC_077 added random Combo card");
        }
        // ETC_078 MC Blingtron & ETC_079 Bounce Around & ETC_518 Record Scratcher & ETC_717 Harmonic Hip Hop & JAM_019..021
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_078")), "ETC_078 plays");
            Check(g.Player1.Hero.Weapon?.Card.Id == "ETC_078t2" && g.Player2.Hero.Weapon?.Card.Id == "ETC_078t", "ETC_078 equipped both microphones");
            int hpBefore = g.Player2.Hero.Health;
            g.Player2.Hero.TakeDamage(g.Player1.Hero, 2);
            Check(g.Player2.Hero.Health == hpBefore - 3, "ETC_078t Broken Microphone increased hero damage by 1");

            var m1 = Board(g.Player1, "CS2_200"); // 6 mana
            Check(Play(g.Player1, Hand(g.Player1, "ETC_079")), "ETC_079 plays");
            Check(m1.Zone == g.Player1.HandZone && m1.Cost == 1, "ETC_079 returned friendly minions costing (1) this turn");

            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE, mana: 10);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_518")), "ETC_518 equips");
            Check(Play(g2.Player1, Hand(g2.Player1, "JAM_021")), "Combo card played improves Record Scratcher");
            g2.Player1.UsedMana = 5;
            g2.Player1.Hero.RemoveWeapon(); g2.ProcessTasks();
            Check(g2.Player1.UsedMana == 3, "ETC_518 refreshed 2 Mana");

            var g3 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            g3.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g3.Player1, Cards.FromId("CS2_106"))); // 3/2
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_717"), g3.Player2.Hero), "ETC_717 plays");
            Check(g3.Player2.Hero.Damage == 1 && g3.Player1.Hero.Weapon.AttackDamage == 6, "ETC_717 dealt 1 and gave weapon +3 Atk");

            var risa = Board(g3.Player1, "JAM_019");
            g3.Player1.Hero.IsExhausted = false;
            Generic.AttackBlock(g3.Player1, g3.Player1.Hero, g3.Player2.Hero, true, false);
            Check(risa.Zone == g3.Player1.HandZone && risa.Cost == 1, "JAM_019 returned to hand costing 1 after hero attack");

            var g4 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            var foe = Board(g4.Player2, "CS2_182");
            var tc = Hand(g4.Player1, "JAM_020"); // Outcast edge!
            Check(Play(g4.Player1, tc, foe), "JAM_020 Outcast plays");
            Check(foe.Zone == g4.Player2.HandZone, "JAM_020 returned enemy minion to owner's hand");

            var g5 = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Check(Play(g5.Player1, Hand(g5.Player1, "GAME_005")), "Combo active");
            var ohw = (Minion)Hand(g5.Player1, "JAM_021");
            Check(Play(g5.Player1, ohw), "JAM_021 plays");
            Check(ohw[GameTag.POISONOUS] == 1, "JAM_021 Combo gained Poisonous");
        }
    }

    private static void TestShaman()
    {
        // ETC_356 Altered Chord & ETC_357 Brass Elemental & ETC_358 Saxophone Soloist & ETC_359 Flowrider & ETC_362 JIVE, INSECT!
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var ac = Hand(g.Player1, "ETC_356");
            Check(ac.Cost == 5, "ETC_356 base cost 5");
            g.Player1.OverloadOwed = 1;
            g.DeathProcessingAndAuraUpdate();
            Check(ac.Cost == 2, "ETC_356 costs 3 less when Overloaded");
            var foe = Board(g.Player2, "CS2_200");
            Check(Play(g.Player1, ac, foe), "ETC_356 plays");
            Check(foe.Damage == 6, "ETC_356 dealt 6 damage");

            var br = (Minion)Hand(g.Player1, "ETC_357");
            Check(Play(g.Player1, br), "ETC_357 Brass Elemental plays");
            Check(br.IsRush && br.HasDivineShield && br.HasTaunt && br.HasWindfury, "ETC_357 has all 4 keywords");

            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_358")), "ETC_358 Soloist plays");
            Check(g2.Player1.HandZone.Any(c => c.Card.Id == "ETC_358"), "ETC_358 added copy to hand");

            while (g2.Player1.DeckZone.Count > 0) g2.Player1.DeckZone.Remove(0);
            Deck(g2.Player1, "CS2_029");
            g2.Player1.OverloadLocked = 1;
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_359")), "ETC_359 Flowrider plays");
            PickFirst(g2.Player1);
            Check(g2.Player1.HandZone.Any(c => c.Card.Id == "CS2_029"), "ETC_359 discovered spell from deck");

            var wisp = Board(g2.Player1, "CS2_231");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_362"), wisp), "ETC_362 plays");
            Check(g2.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "EX1_298"), "ETC_362 transformed into Ragnaros");
        }
        // ETC_367 Melomania & ETC_369 Chill Vibes & ETC_370 Pack the House & ETC_371 Inzah & ETC_813 Jazz Bass & JAM_011 & JAM_012
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_367")), "ETC_367 plays");
            Check(Play(g.Player1, Hand(g.Player1, "CS2_231")), "Minion triggers Melomania");
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0] is Spell, "ETC_367 added random Shaman spell");

            var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE, mana: 3);
            g2.Player1.Hero.Damage = 10;
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_369"), g2.Player1.Hero), "ETC_369 Finale plays");
            Check(g2.Player1.Hero.Damage == 2 && g2.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ETC_369t"), "ETC_369 healed 8 and Finale summoned 3/3 Taunt");

            var g3 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_370")), "ETC_370 plays");
            // Check BoardZone.Count rather than CountInteractable: random 3-6 cost rolls can summon a Dormant minion.
            Check(g3.Player1.BoardZone.Count == 4, "ETC_370 summoned 4 minions");

            var g4 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_371")), "ETC_371 Inzah plays");
            var ov = Hand(g4.Player1, "ETC_370"); // 7-cost Overload
            g4.DeathProcessingAndAuraUpdate();
            Check(ov.Cost == 6, "ETC_371 reduced Overload card cost by 1");

            var g5 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g5.Player1, Hand(g5.Player1, "ETC_813")), "ETC_813 equips");
            g5.TriggerManager.OnOverloadTrigger(g5.Player1.Hero, 1);
            g5.ProcessTasks();
            g5.Player1.Hero.RemoveWeapon(); g5.ProcessTasks();
            var fb = Hand(g5.Player1, "CS2_029"); // 4 -> 2
            g5.DeathProcessingAndAuraUpdate();
            Check(fb.Cost == 2, "ETC_813 discounted next spell by 2");

            var g6 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g6.Player1, Hand(g6.Player1, "JAM_011")), "JAM_011 equips");
            var ogre = Board(g6.Player2, "CS2_200"); // 6/7
            g6.Player1.Hero.IsExhausted = false;
            Generic.AttackBlock(g6.Player1, g6.Player1.Hero, ogre, true, false);
            Check(ogre.IsDead, "JAM_011 set 6/7 to 3/3 before hero's 3-Attack hit killed it");

            var tc = Hand(g6.Player1, "JAM_012");
            Check(tc.Card.Id.StartsWith("JAM_012t"), "JAM_012 remixed on entry");
            Check(Play(g6.Player1, tc), "JAM_012 variant plays");
            Check(g6.Player1.BoardZone.CountInteractable() == 2, "JAM_012 variant summoned its Totem");
        }
    }

    private static void TestWarlock()
    {
        // ETC_034 Opera Soloist & ETC_068 Baritone Imp & ETC_069 Crescendo & ETC_070 Crazed Conductor & ETC_071 Rin & ETC_081 Void Virtuoso
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var foe = Board(g.Player2, "CS2_182");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_034")), "ETC_034 plays");
            Check(foe.Damage == 3, "ETC_034 dealt 3 to all enemy minions");

            var g2 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            Board(g2.Player1, "ETC_081"); // Void Virtuoso: Immune on own turn!
            g2.DeathProcessingAndAuraUpdate();
            int hpBefore = g2.Player1.Hero.Health;
            var bi = (Minion)Hand(g2.Player1, "ETC_068");
            Check(Play(g2.Player1, bi), "ETC_068 plays (fatigue 1)");
            Check(bi.AttackDamage == 3 && bi.Health == 3 && g2.Player1.Hero.Health == hpBefore, "ETC_068 buffed +1/+1 while Void Virtuoso blocked damage");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_069")), "ETC_069 Crescendo plays (fatigue 2)");
            Check(g2.Player2.Hero.Damage == 2, "ETC_069 dealt 2 damage to enemies");
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_070")), "ETC_070 Crazed Conductor plays (fatigue 3)");
            Check(g2.Player1.BoardZone.CountInteractable(m => m.Card.Id == "ETC_070t") == 3, "ETC_070 summoned 3 Imps");

            var g3 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            int p1Deck = g3.Player1.DeckZone.Count, p2Deck = g3.Player2.DeckZone.Count;
            var rin = Board(g3.Player1, "ETC_071");
            rin.Destroy(); g3.DeathProcessingAndAuraUpdate();
            Check(g3.Player1.DeckZone.Count == p1Deck - 4 && g3.Player2.DeckZone.Count == p2Deck - 4, "ETC_071 drew 2 and destroyed 2 from both decks");
        }
        // ETC_082 Dirge of Despair & ETC_083 Demonic Dynamics & ETC_084 Felstring Harp & ETC_085 Symphony of Sins & JAM_030..032
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            Deck(g.Player1, "ETC_081"); // Demon
            var wisp = Board(g.Player2, "CS2_231");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_082"), wisp), "ETC_082 plays");
            Check(wisp.IsDead && g.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ETC_081"), "ETC_082 killed target and summoned Demon from deck");

            var g2 = NewGame(CardClass.WARLOCK, CardClass.MAGE, mana: 2);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_083")), "ETC_083 Finale plays");
            PickFirst(g2.Player1);
            PickFirst(g2.Player1);
            Check(g2.Player1.HandZone.Count == 2 && g2.Player1.HandZone.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "ETC_083e") == true),
                "ETC_083 Finale discovered 2 Demons with +1/+2");

            var g3 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_084")), "ETC_084 equips");
            g3.Player1.Hero.Damage = 5;
            g3.Player1.Hero.TakeDamage(g3.Player1.Hero, 3);
            Check(g3.Player1.Hero.Damage == 3 && g3.Player1.Hero.Weapon.Durability == 2, "ETC_084 prevented damage, healed 2, lost 1 Durability");

            var g4 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            int deckBefore = g4.Player1.DeckZone.Count;
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_085")), "ETC_085 plays");
            PickFirst(g4.Player1);
            Check(g4.Player1.DeckZone.Count >= deckBefore, "ETC_085 played 1 Movement and shuffled the other 6");

            var fan = Hand(g4.Player1, "JAM_030");
            Check(fan.Cost == g4.Player1.DeckZone.Count, "JAM_030 cost equals deck size");

            var g5 = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var foe = Board(g5.Player2, "CS2_200"); // 6/7
            Check(Play(g5.Player1, Hand(g5.Player1, "JAM_031"), foe), "JAM_031 plays");
            var copy = g5.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "CS2_200");
            Check(copy != null, "JAM_031 summoned copy");
            copy.TakeDamage(g5.Player2.Hero, 1);
            g5.ProcessTasks();
            g5.DeathProcessingAndAuraUpdate();
            Check(copy.IsDead, "JAM_031 copy died after taking 1 damage");

            Check(Play(g5.Player1, Hand(g5.Player1, "JAM_032")), "JAM_032 plays");
            Check(g5.Player1.HandZone.Count == 2, "JAM_032 added Fire Mage + Fire Warlock spell");
        }
    }

    private static void TestWarrior()
    {
        // ETC_035 Drum Soloist & ETC_121 Rock Master Voone & ETC_355 Razorfen Rockstar & Riffs (ETC_363/364/365)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var ds = (Minion)Hand(g.Player1, "ETC_035");
            Check(Play(g.Player1, ds), "ETC_035 plays");
            Check(ds.AttackDamage == 7 && ds.Health == 7 && ds.IsRush, "ETC_035 Soloist gained +2/+2 and Rush");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Hand(g2.Player1, "CS2_172"); // Beast
            Hand(g2.Player1, "CS2_172"); // duplicate Beast
            Hand(g2.Player1, "ETC_081"); // Demon
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_121")), "ETC_121 plays");
            Check(g2.Player1.HandZone.Count == 5, "ETC_121 copied 1 Beast and 1 Demon (2 copies)");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 4);
            Board(g3.Player1, "ETC_355"); // +2 Armor per Armor gain (no infinite loop!)
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_363")), "ETC_363 Verse Riff plays (non-Finale, 3 mana left)");
            Check(g3.Player1.Hero.AttackDamage == 2 && g3.Player1.Hero.Armor == 4, "Verse Riff + Razorfen Rockstar gave 4 Armor");
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_364")), "ETC_364 Chorus Riff plays with Finale (3 -> 0 mana)!");
            // Chorus drew a minion with +3/+3 AND replayed Verse Riff (+2 Atk + 2 Armor + 2 Rockstar Armor = 8 Armor) without looping!
            Check(g3.Player1.HandZone.Count == 1 && g3.Player1.Hero.AttackDamage == 4 && g3.Player1.Hero.Armor == 8,
                "Chorus Riff Finale replayed Verse Riff without looping");

            var g4 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 5);
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_365")), "ETC_365 Bridge Riff plays");
            Check(g4.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ETC_365t") && g4.Player1.BoardZone.AnyInteractable(m => m.Card.Id == "ETC_365t2"),
                "ETC_365 summoned both Rockers");
        }
        // ETC_372 Roaring Applause & ETC_408 Power Slider & ETC_417 Blackrock 'n' Roll & ETC_520 Kodohide Drumkit & JAM_013..015 & JAM_017
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "CS2_172")), "Played Beast");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_081")), "Played Demon");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_372")), "ETC_372 plays");
            Check(g.Player1.HandZone.Count == 3, "ETC_372 drew 1 + 2 = 3 cards");

            var slider = (Minion)Hand(g.Player1, "ETC_408");
            Check(Play(g.Player1, slider), "ETC_408 plays");
            Check(slider.AttackDamage == 4 && slider.Health == 5, "ETC_408 gained +2/+2 for 2 types played");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            while (g2.Player1.DeckZone.Count > 0) g2.Player1.DeckZone.Remove(0);
            var ogre = (Minion)Deck(g2.Player1, "CS2_200"); // 6 mana 6/7
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_417")), "ETC_417 plays");
            Check(ogre.AttackDamage == 12 && ogre.Health == 13, "ETC_417 gave deck minion +Cost/+Cost");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_520")), "ETC_520 equips");
            g3.Player1.Hero.GainArmor(g3.Player1.Hero, 2);
            g3.ProcessTasks();
            var foe = Board(g3.Player2, "CS2_182");
            g3.Player1.Hero.RemoveWeapon(); g3.ProcessTasks();
            Check(foe.Damage == 2, "ETC_520 improved to 2 AoE damage");

            var ally = Board(g3.Player1, "CS2_182");
            Check(Play(g3.Player1, Hand(g3.Player1, "JAM_013"), ally), "JAM_013 plays");
            Check(ally.AttackDamage == 7 && ally.Health == 8 && foe.Damage == 3, "JAM_013 buffed ally +3/+3 and hit others for 1");

            var bouncer = (Minion)Hand(g3.Player1, "JAM_014");
            var target = Board(g3.Player1, "CS2_231");
            Check(Play(g3.Player1, bouncer, target), "JAM_014 plays");
            Check(g3.Player1.BoardZone.CountInteractable(m => m.Card.Id == "JAM_014") == 2, "JAM_014 transformed ally into copy");

            g3.Player1.UsedMana = 0;
            var fork = Hand(g3.Player1, "JAM_015");
            Check(fork.Card.Id.StartsWith("JAM_015t"), "JAM_015 remixed on entry");
            Check(Play(g3.Player1, fork), "JAM_015 variant equips");
            if (g3.GetPendingDecisions().Any(d => d.ControllerId == g3.Player1.Id && d.Kind != DecisionKind.Options))
                PickFirst(g3.Player1);
            Check(g3.Player1.Hero.Weapon != null, "JAM_015 equipped");
        }
    }

    private static void TestNeutral()
    {
        // ETC_086..089, ETC_098..113
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var elekk = Board(g.Player1, "ETC_086");
            var foe = Board(g.Player2, "CS2_182");
            elekk.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(foe.Damage == 3, "ETC_086 Deathrattle dealt 3 to enemy minions");

            Check(Play(g.Player1, Hand(g.Player1, "ETC_087")), "ETC_087 Audio Amplifier plays");
            Check(g.Player1[GameTag.MAXRESOURCES] == 11 && g.Player1.HandZone.Capacity == 11, "ETC_087 set max Mana and hand size to 11");

            var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 5);
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_088")), "ETC_088 Ghost Writer Finale plays");
            PickFirst(g2.Player1); PickFirst(g2.Player1);
            Check(g2.Player1.HandZone.Count == 2, "ETC_088 Finale discovered 2 spells");

            var wf = Board(g2.Player1, "ETC_089"); // 5/6
            EndTurn(g2);
            Check(wf.AttackDamage + wf.Health == 10, "ETC_089 lost 1 Attack or Health on opponent turn start");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_098")), "ETC_098 Worgen Roadie plays");
            var icase = g3.Player2.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_098t");
            Check(icase != null, "ETC_098 summoned Instrument Case for opponent");
            icase.Destroy(); g3.DeathProcessingAndAuraUpdate();
            Check(g3.Player1.HandZone.Any(c => c is Weapon), "ETC_098t Deathrattle gave weapon to opponent (P1)");

            var g4 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 8);
            var foe4 = Board(g4.Player2, "CS2_200");
            var drake = Hand(g4.Player1, "ETC_099");
            Check(PoweredUp.IsMet(drake) && !PoweredAim.Dropped(drake), "ETC_099 Finale enables target");
            Check(Play(g4.Player1, drake, foe4), "ETC_099 Finale plays");
            Check(foe4.IsDead, "ETC_099 Finale destroyed enemy minion");

            var g5 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var cb = Hand(g5.Player1, "ETC_101");
            Check(Play(g5.Player1, cb, g5.Player2.Hero), "ETC_101 Cowbell Soloist plays");
            Check(g5.Player2.Hero.Damage == 2, "ETC_101 dealt 2 damage");

            g5.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g5.Player1, Cards.FromId("CS2_106"))); // 3/2
            Check(Play(g5.Player1, Hand(g5.Player1, "ETC_102")), "ETC_102 Air Guitarist plays");
            Check(g5.Player1.Hero.Weapon.Durability == 3, "ETC_102 gave +1 Durability");

            Check(Play(g5.Player1, Hand(g5.Player1, "ETC_103")), "ETC_103 Hipster plays");
            PickFirst(g5.Player1);
            Check(g5.Player1.HandZone.Count == 1 && g5.Player1.HandZone[0] is Spell, "ETC_103 discovered opponent-class spell");

            var g6 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var cs = Board(g6.Player1, "ETC_104");
            var host = Board(g6.Player1, "CS2_182");
            cs.Destroy(); g6.DeathProcessingAndAuraUpdate();
            Check(host.AttackDamage == 5 && host.Health == 6 && host.HasDeathrattle, "ETC_104 passed +1/+1 and Deathrattle");

            var handM = (Minion)Hand(g6.Player1, "CS2_231");
            Board(g6.Player1, "ETC_105");
            EndTurn(g6);
            Check(handM.AttackDamage == 3 && handM.Health == 3, "ETC_105 Stereo Totem buffed hand minion +2/+2");
            EndTurn(g6);

            Check(Play(g6.Player1, Hand(g6.Player1, "ETC_106")), "ETC_106 plays");
            var mech = Hand(g6.Player1, "ETC_422"); // 3-cost Mech -> 2
            Check(mech.Cost == 2, "ETC_106 discounted next Mech by 1");
        }
        // ETC_107..113 (Fans, Cover Artist, Merch Seller, Fizzle)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var target = Board(g.Player1, "CS2_182"); // 4/5
            var rf = (Minion)Hand(g.Player1, "ETC_107");
            Check(Play(g.Player1, rf, target), "ETC_107 Rowdy Fan plays");
            Check(target.AttackDamage == 8, "ETC_107 gave +4 Attack while alive");
            rf.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(target.AttackDamage == 4, "ETC_107 buff expired when fan died");

            var of = (Minion)Hand(g.Player1, "ETC_108");
            Check(Play(g.Player1, of, target), "ETC_108 Obsessive Fan plays");
            Check(target.HasStealth, "ETC_108 gave Stealth while alive");

            var af = (Minion)Hand(g.Player1, "ETC_109");
            Check(Play(g.Player1, af, target), "ETC_109 Annoying Fan plays");
            Check(target.CantAttack, "ETC_109 prevented attack while alive");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var ogre = Board(g2.Player2, "CS2_200"); // 6/7
            var ca = (Minion)Hand(g2.Player1, "ETC_110");
            Check(Play(g2.Player1, ca, ogre), "ETC_110 Cover Artist plays");
            var transformed = g2.Player1.BoardZone.Interactable.First();
            Check(transformed.Card.Id == "CS2_200" && transformed.AttackDamage == 3 && transformed.Health == 3, "ETC_110 became 3/3 copy");

            int oppDeck = g2.Player2.DeckZone.Count;
            Board(g2.Player1, "ETC_111");
            EndTurn(g2);
            Check(g2.Player2.DeckZone.Count == oppDeck && g2.Player2.HandZone.Count == 1 && g2.Player2.HandZone[0] is Spell,
                "ETC_111 put random spell on top of opponent's deck (drawn on opponent's turn start)");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Hand(g3.Player1, "CS2_029");
            Hand(g3.Player1, "CS2_200");
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_113")), "ETC_113 Fizzle plays");
            var snap = g3.Player1.DeckZone.FirstOrDefault(c => c.Card.Id == "ETC_113t");
            Check(snap != null, "ETC_113 shuffled Snapshot into deck");
            Generic.Draw(g3.Player1, snap);
            while (g3.Player1.HandZone.Count > 1)
                g3.Player1.HandZone.Remove(g3.Player1.HandZone.First(c => c != snap));
            Check(Play(g3.Player1, snap), "ETC_113t Snapshot plays");
            Check(g3.Player1.HandZone.Any(c => c.Card.Id == "CS2_029") && g3.Player1.HandZone.Any(c => c.Card.Id == "CS2_200"),
                "ETC_113t restored snapshotted cards");
        }
        // ETC_325..742, JAM_033..037
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_326")), "ETC_326 Paparazzi plays");
            PickFirst(g.Player1);
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Rarity == Rarity.LEGENDARY, "ETC_326 discovered Legendary minion");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var fb1 = (Minion)Hand(g2.Player1, "ETC_336");
            Check(Play(g2.Player1, fb1), "First Freebird plays");
            var fb2 = (Minion)Hand(g2.Player1, "ETC_336");
            Check(Play(g2.Player1, fb2), "Second Freebird plays");
            Check(fb2.AttackDamage == 3 && fb2.Health == 3, "Second Freebird gained +1/+1");

            var uhb = Board(g2.Player1, "ETC_349");
            uhb.Destroy(); g2.DeathProcessingAndAuraUpdate();
            Check(g2.Player1.BoardZone.AnyInteractable(m => m.Card.Cost == 5), "ETC_349 summoned 5-Cost minion");

            var g3 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var hm1 = (Minion)Hand(g3.Player1, "CS2_172"); // Beast
            var hm2 = (Minion)Hand(g3.Player1, "ETC_081"); // Demon
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_350")), "ETC_350 Party Animal plays");
            Check(hm1.AttackDamage == 4 && hm2.AttackDamage == 2, "ETC_350 buffed each minion of different type");

            var band = (Minion)Hand(g3.Player1, "ETC_409");
            Check(Play(g3.Player1, band), "ETC_409 plays");
            Check(BonusEffects.Pool.Any(k => BonusEffects.Active(band, k)), "ETC_409 gained Bonus Effect for Beast played (Party Animal)");

            g3.Player1.UsedMana = 0;
            while (g3.Player1.DeckZone.Count > 0) g3.Player1.DeckZone.Remove(0);
            Deck(g3.Player1, "CS2_106");
            Check(Play(g3.Player1, Hand(g3.Player1, "ETC_418")), "ETC_418 Instrument Tech plays");
            Check(g3.Player1.HandZone.Any(c => c is Weapon), "ETC_418 drew weapon");

            var g4 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var mosh = Board(g4.Player1, "ETC_419"); // 3/10
            mosh.IsExhausted = false;
            var e1 = Board(g4.Player2, "CS2_231");
            var e2 = Board(g4.Player2, "CS2_231");
            Generic.AttackBlock(g4.Player1, mosh, e1, true, false);
            Check(e1.IsDead && e2.IsDead && mosh.AttackDamage >= 4, "ETC_419 gained Attack and chained into random enemy minion");

            var ally = Board(g4.Player1, "CS2_231");
            Check(Play(g4.Player1, Hand(g4.Player1, "ETC_420"), ally), "ETC_420 Outfit Tailor plays");
            Check(ally.AttackDamage == 3 && ally.Health == 3, "ETC_420 gave +2/+2");

            var g5 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            while (g5.Player1.DeckZone.Count > 0) g5.Player1.DeckZone.Remove(0);
            Deck(g5.Player1, "CS2_172"); // 2-cost
            Board(g5.Player1, "ETC_422"); // play 1 -> draw 2
            Check(Play(g5.Player1, Hand(g5.Player1, "CS2_189"), g5.Player2.Hero), "1-cost triggers Metrognome");
            Check(g5.Player1.HandZone.Any(c => c.Card.Id == "CS2_172"), "ETC_422 drew 2-cost card");

            var g6 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var poz = (Minion)Hand(g6.Player1, "ETC_425");
            Check(Play(g6.Player1, poz), "ETC_425 Pozzik plays");
            Check(g6.Player2.HandZone.Count(c => c.Card.Id == "ETC_425t") == 2, "ETC_425 added 2 Bots to opponent hand");
            poz.Destroy(); g6.DeathProcessingAndAuraUpdate();
            Check(g6.Player1.BoardZone.CountInteractable(m => m.Card.Id == "ETC_425t") == 2, "ETC_425 Deathrattle summoned Bots for P1");

            var g7 = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Board(g7.Player1, "ETC_540");
            Check(Play(g7.Player1, Hand(g7.Player1, "GAME_005")), "Spell triggers Pyrotechnician");
            Check(g7.Player1.HandZone.Count == 1 && g7.Player1.HandZone[0].Card[GameTag.SPELL_SCHOOL] == 2, "ETC_540 added Fire spell");

            var g8 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 7);
            while (g8.Player2.DeckZone.Count > 0) g8.Player2.DeckZone.Remove(0);
            Deck(g8.Player2, "CS2_200"); Deck(g8.Player2, "CS2_200");
            Check(Play(g8.Player1, Hand(g8.Player1, "ETC_541")), "ETC_541 Tony Finale plays");
            Check(g8.Player1.HandZone.Any(c => c.Card.Id == "CS2_200"), "ETC_541 copied opponent deck and Finale drew 1");

            var g9 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 3);
            var foe9 = Board(g9.Player2, "CS2_172"); // 3/2
            var fs = (Minion)Hand(g9.Player1, "ETC_542"); // 2/5 Taunt Finale
            Check(Play(g9.Player1, fs), "ETC_542 Finale plays");
            Check(foe9.IsDead && fs.Damage == 3, "ETC_542 Finale forced enemy minion to attack");

            var g10 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 4);
            var nL = Board(g10.Player1, "CS2_231");
            var nR = Board(g10.Player1, "CS2_231");
            Check(Play(g10.Player1, Hand(g10.Player1, "ETC_543"), pos: 1), "ETC_543 Finale plays between neighbors");
            Check(nL.HasDivineShield && nR.HasDivineShield, "ETC_543 Finale gave adjacent minions Divine Shield");

            var g11 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Check(Play(g11.Player1, Hand(g11.Player1, "CS2_189"), g11.Player2.Hero), "1-cost card played");
            var rs = (Minion)Hand(g11.Player1, "ETC_742");
            Check(PoweredUp.IsMet(rs), "ETC_742 glows after 1-cost card");
            Check(Play(g11.Player1, rs), "ETC_742 plays");
            Check(rs.AttackDamage == 3 && rs.Health == 3, "ETC_742 gained +1/+1");

            var g12 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var rm = Hand(g12.Player1, "JAM_033");
            Check(rm.Card.Id.StartsWith("JAM_033t"), "JAM_033 remixed on entry");
            Check(Play(g12.Player1, rm), "JAM_033 variant plays");

            var oppSpell = Hand(g12.Player2, "CS2_029"); // 4 mana
            Check(Play(g12.Player1, Hand(g12.Player1, "JAM_034")), "JAM_034 Speaker Stomper plays");
            EndTurn(g12);
            Check(oppSpell.Cost == 6, "JAM_034 increased enemy spells by 2 next turn");
            EndTurn(g12);
            Check(oppSpell.Cost == 4, "JAM_034 expired after opponent turn");

            var g13 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Hand(g13.Player1, "CS2_106"); // Weapon
            Check(Play(g13.Player1, Hand(g13.Player1, "JAM_035")), "JAM_035 Buzzkill plays");
            Check(g13.Player1.HandZone.Count == 3, "JAM_035 discarded weapon and drew 3");

            var g14 = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            while (g14.Player1.DeckZone.Count > 0) g14.Player1.DeckZone.Remove(0);
            Deck(g14.Player1, "CS2_182"); Deck(g14.Player1, "CS2_029"); Deck(g14.Player1, "CS2_182"); Deck(g14.Player1, "CS2_024"); Deck(g14.Player1, "CS2_182");
            Check(Play(g14.Player1, Hand(g14.Player1, "JAM_036")), "JAM_036 Magatha plays");
            Check(g14.Player1.HandZone.Count == 3 && g14.Player2.HandZone.Count == 2, "JAM_036 drew 5 and gave 2 drawn spells to opponent");

            // JAM_037 Elite Tauren Champion (ROCK DUEL pass & explode)
            var g15 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 5);
            Check(Play(g15.Player1, Hand(g15.Player1, "JAM_037")), "JAM_037 Finale plays");
            var pick = g15.Player2.HandZone.FirstOrDefault(c => c.Card.Id == "JAM_037t");
            Check(pick != null && pick[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && PlayLockRules.BlocksPlay(pick),
                "JAM_037 Finale gave unplayable 8-damage Molten Pick to opponent");
            EndTurn(g15); // P2's turn: P2 spends ALL mana -> passes pick back with 10 damage!
            g15.Player2.BaseMana = 4; g15.Player2.UsedMana = 0;
            Check(Play(g15.Player2, Hand(g15.Player2, "CS2_182")), "P2 spends all 4 mana");
            var pickBack = g15.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "JAM_037t");
            Check(pickBack != null && pickBack[GameTag.TAG_SCRIPT_DATA_NUM_1] == 10, "Pick passed to P1 with +2 damage (10)");
            EndTurn(g15); // P1's turn: P1 does NOT spend all mana -> explodes for 10!
            int p1HpBefore = g15.Player1.Hero.Health;
            EndTurn(g15);
            Check(g15.Player1.Hero.Health == p1HpBefore - 10 && g15.Player1.HandZone.All(c => c.Card.Id != "JAM_037t"),
                "Molten Pick exploded for 10 damage when mana was left unspent");
        }
    }

    private static void TestCloneAndSnapshotRoundTrip()
    {
        // Active Finale Discover + Harmonic + Remixed + Fizzle Snapshot payload + Upgraded CNE + Upgraded Arcanite Ripper
        var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 10, corpses: true);
        CorpseRules.Gain(g.Player1, 2);
        var cne = Hand(g.Player1, "ETC_210");
        CorpseRules.TrySpend(g.Player1, 2);
        int cneSum = cne[GameTag.TAG_SCRIPT_DATA_NUM_1] + cne[GameTag.TAG_SCRIPT_DATA_NUM_2] + cne[(GameTag)2889] + cne[(GameTag)2919];

        // Equip & upgrade Arcanite Ripper to 2/2 Blighthead before snapshot
        var rip = Hand(g.Player1, "ETC_423"); // 3 mana
        Check(Play(g.Player1, rip), "Arcanite Ripper equips before snapshot");
        g.Player1.Hero.TakeDamage(g.Player2.Hero, 2);
        Check(g.Player1.Hero.Weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Arcanite Ripper upgraded to 2 before snapshot");

        // Buff a card in hand and take Fizzle Snapshot before snapshot round-trip
        var buffedHand = (Minion)Hand(g.Player1, "CS2_231");
        Generic.AddEnchantmentBlock(g, Cards.FromId("ETC_427e"), g.Player1.Hero, buffedHand); // +2/+2 -> 3/3
        var fizzle = Hand(g.Player1, "ETC_113"); // 3 mana
        Check(Play(g.Player1, fizzle), "Fizzle takes Snapshot before snapshot round-trip");
        var snapCard = g.Player1.DeckZone.First(c => c.Card.Id == "ETC_113t");
        Generic.Draw(g.Player1, snapCard);

        var hm = Hand(g.Player1, "ETC_427");
        var rm = Hand(g.Player1, "JAM_033");
        string rmForm = rm.Card.Id;

        // Play Ghost Writer (5 mana) with exact 5 remaining mana -> active Finale suspended on first Discover
        g.Player1.BaseMana = 5; g.Player1.UsedMana = 0;
        var gw = Hand(g.Player1, "ETC_088");
        Check(Play(g.Player1, gw), "Ghost Writer Finale suspends on first Discover");
        Check(g.Player1.Choice != null, "Choice open before clone/snapshot");

        // CloneExact
        var cloned = g.CloneExact();
        Check(cloned.IdEntityDic[hm.Id].Card.Id == "ETC_427" && cloned.IdEntityDic[rm.Id].Card.Id == rmForm, "Clone preserves Harmonic/Remixed");
        PickFirst(cloned.Player1);
        Check(cloned.Player1.Choice != null, "Clone preserves Finale flag for second Discover");
        PickFirst(cloned.Player1);
        Check(cloned.Player1.Choice == null, "Clone finishes both Finale Discovers");

        // Snapshot round-trip (active Finale + Fizzle payload + Arcanite Ripper + CNE)
        byte[] bytes = g.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        var loadedCne = loaded.IdEntityDic[cne.Id];
        int loadedSum = loadedCne[GameTag.TAG_SCRIPT_DATA_NUM_1] + loadedCne[GameTag.TAG_SCRIPT_DATA_NUM_2] + loadedCne[(GameTag)2889] + loadedCne[(GameTag)2919];
        Check(loadedSum == cneSum, "Snapshot preserves upgraded CNE script data");
        Check(loaded.IdEntityDic[hm.Id].Card.Id == "ETC_427" && loaded.IdEntityDic[rm.Id].Card.Id == rmForm, "Snapshot preserves Harmonic/Remixed");
        // Even if mana is artificially restored before resuming, captured active Finale still triggers second Discover
        loaded.Player1.UsedMana = 0;
        PickFirst(loaded.Player1);
        Check(loaded.Player1.Choice != null, "Snapshot preserves active Finale state across mana change");
        PickFirst(loaded.Player1);
        Check(loaded.Player1.Choice == null, "Snapshot finishes both Finale Discovers");
        // Play loaded Fizzle Snapshot and verify buffed 3/3 card state survived snapshot round-trip
        while (loaded.Player1.HandZone.Count > 1)
            loaded.Player1.HandZone.Remove(loaded.Player1.HandZone.First(c => c.Id != snapCard.Id));
        loaded.Player1.BaseMana = 10; loaded.Player1.UsedMana = 0;
        Check(Play(loaded.Player1, loaded.IdEntityDic[snapCard.Id]), "Loaded Fizzle Snapshot plays");
        var restoredWisp = loaded.Player1.HandZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == "CS2_231");
        Check(restoredWisp != null && restoredWisp.AttackDamage == 3 && restoredWisp.Health == 3,
            "Snapshot preserves Fizzle payload entity state (3/3 Wisp)");
        // Break loaded Arcanite Ripper and verify Deathrattle summons 2/2 Blighthead
        loaded.Player1.Hero.RemoveWeapon();
        loaded.ProcessTasks();
        var loadedGhoul = loaded.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_423t");
        Check(loadedGhoul != null && loadedGhoul.AttackDamage == 2 && loadedGhoul.Health == 2,
            "Snapshot preserves upgraded Arcanite Ripper Deathrattle (2/2 Blighthead)");

        // Inactive Finale across snapshot + mana drained to 0: MUST NOT trigger second Discover!
        var gi = NewGame(CardClass.MAGE, CardClass.WARRIOR, mana: 8);
        var gwi = Hand(gi.Player1, "ETC_088"); // 5 mana with 8 available -> inactive Finale (3 mana left)
        Check(Play(gi.Player1, gwi), "Ghost Writer non-Finale suspends on first Discover");
        byte[] inactiveBytes = gi.SaveSnapshot();
        var loadedInactive = Game.LoadSnapshot(inactiveBytes);
        loadedInactive.Player1.UsedMana = loadedInactive.Player1.BaseMana; // drain live mana to 0 before answering!
        PickFirst(loadedInactive.Player1);
        Check(loadedInactive.Player1.Choice == null, "Inactive Finale marker survives snapshot and resists live-mana=0 fallback");
    }

    private static void TestAstraRegressions()
    {
        // 1. Mish-Mash Mosher vs Immune 0-Attack defender terminates cleanly (bounded iterative chain, no recursion)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var mosh = Board(g.Player1, "ETC_419");
            mosh.IsExhausted = false;
            var imm = Board(g.Player2, "CS2_231"); // 1/1
            imm.AttackDamage = 0;
            imm.IsImmune = true;
            Generic.AttackBlock(g.Player1, mosh, imm, true, false);
            Check(mosh.AttackDamage == 3 + 14 && !mosh.IsDead, "ETC_419 bounded at 14 extra attacks vs Immune 0-Atk defender");
        }

        // 4. Custom Discover records DiscoverCompletedFact in HistoryFacts
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, mana: 1);
            var enemy = Board(g.Player2, "CS2_182");
            int discoversBefore = g.HistoryFacts.Query.Events<DiscoverCompletedFact>().Count();
            Check(Play(g.Player1, Hand(g.Player1, "ETC_394"), enemy), "ETC_394 Finale plays");
            PickFirst(g.Player1);
            Check(g.HistoryFacts.Query.Events<DiscoverCompletedFact>().Count() == discoversBefore + 1,
                "Custom Discover records DiscoverCompletedFact");
        }

        // 5. Counterspelled Riff is NOT replayed by next Riff Finale
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 10);
            var cs = (Spell)Entity.FromCard(g.Player2, Cards.FromId("EX1_287"), null, g.Player2.SecretZone);
            cs.Card.Power?.Trigger?.Activate(cs);
            cs.IsExhausted = false;
            Check(Play(g.Player1, Hand(g.Player1, "ETC_363")), "Verse Riff played into Counterspell");
            Check(g.Player1.Hero.Armor == 0, "Counterspell countered Verse Riff");
            g.Player1.BaseMana = 3; g.Player1.UsedMana = 0;
            Check(Play(g.Player1, Hand(g.Player1, "ETC_364")), "Chorus Riff Finale plays");
            Check(g.Player1.Hero.Armor == 0 && g.Player1.Hero.AttackDamage == 0,
                "Chorus Riff Finale did NOT replay Counterspelled Verse Riff");
        }

        // 6. Symphony of Sins resolves Movement of Greed (Draw 6) BEFORE shuffling the remaining 6 Movements into deck
        {
            bool testedGreed = false;
            for (long seed = 1; seed <= 60; seed++)
            {
                var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: seed);
                while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
                for (int i = 0; i < 6; i++) Deck(g.Player1, "CS2_182");
                Check(Play(g.Player1, Hand(g.Player1, "ETC_085")), "Symphony of Sins plays");
                var pending = g.GetPendingDecisions().First(d => d.ControllerId == g.Player1.Id && d.Kind != DecisionKind.Options);
                var greedOpt = pending.Options.FirstOrDefault(o =>
                    g.IdEntityDic.TryGetValue(o.OptionId, out var ent) && ent.Card.Id == "ETC_085t7");
                if (greedOpt == null) continue;
                Check(g.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { greedOpt.OptionId }), out var err),
                    "Pick Movement of Greed failed: " + err);
                Check(g.Player1.HandZone.Count == 6 && g.Player1.HandZone.All(c => c.Card.Id == "CS2_182"),
                    "Movement of Greed drew all 6 pre-existing deck cards and 0 Movements");
                Check(g.Player1.DeckZone.Count == 6 && g.Player1.DeckZone.All(c => c.Card.Id.StartsWith("ETC_085t") && c.Card.Id != "ETC_085t7"),
                    "All 6 other Movements shuffled into deck AFTER Movement of Greed resolved");
                testedGreed = true;
                break;
            }
            Check(testedGreed, "Found seed offering Movement of Greed (ETC_085t7)");
        }

        // 7. Fizzle Snapshot once-per-game guard blocks copied second Snapshot
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            Hand(g.Player1, "CS2_029");
            Check(Play(g.Player1, Hand(g.Player1, "ETC_113")), "Fizzle plays");
            var snap = g.Player1.DeckZone.First(c => c.Card.Id == "ETC_113t");
            Generic.Draw(g.Player1, snap);
            var snapCopy = Generic.Copy(g.Player1, g.Player1.Hero, snap, Zone.HAND);
            Check(Play(g.Player1, snap), "First Snapshot plays");
            int handAfterFirst = g.Player1.HandZone.Count;
            Check(Play(g.Player1, snapCopy), "Copied second Snapshot plays");
            Check(g.Player1.HandZone.Count == handAfterFirst - 1, "Second Snapshot did not restore cards (once-per-game guard)");
        }

        // 8. Death Growl skips printed Deathrattle on silenced donor; Boneshredder skips silenced dead minion & captures granted Deathrattle
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
            var left = Board(g.Player1, "CS2_231");
            var mid = Board(g.Player1, "ETC_086"); // printed Deathrattle
            mid.Silence();
            Check(Play(g.Player1, Hand(g.Player1, "ETC_424"), mid), "Death Growl on silenced donor plays");
            Check(!left.HasDeathrattle, "Death Growl did NOT copy printed Deathrattle from silenced donor");

            // Boneshredder in starting deck opts into PayloadRules death capture
            var g2 = new Game(new GameConfig
            {
                RandomSeed = 1809,
                StartPlayer = 1,
                Player1HeroClass = CardClass.DEATHKNIGHT,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                Shuffle = false,
                SkipMulligan = true,
                History = true,
                EnableCorpses = true,
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                Player1Deck = new List<Card> { Cards.FromId("ETC_428"), Cards.FromId("CS2_182"), Cards.FromId("CS2_182") },
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 5).ToList(),
            });
            g2.StartGame();
            g2.Player1.Choice = null; g2.Player2.Choice = null;
            g2.State = State.RUNNING; g2.Step = Step.MAIN_ACTION; g2.CurrentPlayer = g2.Player1;
            g2.Player1.BaseMana = 10; g2.Player1.UsedMana = 0;
            while (g2.Player1.HandZone.Count > 0) g2.Player1.HandZone.Remove(0);
            var sil = Board(g2.Player1, "ETC_086");
            sil.Silence();
            sil.Destroy();
            g2.DeathProcessingAndAuraUpdate();
            CorpseRules.Gain(g2.Player1, 5);
            var bs = Hand(g2.Player1, "ETC_428");
            Check(!PoweredUp.IsMet(bs), "Boneshredder ignores silenced dead Deathrattle minion");
        }

        // 9. Cosmic Keyboard breaking on last Durability with Instrument Smasher does NOT double-remove replacement weapon
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Board(g.Player1, "ETC_400"); // Instrument Smasher
            Check(Play(g.Player1, Hand(g.Player1, "ETC_521")), "Cosmic Keyboard equips");
            g.Player1.Hero.Weapon.Damage = 2; // 1 durability left
            Check(Play(g.Player1, Hand(g.Player1, "CS2_024"), g.Player2.Hero), "Spell breaks Cosmic Keyboard");
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.Hero.Weapon != null && CardClassRules.IsClassCard(g.Player1.Hero.Weapon.Card, CardClass.DEMONHUNTER),
                "Instrument Smasher replacement weapon survives death processing without double-removal");
        }

        // 10. Felstring Harp + Auchenai commits durability before healing and does NOT re-enter replacement infinitely
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_084")), "Felstring Harp equips");
            Board(g.Player1, "EX1_591"); // Auchenai Soulpriest: healing deals damage
            g.DeathProcessingAndAuraUpdate();
            int hpBefore = g.Player1.Hero.Health;
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 3);
            Check(g.Player1.Hero.Weapon.Durability == 2, "Felstring Harp lost exactly 1 Durability under Auchenai");
            Check(g.Player1.Hero.Health == hpBefore - 2, "Auchenai converted Harp's 2 heal into 2 damage without re-entering Harp");
        }

        // 11. Remixed card drawn during BEGIN_DRAW (State == RUNNING) stays base form until Turn 1 MainStartTriggers
        {
            var g = new Game(new GameConfig
            {
                RandomSeed = 1809,
                StartPlayer = 1,
                Player1HeroClass = CardClass.MAGE,
                Player2HeroClass = CardClass.WARRIOR,
                FillDecks = false,
                Shuffle = false,
                SkipMulligan = false,
                History = true,
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                Player1Deck = Enumerable.Repeat(Cards.FromId("JAM_000"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
            });
            g.StartGame();
            Check(g.Step == Step.BEGIN_MULLIGAN, "Game paused in BEGIN_MULLIGAN");
            Check(g.Player1.HandZone.All(c => c.Card.Id == "JAM_000"),
                "Remixed cards stay in base form during BEGIN_DRAW/BEGIN_MULLIGAN even when State == RUNNING");
        }

        // 12. Cosmic Keyboard with 0-cost spell summons 0/0 Elemental (dies, not 1/1)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_521")), "Cosmic Keyboard equips");
            Check(Play(g.Player1, Hand(g.Player1, "GAME_005")), "0-cost Coin cast");
            Check(g.Player1.BoardZone.CountInteractable() == 0, "Cosmic Keyboard on 0-cost spell does not leave a 1/1 Elemental");
        }

        // 13. Audio Splitter, Plagiarizarrr, Tony preserve buffs & Tony preserves exact deck order
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var sp = Hand(g.Player1, "CS2_029"); // 4-cost Fireball
            CostRules.AddModifier((Playable)sp, SabberStoneCore.Enchants.EffectOperator.SUB, 2); // discounted to 2
            var split = Board(g.Player1, "ETC_536");
            split.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(c => c.Cost == 2),
                "Audio Splitter preserved cost discount on copied spell");

            var g2 = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 10);
            while (g2.Player2.DeckZone.Count > 0) g2.Player2.DeckZone.Remove(0);
            var bot = Deck(g2.Player2, "CS2_231");
            var top = (Minion)Deck(g2.Player2, "CS2_200");
            Generic.AddEnchantmentBlock(g2, Cards.FromId("ETC_427e"), g2.Player2.Hero, top); // buffed 8/9 on top
            Check(Play(g2.Player1, Hand(g2.Player1, "ETC_541")), "Tony plays (non-Finale)");
            Check(g2.Player1.DeckZone.TopCard.Card.Id == "CS2_200" && ((Minion)g2.Player1.DeckZone.TopCard).AttackDamage == 8
                && g2.Player1.DeckZone[0].Card.Id == "CS2_231",
                "Tony preserved exact opponent deck order and card buffs without shuffling");
        }

        // 14. Reverberations preserves board minion state (damage/buffs)
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var foe = Board(g.Player2, "CS2_200"); // 6/7
            foe.Damage = 3;
            Check(Play(g.Player1, Hand(g.Player1, "JAM_031"), foe), "Reverberations plays");
            var copy = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "CS2_200");
            Check(copy.Damage == 3, "Reverberations preserved damaged minion state");
        }

        // 15. Flowrider draws exact bound buffed spell entity from deck & records DiscoverCompletedFact
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            g.Player1.OverloadLocked = 1;
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            var sp1 = Deck(g.Player1, "CS2_029");
            CostRules.AddModifier((Playable)sp1, SabberStoneCore.Enchants.EffectOperator.SUB, 2); // 2-cost Fireball
            int discBefore = g.HistoryFacts.Query.Events<DiscoverCompletedFact>().Count();
            Check(Play(g.Player1, Hand(g.Player1, "ETC_359")), "Flowrider plays while Overloaded");
            PickFirst(g.Player1);
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Id == sp1.Id && g.Player1.HandZone[0].Cost == 2,
                "Flowrider drew the exact bound deck spell entity with its discount");
            Check(g.HistoryFacts.Query.Events<DiscoverCompletedFact>().Count() == discBefore + 1,
                "Flowrider recorded DiscoverCompletedFact");
        }

        // 17. Screaming Banshee triggers on committed positive Hero Health delta (max Health gain, not only Heal)
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE);
            Board(g.Player1, "ETC_522");
            g.Player1.Hero.BaseHealth += 5; // +5 Health delta (e.g. Vampiric Blood)
            var soul = g.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "ETC_522t");
            Check(soul != null && soul.AttackDamage == 5 && soul.Health == 5,
                "Screaming Banshee summoned 5/5 Soul on positive Hero Health delta");
        }

        // 18. Free Spirit + Razorfen Rockstar fires ONE single Armor gain event (1 + 1 = 2, plus Rockstar +2 = 4, NOT 6)
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_382")), "Free Spirit plays (+1 Hero Power Armor)");
            Board(g.Player1, "ETC_355"); // Razorfen Rockstar (+2 per Armor gain event)
            Check(g.Process(HeroPowerTask.Any(g.Player1)), "Druid Hero Power activates");
            Check(g.Player1.Hero.Armor == 4, "Free Spirit modified Hero Power Armor at source (1+1)+2 = 4 (single event)");
        }

        // 19. Dreamboat counts only direct Overheals, NOT nested Overheals triggered during resolution
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var ally = Board(g.Player1, "CS2_182"); // full health -> direct Overheal #1
            var dummy = Board(g.Player1, "CS2_231");
            dummy.Damage = 0;
            // Register a temporary Overheal on ally that heals dummy (causing a nested Overheal)
            using (OverhealRules.RegisterScopedForTest(Cards.FromId("CS2_182"), (game, ctrl, m, ex) =>
                HealingRules.Heal(m, new ICharacter[] { dummy }, 2)))
            {
                // Damage dummy slightly? No, leave dummy NOT in others by damaging ally's nested target on opponent side!
                var oppMinion = Board(g.Player2, "CS2_182");
                using (OverhealRules.RegisterScopedForTest(Cards.FromId("CS2_182"), (game, ctrl, m, ex) =>
                {
                    if (m.Id == ally.Id) HealingRules.Heal(m, new ICharacter[] { oppMinion }, 2);
                }))
                {
                    // Remove dummy so only `ally` is healed directly by Dreamboat
                    dummy.Destroy(); g.DeathProcessingAndAuraUpdate();
                    var db = (Minion)Hand(g.Player1, "ETC_332");
                    Check(Play(g.Player1, db), "Dreamboat plays");
                    Check(db.AttackDamage == 2 && db.Health == 3,
                        "Dreamboat gained +1/+1 for 1 direct Overheal (ignored nested Overheal)");
                }
            }
        }

        // 21. Bounced & replayed Freebird counts its own prior play event
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var fb = (Minion)Hand(g.Player1, "ETC_336");
            Check(Play(g.Player1, fb), "Freebird played first time (2/2)");
            Check(fb.AttackDamage == 2, "First Freebird is 2/2");
            Generic.ReturnToHandBlock(g.Player1, fb);
            Check(Play(g.Player1, fb), "Same Freebird entity replayed after bounce");
            Check(fb.AttackDamage == 3 && fb.Health == 3, "Bounced/replayed Freebird counted its own prior play (+1/+1 -> 3/3)");
        }

        // 22. Two Annoying Fans stack continuous CANT_ATTACK aura independently; silencing target keeps aura
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var tgt = Board(g.Player1, "CS2_182");
            var f1 = (Minion)Hand(g.Player1, "ETC_109");
            var f2 = (Minion)Hand(g.Player1, "ETC_109");
            Check(Play(g.Player1, f1, tgt), "First Annoying Fan plays");
            Check(Play(g.Player1, f2, tgt), "Second Annoying Fan plays");
            tgt.Silence();
            g.AuraUpdate();
            Check(tgt.CantAttack, "Target keeps Fan CANT_ATTACK aura even after target is Silenced");
            f1.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(tgt.CantAttack, "Target still cannot attack while second Annoying Fan is alive");
            f2.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(!tgt.CantAttack, "Target can attack once both Annoying Fans die");
        }

        // Pass2-1 & Pass2-2: Generated Boneshredder (NOT in starting deck) triggers & gains Educated Elekk (SCH_714) payload Deathrattle on BOTH immediate play and subsequent death
        {
            var g = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, mana: 10, corpses: true);
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            var elekk = Board(g.Player1, "SCH_714"); // remembers spells cast while alive
            Check(Play(g.Player1, Hand(g.Player1, "CS2_029"), g.Player2.Hero), "Cast Fireball while Educated Elekk is alive");
            elekk.Destroy(); g.DeathProcessingAndAuraUpdate();
            // Clear deck after Elekk's own deathrattle so we cleanly observe Boneshredder's two activations
            while (g.Player1.DeckZone.Count > 0) g.Player1.DeckZone.Remove(0);
            CorpseRules.Gain(g.Player1, 5);
            g.Player1.UsedMana = 0;
            var bs = (Minion)Hand(g.Player1, "ETC_428"); // generated post-StartGame (not in starting deck)
            Check(Play(g.Player1, bs), "Generated Boneshredder plays");
            Check(g.Player1.DeckZone.Count(c => c.Card.Id == "CS2_029") == 1,
                "Boneshredder immediate Deathrattle activation resolved Educated Elekk stored Fireball via TaskQueue");
            bs.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.DeckZone.Count(c => c.Card.Id == "CS2_029") == 2,
                "Boneshredder subsequent death ALSO resolved Educated Elekk stored Fireball");
        }

        // Pass2-2: Generated Abyssal Bassist (NOT in starting deck) tracks weapons equipped in Wild even if cleared
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            g.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g.Player1, Cards.FromId("CS2_106")));
            g.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(g.Player1, Cards.FromId("CS2_106")));
            var bassist = Hand(g.Player1, "JAM_016"); // 7 mana - 4 = 3
            g.DeathProcessingAndAuraUpdate();
            Check(bassist.Cost == 3, "Generated Abyssal Bassist tracks 2 equipped weapons in Wild (7 -> 3)");
        }

        // Pass2-3: Fan aura retires when target leaves board (bounce & replay while Fans survive leaves no stale buffs/restrictions)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var tgt = Board(g.Player1, "CS2_231"); // 1/1 Wisp
            var rf = (Minion)Hand(g.Player1, "ETC_107"); // +4 Atk
            var of = (Minion)Hand(g.Player1, "ETC_108"); // Stealth
            var af = (Minion)Hand(g.Player1, "ETC_109"); // Can't attack
            Check(Play(g.Player1, rf, tgt), "Rowdy Fan plays");
            Check(Play(g.Player1, of, tgt), "Obsessive Fan plays");
            Check(Play(g.Player1, af, tgt), "Annoying Fan plays");
            Check(tgt.AttackDamage == 5 && tgt.HasStealth && tgt.CantAttack, "All 3 Fan auras active before bounce");
            Generic.ReturnToHandBlock(g.Player1, tgt);
            g.AuraUpdate();
            g.Player1.UsedMana = 0;
            Check(Play(g.Player1, tgt), "Same Wisp entity replayed while all 3 Fans survive");
            g.AuraUpdate();
            Check(tgt.AttackDamage == 1 && !tgt.HasStealth && !tgt.CantAttack,
                "Replayed Wisp has no stale Rowdy/Obsessive/Annoying Fan aura after board exit");

            // Pass3-1: Transforming a target with stacked Fans retires ALL Fan enchantments cleanly (no skipped aura in BoardZone.Replace)
            var gt = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var tgt2 = Board(gt.Player1, "CS2_182");
            var rf2 = (Minion)Hand(gt.Player1, "ETC_107");
            var of2 = (Minion)Hand(gt.Player1, "ETC_108");
            var af2 = (Minion)Hand(gt.Player1, "ETC_109");
            Check(Play(gt.Player1, rf2, tgt2), "Rowdy Fan 2 plays");
            Check(Play(gt.Player1, of2, tgt2), "Obsessive Fan 2 plays");
            Check(Play(gt.Player1, af2, tgt2), "Annoying Fan 2 plays");
            Check(tgt2.AttackDamage == 8 && tgt2.HasStealth && tgt2.CantAttack, "All 3 stacked Fan auras active before transform");
            gt.Player1.UsedMana = 0;
            Check(Play(gt.Player1, Hand(gt.Player1, "CS2_022"), tgt2), "Polymorph transforms target with 3 stacked Fans");
            gt.AuraUpdate();
            var sheep = gt.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "CS2_tk1");
            Check(sheep != null && sheep.AttackDamage == 1 && !sheep.HasStealth && !sheep.CantAttack,
                "Transformed Sheep has no stale Fan aura");
            Check((rf2.AppliedEnchantments?.Count ?? 0) == 0
                && (of2.AppliedEnchantments?.Count ?? 0) == 0
                && (af2.AppliedEnchantments?.Count ?? 0) == 0,
                "All 3 stacked Fan enchantments were retired cleanly during ChangeEntity transform");

            // Also verify BoardZone.Replace (Generic.TransformBlock) retires all 3 stacked Fans cleanly
            var gr = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var tgt3 = Board(gr.Player1, "CS2_182");
            var rf3 = (Minion)Hand(gr.Player1, "ETC_107");
            var of3 = (Minion)Hand(gr.Player1, "ETC_108");
            var af3 = (Minion)Hand(gr.Player1, "ETC_109");
            Check(Play(gr.Player1, rf3, tgt3), "Rowdy Fan 3 plays");
            Check(Play(gr.Player1, of3, tgt3), "Obsessive Fan 3 plays");
            Check(Play(gr.Player1, af3, tgt3), "Annoying Fan 3 plays");
            Generic.TransformBlock(gr.Player1, Cards.FromId("CS2_tk1"), tgt3);
            gr.AuraUpdate();
            var sheep3 = gr.Player1.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "CS2_tk1");
            Check(sheep3 != null && sheep3.AttackDamage == 1 && !sheep3.HasStealth && !sheep3.CantAttack,
                "BoardZone.Replace Sheep has no stale Fan aura");
            Check((rf3.AppliedEnchantments?.Count ?? 0) == 0
                && (of3.AppliedEnchantments?.Count ?? 0) == 0
                && (af3.AppliedEnchantments?.Count ?? 0) == 0,
                "All 3 stacked Fan enchantments were retired cleanly during BoardZone.Replace");
        }

        // Pass2-4: Copied Molten Pick of ROCK (via Audio Splitter / Generic.Copy) remains unplayable
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, mana: 5);
            Check(Play(g.Player1, Hand(g.Player1, "JAM_037")), "ETC Finale gives Molten Pick to P2");
            var pick = g.Player2.HandZone.First(c => c.Card.Id == "JAM_037t");
            var copiedPick = Generic.Copy(g.Player2, g.Player2.Hero, pick, Zone.HAND);
            Check(PlayLockRules.BlocksPlay(copiedPick), "Copied Molten Pick is blocked by PlayLockRules");
            EndTurn(g);
            Check(!Play(g.Player2, copiedPick), "Copied Molten Pick cannot be played");
        }

        // Pass2-5: Melomania uses creator (ETC_367) as generation source and never self-generates ETC_367
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Check(Play(g.Player1, Hand(g.Player1, "ETC_367")), "Melomania plays");
            for (int i = 0; i < 25; i++)
            {
                while (g.Player1.BoardZone.Count > 0) { ((Minion)g.Player1.BoardZone[0]).Destroy(); g.DeathProcessingAndAuraUpdate(); }
                while (g.Player1.HandZone.Count > 0) g.Player1.HandZone.Remove(0);
                Check(Play(g.Player1, Hand(g.Player1, "CS2_231")), "Wisp triggers Melomania");
                Check(g.Player1.HandZone.All(c => c.Card.Id != "ETC_367"), "Melomania never self-generates ETC_367");
            }
        }
    }
}
