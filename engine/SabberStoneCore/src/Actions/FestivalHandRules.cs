using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Festival of Legends &amp; Audiopocalypse shared rules:
    /// Harmonic/Dissonant hand swaps (MAIN_NEXT, owner turn end), Remixed hand transforms
    /// (on hand entry after opening steps / Turn 1 start, and MAIN_CLEANUP, owner turn end),
    /// Hero Power Armor/Attack bonuses, Corpse-spent hand/deck upgrades,
    /// hero health-change / health-gain / damage-replacement hooks, and source-bound Fan aura targeting.
    /// Zero card-ID literals live here; card scripts register by definition/ID at load time.
    /// </summary>
    public static class FestivalHandRules
    {
        public const GameTag HeroPowerExtraArmor = (GameTag)33349;
        public const GameTag HeroPowerExtraAttack = (GameTag)33350;
        public const GameTag WeaponsEquippedThisGame = (GameTag)33351;
        public const GameTag ExtraHeroDamageTaken = (GameTag)33352;
        public const GameTag FizzleSnapshotTaken = (GameTag)33353;
        public const GameTag LightshowsCast = (GameTag)33354;
        public const GameTag ManastormGroup = (GameTag)33355;
        public const GameTag RiffStopperDepth = (GameTag)33356;
        public const GameTag BonusArmorGaining = (GameTag)33357;
        public const GameTag FizzleSnapshotPlayed = (GameTag)33358;
        public const GameTag RockDuelUnplayable = (GameTag)33359;
        public const GameTag ReplacedWeapon = (GameTag)33360;
        // 33361 is FinaleRules.CapturedFinale.
        public const GameTag MosherDepth = (GameTag)33362;
        public const GameTag ReplacingDamage = (GameTag)33363;
        public const GameTag FanTargetEntity = (GameTag)33364;

        public static bool IsInternalTag(GameTag tag) =>
            (int)tag >= 33349 && (int)tag <= 33364 && tag != FinaleRules.CapturedFinale;

        private static readonly ConcurrentDictionary<string, string> HarmonicPartners =
            new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, string[]> RemixedByBase =
            new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, string[]> RemixedByVariant =
            new ConcurrentDictionary<string, string[]>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, Action<Game, Controller, IPlayable>> CorpseSpentUpgrades =
            new ConcurrentDictionary<string, Action<Game, Controller, IPlayable>>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, Action<Game, Controller, Weapon>> HeroHealthChangeWeapons =
            new ConcurrentDictionary<string, Action<Game, Controller, Weapon>>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, Action<Game, Controller, Minion, int>> HeroHealthGainMinions =
            new ConcurrentDictionary<string, Action<Game, Controller, Minion, int>>(StringComparer.Ordinal);

        private static readonly ConcurrentDictionary<string, Func<Hero, Weapon, int, bool>> HeroDamageReplacementWeapons =
            new ConcurrentDictionary<string, Func<Hero, Weapon, int, bool>>(StringComparer.Ordinal);

        public static void RegisterHarmonicPair(string harmonicId, string dissonantId)
        {
            HarmonicPartners[harmonicId] = dissonantId;
            HarmonicPartners[dissonantId] = harmonicId;
        }

        public static void RegisterRemixed(string baseId, params string[] variantIds)
        {
            var copy = variantIds.ToArray();
            RemixedByBase[baseId] = copy;
            foreach (var v in copy)
                RemixedByVariant[v] = copy;
        }

        public static void RegisterCorpseSpentUpgrade(Card card, Action<Game, Controller, IPlayable> upgrade)
        {
            if (card != null && upgrade != null) CorpseSpentUpgrades[card.Id] = upgrade;
        }

        public static void RegisterHeroHealthChangeWeapon(Card card, Action<Game, Controller, Weapon> onChange)
        {
            if (card != null && onChange != null) HeroHealthChangeWeapons[card.Id] = onChange;
        }

        public static void RegisterHeroHealthGainMinion(Card card, Action<Game, Controller, Minion, int> onGain)
        {
            if (card != null && onGain != null) HeroHealthGainMinions[card.Id] = onGain;
        }

        public static void RegisterHeroDamageReplacementWeapon(Card card, Func<Hero, Weapon, int, bool> replace)
        {
            if (card != null && replace != null) HeroDamageReplacementWeapons[card.Id] = replace;
        }

        public static bool HeroHealedThisTurn(Controller owner) =>
            owner != null && owner.Game.HistoryFacts.Query.HealthChanges()
                .Any(f => f.ControllerId == owner.Id && f.Turn == owner.Game.Turn
                    && f.Reason == HistoryHealthChangeReason.Heal && f.NewHealth > f.OldHealth);

        public static int WeaponsEquippedCount(Controller owner) =>
            owner == null ? 0
            : Math.Max(owner[WeaponsEquippedThisGame],
                (owner.Hero?.Weapon != null ? 1 : 0)
                + owner.GraveyardZone.Count(e => e is Weapon w && w.OrderOfPlay > 0));

        private static bool IsBeforeFirstTurn(Game g) =>
            g.State != State.RUNNING
            || g.Step is Step.INVALID or Step.BEGIN_FIRST or Step.BEGIN_SHUFFLE or Step.BEGIN_DRAW or Step.BEGIN_MULLIGAN;

        /// <summary>Transforms a base Remixed card into one of its random variants when it enters hand after mulligan.</summary>
        internal static void OnHandEntry(IPlayable card)
        {
            if (card == null || RemixedByBase.IsEmpty) return;
            if (!RemixedByBase.TryGetValue(card.Card.Id, out var variants) || variants.Length == 0) return;
            var c = card.Controller;
            var g = c.Game;
            if (IsBeforeFirstTurn(g) || card.Zone != c.HandZone) return;
            string nextId = variants[g.Random.Next(variants.Length)];
            TransformInHand(c, card, Cards.FromId(nextId));
        }

        /// <summary>Transforms any base Remixed cards kept through mulligan when Turn 1 begins.</summary>
        internal static void RemixStartingHands(Game g)
        {
            if (g == null || RemixedByBase.IsEmpty) return;
            foreach (var c in new[] { g.CurrentPlayer, g.CurrentOpponent })
            {
                if (c == null) continue;
                var baseCards = c.HandZone.Where(p => RemixedByBase.ContainsKey(p.Card.Id)).ToArray();
                foreach (var card in baseCards)
                {
                    if (card.Zone != c.HandZone) continue;
                    var variants = RemixedByBase[card.Card.Id];
                    if (variants.Length == 0) continue;
                    TransformInHand(c, card, Cards.FromId(variants[g.Random.Next(variants.Length)]));
                }
            }
        }

        /// <summary>End of owner's turn (MAIN_CLEANUP): each Remixed card in hand swaps to a different random variant.</summary>
        internal static void SwapRemixedInHand(Controller owner)
        {
            if (owner == null || RemixedByVariant.IsEmpty && RemixedByBase.IsEmpty) return;
            var g = owner.Game;
            var cards = owner.HandZone.ToArray();
            foreach (var card in cards)
            {
                if (card.Zone != owner.HandZone) continue;
                if (RemixedByVariant.TryGetValue(card.Card.Id, out var variants))
                {
                    var others = variants.Where(id => !string.Equals(id, card.Card.Id, StringComparison.Ordinal)).ToArray();
                    if (others.Length > 0)
                        TransformInHand(owner, card, Cards.FromId(others[g.Random.Next(others.Length)]));
                }
                else if (RemixedByBase.TryGetValue(card.Card.Id, out var baseVariants) && baseVariants.Length > 0)
                {
                    TransformInHand(owner, card, Cards.FromId(baseVariants[g.Random.Next(baseVariants.Length)]));
                }
            }
        }

        /// <summary>End of owner's turn (MAIN_NEXT, after MAIN_CLEANUP): each Harmonic/Dissonant card in hand swaps halves.</summary>
        internal static void SwapHarmonicInHand(Controller owner)
        {
            if (owner == null || HarmonicPartners.IsEmpty) return;
            var cards = owner.HandZone.ToArray();
            foreach (var card in cards)
            {
                if (card.Zone != owner.HandZone) continue;
                if (HarmonicPartners.TryGetValue(card.Card.Id, out var partnerId))
                    TransformInHand(owner, card, Cards.FromId(partnerId));
            }
        }

        private static IPlayable TransformInHand(Controller c, IPlayable card, Card target)
        {
            if (card == null || target == null || target.IsSameCardAs(card.Card) || card.Zone != c.HandZone) return card;
            var g = c.Game;
            bool opened = g.History && g.PowerHistory?.Enabled == true;
            if (opened)
            {
                g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, card.Id, "", 0, 0));
                g.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.TARGET, Data = 0, Info = new List<int> { card.Id } });
            }
            IPlayable result;
            using (c.HandZone.BeginCardStateMutation())
                result = Generic.ChangeEntity(c, card, target, false);
            if (opened)
                g.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return result;
        }

        internal static void OnCorpsesSpent(Controller owner, int amount)
        {
            if (owner == null || amount <= 0 || CorpseSpentUpgrades.IsEmpty) return;
            var g = owner.Game;
            var targets = owner.HandZone.Concat(owner.DeckZone)
                .Where(p => CorpseSpentUpgrades.ContainsKey(p.Card.Id)).ToArray();
            if (targets.Length == 0) return;
            for (int i = 0; i < amount; i++)
                foreach (var card in targets)
                    if (CorpseSpentUpgrades.TryGetValue(card.Card.Id, out var upgrade))
                        upgrade(g, owner, card);
        }

        internal static void OnHeroHealthChanged(Controller owner, int delta)
        {
            if (owner == null || delta == 0) return;
            var g = owner.Game;
            if (!HeroHealthChangeWeapons.IsEmpty)
            {
                var weapon = owner.Hero?.Weapon;
                if (weapon != null && !weapon.ToBeDestroyed && weapon[GameTag.SILENCED] == 0
                    && HeroHealthChangeWeapons.TryGetValue(weapon.Card.Id, out var onChange))
                    onChange(g, owner, weapon);
            }
            if (delta > 0 && !HeroHealthGainMinions.IsEmpty && g.State != State.COMPLETE)
            {
                foreach (var m in owner.BoardZone.Interactable.ToArray())
                {
                    if (m.IsDead || m.ToBeDestroyed || m.IsSilenced || m.Zone != owner.BoardZone) continue;
                    if (HeroHealthGainMinions.TryGetValue(m.Card.Id, out var onGain))
                        onGain(g, owner, m, delta);
                }
            }
        }

        internal static bool TryReplaceHeroDamage(Hero hero, int damage)
        {
            if (hero == null || damage <= 0 || HeroDamageReplacementWeapons.IsEmpty) return false;
            var weapon = hero.Weapon;
            if (weapon == null || weapon.Durability <= 0 || weapon.ToBeDestroyed || weapon[GameTag.SILENCED] != 0
                || weapon[ReplacingDamage] != 0)
                return false;
            if (!HeroDamageReplacementWeapons.TryGetValue(weapon.Card.Id, out var replace))
                return false;
            weapon[ReplacingDamage] = 1;
            try { return replace(hero, weapon, damage); }
            finally { weapon.NativeTags.Remove(ReplacingDamage); }
        }
    }
}
