using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsPriestPaladinProof
{
    private static void Check(bool ok,string msg)=>Core2026Proof.Check(ok,msg);
    private static Controller Fixture(out Game g,CardClass hero=CardClass.PALADIN,string deckId="CS2_182",bool singleton=false)
    {
        var deck=singleton?Cards.All.Where(c=>c.Collectible&&c.Implemented&&c.Type==CardType.MINION&&c.Class==CardClass.NEUTRAL).GroupBy(c=>c.Identity).Select(gr=>gr.First()).Take(30).ToList():Enumerable.Repeat(Cards.FromId(deckId),30).ToList();
        g=new Game(new GameConfig{RandomSeed=32,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,Logging=false,FormatType=FormatType.FT_WILD,
            PoolFormat=GenerationFormat.Wild,Player1HeroClass=hero,Player2HeroClass=CardClass.MAGE,Player1Deck=deck.ToList(),Player2Deck=deck.ToList()});
        g.StartGame();foreach(var p in new[]{g.Player1,g.Player2})foreach(var entry in p.HandZone.ToArray())p.SetasideZone.Add(p.HandZone.Remove(entry));
        return g.Player1;
    }
    private static void Pick(Game g,Controller p)
    {
        var pending=g.GetPendingDecisions().Single();Check(g.TryAnswer(new DecisionAnswer(pending.Id,pending.ControllerId,new[]{p.Choice.Choices[0]}),out var error),"native choice accepted "+error);
    }
    [GroupProof("badlands-priest-paladin")]
    internal static void Run()
    {
        var p=Fixture(out var g,CardClass.PRIEST);var target=Summon(p.Opponent,"CS2_182");
        Play(g,p,"DEEP_024",target);Check(target.Zone==p.Opponent.GraveyardZone,"Gyreworm Quickdraw hits and kills");
        p=Fixture(out g,CardClass.PRIEST);target=Summon(p.Opponent,"CS2_182");
        var staleWorm=Add(p,"DEEP_024");End(g);End(g);
        var wormOptions=p.Options().Where(o=>o.Source?.Id==staleWorm.Id).ToArray();
        Check(wormOptions.Length>0&&wormOptions.All(o=>o.Target==null),"stale Gyreworm only offers untargeted play");
        PlayEntity(g,p,staleWorm);Check(target.Damage==0,"stale Gyreworm plays untargeted without dealing damage");
        p=Fixture(out g,CardClass.PRIEST);target=Summon(p.Opponent,"CS2_182");Play(g,p,"DEEP_024t",target);
        Check(target.Zone==p.Opponent.GraveyardZone,"forged Gyreworm unconditional Battlecry");
        p=Fixture(out g,CardClass.PRIEST);target=Summon(p.Opponent,"CS2_182");int deck=p.DeckZone.Count;
        Play(g,p,"DEEP_025",target);Check(p.DeckZone.Count==deck+1&&p.HandZone.Count==1&&p.BoardZone.Count==1,"Shattered Reflections produces three destinations");
        // Battlefield copy preserves live board state (e.g., spent Divine Shield stays spent).
        p=Fixture(out g,CardClass.PRIEST);var shield=Summon(p.Opponent,"EX1_008");shield.HasDivineShield=false;
        Play(g,p,"DEEP_025",shield);
        Check(p.BoardZone.Single().Card.Id=="EX1_008"&&!p.BoardZone.Single().HasDivineShield,"Shattered Reflections preserves spent Divine Shield on board copy");
        p=Fixture(out g,CardClass.PRIEST);p.Hero.Damage=10;Play(g,p,"DEEP_026");Pick(g,p);
        Check(p.Hero.Damage==6&&p.HandZone.Any(c=>c.Card.Id=="CS2_182"),"Pendant actual deck minion draw and heal by Cost");
        p=Fixture(out g);Play(g,p,"WW_051");
        Check(p.BoardZone.Count==3&&p.BoardZone.All(m=>m.IsRush)&&p.Opponent.BoardZone.Count==3&&p.Opponent.BoardZone.All(m=>!m.IsRush),"Showdown both players and friendly Rush only");
        p=Fixture(out g);Play(g,p,"WW_052");
        Check(p.BoardZone.Count==7&&p.HandZone.Single().Card.Id=="WW_052t2"&&p.HandZone.Single()[GameTag.TAG_SCRIPT_DATA_NUM_1]==3,"Lightbugs save excess three");
        foreach(var m in p.BoardZone.Take(3).ToArray())Kill(g,m);
        PlayEntity(g,p,p.HandZone.Single());Check(p.BoardZone.Count==7,"Bottled Lightbugs summon quantity");
        p=Fixture(out g);End(g);Play(g,p.Opponent,"CS2_182");Play(g,p.Opponent,"GAME_005");End(g);
        Play(g,p,"WW_053");Check(p.HandZone.Any(c=>c.Card.Id=="CS2_182")&&p.HandZone.Any(c=>c.Card.Id=="GAME_005"),"Tram Heist copies previous opponent plays");
        // Each copy adds to the history being read. Start at different lengths, so that some runs fill a block of it midway.
        for(int earlier=0;earlier<24;earlier++){
            p=Fixture(out g);End(g);
            for(int i=0;i<earlier;i++)p.Opponent.SetasideZone.Add(p.Opponent.HandZone.Remove(Add(p.Opponent,"CS2_182")));
            for(int i=0;i<6;i++)Play(g,p.Opponent,"CS2_231");
            End(g);int wisps=p.HandZone.Count(c=>c.Card.Id=="CS2_231");
            Play(g,p,"WW_053");Check(p.HandZone.Count(c=>c.Card.Id=="CS2_231")==wisps+6,"Tram Heist copies all six plays ("+earlier+" earlier draws)");
        }
        p=Fixture(out g);Play(g,p,"WW_335");var holy=Add(p,"WW_395");g.AuraUpdate();Check(holy.Cost==0,"Holy Cowboy discounts next Holy spell");
        p.Hero.Damage=10;PlayEntity(g,p,holy,p.Hero);holy=Add(p,"WW_395");g.AuraUpdate();Check(holy.Cost==2,"Holy Cowboy consumed");
        p=Fixture(out g,singleton:true);Check(p.StartedWithoutDuplicates,"actual singleton starting deck");
        var onlyDeckMinion=p.DeckZone.OfType<Minion>().First();
        foreach(var other in p.DeckZone.Where(x=>x.Id!=onlyDeckMinion.Id).ToArray())p.SetasideZone.Add(p.DeckZone.Remove(other));
        int baseAtk=onlyDeckMinion.AttackDamage,baseHp=onlyDeckMinion.BaseHealth,baseCost=onlyDeckMinion.Cost;
        Generic.AddEnchantmentBlock(g,Cards.FromId("WW_824e"),p.Hero,onlyDeckMinion);
        onlyDeckMinion.AttackDamage=baseAtk+3;onlyDeckMinion.BaseHealth=baseHp+3;
        onlyDeckMinion.HasTaunt=true;
        g.AuraUpdate();
        Play(g,p,"WW_337");
        Check(p.HandZone.Any(c=>c.Card.Id=="WW_337t"),"Spirit grants Mirage placeholder");
        End(g);End(g);var mirage=p.AppliedEnchantments.Single(e=>e.Card.Id=="WW_337e");var transformed=(Minion)g.IdEntityDic[mirage.ScriptTag1];
        Check(transformed.Zone==p.HandZone&&transformed.Card.Id==onlyDeckMinion.Card.Id
            &&transformed.AttackDamage==baseAtk+3&&transformed.BaseHealth==baseHp+3
            &&transformed.HasTaunt
            &&transformed.Cost==System.Math.Max(0,baseCost-4)
            &&transformed.AppliedEnchantments.Any(e=>e.Card.Id=="WW_824e"),
            "Mirage preserves deck minion stats, keywords, cost discount, and enchantments");
        Check(g.PowerHistory.Full.OfType<SabberStoneCore.Kettle.PowerHistoryTagChange>()
            .Any(tc=>tc.EntityId==transformed.Id&&tc.Tag==GameTag.TAUNT&&tc.Value==1),
            "Mirage emits History=true TagChange for copied granted Taunt");
        g=Game.LoadSnapshot(g.SaveSnapshot());p=g.Player1;mirage=p.AppliedEnchantments.Single(e=>e.Card.Id=="WW_337e");transformed=(Minion)g.IdEntityDic[mirage.ScriptTag1];
        Check(transformed.AttackDamage==baseAtk+3&&transformed.BaseHealth==baseHp+3&&transformed.Cost==System.Math.Max(0,baseCost-4),
            "Mirage deck buffs survive snapshot");
        PlayEntity(g,p,transformed);
        Check(transformed.Zone==p.BoardZone&&transformed.AttackDamage==baseAtk+3&&transformed.BaseHealth==baseHp+3
            &&p.HandZone.Any(c=>c.Card.Id=="WW_337t"),"Mirage keeps buffs on board and returns placeholder after play");
        // Mirage must not resurrect printed Elusive after it was explicitly cleared on the deck minion.
        p=Fixture(out g,singleton:true);
        var elusive=(Minion)Entity.FromCard(p,Cards.FromId("NEW1_023"),zone:p.DeckZone);
        foreach(var other in p.DeckZone.Where(x=>x.Id!=elusive.Id).ToArray())p.SetasideZone.Add(p.DeckZone.Remove(other));
        elusive.CantBeTargetedBySpells=false;
        Play(g,p,"WW_337");End(g);End(g);
        var mirageElusive=p.AppliedEnchantments.Single(e=>e.Card.Id=="WW_337e");
        var copiedElusive=(Minion)g.IdEntityDic[mirageElusive.ScriptTag1];
        Check(copiedElusive.Card.Id=="NEW1_023"&&!copiedElusive.CantBeTargetedBySpells,
            "Mirage preserves cleared printed Elusive on deck minion");
        p=Fixture(out g);var left=Summon(p,"CS2_182");var right=Summon(p,"CS2_182");Play(g,p,"WW_341");
        Check(left.AttackDamage==6&&left.HasLifeSteal&&right.AttackDamage==4,"Deputization Aura left-most");
        Kill(g,left);Check(right.AttackDamage==6&&right.HasLifeSteal,"Deputization follows left-most after death");
        for(int i=0;i<3;i++){End(g);if(i<2)End(g);}
        Check(right.AttackDamage==4&&!right.HasLifeSteal,"Deputization Aura expires");
        p=Fixture(out g);for(int i=0;i<7;i++)Add(p,"GAME_005");Play(g,p,"WW_345");
        Check(p.HandZone.Count==10&&p.BoardZone.Count==5&&p.HandZone.Count(c=>c.Card.Id.StartsWith("WW_345t"))==3,"Bandits hand overflow summons");
        p=Fixture(out g,CardClass.PRIEST);var enemy=Summon(p.Opponent,"CS2_182");var hauler=(Minion)Play(g,p,"WW_381");
        Check(hauler.Damage==4,"Hauler self damage");
        HealingRules.Heal(p.Hero,new[]{(ICharacter)hauler},4);Check(enemy.Damage==0,"exact healing no Overheal");
        HealingRules.Heal(p.Hero,new[]{(ICharacter)hauler},2);Check(enemy.Damage==2,"full health receives genuine Overheal");
        p=Fixture(out g,CardClass.PRIEST,"CS2_029");var banker=Add(p,"WW_384");End(g);End(g);PlayEntity(g,p,banker);Pick(g,p);
        Check(p.HandZone.Any(c=>c.Card.Id=="CS2_029"),"Banker stale uses own deck");
        p=Fixture(out g,CardClass.PRIEST);var spell=Entity.FromCard(p.Opponent,Cards.FromId("CS2_029"),zone:p.Opponent.DeckZone);
        Play(g,p,"WW_384");Pick(g,p);Check(spell.Zone==p.HandZone&&spell.Controller==p,"Banker Quickdraw pulls original enemy deck spell");
        p=Fixture(out g,CardClass.PRIEST);var drifter=Add(p,"WW_387");int firstCost=drifter.Cost;Play(g,p,"CS2_231"); // native card has printed 0, not qualifying
        Play(g,p,"CS2_171");g.AuraUpdate();Check(drifter.Cost==firstCost-1,"Drifter discounts actual one-cost play");
        p=Fixture(out g,CardClass.PRIEST,singleton:true);Play(g,p,"WW_392");
        Check(p.BoardZone.Count==5&&p.BoardZone.Where(m=>m.Card.Id!="WW_392").All(m=>m.AttackDamage==5&&m.Health==5),"Elise summons four 5/5 copies");
        p=Fixture(out g,CardClass.PRIEST);target=Summon(p.Opponent,"CS2_182");Play(g,p,"WW_393",target);
        var bottle=p.HandZone.Single();Check(bottle.Card.Id=="WW_393t"&&bottle[GameTag.TAG_SCRIPT_DATA_NUM_1]==5,"Shadeleaf stores excess damage");
        target=Summon(p.Opponent,"CS2_182");PlayEntity(g,p,bottle,target);Check(target.Zone==p.Opponent.GraveyardZone,"Bottled Shadeleaf deals stored amount");
        p=Fixture(out g,CardClass.PRIEST);Add(p,"CS2_171");Add(p,"CS2_182");Play(g,p,"WW_394");
        Check(p.HandZone.Count(c=>c.Card.Id=="CS2_171")==2&&p.HandZone.Count(c=>c.Card.Id=="CS2_182")==1,"Pip copies one-cost only");
        p=Fixture(out g,CardClass.PRIEST);p.Hero.Damage=3;Play(g,p,"WW_395",p.Hero);bottle=p.HandZone.Single();
        Check(p.Hero.Damage==0&&bottle.Card.Id=="WW_395t"&&bottle[GameTag.TAG_SCRIPT_DATA_NUM_1]==5,"Springwater stores excess healing");
        p.Hero.Damage=7;PlayEntity(g,p,bottle,p.Hero);Check(p.Hero.Damage==2,"Bottled Springwater restores stored value");
        p=Fixture(out g,CardClass.PRIEST);var held=Add(p.Opponent,"CS2_182");Play(g,p,"WW_600");
        Check(held.Zone==p.Opponent.HandZone&&p.BoardZone.Single().AttackDamage==4&&p.BoardZone.Single().Health==4,"Posse Possession copy 4/4 without stealing");
        Console.WriteLine("PASS Badlands Priest/Paladin native effects");
    }
}
