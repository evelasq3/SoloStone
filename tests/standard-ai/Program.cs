using System;
using System.IO;
using System.Linq;
using SoloStone.StandardAi;

// The Standard AI's tests (docs/TESTING.md).
internal static class Program
{
    private static int Main(string[] args)
    {
        Setup();
        string[] rest = args.Skip(1).ToArray();
        switch (args.FirstOrDefault())
        {
            // What tests/run.py runs: everything below that can fail, in a few minutes.
            case null:
                LocationTargetChecks.WelcomeHome();
                LocationTargetChecks.BrokenRollout();
                FairPlayTests.UnsupportedBoard();
                LocationTargetChecks.MixedRollouts();
                LocationTargetChecks.FailedLethalRollouts();
                bool worker = FairPlayTests.WorkerTwins(), fair = FairPlayTests.Run(), rules = RulesCheck.Run();
                return worker && fair && rules ? 0 : 1;
            case "rollout-failure":
                LocationTargetChecks.BrokenRollout();
                FairPlayTests.UnsupportedBoard();
                LocationTargetChecks.MixedRollouts();
                LocationTargetChecks.FailedLethalRollouts();
                return 0;
            case "welcome-home": LocationTargetChecks.WelcomeHome(); return 0;
            case "worker-twins": return FairPlayTests.WorkerTwins() ? 0 : 1;
            case "fair": return FairPlayTests.Run(int.Parse(rest[0]), int.Parse(rest[1])) ? 0 : 1;
            case "rules": return RulesCheck.Run(rest) ? 0 : 1;
            case "bench": return Bench.Run(rest[0], rest[1]);
            case "same": SameMoves.Run(rest[0], int.Parse(rest[1]), int.Parse(rest[2])); return 0;
            case "cards": Unwritten(); return 0;
            default: Console.WriteLine("unknown command: " + args[0]); return 2;
        }
    }

    // Cards without rules: "spent" ones do nothing any more once they are on the board.
    private static void Unwritten()
    {
        StandardPlayer.Create(1);
        foreach (var d in Db.D.Take(Db.N).Where(d => d.Id != null && !d.Known && d.Type <= Def.LOCATION && (d.Spent || d.Standard)))
            Console.WriteLine((d.Standard ? "standard " : "other ") + (d.Spent ? "spent " : "none ") + d.Id + " " + d.Name + ": " + d.Text);
    }

    internal static void Setup()
    {
        NpcWorldJson.Parser = MiniJSON.Json.Deserialize;
        Meta.ReadDecks = () => Matches.Data("decks-v1.json");
        StandardPlayer.ReadWords = () => Matches.Data("standard-ai-words.txt");
        StandardPlayer.ReadCounters = () => Matches.Data("standard-ai-counters.txt");
        StandardPlayer.OpenNetwork = () => new StringReader(Matches.Data("standard-ai-net-1.txt")
            + Matches.Data("standard-ai-net-2.txt"));
    }
}
