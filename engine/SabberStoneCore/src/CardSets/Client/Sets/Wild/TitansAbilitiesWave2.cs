using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansAbilitiesWave2
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power=null)=>register(dbf,id,card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
                if(card[GameTag.TITAN]>0)card.Entourage=TitanRules.Catalog(id);
            });
            void Ability(int dbf,string id,Action<Game,Controller,IEntity,IPlayable,TaskStack> run)
                =>Add(dbf,id,new Power{PowerTask=new CustomTask(run)});
            Add(96903,"TTN_075");
            Ability(96904,"TTN_075t",NorgannonDamage);Ability(96905,"TTN_075t2",NorgannonTax);
            Ability(96906,"TTN_075t3",NorgannonSecrets);
            Add(96909,"TTN_800",new Power{Aura=new Aura(AuraType.HAND,Effects.ReduceCost(3)){Restless=true,Condition=new SelfCondition(p=>p.Card.Type==CardType.SPELL&&p.Controller.CardsPlayedThisTurn.All(c=>c.Type!=CardType.SPELL)&&p.Game.CurrentPlayer==p.Controller)}});
            Ability(96911,"TTN_800t",GolgannethHeal);Ability(96912,"TTN_800t2",GolgannethDamage);Ability(96913,"TTN_800t3",GolgannethDraw);
            Add(98061,"TTN_858");
            Ability(98062,"TTN_858t1",AmitusDraw);Ability(98063,"TTN_858t2",AmitusBuff);Ability(98064,"TTN_858t3",AmitusPacify);
        }
        private static void Buff(Game g,IEntity source,IEntity target,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)source,target);
        private static void NorgannonDamage(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {if(t is ICharacter target)target.TakeDamage((IPlayable)s,5*stack.Number);}
        private static void NorgannonTax(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {for(int i=0;i<stack.Number;i++)Buff(g,s,c.Opponent,"TTN_075t2e");}
        private static void NorgannonSecrets(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            for(int i=0;i<stack.Number&&!c.SecretZone.IsFull;i++){
                var secrets=OfflineCardPools.Candidates(g,c.HeroClass,TitanographerOsk.Secrets,96903,PoolDestination.Other,controller:c)
                    .Where(card=>!c.SecretZone.HasSameCard(card)).ToArray();
                if(secrets.Length==0)break;
                var pick=secrets[g.Random.Next(secrets.Length)];g.OnRandomHappened(true);
                AutoPlayRules.Play(Entity.FromCard(c,pick),s);
            }
        }
        private static void GolgannethHeal(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            var ctx=new EffectContext(g,c.Id,s.Id,null,stack);
            foreach(var e in c.Opponent.BoardZone.Interactable.Cast<ICharacter>().Append(c.Opponent.Hero).ToArray())ctx.Damage(e.Id,3);
            foreach(var e in c.BoardZone.Interactable.Cast<ICharacter>().Append(c.Hero).ToArray())ctx.Heal(e.Id,6);
        }
        private static void GolgannethDamage(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            if(t is Minion target)target.TakeDamage((IPlayable)s,20);
        }
        private static void GolgannethDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            for(int i=0;i<3;i++){
                var candidates=c.DeckZone.Where(p=>p.Card[GameTag.OVERLOAD]>0).ToArray();
                if(candidates.Length==0)break;
                var pick=candidates[g.Random.Next(candidates.Length)];g.OnRandomHappened(true);Generic.Draw(c,pick);
            }
        }
        private static void AmitusDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            for(int i=0;i<2;i++){
                var candidates=c.DeckZone.OfType<Minion>().ToArray();if(candidates.Length==0)break;
                g.OnRandomHappened(true);
                var drawn=Generic.Draw(c, candidates[g.Random.Next(candidates.Length)]);
                if(drawn is Minion && drawn.Zone==c.HandZone){Buff(g,s,drawn,"TTN_858t1e");Buff(g,s,drawn,"TTN_858t1e1");}
            }
        }
        private static void AmitusBuff(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            foreach(var m in c.BoardZone.Interactable.Where(m=>m.Id!=s.Id).ToArray())Buff(g,s,m,"TTN_858t2e1");
        }
        private static void AmitusPacify(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack){
            foreach(var m in c.Opponent.BoardZone.Interactable.ToArray())Buff(g,s,m,"TTN_858t3e");
        }
    }
}
