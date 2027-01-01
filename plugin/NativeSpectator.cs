using System;

internal static partial class LocalLadder
{
    internal static void Spectate(LocalDeck player, CasualOpponentPreference preference)
    {
        if (!CanStartSelected() || player == null || profile.PackRevealPending || profile.HasPendingRewardPresentation)
            throw new InvalidOperationException("The picker is busy.");
        bool classic = player.IsClassic, wild = player.IsWild;
        string pool = CasualPool(classic, wild);
        int dial = profile.SpectatorStrength;
        bool neural = dial <= NpcAiPolicy.MaxStrength && NpcAiPolicy.SupportsNeural(pool);
        string difficulty = CasualPickerLayout.Difficulty(dial <= NpcAiPolicy.MaxStrength ? CasualPickerLayout.Medium : dial);
        var lower = NpcAiPolicy.Casual(pool, neural ? NpcAiPolicy.Neural : NpcAiPolicy.Heuristic, neural ? dial : 50);
        var upper = NpcAiPolicy.Casual(pool, profile.CasualAiMode, profile.CasualAiStrength);
        NpcEncounter first, second;
        LocalDeck opponent;
        var oldLabel = opponentLabel;
        try
        {
            first = TryCasualEncounter(lower, null, out _, classic, wild, difficulty, player);
            second = TryCasualEncounter(upper, preference, out opponent, classic, wild);
        }
        finally
        {
            NpcWorldRuntime.End();
            opponentLabel = oldLabel;
        }
        if (first == null || second == null || opponent == null)
            throw new InvalidOperationException("No Casual pairing available.");
        ClientBridge.ValidateSpectatorDecks(player, opponent);
        var match = new NativeMatch(ClientBridge.Send, player, opponent, Guid.NewGuid().GetHashCode() & int.MaxValue,
            first, lower, second, upper) { IsWild = wild };
        ClientBridge.StartRunMatch(match, "watch-" + Guid.NewGuid().ToString("N"));
    }
}
