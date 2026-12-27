using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-badlands-excavate-class-waves", ProofKind.PoweredUp)]
    private static void BadlandsExcavateClassWavesGlows()
    {
        void Age(Fixture f,bool fresh)
        {
            if(fresh)return;
            f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));
        }
        void Mine(Fixture f,IPlayable card,bool met)
        {
            if(met){ExcavateRules.Dig(f.Player,card);ExcavateRules.Dig(f.Player,card);}
        }
        void Singleton(Fixture f,bool met){if(met)f.Player[Controller.SingletonOverride]=1;}
        Scenario("DEEP_010",(f,card,met)=>{
            if(met)f.Process(PlayCardTask.Spell(f.Player,f.Draw("GAME_005")));
            f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));
        },(f,card)=>PlayCardTask.Spell(f.Player,card),(f,card)=>f.Player.UsedMana==card.Card.Cost-2);
        Scenario("DEEP_020",(f,card,met)=>Singleton(f,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Player.AppliedEnchantments?.Any(e=>e.Card.Id=="DEEP_020e")==true);
        Scenario("WW_0700",(f,card,met)=>{Singleton(f,met);f.Summon("CS2_182",f.Game.Player2);},
            (f,card)=>PlayCardTask.Any(f.Player,card),
            (f,card)=>f.Game.Player2.BoardZone.Count==0);
        Scenario("WW_374",(f,card,met)=>{
            Check(f.Game.EnableCorpses,"native fixture enables Corpses");
            if(met)CorpseRules.Gain(f.Player,1);
        },(f,card)=>PlayCardTask.Spell(f.Player,card),(f,card)=>f.Player[GameTag.CORPSES_SPENT_THIS_GAME]==1);
        Scenario("WW_413",(f,card,met)=>{Mine(f,card,met);f.Summon("CS2_182",f.Game.Player2);},
            (f,card)=>ExcavateRules.Twice(f.Player)?PlayCardTask.MinionTarget(f.Player,(Minion)card,f.Game.Player2.BoardZone.First()):PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Game.Player2.BoardZone.Count==0);
        Scenario("WW_815",(f,card,met)=>{Singleton(f,met);f.Summon("CS2_231",f.Game.Player2);},
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Game.Player2.BoardZone.Count==0&&f.Game.Player2.Hero.Damage==3);
        foreach(bool met in new[]{false,true})
        {
            var f=new Fixture();var card=f.Draw("WW_819");
            if(met)f.Draw("WW_816t");
            f.Mana(8);f.Flush();f.Expected(card,met?1:0,"Whelp holding another Dragon");
            f.Process(PlayCardTask.Minion(f.Player,card));f.Expected(card,0,"Whelp after play");
            Check(f.Player.BaseMana==(met?9:8),"Whelp empty mana gain matches condition");
        }
        OutcomeCases.Add("WW_819");
        Scenario("WW_820",(f,card,met)=>{if(met)f.Draw("WW_816t");f.Summon("CS2_182",f.Game.Player2);},
            (f,card)=>f.Player.DragonInHand&&f.Player.HandZone.Any(x=>x!=card&&x.Card.IsRace(Race.DRAGON))
                ?PlayCardTask.MinionTarget(f.Player,(Minion)card,f.Game.Player2.BoardZone.First()):PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Game.Player2.BoardZone.Count==0);
        Scenario("WW_824",(f,card,met)=>Singleton(f,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Player.BoardZone.Any(x=>x.Card.Id=="WW_824t"));
        Scenario("WW_826",(f,card,met)=>{if(met)f.Draw("WW_816t");},
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Player.UsedMana==0);
        bool randomized=false;
        Scenario("WW_349",(f,card,met)=>{
            Mine(f,card,met);f.Summon("CS2_182",f.Game.Player2);
            randomized=false;f.Game.RandomHappenedEvent+=(_,value)=>randomized|=value;
        },(f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>!randomized&&card.Zone==f.Player.BoardZone);
        Scenario("WW_356",(f,card,met)=>{Mine(f,card,met);f.Draw("CS2_182");},
            (f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Player.HandZone.Any(x=>x.Card.Id=="CS2_182"&&x.Cost==0));
        Scenario("WW_432",(f,card,met)=>Mine(f,card,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Player.SecretZone.Count==2);
        Scenario("WW_437",(f,card,met)=>Mine(f,card,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Player.BoardZone.Count(x=>x.Card.Id=="WW_437t")==6);
        Scenario("DEEP_007",(f,card,met)=>{Mine(f,card,met);f.Summon("CS2_182",f.Game.Player2);},
            (f,card)=>PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Game.Player2.BoardZone.Any(x=>x.Card.Id=="LOEA10_3"));
        Scenario("WW_348",(f,card,met)=>{Age(f,met);f.Summon("CS2_182",f.Game.Player2);},
            (f,card)=>PlayCardTask.Spell(f.Player,card),(f,card)=>{
                bool hadChoice=f.Player.Choice!=null;
                while(f.Player.Choice!=null)f.Process(ChooseTask.Pick(f.Player,f.Player.Choice.Choices.First()));
                return hadChoice;
            });
        Scenario("WW_358",(f,card,met)=>Age(f,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>{
                var selected=f.Player.Choice.Choices.Select(id=>f.Game.IdEntityDic[id]).First(x=>x.Card.Cost>0);
                int expected=selected.Card.Cost;
                f.Process(ChooseTask.Pick(f.Player,selected.Id));
                return f.Player.HandZone.Any(x=>x.Id==selected.Id&&x.Cost==Math.Max(0,expected-2));
            });
        Scenario("WW_417",(f,card,met)=>Age(f,met),
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>ExcavateRules.Count(f.Player)==2);
    }
}
