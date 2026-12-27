using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Identity;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class BadlandsHandCards
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            SabberStoneCore.Model.Zones.HandZone.HandChangedHook = FillMurlocs;
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure(card);
            });
            Add(101476,"WW_379",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>FlintGive((IPlayable)s,c)));
            Add(101478,"WW_379e",card=>
            {
                card.CopyHandTrigger=true;
                card.Power.Trigger=new MultiTrigger(
                    FollowRules.AfterPlay(new CustomTask((g,c,s,t,k)=>
                    {
                        if(s is not Enchantment e)return;
                        var original=e.Creator;
                        e.Remove();
                        if(g.CurrentPlayer==c)FlintGive(original??e,c);
                    })),
                    new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource=TriggerSource.FRIENDLY,
                        SingleTask=FollowRules.Consume
                    });
            });
            Add(100113,"WW_333",card=>card.Power.Trigger=new Trigger(TriggerType.ZONE)
            {
                TriggerSource=TriggerSource.SELF,
                SingleTask=new CustomTask((g,c,s,t,k)=>FillMurlocs(c))
            });
        }

        private static void FlintGive(IPlayable source,Controller c)
        {
            var g=c.Game;
            if(c.HandZone.IsFull)return;
            var options=Cards.RandomPool(g,PoolDestination.Hand,source,c).All.Where(x=>x[QuickdrawRules.Keyword]!=0).Distinct(CardIdentity.Comparer).ToArray();
            // Pre-Wave-12 fallback while Badlands is engine-only (not yet admitted to Wild pool manifest).
            if(options.Length==0&&g.PoolFormat==GenerationFormat.Wild)
                options=Cards.All.Where(x=>x.Collectible&&x.Implemented&&!x.Id.StartsWith("CORE_")&&Cards.IsFormatLegal(x,FormatType.FT_WILD)&&x[QuickdrawRules.Keyword]!=0).Distinct(CardIdentity.Comparer).ToArray();
            if(options.Length==0)return;
            if(options.Length>1)g.OnRandomHappened(true);
            var given=Generic.DrawCard(c,options[g.Random.Next(options.Length)]);
            if(given!=null && given.Zone==c.HandZone)
            {
                CardStateBoundary.EnrollAttachments(given);
                Generic.AddEnchantmentBlock(g,Cards.FromId("WW_379e"),source,given);
            }
        }

        // A hand loses a card before it reaches its destination. Fill only at that native boundary
        // or when Howdyfin itself enters the board, never in a cost/AI query.
        internal static void FillMurlocs(Controller owner)
        {
            if(owner.Game.State!=State.RUNNING || owner.Game.Step<Step.MAIN_BEGIN || owner.HandZone.Count>=3)return;
            var fin=owner.BoardZone.Interactable.FirstOrDefault(m=>m.Card.Id=="WW_333"&&!m.IsSilenced&&!m.IsDead&&!m.ToBeDestroyed);
            if(fin==null)return;
            var pool=Cards.RandomPool(owner.Game,PoolDestination.Hand,fin,owner).All.Where(x=>x.Type==CardType.MINION&&x.IsRace(Race.MURLOC)).ToArray();
            if(pool.Length==0)return;
            for(int i=0;i<3&&owner.HandZone.Count<3;i++)
            {
                int before=owner.HandZone.Count;
                if(pool.Length>1)owner.Game.OnRandomHappened(true);
                Generic.DrawCard(owner,pool[owner.Game.Random.Next(pool.Length)]);
                if(owner.HandZone.Count<=before)break;
            }
        }
    }
}
