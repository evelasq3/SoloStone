using System;
using System.Collections.Generic;
using System.Linq;

// What the native Reward page needs to know about a track, without the client.
internal sealed class TrackReward
{
    // Stands for an item the save does not own yet (LocalProfile picks it).
    internal const string AnySkin = "any";
    internal const int AnyItem = -1;

    internal int Packs, Gold, Dust, EpicTokens, LegendaryTokens;
    internal string HeroSkin;
    internal int CardBack, Coin;
    // The player picks one of the skins; the rules only know how many.
    internal int SkinChoiceCount;
    internal IReadOnlyList<string> SkinChoices = new string[0];
    internal string PackType;
    // Which expansion the packs are of: 1 is the newest, 2 the one before it. StandardPacks: packs of all of Standard.
    internal const int StandardPacks = 0;
    internal int PackSet = 1;
    internal IReadOnlyList<LocalCardCount> Cards = new LocalCardCount[0];
    // One card of this rarity that is not chosen yet.
    internal SabberStoneCore.Enums.Rarity? RandomCard;
    internal int RandomCardPremium;
    // Replaces the list of what is paid.
    internal string Text;

    internal string Contents()
    {
        string Field(string value) => value == null ? "-" : value.Length + ":" + value;
        return string.Join("/", Packs, Field(PackType), Gold, Dust, EpicTokens, LegendaryTokens,
            Field(HeroSkin), CardBack, Coin, (int?)RandomCard, RandomCardPremium, Field(Text),
            string.Concat(SkinChoices.Select(Field)), string.Join(",", Cards.Select(card => Field(card.Id) + "/" + card.Premium + "/" + card.Count)));
    }

    internal TrackReward WithPackType(string packType) => new TrackReward { Packs = Packs, PackSet = PackSet, PackType = packType, Gold = Gold, Dust = Dust, EpicTokens = EpicTokens, LegendaryTokens = LegendaryTokens };
}

internal sealed class TrackPage
{
    internal string Title;
    internal TrackReward Reward;
}

internal sealed class QuestView
{
    internal int Id, Slot, Progress, Quota, Xp;
    internal int Next;   // the quest that follows in the chain, or 0
    internal QuestPoolKind Pool;
    internal bool CanSwap, Waiting;
    internal string Name, Text;
    // One picture, or "Default" and up to three class emblems.
    internal string[] Icons;
}

// Completed quest tiles live for one native XP presentation. Finished tile ids may
// be reused by the next presentation before a retired native callback arrives.
internal sealed class FinishedQuestTiles
{
    private readonly int firstId;
    private Dictionary<int, QuestView> tiles = new Dictionary<int, QuestView>();

    internal FinishedQuestTiles(int firstId) { this.firstId = firstId; }

    internal int Register(QuestView quest)
    {
        int id = firstId + tiles.Count;
        tiles.Add(id, quest);
        return id;
    }

    internal bool TryGet(int id, out QuestView quest) => tiles.TryGetValue(id, out quest);

    internal void Clear() => tiles = new Dictionary<int, QuestView>();

    internal void Terminate(Action terminate)
    {
        Clear();
        terminate();
    }

    internal Action OnFinished(Action finished)
    {
        var owner = tiles;
        return () => {
            if (ReferenceEquals(tiles, owner)) Clear();
            finished();
        };
    }
}

internal sealed class TrackLevelView
{
    internal int Level, XpToNext;
    internal TrackReward Reward, Cosmetic;
    internal bool Claimed, CosmeticClaimed, AutomaticPending;
}

internal sealed class TrackView
{
    internal string Name;
    // Changes when any level would pay something else.
    internal string Contents;
    internal int Level, Xp, LastListedLevel;

    // A soft cap collapses all earned bonuses into the next preview. Only in the
    // Journal, disable that collapse and supply exactly one future row ourselves.
    // The XP animation must retain the full track even with an interrupted pack.
    private bool expanded;
    internal int JournalSoftCap => expanded ? 0 : LastListedLevel;

    internal TrackView ForJournal()
    {
        if (expanded || !Levels.Any(row => row.AutomaticPending)) return this;
        var journal = (TrackView)MemberwiseClone();
        journal.expanded = true;
        journal.Levels = Levels.Take(Level + 1).ToList();
        journal.Contents += "|journal:" + Level;
        return journal;
    }
    internal IReadOnlyList<TrackLevelView> Levels;
}
