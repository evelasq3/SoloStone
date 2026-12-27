using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Identity;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansNeutralDiscover
    {
        internal static OfflinePoolFilter Holy()=>OfflinePoolFilter.Random(type:CardType.SPELL,spellSchool:5);
        internal static OfflinePoolFilter Spell()=>OfflinePoolFilter.Discover(type:CardType.SPELL);
        internal static OfflinePoolFilter AnyWeapon()=>OfflinePoolFilter.Random(type:CardType.WEAPON);
        internal static OfflinePoolFilter Weapon()=>OfflinePoolFilter.Discover(type:CardType.WEAPON);
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,card=>{card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;cfg(card);});
            void Watcher(int dbf,string id,bool forged)=>Add(dbf,id,card=>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var holy=new EffectContext(g,c.Id,s.Id,stack:stack).PickRandomCard(Holy(),recipeDbfId:dbf);
                if(holy!=null)Generic.AddHandPhase(c,Entity.FromCard(c,holy,new EntityData{[GameTag.CREATOR]=s.Id}));
                if(forged)new HealTask(6,EntityType.HERO).Process(g,c,s,t,stack);
            })});
            Watcher(95917,"TTN_039",false);Watcher(95918,"TTN_039t",true);
            void Discover(int dbf,string id,OfflinePoolFilter filter,string enchant=null)=>Add(dbf,id,card=>card.Power=new Power{PowerTask=new DecisionBattlecryTask("client/"+id+"/v1",
                new DiscoverThenContinueTask(filter,recipeDbfId:dbf),new CustomTask((g,c,s,t,stack)=>{
                    foreach(var chosen in stack.Playables){
                        if(enchant!=null)Generic.AddEnchantmentBlock(g,Cards.FromId(enchant),(IPlayable)s,chosen);
                        Generic.RemoveFromZone(c,chosen);Generic.AddHandPhase(c,chosen);
                    }stack.Playables.Clear();
                }))});
            Discover(96941,"TTN_076",Spell());Discover(96943,"TTN_076t",Spell(),"TTN_076e");
            Add(104891,"TTN_076e",card=>card.Power=new Power{Enchant=new Enchant(Effects.ReduceCost(3))});
            Discover(97574,"TTN_714",AnyWeapon());
            Add(97593,"TTN_716",card=>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All
                    .Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.MECHANICAL)&&x.Modular).ToArray();
                if(pool.Length==0)return;
                for(int i=0;i<2&&!c.HandZone.IsFull;i++){
                    if(pool.Length>1)g.OnRandomHappened(true);
                    var chosen=pool[g.Random.Next(pool.Length)];
                    var entity=Entity.FromCard(c,chosen,new EntityData{[GameTag.CREATOR]=s.Id});
                    Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_716e"),(IPlayable)s,entity);Generic.AddHandPhase(c,entity);
                }
            })});
            Add(101107,"TTN_716e",card=>card.Power=new Power{Enchant=new Enchant(Effects.ReduceCost(2))});
            Add(101012,"YOG_511",card=>{card.PoweredUpWhen(CorpseReady);card.Power=new Power{PowerTask=new DecisionSpellTask("client/YOG_511/v1",
                new DiscoverThenContinueTask(Weapon(),recipeDbfId:101012),new CustomTask((g,c,s,t,stack)=>{
                    var pick=stack.Playables.SingleOrDefault();if(pick==null)return;
                    if(CorpseRules.TrySpend(c,3,(IPlayable)s))Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_511e"),(IPlayable)s,pick);
                    Generic.RemoveFromZone(c,pick);Generic.AddHandPhase(c,pick);stack.Playables.Clear();
                }))};});
            Add(101839,"YOG_511e",card=>card.Power=new Power{Enchant=new Enchant(Effects.Attack_N(1),new Effect(GameTag.DURABILITY,EffectOperator.ADD,1))});
            Add(98282,"TTN_735",card=>card.Power=new Power{PowerTask=new DecisionSpellTask("client/TTN_735/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells,DiscoverEntityAction.Draw),new CustomTask((g,c,s,t,stack)=>{
                    var pick=stack.Playables.SingleOrDefault();if(pick==null||pick.Card[GameTag.SPELL_SCHOOL]!=3)return;
                    var valid=c.Opponent.BoardZone.Interactable.Where(x=>!x.IsDead).ToArray();
                    if(valid.Length>0)ComplexTask.Freeze(EntityType.TARGET).Process(g,c,s,valid[g.Random.Next(valid.Length)],stack);
                }))});
            Add(98427,"TTN_744",card=>card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                Generic.Draw(c);Generic.Draw(c);
                for(int i=0;i<2;i++){
                    var drawn=Generic.Draw(c.Opponent);
                    if(drawn!=null&&drawn.Zone==c.Opponent.HandZone)PlayLockRules.LockHand(drawn,(IPlayable)s,"TTN_744e1");
                }
            })});
            Add(98458,"TTN_744e1",card=>card.Power=new Power{Trigger=PlayLockRules.Expiry()});
            Add(98626,"TTN_855t",card=>{card.ConsumesHistory=true;card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>Resurrect(g,c,s,3))};});
            Add(98057,"TTN_855",card=>{card.ConsumesHistory=true;card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>Resurrect(g,c,s,4))};});
            Add(100922,"TTN_855e1",card=>card.Power=new Power{Enchant=new Enchant(Effects.SetAttackHealth(2))});
            Add(98059,"TTN_857",card=>{card.ConsumesHistory=true;card.Power=new Power{PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var pool=g.HistoryFacts.Query.FriendlyDeaths(c.Id).Where(d=>d.DefinitionKnown).Select(d=>d.Definition.ReadDefinition()).Where(d=>SameClass(d,c)).ToArray();
                foreach(int attack in new[]{2,3,4}){
                    var picks=pool.Where(d=>d.ATK==attack).ToArray();if(picks.Length==0||c.BoardZone.IsFull)continue;
                    var chosen=picks[g.Random.Next(picks.Length)];var m=(Minion)Entity.FromCard(c,chosen,new EntityData{[GameTag.CREATOR]=s.Id});Generic.SummonBlock(g,m,c.BoardZone.SlotCount,s);
                }
            })};});
        }
        private static bool CorpseReady(IPlayable p)=>CorpseRules.Available(p.Controller)>=3;
        private static bool SameClass(Card card,Controller c)=>card.Class!=CardClass.NEUTRAL&&CardClassRules.IsAllowedInDeck(card,c.HeroClass);
        private static void Resurrect(Game g,Controller c,IEntity s,int count)
        {
            var pool=g.HistoryFacts.Query.FriendlyDeaths(c.Id).Where(d=>d.DefinitionKnown).Select(d=>d.Definition.ReadDefinition()).Where(d=>SameClass(d,c)).ToList();
            while(count-->0&&pool.Count>0&&!c.BoardZone.IsFull)
            {
                var chosen=pool[g.Random.Next(pool.Count)];pool.RemoveAll(p=>CardIdentity.Comparer.Equals(p,chosen));
                var body=(Minion)Entity.FromCard(c,chosen,new EntityData{[GameTag.CREATOR]=s.Id});
                Generic.SummonBlock(g,body,c.BoardZone.SlotCount,s);
                if(body.Zone==c.BoardZone&&!body.IsDead)
                    Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_855e1"),(IPlayable)s,body);
            }
        }
    }
}

namespace SabberStoneCore.CardSets.Client
{
    internal static class TitansNeutralDiscoverPools
    {
        [OfflinePool("TTN_039",95917)] internal static PoolRequirement[] Watcher()=>new[]{new PoolRequirement("holy-spell",Sets.TitansNeutralDiscover.Holy(),new[]{"NEUTRAL"})};
        [OfflinePool("TTN_039t",95918)] internal static PoolRequirement[] ForgedWatcher()=>Watcher();
        [OfflinePool("TTN_076",96941)] internal static PoolRequirement[] Guide()=>new[]{new PoolRequirement("spell",Sets.TitansNeutralDiscover.Spell(),new[]{"NEUTRAL"})};
        [OfflinePool("TTN_076t",96943)] internal static PoolRequirement[] ForgedGuide()=>Guide();
        [OfflinePool("TTN_714",97574)] internal static PoolRequirement[] Golem()=>new[]{new PoolRequirement("any-weapon",Sets.TitansNeutralDiscover.AnyWeapon(),new[]{"NEUTRAL"})};
        [OfflinePool("YOG_511",101012)] internal static PoolRequirement[] Runes()=>new[]{new PoolRequirement("weapon",Sets.TitansNeutralDiscover.Weapon(),new[]{"DEATHKNIGHT"})};
    }
}
