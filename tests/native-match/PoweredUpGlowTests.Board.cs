using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class PoweredUpGlowTests
{
    // Retail lights a card in play while its condition is met: through its controller's turn, also after it was used, and off when
    // the turn passes or it leaves play. The client shows that only on the human's own options, so the opponent's card stays dark.
    [GroupProof("powered-up-board", ProofKind.PoweredUp)]
    private static void RunBoardGlow()
    {
        VolcanoLightsOnItsControllersFireTurn();
        VolcanoStaysDarkWithoutItsOwnFire();
        OutcomeCases.Add("CATA_584");

        InPlayScenario("TIME_446", (f, met) => {
            foreach (var card in f.Player.DeckZone.Where(c => c is Minion).ToArray()) f.Player.SetasideZone.Add(f.Player.DeckZone.Remove(card));
            if (!met) SabberStoneCore.Actions.Generic.ShuffleIntoDeck(f.Player, f.Player,
                SabberStoneCore.Model.Entities.Entity.FromCard(f.Player, Cards.FromId("CS2_182")));
        }, f => {
            f.Process(ChooseTask.Pick(f.Player, f.Player.Choice.Choices[0]));
            return f.Game.IdEntityDic.Values.Any(e => e.Card.Id == "TIME_446e");
        });
        InPlayScenario("BE_561", (f, met) => f.Player.Hero.Armor = met ? 3 : 2,
            f => f.Player.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "BE_561t").AttackDamage == 6);
        InPlayScenario("PVPDR_DMF_DemonHunterp1", (f, met) => {
            if (met) f.Process(PlayCardTask.Any(f.Player, f.Draw("BT_480")));
        }, f => f.Player.Choice != null);
        string[] basicTotems = { "CS2_050", "CS2_051", "CS2_052", "CS2_058", "NEW1_009" };
        InPlayScenario("PVPDR_SCH_Shamanp1", (f, met) => f.Player.OverloadOwed = met ? 1 : 0,
            f => !basicTotems.Contains(f.Player.BoardZone.OfType<Minion>().Single().Card.Id));
    }

    // A location or Hero Power lights exactly when using it gives the conditional part of its text.
    private static void InPlayScenario(string id, System.Action<Fixture, bool> arrange, System.Func<Fixture, bool> conditional)
    {
        foreach (bool met in new[] { false, true })
        {
            var f = new Fixture();
            bool heroPower = Cards.FromId(id).Type == CardType.HERO_POWER;
            if (heroPower) new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId(id)).Process(f.Game, f.Player, f.Player.Hero, null);
            IPlayable card = heroPower ? f.Player.Hero.HeroPower : InPlay(id, f.Player);
            f.Flush();
            arrange(f, met);
            var preFlush = f.Match.SnapshotVisibleTransportTags(card);
            Check((preFlush.TryGetValue((int)GameTag.POWERED_UP, out int preActual) ? preActual : 0) == (met ? 1 : 0),
                id + " pre-flush snapshot expected " + (met ? 1 : 0) + ", got " + preActual);
            f.Flush();
            f.Expected(card, met ? 1 : 0, id + " in play, condition=" + met);
            f.Mana(10);
            f.Process(heroPower ? HeroPowerTask.Any(f.Player) : new ActivateLocationTask(f.Player, card));
            Check(conditional(f) == met, id + " conditional outcome disagrees with its glow=" + met);
        }
        OutcomeCases.Add(id);
    }

    private static BoardObject InPlay(string id, Controller owner) =>
        (BoardObject)SabberStoneCore.Model.Entities.Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static void CastAtEnemy(Fixture f, Controller caster, string id)
    {
        caster.BaseMana = 10; caster.UsedMana = 0;
        f.Process(PlayCardTask.SpellTarget(caster, SabberStoneCore.Actions.Generic.DrawCard(caster, Cards.FromId(id)), caster.Opponent.Hero));
    }

    private static void VolcanoLightsOnItsControllersFireTurn()
    {
        var f = new Fixture();
        var owner = f.Player;
        var volcano = InPlay("CATA_584", owner);
        f.Flush();
        f.Expected(volcano, 0, "volcano before a Fire spell");

        CastAtEnemy(f, owner, "CS2_029");
        f.Expected(volcano, 1, "volcano after a Fire spell");
        var second = InPlay("CATA_584", owner);
        f.Flush();
        f.Expected(second, 1, "volcano that arrives after the Fire spell");

        int damage = owner.Opponent.Hero.Damage;
        volcano[GameTag.EXHAUSTED] = 0;
        f.Process(new ActivateLocationTask(owner, volcano));
        Check(owner.Opponent.Hero.Damage == damage + 6, "lit volcano deals six");
        f.Expected(volcano, 1, "volcano stays lit after it was used");

        owner.BoardZone.Remove(second);
        owner.GraveyardZone.Add(second);
        var destroyedPreFlush = f.Match.SnapshotVisibleTransportTags(second);
        Check((destroyedPreFlush.TryGetValue((int)GameTag.POWERED_UP, out int destroyedActual) ? destroyedActual : 0) == 1,
            "destroyed volcano historical snapshot keeps published glow until reset flushes, got " + destroyedActual);
        f.Flush();
        f.Expected(second, 0, "destroyed volcano");

        f.Process(EndTurnTask.Any(owner));
        f.Expected(volcano, 0, "volcano on the other player's turn");
        f.Process(EndTurnTask.Any(owner.Opponent));
        f.Expected(volcano, 0, "volcano on the next own turn");
    }

    private static void VolcanoStaysDarkWithoutItsOwnFire()
    {
        var f = new Fixture();
        var volcano = InPlay("CATA_584", f.Player);
        var hand = f.Draw("CATA_584");
        CastAtEnemy(f, f.Player, "CS2_024");
        f.Expected(volcano, 0, "volcano after a Frost spell");
        CastAtEnemy(f, f.Player, "CS2_029");
        f.Expected(volcano, 1, "volcano after the Fire spell");
        f.Expected(hand, 0, "volcano in hand");

        f.Process(EndTurnTask.Any(f.Player));
        var theirs = InPlay("CATA_584", f.Game.Player2);
        CastAtEnemy(f, f.Game.Player2, "CS2_029");
        f.Expected(volcano, 0, "volcano after the opponent's Fire spell");
        f.Expected(theirs, 0, "the opponent's volcano");
    }
}
