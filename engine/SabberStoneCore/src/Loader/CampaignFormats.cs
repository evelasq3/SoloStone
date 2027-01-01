using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    public static class CampaignFormats
    {
        public const string DefaultCampaignId = "era-mode";

        private static CampaignFormat _selected;
        private static OfflinePoolManifest _selectedManifest;

        public static CampaignFormat Selected => _selected;
        internal static OfflinePoolManifest SelectedManifest => _selectedManifest;
        internal static CampaignFormat Past => _selected is { IsLatest: false } ? _selected : null;

        // The game client runs every match as FT_WILD and names the mode in PoolFormat.
        internal static FormatType Mode(Game game) =>
            game.PoolFormat == Config.GenerationFormat.Wild ? FormatType.FT_WILD : FormatType.FT_STANDARD;

        public static Campaign Load(string campaignId = DefaultCampaignId, string dataRoot = null) =>
            CampaignLoader.Load(campaignId, CampaignLoader.SourceFor(dataRoot), validateDecks: true, out _);

        internal static Campaign LoadWithoutDecks(string campaignId = DefaultCampaignId, string dataRoot = null) =>
            CampaignLoader.Load(campaignId, CampaignLoader.SourceFor(dataRoot), validateDecks: false, out _);

        public static CampaignFormat Select(string formatId, string dataRoot = null)
        {
            if (string.IsNullOrWhiteSpace(formatId))
                throw new ArgumentException("Format id must not be empty.", nameof(formatId));
            if (_selected != null)
                throw new InvalidOperationException($"Campaign format '{_selected.Id}' is already selected.");
            if (CardVersions.CardsLoaded)
                throw new InvalidOperationException("CampaignFormats.Select must be called before any card is read.");

            var source = CampaignLoader.SourceFor(dataRoot);
            var rawFormat = CampaignLoader.ReadFormatWithoutCards(DefaultCampaignId, formatId, source);
            if (!rawFormat.IsLatest)
                CardVersions.LoadPast(rawFormat.CardsAsOf.Value);

            var campaign = CampaignLoader.Load(DefaultCampaignId, source, validateDecks: false, out var neverRandomIds);
            var format = campaign.FormatById[formatId];
            CampaignLoader.ValidateDecks(source, new[] { format });
            _selectedManifest = format.IsLatest ? null : OfflinePoolManifest.ForCampaignFormat(format, neverRandomIds);
            _selected = format;
            return format;
        }

        public static bool IsDeckLegal(
            CampaignFormat format,
            FormatType mode,
            CardClass heroClass,
            IEnumerable<string> mainCardIds,
            IReadOnlyDictionary<string, string[]> sideboards,
            out string reason)
        {
            reason = null;
            if (format == null) { reason = "format is null"; return false; }
            if (mainCardIds == null) { reason = "deck card list is null"; return false; }
            if (!format.HasMode(mode))
            {
                reason = $"mode '{mode}' is not available in format '{format.Id}'";
                return false;
            }
            if (!format.HasClass(heroClass))
            {
                reason = $"class '{CampaignLoader.ClassNameLower(heroClass)}' is not available in format '{format.Id}'";
                return false;
            }

            var mainList = mainCardIds.ToArray();
            var countsByIdentity = new Dictionary<int, (Card Sample, int Count)>();

            foreach (string id in mainList)
            {
                if (id == null || !Cards.TryFromId(id, out var card))
                {
                    reason = $"unknown card id '{id}'";
                    return false;
                }
                if (!card.Implemented)
                {
                    reason = $"card '{id}' is not implemented";
                    return false;
                }
                if (!card.Collectible) continue;
                if (!format.IsCardLegal(card, mode))
                {
                    reason = $"card '{id}' is not legal in {mode} of format '{format.Id}'";
                    return false;
                }
                int identity = CampaignFormat.DeckIdentity(card);
                if (countsByIdentity.TryGetValue(identity, out var existing))
                    countsByIdentity[identity] = (existing.Sample, existing.Count + 1);
                else
                    countsByIdentity[identity] = (card, 1);
            }

            foreach (var pair in countsByIdentity)
            {
                int limit = pair.Value.Sample.MaxAllowedInDeck;
                if (pair.Value.Count > limit)
                {
                    reason = $"card '{pair.Value.Sample.Id}' exceeds copy limit ({pair.Value.Count} > {limit})";
                    return false;
                }
            }

            if (sideboards != null)
            {
                foreach (var row in sideboards)
                {
                    if (row.Value == null) continue;
                    foreach (string id in row.Value)
                    {
                        if (id == null || !Cards.TryFromId(id, out var card))
                        {
                            reason = $"unknown sideboard card id '{id}'";
                            return false;
                        }
                        if (!card.Implemented)
                        {
                            reason = $"sideboard card '{id}' is not implemented";
                            return false;
                        }
                        if (!card.Collectible) continue;
                        if (row.Key == DeckbuildingRules.Zilliax && DeckbuildingRules.IsZilliaxModule(id)) continue;
                        if (!format.IsCardLegal(card, mode))
                        {
                            reason = $"sideboard card '{id}' is not legal in {mode} of format '{format.Id}'";
                            return false;
                        }
                    }
                }
            }

            var fabledErrors = FabledRules.DeckErrors(mainList).ToArray();
            if (fabledErrors.Length > 0)
            {
                reason = string.Join("; ", fabledErrors);
                return false;
            }

            int expectedSize = FabledRules.DeckSize(mainList);
            if (mainList.Length != expectedSize)
            {
                reason = $"deck size {mainList.Length} does not equal expected size {expectedSize}";
                return false;
            }

            try
            {
                DeckbuildingRules.Validate(mainList, heroClass, sideboards, mode, complete: true, drafted: false, pastFormat: format.IsLatest ? null : format);
            }
            catch (InvalidOperationException ex)
            {
                reason = ex.Message;
                return false;
            }

            return true;
        }
    }
}
