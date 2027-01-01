using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    internal sealed class CardVersion
    {
        public PatchVersion From { get; }
        public string Source { get; }
        // Can run twice on one card: set values, never add to them.
        public Action<Card> Apply { get; }
        public bool IsRegistered => Apply == null;

        internal CardVersion(PatchVersion from, string source, Action<Card> apply = null)
        {
            From = from;
            Source = source;
            Apply = apply;
        }
    }

    internal static class CardVersions
    {
        internal static readonly PatchVersion Newest = new PatchVersion(37, 0, 2);

        internal static readonly PatchVersion MainFile = new PatchVersion(37, 0, 0);

        private static readonly PatchVersion Oldest = new PatchVersion(35, 0);

        internal static PatchVersion Date => Preview?.Patch ?? historical ?? Newest;
        internal static bool CardsLoaded { get; set; }

        private static PatchVersion? historical;

        internal static void LoadPast(PatchVersion date)
        {
            if (date < Oldest || date >= MainFile)
                throw new InvalidOperationException($"No past cards for patch {date}: choose one from {Oldest} up to, but not including, {MainFile}");
            if (CardsLoaded || historical.HasValue || Preview != null)
                throw new InvalidOperationException("Select one past date before loading cards");
            historical = date;
        }

        internal static PatchPreview Preview
        {
            get => preview;
            set
            {
                if (CardsLoaded || historical.HasValue) throw new InvalidOperationException("Select one patch before loading cards");
                if (value != null && value.Patch <= Newest)
                    throw new InvalidOperationException($"Patch {value.Patch} is not newer than {Newest}, which today's game plays");
                preview = value;
            }
        }
        private static PatchPreview preview;

        internal sealed class PatchPreview
        {
            public PatchVersion Patch;
            public string Facts;
            public IReadOnlyDictionary<string, CardVersion> Versions = new Dictionary<string, CardVersion>();
        }

        internal static IReadOnlyList<CardVersion> Of(string cardId)
        {
            CardVersionHistory.Lists.TryGetValue(cardId, out var list);
            if (Preview == null || !Preview.Versions.TryGetValue(cardId, out var added)) return list;
            list = (list ?? new[] { new CardVersion(PatchVersion.Zero, null) }).Append(added).ToArray();
            Validate(cardId, list);
            return list;
        }

        internal static CardVersion At(string cardId, PatchVersion date) => Of(cardId)?.Last(v => v.From <= date);

        private static IEnumerable<string> Ids => Preview == null ? CardVersionHistory.Lists.Keys : CardVersionHistory.Lists.Keys.Union(Preview.Versions.Keys);

        internal static void Apply(Dictionary<string, Card> cards, PatchVersion date)
        {
            foreach (string id in Ids)
                if (cards.TryGetValue(id, out var card) && At(id, date).Apply is Action<Card> apply)
                    apply(card);
        }

        internal static void ApplyTo(Card card)
        {
            At(card.Id, Date)?.Apply?.Invoke(card);
        }

        internal static void Validate(string cardId, IReadOnlyList<CardVersion> list)
        {
            if (list.Count == 0 || list[0].From != PatchVersion.Zero)
                throw new InvalidOperationException("The version list of " + cardId + " must start with Original or Registered()");
            for (int i = 1; i < list.Count; i++)
            {
                if (list[i].From <= list[i - 1].From)
                    throw new InvalidOperationException($"The versions of {cardId} are out of order: {list[i].From} after {list[i - 1].From}");
                if (string.IsNullOrWhiteSpace(list[i].Source))
                    throw new InvalidOperationException($"Version {list[i].From} of {cardId} names no source");
            }
        }
    }

    internal static partial class CardVersionHistory
    {
        private static readonly Dictionary<string, IReadOnlyList<CardVersion>> lists = new Dictionary<string, IReadOnlyList<CardVersion>>(StringComparer.Ordinal);
        internal static IReadOnlyDictionary<string, IReadOnlyList<CardVersion>> Lists => lists;

        static CardVersionHistory()
        {
            Build();
            BuildCataclysm();
            BuildVioletHold();
        }

        private static void Add(string cardId, params CardVersion[] versions)
        {
            CardVersions.Validate(cardId, versions);
            if (lists.ContainsKey(cardId)) throw new InvalidOperationException("Two version lists for " + cardId);
            lists.Add(cardId, versions);
        }

        internal static Action<Card> Play(Func<Power> power) => card =>
        {
            card.Power = power();
            card.Implemented = true;
        };

        private static CardVersion Original(Func<Power> power) => Original(Play(power));
        private static CardVersion Original(Action<Card> apply) => new CardVersion(PatchVersion.Zero, null, apply);
        private static CardVersion From(string patch, string source, Func<Power> power) => new CardVersion(PatchVersion.Parse(patch), source, Play(power));
        private static CardVersion Registered() => new CardVersion(PatchVersion.Zero, null);
        private static CardVersion Registered(string patch, string source) => Registered(PatchVersion.Parse(patch), source);
        private static CardVersion Registered(PatchVersion patch, string source) => new CardVersion(patch, source);
    }
}
