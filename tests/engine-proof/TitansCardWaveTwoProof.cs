using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansCardWaveTwoProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS wave2: "+label);}
    private static Game New(bool h){var g=HeroDivineShieldProof.NewGame(h);g.Player1.BaseMana=10;return g;}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t)),"play "+id);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    internal static void Run()
    {
        foreach(bool h in new[]{false,true})
        {
            var g=New(h);var c=g.Player1;var observer=Summon(c,"TTN_078");var big=Summon(c,"CS2_182");
            Check(observer.AttackDamage==2&&big.AttackDamage==5,"Observer larger summon");var stable=(Minion)Play(c,"TTN_080");
            Check(stable.AttackDamage==stable.Card.ATK+3&&stable.BaseHealth==stable.Card.Health+2,"Stablehand condition and Observer");
            g=New(h);c=g.Player1;var el=Hold(c,"CS2_033");Play(c,"TTN_095");Check(el.Cost==el.Card.Cost-2,"Elemental discount");c.UsedMana=0;Check(g.Process(PlayCardTask.Any(c,el)),"play discounted Elemental");
            Check(Hold(c,"CS2_033").Cost==4,"discount spent once");
            g=New(h);c=g.Player1;var mech=Hold(c,"GVG_082");Play(c,"TTN_723");Check(mech.Cost==Math.Max(0,mech.Card.Cost-2),"Mech discount");c.UsedMana=0;Check(g.Process(PlayCardTask.Any(c,mech)),"play discounted mech");Check(Hold(c,"GVG_082").Cost==mech.Card.Cost,"mech discount spent once");
            g=New(h);c=g.Player1;var dog=Summon(c,"TTN_713");Check(dog.AttackDamage==dog.Card.ATK+4,"Helhound own turn");Check(g.Process(EndTurnTask.Any(c))&&dog.AttackDamage==dog.Card.ATK,"Helhound opponent turn");
            g=New(h);c=g.Player1;var proto=(Minion)Entity.FromCard(c,Cards.FromId("TTN_715"),zone:c.DeckZone);int count=c.HandZone.Count;Generic.Draw(c,proto);Check(c.HandZone.Count==count+2&&c.HandZone.Any(m=>m.Id!=proto.Id&&m.Card.IsRace(Race.DRAGON)),"Protodrake draw grants Dragon");
            g=New(h);c=g.Player1;var golem=Summon(c,"TTN_844");int first=c.NumCardsDrawnThisTurn;Generic.Draw(c);g.DeathProcessingAndAuraUpdate();Check(golem.AttackDamage==golem.Card.ATK+first+1,"Golem scales with draw");var momentum=Hold(c,"TTN_841");Check(momentum.Cost==Math.Max(0,momentum.Card.Cost-c.NumCardsDrawnThisTurn),"Momentum discount");c.UsedMana=0;Check(g.Process(PlayCardTask.Any(c,momentum))&&c.Hero.AttackDamage==4,"Momentum attack");
            g=New(h);c=g.Player1;var mech2=Summon(c,"TTN_731");c.NumCardsDrawnThisTurn=0;Generic.Draw(c);Check(!mech2.IsDead,"first draw survives");Generic.Draw(c);g.DeathProcessingAndAuraUpdate();Check(mech2.IsDead,"second draw destroys");
            g=New(h);c=g.Player1;var tol=Summon(c,"TTN_711");var attacker=Summon(c.Opponent,"CS2_231");Check(g.Process(EndTurnTask.Any(c)),"turn for attacker");attacker.IsExhausted=false;int hand=c.HandZone.Count;Check(g.Process(MinionAttackTask.Any(c.Opponent,attacker,tol))&&c.HandZone.Count==hand+1,"Tol'vir attacked draws");
            g=New(h);c=g.Player1;var taur=Summon(c,"TTN_466");var victim=Summon(c.Opponent,"CS2_182");taur.IsExhausted=false;taur.BoardEntryTurn=0;int damage=taur.AttackDamage;
            Check(g.Process(MinionAttackTask.Any(c,taur,victim))&&c.Hero.Armor==damage,"Minotauren dealt damage becomes Armor");
            g=New(h);c=g.Player1;var weak=Summon(c.Opponent,"CS2_231");Play(c,"TTN_725");c.Hero.AttackDamage=Math.Max(0,c.Hero.AttackDamage);Check(g.Process(HeroAttackTask.Any(c,c.Opponent.Hero))&&weak.IsDead,"Tempest hits lowest enemy");
            g=New(h);c=g.Player1;c.NumElementalsPlayedLastTurn=2;int draws=c.NumCardsDrawnThisTurn;Play(c,"TTN_475");Check(c.NumCardsDrawnThisTurn==draws+3,"Gladiator draw repeat");
            g=New(h);c=g.Player1;var target=(Minion)Hold(c,"CS2_182");foreach(var x in c.HandZone.Where(x=>x!=target).ToArray())c.SetasideZone.Add(c.HandZone.Remove(x));
            var shapeless=Play(c,"TTN_441");var changed=(Minion)g.IdEntityDic[shapeless.Id];Check(changed.Card.Id==target.Card.Id&&changed.AttackDamage==8&&changed.BaseHealth==8,"Shapeless transforms 8/8");
            g=New(h);c=g.Player1;c.Hero.Damage=8;Play(c,"YOG_508",c.Hero);Check(c.Hero.Damage==2,"Torrent friendly heal");Play(c,"YOG_508",c.Opponent.Hero);Check(c.Opponent.Hero.Damage==3,"Torrent enemy damage");
            g=New(h);c=g.Player1;var bot=Summon(c,"YOG_510");bot.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.HandZone.OfType<Minion>().Any(m=>m.AttackDamage==5&&m.BaseHealth==5&&m.Cost==5),"Securitybot draw set stats/cost");
            g=New(h);c=g.Player1;var slime=Summon(c,"YOG_512");var undead=Summon(c,"CORE_EX1_012");Check(undead.Poisonous,"Grimewalker Undead Poison");
            g=New(h);c=g.Player1;var eye=Play(c,"YOG_515");Check(c.HandZone.Count(x=>x.Card.Id=="YOG_514")==2,"Eye grants Tendrils");
            var infested=Summon(c,"YOG_523");int tentacles=c.HandZone.Count(x=>x.Card.Id=="YOG_514");infested.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.HandZone.Count(x=>x.Card.Id=="YOG_514")==tentacles+2,"Infested death grants Tendrils");
            g=New(h);c=g.Player1;var tender=Summon(c,"YOG_517");Check(g.Process(EndTurnTask.Any(c))&&c.HandZone.Count(x=>x.Card.Id=="YOG_514")==1,"Tender end turn");
            g=New(h);c=g.Player1;Play(c,"YOG_526",c.Opponent.Hero);Check(c.Opponent.Hero.Damage==3&&c.HandZone.All(x=>x.Card.Id!="YOG_514"),"noncombo Tentacle Grip");
            Play(c,"YOG_526",c.Opponent.Hero);Check(c.HandZone.Any(x=>x.Card.Id=="YOG_514"),"combo Tentacle Grip");
            g=New(h);c=g.Player1;var t=Summon(c.Opponent,"CS2_182");var mech3=Summon(c,"GVG_082");Play(c,"YOG_527",t);Check(t.Damage==4,"Worldbreaker other Mech");
            g=New(h);c=g.Player1;var vezax=(Minion)Play(c,"YOG_500");Check(c.Hero.Armor==4,"Vezax armor");vezax.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.Hero.Armor==0&&c.BoardZone.Interactable.Any(m=>m.Card.Id=="YOG_500"&&m.Id!=vezax.Id),"Vezax resummon");
            g=New(h);c=g.Player1;var damaged=Summon(c.Opponent,"CS2_182");damaged.Damage=1;var face=Play(c,"YOG_501",damaged);Check(g.IdEntityDic[face.Id].Card.Id==damaged.Card.Id,"Faceless transforms damaged minion");
        }
        Console.WriteLine("PASS TITANS wave2: triggers, conditions, next-race discounts, dynamic stats, random draw, transform and mini-set effects");
    }
}
