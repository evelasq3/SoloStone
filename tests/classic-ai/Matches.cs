using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SoloStone.ClassicAi;

// Classic matches for the tests, set up as tests/npc-world/ClassicBench.cs does.
internal static class Matches
{
    internal static readonly CardClass[] Classes =
    {
        CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE,
        CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR,
    };

    internal static Card CardOf(int entry) => Cards.FromId("VAN_" + ClassicCards.Ids[entry]);

    // With Rare set, decks are built from the groups below, cards that act on one another, and games start late, so that
    // the rare combinations come up.
    internal static bool Rare;

    private static readonly string[][] Themes =
    {
        "CS2_222 NEW1_027 EX1_507 EX1_508 EX1_509 EX1_506 EX1_062 EX1_103 NEW1_017 CS2_122 EX1_595 tt_004 EX1_158 CS2_038 EX1_531 EX1_110 EX1_016 EX1_577 EX1_136 EX1_312 CS2_062 EX1_400 NEW1_019 EX1_045 EX1_304 NEW1_021 CS2_063 EX1_124".Split(' '),
        "EX1_132 EX1_379 tt_010 EX1_294 EX1_287 EX1_295 EX1_289 EX1_609 EX1_610 EX1_611 EX1_533 EX1_554 EX1_130 EX1_136 EX1_080 EX1_612 EX1_536 EX1_100 CS2_029 CS2_024 EX1_608 CS2_203 EX1_544 EX1_350 EX1_591 CS2_093 EX1_383 NEW1_020".Split(' '),
        "CS1_113 EX1_334 EX1_091 EX1_564 EX1_085 EX1_294 CS2_063 DREAM_05 NEW1_005 EX1_057 EX1_049 EX1_144 NEW1_004 EX1_126 EX1_059 EX1_083 CS2_038 EX1_158 EX1_584 CS2_236 EX1_355 EX1_363 EX1_128 EX1_316 EX1_332 EX1_048 EX1_549 EX1_362 CS2_222 EX1_162 EX1_565 EX1_390 EX1_393".Split(' '),
        "NEW1_029 EX1_616 CS2_227 EX1_315 EX1_076 EX1_586 EX1_620 EX1_105 NEW1_022 EX1_608 EX1_145 EX1_612 CS2_053 EX1_144 EX1_301 EX1_365 CS2_029 CS2_023 EX1_160 EX1_169 EX1_287 EX1_295 EX1_575 EX1_095 EX1_100".Split(' '),
        "EX1_006 EX1_112 PRO_001 EX1_572 EX1_614 EX1_562 EX1_597 NEW1_040 NEW1_038 EX1_044 EX1_084 DS1_178 EX1_082 EX1_102 EX1_323 NEW1_003 EX1_596 CS2_059 NEW1_037 EX1_001 CS2_235 CS2_007 EX1_621 NEW1_024 NEW1_025 EX1_366 EX1_411 EX1_137 EX1_578".Split(' '),
    };

    private static readonly int[] Collectibles = Enumerable.Range(0, ClassicCards.Count)
        .Where(i => ClassicCards.Collectible[i]).ToArray();

    private static List<Card> RareDeck(CardClass heroClass, Random random)
    {
        Func<Card, bool> fits = c => c.Class == heroClass || c.Class == CardClass.NEUTRAL;
        Func<string[], IEnumerable<Card>> some = group => group.Where(id => ClassicCards.TryIndex("VAN_" + id, out _)).Select(id => Cards.FromId("VAN_" + id)).Where(fits)
            .OrderBy(_ => random.Next());
        var chosen = some(Themes[random.Next(Themes.Length)]).Take(12)
            .Concat(some(Themes[random.Next(Themes.Length)]).Take(5)).ToList();
        var deck = new List<Card>();
        while (deck.Count < 30)
        {
            // One card in eight from the whole table.
            var card = random.Next(8) > 0 && chosen.Count > 0 ? chosen[random.Next(chosen.Count)]
                : CardOf(Collectibles[random.Next(Collectibles.Length)]);
            if (card.Collectible && fits(card) && deck.Count(c => c.Id == card.Id) < card.MaxAllowedInDeck) deck.Add(card);
        }
        return deck;
    }

    // A deck of random cards: the class's cards of the table and about half the neutral ones (see Rare).
    internal static List<Card> RandomDeck(CardClass heroClass, Random random)
    {
        if (Rare) return RareDeck(heroClass, random);
        var pool = Enumerable.Range(0, ClassicCards.Count).Where(i => ClassicCards.Collectible[i]
            && (ClassicCards.Class[i] == (byte)heroClass
                || ClassicCards.Class[i] == (byte)CardClass.NEUTRAL && random.Next(2) == 0)).ToArray();
        // Entries from 304 on come up three times as often, so that the check meets them too.
        pool = pool.Concat(pool.Where(i => i >= 304)).Concat(pool.Where(i => i >= 304)).ToArray();
        var deck = new List<Card>();
        while (deck.Count < 30)
        {
            var card = CardOf(pool[random.Next(pool.Length)]);
            if (deck.Count(c => c.Id == card.Id) < card.MaxAllowedInDeck) deck.Add(card);
        }
        return deck;
    }

    internal static Game Start(CardClass first, CardClass second, List<Card> firstDeck, List<Card> secondDeck,
        int startPlayer, int seed, bool mulligan, bool history = true, bool drafted = false)
    {
        var game = new Game(new GameConfig
        {
            FormatType = FormatType.FT_CLASSIC, PoolFormat = GenerationFormat.Classic,
            Player1HeroClass = first, Player2HeroClass = second, Player1Deck = firstDeck, Player2Deck = secondDeck,
            StartPlayer = startPlayer, Shuffle = true, RandomSeed = seed, SkipMulligan = !mulligan, History = history,
            Logging = false, EnableCorpses = false, DraftedDecks = drafted,
        });
        game.StartGame();
        if (Rare)
        {
            game.Player1.BaseMana = game.Player2.BaseMana = 9;
            game.CurrentPlayer.BaseMana = 10;
        }
        return game;
    }

    internal static IReadOnlyList<NpcDeckEntry> ArenaDecks() => NpcDeckLibrary.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "data", "npc", "arena-classic-decks-v1.json"))).Decks;

    // The view the shipped AI gets of the player to act.
    internal static FairBotState View(Game game, FairOptions options)
        => SeatMemory.View(game, game.CurrentPlayer.PlayerId, unchecked(997 * game.Turn), DeckStyle.Control,
            options);

    internal static FairOptions Options() => new FairOptions
    {
        RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true,
    };
}
