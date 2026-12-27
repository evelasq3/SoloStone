using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansConductivityProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS Conductivity: "+label);}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,c.BoardZone.Count,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    private static bool Answer(Game g)
    {
        var d=g.GetPendingDecisions().Single();
        return g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{d.Options.First().OptionId}),out _);
    }
    private static IPlayable Play(Controller c,string id,IPlayable target=null){c.BaseMana=10;c.UsedMana=0;var card=Generic.DrawCard(c,Cards.FromId(id));Check(c.Game.Process(PlayCardTask.Any(c,card,target)),"play "+id);return card;}
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;
            var left=Summon(c.Opponent,"CS2_182");var center=Summon(c.Opponent,"CS2_182");var right=Summon(c.Opponent,"CS2_182");
            Play(c,"YOG_522");
            var bolt=Play(c,"EX1_238",center);
            Check(left.Damage==3&&center.Damage==3&&right.Damage==3,"all three target bodies");
            Check(c.OverloadOwed==1,"single overload");
            Check(g.HistoryFacts.Query.Casts().Count(f=>f.EntityId==bolt.Id&&f.Outcome==HistoryCastOutcome.Completed)==1,"single cast fact");
            Check(g.HistoryFacts.Query.Payments().Count(f=>f.EntityId==bolt.Id&&f.ActionKind==HistoryPaymentKind.Play)==1,"single payment");
            Check(c.AppliedEnchantments?.Any(e=>e.Card.Id=="YOG_522e")!=true,"consumed enchant");
            Play(c,"CS2_008",center);Check(center.Damage==4&&left.Damage==3&&right.Damage==3,"no double consumption");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;left=Summon(c.Opponent,"CS2_182");center=Summon(c.Opponent,"CS2_231");right=Summon(c.Opponent,"CS2_182");
            Play(c,"YOG_522");Play(c,"CS2_008",center);Check(center.IsDead&&left.Damage==1&&right.Damage==1,"original adjacent identity captured before primary lethal");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;left=Summon(c.Opponent,"CS2_182");center=Summon(c.Opponent,"CS2_182");right=Summon(c.Opponent,"CS2_182");
            Play(c,"YOG_522");Play(c,"CS2_023");Play(c,"CS2_008",center);Check(left.Damage==0&&center.Damage==1&&right.Damage==0,"non-targeted next spell consumes");
            Play(c,"YOG_522");Check(g.Process(EndTurnTask.Any(c))&&g.Process(EndTurnTask.Any(c.Opponent)),"turn boundary");
            Play(c,"CS2_008",center);Check(left.Damage==0&&center.Damage==2&&right.Damage==0,"expiry");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;left=Summon(c.Opponent,"CS2_182");center=Summon(c.Opponent,"CS2_182");right=Summon(c.Opponent,"CS2_182");
            Play(c,"YOG_522");var orb=Play(c,"CORE_BAR_541",center);
            Check(c.Choice!=null&&center.Damage==2&&left.Damage==0&&right.Damage==0,"primary Discover pending");
            foreach(var copy in new[]{g.CloneExact(history),Game.LoadSnapshot(g.SaveSnapshot())})
            {
                var owner=copy.Player1;
                Check(Answer(copy)&&owner.Choice!=null,"left Discover pending");
                Check(((Minion)copy.IdEntityDic[left.Id]).Damage==2,"left target body");
                foreach(var resumed in new[]{copy.CloneExact(history),Game.LoadSnapshot(copy.SaveSnapshot())})
                {
                    var r=resumed.Player1;
                    Check(Answer(resumed)&&r.Choice!=null,"right Discover pending after resume");
                    Check(Answer(resumed)&&r.Choice==null,"three choices settle");
                    Check(new[]{left.Id,center.Id,right.Id}.All(id=>((Minion)resumed.IdEntityDic[id]).Damage==2),"all targets hit once across snapshot");
                    Check(resumed.HistoryFacts.Query.Casts().Count(f=>f.EntityId==orb.Id&&f.Outcome==HistoryCastOutcome.Completed)==1,"one suspended cast fact");
                }
            }

        }
        Console.WriteLine("PASS TITANS Conductivity: one cast and Overload, captured neighbors, consumption and expiry");
    }
}
