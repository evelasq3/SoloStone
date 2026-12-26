using System;

// Selections apply to the opponent catalog for the current Casual pool. A chosen deck is a separate request.
internal sealed class OpponentDeckFilter
{
    internal string HeroClass { get; }
    internal DeckArchetype? Archetype { get; }
    internal bool Active => HeroClass != null || Archetype.HasValue;
    internal OpponentDeckFilter(string heroClass = null, DeckArchetype? archetype = null)
    {
        HeroClass = heroClass;
        Archetype = archetype;
    }

    // The picker's format while no deck is selected. A tray that is still loading its selection keeps the last known format,
    // so a chosen opponent and filter last until a deck of another format is selected.
    internal static bool FormatOf(bool selected, bool known, bool selectedValue, bool lastValue, bool fallback) =>
        selected ? selectedValue : known ? lastValue : fallback;

    internal bool Matches(NpcDeckEntry deck) => deck != null
        && (HeroClass == null || string.Equals(HeroClass, deck.Class, StringComparison.Ordinal))
        && (!Archetype.HasValue || Archetype.Value == deck.Tags?.Archetype);
}
