using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansClassWaveC
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> cfg)=>register(dbf,id,c=>{c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;cfg(c);});
            Add(97736,"TTN_726",c=>{c.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0}});c.Power=new Power{PowerTask=new CustomTask((g,p,s,t,st)=>{
                var enchant=Enchantment.GetInstance(p,(IPlayable)s,p,Cards.FromId("TTN_726e"));enchant.ExpireAtEndOfTurn();
                new DamageTask(1,EntityType.TARGET,true).Process(g,p,s,t,st);
            })};});
            Add(97734,"TTN_726e",c=>c.Power=new Power{RetainEnchantmentActor=true});
            Add(97061,"TTN_811",c=>c.Power=new Power{PowerTask=new CustomTask((g,p,s,t,st)=>Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_811e"),(IPlayable)s,p))});
            Add(100872,"TTN_811e",c=>c.Power=new Power{RetainEnchantmentActor=true});
            Add(103828,"TTN_811e1",c=>c.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0)){UseScriptTag=true,IsOneTurnEffect=true}});
            Add(101493,"YOG_300",c=>c.Power=new Power{PowerTask=new CustomTask((g,p,s,t,st)=>Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_300e"),(IPlayable)s,p))});
            Add(101496,"YOG_300e",c=>c.Power=new Power{RetainEnchantmentActor=true});
            Add(97318,"TTN_923",c=>c.Power=new Power{PowerTask=new MagneticTask(),Trigger=TriggerLibrary.OneTurnStealth});
            Add(98179,"TTN_923e",c=>c.Power=new Power{Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0),Effects.StealthEff){UseScriptTag=true},
                Trigger=new Trigger(TriggerType.TURN_START){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask((g,p,s,t,st)=>{
                    if(s is Enchantment e&&e.Target is Minion m) m.HasStealth=false;
                }),RemoveAfterTriggered=true}});
        }
    }
}
