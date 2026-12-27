using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

internal static class WildLatestWaveAdmissionProof
{
    [GroupProof("wild-latest-wave-admission")]
    internal static void Run()
    {
        int latestVersion = WildCatalog.CurrentPoolVersion;
        Check(latestVersion >= 11 && WildCatalog.Waves.Count == latestVersion,
            "WildCatalog waves are contiguous through CurrentPoolVersion");
        Check(FairPackRules.CurrentWildPoolVersion == latestVersion,
            "FairPackRules.CurrentWildPoolVersion matches WildCatalog.CurrentPoolVersion");

        var latestWave = WildCatalog.Waves.Single(entry => entry.PoolVersion == latestVersion);
        var ids = latestWave.CardIds;
        Check(ids.Count > 0, "Latest wave is non-empty");
        Check(ids.Distinct(StringComparer.Ordinal).Count() == ids.Count, "Latest wave IDs are unique");
        Check(ids.SequenceEqual(ids.OrderBy(id => id, StringComparer.Ordinal)),
            "Latest wave IDs are in ordinal order");

        var priorIds = latestVersion > 1
            ? new HashSet<string>(WildCatalog.IdsAtVersion(latestVersion - 1), StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        Check(ids.All(id => !priorIds.Contains(id)),
            "Latest wave introduces only net-new IDs with zero overlap against prior waves");

        var currentIds = WildCatalog.IdsAtVersion(latestVersion);
        Check(currentIds.Count == priorIds.Count + ids.Count,
            "Cumulative pool grows by exactly the latest wave count");

        // Verify every older wave (1..11) matches its independently pinned SHA-256 digest.
        var pinnedDigests = new Dictionary<int, (int Count, string Sha256)>
        {
            [1] = (52, "d97ed61a7e70c80ac9caee4a4a4af2c01d32644e4c4c8dd37d9e57ad75441de5"),
            [2] = (222, "1df40e9c9478d715b18f166e47b1e38dc3099aa9168a83eee2dbaa1d17537d05"),
            [3] = (719, "b3babd763f435617b2fd8809b23d531be7c54dea57245f7ce7b8d4bc2362d561"),
            [4] = (1572, "adf288aeb5c1177a749f9068d9f0a83dadbdaedaf76f56875b4bc2874c89f0c3"),
            [5] = (1623, "f3add446f3f213fbdb1793e8ff8c6cf4e6a2e2e809e41c42f9612a67f5b03a93"),
            [6] = (1642, "41b29fe9a5be94c1bf831801e56048119a50be0175ca586c5c4d12b06cc93ab8"),
            [7] = (1783, "0478a1465599f540d32e871c5ebc6edb73dfec6b3d1ba15691b9dce33310184c"),
            [8] = (1914, "cfe9f00a49cdf74bed2eae9f36148d97a61d7f96689d53e0e46e3bcf2c42ec05"),
            [9] = (2082, "0cdec6f717f1b7abc8c742288faf669865a0b348d087fe7854e4de4f0d579bf0"),
            [10] = (2332, "a649569829b30d13d163f36533b12dcc3d01178b6e561ad8bff87d114d54300f"),
            [11] = (2479, "c563489e58a76d256082685f1dbf7e521b723fd5a99ce3164354c10c040d7e4a"),
        };
        for (int v = 1; v <= latestVersion; v++)
        {
            var actual = FairPackRules.Eligible(FairPackRules.Wild, FairPackRules.RuleVersion, v)
                .Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (pinnedDigests.TryGetValue(v, out var pin))
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                string hex = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join(",", actual))))
                    .Replace("-", "").ToLowerInvariant();
                Check(actual.Length == pin.Count && hex == pin.Sha256,
                    $"Historical Wild pool v{v} matches pinned digest (count={pin.Count})");
            }
            else
            {
                var expected = WildCatalog.IdsAtVersion(v).OrderBy(id => id, StringComparer.Ordinal).ToArray();
                Check(actual.SequenceEqual(expected), "Historical Wild pool matches catalog at version " + v);
            }
        }

        var wildPool = FairPackRules.Eligible(FairPackRules.Wild, FairPackRules.RuleVersion)
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        var wildCards = LocalDecks.WildCards.Value.Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        foreach (string id in ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible && card.Rarity != Rarity.FREE,
                id + " is an implemented collectible pack-eligible rarity");
            Check(WildCatalog.IsAdmitted(id) && wildCards.Contains(id) && LocalDecks.IsAdmittedWildCard(id),
                id + " is admitted in WildCatalog and LocalDecks");
            Check(LocalDecks.IsLegalWildCard(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD),
                id + " is legal in Wild decks");
            Check(FairPackRules.IsWildAdmitted(id) && wildPool.Contains(id),
                id + " is included in current Wild fair packs");
            string hero = LocalDecks.PlayerHeroes.FirstOrDefault(candidate =>
                LocalDecks.IsAllowedInDeck(card, LocalDecks.HeroClass(candidate)));
            Check(hero != null, id + " has an allowed local hero");
            var draft = LocalDecks.WildDraft("Latest wave " + id, hero, new[] { id }, null, complete: false);
            Check(draft.CardIds.SequenceEqual(new[] { id }), id + " drafts cleanly in a Wild deck");
        }
        Console.WriteLine($"PASS wild-latest-wave-admission: v{latestVersion} ({latestWave.Label}) +{ids.Count} total={currentIds.Count}");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Wild Latest Wave: " + message);
}
