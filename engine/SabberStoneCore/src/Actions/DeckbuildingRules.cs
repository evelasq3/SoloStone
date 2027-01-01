using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Submitted selections become controller payloads before any game action.</summary>
    public static class DeckbuildingRules
    {
        public const string Beatrix = "JAIL_397", Underbelly = "JAIL_831";
        public const int EtcBandManagerDbfId = 90749, ZilliaxDbfId = 102983;
        public static string EtcBandManager => Cards.FromAssetId(EtcBandManagerDbfId).Id;
        public static string Zilliax => Cards.FromAssetId(ZilliaxDbfId).Id;
        public const GameTag SideboardTypeTag = (GameTag)3427;
        public const GameTag MaxSideboardCardsTag = (GameTag)2931;
        public const GameTag ExcludeFromSideboardTag = (GameTag)2936;
        public const GameTag ZilliaxCosmeticModuleTag = (GameTag)3376;
        public const GameTag ZilliaxFunctionalModuleTag = (GameTag)3377;
        public const GameTag ZilliaxLinkedCosmeticModuleTag = (GameTag)3450;
        private const GameTag StartOfGameKeywordTag = (GameTag)968;
        private const GameTag DeckRuleModDeckSizeTag = (GameTag)997;

        private static readonly Lazy<string[]> LazyZilliaxFunctionalModules = new Lazy<string[]>(() =>
            Cards.All.Where(c => c[ZilliaxFunctionalModuleTag] != 0)
                .OrderBy(c => c.AssetId).Select(c => c.Id).ToArray());

        private static readonly Lazy<string[]> LazyZilliaxCosmeticModules = new Lazy<string[]>(() =>
            Cards.All.Where(c => c[ZilliaxCosmeticModuleTag] != 0)
                .OrderBy(c => c.AssetId).Select(c => c.Id).ToArray());

        private static readonly Lazy<HashSet<string>> ZilliaxFunctionalSet = new Lazy<HashSet<string>>(() =>
            new HashSet<string>(LazyZilliaxFunctionalModules.Value, StringComparer.Ordinal));

        private static readonly Lazy<HashSet<string>> ZilliaxCosmeticSet = new Lazy<HashSet<string>>(() =>
            new HashSet<string>(LazyZilliaxCosmeticModules.Value, StringComparer.Ordinal));

        public static string[] ZilliaxFunctionalModules => LazyZilliaxFunctionalModules.Value;
        public static string[] ZilliaxCosmeticModules => LazyZilliaxCosmeticModules.Value;

        public static bool IsZilliaxFunctionalModule(string id) => id != null && ZilliaxFunctionalSet.Value.Contains(id);
        public static bool IsZilliaxCosmeticModule(string id) => id != null && ZilliaxCosmeticSet.Value.Contains(id);
        public static bool IsZilliaxModule(string id) => IsZilliaxFunctionalModule(id) || IsZilliaxCosmeticModule(id);
        public static bool IsZilliaxCard(string id) => id != null && (id == Zilliax || IsZilliaxCosmeticModule(id));
        public static bool IsVirtualSideboardCard(string owner, string cardId) => owner != null && owner == Zilliax && IsZilliaxModule(cardId);

        public static bool HasSideboard(string source) =>
            source == Beatrix || source == Underbelly || source == EtcBandManager || source == Zilliax;
        public static int SlotCount(string source) =>
            source == Beatrix ? 1 : source == Underbelly || source == EtcBandManager || source == Zilliax ? 3 : 0;

        public static bool IsBannedFromEtcBand(Card card)
        {
            if (card == null || !card.Collectible || !card.Implemented) return true;
            if (card.Type == CardType.HERO && (card.Set == CardSet.HERO_SKINS || card.Id.StartsWith("HERO_", StringComparison.Ordinal)))
                return true;
            if (card.Type != CardType.MINION && card.Type != CardType.SPELL && card.Type != CardType.WEAPON
                && card.Type != CardType.LOCATION && card.Type != CardType.HERO)
                return true;
            if (HasSideboard(card.Id) || card[MaxSideboardCardsTag] > 0 || card[SideboardTypeTag] > 0) return true;
            if (card[ExcludeFromSideboardTag] != 0) return true;
            if (card[StartOfGameKeywordTag] != 0 || StartOfGameRules.HasEffect(card)) return true;
            if (card[DeckRuleModDeckSizeTag] != 0) return true;
            if (card[GenerationBans.GalakrondHeroCard] != 0) return true;
            if (CardClassRules.IsTourist(card)) return true;
            if (FabledRules.IsFabled(card.Id) || FabledRules.IsCompanion(card.Id)) return true;
            return false;
        }

        public static bool Eligible(string source, Card card, FormatType format) =>
            Eligible(source, card, format, CardClass.INVALID, CardClass.INVALID, null);

        public static bool Eligible(string source, Card card, FormatType format, CardClass heroClass, CardClass touristClass = CardClass.INVALID) =>
            Eligible(source, card, format, heroClass, touristClass, null);

        internal static bool Eligible(string source, Card card, FormatType format, CardClass heroClass, CardClass touristClass, Loader.CampaignFormat pastFormat)
        {
            if (card == null || !card.Implemented) return false;
            var past = pastFormat ?? Loader.CampaignFormats.Past;
            if (source == Zilliax) return format == FormatType.FT_WILD && IsZilliaxModule(card.Id);
            if (source == EtcBandManager)
            {
                bool wildLegal = past != null
                    ? past.HasWild && past.IsCardLegal(card, FormatType.FT_WILD)
                    : Cards.IsFormatLegal(card, FormatType.FT_WILD);
                if (format != FormatType.FT_WILD || !wildLegal || IsBannedFromEtcBand(card))
                    return false;
                if (heroClass == CardClass.INVALID) return true;
                return CardClassRules.IsAllowedInDeck(card, heroClass, touristClass);
            }
            if (!card.Collectible || card.Type != CardType.MINION) return false;
            if (past != null)
            {
                if (!past.HasMode(format) || !past.IsCardLegal(card, format)) return false;
            }
            else
            {
                if (format != FormatType.FT_WILD && (format != FormatType.FT_STANDARD || !StandardSets.CollectibleIds.Contains(card.Id))) return false;
            }
            if (source == Beatrix) return card.Cost == 2 && CardClassRules.IsAllowedInDeck(card, CardClass.PALADIN);
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return source == Underbelly && (card.Races.Contains(Race.BEAST) || card.Races.Contains(Race.ALL))
                && card.Class != CardClass.HUNTER && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                && card.MultiClassGroup == 0 && (mask == 0 || (mask & (mask - 1)) == 0);
        }

        public static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete = true, bool drafted = false) =>
            Validate(main, sideboards, format, complete, drafted, CardClass.INVALID, CardClass.INVALID, null);

        public static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete, bool drafted, CardClass heroClass, CardClass touristClass = CardClass.INVALID) =>
            Validate(main, sideboards, format, complete, drafted, heroClass, touristClass, null);

        internal static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete, bool drafted, CardClass heroClass, CardClass touristClass, Loader.CampaignFormat pastFormat)
        {
            var ids = main.ToArray();
            if (format == FormatType.FT_CLASSIC)
            {
                if (ids.Length > 30 || (complete && ids.Length != 30))
                    throw new InvalidOperationException("Classic decks require 30 main-deck cards.");
                if (sideboards != null && sideboards.Count != 0)
                    throw new InvalidOperationException("Classic decks cannot have sideboards.");
                foreach (var copies in ids.GroupBy(id => id, StringComparer.Ordinal))
                {
                    if (copies.Key == null || !copies.Key.StartsWith("VAN_", StringComparison.Ordinal))
                        throw new InvalidOperationException("Invalid Classic card: " + copies.Key);
                    var card = Cards.FromId(copies.Key);
                    if (!Cards.IsFormatLegal(card, format) || (!drafted && copies.Count() > card.MaxAllowedInDeck))
                        throw new InvalidOperationException("Invalid Classic deck entry: " + copies.Key);
                }
                return;
            }
            if (ids.Any(FabledRules.IsPrebuiltDeckCard))
            {
                if (ids.Length != 1)
                    throw new InvalidOperationException("Prebuilt deck cards must be the only card in the deck.");
                if (sideboards != null && sideboards.Count != 0)
                    throw new InvalidOperationException("Prebuilt decks cannot have sideboards.");
                return;
            }
            if (ids.Any(IsZilliaxModule))
                throw new InvalidOperationException("Zilliax modules cannot appear in the main deck.");
            if (!drafted) ValidateTourists(ids, sideboards);
            if (touristClass == CardClass.INVALID && heroClass != CardClass.INVALID && format != FormatType.FT_CLASSIC)
            {
                var mainCards = ids.Select(id => id != null && Cards.TryFromId(id, out var card) ? card : null).ToArray();
                if (!mainCards.Any(c => c == null))
                {
                    if (!drafted)
                        touristClass = CardClassRules.ResolveTouristClass(mainCards, heroClass);
                    else
                    {
                        var tourist = mainCards.FirstOrDefault(CardClassRules.IsTourist);
                        if (tourist != null && CardClassRules.IsAllowedInDeck(tourist, heroClass))
                            touristClass = CardClassRules.TouristClass(tourist);
                    }
                }
            }
            foreach (var row in sideboards ?? new Dictionary<string, string[]>())
            {
                if (!HasSideboard(row.Key) || !ids.Contains(row.Key) || row.Value == null || row.Value.Length > SlotCount(row.Key)
                    || row.Value.Any(id => id == null || !Eligible(row.Key, Cards.FromId(id), format, heroClass, touristClass, pastFormat)))
                    throw new InvalidOperationException("Invalid deckbuilding sideboard.");
                if (row.Key == Zilliax)
                {
                    if (row.Value.Distinct(StringComparer.Ordinal).Count() != row.Value.Length)
                        throw new InvalidOperationException("Zilliax modules must be distinct.");
                    int functional = row.Value.Count(IsZilliaxFunctionalModule);
                    int cosmetic = row.Value.Count(IsZilliaxCosmeticModule);
                    if (functional > 2 || cosmetic > 1)
                        throw new InvalidOperationException("Zilliax requires at most two functional modules and one cosmetic module.");
                    continue;
                }
                if (row.Key == EtcBandManager)
                {
                    if (row.Value.Select(id => Cards.FromId(id).Identity).Distinct().Count() != row.Value.Length)
                        throw new InvalidOperationException("E.T.C.'s band cannot contain duplicate cards.");
                    if (heroClass != CardClass.INVALID
                        && !RuneRules.IsLegalForClass(RuneRules.FromCards(ids.Concat(row.Value).Select(Cards.FromId)), heroClass, touristClass))
                        throw new InvalidOperationException("Death Knight deck and E.T.C. band exceed the three-rune limit.");
                    continue;
                }
                var past = pastFormat ?? Loader.CampaignFormats.Past;
                if (past != null)
                {
                    if (row.Value.GroupBy(id => Cards.FromId(id).Identity).Any(g => g.Count() > (Cards.FromAssetId(g.Key).Rarity == Rarity.LEGENDARY ? 1 : 2)))
                        throw new InvalidOperationException("Sideboard exceeds copy limit.");
                    if (row.Key == Beatrix)
                    {
                        var mainIdentities = new HashSet<int>(ids.Select(id => Cards.FromId(id).Identity));
                        if (row.Value.Any(id => mainIdentities.Contains(Cards.FromId(id).Identity)))
                            throw new InvalidOperationException("Beatrix selection cannot also appear in the main deck.");
                    }
                }
                else
                {
                    if (row.Value.GroupBy(id => id).Any(g => g.Count() > (Cards.FromId(g.Key).Rarity == Rarity.LEGENDARY ? 1 : 2)))
                        throw new InvalidOperationException("Sideboard exceeds copy limit.");
                    if (row.Key == Beatrix && row.Value.Any(ids.Contains))
                        throw new InvalidOperationException("Beatrix selection cannot also appear in the main deck.");
                }
            }
            if (complete)
                foreach (string source in ids.Where(HasSideboard).Distinct())
                {
                    if (sideboards == null || !sideboards.TryGetValue(source, out var slots) || slots == null)
                        throw new InvalidOperationException("Missing sideboard selections for " + source);
                    if (source == Zilliax)
                    {
                        int functional = slots.Count(IsZilliaxFunctionalModule);
                        int cosmetic = slots.Count(IsZilliaxCosmeticModule);
                        if (functional != 2 || cosmetic > 1 || slots.Length != functional + cosmetic)
                            throw new InvalidOperationException("Zilliax requires two distinct functional modules and at most one cosmetic module.");
                    }
                    else if (slots.Length != SlotCount(source))
                        throw new InvalidOperationException("Missing sideboard selections for " + source);
                }
        }
        public static void Validate(IEnumerable<string> main, CardClass heroClass,
            IReadOnlyDictionary<string, string[]> sideboards, FormatType format, bool complete = true, bool drafted = false) =>
            Validate(main, heroClass, sideboards, format, complete, drafted, null);

        internal static void Validate(IEnumerable<string> main, CardClass heroClass,
            IReadOnlyDictionary<string, string[]> sideboards, FormatType format, bool complete, bool drafted, Loader.CampaignFormat pastFormat)
        {
            var ids = main.ToArray();
            Validate(ids, sideboards, format, complete, drafted, heroClass, CardClass.INVALID, pastFormat);
            if (format != FormatType.FT_CLASSIC && ids.Any(FabledRules.IsPrebuiltDeckCard)) return;
            var cards = ids.Select(id => id != null && Cards.TryFromId(id, out var card) ? card : null).ToArray();
            if (cards.Any(card => card == null))
                throw new InvalidOperationException("Unknown deck card.");
            CardClass touristClass = format == FormatType.FT_CLASSIC
                ? CardClass.INVALID
                : CardClassRules.ResolveTouristClass(cards, heroClass);
            if (cards.Any(card => !CardClassRules.IsAllowedInDeck(card, heroClass, touristClass)))
                throw new InvalidOperationException("Card does not belong to the selected class.");
            if (format != FormatType.FT_CLASSIC && !RuneRules.IsLegalForClass(RuneRules.FromCards(cards), heroClass, touristClass))
                throw new InvalidOperationException("Death Knight decks may require at most three runes.");
        }

        private static void ValidateTourists(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards)
        {
            int tourists = 0;
            foreach (string id in main.Concat((sideboards ?? new Dictionary<string, string[]>()).SelectMany(row => row.Value ?? Array.Empty<string>())))
            {
                if (id != null && Cards.TryFromId(id, out var card) && CardClassRules.IsTourist(card))
                {
                    tourists++;
                    if (tourists > 1)
                        throw new InvalidOperationException("A deck may contain at most one Tourist card.");
                }
            }
        }

        internal static Card ResolveZilliax(IEnumerable<Card> deck, IReadOnlyDictionary<string, string[]> sideboards, FormatType format)
        {
            if (format != FormatType.FT_WILD || deck == null || sideboards == null) return null;
            if (!deck.Any(c => c != null && c.Id == Zilliax)) return null;
            if (!sideboards.TryGetValue(Zilliax, out var slots) || slots == null) return null;
            var functional = slots.Where(IsZilliaxFunctionalModule).Distinct(StringComparer.Ordinal).ToArray();
            if (functional.Length != 2) return null;
            string cosmeticId = slots.FirstOrDefault(IsZilliaxCosmeticModule);
            return GeneratedDefinitionRules.Zilliax(Cards.FromId(functional[0]), Cards.FromId(functional[1]),
                cosmeticId != null ? Cards.FromId(cosmeticId) : null);
        }

        internal static void Bind(Controller owner, IReadOnlyDictionary<string, string[]> sideboards, FormatType format, bool drafted, bool enforceConstructedClasses = true)
        {
            var mainIds = owner.DeckCards.Select(c => GeneratedDefinitionRules.IsZilliaxComposed(c) ? Zilliax : c.Id).ToArray();
            if (format == FormatType.FT_CLASSIC)
            {
                Validate(mainIds, sideboards, format, drafted: drafted);
                if (!Cards.HeroClasses.Contains(owner.BaseClass) ||
                    owner.DeckCards.Any(card => !CardClassRules.IsAllowedInDeck(card, owner.BaseClass)))
                    throw new InvalidOperationException("Invalid class for Classic deck.");
            }
            else if (enforceConstructedClasses && !drafted && Cards.HeroClasses.Contains(owner.BaseClass))
            {
                Validate(mainIds, owner.BaseClass, sideboards, format, complete: true, drafted: false);
            }
            else
            {
                Validate(mainIds, sideboards, format, complete: true, drafted: drafted, heroClass: owner.BaseClass);
            }
            if (sideboards == null) return;
            foreach (var row in sideboards.OrderBy(row => row.Key, StringComparer.Ordinal))
            {
                if (row.Key == Zilliax) continue; // Zilliax modules are already baked into its composed deck entity.
                foreach (string id in row.Value)
                    PayloadRules.StoreCard(owner, Cards.FromId(row.Key).AssetId, Cards.FromId(id), 0);
            }
        }
        public static IPlayable[] Remaining(Controller owner, string source) => PayloadRules.Entries(owner, Cards.FromId(source).AssetId);
        internal static void Prepare(Game game)
        {
            foreach (var owner in new[] { game.Player1, game.Player2 })
            {
                var selected = Remaining(owner, Beatrix).SingleOrDefault();
                if (selected == null || selected[PayloadRules.Value] != 0) continue;
                selected[PayloadRules.Value] = 1;
                var creator = owner.DeckZone.First(p => p.Card.Id == Beatrix);
                for (int i = 0; i < 10; i++)
                    Entity.FromCard(owner, selected.Card, new EntityData {
                        [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id
                    }, owner.DeckZone);
            }
        }
        public static void Receive(Controller owner, IPlayable offer) =>
            ReceiveFromSideboard(owner, Underbelly, offer, 3);

        public static void ReceiveFromSideboard(Controller owner, string source, IPlayable offer, int costReduction = 0)
        {
            if (offer == null) return;
            var slot = Remaining(owner, source).FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (slot == null) return;
            PayloadRules.Remove(slot);
            // A fresh result retains any additive discount through normal hand-entry and overflow policy.
            var result = Entity.FromCard(owner, offer.Card, new EntityData { [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = offer[GameTag.CREATOR], [GameTag.DISPLAYED_CREATOR] = offer[GameTag.DISPLAYED_CREATOR] });
            if (costReduction > 0) SabberStoneCore.Enchants.Effects.ReduceCost(costReduction).ApplyTo(result);
            result[GameTag.ZONE] = (int)Zone.HAND;
            if (!DrawReplacementRules.RetainOverdraw(owner, result)) Generic.AddHandPhase(owner, result);
        }
    }
}
