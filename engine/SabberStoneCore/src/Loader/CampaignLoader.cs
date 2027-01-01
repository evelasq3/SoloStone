using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    internal interface ICampaignDataSource
    {
        string ReadText(string relativePath);
    }

    internal sealed class EmbeddedCampaignDataSource : ICampaignDataSource
    {
        private const string Prefix = "SabberStoneCore.Resources.Campaigns.";
        private readonly Assembly _assembly = typeof(EmbeddedCampaignDataSource).Assembly;

        public string ReadText(string relativePath)
        {
            string name = ToResourceName(relativePath);
            using (var stream = _assembly.GetManifestResourceStream(name))
            {
                if (stream == null)
                    throw new InvalidDataException($"{relativePath}: missing embedded resource '{name}'");
                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
        }

        private static string ToResourceName(string relativePath)
        {
            string norm = relativePath.Replace('\\', '/');
            if (norm.StartsWith("data/", StringComparison.Ordinal))
                norm = norm.Substring("data/".Length);
            return Prefix + norm.Replace('/', '.');
        }
    }

    internal sealed class FileCampaignDataSource : ICampaignDataSource
    {
        private readonly string _root;

        public FileCampaignDataSource(string root)
        {
            _root = Path.GetFullPath(root);
        }

        public string ReadText(string relativePath)
        {
            string full = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
                throw new InvalidDataException($"{relativePath}: file not found");
            return File.ReadAllText(full);
        }
    }

    internal static class CampaignLoader
    {
        private static readonly Regex IdPattern = new Regex("^[a-z0-9.-]+$", RegexOptions.Compiled);
        private static readonly Regex DatePattern = new Regex(@"^\d{4}-\d{2}-\d{2}$", RegexOptions.Compiled);

        private static readonly Dictionary<string, CardClass> ClassMap = new Dictionary<string, CardClass>(StringComparer.Ordinal)
        {
            ["deathknight"] = CardClass.DEATHKNIGHT,
            ["demonhunter"] = (CardClass)14,
            ["druid"] = CardClass.DRUID,
            ["hunter"] = CardClass.HUNTER,
            ["mage"] = CardClass.MAGE,
            ["paladin"] = CardClass.PALADIN,
            ["priest"] = CardClass.PRIEST,
            ["rogue"] = CardClass.ROGUE,
            ["shaman"] = CardClass.SHAMAN,
            ["warlock"] = CardClass.WARLOCK,
            ["warrior"] = CardClass.WARRIOR
        };

        private static readonly HashSet<string> AllowedModes = new HashSet<string>(StringComparer.Ordinal) { "standard", "wild" };

        private static readonly HashSet<string> CampaignKeys = SetOf("schemaVersion", "id", "label", "newSaveStart", "formats", "eras");
        private static readonly HashSet<string> EraKeys = SetOf("id", "label", "formats", "start", "track", "offers");
        private static readonly HashSet<string> OfferKeys = SetOf("level", "to");
        private static readonly HashSet<string> FormatKeys = SetOf(
            "schemaVersion", "id", "label", "date", "cardsAsOf", "setsAsOf", "basedOn",
            "modes", "classes", "standardSets", "standardAdd", "standardBan", "wildSets", "wildAdd", "wildBan",
            "newestSet", "packs", "trialSets", "starterDecks", "opponents");
        private static readonly HashSet<string> SetTableRootKeys = SetOf("schemaVersion", "rows");
        private static readonly HashSet<string> SetTableRowKeys = SetOf("card", "set", "from", "until");
        private static readonly HashSet<string> NeverRandomRootKeys = SetOf("schemaVersion", "cards");
        private static readonly HashSet<string> OpponentRootKeys = SetOf("schemaVersion", "id", "decks");
        private static readonly HashSet<string> OpponentDeckKeys = SetOf(
            "id", "name", "class", "mode", "patches", "cards", "sideboards", "hero", "tags", "version", "origin",
            "admission", "source");
        private static readonly HashSet<string> StarterRootKeys = SetOf("schemaVersion", "id", "decks");
        private static readonly HashSet<string> StarterDeckKeys = SetOf(
            "id", "name", "class", "cards", "sideboards", "hero", "source", "sourceId", "style", "strategy",
            "powerTier");
        private static readonly HashSet<string> DeckCardKeys = SetOf("id", "count");
        private static readonly HashSet<string> SideboardKeys = SetOf("owner", "cards");

        internal const string NpcStandardId = "npc-standard";
        internal const string NpcWildId = "npc-wild";
        internal const string NpcStandardPath = "data/npc/decks-v1.json";
        internal const string NpcWildPath = "data/npc/wild-decks-v1.json";

        private static HashSet<string> SetOf(params string[] keys) => new HashSet<string>(keys, StringComparer.Ordinal);

        internal static ICampaignDataSource SourceFor(string dataRoot) =>
            string.IsNullOrEmpty(dataRoot) ? (ICampaignDataSource)new EmbeddedCampaignDataSource() : new FileCampaignDataSource(dataRoot);

        internal sealed class RawFormat
        {
            public string File;
            public string Id;
            public string Label;
            public string Date;
            public bool IsLatest;
            public PatchVersion? CardsAsOf;
            public PatchVersion SetsAsOf;
            public string BasedOn;

            public List<string> Modes;
            public List<string> Classes;
            public List<string> StandardSets;
            public List<string> StandardAdd;
            public List<string> StandardBan;
            public List<string> WildSets;
            public List<string> WildAdd;
            public List<string> WildBan;
            public string NewestSet;
            public List<string> Packs;
            public List<string> TrialSets;
            public string StarterDecks;
            public List<string> Opponents;
        }

        internal sealed class RawCampaign
        {
            public string File;
            public string Id;
            public string Label;
            public string NewSaveStart;
            public List<string> FormatIds;
            public List<CampaignEra> Eras;
        }

        internal static IReadOnlyList<CampaignEra> ReadErasWithoutCards(string campaignId, ICampaignDataSource source) =>
            ParseCampaign(campaignId, source).Eras.AsReadOnly();

        internal static RawFormat ReadFormatWithoutCards(string campaignId, string formatId, ICampaignDataSource source)
        {
            ValidateId(campaignId, $"data/campaigns/{campaignId}.json", "$.id");
            var campaign = ParseCampaign(campaignId, source);
            if (!campaign.FormatIds.Contains(formatId, StringComparer.Ordinal))
                throw CampaignJson.Error(campaign.File, "$.formats", $"format '{formatId}' is not listed in campaign '{campaignId}'");
            return ParseFormatRaw(formatId, source, new Dictionary<string, RawFormat>(StringComparer.Ordinal));
        }

        internal static HashSet<string> ReadNeverRandom(ICampaignDataSource source)
        {
            const string file = "data/cards/never-random.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", NeverRandomRootKeys);
            var cards = CampaignJson.RequireStringArray(root, "cards", file, "$");
            var set = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < cards.Count; i++)
            {
                if (!set.Add(cards[i]))
                    throw CampaignJson.Error(file, $"$.cards[{i}]", $"duplicate card id '{cards[i]}'");
            }
            return set;
        }

        internal static List<SetTableRow> ReadSetTable(ICampaignDataSource source, out HashSet<string> knownSets)
        {
            const string file = "data/cards/set-table.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", SetTableRootKeys);
            var arr = CampaignJson.RequireArray(root, "rows", file, "$");
            var rows = new List<SetTableRow>(arr.Count);
            knownSets = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < arr.Count; i++)
            {
                string rowPath = $"$.rows[{i}]";
                var obj = CampaignJson.ExpectObject(arr[i], file, rowPath);
                CampaignJson.RejectUnknownFields(obj, file, rowPath, SetTableRowKeys);
                string card = CampaignJson.RequireNonEmptyString(obj, "card", file, rowPath);
                string set = CampaignJson.RequireNonEmptyString(obj, "set", file, rowPath);
                string fromText = CampaignJson.RequireNonEmptyString(obj, "from", file, rowPath);
                if (!PatchVersion.TryParse(fromText, out var from))
                    throw CampaignJson.Error(file, CampaignJson.Join(rowPath, "from"), $"invalid patch version '{fromText}'");
                PatchVersion? until = null;
                if (obj.ContainsKey("until"))
                {
                    string untilText = CampaignJson.RequireNonEmptyString(obj, "until", file, rowPath);
                    if (!PatchVersion.TryParse(untilText, out var parsedUntil))
                        throw CampaignJson.Error(file, CampaignJson.Join(rowPath, "until"), $"invalid patch version '{untilText}'");
                    if (from >= parsedUntil)
                        throw CampaignJson.Error(file, rowPath, $"row for '{card}' in '{set}' has from ({fromText}) >= until ({untilText})");
                    until = parsedUntil;
                }
                knownSets.Add(set);
                rows.Add(new SetTableRow(card, set, from, until));
            }

            foreach (var group in rows.GroupBy(r => r.Card, StringComparer.Ordinal))
            {
                var ordered = group.OrderBy(r => r.From).ToArray();
                for (int i = 1; i < ordered.Length; i++)
                {
                    var prev = ordered[i - 1];
                    var curr = ordered[i];
                    if (!prev.Until.HasValue || prev.Until.Value > curr.From)
                    {
                        string prevUntil = prev.Until.HasValue ? prev.Until.Value.ToString() : "open";
                        throw CampaignJson.Error(file, "$.rows",
                            $"overlapping rows for card '{group.Key}': ({prev.Set} {prev.From}..{prevUntil}) and ({curr.Set} {curr.From}..)");
                    }
                }
            }

            return rows;
        }

        internal static Campaign Load(string campaignId, ICampaignDataSource source, bool validateDecks, out HashSet<string> neverRandomIds)
        {
            ValidateId(campaignId, $"data/campaigns/{campaignId}.json", "$.id");
            var rawCampaign = ParseCampaign(campaignId, source);
            var setTable = ReadSetTable(source, out var knownSets);
            neverRandomIds = ReadNeverRandom(source);

            foreach (string id in neverRandomIds)
            {
                if (!Cards.TryFromId(id, out _))
                    throw CampaignJson.Error("data/cards/never-random.json", "$.cards", $"unknown card id '{id}'");
            }

            var rawFormats = new Dictionary<string, RawFormat>(StringComparer.Ordinal);
            var resolvedFormats = new List<CampaignFormat>(rawCampaign.FormatIds.Count);
            var cumulativeWildSets = new HashSet<string>(StringComparer.Ordinal);
            string latestFormatId = null;

            var rowsBySet = new Dictionary<string, List<SetTableRow>>(StringComparer.Ordinal);
            var earliestFrom = new Dictionary<string, PatchVersion>(StringComparer.Ordinal);
            foreach (var row in setTable)
            {
                if (!rowsBySet.TryGetValue(row.Set, out var list))
                    rowsBySet[row.Set] = list = new List<SetTableRow>();
                list.Add(row);
                if (!earliestFrom.TryGetValue(row.Card, out var prev) || row.From < prev)
                    earliestFrom[row.Card] = row.From;
            }

            foreach (string fmtId in rawCampaign.FormatIds)
            {
                var raw = ParseFormatRaw(fmtId, source, rawFormats);
                if (raw.IsLatest)
                {
                    if (!string.Equals(rawCampaign.Id, "era-mode", StringComparison.Ordinal))
                        throw CampaignJson.Error(raw.File, "$.cardsAsOf", $"'latest' is only allowed in campaign 'era-mode', not '{rawCampaign.Id}'");
                    if (latestFormatId != null)
                        throw CampaignJson.Error(raw.File, "$.cardsAsOf", $"only one format may use 'latest' (already used by '{latestFormatId}')");
                    if (fmtId != rawCampaign.FormatIds[rawCampaign.FormatIds.Count - 1])
                        throw CampaignJson.Error(raw.File, "$.cardsAsOf", "'latest' is only allowed in the last format of the campaign");
                    latestFormatId = raw.Id;
                }

                var chain = ResolveInheritance(raw, source, rawFormats);
                var modes = RequireInherited(chain, f => f.Modes, raw.File, "modes");
                var classes = RequireInherited(chain, f => f.Classes, raw.File, "classes");
                var standardSets = RequireInherited(chain, f => f.StandardSets, raw.File, "standardSets");
                var standardAdd = OptionalInherited(chain, f => f.StandardAdd);
                var standardBan = OptionalInherited(chain, f => f.StandardBan);
                var wildSets = OptionalInherited(chain, f => f.WildSets);
                var wildAdd = OptionalInherited(chain, f => f.WildAdd);
                var wildBan = OptionalInherited(chain, f => f.WildBan);
                var newestSet = RequireInherited(chain, f => f.NewestSet, raw.File, "newestSet");
                var packs = OptionalInherited(chain, f => f.Packs);
                var trialSets = OptionalInherited(chain, f => f.TrialSets);
                var starterDecks = RequireInherited(chain, f => f.StarterDecks, raw.File, "starterDecks");
                var opponents = RequireInherited(chain, f => f.Opponents, raw.File, "opponents");

                ValidateDistinct(modes, raw.File, "$.modes");
                if (modes.Count == 0) throw CampaignJson.Error(raw.File, "$.modes", "must not be empty");
                foreach (string mode in modes)
                    if (!AllowedModes.Contains(mode))
                        throw CampaignJson.Error(raw.File, "$.modes", $"unknown mode '{mode}'");
                if (!modes.Contains("standard", StringComparer.Ordinal))
                    throw CampaignJson.Error(raw.File, "$.modes", "every format must include 'standard'");

                ValidateDistinct(classes, raw.File, "$.classes");
                if (classes.Count == 0) throw CampaignJson.Error(raw.File, "$.classes", "must not be empty");
                var classEnums = new List<CardClass>(classes.Count);
                foreach (string cls in classes)
                {
                    if (!ClassMap.TryGetValue(cls, out var ce))
                        throw CampaignJson.Error(raw.File, "$.classes", $"unknown class '{cls}'");
                    classEnums.Add(ce);
                }

                ValidateSetList(standardSets, knownSets, raw.File, "$.standardSets");
                ValidateSetList(wildSets, knownSets, raw.File, "$.wildSets");
                ValidateSetList(packs, knownSets, raw.File, "$.packs");
                ValidateSetList(trialSets, knownSets, raw.File, "$.trialSets");
                if (!knownSets.Contains(newestSet))
                    throw CampaignJson.Error(raw.File, "$.newestSet", $"unknown set '{newestSet}' (not in set-table.json)");
                if (!standardSets.Contains(newestSet, StringComparer.Ordinal))
                    throw CampaignJson.Error(raw.File, "$.newestSet", $"newestSet '{newestSet}' must be in standardSets");

                ValidateCollectibleList(standardAdd, raw.File, "$.standardAdd");
                ValidateCollectibleList(standardBan, raw.File, "$.standardBan");
                ValidateCollectibleList(wildAdd, raw.File, "$.wildAdd");
                ValidateCollectibleList(wildBan, raw.File, "$.wildBan");

                ValidateId(starterDecks, raw.File, "$.starterDecks");
                ValidateDistinct(opponents, raw.File, "$.opponents");
                if (opponents.Count == 0)
                    throw CampaignJson.Error(raw.File, "$.opponents", "must not be empty");
                for (int i = 0; i < opponents.Count; i++)
                {
                    string oppId = opponents[i];
                    ValidateId(oppId, raw.File, $"$.opponents[{i}]");
                    if ((oppId == NpcStandardId || oppId == NpcWildId) && !raw.IsLatest)
                        throw CampaignJson.Error(raw.File, $"$.opponents[{i}]",
                            $"'{oppId}' may only be referenced by a format with cardsAsOf 'latest'");
                }

                foreach (string s in standardSets) cumulativeWildSets.Add(s);
                foreach (string s in wildSets) cumulativeWildSets.Add(s);
                var wildSetSnapshot = cumulativeWildSets.OrderBy(s => s, StringComparer.Ordinal).ToArray();

                var setByCard = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var row in setTable)
                    if (row.Contains(raw.SetsAsOf))
                        setByCard[row.Card] = row.Set;

                var standardNoBanIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (string s in standardSets)
                    if (rowsBySet.TryGetValue(s, out var rows))
                        foreach (var r in rows)
                            if (r.Contains(raw.SetsAsOf))
                                standardNoBanIds.Add(r.Card);
                foreach (string id in standardAdd) standardNoBanIds.Add(id);

                var standardLegalIds = new HashSet<string>(standardNoBanIds, StringComparer.Ordinal);
                foreach (string id in standardBan) standardLegalIds.Remove(id);

                var wildNoBanIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (string s in wildSetSnapshot)
                    if (rowsBySet.TryGetValue(s, out var rows))
                        foreach (var r in rows)
                            if (r.Contains(raw.SetsAsOf))
                                wildNoBanIds.Add(r.Card);
                foreach (string id in standardAdd) wildNoBanIds.Add(id);
                foreach (string id in wildAdd) wildNoBanIds.Add(id);

                bool hasWild = modes.Contains("wild", StringComparer.Ordinal);
                var wildLegalIds = hasWild ? new HashSet<string>(wildNoBanIds, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
                if (hasWild)
                    foreach (string id in wildBan) wildLegalIds.Remove(id);

                foreach (string id in standardLegalIds)
                {
                    if (!Cards.TryFromId(id, out _))
                        throw CampaignJson.Error("data/cards/set-table.json", "$.rows",
                            $"card '{id}' is missing from the engine card file but would be legal in Standard of format '{raw.Id}'");
                }
                if (hasWild)
                {
                    foreach (string id in wildLegalIds)
                    {
                        if (!Cards.TryFromId(id, out _))
                            throw CampaignJson.Error("data/cards/set-table.json", "$.rows",
                                $"card '{id}' is missing from the engine card file but would be legal in Wild of format '{raw.Id}'");
                    }
                }

                var standardLegalIdentities = ToIdentitySet(standardLegalIds);
                var wildLegalIdentities = ToIdentitySet(wildLegalIds);
                var standardNoBanIdentities = ToIdentitySet(standardNoBanIds);
                var wildNoBanIdentities = ToIdentitySet(wildNoBanIds);

                resolvedFormats.Add(new CampaignFormat(
                    raw.Id, raw.Label, raw.Date, raw.IsLatest, raw.CardsAsOf, raw.SetsAsOf,
                    modes.AsReadOnly(), classes.AsReadOnly(), classEnums.AsReadOnly(),
                    standardSets.AsReadOnly(), newestSet,
                    packs.AsReadOnly(), trialSets.AsReadOnly(),
                    starterDecks, opponents.AsReadOnly(),
                    setByCard, earliestFrom,
                    standardLegalIds, wildLegalIds, standardNoBanIds, wildNoBanIds,
                    standardLegalIdentities, wildLegalIdentities, standardNoBanIdentities, wildNoBanIdentities));
            }

            if (validateDecks) ValidateDecks(source, resolvedFormats);

            return new Campaign(rawCampaign.Id, rawCampaign.Label, rawCampaign.NewSaveStart, resolvedFormats.AsReadOnly(), rawCampaign.Eras.AsReadOnly());
        }

        internal static void ValidateDecks(ICampaignDataSource source, IEnumerable<CampaignFormat> formats)
        {
            var opponentCache = new Dictionary<string, List<CampaignOpponentDeck>>(StringComparer.Ordinal);
            var starterCache = new Dictionary<string, List<CampaignStarterDeck>>(StringComparer.Ordinal);
            foreach (var fmt in formats)
                ValidateFormatDecks(fmt, source, opponentCache, starterCache);
        }

        private static void ValidateFormatDecks(
            CampaignFormat format,
            ICampaignDataSource source,
            Dictionary<string, List<CampaignOpponentDeck>> opponentCache,
            Dictionary<string, List<CampaignStarterDeck>> starterCache)
        {
            string formatFile = $"data/formats/{format.Id}.json";
            var pool = new List<CampaignOpponentDeck>();
            foreach (string libId in format.Opponents)
            {
                if (!opponentCache.TryGetValue(libId, out var decks))
                {
                    decks = LoadOpponentLibrary(libId, source);
                    opponentCache[libId] = decks;
                }
                pool.AddRange(decks);
            }

            var legalStandard = FilterLegalOpponents(format, FormatType.FT_STANDARD, pool);
            RequireAllClasses(format, FormatType.FT_STANDARD, legalStandard, formatFile);

            List<CampaignOpponentDeck> legalWild = new List<CampaignOpponentDeck>();
            if (format.HasWild)
            {
                legalWild = FilterLegalOpponents(format, FormatType.FT_WILD, pool);
                RequireAllClasses(format, FormatType.FT_WILD, legalWild, formatFile);
            }

            IReadOnlyList<CampaignStarterDeck> starters = Array.Empty<CampaignStarterDeck>();
            if (!(format.IsLatest && string.Equals(format.StarterDecks, format.Id, StringComparison.Ordinal)))
            {
                if (!starterCache.TryGetValue(format.StarterDecks, out var loadedStarters))
                {
                    loadedStarters = LoadStarterDecks(format.StarterDecks, source);
                    starterCache[format.StarterDecks] = loadedStarters;
                }
                string starterFile = $"data/starters/{format.StarterDecks}.json";
                foreach (var cls in format.ClassEnums)
                {
                    int count = loadedStarters.Count(d => d.Class == cls);
                    if (count != 1)
                        throw CampaignJson.Error(starterFile, "$.decks",
                            $"expected exactly 1 starter deck for class '{ClassNameLower(cls)}' in format '{format.Id}', found {count}");
                }
                foreach (var deck in loadedStarters)
                {
                    if (!CampaignFormats.IsDeckLegal(format, FormatType.FT_STANDARD, deck.Class, deck.MainCardIds(), deck.SideboardMap(), out string reason))
                        throw CampaignJson.Error(starterFile, $"$.decks[{deck.Id}]",
                            $"starter deck '{deck.Id}' is not legal in Standard of format '{format.Id}': {reason}");
                }
                starters = loadedStarters.AsReadOnly();
            }

            format.SetDecks(legalStandard.AsReadOnly(), legalWild.AsReadOnly(), starters);
        }

        private static List<CampaignOpponentDeck> FilterLegalOpponents(CampaignFormat format, FormatType mode, List<CampaignOpponentDeck> pool)
        {
            var result = new List<CampaignOpponentDeck>();
            foreach (var deck in pool)
            {
                if (deck.Mode != mode) continue;
                if (!deck.MatchesPatch(format.SetsAsOf)) continue;
                if (!format.HasClass(deck.Class)) continue;
                if (!CampaignFormats.IsDeckLegal(format, mode, deck.Class, deck.MainCardIds(), deck.SideboardMap(), out _))
                    continue;
                result.Add(deck);
            }
            return result;
        }

        private static void RequireAllClasses(CampaignFormat format, FormatType mode, List<CampaignOpponentDeck> legal, string formatFile)
        {
            var missing = format.ClassEnums
                .Where(cls => !legal.Any(d => d.Class == cls))
                .Select(ClassNameLower)
                .ToArray();
            if (missing.Length > 0)
            {
                string modeName = mode == FormatType.FT_STANDARD ? "standard" : "wild";
                throw CampaignJson.Error(formatFile, "$.opponents",
                    $"format '{format.Id}' ({modeName}) has no legal opponent deck for class(es): {string.Join(", ", missing)}");
            }
        }

        private static List<CampaignOpponentDeck> LoadOpponentLibrary(string libId, ICampaignDataSource source)
        {
            if (libId == NpcStandardId) return LoadLegacyNpcLibrary(NpcStandardPath, FormatType.FT_STANDARD, source);
            if (libId == NpcWildId) return LoadLegacyNpcLibrary(NpcWildPath, FormatType.FT_WILD, source);

            string file = $"data/opponents/{libId}.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", OpponentRootKeys);
            string id = CampaignJson.RequireNonEmptyString(root, "id", file, "$");
            ValidateId(id, file, "$.id");
            if (!string.Equals(id, libId, StringComparison.Ordinal))
                throw CampaignJson.Error(file, "$.id", $"id '{id}' does not match file name '{libId}'");

            var arr = CampaignJson.RequireArray(root, "decks", file, "$");
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var decks = new List<CampaignOpponentDeck>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                string path = $"$.decks[{i}]";
                var obj = CampaignJson.ExpectObject(arr[i], file, path);
                CampaignJson.RejectUnknownFields(obj, file, path, OpponentDeckKeys);
                string deckId = CampaignJson.RequireNonEmptyString(obj, "id", file, path);
                ValidateId(deckId, file, CampaignJson.Join(path, "id"));
                if (!seenIds.Add(deckId))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "id"), $"duplicate deck id '{deckId}'");
                string name = CampaignJson.RequireNonEmptyString(obj, "name", file, path);
                string clsText = CampaignJson.RequireNonEmptyString(obj, "class", file, path);
                if (!ClassMap.TryGetValue(clsText, out var cardClass))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "class"), $"unknown class '{clsText}' (expected lowercase class name)");
                string modeText = CampaignJson.RequireNonEmptyString(obj, "mode", file, path);
                FormatType mode;
                if (modeText == "standard") mode = FormatType.FT_STANDARD;
                else if (modeText == "wild") mode = FormatType.FT_WILD;
                else throw CampaignJson.Error(file, CampaignJson.Join(path, "mode"), $"invalid mode '{modeText}' (expected 'standard' or 'wild')");

                var patches = new List<PatchVersion>();
                var patchTexts = CampaignJson.OptionalStringArray(obj, "patches", file, path);
                if (patchTexts != null)
                {
                    if (patchTexts.Count == 0)
                        throw CampaignJson.Error(file, CampaignJson.Join(path, "patches"), "patches must not be empty when present (omit field to match all formats)");
                    var seenPatches = new HashSet<PatchVersion>();
                    for (int j = 0; j < patchTexts.Count; j++)
                    {
                        if (!PatchVersion.TryParse(patchTexts[j], out var pv))
                            throw CampaignJson.Error(file, $"{path}.patches[{j}]", $"invalid patch version '{patchTexts[j]}'");
                        if (!seenPatches.Add(pv))
                            throw CampaignJson.Error(file, $"{path}.patches[{j}]", $"duplicate patch version '{patchTexts[j]}'");
                        patches.Add(pv);
                    }
                }

                var cards = ParseDeckCards(obj, file, path);
                var sideboards = ParseSideboards(obj, file, path);

                decks.Add(new CampaignOpponentDeck(deckId, name, clsText, cardClass, mode, patches.AsReadOnly(),
                    cards.AsReadOnly(), sideboards.AsReadOnly(),
                    obj.TryGetValue("admission", out object admission) && "casual".Equals(admission), ParseTags(obj, file, path)));
            }
            return decks;
        }

        private static List<CampaignOpponentDeck> LoadLegacyNpcLibrary(string file, FormatType mode, ICampaignDataSource source)
        {
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            int schema = CampaignJson.RequireInt(root, "schema", file, "$");
            if (schema != 1) throw CampaignJson.Error(file, "$.schema", $"unsupported schema {schema} (expected 1)");
            var arr = CampaignJson.RequireArray(root, "decks", file, "$");
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var decks = new List<CampaignOpponentDeck>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                string path = $"$.decks[{i}]";
                var obj = CampaignJson.ExpectObject(arr[i], file, path);
                string deckId = CampaignJson.RequireNonEmptyString(obj, "id", file, path);
                if (!seenIds.Add(deckId))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "id"), $"duplicate deck id '{deckId}'");
                string name = CampaignJson.RequireNonEmptyString(obj, "name", file, path);
                string clsText = CampaignJson.RequireNonEmptyString(obj, "class", file, path).ToLowerInvariant();
                if (!ClassMap.TryGetValue(clsText, out var cardClass))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "class"), $"unknown class '{clsText}'");
                var cards = ParseDeckCards(obj, file, path);
                var sideboards = ParseSideboards(obj, file, path);
                decks.Add(new CampaignOpponentDeck(deckId, name, clsText, cardClass, mode, Array.Empty<PatchVersion>(),
                    cards.AsReadOnly(), sideboards.AsReadOnly(),
                    obj.TryGetValue("admission", out object admission) && "casual".Equals(admission), ParseTags(obj, file, path)));
            }
            return decks;
        }

        private static List<CampaignStarterDeck> LoadStarterDecks(string starterId, ICampaignDataSource source)
        {
            string file = $"data/starters/{starterId}.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", StarterRootKeys);
            string id = CampaignJson.RequireNonEmptyString(root, "id", file, "$");
            ValidateId(id, file, "$.id");
            if (!string.Equals(id, starterId, StringComparison.Ordinal))
                throw CampaignJson.Error(file, "$.id", $"id '{id}' does not match file name '{starterId}'");

            var arr = CampaignJson.RequireArray(root, "decks", file, "$");
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var decks = new List<CampaignStarterDeck>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                string path = $"$.decks[{i}]";
                var obj = CampaignJson.ExpectObject(arr[i], file, path);
                CampaignJson.RejectUnknownFields(obj, file, path, StarterDeckKeys);
                string deckId = CampaignJson.RequireNonEmptyString(obj, "id", file, path);
                ValidateId(deckId, file, CampaignJson.Join(path, "id"));
                if (!seenIds.Add(deckId))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "id"), $"duplicate deck id '{deckId}'");
                string name = CampaignJson.RequireNonEmptyString(obj, "name", file, path);
                string clsText = CampaignJson.RequireNonEmptyString(obj, "class", file, path);
                if (!ClassMap.TryGetValue(clsText, out var cardClass))
                    throw CampaignJson.Error(file, CampaignJson.Join(path, "class"), $"unknown class '{clsText}' (expected lowercase class name)");
                var cards = ParseDeckCards(obj, file, path);
                var sideboards = ParseSideboards(obj, file, path);
                decks.Add(new CampaignStarterDeck(deckId, name, clsText, cardClass, CampaignJson.RequireNonEmptyString(obj, "style", file, path),
                    CampaignJson.RequireNonEmptyString(obj, "strategy", file, path), cards.AsReadOnly(),
                    sideboards.AsReadOnly()));
            }
            return decks;
        }

        private static CampaignDeckTags ParseTags(Dictionary<string, object> deck, string file, string path)
        {
            if (!deck.TryGetValue("tags", out object value)) return new CampaignDeckTags();
            path = CampaignJson.Join(path, "tags");
            var tags = CampaignJson.ExpectObject(value, file, path);
            var bands = CampaignJson.OptionalStringArray(tags, "bands", file, path);
            if (bands?.Count != 2) throw CampaignJson.Error(file, CampaignJson.Join(path, "bands"), "bands must be [lowest, highest]");
            return new CampaignDeckTags(CampaignJson.RequireNonEmptyString(tags, "archetype", file, path),
                CampaignJson.RequireInt(tags, "powerTier", file, path), CampaignJson.RequireInt(tags, "pilotDifficulty", file, path),
                CampaignJson.RequireInt(tags, "annoyance", file, path), CampaignJson.RequireInt(tags, "fun", file, path), bands[0], bands[1]);
        }

        private static List<CampaignDeckCard> ParseDeckCards(Dictionary<string, object> obj, string file, string path)
        {
            string fieldPath = CampaignJson.Join(path, "cards");
            var arr = CampaignJson.RequireArray(obj, "cards", file, path);
            var list = new List<CampaignDeckCard>(arr.Count);
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < arr.Count; i++)
            {
                string itemPath = $"{fieldPath}[{i}]";
                var entry = CampaignJson.ExpectObject(arr[i], file, itemPath);
                CampaignJson.RejectUnknownFields(entry, file, itemPath, DeckCardKeys);
                string cardId = CampaignJson.RequireNonEmptyString(entry, "id", file, itemPath);
                if (!seenIds.Add(cardId))
                    throw CampaignJson.Error(file, CampaignJson.Join(itemPath, "id"), $"duplicate card id '{cardId}'");
                if (!Cards.TryFromId(cardId, out _))
                    throw CampaignJson.Error(file, CampaignJson.Join(itemPath, "id"), $"unknown card id '{cardId}'");
                int count = CampaignJson.RequireInt(entry, "count", file, itemPath);
                if (count <= 0) throw CampaignJson.Error(file, CampaignJson.Join(itemPath, "count"), $"count must be positive, got {count}");
                list.Add(new CampaignDeckCard(cardId, count));
            }
            return list;
        }

        private static List<CampaignSideboard> ParseSideboards(Dictionary<string, object> obj, string file, string path)
        {
            var result = new List<CampaignSideboard>();
            if (!obj.TryGetValue("sideboards", out object val)) return result;
            var arr = CampaignJson.ExpectArray(val, file, CampaignJson.Join(path, "sideboards"));
            var seenOwners = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < arr.Count; i++)
            {
                string sbPath = $"{path}.sideboards[{i}]";
                var entry = CampaignJson.ExpectObject(arr[i], file, sbPath);
                CampaignJson.RejectUnknownFields(entry, file, sbPath, SideboardKeys);
                string owner = CampaignJson.RequireNonEmptyString(entry, "owner", file, sbPath);
                if (!seenOwners.Add(owner))
                    throw CampaignJson.Error(file, CampaignJson.Join(sbPath, "owner"), $"duplicate sideboard owner '{owner}'");
                var cards = ParseDeckCards(entry, file, sbPath);
                result.Add(new CampaignSideboard(owner, cards.AsReadOnly()));
            }
            return result;
        }

        private static RawCampaign ParseCampaign(string campaignId, ICampaignDataSource source)
        {
            string file = $"data/campaigns/{campaignId}.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", CampaignKeys);

            string id = CampaignJson.RequireNonEmptyString(root, "id", file, "$");
            ValidateId(id, file, "$.id");
            if (!string.Equals(id, campaignId, StringComparison.Ordinal))
                throw CampaignJson.Error(file, "$.id", $"id '{id}' does not match file name '{campaignId}'");

            string label = CampaignJson.RequireNonEmptyString(root, "label", file, "$");
            string newSaveStart = CampaignJson.RequireNonEmptyString(root, "newSaveStart", file, "$");
            var formatIds = CampaignJson.RequireStringArray(root, "formats", file, "$");
            if (formatIds.Count == 0) throw CampaignJson.Error(file, "$.formats", "must not be empty");
            ValidateDistinct(formatIds, file, "$.formats");
            for (int i = 0; i < formatIds.Count; i++)
                ValidateId(formatIds[i], file, $"$.formats[{i}]");

            if (!formatIds.Contains(newSaveStart, StringComparer.Ordinal))
                throw CampaignJson.Error(file, "$.newSaveStart", $"'{newSaveStart}' is not in campaign formats");

            var erasArr = CampaignJson.RequireArray(root, "eras", file, "$");
            if (erasArr.Count == 0) throw CampaignJson.Error(file, "$.eras", "must not be empty");

            var eras = new List<CampaignEra>(erasArr.Count);
            var seenEraIds = new HashSet<string>(StringComparer.Ordinal);
            var formatOwner = new Dictionary<string, string>(StringComparer.Ordinal);
            var concatenated = new List<string>();
            var formatSet = new HashSet<string>(formatIds, StringComparer.Ordinal);

            for (int i = 0; i < erasArr.Count; i++)
            {
                string eraPath = $"$.eras[{i}]";
                var obj = CampaignJson.ExpectObject(erasArr[i], file, eraPath);
                CampaignJson.RejectUnknownFields(obj, file, eraPath, EraKeys);
                string eraId = CampaignJson.RequireNonEmptyString(obj, "id", file, eraPath);
                ValidateId(eraId, file, CampaignJson.Join(eraPath, "id"));
                if (!seenEraIds.Add(eraId))
                    throw CampaignJson.Error(file, CampaignJson.Join(eraPath, "id"), $"duplicate era id '{eraId}'");
                string eraLabel = CampaignJson.RequireNonEmptyString(obj, "label", file, eraPath);
                var eraFormats = CampaignJson.RequireStringArray(obj, "formats", file, eraPath);
                if (eraFormats.Count == 0)
                    throw CampaignJson.Error(file, CampaignJson.Join(eraPath, "formats"), "must not be empty");
                ValidateDistinct(eraFormats, file, CampaignJson.Join(eraPath, "formats"));
                foreach (string fId in eraFormats)
                {
                    if (formatOwner.TryGetValue(fId, out string prevEra))
                        throw CampaignJson.Error(file, CampaignJson.Join(eraPath, "formats"),
                            $"format '{fId}' appears in two eras: '{prevEra}' and '{eraId}'");
                    if (!formatSet.Contains(fId))
                        throw CampaignJson.Error(file, CampaignJson.Join(eraPath, "formats"),
                            $"format '{fId}' is not listed in campaign $.formats");
                    formatOwner[fId] = eraId;
                    concatenated.Add(fId);
                }
                string start = CampaignJson.RequireNonEmptyString(obj, "start", file, eraPath);
                if (!eraFormats.Contains(start, StringComparer.Ordinal))
                    throw CampaignJson.Error(file, CampaignJson.Join(eraPath, "start"),
                        $"start format '{start}' is not in era '{eraId}'");
                string track = CampaignJson.RequireNonEmptyString(obj, "track", file, eraPath);
                ValidateId(track, file, CampaignJson.Join(eraPath, "track"));

                var offersArr = CampaignJson.RequireArray(obj, "offers", file, eraPath);
                var offers = new List<CampaignOffer>(offersArr.Count);
                var seenLevels = new HashSet<int>();
                for (int j = 0; j < offersArr.Count; j++)
                {
                    string offerPath = $"{eraPath}.offers[{j}]";
                    var offerObj = CampaignJson.ExpectObject(offersArr[j], file, offerPath);
                    CampaignJson.RejectUnknownFields(offerObj, file, offerPath, OfferKeys);
                    int level = CampaignJson.RequireInt(offerObj, "level", file, offerPath);
                    if (level < 2)
                        throw CampaignJson.Error(file, CampaignJson.Join(offerPath, "level"), $"offer level must be >= 2, got {level}");
                    if (!seenLevels.Add(level))
                        throw CampaignJson.Error(file, CampaignJson.Join(offerPath, "level"), $"duplicate offer level {level} in era '{eraId}'");
                    string to = CampaignJson.RequireNonEmptyString(offerObj, "to", file, offerPath);
                    if (!formatSet.Contains(to))
                        throw CampaignJson.Error(file, CampaignJson.Join(offerPath, "to"), $"offer target format '{to}' is not in campaign formats");
                    offers.Add(new CampaignOffer(level, to));
                }
                eras.Add(new CampaignEra(eraId, eraLabel, eraFormats.AsReadOnly(), start, track, offers.AsReadOnly()));
            }

            if (!concatenated.SequenceEqual(formatIds, StringComparer.Ordinal))
                throw CampaignJson.Error(file, "$.eras", "concatenating era formats does not match $.formats in exact order");

            return new RawCampaign
            {
                File = file,
                Id = id,
                Label = label,
                NewSaveStart = newSaveStart,
                FormatIds = formatIds,
                Eras = eras
            };
        }

        private static RawFormat ParseFormatRaw(string formatId, ICampaignDataSource source, Dictionary<string, RawFormat> cache)
        {
            if (cache.TryGetValue(formatId, out var existing)) return existing;
            string file = $"data/formats/{formatId}.json";
            var root = CampaignJson.ExpectObject(CampaignJson.Parse(source.ReadText(file), file), file, "$");
            CampaignJson.RequireSchemaVersion(root, file);
            CampaignJson.RejectUnknownFields(root, file, "$", FormatKeys);

            string id = CampaignJson.RequireNonEmptyString(root, "id", file, "$");
            ValidateId(id, file, "$.id");
            if (!string.Equals(id, formatId, StringComparison.Ordinal))
                throw CampaignJson.Error(file, "$.id", $"id '{id}' does not match file name '{formatId}'");
            string label = CampaignJson.RequireNonEmptyString(root, "label", file, "$");
            string date = CampaignJson.RequireNonEmptyString(root, "date", file, "$");
            if (!DatePattern.IsMatch(date) || !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw CampaignJson.Error(file, "$.date", $"invalid date '{date}' (expected yyyy-mm-dd)");

            string cardsAsOfText = CampaignJson.RequireNonEmptyString(root, "cardsAsOf", file, "$");
            bool isLatest = cardsAsOfText == "latest";
            PatchVersion? cardsAsOf = null;
            if (!isLatest)
            {
                if (!PatchVersion.TryParse(cardsAsOfText, out var parsedCards))
                    throw CampaignJson.Error(file, "$.cardsAsOf", $"invalid patch version '{cardsAsOfText}'");
                if (parsedCards < new PatchVersion(35, 0) || parsedCards >= CardVersions.MainFile)
                    throw CampaignJson.Error(file, "$.cardsAsOf", $"unsupported historical patch '{cardsAsOfText}'");
                cardsAsOf = parsedCards;
            }

            PatchVersion setsAsOf;
            if (root.ContainsKey("setsAsOf"))
            {
                string setsAsOfText = CampaignJson.RequireNonEmptyString(root, "setsAsOf", file, "$");
                if (!PatchVersion.TryParse(setsAsOfText, out setsAsOf))
                    throw CampaignJson.Error(file, "$.setsAsOf", $"invalid patch version '{setsAsOfText}'");
            }
            else if (isLatest)
            {
                throw CampaignJson.Error(file, "$.setsAsOf", "setsAsOf is required when cardsAsOf is 'latest'");
            }
            else
            {
                setsAsOf = cardsAsOf.Value;
            }

            string basedOn = CampaignJson.OptionalNonEmptyString(root, "basedOn", file, "$");
            if (basedOn != null) ValidateId(basedOn, file, "$.basedOn");

            var raw = new RawFormat
            {
                File = file,
                Id = id,
                Label = label,
                Date = date,
                IsLatest = isLatest,
                CardsAsOf = cardsAsOf,
                SetsAsOf = setsAsOf,
                BasedOn = basedOn,
                Modes = CampaignJson.OptionalStringArray(root, "modes", file, "$"),
                Classes = CampaignJson.OptionalStringArray(root, "classes", file, "$"),
                StandardSets = CampaignJson.OptionalStringArray(root, "standardSets", file, "$"),
                StandardAdd = CampaignJson.OptionalStringArray(root, "standardAdd", file, "$"),
                StandardBan = CampaignJson.OptionalStringArray(root, "standardBan", file, "$"),
                WildSets = CampaignJson.OptionalStringArray(root, "wildSets", file, "$"),
                WildAdd = CampaignJson.OptionalStringArray(root, "wildAdd", file, "$"),
                WildBan = CampaignJson.OptionalStringArray(root, "wildBan", file, "$"),
                NewestSet = CampaignJson.OptionalNonEmptyString(root, "newestSet", file, "$"),
                Packs = CampaignJson.OptionalStringArray(root, "packs", file, "$"),
                TrialSets = CampaignJson.OptionalStringArray(root, "trialSets", file, "$"),
                StarterDecks = CampaignJson.OptionalNonEmptyString(root, "starterDecks", file, "$"),
                Opponents = CampaignJson.OptionalStringArray(root, "opponents", file, "$")
            };

            cache[formatId] = raw;
            return raw;
        }

        private static List<RawFormat> ResolveInheritance(RawFormat leaf, ICampaignDataSource source, Dictionary<string, RawFormat> cache)
        {
            var chain = new List<RawFormat>();
            var visiting = new List<string>();
            var current = leaf;
            while (current != null)
            {
                if (visiting.Contains(current.Id, StringComparer.Ordinal))
                {
                    visiting.Add(current.Id);
                    throw CampaignJson.Error(leaf.File, "$.basedOn",
                        $"circular basedOn dependency: {string.Join(" -> ", visiting)}");
                }
                visiting.Add(current.Id);
                chain.Add(current);
                if (current.BasedOn == null) break;
                current = ParseFormatRaw(current.BasedOn, source, cache);
            }
            return chain;
        }

        private static T RequireInherited<T>(List<RawFormat> chain, Func<RawFormat, T> get, string leafFile, string field) where T : class =>
            chain.Select(get).FirstOrDefault(value => value != null)
                ?? throw CampaignJson.Error(leafFile, "$." + field, $"missing required field '{field}' (not set on format or any basedOn ancestor)");

        private static List<string> OptionalInherited(List<RawFormat> chain, Func<RawFormat, List<string>> get) =>
            chain.Select(get).FirstOrDefault(value => value != null) ?? new List<string>();

        private static void ValidateId(string id, string file, string path)
        {
            if (string.IsNullOrEmpty(id) || !IdPattern.IsMatch(id))
                throw CampaignJson.Error(file, path, $"invalid id '{id}' (allowed characters: a-z, 0-9, '.', '-')");
        }

        private static void ValidateDistinct(List<string> values, string file, string path)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < values.Count; i++)
            {
                if (!seen.Add(values[i]))
                    throw CampaignJson.Error(file, $"{path}[{i}]", $"duplicate entry '{values[i]}'");
            }
        }

        private static void ValidateSetList(List<string> sets, HashSet<string> knownSets, string file, string path)
        {
            ValidateDistinct(sets, file, path);
            for (int i = 0; i < sets.Count; i++)
            {
                if (!knownSets.Contains(sets[i]))
                    throw CampaignJson.Error(file, $"{path}[{i}]", $"unknown set '{sets[i]}' (not in set-table.json)");
            }
        }

        private static void ValidateCollectibleList(List<string> cardIds, string file, string path)
        {
            ValidateDistinct(cardIds, file, path);
            for (int i = 0; i < cardIds.Count; i++)
            {
                string id = cardIds[i];
                if (!Cards.TryFromId(id, out var card))
                    throw CampaignJson.Error(file, $"{path}[{i}]", $"unknown card id '{id}'");
                if (!card.Collectible)
                    throw CampaignJson.Error(file, $"{path}[{i}]", $"card '{id}' is not collectible");
            }
        }

        private static HashSet<int> ToIdentitySet(HashSet<string> printingIds)
        {
            var ids = new HashSet<int>();
            foreach (string id in printingIds)
                if (Cards.TryFromId(id, out var card))
                    ids.Add(CampaignFormat.DeckIdentity(card));
            return ids;
        }

        internal static string ClassNameLower(CardClass cardClass) =>
            (int)cardClass == 14 ? "demonhunter" : cardClass.ToString().ToLowerInvariant();
    }
}
