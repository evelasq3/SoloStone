using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Temporary weapon escrow preserves the original weapon, payloads, wear and attachments.</summary>
    public static class WeaponBorrowRules
    {
        public const int SkulkerKey = 102250;
        internal const GameTag BindingState = (GameTag)34943;
        private const int AuraFlag = 1, TriggerFlag = 2;

        public static bool IsPublicBorrowedWeapon(IPlayable entity) =>
            entity != null
            && PayloadRules.IsStored(entity)
            && entity[PayloadRules.Key] == SkulkerKey
            && (entity[PayloadRules.Policy] & (int)PayloadPolicy.ShowAll) != 0;

        internal static void SuspendBindings(IPlayable entity)
        {
            var trigger = entity.ActivatedTrigger;
            var aura = entity.OngoingEffect;
            int state = (aura != null ? AuraFlag : 0)
                | (trigger != null ? TriggerFlag | ((int)trigger.TriggerActivation << 2) : 0);
            if (state != 0) entity[BindingState] = state;
            trigger?.Remove();
            if (entity is Enchantment actor) actor.SuspendAuraForWeaponStorage();
            else aura?.Remove();
        }

        internal static void ResumeBindings(IPlayable entity)
        {
            int state = entity[BindingState];
            entity.NativeTags.Remove(BindingState);
            if ((state & AuraFlag) != 0) entity.Power?.Aura?.Activate(entity);
            if ((state & TriggerFlag) != 0)
            {
                var trigger = entity.Power?.Trigger;
                if (trigger != null) trigger.Activate(entity, (TriggerActivation)(state >> 2));
                else if (entity is Enchantment && entity.Power?.Enchant?.RemoveWhenPlayed == true)
                    SabberStoneCore.Enchants.Enchant.RemoveWhenPlayedTrigger.Activate(entity);
            }
        }

        internal static void Borrow(IPlayable host)
        {
            var weapon = host.Controller.Hero.Weapon;
            if (weapon == null) return;
            int attack = weapon.AttackDamage;
            int durability = weapon.Durability;
            if (host.Controller.Hero.DetachBorrowedWeapon() != weapon) return;
            if (weapon.Zone != null) weapon.Zone.Remove(weapon);
            PayloadRules.Retain(host, SkulkerKey, weapon);
            // The weapon was publicly equipped; its identity may be referenced by the host's enchantment.
            weapon[PayloadRules.Policy] = (int)PayloadPolicy.ShowAll;
            weapon.Controller.SetasideZone.Add(weapon);
            Generic.AddEnchantmentBlock(host.Game, Cards.FromId("DEEP_012e"), host, host,
                num1: attack, num2: durability, entityId: weapon.Id);
        }

        internal static void Return(IEntity host)
        {
            var weapon = PayloadRules.Entries(host, SkulkerKey).OfType<Weapon>().SingleOrDefault();
            if (weapon == null || weapon.Zone != weapon.Controller.SetasideZone) return;
            // Ownership belongs to the captured original, even if the bearer changed hands on the board.
            var owner = weapon.Controller;
            weapon.Zone.Remove(weapon);
            weapon.NativeTags.Remove(PayloadRules.Owner);
            weapon.NativeTags.Remove(PayloadRules.Key);
            weapon.NativeTags.Remove(PayloadRules.Policy);
            weapon.NativeTags.Remove(PayloadRules.Stored);
            if (owner.Game.History) owner.Game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(weapon));
            owner.Hero.RestoreBorrowedWeapon(weapon);
        }
    }
}
