using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-neutral-discover", ProofKind.PoweredUp)]
    internal static void TitansNeutralDiscover()
    {
        Scenario("YOG_511",(f,c,met)=>CorpseRules.Gain(f.Player,met?3:2),
            (f,c)=>PlayCardTask.Any(f.Player,c),(f,c)=>{
                if(f.Player.Choice==null)return false;
                f.Process(ChooseTask.Pick(f.Player,f.Player.Choice.Choices.First()));
                return f.Player.HandZone.Any(m=>m.AppliedEnchantments?.Any(e=>e.Card.Id=="YOG_511e")==true);
            });
    }
}
