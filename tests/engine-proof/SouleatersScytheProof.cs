using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class SouleatersScytheProof
{
    [GroupProof("souleaters-scythe")]
    internal static void Run()
    {
        Core2026Proof.Check(Cards.IsFormatLegal(Cards.FromId("RLK_214"), FormatType.FT_WILD)
            && !Cards.IsFormatLegal(Cards.FromId("RLK_214"), FormatType.FT_STANDARD)
            && Cards.FromId("RLK_214t").Implemented && !Cards.FromId("RLK_214t").Collectible,
            "Scythe and Bound Soul registration");
        // Duplicate Wisp deliberately allows only one physical copy to be reserved in the starting deck.
        var game = Opening(new[] { "CS2_231", "CS2_231", "CS2_182", "CS2_200", "RLK_214", "CS2_029",
            "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029" });
        var player = game.Player1;
        var reserved = player.DeckZone.Where(e => e[StartOfGameRules.ReservedForOpening] > 0).ToArray();
        Core2026Proof.Check(reserved.Length == 3 && reserved.Select(e => e.Card.Identity).Distinct().Count() == 3
            && player.HandZone.All(e => e[StartOfGameRules.ReservedForOpening] == 0)
            && player.DeckZone.All(e => e.Card.Id != "RLK_214t"), "three original distinct minions reserved, no premature Souls");
        int[] originalIds = reserved.Select(e => e.Id).ToArray();
        // Give one physical original a premium marker. The Discover offer and returned actor should preserve it.
        reserved[0][GameTag.PREMIUM] = 1;
        foreach (var branch in new[] { game.CloneExact(history: true), Game.LoadSnapshot(game.SaveSnapshot()), game })
        {
            var p = branch.Player1;
            Core2026Proof.Check(branch.Process(ChooseTask.Mulligan(p, new System.Collections.Generic.List<int>())), "replace opening cards");
            Core2026Proof.Check(p.HandZone.All(e => !originalIds.Contains(e.Id)) && p.DeckZone.Count(e => e.Card.Id == "RLK_214t") == 0,
                "mulligan cannot draw reserved minions or Souls");
            Core2026Proof.Check(branch.Process(ChooseTask.Mulligan(branch.Player2, branch.Player2.Choice.Choices.ToList())), "other seat keeps");
            branch.MainBegin();
            var souls = SouleatersScythe.Souls(p);
            Core2026Proof.Check(souls.Select(e => e.Id).OrderBy(i => i).SequenceEqual(originalIds.OrderBy(i => i))
                && souls.All(e => PayloadRules.SharedWith(e, p.PlayerId) && !PayloadRules.SharedWith(e, p.Opponent.PlayerId)),
                "physical originals retained, owner-only identity");
            Core2026Proof.Check(p.DeckZone.Concat(p.HandZone).Count(e => e.Card.Id == "RLK_214t") == 3,
                "one Soul per consumed minion");
            StartOfGameRules.Resolve(branch);
            Core2026Proof.Check(SouleatersScythe.Souls(p).Length == 3
                && p.DeckZone.Concat(p.HandZone).Count(e => e.Card.Id == "RLK_214t") == 3,
                "Scythe effect runs once");
            var own = HistoryFairOriginProof.FairGame(FairBotState.Create(branch, p.PlayerId, 17, DeckStyle.Value));
            var opponent = HistoryFairOriginProof.FairGame(FairBotState.Create(branch, p.Opponent.PlayerId, 17, DeckStyle.Value));
            Core2026Proof.Check(SouleatersScythe.Souls(own.Player1).Select(e => e.Id).SequenceEqual(souls.Select(e => e.Id))
                && SouleatersScythe.Souls(opponent.Player1).Length == 0,
                "fair view retains only owner's Scythe payload");
            foreach (var old in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(old));
            Core2026Proof.Play(branch, p, "RLK_214t");
            var options = DiscoverRealProof.Offers(branch);
            Core2026Proof.Check(options.Length == 3, "first Bound Soul offers three identities");
            int bound = reserved[0].Id;
            var selected = options.Single(e => e[DiscoverRealRules.BoundEntity] == bound);
            Core2026Proof.Check(selected[GameTag.PREMIUM] == 1, "Soul Discover retains premium");
            var pending = branch.SaveSnapshot();
            foreach (var resumed in new[] { Game.LoadSnapshot(pending), branch.CloneExact(history: true), branch })
            {
                var owner = resumed.Player1;
                DiscoverRealProof.Answer(resumed, selected.Id);
                Core2026Proof.Check(owner.HandZone.Any(e => e.Id == bound && e[GameTag.PREMIUM] == 1)
                    && SouleatersScythe.Souls(owner).Length == 2, "selected original delivered once after saved choice");
                for (int remaining = 2; remaining >= 1; remaining--)
                {
                    Core2026Proof.Play(resumed, owner, "RLK_214t");
                    var next = DiscoverRealProof.Offers(resumed);
                    Core2026Proof.Check(next.Length == remaining && next.All(e => e[DiscoverRealRules.BoundEntity] != bound), "shrinking pool");
                    DiscoverRealProof.Answer(resumed, next[0].Id);
                }
                Core2026Proof.Play(resumed, owner, "RLK_214t");
                Core2026Proof.Check(owner.Choice == null && SouleatersScythe.Souls(owner).Length == 0, "extra Soul has no effect");
            }
            branch.RestoreRewindBaseline(pending);
            Core2026Proof.Check(SouleatersScythe.Souls(branch.Player1).Length == 3
                && DiscoverRealProof.Offers(branch, branch.Player1).Length == 3,
                "rollback restores pending Discover and original pool without duplicate state");
        }

        // Another earlier Start of Game effect removes a reserved candidate. The remaining original
        // fourth minion fills the empty slot, but an added minion must never get consumed.
        var topUp = Opening(new[] { "CS2_231", "CS2_182", "CS2_200", "CS2_120", "RLK_214",
            "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029" });
        var tp = topUp.Player1;
        var lost = tp.DeckZone.First(e => e[StartOfGameRules.ReservedForOpening] > 0);
        var fourth = tp.DeckZone.Concat(tp.HandZone).OfType<Minion>()
            .Single(e => e[StartOfGameRules.ReservedForOpening] == 0);
        foreach (var p in new[] { topUp.Player1, topUp.Player2 })
            Core2026Proof.Check(topUp.Process(ChooseTask.Mulligan(p, p.Choice.Choices.ToList())), "keep before staged effect");
        if (fourth.Zone == tp.HandZone) tp.DeckZone.Add(tp.HandZone.Remove(fourth));
        tp.SetasideZone.Add(tp.DeckZone.Remove(lost));
        var addition = Entity.FromCard(tp, Cards.FromId("CS2_171"), zone: tp.DeckZone);
        topUp.MainBegin();
        var refilled = SouleatersScythe.Souls(tp);
        Core2026Proof.Check(refilled.Length == 3 && refilled.Any(e => e.Id == fourth.Id)
            && refilled.All(e => e.Id != lost.Id && e.Id != addition.Id)
            && lost[StartOfGameRules.ReservedForOpening] == 0,
            "displaced reservation tops up only from distinct original deck minions");

        // Another controller's Soul never accesses the original pool. The full opening pipeline also
        // establishes that Broxigar's own self-removal beats Scythe.
        var shortGame = Opening(new[] { "CS2_231", "TIME_020", "RLK_214", "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029" });
        B15GameSetupProof.Kept(shortGame);
        Core2026Proof.Check(SouleatersScythe.Souls(shortGame.Player1).Length == 1, "short pool excludes Broxigar's self-removal");
        shortGame.Process(EndTurnTask.Any(shortGame.Player1));
        Core2026Proof.Play(shortGame, shortGame.Player2, "RLK_214t");
        Core2026Proof.Check(shortGame.Player2.Choice == null && SouleatersScythe.Souls(shortGame.Player1).Length == 1,
            "opponent's copied Soul cannot access pool");
        Console.WriteLine("PASS souleaters-scythe: opening, mulligan, physical payload, owner privacy, persistent Discover");
    }

    private static Game Opening(string[] first)
    {
        var g = new Game(new GameConfig {
            RandomSeed = 71, StartPlayer = 1, Shuffle = false, SkipMulligan = false, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.DEMONHUNTER, Player2HeroClass = CardClass.MAGE,
            Player1Deck = first.Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_029"), 12).ToList()
        });
        g.StartGame(); return g;
    }
}
