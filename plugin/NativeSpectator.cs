using System;

internal static partial class LocalLadder
{
    internal static void Spectate(LocalDeck player, CasualOpponentPreference preference)
    {
        if (!CanStartSelected() || player == null || profile.PackRevealPending || profile.HasPendingRewardPresentation)
            throw new InvalidOperationException("The picker is busy.");
        bool classic = player.IsClassic, wild = player.IsWild;
        string difficulty = CasualPickerLayout.Difficulty(profile.SpectatorStrength);
        NpcEncounter first, second;
        LocalDeck opponent;
        var oldLabel = opponentLabel;
        try
        {
            first = TryCasualEncounter(null, out _, classic, wild, difficulty, player);
            second = TryCasualEncounter(preference, out opponent, classic, wild);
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
            first, second) { IsWild = wild };
        ClientBridge.StartRunMatch(match, "watch-" + Guid.NewGuid().ToString("N"));
    }
}
