using System;
using System.IO;
using System.Text;
using SabberStoneCore.Config;

internal static class Program
{
    private static int Main(string[] args)
    {
        NpcWorldJson.Parser = MiniJSON.Json.Deserialize;
        if (args.Length == 1 && args[0] == "--classic")
            return Play(NetworkCatalog.Classic, GenerationFormat.Classic, "classic-decks-v1.json") ? 0 : 1;
        NeuralWorkerChecks.Run();
        EngineFairPlay.SecretSchool();
        EngineFairPlay.Companions();
        Files(NetworkCatalog.VioletHold, "standard", "net-2.txt", "words.txt");
        Files(NetworkCatalog.Wild, "wild", "net-2.txt", "words.txt");
        Files(NetworkCatalog.Classic, "classic", "mulligan.txt", "net.txt");
        return Play(NetworkCatalog.VioletHold, GenerationFormat.Standard, "decks-v1.json")
            & Play(NetworkCatalog.Wild, GenerationFormat.Wild, "wild-decks-v1.json") ? 0 : 1;
    }

    private static bool Play(string pool, GenerationFormat format, string decks) =>
        EngineFairPlay.Run(NetworkCatalog.For(pool), format, NpcDeckLibrary.Parse(Matches.Data(decks)).Decks, 6);

    private static void Files(string pool, string kind, string missing, string wrong)
    {
        var model = NetworkCatalog.For(pool);
        if (model?.Kind != kind) throw new InvalidDataException("Missing model for " + pool);
        foreach (string file in new[] { missing, wrong })
        {
            var others = NetworkCatalog.Load(name => name != model.Name + "/" + file ? NetworkCatalog.Resource(name)
                : file == missing ? null : new MemoryStream(Encoding.UTF8.GetBytes("wrong")));
            if (others.ContainsKey(pool) || others.Count != 2) throw new InvalidDataException("Accepted a bad " + file + " for " + pool);
        }
        Console.WriteLine("PASS " + kind + " network checksums and missing resource handling");
    }
}
