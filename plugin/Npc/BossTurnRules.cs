internal static class BossTurnRules
{
    internal static bool RotatesAtTurnEnd(FairPlayer player) => player.HeroPower.CardId == "DALA_BOSS_34p";

    internal static bool BlocksFaceAttacks(FairPlayer player) =>
        (player.Hero.Immune || player.Hero.Stealth)
        && (player.Hero.CardId.StartsWith("DALA_BOSS_", System.StringComparison.Ordinal)
            || player.Hero.CardId.StartsWith("ULDA_BOSS_", System.StringComparison.Ordinal));

    // On an empty board (or when behind on board while face-protected) these mechanics let a boss
    // wait indefinitely or make the first body look like a giveaway. Prefer a safe turn that adds a body.
    internal static bool PreferDevelopment(FairFacts facts) =>
        (facts.Own.Board.Count == 0 && RotatesAtTurnEnd(facts.Own))
        || (BlocksFaceAttacks(facts.Own) && (facts.Own.Board.Count == 0 || facts.Opponent.Board.Count > facts.Own.Board.Count));

    internal static bool HasSoulPyre(FairPlayer player) => player.HeroPower.CardId == "ULDA_BOSS_67p3";
}
