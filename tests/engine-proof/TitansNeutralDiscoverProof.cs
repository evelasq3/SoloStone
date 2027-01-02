using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class TitansNeutralDiscoverProof
{
    private static void Check(bool pass,string label){if(!pass)throw new Exception("TITANS Neutral Discover: "+label);}
    private static Game New(bool h,CardClass cls=CardClass.MAGE)
    {
        var g=new Game(new GameConfig { RandomSeed=31,StartPlayer=1,SkipMulligan=true,Shuffle=false,History=h,Logging=false,FormatType=FormatType.FT_WILD,PoolFormat=GenerationFormat.Wild,
            EnableCorpses=true,Player1HeroClass=cls,Player2HeroClass=CardClass.MAGE,Player1Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList(),Player2Deck=Enumerable.Repeat(Cards.FromId("CS2_231"),30).ToList() });
        g.StartGame();g.Player1.BaseMana=10;return g;
    }
    private static IPlayable Hold(Controller c,string id)=>Generic.DrawCard(c,Cards.FromId(id));
    private static IPlayable Play(Controller c,string id,IPlayable t=null)
    {c.BaseMana=10;c.UsedMana=0;var s=Hold(c,id);Check(c.Game.Process(PlayCardTask.Any(c,s,t)),"play "+id);return s;}
    private static Minion Summon(Controller c,string id){var m=(Minion)Entity.FromCard(c,Cards.FromId(id));Generic.SummonBlock(c.Game,m,-1,null);c.Game.DeathProcessingAndAuraUpdate();return m;}
    private static IPlayable Choose(Game g,Controller c)
    {
        var d=g.GetPendingDecisions().Single();
        int id=d.Options.First().OptionId;
        var card=g.IdEntityDic[id].Card;
        Check(g.TryAnswer(new DecisionAnswer(d.Id,d.ControllerId,new[]{id}),out var error),error);
        return c.HandZone.Last(x=>x.Card.Id==card.Id);
    }
    private static int PlainHandCost(Game g,Controller c,IPlayable p)
    {
        if(p.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_076e")!=true&&p.Cost==p.Card.Cost)return p.Cost;
        var clone=g.Clone();var owner=clone.Player1.Id==c.Id?clone.Player1:clone.Player2;
        var existing=(IPlayable)clone.IdEntityDic[p.Id];
        Generic.RemoveFromZone(owner,existing);
        var plain=Generic.DrawCard(owner,p.Card);
        clone.DeathProcessingAndAuraUpdate();
        return plain.Cost;
    }
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            var g=New(history);var c=g.Player1;c.Hero.Damage=10;Play(c,"TTN_039");Check(c.Hero.Damage==10&&c.HandZone.Any(p=>p.Card[GameTag.SPELL_SCHOOL]==5),"Watcher Holy");
            c.UsedMana=0;var watcher=Hold(c,"TTN_039");Check(g.Process(ForgeCardTask.Any(c,watcher))&&g.Process(PlayCardTask.Any(c,watcher))&&c.Hero.Damage==4,"Forged Watcher heals");
            g=New(history);c=g.Player1;Play(c,"TTN_076");var normal=Choose(g,c);Check(normal.Card.Type==CardType.SPELL&&(!history||normal.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_076e")!=true)&&normal.Cost==PlainHandCost(g,c,normal),"normal Guide");
            c.UsedMana=0;var guide=Hold(c,"TTN_076");Check(g.Process(ForgeCardTask.Any(c,guide))&&g.Process(PlayCardTask.Any(c,guide)),"Forged Guide");
            var discounted=Choose(g,c);Check(discounted.Card.Type==CardType.SPELL&&(!history||discounted.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_076e")==true)&&discounted.Cost==Math.Max(0,PlainHandCost(g,c,discounted)-3),"discounted Guide");
            g=New(history);c=g.Player1;Play(c,"TTN_714");var weapon=Choose(g,c);Check(weapon.Card.Type==CardType.WEAPON,"Golem weapon");
            g=New(history);c=g.Player1;Play(c,"TTN_716");Check(c.HandZone.Count(m=>m.Card.Modular&&m.Cost==Math.Max(0,m.Card.Cost-2))==2,"Behemoth two discounted magnetic");
            g=New(history,CardClass.DEATHKNIGHT);c=g.Player1;CorpseRules.Gain(c,3);Play(c,"YOG_511");var runed=Choose(g,c);Check(runed.Card.Type==CardType.WEAPON&&CorpseRules.Available(c)==0,"Runes spends three corpses");
            Check(((Weapon)runed).AttackDamage==runed.Card.ATK+1&&((Weapon)runed).Durability==runed.Card[GameTag.DURABILITY]+1,"runed weapon stats");
            g=New(history,CardClass.DEATHKNIGHT);c=g.Player1;var frost=(IPlayable)Entity.FromCard(c,Cards.FromId("CS2_024"),zone:c.DeckZone);var enemy=Summon(c.Opponent,"CS2_182");Play(c,"TTN_735");Choose(g,c);Check(frost.Zone==c.HandZone&&enemy.IsFrozen,"Northern Navigation frost draw");
            g=New(history,CardClass.DEATHKNIGHT);c=g.Player1;enemy=Summon(c.Opponent,"CS2_182");int held=c.HandZone.Count;Play(c,"TTN_735");
            Check(c.Choice==null&&c.HandZone.Count==held&&!enemy.IsFrozen&&g.Process(EndTurnTask.Any(c)),"Northern Navigation does nothing without a spell in the deck, and the game goes on");
            g=New(history);c=g.Player1;Play(c,"TTN_744");var locked=c.Opponent.HandZone.Where(PlayLockRules.BlocksPlay).ToArray();Check(locked.Length==2,"Frozen Over locks only two");
            Check(g.Process(EndTurnTask.Any(c))&&locked.All(PlayLockRules.BlocksPlay),"locks next opponent turn");
            Check(g.Process(EndTurnTask.Any(c.Opponent))&&locked.All(x=>!PlayLockRules.BlocksPlay(x)),"unlock after opponent end");
            g=New(history,CardClass.PALADIN);c=g.Player1;
            foreach(string id in new[]{"TTN_856","TTN_900","EX1_382","EX1_383"}){var m=Summon(c,id);m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            // Remove any Earthen deathrattle survivor; its own class is Paladin and may be resampled, but still distinct.
            foreach(var m in c.BoardZone.Interactable.ToArray()){m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            Play(c,"TTN_855t");Check(c.BoardZone.Interactable.Count()==3&&c.BoardZone.Interactable.All(m=>m.AttackDamage==2&&m.BaseHealth==2),"Tyr's Tears 3 different");
            g=New(history,CardClass.PALADIN);c=g.Player1;
            foreach(string id in new[]{"EX1_362","EX1_382","EX1_383","TTN_856","TTN_900"}){var m=Summon(c,id);m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            foreach(var m in c.BoardZone.Interactable.ToArray()){m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            c.UsedMana=0;var tears=Hold(c,"TTN_855t");Check(g.Process(ForgeCardTask.Any(c,tears))&&g.Process(PlayCardTask.Any(c,tears))&&c.BoardZone.Interactable.Count()==4,"Forged Tears 4");
            g=New(history,CardClass.PALADIN);c=g.Player1;
            foreach(string id in new[]{"EX1_362","TTN_900","TTN_856"}){var m=Summon(c,id);m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            foreach(var m in c.BoardZone.Interactable.ToArray()){m.ToBeDestroyed=true;g.DeathProcessingAndAuraUpdate();}
            Play(c,"TTN_857");Check(c.BoardZone.Interactable.Count(m=>m.Card.Id!="TTN_857")==3,"Tyr distinct attack classes");
        }
        Console.WriteLine("PASS TITANS Neutral Discover: forged Holy and Guide, any weapons, magnetic, Frost draw/lock, Runes and resurrection");
    }
}
