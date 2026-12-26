using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.StandardAi;

// Whole Standard matches on the engine, set up as NativeMatch and tests/npc-world/ClassicBench.cs do.
internal static class Matches
{
    internal static string Data(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "npc", name));
    private static readonly Lazy<Dictionary<string, NpcDeckEntry>> decks = new Lazy<Dictionary<string, NpcDeckEntry>>(() =>
        new[] { "decks-v1.json", "casual-decks-v1.json" }.SelectMany(f => NpcDeckLibrary.Parse(Data(f)).Decks).Concat(Recipes())
        .GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First()));
    internal static Dictionary<string, NpcDeckEntry> Decks => decks.Value;
    // The Standard lists that the game offers to players (data/shop), as "player-<id>".
    private static IEnumerable<NpcDeckEntry> Recipes()
    {
        var file = (Dictionary<string, object>)MiniJSON.Json.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data",
            "shop", "recipes-v1.json")));
        IEnumerable<NpcDeckCard> Cards(object list) => ((List<object>)list).Cast<Dictionary<string, object>>()
            .Select(c => new NpcDeckCard((string)c["id"], Convert.ToInt32(c["count"])));
        foreach (Dictionary<string, object> r in (List<object>)file["recipes"])
        {
            if (r.ContainsKey("format")) continue;
            var beside = r.TryGetValue("sideboards", out object boards) && boards != null ? ((List<object>)boards).Cast<Dictionary<string,
                object>>().Select(b => new NpcDeckSideboard((string)b["owner"], Cards(b["cards"]))) : Enumerable.Empty<NpcDeckSideboard>();
            var tags = new NpcDeckTags((DeckArchetype)Enum.Parse(typeof(DeckArchetype), (string)r["style"], true), 3, 3, 0, 3,
                LadderBand.Legend, LadderBand.Legend);
            yield return new NpcDeckEntry("player-" + r["id"], 1, (string)r["name"], (string)r["class"], (string)r["hero"], "recipe:"
                + r["id"], "player", null, tags, null, Cards(r["cards"]), beside);
        }
    }
    internal static readonly Lazy<Dictionary<string, SkillProfile>> Tiers = new Lazy<Dictionary<string,
        SkillProfile>>(() => SkillCatalog.Parse(Data("skills-v1.json")).Tiers.ToDictionary(s => s.Id));

    internal static Game New(NpcDeckEntry a, NpcDeckEntry b, int seed, int first, bool skipMulligan = false)
    {
        Dictionary<string, string[]> Beside(NpcDeckEntry d) => d.Sideboards.Count == 0 ? null
            : d.Sideboards.ToDictionary(s => s.Owner, s => s.Cards.SelectMany(c => Enumerable.Repeat(c.Id, c.Count)).ToArray());
        List<Card> List(NpcDeckEntry d) => d.ExpandedCardIds().Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig
        {
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Standard, EnableCorpses = true,
            Player1HeroClass = LocalDecks.HeroClass(a.Hero), Player2HeroClass = LocalDecks.HeroClass(b.Hero),
            Player1Deck = List(a), Player2Deck = List(b), Player1Sideboards = Beside(a), Player2Sideboards = Beside(b),
            StartPlayer = first, Shuffle = true, RandomSeed = seed, SkipMulligan = skipMulligan, History = true, Logging = false,
        });
        game.StartGame();
        return game;
    }

    // A question in the middle of an effect is answered, not processed.
    /// What the live game hands to the Standard AI.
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

    internal static NpcProfile Profile(NpcDeckEntry d, SkillProfile skill) => new NpcProfile(d.Id, 1, d.Name, d.Id, null, 0,
        NpcCatalog.All[0].Personality, skill.Budget, d.EffectivePlanId, fixes: new AiFixes().ForSoftmax(skill.Temperature));

    // The mulligan offer of one seat.
    internal static MulliganView Offer(Game game, Controller seat, NpcDeckEntry deck) => new MulliganView(seat.Choice.Choices.Select(id =>
        new MulliganCard(id, game.IdEntityDic[id].Card.Id, game.IdEntityDic[id].Card.Cost)), seat != game.FirstPlayer,
        deck.ExpandedCardIds(), seat.Opponent.Hero.Card.Class);

    internal sealed class Opening : IGoldenMulliganView
    {
        public IReadOnlyList<GoldenMulliganCard> Offered { get; }
        public bool HasCoin { get; }
        public IReadOnlyList<string> OwnDeckIds { get; }
        public CardClass OpponentClass { get; }
        internal Opening(MulliganView view)
        {
            Offered = view.Offered.Select(c => new GoldenMulliganCard(c.EntityId, c.CardId, c.Cost)).ToArray();
            HasCoin = view.Coin;
            OwnDeckIds = view.OwnDeck;
            OpponentClass = view.OpponentClass;
        }
    }
}
