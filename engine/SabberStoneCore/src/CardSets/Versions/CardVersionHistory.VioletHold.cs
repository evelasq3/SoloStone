using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Loader
{
    internal static partial class CardVersionHistory
    {
        private static void BuildVioletHold()
        {
            Add("JAIL_881",
                Original(() => ArcaneTripwire.WithDamage(5)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Arcane Tripwire splits 4 damage instead of 5"));

            Add("JAIL_881t",
                Original(() => ArcaneTripwire.TrippedWithDamage(5)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Tripped Arcane Tripwire splits 4 damage instead of 5"));

            Power counterfeit = null;
            Add("JAIL_504",
                Original(() => counterfeit ??= AyaLotusKingpin.CounterfeitCoins("client/JAIL_504/original", 2)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Aya gives three counterfeit Coins instead of two"));

            Add("JAIL_430",
                Original(_ => AzalinaSoulsever.SetsStartingHealth = false),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Azalina sets starting Health to 40"));

            Add("JAIL_307",
                Original(() => new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                    new DamageTask(c.DeckZone.Count >= 25 ? 4 : 2, EntityType.ALLMINIONS, true).Process(g, c, s, t, stack)) }),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Crowd Control hits twice and large decks reduce its cost"));

            Add("JAIL_399",
                Original(() => ImpGangStooge.WithCount(1)),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Imp Gang Stooge puts two 8/8 Demons below the deck instead of one 9/9"));

            Add("JAIL_200",
                Original(() => InfestTheScullery.WithCount(1)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): summon two minions instead of one"));

            Add("JAIL_719",
                Original(() => IridaSinseeker.SendToVoid(leaveOne: false)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Irida leaves one card outside the Void"));

            Add("JAIL_470",
                Original(card =>
                {
                    card.ReplaceHistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, HeldShots);
                    card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                        SplitHits.Inline(g, c, s, HeldShots((IPlayable)s),
                            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2), deathProcessing: true)) };
                }),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Troublemaker counts the deck too and deals 1 per shot instead of 2"));

            Add("JAIL_321",
                Original(() => TricksyImproviser.WithCount(1)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Tricksy Improviser casts two Mage Secrets instead of one"));

            Add("JAIL_733", Registered(),
                From("36.0.3", "Patch 36.0.3 (2026-07-21): Vicious Voidscale also gives a Void Soul on Battlecry",
                    () => new Power
                    {
                        PowerTask = new AddCardTo("JAIL_732", EntityType.HAND),
                        DeathrattleTask = new AddCardTo("JAIL_732", EntityType.HAND)
                    }),
                Registered("36.2.0", "Patch 36.2.0 (2026-08-04): Vicious Voidscale loses its Battlecry"));

            Add("JAIL_421",
                Original(card => SwapRules.DeclareDamageSummon(card, 3)),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Warptooth needs four damaged characters instead of three"));

            Add("JAIL_800e",
                Original(card => MugZee.ConfigureDiscount(card, 0)),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Mug's Magic unlocks on Turn 3"));

            Add("JAIL_800hp1",
                Original(_ => MugZee.LockTurns = 0),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): Mug's Magic unlocks on Turn 3"));

            Add("JAIL_454",
                Original(() => EmergencySurgery.WithCount(3)),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Emergency Surgery summons four Undead instead of three"));
        }

        private static int HeldShots(IPlayable source)
        {
            var query = source.Game.HistoryFacts.Query;
            return 1 + query.Residences(source.Id, Zone.HAND).Where(r => r.ControllerId == source.Controller.Id)
                .Sum(r => query.Payments(r.Window).Count(payment => payment.ControllerId == source.Controller.Id
                    && payment.ActionKind == HistoryPaymentKind.Play && payment.EntityId != source.Id && payment.Mana == 2));
        }
    }
}
