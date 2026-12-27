using SabberStoneCore.Actions;
using SabberStoneCore.Loader;
using HsSim;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using static BlackTempleProof;

internal static class DarkmoonFaireProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, "Darkmoon: " + message);

    internal static void Run()
    {
        Check(WildCatalog.CurrentPoolVersion >= 16 && WildCatalog.Waves.Count >= 16
            && FairPackRules.CurrentWildPoolVersion >= 16, "Wave 16 is available in Wild packs");
        var additions = WildCatalog.IdsAtVersion(16).Except(WildCatalog.IdsAtVersion(15)).ToArray();
        Check(additions.Length == 169 && additions.All(id => (int)Cards.FromId(id).Set == 1466),
            "Wave 16 adds only the 169 new Darkmoon Faire and Races cards");
        AllForms();
        DarkmoonInteractionProof.Run();
        var quotes = NewGame(CardClass.ROGUE);
        var strike = AddToHand(quotes.Player1, "DMF_518");
        quotes.DeathProcessingAndAuraUpdate();
        var masked = FairBotState.Create(quotes, quotes.Player1.PlayerId, 73, DeckStyle.Control);
        Check(strike.Cost > 0 && masked.FingerprintGame.Player1.HandZone[0].Cost == strike.Cost,
            "unknown deck origins preserve Malevolent Strike's visible price");
        CorruptTiming();
        FelsteelHandBuff();
        OldGods();
        WheelLimits();
        DeckAndCombat();
        SecretsAndRepeats();
        NeutralCards();
        EclipseAndOutcast();
        FaireSecrets();
        ClassCards();
        Races();
        Interactions();
        CorruptedPlays();
        ReviewRegressions();
        for (int seed = 1; seed <= 3; seed++)
        {
            var g = NewGame(CardClass.WARLOCK, seed);
            var p = g.Player1;
            var arborist = AddToHand(p, "DMF_061");
            var felsteel = AddToHand(p, "DMF_248");
            var spell = AddToHand(p, "DMF_117");
            var hidden = AddToHand(g.Player2, "DMF_117");
            Play(g, AddToHand(p, "CS2_182"));
            Check(arborist.Card.Id == "DMF_061t" && arborist.ChooseOnePlayables == null, "retire choices");
            Check(p.HandZone[1] is Weapon weapon && weapon.Id == felsteel.Id, "replace in hand");
            Check(spell.Card.Id == "DMF_117", "equal cost");
            Play(g, AddToHand(p, "CS2_187"));
            Check(spell.Card.Id == "DMF_117t" && hidden.Card.Id == "DMF_117", "one stage on own side");
            VerifyCloneAndSnapshot(g, "Corrupt", branch =>
            {
                var owner = branch.Player1;
                owner.UsedMana = 0;
                Play(branch, AddToHand(owner, "CS2_187"));
                Check(owner.HandZone[2].Card.Id == "DMF_117t2", "second stage");
                for (int i = 0; i < 3; i++) Summon(branch.Player2, "CS2_182");
                Play(branch, owner.HandZone[2]);
                Check(branch.Player2.BoardZone.Count == 0, "destroy three distinct enemies");
                owner.UsedMana = 0;
                Play(branch, owner.HandZone[1]);
                Check(owner.Hero.Weapon?.Card.Id == "DMF_248t", "equip weapon");
                Play(branch, owner.HandZone[0]);
                Check(owner.HandZone.Count == 1 && owner.BoardZone.Count == 5, "both branches");
            });
        }
    }

    private static void FelsteelHandBuff()
    {
        foreach (bool history in new[] { false, true })
        {
            var discounted = NewGame(CardClass.DEMONHUNTER, history: history);
            var hand = discounted.Player1;
            var original = AddToHand(hand, "DMF_248");
            var xanesh = AddToHand(hand, "YOP_007");
            xanesh[GameTag.COST] = 0;
            Play(discounted, xanesh);
            Check(original.Cost == 1, "Xanesh discounts the minion before Corrupt");
            Play(discounted, AddToHand(hand, "CS2_120"));
            Check(hand.HandZone.Single() is Weapon transformed && transformed.Cost == 1,
                "discounted Felsteel upgrades on a two-cost play and keeps its discount");

            var g = NewGame(CardClass.DEMONHUNTER, history: history);
            var p = g.Player1;
            var held = (Minion)AddToHand(p, "DMF_248");
            Play(g, AddToHand(p, "DMF_189"));
            Check(held.AttackDamage == 6 && held.Health == 5, "Felsteel hand buff before upgrade");
            Play(g, AddToHand(p, "CS2_182"));
            var weapon = (Weapon)p.HandZone.Single();
            Check(weapon.Id == held.Id && weapon.AttackDamage == 6 && weapon.Durability == 5,
                $"Felsteel carries attack and health to weapon, got {weapon.AttackDamage}/{weapon.Durability}");
            VerifyCloneAndSnapshot(g, "buffed Felsteel", branch =>
            {
                var owner = branch.Player1;
                owner.UsedMana = 0;
                Play(branch, owner.HandZone.Single());
                Check(owner.Hero.Weapon.AttackDamage == 6 && owner.Hero.Weapon.Durability == 5,
                    "buffed Felsteel equipped");
            });
        }
    }

    private static void CorruptTiming()
    {
        foreach (bool history in new[] { false, true })
        {
            var g = NewGame(CardClass.WARLOCK, deck: Deck("DMF_117"), history: history);
            var p = g.Player1;
            var held = AddToHand(p, "DMF_117");
            var other = AddToHand(p, "DMF_117");
            var discounted = AddToHand(p, "CS2_187");
            discounted[GameTag.COST] = 4;
            Check(discounted.Cost == held.Cost, "discounted source at threshold");
            Play(g, discounted);
            Check(held.Card.Id == "DMF_117" && other.Card.Id == "DMF_117", "uses paid cost, not printed cost");
            Play(g, AddToHand(p, "EX1_284"));
            Check(p.HandZone.Count == 3 && p.HandZone[2].Card.Id == "DMF_117",
                "Azure Drake cannot upgrade the card drawn by its own Battlecry");
            Check(held.Card.Id == "DMF_117t" && other.Card.Id == "DMF_117t", "upgrade both existing copies once");
            p.UsedMana = 0;
            var counter = (Spell)Entity.FromCard(p.Opponent, Cards.FromId("EX1_287"));
            p.Opponent.SecretZone.Add(counter);
            counter.Power.Trigger.Activate(counter);
            Play(g, AddToHand(p, "CS2_032"));
            Check(p.Opponent.SecretZone.Count == 0 && held.Card.Id == "DMF_117t2" &&
                other.Card.Id == "DMF_117t2" && p.HandZone[2].Card.Id == "DMF_117t",
                "a committed play still counts when the effect is countered");
        }

        foreach (var id in new[] { "DMF_118", "DMF_118t" })
        {
            var g = NewGame(CardClass.WARLOCK);
            var owner = id == "DMF_118" ? g.Player1 : g.Player2;
            var intact = owner.Opponent.DeckZone.Count;
            while (owner.DeckZone.Count > 2)
                owner.SetasideZone.Add(owner.DeckZone.Remove(owner.DeckZone.TopCard));
            int health = owner.Hero.Health;
            Play(g, AddToHand(g.Player1, id));
            Check(owner.DeckZone.Count == 0 && owner.Hero.Health == health && owner.Opponent.DeckZone.Count == intact,
                "Tickatus stops at an empty deck without fatigue " + id);
        }
    }

    private static void Races()
    {
        var druid = NewGame(CardClass.DRUID);
        var wolf = Summon(druid.Player2, "YOP_035");
        Play(druid, AddToHand(druid.Player1, "DMF_057"), wolf);
        Check(wolf.Damage == 1, "Moonfang cap");
        Play(druid, AddToHand(druid.Player1, "YOP_026"));
        Check(druid.Player1.BoardZone.Count(x => x.AttackDamage == 4 && x.Health == 3) == 2, "Arbor Up order");
        var priest = NewGame(CardClass.PRIEST);
        var steed = Summon(priest.Player1, "YOP_008");
        var target = Summon(priest.Player2, "CS2_182");
        HealingRules.Heal(steed, new[] { target }, 2);
        Check(target.Health == 7, "Lightsteed full-health opponent");
        var warrior = NewGame(CardClass.WARRIOR);
        Play(warrior, AddToHand(warrior.Player1, "YOP_013"));
        Play(warrior, AddToHand(warrior.Player1, "YOP_032"));
        Check(warrior.Player1.Hero.AttackDamage == 3 && warrior.Player2.Hero.Armor == 4, "Spiked Wheel armor");
        var single = NewGame(CardClass.DRUID);
        Play(single, AddToHand(single.Player1, "YOP_024"));
        PlayerDecisionProof.Answer(single, single.Player1.Choice.Choices[0]);
        Check(single.Player1.HandZone.Count == 1 && single.Player1.OverloadOwed == 0, "single Guidance pick");
        var shaman = NewGame(CardClass.SHAMAN);
        Play(shaman, AddToHand(shaman.Player1, "YOP_024"));
        PlayerDecisionProof.Answer(shaman, shaman.Player1.Choice.Choices.Single(id =>
            shaman.IdEntityDic[id].Card.Id == "YOP_024t"));
        Check(shaman.Player1.HandZone.Count == 2 && shaman.Player1.OverloadOwed == 1,
            $"Guidance both {shaman.Player1.HandZone.Count} cards, {shaman.Player1.OverloadOwed} owed");
        var yeti = Summon(shaman.Player2, "CS2_182");
        Play(shaman, AddToHand(shaman.Player1, "YOP_023"));
        Check(yeti.Damage == 2, "overloaded Landslide");
        var mage = NewGame(CardClass.MAGE);
        Play(mage, AddToHand(mage.Player1, "YOP_019"));
        Play(mage, mage.Player1.HandZone[0]);
        Check(mage.Player1.RemainingMana == 10, "Biscuit refresh");
        var rogue = NewGame(CardClass.ROGUE);
        AddToHand(rogue.Player1, "YOP_017");
        Play(rogue, AddToHand(rogue.Player1, "YOP_016"));
        Check(rogue.Player1.SecretZone.Count == 1 && rogue.Player1.HandZone.Count == 1, "Sparkjoy casts and draws");
    }

    private static void ClassCards()
    {
        var paladin = NewGame(CardClass.PALADIN);
        var p = paladin.Player1;
        Play(paladin, AddToHand(p, "DMF_240"));
        Summon(p, "DMF_237");
        Play(paladin, AddToHand(p, "DMF_244"));
        Check(p.BoardZone.Count(m => m.HasDivineShield && m.AttackDamage == 2 && m.Health == 3) == 3,
            "Barker and Lothraxion");
        var priest = NewGame(CardClass.PRIEST);
        var deck = priest.Player1.DeckZone.Count;
        Play(priest, AddToHand(priest.Player1, "DMF_055"));
        var idol = priest.Player1.BoardZone[0];
        Check(idol.Health == 10 && idol.AttackDamage == 10 && priest.Player1.DeckZone.Count == deck, "Idol copy");
        var cloak = NewGame(CardClass.ROGUE);
        Play(cloak, AddToHand(cloak.Player1, "DMF_512"));
        Core2026Proof.End(cloak);
        Check(cloak.Player1.Hero.HasStealth, "Cloak through opposing turn");
        Core2026Proof.End(cloak);
        Check(!cloak.Player1.Hero.HasStealth, "Cloak expires");
        var saddle = NewGame(CardClass.HUNTER);
        Summon(saddle.Player1, "YOP_028");
        Play(saddle, AddToHand(saddle.Player1, "CS2_120"));
        Check(saddle.Player1.HandZone.Count == 1 && saddle.Player1.HandZone[0] is Minion beast &&
            beast.IsRace(Race.BEAST), "Saddlemaster after played Beast");
        var rogue = NewGame(CardClass.ROGUE);
        var returned = Summon(rogue.Player1, "CS2_182");
        Play(rogue, AddToHand(rogue.Player1, "DMF_071"), returned);
        Check(returned.Cost == 1, "Tenwu discount");
        var enemy = Summon(rogue.Player2, "CS2_182");
        Play(rogue, AddToHand(rogue.Player1, "DMF_519"), enemy);
        Check(enemy.Damage == 1, "Plunderer excludes itself");
        var shaman = NewGame(CardClass.SHAMAN);
        Play(shaman, AddToHand(shaman.Player1, "DMF_708"));
        Check(shaman.Player1.Hero.AttackDamage == 2, "Inara active turn");
        Core2026Proof.End(shaman);
        Check(shaman.Player1.Hero.AttackDamage == 0, "Inara opposing turn");
        var warlock = NewGame(CardClass.WARLOCK, deck: Deck("DMF_114"));
        Play(warlock, AddToHand(warlock.Player1, "DMF_113"));
        Check(warlock.Player1.HandZone.Count == 2 && warlock.Player1.HandZone.All(x => x.Cost == 0), "Free Admission");
        var warrior = NewGame(CardClass.WARRIOR);
        Summon(warrior.Player1, "DMF_532");
        Summon(warrior.Player1, "CS2_120");
        Summon(warrior.Player1, "CS2_120");
        var dragon = AddToHand(warrior.Player1, "DMF_528");
        warrior.DeathProcessingAndAuraUpdate();
        Check(dragon.Cost == dragon.Card.Cost - 2, "one type per minion");
    }

    private static void FaireSecrets()
    {
        var g = NewGame(CardClass.MAGE);
        var c = g.Player1;
        Summon(c, "DMF_102");
        var first = AddToHand(c, "DMF_107");
        var second = AddToHand(c, "EX1_287");
        g.DeathProcessingAndAuraUpdate();
        Check(first.Cost == 1 && second.Cost == 1, "Game Master preview");
        Play(g, first);
        Check(second.Cost == 3, "Game Master first only");
        Play(g, AddToHand(c, "DMF_106"));
        Check(c.BoardZone.Count == 3, "Conjurer copy");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(!c.SecretZone.Any() && c.HandZone.Count == 5, "Rigged Faire Game and draw");
        var armored = NewGame(CardClass.MAGE);
        var defender = armored.Player1;
        defender.Hero.Armor = 3;
        Play(armored, AddToHand(defender, "DMF_107"));
        Core2026Proof.End(armored);
        defender.Hero.TakeDamage(Summon(armored.Player2, "CS2_182"), 2);
        Core2026Proof.End(armored);
        Check(defender.Hero.Armor == 1 && defender.SecretZone.Count == 1,
            "armor-only damage blocks Rigged Faire Game");
        var stolen = NewGame(CardClass.WARRIOR);
        Play(stolen, AddToHand(stolen.Player1, "DMF_122"));
        PlayerDecisionProof.Answer(stolen, stolen.Player1.Choice.Choices[0]);
        Check(stolen.Player1.HandZone[0].Card.Class == CardClass.HUNTER, "Mystery Winner falls back to Hunter");
        var hunter = NewGame(CardClass.HUNTER);
        Play(hunter, AddToHand(hunter.Player1, "DMF_122"));
        PlayerDecisionProof.Answer(hunter, hunter.Player1.Choice.Choices[0]);
        Check(hunter.Player1.HandZone[0].Card.IsSecret, "Mystery Winner");
        Play(hunter, AddToHand(hunter.Player1, "DMF_123"));
        Play(hunter, AddToHand(hunter.Player1, "DMF_086"));
        Check(hunter.Player1.BoardZone.Count == 3, "Petting Zoo");
        Core2026Proof.End(hunter);
        Core2026Proof.End(hunter);
        Check(hunter.Player1.BoardZone.Count == 4, "Open the Cages");
    }

    private static void EclipseAndOutcast()
    {
        var druid = NewGame(CardClass.DRUID);
        var c = druid.Player1;
        var owl = AddToHand(c, "DMF_060");
        var solar = AddToHand(c, "DMF_058");
        var body = Summon(druid.Player2, "CS2_182");
        Play(druid, AddToHand(c, "DMF_057"), body);
        Check(body.Damage == 3 && solar.Cost == 0 && owl.Cost == owl.Card.Cost - 1, "Lunar discount");
        Play(druid, solar);
        Check(AddToHand(c, "DMF_058").Cost == 2, "Lunar consumed");
        var dh = NewGame(CardClass.DEMONHUNTER);
        var pariah = Summon(dh.Player1, "DMF_222");
        Summon(dh.Player1, "DMF_217");
        var blade = AddToHand(dh.Player1, "DMF_227");
        dh.DeathProcessingAndAuraUpdate();
        Check(blade.Cost == blade.Card.Cost - 1, "outcast discount");
        Play(dh, blade);
        Check(pariah.AttackDamage == pariah.Card.ATK + 1 && dh.Player2.Hero.Health == 29, "outcast weapon");
        var step = NewGame(CardClass.DEMONHUNTER);
        Play(step, AddToHand(step.Player1, "DMF_229"));
        Play(step, step.Player1.HandZone[0]);
        Check(step.Player1.Hero.AttackDamage == 4, "play Stiltstepper draw");
        var guess = NewGame(CardClass.DRUID);
        Play(guess, AddToHand(guess.Player1, "DMF_075"));
        PlayerDecisionProof.Answer(guess, guess.Player1.Choice.Choices[0]);
        Check(guess.Player1.HandZone.Count == 1, "ties lose Guess the Weight");
    }

    private static void NeutralCards()
    {
        var g = NewGame(CardClass.WARRIOR);
        var c = g.Player1;
        Summon(c, "DMF_520");
        AddToHand(c, "CS2_120");
        AddToHand(c, "CS2_182");
        AddToHand(c, "DMF_244");
        Play(g, AddToHand(c, "DMF_202"));
        Check(c.BoardZone.Count(x => x.Card.Id == "DMF_523t" && x.AttackDamage == 3) == 2, "leader buffs Riders");
        var claw = Summon(c, "DMF_069");
        claw.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(c.HandZone.Last() is Minion drawn && drawn.AttackDamage == 7 && drawn.Health == 8, "buff tutored minion");
        foreach (var id in new[] { "DMF_067", "CORE_DMF_067" })
        {
            var vendor = NewGame(CardClass.SHAMAN);
            var minion = (Minion)AddToHand(vendor.Player1, id);
            Play(vendor, minion);
            minion.Destroy();
            vendor.DeathProcessingAndAuraUpdate();
            Check(vendor.Player1.HandZone.Count == 2 && vendor.Player2.HandZone.Count == 2, "both draws " + id);
        }
    }

    private static void SecretsAndRepeats()
    {
        var stilt = NewGame(CardClass.DEMONHUNTER, deck: Deck("CS2_120"));
        Play(stilt, AddToHand(stilt.Player1, "DMF_229"));
        VerifyCloneAndSnapshot(stilt, "Stiltstepper draw", branch =>
        {
            var player = branch.Player1;
            Play(branch, AddToHand(player, "CS2_120"));
            Check(player.Hero.AttackDamage == 0, "another copy does not trigger Stiltstepper");
            Play(branch, player.HandZone[0]);
            Check(player.Hero.AttackDamage == 4, "only the drawn card enables Stiltstepper");
            Core2026Proof.End(branch);
            Check(player.Hero.AttackDamage == 0, "Stiltstepper attack expires");
        });
        var acrobat = NewGame(CardClass.DEMONHUNTER, deck: Deck("CS2_120"));
        var dh = acrobat.Player1;
        Play(acrobat, AddToHand(dh, "DMF_249"));
        Play(acrobat, dh.HandZone[1]);
        VerifyCloneAndSnapshot(acrobat, "Acrobatics after one play", branch =>
        {
            var player = branch.Player1;
            Play(branch, AddToHand(player, "CS2_120"));
            Check(player.HandZone.Count == 1, "same printing is not the tracked card");
            Play(branch, player.HandZone[0]);
            Check(player.HandZone.Count == 2, "both tracked cards played in reverse after restore");
        });
        var performers = NewGame(CardClass.DEMONHUNTER);
        var board = performers.Player1.BoardZone;
        Play(performers, AddToHand(performers.Player1, "DMF_224"));
        Check(board.Count == 7, "first wave");
        foreach (var m in board.ToArray()) m.Destroy();
        performers.DeathProcessingAndAuraUpdate();
        Check(board.Count == 7, "second wave");
        foreach (var m in board.ToArray()) m.Destroy();
        performers.DeathProcessingAndAuraUpdate();
        Check(board.Count == 0, "no third wave");
        var expiry = NewGame(CardClass.DRUID);
        Play(expiry, AddToHand(expiry.Player1, "DMF_058"));
        Core2026Proof.End(expiry);
        Core2026Proof.End(expiry);
        Play(expiry, AddToHand(expiry.Player1, "DMF_244"));
        Check(expiry.Player1.BoardZone.Count == 3, "unused Solar Eclipse expires");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Play(g, AddToHand(p, "DMF_058"));
        Play(g, AddToHand(p, "DMF_244"));
        Check(p.BoardZone.Count == 6, "Solar Eclipse doubles next spell");
        Play(g, AddToHand(p, "DMF_254t3"));
        Check(g.Player2.Hero.Health == 23, "Solar consumed once");

        foreach (var id in new[] { "YOP_017", "DMF_236" })
        {
            var game = NewGame(CardClass.MAGE);
            var secret = (Spell)Entity.FromCard(game.Player2, Cards.FromId(id));
            game.Player2.SecretZone.Add(secret);
            secret.Power.Trigger.Activate(secret);
            var caster = game.Player1;
            if (id == "YOP_017")
            {
                caster.NumCardsDrawnThisTurn = 0;
                Generic.Draw(caster);
                game.DeathProcessingAndAuraUpdate();
                Check(game.Player2.SecretZone.Count == 1, "first draw");
                Generic.Draw(caster);
                game.DeathProcessingAndAuraUpdate();
                Check(caster.HandZone[1].Card.Id == "DMF_065t", "second draw changed");
            }
            else
            {
                Play(game, AddToHand(caster, "DMF_244"));
                Check(!game.HistoryFacts.Query.PlayerCastsThisTurn(caster.Id).Any(), "original spell prevented");
            }
            Check(!game.Player2.SecretZone.Any(), "secret consumed " + id);
        }
    }

    private static void DeckAndCombat()
    {
        foreach (bool suppressed in new[] { false, true })
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            if (suppressed) Summon(g.Player2, "YOP_012");
            Summon(p, "DMF_514").Destroy();
            if (!suppressed) Summon(g.Player2, "YOP_012").Destroy();
            g.DeathProcessingAndAuraUpdate();
            var tickets = p.DeckZone.Where(x => x.Card.Id == "DMF_514t").ToArray();
            Check(tickets.Length == (suppressed ? 0 : 3), "ticket death suppression " + suppressed);
            if (!suppressed)
            {
                Generic.Draw(p, tickets[0]);
                g.DeathProcessingAndAuraUpdate();
                Check(p.BoardZone.Any(m => m.Card.Id == "DMF_514t2") && p.HandZone.Count >= 1, "bear and replacement");
            }
        }
        var priest = NewGame(CardClass.PRIEST);
        var owner = priest.Player1;
        Play(priest, AddToHand(owner, "DMF_056"));
        Check(owner.HandZone.Count == 2, "blood draws");
        Play(priest, owner.HandZone[0]);
        Check(owner.Hero.Health == 26 && owner.UsedMana == 8, "blood payment");
        var demon = NewGame(CardClass.DEMONHUNTER);
        var eye = Summon(demon.Player1, "DMF_230");
        demon.Player1.Hero.Damage = 6;
        demon.Player2.Hero.TakeDamage(eye, 3);
        Check(demon.Player2.Hero.Health == 24 && demon.Player1.Hero.Damage == 6, "lifesteal conversion once");
        var chaos = NewGame(CardClass.WARLOCK, deck: Deck("CS2_179"));
        Play(chaos, AddToHand(chaos.Player1, "DMF_534"));
        var swapped = (Minion)Generic.Draw(chaos.Player1);
        Check(swapped.AttackDamage == 4 && swapped.Cost == 3, "chaos swaps both values");
        var lunacy = NewGame(CardClass.MAGE, deck: Deck("CS2_029"));
        Play(lunacy, AddToHand(lunacy.Player1, "DMF_108"));
        var transformed = Generic.Draw(lunacy.Player1);
        Check(transformed.Card.Cost == 7 && transformed.Cost == 4, "Lunacy preserves cost");
        var hunt = NewGame(CardClass.HUNTER);
        Play(hunt, AddToHand(hunt.Player1, "DMF_089"));
        Check(hunt.Player1.BoardZone.Count == 1 && hunt.Player2.Hero.Health == 26, "Maxima attack and death");
        var copy = NewGame(CardClass.PRIEST);
        var victim = Summon(copy.Player2, "CS2_187");
        Play(copy, AddToHand(copy.Player1, "DMF_116"), victim);
        var self = copy.Player1.BoardZone[0];
        Check(self.Card.Id == "CS2_187" && self.Health == 4 && self.AttackDamage == 4 && victim.IsSilenced, "copy before silence");
    }

    private static void WheelLimits()
    {
        foreach (bool history in new[] { false, true })
        {
            foreach (bool immune in new[] { false, true })
            {
                var g = NewGame(CardClass.MAGE, history: history);
                foreach (var hero in new[] { g.Player1.Hero, g.Player2.Hero })
                {
                    hero.Damage = hero.BaseHealth - 1;
                    hero.IsImmune = immune;
                }
                var rod = (Spell)Entity.FromCard(g.Player1, Cards.FromId("DMF_004t6"));
                Generic.CastAutomaticSpell(g.Player1, g, rod, null, 0);
                int shots = g.IdEntityDic.Values.OfType<Spell>().Count(s => s.Card.Id == "EX1_279");
                Check(immune
                    ? shots <= 60 && g.Player1.Hero.Health == 1 && g.Player2.Hero.Health == 1
                    : shots == 1 && (g.Player1.Hero.IsDead ^ g.Player2.Hero.IsDead),
                    $"Rod stops at lethal or when damage is prevented, shots={shots}");
            }
            var limited = NewGame(CardClass.MAGE, history: history);
            var p = limited.Player1;
            for (int i = 0; i < 6; i++) Summon(p, "CS2_182");
            for (int i = 0; i < 3; i++) Summon(p.Opponent, "CS2_120");
            var goggles = (Spell)Entity.FromCard(p, Cards.FromId("DMF_004t4"));
            Generic.CastAutomaticSpell(p, limited, goggles, null, 0);
            Check(p.BoardZone.Count == 7 && p.Opponent.BoardZone.Count == 2, "Goggles stops at one free slot");
            for (int i = 0; i < 9; i++) AddToHand(p, "CS2_182");
            var fate = (Spell)Entity.FromCard(p, Cards.FromId("DMF_004t2"));
            Generic.CastAutomaticSpell(p, limited, fate, null, 0);
            Check(p.HandZone.Count == 10 && p.HandZone[9] is Spell && p.HandZone[9].Cost == 0 &&
                p.HandZone.Take(9).All(x => x.Cost == 4), "Hand of Fate discounts only the remaining slot");
        }
    }

    private static void OldGods()
    {
        var opening = NewGame(CardClass.MAGE, deck: Deck("CS2_182", "DMF_254"));
        Check(opening.Player1.DeckZone.Count == NewGame(CardClass.MAGE).Player1.DeckZone.Count + 3 &&
            opening.Player1.DeckZone.Count(x => x.Card.Id.StartsWith("DMF_254t")) == 4, "shatter at start");
        foreach (var (seed, outcome) in new[] { (1, 0), (2, 2), (3, 5), (5, 1), (7, 3), (11, 4), (45, 6) })
        {
            int spells = seed == 1 ? 9 : seed == 2 ? 11 : 10;
            var wheel = NewGame(CardClass.MAGE, seed);
            var caster = wheel.Player1;
            for (int i = 0; i < spells; i++)
            {
                caster.UsedMana = 0;
                Play(wheel, AddToHand(caster, "DMF_254t4"));
            }
            caster.UsedMana = 0;
            for (int i = 0; i < 4; i++) Summon(wheel.Player2, "CS2_182");
            var yogg = (Minion)AddToHand(caster, "DMF_004");
            int cursor = wheel.PowerHistory.Full.Count;
            Play(wheel, yogg);
            var selection = wheel.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryMetaData>()
                .FirstOrDefault(m => m.Type == MetaDataType.EFFECT_SELECTION);
            int[] segments = { 0, 4, 1, 2, 3, 5, 6 };
            var destination = wheel.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryTagChange>()
                .FirstOrDefault(t => t.EntityId == yogg.Id && t.Tag == GameTag.FX_DATANUM_1);
            Check(outcome == 0 ? destination == null : destination?.Value == segments[outcome], "wheel actor " + seed);
            Check(outcome == 0 ? selection == null : selection?.Data == segments[outcome], "wheel selection " + seed);
            var scope = wheel.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryCardSubSpell>()
                .FirstOrDefault(m => m.Source == yogg.Id && m.CardId == "DMF_004");
            Check(outcome == 0 ? scope == null : scope?.EffectIndex == 0, "wheel sub-spell " + seed);
            string result = wheel.IdEntityDic.Values.OfType<Spell>().FirstOrDefault(x => x.Card.Id.StartsWith("DMF_004t"))?.Card.Id;
            Check(result == (outcome == 0 ? null : "DMF_004t" + outcome), "wheel result " + seed);
            switch (outcome)
            {
                case 2:
                    Check(caster.HandZone.Count == 10 && caster.HandZone.All(x => x is Spell && x.Cost == 0), "Hand of Fate");
                    Core2026Proof.End(wheel);
                    Check(caster.HandZone.Any(x => x.Cost > 0), "free spells expire");
                    break;
                case 3:
                    Check(caster.BoardZone.IsFull && wheel.Player2.BoardZone.IsFull && yogg.IsRush, "Curse of Flesh");
                    break;
                case 4:
                    Check(caster.BoardZone.Count == 4 && wheel.Player2.BoardZone.Count == 1, "Goggles");
                    break;
                case 5:
                    Check(wheel.Player2.BoardZone.Count == 0 && yogg.AttackDamage == 23 && yogg.Health == 25, "Hunger");
                    break;
                case 6:
                    Check(caster.Hero.IsDead || wheel.Player2.Hero.IsDead, "Rod lethal");
                    break;
            }
            Check(wheel.IdEntityDic.Values.OfType<Spell>().Count(x => x.Card.Id.StartsWith("DMF_004t")) ==
                (spells >= 10 ? 1 : 0), "wheel threshold " + spells);
        }
        foreach (int direction in new[] { 0, 1 })
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            var mine = Summon(p, "CS2_182");
            var left = Summon(g.Player2, "CS2_120");
            var right = Summon(g.Player2, "CS2_182");
            var silas = AddToHand(p, "DMF_074");
            Play(g, silas);
            var outward = p.BoardZone[direction];
            PlayerDecisionProof.Answer(g, p.Choice.Choices[direction]);
            Check((direction == 0 ? right : left).Controller == p &&
                outward.Controller == g.Player2, "rotation " + direction);
        }
        var game = NewGame(CardClass.MAGE);
        var owner = game.Player1;
        var initial = owner.DeckZone.Count;
        foreach (string part in new[] { "DMF_254t3", "DMF_254t4", "DMF_254t3", "DMF_254t5" })
        {
            owner.UsedMana = 0;
            Play(game, AddToHand(owner, part));
        }
        Check(owner.DeckZone.Count == initial && owner.BoardZone.Count == 1, "duplicate piece");
        VerifyCloneAndSnapshot(game, "fourth piece", branch =>
        {
            var p = branch.Player1;
            p.UsedMana = 0;
            Play(branch, AddToHand(p, "DMF_254t7"), p.BoardZone[0]);
            Check(p.BoardZone.Count == 0 && p.DeckZone.Count == initial + 1, "Maw and assembly");
            Play(branch, AddToHand(p, "DMF_254t3"));
            Check(p.DeckZone.Count == initial + 1, "assemble once");
        });
    }

    private static void AllForms()
    {
        foreach (var (id, upgraded) in new[]
        {
            ("DMF_247", "DMF_247t"),
            ("DMF_248", "DMF_248t"),
            ("DMF_061", "DMF_061t"),
            ("DMF_730", "DMF_730t"),
            ("DMF_083", "DMF_083t"),
            ("DMF_090", "DMF_090t"),
            ("DMF_101", "DMF_101t"),
            ("DMF_105", "DMF_105t"),
            ("DMF_064", "DMF_064t"),
            ("DMF_244", "DMF_244t"),
            ("DMF_054", "DMF_054t"),
            ("DMF_184", "DMF_184t"),
            ("DMF_186", "DMF_186a"),
            ("DMF_517", "DMF_517a"),
            ("DMF_701", "DMF_701t"),
            ("DMF_703", "DMF_703t"),
            ("DMF_117", "DMF_117t"),
            ("DMF_118", "DMF_118t"),
            ("DMF_526", "DMF_526a"),
            ("DMF_073", "DMF_073t"),
            ("DMF_078", "DMF_078t"),
            ("DMF_080", "DMF_080t"),
            ("DMF_082", "DMF_082t"),
            ("DMF_124", "DMF_124t"),
            ("DMF_163", "DMF_163t"),
            ("DMF_174", "DMF_174t"),
            ("YOP_003", "YOP_003t"),
            ("YOP_011", "YOP_011t"),
            ("YOP_015", "YOP_015t"),
            ("YOP_025", "YOP_025t")
        })
        for (int seed = 1; seed <= 3; seed++)
        {
            var g = NewGame(CardClass.MAGE, seed);
            var p = g.Player1;
            var held = AddToHand(p, id);
            var next = Cards.FromId(upgraded);
            Play(g, AddToHand(p, "CORE_YOP_034"));
            var result = p.HandZone[0];
            Check(result.Id == held.Id && result.Card.Id == upgraded && next.Implemented, id + " upgraded");
            Check(result.Cost == next.Cost, id + " upgraded cost");
            if (result is Minion m)
                Check(m.AttackDamage == next.ATK && m.BaseHealth == next.Health, id + " upgraded stats");
            VerifyCloneAndSnapshot(g, id);
        }
    }

    private static void Interactions()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var growth = (Minion)AddToHand(p, "DMF_124");
        Play(g, AddToHand(p, "CS2_182"));
        Play(g, AddToHand(p, "CS2_182"));
        Check(growth.AttackDamage == 4 && growth.BaseHealth == 4, "repeat corruption");
        var clown = NewGame(CardClass.DRUID);
        Play(clown, AddToHand(clown.Player1, "DMF_163t"));
        Check(clown.Player1.BoardZone.Count == 7, "fill board");
        var ring = NewGame(CardClass.MAGE);
        var mage = ring.Player1;
        Play(ring, AddToHand(mage, "DMF_105t"));
        for (int i = 0; i < 2; i++)
        {
            Check(mage.Choice != null, "Ring Toss choice " + i);
            PlayerDecisionProof.Answer(ring, mage.Choice.Choices[0]);
            Check(mage.SecretZone.Count == i + 1, "cast chosen Secret");
        }
        Check(mage.Choice == null, "Ring Toss complete");
    }

    private static void CorruptedPlays()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var low = AddToHand(p, "DMF_117t");
        var high = AddToHand(p, "DMF_118");
        var other = AddToHand(p, "CS2_182");
        Play(g, AddToHand(p, "YOP_007"));
        Check(low.Card.Id == "DMF_117t2" && low.Cost == 2, "Xanesh discounts once");
        Check(high.Card.Id == "DMF_118" && high.Cost == 4 && other.Cost == 4, "Xanesh after play");
        Play(g, AddToHand(p, "CS2_187"));
        Check(high.Card.Id == "DMF_118t" && high.Cost == 4, "discount survives corruption");
        p.UsedMana = 0;
        int enemy = g.Player2.DeckZone.Count;
        Play(g, high);
        Check(g.Player2.DeckZone.Count == enemy - 5, "Tickatus removes opposing cards");
        p.UsedMana = 0;
        Play(g, AddToHand(p, "DMF_188"));
        Check(p.HandZone.Count == 3 && p.HandZone[2].Card.Id == "DMF_118t" &&
            p.HandZone[2].Cost == 0, "return played form only");
        VerifyCloneAndSnapshot(g, "Y'Shaarj", branch =>
        {
            Core2026Proof.End(branch);
            Check(branch.Player1.HandZone[2].Cost == 6, "temporary zero expires");
        });

        foreach (bool upgraded in new[] { false, true })
        {
            var tank = NewGame(CardClass.SHAMAN);
            var enemyA = Summon(tank.Player2, "CS2_182");
            var enemyB = Summon(tank.Player2, "CS2_182");
            Play(tank, AddToHand(tank.Player1, upgraded ? "DMF_701t" : "DMF_701"), enemyA);
            Check(enemyB.Damage == (upgraded ? 2 : 0), "Dunk Tank separate wave");
            Check(upgraded ? enemyA.Zone.Type == Zone.GRAVEYARD : enemyA.Damage == 4, "Dunk Tank target");

            var zoo = NewGame(CardClass.HUNTER);
            var beast = (Minion)AddToHand(zoo.Player1, "CS2_120");
            Play(zoo, AddToHand(zoo.Player1, upgraded ? "DMF_090t" : "DMF_090"));
            Check(beast.AttackDamage == (upgraded ? 4 : 3), "hand Beast buff");

            var recruits = NewGame(CardClass.PALADIN);
            Play(recruits, AddToHand(recruits.Player1, upgraded ? "DMF_244t" : "DMF_244"));
            Check(recruits.Player1.BoardZone.Count == (upgraded ? 5 : 3), "Recruit wave");

            var pit = NewGame(CardClass.SHAMAN);
            Play(pit, AddToHand(pit.Player1, upgraded ? "DMF_703t" : "DMF_703"));
            Check(pit.Player1.BoardZone.Count == (upgraded ? 3 : 2), "Pit Master bodies");
        }
    }

    private static void ReviewRegressions()
    {
        // Corrupt excludes active SET auras (Crystal Core), preserves local buffs, and handles disabled PowerHistory.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            Generic.AddEnchantmentBlock(g, Cards.FromId("UNG_067t1e"), p.Hero, p);
            var sweet = (Minion)AddToHand(p, "DMF_517");
            var felsteel = (Minion)AddToHand(p, "DMF_248");
            var growth = (Minion)AddToHand(p, "DMF_124");
            g.DeathProcessingAndAuraUpdate();
            Play(g, AddToHand(p, "CS2_182"));
            var sweetUp = (Minion)p.HandZone.Single(x => x.Id == sweet.Id);
            Check(sweetUp.Card.Id == "DMF_517a" && sweetUp.AttackDamage == 5 && sweetUp.BaseHealth == 5
                && sweetUp._modifiedATK == 0 && sweetUp._modifiedHealth == 0,
                "Corrupting Sweet Tooth under Crystal Core does not bake aura or base stats");
            var felUp = (Weapon)p.HandZone.Single(x => x.Id == felsteel.Id);
            Check(felUp.Card.Id == "DMF_248t" && felUp.AttackDamage == 4 && felUp.Durability == 3
                && (felUp.AppliedEnchantments == null || felUp.AppliedEnchantments.All(e => e.Card.Id != "UNG_067t1e2")),
                "Corrupting Felsteel under Crystal Core yields 4/3 weapon without minion-only aura actor");
            var growthUp = (Minion)p.HandZone.Single(x => x.Id == growth.Id);
            Check(growthUp.Card.Id == "DMF_124t" && growthUp._modifiedATK == 0 && growthUp._modifiedHealth == 0
                && growthUp.AttackDamage == 5 && growthUp.BaseHealth == 5,
                "First Corrupt of Horrendous Growth under Crystal Core keeps local delta 0 (5/5)");
            p.UsedMana = 0;
            Play(g, AddToHand(p, "CS2_182"));
            g.DeathProcessingAndAuraUpdate();
            Check(growthUp._modifiedATK == 1 && growthUp._modifiedHealth == 1
                && growthUp.AttackDamage == 6 && growthUp.BaseHealth == 6,
                "Repeat Corrupt of Horrendous Growth under Crystal Core keeps +1/+1 delta (6/6)");

            // Costumed Entertainer (+2/+2) on Sweet Tooth under Crystal Core survives Corrupt and AuraUpdate.
            var gce = NewGame(CardClass.ROGUE);
            var pce = gce.Player1;
            Generic.AddEnchantmentBlock(gce, Cards.FromId("UNG_067t1e"), pce.Hero, pce);
            var sweetCe = (Minion)AddToHand(pce, "DMF_517");
            gce.DeathProcessingAndAuraUpdate();
            Play(gce, AddToHand(pce, "DMF_189")); // Costumed Entertainer: give random hand minion +2/+2.
            Check(sweetCe.AttackDamage == 7 && sweetCe.BaseHealth == 7,
                "Costumed Entertainer buffs Sweet Tooth to 7/7 under Crystal Core");
            pce.UsedMana = 0;
            Play(gce, AddToHand(pce, "CS2_182"));
            gce.DeathProcessingAndAuraUpdate();
            var sweetCeUp = (Minion)pce.HandZone.Single(x => x.Id == sweetCe.Id);
            Check(sweetCeUp.Card.Id == "DMF_517a" && sweetCeUp._modifiedATK == 2 && sweetCeUp._modifiedHealth == 2
                && sweetCeUp.AttackDamage == 7 && sweetCeUp.BaseHealth == 7,
                "Corrupting Costumed Entertainer-buffed Sweet Tooth under Crystal Core stays 7/7");

            // Hand-buffed Felsteel (+2/+2) without Crystal Core preserves buff + attachments on the weapon.
            var gw = NewGame(CardClass.DEMONHUNTER);
            var pw = gw.Player1;
            var buffed = (Minion)AddToHand(pw, "DMF_248");
            Generic.AddEnchantmentBlock(gw, Cards.FromId("DMF_524e"), pw.Hero, buffed);
            Generic.AddEnchantmentBlock(gw, Cards.FromId("DMF_524e"), pw.Hero, buffed);
            Play(gw, AddToHand(pw, "CS2_182"));
            var w = (Weapon)pw.HandZone.Single(x => x.Id == buffed.Id);
            Check(w.Card.Id == "DMF_248t" && w.AttackDamage == 6 && w.Durability == 5
                && w.AppliedEnchantments.Count(e => e.Card.Id == "DMF_524e") == 2,
                "Hand-buffed Felsteel carries +2/+2 and surviving enchantments onto weapon");

            var gc = NewGame(CardClass.DEMONHUNTER, history: true);
            var pc = gc.Player1;
            var held = AddToHand(pc, "DMF_248");
            foreach (var (label, clone) in new[] { ("CloneExact", gc.CloneExact()), ("CloneForSimulation", gc.CloneForSimulation(42)) })
            {
                var cp = clone.Player1;
                cp.UsedMana = 0;
                Play(clone, AddToHand(cp, "CS2_182"));
                var upgraded = cp.HandZone.Single(x => x.Id == held.Id);
                Check(upgraded is Weapon && upgraded.Card.Id == "DMF_248t",
                    $"Corrupt succeeds in {label} with disabled PowerHistory");
            }
        }

        // Yogg's wheel succeeds when History is disabled.
        {
            var g = NewGame(CardClass.MAGE, seed: 2, history: false);
            var p = g.Player1;
            for (int i = 0; i < 10; i++)
            {
                p.UsedMana = 0;
                Play(g, AddToHand(p, "DMF_254t4"));
            }
            p.UsedMana = 0;
            Play(g, AddToHand(p, "DMF_004"));
            Check(g.IdEntityDic.Values.OfType<Spell>().Any(x => x.Card.Id.StartsWith("DMF_004t")),
                "Yogg's wheel resolves cleanly when History is disabled");
        }

        // Malevolent Strike (DMF_518) preserves nonzero deck-origin discount + Prep + Loatheb across AuraUpdate and CloneExact.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            var o = g.Player2;
            var strike = AddToHand(p, "DMF_518");
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            g.DeathProcessingAndAuraUpdate();
            int baseDiscounted = strike.Cost;
            Check(baseDiscounted == 3, $"Malevolent Strike has nonzero deck-origin discount (expected 3, got {baseDiscounted})");

            var maskedBase = FairBotState.Create(g, p.PlayerId, 83, DeckStyle.Control);
            var maskedBaseStrike = maskedBase.FingerprintGame.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            maskedBase.FingerprintGame.AuraUpdate();
            Check(maskedBaseStrike.Cost == baseDiscounted, "Malevolent Strike preserves deck-origin discount after AuraUpdate");
            var clonedBase = maskedBase.FingerprintGame.CloneExact();
            var clonedBaseStrike = clonedBase.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            clonedBase.AuraUpdate();
            Check(clonedBaseStrike.Cost == baseDiscounted, "Malevolent Strike preserves deck-origin discount after CloneExact + AuraUpdate");

            Play(g, AddToHand(p, "EX1_145"));
            g.DeathProcessingAndAuraUpdate();
            int preppedDiscounted = strike.Cost;
            Check(preppedDiscounted == 1, $"Malevolent Strike + Preparation costs 1 (got {preppedDiscounted})");
            var maskedPrep = FairBotState.Create(g, p.PlayerId, 85, DeckStyle.Control);
            var maskedPrepStrike = maskedPrep.FingerprintGame.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            maskedPrep.FingerprintGame.AuraUpdate();
            Check(maskedPrepStrike.Cost == preppedDiscounted, "Malevolent Strike + Preparation survives FairBotState + AuraUpdate");
            var clonedPrep = maskedPrep.FingerprintGame.CloneExact();
            var clonedPrepStrike = clonedPrep.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            clonedPrep.AuraUpdate();
            Check(clonedPrepStrike.Cost == preppedDiscounted, "Malevolent Strike + Preparation survives CloneExact + AuraUpdate");

            Core2026Proof.End(g);
            Play(g, AddToHand(o, "FP1_030"));
            Core2026Proof.End(g);
            g.DeathProcessingAndAuraUpdate();
            int loathebCost = strike.Cost;
            int nonOriginInDeck = p.DeckZone.Count(x => !g.HistoryFacts.Query.StartedInDeck(x.Id, p.Id));
            Check(nonOriginInDeck >= 1 && loathebCost == 5 - nonOriginInDeck + 5,
                $"Malevolent Strike + deck-origin discount ({nonOriginInDeck}) + Loatheb costs {5 - nonOriginInDeck + 5} (got {loathebCost})");
            var maskedLoatheb = FairBotState.Create(g, p.PlayerId, 87, DeckStyle.Control);
            var maskedLoathebStrike = maskedLoatheb.FingerprintGame.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            maskedLoatheb.FingerprintGame.AuraUpdate();
            Check(maskedLoathebStrike.Cost == loathebCost, "Malevolent Strike + Loatheb survives FairBotState + AuraUpdate");
            var clonedLoatheb = maskedLoatheb.FingerprintGame.CloneExact();
            var clonedLoathebStrike = clonedLoatheb.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            clonedLoatheb.AuraUpdate();
            Check(clonedLoathebStrike.Cost == loathebCost, "Malevolent Strike + Loatheb survives CloneExact + AuraUpdate");
        }

        // Rigged Faire Game (DMF_107) still remembers hero damage after hero replacement on the same turn.
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "DMF_107"));
            Core2026Proof.End(g);
            o.UsedMana = 0;
            Play(g, AddToHand(o, "CS2_024"), p.Hero);
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroTask("BRM_027h", "BRM_027p", removeSource: false)
                .Process(g, p, o.Hero, null, new SabberStoneCore.Model.TaskStack());
            int handBefore = p.HandZone.Count;
            Core2026Proof.End(g);
            Check(p.SecretZone.Count == 1 && p.HandZone.Count == handBefore + 1,
                "Rigged Faire Game does not trigger after hero replacement following same-turn damage");
        }

        // Mystery Winner (DMF_122) discovers a Secret to hand and does NOT exclude already-active Secrets.
        {
            bool sawActiveSecret = false;
            var activeIds = new[] { "EX1_610", "EX1_611", "EX1_554", "EX1_533", "EX1_609" };
            for (int seed = 1; seed <= 40 && !sawActiveSecret; seed++)
            {
                var g = NewGame(CardClass.HUNTER, seed);
                var p = g.Player1;
                foreach (var secretId in activeIds)
                    Entity.FromCard(p, Cards.FromId(secretId), zone: p.SecretZone);
                Play(g, AddToHand(p, "DMF_122"));
                if (p.Choice != null && p.Choice.Choices.Any(id => activeIds.Contains(g.IdEntityDic[id].Card.Id)))
                    sawActiveSecret = true;
            }
            Check(sawActiveSecret, "Mystery Winner can Discover already-active Secrets to hand");
        }

        // BoardRotationRules clears Rush tracking on full-board rotation and avoids duplicate RushMinions entries.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var o = g.Player2;
            for (int i = 0; i < 7; i++)
            {
                var filler = Summon(o, "CS2_182");
                filler[GameTag.DORMANT] = 1;
            }
            var rush = Summon(p, "CS2_182");
            rush.IsRush = true;
            rush.IsExhausted = false;
            rush.AttackableByRush = true;
            g.RushMinions.Add(rush.Id);
            g.RushMinions.Add(rush.Id);
            BoardRotationRules.SwitchSides(new System.Collections.Generic.List<(Minion, int)> { (rush, 0) }, p.Hero);
            Check(rush.Zone == o.GraveyardZone && !rush.AttackableByRush && !g.RushMinions.Contains(rush.Id),
                "Rotating Rush minion into a full board clears AttackableByRush and all RushMinions entries");

            var gd = NewGame(CardClass.WARRIOR);
            var pd = gd.Player1;
            var od = gd.Player2;
            var r2 = Summon(od, "CS2_182");
            r2.IsRush = true;
            gd.RushMinions.Add(r2.Id);
            gd.RushMinions.Add(r2.Id);
            BoardRotationRules.SwitchSides(new System.Collections.Generic.List<(Minion, int)> { (r2, 0) }, pd.Hero);
            Check(gd.RushMinions.Count(id => id == r2.Id) == 1,
                "Rotating Rush minion to active player keeps a single RushMinions entry");
        }

        // Sayge (DMF_109) uses CombatRules.SecretTriggeredCount even if the graveyard changed.
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "EX1_287"));
            Play(g, AddToHand(p, "EX1_294"));
            Core2026Proof.End(g);
            o.UsedMana = 0;
            Play(g, AddToHand(o, "CS2_029"), p.Hero);
            o.UsedMana = 0;
            Play(g, AddToHand(o, "CS2_182"));
            Core2026Proof.End(g);
            Check(p[CombatRules.SecretTriggeredCount] == 2, "Two triggered Secrets recorded on SecretTriggeredCount");
            foreach (var secret in p.GraveyardZone.Where(x => x.Card.IsSecret).ToArray())
                p.GraveyardZone.Remove(secret);
            int handBefore = p.HandZone.Count;
            Play(g, AddToHand(p, "DMF_109"));
            Check(p.HandZone.Count == handBefore + 3,
                $"Sayge draws using SecretTriggeredCount even if graveyard changed (expected +3, got +{p.HandZone.Count - handBefore})");
        }

        // Devouring Hunger (DMF_004t5) clamps large sums without OverflowException.
        {
            var g = NewGame(CardClass.MAGE, history: true);
            var p = g.Player1;
            var yogg = Summon(p, "DMF_004");
            var big1 = Summon(g.Player2, "CS2_182");
            var big2 = Summon(g.Player2, "CS2_182");
            big1.AttackDamage = 1_500_000_000; big1.BaseHealth = 1_500_000_000;
            big2.AttackDamage = 1_500_000_000; big2.BaseHealth = 1_500_000_000;
            var hunger = (Spell)Entity.FromCard(p, Cards.FromId("DMF_004t5"), new EntityData
            {
                [GameTag.CREATOR] = yogg.Id, [GameTag.DISPLAYED_CREATOR] = yogg.Id
            });
            Generic.CastAutomaticSpell(p, g, hunger, null, 0);
            Check(big1.IsDead && big2.IsDead && yogg.AttackDamage > 0 && yogg.BaseHealth > 0,
                "Devouring Hunger clamps large minion stat sums without throwing OverflowException");
        }

        // Codex round-2 #1: Rinling's Rifle (DMF_088) queues via AfterAttackRules (final durability + forced hero attack).
        {
            var g = NewGame(CardClass.HUNTER, seed: 5);
            var p = g.Player1;
            var rifle = (Weapon)AddToHand(p, "DMF_088");
            Play(g, rifle);
            rifle.Durability = 1;
            Check(g.Process(SabberStoneCore.Tasks.PlayerTasks.HeroAttackTask.Any(p, g.Player2.Hero)),
                "Rinling's Rifle swings on final durability");
            Check(p.Choice != null && p.Choice.Choices.Count > 0,
                "Rinling's Rifle discovers Secret even after breaking on final durability");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(p.SecretZone.Count == 1, "Rinling's Rifle casts chosen Secret after breaking");

            var gf = NewGame(CardClass.HUNTER, seed: 5);
            var pf = gf.Player1;
            Play(gf, AddToHand(pf, "DMF_088"));
            Check(Generic.AttackBlock(pf, pf.Hero, gf.Player2.Hero, true, false),
                "Rinling's Rifle accepts forced hero attack");
            AfterAttackRules.Flush(gf);
            Check(pf.Choice != null && pf.Choice.Choices.Count > 0,
                "Rinling's Rifle queues Secret Discover cleanly after forced hero attack");
        }

        // Codex round-2 #3: Malevolent Strike (DMF_518) tracks new non-original deck cards dynamically during masked simulation.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            var strike = AddToHand(p, "DMF_518");
            g.DeathProcessingAndAuraUpdate();
            Check(strike.Cost == 5, "Malevolent Strike starts at 5 mana");
            var masked = FairBotState.Create(g, p.PlayerId, 91, DeckStyle.Control);
            var mg = masked.FingerprintGame;
            var mp = mg.Player1;
            var ms = mp.HandZone.Single(x => x.Card.Id == "DMF_518");
            Check(ms.Cost == 5, "Masked Malevolent Strike starts at 5 mana");
            Play(mg, AddToHand(mp, "LOOT_026")); // Fal'dorei Strider shuffles 3 spiders into deck.
            mg.DeathProcessingAndAuraUpdate();
            Check(ms.Cost == 2, $"Masked Malevolent Strike drops from 5 to 2 after Fal'dorei Strider (got {ms.Cost})");
        }

        // Codex round-2 #4: Felsaber (YOP_002) and Deathmatch Pavilion (DMF_706) recognize forced hero attacks.
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var felsaber = Summon(p, "YOP_002");
            Play(g, AddToHand(p, "CS2_106")); // Fiery War Axe
            Check(Generic.AttackBlock(p, p.Hero, g.Player2.Hero, true, false), "Forced hero attack succeeds");
            Check(p.Hero.NumAttacksThisTurn == 0 && !felsaber.CantAttack,
                "Felsaber unlocks attacking after a forced hero attack");
            Play(g, AddToHand(p, "DMF_706"));
            Check(p.BoardZone.Count(m => m.Card.Id == "DMF_706t") == 2,
                "Deathmatch Pavilion summons 2 Duelists after a forced hero attack");
        }

        // Codex round-2 #5: Jewel of N'Zoth (DMF_084) uses recorded death state (excludes silenced, includes granted Deathrattle).
        {
            var g = NewGame(CardClass.HUNTER);
            var p = g.Player1;
            var silenced = Summon(p, "EX1_096"); // Loot Hoarder (printed DR)
            silenced.Silence();
            Core2026Proof.Kill(g, silenced);
            var granted = Summon(p, "CS2_182"); // Chillwind Yeti (no printed DR)
            Generic.AddEnchantmentBlock(g, Cards.FromId("EX1_158e"), p.Hero, granted); // Soul of the Forest DR
            Core2026Proof.Kill(g, granted);
            Play(g, AddToHand(p, "DMF_084"));
            Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1
                && p.BoardZone.Count(m => m.Card.Id == "EX1_096") == 0,
                "Jewel of N'Zoth resurrects granted Deathrattle and skips silenced printed Deathrattle");
        }

        // Codex round-2 #6: Grand Empress Shek'zara (DMF_516) records Discover fact and does not match Unknown deck slots.
        {
            var g = NewGame(CardClass.ROGUE, seed: 3, deck: Deck("CS2_182", "CS2_120"));
            var p = g.Player1;
            Play(g, AddToHand(p, "DMF_516"));
            Check(p.Choice != null, "Shek'zara opens Discover");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(g.HistoryFacts.Query.Discoveries().Any(), "Shek'zara records Discover history");

            var gm = NewGame(CardClass.ROGUE, seed: 3);
            var pm = gm.Player1;
            AddToHand(pm, "DMF_516");
            var masked = FairBotState.Create(gm, pm.PlayerId, 17, DeckStyle.Control);
            var mg = masked.FingerprintGame;
            var mp = mg.Player1;
            int handBefore = mp.HandZone.Count;
            int deckBefore = mp.DeckZone.Count;
            Play(mg, mp.HandZone.Single(x => x.Card.Id == "DMF_516"));
            Check(mp.Choice != null, "Masked Shek'zara opens Discover");
            var unknownOffer = mp.Choice.Choices.FirstOrDefault(id =>
                mg.IdEntityDic.TryGetValue(id, out var proxy)
                && mg.IdEntityDic.TryGetValue(proxy[SabberStoneCore.Actions.DiscoverRealRules.BoundEntity], out var real)
                && real is Unknown);
            if (unknownOffer != 0)
            {
                PlayerDecisionProof.Answer(mg, unknownOffer);
                Check(mp.HandZone.Count == handBefore && mp.DeckZone.Count == deckBefore - 1,
                    "Masked Shek'zara picking Unknown draws only 1 card instead of every Unknown slot");
            }
        }

        // Codex round-2 #7: Bladed Lady (DMF_226) uses EffectOperator.SET to 1 (ignores discounts and taxes when hero Attack >= 6).
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var p = g.Player1;
            var lady = AddToHand(p, "DMF_226");
            p.Hero.AttackDamage = 6;
            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_113e"), p.Hero, lady); // -2 cost
            g.DeathProcessingAndAuraUpdate();
            Check(lady.Cost == 1, $"Bladed Lady with -2 discount and 6 hero Attack costs 1 (got {lady.Cost})");

            var gt = NewGame(CardClass.DEMONHUNTER);
            var pt = gt.Player1;
            var ladyTax = AddToHand(pt, "DMF_226");
            pt.Hero.AttackDamage = 6;
            SabberStoneCore.Actions.CostRules.AddModifier((Playable)ladyTax, SabberStoneCore.Enchants.EffectOperator.ADD, 2, gt.Turn);
            gt.DeathProcessingAndAuraUpdate();
            Check(ladyTax.Cost == 1, $"Bladed Lady with +2 tax and 6 hero Attack costs 1 (got {ladyTax.Cost})");
        }

        // Codex round-2 #8: Baton (DMF_524) and Whatley (DMF_525) use maximum matching across multi-tribe cards.
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var gb = NewGame(CardClass.WARRIOR, seed);
                var pb = gb.Player1;
                var mech = (Minion)AddToHand(pb, "GVG_085"); // Annoy-o-Tron (Mech)
                var amalgam = (Minion)AddToHand(pb, "DMF_532"); // ALL
                var pirate = (Minion)AddToHand(pb, "CS2_146"); // Southsea Deckhand (Pirate)
                Play(gb, AddToHand(pb, "DMF_524"));
                Check(gb.Process(SabberStoneCore.Tasks.PlayerTasks.HeroAttackTask.Any(pb, gb.Player2.Hero)),
                    "Baton attacks with Annoy-o-Tron + Amalgam + Pirate");
                Check(mech.AttackDamage == mech.Card.ATK + 1
                    && amalgam.AttackDamage == amalgam.Card.ATK + 1
                    && pirate.AttackDamage == pirate.Card.ATK + 1,
                    $"Baton buffs all 3 via maximum matching on seed {seed}");

                var gw = NewGame(CardClass.WARRIOR, seed);
                var pw = gw.Player1;
                foreach (var old in pw.DeckZone.ToArray()) pw.DeckZone.Remove(old);
                Entity.FromCard(pw, Cards.FromId("GVG_085"), zone: pw.DeckZone);
                Entity.FromCard(pw, Cards.FromId("DMF_532"), zone: pw.DeckZone);
                Entity.FromCard(pw, Cards.FromId("CS2_146"), zone: pw.DeckZone);
                Play(gw, AddToHand(pw, "DMF_525"));
                Check(pw.HandZone.Count == 3 && pw.DeckZone.Count == 0,
                    $"Whatley draws all 3 via maximum matching on seed {seed}");
            }
        }

        // Codex round-2 #9: Tent Trasher (DMF_528) counts Draenei minions.
        {
            var g = NewGame(CardClass.WARRIOR);
            var p = g.Player1;
            var trasher = AddToHand(p, "DMF_528");
            g.DeathProcessingAndAuraUpdate();
            int baseCost = trasher.Cost;
            Summon(p, "EX1_382"); // Aldor Peacekeeper (Draenei)
            g.DeathProcessingAndAuraUpdate();
            Check(trasher.Cost == baseCost - 1, $"Tent Trasher discounts for Draenei (expected {baseCost - 1}, got {trasher.Cost})");
        }

        // Codex round-2 #10: Rally! (YOP_009) uses HeraldRules.TierCost and SummonRecordedDeath.
        {
            var g = NewGame(CardClass.SHAMAN);
            var p = g.Player1;
            p[HeraldRules.Progress] = 4;
            var soldier = HeraldProof.Herald(g, p); // 4-cost tier-2 Soldier
            Check(soldier != null && HeraldRules.TierCost(soldier) == 4, "Herald Soldier has TierCost 4");
            Core2026Proof.Kill(g, soldier);
            var twoDrop = Summon(p, "CS2_120");
            var threeDrop = Summon(p, "CS2_125");
            Core2026Proof.Kill(g, twoDrop);
            Core2026Proof.Kill(g, threeDrop);
            Play(g, AddToHand(p, "YOP_009"));
            Check(p.BoardZone.Count(m => m.Card.Id == soldier.Card.Id) == 0
                && p.BoardZone.Count(m => m.Card.Id == "CS2_120") == 1
                && p.BoardZone.Count(m => m.Card.Id == "CS2_125") == 1,
                "Rally! excludes 4-cost Herald Soldier from 1-cost resurrection slot");
        }

        // Codex round-3 #1: Shenanigans (YOP_017) turning a Summoned-When-Drawn minion into a Banana keeps IdEntityDic consistent.
        {
            var g = NewGame(CardClass.ROGUE, seed: 7);
            var p = g.Player1;
            var o = g.Player2;
            Core2026Proof.End(g);
            Play(g, AddToHand(o, "YOP_017")); // Shenanigans on opponent's turn
            Core2026Proof.End(g); // Turn switches back to p; turn-start draw is draw #1!
            var illusion = Entity.FromCard(p, Cards.FromId("EDR_260t"), zone: p.DeckZone); // Summoned When Drawn minion
            int illusionId = illusion.Id;
            var drawn = Generic.Draw(p, illusion);
            Check(o.SecretZone.Count == 0
                && drawn is Spell && drawn.Card.Id == "DMF_065t"
                && g.IdEntityDic[illusionId] is Spell && g.IdEntityDic[illusionId].Card.Id == "DMF_065t"
                && p.HandZone.Contains(drawn)
                && !p.BoardZone.Any(m => m.Card.Id == "EDR_260t"),
                "Shenanigans transforms Summoned-When-Drawn minion into Banana without summoning retired body");
        }

        // Codex round-3 #2: BoardRotationRules flushes aura removal before reassigning controller (Fandral Staghelm).
        {
            var g = NewGame(CardClass.DRUID);
            var p = g.Player1;
            var o = g.Player2;
            var fandral = Summon(p, "OG_044");
            g.DeathProcessingAndAuraUpdate();
            Check(p[GameTag.CHOOSE_BOTH] == 1 && o[GameTag.CHOOSE_BOTH] == 0, "Fandral grants CHOOSE_BOTH to owner");
            BoardRotationRules.SwitchSides(new System.Collections.Generic.List<(Minion, int)> { (fandral, 0) }, o.Hero);
            Check(p[GameTag.CHOOSE_BOTH] == 0 && o[GameTag.CHOOSE_BOTH] == 1,
                "Rotating Fandral moves CHOOSE_BOTH cleanly from previous controller to new controller");
        }

        // Codex round-3 #3: Shek'zara (DMF_516) captures selected card identity before Shenanigans (YOP_017) can transform the drawn copy.
        {
            var g = NewGame(CardClass.ROGUE, seed: 3);
            var p = g.Player1;
            var o = g.Player2;
            foreach (var old in p.DeckZone.ToArray()) p.DeckZone.Remove(old);
            Entity.FromCard(p, Cards.FromId("CS2_029"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("CS2_029"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("CS2_029"), zone: p.DeckZone);
            Core2026Proof.End(g);
            Play(g, AddToHand(o, "YOP_017")); // Shenanigans on opponent's turn
            Core2026Proof.End(g); // Turn-start draw already consumed draw #1 of turn (or draws 1 of the 3 Fireballs; let's re-add 3rd Fireball if drawn)
            while (p.DeckZone.Count < 3) Entity.FromCard(p, Cards.FromId("CS2_029"), zone: p.DeckZone);
            int beforeFireballs = p.HandZone.Count(x => x.Card.Id == "CS2_029");
            Play(g, AddToHand(p, "DMF_516"));
            Check(p.Choice != null, "Shek'zara opens Discover against Shenanigans");
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            Check(o.SecretZone.Count == 0
                && p.HandZone.Any(x => x.Card.Id == "DMF_065t")
                && p.HandZone.Count(x => x.Card.Id == "CS2_029") == beforeFireballs + 2
                && p.DeckZone.Count == 0,
                "Shek'zara still draws remaining copies after Shenanigans turns first drawn copy into a Banana");
        }

        // Codex round-3 #4: Bounced Sweet Tooth (DMF_517) keeps upgraded printed Stealth after Corrupting to DMF_517a.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            var sweet = Summon(p, "DMF_517");
            Play(g, AddToHand(p, "EX1_144"), sweet); // Shadowstep bounces Sweet Tooth (calls Minion.Reset)
            Check(sweet.Zone == p.HandZone, "Sweet Tooth bounced back to hand");
            p.UsedMana = 0;
            Play(g, AddToHand(p, "CS2_182")); // 4-cost card corrupts Sweet Tooth (2) -> DMF_517a (Stealth)
            var upgraded = (Minion)p.HandZone.Single(x => x.Id == sweet.Id);
            Check(upgraded.Card.Id == "DMF_517a" && upgraded.HasStealth,
                "Bounced Sweet Tooth retains printed Stealth after Corrupting into DMF_517a");
        }

        // Codex round-3 #5: Malevolent Strike (DMF_518) root discount handles capped Frost Plague + Loatheb accurately.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            var o = g.Player2;
            var strike = AddToHand(p, "DMF_518");
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            Core2026Proof.End(g);
            Play(g, AddToHand(o, "FP1_030")); // Loatheb (+5 next turn)
            Core2026Proof.End(g); // Back to p's turn; may draw 1 card from deck.
            // Ensure exactly 2 non-original deck cards remain for this assertion.
            foreach (var extra in p.DeckZone.Where(x => !g.HistoryFacts.Query.StartedInDeck(x.Id, p.Id)).ToArray())
                p.DeckZone.Remove(extra);
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            CostRules.GrantFrostTax(p, o.Hero);
            g.DeathProcessingAndAuraUpdate();
            int expected = strike.Cost;
            Check(expected == 9, $"Strike with 2 non-origin, Loatheb (+5), and Frost Plague (+1 capped at 10) costs 9 (got {expected})");
            var masked = FairBotState.Create(g, p.PlayerId, 95, DeckStyle.Control);
            var mg = masked.FingerprintGame;
            var ms = mg.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            mg.AuraUpdate();
            Check(ms.Cost == 9, $"Masked Strike preserves capped root cost 9 (got {ms.Cost})");
            var cloned = mg.CloneExact();
            var cs = cloned.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            cloned.AuraUpdate();
            Check(cs.Cost == 9, $"Cloned masked Strike preserves capped root cost 9 (got {cs.Cost})");
            Play(mg, AddToHand(mg.Player1, "LOOT_026")); // Consumes Frost Plague (+1) and adds +3 non-original spiders (-3): 9 - 1 - 3 = 5.
            mg.DeathProcessingAndAuraUpdate();
            Check(ms.Cost == 5, $"Masked Strike under Loatheb drops to 5 after Fal'dorei Strider consumes Frost Plague (got {ms.Cost})");
        }

        // Codex round-3 #6: Silencing Felsaber (YOP_002) publishes cleared CANT_ATTACK tag change on wire.
        {
            var g = NewGame(CardClass.DEMONHUNTER, history: true);
            var p = g.Player1;
            var felsaber = Summon(p, "YOP_002");
            g.DeathProcessingAndAuraUpdate();
            Check(felsaber.CantAttack && felsaber[GameTag.CANT_ATTACK] == 1, "Felsaber starts unable to attack");
            int cursor = g.PowerHistory.Full.Count;
            felsaber.Silence();
            g.DeathProcessingAndAuraUpdate();
            Check(!felsaber.CantAttack && felsaber[GameTag.CANT_ATTACK] == 0, "Silenced Felsaber can attack");
            var cleared = g.PowerHistory.Full.Skip(cursor).OfType<SabberStoneCore.Kettle.PowerHistoryTagChange>()
                .Any(tc => tc.EntityId == felsaber.Id && tc.Tag == GameTag.CANT_ATTACK && tc.Value == 0);
            Check(cleared, "Silencing Felsaber publishes CANT_ATTACK=0 tag change");
        }

        // Codex round-3 #7: Keywarden Ivory (YOP_018) keeps stored Discover reward for chooser only in FairBotState.
        {
            var g = NewGame(CardClass.MAGE, seed: 5);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "YOP_018"));
            Check(p.Choice != null && p.Choice.Choices.Count > 0, "Keywarden Ivory opens Discover");
            string pickedId = g.IdEntityDic[p.Choice.Choices[0]].Card.Id;
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);

            var chooserView = FairBotState.Create(g, p.PlayerId, 19, DeckStyle.Control);
            var cvg = chooserView.FingerprintGame;
            int cvHand = cvg.Player1.HandZone.Count;
            Play(cvg, AddToHand(cvg.Player1, "GAME_005"));
            Check(cvg.Player1.HandZone.Count == cvHand + 1 && cvg.Player1.HandZone.Any(x => x.Card.Id == pickedId),
                "Keywarden Ivory chooser's FairBotState retains the discovered Spellburst reward");

            var oppView = FairBotState.Create(g, o.PlayerId, 19, DeckStyle.Control);
            var ovg = oppView.FingerprintGame;
            var hiddenPayload = ovg.Player1.SetasideZone.Concat(ovg.Player2.SetasideZone)
                .FirstOrDefault(x => x[SabberStoneCore.Actions.PayloadRules.Key] == 61956);
            Check(hiddenPayload == null || hiddenPayload is Unknown,
                "Opponent FairBotState still masks Keywarden Ivory's stored payload");
        }

        // Codex round-4 #1: Shenanigans (YOP_017) prevents Stage Dive (DMF_526a), Claw Machine (DMF_069), and Free Admission (DMF_113) from buffing retired/replaced minions.
        {
            // Stage Dive (DMF_526a)
            var gs = NewGame(CardClass.WARRIOR);
            var ps = gs.Player1;
            var os = gs.Player2;
            foreach (var old in ps.DeckZone.ToArray()) ps.DeckZone.Remove(old);
            Entity.FromCard(ps, Cards.FromId("YOP_031"), zone: ps.DeckZone); // Rush minion
            Entity.FromCard(ps, Cards.FromId("YOP_031"), zone: ps.DeckZone);
            Core2026Proof.End(gs);
            Play(gs, AddToHand(os, "YOP_017")); // Shenanigans
            Core2026Proof.End(gs); // Turn-start draw is draw #1
            while (ps.DeckZone.Count < 1) Entity.FromCard(ps, Cards.FromId("YOP_031"), zone: ps.DeckZone);
            Play(gs, AddToHand(ps, "DMF_526a"));
            var bananaS = ps.HandZone.Single(x => x.Card.Id == "DMF_065t");
            Check(os.SecretZone.Count == 0 && (bananaS.AppliedEnchantments == null || bananaS.AppliedEnchantments.All(e => e.Card.Id != "DMF_526e")),
                "Stage Dive does not attach DMF_526e to a Shenanigans Banana");

            // Claw Machine (DMF_069)
            var gc = NewGame(CardClass.WARRIOR);
            var pc = gc.Player1;
            var oc = gc.Player2;
            foreach (var old in pc.DeckZone.ToArray()) pc.DeckZone.Remove(old);
            Entity.FromCard(pc, Cards.FromId("CS2_182"), zone: pc.DeckZone);
            Entity.FromCard(pc, Cards.FromId("CS2_182"), zone: pc.DeckZone);
            var claw = Summon(pc, "DMF_069");
            Core2026Proof.End(gc);
            Play(gc, AddToHand(oc, "YOP_017"));
            Core2026Proof.End(gc);
            while (pc.DeckZone.Count < 1) Entity.FromCard(pc, Cards.FromId("CS2_182"), zone: pc.DeckZone);
            Core2026Proof.Kill(gc, claw);
            var bananaC = pc.HandZone.Single(x => x.Card.Id == "DMF_065t");
            Check(oc.SecretZone.Count == 0 && (bananaC.AppliedEnchantments == null || bananaC.AppliedEnchantments.All(e => e.Card.Id != "DMF_069e")),
                "Claw Machine does not attach DMF_069e to a Shenanigans Banana");

            // Free Admission (DMF_113)
            var gf = NewGame(CardClass.WARLOCK);
            var pf = gf.Player1;
            var of = gf.Player2;
            foreach (var old in pf.DeckZone.ToArray()) pf.DeckZone.Remove(old);
            Entity.FromCard(pf, Cards.FromId("CS2_065"), zone: pf.DeckZone); // Demon
            Entity.FromCard(pf, Cards.FromId("CS2_065"), zone: pf.DeckZone);
            Core2026Proof.End(gf);
            Play(gf, AddToHand(of, "YOP_017"));
            Core2026Proof.End(gf); // Draw #1 happens on turn start
            while (pf.DeckZone.Count < 2) Entity.FromCard(pf, Cards.FromId("CS2_065"), zone: pf.DeckZone);
            Play(gf, AddToHand(pf, "DMF_113")); // Draws #2 (becomes Banana) and #3 (Demon)
            Check(of.SecretZone.Count == 0
                && pf.HandZone.Any(x => x.Card.Id == "DMF_065t")
                && pf.HandZone.All(x => x.AppliedEnchantments == null || x.AppliedEnchantments.All(e => e.Card.Id != "DMF_113e")),
                "Free Admission does not discount when Shenanigans turns a drawn Demon into a Banana");
        }

        // Codex round-4 #2: BoardRotationRules preserves awakened Dormant state (Imprisoned Phoenix YOP_021).
        {
            var g = NewGame(CardClass.MAGE);
            var p = g.Player1;
            var o = g.Player2;
            var phoenix = (Minion)AddToHand(p, "YOP_021");
            Play(g, phoenix);
            Check(phoenix.IsDormant, "Imprisoned Phoenix enters play Dormant");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(!phoenix.IsDormant, "Imprisoned Phoenix awakens after 2 turns");
            BoardRotationRules.SwitchSides(new System.Collections.Generic.List<(Minion, int)> { (phoenix, 0) }, o.Hero);
            Check(phoenix.Controller == o && !phoenix.IsDormant,
                "Rotating awakened Imprisoned Phoenix keeps it awake instead of re-entering Dormant sleep");
        }

        // Codex round-4 #3: Malevolent Strike (DMF_518) drops impossible discount when the last deck card is removed.
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            foreach (var old in p.DeckZone.ToArray()) p.DeckZone.Remove(old);
            Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone); // 1 generated card
            var strike = AddToHand(p, "DMF_518");
            g.DeathProcessingAndAuraUpdate();
            Check(strike.Cost == 4, $"Strike with 1 generated card in deck costs 4 (got {strike.Cost})");
            var masked = FairBotState.Create(g, p.PlayerId, 97, DeckStyle.Control);
            var mg = masked.FingerprintGame;
            var ms = mg.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            Check(ms.Cost == 4, $"Masked Strike starts at 4 (got {ms.Cost})");
            Generic.Draw(mg.Player1);
            mg.DeathProcessingAndAuraUpdate();
            Check(mg.Player1.DeckZone.Count == 0 && ms.Cost == 5,
                $"Masked Strike returns to 5 when last deck card is drawn (got {ms.Cost})");
        }

        // Codex round-4 #4: Keywarden Ivory (YOP_018) keeps chooser knowledge even if the discovered spell returns to deck.
        {
            var g = NewGame(CardClass.MAGE, seed: 5);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "YOP_018"));
            string pickedId = g.IdEntityDic[p.Choice.Choices[0]].Card.Id;
            PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
            var pickedEntity = p.HandZone.Last(x => x.Card.Id == pickedId);
            int pickedEntityId = pickedEntity.Id;
            p.HandZone.Remove(pickedEntity);
            Generic.ShuffleIntoDeck(p, p.Hero, pickedEntity);
            Check(!p.HandZone.Any(x => x.Id == pickedEntityId), "Discovered spell removed from hand before Spellburst");
            var chooserView = FairBotState.Create(g, p.PlayerId, 23, DeckStyle.Control);
            var cvg = chooserView.FingerprintGame;
            int cvHand = cvg.Player1.HandZone.Count;
            Play(cvg, AddToHand(cvg.Player1, "GAME_005"));
            Check(cvg.Player1.HandZone.Count == cvHand + 1
                && cvg.Player1.HandZone.Any(x => x.Id != pickedEntityId && x.Card.Id == pickedId),
                "Keywarden Ivory chooser's FairBotState creates distinct reward copy after spell returns to deck");
            var oppView = FairBotState.Create(g, o.PlayerId, 23, DeckStyle.Control);
            var ovg = oppView.FingerprintGame;
            var hiddenPayload = ovg.Player1.SetasideZone.Concat(ovg.Player2.SetasideZone)
                .FirstOrDefault(x => x[SabberStoneCore.Actions.PayloadRules.Key] == 61956);
            Check(hiddenPayload == null || hiddenPayload is Unknown,
                "Opponent FairBotState still masks Keywarden Ivory reward after return to deck");
        }

        // Codex round-4 #5: Acrobatics (DMF_249e) & Stiltstepper (DMF_229e2) redact private draw IDs in opponent FairBotState.
        {
            var g = NewGame(CardClass.DEMONHUNTER, seed: 11);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "DMF_249")); // Acrobatics draws 2
            Play(g, AddToHand(p, "DMF_229")); // Stiltstepper draws 1
            var oppView = FairBotState.Create(g, o.PlayerId, 29, DeckStyle.Control);
            var ovg = oppView.FingerprintGame;
            var oppMarkers = (ovg.Player1.AppliedEnchantments ?? Enumerable.Empty<Enchantment>())
                .Concat(ovg.Player2.AppliedEnchantments ?? Enumerable.Empty<Enchantment>())
                .Where(e => e.Card.Id == "DMF_249e" || e.Card.Id == "DMF_229e2").ToArray();
            Check(oppMarkers.Length == 2
                && oppMarkers.All(e => e[SabberStoneCore.Actions.PayloadRules.Link] == 0
                    && e[SabberStoneCore.Actions.PayloadRules.Value] == 0),
                "Opponent FairBotState redacts private draw IDs on Acrobatics and Stiltstepper markers");
            var ownView = FairBotState.Create(g, p.PlayerId, 29, DeckStyle.Control);
            var pvg = ownView.FingerprintGame;
            var ownMarkers = pvg.Player1.AppliedEnchantments.Where(e => e.Card.Id == "DMF_249e" || e.Card.Id == "DMF_229e2").ToArray();
            Check(ownMarkers.Length == 2
                && ownMarkers.All(e => e[SabberStoneCore.Actions.PayloadRules.Link] != 0),
                "Owner FairBotState keeps Acrobatics and Stiltstepper draw links");
        }

        // Codex round-5 #1: Expendable Performers (DMF_224) + Khadgar (DAL_575) does not throw ZoneException and tracks actual wave-1 tokens.
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var p = g.Player1;
            Summon(p, "DAL_575"); // Khadgar
            Play(g, AddToHand(p, "DMF_224"));
            Check(p.BoardZone.Count == 7, $"Expendable Performers + Khadgar fills board without throwing (got {p.BoardZone.Count})");
            var group = p.AppliedEnchantments.Single(e => e.Card.Id == "DMF_224e");
            var wave1 = p.BoardZone.Where(m => m[GameTag.CREATOR] == group.Id).ToArray();
            Check(wave1.Length == 6 && group[GameTag.TAG_SCRIPT_DATA_NUM_1] == 6,
                $"Wave-1 tracker matches all 6 live tokens including Khadgar copies (got {wave1.Length} tokens, counter {group[GameTag.TAG_SCRIPT_DATA_NUM_1]})");
            foreach (var tok in wave1) tok.TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(p.BoardZone.Count(m => m.Card.Id == "BT_036t") == 6,
                "Killing all 6 wave-1 tokens with Khadgar triggers the second wave");
        }

        // Codex round-5 #2 + round-6 #6: Transmogrifier (DRG_092) + Shenanigans (YOP_017) resolve against live entity in both trigger orders.
        foreach (bool transmogrifierFirst in new[] { true, false })
        {
            var g = NewGame(CardClass.ROGUE, seed: 7);
            var p = g.Player1;
            var o = g.Player2;
            if (transmogrifierFirst)
            {
                Summon(p, "DRG_092"); // Transmogrifier registered first -> Shenanigans runs second -> Banana
                Core2026Proof.End(g);
                Play(g, AddToHand(o, "YOP_017")); // Shenanigans
                Core2026Proof.End(g);
            }
            else
            {
                Core2026Proof.End(g);
                Play(g, AddToHand(o, "YOP_017")); // Shenanigans registered first -> Transmogrifier runs second -> Legendary minion
                Core2026Proof.End(g);
                Summon(p, "DRG_092");
            }
            var spell = Entity.FromCard(p, Cards.FromId("CS2_029"), zone: p.DeckZone);
            int drawId = spell.Id;
            var drawn = Generic.Draw(p, spell);
            var live = g.IdEntityDic[drawId];
            Check(ReferenceEquals(drawn, live) && p.HandZone.Any(x => ReferenceEquals(x, live)) && o.SecretZone.Count == 0,
                $"Transmogrifier + Shenanigans (transmogrifierFirst={transmogrifierFirst}) leave live entity consistent and consume Secret");
            if (transmogrifierFirst)
                Check(live.Card.Id == "DMF_065t", $"Transmogrifier-first ends as Banana (got {live.Card.Id})");
            else
                Check(live is Minion && live.Card.Rarity == Rarity.LEGENDARY,
                    $"Shenanigans-first ends as Legendary minion (got {live.Card.Id})");
        }

        // Codex round-5 #3: Living Seed (BAR_536) does not discount a Shenanigans Banana (DMF_065t).
        {
            var g = NewGame(CardClass.DRUID);
            var p = g.Player1;
            var o = g.Player2;
            foreach (var old in p.DeckZone.ToArray()) p.DeckZone.Remove(old);
            Entity.FromCard(p, Cards.FromId("CS2_120"), zone: p.DeckZone); // Beast
            Entity.FromCard(p, Cards.FromId("CS2_120"), zone: p.DeckZone);
            Core2026Proof.End(g);
            Play(g, AddToHand(o, "YOP_017")); // Shenanigans
            Core2026Proof.End(g); // Turn-start draw #1
            while (p.DeckZone.Count < 1) Entity.FromCard(p, Cards.FromId("CS2_120"), zone: p.DeckZone);
            Play(g, AddToHand(p, "BAR_536")); // Living Seed (Rank 1)
            var banana = p.HandZone.Single(x => x.Card.Id == "DMF_065t");
            Check(o.SecretZone.Count == 0 && (banana.AppliedEnchantments == null || banana.AppliedEnchantments.All(e => !e.Card.Id.StartsWith("BAR_536"))),
                "Living Seed does not discount a Shenanigans Banana");
        }

        // Codex round-5 #4 + round-6 #4: Malevolent Strike (DMF_518) marks all observable surplus foreign slots regardless of draw order.
        foreach (bool drawLowestFirst in new[] { true, false })
        {
            var g = NewGame(CardClass.ROGUE);
            var p = g.Player1;
            foreach (var old in p.DeckZone.ToArray()) p.DeckZone.Remove(old);
            for (int i = 0; i < 6; i++)
                Entity.FromCard(p, Cards.FromId("GAME_005"), zone: p.DeckZone);
            var strike = AddToHand(p, "DMF_518");
            g.DeathProcessingAndAuraUpdate();
            Check(strike.Cost == 0, $"Strike with 6 non-original deck cards costs 0 (got {strike.Cost})");
            var masked = FairBotState.Create(g, p.PlayerId, 99, DeckStyle.Control);
            var mg = masked.FingerprintGame;
            var ms = mg.Player1.HandZone.Single(x => x.Card.Id == "DMF_518");
            int foreignCount = mg.Player1.DeckZone.Count(x => !mg.HistoryFacts.Query.StartedInDeck(x.Id, mg.Player1.Id));
            Check(foreignCount == 6 && ms.Cost == 0,
                $"Masked Strike marks all 6 observable foreign slots and costs 0 (foreign={foreignCount}, cost={ms.Cost})");
            var ordered = (drawLowestFirst
                ? mg.Player1.DeckZone.OrderBy(x => x.Id)
                : mg.Player1.DeckZone.OrderByDescending(x => x.Id)).ToArray();
            Generic.Draw(mg.Player1, ordered[0]);
            mg.DeathProcessingAndAuraUpdate();
            Check(mg.Player1.DeckZone.Count == 5 && ms.Cost == 0,
                $"Masked Strike (drawLowestFirst={drawLowestFirst}) at 5 non-original cards stays 0 (got {ms.Cost})");
            Generic.Draw(mg.Player1, ordered[1]);
            mg.DeathProcessingAndAuraUpdate();
            Check(mg.Player1.DeckZone.Count == 4 && ms.Cost == 1,
                $"Masked Strike (drawLowestFirst={drawLowestFirst}) at 4 non-original cards rises to 1 (got {ms.Cost})");
        }

        // Codex round-5 #5: Acrobatics (DMF_249e) remaps tracked card returned to deck in !exact FairBotState.
        {
            var g = NewGame(CardClass.DEMONHUNTER, seed: 13);
            var p = g.Player1;
            Play(g, AddToHand(p, "DMF_249")); // Draws 2 cards
            var first = p.HandZone[0];
            var second = p.HandZone[1];
            int oldFirstId = first.Id;
            p.HandZone.Remove(first);
            p.DeckZone.Add(first);
            var ownView = FairBotState.Create(g, p.PlayerId, 31, DeckStyle.Control);
            var pvg = ownView.FingerprintGame;
            var marker = pvg.Player1.AppliedEnchantments.Single(e => e.Card.Id == "DMF_249e");
            int link = marker[SabberStoneCore.Actions.PayloadRules.Link];
            int val = marker[SabberStoneCore.Actions.PayloadRules.Value];
            int other = link == second.Id ? val : link;
            Check(other > 0 && pvg.Player1.DeckZone.Any(d => d.Id == other),
                $"Acrobatics marker remaps returned-to-deck card ID in !exact FairBotState (old={oldFirstId}, other={other}, second={second.Id}, link={link}, val={val})");
            int beforePlay = pvg.Player1.HandZone.Count;
            Play(pvg, pvg.Player1.HandZone.Single(x => x.Id == second.Id));
            Check(pvg.Player1.HandZone.Count == beforePlay - 1,
                "Playing only the remaining hand card does not falsely trigger Acrobatics");
        }

        // Codex round-6 #1: Arbor Up (YOP_026) still buffs minions on a 6- or 7-minion board.
        foreach (int startCount in new[] { 6, 7 })
        {
            var g = NewGame(CardClass.DRUID);
            var p = g.Player1;
            for (int i = 0; i < startCount; i++) Summon(p, "CS2_231"); // 1/1 Wisp
            Play(g, AddToHand(p, "YOP_026"));
            int expectedBoard = 7;
            Check(p.BoardZone.Count == expectedBoard,
                $"Arbor Up on {startCount}-minion board fills to {expectedBoard} (got {p.BoardZone.Count})");
            Check(p.BoardZone.All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "YOP_026e") == true),
                $"Arbor Up on {startCount}-minion board buffs every minion including summoned Treant");
        }

        // Codex round-6 #2: Corrupted Faire Arborist (DMF_061t) still draws when played onto the 7th board slot.
        {
            var g = NewGame(CardClass.DRUID);
            var p = g.Player1;
            for (int i = 0; i < 6; i++) Summon(p, "CS2_231");
            int handBefore = p.HandZone.Count;
            Play(g, AddToHand(p, "DMF_061t"));
            Check(p.BoardZone.Count == 7 && p.HandZone.Count == handBefore + 1,
                $"Corrupted Faire Arborist on 7th slot still draws 1 (board={p.BoardZone.Count}, hand={p.HandZone.Count} vs {handBefore + 1})");
        }

        // Codex round-6 #3 + round-7 #1: Later copies (Generic.Copy and Faceless Manipulator) of an Expendable Performers (DMF_224) token do not decrement the wave-1 counter.
        foreach (bool preserveState in new[] { false, true })
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var p = g.Player1;
            for (int i = 0; i < 5; i++) Summon(p, "CS2_231");
            Play(g, AddToHand(p, "DMF_224")); // 2 wave-1 Illidari tokens
            var group = p.AppliedEnchantments.Single(e => e.Card.Id == "DMF_224e");
            var wave1 = p.BoardZone.Where(m => group[(GameTag)(0x62000000 + m.Id)] != 0).ToArray();
            Check(wave1.Length == 2 && group[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
                $"Expendable Performers tracked 2 wave-1 tokens on group (got {wave1.Length}, count={group[GameTag.TAG_SCRIPT_DATA_NUM_1]})");
            // Free 1 slot, copy a wave-1 token, kill the copy: counter must stay at 1 (only original #1 died).
            wave1[0].TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(group[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "Killing first wave-1 token drops counter to 1");
            var copy = (Minion)Generic.Copy(p, p.Hero, wave1[1], Zone.PLAY, preserveBoardMinionState: preserveState);
            Check(group[(GameTag)(0x62000000 + copy.Id)] == 0,
                $"Generic.Copy (preserveState={preserveState}) is not registered in wave-1 group");
            copy.TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(group[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && p.AppliedEnchantments.Contains(group),
                $"Killing copied token (preserveState={preserveState}) does not decrement wave-1 counter or fire wave 2");
            wave1[1].TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(!p.AppliedEnchantments.Contains(group) && p.BoardZone.Count(m => m.Card.Id == "BT_036t") == 2,
                $"Killing final original wave-1 token (preserveState={preserveState}) triggers wave 2");
        }
        {
            var g = NewGame(CardClass.DEMONHUNTER);
            var p = g.Player1;
            for (int i = 0; i < 5; i++) Summon(p, "CS2_231");
            Play(g, AddToHand(p, "DMF_224")); // 2 wave-1 Illidari tokens
            var group = p.AppliedEnchantments.Single(e => e.Card.Id == "DMF_224e");
            var wave1 = p.BoardZone.Where(m => group[(GameTag)(0x62000000 + m.Id)] != 0).ToArray();
            wave1[0].TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            p.UsedMana = 0;
            var faceless = AddToHand(p, "EX1_564"); // Faceless Manipulator
            Play(g, faceless, target: wave1[1]);
            var transformed = p.BoardZone.First(m => m.Id != wave1[1].Id && m.Card.Id == "BT_036t");
            Check(group[(GameTag)(0x62000000 + transformed.Id)] == 0,
                "Faceless Manipulator transform-copy is not registered in wave-1 group");
            transformed.TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(group[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && p.AppliedEnchantments.Contains(group),
                "Killing Faceless copy of Performers token does not decrement wave-1 counter or fire wave 2");
            wave1[1].TakeDamage(p.Hero, 10);
            g.DeathProcessingAndAuraUpdate();
            Check(!p.AppliedEnchantments.Contains(group) && p.BoardZone.Count(m => m.Card.Id == "BT_036t") == 2,
                "Killing remaining original Performers token triggers wave 2 after Faceless copy died");
        }

        // Codex round-6 #5: Deck of Lunacy (DMF_108) updates OwnDeckLedger Track() and FairBotState sampling.
        {
            var deck = Enumerable.Repeat("CS2_231", 6)
                .Concat(new[] { "CS2_029", "CS2_029", "CS2_029", "CS2_024", "CS2_182", "CS2_182" })
                .Concat(Enumerable.Repeat("CS2_231", 6))
                .Select(Cards.FromId).ToList();
            var g = NewGame(CardClass.MAGE, seed: 19, deck: deck);
            var p = g.Player1;
            var opts = new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true };
            // Observe pre-Lunacy state.
            var beforeLedger = OwnDeckLedger.Observe(g, p, null, shared: false);
            var beforeTrack = beforeLedger.Track(g, p);
            Check(beforeTrack.Known.GetValueOrDefault("CS2_029") == 3
                && beforeTrack.Known.GetValueOrDefault("CS2_024") == 1
                && beforeTrack.Known.GetValueOrDefault("CS2_182") == 2,
                "Pre-Lunacy OwnDeckLedger knows initial spells and minions");

            // Counterspelled DMF_108 must NOT erase known spells.
            var cs = AddToHand(g.Player2, "EX1_287");
            Core2026Proof.End(g); Play(g, cs); Core2026Proof.End(g);
            Play(g, AddToHand(p, "DMF_108"));
            Check(g.Player2.SecretZone.Count == 0, "Counterspell actually triggered on Deck of Lunacy");
            var afterCounterLedger = OwnDeckLedger.Observe(g, p, beforeLedger, shared: false);
            var afterCounter = afterCounterLedger.Track(g, p);
            Check(afterCounter.Known.GetValueOrDefault("CS2_029") == 3 && afterCounter.Known.GetValueOrDefault("CS2_024") == 1,
                "Counterspelled Deck of Lunacy preserves known spells in OwnDeckLedger");

            // Completed DMF_108 transforms spells in place into unknown +3-cost spells while keeping minions known.
            int remainingMinions = p.DeckZone.Count(x => x.Card.Type == CardType.MINION);
            int remainingWisps = p.DeckZone.Count(x => x.Card.Id == "CS2_231");
            var lunacy = AddToHand(p, "DMF_108");
            Play(g, lunacy);
            var ledger = OwnDeckLedger.Observe(g, p, null, shared: false);
            var tracked = ledger.Track(g, p);
            Check(!tracked.Known.ContainsKey("CS2_029") && !tracked.Known.ContainsKey("CS2_024")
                && tracked.Known.GetValueOrDefault("CS2_182") == 2
                && tracked.Known.GetValueOrDefault("CS2_231") == remainingWisps
                && tracked.Unknown == 4
                && tracked.Remaining == p.DeckZone.Count,
                $"Deck of Lunacy moves 4 spells from Known to Unknown while keeping {remainingMinions} minions (unknown={tracked.Unknown}, rem={tracked.Remaining})");

            var view = FairBotState.Create(g, p.PlayerId, 41, DeckStyle.Control, opts);
            var pool7 = Cards.RandomPool(g, PoolDestination.Other, controller: p).All
                .Where(c => c.Type == CardType.SPELL && c.Cost == 7).Select(c => c.Id).ToHashSet();
            var pool5 = Cards.RandomPool(g, PoolDestination.Other, controller: p).All
                .Where(c => c.Type == CardType.SPELL && c.Cost == 5).Select(c => c.Id).ToHashSet();
            Check(view.Facts.OwnDeckKnowledge.GetValueOrDefault("CS2_182") == 2
                && view.Facts.OwnDeckKnowledge.GetValueOrDefault("CS2_231") == remainingWisps
                && view.Facts.OwnDeckKnowledge.Values.Sum() == p.DeckZone.Count
                && view.Facts.OwnDeckKnowledge.Keys.All(id => id == "CS2_182" || id == "CS2_231" || pool7.Contains(id) || pool5.Contains(id)),
                "Deck of Lunacy FairBotState samples only +3-cost spells for transformed slots");

            // Twin with mutated hidden deck definitions must produce identical FairBotState fingerprint.
            var twin = g.CloneExact(history: true);
            twin.PowerHistory.Full.AddRange(g.PowerHistory.Full);
            foreach (var d in twin.Player1.DeckZone.Where(x => x.Card.Type == CardType.SPELL)) d.Card = Cards.FromId("CS2_029");
            var twinView = FairBotState.Create(twin, p.PlayerId, 41, DeckStyle.Control, new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true });
            string Sig(FairBotState v) => string.Join(",", v.Facts.OwnDeckKnowledge.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value))
                + "|" + string.Join(",", v.FingerprintGame.Player1.DeckZone.OrderBy(x => x.Id).Select(x => x.Id + ":" + x.Card.Id));
            Check(Sig(view) == Sig(twinView),
                "Deck of Lunacy sampling does not read hidden transformed spell definitions");

            // Drawing one transformed spell consumes a ?lunacy slot without dropping CS2_182.
            var drawnSpell = p.DeckZone.First(x => x.Card.Type == CardType.SPELL);
            Generic.Draw(p, drawnSpell);
            var afterDraw = OwnDeckLedger.Observe(g, p, ledger, shared: false).Track(g, p);
            Check(afterDraw.Known.GetValueOrDefault("CS2_182") == 2
                && afterDraw.Known.GetValueOrDefault("CS2_231") == remainingWisps
                && afterDraw.Unknown == 3
                && afterDraw.Remaining == p.DeckZone.Count,
                $"Drawing Lunacy-transformed spell consumes a ?lunacy slot (unknown={afterDraw.Unknown}, rem={afterDraw.Remaining})");
        }

        // Codex round-7 #2: Carnival Barker (DMF_237) and Parade Leader (DMF_520) do not buff Dormant summons.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            Summon(p, "DMF_237"); // Carnival Barker
            Play(g, AddToHand(p, "BT_009")); // Imprisoned Sungill (Dormant 1-Health)
            var sungill = p.BoardZone.Single(m => m.Card.Id == "BT_009");
            Check(sungill.AppliedEnchantments == null || sungill.AppliedEnchantments.All(e => e.Card.Id != "DMF_237e"),
                "Carnival Barker does not buff Dormant Imprisoned Sungill");

            var g2 = NewGame(CardClass.DEMONHUNTER);
            var p2 = g2.Player1;
            Summon(p2, "DMF_520"); // Parade Leader
            Play(g2, AddToHand(p2, "BT_156")); // Imprisoned Vilefiend (Dormant Rush)
            var vilefiend = p2.BoardZone.Single(m => m.Card.Id == "BT_156");
            Check(vilefiend.AppliedEnchantments == null || vilefiend.AppliedEnchantments.All(e => e.Card.Id != "DMF_520e"),
                "Parade Leader does not buff Dormant Imprisoned Vilefiend");
        }

        // Codex round-7 #3 & #4: Lunacy + MaterializeOwnDeckTriggers keeps retained costs, and Incanter's Flow shifts Lunacy pool (including repeat Lunacy).
        {
            var deck = Enumerable.Repeat("CS2_231", 5)
                .Concat(new[] { "CS2_029" }) // Fireball (4)
                .Concat(Enumerable.Repeat("CS2_231", 5))
                .Select(Cards.FromId).ToList();
            var g = NewGame(CardClass.MAGE, seed: 23, deck: deck);
            var p = g.Player1;
            Play(g, AddToHand(p, "DMF_108")); // Fireball (4) -> 7-cost spell costing 4
            var matOpts = new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true };
            var matView = FairBotState.Create(g, p.PlayerId, 51, DeckStyle.Control, matOpts);
            var matSpell = matView.FingerprintGame.Player1.DeckZone.Single(x => x.Card.Type == CardType.SPELL);
            Check(matSpell.Card.Cost == 7 && matSpell.Cost == 4,
                $"Materialized Lunacy Fireball rolls 7-cost spell retaining cost 4 (printed={matSpell.Card.Cost}, effective={matSpell.Cost})");
            var drawnMat = Generic.Draw(matView.FingerprintGame.Player1, matSpell);
            Check(drawnMat.Cost == 4, $"Materialized Lunacy spell retains cost 4 after draw (got {drawnMat.Cost})");

            // Incanter's Flow -> Lunacy -> repeat Lunacy: Fireball (4 -> 3) rolls 6-cost spell costing 3 both times.
            var g2 = NewGame(CardClass.MAGE, seed: 29, deck: deck);
            var p2 = g2.Player1;
            Play(g2, AddToHand(p2, "BT_002")); // Incanter's Flow: Fireball 4 -> 3
            p2.UsedMana = 0;
            Play(g2, AddToHand(p2, "DMF_108")); // 3 -> 6-cost spell costing 3
            var flowView = FairBotState.Create(g2, p2.PlayerId, 53, DeckStyle.Control,
                new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });
            var flowSpell = flowView.FingerprintGame.Player1.DeckZone.Single(x => x.Card.Type == CardType.SPELL);
            Check(flowSpell.Card.Cost == 6 && flowSpell.Cost == 3,
                $"Incanter's Flow -> Lunacy rolls 6-cost spell retaining cost 3 (printed={flowSpell.Card.Cost}, effective={flowSpell.Cost})");
            p2.UsedMana = 0;
            Play(g2, AddToHand(p2, "DMF_108")); // Repeat Lunacy stays on effective cost 3 -> 6-cost spell costing 3
            var repeatView = FairBotState.Create(g2, p2.PlayerId, 53, DeckStyle.Control,
                new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true, MaterializeOwnDeckTriggers = true });
            var repeatSpell = repeatView.FingerprintGame.Player1.DeckZone.Single(x => x.Card.Type == CardType.SPELL);
            Check(repeatSpell.Card.Cost == 6 && repeatSpell.Cost == 3,
                $"Repeat Lunacy after Incanter's Flow keeps 6-cost spell retaining cost 3 (printed={repeatSpell.Card.Cost}, effective={repeatSpell.Cost})");
        }

        // Codex round-7 #5: C'Thun, the Shattered (DMF_254) Start of Game replaces C'Thun with its 4 known pieces in OwnDeckLedger.
        {
            var deck = new[] { "DMF_254" }
                .Concat(Enumerable.Repeat("CS2_182", 14))
                .Select(Cards.FromId).ToList();
            var g = new Game(new SabberStoneCore.Config.GameConfig {
                RandomSeed = 37, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
                Logging = false, History = true, FormatType = FormatType.FT_WILD,
                PoolFormat = SabberStoneCore.Config.GenerationFormat.Wild,
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
                Player1Deck = deck, Player2Deck = Deck("CS2_182")
            });
            g.StartGame();
            var p = g.Player1;
            var ledger = OwnDeckLedger.Observe(g, p, null, shared: false);
            var tracked = ledger.Track(g, p);
            string[] pieces = { "DMF_254t3", "DMF_254t4", "DMF_254t5", "DMF_254t7" };
            Check(!tracked.Known.ContainsKey("DMF_254")
                && tracked.Unknown == 0
                && pieces.All(id => tracked.Known.GetValueOrDefault(id) == 1)
                && tracked.Remaining == p.DeckZone.Count,
                $"C'Thun Start of Game tracks 4 pieces with 0 unknown (unknown={tracked.Unknown}, rem={tracked.Remaining})");
            var view = FairBotState.Create(g, p.PlayerId, 61, DeckStyle.Control,
                new FairOptions { RemoveOpponentSecrets = true, TrackOwnDeck = true });
            Check(!view.Facts.OwnDeckKnowledge.ContainsKey("DMF_254")
                && pieces.All(id => view.Facts.OwnDeckKnowledge.GetValueOrDefault(id) == 1)
                && view.Facts.OwnDeckKnowledge.Values.Sum() == p.DeckZone.Count,
                "C'Thun FairBotState knowledge contains 4 pieces and no unassembled C'Thun");
        }

        // Codex round-7 #6: Acrobatics (DMF_249e) and Stiltstepper (DMF_229e2) still reward plays countered by Counterspell.
        {
            var gA = NewGame(CardClass.DEMONHUNTER, seed: 43);
            var pA = gA.Player1;
            var oA = gA.Player2;
            Play(gA, AddToHand(pA, "DMF_249")); // draws 2 cards
            var first = pA.HandZone[0];
            var second = pA.HandZone[1];
            Generic.ChangeEntityBlock(pA, first, Cards.FromId("CS2_029"), true);
            var csA = (Spell)Entity.FromCard(oA, Cards.FromId("EX1_287"), zone: oA.SecretZone);
            csA.Power.Trigger.Activate(csA);
            csA.IsExhausted = false;
            Play(gA, pA.HandZone.Single(x => x.Id == first.Id), target: oA.Hero);
            Check(oA.SecretZone.Count == 0, "Counterspell countered first Acrobatics spell");
            pA.UsedMana = 0;
            int beforeSecond = pA.HandZone.Count;
            Play(gA, pA.HandZone.Single(x => x.Id == second.Id));
            Check(pA.HandZone.Count == beforeSecond - 1 + 2,
                $"Acrobatics still draws 2 after one tracked spell was Counterspelled (hand={pA.HandZone.Count} vs {beforeSecond + 1})");

            var g2 = NewGame(CardClass.DEMONHUNTER, seed: 47);
            var p2 = g2.Player1;
            var o2 = g2.Player2;
            Play(g2, AddToHand(p2, "DMF_229")); // Stiltstepper
            var drawn = p2.HandZone[0];
            Generic.ChangeEntityBlock(p2, drawn, Cards.FromId("CS2_029"), true);
            var csB = (Spell)Entity.FromCard(o2, Cards.FromId("EX1_287"), zone: o2.SecretZone);
            csB.Power.Trigger.Activate(csB);
            csB.IsExhausted = false;
            int atkBefore = p2.Hero.AttackDamage;
            p2.UsedMana = 0;
            Play(g2, p2.HandZone.Single(x => x.Id == drawn.Id), target: o2.Hero);
            Check(o2.SecretZone.Count == 0 && p2.Hero.AttackDamage == atkBefore + 4,
                $"Stiltstepper still grants +4 Attack when tracked spell is Counterspelled (atk={p2.Hero.AttackDamage} vs {atkBefore + 4})");
        }

        // Codex round-7 #7: Cursed Catacombs (TLC_451) + Shenanigans (YOP_017) marks the live Banana as Temporary.
        {
            var g = NewGame(CardClass.WARLOCK, seed: 53);
            var p = g.Player1;
            var o = g.Player2;
            foreach (var old in p.DeckZone.ToArray()) p.DeckZone.Remove(old);
            Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
            Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
            Core2026Proof.End(g);
            Play(g, AddToHand(o, "YOP_017")); // Shenanigans
            Core2026Proof.End(g); // draw #1
            int deckAfterTurnStart = p.DeckZone.Count, drawnAfterTurnStart = p.NumCardsDrawnThisTurn, handAfterTurnStart = p.HandZone.Count;
            if (p.DeckZone.Count == 0) Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
            var catacombs = AddToHand(p, "TLC_451");
            Play(g, catacombs);
            if (p.Choice != null)
            {
                var d = g.GetPendingDecisions().Single();
                Check(g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(d.Id, d.ControllerId, new[] { p.Choice.Choices[0] }), out var err),
                    "Cursed Catacombs pick accepted: " + err);
            }
            var banana = p.HandZone.FirstOrDefault(x => x.Card.Id == "DMF_065t");
            Check(banana != null && o.SecretZone.Count == 0 && SabberStoneCore.Actions.TemporaryRules.IsTemporary(banana),
                "Cursed Catacombs + Shenanigans marks the live Banana as Temporary");
            Core2026Proof.End(g);
            Check(!p.HandZone.Contains(banana), "Temporary Banana from Cursed Catacombs + Shenanigans discards at turn end");
        }

        // Codex round-7 #8: Oh My Yogg! (DMF_236) uses TAG_LAST_KNOWN_COST_IN_HAND for discounted spells.
        {
            var g = NewGame(CardClass.ROGUE, seed: 59);
            var p = g.Player1;
            var o = g.Player2;
            Play(g, AddToHand(p, "EX1_145")); // Preparation (-2 next spell)
            var yogg = (Spell)Entity.FromCard(o, Cards.FromId("DMF_236"), zone: o.SecretZone);
            yogg.Power.Trigger.Activate(yogg);
            yogg.IsExhausted = false;
            var fireball = AddToHand(p, "CS2_029"); // 4-cost spell -> paid at 2
            g.DeathProcessingAndAuraUpdate();
            Check(fireball.Cost == 2, $"Preparation discounts Fireball to 2 (got {fireball.Cost})");
            Play(g, fireball, target: o.Hero);
            var replacement = g.HistoryFacts.Query.Casts()
                .Last(c => c.ControllerId == p.Id && c.CasterKind != HistoryCastKind.Player && c.DefinitionKnown);
            int rolledCost = replacement.Definition.ReadDefinition().Cost;
            Check(o.SecretZone.Count == 0 && rolledCost == 2,
                $"Oh My Yogg! rolls cost-2 spell matching paid cost of Prepared Fireball (got {rolledCost})");
        }
    }
}
