using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Formats
{
    /// <summary>A validated stage and its pinned card definitions and pool order.</summary>
    public sealed class ResolvedEraStage
    {
        private static readonly Lazy<ResolvedEraStage> VioletHoldCache =
            new Lazy<ResolvedEraStage>(ResolveVioletHold);
        private readonly Dictionary<string, Card> _definitions;
        private readonly Dictionary<int, Card> _definitionsByAssetId;
        private readonly Dictionary<string, EraDeckAdmission> _admission;
        internal bool UsesInstalledDefinitions => _definitions == null;
        internal IEnumerable<Card> Definitions => _definitions?.Values;
        public static ResolvedEraStage VioletHold => VioletHoldCache.Value;

        public EraStageSpec Spec { get; }
        public OfflinePoolManifest Manifest { get; }
        public string GameplayFingerprint => Manifest.Hash;
        public IReadOnlyList<string> DeckCardIds { get; }
        public IReadOnlyList<string> GenerationCardIds { get; }
        public IReadOnlyList<string> PastCardIds { get; }
        public IReadOnlyList<string> DependencyCardIds { get; }

        internal ResolvedEraStage(EraStageSpec spec, Dictionary<string, Card> definitions,
            Dictionary<string, EraDeckAdmission> admission, OfflinePoolPolicy.Member[] generation,
            OfflinePoolPolicy.Member[] past, string[] dependencies)
        {
            Spec = spec;
            _definitions = definitions;
            _definitionsByAssetId = definitions.Values.ToDictionary(card => card.AssetId);
            _admission = admission;
            DeckCardIds = Array.AsReadOnly(definitions.Values.OrderBy(card => card.AssetId)
                .Where(card => admission[card.Id] == EraDeckAdmission.Allowed).Select(card => card.Id).ToArray());
            Manifest = new OfflinePoolManifest(this, definitions.Values, generation, past, dependencies);

            GenerationCardIds = MemberIds(Manifest.Standard);
            PastCardIds = MemberIds(Manifest.Past);
            DependencyCardIds = Array.AsReadOnly(dependencies);
        }

        private ResolvedEraStage(ResolvedEraStage source)
        {
            Spec = source.Spec;
            _admission = source._admission;
            DeckCardIds = source.DeckCardIds;
            GenerationCardIds = source.GenerationCardIds;
            PastCardIds = source.PastCardIds;
            DependencyCardIds = source.DependencyCardIds;
            _definitions = source._definitions.ToDictionary(row => row.Key,
                row => row.Value.CloneForStage(row.Value.Identity), StringComparer.Ordinal);
            foreach (var card in _definitions.Values) card.StageOwner = this;
            _definitionsByAssetId = _definitions.Values.ToDictionary(card => card.AssetId);
            Manifest = new OfflinePoolManifest(source.Manifest, this);
        }

        internal ResolvedEraStage BindForMatch() => UsesInstalledDefinitions ? this : new ResolvedEraStage(this);

        private ResolvedEraStage(EraStageSpec spec, OfflinePoolManifest manifest, string[] deck, string[] dependencies)
        {
            Spec = spec;
            Manifest = manifest;
            DeckCardIds = Array.AsReadOnly(deck);
            GenerationCardIds = MemberIds(manifest.Standard);
            PastCardIds = MemberIds(manifest.Past);
            DependencyCardIds = Array.AsReadOnly(dependencies);
            _admission = deck.ToDictionary(id => id, _ => EraDeckAdmission.Allowed, StringComparer.Ordinal);
        }

        private static IReadOnlyList<string> MemberIds(IEnumerable<OfflinePoolPolicy.Member> members) =>
            Array.AsReadOnly(members.Select(member => member.CardId).ToArray());

        private static ResolvedEraStage ResolveVioletHold()
        {
            var policy = OfflinePoolPolicy.Load();
            if (policy.ActiveMetaId != "violet-hold") throw new InvalidDataException("The installed Violet Hold catalog is missing.");
            var meta = policy.Metas.Single(entry => entry.Id == policy.ActiveMetaId);
            var manifest = OfflinePoolManifest.Installed;
            var sets = meta.SetIds.Values.ToArray();
            var pastSets = manifest.Past.Select(member => (int)OfflinePoolManifest.Definition(member).Set)
                .Except(sets).Distinct();
            var deck = Cards.All.Where(card => Cards.IsFormatLegal(card, FormatType.FT_STANDARD))
                .OrderBy(card => card.AssetId).Select(card => card.Id).ToArray();
            var members = manifest.Standard.Concat(manifest.Past).ToArray();
            var dependencies = members.SelectMany(member => member.DependencyIds)
                .Concat(policy.Dependencies.Select(row => row.CardId))
                .Concat(policy.Dependencies.SelectMany(row => row.DependencyIds))
                .Distinct(StringComparer.Ordinal).Select(id => Cards.FromId(id)).OrderBy(card => card.AssetId)
                .Select(card => card.Id).ToArray();
            var spec = new EraStageSpec("standard", policy.ActiveMetaId, policy.PolicyVersion, policy.ClientBuild,
                "installed", EraStageKind.Standard, sets, sets, pastSets, newestSet: manifest.NewestSetId);
            return new ResolvedEraStage(spec, manifest, deck, dependencies);
        }

        internal Card Definition(string id) => id == null ? null : UsesInstalledDefinitions
            ? (Cards.TryFromId(id, out var installed) ? installed : null) : _definitions.TryGetValue(id, out var card) ? card : null;

        internal Card Definition(int assetId) => UsesInstalledDefinitions ? Cards.FromAssetId(assetId)
            : _definitionsByAssetId.TryGetValue(assetId, out var card) ? card : null;

        // Both keys must resolve to the same printing. Reprints share a copy identity but never a catalogue entry.
        internal Card ExactDefinition(string id, int assetId)
        {
            if (assetId <= 0) return null;
            var printing = Definition(id);
            return ReferenceEquals(printing, Definition(assetId)) ? printing : null;
        }

        /// <summary>A detached copy of an admitted printing, or null if the printing is unavailable.</summary>
        public Card FindCard(string id)
        {
            if (UsesInstalledDefinitions && !IsDeckLegal(id) && !GenerationCardIds.Contains(id) &&
                !PastCardIds.Contains(id) && !DependencyCardIds.Contains(id)) return null;
            var definition = Definition(id);
            return definition?.CloneForStage(definition.Identity);
        }

        /// <summary>Identity-only admission for deck editors, with an optional class check.</summary>
        public EraDeckAdmission DeckAdmission(string id, CardClass? heroClass = null)
        {
            if (id == null) return EraDeckAdmission.UnknownPrinting;
            if (!_admission.TryGetValue(id, out var result))
            {
                if (!UsesInstalledDefinitions) return EraDeckAdmission.UnknownPrinting;
                var card = Definition(id);
                return card == null ? EraDeckAdmission.UnknownPrinting : !card.Collectible ? EraDeckAdmission.NotCollectible :
                    !card.Implemented ? EraDeckAdmission.Unimplemented : EraDeckAdmission.OutsideDeckSets;
            }
            return result == EraDeckAdmission.Allowed && heroClass.HasValue &&
                !CardClassRules.IsAllowedInDeck(Definition(id), heroClass.Value) ? EraDeckAdmission.WrongClass : result;
        }

        public bool IsDeckLegal(string id, CardClass? heroClass = null) => DeckAdmission(id, heroClass) == EraDeckAdmission.Allowed;
    }
}
