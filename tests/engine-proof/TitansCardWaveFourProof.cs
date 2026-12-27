using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansCardWaveFourProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS wave4: "+label);}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t)),"play "+id);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=HeroDivineShieldProof.NewGame(history);var c=g.Player1;
            Play(c,"TTN_083");var giants=c.DeckZone.Where(p=>p.Card.Id=="TTN_083t").ToArray();Check(giants.Length==4,"Hodir shuffle four");
            int initialHand=c.HandZone.Count;Generic.Draw(c,giants[0]);Check(c.BoardZone.Interactable.Any(p=>p.Card.Id=="TTN_083t")&&c.HandZone.Count==initialHand+1,"Frost Tyrant summoned and replacement draw");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var auto=Summon(c,"TTN_401");var auto2=Summon(c,"TTN_401");Check(auto.AttackDamage==2&&auto2.AttackDamage==2&&auto.Health==3,"automaton growing aura");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var first=Summon(c,"TTN_900t");var second=Summon(c,"TTN_900t");Check(first.AttackDamage==2&&second.AttackDamage==4&&second.BaseHealth==4,"Earthen historical stats");
            var k=Summon(c,"TTN_900");k.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_900t"&&m.AttackDamage==6),"Earthen deathrattle");
            Summon(c,"TTN_856");Check(g.Process(EndTurnTask.Any(c))&&c.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_900t"&&m.AttackDamage==8),"Earthen end turn");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var m=Summon(c,"CS2_182");Play(c,"TTN_486",m);Check(m.AttackDamage==7&&m.BaseHealth==8,"Monstrous buff");
            Check(g.Process(EndTurnTask.Any(c))&&m.AttackDamage==7,"buff survives opposing turn");
            Check(g.Process(EndTurnTask.Any(c.Opponent))&&m.AttackDamage==4&&m.BaseHealth==5,"buff expires next owner start");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var seeker=Hold(c,"TTN_712");Check(!PoweredUp.IsMet(seeker),"Seeker initial deck");c.DeckZone.AddGenerated(Cards.FromId("CS2_182"),seeker,shuffle:true);Check(PoweredUp.IsMet(seeker),"Seeker shuffled card condition");Check(g.Process(PlayCardTask.Any(c,seeker))&&c.HandZone.Any(p=>p.Card.Id=="CS2_182"),"Seeker draws non-original");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;
            var worg=Summon(c,"TTN_733");worg.Damage=2;var enemy=Summon(c.Opponent,"CS2_231");worg.IsExhausted=false;worg.BoardEntryTurn=0;
            Check(g.Process(MinionAttackTask.Any(c,worg,enemy))&&worg.Damage==0,"Worg heal after kill");
            g=HeroDivineShieldProof.NewGame(history);c=g.Player1;var splitter=Summon(c,"TTN_859");Check(g.Process(EndTurnTask.Any(c)),"turn");Play(c.Opponent,"CS2_008",c.Hero);splitter.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.HandZone.Any(p=>p.Card.Id=="CS2_008"),"Fate Splitter copies last card");
            g=new Game(new GameConfig{RandomSeed=31,StartPlayer=1,SkipMulligan=true,Shuffle=false,History=history,Logging=false,FormatType=FormatType.FT_WILD,EnableCorpses=true,Player1HeroClass=CardClass.DEATHKNIGHT,Player2HeroClass=CardClass.MAGE,Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList(),Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList()});g.StartGame();c=g.Player1;c.BaseMana=10;
            var plain=Hold(c,"TTN_457");Check(!PoweredUp.IsMet(plain),"Eulogizer no corpses");CorpseRules.Gain(c,3);Check(PoweredUp.IsMet(plain),"Eulogizer corpse condition");Check(g.Process(PlayCardTask.Any(c,plain,c.Opponent.Hero))&&CorpseRules.Available(c)==0&&c.Opponent.Hero.Damage==3,"Eulogizer spend");
            c.UsedMana=0;var forged=Hold(c,"TTN_457");Check(g.Process(ForgeCardTask.Any(c,forged))&&forged.Card.Id=="TTN_457t","Eulogizer Forge");Check(g.Process(PlayCardTask.Any(c,forged,c.Opponent.Hero))&&CorpseRules.Available(c)==3&&c.Opponent.Hero.Damage==6,"Eulogizer gain");
        }
        Console.WriteLine("PASS TITANS wave4: summoned-when-drawn, historical summons, temporary enchant, generated deck cards, attack heal, copied history and corpse Forge");
    }
}
