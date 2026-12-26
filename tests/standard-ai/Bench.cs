using SoloStone.StandardAi;

internal static class Bench
{
    internal static int Run(string schedule, string log) =>
        NeuralPolicyBench.Run(schedule, log, NpcAiPolicy.VioletHold, Matches.Decks,
            SkillCatalog.Parse(Matches.Data("skills-v1.json")), (a, b, seed, first) => Matches.New(a, b, seed, first), StandardAiMatch.Brain);
}
