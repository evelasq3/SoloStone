using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Actions
{
    public static class SpellDamageRules
    {
        internal const GameTag DoubleSpellDamageToMinions = (GameTag)31372;
        internal const GameTag DoubleSpellDamageBonus = (GameTag)31377;

        // Mo'arg Artificer (BT_733): all minions take double damage from spells — one doubling per
        // interactable Mo'arg Artificer on either board, after the Spell Damage bonus and before
        // Lifesteal (Character.TakeDamage calls this before the damage facts are recorded). Heroes are
        // unaffected; dead, dormant and silenced bodies never feed the count.
        internal static int CountMoargArtificers(Game game) =>
            game.Player1.BoardZone.CountInteractable(IsMoargArtificer)
            + game.Player2.BoardZone.CountInteractable(IsMoargArtificer);

        private static bool IsMoargArtificer(Minion minion) =>
            !minion.IsDead && !minion.IsSilenced && minion.Card[DoubleSpellDamageToMinions] != 0;

        internal static int CountSpellDamageDoublers(Controller owner) =>
            owner == null ? 0 : owner.BoardZone.CountInteractable(IsSpellDamageDoubler);

        private static bool IsSpellDamageDoubler(Minion minion) =>
            !minion.IsDead && !minion.IsSilenced && minion.Card[DoubleSpellDamageBonus] != 0;

        public static bool PreventsHealing(ICharacter target) => target is Hero
            && (target.Controller.Opponent.AppliedEnchantments?.Any(e => e.Card.Id == "TLC_250e") ?? false);

        private static readonly System.Collections.Generic.Dictionary<int, (int School, int Bonus)> MinionSchoolBonuses =
            new System.Collections.Generic.Dictionary<int, (int School, int Bonus)>();

        /// <summary>Registers a minion card that grants school-specific Spell Damage while interactable and unsilenced.</summary>
        public static void DeclareMinionSchoolSpellPower(Card minion, int spellSchool, int bonus)
        {
            if (minion == null) throw new System.ArgumentNullException(nameof(minion));
            MinionSchoolBonuses[minion.AssetId] = (spellSchool, bonus);
        }

        private static int MinionSchoolSpellPower(Controller controller, int spellSchool)
        {
            if (controller == null || spellSchool <= 0 || MinionSchoolBonuses.Count == 0) return 0;
            int total = 0;
            foreach (var m in controller.BoardZone.Interactable)
                if (!m.IsDead && !m.IsSilenced && MinionSchoolBonuses.TryGetValue(m.Card.AssetId, out var entry) && entry.School == spellSchool)
                    total = DamageArithmetic.Add(total, entry.Bonus);
            return total;
        }

        private static readonly System.Collections.Generic.Dictionary<int, (int School, int Bonus)> SchoolBonuses =
            new System.Collections.Generic.Dictionary<int, (int School, int Bonus)>();

        public static void DeclareSchoolSpellPower(Card playerEnchantment, int spellSchool, int bonus) =>
            SchoolBonuses[playerEnchantment.AssetId] = (spellSchool, bonus);

        private static int SchoolBonus(Spell spell)
        {
            if (SchoolBonuses.Count == 0 || spell?.Controller?.AppliedEnchantments == null) return 0;
            int school = spell.Card[GameTag.SPELL_SCHOOL];
            if (school <= 0) return 0;
            int total = 0;
            foreach (var e in spell.Controller.AppliedEnchantments)
                if (SchoolBonuses.TryGetValue(e.Card.AssetId, out var entry) && entry.School == school)
                    total += entry.Bonus;
            return total;
        }

        public static int Bonus(IPlayable source)
        {
            if (source is Spell spell)
            {
                int school = spell.Card[GameTag.SPELL_SCHOOL];
                int schoolBonus = school > 0
                    ? DamageArithmetic.Add(
                        DamageArithmetic.Add(
                            CardSets.Client.WildEffectHooks.SchoolSpellPower?.Invoke(source.Controller, school) ?? 0,
                            MinionSchoolSpellPower(source.Controller, school)),
                        SchoolBonus(spell))
                    : 0;
                int basePower = DamageArithmetic.Add(DamageArithmetic.Add(source.Controller.CurrentSpellPower, schoolBonus), source[GameTag.SPELLPOWER]);
                return DamageArithmetic.Double(basePower, (spell.ReceveivesDoubleSpellDamage ? 1 : 0) + CountSpellDamageDoublers(source.Controller));
            }
            return source.Controller.CurrentSpellPower;
        }
        public static int Amount(IPlayable source, int amount) => DamageArithmetic.Double(DamageArithmetic.Add(amount, Bonus(source)),
            source.Controller.ControllerAuraEffects[GameTag.SPELLPOWER_DOUBLE]);

        internal static int SifDisplay(IPlayable p) =>
            1 + p.Game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed && f.SpellSchool > 0)
                .Select(f => f.SpellSchool).Distinct().Count();
    }
}
