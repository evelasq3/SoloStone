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

    internal bool Matches(NpcDeckEntry deck) => deck != null
        && (HeroClass == null || string.Equals(HeroClass, deck.Class, StringComparison.Ordinal))
        && (!Archetype.HasValue || Archetype.Value == deck.Tags?.Archetype);
}
