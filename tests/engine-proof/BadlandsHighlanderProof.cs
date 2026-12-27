using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsHighlanderProof
{
    [GroupProof("badlands-highlanders")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        foreach(bool singleton in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                if(singleton)p[Controller.SingletonOverride]=1;
                Play(g,p,"WW_010");
                Core2026Proof.Check((p.Hero.Weapon?.Card.Id=="WW_010t")==singleton,"Holli'dae starting singleton");
                if(singleton)
                {
                    Core2026Proof.Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)),"staff first attack");
                    var frog=p.BoardZone.First(m=>m.Card.Id=="WW_010hexfrog");
                    Core2026Proof.Check(frog.AttackDamage==1&&frog.Health==1&&frog.HasTaunt,"staff first frog");
                    End(g);End(g);
                    var restored=Game.LoadSnapshot(g.SaveSnapshot());
                    Core2026Proof.Check(restored.Process(HeroAttackTask.Any(restored.Player1,restored.Player2.Hero)),"staff second attack");
                    Core2026Proof.Check(restored.Player1.BoardZone.Any(m=>m.Card.Id=="WW_010hexfrog"&&m.AttackDamage==2&&m.Health==2),"staff counter survives saved match");
                }
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                if(singleton)p[Controller.SingletonOverride]=1;
                var source=Play(g,p,"DEEP_037");
                Core2026Proof.Check((p.Choice!=null)==singleton,"Maruut starting singleton decision");
                if(singleton)
                {
                    var offers=p.Choice.Choices.Select(id=>g.IdEntityDic[id].Card.Id).ToArray();
                    int selected=p.Choice.Choices.First();
                    var restored=Game.LoadSnapshot(g.SaveSnapshot());PlayerDecisionProof.Answer(restored,selected);
                    Core2026Proof.Check(restored.Player1.BoardZone.Any(m=>m.Card.Id==offers[0])
                        &&offers.Skip(1).All(id=>restored.Player1.HandZone.Any(x=>x.Card.Id==id)),"Maruut summons selected and retains rejected offers through save");
                }
            }
        }
        System.Console.WriteLine("PASS Badlands highlanders");
    }
}
