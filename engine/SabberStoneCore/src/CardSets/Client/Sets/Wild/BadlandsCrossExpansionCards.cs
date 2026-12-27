using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // Integrate only after the common alternate Magnetic host predicate and destruction helper land.
    internal static class BadlandsCrossExpansionCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            register(104524,"DEEP_015",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power {PowerTask=new MagneticTask(Race.UNDEAD)};
            });
            register(104525,"DEEP_015e",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power {Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0),
                    new Effect(GameTag.REBORN,EffectOperator.SET,1)){UseScriptTag=true}};
            });
            register(101367,"WW_372",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                card.Power=new Power {PowerTask=new AddCardTo("WW_372t",EntityType.OP_DECK,3)};
            });
            register(102028,"WW_372t",card=>{
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;
                var effect=new CustomTask((g,c,s,t,stack)=>{
                    IPlayable Pick(IPlayable[] items){
                        if(items.Length==0)return null;
                        if(items.Length>1)g.OnRandomHappened(true);
                        return items[items.Length==1?0:g.Random.Next(items.Length)];
                    }
                    var hand=Pick(c.HandZone.Where(x=>x.Card.Id!="WW_372t").ToArray());
                    var deck=Pick(c.DeckZone.Where(x=>x.Card.Id!="WW_372t").ToArray());
                    // untouchable-ok: T.N.T. destroys Locations as well as live non-Untouchable minions
                    var board=Pick(Enumerable.Range(0,c.BoardZone.SlotCount).Select(c.BoardZone.GetSlot)
                        .Where(x=>x!=null && (x is not Minion m || !m.Untouchable&&!m.IsDead)).ToArray());
                    var targets=new[]{hand,deck,board}.Where(x=>x!=null).Select(x=>(Card:x,Zone:x.Zone)).ToArray();
                    if(g.History&&targets.Length>0)g.PowerHistory.TargetRange(targets.Select(x=>x.Card.Id));
                    foreach(var victim in targets)BadlandsDestructionRules.DestroyInZone(victim.Card,victim.Zone);
                    g.DeathProcessingAndAuraUpdate();
                });
                card.Power=new Power {PowerTask=effect,TopdeckTask=ComplexTask.DrawAfter(effect)};
            });
        }
    }
}
