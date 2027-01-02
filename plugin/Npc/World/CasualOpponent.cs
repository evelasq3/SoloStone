using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed class CasualOpponentPreference
{
    public string DeckKey { get; }
    public Func<NpcDeckEntry, bool> Filter { get; }

    public CasualOpponentPreference(string deckKey = null, Func<NpcDeckEntry, bool> filter = null)
    {
        DeckKey = string.IsNullOrWhiteSpace(deckKey) ? null : deckKey;
        Filter = filter;
    }
}

public static class CasualOpponent
{
    public const string ChosenReason = "chosen-casual", FilteredReason = "filtered-casual";

    public static NpcDeckEntry Entry(string key, LocalDeck deck)
    {
        if (deck == null) throw new ArgumentNullException(nameof(deck));
        if (deck.Drafted) throw new InvalidOperationException("Choose a constructed opponent deck.");
        var built = deck.Build();
        var cards = Count(deck.CardIds);
        var boards = deck.Sideboards.OrderBy(row => row.Key, StringComparer.Ordinal)
            .Select(row => new NpcDeckSideboard(row.Key, Count(row.Value))).ToArray();
        string signature = deck.Hero + "|" + Text(cards) + "|" + string.Join("|", boards.Select(b => b.Owner + ":" + Text(b.Cards)));
        uint hash = 2166136261;
        foreach (char c in signature) hash = unchecked((hash ^ c) * 16777619);
        string token = new string(key.Where(char.IsLetterOrDigit).Take(26).ToArray()).ToLowerInvariant();
        string prefix = deck.IsClassic ? "npc-classic-own-" : deck.IsWild ? "npc-wild-own-" : "npc-own-";
        string id = prefix + token + "-" + hash.ToString("x8", CultureInfo.InvariantCulture);
        double cost = built.Average(card => card.Cost);
        var archetype = cost < 2.7 ? DeckArchetype.Aggro : cost < 3.5 ? DeckArchetype.Midrange : DeckArchetype.Control;
        return new NpcDeckEntry(id, 1, deck.Name, LocalDecks.HeroClass(deck.Hero).ToString(), deck.Hero,
            "player-choice", "casual", null, new NpcDeckTags(archetype, 3, 2, 0, 3, LadderBand.Bronze, LadderBand.Legend),
            null, cards, boards);
    }

    private static NpcDeckCard[] Count(IEnumerable<string> ids) => ids.GroupBy(id => id, StringComparer.Ordinal)
        .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => new NpcDeckCard(group.Key, group.Count())).ToArray();

    private static string Text(IEnumerable<NpcDeckCard> cards) =>
        string.Join(",", cards.Select(card => card.Id + "x" + card.Count.ToString(CultureInfo.InvariantCulture)));

    public static bool FitsFormat(NpcDeckEntry deck, bool classic, bool wild)
    {
        if (deck.IsClassic != classic || (deck.IsWild && !wild)) return false;
        var ids = deck.ExpandedCardIds().Concat(deck.Sideboards.SelectMany(board => board.Cards.Select(card => card.Id)));
        return ids.All(classic ? (Func<string, bool>)LocalDecks.IsLegalClassicCard
            : wild ? (Func<string, bool>)LocalDecks.IsLegalWildCard : LocalCardCatalog.IsStandardId);
    }

    internal static IEnumerable<NpcDeckEntry> FilterChoices(NpcDeckLibrary library, Func<NpcDeckEntry, bool> filter,
        bool classic, bool wild) => library.Decks.Where(deck => (deck.Admitted || deck.Admission == "casual")
            && filter(deck) && FitsFormat(deck, classic, wild));

    public static NpcDeckEntry PreferredDeck(NpcDeckEntry chosen, NpcDeckLibrary library, Func<NpcDeckEntry, bool> filter,
        CasualRequest request, bool classic, bool wild, int seed)
    {
        if (chosen != null || filter == null) return chosen;
        var choices = FilterChoices(library, filter, classic, wild).OrderBy(deck => deck.Id, StringComparer.Ordinal).ToArray();
        if (choices.Length == 0) return null;
        var recent = new HashSet<string>(request.History.Select(match => match.DeckId), StringComparer.Ordinal);
        var fresh = choices.Where(deck => !recent.Contains(deck.Id)).ToArray();
        if (fresh.Length != 0) choices = fresh;
        return choices[new MatchRng(seed, 19).Pick(Enumerable.Repeat(1.0, choices.Length).ToArray())];
    }

    public static NpcEncounter Shape(NpcEncounter encounter, NpcDeckEntry deck, string reason)
    {
        var profile = CasualProfiles.Build(encounter.Npc, deck, encounter.Personality, encounter.Skill)
            .WithUnfairFullInfo(encounter.Profile.UnfairFullInfo);
        return new NpcEncounter(encounter.Npc, deck, encounter.Skill, encounter.Personality, profile, encounter.Rating,
            encounter.MatchSeed, reason, encounter.Difficulty, encounter.DifficultyPosition);
    }
}

internal sealed class OpponentDeckSlot
{
    internal string Key { get; private set; }
    internal string Name { get; private set; }
    internal void Set(string key, string name)
    {
        Key = key;
        Name = name;
    }
    internal void Clear() => Set(null, null);

    internal static LocalDeck RequirePlayable(LocalDeck deck, bool classic, bool wild)
    {
        if (deck == null || deck.Drafted || deck.IsClassic != classic || deck.IsWild != wild)
            throw new InvalidOperationException("Your opponent’s deck is for another format. Choose a deck in the current format.");
        deck.Build();
        return deck;
    }

    internal bool Restore(string key, Func<string, LocalDeck> resolve)
    {
        Clear();
        if (string.IsNullOrEmpty(key)) return true;
        LocalDeck deck;
        try { deck = resolve(key); }
        catch (InvalidOperationException) { return false; }
        catch (ArgumentException) { return false; }
        if (deck == null) return false;
        Set(key, deck.Name);
        return true;
    }
}
