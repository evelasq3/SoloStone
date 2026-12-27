using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-badlands-rogue-dh", ProofKind.PoweredUp)]
    private static void BadlandsRogueDemonHunterGlows()
    {
        Scenario("WW_401",(f,card,met)=>{
            if(met)f.Player[Controller.SingletonOverride]=1;
            foreach(var held in f.Game.Player2.HandZone.ToArray())f.Game.Player2.SetasideZone.Add(f.Game.Player2.HandZone.Remove(held));
            SabberStoneCore.Actions.Generic.DrawCard(f.Game.Player2,SabberStoneCore.Model.Cards.FromId("CS2_200"));
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),
          (f,card)=>!f.Game.Player2.HandZone.Any(x=>x.Card.Id=="CS2_200"));
        Scenario("WW_403",(f,card,met)=>{
            if(!met){f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));}
            SabberStoneCore.Actions.Generic.DrawCard(f.Game.Player2,SabberStoneCore.Model.Cards.FromId("CS2_182"));
        },(f,card)=>PlayCardTask.SpellTarget(f.Player,card,f.Game.Player2.Hero),
          (f,card)=>f.Game.Player2.HandZone.Any(x=>x.Card.Id=="CS2_182"&&x.Cost==5));
        Scenario("WW_404",(f,card,met)=>{
            if(met)f.Process(PlayCardTask.Minion(f.Player,(Minion)f.Draw("WW_407")));
        },(f,card)=>PlayCardTask.Spell(f.Player,card),(f,card)=>{
            var selected=f.Player.Choice.Choices.Select(id=>f.Game.IdEntityDic[id]).First(x=>x.Card.Cost>0);
            int expected=selected.Card.Cost;
            f.Process(ChooseTask.Pick(f.Player,selected.Id));
            return f.Player.HandZone.Any(x=>x.Id==selected.Id&&x.Cost==System.Math.Max(0,expected-1))&&expected>0;
        });
        Scenario("WW_406",(f,card,met)=>{
            if(!met){var first=f.Draw("CS2_182");f.Draw("CS2_182");f.Player.HandZone.Swap(card,first);}
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),
          (f,card)=>f.Player.BoardZone.Count(x=>x.Card.Id=="WW_406")==2);
        Scenario("WW_407",(f,card,met)=>{
            if(met)f.Process(PlayCardTask.Spell(f.Player,f.Draw("GAME_005")));
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),
          (f,card)=>f.Player.Hero.AttackDamage==3);
    }
}
