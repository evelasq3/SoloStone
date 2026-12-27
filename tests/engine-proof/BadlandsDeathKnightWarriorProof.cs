using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsDeathKnightWarriorProof
{
    private static Game MakeDeathKnight()
    {
        var game=new Game(new GameConfig { RandomSeed=17,StartPlayer=1,Shuffle=false,SkipMulligan=true,
            History=true,Logging=false,EnableCorpses=true,FormatType=FormatType.FT_WILD,
            Player1HeroClass=CardClass.DEATHKNIGHT,Player2HeroClass=CardClass.MAGE,
            Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList(),
            Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList() });
        game.StartGame();
        foreach(var p in new[]{game.Player1,game.Player2}){
            foreach(var card in p.HandZone.ToArray()){p.HandZone.Remove(card);p.SetasideZone.Add(card);}
            p.BaseMana=10;
        }
        return game;
    }
    [GroupProof("badlands-dk-warrior")]
    internal static void Run()
    {
        var g=MakeDeathKnight();var p=g.Player1;
        CorpseRules.Gain(p,4);
        var victim=Summon(p.Opponent,"CS2_182");
        Play(g,p,"WW_354",victim);
        Core2026Proof.Check(victim.Health==1&&CorpseRules.Available(p)==4,"Fistful deals damage but does not spend corpses");
        Play(g,p,"WW_368");
        Core2026Proof.Check(p.BoardZone.Interactable.Count(x=>x.Card.Id=="WW_368t")==4,"Crop Rotation summons four");
        End(g);
        Core2026Proof.Check(!p.BoardZone.AnyInteractable(x=>x.Card.Id=="WW_368t"),"Crop Rotation tokens die at turn end");

        g=ImbueProof.Make(CardClass.WARRIOR);p=g.Player1;
        var m=Summon(p.Opponent,"CS2_182");
        Play(g,p,"DEEP_011",m);
        Core2026Proof.Check(m.Health==3&&p.Hero.AttackDamage==3,"Burning Heart survivor grants temporary attack");
        Play(g,p,"DEEP_010");
        Core2026Proof.Check(m.IsDead,"Aftershocks deals repeated damage");
        var target=Summon(p.Opponent,"CS2_182");
        var misfire=Add(p,"WW_348");
        PlayEntity(g,p,misfire);
        Core2026Proof.Check(p.Choice!=null,"fresh Misfire offers first target");
        PlayerDecisionProof.Answer(g,target.Id);
        Core2026Proof.Check(target.Health==2&&p.Choice!=null,"first hit 3 and second selection");
        PlayerDecisionProof.Answer(g,target.Id);
        Core2026Proof.Check(target.IsDead&&p.Choice==null,"second hit kills; empty third selection resolves");
        Console.WriteLine("PASS Badlands Death Knight / Warrior: corpse damage, crop tokens, burning heart, aftershocks, fresh Misfire choice");
    }
}
