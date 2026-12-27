using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class ClassicHof24AdmissionProof
{
    private static readonly string[] ClassicIds =
    {
        "EX1_131", "EX1_134", "EX1_145", "EX1_165", "EX1_180", "EX1_181", "EX1_182",
        "EX1_185", "EX1_188", "EX1_189", "EX1_248", "EX1_250", "EX1_258", "EX1_259",
        "EX1_304", "EX1_312", "EX1_319", "EX1_323", "EX1_577", "EX1_614", "NEW1_008"
    };

    private static readonly string[] HofIds =
    {
        "EX1_310", "EX1_620", "PRO_001"
    };

    private static readonly string[] All24Ids = ClassicIds.Concat(HofIds)
        .OrderBy(id => id, StringComparer.Ordinal).ToArray();

    private static readonly string[] QuarantinedFive =
    {
        "EX1_180", "EX1_188", "EX1_189", "EX1_577", "EX1_614"
    };

    private static readonly string[] CoreReprintPairs =
    {
        "EX1_131", "EX1_134", "EX1_145", "EX1_189", "EX1_250",
        "EX1_259", "EX1_310", "EX1_312", "EX1_319", "EX1_323"
    };

    private const string ExpectedCatalogHash = "580afabfbfd1a29424af55c8b4f0974785710a9b184f634aac81a887a673e870";

    [GroupProof("wild-classic-hof-24-admission")]
    internal static void Run()
    {
        CheckAdmissionAndMetadata();
        CheckBehaviorAll24();
        RunAiSoak();
        Console.WriteLine("PASS wild-classic-hof-24-admission: 24 cards (21 Classic, 3 HoF), behaviors, clone/snapshot, and AI soak");
    }

    private static void CheckAdmissionAndMetadata()
    {
        Check(ClassicIds.Length == 21 && HofIds.Length == 3 && All24Ids.Length == 24,
            "24 unique Classic/HoF IDs expected");
        Check(All24Ids.Distinct(StringComparer.Ordinal).Count() == 24,
            "All 24 IDs are unique");

        // Exact Wave 25 admission contract (label, delta over Wave 24, cumulative count).
        var wave25 = WildCatalog.Waves.Single(entry => entry.PoolVersion == 25);
        Check(wave25.Label == "wave-25-classic-hof-24",
            "Wave 25 label is wave-25-classic-hof-24, got " + wave25.Label);
        Check(wave25.CardIds.SequenceEqual(All24Ids),
            "Wave 25 admits exactly the 24 Classic/HoF IDs in ordinal order");
        Check(WildCatalog.IdsAtVersion(11).Count == 2479,
            "Wave 11 cumulative pool stays pinned at 2479");
        Check(WildCatalog.IdsAtVersion(24).Count == 4327,
            "Wave 24 cumulative pool stays pinned at 4327");
        Check(WildCatalog.IdsAtVersion(25).Count == 4351,
            "Wave 25 cumulative pool is exactly 4351");
        Check(WildCatalog.IdsAtVersion(25).Except(WildCatalog.IdsAtVersion(24)).SequenceEqual(All24Ids),
            "Wave 25 delta over Wave 24 is exactly the 24 Classic/HoF IDs");

        // Legacy manifest and quarantine invariants must stay untouched.
        Check(LocalCardCatalog.Current.Count == 252
            && LocalCardCatalog.CurrentCatalogHash == ExpectedCatalogHash,
            "LocalCardCatalog.Current count and hash remain unchanged");
        Check(LocalCardCatalog.QuarantinedIds.SequenceEqual(QuarantinedFive),
            "LocalCardCatalog.QuarantinedIds remains unchanged");
        Check(QuarantinedFive.All(id => LocalCardCatalog.Current.All(c => c.Id != id)),
            "Quarantined cards remain out of legacy LocalCardCatalog.Current");

        var classicSet = ClassicIds.ToHashSet(StringComparer.Ordinal);
        var wildCards = LocalDecks.WildCards.Value.Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        var wildPackPool = FairPackRules.Eligible(FairPackRules.Wild, FairPackRules.RuleVersion)
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);

        foreach (string id in All24Ids)
        {
            var card = Cards.FromId(id);
            CardSet expectedSet = classicSet.Contains(id) ? CardSet.EXPERT1 : CardSet.HOF;
            Check(card != null && card.Implemented && card.Collectible && card.Set == expectedSet,
                id + " is an implemented collectible card of set " + expectedSet);
            Check(WildCatalog.IsAdmitted(id), id + " is admitted in WildCatalog");
            Check(wildCards.Contains(id) && LocalDecks.IsAdmittedWildCard(id) && LocalDecks.IsWildCollectionCard(id),
                id + " is part of the Wild collection");
            Check(LocalDecks.IsLegalWildCard(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD),
                id + " is legal in Wild decks");
            Check(LocalCrafting.GetIneligibility(id) == CraftIneligibility.None
                && LocalCrafting.TryGetPrice(id, out int craftCost, out int disenchantValue)
                && craftCost > 0 && disenchantValue > 0,
                id + " is craftable and disenchantable in LocalCrafting");
            Check(FairPackRules.IsWildAdmitted(id) && wildPackPool.Contains(id),
                id + " is eligible in Wild fair packs");

            string hero = LocalDecks.PlayerHeroes.FirstOrDefault(candidate =>
                LocalDecks.IsAllowedInDeck(card, LocalDecks.HeroClass(candidate)));
            Check(hero != null, id + " has an allowed local hero");
            var draft = LocalDecks.WildDraft("ClassicHoF24 " + id, hero, new[] { id }, null, complete: false);
            Check(draft.CardIds.SequenceEqual(new[] { id }), id + " drafts in a Wild deck");
        }

        // Copy-limit dedup across Classic/HoF originals and CORE_2026 reprints.
        foreach (string id in CoreReprintPairs)
        {
            string coreId = "CORE_" + id;
            var original = Cards.FromId(id);
            var reprint = Cards.FromId(coreId);
            Check(reprint != null, coreId + " exists");
            Check(LocalCardCatalog.DeckCopyGroup(id) == LocalCardCatalog.DeckCopyGroup(coreId),
                id + " and " + coreId + " share DeckCopyGroup");
            if (original.Rarity == Rarity.LEGENDARY)
            {
                Check(!LocalCardCatalog.WithinCopyLimits(new[] { id, coreId }),
                    id + " + " + coreId + " rejected by legendary copy limit");
            }
            else
            {
                Check(LocalCardCatalog.WithinCopyLimits(new[] { id, coreId }),
                    id + " + " + coreId + " allowed at 2 total copies");
                Check(!LocalCardCatalog.WithinCopyLimits(new[] { id, id, coreId }),
                    id + " x2 + " + coreId + " rejected at 3 total copies");
            }
        }
    }

    private static Game NewWildGame(int seed, CardClass p1Class, CardClass p2Class = CardClass.MAGE)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList();
        var game = new Game(new GameConfig
        {
            RandomSeed = seed,
            StartPlayer = 1,
            Shuffle = false,
            SkipMulligan = true,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            History = true,
            Logging = false,
            Player1Deck = deck.ToList(),
            Player2Deck = deck.ToList(),
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild
        });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray())
            {
                owner.HandZone.Remove(opening);
                owner.SetasideZone.Add(opening);
            }
            owner.BaseMana = 10;
            owner.UsedMana = 0;
        }
        return game;
    }

    private static void RoundTrip(Game game, string label)
    {
        string expected = Canonical.State(game);
        Check(expected == Canonical.State(game.CloneExact(history: true)), label + ": exact clone mismatch");
        Check(expected == Canonical.State(Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)),
            label + ": snapshot round-trip mismatch");
    }

    private static void CheckCard(string id, CardClass heroClass, Action<Game, Controller> scenario, int seed = 1)
    {
        var game = NewWildGame(seed, heroClass);
        scenario(game, game.Player1);
        RoundTrip(game, id);
    }

    private static void CheckBehaviorAll24()
    {
        // 1. EX1_131 Defias Ringleader
        CheckCard("EX1_131", CardClass.ROGUE, (g, p) =>
        {
            var first = (Minion)Play(g, p, "EX1_131");
            Check(p.BoardZone.Count == 1 && first.AttackDamage == 3 && first.Health == 2,
                "EX1_131 without Combo is a lone 3/2");
            var second = (Minion)Play(g, p, "EX1_131");
            int secondIdx = p.BoardZone.ToList().IndexOf(second);
            Check(p.BoardZone.Count == 3 && secondIdx >= 0 && secondIdx + 1 < p.BoardZone.Count
                && p.BoardZone[secondIdx + 1].Card.Id == "EX1_131t"
                && p.BoardZone[secondIdx + 1].AttackDamage == 2 && p.BoardZone[secondIdx + 1].Health == 1,
                "EX1_131 with Combo summons a 2/1 Defias Bandit to the right of the second Ringleader; got "
                + string.Join(",", p.BoardZone.Select(m => m.Card.Id + "(" + m.AttackDamage + "/" + m.Health + ")")));
        });

        // 2. EX1_134 SI:7 Agent
        CheckCard("EX1_134", CardClass.ROGUE, (g, p) =>
        {
            var foe = Summon(p.Opponent, "CS2_172"); // Bloodfen Raptor (3/2)
            Play(g, p, "EX1_134");
            Check(foe.Damage == 0, "EX1_134 without Combo deals no damage");
            Play(g, p, "EX1_134", foe);
            Check(foe.Zone.Type == Zone.GRAVEYARD, "EX1_134 Combo deals 3 damage and kills a 3/2");
        });

        // 3. EX1_145 Preparation (Core 2026 discount of 2)
        CheckCard("EX1_145", CardClass.ROGUE, (g, p) =>
        {
            var spell = Add(p, "CS2_029"); // Fireball (4 mana)
            Play(g, p, "EX1_145");
            Check(spell.Cost == 2, "EX1_145 reduces next spell cost by 2, got " + spell.Cost);
            PlayEntity(g, p, spell, p.Opponent.Hero);
            var second = Add(p, "CS2_029");
            Check(second.Cost == 4, "EX1_145 discount is consumed after one spell");
        });

        // 4. EX1_165 Druid of the Claw
        CheckCard("EX1_165", CardClass.DRUID, (g, p) =>
        {
            p.BaseMana = 10; p.UsedMana = 0;
            var rushCard = (Playable)Add(p, "EX1_165");
            var rushOpts = p.Options().Where(t => t.Source?.Id == rushCard.Id && t.PlayerTaskType == PlayerTaskType.PLAY_CARD).ToList();
            Check(rushOpts.Count >= 1 && g.Process(PlayCardTask.Any(p, rushCard, chooseOne: 1)), "EX1_165 option 1 plays (opts=" + rushOpts.Count + ")");
            var rushForm = p.BoardZone.Single(m => m.Id == rushCard.Id);
            Check(rushForm.Card.Id == "EX1_165t1" && rushForm.AttackDamage == 7 && rushForm.Health == 6 && rushForm.IsRush,
                "EX1_165 option 1 transforms into 7/6 Rush");

            p.BaseMana = 10; p.UsedMana = 0;
            var tauntCard = (Playable)Add(p, "EX1_165");
            Check(g.Process(PlayCardTask.Any(p, tauntCard, chooseOne: 2)), "EX1_165 option 2 plays");
            var tauntForm = p.BoardZone.Single(m => m.Id == tauntCard.Id);
            Check(tauntForm.Card.Id == "EX1_165t2" && tauntForm.AttackDamage == 4 && tauntForm.Health == 9 && tauntForm.HasTaunt,
                "EX1_165 option 2 transforms into 4/9 Taunt");
        });

        // 5. EX1_180 Tome of Intellect
        CheckCard("EX1_180", CardClass.MAGE, (g, p) =>
        {
            Play(g, p, "EX1_180");
            var got = p.HandZone.Single();
            Check(got.Card.Type == CardType.SPELL && got.Card.Class == CardClass.MAGE && got.Card.Collectible && got.Card.Id != "EX1_180",
                "EX1_180 adds a collectible Wild Mage spell (not self): " + got.Card.Id);
        });

        // 6. EX1_181 Call of the Void
        CheckCard("EX1_181", CardClass.WARLOCK, (g, p) =>
        {
            Play(g, p, "EX1_181");
            var got = p.HandZone.Single();
            Check(got.Card.Type == CardType.MINION && got.Card.IsRace(Race.DEMON) && got.Card.Collectible,
                "EX1_181 adds a collectible Wild Demon: " + got.Card.Id);
        });

        // 7. EX1_182 Pilfer
        CheckCard("EX1_182", CardClass.ROGUE, (g, p) =>
        {
            Play(g, p, "EX1_182");
            var got = p.HandZone.Single();
            Check(got.Card.Class != CardClass.ROGUE && got.Card.Class != CardClass.NEUTRAL && got.Card.Collectible,
                "EX1_182 adds a collectible Wild card from another class: " + got.Card.Id);
        });

        // 8. EX1_185 Siegebreaker
        CheckCard("EX1_185", CardClass.WARLOCK, (g, p) =>
        {
            var demon = Summon(p, "CS2_065"); // Voidwalker 1/3
            var yeti = Summon(p, "CS2_182");  // 4/5 non-Demon
            var enemyDemon = Summon(p.Opponent, "CS2_065");
            var sb = (Minion)Play(g, p, "EX1_185");
            Check(sb.AttackDamage == 5 && sb.Health == 8 && sb.HasTaunt
                && demon.AttackDamage == 2 && yeti.AttackDamage == 4 && enemyDemon.AttackDamage == 1,
                "EX1_185 buffs only other friendly Demons by +1 Attack");
        });

        // 9. EX1_188 Barrens Stablehand
        CheckCard("EX1_188", CardClass.HUNTER, (g, p) =>
        {
            var sh = (Minion)Play(g, p, "EX1_188");
            Check(sh.AttackDamage == 5 && sh.Health == 5 && p.BoardZone.Count == 2
                && p.BoardZone[1].Card.IsRace(Race.BEAST) && p.BoardZone[1].Card.Collectible,
                "EX1_188 is a 5/5 that summons a collectible Wild Beast");
        });

        // 10. EX1_189 Brightwing
        CheckCard("EX1_189", CardClass.PRIEST, (g, p) =>
        {
            var bw = (Minion)Play(g, p, "EX1_189");
            var pool = SabberStoneCore.Tasks.SimpleTasks.RandomCardTask.GetCardList(
                bw, CardType.MINION, CardClass.INVALID, rarity: Rarity.LEGENDARY, controller: p);
            Check(!pool.Any(c => c.IsSameCardAs(bw.Card))
                && !pool.Any(c => c.Id == "EX1_189" || c.Id == "CORE_EX1_189"),
                "EX1_189 pool excludes both EX1_189 and CORE_EX1_189 printings");
            var got = p.HandZone.Single();
            Check(bw.AttackDamage == 3 && bw.Health == 2 && bw.Card.IsRace(Race.DRAGON)
                && got.Card.Type == CardType.MINION && got.Card.Rarity == Rarity.LEGENDARY && !got.Card.IsSameCardAs(bw.Card),
                "EX1_189 is a 3/2 Dragon adding a Legendary minion (not self or reprint): " + got.Card.Id);
        });

        // 11. EX1_248 Feral Spirit
        CheckCard("EX1_248", CardClass.SHAMAN, (g, p) =>
        {
            Play(g, p, "EX1_248");
            Check(p.BoardZone.Count == 2 && p.BoardZone.All(m => m.Card.Id == "EX1_tk11" && m.HasTaunt && m.AttackDamage == 2 && m.Health == 3)
                && p.OverloadOwed == 1,
                "EX1_248 summons two 2/3 Taunt wolves and overloads 1");
        });

        // 12. EX1_250 Earth Elemental
        CheckCard("EX1_250", CardClass.SHAMAN, (g, p) =>
        {
            var ee = (Minion)Play(g, p, "EX1_250");
            Check(ee.AttackDamage == 7 && ee.Health == 9 && ee.HasTaunt && p.OverloadOwed == 2,
                "EX1_250 is a 7/9 Taunt with Overload 2");
        });

        // 13. EX1_258 Unbound Elemental
        CheckCard("EX1_258", CardClass.SHAMAN, (g, p) =>
        {
            var ue = (Minion)Play(g, p, "EX1_258");
            Check(ue.AttackDamage == 3 && ue.Health == 4, "EX1_258 starts as 3/4");
            Play(g, p, "EX1_248");
            Check(ue.AttackDamage == 4 && ue.Health == 5, "EX1_258 gains +1/+1 after playing an Overload card");
        });

        // 14. EX1_259 Lightning Storm
        CheckCard("EX1_259", CardClass.SHAMAN, (g, p) =>
        {
            var ally = Summon(p, "CS2_172");
            var enemy = Summon(p.Opponent, "CS2_172"); // 3/2 -> dies
            var yeti = Summon(p.Opponent, "CS2_182");  // 4/5 -> takes 3, survives at 2 HP
            Play(g, p, "EX1_259");
            Check(ally.Damage == 0 && p.Opponent.Hero.Damage == 0
                && enemy.Zone.Type == Zone.GRAVEYARD && yeti.Zone == p.Opponent.BoardZone && yeti.Damage == 3
                && p.OverloadOwed == 1,
                "EX1_259 deals 3 to all enemy minions only with Overload 1");
        });

        // 15. EX1_304 Void Terror
        CheckCard("EX1_304", CardClass.WARLOCK, (g, p) =>
        {
            var left = Summon(p, "CS2_172");  // 3/2
            var right = Summon(p, "CS2_065"); // 1/3
            var vt = (Minion)Add(p, "EX1_304");
            Check(g.Process(PlayCardTask.Any(p, vt, zonePosition: 1)), "EX1_304 plays between left and right"); // between left (0) and right (1)
            Check(left.Zone.Type == Zone.GRAVEYARD && right.Zone.Type == Zone.GRAVEYARD
                && vt.AttackDamage == 7 && vt.Health == 9,
                "EX1_304 destroys both adjacent minions and gains their stats (3/4 + 3/2 + 1/3 = 7/9), got "
                + vt.AttackDamage + "/" + vt.Health);
        });

        // 15b. EX1_304 ignores Untouchable adjacent minion
        CheckCard("EX1_304", CardClass.WARLOCK, (g, p) =>
        {
            var dormant = Summon(p, "CS2_182");
            dormant[GameTag.DORMANT] = 1;
            Check(dormant.IsDormant && dormant.Untouchable, "EX1_304 fixture staged Dormant/Untouchable");
            var normal = Summon(p, "CS2_065");
            var vt = (Minion)Add(p, "EX1_304");
            Check(g.Process(PlayCardTask.Any(p, vt, zonePosition: 1)), "EX1_304 plays next to Untouchable");
            Check(dormant.Zone == p.BoardZone && normal.Zone.Type == Zone.GRAVEYARD
                && vt.AttackDamage == 4 && vt.Health == 7,
                $"EX1_304 skips Untouchable adjacent minion (dormantZone={dormant.Zone?.Type}, normalZone={normal.Zone?.Type}, vt={vt.AttackDamage}/{vt.Health}, dormantUntouch={dormant.Untouchable})");
        });

        // 16. EX1_312 Twisting Nether
        CheckCard("EX1_312", CardClass.WARLOCK, (g, p) =>
        {
            var ally = Summon(p, "CS2_182");
            var foe = Summon(p.Opponent, "CS2_182");
            Play(g, p, "EX1_312");
            Check(ally.Zone.Type == Zone.GRAVEYARD && foe.Zone.Type == Zone.GRAVEYARD
                && p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0,
                "EX1_312 destroys all minions");
        });

        // 17. EX1_319 Flame Imp
        CheckCard("EX1_319", CardClass.WARLOCK, (g, p) =>
        {
            var imp = (Minion)Play(g, p, "EX1_319");
            Check(imp.AttackDamage == 3 && imp.Health == 2 && p.Hero.Damage == 3,
                "EX1_319 is a 3/2 dealing 3 damage to own hero");
        });

        // 18. EX1_323 Lord Jaraxxus (legacy minion) vs CORE_EX1_323 (modern Core Hero)
        CheckCard("EX1_323", CardClass.WARLOCK, (g, p) =>
        {
            var card = Cards.FromId("EX1_323");
            Check(card.Type == CardType.MINION && card.Cost == 9 && card.ATK == 3 && card.Health == 15,
                "EX1_323 engine definition is the legacy 9-mana 3/15 minion");
            Play(g, p, "EX1_323");
            Check(p.Hero.Card.Id == "EX1_323h" && p.Hero.Health == 15
                && p.Hero.Weapon?.Card.Id == "EX1_323w" && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 8
                && p.Hero.HeroPower.Card.Id == "EX1_tk33",
                "EX1_323 replaces hero with Jaraxxus (15 HP, 3/8 weapon, INFERNO!)");
            Check(NativeMatch.TransportCardId("EX1_323") == "VAN_EX1_323",
                "EX1_323 maps to VAN_EX1_323 for native transport/art/text");
        });

        // 18b. CORE_EX1_323 stays the modern Core Hero card independently of EX1_323.
        CheckCard("CORE_EX1_323", CardClass.WARLOCK, (g, p) =>
        {
            var card = Cards.FromId("CORE_EX1_323");
            Check(card.Type == CardType.HERO && card.Cost == 8 && card[GameTag.ARMOR] == 5,
                "CORE_EX1_323 engine definition is the modern 8-mana 5-Armor Hero card");
            p.Hero.Damage = 12;
            Play(g, p, "CORE_EX1_323");
            Check(p.Hero.Card.Id == "CORE_EX1_323" && p.Hero.Armor == 5
                && p.Hero.Weapon?.Card.Id == "EX1_323w" && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 8
                && p.Hero.HeroPower.Card.Id == "EX1_tk33",
                "CORE_EX1_323 remains the modern Hero card (5 Armor, 3/8 weapon, INFERNO!)");
            Check(NativeMatch.TransportCardId("CORE_EX1_323") == "CORE_EX1_323",
                "CORE_EX1_323 stays CORE_EX1_323 for native transport/art/text");
        });

        // 19. EX1_577 The Beast (quarantined)
        CheckCard("EX1_577", CardClass.PRIEST, (g, p) =>
        {
            var beast = (Minion)Play(g, p, "EX1_577");
            Check(beast.AttackDamage == 9 && beast.Health == 7 && beast.Card.IsRace(Race.BEAST),
                "EX1_577 is a 9/7 Beast");
            Kill(g, beast);
            Check(p.Opponent.BoardZone.Single() is Minion gift && gift.Card.Id == "EX1_finkle"
                && gift.AttackDamage == 3 && gift.Health == 3,
                "EX1_577 Deathrattle summons 3/3 Pip Quickwit (EX1_finkle) for opponent");
        });

        // 20. EX1_614 Illidan Stormrage (quarantined)
        CheckCard("EX1_614", CardClass.PRIEST, (g, p) =>
        {
            var illidan = (Minion)Play(g, p, "EX1_614");
            Check(illidan.AttackDamage == 7 && illidan.Health == 5 && illidan.Card.IsRace(Race.DEMON),
                "EX1_614 is a 7/5 Demon");
            Play(g, p, "CS2_182");
            Check(p.BoardZone.Any(m => m.Card.Id == "EX1_614t" && m.AttackDamage == 2 && m.Health == 1),
                "EX1_614 summons a 2/1 Flame of Azzinoth when playing a card");
        });

        // 21. NEW1_008 Ancient of Lore
        CheckCard("NEW1_008", CardClass.DRUID, (g, p) =>
        {
            p.BaseMana = 10; p.UsedMana = 0;
            var drawCard = (Playable)Add(p, "NEW1_008");
            int deckBefore = p.DeckZone.Count;
            Check(g.Process(PlayCardTask.Any(p, drawCard, chooseOne: 1)), "NEW1_008 option 1 plays");
            var lore = p.BoardZone.Single(m => m.Id == drawCard.Id);
            Check(lore.AttackDamage == 7 && lore.Health == 7 && p.DeckZone.Count == deckBefore - 2 && p.HandZone.Count == 2,
                "NEW1_008 option 1 is 7/7 and draws 2 cards");

            p.BaseMana = 10; p.UsedMana = 0;
            p.Hero.Damage = 12;
            var healCard = (Playable)Add(p, "NEW1_008");
            Check(g.Process(PlayCardTask.Any(p, healCard, target: p.Hero, chooseOne: 2)), "NEW1_008 option 2 plays");
            Check(p.Hero.Damage == 5, "NEW1_008 option 2 restores 7 Health");
        });

        // 22. EX1_310 Doomguard (HoF)
        CheckCard("EX1_310", CardClass.WARLOCK, (g, p) =>
        {
            Add(p, "CS2_182");
            Add(p, "CS2_182");
            Add(p, "CS2_182");
            var dg = (Minion)Play(g, p, "EX1_310");
            Check(dg.AttackDamage == 5 && dg.Health == 7 && dg.HasCharge && p.HandZone.Count == 1,
                "EX1_310 is a 5/7 Charge that discards 2 cards");
        });

        // 23. EX1_620 Molten Giant (HoF)
        CheckCard("EX1_620", CardClass.WARLOCK, (g, p) =>
        {
            var giant = Add(p, "EX1_620");
            Check(giant.Cost == 20, "EX1_620 costs 20 at full Health");
            p.Hero.Damage = 14;
            g.DeathProcessingAndAuraUpdate();
            Check(giant.Cost == 6, "EX1_620 costs 6 at 14 missing Health, got " + giant.Cost);
        });

        // 24. PRO_001 Elite Tauren Chieftain (HoF)
        CheckCard("PRO_001", CardClass.PRIEST, (g, p) =>
        {
            var etc = (Minion)Play(g, p, "PRO_001");
            var valid = new HashSet<string>(StringComparer.Ordinal) { "PRO_001a", "PRO_001b", "PRO_001c" };
            Check(etc.AttackDamage == 5 && etc.Health == 5
                && p.HandZone.Count == 1 && valid.Contains(p.HandZone[0].Card.Id)
                && p.Opponent.HandZone.Count == 1 && valid.Contains(p.Opponent.HandZone[0].Card.Id),
                "PRO_001 gives both players a Power Chord card");
        });
    }

    private static List<Card> BuildDeck(IEnumerable<string> coreIds)
    {
        var list = coreIds.Select(Cards.FromId).ToList();
        var filler = new[] { "CS2_203", "CS2_182", "CS2_172" };
        int idx = 0;
        while (list.Count < 30) list.Add(Cards.FromId(filler[idx++ % filler.Length]));
        return list;
    }

    private static void RunAiSoak()
    {
        var matches = new (string Label, CardClass P1Class, string[] P1Cards, CardClass P2Class, string[] P2Cards, int Seed, int StartMana)[]
        {
            (
                "Rogue+ClassicNeutrals vs Warlock+HoF (s101)",
                CardClass.ROGUE,
                new[] {
                    "EX1_131", "EX1_131", "EX1_134", "EX1_134", "EX1_145", "EX1_145",
                    "EX1_182", "EX1_182", "EX1_188", "EX1_188", "EX1_189", "EX1_577",
                    "EX1_614", "PRO_001", "EX1_620", "EX1_620", "EX1_131", "EX1_134",
                    "EX1_145", "EX1_182", "EX1_188", "EX1_189", "EX1_577", "EX1_614"
                },
                CardClass.WARLOCK,
                new[] {
                    "EX1_181", "EX1_181", "EX1_185", "EX1_185", "EX1_304", "EX1_304",
                    "EX1_312", "EX1_312", "EX1_319", "EX1_319", "EX1_323", "EX1_310",
                    "EX1_310", "EX1_620", "EX1_620", "EX1_181", "EX1_185", "EX1_304",
                    "EX1_312", "EX1_319", "EX1_323", "EX1_310", "EX1_620", "PRO_001"
                },
                101, 5
            ),
            (
                "Shaman+Quarantined vs Druid+Classic (s202)",
                CardClass.SHAMAN,
                new[] {
                    "EX1_248", "EX1_248", "EX1_250", "EX1_250", "EX1_258", "EX1_258",
                    "EX1_259", "EX1_259", "EX1_188", "EX1_188", "EX1_189", "EX1_577",
                    "EX1_614", "PRO_001", "EX1_620", "EX1_620", "EX1_248", "EX1_250",
                    "EX1_258", "EX1_259", "EX1_188", "EX1_189", "EX1_577", "EX1_614"
                },
                CardClass.DRUID,
                new[] {
                    "EX1_165", "EX1_165", "NEW1_008", "NEW1_008", "EX1_188", "EX1_188",
                    "EX1_189", "EX1_577", "EX1_614", "PRO_001", "EX1_620", "EX1_620",
                    "EX1_165", "EX1_165", "NEW1_008", "NEW1_008", "EX1_188", "EX1_189",
                    "EX1_577", "EX1_614", "PRO_001", "EX1_620", "EX1_165", "NEW1_008"
                },
                202, 6
            ),
            (
                "Mage+Tome vs Warlock+Jaraxxus (s303)",
                CardClass.MAGE,
                new[] {
                    "EX1_180", "EX1_180", "EX1_180", "EX1_180", "EX1_188", "EX1_188",
                    "EX1_189", "EX1_189", "EX1_577", "EX1_577", "EX1_614", "EX1_614",
                    "PRO_001", "PRO_001", "EX1_620", "EX1_620", "EX1_180", "EX1_188",
                    "EX1_189", "EX1_577", "EX1_614", "PRO_001", "EX1_620", "EX1_620"
                },
                CardClass.WARLOCK,
                new[] {
                    "EX1_181", "EX1_181", "EX1_185", "EX1_185", "EX1_304", "EX1_304",
                    "EX1_310", "EX1_310", "EX1_312", "EX1_312", "EX1_319", "EX1_319",
                    "EX1_323", "EX1_323", "EX1_577", "EX1_614", "PRO_001", "EX1_620",
                    "EX1_312", "EX1_323", "EX1_185", "EX1_310", "EX1_620", "EX1_620"
                },
                303, 7
            ),
            (
                "Warlock+Heavy vs Druid+Heavy (s404)",
                CardClass.WARLOCK,
                new[] {
                    "EX1_323", "EX1_323", "EX1_312", "EX1_312", "EX1_185", "EX1_185",
                    "EX1_310", "EX1_310", "EX1_304", "EX1_304", "EX1_181", "EX1_181",
                    "EX1_319", "EX1_319", "EX1_620", "EX1_620", "EX1_323", "EX1_312",
                    "EX1_185", "EX1_310", "EX1_304", "EX1_620", "EX1_577", "PRO_001"
                },
                CardClass.DRUID,
                new[] {
                    "NEW1_008", "NEW1_008", "EX1_165", "EX1_165", "EX1_188", "EX1_188",
                    "EX1_577", "EX1_577", "EX1_614", "EX1_614", "EX1_189", "EX1_189",
                    "PRO_001", "PRO_001", "EX1_620", "EX1_620", "NEW1_008", "EX1_165",
                    "EX1_188", "EX1_577", "EX1_614", "EX1_189", "PRO_001", "EX1_620"
                },
                404, 9
            ),
            (
                "Rogue+SI7 vs Druid+Claw (s505)",
                CardClass.ROGUE,
                Enumerable.Repeat("EX1_134", 8).Concat(Enumerable.Repeat("EX1_131", 8)).Concat(Enumerable.Repeat("EX1_145", 4)).Concat(Enumerable.Repeat("EX1_182", 4)).ToArray(),
                CardClass.DRUID,
                Enumerable.Repeat("EX1_165", 14).Concat(Enumerable.Repeat("NEW1_008", 6)).ToArray(),
                505, 6
            ),
            (
                "Warlock+VoidTerror vs Shaman+Overload (s606)",
                CardClass.WARLOCK,
                Enumerable.Repeat("EX1_304", 14).Concat(Enumerable.Repeat("EX1_319", 10)).Concat(Enumerable.Repeat("EX1_181", 6)).ToArray(),
                CardClass.SHAMAN,
                Enumerable.Repeat("EX1_248", 10).Concat(Enumerable.Repeat("EX1_258", 10)).Concat(Enumerable.Repeat("EX1_259", 4)).ToArray(),
                606, 6
            )
        };

        var all24Set = All24Ids.ToHashSet(StringComparer.Ordinal);
        var playedAdmitted = new HashSet<string>(StringComparer.Ordinal);
        var budget = BotBudget.ForStars(0).WithoutClock();
        var options = BotDriver.ForBoss();
        int totalSteps = 0;

        foreach (var match in matches)
        {
            var game = new Game(new GameConfig
            {
                RandomSeed = match.Seed,
                StartPlayer = 1,
                Shuffle = true,
                SkipMulligan = false,
                Player1HeroClass = match.P1Class,
                Player2HeroClass = match.P2Class,
                Player1Deck = BuildDeck(match.P1Cards),
                Player2Deck = BuildDeck(match.P2Cards),
                FormatType = FormatType.FT_WILD,
                PoolFormat = GenerationFormat.Wild,
                History = true,
                Logging = false
            });
            game.StartGame();
            // Start mid-game mana so high-cost Classic/HoF cards (Molten Giant, Twisting Nether, Jaraxxus, etc.) actually fire.
            game.Player1.BaseMana = Math.Max(game.Player1.BaseMana, match.StartMana);
            game.Player2.BaseMana = Math.Max(game.Player2.BaseMana, match.StartMana);

            int p1Decision = 0, p2Decision = 0;
            int lastTurn = -1, actionsThisTurn = 0, steps = 0;
            int p1Plays = 0, p2Plays = 0;
            int p1Admitted = 0, p2Admitted = 0;
            bool checkedMidSnapshot = false;

            while (game.State == State.RUNNING && game.Turn <= 26)
            {
                Check(++steps <= 1200, match.Label + ": exceeded 1200 steps (softlock)");
                if (game.Step == Step.BEGIN_MULLIGAN)
                {
                    foreach (var p in new[] { game.Player1, game.Player2 })
                        if (p.Choice != null && p.Choice.ChoiceType == ChoiceType.MULLIGAN)
                            Check(game.Process(ChooseTask.Mulligan(p, new List<int>())), match.Label + ": mulligan rejected");
                    if (game.Player1.MulliganState == Mulligan.DONE && game.Player2.MulliganState == Mulligan.DONE)
                        game.MainBegin();
                    continue;
                }

                if (!checkedMidSnapshot && game.Turn >= 6 && game.Player1.Choice == null && game.Player2.Choice == null)
                {
                    RoundTrip(game, match.Label + " mid-soak");
                    checkedMidSnapshot = true;
                }

                var actor = game.Player1.Choice != null ? game.Player1
                    : game.Player2.Choice != null ? game.Player2
                    : game.CurrentPlayer;

                if (game.Turn != lastTurn) { lastTurn = game.Turn; actionsThisTurn = 0; }
                Check(++actionsThisTurn <= 80, match.Label + ": turn " + game.Turn + " exceeded 80 actions (stall)");

                int before = actor.PlayerId;
                var (task, trace) = actor == game.Player1
                    ? BotDriver.Decide(game, actor.PlayerId, DeckStyle.Value,
                        state => PilotDecision.From(BotSearch.Choose(state, budget)), ref p1Decision, options)
                    : BotDriver.Decide(game, actor.PlayerId, DeckStyle.Tempo,
                        state => PilotDecision.From(BotSearch.Choose(state, budget)), ref p2Decision, options);

                Check(task != null, match.Label + ": AI returned null task");
                Check(trace.Kind != "fallback", match.Label + ": AI fallback triggered: " + trace.FallbackReason);
                // Capture card ID before processing so transforming cards (e.g. EX1_165 -> EX1_165t1/t2) record their played ID.
                string playedId = task.PlayerTaskType == PlayerTaskType.PLAY_CARD ? task.Source?.Card?.Id : null;
                bool processed;
                string refusal = null;
                if (task is ChooseTask choose)
                {
                    var decision = game.GetPendingDecisions().Single(d => d.ControllerId == task.Controller.Id);
                    processed = game.TryAnswer(
                        new SabberStoneCore.Model.Decisions.DecisionAnswer(
                            decision.Id, decision.ControllerId, choose.Choices.ToArray()),
                        out refusal);
                }
                else
                {
                    processed = game.Process(task);
                }
                Check(processed, match.Label + $": AI chose illegal task: {task} | full={task.FullPrint()} trace={trace.Kind} refusal={refusal}");

                if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                {
                    if (before == 1) p1Plays++;
                    else p2Plays++;
                    if (playedId != null && all24Set.Contains(playedId))
                    {
                        playedAdmitted.Add(playedId);
                        if (before == 1) p1Admitted++;
                        else p2Admitted++;
                    }
                }
            }

            Check(p1Admitted >= 2 && p2Admitted >= 2,
                match.Label + $": AI did not play admitted Classic/HoF cards (p1Admitted={p1Admitted}/{p1Plays}, p2Admitted={p2Admitted}/{p2Plays}, turn={game.Turn}, state={game.State})");
            if (game.State == State.RUNNING) RoundTrip(game, match.Label + " soak");
            totalSteps += steps;
            Console.WriteLine($"  SOAK PASS {match.Label}: turns={game.Turn}, steps={steps}, admittedPlays={p1Admitted}+{p2Admitted} (totalPlays={p1Plays}+{p2Plays}), state={game.State}");
        }

        var unplayed = All24Ids.Where(id => !playedAdmitted.Contains(id)).ToArray();
        Check(unplayed.Length == 0,
            $"AI soak did not exercise all 24 admitted Classic/HoF cards; unplayed ({unplayed.Length}): {string.Join(", ", unplayed)}");
        Console.WriteLine($"  SOAK SUMMARY: {matches.Length} matches, {totalSteps} total steps, {playedAdmitted.Count}/24 admitted cards played, 0 stalls/fallbacks/illegal actions");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Classic/HoF 24: " + message);
}
