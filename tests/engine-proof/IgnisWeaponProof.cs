using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class IgnisWeaponProof
{
    private static void Check(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    private static readonly string[] Bodies = { "TTN_060t", "TTN_060t1", "TTN_060t2" };
    private static readonly string[] Traits = { "TTN_060t3", "TTN_060t4", "TTN_060t5", "TTN_060t6", "TTN_060t9" };
    private static readonly string[][] Powers = {
        new[] { "TTN_060t7", "TTN_060t8", "TTN_060t10", "TTN_060t12", "TTN_060t13" },
        new[] { "TTN_060t7t", "TTN_060t8t", "TTN_060t10t", "TTN_060t12t", "TTN_060t13t" },
        new[] { "TTN_060t7t1", "TTN_060t8t1", "TTN_060t10t1", "TTN_060t12t1", "TTN_060t13t1" }
    };
    private static readonly GameTag[] TraitTags = { GameTag.POISONOUS, GameTag.LIFESTEAL,
        GameTag.WINDFURY, CombatRules.Cleave, GameTag.IMMUNE_WHILE_ATTACKING };

    internal static void Run()
    {
        for (int tier = 0; tier < 3; tier++)
        for (int trait = 0; trait < 5; trait++)
        for (int special = 0; special < 5; special++)
        {
            var body = Cards.FromId(Bodies[tier]);
            var definition = IgnisWeaponRules.Compose(body, Cards.FromId(Traits[trait]), Cards.FromId(Powers[tier][special]));
            Check(IgnisWeaponRules.IsCrafted(definition) && !IgnisWeaponRules.IsCrafted(body)
                && definition.Cost == body.Cost && definition.ATK == body.ATK
                && definition[GameTag.MODULAR_ENTITY_PART_1] == Cards.FromId(Traits[trait]).AssetId
                && definition[GameTag.MODULAR_ENTITY_PART_2] == Cards.FromId(Powers[tier][special]).AssetId
                && definition[TraitTags[trait]] == 1, "generated 75 distinct component combinations");
            Check((definition.Power.DeathrattleTask != null) == (special == 0)
                && (definition.Power.PowerTask != null) == (special == 3)
                && (definition.Power.Trigger != null) == (special is 1 or 2 or 4), "exact native effect selection");
        }
        bool invalid = false;
        try { IgnisWeaponRules.Compose(Cards.FromId(Bodies[0]), Cards.FromId(Traits[0]), Cards.FromId(Powers[1][0])); }
        catch (ArgumentException) { invalid = true; }
        Check(invalid, "mismatched tier rejected");

        for (int i = 0; i < 5; i++) CheckLifecycle(i);
        Console.WriteLine("PASS Ignis crafted weapon recipes: 75 combinations, tier validation, copy, clone, snapshot, equip and effects");
    }

    private static void CheckLifecycle(int i)
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 12).ToList();
        var g = new Game(new GameConfig { RandomSeed = 19, StartPlayer = 1, SkipMulligan = true,
            Shuffle = false, History = true, Logging = false, Player1Deck = deck, Player2Deck = deck.ToList() });
        g.StartGame();
        var p = g.CurrentPlayer; p.BaseMana = 10;
        var definition = IgnisWeaponRules.Compose(Cards.FromId(Bodies[0]), Cards.FromId(Traits[i]), Cards.FromId(Powers[0][i]));
        var original = Generic.DrawCard(p, definition);
        var copied = (Weapon)Generic.Copy(p, original, original, Zone.HAND);
        Check(copied.Id != original.Id && IsSame(copied,i), "copied crafted hand weapon retains components");
        foreach (var next in new[] { g.CloneExact(history:false), Game.LoadSnapshot(g.SaveSnapshot()) })
        {
            var loaded = (Weapon)next.IdEntityDic[copied.Id];
            Check(IsSame(loaded,i), "crafted definition survives exact clone and snapshot");
            var owner = next.CurrentPlayer;
            int enemyDamage = owner.Opponent.Hero.Damage;
            Check(next.Process(PlayCardTask.Any(owner, loaded, i == 3 ? owner.Opponent.Hero : null)), "craft equip accepted");
            Check(owner.Hero.Weapon == loaded && IsSame(loaded,i), "crafted weapon retained on equip");
            if (i == 3)
            {
                Check(owner.Opponent.Hero.Damage == enemyDamage + 2, "Pain of Jotun battlecry damages chosen target");
                continue;
            }
            if (i == 0)
            {
                var replacement = Generic.DrawCard(owner, Cards.FromId("CS2_106"));
                Check(next.Process(PlayCardTask.Any(owner,replacement)), "replace crafted weapon naturally");
                Check(owner.Opponent.Hero.Damage == enemyDamage + 1, "Chill of Hodir deathrattle");
                continue;
            }
            var target = (ICharacter)owner.Opponent.Hero;
            if (i == 4)
            {
                var minion = (Minion)Entity.FromCard(owner.Opponent, Cards.FromId("CS2_182"));
                Generic.SummonBlock(next,minion,-1,null);
                target = minion;
            }
            int armor = owner.Hero.Armor, hand = owner.HandZone.Count, board = owner.BoardZone.Count,
                ownDamage = owner.Hero.Damage;
            Check(next.Process(HeroAttackTask.Any(owner,target)), "crafted weapon attacks");
            if (i == 1) Check(owner.Hero.Armor == armor + 2, "Light of Tyr armor after attack");
            if (i == 2) Check(owner.BoardZone.Count == board + 1, "Genius of Mimiron summons after attack");
            if (i == 4) Check(owner.HandZone.Count == hand + 1 && owner.Hero.Damage == ownDamage,
                "Wisdom of Freya draws and Spark of Ra-den protects its hero");
        }
    }

    private static bool IsSame(Weapon card, int i) => IgnisWeaponRules.IsCrafted(card.Card)
        && card[GameTag.MODULAR_ENTITY_PART_1] == Cards.FromId(Traits[i]).AssetId
        && card[GameTag.MODULAR_ENTITY_PART_2] == Cards.FromId(Powers[0][i]).AssetId
        && card[TraitTags[i]] == 1 && card.Cost == 1 && card.AttackDamage == 2 && card.Durability == 2;
}
