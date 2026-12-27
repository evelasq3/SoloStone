using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static BlackTempleProof;
using EndTurn = Core2026Proof;

internal static class DarkmoonInteractionProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        Game g = null;
        Controller p = null, enemy = null;
        IPlayable card = null;
        void Probe(string id, Func<bool> assertion, string filler = "CS2_182")
        {
            try
            {
                g = NewGame(CardClass.MAGE, deck: Deck(filler));
                p = g.Player1;
                enemy = g.Player2;
                card = AddToHand(p, id);
                if (!assertion()) failures.Add(id);
            }
            catch (Exception ex) { failures.Add(id + " " + ex.Message); }
        }
        void Cast(ICharacter target = null) => Play(g, card, target);
        void Kill(Minion m)
        {
            m.Destroy();
            g.DeathProcessingAndAuraUpdate();
        }
        void Pick() => PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        bool Swing() => g.Process(HeroAttackTask.Any(p, enemy.Hero));
        Minion Friend(string id = "CS2_182") => Summon(p, id);
        Minion Foe(string id = "CS2_182") => Summon(enemy, id);
        IPlayable Hold(string id = "CS2_182") => AddToHand(p, id);

        // Demon Hunter and Druid
        Probe("DMF_219", () => {
            Cast();
            bool active = p.Hero.AttackDamage == 4 && p.Hero.IsImmune;
            EndTurn.End(g);
            return active && !p.Hero.IsImmune && p.Hero.AttackDamage == 0;
        });
        Probe("DMF_221", () => {
            p.Hero.Damage = 5;
            var a = Foe(); var b = Foe(); var c = Foe(); var d = Foe();
            Cast(b);
            return a.Damage == 1 && b.Damage == 1 && c.Damage == 1 && d.Damage == 0 && p.Hero.Damage == 2;
        });
        Probe("DMF_223", () => {
            Cast(); Kill((Minion)card);
            return p.BoardZone.Count == 2 && p.BoardZone.All(x => x.HasTaunt && x.Health == 1);
        });
        Probe("DMF_225", () => {
            Cast(Foe("CS2_171"));
            bool copy = p.HandZone.Single().Card.Id == "DMF_225";
            EndTurn.End(g);
            return copy && p.HandZone.Count == 0;
        });
        Probe("DMF_226", () => {
            p.Hero.AttackDamage = 5;
            g.DeathProcessingAndAuraUpdate();
            bool full = card.Cost == card.Card.Cost;
            p.Hero.AttackDamage = 6;
            g.DeathProcessingAndAuraUpdate();
            return full && card.Cost == 1;
        });
        Probe("DMF_231", () => {
            Hold(); Cast();
            return p.HandZone.Count == 2 && p.HandZone.All(x => x.Card.Id == "CS2_182");
        });
        Probe("DMF_059", () => { Cast(); return ((Minion)card).HasTaunt && card[GameTag.RUSH] == 1; });
        Probe("DMF_732", () => { Cast(); return p.Hero.Armor == 8 && p.BoardZone.Single().Card.Cost == 8; });
        Probe("DMF_733", () => {
            Cast();
            return p.HandZone.Select(x => x.Card.Id).OrderBy(x => x).SequenceEqual(new[] { "DMF_057", "DMF_058" });
        });
        Probe("DMF_734", () => {
            var host = Friend(); Cast(); Kill((Minion)card); Kill(host);
            return p.BoardZone.Single().Card.Id == "DMF_734";
        });

        // Hunter and Mage
        Probe("DMF_084", () => {
            Kill(Friend("DMF_223")); Kill(Friend()); Cast();
            return p.BoardZone.Count(x => x.Card.Id == "DMF_223") == 1 && !p.BoardZone.Any(x => x.Card.Id == "CS2_182");
        });
        Probe("DMF_085", () => { Cast(); Kill((Minion)card); return enemy.Hero.Damage == 8; });
        Probe("DMF_087", () => {
            var victim = Foe("CS2_171"); Cast();
            return g.Process(MinionAttackTask.Any(p, (Minion)card, victim)) && enemy.Hero.Damage == 4;
        });
        Probe("DMF_088", () => {
            Cast(); if (!Swing()) return false;
            Pick(); return p.SecretZone.Count == 1;
        });
        Probe("DMF_100", () => {
            Cast();
            return p.HandZone.Count == 2 && p.HandZone.OfType<Minion>().All(x => x.AttackDamage == 1 && x.Health == 2);
        });
        Probe("DMF_103", () => { Cast(); return enemy.Hero.Damage == 10; });
        Probe("DMF_104", () => { Cast(); return p.BoardZone.Single().AttackDamage == 8; });
        Probe("DMF_109", () => { Cast(); return p.HandZone.Count == 1; });
        Probe("DMF_194", () => { Cast(); Kill((Minion)card); return p.HandZone.Count == 0; });
        Probe("DMF_195", () => {
            p.Hero.Damage = 15; Cast();
            int cost = g.IdEntityDic[p.Choice.Choices[0]].Card.Cost;
            Pick(); return p.Hero.Damage == 15 - cost && p.HandZone.Count == 1;
        });
        Probe("DMF_235", () => {
            var recruit = Friend("CS2_101t"); var other = Friend();
            Cast(); return recruit.HasDivineShield && recruit.AttackDamage == 2 && !other.HasDivineShield;
        });
        Probe("DMF_238", () => {
            Cast(); var token = p.BoardZone.Single();
            return token.HasTaunt && token.AttackDamage == 6 && token.Health == 6;
        });
        Probe("DMF_241", () => { Cast(); return !((Minion)card).HasDivineShield && !card.HasLifeSteal; });

        // Priest and Rogue
        Probe("DMF_053", () => {
            int before = p.DeckZone.Count;
            Cast(); EndTurn.End(g);
            return p.BoardZone.Any(x => x.Card.Id == "CS2_182" && x.AttackDamage == 5 && x.Health == 5)
                && p.DeckZone.Count == before;
        });
        Probe("DMF_120", () => {
            Cast(); var held = Hold(); Play(g, Hold("GAME_005"));
            return held.Cost == 3;
        });
        Probe("DMF_121", () => {
            Hold(); Hold("GAME_005"); Hold("CS2_029"); Cast();
            return ((Minion)card).AttackDamage == card.Card.ATK + 2;
        });
        Probe("DMF_187", () => {
            var held = Hold("CS2_029"); var minion = Hold();
            Cast(); Pick();
            return held.Cost == 3 && minion.Cost == 4 && p.HandZone.Last().Cost == Math.Max(0, p.HandZone.Last().Card.Cost - 1);
        });
        Probe("DMF_511", () => {
            var combo = Hold("DMF_515"); Cast();
            return combo.Cost == 0;
        });
        Probe("DMF_513", () => {
            var attacker = Foe(); Cast(); EndTurn.End(g);
            return g.Process(MinionAttackTask.Any(enemy, attacker, p.Hero)) && p.BoardZone.Single().HasStealth;
        });
        Probe("DMF_515", () => { Cast(); return p.HandZone.Count == 0; });
        Probe("DMF_516", () => {
            Cast(); if (p.Choice != null) Pick();
            return p.HandZone.Count == 10 && p.DeckZone.Count == 0;
        });

        // Shaman, Warlock and Warrior
        Probe("DMF_700", () => {
            Friend(); Foe("CS2_120"); Cast();
            return p.BoardZone.Single().Card.Cost == 4 && enemy.BoardZone.Single().Card.Cost == 2;
        });
        Probe("DMF_702", () => {
            var target = Foe(); Cast(target);
            return target.Damage == 3 && p.Hero.AttackDamage == 3;
        });
        Probe("DMF_704", () => { Cast(); return p.HandZone.Single() is Weapon; }, "CS2_106");
        Probe("DMF_705", () => {
            var target = Friend(); Cast(); return Swing() && target.AttackDamage == 5 && target.Health == 6;
        });
        Probe("DMF_706", () => {
            Play(g, Hold("CS2_106")); if (!Swing()) return false;
            Cast(); return p.BoardZone.Count == 2;
        });
        Probe("DMF_707", () => {
            Cast(); Kill(Friend("CS2_168"));
            return p.HandZone.Single().Card.Rarity == Rarity.LEGENDARY;
        });
        Probe("DMF_709", () => {
            var totem = Friend("CS2_050"); var held = (Minion)Hold("CS2_050");
            Cast(); EndTurn.End(g);
            return held.AttackDamage == 2 && totem.AttackDamage == 2 && p.DeckZone.OfType<Minion>().All(x => x.AttackDamage == 2);
        }, "CS2_050");
        Probe("DMF_110", () => {
            var demon = Friend("CS2_065"); var other = Foe();
            Cast(); return demon.Damage == 0 && other.Damage == 2;
        });
        Probe("DMF_111", () => {
            var demon = Friend("CS2_065"); Cast(demon);
            bool active = demon.HasLifeSteal && demon.AttackDamage == 4;
            EndTurn.End(g); return active && !demon.HasLifeSteal && demon.AttackDamage == 1;
        });
        Probe("DMF_115", () => { Cast(); return p.BaseMana == 9 && p.UsedMana == 2 && p.RemainingMana == 7 && enemy.BaseMana == 9; });
        Probe("DMF_119", () => {
            var body = Friend(); var kept = Hold(); Hold("GAME_005"); Cast();
            return p.HandZone.Single() == kept && body.AttackDamage == 5 && body.Health == 6;
        });
        Probe("DMF_533", () => {
            Cast(); Kill((Minion)card);
            return p.BoardZone.Count == 2 && p.BoardZone.All(x => x.AttackDamage == 3 && x.Health == 2);
        });
        Probe("DMF_521", () => { Cast(); return p.Hero.Weapon?.AttackDamage == 3 && p.Hero.Weapon.Durability == 2; });
        Probe("DMF_522", () => { var target = Foe("CS2_200"); Cast(); return target.Damage == 5; });
        Probe("DMF_523", () => {
            Cast();
            for (int i = 0; i < 9; i++) Hold();
            Kill((Minion)card);
            return p.HandZone.Count == 10 && p.HandZone.Single(x => x.Card.Id == "DMF_523t")[GameTag.RUSH] == 1;
        });
        Probe("DMF_524", () => {
            var pirate = (Minion)Hold("DMF_521"); var other = (Minion)Hold();
            Cast(); return Swing() && pirate.AttackDamage == 3 && other.AttackDamage == 4;
        });
        Probe("DMF_524", () => {
            var amalgam = (Minion)Hold("DMF_532");
            int attack = amalgam.AttackDamage;
            Cast(); return Swing() && amalgam.AttackDamage == attack + 1;
        });
        Probe("DMF_525", () => { Cast(); return p.HandZone.Single().Card.Id == "DMF_521"; }, "DMF_521");
        Probe("DMF_529", () => {
            Cast(); var rush = (Minion)Hold("YOP_031"); Play(g, rush);
            return g.Process(MinionAttackTask.Any(p, rush, Foe())) && enemy.Hero.Damage == 2;
        });
        Probe("DMF_530", () => {
            var held = (Minion)Hold("CS2_125"); Hold();
            Cast(); return held.AttackDamage == 8 && held.Health == 8;
        });
        Probe("DMF_531", () => { var held = (Minion)Hold(); Cast(); return held.Health == 6 && held.AttackDamage == 5; });

        // Neutral
        Probe("DMF_002", () => { Kill(Friend("CS2_120")); Kill(Friend()); Cast(); return p.BoardZone.Count == 2; });
        Probe("DMF_044", () => { Cast(); return ((Minion)card).HasTaunt; });
        Probe("DMF_062", () => {
            Play(g, Hold("DMF_044")); EndTurn.End(g); EndTurn.End(g);
            Cast(enemy.Hero); return enemy.Hero.Damage == 3;
        });
        Probe("DMF_066", () => { Cast(); return p.Hero.Damage == 4 && enemy.Hero.Damage == 4; });
        Probe("DMF_065", () => {
            for (int i = 0; i < 9; i++) Hold();
            Cast();
            return p.HandZone.Count(x => x.Card.Id == "DMF_065t") == 1
                && enemy.HandZone.Count(x => x.Card.Id == "DMF_065t") == 2;
        });
        Probe("DMF_068", () => {
            Cast(); EndTurn.End(g); EndTurn.End(g);
            return g.Process(MinionAttackTask.Any(p, (Minion)card, enemy.Hero)) && enemy.Hero.Damage == ((Minion)card).AttackDamage;
        });
        Probe("DMF_070", () => {
            Foe(); var middle = Foe(); Foe();
            Cast(); return g.Process(MinionAttackTask.Any(p, (Minion)card, middle)) && enemy.BoardZone.Count == 0;
        });
        Probe("DMF_079", () => { Cast(); return p.SecretZone.Count == 1; }, "EX1_287");
        Probe("DMF_081", () => { Cast(); return enemy.HandZone.Single() is Minion m && m.Card.Cost == 4; });
        Probe("DMF_091", () => {
            var near = Friend(); var far = Friend(); Cast();
            return near.Health == 6 && far.Health == 5;
        });
        Probe("DMF_125", () => {
            var held = Hold(); Hold("GAME_005"); Cast();
            return p.HandZone.Count == 2 && p.HandZone.Contains(held);
        });
        Probe("DMF_189", () => { var body = (Minion)Hold(); Cast(); return body.Health == 7 && body.AttackDamage == 6; });
        Probe("DMF_190", () => { Cast(); return card[GameTag.WINDFURY] == 1; });
        Probe("DMF_191", () => {
            var a = Friend("CS2_125"); var b = Foe("CS2_125");
            Cast(); Kill((Minion)card); return !a.HasTaunt && !b.HasTaunt;
        });

        // Darkmoon Races
        Probe("YOP_001", () => { Cast(); Pick(); var reward = p.HandZone.Single(); return reward.Cost == Math.Max(0, reward.Card.Cost - 1); });
        Probe("YOP_002", () => {
            Cast(); EndTurn.End(g); EndTurn.End(g);
            if (p.Options().Any(x => x.Source == card && x.Target == enemy.Hero)) return false;
            Play(g, Hold("CS2_106"));
            if (!Swing() || !p.Options().Any(x => x.Source == card && x.Target == enemy.Hero)) return false;
            EndTurn.End(g); EndTurn.End(g);
            return !p.Options().Any(x => x.Source == card && x.Target == enemy.Hero);
        });
        Probe("YOP_004", () => {
            int before = p.DeckZone.Count;
            Cast(); Kill((Minion)card); return p.DeckZone.Count == before + 3;
        });
        Probe("YOP_005", () => { Cast(); return p.BoardZone.Count == 2 && p.BoardZone.All(x => x.HasTaunt); });
        Probe("YOP_006", () => { var only = Foe(); Cast(only); return only.Damage == 0; });
        Probe("YOP_009", () => {
            Kill(Friend("CS2_171")); Kill(Friend("CS2_120")); Kill(Friend("CS2_125")); Kill(Friend());
            Cast(); return p.BoardZone.Select(x => x.Card.Cost).OrderBy(n => n).SequenceEqual(new[] { 1, 2, 3 });
        });
        Probe("YOP_010", () => { Cast(); return ((Minion)card).IsDormant; });
        Probe("YOP_014", () => { p.Hero.Armor = 1; Cast(); return ((Minion)card).AttackDamage == card.Card.ATK + 2; });
        Probe("YOP_018", () => {
            Cast(); Pick(); Play(g, Hold("GAME_005")); Play(g, Hold("GAME_005"));
            return p.HandZone.Count == 2 && p.HandZone.First().Card.Id == p.HandZone.Last().Card.Id;
        });
        Probe("YOP_020", () => {
            var frost = Foe(); frost.IsFrozen = true; var other = Foe();
            Cast(); Play(g, Hold("GAME_005")); return frost.Damage == 3 && other.Damage == 0;
        });
        Probe("YOP_021", () => { Cast(); return ((Minion)card).IsDormant; });
        Probe("YOP_022", () => { var target = Friend(); Cast(target); return target.AttackDamage == 7 && target.Health == 8; });
        Probe("YOP_027", () => {
            var a = Foe(); var b = Foe(); var c = Foe(); Cast(b);
            return a.Damage == 2 && b.Damage == 1 && c.Damage == 2;
        });
        Probe("YOP_029", () => {
            Cast(); bool correct = p.Choice.Choices.All(id => g.IdEntityDic[id].Card.Cost == p.RemainingMana);
            Pick(); return correct;
        });
        Probe("YOP_030", () => { Cast(); return p.HeroPowers.First().Cost == 1; });
        Probe("YOP_031", () => { Cast(); return card[GameTag.WINDFURY] == 1 && card[GameTag.RUSH] == 1; });
        Probe("YOP_033", () => { Cast(); return p.HandZone.Count == 3 && p.Hero.Damage == 3; });
        Probe("YOP_034", () => {
            var ally = Friend(); Foe(); Foe();
            Cast(); EndTurn.End(g);
            return enemy.BoardZone.Count == 1 && enemy.Hero.Damage == 0 && ally.Damage == 0;
        });

        Core2026Proof.Check(failures.Count == 0, "Darkmoon interactions: " + string.Join(" / ", failures));
    }
}
