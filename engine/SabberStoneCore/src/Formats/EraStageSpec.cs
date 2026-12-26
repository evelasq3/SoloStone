using System;
using System.Collections.Generic;
using System.Linq;

namespace SabberStoneCore.Formats
{
    // Keep the stage model outside the snapshot codec's closed list of serialized namespaces.
    public enum EraStageKind { PreStandard, Standard, Wild }

    [Flags]
    public enum EraCardPools
    {
        None = 0,
        Deck = 1,
        Generation = 2,
        Past = 4,
        Dependency = 8
    }

    /// <summary>
    /// Optional half-open calendar window and membership override for one exact printing.
    /// A null Pools value keeps normal set membership. An explicit override replaces it.
    /// </summary>
    public sealed class EraCardOverride
    {
        public string CardId { get; }
        public EraCardPools? Pools { get; }
        public DateTime? AvailableFrom { get; }
        public DateTime? AvailableUntil { get; }

        public EraCardOverride(string cardId, EraCardPools? pools = null, DateTime? availableFrom = null,
            DateTime? availableUntil = null)
        {
            CardId = EraStageSpec.RequireText(cardId, nameof(cardId));
            const EraCardPools known = EraCardPools.Deck | EraCardPools.Generation | EraCardPools.Past | EraCardPools.Dependency;
            if (pools is { } value && ((value & ~known) != 0 ||
                (value & (EraCardPools.Generation | EraCardPools.Past)) == (EraCardPools.Generation | EraCardPools.Past)))
                throw new ArgumentOutOfRangeException(nameof(pools));
            Pools = pools;
            AvailableFrom = EraStageSpec.CalendarDate(availableFrom, nameof(availableFrom));
            AvailableUntil = EraStageSpec.CalendarDate(availableUntil, nameof(availableUntil));
            if (AvailableFrom >= AvailableUntil)
                throw new ArgumentException("A release window must end after it starts.");
        }
    }

    /// <summary>Immutable gameplay inputs for one revision of a stage.</summary>
    public sealed class EraStageSpec
    {
        public string FormatId { get; }
        public string StageId { get; }
        public string Revision { get; }
        public string BalanceVersion { get; }
        /// <summary>Revision of the executable rules and effect recipes supplied with the definitions.</summary>
        public string RuleVersion { get; }
        public EraStageKind Kind { get; }
        public DateTime? AvailabilityDate { get; }
        public IReadOnlyList<int> DeckSets { get; }
        public IReadOnlyList<int> GenerationSets { get; }
        public IReadOnlyList<int> PastSets { get; }
        public int? NewestSet { get; }
        public IReadOnlyList<EraCardOverride> CardOverrides { get; }
        public string ProgressionReference { get; }

        public EraStageSpec(string formatId, string stageId, string revision, string balanceVersion, string ruleVersion,
            EraStageKind kind, IEnumerable<int> deckSets, IEnumerable<int> generationSets,
            IEnumerable<int> pastSets = null, DateTime? availabilityDate = null,
            IEnumerable<EraCardOverride> cardOverrides = null, int? newestSet = null, string progressionReference = null)
        {
            FormatId = RequireText(formatId, nameof(formatId));
            StageId = RequireText(stageId, nameof(stageId));
            Revision = RequireText(revision, nameof(revision));
            BalanceVersion = RequireText(balanceVersion, nameof(balanceVersion));
            RuleVersion = RequireText(ruleVersion, nameof(ruleVersion));
            if (!Enum.IsDefined(typeof(EraStageKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
            Kind = kind;
            AvailabilityDate = CalendarDate(availabilityDate, nameof(availabilityDate));
            DeckSets = FreezeSets(deckSets ?? throw new ArgumentNullException(nameof(deckSets)));
            GenerationSets = FreezeSets(generationSets ?? throw new ArgumentNullException(nameof(generationSets)));
            PastSets = FreezeSets(pastSets ?? Array.Empty<int>());
            if (GenerationSets.Intersect(PastSets).Any())
                throw new ArgumentException("Generation and Past sets must be disjoint.");
            if (newestSet.HasValue && !GenerationSets.Contains(newestSet.Value))
                throw new ArgumentException("The newest set must belong to the ordinary generation roster.", nameof(newestSet));
            NewestSet = newestSet;
            var overrides = (cardOverrides ?? Array.Empty<EraCardOverride>()).ToArray();
            if (overrides.Any(row => row == null) || overrides.Select(row => row.CardId).Distinct(StringComparer.Ordinal).Count() != overrides.Length)
                throw new ArgumentException("Card overrides must name unique printings.", nameof(cardOverrides));
            if (!AvailabilityDate.HasValue && overrides.Any(row => row.AvailableFrom.HasValue || row.AvailableUntil.HasValue))
                throw new ArgumentException("Release windows require a stage availability date.", nameof(availabilityDate));
            CardOverrides = Array.AsReadOnly(overrides.OrderBy(row => row.CardId, StringComparer.Ordinal).ToArray());
            ProgressionReference = progressionReference == null ? null : RequireText(progressionReference, nameof(progressionReference));
        }

        private static IReadOnlyList<int> FreezeSets(IEnumerable<int> sets)
        {
            var ids = sets.OrderBy(id => id).ToArray();
            if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Length)
                throw new ArgumentException("Set IDs must be unique positive integers.");
            return Array.AsReadOnly(ids);
        }

        internal static string RequireText(string value, string parameter) =>
            string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("A value is required.", parameter) : value;

        internal static DateTime? CalendarDate(DateTime? value, string parameter)
        {
            if (!value.HasValue) return null;
            if (value.Value.TimeOfDay != TimeSpan.Zero) throw new ArgumentException("Use a date without a time.", parameter);
            return DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified);
        }
    }
}
