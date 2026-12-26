using System;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.SharedAdventure;
using SabberStoneCore.CardSets.Client.Adventures.TombsOfTerror;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineController = SabberStoneCore.Model.Entities.Controller;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static partial class Program
{
    private static void PlagueLordTransitionWire(string lord, int seat)
    {
        var deck = Enumerable.Repeat("CS2_182", 20).ToArray();
        bool tekahn = lord == TombsFinale.BossId;
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, "mage", "mage", 8427)
        {
            Encounter = new EncounterSpec
            {
                NpcHero = lord, NpcHeroPower = TombsCampaign.PhasePower(lord, 0, false), NpcDeck = deck,
                NpcStartingHealth = 300, NpcStartingWeapon = "CS2_106",
                SkipMulligan = true, FirstPlayer = 1, ForceFirstPlayer = true, PreserveBossVoice = true,
                PreOpeningSetup = game =>
                {
                    AdventureHeroPowers.Activate(game.Player2);
                    TombsBossPhases.Install(game.Player2, new[] { 200, 100 }.Select((health, i) => new TombsBossPhase
                    {
                        HealthAtOrBelow = health, HeroCardId = TombsCampaign.PhaseHero(lord, i + 1),
                        HeroPowerCardId = TombsCampaign.PhasePower(lord, i + 1, false), Deck = deck,
                    }).ToArray());
                },
            },
        };
        match.Start();
        var game = match.Game;
        if (seat == 2) Check(game.Process(EndTurnTask.Any(game.Player1)), "start the boss's turn");
        var boss = game.Player2;
        var actor = game.CurrentPlayer;
        actor.BaseMana = 10;
        for (int phase = 1; phase <= 2; phase++)
        {
            var oldHero = boss.Hero;
            var oldPower = oldHero.HeroPower;
            int threshold = phase == 1 ? 200 : 100;
            oldHero.Damage = oldHero.BaseHealth - threshold - 1;
            bool madeOfMurlocs = phase == 1 && lord == "ULDA_BOSS_39h";
            oldHero.Armor = madeOfMurlocs ? 7 : 0;
            int weaponId = oldHero.Weapon.Id;
            if (madeOfMurlocs) LeaveBoardSummon(match, boss, "CS2_168");
            actor.UsedMana = 0;
            bool frostbolt = phase == 1 && lord == "ULDA_BOSS_37h";
            var spell = Generic.DrawCard(actor, Cards.FromId(frostbolt ? "CS2_024" : "CS2_062"));
            FlushFieldHistory(match);
            int cursor = capture.Packets.Count;
            Check(game.Process(PlayCardTask.Any(actor, spell, frostbolt ? oldHero : null)), "the spell crosses a Plague Lord's threshold");
            FlushFieldHistory(match);

            var rows = History(capture, cursor);
            var hero = boss.Hero;
            string label = lord + " phase " + (phase + 1) + " seat " + seat;
            int start = rows.FindIndex(row => row.HasPowerStart && row.PowerStart.Type == HistoryBlock.Type.TRIGGER
                && row.PowerStart.Source == (madeOfMurlocs ? oldPower.Id : oldHero.Id));
            int end = start < 0 ? -1 : rows.FindIndex(start + 1, row => row.HasPowerStart || row.HasPowerEnd);
            int retiredPower = rows.FindIndex(row => IsZone(row, oldPower.Id, EngineZone.SETASIDE));
            int newPower = rows.FindIndex(row => row.HasFullEntity && row.FullEntity.Entity == hero.HeroPower.Id);
            Check(start >= 0 && start < newPower && newPower < end && start < retiredPower && retiredPower < end
                && SnapshotTag(rows[newPower], GameTag.ZONE) == (int)EngineZone.PLAY,
                label + " retires and creates primary power inside the phase trigger");
            Check(hero.Card.Id == TombsCampaign.PhaseHero(lord, phase)
                && hero.HeroPower.Card.Id == TombsCampaign.PhasePower(lord, phase, false), label + " phase definitions");
            if (tekahn)
            {
                Check(hero == oldHero && !rows.Any(row => row.HasTagChange && row.TagChange.Tag == (int)GameTag.HERO_ENTITY),
                    label + " keeps Tekahn's existing portrait");
            }
            else
            {
                CheckReplacementHeroFull(rows, hero.Id, oldHero.Id, boss.PlayerId, label);
                int full = rows.FindIndex(row => row.HasFullEntity && row.FullEntity.Entity == hero.Id);
                int link = rows.FindIndex(row => row.HasTagChange && row.TagChange.Entity == boss.Id
                    && row.TagChange.Tag == (int)GameTag.HERO_ENTITY && row.TagChange.Value == hero.Id);
                Check(start < retiredPower && retiredPower < full && full < link && link < newPower
                    && rows[full].FullEntity.Name == hero.Card.Id,
                    label + " creates the new portrait before linking the new hero and power");
                Check(SnapshotTag(rows[full], GameTag.HEALTH) == threshold && SnapshotTag(rows[full], GameTag.DAMAGE) == 2
                    && SnapshotTag(rows[full], GameTag.WEAPON) == weaponId && SnapshotTag(rows[full], GameTag.ARMOR) == (madeOfMurlocs ? 7 : 0),
                    label + " creates the hero with maximum Health, damage, armor and the existing weapon");
                Check(SnapshotTag(rows[full], (GameTag)3438) == 0
                    && rows[full].FullEntity.Tags.All(tag => tag.Name != (int)GameTag.SUPPRESS_ALL_SUMMON_VO),
                    label + " enables standard summon FX and voice");
            }
            if (frostbolt)
                Check(hero.IsFrozen && TombsWireTag(rows, hero.Id, GameTag.FROZEN, 1)
                    && !TombsWireTag(rows, oldHero.Id, GameTag.FROZEN, 1), label + " freezes the new portrait on the wire");
            CheckReplacementBlocks(rows, label);
        }
        TombsAdmit("tombs-plague-lord-transition", lord, seat, capture.HistorySnapshots(), game);
    }

    private static bool AdmitPlagueLordPhase(string id)
    {
        if (id is "ULD_172" or "ULD_715" or "ULD_715t" or "ULD_718" or "ULD_707")
        {
            foreach (int seat in new[] { 1, 2 }) PlagueSpellWire(id, seat);
            return true;
        }
        if (!id.StartsWith("ULDA_BOSS_", StringComparison.Ordinal)) return false;
        foreach (string lord in new[] { "ULDA_BOSS_39h", "ULDA_BOSS_38h", "ULDA_BOSS_37h", "ULDA_BOSS_40h" })
            foreach (string hero in new[] { lord, lord + "2", lord + "3" })
            {
                var powers = new[] { TombsCampaign.BossPower(hero, false).Id, TombsCampaign.BossPower(hero, true).Id }.Distinct().ToArray();
                if (id != hero && !powers.Contains(id)) continue;
                foreach (string power in powers.Where(power => id == hero || id == power))
                    foreach (int seat in new[] { 1, 2 }) PlagueLordPowerWire(id, hero, power, seat);
                return true;
            }
        return false;
    }

    private static void PlagueSpellWire(string id, int seat)
    {
        var (match, capture) = AnimationMatch(botTurn: seat == 2);
        var owner = match.Game.CurrentPlayer;
        string spell = id == "ULD_715t" ? "ULD_715" : id;
        foreach (var actor in new[] { owner, owner.Opponent })
        {
            LeaveBoardSummon(match, actor, "EX1_556");
            var wounded = LeaveBoardSummon(match, actor, "CS2_182");
            Generic.DamageCharFunc(owner.Hero, wounded, 1, false);
        }
        var card = Generic.DrawCard(owner, Cards.FromId(spell));
        FlushFieldHistory(match);
        int cursor = capture.Packets.Count;
        Check(match.Game.Process(owner.Options().OfType<PlayCardTask>().First(o => o.Source == card)), "play the Plague Lord's signature spell");
        FlushFieldHistory(match);
        var rows = History(capture, cursor);
        foreach (var actor in new[] { owner, owner.Opponent })
        {
            if (spell == "ULD_172")
                Check(actor.BoardZone.Count == 2 && actor.BoardZone.All(m => m.Card.IsRace(Race.MURLOC) && TombsVisible(capture, m.Id, m.Card.Id)), "changed minions on both seats are public Murlocs");
            if (spell == "ULD_715")
                Check(actor.Hero.Weapon.Card.Id == "ULD_715t" && actor.Hero.Weapon.Poisonous && TombsVisible(capture, actor.Hero.Weapon.Id, "ULD_715t"), "both seats equip a visible Poisonous knife");
            if (spell is "ULD_718" or "ULD_707")
            {
                Check(spell == "ULD_718" ? !actor.BoardZone.Any() : actor.BoardZone.Single().Card.Id == "EX1_556", "the plague resolves on both boards");
                var dead = actor.GraveyardZone.Single(m => m.Card.Id == "CS2_182");
                Check(TombsWireTag(rows, dead.Id, GameTag.ZONE, (int)SabberStoneCore.Enums.Zone.GRAVEYARD), "the damaged minion's departure reaches the wire");
            }
        }
        TombsAdmit("tombs-plague-spell", id, seat, capture.HistorySnapshots(), match.Game);
    }

    private static void PlagueLordPowerWire(string id, string hero, string power, int seat)
    {
        var (match, capture) = AnimationMatch(botTurn: seat == 2);
        var game = match.Game;
        var boss = game.CurrentPlayer;
        var enemy = boss.Opponent;
        boss.AddHeroAndPower(Cards.FromId(hero), Cards.FromId(power));
        boss.Hero.BaseHealth = 100;
        AdventureHeroPowers.Activate(boss);
        game.AuraUpdate();
        FlushFieldHistory(match);
        Check(TombsVisible(capture, boss.Hero.Id, hero) && TombsVisible(capture, boss.Hero.HeroPower.Id, power), "phase hero and its power are public actors");
        Minion Summon(EngineController actor, string card) => LeaveBoardSummon(match, actor, card);
        void Damage(Minion target, int amount)
        {
            Generic.DamageCharFunc(enemy.Hero, target, amount, false);
            game.DeathProcessingAndAuraUpdate();
            FlushFieldHistory(match);
        }
        void Use(Minion target = null)
        {
            var option = boss.Options().OfType<HeroPowerTask>().Single(o => o.Target == target);
            Check(game.Process(option), "use " + power);
            FlushFieldHistory(match);
        }
        int cursor = capture.Packets.Count;
        const string yeti = "CS2_182", wisp = "CS2_231", fish = "CS2_168";
        switch (power)
        {
            case "ULDA_BOSS_39p1":
                int health = boss.Hero.Health;
                Damage(Summon(enemy, fish), 10);
                Check(boss.Hero.IsImmune && boss.Hero.Health == health - 3 && TombsWireTag(History(capture, cursor), boss.Hero.Id, GameTag.DAMAGE, 3), "a dead Murloc removes three health from the immune boss");
                break;
            case "ULDA_BOSS_39p2": case "ULDA_BOSS_39px2":
                Summon(boss, fish);
                Use();
                var golem = boss.BoardZone.Single(m => m.Card.Id == "ULDA_BOSS_39m");
                Check(golem.HasTaunt && golem.Health == 4 && TombsVisible(capture, golem.Id, golem.Card.Id), "the sacrificial Murloc is replaced by a visible Scaly Golem");
                break;
            case "ULDA_BOSS_39p3": case "ULDA_BOSS_39px3":
                for (int i = 0; i < 6; i++) Damage(Summon(boss, fish), 10);
                var shuffled = Summon(enemy, yeti);
                Use();
                Check(boss.DeckZone.Any(c => c.Id == shuffled.Id) && TombsWireTag(History(capture, cursor), shuffled.Id, GameTag.ZONE, (int)SabberStoneCore.Enums.Zone.DECK), "the affordable Mur-nado shuffles the enemy minion into the boss deck");
                break;
            case "ULDA_BOSS_38p2":
                var ally = Summon(boss, wisp);
                var foe = Summon(enemy, yeti);
                Use();
                Check(boss.BoardZone.Single() == foe && enemy.BoardZone.Single() == ally && TombsWireTag(History(capture, cursor), ally.Id, GameTag.ATK, 2), "the rotated minions switch sides and get buffed");
                break;
            case "ULDA_BOSS_38p1":
                var neighbour = Summon(enemy, yeti);
                var weakest = Summon(enemy, wisp);
                Use();
                Check(!enemy.BoardZone.Contains(weakest) && neighbour.Damage == 1 && TombsWireTag(History(capture, cursor), neighbour.Id, GameTag.DAMAGE, 1), "the lowest-health minion damages its neighbour");
                break;
            case "ULDA_BOSS_38p3":
                var weakened = Summon(enemy, yeti);
                Damage(Summon(boss, wisp), 10);
                Check(weakened.Health == 1 && (TombsWireTag(History(capture, cursor), weakened.Id, GameTag.HEALTH, 1) ||
                    TombsWireTag(History(capture, cursor), weakened.Id, GameTag.DAMAGE, 4)), "a friendly death reduces the enemy's health to one");
                break;
            case "ULDA_BOSS_38px1":
                var friendlyWeakest = Summon(boss, wisp);
                var enemyNeighbour = Summon(enemy, yeti);
                var enemyWeakest = Summon(enemy, "CS2_172");
                Use();
                Check(boss.BoardZone.Contains(friendlyWeakest) && !enemy.BoardZone.Contains(enemyWeakest) && TombsWireTag(History(capture, cursor), enemyNeighbour.Id, GameTag.DAMAGE, 3), "heroic panic picks the weakest enemy despite a weaker friendly minion");
                break;
            case "ULDA_BOSS_38px3":
                var doomed = Summon(enemy, yeti);
                Damage(Summon(boss, wisp), 10);
                Check(doomed.Zone == enemy.GraveyardZone && TombsWireTag(History(capture, cursor), doomed.Id, GameTag.ZONE, (int)SabberStoneCore.Enums.Zone.GRAVEYARD), "a friendly death destroys an enemy minion in heroic madness");
                break;
            case "ULDA_BOSS_37p1":
                Use(Summon(boss, "EX1_556"));
                var token = boss.BoardZone.Single(m => m.Card.Id == "skele21");
                Check(TombsVisible(capture, token.Id, token.Card.Id), "triggering the Harvest Golem's Deathrattle summons the Damaged Golem");
                break;
            case "ULDA_BOSS_37p2":
                foreach (var actor in new[] { boss, enemy })
                {
                    Damage(Summon(actor, yeti), 10);
                    var reborn = actor.BoardZone.Single();
                    Check(reborn.Card.Id == yeti && reborn.Health == 1 && TombsVisible(capture, reborn.Id, yeti), "first death of each side returns in public at one health");
                }
                break;
            case "ULDA_BOSS_37p3": case "ULDA_BOSS_37px3":
                Summon(enemy, wisp);
                Summon(boss, yeti);
                Use();
                var demise = boss.HandZone.Single(c => c.Card.Id == "ULDA_BOSS_37t");
                Check(!enemy.BoardZone.Any() && TombsWireTag(History(capture, cursor), demise.Id, GameTag.ZONE, (int)SabberStoneCore.Enums.Zone.HAND), "a lethal Death's Gaze adds Untimely Demise to hand");
                var gaze = History(capture, cursor).Where(row => row.HasSubSpellStart &&
                    row.SubSpellStart.SpellPrefabGuid.EndsWith(":1f77cfbb2d94e3f4982cf07e849fa699", StringComparison.Ordinal)).ToArray();
                Check(gaze.Length == (power == "ULDA_BOSS_37px3" ? 1 : 0)
                    && gaze.All(row => row.SubSpellStart.SourceEntityId == boss.Hero.HeroPower.Id),
                    "Heroic Death's Gaze sends one native area effect for both boards");
                break;
            case "ULDA_BOSS_40p1":
                var saved = Summon(boss, yeti);
                Use(); Damage(saved, 10);
                Check(saved.Health == 1 && TombsWireTag(History(capture, cursor), saved.Id, GameTag.DAMAGE, 4), "Commanding Scream stops lethal damage at one health");
                break;
            case "ULDA_BOSS_40p2": case "ULDA_BOSS_40px2":
                var damaged = Summon(enemy, yeti);
                Damage(damaged, 1); Use(damaged);
                Check(damaged.Zone == enemy.GraveyardZone && TombsWireTag(History(capture, cursor), damaged.Id, GameTag.ZONE, (int)SabberStoneCore.Enums.Zone.GRAVEYARD), "Wrath Smash destroys the damaged minion");
                break;
            case "ULDA_BOSS_40p3":
                var swapped = Summon(enemy, yeti);
                Use(swapped);
                Check(swapped.Health == 4 && TombsWireTag(History(capture, cursor), swapped.Id, GameTag.ATK, 5), "Hand of Defiance swaps attack and health");
                break;
            default: throw new InvalidOperationException("No normal-mode phase fixture for " + power);
        }
        TombsAdmit("tombs-plague-lord-phase", id, seat, capture.HistorySnapshots(), game);
    }
}
