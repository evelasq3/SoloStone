using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Loader
{
    internal static partial class CardVersionHistory
    {
        private static void BuildCataclysm()
        {
            Add("CATA_479e",
                Original(() => new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1),
                    new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) }),
                Registered("35.2.2", "Patch 35.2.2 (2026-04-28): Flight Maneuvers no longer grants Health"));

            Add("CATA_560", Original(() => new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var plays = c.PlayHistory.Where(p => p.SourceCard.Cost == 1).Select(p => p.SourceCard).ToArray();
                        foreach (var card in plays)
                        {
                            if (g.State != State.RUNNING) break;
                            AutoPlayRules.Play(Entity.FromCard(c, card, zone: c.SetasideZone), s, preferEnemies: true);
                        }
                    })
                }),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): summon only the previously played 1-Cost minions"));

            Add("CATA_488", Original(() => new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new DamageTask(2, EntityType.ALLMINIONS_NOSOURCE) }
                }),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): increase Vulcanos damage to three"));

            Add("CATA_527t2",
                Original(() => NespirahEnthralled.UnshackledPower(allowColossal: true)),
                Registered("35.0.3", "Patch 35.0.3 (2026-04-02): Nespirah, Unshackled no longer generates Colossal Naga"));

            Add("CATA_EVENT_110t4",
                Original(() => new Power { PowerTask = EffectContext.Task(ctx => { ctx.RefreshMana(7); return TaskState.COMPLETE; }) }),
                Registered("35.4.2", "Patch 35.4.2 (2026-05-19): Bronze Aspect Essence refreshes 8 Mana Crystals instead of 7"));

            Add("CATA_EVENT_110t7",
                Original(() => new Power { PowerTask = EffectContext.Task(ctx => ctx.RunLegacy(new DamageTask(3, EntityType.OP_MINIONS, true))) }),
                Registered("35.4.2", "Patch 35.4.2 (2026-05-19): Storm Aspect Essence deals 4 damage instead of 3"));
        }
    }
}
