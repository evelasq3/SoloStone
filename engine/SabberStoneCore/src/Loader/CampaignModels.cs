using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    public sealed class SetTableRow
    {
        public string Card { get; }
        public string Set { get; }
        public PatchVersion From { get; }
        public PatchVersion? Until { get; }

        public SetTableRow(string card, string set, PatchVersion from, PatchVersion? until)
        {
            Card = card;
            Set = set;
            From = from;
            Until = until;
        }

        public bool Contains(PatchVersion patch) =>
            From <= patch && (!Until.HasValue || patch < Until.Value);
    }

    public sealed class CampaignOffer
    {
        public int Level { get; }
        public string To { get; }

        public CampaignOffer(int level, string to)
        {
            Level = level;
            To = to;
        }
    }

    public sealed class CampaignEra
    {
        public string Id { get; }
        public string Label { get; }
        public IReadOnlyList<string> Formats { get; }
        public string Start { get; }
        public string Track { get; }
        public IReadOnlyList<CampaignOffer> Offers { get; }

        public CampaignEra(string id, string label, IReadOnlyList<string> formats, string start, string track, IReadOnlyList<CampaignOffer> offers)
        {
            Id = id;
            Label = label;
            Formats = formats;
            Start = start;
            Track = track;
            Offers = offers;
        }
    }

    public sealed class CampaignDeckCard
    {
        public string Id { get; }
        public int Count { get; }

        public CampaignDeckCard(string id, int count)
        {
            Id = id;
            Count = count;
        }
    }

    public sealed class CampaignSideboard
    {
        public string Owner { get; }
        public IReadOnlyList<CampaignDeckCard> Cards { get; }

        public CampaignSideboard(string owner, IReadOnlyList<CampaignDeckCard> cards)
        {
            Owner = owner;
            Cards = cards;
        }
    }

    public sealed class CampaignDeckTags
    {
        public string Archetype { get; }
        public int PowerTier { get; }
        public int PilotDifficulty { get; }
        public int Annoyance { get; }
        public int Fun { get; }
        public string LowestBand { get; }
        public string HighestBand { get; }

        public CampaignDeckTags(string archetype = "midrange", int powerTier = 3, int pilotDifficulty = 3, int annoyance = 0, int fun = 3,
            string lowestBand = "bronze", string highestBand = "legend")
        {
            Archetype = archetype;
            PowerTier = powerTier;
            PilotDifficulty = pilotDifficulty;
            Annoyance = annoyance;
            Fun = fun;
            LowestBand = lowestBand;
            HighestBand = highestBand;
        }
    }

    public sealed class CampaignOpponentDeck
    {
        public string Id { get; }
        public string Name { get; }
        public string ClassName { get; }
        public CardClass Class { get; }
        public FormatType Mode { get; }
        public IReadOnlyList<PatchVersion> Patches { get; }
        public IReadOnlyList<CampaignDeckCard> Cards { get; }
        public IReadOnlyList<CampaignSideboard> Sideboards { get; }
        public bool CasualOnly { get; }
        public CampaignDeckTags Tags { get; }

        public CampaignOpponentDeck(string id, string name, string className, CardClass cardClass, FormatType mode,
            IReadOnlyList<PatchVersion> patches, IReadOnlyList<CampaignDeckCard> cards, IReadOnlyList<CampaignSideboard> sideboards,
            bool casualOnly, CampaignDeckTags tags)
        {
            CasualOnly = casualOnly;
            Tags = tags;
            Id = id;
            Name = name;
            ClassName = className;
            Class = cardClass;
            Mode = mode;
            Patches = patches;
            Cards = cards;
            Sideboards = sideboards;
        }

        public bool MatchesPatch(PatchVersion setsAsOf) =>
            Patches.Count == 0 || Patches.Contains(setsAsOf);

        public IEnumerable<string> MainCardIds()
        {
            foreach (var c in Cards)
                for (int i = 0; i < c.Count; i++) yield return c.Id;
        }

        public IReadOnlyDictionary<string, string[]> SideboardMap() =>
            BuildSideboardMap(Sideboards);

        internal static IReadOnlyDictionary<string, string[]> BuildSideboardMap(IReadOnlyList<CampaignSideboard> sideboards)
        {
            if (sideboards == null || sideboards.Count == 0) return new Dictionary<string, string[]>(StringComparer.Ordinal);
            var map = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var sb in sideboards)
            {
                var ids = new List<string>();
                foreach (var c in sb.Cards)
                    for (int i = 0; i < c.Count; i++) ids.Add(c.Id);
                map[sb.Owner] = ids.ToArray();
            }
            return map;
        }
    }

    public sealed class CampaignStarterDeck
    {
        public string Id { get; }
        public string Name { get; }
        public string ClassName { get; }
        public CardClass Class { get; }
        public string Style { get; }
        public string Strategy { get; }
        public IReadOnlyList<CampaignDeckCard> Cards { get; }
        public IReadOnlyList<CampaignSideboard> Sideboards { get; }

        public CampaignStarterDeck(string id, string name, string className, CardClass cardClass, string style, string strategy,
            IReadOnlyList<CampaignDeckCard> cards, IReadOnlyList<CampaignSideboard> sideboards)
        {
            Style = style;
            Strategy = strategy;
            Id = id;
            Name = name;
            ClassName = className;
            Class = cardClass;
            Cards = cards;
            Sideboards = sideboards;
        }

        public IEnumerable<string> MainCardIds()
        {
            foreach (var c in Cards)
                for (int i = 0; i < c.Count; i++) yield return c.Id;
        }

        public IReadOnlyDictionary<string, string[]> SideboardMap() =>
            CampaignOpponentDeck.BuildSideboardMap(Sideboards);
    }

    public sealed class CampaignFormat
    {
        private readonly Dictionary<string, string> _setByCard;
        private readonly Dictionary<string, PatchVersion> _earliestFrom;
        private readonly HashSet<string> _standardLegalIds;
        private readonly HashSet<string> _wildLegalIds;
        private readonly HashSet<string> _standardNoBanIds;
        private readonly HashSet<string> _wildNoBanIds;
        private readonly HashSet<int> _standardLegalIdentities;
        private readonly HashSet<int> _wildLegalIdentities;
        private readonly HashSet<int> _standardNoBanIdentities;
        private readonly HashSet<int> _wildNoBanIdentities;
        private readonly HashSet<CardClass> _classSet;
        private readonly HashSet<string> _modeSet;
        private IReadOnlyList<CampaignOpponentDeck> _standardOpponents = Array.Empty<CampaignOpponentDeck>();
        private IReadOnlyList<CampaignOpponentDeck> _wildOpponents = Array.Empty<CampaignOpponentDeck>();
        private IReadOnlyList<CampaignStarterDeck> _starters = Array.Empty<CampaignStarterDeck>();

        public string Id { get; }
        public string Label { get; }
        public string Date { get; }
        public bool IsLatest { get; }
        public PatchVersion? CardsAsOf { get; }
        public PatchVersion SetsAsOf { get; }

        public bool HasWild => _modeSet.Contains("wild");

        public IReadOnlyDictionary<string, PrintedCard> PrintedCards(ISet<string> ids) => CardFacts.PrintedAt(this, ids);

        public IReadOnlyList<string> Classes { get; }
        public IReadOnlyList<CardClass> ClassEnums { get; }
        public IReadOnlyList<string> StandardSets { get; }
        public string NewestSet { get; }
        public IReadOnlyList<string> Packs { get; }
        public IReadOnlyList<string> TrialSets { get; }
        public string StarterDecks { get; }
        public IReadOnlyList<string> Opponents { get; }

        public IReadOnlyCollection<string> StandardLegalIds => _standardLegalIds;
        public IReadOnlyCollection<string> WildLegalIds => _wildLegalIds;
        public IReadOnlyCollection<string> StandardLegalNoBanIds => _standardNoBanIds;
        public IReadOnlyCollection<string> WildLegalNoBanIds => _wildNoBanIds;
        internal IReadOnlyCollection<int> StandardNoBanIdentities => _standardNoBanIdentities;
        internal IReadOnlyCollection<int> WildNoBanIdentities => _wildNoBanIdentities;
        public IReadOnlyList<CampaignStarterDeck> Starters => _starters;

        internal CampaignFormat(
            string id, string label, string date, bool isLatest, PatchVersion? cardsAsOf, PatchVersion setsAsOf,
            IReadOnlyList<string> modes, IReadOnlyList<string> classes, IReadOnlyList<CardClass> classEnums,
            IReadOnlyList<string> standardSets, string newestSet,
            IReadOnlyList<string> packs, IReadOnlyList<string> trialSets,
            string starterDecks, IReadOnlyList<string> opponents,
            Dictionary<string, string> setByCard, Dictionary<string, PatchVersion> earliestFrom,
            HashSet<string> standardLegalIds, HashSet<string> wildLegalIds,
            HashSet<string> standardNoBanIds, HashSet<string> wildNoBanIds,
            HashSet<int> standardLegalIdentities, HashSet<int> wildLegalIdentities,
            HashSet<int> standardNoBanIdentities, HashSet<int> wildNoBanIdentities)
        {
            Id = id;
            Label = label;
            Date = date;
            IsLatest = isLatest;
            CardsAsOf = cardsAsOf;
            SetsAsOf = setsAsOf;
            _modeSet = new HashSet<string>(modes, StringComparer.Ordinal);
            Classes = classes;
            ClassEnums = classEnums;
            _classSet = new HashSet<CardClass>(classEnums);
            StandardSets = standardSets;
            NewestSet = newestSet;
            Packs = packs;
            TrialSets = trialSets;
            StarterDecks = starterDecks;
            Opponents = opponents;
            _setByCard = setByCard;
            _earliestFrom = earliestFrom;
            _standardLegalIds = standardLegalIds;
            _wildLegalIds = wildLegalIds;
            _standardNoBanIds = standardNoBanIds;
            _wildNoBanIds = wildNoBanIds;
            _standardLegalIdentities = standardLegalIdentities;
            _wildLegalIdentities = wildLegalIdentities;
            _standardNoBanIdentities = standardNoBanIdentities;
            _wildNoBanIdentities = wildNoBanIdentities;
        }

        internal void SetDecks(IReadOnlyList<CampaignOpponentDeck> standardOpponents,
            IReadOnlyList<CampaignOpponentDeck> wildOpponents,
            IReadOnlyList<CampaignStarterDeck> starters)
        {
            _standardOpponents = standardOpponents;
            _wildOpponents = wildOpponents;
            _starters = starters;
        }

        public bool HasMode(FormatType mode) =>
            mode == FormatType.FT_STANDARD || (mode == FormatType.FT_WILD && HasWild);

        public bool HasClass(CardClass cardClass) => _classSet.Contains(cardClass);

        public string SetOf(string cardId) =>
            cardId != null && _setByCard.TryGetValue(cardId, out string set) ? set : null;

        public PatchVersion EarliestFrom(string cardId) =>
            cardId != null && _earliestFrom.TryGetValue(cardId, out PatchVersion from)
                ? from
                : new PatchVersion(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue);

        public bool IsPrintingLegal(string cardId, FormatType mode)
        {
            if (cardId == null) return false;
            if (mode == FormatType.FT_STANDARD) return _standardLegalIds.Contains(cardId);
            if (mode == FormatType.FT_WILD) return HasWild && _wildLegalIds.Contains(cardId);
            return false;
        }

        // Some printings have a trailing space in the installed English name (REV_990).
        internal static int DeckIdentity(Card card)
        {
            int related = card[Identity.CardIdentity.RelatedOriginal];
            if (related != 0 && card.Identity == card.AssetId && card.Collectible &&
                Cards.FromAssetId(related) is Card original && original.Collectible &&
                card.Name?.Trim() == original.Name?.Trim())
                return original.Identity;
            return card.Identity;
        }

        public bool IsCardLegal(Card card, FormatType mode)
        {
            if (card == null) return false;
            if (mode == FormatType.FT_STANDARD) return _standardLegalIdentities.Contains(DeckIdentity(card));
            if (mode == FormatType.FT_WILD) return HasWild && _wildLegalIdentities.Contains(DeckIdentity(card));
            return false;
        }

        public IReadOnlyList<CampaignOpponentDeck> OpponentsFor(FormatType mode)
        {
            if (mode == FormatType.FT_STANDARD) return _standardOpponents;
            if (mode == FormatType.FT_WILD) return _wildOpponents;
            return Array.Empty<CampaignOpponentDeck>();
        }
    }

    public sealed class Campaign
    {
        public string Id { get; }
        public string Label { get; }
        public string NewSaveStart { get; }
        public IReadOnlyList<CampaignFormat> Formats { get; }
        public IReadOnlyList<CampaignEra> Eras { get; }
        public IReadOnlyDictionary<string, CampaignFormat> FormatById { get; }

        public Campaign(string id, string label, string newSaveStart, IReadOnlyList<CampaignFormat> formats, IReadOnlyList<CampaignEra> eras)
        {
            Id = id;
            Label = label;
            NewSaveStart = newSaveStart;
            Formats = formats;
            Eras = eras;
            FormatById = formats.ToDictionary(f => f.Id, StringComparer.Ordinal);
        }
    }
}
