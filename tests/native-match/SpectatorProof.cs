using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Enums;

internal static partial class Program
{
    private static void SpectatorProof(string format, int pairs)
    {
        if (pairs < 1) throw new ArgumentOutOfRangeException(nameof(pairs));
        bool previous = NativeMatch.ClockFreeBot;
        try
        {
            NativeMatch.ClockFreeBot = true;
            NpcTurnRunnerTests.OffTurnOffer();
            var world = NpcWorldIntegrationTests.Generate();
            NpcWorldRuntime.Install(world, new LadderMatchmaker(world));
            SpectatorPairs(format, pairs, world);
        }
        finally
        {
            NativeMatch.ClockFreeBot = previous;
            NpcWorldRuntime.Uninstall();
        }
    }

    private static void InspectFirstView(NativeMatch match, string seat, int player, HashSet<int> checkedSeats)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var driver = typeof(NativeMatch).GetField(seat, flags).GetValue(match);
        var pilot = (IGoldenPilotHost)driver.GetType().GetField("Pilot", flags).GetValue(driver);
        var options = pilot.Options;
        var create = options.FairViewFactory;
        options.FairViewFactory = (game, owner, seed, style) =>
        {
            options.FairViewFactory = create;
            var view = create(game, owner, seed, style);
            var masked = view.FingerprintGame;
            var other = player == 1 ? masked.Player2 : masked.Player1;
            if (owner == player && other.HandZone.Count > 0 && other.HandZone.All(card =>
                card.Card.Id == "GAME_005" || card is SabberStoneCore.Model.Entities.Unknown && string.IsNullOrEmpty(card.Card.Id)))
                checkedSeats.Add(player);
            return view;
        };
    }

    private static void SpectatorPairs(string format, int pairs, NpcWorld world)
    {
        bool classic = format == "classic", wild = format == "wild";
        if (!classic && !wild && format != "standard") throw new ArgumentException(nameof(format));
        var decks = classic ? LocalDecks.ClassicStarters : LocalDecks.PlayerCoreStarterDecks;
        for (int game = 0; game < pairs; game++)
        {
            int seed = 9273 + game;
            LocalDeck Pick(int i)
            {
                var deck = decks[i % decks.Count];
                return wild ? new LocalDeck(deck.Name, deck.Hero, deck.CardIds.ToArray(), wild: true) : deck;
            }
            var a = Pick(game);
            var b = game % 3 == 0 ? a : Pick(game + 1);
            var source = NpcWorldRuntime.Matchmaker.Next(new MatchRequest(seed, 0, 120, 1500, null, null));
            NpcEncounter Seat(LocalDeck deck, NpcDifficultyLevel difficulty)
            {
                var picked = CasualOpponent.Shape(
                    NpcDifficultyShaper.Shape(source, difficulty, 0, world, CasualProfiles.Build),
                    CasualOpponent.Entry("shared", deck), CasualOpponent.ChosenReason);
                var budget = difficulty == NpcDifficulties.Easy ? new Budget(32, 12, 3, 1, 1, 2, 2)
                    : new Budget(64, 24, 6, 2, 1, 4, 3);
                return new NpcEncounter(picked.Npc, picked.Deck, picked.Skill, picked.Personality,
                    picked.Profile.WithBudget(budget), picked.Rating, picked.MatchSeed, picked.Reason, picked.Difficulty);
            }
            Console.WriteLine($"Starting {format} pair {game + 1}: {a.Id} / {b.Id}");
            var first = Seat(a, NpcDifficulties.Easy);
            var second = Seat(b, NpcDifficulties.Medium);
            Check(first.Profile != second.Profile && first.Profile.Budget.TurnNodes != second.Profile.Budget.TurnNodes, "mirror seats have independent skill profiles");
            List<string> Play(bool visible)
            {
                var moves = new List<string>();
                var capture = new Capture();
                int lastTurn = -1;
                var match = new NativeMatch(capture.Send, a, b, seed, first, second) {
                    MatchId = "watch-" + seed, SynchronousNpc = true, ShowBothHands = visible, NpcClock = () => 0,
                    SpectatorAction = (seat, action) => moves.Add(seat + " " + action)
                };
                try
                {
                    var checkedSeats = new HashSet<int>();
                    InspectFirstView(match, "bottom", 1, checkedSeats);
                    InspectFirstView(match, "top", 2, checkedSeats);
                    match.Start();
                    var rows = capture.HistorySnapshots().SelectMany(packet => packet.List).ToList();
                    bool Named(int id, string name) => rows.Any(row =>
                        row.HasFullEntity && row.FullEntity.Entity == id && row.FullEntity.Name == name ||
                        row.HasShowEntity && row.ShowEntity.Entity == id && row.ShowEntity.Name == name);
                    var lower = match.Game.Player1.HandZone;
                    var upper = match.Game.Player2.HandZone;
                    Check(lower.Count > 0 && lower.All(card => Named(card.Id, card.Card.Id)), "bottom hand missing from opening");
                    Check(upper.Count > 0 && upper.All(card => Named(card.Id, card.Card.Id) == visible),
                        "top hand did not follow spectator visibility");
                    for (int tick = 0; tick < 1200 && match.Game.State != State.COMPLETE; tick++)
                    {
                        if (lastTurn != match.Game.Turn && match.Game.Turn % 5 == 0)
                            Console.WriteLine($"  visible={visible} turn={lastTurn = match.Game.Turn} moves={moves.Count}");
                        match.TickNpc();
                    }
                    Check(checkedSeats.SetEquals(new[] { 1, 2 }), "both pilots must search with the other opening hand hidden");
                    Check(match.Game.State == State.COMPLETE && moves.Count > 2, "spectator stalled " + seed);
                    moves.Add(match.Game.Player1.PlayState + "/" + match.Game.Player2.PlayState);
                    return moves;
                }
                finally { match.StopNpc(); }
            }
            var shown = Play(true);
            Check(shown.SequenceEqual(Play(false)), "spectator visibility changed play " + seed);
            Console.WriteLine($"PASS {format} pair {game + 1}: {shown.Count - 1} moves, {shown.Last()}");
        }
    }
}
