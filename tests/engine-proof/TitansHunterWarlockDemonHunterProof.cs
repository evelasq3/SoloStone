using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class TitansHunterWarlockDemonHunterProof
{
    private static Game Fixture()
    {
        var game=new Game(new GameConfig{RandomSeed=99,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,
            FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,Player1HeroClass=CardClass.HUNTER,Player2HeroClass=CardClass.MAGE,
            Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList(),Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList()});
        game.StartGame();
        foreach(var p in new[]{game.Player1,game.Player2})foreach(var a in p.HandZone.ToArray()){p.HandZone.Remove(a);p.SetasideZone.Add(a);}
        return game;
    }
    [GroupProof("titans-hunter-warlock-dh")]
    internal static void Run()
    {
        Jormungar();Secrets();Traps();Celestial();Mortal();Wing();ForgeOfWills();Loken();Disciple();
        Consumption();Curse();Statue();Jotun();Runic();Prison();Kologarn();Kraken();Razorscale();
        Console.WriteLine("PASS Titans Hunter/Warlock/Demon Hunter selected neutral native mechanics");
    }
    private static void Jormungar()
    {
        var g=Fixture();var p=g.Player1;var a=Summon(p,"CS2_182");var b=Summon(p.Opponent,"CS2_231");var hp=p.Opponent.Hero.Health;
        Play(g,p,"TTN_079",a);Core2026Proof.Check(a.AttackDamage==6,"Jormungar attack buff");Attack(g,a,b);
        Core2026Proof.Check(p.Opponent.Hero.Health==hp-5,"Jormungar excess damage to hero");
    }
    private static void Secrets()
    {
        var g=Fixture();var p=g.Player1;var bow=Add(p,"TTN_088");var a=Summon(p,"CS2_182");var b=Summon(p.Opponent,"CS2_182");
        Play(g,p,"TTN_504");End(g);Attack(g,b,p.Hero);
        Core2026Proof.Check(p.SecretZone.Any(x=>x.Card.Id=="TTN_504"),"hero attack doesn't consume Bait and Switch");
        b.IsExhausted=false;b.NumAttacksThisTurn=0;Attack(g,b,a);
        Core2026Proof.Check(a.AttackDamage==7&&bow.Cost==5&&!p.SecretZone.Any(x=>x.Card.Id=="TTN_504"),"Bait and Switch buff, bow secret count");
    }
    private static void Traps()
    {
        var g=Fixture();var p=g.Player1;var source=Add(p,"TTN_302");p.BaseMana=10;Core2026Proof.Check(g.Process(ForgeCardTask.Any(p,source))&&source.Card.Id=="TTN_302t","Forge Titanforged Traps");
        PlayEntity(g,p,source);var choices=0;
        while(DiscoverRealProof.Offers(g).Length>0){var opts=DiscoverRealProof.Offers(g);Core2026Proof.Check(opts.All(x=>x.Card.IsSecret),"Traps offers Secrets");DiscoverRealProof.Answer(g,opts[0].Id);choices++;}
        Core2026Proof.Check(choices==2&&p.SecretZone.Count()==2,"forged Traps casts two secrets");
    }
    private static void Celestial()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"YOG_082",p.Opponent.Hero);
        Core2026Proof.Check(p.Opponent.Hero.Health==27,"Celestial Shot deals three before bonus");
        Play(g,p,"CS2_029",p.Opponent.Hero);Core2026Proof.Check(p.Opponent.Hero.Health==19,"next spell +2 damage");
        Play(g,p,"CS2_029",p.Opponent.Hero);Core2026Proof.Check(p.Opponent.Hero.Health==13,"bonus consumed");
    }
    private static void Mortal()
    {
        var g=Fixture();var p=g.Player1;p.Hero.Damage=10;Summon(p.Opponent,"CS2_231");Summon(p.Opponent,"CS2_231");
        Play(g,p,"TTN_460");Core2026Proof.Check(p.Opponent.BoardZone.IsEmpty&&p.Hero.Damage==6,"Mortal heals two per killed minion");
    }
    private static void Wing()
    {
        var g=Fixture();var p=g.Player1;var high=Add(p,"CS2_200");var low=Add(p,"GAME_005");var enemy=Summon(p.Opponent,"CS2_182");
        Play(g,p,"TTN_463");Core2026Proof.Check(high.Zone==p.GraveyardZone&&low.Zone==p.HandZone&&enemy.Zone==p.Opponent.GraveyardZone,"Wing Welding samples highest cost then discards and damages");
    }
    private static void ForgeOfWills()
    {
        var g=Fixture();var p=g.Player1;var target=Summon(p,"CS2_182");var location=Play(g,p,"TTN_465");var right=Summon(p,"CS2_231");
        Core2026Proof.Check(g.Process(new ActivateLocationTask(p,location,target)),"native location activation");var giant=p.BoardZone.Single(x=>x.Card.Id=="TTN_465t");
        Core2026Proof.Check(giant.AttackDamage==4&&giant.Health==5&&giant.IsRush&&giant.ZonePosition==location.ZonePosition+1&&giant.ZonePosition<right.ZonePosition,"Forge copies target stats and Rush");
    }
    private static void Loken()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"TTN_487");var pick=DiscoverRealProof.Offers(g).First();int deck=p.DeckZone.Count;
        DiscoverRealProof.Answer(g,pick.Id);var tentacle=p.BoardZone.Single(x=>x.Card.Id=="TTN_487t");
        Core2026Proof.Check(tentacle.AttackDamage==4&&tentacle.Health==5&&tentacle.HasTaunt&&p.DeckZone.Count==deck,"Loken uses actual discovered deck minion stats without drawing");
    }
    private static void Disciple()
    {
        var g=Fixture();var p=g.Player1;var chosen=Add(p,"GAME_005");var held=Add(p,"TTN_490");p.BaseMana=10;
        Core2026Proof.Check(g.Process(ForgeCardTask.Any(p,held))&&held.Card.Id=="TTN_490t","Forge Disciple");PlayEntity(g,p,held);
        Core2026Proof.Check(chosen.Zone==p.GraveyardZone&&p.BoardZone.Count(x=>x.Card.Id=="TTN_960t6"&&x.Health==4&&x.HasTaunt)==2,"forged Disciple discards spell, summons two buffed Imps");
    }
    private static void Consumption()
    {
        var g=Fixture();var p=g.Player1;var a=Summon(p,"CS2_182");var b=Summon(p.Opponent,"CS2_182");
        Play(g,p,"TTN_932");var first=DiscoverRealProof.Offers(g);
        Core2026Proof.Check(first.Any(o=>o.Id==a.Id),"Consumption offers friendly physical choice");DiscoverRealProof.Answer(g,a.Id);
        Core2026Proof.Check(DiscoverRealProof.Offers(g).Any(o=>o.Id==b.Id),"Consumption offers enemy physical choice");
        g=Game.LoadSnapshot(g.SaveSnapshot());DiscoverRealProof.Answer(g,b.Id);
        Core2026Proof.Check(g.IdEntityDic[a.Id].Zone==g.Player1.GraveyardZone&&g.IdEntityDic[b.Id].Zone==g.Player2.GraveyardZone,"Consumption both selected destroyed after resume");
    }
    private static void Curse()
    {
        var g=Fixture();var p=g.Player1;var enemy=p.Opponent;var a=Add(enemy,"CS2_182");var sp=Add(enemy,"CS2_029");
        Play(g,p,"YOG_503");Core2026Proof.Check(CostRules.Quote(enemy,a).Kind==CostPaymentKind.Mana,"Curse does not tax current turn");End(g);
        Core2026Proof.Check(CostRules.Quote(enemy,a).Kind==CostPaymentKind.Health&&CostRules.Quote(enemy,sp).Kind==CostPaymentKind.Mana,"Curse only enemy minion health cost next turn");
        End(g);Core2026Proof.Check(CostRules.Quote(enemy,a).Kind==CostPaymentKind.Mana,"Curse expires");
    }
    private static void Statue()
    {
        var g=Fixture();var p=g.Player1;var statue=(Minion)Play(g,p,"TTN_840");Core2026Proof.Check(statue.IsDormant,"Statue starts dormant");
        for(int i=0;i<3;i++)Generic.Draw(p);
        Core2026Proof.Check(statue.IsDormant,"three draws not enough");Generic.Draw(p);Core2026Proof.Check(!statue.IsDormant&&statue.IsRush,"fourth draw awakens Statue");
    }
    private static void Jotun()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"TTN_842");
        var fire1=p.DeckZone.AddGenerated(Cards.FromId("CS2_029"),p.Hero);var fire2=p.DeckZone.AddGenerated(Cards.FromId("CS2_029"),p.Hero);
        Generic.Draw(p,fire1);Core2026Proof.Check(p.Opponent.Hero.Health==24&&fire1.Zone==p.HandZone,"Jotun casts copy of first drawn spell at enemy");
        Generic.Draw(p,fire2);Core2026Proof.Check(p.Opponent.Hero.Health==24,"Jotun does not cast second spell this turn");
    }
    private static void Runic()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"TTN_845");var pick=DiscoverRealProof.Offers(g).First();DiscoverRealProof.Answer(g,pick.Id);
        var copies=p.DeckZone.Where(x=>x[GameTag.CASTSWHENDRAWN]==1&&x.Card.Id==pick.Card.Id).ToArray();
        Core2026Proof.Check(copies.Length==2,"Runic creates two marked physical deck copies");Generic.Draw(p,copies[0]);
        Core2026Proof.Check(copies[0].Zone==p.GraveyardZone&&copies[1].Zone==p.DeckZone,"Runic draw casts only marked copy");
    }
    private static void Prison()
    {
        var g=Fixture();var p=g.Player1;var location=Play(g,p,"TTN_090");
        Core2026Proof.Check(g.Process(new ActivateLocationTask(p,location,p.Opponent.Hero)),"Prison activates with target");
        Core2026Proof.Check(g.HistoryFacts.Query.Casts().Any(f=>f.ControllerId==p.Id&&f.CasterKind!=HistoryCastKind.Player),"Prison casts actual native random spells");
    }
    private static void Kologarn()
    {
        var g=Fixture();var p=g.Player1;var body=Summon(p,"TTN_330");var victim=Summon(p.Opponent,"CS2_200");
        Attack(g,body,victim);Core2026Proof.Check(victim.Zone==p.HandZone&&victim.Controller==p,"Kologarn takes exact physical enemy minion");
        Kill(g,body);Core2026Proof.Check(victim.Controller==p.Opponent&&victim.Zone==p.Opponent.HandZone,"Kologarn returns held victim on death");
    }
    private static void Kraken()
    {
        var g=Fixture();var p=g.Player1;var victim=Summon(p,"CS2_182");var kraken=(Minion)Play(g,p,"TTN_754",victim);
        Core2026Proof.Check(victim.Zone==p.GraveyardZone,"Kraken destroys friendly target");Kill(g,kraken);
        Core2026Proof.Check(p.BoardZone.Any(x=>x.Card.Id=="CS2_182"&&x.Id!=victim.Id),"Kraken summons a copy of destroyed minion");
    }
    private static void Razorscale()
    {
        var g=Fixture();var p=g.Player1;var own=Add(p,"GAME_005");var enemy=Add(p.Opponent,"CS2_231");var scale=Summon(p,"TTN_924");
        Core2026Proof.Check(own.Cost==2&&enemy.Cost==2,"Razorscale applies both sides minimum cost");Kill(g,scale);
        Core2026Proof.Check(own.Cost==0&&enemy.Cost==0,"Razorscale floor disappears on death");
    }
}
