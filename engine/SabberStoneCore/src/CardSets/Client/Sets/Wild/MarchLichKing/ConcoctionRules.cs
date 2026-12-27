using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Only the five printed unmixed ingredients combine. A mixed Concoction cannot be a third ingredient.</summary>
    internal static class ConcoctionRules
    {
        internal static readonly string[] Ingredients = { "RLK_570t1", "RLK_570t2", "RLK_570t3", "RLK_570t4", "RLK_570t5" };
        private static readonly string[,] Mixtures = {
            {"RLK_570t1t4","RLK_570t1t2","RLK_570t1t3","RLK_570t1t1","RLK_570tt1"},
            {null,"RLK_570t2t2","RLK_570t2t1","RLK_570t4t1","RLK_570tt4"},
            {null,null,"RLK_570t3t","RLK_570t4t2","RLK_570tt2"},
            {null,null,null,"RLK_570t4t3","RLK_570tt3"},
            {null,null,null,null,"RLK_570tt5"}
        };
        internal static int Ingredient(Card card) => Array.IndexOf(Ingredients,card.Id);
        internal static bool IsPotion(Card card) => Ingredient(card)>=0 || Mixtures.Cast<string>().Contains(card.Id);

        internal static void CombineHeld(Controller owner)
        {
            var hand=owner.HandZone;
            if(hand.CardStateDeferred)return;
            while(true)
            {
                var pair=hand.Where(e=>Ingredient(e.Card)>=0).Take(2).ToArray();
                if(pair.Length<2)return;
                int i=Ingredient(pair[0].Card),j=Ingredient(pair[1].Card);
                var mixed=Cards.FromId(Mixtures[Math.Min(i,j),Math.Max(i,j)]);
                if(mixed==null || !mixed.Implemented)return;
                using(hand.BeginCardStateMutation())
                {
                    var game=owner.Game;
                    if(game.History)game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER,pair[0].Id,"",-1,0));
                    try
                    {
                        int position=pair[0].ZonePosition;
                        int creator=pair[0].Id;
                        QuestRules.RetireHiddenHandCard(pair[0]);
                        QuestRules.RetireHiddenHandCard(pair[1]);
                        var result=Entity.FromCard(owner,mixed,new EntityData {
                            [GameTag.ZONE]=(int)Zone.HAND,[GameTag.CREATOR]=creator,[GameTag.DISPLAYED_CREATOR]=creator
                        });
                        hand.Add(result,position);
                    }
                    finally {if(game.History)game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());}
                }
            }
        }
    }
}
