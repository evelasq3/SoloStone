using System;
using System.IO;
using SoloStone.ClassicAi;

// The Classic AI's tests. All but --link need the Classic card catalog (SOLOSTONE_CLASSIC_MATCH_CACHE, docs/TESTING.md).
//   (no arguments)           quick tests
//   --link [rounds]          only the game link with a stand-in search: no catalog, no network. With rounds, its search
//                            thread tests that many times more
//   --rules <games> <seed> [rare]
//                            random games: the simulator must reach the engine's position after every action.
//                            CLASSIC_AI_CARD_REPORT=<file> also writes how often each card was played.
//   --fair-play              only the fair-play test, which is also one of the quick tests
//   --speed [lines]          evaluations and search lines per second, and the garbage a line makes
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--link")
        {
            NpcWorldJson.Parser = MiniJSON.Json.Deserialize;
            NeuralWorkerChecks.Run();
            return 0;
        }
        string cache = Environment.GetEnvironmentVariable("SOLOSTONE_CLASSIC_MATCH_CACHE");
        if (string.IsNullOrEmpty(cache) || !File.Exists(cache))
        {
            Console.Error.WriteLine("The Classic AI tests need SOLOSTONE_CLASSIC_MATCH_CACHE to name the installed "
                + "Classic card catalog (docs/TESTING.md).");
            return 2;
        }
        NpcWorldJson.Parser = MiniJSON.Json.Deserialize;
        ClassicPlayer.OpenNetwork = () => File.OpenText(DataPath("classic-ai-net.txt"));
        ClassicPlayer.OpenMulligan = () => File.OpenText(DataPath("classic-ai-mulligan.txt"));
        ClassicPlayer.ReadDecks = () => File.ReadAllText(DataPath("classic-decks-v1.json"));
        ClassicPlayer.ReadArenaDecks = () => File.ReadAllText(DataPath("arena-classic-decks-v1.json"));
        if (args.Length >= 3 && args[0] == "--rules")
        {
            Matches.Rare = args.Length == 4 && args[3] == "rare";
            return RulesCheck.Run(int.Parse(args[1]), int.Parse(args[2])) ? 0 : 1;
        }
        if (args.Length == 1 && args[0] == "--choose-one") return Scenes.ChooseOneParity() ? 0 : 1;
        if (args.Length == 1 && args[0] == "--worker-twins") return FairPlayTests.WorkerTwins() ? 0 : 1;
        if (args.Length == 1 && args[0] == "--fair-play") return FairPlayTests.Run() ? 0 : 1;
        if (args.Length >= 1 && args[0] == "--speed")
        {
            Speed.Run(args.Length > 1 ? int.Parse(args[1]) : 8000);
            return 0;
        }
        NeuralWorkerChecks.Run();
        return QuickTests.Run();
    }

    private static string DataPath(string name) => Path.Combine(AppContext.BaseDirectory, "data", "npc", name);
}
