using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansAlgalon
    {
        private const GameTag PeekDisplay=(GameTag)33763;
        internal static bool IsInternalTag(GameTag tag)=>tag==PeekDisplay;
        private static readonly SuspendableTask Vision=StateTaskList.Suspendable("wild/TTN_717t/v1",
            new DiscoverThenContinueTask(Offers,PrepareOffer),new CustomTask(Resolve));

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power=null)=>register(dbf,id,c=>{
                c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;c.Power=power??new Power();
            });
            Add(97617,"TTN_717",new Power{PowerTask=new CustomTask(Replace)});
            register(100045,"TTN_717t",c=>{
                c.Implemented=true;c.ExcludeFromLegacyRandomPools=true;c.Power=new Power{PowerTask=Vision};
                c.PlayAvailabilityPredicate+=(owner,card)=>!owner.Opponent.DeckZone.IsEmpty;
            });
            Add(105643,"TTN_717t2");Add(105644,"TTN_717t3");
        }
        private static void Replace(Game g,Controller c,IEntity source,IPlayable target,TaskStack stack)
            =>new ReplaceHeroPower(Cards.FromId("TTN_717t")).Process(g,c,source,target,stack);
        private static Card[] Offers(Game g,Controller owner,IEntity source,TaskStack stack)
        {
            var top=owner.Opponent.DeckZone.TopCard;
            stack.Number=top?.Id??0;
            if(top==null)return Array.Empty<Card>();
            // The display's private owner marker is present in its first FULL. Never put the
            // real opponent deck entity id or its CardId on the public hero power.
            var display=Entity.FromCard(owner,top.Card,new EntityData{
                [GameTag.CREATOR]=source.Id,
                [Generic.PrivateDecisionOfferTag]=owner.PlayerId,[PeekDisplay]=1
            },zone:owner.SetasideZone);
            return new[]{Cards.FromId("TTN_717t2"),Cards.FromId("TTN_717t3")};
        }
        private static void PrepareOffer(IEntity source,IPlayable offer)
        {
            var owner=source.Controller;
            var display=owner.SetasideZone.Single(e=>e[PeekDisplay]==1&&e[GameTag.CREATOR]==source.Id);
            offer[Generic.PrivateDecisionOfferTag]=owner.PlayerId;
            // Only private choice actors carry the text reference; public sources do not.
            offer[GameTag.TAG_SCRIPT_DATA_NUM_1]=display.Id;
        }
        private static void Resolve(Game g,Controller owner,IEntity source,IPlayable target,TaskStack stack)
        {
            var pick=stack.Playables?.LastOrDefault();
            if(pick?.Card.Id=="TTN_717t3"&&owner.Opponent.DeckZone.TopCard?.Id==stack.Number)
            {
                var deck=owner.Opponent.DeckZone;
                deck.Add(deck.Remove(deck.TopCard),0);
            }
            foreach(var actor in owner.SetasideZone.Where(e=>e[GameTag.CREATOR]==source.Id
                &&e[Generic.PrivateDecisionOfferTag]==owner.PlayerId).ToArray())
            {
                owner.SetasideZone.Remove(actor);actor[GameTag.ZONE]=(int)Zone.REMOVEDFROMGAME;
            }
        }
    }
}
