using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    // Start listeners registered here run once per actor per turn at the resumable start tail,
    // after ordinary start effects and before the natural draw.
    internal static class StartOfTurnDecisionRules
    {
        internal const GameTag LastTickTurnTag = (GameTag)34944;
        private static readonly Dictionary<string,SuspendableTask> Recipes=new(StringComparer.Ordinal);
        internal static void Register(string id,SuspendableTask recipe)=>Recipes[id]=recipe;
        internal static bool Run(Controller owner)
        {
            if(Recipes.Count==0)return true;
            var g=owner.Game;
            foreach(var actor in owner.BoardZone.Where(m=>Recipes.ContainsKey(m.Card.Id)&&!m.IsDead&&!m.IsSilenced).OrderBy(m=>m.OrderOfPlay).ToArray()){
                if(actor[LastTickTurnTag]==g.Turn)continue;
                actor[LastTickTurnTag]=g.Turn;
                Recipes[actor.Card.Id].Process(g,owner,actor,null,new TaskStack());
                if(g.Resolution.HasSuspendedEffect)return false;
                g.DeathProcessingAndAuraUpdate();
                if(g.State==State.COMPLETE)return false;
            }
            return true;
        }

        // Enchantments on the player that open a resumable choice at the start of the turn, before the natural draw.
        private static readonly Dictionary<string, SuspendableTask> PlayerOffers = new(StringComparer.Ordinal);
        internal static void RegisterPlayerOffer(string enchantmentId, SuspendableTask offer) => PlayerOffers[enchantmentId] = offer;
        internal static bool OpenPlayerOffers(Controller owner)
        {
            if (PlayerOffers.Count == 0 || owner.AppliedEnchantments == null) return true;
            var g = owner.Game;
            var pending = owner.AppliedEnchantments.Where(e => PlayerOffers.ContainsKey(e.Card.Id)).OrderBy(e => e.OrderOfPlay).ToArray();
            if (pending.Length == 0) return true;
            if (g.Player1.Choice != null || g.Player2.Choice != null) return false;
            foreach (var actor in pending)
            {
                if (owner.AppliedEnchantments == null || !owner.AppliedEnchantments.Contains(actor)) continue;
                IPlayable src = actor.Creator ?? (IPlayable)owner.Hero;
                actor.Remove();
                PlayerOffers[actor.Card.Id].Process(g, owner, src, null, new TaskStack());
                if (g.Resolution.HasSuspendedEffect) return false;
                g.DeathProcessingAndAuraUpdate();
                if (g.State == State.COMPLETE) return false;
            }
            return true;
        }
    }
}
