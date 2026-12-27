using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansCardWaveThreeProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS wave3: "+label);}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t)),"play "+id);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;
            var before=Hold(c,"YOG_411");Check(!PoweredUp.IsMet(before),"initial spell-count false");
            for(int i=0;i<5;i++)Play(c,"CS2_008",c.Opponent.Hero);
            Check(PoweredUp.IsMet(before),"five completed casts");
            var enemy=Summon(c.Opponent,"CS2_182");c.UsedMana=0;Check(g.Process(PlayCardTask.Any(c,before)),"Prison Breaker");
            Check(enemy.Damage==2&&c.Opponent.Hero.Damage==7,"two enemy damage");
            int n=c.HandZone.Count;Play(c,"YOG_518");Check(c.HandZone.Count==n+2,"Servant draws");
            Play(c,"YOG_521");Check(c.Hero.AttackDamage==4,"Shambler attack");
            c.UsedMana=5;var lasher=Hold(c,"YOG_528");Check(g.Process(PlayCardTask.Any(c,lasher))&&c.UsedMana==5+lasher.Card.Cost-4,"Lasher refresh");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var wisdom=Hold(c,"TTN_085");Check(wisdom.Cost==wisdom.Card.Cost,"initial Wisdom");
            Play(c,"CS2_029",c.Opponent.Hero);Play(c,"CS2_024",c.Opponent.Hero);
            Check(wisdom.Cost==wisdom.Card.Cost-2,"different schools");
            Play(c,"CS2_029",c.Opponent.Hero);Check(wisdom.Cost==wisdom.Card.Cost-2,"duplicate school");
            var target=Summon(c.Opponent,"CS2_182");Play(c,"TTN_478");Check(target.Damage==3,"Creation school damage");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var thunder=Hold(c,"TTN_831");Play(c,"EX1_238",c.Opponent.Hero);Check(thunder.Cost==thunder.Card.Cost-1,"Nature spell discount");
            var horror=Hold(c,"TTN_462");Play(c,"CS2_008",c.Hero);Check(horror.Cost==horror.Card.Cost-1,"damage during own turn discount");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var mind=Hold(c,"YOG_402");int draws=c.NumCardsDrawnThisTurn;Check(g.Process(PlayCardTask.Any(c,mind,c.Opponent.Hero)),"Mindbender");Check(c.Opponent.Hero.Damage==draws,"damage draw counter");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;c.NumElementalsPlayedLastTurn=1;Play(c,"YOG_519");Check(c.Opponent.Hero.Damage==7,"Remnant elemental condition split");
        }
        Console.WriteLine("PASS TITANS wave3: spell counts, distinct schools, damage history, draw history and conditional effects");
    }
}
