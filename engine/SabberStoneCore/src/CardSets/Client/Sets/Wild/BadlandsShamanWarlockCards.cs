using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsShamanWarlockCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true; card.ExcludeFromLegacyRandomPools=true; card.Power=new Power();
                configure(card);
            });
            Add(100291,"WW_027",card=>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{[PlayReq.REQ_TARGET_TO_PLAY]=0,[PlayReq.REQ_MINION_TARGET]=0});
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(t is not Minion minion)return;
                    Generic.AddEnchantmentBlock(g,Cards.FromId("WW_027e"),(IPlayable)s,minion);
                    var pool=c.DeckZone.Where(x=>x is Minion&&minion.Card.SharesRaceWith(x.Card)).ToArray();
                    if(pool.Length==0)return;
                    if(pool.Length>1)g.OnRandomHappened(true);
                    Generic.Draw(c,pool[g.Random.Next(pool.Length)]);
                });
            });
            Add(100295,"WW_027e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(3)));
            Add(102061,"WW_080",card=>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{[PlayReq.REQ_TARGET_TO_PLAY]=0});
                card.Power.PowerTask=new DecisionSpellTask("wild/WW_080/v1",new HealTask(5,EntityType.TARGET),
                    new DiscoverThenContinueTask(CardType.SPELL),new AddStackTo(EntityType.HAND));
            });
            Add(100016,"WW_326",card=>
            {
                card.HasOverload=true;card.Overload=2;
                card.ExemptOverloadWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
                card.PoweredUpWhen(LegacyPoweredUpRules.PlayedElementalLastTurn);
            });
            Add(100019,"WW_327",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var spells=c.DeckZone.Where(x=>x is Spell).ToArray();
                if(spells.Length==0)return;
                if(spells.Length>1)g.OnRandomHappened(true);
                var drawn=Generic.Draw(c,spells[g.Random.Next(spells.Length)]);
                if(drawn!=null && drawn.Zone==c.HandZone && s is Minion source && source.Zone==c.BoardZone)
                    Generic.AddEnchantmentBlock(g,Cards.FromId("WW_327e"),source,source,drawn.Id);
            }));
            Add(100020,"WW_327e",card=>card.Power.Trigger=new MultiTrigger(
                new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask((g,c,s,t,k)=>
                    {
                        if(s is Enchantment e && e.Target is Minion body && t?.Id==e[GameTag.TAG_SCRIPT_DATA_NUM_1])
                        {
                            Generic.AddEnchantmentBlock(g,Cards.FromId("WW_327e2"),body,body);
                            e.Remove();
                        }
                    })
                },
                new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask((g,c,s,t,k)=>{if(s is Enchantment e)e.Remove();})
                }));
            Add(100021,"WW_327e2",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(1),Effects.Health_N(2),Effects.TauntEff));
            Add(102724,"DEEP_032",card=>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq,int>{[PlayReq.REQ_TARGET_TO_PLAY]=0,[PlayReq.REQ_MINION_TARGET]=0});
                card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(t is not Minion m)return;
                    var units=new[]{m}.Concat(m.GetAdjacentMinions()).Where(x=>!x.IsDead&&!x.Untouchable).ToArray();
                    foreach(var u in units)g.Facts.Freeze(u,(IPlayable)s);
                    new DamageTask(units.Count(u=>u.IsFrozen),EntityType.HERO).Process(g,c,s,t,k);
                });
            });
            Add(102148,"WW_092",card=>card.Power.PowerTask=new DecisionSpellTask("wild/WW_092/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.BottomDeck,DiscoverEntityAction.Draw,RejectedOfferAction.Destroy)));
            Add(101483,"WW_383",card=>card.Power.PowerTask=new AddEnchantmentTask("WW_383e",EntityType.CONTROLLER));
            Add(103607,"WW_383e",card=>card.Power.Trigger=new Trigger(TriggerType.DRAW)
            {
                TriggerSource=TriggerSource.FRIENDLY,Condition=SelfCondition.IsSpell,
                RemoveAfterTriggered=true,
                SingleTask=new CustomTask((g,c,s,t,k)=>
                {
                    if(t is Spell&&!c.HandZone.IsFull)Generic.Copy(c,s,t,Zone.HAND);
                    if(s is Enchantment e)e.Remove();
                })
            });
            Add(102171,"WW_399",card=>card.Power.DeathrattleTask=new CustomTask((g,c,s,t,k)=>
            {
                var mine=Generic.Draw(c);
                var theirs=Generic.Draw(c.Opponent);
                if(mine?.Zone!=c.HandZone||theirs?.Zone!=c.Opponent.HandZone)return;
                if(mine.Cost<theirs.Cost)BadlandsDestructionRules.DestroyInZone(mine,c.HandZone);
                else if(theirs.Cost<mine.Cost)BadlandsDestructionRules.DestroyInZone(theirs,c.Opponent.HandZone);
            }));
        }
    }
}
