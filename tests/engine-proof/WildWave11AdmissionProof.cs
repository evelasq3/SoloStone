using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

internal static class WildWave11AdmissionProof
{
    private static readonly string[] PathOfArthasIds =
    {
        "RLK_056", "RLK_062", "RLK_063", "RLK_066", "RLK_083", "RLK_086", "RLK_087", "RLK_110",
        "RLK_118", "RLK_505", "RLK_512", "RLK_712", "RLK_713", "RLK_731", "RLK_740", "RLK_745"
    };

    private static readonly string[] ScholomanceIds =
    {
        "SCH_120", "SCH_126", "SCH_133", "SCH_135", "SCH_136", "SCH_137", "SCH_138", "SCH_139", "SCH_140", "SCH_141",
        "SCH_142", "SCH_143", "SCH_145", "SCH_146", "SCH_147", "SCH_149", "SCH_157", "SCH_158", "SCH_159", "SCH_160",
        "SCH_162", "SCH_181", "SCH_182", "SCH_199", "SCH_224", "SCH_230", "SCH_231", "SCH_232", "SCH_233", "SCH_234",
        "SCH_235", "SCH_236", "SCH_237", "SCH_238", "SCH_239", "SCH_241", "SCH_242", "SCH_243", "SCH_244", "SCH_245",
        "SCH_247", "SCH_248", "SCH_250", "SCH_252", "SCH_253", "SCH_259", "SCH_270", "SCH_271", "SCH_273", "SCH_276",
        "SCH_279", "SCH_283", "SCH_300", "SCH_301", "SCH_302", "SCH_305", "SCH_307", "SCH_310", "SCH_311", "SCH_312",
        "SCH_313", "SCH_317", "SCH_333", "SCH_337", "SCH_340", "SCH_343", "SCH_348", "SCH_350", "SCH_351", "SCH_352",
        "SCH_353", "SCH_354", "SCH_355", "SCH_356", "SCH_400", "SCH_422", "SCH_425", "SCH_426", "SCH_427", "SCH_428",
        "SCH_507", "SCH_509", "SCH_512", "SCH_513", "SCH_517", "SCH_519", "SCH_521", "SCH_522", "SCH_523", "SCH_524",
        "SCH_525", "SCH_526", "SCH_530", "SCH_532", "SCH_533", "SCH_535", "SCH_537", "SCH_538", "SCH_539", "SCH_603",
        "SCH_604", "SCH_605", "SCH_606", "SCH_607", "SCH_610", "SCH_612", "SCH_613", "SCH_614", "SCH_615", "SCH_616",
        "SCH_617", "SCH_618", "SCH_621", "SCH_622", "SCH_623", "SCH_700", "SCH_701", "SCH_702", "SCH_703", "SCH_704",
        "SCH_705", "SCH_706", "SCH_707", "SCH_708", "SCH_709", "SCH_710", "SCH_711", "SCH_712", "SCH_713", "SCH_714",
        "SCH_717"
    };

    private static readonly string[] Wave11Ids = PathOfArthasIds.Concat(ScholomanceIds).ToArray();

    [GroupProof("wild-wave-11-admission")]
    internal static void Run()
    {
        Check(Wave11Ids.Length == 147 && Wave11Ids.Distinct(StringComparer.Ordinal).Count() == 147,
            "Wave 11 list has 147 unique IDs");
        Check(Wave11Ids.SequenceEqual(Wave11Ids.OrderBy(id => id, StringComparer.Ordinal)),
            "Wave 11 IDs are in ordinal order");
        Check(WildCatalog.CurrentPoolVersion >= 11 && WildCatalog.Waves.Count >= 11,
            "WildCatalog currentPoolVersion is at least 11 with eleven or more waves");
        var wave = WildCatalog.Waves.Single(entry => entry.PoolVersion == 11);
        Check(wave.CardIds.SequenceEqual(Wave11Ids),
            "Wave 11 admits exactly the 147 Path of Arthas and Scholomance Academy IDs");
        Check(WildCatalog.IdsAtVersion(10).Count == 2332, "Wave 10 pool stays pinned at 2332 cards");
        Check(WildCatalog.IdsAtVersion(11).Count == 2479, "Wave 11 pool stays pinned at 2479 cards");
        Check(WildCatalog.IdsAtVersion(11).Except(WildCatalog.IdsAtVersion(10)).SequenceEqual(Wave11Ids),
            "Wave 11 adds only these 147 cards to the admitted pool");

        var pathOfArthas = PathOfArthasIds.ToHashSet(StringComparer.Ordinal);
        var wildCards = LocalDecks.WildCards.Value.Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in Wave11Ids)
        {
            var card = Cards.FromId(id);
            int expectedSet = pathOfArthas.Contains(id) ? 1869 : 1443;
            Check(card != null && card.Implemented && card.Collectible && (int)card.Set == expectedSet,
                id + " is an implemented collectible card of its expected set");
            Check(WildCatalog.IsAdmitted(id), id + " is admitted in WildCatalog");
            Check(wildCards.Contains(id) && LocalDecks.IsAdmittedWildCard(id),
                id + " is part of the Wild collection");
            Check(LocalDecks.IsLegalWildCard(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD),
                id + " is legal in Wild decks");
            var draft = LocalDecks.WildDraft("Wave 11 " + id, AllowedHero(card), new[] { id }, null, complete: false);
            Check(draft.CardIds.SequenceEqual(new[] { id }), id + " drafts as a Wild deck");
        }

        Check(FairPackRules.CurrentWildPoolVersion >= 11, "Wild fair packs are at least pool version 11");
        var wildPool = FairPackRules.Eligible(FairPackRules.Wild, FairPackRules.RuleVersion)
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        Check(Wave11Ids.All(id => FairPackRules.IsWildAdmitted(id) && wildPool.Contains(id)),
            "Wild fair packs admit and include all 147 Wave 11 cards");
        Console.WriteLine("PASS wild-wave-11-admission: 147 cards (16 Path of Arthas, 131 Scholomance)");
    }

    private static string AllowedHero(Card card)
    {
        string hero = LocalDecks.PlayerHeroes.FirstOrDefault(candidate =>
            LocalDecks.IsAllowedInDeck(card, LocalDecks.HeroClass(candidate)));
        Check(hero != null, card.Id + " has an allowed local hero");
        return hero;
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Wild Wave 11: " + message);
}
