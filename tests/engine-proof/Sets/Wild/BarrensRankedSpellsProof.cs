using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class BarrensRankedSpellsProof
{
    private static readonly (string Id1, string Id2, string Id3, CardClass Class, int Cost,
        Action<Game, Controller, IPlayable, int> Prove)[] Families =
    {
        ("BAR_034", "BAR_034t", "BAR_034t2", CardClass.HUNTER, 2, TameBeast),
        ("BAR_044", "BAR_044t", "BAR_044t2", CardClass.SHAMAN, 2, ChainLightning),
        ("BAR_305", "BAR_305t", "BAR_305t2", CardClass.MAGE, 0, Flurry),
        ("BAR_314", "BAR_314t", "BAR_314t2", CardClass.PRIEST, 2, Condemn),
        ("BAR_319", "BAR_319t", "BAR_319t2", CardClass.ROGUE, 2, WickedStab),
        ("BAR_536", "BAR_536t", "BAR_536t2", CardClass.DRUID, 2, LivingSeed),
        ("BAR_842", "BAR_842t", "BAR_842t2", CardClass.WARRIOR, 2, Conditioning),
        ("BAR_880", "BAR_880t", "BAR_880t2", CardClass.PALADIN, 1, Conviction),
        ("BAR_891", "BAR_891t", "BAR_891t2", CardClass.DEMONHUNTER, 1, Fury),
        ("BAR_914", "BAR_914t", "BAR_914t2", CardClass.WARLOCK, 2, ImpSwarm)
    };

    private static readonly string[] Tokens = { "BAR_034t3", "BAR_034t4", "BAR_034t5", "BAR_914t3" };

    private static readonly string[] Enchantments =
    {
        "BAR_536e", "BAR_536te", "BAR_536t2e", "BAR_842e", "BAR_842e2", "BAR_842e3",
        "BAR_880e", "BAR_891e", "BAR_891e2", "BAR_891e3"
    };

    private static IEnumerable<string> SpellIds => Families.SelectMany(f => new[] { f.Id1, f.Id2, f.Id3 });
    private static IEnumerable<string> AllDefinitionIds => SpellIds.Concat(Tokens).Concat(Enchantments);

    internal static void Run()
    {
        AdmissionAndMetadata();
        UpgradeRules();
        PlayAllRanks();
        CardSpecific();
        Console.WriteLine("PASS Forged in the Barrens Ranked spells (10 cards, 3 ranks each)");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "BarrensRanked: " + message);

    private static Game NewGame(CardClass heroClass, int seed, int baseMana)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = heroClass,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Deck("CS2_182"),
            Player2Deck = Deck("CS2_182")
        });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray())
            {
                owner.HandZone.Remove(opening);
                owner.SetasideZone.Add(opening);
            }
            owner.BaseMana = baseMana;
        }
        return game;
    }

    private static List<Card> Deck(string filler, params string[] specialCards) =>
        specialCards.Select(Cards.FromId)
            .Concat(Enumerable.Repeat(Cards.FromId(filler), Math.Max(0, 30 - specialCards.Length)))
            .ToList();

    private static void SetDeck(Controller player, params string[] ids)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (var id in ids)
            Entity.FromCard(player, Cards.FromId(id), zone: player.DeckZone);
    }

    private static IPlayable AddToHand(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static IPlayable AddToDeck(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.DeckZone);

    private static Minion Summon(Controller player, string cardId) =>
        (Minion)Entity.FromCard(player, Cards.FromId(cardId), zone: player.BoardZone);

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play of " + card.Card.Id);
    }

    private static void End(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn");

    private static long Draws(Game game) => game.Random.CaptureState().DrawCount;

    private static void AdmissionAndMetadata()
    {
        Check(Families.Length == 10 && SpellIds.Distinct().Count() == 30, "ten families with 30 rank spells");
        Check(Tokens.Length == 4 && Enchantments.Length == 10 && AllDefinitionIds.Distinct().Count() == 44,
            "44 related definitions");

        foreach (var family in Families)
        {
            var ranks = new[] { family.Id1, family.Id2, family.Id3 };
            for (int rank = 0; rank < ranks.Length; rank++)
            {
                string id = ranks[rank];
                var card = Cards.FromId(id);
                Check(card != null, id + " exists");
                Check(card.Implemented, id + " implemented");
                Check(card.Type == CardType.SPELL && card.Class == family.Class && card.Cost == family.Cost,
                    id + " class, cost and type");
                Check(card.Collectible == (rank == 0), id + " collectible only at rank 1");
                Check(card.ExcludeFromLegacyRandomPools, id + " excluded from legacy random pools");
                Check(EffectModules.ByDbfId.TryGetValue(card.AssetId, out string moduleId) && moduleId == id,
                    id + " registered in EffectModules");
            }
        }

        foreach (var id in Tokens.Concat(Enchantments))
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && !card.Collectible && card.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(card.AssetId, out string moduleId) && moduleId == id,
                id + " registered token/enchantment");
        }

        VerifyFacts();
    }

    private static void VerifyFacts()
    {
        using var document = JsonDocument.Parse(File.ReadAllText("facts/violet-hold-2026-09.json"));
        var remaining = new HashSet<string>(AllDefinitionIds, StringComparer.Ordinal);
        var sections = new[]
        {
            document.RootElement.GetProperty("cards"),
            document.RootElement.GetProperty("overlay").GetProperty("cards")
        };
        foreach (var rows in sections)
        {
            foreach (var row in rows.EnumerateArray())
            {
                if (row.TryGetProperty("snapshot", out _)) continue;
                string id = row.GetProperty("id").GetString();
                if (!remaining.Remove(id)) continue;

                var card = Cards.FromId(id);
                var tags = row.GetProperty("tags").EnumerateArray()
                    .ToDictionary(pair => (GameTag)pair[0].GetInt32(), pair => pair[1].GetInt32());
                Check(card != null && card.AssetId == row.GetProperty("dbf").GetInt32()
                    && card.Name == row.GetProperty("name").GetString(), id + " fact identity");
                string printed = row.GetProperty("text").GetString();
                Check(card.Text == printed || card.Text == printed + " @spelldmg",
                    $"{id} fact text: expected {JsonSerializer.Serialize(printed)}, got {JsonSerializer.Serialize(card.Text)}");
                Check(card.Cost == tags.GetValueOrDefault(GameTag.COST)
                    && card.ATK == tags.GetValueOrDefault(GameTag.ATK)
                    && card.Health == tags.GetValueOrDefault(GameTag.HEALTH), id + " fact cost and stats");
                Check((int)card.Type == tags[GameTag.CARDTYPE] && (int)card.Class == tags[GameTag.CLASS]
                    && card.Collectible == (tags.GetValueOrDefault(GameTag.COLLECTIBLE) != 0), id + " fact type, class, collectibility");
                Check(card.Rush == (tags.GetValueOrDefault(GameTag.RUSH) != 0), id + " fact Rush");
                int race = tags.GetValueOrDefault((GameTag)200);
                Check(race == 0 || card.Races.SequenceEqual(new[] { (Race)race }), id + " fact race");
            }
        }
        Check(remaining.Count == 0, "all 44 definitions are present in facts");
    }

    private static void UpgradeRules()
    {
        foreach (var family in Families)
        {
            var game = NewGame(family.Class, 11, 4);
            var player = game.Player1;
            var inHand = AddToHand(player, family.Id1);
            var inDeck = AddToDeck(player, family.Id1);
            int handId = inHand.Id, deckId = inDeck.Id;
            int handPosition = inHand.ZonePosition, deckPosition = inDeck.ZonePosition;
            Check(inHand.Card.Id == family.Id1 && inDeck.Card.Id == family.Id1, family.Id1 + " enters as rank 1 at 4 mana");

            Check(Generic.ChangeManaCrystal.Invoke(player, 1, false) && player.BaseMana == 5,
                family.Id1 + " fixture reaches 5 mana");
            Check(ReferenceEquals(game.IdEntityDic[handId], inHand) && inHand.Card.Id == family.Id2
                && inHand.Zone == player.HandZone && inHand.ZonePosition == handPosition,
                family.Id1 + " upgrades in hand at 5 mana without changing identity or position");
            Check(ReferenceEquals(game.IdEntityDic[deckId], inDeck) && inDeck.Card.Id == family.Id2
                && inDeck.Zone == player.DeckZone && inDeck.ZonePosition == deckPosition,
                family.Id1 + " upgrades in deck at 5 mana without changing identity or position");

            Check(Generic.ChangeManaCrystal.Invoke(player, 5, false) && player.BaseMana == 10,
                family.Id1 + " fixture reaches 10 mana");
            Check(inHand.Card.Id == family.Id3 && inDeck.Card.Id == family.Id3,
                family.Id1 + " upgrades to rank 3 in hand and deck at 10 mana");

            Check(Generic.ChangeManaCrystal.Invoke(player, -9, false) && player.BaseMana == 1,
                family.Id1 + " fixture drops to 1 mana");
            player.UsedMana = 0;
            Check(inHand.Card.Id == family.Id3 && inDeck.Card.Id == family.Id3,
                family.Id1 + " never downgrades");
            DragonsProof.VerifyCloneAndSnapshot(game, family.Id3 + " upgraded");
        }

        // Entering hand or deck after the threshold upgrades immediately.
        var atFive = NewGame(CardClass.ROGUE, 12, 5);
        Check(AddToHand(atFive.Player1, "BAR_319").Card.Id == "BAR_319t"
            && AddToDeck(atFive.Player1, "BAR_319").Card.Id == "BAR_319t",
            "entering hand or deck at 5 mana arrives at rank 2");
        var atTen = NewGame(CardClass.ROGUE, 13, 10);
        Check(AddToHand(atTen.Player1, "BAR_319").Card.Id == "BAR_319t2"
            && AddToDeck(atTen.Player1, "BAR_319").Card.Id == "BAR_319t2",
            "entering hand or deck at 10 mana arrives at rank 3");
        var generated = atTen.Player1.DeckZone.AddGenerated(Cards.FromId("BAR_319"), atTen.Player1.Hero);
        Check(generated != null && generated.Card.Id == "BAR_319t2", "AddGenerated into deck at 10 mana upgrades");
        var shuffled = Entity.FromCard(atTen.Player1, Cards.FromId("BAR_319"));
        Check(Generic.ShuffleIntoDeck(atTen.Player1, atTen.Player1.Hero, shuffled) && shuffled.Card.Id == "BAR_319t2",
            "shuffling into deck at 10 mana upgrades");

        // A rank 2 card entering at 4 mana stays rank 2; thresholds only ever go up.
        var rankTwo = NewGame(CardClass.ROGUE, 14, 4);
        var held = AddToHand(rankTwo.Player1, "BAR_319t");
        Check(held.Card.Id == "BAR_319t", "rank 2 does not downgrade when added below 5 mana");
        Generic.ChangeManaCrystal.Invoke(rankTwo.Player1, 1, false);
        Check(held.Card.Id == "BAR_319t", "rank 2 stays rank 2 at 5 mana");
        Generic.ChangeManaCrystal.Invoke(rankTwo.Player1, 5, false);
        Check(held.Card.Id == "BAR_319t2", "rank 2 upgrades to rank 3 at 10 mana");

        // ManaCrystalSetTask raises and lowers maximum mana.
        var setCrystals = NewGame(CardClass.ROGUE, 15, 4);
        var setHand = AddToHand(setCrystals.Player1, "BAR_319");
        var setDeck = AddToDeck(setCrystals.Player1, "BAR_319");
        new ManaCrystalSetTask(10, both: false).Process(setCrystals, setCrystals.Player1, setCrystals.Player1.Hero, null);
        Check(setCrystals.Player1.BaseMana == 10 && setHand.Card.Id == "BAR_319t2" && setDeck.Card.Id == "BAR_319t2",
            "setting maximum mana to 10 upgrades hand and deck");
        new ManaCrystalSetTask(2, both: false).Process(setCrystals, setCrystals.Player1, setCrystals.Player1.Hero, null);
        Check(setHand.Card.Id == "BAR_319t2" && setDeck.Card.Id == "BAR_319t2",
            "setting maximum mana lower never downgrades");

        // A real mana-ramp card and a natural turn-start crystal both trigger the upgrade.
        var ramp = NewGame(CardClass.DRUID, 16, 4);
        var rampHand = AddToHand(ramp.Player1, "BAR_536");
        var rampDeck = AddToDeck(ramp.Player1, "BAR_536");
        Play(ramp, AddToHand(ramp.Player1, "CS2_013"));
        Check(ramp.Player1.BaseMana == 5 && rampHand.Card.Id == "BAR_536t" && rampDeck.Card.Id == "BAR_536t",
            "Wild Growth reaching 5 mana upgrades Ranked spells in hand and deck");

        var turnStart = NewGame(CardClass.ROGUE, 17, 4);
        var turnHand = AddToHand(turnStart.Player1, "BAR_319");
        End(turnStart);
        End(turnStart);
        Check(turnStart.Player1.BaseMana == 5 && turnHand.Card.Id == "BAR_319t",
            "the natural turn-start mana crystal upgrades hand cards at 5 mana");

        // Upgrade transformations keep enchantments and cost modifiers.
        var discount = NewGame(CardClass.ROGUE, 18, 4);
        var stab = AddToHand(discount.Player1, "BAR_319");
        Generic.AddEnchantmentBlock(discount, Cards.FromId("BAR_536e"), stab, stab);
        Check(stab.Cost == 1, "fixture discount applied");
        Generic.ChangeManaCrystal.Invoke(discount.Player1, 1, false);
        Check(stab.Card.Id == "BAR_319t" && stab.Cost == 1
            && stab.AppliedEnchantments?.Any(e => e.Card.Id == "BAR_536e") == true,
            "rank 2 upgrade preserves cost enchantments");
        Generic.ChangeManaCrystal.Invoke(discount.Player1, 5, false);
        Check(stab.Card.Id == "BAR_319t2" && stab.Cost == 1
            && stab.AppliedEnchantments?.Count(e => e.Card.Id == "BAR_536e") == 1,
            "rank 3 upgrade preserves a single copy of the cost enchantment");
        DragonsProof.VerifyCloneAndSnapshot(discount, "discounted BAR_319t2");
        DirectMaximumManaPaths();
        TransformedIntoRanked();
    }

    private static void DirectMaximumManaPaths()
    {
        var starting = new Game(new GameConfig
        {
            RandomSeed = 19,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1StartingMana = 10,
            Player1HeroClass = CardClass.ROGUE,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Deck("CS2_182", "BAR_319"),
            Player2Deck = Deck("CS2_182")
        });
        starting.StartGame(stopBeforeShuffling: true);
        Check(starting.Player1.BaseMana == 10
            && starting.Player1.DeckZone.Any(card => card.Card.Id == "BAR_319t2"),
            "a direct starting-mana assignment upgrades cards already in the deck");

        var map = NewGame(CardClass.ROGUE, 20, 4);
        var inDeck = AddToDeck(map.Player1, "BAR_319");
        var treasure = AddToHand(map.Player1, "ULDA_301");
        var task = map.Player1.Options().FirstOrDefault(candidate =>
            candidate.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && candidate.Source?.Id == treasure.Id);
        Check(task != null && map.Process(task), "Map of Uldum opens its first Discover");
        Check(map.Player1.BaseMana == 5 && inDeck.Card.Id == "BAR_319t",
            "Map of Uldum's direct mana-crystal assignment upgrades hand and deck");
    }

    private static void TransformedIntoRanked()
    {
        var game = NewGame(CardClass.ROGUE, 21, 10);
        var inHand = AddToHand(game.Player1, "CS2_029");
        var inDeck = AddToDeck(game.Player1, "CS2_029");
        int historyStart = game.PowerHistory.Full.Count;
        Generic.ChangeEntity(game.Player1, inHand, Cards.FromId("BAR_319"), true);
        int handChanges = game.PowerHistory.Full.Skip(historyStart)
            .OfType<SabberStoneCore.Kettle.PowerHistoryChangeEntity>()
            .Count(e => e.Entity.Id == inHand.Id);
        Check(handChanges == 1, "transforming a hand card into a Ranked spell emits a single CHANGE_ENTITY");
        historyStart = game.PowerHistory.Full.Count;
        Generic.ChangeEntity(game.Player1, inDeck, Cards.FromId("BAR_319"), true);
        int deckChanges = game.PowerHistory.Full.Skip(historyStart)
            .OfType<SabberStoneCore.Kettle.PowerHistoryChangeEntity>()
            .Count(e => e.Entity.Id == inDeck.Id);
        Check(deckChanges == 1, "transforming a deck card into a Ranked spell emits a single CHANGE_ENTITY");
        Check(inHand.Card.Id == "BAR_319t2" && inDeck.Card.Id == "BAR_319t2",
            "transforming a hand or deck card into a Ranked spell immediately upgrades it to the current rank");
        DragonsProof.VerifyCloneAndSnapshot(game, "transformed BAR_319t2");
    }

    private static void PlayAllRanks()
    {
        foreach (var family in Families)
        {
            for (int rank = 0; rank < 3; rank++)
            {
                int baseMana = rank == 0 ? 4 : rank == 1 ? 5 : 10;
                string expectedId = rank == 0 ? family.Id1 : rank == 1 ? family.Id2 : family.Id3;
                for (int seed = 1; seed <= 3; seed++)
                {
                    var game = NewGame(family.Class, seed, baseMana);
                    var spell = AddToHand(game.Player1, family.Id1);
                    Check(spell.Card.Id == expectedId && spell.Cost == family.Cost,
                        $"{family.Id1} at {baseMana} mana is {expectedId} with cost {family.Cost}");
                    family.Prove(game, game.Player1, spell, rank);
                    DragonsProof.VerifyCloneAndSnapshot(game, $"{expectedId} seed={seed}");
                }
                Console.WriteLine("PASS " + expectedId);
            }
        }
    }

    private static void TameBeast(Game game, Controller p, IPlayable spell, int rank)
    {
        var ids = new[] { "BAR_034t3", "BAR_034t4", "BAR_034t5" };
        int stats = 2 * (rank + 1);
        Play(game, spell);
        Check(p.BoardZone.Count == 1, "Tame Beast summons one Beast");
        var beast = p.BoardZone[0];
        Check(beast.Card.Id == ids[rank] && beast.AttackDamage == stats && beast.Health == stats
            && beast.IsRace(Race.BEAST) && beast.IsRush, $"Tame Beast rank {rank + 1} summons {ids[rank]}");
    }

    private static void ChainLightning(Game game, Controller p, IPlayable spell, int rank)
    {
        int damage = 2 + rank;
        var left = Summon(p.Opponent, "CS2_182");
        var middle = Summon(p.Opponent, "CS2_182");
        var right = Summon(p.Opponent, "CS2_182");
        Check(p.Options().Where(t => t.Source?.Id == spell.Id).All(t => t.Target is Minion),
            "Chain Lightning targets minions only");
        Play(game, spell, middle);
        Check(middle.Damage == damage
            && ((left.Damage == damage && right.Damage == 0) || (left.Damage == 0 && right.Damage == damage)),
            $"Chain Lightning rank {rank + 1} hits the target and one random adjacent minion");
    }

    private static void Flurry(Game game, Controller p, IPlayable spell, int rank)
    {
        int count = rank + 1;
        var enemies = Enumerable.Range(0, 4).Select(_ => Summon(p.Opponent, "CS2_182")).ToArray();
        var ally = Summon(p, "CS2_182");
        Play(game, spell);
        Check(enemies.Count(m => m.IsFrozen) == count && enemies.Count(m => !m.IsFrozen) == 4 - count
            && !ally.IsFrozen, $"Flurry rank {rank + 1} freezes {count} random enemy minions");
    }

    private static void Condemn(Game game, Controller p, IPlayable spell, int rank)
    {
        int damage = rank + 1;
        var first = Summon(p.Opponent, "CS2_186");
        var second = Summon(p.Opponent, "CS2_186");
        var ally = Summon(p, "CS2_186");
        Play(game, spell);
        Check(first.Damage == damage && second.Damage == damage && ally.Damage == 0
            && p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0,
            $"Condemn rank {rank + 1} deals {damage} to every enemy minion only");
    }

    private static void WickedStab(Game game, Controller p, IPlayable spell, int rank)
    {
        int damage = 2 * (rank + 1);
        var target = Summon(p.Opponent, "CS2_186");
        Play(game, spell, target);
        Check(target.Damage == damage && p.Opponent.Hero.Damage == 0,
            $"Wicked Stab rank {rank + 1} deals {damage}");
    }

    private static void LivingSeed(Game game, Controller p, IPlayable spell, int rank)
    {
        int discount = rank + 1;
        var enchant = new[] { "BAR_536e", "BAR_536te", "BAR_536t2e" }[rank];
        SetDeck(p, "CS2_182", "CS2_119");
        Play(game, spell);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == 1, "Living Seed draws exactly one card");
        var drawn = p.HandZone[0];
        Check(drawn.Card.Id == "CS2_119" && drawn.Cost == 4 - discount
            && drawn.AppliedEnchantments?.Any(e => e.Card.Id == enchant) == true,
            $"Living Seed rank {rank + 1} draws the Beast at cost {4 - discount}");
        Check(p.DeckZone[0].Card.Id == "CS2_182", "the non-Beast stays in the deck");
    }

    private static void Conditioning(Game game, Controller p, IPlayable spell, int rank)
    {
        int buff = rank + 1;
        var enchant = new[] { "BAR_842e", "BAR_842e2", "BAR_842e3" }[rank];
        var raptor = (Minion)AddToHand(p, "CS2_172");
        var yeti = (Minion)AddToHand(p, "CS2_182");
        var other = AddToHand(p, "CS2_029");
        int otherCost = other.Cost;
        Play(game, spell);
        Check(raptor.AttackDamage == 3 + buff && raptor.Health == 2 + buff
            && yeti.AttackDamage == 4 + buff && yeti.Health == 5 + buff,
            $"Conditioning rank {rank + 1} gives minions in hand +{buff}/+{buff}");
        Check(raptor.AppliedEnchantments?.Any(e => e.Card.Id == enchant) == true
            && yeti.AppliedEnchantments?.Any(e => e.Card.Id == enchant) == true,
            "Conditioning applies the matching enchantment to each minion");
        Check(other.Cost == otherCost, "Conditioning leaves spells in hand unchanged");
        Check(p.Opponent.HandZone.Count == 0, "Conditioning leaves the opponent's hand unchanged");
    }

    private static void Conviction(Game game, Controller p, IPlayable spell, int rank)
    {
        int count = rank + 1;
        var friendly = Enumerable.Range(0, 4).Select(_ => Summon(p, "CS2_182")).ToArray();
        var enemy = Summon(p.Opponent, "CS2_182");
        Play(game, spell);
        Check(friendly.Count(m => m.AttackDamage == 7) == count
            && friendly.Count(m => m.AttackDamage == 4) == 4 - count,
            $"Conviction rank {rank + 1} buffs {count} random friendly minions");
        Check(friendly.Where(m => m.AttackDamage == 7)
            .All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "BAR_880e") == true)
            && enemy.AttackDamage == 4, "Conviction only buffs the chosen friendly minions");
    }

    private static void Fury(Game game, Controller p, IPlayable spell, int rank)
    {
        int bonus = rank + 2;
        var enchant = new[] { "BAR_891e", "BAR_891e2", "BAR_891e3" }[rank];
        Play(game, spell);
        Check(p.Hero.AttackDamage == bonus && p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == enchant) == true,
            $"Fury rank {rank + 1} gives the hero +{bonus} Attack this turn");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK),
            "Fury's Attack lets the hero attack");
        End(game);
        Check(p.Hero.AttackDamage == 0, "Fury's Attack expires at end of turn");
    }

    private static void ImpSwarm(Game game, Controller p, IPlayable spell, int rank)
    {
        int count = rank + 1;
        Play(game, spell);
        var imps = p.BoardZone.Where(m => m.Card.Id == "BAR_914t3").ToArray();
        Check(imps.Length == count && imps.All(m => m.AttackDamage == 3 && m.Health == 2 && m.IsRace(Race.DEMON)),
            $"Imp Swarm rank {rank + 1} summons {count} 3/2 Demons");
    }

    private static void CardSpecific()
    {
        TameBeastBoardSpace();
        ChainLightningEdges();
        FlurryEdgeCases();
        CondemnKillsAndSpellDamage();
        WickedStabTargets();
        LivingSeedDeckCases();
        ConditioningStacking();
        ConvictionEdgeCases();
        FuryStackingAndSnapshot();
        ImpSwarmBoardSpace();
    }

    private static void TameBeastBoardSpace()
    {
        var full = NewGame(CardClass.HUNTER, 21, 4);
        for (int i = 0; i < 7; i++) Summon(full.Player1, "CS2_182");
        Play(full, AddToHand(full.Player1, "BAR_034"));
        Check(full.Player1.BoardZone.Count == 7 && full.Player1.BoardZone.All(m => m.Card.Id == "CS2_182"),
            "Tame Beast on a full board summons nothing");

        var lastSlot = NewGame(CardClass.HUNTER, 22, 4);
        for (int i = 0; i < 6; i++) Summon(lastSlot.Player1, "CS2_182");
        Play(lastSlot, AddToHand(lastSlot.Player1, "BAR_034"));
        Check(lastSlot.Player1.BoardZone.Count == 7 && lastSlot.Player1.BoardZone[6].Card.Id == "BAR_034t3",
            "Tame Beast fills the last free board slot");
    }

    private static void ChainLightningEdges()
    {
        var edge = NewGame(CardClass.SHAMAN, 23, 4);
        var left = Summon(edge.Player1.Opponent, "CS2_182");
        var right = Summon(edge.Player1.Opponent, "CS2_182");
        Play(edge, AddToHand(edge.Player1, "BAR_044"), right);
        Check(left.Damage == 2 && right.Damage == 2, "Chain Lightning at a board edge hits the single neighbor");

        var loneGame = NewGame(CardClass.SHAMAN, 24, 4);
        var lone = Summon(loneGame.Player1.Opponent, "CS2_182");
        long before = Draws(loneGame);
        Play(loneGame, AddToHand(loneGame.Player1, "BAR_044"), lone);
        Check(lone.Damage == 2 && Draws(loneGame) == before,
            "Chain Lightning with no adjacent minion hits only the target and consumes no RNG");

        var friendly = NewGame(CardClass.SHAMAN, 25, 4);
        var ownFirst = Summon(friendly.Player1, "CS2_182");
        var ownSecond = Summon(friendly.Player1, "CS2_182");
        var friendlySpell = AddToHand(friendly.Player1, "BAR_044");
        Check(friendly.Player1.Options().Any(t => t.Source?.Id == friendlySpell.Id && t.Target?.Id == ownFirst.Id),
            "Chain Lightning can target friendly minions");
        Play(friendly, friendlySpell, ownFirst);
        Check(ownFirst.Damage == 2 && ownSecond.Damage == 2,
            "Chain Lightning damages a friendly target and its neighbor");

        var spellPower = NewGame(CardClass.SHAMAN, 26, 4);
        Summon(spellPower.Player1, "EX1_012");
        var bigFirst = Summon(spellPower.Player1.Opponent, "CS2_186");
        var bigSecond = Summon(spellPower.Player1.Opponent, "CS2_186");
        Play(spellPower, AddToHand(spellPower.Player1, "BAR_044"), bigFirst);
        Check(bigFirst.Damage == 3 && bigSecond.Damage == 3,
            "Chain Lightning applies Spell Damage to both hits");

        var sides = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(CardClass.SHAMAN, seed, 4);
            var a = Summon(random.Player1.Opponent, "CS2_182");
            var b = Summon(random.Player1.Opponent, "CS2_182");
            var c = Summon(random.Player1.Opponent, "CS2_182");
            long drawsBefore = Draws(random);
            Play(random, AddToHand(random.Player1, "BAR_044"), b);
            Check(b.Damage == 2 && ((a.Damage == 2) != (c.Damage == 2)),
                "Chain Lightning always damages exactly one of two neighbors");
            Check(Draws(random) == drawsBefore + 1,
                "Chain Lightning consumes one random draw when choosing between two neighbors");
            sides.Add(a.Damage == 2 ? "left" : "right");
        }
        Check(sides.Count == 2, "Chain Lightning's adjacent choice uses RNG");
    }

    private static void FlurryEdgeCases()
    {
        var empty = NewGame(CardClass.MAGE, 31, 4);
        var ally = Summon(empty.Player1, "CS2_182");
        long before = Draws(empty);
        Play(empty, AddToHand(empty.Player1, "BAR_305"));
        Check(!ally.IsFrozen && Draws(empty) == before,
            "Flurry with no enemy minions freezes nothing and consumes no RNG");

        var few = NewGame(CardClass.MAGE, 32, 10);
        var lone = Summon(few.Player1.Opponent, "CS2_182");
        Play(few, AddToHand(few.Player1, "BAR_305"));
        Check(lone.IsFrozen, "Flurry rank 3 freezes the only enemy minion when fewer than three exist");

        var distinct = NewGame(CardClass.MAGE, 33, 5);
        var enemies = Enumerable.Range(0, 4).Select(_ => Summon(distinct.Player1.Opponent, "CS2_182")).ToArray();
        long drawsBefore = Draws(distinct);
        Play(distinct, AddToHand(distinct.Player1, "BAR_305"));
        Check(enemies.Count(m => m.IsFrozen) == 2 && Draws(distinct) > drawsBefore,
            "Flurry rank 2 freezes two distinct enemies using RNG");

        var skipFrozen = NewGame(CardClass.MAGE, 34, 5);
        var alreadyFrozen = Summon(skipFrozen.Player1.Opponent, "CS2_182");
        alreadyFrozen.IsFrozen = true;
        var freshA = Summon(skipFrozen.Player1.Opponent, "CS2_182");
        var freshB = Summon(skipFrozen.Player1.Opponent, "CS2_182");
        long skipDrawsBefore = Draws(skipFrozen);
        Play(skipFrozen, AddToHand(skipFrozen.Player1, "BAR_305"));
        Check(alreadyFrozen.IsFrozen && freshA.IsFrozen && freshB.IsFrozen && Draws(skipFrozen) == skipDrawsBefore,
            "Flurry rank 2 skips already-frozen minions and freezes the two unfrozen ones without wasting RNG");
    }

    private static void CondemnKillsAndSpellDamage()
    {
        var kill = NewGame(CardClass.PRIEST, 41, 4);
        var boar = Summon(kill.Player1.Opponent, "CS2_171");
        Play(kill, AddToHand(kill.Player1, "BAR_314"));
        Check(boar.Zone == kill.Player1.Opponent.GraveyardZone && kill.Player1.Opponent.BoardZone.Count == 0,
            "Condemn rank 1 kills 1-Health enemy minions");

        var spellPower = NewGame(CardClass.PRIEST, 42, 4);
        Summon(spellPower.Player1, "EX1_012");
        var big = Summon(spellPower.Player1.Opponent, "CS2_186");
        Play(spellPower, AddToHand(spellPower.Player1, "BAR_314"));
        Check(big.Damage == 2, "Condemn applies Spell Damage");
    }

    private static void WickedStabTargets()
    {
        var hero = NewGame(CardClass.ROGUE, 51, 5);
        var spell = AddToHand(hero.Player1, "BAR_319");
        var minion = Summon(hero.Player1.Opponent, "CS2_186");
        var options = hero.Player1.Options().Where(t => t.Source?.Id == spell.Id).ToArray();
        Check(options.All(t => t.Target != null)
            && options.Any(t => t.Target?.Id == hero.Player1.Opponent.Hero.Id)
            && options.Any(t => t.Target?.Id == minion.Id)
            && options.Any(t => t.Target?.Id == hero.Player1.Hero.Id),
            "Wicked Stab can target any character");
        Play(hero, spell, hero.Player1.Opponent.Hero);
        Check(hero.Player1.Opponent.Hero.Damage == 4 && hero.Player1.Hero.Damage == 0 && minion.Damage == 0,
            "Wicked Stab rank 2 deals 4 to the enemy hero");

        var ownHero = NewGame(CardClass.ROGUE, 52, 4);
        Play(ownHero, AddToHand(ownHero.Player1, "BAR_319"), ownHero.Player1.Hero);
        Check(ownHero.Player1.Hero.Damage == 2 && ownHero.Player1.Opponent.Hero.Damage == 0,
            "Wicked Stab can damage the caster's own hero for 2");

        var spellPower = NewGame(CardClass.ROGUE, 53, 4);
        Summon(spellPower.Player1, "EX1_012");
        Play(spellPower, AddToHand(spellPower.Player1, "BAR_319"), spellPower.Player1.Opponent.Hero);
        Check(spellPower.Player1.Opponent.Hero.Damage == 3, "Wicked Stab applies Spell Damage");
    }

    private static void LivingSeedDeckCases()
    {
        var noBeast = NewGame(CardClass.DRUID, 61, 4);
        SetDeck(noBeast.Player1, "CS2_182", "CS2_029");
        long before = Draws(noBeast);
        Play(noBeast, AddToHand(noBeast.Player1, "BAR_536"));
        Check(noBeast.Player1.DeckZone.Count == 2 && noBeast.Player1.HandZone.Count == 0
            && noBeast.Player1.Hero.Health == 30 && Draws(noBeast) == before,
            "Living Seed with no Beast in deck draws nothing and takes no fatigue");

        var chosen = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(CardClass.DRUID, seed, 4);
            SetDeck(random.Player1, "CS2_171", "CS2_172", "CS2_182");
            long drawsBefore = Draws(random);
            Play(random, AddToHand(random.Player1, "BAR_536"));
            Check(random.Player1.HandZone.Count == 1 && random.Player1.DeckZone.Count == 2,
                "Living Seed draws exactly one of the Beasts");
            var drawn = random.Player1.HandZone[0];
            Check(drawn.Card.Id is "CS2_171" or "CS2_172"
                && drawn.AppliedEnchantments?.Any(e => e.Card.Id == "BAR_536e") == true,
                "only a Beast is drawn and it receives the rank 1 discount");
            Check(Draws(random) > drawsBefore, "choosing among multiple Beasts consumes RNG");
            chosen.Add(drawn.Card.Id);
        }
        Check(chosen.Count == 2, "Living Seed's Beast choice uses RNG");

        var clamp = NewGame(CardClass.DRUID, 62, 10);
        SetDeck(clamp.Player1, "CS2_171");
        Play(clamp, AddToHand(clamp.Player1, "BAR_536"));
        Check(clamp.Player1.HandZone.Count == 1 && clamp.Player1.HandZone[0].Cost == 0
            && clamp.Player1.HandZone[0].AppliedEnchantments?.Any(e => e.Card.Id == "BAR_536t2e") == true,
            "Living Seed rank 3 clamps a 1-cost Beast at 0");
    }

    private static void ConditioningStacking()
    {
        var stack = NewGame(CardClass.WARRIOR, 71, 5);
        var minion = (Minion)AddToHand(stack.Player1, "CS2_172");
        Play(stack, AddToHand(stack.Player1, "BAR_842"));
        Check(minion.AttackDamage == 5 && minion.Health == 4, "Conditioning rank 2 gives +2/+2");
        Play(stack, AddToHand(stack.Player1, "BAR_842"));
        Check(minion.AttackDamage == 7 && minion.Health == 6, "two Conditioning casts stack");
        var late = (Minion)AddToHand(stack.Player1, "CS2_172");
        Check(late.AttackDamage == 3 && late.Health == 2, "a minion added after Conditioning is not buffed");

        var empty = NewGame(CardClass.WARRIOR, 72, 4);
        Play(empty, AddToHand(empty.Player1, "BAR_842"));
        Check(empty.Player1.HandZone.Count == 0, "Conditioning resolves with no minions in hand");
    }

    private static void ConvictionEdgeCases()
    {
        var empty = NewGame(CardClass.PALADIN, 81, 4);
        var enemy = Summon(empty.Player1.Opponent, "CS2_182");
        Play(empty, AddToHand(empty.Player1, "BAR_880"));
        Check(enemy.AttackDamage == 4, "Conviction with no friendly minions does nothing");

        var solo = NewGame(CardClass.PALADIN, 82, 10);
        var lone = Summon(solo.Player1, "CS2_182");
        Play(solo, AddToHand(solo.Player1, "BAR_880"));
        Check(lone.AttackDamage == 7 && lone.AppliedEnchantments?.Count(e => e.Card.Id == "BAR_880e") == 1,
            "Conviction rank 3 applies +3 once when only one friendly minion exists");

        var permanent = NewGame(CardClass.PALADIN, 83, 4);
        var friendly = Enumerable.Range(0, 3).Select(_ => Summon(permanent.Player1, "CS2_182")).ToArray();
        Play(permanent, AddToHand(permanent.Player1, "BAR_880"));
        Check(friendly.Count(m => m.AttackDamage == 7) == 1, "Conviction rank 1 buffs one random friendly minion");
        var buffed = friendly.Single(m => m.AttackDamage == 7);
        End(permanent);
        End(permanent);
        Check(buffed.AttackDamage == 7, "Conviction's Attack bonus is permanent");

        var picked = new HashSet<int>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(CardClass.PALADIN, seed, 4);
            var minions = Enumerable.Range(0, 3).Select(_ => Summon(random.Player1, "CS2_182")).ToArray();
            Play(random, AddToHand(random.Player1, "BAR_880"));
            Check(minions.Count(m => m.AttackDamage == 7) == 1, "Conviction rank 1 buffs exactly one minion");
            picked.Add(Array.FindIndex(minions, m => m.AttackDamage == 7));
        }
        Check(picked.Count == 3, "Conviction's random friendly minion uses RNG");
    }

    private static void FuryStackingAndSnapshot()
    {
        var stack = NewGame(CardClass.DEMONHUNTER, 91, 4);
        Play(stack, AddToHand(stack.Player1, "BAR_891"));
        Play(stack, AddToHand(stack.Player1, "BAR_891"));
        Check(stack.Player1.Hero.AttackDamage == 4, "two Fury rank 1 casts stack to +4 Attack");
        End(stack);
        Check(stack.Player1.Hero.AttackDamage == 0, "stacked Fury expires at end of turn");

        var snapshot = NewGame(CardClass.DEMONHUNTER, 92, 4);
        Play(snapshot, AddToHand(snapshot.Player1, "BAR_891"));
        Check(snapshot.Player1.Hero.AttackDamage == 2, "Fury rank 1 gives +2 Attack");
        DragonsProof.VerifyCloneAndSnapshot(snapshot, "Fury active");
        Check(snapshot.Player1.Hero.AttackDamage == 2, "Fury stays active through clone and snapshot");
        End(snapshot);
        Check(snapshot.Player1.Hero.AttackDamage == 0, "Fury expires after the snapshot round trip");
    }

    private static void ImpSwarmBoardSpace()
    {
        var nearlyFull = NewGame(CardClass.WARLOCK, 101, 10);
        for (int i = 0; i < 5; i++) Summon(nearlyFull.Player1, "CS2_182");
        Play(nearlyFull, AddToHand(nearlyFull.Player1, "BAR_914"));
        Check(nearlyFull.Player1.BoardZone.Count == 7
            && nearlyFull.Player1.BoardZone.Count(m => m.Card.Id == "BAR_914t3") == 2,
            "Imp Swarm rank 3 fills only the remaining board slots");

        var full = NewGame(CardClass.WARLOCK, 102, 4);
        for (int i = 0; i < 7; i++) Summon(full.Player1, "CS2_182");
        Play(full, AddToHand(full.Player1, "BAR_914"));
        Check(full.Player1.BoardZone.Count == 7 && full.Player1.BoardZone.All(m => m.Card.Id == "CS2_182"),
            "Imp Swarm on a full board summons nothing");
    }
}
