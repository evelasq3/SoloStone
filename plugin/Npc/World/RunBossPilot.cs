using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Model;

// A mission keeps its client presentation and uses the shared NPC planner with its own deck. An encounter with an
// NpcPersonalityId (Duels duelists) instead plays like a ladder NPC: the shared personality archetype supplies pacing,
// reply risk, concessions and emotes, and its evaluation style rides on the round/difficulty skill.
internal static class RunBossPilot
{
    private static readonly Personality Mission = new Personality(0, 0, 0, 0, new EmoteProfile(0, 0), .35, 0, 0);

    // Evaluator multipliers (BrainOptions.ScaleNames) for a boss whose hero power the shared weights misjudge.
    private static readonly Dictionary<string, IReadOnlyDictionary<string, double>> BossScales =
        new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal) {
            // Lyris the Wild Mage: Arcane Infusion adds Arcane Missiles to the hand every turn, so cards held or drawn are worth less.
            ["LOOTA_BOSS_37h"] = new Dictionary<string, double>(StringComparer.Ordinal) { ["hand"] = .5 }
        };

    // The shipped skill tiers (data/npc/skills-v1.json), read once from the embedded copy. A boss met while no opponent world
    // is installed scales by round and difficulty from these, as one met with a world does from the world's. Null in a host
    // that embeds no copy (the test harness passes its own catalog).
    private static bool shippedRead;
    private static SkillCatalog shipped;
    internal static SkillCatalog Shipped
    {
        get
        {
            if (!shippedRead) { shippedRead = true; shipped = ReadShipped(); }
            return shipped;
        }
    }

    private static SkillCatalog ReadShipped()
    {
        using (var stream = typeof(RunBossPilot).Assembly.GetManifestResourceStream(SkillCatalog.ResourceName))
        {
            if (stream == null) return null;
            using (var reader = new StreamReader(stream)) return SkillCatalog.Parse(reader.ReadToEnd());
        }
    }

    // The shipped personality archetypes (data/npc/personalities-v1.json), same embedded-copy fallback as Shipped.
    private static bool shippedPersonalitiesRead;
    private static PersonalityCatalog shippedPersonalities;
    internal static PersonalityCatalog ShippedPersonalities
    {
        get
        {
            if (!shippedPersonalitiesRead)
            {
                shippedPersonalitiesRead = true;
                using (var stream = typeof(RunBossPilot).Assembly.GetManifestResourceStream(PersonalityCatalog.ResourceName))
                    if (stream != null) using (var reader = new StreamReader(stream))
                        shippedPersonalities = PersonalityCatalog.Parse(reader.ReadToEnd());
            }
            return shippedPersonalities;
        }
    }

    private static DeckArchetype ParseArchetype(string style)
    {
        switch (style)
        {
            case "AGGRO": return DeckArchetype.Aggro;
            case "TEMPO": return DeckArchetype.Tempo;
            case "CONTROL": return DeckArchetype.Control;
            case "COMBO": return DeckArchetype.Combo;
            default: return DeckArchetype.Midrange;
        }
    }

    // Arena-style Duels difficulty curve (Hard baseline; Easy/Medium shift down via NpcDifficultyLevel.ShiftRating + Apply).
    // Never selects the 10x 'elite' tier so slow devices do not stall.
    internal const double DuelsCasualBaseRating = 1250;
    internal const double DuelsHeroicBaseRating = 1340;
    internal const double DuelsRatingPerWin = 45;
    internal const double DuelsRatingPerLoss = 25;
    internal const double DuelsRatingFloor = 900;
    internal const double DuelsRatingBonusStart = 500;
    internal const double DuelsRatingBonusFull = 4000;
    internal const double DuelsRatingBonusCap = 220;

    internal static double DuelsRatingBonus(int? playerDuelsRating)
    {
        int rating = playerDuelsRating ?? 0;
        if (rating <= DuelsRatingBonusStart) return 0;
        double progress = Math.Min(1.0, (rating - DuelsRatingBonusStart) / (DuelsRatingBonusFull - DuelsRatingBonusStart));
        return DuelsRatingBonusCap * progress;
    }

    internal static double DuelsTargetRating(EncounterSpec encounter, NpcDifficultyLevel difficulty, out double hardTarget)
    {
        double baseRating = encounter.DuelsHeroic ? DuelsHeroicBaseRating : DuelsCasualBaseRating;
        int wins = Math.Max(0, encounter.PlayerBossesDefeated);
        int losses = Math.Max(0, encounter.PlayerLosses);
        hardTarget = Math.Max(DuelsRatingFloor,
            baseRating + wins * DuelsRatingPerWin - losses * DuelsRatingPerLoss + DuelsRatingBonus(encounter.PlayerDuelsRating));
        if (difficulty == null || !difficulty.IsShifted) return hardTarget;
        return Math.Max(DuelsRatingFloor, hardTarget - difficulty.ShiftRating);
    }

    private static SkillProfile ResolveDuelsSkill(EncounterSpec encounter, SkillCatalog tiers, string difficultyId)
    {
        NpcDifficultyLevel difficulty = NpcDifficulties.Find(difficultyId);
        double npcTarget = DuelsTargetRating(encounter, difficulty, out double hardTarget);
        SkillProfile chosen = tiers.ForRating(npcTarget);
        int tierIndex = -1;
        for (int i = 0; i < tiers.Tiers.Count; i++)
            if (tiers.Tiers[i] == chosen) { tierIndex = i; break; }
        while (tierIndex >= 0 && tiers.Tiers[tierIndex].Id == "elite") tierIndex--;
        if (tierIndex < 0) return null;
        SkillProfile baseSkill = tiers.Tiers[tierIndex];
        if (!difficulty.IsShifted) return baseSkill;
        int position = difficulty.RatingPosition(hardTarget);
        return difficulty.Apply(baseSkill, tiers.Tiers[0], position);
    }

    internal static IFrameSlicedGoldenPilot Create(EncounterSpec encounter, int seed, string difficultyId,
        SkillCatalog catalog, PersonalityCatalog personalities, out NpcProfile profile)
    {
        string hero = encounter.NpcHero;
        string id = "run-boss:" + hero;
        int maxRounds = encounter.MaxWins > 1 ? encounter.MaxWins : 8;
        int round = Math.Max(1, Math.Min(maxRounds, encounter.PlayerBossesDefeated + 1));
        DeckArchetype archetype = ParseArchetype(encounter.NpcArchetype);
        var deck = new NpcDeckEntry(id, 1, encounter.NpcName ?? Cards.FromId(hero).Name, Cards.FromId(hero).Class.ToString(),
            hero, "run", "admitted", null, new NpcDeckTags(archetype, 3, 3, 0, 3, LadderBand.Bronze, LadderBand.Legend),
            null, encounter.NpcDeck.GroupBy(card => card, StringComparer.Ordinal).Select(cards => new NpcDeckCard(cards.Key, cards.Count())),
            Array.Empty<NpcDeckSideboard>());
        // With an empty deck, Derive supplies the same baseline weights and empty card rules.
        DeckPlan plan = AutoDeckPlan.Derive(deck);
        SkillCatalog tiers = catalog ?? Shipped;
        NpcDifficultyLevel difficulty = NpcDifficulties.Find(difficultyId);
        bool unfair = difficulty.IsUnfair;
        SkillProfile skill = null;
        if (tiers?.Tiers.Count > 0)
        {
            if (encounter.IsDuels)
            {
                skill = ResolveDuelsSkill(encounter, tiers, difficultyId);
            }
            else
            {
                // Round 8 caps at the highest standard-budget tier ('master'); the 10x 'elite' tier is search-only and stalls
                // slow devices, so run bosses never use it.
                int denom = maxRounds - 1;
                int tier = (round - 1) * (tiers.Tiers.Count - 1) / denom;
                while (tier >= 0 && tiers.Tiers[tier].Id == "elite") tier--;
                if (tier >= 0)
                {
                    int position = (round - 1) * LadderRules.LegendIndex / denom;
                    skill = difficulty.Apply(tiers.Tiers[tier], tiers.Tiers[0], position);
                }
            }
        }
        if (unfair)
        {
            SkillProfile baseSkill = skill ?? new SkillProfile("default", 0, 0, 0, NpcCatalog.All[0].Budget, 0, 1, 1, new MistakeRule[0], 0);
            skill = NpcDifficultyShaper.UnfairSkill(baseSkill, tiers);
        }
        if (skill != null && BossScales.TryGetValue(hero, out var scales))
            skill = skill.WithBudget(skill.Budget.WithBrain((skill.Budget.Brain ?? new BrainOptions()).WithScales(scales)));
        // A personality-bearing encounter (Duels) takes its pacing, reply risk, concessions and emote profile from the
        // shared archetype, styled onto the skill budget exactly as NpcEncounterProfiles.Build does for ladder NPCs.
        // An unknown id keeps the boss Mission personality rather than failing the match.
        PersonalityArchetype personalityArchetype = !string.IsNullOrEmpty(encounter.NpcPersonalityId)
            ? (personalities ?? ShippedPersonalities)?.Find(encounter.NpcPersonalityId) : null;
        Personality personality = personalityArchetype == null ? Mission : personalityArchetype.ToPersonality(skill?.ReplyBlendScale ?? 1);
        Budget budget = skill == null ? NpcCatalog.All[0].Budget
            : personalityArchetype == null ? skill.Budget : NpcEncounterProfiles.StyledBudget(skill, personalityArchetype);
        profile = new NpcProfile(id, 1, deck.Name, deck.Id, null, 0, personality, budget, plan.Id);
        if (unfair) profile = profile.WithUnfairFullInfo(true);
        return skill == null ? (IFrameSlicedGoldenPilot)new GoldenPilot(profile, plan) : SkilledPilot.Wrap(profile, skill, seed, plan);
    }
}
