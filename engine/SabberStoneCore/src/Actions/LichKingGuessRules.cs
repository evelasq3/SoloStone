using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>Suspicious Peddler retains its original offers and lets the opposing player guess next turn.
    /// The actual picked identity is private payload state; it is never included in the opponent's offers.</summary>
    internal static class LichKingGuessRules
    {
        private const int Peddler = 647044;
        internal static void Register() => _ = Guess;
        internal static Card[] Offer(Game g,Controller owner,IEntity source,TaskStack stack)
            => OfferFromPool(g, owner, source, stack,
                Cards.RandomPool(g,PoolDestination.Hand,source,owner).All
                    .Where(card=>card.Cost==1&&(card.Class==owner.HeroClass||card.Class==CardClass.NEUTRAL)).ToArray());

        internal static Card[] OfferFromPool(Game g, Controller owner, IEntity source, TaskStack stack, Card[] pool)
        {
            var offers=DiscoverTask.GetChoices(new[]{pool},3,g.Random);
            int group=0;
            foreach(var card in offers){
                var data=PayloadRules.StoreCard(owner,Peddler,card,0);
                if(group==0)group=data.Id;
                data[PayloadRules.Generation]=group;
                data[PayloadRules.Link]=source.Id;
            }
            stack.Number=group;
            return offers;
        }

        internal static void Pick(Game g,Controller owner,IEntity source,IPlayable target,TaskStack stack)
        {
            var chosen=stack.Playables?.LastOrDefault();
            var entries=PayloadRules.Entries(owner,Peddler).Where(e=>e[PayloadRules.Generation]==stack.Number).ToArray();
            if(chosen==null){foreach(var data in entries)PayloadRules.Remove(data);return;}
            foreach(var data in entries)
                if(data.Card.IsSameCardAs(chosen.Card))data[PayloadRules.Value]=1;
            if(!owner.HandZone.IsFull){
                Generic.RemoveFromZone(owner,chosen);
                Generic.AddHandPhase(owner,chosen);
            }
        }

        private static readonly SuspendableTask Guess=StateTaskList.Suspendable("client/NX2_044/guess/v1",
            new DiscoverThenContinueTask((g,c,s,k)=>{
                var entries=PayloadRules.Entries(c.Opponent,Peddler).Where(e=>e[PayloadRules.Generation]==k.Number).ToArray();
                k.Number1=entries.Length;
                return entries.Where(e=>!(e is Unknown)).Select(e=>e.Card).ToArray();
            }),new CustomTask((g,c,s,t,k)=>{
                var entries=PayloadRules.Entries(c.Opponent,Peddler).Where(e=>e[PayloadRules.Generation]==k.Number).ToArray();
                var guess=k.Playables?.LastOrDefault();
                bool correct=guess!=null&&(g.HistoryFacts.IsProjected
                    ? k.Number1>0&&g.Random.Next(k.Number1)==0
                    : entries.Any(e=>e[PayloadRules.Value]==1&&e.Card.IsSameCardAs(guess.Card)));
                foreach(var data in entries)PayloadRules.Remove(data);
                if(correct&&!c.HandZone.IsFull){
                    Generic.RemoveFromZone(c,guess);
                    guess[PayloadRules.CopySourceController] = c.Opponent.PlayerId;
                    Generic.AddHandPhase(c,guess);
                }
            }));

        internal static bool OpenNext(Controller guesser)
        {
            while(true){
                var entries=PayloadRules.Entries(guesser.Opponent,Peddler);
                var head=entries.FirstOrDefault(e=>e[PayloadRules.Value]==1);
                if(head==null)return false;
                var g=guesser.Game;
                if(!g.IdEntityDic.TryGetValue(head[PayloadRules.Link],out var source))source=guesser.Hero;
                Guess.Process(g,guesser,source,null,new TaskStack{Number=head[PayloadRules.Generation]});
                if(g.Resolution.HasSuspendedEffect)return true;
                if(PayloadRules.Entries(guesser.Opponent,Peddler).Any(e=>e.Id==head.Id))return false;
            }
        }
    }
}
