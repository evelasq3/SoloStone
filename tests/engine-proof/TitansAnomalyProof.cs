using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansAnomalyProof
{
    [GroupProof("titans-anomalies")]
    internal static void Run()
    {
        Core2026Proof.Check(TitansAnomalyRules.Anomalies.Count==20&&TitansAnomalyRules.RolledAnomalies.Count==19
            &&!TitansAnomalyRules.RolledAnomalies.Contains(98121),"pinned 19 plus historical 20th");
        foreach(bool history in new[]{false,true})
        foreach(int id in TitansAnomalyRules.Anomalies)
        {
            var g=Create(history,id,31);var p=g.Player1;var o=g.Player2;
            Core2026Proof.Check(g[TitansAnomalyRules.Revealed]==id&&g[TitansAnomalyRules.Active]==id,"activation "+id);
            switch(id)
            {
                case 95096: Core2026Proof.Check(p.Hero.HeroPower.Card.Id=="AT_132_MAGE"&&o.Hero.HeroPower.Card.Id=="AT_132_MAGE","Surging Inspiration");break;
                case 95098: Core2026Proof.Check(p.BaseMana==2&&o.BaseMana==1,"Uncontrollable Growth");break;
                case 95085: Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="OG_134")&&o.HandZone.Any(x=>x.Card.Id=="OG_134"),"Approaching Nightmare");break;
                case 95087:
                    int held=p.HandZone.Count;Core2026Proof.End(g);Core2026Proof.Check(p.HandZone.Count==held+1,"Driven to Excess");break;
                case 95222:
                    Core2026Proof.End(g);Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="GAME_005"),"Driven to Greed");break;
                case 95224:
                    int deck=p.DeckZone.Count;Core2026Proof.Play(g,p,"CS2_231");Core2026Proof.Check(p.DeckZone.Count==deck+1,"Twist Reality first copy");
                    Core2026Proof.Play(g,p,"CS2_231");Core2026Proof.Check(p.DeckZone.Count==deck+1,"Twist Reality only once");break;
                case 95225: Core2026Proof.Check(p.HandZone.Count==6&&o.HandZone.Count==7&&p.HandZone.Any(x=>x.Card.Id=="CS2_182")&&o.HandZone.Any(x=>x.Card.Id=="CS2_231"),"Seeing Double");break;
                case 95226: Core2026Proof.Check(p.Hero.Health==35&&o.Hero.Health==35,"Severed Souls");break;
                case 98121:
                    Core2026Proof.Check(p.Choice!=null&&p.Choice.Choices.Count==3,"historical Unimaginable Horrors first choice");
                    g=Game.LoadSnapshot(g.SaveSnapshot());p=g.Player1;o=g.Player2;var choice=p.Choice.Choices[0];var chosen=g.IdEntityDic[choice].Card.Id;
                    PlayerDecisionProof.Answer(g,choice);Core2026Proof.Check(p.Hero.HeroPower.Card.Id==chosen,"historical choice survives saved first-turn pause");
                    Core2026Proof.End(g);Core2026Proof.Check(o.Choice!=null&&o.Choice.Choices.Count==3,"second player first choice");
                    PlayerDecisionProof.Answer(g,o.Choice.Choices[0]);Core2026Proof.End(g);Core2026Proof.Check(p.Choice==null,"historical anomaly consumed once per side");break;
                case 98122:
                    var minion=Core2026Proof.Summon(p,"CS2_182");Core2026Proof.End(g);Core2026Proof.Check(minion.Health==6,"Fortifications");break;
                case 98134:
                    Core2026Proof.Check(o.HandZone.Where(x=>x.Card.Id=="CS2_182").All(x=>x.Cost==3),"Fast Track opening hand");
                    Core2026Proof.Check(p.HandZone.Where(x=>x.Card.Id=="CS2_231").All(x=>x.Cost==0),"Fast Track only original starting hand");break;
                case 98140:
                    Core2026Proof.Check(p.HandZone.All(x=>x[GameTag.PREMIUM]==1)&&o.DeckZone.All(x=>x[GameTag.PREMIUM]==1),"Golden opening");
                    Core2026Proof.Check(Core2026Proof.Add(p,"CS2_029")[GameTag.PREMIUM]==1,"Golden generated card");break;
                case 98543: Core2026Proof.Check(o.HandZone.Count(x=>x.Card.Id=="OG_123")==2&&p.HandZone.Count==6,"Shifting Futures");break;
                case 101720:
                    Core2026Proof.Check(p.Hero.AttackDamage==1&&o.Hero.AttackDamage==0,"Control the Makers active side only");
                    Core2026Proof.End(g);Core2026Proof.Check(p.Hero.AttackDamage==0&&o.Hero.AttackDamage==1,"Control the Makers next side");break;
                case 101723:
                    var one=Core2026Proof.Add(p,"CS2_182");var two=Core2026Proof.Add(p,"CS2_182");g.AuraUpdate();
                    Core2026Proof.Check(one.Cost==3&&two.Cost==3,"Army first minion aura");
                    Core2026Proof.PlayEntity(g,p,one);Core2026Proof.Check(two.Cost==4,"Army consumed");
                    Core2026Proof.End(g);Core2026Proof.End(g);Core2026Proof.Check(two.Cost==3,"Army resets");break;
                case 101740:
                    foreach(var item in p.DeckZone.ToArray()){p.DeckZone.Remove(item);p.SetasideZone.Add(item);}
                    var cheap=Entity.FromCard(p,Cards.FromId("CS2_231"),zone:p.DeckZone);
                    var top=Entity.FromCard(p,Cards.FromId("CS2_182"),zone:p.DeckZone);
                    p.NumCardsDrawnThisTurn=0;p.BaseMana=1;p.UsedMana=0;
                    Core2026Proof.Check(Generic.Draw(p)==cheap&&top.Zone==p.DeckZone,"Opportunity skips unaffordable top");
                    p.NumCardsDrawnThisTurn=0;p.BaseMana=10;p.UsedMana=0;
                    Core2026Proof.Check(Generic.Draw(p)==top,"Opportunity respects affordable top");
                    Core2026Proof.Summon(p,"EX1_076");
                    var discounted=Entity.FromCard(p,Cards.FromId("CS2_120"),zone:p.DeckZone);
                    Entity.FromCard(p,Cards.FromId("CS2_182"),zone:p.DeckZone);
                    p.NumCardsDrawnThisTurn=0;p.BaseMana=1;p.UsedMana=0;g.AuraUpdate();
                    var beforeProbe=g.SaveSnapshot();
                    Core2026Proof.Check(TitansAnomalyRules.CanAfford(p,discounted)&&beforeProbe.SequenceEqual(g.SaveSnapshot()),"detached quote preserves live RNG and graph");
                    var actually=Generic.Draw(p);g.AuraUpdate();
                    Core2026Proof.Check(actually==discounted && discounted.Cost==1,$"Opportunity sees hypothetical hand-only minion discount: selected={actually?.Card.Id} cost={discounted.Cost} aura={p.HandZone.Auras.Count} played={p.NumMinionsPlayedThisTurn}");
                    var healthSpell=Entity.FromCard(p,Cards.FromId("CS2_029"),zone:p.DeckZone);
                    Entity.FromCard(p,Cards.FromId("CS2_182"),zone:p.DeckZone);
                    CostRules.AddNextCardRule(p,kind:SabberStoneCore.Model.Costs.CostPaymentKind.Health,cardType:CardType.SPELL);
                    p.BaseMana=0;p.UsedMana=0;p.NumCardsDrawnThisTurn=0;
                    beforeProbe=g.SaveSnapshot();
                    Core2026Proof.Check(TitansAnomalyRules.CanAfford(p,healthSpell)&&beforeProbe.SequenceEqual(g.SaveSnapshot()),"hypothetical alternate health payment is read-only");
                    Core2026Proof.Check(Generic.Draw(p)==healthSpell,"Opportunity chooses affordable alternate-payment spell");
                    break;
                case 101799:
                    var spell=Core2026Proof.Add(p,"CS2_029");var later=Core2026Proof.Add(p,"CS2_029");g.AuraUpdate();
                    Core2026Proof.Check(spell.Cost==3&&later.Cost==3,"Spread first spell aura");
                    Core2026Proof.PlayEntity(g,p,spell,o.Hero);Core2026Proof.Check(later.Cost==4,"Spread consumed");
                    Core2026Proof.End(g);Core2026Proof.End(g);Core2026Proof.Check(later.Cost==3,"Spread resets");break;
                case 95106: Core2026Proof.Check(p.HandZone.Count==6&&o.HandZone.Count==7,"Gift of Gluttony");break;
                case 105444: Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="TTN_922")&&o.HandZone.Any(x=>x.Card.Id=="TTN_922"),"Shifting Fate");break;
                case 95108: Core2026Proof.Check(p.Hero.HeroPower.Cost==1&&o.Hero.HeroPower.Cost==1,"Light in the Dark");break;
                default:throw new System.Exception("missing test "+id);
            }
            var loaded=Game.LoadSnapshot(g.SaveSnapshot());
            Core2026Proof.Check(loaded[TitansAnomalyRules.Revealed]==id&&loaded[TitansAnomalyRules.Active]==id,"saved anomaly "+id);
        }
        // Probability is checked before opening draws need to execute any effect.
        int count=0;var observed=new HashSet<int>();
        for(int seed=1;seed<=64;seed++)
        {
            var game=Create(false,0,seed,one:true,stop:true);
            if(game[TitansAnomalyRules.Revealed]!=0){count++;observed.Add(game[TitansAnomalyRules.Revealed]);}
            Core2026Proof.Check(game[TitansAnomalyRules.Active]==0,"not active before mulligan");
            var both=Create(false,0,seed,one:true,both:true,stop:true);
            Core2026Proof.Check(TitansAnomalyRules.RolledAnomalies.Contains(both[TitansAnomalyRules.Revealed]),"both starting holders guarantee one eligible anomaly");
        }
        Core2026Proof.Check(count>=20&&count<=44&&observed.Count>8&&observed.All(id=>TitansAnomalyRules.RolledAnomalies.Contains(id)),"one starter seeded approximate 50%, no historical roll");
        foreach(bool history in new[]{false,true})
        {
            var mulligan=Create(history,0,77,one:true,both:true,skip:false);
            int shown=mulligan[TitansAnomalyRules.Revealed];
            Core2026Proof.Check(TitansAnomalyRules.RolledAnomalies.Contains(shown)&&mulligan[TitansAnomalyRules.Active]==0,
                "before mulligan reveals but does not activate");
            var clone=Game.LoadSnapshot(mulligan.SaveSnapshot());
            foreach(var owner in new[]{clone.Player1,clone.Player2})
            {
                var decision=clone.GetPendingDecisions().Single(d=>d.ControllerId==owner.Id);
                Core2026Proof.Check(clone.TryAnswer(new DecisionAnswer(decision.Id,owner.Id,Array.Empty<int>()),out _),"mulligan answer");
            }
            clone.MainBegin();
            Core2026Proof.Check(clone[TitansAnomalyRules.Active]==shown&&clone[TitansAnomalyRules.Revealed]==shown,
                "post-mulligan restores and activates same selected anomaly");
        }
        var rewindGame=Create(true,95224,31);
        var rewinder=rewindGame.Player1;int beforeRewind=rewinder.DeckZone.Count;
        Core2026Proof.Play(rewindGame,rewinder,"TIME_001");
        var rewindOffer=rewindGame.Rewind;
        Core2026Proof.Check(rewindOffer!=null,"native Rewind choice exists");
        var rd=rewindGame.GetPendingDecisions().Single();
        Core2026Proof.Check(rewindGame.TryAnswer(new DecisionAnswer(rd.Id,rd.ControllerId,new[]{rewindOffer.RewindEntityId}),out _),"native Rewind accepted");
        Core2026Proof.Check(rewindGame[TitansAnomalyRules.Active]==95224&&rewindGame.Player1.DeckZone.Count==beforeRewind+1,"Twist once-per-turn state rolls back with replay");
        var plain=Create(false,0,99);
        Core2026Proof.Check(plain[TitansAnomalyRules.Revealed]==0&&plain[TitansAnomalyRules.Active]==0,"no Cho'gall no leaked global anomaly");
        System.Console.WriteLine("PASS TITANS 20 anomaly behaviors, 19 retail pool, seeded selection and saved state");
    }

    private static Game Create(bool history,int forced,int seed,bool one=false,bool both=false,bool stop=false,bool skip=true)
    {
        var a=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList();
        var b=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList();
        if(one)a[0]=Cards.FromId("YOG_530");
        if(both)b[0]=Cards.FromId("YOG_530");
        var game=new Game(new GameConfig
        {
            RandomSeed=seed,StartPlayer=1,SkipMulligan=skip,Shuffle=false,History=history,Logging=false,
            FormatType=FormatType.FT_WILD,Player1HeroClass=CardClass.MAGE,Player2HeroClass=CardClass.MAGE,
            Player1Deck=a,Player2Deck=b,
            PreOpeningSetup=forced==0?null:g=>g[TitansAnomalyRules.Revealed]=forced
        });
        game.StartGame(stopBeforeShuffling:stop);return game;
    }
}
