using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-class-wave-a", ProofKind.PoweredUp)]
    internal static void TitansClassWaveA()
    {
        Scenario("TTN_469",(f,c,met)=>{if(met)f.Player.Hero.GainArmor(c,2);},
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Player.HandZone.Count==2);
    }
}
