using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HsSim;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class StormwindLowRiskProof
{
    private static readonly string[] CollectibleIds =
    {
        "SW_055", "SW_067", "SW_093", "SW_094", "SW_107", "SW_442"
    };

    private static readonly string[] RegisteredIds = CollectibleIds.Concat(new[] { "SW_093e" }).ToArray();

    internal static void Run()
    {
        AdmissionAndMetadata();
        VerifyFacts();
        foreach (int seat in new[] { 1, 2 })
        {
            ImpatientShopkeep(seat);
            StockadesGuard(seat);
            StormwindFreebooter(seat);
            HeavyPlate(seat);
            FireSale(seat);
            VoidShard(seat);
        }
        Console.WriteLine("PASS Stormwind low-risk Wild cards (6 collectibles)");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "StormwindLowRisk: " + message);

    private static Game NewGame(CardClass actorClass, int seat, int seed = 17)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = seat,
            Shuffle = false,
            SkipMulligan = true,
            Logging = false,
            History = true,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = seat == 1 ? actorClass : CardClass.MAGE,
            Player2HeroClass = seat == 2 ? actorClass : CardClass.MAGE,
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
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            owner.TemporaryMana = 0;
        }
        Check(game.CurrentPlayer == Actor(game, seat), "fixture starts with seat " + seat);
        return game;
    }

    private static Controller Actor(Game game, int seat) => seat == 1 ? game.Player1 : game.Player2;

    private static Controller Opponent(Game game, int seat) => seat == 1 ? game.Player2 : game.Player1;

    private static List<Card> Deck(string filler, params string[] topCards) =>
        Enumerable.Repeat(filler, Math.Max(0, 30 - topCards.Length))
            .Concat(topCards)
            .Select(Cards.FromId)
            .ToList();

    private static void SetDeck(Controller owner, params string[] ids)
    {
        foreach (var card in owner.DeckZone.ToArray())
            owner.SetasideZone.Add(owner.DeckZone.Remove(card));
        foreach (string id in ids)
            Entity.FromCard(owner, Cards.FromId(id), zone: owner.DeckZone);
    }

    private static IPlayable AddToHand(Controller owner, string id) =>
        Entity.FromCard(owner, Cards.FromId(id), zone: owner.HandZone);

    private static Minion Summon(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(candidate =>
            candidate.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && candidate.Source?.Id == card.Id
            && (target == null ? candidate.Target == null : candidate.Target?.Id == target.Id));
        Check(task != null, "legal play exists for " + card.Card.Id);
        Check(game.Process(task), "legal play succeeds for " + card.Card.Id);
    }

    private static void TradeableAtOneMana(CardClass actorClass, int seat, string id, int playCost,
        bool verifyArmorNoop = false, bool verifyAoeNoop = false)
    {
        var game = NewGame(actorClass, seat);
        var actor = Actor(game, seat);
        SetDeck(actor, "CS2_182");
        var card = AddToHand(actor, id);
        actor.UsedMana = 9;
        int armor = actor.Hero.Armor;
        Minion friendly = verifyAoeNoop ? Summon(actor, "CS2_182") : null;
        Minion enemy = verifyAoeNoop ? Summon(actor.Opponent, "CS2_182") : null;

        Check(card.Card.Cost == playCost && card[GameTag.DECK_ACTION_COST] == 1, id + " Tradeable cost");
        Check(actor.RemainingMana == 1, id + " fixture has one mana");
        var options = actor.Options().ToArray();
        Check(options.Any(task => task is TradeCardTask && task.Source?.Id == card.Id),
            id + " offers Trade at one mana");
        Check(!options.Any(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Id == card.Id),
            id + " is unplayable at one mana");

        var trade = options.OfType<TradeCardTask>().Single(task => task.Source?.Id == card.Id);
        Check(game.Process(trade), id + " Trade succeeds");
        Check(card.Zone == actor.DeckZone, id + " moves back into the deck");
        Check(actor.HandZone.Count == 1 && actor.HandZone[0].Card.Id == "CS2_182",
            id + " draws the deck replacement");
        Check(actor.RemainingMana == 0, id + " Trade spends exactly one mana");
        Check(card[GameTag.IS_USING_TRADE_OPTION] == 0, id + " clears the transient Trade tag");
        if (verifyArmorNoop)
            Check(actor.Hero.Armor == armor, id + " Trade does not resolve its Armor effect");
        if (verifyAoeNoop)
            Check(friendly.Health == 5 && enemy.Health == 5, id + " Trade does not resolve its AoE effect");
        BlackTempleProof.VerifyCloneAndSnapshot(game, id + " seat " + seat + " after Trade");
    }

    private static void AdmissionAndMetadata()
    {
        Check(CollectibleIds.Length == 6 && CollectibleIds.Distinct(StringComparer.Ordinal).Count() == 6,
            "six unique collectible IDs");

        foreach (string id in RegisteredIds)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented, id + " is implemented");
            Check(EffectModules.ByDbfId.TryGetValue(card.AssetId, out string moduleId) && moduleId == id,
                id + " is registered as a Wild effect module");
            Check(card.ExcludeFromLegacyRandomPools, id + " is excluded from legacy random pools");
        }
        foreach (string id in CollectibleIds)
        {
            var card = Cards.FromId(id);
            Check(card.Collectible, id + " is collectible");
            Check(!StandardSets.CollectibleIds.Contains(id), id + " is not in project Standard");
        }

        var shopkeep = Cards.FromId("SW_055");
        Check(shopkeep.Cost == 3 && shopkeep.ATK == 3 && shopkeep.Health == 3
            && shopkeep.Rush && shopkeep[GameTag.TRADEABLE] == 1 && shopkeep[GameTag.DECK_ACTION_COST] == 1,
            "SW_055 is a 3-mana 3/3 Tradeable Rush minion");

        var guard = Cards.FromId("SW_067");
        Check(guard.Cost == 1 && guard.ATK == 1 && guard.Health == 3
            && guard.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && guard.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && guard.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET),
            "SW_067 is a 1-mana 1/3 conditional friendly-minion Battlecry");

        var freebooter = Cards.FromId("SW_093");
        var paidToLoot = Cards.FromId("SW_093e");
        Check(freebooter.Cost == 3 && freebooter.ATK == 3 && freebooter.Health == 4
            && freebooter.Class == CardClass.WARRIOR && freebooter[(GameTag)338] == 0,
            "SW_093 is a 3-mana 3/4 Warrior minion");
        Check(paidToLoot.Type == CardType.ENCHANTMENT && !paidToLoot.Collectible
            && paidToLoot[(GameTag)338] == 1 && paidToLoot.Power?.Enchant?.IsOneTurnEffect == true,
            "SW_093e is a one-turn enchantment");

        var plate = Cards.FromId("SW_094");
        Check(plate.Cost == 3 && plate.Type == CardType.SPELL && plate.Class == CardClass.WARRIOR
            && plate[GameTag.TRADEABLE] == 1 && plate[GameTag.DECK_ACTION_COST] == 1
            && !plate.RequiresTarget,
            "SW_094 is a 3-mana untargeted Tradeable Warrior spell");

        var fireSale = Cards.FromId("SW_107");
        Check(fireSale.Cost == 4 && fireSale.Type == CardType.SPELL && fireSale.Class == CardClass.MAGE
            && fireSale[GameTag.TRADEABLE] == 1 && fireSale[GameTag.DECK_ACTION_COST] == 1
            && fireSale[(GameTag)1635] == 2 && !fireSale.RequiresTarget,
            "SW_107 is a 4-mana Fire Tradeable AoE spell");

        var voidShard = Cards.FromId("SW_442");
        Check(voidShard.Cost == 4 && voidShard.Type == CardType.SPELL && voidShard.Class == CardClass.PRIEST
            && voidShard.LifeSteal && voidShard[(GameTag)1635] == 6 && voidShard.RequiresTarget,
            "SW_442 is a 4-mana Shadow Lifesteal targeted spell");
    }

    private static void VerifyFacts()
    {
        using var document = JsonDocument.Parse(File.ReadAllText("facts/violet-hold-2026-09.json"));
        var remaining = new HashSet<string>(RegisteredIds, StringComparer.Ordinal);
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
                    id + " fact text");
                Check(card.Cost == tags.GetValueOrDefault(GameTag.COST)
                    && card.ATK == tags.GetValueOrDefault(GameTag.ATK)
                    && card.Health == tags.GetValueOrDefault(GameTag.HEALTH), id + " fact cost and stats");
                Check((int)card.Type == tags[GameTag.CARDTYPE] && (int)card.Class == tags[GameTag.CLASS]
                    && card.Collectible == (tags.GetValueOrDefault(GameTag.COLLECTIBLE) != 0),
                    id + " fact type, class and collectibility");
                Check(card.Rush == (tags.GetValueOrDefault(GameTag.RUSH) != 0), id + " fact Rush");
                Check(card.LifeSteal == (tags.GetValueOrDefault(GameTag.LIFESTEAL) != 0), id + " fact Lifesteal");
                Check(card[GameTag.TRADEABLE] == tags.GetValueOrDefault(GameTag.TRADEABLE), id + " fact Tradeable");
                Check(card[GameTag.DECK_ACTION_COST] == tags.GetValueOrDefault(GameTag.DECK_ACTION_COST),
                    id + " fact Trade cost");
                Check(card[(GameTag)1635] == tags.GetValueOrDefault((GameTag)1635), id + " fact spell school");
                Check(card[(GameTag)338] == tags.GetValueOrDefault((GameTag)338), id + " fact one-turn tag");
            }
        }
        Check(remaining.Count == 0, "all seven definitions are present in facts");
    }

    private static void ImpatientShopkeep(int seat)
    {
        var game = NewGame(CardClass.MAGE, seat);
        var actor = Actor(game, seat);
        var enemy = Summon(Opponent(game, seat), "CS2_182");
        var card = AddToHand(actor, "SW_055");
        Play(game, card);

        Check(card.Zone == actor.BoardZone && card.Card.Rush, "SW_055 enters play with Rush");
        var attacks = actor.Options()
            .Where(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Source?.Id == card.Id)
            .ToArray();
        Check(attacks.Any(task => task.Target?.Id == enemy.Id), "Rush can attack a minion immediately");
        Check(attacks.All(task => task.Target?.Id != Opponent(game, seat).Hero.Id),
            "Rush cannot attack the enemy hero immediately");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "SW_055 seat " + seat);
        TradeableAtOneMana(CardClass.MAGE, seat, "SW_055", 3);
    }

    private static void StockadesGuard(int seat)
    {
        var game = NewGame(CardClass.MAGE, seat);
        var actor = Actor(game, seat);
        var friendly = Summon(actor, "CS2_231");
        var enemy = Summon(Opponent(game, seat), "CS2_182");
        var card = AddToHand(actor, "SW_067");

        var choices = actor.Options()
            .Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Id == card.Id)
            .ToArray();
        Check(choices.Length > 0 && choices.All(task => task.Target?.Id == friendly.Id),
            "SW_067 must target the only friendly minion");
        Check(choices.All(task => task.Target?.Id != enemy.Id), "SW_067 cannot target an enemy minion");
        Play(game, card, friendly);
        Check(friendly.HasTaunt && !card.Card.Taunt, "SW_067 grants Taunt to the chosen friendly minion");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "SW_067 seat " + seat);

        var noTarget = NewGame(CardClass.MAGE, seat, 29 + seat);
        var noTargetActor = Actor(noTarget, seat);
        Summon(Opponent(noTarget, seat), "CS2_182");
        var optional = AddToHand(noTargetActor, "SW_067");
        var optionalChoices = noTargetActor.Options()
            .Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Id == optional.Id)
            .ToArray();
        Check(optionalChoices.Length > 0 && optionalChoices.All(task => task.Target == null),
            "SW_067 is playable without a target when no friendly minion exists");
        Play(noTarget, optional);
        Check(optional.Zone == noTargetActor.BoardZone && !optional.Card.Taunt,
            "SW_067 still resolves without granting Taunt");
        BlackTempleProof.VerifyCloneAndSnapshot(noTarget, "SW_067 no target seat " + seat);
    }

    private static void StormwindFreebooter(int seat)
    {
        var bare = NewGame(CardClass.WARRIOR, seat);
        var bareActor = Actor(bare, seat);
        Play(bare, AddToHand(bareActor, "SW_093"));
        Check(bareActor.Hero.AttackDamage == 2, "SW_093 gives the hero +2 Attack");
        Check(bare.Process(EndTurnTask.Any(bareActor)), "SW_093 end turn accepted");
        Check(bareActor.Hero[GameTag.ATK] == 0 && bare.OneTurnEffectEnchantments.Count == 0,
            "SW_093 expires when its owner first ends the turn");
        Check(bare.Process(EndTurnTask.Any(Opponent(bare, seat))), "SW_093 opponent turn ends accepted");
        Check(bareActor.Hero.AttackDamage == 0, "SW_093 Attack expires after the turn");
        BlackTempleProof.VerifyCloneAndSnapshot(bare, "SW_093 no weapon seat " + seat);

        var weapon = NewGame(CardClass.WARRIOR, seat, 31 + seat);
        var weaponActor = Actor(weapon, seat);
        Play(weapon, AddToHand(weaponActor, "CS2_106"));
        Check(weaponActor.Hero.Weapon?.Card.Id == "CS2_106" && weaponActor.Hero.AttackDamage == 3,
            "SW_093 fixture equips a 3-Attack weapon");
        Play(weapon, AddToHand(weaponActor, "SW_093"));
        Check(weaponActor.Hero.AttackDamage == 5, "SW_093 adds +2 to weapon Attack");
        BlackTempleProof.VerifyCloneAndSnapshot(weapon, "SW_093 weapon seat " + seat);
        Check(weapon.Process(EndTurnTask.Any(weaponActor)), "SW_093 weapon turn ends");
        Check(weaponActor.Hero[GameTag.ATK] == 0
            && weaponActor.Hero.Weapon?.Card.Id == "CS2_106"
            && weaponActor.Hero.Weapon.AttackDamage == 3
            && !(weaponActor.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "SW_093e") ?? false)
            && weapon.OneTurnEffectEnchantments.Count == 0,
            "SW_093 returns the equipped hero from 5 to 3 Attack on its owner's first end turn");
        Check(weapon.Process(EndTurnTask.Any(Opponent(weapon, seat))), "SW_093 weapon opponent turn ends");
        Check(weaponActor.Hero.AttackDamage == 3 && weaponActor.Hero.Weapon?.Card.Id == "CS2_106",
            "SW_093 expires without removing the weapon; attack=" + weaponActor.Hero.AttackDamage
            + ", weapon=" + weaponActor.Hero.Weapon?.Card.Id);
        BlackTempleProof.VerifyCloneAndSnapshot(weapon, "SW_093 weapon expired seat " + seat);
    }

    private static void HeavyPlate(int seat)
    {
        var game = NewGame(CardClass.WARRIOR, seat);
        var actor = Actor(game, seat);
        int armor = actor.Hero.Armor;
        Play(game, AddToHand(actor, "SW_094"));
        Check(actor.Hero.Armor == armor + 8, "SW_094 gains 8 Armor");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "SW_094 seat " + seat);
        TradeableAtOneMana(CardClass.WARRIOR, seat, "SW_094", 3, verifyArmorNoop: true);
    }

    private static void FireSale(int seat)
    {
        var game = NewGame(CardClass.MAGE, seat);
        var actor = Actor(game, seat);
        var opponent = Opponent(game, seat);
        var friendly = Summon(actor, "CS2_182");
        var enemy = Summon(opponent, "CS2_182");
        int ourHero = actor.Hero.Damage;
        int enemyHero = opponent.Hero.Damage;
        Play(game, AddToHand(actor, "SW_107"));

        Check(friendly.Zone == actor.BoardZone && friendly.Health == 2
            && enemy.Zone == opponent.BoardZone && enemy.Health == 2,
            "SW_107 deals exactly 3 damage to every minion");
        Check(actor.Hero.Damage == ourHero && opponent.Hero.Damage == enemyHero,
            "SW_107 does not damage either hero");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "SW_107 base seat " + seat);

        var spellPowerGame = NewGame(CardClass.MAGE, seat, 37 + seat);
        var spellPowerActor = Actor(spellPowerGame, seat);
        var spellPowerOpponent = Opponent(spellPowerGame, seat);
        var source = Summon(spellPowerActor, "CS2_142");
        var friendlyYeti = Summon(spellPowerActor, "CS2_182");
        var enemyYeti = Summon(spellPowerOpponent, "CS2_182");
        Play(spellPowerGame, AddToHand(spellPowerActor, "SW_107"));

        Check(source.IsDead && friendlyYeti.Health == 1 && enemyYeti.Health == 1,
            "SW_107 uses the caster's current Spell Damage for every minion");
        BlackTempleProof.VerifyCloneAndSnapshot(spellPowerGame, "SW_107 spell damage seat " + seat);

        var empty = NewGame(CardClass.MAGE, seat, 41 + seat);
        Play(empty, AddToHand(Actor(empty, seat), "SW_107"));
        Check(empty.Player1.BoardZone.Count == 0 && empty.Player2.BoardZone.Count == 0,
            "SW_107 resolves on an empty board");
        BlackTempleProof.VerifyCloneAndSnapshot(empty, "SW_107 empty board seat " + seat);
        TradeableAtOneMana(CardClass.MAGE, seat, "SW_107", 4, verifyAoeNoop: true);
    }

    private static void VoidShard(int seat)
    {
        var game = NewGame(CardClass.PRIEST, seat);
        var actor = Actor(game, seat);
        var opponent = Opponent(game, seat);
        var target = Summon(opponent, "CS2_182");
        var shard = AddToHand(actor, "SW_442");
        actor.Hero.Damage = 5;

        var choices = actor.Options()
            .Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Id == shard.Id)
            .ToArray();
        Check(choices.Length > 0 && choices.All(task => task.Target != null),
            "SW_442 always requires a target");
        Check(choices.Any(task => task.Target?.Id == opponent.Hero.Id)
            && choices.Any(task => task.Target?.Id == actor.Hero.Id)
            && choices.Any(task => task.Target?.Id == target.Id),
            "SW_442 can target heroes and minions on either side");

        Play(game, shard, target);
        Check(target.Zone == opponent.BoardZone && target.Health == 1,
            "SW_442 deals exactly 4 damage");
        Check(actor.Hero.Damage == 1, "SW_442 Lifesteal heals for the damage dealt");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "SW_442 base seat " + seat);

        var spellPowerGame = NewGame(CardClass.PRIEST, seat, 47 + seat);
        var spellPowerActor = Actor(spellPowerGame, seat);
        var spellPowerOpponent = Opponent(spellPowerGame, seat);
        Summon(spellPowerActor, "CS2_142");
        var spellTarget = Summon(spellPowerOpponent, "CS2_182");
        spellPowerActor.Hero.Damage = 5;
        Play(spellPowerGame, AddToHand(spellPowerActor, "SW_442"), spellTarget);

        Check(spellTarget.IsDead, "SW_442 includes current Spell Damage");
        Check(spellPowerActor.Hero.Damage == 0, "SW_442 Lifesteal uses the increased damage");
        BlackTempleProof.VerifyCloneAndSnapshot(spellPowerGame, "SW_442 spell damage seat " + seat);
    }
}
