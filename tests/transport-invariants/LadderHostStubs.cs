// Unity host entry points are outside this test; LocalLadder and profile persistence stay real.
internal static class NativeUIProbe
{
    internal static bool HideMenu => false;
    internal static PegasusShared.FormatType LocalDeckFormat => PegasusShared.FormatType.FT_STANDARD;
    internal static void Navigate(SceneMgr.Mode mode) => throw new System.NotSupportedException();
}

internal static class ClientBridge
{
    internal static string DiagnosticRunId => "test";
    internal static System.Action<LocalMatchRecord> StageMatch;
    // The opponent AI request that the staged native match would start with.
    internal static NpcAiRequest StagedNpcAi;
    internal sealed class PreparedLocalMatch
    {
        internal NativeMatch Match { get; } = new NativeMatch((_, _) => { });
    }
    internal static PreparedLocalMatch PrepareLocalMatch(string deck, string opponent, int seed, int stars, LocalDeck player = null,
        System.Collections.Generic.IReadOnlyList<LocalDeckCard> premiumEntries = null) =>
        StageMatch != null ? new PreparedLocalMatch() : throw new System.NotSupportedException();
    internal static void StartLocalMatch(LocalMatchRecord match, PreparedLocalMatch prepared, PlaytestQueue playtest = null,
        bool nativeMatchmaking = false, DebugScenario scenario = null)
    {
        StagedNpcAi = prepared.Match.NpcAi;
        (StageMatch ?? throw new System.NotSupportedException())(match);
    }
    // No native client defs here; debug scenarios are never armed in transport.
    internal static bool ClientKnowsCard(string cardId) => false;
    internal static void ConcedeLocal() => throw new System.NotSupportedException();
}

internal static class NativeTestControl
{
    internal static bool DiagnosticsEnabled => false;
}

internal static class NativeMatchmaking
{
    internal static bool Visible => false;
}

// The Dungeon Run screen is unavailable here. A proof can supply a failed fight's rollback at the host boundary.
internal static class NativeRunModes
{
    internal static System.Action RetryRollback;

    internal static bool FlushFailedStart()
    {
        try { RetryRollback?.Invoke(); }
        catch (System.IO.IOException) { return false; }
        RetryRollback = null;
        return true;
    }
}

internal sealed class LocalRewardSummary { internal string Body => ""; }
internal static class LocalRewardPresentation
{
    internal static LocalRewardSummary Summary(LocalMatchRecord match, LocalProfile profile) => throw new System.NotSupportedException();
}
