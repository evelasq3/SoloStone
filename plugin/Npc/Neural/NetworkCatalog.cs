using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using SabberStoneCore.Config;
using SabberStoneCore.Model;
using SoloStone.ClassicAi;

internal static class NetworkCatalog
{
    internal const string VioletHold = NpcAiPolicy.VioletHold, Wild = NpcAiPolicy.Wild, Classic = NpcAiPolicy.Classic;

    internal sealed class Model
    {
        internal readonly string Name, Kind, Pool;
        private readonly Dictionary<string, byte[]> files;
        internal Model(string name, string kind, string pool, Dictionary<string, byte[]> files)
        {
            Name = name;
            Kind = kind;
            Pool = pool;
            this.files = files;
        }

        private Stream Open(string file) => new MemoryStream(files[file], false);
        private string Text(string file)
        {
            using (var reader = new StreamReader(Open(file))) return reader.ReadToEnd();
        }

        private SoloStone.NeuralAi.NeuralModel engine;
        internal SoloStone.NeuralAi.NeuralModel Engine()
        {
            lock (files)
            {
                if (engine != null) return engine;
                var decks = NpcDeckLibrary.Parse(Text("decks.json")).Decks;
                if (Kind == Classic) return engine = SoloStone.NeuralAi.NeuralModel.LoadClassic(
                    new StringReader(Text("net.txt")), new StringReader(Text("mulligan.txt")), decks);
                return engine = SoloStone.NeuralAi.NeuralModel.Load(
                    new StringReader(Text("net-1.txt") + Text("net-2.txt")), Text("words.txt"),
                    Text("counters.txt"), decks, Kind == Wild ? GenerationFormat.Wild : GenerationFormat.Standard);
            }
        }

        internal IClassicBrain Player(out string reason)
        {
            reason = null;
            return Player(NpcAiPolicy.Tune(Pool, NpcAiPolicy.MaxStrength).Lines);
        }
        internal SoloStone.NeuralAi.NeuralPlayer Player(int lines) => new SoloStone.NeuralAi.NeuralPlayer(Engine(), lines, Certainty);

        /// Measured in games against the same network at 1: .25 wins about 60 of 100, but 43 in Classic.
        private float Certainty => Kind == Classic ? 1 : .25f;
    }

    private static int warming;
    internal static void Warm(bool engine)
    {
        int stage = engine ? 2 : 1;
        if (System.Threading.Interlocked.Exchange(ref warming, stage) >= stage) return;
        _ = System.Threading.Tasks.Task.Run(() => {
            try
            {
                var models = new[] { For(VioletHold), LocalDecks.WildEnabled ? For(Wild) : null, ClassicCompatibility.Enabled ? For(Classic) : null };
                if (engine) foreach (var model in models) model?.Engine();
            }
            catch (Exception error) when (!(error is OutOfMemoryException)) { System.Diagnostics.Trace.WriteLine(error.Message); }
        });
    }

    internal static Model For(GenerationFormat format) => format == GenerationFormat.Classic ? For(Classic)
        : OfflinePoolPolicy.Load().ActiveMetaId != VioletHold ? null : For(format == GenerationFormat.Wild ? Wild : VioletHold);

    private static readonly Lazy<Dictionary<string, Model>> selected = new Lazy<Dictionary<string, Model>>(() => Load(Resource));
    internal static Model For(string pool) => LocalCardCatalog.PastFormat != null && pool != Classic ? null : selected.Value.TryGetValue(pool ?? "", out var model) ? model : null;

    internal static Stream Resource(string file) =>
        typeof(NetworkCatalog).Assembly.GetManifestResourceStream("SoloStone.Networks." + file.Replace('/', '.'));

    internal static Dictionary<string, Model> Load(Func<string, Stream> open)
    {
        var models = new Dictionary<string, Model>();
        var seen = new HashSet<string>();
        try
        {
            using (var reader = new StreamReader(open("networks.tsv")))
            for (string line; (line = reader.ReadLine()) != null;)
            {
                if (line.StartsWith("#") || line.Length == 0) continue;
                var parts = line.Split('\t');
                if (parts.Length != 3 || (parts[0] != "standard" && parts[0] != Wild && parts[0] != Classic)) continue;
                string kind = parts[0], name = parts[1], pool = kind == "standard" ? VioletHold : kind;
                if (!seen.Add(pool)) { models.Remove(pool); continue; }
                try
                {
                    var files = new Dictionary<string, byte[]>();
                    var names = kind == Classic ? new[] { "net.txt", "mulligan.txt", "decks.json" }
                        : new[] { "net-1.txt", "net-2.txt", "words.txt", "counters.txt", "decks.json" };
                    using (var hash = SHA256.Create())
                    {
                        var sums = new List<string>();
                        foreach (var file in names)
                        using (var stream = open(name + "/" + file))
                        using (var buffer = new MemoryStream())
                        {
                            if (stream == null) throw new FileNotFoundException(file);
                            stream.CopyTo(buffer);
                            var bytes = files[file] = buffer.ToArray();
                            sums.Add(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant());
                        }
                        if (string.Join(",", sums) == parts[2]) models.Add(pool, new Model(name, kind, pool, files));
                    }
                }
                catch (Exception e) when (!(e is OutOfMemoryException)) { /* Only this entry is unavailable. */ }
            }
        }
        catch (Exception e) when (!(e is OutOfMemoryException)) { models.Clear(); }
        return models;
    }
}
