using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// Every row added or upgraded for retail animation coverage (2024-2026 retail XML traces) must fire from its real
// runtime block: each check below drives the card's actual implementation and asserts the pinned retail prefab inside
// the matching history block (block type, effect index, sub-option and trigger keyword). Rows whose retail key the
// engine can never open (never-emitted trigger keywords, combat-only damage, Armor outside the Warchief site) stay
// out of the table instead of being added dead.
internal static class RetailAnimationCoverageProof
{
    [GroupProof("retail-animation-coverage")]
    internal static void Run()
    {
        UpgradedPowerDamage();
        PowerSummonCues();
        DeathrattleSummonCues();
        HandEntryCues();
        DeathrattleHandEntries();
        DrawCues();
        BoardBuffCues();
        SourcePolicyUpgrades();
        TransformCue();
        BroxigarShuffleCue();
        TopFrequencyCues();
        Wave2Cues();
        Wave3Cues();
        Wave4Cues();
        Console.WriteLine("PASS retail animation coverage: every upgraded and added recipe fires from its real block");
    }

    private static void Verify(bool condition, string message) => Core2026Proof.Check(condition, "Retail coverage: " + message);

    // The retail prefab a resolved cue carried, matched inside the block with the exact recipe key fields.
    private static PowerHistorySubSpellStart Cue(Game g, string card, string prefab, BlockType block = BlockType.POWER,
        int subOption = -1, int keyword = 0, int effectIndex = 0)
    {
        PowerHistorySubSpellStart hit = null;
        var blocks = new Stack<PowerHistoryBlockStart>();
        foreach (var entry in g.PowerHistory.Full)
        {
            if (entry is PowerHistoryBlockStart start) blocks.Push(start);
            else if (entry is PowerHistoryBlockEnd) { if (blocks.Count > 0) blocks.Pop(); }
            else if (entry is PowerHistorySubSpellStart cue && blocks.TryPeek(out var current)
                && current.BlockType == block && current.EffectIndex.GetValueOrDefault() == effectIndex
                && current.Index == subOption && current.TriggerKeyword.GetValueOrDefault() == keyword)
            {
                string effectCard = string.IsNullOrEmpty(current.EffectCardId)
                    ? g.IdEntityDic[current.Source].Card.Id : current.EffectCardId;
                if (effectCard == card && cue.SpellPrefabGuid == prefab) { hit = cue; break; }
            }
        }
        Verify(hit != null, card + " fired " + prefab + " inside its " + block + " block (keyword " + keyword
            + ", effect index " + effectIndex + ", sub-option " + subOption + ")");
        return hit;
    }

    // 2025+ retail mismatches: cards whose generic placeholder prefab is replaced by their authored retail one.
    // (Upgraded rows asserted by tests/native-match/ModernSubSpellHistory.cs keep their pinned 37.x recipes here.)
    private static void UpgradedPowerDamage()
    {
        // BE_223 (no resolved targets, from the hero) and BE_258 (one cue per split hit).
        var game = New("BE_223"); var player = game.Player1;
        Play(game, player, "BE_223");
        Cue(game, "BE_223", "ReuseFX_Shadow_Missile_Beam_Small_Super_WithIdle:bb238d677697d26428f69dcf9697992a");

        game = New("BE_258"); player = game.Player1;
        Summon(player.Opponent, "CS2_182");
        Summon(player.Opponent, "CS2_182");
        Play(game, player, "BE_258");
        Cue(game, "BE_258", "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de");
    }

    // Battlecry/played summons that retail authors with their own spawn prefabs.
    private static void PowerSummonCues()
    {
        foreach (var (card, prefab) in new[] {
            ("EDR_780", "ReuseFX_Arcane_OverrideSpawn_Hop_Super:344d741e42819844da4ea3e8f5087814"),
            ("JAIL_200", "ReuseFX_Generic_OverrideSpawn_Hop_Super:0b5c0fba1e5808f4481267e5a53279bf"),
            ("JAIL_735", "ReuseFX_Arcane_OverrideSpawn_Hop_Super:344d741e42819844da4ea3e8f5087814"),
            ("END_005", "ReuseFX_Shadow_OverrideSpawn_Hop_Super_Random:1547bcdb4ecbe114980d9a40c1e76635"),
            ("EDR_840", "ReuseFX_Fel_Fire_OverrideSpawn_RuneCircle_Hop_Super:1ba04d9e14391484ab6316323add5aa4"),
            ("DINO_433", "ReuseFX_Generic_OverrideSpawn_NobleSacrifice_Super_Random:d271d751dd8df004c998e7538a75198e"),
            ("CATA_499", "ReuseFX_Shadow_OverrideSpawn_Hop_Super:03d579b8816edaa43bc7466c3c88911d"),
            ("TIME_059", "ReuseFX_Generic_OverrideSpawn_Hop_Super:0b5c0fba1e5808f4481267e5a53279bf"),
            ("EDR_817", "DALFX_EchoingOoze_OverrideSpawn_Red:4fb0853065cebe941b41e7d30bcd37f7") })
        {
            var g = New(card); var p = g.Player1;
            var before = p.BoardZone.Count;
            Play(g, p, card);
            Cue(g, card, prefab);
            Verify(p.BoardZone.Count > before, card + " summoned its minion(s)");
        }

        // Wildwood Circle (Shatter): give the combined spell to hand so its POWER summon fires directly.
        {
            var g = New("CATA_134"); var p = g.Player1;
            var before = p.BoardZone.Count;
            PlayEntity(g, p, ShatterRules.GiveCombined(p, "CATA_134", p.Hero));
            Cue(g, "CATA_134", "ReuseFX_Nature_OverrideSpawn_Treant_Super:f6fe5e797ddbe48428977b2e5044ea6c");
            Verify(p.BoardZone.Count > before, "CATA_134 summoned its Treants");
        }

        // Web of Deception returns its friendly target and spawns the spider.
        var game = New("EDR_523"); var player = game.Player1;
        var ally = Summon(player, "CS2_182");
        Play(game, player, "EDR_523", ally);
        Verify(ally.Zone == player.HandZone, "EDR_523 returned the target to hand");
        Cue(game, "EDR_523", "ReuseFX_Beast_OverrideSpawn_SpiderWebs_Super_Quick:16823eb365e445646ae66cdaf6ab1013");
    }

    // Deathrattle and trigger summons, keyed by their block (DEATHRATTLE keyword or plain trigger, retail slot).
    private static void DeathrattleSummonCues()
    {
        // EDR_892 is verified below with its prerequisite graveyard death.
        foreach (var (card, prefab, keyword, effectIndex) in new[] {
            ("TIME_058", "ReuseFX_Undead_OverrideSpawn_Mist_Super_Random:dd649768ce34a5442a7e45f56d2db87c", (int)GameTag.DEATHRATTLE, 0),
            ("TIME_017", "ReuseFX_Mech_OverrideSpawn_Gears_Super:2de6273d2a3925f43930870213e133f7", (int)GameTag.DEATHRATTLE, 0),
            ("DINO_410", "DINOFX_TheEggofKhelos_Deathrattle_SpawntoHand:730f7f3f3bfbfc14b80aa628e8c02cc6", (int)GameTag.DEATHRATTLE, 0),
            ("TLC_468", "ReuseFX_Tar_OverrideSpawn_Super:39a9206ab5815bf4ea487188b3884df7", (int)GameTag.DEATHRATTLE, 2) })
        {
            var g = New(card); var p = g.Player1;
            int before = p.BoardZone.Count;
            Kill(g, Summon(p, card));
            Cue(g, card, prefab, BlockType.TRIGGER, keyword: keyword, effectIndex: effectIndex);
            Verify(p.BoardZone.Count > before, card + " summoned through its deathrattle");
        }

        // Longneck Egg: its token spawn and its FangRoar board buff on the surviving friendly minion.
        var game = New("DINO_130"); var player = game.Player1;
        Summon(player, "CS2_182");
        var egg = Summon(player, "DINO_130");
        int board = player.BoardZone.Count;
        Kill(game, egg);
        Cue(game, "DINO_130", "ReuseFX_Generic_OverrideSpawn_Egg_Super:d8a64384821071e488b065f82129fad9",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Cue(game, "DINO_130", "ReuseFX_Beast_BuffImpact_FangRoar_Gold_Super:55bb2666d2ef8ac45869f7ae2f5259a5",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(player.BoardZone.Count == board, "DINO_130 replaced itself with the token");

        // EDR_891 (a 5 Cost body) revives a dead friendly (4)-or-less Cost deathrattle minion, Unstable Ghoul,
        // at retail slot 1.
        game = New("EDR_891"); player = game.Player1;
        Kill(game, Summon(player, "GVG_076"));
        var felhunter = Summon(player, "EDR_891");
        int felhunterBoard = player.BoardZone.Count;
        Kill(game, felhunter);
        Cue(game, "EDR_891", "ReuseFX_Fel_Fire_OverrideSpawn_RuneCircle_Hop_Super:1ba04d9e14391484ab6316323add5aa4",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, effectIndex: 1);
        Verify(player.BoardZone.Count > felhunterBoard, "EDR_891 revived the dead (4)-or-less Cost deathrattle minion");

        // EDR_892 revives a friendly (5)+ Cost deathrattle death: Sneed's Old Shredder.
        game = New("EDR_892"); player = game.Player1;
        Kill(game, Summon(player, "CORE_GVG_114"));
        int felbats = player.BoardZone.Count;
        Kill(game, Summon(player, "EDR_892"));
        Cue(game, "EDR_892", "ReuseFX_Fel_DemonHunter_OverrideSpawn_FlyIn_Super:ce0af23fef2600d46a2edcb017c24197",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(player.BoardZone.Count > felbats, "EDR_892 revived the dead (5)+ Cost deathrattle minion");

        // Setesh's timer golem rises on the second owner turn start, at its retail TRIGGER_VISUAL slot 1.
        game = New("BE_557"); player = game.Player1;
        Play(game, player, "BE_557");
        End(game); End(game); End(game); End(game);
        Cue(game, "BE_557e2", "BE_557_Setesh_OverrideSpawn_Super:55424eb5b13b9074e997bcf3293d796d",
            BlockType.TRIGGER, effectIndex: 1);
        Verify(player.BoardZone.Any(m => m.Card.Id == "BE_561t"), "Setesh's golem is on the board");

        // Granted Deathrattles on a minion with a TriggerEffectSlots entry must stay at effectIndex 0 (never inherit
        // the host minion's own Deathrattle slot override).
        game = New("EDR_891"); player = game.Player1;
        Kill(game, Summon(player, "GVG_076"));
        var grantedHost = Summon(player, "EDR_891");
        Generic.AddEnchantmentBlock(game, Cards.FromId("CATA_134e"), grantedHost, grantedHost);
        int cursor = game.PowerHistory.Full.Count;
        Kill(game, grantedHost);
        var drBlocks = game.PowerHistory.Full.Skip(cursor).OfType<PowerHistoryBlockStart>()
            .Where(b => b.BlockType == BlockType.TRIGGER && b.TriggerKeyword == (int)GameTag.DEATHRATTLE && b.Source == grantedHost.Id).ToArray();
        Verify(drBlocks.Any(b => b.Target == 0 && b.EffectIndex == 1), "EDR_891 own Deathrattle keeps slot 1");
        Verify(drBlocks.Any(b => b.Target != 0 && b.EffectIndex == 0), "granted Deathrattle on EDR_891 stays at slot 0");
    }

    // Battlecry hand entries retail authors with a spawn-to-hand prefab.
    private static void HandEntryCues()
    {
        foreach (var (card, prefab) in new[] {
            ("CORE_EX1_193", "ReuseFX_SpawnToHand_Void_Magic:94e4bf03acd8eda41b868fcee5c41989"),
            ("JAIL_474", "ReuseFX_Generic_SpawnToHand_NoFX_Super:c61f30a3c08282d43ad7008c180d9e4c"),
            ("CATA_EVENT_000", "ReuseFX_Fire_SpawnToHand_Motes_Super:9380d9f26f72fce4f9f3ff33cd378f31"),
            ("EDR_846", "EDRFX_Shaladrassil_CardsInHand_OverrideSpawn_Corrupted:9c233ed458825a9438c90e15c5ea3332"),
            ("EDR_527", "EDR527_Ashamane_SpawnToHand:0ce4b5f17857f4d4789ace2bd95aec99"),
            ("MEND_046", "MENDFX_BashanaRunetotem_SpawntoHand:3f751435c692826459dc7859fd8fab02"),
            ("EDR_999", "ReuseFX_Water_SpawnToHand_Splash_Super:5bcc6fa141f56074a9317c7c44b82cea"),
            ("JAIL_504", "JAILFX_AyaLotusKingpin_SpawntoHand:cab49f3e699b5f3448c020c9247e6aad"),
            ("CATA_140", "CATAFX_MerithraoftheDream_SpawntoHand:c0087a4a5da5080458cf61c594d14159") })
        {
            var g = New(card); var p = g.Player1;
            int before = p.HandZone.Count;
            Play(g, p, card);
            if (p.Choice != null) PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Cue(g, card, prefab);
            Verify(p.HandZone.Count > before, card + " stocked the hand");
        }

        // Cold Snap freezes its enemy target and hands a frost spell.
        var game = New("JAIL_125"); var player = game.Player1;
        var frozen = Summon(player.Opponent, "CS2_182");
        Play(game, player, "JAIL_125", frozen);
        Cue(game, "JAIL_125", "ReuseFX_Frost_SpawnToHand_Super:8177fb30f35593a4fbab81b672aa1895");

        // Alter Time's collected discover picks enter hand with the retail shimmer.
        game = New("TIME_857"); player = game.Player1;
        Play(game, player, "TIME_857");
        Verify(player.Choice != null, "TIME_857 waits for its first pick");
        PlayerDecisionProof.Answer(game, player.Choice.Choices[0]);
        PlayerDecisionProof.Answer(game, player.Choice.Choices[0]);
        Cue(game, "TIME_857", "ReuseFX_Arcane_SpawnToHand_Shimmer_Super:aeec3b57b54c55f4c9443cb0f7a7ba8d");

        // Low Security Wing draws through its location activation.
        game = New("JAIL_987"); player = game.Player1;
        var wing = (BoardObject)Entity.FromCard(player, Cards.FromId("JAIL_987"), zone: player.BoardZone);
        wing[GameTag.EXHAUSTED] = 0;
        int hand = player.HandZone.Count;
        Verify(game.Process(player.Options().OfType<ActivateLocationTask>().Single(t => t.Source?.Id == wing.Id)),
            "JAIL_987 activation accepted");
        Cue(game, "JAIL_987", "ReuseFX_Generic_SpawnToHand_NoFX_Super:c61f30a3c08282d43ad7008c180d9e4c");
        Verify(player.HandZone.Count > hand, "JAIL_987 drew its minion");
    }

    // Deathrattle hand entries, keyed to the DEATHRATTLE TRIGGER block.
    private static void DeathrattleHandEntries()
    {
        foreach (var (card, prefab, effectIndex, deckCard) in new[] {
            ("BE_703", "BE_703_FAB_SpawnToHand_Super:a3e243ad62663344aa872b1549bca26b", 1, "BE_013"),
            ("JAIL_447", "ReuseFX_Sneaky_SpawnToHand_Super:6a3f8619ddd2b984f8d41ba4ea846181", 0, null),
            ("TIME_613", "ReuseFX_Frost_DeathKnight_SpawnToHand_Super:413b47febba1e9243b77f96fab87f0f9", 0, null),
            ("TLC_469", "ReuseFX_Fel_Fire_SpawnToHand_Super:5603461e63e5a95468639fa89d222c1e", 0, null),
            ("TLC_814", "ReuseFX_Holy_SpawnToHand_Minion_Super:aa68eb34b7762164f9c6fc82e2c6602d", 0, null),
            ("TIME_444", "ReuseFX_Fel_DemonHunter_SpawnToHand_Super:f4caefa1864caf445b6d3a95de5be954", 0, null) })
        {
            var g = New(card); var p = g.Player1;
            if (deckCard != null) Entity.FromCard(p, Cards.FromId(deckCard), zone: p.DeckZone);
            int before = p.HandZone.Count;
            if (Cards.FromId(card).Type == CardType.WEAPON)
            {
                // A weapon's deathrattle fires when it breaks off the equipped hero.
                var weapon = (Weapon)Play(g, p, card);
                weapon.Damage = weapon.Durability;
                g.DeathProcessingAndAuraUpdate();
            }
            else Kill(g, Summon(p, card));
            Cue(g, card, prefab, BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, effectIndex: effectIndex);
            Verify(p.HandZone.Count > before, card + " stocked the hand on death");
        }

        // CAP_004's deathrattle draws for the opponent, from the dying minion's own block.
        var game = New("CAP_004"); var player = game.Player1;
        int opponentHand = player.Opponent.HandZone.Count;
        Kill(game, Summon(player, "CAP_004"));
        Cue(game, "CAP_004", "OGFX_NatPagle_AE_FX_Dark:e37d0537879b5d146a8a3fe5136cd994",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(player.Opponent.HandZone.Count == opponentHand + 2, "CAP_004 drew two for the opponent");

        // The Everburning Phoenix returns from its end-of-turn timer.
        game = New("FIR_919"); player = game.Player1;
        Kill(game, Summon(player, "FIR_919"));
        End(game);
        Cue(game, "FIR_919e", "ReuseFX_Sneaky_SpawnToHand_Super:6a3f8619ddd2b984f8d41ba4ea846181", BlockType.TRIGGER);
        Verify(player.HandZone.Any(c => c.Card.Id == "FIR_919"), "FIR_919 returned to hand");

        // Soldier of Sinestra stocks its Herald minion on arrival.
        game = New("CATA_158t"); player = game.Player1;
        Summon(player, "CATA_158t");
        Cue(game, "CATA_158t", "ReuseFX_Generic_SpawnToHand_NoFX_Super:c61f30a3c08282d43ad7008c180d9e4c",
            BlockType.TRIGGER);
        Verify(player.HandZone.Count > 0, "CATA_158t stocked a Herald minion");
    }

    // Real deck draws retail authors with a draw-impact prefab.
    private static void DrawCues()
    {
        // EDR_251 is verified below with its specific deck stocking.
        foreach (var (card, prefab) in new[] {
            ("JAIL_377", "ReuseFX_Holy_BuffImpact_ManaGain_Hero_Super:9abe2b276b167a9459cc37d1d50b1660"),
            ("JAIL_514", "ReuseFX_Shadow_BuffImpact_ArcaneRunes_Super:3e8c05e55b3875c449b0e807a88a93cd"),
            ("TIME_715", "ReuseFX_Physical_AE_CommandingShout_Super_SourceHero:70adf23f3582c2448a02bd36c864f0aa"),
            ("TLC_236", "ReuseFX_Nature_BuffImpact_GrantMana_WildGrowth_Super_SourceHero:f055f89455165904eb15020dc9f6df51") })
        {
            var g = New(card); var p = g.Player1;
            int before = p.HandZone.Count;
            Play(g, p, card);
            Cue(g, card, prefab);
            Verify(p.HandZone.Count > before, card + " drew from the deck");
        }

        // EDR_251 and EDR_572 draw specific deck cards, so their decks are stocked first.
        var game = New("EDR_251"); var player = game.Player1;
        for (int i = 0; i < 5; i++) Entity.FromCard(player, Cards.FromId("CS2_029"), zone: player.DeckZone);
        int hand = player.HandZone.Count;
        Play(game, player, "EDR_251");
        Cue(game, "EDR_251", "ReuseFX_Holy_BuffImpact_Shield_Hero_Super:289141a353c617547893eda805d8bf1e");
        Verify(player.HandZone.Count == hand + 1, "EDR_251 drew its deck spell");

        game = New("EDR_572"); player = game.Player1;
        Entity.FromCard(player, Cards.FromId("BOT_066"), zone: player.DeckZone);
        Entity.FromCard(player, Cards.FromId("BOT_066"), zone: player.DeckZone);
        hand = player.HandZone.Count;
        Kill(game, Summon(player, "EDR_572"));
        Cue(game, "EDR_572", "ReuseFX_Generic_DrawAndHold_Purple_FriendlySide_Super:9d1d535697b02bd42ad1bcb52d8e3faf",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(player.HandZone.Count == hand + 2, "EDR_572 drew its dragons");

        game = New("JAIL_503"); player = game.Player1;
        hand = player.HandZone.Count;
        var whip = (Weapon)Play(game, player, "JAIL_503");
        whip.Damage = whip.Durability;
        game.DeathProcessingAndAuraUpdate();
        Cue(game, "JAIL_503", "ReuseFX_Generic_Impact_GoldCoins_Super:636e6c2d37fdf2945b2232ef7ba20145",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(player.HandZone.Count == hand + 1, "JAIL_503 drew on death");
    }

    // Battlecry board buffs with their authored buff-impact prefabs.
    private static void BoardBuffCues()
    {
        foreach (var (card, prefab, friendly) in new[] {
            ("EDR_252", "ReuseFX_Holy_Impact_Debuff_Humility_Super:2bb2733dfe57c584291f7c50c5a24f97", false),
            ("JAIL_447t", "ReuseFX_Sneaky_BuffImpact_Conceal_Super_WithIdle:0c6778c2edae99645993a1c561a85ec6", true),
            ("JAIL_913", "ReuseFX_Holy_BuffImpact_Heal_Large_IntenseGlow_Super_WithIdle:28df1bb4444584d3191e40815ef99b9c", true) })
        {
            var g = New(card); var p = g.Player1;
            var target = Summon(friendly ? p : p.Opponent, "CS2_182");
            int before = target.AttackDamage;
            Play(g, p, card, target);
            Cue(g, card, prefab);
            Verify(target.AttackDamage != before, card + " changed the target's stats");
        }

        // Entropic Continuity buffs every friendly minion.
        var game = New("TIME_026"); var player = game.Player1;
        Summon(player, "CS2_182");
        Summon(player, "CS2_182");
        Play(game, player, "TIME_026");
        Cue(game, "TIME_026", "ReuseFX_Lightning_BuffImpact_Sparks_Small_Super:49ac4ae80b0713c40ab2a3b5c03a6308");

        // Dreamwarden buffs itself after its draw; its condition needs a non-original deck card.
        game = New("EDR_256"); player = game.Player1;
        Entity.FromCard(player, Cards.FromId("CS2_029"), zone: player.DeckZone);
        var warden = (Minion)Play(game, player, "EDR_256");
        Cue(game, "EDR_256", "ReuseFX_Arcane_BuffImpact_Shimmer_Super:a2e960b830e9d674a8ef16a644c6927f");
        Verify(warden.AttackDamage > 0, "EDR_256 buffed itself");

        // Spirit of the Kaldorei needs a used hero power, then buffs itself.
        game = New("FIR_777"); player = game.Player1;
        player.BaseMana = 10; player.UsedMana = 0;
        Verify(game.Process(HeroPowerTask.Any(player, player.Hero)), "hero power used");
        var spirit = (Minion)Play(game, player, "FIR_777");
        Cue(game, "FIR_777", "ReuseFX_Arcane_BuffImpact_Super_Quick:44764170a50b3484984807e51f67074e");
        Verify(spirit.AttackDamage >= 4, "FIR_777 buffed itself");
    }

    // Two pinned rows whose retail source policy is the played card, not the hero.
    private static void SourcePolicyUpgrades()
    {
        var g = New("EDR_810"); var p = g.Player1;
        var infestor = Play(g, p, "EDR_810");
        var cue = Cue(g, "EDR_810", "DALFX_EchoingOoze_OverrideSpawn_Red:4fb0853065cebe941b41e7d30bcd37f7");
        Verify(cue.Source == infestor.Id, "EDR_810's echo spawn starts at the played card");

        g = New(CardClass.DEATHKNIGHT, corpses: true); p = g.Player1;
        var undead = Summon(p, "HERO_11bpt");
        var sidekick = Play(g, p, "RLK_958", undead);
        cue = Cue(g, "RLK_958", "ReuseFX_Necrotic_DeathKnight_BuffImpact_Small_Super:826a514f97c88fd47bc3fb4b526660d2");
        Verify(cue.Source == sidekick.Id, "RLK_958's buff impact starts at the played spell");
        Verify(undead.AttackDamage > 0, "RLK_958 buffed the undead");
    }

    // CATA_200 (Agent of the Old Ones): its chosen-hand-card battlecry transform carries the retail transform impact.
    private static void TransformCue()
    {
        var g = New("CATA_200"); var p = g.Player1;
        Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.HandZone);
        Play(g, p, "CATA_200");
        Verify(p.Choice != null, "CATA_200 waits for its hand pick");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "CATA_200", "ReuseFX_Warlock_Impact_Transform_CardInHand_Super:182bcd179430af94fa5bff3f858a231b");
        Verify(g.PowerHistory.Full.OfType<PowerHistorySubSpellStart>()
            .Count(s => s.SpellPrefabGuid == "ReuseFX_Warlock_Impact_Transform_CardInHand_Super:182bcd179430af94fa5bff3f858a231b") == 1,
            "CATA_200 emits its transform cue exactly once");
        Verify(p.HandZone.Any(c => c.Card.Id == "GAME_005"), "CATA_200 transformed its chosen hand card into a Coin");
    }

    // The Deathrattle Demons shuffle their next-stage Broxigar portal with retail's authored deck-spawn scope,
    // sourced at the world (source 0) exactly as retail sends it.
    private static void BroxigarShuffleCue()
    {
        var g = New("TIME_020t2t"); var p = g.Player1;
        var demon = Summon(p, "TIME_020t2t");
        Kill(g, demon);
        var cue = Cue(g, "TIME_020t2t", "TIME_020_Broxigar_Fab_SpawnToDeck_DeckAE_Super:8e5639b3ab243e843ac64bf11c055353",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(cue.Source == 0, "Broxigar's shuffle scope starts at the world");
        Verify(p.Opponent.DeckZone.Any(c => c.Card.Id == "TIME_020t3"), "TIME_020t2t shuffled TIME_020t3 into the deck");
    }

    // Dec 22 top-frequency pass: added rows and prefab upgrades fire from their real blocks.
    private static void TopFrequencyCues()
    {
        // Infestation stocks two Stingers with the retail spawn-to-hand cue.
        var g = New("TLC_902"); var p = g.Player1;
        int hand = p.HandZone.Count;
        Play(g, p, "TLC_902");
        Cue(g, "TLC_902", "ReuseFX_Fel_DemonHunter_SpawnToHand_Super:f4caefa1864caf445b6d3a95de5be954");
        Verify(p.HandZone.Count == hand + 2 && p.HandZone.Count(c => c.Card.Id == "TLC_630t") == 2,
            "TLC_902 stocked two Stingers");

        // Lotus Bookie's deathrattle hands the Coin with the retail gold-coin spawn.
        g = New("JAIL_720"); p = g.Player1;
        Kill(g, Summon(p, "JAIL_720"));
        Cue(g, "JAIL_720", "ReuseFX_Generic_SpawnToHand_GoldCoins_Super:e6978b2152485de41a61d8be064e951c",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(p.HandZone.Any(c => c.Card.Id == "GAME_005"), "JAIL_720 stocked the Coin");

        // Eredar Deceptor summons on its owner's draws from its own trigger block.
        g = New("CORE_TTN_843"); p = g.Player1;
        Play(g, p, "CORE_TTN_843");
        End(g); End(g);
        Cue(g, "CORE_TTN_843", "ReuseFX_Fel_DemonHunter_OverrideSpawn_FlyIn_Super:ce0af23fef2600d46a2edcb017c24197",
            BlockType.TRIGGER);
        Verify(p.BoardZone.Any(m => m.Card.Id == "TTN_843t1"), "CORE_TTN_843 summoned on a friendly draw");

        // Dark Bribe's draw-and-give carries the retail card-draw impact from the draw itself.
        g = New("JAIL_206"); p = g.Player1;
        Play(g, p, "JAIL_206");
        Cue(g, "JAIL_206", "ReuseFX_Shadow_DemonHunter_BuffImpact_CardDraw_Small_Super:9fee677b5b73a29459116b94d432869a");
        if (p.Choice != null) PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);

        // Upgraded damage prefabs and TLC_630t's added summon cue, each from the card's own POWER block.
        foreach (var (card, prefab, damaged, combo) in new[] {
            ("CATA_585", "ReuseFX_Fire_Missile_FlameLance_Super_Simultaneous_WithIdle:8d01055b22b914857af2e4ed626e9da5", true, false),
            ("FIR_939", "ReuseFX_Fire_Missile_Fireball_Medium_Super_WithIdle:51d6054957684c843a3a3a9f6d3eba08", false, false),
            ("CATA_485", "ReuseFX_Frost_Missile_Lance_Small_Super_Simultaneous_WithIdle:ddcb6ae38641fe44cb0cf4a27b211379", false, false),
            ("CATA_785", "ReuseFX_Shadow_Missile_Beam_Small_Super_WithIdle:bb238d677697d26428f69dcf9697992a", false, true),
            ("TLC_630t", "ReuseFX_Earth_OverrideSpawn_GroundCrack_Hop_Super_Random_Quick:cb8a0461e7197c74bb95c15af0bf0620", false, false),
            ("TLC_630t", "ReuseFX_Physical_DemonHunter_Missile_Glaive_Small_Super:636507efb4db26a4a9437ed0561e110e", false, false) })
        {
            var game = New(card); var player = game.Player1;
            var enemy = Summon(player.Opponent, "CS2_182");
            if (damaged) enemy.Damage = 1;
            if (combo) Play(game, player, "GAME_005");
            Play(game, player, card, enemy);
            Cue(game, card, prefab);
            if (player.Choice != null) PlayerDecisionProof.Answer(game, player.Choice.Choices[0]);
        }
    }

    // Dec 23 Wave 2 high-frequency pass: summon, create, draw, heal and damage cues fire from their real blocks.
    private static void Wave2Cues()
    {
        // Soothsayer's deathrattle heals its damaged hero and summons a six-cost minion, each with its retail cue.
        var g = New("JAIL_912"); var p = g.Player1;
        p.Hero.Damage = 6;
        int health = p.Hero.Health;
        int board = p.BoardZone.Count;
        Kill(g, Summon(p, "JAIL_912"));
        Cue(g, "JAIL_912", "ReuseFX_Shadow_OverrideSpawn_Spirit_Super:1f449f45670cf08458b162abb67ca423",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Cue(g, "JAIL_912", "ReuseFX_Shadow_Priest_BuffImpact_Heal_Small_Super_WithIdle:b993d06d47cf6ab4e9572a3b6d8e488b",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(p.Hero.Damage == 0 && p.Hero.Health > health, "JAIL_912 healed its hero");
        Verify(p.BoardZone.Count > board, "JAIL_912 summoned its six-cost minion");

        // Hook'n'Heave hands a discovered Pirate and summons two Cannoneers.
        g = New("CAP_105"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "CAP_105");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "CAP_105", "CAPFX_CaptainCrowley_OverrideSpawn_Super:446a71feee5d0054698edc6e4453a37b");
        Verify(p.BoardZone.Count == board + 2, "CAP_105 summoned its two Cannoneers");

        // The Jade Coin spends itself on the retail jade golem spawn.
        g = New("JAIL_504t"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "JAIL_504t");
        Cue(g, "JAIL_504t", "CFMFX_JadeGolem_OverrideSpawn:97af83cd6dafbe748a79c92a2f244f41");
        Verify(p.BoardZone.Count > board, "JAIL_504t summoned its jade golem");

        // Spire of Solitude summons a demon sized to the hand from its location activation.
        g = New("JAIL_511"); p = g.Player1;
        var spire = (BoardObject)Play(g, p, "JAIL_511");
        Add(p, "CS2_182");
        spire[GameTag.EXHAUSTED] = 0;
        board = p.BoardZone.Count;
        Verify(g.Process(p.Options().OfType<ActivateLocationTask>().Single(t => t.Source?.Id == spire.Id)),
            "JAIL_511 activation accepted");
        Cue(g, "JAIL_511", "ReuseFX_Generic_OverrideSpawn_FlyIn_Super_Random_Quick:6f2ee64c987206042bf9342df744ee23");
        Verify(p.BoardZone.Count > board, "JAIL_511 summoned its hand-sized demon");

        // Mother Duck broods three ducklings around herself.
        g = New("EDR_492"); p = g.Player1;
        Play(g, p, "EDR_492");
        Cue(g, "EDR_492", "ReuseFX_Water_OverrideSpawn_Hop_Super_Random:34b7846c67fc0e142bb532d38fdf248b");
        Verify(p.BoardZone.Count(m => m.Card.Id == "EDR_492t") == 3, "EDR_492 brooded its three ducklings");

        // Sigil of the Seas opens on the owner's next turn start from its retained spell trigger.
        g = New("CATA_528"); p = g.Player1;
        Play(g, p, "CATA_528");
        End(g); End(g);
        Cue(g, "CATA_528", "WCFX_SigilOfSummoning_OverrideSpawn:9c38df036cc70904285a9b6a3526f677",
            BlockType.TRIGGER, keyword: 1749);
        Verify(p.BoardZone.Any(m => m.Card.Id == "CATA_528t"), "CATA_528 opened its sigil");

        // Corpse Cannon's ghoul rises after the hero's weapon swing.
        g = New("JAIL_450"); p = g.Player1;
        Play(g, p, "JAIL_450");
        board = p.BoardZone.Count;
        Verify(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "JAIL_450 hero swing accepted");
        Cue(g, "JAIL_450", "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromGround_Super_Random:42069975192ed4a4fb2d84d4925509b7",
            BlockType.TRIGGER);
        Verify(p.BoardZone.Count > board, "JAIL_450 summoned its ghoul");

        // Twilight Egg's deathrattle hatches the whelp it matured.
        g = New("CATA_210"); p = g.Player1;
        var egg = Summon(p, "CATA_210");
        End(g); End(g);
        Kill(g, egg);
        Cue(g, "CATA_210", "ReuseFX_Generic_OverrideSpawn_FlyIn_Super_Random_Quick:6f2ee64c987206042bf9342df744ee23",
            BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        Verify(p.BoardZone.Any(m => m.Card.Id == "CATA_210t"), "CATA_210 hatched its whelp");

        // Horn of Feasting calls its raptor pack.
        g = New("DINO_136"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "DINO_136");
        Cue(g, "DINO_136", "ReuseFX_Beast_OverrideSpawn_Paw_Super_Random:110e3d741c15e0341a4c58d37c9828b5");
        Verify(p.BoardZone.Count(m => m.Card.Id == "DINO_136t") == 3, "DINO_136 called its raptors");

        // Spellweaver's Brilliance lands its arcane apprentice.
        g = New("CATA_452"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "CATA_452");
        Cue(g, "CATA_452", "ReuseFX_Arcane_OverrideSpawn_Hop_Super:344d741e42819844da4ea3e8f5087814");
        Verify(p.BoardZone.Count > board, "CATA_452 summoned its apprentice");

        // Ritual of Life revives its discovered minion onto the board.
        g = New("DINO_426"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "DINO_426");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "DINO_426", "ReuseFX_Holy_Gold_OverrideSpawn:94302aa25c6d20f43a96ae47599d1df2");
        Verify(p.BoardZone.Count > board, "DINO_426 revived its discovered minion");

        // Torch copies itself with the overkill when the fire burns past the target's remaining Health.
        g = New("CATA_585"); p = g.Player1;
        var kindling = Summon(p.Opponent, "CS2_182");
        kindling.BaseHealth = 2; kindling.Damage = 1;
        Play(g, p, "CATA_585", kindling);
        Cue(g, "CATA_585", "ReuseFX_Fire_SpawnToHand_Motes_Super:9380d9f26f72fce4f9f3ff33cd378f31");
        Verify(p.HandZone.Any(c => c.Card.Id == "CATA_585"), "CATA_585 stocked its overkill copy");

        // First Flame leaves the second flame in hand.
        g = New("CORE_SW_108"); p = g.Player1;
        var flame = Summon(p.Opponent, "CS2_182");
        Play(g, p, "CORE_SW_108", flame);
        Cue(g, "CORE_SW_108", "ReuseFX_Fire_SpawnToHand_Motes_Super:9380d9f26f72fce4f9f3ff33cd378f31");
        Verify(p.HandZone.Any(c => c.Card.Id == "SW_108t"), "CORE_SW_108 stocked the second flame");

        // Winterspring Whelp discovers a one-cost spell into the hand.
        g = New("CATA_484"); p = g.Player1;
        Play(g, p, "CATA_484");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "CATA_484", "ReuseFX_Frost_SpawnToHand_Super:8177fb30f35593a4fbab81b672aa1895");

        // Cannonmaster loads its cannoneer.
        g = New("CAP_107"); p = g.Player1;
        Play(g, p, "CAP_107");
        Cue(g, "CAP_107", "ReuseFX_Generic_SpawnToHand_NoFX_Super:c61f30a3c08282d43ad7008c180d9e4c");
        Verify(p.HandZone.Any(c => c.Card.Id == "CAP_107t"), "CAP_107 loaded its cannoneer");

        // Ritual of Power stocks two herald tokens.
        g = New("CATA_561"); p = g.Player1;
        Play(g, p, "CATA_561");
        Cue(g, "CATA_561", "ReuseFX_Lightning_SpawnToHand_Super:422bf053f1480c942b54ff2e696c8027");
        Verify(p.HandZone.Count(c => c.Card.Id == "CATA_561t") == 2, "CATA_561 stocked two heralds");

        // Deadly Bribe pays the opponent's Coin for the destroyed minion.
        g = New("CATA_EVENT_402"); p = g.Player1;
        var bribe = Summon(p.Opponent, "CS2_182");
        Play(g, p, "CATA_EVENT_402", bribe);
        Cue(g, "CATA_EVENT_402", "ReuseFX_Generic_SpawnToHand_GoldCoins_Super:e6978b2152485de41a61d8be064e951c");
        Verify(bribe.Zone == p.Opponent.GraveyardZone, "CATA_EVENT_402 destroyed its victim");
        Verify(p.Opponent.HandZone.Any(c => c.Card.Id == "GAME_005"), "CATA_EVENT_402 paid the Coin");

        // Thunderquake stuns the board and stocks its follow-up in hand.
        g = New("TIME_215"); p = g.Player1;
        Play(g, p, "TIME_215");
        Cue(g, "TIME_215", "BaconFX_Lightning_SpawnToHand_Super_Fast:293da386153094e428b8b354616d2aca");
        Verify(p.HandZone.Any(c => c.Card.Id == "TIME_218"), "TIME_215 stocked its follow-up");

        // Holy Embrace heals its damaged hero and stocks the dark answer, both with retail cues.
        g = New("JAIL_941"); p = g.Player1;
        p.Hero.Damage = 6;
        Play(g, p, "JAIL_941", p.Hero);
        Cue(g, "JAIL_941", "ReuseFX_Shadow_SpawnToHand_Super:a9d757d1dd2445340b973453f552679a");
        Cue(g, "JAIL_941", "ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c");
        Verify(p.HandZone.Any(c => c.Card.Id == "JAIL_941t"), "JAIL_941 stocked the dark answer");

        // Contraband Wands stock three wands.
        g = New("JAIL_312"); p = g.Player1;
        Play(g, p, "JAIL_312");
        Cue(g, "JAIL_312", "ReuseFX_Arcane_SpawnToHand_Shimmer_Super:aeec3b57b54c55f4c9443cb0f7a7ba8d");
        Verify(p.HandZone.Count(c => c.Card.Id == "EX1_277") == 3, "JAIL_312 stocked three wands");

        // Broxigar's Last Stand draws on its casualties, wave impact and draw each with their cue.
        g = New("CATA_526"); p = g.Player1;
        var casualty = Summon(p.Opponent, "CS2_182");
        casualty.BaseHealth = 1;
        int hand = p.HandZone.Count;
        Play(g, p, "CATA_526");
        Cue(g, "CATA_526", "ReuseFX_Fel_DemonHunter_AE_Shockwave_Small_BothSides_Super:8d7d4fcf0635dbb46be3326b4df922e9");
        Cue(g, "CATA_526", "ReuseFX_Fel_DemonHunter_BuffImpact_CardDraw_Small_Super:425f23a1c2069a9419bc4bff0c753427");
        Verify(p.HandZone.Count == hand + 1, "CATA_526 drew on its casualty");

        // Waveshaping draws its discovered deck card.
        g = New("TIME_701"); p = g.Player1;
        Play(g, p, "TIME_701");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "TIME_701", "ReuseFX_Water_BuffImpact_Heal_Super:80e4fa2f87fa73a4c9702a5f6a666f59");

        // Stormfury's elemental storms the enemy board.
        g = New("JAIL_805t"); p = g.Player1;
        Summon(p.Opponent, "CS2_182");
        Play(g, p, "JAIL_805t");
        Cue(g, "JAIL_805t", "ReuseFX_Lightning_AE_LightningStorm_OpponentSide_Super:04445cfd602e0394d94e247d073a140a");

        // Molten Gold's elemental lance burns its target down.
        g = New("JAIL_801t"); p = g.Player1;
        var target = Summon(p.Opponent, "CS2_182");
        Play(g, p, "JAIL_801t", target);
        Cue(g, "JAIL_801t", "ReuseFX_Fire_Missile_FlameLance_Super_Simultaneous_WithIdle:8d01055b22b914857af2e4ed626e9da5");
        Verify(target.Damage == 4, "JAIL_801t dealt 4 damage to its target");
    }

    // Dec 23 Wave 3 engine-hook pass: destroy, silence, equip-weapon, mana, armor and transform cues fire from their real blocks.
    private static void Wave3Cues()
    {
        // Cultist Map's discovered deck card is drawn with the retail conceal draw cue.
        var g = New("TLC_515"); var p = g.Player1;
        int hand = p.HandZone.Count;
        Play(g, p, "TLC_515");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "TLC_515", "ReuseFX_Sneaky_BuffImpact_Conceal_Super:219a333faf1f437438fd20c26e92d798");
        Verify(p.HandZone.Count == hand + 1, "TLC_515 drew its discovered card");

        // Mountain Map draws its discovered minion with the retail spirit draw cue.
        g = New("TLC_464"); p = g.Player1;
        hand = p.HandZone.Count;
        Play(g, p, "TLC_464");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "TLC_464", "ReuseFX_Nature_BuffImpact_Spirit_Blue_Super:2dc9ff255ed240a40b852822fedb979b");
        Verify(p.HandZone.Count == hand + 1, "TLC_464 drew its discovered minion");

        // Enduring Roach refreshes two mana crystals on the hero power from its INSPIRE trigger.
        g = New(CardClass.SHAMAN); p = g.Player1;
        Summon(p, "END_008");
        int used = p.UsedMana;
        var heroPower = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Verify(g.Process(heroPower), "END_008 hero power used");
        Cue(g, "END_008", "ReuseFX_Nature_BuffImpact_GrantMana_Innervate_Super_Quick_SourceHero:ecb0b427c8873be408999a5786ea260d",
            BlockType.TRIGGER);
        Verify(p.UsedMana == used, "END_008 refreshed its hero power's two mana crystals");

        // Felwood Treant banks a temporary mana crystal when its holding condition is not met yet.
        g = New("CATA_131"); p = g.Player1;
        int temp = p.TemporaryMana;
        Play(g, p, "CATA_131");
        Cue(g, "CATA_131", "Innervate_Untargeted_Hero_FX_Fast:ecb0b427c8873be408999a5786ea260d");
        Verify(p.TemporaryMana == temp + 1, "CATA_131 granted its temporary mana crystal");

        // Aya Lotus Kingpin transforms every held Coin into its discovered potion with the retail in-hand transform.
        g = New("JAIL_504"); p = g.Player1;
        Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.HandZone);
        Play(g, p, "JAIL_504");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Cue(g, "JAIL_504", "JAILFX_AyaLotusKingpin_CardInHand_Transform_Super:6ac335bb2f7f01f4c9ecec0852049531");
        Verify(p.HandZone.Any(c => new[] { "JAIL_504t", "JAIL_504t2", "JAIL_504t3" }.Contains(c.Card.Id)),
            "JAIL_504 transformed the held Coin into its potion");

        // Ascendance evolves every friendly minion with the retail unstable-evolution transform.
        g = New("CATA_567"); p = g.Player1;
        var evolvee = Summon(p, "CS2_182");
        Play(g, p, "CATA_567");
        Cue(g, "CATA_567", "ReuseFX_Lightning_Impact_Transform_UnstableEvolution_Super_SuppressPlaySounds:ba1f75cf12691d943b998589ce17e512");
        Verify(evolvee.Card.Id != "CS2_182", "CATA_567 evolved its friendly minion");

        // Deadly Bribe's destroy carries the retail assassinate impact.
        g = New("CATA_EVENT_402"); p = g.Player1;
        var bribeVictim = Summon(p.Opponent, "CS2_182");
        Play(g, p, "CATA_EVENT_402", bribeVictim);
        Cue(g, "CATA_EVENT_402", "ReuseFX_Sneaky_Impact_Assassinate_Super_WithIdle:8e965ed568c43bc4fa0a6f093387a30a");
        Verify(bribeVictim.Zone == p.Opponent.GraveyardZone, "CATA_EVENT_402 destroyed its victim");

        // Unshackle Soul destroys its target with the retail shadow beam.
        g = New("JAIL_433"); p = g.Player1;
        var unshackled = Summon(p.Opponent, "CS2_182");
        Play(g, p, "JAIL_433", unshackled);
        Cue(g, "JAIL_433", "ReuseFX_Shadow_Missile_Beam_Medium_Super_WithIdle:4fe8b3871bbefc0499e68ac6962a35ef");
        Verify(unshackled.Zone == p.Opponent.GraveyardZone, "JAIL_433 destroyed its victim");

        // Ebb and Flow only arms its armor while it watched a minion played from hand.
        g = New("TIME_702"); p = g.Player1;
        var ebb = Add(p, "TIME_702");
        Play(g, p, "CS2_182");
        PlayEntity(g, p, ebb, Summon(p.Opponent, "CS2_182"));
        Cue(g, "TIME_702", "ReuseFX_Nature_BuffImpact_Armor_Super:82475e0033e6170468dd06ac6ac1d518");
        Verify(p.Hero.Armor == 5, "TIME_702 armored its hero for five");

        // Windpeak Wyrm's lance burn carries the retail armor cue from the same block.
        g = New("TLC_600"); p = g.Player1;
        var wyrmTarget = Summon(p.Opponent, "CS2_182");
        Play(g, p, "TLC_600", wyrmTarget);
        Cue(g, "TLC_600", "ReuseFX_Physical_BuffImpact_Armor_Super_SourceHero:bf7e3e26888c9d94894b6d54a3ac6ba6");
        Verify(wyrmTarget.Damage == 5 && p.Hero.Armor == 5, "TLC_600 burned its target and armored its hero");

        // Brood Keeper throws the 2/2 sword when a Dragon is held.
        g = New("EDR_457"); p = g.Player1;
        Entity.FromCard(p, Cards.All.First(x => x.Type == CardType.MINION && x.Implemented && x.IsRace(Race.DRAGON)),
            zone: p.HandZone);
        Play(g, p, "EDR_457");
        Cue(g, "EDR_457", "ReuseFX_Generic_BuffMissile_Throw_Sword_Purple_Super_Simultaneous:2cf9947b1dfe4df4ab191fb3adb1a650");
        Verify(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "EDR_457t", "EDR_457 equipped its 2/2 sword");

        // Stadium Announcer throws a weapon for each side with the retail gold throw.
        g = New("TIME_034"); p = g.Player1;
        Play(g, p, "TIME_034");
        Cue(g, "TIME_034", "ReuseFX_Generic_BuffMissile_Throw_Sword_Gold_Super_Simultaneous:c1e4d9d232801fe4bbb6b594fecae7be");
        Verify(p.Hero.Weapon != null, "TIME_034 equipped a weapon for its owner");

        // Royal Librarian silences its target with the retail arcane keyword impact.
        g = New("CORE_SW_066"); p = g.Player1;
        var silenced = Summon(p.Opponent, "CS2_182");
        silenced[GameTag.TAUNT] = 1;
        Play(g, p, "CORE_SW_066", silenced);
        Cue(g, "CORE_SW_066", "ReuseFX_Generic_KeywordImpact_Silence_Arcane_Super_WithIdle:45ff6d3a135b275449e2444b91d4e3a4");
        Verify(silenced[GameTag.TAUNT] == 0, "CORE_SW_066 silenced its target");
    }

    // Dec 23 Wave 4 mid-frequency pass: summon, create, board-buff and destroy cues fire from their real blocks.
    private static void Wave4Cues()
    {
        // Void Soul summons a tiered demon from its play.
        var g = New("JAIL_732"); var p = g.Player1;
        int board = p.BoardZone.Count;
        Play(g, p, "JAIL_732");
        Cue(g, "JAIL_732", "DALFX_Fel_Purple_RuneCircle_OverrideSpawn_Random:3392954e783e31544a0a2a7b6a02537a");
        Verify(p.BoardZone.Count > board, "JAIL_732 summoned its tiered demon");

        // Amirdrassil grows a random minion from its location activation.
        g = New("FIR_907"); p = g.Player1;
        var amirdrassil = (BoardObject)Play(g, p, "FIR_907");
        amirdrassil[GameTag.EXHAUSTED] = 0;
        board = p.BoardZone.Count;
        Verify(g.Process(p.Options().OfType<ActivateLocationTask>().Single(t => t.Source?.Id == amirdrassil.Id)),
            "FIR_907 activation accepted");
        Cue(g, "FIR_907", "FIRFX_Amirdrassil_OverrideSpawn_Super:bd401c6b2028ca54c908541b3329dbe1");
        Verify(p.BoardZone.Count > board, "FIR_907 grew its random minion");

        // Captain Crowley mans two cannoneers from his play.
        g = New("CAP_106"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "CAP_106");
        Cue(g, "CAP_106", "CAPFX_CaptainCrowley_OverrideSpawn_Super:446a71feee5d0054698edc6e4453a37b");
        Verify(p.BoardZone.Count == board + 3, "CAP_106 summoned its two cannoneers");

        // Vigilant Sentry only broods its pair from a deck without neutral cards.
        g = NewWithDeck(CardClass.MAGE, Cards.All.First(c => c.Type == CardType.SPELL && c.Implemented && c.Class == CardClass.MAGE));
        p = g.Player1;
        Play(g, p, "JAIL_035");
        Cue(g, "JAIL_035", "ReuseFX_Generic_OverrideSpawn_Hop_Super:0b5c0fba1e5808f4481267e5a53279bf");
        Verify(p.BoardZone.Count(m => m.Card.Id == "JAIL_035") == 3, "JAIL_035 brooded its sentry pair");

        // Chronological Aura seeds its drake from the turn-end trigger.
        g = New("TIME_700"); p = g.Player1;
        Play(g, p, "TIME_700");
        End(g);
        Cue(g, "TIME_700", "ReuseFX_Holy_Gold_OverrideSpawn:94302aa25c6d20f43a96ae47599d1df2", BlockType.TRIGGER);

        // Twilight Influence's summon branch lands its two-cost minion (sub-option 1).
        g = New("EDR_463"); p = g.Player1;
        var twilight = Add(p, "EDR_463");
        var summonTask = p.Options().First(t => t.Source?.Id == twilight.Id && t.ChooseOne == 2 && t.Target == null);
        board = p.BoardZone.Count;
        Verify(g.Process(summonTask), "EDR_463 summon branch accepted");
        Cue(g, "EDR_463", "ReuseFX_Shadow_OverrideSpawn_Hop_Super:03d579b8816edaa43bc7466c3c88911d", subOption: 1);
        Verify(p.BoardZone.Count > board, "EDR_463 summoned its two-cost minion");

        // Every cracked stage of the Egg of Khelos hatches onward with the retail spawnto-hand.
        foreach (var stage in new[] { "DINO_410t2", "DINO_410t3", "DINO_410t4" })
        {
            g = New(stage); p = g.Player1;
            Kill(g, Summon(p, stage));
            Cue(g, stage, "DINOFX_TheEggofKhelos_Deathrattle_SpawntoHand:730f7f3f3bfbfc14b80aa628e8c02cc6",
                BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        }

        // Specter Specialist doubles a friendly minion that is already waiting to be reborn.
        g = New("CAP_804"); p = g.Player1;
        var reborn = Summon(p, "CS2_182");
        reborn[GameTag.REBORN] = 1;
        board = p.BoardZone.Count;
        Play(g, p, "CAP_804", reborn);
        Cue(g, "CAP_804", "ReuseFX_Undead_OverrideSpawn_Burrowing_Mist_Super:1a0963ce8e717bc4fbce965c121a811d");
        Verify(p.BoardZone.Count == board + 2, "CAP_804 summoned its spectral copy");

        // Eternal Toil pings its fragile target and raises a one-cost minion from the kill.
        g = New("END_020"); p = g.Player1;
        var frail = Summon(p.Opponent, "CS2_182");
        frail.BaseHealth = 1;
        Play(g, p, "END_020", frail);
        Cue(g, "END_020", "ReuseFX_Shadow_OverrideSpawn_Hop_Super:03d579b8816edaa43bc7466c3c88911d");
        Verify(frail.Zone == p.Opponent.GraveyardZone, "END_020 pinged its target down");

        // Flight Maneuvers summons its pair and blesses the board with divine shield, both with cues.
        g = New("CATA_479"); p = g.Player1;
        board = p.BoardZone.Count;
        PlayEntity(g, p, ShatterRules.GiveCombined(p, "CATA_479", p.Hero));
        Cue(g, "CATA_479", "ReuseFX_Holy_Gold_OverrideSpawn:94302aa25c6d20f43a96ae47599d1df2");
        Cue(g, "CATA_479", "ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c");
        Verify(p.BoardZone.Count == board + 2 && p.BoardZone.All(m => m[GameTag.DIVINE_SHIELD] == 1),
            "CATA_479 summoned its pair and blessed the board");

        // Land Ho drops two cannoneers after its draw.
        g = New("CAP_102"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "CAP_102");
        Cue(g, "CAP_102", "CAPFX_CaptainCrowley_OverrideSpawn_Super:446a71feee5d0054698edc6e4453a37b");
        Verify(p.BoardZone.Count == board + 2, "CAP_102 landed its two cannoneers");

        // Convalescence raises two shielded recruits.
        g = New("MEND_802"); p = g.Player1;
        board = p.BoardZone.Count;
        Play(g, p, "MEND_802");
        Cue(g, "MEND_802", "ReuseFX_Generic_OverrideSpawn_NobleSacrifice_Super_Random:d271d751dd8df004c998e7538a75198e");
        Verify(p.BoardZone.Count == board + 2, "MEND_802 raised its two recruits");

        // Battlefield Necromancer spends a corpse on its ghoul from the turn-end trigger.
        g = New(CardClass.DEATHKNIGHT, corpses: true); p = g.Player1;
        Kill(g, Summon(p, "CS2_182"));
        Summon(p, "RLK_061");
        End(g);
        Cue(g, "RLK_061", "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromCorpse_Super:5f189b59ddd96234ba95040813a40274",
            BlockType.TRIGGER);

        // Dark Bargain's kill only stocks Void Soul when the target dies.
        g = New("JAIL_891"); p = g.Player1;
        var bargained = Summon(p.Opponent, "CS2_182");
        bargained.BaseHealth = 3;
        Play(g, p, "JAIL_891", bargained);
        Cue(g, "JAIL_891", "ReuseFX_Shadow_SpawnToHand_Super:a9d757d1dd2445340b973453f552679a");
        Verify(bargained.Zone == p.Opponent.GraveyardZone && p.HandZone.Any(c => c.Card.Id == "JAIL_732"),
            "JAIL_891 bargained its victim for Void Soul");

        // Slime 'Em dissolves the board into ectoplasm spells for both sides: destroy and create cues together.
        g = New("CAP_805"); p = g.Player1;
        Summon(p, "CS2_182");
        Summon(p.Opponent, "CS2_182");
        Play(g, p, "CAP_805");
        Cue(g, "CAP_805", "ReuseFX_Shadow_OldGods_AE_Transform_Slime_BothSides_Super:f98ad016bb5a306418406fc28f93899a");
        Cue(g, "CAP_805", "ReuseFX_Generic_SpawnToHand_NoFX_Super:c61f30a3c08282d43ad7008c180d9e4c");
        Verify(p.HandZone.Any(c => c.Card.Id == "CAP_805t") && p.Opponent.HandZone.Any(c => c.Card.Id == "CAP_805t"),
            "CAP_805 stockpiled ectoplasm for both sides");

        // Spearheart Sentry blesses a holy spell into hand from the turn-end trigger.
        g = New("CATA_474"); p = g.Player1;
        Summon(p, "CATA_474");
        End(g);
        Cue(g, "CATA_474", "ReuseFX_Fire_SpawnToHand_Motes_Super:9380d9f26f72fce4f9f3ff33cd378f31", BlockType.TRIGGER);

        // Stardust Scythe stocks Void Soul on the hero's swing.
        g = New("JAIL_730"); p = g.Player1;
        Play(g, p, "JAIL_730");
        Verify(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "JAIL_730 hero swing accepted");
        Cue(g, "JAIL_730", "ReuseFX_Shadow_SpawnToHand_Super:a9d757d1dd2445340b973453f552679a", BlockType.TRIGGER);
        Verify(p.HandZone.Any(c => c.Card.Id == "JAIL_732"), "JAIL_730 stocked Void Soul");

        // Vicious Voidscale and Time Machine stock their entries on death, keyed by the deathrattle keyword.
        foreach (var (dying, prefab) in new[] {
            ("JAIL_733", "ReuseFX_Shadow_SpawnToHand_Super:a9d757d1dd2445340b973453f552679a"),
            ("TIME_035", "ReuseFX_Mech_SpawnToHand_Gears_Super:5614647bfbc09494b86d906dd08c35b4") })
        {
            g = New(dying); p = g.Player1;
            Kill(g, Summon(p, dying));
            Cue(g, dying, prefab, BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
        }
    }

    // A proof game whose Player1 deck carries no neutral cards (Vigilant Sentry's condition).
    private static Game NewWithDeck(CardClass heroClass, Card deckCard)
    {
        var game = new Game(new GameConfig { RandomSeed = 7, StartPlayer = 1, Shuffle = false,
            SkipMulligan = true, History = true, Logging = false,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(deckCard, 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var card in game.Player1.HandZone.ToArray()) game.Player1.SetasideZone.Add(game.Player1.HandZone.Remove(card));
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Game New(CardClass cls, bool corpses = false, CardClass opponent = CardClass.MAGE)
    {
        var game = new Game(new GameConfig { RandomSeed = 7, StartPlayer = 1, Shuffle = false,
            SkipMulligan = true, History = true, Logging = false, EnableCorpses = corpses,
            Player1HeroClass = cls, Player2HeroClass = opponent,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
        }
        return game;
    }

    private static Game New(string cardId, bool corpses = false) => New(PlayableClass(cardId), corpses);

    private static CardClass PlayableClass(string cardId)
    {
        var cls = Cards.FromId(cardId).Class;
        return cls == CardClass.NEUTRAL || cls == CardClass.INVALID ? CardClass.SHAMAN : cls;
    }
}
