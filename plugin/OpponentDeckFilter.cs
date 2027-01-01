using System;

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

    internal static bool FormatOf(bool selected, bool known, bool selectedValue, bool lastValue, bool fallback) =>
        selected ? selectedValue : known ? lastValue : fallback;

    internal bool Matches(NpcDeckEntry deck) => deck != null
        && (HeroClass == null || string.Equals(HeroClass, deck.Class, StringComparison.Ordinal))
        && (!Archetype.HasValue || Archetype.Value == deck.Tags?.Archetype);
}
