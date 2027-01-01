using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MiniJSON;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;

internal enum QuestPoolKind { Daily, Weekly, Ladder }
internal enum QuestCount
{
    Games, Wins, RankedWins, ClassWins, HeroPowers, Turns, MinionsDestroyed, CardsDrawn, HeroDamage, Deathrattles, ManaSpent, CardsPlayed, MinionsSummoned, Ladder
}

internal sealed class QuestCardFilter
{
    internal CardType? Type;
    internal Race? Race;
    internal GameTag? Keyword;
    internal int MinCost, MaxCost = int.MaxValue;
    internal bool? Even;
    internal bool NewestSet;

    internal bool Matches(EngineCard card, CardSet newestSet) => card != null
        && (Type == null || card.Type == Type) && (Race == null || card.IsRace(Race.Value)) && (Keyword == null || card[Keyword.Value] != 0)
        && card.Cost >= MinCost && card.Cost <= MaxCost && (Even == null || card.Cost % 2 == 0 == Even) && (!NewestSet || card.Set == newestSet);
}

internal sealed class QuestRule
{
    internal string Id, Name, Text, Icon;
    internal int Number, Xp, StandardPacks, Quota;
    internal bool Always;
    internal QuestPoolKind Pool;
    internal QuestCount Count;
    internal QuestCardFilter Card;
    internal IReadOnlyList<string> Classes;

    // The client shows no quantity on a chain's tile.
    internal string LadderText(string ladder, bool cardBack = false) =>
        TextFor(ladder).TrimEnd('.') + " for " + StandardPacks + " Standard packs" + (cardBack ? " and a card back." : ".");
    internal string TextFor(string name) => string.Format(CultureInfo.InvariantCulture, Text, Quota, name);
}

internal sealed class QuestMatch
{
    internal string Class;
    internal CardSet NewestSet;
    internal bool Won, Ranked;
    internal LocalAchievementMatchEvidence Evidence;

    internal int Amount(QuestRule quest)
    {
        if (quest.Classes != null && !quest.Classes.Contains(Class)) return 0;
        switch (quest.Count)
        {
            case QuestCount.Games: return 1;
            case QuestCount.Wins: return Won ? 1 : 0;
            case QuestCount.ClassWins: return Won && Class != null ? 1 : 0;
            case QuestCount.RankedWins: return Won && Ranked ? 1 : 0;
            default: return HistoryAmount(quest);
        }
    }

#if ENGINE_SOURCE
    private int HistoryAmount(QuestRule quest)
    {
        if (Evidence == null) return 0;
        int human = Evidence.HumanControllerId, enemy = Evidence.OpponentControllerId;
        var own = Evidence.Facts.Where(fact => fact.ControllerId == human);
        switch (quest.Count)
        {
            case QuestCount.HeroPowers: return own.OfType<PlayerActionFact>().Count(action => action.Kind == HistoryPlayerActionKind.HeroPower);
            case QuestCount.Turns: return own.OfType<TurnStartedFact>().Count();
            case QuestCount.MinionsDestroyed:
                return Evidence.Facts.OfType<MinionDiedFact>()
                    .Count(death => death.ControllerId == enemy && death.SourceControllerId == human);
            case QuestCount.CardsDrawn:
                return own.OfType<HandEnteredFact>().Count(entry => entry.EntryKind == HistoryHandEntryKind.Draw || entry.EntryKind == HistoryHandEntryKind.TurnStartDraw);
            case QuestCount.HeroDamage:
                return own.OfType<DamageResolvedHistoryFact>().Where(hit => hit.VictimType == CardType.HERO && hit.VictimControllerId == enemy).Sum(hit => hit.Amount);
            case QuestCount.Deathrattles: return own.OfType<DeathrattleResolvedFact>().Count();
            case QuestCount.ManaSpent: return own.OfType<ManaSpentFact>().Sum(payment => payment.Mana);
            case QuestCount.CardsPlayed: return own.OfType<CardPlayedFact>().Count(play => Fits(quest.Card, play));
            case QuestCount.MinionsSummoned: return own.OfType<MinionSummonedFact>().Count(summon => Fits(quest.Card, summon));
            default: return 0;
        }
    }

    private bool Fits(QuestCardFilter filter, HistoryCardFact fact) =>
        filter == null || fact.DefinitionKnown && filter.Matches(fact.Definition.Materialize(), NewestSet);
#else
    private static int HistoryAmount(QuestRule quest) => 0;
#endif
}

internal sealed class TrackQuestRules
{
    internal const string ResourceName = "SoloStone.Progression.quests-v1.json";
    private static readonly Lazy<TrackQuestRules> current = new Lazy<TrackQuestRules>(() => Load(ResourceName));
    internal static TrackQuestRules Current => current.Value;

    internal IReadOnlyList<QuestRule> Quests { get; }
    internal int DailySlots { get; }
    internal int WeeklySlots { get; }
    internal int CardsNeeded { get; }

    private TrackQuestRules(JsonNode root)
    {
        if (RewardTrackRules.Number(root, "schema") != 1) throw new InvalidDataException("Unknown quest schema.");
        DailySlots = RewardTrackRules.Amount(root, "dailySlots");
        WeeklySlots = RewardTrackRules.Amount(root, "weeklySlots");
        CardsNeeded = RewardTrackRules.Amount(root, "cardsNeeded");
        Quests = RewardTrackRules.List(root, "quests").Select(Rule).ToList();
        if (Quests.Select(quest => quest.Id).Distinct().Count() != Quests.Count) throw new InvalidDataException("A quest id is used twice.");
        foreach (var pool in new[] { (Kind: QuestPoolKind.Daily, Slots: DailySlots), (Kind: QuestPoolKind.Weekly, Slots: WeeklySlots) })
            if (Quests.Count(quest => quest.Pool == pool.Kind && quest.Always) > pool.Slots
                || Quests.Count(quest => quest.Pool == pool.Kind && quest.Card == null) <= pool.Slots)
                throw new InvalidDataException("Too few quests for the slots of a pool.");
    }

    internal QuestRule ForMilestone(string milestone)
    {
        foreach (string prefix in new[] { "floor:", "wild-", "classic-" })
            if (milestone.StartsWith(prefix, StringComparison.Ordinal)) milestone = milestone.Substring(prefix.Length);
        return int.TryParse(milestone, out int stars) ? Quests.FirstOrDefault(quest => quest.Pool == QuestPoolKind.Ladder && quest.Quota == stars)
            : Find("ladder-" + milestone.Replace(':', '-'));
    }

    internal QuestRule Find(string id) => Quests.FirstOrDefault(quest => quest.Id == id);
    internal int Slots(QuestPoolKind pool) => pool == QuestPoolKind.Daily ? DailySlots : WeeklySlots;

    internal IReadOnlyList<QuestRule> Offered(QuestPoolKind pool, IEnumerable<EngineCard> cards, CardSet newestSet)
    {
        var known = cards as ICollection<EngineCard> ?? cards.ToList();
        return Quests.Where(quest => quest.Pool == pool
            && (quest.Card == null || known.Where(card => quest.Card.Matches(card, newestSet)).Take(CardsNeeded).Count() == CardsNeeded)).ToList();
    }

    private static QuestRule Rule(JsonNode row, int index)
    {
        string Text(string key) => row.TryGetValue(key, out object value) && value is string text && text.Length > 0 ? text : throw new InvalidDataException("Expected text: " + key);
        string pool = Text("pool");
        return new QuestRule {
            Id = Text("id"), Name = Text("name"), Text = Text("text"), Icon = Text("icon"), Number = index + 1,
            Xp = pool == "ladder" ? 0 : RewardTrackRules.Amount(row, "xp"),
            StandardPacks = pool == "ladder" ? RewardTrackRules.Amount(row, "packs") : 0,
            Quota = RewardTrackRules.Amount(row, "quota"), Always = row.TryGetValue("always", out object always) && true.Equals(always),
            Pool = pool == "daily" ? QuestPoolKind.Daily : pool == "weekly" ? QuestPoolKind.Weekly : pool == "ladder" ? QuestPoolKind.Ladder : throw new InvalidDataException("Unknown quest pool."),
            Count = Named<QuestCount>(Text("count")), Card = row.ContainsKey("card") ? Filter(RewardTrackRules.Inner(row, "card")) : null,
            Classes = row.TryGetValue("classes", out object classes) ? ((JsonList)classes).Cast<string>().ToList() : null
        };
    }

    private static QuestCardFilter Filter(JsonNode row)
    {
        var filter = new QuestCardFilter();
        foreach (var pair in row)
            switch (pair.Key)
            {
                case "type": filter.Type = Named<CardType>((string)pair.Value); break;
                case "race": filter.Race = Named<Race>((string)pair.Value); break;
                case "keyword": filter.Keyword = Named<GameTag>((string)pair.Value); break;
                case "minCost": filter.MinCost = RewardTrackRules.Number(row, pair.Key); break;
                case "maxCost": filter.MaxCost = RewardTrackRules.Number(row, pair.Key); break;
                case "even": filter.Even = (bool)pair.Value; break;
                case "newestSet": filter.NewestSet = (bool)pair.Value; break;
                default: throw new InvalidDataException("Unknown quest card rule: " + pair.Key);
            }
        return filter;
    }

    private static T Named<T>(string name) where T : struct =>
        Enum.TryParse(name, true, out T value) && Enum.IsDefined(typeof(T), value) ? value : throw new InvalidDataException("Unknown " + typeof(T).Name + ": " + name);

    private static TrackQuestRules Load(string name)
    {
        using (var stream = typeof(TrackQuestRules).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException("Missing quest data (" + name + ")."))
        using (var reader = new StreamReader(stream, Encoding.UTF8))
            return Parse(reader.ReadToEnd());
    }

    internal static TrackQuestRules Parse(string text) =>
        new TrackQuestRules(EmbeddedJson.Object(EmbeddedJson.Parse(text)));
}
