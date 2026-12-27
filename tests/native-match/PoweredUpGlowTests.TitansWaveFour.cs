using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-titans-wave-four", ProofKind.PoweredUp)]
    internal static void TitansWaveFour()
    {
        Scenario("TTN_457",(f,c,met)=>CorpseRules.Gain(f.Player,met?3:2),
            (f,c)=>SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(f.Player,c,CorpseRules.Available(f.Player)>=3?f.Game.Player2.Hero:null),
            (f,c)=>f.Game.Player2.Hero.Damage==3);
        Scenario("TTN_712",(f,c,met)=>{if(met)f.Player.DeckZone.AddGenerated(Cards.FromId("CS2_182"),c,shuffle:true);},
            (f,c)=>SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(f.Player,c), (f,c)=>f.Player.HandZone.Any(p=>p.Card.Id=="CS2_182"));
    }
}
