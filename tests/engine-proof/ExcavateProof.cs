using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class ExcavateProof
{
    private static Game Make(CardClass cls, bool history = true)
    {
        var game = new Game(new GameConfig { RandomSeed = 17, StartPlayer = 1, Shuffle = false,
            SkipMulligan = true, History = history, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = cls, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) { p.HandZone.Remove(card); p.SetasideZone.Add(card); }
            p.BaseMana = 10;
            p.UsedMana = 0;
        }
        return game;
    }

    [GroupProof("excavate")]
    internal static void Run()
    {
        var classes = new[] { CardClass.DEATHKNIGHT, CardClass.DEMONHUNTER, CardClass.DRUID, CardClass.HUNTER,
            CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN,
            CardClass.WARLOCK, CardClass.WARRIOR };
        var legendaries = new Dictionary<CardClass, string> {
            [CardClass.DEATHKNIGHT] = "WW_001t26", [CardClass.MAGE] = "WW_001t24", [CardClass.PALADIN] = "DEEP_999t4",
            [CardClass.ROGUE] = "WW_001t23", [CardClass.SHAMAN] = "DEEP_999t5", [CardClass.WARLOCK] = "WW_001t25",
            [CardClass.WARRIOR] = "WW_001t27"
        };
        foreach (var cls in classes)
        {
            Core2026Proof.Check(ExcavateRules.TierCount(cls) == (legendaries.ContainsKey(cls) ? 4 : 3), cls + " mine depth");
            for (int tier = 0; tier < ExcavateRules.TierCount(cls); tier++)
            {
                var pool = ExcavateRules.Treasures(cls, tier);
                Core2026Proof.Check(pool.Count == (tier == 3 ? 1 : 6), cls + " pool size");
                if (tier == 3) Core2026Proof.Check(pool[0] == legendaries[cls], cls + " class legendary");
                foreach (var id in pool)
                {
                    var card = Cards.FromId(id);
                    Core2026Proof.Check(card.Cost == tier + 1 && !card.Collectible && card[(GameTag)2823] == 1, id + " treasure metadata");
                    Core2026Proof.Check(card.Implemented, id + " native playable definition");
                }
            }
            var game = Make(cls);
            var p = game.Player1;
            // Grant every class token, including Hawk; its battlecry requires the separate native TITANS wave.
            int digs = 2 * ExcavateRules.TierCount(cls) + 1;
            for (int i = 0; i < digs; i++)
            {
                int tier = ExcavateRules.NextTier(p);
                var reward = ExcavateRules.Dig(p, p.Hero);
                Core2026Proof.Check(reward != null && reward.Zone == p.HandZone && ExcavateRules.Treasures(cls, tier).Contains(reward.Card.Id),
                    cls + " receives only the next tier");
                Core2026Proof.Check(ExcavateRules.Count(p) == i + 1 && ExcavateRules.Count(game.Player2) == 0, "per-side cumulative count");
                Core2026Proof.Check(ExcavateRules.NextTier(p) == (tier + 1) % ExcavateRules.TierCount(cls), "cycle wraps");
                p.HandZone.Remove(reward); p.SetasideZone.Add(reward);
            }
            Core2026Proof.Check(ExcavateRules.Twice(p), "twice predicate");
        }
        FullHandAndSnapshot();
        NativeTreasures();
        ClassTreasures();
        Collectibles();
        Console.WriteLine("PASS Excavate tables, mine progression, full hand, private wire tags, clone/snapshot, basic rewards");
    }

    private static void FullHandAndSnapshot()
    {
        var game = Make(CardClass.WARRIOR);
        var p = game.Player1;
        for (int i = 0; i < 10; i++) Add(p, "CS2_182");
        var burned = ExcavateRules.Dig(p, p.Hero);
        Core2026Proof.Check(burned == null && p.HandZone.IsFull && ExcavateRules.Count(p) == 1 && ExcavateRules.NextTier(p) == 1,
            "full hand burns reward but advances mine");
        Core2026Proof.Check(!game.PowerHistory.Full.OfType<PowerHistoryTagChange>().Any(x => ExcavateRules.IsInternalTag(x.Tag)),
            "private mine state never emits direct wire tags");
        Core2026Proof.Check(!PowerHistoryBuilder.SnapshotTags(p.NativeTags).Keys.Any(ExcavateRules.IsInternalTag),
            "wire snapshot filters private mine state");
        var clone = game.CloneExact(history: true);
        var loaded = Game.LoadSnapshot(game.SaveSnapshot());
        foreach (var g in new[] { clone, loaded, game })
        {
            var controller = g.Player1;
            var discard = controller.HandZone[0];
            controller.HandZone.Remove(discard); controller.SetasideZone.Add(discard);
            Core2026Proof.Check(ExcavateRules.Count(controller) == 1 && ExcavateRules.NextTier(controller) == 1,
                "snapshot and clone retain depth");
            var reward = ExcavateRules.Dig(controller, controller.Hero);
            Core2026Proof.Check(reward != null && reward.Card.Cost == 2, "next rare reward after restore");
        }
        Core2026Proof.Check(Canonical.State(game) == Canonical.State(clone) && Canonical.State(game) == Canonical.State(loaded),
            "clone/save preserve mine state and random continuation");
    }

    private static void ClassTreasures()
    {
        var g = Make(CardClass.WARLOCK);
        var p = g.Player1;
        p.Hero.Damage = 5;
        p.Opponent.Hero.Armor = 10;
        Play(g, p, "WW_001t25");
        Core2026Proof.Check(p.Hero.Health == 35 && p.Hero.BaseHealth == 40 && p.Hero.Damage == 5,
            "Snake increases maximum and current health without triggering healing");
        Core2026Proof.Check(p.Opponent.Hero.Health == 20 && p.Opponent.Hero.Armor == 10,
            "Snake removes enemy maximum/current health, not armor");

        g = Make(CardClass.PALADIN);
        p = g.Player1;
        var friend = Summon(p, "CS2_182");
        var hand = Add(p, "CS2_182");
        var deck = p.DeckZone[0];
        var dragon = Play(g, p, "DEEP_999t4");
        Core2026Proof.Check(friend.AttackDamage == 7 && friend.BaseHealth == 8
            && ((Minion)hand).AttackDamage == 7 && ((Minion)deck).BaseHealth == 8,
            "Dragon buffs board, hand, deck");
        Core2026Proof.Check(((Minion)dragon).AttackDamage == 5 && ((Minion)dragon).BaseHealth == 5, "Dragon excludes itself");

        g = Make(CardClass.DEATHKNIGHT);
        p = g.Player1;
        var dead = Summon(p, "CS2_182");
        Kill(g, dead);
        Play(g, p, "WW_001t26");
        Core2026Proof.Check(p.BoardZone.AnyInteractable(x => x.Card.Id == "CS2_182" && x.AttackDamage == 6 && x.BaseHealth == 7
            && x[GameTag.REBORN] == 1 && x.HasLifeSteal), "Rat resurrects and grants stats, Reborn and Lifesteal");
    }

    private static void Collectibles()
    {
        var game = Make(CardClass.DEATHKNIGHT);
        var p=game.Player1;
        Play(game,p,"WW_001");
        Core2026Proof.Check(ExcavateRules.Count(p)==1 && p.HandZone.Any(x=>x.Card.Cost==1),"Miner excavates common");
        Play(game,p,"WW_322");
        Core2026Proof.Check(ExcavateRules.Count(p)==2 && p.HandZone.Any(x=>x.Card.Cost==2&&x.Cost==0),"Skeleton Crew makes its rare treasure free");
        var bones=(Minion)Play(game,p,"WW_324");
        Kill(game,bones);
        Play(game,p,"WW_002");
        Core2026Proof.Check(ExcavateRules.Count(p)==3 && p.BoardZone.AnyInteractable(x=>x.Card.Id=="WW_324"),"Pile of Bones returns on next excavation");

        game=Make(CardClass.WARRIOR);p=game.Player1;
        var slagmaw=(Minion)Play(game,p,"WW_375");
        Core2026Proof.Check(slagmaw.IsDormant && DormantRules.TurnsRemaining(slagmaw)==6,"Slagmaw starts dormant");
        for(int i=0;i<3;i++) ExcavateRules.Dig(p,p.Hero);
        Core2026Proof.Check(!slagmaw.IsDormant,"three excavations awaken Slagmaw");

        game=Make(CardClass.ROGUE);p=game.Player1;
        Play(game,p,"WW_003");
        var miner=Add(p,"WW_001");
        var drilly=Add(p,"WW_417");
        game.AuraUpdate();
        Core2026Proof.Check(miner.Cost==1 && drilly.Cost==3,$"Bounty Board discounts a multi-keyword card only once: Miner {miner.Cost}, Drilly {drilly.Cost}");
        PlayEntity(game,p,drilly);
        Core2026Proof.Check(ExcavateRules.Count(p)==2,"fresh Drilly excavates twice");
        Kill(game,(Minion)drilly);
        Core2026Proof.Check(ExcavateRules.Count(p)==3,"Drilly deathrattle excavates a third time");
    }

    private static void NativeTreasures()
    {
        var g = Make(CardClass.ROGUE);
        var p = g.Player1;
        p.Hero.Damage = 4;
        int before = p.HandZone.Count;
        var water = Add(p, "WW_001t2");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p, water, p.Hero)) && p.Hero.Damage == 1 && p.HandZone.Count == before + 1,
            "Water Source heals a chosen hero and draws");
        var injured = Summon(p, "CS2_182");
        injured.Damage = 4;
        int previousHand = p.HandZone.Count;
        var minionWater = Add(p, "WW_001t2");
        Core2026Proof.Check(!minionWater.IsValidPlayTarget(null) && minionWater.IsValidPlayTarget(injured),
            "Water Source requires a character target");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p, minionWater, injured)) && injured.Damage == 1
            && p.Hero.Damage == 1 && p.HandZone.Count == previousHand + 1,
            "Water Source may heal a selected minion and draws");
        var pouch = Add(p, "WW_001t18");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p, pouch)) && p.HandZone.Count(x => x.Card.Id == "GAME_005") == 2,
            "Pouch grants two Coins");
        var treasure = Add(p, "WW_001t3");
        Core2026Proof.Check(g.Process(PlayCardTask.Any(p, treasure)) && p.Choice != null, "Fool's Azerite opens Discover");
        var option = p.Choice.Choices[0];
        var restored = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var next in new[] { g, restored })
        {
            var owner = next.Player1;
            PlayerDecisionProof.Answer(next, option);
            var chosen = (IPlayable)next.IdEntityDic[option];
            Core2026Proof.Check(chosen.Zone == owner.HandZone && chosen.Cost == 0 && chosen.Card.Cost == 2,
                "selected treasure reward is free");
        }
    }
}
