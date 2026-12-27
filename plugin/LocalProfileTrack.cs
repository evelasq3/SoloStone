using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SabberStoneCore.Model;

// The rewards track: matches and quests pay XP, and the track pays gold, dust, packs and cosmetics when the player
// claims a level.
public sealed partial class LocalProfile
{
    private static LocalRewardTrack GetOrCreateTrack(LocalProfileData profile) =>
        profile.RewardTrack ?? (profile.RewardTrack = new LocalRewardTrack());

    private static void SettleTrack(LocalProfileData next, LocalMatchRecord match, LocalAchievementMatchEvidence evidence)
    {
        if (match.RewardVersion != LocalEconomy.TrackRewardVersion) return;
        int xp = RewardTrackRules.Current.MatchXp(match.Result, match.Turns, match.Conceded, match.RewardFacts, match.GrindTier);
        var track = GetOrCreateTrack(next);
        match.Track = new LocalTrackReceipt { XpBefore = track.Xp, XpGained = xp };
        if (xp > 0) SettleQuests(next, track, match, evidence);
        SettleLadderQuests(match);
        track.Xp = checked(track.Xp + match.Track.XpGained);
        PayBonusLevels(next, track, match.Track);
        if (match.Track.LevelCards.Count > 0) ReconcileCollectionAchievement(next);
    }

    private const int RewardsPerPage = 4;

    // The pages of the reward scroll after a match: the rewards from automatic bonus levels.
    internal static IReadOnlyList<TrackPage> PaidPages(LocalTrackReceipt receipt)
    {
        var pages = new List<TrackPage>();
        if (receipt == null) return pages;
        for (int i = 0; i < receipt.LevelCards.Count; i += RewardsPerPage)
            pages.Add(new TrackPage { Title = "Level Up!", Reward = CardsReward(receipt.LevelCards.Skip(i).Take(RewardsPerPage)) });
        if (receipt.LevelGold > 0) pages.Add(new TrackPage { Title = "Level Up!", Reward = new TrackReward { Gold = receipt.LevelGold } });
        return pages;
    }

    // The normal cards a match gave: the client's collection learns of them when its rewards are acknowledged.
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

    // Counts every copy ever received, as packs do: a card the player disenchanted does not come back. A Golden copy also counts as a normal one.
    private static int MissingCopies(LocalProfileData profile, SabberStoneCore.Model.Card card, int premium) => Math.Max(0, Playset(card.Id)
        - profile.PremiumCollection.Where(row => row.Id == card.Id && (premium == 0 || row.Premium == premium)).Sum(row => row.Acquired)
        - (premium == 0 ? AcquiredCount(profile, card.Id) : 0));

    // The card a level past the listed ones pays: one the player never had from the newest expansion, then one that lacks copies, then the
    // same in Golden. Null when both sets are complete. The Journal shows the same draw before the level is reached.
    private static SabberStoneCore.Model.Card BonusCard(LocalProfileData profile, string set, int level, out int premium)
    {
        var cards = FairPackRules.Eligible(set, FairPackRules.RuleVersion).OrderBy(card => card.Id, StringComparer.Ordinal).ToList();
        for (premium = 0; premium <= 1; premium++)
        {
            int quality = premium;
            var missing = cards.Where(card => MissingCopies(profile, card, quality) > 0).ToList();
            var never = missing.Where(card => MissingCopies(profile, card, quality) == Playset(card.Id)).ToList();
            if (never.Count > 0) missing = never;
            if (missing.Count > 0) return missing[FairPackRules.Roll((ulong)profile.PackSeed, level, "rewards-track-card", missing.Count)];
        }
        return null;
    }

    // The expansions in Standard, the newest first.
    private static IEnumerable<string> Expansions() => FairPackRules.PackTypes.Where(type => type != FairPackRules.Standard && type != FairPackRules.Classic && !FairPackRules.IsWildPackType(type))
        .OrderByDescending(type => type == FairPackRules.NewestSet).ThenByDescending(FairPackRules.NativeBoosterId);

    private TrackReward NextBonus(int level)
    {
        var card = BonusCard(data, FairPackRules.NewestSet, level, out int premium);
        return card == null ? null : new TrackReward { RandomCard = card.Rarity, RandomCardPremium = premium,
            Text = premium == 0 ? "A random card you are missing from the newest expansion" : "A random Golden card you are missing from the newest expansion" };
    }

    // Bonus levels pay automatically, including those held for a pack reveal.
    private static void PayBonusLevels(LocalProfileData next, LocalRewardTrack track, LocalTrackReceipt receipt)
    {
        var rules = RewardTrackRules.Current;
        string set = FairPackRules.NewestSet;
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
        var card = BonusCard(next, bonus.Set, bonus.Level, out int premium);
        var reward = new TrackReward { Gold = bonus.Gold };
        if (card != null)
        {
            var grant = new LocalCardCount { Id = card.Id, Premium = premium, Count = MissingCopies(next, card, premium) };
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

    // Pack acquisition is already recorded. Acknowledging the reveal now pays the bonus levels whose
    // collection changes had to wait.
    private static LocalTrackReceipt PayDeferredTrackBonuses(LocalProfileData next, out bool changed)
    {
        var paid = new LocalTrackReceipt();
        changed = PayDeferredTrackBonuses(next, next.RewardTrack, paid);
        if (paid.LevelCards.Count > 0) ReconcileCollectionAchievement(next);
        return paid;
    }

    // Pays a level once: the level is marked claimed in the same commit as its reward.
    internal bool ClaimTrackLevel(int level) => ClaimTrackLevel(level, out _);

    internal bool ClaimTrackLevel(int level, out TrackReward paid)
    {
        paid = null;
        var rules = RewardTrackRules.Current;
        var reward = level >= 1 && level <= rules.ListedLevels ? LevelReward(level) : null;
        var track = data.RewardTrack;
        if (reward == null || level > rules.LevelAt(track?.Xp ?? 0) || (track?.Claimed.Contains(level) == true || track?.DeferredBonuses.Any(bonus => bonus.Level == level) == true)) return false;
        var next = Snapshot();
        GetOrCreateTrack(next).Claimed.Add(level);
        ApplyTrackReward(next, reward);
        Commit(next);
        paid = reward;
        return true;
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

    private static TrackReward LevelReward(int level)
    {
        var reward = RewardTrackRules.Current.RewardAt(level);
        return reward.Packs == 0 ? reward : reward.WithPackType(PackTypeOf(reward.PackSet));
    }

    private static string PackTypeOf(int set) =>
        set == TrackReward.StandardPacks ? FairPackRules.Standard : Expansions().Skip(set - 1).FirstOrDefault() ?? FairPackRules.Standard;

    // Pays when the save already owns every item a level could give.
    private const int NothingLeftDust = 400;

    // The second row: what each level gives this save. An item the save already owns is replaced by one it does not, so the page never shows
    // a reward that is worth nothing.
    private SortedDictionary<int, TrackReward> CosmeticRow()
    {
        var rules = RewardTrackRules.Current;
        var row = new SortedDictionary<int, TrackReward>();
        foreach (int premium in new[] { 2, 3 })
        {
            var cards = FairPackRules.Eligible(FairPackRules.NewestSet, FairPackRules.RuleVersion)
                .Where(card => premium == 2 ? LocalCardPremium.HasDiamond(card.Id, LocalClassRewards.ActiveMeta) : LocalCardPremium.HasSignature(card.Id, LocalClassRewards.ActiveMeta))
                .OrderBy(card => card.Rarity).ThenBy(card => card.Id, StringComparer.Ordinal).Select(card => card.Id).ToList();
            foreach (var level in rules.CardLevels(cards, premium == 2).GroupBy(pair => pair.Key, pair => pair.Value))
                row[level.Key] = CosmeticCards(level, premium);
        }
        var claimed = (data.RewardTrack?.Cosmetics ?? new List<LocalTrackCosmetic>()).ToDictionary(item => item.Level);
        foreach (var item in claimed.Values) row[item.Level] = ClaimedCosmetic(item);
        var shop = LocalShop.Default.BonusCosmetics.OrderBy(product => product.Id, StringComparer.Ordinal).ToList();
        var skins = shop.Where(product => product.Kind == "HeroSkin").Select(product => product.HeroSkin).ToList();
        var backs = shop.Where(product => product.Kind == "CardBack").Select(product => product.CardBack.Value).ToList();
        var coins = LocalShop.Default.Products.Where(product => product.Kind == "Coin" && !product.verify).OrderBy(product => product.Coin.Value).Select(product => product.Coin.Value).ToList();
        var taken = new HashSet<(object, object)>();
        foreach (var item in claimed.Values)
        {
            if (item.HeroSkin != null) taken.Add((skins, item.HeroSkin));
            if (item.CardBack > 0) taken.Add((backs, item.CardBack));
            if (item.Coin > 0) taken.Add((coins, item.Coin));
        }
        T Free<T>(int level, T named, bool any, List<T> all, Func<T, bool> owned)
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
                // One of every class before a second of any.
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

    // Copies the save already has are paid as the dust they are worth: nobody can hold more than a deck can use.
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

    // Pays a level of the second row once. choice: the picked hero skin, where the level offers several.
    internal bool ClaimTrackCosmetic(int level, string choice = null) => ClaimTrackCosmetic(level, choice, null, out _);

    internal bool ClaimTrackCosmetic(int level, string choice, string expectedOffer, out TrackReward paid)
    {
        paid = null;
        var track = data.RewardTrack;
        if (track == null || data.PackRevealPending || level > RewardTrackRules.Current.LevelAt(track.Xp) || track.Cosmetics.Any(item => item.Level == level)
            || !CosmeticRow().TryGetValue(level, out var reward) || expectedOffer != null && expectedOffer != reward.Contents()
            || reward.SkinChoices.Count > 0 && !reward.SkinChoices.Contains(choice)) return false;
        var next = Snapshot();
        var given = new LocalTrackCosmetic { Level = level, HeroSkin = reward.SkinChoices.Count > 0 ? choice : reward.HeroSkin, CardBack = reward.CardBack, Coin = reward.Coin, Dust = reward.Dust, Cards = reward.Cards.Select(Copy).ToList() };
        next.RewardTrack.Cosmetics.Add(given);
        paid = ClaimedCosmetic(given);
        ApplyTrackReward(next, paid);
        if (paid.Cards.Count > 0) ReconcileCollectionAchievement(next);
        Commit(next);
        return true;
    }

    private static TrackReward ClaimedCosmetic(LocalTrackCosmetic given) => given.Cards.Count > 0
        ? CardsReward(given.Cards.Select(Copy), given.Dust)
        : new TrackReward { HeroSkin = given.HeroSkin, CardBack = given.CardBack, Coin = given.Coin, Dust = given.Dust };

    // More levels than one match can pass: the client keeps a record of each.
    private const int LevelsAhead = 499;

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
            // A text-only list has no icon to open the pending description.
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
            // Older receipts only have the total (CanDescribeQuestXp).
            || receipt.QuestXpAmounts == null || receipt.QuestXpAmounts.Count != 0 && (receipt.QuestXpAmounts.Count != receipt.Quests.Count
            || receipt.QuestXpAmounts.Any(amount => amount < 0) || receipt.QuestXpAmounts.Sum(amount => (long)amount) != receipt.QuestXp))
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
        QuestXp = receipt.QuestXp, Quests = receipt.Quests.ToList(), QuestXpAmounts = receipt.QuestXpAmounts?.ToList() ?? new List<int>()
    };
}
