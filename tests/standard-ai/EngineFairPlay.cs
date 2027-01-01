using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;
using SoloStone.NeuralAi;

internal static class EngineFairPlay
{
    private const int Lines = 24;
    private static NetworkCatalog.Model model;
    private static SabberStoneCore.Config.GenerationFormat mode;
    private static NpcDeckEntry[] lists;

    internal static bool Run(NetworkCatalog.Model network, SabberStoneCore.Config.GenerationFormat format, IEnumerable<NpcDeckEntry> decks, int games)
    {
        model = network;
        mode = format;
        lists = decks.Where(d => d.Admission == "admitted").OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        var g = New(lists[0], lists[0], 1, 1);
        var legal = new HashSet<string>(Enumerable.Range(1, 14).SelectMany(c => OfflineCardPools.Candidates(g, (CardClass)c, new OfflinePoolFilter(), 0,
            PoolDestination.Hand)).Select(c => c.Id).Concat(lists.SelectMany(d => d.ExpandedCardIds())));
        Twin.InFormat = c => legal.Contains(c.Id);
        return OpeningTwins() && NewCard() && StoppedSecret() && Play(games)
            && (model.Kind != "standard" || GeneratedEnchantments()) && (model.Kind != "wild" || WildOffers());
    }
    private static Game New(NpcDeckEntry a, NpcDeckEntry b, int seed, int first) => Matches.New(a, b, seed, first, pool: mode);
    private static NeuralPlayer Player() => model.Player(Lines);

    private static Game FixedGame(CardClass firstClass)
    {
        var cards = Enumerable.Repeat(Cards.FromId("CS2_231"), 30).ToList();
        var game = new Game(new SabberStoneCore.Config.GameConfig {
            Player1HeroClass = firstClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = cards, Player2Deck = cards.ToList(), Shuffle = false,
            StartPlayer = 1, RandomSeed = 74, SkipMulligan = true
        });
        game.StartGame();
        return game;
    }

    private static bool GeneratedEnchantments()
    {
        var game = FixedGame(CardClass.DEMONHUNTER);
        var me = game.CurrentPlayer;
        me.BaseMana = 10;
        if (!game.Process(HeroPowerTask.Any(me)) || me.Hero.AttackDamage != 1 ||
            View.IsLiveEnchantment(me.Hero.AppliedEnchantments.Single(e => e.Card.Id == "HERO_10bpe")))
            throw new InvalidOperationException("Demon Claws should contribute attack without a separate effect");

        var held = me.HandZone[0];
        SabberStoneCore.Actions.TemporaryRules.Make(held);
        if (View.IsLiveEnchantment(held.AppliedEnchantments.Single(e => e.Card.Id == "GBL_999e")))
            throw new InvalidOperationException("the hand already records that this card is temporary");

        var minion = (Minion)me.HandZone[1];
        if (!game.Process(PlayCardTask.Any(me, minion)) ||
            SabberStoneCore.Actions.BonusEffects.GiveRandom(minion, me.Hero, 8) != 8 ||
            minion.AppliedEnchantments.Count != 8 || !minion.AppliedEnchantments.All(View.IsLiveEnchantment))
            throw new InvalidOperationException("each of the eight Bonus Effects needs its own entry");
        Console.WriteLine("PASS generated enchantments for Demon Claws, temporary cards and Bonus Effects");
        return true;
    }

    internal static void SecretSchool()
    {
        int Draws(Game game)
        {
            if (!game.Process(EndTurnTask.Any(game.CurrentPlayer))) throw new InvalidOperationException("end turn rejected");
            var caster = game.CurrentPlayer;
            var spell = caster.HandZone.Single(c => c.Card.Id == "TLC_440");
            int before = caster.DeckZone.Count;
            if (!game.Process(PlayCardTask.Any(caster, spell, caster.Opponent.Hero)))
                throw new InvalidOperationException("Cryosleep rejected");
            return before - caster.DeckZone.Count;
        }

        foreach (string id in new[] { "CORE_EX1_287", "CORE_BAR_812" })
        {
            var game = FixedGame(CardClass.MAGE);
            var foe = game.Player1;
            foe.BaseMana = 10;
            var secret = Entity.FromCard(foe, Cards.FromId(id), zone: foe.HandZone);
            Entity.FromCard(foe, Cards.FromId("TLC_440"), zone: foe.HandZone);
            if (!game.Process(PlayCardTask.Any(foe, secret)) || foe.SecretZone.Count != 1)
                throw new InvalidOperationException("Secret rejected");
            var current = Matches.View(game, game.Player2, 7).FingerprintGame.Player1.CardsPlayedThisTurn.Single();
            if (!current.IsSecret || current[GameTag.SPELL_SCHOOL] != 0 || !string.IsNullOrEmpty(current.Id))
                throw new InvalidOperationException("the current turn exposes a hidden Secret");
            if (!game.Process(EndTurnTask.Any(foe))) throw new InvalidOperationException("end turn rejected");
            var view = Matches.View(game, game.Player2, 7);
            var line = view.FingerprintGame.CloneForSimulation(7);
            line.RedactNeuralSetup();
            var hand = Enumerable.Repeat("CS2_231", line.Player1.HandZone.Count).ToArray();
            hand[hand.Length - 1] = "TLC_440";
            view.InstallGuess(line, 1, hand, Enumerable.Repeat("CS2_231", line.Player1.DeckZone.Count).ToArray(),
                new[] { "CORE_EX1_287" });
            if (Draws(game) != (id == "CORE_BAR_812" ? 2 : 1))
                throw new InvalidOperationException("the live game lost the real Secret's school");
            if (Draws(line) != 1) throw new InvalidOperationException("Kindred in a search line used the real Secret's school");
        }
        Console.WriteLine("PASS the hidden Secret's school stays out of current plays and next-turn Kindred");
    }

    internal static void Companions()
    {
        var beasts = Cards.All.Where(c => c.Cost == 4 && c.IsRace(Race.BEAST) && c.Type == CardType.MINION && c.Collectible)
            .OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => c.AssetId).ToArray();
        string[] Summoned(int beast)
        {
            var game = FixedGame(CardClass.HUNTER);
            var foe = game.Player1;
            foe.BaseMana = 10;
            foe[SabberStoneCore.Actions.CompanionRules.Cost] = 4;
            for (int i = 0; i < 3; i++) foe[(GameTag)(31071 + i)] = beasts[beast + i];
            var view = Matches.View(game, game.Player2, 7);
            var line = view.FingerprintGame.CloneForSimulation(7);
            var hand = Enumerable.Repeat("CORE_OG_211", line.Player1.HandZone.Count).ToArray();
            view.InstallGuess(line, 1, hand, Enumerable.Repeat("CS2_231", line.Player1.DeckZone.Count).ToArray(), new string[0]);
            if (!line.Process(PlayCardTask.Any(line.Player1, line.Player1.HandZone[0])) || line.Player1.BoardZone.Count != 3)
                throw new InvalidOperationException("Call of the Wild rejected");
            var found = line.Player1.BoardZone.Select(m => m.Card.Id).ToArray();
            if (line.Player1.BoardZone.Any(m => m.Card.Cost != 4 || !m.Card.IsRace(Race.BEAST)))
                throw new InvalidOperationException("the guessed companions have another cost: " + string.Join(", ", found));
            return found;
        }
        if (!Summoned(0).SequenceEqual(Summoned(3))) throw new InvalidOperationException("a search line summons the enemy's hidden companions");
        Console.WriteLine("PASS a search line guesses the enemy's upgraded companions");
    }

    private static bool StoppedSecret()
    {
        (Game game, Controller me)? Stopped(Card secret)
        {
            var game = New(lists[0], lists[0], 77, 1);
            foreach (var seat in new[] { game.Player1, game.Player2 })
                if (seat.Choice != null && !game.Process(ChooseTask.Mulligan(seat, new List<int>()))) throw new InvalidOperationException("mulligan rejected");
            if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
            var foe = game.CurrentPlayer;
            var me = foe.Opponent;
            foe.BaseMana = me.BaseMana = 10;
            foreach (var card in foe.HandZone.ToArray()) foe.HandZone.Remove(card);
            foreach (var card in foe.DeckZone.ToArray()) foe.DeckZone.Remove(card);
            Entity.FromCard(foe, secret, zone: foe.DeckZone);
            var drawn = SabberStoneCore.Actions.Generic.Draw(foe);
            if (drawn?.Card != secret) return null;
            game.Process(EndTurnTask.Any(foe));
            var stop = Entity.FromCard(me, Cards.FromId("EX1_287"), zone: me.HandZone);
            if (!game.Process(PlayCardTask.Any(me, stop)) || me.SecretZone.Count != 1) return null;
            game.Process(EndTurnTask.Any(me));
            if (!game.Process(PlayCardTask.Any(foe, drawn)) || foe.SecretZone.Count != 0 || me.SecretZone.Count != 0) return null;
            game.Process(EndTurnTask.Any(foe));
            return (game, me);
        }
        var pairs = Cards.All.Where(c => c.IsSecret && c.Collectible && Twin.InFormat(c) && c.Class != CardClass.NEUTRAL)
            .GroupBy(c => (c.Class, c.Cost)).OrderBy(q => q.Key.Class).ThenBy(q => q.Key.Cost)
            .Select(q => q.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => (card: c, after: Stopped(c))).Where(x => x.after != null).ToArray())
            .Where(q => q.Length > 1).Select(q => new[] { q[0], q.Skip(1).OrderBy(x => x.card[GameTag.SPELL_SCHOOL] == q[0].card[GameTag.SPELL_SCHOOL]).First() }).ToArray();
        if (pairs.Length == 0) { Console.WriteLine("SKIP " + model.Name + " has no two Secrets alike"); return true; }
        bool ok = true;
        foreach (var pair in pairs)
        {
            var answers = pair.Select(x => new Seat().Answer(x.after.Value.game, x.after.Value.me, out _)).ToArray();
            if (!answers[0].StartsWith("refused") && answers[0] == answers[1]) continue;
            ok = false;
            Console.WriteLine("FAIL " + model.Name + " tells " + pair[0].card.Id + " from " + pair[1].card.Id + " though both were countered: " + string.Join(" / ", answers));
        }
        if (ok) Console.WriteLine("PASS " + model.Name + " a countered Secret stays unknown (" + string.Join(", ", pairs.Select(q => q[0].card.Id + " " + q[1].card.Id)) + ")");
        return ok;
    }

    private static bool NewCard()
    {
        var game = New(lists[0], lists[0], 123, 1);
        var evaluator = model.Engine().NewEvaluator();
        var added = Cards.All.First(c => c.Type == CardType.MINION && !string.IsNullOrEmpty(c.Id) && c[GameTag.TAUNT] > 0 && Catalog.LookupRow(c.Id) == 0);
        Entity.FromCard(game.Player1, added, zone: game.Player1.BoardZone);
        float value = evaluator.Value(game, 0, null, 0, false, null);
        if (!(value > 0 && value < 1)) throw new InvalidOperationException("no value with the unknown card " + added.Id);
        var info = Catalog.Info[Catalog.RowOf(added)];
        var printed = CardWords.Describe(info).Distinct().ToArray();
        int[] Told(int newest) => CardWords.FeaturesOf(info, printed.Skip(1).Prepend("card:" + Cards.All.First(c => c.AssetId == newest).Id).Prepend("hidden")
            .Select((w, i) => (w, i)).ToDictionary(x => x.w, x => x.i), false);
        var ids = Cards.All.Where(c => !string.IsNullOrEmpty(c.Id)).Select(c => c.AssetId).ToArray();
        var asNew = Told(ids.Where(i => i > 0 && i < added.AssetId).Max());
        var asOld = Told(ids.Max());
        if (asNew.Length != printed.Length - 1 || asNew.Contains(0) || !asOld.SequenceEqual(new[] { 0 }))
            throw new InvalidOperationException("the words of the unknown card " + added.Id);
        Console.WriteLine("PASS " + model.Name + " values a table with a card it never met: " + added.Id);
        return true;
    }

    private static bool WildOffers()
    {
        var game = New(lists[0], lists[0], 613, 1);
        foreach (var seat in new[] { game.Player1, game.Player2 })
            if (seat.Choice != null) game.Process(ChooseTask.Mulligan(seat, new List<int>()));
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
        var me = game.CurrentPlayer;
        me.BaseMana = 10;
        if (!game.Process(PlayCardTask.Any(me, SabberStoneCore.Actions.Generic.DrawCard(me, Cards.FromId("SCH_259"))))
            || !game.Process(EndTurnTask.Any(me)) || !game.Process(EndTurnTask.Any(game.CurrentPlayer)) || me.Choice?.Choices.Count != 2)
            throw new InvalidOperationException("Sphere of Sapience offers nothing");
        var offers = me.Choice.Choices.ToArray();
        if (!Matches.Submit(game, me.Options().OfType<ChooseTask>().First(o => game.IdEntityDic[o.Choices.Single()].Card.Id == "SCH_259t")))
            throw new InvalidOperationException("Sphere of Sapience refuses an answer");
        var view = Matches.View(game, me.Opponent, 9).FingerprintGame;
        var seen = (game.Player1 == me ? view.Player1 : view.Player2).GraveyardZone.ToArray();
        var places = me.GraveyardZone.ToArray().Select((c, i) => (c, i)).Where(x => offers.Contains(x.c.Id)).Select(x => x.i).ToArray();
        if (places.Length != 2 || places.Any(i => !(seen[i] is Unknown)))
            throw new InvalidOperationException("the opponent sees what Sphere of Sapience offered");
        Console.WriteLine("PASS the offers of Sphere of Sapience stay hidden");

        me.Opponent.BaseMana = 10;
        while (game.CurrentPlayer != me.Opponent) game.Process(EndTurnTask.Any(game.CurrentPlayer));
        me = game.CurrentPlayer;
        if (!game.Process(PlayCardTask.Any(me, Entity.FromCard(me, Cards.FromId("DAL_736"), zone: me.HandZone)))) throw new InvalidOperationException("Archivist Elysiana rejected");
        for (int i = 0; i < 5; i++)
        {
            if (Matches.View(game, me, 31).FingerprintGame.CurrentPlayer.Choice?.Choices.Count != me.Choice?.Choices.Count || !Matches.Submit(game, me.Options()[0]))
                throw new InvalidOperationException("offer " + i + " of Archivist Elysiana");
        }
        if (me.Choice != null || me.DeckZone.Count != 10) throw new InvalidOperationException("Archivist Elysiana did not finish");
        Console.WriteLine("PASS a fair view at all five offers of Archivist Elysiana");
        return true;
    }

    private sealed class Seat
    {
        internal readonly NeuralPlayer Player = Player();
        private int decisions;
        internal int Lines, Broken;

        internal string Answer(Game game, Controller me, out BotAction move, Action<FairBotState> spoil = null)
        {
            var view = Matches.View(game, me, unchecked(997 * game.Turn + ++decisions * 31));
            spoil?.Invoke(view);
            var legal = new HashSet<BotAction>(LocalBot.FilterTargets(me.Options()).Select(BotAction.From));
            view.NeuralActions = view.OrderedActions.Where(legal.Contains).ToArray();
            move = null;
            var decision = Player.Begin(view, out string reason);
            if (decision == null) return "refused: " + reason;
            while (!decision.IsDone) decision.Step();
            move = decision.Best;
            Lines += decision.Lines;
            Broken += decision.Broken;
            return move + " " + decision.Win.ToString("R") + " " + decision.Lines;
        }
    }

    private static readonly KeyValuePair<string, Func<Controller, Controller, IEnumerable<object>>>[] Leaks =
    {
        Leak("enemy hand", (me, foe) => foe.HandZone.Select(c => (object)c.Card.Id)),
        Leak("enemy Secrets", (me, foe) => foe.SecretZone.Where(c => c.IsSecret).Select(c => (object)c.Card.Id)),
        Leak("enemy deck", (me, foe) => foe.DeckZone.Select(c => c.Card.Id).OrderBy(c => c, StringComparer.Ordinal)),
        Leak("order of the enemy deck", (me, foe) => foe.DeckZone.Select(c => (object)c.Id)),
        Leak("order of the own deck", (me, foe) => me.DeckZone.Select(c => (object)c.Id)),
    };

    private static KeyValuePair<string, Func<Controller, Controller, IEnumerable<object>>> Leak(
        string name, Func<Controller, Controller, IEnumerable<object>> read) =>
        new KeyValuePair<string, Func<Controller, Controller, IEnumerable<object>>>(name, read);

    private static int Hash(IEnumerable<object> things)
    {
        uint h = 2166136261;
        foreach (var thing in things) foreach (char c in thing + ";") h = (h ^ c) * 16777619;
        return (int)(h % 1000003);
    }

    private sealed class Count
    {
        internal int Positions, Secret, Questions, Refused, Openings, Bad, Lines, Broken;
        internal readonly int[] Changed = new int[Twin.Kinds.Length], Planted = new int[Leaks.Length], Caught = new int[Leaks.Length];
        internal readonly List<string> Notes = new List<string>();
    }

    private static bool OpeningTwins()
    {
        var baseline = lists[0];
        var deck = lists[lists.Length - 1];
        var hero = (CardClass)Enum.Parse(typeof(CardClass), deck.Class.Replace("_", ""), true);
        var game = New(baseline, deck, 8806, 1);
        var visible = Matches.Offer(game, game.Player2, deck);
        var twin = Twin.Of(game, game.Player2.PlayerId, 9811, Twin.Kinds, null);
        var alternate = Matches.Offer(twin, twin.Player2, deck);
        if (!visible.Matches(alternate) || visible.RemainingDeckIds == null)
            throw new InvalidOperationException("the worker needs the same complete opening in both games");

        var first = Start(visible, hero);
        var second = Start(alternate, hero);
        var keeps = Complete(first, alternate);
        var same = Complete(second, visible);
        if (keeps == null || same == null || !keeps.SequenceEqual(same))
            throw new InvalidOperationException("mulligan worker depends on hidden state");
        Console.WriteLine("PASS " + model.Name + " mulligan twins");
        return true;

        NeuralOpeningJob Start(NeuralOpeningOffer offer, CardClass own) =>
            new NeuralOpeningJob(offer, own, model.Player, clock: () => 0);

        IReadOnlyList<int> Complete(NeuralOpeningJob job, NeuralOpeningOffer offer)
        {
            if (!SpinWait.SpinUntil(() => job.Finished, TimeSpan.FromSeconds(15)))
                throw new InvalidOperationException("mulligan worker did not complete");
            return job.Take(offer);
        }
    }

    private static bool Play(int games)
    {
        var count = new Count();
        for (int g = 0; g < games; g++)
        {
            var one = Game_(g);
            Add(count, one);
        }
        Console.WriteLine("      " + count.Positions + " positions, " + count.Secret + " with a face-down enemy Secret, " + count.Questions
            + " questions, " + count.Refused + " refused, " + count.Openings
            + " opening hands; changed " + string.Join(", ", Twin.Kinds.Select((k, i) => k + " x" + count.Changed[i])));
        Console.WriteLine("      planted leaks caught: "
            + string.Join(", ", Leaks.Select(l => l.Key).Select((k, i) => k + " " + count.Caught[i] + " of " + count.Planted[i])));
        foreach (string note in count.Notes.Take(12)) Console.WriteLine("      LEAK " + note);
        bool sees = true;
        for (int i = 0; i < count.Planted.Length; i++) sees &= count.Planted[i] > 0 && count.Caught[i] * 10 >= count.Planted[i] * 8;
        bool enough = count.Positions >= 40 * games && count.Secret > games && (count.Questions > games || model.Kind == "classic") && count.Changed.All(n => n > 0);
        if (!enough) Console.WriteLine("      too little was tested");
        if (!sees) Console.WriteLine("      a planted leak goes unnoticed");
        Console.WriteLine("      " + count.Broken + " of " + count.Lines + " lines broke");
        bool whole = count.Broken * 100 <= count.Lines;
        bool ok = count.Bad == 0 && sees && enough && whole;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + model.Name + " fair play on the engine");
        return ok;
    }

    private static void Add(Count to, Count one)
    {
        to.Positions += one.Positions;
        to.Secret += one.Secret;
        to.Questions += one.Questions;
        to.Refused += one.Refused;
        to.Openings += one.Openings;
        to.Bad += one.Bad;
        to.Lines += one.Lines;
        to.Broken += one.Broken;
        to.Notes.AddRange(one.Notes);
        for (int i = 0; i < to.Changed.Length; i++) to.Changed[i] += one.Changed[i];
        for (int i = 0; i < to.Planted.Length; i++) { to.Planted[i] += one.Planted[i]; to.Caught[i] += one.Caught[i]; }
    }

    private static NpcDeckEntry Hiding(Random random)
    {
        var secrets = Cards.All.Where(c => c.IsSecret && c.Collectible && Twin.InFormat(c) && c.Class != CardClass.NEUTRAL)
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        if (secrets.Length == 0) return lists[random.Next(lists.Length)];
        var from = lists.Where(d => d.Sideboards.Count == 0 && secrets.Any(c => c.Class.ToString() == d.Class)).ToArray();
        var deck = from[random.Next(from.Length)];
        var own = secrets.Where(c => c.Class.ToString() == deck.Class).SelectMany(c => new[] { c.Id, c.Id }).Take(mode == SabberStoneCore.Config.GenerationFormat.Classic ? 6 : 10).ToList();
        var cards = own.Concat(deck.ExpandedCardIds().Where(id => !own.Contains(id))).Take(30);
        return new NpcDeckEntry(deck.Id, 1, deck.Name, deck.Class, deck.Hero, deck.Origin, deck.Admission, deck.PlanId, deck.Tags,
            deck.Source, cards.GroupBy(c => c).Select(g => new NpcDeckCard(g.Key, g.Count())), deck.Sideboards);
    }

    private static Count Game_(int number)
    {
        var count = new Count();
        var random = new Random(4000 + number);
        var decks = new[] { lists[random.Next(lists.Length)], lists[random.Next(lists.Length)] };
        if (number % 3 != 2) decks[0] = Hiding(random);
        if (random.Next(2) == 0) Array.Reverse(decks);
        var game = New(decks[0], decks[1], 100 + number, 1 + random.Next(2));
        var seats = new[] { game.Player1, game.Player2 };
        var real = new[] { new Seat(), new Seat() };
        var blind = new[] { new Seat(), new Seat() };
        void Bad(string what)
        {
            count.Bad++;
            count.Notes.Add("game " + number + " (" + decks[0].Id + ", " + decks[1].Id + ") turn " + game.Turn + ": " + what);
        }
        for (int i = 0; i < 2; i++)
        {
            var twin = Twin.Of(game, seats[i].PlayerId, random.Next(), Twin.Kinds, null);
            var offer = Matches.Offer(game, seats[i], decks[i]);
            var keep = real[i].Player.Mulligan(offer, seats[i].Hero.Card.Class);
            var same = blind[i].Player.Mulligan(Matches.Offer(twin, Twin.Player(twin, seats[i].PlayerId), decks[i]),
                seats[i].Hero.Card.Class);
            count.Openings++;
            if (keep == null ? same != null : same == null || !keep.SequenceEqual(same))
                Bad("the opening hand depends on hidden cards");
            if (keep == null)
                keep = BotDriver.Mulligan(new MulliganView(offer.Offered.Select(c => new MulliganCard(c.EntityId, c.CardId, c.Cost)),
                    offer.HasCoin, decks[i].ExpandedCardIds(), offer.OpponentClass), new DeckPlanMulligan(AutoDeckPlan.Derive(decks[i])));
            if (!game.Process(ChooseTask.Mulligan(seats[i], keep.ToList()))) throw new InvalidOperationException("mulligan rejected");
        }
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
        for (int moves = 0; game.State != State.COMPLETE && moves < 250; moves++)
        {
            var acting = seats[0].Choice != null ? seats[0] : seats[1].Choice != null ? seats[1] : game.CurrentPlayer;
            int i = acting == seats[0] ? 0 : 1;
            var foe = seats[1 - i];
            bool secrets = foe.SecretZone.Any(c => c.IsSecret);
            int seed = random.Next();
            var twin = Twin.Of(game, acting.PlayerId, seed, Twin.Kinds, count.Changed);
            var shadow = Twin.Player(twin, acting.PlayerId);
            if (moves % 6 == 0 || secrets && moves % 2 == 0) Plant(count, game, acting, twin, shadow);
            string answer = real[i].Answer(game, acting, out BotAction move), other = blind[i].Answer(twin, shadow, out _);
            count.Positions++;
            if (secrets) count.Secret++;
            if (acting.Choice != null) count.Questions++;
            if (answer != other)
                Bad(answer + " / " + other + "; because of " + Cause(game, acting.PlayerId, seed));
            var options = acting.Options();
            if (move == null) { count.Refused++; move = BotAction.From(options[random.Next(options.Count)]); }
            if (!Matches.Submit(game, options.First(t => move.Equals(BotAction.From(t)))))
                throw new InvalidOperationException("illegal: " + move);
        }
        count.Lines = real.Sum(s => s.Lines);
        count.Broken = real.Sum(s => s.Broken);
        return count;
    }

    private static void Plant(Count count, Game game, Controller me, Game twin, Controller shadow)
    {
        for (int k = 0; k < Leaks.Length; k++)
        {
            if (Shown(k, me) == Shown(k, shadow)) continue;
            string a = Spoiled(game, me, k), b = Spoiled(twin, shadow, k);
            if (a.StartsWith("refused") && b.StartsWith("refused")) continue;
            count.Planted[k]++;
            if (a != b) count.Caught[k]++;
        }
    }

    private static string Spoiled(Game game, Controller me, int kind) => new Seat().Answer(game, me, out _, view =>
    {
        var hero = Twin.Player(view.FingerprintGame, me.PlayerId).Hero;
        hero.Damage = Math.Min(hero.Damage + Shown(kind, me), hero.BaseHealth - 1);
    });

    private static int Shown(int kind, Controller me) => Hash(Leaks[kind].Value(me, me.Opponent)) % 7;

    private static string Cause(Game game, int viewer, int seed)
    {
        string Of(string[] kinds)
        {
            var twin = Twin.Of(game, viewer, seed, kinds, null);
            return new Seat().Answer(twin, Twin.Player(twin, viewer), out _);
        }
        string plain = Of(new string[0]);
        var found = Twin.Kinds.Where(k => Of(new[] { k }) != plain).ToArray();
        return found.Length > 0 ? string.Join(", ", found) : "what the player remembers";
    }
}
