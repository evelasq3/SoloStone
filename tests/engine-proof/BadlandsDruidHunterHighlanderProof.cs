using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;
internal static class BadlandsDruidHunterHighlanderProof
{
    private static Game Make(CardClass cls){
        var g=new Game(new GameConfig{RandomSeed=41,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,
            FormatType=FormatType.FT_WILD,Player1HeroClass=cls,Player2HeroClass=CardClass.MAGE,
            Player1Deck=new[]{"CS2_182","CS2_231","CS2_222","CS2_120","CS2_172","CS2_200","CS2_179","CS2_189","CS2_197","CS2_196"}.Select(Cards.FromId).ToList(),
            Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList()});
        g.StartGame();g.Player1.BaseMana=10;
        foreach(var card in g.Player1.HandZone.ToArray()){g.Player1.HandZone.Remove(card);g.Player1.SetasideZone.Add(card);}
        return g;
    }
    [GroupProof("badlands-druid-hunter-highlanders")]
    internal static void Run(){
        var g=Make(CardClass.HUNTER);var p=g.Player1;
        var enemy=Summon(p.Opponent,"CS2_231");int old=p.Opponent.Hero.Health;
        Play(g,p,"WW_815");
        Core2026Proof.Check(enemy.IsDead&&p.Opponent.Hero.Health==old-3,"Theldurin attacks enemy minion and hero");
        g=Make(CardClass.DRUID);p=g.Player1;
        Play(g,p,"WW_824");
        Core2026Proof.Check(p.BoardZone.Any(m=>m.Card.Id=="WW_824t"),"Rhea summons permanent Nest");
        End(g);End(g);
        Core2026Proof.Check(p.Choice!=null,"Nest offers a start-of-turn Discover");
        int picked=p.Choice.Choices.First();int cost=g.IdEntityDic[picked].Cost;
        PlayerDecisionProof.Answer(g,picked);
        Core2026Proof.Check(g.IdEntityDic[picked].Zone==p.HandZone&&g.IdEntityDic[picked].Cost==Math.Max(0,cost-4),"Nest gives chosen Dragon with discount");
        Console.WriteLine("PASS Badlands Highlanders: Theldurin attacks, Rheastrasza Nest start choice");
    }
}
