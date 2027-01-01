using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Loader;

internal sealed class HistoryEntry
{
    internal string Name, YearName;
    internal int Year, BoosterId;
    internal string CompanionName;
    internal bool ClassSet;
    internal int ReleaseIndex = -1;
    internal CampaignEra Era;
    internal IReadOnlyList<CampaignFormat> Patches;

    internal string Id => Era.Id;
    internal bool HasCompanion => ReleaseIndex > 0;
    internal bool IncludesCompanion(int patch) => HasCompanion && patch >= ReleaseIndex;

    internal int LogoPatch(int remembered, bool companion) =>
        companion && HasCompanion ? ReleaseIndex : IncludesCompanion(remembered) ? 0 : remembered;
}

internal static class EraHistory
{
    internal static string Today => CampaignFormats.Eras.Last().Formats.Last();
    internal static string Active => LocalCardCatalog.PastFormat ?? Today;
    internal static Campaign Campaign => CampaignFormats.Current;

    private static readonly Lazy<IReadOnlyList<HistoryEntry>> entries = new Lazy<IReadOnlyList<HistoryEntry>>(Load);
    internal static IReadOnlyList<HistoryEntry> Entries => entries.Value;
    internal static void Preload() => System.Threading.Tasks.Task.Run(() => Entries);
    internal static HistoryEntry Entry(string formatId) => Entries.Single(entry => entry.Era.Formats.Contains(formatId));

    private static IReadOnlyList<HistoryEntry> Load()
    {
        using (var stream = typeof(EraHistory).Assembly.GetManifestResourceStream("SoloStone.Progression.eras-v1.json"))
        {
            var root = EmbeddedJson.Object(EmbeddedJson.Read(stream));
            if (EmbeddedJson.Integer(root, "schema") != 1) throw new InvalidDataException("Unknown era list schema.");
            var rows = EmbeddedJson.Array(root["eras"]).Cast<object>().Select(EmbeddedJson.Object).ToDictionary(row => EmbeddedJson.Text(row, "id"));
            return Campaign.Eras.Select(era => {
                var row = rows[era.Id];
                var entry = new HistoryEntry {
                    Name = EmbeddedJson.Text(row, "name"), Year = EmbeddedJson.Integer(row, "year").Value, YearName = EmbeddedJson.Text(row, "yearName"),
                    BoosterId = EmbeddedJson.Integer(row, "boosterId").Value, Era = era, Patches = era.Formats.Select(id => Campaign.FormatById[id]).ToArray()
                };
                entry.ClassSet = row.TryGetValue("classSet", out var child);
                if (!entry.ClassSet && !row.TryGetValue("miniSet", out child)) return entry;
                var release = EmbeddedJson.Object(child);
                entry.CompanionName = EmbeddedJson.Text(release, "name");
                entry.ReleaseIndex = era.Formats.ToList().IndexOf(EmbeddedJson.Text(release, "format"));
                if (!entry.HasCompanion || string.IsNullOrWhiteSpace(entry.CompanionName)) throw new InvalidDataException("Invalid second set of " + era.Id);
                return entry;
            }).ToArray();
        }
    }

    internal static string Tag(string formatId) => formatId == Today ? LocalUiText.Get("era.today", "Today") : Number(formatId);
    internal static string Number(string formatId) => formatId.Substring(formatId.LastIndexOf('-') + 1);
    internal static bool IsLater(string formatId) => Campaign.Formats.SkipWhile(format => format.Id != Active).Skip(1).Any(format => format.Id == formatId);
    internal static string Label(string formatId) => Entry(formatId).Name + " " + Tag(formatId);

    internal static string PatchOf(LocalProfile save, HistoryEntry entry)
    {
        if (save == null) return entry.Era.Formats.Contains(Today) ? Today : entry.Era.Start;
        string past = entry.Patches.Last().Id == Today ? null : entry.Id;
        string left = !save.HasVisited(past) ? entry.Era.Start : save.LastFormat(past) ?? Today;
        return entry.Era.Formats.Contains(left) ? left : entry.Era.Start;
    }
}
