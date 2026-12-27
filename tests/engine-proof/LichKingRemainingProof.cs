using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class LichKingRemainingProof
{
    private static void Check(bool ok,string message)=>Core2026Proof.Check(ok,message);
    private static Game Fixture()
    {
        var deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList();
        var game=new Game(new GameConfig{
            RandomSeed=32,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,Logging=false,
            FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,
            Player1HeroClass=CardClass.ROGUE,Player2HeroClass=CardClass.MAGE,
            Player1Deck=deck.ToList(),Player2Deck=deck.ToList()
        });
        game.StartGame();
        foreach(var player in new[]{game.Player1,game.Player2})
            foreach(var entity in player.HandZone.ToArray()){player.HandZone.Remove(entity);player.SetasideZone.Add(entity);}
        return game;
    }

    [GroupProof("lich-king-remaining")]
    internal static void Run()
    {
        Mixtures();
        Silvermoon();
        DeckSwap();
        Stitched();
        Peddler();
        Thaddius();
        Phoenix();
        Training();
        Bonelord();
        DevourerAndTroll();
        SuppliesAndDiscount();
        Rancher();
        Console.WriteLine("PASS Lich King remaining selected native effects");
    }

    private static void Mixtures()
    {
        string[,] expected={
          {"RLK_570t1t4","RLK_570t1t2","RLK_570t1t3","RLK_570t1t1","RLK_570tt1"},
          {null,"RLK_570t2t2","RLK_570t2t1","RLK_570t4t1","RLK_570tt4"},
          {null,null,"RLK_570t3t","RLK_570t4t2","RLK_570tt2"},
          {null,null,null,"RLK_570t4t3","RLK_570tt3"},
          {null,null,null,null,"RLK_570tt5"}
        };
        for(int i=0;i<5;i++)for(int j=i;j<5;j++){
            var game=Fixture();var p=game.Player1;
            var first=Add(p,"RLK_570t"+(i+1));var second=Add(p,"RLK_570t"+(j+1));
            Check(p.HandZone.Count==1&&p.HandZone[0].Card.Id==expected[i,j],"native two-ingredient potion mixture "+i+","+j);
            Check(first.Zone!=p.HandZone&&second.Zone!=p.HandZone,"ingredients are retired from hand");
            Add(p,"RLK_570t1");
            Check(p.HandZone.Count==2,"mixed potion cannot combine again");
            Check(Game.LoadSnapshot(game.SaveSnapshot()).Player1.HandZone.Count==2,"mixed and original ingredient persist");
        }
        var a=Fixture();var owner=a.Player1;
        Add(owner,"RLK_570t5");Add(owner,"RLK_570t5");
        PlayEntity(a,owner,owner.HandZone[0]);
        Check(owner.HandZone.Count==4,"double draw potion draws four cards");
        var fatigue=Fixture();var fp=fatigue.Player1;
        while(fp.DeckZone.Count>0)fp.DeckZone.Remove(fp.DeckZone.TopCard);
        int hpBefore=fp.Hero.Health;
        Add(fp,"RLK_570t1");Add(fp,"RLK_570t5");
        Check(fp.HandZone[0].Card.Id=="RLK_570tt1","draw-first summon mixture crafted");
        PlayEntity(fatigue,fp,fp.HandZone[0]);
        Check(fp.Hero.Health==hpBefore-3&&fp.BoardZone.Count==1,"RLK_570tt1 draws into fatigue (1+2=3) and summons one 3-Cost minion");
        var full=Fixture();var fullP=full.Player1;
        for(int k=0;k<7;k++)Summon(fullP,"CS2_231");
        int deckBefore=fullP.DeckZone.Count;
        Add(fullP,"RLK_570t1");Add(fullP,"RLK_570t5");
        PlayEntity(full,fullP,fullP.HandZone[0]);
        Check(fullP.DeckZone.Count==deckBefore-2&&fullP.HandZone.Count==2&&fullP.BoardZone.Count==7,"RLK_570tt1 draws before skipping summon on full board");
    }

    private static void Silvermoon()
    {
        var g=Fixture();var p=g.Player1;
        var spell=Add(p,"CS2_029");var minion=Summon(p.Opponent,"CS2_200");
        Play(g,p,"RLK_218");
        Check(!spell.ValidPlayTargets.Contains(p.Hero)&&!spell.ValidPlayTargets.Contains(p.Opponent.Hero)
            &&spell.ValidPlayTargets.Contains(minion),"Silvermoon blocks only hero spell targets");
        End(g);End(g);
        Check(spell.ValidPlayTargets.Contains(p.Opponent.Hero),"Silvermoon restriction expires");
    }

    private static void DeckSwap()
    {
        var g=Fixture();var p=g.Player1;var opponent=p.Opponent;
        var victim=Summon(opponent,"CS2_200");
        opponent.DeckZone.Shuffle();
        while(opponent.DeckZone.Count>5)opponent.DeckZone.Remove(opponent.DeckZone.TopCard);
        var beforeOrder=opponent.DeckZone.Select(x=>x.Id).ToArray();
        Play(g,p,"RLK_950",victim);
        var afterOrder=opponent.DeckZone.Select(x=>x.Id).ToArray();
        int victimDeckIndex=Array.IndexOf(afterOrder,victim.Id);
        Check(victim.Zone==opponent.DeckZone&&victimDeckIndex>=0&&opponent.BoardZone.Any(x=>beforeOrder.Contains(x.Id)),
            "Translocation exchanges physical entities without ZoneException after shuffle and draws");
        int pulledId=opponent.BoardZone.Single(x=>beforeOrder.Contains(x.Id)).Id;
        Check(victimDeckIndex==Array.IndexOf(beforeOrder,pulledId),
            "Translocation places outgoing minion at incoming minion's live deck index");
    }

    private static void Stitched()
    {
        var game=Fixture();var p=game.Player1;
        var stitched=Add(p,"NX2_005");
        Kill(game,Summon(p.Opponent,"CS2_182"));
        Check(stitched.Card.Id=="NX2_005","enemy death does not Infuse Stitched Creation");
        Kill(game,Summon(p,"CS2_182"));Kill(game,Summon(p,"CS2_182"));
        var infused=p.HandZone.Single(x=>x.Id==stitched.Id);
        Check(infused.Card.Id=="NX2_005t","two friendly deaths Infuse the same held Stitched Creation");
        Play(game,p,"CS2_182");
        PlayEntity(game,p,infused);
        Check(infused is Minion m&&m.AttackDamage==10&&m.Health==10,"Infused Combo and Manathirst are independent buffs");
    }

    private static void Peddler()
    {
        var game=Fixture();var p=game.Player1;
        Play(game,p,"NX2_044");
        var offers=DiscoverRealProof.Offers(game).Select(x=>x.Card.Id).ToArray();
        Check(offers.Length==3,"Peddler opens three discover choices");
        var chosen=DiscoverRealProof.Offers(game)[0];
        DiscoverRealProof.Answer(game,chosen.Id);
        Check(p.HandZone.Any(x=>x.Card.Id==chosen.Card.Id),"Peddler owner obtains chosen card");
        End(game);
        var guess=DiscoverRealProof.Offers(game);
        Check(guess.Select(x=>x.Card.Id).SequenceEqual(offers),"Peddler opponent sees original offers");
        var correct=guess.Single(x=>x.Card.Id==chosen.Card.Id);
        game=Game.LoadSnapshot(game.SaveSnapshot());
        DiscoverRealProof.Answer(game,correct.Id);
        Check(game.Player2.HandZone.Any(x=>x.Card.Id==chosen.Card.Id),"correct guess obtains the card after resume");
    }

    private static void Thaddius()
    {
        var game=Fixture();var p=game.Player1;
        var odd=Add(p,"CS2_141");var even=Add(p,"CS2_182");
        var minion=Summon(p,"NX2_033");
        Check(odd.Cost==Math.Max(0,odd.Card.Cost-2)&&even.Cost==even.Card.Cost,"Thaddius starts odd");
        End(game);
        Check(even.Cost==Math.Max(0,even.Card.Cost-2)&&odd.Cost==odd.Card.Cost,"Thaddius switches on next turn");
        Kill(game,minion);
        Check(even.Cost==even.Card.Cost&&odd.Cost==odd.Card.Cost,"Thaddius aura removed on death");
    }

    private static void Phoenix()
    {
        var game=Fixture();var p=game.Player1;
        Kill(game,Summon(p,"RLK_604"));
        Check(p.BoardZone.Single().Card.Id=="RLK_604t"&&p.BoardZone.Single().IsDormant,"first Phoenix death leaves Dormant egg");
        Play(game,p,"CS2_029",p.Opponent.Hero);
        Check(p.BoardZone.Single().Card.Id=="RLK_604a"&&!p.BoardZone.Single().IsDormant,"Fire spell revives first Phoenix");
        Kill(game,p.BoardZone.Single());
        Check(p.BoardZone.Single().Card.Id=="RLK_604t2"&&p.BoardZone.Single().IsDormant,"second Phoenix death leaves second egg");
        Play(game,p,"CS2_029",p.Opponent.Hero);
        Check(p.BoardZone.Single().Card.Id=="RLK_604b"&&!p.BoardZone.Single().IsDormant,"second Fire spell revives final Phoenix");
        Kill(game,p.BoardZone.Single());
        Check(p.BoardZone.IsEmpty,"Phoenix stops reviving after second revival");
    }

    private static void Training()
    {
        var game=Fixture();var p=game.Player1;
        Play(game,p,"NX2_029");
        var offer=DiscoverRealProof.Offers(game).First();
        DiscoverRealProof.Answer(game,offer.Id);
        var learned=p.HandZone.Single(x=>x.Id==offer.Id);
        PlayEntity(game,p,learned);
        Check(DiscoverRealProof.Offers(game).Length>0,"playing exact trained minion this turn opens repeat");
        DiscoverRealProof.Answer(game,DiscoverRealProof.Offers(game)[0].Id);
    }

    private static void Bonelord()
    {
        var game=Fixture();var p=game.Player1;
        var a=Add(p,"CS2_182");var b=Add(p,"CS2_182");
        Kill(game,Summon(p,"RLK_591"));
        Check(a.Cost==0&&b.Cost==0,"Bonelord makes first card free");
        PlayEntity(game,p,a);
        Check(b.Cost==b.Card.Cost,"Bonelord discount consumed for this turn");
        End(game);End(game);
        Check(b.Cost==0,"Bonelord discount returns next turn");
        End(game);End(game);
        End(game);End(game);
        Check(game.State==State.COMPLETE,"Bonelord countdown kills hero after three owner turns");
    }

    private static void DevourerAndTroll()
    {
        var game=Fixture();var p=game.Player1;
        var devourer=Summon(p,"RLK_538");
        Kill(game,Summon(p.Opponent,"FP1_002"));
        Check(devourer.AppliedEnchantments?.Any(e=>e.Card.Id=="RLK_538e")!=true,"opposing deaths do not feed Devourer");
        Kill(game,Summon(p,"FP1_002"));
        Check(devourer.AppliedEnchantments?.Any(e=>e.Card.Id=="RLK_538e")==true,"friendly deathrattle retained on Devourer");
        int before=p.BoardZone.Count(m=>m.Card.Id=="FP1_002t");
        Kill(game,devourer);
        Check(p.BoardZone.Count(m=>m.Card.Id=="FP1_002t")==before+2,"Devourer executes captured deathrattle");
        game=Fixture();p=game.Player1;
        var troll=Summon(p,"RLK_912");
        Play(game,p,"RLK_910");
        before=p.Opponent.Hero.Health;
        Kill(game,troll);
        Check(p.Opponent.Hero.Health==before-6,"Scourge Troll doubles granted deathrattle");
    }

    // The minion that is being played is in no zone yet when the trigger is checked.
    private static void Rancher()
    {
        var game=Fixture();var p=game.Player1;
        var rancher=(Minion)Play(game,p,"RLK_970");
        Check(rancher.AttackDamage==rancher.Card[GameTag.ATK]&&rancher.Health==rancher.Card[GameTag.HEALTH],"Hawkstrider Rancher does not buff itself");
        var summoned=Summon(p,"CS2_182");
        Check(summoned.AttackDamage==4&&summoned.Health==5,"Hawkstrider Rancher ignores a summoned minion");
        var yeti=(Minion)Play(game,p,"CS2_182");
        Check(yeti.AttackDamage==5&&yeti.Health==6,"Hawkstrider Rancher gives a played minion +1/+1");
        Kill(game,yeti);
        Check(p.BoardZone.Count(m=>m.Card.Id=="RLK_970t")==1,"the played minion leaves a Hawkstrider behind");
    }

    private static void SuppliesAndDiscount()
    {
        var game=Fixture();var p=game.Player1;
        var survivor=Add(p,"CS2_182");
        Play(game,p,"RLK_533");
        var opts=DiscoverRealProof.Offers(game);
        Check(opts.Length==3&&opts.All(x=>x.Id!=survivor.Id),"Supplies selects only three newly drawn physical cards");
        int discard=opts[0].Id;
        game=Game.LoadSnapshot(game.SaveSnapshot());
        DiscoverRealProof.Answer(game,discard);
        Check(game.IdEntityDic[discard].Zone==game.Player1.GraveyardZone&&game.Player1.HandZone.Any(x=>x.Id==survivor.Id),"Supplies discards selected physical card after resume");
        game=Fixture();p=game.Player1;
        Play(game,p,"RLK_570");
        var potion=Add(p,"RLK_570t5");
        game.DeathProcessingAndAuraUpdate();
        Check(potion.Cost==0,"Ghoulish Alchemist applies next-Concoction discount");
        Play(game,p,"CS2_182");
        Check(potion.Cost==0,"non-Concoction does not consume discount");
        PlayEntity(game,p,potion);
        Check(Add(p,"RLK_570t5").Cost==3,"Concoction play consumes discount");
    }
}
