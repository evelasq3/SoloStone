extern alias TransportFixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.Model.Decisions;
using PegasusGame;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class Program
{
    // Staged two-seat check for the invisible-Taunt board-transit bug: an Illusion token (EDR_260t) drawn and summoned
    // in one packet (deck -> hand -> setaside -> play) keeps its last real zone instead of the setaside hop, so the
    // actor stays visible and blocks attacks.
    private static void BoardIdentityHistory()
    {
        foreach (bool opponent in new[] { false, true })
        {
            var capture = new Capture();
            var match = new NativeMatch(capture.Send, "mage", "showcase-demon-hunter-outcast", 7) {
                DebugScenario = DebugScenario.Parse((opponent ? "npc" : "human") + "DeckTop=EDR_260t,EDR_260t\nhumanMana=10\nnpcMana=10\nhumanBoard=CS2_182\nnpcBoard=CS2_182\nnpcHand=EDR_260"),
                BotTrace = _ => { }
            };
            match.Start();
            match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
            if (opponent) { InvokeProcess(match, EndTurnTask.Any(match.Game.Player1)); FlushFieldHistory(match); }
            var owner = opponent ? match.Game.Player2 : match.Game.Player1;
            var bodies = owner.BoardZone.Where(m => m.Card.Id == "EDR_260t").ToArray();
            Check(bodies.Length == 2, "both chained Illusions summoned");
            DumpDrawHistory("greenwing-p" + owner.PlayerId, capture, 0);
            var actorFaults = TransportFixtures::TransportInvariants.BoardActorInvariant.Validate(capture.HistorySnapshots());
            Check(actorFaults.Count == 0, "Illusion actors p" + owner.PlayerId + ": " + string.Join("; ", actorFaults));
            // Disable the native repair and reinsert the old parking hop: complete identity alone cannot show it.
            var mutated = capture.HistorySnapshots().ToArray();
            int bodyId = bodies[0].Id;
            var packet = mutated.First(p => p.List.Any(e => e.HasTagChange && e.TagChange.Entity == bodyId
                && e.TagChange.Tag == (int)GameTag.ZONE && e.TagChange.Value == (int)SabberStoneCore.Enums.Zone.PLAY));
            int move = packet.List.FindIndex(e => e.HasTagChange && e.TagChange.Entity == bodyId
                && e.TagChange.Tag == (int)GameTag.ZONE && e.TagChange.Value == (int)SabberStoneCore.Enums.Zone.PLAY);
            packet.List.Insert(move, new PowerHistoryData { TagChange = new() { Entity = bodyId, Tag = (int)GameTag.ZONE,
                Value = (int)SabberStoneCore.Enums.Zone.SETASIDE } });
            Check(TransportFixtures::TransportInvariants.BoardActorInvariant.Validate(mutated, repairNullToPlayActors: false).Any(f => f.Contains("hidden board actor")),
                "old SETASIDE shape rejected despite complete identity");
            if (opponent)
            {
                InvokeProcess(match, EndTurnTask.Any(owner)); FlushFieldHistory(match);
                var attacker = match.Game.Player1.BoardZone.Single(m => m.Card.Id == "CS2_182");
                var attacks = match.Game.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id).ToArray();
                Check(attacks.Length == 2 && attacks.All(t => bodies.Any(b => b.Id == t.Target.Id)),
                    "Taunt remains authoritative: both Illusions targetable, enemy hero/non-Taunt excluded");
            }
            var faults = NativeAdmission.ValidatePackets(capture.HistorySnapshots().Select(p => (IReadOnlyList<PowerHistoryData>)p.List));
            Check(faults.Count == 0, "Illusion admission p" + owner.PlayerId + ": " + string.Join("; ", faults));
        }
        Console.WriteLine("PASS Greenwing: chained turn-start summons, both viewers, native visibility mutation and Taunt legality");
    }
}
