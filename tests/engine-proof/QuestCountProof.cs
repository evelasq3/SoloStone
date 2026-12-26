using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class QuestCountProof
{
    private static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException("ASSERT FAILED: " + message); }

    private static List<Card> Deck() => new[] { "CS2_182", "CS2_200", "CS2_231", "CS2_029", "CS2_106", "CS2_024" }
        .SelectMany(id => Enumerable.Repeat(Cards.FromId(id), 5)).ToList();

    [GroupProof("quest-counts")]
    // Counts a finished game both ways and compares.
    internal static void Counts()
    {
        var game = new Game(new GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = true, SkipMulligan = true, History = true, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE, Player1Deck = Deck(), Player2Deck = Deck() });
        game.StartGame();
        var random = new Random(5);
        for (int step = 0; game.State != State.COMPLETE && step < 2000; step++)
        {
            var acting = game.CurrentPlayer;
            var options = acting.Options().Where(option => option.PlayerTaskType != PlayerTaskType.CONCEDE && option.PlayerTaskType != PlayerTaskType.END_TURN).ToList();
            game.Process(options.Count == 0 ? EndTurnTask.Any(acting) : options[random.Next(options.Count)]);
        }
        Check(game.State == State.COMPLETE, "the game ends");
        var pending = new LocalAchievementPendingContext { MatchId = "quests", StartingHero = "HERO_08", StartingHeroClass = "MAGE" };
        var evidence = LocalAchievementCollector.From(game, game.Player1.Id, pending);
        Check(!evidence.EvidenceInvalid, "the game has its history: " + evidence.InvalidReason);
        var played = new QuestMatch { Class = "Mage", NewestSet = FairPackRules.NewestSet, Won = evidence.Result == "Won", Ranked = true, Evidence = evidence };
        int Of(QuestCount count, QuestCardFilter card = null) => played.Amount(new QuestRule { Count = count, Card = card });
        int all = Of(QuestCount.CardsPlayed);
        Check(all > 3 && all == Of(QuestCount.CardsPlayed, new QuestCardFilter { Even = true }) + Of(QuestCount.CardsPlayed, new QuestCardFilter { Even = false }), "even and odd cards");
        Check(all == new[] { CardType.MINION, CardType.SPELL, CardType.WEAPON, CardType.HERO }.Sum(type => Of(QuestCount.CardsPlayed, new QuestCardFilter { Type = type })), "cards by type");
        Check(all == Of(QuestCount.CardsPlayed, new QuestCardFilter { MaxCost = 3 }) + Of(QuestCount.CardsPlayed, new QuestCardFilter { MinCost = 4 }), "cards by cost");
        int turns = Of(QuestCount.Turns);
        Check(Math.Abs(turns * 2 - game.Turn) <= 1 && Of(QuestCount.CardsDrawn) >= turns - 1, "turns " + turns + " of " + game.Turn);
        Check(Of(QuestCount.MinionsDestroyed) == game.HistoryFacts.Query.Deaths()
            .Count(death => death.ControllerId == game.Player2.Id && death.SourceControllerId == game.Player1.Id), "player-caused enemy deaths");
        Check(Of(QuestCount.ManaSpent) > 0 && Of(QuestCount.ManaSpent) <= turns * 10 + 20, "mana spent");
        int heroHits = game.HistoryFacts.Query.Events<DamageResolvedHistoryFact>()
            .Where(hit => hit.VictimType == CardType.HERO && hit.VictimControllerId == game.Player2.Id && hit.ControllerId != game.Player2.Id).Sum(hit => hit.Amount);
        Check(Of(QuestCount.HeroDamage) == heroHits, "damage to the enemy hero leaves out what the enemy did to itself");
        Check(Of(QuestCount.MinionsSummoned) >= Of(QuestCount.CardsPlayed, new QuestCardFilter { Type = CardType.MINION }) - 2, "played minions are summoned");
        Check(played.Amount(new QuestRule { Count = QuestCount.Games, Classes = new[] { "Priest" } }) == 0
            && played.Amount(new QuestRule { Count = QuestCount.Games, Classes = new[] { "Mage" } }) == 1, "class games");
    }

    [GroupProof("quest-destroy-source")]
    internal static void DestroySource()
    {
        var game = HistoryFactsProof.Fixture();
        var player = game.Player1;
        var opponent = game.Player2;
        var fromSpell = Summon(opponent, "CS2_182");
        var sacrificed = Summon(opponent, "CS2_231");
        var attacker = Summon(opponent, "CS2_231");
        var defender = Summon(player, "CS2_182");

        Play(game, player, "CS2_029", fromSpell);
        End(game);
        Play(game, opponent, "CS2_029", sacrificed);
        Attack(game, attacker, defender);

        var deaths = game.HistoryFacts.Query.Deaths().ToArray();
        Check(deaths.Length == 3
            && deaths.Single(death => death.EntityId == fromSpell.Id).SourceControllerId == player.Id
            && deaths.Single(death => death.EntityId == sacrificed.Id).SourceControllerId == opponent.Id
            && deaths.Single(death => death.EntityId == attacker.Id).SourceControllerId == player.Id,
            "the engine separates a player spell, an opponent sacrifice and a defending kill");
        var evidence = new LocalAchievementMatchEvidence("destroy-source", "Won", "HERO_08", null, null,
            false, false, false, true, player.Id, opponent.Id, player.Hero.Id, opponent.Hero.Id, deaths);
        var match = new QuestMatch { Class = "Mage", Won = true, Evidence = evidence };
        Check(match.Amount(new QuestRule { Count = QuestCount.MinionsDestroyed }) == 2,
            "the quest credits the player spell and defending kill, while the opponent's own spell earns no progress");
    }
}
