using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static partial class HistoryScenes
{
    private static void Cataclysm()
    {
        foreach (var (date, health) in new[] { ("35.0.0", 1), ("35.2.2", 0) })
            foreach (string spell in new[] { "CATA_479", "CATA_479t2" })
                Scene(date, spell, () =>
                {
                    var g = NewGame();
                    var ogre = Summon(g.Player1, "CS2_200");
                    var source = spell == "CATA_479" ? ShatterRules.GiveCombined(g.Player1, spell, g.Player1.Hero) : Add(g.Player1, spell);
                    PlayEntity(g, g.Player1, source);
                    Check(ogre.Health == ogre.Card.Health + health && ogre.AttackDamage == ogre.Card.ATK + 1
                        && ogre.HasDivineShield, "Flight Maneuvers buff");
                });

        foreach (var (date, damage) in new[] { ("35.0.0", 2), ("36.2.2", 3) })
            Scene(date, "CATA_488", () =>
            {
                var g = NewGame();
                var ogre = Summon(g.Player2, "CS2_200");
                Play(g, g.Player1, "CATA_488");
                End(g);
                Check(ogre.Damage == damage, "Vulcanos end of turn");
            });

        foreach (var (date, replay) in new[] { ("35.0.0", true), ("36.2.2", false) })
            Scene(date, "CATA_560", () =>
            {
                var g = NewGame();
                Play(g, g.Player1, "DS1_185", g.Player2.Hero);
                int before = g.Player2.Hero.Damage;
                Play(g, g.Player1, "CATA_560");
                Check(g.Player2.Hero.Damage == before + (replay ? 2 : 0), "a previously played Arcane Shot targets the enemy");
            });

        foreach (var (date, cost) in new[] { ("35.4.0", 6), ("35.4.2", 5), ("35.6.2", 6) })
            Scene(date, "MEND_502", () =>
            {
                var g = NewGame();
                Play(g, g.Player1, "MEND_502");
                Check(g.Player1.BoardZone.Single().Card.Cost == cost, "Crystallized Leyline summon cost");
            });

        foreach (var (date, health) in new[] { ("35.0.0", 2), ("35.6.2", 1) })
            Scene(date, "CATA_210", () =>
            {
                var g = NewGame();
                var egg = (Minion)Play(g, g.Player1, "CATA_210");
                End(g);
                End(g);
                Kill(g, egg);
                var whelp = g.Player1.BoardZone.Single(m => m.Card.Id == "CATA_210t");
                Check(whelp.Health == health + 1 && whelp.AttackDamage == 3, "whelp after one growth");
            });

        foreach (var (date, refresh) in new[] { ("35.4.0", 7), ("35.4.2", 8) })
            Scene(date, "CATA_EVENT_110t4", () =>
            {
                var g = NewGame();
                g.Player1.BaseMana = 10;
                var card = Add(g.Player1, "CATA_EVENT_110t4");
                g.Player1.UsedMana = 9;
                var power = card.Power.PowerTask;
                power.Process(g, g.Player1, card, null);
                Check(g.Player1.UsedMana == 9 - refresh, $"Bronze Aspect Essence refreshes {refresh} mana at {date}");
            });

        foreach (var (date, dmg) in new[] { ("35.4.0", 3), ("35.4.2", 4) })
            Scene(date, "CATA_EVENT_110t7", () =>
            {
                var g = NewGame();
                var ogre = Summon(g.Player2, "CS2_200");
                var card = Add(g.Player1, "CATA_EVENT_110t7");
                card.Power.PowerTask.Process(g, g.Player1, card, null);
                Check(ogre.Damage == dmg, $"Storm Aspect Essence deals {dmg} damage at {date}");
            });

        foreach (var (date, allowColossal) in new[] { ("35.0.0", true), ("35.0.3", false) })
            Scene(date, "CATA_527t2", () =>
            {
                var g = NewGame(CardClass.DEMONHUNTER);
                var nagas = OfflineCardPools.Candidates(g, g.Player1.HeroClass,
                    OfflinePoolFilter.Random(CardType.MINION, race: Race.NAGA), 122845).ToArray();
                Check(nagas.Length > 0, "admitted Naga pool is non-empty");
                var tag = (GameTag)2247;
                var saved = nagas.Select(c => (Card: c, Had: c.Tags.TryGetValue(tag, out int v), Value: v)).ToArray();
                try
                {
                    foreach (var n in nagas) n.Tags[tag] = 1;
                    var freed = Summon(g.Player1, "CATA_527t2");
                    Play(g, g.Player1, "BAR_891");
                    bool generated = g.Player1.HandZone.Any(e => e[GameTag.DISPLAYED_CREATOR] == freed.Id && e.Cost == 1);
                    Check(generated == allowColossal, $"Nespirah Colossal Naga generation at {date}: expected {allowColossal}, got {generated}");
                }
                finally
                {
                    foreach (var s in saved)
                    {
                        if (s.Had) s.Card.Tags[tag] = s.Value;
                        else s.Card.Tags.Remove(tag);
                    }
                }
            });

        foreach (var (date, canPlay) in new[] { ("35.0.0", false), ("35.0.3", true) })
            Scene(date, "CATA_155 dated Health-cost rule", () =>
            {
                var g = NewGame(CardClass.WARLOCK);
                Summon(g.Player1, "CATA_155");
                g.Player1.Hero.Damage = g.Player1.Hero.Health - 3;
                var card = Add(g.Player1, "CS2_182");
                SabberStoneCore.Actions.CostRules.AddPaymentOverride((Playable)card, SabberStoneCore.Model.Costs.CostPaymentKind.Health, g.Turn);
                bool hasOption = g.Player1.Options().Any(o => o.PlayerTaskType == SabberStoneCore.Tasks.PlayerTasks.PlayerTaskType.PLAY_CARD && o.Source?.Id == card.Id);
                Check(hasOption == canPlay, $"Arisen Onyxia Health-cost playability at {date}: expected {canPlay}, got {hasOption}");
            });
    }
}
