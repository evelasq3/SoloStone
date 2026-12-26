using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class Layer2LegacyParityProof
{
    private static (Game Game, Controller Player) Fresh(CardClass heroClass = CardClass.PRIEST)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.WARRIOR, History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            FormatType = FormatType.FT_WILD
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
        }
        return (game, game.Player1);
    }

    internal static void Run()
    {
        // CS1_112 Holy Nova: 3 mana, 2 damage to enemy minions only (enemy hero untouched), heals friends.
        {
            var (g, p) = Fresh();
            var enemy = Summon(p.Opponent, "CS2_182");
            var friend = Summon(p, "CS2_182");
            friend.Damage = 2;
            p.Hero.Damage = 2;
            var card = Add(p, "CS1_112");
            Core2026Proof.Check(card.Cost == 3, "CS1_112 costs 3");
            PlayEntity(g, p, card);
            Core2026Proof.Check(enemy.Damage == 2 && p.Opponent.Hero.Damage == 0 && friend.Damage == 0 && p.Hero.Damage == 0,
                "CS1_112 damages enemy minions only and heals friends");
        }
        // CS1_130 Holy Smite: 3 damage, minion target only.
        {
            var (g, p) = Fresh();
            var enemy = Summon(p.Opponent, "CS2_182");
            var smite = Add(p, "CS1_130");
            Core2026Proof.Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == smite.Id && t.Target?.Id == p.Opponent.Hero.Id),
                "CS1_130 cannot target enemy hero");
            PlayEntity(g, p, smite, enemy);
            Core2026Proof.Check(enemy.Damage == 3, "CS1_130 deals 3 damage to minion");
        }
        // CS2_009 Mark of the Wild: +2/+3 and Taunt.
        {
            var (g, p) = Fresh(CardClass.DRUID);
            var target = Summon(p, "CS2_182");
            Play(g, p, "CS2_009", target);
            Core2026Proof.Check(target.AttackDamage == 6 && target.Health == 8 && target.HasTaunt, "CS2_009 grants +2/+3 and Taunt");
        }
        // CS2_042 Fire Elemental: 4 damage Battlecry.
        {
            var (g, p) = Fresh(CardClass.SHAMAN);
            var enemy = Summon(p.Opponent, "CS2_182");
            Play(g, p, "CS2_042", enemy);
            Core2026Proof.Check(enemy.Damage == 4, "CS2_042 deals 4 damage");
        }
        // EX1_110 Cairne Bloodhoof: 5/5 Taunt -> summons 5/5 EX1_110t.
        {
            var (g, p) = Fresh();
            var cairne = (Minion)Play(g, p, "EX1_110");
            Core2026Proof.Check(cairne.AttackDamage == 5 && cairne.Health == 5 && cairne.HasTaunt, "EX1_110 is 5/5 Taunt");
            Kill(g, cairne);
            var baine = p.BoardZone.Single();
            Core2026Proof.Check(baine.Card.Id == "EX1_110t" && baine.AttackDamage == 5 && baine.Health == 5, "EX1_110 summons 5/5 Baine");
        }
        // EX1_134 SI:7 Agent: Combo 3 damage.
        {
            var (g, p) = Fresh(CardClass.ROGUE);
            var enemy = Summon(p.Opponent, "CS2_182");
            Play(g, p, "GAME_005");
            Play(g, p, "EX1_134", enemy);
            Core2026Proof.Check(enemy.Damage == 3, "EX1_134 Combo deals 3 damage");
        }
        // EX1_250 Earth Elemental: 7/9 Taunt, Overload (2).
        {
            var (g, p) = Fresh(CardClass.SHAMAN);
            var ee = (Minion)Play(g, p, "EX1_250");
            Core2026Proof.Check(ee.AttackDamage == 7 && ee.Health == 9 && ee.HasTaunt && p.OverloadOwed == 2,
                "EX1_250 is 7/9 Taunt with Overload 2");
        }
        // EX1_259 Lightning Storm: 3 damage to enemy minions, Overload (1).
        {
            var (g, p) = Fresh(CardClass.SHAMAN);
            var e1 = Summon(p.Opponent, "CS2_182");
            var e2 = Summon(p.Opponent, "CS2_182");
            Play(g, p, "EX1_259");
            Core2026Proof.Check(e1.Damage == 3 && e2.Damage == 3 && p.Opponent.Hero.Damage == 0 && p.OverloadOwed == 1,
                "EX1_259 deals 3 to enemy minions with Overload 1");
        }
        // EX1_312 Twisting Nether: destroys minions and locations.
        {
            var (g, p) = Fresh(CardClass.WARLOCK);
            Summon(p.Opponent, "CS2_182");
            LocationProofs.Location(p.Opponent, "JAIL_877");
            Play(g, p, "EX1_312");
            Core2026Proof.Check(p.Opponent.BoardZone.Count == 0, "EX1_312 destroys minions and locations");
        }
        // CFM_604 Greater Healing Potion: heals 12 and draws a card.
        {
            var (g, p) = Fresh();
            p.Hero.Damage = 15;
            int handBefore = p.HandZone.Count;
            Play(g, p, "CFM_604", p.Hero);
            Core2026Proof.Check(p.Hero.Damage == 3 && p.HandZone.Count == handBefore + 1, "CFM_604 heals 12 and draws 1");
        }
        // DRG_403 Blowtorch Saboteur: 3/3, opponent Hero Power costs +2.
        {
            var (g, p) = Fresh();
            var sab = (Minion)Play(g, p, "DRG_403");
            int baseCost = p.Opponent.Hero.HeroPower.Cost;
            Core2026Proof.Check(sab.AttackDamage == 3 && sab.Health == 3 && baseCost == 4,
                "DRG_403 is 3/3 and raises opponent Hero Power cost by 2");
        }
        // GIL_836 Blazing Invocation: Discovers a Battlecry minion costing (1) less.
        {
            var (g, p) = Fresh(CardClass.SHAMAN);
            Play(g, p, "GIL_836");
            Core2026Proof.Check(p.Choice != null && p.Choice.Choices.Count == 3, "GIL_836 opens Discover choice");
            var chosenId = p.Choice.Choices[0];
            var baseCardCost = g.IdEntityDic[chosenId].Card.Cost;
            CoreCostProof.Answer(g, chosenId);
            var inHand = p.HandZone.Single(c => c.Id == chosenId);
            Core2026Proof.Check(inHand.Cost == Math.Max(0, baseCardCost - 1), "GIL_836 discounts discovered minion by 1");
        }
        // ICC_055 Drain Soul: 3 damage Lifesteal.
        {
            var (g, p) = Fresh(CardClass.WARLOCK);
            p.Hero.Damage = 5;
            var enemy = Summon(p.Opponent, "CS2_182");
            Play(g, p, "ICC_055", enemy);
            Core2026Proof.Check(enemy.Damage == 3 && p.Hero.Damage == 2, "ICC_055 deals 3 Lifesteal");
        }
        // UNG_084 Fire Plume Phoenix: 3/4, deals 3 damage.
        {
            var (g, p) = Fresh();
            var enemy = Summon(p.Opponent, "CS2_182");
            var phx = (Minion)Play(g, p, "UNG_084", enemy);
            Core2026Proof.Check(phx.AttackDamage == 3 && phx.Health == 4 && enemy.Damage == 3, "UNG_084 is 3/4 and deals 3 damage");
        }
        Console.WriteLine("PASS layer2-legacy-parity: 14/14 synced legacy base cards match Core 37.0 behavior");
    }
}
