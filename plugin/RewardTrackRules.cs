using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MiniJSON;

// Data-driven rewards track, independent of a save or client.
internal sealed class RewardTrackRules
{
    internal const string ResourceName = "SoloStone.Progression.reward-track-v1.json";
    private const int SchemaVersion = 1, MaximumAmount = 100000;
    private static readonly Lazy<RewardTrackRules> current = new Lazy<RewardTrackRules>(() => Load(ResourceName));
    internal static RewardTrackRules Current => current.Value;

    private sealed class Row { internal int Xp, Total; internal TrackReward Reward; }

    private readonly List<Row> rows = new List<Row>();
    private readonly Dictionary<string, int> matchXp;
    private readonly Dictionary<string, double> paces;
    private readonly SortedDictionary<int, TrackReward> cosmetics = new SortedDictionary<int, TrackReward>();
    private readonly List<int> diamondLevels = new List<int>();
    private readonly bool signatures;

    internal int ListedLevels { get; }
    internal int LastLevel => rows.Count;

    private RewardTrackRules(JsonNode root)
    {
        if (Number(root, "schema") != SchemaVersion) throw new InvalidDataException("Unknown reward track schema.");
        var xp = Inner(root, "xp");
        matchXp = new[] { "won", "lost", "tied" }.ToDictionary(result => result, result => Amount(xp, result), StringComparer.OrdinalIgnoreCase);
        paces = root.ContainsKey("pace") ? Inner(root, "pace").ToDictionary(pair => pair.Key, pair => Scale(pair.Value), StringComparer.Ordinal) : null;
        if (paces != null && (GrindTiers.Selectable.Any(tier => !paces.ContainsKey(tier.Id)) || paces.Keys.Any(id => !GrindTiers.IsKnown(id))))
            throw new InvalidDataException("The reward track needs one number for each pace.");
        foreach (var band in List(root, "levels"))
        {
            var rewards = List(band, "rewards").Select(Reward).ToList();
            var costs = band.TryGetValue("xp", out object value) && value is JsonList list ? list : throw new InvalidDataException("Expected array: xp");
            if (rows.Count + rewards.Count != Number(band, "to") || costs.Count != rewards.Count)
                throw new InvalidDataException("A reward track band needs one cost and one reward per level.");
            for (int i = 0; i < rewards.Count; i++) Add(rows.Count == 0 ? 0 : Whole(costs[i], "xp", 1), rewards[i]);
        }
        if (rows.Count == 0) throw new InvalidDataException("The reward track has no levels.");
        ListedLevels = rows.Count;
        var after = Inner(root, "after");
        var last = Reward(Inner(after, "reward"));
        if (last.Gold == 0 || last.Packs + last.Dust + last.EpicTokens + last.LegendaryTokens > 0) throw new InvalidDataException("The levels after the list pay gold.");
        for (int to = Amount(after, "to"); rows.Count < to;) Add(Amount(after, "xp"), last);
        if (!root.ContainsKey("cosmetics")) return;
        var second = Inner(root, "cosmetics");
        signatures = second.TryGetValue("signature", out object signature) && true.Equals(signature);
        if (second.TryGetValue("diamond", out object diamond))
            diamondLevels.AddRange((diamond as JsonList ?? throw new InvalidDataException("Expected array: diamond")).Cast<object>().Select(level => Whole(level, "diamond", 1)).OrderBy(level => level));
        foreach (var row in List(second, "levels")) cosmetics.Add(Amount(row, "level"), Cosmetic(Inner(row, "reward")));
        if (cosmetics.Keys.Concat(diamondLevels).Any(level => level > ListedLevels) || cosmetics.Keys.Concat(diamondLevels).Distinct().Count() != cosmetics.Count + diamondLevels.Count)
            throw new InvalidDataException("A level of the cosmetics row is used twice or does not exist.");
    }

    internal double PaceScale(string pace) => paces == null ? 1 : paces[GrindTiers.Successor(pace).Id];
    internal IReadOnlyDictionary<int, TrackReward> Cosmetics => cosmetics;

    // Where each card of the second row stands: Diamond ones on their levels, Signature ones spread over the levels nothing else uses.
    internal IEnumerable<KeyValuePair<int, string>> CardLevels(IReadOnlyList<string> cards, bool diamond)
    {
        if (!diamond && !signatures) return Enumerable.Empty<KeyValuePair<int, string>>();
        var levels = diamond ? diamondLevels : Enumerable.Range(1, ListedLevels).Where(level => !cosmetics.ContainsKey(level) && !diamondLevels.Contains(level)).ToList();
        if (levels.Count == 0) return Enumerable.Empty<KeyValuePair<int, string>>();
        return cards.Select((card, i) => new KeyValuePair<int, string>(levels[levels.Count - 1 - (int)((long)(cards.Count - 1 - i) * levels.Count / cards.Count)], card));
    }

    private void Add(int xp, TrackReward reward)
    {
        rows.Add(new Row { Xp = xp, Total = checked((rows.Count == 0 ? 0 : rows[rows.Count - 1].Total) + xp), Reward = reward });
    }

    internal TrackReward RewardAt(int level) => level >= 1 && level <= LastLevel ? rows[level - 1].Reward : null;
    internal int TotalXpAt(int level) => rows[level - 1].Total;
    internal int XpToNext(int level) => level < LastLevel ? rows[level].Xp : 0;

    internal int LevelAt(int totalXp)
    {
        int level = 1;
        while (level < LastLevel && rows[level].Total <= totalXp) level++;
        return level;
    }

    internal int XpInLevel(int totalXp)
    {
        int level = LevelAt(totalXp);
        return level == LastLevel ? 0 : totalXp - TotalXpAt(level);
    }

    internal int FullMatchXp(string result) => matchXp.TryGetValue(result ?? "", out int xp) ? xp : 0;

    // A match that would pay no gold or dust without the track pays no XP either.
    internal int MatchXp(string result, int turns, bool conceded, LocalRewardFacts facts, string pace = null) =>
        AtPace(LocalEconomy.ParticipationShare(FullMatchXp(result), result, turns, conceded, facts), pace);

    // The track pays the same at every pace; what differs is how fast XP comes in.
    internal int AtPace(int xp, string pace) => paces == null ? xp : GrindTiers.Scale(xp, PaceScale(pace));

    private static RewardTrackRules Load(string name)
    {
        using (var stream = typeof(RewardTrackRules).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException("Missing reward track data (" + name + ")."))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            return Parse(reader.ReadToEnd());
    }

    internal static RewardTrackRules Parse(string text) =>
        new RewardTrackRules(EmbeddedJson.Object(EmbeddedJson.Parse(text)));

    private static TrackReward Reward(JsonNode row)
    {
        int Of(string key) => row.ContainsKey(key) ? Amount(row, key) : 0;
        if (row.Count == 0 || row.Keys.Any(key => key != "packs" && key != "gold" && key != "dust" && key != "epicTokens" && key != "legendaryTokens" && key != "set") || row.ContainsKey("set") && !row.ContainsKey("packs"))
            throw new InvalidDataException("Unknown reward on the reward track.");
        return new TrackReward { Packs = Of("packs"), Gold = Of("gold"), Dust = Of("dust"), EpicTokens = Of("epicTokens"), LegendaryTokens = Of("legendaryTokens"),
            PackSet = !row.TryGetValue("set", out object set) ? 1 : "standard".Equals(set) ? TrackReward.StandardPacks : Whole(set, "set", 1) };
    }

    private static TrackReward Cosmetic(JsonNode row)
    {
        if (row.Count != 1) throw new InvalidDataException("A level of the cosmetics row has one reward.");
        var item = row.Single();
        int Id() => TrackReward.AnySkin.Equals(item.Value) ? TrackReward.AnyItem : Whole(item.Value, item.Key, 1);
        switch (item.Key)
        {
            case "heroSkin": return new TrackReward { HeroSkin = item.Value is string skin && skin.Length > 0 ? skin : throw new InvalidDataException("Expected text: heroSkin") };
            case "cardBack": return new TrackReward { CardBack = Id() };
            case "coin": return new TrackReward { Coin = Id() };
            case "chooseHeroSkin": return new TrackReward { SkinChoiceCount = Whole(item.Value, item.Key, 2) };
            default: throw new InvalidDataException("Unknown reward on the cosmetics row: " + item.Key);
        }
    }

    private static double Scale(object value)
    {
        double scale = value is long whole ? whole : value is double number ? number : 0;
        return scale > 0 && scale <= 100 ? scale : throw new InvalidDataException("Expected a number: pace");
    }

    internal static JsonNode Inner(JsonNode row, string key) =>
        row.TryGetValue(key, out object value) && value is JsonNode inner ? inner : throw new InvalidDataException("Expected object: " + key);

    internal static IEnumerable<JsonNode> List(JsonNode row, string key) =>
        row.TryGetValue(key, out object value) && value is JsonList list
            ? list.Cast<object>().Select(item => item as JsonNode ?? throw new InvalidDataException("Expected objects in: " + key))
            : throw new InvalidDataException("Expected array: " + key);

    internal static int Number(JsonNode row, string key) => Whole(row.TryGetValue(key, out object value) ? value : null, key, 0);
    internal static int Amount(JsonNode row, string key) => Whole(row.TryGetValue(key, out object value) ? value : null, key, 1);

    private static int Whole(object value, string key, int least) =>
        value is long number && number >= least && number <= MaximumAmount ? (int)number : throw new InvalidDataException("Expected a whole number: " + key);
}
