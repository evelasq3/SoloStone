using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansPlagueProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS Plagues: "+label);}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t)),"play "+id);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;var enemy=c.Opponent;
            var guardian=Hold(c,"TTN_459");Play(c,"TTN_454",enemy.Hero);
            Check(enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==2&&guardian.Cost==guardian.Card.Cost-2,"down ship + guardian");
            var kvaldir=Summon(c,"TTN_450");kvaldir.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();
            Check(enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==4&&guardian.Cost==guardian.Card.Cost-4,"Kvaldir death");
            var minion=Summon(enemy,"CS2_182");Play(c,"TTN_455");Check(minion.Damage==3&&enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==3&&guardian.Cost==guardian.Card.Cost-4,"Traitor destroy one, historical discount preserved");
            Play(c,"TTN_850");Check(PlagueRules.Unending(enemy)&&enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==6,"Helya all 3");
            var held=enemy.DeckZone.First(p=>p.Card.Id=="TTN_450t3");int oldCount=enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card));
            // Keep replacement deterministic with a normal card at the draw position.
            foreach(var plague in enemy.DeckZone.Where(p=>PlagueRules.IsPlague(p.Card)&&p.Id!=held.Id).ToArray())enemy.SetasideZone.Add(enemy.DeckZone.Remove(plague));
            int damage=enemy.Hero.Damage;var taxCard=Hold(enemy,"CS2_182");var ten=Hold(enemy,"TTN_459");Check(ten.Cost>=10,"10+ cost fixture");
            Generic.Draw(enemy,held);
            Check(enemy.Hero.Damage==damage+2&&enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==1,"Helya replacement and reinsert");
            Check(taxCard.Cost==taxCard.Card.Cost+1&&ten.Cost==ten.Card.Cost,"frost cost cap");
            foreach(var plague in enemy.DeckZone.Where(p=>PlagueRules.IsPlague(p.Card)).ToArray())enemy.SetasideZone.Add(enemy.DeckZone.Remove(plague));
            Check(g.Process(EndTurnTask.Any(c)),"opponent turn");
            enemy.BaseMana=10;enemy.UsedMana=0;Check(g.Process(PlayCardTask.Any(enemy,taxCard))&&taxCard[GameTag.TAG_LAST_KNOWN_COST_IN_HAND]==taxCard.Card.Cost+1,"paid frost tax");
            Check(enemy.HandZone.All(p=>p.Cost==p.Card.Cost),"frost grant consumed");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;enemy=c.Opponent;
            enemy.Hero.Damage=0;c.Hero.Damage=8;var blood=enemy.DeckZone.AddGenerated(Cards.FromId("TTN_450t"),enemy.Hero,shuffle:true);
            Generic.Draw(enemy,blood);Check(enemy.Hero.Damage==2&&c.Hero.Damage==6,"Blood Plague heal enemy");
            var unholy=enemy.DeckZone.AddGenerated(Cards.FromId("TTN_450t2"),enemy.Hero,shuffle:true);
            Generic.Draw(enemy,unholy);Check(enemy.Hero.Damage==4&&c.BoardZone.Interactable.Any(m=>m.Card.Id=="RLK_070t"),"Unholy summon opponent");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;enemy=c.Opponent;Play(c,"TTN_736");
            Check(g.Process(HeroAttackTask.Any(c,enemy.Hero))&&enemy.DeckZone.Count(p=>PlagueRules.IsPlague(p.Card))==1,"staff attack shuffle");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;enemy=c.Opponent;
            foreach(var drawn in enemy.DeckZone.ToArray())enemy.SetasideZone.Add(enemy.DeckZone.Remove(drawn));
            Play(c,"TTN_850");
            foreach(var copy in new[]{g.CloneExact(history),Game.LoadSnapshot(g.SaveSnapshot())})
            {
                var victim=copy.Player2;Generic.Draw(victim);
                Check(victim.Hero.Damage==7&&victim.DeckZone.Count==3&&victim.DeckZone.All(p=>PlagueRules.IsPlague(p.Card)),"only unending Plagues draw once each and one fatigue, then all return");
                Check(copy.HistoryFacts.Query.Casts().Count(f=>f.ControllerId==victim.Id&&f.CasterKind==HistoryCastKind.Drawn&&f.Outcome==HistoryCastOutcome.Completed)==3,"one drawn cast per Plague");
            }

        }
        Console.WriteLine("PASS TITANS Plagues: shuffle history, all three casts, Frost tax cap, Helya replacement, Traitor, weapon");
    }
}
