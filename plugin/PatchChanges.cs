using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;

internal static class PatchChanges
{
    private const int MostShown = 60;

    internal sealed class Part
    {
        internal int Tag;
        internal bool? Buff;
    }

    internal sealed class Card
    {
        internal string Id;
        internal IReadOnlyList<Part> Parts;
    }

    private static IEnumerable<string> Legal(CampaignFormat format) =>
        format.HasWild ? format.StandardLegalIds.Union(format.WildLegalIds) : format.StandardLegalIds;

    internal static IReadOnlyList<Card> Between(CampaignFormat from, CampaignFormat to, IReadOnlyDictionary<string, int> played)
    {
        var legal = new HashSet<string>(Legal(from).Intersect(Legal(to)));
        var before = from.PrintedCards(legal);
        var cards = new List<Card>();
        foreach (var row in to.PrintedCards(legal))
        {
            if (!before.TryGetValue(row.Key, out var old)) continue;
            var now = row.Value;
            var parts = new List<Part>();
            void Compare(GameTag tag, int first, int last, bool higherIsBetter)
            {
                if (old.Type == now.Type && first != last) parts.Add(new Part { Tag = (int)tag, Buff = last > first == higherIsBetter });
            }
            Compare(GameTag.COST, old.Cost, now.Cost, false);
            Compare(GameTag.ATK, old.Attack, now.Attack, true);
            Compare(GameTag.HEALTH, old.Health, now.Health, true);
            Compare(GameTag.ARMOR, old.Armor, now.Armor, true);
            Compare(GameTag.COST_BLOOD, old.BloodRunes, now.BloodRunes, false);
            Compare(GameTag.COST_FROST, old.FrostRunes, now.FrostRunes, false);
            Compare(GameTag.COST_UNHOLY, old.UnholyRunes, now.UnholyRunes, false);
            if (!SameWording(old, now)) parts.Add(new Part { Tag = (int)GameTag.CARDTEXT });
            if (parts.Count > 0) cards.Add(new Card { Id = row.Key, Parts = parts });
        }
        return cards.OrderByDescending(card => played.TryGetValue(card.Id, out int count) ? count : 0).ThenBy(card => card.Id, StringComparer.Ordinal).ToArray();
    }

    // The patches' texts come from different exports: layout marks differ, a number or a plural can be printed or left open
    // (@, {0}, |4), and some have only the first of a card's texts (First@Second).
    private static bool SameWording(PrintedCard first, PrintedCard second)
    {
        string one = Plain(first.Text), other = Plain(second.Text);
        return one == other && (!Regex.IsMatch(one, @"@|\{\d}") || first.TextNumbers.SequenceEqual(second.TextNumbers))
            || one != other && (Covers(one, first.TextNumbers, other) || Covers(other, second.TextNumbers, one));
    }

    private static string Plain(string text) =>
        Regex.Replace(Regex.Replace(text, "~GAMEPLAY_ASPROXY.*", ""), @"<i>\(@\)</i>|<[^>]*>|\[x\]|[\s_&$#\\]", "");

    private static bool Covers(string open, IReadOnlyList<int> numbers, string text) => open.StartsWith(text + "@", StringComparison.Ordinal)
        || Regex.IsMatch(text, "^" + Regex.Replace(Regex.Escape(open), @"@|\\\{(\d)}|\\\|4\\\((.*?),(.*?)\\?\)",
            part => "(" + part.Value + "|" + (part.Groups[2].Success ? part.Groups[2].Value + "|" + part.Groups[3].Value
                : Number(numbers, part.Groups[1].Success ? part.Groups[1].Value : "0")) + ")") + "$");

    private static string Number(IReadOnlyList<int> numbers, string place) =>
        int.Parse(place) is int at && at < numbers.Count && numbers[at] != 0 ? numbers[at].ToString() : @"[\d/]*n?";

    internal static IReadOnlyList<Card> ForDisplay(IReadOnlyList<Card> ranked, Func<string, bool> owns)
    {
        var owned = ranked.ToLookup(card => owns(card.Id));
        return owned[true].Concat(owned[false].Take(Math.Max(0, MostShown - owned[true].Count()))).ToArray();
    }
}
