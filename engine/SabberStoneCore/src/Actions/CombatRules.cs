using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    public static class CombatRules
    {
        public const GameTag BonusRace = (GameTag)31360;
        public const GameTag BonusAmount = (GameTag)31361;
        public const GameTag DoubleRace = (GameTag)31362;
        public const GameTag OwnerTurnOnly = (GameTag)31364;
        public const GameTag IgnoreTauntAura = (GameTag)31365;
        public const GameTag Cleave = (GameTag)31366;
        public const GameTag ReplaceHeroDamage = (GameTag)31367;
        internal const GameTag DeathPasses = (GameTag)31368;
        internal const GameTag PreparationDepth = (GameTag)31369;
        public const GameTag HalveHeroDamage = (GameTag)31370;
        internal const GameTag PreventHeroDamage = (GameTag)31371;
        internal const GameTag AttackEntryDepth = (GameTag)31373;
        public const GameTag DoubleHeroDamage = (GameTag)31374;
        public const GameTag SecretTriggeredCount = (GameTag)31375;
        internal const GameTag HeroDamageRedirectGuard = (GameTag)31376;
        // 31377 is SpellDamageRules.DoubleSpellDamageBonus.
        public const GameTag ScratchTag1 = (GameTag)31379;
        public const GameTag ScratchTag2 = (GameTag)31380;
        public const GameTag ScratchTag3 = (GameTag)31381;
        public const GameTag ScratchTag4 = (GameTag)31382;
        public const GameTag ScratchTag5 = (GameTag)31383;
        private const GameTag RedirectingHeroDamage = (GameTag)31384;
        // Unnamed client tag. The card data puts it on Fyrakk the Blazing, Captain Crowley, Tortolla, The Great Dracorex, Razidir and
        // some spells and locations; its meaning is unknown and it is not fire immunity, so no rule reads it. Silence still clears it.
        public const GameTag Tag4128 = (GameTag)4128;
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31360 && (int)tag <= (int)RedirectingHeroDamage;

        private static readonly CardDefinitionSet NoOutgoingAttackDamage = new CardDefinitionSet();
        private static readonly CardDefinitionSet BrawlWinners = new CardDefinitionSet();
        private static readonly Dictionary<int, int> HeroExtraDamageSources = new Dictionary<int, int>();
        private static readonly CardDefinitionSet HeroDamageRedirectEnchantments = new CardDefinitionSet();

        public static void DeclareHeroExtraDamage(Card minionCard, int amount)
        {
            if (minionCard == null || amount <= 0) throw new ArgumentException(nameof(minionCard));
            HeroExtraDamageSources[minionCard.AssetId] = amount;
        }

        internal static int ExtraHeroDamage(Hero hero)
        {
            if (hero == null || HeroExtraDamageSources.Count == 0) return 0;
            int total = 0;
            var game = hero.Game;
            for (int side = 0; side < 2; side++)
            {
                var board = (side == 0 ? game.Player1 : game.Player2).BoardZone;
                foreach (var minion in board.Interactable)
                    if (!minion.IsSilenced && !minion.IsDead && !minion.ToBeDestroyed
                        && HeroExtraDamageSources.TryGetValue(minion.Card.AssetId, out int bonus))
                        total += bonus;
            }
            return total;
        }

        public static void DeclareHeroDamageRedirectToOpponentHero(Card playerEnchantment)
        {
            if (playerEnchantment == null) throw new ArgumentNullException(nameof(playerEnchantment));
            HeroDamageRedirectEnchantments.Add(playerEnchantment);
        }

        internal static bool HasHeroDamageRedirect(Hero hero) =>
            hero != null && !HeroDamageRedirectEnchantments.IsEmpty
            && hero.Game.CurrentPlayer == hero.Controller
            && hero.Controller.AppliedEnchantments?.Any(e => HeroDamageRedirectEnchantments.Includes(e.Card)) == true;
        private static readonly CardDefinitionSet FreezeLockEnchantments = new CardDefinitionSet();
        internal static void DeclareFreezeLockEnchantment(Card enchantment) => FreezeLockEnchantments.Add(enchantment);
        internal static bool IsFreezeLocked(Minion minion) => !FreezeLockEnchantments.IsEmpty
            && minion?.AppliedEnchantments != null && minion.AppliedEnchantments.Any(e => FreezeLockEnchantments.Includes(e.Card));
        private static readonly CardDefinitionSet TradeUpgrades = new CardDefinitionSet();
        private static readonly Dictionary<string, Action<Game, Controller, Minion, int>> ArmorGainMinions =
            new Dictionary<string, Action<Game, Controller, Minion, int>>(StringComparer.Ordinal);
        private static readonly Dictionary<int, int> MinionDamageMultipliers = new Dictionary<int, int>();
        private static readonly CardDefinitionSet HeroDamageRedirectors = new CardDefinitionSet();
        private static readonly Dictionary<int, Func<Weapon, bool>> WeaponDurabilityGuards = new Dictionary<int, Func<Weapon, bool>>();

        public static void DeclareWeaponKeepsDurability(Card card, Func<Weapon, bool> predicate) => WeaponDurabilityGuards[card.AssetId] = predicate;
        internal static bool WeaponKeepsDurability(Weapon weapon) =>
            weapon != null && WeaponDurabilityGuards.TryGetValue(weapon.Card.AssetId, out var guard) && guard(weapon);

        public static void DeclareMinionDamageMultiplier(Card card, int factor) => MinionDamageMultipliers[card.AssetId] = factor;
        internal static int MinionDamageMultiplier(IPlayable source) =>
            source is Minion minion && !minion.IsSilenced && MinionDamageMultipliers.TryGetValue(minion.Card.AssetId, out int factor) ? factor : 1;

        public static void DeclareHeroDamageRedirect(Card card) => HeroDamageRedirectors.Add(card);
        internal static bool RedirectHeroDamage(Hero hero, IPlayable source, int damage, bool fatigue)
        {
            if (hero == null || damage <= 0 || HeroDamageRedirectors.IsEmpty || hero[RedirectingHeroDamage] != 0) return false;
            var owner = hero.Controller;
            var game = hero.Game;
            if (game.CurrentPlayer != owner) return false;
            if (!owner.BoardZone.AnyInteractable(m => !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed && HeroDamageRedirectors.Includes(m.Card)))
                return false;
            var enemies = new List<ICharacter>();
            if (!owner.Opponent.Hero.IsDead && !owner.Opponent.Hero.ToBeDestroyed) enemies.Add(owner.Opponent.Hero);
            foreach (var m in owner.Opponent.BoardZone.Interactable)
                if (!m.IsDead && !m.ToBeDestroyed) enemies.Add(m);
            if (enemies.Count == 0) return true;
            var chosen = enemies[game.Random.Next(enemies.Count)];
            hero[RedirectingHeroDamage] = 1;
            try
            {
                chosen.TakeDamage(source ?? hero, damage, fatigue: fatigue, outgoingApplied: true);
            }
            finally { hero[RedirectingHeroDamage] = 0; }
            return true;
        }

        public static void RegisterTradeUpgrade(Card card) => TradeUpgrades.Add(card);

        internal static void OnCardTraded(IPlayable source)
        {
            if (source == null || TradeUpgrades.IsEmpty || !TradeUpgrades.Includes(source.Card)) return;
            int current = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (current <= 0) current = Math.Max(1, source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            source[GameTag.TAG_SCRIPT_DATA_NUM_1] = current + 1;
        }

        public static void RegisterArmorGainMinion(Card card, Action<Game, Controller, Minion, int> effect)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (effect == null) throw new ArgumentNullException(nameof(effect));
            if (effect.Target != null)
                throw new ArgumentException("Armor gain minion effects must be pure static methods.", nameof(effect));
            ArmorGainMinions[card.Id] = effect;
        }

        internal static Func<ICharacter, bool, bool> ReplaceAttackHook;
        internal static void PreventOutgoingAttackDamage(Card card) => NoOutgoingAttackDamage.Add(card);
        internal static int OutgoingAttackDamage(ICharacter source) =>
            !NoOutgoingAttackDamage.IsEmpty && source is Minion minion
                && NoOutgoingAttackDamage.Includes(minion.Card) && !minion.IsSilenced ? 0 : source.AttackDamage;

        internal static void AlwaysWinsBrawl(Card card) => BrawlWinners.Add(card);
        internal static Minion BrawlSurvivor(Game game, IReadOnlyList<Minion> candidates)
        {
            if (!BrawlWinners.IsEmpty)
            {
                var winners = candidates.Where(m => BrawlWinners.Includes(m.Card) && !m.IsSilenced).ToArray();
                if (winners.Length == 1) return winners[0];
                if (winners.Length > 1) candidates = winners;
            }
            if (candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];
            var survivor = candidates[game.Random.Next(candidates.Count)];
            game.OnRandomHappened(true);
            return survivor;
        }

        private static bool Active(Minion minion) => !minion.IsSilenced && !minion.Untouchable;
        public static bool IgnoresTaunt(ICharacter source) => IgnoresTaunt(source.Controller);
        public static bool IgnoresTaunt(Controller controller) => controller.BoardZone
            .Any(m => Active(m) && m[IgnoreTauntAura] > 0);

        // The client draws an enemy Taunt minion translucent when the opposing player entity carries IGNORE_TAUNT, so the
        // player tag mirrors IgnoresTaunt. Every aura update, so it flips in the block where the source enters or leaves.
        internal static void RefreshIgnoreTaunt(Game game)
        {
            foreach (var controller in new[] { game.Player1, game.Player2 })
            {
                int wanted = IgnoresTaunt(controller) ? 1 : 0;
                if (controller[GameTag.IGNORE_TAUNT] != wanted) controller[GameTag.IGNORE_TAUNT] = wanted;
            }
        }

        // A hero's weapon with Mega-Windfury (Dungeon Run's Vorpal Dagger) counts like its Windfury does.
        public static int AttackLimit(ICharacter source) => source[GameTag.MEGA_WINDFURY] > 0
            || source is Hero { Weapon: not null } hero && hero.Weapon[GameTag.MEGA_WINDFURY] > 0 ? 4 : source.HasWindfury ? 2 : 1;

        // An attack's own pre-hit spends its allowance if it kills the defender before contact.
        internal static void HitBeforeCombat(Game game, IPlayable source, int damage)
        {
            var attack = game.CurrentEventData;
            if (attack?.EventTarget is ICharacter defender && defender.TakeDamage(source, damage) > 0
                && defender.Health <= 0)
                attack.LethalPreAttackHit = true;
            game.DeathProcessingAndAuraUpdate();
        }

        // Fyrakk the Blazing: "Immune to Fire spells." It is his text, not a tag, so silence switches it off.
        public static bool PreventsFire(CardType sourceType, int school, ICharacter target) =>
            sourceType == CardType.SPELL && school == 2
            && target is Minion minion && minion.Card.AssetId == CardSets.Client.Sets.FyrakkTheBlazing.DbfId && !minion.IsSilenced;

        // A Shellfighter can redirect once per hit. Damage-only lethal wounds do not take it out
        // of a simultaneous damage wave until the death check actually removes it.
        internal static Minion AdjacentDamageRecipient(Minion target)
        {
            if (target.Zone != target.Controller.BoardZone || target.Untouchable) return target;
            Minion recipient = target;
            var bouncer = Cards.FromId("TRL_535");
            if (bouncer == null || !target.Controller.BoardZone.AnyInteractable(m => m.Card.IsSameCardAs(bouncer) && Active(m))) return target;
            var used = new System.Collections.Generic.HashSet<int>();
            while (true)
            {
                var next = recipient.GetAdjacentMinions()
                    .Where(m => m.Card.IsSameCardAs(bouncer) && Active(m) && !used.Contains(m.Id))
                    .OrderBy(m => m.OrderOfPlay).FirstOrDefault();
                if (next == null) return recipient;
                used.Add(next.Id);
                recipient = next;
            }
        }

        internal static int Outgoing(IPlayable source, int damage)
        {
            if (damage <= 0) return damage;
            long addition = source[GameTag.OUTGOING_DAMAGE_ADJUSTMENT];
            long multiplier = Math.Max(1, source[GameTag.OUTGOING_DAMAGE_MULTIPLIER]);
            foreach (var provider in source.Controller.BoardZone)
            {
                if (!Active(provider) || provider[OwnerTurnOnly] > 0 && source.Game.CurrentPlayer != source.Controller) continue;
                if (provider[BonusRace] > 0 && source.Card.IsRace((Race)provider[BonusRace])) addition += provider[BonusAmount];
                if (provider[DoubleRace] > 0 && source.Card.IsRace((Race)provider[DoubleRace])) multiplier = Math.Min(int.MaxValue, multiplier * 2);
            }
            return (int)Math.Min(int.MaxValue, Math.Min(int.MaxValue, Math.Max(0L, damage + addition)) * multiplier);
        }

        // Blur prevents the whole hit, including Armor, without granting Immune.
        internal static bool PreventsHeroDamage(Hero hero) =>
            hero?.AppliedEnchantments?.Any(e => e.Card[PreventHeroDamage] != 0) == true;

        // The prevention rides on the enchantment actor itself (no Enchant effects), so headless games must keep it.
        internal static bool RetainActor(Card card) => card[PreventHeroDamage] != 0;

        // Bolf redirects the remaining hit in PREDAMAGE. Leave its amount intact, regardless of the minions' play order.
        // Otherwise Animated Armor caps the whole hit, including the portion absorbed by Armor.
        internal static int CapMinionDamage(Minion target, int damage)
            => damage > 2 && target.Controller.BoardZone.AnyInteractable(m => m.Card.Id == "TTN_858"
                && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed) ? 2 : damage;

        internal static int CapHeroDamage(Hero target, int damage)
        {
            if (target == null || damage <= 0) return damage;
            if (target.Weapon != null && target.Weapon[FestivalHandRules.ExtraHeroDamageTaken] > 0 && target.Weapon[GameTag.SILENCED] == 0)
                damage = DamageArithmetic.Add(damage, target.Weapon[FestivalHandRules.ExtraHeroDamageTaken]);
            if (target.Weapon != null && target.Weapon[DoubleHeroDamage] > 0 && target.Weapon[GameTag.SILENCED] == 0)
                damage = DamageArithmetic.Double(damage, 1);
            if (damage <= 1) return damage;
            if (target.Weapon != null && target.Weapon[HalveHeroDamage] > 0)
                damage = (int)(((long)damage + 1) / 2);
            if (damage <= 1) return damage;
            var board = target.Controller.BoardZone;
            return board.AnyInteractable(m => m.Card.Id == "LOE_119" && !m.IsSilenced && !m.IsDead)
                && !board.AnyInteractable(m => m.Card.Id == "AT_124" && m.ActivatedTrigger?.IsActive == true) ? 1 : damage;
        }

        internal static bool ReplaceDamage(Hero target, int damage)
        {
            if (FestivalHandRules.TryReplaceHeroDamage(target, damage)) return true;
            var weapon = target?.Weapon;
            if (damage <= 0 || weapon == null || weapon.Durability <= 0 || weapon[GameTag.SILENCED] != 0
                || weapon[ReplaceHeroDamage] == 0) return false;
            weapon.Damage++;
            return true;
        }

        internal static Minion[] CleaveTargets(ICharacter source, ICharacter target)
        {
            bool cleaves = source[Cleave] != 0 || source is Minion m && m.Card.Id == "TTN_471" || source is Hero hero && hero.Weapon != null && hero.Weapon[Cleave] != 0;
            if (!(target is Minion defender) || !cleaves || source[GameTag.SILENCED] > 0)
                return Array.Empty<Minion>();
            return defender.GetAdjacentMinions();
        }

        internal static int TarMultiplier(Game game) =>
            (game.Player1.AppliedEnchantments?.Count(e => e.Card.Id == "TTN_726e") ?? 0)
            + (game.Player2.AppliedEnchantments?.Count(e => e.Card.Id == "TTN_726e") ?? 0);

        internal static void OnHeroArmorGained(Hero hero, int amount)
        {
            if (amount <= 0) return;
            var owner = hero.Controller;
            var enchantments = owner.AppliedEnchantments;
            if (enchantments != null && enchantments.Count > 0)
            {
                foreach (var e in enchantments.Where(e => e.Card.Id == "TTN_811e").ToArray())
                    Generic.AddEnchantmentBlock(hero.Game, Cards.FromId("TTN_811e1"), e, hero, amount);
            }
            if (ArmorGainMinions.Count > 0)
            {
                foreach (var minion in owner.BoardZone.Interactable.ToArray())
                    if (!minion.IsDead && !minion.ToBeDestroyed && !minion.IsSilenced
                        && ArmorGainMinions.TryGetValue(minion.Card.Id, out var handler))
                        handler(hero.Game, owner, minion, amount);
            }
        }

        internal static Action<Controller> CounteredChooseOneSpell;

        internal static void OnMagnetized(Game game, Minion source, Minion host)
        {
            foreach (var inventor in source.Controller.BoardZone.Interactable
                .Where(m => m.Card.Id == "TTN_732" && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_732e"), inventor, host);
        }
    }
}
