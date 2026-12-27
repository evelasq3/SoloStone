using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NativeTitansProof
{
    private static void Check(bool ok, string text) { if (!ok) throw new Exception("Titan: "+text); }
    private static Game New(bool history,bool tad=false) {
        var g = new Game(new GameConfig { RandomSeed=31, StartPlayer=1, SkipMulligan=true, Shuffle=false,
            History=history,Logging=false,FormatType=FormatType.FT_WILD,Player1HeroClass=CardClass.MAGE,Player2HeroClass=CardClass.MAGE,
            Player1HeroCard=tad?Cards.FromId("LOOTA_BOSS_22h"):null,Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList(),
            Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList()});
        g.StartGame();g.Player1.BaseMana=10;return g;
    }
    private static Minion Summon(Game g,Controller owner,string id) {
        var m=(Minion)Entity.FromCard(owner,Cards.FromId(id));
        Generic.SummonBlock(g,m,-1,null);g.DeathProcessingAndAuraUpdate();return m;
    }
    private static void Turn(Game g) { var p=g.CurrentPlayer;Check(g.Process(EndTurnTask.Any(p)),"first turn");Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)),"second turn"); }
    private static void Use(Game g,Minion body,int n,IPlayable target=null) {
        var decision=g.GetPendingDecisions().Single();
        var option=decision.Options.Single(x=>x.TaskType==PlayerTaskType.ACTIVATE_TITAN&&x.EntityId==body.Id&&x.BranchIndex==n&&x.TargetId==(target?.Id??0));
        Check(g.TryAnswer(new DecisionAnswer(decision.Id,decision.ControllerId,new[]{option.OptionId}),out string error),"activation "+n+": "+error);
    }
    private static void Choose(Game g,int entityId) {
        var d=g.GetPendingDecisions().Single();
        Check(g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{entityId}),out string error),"choose: "+error);
    }
    private static void AnswerFirst(Game g) {
        Check(g.CurrentPlayer.Choice!=null,"choice exists");Choose(g,g.CurrentPlayer.Choice.Choices[0]);
    }
    internal static void Run() {
        foreach(bool history in new[]{false,true}) {
            var g=New(history);var p=g.Player1;
            var e=(Minion)Generic.DrawCard(p,Cards.FromId("TTN_903"));
            Check(TitanRules.IsTitan(e.Card),"Eonar registered");
            Check(g.Process(PlayCardTask.Any(p,e)),"play Eonar");
            Check(p.Options().OfType<ActivateTitanTask>().Count()==3,"three options on summon turn");
            Check(TitanRules.BlocksAttack(e),"normal attacks disabled");
            if(history) {
                Check(TitanRules.Actor(e,1)!=null&&TitanRules.Actor(e,2)!=null&&TitanRules.Actor(e,3)!=null,"three distinct actors");
                var options=PowerOptionsBuilder.AllOptions(g,p.Options());
                var packet=options.PowerOptionList.Single(x=>x.MainOption?.EntityId==e.Id);
                Check(packet.SubOptions.Select(x=>x.EntityId).SequenceEqual(Enumerable.Range(1,3).Select(n=>TitanRules.Actor(e,n).Id))
                    &&packet.SubOptions.All(x=>x.Targets.Count==0),"native packet three ordered ability actors");
            }
            Use(g,e,3);
            Check(TitanRules.UsedAbilities(e)==1 && p.RemainingMana==10 && p.BoardZone.Any(m=>m.Card.Id=="TTN_903t4"),"Flourish");
            Check(!p.Options().OfType<ActivateTitanTask>().Any(),"only one action per turn");
            foreach(var resumed in new[]{g.CloneExact(history),Game.LoadSnapshot(g.SaveSnapshot())}) {
                var body=(Minion)resumed.IdEntityDic[e.Id];var owner=resumed.Player1;
                Check(TitanRules.UsedAbilities(body)==1&&TitanRules.Actor(body,3)!=null,"state persisted");
                Turn(resumed);owner.Hero.Damage=12;Use(resumed,body,2);Check(owner.Hero.Damage==0,"heal");
                Turn(resumed);Use(resumed,body,1);Check(owner.HandZone.IsFull&&!TitanRules.BlocksAttack(body),"draw and all pips spent");
                Turn(resumed);Check(owner.Options().Any(x=>x is MinionAttackTask&&x.Source==body),"normal attacks after third ability");
            }
            g=New(history,true);p=g.Player1;var blocked=Summon(g,p,"TTN_903");int dc=p.DeckZone.Count,hc=p.HandZone.Count;
            Check(TitanRules.Use(p,blocked,1,null)&&p.DeckZone.Count==dc&&p.HandZone.Count==hc
                &&p.BoardZone.Any(m=>m.Card.Id=="TTN_903t4"),"Eonar blocked draw terminates");
            g=New(history);p=g.Player1;e=Summon(g,p,"TTN_903");Use(g,e,3);
            var copy=(Minion)Generic.Copy(p,e,e,Zone.PLAY,preserveBoardMinionState:true);
            Check(TitanRules.UsedAbilities(copy)==1&&TitanRules.Actor(copy,1).Id!=TitanRules.Actor(e,1).Id,"Titan copied pips with independent actors");
            e.Silence();Check(!TitanRules.BlocksAttack(e)&&TitanRules.Actor(e,1)==null,"silence retires actor and removes attack restriction");
            g=New(history);p=g.Player1;var polyTarget=Summon(g,p,"TTN_903");
            var polyActorIds=Enumerable.Range(1,3).Select(n=>TitanRules.Actor(polyTarget,n).Id).ToArray();
            Use(g,polyTarget,3);
            Check(PowerHistoryBuilder.FullEntity(polyTarget,reset:true).Entity.Tags.Keys.All(t=>!TitanRules.IsInternalTag(t)),
                "reset FULL snapshot filters internal Titan tags");
            var poly=Generic.DrawCard(p,Cards.FromId("CS2_022"));
            Check(g.Process(PlayCardTask.Any(p,poly,polyTarget)),"Polymorph partially spent Titan");
            Check(polyActorIds.All(id=>g.IdEntityDic[id].Zone!=p.SetasideZone&&g.IdEntityDic[id][GameTag.PARENT_CARD]==0
                &&g.IdEntityDic[id][GameTag.ZONE]==(int)Zone.REMOVEDFROMGAME)&&Enumerable.Range(1,3).All(n=>TitanRules.Actor(polyTarget,n)==null),
                "Polymorph retires all Titan ability actors");
            g=New(history);p=g.Player1;var robot=Summon(g,p,"TTN_721");var ally=Summon(g,p,"CS2_231");int hand=p.HandZone.Count;
            int attack=robot.AttackDamage,health=robot.BaseHealth,allyAttack=ally.AttackDamage,allyHealth=ally.BaseHealth;
            Use(g,robot,2);Check(robot.AttackDamage==attack+1&&robot.BaseHealth==health+2&&ally.AttackDamage==allyAttack+1&&ally.BaseHealth==allyHealth+2&&p.HandZone.Count==hand+2,"Prime repeat draw stats");
            g=New(history);p=g.Player1;var khaz=Summon(g,p,"TTN_415");var foe=Summon(g,p.Opponent,"CS2_231");Use(g,khaz,2);
            Check(khaz.AttackDamage==9&&p.Hero.AttackDamage==5&&foe.Zone!=p.Opponent.BoardZone&&khaz.Damage==0,"Khaz forced immune attack");
            g=New(history);p=g.Player1;var ag=(Minion)Generic.DrawCard(p,Cards.FromId("TTN_092"));
            Check(g.Process(PlayCardTask.Any(p,ag))&&p.Hero.Weapon?.Card.Id=="TTN_092t","Aggramar weapon");
            Use(g,ag,1);hand=p.HandZone.Count;
            Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero))&&p.HandZone.Count==hand+1,"weapon draw on attack");
        }
        Console.WriteLine("PASS native TITANS first wave: play, activation, pips, snapshot/clone and four Titan effects");
        foreach(bool history in new[]{false,true}) {
            var g=New(history);var p=g.Player1;var o=p.Opponent;
            var algalon=Generic.DrawCard(p,Cards.FromId("TTN_717"));
            Check(g.Process(PlayCardTask.Any(p,algalon)), "Algalon battlecry");
            var top=o.DeckZone.TopCard;int topId=top.Id,count=o.DeckZone.Count;
            var power=p.Hero.HeroPower;Check(power.Card.Id=="TTN_717t","hero power replacement");
            Check(g.Process(HeroPowerTask.Any(p)),"Vision activation");
            var ids=p.Choice.Choices.ToArray();
            Check(ids.Select(id=>g.IdEntityDic[id].Card.Id).SequenceEqual(new[]{"TTN_717t2","TTN_717t3"}),"ordered Keep/Bottom");
            var display=g.IdEntityDic[g.IdEntityDic[ids[0]][GameTag.TAG_SCRIPT_DATA_NUM_1]];
            Check(display.Card.Id==top.Card.Id&&display.Id!=topId&&display[Generic.PrivateDecisionOfferTag]==p.PlayerId
                && power[GameTag.TAG_SCRIPT_DATA_NUM_1]==0,"private display only");
            if(history) {
                var full=g.PowerHistory.Last.OfType<PowerHistoryFullEntity>().Single(x=>x.Entity.Id==display.Id);
                Check(full.Entity.Tags[Generic.PrivateDecisionOfferTag]==p.PlayerId,"private first FULL");
            }
#if ENGINE_SOURCE
            var fair=HistoryFairOriginProof.FairGame(FairBotState.Create(g,o.PlayerId,31,DeckStyle.Control));
            Check((!fair.IdEntityDic.TryGetValue(display.Id,out var visibleDisplay)||visibleDisplay is Unknown)
                &&fair.Player2.DeckZone.All(card=>card is Unknown),"opponent fair view masks private peek and real deck top");
#endif
            var branches=new[]{g.CloneExact(history),Game.LoadSnapshot(g.SaveSnapshot())};
            for(int i=0;i<2;i++) {
                var b=branches[i];var owner=b.Player1;var d=b.GetPendingDecisions().Single();
                Check(b.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{owner.Choice.Choices[i]}),out string error),"Vision answer "+error);
                var deck=owner.Opponent.DeckZone;
                Check(deck.Count==count && (i==0?deck.TopCard.Id==topId:deck.First().Id==topId && deck.TopCard.Id!=topId),"keep or bottom exact real entity");
                Check(owner.Choice==null&&!b.Resolution.HasSuspendedEffect,"choice resolved");
            }
        }
        Console.WriteLine("PASS Algalon: private first FULL, ordered choices, exact top entity preserved/moved, snapshot/clone");
        foreach(bool history in new[]{false,true}) {
            var g=New(history);var p=g.Player1;var o=p.Opponent;
            var n=Summon(g,p,"TTN_075");var enemyCard=Generic.DrawCard(o,Cards.FromId("CS2_029"));
            Use(g,n,2);Check(enemyCard.Cost==5,"Norgannon next-turn tax +1");
            Turn(g);Check(enemyCard.Cost==4,"tax removed after opponent turn");
            Use(g,n,1,o.Hero);Check(o.Hero.Damage==10,"scaled Norgannon damage twice");
            Turn(g);Use(g,n,3);Check(p.SecretZone.Count==4,"scaled four distinct Mage secrets");
            g=New(history);p=g.Player1;o=p.Opponent;
            var golg=Summon(g,p,"TTN_800");
            var spell=Generic.DrawCard(p,Cards.FromId("CS2_029"));
            var spell2=Generic.DrawCard(p,Cards.FromId("CS2_029"));g.AuraUpdate();
            Check(spell.Cost==1&&spell2.Cost==1,"Golganneth first spell discount: "+spell.Cost+"/"+spell2.Cost);
            Check(g.Process(PlayCardTask.Any(p,spell,o.Hero))&&spell2.Cost==4,"discount expires on cast");
            p.Hero.Damage=9;golg.Damage=5;var enemy=Summon(g,o,"CS2_231");
            Use(g,golg,1);Check(p.Hero.Damage==3&&golg.Damage==0&&enemy.Zone!=o.BoardZone&&o.Hero.Damage==9,"roaring oceans");
            Turn(g);Check(spell2.Cost==1,"next turn discount resets");
            var ally=Summon(g,p,"CS2_231");Use(g,golg,2,ally);Check(ally.Zone!=p.BoardZone,"20 damage another friendly minion");
            Turn(g);for(int i=0;i<3;i++)Entity.FromCard(p,Cards.FromId("EX1_238"),zone:p.DeckZone);
            Use(g,golg,3);Check(p.HandZone.Count(x=>x.Card.Id=="EX1_238")==3,"three overload cards drawn");
            g=New(history);p=g.Player1;o=p.Opponent;
            var am=Summon(g,p,"TTN_858");ally=Summon(g,p,"CS2_182");enemy=Summon(g,o,"CS2_182");
            ally.TakeDamage(o.Hero,6);am.TakeDamage(o.Hero,5);Check(ally.Damage==2&&am.Damage==2,"Amitus cap all friendly minions");
            Use(g,am,1);Check(p.HandZone.OfType<Minion>().Count(m=>m.AttackDamage==2&&m.BaseHealth==2&&m.Cost==2)==2,"Amitus draw set stats");
            Turn(g);int attack=ally.AttackDamage,health=ally.BaseHealth;Use(g,am,2);Check(ally.AttackDamage==attack+2&&ally.BaseHealth==health+2,"Amitus ally buff");
            Turn(g);Use(g,am,3);Check(enemy.AttackDamage==2&&enemy.BaseHealth==2,"Amitus pacify");
        }
        Console.WriteLine("PASS native TITANS wave2: Norgannon scaling/tax/secrets, Golganneth discount/heal/damage/overload draw, Amitus cap/draw/buff/pacify");
        foreach(bool history in new[]{false,true}) {
            var g=New(history);var p=g.Player1;var o=p.Opponent;
            var aman=Summon(g,p,"TTN_429");var enemy=Summon(g,o,"CS2_182");var enemy2=Summon(g,o,"CS2_231");
            var dormant=Summon(g,o,"CS2_231");DormantRules.Make(dormant,2,"BT_737e",o.Hero);
            var untouchable=Summon(g,o,"UNG_065t");
            var stealthed=Summon(g,o,"CS2_231");stealthed.HasStealth=true;
            g.DeathProcessingAndAuraUpdate();
            var banishIds=p.Options().OfType<ActivateTitanTask>().Where(x=>x.Source==aman&&x.ChooseOne==2&&x.ActionTarget!=null).Select(x=>x.ActionTarget.Id).ToHashSet();
            Check(banishIds.SetEquals(new[]{enemy.Id,enemy2.Id}),"Aman pick 1 rejects dormant, untouchable and stealth minions");
            Use(g,aman,1,enemy);Check(p.BoardZone.Any(m=>m.Id!=aman.Id&&m.Card.Id==enemy.Card.Id&&m.AttackDamage==6),"Aman copy +2/+2");
            Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card.Rarity==Rarity.LEGENDARY),"legendary discover");
            AnswerFirst(g);Turn(g);Use(g,aman,2,enemy);
            Check(p.Choice.Choices.Contains(enemy2.Id)&&!p.Choice.Choices.Contains(enemy.Id)
                &&!p.Choice.Choices.Contains(dormant.Id)&&!p.Choice.Choices.Contains(untouchable.Id)&&!p.Choice.Choices.Contains(stealthed.Id),
                "Aman distinct second minion excludes dormant, untouchable and stealth minions");
            g=Game.LoadSnapshot(g.SaveSnapshot());p=g.Player1;o=p.Opponent;aman=(Minion)g.IdEntityDic[aman.Id];
            Choose(g,enemy2.Id);Check(o.BoardZone.Count==3,"Aman banishes only the two chosen minions");AnswerFirst(g);Turn(g);Use(g,aman,3);
            Check(p.BoardZone.Any(m=>m.Card.Cost==6&&m.HasTaunt&&m.HasLifeSteal),"Aman vision");AnswerFirst(g);
            g=New(history);p=g.Player1;o=p.Opponent;
            var primus=Summon(g,p,"TTN_737");enemy=Summon(g,o,"CS2_182");int hp=primus.BaseHealth;
            Use(g,primus,1,enemy);Check(enemy.Zone!=o.BoardZone&&primus.BaseHealth==hp+5,"Primus blood");
            Check(p.Choice.Choices.All(id=>g.IdEntityDic[id].Card[(GameTag)2196]>0),"blood rune discover");AnswerFirst(g);
            Turn(g);Use(g,primus,2);Check(p.BoardZone.Count(m=>m.Card.Id=="TTN_737t2")==2,"Primus unholy");AnswerFirst(g);
            Turn(g);Use(g,primus,3);AnswerFirst(g);var spell=Generic.DrawCard(p,Cards.FromId("CS2_029"));g.AuraUpdate();Check(spell.Cost==1,"Primus frost discount: "+spell.Cost);
            int damage=o.Hero.Damage;Check(g.Process(PlayCardTask.Any(p,spell,o.Hero))&&o.Hero.Damage==damage+9,"Primus frost spellpower");
            g=New(history);p=g.Player1;o=p.Opponent;
            var left=Summon(g,p,"CS2_182");var argus=Summon(g,p,"TTN_862");var right=Summon(g,p,"CS2_182");
            Check(left.IsRush&&right.HasLifeSteal&&!argus.IsRush&&!argus.HasLifeSteal,"Argus positional keywords");
            Use(g,argus,1);var chosenId=p.Choice.Choices.First();int cost=g.IdEntityDic[chosenId].Cost;Choose(g,chosenId);
            Check(g.IdEntityDic[chosenId].Zone==p.HandZone&&g.IdEntityDic[chosenId].Cost==Math.Max(0,cost-3),"Argus deathrattle discount");
            Turn(g);var hand=Generic.DrawCard(p,Cards.FromId("CS2_182"));Use(g,argus,2);Check(hand.Cost==2,"Argus hand discount");
            Turn(g);Use(g,argus,3);Check(p.BoardZone.Count(m=>m.Card.Id=="TTN_862t4")==4,"Argus four taunt elementals");
            g=New(history);p=g.Player1;o=p.Opponent;
            var sarg=(Minion)Generic.DrawCard(p,Cards.FromId("TTN_960"));Check(g.Process(PlayCardTask.Any(p,sarg)),"Sargeras play");
            var portal=p.BoardZone.Single(m=>m.Card.Id=="TTN_960t");Check(portal.Untouchable,"Sargeras untouchable portal");
            Use(g,sarg,3);Turn(g);Check(p.BoardZone.Count(m=>m.Card.Id=="TTN_960t6"&&m.BaseHealth==4&&m.HasTaunt)==2,"buffed portal imps");
            Use(g,sarg,2);Check(p.BoardZone.Count(m=>m.Card.Id=="TTN_960t5"&&m.BaseHealth==8&&m.HasTaunt)==2,"buffed infernals");
            Turn(g);enemy=Summon(g,o,"CS2_231");Use(g,sarg,1);Check(o.BoardZone.Count==0&&p.BoardZone.Count==2,"Sargeras banishment preserves portal");
            g=New(history);p=g.Player1;o=p.Opponent;var yogg=Summon(g,p,"YOG_516");
            Check(TitanRules.IsTitan(yogg.Card)&&p.Options().OfType<ActivateTitanTask>().Any(x=>x.Source==yogg&&x.ChooseOne==3),"Yogg ability eligibility");
            Use(g,yogg,3);Check(TitanRules.UsedAbilities(yogg)==1&&p.Choice==null&&!g.Resolution.HasSuspendedEffect,"Yogg Tendril Swarm automatic spells settled");
            g=New(history);p=g.Player1;o=p.Opponent;yogg=Summon(g,p,"YOG_516");enemy=Summon(g,o,"CS2_182");
            Use(g,yogg,1,enemy);Check(TitanRules.UsedAbilities(yogg)==1&&p.Choice==null,"Yogg control and automatic spells settled");
            g=New(history);p=g.Player1;o=p.Opponent;yogg=Summon(g,p,"YOG_516");Summon(g,o,"CS2_182");Summon(g,o,"CS2_182");
            Use(g,yogg,2);Check(TitanRules.UsedAbilities(yogg)==1&&p.Choice==null,"Yogg forced attacks and automatic spells settled");
        }
        Console.WriteLine("PASS native TITANS wave3/4: Aman'Thul, Primus, Argus, Sargeras and Yogg options");
    }
}
