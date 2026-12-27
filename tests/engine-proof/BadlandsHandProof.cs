using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsHandProof
{
    [GroupProof("badlands-hand-follow")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            foreach(bool fresh in new[]{false,true})
            {
                var g=new Game(new GameConfig{RandomSeed=31,StartPlayer=1,SkipMulligan=true,Shuffle=false,History=history,Logging=false,
                    FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,Player1HeroClass=CardClass.MAGE,Player2HeroClass=CardClass.MAGE,
                    Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList(),Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList()});
                g.StartGame();var p=g.Player1;
                var flint=Play(g,p,"WW_379");
                var granted=p.HandZone.Single(x=>x.AppliedEnchantments?.Any(e=>e.Card.Id=="WW_379e")==true);
                Core2026Proof.Check(granted.Card[QuickdrawRules.Keyword]!=0,"Flint generates real Quickdraw");
                if(!fresh){End(g);End(g);Core2026Proof.Check(granted.AppliedEnchantments?.Any(e=>e.Card.Id=="WW_379e")!=true,"Flint grant expires");}
                Summon(p.Opponent,"CS2_182");p.BaseMana=10;p.UsedMana=0;
                var option=p.Options().FirstOrDefault(x=>x.PlayerTaskType==PlayerTaskType.PLAY_CARD&&x.Source?.Id==granted.Id);
                Core2026Proof.Check(option!=null,"generated Quickdraw card playable");
                PlayEntity(g,p,granted,option.Target as ICharacter);
                while(p.Choice!=null)PlayerDecisionProof.Answer(g,p.Choice.Choices.First());
                Core2026Proof.Check(p.HandZone.Any(x=>x.AppliedEnchantments?.Any(e=>e.Card.Id=="WW_379e")==true)==fresh,"Flint repeats only same turn");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                foreach(var card in p.HandZone.ToArray()){p.HandZone.Remove(card);p.SetasideZone.Add(card);}
                var fin=Summon(p,"WW_333");
                Core2026Proof.Check(p.HandZone.Count==3&&p.HandZone.All(x=>x.Card.IsRace(Race.MURLOC)),"Howdyfin fills empty hand on board entry");
                var first=p.HandZone.First();p.HandZone.Remove(first);p.SetasideZone.Add(first);
                Core2026Proof.Check(p.HandZone.Count==3,"Howdyfin refills after real hand exit");
                fin.Silence();
                var second=p.HandZone.First();p.HandZone.Remove(second);p.SetasideZone.Add(second);
                Core2026Proof.Check(p.HandZone.Count==2,"Howdyfin silence removes effect");
            }
        }
        System.Console.WriteLine("PASS Badlands hand reactions");
    }
}
