using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    internal static class CorruptRules
    {
        private static readonly Dictionary<int, string> Upgrades = new Dictionary<int, string>();

        internal static void Declare(Card card, string next) => Upgrades.Add(card.AssetId, next);

        internal static void PlayCommitted(Controller owner, int cost)
        {
            if (cost <= 0) return;
            // Freeze eligibility before any replacement changes the price of another card.
            if (!owner.HandZone.Any(p => Upgrades.ContainsKey(p.Card.AssetId))) return;
            var ready = owner.HandZone.Where(p => Upgrades.ContainsKey(p.Card.AssetId) && p.Cost < cost).ToArray();
            var game = owner.Game;
            foreach (var held in ready)
            {
                if (held.Zone != owner.HandZone) continue;
                var next = Cards.FromId(Upgrades[held.Card.AssetId]);
                bool emitHistory = game.History && game.PowerHistory?.Enabled == true;
                if (emitHistory)
                    game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, held.Id, "", -1, 0,
                        effectIndex: 0, triggerKeyword: 1524));
                var previous = held.Card;
                var before = held as Minion;
                // Hand auras are detached and reapplied by ChangeEntityBlock.
                int atkBase = before?.AuraEffects?.HasSet(GameTag.ATK) == true ? 0 : previous.ATK;
                int healthBase = before?.AuraEffects?.HasSet(GameTag.HEALTH) == true ? 0 : previous.Health;
                int attack = before == null ? 0 : (before._modifiedATK ?? atkBase) - atkBase;
                int health = before == null ? 0 : (before._modifiedHealth ?? healthBase) - healthBase;
                var result = Generic.ChangeEntityBlock(owner, held, next, false);
                if (before != null && result is Weapon weapon)
                {
                    // Felsteel changes CLR type. Keep its buffs on the replacement
                    // actor and carry the Health bonus over as Durability.
                    if (before.AppliedEnchantments != null)
                    {
                        weapon.AppliedEnchantments ??= new List<Enchantment>();
                        foreach (var actor in before.AppliedEnchantments)
                        {
                            actor.RebindCardStateTarget(weapon);
                            if (!weapon.AppliedEnchantments.Contains(actor)) weapon.AppliedEnchantments.Add(actor);
                        }
                    }
                    weapon.NativeTags.Remove(GameTag.HEALTH);
                    weapon.AttackDamage = attack + next.ATK;
                    weapon.Durability = health + next[GameTag.DURABILITY];
                }
                int? postApplyAtk = null;
                int? postApplyHealth = null;
                if (before != null && result is Minion after)
                {
                    // Reapply active hand auras immediately so SET auras (e.g. Crystal Core) zero
                    // local modifiers before we restore non-aura hand buffs and repeat deltas.
                    owner.HandZone.Auras.ForEach(a => a.ApplyImmediately(after));
                    postApplyAtk = after.AttackDamage;
                    postApplyHealth = after.BaseHealth;
                    // The repeating form keeps its printing and gains another +1/+1 each time.
                    // Write local stats relative to the post-transform SET-aura base so external
                    // hand auras are never baked in.
                    bool repeat = previous == next;
                    int afterAtkBase = after.AuraEffects?.HasSet(GameTag.ATK) == true ? 0 : next.ATK;
                    int afterHealthBase = after.AuraEffects?.HasSet(GameTag.HEALTH) == true ? 0 : next.Health;
                    after._modifiedATK = afterAtkBase + attack + (repeat ? 1 : 0);
                    after._modifiedHealth = afterHealthBase + health + (repeat ? 1 : 0);
                }
                if (emitHistory)
                {
                    var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().Last(e => e.Entity.Id == held.Id);
                    change.Entity.Tags[GameTag.COST] = result.Cost;
                    if (result is Weapon equipped)
                    {
                        change.Entity.Tags[GameTag.ATK] = equipped.AttackDamage;
                        change.Entity.Tags[GameTag.DURABILITY] = equipped.Durability;
                    }
                    if (result is Minion body)
                    {
                        change.Entity.Tags[GameTag.ATK] = body.AttackDamage;
                        change.Entity.Tags[GameTag.HEALTH] = body.BaseHealth;
                        if (body.AuraEffects?.HasSet(GameTag.ATK) == true && postApplyAtk.HasValue && body.AttackDamage != postApplyAtk.Value)
                            game.PowerHistory.Add(PowerHistoryBuilder.TagChange(body.Id, GameTag.ATK, body.AttackDamage));
                        if (body.AuraEffects?.HasSet(GameTag.HEALTH) == true && postApplyHealth.HasValue && body.BaseHealth != postApplyHealth.Value)
                            game.PowerHistory.Add(PowerHistoryBuilder.TagChange(body.Id, GameTag.HEALTH, body.BaseHealth));
                    }
                }
                if (emitHistory) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
        }
    }
}
