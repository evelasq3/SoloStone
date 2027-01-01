using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class HistoryScenes
{
    private static void ReturningCards()
    {
        Scene("35.0.0", "LOOT_412", () =>
        {
            var game = NewGame();
            var player = game.Player1;
            var held = Add(player, "CS2_182");
            Kill(game, Summon(player, "LOOT_412"));
            var copy = player.BoardZone.Single();
            Check(held.Zone == player.HandZone && copy.Card == held.Card && copy.AttackDamage == 1 && copy.Health == 1,
                "Illusionist leaves the original in hand and summons a 1/1 copy");
        });

        foreach (var (date, id, count) in new[] { ("35.0.3", "REV_507", 5), ("35.2.0", "REV_507", 3),
            ("36.6.3", "REV_511", 5), ("37.0.2", "REV_511", 3) })
            Scene(date, id, () =>
            {
                var game = NewGame(CardClass.DEMONHUNTER);
                var player = game.Player1;
                foreach (var card in new[] { "CS2_182", "CS2_200", "CS2_168", "CS2_121", "CS2_171" }) Add(player, card);
                Play(game, player, id);
                Check(player.Choice.Choices.Count == count, id + " cards offered to shuffle");
                VioletPick(game);
                Check(player.HandZone.Count == 4, id + " shuffles one real card");
            });

        Scene("35.0.0", "TID_708t", () =>
        {
            var game = NewGame(CardClass.MAGE);
            Summon(game.Player1, "TID_708t");
            Check(game.Player1.CurrentSpellPower == 2, "Jellyfish Spell Damage");
        });

        foreach (var (date, buff) in new[] { ("35.0.0", 2), ("35.0.3", 1) })
            Scene(date, "TLC_222e", () =>
            {
                var game = NewGame();
                var player = game.Player1;
                var beast = (Minion)Entity.FromCard(player, Cards.FromId("CS2_171"), zone: player.DeckZone);
                var elemental = (Minion)Entity.FromCard(player, Cards.FromId("CS2_033"), zone: player.DeckZone);
                Play(game, player, "TLC_222");
                foreach (var minion in new[] { beast, elemental })
                    Check(minion.Zone == player.HandZone && minion.AttackDamage == minion.Card.ATK + buff
                        && minion.Health == minion.Card.Health + buff, "Firehawk buffs both draws");
            });

        foreach (var (date, health) in new[] { ("35.0.0", 2), ("35.6.2", 1) })
            Scene(date, "TLC_233e", () =>
            {
                var game = NewGame();
                var ally = Summon(game.Player1, "CS2_120");
                Play(game, game.Player1, "TLC_233");
                Check(ally.HasTaunt && ally.Health == ally.Card.Health + health && ally.AttackDamage == ally.Card.ATK + 1,
                    "Hatchery Helper stats and Taunt");
            });

        Scene("35.0.0", "AT_011 and CFM_606", () =>
        {
            var g = NewGame(CardClass.PRIEST);
            var p = g.Player1;
            var champion = Summon(p, "AT_011");
            var geode = Summon(p, "CFM_606");
            int attack = champion.AttackDamage;
            geode.Damage = 2;
            geode.TakeHeal(p.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(geode.Damage == 1 && p.BoardZone.Count == 2 && champion.AttackDamage == attack,
                "partial healing does not trigger Overheal");
            champion.TakeHeal(p.Hero, 1);
            geode.TakeHeal(p.Hero, 2);
            g.DeathProcessingAndAuraUpdate();
            Check(p.BoardZone.Count == 3 && champion.AttackDamage == attack + 2, "own excess healing");
        });

        Scene("35.0.0", "EX1_323", () =>
        {
            var game = NewGame(CardClass.WARLOCK);
            var player = game.Player1;
            player.Hero.Damage = 4;
            Play(game, player, "EX1_323");
            var hero = player.Hero;
            Check(hero.Card.Id == "EX1_323" && hero.Health == 26 && hero.Armor == 5,
                "Jaraxxus retains health and gives five Armor");
            Check(hero.HeroPower.Card.Id == "EX1_tk33" && hero.Weapon?.Card.Id == "EX1_323w"
                && hero.Weapon.AttackDamage == 3 && hero.Weapon.Durability == 8, "INFERNO! and Blood Fury");
        });

        foreach (var (date, after) in new[] { ("35.0.0", true), ("37.0.2", false) })
            Scene(date, "EX1_614", () =>
            {
                var game = NewGame(CardClass.WARLOCK);
                var player = game.Player1;
                Summon(player, "EX1_614");
                Play(game, player, "CS2_064");
                Check(player.BoardZone.Any(m => m.Card.Id == "EX1_614t" && m.Damage == 0) == after,
                    "only Xavius summons after Dread Infernal deals damage");
                if (after)
                {
                    var satyr = player.BoardZone.Single(m => m.Card.Id == "EX1_614t");
                    Check(satyr.Card.Name == "Xavian Satyr" && satyr.Card.IsRace(Race.DEMON)
                        && satyr.AttackDamage == 2 && satyr.Health == 1, "Xavius summons a 2/1 Demon");
                }
            });

        foreach (var (date, spells) in new[] { ("35.0.0", 2), ("35.0.3", 3) })
            Scene(date, "EDR_845 and EDR_845e1", () =>
            {
                var g = new Game(new GameConfig
                {
                    StartPlayer = 1, RandomSeed = 1, Shuffle = false, SkipMulligan = false,
                    History = true, Logging = false, Player1HeroClass = CardClass.DRUID,
                    Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 29).Append(Cards.FromId("EDR_845")).ToList(),
                    Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
                });
                g.StartGame();
                foreach (var owner in new[] { g.Player1, g.Player2 })
                    Check(g.Process(ChooseTask.Mulligan(owner, owner.Choice.Choices.ToList())), "Hamuul opening");
                g.MainBegin();
                var p = g.Player1;
                Check(ImbueRules.Count(p) == 1, "Hamuul initial Imbue");
                for (int count = 1; count <= 2 * spells; count++)
                {
                    Play(g, p, "GAME_005");
                    Check(ImbueRules.Count(p) == 1 + count / spells, "Hamuul after " + count + " spells");
                }
            });

        foreach (bool doubled in new[] { false, true })
            Scene("35.0.0", "EDR_271 and EDR_271t", () =>
            {
                var g = NewGame(CardClass.DRUID);
                var p = g.Player1;
                if (doubled) Summon(p, "DAL_575");
                Play(g, p, "EDR_271");
                Play(g, p, "EX1_169");
                if (!doubled)
                    Play(g, p, "UNG_022", p.BoardZone.Single(m => m.Card.Id == "EDR_271t"));
                var treants = p.BoardZone.Where(m => m.Card.Id == "EDR_271t").ToArray();
                Check(treants.Length == 2, doubled ? "Khadgar extra summon" : "Mirage Caller copy");
                foreach (var treant in treants)
                {
                    Check(treant[GameTag.TAG_SCRIPT_DATA_NUM_1] == Cards.FromId("EX1_169").AssetId, "Treant remembers the spell");
                    Kill(g, treant);
                }
                Check(p.HandZone.Count == treants.Length && p.HandZone.All(c => c.Card.Id == "EX1_169"),
                    "every Treant returns the triggering Nature spell");
            });

        foreach (var (date, chooses) in new[] { ("35.0.3", false), ("35.2.0", true) })
            Scene(date, "EDR_518", () =>
            {
                var g = NewGame(CardClass.SHAMAN);
                var m1 = Add(g.Player1, "CS2_182");
                var m2 = Add(g.Player1, "CS2_200");
                Play(g, g.Player1, "EDR_518");
                bool hasChoice = g.Player1.Choice != null;
                Check(hasChoice == chooses, $"Living Garden choice at {date}: expected {chooses}, got {hasChoice}");
                if (!chooses)
                    Check(m1.Cost == m1.Card.Cost - 1 || m2.Cost == m2.Card.Cost - 1, "one minion discounted randomly at 35.0.3");
            });

        foreach (var (date, points) in new[] { ("36.6.3", 1), ("37.0.2", 3) })
            foreach (string spell in new[] { "BT_021", "TRL_339", "TLC_434" })
                Scene(date, spell + " keep all", () =>
                {
                    var game = NewGame(spell == "BT_021" ? CardClass.MAGE :
                        spell == "TRL_339" ? CardClass.HUNTER : CardClass.DEATHKNIGHT);
                    var player = game.Player1;
                    Play(game, player, "TLC_460");
                    var quest = player.SecretZone.ModernQuests.Single();
                    EmptyVioletDeck(player);
                    if (spell == "TRL_339")
                        foreach (var id in new[] { "CS2_171", "CS2_172", "CS2_125" })
                            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)));
                    if (spell == "TLC_434") CorpseRules.Gain(player, 5);
                    Play(game, player, spell);
                    Check(player.HandZone.Count == 3 && quest.QuestProgress == points,
                        $"all three cards drawn, expected {points} Discover progress, got {quest.QuestProgress}");
                });

        foreach (var (date, legendary) in new[] { ("36.6.3", true), ("37.0.2", false) })
            Scene(date, "FP1_025", () =>
            {
                var game = NewGame(CardClass.SHAMAN);
                var player = game.Player1;
                var target = Summon(player, "EX1_016");
                var ordinary = Summon(player, "CS2_200");
                var spell = Add(player, "FP1_025");
                var legal = player.Options().Where(t => t.Source == spell).Select(t => t.Target?.Id).ToArray();
                Check(legal.Contains(ordinary.Id) && legal.Contains(target.Id) == legendary, "Reincarnate targeting");
            });

        foreach (var (date, required) in new[] { ("36.4.0", 7), ("36.4.2", 8) })
            Scene(date, "TLC_460", () =>
            {
                var g = NewGame();
                var p = g.Player1;
                Play(g, p, "TLC_460");
                var quest = p.SecretZone.ModernQuests.Single();
                Check(quest.QuestTotalProgress == required, "dated Discover goal");
                QuestRules.Advance(quest, required - 1);
                Check(quest.Zone == p.SecretZone && quest.QuestProgress == required - 1, "quest still active");
                Play(g, p, "TLC_451");
                VioletPick(g);
                Check(quest.Zone == p.GraveyardZone, "quest completed at its dated goal");
            });

        foreach (var (date, discount) in new[] { ("36.6.0", 3), ("36.6.3", 2) })
            Scene(date, "TLC_600", () =>
            {
                var g = NewGame();
                var wyrm = Add(g.Player1, "TLC_600");
                Play(g, g.Player1, "NEW1_023");
                End(g);
                End(g);
                Check(wyrm.Cost == 8 - discount, $"Windpeak Wyrm Kindred costs {8 - discount} at {date}, got {wyrm.Cost}");
            });

        void DiscoverScene(string date, string id, int discount) => Scene(date, id, () =>
        {
            var g = NewGame();
            var p = g.Player1;
            Play(g, p, id);
            var decision = g.GetPendingDecisions().Single();
            var pick = decision.Options.First(o => g.IdEntityDic[o.OptionId].Card.Cost > 0).OptionId;
            Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { pick }), out var error), error);
            var chosen = (Minion)p.HandZone.Single();
            Check(chosen.Cost == chosen.Card.Cost - discount && chosen.AttackDamage == chosen.Card.ATK
                && chosen.Health == chosen.Card.Health, "chosen card stats and cost");
        });
        DiscoverScene("36.0.3", "GIL_836", 0);
        DiscoverScene("36.2.2", "GIL_836", 1);
        DiscoverScene("36.0.3", "CORE_GIL_836", 0);
        DiscoverScene("36.2.2", "CORE_GIL_836", 1);

        foreach (var (date, chooses) in new[] { ("35.0.3", false), ("35.2.0", true) })
            Scene(date, "AV_308", () =>
            {
                var g = NewGame(CardClass.WARLOCK);
                Add(g.Player1, "BAR_891");
                Add(g.Player1, "BAR_914");
                Add(g.Player1, "BT_035");
                Add(g.Player1, "BT_199");
                var fel = g.Player1.HandZone.Select(c => c.Card.Id).ToArray();
                Play(g, g.Player1, "AV_308");
                bool hasChoice = g.Player1.Choice != null;
                if (chooses) Check(g.Player1.Choice?.Choices.Count == 4, "Grave Defiler offers every Fel spell");
                else Check(g.Player1.HandZone.Count == 5 && g.Player1.HandZone.All(c => fel.Contains(c.Card.Id)),
                    "Grave Defiler copied a Fel spell");
                Check(hasChoice == chooses, $"Grave Defiler choice at {date}: expected {chooses}, got {hasChoice}");
            });

        foreach (var (date, floorOne) in new[] { ("35.0.0", false), ("35.0.3", true) })
            Scene(date, "GDB_457", () =>
            {
                var g = NewGame(CardClass.PALADIN);
                var ogre = Summon(g.Player1, "CS2_200");
                Play(g, g.Player1, "GDB_457", ogre);
                var ghost = g.Player1.HandZone.Single(e => e.Card.Id == "GDB_457" && e[GameTag.GHOSTLY] == 1);
                SabberStoneCore.Actions.CostRules.AddModifier((Playable)ghost, SabberStoneCore.Enchants.EffectOperator.SUB, 2);
                Check(ghost.Cost == (floorOne ? 1 : 0), $"Lightspeed ghostly copy cost at {date}: expected {(floorOne ? 1 : 0)}, got {ghost.Cost}");
                Check(ghost.Card.Echo == floorOne, $"Lightspeed Echo flag at {date}: expected {floorOne}, got {ghost.Card.Echo}");
            });

        foreach (var (date, repeat) in new[] { ("35.0.0", true), ("35.0.3", false) })
            Scene(date, "RLK_803", () =>
            {
                var g = NewGame(CardClass.MAGE);
                Play(g, g.Player1, "CS2_029", g.Player2.Hero);
                int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == g.Player1.Id);
                Play(g, g.Player1, "RLK_803");
                int castsAfterFirst = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == g.Player1.Id);
                Check(castsAfterFirst > castsBefore, $"first Rommath recasts generated Fireball (before={castsBefore}, after={castsAfterFirst})");
                Play(g, g.Player1, "RLK_803");
                int castsAfterSecond = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == g.Player1.Id);
                Check((castsAfterSecond > castsAfterFirst) == repeat, $"second Rommath at {date}: before={castsAfterFirst}, after={castsAfterSecond}");
            });

        foreach (var (date, equips) in new[] { ("36.0.0", true), ("36.0.3", false) })
            Scene(date, "SW_075", () =>
            {
                var g = NewGame();
                for (int i = 0; i < 7; i++) Kill(g, Summon(g.Player1, "SW_075"));
                bool hasSword = g.Player1.Hero.Weapon?.Card.Id == "SW_075t";
                Check(hasSword == equips, $"Elwynn Boar 7th death at {date}: expected {equips}, got {hasSword}");
            });
    }
}
