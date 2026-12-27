using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Additional targets belong to one paid cast. Entity tags retain pending target IDs across choices,
    /// snapshots and clones; no repeated cast, paid action, Overload or on-cast trigger is produced.</summary>
    internal static class ConductivityRules
    {
        internal const GameTag Left=(GameTag)32124, Right=(GameTag)32125, Active=(GameTag)32126, Mode=(GameTag)32127;
        internal static bool Consume(Controller owner)
        {
            var effect=owner.AppliedEnchantments?.FirstOrDefault(e=>e.Card.Id=="YOG_522e");
            if(effect==null)return false;effect.Remove();return true;
        }
        internal static void Capture(Spell spell,ICharacter target,int choice)
        {
            if(!(target is Minion m)||m.Zone!=m.Controller.BoardZone)return;
            var board=m.Controller.BoardZone.Interactable.ToArray();
            int index=System.Array.IndexOf(board,m);if(index<0)return;
            var profile=Generic.SpellTargetingProfile(spell,choice);
            bool Valid(ICharacter candidate)=>profile.ValidPlayTargets.Any(p=>p.Id==candidate.Id&&profile.IsValidPlayTarget(p));
            if(index>0&&Valid(board[index-1]))spell[Left]=board[index-1].Id;
            if(index+1<board.Length&&Valid(board[index+1]))spell[Right]=board[index+1].Id;
            if(spell[Left]!=0||spell[Right]!=0)
                spell[Mode]=(Generic.UsesChooseBoth(spell)?1:0)|(spell.Combo&&spell.Controller.IsComboActive?2:0);
        }
        internal static int ResumeTarget(Spell spell,int primary)=>spell[Active]>0?spell[Active]:primary;
        internal static bool ResolveExtras(Controller owner,Spell spell,int primary,int choice)
        {
            if(spell[Left]==0&&spell[Right]==0&&spell[Active]==0)return true;
            var game=owner.Game;
            if(spell[Active]>0)spell.NativeTags.Remove(Active);
            foreach(var slot in new[]{Left,Right})
            {
                int id=spell[slot];spell.NativeTags.Remove(slot);
                if(id==0||game.State==State.COMPLETE)continue;
                game.DeathProcessingAndAuraUpdate();
                if(!game.IdEntityDic.TryGetValue(id,out var entity)||!(entity is Minion target)||target.IsDead||target.Zone!=target.Controller.BoardZone)continue;
                spell[Active]=id;
                game.SpellCompletion.ThroughPower=true; // native DecisionSpellTask must suspend for additional targets too
                game.CurrentEventData=new EventMetaData(spell,target);
                using(game.Facts.SpellOption(spell))
                {
                    var action=(spell[Mode]&2)!=0?PowerActivation.COMBO:PowerActivation.POWER;
                    if(spell.ChooseOne&&(spell[Mode]&1)!=0&&
                        spell.Card.Id!="EX1_165"&&spell.Card.Id!="BRM_010"&&spell.Card.Id!="AT_042"&&
                        spell.Card.Id!="UNG_101"&&spell.Card.Id!="ICC_051"&&spell.Card.Id!="ICC_047")
                    {
                        foreach(var option in spell.ChooseOnePlayables)option.ActivateTask(action,target,choice,spell);
                    }
                    else if(spell.ChooseOne&&(spell[Mode]&1)==0&&choice>0)
                        spell.ChooseOnePlayables[choice-1].ActivateTask(action,target,choice,spell);
                    else spell.ActivateTask(action,target,choice);
                    game.ProcessTasks();
                }
                if(Generic.SpellBodyPending(game))return false;
                Generic.CloseDecisionSpellPower(game);
                spell.NativeTags.Remove(Active);
            }
            spell.NativeTags.Remove(Mode);
            game.CurrentEventData=new EventMetaData(spell,primary==0?null:game.IdEntityDic[primary]);
            return true;
        }
    }
}
