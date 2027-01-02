using System;
using System.Linq;

// Lyris the Wild Mage gains a card every turn from Arcane Infusion, so a held card counts half. Nothing else about her changes,
// and every other run boss keeps the shared weights.
internal static class RunBossScaleSuite
{
    internal static void Run()
    {
        var skills = SkillCatalog.Parse(Program.Data("skills-v1.json"));
        for (int beaten = 0; beaten < 8; beaten++)
        {
            Func<string, SkillProfile> boss = hero => ((SkilledPilot)RunBossPilot.Create(new EncounterSpec { PlayerHero = "HERO_08", NpcHero = hero,
                NpcDeck = new[] { "CS2_023" }, PlayerBossesDefeated = beaten }, 1, NpcDifficulties.HardId, skills, null, out _)).Skill;
            SkillProfile usual = boss("LOOTA_BOSS_15h"), lyris = boss("LOOTA_BOSS_37h");
            var shared = usual.Budget.Brain ?? new BrainOptions();
            Program.Require(ReferenceEquals(usual.Budget.Brain, skills.Tiers.Single(t => t.Id == usual.Id).Budget.Brain), "another boss keeps the shared weights");
            Program.Require(Math.Abs(lyris.Budget.Brain.Scale("hand") - .5 * shared.Scale("hand")) < 1e-9, "Lyris values cards at half");
            Program.Require(BrainOptions.ScaleNames.Where(name => name != "hand").All(name => lyris.Budget.Brain.Scale(name) == shared.Scale(name)),
                "Lyris keeps every other weight");
            Program.Require(lyris.Id == usual.Id && lyris.Temperature == usual.Temperature && lyris.TopN == usual.TopN
                && lyris.Budget.TurnNodes == usual.Budget.TurnNodes, "Lyris keeps the round's skill tier");
        }
        Console.WriteLine("PASS run boss weights: only Lyris values her hand at half");
    }
}
