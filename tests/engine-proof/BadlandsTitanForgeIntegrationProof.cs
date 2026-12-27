using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
internal static class BadlandsTitanForgeIntegrationProof
{
    [GroupProof("badlands-titan-forge-integration")]
    internal static void Run()
    {
        var g=ImbueProof.Make(CardClass.DRUID);var p=g.Player1;
        var guardian=Add(p,"DEEP_027");int id=guardian.Id;
        var keeper=Add(p,"CS2_182");
        Core2026Proof.Check(g.Process(ForgeCardTask.Any(p,guardian))&&guardian.Id==id&&guardian.Card.Id=="DEEP_027t"&&p.UsedMana==2,
            "Guardian uses native two-mana Forge, retains actor and upgrades print");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,guardian))&&guardian.Zone==p.BoardZone&&keeper.Zone==p.HandZone&&p.BaseMana==10,
            "Forged Guardian plays without discard or mana-crystal drawback");

        g=ImbueProof.Make(CardClass.WARRIOR);p=g.Player1;
        var native=Cards.All.Where(x=>x.Collectible&&TitanRules.IsTitan(x)).ToArray();
        Core2026Proof.Check(native.Length==12,"Hawk has the complete native Titan corpus with executable abilities");
        Play(g,p,"WW_001t24");
        var titan=p.HandZone.OfType<Minion>().Single(m=>TitanRules.IsTitan(m.Card));
        Core2026Proof.Check(titan.Cost==1&&native.Contains(titan.Card),"Hawk chooses an eligible Titan and sets cost to one");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,titan))&&titan.Zone==p.BoardZone,
            "Hawk reward plays as a native Titan");
        Core2026Proof.Check(Enumerable.Range(1,3).All(i=>TitanRules.Actor(titan,i)!=null),"Hawk reward receives all three native ability actors");
        Console.WriteLine("PASS Badlands integrated dependency proof: Guardian real Forge and Hawk native Titan body");
    }
}
