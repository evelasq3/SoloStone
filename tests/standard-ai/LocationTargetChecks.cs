using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.StandardAi;

internal static class LocationTargetChecks
{
    internal static void WelcomeHome()
    {
        Db.Init();
        var deck = Matches.Decks["npc-hunter-face"];
        var game = Matches.New(deck, deck, 997, 1, true);
        var own = game.CurrentPlayer;
        var enemy = own.Opponent;
        var location = Cards.All.First(c => c.Type == CardType.LOCATION && c.Collectible
            && Db.Of(c) > 0 && Db.D[Db.Of(c)].Known);
        var a = (BoardObject)Entity.FromCard(own, location, zone: own.BoardZone);
        var b = (BoardObject)Entity.FromCard(enemy, location, zone: enemy.BoardZone);
        foreach (var loc in new[] { a, b })
        {
            loc.IsExhausted = true;
            loc[GameTag.LOCATION_ACTION_COOLDOWN] = 2;
        }
        own.BaseMana = 10;
        own.UsedMana = 0;
        var spell = Entity.FromCard(own, Cards.FromId("TIME_EVENT_997"), zone: own.HandZone);
        var options = own.Options();
        var actual = options.OfType<PlayCardTask>().Where(t => t.Source.Id == spell.Id).ToArray();
        Check(actual.Select(t => t.ActionTarget.Id).OrderBy(id => id).SequenceEqual(new[] { a.Id, b.Id }.OrderBy(id => id)),
            "the engine offers both location targets");

        var sim = Bridge.Read(game, -1);
        var moves = new int[Sim.MaxActs];
        int count = sim.Legal(moves);
        var mapped = moves.Take(count).Select(move => (Move: move, Task: Bridge.Find(sim, move, options)))
            .Where(entry => entry.Task?.Source?.Id == spell.Id).ToArray();
        Check(mapped.Select(entry => entry.Task.ActionTarget.Id).OrderBy(id => id)
            .SequenceEqual(actual.Select(t => t.ActionTarget.Id).OrderBy(id => id)),
            "the simulator maps both independently targeted plays");
        sim.Do(mapped.Single(e => e.Task.ActionTarget.Id == b.Id).Move);
        Check(sim.M(a.Id).atkN == 2 && sim.M(b.Id).atkN == 0
            && sim.M(b.Id).With(Db.Of("TIME_EVENT_997e")) && !sim.M(a.Id).With(Db.Of("TIME_EVENT_997e")),
            "the simulated spell reopens and enchants only the selected enemy location");
        Check(game.Process(actual.Single(t => t.ActionTarget.Id == b.Id))
            && a[GameTag.LOCATION_ACTION_COOLDOWN] == 2 && b[GameTag.LOCATION_ACTION_COOLDOWN] == 0,
            "the engine applies the same location refresh");
        Console.WriteLine("PASS Welcome Home! maps and reopens its chosen location on either side");
    }

    internal static void BrokenRollout()
    {
        var deck = Matches.Decks["npc-hunter-face"];
        var game = Matches.New(deck, deck, 997, 1, true);
        game.CurrentPlayer.BaseMana = 10;
        game.CurrentPlayer.UsedMana = 0;
        var player = StandardPlayer.Create(10);
        Entity.FromCard(game.CurrentPlayer, Cards.FromId("CORE_CS2_231"), zone: game.CurrentPlayer.HandZone);
        var view = Matches.View(game, game.CurrentPlayer, 10);
        var offered = player.Begin(view, out string reason);
        Check(offered != null && offered.Usable > 1,
            "rollout fixture needs multiple mapped actions: " + (reason ?? offered?.Usable.ToString()));
        int attempts = 0;
        Action<Sim> abort = _ =>
        {
            attempts++;
            throw new InvalidOperationException("planted simulator abort");
        };
        Library.Quiet.Add(abort);
        bool fellBack = false;
        try { NeuralTwinWorker.Run(view, player, 1); }
        catch (SoloStone.ClassicAi.NeuralDecisionFailure error)
            when (error.Message == "no completed evaluation within the search budget") { fellBack = true; }
        finally { Library.Quiet.Remove(abort); }

        Check(fellBack && attempts > 0, "an aborted Standard rollout yields no neural move, planted attempts=" + attempts + ", fallback=" + fellBack);
        var result = NeuralTwinWorker.Run(Matches.View(game, game.CurrentPlayer, 10), StandardPlayer.Create(10), 1);
        Check(result.Action != null && result.Nodes == 1, "a successful Standard rollout yields a neural move");
        Console.WriteLine("PASS Standard worker distinguishes one aborted rollout from one successful rollout");
    }

    internal static void MixedRollouts()
    {
        var deck = Matches.Decks["npc-hunter-face"];
        var game = Matches.New(deck, deck, 997, 1, true);
        game.CurrentPlayer.BaseMana = 10;
        game.CurrentPlayer.UsedMana = 0;
        Entity.FromCard(game.CurrentPlayer, Cards.FromId("CORE_CS2_231"), zone: game.CurrentPlayer.HandZone);
        var sim = Bridge.Read(game, -1);
        var moves = new int[Sim.MaxActs];
        int count = sim.Legal(moves);
        Check(count > 1, "mixed rollout fixture needs multiple moves");
        var allowed = new bool[count];
        bool failDeal = false;
        var seeds = new System.Collections.Generic.List<int>();
        using var input = StandardPlayer.OpenNetwork();
        var search = new Search(StandardPlayer.Read(input), (world, belief, seat, seed) =>
        {
            seeds.Add(seed);
            if (failDeal) throw new InvalidOperationException("planted deal failure");
            belief.Deal(world, seat, seed);
        });
        var belief = new Belief();
        belief.Update(sim, sim.cur);
        search.Begin(sim, belief, moves, allowed, count, 16, 3);
        allowed[0] = true;
        search.Step();
        allowed[0] = false;
        allowed[1] = true;
        search.Step();
        Check(search.Broken == 0 && search.Best(true) == 1, "both moves have successful samples");
        allowed[0] = true;
        int best = search.Best(true), other = 1 - best;
        double win = search.Win;
        failDeal = true;
        search.Step(); // A previous successful path must not receive another sample.
        failDeal = false;
        allowed[best] = false;
        Action<Sim> abort = _ => throw new InvalidOperationException("planted partial line failure");
        Library.Quiet.Add(abort);
        try { search.Step(); search.Step(); }
        finally { Library.Quiet.Remove(abort); }
        allowed[best] = true;
        Check(search.Lines == 5 && search.Broken == 3 && search.Win == win && search.Best(true) == best,
            "failed preparation and partial paths leave confidence and selection unchanged");
        Check(seeds[3] != seeds[4], "failed attempts still advance the selected move’s sample seed");
        allowed[best] = false;
        search.Step();
        allowed[best] = true;
        Check(search.Broken == 3 && search.Best(true) == other, "a subsequent completed sample can change the best move");
        Console.WriteLine("PASS mixed Standard rollouts keep failed attempts out of confidence and selection");
    }

    internal static void FailedLethalRollouts()
    {
        var deck = Matches.Decks["npc-hunter-face"];
        var game = Matches.New(deck, deck, 997, 1, true);
        game.CurrentPlayer.BaseMana = 10;
        game.CurrentPlayer.UsedMana = 0;
        var wisp = Entity.FromCard(game.CurrentPlayer, Cards.FromId("CORE_CS2_231"), zone: game.CurrentPlayer.HandZone);
        var murloc = Entity.FromCard(game.CurrentPlayer, Cards.FromId("CORE_EX1_506"), zone: game.CurrentPlayer.HandZone);
        var sim = Bridge.Read(game, -1);
        var moves = new int[Sim.MaxActs];
        int count = sim.Legal(moves);
        var alternatives = Enumerable.Range(0, count).Where(i =>
            Sim.TypeOf(moves[i]) == Sim.PLAY
            && sim.p[sim.cur].h[Sim.SrcOf(moves[i])].id is var source && (source == wisp.Id || source == murloc.Id)).ToArray();
        Check(alternatives.Length == 2, "lethal rollout fixture needs two legal plays");
        var allowed = new bool[count];
        foreach (int move in alternatives) allowed[move] = true;
        var belief = new Belief();
        belief.Update(sim, sim.cur);
        using var input = StandardPlayer.OpenNetwork();
        var net = StandardPlayer.Read(input);

        foreach (bool failDeal in new[] { true, false })
        {
            var seeds = new System.Collections.Generic.List<int>();
            var search = new Search(net, (world, hidden, seat, seed) =>
            {
                seeds.Add(seed);
                if (failDeal && seeds.Count == 2) throw new InvalidOperationException("planted continuation deal failure");
                hidden.Deal(world, seat, seed);
            });
            search.Begin(sim, belief, moves, allowed, count, 16, 3);
            Action<Sim> simulate = world =>
            {
                if (seeds.Count == 1) world.winner = sim.cur;
                if (!failDeal && seeds.Count == 2) throw new InvalidOperationException("planted lethal continuation failure");
            };
            Library.Quiet.Add(simulate);
            try
            {
                search.Step();
                int lethal = search.Best(true);
                Check(search.Broken == 0 && lethal >= 0 && search.Win == 1, "the first usable move samples a same-turn win");
                search.Step();
                Check(search.Broken == 1 && search.Best(true) == lethal && search.Win == 1,
                    "the failed continuation keeps the completed lethal sample");
                search.Step();
                Check(search.Broken == 1 && seeds[1] == unchecked(seeds[0] + 1) && seeds[2] == seeds[0],
                    "the failed lethal continuation yields to the other usable move at its first guessed world");
            }
            finally { Library.Quiet.Remove(simulate); }
        }
        Console.WriteLine("PASS failed Standard lethal continuations yield to a continuously usable alternative");
    }

    private static void Check(bool test, string reason)
    {
        if (!test) throw new InvalidOperationException("Welcome Home!: " + reason);
    }
}
