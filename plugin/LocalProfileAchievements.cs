using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;

public sealed class LocalDuelsFightFacts
{
    public bool PlayedSignatureTreasure;
    public int DistinctActiveTreasuresPlayed;
    public bool PlayedForgedQuelDelar;
    public bool CastRodOfRoasting;
    public int MaxPlayerTurns;
}

public sealed partial class LocalProfile
{
    internal const int AchievementCollectionRosterVersion = 1;
    private static readonly string[] AchievementExpansionRosterKeys = {
        "EMERALD_DREAM", "THE_LOST_CITY", "TIME_TRAVEL", "CATACLYSM", "ESCAPEFROM_VIOLET_HOLD", "BE"
    };
    private static readonly string[] AchievementClasses = {
        "DEATHKNIGHT", "DEMONHUNTER", "DRUID", "HUNTER", "MAGE", "PALADIN",
        "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR"
    };

    private static LocalAchievementState NewAchievementState() => new LocalAchievementState {
        CatalogVersion = LocalAchievementCatalog.Version,
        Career = new LocalAchievementCareer {
            ClassWins = AchievementClasses.Select(hero => new LocalAchievementClassWins { Hero = hero }).ToList()
        }
    };

    internal LocalAchievementPendingContext AchievementContextFor(LocalDeck deck, bool personal,
        string npcId, double npcRating, string npcBand, IEnumerable<LocalDeckCard> premiumEntries = null, IEnumerable<LocalSideboard> premiumSideboards = null, bool ownedCardsOnly = false)
    {
        if (deck == null) throw new ArgumentNullException(nameof(deck));
        var owned = new HashSet<string>(RealOwnedCollection(data).Where(row => row.Value > 0)
            .Select(row => LocalCardCatalog.CopyGroup(row.Key)), StringComparer.Ordinal);
        var main = AchievementCards(deck.CardIds, premiumEntries);
        // Arena (owner 2026-11-15, owned cards only): the frozen deck lists only cards the player owned in the real collection (normal or
        // premium copies, no loaners) when the match started, so mastery never counts a drafted card the player does not own. Arena records
        // feed mastery only. Arena feats read the settled run instead. Earlier Arena records froze the whole deck and stay valid (shape only).
        if (ownedCardsOnly)
            main = main.Where(row => owned.Contains(LocalCardCatalog.CopyGroup(row.BaseCardId))).ToList();
        return new LocalAchievementPendingContext {
            EligibleWorldMatch = true,
            PersonalDeck = personal,
            StartingHero = deck.Hero,
            StartingHeroClass = Cards.FromId(deck.Hero).Class.ToString(),
            MainDeck = main,
            Sideboards = AchievementCards(deck.Sideboards.SelectMany(row => row.Value), premiumSideboards?.SelectMany(row => row.CardEntries)),
            CraftedAndOwnedBaseCardIds = data.Achievements.Career.CraftedBaseCardIds
                .Where(owned.Contains).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList(),
            QueuedNpcId = npcId,
            QueuedNpcRating = npcRating,
            QueuedNpcBand = npcBand
        };
    }

    private static List<LocalAchievementDeckCard> AchievementCards(IEnumerable<string> ids, IEnumerable<LocalDeckCard> premiumEntries = null)
    {
        var versions = (premiumEntries ?? Enumerable.Empty<LocalDeckCard>()).GroupBy(row => row.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new Queue<int>(group.Select(row => row.Premium)), StringComparer.Ordinal);
        return (ids ?? Enumerable.Empty<string>()).Select(id => {
            var card = AchievementCard(Cards.FromId(id), 1);
            card.Premium = versions.TryGetValue(id, out var entries) && entries.Count > 0 ? entries.Dequeue() : 0;
            return card;
        }).GroupBy(AchievementCardTuple, StringComparer.Ordinal)
            .Select(group => { var row = group.First(); row.Copies = group.Count(); return row; })
            .OrderBy(AchievementCardTuple, StringComparer.Ordinal).ToList();
    }

    private static LocalAchievementDeckCard AchievementCard(EngineCard card, int copies) => new LocalAchievementDeckCard {
        BaseCardId = card.Id, Copies = copies, CardType = card.Type.ToString(),
        CardClass = card.Class.ToString(), BaseCost = card.Cost, Rarity = card.Rarity.ToString(), CardSet = card.Set.ToString()
    };

    private static string AchievementCardTuple(LocalAchievementDeckCard row) => string.Join("\u001F", new[] {
        row.BaseCardId, row.CardType, row.CardClass, row.BaseCost.ToString(CultureInfo.InvariantCulture), row.Rarity, row.CardSet
    }) + (row.Premium == 0 ? "" : "\u001F" + row.Premium);

    private static void SettleAchievements(LocalProfileData next, LocalMatchRecord match, LocalAchievementMatchEvidence evidence)
    {
        var pending = match.AchievementContext;
        // Draft feats read the settled run. Ordinary constructed achievements never see a drafted deck.
        if (ArenaRules.IsArena(match.Mode)) {
            match.AchievementEvidenceFingerprint = evidence?.Fingerprint;
            GrantArenaFeats(next, match);
            return;
        }
        if (pending == null) {
            if (evidence != null) throw new InvalidOperationException("Ineligible match supplied achievement evidence.");
            return;
        }
        if (evidence == null || !evidence.Available || string.IsNullOrEmpty(evidence.Fingerprint)
            || pending.MatchId != match.Id || evidence.MatchId != match.Id || evidence.Result != match.Result
            || evidence.StartingHero != pending.StartingHero || evidence.OpponentNpcId != pending.QueuedNpcId
            || evidence.OpponentBand != pending.QueuedNpcBand || evidence.PlayerConceded != match.Conceded
            || evidence.OpponentConceded != (match.NpcConceded == true)
            || evidence.ContextBinding != LocalAchievementContextBinding.Create(pending)
            || !ValidFingerprint(evidence.SourceFingerprint)
            || evidence.Fingerprint != LocalAchievementFingerprint.Create(evidence.ContextBinding, evidence.SourceFingerprint,
                evidence.Result, evidence.StartingHero, evidence.OpponentNpcId, evidence.OpponentBand,
                evidence.PlayerConceded, evidence.OpponentConceded, evidence.NaturalDraw))
            throw new InvalidOperationException("Achievement evidence does not match the pending match.");
        // Linked achievements are awarded only by the match that earned the tier receipt. Fresh V14 has no catch-up.
        var milestoneIds = (match.TierRewards ?? new List<LocalTierReward>()).Select(row => row.MilestoneId);
        var ledger = new LocalAchievementLedgerContext(next.Achievements.Career.CompletedExpansion,
            next.Achievements.Career.CompletedExpansionCatalogVersion, milestoneIds, next.MasteryGrants, match.Turns);
        var evaluation = LocalAchievementEvaluator.Evaluate(pending, evidence, next.Achievements.Career,
            next.Achievements.Unlocks.Select(row => row.Id).ToArray(), ledger);
        ApplyCareer(next.Achievements.Career, evaluation.CareerDelta);
        foreach (var candidate in evaluation.Earned)
        {
            var definition = LocalAchievementCatalog.Get(candidate.Id);
            string provenance = definition.Reward.LinkedMilestoneId == null ? "Match" : "Ladder";
            if (provenance == "Ladder" && !(match.TierRewards ?? new List<LocalTierReward>())
                .Any(row => row.MilestoneId == definition.Reward.LinkedMilestoneId))
                throw new InvalidOperationException("Linked achievement lacks this match's milestone receipt.");
            ApplyAchievementGrant(next, candidate.Id, provenance, match, Witness(candidate.Witness));
        }
        if (match.AchievementGrants.Count > 0) next.PendingAchievementToastMatchIds.Add(match.Id);
        match.AchievementEvidenceFingerprint = evidence.Fingerprint;
    }

    private static void ApplyCareer(LocalAchievementCareer career, LocalAchievementCareerDelta delta)
    {
        career.EligibleWins = Math.Min(100, checked(career.EligibleWins + delta.EligibleWins));
        if (delta.WinningHeroClass != null)
        {
            var row = career.ClassWins.Single(item => item.Hero == delta.WinningHeroClass);
            row.Wins = Math.Min(10, checked(row.Wins + 1));
        }
        career.PlayedCollectibleBaseCardIds = career.PlayedCollectibleBaseCardIds
            .Concat(delta.PlayedCollectibleBaseCardIds).Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal).Take(250).ToList();
        career.CreditedEnemyMinionDeaths = Math.Min(1000, checked(career.CreditedEnemyMinionDeaths + delta.CreditedEnemyMinionDeaths));
        if (delta.DefeatedNpcId != null) career.DefeatedNpcIds = career.DefeatedNpcIds.Concat(new[] { delta.DefeatedNpcId })
            .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).Take(25).ToList();
    }

    private static void GrantArenaFeats(LocalProfileData next, LocalMatchRecord match)
    {
        var run = next.FindArenaRun(match.ArenaRunId);
        if (run == null || run.Mode != match.ArenaMode || run.Wins != match.ArenaWins || run.Losses != match.ArenaLosses
            || match.AchievementContext == null || match.Result != "Won" || match.Conceded || match.DebugScenario) return;
        void Earn(string id, string cardId = null) {
            var witness = new LocalAchievementWitnessRecord { Kind = "Career", Value = match.ArenaWins, Identity = cardId };
            if (EligibleArenaFeat(id, match, witness, run))
                ApplyAchievementGrant(next, id, "Match", match, witness);
        }
        if (run.Mode == ArenaMode.Regular) {
            if (match.ArenaWins == 3) {
                string cardId = run.Deck.GroupBy(id => id, StringComparer.Ordinal).FirstOrDefault(group => group.Count() >= 3)?.Key;
                Earn("arena-regular-three-of-a-kind", cardId);
            }
            Earn("arena-regular-house-money");
            Earn("arena-regular-big-game-hunter");
        } else if (run.Mode == ArenaMode.Classic) {
            if (match.ArenaWins == 7) {
                // Preserve the draft's card identities after the chest clears the run. Mastery tracks only owned copies.
                var witness = new LocalAchievementWitnessRecord { Kind = "Career", Value = 7, BaseCardIds = ClassicDraftIds(run) };
                const string id = "arena-classic-old-school";
                if (EligibleArenaFeat(id, match, witness, run))
                    ApplyAchievementGrant(next, id, "Match", match, witness);
            }
            Earn("arena-classic-like-the-wind");
            Earn("arena-classic-flawless");
        } else if (run.Mode == ArenaMode.Underground) {
            Earn("arena-underground-second-wind", match.ArenaPlayableRedraftCardId);
            Earn("arena-underground-into-the-deep");
            Earn("arena-underground-out-of-reach");
        }
        if (match.AchievementGrants.Count != 0) next.PendingAchievementToastMatchIds.Add(match.Id);
    }

    private static List<string> ClassicDraftIds(ArenaRun run) =>
        run.Deck.Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();

    private static bool ValidClassicDraftWitness(LocalAchievementWitnessRecord witness) =>
        witness.Value == 7 && witness.Identity == null && witness.BaseCardIds.Count > 0
        && ValidSortedIds(witness.BaseCardIds, DraftRules.For(ArenaMode.Classic).DeckSize,
            id => LocalDecks.ClassicLedger.Value.TryGetValue(id, out var card) && card.Rarity != Rarity.LEGENDARY);

    private static bool EligibleArenaFeat(string id, LocalMatchRecord match, LocalAchievementWitnessRecord witness, ArenaRun run)
    {
        if (!ArenaRules.IsArena(match.Mode) || match.ArenaOrphaned
            || match.AchievementContext == null || match.Result != "Won" || match.Conceded || match.DebugScenario
            || witness.Value != match.ArenaWins) return false;
        switch (id) {
            case "arena-regular-three-of-a-kind":
                // The witness preserves the qualifying card after the chest is claimed and the draft is removed.
                return match.ArenaMode == ArenaMode.Regular && match.ArenaWins == 3 && ValidAchievementCardId(witness.Identity)
                    && (run == null || run.Deck.Count(card => card == witness.Identity) >= 3);
            case "arena-regular-house-money":
                return match.ArenaMode == ArenaMode.Regular && match.ArenaWins == 5 && witness.Identity == null;
            case "arena-regular-big-game-hunter":
                return match.ArenaMode == ArenaMode.Regular && match.ArenaWins == 5 && match.ArenaLosses == 0 && witness.Identity == null;
            case "arena-classic-old-school":
                return match.ArenaMode == ArenaMode.Classic && ValidClassicDraftWitness(witness)
                    && (run == null || ClassicDraftIds(run).SequenceEqual(witness.BaseCardIds));
            case "arena-classic-like-the-wind":
                return match.ArenaMode == ArenaMode.Classic && match.ArenaWins == 12 && witness.Identity == null;
            case "arena-classic-flawless":
                return match.ArenaMode == ArenaMode.Classic && match.ArenaWins == 12 && match.ArenaLosses == 0 && witness.Identity == null;
            case "arena-underground-second-wind":
                // Later edits can replace this card, and the mastery deck contains only owned cards.
                return match.ArenaMode == ArenaMode.Underground && match.ArenaLosses > 0 && ValidAchievementCardId(witness.Identity)
                    && match.ArenaPlayableRedraftCardId == witness.Identity
                    && (run == null || run.RedraftPicks.Take(match.ArenaLosses * ArenaRun.ExtraPicks)
                        .Any(pick => pick.Offers[pick.Index] == witness.Identity));
            case "arena-underground-into-the-deep":
                return match.ArenaMode == ArenaMode.Underground && match.ArenaWins == 12 && witness.Identity == null;
            case "arena-underground-out-of-reach":
                return match.ArenaMode == ArenaMode.Underground && match.ArenaWins == 12 && match.ArenaLosses == 0 && witness.Identity == null;
            default:
                return false;
        }
    }

    private static bool ApplyAchievementGrant(LocalProfileData next, string id, string provenance,
        LocalMatchRecord match, LocalAchievementWitnessRecord witness, bool payImmediately = false)
    {
        if (next.Achievements.Unlocks.Any(row => row.Id == id)) return false;
        var receipt = LocalAchievementGrantReceipt.FromCatalog(id);
        bool unpaid = !payImmediately && provenance != "Creation" && (match == null || match.RewardVersion == LocalEconomy.TrackRewardVersion)
            && (receipt.Gold > 0 || receipt.Dust > 0 || receipt.StandardPacks > 0 || receipt.ExpansionPacks > 0);
        if (!unpaid) PayFeat(next, receipt);
        if (receipt.CardBackId > 0 && !next.OwnedCardBacks.Contains(receipt.CardBackId)) next.OwnedCardBacks.Add(receipt.CardBackId);
        if (receipt.HeroSkinId != null) GrantHeroSkin(next, receipt.HeroSkinId);
        next.Achievements.Unlocks.Add(new LocalAchievementUnlock { Id = id, CatalogVersion = LocalAchievementCatalog.Version,
            UnlockedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture), MatchId = match?.Id,
            Provenance = provenance, Witness = witness, Unclaimed = provenance != "Creation", Unpaid = unpaid });
        next.Achievements.Grants.Add(Copy(receipt));
        if (match != null) match.AchievementGrants.Add(Copy(receipt));
        return true;
    }

    private static void PayFeat(LocalProfileData next, LocalAchievementGrantReceipt receipt)
    {
        next.GoldBalance = checked(next.GoldBalance + receipt.Gold);
        next.DustBalance = checked(next.DustBalance + receipt.Dust);
        if (receipt.StandardPacks > 0) AddPacks(next, FairPackRules.Standard, receipt.StandardPacks);
        if (receipt.ExpansionPacks > 0 && !string.IsNullOrEmpty(receipt.ExpansionPackType))
            AddPacks(next, receipt.ExpansionPackType, receipt.ExpansionPacks);
    }

    internal static void TrackCraftedAchievementCards(LocalProfileData next, IEnumerable<string> cardIds)
    {
        if (next.Achievements.Unlocks.Any(row => row.Id == "made-to-measure")) return;
        next.Achievements.Career.CraftedBaseCardIds = next.Achievements.Career.CraftedBaseCardIds
            .Concat(cardIds.Select(LocalCardCatalog.CopyGroup)).Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal).Take(MaximumRecords).ToList();
    }

    // Creation cheats start with what their state already accomplishes: granted with normal rewards in the creation
    // transaction, without a toast (the browser shows them unlocked). Everything else is earned normally.
    private static void GrantCreationAchievements(LocalProfileData next, ProfileOptions options)
    {
        if (options.StartLegendOne)
        {
            var milestones = new HashSet<string>(next.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId), StringComparer.Ordinal);
            foreach (var definition in LocalAchievementCatalog.All.Where(row => row.Reward.LinkedMilestoneId != null
                && milestones.Contains(row.Reward.LinkedMilestoneId)))
                ApplyAchievementGrant(next, definition.Id, "Creation", null, new LocalAchievementWitnessRecord {
                    Kind = "Career", Value = 1, Identity = definition.Reward.LinkedMilestoneId });
        }
        // Sandbox All decks grants what buying the decks would (Purchase reconciles the collection achievement too); like
        // All cards, a satisfied collection achievement is granted silently at creation.
        if (options.AllCards || options.AllDecks)
        {
            ReconcileCollectionAchievement(next, creation: true);
        }
    }

    internal sealed class CollectionAchievementTracker
    {
        private readonly Dictionary<string, int> owned;
        private readonly Dictionary<string, List<(int Roster, int Required)>> watchers;
        private readonly int[] missing;
        internal bool Done { get; private set; }

        internal CollectionAchievementTracker(LocalProfileData profile)
        {
            if (profile.Achievements.Unlocks.Any(row => row.Id == "the-complete-works"))
            {
                Done = true;
                return;
            }
            var rosters = ExpansionRosters();
            owned = RealOwnedCollection(profile);
            watchers = new Dictionary<string, List<(int, int)>>(StringComparer.Ordinal);
            missing = new int[rosters.Count];
            int index = 0;
            foreach (var roster in rosters)
            {
                foreach (var card in roster.Value)
                {
                    string group = LocalCardCatalog.CopyGroup(card.Id);
                    int required = Playset(card.Id);
                    if (owned.TryGetValue(group, out int count) && count >= required) continue;
                    missing[index]++;
                    if (!watchers.TryGetValue(group, out var list))
                    {
                        list = new List<(int, int)>();
                        watchers[group] = list;
                    }
                    list.Add((index, required));
                }
                if (missing[index] == 0)
                {
                    // Already satisfied before this batch started.
                    ReconcileCollectionAchievement(profile);
                    Done = true;
                    return;
                }
                index++;
            }
        }

        internal void OnPackDrawn(LocalProfileData next, IEnumerable<LocalPackCard> drawn)
        {
            if (Done || drawn == null) return;
            bool completed = false;
            foreach (var card in drawn)
            {
                if (card?.Id == null) continue;
                string group = LocalCardCatalog.CopyGroup(card.Id);
                int before = owned.TryGetValue(group, out int count) ? count : 0;
                int after = checked(before + 1);
                owned[group] = after;
                if (!watchers.TryGetValue(group, out var list)) continue;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var (roster, required) = list[i];
                    if (after < required) continue;
                    list.RemoveAt(i);
                    if (--missing[roster] == 0) completed = true;
                }
            }
            if (!completed) return;
            ReconcileCollectionAchievement(next);
            Done = true;
        }
    }

    internal static void ReconcileCollectionAchievement(LocalProfileData next, bool creation = false, bool legacyPayment = false)
    {
        if (next.Achievements.Unlocks.Any(row => row.Id == "the-complete-works")) return;
        var owned = RealOwnedCollection(next);
        foreach (var roster in ExpansionRosters())
        {
            if (!roster.Value.All(card => owned.TryGetValue(LocalCardCatalog.CopyGroup(card.Id), out int count)
                && count >= Playset(card.Id))) continue;
            next.Achievements.Career.CompletedExpansion = roster.Key;
            next.Achievements.Career.CompletedExpansionCatalogVersion = AchievementCollectionRosterVersion;
            var witness = new LocalAchievementWitnessRecord { Kind = "Career", Value = AchievementCollectionRosterVersion, Identity = roster.Key };
            if (ApplyAchievementGrant(next, "the-complete-works", "Collection", null, witness, creation || legacyPayment))
            {
                if (creation)
                    next.Achievements.Unlocks.Single(row => row.Id == "the-complete-works").Unclaimed = false;
                else next.PendingNonMatchAchievementNoticeId = "the-complete-works";
            }
            return;
        }
    }

    // A paused run mode (its definition says enabled: false) is hidden and inert: its slot and feat rows stay in the save
    // unchanged, but nothing backfills, counts, shows, notices or claims its feats until it is on again. The plugin answers
    // from RunCatalog (LocalProfileRuns.cs); a build that compiles no run modes pauses none.
    static partial void QueryRunModePaused(string mode, ref bool paused);

    internal static bool RunModePaused(string mode)
    {
        bool paused = false;
        QueryRunModePaused(mode, ref paused);
        return paused;
    }

    internal static bool RunFeatHidden(string id)
    {
        if (DungeonRunAchievements.IsFeat(id)) return RunModePaused(DungeonRunAchievements.Mode);
        if (MonsterHuntAchievements.IsFeat(id)) return RunModePaused(MonsterHuntAchievements.Mode);
        if (DalaranHeistAchievements.IsFeat(id)) return RunModePaused(DalaranHeistAchievements.Mode);
        if (TombsOfTerrorAchievements.IsFeat(id)) return RunModePaused(TombsOfTerrorAchievements.Mode);
        if (!SoloBrawlAchievements.IsFeat(id)) return false;
        if (SoloBrawlAchievements.ModeForFeat(id) is string brawlMode) return RunModePaused(brawlMode);
        return SoloBrawlAchievements.Brawls.All(brawl => RunModePaused(brawl.Mode));
    }

    private static void ApplyAdventureFeatConsumables(LocalProfileData profile, LocalAchievementReward reward)
    {
        if (profile == null || reward == null) return;
        if (reward.Gold > 0 && profile.GoldBalance >= 0)
            profile.GoldBalance += Math.Min(reward.Gold, int.MaxValue - profile.GoldBalance);
        if (reward.Dust > 0 && profile.DustBalance >= 0)
            profile.DustBalance += Math.Min((long)reward.Dust, long.MaxValue - profile.DustBalance);
        if (profile.UnopenedPacks == null || profile.UnopenedPacks.Any(row => row == null || row.Count < 0)) return;
        long totalPacks = profile.UnopenedPacks.Sum(row => row == null ? 0L : Math.Max(0L, (long)row.Count));
        void GrantPacks(string packType, int count)
        {
            if (count <= 0) return;
            int grant = (int)Math.Min(count, Math.Max(0L, 1000000L - totalPacks));
            if (grant <= 0) return;
            AddPacks(profile, packType, grant);
            totalPacks += grant;
        }
        if (reward.StandardPacks > 0) GrantPacks(FairPackRules.Standard, reward.StandardPacks);
        if (reward.ExpansionPacks > 0 && !string.IsNullOrEmpty(reward.ExpansionPackType))
            GrantPacks(reward.ExpansionPackType, reward.ExpansionPacks);
    }

    private static void ApplyAdventureFeatRewards(LocalProfileData next, string id)
    {
        var reward = LocalAchievementCatalog.Get(id)?.Reward;
        if (reward == null) return;
        ApplyAdventureFeatConsumables(next, reward);
        if (reward.CardBackId > 0 && !next.OwnedCardBacks.Contains(reward.CardBackId)) next.OwnedCardBacks.Add(reward.CardBackId);
        if (reward.HeroSkinId != null) GrantHeroSkin(next, reward.HeroSkinId);
    }

    // V27-V30 saves lack per-chapter, per-loadout, and per-counter debug markers; preserve progress proven by a clean
    // retained won run or clean per-class tallies (and evaluate Tombs even with zero debug runs to catch synthetic unlocks).
    private static void MigrateRunDebugProvenance(LocalProfileData profile)
    {
        if (profile?.Runs == null) return;
        foreach (var slot in profile.Runs)
        {
            if (slot == null || (slot.Definition != DalaranHeistAchievements.Mode && slot.Definition != TombsOfTerrorAchievements.Mode))
                continue;
            bool isTombs = slot.Definition == TombsOfTerrorAchievements.Mode;
            bool hasDebugRuns = slot.Wins?.Any(w => w != null && w.DebugRuns > 0) == true;
            if (!hasDebugRuns && !isTombs) continue;
            var winsByClass = new Dictionary<string, (long Runs, long DebugRuns)>(StringComparer.Ordinal);
            if (slot.Wins != null)
            {
                foreach (var w in slot.Wins)
                {
                    if (w == null || string.IsNullOrEmpty(w.Class)) continue;
                    long runs = Math.Max(0, w.Runs);
                    long dbg = Math.Max(0, w.DebugRuns);
                    if (winsByClass.TryGetValue(w.Class, out var existing))
                        winsByClass[w.Class] = (existing.Runs + runs, existing.DebugRuns + dbg);
                    else
                        winsByClass[w.Class] = (runs, dbg);
                }
            }
            string HeroClass(string heroId)
            {
                if (heroId == null) return null;
                if (slot.Definition == DalaranHeistAchievements.Mode)
                    return DalaranHeistAchievements.Heroes.FirstOrDefault(h => string.Equals(h.HeroSkin, heroId, StringComparison.Ordinal)).Class;
                if (isTombs)
                    return TombsOfTerrorAchievements.Explorers.FirstOrDefault(e => string.Equals(e.HeroId, heroId, StringComparison.Ordinal)).Class;
                return null;
            }
            var cleanRun = slot.Run != null && !slot.Run.DebugRun && slot.Run.Status == "Won" ? slot.Run : null;
            bool cleanNonFinale = cleanRun != null
                && (!isTombs || !string.Equals(cleanRun.ChapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal));
            long debugFinaleRuns = (isTombs && slot.Run != null && slot.Run.DebugRun && slot.Run.Status == "Won"
                && string.Equals(slot.Run.Class, "MAGE", StringComparison.Ordinal)
                && string.Equals(slot.Run.ChapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal)) ? 1L : 0L;
            long debugNonFinaleMageRuns = (isTombs && slot.Run != null && slot.Run.DebugRun && slot.Run.Status == "Won"
                && string.Equals(slot.Run.Class, "MAGE", StringComparison.Ordinal)
                && !string.Equals(slot.Run.ChapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal)) ? 1L : 0L;
            long cleanFinaleRuns = (isTombs && cleanRun != null
                && string.Equals(cleanRun.Class, "MAGE", StringComparison.Ordinal)
                && string.Equals(cleanRun.ChapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal)) ? 1L : 0L;
            bool IsClassProvenLoadout(LocalRunClearLoadout loadout, string chapterId)
            {
                if (isTombs && string.Equals(chapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal)
                    && string.Equals(loadout?.HeroId, "ULDA_Explorers", StringComparison.Ordinal))
                    return winsByClass.TryGetValue("MAGE", out var mw) && mw.Runs > mw.DebugRuns
                        && Math.Max(0L, mw.DebugRuns - debugNonFinaleMageRuns) == 0;
                string cls = HeroClass(loadout?.HeroId);
                if (cls == null || !winsByClass.TryGetValue(cls, out var cw) || cw.Runs <= cw.DebugRuns)
                    return false;
                long effectiveDebug = (isTombs && string.Equals(cls, "MAGE", StringComparison.Ordinal))
                    ? Math.Max(0L, cw.DebugRuns - debugFinaleRuns) : cw.DebugRuns;
                if (effectiveDebug != 0) return false;
                if (isTombs)
                    return cw.Runs < 10 || !string.IsNullOrEmpty(loadout.HeroPowerId);
                return true;
            }
            var provenNonFinaleChapters = new Dictionary<string, int>(StringComparer.Ordinal);
            bool hasSyntheticRenoLoadout = false;
            bool anyRenoNonFinaleLoadout = false;
            int realRenoNonFinaleChapters = 0;
            bool unlockAllPossible = isTombs
                && TombsOfTerrorAchievements.Explorers.All(e => winsByClass.TryGetValue(e.Class, out var ew) && ew.Runs >= 10)
                && TombsOfTerrorAchievements.PlagueLords.All(l => slot.ChapterProgress != null
                    && slot.ChapterProgress.Any(p => p != null && p.Cleared && string.Equals(p.ChapterId, l.ChapterId, StringComparison.Ordinal)));
            if (slot.ChapterProgress != null)
            {
                foreach (var row in slot.ChapterProgress)
                {
                    if (row == null || !row.Cleared) continue;
                    bool isFinale = isTombs && string.Equals(row.ChapterId, TombsOfTerrorAchievements.FinaleChapter, StringComparison.Ordinal);
                    bool provenByCleanRun = cleanRun != null && string.Equals(row.ChapterId, cleanRun.ChapterId, StringComparison.Ordinal);
                    bool anyProvenLoadout = false;
                    bool chapterHasRealReno = false;
                    HashSet<string> chapterProvenHeroes = null;
                    if (row.ClearLoadouts != null)
                    {
                        foreach (var loadout in row.ClearLoadouts)
                        {
                            if (loadout == null) continue;
                            if (isTombs && !isFinale && string.Equals(loadout.HeroId, "ULDA_Reno", StringComparison.Ordinal))
                            {
                                if (winsByClass.TryGetValue("MAGE", out var mw) && mw.Runs >= 10 && string.IsNullOrEmpty(loadout.HeroPowerId))
                                    hasSyntheticRenoLoadout = true;
                                else
                                {
                                    anyRenoNonFinaleLoadout = true;
                                    chapterHasRealReno = true;
                                }
                            }
                            bool provenLoadout = (provenByCleanRun
                                    && string.Equals(cleanRun.Hero, loadout.HeroId, StringComparison.Ordinal)
                                    && string.Equals(cleanRun.SelectedHeroPowerId, loadout.HeroPowerId, StringComparison.Ordinal)
                                    && string.Equals(cleanRun.StarterDeckId, loadout.StarterDeckId, StringComparison.Ordinal)
                                    && string.Equals(cleanRun.SignatureTreasureId, loadout.SignatureTreasureId, StringComparison.Ordinal))
                                || IsClassProvenLoadout(loadout, row.ChapterId);
                            if (!provenLoadout)
                            {
                                loadout.DebugClear = true;
                            }
                            else
                            {
                                anyProvenLoadout = true;
                                if (isTombs && !isFinale && HeroClass(loadout.HeroId) != null)
                                {
                                    chapterProvenHeroes ??= new HashSet<string>(StringComparer.Ordinal);
                                    if (chapterProvenHeroes.Add(loadout.HeroId))
                                        provenNonFinaleChapters[loadout.HeroId] = provenNonFinaleChapters.TryGetValue(loadout.HeroId, out int n) ? n + 1 : 1;
                                }
                            }
                        }
                    }
                    if (chapterHasRealReno) realRenoNonFinaleChapters++;
                    if (hasDebugRuns && !provenByCleanRun && !anyProvenLoadout) row.DebugCleared = true;
                }
            }
            if (slot.Counters != null)
            {
                foreach (var counter in slot.Counters)
                {
                    if (counter == null || counter.Value <= 0 || !string.Equals(counter.CounterId, "chapter-clears", StringComparison.Ordinal))
                        continue;
                    long proven = cleanNonFinale && string.Equals(counter.HeroId, cleanRun.Hero, StringComparison.Ordinal) ? 1L : 0L;
                    string cls = HeroClass(counter.HeroId);
                    if (cls != null && winsByClass.TryGetValue(cls, out var cw))
                    {
                        if (isTombs && !string.Equals(cls, "MAGE", StringComparison.Ordinal))
                        {
                            long cleanClassRuns = Math.Max(0L, cw.Runs - cw.DebugRuns);
                            proven = Math.Max(proven, Math.Min(counter.Value, cleanClassRuns));
                        }
                        else if (isTombs && string.Equals(cls, "MAGE", StringComparison.Ordinal))
                        {
                            long cleanMageRuns = Math.Max(0L, cw.Runs - cw.DebugRuns);
                            long maxCleanReno = Math.Max(0L, cleanMageRuns - cleanFinaleRuns);
                            long unattributedMageDebug = Math.Max(0L, cw.DebugRuns - debugFinaleRuns);
                            provenNonFinaleChapters.TryGetValue(counter.HeroId, out int provenRenoChapters);
                            if (hasSyntheticRenoLoadout || (unlockAllPossible && realRenoNonFinaleChapters >= 4 && provenRenoChapters == 0) || !anyRenoNonFinaleLoadout)
                            {
                                proven = Math.Max(proven, Math.Min(counter.Value, Math.Min(maxCleanReno, (long)provenRenoChapters)));
                            }
                            else
                            {
                                long counterLowerBound = Math.Max(0L, counter.Value - unattributedMageDebug);
                                proven = Math.Max(proven, Math.Min(counter.Value, Math.Min(maxCleanReno, counterLowerBound)));
                            }
                        }
                        else if (cw.DebugRuns == 0 && cw.Runs > 0)
                        {
                            proven = Math.Max(proven, Math.Min(counter.Value, cw.Runs));
                        }
                    }
                    counter.DebugValue = Math.Max(counter.DebugValue, Math.Max(0L, counter.Value - proven));
                }
            }
        }
    }

    // Grants newly attached consumable rewards (gold, dust, packs) once on V27-V30 -> V31 upgrade for feats that were
    // already unlocked before V31. Cosmetics remain handled by BackfillAdventureFeatCosmetics so paused deferral holds.
    private static void BackfillLegacyAdventureConsumables(LocalProfileData profile)
    {
        if (profile == null) return;
        void Apply(string featId)
        {
            if (featId == null) return;
            ApplyAdventureFeatConsumables(profile, LocalAchievementCatalog.Get(featId)?.Reward);
        }
        foreach (var row in profile.DungeonRunFeatUnlocks ?? Enumerable.Empty<LocalDungeonRunFeatUnlock>()) Apply(row?.Id);
        foreach (var row in profile.MonsterHuntFeatUnlocks ?? Enumerable.Empty<LocalMonsterHuntFeatUnlock>()) Apply(row?.Id);
        foreach (var row in profile.SoloBrawlFeatUnlocks ?? Enumerable.Empty<LocalSoloBrawlFeatUnlock>()) Apply(row?.Id);
    }

    private static void GrantRunFeats(LocalProfileData next, LocalRunSlot slot)
    {
        if (slot == null) return;
        if (slot.Definition == DungeonRunAchievements.Mode)
            GrantDungeonRunFeats(next, UnclaimedDungeonRunFeats(next, slot));
        else if (slot.Definition == MonsterHuntAchievements.Mode)
            GrantMonsterHuntFeats(next, UnclaimedMonsterHuntFeats(next, slot));
        else if (SoloBrawlAchievements.IsMode(slot.Definition))
            GrantSoloBrawlFeats(next, UnclaimedSoloBrawlFeats(next));
        else if (slot.Definition == DalaranHeistAchievements.Mode)
        {
            var normal = next.Runs.FirstOrDefault(row => row.Definition == DalaranHeistAchievements.Mode && row.Difficulty == RunDifficulty.Normal);
            var heroic = next.Runs.FirstOrDefault(row => row.Definition == DalaranHeistAchievements.Mode && row.Difficulty == RunDifficulty.Heroic);
            GrantDalaranHeistFeats(next, UnclaimedDalaranHeistFeats(next, normal, heroic));
        }
        else if (slot.Definition == TombsOfTerrorAchievements.Mode)
        {
            var normal = next.Runs.FirstOrDefault(row => row.Definition == TombsOfTerrorAchievements.Mode && row.Difficulty == RunDifficulty.Normal);
            var heroic = next.Runs.FirstOrDefault(row => row.Definition == TombsOfTerrorAchievements.Mode && row.Difficulty == RunDifficulty.Heroic);
            GrantTombsOfTerrorFeats(next, UnclaimedTombsOfTerrorFeats(next, normal, heroic));
        }
        else if (slot.Definition == DuelsAchievements.Mode)
            GrantDuelsFeats(next, UnclaimedDuelsFeats(next, slot));
    }

    private void BackfillRunFeats()
    {
        LocalRunSlot FeatSlot(string mode, RunDifficulty difficulty = RunDifficulty.Normal) =>
            data.Runs.FirstOrDefault(row => row.Definition == mode && row.Difficulty == difficulty) is LocalRunSlot slot && !RunModePaused(mode) ? slot : null;
        var dungeon = FeatSlot(DungeonRunAchievements.Mode);
        var hunt = FeatSlot(MonsterHuntAchievements.Mode);
        var dalaranNormal = FeatSlot(DalaranHeistAchievements.Mode, RunDifficulty.Normal);
        var dalaranHeroic = FeatSlot(DalaranHeistAchievements.Mode, RunDifficulty.Heroic);
        var tombsNormal = FeatSlot(TombsOfTerrorAchievements.Mode, RunDifficulty.Normal);
        var tombsHeroic = FeatSlot(TombsOfTerrorAchievements.Mode, RunDifficulty.Heroic);
        var duels = data.Runs.FirstOrDefault(row => row.Definition == DuelsAchievements.Mode);
        bool needsDuelsHpSeed = duels?.Run != null && !duels.Run.DebugRun && duels.Run.BossesDefeated > 0
            && !string.IsNullOrEmpty(duels.Run.Hero) && !string.IsNullOrEmpty(duels.Run.HeroPower)
            && !duels.Counters.Any(c => c != null && string.Equals(c.HeroId, duels.Run.Hero, StringComparison.Ordinal)
                && string.Equals(c.CounterId, DuelsAchievements.HeroPowerCounterKey(duels.Run.HeroPower), StringComparison.Ordinal)
                && c.Value - c.DebugValue > 0);
        var dungeonIds = UnclaimedDungeonRunFeats(data, dungeon);
        var huntIds = UnclaimedMonsterHuntFeats(data, hunt);
        var brawlIds = UnclaimedSoloBrawlFeats(data);
        var dalaranIds = UnclaimedDalaranHeistFeats(data, dalaranNormal, dalaranHeroic);
        var tombsIds = UnclaimedTombsOfTerrorFeats(data, tombsNormal, tombsHeroic);
        var coopIds = UnclaimedCoopFeats(data);
        var duelsIds = UnclaimedDuelsFeats(data, duels);
        if (dungeonIds.Count == 0 && huntIds.Count == 0 && brawlIds.Count == 0
            && dalaranIds.Count == 0 && tombsIds.Count == 0 && coopIds.Count == 0 && duelsIds.Count == 0 && !needsDuelsHpSeed) return;
        var next = Snapshot();
        if (needsDuelsHpSeed)
        {
            var nextDuels = next.Runs.FirstOrDefault(row => row.Definition == DuelsAchievements.Mode);
            if (nextDuels?.Run != null && !nextDuels.Run.DebugRun && nextDuels.Run.BossesDefeated > 0
                && !string.IsNullOrEmpty(nextDuels.Run.Hero) && !string.IsNullOrEmpty(nextDuels.Run.HeroPower))
            {
                string hpKey = DuelsAchievements.HeroPowerCounterKey(nextDuels.Run.HeroPower);
                var existing = nextDuels.Counters.FirstOrDefault(c => c != null
                    && string.Equals(c.HeroId, nextDuels.Run.Hero, StringComparison.Ordinal)
                    && string.Equals(c.CounterId, hpKey, StringComparison.Ordinal));
                if (existing == null)
                    nextDuels.Counters.Add(new LocalRunCounter { HeroId = nextDuels.Run.Hero, CounterId = hpKey, Value = 1 });
                else if (existing.Value - existing.DebugValue <= 0)
                    existing.Value = checked(existing.Value + 1);
                duelsIds = UnclaimedDuelsFeats(next, nextDuels);
            }
        }
        GrantDungeonRunFeats(next, dungeonIds);
        GrantMonsterHuntFeats(next, huntIds);
        GrantSoloBrawlFeats(next, brawlIds);
        GrantDalaranHeistFeats(next, dalaranIds);
        GrantTombsOfTerrorFeats(next, tombsIds);
        GrantCoopFeats(next, coopIds);
        GrantDuelsFeats(next, duelsIds);
        Commit(next);
    }

    private static List<string> UnclaimedDungeonRunFeats(LocalProfileData profile, LocalRunSlot slot)
    {
        var ids = new List<string>();
        if (slot == null) return ids;
        var earned = new HashSet<string>(profile.DungeonRunFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        var classes = DungeonRunAchievements.Classes;
        foreach (string name in classes)
            if (DungeonRunAchievements.Clears(slot, name) > 0) Add(DungeonRunAchievements.ClassFeat(name));
        if (classes.All(name => DungeonRunAchievements.Clears(slot, name) > 0)) Add(DungeonRunAchievements.AllClasses);
        if (classes.Any(name => DungeonRunAchievements.Clears(slot, name) >= 3)) Add(DungeonRunAchievements.ThreeClears);

        var run = slot.Run;
        // The v1 slot only retains one full run. Paid reward receipts have no boss or tie history.
        if (run == null || run.DebugRun || run.Status != "Won" || run.DefinitionVersion != 1 || run.Defeated.Count != 8
            || !classes.Any(name => name.ToUpperInvariant() == run.Class && DungeonRunAchievements.Clears(slot, name) > 0)) return ids;
        string boss = run.Defeated.Last();
        if (!DungeonRunAchievements.Bosses.Any(row => row.Id == boss) || run.BossesFought.LastOrDefault() != boss) return ids;
        // In a won run, each selected encounter ended in either a win or a tie. Interruptions reuse the same selection.
        int wins = 0;
        foreach (string fought in run.BossesFought)
            if (wins < run.Defeated.Count && fought == run.Defeated[wins]) wins++;
        if (wins != run.Defeated.Count) return ids;

        Add(DungeonRunAchievements.BossFeat(boss));
        if (DungeonRunAchievements.Bosses.All(row => earned.Contains(DungeonRunAchievements.BossFeat(row.Id)))) Add(DungeonRunAchievements.AllBosses);
        if (run.BossesFought.Count > wins) Add(DungeonRunAchievements.AfterTie);
        return ids;
    }

    private static void GrantDungeonRunFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.DungeonRunFeatUnlocks.Add(new LocalDungeonRunFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static List<string> UnclaimedMonsterHuntFeats(LocalProfileData profile, LocalRunSlot slot)
    {
        var ids = new List<string>();
        if (slot == null) return ids;
        var earned = new HashSet<string>(profile.MonsterHuntFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        var hunters = MonsterHuntAchievements.Hunters;
        foreach (var hunter in hunters)
            if (MonsterHuntAchievements.Clears(slot, hunter.Class) > 0) Add(MonsterHuntAchievements.HunterFeat(hunter.Class));
        if (hunters.All(hunter => MonsterHuntAchievements.Clears(slot, hunter.Class) > 0)) Add(MonsterHuntAchievements.AllHeroes);
        if (hunters.Any(hunter => MonsterHuntAchievements.Clears(slot, hunter.Class) >= 3)) Add(MonsterHuntAchievements.ThreeClears);
        if (slot.BonusDefeated && !slot.BonusDebugWin) Add(MonsterHuntAchievements.Hagatha);

        var run = slot.Run;
        if (run == null || run.DebugRun || run.Status != "Won" || run.DefinitionVersion != 1 || run.Defeated.Count != 8
            || !hunters.Any(hunter => hunter.Class == run.Class && MonsterHuntAchievements.Clears(slot, hunter.Class) > 0)) return ids;
        int wins = 0;
        foreach (string fought in run.BossesFought)
            if (wins < run.Defeated.Count && fought == run.Defeated[wins]) wins++;
        if (wins == run.Defeated.Count && run.BossesFought.Count > wins) Add(MonsterHuntAchievements.AfterTie);
        return ids;
    }

    private static void GrantMonsterHuntFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.MonsterHuntFeatUnlocks.Add(new LocalMonsterHuntFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static List<string> UnclaimedSoloBrawlFeats(LocalProfileData profile)
    {
        var ids = new List<string>();
        if (profile?.Runs == null) return ids;
        var earned = new HashSet<string>(profile.SoloBrawlFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        foreach (var brawl in SoloBrawlAchievements.Brawls)
        {
            if (RunModePaused(brawl.Mode)) continue;
            var slot = profile.Runs.FirstOrDefault(row => row.Definition == brawl.Mode);
            if (slot == null) continue;
            int clears = SoloBrawlAchievements.Clears(slot);
            if (clears > 0) Add(brawl.FeatId);
            if (clears >= 3) Add(SoloBrawlAchievements.ThreeClears);
            var run = slot.Run;
            if (run == null || run.DebugRun || run.Status != "Won" || run.DefinitionVersion != 1
                || run.Defeated.Count != brawl.Rounds || clears == 0) continue;
            if (brawl.Mode == "blackrock-crash")
            {
                if (run.Hero == "TB_EVILBRM_RafaamH" || run.Class == "WARLOCK") Add(SoloBrawlAchievements.BlackrockRafaam);
                if (run.CompletedSeconds > 0 && run.CompletedSeconds <= 3600) Add(SoloBrawlAchievements.BlackrockUnder60);
                if (run.CompletedSeconds > 0 && run.CompletedSeconds <= 2400) Add(SoloBrawlAchievements.BlackrockUnder40);
            }
            int wins = 0;
            foreach (string fought in run.BossesFought)
                if (wins < run.Defeated.Count && fought == run.Defeated[wins]) wins++;
            if (wins == run.Defeated.Count && run.BossesFought.Count > wins) Add(SoloBrawlAchievements.AfterTie);
        }
        return ids;
    }

    private static void GrantSoloBrawlFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.SoloBrawlFeatUnlocks.Add(new LocalSoloBrawlFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static long NonDebugSlotClears(LocalRunSlot slot) =>
        slot?.Wins?.Sum(w => w == null ? 0L : Math.Max(0L, (long)w.Runs - Math.Max(0L, w.DebugRuns))) ?? 0L;

    private static long NonDebugClassClears(LocalRunSlot slot, string cls)
    {
        if (slot?.Wins == null || string.IsNullOrEmpty(cls)) return 0L;
        return slot.Wins.Where(w => w != null && string.Equals(w.Class, cls, StringComparison.Ordinal))
            .Sum(w => Math.Max(0L, (long)w.Runs - Math.Max(0L, w.DebugRuns)));
    }

    private static bool WonWithTie(LocalRunRecord run, bool allowEscape = false)
    {
        if (run == null || run.DebugRun || run.Status != "Won") return false;
        if (run.HadTie) return true;
        if (allowEscape) return false;
        if (run.Defeated == null || run.Defeated.Count == 0 || run.BossesFought == null)
            return false;
        int wins = 0;
        foreach (string fought in run.BossesFought)
            if (wins < run.Defeated.Count && fought == run.Defeated[wins]) wins++;
        return wins == run.Defeated.Count && run.BossesFought.Count > wins;
    }

    internal static bool ChapterClearedNonDebug(LocalRunSlot slot, string chapterId)
    {
        if (slot == null) return false;
        if (slot.Run != null && !slot.Run.DebugRun && slot.Run.Status == "Won" && slot.Run.ChapterId == chapterId) return true;
        return NonDebugSlotClears(slot) > 0 && slot.ChapterProgress.Any(p => p.ChapterId == chapterId && p.Cleared && !p.DebugCleared);
    }

    private static List<string> UnclaimedDalaranHeistFeats(LocalProfileData profile, LocalRunSlot normal, LocalRunSlot heroic)
    {
        var ids = new List<string>();
        if (normal == null && heroic == null) return ids;
        var earned = new HashSet<string>(profile.DalaranHeistFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        foreach (var hero in DalaranHeistAchievements.Heroes)
            if (DalaranHeistAchievements.Clears(normal, heroic, hero.Class) > 0) Add(DalaranHeistAchievements.HeroFeat(hero.Class));
        if (DalaranHeistAchievements.Heroes.All(hero => DalaranHeistAchievements.Clears(normal, heroic, hero.Class) > 0))
            Add(DalaranHeistAchievements.AllHeroes);
        if (DalaranHeistAchievements.Heroes.Any(hero => DalaranHeistAchievements.Clears(normal, heroic, hero.Class) >= 3))
            Add(DalaranHeistAchievements.ThreeClears);

        int normalOrHeroicChapters = 0, heroicChapters = 0;
        foreach (var chapter in DalaranHeistAchievements.Chapters)
        {
            bool clearedNormal = ChapterClearedNonDebug(normal, chapter.Id);
            bool clearedHeroic = ChapterClearedNonDebug(heroic, chapter.Id);
            if (clearedNormal || clearedHeroic)
            {
                Add(DalaranHeistAchievements.ChapterFeat(chapter.Id));
                normalOrHeroicChapters++;
            }
            if (clearedHeroic)
            {
                Add(DalaranHeistAchievements.HeroicChapter);
                heroicChapters++;
            }
        }
        if (normalOrHeroicChapters == DalaranHeistAchievements.Chapters.Length) Add(DalaranHeistAchievements.AllChapters);
        if (heroicChapters == DalaranHeistAchievements.Chapters.Length) Add(DalaranHeistAchievements.HeroicAllChapters);
        if (WonWithTie(normal?.Run) || WonWithTie(heroic?.Run)) Add(DalaranHeistAchievements.AfterTie);
        return ids;
    }

    private static void GrantDalaranHeistFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.DalaranHeistFeatUnlocks.Add(new LocalDalaranHeistFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static bool TombsExplorerCleared(LocalRunSlot slot, string heroId)
    {
        if (slot == null) return false;
        if (slot.Run != null && !slot.Run.DebugRun && slot.Run.Status == "Won"
            && slot.Run.ChapterId != TombsOfTerrorAchievements.FinaleChapter && slot.Run.Hero == heroId) return true;
        if (TombsExplorerClears(slot, null, heroId) > 0) return true;
        string cls = TombsOfTerrorAchievements.Explorers.FirstOrDefault(e => string.Equals(e.HeroId, heroId, StringComparison.Ordinal)).Class;
        return cls != null && NonDebugClassClears(slot, cls) > 0 && slot.ChapterProgress.Any(p => p.Cleared && !p.DebugCleared
            && p.ChapterId != TombsOfTerrorAchievements.FinaleChapter
            && p.ClearLoadouts != null && p.ClearLoadouts.Any(loadout => loadout.HeroId == heroId && !loadout.DebugClear));
    }

    internal static int TombsExplorerClears(LocalRunSlot normal, LocalRunSlot heroic, string heroId)
    {
        string cls = TombsOfTerrorAchievements.Explorers.FirstOrDefault(e => string.Equals(e.HeroId, heroId, StringComparison.Ordinal)).Class;
        if (cls == null) return 0;
        long Count(LocalRunSlot slot)
        {
            if (slot == null) return 0L;
            long classNonDebug = NonDebugClassClears(slot, cls);
            if (classNonDebug <= 0) return 0L;
            var row = slot.Counters?.FirstOrDefault(c => c.HeroId == heroId && c.CounterId == "chapter-clears");
            long clean = row == null ? 0L : Math.Max(0L, row.Value - row.DebugValue);
            return Math.Min(classNonDebug, clean);
        }
        return (int)Math.Min(int.MaxValue, Count(normal) + Count(heroic));
    }

    private static List<string> UnclaimedTombsOfTerrorFeats(LocalProfileData profile, LocalRunSlot normal, LocalRunSlot heroic)
    {
        var ids = new List<string>();
        if (normal == null && heroic == null) return ids;
        var earned = new HashSet<string>(profile.TombsOfTerrorFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        foreach (var explorer in TombsOfTerrorAchievements.Explorers)
            if (TombsExplorerCleared(normal, explorer.HeroId) || TombsExplorerCleared(heroic, explorer.HeroId))
                Add(TombsOfTerrorAchievements.ExplorerFeat(explorer.Class));
        if (TombsOfTerrorAchievements.Explorers.All(explorer => earned.Contains(TombsOfTerrorAchievements.ExplorerFeat(explorer.Class))))
            Add(TombsOfTerrorAchievements.AllHeroes);
        if (TombsOfTerrorAchievements.Explorers.Any(explorer => TombsExplorerClears(normal, heroic, explorer.HeroId) >= 3))
            Add(TombsOfTerrorAchievements.ThreeClears);

        int clearedChapters = 0, heroicChapters = 0;
        foreach (var lord in TombsOfTerrorAchievements.PlagueLords)
        {
            bool clearedNormal = ChapterClearedNonDebug(normal, lord.ChapterId);
            bool clearedHeroic = ChapterClearedNonDebug(heroic, lord.ChapterId);
            if (clearedNormal || clearedHeroic)
            {
                Add(lord.FeatId);
                clearedChapters++;
            }
            if (clearedHeroic)
            {
                Add(TombsOfTerrorAchievements.HeroicChapter);
                if (lord.ChapterId == TombsOfTerrorAchievements.FinaleChapter) Add(TombsOfTerrorAchievements.HeroicFinale);
                heroicChapters++;
            }
        }
        if (clearedChapters == TombsOfTerrorAchievements.PlagueLords.Length) Add(TombsOfTerrorAchievements.AllChapters);
        if (heroicChapters == TombsOfTerrorAchievements.PlagueLords.Length) Add(TombsOfTerrorAchievements.HeroicAllChapters);
        if (WonWithTie(normal?.Run, allowEscape: true) || WonWithTie(heroic?.Run, allowEscape: true)) Add(TombsOfTerrorAchievements.AfterTie);
        return ids;
    }

    private static void GrantTombsOfTerrorFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.TombsOfTerrorFeatUnlocks.Add(new LocalTombsOfTerrorFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static List<string> UnclaimedCoopFeats(LocalProfileData profile)
    {
        var ids = new List<string>();
        var earned = new HashSet<string>(profile.CoopFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        int nefarianWins = CoopAchievements.Wins(profile, CoopAchievements.NefarianMode);
        if (nefarianWins > 0) Add(CoopAchievements.NefarianRises);
        return ids;
    }

    private static void GrantCoopFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.CoopFeatUnlocks.Add(new LocalCoopFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    private static bool IsDuelsDeckSingleton(List<RunDeckSlot> slots)
    {
        if (slots == null) return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int count = 0;
        foreach (var card in slots)
        {
            if (card == null || card.IsPassive) continue;
            if (string.IsNullOrEmpty(card.CardId)) return false;
            string group = LocalCardCatalog.DeckCopyGroup(card.CardId);
            if (!seen.Add(group)) return false;
            count++;
        }
        return count > 0;
    }

    private static bool HasForgedQuelDelar(LocalRunRecord run) =>
        run?.DeckSlots != null && run.DeckSlots.Any(card =>
            card != null && !card.IsPassive && string.Equals(card.CardId, DuelsAchievements.ForgedQuelDelar, StringComparison.Ordinal));

    private static List<string> UnclaimedDuelsFeats(LocalProfileData profile, LocalRunSlot slot, LocalDuelsFightFacts facts = null)
    {
        var ids = new List<string>();
        if (slot == null) return ids;
        var earned = new HashSet<string>(profile.DuelsFeatUnlocks.Select(row => row.Id), StringComparer.Ordinal);
        void Add(string id) { if (earned.Add(id)) ids.Add(id); }

        foreach (var hero in DuelsAchievements.Heroes)
            if (NonDebugClassClears(slot, hero.Class) > 0)
                Add(DuelsAchievements.HeroFeat(hero.Slug));

        var run = slot.Run;
        if (run != null && !run.DebugRun)
        {
            if (run.BossesDefeated >= DuelsAchievements.ProfessorWinsRequired)
            {
                foreach (var hero in DuelsAchievements.Heroes)
                {
                    if (string.Equals(hero.HeroSkin, run.Hero, StringComparison.Ordinal)
                        || (string.IsNullOrEmpty(run.Hero) && string.Equals(hero.Class, run.Class, StringComparison.Ordinal)))
                        Add(DuelsAchievements.HeroFeat(hero.Slug));
                }
            }
            if (!run.Heroic && run.BossesDefeated >= DuelsAchievements.CasualMilestoneWins)
                Add(DuelsAchievements.Tuition);
            if (run.Heroic && run.BossesDefeated >= DuelsAchievements.HeroicMilestoneWins)
                Add(DuelsAchievements.HighStakes);
            if (run.Heroic && run.BossesDefeated >= DuelsAchievements.HeroicFullRunWins)
            {
                Add(DuelsAchievements.Graduation);
                if (run.Losses == 0) Add(DuelsAchievements.Flawless);
            }
            if (run.BossesDefeated >= DuelsAchievements.SingletonWinsRequired && IsDuelsDeckSingleton(run.DeckSlots))
                Add(DuelsAchievements.OriginalWork);
            if (run.WinsAfterSecondLoss >= DuelsAchievements.WinsAfterSecondLossRequired)
                Add(DuelsAchievements.LastChance);
            if (HasForgedQuelDelar(run))
                Add(DuelsAchievements.QuelDelar);
            if (facts != null)
            {
                if (facts.PlayedSignatureTreasure) Add(DuelsAchievements.SignHere);
                if (facts.DistinctActiveTreasuresPlayed >= 2 || facts.PlayedForgedQuelDelar)
                    Add(DuelsAchievements.TwoForOne);
                if (facts.MaxPlayerTurns > 0 && facts.MaxPlayerTurns <= DuelsAchievements.EarlyDismissalMaxTurn)
                    Add(DuelsAchievements.EarlyDismissal);
                if (facts.CastRodOfRoasting)
                    Add(DuelsAchievements.RoastMaster);
            }
        }
        if (Math.Max(slot.CasualRating, slot.PaidRating) >= DuelsAchievements.DeansListRatingRequired)
            Add(DuelsAchievements.DeansList);
        if (DuelsAchievements.Heroes.All(hero => earned.Contains(DuelsAchievements.HeroFeat(hero.Slug))))
            Add(DuelsAchievements.AllFaculty);
        if (DuelsAchievements.Heroes.Any(hero => DuelsAchievements.DistinctHeroPowerWins(slot, hero.HeroSkin) >= DuelsAchievements.TripleMajorHeroPowersRequired))
            Add(DuelsAchievements.TripleMajor);
        return ids;
    }

    private static void GrantDuelsFeats(LocalProfileData next, List<string> ids)
    {
        if (ids.Count == 0) return;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        foreach (string id in ids)
        {
            next.DuelsFeatUnlocks.Add(new LocalDuelsFeatUnlock { Id = id, UnlockedUtc = utc, Unclaimed = true });
            ApplyAdventureFeatRewards(next, id);
        }
    }

    internal void RecordCoopWin(string coopId, bool debug = false)
    {
        if (coopId != CoopAchievements.NefarianMode)
            throw new InvalidOperationException("Unknown co-op mode: " + coopId);
        var next = Snapshot();
        var row = next.CoopStats.FirstOrDefault(item => item.Id == coopId);
        if (row == null) next.CoopStats.Add(row = new LocalCoopStats { Id = coopId });
        row.Wins = checked(row.Wins + 1);
        if (debug) row.DebugWins = checked(row.DebugWins + 1);
        if (!debug) GrantCoopFeats(next, UnclaimedCoopFeats(next));
        Commit(next);
    }

    internal int UnclaimedFeatCount => data.Achievements.Unlocks.Count(row => row.Unclaimed)
        + data.DungeonRunFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.MonsterHuntFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.SoloBrawlFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.DalaranHeistFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.TombsOfTerrorFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.CoopFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id))
        + data.DuelsFeatUnlocks.Count(row => row.Unclaimed && !RunFeatHidden(row.Id));

    // Claiming pays an outstanding feat grant and consumes the marker in one commit.
    internal PendingProfileWrite BeginClaimFeat(string id)
    {
        if (data.PackRevealPending || data.Pending != null || RunFeatHidden(id)) return null;
        var next = Snapshot();
        var regular = next.Achievements.Unlocks.SingleOrDefault(row => row.Id == id);
        var dungeon = next.DungeonRunFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var hunt = next.MonsterHuntFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var brawl = next.SoloBrawlFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var dalaran = next.DalaranHeistFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var tombs = next.TombsOfTerrorFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var coop = next.CoopFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var duels = next.DuelsFeatUnlocks.SingleOrDefault(row => row.Id == id);
        if (regular?.Unclaimed == true)
        {
            if (regular.Unpaid) PayFeat(next, next.Achievements.Grants.Single(row => row.AchievementId == id));
            regular.Unclaimed = false;
            regular.Unpaid = false;
        }
        else if (dungeon?.Unclaimed == true) dungeon.Unclaimed = false;
        else if (hunt?.Unclaimed == true) hunt.Unclaimed = false;
        else if (brawl?.Unclaimed == true) brawl.Unclaimed = false;
        else if (dalaran?.Unclaimed == true) dalaran.Unclaimed = false;
        else if (tombs?.Unclaimed == true) tombs.Unclaimed = false;
        else if (coop?.Unclaimed == true) coop.Unclaimed = false;
        else if (duels?.Unclaimed == true) duels.Unclaimed = false;
        else return null;
        return BeginProfileWrite(next);
    }

    // An absent optional queue adopts only an old still-pending receipt, never acknowledged history.
    private static IEnumerable<string> AchievementToastIds(LocalProfileData profile)
    {
        if (profile.PendingAchievementToastMatchIdsSpecified) return profile.PendingAchievementToastMatchIds;
        if (profile.PendingRewardPresentationId == null) return Enumerable.Empty<string>();
        return profile.Matches.Where(row => row.Id == profile.PendingRewardPresentationId && row.AchievementGrants?.Count > 0).Select(row => row.Id);
    }

    internal string PendingAchievementToastMatchId => AchievementToastIds(data).FirstOrDefault();

    // Independent of reward boxes: a failed/covered toast must survive Done and a restart.
    internal LocalMatchRecord PendingAchievementToast
    {
        get
        {
            string id = PendingAchievementToastMatchId;
            return id == null ? null : Copy(data.Matches.Single(row => row.Id == id));
        }
    }

    internal bool HasPendingAchievementToast(string matchId) => AchievementToastIds(data).Contains(matchId);

    // A match can award several feats. Resume at the first one whose own toast never finished.
    internal LocalAchievementGrantReceipt NextAchievementToast(string matchId)
    {
        if (!HasPendingAchievementToast(matchId)) return null;
        var unlock = data.Achievements.Unlocks.FirstOrDefault(row => row.MatchId == matchId && !row.ToastShown);
        return unlock == null ? null : Copy(data.Achievements.Grants.Single(row => row.AchievementId == unlock.Id));
    }

    internal bool AcknowledgeAchievementToast(string matchId, string featId)
    {
        if (!data.Matches.Any(row => row.Id == matchId && row.AchievementGrants.Count > 0))
            throw new InvalidOperationException("Unknown match achievement acknowledgement.");
        if (!HasPendingAchievementToast(matchId)) return false;
        var next = Snapshot();
        var unlock = next.Achievements.Unlocks.FirstOrDefault(row => row.MatchId == matchId && !row.ToastShown);
        if (unlock == null || unlock.Id != featId) return false;
        unlock.ToastShown = true;
        if (!next.Achievements.Unlocks.Any(row => row.MatchId == matchId && !row.ToastShown))
            next.PendingAchievementToastMatchIds.Remove(matchId);
        Commit(next);
        return true;
    }

    internal LocalAchievementGrantReceipt PendingNonMatchAchievementNotice
    {
        get
        {
            string id = PendingNonMatchAchievementNoticeId;
            return id == null ? null : LocalAchievementGrantReceipt.FromCatalog(id);
        }
    }

    public bool AcknowledgeNonMatchAchievementNotice(string id)
    {
        bool collection = id == "the-complete-works" && data.Achievements.Unlocks.Any(row => row.Id == id && row.Provenance == "Collection");
        var unlock = data.DungeonRunFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var huntUnlock = data.MonsterHuntFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var brawlUnlock = data.SoloBrawlFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var dalaranUnlock = data.DalaranHeistFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var tombsUnlock = data.TombsOfTerrorFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var coopUnlock = data.CoopFeatUnlocks.SingleOrDefault(row => row.Id == id);
        var duelsUnlock = data.DuelsFeatUnlocks.SingleOrDefault(row => row.Id == id);
        if (!collection && unlock == null && huntUnlock == null && brawlUnlock == null
            && dalaranUnlock == null && tombsUnlock == null && coopUnlock == null && duelsUnlock == null)
            throw new InvalidOperationException("Unknown non-match achievement acknowledgement.");
        if (collection ? data.PendingNonMatchAchievementNoticeId == null : (unlock?.Shown ?? huntUnlock?.Shown ?? brawlUnlock?.Shown ?? dalaranUnlock?.Shown ?? tombsUnlock?.Shown ?? coopUnlock?.Shown ?? duelsUnlock.Shown)) return false;
        if (PendingNonMatchAchievementNoticeId != id)
            throw new InvalidOperationException("Non-match achievement acknowledgement does not match.");
        if (data.PackRevealPending)
            throw new InvalidOperationException("Finish the pending pack reveal before acknowledging an achievement.");
        var next = Snapshot();
        if (collection) next.PendingNonMatchAchievementNoticeId = null;
        else if (unlock != null) next.DungeonRunFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else if (huntUnlock != null) next.MonsterHuntFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else if (brawlUnlock != null) next.SoloBrawlFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else if (dalaranUnlock != null) next.DalaranHeistFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else if (tombsUnlock != null) next.TombsOfTerrorFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else if (coopUnlock != null) next.CoopFeatUnlocks.Single(row => row.Id == id).Shown = true;
        else next.DuelsFeatUnlocks.Single(row => row.Id == id).Shown = true;
        Commit(next);
        return true;
    }

    // Achievement ownership is durable collection inventory only. Core grants and deckbuilding loans are playable,
    // but neither proves that the player owns or still owns the card required by #55/#57.
    internal IReadOnlyDictionary<string, int> AchievementOwnedCollection => RealOwnedCollection(data);

    private static Dictionary<string, int> RealOwnedCollection(LocalProfileData profile)
    {
        var owned = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in profile.Collection.Concat(profile.PremiumCollection))
        {
            string id = LocalCardCatalog.CopyGroup(row.Id);
            owned[id] = checked((owned.TryGetValue(id, out int count) ? count : 0) + row.Count);
        }
        return owned;
    }

    private static readonly Lazy<IReadOnlyDictionary<string, EngineCard[]>> expansionRosters =
        new Lazy<IReadOnlyDictionary<string, EngineCard[]>>(BuildExpansionRosters);

    private static IReadOnlyDictionary<string, EngineCard[]> ExpansionRosters() => expansionRosters.Value;

    private static IReadOnlyDictionary<string, EngineCard[]> BuildExpansionRosters()
    {
#if ENGINE_SOURCE
        var all = LocalShop.StandardCollectionCards.Where(card => card != null && !LocalCardCatalog.IsCore(card.Id)).ToArray();
        var result = new SortedDictionary<string, EngineCard[]>(StringComparer.Ordinal);
        foreach (string type in FairPackRules.PackTypes.Where(type => type != FairPackRules.Classic && !FairPackRules.IsWildPackType(type) && type != FairPackRules.Standard && type != FairPackRules.Legacy))
        {
            var sets = new HashSet<CardSet>(FairPackRules.Eligible(type, FairPackRules.RuleVersion).Select(card => card.Set));
            var roster = all.Where(card => sets.Contains(card.Set))
                .GroupBy(card => LocalCardCatalog.CopyGroup(card.Id), StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(card => LocalCardCatalog.CopyGroup(card.Id), StringComparer.Ordinal).ToArray();
            if (roster.Length != 0) result.Add(type, roster);
        }
        return result;
#else
        return new Dictionary<string, EngineCard[]>();
#endif
    }

    private static LocalAchievementWitnessRecord Witness(LocalAchievementWitness witness)
    {
        var row = new LocalAchievementWitnessRecord { Sequence = witness.Sequence };
        switch (witness)
        {
            case LocalAchievementTerminalWitness _: row.Kind = "Terminal"; break;
            case LocalAchievementResolutionWitness value:
                row.Kind = "Resolution"; row.ResolutionId = value.ResolutionId; row.CastId = value.CastId;
                row.EntityIds = value.EntityIds.ToList(); break;
            case LocalAchievementAttackWitness value:
                row.Kind = "Attack"; row.AttackId = value.AttackId; row.EntityId = value.EntityId; row.Incarnation = value.Incarnation; break;
            case LocalAchievementTurnWitness value: row.Kind = "Turn"; row.Turn = value.Turn; break;
            case LocalAchievementEntityWitness value:
                row.Kind = "Entity"; row.EntityId = value.EntityId; row.Incarnation = value.Incarnation; break;
            case LocalAchievementDeckWitness value: row.Kind = "Deck"; row.BaseCardIds = value.BaseCardIds.ToList(); break;
            case LocalAchievementCareerWitness value: row.Kind = "Career"; row.Value = value.Value; row.Identity = value.Identity; break;
            case LocalAchievementThresholdWitness value: row.Kind = "Threshold"; row.Value = value.Value; break;
            default: throw new InvalidOperationException("Unknown achievement witness type.");
        }
        return row;
    }

    private static void ValidateAchievements(LocalProfileData profile)
    {
        var state = profile.Achievements;
        if (profile.Version != CurrentVersion || state == null || state.CatalogVersion != LocalAchievementCatalog.Version
            || state.Unlocks == null || state.Grants == null || state.Career == null
            || state.Unlocks.Count > LocalAchievementCatalog.All.Count || state.Grants.Count != state.Unlocks.Count)
            throw new InvalidOperationException("Invalid achievement state.");
        var known = new HashSet<string>(LocalAchievementCatalog.All.Select(row => row.Id)
            .Where(id => !LocalAchievementCatalog.IsRunFeat(id)), StringComparer.Ordinal);
        var dungeonFeats = profile.DungeonRunFeatUnlocks;
        if (dungeonFeats == null || dungeonFeats.Count > DungeonRunAchievements.Feats().Count()
            || dungeonFeats.Any(row => row == null || !DungeonRunAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || dungeonFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != dungeonFeats.Count)
            throw new InvalidOperationException("Invalid Dungeon Run feat ledger.");
        var huntFeats = profile.MonsterHuntFeatUnlocks;
        if (huntFeats == null || huntFeats.Count > MonsterHuntAchievements.Feats().Count()
            || huntFeats.Any(row => row == null || !MonsterHuntAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || huntFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != huntFeats.Count)
            throw new InvalidOperationException("Invalid Monster Hunt feat ledger.");
        var brawlFeats = profile.SoloBrawlFeatUnlocks;
        if (brawlFeats == null || brawlFeats.Count > SoloBrawlAchievements.Feats().Count()
            || brawlFeats.Any(row => row == null || !SoloBrawlAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || brawlFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != brawlFeats.Count)
            throw new InvalidOperationException("Invalid Solo Brawl feat ledger.");
        var dalaranFeats = profile.DalaranHeistFeatUnlocks;
        if (dalaranFeats == null || dalaranFeats.Count > DalaranHeistAchievements.Feats().Count()
            || dalaranFeats.Any(row => row == null || !DalaranHeistAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || dalaranFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != dalaranFeats.Count)
            throw new InvalidOperationException("Invalid Dalaran Heist feat ledger.");
        var tombsFeats = profile.TombsOfTerrorFeatUnlocks;
        if (tombsFeats == null || tombsFeats.Count > TombsOfTerrorAchievements.Feats().Count()
            || tombsFeats.Any(row => row == null || !TombsOfTerrorAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || tombsFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != tombsFeats.Count)
            throw new InvalidOperationException("Invalid Tombs of Terror feat ledger.");
        var coopStats = profile.CoopStats;
        if (coopStats == null || coopStats.Any(row => row == null || string.IsNullOrEmpty(row.Id)
                || row.Wins < 0 || row.DebugWins < 0 || row.DebugWins > row.Wins)
            || coopStats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != coopStats.Count)
            throw new InvalidOperationException("Invalid co-op stats ledger.");
        var coopFeats = profile.CoopFeatUnlocks;
        if (coopFeats == null || coopFeats.Count > CoopAchievements.Feats().Count()
            || coopFeats.Any(row => row == null || !CoopAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || coopFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != coopFeats.Count)
            throw new InvalidOperationException("Invalid co-op feat ledger.");
        var duelsFeats = profile.DuelsFeatUnlocks;
        if (duelsFeats == null || duelsFeats.Count > DuelsAchievements.Feats().Count()
            || duelsFeats.Any(row => row == null || !DuelsAchievements.IsFeat(row.Id)
                || LocalAchievementCatalog.Get(row.Id) == null || !ValidAchievementDate(row.UnlockedUtc))
            || duelsFeats.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != duelsFeats.Count)
            throw new InvalidOperationException("Invalid Duels feat ledger.");
        if (state.Unlocks.Any(row => row == null || !known.Contains(row.Id) || row.CatalogVersion != LocalAchievementCatalog.Version
                || !ValidAchievementDate(row.UnlockedUtc) || !ValidAchievementWitness(row.Id, row.Witness)
                || row.Unpaid && (!row.Unclaimed || row.Provenance == "Creation"))
            || state.Unlocks.Select(row => row.Id).Distinct(StringComparer.Ordinal).Count() != state.Unlocks.Count
            || state.Grants.Any(row => !ValidAchievementGrant(row))
            || state.Grants.Any(row => row.CardBackId > 0 && !AchievementExclusiveCosmetics.ContainsCardBack(row.CardBackId)
                || row.HeroSkinId != null && !AchievementExclusiveCosmetics.ContainsHeroSkin(row.HeroSkinId))
            || state.Grants.Select(row => row.AchievementId).Distinct(StringComparer.Ordinal).Count() != state.Grants.Count
            || !state.Unlocks.Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(state.Grants.Select(row => row.AchievementId).OrderBy(id => id, StringComparer.Ordinal)))
            throw new InvalidOperationException("Invalid achievement ledger.");
        if (profile.PendingAchievementToastMatchIdsSpecified && profile.PendingAchievementToastMatchIds == null)
            throw new InvalidOperationException("Invalid pending achievement toast queue.");
        var toastIds = AchievementToastIds(profile).ToArray();
        if (toastIds.Length > LocalAchievementCatalog.All.Count
            || toastIds.Distinct(StringComparer.Ordinal).Count() != toastIds.Length
            || toastIds.Any(id => string.IsNullOrEmpty(id)
                || !profile.Matches.Any(match => match.Id == id && match.AchievementGrants?.Count > 0)
                || !state.Unlocks.Any(row => row.MatchId == id && !row.ToastShown)))
            throw new InvalidOperationException("Invalid pending achievement toast queue.");
        ValidateAchievementCareer(state.Career);
        foreach (var match in profile.Matches.Concat(profile.Pending == null ? Enumerable.Empty<LocalMatchRecord>() : new[] { profile.Pending }))
            ValidateAchievementMatch(match, profile.Pending == match, state);
        foreach (var unlock in state.Unlocks)
        {
            if (unlock.Provenance == "Collection") {
                if (unlock.Id != "the-complete-works" || unlock.MatchId != null) throw new InvalidOperationException("Invalid collection achievement provenance.");
                continue;
            }
            if (unlock.Provenance == "Creation") {
                string linked = LocalAchievementCatalog.Get(unlock.Id).Reward.LinkedMilestoneId;
                if (unlock.MatchId != null || linked == null || profile.MilestoneCatchUp?.Id != CreationReceiptId
                    || !profile.MilestoneCatchUp.TierRewards.Any(row => row.MilestoneId == linked))
                    throw new InvalidOperationException("Creation achievement lacks its creation milestone receipt.");
                continue;
            }
            if (unlock.Provenance != "Match" && unlock.Provenance != "Ladder") throw new InvalidOperationException("Invalid achievement provenance.");
            var match = profile.Matches.SingleOrDefault(row => row.Id == unlock.MatchId);
            if (match == null || !match.AchievementGrants.Any(row => row.AchievementId == unlock.Id))
                throw new InvalidOperationException("Achievement unlock lacks match receipt.");
            if (LocalAchievementCatalog.IsArenaFeat(unlock.Id) && (unlock.Provenance != "Match"
                || !EligibleArenaFeat(unlock.Id, match, unlock.Witness, profile.FindArenaRun(match.ArenaRunId))))
                throw new InvalidOperationException("Invalid Arena achievement witness or result.");
            var definition = LocalAchievementCatalog.Get(unlock.Id);
            if (unlock.Provenance == "Ladder" && (definition.Reward.LinkedMilestoneId == null
                || !(match.TierRewards ?? new List<LocalTierReward>()).Any(row => row.MilestoneId == definition.Reward.LinkedMilestoneId)))
                throw new InvalidOperationException("Linked achievement lacks milestone receipt.");
            if (unlock.Provenance == "Match" && definition.Reward.LinkedMilestoneId != null)
                throw new InvalidOperationException("Linked achievement has match provenance.");
        }
        if (profile.PendingNonMatchAchievementNoticeId != null && (profile.PendingNonMatchAchievementNoticeId != "the-complete-works"
            || !state.Unlocks.Any(row => row.Id == profile.PendingNonMatchAchievementNoticeId && row.Provenance == "Collection")))
            throw new InvalidOperationException("Invalid pending non-match achievement notice.");
        bool completed = state.Career.CompletedExpansion != null;
        if (completed != state.Unlocks.Any(row => row.Id == "the-complete-works")
            || completed && (state.Career.CompletedExpansionCatalogVersion != AchievementCollectionRosterVersion
                || !AchievementExpansionRosterKeys.Contains(state.Career.CompletedExpansion, StringComparer.Ordinal)))
            throw new InvalidOperationException("Invalid collection achievement state.");
    }

    private static void ValidateAchievementCareer(LocalAchievementCareer career)
    {
        if (career.EligibleWins < 0 || career.EligibleWins > 100 || career.ClassWins == null || career.ClassWins.Count != AchievementClasses.Length
            || !career.ClassWins.Select(row => row?.Hero).SequenceEqual(AchievementClasses)
            || career.ClassWins.Any(row => row.Wins < 0 || row.Wins > 10)
            || career.CreditedEnemyMinionDeaths < 0 || career.CreditedEnemyMinionDeaths > 1000
            || !ValidSortedIds(career.PlayedCollectibleBaseCardIds, 250, ValidAchievementCardId)
            || !ValidSortedIds(career.DefeatedNpcIds, 25, id => ValidName(id, 128))
            || !ValidSortedIds(career.CraftedBaseCardIds, MaximumRecords, ValidAchievementCardId)
            || (career.CompletedExpansion == null) != (career.CompletedExpansionCatalogVersion == 0))
            throw new InvalidOperationException("Invalid achievement career.");
    }

    // Copy-group identities are durable career keys recorded from the card data of their day. History is checked
    // for shape only: a later card-data fix, retired print or CopyGroup remap must never make a save unloadable.
    internal static bool ValidAchievementCardId(string id) => id != null && id.Length > 0 && id.Length <= 64
        && id.All(c => c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_');

    private static bool ValidSortedIds(List<string> ids, int maximum, Func<string, bool> valid) => ids != null && ids.Count <= maximum
        && ids.All(valid) && ids.SequenceEqual(ids.OrderBy(id => id, StringComparer.Ordinal))
        && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count;

    private static void ValidateAchievementMatch(LocalMatchRecord match, bool pending, LocalAchievementState state)
    {
        if (!LocalEconomy.IsRolled(match.RewardVersion) || match.AchievementGrants == null
            || match.AchievementGrants.Select(row => row?.AchievementId).Distinct(StringComparer.Ordinal).Count() != match.AchievementGrants.Count
            || match.AchievementGrants.Any(row => !ValidAchievementGrant(row)))
            throw new InvalidOperationException("Invalid rolled achievement match receipt.");
        if (pending) {
            if (match.AchievementEvidenceFingerprint != null || match.AchievementGrants.Count != 0) throw new InvalidOperationException("Pending match has terminal achievement fields.");
        } else if (match.Result == "Abandoned") {
            if (match.AchievementEvidenceFingerprint != null || match.AchievementGrants.Count != 0) throw new InvalidOperationException("Abandoned match has achievement grants.");
        } else if (match.AchievementContext != null) {
            // Arena (#6) evaluates no evidence: its fingerprint is kept when the match supplied one, never required.
            bool arena = ArenaRules.IsArena(match.Mode);
            if (arena ? match.AchievementEvidenceFingerprint != null && !ValidFingerprint(match.AchievementEvidenceFingerprint)
                : !ValidFingerprint(match.AchievementEvidenceFingerprint)) throw new InvalidOperationException("Eligible match lacks achievement fingerprint.");
        } else if (match.AchievementEvidenceFingerprint != null || match.AchievementGrants.Count != 0) {
            throw new InvalidOperationException("Ineligible match has achievement receipt.");
        }
        if (match.AchievementContext != null) ValidateAchievementContext(match.AchievementContext, match, state.Career);
        foreach (var receipt in match.AchievementGrants) {
            bool arena = ArenaRules.IsArena(match.Mode);
            if (arena != LocalAchievementCatalog.IsArenaFeat(receipt.AchievementId))
                throw new InvalidOperationException("Achievement does not belong to this match mode.");
            var unlock = state.Unlocks.SingleOrDefault(row => row.Id == receipt.AchievementId);
            if (unlock == null || unlock.MatchId != match.Id || (unlock.Provenance != "Match" && unlock.Provenance != "Ladder"))
                throw new InvalidOperationException("Match achievement receipt lacks global unlock.");
        }
    }

    private static void ValidateAchievementContext(LocalAchievementPendingContext context, LocalMatchRecord match, LocalAchievementCareer career)
    {
        if (!context.EligibleWorldMatch || context.MatchId != match.Id || context.StartingHero != match.DeckHero
            || !ValidStartingHeroClass(context.StartingHero, context.StartingHeroClass)
            || context.PersonalDeck != (match.Deck == "custom" || match.Deck.StartsWith("custom:", StringComparison.Ordinal) || ArenaRules.IsDeckKey(match.Deck))
            || context.QueuedNpcId != match.NpcId
            || context.QueuedNpcRating != match.NpcRating || (context.QueuedNpcBand != "Bronze" && context.QueuedNpcBand != "Silver"
                && context.QueuedNpcBand != "Gold" && context.QueuedNpcBand != "Platinum"
                && context.QueuedNpcBand != "Diamond" && context.QueuedNpcBand != "Legend")
            || !ValidAchievementCards(context.MainDeck) || !ValidAchievementCards(context.Sideboards)
            || !ValidSortedIds(context.CraftedAndOwnedBaseCardIds, MaximumRecords, ValidAchievementCardId)
            || context.CraftedAndOwnedBaseCardIds.Except(career.CraftedBaseCardIds, StringComparer.Ordinal).Any())
            throw new InvalidOperationException("Invalid frozen achievement context.");
    }

    private static bool ValidAchievementCards(List<LocalAchievementDeckCard> cards) => cards != null && cards.Count <= MaximumRecords
        && cards.All(row => row != null && row.Copies > 0 && row.Copies <= 30 && MatchesAchievementCardPrint(row)
            && row.Premium >= 0 && row.Premium <= 3
            && Enum.TryParse(row.CardType, out CardType _) && Enum.TryParse(row.CardClass, out CardClass _)
            && Enum.TryParse(row.Rarity, out Rarity _) && Enum.TryParse(row.CardSet, out CardSet _) && row.BaseCost >= 0)
        && cards.Select(AchievementCardTuple).Distinct(StringComparer.Ordinal).Count() == cards.Count
        && cards.Select(AchievementCardTuple).SequenceEqual(cards.Select(AchievementCardTuple).OrderBy(key => key, StringComparer.Ordinal));

    private static bool ValidStartingHeroClass(string hero, string heroClass)
    {
        try { return Cards.FromId(hero)?.Class.ToString() == heroClass && AchievementClasses.Contains(heroClass); }
        catch (KeyNotFoundException) { return false; }
    }

    // Frozen deck rows keep the cost/rarity/set they had at match start; never compare them with today's card data.
    private static bool MatchesAchievementCardPrint(LocalAchievementDeckCard row) => ValidAchievementCardId(row.BaseCardId);

    internal static bool ValidAchievementDate(string value) => DateTimeOffset.TryParseExact(value, "o", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var parsed) && parsed.Offset == TimeSpan.Zero;
    private static bool ValidFingerprint(string value) => value != null && value.Length == 64 && value.All(c => c >= '0' && c <= '9' || c >= 'A' && c <= 'F');

    private static bool ValidAchievementGrant(LocalAchievementGrantReceipt receipt)
    {
        if (receipt == null) return false;
        LocalAchievementGrantReceipt expected;
        try { expected = LocalAchievementGrantReceipt.FromCatalog(receipt.AchievementId); } catch (ArgumentException) { return false; }
        return receipt.CatalogVersion == expected.CatalogVersion && receipt.Gold == expected.Gold && receipt.Dust == expected.Dust
            && receipt.StandardPacks == expected.StandardPacks
            && receipt.ExpansionPacks == expected.ExpansionPacks && receipt.ExpansionPackType == expected.ExpansionPackType
            && receipt.CardBackId == expected.CardBackId
            && receipt.HeroSkinId == expected.HeroSkinId && receipt.LinkedMilestoneId == expected.LinkedMilestoneId;
    }

    private static bool ValidWitness(LocalAchievementWitnessRecord row, bool classicDraft)
    {
        if (row == null || row.Sequence < 0 || row.ResolutionId < 0 || row.CastId < 0 || row.AttackId < 0
            || row.EntityId < 0 || row.Incarnation < 0 || row.Turn < 0 || row.Value < 0 || row.EntityIds == null || row.BaseCardIds == null
            || row.EntityIds.Any(id => id <= 0) || row.EntityIds.Distinct().Count() != row.EntityIds.Count
            || !ValidSortedIds(row.BaseCardIds, MaximumRecords, ValidAchievementCardId)) return false;
        bool noEntities = row.EntityIds.Count == 0, noCards = row.BaseCardIds.Count == 0;
        bool noText = row.Identity == null;
        switch (row.Kind) {
            case "Terminal": return row.Sequence > 0 && row.ResolutionId == 0 && row.CastId == 0 && row.AttackId == 0
                && row.EntityId == 0 && row.Incarnation == 0 && row.Turn == 0 && row.Value == 0 && noText && noEntities && noCards;
            case "Resolution": return row.Sequence > 0 && row.AttackId == 0 && row.EntityId == 0 && row.Incarnation == 0
                && row.Turn == 0 && row.Value == 0 && noText && row.EntityIds.Count > 0 && noCards;
            case "Attack": return row.Sequence > 0 && row.AttackId > 0 && row.EntityId > 0 && row.ResolutionId == 0
                && row.CastId == 0 && row.Turn == 0 && row.Value == 0 && noText && noEntities && noCards;
            case "Turn": return row.Sequence > 0 && row.Turn > 0 && row.ResolutionId == 0 && row.CastId == 0
                && row.AttackId == 0 && row.EntityId == 0 && row.Incarnation == 0 && row.Value == 0 && noText && noEntities && noCards;
            case "Entity": return row.Sequence > 0 && row.EntityId > 0 && row.ResolutionId == 0 && row.CastId == 0
                && row.AttackId == 0 && row.Turn == 0 && row.Value == 0 && noText && noEntities && noCards;
            case "Deck": return row.Sequence == 0 && row.ResolutionId == 0 && row.CastId == 0 && row.AttackId == 0
                && row.EntityId == 0 && row.Incarnation == 0 && row.Turn == 0 && row.Value == 0 && noText && noEntities
                && row.BaseCardIds.Count > 0;
            case "Career": return row.Sequence == 0 && row.ResolutionId == 0 && row.CastId == 0 && row.AttackId == 0
                && row.EntityId == 0 && row.Incarnation == 0 && row.Turn == 0 && row.Value > 0 && noEntities && (noCards || classicDraft)
                && (row.Identity == null || ValidName(row.Identity, 128));
            case "Threshold": return row.Sequence > 0 && row.Value > 0 && row.ResolutionId == 0 && row.CastId == 0
                && row.AttackId == 0 && row.EntityId == 0 && row.Incarnation == 0 && row.Turn == 0 && noText && noEntities && noCards;
            default: return false;
        }
    }

    private static bool ValidAchievementWitness(string id, LocalAchievementWitnessRecord row)
    {
        bool classicDraft = id == "arena-classic-old-school";
        if (!ValidWitness(row, classicDraft) || row.Kind != ExpectedWitnessKind(id)) return false;
        if (classicDraft) return ValidClassicDraftWitness(row);
        if (id == "arena-regular-three-of-a-kind") return row.Value == 3 && ValidAchievementCardId(row.Identity);
        if (id == "arena-underground-second-wind") return ValidAchievementCardId(row.Identity);
        if (id == "the-complete-works") return row.Value == AchievementCollectionRosterVersion
            && AchievementExpansionRosterKeys.Contains(row.Identity, StringComparer.Ordinal);
        string milestone = LocalAchievementCatalog.Get(id).Reward.LinkedMilestoneId;
        if (milestone != null) return row.Value == 1 && row.Identity == milestone;
        return row.Kind != "Career" || row.Identity == null;
    }

    private static string ExpectedWitnessKind(string id)
    {
        if (LocalAchievementCatalog.IsArenaFeat(id)) return "Career";
        switch (id)
        {
            case "calculated": case "out-of-cards-not-ideas": case "untouchable": case "no-time-to-explain":
                return "Terminal";
            case "seven-card-pickup": case "mutually-assured-destruction": case "absolutely-unnecessary":
            case "shaman-the-whole-band": case "warlock-damage-is-a-resource": case "respectfully-no":
            case "one-of-everything": case "family-reunion": case "topdecking-is-a-skill": case "hostile-takeover":
            case "no-touching": case "power-trip": case "return-to-sender":
                return "Resolution";
            case "thanks-ill-take-it-from-here": case "fine-ill-do-it-myself": case "demon-hunter-face-value":
            case "hunter-whos-a-good-boy": case "paladin-entry-level-position": case "warrior-good-stats-for-the-cost":
            case "pocket-sized-problem": case "not-today":
                return "Attack";
            case "call-an-ambulance": case "mage-final-exam": case "rogue-combo-meal": case "from-downtown":
            case "population-boom": case "acceptable-losses": case "chain-reaction": case "special-delivery":
            case "borrowed-time":
                return "Turn";
            case "death-knight-grave-expenditure": case "druid-ahead-of-the-curve": case "priest-we-can-rebuild-you":
            case "armored-division": case "running-on-fumes":
                return "Threshold";
            case "aggressively-average": case "no-copies-no-problem": case "creature-feature": case "words-not-violence":
            case "no-famous-people": case "home-team": case "neutral-ground": case "small-ball": case "heavy-reading":
            case "all-premium-deck": case "one-expansion-stand": case "perfect-curve":
                return "Deck";
            case "a-hundred-good-games": case "class-act": case "well-read": case "the-board-is-a-workplace-hazard":
            case "the-complete-works": case "world-tour": case "made-to-measure": case "welcome-to-legend":
            case "first-signature-mastery": case "first-diamond-mastery": case "fifty-golden-masteries":
            case "among-the-hundred": case "there-can-be-only-one":
                return "Career";
            default: return null;
        }
    }

    private static LocalAchievementState Copy(LocalAchievementState state) => state == null ? null : new LocalAchievementState {
        CatalogVersion = state.CatalogVersion, Unlocks = state.Unlocks?.Select(Copy).ToList(),
        Grants = state.Grants?.Select(Copy).ToList(), Career = Copy(state.Career)
    };
    private static LocalAchievementUnlock Copy(LocalAchievementUnlock row) => row == null ? null : new LocalAchievementUnlock {
        Id = row.Id, CatalogVersion = row.CatalogVersion, UnlockedUtc = row.UnlockedUtc, MatchId = row.MatchId,
        Provenance = row.Provenance, Witness = Copy(row.Witness), Unclaimed = row.Unclaimed, Unpaid = row.Unpaid, ToastShown = row.ToastShown
    };
    private static LocalAchievementGrantReceipt Copy(LocalAchievementGrantReceipt row) => row == null ? null : new LocalAchievementGrantReceipt {
        AchievementId = row.AchievementId, CatalogVersion = row.CatalogVersion, Gold = row.Gold, Dust = row.Dust,
        StandardPacks = row.StandardPacks, ExpansionPacks = row.ExpansionPacks, ExpansionPackType = row.ExpansionPackType,
        CardBackId = row.CardBackId, HeroSkinId = row.HeroSkinId, LinkedMilestoneId = row.LinkedMilestoneId
    };
    private static LocalAchievementCareer Copy(LocalAchievementCareer row) => row == null ? null : new LocalAchievementCareer {
        EligibleWins = row.EligibleWins, ClassWins = row.ClassWins?.Select(value => new LocalAchievementClassWins { Hero = value.Hero, Wins = value.Wins }).ToList(),
        PlayedCollectibleBaseCardIds = row.PlayedCollectibleBaseCardIds?.ToList(), CreditedEnemyMinionDeaths = row.CreditedEnemyMinionDeaths,
        DefeatedNpcIds = row.DefeatedNpcIds?.ToList(), CraftedBaseCardIds = row.CraftedBaseCardIds?.ToList(),
        CompletedExpansion = row.CompletedExpansion, CompletedExpansionCatalogVersion = row.CompletedExpansionCatalogVersion
    };
    private static LocalAchievementWitnessRecord Copy(LocalAchievementWitnessRecord row) => row == null ? null : new LocalAchievementWitnessRecord {
        Kind = row.Kind, Sequence = row.Sequence, ResolutionId = row.ResolutionId, CastId = row.CastId, AttackId = row.AttackId,
        EntityId = row.EntityId, Incarnation = row.Incarnation, Turn = row.Turn, Value = row.Value, Identity = row.Identity,
        EntityIds = row.EntityIds?.ToList(), BaseCardIds = row.BaseCardIds?.ToList()
    };
    private static LocalAchievementPendingContext Copy(LocalAchievementPendingContext row) => row == null ? null : new LocalAchievementPendingContext {
        MatchId = row.MatchId, EligibleWorldMatch = row.EligibleWorldMatch, PersonalDeck = row.PersonalDeck,
        StartingHero = row.StartingHero, StartingHeroClass = row.StartingHeroClass,
        MainDeck = row.MainDeck?.Select(Copy).ToList(), Sideboards = row.Sideboards?.Select(Copy).ToList(),
        CraftedAndOwnedBaseCardIds = row.CraftedAndOwnedBaseCardIds?.ToList(), QueuedNpcId = row.QueuedNpcId,
        QueuedNpcRating = row.QueuedNpcRating, QueuedNpcBand = row.QueuedNpcBand
    };
    private static LocalAchievementDeckCard Copy(LocalAchievementDeckCard row) => row == null ? null : new LocalAchievementDeckCard {
        BaseCardId = row.BaseCardId, Copies = row.Copies, CardType = row.CardType, CardClass = row.CardClass,
        BaseCost = row.BaseCost, Rarity = row.Rarity, CardSet = row.CardSet, Premium = row.Premium
    };
}
