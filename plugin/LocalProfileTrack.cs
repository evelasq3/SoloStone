using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SabberStoneCore.Model;

public sealed partial class LocalProfile
{
    private static string TrackFormat(LocalProfileData profile) => LocalCardCatalog.LastFormatOf(profile.ActiveEra);
    private static string TrackSet(LocalProfileData profile) => NewestPackSet(TrackFormat(profile));
    private static string NewestPackSet(string format) => format == null ? FairPackRules.NewestSet : LocalCardCatalog.NewestSetAt(format);
    private static SabberStoneCore.Enums.CardSet NewestCardSet(string format) => FairPackRules.OpenableCards(NewestPackSet(format), format)[0].Set;

    private static LocalRewardTrack GetOrCreateTrack(LocalProfileData profile) =>
        profile.RewardTrack ?? (profile.RewardTrack = new LocalRewardTrack());

    private static void SettleTrack(LocalProfileData next, LocalMatchRecord match, LocalAchievementMatchEvidence evidence)
    {
        if (match.RewardVersion != LocalEconomy.TrackRewardVersion) return;
        int xp = RewardTrackRules.Current.MatchXp(match.Result, match.Turns, match.Conceded, match.RewardFacts, match.GrindTier);
        var track = GetOrCreateTrack(next);
        match.Track = new LocalTrackReceipt { XpBefore = track.Xp, XpGained = xp };
        if (xp > 0) SettleQuests(next, track, match, evidence);
        SettleLadderQuests(next, match);
        track.Xp = checked(track.Xp + match.Track.XpGained);
        PayBonusLevels(next, track, match.Track);
        if (match.Track.LevelCards.Count > 0) ReconcileCollectionAchievement(next);
    }

    private const int RewardsPerPage = 4;

    internal static IReadOnlyList<TrackPage> PaidPages(LocalTrackReceipt receipt)
    {
        var pages = new List<TrackPage>();
        if (receipt == null) return pages;
        for (int i = 0; i < receipt.LevelCards.Count; i += RewardsPerPage)
            pages.Add(new TrackPage { Title = "Level Up!", Reward = CardsReward(receipt.LevelCards.Skip(i).Take(RewardsPerPage)) });
        if (receipt.LevelGold > 0) pages.Add(new TrackPage { Title = "Level Up!", Reward = new TrackReward { Gold = receipt.LevelGold } });
        return pages;
    }

    internal static IReadOnlyList<string> RewardCardIds(LocalMatchRecord match)
    {
        var ids = new List<string>();
        if (match?.BonusCardId != null) ids.Add(match.BonusCardId);
        if (match?.Track == null) return ids;
        ids.AddRange(match.Track.LevelCards.Where(card => card.Premium == 0).Select(card => card.Id));
        return ids;
    }

    internal static string LevelText(LocalTrackReceipt receipt)
    {
        if (receipt == null || receipt.LevelCards.Count == 0 && receipt.LevelGold == 0) return "";
        var paid = new List<string>();
        if (receipt.LevelCards.Count > 0) paid.Add(CardsReward(receipt.LevelCards).Text);
        if (receipt.LevelGold > 0) paid.Add(receipt.LevelGold + " gold");
        return "\nRewards track level " + RewardTrackRules.Current.LevelAt(receipt.XpBefore + receipt.XpGained) + ": " + string.Join(", ", paid);
    }

    private static TrackReward CardsReward(IEnumerable<LocalCardCount> cards, int dust = 0)
    {
        var rows = cards.ToList();
        return new TrackReward { Cards = rows, Dust = dust, Text = string.Join(", ", rows.Select(row =>
            (row.Premium == 1 ? "Golden " : row.Premium == 2 ? "Diamond " : row.Premium == 3 ? "Signature " : "") + (Cards.TryFromId(row.Id, out var card) ? card.Name : row.Id) + (row.Count > 1 ? " x" + row.Count : "")).Concat(dust > 0 ? new[] { dust.ToString("N0", CultureInfo.InvariantCulture) + " Arcane Dust" } : new string[0])) };
    }

    private static SabberStoneCore.Model.Card BonusCard(LocalProfileData profile, string set, int level, out int premium, out int count)
    {
        var acquired = profile.Collection.Concat(profile.PremiumCollection)
            .ToLookup(row => row.Id);
        int Missing(SabberStoneCore.Model.Card card, int quality) => Math.Max(0, Playset(card.Id) - acquired[card.Id]
            .Where(row => quality == 0 || row.Premium == quality).Sum(row => row.Acquired));
        count = 0;
        var cards = FairPackRules.OpenableCards(set, TrackFormat(profile)).OrderBy(card => card.Id, StringComparer.Ordinal).ToList();
        for (premium = 0; premium <= 1; premium++)
        {
            int quality = premium;
            var missing = cards.Where(card => Missing(card, quality) > 0).ToList();
            var never = missing.Where(card => Missing(card, quality) == Playset(card.Id)).ToList();
            if (never.Count > 0) missing = never;
            if (missing.Count == 0) continue;
            var chosen = missing[FairPackRules.Roll((ulong)profile.PackSeed, level, "rewards-track-card", missing.Count)];
            count = Missing(chosen, quality);
            return chosen;
        }
        return null;
    }

    private static IEnumerable<string> Expansions(string format) => FairPackRules.PackTypes.Where(type => type != FairPackRules.Standard && type != FairPackRules.Classic && !FairPackRules.IsWildPackType(type)
            && FairPackRules.CanOpen(type, format))
        .OrderByDescending(type => type == NewestPackSet(format)).ThenByDescending(FairPackRules.NativeBoosterId);

    private TrackReward NextBonus(int level)
    {
        var card = BonusCard(data, TrackSet(data), level, out int premium, out _);
        return card == null ? null : new TrackReward { RandomCard = card.Rarity, RandomCardPremium = premium,
            Text = premium == 0 ? "A random card you are missing from the newest expansion" : "A random Golden card you are missing from the newest expansion" };
    }

    private static void PayBonusLevels(LocalProfileData next, LocalRewardTrack track, LocalTrackReceipt receipt)
    {
        var rules = RewardTrackRules.Current;
        string set = TrackSet(next);
        if (!next.PackRevealPending) PayDeferredTrackBonuses(next, track, receipt);
        var claimed = new HashSet<int>(track.Claimed.Concat(track.DeferredBonuses.Select(bonus => bonus.Level)));
        int reached = rules.LevelAt(track.Xp);
        for (int level = rules.ListedLevels + 1; level <= reached; level++)
        {
            if (claimed.Contains(level)) continue;
            var bonus = new LocalDeferredTrackBonus {
                Level = level, Set = set, Gold = rules.RewardAt(level).Gold,
                FirstBonusLevel = rules.ListedLevels + 1, ReachedLevel = reached, RequiredXp = rules.TotalXpAt(level)
            };
            if (next.PackRevealPending) track.DeferredBonuses.Add(bonus);
            else PayBonusLevel(next, track, bonus, receipt);
        }
    }

    private static void PayBonusLevel(LocalProfileData next, LocalRewardTrack track, LocalDeferredTrackBonus bonus, LocalTrackReceipt receipt)
    {
        track.Claimed.Add(bonus.Level);
        receipt.LevelGold = checked(receipt.LevelGold + bonus.Gold);
        var card = BonusCard(next, bonus.Set, bonus.Level, out int premium, out int count);
        var reward = new TrackReward { Gold = bonus.Gold };
        if (card != null)
        {
            var grant = new LocalCardCount { Id = card.Id, Premium = premium, Count = count };
            reward.Cards = new[] { grant };
            receipt.LevelCards.Add(grant);
        }
        ApplyTrackReward(next, reward);
    }

    private static bool PayDeferredTrackBonuses(LocalProfileData next, LocalRewardTrack track, LocalTrackReceipt receipt)
    {
        if (track == null) return false;
        bool changed = false;
        foreach (var bonus in track.DeferredBonuses.OrderBy(row => row.Level).ToList())
        {
            if (!track.Claimed.Contains(bonus.Level))
            {
                if (!FairPackRules.PackTypes.Contains(bonus.Set)) continue;
                PayBonusLevel(next, track, bonus, receipt);
            }
            track.DeferredBonuses.Remove(bonus);
            changed = true;
        }
        return changed;
    }

    private static LocalTrackReceipt PayDeferredTrackBonuses(LocalProfileData next, out bool changed)
    {
        var paid = new LocalTrackReceipt();
        changed = PayDeferredTrackBonuses(next, next.RewardTrack, paid);
        if (paid.LevelCards.Count > 0) ReconcileCollectionAchievement(next);
        return paid;
    }

    internal PendingProfileWrite BeginClaimTrackLevel(int level, out TrackReward paid)
    {
        paid = null;
        var rules = RewardTrackRules.Current;
        var reward = level >= 1 && level <= rules.ListedLevels ? LevelReward(level) : null;
        var track = data.RewardTrack;
        if (reward == null || level > rules.LevelAt(track?.Xp ?? 0) || (track?.Claimed.Contains(level) == true || track?.DeferredBonuses.Any(bonus => bonus.Level == level) == true)) return null;
        var next = Snapshot();
        GetOrCreateTrack(next).Claimed.Add(level);
        ApplyTrackReward(next, reward);
        paid = reward;
        return BeginProfileWrite(next);
    }

    private static void ApplyTrackReward(LocalProfileData next, TrackReward reward)
    {
        if (reward.Packs > 0) AddPacks(next, reward.PackType, reward.Packs);
        next.GoldBalance = checked(next.GoldBalance + reward.Gold);
        next.DustBalance = checked(next.DustBalance + reward.Dust);
        next.CardTokens.Epic = checked(next.CardTokens.Epic + reward.EpicTokens);
        next.CardTokens.Legendary = checked(next.CardTokens.Legendary + reward.LegendaryTokens);
        if (reward.HeroSkin != null) GrantHeroSkin(next, reward.HeroSkin);
        if (reward.CardBack > 0) next.OwnedCardBacks.Add(reward.CardBack);
        if (reward.Coin > 0) next.OwnedCoins.Add(reward.Coin);
        foreach (var card in reward.Cards)
        {
            var entry = GetCollectionCard(next, card.Id, card.Premium);
            entry.Count = checked(entry.Count + card.Count);
            entry.Acquired = Math.Max(entry.Acquired, Math.Min(Playset(card.Id), checked(entry.Acquired + card.Count)));
        }
    }

    private TrackReward LevelReward(int level)
    {
        string invitation = LocalCardCatalog.InvitationAt(data.Format, level), format = TrackFormat(data);
        if (invitation != null) return new TrackReward { Packs = TrackReward.InvitationPacks, PackSet = TrackReward.StandardPacks, PackType = FairPackRules.Standard, Invitation = invitation };
        var reward = RewardTrackRules.Current.RewardAt(level);
        return reward.Packs == 0 ? reward : reward.WithPackType(PackTypeOf(reward.PackSet, format));
    }

    private static string PackTypeOf(int set, string format) =>
        set == TrackReward.StandardPacks ? FairPackRules.Standard : Expansions(format).Skip(set - 1).FirstOrDefault() ?? FairPackRules.Standard;

    private const int NothingLeftDust = 400;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<int, List<string>>> trackTreatments =
        new System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<int, List<string>>>(StringComparer.Ordinal);
    private static Dictionary<int, List<string>> TrackTreatments(string format) => trackTreatments.GetOrAdd(format ?? "", _ =>
    {
        string meta = LocalClassRewards.ActiveMeta;
        var set = NewestCardSet(format);
        var cards = Cards.All.Where(card => card.Collectible && card.Set == set && LocalCardCatalog.InSetAt(format, card.Id))
            .OrderBy(card => card.Rarity).ThenBy(card => card.Id, StringComparer.Ordinal).Select(card => card.Id).Distinct().ToList();
        return new Dictionary<int, List<string>> {
            [2] = cards.Where(id => LocalCardPremium.HasDiamond(id, meta)).ToList(),
            [3] = cards.Where(id => LocalCardPremium.HasSignature(id, meta)).ToList()
        };
    });

    private SortedDictionary<int, TrackReward> CosmeticRow()
    {
        var rules = RewardTrackRules.Current;
        var row = new SortedDictionary<int, TrackReward>();
        foreach (int premium in new[] { 2, 3 })
        {
            var cards = TrackTreatments(TrackFormat(data))[premium];
            foreach (var level in rules.CardLevels(cards, premium == 2).GroupBy(pair => pair.Key, pair => pair.Value))
                row[level.Key] = CosmeticCards(level, premium);
        }
        var claimed = (data.RewardTrack?.Cosmetics ?? new List<LocalTrackCosmetic>()).ToDictionary(item => item.Level);
        foreach (var item in claimed.Values) row[item.Level] = ClaimedCosmetic(item);
        var skins = LocalShop.Default.TrackSkins;
        var backs = LocalShop.Default.TrackBacks;
        var coins = LocalShop.Default.TrackCoins;
        var taken = new HashSet<(object, object)>();
        foreach (var item in claimed.Values)
        {
            if (item.HeroSkin != null) taken.Add((skins, item.HeroSkin));
            if (item.CardBack > 0) taken.Add((backs, item.CardBack));
            if (item.Coin > 0) taken.Add((coins, item.Coin));
        }
        T Free<T>(int level, T named, bool any, IReadOnlyList<T> all, Func<T, bool> owned)
        {
            bool Open(T item) => !owned(item) && !taken.Contains((all, item));
            int start = all.Count == 0 ? 0 : FairPackRules.Roll((ulong)data.PackSeed, level, "rewards-track-cosmetics", all.Count);
            var found = !any && Open(named) ? named : all.Skip(start).Concat(all.Take(start)).FirstOrDefault(Open);
            if (found != null) taken.Add((all, found));
            return found;
        }
        foreach (var pair in rules.Cosmetics)
        {
            var wanted = pair.Value;
            if (claimed.ContainsKey(pair.Key)) continue;
            if (wanted.HeroSkin != null)
                row[pair.Key] = new TrackReward { HeroSkin = Free(pair.Key, wanted.HeroSkin, wanted.HeroSkin == TrackReward.AnySkin, skins, OwnsHeroSkin) };
            else if (wanted.CardBack != 0)
                row[pair.Key] = new TrackReward { CardBack = Free(pair.Key, wanted.CardBack, wanted.CardBack == TrackReward.AnyItem, backs, OwnsCardBack) };
            else if (wanted.Coin != 0)
                row[pair.Key] = new TrackReward { Coin = Free(pair.Key, wanted.Coin, wanted.Coin == TrackReward.AnyItem, coins, OwnsCoin) };
            else
            {
                var choices = skins.Where(skin => !OwnsHeroSkin(skin) && !taken.Contains((skins, skin))).GroupBy(LocalShop.Default.HeroSkinClass)
                    .SelectMany(group => group.Select((skin, turn) => new { skin, turn })).OrderBy(item => item.turn).Take(wanted.SkinChoiceCount).Select(item => item.skin).ToList();
                foreach (string skin in choices) taken.Add((skins, skin));
                row[pair.Key] = new TrackReward { SkinChoices = choices };
            }
            var reward = row[pair.Key];
            if (reward.HeroSkin == null && reward.CardBack == 0 && reward.Coin == 0 && reward.SkinChoices.Count == 0 && reward.Dust == 0) reward.Dust = NothingLeftDust;
        }
        return row;
    }

    private TrackReward CosmeticCards(IEnumerable<string> ids, int premium)
    {
        var cards = new List<LocalCardCount>();
        int dust = 0;
        foreach (string id in ids)
        {
            int missing = Math.Max(0, Playset(id) - StoredOwnedCount(id, premium));
            if (missing > 0) cards.Add(new LocalCardCount { Id = id, Premium = premium, Count = missing });
            if (missing < Playset(id) && LocalCrafting.TryGetPrice(id, premium, out _, out int value)) dust = checked(dust + (Playset(id) - missing) * value);
        }
        return CardsReward(cards, dust);
    }

    internal PendingProfileWrite BeginClaimTrackCosmetic(int level, string choice, string expectedOffer, out TrackReward paid)
    {
        paid = null;
        var track = data.RewardTrack;
        if (track == null || data.PackRevealPending || level > RewardTrackRules.Current.LevelAt(track.Xp) || track.Cosmetics.Any(item => item.Level == level)
            || !CosmeticRow().TryGetValue(level, out var reward) || expectedOffer != null && expectedOffer != reward.Contents()
            || reward.SkinChoices.Count > 0 && !reward.SkinChoices.Contains(choice)) return null;
        var next = Snapshot();
        var given = new LocalTrackCosmetic { Level = level, HeroSkin = reward.SkinChoices.Count > 0 ? choice : reward.HeroSkin, CardBack = reward.CardBack, Coin = reward.Coin, Dust = reward.Dust, Cards = reward.Cards.Select(Copy).ToList() };
        next.RewardTrack.Cosmetics.Add(given);
        paid = ClaimedCosmetic(given);
        ApplyTrackReward(next, paid);
        if (paid.Cards.Count > 0) ReconcileCollectionAchievement(next);
        return BeginProfileWrite(next);
    }

    private static TrackReward ClaimedCosmetic(LocalTrackCosmetic given) => given.Cards.Count > 0
        ? CardsReward(given.Cards.Select(Copy), given.Dust)
        : new TrackReward { HeroSkin = given.HeroSkin, CardBack = given.CardBack, Coin = given.Coin, Dust = given.Dust };

    private const int LevelsAhead = 499;

    private LocalRewardTrack badgeTrack;
    private int[] cosmeticLevels;
    private bool trackBadge;

    internal bool HasUnclaimedTrackRewards
    {
        get
        {
            var track = data.RewardTrack;
            if (track == null) return true;
            if (ReferenceEquals(track, badgeTrack)) return trackBadge;
            var rules = RewardTrackRules.Current;
            int level = rules.LevelAt(track.Xp);
            var claimed = new HashSet<int>(track.Claimed);
            bool due = Enumerable.Range(1, Math.Min(level, rules.ListedLevels)).Any(n => !claimed.Contains(n));
            if (!due)
            {
                if (cosmeticLevels == null) cosmeticLevels = rules.Cosmetics.Keys.Concat(TrackTreatments(TrackFormat(data))
                    .SelectMany(row => rules.CardLevels(row.Value, row.Key == 2).Select(pair => pair.Key))).ToArray();
                due = cosmeticLevels.Any(n => n <= level && !track.Cosmetics.Any(c => c.Level == n));
            }
            badgeTrack = track;
            return trackBadge = due;
        }
    }

    internal TrackView RewardTrackView()
    {
        var rules = RewardTrackRules.Current;
        var track = data.RewardTrack ?? new LocalRewardTrack();
        var cosmetics = CosmeticRow();
        int reached = rules.LevelAt(track.Xp);
        int next = Math.Max(rules.ListedLevels, reached) + 1;
        var bonus = next > rules.LastLevel ? null : NextBonus(next);
        if (bonus != null && !cosmetics.ContainsKey(next)) cosmetics[next] = bonus;
        var claimed = new HashSet<int>(track.Claimed);
        var deferred = new HashSet<int>(track.DeferredBonuses.Select(bonusLevel => bonusLevel.Level));
        string PendingText(int level) => !deferred.Contains(level) ? "This bonus pays automatically after another match."
            : data.PackRevealPending ? "This bonus pays automatically after the pack reveal." : "This bonus pays automatically when available.";
        bool Pending(int level) => level > rules.ListedLevels && level <= reached && !claimed.Contains(level);
        TrackReward DisplayReward(int level)
        {
            var reward = LevelReward(level);
            if (!Pending(level)) return reward;
            var held = track.DeferredBonuses.FirstOrDefault(row => row.Level == level);
            return new TrackReward { Gold = held?.Gold ?? reward.Gold, Text = PendingText(level) };
        }
        string Item(KeyValuePair<int, TrackReward> pair) => pair.Key + ":" + pair.Value.Contents();
        int lastDisplayed = Math.Max(next + LevelsAhead, cosmetics.Keys.DefaultIfEmpty(0).Max());
        var levels = Enumerable.Range(1, Math.Min(rules.LastLevel, lastDisplayed)).Select(level => new TrackLevelView {
            Level = level, XpToNext = rules.XpToNext(level),
            Reward = DisplayReward(level),
            Claimed = claimed.Contains(level), AutomaticPending = Pending(level),
            Cosmetic = cosmetics.TryGetValue(level, out var second) ? second : null, CosmeticClaimed = track.Cosmetics.Any(item => item.Level == level),
        }).ToList();
        return new TrackView {
            Contents = data.GrindTier + "|" + next + "|" + bonus?.Contents() + "|" + string.Join(";", cosmetics.Select(Item))
                + "|" + string.Join(";", levels.Where(level => level.AutomaticPending).Select(level => level.Level + ":" + level.Reward.Contents())),
            Name = "Rewards Track", Level = reached, Xp = rules.XpInLevel(track.Xp), LastListedLevel = rules.ListedLevels,
            Levels = levels
        };
    }

    private static void ValidateRewardTrack(LocalRewardTrack track)
    {
        if (track == null) return;
        if (track.Xp < 0 || track.Claimed == null || track.Claimed.Any(level => level < 1) || track.Claimed.Distinct().Count() != track.Claimed.Count
            || track.Cosmetics == null || track.Cosmetics.Any(item => item == null || item.Level < 1
                || item.HeroSkin != null && !LocalShop.ValidId(item.HeroSkin)
                || item.CardBack < 0 || item.Coin < 0 || item.Dust < 0
                || !ValidTrackCards(item.Cards)) || track.Cosmetics.Select(item => item.Level).Distinct().Count() != track.Cosmetics.Count
            || track.DeferredBonuses == null || track.DeferredBonuses.Any(row => row == null || row.FirstBonusLevel <= 1
                || row.Level < row.FirstBonusLevel || row.Level > row.ReachedLevel
                || row.RequiredXp <= 0 || row.RequiredXp > track.Xp || row.Gold <= 0 || !LocalShop.ValidId(row.Set))
            || track.DeferredBonuses.Select(row => row.Level).Distinct().Count() != track.DeferredBonuses.Count
            || track.Rolls < 0 || track.Daily == null || track.Weekly == null
            || track.Daily.Concat(track.Weekly).Any(quest => quest == null || !LocalShop.ValidId(quest.Id) || quest.Progress < 0 || !ValidIds(quest.Classes)))
            throw new InvalidOperationException("Invalid rewards track.");
    }

    private static void ValidateTrackReceipt(LocalTrackReceipt receipt, bool pending)
    {
        if (receipt == null) return;
        if (pending || receipt.XpBefore < 0 || receipt.XpGained < 0 || receipt.QuestXp < 0 || receipt.QuestXp > receipt.XpGained || receipt.LevelGold < 0
            || !ValidIds(receipt.Quests) || !ValidTrackCards(receipt.LevelCards)
            || !ValidQuestAmounts(receipt.QuestXp, receipt.Quests, receipt.QuestXpAmounts, requireNames: false))
            throw new InvalidOperationException("Invalid rewards track receipt.");
    }

    private static bool ValidTrackCards(List<LocalCardCount> cards) => cards != null && cards.All(card =>
        card != null && LocalShop.ValidId(card.Id) && card.Premium >= 0 && card.Premium <= 3
        && card.Count > 0 && card.Count <= MaximumPlayset);

    private static LocalRewardTrack Copy(LocalRewardTrack track) => track == null ? null : new LocalRewardTrack {
        Xp = track.Xp, Claimed = track.Claimed.ToList(),
        Daily = track.Daily.Select(Copy).ToList(), Weekly = track.Weekly.Select(Copy).ToList(),
        DeferredBonuses = track.DeferredBonuses.Select(row => new LocalDeferredTrackBonus {
            Level = row.Level, Set = row.Set, Gold = row.Gold,
            FirstBonusLevel = row.FirstBonusLevel, ReachedLevel = row.ReachedLevel, RequiredXp = row.RequiredXp
        }).ToList(),
        DailySwapped = track.DailySwapped, WeeklySwapped = track.WeeklySwapped, Rolls = track.Rolls,
        Cosmetics = track.Cosmetics.Select(item => new LocalTrackCosmetic { Level = item.Level, HeroSkin = item.HeroSkin, CardBack = item.CardBack, Coin = item.Coin, Dust = item.Dust, Cards = item.Cards.Select(Copy).ToList() }).ToList()
    };

    private static LocalTrackQuest Copy(LocalTrackQuest quest) => new LocalTrackQuest {
        Id = quest.Id, Progress = quest.Progress, Classes = quest.Classes.ToList()
    };

    private static LocalTrackReceipt Copy(LocalTrackReceipt receipt) => receipt == null ? null : new LocalTrackReceipt {
        XpBefore = receipt.XpBefore, XpGained = receipt.XpGained, LevelGold = receipt.LevelGold, LevelCards = receipt.LevelCards.Select(Copy).ToList(),
        QuestXp = receipt.QuestXp, Quests = receipt.Quests.ToList(), QuestXpAmounts = receipt.QuestXpAmounts.ToList()
    };
}
