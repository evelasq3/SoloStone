using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

internal static class Matches
{
    internal static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "npc", name));
    internal static Dictionary<string, string[]> Beside(NpcDeckEntry deck) => deck.Sideboards.Count == 0 ? null
        : deck.Sideboards.ToDictionary(s => s.Owner, s => s.Cards.SelectMany(c => Enumerable.Repeat(c.Id, c.Count)).ToArray());

    internal static Game New(NpcDeckEntry a, NpcDeckEntry b, int seed, int first, GenerationFormat pool)
    {
        List<Card> List(NpcDeckEntry d) => d.ExpandedCardIds().Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            FormatType = pool == GenerationFormat.Classic ? FormatType.FT_CLASSIC : pool == GenerationFormat.Wild ? FormatType.FT_WILD : FormatType.FT_STANDARD,
            PoolFormat = pool, EnableCorpses = pool != GenerationFormat.Classic,
            Player1HeroClass = LocalDecks.HeroClass(a.Hero), Player2HeroClass = LocalDecks.HeroClass(b.Hero),
            Player1Deck = List(a), Player2Deck = List(b), Player1Sideboards = Beside(a), Player2Sideboards = Beside(b),
            StartPlayer = first, Shuffle = true, RandomSeed = seed, SkipMulligan = false, History = true, Logging = false,
        });
        game.StartGame();
        return game;
    }

    internal static FairBotState View(Game game, Controller me, int seed, DeckStyle style = DeckStyle.Control)
    {
        var view = FairBotState.Create(game, me.PlayerId, seed, style,
            new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });
        SeatMemory.AddTo(view, game);
        return view;
    }

    internal static bool Submit(Game game, PlayerTask task)
    {
        if (!(task is ChooseTask choice) || !game.Resolution.HasSuspendedEffect) return game.Process(task);
        var asked = game.GetPendingDecisions().Single(q => q.ControllerId == choice.Controller.Id);
        return game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(asked.Id, asked.ControllerId, choice.Choices), out _);
    }

    internal static NeuralOpeningOffer Offer(Game game, Controller seat, NpcDeckEntry deck) =>
        NeuralOpeningOffer.FromGame(game, seat, seat.Choice, deck.ExpandedCardIds(), Beside(deck));
}
