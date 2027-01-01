using System.Text.Json;
using System.Text.Json.Nodes;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

if (args is ["--past", var date]) return HistoryScenes.Run(date);
bool nextPatch = args.SequenceEqual(new[] { "--next-patch" });
if (args.Length > 0 && !nextPatch) { Console.Error.WriteLine("usage: CardVersionTests [--next-patch]"); return 2; }

int failed = 0;
void Check(string what, bool ok) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + what); }
PatchVersion V(string patch) => PatchVersion.Parse(patch);
bool Rejected(Action action) { try { action(); return false; } catch (InvalidOperationException) { return true; } }

if (nextPatch) NextPatch(); else Today();
Console.WriteLine(failed == 0 ? "CARD VERSIONS ok" : $"CARD VERSIONS FAILED: {failed}");
return failed == 0 ? 0 : 1;

void Today()
{
    Check("past dates", HistoryScenes.RunAll());
    // Unity's Mono runs a type initializer earlier than .NET does, before the card file is ready.
    Check("ClientOverlay has no type initializer", typeof(ClientOverlay).TypeInitializer == null);
    var lists = CardVersionHistory.Lists;
    Check($"{lists.Count} cards have a version list, each with at least two versions", lists.Count > 0 && lists.Values.All(l => l.Count > 1));
    Check("every list belongs to a card", lists.Keys.All(id => Cards.FromId(id) != null));
    Check("a card without a list has one version", CardVersions.Of("CS2_029") == null && CardVersions.At("CS2_029", V("1.0.0")) == null);

    Check("the current date keeps all registered behaviour", lists.Keys.All(id => CardVersions.At(id, CardVersions.Date).IsRegistered));
    Check("a date outside the patch files is refused", Rejected(() => CardVersions.LoadPast(V("34.6.0"))) && Rejected(() => CardVersions.LoadPast(V("37.0.0"))));
    Check("loading another date after cards are read is refused", Rejected(() => CardVersions.LoadPast(V("35.0.0"))));
    Check("Infest the Scullery changes at patch boundaries",
        CardVersions.At("JAIL_200", V("36.2.1")) == lists["JAIL_200"][0]
        && CardVersions.At("JAIL_200", V("36.2.2")) == lists["JAIL_200"][1]
        && CardVersions.At("JAIL_200", V("36.6.2")) == lists["JAIL_200"][1]
        && CardVersions.At("JAIL_200", V("36.6.3")).IsRegistered);

    CardVersion Version(string from, string source = "test") => new CardVersion(V(from), source);
    var first = new CardVersion(PatchVersion.Zero, null);
    Check("a list without a first version is refused", Rejected(() => CardVersions.Validate("TEST", new[] { Version("8.0.0") })));
    Check("versions out of order are refused", Rejected(() => CardVersions.Validate("TEST", new[] { first, Version("9.0.0"), Version("8.0.0") })));
    Check("two versions at one patch are refused", Rejected(() => CardVersions.Validate("TEST", new[] { first, Version("9.0.0"), Version("9.0.0") })));
    Check("a version without a source is refused", Rejected(() => CardVersions.Validate("TEST", new[] { first, Version("9.0.0", " ") })));
}

void NextPatch()
{
    const string Next = "999.0.0", Axe = "CS2_106", Fireball = "CS2_029", CoreTracking = "CORE_DS1_184", CorePyromancer = "CORE_NEW1_020";
    const string Hooktail = "TIME_713", Yogg = "BE_009", Tremor = "BE_349t", Eyemaul = "BE_349";
    string factsFolder = Path.Combine(RepoRoot.Find("facts") ?? throw new DirectoryNotFoundException("facts"), "facts");
    var main = JsonNode.Parse(File.ReadAllText(Path.Combine(factsFolder, "violet-hold-2026-09.json")));
    var before = main["overlay"]["cards"].AsArray().Where(r => r["snapshot"] == null).ToDictionary(r => (string)r["id"], r => r);
    foreach (var file in Directory.Exists(Path.Combine(factsFolder, "patches")) ? Directory.GetFiles(Path.Combine(factsFolder, "patches"), "*.json").Where(f => V(Path.GetFileNameWithoutExtension(f)) > CardVersions.MainFile).OrderBy(f => V(Path.GetFileNameWithoutExtension(f))) : Enumerable.Empty<string>())
        foreach (var row in JsonNode.Parse(File.ReadAllText(file))["cards"].AsArray()) before[(string)row["id"]] = row;
    JsonNode Row(string id, GameTag tag, int change)
    {
        var row = before[id].DeepClone();
        var pair = row["tags"].AsArray().Single(t => (int)t[0] == (int)tag);
        pair[1] = (int)pair[1] + change;
        return row;
    }
    int Was(string id, GameTag tag) => (int)before[id]["tags"].AsArray().Single(t => (int)t[0] == (int)tag)[1];
    JsonNode Base(string id, Action<Dictionary<int, int>> edit)
    {
        var row = main["cards"].AsArray().Single(r => (string)r["id"] == id).DeepClone();
        var tags = row["tags"].AsArray().Where(t => t[1].GetValueKind() == JsonValueKind.Number).ToDictionary(t => (int)t[0], t => (int)t[1]);
        edit(tags);
        row["tags"] = new JsonArray(tags.OrderBy(t => t.Key).Select(t => (JsonNode)new JsonArray(t.Key, t.Value)).ToArray());
        row["text"] ??= "";
        return row;
    }
    var axe = Base(Axe, t => { t.Remove((int)GameTag.DURABILITY); t[(int)GameTag.HEALTH] = 7; });
    var fireball = Base(Fireball, t => t[(int)GameTag.COST] = 9);
    var eyemaul = before[Eyemaul].DeepClone();
    eyemaul["text"] = ((string)eyemaul["text"]) + " (new)";
    var added = before[Eyemaul].DeepClone();
    added["id"] = "TEST_NEW_001"; added["dbf"] = 9999001; added["name"] = "A new card";
    var patch = new JsonObject
    {
        ["schemaVersion"] = 1, ["patch"] = Next, ["source"] = "test",
        ["cards"] = new JsonArray(Row(Hooktail, GameTag.COST, 1), Row(Yogg, GameTag.COST, 1), Row(Tremor, GameTag.HEALTH, 1), eyemaul, added, axe, fireball),
    };
    Check("a patch that today's game already plays can't be tried out", Rejected(() => CardVersions.Preview = new CardVersions.PatchPreview { Patch = V("37.0.2") }));
    var drawTwo = CardVersionHistory.Play(() => new Power { PowerTask = new DrawTask(2) });
    CardVersions.Preview = new CardVersions.PatchPreview
    {
        Patch = V(Next), Facts = patch.ToJsonString(),
        Versions = new Dictionary<string, CardVersion>
        {
            ["CS2_004"] = new CardVersion(V(Next), "test: a card without a list", drawTwo),
            [Hooktail] = new CardVersion(V(Next), "test: a card module", drawTwo),
            [CoreTracking] = new CardVersion(V(Next), "test: a Core reprint", drawTwo),
            [CorePyromancer] = new CardVersion(V(Next), "test: a rebalanced Core card", drawTwo),
            ["CATA_479e"] = new CardVersion(V(Next), "test: a card with a list", CardVersionHistory.Play(() => new Power { Enchant = new Enchant(Effects.SetAttackHealth(7)) })),
        },
    };

    Check("the game plays the new patch", CardVersions.Date == V(Next));
    Check("new costs, stats and text play", new[] { Hooktail, Yogg }.All(id => Cards.FromId(id).Cost == Was(id, GameTag.COST) + 1)
        && Cards.FromId(Tremor)[GameTag.HEALTH] == Was(Tremor, GameTag.HEALTH) + 1 && Cards.FromId(Eyemaul).Text.Contains("(new)"));
    Check("a base weapon keeps a durability and a base spell gets its new cost", Cards.FromId(Axe)[GameTag.DURABILITY] == 7 && Cards.FromId(Fireball).Cost == 9);
    Check("a changed card keeps its script", Cards.FromId(Eyemaul).Power?.Trigger != null && Cards.FromId(Hooktail).Implemented);
    Check("a card new in the patch exists", Cards.FromId("TEST_NEW_001")?.Name == "A new card");
    var named = patch["cards"].AsArray().Select(r => (string)r["id"]).ToHashSet();
    var other = before.Where(r => !named.Contains(r.Key) && Cards.FromId(r.Key) != null).Where(r =>
        r.Value["tags"].AsArray().Any(t => (int)t[0] == (int)GameTag.COST && (int)t[1] != Cards.FromId(r.Key)[GameTag.COST])).Select(r => r.Key).ToList();
    Check("no other overlay card's cost moved" + (other.Count == 0 ? "" : ": " + string.Join(" ", other.Take(8))), other.Count == 0);

    Check("the new behaviour plays, and the Core reprint follows it", Cards.FromId("CS2_004").Power.PowerTask is DrawTask
        && ReferenceEquals(Cards.FromId("CS2_004").Power, Cards.FromId("CORE_CS2_004").Power));
    foreach (string id in new[] { Hooktail, CoreTracking, CorePyromancer })
        Check("the new behaviour plays on " + id + ", which a registry gives its script", Cards.FromId(id).Power?.PowerTask is DrawTask);
    Check("the original of a changed Core reprint keeps its own", !(Cards.FromId("DS1_184").Power?.PowerTask is DrawTask));
    Check("a new version replaces the previous enchantment", Cards.FromId("CATA_479e").Power.Enchant.Effects.Single(e => e.Tag == GameTag.ATK).Value == 7);
    Check("the older versions are still there",
        CardVersions.At("CS2_004", V("37.0.2")).IsRegistered && CardVersions.Of("CATA_479e").Count == CardVersionHistory.Lists["CATA_479e"].Count + 1
        && ReferenceEquals(CardVersions.At("CATA_479e", V("35.2.2")), CardVersionHistory.Lists["CATA_479e"][1]));
}
