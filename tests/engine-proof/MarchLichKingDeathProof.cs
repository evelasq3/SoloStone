using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class MarchLichKingDeathProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);
    [GroupProof("march-lich-king-deaths")]
    internal static void Run()
    {
        Registration();
        DeathWindow();
        ConditionalDamage();
        ConditionalSummons();
        PriestEffects();
        Horsemen();
        Console.WriteLine("PASS March of the Lich King death mechanics");
    }

    private static Game Fixture()
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 32, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.MAGE,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList()
        });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
            foreach (var card in p.HandZone.ToArray()) { p.HandZone.Remove(card); p.SetasideZone.Add(card); }
        return game;
    }

    private static void Registration()
    {
        foreach (string id in new[] {"RLK_123","RLK_529","RLK_552","RLK_956","RLK_815","RLK_829","RLK_832","NX2_034"})
        {
            var card = Cards.FromId(id);
            Check(card.Implemented && Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " admitted to Wild");
            Check(!Cards.IsFormatLegal(card, FormatType.FT_STANDARD), id + " does not leak into Standard");
        }
    }

    private static void DeathWindow()
    {
        var game = Fixture(); var p = game.Player1;
        Check(!UndeadDeathRules.Satisfied(p), "no death initially");
        Kill(game,Summon(p,"CS2_182"));
        Kill(game,Summon(p.Opponent,"RLK_909t"));
        Check(!UndeadDeathRules.Satisfied(p), "friendly non-Undead and opposing Undead irrelevant");
        Kill(game,Summon(p,"RLK_909t"));
        Check(UndeadDeathRules.Satisfied(p), "friendly Undead this turn qualifies");
        var snapshot = game.SaveSnapshot();
        Check(UndeadDeathRules.Satisfied(Game.LoadSnapshot(snapshot).Player1), "qualification survives snapshot");
        End(game);
        Check(!UndeadDeathRules.Satisfied(p), "previous own turn is outside the window");
        Kill(game,Summon(p,"RLK_909t"));
        End(game);
        Check(UndeadDeathRules.Satisfied(p), "friendly Undead during opponent turn qualifies");
    }

    private static void ConditionalDamage()
    {
        var game = Fixture(); var p = game.Player1;
        var flinger = Add(p,"RLK_123");
        Check(!flinger.ValidPlayTargets.Any(), "inactive Bone Flinger does not request a target");
        PlayEntity(game,p,flinger);
        Kill(game,Summon(p,"RLK_909t"));
        var hp = p.Opponent.Hero.Health;
        Play(game,p,"RLK_123",p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == hp - 2, "qualifying Flinger deals 2");

        var big = Summon(p.Opponent,"CS2_200");
        var infiltrator = Add(p,"RLK_529");
        Check(infiltrator.ValidPlayTargets.Contains(big) && !infiltrator.ValidPlayTargets.Contains(p.Opponent.Hero),
            "Noxious Infiltrator targets minions only");
        PlayEntity(game,p,infiltrator,big);
        Check(big.Zone == p.Opponent.GraveyardZone,"Poisonous battlecry destroys damaged minion");
    }

    private static void ConditionalSummons()
    {
        var game = Fixture(); var p = game.Player1;
        Play(game,p,"RLK_552");
        Check(!p.BoardZone.Any(m => m.Card.Id=="RLK_909t"), "inactive Champion summons nothing");
        Kill(game,Summon(p,"RLK_909t"));
        Play(game,p,"RLK_552");
        Check(p.BoardZone.Count(m => m.Card.Id=="RLK_909t")==2,"Champion summons two Zombies");
        Play(game,p,"RLK_956");
        Check(p.BoardZone.Count(m => m.Card.Id=="RLK_956t")==1,"Flyer summons one Skitterer");
    }

    private static void PriestEffects()
    {
        var game = Fixture(); var p = game.Player1;
        var grave = Add(p,"RLK_829");
        Check(grave.Cost==4,"unqualified Grave Digging costs 4");
        var before = p.Opponent.Hero.Health;
        Play(game,p,"RLK_815");
        Check(p.Opponent.Hero.Health==before-2,"unqualified Undeath deals 2");
        Kill(game,Summon(p,"RLK_909t"));
        Kill(game,Summon(p,"RLK_956t"));
        Check(grave.Cost==1,"qualified Grave Digging costs 1");
        before=p.Opponent.Hero.Health;
        var enemy=Summon(p.Opponent,"CS2_200");
        Play(game,p,"RLK_815");
        Check(p.Opponent.Hero.Health==before-4 && enemy.Damage==4,"qualified Undeath deals 4 to all enemies");
        Play(game,p,"RLK_832");
        Check(p.BoardZone.Any(m=>m.Card.Id=="RLK_909t") && p.BoardZone.Any(m=>m.Card.Id=="RLK_956t"),
            "Basaleph resurrects recorded friendly Undead");
        var handCount=p.HandZone.Count;
        PlayEntity(game,p,grave);
        Check(p.HandZone.Count==handCount+1,"Grave Digging draws two");
    }

    private static void Horsemen()
    {
        var game=Fixture(); var p=game.Player1;
        Kill(game,Summon(p,"NX2_034"));
        foreach(string id in new[]{"NX2_034t","NX2_034t1","NX2_034t2"})
            Check(p.DeckZone.Count(c=>c.Card.Id==id)==1,"Rivendare shuffles one "+id);
        Kill(game,Summon(p,"NX2_034t"));
        Kill(game,Summon(p,"NX2_034t"));
        Kill(game,Summon(p.Opponent,"NX2_034t2"));
        Kill(game,Summon(p,"NX2_034t1"));
        Check(game.State!=State.COMPLETE,"duplicate and opposing Horseman deaths cannot satisfy the condition");
        game=Game.LoadSnapshot(game.SaveSnapshot()); p=game.Player1;
        var last = Summon(p,"NX2_034t2");
        Play(game,p,"EX1_622",last);
        Check(game.State==State.COMPLETE && p.Opponent.Hero.IsDead,"four distinct friendly Horsemen destroy enemy hero after snapshot");
    }
}
