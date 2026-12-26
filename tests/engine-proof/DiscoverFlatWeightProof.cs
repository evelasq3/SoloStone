using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Identity;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

// #707: a modern Discover weighs class and neutral candidates the same (one flat bucket, 1x).
// The ratio proofs are deterministic: fixed seeds, fixed buckets, counted outcomes.
internal static class DiscoverFlatWeightProof
{
    private static int _cases;

    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception("discover flat weight: " + message);
        _cases++;
    }

    private static Game NewGame(CardClass cls, int seed)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Logging = false, History = true, FormatType = FormatType.FT_WILD,
            Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList()
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Card[] Offer(Game game, ISimpleTask task)
    {
        var player = game.Player1;
        player.Choice = null;
        task.Process(game, player, player.Hero, null, new TaskStack());
        return player.Choice?.Choices.Select(id => game.IdEntityDic[id].Card).ToArray() ?? Array.Empty<Card>();
    }

    private static string Ids(IEnumerable<Card> cards) => string.Join(",", cards.Select(c => c.Id));

    internal static void Run()
    {
        RollRatio();
        Peddler();
        Curator();
        Console.WriteLine($"PASS discover flat weight: {_cases} checks; Discover offers class and neutral candidates at flat 1x " +
            "(Dark Peddler, Museum Curator, flat 2-bucket roll)");
    }

    // Direct GetChoices ratio proof on a synthetic 2-bucket split: 16 neutral + 16 class cards, 4000
    // seeded offers. Flat 1x draws ~half class cards.
    private static void RollRatio()
    {
        var pool = Cards.RandomPool(NewGame(CardClass.MAGE, 1), PoolDestination.Hand);
        Card[] neutral = pool.All.Where(p => p.Class == CardClass.NEUTRAL && p.Type == CardType.MINION
            && p.Collectible && p.Implemented).Take(16).ToArray();
        Card[] classCards = pool.All.Where(p => p.Class == CardClass.MAGE && p.Type == CardType.MINION
            && p.Collectible && p.Implemented).Take(16).ToArray();
        Check(neutral.Length == 16 && classCards.Length == 16, "premise: buckets of sixteen distinct cards each");
        Check(neutral.Concat(classCards).Select(c => c.Identity).Distinct().Count() == 32, "premise: no card in both buckets");

        int classPicks = 0, total = 0;
        foreach (int seed in Enumerable.Range(1, 4000))
        {
            var offers = DiscoverTask.GetChoices(new[] { neutral, classCards }, 3,
                new Util.DeepCloneableRandom(seed), byIdentity: true);
            classPicks += offers.Count(classCards.Contains);
            total += offers.Length;
        }
        double flat = (double)classPicks / total;
        Check(flat > 0.42 && flat < 0.58, $"flat 1x class share near one half, got {flat:F3}");
    }

    // Dark Peddler (LOE_023): criteria Discover of 1-Cost cards. A modern pool offers from one flat
    // identity-deduplicated bucket.
    private static void Peddler()
    {
        var task = new DiscoverTask(tagValueCriteria: (GameTag.COST, RelaSign.EQ, 1));
        foreach (int seed in new[] { 1, 17, 91, 307, 1009 })
        {
            var game = NewGame(CardClass.MAGE, seed);
            var rng = game.Random.Clone();
            string expected = Ids(DiscoverTask.GetChoices(PeddlerSets(game), 3, rng));
            string actual = Ids(Offer(game, task));
            Check(actual == expected, $"Dark Peddler seed={seed}: {actual} != {expected}");
        }
    }

    private static Card[][] PeddlerSets(Game game)
    {
        var pool = Cards.RandomPool(game, PoolDestination.Hand);
        var cards = pool.ClassAndNeutral(CardClass.MAGE).Where(p => p.Cost == 1).ToArray();
        return new[] { CardIdentity.Distinct(cards) };
    }

    // Museum Curator (LOE_006): typed Discover (DEATHRATTLE) through GetFilter. Modern pools offer one
    // flat bucket.
    private static void Curator()
    {
        var task = new DiscoverTask(DiscoverType.DEATHRATTLE);
        foreach (int seed in new[] { 1, 17, 91, 307, 1009 })
        {
            var game = NewGame(CardClass.MAGE, seed);
            var rng = game.Random.Clone();
            string expected = Ids(DiscoverTask.GetChoices(CuratorSets(game), 3, rng));
            string actual = Ids(Offer(game, task));
            Check(actual == expected, $"Museum Curator seed={seed}: {actual} != {expected}");
        }
    }

    private static Card[][] CuratorSets(Game game)
    {
        var pool = Cards.RandomPool(game, PoolDestination.Hand);
        Func<Card, bool> deathrattle = p => p[GameTag.DEATHRATTLE] == 1;
        return new[] { CardIdentity.Distinct(pool.NonClass(CardClass.MAGE).Where(deathrattle)
            .Concat(pool.ClassOnly(CardClass.MAGE).Where(deathrattle)).ToArray()) };
    }
}
