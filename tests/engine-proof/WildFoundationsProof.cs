using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class WildFoundationsProof
{
    private static int _frenzyCalls;
    private static int _hkCalls;

    private static void OnTestFrenzy(Game game, Controller controller, Minion minion, int dealt)
    {
        _frenzyCalls++;
        minion.AttackDamage += dealt;
    }

    private static void OnTestHonorableKill(Game game, Controller controller, IPlayable source, ICharacter target)
    {
        _hkCalls++;
        if (source is Minion m) m.BaseHealth += 1;
        else if (source is Weapon w) w.AttackDamage += 1;
    }

    private static bool ControlsAnyFriendly(IPlayable card) => card.Controller.BoardZone.Any();

    [GroupProof("wild-foundations")]
    internal static void Run()
    {
        TestFrenzy();
        TestHonorableKill();
        TestMiniaturizeLinksAndPlay();
        TestStayInHand();
        TestKeptCostTransform();
        TestDiscoverTiming();
        TestPoweredAim();
        TestSecretRules();
        TestHistoryDiscardVsBurnAndOwnerTurns();
        TestSnapshotAndCloneRoundTrip();
        Console.WriteLine("PASS wild-foundations");
    }

    private static Game NewGame()
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = CardClass.WARRIOR,
            Player2HeroClass = CardClass.MAGE,
            FillDecks = false,
            Shuffle = false,
            History = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
        });
        game.StartGame();
        game.Player1.Choice = null;
        game.Player2.Choice = null;
        game.State = State.RUNNING;
        game.CurrentPlayer = game.Player1;
        game.Player1.BaseMana = 10;
        game.Player1.TemporaryMana = 0;
        game.Player1.UsedMana = 0;
        return game;
    }

    private static void TestFrenzy()
    {
        _frenzyCalls = 0;
        var card = Cards.FromId("CS2_182"); // Chillwind Yeti (4/5)
        using (FrenzyRules.RegisterScopedForTest(card, OnTestFrenzy))
        {
            var game = NewGame();
            var m = (Minion)Entity.FromCard(game.Player1, card, new EntityData { [FrenzyRules.FrenzyTag] = 1 }, game.Player1.BoardZone);
            Check(FrenzyRules.HasUnspent(m), "Frenzy minion starts unspent");
            m.TakeDamage(game.Player2.Hero, 2);
            Check(_frenzyCalls == 1 && !FrenzyRules.HasUnspent(m) && m.AttackDamage == 6,
                "Frenzy fires once on non-lethal positive damage and clears tag 1637");
            m.TakeDamage(game.Player2.Hero, 1);
            Check(_frenzyCalls == 1, "Frenzy does not fire a second time");

            // Fatal damage must not fire Frenzy.
            var m2 = (Minion)Entity.FromCard(game.Player1, card, new EntityData { [FrenzyRules.FrenzyTag] = 1 }, game.Player1.BoardZone);
            m2.TakeDamage(game.Player2.Hero, 5);
            Check(_frenzyCalls == 1, "Frenzy does not fire on lethal damage");

            // Silenced minion must not fire Frenzy.
            var m3 = (Minion)Entity.FromCard(game.Player1, card, new EntityData { [FrenzyRules.FrenzyTag] = 1 }, game.Player1.BoardZone);
            m3.Silence();
            m3.TakeDamage(game.Player2.Hero, 1);
            Check(_frenzyCalls == 1, "Frenzy does not fire when silenced");

            // Transforming a spent Frenzy minion into a fresh Frenzy minion restores tag 1637.
            var bar020 = Cards.FromId("BAR_020"); // carries FRENZY=1 in facts
            var transformed = (Minion)Generic.ChangeEntityBlock(game.Player1, m, bar020, true);
            Check(FrenzyRules.HasUnspent(transformed), "Transforming a spent Frenzy minion into a Frenzy card restores tag 1637");

            // Board-to-board copy of a spent Frenzy minion preserves spent state.
            transformed.TakeDamage(game.Player2.Hero, 1);
            Check(!FrenzyRules.HasUnspent(transformed), "BAR_020 spends Frenzy after surviving damage");
            var boardCopy = (Minion)Generic.Copy(game.Player1, game.Player1.Hero, transformed, Zone.PLAY);
            Check(boardCopy != null && !FrenzyRules.HasUnspent(boardCopy),
                "Board-to-board copy preserves spent Frenzy state");
        }
    }

    private static void TestHonorableKill()
    {
        _hkCalls = 0;
        var attackerCard = Cards.FromId("CS2_182");
        var weaponCard = Cards.FromId("CS2_106"); // Fiery War Axe
        using (HonorableKillRules.RegisterScopedForTest(attackerCard, OnTestHonorableKill))
        using (HonorableKillRules.RegisterScopedForTest(weaponCard, OnTestHonorableKill))
        {
            var game = NewGame();
            var attacker = (Minion)Entity.FromCard(game.Player1, attackerCard,
                new EntityData { [HonorableKillRules.HonorableKillTag] = 1 }, game.Player1.BoardZone);
            var targetExact = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone); // 3/2
            targetExact.TakeDamage(attacker, 2);
            Check(_hkCalls == 1 && attacker.BaseHealth == 6, "Honorable Kill fires on exact lethal damage");

            var targetOverkill = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone);
            targetOverkill.TakeDamage(attacker, 3);
            Check(_hkCalls == 1, "Honorable Kill does not fire on overkill damage");

            var targetShield = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"),
                new EntityData { [GameTag.DIVINE_SHIELD] = 1 }, game.Player2.BoardZone);
            targetShield.TakeDamage(attacker, 2);
            Check(_hkCalls == 1, "Honorable Kill does not fire on Divine Shield pop");

            var targetNonLethal = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone);
            targetNonLethal.TakeDamage(attacker, 1);
            Check(_hkCalls == 1, "Honorable Kill does not fire on non-lethal damage");

            // Opponent's turn must NOT fire Honorable Kill.
            game.CurrentPlayer = game.Player2;
            var targetOffTurn = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone);
            targetOffTurn.TakeDamage(attacker, 2);
            Check(_hkCalls == 1, "Honorable Kill does not fire on opponent's turn");

            // Weapon Honorable Kill during combat on active player's turn DOES fire.
            game.CurrentPlayer = game.Player1;
            var weapon = (Weapon)Entity.FromCard(game.Player1, weaponCard,
                new EntityData { [HonorableKillRules.HonorableKillTag] = 1 });
            game.Player1.Hero.Weapon = weapon;
            // Non-combat hero-sourced hit must NOT credit the equipped weapon.
            var targetNonCombat = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone);
            targetNonCombat.TakeDamage(game.Player1.Hero, 2, combat: false);
            Check(_hkCalls == 1, "Honorable Kill does not credit equipped weapon on noncombat damage");
            var targetWeapon = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_172"), null, game.Player2.BoardZone);
            targetWeapon.TakeDamage(game.Player1.Hero, 2, combat: true);
            Check(_hkCalls == 2 && weapon.AttackDamage == weaponCard.ATK + 1,
                "Honorable Kill fires for equipped weapon on exact combat lethal");
        }
    }

    private static void TestMiniaturizeLinksAndPlay()
    {
        var links = MiniaturizeRules.AllLinks;
        Check(links.Count == 23, "MiniaturizeRules has 23 verified parents");
        Check(links.Values.Sum(v => v.Count) == 24, "MiniaturizeRules has 24 verified form links");
        Check(MiniaturizeRules.FormsFor("MIS_025").SequenceEqual(new[] { "MIS_025t", "MIS_025t1" }),
            "MIS_025 maps to both Mini and Giant tokens");
        Check(MiniaturizeRules.FormsFor("TOY_652").SequenceEqual(new[] { "TOY_652t" }),
            "TOY_652 maps to TOY_652t");
        Check(MiniaturizeRules.FormsFor("TOY_828").SequenceEqual(new[] { "TOY_828t" }),
            "TOY_828 maps to TOY_828t");
        Check(MiniaturizeRules.FormsFor("MIS_006").SequenceEqual(new[] { "MIS_006t" }),
            "MIS_006 maps to MIS_006t");

        // Playing MIS_025 from hand adds both its Mini and Giant tokens with DISPLAYED_CREATOR.
        var game = NewGame();
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        game.Player1.BaseMana = 10;
        var rep = Entity.FromCard(game.Player1, Cards.FromId("MIS_025"), null, game.Player1.HandZone);
        bool played = Generic.PlayCard(game.Player1, rep, null, 0, 0, skipPrePhase: true);
        Check(played, "MIS_025 plays from hand");
        var mini = game.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "MIS_025t");
        var giant = game.Player1.HandZone.FirstOrDefault(c => c.Card.Id == "MIS_025t1");
        Check(mini != null && giant != null, "MIS_025 adds both Mini and Giant tokens to hand");
        Check(mini[GameTag.DISPLAYED_CREATOR] == rep.Id && giant[GameTag.DISPLAYED_CREATOR] == rep.Id,
            "Mini and Giant tokens carry DISPLAYED_CREATOR pointing to parent");
    }

    private static void TestStayInHand()
    {
        var game = NewGame();
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        var spellCard = Cards.FromId("CS2_029"); // Fireball
        using (StayInHandRules.DeclareScopedForTest(spellCard))
        {
            var a = Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), null, game.Player1.HandZone);
            var target = Entity.FromCard(game.Player1, spellCard, null, game.Player1.HandZone);
            var b = Entity.FromCard(game.Player1, Cards.FromId("CS2_172"), null, game.Player1.HandZone);
            int slot = target.ZonePosition;
            StayInHandRules.Capture(target);
            Check(StayInHandRules.IsInternalTag(StayInHandRules.Left), "StayInHand internal tag is hidden");
            Generic.RemoveFromZone(game.Player1, target);
            var returned = StayInHandRules.Return(game.Player1, target);
            Check(returned != null && returned.Zone == game.Player1.HandZone && returned.ZonePosition == slot,
                "StayInHandRules returns fresh copy into vacated hand slot via AddHandPhaseAt");
            Check(returned.Id != target.Id && returned[StayInHandRules.Left] == 0,
                "Returned copy is a fresh entity without internal Left tag");
            Check(game.Player1.HandZone[0] == a && game.Player1.HandZone[1] == returned && game.Player1.HandZone[2] == b,
                "Neighboring hand cards remain in place");
        }
    }

    private static void TestKeptCostTransform()
    {
        var game = NewGame();
        var yeti = Cards.FromId("CS2_182"); // 4 mana
        var ogre = Cards.FromId("CS2_200"); // 6 mana

        // Hand transform keeps original Cost.
        var handCard = Entity.FromCard(game.Player1, yeti, null, game.Player1.HandZone);
        handCard.Cost = 3;
        var handResult = KeptCostTransform.Transform(game, game.Player1.Hero, handCard, ogre, null);
        Check(handResult != null && handResult.Card.Id == "CS2_200" && handResult.Cost == 3,
            "KeptCostTransform preserves original Cost in hand");

        // Deck transform keeps original Cost.
        var deckCard = Entity.FromCard(game.Player1, yeti, null, game.Player1.DeckZone);
        deckCard.Cost = 2;
        var deckResult = KeptCostTransform.Transform(game, game.Player1.Hero, deckCard, ogre, null);
        Check(deckResult != null && deckResult.Card.Id == "CS2_200" && deckResult.Cost == 2,
            "KeptCostTransform preserves original Cost in deck");

        // Board transform keeps original Cost.
        var boardCard = (Minion)Entity.FromCard(game.Player1, yeti, null, game.Player1.BoardZone);
        boardCard.Cost = 4;
        var boardResult = KeptCostTransform.Transform(game, game.Player1.Hero, boardCard, ogre, null);
        Check(boardResult != null && boardResult.Card.Id == "CS2_200" && boardResult.Cost == 4,
            "KeptCostTransform preserves original Cost on board");
    }

    private static void TestDiscoverTiming()
    {
        // Pinned replays expect Facts.Discover at its original slot; DiscoverRealRules.Completed runs after hand delivery.
        var game = NewGame();
        while (game.Player1.HandZone.Count > 0) game.Player1.HandZone.Remove(0);
        var offer = Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), null, game.Player1.SetasideZone);
        Generic.CreateChoice(game.Player1, game.Player1.Hero, ChoiceType.GENERAL, ChoiceAction.HAND,
            new List<int> { offer.Id });
        game.Facts.MarkDiscover(game.Player1.Choice);
        Check(Generic.ChoicePick(game.Player1, game, offer.Id), "Discover HAND pick succeeds");
        Check(offer.Zone == game.Player1.HandZone, "Picked Discover card enters hand");
        var handEntry = game.HistoryFacts.Query.HandEntries().LastOrDefault(f => f.EntityId == offer.Id);
        var discoverDone = game.HistoryFacts.Query.Discoveries().LastOrDefault();
        Check(handEntry != null && discoverDone != null,
            "Discover HAND choice records both hand entry and DiscoverCompletedFact");

        // Ordinary non-Discover HAND choice must NOT emit DiscoverCompletedFact.
        int priorDiscovers = game.HistoryFacts.Query.Discoveries().Count();
        var offer2 = Entity.FromCard(game.Player1, Cards.FromId("CS2_172"), null, game.Player1.SetasideZone);
        Generic.CreateChoice(game.Player1, game.Player1.Hero, ChoiceType.GENERAL, ChoiceAction.HAND,
            new List<int> { offer2.Id });
        Check(Generic.ChoicePick(game.Player1, game, offer2.Id), "Non-Discover HAND pick succeeds");
        Check(offer2.Zone == game.Player1.HandZone, "Non-Discover card enters hand");
        Check(game.HistoryFacts.Query.Discoveries().Count() == priorDiscovers,
            "Non-Discover HAND choice does not emit DiscoverCompletedFact");
    }

    private static void TestPoweredAim()
    {
        var game = NewGame();
        var card = Cards.FromId("CS2_029"); // Fireball (targets normally)
        var restorePowered = PoweredUp.RegisterScopedForTest(card, ControlsAnyFriendly);
        try
        {
            using (PoweredAim.RegisterScopedForTest(card, whilePowered: true))
            {
                var hand = (Spell)Entity.FromCard(game.Player1, card, null, game.Player1.HandZone);
                Check(!PoweredUp.IsMet(hand) && PoweredAim.Dropped(hand),
                    "PoweredAim drops targeting when condition is unmet");
                Check(hand.IsValidPlayTarget(null) && !hand.HasAnyValidPlayTargets && hand.IsPlayableByCardReq,
                    "Dropped mandatory-target card accepts null target and stays playable");
                Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), null, game.Player1.BoardZone);
                Check(PoweredUp.IsMet(hand) && !PoweredAim.Dropped(hand) && hand.HasAnyValidPlayTargets,
                    "PoweredAim restores targeting when PoweredUp condition holds");
                PoweredAim.CapturePlay(hand);
                Generic.RemoveFromZone(game.Player1, hand);
                Check(PoweredAim.IsPowered(hand) && !PoweredAim.Dropped(hand),
                    "PoweredAim retains committed powered state outside hand");
                PoweredAim.FinishPlay(hand);
                Check(!hand.NativeTags.ContainsKey(PoweredAim.CapturedPowered),
                    "PoweredAim.FinishPlay removes CapturedPowered tag (powered)");
                // Test unpowered capture state (positive marker 1, not clamped -1).
                var hand2 = (Spell)Entity.FromCard(game.Player1, card, null, game.Player1.HandZone);
                foreach (var bm in game.Player1.BoardZone.ToArray()) game.Player1.BoardZone.Remove(bm);
                PoweredAim.CapturePlay(hand2);
                Check(hand2.NativeTags.ContainsKey(PoweredAim.CapturedPowered) && hand2[PoweredAim.CapturedPowered] == 1,
                    "PoweredAim stores positive unpowered marker 1");
                Generic.RemoveFromZone(game.Player1, hand2);
                Check(!PoweredAim.IsPowered(hand2) && PoweredAim.Dropped(hand2),
                    "PoweredAim retains committed unpowered state outside hand");
                PoweredAim.FinishPlay(hand2);
                Check(!hand2.NativeTags.ContainsKey(PoweredAim.CapturedPowered),
                    "PoweredAim.FinishPlay removes CapturedPowered tag (unpowered)");
            }
        }
        finally { restorePowered(); }
    }

    private static void TestSecretRules()
    {
        var game = NewGame();
        Check(!SecretRules.Controls(game.Player1), "No secrets controlled initially");
        var secret = Entity.FromCard(game.Player1, Cards.FromId("EX1_287"), null, game.Player1.SecretZone);
        Check(SecretRules.Controls(game.Player1), "Controls() true when secret in zone");
        Check(!SecretRules.Firing(secret), "Secret not marked firing initially");

        // Reentrancy guard blocks nested SecretResolution for the same Secret entity id.
        var g2 = NewGame();
        var s2 = (Spell)Entity.FromCard(g2.Player1, Cards.FromId("EX1_132"), null, g2.Player1.SecretZone);
        int innerCalls = 0;
        var reentrant = ComplexTask.SecretResolution(new CustomTask((g, c, src, t, st) =>
        {
            innerCalls++;
            Check(SecretRules.Firing(src), "Secret is marked Firing during SecretResolution");
            if (innerCalls == 1)
                ComplexTask.SecretResolution(new CustomTask((g3, c3, s3, t3, st3) => innerCalls++)).Process(g, c, src, t, st);
        }));
        reentrant.Process(g2, g2.Player1, s2, null);
        Check(innerCalls == 1 && !SecretRules.Firing(s2),
            "SecretResolution blocks recursive re-entry and clears Firing afterward");

        // Commander Rhyssa (DAL_573) still repeats a Secret twice in a single resolution.
        var g3 = NewGame();
        var rhyssa = (Minion)Entity.FromCard(g3.Player1, Cards.FromId("DAL_573"), null, g3.Player1.BoardZone);
        var s3 = (Spell)Entity.FromCard(g3.Player1, Cards.FromId("EX1_132"), null, g3.Player1.SecretZone);
        int rhyssaHits = 0;
        var rhyssaTask = ComplexTask.SecretResolution(new CustomTask((g, c, src, t, st) =>
        {
            rhyssaHits++;
            if (rhyssaHits == 1)
            {
                src[GameTag.REVEALED] = 1;
                c.GraveyardZone.Add(c.SecretZone.Remove((Spell)src));
            }
        }));
        rhyssaTask.Process(g3, g3.Player1, s3, null);
        Check(rhyssaHits == 2 && !SecretRules.Firing(s3) && rhyssa != null,
            "Commander Rhyssa still triggers a Secret twice while Firing guard stays active");

        // SecretRules.Once wrapped in SecretResolution unwraps cleanly and still executes without self-suppression.
        int onceHits = 0;
        var onceInner = SecretRules.Once(new CustomTask((g, c, src, t, st) => onceHits++));
        ComplexTask.SecretResolution(onceInner).Process(g2, g2.Player1, s2, null);
        Check(onceHits == 1 && !SecretRules.Firing(s2), "SecretResolution unwraps SecretRules.Once cleanly");

        // Standalone SecretRules.Once suppresses recursive re-entry.
        int standaloneHits = 0;
        ISimpleTask standalone = null;
        standalone = SecretRules.Once(new CustomTask((g, c, src, t, st) =>
        {
            standaloneHits++;
            if (standaloneHits == 1) standalone.Process(g, c, src, t, st);
        }));
        standalone.Process(g2, g2.Player1, s2, null);
        Check(standaloneHits == 1 && !SecretRules.Firing(s2), "Standalone SecretRules.Once suppresses recursion");
    }

    private static void TestHistoryDiscardVsBurnAndOwnerTurns()
    {
        var game = NewGame();
        var card1 = Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), null, game.Player1.HandZone);
        Generic.DiscardBlock.Invoke(game.Player1, card1);
        Check(game.HistoryFacts.Query.DiscardsByOwner(game.Player1.Id).Count() == 1,
            "DiscardsByOwner records real discard");
        Check(game.HistoryFacts.Query.Burns().Count() == 0,
            "Real discard is not recorded as burn");

        // Fill hand and trigger overdraw burn via Draw.
        while (!game.Player1.HandZone.IsFull)
            Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), null, game.Player1.HandZone);
        int deckBefore = game.Player1.DeckZone.Count;
        Generic.Draw(game.Player1);
        Check(game.Player1.DeckZone.Count == deckBefore - 1, "Draw removes top card when hand is full");
        Check(game.HistoryFacts.Query.Burns().Count() == 1, "Overdraw burn recorded as CardBurnedFact");
        Check(game.HistoryFacts.Query.DiscardsByOwner(game.Player1.Id).Count() == 1,
            "Overdraw burn does not increment DiscardsByOwner");

        var w0 = game.HistoryFacts.Query.OwnerTurnWindow(game.Player1.Id, 0);
        Check(w0.Contains(game.HistoryFacts.Query.DiscardsByOwner(game.Player1.Id).First().Sequence),
            "OwnerTurnWindow(0) includes current owner turn");
        Check(game.HistoryFacts.Query.OwnerTurnsSinceHandEntry(card1.Id, game.Player1.Id) == -1,
            "OwnerTurnsSinceHandEntry returns -1 after card leaves hand");
    }

    private static void TestSnapshotAndCloneRoundTrip()
    {
        var game = NewGame();
        var m = (Minion)Entity.FromCard(game.Player1, Cards.FromId("CS2_182"),
            new EntityData { [FrenzyRules.FrenzyTag] = 1 }, game.Player1.BoardZone);
        game.DeathProcessingAndAuraUpdate();
        var cloned = game.CloneExact();
        var cm = (Minion)cloned.IdEntityDic[m.Id];
        Check(FrenzyRules.HasUnspent(cm), "Clone preserves unspent Frenzy tag");
        cm[FrenzyRules.FrenzyTag] = 0;
        Check(FrenzyRules.HasUnspent(m), "Clone tag mutation is isolated");

        byte[] snap = game.SaveSnapshot();
        var loaded = Game.LoadSnapshot(snap);
        var lm = (Minion)loaded.IdEntityDic[m.Id];
        Check(FrenzyRules.HasUnspent(lm), "Snapshot round-trip preserves unspent Frenzy tag");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Wild Foundations: " + message);
}
