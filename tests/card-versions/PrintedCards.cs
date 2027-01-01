using System.Text.Json;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static partial class HistoryScenes
{
    private static IEnumerable<string> PatchFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot.Find("facts"), "facts/patches"), "*.json")
            .OrderBy(path => PatchVersion.Parse(Path.GetFileNameWithoutExtension(path)));

    private static void CheckPrintings()
    {
        var rows = new Dictionary<string, JsonElement>();
        foreach (string path in PatchFiles())
        {
            if (PatchVersion.Parse(Path.GetFileNameWithoutExtension(path)) > CardVersions.Date) break;
            using var file = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var row in file.RootElement.GetProperty("cards").EnumerateArray())
                rows[row.GetProperty("id").GetString()] = row.Clone();
        }

        using var main = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot.Find("facts"), "facts/violet-hold-2026-09.json")));
        var classes = new Dictionary<string, (int, int)>();
        foreach (var list in new[] { main.RootElement.GetProperty("cards"), main.RootElement.GetProperty("overlay").GetProperty("cards") })
            foreach (var row in list.EnumerateArray()) classes[row.GetProperty("id").GetString()] = Classes(row);

        foreach (var (id, row) in rows)
        {
            if (classes.TryGetValue(id, out var expected))
                Check(Classes(row) == expected, id + " belongs to the same classes as in the main file");
            var card = Cards.FromId(id);
            var tags = row.GetProperty("tags").EnumerateArray().ToDictionary(t => (GameTag)t[0].GetInt32(), t => t[1].GetInt32());
            string text = row.TryGetProperty("text", out var printed) ? printed.GetString() : "";
            Check(card != null && Words(card.Text) == Words(text), $"{id} text expected '{text}', got '{card?.Text}'");
            void Compare(GameTag tag, int value) =>
                Check(value == tags.GetValueOrDefault(tag), $"{id} {tag} expected {tags.GetValueOrDefault(tag)}, got {value}");
            Compare(GameTag.COST, card.Cost);
            Compare(GameTag.ATK, card.ATK);
            if (card.Type == CardType.WEAPON)
                Compare(tags.ContainsKey(GameTag.DURABILITY) ? GameTag.DURABILITY : GameTag.HEALTH, card[GameTag.DURABILITY]);
            else Compare(GameTag.HEALTH, card.Health);
            Compare(GameTag.ARMOR, card[GameTag.ARMOR]);
            Compare(GameTag.SPELLPOWER, card.SpellPower);
            Compare(GameTag.OVERLOAD, card.Overload);
            Compare(GameTag.HERO_POWER, card[GameTag.HERO_POWER]);
            if (card.Type == CardType.HERO)
                Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Type == CardType.HERO_POWER, id + " Hero Power");
            Compare(GameTag.TAUNT, card.Taunt ? 1 : 0);
            Compare(GameTag.CHARGE, card.Charge ? 1 : 0);
            Compare(GameTag.LIFESTEAL, card.LifeSteal ? 1 : 0);
            Compare(GameTag.DEATHRATTLE, card.Deathrattle ? 1 : 0);
            Compare(GameTag.RUSH, card.Rush ? 1 : 0);
        }
        Console.WriteLine($"{CardVersions.Date} checked {rows.Count} patch printings");
    }

    private static (int, int) Classes(JsonElement row)
    {
        int Tag(GameTag tag) => row.GetProperty("tags").EnumerateArray().Where(t => t[0].GetInt32() == (int)tag).Select(t => t[1].GetInt32()).FirstOrDefault();
        return (Tag(GameTag.CLASS), Tag(GameTag.MULTIPLE_CLASSES));
    }

    private static void PrintedEffects()
    {
        Scene("35.0.0", "printed Spell Damage", () =>
        {
            foreach (var card in Cards.All.Where(c => c.Implemented && c.Collectible && c.Type == CardType.MINION && !c.Id.StartsWith("VAN_")))
            {
                var bonus = Regex.Match(Words(card.Text), @"^(?:tradeable |taunt |rush |divine shield |lifesteal |dormant for 2 turns )*spell damage (\d+)\b");
                if (!bonus.Success) continue;
                var game = NewGame(CardClass.MAGE);
                var player = game.Player1;
                Summon(player, card.Id);
                if (card.Dormant != null)
                {
                    Check(player.CurrentSpellPower == 0, card.Id + " still dormant");
                    End(game); End(game); End(game); End(game);
                }
                Check(player.CurrentSpellPower == int.Parse(bonus.Groups[1].Value),
                    $"{card.Id} printed {bonus.Value}, got {player.CurrentSpellPower}");
            }
        });

        foreach (string id in new[] { "ETC_362", "ETC_370", "REV_517" })
            Scene("35.0.0", id, () =>
            {
                var game = NewGame(CardClass.SHAMAN);
                var player = game.Player1;
                Play(game, player, id, id == "ETC_370" ? null : Summon(player, "CS2_182"));
                Check(player.OverloadOwed == 2, id + " Overload (2)");
            });

        foreach (var (date, cost) in new[] { ("35.4.2", 1), ("35.6.0", 6) })
            Scene(date, "TLC_819", () =>
            {
                var game = NewGame(CardClass.PRIEST);
                var player = game.Player1;
                var siren = Add(player, "TLC_819");
                SabberStoneCore.Model.TriggerManager.TriggerHandler counter = entity => ((Spell)entity).IsCountered = true;
                game.TriggerManager.CastSpellTrigger += counter;
                Play(game, player, "CORE_CS2_093");
                game.TriggerManager.CastSpellTrigger -= counter;
                Play(game, player, "CORE_EX1_302", Summon(player.Opponent, "CS2_231"));
                Check(siren.Cost == cost, "a countered Holy spell was played but did not finish casting");
                Play(game, player, "CORE_CS2_093");
                Check(siren.Cost == 1, "completed Holy and Shadow spells always count");
            });

        Scene("35.0.0", "Standard card packs", () =>
        {
            var pools = NewGame().OfflinePools;
            var offered = OfflinePoolPolicy.StandardPackFilter(Rarity.COMMON, pools).CardIds;
            foreach (string set in pools.PackEligibleSets)
                Check(pools.Standard.Any(m => m.Set == set && offered.Contains(m.CardId)), "packs offer cards from " + set);
        });
    }
}
