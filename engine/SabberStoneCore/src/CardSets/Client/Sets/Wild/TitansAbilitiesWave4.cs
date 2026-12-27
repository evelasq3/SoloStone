using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansAbilitiesWave4
    {
        private const GameTag PortalLink=(GameTag)33764,PortalBuff=(GameTag)33765;
        internal static bool IsInternalTag(GameTag tag)=>tag==PortalLink||tag==PortalBuff;
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
                if(card[GameTag.TITAN]>0)card.Entourage=TitanRules.Catalog(id);
            });
            void Ability(int dbf,string id,Action<Game,Controller,IEntity,IPlayable,TaskStack> run)
                =>Add(dbf,id,new Power{PowerTask=new CustomTask(run)});
            Add(97702,"TTN_960",new Power{PowerTask=new CustomTask(OpenPortal)});
            Add(97703,"TTN_960t",new Power{Trigger=new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask(SpawnImps)}});
            Ability(97706,"TTN_960t2",Void);Ability(97708,"TTN_960t3",Inferno);Ability(97709,"TTN_960t4",Legion);
            Add(101511,"TTN_960t6");Add(100112,"TTN_960t4e",new Power{Enchant=new Enchant(Effects.Health_N(2),Effects.TauntEff)});
            Add(101033,"YOG_516");
            Ability(101035,"YOG_516t",YoggControl);Ability(101036,"YOG_516t2",YoggAttack);Ability(101037,"YOG_516t3",YoggTendrils);
        }
        private static Minion Portal(IEntity s)
        {
            return s.Game.IdEntityDic.TryGetValue(s[PortalLink],out var actor)&&actor is Minion m&&m.Card.Id=="TTN_960t"
                &&m.Zone==s.Controller.BoardZone?m:null;
        }
        internal static bool HasPortal(IEntity s)=>Portal(s)!=null;
        private static void OpenPortal(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            s[PortalLink]=0;
            if(c.BoardZone.IsFull)return;
            var portal=(Minion)Entity.FromCard(c,Cards.FromId("TTN_960t"));
            Generic.SummonBlock(g,portal,-1,s);
            if(portal.Zone==c.BoardZone)s[PortalLink]=portal.Id;
        }
        private static void Spawn(Game g,Controller c,Minion portal,string id)
        {
            if(portal==null||portal.Zone!=c.BoardZone)return;
            for(int i=0;i<2&&!c.BoardZone.IsFull;i++)
            {
                var m=(Minion)Entity.FromCard(c,Cards.FromId(id));
                for(int j=0;j<portal[PortalBuff];j++)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_960t4e"),portal,m);
                Generic.SummonBlock(g,m,-1,portal);
            }
        }
        private static void SpawnImps(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Spawn(g,c,s as Minion,"TTN_960t6");
        private static void Void(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            if(Portal(s)==null)return;
            foreach(var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m=>m.Id!=s.Id).ToArray())
                Generic.RemoveMinionFromGame(m);
            g.DeathProcessingAndAuraUpdate();
        }
        private static void Inferno(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Spawn(g,c,Portal(s),"TTN_960t5");
        private static void Legion(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {var p=Portal(s);if(p!=null)p[PortalBuff]++;}
        private static void YoggSpells(Game g,Controller c,IEntity s)
        {
            for(int i=0;i<2&&g.State==State.RUNNING;i++)
            {
                var pool=Cards.RandomPool(g,PoolDestination.Other,s,c);
                var cards=pool.All.Where(x=>x.Type==CardType.SPELL&&x.Implemented&&!x.HideStat&&!x.IsQuest).ToArray();
                if(cards.Length==0)break;
                var card=cards[g.Random.Next(cards.Length)];g.OnRandomHappened(true);AutoPlayRules.Play(Entity.FromCard(c,card),s);
                g.DeathProcessingAndAuraUpdate();
            }
        }
        private static void YoggControl(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {if(t is Minion m&&m.Zone==c.Opponent.BoardZone&&!c.BoardZone.IsFull)new ControlTask(EntityType.TARGET).Process(g,c,s,t,stack);YoggSpells(g,c,s);}
        private static void YoggAttack(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            foreach(var m in c.Opponent.BoardZone.Interactable.OrderBy(m=>m.OrderOfPlay).ToArray())
            {
                if(m.Zone!=c.Opponent.BoardZone||m.IsDead||m.ToBeDestroyed)continue;
                var pool=c.Opponent.BoardZone.Interactable.Where(x=>x.Id!=m.Id&&!x.IsDead&&!x.ToBeDestroyed).ToArray();
                if(pool.Length==0)continue;
                var target=pool[g.Random.Next(pool.Length)];g.OnRandomHappened(true);
                new AttackTask(EntityType.SOURCE,EntityType.TARGET).Process(g,m.Controller,m,target,new TaskStack());
                g.DeathProcessingAndAuraUpdate();
            }
            YoggSpells(g,c,s);
        }
        private static void YoggTendrils(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            while(!c.HandZone.IsFull&&g.State==State.RUNNING){int count=c.HandZone.Count;Generic.DrawCard(c,Cards.FromId("YOG_514"));if(c.HandZone.Count==count)break;}
            YoggSpells(g,c,s);
        }
    }
}
