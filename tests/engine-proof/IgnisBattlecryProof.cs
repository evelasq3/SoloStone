using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class IgnisBattlecryProof
{
    private static readonly string[] Bodies = { "TTN_060t", "TTN_060t1", "TTN_060t2" };
    private static readonly string[] Traits = { "TTN_060t3", "TTN_060t4", "TTN_060t5", "TTN_060t6", "TTN_060t9" };
    private static readonly string[][] Powers = {
        new[] { "TTN_060t7", "TTN_060t8", "TTN_060t10", "TTN_060t12", "TTN_060t13" },
        new[] { "TTN_060t7t", "TTN_060t8t", "TTN_060t10t", "TTN_060t12t", "TTN_060t13t" },
        new[] { "TTN_060t7t1", "TTN_060t8t1", "TTN_060t10t1", "TTN_060t12t1", "TTN_060t13t1" }
    };
    private static void Check(bool ok, string reason) { if (!ok) throw new InvalidOperationException("Ignis: " + reason); }
    private static Game NewGame(bool history)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 12).ToList();
        var g = new Game(new GameConfig { RandomSeed = 19, StartPlayer = 1, SkipMulligan = true,
            Shuffle = false, History = history, Logging = false, Player1Deck = deck, Player2Deck = deck.ToList() });
        g.StartGame(); g.CurrentPlayer.BaseMana = 10;
        return g;
    }

    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            var noForge = NewGame(history); var n = noForge.CurrentPlayer;
            var alreadyForged = Generic.DrawCard(n, Cards.FromId("TTN_042t"));
            Check(noForge.Process(PlayCardTask.Any(n,alreadyForged)), "playing a forged token is legal");
            Check(!ForgeCardTask.HasForged(n), "playing a pre-forged card does not count as forging");
            var inert = Generic.DrawCard(n, Cards.FromId("TTN_751"));
            Check(noForge.Process(PlayCardTask.Any(n,inert)) && n.Choice == null
                && !noForge.Resolution.HasSuspendedEffect && !n.HandZone.Any(c => IgnisWeaponRules.IsCrafted(c.Card)),
                "without payment Ignis is inert and opens no choice");

            for (int tier = 0; tier < 3; tier++) CheckChoiceFlow(history,tier);
        }
        Console.WriteLine("PASS Ignis Battlecry: no-forge, all tiers, deterministic ordered choices, clone/snapshot each stage, generated weapon");
    }

    private static void CheckChoiceFlow(bool history, int tier)
    {
        var g = NewGame(history); var p = g.CurrentPlayer;
        var forge = Generic.DrawCard(p,Cards.FromId("TTN_042"));
        Check(g.Process(ForgeCardTask.Any(p,forge)) && ForgeCardTask.HasForged(p), "real two-mana Forge payment unlocks Ignis");
        var ignis = Generic.DrawCard(p,Cards.FromId("TTN_751"));
        Check(ignis.Card.ConsumesHistory && g.HistoryFacts.HasConsumers, "Forge-dependent card enrolls typed history");
        int discoveries = g.HistoryFacts.Query.Discoveries().Count();
        Check(g.Process(PlayCardTask.Any(p,ignis)), "Ignis play after Forge");
        Check(Offers(g).SequenceEqual(Bodies), "fixed 1/5/10 cost choices in native order");

        string[] expectedTraits = Sample(g,Traits);
        foreach (var branch in Futures(g))
        {
            Check(Offers(branch).SequenceEqual(Bodies), "saved tier offers");
            Answer(branch,tier);
            Check(Offers(branch).SequenceEqual(expectedTraits), "seeded three distinct trait offers");
            g = branch; // Continue from the snapshot-restored branch, not a recreated card.
        }
        string first = expectedTraits[1];
        string[] expectedEffects = Sample(g,Powers[tier]);
        foreach (var branch in Futures(g))
        {
            Check(Offers(branch).SequenceEqual(expectedTraits), "saved trait offers");
            Answer(branch,1);
            Check(Offers(branch).SequenceEqual(expectedEffects), "tier-correct seeded three effect offers");
            g = branch;
        }
        string second = expectedEffects[2];
        // Complete the third choice from every exact fork. Verify the first FULL contains the final components.
        var overflow = g.CloneExact(history);
        foreach (var branch in Futures(g))
        {
            var owner = branch.CurrentPlayer;
            Check(Offers(branch).SequenceEqual(expectedEffects), "saved effect offers");
            Answer(branch,2);
            var weapon = (Weapon)owner.HandZone.Single(c => IgnisWeaponRules.IsCrafted(c.Card));
            Check(weapon.Card.Id == Bodies[tier] && weapon.Cost == new[]{1,5,10}[tier]
                && weapon[GameTag.MODULAR_ENTITY_PART_1] == Cards.FromId(first).AssetId
                && weapon[GameTag.MODULAR_ENTITY_PART_2] == Cards.FromId(second).AssetId
                && owner.Choice == null && !branch.Resolution.HasSuspendedEffect,
                "selected crafted definition materializes exactly once and closes the choice");
            Check(branch.HistoryFacts.Query.Discoveries().Count() == discoveries, "craft choices are not Discover facts");
            if (history)
            {
                var full = branch.PowerHistory.Last.OfType<PowerHistoryFullEntity>()
                    .FirstOrDefault(e => e.Entity.Id == weapon.Id);
                Check(full != null && full.Entity.Tags.TryGetValue(GameTag.MODULAR_ENTITY_PART_1, out int part1) && part1 == Cards.FromId(first).AssetId
                    && full.Entity.Tags.TryGetValue(GameTag.MODULAR_ENTITY_PART_2, out int part2) && part2 == Cards.FromId(second).AssetId,
                    "first native FULL freezes both selected components");
            }
            var loaded = Game.LoadSnapshot(branch.SaveSnapshot());
            var restored = (Weapon)loaded.IdEntityDic[weapon.Id];
            Check(restored.Card.Id == weapon.Card.Id
                && restored[GameTag.MODULAR_ENTITY_PART_1] == weapon[GameTag.MODULAR_ENTITY_PART_1]
                && restored[GameTag.MODULAR_ENTITY_PART_2] == weapon[GameTag.MODULAR_ENTITY_PART_2],
                "finished Ignis weapon persists after save/load");
        }

        var fullOwner = overflow.CurrentPlayer;
        while (!fullOwner.HandZone.IsFull) Generic.DrawCard(fullOwner,Cards.FromId("CS2_182"));
        Answer(overflow,2);
        Check(fullOwner.Choice == null && !overflow.Resolution.HasSuspendedEffect
            && fullOwner.HandZone.Count == 10 && !fullOwner.HandZone.Any(c => IgnisWeaponRules.IsCrafted(c.Card)),
            "full hand burns result and settles choice without soft-lock");
    }

    private static string[] Offers(Game g) => g.CurrentPlayer.Choice?.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray()
        ?? Array.Empty<string>();
    private static Game[] Futures(Game g) => new[] { g, g.CloneExact(g.History), Game.LoadSnapshot(g.SaveSnapshot()) };
    private static string[] Sample(Game g, string[] domain)
    {
        var rng = g.Random.Clone(); var candidates = domain.ToList(); var result = new string[3];
        for (int i = 0; i < 3; i++) { int index = rng.Next(candidates.Count); result[i] = candidates[index]; candidates.RemoveAt(index); }
        return result;
    }
    private static void Answer(Game g,int index)
    {
        var c = g.CurrentPlayer;
        var decision = g.GetPendingDecisions().Single();
        Check(g.TryAnswer(new DecisionAnswer(decision.Id,decision.ControllerId,new[]{c.Choice.Choices[index]}), out string error),
            "native decision accepted: " + error);
    }
}
