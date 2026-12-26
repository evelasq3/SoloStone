using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// Rare rule cases, one scene each: the same action is taken in the engine and in the simulator, and the two positions
// must agree (as in the rules check). Where the action must not exist, the scene says so.
internal static partial class Scenes
{
    private static Game g;
    private static Controller Me => g.CurrentPlayer;
    private static Controller Foe => g.CurrentPlayer.Opponent;

    private static void New(CardClass first, CardClass second, bool history = false)
    {
        // Two of each of fifteen plain neutral minions.
        var deck = new[] { "CS2_168", "CS2_189", "CS2_172", "CS1_042", "CS2_121", "CS2_120", "CS2_118", "CS2_182",
            "CS2_119", "CS2_200", "CS2_186", "CS2_201", "CS2_127", "CS2_125", "CS2_124" }
            .SelectMany(id => new[] { Named(id), Named(id) }).ToList();
        g = new Game(new GameConfig
        {
            FormatType = FormatType.FT_CLASSIC, PoolFormat = GenerationFormat.Classic,
            Player1HeroClass = first, Player2HeroClass = second, Player1Deck = deck, Player2Deck = deck.ToList(),
            StartPlayer = 1, Shuffle = false, RandomSeed = 5, SkipMulligan = true, History = history, Logging = false,
            EnableCorpses = false,
        });
        g.StartGame();
        foreach (var player in new[] { g.Player1, g.Player2 })
        {
            player.BaseMana = 10;
            player.UsedMana = 0;
            foreach (var card in player.HandZone.ToArray()) player.HandZone.Remove(card);
        }
    }

    private static Card Named(string id) => Cards.FromId("VAN_" + id);

    private static IPlayable Give(string id)
    {
        var card = Entity.FromCard(Me, Named(id));
        Me.HandZone.Add(card);
        return card;
    }

    private static void Top(string id) => Me.DeckZone.Add(Entity.FromCard(Me, Named(id)));

    // The player to act plays a card, with all Mana free.
    private static void Play(string id, ICharacter target = null)
    {
        var card = Give(id);
        Me.UsedMana = 0;
        if (!g.Process(PlayCardTask.Any(Me, card, target))) throw new InvalidOperationException("cannot play " + id);
        Me.UsedMana = 0;
    }

    private static void End()
    {
        if (!g.Process(EndTurnTask.Any(Me))) throw new InvalidOperationException("cannot end the turn");
        Me.UsedMana = 0;
    }

    private static SabberStoneCore.Model.Entities.Minion M(Controller player, string id)
        => player.BoardZone.First(m => m.Card.Id == "VAN_" + id);

    private static Func<PlayerTask, bool> Cast(string id, Func<ICharacter> target = null)
        => t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source.Card.Id == "VAN_" + id
            && (target == null || t.Target == target());
    private static readonly Func<PlayerTask, bool> EndTurn = t => t.PlayerTaskType == PlayerTaskType.END_TURN;
    private static Func<PlayerTask, bool> Strike(Func<ICharacter> from, Func<ICharacter> to)
        => t => (t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source == from()) && t.Target == to();

    // Runs the one action both ways. Null when the positions agree.
    private static string Compare(Func<PlayerTask, bool> pick)
    {
        var before = new ClassicSim();
        var after = new ClassicSim();
        var sim = new ClassicSim();
        string reason = ClassicBridge.Read(g, before, -1);
        if (reason != null) return reason;
        var tasks = Me.Options();
        var options = tasks.Select(BotAction.From).ToArray();
        var actions = new int[ClassicSim.MaxActions];
        int n = before.LegalActions(actions, false);
        for (int i = 0; i < n; i++)
        {
            var found = ClassicBridge.Find(g, before, actions[i], options);
            if (found == null) continue;
            var task = found.Resolve(tasks);
            if (!pick(task)) continue;
            g.Process(task);
            ClassicBridge.Read(g, after, -1);
            string first = null;
            for (int r = 0; r < 3000; r++)
            {
                sim.CopyFrom(before);
                sim.Seed((ulong)(r + 1));
                ulong was = sim.RandomState;
                sim.Do(actions[i]);
                string difference = RulesCheck.Difference(sim, after);
                if (difference == null) return null;
                first = first ?? difference;
                if (sim.RandomState == was) break;
            }
            return first;
        }
        return "the simulator does not offer the action";
    }

    private static readonly List<string> failed = new List<string>();
    private static int run;

    private static void Scene(string title, Action setup, Func<PlayerTask, bool> pick,
        CardClass first = CardClass.MAGE, CardClass second = CardClass.MAGE)
    {
        run++;
        New(first, second);
        setup();
        string difference = Compare(pick);
        if (difference != null) failed.Add(title + ": " + difference);
    }

    internal static bool ChooseOneParity()
    {
        failed.Clear();
        run = 0;
        foreach (int branch in new[] { 1, 2 })
        {
            Scene("Starfall option " + branch, () =>
            {
                End(); Play("CS2_200"); Play("CS2_172"); End(); Give("NEW1_007");
            }, t => Cast("NEW1_007")(t) && t.ChooseOne == branch
                && (branch == 1 ? t.Target == M(Foe, "CS2_200") : t.Target == null), CardClass.DRUID);
            Scene("Ancient of War option " + branch, () => Give("EX1_178"),
                t => Cast("EX1_178")(t) && t.ChooseOne == branch, CardClass.DRUID);
            Scene("Power of the Wild option " + branch + " on an empty board", () => Give("EX1_160"),
                t => Cast("EX1_160")(t) && t.ChooseOne == branch, CardClass.DRUID);
        }
        Scene("Power of the Wild buffs a full board",
            () =>
            {
                for (int i = 0; i < 7; i++) Play("CS2_168");
                Give("EX1_160");
                var sim = new ClassicSim();
                if (ClassicBridge.Read(g, sim, -1) != null) throw new InvalidOperationException("cannot read full board");
                var actions = new int[ClassicSim.MaxActions];
                if (actions.Take(sim.LegalActions(actions)).Any(a =>
                    ClassicSim.TypeOf(a) == ClassicSim.PlayType && ClassicSim.ChoiceOf(a) == 1))
                    throw new InvalidOperationException("the simulator offered Panther with no board space");
            },
            t => Cast("EX1_160")(t) && t.ChooseOne == 1, CardClass.DRUID);
        foreach (string aura in new[] { "EX1_162", "EX1_565" })
            foreach (int vacant in new[] { 1, 2 })
                Scene("Cenarius next to " + aura + " with " + vacant + " Treant slots", () =>
                {
                    Play("CS2_168"); Play(aura);
                    for (int i = 0; i < 3 - vacant; i++) Play("CS2_168");
                    Play("CS2_182");
                    Give("EX1_573");
                }, t => Cast("EX1_573")(t) && t.ChooseOne == 2 && ((PlayCardTask)t).ZonePosition == 2,
                    CardClass.DRUID);
        foreach (string failure in failed) Console.WriteLine(failure);
        if (failed.Count == 0) Console.WriteLine("PASS Classic Choose One engine parity (" + run + " scenes)");
        return failed.Count == 0;
    }

    internal static bool Run()
    {
        failed.Clear();
        run = 0;
        Scene("Drain Life kills its own hero", () => { Me.Hero.Damage = 28; Give("CS2_061"); },
            Cast("CS2_061", () => Me.Hero), CardClass.WARLOCK);
        foreach (var watcher in new[] { "EX1_595", "tt_004" })
            Scene("a minion Redemption brings back did not see the death, " + watcher,
                () => { End(); Play(watcher); Play("EX1_136"); End(); Give("CS2_029"); },
                Cast("CS2_029", () => M(Foe, watcher)), CardClass.MAGE, CardClass.PALADIN);
        foreach (var drawn in new[] { "EX1_620", "EX1_586", "EX1_105", "NEW1_022" })
            Scene("Holy Wrath takes the drawn card's own cost, " + drawn,
                () => { Me.Hero.Damage = 9; Play("CS2_106"); Play("EX1_608"); Top(drawn); Give("EX1_365"); },
                Cast("EX1_365", () => Foe.Hero), CardClass.PALADIN);
        Action copyImmune = () =>
        {
            End(); Play("CS2_127"); Play("EX1_549", M(Me, "CS2_127")); Play("EX1_564", M(Me, "CS2_127"));
        };
        Scene("a copy of an Immune minion stays Immune", copyImmune, EndTurn, CardClass.WARRIOR, CardClass.HUNTER);
        Scene("an Immune Taunt does not protect", () =>
        {
            Play("CS2_182"); copyImmune(); M(Me, "CS2_127").Destroy(); g.DeathProcessingAndAuraUpdate(); End();
        }, Strike(() => M(Me, "CS2_182"), () => Foe.Hero), CardClass.WARRIOR, CardClass.HUNTER);
        foreach (var order in new[] { true, false })
            Scene("Southsea Deckhand keeps a given Charge, weapon " + order,
                () => { Play("EX1_084"); if (order) Play("CS2_106"); Play("CS2_146"); },
                Strike(() => M(Me, "CS2_146"), () => Foe.Hero), CardClass.WARRIOR);
        foreach (var pair in new[] { "EX1_611,EX1_610", "EX1_611,EX1_594", "EX1_611,EX1_130", "EX1_533,EX1_594",
            "EX1_594,EX1_610", "EX1_594,EX1_130" })
        {
            var secrets = pair.Split(',');
            Scene("two Secrets on one attack " + pair, () =>
            {
                Play("CS2_182"); End(); Play("CS2_186"); Play(secrets[0]); Play(secrets[1]); End();
            }, Strike(() => M(Me, "CS2_182"), () => Foe.Hero), CardClass.WARRIOR, CardClass.HUNTER);
        }
        Scene("Secretkeeper ignores a countered Secret",
            () => { End(); Play("EX1_287"); End(); Play("EX1_080"); Give("EX1_289"); }, Cast("EX1_289"));
        Scene("Blessed Champion doubles an Enrage",
            () => { Play("EX1_393"); Play("CS2_189", M(Me, "EX1_393")); Give("EX1_355"); },
            Cast("EX1_355", () => M(Me, "EX1_393")), CardClass.PALADIN);
        // Enchantments a copy gets without the trigger behind them.
        foreach (var buff in new[] { "EX1_363", "CS2_063", "EX1_334" })
        {
            Action copy = () =>
            {
                End(); Play("CS2_231"); End();
                Play(buff, M(Foe, "CS2_231"));
                Play("EX1_564", M(buff == "EX1_334" ? Me : Foe, "CS2_231"));
            };
            Scene("Faceless copy of " + buff + ", end of turn", copy, EndTurn, CardClass.WARLOCK);
            Scene("Faceless copy of " + buff + ", next end of turn", () => { copy(); End(); }, EndTurn,
                CardClass.WARLOCK);
        }
        Scene("Nightmare from both players", () =>
        {
            Play("CS2_182"); Play("DREAM_05", M(Me, "CS2_182")); End(); Play("DREAM_05", M(Foe, "CS2_182"));
        }, EndTurn);
        Scene("Cabal Shadow Priest with a full board destroys", () =>
        {
            End(); Play("EX1_096"); End(); for (int i = 0; i < 6; i++) Play("CS2_231"); Give("EX1_091");
        }, Cast("EX1_091", () => Foe.BoardZone[0]), CardClass.PRIEST);
        foreach (var order in new[] { "SGab", "aSGb", "abSG", "GSab" })
        {
            var o = order;
            Scene("a Ghoul Sylvanas takes counts only from her death on, " + o, () =>
            {
                foreach (var c in o)
                    if (c == 'S') { Play("EX1_016"); M(Me, "EX1_016").Damage = 4; }
                    else if (c == 'G') { End(); Play("tt_004"); End(); }
                    else Play("CS2_231");
                Give("EX1_400");
            }, Cast("EX1_400"), CardClass.WARRIOR, CardClass.WARRIOR);
        }
        Scene("a damaged Murloc gains Health as Warleader changes sides", () =>
        {
            End(); Play("EX1_507"); Play("CS2_168"); End(); Play("CS2_168"); Play("CS2_189", M(Me, "CS2_168"));
            End(); Play("CS2_189", M(Me, "CS2_168")); End(); Give("CS1_113");
        }, Cast("CS1_113", () => M(Foe, "EX1_507")), CardClass.PRIEST, CardClass.PRIEST);
        Scene("a borrowed minion that was taken on stays", () =>
        {
            End(); Play("CS2_231"); Play("EX1_016"); End(); Play("EX1_334", M(Foe, "CS2_231"));
            Play("CS2_029", M(Foe, "EX1_016"));
        }, EndTurn, CardClass.PRIEST);
        foreach (bool more in new[] { false, true })
            Scene("Conceal on a minion that was taken over ends at the caster's turn " + more, () =>
            {
                End(); Play("CS2_182"); Play("EX1_128"); End();
                Play("EX1_016"); M(Me, "EX1_016").Damage = 4; Play("EX1_400");
                if (more) End();
            }, EndTurn, CardClass.WARRIOR, CardClass.ROGUE);
        Scene("Ancient Mage's bonus is read", () => { Play("CS2_182"); Play("EX1_584"); }, EndTurn);
        foreach (int armor in new[] { 10, 3 })
            Scene("Eye for an Eye answers only damage past " + armor + " armor", () =>
            {
                End(); Play("EX1_132"); End(); Foe.Hero.Armor = armor; Play("CS2_182"); Give("CS2_029");
            }, Cast("CS2_029", () => Foe.Hero), CardClass.MAGE, CardClass.PALADIN);
        Scene("Gorehowl attacks a minion with 1 Attack", () =>
        {
            End(); Play("CS2_186"); End(); Play("EX1_411"); Me.Hero.Weapon.AttackDamage = 1;
        }, t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == Foe.BoardZone[0], CardClass.WARRIOR);
        Scene("Upgrade on a Gorehowl with no Attack left", () =>
        {
            End(); Play("CS2_186"); End(); Play("EX1_411"); Me.Hero.Weapon.AttackDamage = 1;
            g.Process(HeroAttackTask.Any(Me, Foe.BoardZone[0]));
            Give("EX1_409");
        }, Cast("EX1_409"), CardClass.WARRIOR);
        foreach (var blast in new[] { "DREAM_02", "CS2_093", "CS2_062", "EX1_610" })
        {
            var card = blast;
            CardClass caster = card == "CS2_093" ? CardClass.PALADIN : card == "CS2_062" ? CardClass.WARLOCK
                : card == "EX1_610" ? CardClass.HUNTER : CardClass.MAGE;
            if (card == "EX1_610")
                Scene("Armorsmith and Explosive Trap", () =>
                {
                    Play("EX1_402"); Play("CS2_182"); End(); Play("EX1_610"); End();
                }, Strike(() => M(Me, "CS2_182"), () => Foe.Hero), CardClass.WARRIOR, caster);
            else
                Scene("Armorsmith and a blast on her hero " + card, () =>
                {
                    End(); Play("EX1_402"); Play("CS2_182"); End(); Give(card);
                }, Cast(card), caster, CardClass.WARRIOR);
        }
        Scene("Spellbender dies of the Power Overwhelming it drew", () =>
        {
            Play("tt_010"); End(); Play("CS2_182"); Play("EX1_316", M(Me, "CS2_182"));
        }, EndTurn, CardClass.MAGE, CardClass.WARLOCK);
        Scene("start-of-turn triggers run in order of play", () =>
        {
            Play("NEW1_021");
            var bot = Give("EX1_006");
            Me.UsedMana = 0;
            g.Process(PlayCardTask.Any(Me, bot, null, 0));      // left of the Doomsayer, and after it
            Give("CS2_182"); End();
        }, EndTurn);
        Scene("Misdirection stays with nobody to send the blow to", () =>
        {
            End(); Play("EX1_533"); End(); Play("CS2_106");
        }, t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK, CardClass.WARRIOR, CardClass.HUNTER);
        Secrets();
        foreach (var line in failed) Console.WriteLine("      " + line);
        Console.WriteLine("      " + run + " scenes and checks");
        return failed.Count == 0;
    }
}
