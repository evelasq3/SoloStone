using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansDruidPaladinProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS Druid+Paladin: "+label);}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null,int choose=0)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t,chooseOne:choose)),"play "+id+" / "+choose);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    private static void Turn(Game g,Controller c){Check(g.Process(EndTurnTask.Any(c))&&g.Process(EndTurnTask.Any(c.Opponent)),"turn");}
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;
            var seed=Hold(c,"TTN_930");var forest=Hold(c,"TTN_950");
            Check(seed[GameTag.TAG_SCRIPT_DATA_NUM_1]==3&&forest[GameTag.TAG_SCRIPT_DATA_NUM_1]==2,"initial blossom clocks");
            Turn(g,c);Check(seed[GameTag.TAG_SCRIPT_DATA_NUM_1]==2&&forest[GameTag.TAG_SCRIPT_DATA_NUM_1]==1,"one owner end");
            Turn(g,c);Check(g.IdEntityDic[forest.Id].Card.Id=="TTN_950t3","forest transforms");
            Turn(g,c);Check(g.IdEntityDic[seed.Id].Card.Id=="TTN_930t","lotus transforms");
            c.BaseMana=10;c.UsedMana=0;var forestBlossom=g.IdEntityDic[forest.Id];Check(g.Process(PlayCardTask.Any(c,forestBlossom))&&c.BoardZone.Interactable.Count(m=>m.Card.Id=="TTN_950t2")==2,"two Treants");
            var cult=Hold(c,"TTN_954");Check(cult.Cost==cult.Card.Cost-2,"Treant history discount");c.UsedMana=0;Check(g.Process(PlayCardTask.Any(c,cult))&&c.BoardZone.Interactable.All(m=>m.AttackDamage==4&&m.BaseHealth==4),"cultivation buffs");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            Play(c,"TTN_926",choose:1);Check(c.BoardZone.Interactable.Count(m=>m.Card.Id=="TTN_950t2")==3,"Ancient first branch");
            var target=c.BoardZone.Interactable.First(m=>m.Card.Id=="TTN_950t2");Play(c,"TTN_927",target);
            Check(g.IdEntityDic[target.Id].Card.Id=="TTN_903t4"&&((Minion)g.IdEntityDic[target.Id]).HasTaunt,"Nymph transforms Treant");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;Summon(c,"TTN_950t2");Summon(c,"TTN_950t2");Play(c,"TTN_926",choose:2);
            Check(c.BoardZone.Interactable.Count(m=>m.Card.Id=="TTN_903t4")==2,"Ancient second branch");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var chosen=(IPlayable)Entity.FromCard(c,Cards.FromId("EX1_160"),zone:c.DeckZone);var embrace=Hold(c,"TTN_951");
            Check(g.Process(ForgeCardTask.Any(c,embrace)),"Embrace Forge");Check(g.Process(PlayCardTask.Any(c,embrace))&&chosen.Zone==c.HandZone&&chosen[GameTag.CHOOSE_BOTH]==1,"draw and local both choice");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            int hand=c.HandZone.Count;Play(c,"TTN_940",choose:2);Check(c.HandZone.Count==2*hand,"Freya duplicates hand"); // fixture has three originals
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;Summon(c,"CS2_182");Play(c,"TTN_940",choose:1);Check(c.BoardZone.Interactable.Count(m=>m.Card.Id=="CS2_182")==2,"Freya copies board");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;var mech=Hold(c,"GVG_082");var aura=Play(c,"TTN_854");
            Check(mech.Cost==mech.Card.Cost-1&&AuraSpellRules.Remaining((Spell)aura)==2,"Inventor active");
            Turn(g,c);Check(mech.Cost==mech.Card.Cost-1&&AuraSpellRules.Remaining((Spell)aura)==1,"Inventor first tick");
            Turn(g,c);Check(mech.Cost==mech.Card.Cost,"Inventor expiry");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;var minion=Summon(c,"CS2_182");minion.IsExhausted=false;minion.BoardEntryTurn=0;Play(c,"TTN_908");
            Check(g.Process(MinionAttackTask.Any(c,minion,c.Opponent.Hero))&&minion.AttackDamage==6&&minion.BaseHealth==6&&c.Opponent.Hero.Damage==6,"Crusader buff before combat");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;var sigil=Play(c,"YOG_401");int held=c.HandZone.Count;Turn(g,c);Check(c.HandZone.Count==held+4&&sigil.Zone==c.GraveyardZone,"Sigil three additional plus normal draw");
        }
        Console.WriteLine("PASS TITANS Druid+Paladin: blossom clocks, choose-one cards, native Aura spells and Sigil");
    }
}
