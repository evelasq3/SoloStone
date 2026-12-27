using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansCardWaveOneProof
{
    private static void Check(bool ok,string label){if(!ok)throw new Exception("TITANS wave1: "+label);}
    private static Game New(bool history){var g=HeroDivineShieldProof.NewGame(history);g.Player1.BaseMana=10;g.Player1.UsedMana=0;return g;}
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static void Play(Game g,Controller c,IPlayable card,ICharacter target=null)
    {
        c.BaseMana=10;c.UsedMana=0;
        Check(g.Process(PlayCardTask.Any(c,card,target)),"legal play "+card.Card.Id);
    }
    private static Minion Summon(Controller c,string id)
    {var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}

    internal static void Run(){
        foreach(bool history in new[]{false,true})
        {
            Gear(history); ForgeReactions(history); Hodir(history); DamageAndForge(history); Buffs(history);
            Summons(history); HandAndDraw(history); Triggers(history);
        }
        Console.WriteLine("PASS TITANS wave1: Gear Shift exact hand residences, Forge repeat/copy, Hodir play-only, damage/Forge, hand buffs, tokens, draws and triggers");
    }
    private static void Gear(bool h)
    {
        var g=New(h);var c=g.Player1;
        while(!c.HandZone.IsEmpty)c.SetasideZone.Add(c.HandZone.Remove(c.HandZone[0]));
        var a=Hold(c,"CS2_182");var b=Hold(c,"CS2_231");var keep=Hold(c,"CS2_120");var gear=Hold(c,"TTN_922");
        int draws=c.NumCardsDrawnThisTurn,hand=c.HandZone.Count,deck=c.DeckZone.Count;
        Play(g,c,gear);
        Check(keep.Zone==c.HandZone && c.NumCardsDrawnThisTurn==draws+3 && c.HandZone.Count==hand && c.DeckZone.Count==deck-1,"two left cards and three draws");
        Check(g.HistoryFacts.Query.Residences(a.Id,Zone.DECK).Any()&&g.HistoryFacts.Query.Residences(b.Id,Zone.DECK).Any(),"physical leftmost two entered deck");
        g=New(h);c=g.Player1;while(!c.HandZone.IsEmpty)c.SetasideZone.Add(c.HandZone.Remove(c.HandZone[0]));
        a=Hold(c,"CS2_182");b=Hold(c,"CS2_231");gear=Hold(c,"TTN_922");
        while(!c.DeckZone.IsFull)Entity.FromCard(c,Cards.FromId("CS2_231"),zone:c.DeckZone);
        Play(g,c,gear);Check(a.Zone==c.HandZone&&b.Zone==c.HandZone,"full deck preserves rejected shuffle cards");
    }
    private static void ForgeReactions(bool h)
    {
        var g=New(h);var c=g.Player1;var maker=Summon(c,"TTN_729");
        var giant=Hold(c,"TTN_724");
        Check(g.Process(ForgeCardTask.Any(c,giant))&&giant.Card.Id=="TTN_724t"&&giant.Cost==6,"first Storm Giant");
        Check(c.HandZone.Count(x=>x.Card.Id=="TTN_724t"&&x.Cost==6)==2,"Melted Maker makes one forged copy");
        Check(g.Process(ForgeCardTask.Any(c,giant))&&giant.Cost==4,"second Forge");
        Check(c.HandZone.Count(x=>x.Card.Id=="TTN_724t"&&x.Cost==4)==2,"second copy preserves discount");
        var loaded=Game.LoadSnapshot(g.SaveSnapshot());
        var resumed=loaded.IdEntityDic[giant.Id];
        Check(resumed.Cost==4&&loaded.Process(ForgeCardTask.Any(loaded.Player1,resumed))&&resumed.Cost==2,"repeat after snapshot");
    }
    private static void Hodir(bool h)
    {
        var g=New(h);var c=g.Player1;Play(g,c,Hold(c,"TTN_752"));
        var summoned=Summon(c,"CS2_231");Check(summoned.AttackDamage==1&&summoned.BaseHealth==1,"summon not play");
        var frostwolf=(Minion)Hold(c,"CS2_226");Play(g,c,frostwolf);
        Check(frostwolf.AttackDamage==10&&frostwolf.BaseHealth==10,"Hodir sets before Frostwolf Warlord battlecry");
        for(int i=0;i<3;i++){var p=(Minion)Hold(c,"CS2_231");Play(g,c,p);
            Check(p.AttackDamage==(i<2?8:1)&&p.BaseHealth==(i<2?8:1),"Hodir exactly three minion plays");}
    }
    private static void DamageAndForge(bool h)
    {
        var g=New(h);var c=g.Player1;var enemy=Summon(c.Opponent,"CS2_182");var enemy2=Summon(c.Opponent,"CS2_182");
        var spell=Hold(c,"TTN_753");Check(g.Process(ForgeCardTask.Any(c,spell)),"Bellowing Forge");
        Play(g,c,spell,enemy);Check(enemy.IsDead&&enemy2.IsDead,"forged target and split kill");
        g=New(h);c=g.Player1;enemy=Summon(c.Opponent,"CS2_182");c.Hero.Armor=2;var sanitize=Hold(c,"YOG_502");
        Check(g.Process(ForgeCardTask.Any(c,sanitize)),"Sanitize Forge");Play(g,c,sanitize);
        Check(c.Hero.Armor==5&&enemy.IsDead,"forged gains armor before damage");
        g=New(h);c=g.Player1;enemy=Summon(c.Opponent,"CS2_182");var other=Summon(c.Opponent,"CS2_231");
        Play(g,c,Hold(c,"TTN_853"),enemy);Check(enemy.IsDead&&other.IsDead,"Judge sets health then all-enemy damage");
        g=New(h);c=g.Player1;enemy=Summon(c.Opponent,"CS2_231");Play(g,c,Hold(c,"TTN_456"));Check(enemy.IsDead,"Thornveil random minion damage");
        g=New(h);c=g.Player1;var friendly=Summon(c,"CS2_231");enemy=Summon(c.Opponent,"CS2_182");
        Play(g,c,Hold(c,"YOG_509"),friendly);Check(friendly.AttackDamage==3&&friendly.BaseHealth==3&&enemy.Damage==3,"Keeper strength excludes target");
    }
    private static void Buffs(bool h)
    {
        var g=New(h);var c=g.Player1;var hand=(Minion)Hold(c,"CS2_231");var on=Summon(c,"CS2_231");
        Play(g,c,Hold(c,"YOG_505"));Check(hand.AttackDamage==2&&on.AttackDamage==2&&c.DeckZone.OfType<Minion>().All(x=>x.AttackDamage==2),"Bestial hand/deck/board");
        var muscle=Hold(c,"YOG_525");c.UsedMana=0;Check(g.Process(ForgeCardTask.Any(c,muscle)),"Muscle Forge");
        Play(g,c,muscle);Check(hand.AttackDamage==4&&hand.BaseHealth==3,"forged hand buff");
        g=New(h);c=g.Player1;var w=(Minion)Hold(c,"CS2_231");while(c.HandZone.Count(x=>x is Minion)>1)
        {var m=c.HandZone.OfType<Minion>().First(x=>x!=w);c.SetasideZone.Add(c.HandZone.Remove(m));}
        c.Hero.Armor=3;Play(g,c,Hold(c,"TTN_803"));Check(w.AttackDamage==7&&w.BaseHealth==7&&c.Hero.Armor==0,"Smelt twice");
    }
    private static void Summons(bool h)
    {
        var g=New(h);var c=g.Player1;Play(g,c,Hold(c,"TTN_470"));
        var val=c.BoardZone.Interactable.ToArray();Check(val.Length==5&&val.All(m=>m.Card.Id=="TTN_470t"),"five trial rockets");
        val[0].ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.BoardZone.Interactable.All(m=>m.AttackDamage==2&&m.BaseHealth==2),"Val'kyr deathrattle");
        g=New(h);c=g.Player1;Play(g,c,Hold(c,"TTN_722"));Check(c.Hero.AttackDamage==3&&c.BoardZone.Interactable.Single().Card.Id=="TTN_833t","Turn Tides");
        g=New(h);c=g.Player1;var a=(Minion)Hold(c,"YOG_403");Play(g,c,a);Check(c.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_950t2"),"Aerosoil summon");a.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.BoardZone.Interactable.Count(m=>m.Card.Id=="TTN_950t2")==2,"Aerosoil death");
        g=New(h);c=g.Player1;var arg=Summon(c,"TTN_861");arg.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();Check(c.BoardZone.Interactable.Count(m=>m.Card.Id=="TTN_862t4")==2,"Disciple Argus tokens");
        g=New(h);c=g.Player1;var frost=Summon(c,"YOG_506");frost.AttackDamage=7;frost.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();var chim=c.BoardZone.Interactable.Single();Check(chim.Card.Id=="YOG_506t"&&chim.AttackDamage==7&&chim.BaseHealth==7,"Frostwing death stats");
    }
    private static void HandAndDraw(bool h)
    {
        var g=New(h);var c=g.Player1;Play(g,c,Hold(c,"TTN_081"));Check(c.HandZone.Count(x=>x.Card.Id=="TTN_081t"&&x.Cost==1)==3,"Awakening Worms");
        g=New(h);c=g.Player1;int before=c.NumCardsDrawnThisTurn;Play(g,c,Hold(c,"TTN_865"));Check(c.NumCardsDrawnThisTurn==before+2,"Weight draw");
        g=New(h);c=g.Player1;while(c.HandZone.Count>2)c.SetasideZone.Add(c.HandZone.Remove(c.HandZone[0]));while(c.Opponent.HandZone.Count<5)Hold(c.Opponent,"CS2_231");
        var spell=Hold(c,"TTN_865");Check(g.Process(ForgeCardTask.Any(c,spell)),"Weight Forge");Play(g,c,spell);Check(c.HandZone.Count==7,"forged Weight matches then two");
        g=New(h);c=g.Player1;var m=Summon(c,"CS2_182");Play(g,c,Hold(c,"TTN_742"),m);Check(c.HandZone.Any(x=>x.Card.Id==m.Card.Id&&TemporaryRules.IsTemporary(x)),"Projectionist temporary copy");
        g=New(h);c=g.Player1;var a=Hold(c,"TTN_832");int hp=c.Hero.Health;Play(g,c,a);Check(c.Hero.Health==hp-4,"Trogg self damage");
        g=New(h);c=g.Player1;int f=c.Hero.Fatigue;Play(g,c,Hold(c,"YOG_301"));Check(c.Hero.Fatigue==f+2&&c.Opponent.Hero.Fatigue==2&&c.Hero.Health==27&&c.Opponent.Hero.Health==27,"double fatigue");
    }
    private static void Triggers(bool h)
    {
        var g=New(h);var c=g.Player1;var rev=Summon(c,"TTN_479");var elem=Summon(c,"TTN_833t");Check(elem.AttackDamage==4&&elem.BaseHealth==4,"Revenant friendly elemental");
        g=New(h);c=g.Player1;var mech=Summon(c,"TTN_843");Generic.Draw(c);Check(c.BoardZone.Interactable.Any(m=>m.Card.Id=="TTN_843t1"),"Eredar draw trigger");
        g=New(h);c=g.Player1;var serpent=Summon(c,"TTN_907");int before=c.HandZone.Count;Check(g.Process(EndTurnTask.Any(c)),"serpent end turn");Check(c.HandZone.Count==before+2,"Astral Serpent end draw");
    }
}
