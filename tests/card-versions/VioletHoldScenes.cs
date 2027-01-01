using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class HistoryScenes
{
    private static void VioletHold()
    {
        Scene("36.0.0", "JAIL_881 and JAIL_881t", () =>
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "JAIL_881");
            var traps = p.DeckZone.Where(e => e.Card.Id == "JAIL_881t").ToArray();
            Check(traps.Length == 2 && p.Opponent.Hero.Damage == 5, "five damage and two traps");
            p.SetasideZone.Add(p.DeckZone.Remove(traps[1]));
            Generic.Draw(p, traps[0]);
            g.DeathProcessingAndAuraUpdate();
            Check(p.Opponent.Hero.Damage == 10 && p.HandZone.Single().Card.Id == "CS2_182", "five more damage and replacement draw");
        });

        Scene("36.0.0", "JAIL_504", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, "JAIL_504");
            VioletPick(g);
            Check(p.HandZone.Count == 2 && p.HandZone.All(e => e.Card.AssetId == p[PayloadRules.CoinReplacement]), "Aya gives two counterfeits");
        });

        foreach (bool renathal in new[] { false, true })
        Scene("36.0.0", "JAIL_430", () =>
        {
            var g = new Game(new GameConfig
            {
                StartPlayer = 1, RandomSeed = 1, Shuffle = false, SkipMulligan = true,
                History = true, Logging = false, Player1HeroClass = CardClass.ROGUE,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 18)
                    .Append(Cards.FromId(renathal ? "REV_018" : "CS2_182")).Append(Cards.FromId("JAIL_430")).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_200"), 30).ToList()
            });
            g.StartGame();
            var p = g.Player1;
            Check(p.Hero.BaseHealth == (renathal ? 40 : 30) && p.DeckZone.Concat(p.HandZone).Count(c => c.Card.Id == "CS2_200") == 20,
                "Azalina copies twenty cards without adding Health");
            Play(g, p, "JAIL_430");
            Check(p.HandZone.IsFull, "Azalina draws to a full hand");
        });

        Scene("36.0.0", "JAIL_307", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            var ogre = Summon(p, "CS2_200");
            var shield = Summon(p.Opponent, "EX1_008");
            Play(g, p, "JAIL_307");
            Check(ogre.Damage == 4 && shield.Zone == p.Opponent.BoardZone && !shield.HasDivineShield, "large deck deals four in one hit");
            while (p.DeckZone.Count >= 25) p.SetasideZone.Add(p.DeckZone.Remove(p.DeckZone.First()));
            Play(g, p, "JAIL_307");
            Check(ogre.Damage == 6, "small deck deals only two");
        });

        Scene("36.0.0", "JAIL_454", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            var victim = Summon(p.Opponent, "CS2_182");
            victim.BaseHealth = 20;
            Play(g, p, "JAIL_454", victim);
            Check(victim.Damage == 9 && p.GraveyardZone.Count(e => e.Card.Id == "JAIL_454t") == 3, "three Undead attack");
        });

        Scene("36.0.0", "JAIL_399 and JAIL_399t1", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            Kill(g, (Minion)Play(g, p, "JAIL_399"));
            var demon = (Minion)p.DeckZone.Single(e => e.Card.Id == "JAIL_399t1");
            Check(p.DeckZone.First() == demon && demon.AttackDamage == 9 && demon.Health == 9 && demon.Cost == 9, "one 9/9 Demon at the bottom");
        });

        foreach (var (date, count, cost) in new[] { ("36.0.0", 1, 4), ("36.2.2", 2, 3), ("36.6.3", 2, 2) })
            Scene(date, "JAIL_200", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                if (date == "36.0.0")
                {
                    var pool = OfflineCardPools.Candidates(g, CardClass.DRUID, B14H4VioletPools.Minion().WithCost(cost),
                        InfestTheScullery.DbfId, PoolDestination.Summon);
                    Check(pool.All(c => c.Cost == cost) && pool.Any(c => c.Id == "JAIL_321") && pool.All(c => c.Id != "JAIL_395"),
                        "Scullery includes Tricksy Improviser and excludes Sewer Swimmer at Cost 4");
                }
                Play(g, p, "JAIL_200");
                Check(p.BoardZone.Count == count && p.BoardZone.All(m => m.Card.Cost == cost), "Scullery summons " + count + " at Cost " + cost);
            });

        Scene("36.0.0", "JAIL_719", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, "JAIL_719");
            Check(p.DeckZone.IsEmpty, "Irida sends the whole deck to the Void");
            End(g);
            End(g);
            Check(p.HandZone.Count == 2, "two cards from the Void");
        });

        Scene("36.0.0", "JAIL_470", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            var lotus = Entity.FromCard(p, Cards.FromId("JAIL_470"), zone: p.DeckZone);
            Play(g, p, "CS2_025");
            Generic.Draw(p, lotus);
            Play(g, p, "CS2_025");
            PlayEntity(g, p, lotus);
            Check(p.Opponent.Hero.Damage == 4, "two damage per shot, only the play while held counts");
        });

        Scene("36.0.0", "JAIL_321", () =>
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            Play(g, p, "GAME_005");
            Play(g, p, "JAIL_321");
            Check(p.SecretZone.Count == 1, "one Mage Secret");
        });

        foreach (var (date, battlecry) in new[] { ("36.0.0", 0), ("36.0.3", 1), ("36.2.0", 0) })
            Scene(date, "JAIL_733", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                var dragon = (Minion)Play(g, p, "JAIL_733");
                Check(p.HandZone.Count == battlecry, "Void Souls on play");
                Kill(g, dragon);
                Check(p.HandZone.Count == battlecry + 1 && p.HandZone.All(e => e.Card.Id == "JAIL_732"), "Void Soul on death");
            });

        Scene("36.0.0", "JAIL_421", () =>
        {
            var g = NewGame();
            var p = g.Player1;
            var held = Add(p, "JAIL_421");
            Summon(p, "CS2_200");
            Summon(p, "CS2_200");
            Summon(p, "CS2_200");
            Play(g, p, "EX1_400");
            Check(held.Zone == p.BoardZone, "three damaged minions summon Warptooth");
        });

        foreach (var (date, taunt) in new[] { ("36.0.0", false), ("36.2.2", true), ("37.0.2", false) })
            Scene(date, "JAIL_734", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                EmptyVioletDeck(p);
                var hellraiser = (Minion)Play(g, p, "JAIL_734");
                Check(hellraiser.HasTaunt == taunt && hellraiser.AttackDamage == hellraiser.Card.ATK + 4, "Hellraiser keyword and empty-deck bonus");
            });

        foreach (var (date, taunt) in new[] { ("36.0.0", false), ("36.0.3", true) })
            Scene(date, "JAIL_448", () =>
            {
                var g = NewGame();
                Check(((Minion)Play(g, g.Player1, "JAIL_448")).HasTaunt == taunt, "Karov Taunt");
            });

        foreach (var (date, cost) in new[] { ("35.0.0", 0), ("35.6.2", 1) })
            Scene(date, "TIME_446", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                EmptyVioletDeck(p);
                var location = Play(g, p, "TIME_446");
                Check(g.Process(new ActivateLocationTask(p, location)), "activate Eternal Hold");
                Check(p.Choice != null, "Eternal Hold Discover");
                VioletPick(g);
                var demon = p.HandZone.Single();
                Check(demon.Card.IsRace(Race.DEMON) && demon.Card.Cost >= 5 && demon.Cost == cost, "discounted next Demon");
            });

        foreach (var (date, turnOneActive) in new[] { ("36.2.0", true), ("36.2.2", false) })
            Scene(date, "JAIL_800hp1", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("JAIL_800hp1")).Process(g, p, p.Hero, null);
                var ogre = Add(p, "CS2_200");
                g.AuraUpdate();
                int expected = turnOneActive ? 4 : 6;
                Check(ogre.Cost == expected, $"Mug's Magic Turn 1 minion cost at {date}: expected {expected}, got {ogre.Cost}");
                var mug = p.HeroPowers.Single(h => h.Card.Id == "JAIL_800hp1");
                Check((mug[(GameTag)4414] == 0) == turnOneActive, $"Mug's Magic LOCK_VISUAL at {date}");
            });
    }

    private static void EmptyVioletDeck(Controller p)
    {
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
    }

    private static void VioletPick(Game game)
    {
        var choice = game.GetPendingDecisions().Single();
        Check(game.TryAnswer(new DecisionAnswer(choice.Id, choice.ControllerId, new[] { choice.Options.First().OptionId }), out var error), error);
    }
}
