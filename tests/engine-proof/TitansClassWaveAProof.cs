using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansClassWaveAProof
{
    private static void Check(bool pass,string t){if(!pass)throw new Exception("TITANS A: "+t);}
    private static void Choose(Game g){var d=g.GetPendingDecisions().Single();Check(g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{g.CurrentPlayer.Choice.Choices[0]}),out string error),error);}
    private static IPlayable Play(Game g,string id,IPlayable target=null){var p=g.CurrentPlayer;p.UsedMana=0;p.BaseMana=10;var card=Generic.DrawCard(p,Cards.FromId(id));g.AuraUpdate();Check(g.Process(PlayCardTask.Any(p,card,target)),id+" played");return card;}
    private static void Turn(Game g){Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)),"turn1");Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)),"turn2");}
    internal static void Run(){
        foreach(bool history in new[]{false,true}){
            var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
            var sif=(Minion)Generic.DrawCard(p,Cards.FromId("TTN_071"));Play(g,"CS2_029",p.Opponent.Hero);p.UsedMana=0;Check(g.Process(PlayCardTask.Any(p,sif)),"Sif played");Check(sif.SpellPower==2,"Sif starts at 1 plus Fire: "+sif.SpellPower);
            Play(g,"EX1_238",p.Opponent.Hero);Check(sif.SpellPower==3,"Sif adds Nature");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;int hand=p.HandZone.Count;Play(g,"TTN_469");Check(p.HandZone.Count==hand,"no Armor changed");
            p.Hero.GainArmor(p.Hero,3);Play(g,"TTN_469");Check(p.HandZone.Count==hand+2,"armor gain draw");
            Turn(g);hand=p.HandZone.Count;p.Hero.TakeDamage(p.Opponent.Hero,1);Play(g,"TTN_469");Check(p.HandZone.Count==hand+2,"armor loss draw");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var student=(Minion)Play(g,"TTN_482");student.Destroy();g.DeathProcessingAndAuraUpdate();
            var copy=p.DeckZone.OfType<Minion>().Single(m=>m.Card.Id=="TTN_482");Check(copy.AttackDamage==7&&copy.BaseHealth==6,"student copied and permanently buffed");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"TTN_484");Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card.Class==CardClass.PRIEST&&g.IdEntityDic[id].Card.Rarity==Rarity.LEGENDARY),"disciple priest legendary");Choose(g);
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"TTN_925");Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card.Type==CardType.SPELL&&g.IdEntityDic[id].Cost<=3),"cheap spell");Choose(g);
            Play(g,"YOG_410");Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card.Type==CardType.MINION),"assembly minion");Choose(g);
            hand=p.HandZone.Count;Play(g,"YOG_524");Check(p.HandZone.Count==hand+1&&p.HandZone.Last().Card.HasOverload,"hopper overload");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var spell=Generic.DrawCard(p,Cards.FromId("EX1_238"));Play(g,"TTN_830");Check(spell.Cost==1,"not discounted now");Turn(g);Check(spell.Cost==0,"next turn discounted");Turn(g);Check(spell.Cost==1,"discount expired");
        }
        Console.WriteLine("PASS TITANS class wave A: Sif, Stoneskin, Student, False Disciple, Kaja, Assembly Line, Shock Hopper, Flash of Lightning");
        foreach(bool history in new[]{false,true}){
            var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
            var protocol=Generic.DrawCard(p,Cards.FromId("TTN_430"));Check(g.Process(ForgeCardTask.Any(p,protocol)),"forge Protocol");p.UsedMana=0;
            int count=p.DeckZone.Count;Check(g.Process(PlayCardTask.Any(p,protocol)),"play forged Protocol");Choose(g);Check(p.DeckZone.Count==count&&p.HandZone.Count(m=>m.Card.Id=="CS2_231")>=2,"two deck copies, no draw");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var rune=Generic.DrawCard(p,Cards.FromId("TTN_477"));Check(g.Process(ForgeCardTask.Any(p,rune)),"forge Rune");p.UsedMana=0;int hand=p.HandZone.Count;
            Check(g.Process(PlayCardTask.Any(p,rune,p.Opponent.Hero))&&p.Opponent.Hero.Damage==6&&p.HandZone.Count==hand+1,"forged Rune double damage and spells");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var champion=Generic.DrawCard(p,Cards.FromId("TTN_801"));Check(g.Process(ForgeCardTask.Any(p,champion)),"forge Champion");p.UsedMana=0;
            Check(g.Process(PlayCardTask.Any(p,champion)),"play forged Champion");Play(g,"EX1_238",p.Opponent.Hero);Check(p.BoardZone.Any(m=>m.Card.Id=="TTN_801t2"&&m.IsRush),"Champion nature rush summon");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var yeti=(Minion)Play(g,"CS2_182");Play(g,"TTN_726",yeti);Check(yeti.Damage==2,"Tar doubles same hit");Turn(g);yeti.TakeDamage(p.Opponent.Hero,1);Check(yeti.Damage==3,"Tar duration ended");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"TTN_811");p.Hero.GainArmor(p.Hero,5);Check(p.Hero.AttackDamage==5,"Odyn gains attack");Turn(g);Check(p.Hero.AttackDamage==0,"Odyn expires attack");p.Hero.GainArmor(p.Hero,2);Check(p.Hero.AttackDamage==2,"Odyn permanent grant");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"YOG_300");p.Hero.TakeHeal(p.Hero,3);Check(p.Hero.Damage==3,"Kvaldir converts");p.Hero.TakeHeal(p.Hero,2);Check(p.Hero.Damage==1,"Kvaldir one effect");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var spider=(Minion)Play(g,"TTN_923");Check(spider.HasStealth,"Spider initially stealth");Turn(g);Check(!spider.HasStealth,"Spider stealth expires");
        }
        Console.WriteLine("PASS TITANS class waves B/C: Forge, Tar Slick, Odyn, Kvaldir, stealth");
        foreach(bool history in new[]{false,true}){
            var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
            var inspiration=Generic.DrawCard(p,Cards.FromId("TTN_480"));Play(g,"CS2_029",p.Opponent.Hero);Play(g,"EX1_238",p.Opponent.Hero);p.UsedMana=0;
            Check(g.Process(PlayCardTask.Any(p,inspiration))&&p.BoardZone.Count(m=>m.Card.Id.StartsWith("TTN_480t"))==2,"Elemental Inspiration two schools");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var raden=(Minion)Generic.DrawCard(p,Cards.FromId("TTN_481"));Play(g,"CS2_182");p.UsedMana=0;Check(g.Process(PlayCardTask.Any(p,raden)),"Ra-den");raden.Destroy();g.DeathProcessingAndAuraUpdate();Check(p.BoardZone.Count(m=>m.Card.Id=="CS2_182")==2,"Ra-den generated minion resurrected");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var m=Generic.DrawCard(p,Cards.FromId("CS2_182"));Play(g,"TTN_485");Check(p.HandZone.Any(x=>x.Id==m.Id&&x.Card.Cost==7&&x.Cost==4),"Stars Align transform keeps cost");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;p.Hero.Damage=3;Play(g,"TTN_745",p.Hero);Check(p.Hero.Damage==0&&p.Choice.Choices.All(id=>g.IdEntityDic[id].Card.Cost==5),"Grace overheal exact five");Choose(g);
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"YOG_507");Choose(g);Check(p.Choice==null,"Void Scripture resolves");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var varia=(Minion)Play(g,"YOG_520");var undead=(Minion)Play(g,"YOG_300");int hand=p.HandZone.Count;undead.Destroy();g.DeathProcessingAndAuraUpdate();Check(p.Opponent.Hero.Damage==2&&p.HandZone.Count==hand+1,"Varia friendly Undead death");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"CS2_182");Generic.SummonBlock(g,(Minion)Entity.FromCard(p.Opponent,Cards.FromId("CS2_182")),-1,null);g.DeathProcessingAndAuraUpdate();var lightning=Play(g,"TTN_317");Choose(g);var nature=p.HandZone.Last();Check(nature.Card[(GameTag)1635]==4,"Nature pick");p.UsedMana=0;var naturePlay=p.Options().OfType<PlayCardTask>().First(x=>x.Source==nature);Check(g.Process(naturePlay),"paid Nature spell");Check(p.Choice!=null&&p.Choice.Choices.All(id=>g.IdEntityDic[id].Card[(GameTag)1635]==4),"Lightning exact paid spell opens second Nature choice");Choose(g);
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var magic=Generic.DrawCard(p,Cards.FromId("TTN_476"));Play(g,"CS2_029",p.Opponent.Hero);p.UsedMana=0;Check(g.Process(PlayCardTask.Any(p,magic)),"Discovery Magic");Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card[(GameTag)1635]!=2),"uncast schools offers");Choose(g);
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var mech=Entity.FromCard(p,Cards.FromId("GVG_006"),zone:p.DeckZone);Play(g,"TTN_728");Choose(g);Check(mech.Zone==p.HandZone&&mech is Minion mm&&mm.AttackDamage==Cards.FromId("GVG_006").ATK+2,"Pit Stop real draw buff");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;Play(g,"TTN_920");Play(g,"GVG_006");Check(p.HandZone.Any(x=>x.Card.Id.StartsWith("TTN_920t")),"Mimiron gadget");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var drake=(Minion)Play(g,"TTN_727");var victim=(Minion)Entity.FromCard(p.Opponent,Cards.FromId("CS2_182"));Generic.SummonBlock(g,victim,-1,null);g.DeathProcessingAndAuraUpdate();
            Check(g.Process(MinionAttackTask.Any(p,drake,victim))&&victim.Zone!=p.Opponent.BoardZone&&p.GraveyardZone.Count(x=>x.Card.Id=="TTN_727t")==2,"Thorignir two whelps attack first");
            g=HeroDivineShieldProof.NewGame(history);p=g.Player1;var first=(Minion)Play(g,"CS2_182");var second=(Minion)Play(g,"CS2_231");
            var swap=Generic.DrawCard(p,Cards.FromId("TTN_920t7"));p.UsedMana=0;Check(g.Process(PlayCardTask.Any(p,swap,first)),"Mimiron swap target");
            var d=g.GetPendingDecisions().Single();Check(g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{second.Id}),out string error),"Mimiron swap answer: "+error);
            Check(first.AttackDamage==1&&first.Health==1&&second.AttackDamage==4&&second.Health==5,"Mimiron two stats swapped");
        }
        Console.WriteLine("PASS TITANS class waves D/E: spell schools, history, transform, Overheal, choice, Undead and Mimiron");
    }
}
