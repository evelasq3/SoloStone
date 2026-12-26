using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using static HK;

/// <summary>The Dalaran Heist: the cards that need SoloStone's own rules (in-hand shifting, Fatigue immunity, extra turns, the
/// Robes' cost and play limit, Discover picks).</summary>
internal static class HeistTreasureTestsB
{
    [CardTest("DALA_Hunter_HP2", "DALA_Hunter_HP2t", "DALA_Hunter_HP2e")]
    private static void PetTrainingAddsAShiftingChameleon()
    {
        Game game = H.NewGame(p1: CardClass.HUNTER);
        Use(game, "DALA_Hunter_HP2");
        IPlayable chameleon = game.Player1.HandZone.Single();
        H.Eq("DALA_Hunter_HP2t", chameleon.Card.Id, "a Shifting Chameleon");
        Round(game);
        IPlayable now = game.Player1.HandZone.First();
        H.Check(now.Card.Id != "DALA_Hunter_HP2t" && now.Card.Type == CardType.MINION && now.Card.Cost == 1, "a random 1-Cost minion: " + now.Card.Id);
        H.Check(Has(now, "DALA_Hunter_HP2e"), "still shifting");
        string first = now.Card.Id;
        bool changedAgain = false;
        for (int i = 0; i < 4 && !changedAgain; i++)
        {
            Round(game);
            IPlayable shape = game.Player1.HandZone.First();
            H.Check(shape.Card.Cost == 1 && shape.Card.Type == CardType.MINION, "each turn a 1-Cost minion");
            if (shape.Card.Id != first) changedAgain = true;
        }
        H.Check(changedAgain, "it keeps shifting each turn");
        var played = (Minion)game.Player1.HandZone.First();
        H.Play(game, played);
        H.Check(!Has(played, "DALA_Hunter_HP2e"), "played: the shifting ends");
    }

    [CardTest("LOOTA_832", "LOOTA_832e", "LOOTA_832e2")]
    private static void CloakOfInvisibilityGivesPermanentStealth()
    {
        Game game = H.NewGame();
        // Upstream 0.5.0: each friendly minion is stealthed as it arrives (the board is empty at the start of a game).
        Passive(game, game.Player1, "LOOTA_832");
        var yeti = (Minion)H.Play(game, Yeti);
        H.Check(yeti.HasStealth, "a new minion");
        yeti.IsExhausted = false;
        H.Attack(game, yeti, game.Player2.Hero);
        H.Check(yeti.HasStealth, "attacking doesn't break it");
        Minion enemy = H.Summon(game.Player2, Yeti);
        H.Check(!enemy.HasStealth, "not the opponent's");
    }

    [CardTest("LOOTA_833")]
    private static void MysteriousTomePlaysThreeSecrets()
    {
        Game game = H.NewGame();
        Passive(game, game.Player1, "LOOTA_833");
        H.Eq(3, game.Player1.SecretZone.Count, "three Secrets");
        H.Eq(3, game.Player1.SecretZone.Select(s => s.Card.Id).Distinct().Count(), "different ones");
    }

    [CardTest("DALA_747", "DALA_747e")]
    private static void ElixirOfVimDrawsTwoMoreAndIgnoresFatigue()
    {
        Game game = H.NewGame();
        Passive(game, game.Player1, "DALA_747");
        Round(game);
        H.Eq(3, game.Player1.HandZone.Count, "the turn's card and two more");
        SetDeck(game.Player1);
        Round(game);
        H.Eq(30, game.Player1.Hero.Health, "an empty deck: no Fatigue");
        H.Eq(0, game.Player1.Hero.Fatigue, "nothing counted");
    }

    [CardTest("DALA_700")]
    private static void ContinuumColliderGivesBothPlayersAnExtraTurn()
    {
        Game game = H.NewGame();
        H.Play(game, "DALA_700");
        H.EndTurn(game);
        H.Eq(game.Player1, game.CurrentPlayer, "my extra turn");
        H.EndTurn(game);
        H.Eq(game.Player2, game.CurrentPlayer, "the opponent's turn");
        H.EndTurn(game);
        H.Eq(game.Player2, game.CurrentPlayer, "and its extra turn");
        H.EndTurn(game);
        H.Eq(game.Player1, game.CurrentPlayer, "then turns alternate");
    }

    [CardTest("DALA_701", "DALA_701e")]
    private static void TheBoxShiftsIntoTreasures()
    {
        Game game = H.NewGame();
        IPlayable box = H.Give(game.Player1, "DALA_701");
        H.Check(!H.CanPlay(game, box), "it can't be played");
        Round(game);
        IPlayable now = game.Player1.HandZone.First();
        H.Check(now.Card.Id.StartsWith("DALA_7") && now.Card.Id != "DALA_701", "a random treasure: " + now.Card.Id);
        H.Check(Has(now, "DALA_701e"), "still shifting");
    }

    [CardTest("DALA_704")]
    private static void SuperSimianSphereSummonsAnImmuneElusiveMukla()
    {
        Game game = H.NewGame();
        H.Play(game, "DALA_704");
        Minion mukla = game.Player1.BoardZone.Single();
        H.Eq("EX1_014", mukla.Card.Id, "King Mukla");
        H.Check(mukla.IsImmune, "Immune");
        H.Check(mukla.CantBeTargetedBySpells && mukla.CantBeTargetedByHeroPowers, "Elusive");
        H.Eq(0, game.Player2.HandZone.Count, "summoned: no Battlecry (no Bananas for the opponent)");
    }

    [CardTest("DALA_735", "DALA_735e")]
    private static void RobesOfGaudinessHalveCostsButAllowOnlyTwoCards()
    {
        Game game = H.NewGame();
        Passive(game, game.Player1, "DALA_735");
        IPlayable ball = H.Give(game.Player1, Fireball), yeti = H.Give(game.Player1, Yeti), raptor = H.Give(game.Player1, Raptor),
            five = H.Give(game.Player1, "CS2_032");
        H.Eq(2, ball.Cost, "4 → 2");
        H.Eq(3, five.Cost, "7 → 3 (rounded down)");
        H.Play(game, ball, game.Player2.Hero);
        H.Eq(8, game.Player1.RemainingMana, "it was paid at half");
        H.Play(game, yeti);
        H.Check(!H.CanPlay(game, raptor), "a third card can't be played");
        Round(game);
        H.Check(H.CanPlay(game, raptor), "a new turn: two more");
    }

    [CardTest("DALA_740", "DALA_740e")]
    private static void WondrousWisdomballSometimesHelps()
    {
        int helped = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            Game game = H.NewGame(seed: seed);
            Passive(game, game.Player1, "DALA_740");
            H.Check(Has(game.Player1, "DALA_740e"), "its enchantment on the player");
            for (int i = 0; i < 3; i++)
            {
                game.Player1.UsedMana = 0;
                H.Play(game, Moonfire, game.Player2.Hero);
                H.Play(game, Wisp);
            }
            int damage = 30 - game.Player2.Hero.Health + (30 - game.Player1.Hero.Health);
            if (damage > 3 || game.Player1.BoardZone.Any(m => m.Card.Rarity == Rarity.LEGENDARY)) helped++;
        }
        H.Check(helped > 0 && helped < 30, "occasionally with calibrated rate: " + helped + " of 60");
    }

    [CardTest("DALA_740e")]
    private static void WisdomballTauntAdviceExcludesColossalBodies()
    {
        var game = H.NewGame(poolFormat: GenerationFormat.Wild);
        H.EndTurn(game);
        var enemy = H.Summon(game.Player2, Wisp);
        Passive(game, game.Player1, "DALA_740");
        var handPool = MatchRandomPool.For(game, PoolDestination.Hand).All;
        const GameTag colossal = (GameTag)2247;
        var body = handPool.First(card => card[colossal] > 0 && card.ColossalAppendageIds != null);
        // The pinned pool admits Colossal bodies, but currently none have printed Taunt.
        var tauntProperty = typeof(Card).GetProperty(nameof(Card.Taunt));
        bool originalTaunt = body.Taunt;
        try
        {
            tauntProperty.SetValue(body, true);
            var handTaunts = handPool.Where(card => card.Type == CardType.MINION && card.Taunt).ToList();
            int bodyIndex = handTaunts.IndexOf(body);
            H.Check(bodyIndex >= 0, "the hand generation pool can select the fixture Colossal Taunt");
            int seed = Enumerable.Range(1, 200000).First(seed =>
            {
                var random = new Util.DeepCloneableRandom(seed);
                return random.Next(100) < 6 && random.Next(handTaunts.Count) == bodyIndex;
            });
            game.SetRandomSeed(seed);
            game.PowerHistory.Last.Clear();
            int hpBefore = game.Player1.Hero.Health;
            H.Attack(game, enemy, game.Player1.Hero);
            H.Eq(hpBefore - enemy.AttackDamage, game.Player1.Hero.Health, "attack resolves damage before Taunts spawn");
            H.Eq(3, game.Player1.BoardZone.Count, "Taunt advice summons three minions after the attack");
            H.Check(game.Player1.BoardZone.All(minion => minion.HasTaunt && minion.Card[colossal] == 0),
                "all three are non-Colossal Taunts");
            var post = game.PowerHistory.Last.ToList();
            int dmgIdx = post.FindIndex(e => e is SabberStoneCore.Kettle.PowerHistoryTagChange tc
                && tc.EntityId == game.Player1.Hero.Id && tc.Tag == GameTag.DAMAGE && tc.Value == enemy.AttackDamage);
            int tauntIdx = post.FindIndex(e => e is SabberStoneCore.Kettle.PowerHistoryFullEntity fe
                && game.Player1.BoardZone.Any(m => m.Id == fe.Entity.Id));
            H.Check(dmgIdx >= 0 && tauntIdx > dmgIdx,
                $"PowerHistory orders hero attack damage strictly before Taunt summons (entries={post.Count}, dmg={dmgIdx}, taunt={tauntIdx})");
        }
        finally
        {
            tauntProperty.SetValue(body, originalTaunt);
        }
    }

    [CardTest("DALA_740e")]
    private static void WisdomballPolicyEnforcesCooldownCapTimingAndScaling()
    {
        // Deterministic seed that guarantees a hit under early 6% roll.
        int hitSeed = Enumerable.Range(1, 5000).First(s => new Util.DeepCloneableRandom(s).Next(100) < 6);

        // 0. Wisp-only minion play: Legendary transform actually fires on ordinary play (Astra #2).
        {
            var game = H.NewGame();
            Passive(game, game.Player1, "DALA_740");
            game.SetRandomSeed(hitSeed);
            H.Play(game, Wisp);
            var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Check(game.Player1.BoardZone.Count == 1 && game.Player1.BoardZone[0].Card.Rarity == Rarity.LEGENDARY,
                "Wisp transforms into a Legendary minion on ordinary play");
            H.Eq(1, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "minion transform increments activation count");
        }

        // 1. Low-threat and Dormant/Untouchable summons never trigger Wisdomball — drain pending summons before asserting.
        {
            var game = H.NewGame();
            H.EndTurn(game);
            Passive(game, game.Player1, "DALA_740");
            game.SetRandomSeed(hitSeed);
            H.Summon(game.Player2, "GVG_093");
            game.DeathProcessingAndAuraUpdate();
            H.Eq(0, game.Player1.BoardZone.Count, "lone 0/2 Target Dummy never triggers Wisdomball Taunts");
            var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(0, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "low-threat summon consumes no activation");

            // Even with 2 existing interactable enemies, a Dormant/Untouchable summon must not trigger Wisdomball.
            var game2 = H.NewGame();
            H.EndTurn(game2);
            H.Summon(game2.Player2, "CS2_182");
            H.Summon(game2.Player2, "CS2_182");
            game2.DeathProcessingAndAuraUpdate();
            Passive(game2, game2.Player1, "DALA_740");
            game2.SetRandomSeed(hitSeed);
            var dormant = H.Summon(game2.Player2, "CORE_BT_156");
            game2.DeathProcessingAndAuraUpdate();
            H.Check(dormant.IsDormant && dormant.Untouchable, "CORE_BT_156 enters play Dormant and Untouchable");
            H.Eq(0, game2.Player1.BoardZone.Count, "Dormant summon never triggers Wisdomball even with 2 existing enemies");
            var ench2 = game2.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(0, ench2[GameTag.TAG_SCRIPT_DATA_NUM_2], "Dormant summon consumes no activation");
        }

        // 2. Cooldown (>= 4 turns) and early-run cap (3 activations), plus late-run 4th activation.
        {
            var game = H.NewGame();
            Passive(game, game.Player1, "DALA_740");
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(2, (30 - game.Player2.Hero.Health) + (30 - game.Player1.Hero.Health),
                "CastSpellCopy fires once (random target) and does not recursively re-trigger");
            var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(1, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "activation count increments to 1");
            H.Eq(game.Turn, ench[GameTag.TAG_SCRIPT_DATA_NUM_1], "last triggered turn recorded on enchantment");

            // CloneExact + Snapshot round-trip preserve Wisdomball activation state.
            var clone = game.CloneExact();
            var cloneEnch = clone.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(1, cloneEnch[GameTag.TAG_SCRIPT_DATA_NUM_2], "CloneExact preserves activation count");
            H.Eq(game.Turn, cloneEnch[GameTag.TAG_SCRIPT_DATA_NUM_1], "CloneExact preserves last triggered turn");
            var snap = Game.LoadSnapshot(game.SaveSnapshot());
            var snapEnch = snap.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(1, snapEnch[GameTag.TAG_SCRIPT_DATA_NUM_2], "Snapshot preserves activation count");
            H.Eq(game.Turn, snapEnch[GameTag.TAG_SCRIPT_DATA_NUM_1], "Snapshot preserves last triggered turn");

            // Same turn and +2 turns: blocked by 4-turn cooldown even with a guaranteed hit seed.
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(3, (30 - game.Player2.Hero.Health) + (30 - game.Player1.Hero.Health),
                "cooldown blocks second trigger on same turn");
            H.Eq(1, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "activation count remains 1 during cooldown");

            H.EndTurn(game); H.EndTurn(game);
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(1, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "cooldown blocks second trigger before 4 turns elapse");

            // Advance past 4 turns: eligible again and obeys early-run cap (3 activations).
            H.EndTurn(game); H.EndTurn(game);
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(2, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "eligible again after 4 turns");

            for (int i = 0; i < 2; i++) { H.EndTurn(game); H.EndTurn(game); }
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            if (game.Player1.HandZone.Count >= 9) game.Player1.HandZone.Remove(game.Player1.HandZone.First());
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(3, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "third activation hits early-run cap");

            for (int i = 0; i < 2; i++) { H.EndTurn(game); H.EndTurn(game); }
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            if (game.Player1.HandZone.Count >= 9) game.Player1.HandZone.Remove(game.Player1.HandZone.First());
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(3, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "early-run cap blocks fourth activation");

            // Late-run progression allows a fourth activation, then blocks the fifth.
            game.Player1[(GameTag)34703] = 6;
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            if (game.Player1.HandZone.Count >= 9) game.Player1.HandZone.Remove(game.Player1.HandZone.First());
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(4, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "late-run cap permits a fourth activation");
            for (int i = 0; i < 2; i++) { H.EndTurn(game); H.EndTurn(game); }
            game.SetRandomSeed(hitSeed);
            game.Player1.UsedMana = 0;
            if (game.Player1.HandZone.Count >= 9) game.Player1.HandZone.Remove(game.Player1.HandZone.First());
            H.Play(game, Moonfire, game.Player2.Hero);
            H.Eq(4, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "late-run cap blocks a fifth activation");
        }

        // 3. No trigger during Step.MAIN_BEGIN opening/setup draws.
        {
            var game = H.NewGame();
            Passive(game, game.Player1, "DALA_740");
            game.Step = Step.MAIN_BEGIN;
            int handBefore = game.Player1.HandZone.Count;
            game.SetRandomSeed(hitSeed);
            Generic.Draw(game.Player1, Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), zone: game.Player1.DeckZone));
            H.Eq(handBefore + 1, game.Player1.HandZone.Count, "MAIN_BEGIN draws never trigger Wisdomball copy advice");
        }

        // 4. An earlier TURN_START effect (adding 2 cards to hand before Wisdomball's queued TURN_START task executes)
        // leaves Wisdomball unspent and emits no empty TRIGGER block.
        {
            var game = H.NewGame();
            var earlierFill = new SabberStoneCore.Triggers.Trigger(TriggerType.TURN_START)
            {
                SingleTask = new SabberStoneCore.Tasks.SimpleTasks.CustomTask((g, c, s, t, stack) =>
                {
                    Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId("CS2_182")));
                    Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId("CS2_182")));
                })
            };
            earlierFill.Activate(game.Player1.Hero);
            Passive(game, game.Player1, "DALA_740");
            H.EndTurn(game);
            foreach (var c in game.Player1.HandZone.ToList()) game.Player1.HandZone.Remove(c);
            Generic.AddHandPhase(game.Player1, Entity.FromCard(game.Player1, Cards.FromId("CS2_182")));
            // Put a Weapon on top so MainDraw skips the minion/spell DRAW trigger.
            game.Player1.DeckZone.Add(Entity.FromCard(game.Player1, Cards.FromId("CS2_091")));
            var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            game.PowerHistory.Last.Clear();
            game.SetRandomSeed(hitSeed);
            H.EndTurn(game); // 1 card in hand -> earlier TURN_START fills to 3 -> Wisdomball skips -> natural weapon draw reaches 4
            H.Eq(4, game.Player1.HandZone.Count, "earlier TURN_START fill + draw produces exactly 4 cards (no duplicates)");
            H.Eq(0, ench[GameTag.TAG_SCRIPT_DATA_NUM_2],
                $"Wisdomball does not spend activation after earlier TURN_START effect fills hand past 2 (hand={game.Player1.HandZone.Count}, lastTurn={ench[GameTag.TAG_SCRIPT_DATA_NUM_1]}, turn={game.Turn})");
            H.Check(!game.PowerHistory.Last.Any(e => e is SabberStoneCore.Kettle.PowerHistoryBlockStart bs && bs.Source == ench.Id),
                "skipped Wisdomball trigger emits no empty TRIGGER block");
        }

        // 4b. Nested draw-producing advice (AFTER_CAST on Arcane Intellect) never chains DRAW advice,
        // even when the RNG rolls right after AFTER_CAST would also hit.
        {
            int nestedSeed = Enumerable.Range(1, 50000).First(s =>
            {
                var r = new Util.DeepCloneableRandom(s);
                return r.Next(100) >= 6 && r.Next(100) >= 6 && r.Next(100) < 6 && r.Next(100) < 6;
            });
            var game = H.NewGame();
            Passive(game, game.Player1, "DALA_740");
            foreach (var c in game.Player1.HandZone.ToList()) game.Player1.HandZone.Remove(c);
            game.Player1.BaseMana = 10;
            game.Player1.UsedMana = 0;
            int deckBefore = game.Player1.DeckZone.Count;
            game.SetRandomSeed(nestedSeed);
            H.Play(game, "CS2_023");
            var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
            H.Eq(deckBefore - 4, game.Player1.DeckZone.Count, "copied Arcane Intellect draws 4 cards total");
            H.Eq(4, game.Player1.HandZone.Count, "nested draws inside CastSpellCopy add no Wisdomball copy advice");
            H.Eq(1, ench[GameTag.TAG_SCRIPT_DATA_NUM_2], "nested draws inside CastSpellCopy never re-trigger Wisdomball");
        }

        // 5. Fixed-seed frequency distribution: early (0 bosses) strictly < late (6 bosses), both realistically occasional.
        int CountTriggers(int bossesDefeated)
        {
            int hits = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var game = H.NewGame(seed: seed);
                game.Player1[(GameTag)34703] = bossesDefeated;
                Passive(game, game.Player1, "DALA_740");
                game.Player1.UsedMana = 0;
                H.Play(game, Moonfire, game.Player2.Hero);
                var ench = game.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DALA_740e");
                hits += ench[GameTag.TAG_SCRIPT_DATA_NUM_2];
            }
            return hits;
        }
        int earlyHits = CountTriggers(0);
        int lateHits = CountTriggers(6);
        H.Check(earlyHits >= 4 && earlyHits <= 28, "early Wisdomball single-opportunity hits stay near 6%: " + earlyHits + "/200");
        H.Check(lateHits > earlyHits && lateHits <= 40, "late Wisdomball single-opportunity hits strictly scale up near 10%: " + lateHits + "/200");
    }

    [CardTest("DALA_711")]
    private static void DreamgroveRingSummonsFiveCopiesOfADiscoveredLegendary()
    {
        Game game = H.NewGame();
        H.Play(game, "DALA_711");
        H.Check(game.Player1.Choice != null, "a Discover");
        H.Check(game.Player1.Choice.Choices.All(id => game.IdEntityDic[id].Card.Rarity == Rarity.LEGENDARY), "Legendary minions");
        H.Choose(game);
        H.Eq(5, game.Player1.BoardZone.Count, "five copies");
        H.Eq(1, game.Player1.BoardZone.Select(m => m.Card.Id).Distinct().Count(), "of the one picked");
    }

    [CardTest("DALA_717")]
    private static void CaseStudyDiscoversAQuestReward()
    {
        string[] rewards = { "UNG_940t8", "UNG_116t", "UNG_067t1", "UNG_954t1", "UNG_942t", "UNG_829t1", "UNG_920t1", "UNG_934t1", "UNG_028t" };
        Game game = H.NewGame();
        H.Play(game, "DALA_717");
        H.Choose(game);
        H.Check(rewards.Contains(game.Player1.HandZone.Single().Card.Id), "a Quest Reward in hand");
    }
}
