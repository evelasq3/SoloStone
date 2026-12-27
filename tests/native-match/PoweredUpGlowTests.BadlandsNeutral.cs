using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-badlands-neutral",ProofKind.PoweredUp)]
    private static void BadlandsNeutralGlows()
    {
        void LastElemental(Fixture f,bool met)
        {
            if (met) f.Process(PlayCardTask.Minion(f.Player,(Minion)f.Draw("DEEP_002t3")));
            f.Process(EndTurnTask.Any(f.Player));
            f.Process(EndTurnTask.Any(f.Game.Player2));
        }
        void Singleton(Fixture f,bool met)
        {
            if(met)f.Player[Controller.SingletonOverride]=1;
        }
        Scenario("WW_010",(f,c,met)=>Singleton(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.Hero.Weapon?.Card.Id=="WW_010t");
        Scenario("DEEP_037",(f,c,met)=>Singleton(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.Choice!=null);
        Scenario("WW_359",(f,c,met)=>f.Player.Hero.Damage=met?10:0,
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.BoardZone.GetLocations().Any(m=>m.Card.Id=="WW_359t"));
        Scenario("WW_428",(f,c,met)=>LastElemental(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.Choice!=null);
        Scenario("WW_326",(f,c,met)=>LastElemental(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.OverloadOwed==0);
        Scenario("DEEP_034",(f,c,met)=>LastElemental(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.HandZone.Count>1);
        Scenario("WW_024",(f,c,met)=>LastElemental(f,met),
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.BoardZone.Count(m=>m.Card.Id=="WW_024t")==2);
        Scenario("WW_901",(f,c,met)=>{if(met)f.Draw("CS2_024");},
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.HandZone.Any(x=>x.Card.Id=="GAME_005"));
        Scenario("WW_433",(f,c,met)=>{if(met)f.Draw("CS2_127");},
            (f,c)=>PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Player.BoardZone.Count==2);
        Scenario("WW_906",(f,c,met)=>{if(met)f.Draw("CS2_182");},
            (f,c)=>c.ValidPlayTargets.Contains(f.Game.Player2.Hero)
                ? PlayCardTask.MinionTarget(f.Player,(Minion)c,f.Game.Player2.Hero)
                : PlayCardTask.Minion(f.Player,(Minion)c),
            (f,c)=>f.Game.Player2.Hero.Damage==4);
    }
}
