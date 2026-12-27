using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsGangProof
{
    [GroupProof("badlands-gang")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Summon(p,"WW_300");End(g);
                var enemy=(Minion)Play(g,p.Opponent,"CS2_182");
                Core2026Proof.Check(enemy.Zone==p.Opponent.GraveyardZone,"Trapdoor Spider attacks played minion with Poisonous");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                p.Hero.Damage=10;
                Play(g,p,"WW_359");
                var jail=p.BoardZone.GetLocations().Single(x=>x.Card.Id=="WW_359t");
                var enemy=Summon(p.Opponent,"CS2_182");
                Core2026Proof.Check(g.Process(new ActivateLocationTask(p,jail,enemy)) && enemy.IsDormant,"Jail activates and imprisons");
            }
            {
                bool replaced=false,normal=false;
                for(int steps=0;steps<20&&(!replaced||!normal);steps++)
                {
                    var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                    var rider=(Minion)Play(g,p,"WW_419");var enemy=Summon(p.Opponent,"CS2_182");
                    for(int n=0;n<steps;n++)g.Random.Next(2);
                    Core2026Proof.Check(g.Process(MinionAttackTask.Any(p,rider,enemy)),"Rider accepted attack");
                    if(p.Hero.AttackDamage==3){replaced=true;Core2026Proof.Check(enemy.Damage==0 && rider.NumAttacksThisTurn==1,"Rider cancels combat and spends attack");}
                    else {normal=true;Core2026Proof.Check(enemy.Damage==3,"Rider ordinary attack");}
                }
                Core2026Proof.Check(replaced&&normal,"Rider both seeded branches");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                foreach(var id in new[]{"WW_418","WW_419","WW_420"})Kill(g,Summon(p,id));
                Kill(g,Summon(p,"WW_418"));Play(g,p,"WW_421");
                Core2026Proof.Check(p.BoardZone.Count(m=>m.Card.Id.StartsWith("WW_41")||m.Card.Id=="WW_420")==3
                    &&p.BoardZone.Where(m=>m.Card.Id!="WW_421").All(m=>m.HasWindfury),"Pud restores one of each fallen gang member with Windfury");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var snake=Summon(p,"WW_431");End(g);End(g);End(g);End(g);
                Core2026Proof.Check(snake[GameTag.TAG_SCRIPT_DATA_NUM_1]==4,"Gattlesnake loads two per turn");
                Kill(g,snake);Core2026Proof.Check(p.Opponent.Hero.Damage==4,"Gattlesnake fires saved bullet count");
            }
        }
        System.Console.WriteLine("PASS Badlands ogre, jail and triggered neutral cards");
    }
}
