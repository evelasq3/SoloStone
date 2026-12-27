using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class StarshipsProof
{
    private static readonly string[] All38CollectibleIds =
    {
        "GDB_100", "GDB_101", "GDB_102", "GDB_103", "GDB_104", "GDB_105", "GDB_106",
        "GDB_107", "GDB_108", "GDB_109", "GDB_110", "GDB_111", "GDB_112", "GDB_120",
        "GDB_124", "GDB_130", "GDB_340", "GDB_465", "GDB_466", "GDB_474", "GDB_476",
        "GDB_845", "GDB_856", "GDB_876",
        "SC_400", "SC_401", "SC_403", "SC_404", "SC_405", "SC_406", "SC_407", "SC_408",
        "SC_409", "SC_410", "SC_411", "SC_412", "SC_413", "SC_414"
    };

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("Starships: " + message);
    }

    private static Game NewGame(bool history = true, CardClass p1Class = CardClass.WARRIOR, CardClass p2Class = CardClass.MAGE, int seed = 1935, GenerationFormat poolFormat = GenerationFormat.Wild)
    {
        var g = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            SkipMulligan = true,
            Shuffle = false,
            History = history,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = poolFormat,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_231"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_231"), 30).ToList()
        });
        g.StartGame();
        g.Player1.BaseMana = 10;
        g.Player2.BaseMana = 10;
        return g;
    }

    private static Minion Summon(Game g, Controller owner, string cardId)
    {
        var m = (Minion)Entity.FromCard(owner, Cards.FromId(cardId));
        Generic.SummonBlock.Invoke(g, m, -1, null);
        g.DeathProcessingAndAuraUpdate();
        return m;
    }

    private static void Kill(Game g, Minion m)
    {
        m.Destroy();
        g.DeathProcessingAndAuraUpdate();
    }

    private static void LaunchViaDecision(Game g, Controller owner, Minion ship)
    {
        var decision = g.GetPendingDecisions().Single(d => d.ControllerId == owner.Id && d.Kind == DecisionKind.Options);
        var opt = decision.Options.Single(o => o.TaskType == PlayerTaskType.LAUNCH_STARSHIP && o.EntityId == ship.Id);
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { opt.OptionId }), out string err),
            "launch via decision failed: " + err);
    }

    private static void EndBothTurns(Game g)
    {
        Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end p1 turn");
        Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end p2 turn");
    }

    [GroupProof("wild-starships")]
    internal static void Run()
    {
        VerifyAll38Registered();
        VerifyBuildLaunchAndDiscounts();
        VerifyUncappedPiecesAndLaunches();
        VerifyPiecesAndSpellburst();
        VerifyExodarProtocolsAndMidChoiceSnapshot();
        VerifyGdbSynergyCards();
        VerifyTerranCardsAndJimRaynor();
        VerifyCloneSnapshotAndFairViewPrivacy();
        VerifyAstraRegressions();
        VerifyAstraPass2Regressions();
        VerifyAstraPass3Regressions();
        Console.WriteLine($"PASS wild-starships: all {All38CollectibleIds.Length} SPACE Starship cards, uncapped pieces/launches, Spellburst, GDB_905/GDB_120, clone/snapshot, fair-view & Astra pass 1-3 regressions");
    }

    private static void VerifyAll38Registered()
    {
        Check(All38CollectibleIds.Length == 38 && All38CollectibleIds.Distinct().Count() == 38, "exact 38 distinct collectible Starship IDs");
        foreach (string id in All38CollectibleIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, $"collectible card {id} must be implemented");
        }
        foreach (string token in new[] { "GDB_905", "GDB_906", "GDB_100a", "GDB_100b", "GDB_100c",
            "GDB_100t2", "GDB_100t4", "GDB_100t5", "GDB_100t6", "GDB_100t7", "GDB_100t8", "GDB_100t9", "SC_999t",
            "SC_400p", "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f", "SC_403t",
            "SC_412t", "SC_413t", "SC_414t", "GDB_124t", "GDB_124t2" })
        {
            Card card = Cards.FromId(token);
            Check(card != null && card.Implemented, $"related card {token} must be implemented");
        }
        // Class Starship tokens resolve correctly across all classes.
        Check(StarshipRules.StarshipCardFor(CardClass.WARRIOR).Id == "SC_999t", "Warrior -> Battlecruiser");
        Check(StarshipRules.StarshipCardFor(CardClass.PALADIN).Id == "SC_999t", "Paladin -> Battlecruiser");
        Check(StarshipRules.StarshipCardFor(CardClass.SHAMAN).Id == "SC_999t", "Shaman -> Battlecruiser");
        Check(StarshipRules.StarshipCardFor(CardClass.MAGE).Id == "GDB_100t2", "Mage -> Exile's Hope");
        Check(StarshipRules.StarshipCardFor(CardClass.PRIEST).Id == "GDB_100t2", "Priest -> Exile's Hope");
        Check(StarshipRules.StarshipCardFor(CardClass.DEATHKNIGHT).Id == "GDB_100t4", "DK -> Spirits' Passage");
        Check(StarshipRules.StarshipCardFor(CardClass.DEMONHUNTER).Id == "GDB_100t5", "DH -> Legion's Bane");
        Check(StarshipRules.StarshipCardFor(CardClass.DRUID).Id == "GDB_100t6", "Druid -> Celestial Archive");
        Check(StarshipRules.StarshipCardFor(CardClass.HUNTER).Id == "GDB_100t7", "Hunter -> Astral Compass");
        Check(StarshipRules.StarshipCardFor(CardClass.ROGUE).Id == "GDB_100t8", "Rogue -> Scavenger's Will");
        Check(StarshipRules.StarshipCardFor(CardClass.WARLOCK).Id == "GDB_100t9", "Warlock -> Nether's Eye");
    }

    private static void VerifyBuildLaunchAndDiscounts()
    {
        foreach (bool history in new[] { false, true })
        {
            var g = NewGame(history, CardClass.DEMONHUNTER, CardClass.MAGE);
            var p = g.Player1;

            // Silenced Starship Piece does NOT contribute.
            var silenced = Summon(g, p, "GDB_101");
            silenced.Silence();
            Kill(g, silenced);
            Check(!StarshipRules.IsBuildingStarship(p), "silenced piece must not build Starship");

            // GDB_100 (3/4 Taunt DR: 4 Armor) + GDB_105 (2/4 Rush Windfury) + GDB_101 (2/2 Divine Shield)
            var arkonite = Summon(g, p, "GDB_100");
            Kill(g, arkonite);
            Check(p.Hero.Armor == 4, "Arkonite Deathrattle gave 4 Armor");
            var ship = StarshipRules.BuildingStarship(p);
            Check(ship != null && ship.Card.Id == "GDB_100t5" && ship.IsLaunchpad && ship.Untouchable, "DH launchpad Starship created & untouchable");
            Check(ship.AttackDamage == 3 && ship.BaseHealth == 4 && ship.HasTaunt && ship.HasDeathrattle, "Arkonite stats/keywords copied");
            Check(StarshipRules.LaunchActor(ship)?.Card.Id == "GDB_905", "GDB_905 launch actor present");

            // Launchpad survives board clear (Twisting Nether) and is skipped by BoardZone.Interactable.
            Check(p.BoardZone.Interactable.Length == 0, "building Starship skipped by BoardZone.Interactable");
            var nether = Generic.DrawCard(p, Cards.FromId("CORE_EX1_312"));
            Check(g.Process(PlayCardTask.Any(p, nether)), "play Twisting Nether");
            Check(StarshipRules.BuildingStarship(p) == ship && ship.Zone == p.BoardZone, "launchpad Starship survives board wipe");

            // Add GDB_105 (Shattershard Turret: 2/4 Rush, Windfury) + GDB_101 (2/2 Divine Shield).
            Kill(g, Summon(g, p, "GDB_105"));
            Kill(g, Summon(g, p, "GDB_101"));
            Check(ship.AttackDamage == 7 && ship.BaseHealth == 10 && ship.IsRush && ship.HasWindfury && ship.HasDivineShield,
                $"combined stats/keywords: {ship.AttackDamage}/{ship.BaseHealth}");
            Check(StarshipRules.PieceCount(ship) == 3 && ship[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "3 pieces assembled");

            // Not enough mana rejects launch.
            p.BaseMana = 4; p.UsedMana = 0;
            Check(!StarshipRules.CanLaunch(p, ship) && !p.Options().OfType<LaunchStarshipTask>().Any(), "cannot launch with 4 mana");

            // SCV discounts next launch by 2 (cost 5 -> 3).
            p.BaseMana = 10; p.UsedMana = 0;
            var scv = (Minion)Generic.DrawCard(p, Cards.FromId("SC_401"));
            Check(g.Process(PlayCardTask.Any(p, scv)), "play SCV");
            Check(StarshipRules.LaunchCost(p) == 3, "SCV reduced launch cost to 3");

            // Check Kettle PowerOption structure when history is on.
            if (history)
            {
                var packet = PowerOptionsBuilder.AllOptions(g, p.Options());
                var launchOpt = packet.PowerOptionList.Single(o => o.MainOption?.EntityId == ship.Id);
                Check(launchOpt.OptionType == OptionType.POWER && launchOpt.SubOptions.Count == 1
                    && launchOpt.SubOptions[0].EntityId == StarshipRules.LaunchActor(ship).Id,
                    "PowerOption exposes GDB_905 actor as sub-option");
            }

            // Stale / wrong-controller launch rejected.
            var stale = LaunchStarshipTask.Any(p, ship);
            Check(!g.Process(LaunchStarshipTask.Any(p.Opponent, ship)), "wrong controller launch rejected");

            int manaBefore = p.RemainingMana;
            LaunchViaDecision(g, p, ship);
            Check(!ship.IsLaunchpad && !ship.Untouchable && ship.Zone == p.BoardZone, "Starship launched onto board");
            Check(p.RemainingMana == manaBefore - 3, "discounted launch cost (3) paid");
            Check(StarshipRules.LaunchCost(p) == 5, "discount cleared after paid launch");
            Check(StarshipRules.LaunchActor(ship) == null, "launch actor retired on launch");
            Check(StarshipRules.LaunchedCount(p) == 1, "1 StarshipLaunchedFact recorded");
            Check(!g.Process(stale), "stale launch task rejected");

            // Rush + Windfury: can attack 2 enemy minions on launch turn, NOT enemy hero.
            var foe1 = Summon(g, p.Opponent, "CS2_231");
            var foe2 = Summon(g, p.Opponent, "CS2_231");
            Check(p.Options().OfType<MinionAttackTask>().Any(t => t.Source == ship && t.Target == foe1), "Rush ship can attack minion");
            Check(!p.Options().OfType<MinionAttackTask>().Any(t => t.Source == ship && t.Target == p.Opponent.Hero), "Rush ship cannot hit face turn 0");
            Check(g.Process(MinionAttackTask.Any(p, ship, foe1)), "first Windfury Rush attack");
            Check(g.Process(MinionAttackTask.Any(p, ship, foe2)), "second Windfury Rush attack");

            // Arkonite Deathrattle inherited on launched Starship.
            int armorBeforeDeath = p.Hero.Armor;
            Kill(g, ship);
            Check(p.Hero.Armor == armorBeforeDeath + 4, "launched Starship triggered Arkonite Deathrattle (+4 Armor)");
        }
    }

    private static void VerifyUncappedPiecesAndLaunches()
    {
        // Uncapped pieces: 35 pieces (> 30) all stored via PayloadRules.
        var g = NewGame(false, CardClass.WARRIOR, CardClass.MAGE);
        var p = g.Player1;
        for (int i = 0; i < 35; i++)
            Kill(g, Summon(g, p, "GDB_101")); // 2/2 Divine Shield each
        var mega = StarshipRules.BuildingStarship(p);
        Check(mega != null && StarshipRules.PieceCount(mega) == 35, $"uncapped pieces: expected 35, got {StarshipRules.PieceCount(mega)}");
        Check(mega.AttackDamage == 70 && mega.BaseHealth == 70, $"35 pieces stats 70/70, got {mega.AttackDamage}/{mega.BaseHealth}");
        LaunchViaDecision(g, p, mega);
        var fact = StarshipRules.LaunchedStarships(p).Single();
        Check(fact.PieceCardIds.Split(',').Length == 35, "immutable StarshipLaunchedFact retained all 35 pieces");

        // Uncapped launches: 12 launches (> 10) in one game.
        var g2 = NewGame(false, CardClass.WARRIOR, CardClass.MAGE);
        var p2 = g2.Player1;
        for (int i = 0; i < 12; i++)
        {
            p2.BaseMana = 10; p2.UsedMana = 0;
            Kill(g2, Summon(g2, p2, "GDB_101"));
            var ship = StarshipRules.BuildingStarship(p2);
            LaunchViaDecision(g2, p2, ship);
            Kill(g2, ship);
        }
        Check(StarshipRules.LaunchedCount(p2) == 12 && StarshipRules.LaunchedStarships(p2).Length == 12,
            $"uncapped launches: expected 12, got {StarshipRules.LaunchedCount(p2)}");
    }

    private static void VerifyPiecesAndSpellburst()
    {
        // 1) GDB_103 (Sha'tari Cloakfield): Elusive + first spell each turn costs (1) less — deferred while on launchpad, active after launch!
        var g = NewGame(true, CardClass.DRUID, CardClass.MAGE);
        var p = g.Player1;
        var spellA = Generic.DrawCard(p, Cards.FromId("CS2_029")); // Fireball (4)
        var spellB = Generic.DrawCard(p, Cards.FromId("CS2_029"));
        var cloak = Summon(g, p, "GDB_103");
        g.AuraUpdate();
        Check(spellA.Cost == 3 && cloak.CantBeTargetedBySpells, "Cloakfield standalone reduces first spell by 1 & is Elusive");
        Kill(g, cloak);
        g.AuraUpdate();
        Check(spellA.Cost == 4, "Cloakfield aura does NOT apply while Starship is on launchpad");
        var ship = StarshipRules.BuildingStarship(p);
        LaunchViaDecision(g, p, ship);
        Check(ship.CantBeTargetedBySpells && spellA.Cost == 3, "launched Cloakfield Starship is Elusive and discounts first spell");
        Check(g.Process(PlayCardTask.Any(p, spellA, p.Opponent.Hero)), "cast first spell");
        Check(spellB.Cost == 4, "second spell same turn is not discounted");

        // 2) GDB_104 (Felfire Thrusters) + GDB_106 (Guiding Figure) Spellbursts:
        //    - Do NOT fire while on launchpad
        //    - BOTH fire together on first spell after launch, then clear SPELLBURST=0 so second spell does not re-fire
        g = NewGame(true, CardClass.WARLOCK, CardClass.MAGE);
        p = g.Player1;
        Kill(g, Summon(g, p, "GDB_104")); // 2/4 Spellburst: deal Attack to 2 random enemy minions
        Kill(g, Summon(g, p, "GDB_106")); // 3/2 Spellburst: trigger random friendly DR
        Kill(g, Summon(g, p, "GDB_100")); // 3/4 Taunt DR: +4 Armor (so ship has DR + 8 Attack!)
        ship = StarshipRules.BuildingStarship(p);
        Check(ship.AttackDamage == 8 && ship[GameTag.SPELLBURST] == 1, "building ship has 8 Atk and SPELLBURST=1");
        var enemy1 = Summon(g, p.Opponent, "CS2_182"); // 4/5 Yeti
        var enemy2 = Summon(g, p.Opponent, "CS2_182");
        int armorPreCast = p.Hero.Armor;
        var coin1 = Generic.DrawCard(p, Cards.FromId("GAME_005"));
        Check(g.Process(PlayCardTask.Any(p, coin1)), "cast Coin while ship on launchpad");
        Check(enemy1.Damage == 0 && enemy2.Damage == 0 && p.Hero.Armor == armorPreCast && ship[GameTag.SPELLBURST] == 1,
            "Spellburst MUST NOT fire while Starship is on launchpad");
        LaunchViaDecision(g, p, ship);
        var coin2 = Generic.DrawCard(p, Cards.FromId("GAME_005"));
        Check(g.Process(PlayCardTask.Any(p, coin2)), "cast Coin after launch");
        Check(enemy1.Zone != p.Opponent.BoardZone && enemy2.Zone != p.Opponent.BoardZone, "Felfire Thrusters Spellburst killed both 4/5 enemies (8 dmg)");
        Check(p.Hero.Armor == armorPreCast + 4, "Guiding Figure Spellburst triggered ship's Arkonite DR (+4 Armor)");
        Check(ship[GameTag.SPELLBURST] == 0, "SPELLBURST tag cleared to 0 after firing");
        var enemy3 = Summon(g, p.Opponent, "CS2_182");
        var coin3 = Generic.DrawCard(p, Cards.FromId("GAME_005"));
        Check(g.Process(PlayCardTask.Any(p, coin3)), "second spell after Spellburst spent");
        Check(enemy3.Damage == 0 && p.Hero.Armor == armorPreCast + 4, "spent Spellbursts do not fire again");

        // 3) GDB_107 (Specimen Claw) + GDB_108 (Starlight Reactor) + GDB_109 (Heart of the Legion) + GDB_110 (Felfused Battery)
        //    + GDB_111 (Biopod) + GDB_112 (Soulbound Spire)
        g = NewGame(true, CardClass.HUNTER, CardClass.MAGE);
        p = g.Player1;
        Kill(g, Summon(g, p, "GDB_107")); // 2/6 Specimen Claw
        Kill(g, Summon(g, p, "GDB_108")); // 3/3 Starlight Reactor
        Kill(g, Summon(g, p, "GDB_109")); // 3/2 Lifesteal
        Kill(g, Summon(g, p, "GDB_110")); // 2/3 Felfused Battery
        ship = StarshipRules.BuildingStarship(p);
        LaunchViaDecision(g, p, ship); // 10/14 Lifesteal
        Check(ship.HasLifeSteal, "Heart of the Legion granted Lifesteal");

        // Starlight Reactor recasts Arcane spell (CS2_023 Arcane Intellect = draw 2 -> draws 4 total, no infinite loop!)
        int handBeforeArcane = p.HandZone.Count;
        var aiSpell = Generic.DrawCard(p, Cards.FromId("CS2_023"));
        Check(g.Process(PlayCardTask.Any(p, aiSpell)), "cast Arcane Intellect with Starlight Reactor Starship");
        Check(p.HandZone.Count == handBeforeArcane + 4, $"Starlight Reactor recast Arcane Intellect (drew 4): {p.HandZone.Count - handBeforeArcane}");

        // Felfused Battery gives other friendly minions +1 Attack after attacking.
        var ally = Summon(g, p, "CS2_231"); // 1/1 Wisp
        EndBothTurns(g);
        int hpBefore = p.Hero.Health;
        p.Hero.Damage = 5;
        Check(g.Process(MinionAttackTask.Any(p, ship, p.Opponent.Hero)), "Starship attacks enemy hero");
        Check(ally.AttackDamage == 2, "Felfused Battery buffed ally +1 Attack");
        Check(p.Hero.Damage == 0, "Heart of the Legion Lifesteal healed hero");

        // Specimen Claw attacks minion played by opponent!
        Check(g.Process(EndTurnTask.Any(p)), "end p1 turn");
        var oppYeti = (Minion)Generic.DrawCard(p.Opponent, Cards.FromId("CS2_182"));
        Check(g.Process(PlayCardTask.Any(p.Opponent, oppYeti)), "opponent plays Yeti");
        Check(oppYeti.Zone != p.Opponent.BoardZone, "Specimen Claw Starship attacked and killed opponent's played Yeti");

        // GDB_111 (Biopod) + GDB_112 (Soulbound Spire) standalone & on Starship.
        g = NewGame(true, CardClass.DEATHKNIGHT, CardClass.MAGE);
        p = g.Player1;
        var biopod = Summon(g, p, "GDB_111"); // 2/2 DR: deal Attack (2) to random enemy
        Kill(g, biopod);
        Check(p.Opponent.Hero.Damage == 2, "Biopod standalone DR dealt 2 damage");
        var spire = Summon(g, p, "GDB_112"); // 2/2 DR: summon 2-cost minion
        Kill(g, spire);
        var summonedFromSpire = p.BoardZone.Interactable.Single();
        Check(summonedFromSpire.Card.Cost == 2, $"Soulbound Spire summoned 2-cost minion, got {summonedFromSpire.Card.Cost}");
        Kill(g, summonedFromSpire);
        var dkShip = StarshipRules.BuildingStarship(p); // 4/4 (Biopod + Spire)
        LaunchViaDecision(g, p, dkShip);
        int oppDmgBefore = p.Opponent.Hero.Damage;
        Kill(g, dkShip);
        Check(p.Opponent.Hero.Damage == oppDmgBefore + 4, "Biopod on 4/4 Starship dealt 4 damage");
        Check(p.BoardZone.Interactable.Any(m => m.Card.Cost == 4), "Soulbound Spire on 4/4 Starship summoned 4-cost minion");
    }

    private static void VerifyExodarProtocolsAndMidChoiceSnapshot()
    {
        // Test all 3 protocols (GDB_100a, GDB_100b, GDB_100c) + mid-choice CloneExact & SaveSnapshot!
        var g = NewGame(true, CardClass.ROGUE, CardClass.MAGE);
        var p = g.Player1;
        Kill(g, Summon(g, p, "GDB_100")); // 3/4
        Kill(g, Summon(g, p, "GDB_101")); // 2/2 -> building ship is 5/6
        var exodar = (Minion)Generic.DrawCard(p, Cards.FromId("GDB_120"));
        Check(PoweredUp.IsMet(exodar), "Exodar glows yellow while building Starship");
        p.BaseMana = 10; p.UsedMana = 0;
        Check(g.Process(PlayCardTask.Any(p, exodar)), "play The Exodar");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Exodar opened 3-Protocol choice");
        Check(p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { "GDB_100a", "GDB_100b", "GDB_100c" }),
            "Exodar offers GDB_100a, GDB_100b, GDB_100c in order");
        Check(StarshipRules.LaunchedCount(p) == 1 && !StarshipRules.IsBuildingStarship(p), "Exodar free-launched the Starship");

        // Branch 0 (CloneExact): GDB_100a Emergency Repairs -> Gain Armor equal to Health (6) twice = +12 Armor.
        var b0 = g.CloneExact(true);
        int armor0 = b0.Player1.Hero.Armor;
        var d0 = b0.GetPendingDecisions().Single();
        Check(b0.TryAnswer(new DecisionAnswer(d0.Id, d0.ControllerId, new[] { b0.Player1.Choice.Choices[0] }), out string e0), "Exodar 100a: " + e0);
        Check(b0.Player1.Hero.Armor == armor0 + 12, $"Emergency Repairs gained 12 Armor, got {b0.Player1.Hero.Armor - armor0}");

        // Branch 1 (SaveSnapshot/LoadSnapshot): GDB_100b Offensive Formation -> 5 damage split among enemies.
        var b1 = Game.LoadSnapshot(g.SaveSnapshot());
        int dmg1 = b1.Player2.Hero.Damage;
        var d1 = b1.GetPendingDecisions().Single();
        Check(b1.TryAnswer(new DecisionAnswer(d1.Id, d1.ControllerId, new[] { b1.Player1.Choice.Choices[1] }), out string e1), "Exodar 100b: " + e1);
        Check(b1.Player2.Hero.Damage == dmg1 + 5, $"Offensive Formation dealt 5 split damage, got {b1.Player2.Hero.Damage - dmg1}");

        // Branch 2 (original game): GDB_100c Crew Transport -> get copies of GDB_100 & GDB_101 at Cost 1.
        var d2 = g.GetPendingDecisions().Single();
        Check(g.TryAnswer(new DecisionAnswer(d2.Id, d2.ControllerId, new[] { p.Choice.Choices[2] }), out string e2), "Exodar 100c: " + e2);
        var addedPieces = p.HandZone.Where(x => x.Card.Id is "GDB_100" or "GDB_101").ToArray();
        Check(addedPieces.Length == 2 && addedPieces.All(x => x.Cost == 1), "Crew Transport gave both pieces at Cost 1");
    }

    private static void VerifyGdbSynergyCards()
    {
        var g = NewGame(true, CardClass.ROGUE, CardClass.MAGE);
        var p = g.Player1;

        // GDB_102 Starship Schematic (Discover Starship Piece from another class, Cost -1)
        var schematic = Generic.DrawCard(p, Cards.FromId("GDB_102"));
        Check(g.Process(PlayCardTask.Any(p, schematic)), "play Starship Schematic");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Schematic opened 3-card Discover");
        var offeredCards = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offeredCards.All(c => StarshipRules.IsStarshipPieceCard(c) && !StarshipRules.HasClass(c, CardClass.ROGUE) && c.Class != CardClass.NEUTRAL),
            "Schematic offers non-Rogue, non-Neutral Starship Pieces");
        int baseOfferCost = offeredCards[0].Cost;
        var d = g.GetPendingDecisions().Single();
        Check(g.TryAnswer(new DecisionAnswer(d.Id, d.ControllerId, new[] { p.Choice.Choices[0] }), out string err), "pick Schematic offer: " + err);
        var gotSchematic = p.HandZone.Last();
        Check(gotSchematic.Card.Id == offeredCards[0].Id && gotSchematic.Cost == Math.Max(0, baseOfferCost - 1), "Schematic piece discounted by 1");

        // GDB_876 Scrounging Shipwright
        var shipwright = (Minion)Generic.DrawCard(p, Cards.FromId("GDB_876"));
        int hcBefore = p.HandZone.Count;
        Check(g.Process(PlayCardTask.Any(p, shipwright)), "play Scrounging Shipwright");
        var gotSw = p.HandZone.Last();
        Check(p.HandZone.Count == hcBefore && StarshipRules.IsStarshipPieceCard(gotSw.Card) && !StarshipRules.HasClass(gotSw.Card, CardClass.ROGUE),
            "Scrounging Shipwright gave another-class Starship Piece");

        // GDB_124 Bad Omen (without Starship -> Objective 2 turns; with Starship -> immediate 2x 6/6)
        var omen1 = Generic.DrawCard(p, Cards.FromId("GDB_124"));
        Check(!PoweredUp.IsMet(omen1), "Bad Omen not glowing without Starship");
        Check(g.Process(PlayCardTask.Any(p, omen1)), "play Bad Omen without Starship");
        Check(p.SecretZone.Count(s => s.Card.Id == "GDB_124t") == 1, "Bad Omen installed Objective GDB_124t");
        EndBothTurns(g);
        Check(p.SecretZone.Count(s => s.Card.Id == "GDB_124t") == 1, "Bad Omen still waiting after 1 turn");
        EndBothTurns(g);
        Check(p.BoardZone.CountInteractable(m => m.Card.Id == "GDB_124t2") == 2, "Bad Omen Objective summoned two 6/6 Taunt Demons after 2 turns");

        // Now build a Starship (with GDB_466 Gravitational Displacer!)
        Kill(g, Summon(g, p, "GDB_466")); // 5/4
        var building = StarshipRules.BuildingStarship(p);
        Check(building != null, "building Rogue Starship");

        // GDB_124 with Starship -> immediate summon
        p.BaseMana = 10; p.UsedMana = 0;
        var omen2 = Generic.DrawCard(p, Cards.FromId("GDB_124"));
        Check(PoweredUp.IsMet(omen2), "Bad Omen glows while building");
        Check(g.Process(PlayCardTask.Any(p, omen2)), "play Bad Omen while building");
        Check(p.BoardZone.CountInteractable(m => m.Card.Id == "GDB_124t2") == 4, "Bad Omen immediately summoned two more 6/6s");

        // GDB_130 Crystal Welder (+2/+2 while building)
        p.BaseMana = 10; p.UsedMana = 0;
        var welder = (Minion)Generic.DrawCard(p, Cards.FromId("GDB_130"));
        Check(PoweredUp.IsMet(welder) && g.Process(PlayCardTask.Any(p, welder)), "play Crystal Welder");
        Check(welder.AttackDamage == 4 && welder.BaseHealth == 5, "Crystal Welder gained +2/+2");
        Kill(g, welder);

        // GDB_465 Barrel Roll (costs 1 while building, hits undamaged character for 5)
        var barrel = Generic.DrawCard(p, Cards.FromId("GDB_465"));
        g.AuraUpdate();
        Check(barrel.Cost == 1, $"Barrel Roll costs 1 while building, got {barrel.Cost}");
        Check(g.Process(PlayCardTask.Any(p, barrel, p.Opponent.Hero)), "play Barrel Roll at undamaged enemy hero");
        Check(p.Opponent.Hero.Damage == 5, "Barrel Roll dealt 5 damage");

        // GDB_474 Warp Drive (draw 2, cost 2 less while building)
        p.BaseMana = 10; p.UsedMana = 0;
        Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone); // 4-cost Yeti on top
        Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
        var warp = Generic.DrawCard(p, Cards.FromId("GDB_474"));
        Check(g.Process(PlayCardTask.Any(p, warp)), "play Warp Drive");
        var yetis = p.HandZone.Where(x => x.Card.Id == "CS2_182").ToArray();
        Check(yetis.Length == 2 && yetis.All(x => x.Cost == 2), "Warp Drive discounted both drawn Yetis by 2");

        // GDB_845 Laser Barrage (3 damage + neighbors while building) & GDB_476 Suffocate (destroy + random neighbor)
        p.BaseMana = 10; p.UsedMana = 0;
        while (p.HandZone.Count > 3) p.HandZone.Remove(p.HandZone.First());
        var eLeft = Summon(g, p.Opponent, "CS2_182");
        var eMid = Summon(g, p.Opponent, "CS2_182");
        var eRight = Summon(g, p.Opponent, "CS2_182");
        var laser = Generic.DrawCard(p, Cards.FromId("GDB_845"));
        Check(g.Process(PlayCardTask.Any(p, laser, eMid)), "play Laser Barrage");
        Check(eLeft.Damage == 3 && eMid.Damage == 3 && eRight.Damage == 3, "Laser Barrage hit target and both neighbors");
        var suffocate = Generic.DrawCard(p, Cards.FromId("GDB_476"));
        Check(g.Process(PlayCardTask.Any(p, suffocate, eMid)), "play Suffocate");
        Check(eMid.Zone != p.Opponent.BoardZone && p.Opponent.BoardZone.Interactable.Length == 1, "Suffocate destroyed target + 1 random neighbor");

        // GDB_856 Exarch Othaar (3 different Arcane spells, cost -2)
        p.BaseMana = 10; p.UsedMana = 0;
        while (p.HandZone.Count > 5) p.HandZone.Remove(p.HandZone.First());
        var othaar = (Minion)Generic.DrawCard(p, Cards.FromId("GDB_856"));
        int preOthaar = p.HandZone.Count;
        Check(g.Process(PlayCardTask.Any(p, othaar)), "play Exarch Othaar");
        var gainedArcane = p.HandZone.Skip(preOthaar - 1).ToArray();
        Check(gainedArcane.Length == 3 && gainedArcane.Select(x => x.Card.Id).Distinct().Count() == 3
            && gainedArcane.All(x => x.Card.Type == CardType.SPELL && x.Card[GameTag.SPELL_SCHOOL] == 1),
            "Exarch Othaar gave 3 distinct Arcane spells");

        // GDB_466 Gravitational Displacer launches -> summons copy of Starship!
        foreach (var m in p.BoardZone.Interactable.ToArray()) Kill(g, m);
        p.BaseMana = 10; p.UsedMana = 0;
        LaunchViaDecision(g, p, building);
        Check(p.BoardZone.CountInteractable(StarshipRules.IsStarship) == 2, "Gravitational Displacer summoned a copy of the Starship on launch");

        // GDB_340 Star Vulpera: can target launched enemy Starship or enemy Starship Piece, CANNOT target non-Starship or launchpad!
        Check(g.Process(EndTurnTask.Any(p)), "pass to p2");
        var vulpera = (Minion)Generic.DrawCard(p.Opponent, Cards.FromId("GDB_340"));
        var nonPiece = Summon(g, p, "CS2_231");
        var pieceTarget = Summon(g, p, "GDB_101");
        var validTargets = vulpera.ValidPlayTargets.ToArray();
        Check(validTargets.Contains(building) && validTargets.Contains(pieceTarget) && !validTargets.Contains(nonPiece),
            "Star Vulpera targets only enemy Starships and Starship Pieces");
        Check(g.Process(PlayCardTask.Any(p.Opponent, vulpera, building)), "Star Vulpera destroys enemy launched Starship");
        Check(building.Zone != p.BoardZone, "launched enemy Starship destroyed by Star Vulpera");
    }

    private static void VerifyTerranCardsAndJimRaynor()
    {
        var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE);
        var p = g.Player1;

        // Hold Hellion (SC_412), Siege Tank (SC_413), Thor (SC_414) in hand before launching.
        var hellion = Generic.DrawCard(p, Cards.FromId("SC_412"));
        var tank = Generic.DrawCard(p, Cards.FromId("SC_413"));
        var thor = Generic.DrawCard(p, Cards.FromId("SC_414"));

        // SC_403 Starport Location summons a 2/1 Starship Piece.
        var starport = (BoardObject)Generic.DrawCard(p, Cards.FromId("SC_403"));
        Check(g.Process(PlayCardTask.Any(p, starport)), "play Starport");
        var locDecision = g.GetPendingDecisions().Single();
        var locOpt = locDecision.Options.Single(o => o.TaskType == PlayerTaskType.ACTIVATE_LOCATION && o.EntityId == starport.Id);
        Check(g.TryAnswer(new DecisionAnswer(locDecision.Id, locDecision.ControllerId, new[] { locOpt.OptionId }), out string locErr), "activate Starport: " + locErr);
        Check(p.BoardZone.Interactable.Any(m => StarshipRules.IsStarshipPiece(m) && m.AttackDamage == 2 && m.BaseHealth == 1), "Starport summoned 2/1 Starship Piece");

        // SC_410 Lift Off: Draw 2 Terran cards + summon 2/1 Starship Piece.
        Entity.FromCard(p, Cards.FromId("SC_401"), zone: p.DeckZone);
        Entity.FromCard(p, Cards.FromId("SC_404"), zone: p.DeckZone);
        var liftOff = Generic.DrawCard(p, Cards.FromId("SC_410"));
        Check(g.Process(PlayCardTask.Any(p, liftOff)), "play Lift Off");
        Check(p.HandZone.Any(x => x.Card.Id == "SC_401") && p.HandZone.Any(x => x.Card.Id == "SC_404"), "Lift Off drew 2 Terran cards");

        // Assemble ALL 5 Starport pieces + Ultra-Capacitor (SC_405) + Yamato Cannon (SC_406) + Missile Pod (SC_409)!
        foreach (var existing in p.BoardZone.Interactable.ToArray()) Kill(g, existing);
        foreach (string id in new[] { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" })
            Kill(g, Summon(g, p, id));

        // SC_405 Ultra-Capacitor Battlecry
        p.BaseMana = 10; p.UsedMana = 0;
        var marineAlly = Summon(g, p, "SC_403t");
        var ultra = (Minion)Generic.DrawCard(p, Cards.FromId("SC_405"));
        Check(g.Process(PlayCardTask.Any(p, ultra)), "play Ultra-Capacitor");
        Check(ultra.AttackDamage == 2 && ultra.BaseHealth == 2, "Ultra-Capacitor gained +1/+1 for 1 other friendly minion");
        Kill(g, ultra);

        // SC_406 Yamato Cannon Battlecry
        var foeForYamato = Summon(g, p.Opponent, "CS2_182");
        var yamato = (Minion)Generic.DrawCard(p, Cards.FromId("SC_406"));
        Check(g.Process(PlayCardTask.Any(p, yamato)), "play Yamato Cannon");
        Check(foeForYamato.Zone != p.Opponent.BoardZone, "Yamato Cannon Battlecry destroyed enemy minion");
        Kill(g, yamato);

        // SC_409 Missile Pod Battlecry
        int oppDmgPrePod = p.Opponent.Hero.Damage;
        var pod = (Minion)Generic.DrawCard(p, Cards.FromId("SC_409"));
        Check(g.Process(PlayCardTask.Any(p, pod)), "play Missile Pod");
        Check(p.Opponent.Hero.Damage == oppDmgPrePod + 1, "Missile Pod Battlecry damaged enemy hero");
        Kill(g, pod);

        // SC_408 Ghost: destroy lowest-Cost card in opponent's hand while building!
        p.BaseMana = 10; p.UsedMana = 0;
        while (p.HandZone.Count > 5) p.HandZone.Remove(p.HandZone.First(x => x != hellion && x != tank && x != thor));
        while (p.Opponent.HandZone.Count > 0) p.Opponent.HandZone.Remove(p.Opponent.HandZone.First());
        var cheap = Entity.FromCard(p.Opponent, Cards.FromId("CS2_231"), zone: p.Opponent.HandZone); // 0 cost
        var expensive = Entity.FromCard(p.Opponent, Cards.FromId("CS2_182"), zone: p.Opponent.HandZone); // 4 cost
        var ghost = (Minion)Generic.DrawCard(p, Cards.FromId("SC_408"));
        Check(g.Process(PlayCardTask.Any(p, ghost)), "play Ghost while building");
        Check(!p.Opponent.HandZone.Contains(cheap) && p.Opponent.HandZone.Contains(expensive), "Ghost destroyed lowest-Cost card in opponent hand");
        Kill(g, ghost);
        Kill(g, marineAlly);

        // SC_404 Salvage the Bunker, SC_407 Lock On, SC_411 Concussive Shells (each discounts launch by 2)
        p.BaseMana = 10; p.UsedMana = 0;
        while (p.HandZone.Count > 6) p.HandZone.Remove(p.HandZone.First(x => x != hellion && x != tank && x != thor));
        var bunker = Generic.DrawCard(p, Cards.FromId("SC_404"));
        Check(g.Process(PlayCardTask.Any(p, bunker)), "play Salvage the Bunker");
        Check(p.BoardZone.CountInteractable(m => m.Card.Id == "SC_403t") == 2, "Salvage summoned 2 Marines");
        foreach (var m in p.BoardZone.Interactable.ToArray()) Kill(g, m);

        var lockTarget = Summon(g, p.Opponent, "CS2_182");
        var lockOn = Generic.DrawCard(p, Cards.FromId("SC_407"));
        Check(g.Process(PlayCardTask.Any(p, lockOn, lockTarget)), "play Lock On");
        Check(lockTarget.BaseHealth == 1, "Lock On set target Health to 1");

        var shells = Generic.DrawCard(p, Cards.FromId("SC_411"));
        int armorPreShells = p.Hero.Armor;
        Check(g.Process(PlayCardTask.Any(p, shells, p.Opponent.Hero)), "play Concussive Shells");
        Check(p.Hero.Armor == armorPreShells + 2 && StarshipRules.LaunchCost(p) == 0, "Concussive Shells +2 Armor & stacked discounts -> 0 launch cost");

        // Launch Battlecruiser! All launch effects fire AND Hellion/Siege Tank/Thor in hand transform!
        var cruiser = StarshipRules.BuildingStarship(p);
        Check(cruiser != null && cruiser.Card.Id == "SC_999t", "Warrior building Battlecruiser");
        int armorPreLaunch = p.Hero.Armor;
        LaunchViaDecision(g, p, cruiser);
        Check(p.Hero.Armor >= armorPreLaunch + 5, "Viking (SC_403ae) granted +5 Armor on launch");
        Check(p.BoardZone.CountInteractable(m => m.Card.Id == "SC_403t") >= 2, "Medivac (SC_403fe) summoned Marines on launch");
        Check(lockTarget.Zone != p.Opponent.BoardZone, "Liberator/Yamato/Missile Pod cleared enemy minion on launch");
        Check(hellion.Card.Id == "SC_412t" && tank.Card.Id == "SC_413t" && thor.Card.Id == "SC_414t",
            $"in-hand Terran upgrades transformed: {hellion.Card.Id}, {tank.Card.Id}, {thor.Card.Id}");
        Check(thor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "Thor Explosive Payload counter shows 1 launched Starship");

        // Newly drawn Hellion also transforms immediately upon entering hand!
        var lateHellion = Generic.DrawCard(p, Cards.FromId("SC_412"));
        Check(lateHellion.Card.Id == "SC_412t", "Hellion drawn after launch transforms into Hellbat");

        // Play Hellbat (SC_412t): other friendly minions have +2 Attack and Rush.
        foreach (var m in p.BoardZone.Interactable.ToArray()) Kill(g, m);
        p.BaseMana = 10; p.UsedMana = 0;
        var wisp = Summon(g, p, "CS2_231");
        Check(g.Process(PlayCardTask.Any(p, hellion)), "play Hellbat");
        Check(wisp.AttackDamage == 3 && wisp.IsRush, "Hellbat aura gave Wisp +2 Attack and Rush");

        // Play Siege Tank, Deployed (SC_413t): 10 dmg to 1/1 Wisp -> 9 excess dmg hits enemy hero!
        p.BaseMana = 10; p.UsedMana = 0;
        var enemyWisp = Summon(g, p.Opponent, "CS2_231");
        int oppDmgPreTank = p.Opponent.Hero.Damage;
        Check(g.Process(PlayCardTask.Any(p, tank)), "play Deployed Siege Tank");
        Check(enemyWisp.Zone != p.Opponent.BoardZone && p.Opponent.Hero.Damage == oppDmgPreTank + 9,
            $"Deployed Siege Tank excess damage = 9, got {p.Opponent.Hero.Damage - oppDmgPreTank}");

        // Play Thor, Explosive Payload (SC_414t): 5 dmg + 5 dmg x 1 launch = 10 dmg to lone enemy hero!
        p.BaseMana = 10; p.UsedMana = 0;
        p.Opponent.Hero.Damage = 0;
        Check(g.Process(PlayCardTask.Any(p, thor, p.Opponent.Hero)), "play Thor, Explosive Payload");
        Check(p.Opponent.Hero.Damage == 10, $"Thor dealt 5 + 5*1 = 10, got {p.Opponent.Hero.Damage}");

        // Play Jim Raynor (SC_400): relaunches Battlecruiser (does NOT increment Thor launch counter!), equips Stimpack (SC_400p)!
        foreach (var m in p.BoardZone.Interactable.ToArray()) Kill(g, m);
        p.BaseMana = 10; p.UsedMana = 0;
        int launchesPreRaynor = StarshipRules.LaunchedCount(p);
        var raynor = Generic.DrawCard(p, Cards.FromId("SC_400"));
        Check(g.Process(PlayCardTask.Any(p, raynor)), "play Jim Raynor");
        Check(p.Hero.HeroPower.Card.Id == "SC_400p", "Jim Raynor equipped Stimpack hero power");
        Check(p.BoardZone.Interactable.Any(m => m.Card.Id == "SC_999t" && m[StarshipRules.IsRelaunchedTag] == 1),
            "Jim Raynor relaunched Battlecruiser with IS_RELAUNCHED_STARSHIP=1");
        Check(StarshipRules.LaunchedCount(p) == launchesPreRaynor, "Jim Raynor relaunch does NOT count as a new launch");

        // Use Stimpack hero power (SC_400p): summons 2/2 Marine & gives Terran minions +2 Attack!
        p.BaseMana = 10; p.UsedMana = 0;
        var relaunchedShip = p.BoardZone.Interactable.First(m => m.Card.Id == "SC_999t");
        int shipAtkPreStim = relaunchedShip.AttackDamage;
        Check(g.Process(HeroPowerTask.Any(p)), "use Stimpack hero power");
        Check(relaunchedShip.AttackDamage == shipAtkPreStim + 2, "Stimpack buffed Terran Battlecruiser +2 Attack");
    }

    private static void VerifyCloneSnapshotAndFairViewPrivacy()
    {
        var g = NewGame(true, CardClass.WARLOCK, CardClass.MAGE);
        var p = g.Player1;
        Kill(g, Summon(g, p, "GDB_100"));
        Kill(g, Summon(g, p, "GDB_104"));
        var ship = StarshipRules.BuildingStarship(p);
        Check(ship != null, "building ship exists");

        // Reset FULL entity filters internal LaunchActorTag.
        var full = PowerHistoryBuilder.FullEntity(ship, reset: true);
        Check(full.Entity.Tags.Keys.All(t => !StarshipRules.IsInternalTag(t)), "FullEntity reset filters internal Starship tag");

        // CloneExact + SaveSnapshot while building!
        foreach (var resumed in new[] { g.CloneExact(true), Game.LoadSnapshot(g.SaveSnapshot()) })
        {
            var rShip = StarshipRules.BuildingStarship(resumed.Player1);
            Check(rShip != null && rShip.Id == ship.Id && StarshipRules.PieceCount(rShip) == 2, "clone/snapshot preserved building Starship and pieces");
            Check(StarshipRules.LaunchActor(rShip) != null, "clone/snapshot preserved launch actor");
            LaunchViaDecision(resumed, resumed.Player1, rShip);
            Check(StarshipRules.LaunchedCount(resumed.Player1) == 1, "cloned/snapshotted Starship launched cleanly");
        }

        // Launch, then verify CloneExact, SaveSnapshot, AND FairView projection!
        LaunchViaDecision(g, p, ship);
        var cloned = g.CloneExact(true);
        var loaded = Game.LoadSnapshot(g.SaveSnapshot());
        Check(StarshipRules.LaunchedCount(cloned.Player1) == 1 && StarshipRules.LaunchedCount(loaded.Player1) == 1,
            "post-launch clone/snapshot preserved StarshipLaunchedFact");

        // Fair-view projection for opponent: StarshipLaunchedFact stays valid & public, opponent hand/deck stay masked,
        // and assembled pieces on a board Starship stay known while hidden hand/deck payloads stay masked.
        var projected = g.HistoryFacts.ProjectForFairView(g, g.Player2.PlayerId);
        Check(projected.Query.StarshipLaunches().Count() == 1, "fair-view projection preserves public StarshipLaunchedFact");
        foreach (var stored in PayloadRules.Entries(ship, StarshipRules.PiecePayloadKey))
            Check(PayloadRules.SharedWith(stored, g.Player2.PlayerId), "board Starship assembled pieces stay visible on PLAY");
#if ENGINE_SOURCE
        var fair = HistoryFairOriginProof.FairGame(FairBotState.Create(g, g.Player2.PlayerId, 1935, DeckStyle.Control));
        Check(fair.Player1.DeckZone.All(card => card is Unknown) && fair.Player1.HandZone.All(card => card is Unknown),
            "opponent fair view keeps P1 deck and hand masked alongside Starship history");
        Check(fair.HistoryFacts.Query.StarshipLaunches().Count() == 1, "fair-view game sees launched Starship fact");
#endif
    }

    private static void VerifyAstraRegressions()
    {
        // 1. HIGH: Raynor relaunch reconstructs intrinsic stats/effects before summon callbacks (Khadgar + Hellbat + Stormwind Champion).
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 2001);
            var p = g.Player1;
            Kill(g, Summon(g, p, "SC_403a")); // 2/1 Viking
            Kill(g, Summon(g, p, "GDB_100")); // 3/4 Taunt Arkonite Defense Crystal -> 5/5 Taunt total
            var ship = StarshipRules.BuildingStarship(p);
            Check(ship != null, "relaunch regression: building ship exists");
            LaunchViaDecision(g, p, ship);
            Kill(g, ship);
            p.BaseMana = 10; p.UsedMana = 0;

            Summon(g, p, "DAL_575"); // Khadgar: doubles summoned minions
            Summon(g, p, "SC_412t"); // Hellbat: other friendly minions have +2 Attack and Rush
            Summon(g, p, "CS2_222"); // Stormwind Champion: other friendly minions have +1/+1
            var raynor = Generic.DrawCard(p, Cards.FromId("SC_400"));
            Check(g.Process(PlayCardTask.Any(p, raynor)), "play Jim Raynor with Khadgar + Hellbat + Stormwind Champion");
            var relaunched = p.BoardZone.Interactable.Where(StarshipRules.IsStarship).ToArray();
            Check(relaunched.Length == 2, $"Khadgar must duplicate completed relaunched Starship (expected 2 alive, got {relaunched.Length})");
            foreach (var r in relaunched)
            {
                Check(r.AttackDamage == 8 && r.BaseHealth == 6 && r.Health == 6,
                    $"relaunched Starship must not double-bake auras (expected 8/6, got {r.AttackDamage}/{r.BaseHealth})");
                Check(r.HasTaunt && StarshipRules.PieceCount(r) == 2 && r[StarshipRules.IsRelaunchedTag] == 1,
                    "both relaunched Starships retain Taunt, 2 pieces, and IS_RELAUNCHED_STARSHIP=1");
            }
        }

        // 2. HIGH: Soulbound Spire (GDB_112) uses match summon RandomPool (excludes forbidden Colossal minions at cost 7).
        {
            var g = NewGame(true, CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 2002);
            var p = g.Player1;
            var spire = Summon(g, p, "GDB_112");
            var pool7 = Cards.RandomPool(g, PoolDestination.Summon, spire, p).MinionsOfCost(7);
            Check(pool7.Count > 0 && pool7.All(c => c[(GameTag)2247] == 0),
                "Soulbound Spire cost-7 summon pool must exclude Colossal minions");
            for (int trial = 0; trial < 5; trial++)
            {
                var tg = NewGame(false, CardClass.DEATHKNIGHT, CardClass.MAGE, seed: 2100 + trial);
                var tp = tg.Player1;
                var sp = Summon(tg, tp, "GDB_112");
                sp.AttackDamage = 7;
                Kill(tg, sp);
                var summoned = tp.BoardZone.Interactable.FirstOrDefault(m => !StarshipRules.IsStarship(m));
                Check(summoned != null && summoned.Card.Cost == 7 && summoned.Card[(GameTag)2247] == 0,
                    $"Soulbound Spire 7-Attack DR summoned valid non-Colossal 7-cost minion (got {summoned?.Card.Id})");
            }
        }

        // 3. HIGH: Launch resets BoardEntryTurn via shared readiness initialization (losing Hellbat's Rush aura on launch turn exhausts Starship).
        {
            var g = NewGame(true, CardClass.PALADIN, CardClass.MAGE, seed: 2003);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_100")); // Turn 1: launchpad created on Turn 1
            var pad = StarshipRules.BuildingStarship(p);
            Check(pad != null, "turn-1 launchpad exists");
            Check(g.Process(EndTurnTask.Any(p)), "end P1 turn 1");
            Check(g.Process(EndTurnTask.Any(p.Opponent)), "end P2 turn 1");
            // Turn 2 (now g.Turn > pad's original creation turn)
            p.BaseMana = 10; p.UsedMana = 0;
            var enemy = Summon(g, p.Opponent, "CS2_182");
            var hellbat = Summon(g, p, "SC_412t"); // Grants Rush to other friendly minions
            LaunchViaDecision(g, p, pad);
            Check(pad.BoardEntryTurn == g.Turn, $"launch must update BoardEntryTurn to current turn {g.Turn}, got {pad.BoardEntryTurn}");
            Check(pad.IsRush && !pad.IsExhausted && pad.CanAttack, "launched Starship with Hellbat Rush aura can attack enemy minion");
            Kill(g, hellbat);
            Check(!pad.IsRush && pad.IsExhausted && !pad.CanAttack,
                "launched Starship losing Hellbat Rush on launch turn must become exhausted and unable to attack");
            Check(enemy.Zone == p.Opponent.BoardZone, "enemy untouched");
        }

        // 4. MEDIUM: Exodar's free launch clears accumulated launch discounts (while Raynor relaunch preserves them).
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 2004);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_100"));
            var scv1 = Generic.DrawCard(p, Cards.FromId("SC_401"));
            Check(g.Process(PlayCardTask.Any(p, scv1)), "play SCV before Exodar");
            Check(StarshipRules.LaunchCost(p) == 3, "SCV discounted next launch to 3");
            p.BaseMana = 10; p.UsedMana = 0;
            var exodar = Generic.DrawCard(p, Cards.FromId("GDB_120"));
            Check(g.Process(PlayCardTask.Any(p, exodar)), "play Exodar for free launch");
            var choice = g.GetPendingDecisions().Single();
            Check(g.TryAnswer(new DecisionAnswer(choice.Id, choice.ControllerId, new[] { p.Choice.Choices[0] }), out string err), "pick Exodar protocol: " + err);
            Check(p[StarshipRules.LaunchCostDiscountTag] == 0 && StarshipRules.LaunchCost(p) == 5,
                $"Exodar free launch must clear accumulated discounts (got cost {StarshipRules.LaunchCost(p)})");

            // Raynor relaunch must NOT clear discounts.
            p.BaseMana = 10; p.UsedMana = 0;
            var scv2 = Generic.DrawCard(p, Cards.FromId("SC_401"));
            Check(g.Process(PlayCardTask.Any(p, scv2)), "play SCV before Raynor");
            Check(StarshipRules.LaunchCost(p) == 3, "second SCV discounted next launch to 3");
            p.BaseMana = 10; p.UsedMana = 0;
            var raynor = Generic.DrawCard(p, Cards.FromId("SC_400"));
            Check(g.Process(PlayCardTask.Any(p, raynor)), "play Jim Raynor");
            Check(StarshipRules.LaunchCost(p) == 3, "Raynor relaunch must preserve accumulated launch discount");
        }

        // 5. MEDIUM: Deployed Siege Tank (SC_413t) follows Combustion excess damage (Divine Shield still deals excess; Immune deals 0).
        {
            var g = NewGame(true, CardClass.SHAMAN, CardClass.MAGE, seed: 2005);
            var p = g.Player1;
            var shieldTarget = Summon(g, p.Opponent, "CS2_182");
            shieldTarget.BaseHealth = 2;
            shieldTarget.HasDivineShield = true;
            int heroDmgBefore = p.Opponent.Hero.Damage;
            var tank1 = Generic.DrawCard(p, Cards.FromId("SC_413t"));
            Check(g.Process(PlayCardTask.Any(p, tank1)), "play Deployed Siege Tank vs 2-HP Divine Shield");
            Check(!shieldTarget.HasDivineShield && shieldTarget.Health == 2, "Divine Shield absorbed primary hit");
            Check(p.Opponent.Hero.Damage == heroDmgBefore + 8,
                $"Deployed Siege Tank must deal 8 excess damage through 2-HP Divine Shield, got {p.Opponent.Hero.Damage - heroDmgBefore}");

            Kill(g, shieldTarget);
            var immuneTarget = Summon(g, p.Opponent, "CS2_182");
            immuneTarget.BaseHealth = 2;
            immuneTarget.IsImmune = true;
            heroDmgBefore = p.Opponent.Hero.Damage;
            p.BaseMana = 10; p.UsedMana = 0;
            var tank2 = Generic.DrawCard(p, Cards.FromId("SC_413t"));
            Check(g.Process(PlayCardTask.Any(p, tank2)), "play Deployed Siege Tank vs Immune 2-HP minion");
            Check(p.Opponent.Hero.Damage == heroDmgBefore,
                $"Deployed Siege Tank must deal 0 excess damage against Immune target, got {p.Opponent.Hero.Damage - heroDmgBefore}");
        }

        // 6. MEDIUM: FairBotState preserves owner-known assembled Pieces (Exodar Crew Transport returns 2 in fair sim) while masking unrevealed cards.
#if ENGINE_SOURCE
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 2006);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_100"));
            Kill(g, Summon(g, p, "GDB_101"));
            while (p.HandZone.Count > 5) p.HandZone.Remove(p.HandZone.First());
            var exodar = Generic.DrawCard(p, Cards.FromId("GDB_120"));
            Entity.FromCard(p.Opponent, Cards.FromId("CS2_182"), zone: p.Opponent.HandZone);

            var ownerFair = HistoryFairOriginProof.FairGame(FairBotState.Create(g, p.PlayerId, 2006, DeckStyle.Control));
            var fairShip = StarshipRules.BuildingStarship(ownerFair.Player1);
            Check(fairShip != null && StarshipRules.PieceCount(fairShip) == 2 && StarshipRules.LaunchActor(fairShip) != null,
                $"owner FairView must preserve 2 assembled pieces and launch actor (got {StarshipRules.PieceCount(fairShip)})");
            Check(ownerFair.Player2.HandZone.All(c => c is Unknown) && ownerFair.Player2.DeckZone.All(c => c is Unknown),
                "owner FairView still masks unrevealed opponent hand and deck");

            var fairExodar = ownerFair.Player1.HandZone.Single(c => c.Id == exodar.Id);
            int fairHandPre = ownerFair.Player1.HandZone.Count;
            Check(ownerFair.Process(PlayCardTask.Any(ownerFair.Player1, fairExodar)), "play Exodar inside owner FairView");
            var fairChoice = ownerFair.GetPendingDecisions().Single();
            int crewTransportId = ownerFair.Player1.Choice.Choices.Single(id => ownerFair.IdEntityDic[id].Card.Id == "GDB_100c");
            Check(ownerFair.TryAnswer(new DecisionAnswer(fairChoice.Id, fairChoice.ControllerId, new[] { crewTransportId }), out string cerr),
                "pick Crew Transport in owner FairView: " + cerr);
            Check(ownerFair.Player1.HandZone.Count == fairHandPre - 1 + 2,
                $"Exodar Crew Transport in owner FairView must add 2 pieces (expected {fairHandPre + 1}, got {ownerFair.Player1.HandZone.Count})");
            Check(ownerFair.Player1.HandZone.Any(c => c.Card.Id == "GDB_100") && ownerFair.Player1.HandZone.Any(c => c.Card.Id == "GDB_101"),
                "Crew Transport returned GDB_100 and GDB_101 in owner FairView");

            // Bounced Starship in P1's hand via real ReturnToHandBlock: visible to P1, hidden to P2.
            var gBounce = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 2007);
            Kill(gBounce, Summon(gBounce, gBounce.Player1, "GDB_100"));
            var bShip = StarshipRules.BuildingStarship(gBounce.Player1);
            LaunchViaDecision(gBounce, gBounce.Player1, bShip);
            Check(Generic.ReturnToHandBlock(gBounce.Player1, bShip), "real ReturnToHandBlock bounced Starship");
            var p1HandFair = HistoryFairOriginProof.FairGame(FairBotState.Create(gBounce, gBounce.Player1.PlayerId, 2007, DeckStyle.Control));
            var p2HandFair = HistoryFairOriginProof.FairGame(FairBotState.Create(gBounce, gBounce.Player2.PlayerId, 2007, DeckStyle.Control));
            var p1Ship = p1HandFair.Player1.HandZone.FirstOrDefault(c => c.Id == bShip.Id) as Minion;
            Check(p1Ship != null && StarshipRules.PieceCount(p1Ship) == 1, "owner FairView keeps pieces of own bounced Starship in hand");
            Check(p2HandFair.Player1.HandZone.Where(c => c.Id != bShip.Id).All(c => c is Unknown), "opponent FairView masks P1's unrevealed hand cards");
            Check(p2HandFair.IdEntityDic.Values.Where(e => PayloadRules.IsStored(e) && e[PayloadRules.Key] == StarshipRules.PiecePayloadKey)
                .All(e => e is Unknown), "opponent FairView masks stored pieces of P1's hand Starship");
        }
#endif

        // 7, 8, 9. MEDIUM + LOW: Launchpad UNTOUCHABLE/HIDE_STATS tags, TRIGGER/EffectIndex=1/Target=0 launch blocks, and Displacer LaunchTriggerTag clear.
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 2008);
            var p = g.Player1;
            Kill(g, Summon(g, p, "SC_403a")); // Viking (STARSHIP_LAUNCH_TRIGGER = 4013)
            var ship = StarshipRules.BuildingStarship(p);
            Check(ship != null && ship[StarshipRules.LaunchpadTag] == 1
                && ship[GameTag.UNTOUCHABLE] == 1 && ship[GameTag.HIDE_STATS] == 1,
                "launchpad initializes LAUNCHPAD=1, UNTOUCHABLE=1, and HIDE_STATS=1");

            Kill(g, Summon(g, p, "GDB_466")); // Gravitational Displacer (TRIGGER_VISUAL = 32)
            Kill(g, Summon(g, p, "SC_405"));  // Ultra-Capacitor (TRIGGER_VISUAL = 32)
            Check(ship[StarshipRules.LaunchTriggerTag] == 1, "launchpad carries LaunchTriggerTag=1 before launch");

            int histBeforeLaunch = g.PowerHistory.Full.Count;
            LaunchViaDecision(g, p, ship);

            // Fix #8: client tags cleared on launch (both live state and emitted TAG_CHANGE).
            Check(ship[StarshipRules.LaunchpadTag] == 0 && ship[GameTag.UNTOUCHABLE] == 0 && ship[GameTag.HIDE_STATS] == 0,
                "launch clears LAUNCHPAD, UNTOUCHABLE, and HIDE_STATS to 0");
            var launchHistory = g.PowerHistory.Full.Skip(histBeforeLaunch).ToArray();
            Check(launchHistory.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == ship.Id && t.Tag == GameTag.UNTOUCHABLE && t.Value == 0),
                "launch publishes TAG_CHANGE clearing UNTOUCHABLE to 0");
            Check(launchHistory.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == ship.Id && t.Tag == GameTag.HIDE_STATS && t.Value == 0),
                "launch publishes TAG_CHANGE clearing HIDE_STATS to 0");

            // Fix #7: launch effects serialize as BlockType.TRIGGER, EffectIndex=1, Target=0, SubOption=-1 with correct TriggerKeyword.
            var launchBlocks = launchHistory.OfType<PowerHistoryBlockStart>()
                .Where(b => b.Source == ship.Id && b.BlockType == BlockType.TRIGGER).ToArray();
            var vikingBlock = launchBlocks.FirstOrDefault(b => b.TriggerKeyword == (int)StarshipRules.LaunchTriggerTag);
            var visualBlocks = launchBlocks.Where(b => b.TriggerKeyword == (int)GameTag.TRIGGER_VISUAL).ToArray();
            Check(vikingBlock != null && vikingBlock.EffectIndex == 1 && vikingBlock.Target == 0 && vikingBlock.Index == -1,
                $"Viking launch effect must emit TRIGGER/slot=1/target=0/sub=-1/kw=4013 (got slot={vikingBlock?.EffectIndex}, target={vikingBlock?.Target}, sub={vikingBlock?.Index})");
            Check(visualBlocks.Length == 2 && visualBlocks.All(b => b.EffectIndex == 1 && b.Target == 0 && b.Index == -1),
                $"Displacer & Ultra-Capacitor launch effects must emit TRIGGER/slot=1/target=0/sub=-1/kw=32 (got {visualBlocks.Length})");
            var badPowerBlocks = launchHistory.OfType<PowerHistoryBlockStart>()
                .Where(b => b.Source == ship.Id && b.BlockType == BlockType.POWER && b.Target != 0).ToArray();
            Check(badPowerBlocks.Length == 0, "launch effects must never serialize as POWER blocks targeting enchantments");

            // Fix #9: Gravitational Displacer copy clears spent LaunchTriggerTag.
            var ships = p.BoardZone.Interactable.Where(StarshipRules.IsStarship).ToArray();
            Check(ships.Length == 2, $"Displacer created copy of launched Starship (got {ships.Length})");
            Check(ships.All(s => s[StarshipRules.LaunchTriggerTag] == 0),
                "both original and Displacer copy must have LaunchTriggerTag=0 after launch");
        }
    }

    private static void VerifyAstraPass2Regressions()
    {
        // P2-1 (HIGH): Mixed minion + Location deaths (Twisting Nether + Starport + Arkonite Defense Crystal) must assemble Starship.
        {
            var g = NewGame(true, CardClass.WARLOCK, CardClass.MAGE, seed: 3001);
            var p = g.Player1;
            var starport = (BoardObject)Generic.DrawCard(p, Cards.FromId("SC_403"));
            Check(g.Process(PlayCardTask.Any(p, starport)), "play Starport");
            Summon(g, p, "GDB_100"); // 3/4 Taunt DR: +4 Armor, Starship Piece
            int armorBefore = p.Hero.Armor;
            p.BaseMana = 10; p.UsedMana = 0;
            var nether = Generic.DrawCard(p, Cards.FromId("EX1_312")); // Twisting Nether destroys minions & Locations
            Check(g.Process(PlayCardTask.Any(p, nether)), "cast Twisting Nether with Starport + Arkonite");
            Check(starport.Zone == p.GraveyardZone, "Twisting Nether destroyed Starport");
            Check(p.Hero.Armor == armorBefore + 4, "Arkonite Deathrattle still granted +4 Armor in mixed board death");
            var pad = StarshipRules.BuildingStarship(p);
            Check(pad != null && StarshipRules.PieceCount(pad) == 1 && pad.AttackDamage == 3 && pad.BaseHealth == 4,
                "mixed minion+Location death must assemble Arkonite into a launchpad");
        }

        // P2-2 (HIGH): FairBotState second masking pass preserves publicly known opponent Starship Pieces across PLAY/GRAVEYARD,
        // while keeping HAND owner-only and DECK masked for both viewers.
#if ENGINE_SOURCE
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 3002);
            var p1 = g.Player1;
            var p2 = g.Player2;
            Kill(g, Summon(g, p1, "GDB_100"));
            Kill(g, Summon(g, p1, "GDB_101"));
            var ship = StarshipRules.BuildingStarship(p1);
            LaunchViaDecision(g, p1, ship);

            // PLAY: both P1 (owner) and P2 (opponent) see 2 assembled pieces.
            var p1Play = HistoryFairOriginProof.FairGame(FairBotState.Create(g, p1.PlayerId, 3002, DeckStyle.Control));
            var p2Play = HistoryFairOriginProof.FairGame(FairBotState.Create(g, p2.PlayerId, 3002, DeckStyle.Control));
            Check(StarshipRules.PieceCount((Minion)p1Play.IdEntityDic[ship.Id]) == 2, "PLAY: owner FairView sees 2 pieces");
            Check(StarshipRules.PieceCount((Minion)p2Play.IdEntityDic[ship.Id]) == 2
                && StarshipRules.PieceCards((Minion)p2Play.IdEntityDic[ship.Id]).Select(c => c.Id).SequenceEqual(new[] { "GDB_100", "GDB_101" }),
                "PLAY: opponent FairView sees both publicly assembled pieces (not masked by second pass)");

            // GRAVEYARD: both P1 and P2 still see 2 assembled pieces.
            var gGrave = g.CloneExact(true);
            var graveShip = (Minion)gGrave.IdEntityDic[ship.Id];
            Kill(gGrave, graveShip);
            Check(graveShip.Zone == gGrave.Player1.GraveyardZone, "ship is in GraveyardZone");
            var p1Grave = HistoryFairOriginProof.FairGame(FairBotState.Create(gGrave, p1.PlayerId, 3002, DeckStyle.Control));
            var p2Grave = HistoryFairOriginProof.FairGame(FairBotState.Create(gGrave, p2.PlayerId, 3002, DeckStyle.Control));
            Check(StarshipRules.PieceCount((Minion)p1Grave.IdEntityDic[graveShip.Id]) == 2, "GRAVEYARD: owner FairView sees 2 pieces");
            Check(StarshipRules.PieceCount((Minion)p2Grave.IdEntityDic[graveShip.Id]) == 2, "GRAVEYARD: opponent FairView sees 2 pieces");

            // HAND (via real ReturnToHandBlock): P1 sees 2 pieces, P2 sees masked Unknown.
            var gHand = g.CloneExact(true);
            var handShip = (Minion)gHand.IdEntityDic[ship.Id];
            Check(Generic.ReturnToHandBlock(gHand.Player1, handShip), "real ReturnToHandBlock into HAND");
            var p1Hand = HistoryFairOriginProof.FairGame(FairBotState.Create(gHand, p1.PlayerId, 3002, DeckStyle.Control));
            var p2Hand = HistoryFairOriginProof.FairGame(FairBotState.Create(gHand, p2.PlayerId, 3002, DeckStyle.Control));
            Check(StarshipRules.PieceCount((Minion)p1Hand.IdEntityDic[handShip.Id]) == 2, "HAND: owner FairView sees 2 pieces");
            Check(p2Hand.Player1.HandZone.Where(c => c.Id != handShip.Id).All(c => c is Unknown)
                && p2Hand.IdEntityDic.Values.Where(e => PayloadRules.IsStored(e) && e[PayloadRules.Key] == StarshipRules.PiecePayloadKey).All(e => e is Unknown),
                "HAND: opponent FairView masks P1 unrevealed hand cards and hand Starship pieces");

            // DECK (via real ShuffleIntoDeck): both P1 and P2 mask deck Starship and its pieces.
            var gDeck = g.CloneExact(true);
            var deckShip = (Minion)gDeck.IdEntityDic[ship.Id];
            gDeck.Player1.BoardZone.Remove(deckShip);
            deckShip.Reset();
            Generic.ShuffleIntoDeck(gDeck.Player1, gDeck.Player1.Hero, deckShip);
            Check(deckShip.Zone == gDeck.Player1.DeckZone && StarshipRules.PieceCount(deckShip) == 2, "real shuffle kept intrinsic pieces on deck Starship");
            var p1Deck = HistoryFairOriginProof.FairGame(FairBotState.Create(gDeck, p1.PlayerId, 3002, DeckStyle.Control));
            var p2Deck = HistoryFairOriginProof.FairGame(FairBotState.Create(gDeck, p2.PlayerId, 3002, DeckStyle.Control));
            Check(p1Deck.IdEntityDic.Values.Where(e => PayloadRules.IsStored(e) && e[PayloadRules.Key] == StarshipRules.PiecePayloadKey).All(e => e is Unknown),
                "DECK: owner FairView masks deck Starship stored pieces");
            Check(p2Deck.IdEntityDic.Values.Where(e => PayloadRules.IsStored(e) && e[PayloadRules.Key] == StarshipRules.PiecePayloadKey).All(e => e is Unknown),
                "DECK: opponent FairView masks deck Starship stored pieces");
        }
#endif

        // P2-3 (HIGH): Real bounce (Generic.ReturnToHandBlock) preserves intrinsic 6/6, Cost 6, keywords, pieces, and replayability.
        {
            var g = NewGame(true, CardClass.WARLOCK, CardClass.MAGE, seed: 3003);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_100")); // 3/4 Taunt DR:+4 Armor, Cost 4
            Kill(g, Summon(g, p, "GDB_109")); // 3/2 Lifesteal, Cost 2 -> 6/6 Cost 6 total
            var ship = StarshipRules.BuildingStarship(p);
            LaunchViaDecision(g, p, ship);
            Check(ship.AttackDamage == 6 && ship.BaseHealth == 6 && ship.Cost == 6 && ship.HasTaunt && ship.HasLifeSteal,
                $"launched ship starts 6/6 Cost 6 (got {ship.AttackDamage}/{ship.BaseHealth} cost {ship.Cost})");

            // Apply external buff (+4/+4 Blessing of Kings) and damage before bouncing.
            p.BaseMana = 10; p.UsedMana = 0;
            var kings = Generic.DrawCard(p, Cards.FromId("CS2_092"));
            Check(g.Process(PlayCardTask.Any(p, kings, ship)), "buff Starship with Blessing of Kings");
            Generic.DamageCharFunc(p.Opponent.Hero, ship, 3, false);
            Check(ship.AttackDamage == 10 && ship.BaseHealth == 10 && ship.Damage == 3, "buffed & damaged before bounce");

            Check(Generic.ReturnToHandBlock(p, ship), "real ReturnToHandBlock bounces Starship");
            Check(ship.Zone == p.HandZone && ship.AttackDamage == 6 && ship.BaseHealth == 6 && ship.Damage == 0 && ship.Cost == 6,
                $"bounced Starship preserves intrinsic 6/6 Cost 6 (got {ship.AttackDamage}/{ship.BaseHealth} dmg={ship.Damage} cost={ship.Cost})");
            Check(ship.HasTaunt && ship.HasLifeSteal && ship.HasDeathrattle && StarshipRules.PieceCount(ship) == 2,
                "bounced Starship retains Taunt, Lifesteal, Deathrattle, and 2 stored Pieces");

            // Replay bounced Starship from hand and verify stats, cost payment, and Deathrattle.
            p.BaseMana = 10; p.UsedMana = 0;
            Check(g.Process(PlayCardTask.Any(p, ship)), "replay bounced Starship from hand");
            Check(ship.Zone == p.BoardZone && p.UsedMana == 6 && ship.AttackDamage == 6 && ship.BaseHealth == 6 && ship.HasTaunt && ship.HasLifeSteal,
                $"replayed Starship paid 6 mana and entered as 6/6 Taunt Lifesteal (used={p.UsedMana}, stats={ship.AttackDamage}/{ship.BaseHealth})");
            int armorPre = p.Hero.Armor;
            Kill(g, ship);
            Check(p.Hero.Armor == armorPre + 4, "replayed bounced Starship still triggers Arkonite Deathrattle (+4 Armor)");
        }

        // P2-4 (HIGH): Cross-family copies — Faceless Manipulator (EX1_564), Molten Reflection (UNG_948), and Mirage Caller (UNG_022).
        {
            // Part A: Faceless Manipulator (Battlecry) preserves Cost, Aura (Elusive Sha'tari Cloakfield), and LIVE Spellburst.
            var g = NewGame(true, CardClass.MAGE, CardClass.MAGE, seed: 3004);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_104")); // Felfire Thrusters (2/4 Spellburst, Cost 3)
            Kill(g, Summon(g, p, "GDB_103")); // Sha'tari Cloakfield (2/2 Elusive Aura: first spell -2, Cost 2) -> 4/6 Cost 5
            var ship = StarshipRules.BuildingStarship(p);
            LaunchViaDecision(g, p, ship);
            Check(ship.Cost == 5 && ship[GameTag.SPELLBURST] == 1, "original ship is Cost 5 with live Spellburst");

            p.BaseMana = 10; p.UsedMana = 0;
            var faceless = (Minion)Generic.DrawCard(p, Cards.FromId("EX1_564"));
            Check(g.Process(PlayCardTask.Any(p, faceless, ship)), "play Faceless Manipulator targeting Starship");
            Check(faceless.Card.Id == ship.Card.Id && faceless.Cost == 5 && faceless[GameTag.SPELLBURST] == 1
                && StarshipRules.PieceCount(faceless) == 2,
                $"Faceless copy preserves Cost 5, live Spellburst, and 2 pieces (cost={faceless.Cost}, sb={faceless[GameTag.SPELLBURST]})");
            Check(faceless.AppliedEnchantments.Any(e => e.Card.Id == "GDB_103e" && e.OngoingEffect != null)
                && faceless.AppliedEnchantments.Any(e => e.Card.Id == "GDB_104e" && e[GameTag.SPELLBURST] == 1),
                "Faceless copy has live Sha'tari Cloakfield aura and live Felfire Thrusters Spellburst");

            // Spend Spellburst on original + Faceless by casting Coin (Felfire hits enemy minions), then copy the SPENT Starship with Faceless.
            p.BaseMana = 10; p.UsedMana = 0;
            var enemyDummy = Summon(g, p.Opponent, "CS2_182");
            enemyDummy.BaseHealth = 20;
            int dummyDmgPreCoin = enemyDummy.Damage;
            var coin = Generic.DrawCard(p, Cards.FromId("GAME_005"));
            Check(g.Process(PlayCardTask.Any(p, coin)), "cast Coin to trigger Spellburst on original + Faceless");
            int expectedSpellburstDmg = ship.AttackDamage * 2;
            Check(enemyDummy.Damage == dummyDmgPreCoin + expectedSpellburstDmg,
                $"both original and Faceless fired {ship.AttackDamage}-dmg Felfire Spellburst (+{expectedSpellburstDmg} total, got {enemyDummy.Damage - dummyDmgPreCoin})");
            Check(ship[GameTag.SPELLBURST] == 0 && faceless[GameTag.SPELLBURST] == 0, "both Spellbursts are now spent");

            p.BaseMana = 10; p.UsedMana = 0;
            var spentFaceless = (Minion)Generic.DrawCard(p, Cards.FromId("EX1_564"));
            Check(g.Process(PlayCardTask.Any(p, spentFaceless, ship)), "Faceless copies SPENT Starship");
            Check(spentFaceless.Cost == 5 && spentFaceless[GameTag.SPELLBURST] == 0
                && spentFaceless.AppliedEnchantments.All(e => e[GameTag.SPELLBURST] == 0),
                "Faceless copy of spent Starship stays spent with Cost 5 and no Spellburst icon");
            // Cast a second Coin and verify spent Faceless does NOT fire Spellburst.
            int dummyDmgPostSpent = enemyDummy.Damage;
            Check(g.Process(PlayCardTask.Any(p, Generic.DrawCard(p, Cards.FromId("GAME_005")))), "cast second Coin after spent Faceless");
            Check(enemyDummy.Damage == dummyDmgPostSpent, "spent Faceless copy must NOT fire Spellburst");

            // Part A2: Molten Reflection (spell copier -> non-Elusive Starship with Felfire Spellburst + Specimen Claw Trigger)
            // preserves Cost, live Trigger, and live/spent Spellburst state cleanly.
            var gMolten = NewGame(true, CardClass.MAGE, CardClass.MAGE, seed: 3005);
            var pm = gMolten.Player1;
            Kill(gMolten, Summon(gMolten, pm, "GDB_104")); // Felfire Thrusters (Spellburst, Cost 3)
            Kill(gMolten, Summon(gMolten, pm, "GDB_107")); // Specimen Claw (Trigger, Cost 3) -> Cost 6
            var mShip = StarshipRules.BuildingStarship(pm);
            LaunchViaDecision(gMolten, pm, mShip);
            pm.BaseMana = 10; pm.UsedMana = 0;
            var molten = Generic.DrawCard(pm, Cards.FromId("UNG_948"));
            Check(gMolten.Process(PlayCardTask.Any(pm, molten, mShip)), "cast Molten Reflection on non-Elusive Starship");
            var mCopy = pm.BoardZone.Interactable.Single(m => StarshipRules.IsStarship(m) && m != mShip);
            Check(mCopy.Cost == 6 && StarshipRules.PieceCount(mCopy) == 2
                && mCopy.AppliedEnchantments.Any(e => e.Card.Id == "GDB_107e" && e.ActivatedTrigger != null),
                $"Molten Reflection copy preserves Cost 6, 2 pieces, and active Specimen Claw trigger (cost={mCopy.Cost})");
            bool mCopyLive = mCopy.AppliedEnchantments.Any(e => e.Card.Id == "GDB_104e" && e[GameTag.SPELLBURST] == 1);
            Check((mCopy[GameTag.SPELLBURST] == 1) == mCopyLive,
                "Molten Reflection copy Spellburst icon strictly matches its attachment live/spent state");
            // Cast Coin if mCopy still has live Spellburst so mShip is definitely spent, then cast a second Molten Reflection on spent mShip!
            Check(mShip[GameTag.SPELLBURST] == 0, "original mShip Spellburst spent by casting Molten Reflection");
            pm.BaseMana = 10; pm.UsedMana = 0;
            var spentMolten = Generic.DrawCard(pm, Cards.FromId("UNG_948"));
            Check(gMolten.Process(PlayCardTask.Any(pm, spentMolten, mShip)), "Molten Reflection copies SPENT Starship");
            var spentMoltenCopy = pm.BoardZone.Interactable.Last(m => StarshipRules.IsStarship(m) && m != mShip && m != mCopy);
            Check(spentMoltenCopy.Cost == 6 && spentMoltenCopy[GameTag.SPELLBURST] == 0
                && spentMoltenCopy.AppliedEnchantments.All(e => e[GameTag.SPELLBURST] == 0),
                "Molten Reflection copy of spent Starship stays spent with Cost 6 and no Spellburst icon");

            // Part B: Mirage Caller (UNG_022) summons 1/1 copy preserving Rush, Windfury, Divine Shield, Lifesteal, Cost & pieces.
            var gMirage = NewGame(true, CardClass.PRIEST, CardClass.MAGE, seed: 3006);
            var pp = gMirage.Player1;
            Kill(gMirage, Summon(gMirage, pp, "GDB_105")); // Shattershard Turret (3/4 Rush, Windfury, Cost 3)
            Kill(gMirage, Summon(gMirage, pp, "GDB_101")); // Dimensional Core (1/4 Divine Shield, Cost 2)
            Kill(gMirage, Summon(gMirage, pp, "GDB_109")); // Heart of the Legion (1/4 Lifesteal, Cost 2) -> Cost 7
            var mirageTarget = StarshipRules.BuildingStarship(pp);
            LaunchViaDecision(gMirage, pp, mirageTarget);
            pp.BaseMana = 10; pp.UsedMana = 0;
            var mirageCaller = (Minion)Generic.DrawCard(pp, Cards.FromId("UNG_022"));
            Check(gMirage.Process(PlayCardTask.Any(pp, mirageCaller, mirageTarget)), "play Mirage Caller targeting Starship");
            var mirageCopy = pp.BoardZone.Interactable.Single(m => StarshipRules.IsStarship(m) && m != mirageTarget);
            Check(mirageCopy.AttackDamage == 1 && mirageCopy.BaseHealth == 1 && mirageCopy.Cost == 7 && StarshipRules.PieceCount(mirageCopy) == 3,
                $"Mirage Caller copy must be 1/1 Cost 7 with 3 pieces (got {mirageCopy.AttackDamage}/{mirageCopy.BaseHealth} cost={mirageCopy.Cost} pieces={StarshipRules.PieceCount(mirageCopy)})");
            Check(mirageCopy.IsRush && mirageCopy.HasWindfury && mirageCopy.HasDivineShield && mirageCopy.HasLifeSteal,
                $"Mirage Caller copy must retain Rush/Windfury/DivineShield/Lifesteal (R={mirageCopy.IsRush},W={mirageCopy.HasWindfury},DS={mirageCopy.HasDivineShield},LS={mirageCopy.HasLifeSteal})");
        }

        // P2-5 (MEDIUM): Launchpad creation must NOT trigger Sword of Justice (EX1_366) or Knife Juggler (NEW1_019).
        {
            var g = NewGame(true, CardClass.PALADIN, CardClass.MAGE, seed: 3007);
            var p = g.Player1;
            var soj = Generic.DrawCard(p, Cards.FromId("EX1_366")); // Sword of Justice (1/5)
            Check(g.Process(PlayCardTask.Any(p, soj)), "equip Sword of Justice");
            var juggler = Summon(g, p, "NEW1_019"); // Knife Juggler
            int jugglerDur = p.Hero.Weapon.Durability; // 4 after juggler summon
            var piece = Summon(g, p, "GDB_100"); // 3/4 -> buffed to 4/5 by SoJ, durability -> 3
            int durBeforeDeath = p.Hero.Weapon.Durability;
            int oppDmgBeforeDeath = p.Opponent.Hero.Damage;
            Check(juggler.Zone == p.BoardZone && durBeforeDeath == jugglerDur - 1, "SoJ triggered on ordinary minion summons before death");

            Kill(g, piece); // Assembles launchpad (should NOT fire SoJ or Knife Juggler!)
            var pad = StarshipRules.BuildingStarship(p);
            Check(pad != null && pad.AttackDamage == 3 && pad.BaseHealth == 4,
                $"launchpad must stay unbuffed 3/4 (got {pad?.AttackDamage}/{pad?.BaseHealth})");
            Check(p.Hero.Weapon.Durability == durBeforeDeath,
                $"Sword of Justice must not lose durability on launchpad creation (expected {durBeforeDeath}, got {p.Hero.Weapon.Durability})");
            Check(p.Opponent.Hero.Damage == oppDmgBeforeDeath,
                $"Knife Juggler must not trigger on launchpad creation (expected dmg {oppDmgBeforeDeath}, got {p.Opponent.Hero.Damage})");
        }

        // P2-6 (MEDIUM): Restricted generation pools (Standard/Classic) must NOT be bypassed via Cards.All by Othaar, Schematic, or Shipwright.
        {
            var gStd = NewGame(true, CardClass.ROGUE, CardClass.MAGE, seed: 3008, poolFormat: GenerationFormat.Standard);
            var ps = gStd.Player1;
            Kill(gStd, Summon(gStd, ps, "GDB_100")); // Build a Starship so Othaar is active

            // Standard pool has 0 SPACE Starship pieces -> Schematic opens no choice and Shipwright adds no card.
            int handPre = ps.HandZone.Count;
            var shipwright = (Minion)Generic.DrawCard(ps, Cards.FromId("GDB_876"));
            Check(gStd.Process(PlayCardTask.Any(ps, shipwright)), "play Scrounging Shipwright under Standard pool");
            Check(ps.HandZone.Count == handPre, "Scrounging Shipwright respects Standard pool (adds 0 Wild SPACE pieces)");

            var schematic = Generic.DrawCard(ps, Cards.FromId("GDB_102"));
            Check(gStd.Process(PlayCardTask.Any(ps, schematic)), "play Starship Schematic under Standard pool");
            Check(ps.Choice == null && ps.HandZone.Count == handPre, "Starship Schematic respects Standard pool (no Wild SPACE offers)");

            // Exarch Othaar under Standard pool only pulls Arcane spells that exist in the Standard hand pool (never Wild-only fallback).
            var stdArcanePool = Cards.RandomPool(gStd, PoolDestination.Hand, ps.Hero, ps).All
                .Where(x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == 1).Select(x => x.Id).ToHashSet();
            ps.BaseMana = 10; ps.UsedMana = 0;
            while (ps.HandZone.Count > 5) ps.HandZone.Remove(ps.HandZone.First());
            int othaarPre = ps.HandZone.Count;
            var othaar = (Minion)Generic.DrawCard(ps, Cards.FromId("GDB_856"));
            Check(gStd.Process(PlayCardTask.Any(ps, othaar)), "play Exarch Othaar under Standard pool");
            var addedArcane = ps.HandZone.Skip(othaarPre).ToArray();
            Check(addedArcane.Length == Math.Min(3, stdArcanePool.Count) && addedArcane.All(x => stdArcanePool.Contains(x.Card.Id)),
                "Exarch Othaar pulls exclusively from pinned match RandomPool (no Cards.All bypass)");
        }

        // P2-7 (LOW): Raynor relaunch registers a Rush Starship in game.RushMinions exactly once (no duplicate entries).
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 3009);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_105")); // Shattershard Turret (3/4 Rush, Windfury)
            var ship = StarshipRules.BuildingStarship(p);
            LaunchViaDecision(g, p, ship);
            Kill(g, ship);
            p.BaseMana = 10; p.UsedMana = 0;
            var raynor = Generic.DrawCard(p, Cards.FromId("SC_400"));
            Check(g.Process(PlayCardTask.Any(p, raynor)), "play Jim Raynor to relaunch Rush Starship");
            var relaunched = p.BoardZone.Interactable.Single(StarshipRules.IsStarship);
            int rushEntries = g.RushMinions.Count(id => id == relaunched.Id);
            Check(relaunched.IsRush && relaunched.AttackableByRush && !relaunched.IsExhausted && rushEntries == 1,
                $"Raynor relaunched Rush Starship must appear exactly once in RushMinions (got {rushEntries})");
        }
    }

    private static void VerifyAstraPass3Regressions()
    {
        // P3-1 (HIGH): Non-board SummonCopyTask copies (Hand: Eureka!, Deck: Zerek's Cloning Gallery, Graveyard: Hadronox)
        // must reconstruct assembled Starship stats, cost, keywords, pieces, and piece effects.
        {
            // Hand copy via Eureka! (BOT_099)
            var gHand = NewGame(true, CardClass.SHAMAN, CardClass.MAGE, seed: 4001);
            var ph = gHand.Player1;
            Kill(gHand, Summon(gHand, ph, "GDB_100")); // 3/4 Taunt DR:+4 Armor, Cost 4
            Kill(gHand, Summon(gHand, ph, "GDB_109")); // 3/2 Lifesteal, Cost 2 -> 6/6 Cost 6
            var hShip = StarshipRules.BuildingStarship(ph);
            LaunchViaDecision(gHand, ph, hShip);
            while (ph.HandZone.Count > 0) ph.HandZone.Remove(ph.HandZone.First());
            Check(Generic.ReturnToHandBlock(ph, hShip), "bounce Starship to hand for Eureka!");
            ph.BaseMana = 10; ph.UsedMana = 0;
            var eureka = Generic.DrawCard(ph, Cards.FromId("BOT_099"));
            Check(gHand.Process(PlayCardTask.Any(ph, eureka)), "cast Eureka! on hand Starship");
            var eurekaCopy = ph.BoardZone.Interactable.Single(StarshipRules.IsStarship);
            Check(eurekaCopy.AttackDamage == 6 && eurekaCopy.BaseHealth == 6 && eurekaCopy.Cost == 6
                && eurekaCopy.HasTaunt && eurekaCopy.HasLifeSteal && eurekaCopy.HasDeathrattle
                && StarshipRules.PieceCount(eurekaCopy) == 2,
                $"Eureka! hand copy must be 6/6 Cost 6 Taunt/Lifesteal/DR with 2 pieces (got {eurekaCopy.AttackDamage}/{eurekaCopy.BaseHealth} cost={eurekaCopy.Cost} pieces={StarshipRules.PieceCount(eurekaCopy)})");
            int armorPre = ph.Hero.Armor;
            Kill(gHand, eurekaCopy);
            Check(ph.Hero.Armor == armorPre + 4, "Eureka! hand copy fires Arkonite Deathrattle (+4 Armor)");

            // Deck copy via Zerek's Cloning Gallery (BOT_567)
            var gDeck = NewGame(true, CardClass.PRIEST, CardClass.MAGE, seed: 4002);
            var pd = gDeck.Player1;
            Kill(gDeck, Summon(gDeck, pd, "GDB_100")); // 3/4 Taunt DR:+4 Armor, Cost 4
            Kill(gDeck, Summon(gDeck, pd, "GDB_109")); // 3/2 Lifesteal, Cost 2 -> 6/6 Cost 6
            var dShip = StarshipRules.BuildingStarship(pd);
            LaunchViaDecision(gDeck, pd, dShip);
            while (pd.DeckZone.Count > 0) pd.DeckZone.Remove(pd.DeckZone.First());
            pd.BoardZone.Remove(dShip);
            dShip.Reset();
            Generic.ShuffleIntoDeck(pd, pd.Hero, dShip);
            pd.BaseMana = 10; pd.UsedMana = 0;
            var gallery = Generic.DrawCard(pd, Cards.FromId("BOT_567"));
            Check(gDeck.Process(PlayCardTask.Any(pd, gallery)), "cast Zerek's Cloning Gallery on deck Starship");
            var galleryCopy = pd.BoardZone.Interactable.Single(StarshipRules.IsStarship);
            Check(galleryCopy.AttackDamage == 1 && galleryCopy.BaseHealth == 1 && galleryCopy.Cost == 6
                && galleryCopy.HasTaunt && galleryCopy.HasLifeSteal && galleryCopy.HasDeathrattle
                && StarshipRules.PieceCount(galleryCopy) == 2,
                $"Cloning Gallery deck copy must be 1/1 Cost 6 Taunt/Lifesteal/DR with 2 pieces (got {galleryCopy.AttackDamage}/{galleryCopy.BaseHealth} cost={galleryCopy.Cost} pieces={StarshipRules.PieceCount(galleryCopy)})");
            int galleryArmorPre = pd.Hero.Armor;
            Kill(gDeck, galleryCopy);
            Check(pd.Hero.Armor == galleryArmorPre + 4, "Cloning Gallery deck copy fires Arkonite Deathrattle (+4 Armor)");

            // Graveyard resummon via Hadronox (ICC_835)
            var gGrave = NewGame(true, CardClass.DRUID, CardClass.MAGE, seed: 4003);
            var pg = gGrave.Player1;
            Kill(gGrave, Summon(gGrave, pg, "GDB_100")); // 3/4 Taunt DR:+4 Armor, Cost 4
            Kill(gGrave, Summon(gGrave, pg, "GDB_109")); // 3/2 Lifesteal, Cost 2 -> 6/6 Cost 6
            var gShip = StarshipRules.BuildingStarship(pg);
            LaunchViaDecision(gGrave, pg, gShip);
            Kill(gGrave, gShip);
            Check(gShip.Zone == pg.GraveyardZone && gShip.HasTaunt, "dead Taunt Starship is in Graveyard");
            var hadronox = Summon(gGrave, pg, "ICC_835");
            Kill(gGrave, hadronox);
            var resummoned = pg.BoardZone.Interactable.Single(StarshipRules.IsStarship);
            Check(resummoned.AttackDamage == 6 && resummoned.BaseHealth == 6 && resummoned.Cost == 6
                && resummoned.HasTaunt && resummoned.HasLifeSteal && resummoned.HasDeathrattle
                && StarshipRules.PieceCount(resummoned) == 2,
                $"Hadronox graveyard copy must be 6/6 Cost 6 Taunt/Lifesteal/DR with 2 pieces (got {resummoned.AttackDamage}/{resummoned.BaseHealth} cost={resummoned.Cost} pieces={StarshipRules.PieceCount(resummoned)})");
            int graveArmorPre = pg.Hero.Armor;
            Kill(gGrave, resummoned);
            Check(pg.Hero.Armor == graveArmorPre + 4, "Hadronox graveyard copy fires Arkonite Deathrattle (+4 Armor)");
        }

        // P3-2 (MEDIUM): Transforming a Starship (Polymorph -> Sheep) clears ELITE, piece count, alternate text,
        // relaunch, and Spellburst overrides so non-Legendary replacement identity and Reincarnate targeting work.
        {
            var g = NewGame(true, CardClass.WARRIOR, CardClass.MAGE, seed: 4004);
            var p = g.Player1;
            Kill(g, Summon(g, p, "GDB_100")); // Taunt
            Kill(g, Summon(g, p, "GDB_104")); // Spellburst
            var ship = StarshipRules.BuildingStarship(p);
            LaunchViaDecision(g, p, ship);
            Kill(g, ship);
            p.BaseMana = 10; p.UsedMana = 0;
            Check(g.Process(PlayCardTask.Any(p, Generic.DrawCard(p, Cards.FromId("SC_400")))), "play Raynor to get IS_RELAUNCHED_STARSHIP=1");
            var target = p.BoardZone.Interactable.Single(StarshipRules.IsStarship);
            Check(Entity.IsLegendary(target) && target[StarshipRules.IsRelaunchedTag] == 1
                && target[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && target[GameTag.USE_ALTERNATE_CARD_TEXT] == 1
                && target[GameTag.SPELLBURST] == 1,
                "relaunched Starship carries ELITE, relaunch, script count, alternate text, and Spellburst before Polymorph");

            p.BaseMana = 10; p.UsedMana = 0;
            var poly = Generic.DrawCard(p, Cards.FromId("CS2_022")); // Polymorph -> 1/1 Sheep (CS2_tk1)
            Check(g.Process(PlayCardTask.Any(p, poly, target)), "cast Polymorph on relaunched Starship");
            Check(target.Card.Id == "CS2_tk1" && !Entity.IsLegendary(target) && target[GameTag.ELITE] == 0,
                $"Polymorphed Starship must be non-Legendary Sheep (card={target.Card.Id}, elite={target[GameTag.ELITE]})");
            Check(target[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0 && target[GameTag.USE_ALTERNATE_CARD_TEXT] == 0
                && target[StarshipRules.IsRelaunchedTag] == 0 && target[GameTag.SPELLBURST] == 0
                && StarshipRules.PieceCount(target) == 0,
                "Polymorph cleared piece count, alternate text, relaunch, Spellburst, and stored payloads");

            // Reincarnate (FP1_025) rejects Legendary targets (!Entity.IsLegendary) and must now accept the Sheep.
            p.BaseMana = 10; p.UsedMana = 0;
            var reincarnate = Generic.DrawCard(p, Cards.FromId("FP1_025"));
            Check(reincarnate.ValidPlayTargets.Contains(target), "Reincarnate must be able to target Polymorphed Sheep");
            Check(g.Process(PlayCardTask.Any(p, reincarnate, target)), "cast Reincarnate on Polymorphed Sheep");
            Check(p.BoardZone.Interactable.Any(m => m.Card.Id == "CS2_tk1" && !Entity.IsLegendary(m)),
                "Reincarnated Sheep stays a non-Legendary Sheep");
        }
    }
}
