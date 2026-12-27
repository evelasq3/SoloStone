using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-plagues", ProofKind.PoweredUp)]
    internal static void TitansPlagues()
    {
        Scenario("TTN_455",(f,c,met)=>{
            f.Summon("CS2_182",f.Game.Player2);
            if(met)f.Game.Player2.DeckZone.AddGenerated(Cards.FromId("TTN_450t"),c,shuffle:true);
        },(f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>f.Game.Player2.BoardZone.Interactable.Single().Damage==3);
    }
}
