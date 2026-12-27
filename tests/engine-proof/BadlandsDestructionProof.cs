using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static class BadlandsDestructionProof
{
    [GroupProof("badlands-destruction-cards")]
    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            // Borrowed weapon is the same original, with its wear and attachments, even when host is stolen.
            foreach (bool stealHost in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var weapon = (Weapon)Play(game, p, "CS2_106");
                Play(game, p, "CS2_074");
                weapon.Damage = 1;
                int attack = weapon.AttackDamage, durability = weapon.Durability;
                var skulker = (Minion)Play(game, p, "DEEP_012");
                Core2026Proof.Check(p.Hero.Weapon == null && weapon.Zone == p.SetasideZone
                    && weapon.AttackDamage == attack && weapon.Durability == durability
                    && skulker.AttackDamage == attack + 1 && skulker.BaseHealth == durability + 1,
                    "Skulker borrows the worn and buffed original");
                if (stealHost)
                    new ControlTask(EntityType.TARGET).Process(game, p.Opponent, p.Opponent.Hero, skulker);
                foreach (var resumed in new[] { game.CloneExact(history:history), Game.LoadSnapshot(game.SaveSnapshot()), game })
                {
                    var original = (Weapon)resumed.IdEntityDic[weapon.Id];
                    var host = (Minion)resumed.IdEntityDic[skulker.Id];
                    Kill(resumed, host);
                    Core2026Proof.Check(resumed.Player1.Hero.Weapon == original
                        && original.Controller == resumed.Player1 && original.AttackDamage == attack
                        && original.Durability == durability && resumed.Player2.Hero.Weapon == null,
                        "Skulker death returns original weapon to its owner after snapshot/control transfer");
                }
            }

            // The preselected bottom cards may move to hand while Furnace Fuel resolves. They must not then be discarded.
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                foreach (var held in p.HandZone.ToArray()) { p.HandZone.Remove(held); p.SetasideZone.Add(held); }
                foreach (var old in p.DeckZone.ToArray()) { p.DeckZone.Remove(old); p.SetasideZone.Add(old); }
                var fuel = Entity.FromCard(p, Cards.FromId("WW_441"), zone: p.DeckZone);
                var second = Entity.FromCard(p, Cards.FromId("CS2_231"), zone: p.DeckZone);
                var third = Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
                Summon(p, "WW_042");
                End(game);
                Core2026Proof.Check(fuel.Zone == p.GraveyardZone && second.Zone == p.HandZone && third.Zone == p.HandZone
                    && p.DiscardedEntities.Count == 0, "destruction batch retains cards drawn out of the deck by prior Furnace Fuel");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var fuel = Add(p, "WW_441");
                int before = p.HandZone.Count;
                Generic.DiscardBlock(p, fuel);
                Core2026Proof.Check(p.HandZone.Count == before + 1 && fuel.Zone == p.GraveyardZone,
                    "discarded Furnace Fuel draws twice");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                Summon(p, "WW_091");
                p.Hero.Damage = 10;
                var barrel = (Spell)Add(p, "WW_044t");
                game.AuraUpdate();
                Core2026Proof.Check(barrel.Cost == 1 && barrel.HasLifeSteal, "Pop'gar discounts Fel spells and grants Lifesteal");
                Generic.CastSpell(p, game, barrel, null, 0);
                Core2026Proof.Check(p.Hero.Damage == 6 && p.Opponent.Hero.Damage == 4,
                    "automatic Fel cast receives Pop'gar Lifesteal");
                var destroyed = (Spell)Entity.FromCard(p, Cards.FromId("WW_044t"), zone:p.DeckZone);
                destroyed.Destroy();
                Core2026Proof.Check(p.Hero.Damage == 2 && p.Opponent.Hero.Damage == 8
                    && destroyed.Zone == p.GraveyardZone, "destroyed Fel spell uses shared Lifesteal boundary");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var assistant = (Minion)Play(game, p, "WW_041");
                Core2026Proof.Check(p.DeckZone.First().Card.Id == "WW_044t", "Disposal Assistant Battlecry inserts at bottom");
                Kill(game, assistant);
                Core2026Proof.Check(p.DeckZone.Take(2).All(x => x.Card.Id == "WW_044t"), "Disposal Assistant Deathrattle inserts another");
                var wheels = Summon(p, "WW_043");
                wheels.TakeDamage(p.Opponent.Hero, 1);
                game.ProcessTasks();
                Core2026Proof.Check(p.HandZone.Any(x => x.Card.Id == "WW_044t")
                    && p.DeckZone.Take(3).All(x => x.Card.Id == "WW_044t"), "Sludge on Wheels creates hand and bottom barrels");
                Kill(game, Summon(p, "WW_044"));
                Core2026Proof.Check(p.HandZone.Count(x => x.Card.Id == "WW_044t") == 2, "Tram Mechanic adds barrel");
            }

            // Steamcleaner must route deck removal through BadlandsDestructionRules so Barrels of Sludge trigger.
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var barrel = Entity.FromCard(p, Cards.FromId("WW_044t"));
                Generic.ShuffleIntoDeck(p, p.Hero, barrel, revealGenerated: true);
                var enemy = Summon(p.Opponent, "CS2_182");
                Play(game, p, "CORE_REV_946");
                Core2026Proof.Check(barrel.Zone == p.GraveyardZone && enemy.Damage == 4,
                    "Steamcleaner destroys non-starting Barrel of Sludge and triggers its 4 damage");
            }
        }
        Console.WriteLine("PASS Badlands destruction wave: original weapon escrow and ownership, zone-safe destruction, discard and automatic Fel Lifesteal");
    }
}
