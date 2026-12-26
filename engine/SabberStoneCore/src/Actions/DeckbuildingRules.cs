using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Formats;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Submitted selections become controller payloads before any game action.</summary>
    public static class DeckbuildingRules
    {
        public const string Beatrix = "JAIL_397", Underbelly = "JAIL_831";
        public static bool HasSideboard(string source) => source == Beatrix || source == Underbelly;
        public static int SlotCount(string source) => source == Beatrix ? 1 : source == Underbelly ? 3 : 0;
        public static bool Eligible(string source, Card card, FormatType format)
            => Eligible(source, card, format, null);

        private static bool Eligible(string source, Card card, FormatType format, ResolvedEraStage stage)
        {
            if (card == null || !card.Collectible || !card.Implemented || card.Type != CardType.MINION) return false;
            if (stage != null ? !stage.IsDeckLegal(card.Id) :
                format != FormatType.FT_WILD && (format != FormatType.FT_STANDARD || !StandardSets.CollectibleIds.Contains(card.Id))) return false;
            if (source == Beatrix) return card.Cost == 2 && CardClassRules.IsAllowedInDeck(card, CardClass.PALADIN);
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return source == Underbelly && (card.Races.Contains(Race.BEAST) || card.Races.Contains(Race.ALL))
                && card.Class != CardClass.HUNTER && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                && card.MultiClassGroup == 0 && (mask == 0 || (mask & (mask - 1)) == 0);
        }
        public static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete = true, bool drafted = false)
            => Validate(main, sideboards, format, complete, drafted, null);

        private static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete, bool drafted, ResolvedEraStage stage)
        {
            Card Definition(string id) => stage != null ? stage.Definition(id) : Cards.FromId(id);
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
            foreach (var row in sideboards ?? new Dictionary<string, string[]>())
            {
                if (!HasSideboard(row.Key) || !ids.Contains(row.Key) || row.Value == null || row.Value.Length > SlotCount(row.Key)
                    || row.Value.Any(id => id == null || !Eligible(row.Key, Definition(id), format, stage)))
                    throw new InvalidOperationException("Invalid deckbuilding sideboard.");
                if (row.Value.Select(Definition).GroupBy(card => stage == null ? card.AssetId : card.Identity)
                    .Any(copies => copies.Count() > (copies.First().Rarity == Rarity.LEGENDARY ? 1 : 2)))
                    throw new InvalidOperationException("Sideboard exceeds copy limit.");
                if (row.Key == Beatrix && row.Value.Any(ids.Contains))
                    throw new InvalidOperationException("Beatrix selection cannot also appear in the main deck.");
            }
            if (complete)
                foreach (string source in ids.Where(HasSideboard).Distinct())
                    if (sideboards == null || !sideboards.TryGetValue(source, out var slots) || slots.Length != SlotCount(source))
                        throw new InvalidOperationException("Missing sideboard selections for " + source);
        }
        internal static void Bind(Controller owner, IReadOnlyDictionary<string, string[]> sideboards, FormatType format, bool drafted)
        {
            Validate(owner.DeckCards.Select(c => c.Id), sideboards, format, complete: true, drafted, owner.Game.EraStage);
            if (format == FormatType.FT_CLASSIC &&
                (!Cards.HeroClasses.Contains(owner.BaseClass) ||
                 owner.DeckCards.Any(card => !CardClassRules.IsAllowedInDeck(card, owner.BaseClass))))
                throw new InvalidOperationException("Invalid class for Classic deck.");
            if (sideboards == null) return;
            foreach (var row in sideboards.OrderBy(row => row.Key, StringComparer.Ordinal))
                foreach (string id in row.Value)
                    PayloadRules.StoreCard(owner, owner.Game.MatchCardById(row.Key).AssetId, owner.Game.MatchCardById(id), 0);
        }
        public static IPlayable[] Remaining(Controller owner, string source)
        {
            if (!owner.Game.HasCustomEraStage) return PayloadRules.Entries(owner, Cards.FromId(source).AssetId);
            var card = owner.Game.TryMatchCardById(source);
            return card == null ? Array.Empty<IPlayable>() : PayloadRules.Entries(owner, card.AssetId);
        }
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
        public static void Receive(Controller owner, IPlayable offer)
        {
            if (offer == null) return;
            var slot = Remaining(owner, Underbelly).FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (slot == null) return;
            PayloadRules.Remove(slot);
            // A fresh result retains its additive discount through normal hand-entry and overflow policy.
            var result = Entity.FromCard(owner, offer.Card, new EntityData { [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = offer[GameTag.CREATOR], [GameTag.DISPLAYED_CREATOR] = offer[GameTag.DISPLAYED_CREATOR] });
            SabberStoneCore.Enchants.Effects.ReduceCost(3).ApplyTo(result);
            result[GameTag.ZONE] = (int)Zone.HAND;
            if (!DrawReplacementRules.RetainOverdraw(owner, result)) Generic.AddHandPhase(owner, result);
        }
    }
}
