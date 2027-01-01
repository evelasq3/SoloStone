using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

internal static class PastPatchSuite
{
    private const string Child = "--past-patch";

    internal static bool IsChild(string[] args) => args.Length == 2 && args[0] == Child;

    internal static void Run()
    {
        var formats = CampaignFormats.Eras.SelectMany(era => era.Formats).Where(CampaignFormats.IsPast).ToArray();
        var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(formats, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount)) }, format =>
        {
            var start = new ProcessStartInfo(Environment.ProcessPath) { RedirectStandardOutput = true, RedirectStandardError = true };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") start.ArgumentList.Add(typeof(PastPatchSuite).Assembly.Location);
            start.ArgumentList.Add(Child);
            start.ArgumentList.Add(format);
            using (var child = Process.Start(start))
            {
                var output = child.StandardOutput.ReadToEndAsync();
                string error = child.StandardError.ReadToEnd();
                child.WaitForExit();
                if (child.ExitCode != 0) failures.Add(format + ": " + output.Result + error);
                else Console.Write(output.Result);
            }
        });
        Program.Require(failures.IsEmpty, string.Join("\n", failures));
        Console.WriteLine("past patches passed: " + formats.Length);
    }

    internal static void Play(string id)
    {
        var format = CampaignFormats.Select(id);
        var decks = NpcDeckLibrary.ForFormat(format, false);
        var casual = new CasualDeckCatalog(new NpcDeckLibrary(decks.Schema, decks.LibraryVersion, decks.ActiveMeta, decks.Decks.Where(deck => deck.Admission == "casual")), null);
        var lines = new List<string>();
        bool installed = NpcWorldRuntime.TryInstallClient(() => NpcWorld.Generate(new NpcWorldCatalogs(casual.MergeInto(decks), SkillCatalog.Parse(Program.Data("skills-v1.json")),
            PersonalityCatalog.Parse(Program.Data("personalities-v1.json")), NpcNotables.Parse(Program.Data("notables-v1.json")),
            NpcNameTables.Parse(Program.Data("names-v1.json")), NpcCosmeticPool.Parse(Program.Data("cosmetics-v1.json")))), _ => null, lines.Add, casual);
        Program.Require(installed && NpcWorldRuntime.Casual != null && !lines.Any(line => line.Contains("dropped") || line.Contains("failed")), string.Join(" | ", lines));
        NpcWorldRuntime.InstallWild(NpcDeckLibrary.ForFormat(format, true));

        var met = new HashSet<string>();
        void Legal(NpcEncounter encounter, FormatType mode)
        {
            var deck = encounter.Deck;
            Program.Require(CampaignFormats.IsDeckLegal(format, mode, Enum.Parse<CardClass>(deck.Class, true), deck.ExpandedCardIds(),
                deck.Sideboards.ToDictionary(board => board.Owner, board => board.Cards.SelectMany(card => Enumerable.Repeat(card.Id, card.Count)).ToArray()), out string reason), deck.Id + ": " + reason);
            NpcDeckLibrary.ToLocalDeck(deck, deck.Name).Build();
            met.Add(mode + deck.Id);
        }
        var ladder = new LadderMatchmaker(NpcWorldRuntime.World);
        foreach (var level in new[] { NpcDifficulties.Hard, NpcDifficulties.Medium, NpcDifficulties.Easy })
        {
            for (int i = 0; i < 151; i++)
            {
                double rating = level.IsHard ? 1000 + 5 * i : LadderRules.StartRating;
                int? legend = i == 150 ? 120 : (int?)null;
                Legal(ladder.Next(new MatchRequest(99, i, i, rating, legend, new PastEncounter[0], level)), FormatType.FT_STANDARD);
                Legal(NpcWorldRuntime.WildRanked.Next(new MatchRequest(99, i, i, rating, legend, new PastEncounter[0], level)), FormatType.FT_WILD);
                Legal(NpcWorldRuntime.Casual.Next(new CasualRequest(99, i, i, 1450, new PastEncounter[0], level, i)), FormatType.FT_STANDARD);
                Legal(NpcWorldRuntime.WildCasual.Next(new CasualRequest(99, i, i, 1450, new PastEncounter[0], level, i)), FormatType.FT_WILD);
            }
        }
        Program.Require(met.Count >= 12, "different decks met: " + met.Count);
        Console.WriteLine("PASS " + id + ", " + met.Count + " different opponent decks");
    }
}
