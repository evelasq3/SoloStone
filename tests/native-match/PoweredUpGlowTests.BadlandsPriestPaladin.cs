using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-badlands-priest-paladin",ProofKind.PoweredUp)]
    private static void BadlandsPriestPaladinGlows()
    {
        Scenario("DEEP_024",(f,card,met)=>{
            if(!met){f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));}
            f.Summon("CS2_182",f.Game.Player2);
        },(f,card)=>QuickdrawRules.Active(card)
            ?PlayCardTask.MinionTarget(f.Player,card,f.Game.Player2.BoardZone.First())
            :PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Game.Player2.BoardZone.Count==0);
        foreach(var id in new[]{"WW_337","WW_392"})
            Scenario(id,(f,card,met)=>{if(met)f.Player[Controller.SingletonOverride]=1;},
                (f,card)=>PlayCardTask.Minion(f.Player,card),
                (f,card)=>id=="WW_337"?f.Player.HandZone.Any(c=>c.Card.Id=="WW_337t"):f.Player.BoardZone.Count>1);
        Scenario("WW_384",(f,card,met)=>{
            if(!met){f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));}
            SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_029"),zone:f.Player.DeckZone);
            SabberStoneCore.Model.Entities.Entity.FromCard(f.Game.Player2,Cards.FromId("CS2_028"),zone:f.Game.Player2.DeckZone);
        },(f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>{
            var options=f.Player.Choice.Choices.Select(id=>f.Game.IdEntityDic[id]);
            return options.Any(p=>p.Card.Id=="CS2_028");
        });
    }
}
