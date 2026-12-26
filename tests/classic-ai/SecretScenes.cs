using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.ClassicAi;

// What the AI is told about enemy Secrets: the live game's view (FairBotState) read by ClassicBridge. Player one is the
// AI's seat, a Hunter unless said otherwise; player two holds the Secrets.
internal static partial class Scenes
{
    private const string Barrier = "EX1_289", IceBlock = "EX1_295";

    private static ClassicSim Seen()
    {
        var view = Matches.View(g, Matches.Options());
        var sim = new ClassicSim();
        string reason = ClassicBridge.Read(view.FingerprintGame, sim, Me == g.Player1 ? 0 : 1,
            view.Facts.OpponentSecretCount, view.Facts.OwnDeckKnowledge);
        if (reason != null) throw new InvalidOperationException(reason);
        return sim;
    }

    private static int Count(ClassicSim sim, string id)
    {
        var other = sim.P[1 - sim.Current];
        return other.Seen.Take(other.SeenCount).Count(c => ClassicCards.Ids[c] == id);
    }

    // Everything in a position, hidden slots included.
    private static string All(ClassicSim sim)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        string Values(object o) => string.Join(" ", o.GetType().GetFields(fields)
            .Select(f => f.Name + "=" + f.GetValue(o)));
        return sim.Current + " " + sim.Turn + " " + string.Join(" / ", sim.P.Select(x => string.Join(" ",
            typeof(Side).GetFields(fields).Where(f => !f.FieldType.IsArray).Select(f => f.Name + "=" + f.GetValue(x)))
            + " board " + string.Join(";", x.Board.Take(x.BoardCount).Select(m => Values(m)))
            + " hand " + string.Join(";", x.Hand.Take(x.HandCount).Select(c => Values(c)))
            + " deck " + string.Join(",", x.Deck.Take(x.DeckCount))
            + " secrets " + string.Join(",", x.Secrets.Take(x.SecretCount))
            + " seen " + string.Join(",", x.Seen.Take(x.SeenCount))));
    }

    // The decision in words, without entity numbers.
    private static string Decision()
    {
        var player = ClassicPlayer.Create(200);
        var decision = player.Begin(Matches.View(g, Matches.Options()), out string reason);
        if (decision == null) return "refused: " + reason;
        while (!decision.IsDone) decision.Step();
        return decision.Text + " " + decision.Win.ToString("R") + " " + decision.Lines;
    }

    // The enemy plays the first Secret, then it happens to it what `then` says; back on the AI's turn.
    private static void WithSecret(string secret, string then, bool shifted = false)
    {
        New(CardClass.HUNTER, CardClass.MAGE, true);
        // A card that goes nowhere: every later entity gets a number one higher.
        if (shifted) Entity.FromCard(Me, Named("CS2_231"));
        Play("CS2_182");
        if (then == "countered") Play("EX1_287");
        End();
        Play(secret);
        End();
        if (then == "triggered") g.Process(MinionAttackTask.Any(Me, M(Me, "CS2_182"), Foe.Hero));
        if (then == "flared") Play("EX1_544");
    }

    private static void Expect(string title, bool holds)
    {
        run++;
        if (!holds) failed.Add(title);
    }

    // Copies of the card in the guessed enemy cards, over many worlds.
    private static int Guessed(ClassicSim position, short card)
    {
        var belief = ClassicPlayer.Belief();
        belief.Update(position, position.Current);
        var world = new ClassicSim();
        int n = 0;
        for (int seed = 0; seed < 600; seed++)
        {
            world.CopyFrom(position);
            belief.Deal(world, position.Current, seed);
            var other = world.P[1 - position.Current];
            for (int i = 0; i < other.HandCount; i++) if (other.Hand[i].Card == card) n++;
            for (int i = 0; i < other.DeckCount; i++) if (other.Deck[i] == card) n++;
            for (int i = 0; i < other.SecretCount; i++) if (other.Secrets[i] == card) n++;
        }
        return n;
    }

    private static void Secrets()
    {
        ClassicCards.TryIndex("VAN_" + Barrier, out short barrier);

        WithSecret(Barrier, "triggered");
        var sim = Seen();
        Expect("a Secret that triggered is seen once", Count(sim, Barrier) == 1);
        var unseen = new ClassicSim();
        unseen.CopyFrom(sim);
        var other = unseen.P[1 - unseen.Current];
        int at = Array.IndexOf(other.Seen, barrier, 0, other.SeenCount);
        if (at >= 0) Array.Copy(other.Seen, at + 1, other.Seen, at, --other.SeenCount - at);
        // One Mage list holds two Barriers: the one shown points at that list and leaves a single copy to be guessed.
        int counted = Guessed(sim, barrier);
        Expect("the guesses count the Secret seen", counted > Guessed(unseen, barrier) && counted < 600 * 1.2);

        var told = new Dictionary<string, string>();
        var chosen = new Dictionary<string, string>();
        foreach (string second in new[] { Barrier, IceBlock })
        {
            WithSecret(Barrier, "triggered");
            End();
            Play(second);
            End();
            sim = Seen();
            Expect("a hidden " + second + " leaves the shown copy seen once",
                Count(sim, Barrier) == 1 && Count(sim, IceBlock) == 0);
            told[second] = All(sim);
            chosen[second] = Decision();
            if (second == Barrier)
                Expect("the hidden second copy may still be guessed", Guessed(sim, barrier) > 0);
        }
        Expect("nothing tells which Secret is face down", told[Barrier] == told[IceBlock]);
        Expect("the decision does not depend on which Secret is face down", chosen[Barrier] == chosen[IceBlock]);

        foreach (string then in new[] { "kept", "flared", "countered" })
        {
            WithSecret(Barrier, then);
            Expect("a Secret never shown is not seen, " + then, Count(Seen(), Barrier) == 0);
        }

        foreach (string then in new[] { "kept", "triggered" })
        {
            WithSecret(Barrier, then);
            var plain = Seen();
            string first = Decision();
            WithSecret(Barrier, then, true);
            var shifted = Seen();
            Expect("entity numbers differ, " + then,
                plain.P[plain.Current].Board[0].Id != shifted.P[shifted.Current].Board[0].Id);
            Expect("entity numbers do not change the decision, " + then, first == Decision());
        }

        // A Priest holds a Secret taken from the AI's deck.
        foreach (var mine in new[] { CardClass.HUNTER, CardClass.PALADIN })
        {
            string secret = mine == CardClass.HUNTER ? "EX1_610" : "EX1_130";
            New(mine, CardClass.PRIEST, true);
            End();
            Play(secret);
            End();
            sim = Seen();
            var belief = ClassicPlayer.Belief();
            belief.Update(sim, sim.Current);
            var world = new ClassicSim();
            bool sound = true;
            for (int seed = 0; seed < 100; seed++)
            {
                world.CopyFrom(sim);
                belief.Deal(world, sim.Current, seed);
                short got = world.P[1 - sim.Current].Secrets[0];
                sound &= ClassicCards.Secret[got] && ClassicCards.Class[got] == (byte)mine;
            }
            Expect("a Priest's face-down Secret is guessed from the " + mine + " Secrets",
                sim.P[1 - sim.Current].SecretCount == 1 && sound);
            Expect("the AI decides against a Priest's Secret, " + mine, !Decision().StartsWith("refused"));
        }
    }
}
