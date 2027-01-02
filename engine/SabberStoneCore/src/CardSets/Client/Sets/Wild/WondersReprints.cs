using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Verified Caverns of Time (WONDERS, set 1898) reprints.
    /// Every pair was programmatically diffed against facts/violet-hold-2026-09.json and against
    /// the original printing's live C# implementation before aliasing via UseBehaviourFrom.
    /// </summary>
    internal static class WondersReprints
    {
        private static readonly (int DbfId, string WonId, string OriginalId)[] Pairs =
        {
            (102523, "WON_003", "AT_041"), // Knight of the Wild
            (102529, "WON_009", "OG_313"), // Addled Grizzly
            (102500, "WON_010", "OG_188"), // Klaxxi Amber-Weaver
            (102530, "WON_011", "GVG_035"), // Malorne
            (102531, "WON_012", "AT_045"), // Aviana
            (102541, "WON_018", "EX1_609"), // Snipe
            (102544, "WON_021", "AT_062"), // Ball of Spiders
            (102545, "WON_022", "LOE_105"), // Explorer's Hat
            (102546, "WON_023", "AT_061"), // Lock and Load
            (102547, "WON_024", "AT_063"), // Acidmaw
            (102548, "WON_025", "AT_063t"), // Dreadscale
            (102554, "WON_029", "AT_006"), // Dalaran Aspirant
            (102556, "WON_031", "NEW1_012"), // Mana Wyrm
            (102558, "WON_033", "GVG_123"), // Soot Spewer
            (102560, "WON_035", "GVG_004"), // Goblin Blastmage
            (102561, "WON_036", "OG_087"), // Servant of Yogg-Saron
            (102562, "WON_037", "OG_090"), // Cabalist's Tome
            (102563, "WON_038", "GVG_007"), // Flame Leviathan
            (102572, "WON_045", "KAR_057"), // Ivory Knight
            (102573, "WON_046", "CFM_639"), // Grimestreet Enforcer
            (102575, "WON_048", "EX1_354"), // Lay on Hands
            (102576, "WON_049", "AT_078"), // Enter the Coliseum
            (102590, "WON_056", "LOE_006"), // Museum Curator
            (102591, "WON_057", "KAR_204"), // Onyx Bishop
            (102592, "WON_058", "AT_012"), // Spawn of Shadows
            (102595, "WON_061", "AT_014"), // Shadowfiend
            (102596, "WON_062", "GVG_009"), // Shadowbomber
            (102597, "WON_063", "AT_018"), // Confessor Paletress
            (102602, "WON_067", "CFM_691"), // Jade Swarmer
            (102606, "WON_070", "CFM_690"), // Jade Shuriken
            (102607, "WON_071", "AT_033"), // Burgle
            (102609, "WON_073", "BRM_008"), // Dark Iron Skulker
            (102611, "WON_075", "OG_282"), // Blade of C'Thun
            (102612, "WON_076", "AT_036"), // Anub'arak
            (102623, "WON_081", "AT_046"), // Tuskarr Totemic
            (102624, "WON_082", "CFM_707"), // Jade Lightning
            (102625, "WON_083", "KAR_021"), // Wicked Witchdoctor
            (102626, "WON_084", "CFM_312"), // Jade Chieftain
            (102627, "WON_085", "AT_049"), // Thunder Bluff Valiant
            (102628, "WON_086", "CFM_310"), // Call in the Finishers
            (102636, "WON_093", "AT_024"), // Demonfuse
            (102638, "WON_095", "GVG_015"), // Darkbomb
            (102639, "WON_096", "LOE_023"), // Dark Peddler
            (102640, "WON_097", "OG_116"), // Spreading Madness
            (102641, "WON_098", "KAR_205"), // Silverware Golem
            (102642, "WON_099", "AT_021"), // Tiny Knight of Evil
            (102643, "WON_100", "AT_025"), // Dark Bargain
            (102648, "WON_105", "OG_121"), // Cho'gall
            (102652, "WON_108", "CFM_754"), // Grimy Gadgeteer
            (102654, "WON_110", "CFM_752"), // Stolen Goods
            (102655, "WON_111", "OG_301"), // Ancient Shieldbearer
            (102658, "WON_114", "GVG_056"), // Iron Juggernaut
            (102661, "WON_117", "CFM_643"), // Hobart Grapplehammer
            (102662, "WON_118", "CFM_715"), // Jade Spirit
            (102668, "WON_124", "OG_284"), // Twilight Geomancer
            (102669, "WON_125", "OG_283"), // C'Thun's Chosen
            (102671, "WON_127", "OG_162"), // Disciple of C'Thun
            (102672, "WON_128", "FP1_012"), // Sludge Belcher
            (102674, "WON_130", "CFM_649"), // Kabal Courier
            (102675, "WON_131", "OG_321"), // Crazed Worshipper
            (102677, "WON_133", "BRM_028"), // Emperor Thaurissan
            (102678, "WON_134", "OG_131"), // Twin Emperor Vek'lor
            (102680, "WON_135", "OG_280"), // C'Thun
            (102681, "WON_136", "CFM_902"), // Aya Blackpaw
            (102682, "WON_137", "CFM_685"), // Don Han'Cho
            (102981, "WON_162", "GVG_046"), // King of Beasts
            (102993, "WON_300", "CFM_816"), // Virmen Sensei
            (103109, "WON_302", "OG_202"), // Mire Keeper
            (103193, "WON_303", "CFM_343"), // Jade Behemoth
            (103194, "WON_304", "OG_293"), // Dark Arakkoa
            (103195, "WON_305", "KAR_065"), // Menagerie Warden
            (103196, "WON_306", "GVG_073"), // Cobra Shot
            (103197, "WON_307", "CFM_336"), // Shaky Zipgunner
            (103203, "WON_308", "CFM_760"), // Kabal Crystal Runner
            (103212, "WON_309", "KAR_077"), // Silvermoon Portal
            (103213, "WON_310", "OG_310"), // Steward of Darkshire
            (103214, "WON_311", "LOE_017"), // Keeper of Uldaman
            (103215, "WON_312", "CFM_815"), // Wickerflame Burnbristle
            (103216, "WON_313", "OG_334"), // Hooded Acolyte
            (103217, "WON_314", "GVG_011"), // Shrinkmeister
            (103218, "WON_315", "OG_234"), // Darkshire Alchemist
            (103219, "WON_316", "AT_028"), // Shado-Pan Rider
            (103220, "WON_317", "OG_330"), // Undercity Huckster
            (103221, "WON_318", "AT_034"), // Poisoned Blade
            (103223, "WON_320", "AT_048"), // Healing Wave
            (103224, "WON_321", "AT_050"), // Charged Hammer
            (103225, "WON_322", "OG_302"), // Usher of Souls
            (103226, "WON_323", "EX1_320"), // Bane of Doom
            (103227, "WON_324", "CFM_750"), // Krul the Unshackled
            (103228, "WON_325", "GVG_050"), // Bouncing Blade
            (103229, "WON_326", "CFM_631"), // Brass Knuckles
            (103231, "WON_328", "AT_090"), // Mukla's Champion
            (103232, "WON_329", "BRM_034"), // Blackwing Corruptor
            (103233, "WON_330", "OG_295"), // Cult Apothecary
            (103234, "WON_331", "CFM_321"), // Grimestreet Informant
            (103235, "WON_332", "CFM_852"), // Lotus Agents
            (103236, "WON_333", "OG_311"), // A Light in the Darkness
            (103237, "WON_334", "AT_079"), // Mysterious Challenger
            (103238, "WON_335", "FP1_025"), // Reincarnate
            (103239, "WON_336", "OG_209"), // Hallazeal the Ascended
            (103240, "WON_337", "KAR_091"), // Ironforge Portal
            (103241, "WON_338", "BRM_016"), // Axe Flinger
            (103242, "WON_339", "CFM_756"), // Alley Armorsmith
            (105562, "WON_340", "LOE_012"), // Tomb Pillager
            (105563, "WON_341", "AT_001"), // Flame Lance
            (105566, "WON_342", "AT_015"), // Convert
            (105688, "WON_344", "AT_007"), // Spellslinger
            (105901, "WON_347", "CFM_334"), // Smuggler's Crate
            (106465, "WON_350", "CFM_940"), // I Know a Guy
            (106467, "WON_351", "CFM_325"), // Small-Time Buccaneer
            (106559, "WON_357", "EX1_007"), // Acolyte of Pain
            (106568, "WON_365", "CFM_039"), // Street Trickster
            (106578, "WON_366", "CFM_665"), // Worgen Greaser
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            foreach (var (dbfId, wonId, originalId) in Pairs)
            {
                string origId = originalId;
                register(dbfId, wonId, card =>
                {
                    Card original = Cards.FromId(origId);
                    card.UseBehaviourFrom(original);
                    card.ExcludeFromLegacyRandomPools = true;
                    if (original.ConsumesHistory) card.ConsumesHistory = true;
                    // Street Trickster's frozen tag stays Spell Damage +1; 27.2/37.0 text is +2.
                    if (wonId == "WON_365") card.SetPrintedSpellPower(2);
                    // Malorne (WON_011): preserve originating WON_011 printing (incl. when copied by another minion).
                    if (wonId == "WON_011")
                        card.Power = new Power
                        {
                            DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                            {
                                if (c.BoardZone.IsFull) return;
                                var dormant = (Minion)Entity.FromCard(c, Cards.FromId("WON_011"));
                                DormantRules.PrepareConditionalEntry(dormant);
                                Generic.SummonEntry(g, dormant, EffectSystem.EffectContext.DeathrattlePosition(c, s), s);
                            })
                        };
                    // Anub'arak (WON_076): preserve WON_076 -> WON_076t -> WON_076 printing chain.
                    if (wonId == "WON_076")
                        card.Power = new Power { DeathrattleTask = new SummonTask("WON_076t", SummonSide.DEATHRATTLE) };
                });
            }

            // WON_076t (Nerubian): Deathrattle summons WON_076 Anub'arak.
            register(102751, "WON_076t", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { DeathrattleTask = new SummonTask("WON_076", SummonSide.DEATHRATTLE) };
            });

            // Mire Keeper (WON_302) shares OG_202's Choose One options explicitly (id suffix differs).
            Loader.ChooseOneOptions.Overrides["WON_302"] = new[] { "OG_202a", "OG_202b" };

            // WON_141 shares CORE_WON_141's Menagerie Mug recipe directly (CORE_WON_141 registers later in EffectModules).
            register(102687, "WON_141", card =>
            {
                MenagerieMug.Configure(card);
                card.ExcludeFromLegacyRandomPools = true;
            });
        }
    }
}
