using System;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SoloStone.ClassicAi;

internal static class ClassicNeuralBench
{
    internal static int Run(string schedule, string log)
    {
        if (LocalDecks.ClassicCards.Value.Length == 0)
            throw new InvalidOperationException("Set SOLOSTONE_CLASSIC_MATCH_CACHE to the installed Classic catalog.");
        ClassicPlayer.OpenNetwork = () => new StringReader(Program.Data("classic-ai-net.txt"));
        ClassicPlayer.OpenMulligan = () => new StringReader(Program.Data("classic-ai-mulligan.txt"));
        ClassicPlayer.ReadDecks = () => Program.Data("classic-decks-v1.json");
        var decks = NpcDeckLibrary.Parse(Program.Data("classic-decks-v1.json")).Decks.ToDictionary(d => d.Id);
        NpcWorldHooks.ClassicPopulation = () => decks.Values.Where(d => d.Admitted)
            .Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.ExpandedCardIds())).ToArray();
        return NeuralPolicyBench.Run(schedule, log, NpcAiPolicy.Classic, decks,
            SkillCatalog.Parse(Program.Data("skills-v1.json")), NewGame, ClassicAiMatch.Brain);
    }

    private static Game NewGame(NpcDeckEntry a, NpcDeckEntry b, int seed, int first)
    {
        var game = new Game(new GameConfig { FormatType = FormatType.FT_CLASSIC, PoolFormat = GenerationFormat.Classic,
            Player1HeroClass = LocalDecks.HeroClass(a.Hero), Player2HeroClass = LocalDecks.HeroClass(b.Hero),
            Player1Deck = a.ExpandedCardIds().Select(Cards.FromId).ToList(), Player2Deck = b.ExpandedCardIds().Select(Cards.FromId).ToList(),
            StartPlayer = first, Shuffle = true, RandomSeed = seed, SkipMulligan = false,
            History = true, Logging = false, EnableCorpses = false });
        game.StartGame();
        return game;
    }
}
