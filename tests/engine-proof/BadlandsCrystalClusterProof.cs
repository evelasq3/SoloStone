using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsCrystalClusterProof
{
    [GroupProof("badlands-crystal-cluster-existing")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        foreach(int mana in new[]{7,8,9,10})
        {
            var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
            var card=Add(p,"DEEP_028");
            p.BaseMana=mana;p.UsedMana=0;p.TemporaryMana=0;
            var option=p.Options().Single(x=>x.Source?.Id==card.Id&&x.PlayerTaskType==PlayerTaskType.PLAY_CARD);
            Core2026Proof.Check(g.Process(option),"Crystal Cluster accepted");
            int gained=10-mana;
            Core2026Proof.Check(p.BaseMana==10&&p.UsedMana==7+gained&&p.BoardZone.Count==3-gained
                &&p.BoardZone.All(m=>m.Card.Id=="DEEP_028t" && m.AttackDamage==3&&m.Health==7&&m.HasTaunt),
                "Already-native Crystal Cluster empty ramp plus overflow summons");
        }
        System.Console.WriteLine("PASS already-native Crystal Cluster full public set audit");
    }
}
