using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Loader
{
    internal static partial class CardVersionHistory
    {
        private static void Build()
        {
            foreach (var id in new[] { "AT_011", "CFM_606" })
                Add(id, Original(card =>
                {
                    card.Power = new Power();
                    HealingRules.DeclareOverheal(card, id == "AT_011"
                        ? new AddEnchantmentTask("AT_011e", EntityType.SOURCE)
                        : new SummonTask("CFM_606t", SummonSide.RIGHT));
                }), Registered(CardVersions.MainFile, "Preserve the main file's registered healing scripts"));

            Add("EX1_323",
                Original(CardSets.Client.Core2026.LordJaraxxus.Configure),
                Registered(CardVersions.MainFile, "The main file keeps the original Lord Jaraxxus minion"));

            Add("EX1_614",
                Original(() => new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new SummonTask("EX1_614t", SummonSide.RIGHT)
                } }),
                Registered(CardVersions.MainFile, "The main file's Xavius triggers whenever a card is played"));

            Add("LOOT_412",
                Original(() => new Power
                {
                    DeathrattleTask = ComplexTask.Create(new IncludeTask(EntityType.HAND),
                        new FilterStackTask(SelfCondition.IsMinion), new RandomTask(1, EntityType.STACK),
                        new CopyTask(EntityType.STACK, Zone.PLAY, entryEnchantment: "LOOT_412e"))
                }),
                Registered(CardVersions.MainFile, "The registered Kobold Illusionist moves the original out of hand"));

            Add("EDR_271",
                Original(() => new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(spell => spell.Card[GameTag.SPELL_SCHOOL] == 4),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var spell = g.CurrentEventData.EventSource.Card;
                        int position = s is Minion source && source.Zone == c.BoardZone ? source.ZonePosition + 1 : c.BoardZone.SlotCount;
                        if (c.BoardZone.IsFull) return;
                        // An additional summon copies the first Treant's tags during board entry.
                        var treant = (Minion)Entity.FromCard(c, Cards.FromId("EDR_271t"), new EntityData
                        {
                            [GameTag.ZONE] = (int)Zone.PLAY,
                            [GameTag.DISPLAYED_CREATOR] = s.Id,
                            [GameTag.TAG_SCRIPT_DATA_NUM_1] = spell.AssetId
                        });
                        Generic.SummonBlock(g, treant, position, s);
                    })
                } }),
                Registered("37.0.0", "Patch 37.0.0 (2026-10-20): Grove Shaper no longer binds the Treant to the triggering spell"));

            Add("EDR_271t",
                Original(() => new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int dbf = s[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (dbf > 0) new EffectContext(g, c.Id, s.Id, stack: stack).AddToHand(Cards.FromAssetId(dbf).Id);
                }) }),
                Registered("37.0.0", "Patch 37.0.0 (2026-10-20): Treant of Life gives a random Nature spell"));

            Add("EDR_518",
                Original(() => new Power
                {
                    PowerTask = EffectContext.Task(ctx =>
                    {
                        ctx.Imbue();
                        return ctx.RunLegacy(new CustomTask((g, c, s, t, stack) =>
                        {
                            var minions = c.HandZone.OfType<Minion>().ToArray();
                            if (minions.Length == 0) return;
                            if (minions.Length > 1) g.OnRandomHappened(true);
                            var chosen = minions[g.Random.Next(minions.Length)];
                            CostRules.AddModifier(chosen, EffectOperator.SUB, 1);
                        }));
                    })
                }),
                Registered("35.2.0", "Patch 35.2.0 (2026-04-14): Living Garden targets a chosen minion in hand instead of a random one"));

            Add("TLC_222e", Original(() => new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) }),
                Registered("35.0.3", "Patch 35.0.3 (2026-04-02): Flight of the Firehawk gives +1/+1"));
            Add("TLC_233e", Original(() => new Power { Enchant = new Enchant(
                    Effects.Attack_N(1), Effects.Health_N(2), Effects.TauntEff) }),
                Registered("35.6.2", "Patch 35.6.2 (2026-06-11): Hatchery Helper gives one less Health"));

            Add("TLC_600",
                Original(() => WindpeakWyrm.WithDiscount(3)),
                Registered("36.6.3", "Patch 36.6.3 (2026-10-01): Windpeak Wyrm Kindred discount reduced from 3 to 2"));

            Add("GIL_836", Registered(),
                From("36.0.3", "Patch 36.0.3 (2026-07-21): remove the discount", DiscoverBattlecry),
                Registered("36.2.2", "Patch 36.2.2 (2026-08-18): restore the discount"));

            Add("AV_308",
                Original(() => new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var fel = c.HandZone.OfType<Spell>().Where(p => p.Card[GameTag.SPELL_SCHOOL] == 7).ToArray();
                        if (fel.Length == 0) return;
                        if (fel.Length > 1) g.OnRandomHappened(true);
                        var picked = fel[g.Random.Next(fel.Length)];
                        var copy = Entity.FromCard(c, picked.Card, new EntityData { [GameTag.ZONE] = (int)Zone.HAND, [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.AddHandPhase(c, copy);
                    })
                }),
                Registered("35.2.0", "Patch 35.2.0 (2026-04-14): Grave Defiler chooses a Fel spell in hand instead of copying a random one"));

            Add("GDB_457",
                Original(card => card.Tags[GameTag.NON_KEYWORD_ECHO] = 1),
                Registered("35.0.3", "Patch 35.0.3 (2026-04-02): Lightspeed changed from Repeatable this turn to Echo"));

            Add("RLK_803",
                Original(() => new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        CardSets.Client.Sets.Wild.MarchLichKingClassCards.RecastSpellsFromOutsideDeck(g, c, s))
                }),
                Registered("35.0.3", "Patch 35.0.3 (2026-04-02): Grand Magister Rommath limited to once per game"));

            Add("SW_075",
                Original(() => CardSets.Client.Sets.Wild.Stormwind.StormwindNeutralCards.SwordAfterBoarDeaths(7)),
                Registered("36.0.3", "Patch 36.0.3 (2026-07-21): Elwynn Boar requires 10 dead boars instead of 7"));

            // Reincarnate (FP1_025): any minion, Legendary ones too, until Patch 37.0.2 (2026-11-03).
            Add("FP1_025",
                Original(card => card.ClearTargetingPredicate()),
                Registered("37.0.2", "Patch 37.0.2 (2026-11-03): Reincarnate limited to non-Legendary minions (hearthstone.blizzard.com/en-us/news/24307311)"));

            Add("TIME_446",
                Original(() => TheEternalHold.WithCost(0)),
                Registered("35.6.2", "Patch 35.6.2 (2026-06-11): The Eternal Hold sets the next minion to 1 instead of 0"));
        }

        private static Power DiscoverBattlecry() => new Power { PowerTask = new DiscoverTask(DiscoverType.BATTLECRY) };
    }
}
