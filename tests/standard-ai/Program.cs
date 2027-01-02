using System;
using System.IO;
using System.Text;
using SabberStoneCore.Config;

internal static class Program
{
    private static int Main()
    {
        NpcWorldJson.Parser = MiniJSON.Json.Deserialize;
        NeuralWorkerChecks.Run();
        EngineFairPlay.SecretSchool();
        EngineFairPlay.Companions();
        const string pool = NetworkCatalog.VioletHold;
        var model = NetworkCatalog.For(pool);
        if (model?.Kind != "standard") throw new InvalidDataException("Missing Standard model.");
        if (NetworkCatalog.Load(name => name.EndsWith("net-2.txt") ? null : NetworkCatalog.Resource(name)).ContainsKey(pool))
            throw new InvalidDataException("Accepted an incomplete network.");
        if (NetworkCatalog.Load(name => name.EndsWith("words.txt") ? new MemoryStream(Encoding.UTF8.GetBytes("wrong vocabulary")) :
            NetworkCatalog.Resource(name)).ContainsKey(pool)) throw new InvalidDataException("Accepted an unverified vocabulary.");
        Console.WriteLine("PASS Standard network checksums and missing resource handling");
        var decks = NpcDeckLibrary.Parse(Matches.Data("decks-v1.json")).Decks;
        return EngineFairPlay.Run(model, GenerationFormat.Standard, decks, 6) ? 0 : 1;
    }
}
