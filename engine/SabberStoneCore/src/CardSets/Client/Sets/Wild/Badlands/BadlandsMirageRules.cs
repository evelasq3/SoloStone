using System;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>The durable controller actor references the physical held Mirage. A played copy leaves a placeholder,
    /// then the next own turn transforms that same placeholder into a minion still present in the deck.</summary>
    internal static class BadlandsMirageRules
    {
        private static readonly GameTag[] CopiedKeywords = {
            GameTag.CHARGE, GameTag.RUSH, GameTag.DIVINE_SHIELD, GameTag.WINDFURY,
            GameTag.LIFESTEAL, GameTag.POISONOUS, GameTag.REBORN, GameTag.SPELLPOWER,
            GameTag.CANNOT_ATTACK_HEROES
        };

        private static IPlayable Placeholder(Controller owner,IPlayable source)
        {
            if(owner.HandZone.IsFull)return null;
            var entry=Entity.FromCard(owner,Cards.FromId("WW_337t"),new EntityData{[GameTag.DISPLAYED_CREATOR]=source.Id,[GameTag.CANT_PLAY]=1});
            return Generic.AddHandPhase(owner,entry)?entry:null;
        }
        internal static void Create(Controller owner,IPlayable source)
        {
            var held=Placeholder(owner,source);if(held==null)return;
            Generic.AddEnchantmentBlock(owner.Game,Cards.FromId("WW_337e"),source,owner,held.Id);
        }
        internal static void Tick(Enchantment actor)
        {
            var owner=actor.Controller;
            if(actor.ScriptTag1==0){
                var replacement=Placeholder(owner,actor);if(replacement==null)return;
                actor[GameTag.TAG_SCRIPT_DATA_NUM_1]=replacement.Id;
            }
            if(!owner.Game.IdEntityDic.TryGetValue(actor.ScriptTag1,out var entry)||entry.Zone!=owner.HandZone){actor.Remove();return;}
            var minions=owner.DeckZone.OfType<Minion>().ToArray();
            var chosen=minions.Length==0?null:minions[minions.Length==1?0:owner.Game.Random.Next(minions.Length)];
            if(minions.Length>1)owner.Game.OnRandomHappened(true);
            var card=chosen?.Card??Cards.FromId("WW_337t");
            var next=Generic.ChangeEntityBlock(owner,entry,card,true);
            if(next==null)return;
            if(chosen!=null)CopyDeckMinionState(owner,chosen,next);
            next[GameTag.CANT_PLAY]=chosen==null?1:0;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1]=next.Id;
        }
        private static void CopyDeckMinionState(Controller owner,Minion chosen,IPlayable next)
        {
            if(next is Character nextChar){
                nextChar.AttackDamage=chosen._modifiedATK??chosen.Card.ATK;
                nextChar.BaseHealth=chosen._modifiedHealth??chosen.Card.Health;
                nextChar.Damage=chosen.Damage;
                nextChar.HasStealth=chosen.HasStealth;
                nextChar.IsImmune=chosen.IsImmune;
                nextChar.HasTaunt=chosen.HasTaunt;
                nextChar.CantBeTargetedBySpells=chosen.CantBeTargetedBySpells;
                nextChar._modifiedStealth=chosen._modifiedStealth;
                nextChar._modifiedImmune=chosen._modifiedImmune;
                nextChar._modifiedTaunt=chosen._modifiedTaunt;
                nextChar._modifiedCantBeTargetedBySpells=chosen._modifiedCantBeTargetedBySpells;
            }
            if(next is Playable costNext){
                CostRules.ClearScalarAuraMemory(costNext);
                if(!CostRules.HasManaNumbers(chosen)&&CostRules.CopyableScalar(chosen) is int cost)
                    costNext.SetCostValue(cost,persistent:false);
                costNext._explicitCost=chosen._explicitCost;
            }
            DarkGifts.CopyKeywords(chosen,next);
            BonusEffects.CopyState(chosen,next);
            foreach(var tag in CopiedKeywords){
                int val=chosen.GetNativeGameTag(tag);
                if(val!=0||(next.NativeTags.TryGetValue(tag,out int prev)&&prev!=0))next[tag]=val;
            }
            if(chosen.AppliedEnchantments!=null){
                foreach(var e in chosen.AppliedEnchantments){
                    if(DormantRules.IsHelper(e)||e.Card.Id=="GBL_999e")continue;
                    if(EscrowRules.RetainActor(e.Card))continue;
                    if(e.Creator?.OngoingEffect is HandAdjacencyCostAura adjacency&&adjacency.OwnsPresentation(e))continue;
                    var instance=Enchantment.CopyAttachment(owner,e.Creator,next,e);
                    if(e.NativeTags.ContainsKey(GameTag.TAG_SCRIPT_DATA_NUM_1)){
                        instance[GameTag.TAG_SCRIPT_DATA_NUM_1]=e[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if(e.NativeTags.ContainsKey(GameTag.TAG_SCRIPT_DATA_NUM_2))
                            instance[GameTag.TAG_SCRIPT_DATA_NUM_2]=e[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    }
                    instance.CapturedCard=e.CapturedCard;
                    PayloadRules.CopyState(e,instance);
                    HandTimelineRules.CopyFire(e,instance);
                    if(e.Card.CopyHandTrigger)
                        foreach(var tag in new[]{GameTag.TAG_SCRIPT_DATA_NUM_1,GameTag.TAG_SCRIPT_DATA_NUM_2,PayloadRules.Generation})instance[tag]=e[tag];
                    foreach(var tag in e.NativeTags)
                        if(DiscoverRealRules.IsInternalTag(tag.Key))instance[tag.Key]=tag.Value;
                    if(e.IsOneTurnActive&&e.Card.Id!="JAIL_907e02")instance.ExpireAtEndOfTurn();
                }
            }
            CostRules.CopyState(chosen,(Playable)next);
            CostRules.CopyMemory(chosen,next);
            LifecycleRules.CopyState(chosen,next);
            ObjectiveRules.CopyComposition(chosen,next);
            PayloadRules.CopyState(chosen,next,true);
            PrepareRules.CopyState(chosen,next);
            if(chosen.Card.HandProgress!=null)HandProgressRules.CopyState(chosen,next);
            owner.Game.AuraUpdate();
        }
        internal static void AfterPlay(Enchantment actor,IPlayable played)
        {
            if(played?.Id!=actor.ScriptTag1)return;
            var next=Placeholder(actor.Controller,actor);
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1]=next?.Id??0;
        }
    }
}
