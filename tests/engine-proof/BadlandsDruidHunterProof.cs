using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsDruidHunterProof
{
    [GroupProof("badlands-druid-hunter")]
    internal static void Run()
    {
        var g=ImbueProof.Make(CardClass.DRUID);var p=g.Player1;
        var dragon=Add(p,"WW_816t");
        int before=p.BaseMana;
        p.BaseMana=8;p.UsedMana=0;
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,Add(p,"WW_819"))),"play Whelp at eight crystals");
        Core2026Proof.Check(p.BaseMana==9,$"whelp gains crystal holding another dragon (base={p.BaseMana}, race={dragon.Card.IsRace(Race.DRAGON)}, max={p[GameTag.MAXRESOURCES]})");
        var fye=Add(p,"WW_825");
        int old=fye.Cost;
        Summon(p,"WW_816t");
        Core2026Proof.Check(fye.Cost==old-1,"Fye counts Dragon summons");
        var cactus=Add(p,"WW_818");
        PlayEntity(g,p,cactus);
        Core2026Proof.Check(p.Choice!=null,"Cactus Discover");
        PlayerDecisionProof.Answer(g,p.Choice.Choices.First());
        Core2026Proof.Check(p.BoardZone.Interactable.Any(m=>m.AttackDamage==1&&m.Health==2),"Cactus summons 1/2");
        g=ImbueProof.Make(CardClass.HUNTER);p=g.Player1;
        Play(g,p,"WW_806");
        Core2026Proof.Check(p.BoardZone.Interactable.Count(m=>m.Card.Id=="WW_806t")==2,"Sneaky Snakes sidewinders");
        var victim=Summon(p,"CS2_182");
        Play(g,p,"WW_810",victim);
        Core2026Proof.Check(victim.AttackDamage==7&&victim.Health==8,"Camouflage Mount +3/+3");
        victim.Destroy();g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(p.BoardZone.Interactable.Any(m=>m.Card.Id.StartsWith("WW_810t")),"Camouflage Mount deathrattle summons chameleon");
        g=ImbueProof.Make(CardClass.DRUID);p=g.Player1;
        var guardian=Add(p,"DEEP_027");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,guardian,chooseOne:2))&&p.BaseMana==9,
            "unforged Guardian destroys mana crystal in second mode");
        var other=Add(p,"DEEP_027");
        Add(p,"CS2_182");Add(p,"CS2_182");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,other,chooseOne:1))&&p.HandZone.Count==0,
            "unforged Guardian discards two in first mode");
        Console.WriteLine("PASS Badlands Druid / Hunter: Dragon conditional, history discount, Cactus Discover, sidewinders and mount");
    }
}
