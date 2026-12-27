using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class BadlandsNeutralProof
{
    [GroupProof("badlands-neutral-cards")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"DEEP_002t3");End(g);End(g);
                int count=p.HandZone.Count;Play(g,p,"DEEP_034");
                Core2026Proof.Check(p.HandZone.Count==count+1,"Shale Spider draws after elemental last turn");
                Play(g,p,"WW_024");Core2026Proof.Check(p.BoardZone.Count(m=>m.Card.Id=="WW_024t")==2,"Prairie cows");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var ally=Summon(p,"CS2_182");Kill(g,Summon(p,"DEEP_035"));
                Core2026Proof.Check(BonusEffects.Pool.Any(k=>BonusEffects.Active(ally,k)),"Gyreworm gives Bonus Effect");
                Kill(g,ally); ally=Summon(p,"CS2_182");
                var elemental=Summon(p,"DEEP_002t3");var enemy=Summon(p.Opponent,"CS2_182");
                Kill(g,Summon(p,"WW_397"));
                Core2026Proof.Check(ally.Damage==2&&elemental.Damage==0&&enemy.Damage==2,"Dang-Blasted protects friendly Elementals");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var ally=Summon(p,"CS2_182");Play(g,p,"WW_423",ally);
                Core2026Proof.Check(ally.Zone==p.HandZone&&ally.AttackDamage==6&&ally.Health==7,"Brewmaster bounces and buffs");
                var stomper=Summon(p,"WW_435");var beast=Summon(p,"CS2_127");
                Core2026Proof.Check(beast.IsRush,"Bunny grants Rush");
                Kill(g,stomper);Core2026Proof.Check(!beast.IsRush,"Bunny aura expires");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var beast=Entity.FromCard(p,Cards.FromId("CS2_127"),zone:p.DeckZone);
                var element=Entity.FromCard(p,Cards.FromId("DEEP_002t3"),zone:p.DeckZone);
                Kill(g,Summon(p,"WW_440"));
                Core2026Proof.Check(beast.Zone==p.BoardZone&&element.Zone==p.BoardZone,"Thunderbringer recruits actual entities");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Add(p,"CS2_024");Play(g,p,"WW_901");Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="GAME_005"),"Greedy Partner coin");
                Add(p,"CS2_127");Play(g,p,"WW_433");Core2026Proof.Check(p.BoardZone.Any(x=>x.Card.Cost==3&&x.Card.Id!="WW_433"),"Linedance random 3 cost");
                Add(p,"CS2_182");Play(g,p,"WW_906",p.Opponent.Hero);Core2026Proof.Check(p.Opponent.Hero.Damage==4,"Rowdy Partner damage");
            }
        }
        System.Console.WriteLine("PASS Badlands neutral cards");
    }
}
