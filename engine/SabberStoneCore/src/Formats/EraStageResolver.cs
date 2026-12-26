using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;

namespace SabberStoneCore.Formats
{
    public enum EraDeckAdmission
    {
        Allowed,
        UnknownPrinting,
        Unavailable,
        NotCollectible,
        Unimplemented,
        OutsideDeckSets,
        Excluded,
        WrongClass
    }

    /// <summary>Resolves an authored stage against explicit card definitions without loading an installed catalog.</summary>
    public static class EraStageResolver
    {
        public static ResolvedEraStage Resolve(EraStageSpec spec, IEnumerable<Card> definitions)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));

            var byId = new Dictionary<string, Card>(StringComparer.Ordinal);
            var declaredDbfs = new HashSet<int>();
            foreach (var card in definitions)
            {
                if (card == null || string.IsNullOrWhiteSpace(card.Id) || card.Id.StartsWith("$", StringComparison.Ordinal) ||
                    card.AssetId <= 0 || !declaredDbfs.Add(card.AssetId) || byId.ContainsKey(card.Id))
                    throw new InvalidDataException("Invalid or ambiguous stage printing: " + card?.Id);
                byId.Add(card.Id, card);
            }
            if (byId.Count == 0) throw new InvalidDataException("The stage has no card definitions.");
            var definedSets = new HashSet<int>(byId.Values.Select(card => (int)card.Set));
            var unknownSet = spec.DeckSets.Concat(spec.GenerationSets).Concat(spec.PastSets)
                .FirstOrDefault(id => !definedSets.Contains(id));
            if (unknownSet != 0) throw new InvalidDataException("No definitions for stage set " + unknownSet + ".");
            var overrides = spec.CardOverrides.ToDictionary(row => row.CardId, StringComparer.Ordinal);
            foreach (string id in overrides.Keys)
                if (!byId.ContainsKey(id)) throw new InvalidDataException("No definition for requested printing " + id + ".");

            var roots = CardIdentity.ComputeRoots(byId.Values, byId);
            var cards = new Dictionary<string, Card>(StringComparer.Ordinal);
            var admission = new Dictionary<string, EraDeckAdmission>(StringComparer.Ordinal);
            var generation = new List<OfflinePoolPolicy.Member>();
            var past = new List<OfflinePoolPolicy.Member>();
            var dependencies = new List<string>();
            foreach (var card in byId.Values.OrderBy(card => card.AssetId))
            {
                overrides.TryGetValue(card.Id, out var row);
                int set = (int)card.Set;
                EraCardPools pools = row?.Pools ??
                    ((spec.DeckSets.Contains(set) ? EraCardPools.Deck : EraCardPools.None) |
                    (spec.GenerationSets.Contains(set) ? EraCardPools.Generation : EraCardPools.None) |
                    (spec.PastSets.Contains(set) ? EraCardPools.Past : EraCardPools.None));
                bool collectible = card.Collectible && !card.Id.StartsWith("HERO", StringComparison.Ordinal);
                const EraCardPools collectiblePools = EraCardPools.Deck | EraCardPools.Generation | EraCardPools.Past;
                if (row?.Pools is { } requested && (requested & collectiblePools) != 0 && (!collectible || !card.Implemented))
                    throw new InvalidDataException("Collectible membership requires an implemented collectible printing: " + card.Id);

                if (row?.AvailableFrom > spec.AvailabilityDate || row?.AvailableUntil <= spec.AvailabilityDate)
                {
                    admission.Add(card.Id, EraDeckAdmission.Unavailable);
                    continue;
                }

                admission.Add(card.Id, !collectible ? EraDeckAdmission.NotCollectible :
                    !card.Implemented ? EraDeckAdmission.Unimplemented :
                    pools.HasFlag(EraCardPools.Deck) ? EraDeckAdmission.Allowed :
                    row?.Pools.HasValue == true ? EraDeckAdmission.Excluded : EraDeckAdmission.OutsideDeckSets);
                if (!collectible || !card.Implemented) pools &= ~collectiblePools;
                if (pools == EraCardPools.None) continue;

                var definition = card.CloneForStage(roots.TryGetValue(card.AssetId, out int root) ? root : card.AssetId);
                cards.Add(card.Id, definition);
                if (pools.HasFlag(EraCardPools.Generation)) generation.Add(new OfflinePoolPolicy.Member(definition, "Standard"));
                if (pools.HasFlag(EraCardPools.Past)) past.Add(new OfflinePoolPolicy.Member(definition, "Past"));
                if (pools.HasFlag(EraCardPools.Dependency)) dependencies.Add(card.Id);
            }
            return new ResolvedEraStage(spec, cards, admission, generation.ToArray(), past.ToArray(), dependencies.ToArray());
        }
    }
}
