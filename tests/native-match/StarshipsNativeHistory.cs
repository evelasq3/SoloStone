using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

internal static partial class Program
{
    private static void StarshipsNativeHistory()
    {
        foreach (int seat in new[] { 1, 2 })
            StarshipsNativeSeat(seat);
        Console.WriteLine("PASS native-wild-starships: both human seats, Piece drag prediction (R1-R7), launchpad client tags, TRIGGER/slot-1 launch blocks, cancellation & stale submissions");
    }

    private static void StarshipsNativeSeat(int humanSeat)
    {
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, "warrior", "mage", 1935 + humanSeat)
        {
            DebugScenario = DebugScenario.Parse("hotSeat=1\nhumanSeat=first"),
            StartingPlayer = 1
        };
        match.Start();
        match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
        if (humanSeat == 2)
        {
            SendEndTurn(match, capture);
            Check(match.LocalSeat == 2 && match.Game.CurrentPlayer == match.Game.Player2,
                "seat 2 handoff selects Player 2 as active human seat");
        }

        var game = match.Game;
        var owner = humanSeat == 1 ? game.Player1 : game.Player2;
        Check(match.LocalSeat == humanSeat && game.CurrentPlayer == owner, $"active seat is {humanSeat}");

        void RefreshOptions()
        {
            FlushFieldHistory(match);
            typeof(NativeMatch).GetMethod("SendHumanOptions", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(match, null);
        }

        void PlayDraggedMinion(string cardId, int position)
        {
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            while (owner.HandZone.Count >= 9) owner.HandZone.Remove(owner.HandZone.First());
            var card = Generic.DrawCard(owner, Cards.FromId(cardId));
            RefreshOptions();
            var options = capture.Last<AllOptions>(14);
            int idx = options.Options.FindIndex(o => o.MainOption?.Id == card.Id && o.MainOption.PowerKeyword == 0);
            Check(idx >= 0, $"seat {humanSeat}: play option missing for {cardId}");
            match.SendOption(options.Id, idx, 0, -1, position);
            Check(card.Zone == owner.BoardZone, $"seat {humanSeat}: dragged {cardId} entered play");
        }

        // Play Starship Pieces via real dragged hand plays (exercises Piece drag prediction / R7).
        PlayDraggedMinion("GDB_100", 1); // Arkonite Defense Crystal (3/4 Taunt)
        PlayDraggedMinion("SC_403a", 2); // Viking (2/1, STARSHIP_LAUNCH_TRIGGER=4013)
        PlayDraggedMinion("GDB_466", 3); // Gravitational Displacer (4/5, TRIGGER_VISUAL=32)

        int buildCursor = capture.WirePackets.Count;
        foreach (var piece in owner.BoardZone.Interactable.Where(StarshipRules.IsStarshipPiece).ToArray())
        {
            piece.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }
        FlushFieldHistory(match);

        var pad = StarshipRules.BuildingStarship(owner);
        string expectedShipId = humanSeat == 1 ? "SC_999t" : "GDB_100t2";
        Check(pad != null && pad.Card.Id == expectedShipId && StarshipRules.PieceCount(pad) == 3,
            $"seat {humanSeat}: launchpad assembled 3 pieces on {expectedShipId} (got {pad?.Card.Id})");
        Check(pad[StarshipRules.LaunchpadTag] == 1 && pad[GameTag.UNTOUCHABLE] == 1 && pad[GameTag.HIDE_STATS] == 1,
            $"seat {humanSeat}: launchpad carries LAUNCHPAD=1, UNTOUCHABLE=1, HIDE_STATS=1");

        // Verify launchpad creation packet carries client waiting-state tags.
        var buildRows = capture.HistorySnapshots(buildCursor).SelectMany(p => p.List).ToList();
        var padFull = buildRows.FirstOrDefault(r => r.HasFullEntity && r.FullEntity.Entity == pad.Id)?.FullEntity;
        Check(padFull != null
            && padFull.Tags.Any(t => t.Name == (int)StarshipRules.LaunchpadTag && t.Value == 1)
            && padFull.Tags.Any(t => t.Name == (int)GameTag.UNTOUCHABLE && t.Value == 1)
            && padFull.Tags.Any(t => t.Name == (int)GameTag.HIDE_STATS && t.Value == 1),
            $"seat {humanSeat}: launchpad FULL_ENTITY must publish LAUNCHPAD=1, UNTOUCHABLE=1, HIDE_STATS=1");

        // Offer native launch option with GDB_905 sub-option.
        owner.BaseMana = 10;
        owner.UsedMana = 0;
        RefreshOptions();
        var launchOptions = capture.Last<AllOptions>(14);
        int launchIndex = launchOptions.Options.FindIndex(o => o.MainOption?.Id == pad.Id);
        Check(launchIndex >= 0, $"seat {humanSeat}: launchpad POWER option must be offered");
        var launchOpt = launchOptions.Options[launchIndex];
        var launchActor = StarshipRules.LaunchActor(pad);
        Check(launchActor != null && launchOpt.SubOptions.Count == 1 && launchOpt.SubOptions[0].Id == launchActor.Id,
            $"seat {humanSeat}: launchpad option must carry GDB_905 sub-option");

        // Illegal / cancelled / malformed submissions must reject without mutating state.
        void ExpectReject<TException>(string label, int optId, int idx, int target, int sub, int pos) where TException : Exception
        {
            bool threw = false;
            try { match.SendOption(optId, idx, target, sub, pos); }
            catch (TException) { threw = true; }
            Check(threw, $"seat {humanSeat}: {label} must throw {typeof(TException).Name}");
            Check(pad.IsLaunchpad && StarshipRules.LaunchedCount(owner) == 0 && owner.UsedMana == 0,
                $"seat {humanSeat}: {label} must not mutate launchpad, launch count, or mana");
        }

        ExpectReject<ArgumentException>("missing sub-option (-1)", launchOptions.Id, launchIndex, 0, -1, 0);
        ExpectReject<ArgumentException>("out-of-range sub-option (1)", launchOptions.Id, launchIndex, 0, 1, 0);
        ExpectReject<ArgumentException>("non-zero target", launchOptions.Id, launchIndex, owner.Hero.Id, 0, 0);
        ExpectReject<ArgumentException>("non-zero position", launchOptions.Id, launchIndex, 0, 0, 1);
        ExpectReject<InvalidOperationException>("stale option id", launchOptions.Id - 1, launchIndex, 0, 0, 0);

        // Cancel launch locally, take another action (Play Wisp) so option decision advances, then reject stale launch option!
        int staleOptionId = launchOptions.Id;
        int staleLaunchIndex = launchIndex;
        PlayDraggedMinion("CS2_231", 1);
        ExpectReject<InvalidOperationException>("post-cancel stale launch submission", staleOptionId, staleLaunchIndex, 0, 0, 0);

        // Now perform a valid native launch with fresh options.
        owner.BaseMana = 10;
        owner.UsedMana = 0;
        RefreshOptions();
        var freshOptions = capture.Last<AllOptions>(14);
        int freshLaunchIndex = freshOptions.Options.FindIndex(o => o.MainOption?.Id == pad.Id);
        Check(freshLaunchIndex >= 0, $"seat {humanSeat}: fresh launch option present after cancel + play");

        int launchCursor = capture.WirePackets.Count;
        match.SendOption(freshOptions.Id, freshLaunchIndex, 0, 0, 0);

        Check(!pad.IsLaunchpad && pad[GameTag.UNTOUCHABLE] == 0 && pad[GameTag.HIDE_STATS] == 0,
            $"seat {humanSeat}: launched Starship cleared LAUNCHPAD/UNTOUCHABLE/HIDE_STATS");
        Check(StarshipRules.LaunchedCount(owner) == 1 && owner.UsedMana == 5,
            $"seat {humanSeat}: launch recorded once and spent 5 mana");

        var ships = owner.BoardZone.Interactable.Where(StarshipRules.IsStarship).ToArray();
        Check(ships.Length == 2 && ships.All(s => s[StarshipRules.LaunchTriggerTag] == 0),
            $"seat {humanSeat}: Displacer copied launched Starship and both cleared LaunchTriggerTag");

        // Verify wire packets for launch transition and TRIGGER/EffectIndex=1 launch blocks.
        var launchRows = capture.HistorySnapshots(launchCursor).SelectMany(p => p.List).ToList();
        Check(launchRows.Any(r => r.HasTagChange && r.TagChange.Entity == pad.Id
            && r.TagChange.Tag == (int)GameTag.UNTOUCHABLE && r.TagChange.Value == 0),
            $"seat {humanSeat}: wire TAG_CHANGE clears UNTOUCHABLE to 0");
        Check(launchRows.Any(r => r.HasTagChange && r.TagChange.Entity == pad.Id
            && r.TagChange.Tag == (int)GameTag.HIDE_STATS && r.TagChange.Value == 0),
            $"seat {humanSeat}: wire TAG_CHANGE clears HIDE_STATS to 0");

        var triggerBlocks = launchRows.Where(r => r.HasPowerStart
            && r.PowerStart.Source == pad.Id
            && (int)r.PowerStart.Type == (int)BlockType.TRIGGER).Select(r => r.PowerStart).ToArray();
        Check(triggerBlocks.Any(b => b.TriggerKeyword == (int)StarshipRules.LaunchTriggerTag
                && b.EffectIndex == 1 && b.Target == 0 && b.SubOption == -1),
            $"seat {humanSeat}: Viking launch block emitted as TRIGGER/slot=1/target=0/sub=-1/kw=4013");
        Check(triggerBlocks.Any(b => b.TriggerKeyword == (int)GameTag.TRIGGER_VISUAL
                && b.EffectIndex == 1 && b.Target == 0 && b.SubOption == -1),
            $"seat {humanSeat}: Displacer launch block emitted as TRIGGER/slot=1/target=0/sub=-1/kw=32");
        Check(!launchRows.Any(r => r.HasPowerStart && r.PowerStart.Source == pad.Id
            && (int)r.PowerStart.Type == (int)BlockType.POWER && r.PowerStart.Target != 0),
            $"seat {humanSeat}: no launch effect emitted as POWER targeting enchantment");

        // Full R1-R7 NativeAdmission packet validation across the entire seat transcript (including Piece drags & launch).
        var faults = NativeAdmission.ValidatePackets(
            capture.HistorySnapshots().Select(p => (IReadOnlyList<PowerHistoryData>)p.List));
        Check(faults.Count == 0,
            $"seat {humanSeat}: NativeAdmission R1-R7 faults: " + string.Join("; ", faults.Take(5)));
        capture.SerializeAll();
    }
}
