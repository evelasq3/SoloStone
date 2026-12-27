#region copyright
// SoloStone rules built on SabberStone. SabberStone is AGPL; see LICENSE.
// Starship mechanics reference: OpenHS-Server commit 0907834 (Actions/Starship.cs, AGPL-3.0).
#endregion
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Native Great Dark Beyond (SPACE) Starship lifecycle: uncapped piece storage via <see cref="PayloadRules"/>,
    /// immutable launch history via <see cref="StarshipLaunchedFact"/>, and clean launchpad untouchable/activation rules.
    /// Card IDs are registered from CardSets/Client/Sets/Wild so core engine files stay decoupled from card IDs.
    /// </summary>
    public static class StarshipRules
    {
        // Real Hearthstone client card/entity tags for Starships and Terran faction.
        public const GameTag StarshipTag = (GameTag)3555;
        public const GameTag LaunchpadTag = (GameTag)3563;
        public const GameTag StarshipPieceTag = (GameTag)3568;
        public const GameTag LaunchpadAbilityTag = (GameTag)3628;
        public const GameTag LaunchCostDiscountTag = (GameTag)3640;
        public const GameTag StarshipPieceKeywordTag = (GameTag)3684;
        public const GameTag PieceEffectTag = (GameTag)3870;
        public const GameTag LaunchTriggerTag = (GameTag)4013;
        public const GameTag IsRelaunchedTag = (GameTag)4030;
        public const GameTag HideHealthNumberTag = (GameTag)3471;
        public const GameTag TerranTag = (GameTag)3458;

        // Private per-Starship tag linking to its SetasideZone launch ability actor (filtered from wire/snapshots).
        private const GameTag LaunchActorTag = (GameTag)33770;

        // PayloadRules key for uncapped stored Starship Piece card records on a Starship entity.
        public const int PiecePayloadKey = 19350;

        private readonly struct LaunchEffectEntry
        {
            public readonly ISimpleTask Task;
            public readonly int TriggerKeyword;
            public LaunchEffectEntry(ISimpleTask task, int triggerKeyword) { Task = task; TriggerKeyword = triggerKeyword; }
        }

        // Registered from CardSets/Client/Sets/Wild/StarshipCards.cs (keeps CoreCouplingSourceCheck at 0).
        private static string _launchCardId;
        private static readonly Dictionary<string, LaunchEffectEntry> LaunchEffects = new Dictionary<string, LaunchEffectEntry>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> UpgradeOnLaunch = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> PieceEffectByPieceId = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<CardClass, string> StarshipTokenByClass = new Dictionary<CardClass, string>();
        private static string _defaultStarshipTokenId;

        private static readonly GameTag[] CopiedKeywords =
        {
            GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.WINDFURY, GameTag.LIFESTEAL,
            GameTag.DEATHRATTLE, GameTag.SPELLBURST, GameTag.POISONOUS, GameTag.STEALTH,
            LaunchTriggerTag, GameTag.CHARGE, GameTag.REBORN
        };

        public static bool IsInternalTag(GameTag tag) => tag == LaunchActorTag;

        internal static bool RetainActor(Card enchantmentCard) =>
            enchantmentCard != null && (enchantmentCard[PieceEffectTag] > 0 || LaunchEffects.ContainsKey(enchantmentCard.Id));

        internal static void ConfigureLaunchCard(string launchCardId) => _launchCardId = launchCardId;

        internal static void RegisterStarshipToken(CardClass heroClass, string tokenId)
        {
            if (heroClass == CardClass.NEUTRAL) _defaultStarshipTokenId = tokenId;
            else StarshipTokenByClass[heroClass] = tokenId;
        }

        internal static void RegisterPieceEffect(string pieceId, string effectEnchantmentId) =>
            PieceEffectByPieceId[pieceId] = effectEnchantmentId;

        internal static void RegisterLaunchEffect(string effectEnchantmentId, ISimpleTask launchTask, int triggerKeyword = (int)LaunchTriggerTag) =>
            LaunchEffects[effectEnchantmentId] = new LaunchEffectEntry(launchTask, triggerKeyword);

        internal static void RegisterUpgradeAfterLaunch(string baseCardId, string upgradedCardId) =>
            UpgradeOnLaunch[baseCardId] = upgradedCardId;

        public static bool IsTerran(Card card) => card != null && card[TerranTag] > 0;

        public static bool IsStarshipCard(Card card) =>
            card != null && card.Type == CardType.MINION && card[StarshipTag] > 0 && card[HideHealthNumberTag] > 0 && card[StarshipPieceTag] == 0;

        public static bool IsStarship(Minion minion) => minion != null && IsStarshipCard(minion.Card);

        public static bool IsStarshipPiece(Minion minion) =>
            minion != null
            && minion.Card[StarshipPieceTag] > 0 && minion.Card[StarshipPieceKeywordTag] > 0 && !minion.IsSilenced;

        public static bool IsStarshipPieceCard(Card card) =>
            card != null && card.Type == CardType.MINION && card[StarshipPieceTag] > 0 && card[StarshipPieceKeywordTag] > 0;

        public static Minion OwnerMinion(IEntity source) => source is Enchantment e ? e.Target as Minion : source as Minion;

        /// <summary>The controller's Starship currently on its launchpad (Untouchable), or null.</summary>
        public static Minion BuildingStarship(Controller controller)
        {
            if (controller?.BoardZone == null) return null;
            var span = controller.BoardZone.GetSpan();
            for (int i = 0; i < span.Length; i++)
            {
                Minion m = span[i];
                if (m[LaunchpadTag] > 0 && !m.ToBeDestroyed) return m;
            }
            return null;
        }

        public static bool IsBuildingStarship(Controller controller) => BuildingStarship(controller) != null;

        public static bool IsBuildingStarshipForCard(IPlayable card) => card?.Controller != null && IsBuildingStarship(card.Controller);

        /// <summary>All immutable Starship launches recorded for <paramref name="controller"/> this game (uncapped).</summary>
        public static StarshipLaunchedFact[] LaunchedStarships(Controller controller) =>
            controller == null ? Array.Empty<StarshipLaunchedFact>()
                : controller.Game.HistoryFacts.Query.StarshipLaunches().Where(f => f.ControllerId == controller.Id).ToArray();

        public static int LaunchedCount(Controller controller) =>
            controller == null ? 0 : controller.Game.HistoryFacts.Query.StarshipLaunches().Count(f => f.ControllerId == controller.Id);

        public static bool HasLaunched(Controller controller) => LaunchedCount(controller) > 0;

        public static int LaunchedCountForCard(IPlayable card) => card?.Controller == null ? 0 : LaunchedCount(card.Controller);

        /// <summary>Uncapped list of stored piece cards assembled into <paramref name="starship"/>.</summary>
        public static Card[] PieceCards(Minion starship) =>
            starship == null ? Array.Empty<Card>()
                : PayloadRules.Entries(starship, PiecePayloadKey).Select(e => e.Card).ToArray();

        public static int PieceCount(Minion starship) =>
            starship == null ? 0 : PayloadRules.Entries(starship, PiecePayloadKey).Length;

        public static Card StarshipCardFor(CardClass heroClass)
        {
            if (StarshipTokenByClass.TryGetValue(heroClass, out string id) && Cards.TryFromId(id, out Card classShip))
                return classShip;
            if (_defaultStarshipTokenId != null && Cards.TryFromId(_defaultStarshipTokenId, out Card defaultShip))
                return defaultShip;
            // Fallback tag-based lookup if called before explicit registration.
            var all = Cards.All.Where(IsStarshipCard).ToArray();
            return all.FirstOrDefault(x => x.Class != CardClass.NEUTRAL && HasClass(x, heroClass))
                ?? all.FirstOrDefault(x => x.Class == CardClass.NEUTRAL && x[GameTag.MULTIPLE_CLASSES] == 0);
        }

        public static bool HasClass(Card card, CardClass heroClass)
        {
            if (card == null) return false;
            if (card.Class == heroClass) return true;
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return mask != 0 && heroClass > CardClass.INVALID && (mask & (1 << ((int)heroClass - 1))) != 0;
        }

        public static Card PieceEffectOf(Card piece)
        {
            if (piece == null) return null;
            if (PieceEffectByPieceId.TryGetValue(piece.Id, out string id) && Cards.TryFromId(id, out Card effect))
                return effect;
            return Cards.All.FirstOrDefault(x => x.Type == CardType.ENCHANTMENT && x[PieceEffectTag] > 0
                && x.Id.StartsWith(piece.Id, StringComparison.Ordinal)
                && x.Id.Length > piece.Id.Length && char.IsLetter(x.Id[piece.Id.Length]));
        }

        public static IPlayable LaunchActor(Minion starship)
        {
            if (starship == null || _launchCardId == null) return null;
            int id = starship[LaunchActorTag];
            if (id <= 0) return null;
            return starship.Game.IdEntityDic.TryGetValue(id, out var actor)
                && Cards.TryFromId(_launchCardId, out var launchCard)
                && actor.Card.IsSameCardAs(launchCard)
                && actor.Controller == starship.Controller
                && actor.Zone == actor.Controller.SetasideZone
                && actor[GameTag.PARENT_CARD] == starship.Id
                ? actor : null;
        }

        internal static bool IsLaunchActor(Minion starship, IPlayable option) =>
            starship != null && option != null && ReferenceEquals(LaunchActor(starship), option);

        internal static void EnsureLaunchActor(Minion starship)
        {
            if (starship == null || _launchCardId == null || !starship.IsLaunchpad || starship.Zone != starship.Controller.BoardZone) return;
            if (LaunchActor(starship) != null) return;
            RetireLaunchActor(starship);
            if (!Cards.TryFromId(_launchCardId, out Card launchCard)) return;
            var owner = starship.Controller;
            var actor = Entity.FromCard(owner, launchCard, new EntityData
            {
                [GameTag.CREATOR] = starship.Id,
                [GameTag.PARENT_CARD] = starship.Id,
                [LaunchpadAbilityTag] = 1
            }, zone: owner.SetasideZone);
            starship[LaunchActorTag] = actor.Id;
            if (starship.Game.History) starship.Game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(actor));
        }

        internal static void RetireLaunchActor(Minion starship)
        {
            if (starship == null) return;
            int id = starship[LaunchActorTag];
            if (id > 0 && starship.Game.IdEntityDic.TryGetValue(id, out var actor)
                && actor[GameTag.PARENT_CARD] == starship.Id && actor.Zone == actor.Controller.SetasideZone)
            {
                actor[GameTag.PARENT_CARD] = 0;
                actor.Controller.SetasideZone.Remove(actor);
                actor[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
            }
            starship.NativeTags.Remove(LaunchActorTag);
        }

        internal sealed class AssemblySnapshot
        {
            public readonly Card[] Pieces;
            public readonly bool IsRelaunched;
            public readonly int Premium;

            public AssemblySnapshot(Card[] pieces, bool isRelaunched, int premium)
            {
                Pieces = pieces;
                IsRelaunched = isRelaunched;
                Premium = premium;
            }
        }

        internal static void Reset(Minion starship)
        {
            if (starship == null) return;
            RetireLaunchActor(starship);
            if (starship[LaunchpadTag] != 0)
            {
                starship[LaunchpadTag] = 0;
                if (starship[GameTag.UNTOUCHABLE] != 0) starship[GameTag.UNTOUCHABLE] = 0;
                if (starship[GameTag.HIDE_STATS] != 0) starship[GameTag.HIDE_STATS] = 0;
            }
        }

        internal static void ChangingDefinition(Minion starship, Card newCard)
        {
            if (starship == null) return;
            bool wasStarship = IsStarship(starship);
            Reset(starship);
            if (!wasStarship) return;
            // Clear assembly-specific Starship overrides when transforming into another card so
            // non-Legendary replacements (e.g. Polymorph -> Sheep) do not stay ELITE / Legendary.
            void ClearOverride(GameTag tag)
            {
                if (!starship.NativeTags.Remove(tag)) return;
                if (starship.Game.History)
                    starship.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(starship.Id, tag, newCard?[tag] ?? 0));
            }
            ClearOverride(GameTag.ELITE);
            ClearOverride(GameTag.TAG_SCRIPT_DATA_NUM_1);
            ClearOverride(GameTag.USE_ALTERNATE_CARD_TEXT);
            ClearOverride(IsRelaunchedTag);
            ClearOverride(LaunchTriggerTag);
            ClearOverride(GameTag.SPELLBURST);
        }

        internal static AssemblySnapshot CaptureAssemblyForReset(Minion starship)
        {
            if (starship == null) return null;
            Reset(starship);
            if (!IsStarship(starship)) return null;
            Card[] pieces = PieceCards(starship);
            if (pieces.Length == 0) return null;
            return new AssemblySnapshot(pieces, starship[IsRelaunchedTag] != 0, starship[GameTag.PREMIUM]);
        }

        internal static void RestoreAssemblyAfterReset(Minion starship, AssemblySnapshot assembly)
        {
            if (starship == null || assembly == null || !IsStarship(starship) || assembly.Pieces.Length == 0) return;
            ApplyAssembly(starship, assembly.Pieces, starship, assembly.IsRelaunched, includeLaunchTrigger: false, premium: assembly.Premium);
        }

        private static void ApplyAssembly(Minion ship, IReadOnlyList<Card> pieces, IPlayable creator, bool isRelaunched, bool includeLaunchTrigger, int premium)
        {
            if (ship == null || pieces == null || pieces.Count == 0) return;
            Game game = ship.Game;
            long atk = 0, health = 0;
            int cost = 0;
            var keywords = new HashSet<GameTag>();
            bool elusive = false;
            for (int i = 0; i < pieces.Count; i++)
            {
                Card pieceCard = pieces[i];
                atk += pieceCard.ATK;
                health += pieceCard.Health;
                cost += pieceCard.Cost;
                foreach (GameTag tag in CopiedKeywords)
                {
                    if (!includeLaunchTrigger && tag == LaunchTriggerTag) continue;
                    if (pieceCard[tag] > 0) keywords.Add(tag);
                }
                if (pieceCard.CantBeTargetedBySpells || pieceCard[BonusEffects.Elusive] > 0) elusive = true;
            }

            int finalAtk = DamageArithmetic.Cap(atk);
            int finalHealth = AttributeArithmetic.Clamp(health);
            int finalCost = Math.Max(0, cost);
            ship.AttackDamage = finalAtk;
            ship.BaseHealth = finalHealth;
            ship.SetCostValue(finalCost, persistent: false);
            foreach (GameTag tag in keywords) ship[tag] = 1;
            if (elusive)
            {
                ship.CantBeTargetedBySpells = true;
                ship[BonusEffects.Elusive] = 1;
            }
            ship[GameTag.ELITE] = 1;
            if (isRelaunched) ship[IsRelaunchedTag] = 1;
            if (premium > ship[GameTag.PREMIUM]) ship[GameTag.PREMIUM] = premium;
            ship[GameTag.TAG_SCRIPT_DATA_NUM_1] = pieces.Count;
            ship[GameTag.USE_ALTERNATE_CARD_TEXT] = 1;

            IPlayable attachmentCreator = creator ?? ship;
            for (int i = 0; i < pieces.Count; i++)
            {
                Card pieceCard = pieces[i];
                PayloadRules.StoreCard(ship, PiecePayloadKey, pieceCard, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
                if (PieceEffectOf(pieceCard) is Card effect)
                {
                    Generic.AddEnchantmentBlock(game, effect, attachmentCreator, ship);
                    var attached = ship.AppliedEnchantments?.LastOrDefault(e => e.Card == effect);
                    if (attached != null && pieceCard[GameTag.SPELLBURST] > 0)
                        attached[GameTag.SPELLBURST] = 1;
                }
            }
        }

        internal static void EnteredBoard(Minion starship)
        {
            if (starship == null || !IsStarship(starship) || starship.IsLaunchpad || starship.IsSilenced) return;
            if (starship.AppliedEnchantments == null) return;
            foreach (var enchantment in starship.AppliedEnchantments.ToArray())
            {
                if (enchantment.Power?.Aura != null && enchantment.OngoingEffect == null)
                    enchantment.Power.Aura.Activate(enchantment);
                if (enchantment.Power?.Trigger != null && enchantment.ActivatedTrigger == null
                    && !(enchantment.Power.Trigger.RemoveAfterTriggered && enchantment[GameTag.SPELLBURST] == 0))
                    enchantment.Power.Trigger.Activate(enchantment);
            }
        }

        internal static void Refresh(Game game)
        {
            foreach (var owner in new[] { game.Player1, game.Player2 })
            {
                var ship = BuildingStarship(owner);
                if (ship != null) EnsureLaunchActor(ship);
            }
        }

        internal static void CopyState(Minion source, Minion copy, bool copiedAttachments = true)
        {
            if (source == null || copy == null) return;
            copy.NativeTags.Remove(LaunchActorTag);
            if (!IsStarship(source) || !IsStarship(copy)) return;

            if (!copiedAttachments)
            {
                Card[] pieces = PieceCards(source);
                if (pieces.Length > 0)
                    ApplyAssembly(copy, pieces, copy, source[IsRelaunchedTag] != 0, includeLaunchTrigger: false, premium: copy[GameTag.PREMIUM]);
                return;
            }

            foreach (var tag in new[] { GameTag.ELITE, GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.USE_ALTERNATE_CARD_TEXT, IsRelaunchedTag })
                if (source[tag] != 0) copy[tag] = source[tag];

            // Copy intrinsic/non-aura Starship keywords for copiers (e.g. Mirage Caller) that start from empty NativeTags.
            foreach (GameTag tag in CopiedKeywords)
            {
                if (tag == LaunchTriggerTag || tag == GameTag.SPELLBURST) continue;
                int intrinsic = source[tag] - (source.AuraEffects?[tag] ?? 0);
                if (intrinsic > 0 && copy[tag] == 0) copy[tag] = 1;
            }
            if ((source.CantBeTargetedBySpells || source.GetNativeGameTag(BonusEffects.Elusive) > 0)
                && (source.AuraEffects?[GameTag.CANT_BE_TARGETED_BY_SPELLS] ?? 0) == 0
                && !copy.CantBeTargetedBySpells)
            {
                copy.CantBeTargetedBySpells = true;
                copy[BonusEffects.Elusive] = 1;
            }

            // Synchronize live vs spent Spellburst explicitly so spent Starships never show a fresh Spellburst icon.
            if (copy[GameTag.SPELLBURST] != source[GameTag.SPELLBURST])
                copy[GameTag.SPELLBURST] = source[GameTag.SPELLBURST];

            if (copy.IsLaunchpad)
            {
                if (source[LaunchTriggerTag] != 0) copy[LaunchTriggerTag] = source[LaunchTriggerTag];
            }
            else if (copy[LaunchTriggerTag] != 0)
            {
                copy[LaunchTriggerTag] = 0;
            }

            // Preserve assembled Starship cost on copiers that do not copy Playable scalar costs (SummonCopyTask, TransformCopyTask).
            if (!CostRules.HasManaNumbers(source))
            {
                int intrinsicCost = Math.Max(0, CostRules.CopyableScalar(source) ?? source.Cost);
                if (copy.Cost != intrinsicCost)
                    copy.SetCostValue(intrinsicCost, persistent: false);
            }

            // Match Starship piece enchantments in order (skipping external aura/helper attachments that a copier omitted).
            if (source.AppliedEnchantments != null && copy.AppliedEnchantments != null && !copy.IsLaunchpad)
            {
                int dupIdx = 0;
                for (int i = 0; i < source.AppliedEnchantments.Count; i++)
                {
                    var orig = source.AppliedEnchantments[i];
                    if (!RetainActor(orig.Card)) continue;
                    Enchantment dup = null;
                    for (int j = dupIdx; j < copy.AppliedEnchantments.Count; j++)
                    {
                        if (copy.AppliedEnchantments[j].Card == orig.Card)
                        {
                            dup = copy.AppliedEnchantments[j];
                            dupIdx = j + 1;
                            break;
                        }
                    }
                    if (dup == null) continue;
                    if (dup[GameTag.SPELLBURST] != orig[GameTag.SPELLBURST])
                        dup[GameTag.SPELLBURST] = orig[GameTag.SPELLBURST];
                    if (!copy.IsSilenced && copy.Zone == copy.Controller.BoardZone)
                    {
                        if (orig.OngoingEffect != null && dup.OngoingEffect == null)
                            dup.Power?.Aura?.Activate(dup);
                        if (orig.ActivatedTrigger != null && dup.ActivatedTrigger == null)
                            dup.Power?.Trigger?.Activate(dup);
                    }
                }
            }
        }

        public static int LaunchCost(Controller controller)
        {
            int baseCost = _launchCardId != null && Cards.TryFromId(_launchCardId, out Card card) ? card.Cost : 5;
            return Math.Max(0, baseCost - (controller?[LaunchCostDiscountTag] ?? 0));
        }

        public static void DiscountNextLaunch(Controller controller, int amount)
        {
            if (controller == null || amount <= 0) return;
            controller[LaunchCostDiscountTag] = controller[LaunchCostDiscountTag] + amount;
        }

        public static bool CanLaunch(Controller controller, Minion starship) =>
            controller != null && starship != null
            && controller.Game.State == State.RUNNING && controller.Game.Step == Step.MAIN_ACTION
            && controller.Choice == null && controller.Opponent.Choice == null
            && !controller.Game.Resolution.HasSuspendedEffect
            && controller.Game.CurrentPlayer == controller
            && !PlayLockRules.BlocksTurnActions(controller)
            && starship.Game == controller.Game
            && starship.Controller == controller
            && starship.Zone == controller.BoardZone
            && controller.Game.IdEntityDic.TryGetValue(starship.Id, out var actual) && ReferenceEquals(actual, starship)
            && starship[LaunchpadTag] > 0 && !starship.ToBeDestroyed
            && controller.RemainingMana >= LaunchCost(controller);

        public static IEnumerable<LaunchStarshipTask> Options(Controller controller)
        {
            var ship = BuildingStarship(controller);
            if (ship != null && CanLaunch(controller, ship))
                yield return LaunchStarshipTask.Any(controller, ship);
        }

        private static readonly ISimpleTask PieceDeathTask = new CustomTask((g, c, s, t, stack) =>
        {
            if (!(s is Minion piece)) return;
            OnPieceDied(g, piece);
        });

        internal static void EnqueuePieceDeath(Game game, Minion piece)
        {
            game.TaskQueue.Enqueue(PieceDeathTask, piece.Controller, piece, null, triggerKeyword: (int)StarshipPieceKeywordTag);
        }

        private static void OnPieceDied(Game game, Minion piece)
        {
            Controller owner = piece.Controller;
            Minion ship = BuildingStarship(owner);
            if (ship == null)
            {
                if (owner.BoardZone.IsFull) return;
                Card shipCard = StarshipCardFor(owner.HeroClass);
                if (shipCard == null) return;
                ship = (Minion)Entity.FromCard(owner, shipCard, new EntityData
                {
                    [GameTag.ATK] = 0,
                    [GameTag.HEALTH] = 0,
                    [GameTag.COST] = 0,
                    [LaunchpadTag] = 1,
                    [GameTag.UNTOUCHABLE] = 1,
                    [GameTag.HIDE_STATS] = 1,
                    [GameTag.CREATOR] = owner.PlayerId,
                });
                int pos = Math.Max(0, Math.Min(piece.LastBoardPosition, owner.BoardZone.SlotCount));
                PlaceLaunchpad(game, owner, ship, pos);
                if (ship.Zone != owner.BoardZone) return;
                ship.IsExhausted = true;
                EnsureLaunchActor(ship);
            }
            AddPieceToStarship(game, owner, ship, piece.Card, piece);
        }

        private static void PlaceLaunchpad(Game game, Controller owner, Minion ship, int position)
        {
            var historyFrom = game.History ? (game.PowerHistory.Full.Count, game.PowerHistory.Last.Count) : default;
            owner.BoardZone.Add(ship, position, applyEntrySetters: false);
            if (game.History && !game.PowerHistory.PublishCreatedInPlay(ship, historyFrom, 0))
                game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ship));
        }

        private static void AddPieceToStarship(Game game, Controller owner, Minion ship, Card card, IPlayable source)
        {
            int intrinsicAtk = ship.AttackDamage - (ship.AuraEffects?.ATK ?? 0);
            int intrinsicHealth = ship.BaseHealth - (ship.AuraEffects?.Health ?? 0);
            ship.AttackDamage = DamageArithmetic.Cap((long)intrinsicAtk + card.ATK);
            ship.BaseHealth = AttributeArithmetic.Clamp((long)intrinsicHealth + card.Health);
            ship.Cost = Math.Max(0, ship.Cost + card.Cost);

            foreach (GameTag tag in CopiedKeywords)
            {
                if (card[tag] > 0 && ship[tag] == 0)
                    ship[tag] = 1;
            }
            if ((card.CantBeTargetedBySpells || card[BonusEffects.Elusive] > 0) && !ship.CantBeTargetedBySpells)
            {
                ship.CantBeTargetedBySpells = true;
                ship[BonusEffects.Elusive] = 1;
            }
            if (source != null && source[GameTag.PREMIUM] > ship[GameTag.PREMIUM])
                ship[GameTag.PREMIUM] = source[GameTag.PREMIUM];

            // Uncapped piece storage in PayloadRules (public for board/graveyard Starships, owner-only in hand).
            PayloadRules.StoreCard(ship, PiecePayloadKey, card, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
            int count = PieceCount(ship);
            ship[GameTag.TAG_SCRIPT_DATA_NUM_1] = count;
            if (ship[GameTag.USE_ALTERNATE_CARD_TEXT] == 0) ship[GameTag.USE_ALTERNATE_CARD_TEXT] = 1;

            if (PieceEffectOf(card) is Card effect)
            {
                Generic.AddEnchantmentBlock(game, effect, source ?? ship, ship);
                var attached = ship.AppliedEnchantments?.LastOrDefault(e => e.Card == effect);
                if (attached != null && card[GameTag.SPELLBURST] > 0)
                    attached[GameTag.SPELLBURST] = 1;
            }
        }

        /// <summary>
        /// Launch the controller's building Starship.
        /// Paid launches go through <see cref="LaunchStarshipTask"/>; free launches come from The Exodar (GDB_120).
        /// </summary>
        public static bool Launch(Controller controller, Minion starship, bool free)
        {
            if (controller == null || starship == null || starship.Controller != controller
                || starship.Zone != controller.BoardZone || starship[LaunchpadTag] == 0 || starship.ToBeDestroyed)
                return false;
            if (!free && !CanLaunch(controller, starship)) return false;

            Game game = controller.Game;
            int cost = free ? 0 : LaunchCost(controller);
            bool ownBlock = !free;
            if (ownBlock && game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.PLAY, starship.Id, "", 0, 0));

            if (!free)
            {
                Generic.SpendManaResources(controller, cost, preserveZeroWrites: true);
                game.Facts.Paid(controller, starship, cost, action: HistoryPaymentKind.LaunchStarship);
            }

            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, starship.Id, "", 0, 0));

            starship[LaunchpadTag] = 0;
            starship[GameTag.UNTOUCHABLE] = 0;
            starship[GameTag.HIDE_STATS] = 0;
            starship[GameTag.ELITE] = 1;

            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());

            // Activate piece enchantments (deferred while on launchpad) and enroll ship into board auras.
            ActivateAfterLaunch(starship);
            game.AuraUpdate();

            // Reset board-entry turn and summoning sickness through the shared readiness initializer
            // before launch effects run (so copies inherit this turn's BoardEntryTurn and Rush auras bind cleanly).
            starship.IsExhausted = !starship.HasCharge;
            SabberStoneCore.Model.Zones.BoardZone.InitialiseMinion(starship);
            if (starship.IsRush || starship.HasCharge) starship.IsExhausted = false;

            // Capture immutable piece list before launch effects or future mutations can alter the board.
            string pieceIds = string.Join(",", PieceCards(starship).Select(c => c.Id));
            RetireLaunchActor(starship);

            // Record immutable launch fact (uncapped history for Thor, Hellion/Siege Tank, Jim Raynor).
            game.Facts.StarshipLaunched(controller, starship, cost, free, pieceIds);

            // Clear accumulated launch discounts on every successful launch (paid or Exodar free launch).
            if (controller[LaunchCostDiscountTag] > 0)
                controller[LaunchCostDiscountTag] = 0;

            // Fire piece launch effects in assembly order.
            RunLaunchEffects(controller, starship);

            // Transform Hellion / Siege Tank / Thor currently in hand.
            UpgradeHandAfterLaunch(controller);

            game.DeathProcessingAndAuraUpdate();

            if (ownBlock)
            {
                controller.NumOptionsPlayedThisTurn++;
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }
            return true;
        }

        private static void ActivateAfterLaunch(Minion starship)
        {
            if (starship.Zone != starship.Controller.BoardZone || starship.IsSilenced) return;
            var board = starship.Controller.BoardZone;
            if (starship.AppliedEnchantments != null)
            {
                foreach (var enchantment in starship.AppliedEnchantments.ToArray())
                {
                    if (enchantment.Power?.Aura != null && enchantment.OngoingEffect == null)
                        enchantment.Power.Aura.Activate(enchantment);
                    if (enchantment.Power?.Trigger != null && enchantment.ActivatedTrigger == null)
                        enchantment.Power.Trigger.Activate(enchantment);
                }
            }
            SabberStoneCore.Model.Zones.BoardZone.ActivateAura(starship);
            foreach (var aura in board.Auras) aura.EntityAdded(starship);
            foreach (var aura in board.AdjacentAuras) aura.BoardChanged = true;
        }

        private static void RunLaunchEffects(Controller controller, Minion starship)
        {
            Game game = controller.Game;
            var enchantments = starship.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
            foreach (var enchantment in enchantments)
            {
                if (starship.Zone != controller.BoardZone) break;
                if (!LaunchEffects.TryGetValue(enchantment.Card.Id, out var entry)) continue;
                game.TaskQueue.StartEvent();
                game.TaskQueue.Execute(entry.Task, controller, starship, null, historyTrigger: true, triggerKeyword: entry.TriggerKeyword);
                game.ProcessTasks();
                game.TaskQueue.EndEvent();
            }
            if (starship[LaunchTriggerTag] > 0) starship[LaunchTriggerTag] = 0;
        }

        /// <summary>
        /// Jim Raynor (SC_400): relaunch a previously launched Starship from its immutable <see cref="StarshipLaunchedFact"/>.
        /// Reconstructs intrinsic stats, keywords, payloads, and piece enchantments before summoning so summon callbacks
        /// (Khadgar copies, Hellbat auras) observe the completed Starship rather than an empty 0/0.
        /// Does not spend mana, does not clear launch discounts, and does not count as a new launch for Thor.
        /// </summary>
        public static Minion Relaunch(Controller controller, StarshipLaunchedFact launched, IEntity source)
        {
            if (controller == null || launched == null || controller.BoardZone.IsFull) return null;
            Game game = controller.Game;
            Card shipCard = launched.StarshipDefinition.ReadDefinition();
            var pieces = new List<Card>();
            long atk = 0, health = 0;
            int cost = 0;
            var data = new EntityData
            {
                [GameTag.ELITE] = 1,
                [IsRelaunchedTag] = 1,
                [GameTag.CREATOR] = source?.Id ?? controller.PlayerId,
            };
            var keywordSet = new HashSet<GameTag>();
            bool elusive = false;
            if (!string.IsNullOrEmpty(launched.PieceCardIds))
            {
                foreach (string pieceId in launched.PieceCardIds.Split(','))
                {
                    if (pieceId.Length == 0 || !Cards.TryFromId(pieceId, out Card pieceCard)) continue;
                    pieces.Add(pieceCard);
                    atk += pieceCard.ATK;
                    health += pieceCard.Health;
                    cost += pieceCard.Cost;
                    foreach (GameTag tag in CopiedKeywords)
                        if (pieceCard[tag] > 0) keywordSet.Add(tag);
                    if (pieceCard.CantBeTargetedBySpells || pieceCard[BonusEffects.Elusive] > 0) elusive = true;
                }
            }
            int finalAtk = DamageArithmetic.Cap(atk);
            int finalHealth = AttributeArithmetic.Clamp(health);
            int finalCost = Math.Max(0, cost);
            data[GameTag.ATK] = finalAtk;
            data[GameTag.HEALTH] = finalHealth;
            data[GameTag.COST] = finalCost;
            foreach (GameTag tag in keywordSet) data[tag] = 1;
            if (elusive)
            {
                data[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 1;
                data[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = 1;
                data[BonusEffects.Elusive] = 1;
            }
            if (pieces.Count > 0)
            {
                data[GameTag.TAG_SCRIPT_DATA_NUM_1] = pieces.Count;
                data[GameTag.USE_ALTERNATE_CARD_TEXT] = 1;
            }

            var ship = (Minion)Entity.FromCard(controller, shipCard, data);
            ship.AttackDamage = finalAtk;
            ship.BaseHealth = finalHealth;
            ship.Cost = finalCost;
            foreach (GameTag tag in keywordSet) ship[tag] = 1;
            if (elusive) ship.CantBeTargetedBySpells = true;

            IPlayable creator = source as IPlayable ?? ship;
            foreach (Card pieceCard in pieces)
            {
                PayloadRules.StoreCard(ship, PiecePayloadKey, pieceCard, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
                if (PieceEffectOf(pieceCard) is Card effect)
                {
                    Generic.AddEnchantmentBlock(game, effect, creator, ship);
                    var attached = ship.AppliedEnchantments?.LastOrDefault(e => e.Card == effect);
                    if (attached != null && pieceCard[GameTag.SPELLBURST] > 0)
                        attached[GameTag.SPELLBURST] = 1;
                }
            }

            Generic.SummonBlock.Invoke(game, ship, -1, source);
            if (ship.Zone != controller.BoardZone) return null;

            RunLaunchEffects(controller, ship);
            return ship;
        }

        internal static void OnHandEntered(IPlayable card)
        {
            if (card == null || card.Zone != card.Controller?.HandZone) return;
            if (!UpgradeOnLaunch.TryGetValue(card.Card.Id, out string upgradedId)) return;
            if (!HasLaunched(card.Controller)) return;
            if (Cards.TryFromId(upgradedId, out Card upgraded) && upgraded != card.Card)
                Generic.ChangeEntity(card.Controller, card, upgraded, false);
        }

        internal static void UpgradeHandAfterLaunch(Controller controller)
        {
            if (controller?.HandZone == null || !HasLaunched(controller)) return;
            foreach (IPlayable card in controller.HandZone.ToArray())
            {
                if (card.Zone != controller.HandZone) continue;
                if (!UpgradeOnLaunch.TryGetValue(card.Card.Id, out string upgradedId)) continue;
                if (Cards.TryFromId(upgradedId, out Card upgraded) && upgraded != card.Card)
                    Generic.ChangeEntityBlock(controller, card, upgraded, false);
            }
        }
    }
}
