using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-march-lich-king-classes",ProofKind.PoweredUp)]
    private static void MarchLichKingClassGlows()
    {
        Scenario("RLK_116",(f,card,met)=>{
            var undead=f.Summon("RLK_909t",met?f.Player:f.Game.Player2);
            undead.ToBeDestroyed=true; f.Game.DeathProcessingAndAuraUpdate();
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),(f,card)=>f.Player.Choice!=null);

        Scenario("RLK_506",(f,card,met)=> {
            if(met)CorpseRules.Gain(f.Player,2);
        },(f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),(f,card)=>f.Player.BoardZone.Any(m=>m.Card.Id=="RLK_061t"));

        Scenario("RLK_814",(f,card,met)=>{if(met)f.Draw("RLK_815");},
            (f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),
            (f,card)=>((Minion)card).AttackDamage==card.Card.ATK+1);
        Scenario("RLK_916",(f,card,met)=>{if(met)f.Draw("EX1_561");},
            (f,card)=>PlayCardTask.Minion(f.Player,(Minion)card),
            (f,card)=>((Minion)card).AttackDamage==card.Card.ATK+1);

        foreach(string id in new[]{"RLK_804","RLK_843","RLK_923","NX2_021"})
        {
            foreach(bool met in new[]{false,true})
            {
                var f=new Fixture();var card=f.Draw(id);
                int threshold=card.Card[(GameTag)2498];
                Check(threshold>0,id+" printed Manathirst threshold");
                f.Mana(met?threshold:threshold-1);
                f.Player.TemporaryMana=Math.Max(0,card.Cost-f.Player.RemainingMana);
                f.Player.Hero.Damage=8;
                var target=id=="RLK_804"?f.Summon("CS2_182",f.Game.Player2):null;
                int draws=f.Player.NumCardsDrawnThisTurn;
                f.Flush(); f.Expected(card,met?1:0,id+" before Manathirst");
                f.Process(id switch {
                    "RLK_804"=>PlayCardTask.SpellTarget(f.Player,card,target),
                    "RLK_843"=>PlayCardTask.SpellTarget(f.Player,card,f.Game.Player2.Hero),
                    "RLK_923"=>PlayCardTask.Spell(f.Player,card),
                    _=>PlayCardTask.Minion(f.Player,(Minion)card)
                });
                f.Expected(card,0,id+" after play");
                bool actual=id switch {
                    "RLK_804"=>f.Player.NumCardsDrawnThisTurn==draws+2,
                    "RLK_843"=>f.Game.Player2.Hero.Damage==3,
                    "RLK_923"=>f.Player.Hero[GameTag.LIFESTEAL]==1,
                    _=>f.Player.Hero.Damage==3
                };
                Check(actual==met,id+" condition agrees with outcome");
            }
            OutcomeCases.Add(id);
        }
    }
}
