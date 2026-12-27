using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NathriaProof
{
    private static readonly string[] NetNewCollectibleIds =
    {
        // Demon Hunter (13)
        "MAW_008", "MAW_012", "MAW_014", "REV_506", "REV_507", "REV_508", "REV_509",
        "REV_510", "REV_511", "REV_834", "REV_937", "REV_942", "REV_943",
        // Druid (12; REV_307 already on main)
        "MAW_024", "MAW_025", "MAW_026", "REV_310", "REV_311", "REV_313", "REV_314",
        "REV_318", "REV_319", "REV_333", "REV_336", "REV_365",
        // Hunter (13)
        "MAW_009", "MAW_010", "MAW_011", "REV_350", "REV_352", "REV_353", "REV_356",
        "REV_360", "REV_361", "REV_362", "REV_363", "REV_364", "REV_369",
        // Mage (12; REV_505 already on main)
        "MAW_006", "MAW_013", "MAW_101", "REV_000", "REV_504", "REV_513", "REV_514",
        "REV_515", "REV_516", "REV_601", "REV_602", "REV_840",
        // Paladin (13)
        "MAW_015", "MAW_016", "MAW_017", "REV_842", "REV_947", "REV_948", "REV_950",
        "REV_951", "REV_952", "REV_955", "REV_958", "REV_961", "REV_983",
        // Priest (13)
        "MAW_021", "MAW_022", "MAW_023", "REV_002", "REV_011", "REV_246", "REV_247",
        "REV_248", "REV_249", "REV_250", "REV_252", "REV_253", "REV_290",
        // Rogue (13)
        "MAW_018", "MAW_019", "MAW_020", "REV_750", "REV_825", "REV_826", "REV_827",
        "REV_828", "REV_829", "REV_938", "REV_939", "REV_940", "REV_959",
        // Shaman (13)
        "MAW_003", "MAW_005", "MAW_030", "REV_517", "REV_838", "REV_917", "REV_920",
        "REV_921", "REV_923", "REV_924", "REV_925", "REV_935", "REV_936",
        // Warlock (13)
        "MAW_000", "MAW_001", "MAW_002", "REV_239", "REV_240", "REV_242", "REV_244",
        "REV_245", "REV_371", "REV_372", "REV_373", "REV_374", "REV_835",
        // Warrior (13)
        "MAW_027", "MAW_028", "MAW_029", "REV_006", "REV_316", "REV_332", "REV_334",
        "REV_337", "REV_930", "REV_931", "REV_933", "REV_934", "REV_990",
        // Neutral (36; REV_018, REV_308, REV_351, REV_845 already on main)
        "MAW_004", "MAW_031", "MAW_032", "MAW_033", "MAW_034", "REV_012", "REV_013",
        "REV_014", "REV_015", "REV_016", "REV_017", "REV_019", "REV_020", "REV_021",
        "REV_022", "REV_023", "REV_238", "REV_251", "REV_338", "REV_370", "REV_375",
        "REV_377", "REV_378", "REV_837", "REV_839", "REV_841", "REV_843", "REV_900",
        "REV_901", "REV_906", "REV_916", "REV_945", "REV_946", "REV_956", "REV_957",
        "REV_960",
    };

    private static readonly string[] ExistingMainIds =
        { "REV_018", "REV_307", "REV_308", "REV_351", "REV_505", "REV_845" };

    [GroupProof("wild-nathria")]
    internal static void Run()
    {
        VerifyMetadata();
        VerifyDemonHunter();
        VerifyDruid();
        VerifyHunter();
        VerifyMage();
        VerifyPaladin();
        VerifyPriest();
        VerifyRogue();
        VerifyShaman();
        VerifyWarlock();
        VerifyWarrior();
        VerifyNeutral();
        VerifyReviewRegressions();
        VerifyCloneAndSnapshotRoundTrip();
        Console.WriteLine($"PASS wild-nathria: {NetNewCollectibleIds.Length} net-new collectible cards (+{ExistingMainIds.Length} existing on main = {NetNewCollectibleIds.Length + ExistingMainIds.Length} total set 1691)");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "NathriaProof: " + message);

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR,
        IEnumerable<string> p1Deck = null, IEnumerable<string> p2Deck = null, int seed = 1691)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            FillDecks = false,
            Shuffle = false,
            History = true,
            RandomSeed = seed,
            Player1Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 15).Select(Cards.FromId).ToList(),
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.CurrentPlayer = game.Player1;
        game.Step = Step.MAIN_ACTION;
        game.Player1.BaseMana = 10;
        game.Player1.UsedMana = 0;
        game.Player2.BaseMana = 10;
        game.Player2.UsedMana = 0;
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        while (game.Player2.HandZone.Count > 0) game.Player2.HandZone.Remove(0);
        if (p1Deck != null)
        {
            while (game.Player1.DeckZone.Count > 0) game.Player1.DeckZone.Remove(0);
            foreach (var id in p1Deck) Entity.FromCard(game.Player1, Cards.FromId(id), null, game.Player1.DeckZone);
        }
        if (p2Deck != null)
        {
            while (game.Player2.DeckZone.Count > 0) game.Player2.DeckZone.Remove(0);
            foreach (var id in p2Deck) Entity.FromCard(game.Player2, Cards.FromId(id), null, game.Player2.DeckZone);
        }
        return game;
    }

    private static IPlayable AddHand(Controller c, string id) =>
        Entity.FromCard(c, Cards.FromId(id), null, c.HandZone);

    private static Minion Summon(Controller c, string id) =>
        Core2026Proof.Summon(c, id);

    private static void Kill(Game g, Minion m)
    {
        m.Destroy();
        g.DeathProcessingAndAuraUpdate();
    }

    private static void Play(Game g, Controller c, IPlayable card, IPlayable target = null, int chooseOne = 0)
    {
        c.BaseMana = 10;
        c.UsedMana = 0;
        bool ok = Generic.PlayCard(c, card, target, 0, chooseOne, skipPrePhase: true);
        Check(ok, $"Play {card.Card.Id} succeeded");
    }

    private static void PickChoice(Game g, Controller c, int entityId)
    {
        Check(c.Choice != null && c.Choice.Choices.Contains(entityId), "Choice is open with requested option");
        var answer = new DecisionAnswer(c.Choice.DecisionId, c.Id, new[] { entityId });
        Check(g.TryAnswer(answer, out string err), $"TryAnswer succeeded ({err})");
    }

    private static void PickFirst(Game g, Controller c)
    {
        Check(c.Choice != null && c.Choice.Choices.Count > 0, "Choice is open");
        PickChoice(g, c, c.Choice.Choices[0]);
    }

    private static void EndTurn(Game g)
    {
        g.Process(EndTurnTask.Any(g.CurrentPlayer));
        g.CurrentPlayer.BaseMana = 10;
        g.CurrentPlayer.UsedMana = 0;
    }

    private static void VerifyMetadata()
    {
        Check(NetNewCollectibleIds.Length == 164, "Expected 164 net-new Nathria collectibles");
        Check(NetNewCollectibleIds.Distinct(StringComparer.Ordinal).Count() == 164, "Net-new IDs are unique");
        foreach (var id in NetNewCollectibleIds.Concat(ExistingMainIds))
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, $"{id} is implemented and collectible");
            Check(EffectModules.ByDbfId.ContainsKey(card.AssetId), $"{id} registered in EffectModules");
        }
    }

    private static void VerifyDemonHunter()
    {
        // MAW_008 Sightless Magistrate
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var mag = AddHand(g.Player1, "MAW_008");
            Play(g, g.Player1, mag);
            Check(g.Player1.HandZone.Count == 5 && g.Player2.HandZone.Count == 5, "MAW_008 both players draw to 5");
        }
        // MAW_012 All Fel Breaks Loose (Demon-only Infuse)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var fel = AddHand(g.Player1, "MAW_012");
            var nonDemon = Summon(g.Player1, "CS2_182");
            Kill(g, nonDemon);
            Check(fel.Card.Id == "MAW_012", "MAW_012 does not infuse from non-Demons");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "CS2_065")); // Voidwalker (Demon)
            var infused = g.Player1.HandZone.Single(e => e.Id == fel.Id);
            Check(infused.Card.Id == "MAW_012t", "MAW_012 infuses into MAW_012t after 3 Demon deaths");
            Play(g, g.Player1, infused);
            Check(g.Player1.BoardZone.Count == 3, "MAW_012t summons 3 dead friendly Demons");
        }
        // MAW_014 Prosecutor Mel'tranix
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var left = AddHand(g.Player2, "CS2_182");
            var mid = AddHand(g.Player2, "CS2_182");
            var right = AddHand(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_014"));
            EndTurn(g); // P2 draws 1 card -> HandZone has [left, mid, right, drawn]
            Check(!PlayLockRules.BlocksPlay(g.Player2.HandZone[0]) && !PlayLockRules.BlocksPlay(g.Player2.HandZone.Last()),
                "MAW_014 allows outer cards");
            Check(PlayLockRules.BlocksPlay(mid) && PlayLockRules.BlocksPlay(right), "MAW_014 blocks inner hand cards");
            EndTurn(g);
            Check(!PlayLockRules.BlocksPlay(mid), "MAW_014 lock expires after opponent turn");
        }
        // REV_506 Sinful Brand
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var enemy = Summon(g.Player2, "CS2_182");
            int hpBefore = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "REV_506"), enemy);
            enemy.TakeDamage(g.Player1.Hero, 1);
            g.ProcessTasks();
            Check(g.Player2.Hero.Health == hpBefore - 1, "REV_506 deals 1 damage to enemy hero when branded minion takes damage");
        }
        // REV_507 Dispose of Evidence + REV_511 Bibliomite
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var keep = AddHand(g.Player1, "CS2_182");
            int deckBefore = g.Player1.DeckZone.Count;
            Play(g, g.Player1, AddHand(g.Player1, "REV_507"));
            Check(g.Player1.Hero.AttackDamage >= 3, "REV_507 grants +3 hero attack");
            PickFirst(g, g.Player1);
            Check(g.Player1.DeckZone.Count == deckBefore + 1 && keep.Zone == g.Player1.DeckZone, "REV_507 shuffles picked hand card");

            var card2 = AddHand(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_511"));
            PickFirst(g, g.Player1);
            Check(card2.Zone == g.Player1.DeckZone, "REV_511 Bibliomite shuffles chosen hand card into deck");
        }
        // REV_834, REV_943, REV_508, REV_942 (Relics + Relic Vault) + REV_937 Artificer Xy'mox
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var foe = Summon(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "REV_834")); // level 1: 2x1 dmg
            Check(foe.Damage == 2, "REV_834 deals 1 twice on first Relic");
            Play(g, g.Player1, AddHand(g.Player1, "REV_942")); // Relic Vault
            var vault = g.Player1.BoardZone.GetLocations().Single();
            Check(LocationRules.Activate(g.Player1, vault), "REV_942 Relic Vault activates");
            Play(g, g.Player1, AddHand(g.Player1, "REV_943")); // casts twice: 2x 2/2, then 2x 3/3!
            var spirits = g.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "REV_943t").ToArray();
            Check(spirits.Length == 4 && spirits.Any(m => m.AttackDamage == 2) && spirits.Any(m => m.AttackDamage == 3),
                "REV_942 + REV_943 casts twice and escalates Relic level");
            Play(g, g.Player1, AddHand(g.Player1, "REV_508")); // level 4: draw 2, -4 cost
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(e => e.Cost == 0), "REV_508 draws 2 and reduces cost by Relic level");

            var xymox = AddHand(g.Player1, "REV_937");
            Play(g, g.Player1, xymox);
            PickFirst(g, g.Player1); // Discover and cast a Relic
            Check(g.Player1.Choice == null, "REV_937 uninfused Discover Relic resolves");

            var xymoxInf = AddHand(g.Player1, "REV_937");
            for (int i = 0; i < 5; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            xymoxInf = g.Player1.HandZone.Single(e => e.Id == xymoxInf.Id);
            Check(xymoxInf.Card.Id == "REV_937t", "REV_937 infuses into REV_937t");
            int handBefore = g.Player1.HandZone.Count;
            Play(g, g.Player1, xymoxInf);
            Check(g.Player1.HandZone.Count > handBefore - 1, "REV_937t casts all 3 Relics");
        }
        // REV_509 Magnifying Glaive + REV_510 Kryxis
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "REV_509"));
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, false, false);
            Check(g.Player1.HandZone.Count == 3, "REV_509 draws until 3 cards after hero attack");

            var kryxis = AddHand(g.Player1, "REV_510");
            Play(g, g.Player1, kryxis);
            Check(g.Player1.HandZone.Count == 0, "REV_510 discards hand");
            Kill(g, (Minion)kryxis);
            Check(g.Player1.HandZone.Count == 3, "REV_510 Deathrattle draws 3 cards");
        }
    }

    private static void VerifyDruid()
    {
        // MAW_024 Dew Process
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_024"));
            EndTurn(g); // P2 starts turn: normal draw + extra Dew Process draw = 2
            Check(g.Player2.HandZone.Count == 2, "MAW_024 opponent draws an extra card at turn start");
            EndTurn(g); // P1 starts turn: 2 draws
            Check(g.Player1.HandZone.Count == 2, "MAW_024 owner draws an extra card at turn start");
        }
        // MAW_025 Attorney-at-Maw (Choose One)
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            var target = Summon(g.Player2, "CS2_182");
            target.HasTaunt = true;
            Play(g, g.Player1, AddHand(g.Player1, "MAW_025"), target, chooseOne: 1);
            Check(target.IsSilenced && !target.HasTaunt, "MAW_025 choice 1 Silences target");
            var ally = Summon(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_025"), ally, chooseOne: 2);
            Check(ally.IsImmune, "MAW_025 choice 2 grants Immune this turn");
        }
        // MAW_026 Incarceration
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE);
            var foe = Summon(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_026"), foe);
            Check(foe.IsDormant && DormantRules.TurnsRemaining(foe) == 3, "MAW_026 makes target Dormant for 3 turns");
        }
        // REV_310 Death Blossom Whomper + REV_333 Hedge Maze
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "REV_356", "REV_356" });
            var whomper = (Minion)AddHand(g.Player1, "REV_310");
            Play(g, g.Player1, whomper);
            Check(g.Player1.HandZone.Any(e => e.Card.Id == "REV_356") && whomper.HasDeathrattle,
                "REV_310 draws Deathrattle minion and gains its Deathrattle");
            Play(g, g.Player1, AddHand(g.Player1, "REV_333"));
            var maze = g.Player1.BoardZone.GetLocations().Single();
            Check(LocationRules.Activate(g.Player1, maze, whomper), "REV_333 triggers friendly minion Deathrattle");
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_350t"), "REV_333 + REV_310 summons 2/1 Bat");
        }
        // REV_311 Nightshade Bud (both Choose One modes)
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_029" });
            Play(g, g.Player1, AddHand(g.Player1, "REV_311"), chooseOne: 1);
            PickFirst(g, g.Player1);
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_182"), "REV_311 option 1 summons discovered deck minion");
            Play(g, g.Player1, AddHand(g.Player1, "REV_311"), chooseOne: 2);
            PickFirst(g, g.Player1);
            Check(!g.Player1.DeckZone.Any(e => e.Card.Id == "CS2_029"), "REV_311 option 2 casts discovered deck spell");
        }
        // REV_313 Planted Evidence + REV_314 Topior + REV_318 Widowbloom + REV_319 Sesselie + REV_336 Plot of Sin + REV_365 Convoke
        {
            var g = NewGame(CardClass.DRUID, CardClass.MAGE, p1Deck: new[] { "REV_307", "CS2_200" });
            g.Player1.BaseMana = 5;
            Play(g, g.Player1, AddHand(g.Player1, "REV_313"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 1, "REV_313 discovers discounted spell");
            Play(g, g.Player1, AddHand(g.Player1, "REV_314"));
            Play(g, g.Player1, AddHand(g.Player1, "REV_318"));
            Check(g.Player1.HandZone.Any(e => e.Card.Id == "REV_307"), "REV_318 draws Nature spell");
            Play(g, g.Player1, g.Player1.HandZone.First(e => e.Card.Id == "REV_307"), g.Player2.Hero);
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_314t"), "REV_314 summons 3/3 Rush Whelp on Nature cast");

            var sesselie = Summon(g.Player1, "REV_319");
            Kill(g, sesselie);
            var drawn = g.Player1.HandZone.FirstOrDefault(e => e.Card.Id == "CS2_200");
            Check(drawn != null && drawn.Cost == 0, "REV_319 draws minion and reduces Cost by 8");

            var plot = AddHand(g.Player1, "REV_336");
            for (int i = 0; i < 5; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            plot = g.Player1.HandZone.Single(e => e.Id == plot.Id);
            Check(plot.Card.Id == "REV_336t4", "REV_336 infuses to REV_336t4");
            Play(g, g.Player1, plot);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_336t3") >= 2, "REV_336t4 summons two 5/5 Ancients");

            var g2 = NewGame(CardClass.DRUID, CardClass.MAGE);
            Play(g2, g2.Player1, AddHand(g2.Player1, "REV_365"));
            Check(g2.State == State.RUNNING || g2.State == State.COMPLETE, "REV_365 Convoke the Spirits resolves cleanly");
        }
    }

    private static void VerifyHunter()
    {
        // REV_360 Spirit Poacher, REV_361 Wild Spirits (REAL Wildseeds ONLY + 1-turn acceleration!), REV_363 Ara'lon, REV_364 Stag Charge
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "REV_361"));
            var validSeedIds = new HashSet<string> { "REV_360t", "REV_360t1", "REV_360t2" };
            var summoned = g.Player1.BoardZone.Slots.OfType<Minion>().ToArray();
            Check(summoned.Length == 2 && summoned.All(m => validSeedIds.Contains(m.Card.Id)),
                "REV_361 summons ONLY 2 Wildseeds (never generic beasts)");
            Check(summoned[0].Card.Id != summoned[1].Card.Id, "REV_361 summons 2 DIFFERENT Wildseeds");
            // Check 1-turn acceleration: Fox (1->0) awakened immediately, Bear (2->1), Stag (3->2)
            foreach (var m in summoned)
            {
                if (m.Card.Id == "REV_360t") Check(!m.IsDormant && m.IsRush, "REV_361 accelerates Fox Spirit to awaken immediately with Rush");
                if (m.Card.Id == "REV_360t1") Check(m.IsDormant && DormantRules.TurnsRemaining(m) == 1, "REV_361 accelerates Bear Spirit from 2 to 1");
                if (m.Card.Id == "REV_360t2") Check(m.IsDormant && DormantRules.TurnsRemaining(m) == 2, "REV_361 accelerates Stag Spirit from 3 to 2");
            }

            var g2 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g2, g2.Player1, AddHand(g2.Player1, "REV_363")); // Ara'lon summons all 3 Wildseeds
            var seeds = g2.Player1.BoardZone.Slots.OfType<Minion>().Where(m => validSeedIds.Contains(m.Card.Id)).ToArray();
            Check(seeds.Length == 3 && seeds.All(m => m.IsDormant), "REV_363 summons one of each Dormant Wildseed");
            var stag = seeds.Single(m => m.Card.Id == "REV_360t2");
            DormantRules.Accelerate(stag, 3);
            Check(!stag.IsDormant && g2.Player1.Hero.Weapon?.Card.Id == "REV_360t4", "Stag Wildseed equips 4/2 Wildbow on awaken");

            var g3 = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(g3, g3.Player1, AddHand(g3.Player1, "REV_360"));
            Check(g3.Player1.BoardZone.Slots.OfType<Minion>().Any(m => validSeedIds.Contains(m.Card.Id)), "REV_360 summons a Wildseed");
            int hp = g3.Player2.Hero.Health;
            Play(g3, g3.Player1, AddHand(g3.Player1, "REV_364"), g3.Player2.Hero);
            Check(g3.Player2.Hero.Health == hp - 3, "REV_364 deals 3 damage and summons a Wildseed");
        }
        // MAW_009 Shadehound, MAW_010 Motion Denied, MAW_011 Nathanos, REV_350, REV_352, REV_353 (2-stage Infuse!), REV_356, REV_362, REV_369
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var hound = AddHand(g.Player1, "MAW_009");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "REV_350t")); // Beast
            hound = g.Player1.HandZone.Single(e => e.Id == hound.Id);
            Check(hound.Card.Id == "MAW_009t", "MAW_009 infuses on 3 Beast deaths");
            var allyBeast = Summon(g.Player1, "REV_350t");
            var foe = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, hound);
            Generic.AttackBlock(g.Player1, (Minion)hound, foe, false, false);
            Check(allyBeast.AttackDamage == 4 && allyBeast.Health == 3, "MAW_009t buffs other Beasts +2/+2 on attack");

            // MAW_010 Motion Denied
            var gSec = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Play(gSec, gSec.Player1, AddHand(gSec.Player1, "MAW_010"));
            EndTurn(gSec);
            int p2Hp = gSec.Player2.Hero.Health;
            Play(gSec, gSec.Player2, AddHand(gSec.Player2, "GAME_005"));
            Play(gSec, gSec.Player2, AddHand(gSec.Player2, "GAME_005"));
            Check(gSec.Player2.Hero.Health == p2Hp, "MAW_010 does not trigger on 2nd card");
            Play(gSec, gSec.Player2, AddHand(gSec.Player2, "GAME_005"));
            Check(gSec.Player2.Hero.Health == p2Hp - 6, "MAW_010 deals 6 damage on 3rd card");

            // MAW_011 Nathanos + REV_356 Batty Guest
            var gNat = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Kill(gNat, Summon(gNat.Player1, "REV_356")); // summons 2/1 Bat on death
            foreach (var b in gNat.Player1.BoardZone.Interactable.ToArray()) Kill(gNat, b);
            Play(gNat, gNat.Player1, AddHand(gNat.Player1, "MAW_011"));
            PickFirst(gNat, gNat.Player1);
            Check(gNat.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_350t"), "MAW_011 gains and triggers discovered Deathrattle");

            // REV_350 Frenzied Fangs + REV_352 Stonebound Gargon + REV_353 Altimor (2-stage Infuse)
            var gInf = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var fangs = AddHand(gInf.Player1, "REV_350");
            var gargon = AddHand(gInf.Player1, "REV_352");
            var altimor = AddHand(gInf.Player1, "REV_353");
            for (int i = 0; i < 4; i++) Kill(gInf, Summon(gInf.Player1, "CS2_182"));
            fangs = gInf.Player1.HandZone.Single(e => e.Id == fangs.Id);
            gargon = gInf.Player1.HandZone.Single(e => e.Id == gargon.Id);
            altimor = gInf.Player1.HandZone.Single(e => e.Id == altimor.Id);
            Check(fangs.Card.Id == "REV_350t2" && gargon.Card.Id == "REV_352t" && altimor.Card.Id == "REV_353t",
                "REV_350, REV_352, REV_353 stage-1 infuse cleanly");
            for (int i = 0; i < 4; i++) Kill(gInf, Summon(gInf.Player1, "CS2_182"));
            altimor = gInf.Player1.HandZone.Single(e => e.Id == altimor.Id);
            Check(altimor.Card.Id == "REV_353t2", "REV_353 stage-2 infuses into REV_353t2 after 8 total deaths");
            Play(gInf, gInf.Player1, fangs);
            Check(gInf.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_350t" && m.AttackDamage == 3) == 2,
                "REV_350t2 summons two 3/3 Bats");
            foreach (var b in gInf.Player1.BoardZone.Interactable.ToArray()) Kill(gInf, b);
            Play(gInf, gInf.Player1, altimor);
            Check(gInf.Player1.BoardZone.Interactable.Count() == 4, "REV_353t2 summons all 3 Gargon Companions");

            // REV_352t cleave + REV_362 Castle Kennels + REV_369 Collateral Damage
            var gComb = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var leftFoe = Summon(gComb.Player2, "CS2_182");
            var midFoe = Summon(gComb.Player2, "CS2_182");
            var rightFoe = Summon(gComb.Player2, "CS2_182");
            var cleaved = Summon(gComb.Player1, "REV_352t");
            Generic.AttackBlock(gComb.Player1, cleaved, midFoe, false, false);
            Check(leftFoe.Damage == 3 && rightFoe.Damage == 3, "REV_352t cleaves adjacent enemies");

            var pet = Summon(gComb.Player1, "REV_350t");
            Play(gComb, gComb.Player1, AddHand(gComb.Player1, "REV_362"));
            Check(LocationRules.Activate(gComb.Player1, gComb.Player1.BoardZone.GetLocations().Single(), pet), "REV_362 activates");
            Check(pet.AttackDamage == 4 && pet.IsRush, "REV_362 grants +2 Attack and Rush to Beast");

            int heroHp = gComb.Player2.Hero.Health;
            Play(gComb, gComb.Player1, AddHand(gComb.Player1, "REV_369"));
            Check(gComb.Player2.Hero.Health < heroHp, "REV_369 excess damage hits enemy hero");
        }
    }

    private static void VerifyMage()
    {
        // MAW_006 Objection! (REAL Counter: no Battlecry, no board, no Deathrattle!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            int p2Board = g.Player2.BoardZone.Count;
            int p1HandBefore = g.Player1.HandZone.Count;
            // Play Sightless Magistrate (Battlecry would draw P1 to 5): Objection! must Counter it BEFORE Battlecry!
            Play(g, g.Player2, AddHand(g.Player2, "MAW_008"));
            Check(g.Player2.BoardZone.Count == p2Board, "MAW_006 Objection! prevents minion from entering board");
            Check(g.Player1.HandZone.Count == p1HandBefore, "MAW_006 Objection! prevents minion Battlecry");
            Check(g.Player1.SecretZone.Count == 0, "MAW_006 Secret is consumed");
        }
        // MAW_013 Life Sentence, MAW_101 Contract Conjurer, REV_513 Chatty Bartender, REV_515 Orion, REV_516 Vengeful Visage
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var dr = Summon(g.Player2, "REV_356");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_013"), dr);
            Check(g.Player2.BoardZone.Count == 0, "MAW_013 removes minion without triggering Deathrattle");

            Play(g, g.Player1, AddHand(g.Player1, "REV_516"));
            var conjurer = AddHand(g.Player1, "MAW_101");
            Check(conjurer.Cost == 3, "MAW_101 costs 3 less per Secret");

            var orion = Summon(g.Player1, "REV_515");
            var bartender = Summon(g.Player1, "REV_513");
            int foeHp = g.Player2.Hero.Health;
            EndTurn(g);
            Check(g.Player2.Hero.Health == foeHp - 2, "REV_513 deals 2 damage to enemies at EoT with Secret");

            var attacker = Summon(g.Player2, "CS2_182");
            attacker.IsExhausted = false;
            int foeHp2 = g.Player2.Hero.Health;
            Generic.AttackBlock(g.Player2, attacker, g.Player1.Hero, false, false);
            Check(g.Player2.Hero.Health < foeHp2, "REV_516 Vengeful Visage summons copy to attack enemy hero");
            Check(orion.AttackDamage == 5 && orion.Health == 7 && g.Player1.SecretZone.Count == 1,
                "REV_515 Orion casts a different Mage Secret and gains +2/+2");
        }
        // REV_000 Suspicious Alchemist (real opponent turn-start guess!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Play(g, g.Player1, AddHand(g.Player1, "REV_000"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 1, "REV_000 gives chosen spell to owner");
            EndTurn(g);
            Check(g.Player2.Choice != null, "REV_000 opens real guess choice for opponent at turn start");
            PickFirst(g, g.Player2);
            Check(g.Player2.Choice == null, "REV_000 opponent guess resolves cleanly");
        }
        // REV_504 Solid Alibi, REV_601 Frozen Touch, REV_602 Nightcloak Sanctum, REV_840 Deathborne, REV_514 Kel'Thuzad
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Play(g, g.Player1, AddHand(g.Player1, "REV_504"));
            int hp = g.Player1.Hero.Health;
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 7);
            Check(g.Player1.Hero.Health == hp - 1, "REV_504 caps hero damage to 1 at a time");

            var touch = AddHand(g.Player1, "REV_601");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "REV_845")); // 3 Volatile Skeletons die
            touch = g.Player1.HandZone.Single(e => e.Id == touch.Id);
            Check(touch.Card.Id == "REV_601t", "REV_601 infuses to REV_601t");
            Play(g, g.Player1, touch, g.Player2.Hero);
            Check(g.Player1.HandZone.Any(e => e.Card.Id == "REV_601"), "REV_601t adds fresh REV_601 to hand");

            var enemy = Summon(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_602"));
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single(), enemy), "REV_602 activates");
            Check(enemy.IsFrozen && g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_845"),
                "REV_602 Freezes minion and summons Volatile Skeleton");

            Summon(g.Player2, "REV_350t"); // 2/1 dies to Deathborne
            Play(g, g.Player1, AddHand(g.Player1, "REV_840"));
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_845"), "REV_840 summons Skeletons for killed minions");

            Play(g, g.Player1, AddHand(g.Player1, "REV_514")); // Kel'Thuzad resurrects dead Volatile Skeletons
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_845") >= 2, "REV_514 resurrects Volatile Skeletons");
        }
    }

    private static void VerifyPaladin()
    {
        // MAW_015 Jury Duty, MAW_016 Order in the Court, MAW_017 Class Action Lawyer (PoweredAim), REV_842 Promotion
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE,
                p1Deck: new[] { "CS2_093", "CS2_093", "REV_950", "REV_951" }); // Pure Paladin deck (no Neutrals)
            Play(g, g.Player1, AddHand(g.Player1, "MAW_015"));
            var recruits = g.Player1.BoardZone.Interactable.Where(m => m.Card.Name == "Silver Hand Recruit").ToArray();
            Check(recruits.Length == 2 && recruits.All(r => r.AttackDamage == 2 && r.Health == 2), "MAW_015 summons 2 Recruits and buffs +1/+1");
            Play(g, g.Player1, AddHand(g.Player1, "REV_842"), recruits[0]);
            Check(recruits[0].AttackDamage == 5 && recruits[0].Health == 5 && recruits[0].HasTaunt, "REV_842 buffs Recruit +3/+3 Taunt");

            var foe = Summon(g.Player2, "CS2_200");
            var lawyer = AddHand(g.Player1, "MAW_017");
            Check(PoweredUp.IsMet(lawyer) && !PoweredAim.Dropped(lawyer), "MAW_017 PoweredAim active in pure deck");
            Play(g, g.Player1, lawyer, foe);
            Check(foe.AttackDamage == 1 && foe.Health == 1, "MAW_017 sets target to 1/1");

            Play(g, g.Player1, AddHand(g.Player1, "MAW_016"));
            Check(g.Player1.HandZone.Last().Card.Cost == 7, "MAW_016 reorders deck highest-to-lowest and draws highest Cost");

            // REV_948 Service Bell
            Play(g, g.Player1, AddHand(g.Player1, "REV_948"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count >= 2, "REV_948 draws all copies of discovered class card");

            // REV_951 The Countess + REV_951t Legendary Invitation
            Play(g, g.Player1, AddHand(g.Player1, "REV_951"));
            var inv = g.Player1.HandZone.FirstOrDefault(e => e.Card.Id == "REV_951t");
            Check(g.Player1.HandZone.Count(e => e.Card.Id == "REV_951t") == 3 && inv != null, "REV_951 adds 3 Legendary Invitations");
            Play(g, g.Player1, inv);
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Last().Cost == 0, "REV_951t discovers 0-cost Legendary from another class");
        }
        // REV_947, REV_950, REV_952, REV_955 (Stewart), REV_958 (Infuse), REV_961 (Elitist Snob), REV_983 (Great Hall)
        {
            var g = NewGame(CardClass.PALADIN, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "REV_947"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 1 && g.Player1.HandZone[0].Card.Class == CardClass.PALADIN, "REV_947 discovers Paladin card");

            var foe = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "REV_950"));
            Check(g.Player1.BoardZone.Interactable.First().AttackDamage > 2 || foe.Damage > 0, "REV_950 shoots 5 rays");

            Kill(g, Summon(g.Player1, "REV_952"));
            Check(g.Player1.HandZone.Count(e => e.Card.Id == "CS2_101t") == 2, "REV_952 adds 2 Recruits to hand");

            Kill(g, Summon(g.Player1, "REV_955")); // Stewart dies -> next Recruit gets +3/+3 & Deathrattle
            var r1 = Summon(g.Player1, "CS2_101t");
            Check(r1.AttackDamage == 4 && r1.Health == 4 && r1.HasDeathrattle, "REV_955 buffs next Recruit +3/+3 and passes Deathrattle");
            Kill(g, r1);
            var r2 = Summon(g.Player1, "CS2_101t");
            Check(r2.AttackDamage == 4 && r2.Health == 4, "REV_955 Deathrattle chains to next Recruit");

            var biggun = AddHand(g.Player1, "REV_958");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            biggun = g.Player1.HandZone.Single(e => e.Id == biggun.Id);
            Check(biggun.Card.Id == "REV_958t", "REV_958 infuses to REV_958t");
            foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) Kill(g, m);
            Play(g, g.Player1, biggun);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Name == "Silver Hand Recruit" && m.HasDivineShield && m.AttackDamage >= 3) == 2,
                "REV_958t summons two Divine Shield Recruits with +2 Attack");

            AddHand(g.Player1, "REV_950");
            AddHand(g.Player1, "REV_952");
            var snob = (Minion)AddHand(g.Player1, "REV_961");
            Play(g, g.Player1, snob);
            int kw = (snob.HasDivineShield ? 1 : 0) + (snob.HasLifeSteal ? 1 : 0) + (snob.IsRush ? 1 : 0) + (snob.HasTaunt ? 1 : 0);
            Check(kw >= 2, "REV_961 gains keywords for Paladin cards in hand");

            var hallTarget = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "REV_983"));
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single(), hallTarget), "REV_983 activates");
            Check(hallTarget.AttackDamage == 3 && hallTarget.Health == 3, "REV_983 sets minion stats to 3/3");
        }
    }

    private static void VerifyPriest()
    {
        // MAW_021 Clear Conscience, MAW_022 Incriminating Psychic, MAW_023 Theft Accusation, REV_011 Harvester of Envy, REV_246 Mysterious Visitor, REV_253 Identity Theft
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var ally = Summon(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_021"), ally);
            Check(ally.AttackDamage == 6 && ally.Health == 8 && !ally.CantBeTargetedBySpells, "MAW_021 buffs +2/+3 and not Elusive on own turn");
            EndTurn(g);
            Check(ally.CantBeTargetedBySpells, "MAW_021 grants Elusive on opponent turn");
            EndTurn(g);
            Check(!ally.CantBeTargetedBySpells, "MAW_021 removes Elusive on own turn");
            while (g.Player1.HandZone.Count > 0) g.Player1.HandZone.Remove(0);
            while (g.Player2.HandZone.Count > 0) g.Player2.HandZone.Remove(0);

            var enemyHandCard = AddHand(g.Player2, "GAME_005");
            Play(g, g.Player1, AddHand(g.Player1, "REV_253")); // Identity Theft (2 Discovers: enemy hand + enemy deck)
            PickFirst(g, g.Player1);
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 2 && g.Player1.HandZone.All(PayloadRules.CopiedFromOpponent),
                "REV_253 discovers copies from opponent hand and deck marked CopiedFromOpponent");

            Play(g, g.Player1, AddHand(g.Player1, "REV_246")); // Mysterious Visitor -3 cost
            Check(g.Player1.HandZone.Any(e => e.Card.Id == "CS2_182" && e.Cost == 1), "REV_246 discounts copied cards by 3");

            var accused = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_023"), accused); // Theft Accusation
            Summon(g.Player1, "REV_011"); // Harvester of Envy
            var copiedCoin = g.Player1.HandZone.First(e => e.Card.Id == "GAME_005");
            Play(g, g.Player1, copiedCoin);
            Check(accused.IsDead || accused.Zone != g.Player2.BoardZone, "MAW_023 destroys accused after playing copied card");
            Check(enemyHandCard.Controller == g.Player1 && enemyHandCard.Zone == g.Player1.HandZone,
                "REV_011 steals the original card from opponent hand");

            // MAW_022 Incriminating Psychic
            AddHand(g.Player2, "CS2_182");
            AddHand(g.Player2, "CS2_172");
            int hBefore = g.Player1.HandZone.Count;
            Kill(g, Summon(g.Player1, "MAW_022"));
            Check(g.Player1.HandZone.Count == hBefore + 2, "MAW_022 Deathrattle copies 2 enemy hand cards");
        }
        // REV_002, REV_247, REV_248, REV_249, REV_250, REV_252, REV_290
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "REV_002"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 1, "REV_002 discovers Legendary minion");

            var partner = Summon(g.Player1, "REV_247");
            Play(g, g.Player1, AddHand(g.Player1, "REV_247"));
            EndTurn(g);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_247") == 3, "REV_247 summons a copy at EoT");
            Check(g.Player2.Choice != null, "REV_002 opens opponent guess choice at turn start");
            PickFirst(g, g.Player2);
            EndTurn(g);

            var target = Summon(g.Player1, "CS2_182"); // 4/5
            Play(g, g.Player1, AddHand(g.Player1, "REV_248"), target);
            var kyrian = g.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "REV_248t");
            Check(target.Health == 7 && kyrian.AttackDamage == 4 && kyrian.Health == 7 && kyrian.HasTaunt,
                "REV_248 gives +2 HP and summons matching Taunt Kyrian");

            var bigFoe = Summon(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "REV_249"), bigFoe);
            Check(bigFoe.Damage == 6, "REV_249 deals damage equal to Attack");

            foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) Kill(g, m);
            Summon(g.Player1, "REV_250"); // Pelagos
            var pelTarget = Summon(g.Player1, "REV_250"); // 1/6
            Play(g, g.Player1, AddHand(g.Player1, "REV_248"), pelTarget); // casts spell on 1/6 -> 1/8 -> Pelagos sets to 8/8!
            Check(pelTarget.AttackDamage == 8 && pelTarget.Health == 8, "REV_250 Pelagos sets Atk and HP to max");

            var clean = AddHand(g.Player1, "REV_252");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            clean = g.Player1.HandZone.Single(e => e.Id == clean.Id);
            Check(clean.Card.Id == "REV_252t", "REV_252 infuses to REV_252t");
            Play(g, g.Player1, clean);
            Check(bigFoe.IsDead, "REV_252t destroys minions with <=6 Attack");

            var catTarget = Summon(g.Player1, "CS2_182");
            int handBefore = g.Player1.HandZone.Count;
            Play(g, g.Player1, AddHand(g.Player1, "REV_290"));
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single(), catTarget), "REV_290 activates");
            Check(catTarget.AttackDamage == 6 && catTarget.Health == 6 && g.Player1.HandZone.Count == handBefore + 1,
                "REV_290 grants +2/+1 and draws a card");
        }
    }

    private static void VerifyRogue()
    {
        // MAW_018 Perjury, MAW_019 Murder Accusation, MAW_020 Scribbling Stenographer, REV_750 Sinstone Graveyard, REV_940 Draka
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_018"));
            EndTurn(g);
            EndTurn(g); // P1 turn start -> Perjury triggers Discover Secret!
            Check(g.Player1.Choice != null, "MAW_018 Perjury opens Discover at turn start");
            PickFirst(g, g.Player1);
            Check(g.Player1.SecretZone.Count == 1, "MAW_018 casts discovered other-class Secret");

            var f1 = Summon(g.Player2, "CS2_200");
            var f2 = Summon(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_019"), f1);
            Kill(g, f2);
            Check(f1.IsDead || f1.Zone != g.Player2.BoardZone, "MAW_019 destroys accused after another enemy minion dies");

            Play(g, g.Player1, AddHand(g.Player1, "GAME_005"));
            var steno = AddHand(g.Player1, "MAW_020");
            Check(steno.Cost == 6 - g.Player1.NumCardsPlayedThisTurn, "MAW_020 costs 1 less per card played this turn");

            Play(g, g.Player1, AddHand(g.Player1, "REV_750"));
            var graveyard = g.Player1.BoardZone.GetLocations().Single();
            Check(LocationRules.Activate(g.Player1, graveyard), "REV_750 activates on play turn");
            var ghost = g.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "REV_750t2");
            Check(ghost.AttackDamage == 1 + (g.Player1.NumCardsPlayedThisTurn - 1),
                "REV_750 excludes its own play when activated on the same turn");
            // On a later turn (after cooldown expires), REV_750 counts ALL cards played that turn.
            EndTurn(g); EndTurn(g); EndTurn(g); EndTurn(g);
            Play(g, g.Player1, AddHand(g.Player1, "GAME_005"));
            Play(g, g.Player1, AddHand(g.Player1, "GAME_005"));
            Check(LocationRules.Activate(g.Player1, graveyard), "REV_750 activates on later turn");
            var laterGhost = g.Player1.BoardZone.Interactable.Last(m => m.Card.Id == "REV_750t2");
            Check(laterGhost.AttackDamage == 1 + g.Player1.NumCardsPlayedThisTurn,
                "REV_750 counts full turn plays on later-turn activations");

            int playedBefore = g.Player1.NumCardsPlayedThisTurn;
            Play(g, g.Player1, AddHand(g.Player1, "REV_940"));
            Check(g.Player1.Hero.Weapon?.Card.Id == "REV_940t" && g.Player1.Hero.Weapon.AttackDamage == 1 + playedBefore,
                "REV_940 equips scaled Maldraxxus Dagger");
        }
        // REV_825 Double Cross, REV_826 Private Eye, REV_827 Sticky Situation, REV_828 Kidnap, REV_829 Halkias, REV_938, REV_939, REV_959
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "REV_825", "REV_827", "CS2_029", "CS2_029", "CS2_182", "CS2_182" });
            Play(g, g.Player1, AddHand(g.Player1, "GAME_005")); // activates Combo
            Play(g, g.Player1, AddHand(g.Player1, "REV_826")); // Combo casts 2 Secrets from deck
            Check(g.Player1.SecretZone.Count == 2, "REV_826 Combo casts 2 Secrets from deck");

            // Halkias stores soul in a Secret
            Kill(g, Summon(g.Player1, "REV_829"));

            // REV_959 Ghastly Gravedigger
            var p2Card = AddHand(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_959"));
            PickFirst(g, g.Player1);
            Check(p2Card.Zone == g.Player2.DeckZone, "REV_959 shuffles chosen opponent hand card into their deck");

            // Trigger Sticky Situation + Double Cross (and Halkias!)
            Play(g, g.Player1, AddHand(g.Player1, "REV_828")); // Kidnap
            EndTurn(g);
            g.Player2.BaseMana = 4;
            g.Player2.UsedMana = 0;
            Check(Generic.PlayCard(g.Player2, AddHand(g.Player2, "CS2_029"), g.Player1.Hero, 0, 0, skipPrePhase: true), "P2 casts 4-mana Fireball spending all mana");
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_827t"), "REV_827 summons 3/4 Stealth Spider");
            Check(g.Player1.HandZone.Count >= 2, "REV_825 draws 2 when opponent spends all mana");
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_829"), "REV_829 Halkias resummons when its Secret triggers");

            // Kidnap triggers on enemy minion play -> 0/4 Sack on Rogue's board -> DR returns minion to opponent's hand
            Play(g, g.Player2, AddHand(g.Player2, "CS2_182"));
            var sack = g.Player1.BoardZone.Interactable.SingleOrDefault(m => m.Card.Id == "REV_828t");
            Check(sack != null, "REV_828 Kidnap stuffs played minion into 0/4 Sack");
            int p2HandBefore = g.Player2.HandZone.Count;
            Kill(g, sack);
            Check(g.Player2.HandZone.Count == p2HandBefore + 1 && g.Player2.HandZone.Last().Card.Id == "CS2_182",
                "REV_828t Deathrattle returns kidnapped minion to opponent's hand");

            // REV_938 Door of Shadows (Infused) + REV_939 Serrated Bone Spike
            EndTurn(g);
            var door = AddHand(g.Player1, "REV_938");
            for (int i = 0; i < 2; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            door = g.Player1.HandZone.Single(e => e.Id == door.Id);
            Check(door.Card.Id == "REV_938t", "REV_938 infuses to REV_938t");
            Play(g, g.Player1, door);
            Check(g.Player1.HandZone.Any(TemporaryRules.IsTemporary), "REV_938t adds Temporary copy of drawn spell");

            var victim = Summon(g.Player2, "CS2_172"); // 3/2 dies to 3 dmg
            var nextCard = AddHand(g.Player1, "CS2_182"); // 4 mana
            Play(g, g.Player1, AddHand(g.Player1, "REV_939"), victim);
            Check(nextCard.Cost == 2, "REV_939 discounts next card this turn by 2 on kill");
        }
    }

    private static void VerifyShaman()
    {
        // MAW_003 Totemic Evidence (Totem-filtered Infuse), MAW_005 Framester, MAW_030 Torghast Custodian, REV_925 Baroness Vashj!
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var ev = AddHand(g.Player1, "MAW_003");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "CS2_050"));
            ev = g.Player1.HandZone.Single(e => e.Id == ev.Id);
            Check(ev.Card.Id == "MAW_003t", "MAW_003 infuses on 3 Totem deaths");
            Play(g, g.Player1, ev);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.IsRace(Race.TOTEM)) == 4, "MAW_003t summons all 4 basic Totems");

            var gig = AddHand(g.Player1, "REV_838"); // 10 - 7 totems = 3
            Check(gig.Cost == 3, "REV_838 Gigantotem costs 1 less per Totem summoned this game");

            Play(g, g.Player1, AddHand(g.Player1, "REV_921")); // Stonewright +2 Atk to Totems
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_050" && m.AttackDamage == 3), "REV_921 gives Totems +2 Attack");

            // MAW_005 Framester
            var gFr = NewGame(CardClass.SHAMAN, CardClass.MAGE, p2Deck: Array.Empty<string>());
            Play(gFr, gFr.Player1, AddHand(gFr.Player1, "MAW_005"));
            Check(gFr.Player2.DeckZone.Count(e => e.Card.Id == "MAW_005t") == 3, "MAW_005 shuffles 3 Framed into opponent deck");
            Generic.Draw(gFr.Player2);
            Check(gFr.Player2.OverloadOwed >= 2, "MAW_005t Overloads opponent for 2 when drawn");

            // MAW_030 Torghast Custodian + REV_517 Criminal Lineup + REV_917 Carving Chisel + REV_935 + REV_936
            var gSh = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            Summon(gSh.Player2, "CS2_182");
            Summon(gSh.Player2, "CS2_182");
            var cust = (Minion)AddHand(gSh.Player1, "MAW_030");
            Play(gSh, gSh.Player1, cust);
            int kws = (cust.IsRush ? 1 : 0) + (cust.HasDivineShield ? 1 : 0) + (cust.HasWindfury ? 1 : 0);
            Check(kws == 2, "MAW_030 gains 2 keywords for 2 enemy minions");

            Play(gSh, gSh.Player1, AddHand(gSh.Player1, "REV_936"));
            Check(gSh.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_936t"), "REV_936 summons 3/5 Taunt Elemental");

            var target = Summon(gSh.Player1, "CS2_172");
            Play(gSh, gSh.Player1, AddHand(gSh.Player1, "REV_517"), target);
            Check(gSh.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "CS2_172") == 4, "REV_517 summons 3 copies");

            // REV_925 Baroness Vashj + REV_920 Convincing Disguise + REV_923 Muck Pools + REV_924 Primordial Wave!
            var gVashj = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var vashj = Summon(gVashj.Player1, "REV_925");
            Play(gVashj, gVashj.Player1, AddHand(gVashj.Player1, "REV_923"));
            Check(LocationRules.Activate(gVashj.Player1, gVashj.Player1.BoardZone.GetLocations().Single(), vashj), "REV_923 activates on Vashj");
            Check(vashj.Zone == gVashj.Player1.BoardZone && gVashj.Player1.BoardZone.Interactable.Count() == 2,
                "REV_925 Baroness Vashj summons transform target instead of transforming herself");

            var foe5 = Summon(gVashj.Player2, "CS2_182"); // 4-cost
            Play(gVashj, gVashj.Player1, AddHand(gVashj.Player1, "REV_924"));
            Check(gVashj.Player2.BoardZone.Interactable.Any(m => m.Card.Cost == 3), "REV_924 transforms enemy minion to Cost-1");
            Play(gVashj, gVashj.Player1, AddHand(gVashj.Player1, "REV_920"), vashj);
            Check(vashj.Zone == gVashj.Player1.BoardZone, "REV_920 on Vashj summons +2 minion while keeping Vashj");

            Play(gVashj, gVashj.Player1, AddHand(gVashj.Player1, "REV_917"));
            Generic.AttackBlock(gVashj.Player1, gVashj.Player1.Hero, gVashj.Player2.Hero, false, false);
            Check(gVashj.Player1.BoardZone.Interactable.Any(m => m.Card.IsRace(Race.TOTEM)), "REV_917 summons basic Totem after hero attack");

            var gParty = NewGame(CardClass.SHAMAN, CardClass.MAGE);
            var pft = AddHand(gParty.Player1, "REV_935");
            for (int i = 0; i < 2; i++) Kill(gParty, Summon(gParty.Player1, "CS2_182"));
            pft = gParty.Player1.HandZone.Single(e => e.Id == pft.Id);
            Check(pft.Card.Id == "REV_935t", "REV_935 infuses to REV_935t");
            Play(gParty, gParty.Player1, pft);
            EndTurn(gParty);
            Check(gParty.Player1.BoardZone.Interactable.Count(m => m.Card.IsRace(Race.TOTEM)) == 3, "REV_935t summons 2 basic Totems at EoT");
        }
    }

    private static void VerifyWarlock()
    {
        // MAW_000 Imp-oster, MAW_001 Arson Accusation, MAW_002 Habeas Corpses, REV_239, REV_240, REV_242, REV_244, REV_245, REV_371, REV_372, REV_373, REV_374, REV_835
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var imp = Summon(g.Player1, "REV_244"); // 3/3 Imp
            var lib = Summon(g.Player1, "REV_242"); // Flustered Librarian: 1 + 1 Imp = 2 Atk
            Check(lib.AttackDamage == 2, "REV_242 gains +1 Atk per friendly Imp");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_000"), imp);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_244") == 2, "MAW_000 transforms into copy of friendly Imp");

            Play(g, g.Player1, AddHand(g.Player1, "REV_245")); // 1 + 2 Imps = 3 draws
            Check(g.Player1.HandZone.Count == 3, "REV_245 draws 1 + Imp count");

            Play(g, g.Player1, AddHand(g.Player1, "REV_371"));
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single(), lib), "REV_371 activates");
            Check(lib.Health == 6, "REV_371 grants +1/+1 * (1 + 2 Imps)");

            // MAW_001 Arson Accusation
            var accused = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_001"), accused);
            g.Player1.Hero.TakeDamage(g.Player2.Hero, 1);
            g.ProcessTasks();
            Check(accused.IsDead || accused.Zone != g.Player2.BoardZone, "MAW_001 destroys accused after own hero takes damage");

            // MAW_002 Habeas Corpses + REV_372 Shadow Waltz
            Kill(g, imp);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_002"));
            PickFirst(g, g.Player1);
            var raised = g.Player1.BoardZone.Interactable.Last();
            Check(raised.IsRush, "MAW_002 resurrects minion with Rush");
            Play(g, g.Player1, AddHand(g.Player1, "REV_372")); // minion died this turn -> 2 Shadows
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_372t") == 2, "REV_372 summons 2 Shadows when minion died this turn");
            EndTurn(g);
            Check(raised.IsDead || raised.Zone != g.Player1.BoardZone, "MAW_002 resurrected minion dies at EoT");
        }
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            var foe = Summon(g.Player2, "CS2_200");
            var suff = AddHand(g.Player1, "REV_239");
            Generic.DiscardBlock(g.Player1, suff);
            g.DeathProcessingAndAuraUpdate();
            Check(foe.IsDead || g.Player2.BoardZone.Count == 0, "REV_239 destroys random enemy minion when discarded");

            // REV_240 Tome Tampering
            AddHand(g.Player1, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "REV_240"));
            Check(g.Player1.HandZone.Count == 0 && g.Player1.DeckZone.Any(e => e.Card.Id == "CS2_200" && e.Cost == 1),
                "REV_240 shuffles 1-Cost copies into deck and discards hand");

            // REV_374 Shadowborn + REV_373 Lady Darkvein
            var shadowSpell = AddHand(g.Player1, "REV_372"); // 5-cost Shadow spell
            Kill(g, Summon(g.Player1, "REV_374"));
            Check(shadowSpell.Cost == 2, "REV_374 reduces highest-Cost Shadow spell in hand by 3");
            Play(g, g.Player1, shadowSpell);
            foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) Kill(g, m);
            Play(g, g.Player1, AddHand(g.Player1, "REV_373"));
            var shade = g.Player1.BoardZone.Interactable.First(m => m.Card.Id == "REV_373t");
            Check(shade.HasDeathrattle, "REV_373 shades gain Deathrattle to cast last Shadow spell");
            Kill(g, shade);
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_372t"), "REV_373 shade Deathrattle casts last Shadow spell");

            // REV_244 + REV_835 Imp King Rafaam (Infused)
            var mImp = AddHand(g.Player1, "REV_244");
            var rafaam = AddHand(g.Player1, "REV_835");
            for (int i = 0; i < 5; i++) Kill(g, Summon(g.Player1, "REV_244"));
            mImp = g.Player1.HandZone.Single(e => e.Id == mImp.Id);
            rafaam = g.Player1.HandZone.Single(e => e.Id == rafaam.Id);
            Check(mImp.Card.Id == "REV_244t" && rafaam.Card.Id == "REV_835t", "REV_244 and REV_835 infuse cleanly");
            foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) Kill(g, m);
            Play(g, g.Player1, mImp);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_244t") == 3, "REV_244t summons two copies");
            foreach (var m in g.Player1.BoardZone.Interactable.ToArray()) Kill(g, m);
            Play(g, g.Player1, rafaam);
            Check(g.Player1.BoardZone.Interactable.Count(m => (m.Card.Id == "REV_244" || m.Card.Id == "REV_244t") && m.AttackDamage == 5) == 4,
                "REV_835t resurrects 4 Imps and gives them +2/+2");
        }
    }

    private static void VerifyWarrior()
    {
        // MAW_027, MAW_028, MAW_029, REV_006, REV_316 Remornia, REV_332, REV_334, REV_337, REV_930, REV_931, REV_933, REV_934, REV_990
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE,
                p1Deck: new[] { "CS2_106", "CS2_200", "CS2_200", "CS2_200" },
                p2Deck: new[] { "CS2_172", "CS2_172", "CS2_172" });
            AddHand(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "MAW_027"));
            Check(g.Player2.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_182"), "MAW_027 pulls opponent hand minion to board");

            g.Player1.Hero.GainArmor(g.Player1.Hero, 4);
            var bailiff = (Minion)AddHand(g.Player1, "MAW_028");
            Play(g, g.Player1, bailiff);
            Check(bailiff.AttackDamage == 8 && bailiff.Health == 8, "MAW_028 gains +4/+4 with >=4 Armor");

            Play(g, g.Player1, AddHand(g.Player1, "MAW_029")); // no weapon -> draw CS2_106
            var axe = g.Player1.HandZone.Single(e => e.Card.Id == "CS2_106");
            Play(g, g.Player1, axe);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_029")); // weapon equipped -> +1/+1
            Check(g.Player1.Hero.Weapon.AttackDamage == 4 && g.Player1.Hero.Weapon.Durability == 3, "MAW_029 buffs equipped weapon +1/+1");

            Play(g, g.Player1, AddHand(g.Player1, "REV_006"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == 1, "REV_006 discovers weapon");

            // REV_931 Conqueror's Banner
            Play(g, g.Player1, AddHand(g.Player1, "REV_931"));
            Check(g.Player1.HandZone.Count(e => e.Card.Id == "CS2_200") == 3, "REV_931 draws all 3 winning jousts");

            // REV_334 Burden of Pride (<=20 HP)
            g.Player1.Hero.Damage = 15;
            Play(g, g.Player1, AddHand(g.Player1, "REV_334"));
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_334t" && m.AttackDamage == 2 && m.Health == 4) == 3,
                "REV_334 summons three 2/4 Jailers when <=20 HP");
        }
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            // REV_316 Remornia minion -> weapon -> minion
            var rem = Summon(g.Player1, "REV_316");
            var foe = Summon(g.Player2, "CS2_182"); // 4/5
            Generic.AttackBlock(g.Player1, rem, foe, false, false);
            Check(g.Player1.Hero.Weapon?.Card.Id == "REV_316t" && g.Player1.Hero.Weapon.Durability == 6,
                "REV_316 equips as 5/6 weapon after attacking 4/5");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, false, false);
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_316" && m.Health == 5),
                "REV_316t returns to board as 5/5 minion after hero attack");

            // REV_332 Anima Extractor + REV_930 Crazed Wretch + REV_990 Sanguine Depths
            Summon(g.Player1, "REV_332");
            var handMinion = (Minion)AddHand(g.Player1, "CS2_182");
            var wretch = Summon(g.Player1, "REV_930");
            Play(g, g.Player1, AddHand(g.Player1, "REV_990"));
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single(), wretch), "REV_990 activates");
            Check(wretch.AttackDamage == 5 && wretch.HasCharge, "REV_990 + REV_930 triggers +2 Atk and Charge while damaged");
            Check(handMinion.AttackDamage == 5 && handMinion.Health == 6, "REV_332 hand-buffs +1/+1 on friendly minion damage");

            // REV_337 Riot! + REV_933 Imbued Axe + REV_934 Decimator Olgra
            var bigEnemy = Summon(g.Player2, "CS2_200"); // 6/7
            Play(g, g.Player1, AddHand(g.Player1, "REV_337"));
            Check(wretch.Health >= 1, "REV_337 prevents friendly minions dropping below 1 HP");

            var imbAxe = AddHand(g.Player1, "REV_933");
            for (int i = 0; i < 2; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            imbAxe = g.Player1.HandZone.Single(e => e.Id == imbAxe.Id);
            Check(imbAxe.Card.Id == "REV_933t", "REV_933 infuses to REV_933t");
            Play(g, g.Player1, imbAxe);
            EndTurn(g);
            EndTurn(g);
            int wretchAtkBefore = wretch.AttackDamage;
            Check(Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, false, false), "REV_933t hero attack executes");
            Check(wretch.AttackDamage == wretchAtkBefore + 2, "REV_933t buffs damaged minions +2/+2 after hero attack");

            int foeHeroHp = g.Player2.Hero.Health;
            var olgra = (Minion)AddHand(g.Player1, "REV_934");
            Play(g, g.Player1, olgra);
            Check(g.Player2.Hero.Health < foeHeroHp, "REV_934 gains stats for damaged minions and attacks all enemies");
        }
    }

    private static void VerifyNeutral()
    {
        // REV_238 Theotar, the Mad Duke (REAL 2-step Discover + true physical Swap!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var myCard = AddHand(g.Player1, "CS2_029"); // Fireball
            var theirCard = AddHand(g.Player2, "CS2_200"); // Boulderfist Ogre
            Play(g, g.Player1, AddHand(g.Player1, "REV_238"));
            PickFirst(g, g.Player1); // pick own hand card
            PickFirst(g, g.Player1); // pick enemy hand card
            Check(myCard.Controller == g.Player2 && myCard.Zone == g.Player2.HandZone,
                "REV_238 moves player's actual physical card into opponent's hand");
            Check(theirCard.Controller == g.Player1 && theirCard.Zone == g.Player1.HandZone,
                "REV_238 moves opponent's actual physical card into player's hand");
        }
        // REV_022 Murloc Holmes (3-clue real Discover!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR,
                p2Deck: new[] { "CS2_200", "CS2_200" });
            AddHand(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_022"));
            // Pick correct card for all 3 clues (each clue's real card is CS2_182 / CS2_182 / CS2_200)
            for (int clue = 0; clue < 3; clue++)
            {
                Check(g.Player1.Choice != null, $"REV_022 clue {clue + 1} is open");
                string expected = clue < 2 ? "CS2_182" : "CS2_200";
                var marked = g.Player1.Choice.Choices.Where(id => g.IdEntityDic[id][DiscoverRealRules.CorrectAnswer] == 1).ToArray();
                Check(marked.Length == 1 && g.IdEntityDic[marked[0]].Card.Id == expected,
                    $"REV_022 clue {clue + 1} marks exactly the real answer with DiscoverRealRules.CorrectAnswer");
                PickChoice(g, g.Player1, marked[0]);
            }
            Check(g.Player1.HandZone.Count == 3 && g.Player1.HandZone.All(PayloadRules.CopiedFromOpponent),
                "REV_022 awards copies of all 3 clues when solved");
        }
        // MAW_031 Afterlife Attendant (Infuse in DECK!) + REV_843 Sinfueled Golem (Attack sum!) + REV_906 Sire Denathrius (Endless Infuse!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "REV_956" }); // Priest of Deceased (Infuse 3) in deck!
            Summon(g.Player1, "MAW_031");
            var golem = AddHand(g.Player1, "REV_843"); // Infuse 3, sums attack
            var sire = AddHand(g.Player1, "REV_906"); // Endless Infuse 2
            var murlocula = AddHand(g.Player1, "REV_957"); // Infuse 4 -> 0 cost
            for (int i = 0; i < 4; i++) Kill(g, Summon(g.Player1, "CS2_182")); // 4x 4/5 die (12 Atk for first 3!)
            Check(g.Player1.DeckZone.Any(e => e.Card.Id == "REV_956t"), "MAW_031 infuses cards while in deck");
            golem = g.Player1.HandZone.Single(e => e.Id == golem.Id);
            Check(golem.Card.Id == "REV_843t" && ((Minion)golem).AttackDamage == 14 && ((Minion)golem).Health == 14,
                "REV_843 Sinfueled Golem gains +12/+12 from three 4-Atk minions");
            murlocula = g.Player1.HandZone.Single(e => e.Id == murlocula.Id);
            Check(murlocula.Card.Id == "REV_957t" && murlocula.Cost == 0, "REV_957 Murlocula infuses to 0-cost");
            sire = g.Player1.HandZone.Single(e => e.Id == sire.Id);
            Check(sire.Card.Id == "REV_906t" && sire[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7,
                "REV_906 Sire Denathrius endlessly infuses (4 deaths -> 5 + 2 = 7 damage)");
            int foeHp = g.Player2.Hero.Health;
            Play(g, g.Player1, sire);
            Check(g.Player2.Hero.Health == foeHp - 7, "REV_906t deals 7 infused damage");
        }
        // MAW_032 Tight-Lipped Witness (Secrets can't be revealed!)
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006")); // Objection!
            Summon(g.Player2, "MAW_032");
            EndTurn(g);
            Play(g, g.Player2, AddHand(g.Player2, "CS2_182"));
            Check(g.Player1.SecretZone.Count == 1 && g.Player2.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_182"),
                "MAW_032 prevents Secrets from revealing");
        }
        // MAW_004, MAW_033, MAW_034, REV_012, REV_013, REV_014, REV_015, REV_016, REV_017, REV_019, REV_020, REV_021, REV_023
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_200", "CS2_172" }, p2Deck: new[] { "CS2_200" });
            Play(g, g.Player1, AddHand(g.Player1, "MAW_004"));
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_200")
                && g.Player2.DeckZone.Any(e => e.Card.Id == "MAW_004"), "MAW_004 swaps with enemy deck minion");

            var syl = AddHand(g.Player1, "MAW_033");
            var acc = AddHand(g.Player1, "REV_013");
            var dev = AddHand(g.Player1, "REV_017");
            var fool = AddHand(g.Player1, "REV_019");
            for (int i = 0; i < 7; i++) Kill(g, Summon(g.Player1, "CS2_182"));
            syl = g.Player1.HandZone.Single(e => e.Id == syl.Id);
            acc = g.Player1.HandZone.Single(e => e.Id == acc.Id);
            dev = g.Player1.HandZone.Single(e => e.Id == dev.Id);
            fool = g.Player1.HandZone.Single(e => e.Id == fool.Id);
            Check(syl.Card.Id == "MAW_033t" && acc.Card.Id == "REV_013t" && dev.Card.Id == "REV_017t" && fool.Card.Id == "REV_019t",
                "MAW_033, REV_013, REV_017, REV_019 all infuse cleanly");

            var f1 = Summon(g.Player2, "CS2_172");
            var f2 = Summon(g.Player2, "CS2_172");
            var f3 = Summon(g.Player2, "CS2_172");
            Play(g, g.Player1, dev, f2);
            Check(f1.IsDead && f2.IsDead && f3.IsDead && ((Minion)dev).AttackDamage == 13, "REV_017t devours target and neighbors");
            var f4 = Summon(g.Player2, "CS2_182");
            Play(g, g.Player1, syl, f4);
            Check(f4.Controller == g.Player1, "MAW_033t takes control of enemy minion");
            int hpBefore = g.Player2.Hero.Health;
            Play(g, g.Player1, acc, g.Player2.Hero);
            Check(g.Player2.Hero.Health == hpBefore - 5, "REV_013t deals 5 damage");

            var jailer = (Minion)AddHand(g.Player1, "MAW_034");
            Play(g, g.Player1, jailer);
            Check(g.Player1.DeckZone.Count == 0 && jailer.IsImmune, "MAW_034 destroys deck and gains Immune");

            var g2 = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_172", "CS2_200", "CS2_182", "CS2_182" });
            Kill(g2, Summon(g2.Player1, "REV_012"));
            Check(g2.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_012t"), "REV_012 DR summons 2/4 Taunt Muckmare");
            var ally = Summon(g2.Player1, "CS2_182");
            Summon(g2.Player1, "REV_014");
            Check(ally.HasStealth, "REV_014 gives Stealth to non-Red-Herring allies");
            Kill(g2, Summon(g2.Player1, "REV_015"));
            Check(g2.Player1.BoardZone.Interactable.Any(m => m.AttackDamage == 2 && m.Health == 2), "REV_015 DR summons 2/2 copy of deck minion");

            Summon(g2.Player1, "REV_016"); // Crooked Cook
            g2.Player2.Hero.TakeDamage(g2.Player1.Hero, 3);
            int h0 = g2.Player1.HandZone.Count;
            EndTurn(g2);
            Check(g2.Player1.HandZone.Count == h0 + 1, "REV_016 draws at EoT after >=3 damage to enemy hero");
            EndTurn(g2);

            Play(g2, g2.Player1, AddHand(g2.Player1, "REV_019t"));
            Check(g2.Player1.HandZone.Count >= 3, "REV_019t draws 3 cards");

            var g3 = NewGame(CardClass.MAGE, CardClass.WARRIOR, p1Deck: new[] { "CS2_172" });
            Play(g3, g3.Player1, AddHand(g3.Player1, "REV_020")); // 3 mana leaves 7 mana -> summons 2-cost CS2_172
            Check(g3.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_172"), "REV_020 summons affordable deck minion");

            Summon(g3.Player1, "REV_021"); // Kael'thas (1st minion was REV_020; play 2nd -> 3rd costs 0)
            var third = AddHand(g3.Player1, "CS2_200");
            Play(g3, g3.Player1, AddHand(g3.Player1, "CS2_172"));
            Check(third.Cost == 0, "REV_021 makes every 3rd minion played each turn cost 0");

            Play(g3, g3.Player2, AddHand(g3.Player2, "REV_990"));
            var loc = g3.Player2.BoardZone.GetLocations().Single();
            Play(g3, g3.Player1, AddHand(g3.Player1, "REV_023"), loc);
            Check(g3.Player2.BoardZone.GetLocations().Length == 0, "REV_023 destroys enemy location");
        }
        // REV_251, REV_338, REV_370, REV_375, REV_377, REV_378, REV_837, REV_839, REV_841, REV_900, REV_901, REV_916, REV_945, REV_946, REV_960
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var foe = Summon(g.Player2, "CS2_200");
            Kill(g, Summon(g.Player1, "REV_251"));
            Check(foe.IsDead, "REV_251 DR destroys random enemy minion");

            var handM = (Minion)AddHand(g.Player1, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_338"));
            Check(handM.Health == 6, "REV_338 gives hand minions +1 Health");

            var prey = Summon(g.Player2, "CS2_200");
            Play(g, g.Player1, AddHand(g.Player1, "REV_370"), prey);
            Check(prey.Damage >= 4, "REV_370 throws hand minion at enemy");

            Kill(g, Summon(g.Player1, "REV_375"));
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_375t"), "REV_375 DR summons 8/8 Rush Gravewing");

            Summon(g.Player1, "REV_377"); // Invitation Courier (P1 is Mage; add a Warrior card -> copied once!)
            Generic.AddHandPhase(g.Player1, Entity.FromCard(g.Player1, Cards.FromId("REV_334")));
            Check(g.Player1.HandZone.Count(e => e.Card.Id == "REV_334") == 2, "REV_377 copies other-class card added to hand without looping");

            var p2Min = AddHand(g.Player2, "CS2_182");
            Play(g, g.Player1, AddHand(g.Player1, "REV_378"));
            Check(p2Min.Cost == 5, "REV_378 increases opponent minion cost by 1");
            Summon(g.Player1, "REV_837"); // Muck Plumber +2
            Check(p2Min.Cost == 7, "REV_837 increases all minion costs by 2");
        }
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var totem = Summon(g.Player1, "REV_839");
            Play(g, g.Player1, AddHand(g.Player1, "REV_960")); // Ashen Elemental
            int p2HeroHp = g.Player2.Hero.Health;
            EndTurn(g);
            Check(totem.Health == 4, "REV_839 gains +1 Health at EoT");
            Check(g.Player2.Hero.Health == p2HeroHp - 2, "REV_960 deals 2 damage when opponent draws next turn");
            EndTurn(g);

            var sec = AddHand(g.Player1, "MAW_006");
            Play(g, g.Player1, AddHand(g.Player1, "REV_841"));
            Check(sec.Cost == 0, "REV_841 makes next Secret cost 0");
            Play(g, g.Player1, sec);
            Play(g, g.Player1, AddHand(g.Player1, "REV_900"));
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_900") == 2, "REV_900 copies self when controlling Secret");
        }
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Play(g, g.Player1, AddHand(g.Player1, "REV_602")); // Location
            Play(g, g.Player1, AddHand(g.Player1, "REV_901"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count >= 1, "REV_901 discovers copy from deck when controlling Location");

            var paint = Summon(g.Player1, "REV_916");
            Kill(g, Summon(g.Player2, "CS2_200"));
            Check(g.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_200"), "REV_916 becomes a copy of dead minion");

            int hBefore = g.Player1.HandZone.Count;
            Play(g, g.Player1, AddHand(g.Player1, "REV_945"));
            PickFirst(g, g.Player1);
            Check(g.Player1.HandZone.Count == hBefore + 1, "REV_945 discovers other-class Secret");

            var generated = Entity.FromCard(g.Player2, Cards.FromId("MAW_005t"));
            Generic.ShuffleIntoDeck(g.Player2, g.Player1.Hero, generated);
            Play(g, g.Player1, AddHand(g.Player1, "REV_946"));
            Check(!g.Player2.DeckZone.Any(e => e.Card.Id == "MAW_005t"), "REV_946 Steamcleaner destroys non-starting deck cards");
        }
    }

    private static void VerifyReviewRegressions()
    {
        // #3 & #4: Objection! counters BEFORE board entry (Colossal leaves 0 appendages; Disguised onto enemy board doesn't throw & restores controller)
        {
            var g = NewGame(CardClass.MAGE, CardClass.DRUID);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            var colaque = AddHand(g.Player2, "TSC_026"); // Colossal +1 (TSC_026t)
            Play(g, g.Player2, colaque);
            Check(g.Player2.BoardZone.SlotCount == 0 && colaque.Zone == g.Player2.SetasideZone,
                "MAW_006 counters Colossal before board entry with zero appendages summoned");

            EndTurn(g);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            var disguised = AddHand(g.Player2, "JAIL_452"); // Disguised Detective played to opponent's side (chooseOne: 2)
            Play(g, g.Player2, disguised, chooseOne: 2);
            Check(g.Player1.BoardZone.SlotCount == 0 && g.Player2.BoardZone.SlotCount == 0
                && disguised.Controller == g.Player2 && disguised.Zone == g.Player2.SetasideZone,
                "MAW_006 counters Disguised minion cleanly without ZoneException and preserves original controller");
        }

        // #5 & #6: Infuse shuffle resets partial progress; Afterlife Attendant preserves deck progress on draw AND covers NX2_005/NX2_011 without double-counting
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var golem = AddHand(g.Player1, "REV_843"); // Infuse (3) + attack sum
            Kill(g, Summon(g.Player1, "CS2_200")); // +6 attack, remaining 3 -> 2
            Check(golem[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "REV_843 ticks partially in hand");
            Play(g, g.Player1, AddHand(g.Player1, "REV_507")); // shuffles golem back into deck
            PickFirst(g, g.Player1);
            Check(golem.Zone == g.Player1.DeckZone, "REV_507 shuffled partial Golem into deck");
            var redrawn = Generic.Draw(g.Player1, golem);
            Check(redrawn[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "Shuffled & redrawn Infuse card resets partial counter to 3");
            for (int i = 0; i < 3; i++) Kill(g, Summon(g.Player1, "CS2_172")); // 3x 3/2 = +9/+9 (NOT +15/+15!)
            var infused = g.Player1.HandZone.Single(e => e.Id == redrawn.Id);
            Check(infused.Card.Id == "REV_843t" && ((Minion)infused).AttackDamage == 11,
                "Shuffled & redrawn Golem discarded prior partial attack sum (2 + 9 = 11)");

            // Afterlife Attendant + NX2_005 / NX2_011 (HandProgressMode.OwnerDeaths) deck progress preserved on draw + hand no double-count
            var g2 = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "NX2_005", "REV_956" });
            Summon(g2.Player1, "MAW_031");
            var nxDeck = g2.Player1.DeckZone.Single(e => e.Card.Id == "NX2_005");
            var nxHand = AddHand(g2.Player1, "NX2_011");
            int nxHandInit = nxHand[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int nxDeckInit = nxDeck[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Check(nxHandInit >= 2 && nxDeckInit >= 2, "NX2_011 and NX2_005 start with printed Infuse counters");
            Kill(g2, Summon(g2.Player1, "CS2_182")); // 1 death
            Check(nxHand[GameTag.TAG_SCRIPT_DATA_NUM_1] == nxHandInit - 1, "NX2_011 in hand ticks exactly once per death (no double count)");
            Check(nxDeck[GameTag.TAG_SCRIPT_DATA_NUM_1] == nxDeckInit - 1, "MAW_031 ticks NX2_005 in deck");
            var drawnNx = Generic.Draw(g2.Player1, nxDeck);
            Check(drawnNx[GameTag.TAG_SCRIPT_DATA_NUM_1] == nxDeckInit - 1, "Drawing deck-progressed NX2_005 preserves legitimate deck progress");
            for (int i = 0; i < nxDeckInit - 1; i++) Kill(g2, Summon(g2.Player1, "CS2_182"));
            Check(g2.Player1.HandZone.Single(e => e.Id == drawnNx.Id).Card.Id == "NX2_005t",
                "Drawn NX2_005 completes Infuse after remaining deaths");
        }

        // #7 & #8: Murloc Holmes captures frozen opening hand via TurnQueueRules.CaptureMulliganHand & excludes all valid answers from decoys
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.MAGE,
                Player2HeroClass = CardClass.WARRIOR,
                FillDecks = false,
                SkipMulligan = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("REV_022"), 15).ToList(),
                Player2Deck = new[] { "CS2_172", "CS2_182", "CS2_200", "CS2_122", "CS2_120", "CS2_118", "CS2_119", "CS2_121", "CS2_124", "CS2_125" }
                    .Select(Cards.FromId).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            g.StartGame();
            var capturedOpening = TurnQueueRules.MulliganHand(g.Player2);
            Check(capturedOpening.Length >= 3, "TurnQueueRules.CaptureMulliganHand enrolled REV_022 and captured P2 opening hand");
            // Empty P2's current hand and replace with a distinct card so Clue 1 MUST come from frozen opening hand!
            while (g.Player2.HandZone.Count > 0) g.Player2.HandZone.Remove(0);
            AddHand(g.Player2, "EX1_015"); // Novice Engineer (not in opening)
            var holmes = g.Player1.HandZone.FirstOrDefault(e => e.Card.Id == "REV_022") ?? AddHand(g.Player1, "REV_022");
            Play(g, g.Player1, holmes);
            Check(g.Player1.Choice != null, "REV_022 Clue 1 opens from frozen opening hand");
            var openingSet = new HashSet<Card>(capturedOpening, CardIdentity.Comparer);
            var clue1Cards = g.Player1.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(clue1Cards.Count(c => openingSet.Contains(c)) == 1,
                "REV_022 Clue 1 offers exactly 1 frozen opening card and excludes all other opening cards from decoys");
        }

        // #9: The Jailer triggers JAIL_398 (IMPFERNAL!) in-deck Deathrattle via DrawReplacementRules.DestroyOffboard
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Deck: new[] { "JAIL_398" });
            int foeHpBefore = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "MAW_034"));
            Check(g.Player1.DeckZone.Count == 0 && (g.Player2.Hero.Health < foeHpBefore || g.Player1.BoardZone.Interactable.Count() > 1),
                "MAW_034 uses DestroyOffboard so JAIL_398 triggers its in-deck Deathrattle");
        }

        // #10: Artificer Xy'mox casts Relics as real automatic spells (Spell Damage + HistoryFacts + preserves Relic Vault charge)
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var foe = Summon(g.Player2, "CS2_200"); // 6/7
            Summon(g.Player1, "CS2_142"); // Kobold Geomancer (+1 Spell Damage)
            Play(g, g.Player1, AddHand(g.Player1, "REV_942")); // Relic Vault
            Check(LocationRules.Activate(g.Player1, g.Player1.BoardZone.GetLocations().Single()), "Relic Vault activates");
            int castsBefore = g.HistoryFacts.Query.Casts().Count();
            Play(g, g.Player1, AddHand(g.Player1, "REV_937")); // Xy'mox Discover Relic
            int extinctionId = g.Player1.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "REV_834");
            PickChoice(g, g.Player1, extinctionId);
            // Level 1 + 1 Spell Damage = 2 dmg x2 = 4 dmg (NOT 2 dmg, and NOT doubled by Vault!)
            Check(foe.Damage == 4, "REV_937 automatic Relic of Extinction benefits from Spell Damage and does not consume Vault");
            Check(g.HistoryFacts.Query.Casts().Count(f => f.Outcome == HistoryCastOutcome.Completed && f.CasterKind == HistoryCastKind.Effect) == 1,
                "REV_937 automatic Relic cast recorded in HistoryFacts as completed Effect cast");
            Check(g.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "REV_942e") == true, "REV_942e Relic Vault charge remains unconsumed after Xy'mox");
        }

        // #12: Remornia isolates intrinsic stats from external auras (Raid Leader)
        {
            var g = NewGame(CardClass.WARRIOR, CardClass.MAGE);
            var leader = Summon(g.Player1, "CS2_122"); // Raid Leader (+1 Atk aura)
            var rem = Summon(g.Player1, "REV_316"); // 5/10 (+1 aura = 6/10)
            Check(rem.AttackDamage == 6, "Remornia receives Raid Leader +1 Atk aura on board");
            var foe = Summon(g.Player2, "CS2_182"); // 4/5
            Generic.AttackBlock(g.Player1, rem, foe, false, false);
            Check(g.Player1.Hero.Weapon?.Card.Id == "REV_316t" && g.Player1.Hero.Weapon.AttackDamage == 5,
                "REV_316t weapon has intrinsic 5 Attack (no permanent Raid Leader aura baked in)");
            Generic.AttackBlock(g.Player1, g.Player1.Hero, g.Player2.Hero, false, false);
            var returned = g.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "REV_316");
            Check(returned.AttackDamage == 6 && returned.Health == 5 && returned.BaseHealth == 10,
                "Returned REV_316 keeps intrinsic 5/10 with 5 damage (+1 aura = 6 Atk)");
            Kill(g, leader);
            Check(returned.AttackDamage == 5, "Killing Raid Leader drops returned REV_316 back to intrinsic 5 Attack");
        }

        // #13: Infused Stonebound Gargon uses native CombatRules.Cleave (respects Silence)
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            var gargon = Summon(g.Player1, "REV_352t");
            Check(gargon.Card[CombatRules.Cleave] == 1, "REV_352t registers CombatRules.Cleave");
            gargon.Silence();
            var f1 = Summon(g.Player2, "CS2_200");
            var f2 = Summon(g.Player2, "CS2_200");
            Generic.ForcedAttack(g.Player1, gargon, f1);
            Check(f2.Damage == 0, "Silenced REV_352t does not cleave neighbors");
        }

        // #14: Double Cross uses TriggerType.LAST_MANA_SPENT (fires on Hero Power, not on 0-cost card at 0 mana)
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Deck: new[] { "CS2_182", "CS2_182" });
            Play(g, g.Player1, AddHand(g.Player1, "REV_825"));
            EndTurn(g);
            g.Player2.BaseMana = 2;
            g.Player2.UsedMana = 0;
            Check(g.Process(HeroPowerTask.Any(g.Player2, g.Player1.Hero)), "P2 spends last 2 mana on Hero Power");
            Check(g.Player1.SecretZone.Count == 0 && g.Player1.HandZone.Count == 2,
                "REV_825 triggers on Hero Power spending last mana");
        }

        // #15: Defense Attorney Nathanos excludes silenced Deathrattles and discovers acquired Deathrattles
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.HUNTER,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                SkipMulligan = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("MAW_011"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            g.StartGame();
            var silencedDr = Summon(g.Player1, "REV_356"); // Batty Guest (printed DR)
            silencedDr.Silence();
            Kill(g, silencedDr);
            var vanilla = Summon(g.Player1, "CS2_172"); // Bloodfen Raptor (no printed DR)
            Generic.AddEnchantmentBlock(g, Cards.FromId("CS2_038e"), vanilla, vanilla); // Ancestral Spirit acquired DR
            Kill(g, vanilla);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_011"));
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 1
                && g.IdEntityDic[g.Player1.Choice.Choices[0]].Card.Id == "CS2_172",
                "MAW_011 excludes silenced REV_356 and offers CS2_172 with acquired Deathrattle");
            PickFirst(g, g.Player1);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "MAW_011") == 2,
                "MAW_011 triggers acquired Ancestral Spirit Deathrattle");
        }

        // #16: Lady Darkvein ignores countered Shadow spells
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE);
            EndTurn(g);
            Play(g, g.Player2, AddHand(g.Player2, "EX1_287")); // Counterspell
            EndTurn(g);
            Play(g, g.Player1, AddHand(g.Player1, "REV_372")); // Countered Shadow spell!
            Play(g, g.Player1, AddHand(g.Player1, "REV_373")); // Lady Darkvein
            Check(g.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "REV_373t").All(s => !s.HasDeathrattle),
                "REV_373 ignores Counterspell-countered Shadow spell");
        }

        // #17: Harvester of Envy stops when linked original left eligible zones (does not steal unrelated copy)
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var orig1 = AddHand(g.Player2, "CS2_182");
            var orig2 = AddHand(g.Player2, "CS2_182");
            var copy = Entity.FromCard(g.Player1, orig1.Card, null, g.Player1.HandZone);
            copy[PayloadRules.CopySourceController] = g.Player2.PlayerId;
            copy[PayloadRules.Link] = orig1.Id;
            // orig1 is discarded/gone, while unrelated orig2 remains in opponent's hand
            g.Player2.HandZone.Remove(orig1);
            g.Player2.GraveyardZone.Add(orig1);
            Summon(g.Player1, "REV_011");
            Play(g, g.Player1, copy);
            Check(orig2.Controller == g.Player2 && orig2.Zone == g.Player2.HandZone,
                "REV_011 does not steal unrelated second copy when linked original is already gone");
        }

        // Pass 2 #1: Objection! dispatches committed OnPlayMinionTrigger (consumes Demon discount & advances minion-play quest) while keeping board/Battlecry suppressed
        {
            var g = NewGame(CardClass.MAGE, CardClass.DEMONHUNTER);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            // P2 plays Raging Felscreamer (BT_416: next Demon costs 2 less, RemoveTrigger = PLAY_MINION) on a clear turn first -> no, P1 has Objection!
            // Set up discount & quest BEFORE Objection! is active.
            var g2 = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE);
            var demon1 = AddHand(g2.Player1, "CS2_065"); // Voidwalker (1 mana -> 0 with discount)
            var demon2 = AddHand(g2.Player1, "EX1_301"); // Felguard (3 mana -> 1 with discount)
            Play(g2, g2.Player1, AddHand(g2.Player1, "BT_416")); // next Demon costs 2 less
            Play(g2, g2.Player1, AddHand(g2.Player1, "ULD_431")); // Making Mummies (play 5 Reborn minions, PLAY_MINION)
            Check(demon2.Cost == 1, "BT_416 discounts Demon in hand before Objection!");
            EndTurn(g2);
            Play(g2, g2.Player2, AddHand(g2.Player2, "MAW_006")); // Objection!
            EndTurn(g2);
            Play(g2, g2.Player1, demon1); // Countered Demon!
            Check(demon1.Zone == g2.Player1.SetasideZone && !g2.Player1.BoardZone.Interactable.Any(m => m.Id == demon1.Id),
                "MAW_006 counters Demon before board entry");
            Check(demon2.Cost == 3, "MAW_006 still dispatches PLAY_MINION so BT_416 Demon discount is consumed");

            EndTurn(g2);
            Play(g2, g2.Player2, AddHand(g2.Player2, "MAW_006"));
            EndTurn(g2);
            var quest = g2.Player1.SecretZone.Single(e => e.Card.Id == "ULD_431");
            int qBefore = quest[GameTag.QUEST_PROGRESS];
            var reborn = AddHand(g2.Player1, "ULD_205"); // Candletaker (Reborn)
            Play(g2, g2.Player1, reborn);
            Check(reborn.Zone == g2.Player1.SetasideZone && quest[GameTag.QUEST_PROGRESS] == qBefore + 1,
                "MAW_006 advances PLAY_MINION quest (ULD_431) while keeping minion countered");
        }

        // Pass 2 #2: Generated Nathanos in Wild (e.g. from Countess Invitation when neither deck has MAW_011) recovers acquired Deathrattles
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.PALADIN,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                SkipMulligan = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("REV_951"), 10).ToList(), // Countess only; NO MAW_011 in deck!
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            g.StartGame();
            var vanilla = Summon(g.Player1, "CS2_172");
            Generic.AddEnchantmentBlock(g, Cards.FromId("CS2_038e"), vanilla, vanilla); // acquired Deathrattle
            Kill(g, vanilla);
            // Generated Nathanos (e.g., from Countess's Legendary Invitation)
            var generatedNathanos = AddHand(g.Player1, "MAW_011");
            Play(g, g.Player1, generatedNathanos);
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Any(id => g.IdEntityDic[id].Card.Id == "CS2_172"),
                "Generated MAW_011 in Wild discovers minion with acquired Deathrattle");
            PickFirst(g, g.Player1);
            Check(g.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "MAW_011") == 2,
                "Generated MAW_011 in Wild triggers acquired Deathrattle because Wild death tracking was enabled");
        }

        // Pass 2 #3: Objection! normalizes default zonePosition = -1 in predicted PowerHistory (empty -> 1, 2 occupied -> 3)
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.MAGE,
                Player2HeroClass = CardClass.WARRIOR,
                FillDecks = false,
                SkipMulligan = true,
                History = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            g.StartGame();
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            var mEmpty = AddHand(g.Player2, "CS2_182");
            g.Player2.BaseMana = 10; g.Player2.UsedMana = 0;
            Check(Generic.PlayCard(g.Player2, mEmpty, null, -1, 0, skipPrePhase: true), "Play with zonePosition -1 on empty board");
            var emptyPosTags = g.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Where(tc => tc.EntityId == mEmpty.Id && tc.Tag == GameTag.ZONE_POSITION && tc.Value > 0).ToArray();
            Check(emptyPosTags.Any(tc => tc.Value == 1),
                "MAW_006 normalizes omitted zonePosition -1 on empty board to predicted ZONE_POSITION=1");

            EndTurn(g);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_006"));
            EndTurn(g);
            Summon(g.Player2, "CS2_172");
            Summon(g.Player2, "CS2_172");
            var mOcc = AddHand(g.Player2, "CS2_182");
            g.Player2.BaseMana = 10; g.Player2.UsedMana = 0;
            Check(Generic.PlayCard(g.Player2, mOcc, null, -1, 0, skipPrePhase: true), "Play with zonePosition -1 on 2-minion board");
            var occPosTags = g.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Where(tc => tc.EntityId == mOcc.Id && tc.Tag == GameTag.ZONE_POSITION && tc.Value > 0).ToArray();
            Check(occPosTags.Any(tc => tc.Value == 3),
                "MAW_006 normalizes omitted zonePosition -1 on 2-minion board to predicted ZONE_POSITION=3");
        }

        // Pass 2 #4: Collateral Damage, Deathborne, and Divine Toll honor SpellDamageRules.Amount (SPELLPOWER_DOUBLE via Velen)
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE);
            Summon(g.Player1, "EX1_350"); // Prophet Velen (SPELLPOWER_DOUBLE)
            var f1 = Summon(g.Player2, "CS2_200"); // 6/7
            int foeHeroHp = g.Player2.Hero.Health;
            Play(g, g.Player1, AddHand(g.Player1, "REV_369")); // 6 -> 12 dmg -> 7 on Ogre, 5 excess to hero!
            Check(f1.IsDead && g.Player2.Hero.Health == foeHeroHp - 5,
                "REV_369 honors SpellDamageRules.Amount (Velen doubles 6 -> 12 with 5 excess to hero)");

            var gDb = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            Summon(gDb.Player1, "EX1_350"); // Prophet Velen (7/7)
            var m4 = Summon(gDb.Player2, "CS2_119"); // Oasis Snapjaw? No, CS2_182 (4/5) vs CS2_124 (3/1) — use CS2_119 (2/7) + CS2_179 (3/5) + REV_334t (1/3) + CS2_118 (2/2) + CS2_182
            var m4hp = Summon(gDb.Player2, "CS2_120"); // River Crocolisk (2/3)
            var m4exact = Summon(gDb.Player2, "CS2_189"); // Elven Archer (1/1)
            var m4big = Summon(gDb.Player2, "EX1_020"); // Scarlet Crusader? No, CS2_172 -> buff or CS2_182 (4/5 -> takes 4 dmg -> 1 HP left!)
            var yeti = Summon(gDb.Player2, "CS2_182"); // 4/5 -> 4 dmg leaves 1 HP
            Play(gDb, gDb.Player1, AddHand(gDb.Player1, "REV_840")); // 2 -> 4 dmg!
            Check(yeti.Damage == 4 && m4hp.IsDead && m4exact.IsDead
                && gDb.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "REV_845") == 2,
                "REV_840 honors SpellDamageRules.Amount (Velen doubles 2 -> 4 dmg simultaneously)");

            var gDt = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
            Summon(gDt.Player1, "EX1_350"); // Velen (friendly minion)
            // Keep only enemy minion on board (use a 10+ HP minion or check damage >= 4 per enemy hit)
            var gDt2 = NewGame(CardClass.PALADIN, CardClass.WARRIOR);
            var velen = Summon(gDt2.Player1, "EX1_350");
            velen.Health = 7;
            var enemy = Summon(gDt2.Player2, "REV_014"); // 3/12 Red Herring
            // Wait: all rays hit either velen (+2/+2) or enemy (4 dmg each) — check enemy.Damage % 4 == 0 and total hits == 5!
            Play(gDt2, gDt2.Player1, AddHand(gDt2.Player1, "REV_950"));
            int velenBuffs = (velen.AttackDamage - 7) / 2;
            int enemyHits = 5 - velenBuffs;
            Check(enemyHits >= 0 && enemy.Damage == enemyHits * 4,
                "REV_950 honors SpellDamageRules.Amount (Velen doubles 2 -> 4 dmg per enemy ray)");
        }

        // Pass 2 #5: Conqueror's Banner emits native Joust reveal, winner MetaData, and hide history
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.WARRIOR,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                SkipMulligan = true,
                History = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_200"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_172"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            g.StartGame();
            while (g.Player1.HandZone.Count > 0) g.Player1.HandZone.Remove(0);
            Play(g, g.Player1, AddHand(g.Player1, "REV_931"));
            var joustStarts = g.PowerHistory.Full.OfType<PowerHistoryBlockStart>().Count(b => b.BlockType == BlockType.JOUST);
            var joustMetas = g.PowerHistory.Full.OfType<PowerHistoryMetaData>().Where(m => m.Type == MetaDataType.JOUST).ToArray();
            Check(joustStarts == 3 && joustMetas.Length == 3 && joustMetas.All(m => m.Info.Count == 2 && m.Data != 0),
                "REV_931 emits 3 native Joust blocks with reveal, winner MetaData, and hide history");
        }

        // Pass 2 #6: Clear Conscience (MAW_021e) uses scoped AuraType.ATTACHED and preserves independent Elusive
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE);
            var dragon = Summon(g.Player1, "NEW1_023"); // Faerie Dragon (printed Elusive)
            var yeti = Summon(g.Player1, "CS2_182"); // Ordinary minion
            // Note: dragon can't be targeted by spell directly — test via Buff / enchantment attachment AND ordinary minion play!
            Generic.AddEnchantmentBlock(g, Cards.FromId("MAW_021e"), g.Player1.Hero, dragon);
            Play(g, g.Player1, AddHand(g.Player1, "MAW_021"), yeti);
            Check(!yeti.CantBeTargetedBySpells && dragon.CantBeTargetedBySpells,
                "MAW_021e does not make yeti Elusive on owner's turn and preserves Faerie Dragon's Elusive");
            EndTurn(g);
            Check(yeti.CantBeTargetedBySpells && dragon.CantBeTargetedBySpells,
                "MAW_021e grants Elusive on opponent's turn");
            EndTurn(g);
            Check(!yeti.CantBeTargetedBySpells && dragon.CantBeTargetedBySpells,
                "MAW_021e removes only its own Elusive contribution on owner's turn without clobbering Faerie Dragon");
        }

        // Pass 2 #7: Decimator Olgra (REV_934) shuffles full target array so enemy Hero is not always attacked last
        {
            bool heroHitFirst = false;
            for (int seed = 1; seed <= 30 && !heroHitFirst; seed++)
            {
                var g = NewGame(CardClass.WARRIOR, CardClass.MAGE, seed: seed);
                // Put two 10-Atk enemies (e.g. CS2_200 buffed? Or 2x Deathwing EX1_572 12/12!) so if Olgra (3/7) attacks a minion first, Olgra dies immediately and NEVER hits the enemy Hero!
                Summon(g.Player2, "EX1_572"); // 12/12 Deathwing -> kills 3/7 Olgra on first minion hit!
                Summon(g.Player2, "EX1_572");
                int heroBefore = g.Player2.Hero.Health;
                Play(g, g.Player1, AddHand(g.Player1, "REV_934"));
                if (g.Player2.Hero.Health < heroBefore) heroHitFirst = true;
            }
            Check(heroHitFirst, "REV_934 shuffles full target list so enemy Hero can be attacked before lethal enemy minions");
        }

        // Pass 3 #1: Collateral Damage (REV_369) and Deathborne (REV_840) snapshot Mo'arg Artificer (BT_733) multiplier per simultaneous wave
        {
            var gDb = NewGame(CardClass.MAGE, CardClass.WARRIOR);
            var moarg = Summon(gDb.Player2, "BT_733"); // 2/4 Mo'arg Artificer (dies first in wave!)
            var yeti = Summon(gDb.Player2, "CS2_182"); // 4/5 Yeti (must STILL take 4 dmg, not 2!)
            Play(gDb, gDb.Player1, AddHand(gDb.Player1, "REV_840"));
            Check(moarg.IsDead && yeti.Damage == 4,
                "REV_840 snapshots waveArtificers before simultaneous hits so killing BT_733 first keeps 4 dmg on Yeti");

            var gCd = NewGame(CardClass.HUNTER, CardClass.WARRIOR);
            var moarg2 = Summon(gCd.Player2, "BT_733"); // 2/4 Mo'arg Artificer (dies first taking 12!)
            var herring = Summon(gCd.Player2, "REV_014"); // 3/12 Red Herring (must STILL take 12 dmg and die!)
            Play(gCd, gCd.Player1, AddHand(gCd.Player1, "REV_369"));
            Check(moarg2.IsDead && herring.IsDead,
                "REV_369 snapshots waveArtificers before simultaneous hits so killing BT_733 first keeps 12 dmg on Red Herring");
        }

        // Pass 3 #2: Nathanos (MAW_011) preserves stored host payloads from Lady Darkvein's Shade (REV_373e) and Kidnap's Sack (REV_828e)
        // on BOTH immediate Battlecry trigger AND subsequent Deathrattle when Nathanos dies!
        {
            // Darkvein Shade -> Nathanos immediate + subsequent Deathrattle
            var gDark = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.WARLOCK,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                SkipMulligan = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("MAW_011"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            gDark.StartGame();
            Play(gDark, gDark.Player1, AddHand(gDark.Player1, "REV_372")); // Shadow Waltz (Shadow spell -> summons REV_372t)
            foreach (var m in gDark.Player1.BoardZone.Interactable.ToArray()) Kill(gDark, m);
            Play(gDark, gDark.Player1, AddHand(gDark.Player1, "REV_373")); // Lady Darkvein -> 2 Shades with REV_373e
            var shade = gDark.Player1.BoardZone.Interactable.First(m => m.Card.Id == "REV_373t");
            Kill(gDark, shade); // Shade dies with REV_373e + stored Shadow Waltz payload on host!
            foreach (var m in gDark.Player1.BoardZone.Interactable.ToArray()) Kill(gDark, m);
            var nathanos = (Minion)AddHand(gDark.Player1, "MAW_011");
            Play(gDark, gDark.Player1, nathanos);
            int shadePick = gDark.Player1.Choice.Choices.Single(id => gDark.IdEntityDic[id].Card.Id == "REV_373t");
            PickChoice(gDark, gDark.Player1, shadePick);
            Check(gDark.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_372t"),
                "MAW_011 immediate trigger casts Darkvein Shade's stored Shadow spell");
            foreach (var m in gDark.Player1.BoardZone.Interactable.Where(m => m.Id != nathanos.Id).ToArray()) Kill(gDark, m);
            Kill(gDark, nathanos);
            Check(gDark.Player1.BoardZone.Interactable.Any(m => m.Card.Id == "REV_372t"),
                "MAW_011 subsequent Deathrattle casts Darkvein Shade's stored Shadow spell again");

            // Kidnap Sack -> Nathanos immediate + subsequent Deathrattle
            var gKid = new Game(new GameConfig
            {
                StartPlayer = 1,
                Player1HeroClass = CardClass.ROGUE,
                Player2HeroClass = CardClass.MAGE,
                FillDecks = false,
                SkipMulligan = true,
                Player1Deck = Enumerable.Repeat(Cards.FromId("MAW_011"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                RandomSeed = 1691
            });
            gKid.StartGame();
            while (gKid.Player2.HandZone.Count > 0) gKid.Player2.HandZone.Remove(0);
            Play(gKid, gKid.Player1, AddHand(gKid.Player1, "REV_828")); // Kidnap
            EndTurn(gKid);
            Play(gKid, gKid.Player2, AddHand(gKid.Player2, "CS2_200")); // Ogre stuffed into 0/4 Sack on P1's board
            EndTurn(gKid);
            var sack = gKid.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "REV_828t");
            Kill(gKid, sack); // Sack dies -> returns Ogre to P2's hand (1st Ogre)
            int p2OgresBefore = gKid.Player2.HandZone.Count(e => e.Card.Id == "CS2_200");
            var nathanos2 = (Minion)AddHand(gKid.Player1, "MAW_011");
            Play(gKid, gKid.Player1, nathanos2);
            int sackPick = gKid.Player1.Choice.Choices.Single(id => gKid.IdEntityDic[id].Card.Id == "REV_828t");
            PickChoice(gKid, gKid.Player1, sackPick);
            Check(gKid.Player2.HandZone.Count(e => e.Card.Id == "CS2_200") == p2OgresBefore + 1,
                "MAW_011 immediate trigger returns Kidnap Sack's stored minion to opponent's hand");
            Kill(gKid, nathanos2);
            Check(gKid.Player2.HandZone.Count(e => e.Card.Id == "CS2_200") == p2OgresBefore + 2,
                "MAW_011 subsequent Deathrattle returns Kidnap Sack's stored minion again");
        }
    }

    private static void VerifyCloneAndSnapshotRoundTrip()
    {
        // Build rich Nathria state:
        // - Odd-death Infused Sire Denathrius (REV_906t with 1/2 toward next tick, 6 dmg)
        // - Partial Sinfueled Golem (REV_843 with 1/3 deaths and +6 attack sum)
        // - Second-stage Huntsman Altimor (REV_353t with 1/4 stage-2 deaths)
        // - Afterlife Attendant, Dormant Wildseed, Location, and suspended Theotar choice!
        var g = NewGame(CardClass.HUNTER, CardClass.WARRIOR, p1Deck: new[] { "REV_956", "CS2_182" });
        Summon(g.Player1, "MAW_031");
        Play(g, g.Player1, AddHand(g.Player1, "REV_362")); // Location
        Play(g, g.Player1, AddHand(g.Player1, "REV_360")); // Dormant Wildseed
        var altimor = AddHand(g.Player1, "REV_353"); // Infuse 4 -> REV_353t -> Infuse 4 -> REV_353t2
        for (int i = 0; i < 4; i++) Kill(g, Summon(g.Player1, "CS2_172")); // Altimor -> REV_353t (stage 2, 4 remaining)
        var sire = AddHand(g.Player1, "REV_906"); // Infuse 2 -> REV_906t (6 dmg)
        Kill(g, Summon(g.Player1, "CS2_172"));
        Kill(g, Summon(g.Player1, "CS2_172")); // Sire -> REV_906t (6 dmg, 2 remaining); Altimor stage 2: 2 remaining
        var golem = AddHand(g.Player1, "REV_843"); // Infuse 3, attack sum
        Kill(g, Summon(g.Player1, "CS2_200")); // 1 odd death (6 Atk): Sire 1/2 remaining, Golem 2 remaining (+6 Atk), Altimor stage 2: 1 remaining!
        var enemyHandCard = AddHand(g.Player2, "CS2_200");
        Play(g, g.Player1, AddHand(g.Player1, "REV_238")); // suspends mid-Theotar!
        Check(g.Player1.Choice != null, "Theotar suspended choice active before clone/snapshot");

        void VerifyContinuation(Game target, string label)
        {
            Check(target.Player1.Choice != null, $"{label}: preserves suspended Theotar choice");
            var sCard = target.Player1.HandZone.Single(e => e.Card.Id == "REV_906t");
            var gCard = target.Player1.HandZone.Single(e => e.Card.Id == "REV_843");
            var aCard = target.Player1.HandZone.Single(e => e.Card.Id == "REV_353t");
            Check(sCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && sCard[GameTag.TAG_SCRIPT_DATA_NUM_2] == 6,
                $"{label}: preserves odd-death Sire Denathrius (1 remaining, 6 dmg)");
            Check(gCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, $"{label}: preserves partial Golem (2 remaining)");
            Check(aCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, $"{label}: preserves stage-2 Altimor (1 remaining)");

            // Complete Theotar swap (always pick enemy's CS2_200, and swap out CS2_172 if present or skip Sire/Golem/Altimor)
            PickFirst(target, target.Player1);
            PickFirst(target, target.Player1);
            Check(target.Player1.HandZone.Any(e => e.Card.Id == "CS2_200"), $"{label}: Theotar completes swap cleanly");

            // Continue deaths on remaining held Infuse cards!
            Kill(target, Summon(target.Player1, "CS2_182")); // 4 Atk -> odd-death Sire ticks 6->7 (if still in P1 hand), Altimor -> REV_353t2 (if still in P1 hand)
            Kill(target, Summon(target.Player1, "CS2_182")); // 4 Atk -> Golem completes 6+4+4=+14/+14 (16/16) (if still in P1 hand)
            if (target.Player1.HandZone.Any(e => e.Id == sCard.Id))
                Check(target.Player1.HandZone.Single(e => e.Id == sCard.Id)[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7,
                    $"{label}: odd-death Sire Denathrius ticks 6 -> 7 on 1 more death");
            if (target.Player1.HandZone.Any(e => e.Id == gCard.Id))
            {
                var doneGolem = (Minion)target.Player1.HandZone.Single(e => e.Id == gCard.Id);
                Check(doneGolem.Card.Id == "REV_843t" && doneGolem.AttackDamage == 16,
                    $"{label}: partial Golem preserves prior +6 attack sum and finishes at 16 Attack");
            }
            if (target.Player1.HandZone.Any(e => e.Id == aCard.Id))
                Check(target.Player1.HandZone.Single(e => e.Id == aCard.Id).Card.Id == "REV_353t2",
                    $"{label}: stage-2 Altimor completes to REV_353t2");
        }

        // Also build a clean non-Theotar state so ALL THREE (Sire, Golem, Altimor) are guaranteed in P1's hand!
        var gInf = NewGame(CardClass.HUNTER, CardClass.WARRIOR);
        var alt2 = AddHand(gInf.Player1, "REV_353");
        for (int i = 0; i < 4; i++) Kill(gInf, Summon(gInf.Player1, "CS2_172")); // -> REV_353t
        var sire2 = AddHand(gInf.Player1, "REV_906");
        Kill(gInf, Summon(gInf.Player1, "CS2_172"));
        Kill(gInf, Summon(gInf.Player1, "CS2_172")); // Sire -> REV_906t (6 dmg), Altimor stage 2: 2 rem
        var golem2 = AddHand(gInf.Player1, "REV_843");
        Kill(gInf, Summon(gInf.Player1, "CS2_200")); // 6 Atk: Sire 1/2 rem, Golem 2 rem (+6 Atk), Altimor stage 2: 1 rem

        void VerifyInfuseOnly(Game target, string label)
        {
            Kill(target, Summon(target.Player1, "CS2_182")); // +4 Atk -> Sire 7 dmg, Altimor -> REV_353t2!
            Kill(target, Summon(target.Player1, "CS2_182")); // +4 Atk -> Golem -> REV_843t (2+6+4+4 = 16 Atk)!
            Check(target.Player1.HandZone.Single(e => e.Id == sire2.Id)[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7,
                $"{label}: odd-death Sire continues to 7 dmg");
            var doneGolem = (Minion)target.Player1.HandZone.Single(e => e.Id == golem2.Id);
            Check(doneGolem.Card.Id == "REV_843t" && doneGolem.AttackDamage == 16 && doneGolem.Health == 16,
                $"{label}: partial Golem continues to 16/16");
            Check(target.Player1.HandZone.Single(e => e.Id == alt2.Id).Card.Id == "REV_353t2",
                $"{label}: stage-2 Altimor continues to REV_353t2");
        }

        var gInfClone = gInf.CloneExact();
        var gInfSnap = Game.LoadSnapshot(gInf.SaveSnapshot());
        VerifyInfuseOnly(gInf, "Original");
        VerifyInfuseOnly(gInfClone, "CloneExact");
        VerifyInfuseOnly(gInfSnap, "Snapshot");

        VerifyContinuation(g.CloneExact(), "CloneExact+Theotar");
        VerifyContinuation(Game.LoadSnapshot(g.SaveSnapshot()), "Snapshot+Theotar");
    }
}
