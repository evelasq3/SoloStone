using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class TrackReward
{
    internal const string AnySkin = "any";
    internal const int AnyItem = -1;

    internal int Packs, Gold, Dust, EpicTokens, LegendaryTokens;
    internal string HeroSkin;
    internal int CardBack, Coin;
    internal int SkinChoiceCount;
    internal IReadOnlyList<string> SkinChoices = new string[0];
    internal string PackType;
    internal const int StandardPacks = 0;
    internal string Invitation;
    internal const int InvitationPacks = 20;
    internal int PackSet = 1;
    internal IReadOnlyList<LocalCardCount> Cards = new LocalCardCount[0];
    internal SabberStoneCore.Enums.Rarity? RandomCard;
    internal int RandomCardPremium;
    internal string Text;

    internal string Contents()
    {
        string Field(string value) => value == null ? "-" : value.Length + ":" + value;
        return string.Join("/", Packs, Field(PackType), Gold, Dust, EpicTokens, LegendaryTokens,
            Field(HeroSkin), CardBack, Coin, (int?)RandomCard, RandomCardPremium, Field(Text), Field(Invitation),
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
    internal int Id, Slot, Progress, Quota, Xp, StandardPacks;
    internal int Next;
    internal QuestPoolKind Pool;
    internal bool CanSwap, Waiting;
    internal string Name, Text;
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
    internal string Contents;
    internal int Level, Xp, LastListedLevel;

    // Under its soft cap the client collapses all earned bonuses into the next preview.
    private bool expanded;
    internal int JournalSoftCap => expanded ? 0 : LastListedLevel;

    internal TrackView ForJournal()
    {
        if (expanded || Level <= LastListedLevel) return this;
        var journal = (TrackView)MemberwiseClone();
        journal.expanded = true;
        journal.Levels = Levels.Take(Level + 1).ToList();
        journal.Contents += "|journal:" + Level;
        return journal;
    }
    internal IReadOnlyList<TrackLevelView> Levels;
}
