namespace SabberStoneCore.Loader
{
    internal static class DatedRules
    {
        internal static Model.PoolScope MatchScope => CardVersions.Date < CardVersions.MainFile
            ? Model.PoolScope.Standard : Model.PoolScope.Wild;

        internal static bool RecordsForRetiredCards(Model.Game game) =>
            game.PoolFormat == Config.GenerationFormat.Wild || CardVersions.Date < CardVersions.MainFile;

        // Retail counts only the first card of a keep-all Discover since 31.0.3. Today's game still counts all of them.
        internal static bool SingleKeepAllCompletion => CardVersions.Date < CardVersions.MainFile;

        // At 35.2.0 Dispose of Evidence started presenting three random cards.
        internal static int DisposeOfEvidenceLimit =>
            CardVersions.Date < new PatchVersion(35, 2) ? int.MaxValue : 3;

        internal static bool ChooseFromWholeHand => CardVersions.Date < CardVersions.MainFile;

        // Before 37.0.0 a Treant of Life and its copies remember the triggering Nature spell.
        internal static bool TreantReturnsCastSpell => CardVersions.Date < CardVersions.MainFile;

        // Gladesong Siren changed from "played" to "cast" at 35.6.0.
        internal static bool SirenCountsPlays => CardVersions.Date < new PatchVersion(35, 6);

        private static readonly PatchVersion ArisenOnyxiaHealthCostBypass = new PatchVersion(35, 0, 3);

        // Until Patch 35.0.3 (2026-04-02) a Health cost had to be strictly less than the hero's Health, even with Arisen Onyxia.
        internal static bool HealthLossReplacementAllowsPayingHealthCost =>
            CardVersions.Date >= ArisenOnyxiaHealthCostBypass;
    }
}
