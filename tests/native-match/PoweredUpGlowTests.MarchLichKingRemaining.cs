using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    [GroupProof("powered-up-march-lich-king-remaining",ProofKind.PoweredUp)]
    private static void MarchLichKingRemainingGlows()
    {
        foreach(string id in new[]{"NX2_005","NX2_005t","NX2_051","RLK_209","RLK_219","RLK_221","RLK_518","RLK_601","RLK_951","RLK_955","RLK_960"})
        {
            foreach(bool met in new[]{false,true})
            {
                var f=new Fixture();var card=f.Draw(id);f.Player.Hero.Damage=10;
                int threshold=card.Card[(GameTag)2498];
                if(id=="RLK_221")threshold=5;
                if(id=="RLK_219")threshold=6;
                Check(threshold>0,id+" printed Manathirst threshold");
                f.Mana(met?threshold:threshold-1);
                f.Player.TemporaryMana=Math.Max(0,card.Cost-f.Player.RemainingMana);
                Minion target=id=="RLK_951"?f.Summon("EX1_096",f.Game.Player2):null;
                if(id=="RLK_601"){
                    foreach(var entry in f.Player.DeckZone.ToArray())f.Player.SetasideZone.Add(f.Player.DeckZone.Remove(entry));
                    SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_179"),zone:f.Player.DeckZone);
                }
                f.Flush();f.Expected(card,met?1:0,id+" before play");
                f.Process(id=="RLK_951"?PlayCardTask.MinionTarget(f.Player,card,target):
                    card is Minion?PlayCardTask.Minion(f.Player,card):PlayCardTask.Spell(f.Player,card));
                f.Expected(card,0,id+" after play");
                bool actual=id switch{
                    "NX2_005" or "NX2_005t"=>((Minion)card).AttackDamage==card.Card.ATK+4,
                    "NX2_051"=>card[GameTag.REBORN]==1,
                    "RLK_209"=>f.Player.Hero.Damage<10,
                    "RLK_219"=>f.Player.Hero.Damage==4,
                    "RLK_221"=>f.Player.BoardZone.Count==2,
                    "RLK_518"=>((Minion)card).HasDivineShield,
                    "RLK_601"=>f.Player.HandZone.OfType<Minion>().Any(m=>m.Card.Id=="CS2_179"&&m.AttackDamage==m.Card.ATK*2),
                    "RLK_951"=>target.IsSilenced,
                    "RLK_955"=>((Minion)card).AttackDamage==card.Card.ATK+2,
                    _=>f.Player.BoardZone.Any(m=>m.Card.Id=="RLK_960t"&&m.AttackDamage==m.Card.ATK+1)
                };
                Check(actual==met,id+" conditional effect agrees with glow");
            }
            OutcomeCases.Add(id);
        }

        Scenario("NX2_004",(f,card,met)=>{
            f.Summon("CS2_182",f.Game.Player2);
            if(met){
                string other=f.Player.HeroClass==CardClass.MAGE?"CS2_231":"CS2_029";
                if(other=="CS2_231")other="CS2_106";
                var generated=f.Draw(other);
                f.Process(generated is Weapon?PlayCardTask.Any(f.Player,generated):PlayCardTask.SpellTarget(f.Player,generated,f.Game.Player2.Hero));
                // Clear prior damage so the condition's own outcome can be checked.
                f.Game.Player2.Hero.Damage=0;
            }
        },(f,card)=>PlayCardTask.SpellTarget(f.Player,card,f.Game.Player2.BoardZone.First()),(f,card)=>f.Game.Player2.BoardZone.Any(m=>m.Damage==4));

        Scenario("NX2_007",(f,card,met)=>{
            if(met)f.Process(PlayCardTask.Minion(f.Player,f.Draw("CS2_033")));
            f.Process(EndTurnTask.Any(f.Player));f.Process(EndTurnTask.Any(f.Game.Player2));
        },(f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Player.BoardZone.Count(m=>m.Card.Id=="NX2_007t")==3);

        Scenario("NX2_017",(f,card,met)=>{
            f.Summon("CS2_182",f.Game.Player2);
            if(met)Generic.DiscardBlock(f.Player,f.Draw("CS2_231"));
        },(f,card)=>PlayCardTask.Spell(f.Player,card),(f,card)=>f.Game.Player2.BoardZone.Any(m=>m.Damage==3));

        Scenario("NX2_026",(f,card,met)=>{
            SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_065"),zone:f.Player.DeckZone);
            if(met)for(int i=0;i<3;i++)f.Process(PlayCardTask.Spell(f.Player,f.Draw("GAME_005")));
        },(f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Player.BoardZone.Any(m=>m.Card.Id=="CS2_065"));

        Scenario("NX2_027",(f,card,met)=>f.Player.Hero.Armor=met?5:4,
            (f,card)=>PlayCardTask.Minion(f.Player,card),(f,card)=>f.Player.BoardZone.Count(m=>m.Card.Id==card.Card.Id)==2);

        foreach(string id in new[]{"RLK_208","RLK_211"})
            Scenario(id,(f,card,met)=>{
                if(met)foreach(var minion in f.Player.DeckZone.OfType<Minion>().ToArray())
                    f.Player.SetasideZone.Add(f.Player.DeckZone.Remove(minion));
                else SabberStoneCore.Model.Entities.Entity.FromCard(f.Player,Cards.FromId("CS2_182"),zone:f.Player.DeckZone);
            },(f,card)=>id=="RLK_208"?PlayCardTask.SpellTarget(f.Player,card,f.Game.Player2.Hero):PlayCardTask.Spell(f.Player,card),
                (f,card)=>f.Player.BoardZone.Count==4);

        Scenario("RLK_915",(f,card,met)=>{if(met)f.Draw("EX1_561");},
            (f,card)=>f.Player.HandZone.Any(c=>c.Id!=card.Id&&c.Card.IsRace(Race.DRAGON))?
                PlayCardTask.MinionTarget(f.Player,card,f.Game.Player2.Hero):PlayCardTask.Minion(f.Player,card),
            (f,card)=>f.Game.Player2.Hero.Damage==3);

        foreach(bool met in new[]{false,true})
        {
            var f=new Fixture();var card=f.Draw("RLK_834");
            if(met){var undead=f.Summon("RLK_909t",f.Player);undead.ToBeDestroyed=true;f.Game.DeathProcessingAndAuraUpdate();}
            f.Flush();f.Expected(card,met?1:0,"RLK_834 before play");
            f.Process(PlayCardTask.Minion(f.Player,card));f.Expected(card,0,"RLK_834 after play");
            var candidate=f.Player.Choice.Choices.Select(id=>f.Game.IdEntityDic[id]).FirstOrDefault(c=>c.Card.Cost>=2);
            Check(candidate!=null,"RLK_834 meaningful discount offer");
            f.Process(ChooseTask.Pick(f.Player,candidate.Id));
            Check((candidate.Cost==candidate.Card.Cost-2)==met,"RLK_834 discount matches glow");
        }
        OutcomeCases.Add("RLK_834");
    }
}
