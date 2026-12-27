using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsReviewProof
{
    [GroupProof("badlands-review-cards")]
    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            // Stargazing waits for the first Discover and then opens a distinct second choice.
            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history);
                var p = game.Player1;
                foreach (var held in p.HandZone.ToArray()) { p.HandZone.Remove(held); p.SetasideZone.Add(held); }
                foreach (var old in p.DeckZone.ToArray()) { p.DeckZone.Remove(old); p.SetasideZone.Add(old); }
                var orb = Entity.FromCard(p, Cards.FromId("CORE_BAR_541"), zone: p.DeckZone);
                Entity.FromCard(p, Cards.FromId("WW_425"), zone: p.DeckZone);
                Play(game, p, "WW_425");
                Core2026Proof.Check(orb.Zone == p.HandZone, "Stargazing draws a different Arcane spell");
                if (!fresh)
                {
                    // Add draw fodder for both players' turns, without changing the already marked entity.
                    Entity.FromCard(p, Cards.FromId("CS2_231"), zone: p.DeckZone);
                    End(game); End(game);
                }
                foreach (var resumed in new[] { Game.LoadSnapshot(game.SaveSnapshot()), game })
                {
                    var owner = resumed.Player1;
                    var spell = owner.HandZone.Single(x => x.Id == orb.Id);
                    PlayEntity(resumed, owner, spell, owner.Opponent.Hero);
                    Core2026Proof.Check(owner.Choice != null && owner.Opponent.Hero.Damage == 2,
                        "first Runed Orb opens a Discover before repeat");
                    PlayerDecisionProof.Answer(resumed, owner.Choice.Choices[0]);
                    Core2026Proof.Check((owner.Choice != null) == fresh, "only fresh Stargazing opens second Discover");
                    if (fresh) PlayerDecisionProof.Answer(resumed, owner.Choice.Choices[0]);
                    Core2026Proof.Check(owner.Choice == null && owner.Opponent.Hero.Damage == (fresh ? 4 : 2),
                        "repeat settles both independent discoveries");
                }
            }

            foreach (bool full in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history);
                var p = game.Player1;
                var enemy = Summon(p.Opponent, "CS2_182");
                enemy.Damage = 2;
                while (p.HandZone.Count < (full ? 9 : 4)) Add(p, "CS2_231");
                var steal = Add(p, "DEEP_021");
                // Fill during card play so the destination is genuinely full after the spell leaves the hand.
                void Fill(IEntity played) { if (full && played.Id == steal.Id) Add(p, "CS2_231"); }
                if (full) game.TriggerManager.PlayCardTrigger += Fill;
                PlayEntity(game, p, steal, enemy);
                if (full) game.TriggerManager.PlayCardTrigger -= Fill;
                Core2026Proof.Check(full ? enemy.Zone == p.Opponent.BoardZone && enemy.Controller == p.Opponent
                    : enemy.Zone == p.HandZone && enemy.Controller == p && enemy.Damage == 0,
                    "Shadow Word Steal preserves identity, resets and transfers only if destination has capacity");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                while (!p.DeckZone.IsFull) Entity.FromCard(p, Cards.FromId("CS2_231"), zone: p.DeckZone);
                var before = p.HandZone.Select(x => x.Id).ToArray();
                Play(game, p, "WW_398");
                Core2026Proof.Check(before.SequenceEqual(p.HandZone.Select(x => x.Id))
                    && p.DeckZone.Count == DeckZone.DeckMaximumCapcity,
                    "Gaslight Gatekeeper never removes cards if deck cannot accept them");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var held = (Minion)Add(p, "CS2_033");
                var stored = (Minion)Entity.FromCard(p, Cards.FromId("CS2_033"), zone: p.DeckZone);
                var nonElemental = (Minion)Add(p, "CS2_182");
                int attack = held.AttackDamage, health = held.BaseHealth;
                Kill(game, Summon(p, "DEEP_036"));
                Core2026Proof.Check(held.AttackDamage == attack * 2 && held.BaseHealth == health * 2
                    && stored.AttackDamage == attack * 2 && stored.BaseHealth == health * 2
                    && nonElemental.AttackDamage == 4 && nonElemental.BaseHealth == 5,
                    "Therazane doubles held and deck Elementals only");
            }

            foreach (bool fresh in new[] { false, true })
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                var spell = Add(p, "WW_365");
                var enemy = Summon(p.Opponent, "CS2_182");
                if (!fresh) { End(game); End(game); }
                PlayEntity(game, p, spell, enemy);
                Core2026Proof.Check(fresh ? enemy.Zone == p.Opponent.GraveyardZone
                    : enemy.Zone == p.Opponent.BoardZone && enemy.AttackDamage == 1 && enemy.Health == 1,
                    "Lay Down the Law sets stats, then fresh Quickdraw deals damage");
            }

            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                Summon(p, "DEEP_008"); Summon(p, "WW_391");
                int before = p.HandZone.Count;
                End(game);
                Core2026Proof.Check(p.Hero.Armor == 2 && p.HandZone.Count == before + 2, "Needlerock and Gold Panner end-turn rewards");
            }
            {
                var game = HeroDivineShieldProof.NewGame(history); var p = game.Player1;
                int before = p.HandZone.Count;
                var geode = (Minion)Play(game, p, "DEEP_030");
                Core2026Proof.Check(p.Hero.Damage == 2 && p.HandZone.Count == before + 1, "Geode Battlecry");
                Kill(game, geode);
                Core2026Proof.Check(p.Hero.Damage == 4 && p.HandZone.Count == before + 2, "Geode Deathrattle");
            }
        }
        Console.WriteLine("PASS Badlands review wave: native repeat decisions, cross-owner bounce, capacity, stat and Quickdraw effects");
    }
}
