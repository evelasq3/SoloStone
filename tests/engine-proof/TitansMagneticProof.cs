using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class TitansMagneticProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS Magnetic: "+label);}
    private static Minion Summon(Controller c,string id)
    {var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    private static Minion Attach(Controller c,Minion host,string id)
    {
        c.BaseMana=10;c.UsedMana=0;
        var m=(Minion)Generic.DrawCard(c,Cards.FromId(id));int attack=host.AttackDamage,health=host.BaseHealth,count=c.BoardZone.Count;
        Check(MagneticTask.CanHost(m,host)&&c.Game.Process(PlayCardTask.Any(c,m,zonePosition:host.ZonePosition)),"attach "+id);
        Check(c.BoardZone.Count==count&&m.Zone==c.SetasideZone&&host.AttackDamage==attack+m.Card.ATK&&host.BaseHealth==health+m.Card.Health,"stats without summon "+id);
        return m;
    }
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;
            var beast=Summon(c,"CS2_120");
            while(!c.BoardZone.IsFull)Summon(c,"CS2_231");
            Attach(c,beast,"TTN_087");Check(beast.IsRush,"Beast full-board alternative and Rush");
            var invalid=(Minion)Generic.DrawCard(c,Cards.FromId("TTN_077"));Check(!MagneticTask.CanAttach(invalid),"ordinary Magnet cannot attach to Beast or unrelated races");

            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;var host=Summon(c,"GVG_082");
            Attach(c,host,"TTN_077");Check(host.Freeze,"Freeze grant");
            foreach(var branch in new[]{g.CloneExact(history),Game.LoadSnapshot(g.SaveSnapshot())})
            {var loaded=(Minion)branch.IdEntityDic[host.Id];Check(loaded.Freeze,"Freeze survives clone/save");loaded.Silence();Check(!loaded.Freeze,"Silence removes Freeze");}
            Attach(c,host,"TTN_471");Check(host[CombatRules.Cleave]!=0,"Cleave grant");
            var a=Summon(c.Opponent,"CS2_182");var b=Summon(c.Opponent,"CS2_182");var d=Summon(c.Opponent,"CS2_182");
            host.AttackDamage=1;host.IsExhausted=false;host.NumAttacksThisTurn=0;host.BoardEntryTurn=0;
            Check(g.Process(MinionAttackTask.Any(c,host,b))&&a.Damage==1&&d.Damage==1&&b.Damage==1&&b.IsFrozen,"Cleave and Freeze combat");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;host=Summon(c,"GVG_082");
            Attach(c,host,"TTN_921");Attach(c,host,"TTN_852");
            var wisp=(Minion)Generic.DrawCard(c,Cards.FromId("CS2_231"));
            // Keep deterministic single buff target.
            foreach(var card in c.HandZone.Where(x=>x!=wisp).ToArray()) c.SetasideZone.Add(c.HandZone.Remove(card));
            host.IsExhausted=false;host.BoardEntryTurn=0;
            Check(g.Process(MinionAttackTask.Any(c,host,c.Opponent.Hero)),"attached combat");
            Check(c.HandZone.Count(x=>x.Card.Id=="GAME_005")==1&&wisp.AttackDamage==2&&wisp.BaseHealth==2,"Coppertail once and Noble buff once");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;host=Summon(c,"GVG_082");
            var lab=(Minion)Generic.DrawCard(c,Cards.FromId("TTN_730"));Check(g.Process(ForgeCardTask.Any(c,lab)),"Lab Forge");c.UsedMana=0;
            Check(g.Process(PlayCardTask.Any(c,lab,zonePosition:host.ZonePosition)),"Lab magnetic");
            Check(g.Process(EndTurnTask.Any(c))&&c.BoardZone.Interactable.Count(m=>m.Card.Id=="GVG_082")==2,"Lab copies host exactly once");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;host=Summon(c,"GVG_082");var other=Summon(c,"GVG_082");int atk=other.AttackDamage;
            Attach(c,host,"TTN_734");host.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();
            Check(other.AttackDamage==atk+2&&other.HasDeathrattle,"Mecha-Leaper attachment deathrattle");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var drone=Generic.DrawCard(c,Cards.FromId("TTN_860"));Check(g.Process(PlayCardTask.Any(c,drone))&&c.HandZone.Count(x=>x.Card.Id.StartsWith("TTN_719t"))==1,"Drone Sparkbot");
        }
        Console.WriteLine("PASS TITANS Magnetic: Beast host/full board, stats/keywords, clone/save/silence, combat, attached triggers, Forge and deathrattle");
    }
}
