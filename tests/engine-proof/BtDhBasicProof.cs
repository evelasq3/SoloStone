using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static BlackTempleProof;

internal static class BtDhBasicProof
{
    internal static void Run()
    {
        AllImplemented();
        ChaosStrikeAndInnerDemon();
        CoordinatedStrikeAndShadowhoof();
        ChaosNovaAndSoulCleave();
        SightlessWatcher();
        SatyrOverseer();
        GlaiveboundAdept();
        AldrachiWarblades();
        Console.WriteLine("PASS Demon Hunter Basic (Legacy BT_*) proofs (10/10)");
    }

    private static void Check(bool condition, string message) => BlackTempleProof.Check(condition, message);

    private static void AllImplemented()
    {
        string[] ids = {
            "BT_035", "BT_036", "BT_142", "BT_235", "BT_323",
            "BT_352", "BT_495", "BT_512", "BT_740", "BT_921"
        };
        foreach (string id in ids)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented, id + " is implemented");
        }
    }

    private static void ChaosStrikeAndInnerDemon()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        int handBefore = game.Player1.HandZone.Count;
        Play(game, AddToHand(game.Player1, "BT_035"));
        Check(game.Player1.Hero.AttackDamage == 2, "Chaos Strike gives hero +2 Attack this turn");
        Check(game.Player1.HandZone.Count == handBefore + 1, "Chaos Strike draws a card");

        Play(game, AddToHand(game.Player1, "BT_512"));
        Check(game.Player1.Hero.AttackDamage == 10, "Inner Demon stacks +8 Attack this turn");

        Core2026Proof.End(game);
        Check(game.Player1.Hero.AttackDamage == 0, "Chaos Strike and Inner Demon expire at end of turn");
    }

    private static void CoordinatedStrikeAndShadowhoof()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        Play(game, AddToHand(game.Player1, "BT_036"));
        var initiates = game.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "BT_036t").ToList();
        Check(initiates.Count == 3 && initiates.All(m => m.AttackDamage == 1 && m.Health == 1 && m[GameTag.RUSH] > 0),
            "Coordinated Strike summons three 1/1 Illidari with Rush");

        Play(game, AddToHand(game.Player1, "BT_142"));
        Check(game.Player1.Hero.AttackDamage == 1, "Shadowhoof Slayer Battlecry gives hero +1 Attack this turn");
        Core2026Proof.End(game);
        Check(game.Player1.Hero.AttackDamage == 0, "Shadowhoof Slayer buff expires at end of turn");
    }

    private static void ChaosNovaAndSoulCleave()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        var friendly = Summon(game.Player1, "CS2_182"); // 4/5 Yeti
        var kobold = Summon(game.Player1, "CS2_142");   // +1 Spell Damage
        kobold.Health = 8;
        var enemy = Summon(game.Player2, "CS2_182");
        enemy.Health = 8;
        Play(game, AddToHand(game.Player1, "BT_235"));
        Check(friendly.Zone.Type == Zone.GRAVEYARD && kobold.Damage == 5 && enemy.Damage == 5,
            "Chaos Nova deals 4 (+Spell Damage) to all minions");

        var cleaveGame = NewGame(CardClass.DEMONHUNTER);
        cleaveGame.Player1.Hero.Damage = 10;
        var sd = Summon(cleaveGame.Player1, "CS2_142"); // +1 Spell Damage -> 3 each -> 6 heal
        var e1 = Summon(cleaveGame.Player2, "CS2_182");
        var e2 = Summon(cleaveGame.Player2, "CS2_182");
        var e3 = Summon(cleaveGame.Player2, "CS2_182");
        Play(cleaveGame, AddToHand(cleaveGame.Player1, "BT_740"));
        int hitCount = new[] { e1, e2, e3 }.Count(m => m.Damage == 3);
        int untouched = new[] { e1, e2, e3 }.Count(m => m.Damage == 0);
        Check(hitCount == 2 && untouched == 1, "Soul Cleave deals 2 (+Spell Damage) to two random enemy minions");
        Check(cleaveGame.Player1.Hero.Damage == 4, "Soul Cleave Lifesteal heals hero for total damage dealt");
    }

    private static void SightlessWatcher()
    {
        var deck = new List<Card> {
            Cards.FromId("CS2_182"), Cards.FromId("CS2_120"), Cards.FromId("CS2_189"),
            Cards.FromId("CS2_142"), Cards.FromId("CS2_172"), Cards.FromId("CS2_121"),
            Cards.FromId("CS2_122"), Cards.FromId("CS2_124"), Cards.FromId("CS2_125"),
            Cards.FromId("CS2_127")
        };
        var game = NewGame(CardClass.DEMONHUNTER, deck: deck);
        var watcher = AddToHand(game.Player1, "BT_323");
        game.Process(PlayCardTask.Any(game.Player1, watcher));
        Check(game.Player1.Choice != null && game.Player1.Choice.Choices.Count == 3,
            "Sightless Watcher offers 3 cards from deck");
        int pickId = game.Player1.Choice.Choices[0];
        string pickedCardId = game.IdEntityDic[pickId].Card.Id;
        DiscoverRealProof.Answer(game, pickId, game.Player1);
        Check(game.Player1.Choice == null, "Sightless Watcher choice resolves cleanly");
        Check(game.Player1.DeckZone.TopCard?.Card.Id == pickedCardId,
            "Sightless Watcher places the chosen card on top of the deck");
    }

    private static void SatyrOverseer()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        Summon(game.Player1, "BT_352");
        Play(game, AddToHand(game.Player1, "BT_142")); // +1 hero attack
        game.Process(HeroAttackTask.Any(game.Player1, game.Player2.Hero));
        var satyrs = game.Player1.BoardZone.Interactable.Where(m => m.Card.Id == "BT_352t").ToList();
        Check(satyrs.Count == 1 && satyrs[0].AttackDamage == 2 && satyrs[0].Health == 2,
            "Satyr Overseer summons a 2/2 Illidari Satyr after hero attacks");
    }

    private static void GlaiveboundAdept()
    {
        // Without hero attack: not powered up, no target required, deals no damage.
        var noAttack = NewGame(CardClass.DEMONHUNTER);
        var adeptCold = AddToHand(noAttack.Player1, "BT_495");
        noAttack.DeathProcessingAndAuraUpdate();
        Check(!PoweredUp.IsMet(adeptCold), "Glaivebound Adept is not powered up before hero attacks");
        Play(noAttack, adeptCold);
        Check(noAttack.Player2.Hero.Damage == 0, "Glaivebound Adept deals no damage without hero attack");

        // After hero attack: powered up, targets enemy hero, deals 4 damage.
        var attacked = NewGame(CardClass.DEMONHUNTER);
        var adeptHot = AddToHand(attacked.Player1, "BT_495");
        Play(attacked, AddToHand(attacked.Player1, "BT_142"));
        attacked.Process(HeroAttackTask.Any(attacked.Player1, attacked.Player2.Hero));
        attacked.DeathProcessingAndAuraUpdate();
        Check(PoweredUp.IsMet(adeptHot), "Glaivebound Adept powers up after hero attacks");
        int dmgBefore = attacked.Player2.Hero.Damage;
        Play(attacked, adeptHot, attacked.Player2.Hero);
        Check(attacked.Player2.Hero.Damage == dmgBefore + 4, "Glaivebound Adept deals 4 damage when hero attacked this turn");
    }

    private static void AldrachiWarblades()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        game.Player1.Hero.Damage = 6;
        Play(game, AddToHand(game.Player1, "BT_921"));
        Check(game.Player1.Hero.Weapon?.Card.Id == "BT_921", "Aldrachi Warblades equips as a weapon");
        game.Process(HeroAttackTask.Any(game.Player1, game.Player2.Hero));
        Check(game.Player2.Hero.Damage == 2 && game.Player1.Hero.Damage == 4,
            "Aldrachi Warblades deals 2 damage and heals hero for 2 via Lifesteal");
    }
}
