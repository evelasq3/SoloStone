using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsQuickdrawProof
{
    private static void Verify(bool condition, string message) => Core2026Proof.Check(condition, "Quickdraw: " + message);

    [GroupProof("badlands-quickdraw")]
    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            {
                var game = new Game(new GameConfig { RandomSeed = 31, StartPlayer = 1,
                    SkipMulligan = true, Shuffle = false, History = history, Logging = false,
                    FormatType = FormatType.FT_WILD, Player1HeroClass = CardClass.MAGE,
                    Player2HeroClass = CardClass.MAGE,
                    Player1Deck = Enumerable.Repeat(Cards.FromId("WW_360"), 30).ToList(),
                    Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_231"), 30).ToList() });
                game.StartGame();
                Verify(game.Player1.HandZone.Count(QuickdrawRules.Active) == 1,
                    "first normal draw qualifies, starting hand does not");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var gang = Add(p, "WW_360");
                PlayEntity(game, p, gang);
                End(game);
                var opposingEntry = Add(p, "WW_360");
                Verify(!QuickdrawRules.Active(opposingEntry), "entry on opponent turn is not playable Quickdraw");
                End(game);
                Verify(!QuickdrawRules.Active(opposingEntry), "entry on opponent turn does not carry eligibility into own turn");
                Generic.ReturnToHandBlock(p, (Minion)gang);
                Verify(QuickdrawRules.Active(gang), "return creates a new same-turn hand entry");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var spell = (Spell)Add(p, "WW_823");
                p.Hero.Damage = 8;
                p.UsedMana = 4;
                Generic.CastSpell(p, game, spell, p.Hero, 0);
                Verify(p.Hero.Damage == 1 && p.UsedMana == 4,
                    "automatic cast of fresh hand entity heals but is not a paid Quickdraw play");
            }

            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history);
                var p = game.Player1;
                var gang = Add(p, "WW_360");
                Verify(QuickdrawRules.Active(gang), "same-turn hand entry activates");
                if (!fresh)
                {
                    End(game); End(game);
                    Verify(!QuickdrawRules.Active(gang), "held through next turn expires");
                }
                foreach (var next in new[] { game.CloneExact(history: history), Game.LoadSnapshot(game.SaveSnapshot()), game })
                {
                    var player = next.Player1;
                    var source = player.HandZone.Single(x => x.Id == gang.Id);
                    Verify(QuickdrawRules.Active(source) == fresh, "clone and snapshot preserve eligibility");
                    PlayEntity(next, player, source);
                    Verify(player.BoardZone.Count(x => x.Card.Id == "WW_360") == (fresh ? 3 : 2),
                        "one Battlecry plus independent Quickdraw copy");
                    Verify(!QuickdrawRules.Played(source), "completed primary has no lingering eligibility");
                }
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                Summon(p, "LOE_077");
                Play(game, p, "WW_360");
                Verify(p.BoardZone.Count(x => x.Card.Id == "WW_360") == 4,
                    "Brann doubles Battlecry only, not independent Quickdraw");
            }

            foreach (bool combo in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                if (combo) Play(game, p, "CS2_231");
                int before = p.HandZone.Count(x => x.Card.Id == "GAME_005");
                Play(game, p, "WW_363");
                Verify(p.HandZone.Count(x => x.Card.Id == "GAME_005") == before + 1, "Quickdraw OR Combo grants one Coin");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var serpent = Add(p, "WW_808");
                PlayEntity(game, p, serpent);
                Verify(((Minion)serpent).IsImmune, "fresh Serpent is Immune");
                End(game);
                Verify(!((Minion)serpent).IsImmune, "Immune expires at end of turn");
            }

            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var spell = Add(p, "WW_436");
                var coin = Add(p, "GAME_005");
                if (!fresh) { End(game); End(game); }
                PlayEntity(game, p, spell);
                Verify(p.BoardZone.Count(m => m.Card.Id == "WW_437t") == 2,
                    "Trolley Problem creates two Tram Cars");
                Verify((coin.Zone == p.HandZone) == fresh, "fresh Trolley Problem waives discard");
            }

            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var dragon = Add(p, "WW_434");
                if (!fresh) { End(game); End(game); }
                p.Hero.Damage = 10;
                PlayEntity(game, p, dragon, fresh ? p.Opponent.Hero : null);
                Verify(p.Opponent.Hero.Damage == (fresh ? 6 : 0)
                    && p.Hero.Damage == (fresh ? 4 : 10), "only fresh Sunspot Dragon damages and lifesteals");
            }

            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var slinger = Add(p, "WW_900");
                var first = Summon(p.Opponent, "CS2_182");
                var second = Summon(p.Opponent, "CS2_182");
                if (!fresh) { End(game); End(game); }
                PlayEntity(game, p, slinger);
                Verify(first.Damage + second.Damage == (fresh ? 4 : 2), "fresh Slinger also damages an adjacent minion");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var fresh = Add(p, "WW_377");
                Verify(fresh.IsValidPlayTarget(null), "fresh Heat Wave accepts no target on empty board");
                PlayEntity(game, p, fresh);
                Verify(p.Opponent.Hero.Damage == 2, "fresh Heat Wave hits enemy hero on empty board");

                var stale = Add(p, "WW_377");
                End(game); End(game); p.BaseMana = 10; p.UsedMana = 0;
                Verify(!stale.IsPlayableByCardReq && !stale.IsValidPlayTarget(null)
                    && !p.Options().Any(t => t.Source?.Id == stale.Id), "old Heat Wave cannot play on empty board");
                var first = Summon(p.Opponent, "CS2_182");
                var second = Summon(p.Opponent, "CS2_182");
                Verify(!stale.IsValidPlayTarget(null) && stale.IsValidPlayTarget(first),
                    "old Heat Wave requires enemy minion target");
                PlayEntity(game, p, stale, first);
                Verify(first.Damage == 2 && second.Damage == 2 && p.Opponent.Hero.Damage == 2,
                    "old Heat Wave hits target and neighbors, not hero");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var spell = Add(p, "WW_823");
                p.Hero.Damage = 8;
                var option = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && t.Source?.Id == spell.Id && t.Target?.Id == p.Hero.Id);
                Verify(game.Process(option), "fresh Rehydrate plays");
                Verify(p.UsedMana == 0 && p.Hero.Damage == 1, "same-turn Rehydrate heals and refreshes two");
                var old = Add(p, "WW_823");
                End(game); End(game); p.BaseMana = 10; p.UsedMana = 0;
                p.Hero.Damage = 8;
                option = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && t.Source?.Id == old.Id && t.Target?.Id == p.Hero.Id);
                Verify(game.Process(option), "old Rehydrate plays");
                Verify(p.UsedMana == 2 && p.Hero.Damage == 1, "old Rehydrate heals without mana refresh");
            }
        }
        Console.WriteLine("Badlands Quickdraw proof passed.");
    }
}
