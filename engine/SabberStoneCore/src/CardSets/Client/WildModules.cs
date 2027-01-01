using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>
    /// Hooks the engine rules consult for Wild card effects, so core files never have to name a Wild set class.
    /// Entries are set once from <see cref="WildModules.Apply"/>.
    /// </summary>
    internal static class WildEffectHooks
    {
        internal delegate bool TryCounterMinionHook(Controller c, Minion minion, out Minion okani);
        /// <summary>Blademaster Okani (TSC_032) counter hook so PlayCard avoids referencing CardSets.Client.Sets directly.</summary>
        internal static TryCounterMinionHook TryCounterPlayedMinion;
        /// <summary>True while the controller's spells hit Poisonous (Professor Slate, SCH_539).</summary>
        internal static Func<Controller, bool> PoisonousSpells;
        /// <summary>Called after HandZone stabilizes (Add/Remove/DrainCardState) for hand-adjacency collisions.</summary>
        internal static Action<Controller> OnHandStabilized;
        /// <summary>Called when a card enters HandZone to reset hand-only adjacency counters.</summary>
        internal static Action<IPlayable> OnCardEnteredHand;
        /// <summary>Called in PlayCard before removing a hand card to record adjacent plays and adjoining runs.</summary>
        internal static Action<IPlayable> OnCaptureHandPlay;
        /// <summary>Called in FinishCardPlay to clean up temporary hand-play markers.</summary>
        internal static Action<IPlayable> OnFinishHandPlay;
        /// <summary>Called when a minion is overhealed (excess &gt; 0) with (minion, source, excess).</summary>
        internal static Action<Minion, IPlayable, int> OnMinionOverhealed;
        /// <summary>Returns extra damage-doubling count for a minion hit (e.g. undamaged enemy minion doublers).</summary>
        internal static Func<Minion, IPlayable, int> MinionDamageDoubleCount;
        /// <summary>Returns school-specific Spell Damage bonus for (controller, spellSchool).</summary>
        internal static Func<Controller, int, int> SchoolSpellPower;
        /// <summary>Returns true if a DiscoverThenContinueTask should repeat immediately after resolution.</summary>
        internal static Func<Controller, IEntity, Choice, int, bool> OnDiscoverRepeatCheck;
        /// <summary>Called when a Combo minion consumes a next-combo-twice charge to clear display enchantment.</summary>
        internal static Action<Controller> OnConsumeNextComboTwice;
        /// <summary>Called after a Reborn minion is summoned onto BoardZone (e.g. Auchenai Death-Speaker, GDB_469).</summary>
        internal static Action<Minion> OnRebornSummoned;
        /// <summary>Called in PreDrawPhase when a player's deck is empty before Fatigue (e.g. Kil'jaeden portal refill).</summary>
        internal static Action<Controller> OnPreDrawEmptyDeck;
        /// <summary>Called at the end of cleanup/aura passes for Wild hand-reactive effects (e.g. Fortunes, Sandwich).</summary>
        internal static Action<Game> OnAuraUpdate;
    }

    /// <summary>
    /// Wild cards scripted for content outside the Standard metas, such as Dungeon Run loot. They register as effect modules
    /// only: unlike <see cref="StandardCardAttribute"/> cards they are not recorded in <see cref="StandardSets"/>, so they stay
    /// out of the Standard stress decks and the AI's card frequency tables, which model what Standard opponents hold.
    /// </summary>
    internal static class WildModules
    {
        // DH has no V1 entry. Preserve pre-Outland class membership independently of live registration.
        private static readonly HashSet<string> LegacyDemonHunter = new HashSet<string>(StringComparer.Ordinal)
        {
            "AV_118", "AV_261", "AV_265", "AV_269", "BAR_325", "BAR_326", "BAR_327", "BAR_328",
            "BAR_329", "BAR_330", "BAR_333", "BE_230", "BE_262", "BE_264", "BE_265", "BE_564",
            "BE_565", "BE_566", "BE_771", "BE_873", "BE_877", "BT_173", "BT_175", "BT_187",
            "BT_427", "BT_429", "BT_430", "BT_490", "BT_601", "BT_753", "BT_814", "BT_937",
            "CATA_151", "CATA_525", "CATA_526", "CATA_527", "CATA_528", "CATA_529", "CATA_530", "CATA_533",
            "CATA_697", "CATA_699", "CORE_BT_035", "CORE_BT_187", "CORE_BT_321", "CORE_BT_351", "CORE_BT_416", "CORE_BT_480",
            "CORE_BT_491", "CORE_BT_493", "CORE_BT_510", "CORE_BT_801", "CORE_BT_921", "CORE_CATA_001", "CORE_TTN_843", "CORE_TTN_866",
            "CORE_WC_701", "CORE_YOP_001", "CS3_020", "DINO_136", "DINO_137", "DINO_138", "EDR_421", "EDR_493",
            "EDR_820", "EDR_840", "EDR_841", "EDR_842", "EDR_882", "EDR_890", "EDR_891", "EDR_892",
            "END_006", "FIR_902", "FIR_904", "FIR_952", "JAIL_206", "JAIL_719", "JAIL_721", "JAIL_730",
            "JAIL_732", "JAIL_733", "JAIL_734", "JAIL_890", "JAIL_891", "JAIL_892", "JAIL_EVENT_101", "SCH_357",
            "SCH_600", "TIME_020", "TIME_021", "TIME_022", "TIME_441", "TIME_442", "TIME_443", "TIME_444",
            "TIME_446", "TIME_448", "TIME_449", "TLC_630", "TLC_631", "TLC_633", "TLC_833", "TLC_840",
            "TLC_841", "TLC_900", "TLC_901", "TLC_902", "TLC_903", "TSC_219",
        };

        internal static bool IsLegacyDemonHunter(string id) => LegacyDemonHunter.Contains(id);

        // These Prime Deathrattles supply their own SpawnToDeckSpell for the matching token.
        internal static bool HasDeckSpawnDeathrattle(string source, Card generated) =>
            (source is "BT_019" or "BT_028" or "BT_109" or "BT_123"
                or "BT_136" or "BT_197" or "BT_210" or "BT_309" or "BT_713")
            && generated.IsSameCardAs(Cards.FromId(source + "t"));

        // Immutable Miniaturize (tag 3318) and Gigantify (tag 3399) form links (24 links across 23 parents).
        // Kept under CardSets/ so CoreCouplingSourceCheck stays clean while remaining immediately readable before card load.
        internal static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> MiniaturizeLinks =
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyList<string>>(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["MIS_006"] = Array.AsReadOnly(new[] { "MIS_006t" }),
                    ["MIS_025"] = Array.AsReadOnly(new[] { "MIS_025t", "MIS_025t1" }), // Miniaturize + Gigantify
                    ["MIS_300"] = Array.AsReadOnly(new[] { "MIS_300t" }),
                    ["MIS_307"] = Array.AsReadOnly(new[] { "MIS_307t1" }),
                    ["MIS_918"] = Array.AsReadOnly(new[] { "MIS_918t" }),
                    ["TOY_307"] = Array.AsReadOnly(new[] { "TOY_307t" }),
                    ["TOY_312"] = Array.AsReadOnly(new[] { "TOY_312t" }),
                    ["TOY_340"] = Array.AsReadOnly(new[] { "TOY_340t1" }),
                    ["TOY_341"] = Array.AsReadOnly(new[] { "TOY_341t" }),
                    ["TOY_351"] = Array.AsReadOnly(new[] { "TOY_351t" }),
                    ["TOY_375"] = Array.AsReadOnly(new[] { "TOY_375t" }),
                    ["TOY_380"] = Array.AsReadOnly(new[] { "TOY_380t" }),
                    ["TOY_501"] = Array.AsReadOnly(new[] { "TOY_501t" }),
                    ["TOY_513"] = Array.AsReadOnly(new[] { "TOY_513t" }),
                    ["TOY_521"] = Array.AsReadOnly(new[] { "TOY_521t1" }),
                    ["TOY_601"] = Array.AsReadOnly(new[] { "TOY_601t" }),
                    ["TOY_604"] = Array.AsReadOnly(new[] { "TOY_604t" }),
                    ["TOY_652"] = Array.AsReadOnly(new[] { "TOY_652t" }),
                    ["TOY_801"] = Array.AsReadOnly(new[] { "TOY_801t" }),
                    ["TOY_811"] = Array.AsReadOnly(new[] { "TOY_811t" }),
                    ["TOY_813"] = Array.AsReadOnly(new[] { "TOY_813t" }),
                    ["TOY_828"] = Array.AsReadOnly(new[] { "TOY_828t" }),
                    ["TOY_915"] = Array.AsReadOnly(new[] { "TOY_915t" }),
                });

        internal static readonly (string Key, Action<Game, Controller, IEntity, IPlayable, TaskStack> Run)[] ExtraBattlecryRecipes =
            Sets.Wild.Barrens.BarrensKazakus.BattlecryRecipes;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            Sets.Wild.UldQuests.Apply(register);
            Sets.Wild.UldNeutralCards.Apply(register);
            Sets.Wild.UldHunterCards.Apply(register);
            Sets.Wild.UldWarriorCards.Apply(register);
            Sets.Wild.UldPaladinCards.Apply(register);
            Sets.Wild.UldPriestCards.Apply(register);
            Sets.Wild.UldDruidCards.Apply(register);
            Sets.Wild.UldShamanCards.Apply(register);
            Sets.Wild.UldMageCards.Apply(register);
            Sets.Wild.UldRogueCards.Apply(register);
            Sets.Wild.UldWarlockCards.Apply(register);
            Sets.Wild.UldNeutralSpecialCards.Apply(register);
            Sets.Wild.UldNeutralMoreCards.Apply(register);
            register(Sets.ZephrysTheGreat.DbfId, "ULD_003", Sets.ZephrysTheGreat.Configure);
            // DAL_729 Madame Lazul - Battlecry: Discover a copy of a card in your opponent's hand.
            // The shared enemy-hand Discover binds each offer to the real hand entity, so the delivered copy keeps its
            // buffs and cost reductions instead of projecting to a base Card definition.
            register(52715, "DAL_729", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/DAL_729/v2",
                        new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, DiscoverEntityAction.CopyToHand,
                            markDiscover: true))
                };
            });
            Tasks.SpecificTask.ExtraUpgradedHeroPowers["HERO_10bp"] = "HERO_10bp2";
            Tasks.SpecificTask.ExtraUpgradedHeroPowers["HERO_11bp"] = "HERO_11bp2";
            Sets.Wild.WildDemonHunterCards.Apply(register);
            Sets.Wild.SouleatersScythe.Apply(register);
            Sets.Wild.PathOfArthasCards.Apply(register);
            Sets.Wild.MarchLichKingDeathCards.Apply(register);
            Sets.Wild.MarchLichKingClassCards.Apply(register);
            Sets.Wild.WildDeathKnightCards.Apply(register);
            Sets.Wild.ScholomancePaladinCards.Apply(register);
            Sets.Wild.ScholomanceNeutralBCards.Apply(register);
            Sets.Wild.WildModernIconsCards.Apply(register);
            Sets.Wild.BlackTemple.BlackTempleCards.Apply(register);
            Sets.Wild.DarkmoonFaireCards.Apply(register);
            Sets.Wild.Dragons.DragonsModules.Apply(register);
            Sets.Wild.WildQuickWinsCards.Apply(register);
            Sets.Wild.BarrensBattlecriesCards.Apply(register);
            Sets.Wild.Barrens.BarrensNeutralCards.Apply(register);
            Sets.Wild.Barrens.BarrensClassCardsA.Apply(register);
            Sets.Wild.Barrens.BarrensClassCardsB.Apply(register);
            Sets.Wild.StormwindLowRiskCards.Apply(register);
            Sets.Wild.Stormwind.StormwindModules.Apply(register);
            Sets.Wild.CastleNathriaLowRiskCards.Apply(register);
            Sets.Wild.Nathria.NathriaCards.Apply(register);
            Sets.Wild.ThroneOfTheTidesDredge.Apply(register);
            Sets.Wild.BarrensRankedSpells.Apply(register);
            Sets.Wild.BadlandsQuickdrawCards.Apply(register);
            Sets.Wild.BadlandsRogueDemonHunterCards.Apply(register);
            Sets.Wild.BadlandsExcavateCards.Apply(register);
            Sets.Wild.BadlandsExcavateCollectibles.Apply(register);
            Sets.Wild.BadlandsDeathKnightWarriorCards.Apply(register);
            Sets.Wild.BadlandsDruidHunterCards.Apply(register);
            Sets.Wild.BadlandsGuardianCards.Apply(register);
            Sets.Wild.BadlandsDruidHunterHighlanderCards.Apply(register);
            Sets.Wild.BadlandsCrossExpansionCards.Apply(register);
            Sets.Wild.BadlandsReviewCards.Apply(register);
            Sets.Wild.BadlandsDestructionCards.Apply(register);
            Sets.Wild.BadlandsSmallCards.Apply(register);
            Sets.Wild.BadlandsMageCards.Apply(register);
            Sets.Wild.BadlandsNeutralCards.Apply(register);
            Sets.Wild.BadlandsShamanWarlockCards.Apply(register);
            Sets.Wild.BadlandsPriestPaladinCards.Apply(register);
            Sets.Wild.BadlandsHighlanderCards.Apply(register);
            Sets.Wild.BadlandsGangCards.Apply(register);
            Sets.Wild.BadlandsHandCards.Apply(register);
            Sets.Wild.ScholomanceSpellburstPilot.Apply(register);
            Sets.Wild.ScholomanceSpellburst.Apply(register);
            Sets.Wild.ScholomanceDemonHunterCards.Apply(register);
            Sets.Wild.ScholomanceMagePriestCards.Apply(register);
            Sets.Wild.ScholomanceNeutralACards.Apply(register);
            Sets.Wild.ScholomanceRogueWarlockCards.Apply(register);
            Sets.Wild.ScholomanceDruidShaman.Apply(register);
            Sets.Wild.ScholomanceHunterWarrior.Apply(register);
            Sets.Wild.MarchLichKingRemainingCards.Apply(register);
            Sets.Wild.EtcBandManager.Apply(register);
            Sets.Wild.ZilliaxDeluxe3000.Apply(register);
            Sets.Wild.Tourists.WildTouristCards.Apply(register);
            Sets.Wild.WhizbangZayleCards.Apply(register);
            Sets.Wild.StarcraftNonStarshipCards.Apply(register);
            Sets.Wild.StarshipsCards.Apply(register);
            Sets.Wild.GreatDarkBeyond.GdbCards.Apply(register);
            Sets.Wild.WhizbangModules.Apply(register);
            Sets.Wild.Festival.FestivalModules.Apply(register);
            Sets.Wild.Paradise.ParadiseModules.Apply(register);
            Sets.Wild.WondersReprints.Apply(register);
            Sets.Wild.WondersCards.Apply(register);
            Sets.Wild.WondersTotemCards.Apply(register);
            Sets.Wild.LegacyCore2021Cards.Apply(register);
            Sets.Wild.LegacyCoreDeathKnightCards.Apply(register);
            Sets.Wild.LegacyGiftsCards.Apply(register);
            Sets.Wild.LegacyPromoAndReprintCards.Apply(register);
            Sets.Wild.SunkenCity.Apply(register);
            Sets.Wild.Alterac.AlteracCards.Apply(register);
            WildEffectHooks.TryCounterPlayedMinion = Sets.Wild.SunkenCity.TryCounterPlayedMinion;
            WildEffectHooks.PoisonousSpells = c =>
                Sets.Wild.ScholomanceHunterWarrior.HasPoisonousSpells(c)
                || Sets.Wild.SunkenCity.HasPoisonousSpells(c);
        }

        internal static void ApplyMirrors(Dictionary<string, Card> cards)
        {
            static void CopyGroup((string MirrorId, int MirrorDbfId, string BaseId)[] mirrors, Dictionary<string, Card> defs)
            {
                foreach (var (mirrorId, _, baseId) in mirrors)
                {
                    Card mirror = defs[mirrorId];
                    Card original = defs[baseId];
                    mirror.UseBehaviourFrom(original);
                    PoweredUp.CopyFrom(original, mirror);
                    Actions.AuraSpellRules.CopyRecipe(original, mirror);
                    if (Actions.SpellDamageRules.IsEnemyHealingBlocker(original))
                        Actions.SpellDamageRules.DeclareEnemyHealingBlocker(mirror);
                    mirror.ExcludeFromLegacyRandomPools = true;
                }
            }

            CopyGroup(Sets.Wild.LegacyCore2021Cards.Mirrors, cards);
            CopyGroup(Sets.Wild.LegacyCoreDeathKnightCards.Mirrors, cards);
            CopyGroup(Sets.Wild.LegacyPromoAndReprintCards.Mirrors, cards);
        }
    }
}
