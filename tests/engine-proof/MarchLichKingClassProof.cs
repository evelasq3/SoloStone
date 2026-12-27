using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static partial class MarchLichKingClassProof
{
    private static void Check(bool condition,string message)=>Core2026Proof.Check(condition,message);

    [GroupProof("march-lich-king-class-cards")]
    internal static void Run()
    {
        DeathKnight(); Druid(); Hunter(); Mage(); Priest(); Paladin(); Advanced();
        Console.WriteLine("PASS March of the Lich King class-card wave");
    }

    private static Controller Fixture(out Game game,CardClass hero=CardClass.DEATHKNIGHT,string deckId="CS2_182")
    {
        var deck=Enumerable.Repeat(Cards.FromId(deckId),30).ToList();
        game=new Game(new GameConfig{RandomSeed=32,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,Logging=false,
            FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,EnableCorpses=true,
            Player1HeroClass=hero,Player2HeroClass=CardClass.MAGE,Player1Deck=deck.ToList(),Player2Deck=deck.ToList()});
        game.StartGame();var p=game.Player1;
        foreach(var card in p.HandZone.ToArray())p.SetasideZone.Add(p.HandZone.Remove(card));
        return p;
    }

    private static void DeathKnight()
    {
        var p=Fixture(out var g);int count=p.DeckZone.Count, corpses=CorpseRules.Available(p);
        Play(g,p,"RLK_120");Check(p.DeckZone.Count==count-1&&CorpseRules.Available(p)==corpses+4,"Meat Grinder shreds without death");
        var victim=Summon(p.Opponent,"CS2_182");Play(g,p,"RLK_225");Kill(g,victim);
        Check(p.BoardZone.Any(m=>m.Card.Id=="RLK_118t3"),"Blightfang creates zombie on infected enemy death");
        p=Fixture(out g);Play(g,p,"RLK_121");int drawn=p.HandZone.Count;Kill(g,Summon(p,"RLK_909t"));
        Check(p.HandZone.Count==drawn+1,"Acolyte draws after friendly Undead");
        Play(g,p,"RLK_116");Check(p.Choice!=null,"Necrotic Mortician offers a native Discover");
        p=Fixture(out g);CorpseRules.Gain(p,3);Play(g,p,"RLK_506");
        Check(p.BoardZone.Count(m=>m.Card.Id=="RLK_061t")==3&&CorpseRules.Available(p)==0,"Boneguard spends three");
        p=Fixture(out g);Play(g,p,"RLK_706");End(g);Check(p.Opponent.Hero.Damage==3,"Mograine persistent end-turn hit");
    }

    private static void Druid()
    {
        var p=Fixture(out var g,CardClass.DRUID);
        Kill(g,Summon(p,"RLK_650"));var next=p.BoardZone.Single(m=>m.Card.Id=="RLK_650t");
        Kill(g,next);Check(p.BoardZone.Single().Card.Id=="RLK_650t2","Lingering Zombie chain");
        var keeper=Add(p,"RLK_651");int cost=keeper.Cost;p.Hero.Armor=3;g.AuraUpdate();Check(keeper.Cost==cost-3,"Crypt Keeper live Armor discount");
        p=Fixture(out g,CardClass.DRUID);Kill(g,Summon(p,"CS2_231"));Kill(g,Summon(p,"CS2_182"));
        Play(g,p,"RLK_652");Check(p.BoardZone.Count==1&&p.BoardZone.Single().Card.Id=="CS2_231","Unending Swarm eligible low-cost deaths only");
        p=Fixture(out g,CardClass.DRUID);ChooseOneProof.PlayOption(g,p,"RLK_654",1);Check(p.Hero.Armor==12,"Beetlemancy Armor branch");
        p=Fixture(out g,CardClass.DRUID);ChooseOneProof.PlayOption(g,p,"RLK_654",2);Check(p.BoardZone.Count(m=>m.Card.Id=="RLK_654t")==2,"Beetlemancy Beetle branch");
        p=Fixture(out g,CardClass.DRUID);var undead=Summon(p,"RLK_909t");var victim=Summon(p.Opponent,"CS2_182");
        Play(g,p,"RLK_655",victim);Check(undead.AttackDamage==4&&undead.Health==3&&victim.AttackDamage==3&&victim.Health==4,"Wither steals one stat pair");
        p=Fixture(out g,CardClass.DRUID);Play(g,p,"RLK_656");Check(p.Hero.Armor==4,"Chitinous immediate Armor");End(g);End(g);Check(p.Hero.Armor==8,"Chitinous next turn Armor");End(g);End(g);Check(p.Hero.Armor==8,"Chitinous one-shot expires");
        p=Fixture(out g,CardClass.DRUID);var king=(Minion)Play(g,p,"RLK_657");Kill(g,king);Check(p.Hero.Armor==12,"Underking two Armor effects");
        p=Fixture(out g,CardClass.DRUID);undead=Summon(p,"RLK_909t");var ally=Summon(p,"CS2_182");Play(g,p,"RLK_658",undead);
        Check(undead.Zone==p.GraveyardZone&&ally.AttackDamage==7,"Nadox destroys Undead and distributes Attack");
        p=Fixture(out g,CardClass.DRUID);var life=Add(p,"NX2_011");int remaining=life[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Kill(g,Summon(p.Opponent,"CS2_231"));Check(life[GameTag.TAG_SCRIPT_DATA_NUM_1]==remaining,"enemy death does not Infuse");
        for(int n=0;n<remaining-1;n++)Kill(g,Summon(p,"CS2_231"));
        int actorId=life.Id;g=Game.LoadSnapshot(g.SaveSnapshot());p=g.Player1;
        Kill(g,Summon(p,"CS2_231"));var infused=g.IdEntityDic[actorId];
        Check(infused.Card.Id=="NX2_011t"&&infused.Cost==1&&infused.Zone==p.HandZone,"Infuse upgrades held original after snapshot");
        int handBefore=p.HandZone.Count;PlayEntity(g,p,infused);Check(p.HandZone.Count==handBefore+2,"Infused Life from Death draws three");
        p=Fixture(out g,CardClass.DRUID);victim=Summon(p.Opponent,"CS2_182");Play(g,p,"NX2_012",victim);
        Check(p.Hero.AttackDamage==2&&victim.Damage==2,"Rake gives temporary Attack then deals equal damage");
    }

    private static void Hunter()
    {
        var p=Fixture(out var g,CardClass.HUNTER);var victim=Summon(p.Opponent,"CS2_182");int cards=p.HandZone.Count;
        Play(g,p,"RLK_804",victim);Check(victim.Damage==2&&p.HandZone.Count==cards+2,"Conjured Arrow damages and Manathirst draws");
        p=Fixture(out g,CardClass.HUNTER);var one=Summon(p.Opponent,"CS2_182");var two=Summon(p.Opponent,"CS2_182");
        Play(g,p,"RLK_818");Check(one.Damage==1&&two.Damage==1&&p.Opponent.Hero.Damage==1,"Ricochet distinct enemies");
        p=Fixture(out g,CardClass.HUNTER);Play(g,p,"RLK_819");Check(p.BoardZone.Single().Card.Id=="RLK_819t","Eversong Portal summons Lynx");
        p=Fixture(out g,CardClass.HUNTER,"RLK_843");var spell=Add(p,"RLK_843");
        Play(g,p,"RLK_820");Check(spell[GameTag.SPELLPOWER]==1&&p.DeckZone.All(c=>c[GameTag.SPELLPOWER]==1),"Halduron buffs spells in hand and deck");
        Play(g,p,"RLK_826");Check(spell[GameTag.SPELLPOWER]==2&&p.DeckZone.All(c=>c[GameTag.SPELLPOWER]==1),"Farstrider hand-only stacking");
        p=Fixture(out g,CardClass.HUNTER);Play(g,p,"RLK_827");Play(g,p,"CS2_106");victim=Summon(p.Opponent,"CS2_182");
        Check(g.Process(HeroAttackTask.Any(p,victim))&&victim.Zone==p.Opponent.GraveyardZone,"Keeneye reduces attacked minion Health before strike");
        p=Fixture(out g,CardClass.HUNTER);var held=Add(p,"CS2_182");var board=Summon(p,"CS2_182");
        Play(g,p,"RLK_828");Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)),"Hope weapon attacks");
        Check(((Minion)held).AttackDamage==5&&board.AttackDamage==5&&p.DeckZone.OfType<Minion>().All(m=>m.AttackDamage==5),"Hope buffs all three friendly zones");
        p=Fixture(out g,CardClass.HUNTER,"CS2_075");Play(g,p,"NX2_014");Check(p.HandZone.Count==1&&p.HandZone[0].Card.Id=="CS2_075","Tracker draws 1-cost spell");
    }

    private static void Mage()
    {
        var p=Fixture(out var g,CardClass.MAGE);Kill(g,Summon(p,"RLK_542"));Check(p.HandZone.Count(c=>c.Card.Id=="RLK_843")==2,"Arcsplitter adds both Bolts");
        p=Fixture(out g,CardClass.MAGE);var bolt=Add(p,"RLK_843");int cost=bolt.Cost;Play(g,p,"RLK_543");
        Check(bolt.Cost==cost-1,"Magister Arcane discount");
        Play(g,p,"RLK_548");Check(p.HandZone.Count(c=>c.Card.Id=="RLK_843")==2,"Arcane Wyrm adds Bolt");
        Play(g,p,"RLK_843",p.Opponent.Hero);Check(p.Opponent.Hero.Damage==3,"Arcane Bolt Manathirst");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"RLK_544");Check(p.BoardZone.Count(m=>m.Card.Id=="RLK_544t")==2,"Arcane Defenders summon two");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"NX2_002");var victim=Summon(p.Opponent,"CS2_182");Play(g,p,"CS2_023");
        Check(victim.Damage==1,"Spectral Trainee reacts to spell cast");
    }

    private static void Priest()
    {
        var p=Fixture(out var g,CardClass.PRIEST);Kill(g,Summon(p,"CS2_231"));Play(g,p,"RLK_812");
        Check(p.BoardZone.Single().Card.Id=="CS2_231","Animate Dead resurrects eligible minion");
        p=Fixture(out g,CardClass.PRIEST);Kill(g,Summon(p,"RLK_909t"));Kill(g,Summon(p,"RLK_813"));
        Check(p.BoardZone.Single().Card.Id=="RLK_909t","Bonecaller resurrects Undead");
        p=Fixture(out g,CardClass.PRIEST);Add(p,"RLK_815");var cultist=(Minion)Play(g,p,"RLK_814");
        Check(cultist.AttackDamage==cultist.Card.ATK+1&&cultist.Health==cultist.Card.Health+1,"Crystalsmith shared Core rule");
        p=Fixture(out g,CardClass.PRIEST);Kill(g,Summon(p,"RLK_845"));Check(p.HandZone.Single().Card.Id=="CS2_182","Mind Eater copies opposing deck");
        p=Fixture(out g,CardClass.PRIEST,"RLK_909t");Play(g,p,"NX2_018");Check(p.Choice!=null,"Rotting Necromancer opens Dredge");
        var decision=g.GetPendingDecisions().Single();
        Check(g.TryAnswer(new DecisionAnswer(decision.Id,p.Id,new[]{decision.Options[0].OptionId}),out _),"Dredge answer accepted");Check(p.Opponent.Hero.Damage==5,"Undead Dredge deals 5");
        p=Fixture(out g,CardClass.PRIEST);var victim=Summon(p.Opponent,"CS2_231");Play(g,p,"NX2_019",victim);
        Check(victim.Zone==p.Opponent.GraveyardZone&&p.Opponent.Hero.Damage==3,"Mind Sear lethal bonus");
        p=Fixture(out g,CardClass.PRIEST);p.Hero.Damage=7;victim=Summon(p.Opponent,"CS2_182");Play(g,p,"NX2_020",victim);
        Check(victim.Zone==p.Opponent.GraveyardZone&&p.Hero.Damage==2,"Cannibalize heals by destroyed minion's Health");
    }

    private static void Paladin()
    {
        var p=Fixture(out var g,CardClass.PALADIN);Add(p,"EX1_561");var drake=(Minion)Play(g,p,"RLK_916");
        Check(drake.AttackDamage==drake.Card.ATK+1&&drake.Health==drake.Card.Health+1,"Daring Drake Dragon bonus");
        var ally=Summon(p,"CS2_182");Play(g,p,"RLK_918",ally);
        Check(ally.AttackDamage==7&&p.Hero.AttackDamage==2,"For Quel'Thalas buffs both");
        p=Fixture(out g,CardClass.PALADIN);Play(g,p,"RLK_921");Check(p.Hero.Damage==2,"Sanguine Soldier self-damage");
        ally=Summon(p,"CS2_182");Play(g,p,"RLK_922",ally);
        Check(ally.AttackDamage==7&&ally.BaseHealth==8&&ally.HasDivineShield&&p.Hero.Damage==5,"Seal of Blood stats and penalty");
        p=Fixture(out g,CardClass.PALADIN);Play(g,p,"RLK_923");
        Check(p.Hero.AttackDamage==3&&p.Hero[GameTag.LIFESTEAL]==1,"Feast and Famine Manathirst grants Lifesteal");
        p=Fixture(out g,CardClass.PALADIN);var liadrin=(Minion)Play(g,p,"RLK_924");var boar=Summon(p,"CS2_171");
        Check(boar.AttackDamage<liadrin.AttackDamage&&boar.HasDivineShield&&boar.IsRush&&boar.HasCharge&&!boar.AttackableByRush,"Liadrin preserves Charge hero target");
        p=Fixture(out g,CardClass.PALADIN);p.Hero.Damage=8;Play(g,p,"NX2_021");Check(p.Hero.Damage==3,"Knight of the Dead heals at Manathirst");
    }
}
