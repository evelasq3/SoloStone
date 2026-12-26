using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
using static PoolPilotProof;

internal static class ThroneOfTheTidesDredgeProof
{
    private static readonly string[] CardIds = { "TID_703", "TID_714" };

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, message);

    [GroupProof("tid-dredge-metadata", ProofKind.WildCards)]
    internal static void Metadata()
    {
        foreach (string id in CardIds)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible && (int)card.Set == 1658
                && card.ExcludeFromLegacyRandomPools,
                id + " is an implemented collectible Throne of the Tides card excluded from legacy random pools");
            Check(!StandardSets.CollectibleIds.Contains(id), id + " is not recorded as a current Standard card");
            if (id == "TID_703")
                Check(card.Class == CardClass.DEMONHUNTER && card.Type == CardType.SPELL && card.Cost == 4
                    && card[GameTag.AFFECTED_BY_SPELL_POWER] == 1,
                    "Topple the Idol has its Demon Hunter spell metadata and Spell Damage tag");
            else
                Check(card.Class == CardClass.WARRIOR && card.Type == CardType.MINION && card.Cost == 4
                    && card.ATK == 3 && card.Health == 5 && card[GameTag.TAUNT] == 1
                    && card[GameTag.BATTLECRY] == 1,
                    "Igneous Lavagorger has its Warrior Taunt/Battlecry metadata");
        }
        Console.WriteLine("PASS tid-dredge-metadata: TID_703, TID_714");
    }

    [GroupProof("tid-dredge-cost-payoffs", ProofKind.WildCards)]
    internal static void Run()
    {
        foreach (bool second in new[] { false, true })
        {
            ToppleDealsChosenCost(second);
            IgneousGainsChosenCost(second);
        }
        ToppleUsesCurrentCost();
        ToppleUsesSpellDamage();
        ToppleZeroCostUsesSpellDamage();
        ToppleEmptyDeckDoesNothing();
        IgneousEmptyDeckGainsNothing();
        IgneousAcceptsShortDeck();
        IgneousAcceptsOneCardDeck();
        Console.WriteLine("PASS Throne of the Tides Dredge cost payoffs: TID_703, TID_714");
    }

    private static Game NewGame(CardClass heroClass, int seed)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = heroClass,
            Player2HeroClass = heroClass,
            Player1Deck = Deck(),
            Player2Deck = Deck()
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        return game;
    }

    private static List<Card> Deck() =>
        Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();

    private static void ClearHand(Controller player)
    {
        foreach (IPlayable card in player.HandZone.ToArray())
            player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void SetDeck(Controller player, params (string Id, int? Cost)[] cards)
    {
        foreach (IPlayable card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (var card in cards)
        {
            IPlayable entity = Entity.FromCard(player, Cards.FromId(card.Id), zone: player.DeckZone);
            if (card.Cost.HasValue) entity.Cost = card.Cost.Value;
        }
    }

    private static IPlayable[] Bottom(Controller player) => player.DeckZone.Take(3).ToArray();

    private static void CheckOffers(Game game, Controller player, IPlayable[] bottom)
    {
        Check(player.Choice != null, "Dredge opens a choice");
        Check(player.Choice.Choices
                .Select(id => game.IdEntityDic[id][DiscoverRealRules.BoundEntity])
                .SequenceEqual(bottom.Select(card => card.Id)),
            "Dredge offers the bottom cards in order");
    }

    private static void Answer(Game game, int index)
    {
        Controller player = game.Player1.Choice != null ? game.Player1 : game.Player2;
        var decision = game.GetPendingDecisions().Single();
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId,
                new[] { player.Choice.Choices[index] }), out string error),
            "Dredge choice accepted: " + error);
    }

    private static int RevealCount(Game game) =>
        game.PowerHistory.Full.OfType<PowerHistoryBlockStart>()
            .Count(block => block.BlockType == BlockType.REVEAL_CARD);

    private static void ToppleDealsChosenCost(bool second)
    {
        Game game = NewGame(CardClass.DEMONHUNTER, second ? 704 : 703);
        if (second) End(game);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", null), ("CS2_182", null), ("CS2_200", null));
        IPlayable[] bottom = Bottom(player);
        Check(player.DeckZone.Count == 3, "three-card deck fixture");

        Minion friendly = Summon(player, "CS2_182");
        Minion enemy = Summon(player.Opponent, "CS2_182");
        Minion fragile = Summon(player.Opponent, "CS2_171");
        int reveals = RevealCount(game);

        Play(game, player, "TID_703");
        CheckOffers(game, player, bottom);
        Resume(game, next => Answer(next, 1));

        int selectedId = bottom[1].Id;
        Check(player.DeckZone.Last().Id == selectedId, "the Dredged card moves to the top");
        Check(friendly.Damage == 4 && enemy.Damage == 4, "all minions take damage equal to the chosen card's Cost");
        Check(fragile.Zone == player.Opponent.GraveyardZone, "the 1-Health minion dies");
        Check(player.Hero.Damage == 0 && player.Opponent.Hero.Damage == 0, "heroes are not damaged");
        Check(RevealCount(game) == reveals + 1
            && game.PowerHistory.Full.OfType<PowerHistoryBlockStart>()
                .Last(block => block.BlockType == BlockType.REVEAL_CARD).Target == selectedId,
            "the chosen card is revealed in history");
    }

    private static void ToppleUsesCurrentCost()
    {
        Game game = NewGame(CardClass.DEMONHUNTER, 705);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_172", 1), ("CS2_182", null), ("CS2_200", null));
        IPlayable[] bottom = Bottom(player);
        int index = Array.FindIndex(bottom, card => card.Cost == 1);
        Check(index >= 0, "one offered card is discounted to Cost 1");

        Minion friendly = Summon(player, "CS2_172");
        Minion enemy = Summon(player.Opponent, "CS2_172");
        Play(game, player, "TID_703");
        CheckOffers(game, player, bottom);
        Resume(game, next => Answer(next, index));

        Check(player.BoardZone.Contains(friendly) && player.Opponent.BoardZone.Contains(enemy)
            && friendly.Damage == 1 && enemy.Damage == 1,
            "Topple uses current Cost rather than printed Cost");
    }

    private static void ToppleUsesSpellDamage()
    {
        Game game = NewGame(CardClass.DEMONHUNTER, 706);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", null), ("CS2_182", null), ("CS2_200", null));
        IPlayable[] bottom = Bottom(player);
        int index = Array.FindIndex(bottom, card => card.Cost == 4);
        Check(index >= 0, "a four-Cost card is offered");

        Minion spellDamage = Summon(player, "EX1_012");
        Minion friendly = Summon(player, "CS2_182");
        Minion enemy = Summon(player.Opponent, "CS2_182");
        Play(game, player, "TID_703");
        CheckOffers(game, player, bottom);
        Resume(game, next => Answer(next, index));

        Check(spellDamage.Zone == player.GraveyardZone && friendly.Zone == player.GraveyardZone
            && enemy.Zone == player.Opponent.GraveyardZone,
            "Spell Damage raises the 4-Cost sweep to 5 damage");
    }

    private static void ToppleZeroCostUsesSpellDamage()
    {
        Game game = NewGame(CardClass.DEMONHUNTER, 718);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", 0), ("CS2_172", null), ("CS2_200", null));
        IPlayable[] bottom = Bottom(player);
        int index = Array.FindIndex(bottom, card => card.Cost == 0);
        Check(index >= 0, "a zero-Cost card is offered");

        Minion spellDamage = Summon(player, "EX1_012");
        Minion friendly = Summon(player, "CS2_171");
        Minion enemy = Summon(player.Opponent, "CS2_171");
        Play(game, player, "TID_703");
        CheckOffers(game, player, bottom);
        Resume(game, next => Answer(next, index));

        Check(spellDamage.Zone == player.GraveyardZone && friendly.Zone == player.GraveyardZone
            && enemy.Zone == player.Opponent.GraveyardZone,
            "a zero-Cost Dredge still deals Spell Damage");
    }

    private static void ToppleEmptyDeckDoesNothing()
    {
        Game game = NewGame(CardClass.DEMONHUNTER, 707);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player);
        Minion friendly = Summon(player, "CS2_182");
        Minion enemy = Summon(player.Opponent, "CS2_182");
        int reveals = RevealCount(game);

        Play(game, player, "TID_703");
        Check(player.Choice == null, "empty-deck Dredge cannot stall");
        Check(friendly.Damage == 0 && enemy.Damage == 0 && RevealCount(game) == reveals,
            "empty-deck Topple neither reveals nor deals damage");
    }

    private static void IgneousGainsChosenCost(bool second)
    {
        Game game = NewGame(CardClass.WARRIOR, second ? 714 : 713);
        if (second) End(game);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", 2), ("CS2_172", 3), ("CS2_200", 4));
        IPlayable[] bottom = Bottom(player);
        int index = Array.FindIndex(bottom, card => card.Cost == 3);
        Check(index >= 0, "a three-Cost card is offered");
        int armor = player.Hero.Armor;

        Play(game, player, "TID_714");
        CheckOffers(game, player, bottom);
        Resume(game, next => Answer(next, index));

        int selectedId = bottom[index].Id;
        Check(player.DeckZone.Last().Id == selectedId, "the chosen card moves to the top");
        Check(player.Hero.Armor == armor + 3, "Igneous gains Armor equal to the chosen card's Cost");
        Check(player.BoardZone.Any(minion => minion.Card.Id == "TID_714"),
            "Igneous is summoned after its Battlecry");
    }

    private static void IgneousEmptyDeckGainsNothing()
    {
        Game game = NewGame(CardClass.WARRIOR, 715);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player);
        int armor = player.Hero.Armor;

        Play(game, player, "TID_714");
        Check(player.Choice == null && player.Hero.Armor == armor,
            "empty-deck Igneous finishes without Armor or a pending choice");
    }

    private static void IgneousAcceptsShortDeck()
    {
        Game game = NewGame(CardClass.WARRIOR, 716);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", 1), ("CS2_172", 2));
        IPlayable[] bottom = Bottom(player);
        int armor = player.Hero.Armor;

        Play(game, player, "TID_714");
        Check(player.Choice?.Choices.Count == 2, "Dredge offers both cards in a two-card deck");
        Resume(game, next => Answer(next, 0));
        Check(player.DeckZone.Last().Id == bottom[0].Id
            && player.Hero.Armor == armor + bottom[0].Cost,
            "short-deck Igneous uses the selected card's Cost");
    }

    private static void IgneousAcceptsOneCardDeck()
    {
        Game game = NewGame(CardClass.WARRIOR, 717);
        Controller player = game.CurrentPlayer;
        ClearHand(player);
        SetDeck(player, ("CS2_182", 4));
        IPlayable bottom = Bottom(player).Single();
        int armor = player.Hero.Armor;

        Play(game, player, "TID_714");
        Check(player.Choice?.Choices.Count == 1, "Dredge offers the sole card in a one-card deck");
        Resume(game, next => Answer(next, 0));
        Check(player.DeckZone.Last().Id == bottom.Id && player.Hero.Armor == armor + 4,
            "one-card Igneous uses the sole card's Cost");
    }

    private static string AllowedHero(Card card)
    {
        string hero = LocalDecks.PlayerHeroes.FirstOrDefault(candidate =>
            LocalDecks.IsAllowedInDeck(card, LocalDecks.HeroClass(candidate)));
        Check(hero != null, card.Id + " has an allowed local hero");
        return hero;
    }
}
