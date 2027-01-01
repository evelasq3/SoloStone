namespace SabberStoneCore.Enums { internal enum State { RUNNING, COMPLETE } }

// The runtime methods come from the plugin. Stand-ins supply scene transitions, save writes and tracker data.
internal static partial class MatchRuntimeChecks
{
    internal static void Run(Action<bool, string> check)
    {
        // NativeMatch.HotSeat is only initialized during PrepareStart.
        var coop = new NativeMatch();
        NativeCoopMode.Stage(coop);
        ClientBridge.Stage(coop);
        var failure = new TimeoutException("Gameplay never requested match state");
        check(ClientBridge.Recover(failure) && ClientBridge.Released && coop.NpcStopped
            && coop.HandoverCancelled && !NativeCoopMode.HasOwner && NativeModesMenu.Requests == 1,
            "Co-op launch timeout releases transport, handover and ownership and requests Modes");
        SceneMgr.Get().ModeShown = SceneMgr.Mode.GAME_MODE;
        NativeCoopMode.UpdateStartRecovery();
        check(NativeModesMenu.Requests == 1 && !NativeCoopMode.ReturnPending, "Settled Modes completes co-op recovery");

        var failedStart = new NativeMatch();
        NativeCoopMode.Stage(failedStart);
        ClientBridge.Stage(failedStart, requestedState: true);
        SceneMgr.Get().ModeShown = SceneMgr.Mode.GAMEPLAY;
        check(ClientBridge.Recover(new InvalidOperationException("Engine start failed")) && ClientBridge.Released
            && !NativeCoopMode.HasOwner && NativeModesMenu.Requests == 2,
            "Co-op engine start exception releases a requested stage and returns to Modes");

        var watch = new NativeMatch { Spectating = true };
        ClientBridge.Stage(watch);
        check(ClientBridge.Recover(failure) && ClientBridge.Released && watch.NpcStopped
            && SceneMgr.Get().ModeShown == SceneMgr.Mode.TOURNAMENT && NativeModesMenu.Requests == 2,
            "Spectator start failure stops both pilots and returns to the deck picker");

        var adventure = new NativeMatch { Game = new MatchGame() };
        ClientBridge.Stage(adventure);
        NativeRunModes.Stage(adventure);
        check(!NativeRunModes.InterruptFight(adventure, leftGameplay: false, disconnected: false) && NativeRunModes.Marker == "fight",
            "Adventure launch and transient scene changes keep the marker");
        check(!NativeRunModes.InterruptFight(coop, leftGameplay: true, disconnected: true) && NativeRunModes.Marker == "fight",
            "A different match cannot cancel the owned fight");
        foreach (bool disconnected in new[] { false, true })
        {
            NativeRunModes.Stage(adventure);
            check(NativeRunModes.InterruptFight(adventure, leftGameplay: !disconnected, disconnected: disconnected)
                && NativeRunModes.Marker == null && !NativeRunModes.IsStarting(adventure),
                "Departed adventure releases its fight marker for replay");
        }
        NativeRunModes.Stage(adventure);
        adventure.Game.State = SabberStoneCore.Enums.State.COMPLETE;
        check(!NativeRunModes.InterruptFight(adventure, leftGameplay: true, disconnected: true) && NativeRunModes.Marker == "fight",
            "Finished adventure retains its marker for settlement");

        coop.HotSeat = true;
        coop.Game = new MatchGame {
            Player1 = new Seat(1, "MAGE", "Fireball", 3, 8),
            Player2 = new Seat(2, "PRIEST", "Holy Nova", 5, 6),
        };
        ClientBridge.Stage(coop);
        NativeMatchTracker.Tick();
        check(NativeMatchTracker.Perspective == "Player 1|Fireball|3|Player 2|PRIEST|5|6", "Co-op tracker opens for seat one");
        coop.LocalSeat = 2;
        NativeMatchTracker.Tick();
        check(NativeMatchTracker.Perspective == "Player 2|Holy Nova|5|Player 1|MAGE|3|8", "Co-op tracker rebuilds both panels on the same match's seat swap");
        coop.LocalSeat = 1;
        NativeMatchTracker.Tick();
        check(NativeMatchTracker.Perspective == "Player 1|Fireball|3|Player 2|PRIEST|5|6", "Co-op tracker swaps back to seat one");

        // Card names: the client's own in its language, the engine's English when the client has none or runs in English.
        DefLoader.Names["CS2_029"] = "Огненный шар";
        DefLoader.Names["VAN_EX1_323"] = "Владыка Джараксус";
        DefLoader.Names["BLANK"] = " ";
        LocalNativeText.Locale = "ruRU";
        check(NativeMatchTracker.ClientName("CS2_029", "Fireball") == "Огненный шар", "Tracker names a card in the client's language");
        check(NativeMatchTracker.ClientName("EX1_323", "Lord Jaraxxus") == "Владыка Джараксус", "Tracker reads the card the client shows");
        check(NativeMatchTracker.ClientName("MISSING", "New Card") == "New Card" && NativeMatchTracker.ClientName("BLANK", "Blank") == "Blank",
            "Tracker keeps the English name of a card the client can't name");
        DefLoader.Names["VAN_EX1_323"] = "VAN_EX1_323";
        check(NativeMatchTracker.ClientName("EX1_323", "Lord Jaraxxus") == "Lord Jaraxxus",
            "Tracker keeps the English name when the client echoes the transport card id");
        DefLoader.Names["VAN_EX1_323"] = "Владыка Джараксус";
        DefLoader.Missing = true;
        check(NativeMatchTracker.ClientName("CS2_029", "Fireball") == "Fireball", "Tracker keeps the English name when DefLoader is null");
        DefLoader.Missing = false;
        DefLoader.Broken = true;
        check(NativeMatchTracker.ClientName("CS2_029", "Fireball") == "Fireball", "Tracker keeps the English name when the client's lookup fails");
        DefLoader.Broken = false;
        coop.LocalSeat = 2;
        NativeMatchTracker.Tick();
        check(NativeMatchTracker.Perspective == "Player 2|Holy Nova|5|Player 1|Маг|3|8", "Opponent tracker names the class in the client's language");
        LocalNativeText.Locale = null;
        check(NativeMatchTracker.ClientName("CS2_029", "Fireball") == "Fireball", "Tracker keeps the engine's names in an English client");

        // Co-op victory settlement guard: null profile, transient throw, debug flag, and duplicate callbacks.
        var rewardProfile = new CoopRewardProfile();
        NativeUIProbe.RewardProfile = rewardProfile;
        NativeCrafting.DustRefreshes = 0;
        NativeUIProbe.CosmeticRefreshes = 0;
        NativeCoopMode.ResetSettlement("nefarian-rises");

        var defeat = new NativeMatch { MatchId = "coop-1" };
        ClientBridge.Stage(defeat);
        check(!NativeCoopMode.Settle(victory: false) && rewardProfile.Calls.Count == 0,
            "Co-op defeat does not record a win");

        NativeUIProbe.RewardProfile = null;
        check(!NativeCoopMode.Settle(victory: true) && rewardProfile.Calls.Count == 0 && !NativeCoopMode.IsSettled("coop-1"),
            "Co-op settlement with null profile returns false without marking settled");
        NativeUIProbe.RewardProfile = rewardProfile;
        check(NativeCoopMode.Settle(victory: true) && rewardProfile.Calls.Count == 1
            && rewardProfile.Calls[0] == ("nefarian-rises", false)
            && NativeCrafting.DustRefreshes == 1 && NativeUIProbe.CosmeticRefreshes == 1,
            "Co-op settlement retries cleanly after null profile and refreshes dust/cosmetics");
        check(!NativeCoopMode.Settle(victory: true) && rewardProfile.Calls.Count == 1,
            "Duplicate co-op settlement callback for the same match is ignored");

        var flaky = new NativeMatch { MatchId = "coop-2", DebugScenario = "test" };
        ClientBridge.Stage(flaky);
        rewardProfile.ThrowNext = true;
        int warningsBefore = NativeCoopMode.WarningCount;
        check(!NativeCoopMode.Settle(victory: true) && NativeCoopMode.WarningCount == warningsBefore + 1
            && !NativeCoopMode.IsSettled("coop-2") && rewardProfile.Calls.Count == 1,
            "Transient co-op write failure logs warning and leaves match unsettled for retry");
        check(NativeCoopMode.Settle(victory: true) && rewardProfile.Calls.Count == 2
            && rewardProfile.Calls[1] == ("nefarian-rises", true)
            && NativeCrafting.DustRefreshes == 2 && NativeUIProbe.CosmeticRefreshes == 2,
            "Co-op settlement retry on Continue succeeds with debug flag preserved");
        check(!NativeCoopMode.Settle(victory: true) && rewardProfile.Calls.Count == 2,
            "Duplicate retry after successful co-op settlement is a no-op");
    }

    private sealed class NativeMatch
    {
        internal bool Spectating, HotSeat, NpcStopped, HandoverCancelled;
        internal int LocalSeat = 1;
        internal string MatchId = "match", DebugScenario;
        internal MatchGame Game;
        internal Seat LocalSeatController => LocalSeat == 1 ? Game.Player1 : Game.Player2;
        internal Seat OtherSeatController => LocalSeat == 1 ? Game.Player2 : Game.Player1;
        internal string PlayerDeckName => "Deck";
        internal string OpponentName => "Opponent";
        internal static string TransportCardId(string id) => id == "EX1_323" ? "VAN_EX1_323" : id;
        internal void StopNpc() => NpcStopped = true;
        internal void CancelHandover() => HandoverCancelled = true;
    }
    private sealed class MatchGame
    {
        internal Seat Player1, Player2;
        internal SabberStoneCore.Enums.State State;
    }
    private sealed record Seat(int PlayerId, string Class, string DeckCard, int Hand, int Deck)
    {
        internal Hero Hero => new(new TestCard("", Class));
        internal TestCard[] DeckCards => new[] { new TestCard(DeckCard, Class) };
        internal Zone HandZone => new(Hand);
        internal Zone DeckZone => new(Deck);
    }
    private sealed record Hero(TestCard Card);
    private sealed record TestCard(string Id, string Class);
    private sealed record Zone(int Count);

    private static partial class ClientBridge
    {
        private static NativeMatch match;
        private static readonly Logger log = new();
        private static bool Watching => match?.Spectating == true;
        private static string matchId;
        private static bool staged, requested, localConnected, npcGameplaySeen, gameplayDisconnected;
        private static Action StartMatch, Option, Choices, Concede;
        private static IDisposable playtestRecord;
        internal static NativeMatch CurrentMatch => match;
        internal static bool ClientKnowsCard(string id) => DefLoader.Names.ContainsKey(NativeMatch.TransportCardId(id));
        internal static bool Released => match == null && matchId == null && !staged && !requested && !localConnected
            && !npcGameplaySeen && !gameplayDisconnected && StartMatch == null && Option == null && Choices == null && Concede == null;
        internal static bool Recover(Exception error) => RecoverSpecialMatchStart(error);
        internal static void Stage(NativeMatch active, bool requestedState = false)
        {
            match = active; matchId = "match"; staged = localConnected = true;
            requested = requestedState;
            StartMatch = Option = Choices = Concede = () => { };
        }
    }
    private static partial class NativeRunModes
    {
        private enum FightPhase { None, Staged, Ended }
        private static FightPhase phase;
        private static NativeMatch fightMatch;
        private static string fightId;
        private sealed record RunEngine(string Definition, int Difficulty);
        private static RunEngine fightEngine;
        private static bool fightIsBonus, leaving, petMomentAttempted;
        private static int? fightXp;
        private static (string Definition, string Id, bool Bonus, int Difficulty)? failedStart;
        internal static string Marker;
        internal static void Stage(NativeMatch match)
        {
            phase = FightPhase.Staged; fightId = Marker = "fight"; fightMatch = match; fightEngine = new("run", 0);
        }
        private static void Trace(string message) { }
        private static void FlushFailedStart() { if (failedStart?.Id == Marker) Marker = null; failedStart = null; }
        internal static void RecoverStartFailure(NativeMatch match, Exception error) => throw error;
    }
    private static class NativeDuelsMode
    {
        internal static bool IsStarting(NativeMatch match) => false;
        internal static void RecoverStartFailure(NativeMatch match, Exception error) => throw error;
    }
    private static partial class NativeCoopMode
    {
        private sealed record CoopDef(string Id);
        private static CoopDef Current;
        private static string settledCoopMatchId;
        private static NativeMatch owner;
        private static object resultScreen, seats;
        private static bool returnToModes;
        private static readonly Logger log = new();
        internal static int WarningCount => log.Warnings;
        internal static bool HasOwner => owner != null || resultScreen != null || seats != null;
        internal static bool ReturnPending => returnToModes;
        internal static bool IsSettled(string matchId) => settledCoopMatchId == matchId;
        internal static void ResetSettlement(string coopId) { Current = new CoopDef(coopId); settledCoopMatchId = null; }
        internal static bool Settle(bool victory) => TrySettleCoopWin(victory);
        internal static void Stage(NativeMatch match) { owner = match; seats = new object(); }
        internal static string SeatName(int seat) => "Player " + seat;
        private static void RestoreAudio() { }
    }
    private sealed class CoopRewardProfile
    {
        internal bool ThrowNext;
        internal readonly List<(string Id, bool Debug)> Calls = new();
        internal void RecordCoopWin(string id, bool debug)
        {
            if (ThrowNext) { ThrowNext = false; throw new IOException("simulated write failure"); }
            Calls.Add((id, debug));
        }
    }
    private sealed class Logger
    {
        internal int Warnings;
        internal void LogError(string message) { }
        internal void LogWarning(string message) => Warnings++;
    }
    private static class LocalLadder { internal static void RewardPresentationComplete() { } }
    private static class NativeModesMenu { internal static int Requests; internal static void Open() => Requests++; }
    private static class NativeCrafting
    {
        internal static int DustRefreshes;
        internal static void RefreshProfileDust(CoopRewardProfile profile) => DustRefreshes++;
    }
    private static class NativeUIProbe
    {
        internal static void Navigate(SceneMgr.Mode mode) => SceneMgr.Get().ModeShown = mode;
        internal static CoopRewardProfile RewardProfile;
        internal static int CosmeticRefreshes;
        internal static void RefreshCosmetics(bool notifyPetXp) => CosmeticRefreshes++;
        internal static bool SceneSettled => !SceneMgr.Get().IsTransitionNowOrPending();
    }
    private sealed class SceneMgr
    {
        internal enum Mode { GAMEPLAY, GAME_MODE, TOURNAMENT }
        private static readonly SceneMgr instance = new();
        internal Mode ModeShown;
        internal static SceneMgr Get() => instance;
        internal Mode GetMode() => ModeShown;
        internal bool IsTransitionNowOrPending() => false;
    }

    private static class NativeStrings
    {
        internal static string Resolve(string key, string localized, string english) =>
            string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal) ? english : localized;
        internal static string ClassName(string english) => LocalNativeText.Locale == "ruRU" && english == "MAGE" ? "Маг" : english;
    }
    private static class LocalNativeText
    {
        internal static string Locale;
        internal static string ClientLocale() => Locale;
    }
    private sealed class DefLoader
    {
        internal static readonly Dictionary<string, string> Names = new();
        internal static bool Broken, Missing;
        internal static DefLoader Get() => Missing ? null : new();
        internal EntityDef GetEntityDef(string id) => Broken ? throw new InvalidOperationException("definitions unavailable") : new(Names[id]);
    }
    private sealed record EntityDef(string Name) { internal string GetName() => Name; }

    private static partial class NativeMatchTracker
    {
        private static readonly Settings settings = new();
        private static bool failed;
        private static NativeMatch tracked;
        private static int trackedSeat, friendlyHand;
        private static string deckName, opponentName, opponentClass, view;
        private static (int Hand, int Deck) opponent;
        internal static string Perspective => string.Join("|", deckName, view, friendlyHand, opponentName, opponentClass, opponent.Hand, opponent.Deck);
        private static void Forget() { tracked = null; view = null; opponent = default; }
        private static string Describe(string id) => id;
        private static void LoadStats(string opponentClass) { }
        private static void Fail(Exception error) { failed = true; throw error; }
        private sealed class Settings { internal bool AnyTracker => true; }
        private static class MatchOverlay { internal static bool InMatch() => true; }
        private static class NativeCardHistory { internal static void Sweep() { } }
        private static class NativeTrackerPreview { internal static void Sweep() { } }
        private static class DeckTrackerRows
        {
            internal static string Decklist(List<string> cards, Func<string, string> describe) => describe(cards.Single());
        }
        private static class OpponentTrackerRows
        {
            internal static (int, int) Build(object revealed, object created, int hand, int deck, Func<string, string> describe) => (hand, deck);
        }
        private static class DeckStatsText { internal static string ClassName(string name) => name; }
    }
}
