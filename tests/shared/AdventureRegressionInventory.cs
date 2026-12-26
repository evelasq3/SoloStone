// SPDX-License-Identifier: AGPL-3.0-only
// Shared C# adventure scenario inventory and capability adapters consumed by:
//   - Public CI tier: tests/adventure (catalog completeness, engine invariants, effect witnesses, JSON export)
//   - Client-backed offline tier: tests/native-match (--adventure-regression-only)
//   - Private live lab runner: private/tools/adventure_sweep.py (via --export-inventory JSON)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineGame = SabberStoneCore.Model.Game;

internal sealed class AdventureCapabilities
{
    public bool HasPersistentDeck { get; set; }
    public bool HasPassives { get; set; }
    public bool HasTaverns { get; set; }
    public bool HasBossCheckpoints { get; set; }
    public bool HasSignatureTreasures { get; set; }
    public bool HasHeroPowerSelection { get; set; }
    public bool HasAnomalies { get; set; }
    public bool HasShrine { get; set; }
}

internal interface IAdventureAdapter
{
    string Name { get; }
    AdventureCapabilities Capabilities { get; }
    bool Supports(RunDefinition definition);
}

internal sealed class RunAdapter : IAdventureAdapter
{
    public string Name => "Run";
    public AdventureCapabilities Capabilities { get; } = new AdventureCapabilities {
        HasPersistentDeck = true,
        HasPassives = true,
        HasTaverns = true,
        HasBossCheckpoints = true,
        HasSignatureTreasures = true,
        HasHeroPowerSelection = true,
        HasAnomalies = true,
        HasShrine = false,
    };
    public bool Supports(RunDefinition definition) =>
        definition != null && definition.Rounds.Count > 1 && !definition.Client.SkipHeroSelect;
}

internal sealed class WingCampaignAdapter : IAdventureAdapter
{
    public string Name => "WingCampaign";
    public AdventureCapabilities Capabilities { get; } = new AdventureCapabilities {
        HasPersistentDeck = false,
        HasPassives = false,
        HasTaverns = false,
        HasBossCheckpoints = false,
        HasSignatureTreasures = false,
        HasHeroPowerSelection = false,
        HasAnomalies = false,
        HasShrine = false,
    };
    public bool Supports(RunDefinition definition) =>
        definition != null && definition.Client.ScenarioWings && !definition.SupportsSignatureTreasure;
}

internal sealed class ClassChallengeAdapter : IAdventureAdapter
{
    public string Name => "ClassChallenge";
    public AdventureCapabilities Capabilities { get; } = new AdventureCapabilities {
        HasPersistentDeck = false,
        HasPassives = false,
        HasTaverns = false,
        HasBossCheckpoints = false,
        HasSignatureTreasures = false,
        HasHeroPowerSelection = false,
        HasAnomalies = false,
        HasShrine = false,
    };
    public bool Supports(RunDefinition definition) =>
        definition != null && definition.Rounds.Count == 1 && definition.Classes.Count > 1;
}

internal sealed class ScriptedEncounterAdapter : IAdventureAdapter
{
    public string Name => "ScriptedEncounter";
    public AdventureCapabilities Capabilities { get; } = new AdventureCapabilities {
        HasPersistentDeck = false,
        HasPassives = false,
        HasTaverns = false,
        HasBossCheckpoints = false,
        HasSignatureTreasures = false,
        HasHeroPowerSelection = false,
        HasAnomalies = false,
        HasShrine = false,
    };
    public bool Supports(RunDefinition definition) =>
        definition != null && definition.Rounds.Count == 1 && definition.Classes.Count == 1;
}

internal sealed class ShrineRunAdapter : IAdventureAdapter
{
    public string Name => "ShrineRun";
    public AdventureCapabilities Capabilities { get; } = new AdventureCapabilities {
        HasPersistentDeck = true,
        HasPassives = false,
        HasTaverns = false,
        HasBossCheckpoints = false,
        HasSignatureTreasures = false,
        HasHeroPowerSelection = false,
        HasAnomalies = false,
        HasShrine = true,
    };
    public bool Supports(RunDefinition definition) =>
        definition != null && definition.Classes.Any(cls => cls.StartingBoard.Count > 0);
}

internal sealed class AdventureStagePayload
{
    public string Mode { get; set; }
    public string Difficulty { get; set; }
    public string Chapter { get; set; }
    public string Hero { get; set; }
    public int Round { get; set; } = 1;
    public string Boss { get; set; }
    public int? BossHealth { get; set; }
    public bool? Tavern { get; set; }
    public string TavernId { get; set; }
    public List<string> Passives { get; set; } = new List<string>();
    public List<string> AddCards { get; set; } = new List<string>();
    public int? NextBossBonusMana { get; set; }
    public int? NextBossExtraDraws { get; set; }
    public bool? Vip { get; set; }
    public bool UnlockAll { get; set; } = true;
    public int Seed { get; set; }
    public int MatchSeed { get; set; }
    public string PreviousMatchMode { get; set; }
}

internal sealed class AdventureReceipt
{
    public bool Available { get; set; }
    public bool Staged { get; set; }
    public bool Offered { get; set; }
    public bool Played { get; set; }
    public bool Triggered { get; set; }
    public bool EffectVerified { get; set; }
    public bool Settled { get; set; }
    public bool LiveVerified { get; set; }
}

internal sealed class AdventureScenarioCase
{
    public string CaseId { get; set; }
    public string Adapter { get; set; }
    public string Mode { get; set; }
    public string Difficulty { get; set; }
    public string ChapterId { get; set; }
    public string Category { get; set; }
    public int RunSeed { get; set; }
    public int MatchSeed { get; set; }
    public string BatchClass { get; set; } // isolated | disjoint-passive | disjoint-active
    public int MaxBatchSize { get; set; } = 1;
    public string ExpectedSettledScene { get; set; } = "ADVENTURE";
    public string ExpectedHostCardId { get; set; }
    public string EffectWitness { get; set; }
    public List<string> CardIds { get; set; } = new List<string>();
    public List<string> Tags { get; set; } = new List<string>();
    public List<string> ScriptedActions { get; set; } = new List<string>();
    public AdventureStagePayload Stage { get; set; }
    public AdventureReceipt Receipt { get; set; } = new AdventureReceipt();
}

internal sealed class AdventureInventoryDocument
{
    public string Schema { get; set; } = "solostone.adventure-inventory/1";
    public List<string> Adapters { get; set; } = new List<string>();
    public Dictionary<string, AdventureCapabilities> AdapterCapabilities { get; set; } = new Dictionary<string, AdventureCapabilities>();
    public List<AdventureScenarioCase> Cases { get; set; } = new List<AdventureScenarioCase>();
}

internal static class AdventureRegressionInventory
{
    internal static readonly IReadOnlyList<IAdventureAdapter> Adapters = new IAdventureAdapter[] {
        new RunAdapter(),
        new WingCampaignAdapter(),
        new ClassChallengeAdapter(),
        new ScriptedEncounterAdapter(),
        new ShrineRunAdapter(),
    };

    private static readonly string[] IsolatedPassiveMarkers = {
        "DALA_740", // Wondrous Wisdomball (RNG / multi-trigger policy)
        "DALA_733", // Scepter of Summoning (global minion cost modifier)
        "DALA_735", // Robes of Gaudiness (global cost modifier + play limit)
        "DALA_728", "DALA_731", "DALA_736", "DALA_737", // interacting cost/opening/hand/board passives
        "ULDA_011", // VIP Membership (Tavern / Start-of-Game declaration)
        "LOOTA_803", "LOOTA_824", "DALA_719", "DALA_721", "DALA_724", "DALA_725", // cost/opening/hand/board rules
        "ULDA_302", "ULDA_111", "ULDA_013", "ULDA_040", "ULDA_407", // Start-of-Game / special opening cards
    };

    private static bool IsIsolatedCard(string id)
    {
        if (IsolatedPassiveMarkers.Contains(id)) return true;
        if (Cards.TryFromId(id, out var card) && !string.IsNullOrEmpty(card.Text))
        {
            string t = card.Text.ToLowerInvariant();
            if (t.Contains("start of game") || t.Contains("cost") || t.Contains("opening")
                || t.Contains("mulligan") || t.Contains("random") || t.Contains("twice")
                || t.Contains("extra turn") || t.Contains("draw") || t.Contains("mana"))
                return true;
        }
        return false;
    }

    internal static IAdventureAdapter AdapterFor(RunDefinition definition) =>
        Adapters.FirstOrDefault(a => a is ShrineRunAdapter && a.Supports(definition))
        ?? Adapters.FirstOrDefault(a => a.Supports(definition))
        ?? Adapters[0];

    private static int StableHash(string text)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char ch in text)
            {
                hash ^= ch;
                hash *= 16777619u;
            }
            return (int)(hash & 0x7fffffff);
        }
    }

    private static int FixedSeed(string caseId, int salt) =>
        (Math.Abs(StableHash(caseId + "#" + salt)) % 900_000) + 1000;

    internal static (int BobSeed, int BartSeed) FindHeistTavernSeeds()
    {
        int bob = 0, bart = 0;
        for (int s = 1; s < 1000; s++)
        {
            bool alt = new Random(StableSeed.Derive(s, 4, 0x54415645)).Next(20) == 0;
            if (!alt && bob == 0) bob = s;
            if (alt && bart == 0) bart = s;
            if (bob != 0 && bart != 0) break;
        }
        return (bob, bart);
    }

    internal static AdventureInventoryDocument Build(IEnumerable<RunDefinition> definitions = null)
    {
        var doc = new AdventureInventoryDocument();
        foreach (var adapter in Adapters)
        {
            doc.Adapters.Add(adapter.Name);
            doc.AdapterCapabilities[adapter.Name] = adapter.Capabilities;
        }

        var defs = (definitions ?? LoadCampaignDefinitions()).ToArray();
        var (bobSeed, bartSeed) = FindHeistTavernSeeds();

        foreach (var def in defs.OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            var adapter = AdapterFor(def);
            bool isHeist = def.Id == "dalaran-heist";
            bool isTombs = def.Id == "tombs-of-terror";
            if (!isHeist && !isTombs) continue;

            // 1. Chapters & twists (normal + heroic where enabled)
            foreach (var chapter in def.Chapters.OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                foreach (var diff in new[] { RunDifficulty.Normal, RunDifficulty.Heroic })
                {
                    if (chapter.Mission(diff) <= 0) continue;
                    string diffName = diff == RunDifficulty.Heroic ? "heroic" : "normal";
                    string caseId = $"{def.Id}/{chapter.Id}/{diffName}/chapter-start";
                    int runSeed = FixedSeed(caseId, 1);
                    int matchSeed = FixedSeed(caseId, 2);
                    var hero = chapter.FixedHeroId ?? def.Classes[0].Hero;
                    bool isFinale = TombsCampaign.IsFinale(chapter);
                    doc.Cases.Add(new AdventureScenarioCase {
                        CaseId = caseId,
                        Adapter = adapter.Name,
                        Mode = def.Id,
                        Difficulty = diffName,
                        ChapterId = chapter.Id,
                        Category = "chapter",
                        RunSeed = runSeed,
                        MatchSeed = matchSeed,
                        BatchClass = "isolated",
                        MaxBatchSize = 1,
                        ExpectedSettledScene = "ADVENTURE",
                        EffectWitness = isFinale ? "finale-no-mulligan-hand5-mana2" : "mulligan-3-or-4-cards-and-turn1-options",
                        Tags = isFinale ? new List<string> { "chapter", "finale", diffName } : new List<string> { "chapter", "mulligan", diffName },
                        ScriptedActions = isFinale
                            ? new List<string> { "open-adventure", "enter-fight", "verify-turn1", "concede", "verify-settled-adventure" }
                            : new List<string> { "open-adventure", "enter-fight", "verify-mulligan", "mulligan-keep", "verify-turn1", "concede", "verify-settled-adventure" },
                        Stage = new AdventureStagePayload {
                            Mode = def.Id, Difficulty = diffName, Chapter = chapter.Id, Hero = hero,
                            Round = 1, UnlockAll = true, Seed = runSeed, MatchSeed = matchSeed,
                        },
                        Receipt = new AdventureReceipt { Available = true },
                    });
                }
            }

            // 2. Taverns (driven by adapter capability HasTaverns)
            if (adapter.Capabilities.HasTaverns)
            foreach (var chapter in def.Chapters.OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                foreach (var tavern in chapter.Taverns.OrderBy(t => t.Id, StringComparer.Ordinal))
                {
                    if (tavern.Mission(RunDifficulty.Normal) <= 0) continue;
                    string primaryHost = def.Boss(tavern.HostBossId).Hero;
                    string caseId = $"{def.Id}/{chapter.Id}/normal/tavern/{tavern.Id}";
                    int runSeed = isHeist && tavern.Id == "tavern-3" ? bobSeed : FixedSeed(caseId, 1);
                    int matchSeed = FixedSeed(caseId, 2);
                    doc.Cases.Add(new AdventureScenarioCase {
                        CaseId = caseId,
                        Adapter = adapter.Name,
                        Mode = def.Id,
                        Difficulty = "normal",
                        ChapterId = chapter.Id,
                        Category = "tavern",
                        RunSeed = runSeed,
                        MatchSeed = matchSeed,
                        BatchClass = "isolated",
                        MaxBatchSize = 1,
                        ExpectedSettledScene = "ADVENTURE",
                        ExpectedHostCardId = primaryHost,
                        EffectWitness = "tavern-exit-settles-to-adventure-not-draft",
                        CardIds = new List<string> { primaryHost },
                        Tags = isHeist && chapter.Id == "dalaran-bank" && tavern.Id == "tavern-3"
                            ? new List<string> { "tavern", "batch-d-proof", "prev-arena" }
                            : new List<string> { "tavern" },
                        ScriptedActions = new List<string> { "open-adventure", "enter-fight", "verify-host", "end-turn", "verify-settled-adventure" },
                        Stage = new AdventureStagePayload {
                            Mode = def.Id, Difficulty = "normal", Chapter = chapter.Id,
                            Hero = chapter.FixedHeroId ?? def.Classes[0].Hero,
                            Round = Math.Max(1, tavern.AfterRound + 1),
                            Tavern = true, TavernId = tavern.Id, UnlockAll = true,
                            Seed = runSeed, MatchSeed = matchSeed,
                            PreviousMatchMode = isHeist && chapter.Id == "dalaran-bank" && tavern.Id == "tavern-3" ? "arena" : null,
                        },
                        Receipt = new AdventureReceipt { Available = true },
                    });

                    if (isHeist && tavern.AlternateHostBossId != null && chapter.Id == "dalaran-bank" && tavern.Id == "tavern-3")
                    {
                        string altHost = def.Boss(tavern.AlternateHostBossId).Hero;
                        string altId = $"{def.Id}/{chapter.Id}/normal/tavern/{tavern.Id}-alt-host";
                        int altMatchSeed = FixedSeed(altId, 2);
                        doc.Cases.Add(new AdventureScenarioCase {
                            CaseId = altId,
                            Adapter = adapter.Name,
                            Mode = def.Id,
                            Difficulty = "normal",
                            ChapterId = chapter.Id,
                            Category = "tavern",
                            RunSeed = bartSeed,
                            MatchSeed = altMatchSeed,
                            BatchClass = "isolated",
                            MaxBatchSize = 1,
                            ExpectedSettledScene = "ADVENTURE",
                            ExpectedHostCardId = altHost,
                            EffectWitness = "alt-tavern-exit-settles-to-adventure-not-draft",
                            CardIds = new List<string> { altHost },
                            Tags = new List<string> { "tavern", "batch-d-proof", "prev-arena", "alt-host" },
                            ScriptedActions = new List<string> { "open-adventure", "enter-fight", "verify-host", "end-turn", "verify-settled-adventure" },
                            Stage = new AdventureStagePayload {
                                Mode = def.Id, Difficulty = "normal", Chapter = chapter.Id,
                                Hero = chapter.FixedHeroId ?? def.Classes[0].Hero,
                                Round = Math.Max(1, tavern.AfterRound + 1),
                                Tavern = true, TavernId = tavern.Id, UnlockAll = true,
                                AddCards = Enumerable.Repeat("GVG_085", 5).ToList(),
                                Seed = bartSeed, MatchSeed = altMatchSeed,
                                PreviousMatchMode = "arena",
                            },
                            Receipt = new AdventureReceipt { Available = true },
                        });
                    }
                }
            }

            // 3. Plague Lord / persistent boss checkpoints (driven by adapter capability HasBossCheckpoints)
            if (adapter.Capabilities.HasBossCheckpoints)
            foreach (var chapter in def.Chapters.Where(c => c.PersistBossHealth).OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                string bossId = chapter.PersistentBossId ?? chapter.BossIds?.LastOrDefault();
                if (bossId == null) continue;
                var boss = def.Boss(bossId);
                int maxHp = boss.Health > 0 ? boss.Health : 300;
                int[] checkpoints = { maxHp, Math.Max(1, (maxHp * 2) / 3), Math.Max(1, maxHp / 3) };
                foreach (int hp in checkpoints)
                {
                    string caseId = $"{def.Id}/{chapter.Id}/normal/boss-checkpoint/{bossId}-hp{hp}";
                    int runSeed = FixedSeed(caseId, 1);
                    int matchSeed = FixedSeed(caseId, 2);
                    string expectedHost = def.BossPhaseHeroResolver != null
                        ? def.BossPhaseHeroResolver(boss.Hero, RunEncounterSpec.PhaseAt(hp, boss.PhaseThresholds))
                        : boss.Hero;
                    doc.Cases.Add(new AdventureScenarioCase {
                        CaseId = caseId,
                        Adapter = adapter.Name,
                        Mode = def.Id,
                        Difficulty = "normal",
                        ChapterId = chapter.Id,
                        Category = "boss-checkpoint",
                        RunSeed = runSeed,
                        MatchSeed = matchSeed,
                        BatchClass = "isolated",
                        MaxBatchSize = 1,
                        ExpectedSettledScene = "ADVENTURE",
                        ExpectedHostCardId = expectedHost,
                        EffectWitness = "boss-starts-at-checkpoint-health-and-phase",
                        CardIds = new List<string> { expectedHost },
                        Tags = new List<string> { "boss-checkpoint", "phase-swap" },
                        ScriptedActions = new List<string> { "open-adventure", "enter-fight", "verify-boss-health", "mulligan-keep", "verify-turn1", "concede", "verify-settled-adventure" },
                        Stage = new AdventureStagePayload {
                            Mode = def.Id, Difficulty = "normal", Chapter = chapter.Id,
                            Hero = chapter.FixedHeroId ?? def.Classes[0].Hero,
                            Round = def.RoundsFor(chapter.Id).Count,
                            Boss = bossId, BossHealth = hp, UnlockAll = true,
                            Seed = runSeed, MatchSeed = matchSeed,
                        },
                        Receipt = new AdventureReceipt { Available = true },
                    });
                }
            }

            // 4. Batch D proof cases for Tea Time (Tombs) and Wisdomball (Heist)
            if (isTombs)
            {
                string caseId = "tombs-of-terror/lost-city/normal/opening-bonus/tea-time-ULDA_504";
                int runSeed = FixedSeed(caseId, 1);
                int matchSeed = FixedSeed(caseId, 2);
                doc.Cases.Add(new AdventureScenarioCase {
                    CaseId = caseId,
                    Adapter = adapter.Name,
                    Mode = def.Id,
                    Difficulty = "normal",
                    ChapterId = "lost-city",
                    Category = "opening-bonus",
                    RunSeed = runSeed,
                    MatchSeed = matchSeed,
                    BatchClass = "isolated",
                    MaxBatchSize = 1,
                    ExpectedSettledScene = "ADVENTURE",
                    EffectWitness = "mulligan-3-cards-then-turn1-6-cards-5-mana-bonus-cleared",
                    CardIds = new List<string> { "ULDA_504" },
                    Tags = new List<string> { "mulligan", "opening-draw", "batch-d-proof" },
                    ScriptedActions = new List<string> { "open-adventure", "enter-fight", "verify-mulligan-count-3", "mulligan-keep", "verify-turn1-hand-6-mana-5", "concede", "verify-bonus-cleared" },
                    Stage = new AdventureStagePayload {
                        Mode = def.Id, Difficulty = "normal", Chapter = "lost-city",
                        Hero = def.Classes[0].Hero, Round = 2,
                        NextBossBonusMana = 4, NextBossExtraDraws = 2, Vip = true,
                        UnlockAll = true, Seed = runSeed, MatchSeed = matchSeed,
                    },
                    Receipt = new AdventureReceipt { Available = true },
                });
            }

            // 5. Passive treasures (driven by adapter capability HasPassives; isolate cost/opening/RNG/Wisdomball)
            var defaultChapter = def.Chapters[0];
            if (adapter.Capabilities.HasPassives)
            foreach (string id in def.PassiveTreasures.OrderBy(x => x, StringComparer.Ordinal))
            {
                bool isolated = IsIsolatedCard(id);
                string caseId = $"{def.Id}/{defaultChapter.Id}/normal/passive/{id}";
                int runSeed = FixedSeed(caseId, 1);
                int matchSeed = FixedSeed(caseId, 2);
                var tags = new List<string> { "passive" };
                if (id == "DALA_740") { tags.Add("rng"); tags.Add("batch-d-proof"); }
                doc.Cases.Add(new AdventureScenarioCase {
                    CaseId = caseId,
                    Adapter = adapter.Name,
                    Mode = def.Id,
                    Difficulty = "normal",
                    ChapterId = defaultChapter.Id,
                    Category = "passive",
                    RunSeed = runSeed,
                    MatchSeed = matchSeed,
                    BatchClass = isolated ? "isolated" : "disjoint-passive",
                    MaxBatchSize = isolated ? 1 : 3,
                    ExpectedSettledScene = "ADVENTURE",
                    EffectWitness = id == "DALA_740"
                        ? "wisdomball-cooldown-and-post-attack-timing"
                        : "passive-present-and-match-starts-cleanly",
                    CardIds = new List<string> { id },
                    Tags = tags,
                    ScriptedActions = new List<string> { "open-adventure", "enter-fight", "mulligan-keep", "verify-passive-active", "end-turn", "end-turn", "concede", "verify-settled-adventure" },
                    Stage = new AdventureStagePayload {
                        Mode = def.Id, Difficulty = "normal", Chapter = defaultChapter.Id,
                        Hero = defaultChapter.FixedHeroId ?? def.Classes[0].Hero,
                        Round = 1, Passives = new List<string> { id }, UnlockAll = true,
                        Seed = runSeed, MatchSeed = matchSeed,
                    },
                    Receipt = new AdventureReceipt { Available = true },
                });
            }

            // 6. Active treasures (driven by adapter capability HasPersistentDeck; isolate interacting cards)
            if (adapter.Capabilities.HasPersistentDeck)
            foreach (string id in def.ActiveTreasures.OrderBy(x => x, StringComparer.Ordinal))
            {
                bool isolated = IsIsolatedCard(id);
                string caseId = $"{def.Id}/{defaultChapter.Id}/normal/active/{id}";
                int runSeed = FixedSeed(caseId, 1);
                int matchSeed = FixedSeed(caseId, 2);
                doc.Cases.Add(new AdventureScenarioCase {
                    CaseId = caseId,
                    Adapter = adapter.Name,
                    Mode = def.Id,
                    Difficulty = "normal",
                    ChapterId = defaultChapter.Id,
                    Category = "active",
                    RunSeed = runSeed,
                    MatchSeed = matchSeed,
                    BatchClass = isolated ? "isolated" : "disjoint-active",
                    MaxBatchSize = isolated ? 1 : 3,
                    ExpectedSettledScene = "ADVENTURE",
                    EffectWitness = "active-treasure-in-deck-and-wire-safe",
                    CardIds = new List<string> { id },
                    Tags = new List<string> { "active" },
                    ScriptedActions = new List<string> { "open-adventure", "enter-fight", "mulligan-keep", "verify-deck-contains-card", "concede", "verify-settled-adventure" },
                    Stage = new AdventureStagePayload {
                        Mode = def.Id, Difficulty = "normal", Chapter = defaultChapter.Id,
                        Hero = defaultChapter.FixedHeroId ?? def.Classes[0].Hero,
                        Round = 1, AddCards = new List<string> { id }, UnlockAll = true,
                        Seed = runSeed, MatchSeed = matchSeed,
                    },
                    Receipt = new AdventureReceipt { Available = true },
                });
            }
        }

        return doc;
    }

    internal static IReadOnlyList<RunDefinition> LoadCampaignDefinitions()
    {
        NpcWorldJson.Parser ??= MiniJSON.Json.Deserialize;
        var list = new List<RunDefinition>();
        using (var stream = typeof(RunDefinition).Assembly.GetManifestResourceStream("SoloStone.Runs.dalaran-heist-v1.json"))
        {
            if (stream != null)
            {
                var json = System.Text.Json.Nodes.JsonNode.Parse(stream);
                json["enabled"] = true;
                list.Add(RunDefinition.Parse(json.ToJsonString()));
            }
        }
        list.Add(TombsCampaign.Load());
        return list;
    }

    internal static void ExportJson(string path, IEnumerable<RunDefinition> definitions = null)
    {
        var doc = Build(definitions);
        var opts = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonSerializer.Serialize(doc, opts));
        Console.WriteLine($"EXPORTED adventure inventory: {doc.Cases.Count} cases -> {full}");
    }

    private static void Check(bool ok, string caseId, int runSeed, int matchSeed, string detail)
    {
        if (!ok)
        {
            string replay = $"dotnet run --project tests/adventure/AdventureTests.csproj -c Release -- --case {caseId} --run-seed {runSeed} --match-seed {matchSeed}";
            throw new InvalidOperationException($"FAIL [{caseId}] runSeed={runSeed} matchSeed={matchSeed}: {detail} | Replay: {replay}");
        }
    }

    internal static void RunPublicCi(IEnumerable<RunDefinition> definitions = null)
    {
        var doc = Build(definitions);
        Check(doc.Adapters.Count == 5, "inventory/adapters", 0, 0, "expected 5 capability adapters");
        Check(doc.Cases.Select(c => c.CaseId).Distinct(StringComparer.Ordinal).Count() == doc.Cases.Count,
            "inventory/unique-ids", 0, 0, "duplicate case IDs found");

        var heistCount = doc.Cases.Count(c => c.Mode == "dalaran-heist");
        var tombsCount = doc.Cases.Count(c => c.Mode == "tombs-of-terror");
        Check(heistCount > 0 && tombsCount > 0, "inventory/modes", 0, 0,
            $"expected Dalaran Heist and Tombs cases, got heist={heistCount} tombs={tombsCount}");

        // Verify batching safety invariants: Wisdomball, cost/opening/RNG passives, Tea Time, Taverns, and Boss checkpoints must stay isolated (batch=1).
        foreach (var c in doc.Cases)
        {
            if (c.Category is "tavern" or "opening-bonus" or "boss-checkpoint" or "chapter"
                || c.CardIds.Any(IsIsolatedCard))
            {
                Check(c.BatchClass == "isolated" && c.MaxBatchSize == 1, c.CaseId, c.RunSeed, c.MatchSeed,
                    $"unsafe batching class {c.BatchClass}/{c.MaxBatchSize}");
            }
            Check(c.RunSeed > 0 && c.MatchSeed > 0, c.CaseId, c.RunSeed, c.MatchSeed, "seeds must be positive");
            Check(!string.IsNullOrEmpty(c.EffectWitness), c.CaseId, c.RunSeed, c.MatchSeed, "missing effect witness");
            Check(c.Receipt.Available, c.CaseId, c.RunSeed, c.MatchSeed, "receipt must record available=true");
        }
        // Verify capability adapters declare distinct, accurate capability flags and generated categories honor them.
        Check(doc.AdapterCapabilities["Run"].HasPassives && doc.AdapterCapabilities["Run"].HasTaverns
            && !doc.AdapterCapabilities["WingCampaign"].HasPersistentDeck
            && doc.AdapterCapabilities["ShrineRun"].HasShrine,
            "inventory/capabilities", 0, 0, "adapter capabilities drifted from contract");
        foreach (var c in doc.Cases)
        {
            var caps = doc.AdapterCapabilities[c.Adapter];
            if (c.Category == "tavern") Check(caps.HasTaverns, c.CaseId, c.RunSeed, c.MatchSeed, "tavern emitted without HasTaverns capability");
            if (c.Category == "boss-checkpoint")
            {
                Check(caps.HasBossCheckpoints, c.CaseId, c.RunSeed, c.MatchSeed, "checkpoint emitted without HasBossCheckpoints capability");
                if (c.Mode == "tombs-of-terror")
                {
                    if (c.Stage.BossHealth == 200) Check(c.ExpectedHostCardId.EndsWith("h2", StringComparison.Ordinal), c.CaseId, c.RunSeed, c.MatchSeed, $"hp200 checkpoint expected phase-2 hero (*h2), got {c.ExpectedHostCardId}");
                    if (c.Stage.BossHealth == 100) Check(c.ExpectedHostCardId.EndsWith("h3", StringComparison.Ordinal), c.CaseId, c.RunSeed, c.MatchSeed, $"hp100 checkpoint expected phase-3 hero (*h3), got {c.ExpectedHostCardId}");
                    if (c.Stage.BossHealth == 300) Check(c.ExpectedHostCardId.EndsWith("h", StringComparison.Ordinal), c.CaseId, c.RunSeed, c.MatchSeed, $"hp300 checkpoint expected base hero (*h), got {c.ExpectedHostCardId}");
                }
            }
            if (c.Category == "passive") Check(caps.HasPassives, c.CaseId, c.RunSeed, c.MatchSeed, "passive emitted without HasPassives capability");
            if (c.Category == "active") Check(caps.HasPersistentDeck, c.CaseId, c.RunSeed, c.MatchSeed, "active emitted without HasPersistentDeck capability");
        }
        // Verify capability gating suppresses non-applicable categories (e.g., if a Run has HasTaverns=false or HasPassives=false).
        var wingCaps = doc.AdapterCapabilities["WingCampaign"];
        Check(!wingCaps.HasTaverns && !wingCaps.HasPassives && !wingCaps.HasBossCheckpoints && !wingCaps.HasPersistentDeck,
            "inventory/wing-campaign-gates", 0, 0, "WingCampaign adapter must disable run-only categories");

        // Verify all 3 Batch D proof cases are represented in the shared inventory.
        var proofCases = doc.Cases.Where(c => c.Tags.Contains("batch-d-proof")).Select(c => c.CaseId).ToArray();
        Check(proofCases.Any(id => id.Contains("tavern-3-alt-host")) && proofCases.Any(id => id.Contains("tavern-3"))
            && proofCases.Any(id => id.Contains("ULDA_504")) && proofCases.Any(id => id.Contains("DALA_740")),
            "inventory/batch-d-proof", 0, 0, "missing one or more Batch D proof cases: " + string.Join(", ", proofCases));

        // Deterministic engine witness checks that pass cleanly on both pre-fix and post-fix trees.
        var defs = (definitions ?? LoadCampaignDefinitions()).ToArray();
        foreach (var def in defs)
        {
            var admission = RunAdmission.Evaluate(def, id => Cards.TryFromId(id, out var card) && card.Implemented,
                id => Cards.TryFromId(id, out _), RunClassCards.ClassCards);
            Check(admission.IsReady, $"{def.Id}/admission", 0, 0, string.Join(" | ", admission.Report()));
            var engine = new RunEngine(admission, difficulty: RunDifficulty.Normal);
            RunLoadout loadout = null;
            string[] starter = null;
            if (def.Id == "tombs-of-terror")
            {
                var ex = TombsCampaign.Explorers[0];
                loadout = new RunLoadout { HeroId = ex.Hero, HeroPowerId = ex.Powers[0], SignatureTreasureId = ex.Treasures[0] };
                starter = Enumerable.Repeat("CS2_182", 10).ToArray();
            }
            var run = engine.Start(def.Classes[0].Class, def.Classes[0].Hero, 42, chapterId: def.Chapters[0].Id,
                loadout: loadout, starterDeck: starter);
            var enc1 = engine.NextEncounter(run, (_, _) => 0).ToSpec(def);
            var enc2 = engine.NextEncounter(run.Clone(), (_, _) => 0).ToSpec(def);
            Check(enc1.NpcHero == enc2.NpcHero && enc1.PlayerDeck.SequenceEqual(enc2.PlayerDeck),
                $"{def.Id}/deterministic-encounter", 42, 42, "encounter generation drifted for identical seed");
        }

        // Verify Bob & Bartendotron alternate host seeds actually produce distinct hosts on Dalaran round 4.
        var (bobSeed, bartSeed) = FindHeistTavernSeeds();
        Check(bobSeed > 0 && bartSeed > 0 && bobSeed != bartSeed,
            "dalaran-heist/tavern-seeds", bobSeed, bartSeed, "failed to derive distinct Bob and Bartendotron seeds");

        Console.WriteLine($"PASS adventure regression inventory: cases={doc.Cases.Count} heist={heistCount} tombs={tombsCount} adapters={doc.Adapters.Count} batchDProof={proofCases.Length}");
    }

    // Explicit Batch D proof mode: deterministically catches Tea Time 5-card Mulligan & Wisdomball over-trigger/Dormant/mid-attack bugs pre-fix,
    // and passes cleanly after Batch D is merged.
    internal static int RunBatchDProof()
    {
        var failures = new List<string>();
        void Proof(string caseId, int runSeed, int matchSeed, Action body)
        {
            try { body(); Console.WriteLine($"PASS [batch-d-proof] {caseId}"); }
            catch (Exception ex)
            {
                string msg = $"FAIL [batch-d-proof] {caseId} runSeed={runSeed} matchSeed={matchSeed}: {ex.Message} | Replay: dotnet run --project tests/adventure/AdventureTests.csproj -c Release -- --batch-d-proof";
                Console.WriteLine(msg);
                failures.Add(msg);
            }
        }

        // Proof 1: Tea Time (ULDA_504) must keep Mulligan cardinality at 3 cards, then deliver +2 draws & +4 mana on Turn 1.
        Proof("tombs-of-terror/lost-city/normal/opening-bonus/tea-time-ULDA_504", 1001, 2001, () =>
        {
            var cfg = new GameConfig {
                Player1HeroCard = Cards.FromId("ULDA_Reno"),
                Player1HeroPower = Cards.FromId("ULDA_Reno_HP1"),
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
                Player2HeroCard = Cards.FromId("HERO_08"),
                Player2HeroPower = Cards.FromId("CS2_034"),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 15).ToList(),
                StartPlayer = 1, ForceFirstPlayer = true,
                Player1ExtraOpeningDraws = 2, Player1StartingMana = 4,
                SkipMulligan = false, Shuffle = false, FillDecks = false,
            };
            var game = new EngineGame(cfg);
            game.StartGame();
            int mullCount = game.Player1.HandZone.Count;
            if (mullCount != 3)
                throw new InvalidOperationException($"Tea Time dealt {mullCount} Mulligan cards instead of 3 (softlock bug)");
            game.Process(ChooseTask.Mulligan(game.Player1, game.Player1.Choice.Choices.ToList()));
            game.Process(ChooseTask.Mulligan(game.Player2, game.Player2.Choice.Choices.ToList()));
            game.MainBegin();
            if (game.Player1.HandZone.Count != 6 || game.Player1.RemainingMana != 5)
                throw new InvalidOperationException($"Tea Time Turn 1 expected hand=6 mana=5, got hand={game.Player1.HandZone.Count} mana={game.Player1.RemainingMana}");
        });

        // Proof 2: Wisdomball (DALA_740) must attach DALA_740e, fire at least once across 40 seeds,
        // NEVER interrupt an ATTACK block (tracked with a real block stack), and NEVER fire twice on the same turn.
        Proof("dalaran-heist/dalaran-bank/normal/passive/DALA_740", 1002, 2002, () =>
        {
            int midAttackInterrupts = 0;
            int doubleSameTurn = 0;
            int totalTriggers = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var game = new EngineGame(new GameConfig {
                    Player1HeroCard = Cards.FromId("DALA_Rakanishu"),
                    Player1HeroPower = Cards.FromId("CS2_034"),
                    Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
                    Player1Loadout = new[] { "DALA_740" },
                    Player2HeroCard = Cards.FromId("HERO_08"),
                    Player2HeroPower = Cards.FromId("CS2_034"),
                    Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
                    StartPlayer = 2, ForceFirstPlayer = true,
                    SkipMulligan = true, Shuffle = false, FillDecks = false, History = true,
                });
                game.SetRandomSeed(seed);
                game.StartGame();
                var ench = game.Player1.AppliedEnchantments.FirstOrDefault(e => e.Card.Id == "DALA_740e");
                if (ench == null)
                    throw new InvalidOperationException($"DALA_740e was not attached on seed={seed} (Wisdomball disabled)");
                int enchId = ench.Id;

                var a1 = (Minion)SabberStoneCore.Model.Entities.Entity.FromCard(game.Player2, Cards.FromId("CS2_182"), zone: game.Player2.BoardZone);
                var a2 = (Minion)SabberStoneCore.Model.Entities.Entity.FromCard(game.Player2, Cards.FromId("CS2_182"), zone: game.Player2.BoardZone);
                a1.IsExhausted = false; a1.NumAttacksThisTurn = 0;
                a2.IsExhausted = false; a2.NumAttacksThisTurn = 0;
                game.DeathProcessingAndAuraUpdate();
                int beforeIdx = game.PowerHistory.Full.Count;
                game.Process(MinionAttackTask.Any(game.Player2, a1, game.Player1.Hero));
                game.Process(MinionAttackTask.Any(game.Player2, a2, game.Player1.Hero));

                var blockStack = new Stack<BlockType>();
                int triggerCount = 0;
                foreach (var row in game.PowerHistory.Full.Skip(beforeIdx))
                {
                    if (row is PowerHistoryBlockStart bs)
                    {
                        if (bs.BlockType == BlockType.TRIGGER && bs.Source == enchId)
                        {
                            triggerCount++;
                            totalTriggers++;
                            if (blockStack.Contains(BlockType.ATTACK)) midAttackInterrupts++;
                        }
                        blockStack.Push(bs.BlockType);
                    }
                    else if (row is PowerHistoryBlockEnd && blockStack.Count > 0)
                    {
                        blockStack.Pop();
                    }
                }
                if (triggerCount >= 2) doubleSameTurn++;
            }
            if (totalTriggers == 0)
                throw new InvalidOperationException("DALA_740e never triggered across 40 seeds (witness inactive)");
            if (midAttackInterrupts > 0)
                throw new InvalidOperationException($"DALA_740e triggered inside an ATTACK block before damage ({midAttackInterrupts}/40 seeds)");
            if (doubleSameTurn > 0)
                throw new InvalidOperationException($"DALA_740e triggered multiple times on the same turn ({doubleSameTurn}/40 seeds; missing cooldown)");
        });

        Console.WriteLine($"BATCH-D PROOF SUMMARY: {2 - failures.Count}/2 engine proofs passed (Tavern #734 is verified live by private/tools/adventure_sweep.py)");
        return failures.Count == 0 ? 0 : 1;
    }
}
