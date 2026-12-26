using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class BarrensBattlecriesProof
{
    private static readonly string[] CardIds =
    {
        "BAR_060", "BAR_061", "BAR_062", "BAR_745", "WC_024"
    };

    internal static void Run()
    {
        Metadata();
        SummonRushHog();
        BuffWeapon();
        MurlocCondition();
        DamageOwnHero();
        WeaponCondition();
        BrannRepeatBattlecries();
        Console.WriteLine("PASS Barrens Battlecries (5 cards, engine-only)");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "BarrensBattlecries: " + message);

    private static Game NewGame(CardClass heroClass, int seed)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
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
            Player2HeroClass = heroClass,
            Player1Deck = deck,
            Player2Deck = deck.ToList()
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
        }
        return game;
    }

    private static IPlayable AddToHand(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) =>
        (Minion)Entity.FromCard(player, Cards.FromId(cardId), zone: player.BoardZone);

    private static void Play(Game game, IPlayable card)
    {
        var task = card.Controller.Options().FirstOrDefault(candidate =>
            candidate.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && candidate.Source?.Id == card.Id
            && candidate.Target == null);
        Check(task != null && game.Process(task), "legal untargeted play of " + card.Card.Id);
    }

    private static void Case(string id, CardClass heroClass, Action<Game, Controller, string> scenario)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var game = NewGame(heroClass, seed);
                Controller player = game.Player1;
                if (seat == 1)
                {
                    Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "turn reaches seat 2 for " + id);
                    player = game.Player2;
                    foreach (var opening in player.HandZone.ToArray())
                    {
                        player.HandZone.Remove(opening);
                        player.SetasideZone.Add(opening);
                    }
                    player.BaseMana = 10;
                    player.UsedMana = 0;
                }
                scenario(game, player, id);
                Check(Canonical.State(game) == Canonical.State(game.CloneExact(history: true)), "exact clone after " + id);
                Check(Canonical.State(game) == Canonical.State(Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)),
                    "snapshot after " + id);
            }
        }
    }

    private static void Metadata()
    {
        Check(CardIds.Length == 5 && CardIds.Distinct(StringComparer.Ordinal).Count() == 5,
            "batch has five unique IDs");

        foreach (string id in CardIds)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools,
                id + " is a collectible implemented card excluded from legacy random pools");
            Check(!SabberStoneCore.CardSets.Client.StandardSets.CollectibleIds.Contains(id),
                id + " remains outside the Standard corpus");
        }

        var hog = Cards.FromId("BAR_060t");
        Check(hog != null && !hog.Collectible && hog.Implemented && hog[GameTag.RUSH] > 0
            && hog.ATK == 2 && hog.Health == 1, "BAR_060t is the implemented 2/1 Rush Hog token");

        foreach (string id in new[] { "BAR_061e", "BAR_062e", "WC_024e" })
        {
            var enchantment = Cards.FromId(id);
            Check(enchantment != null && !enchantment.Collectible && enchantment.Implemented
                && enchantment.Power?.Enchant != null, id + " is an implemented enchantment");
        }

        var summoner = Cards.FromId("BAR_060");
        Check(summoner.Cost == 3 && summoner.ATK == 3 && summoner.Health == 2
            && summoner.Class == CardClass.NEUTRAL && summoner.Rarity == Rarity.COMMON
            && summoner.Text.Contains("2/1 Hog") && summoner.Text.Contains("Rush"),
            "BAR_060 is a 3-Cost 3/2 Neutral Common that summons a 2/1 Rush Hog");
        var weaponBuffer = Cards.FromId("BAR_061");
        var shamanCard = Cards.FromId("BAR_062");
        var selfDamage = Cards.FromId("BAR_745");
        var warriorCard = Cards.FromId("WC_024");
        Check(weaponBuffer.Cost == 3 && weaponBuffer.ATK == 4 && weaponBuffer.Health == 3
            && weaponBuffer.Class == CardClass.NEUTRAL && weaponBuffer.Rarity == Rarity.COMMON
            && weaponBuffer.Text.Contains("Give your weapon +1 Attack"),
            "BAR_061 is a 3-Cost 4/3 Neutral minion");
        Check(shamanCard.Cost == 2 && shamanCard.ATK == 3 && shamanCard.Health == 2
            && shamanCard.Class == CardClass.NEUTRAL && shamanCard.IsRace(Race.MURLOC),
            "BAR_062 is a 2-Cost 3/2 Neutral Murloc");
        Check(selfDamage.Cost == 2 && selfDamage.ATK == 2 && selfDamage.Health == 4
            && selfDamage.Class == CardClass.NEUTRAL && selfDamage.Rarity == Rarity.RARE
            && selfDamage.Text.Contains("Deal 3 damage to your hero"),
            "BAR_745 is a 2-Cost 2/4 Neutral Rare that deals 3 damage to its controller's hero");
        Check(warriorCard.Cost == 2 && warriorCard.ATK == 2 && warriorCard.Health == 3
            && warriorCard.Class == CardClass.WARRIOR && warriorCard.Rarity == Rarity.COMMON
            && warriorCard.Text.Contains("If you have a weapon equipped"),
            "WC_024 is a 2-Cost 2/3 Warrior Common");
    }

    private static void SummonRushHog()
    {
        Case("BAR_060", CardClass.MAGE, (game, player, id) =>
        {
            Play(game, AddToHand(player, id));
            Check(player.BoardZone.Any(minion => minion.Card.Id == id), "BAR_060 reaches the board");
            var hog = player.BoardZone.SingleOrDefault(minion => minion.Card.Id == "BAR_060t");
            Check(hog != null && hog.AttackDamage == 2 && hog.Health == 1 && hog.IsRush,
                "BAR_060 summons one 2/1 Rush Hog");
        });

        Case("BAR_060-one-slot", CardClass.MAGE, (game, player, id) =>
        {
            for (int i = 0; i < 5; i++) Summon(player, "CS2_182");
            Play(game, AddToHand(player, "BAR_060"));
            Check(player.BoardZone.Count == 7 && player.BoardZone.Count(minion => minion.Card.Id == "BAR_060t") == 1,
                "BAR_060 uses the final slot for its Hog when the source already entered play");
        });

        Case("BAR_060-no-slot", CardClass.MAGE, (game, player, id) =>
        {
            for (int i = 0; i < 6; i++) Summon(player, "CS2_182");
            Play(game, AddToHand(player, "BAR_060"));
            Check(player.BoardZone.Count == 7 && player.BoardZone.Count(minion => minion.Card.Id == "BAR_060t") == 0,
                "BAR_060 does not exceed the seven-minion board limit");
        });
    }

    private static void BuffWeapon()
    {
        Case("BAR_061", CardClass.WARRIOR, (game, player, id) =>
        {
            Play(game, AddToHand(player, id));
            Check(player.Hero.Weapon == null && player.BoardZone.Any(minion => minion.Card.Id == id),
                "BAR_061 is safe without an equipped weapon");
        });

        Case("BAR_061-weapon", CardClass.WARRIOR, (game, player, id) =>
        {
            Check(new WeaponTask("CS2_106").Process(game, player, player.Hero, null) == TaskState.COMPLETE,
                "test weapon equipped");
            var weapon = player.Hero.Weapon;
            int attack = weapon.AttackDamage;
            int durability = weapon.Durability;
            Play(game, AddToHand(player, "BAR_061"));
            Check(player.Hero.Weapon == weapon && weapon.AttackDamage == attack + 1
                && weapon.Durability == durability, "BAR_061 gives only the equipped weapon +1 Attack");
        });

        Case("BAR_061-enemy-weapon", CardClass.WARRIOR, (game, player, id) =>
        {
            Check(new WeaponTask("CS2_106", opponent: true).Process(game, player, player.Opponent.Hero, null) == TaskState.COMPLETE,
                "opponent test weapon equipped");
            var enemyWeapon = player.Opponent.Hero.Weapon;
            int enemyAttack = enemyWeapon.AttackDamage;
            Play(game, AddToHand(player, "BAR_061"));
            Check(player.Hero.Weapon == null && player.Opponent.Hero.Weapon == enemyWeapon
                && enemyWeapon.AttackDamage == enemyAttack,
                "BAR_061 does nothing when only the opponent has a weapon");
        });
    }

    private static void MurlocCondition()
    {
        Case("BAR_062-self", CardClass.MAGE, (game, player, id) =>
        {
            var card = AddToHand(player, "BAR_062");
            Play(game, card);
            var source = player.BoardZone.Single(minion => minion.Card.Id == "BAR_062");
            Check(source.AttackDamage == 3 && source.Health == 2,
                "BAR_062 does not count its own source toward its Battlecry condition");
        });

        Case("BAR_062-other-murloc", CardClass.MAGE, (game, player, id) =>
        {
            var ally = Summon(player, "CS2_168");
            Check(ally.IsRace(Race.MURLOC), "test fixture is a Murloc");
            Play(game, AddToHand(player, "BAR_062"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "BAR_062");
            Check(source.AttackDamage == 4 && source.Health == 3 && ally.AttackDamage == 2 && ally.Health == 1,
                "BAR_062 gains +1/+1 once and does not buff the other Murloc");
        });

        Case("BAR_062-enemy-murloc", CardClass.MAGE, (game, player, id) =>
        {
            var enemy = Summon(player.Opponent, "CS2_168");
            Check(enemy.IsRace(Race.MURLOC), "test fixture is an enemy Murloc");
            Play(game, AddToHand(player, "BAR_062"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "BAR_062");
            Check(source.AttackDamage == 3 && source.Health == 2,
                "BAR_062 ignores an enemy Murloc when checking its controller's board");
        });
    }

    private static void DamageOwnHero()
    {
        Case("BAR_745", CardClass.MAGE, (game, player, id) =>
        {
            int enemyDamage = player.Opponent.Hero.Damage;
            Play(game, AddToHand(player, id));
            Check(player.Hero.Health == 27 && player.Hero.Damage == 3 && player.Opponent.Hero.Damage == enemyDamage,
                "BAR_745 deals 3 only to its controller's hero");
        });
    }

    private static void WeaponCondition()
    {
        Case("WC_024-no-weapon", CardClass.WARRIOR, (game, player, id) =>
        {
            Play(game, AddToHand(player, "WC_024"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "WC_024");
            Check(source.AttackDamage == 2 && source.Health == 3, "WC_024 does not buff without a weapon");
        });

        Case("WC_024-weapon", CardClass.WARRIOR, (game, player, id) =>
        {
            Check(new WeaponTask("CS2_106").Process(game, player, player.Hero, null) == TaskState.COMPLETE,
                "test weapon equipped");
            Play(game, AddToHand(player, "WC_024"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "WC_024");
            Check(source.AttackDamage == 3 && source.Health == 4, "WC_024 gains +1/+1 while a weapon is equipped");
        });

        Case("WC_024-enemy-weapon", CardClass.WARRIOR, (game, player, id) =>
        {
            Check(new WeaponTask("CS2_106", opponent: true).Process(game, player, player.Opponent.Hero, null) == TaskState.COMPLETE,
                "opponent test weapon equipped");
            Play(game, AddToHand(player, "WC_024"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "WC_024");
            Check(source.AttackDamage == 2 && source.Health == 3,
                "WC_024 ignores an opponent's weapon");
        });
    }

    private static void BrannRepeatBattlecries()
    {
        Case("BAR_060-brann", CardClass.MAGE, (game, player, id) =>
        {
            Core2026Proof.Summon(player, "LOE_077");
            Play(game, AddToHand(player, "BAR_060"));
            Check(player.BoardZone.Count(minion => minion.Card.Id == "BAR_060t") == 2,
                "Brann repeats BAR_060 and summons two Hog tokens");
        });

        Case("BAR_061-brann", CardClass.WARRIOR, (game, player, id) =>
        {
            Core2026Proof.Summon(player, "LOE_077");
            Check(new WeaponTask("CS2_106").Process(game, player, player.Hero, null) == TaskState.COMPLETE,
                "test weapon equipped");
            int attack = player.Hero.Weapon.AttackDamage;
            int durability = player.Hero.Weapon.Durability;
            Play(game, AddToHand(player, "BAR_061"));
            Check(player.Hero.Weapon.AttackDamage == attack + 2 && player.Hero.Weapon.Durability == durability,
                "Brann repeats BAR_061 for +2 weapon Attack");
        });

        Case("BAR_062-brann", CardClass.MAGE, (game, player, id) =>
        {
            Core2026Proof.Summon(player, "LOE_077");
            Summon(player, "CS2_168");
            Play(game, AddToHand(player, "BAR_062"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "BAR_062");
            Check(source.AttackDamage == 5 && source.Health == 4,
                "Brann repeats BAR_062 when another friendly Murloc is present");
        });

        Case("BAR_745-brann", CardClass.MAGE, (game, player, id) =>
        {
            Core2026Proof.Summon(player, "LOE_077");
            Play(game, AddToHand(player, "BAR_745"));
            Check(player.Hero.Health == 24 && player.Hero.Damage == 6,
                "Brann repeats BAR_745 for 6 damage to its controller's hero");
        });

        Case("WC_024-brann", CardClass.WARRIOR, (game, player, id) =>
        {
            Core2026Proof.Summon(player, "LOE_077");
            Check(new WeaponTask("CS2_106").Process(game, player, player.Hero, null) == TaskState.COMPLETE,
                "test weapon equipped");
            Play(game, AddToHand(player, "WC_024"));
            var source = player.BoardZone.Single(minion => minion.Card.Id == "WC_024");
            Check(source.AttackDamage == 4 && source.Health == 5,
                "Brann repeats WC_024 for +2/+2 while a weapon is equipped");
        });
    }
}
