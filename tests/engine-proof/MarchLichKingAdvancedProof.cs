using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class MarchLichKingClassProof
{
    private static void Advanced()
    {
        var errors=new List<Exception>();
        foreach(Action test in new Action[]{ArmorAndTimeTravel,HunterAdvanced,MageAdvanced,PriestAdvanced})
            try { test(); } catch(Exception ex) { errors.Add(ex);Console.WriteLine("FAIL "+ex.Message); }
        if(errors.Count>0)throw new AggregateException(errors);
    }
    private static void PickFirst(Game g,Controller p)
    {
        Check(p.Choice!=null&&p.Choice.Choices.Count>0,"choice offered");
        int pick=p.Choice.Choices[0];
        var pending=g.GetPendingDecisions().ToArray();
        if(pending.Length>0)Check(g.TryAnswer(new DecisionAnswer(pending[0].Id,pending[0].ControllerId,new[]{pick}),out var error),"choice accepted "+error);
        else Check(g.Process(ChooseTask.Pick(p,pick)),"legacy choice accepted");
    }
    private static void ArmorAndTimeTravel()
    {
        var p=Fixture(out var g,CardClass.DRUID);
        p.Hero.Armor=20;Play(g,p,"RLK_659");
        Check(p.Hero.Armor==25,"Anub'Rekhan grants Armor");
        for(int i=0;i<3;i++){
            var m=Add(p,"CS2_182");p.BaseMana=10;p.UsedMana=0;
            Check(CostRules.Quote(p,m).Kind==CostPaymentKind.Armor,"Anub'Rekhan alternate grant "+i);
            int armor=p.Hero.Armor;
            Check(g.Process(PlayCardTask.Minion(p,(Minion)m))&&p.Hero.Armor==armor-m.Card.Cost&&p.UsedMana==0,"Anub pays Armor "+i);
        }
        Check(CostRules.Quote(p,Add(p,"CS2_182")).Kind==CostPaymentKind.Mana,"Anub grant exhausted");
        p=Fixture(out g,CardClass.DRUID);
        var beetle=Add(p,"NX2_010");p.BaseMana=11;p.UsedMana=0;
        Check(g.Process(PlayCardTask.Minion(p,(Minion)beetle))&&((Minion)beetle).AttackDamage==10&&((Minion)beetle).HasCharge,"Death Beetle Manathirst outcome");
        p=Fixture(out g,CardClass.DEATHKNIGHT);var victims=Enumerable.Range(0,3).Select(_=>Summon(p.Opponent,"CS2_182")).ToArray();
        var siren=Add(p,"NX2_035");for(int i=0;i<3;i++)Play(g,p,"GAME_005");
        PlayEntity(g,p,siren);Check(victims.All(m=>m.IsFrozen),"Rimescale Siren freezes three after held spells");
        p=Fixture(out g,CardClass.PALADIN);var old=Summon(p,"EX1_561");
        Play(g,p,"RLK_527");var dragon=Summon(p,"EX1_561");
        Check(!old.HasTaunt&&dragon.HasTaunt&&dragon.HasDivineShield,"Timewarden only future summoned Dragons");
        End(g);End(g);dragon=Summon(p,"EX1_561");
        Check(dragon.HasTaunt&&dragon.HasDivineShield,"Timewarden lasts through next own turn");
        End(g);End(g);dragon=Summon(p,"EX1_561");
        Check(!dragon.HasTaunt&&!dragon.HasDivineShield,"Timewarden expires");
        p=Fixture(out g,CardClass.PALADIN);
        var left=Summon(p,"CS2_182");var enemy=Summon(p.Opponent,"CS2_182");left.Damage=1;left[GameTag.NUM_TURNS_IN_PLAY]=2;
        left.IsExhausted=true;left.NumAttacksThisTurn=1;
        var anach=Add(p,"RLK_919");p.BaseMana=10;p.UsedMana=0;
        Check(g.Process(new PlayCardTask(p,anach,zonePosition:1)),"Anachronos played right of prior minion");
        int leftId=left.Id,enemyId=enemy.Id;
        int summonsBefore=g.HistoryFacts.Query.Summons().Count(f=>f.EntityId==leftId||f.EntityId==enemyId);
        Check(p.BoardZone.Count==1&&p.Opponent.BoardZone.Count==0,"Anachronos removes all other minions");
#if ENGINE_SOURCE
        var fairAnach=HistoryFairOriginProof.FairGame(FairBotState.Create(g,p.PlayerId,32,DeckStyle.Control));
        var fairStored=PayloadRules.Entries(fairAnach.Player1,anach.Id).OfType<Minion>().ToArray();
        var fairOppStored=PayloadRules.Entries(fairAnach.Player2,anach.Id).OfType<Minion>().ToArray();
        Check(fairStored.Any(m=>m.Id==leftId&&!m.Card.Id.Equals(string.Empty))&&fairOppStored.Any(m=>m.Id==enemyId),
            "FairBotState preserves both players' public Anachronos returning minions");
#endif
        g=Game.LoadSnapshot(g.SaveSnapshot());p=g.Player1;
        End(g);Check(p.BoardZone.Count==1,"Anachronos waits two turns");End(g);
        Check(p.BoardZone.Count==2&&p.Opponent.BoardZone.Count==1&&p.BoardZone[0].Id==leftId&&p.Opponent.BoardZone[0].Id==enemyId,
            "Anachronos restores original identities and slots: "+g.Turn+" boards "+string.Join(",",p.BoardZone.Select(m=>m.Id))+"/"+string.Join(",",p.Opponent.BoardZone.Select(m=>m.Id))+" expected "+leftId+"/"+enemyId+" marker "+string.Join(",",(p.AppliedEnchantments??new()).Select(e=>e.Card.Id+":"+e.ScriptTag1+":"+e.ScriptTag2)));
        Check(p.BoardZone[0].Damage==1&&p.BoardZone[0][GameTag.NUM_TURNS_IN_PLAY]>=2,"Anachronos retains board age and damage");
        Check(!p.BoardZone[0].IsExhausted&&p.BoardZone[0].NumAttacksThisTurn==0,"Anachronos returns exhausted minion ready to attack");
        Check(g.HistoryFacts.Query.Summons().Count(f=>f.EntityId==leftId||f.EntityId==enemyId)==summonsBefore,"Anachronos return is not a summon");
        p=Fixture(out g,CardClass.PALADIN);
        var thaddius=Summon(p,"NX2_033");
        var polarity=thaddius.AppliedEnchantments.Single(e=>e.Card.Id=="NX2_033e"||e.Card.Id=="NX2_033e2");
        var matchingCard=Add(p,polarity.Card.Id=="NX2_033e"?"CS2_122":"CS2_200");
        g.AuraUpdate();
        int discountedCost=matchingCard.Cost;
        var thadAnach=Add(p,"RLK_919");p.BaseMana=10;p.UsedMana=0;
        Check(g.Process(new PlayCardTask(p,thadAnach,zonePosition:1)),"Anachronos removes Thaddius");
        g.AuraUpdate();
        Check(matchingCard.Cost==discountedCost+2,"Anachronos suspends Thaddius attachment aura in Setaside");
        End(g);End(g);g.AuraUpdate();
        var thadBack=p.BoardZone.Single(m=>m.Id==thaddius.Id);
        var polarityBack=thadBack.AppliedEnchantments.FirstOrDefault(e=>e.Card.Id=="NX2_033e"||e.Card.Id=="NX2_033e2");
        Check(polarityBack!=null&&polarityBack.OngoingEffect!=null,$"Anachronos restores Thaddius attachment aura on return: ench=[{string.Join(",",thadBack.AppliedEnchantments?.Select(e=>e.Card.Id+":"+(e.OngoingEffect!=null))??Array.Empty<string>())}]");
        p=Fixture(out g,CardClass.WARRIOR);
        for(int i=0;i<6;i++)Summon(p,"CS2_231");
        p.Hero.Armor=6;p.BaseMana=10;p.UsedMana=0;
        var flesh=Add(p,"NX2_027");
        Check(g.Process(PlayCardTask.Minion(p,(Minion)flesh))&&p.BoardZone.Count==7,"Fleshshaper played into 7th slot with 5+ Armor skips copy cleanly");
        p=Fixture(out g,CardClass.PALADIN);
        var loc=(BoardObject)Entity.FromCard(p,Cards.FromId("CORE_REV_990"));p.BoardZone.Add(loc);
        var permanent=Summon(p,"UNG_065t");
        var mid=Summon(p,"CS2_182");
        var locAnach=Add(p,"RLK_919");p.BaseMana=10;p.UsedMana=0;
        Check(g.Process(new PlayCardTask(p,locAnach,zonePosition:3)),"Anachronos with Location and Untouchable permanent");
        Check(p.BoardZone.Slots.Contains(loc)&&p.BoardZone.Slots.Contains(permanent)&&!p.BoardZone.Slots.Contains(mid),
            "Anachronos leaves Location and Untouchable permanent untouched");
        End(g);End(g);
        Check(p.BoardZone.Slots.Count==4&&p.BoardZone.Slots[0]==loc&&p.BoardZone.Slots[1]==permanent&&p.BoardZone.Slots[2]==mid&&p.BoardZone.Slots[3]==locAnach,
            "Anachronos restores minion at physical slot around Location and Untouchable permanent");
    }
    private static void HunterAdvanced()
    {
        var p=Fixture(out var g,CardClass.HUNTER,"RLK_843");
        Play(g,p,"RLK_817");PickFirst(g,p);
        Check(p.HandZone.Count==1&&p.HandZone[0].Card.Id=="RLK_843"&&p.HandZone[0][GameTag.SPELLPOWER]==1,"Arcane Quiver actual deck actor buff and draw");
        p=Fixture(out g,CardClass.HUNTER);Play(g,p,"RLK_821");PickFirst(g,p);PickFirst(g,p);
        Check(p.HandZone.Count==1,"Scourge Tamer crafts Zombeast");
        p=Fixture(out g,CardClass.HUNTER);Play(g,p,"CS2_106");
        Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)),"hero attack");
        int previous=p.Opponent.Hero.Damage;Play(g,p,"RLK_825",p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage==previous+3,"Shockspitter counts hero attack");
        p=Fixture(out g,CardClass.HUNTER);Play(g,p,"NX2_013");End(g);
        Play(g,p.Opponent,"CS2_182");
        Check(p.SecretZone.Count==0&&p.Opponent.BoardZone.Count==1&&p.Opponent.BoardZone[0].Damage==4,"Zombeees triggers after opponent plays minion");
        p=Fixture(out g,CardClass.HUNTER,"CS2_237");
        Play(g,p,"NX2_015");PickFirst(g,p);
        Check(p.BoardZone.Count==2&&p.BoardZone.All(m=>m.Card.Id=="CS2_237"),"Faithful Companions native beast summon and copy");
    }
    private static void MageAdvanced()
    {
        var p=Fixture(out var g,CardClass.MAGE);Play(g,p,"RLK_541");Play(g,p,"RLK_843",p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage==6,"Vexallus repeats Arcane spell");
        p=Fixture(out g,CardClass.MAGE);var held=Add(p,"RLK_843");int oldCost=held.Cost;Play(g,p,"RLK_545");
        Check(p.HandZone.Count==1&&p.HandZone[0].Card.Cost==oldCost+3&&p.HandZone[0].Cost==oldCost,"Energy Shaper transform retains cost");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"RLK_546");PickFirst(g,p);PickFirst(g,p);
        Check(p.HandZone.Count==2&&p.HandZone[0].Cost==p.HandZone[1].Card.Cost&&p.HandZone[1].Cost==p.HandZone[0].Card.Cost,"Vast Wisdom swaps picked costs");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"RLK_547");PickFirst(g,p);
        Check(p.HandZone.Count==1&&p.HandZone[0].Cost==Math.Max(0,p.HandZone[0].Card.Cost-1),"Prismatic Elemental discount");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"NX2_001");Check(p.HandZone.Count==2&&p.HandZone.All(s=>s.Card.Type==CardType.SPELL&&s.Cost==Math.Max(0,s.Card.Cost-2)),"Tear Reality past Mage spell discount");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"GAME_005");End(g);End(g);Play(g,p,"NX2_003");PickFirst(g,p);
        Check(p.HandZone.Any(c=>c.Card.IsRace(Race.ELEMENTAL)),"Whirlweaver discovers Elemental after previous turn spell");
        p=Fixture(out g,CardClass.MAGE);Play(g,p,"RLK_843",p.Opponent.Hero);int damage=p.Opponent.Hero.Damage;
        Play(g,p,"RLK_803");int after=p.Opponent.Hero.Damage+p.Hero.Damage;
        Check(after>=damage+3,"Rommath recasts generated Arcane Bolt");
#if ENGINE_SOURCE
        var fairRommath=HistoryFairOriginProof.FairGame(FairBotState.Create(g,p.PlayerId,32,DeckStyle.Control));
        Check(fairRommath.Player1[RepeatRules.RommathUsed]!=0,"FairBotState retains Rommath once-per-game flag");
#endif
        Play(g,p,"RLK_803");Check(p.Opponent.Hero.Damage+p.Hero.Damage==after,"Rommath once per game");
    }
    private static void PriestAdvanced()
    {
        var p=Fixture(out var g,CardClass.PALADIN);Play(g,p,"RLK_917");PickFirst(g,p);
        Check(p.BoardZone.Any(m=>m.Card.Id=="RLK_917t")&&p.HandZone.Any(c=>c.Card.IsRace(Race.DRAGON)),"Flight of Bronze discover and Manathirst");
        p=Fixture(out g,CardClass.PALADIN,"RLK_916");
        int count=p.DeckZone.Count;Play(g,p,"NX2_023");Check(p.DeckZone.Count==count-1,"Purator draws tribe");
        p=Fixture(out g,CardClass.PALADIN);Play(g,p,"RLK_927");var card=Add(p,"RLK_916");g.AuraUpdate();
        Check(CostRules.Quote(p,card).Kind==CostPaymentKind.Health,"Blood Crusader next Paladin minion health");
        int health=p.Hero.Health;p.UsedMana=0;Check(g.Process(PlayCardTask.Minion(p,(Minion)card))&&p.Hero.Health==health-card.Cost,"Blood Crusader pays health");
        var second=Add(p,"RLK_916");g.AuraUpdate();Check(CostRules.Quote(p,second).Kind==CostPaymentKind.Mana,"Blood Crusader consumed");
        p=Fixture(out g,CardClass.PRIEST);Play(g,p,"RLK_816");Play(g,p,"RLK_816t3");PickFirst(g,p);
        Check(p.HandZone.Any(c=>c.Card.Id=="RLK_816t3")&&p.HandZone.Any(c=>c.Card.Id!="RLK_816t3"),"Svalna repeatable Shadow vision");
        p=Fixture(out g,CardClass.PRIEST);var haunted=Add(p,"GAME_005");Kill(g,Summon(p,"RLK_822"));PlayEntity(g,p,haunted);
        Check(p.BoardZone.Any(m=>m.Card.Id=="RLK_822t"),"Haunting Nightmare summons from haunted card");
        p=Fixture(out g,CardClass.PRIEST);Play(g,p,"RLK_823");var undead=(Minion)Play(g,p,"RLK_909t");
        Check(undead[GameTag.REBORN]==1,"Undying Allies grants Reborn to played Undead");
    }
}
