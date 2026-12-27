// Regression tests for the BOARD_ACTOR_INVARIANT tracker: actor absence must end when the actors are seen
// live, even while presentation is busy, stale ':missing' and companion mismatches must not be re-emitted once
// satisfied by live state, visibility must match player ownership, and per-match counters/maxima reset on matchId change.
internal static class BoardActorFaultTests
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception("board actor fault: " + name); checks++; }
        const string missing25 = "player1:boardActor:25:missing";
        var visible25 = new TestControlProtocol.BoardActorState {
            Present = true, Live = true, Shown = true, CardId = "CS2_231", Position = 1, Attack = 1, Health = 1 };
        TestControlProtocol.BoardActorState actor25Visible(int player, int id) => player == 1 && id == 25 ? visible25 : null;

        // Frame A: a drained missing verdict opens the episode. Frame B: presentation busy but the actor is already
        // live and shown, so the absence ends there. Frame C: the board finally drains; the drained settlement is
        // reported as before, but actor absence stops at B.
        var tracker = new BoardActorFaultTracker();
        var failed = tracker.Observe("m1", true, false, missing25, 100, 0f).Sample;
        Check(failed.Status == "failed" && failed.Match == "m1" && failed.Faults == missing25
            && failed.Seconds == 0f && failed.ActorSeconds == 0f, "failed opens the episode");
        var quiet = tracker.Observe("m1", false, false, null, 160, 1f, actor25Visible).Sample;
        Check(quiet == null, "busy sample with the actor live emits nothing");
        var blocked = tracker.Observe("m1", false, false, null, 460, 6f, actor25Visible).Sample;
        Check(blocked == null && tracker.Persisting == 0, "long busy cascade after the actor appeared emits no persisting");
        var recovered = tracker.Observe("m1", true, false, null, 500, 8f).Sample;
        Check(recovered.Status == "recovered" && recovered.Seconds == 8f && recovered.ActorSeconds == 1f,
            "actor absence ends at B (1 s) while drained settlement stays 8 s");
        Check(tracker.Episodes == 1 && tracker.Recovered == 1 && tracker.Persisting == 0
            && tracker.LongestRecoveredSeconds == 8f && tracker.LongestActorAbsenceSeconds == 1f,
            "per-match maxima separate settlement from absence");
        Check(tracker.Summary(500, 8f).Contains("longestActorAbsenceSeconds=1.0") && !tracker.Active,
            "summary reports the absence maximum additively");
        Check(recovered.Format(500).Contains("status=recovered episodeFrames=400 episodeSeconds=8.0 actorAbsenceSeconds=1.0"),
            "episode log reports both durations");

        // Finding 1: real BoardDifferences output for an absent actor emits missing + card + position + attack + health.
        // Once the live actor matches expected, no false persisting event fires; if position still differs, only the
        // unresolved position mismatch persists while actor absence ends at the first visible frame.
        var expected25 = new TestControlProtocol.BoardActorState {
            Present = true, Live = true, Shown = true, CardId = "CS2_231", Position = 1, Attack = 1, Health = 1 };
        var absent25 = new TestControlProtocol.BoardActorState();
        string realMissing = string.Join("|", TestControlProtocol.BoardDifferences(1, 25, expected25, absent25));
        Check(realMissing.Contains(":missing") && realMissing.Contains(":card:") && realMissing.Contains(":position:")
            && realMissing.Contains(":attack:") && realMissing.Contains(":health:"), "fixture uses full BoardDifferences output");
        var realTracker = new BoardActorFaultTracker();
        realTracker.Observe("m1", true, false, realMissing, 100, 0f);
        Check(realTracker.Observe("m1", false, false, null, 160, 1f, actor25Visible).Sample == null,
            "full absent diff resolves on matching visible live actor");
        Check(realTracker.Observe("m1", false, false, null, 460, 6f, actor25Visible).Sample == null && realTracker.Persisting == 0,
            "matching visible live actor emits no false persisting for companion card/position/attack/health diffs");
        Check(realTracker.Observe("m1", true, false, null, 500, 8f).Sample.ActorSeconds == 1f,
            "full absent diff stops actor absence at first matching visible frame");

        var wrongPos25 = new TestControlProtocol.BoardActorState {
            Present = true, Live = true, Shown = true, CardId = "CS2_231", Position = 2, Attack = 1, Health = 1 };
        var posTracker = new BoardActorFaultTracker();
        posTracker.Observe("m1", true, false, realMissing, 100, 0f);
        Check(posTracker.Observe("m1", false, false, null, 160, 1f, (p, id) => p == 1 && id == 25 ? wrongPos25 : null).Sample == null,
            "visible actor with wrong position emits nothing before persist threshold");
        var posPersisting = posTracker.Observe("m1", false, false, null, 460, 6f, (p, id) => p == 1 && id == 25 ? wrongPos25 : null).Sample;
        Check(posPersisting != null && posPersisting.Status == "persisting"
            && posPersisting.Faults == "player1:boardActor:25:position:0!=1" && posPersisting.ActorSeconds == 1f,
            "only unresolved position mismatch persists while absence stops when visible");

        // Finding 2: actor 25 visible on player 2's battlefield must not close player 1's absence timer.
        var wrongSide = new BoardActorFaultTracker();
        wrongSide.Observe("m1", true, false, missing25, 100, 0f);
        wrongSide.Observe("m1", false, false, null, 160, 1f, (p, id) => p == 2 && id == 25 ? visible25 : null);
        var wrongSidePersisting = wrongSide.Observe("m1", false, false, null, 460, 6f, (p, id) => p == 2 && id == 25 ? visible25 : null).Sample;
        Check(wrongSidePersisting != null && wrongSidePersisting.Faults == missing25 && wrongSidePersisting.ActorSeconds == 6f,
            "actor visible on wrong player's battlefield does not close absence");

        // Finding 3: a subsequent busy sample with liveActor=null must not resurrect already-resolved absence faults.
        var lostCallback = new BoardActorFaultTracker();
        lostCallback.Observe("m1", true, false, missing25, 100, 0f);
        lostCallback.Observe("m1", false, false, null, 160, 1f, actor25Visible);
        Check(lostCallback.Observe("m1", false, false, null, 460, 6f, null).Sample == null && lostCallback.Persisting == 0,
            "null liveActor callback after resolution does not resurrect stale missing or fire persisting");
        var lostRecovered = lostCallback.Observe("m1", true, false, null, 500, 8f).Sample;
        Check(lostRecovered.ActorSeconds == 1f && lostRecovered.Seconds == 8f,
            "null liveActor callback after resolution keeps absence closed at 1 s");

        var transitioning = new BoardActorFaultTracker();
        var actor = new TestControlProtocol.BoardActorState();
        TestControlProtocol.BoardActorState ActorState(int player, int id) => player == 1 && id == 25 ? actor : null;
        transitioning.Observe("m1", true, false, missing25, 100, 0f);
        actor.Present = actor.Live = true;
        transitioning.Observe("m1", false, false, null, 160, 1f, ActorState);
        Check(transitioning.LongestActorAbsenceSeconds == 0f, "a live but hidden actor leaves the absence open");
        actor.Shown = true;
        transitioning.Observe("m1", false, false, null, 280, 3f, ActorState);
        var shown = transitioning.Observe("m1", true, false, null, 400, 5f).Sample;
        Check(shown.ActorSeconds == 3f && shown.Seconds == 5f && transitioning.LongestActorAbsenceSeconds == 3f,
            "absence includes the hidden phase and ends at the first visible busy sample");

        // Without live-actor information the old contract holds: absence runs to the confirming drained sample.
        var blind = new BoardActorFaultTracker();
        blind.Observe("m1", true, false, missing25, 100, 0f);
        blind.Observe("m1", false, false, null, 460, 6f);
        var blindRecovered = blind.Observe("m1", true, false, null, 500, 8f).Sample;
        Check(blindRecovered.ActorSeconds == 8f && blind.Persisting == 1, "no visibility info keeps the old behaviour");

        // A busy persisting line drops absence reasons whose actor is visible and keeps the rest verbatim.
        var mixed = new BoardActorFaultTracker();
        const string mixedFaults = "player1:boardActor:25:missing|player1:boardActor:30:position:2!=1";
        mixed.Observe("m1", true, false, mixedFaults, 100, 0f);
        var persisting = mixed.Observe("m1", false, false, null, 460, 6f, actor25Visible).Sample;
        Check(persisting.Status == "persisting" && persisting.Faults == "player1:boardActor:30:position:2!=1",
            "persisting keeps the real mismatch and stops re-emitting the stale ':missing'");
        var stale = new BoardActorFaultTracker();
        stale.Observe("m1", true, false, missing25, 100, 0f);
        var stalePersisting = stale.Observe("m1", false, false, null, 460, 6f).Sample;
        Check(stalePersisting.Faults == missing25, "an actor never seen live keeps the drained fault string");

        // A position mismatch joining an existing absence leaves the timer running.
        var changed = new BoardActorFaultTracker();
        changed.Observe("m1", true, false, missing25, 100, 0f);
        var changedEvent = changed.Observe("m1", true, false, mixedFaults, 340, 4f).Sample;
        var changedRecovery = changed.Observe("m1", true, false, null, 400, 5f).Sample;
        Check(changedEvent.Status == "changed" && changedEvent.ActorSeconds == 4f
            && changed.Changes == 1 && changedRecovery.ActorSeconds == 5f && changed.LongestActorAbsenceSeconds == 5f,
            "unrelated mismatch preserves the ongoing five-second absence");

        foreach (bool drained in new[] { false, true })
        {
            var repeated = new BoardActorFaultTracker();
            repeated.Observe("m1", true, false, missing25, 100, 0f);
            repeated.Observe("m1", false, false, null, 160, 1f, actor25Visible);
            repeated.Observe("m1", drained, false, drained ? missing25 : null, 280, 3f, (_, _) => null);
            var repeatedRecovery = repeated.Observe("m1", true, false, null, 400, 5f).Sample;
            Check(repeatedRecovery.ActorSeconds == 3f && repeated.LongestActorAbsenceSeconds == 3f && repeated.Episodes == 1,
                "re-disappearing actor resumes the absence timer and excludes its visible gap");
        }

        // Match transition: the active episode ends unrecovered (still reported) and the per-match scoreboard resets,
        // so maxima and totals from the previous match cannot leak into the next one.
        var perMatch = new BoardActorFaultTracker();
        perMatch.Observe("m1", true, false, missing25, 100, 0f);
        perMatch.Observe("m1", true, false, null, 300, 3f);
        perMatch.Observe("m1", true, false, missing25, 400, 5f);
        var (ended, fresh) = perMatch.Observe("m2", true, false, missing25, 500, 6f);
        Check(ended.Status == "ended-unrecovered" && ended.Match == "m1" && ended.ActorSeconds == 1f,
            "match change reports the old match's ended-unrecovered event");
        Check(perMatch.Episodes == 1 && perMatch.Recovered == 0 && perMatch.Unrecovered == 0 && perMatch.Persisting == 0
            && perMatch.Changes == 0 && perMatch.LongestRecoveredSeconds == 0f && perMatch.LongestActorAbsenceSeconds == 0f
            && perMatch.Active, "the new match counts from zero and retains its first fault");
        Check(fresh.Status == "failed" && fresh.Match == "m2" && fresh.Seconds == 0f && fresh.ActorSeconds == 0f
            && perMatch.Observe("m2", true, false, missing25, 560, 7f).Ended == null,
            "new match's first sample opens its episode and the old ending is emitted once");

        Console.WriteLine($"PASS {checks} board actor fault tracker checks");
    }
}
