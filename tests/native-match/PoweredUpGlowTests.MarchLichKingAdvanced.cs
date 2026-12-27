using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-march-lich-king-advanced",ProofKind.PoweredUp)]
    private static void MarchLichKingAdvancedGlows()
    {
        Scenario("NX2_035",(f,card,met)=>{
            f.Summon("CS2_182",f.Game.Player2);
            if(met)for(int i=0;i<3;i++)f.Process(PlayCardTask.Spell(f.Player,f.Draw("GAME_005")));
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),(f,card)=>f.Game.Player2.BoardZone.Any(m=>m.IsFrozen));

        Scenario("NX2_003",(f,card,met)=>{
            if(met)f.Process(PlayCardTask.Spell(f.Player,f.Draw("GAME_005")));
            f.Process(EndTurnTask.Any(f.Player));
            f.Process(EndTurnTask.Any(f.Game.Player2));
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),(f,card)=>f.Player.Choice!=null);

        Scenario("NX2_023",(f,card,met)=>{
            foreach(var entry in f.Player.DeckZone.ToArray())f.Player.SetasideZone.Add(f.Player.DeckZone.Remove(entry));
            var m=SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("RLK_916"),zone:f.Player.DeckZone);
            if(!met)SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_182"),zone:f.Player.DeckZone);
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),(f,card)=>f.Player.HandZone.Any(m=>m.Card.Id=="RLK_916"));

        foreach(var id in new[]{"NX2_010","NX2_015","RLK_917"})
        {
            foreach(bool met in new[]{false,true})
            {
                var f=new Fixture();var card=f.Draw(id);
                if(id=="NX2_015")SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_237"),zone:f.Player.DeckZone);
                int threshold=card.Card[(GameTag)2498];
                f.Mana(met?threshold:threshold-1);
                f.Player.TemporaryMana=Math.Max(0,card.Cost-f.Player.RemainingMana);
                f.Flush();f.Expected(card,met?1:0,id+" before Manathirst");
                if(card is Minion minion)f.Process(PlayCardTask.Minion(f.Player,minion));
                else{
                    f.Process(PlayCardTask.Spell(f.Player,card));
                    Check(f.Player.Choice!=null,id+" native selection");
                    f.Process(ChooseTask.Pick(f.Player,f.Player.Choice.Choices[0]));
                }
                f.Expected(card,0,id+" after play");
                bool actual=id switch{
                    "NX2_010"=>((Minion)card).HasCharge,
                    "NX2_015"=>f.Player.BoardZone.Count>=2,
                    _=>f.Player.BoardZone.Any(m=>m.Card.Id=="RLK_917t")
                };
                Check(actual==met,id+" conditional effect agrees with glow");
            }
            OutcomeCases.Add(id);
        }
    }
}
