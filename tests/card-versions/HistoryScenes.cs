using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;

internal static partial class HistoryScenes
{
    private static readonly Dictionary<string, int> Samples = new()
    {
        ["35.0.0"] = 118, ["36.0.0"] = 173, ["36.2.2"] = 176, ["36.6.3"] = 176
    };
    private static readonly List<(string Date, string Id, Action Play)> Cases = new();

    internal static void Scene(string date, string id, Action play) => Cases.Add((date, id, play));

    internal static int Run(string date)
    {
        if (PatchVersion.Parse(date) < CardVersions.MainFile)
            CardVersions.LoadPast(PatchVersion.Parse(date));
        Register();
        if (CardVersions.Date < CardVersions.MainFile) Scene(date, "printings", CheckPrintings);
        int failures = Samples.ContainsKey(date) ? CheckRows(date) : 0;
        foreach (var scene in Cases.Where(c => c.Date == date))
        {
            try { scene.Play(); Console.WriteLine($"PASS {date} {scene.Id}"); }
            catch (Exception e) { Console.WriteLine($"FAIL {date} {scene.Id} {e}"); failures++; }
        }
        return failures == 0 ? 0 : 1;
    }

    internal static bool RunAll()
    {
        Register();
        bool success = true;
        foreach (var date in PatchFiles().Select(Path.GetFileNameWithoutExtension).Concat(Samples.Keys).Concat(Cases.Select(c => c.Date)).Distinct())
        {
            var info = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet")
                info.ArgumentList.Add(typeof(HistoryScenes).Assembly.Location);
            info.ArgumentList.Add("--past");
            info.ArgumentList.Add(date);
            using var child = Process.Start(info);
            child.WaitForExit();
            success &= child.ExitCode == 0;
        }
        return success;
    }

    private static void Register()
    {
        Cataclysm();
        VioletHold();
        ReturningCards();
        PrintedEffects();
        Scene("36.0.0", "JAIL_800hp2 minions per doubled Battlecry", () =>
            Check(Cards.FromId("JAIL_800hp2")[(GameTag)2460] == 5, "Zee's Magic doubles every fifth minion"));
    }

    private static string Words(string text) => Regex.Replace(Regex.Replace(Regex.Replace(text ?? "", @"\|4\(([^,]+),[^)]+\)", "$1"), @"<[^>]+>|\[x\]| @spelldmg", ""), @"[^\p{L}\p{N}]+", " ").Trim().ToLowerInvariant();

    private static int CheckRows(string date)
    {
        string path = Path.Combine(RepoRoot.Find("facts"), "facts/samples/card-versions.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rows = doc.RootElement.EnumerateArray().Where(r => PatchVersion.Parse(r.GetProperty("start").GetString()) <= CardVersions.Date)
            .GroupBy(r => r.GetProperty("id").GetString()).Select(g => g.Last()).ToList();
        Check(rows.Count == Samples[date], $"expected {Samples[date]} card rows at {date}, got {rows.Count}");
        int errors = 0;
        foreach (var row in rows)
        {
            var id = row.GetProperty("id").GetString();
            var card = Cards.FromId(id);
            if (card == null) { Console.WriteLine($"FAIL {date} missing {id}"); errors++; continue; }
            void Compare(string key, GameTag tag)
            {
                if (row.TryGetProperty(key, out var value) && value.GetInt32() != card[tag])
                {
                    Console.WriteLine($"FAIL {date} {id} {key} expected {value} got {card[tag]}");
                    errors++;
                }
            }
            Compare("cost", GameTag.COST);
            Compare("attack", GameTag.ATK);
            Compare("health", card.Type == CardType.WEAPON ? GameTag.DURABILITY : GameTag.HEALTH);
            Compare("armor", GameTag.ARMOR);
            string expected = row.TryGetProperty("text", out var text) ? Words(text.GetString()) : "";
            // The 36.0.0 sample stops at the magnitude separator. CardDefs 245258 and
            // 249896 give the suffix. Require the exact prefix, placeholder and markup.
            if (id == "EDR_449p" && row.GetProperty("start").GetString() == "36.0.0")
            {
                string full = text.GetString() + "@</b>) less,\nbut is <b>Temporary</b>.";
                Check(card.Text == full, date + " Blessing of the Moon full Hero Power text");
                expected = Words(full);
            }
            if (Words(card.Text) != expected)
            {
                Console.WriteLine($"FAIL {date} {id} expected '{expected}' got '{Words(card.Text)}'");
                errors++;
            }
        }
        Console.WriteLine($"{date} checked {rows.Count} cards, {errors} differences");
        return errors;
    }
}
