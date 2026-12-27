using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-wave-three", ProofKind.PoweredUp)]
    internal static void TitansWaveThree()
    {
        void Spells(Fixture fixture, bool ready)
        {
            for (int i=0; i<(ready?5:4); i++)
            {
                fixture.Mana(10);
                fixture.Process(PlayCardTask.Any(fixture.Player,fixture.Draw("CS2_008"),fixture.Game.Player2.Hero));
            }
        }
        Scenario("YOG_411",(f,c,met)=>{Spells(f,met); f.Summon("CS2_182",f.Game.Player2);},
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Game.Player2.BoardZone.Interactable.Single().Damage==2);
        Scenario("YOG_518",(f,c,met)=>Spells(f,met),
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Player.HandZone.Count==2);
        Scenario("YOG_521",(f,c,met)=>Spells(f,met),
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Player.Hero.AttackDamage==4);
        Scenario("YOG_528",(f,c,met)=>Spells(f,met),
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Player.UsedMana==0);
        Scenario("YOG_519",(f,c,met)=>{f.Player.NumElementalsPlayedLastTurn=met?1:0;},
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Game.Player2.Hero.Damage==7);
    }
}
