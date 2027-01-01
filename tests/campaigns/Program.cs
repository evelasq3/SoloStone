using System.Diagnostics;
using System.Runtime.CompilerServices;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using Starcraft = SabberStoneCore.CardSets.Client.Sets.Wild.StarcraftNonStarshipCards;

namespace CampaignTests;

internal static class Program
{
    private static readonly (string Id, int Std, int Wild, int Classes, int WildOpp, int Starters)[] ExpectedFormats =
    {
        ("cataclysm-35.0.0", 980, 6158, 11, 116, 11),
        ("cataclysm-35.0.3", 980, 6158, 11, 116, 11),
        ("cataclysm-35.2.0", 984, 6162, 11, 116, 11),
        ("cataclysm-35.2.2", 984, 6162, 11, 116, 11),
        ("cataclysm-35.4.0", 1014, 6192, 11, 116, 11),
        ("cataclysm-35.4.2", 1014, 6192, 11, 116, 11),
        ("cataclysm-35.6.0", 1016, 6194, 11, 116, 11),
        ("cataclysm-35.6.2", 1018, 6196, 11, 116, 11),
        ("violet-hold-36.0.0", 1152, 6330, 11, 116, 11),
        ("violet-hold-36.0.3", 1152, 6329, 11, 116, 11),
        ("violet-hold-36.2.0", 1155, 6332, 11, 116, 11),
        ("violet-hold-36.2.2", 1155, 6332, 11, 116, 11),
        ("violet-hold-36.4.0", 1184, 6361, 11, 117, 11),
        ("violet-hold-36.4.2", 1184, 6361, 11, 117, 11),
        ("violet-hold-36.6.0", 1185, 6362, 11, 117, 11),
        ("violet-hold-36.6.3", 1188, 6365, 11, 117, 11),
        ("violet-hold-live", 1188, 6367, 11, 134, 0),
    };

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--format")
        {
            RunFormatProcess(args[1]);
            return 0;
        }
        if (args.Length == 1 && args[0] == "--negative")
        {
            RunNegativeChecks();
            return 0;
        }

        string dllPath = typeof(Program).Assembly.Location;
        var failures = new List<string>();
        var gate = new SemaphoreSlim(Math.Min(4, Environment.ProcessorCount));
        foreach (var e in ExpectedFormats)
            Console.WriteLine($"{e.Id} Standard={e.Std} Wild={e.Wild}");
        var tasks = ExpectedFormats.Select(async entry =>
        {
            await gate.WaitAsync();
            try
            {
                var (exit, output) = await RunChild(dllPath, "--format " + entry.Id);
                lock (failures)
                {
                    if (exit != 0)
                        failures.Add($"format {entry.Id} exited {exit}:\n{output}");
                    else
                        Console.WriteLine($"OK {entry.Id}");
                }
            }
            finally { gate.Release(); }
        }).ToArray();
        Task.WaitAll(tasks);

        var (negExit, negOut) = RunChild(dllPath, "--negative").GetAwaiter().GetResult();
        if (negExit != 0)
            failures.Add($"negative checks exited {negExit}:\n{negOut}");
        else
            Console.WriteLine("OK negative loader checks");

        if (failures.Count > 0)
        {
            Console.Error.WriteLine(string.Join("\n\n", failures));
            return 1;
        }
        Console.WriteLine($"All {ExpectedFormats.Length} formats and negative checks passed.");
        return 0;
    }

    private static async Task<(int ExitCode, string Output)> RunChild(string dllPath, string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Environment.ProcessPath ?? "dotnet",
            Arguments = $"\"{dllPath}\" {arguments}",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        if (psi.FileName != null && !Path.GetFileNameWithoutExtension(psi.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            psi.Arguments = arguments;
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start child process");
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();
        return (proc.ExitCode, await stdout + await stderr);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("ASSERTION FAILED: " + message);
    }

    private static void RunFormatProcess(string formatId)
    {
        var fmt = CampaignFormats.Select(formatId);
        VerifySelectedFormat(formatId, fmt);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void VerifySelectedFormat(string formatId, CampaignFormat fmt)
    {
        var expected = ExpectedFormats.Single(e => e.Id == formatId);

        bool secondThrew = false;
        try { CampaignFormats.Select(formatId); }
        catch (InvalidOperationException) { secondThrew = true; }
        Assert(secondThrew, "Calling CampaignFormats.Select twice must throw");

        Assert(fmt.StandardLegalIds.Count == expected.Std, $"{formatId}: Standard count {fmt.StandardLegalIds.Count} != {expected.Std}");
        Assert(fmt.WildLegalIds.Count == expected.Wild, $"{formatId}: Wild count {fmt.WildLegalIds.Count} != {expected.Wild}");

        Assert(fmt.HasWild == (expected.Wild > 0), $"{formatId}: unexpected Wild availability");
        Assert(fmt.ClassEnums.Count == expected.Classes, $"{formatId}: unexpected class count");
        foreach (var mode in new[] { FormatType.FT_STANDARD, FormatType.FT_WILD })
        {
            var match = new Game(new GameConfig {
                FormatType = fmt.IsLatest ? mode : FormatType.FT_WILD,
                PoolFormat = mode == FormatType.FT_WILD ? GenerationFormat.Wild : GenerationFormat.Standard });
            foreach (string half in new[] { "First", "Second" })
            {
                var beasts = LegacyGenerationV1.Beasts(match, half);
                if (fmt.IsLatest)
                {
                    var installed = LegacyGenerationV1.Get(LegacyGenerationV1.Format(mode) + "/Beasts/" + half);
                    Assert(beasts.SequenceEqual(installed), $"live {mode} Build-A-Beast {half} order");
                    continue;
                }
                int expectedCount = mode == FormatType.FT_STANDARD
                    ? (half == "First" ? 10 : 2) : (half == "First" ? 88 : 28);
                Assert(beasts.Count == expectedCount && beasts.All(c => fmt.IsPrintingLegal(c.Id, mode)),
                    $"{formatId}: expected {expectedCount} legal {mode} Build-A-Beast {half} cards, got {beasts.Count}");
            }
        }

        var stdOpp = fmt.OpponentsFor(FormatType.FT_STANDARD);
        var wildOpp = fmt.OpponentsFor(FormatType.FT_WILD);
        Assert(stdOpp.Count >= expected.Classes, $"{formatId}: Standard opponents {stdOpp.Count} < {expected.Classes}");
        Assert(expected.WildOpp < 0 || wildOpp.Count == expected.WildOpp, $"{formatId}: Wild opponents {wildOpp.Count} != {expected.WildOpp}");
        Assert(stdOpp.Select(d => d.Class).Distinct().Count() == expected.Classes, $"{formatId}: Standard opponents must cover all classes");
        Assert(wildOpp.Select(d => d.Class).Distinct().Count() == (fmt.HasWild ? expected.Classes : 0), $"{formatId}: Wild opponents must cover all available classes");
        Assert(fmt.Starters.Count == expected.Starters, $"{formatId}: Starters {fmt.Starters.Count} != {expected.Starters}");

        var rev = Cards.FromId("REV_990");
        var coreRev = Cards.FromId("CORE_REV_990");
        Assert(CampaignFormat.DeckIdentity(rev) == CampaignFormat.DeckIdentity(coreRev),
            "REV_990 and CORE_REV_990 must share deck legality and copy limits");

        if (!fmt.IsLatest && fmt.HasWild)
        {
            var rogueDeck = fmt.OpponentsFor(FormatType.FT_WILD).First(d => d.Class == CardClass.ROGUE);
            Assert(CampaignFormats.IsDeckLegal(fmt, FormatType.FT_WILD, CardClass.ROGUE, rogueDeck.MainCardIds(), rogueDeck.SideboardMap(), out string r),
                $"{formatId}: legal Wild deck rejected: {r}");
        }
        if (fmt.IsPrintingLegal("REV_990", FormatType.FT_WILD))
        {
            var tooMany = Enumerable.Repeat("REV_990", 2).Append("CORE_REV_990")
                .Concat(Enumerable.Repeat("CS2_189", 2))
                .Concat(Enumerable.Repeat("CS2_182", 2))
                .Concat(Enumerable.Repeat("EX1_015", 2))
                .Concat(Enumerable.Repeat("EX1_029", 2))
                .Concat(Enumerable.Repeat("CS2_172", 2))
                .Concat(Enumerable.Repeat("EX1_012", 1))
                .Concat(Enumerable.Repeat("EX1_097", 2))
                .Concat(Enumerable.Repeat("EX1_019", 2))
                .Concat(Enumerable.Repeat("CS2_120", 2))
                .Concat(Enumerable.Repeat("CS2_122", 2))
                .Concat(Enumerable.Repeat("CS2_124", 2))
                .Concat(Enumerable.Repeat("CS2_127", 2))
                .Concat(Enumerable.Repeat("CS2_131", 2))
                .Concat(Enumerable.Repeat("CS2_141", 2))
                .ToArray();
            Assert(!CampaignFormats.IsDeckLegal(fmt, FormatType.FT_WILD, CardClass.WARRIOR, tooMany, null, out string dupReason)
                && dupReason.Contains("copy limit", StringComparison.OrdinalIgnoreCase),
                $"{formatId}: 3 combined REV_990/CORE_REV_990 must fail copy limit (got: {dupReason})");
        }

        var patch = fmt.SetsAsOf;
        bool hasCataEvent = patch >= new PatchVersion(35, 2, 0);
        Assert(fmt.IsPrintingLegal("CATA_EVENT_000", FormatType.FT_STANDARD) == hasCataEvent,
            $"{formatId}: CATA_EVENT_000 Standard legality expected {hasCataEvent}");
        bool hasVanessa = patch >= new PatchVersion(35, 6, 0);
        Assert(fmt.IsPrintingLegal("JAIL_407", FormatType.FT_STANDARD) == hasVanessa,
            $"{formatId}: JAIL_407 Standard legality expected {hasVanessa}");
        bool hasJail = patch >= new PatchVersion(36, 0, 0);
        bool jail509BannedInWild = !fmt.IsLatest && patch >= new PatchVersion(36, 0, 3);
        Assert(fmt.IsPrintingLegal("EDR_271", FormatType.FT_WILD) == fmt.IsLatest, $"{formatId}: Grove Shaper Wild ban");
        Assert(fmt.IsPrintingLegal("JAIL_509", FormatType.FT_STANDARD) == hasJail,
            $"{formatId}: JAIL_509 Standard legality expected {hasJail}");
        Assert(fmt.IsPrintingLegal("JAIL_509", FormatType.FT_WILD) == (hasJail && !jail509BannedInWild),
            $"{formatId}: JAIL_509 Wild legality expected {hasJail && !jail509BannedInWild}");

        var neverRandom = CampaignLoader.ReadNeverRandom(CampaignLoader.SourceFor(null));
        var active = OfflinePoolManifest.Active;

        if (fmt.IsLatest)
        {
            Assert(!CampaignFormats.IsDeckLegal(fmt, FormatType.FT_WILD, CardClass.WARRIOR,
                Enumerable.Repeat("CORE_EX1_016", 30), null, out var reason) && reason.Contains("CORE_EX1_016"),
                "retired Core printings cannot bypass live deck legality as noncollectible companions");
            var installed = OfflinePoolManifest.Installed;
            var picked = Cards.FromId("WON_331");
            Assert(picked.IsSameCardAs(Cards.FromId("CFM_321")), "WON_331 reprints CFM_321");
            DeckbuildingRules.Validate(new[] { DeckbuildingRules.Beatrix, "CFM_321" },
                new Dictionary<string, string[]> { [DeckbuildingRules.Beatrix] = new[] { picked.Id } }, FormatType.FT_WILD, complete: false);
            Assert(ReferenceEquals(active, installed), "violet-hold-live must use OfflinePoolManifest.Installed directly");
            Assert(active.Hash == installed.Hash, "violet-hold-live pool hash must equal installed hash");
            Assert(active.Standard.Select(m => m.CardId).SequenceEqual(installed.Standard.Select(m => m.CardId)),
                "violet-hold-live Standard pool must equal installed");
            Assert(active.Past.Select(m => m.CardId).SequenceEqual(installed.Past.Select(m => m.CardId)),
                "violet-hold-live Past pool must equal installed");
            return;
        }

        Assert(active.Wild != null, $"{formatId}: past format manifest must populate Wild pool");
        CheckPool(fmt, FormatType.FT_STANDARD, active.Standard, neverRandom, checkNoBan: false);
        CheckPool(fmt, FormatType.FT_WILD, active.Wild, neverRandom, checkNoBan: false);
        CheckPool(fmt, FormatType.FT_WILD, active.Past, neverRandom, checkNoBan: true);

        var stdNoBanIds = fmt.StandardNoBanIdentities;
        Assert((active.Past.Count > 0) == fmt.HasWild, $"{formatId}: unexpected Past pool size");
        foreach (var m in active.Past)
        {
            var card = Cards.FromId(m.CardId);
            Assert(!stdNoBanIds.Contains(card.Identity), $"{formatId}: Past pool leaked Standard card {m.CardId}");
        }

        Assert(!active.Standard.Any(m => m.CardId == "CATA_155"), $"{formatId}: CATA_155 leaked into Standard pool");
        Assert(!active.Wild.Any(m => m.CardId == "CATA_155"), $"{formatId}: CATA_155 leaked into Wild pool");
        Assert(!active.Past.Any(m => m.CardId == "CATA_155"), $"{formatId}: CATA_155 leaked into Past pool");

        Assert(active.Wild.Any(m => m.CardId == "EX1_284"), $"{formatId}: EX1_284 (Azure Drake) missing from Wild pool");
        Assert(active.Past.Any(m => m.CardId == "EX1_284"), $"{formatId}: EX1_284 (Azure Drake) missing from Past pool");

        Assert(active.Wild.Any(m => m.CardId == "JAIL_509") == false,
            $"{formatId}: JAIL_509 is in never-random.json and must not appear in Wild pool");

        if (formatId == "cataclysm-35.0.0")
        {
            var tsc = active.Wild.Single(m => m.CardId == "TSC_936");
            Assert(tsc.Cost == 4 && tsc.Attack == 2 && tsc.Health == 2,
                $"cataclysm-35.0.0: TSC_936 expected 4 mana 2/2, got {tsc.Cost} mana {tsc.Attack}/{tsc.Health}");
        }

        var date = fmt.CardsAsOf.Value;
        Assert(DatedRules.HealthLossReplacementAllowsPayingHealthCost == (date >= new PatchVersion(35, 0, 3)),
            $"{formatId}: Arisen Onyxia dated rule wrong");
        AssertVersion(date, "CATA_527t2", new PatchVersion(35, 0, 3));
        AssertVersion(date, "GDB_457", new PatchVersion(35, 0, 3));
        AssertVersion(date, "RLK_803", new PatchVersion(35, 0, 3));
        AssertVersion(date, "EDR_518", new PatchVersion(35, 2, 0));
        AssertVersion(date, "AV_308", new PatchVersion(35, 2, 0));
        AssertVersion(date, "CATA_EVENT_110t4", new PatchVersion(35, 4, 2));
        AssertVersion(date, "CATA_EVENT_110t7", new PatchVersion(35, 4, 2));
        AssertVersion(date, "SW_075", new PatchVersion(36, 0, 3));
        AssertVersion(date, "JAIL_800hp1", new PatchVersion(36, 2, 2));
        AssertVersion(date, "JAIL_800e", new PatchVersion(36, 2, 2));
        AssertVersion(date, "TLC_600", new PatchVersion(36, 6, 3));

        var gdb457 = Cards.FromId("GDB_457");
        if (date < new PatchVersion(35, 0, 3))
            Assert(!gdb457.Echo && gdb457[GameTag.NON_KEYWORD_ECHO] == 1, $"{formatId}: GDB_457 must be NON_KEYWORD_ECHO before 35.0.3");
        else
            Assert(gdb457.Echo, $"{formatId}: GDB_457 must be ECHO from 35.0.3");

        if (date >= new PatchVersion(35, 4, 0))
        {
            var t4 = Cards.FromId("CATA_EVENT_110t4");
            var t7 = Cards.FromId("CATA_EVENT_110t7");
            if (date < new PatchVersion(35, 4, 2))
            {
                Assert(t4.Text.Contains("7"), $"{formatId}: CATA_EVENT_110t4 text should mention 7 (got '{t4.Text}')");
                Assert(t7.Text.Contains("3"), $"{formatId}: CATA_EVENT_110t7 text should mention 3 (got '{t7.Text}')");
            }
            else
            {
                Assert(t4.Text.Contains("8"), $"{formatId}: CATA_EVENT_110t4 text should mention 8 (got '{t4.Text}')");
                Assert(t7.Text.Contains("4"), $"{formatId}: CATA_EVENT_110t7 text should mention 4 (got '{t7.Text}')");
            }
        }

        var game = new Game(new GameConfig { RandomSeed = 1, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Standard });
        game.StartGame();
        Assert(ReferenceEquals(game.OfflinePools, active), $"{formatId}: Game.OfflinePools must match Active manifest");
        Assert(game.OfflinePools.Past.Count == active.Past.Count, $"{formatId}: Standard game must expose Past pool");

        if (formatId == "violet-hold-36.0.0")
        {
            var minions = OfflineCardPools.Candidates(game, CardClass.DRUID,
                B14H4VioletPools.Minion().WithCost(4), InfestTheScullery.DbfId, PoolDestination.Summon);
            Assert(minions.All(c => c.Cost == 4) && minions.Any(c => c.Id == "JAIL_321")
                && minions.All(c => c.Id != "JAIL_395"),
                "Infest the Scullery uses the dated costs of Tricksy Improviser and Sewer Swimmer");
            var coil = Entity.FromCard(game.Player1, Cards.FromId("SC_760"));
            var spell = Starcraft.PickFactionCard(game, game.Player1, coil, CardType.SPELL, Starcraft.IsProtossCard);
            Assert(spell == null, "Resonance Coil respects the Protoss spell rotation");
        }
        if (!fmt.IsLatest && fmt.IsPrintingLegal("CATA_470", FormatType.FT_STANDARD))
        {
            foreach (bool dragon in new[] { true, false })
            {
                var parts = SabberStoneCore.CardSets.Client.Sets.VictorNefarius
                    .Candidates(game, game.Player1, dragon, dragon ? 8 : 10);
                Assert(parts.Length > 0 && parts.All(c => fmt.IsPrintingLegal(c.Id, FormatType.FT_STANDARD)),
                    $"{formatId}: Victor Nefarius offers legal Standard parts for dragon={dragon}");
            }
        }
        if (formatId == "cataclysm-35.4.0")
        {
            var storm = (Spell)Entity.FromCard(game.Player1, Cards.FromId("TLC_EVENT_400"));
            var scopes = new List<PoolScope>();
            var previous = OfflineCardPools.CandidatesRead;
            OfflineCardPools.CandidatesRead = (scope, _) => scopes.Add(scope);
            try { SabberStoneCore.CardSets.Client.BuildABeast.BeginStorm(storm); }
            finally { OfflineCardPools.CandidatesRead = previous; }
            Assert(scopes.SequenceEqual(new[] { PoolScope.Standard, PoolScope.Standard }),
                "Both Storm the Gates ingredients use the match pool");
            var first = game.Player1.Choice;
            var second = first?.NextChoice;
            Assert(first?.SourceId == storm.Id && second?.SourceId == storm.Id
                && first.Choices.Count > 0 && second.Choices.Count > 0
                && first.Choices.Concat(second.Choices).All(id =>
                    fmt.IsPrintingLegal(game.IdEntityDic[id].Card.Id, FormatType.FT_STANDARD)),
                "Storm the Gates offers two sets of Standard Beasts");
        }
        if (!fmt.IsLatest)
        {
            for (int i = 0; i < 50; i++)
            {
                var poison = SabberStoneCore.CardSets.Client.Sets.Wild.Barrens.BarrensShared.RandomPoisonSpell(game);
                Assert(poison == null || fmt.IsPrintingLegal(poison.Id, FormatType.FT_STANDARD),
                    $"{formatId}: random Poison {poison?.Id} is not legal in Standard");
            }
            foreach (string id in new[] { "WON_041t", "WON_041t3" })
            {
                var player = game.Player1;
                var spell = Entity.FromCard(player, Cards.FromId(id));
                int held = player.HandZone.Count;
                spell.Card.Power.PowerTask.Process(game, player, spell, null);
                var gained = player.HandZone.Skip(held).ToArray();
                Assert(gained.Length == 2 && gained.All(c => fmt.IsPrintingLegal(c.Card.Id, FormatType.FT_STANDARD)),
                    $"{formatId}: {id} gives two legal Standard cards, got {string.Join(", ", gained.Select(c => c.Card.Id))}");
            }

            var nostalgia = SabberStoneCore.CardSets.Client.Sets.Wild.WhizbangKit.PastCards(game, game.Player1,
                c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY).ToArray();
            Assert(nostalgia.Length > 0 && !nostalgia.Any(c => GenerationBans.Banned(c)),
                $"{formatId}: Wave of Nostalgia creates {nostalgia.FirstOrDefault(c => GenerationBans.Banned(c))?.Id}");

            var aura = (Spell)Entity.FromCard(game.Player2, Cards.FromId("LEG_TTN_908"));
            Assert(active.Past.Any(m => m.CardId == aura.Card.Id) && AuraSpellRules.Install(aura) != null,
                $"{formatId}: LEG_TTN_908 becomes an active Aura");

            var deck = fmt.OpponentsFor(FormatType.FT_STANDARD)[0];
            var cards = deck.MainCardIds().Select(Cards.FromId).ToList();
            var opened = new Game(new GameConfig {
                RandomSeed = 1, StartPlayer = 1, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Standard,
                Player1HeroClass = deck.Class, Player2HeroClass = deck.Class, Player1Deck = cards, Player2Deck = cards.ToList(),
                Player1Sideboards = deck.SideboardMap(), Player2Sideboards = deck.SideboardMap() });
            opened.StartGame();
            foreach (var player in new[] { opened.Player1, opened.Player2 })
                Assert(TurnQueueRules.MulliganHand(player).Length >= 3 && TurnQueueRules.StartingHand(player).Length >= 3,
                    $"{formatId}: a Standard match remembers the opening hands");
        }
        var past = active.Past.Select(m => m.CardId).ToHashSet();
        var toki = SabberStoneCore.Tasks.SpecificTask.GetRandomPastLegendary.Candidates(game, game.Player1);
        Assert(toki.Length > 0 && toki.All(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY
            && past.Contains(c.Id)), "Toki must choose legendary minions from the selected Past pool");
        Assert(Cards.IsFormatLegal(Cards.FromId("JAIL_509"), FormatType.FT_WILD) == (hasJail && !jail509BannedInWild),
            $"{formatId}: Cards.IsFormatLegal must follow selected format");
    }

    private static void AssertVersion(PatchVersion date, string cardId, PatchVersion changedAt)
    {
        var ver = CardVersions.At(cardId, date);
        Assert(ver != null, $"Missing CardVersion list for {cardId}");
        var expectedFrom = date >= changedAt ? changedAt : PatchVersion.Zero;
        Assert(ver.From == expectedFrom, $"{date}: {cardId} version From={ver.From}, expected {expectedFrom}");
    }

    private static void CheckPool(CampaignFormat fmt, FormatType mode, IReadOnlyList<OfflinePoolPolicy.Member> members,
        HashSet<string> neverRandom, bool checkNoBan)
    {
        var seenIdentities = new HashSet<int>();
        var allowedNoBan = checkNoBan ? fmt.WildLegalNoBanIds : null;
        foreach (var m in members)
        {
            Assert(!neverRandom.Contains(m.CardId), $"{fmt.Id} {mode}: never-random card {m.CardId} in pool");
            if (checkNoBan)
                Assert(allowedNoBan.Contains(m.CardId), $"{fmt.Id}: Past card {m.CardId} not in WildNoBan");
            else
                Assert(fmt.IsPrintingLegal(m.CardId, mode), $"{fmt.Id} {mode}: illegal card {m.CardId} in pool");

            var card = Cards.FromId(m.CardId);
            Assert(card != null && card.Collectible && card.Implemented, $"{fmt.Id} {mode}: bad card {m.CardId}");
            Assert(seenIdentities.Add(card.Identity), $"{fmt.Id} {mode}: duplicate identity {card.Identity} ({m.CardId})");
            Assert(m.Cost == card.Cost, $"{fmt.Id} {mode}: {m.CardId} pool cost {m.Cost} != card cost {card.Cost}");
            Assert(m.Attack == card.ATK, $"{fmt.Id} {mode}: {m.CardId} pool atk {m.Attack} != card atk {card.ATK}");
            Assert(m.Health == card.Health, $"{fmt.Id} {mode}: {m.CardId} pool hp {m.Health} != card hp {card.Health}");
            Assert(m.Type == card.Type.ToString(), $"{fmt.Id} {mode}: {m.CardId} pool type {m.Type} != card type {card.Type}");
        }
    }

    private static void RunNegativeChecks()
    {
        string dataDir = Path.Combine(RepoRoot.Find("data"), "data");

        var campaign = CampaignFormats.LoadWithoutDecks();
        Assert(campaign.Formats.Select(f => f.Id).SequenceEqual(ExpectedFormats.Select(e => e.Id)),
            "campaign format order and coverage");
        foreach (var expected in ExpectedFormats)
        {
            var fmt = campaign.FormatById[expected.Id];
            Assert(fmt.StandardLegalIds.Count == expected.Std && fmt.WildLegalIds.Count == expected.Wild,
                $"{fmt.Id}: unexpected legal counts before deck selection");
        }
        Assert(campaign.Eras.Select(e => e.Id).SequenceEqual(new[] { "cataclysm", "violet-hold" }), "era order");
        Assert(campaign.NewSaveStart == "violet-hold-live", "default format");
        Assert(campaign.FormatById["cataclysm-35.0.0"].TrialSets.SequenceEqual(new[] { "EMERALD_DREAM", "THE_LOST_CITY" }),
            "Cataclysm trial sets");
        Assert(campaign.FormatById["violet-hold-36.0.0"].TrialSets.Count == 0, "Violet Hold trial sets");

        var validated = CampaignFormats.Load();
        Assert(validated.Formats.All(f => f.OpponentsFor(FormatType.FT_STANDARD).Count > 0),
            "full load validates opponents for every format");

        var played = validated.Formats.Select(f => f.SetsAsOf.ToString()).ToHashSet();
        foreach (string file in Directory.GetFiles(Path.Combine(dataDir, "opponents")))
        {
            using var library = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            foreach (var deck in library.RootElement.GetProperty("decks").EnumerateArray())
                if (deck.TryGetProperty("patches", out var patches))
                    foreach (var patch in patches.EnumerateArray())
                        Assert(played.Contains(patch.GetString()),
                            $"{Path.GetFileName(file)}: deck {deck.GetProperty("id")} names patch {patch}, which no format plays");
        }

        _ = Cards.Count;
        ExpectThrows<InvalidOperationException>("select-after-cards", () => CampaignFormats.Select("cataclysm-35.0.0"), "before any card");

        string WithTempData(Action<string> mutate)
        {
            string dir = Path.Combine(Path.GetTempPath(), "solostone-campaign-neg-" + Guid.NewGuid().ToString("N"));
            CopyDir(dataDir, Path.Combine(dir, "data"));
            mutate(dir);
            return dir;
        }

        Campaign LoadFixture(string dir, string format)
        {
            var source = CampaignLoader.SourceFor(dir);
            var loaded = CampaignLoader.Load("era-mode", source, false, out _);
            CampaignLoader.ValidateDecks(source, new[] { loaded.FormatById[format] });
            return loaded;
        }

        void RunCase(string name, Action<string> mutate, string expectedFragment, string format = "cataclysm-35.0.0")
        {
            string dir = WithTempData(mutate);
            try
            {
                ExpectThrows<InvalidDataException>(name, () => LoadFixture(dir, format), expectedFragment);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        RunCase("missing-starters", dir =>
        {
            File.Delete(Path.Combine(dir, "data/starters/cataclysm.json"));
        }, "data/starters/cataclysm.json");
        RunCase("broken-format", dir =>
        {
            File.WriteAllText(Path.Combine(dir, "data/formats/cataclysm-35.0.0.json"), "{");
        }, "data/formats/cataclysm-35.0.0.json");
        RunCase("unsupported-date", dir =>
        {
            string p = Path.Combine(dir, "data/formats/cataclysm-35.0.0.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"cardsAsOf\": \"35.0.0\"", "\"cardsAsOf\": \"1.0.0\""));
        }, "cardsAsOf");

        RunCase("unknown-field", dir =>
        {
            string p = Path.Combine(dir, "data/formats/cataclysm-35.0.3.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"date\":", "\"bogusField\": 1, \"date\":"));
        }, "bogusField");

        RunCase("unknown-set", dir =>
        {
            string p = Path.Combine(dir, "data/formats/cataclysm-35.0.0.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"EMERALD_DREAM\"", "\"NOT_A_SET\""));
        }, "NOT_A_SET");

        RunCase("circular-basedOn", dir =>
        {
            string p1 = Path.Combine(dir, "data/formats/cataclysm-35.0.3.json");
            File.WriteAllText(p1, File.ReadAllText(p1).Replace("\"cataclysm-35.0.0\"", "\"cataclysm-35.2.0\""));
        }, "circular");

        RunCase("format-in-two-eras", dir =>
        {
            string p = Path.Combine(dir, "data/campaigns/era-mode.json");
            string text = File.ReadAllText(p);
            int marker = text.IndexOf("\"id\": \"violet-hold\"", StringComparison.Ordinal);
            int target = text.IndexOf("\"violet-hold-36.0.0\"", marker, StringComparison.Ordinal);
            File.WriteAllText(p, text.Substring(0, target) + "\"cataclysm-35.6.2\",\n    " + text.Substring(target));
        }, "two eras");

        RunCase("missing-opponent-class", dir =>
        {
            string p = Path.Combine(dir, "data/opponents/cataclysm.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"class\": \"paladin\"", "\"class\": \"mage\""));
        }, "paladin");

        RunCase("npc-standard-non-latest", dir =>
        {
            string p = Path.Combine(dir, "data/formats/cataclysm-35.0.0.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"cataclysm\",", "\"npc-standard\","));
        }, "npc-standard");

        RunCase("missing-card-made-legal", dir =>
        {
            string p = Path.Combine(dir, "data/cards/set-table.json");
            string text = File.ReadAllText(p);
            int idx = text.LastIndexOf(']');
            File.WriteAllText(p, text.Substring(0, idx) + ", { \"card\": \"NO_SUCH_CARD_999\", \"set\": \"CATACLYSM\", \"from\": \"35.0.0\" } ] }");
        }, "NO_SUCH_CARD_999");

        RunCase("duplicate-json-key", dir =>
        {
            string p = Path.Combine(dir, "data/formats/cataclysm-35.0.3.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace("\"date\":", "\"label\": \"dup\", \"date\":"));
        }, "duplicate");

        RunCase("duplicate-card-id", dir =>
        {
            string p = Path.Combine(dir, "data/opponents/cataclysm.json");
            string text = File.ReadAllText(p);
            int idx = text.IndexOf("\"cards\": [", StringComparison.Ordinal);
            int brace = text.IndexOf('{', idx);
            int close = text.IndexOf('}', brace);
            string firstCard = text.Substring(brace, close - brace + 1);
            File.WriteAllText(p, text.Substring(0, close + 1) + ", " + firstCard + text.Substring(close + 1));
        }, "duplicate card id");

        RunCase("unknown-opponent-card", dir =>
        {
            string p = Path.Combine(dir, "data/opponents/cataclysm.json");
            string text = File.ReadAllText(p);
            int id = text.IndexOf("\"id\": \"", text.IndexOf("\"cards\": [", StringComparison.Ordinal), StringComparison.Ordinal) + 7;
            File.WriteAllText(p, text.Insert(id, "X_"));
        }, "unknown card id 'X_");

        RunCase("duplicate-sideboard-owner", dir =>
        {
            string p = Path.Combine(dir, "data/opponents/violet-hold.json");
            string text = File.ReadAllText(p);
            int idx = text.IndexOf("\"owner\": \"JAIL_831\"", StringComparison.Ordinal);
            int start = text.LastIndexOf('{', idx);
            int end = text.IndexOf("]", idx);
            int objEnd = text.IndexOf('}', end);
            string sbObj = text.Substring(start, objEnd - start + 1);
            File.WriteAllText(p, text.Substring(0, objEnd + 1) + ", " + sbObj + text.Substring(objEnd + 1));
        }, "duplicate sideboard owner", "violet-hold-36.0.0");

        RunCase("empty-patches-array", dir =>
        {
            string p = Path.Combine(dir, "data/opponents/cataclysm.json");
            string text = File.ReadAllText(p);
            int idx = text.IndexOf("\"mode\": \"standard\",", StringComparison.Ordinal);
            File.WriteAllText(p, text.Substring(0, idx) + "\"mode\": \"standard\", \"patches\": []," + text.Substring(idx + "\"mode\": \"standard\",".Length));
        }, "patches must not be empty");

        string banDir = WithTempData(dir =>
        {
            string p = Path.Combine(dir, "data/formats/violet-hold-36.0.3.json");
            File.WriteAllText(p, File.ReadAllText(p).Replace(",\n  \"JAIL_509\"", ""));
        });
        try
        {
            var c = LoadFixture(banDir, "violet-hold-36.0.3");
            Assert(c.FormatById["violet-hold-36.0.3"].WildLegalIds.Count == 6330,
                "Removing JAIL_509 wildBan must raise 36.0.3 Wild count to 6330");
        }
        finally
        {
            try { Directory.Delete(banDir, true); } catch { }
        }
    }

    private static void ExpectThrows<T>(string name, Action action, string expectedFragment) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            Assert(ex.Message.Contains(expectedFragment, StringComparison.OrdinalIgnoreCase),
                $"{name}: exception message '{ex.Message}' did not contain '{expectedFragment}'");
            Console.WriteLine($"  PASS negative [{name}]: {ex.Message}");
            return;
        }
        throw new Exception($"ASSERTION FAILED: negative check '{name}' did not throw {typeof(T).Name}");
    }

    private static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (string file in Directory.GetFiles(src))
            File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
        foreach (string sub in Directory.GetDirectories(src))
            CopyDir(sub, Path.Combine(dst, Path.GetFileName(sub)));
    }
}
