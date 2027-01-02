using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using static Core2026Proof;

internal static class BadlandsRogueDemonHunterProof
{
    private static Game Fixture(params string[] deckIds)
    {
        var deck=(deckIds.Length==0?Enumerable.Repeat("CS2_182",30):deckIds).Select(Cards.FromId).ToList();
        var game=new Game(new GameConfig{RandomSeed=81,StartPlayer=1,Shuffle=false,SkipMulligan=true,History=true,
            FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,Player1HeroClass=CardClass.DEMONHUNTER,
            Player2HeroClass=CardClass.MAGE,Player1Deck=deck,Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_182"),30).ToList()});
        game.StartGame();
        foreach(var p in new[]{game.Player1,game.Player2})foreach(var a in p.HandZone.ToArray()){p.HandZone.Remove(a);p.SetasideZone.Add(a);}
        return game;
    }
    [GroupProof("badlands-rogue-dh")]
    internal static void Run()
    {
        Dart();Fel();RogueGeneration();Velarok();Dice();Kurtrus();Blindeye();PocketSand();Outlaws();Hammer();
        Wolf();Desperado();Bartend();Load();Triple();
        Console.WriteLine("PASS native Badlands Rogue/Demon Hunter");
    }
    private static void Dart()
    {
        var g=Fixture();var p=g.Player1;var enemy=Summon(p.Opponent,"CS2_200");
        Play(g,p,"WW_006");Core2026Proof.Check(enemy.Damage==4&&p.HandZone.Any(x=>x.Card.Id=="GAME_005"),"two darts same minion grant Coin");
    }
    private static void Fel()
    {
        var g=Fixture();var p=g.Player1;var body=Summon(p,"CS2_200");
        Play(g,p,"DEEP_013");Core2026Proof.Check(body.Damage==2&&g.IdEntityDic.Values.Any(x=>x.Card.Id=="DEEP_013t"&&x.Zone==p.SecretZone),"Fel Fissure immediate and deferred");
        var id=body.Id;g=Game.LoadSnapshot(g.SaveSnapshot());End(g);End(g);
        Core2026Proof.Check(((Minion)g.IdEntityDic[id]).Damage==4&&!g.IdEntityDic.Values.Any(x=>x.Card.Id=="DEEP_013t"&&x.Zone==g.Player1.SecretZone),"deferred Fel Fissure fires once after snapshot");
    }
    private static void RogueGeneration()
    {
        var g=Fixture();var p=g.Player1;
        Play(g,p,"DEEP_022");
        Core2026Proof.Check(p.HandZone.Count==2&&p.HandZone.Any(x=>x.Card.IsRace(Race.PIRATE))&&p.HandZone.Any(x=>x.Card.IsRace(Race.ELEMENTAL))&&p.HandZone.All(x=>x[GameTag.PREMIUM]==1),"Fool's Gold creates two golden tribal cards");
        g=Fixture();p=g.Player1;Play(g,p,"WW_416");
        Core2026Proof.Check(p.HandZone.Select(x=>x.Card.Rarity).OrderBy(x=>x).SequenceEqual(new[]{Rarity.COMMON,Rarity.RARE,Rarity.EPIC}.OrderBy(x=>x)),"Shell Game gives each rarity");
        g=Fixture();p=g.Player1;Summon(p,"WW_415");Play(g,p,"GAME_005");
        Core2026Proof.Check(p.HandZone.Any(x=>x.Cost==1&&x.Card.Rarity==Rarity.LEGENDARY),"Wishing Well creates one-cost legendary");
        g=Fixture();p=g.Player1;Summon(p,"WW_415");Play(g,p,"JAIL_504t");
        Core2026Proof.Check(p.HandZone.Any(x=>x.Cost==1&&x.Card.Rarity==Rarity.LEGENDARY),"Wishing Well triggers on Jade Coin (tag 2088)");
        g=Fixture();p=g.Player1;Play(g,p,"WW_411");var options=DiscoverRealProof.Offers(g);
        Core2026Proof.Check(options.Length>0&&options.All(x=>x.Card[QuickdrawRules.Keyword]>0),"Stick Up offers Quickdraw cards");DiscoverRealProof.Answer(g,options[0].Id);
    }
    private static void Velarok()
    {
        var g=Fixture();var p=g.Player1;var held=Add(p,"WW_364");Play(g,p,"CS2_029",p.Opponent.Hero);
        Core2026Proof.Check(p.HandZone.Any(x=>x.Id==held.Id&&x.Card.Id=="WW_364t"),"other-class play reveals exact held Velarok");
        var transformed=p.HandZone.Single(x=>x.Id==held.Id);PlayEntity(g,p,transformed);
        Attack(g,(Minion)transformed,p.Opponent.Hero);
        Core2026Proof.Check(DiscoverRealProof.Offers(g).Length>0,"Velarok attack opens real Discover");
        var pick=DiscoverRealProof.Offers(g)[0];DiscoverRealProof.Answer(g,pick.Id);
        Core2026Proof.Check(p.HandZone.Any(x=>x.Id==pick.Id&&x.Cost==Math.Max(0,x.Card.Cost-3)),"Velarok selected card discounted");
    }
    private static void Dice()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"WW_400");
        var n=0;while(DiscoverRealProof.Offers(g).Length>0){var options=DiscoverRealProof.Offers(g);Core2026Proof.Check(options.All(x=>x.Card.Cost==options[0].Card.Cost),"dice offers uniform cost");DiscoverRealProof.Answer(g,options[0].Id);n++;}
        Core2026Proof.Check(n is 2 or 3&&p.HandZone.Count==n,"Snake Eyes two choices, or third on doubles");
    }
    private static void Kurtrus()
    {
        var g=Fixture();var p=g.Player1;var held=Add(p.Opponent,"CS2_200");
        Play(g,p,"WW_401");Core2026Proof.Check(held.Zone==p.Opponent.HandZone&&((Minion)held).Health==7,"duplicate deck prevents Kurtrus shots");
        p[Controller.SingletonOverride]=1;Play(g,p,"WW_401");
        Core2026Proof.Check(held.Zone==p.Opponent.GraveyardZone&&p.Opponent.NumDiscardedThisGame==0,"Kurtrus destroys damaged enemy hand minion, not discards");
    }
    private static void Blindeye()
    {
        var g=Fixture();var p=g.Player1;var eye=Summon(p,"WW_402");var before=p.Opponent.Hero.Health;
        Play(g,p,"WW_407");Core2026Proof.Check(p.Opponent.Hero.Health==before-2,"Blindeye Naga triggers first");
        Play(g,p,"WW_407");Core2026Proof.Check(p.Opponent.Hero.Health==before-2,"second Naga cannot trigger until spell");
        Play(g,p,"GAME_005");Core2026Proof.Check(p.Opponent.Hero.Health==before-4,"spell switches Blindeye back");
        // Countered spell must NOT trigger Blindeye Sharpshooter or reset TAG_SCRIPT_DATA_NUM_2.
        Play(g,p,"WW_407");Core2026Proof.Check(p.Opponent.Hero.Health==before-6&&eye[GameTag.TAG_SCRIPT_DATA_NUM_2]==1,"Blindeye primed for spell");
        End(g);Play(g,p.Opponent,"EX1_287");End(g);
        Play(g,p,"GAME_005");
        Core2026Proof.Check(p.Opponent.Hero.Health==before-6&&eye[GameTag.TAG_SCRIPT_DATA_NUM_2]==1&&p.Opponent.SecretZone.Count==0,"countered spell must not trigger or reset Blindeye");
    }
    private static void PocketSand()
    {
        var g=Fixture();var p=g.Player1;var opponent=p.Opponent;var a=Add(opponent,"CS2_182");
        Play(g,p,"WW_403",opponent.Hero);Core2026Proof.Check(a.Cost==5,"fresh Pocket Sand taxes opponent, not caster");
        End(g);PlayEntity(g,opponent,a);var next=Add(opponent,"CS2_182");g.DeathProcessingAndAuraUpdate();Core2026Proof.Check(next.Cost==4,"Pocket Sand tax consumed");
    }
    private static void Outlaws()
    {
        var g=Fixture();var p=g.Player1;var held=Add(p,"WW_404");Core2026Proof.Check(!PoweredUp.IsMet(held),"Oasis Outlaws unqualified");
        Play(g,p,"WW_407");Core2026Proof.Check(PoweredUp.IsMet(held),"Naga played during residence qualifies");
        PlayEntity(g,p,held);var pick=DiscoverRealProof.Offers(g)[0];DiscoverRealProof.Answer(g,pick.Id);
        Core2026Proof.Check(p.HandZone.Any(x=>x.Id==pick.Id&&x.Cost==Math.Max(0,x.Card.Cost-1)),"Outlaws discounted Naga");
    }
    private static void Hammer()
    {
        var g=Fixture();var p=g.Player1;var small=Summon(p.Opponent,"CS2_231");var before=p.Opponent.Hero.Health;
        Play(g,p,"WW_405");Core2026Proof.Check(small.Zone==p.Opponent.GraveyardZone&&p.Opponent.Hero.Health==before-5,"Fan the Hammer recalculates lowest after death");
    }
    private static void Wolf()
    {
        var g=Fixture();var p=g.Player1;Play(g,p,"WW_406");Core2026Proof.Check(p.BoardZone.Count(x=>x.Card.Id=="WW_406")==2,"edge Wolf copies itself");
        g=Fixture();p=g.Player1;for(int i=0;i<6;i++)Summon(p,"CS2_182");Play(g,p,"WW_406");
        Core2026Proof.Check(p.BoardZone.IsFull&&p.BoardZone.Count(x=>x.Card.Id=="WW_406")==1,"an edge Wolf that fills the board has no room for its copy");
    }
    private static void Desperado()
    {
        var g=Fixture();var p=g.Player1;var held=Add(p,"WW_407");Core2026Proof.Check(!PoweredUp.IsMet(held),"Desperado inactive before cast");
        Play(g,p,"GAME_005");Core2026Proof.Check(PoweredUp.IsMet(held),"held Desperado activates after cast");
        PlayEntity(g,p,held);Core2026Proof.Check(p.Hero.AttackDamage==3,"Desperado gives temporary attack");End(g);Core2026Proof.Check(p.Hero.AttackDamage==0,"Desperado buff expires");
    }
    private static void Bartend()
    {
        var g=Fixture();var p=g.Player1;var old=Add(p,"CS2_182");var draw=Entity.FromCard(p,Cards.FromId("WW_406"),zone:p.DeckZone);
        Play(g,p,"WW_408");Core2026Proof.Check(p.HandZone[0].Id==draw.Id&&p.HandZone[1].Id==old.Id,"Bartend slides exact drawn Outcast left");
    }
    private static void Load()
    {
        var g=Fixture();var p=g.Player1;var naga=Add(p,"WW_407");var weapon=Add(p,"CS2_106");var fel=Add(p,"DEEP_013");
        Play(g,p,"WW_409",p.Opponent.Hero);Core2026Proof.Check(naga.Cost==1&&weapon.Cost==weapon.Card.Cost-1&&fel.Cost==3,"Load grants three separate discounts");
        PlayEntity(g,p,naga);Core2026Proof.Check(weapon.Cost==weapon.Card.Cost-1&&fel.Cost==3,"Naga does not consume weapon or Fel discount");
    }
    private static void Triple()
    {
        var g=Fixture();var p=g.Player1;var victim=Summon(p.Opponent,"CS2_200");
        Play(g,p,"WW_410",victim);Core2026Proof.Check(victim.Zone==p.Opponent.GraveyardZone&&p.HandZone.Count==7,"Triple Sevens deals seven and draws seven");
    }
}
