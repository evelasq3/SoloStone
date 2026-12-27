using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsCrossExpansionProof
{
    [GroupProof("badlands-cross-expansion")]
    internal static void Run()
    {
        var g=ImbueProof.Make(CardClass.DEATHKNIGHT);var p=g.Player1;
        var host=Summon(p,"HERO_11bpt");
        int attack=host.AttackDamage,health=host.BaseHealth;
        for(int i=0;i<6;i++)Summon(p,"CS2_182");
        var hand=Add(p,"DEEP_015");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p,hand,zonePosition:host.ZonePosition)),
            "Prosthetic Hand magnetizes to Undead on full board");
        Core2026Proof.Check(host.AttackDamage==attack+3&&host.BaseHealth==health+1&&host[GameTag.REBORN]==1
            &&p.BoardZone.IsFull&&hand.Zone==p.SetasideZone,"Undead host gains stats and Reborn");

        g=ImbueProof.Make(CardClass.WARRIOR);p=g.Player1;
        var handVictim=Add(p,"CS2_182");
        var boardVictim=Summon(p,"CS2_182");
        var tnt=Entity.FromCard(p,Cards.FromId("WW_372t"));
        p.DeckZone.Add(tnt);
        int before=p.DeckZone.Count;
        Generic.Draw(p,tnt);g.ProcessTasks();g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(handVictim.Zone==p.GraveyardZone&&boardVictim.Zone==p.GraveyardZone,
            "TNT destroys one committed hand and board actor");
        Core2026Proof.Check(p.DeckZone.Count==before-3&&p.HandZone.Count==1&&tnt.Zone==p.SetasideZone,
            "TNT destroys one deck actor, moves drawn spell to native setaside and draws replacement");
        Console.WriteLine("PASS Badlands cross dependencies: alternate Magnetic, TNT destruction and replacement draw");
    }
}
