using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class TitansFinalSevenProof
{
    [GroupProof("titans-final-seven")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Core2026Proof.Play(g,p,"TTN_503");
                Core2026Proof.Check(p.ChooseBoth,"Disciple grants ChooseBoth");
                Core2026Proof.Play(g,p,"CS2_231");
                Core2026Proof.Check(p.ChooseBoth,"ordinary play does not consume Disciple");
                var fruit=Core2026Proof.Add(p,"YOG_529");
                p.BaseMana=10;p.UsedMana=0;
                var option=p.Options().Single(x=>x.Source?.Id==fruit.Id&&x.PlayerTaskType==PlayerTaskType.PLAY_CARD);
                Core2026Proof.Check(g.Process(option)&&p.Hero.AttackDamage==10&&p.Hero.Armor==20&&p.UsedMana==10&&!p.ChooseBoth,
                    "Forbidden Fruit combines effects from one shared spend and consumes Disciple");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var fruit=Core2026Proof.Add(p,"YOG_529");p.BaseMana=7;p.UsedMana=1;
                var options=p.Options().Where(x=>x.Source?.Id==fruit.Id&&x.PlayerTaskType==PlayerTaskType.PLAY_CARD).ToArray();
                Core2026Proof.Check(options.Length==2&&g.Process(options.Last())&&p.Hero.Armor==12&&p.UsedMana==7,"Forbidden Fruit single armor option");
                Core2026Proof.Play(g,p,"TTN_503");
                var held=Core2026Proof.Add(p,"CS2_029");
                Core2026Proof.Play(g,p,"TTN_955");
                Core2026Proof.Check(held.Cost==held.Card.Cost-1&&!p.ChooseBoth,"Lifebinder combined discount and Discover generation");
            }
            {
                var g=new Game(new GameConfig{RandomSeed=31,StartPlayer=1,SkipMulligan=true,Shuffle=false,History=history,Logging=false,
                    FormatType=FormatType.FT_WILD,Player1HeroClass=CardClass.MAGE,Player2HeroClass=CardClass.MAGE,
                    Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),29).Concat(new[]{Cards.FromId("TTN_718")}).ToList(),
                    Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList()});
                g.StartGame();var p=g.Player1;var opening=TurnQueueRules.StartingHand(p).Select(x=>x.Id).ToArray();
                Core2026Proof.Check(opening.Length>0,"Whelp captured opening hand");
                Core2026Proof.Play(g,p,"TTN_718");
                Core2026Proof.Check(p.HandZone.Any(x=>opening.Contains(x.Card.Id)&&!g.HistoryFacts.Query.StartedInDeck(x.Id,p.Id)),
                    "Whelp creates copy from original hand");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Core2026Proof.Summon(p,"TTN_732");
                var host=Core2026Proof.Summon(p,"TTN_906");
                var magnetic=(Minion)Entity.FromCard(p,Cards.FromId("TTN_077"));
                int atk=host.AttackDamage,hp=host.Health;
                MagneticTask.Attach(g,magnetic,host);
                Core2026Proof.Check(host.AttackDamage==atk+magnetic.AttackDamage+1&&host.Health==hp+magnetic.Health+1,"Invent-o-matic buffs actual host");
                var resumed=Game.LoadSnapshot(g.SaveSnapshot());
                var copied=(Minion)resumed.IdEntityDic[host.Id];var returned=resumed.IdEntityDic[magnetic.Id];
                Core2026Proof.Kill(resumed,copied);
                Core2026Proof.Check(returned.Zone==resumed.Player1.HandZone&&returned.Card.Id=="TTN_077","Repairbot returns actual magnetic Mech after snapshot");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var disguise=Core2026Proof.Add(p,"TTN_741");
                Core2026Proof.End(g);Core2026Proof.End(g);
                var shifted=p.HandZone.Single(x=>x.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_741e")==true);
                Core2026Proof.Check(shifted.Card.Id=="CS2_231","Disguised K'thir shifts into enemy deck definition");
                var resumed=Game.LoadSnapshot(g.SaveSnapshot());
                var owner=resumed.Player1;
                foreach(var x in owner.Opponent.DeckZone.ToArray()){owner.Opponent.DeckZone.Remove(x);owner.Opponent.SetasideZone.Add(x);}
                Entity.FromCard(owner.Opponent,Cards.FromId("CS2_182"),zone:owner.Opponent.DeckZone);
                Entity.FromCard(owner.Opponent,Cards.FromId("CS2_182"),zone:owner.Opponent.DeckZone);
                Core2026Proof.End(resumed);Core2026Proof.End(resumed);
                Core2026Proof.Check(owner.HandZone.Any(x=>x.Card.Id=="CS2_182"&&x.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_741e")==true),"recurring disguise survives snapshot");
            }
        }
        System.Console.WriteLine("PASS TITANS final seven native cards");
    }
}
