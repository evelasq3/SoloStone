using SabberStoneCore.Triggers;
using SabberStoneCore.Identity;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Kettle;
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class DarkmoonFaireCards
    {
        private delegate void Registration(int dbf, string id, ISimpleTask task = null, string upgrade = null,
            Action<Card> configure = null);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Register(int dbf, string id, ISimpleTask task = null, string upgrade = null,
                Action<Card> configure = null)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    if (task != null || card.ChooseOne) card.Power = new Power { PowerTask = task };
                    if (upgrade != null) CorruptRules.Declare(card, upgrade);
                    configure?.Invoke(card);
                });
            }

            Neutrals(Register);
            DemonHunterDruid(Register);
            HunterMage(Register);
            PaladinPriestRogue(Register);
            ShamanWarlockWarrior(Register);
            Races(Register);
            Register(61462, "DMF_061", upgrade: "DMF_061t");
            Register(61463, "DMF_061a", new DrawTask());
            Register(61464, "DMF_061b", new SummonTask("DMF_061t2"));
            Register(61466, "DMF_061t", ComplexTask.DrawAfter(new SummonTask("DMF_061t2")));
            Register(61465, "DMF_061t2");
            Register(61271, "DMF_248", upgrade: "DMF_248t");
            Register(61272, "DMF_248t");

            ISimpleTask Disaster(int count) => ComplexTask.Create(
                new RandomTask(count, EntityType.OP_MINIONS), new DestroyTask(EntityType.STACK));
            Register(61254, "DMF_117", Disaster(1), "DMF_117t");
            Register(61666, "DMF_117t", Disaster(2), "DMF_117t2");
            Register(61667, "DMF_117t2", Disaster(3));

            // Upgrades whose keywords and stats are entirely on the new printing.
            Register(61581, "DMF_064", upgrade: "DMF_064t");
            Register(62076, "DMF_064t");
            Register(61639, "DMF_073", upgrade: "DMF_073t");
            Register(61638, "DMF_073t");
            Register(61670, "DMF_078", upgrade: "DMF_078t");
            Register(61671, "DMF_078t");
            Register(61674, "DMF_080", upgrade: "DMF_080t");
            Register(61675, "DMF_080t");
            Register(61679, "DMF_083", upgrade: "DMF_083t");
            Register(61688, "DMF_083t");
            Register(61268, "DMF_184", upgrade: "DMF_184t");
            Register(61277, "DMF_184t");
            Register(61269, "DMF_247", upgrade: "DMF_247t");
            Register(61270, "DMF_247t");
            Register(61168, "DMF_517", upgrade: "DMF_517a");
            Register(61630, "DMF_517a");
            Register(61963, "YOP_025", upgrade: "YOP_025t");
            Register(63080, "YOP_025t");

            void Statue(Card card) => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "DMF_082e")
            };
            Register(61677, "DMF_082", upgrade: "DMF_082t", configure: Statue);
            Register(61678, "DMF_082t", configure: Statue);
            Register(63484, "DMF_082e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.Attack_N(1)));
            void Libram(Card card) => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller[BlackTemple.BtPaladinCards.LibramDiscount])
            };
            Register(61949, "YOP_011", upgrade: "YOP_011t", configure: Libram);
            Register(61981, "YOP_011t", configure: Libram);

            void Slots(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            Register(61218, "DMF_244", new SummonTask("CS2_101t", 3), "DMF_244t", Slots);
            Register(61219, "DMF_244t", new SummonTask("CS2_101t", 5), configure: Slots);
            Register(61225, "DMF_703", new SummonTask("DMF_703t2"), "DMF_703t");
            Register(63268, "DMF_703t", new SummonTask("DMF_703t2", 2));
            Register(63269, "DMF_703t2");
            ISimpleTask Spirits(int cost) => ComplexTask.Create(new RandomMinionTask(GameTag.COST, cost), new SummonTask());
            Register(61283, "DMF_186", Spirits(4), "DMF_186a", Slots);
            Register(61668, "DMF_186a", Spirits(7), configure: Slots);

            void Character(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
            void MinionTarget(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            Register(61177, "DMF_101", new DamageTask(3, EntityType.TARGET), "DMF_101t", MinionTarget);
            Register(61290, "DMF_101t", new DamageTask(12, EntityType.TARGET), configure: MinionTarget);
            Register(60979, "DMF_174", new HealTask(4, EntityType.TARGET), "DMF_174t", Character);
            Register(61623, "DMF_174t", new DamageTask(4, EntityType.TARGET), configure: Character);
            void SpellTarget(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            Register(61223, "DMF_701", new DamageTask(4, EntityType.TARGET, spellDmg: true), "DMF_701t", SpellTarget);
            Register(61655, "DMF_701t", ComplexTask.Create(new DamageTask(4, EntityType.TARGET, spellDmg: true),
                new DamageTask(2, EntityType.OP_MINIONS, spellDmg: true)), configure: SpellTarget);

            void PoisonTarget(Card card) => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            Register(61953, "YOP_015", new AddEnchantmentTask("YOP_015e", EntityType.TARGET), "YOP_015t", PoisonTarget);
            Register(62001, "YOP_015t", ComplexTask.Create(new AddEnchantmentTask("YOP_015e", EntityType.TARGET),
                new AddEnchantmentTask("YOP_015e", EntityType.WEAPON)), configure: PoisonTarget);
            Register(62002, "YOP_015e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.Attack_N(2)));
            Register(61602, "DMF_730", new AddEnchantmentTask("DMF_730e", EntityType.HERO), "DMF_730t");
            Register(61608, "DMF_730t", ComplexTask.Create(new AddEnchantmentTask("DMF_730e", EntityType.HERO), new ArmorTask(6)));
            Register(61607, "DMF_730e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.Attack_N(4), true));

            ISimpleTask Beasts(string enchant) => ComplexTask.Create(new IncludeTask(EntityType.HAND),
                new FilterStackTask(SelfCondition.IsRace(Race.BEAST)), new AddEnchantmentTask(enchant, EntityType.STACK));
            Register(61846, "DMF_090", Beasts("DMF_090e"), "DMF_090t");
            Register(61848, "DMF_090t", Beasts("DMF_090e2"));
            Register(61938, "DMF_090e", configure: c => c.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Register(64463, "DMF_090e2", configure: c => c.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            ISimpleTask Tutor(bool rush, string enchant = null) => new CustomTask((g, c, s, t, stack) =>
            {
                var options = c.DeckZone.OfType<Minion>().Where(m => !rush || m.IsRush).ToArray();
                if (options.Length == 0) return;
                if (options.Length > 1) g.OnRandomHappened(true);
                var pick = options[options.Length == 1 ? 0 : g.Random.Next(options.Length)];
                var drawn = Generic.DrawBlock(c, pick);
                if (enchant != null && drawn is Minion && drawn.Zone == c.HandZone)
                    Generic.AddEnchantmentBlock(g, Cards.FromId(enchant), (IPlayable)s, drawn);
            });
            Register(61435, "DMF_054", Tutor(false), "DMF_054t");
            Register(62151, "DMF_054t", Tutor(false, "DMF_054e"));
            Register(66622, "DMF_054e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.ReduceCost(2)));
            Register(61249, "DMF_526", Tutor(true), "DMF_526a");
            Register(61427, "DMF_526a", Tutor(true, "DMF_526e"));
            Register(61250, "DMF_526e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, false,
                Effects.Attack_N(2), Effects.Health_N(1)));

            ISimpleTask Fragments() => new CustomTask((g, c, s, t, stack) =>
                ScholomanceRogueWarlockCards.ShuffleSoulFragments(g, c, s, 2));
            Register(61941, "YOP_003", Fragments(), "YOP_003t");
            Register(61976, "YOP_003t", ComplexTask.Create(Fragments(), new DrawTask()));
            ISimpleTask Tickatus(bool opponent) => new CustomTask((g, c, s, t, stack) =>
            {
                var owner = opponent ? c.Opponent : c;
                for (int i = 0; i < 5 && owner.DeckZone.Count > 0; i++)
                    owner.GraveyardZone.Add(owner.DeckZone.Remove(owner.DeckZone.TopCard));
            });
            Register(61646, "DMF_118", Tickatus(false), "DMF_118t");
            Register(62039, "DMF_118t", Tickatus(true));
            ISimpleTask Clowns(int count) => new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                    new SummonCopyTask(EntityType.SOURCE).Process(g, c, s, t, stack);
            });
            Register(60926, "DMF_163", Clowns(2), "DMF_163t");
            Register(61624, "DMF_163t", Clowns(6));
            Register(61685, "DMF_124", upgrade: "DMF_124t");
            Register(62074, "DMF_124t", upgrade: "DMF_124t");

            Register(61945, "YOP_007", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var held in c.HandZone.Concat(c.DeckZone).ToArray())
                    if (held.Card[(GameTag)1524] != 0 || held.Card[(GameTag)1551] != 0)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("YOP_007e"), (IPlayable)s, held);
            }));
            Register(67372, "YOP_007e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.ReduceCost(2)));
            Register(61308, "DMF_188", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var play in c.PlayHistory.Where(entry => entry.SourceCard[(GameTag)1551] != 0).ToArray())
                {
                    if (c.HandZone.IsFull) break;
                    var copy = Generic.DrawCard(c, play.SourceCard);
                    if (copy?.Zone == c.HandZone)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_188e2"), (IPlayable)s, copy);
                }
            }), configure: c => c.ConsumesHistory = true);
            Register(62047, "DMF_188e2", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.SetCost(0), true));

            Register(61291, "DMF_105", new DecisionSpellTask("wild/DMF_105/v1", Secrets(), CastSecret()), "DMF_105t");
            Register(61292, "DMF_105t", new DecisionSpellTask("wild/DMF_105t/v1", Secrets(), CastSecret(), Secrets(), CastSecret()));

            Register(63280, "DMF_074a");
            Register(63281, "DMF_074b");
            Register(61640, "DMF_074", new DecisionBattlecryTask("wild/DMF_074/v1",
                new DiscoverThenContinueTask("DMF_074a", "DMF_074b"),
                new CustomTask((g, c, s, t, stack) =>
                {
                    if (stack.Playables.Count == 1)
                        BoardRotationRules.RotateMinions(c, s, stack.Playables[0].Card.IsSameCardAs(Cards.FromId("DMF_074a")));
                })));

            var missile = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1);
            ISimpleTask Volley(int count) => new CustomTask((g, c, s, t, stack) =>
                SplitHits.Inline(g, c, s, s is Spell spell ? SpellDamageRules.Amount(spell, count) : count,
                    missile, deathProcessing: false));
            Register(61503, "DMF_254", Volley(30), configure: card =>
                StartOfGameRules.Declare(card, BreakApart, neverOpening: true));
            ISimpleTask Piece(ISimpleTask effect) => ComplexTask.Create(effect, new CustomTask(Reassemble));
            Register(61873, "DMF_254t3", Piece(Volley(7)));
            Register(61874, "DMF_254t4", Piece(new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true)));
            Register(61875, "DMF_254t5", Piece(new SummonTask("DMF_254t5t")), configure: Slots);
            Register(61879, "DMF_254t5t");
            Register(61877, "DMF_254t7", Piece(new DestroyTask(EntityType.TARGET)), configure: PoisonTarget);

            Register(61437, "DMF_056", new CustomTask((g, c, s, t, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    if (!(Generic.Draw(c) is Playable drawn) || drawn.Zone != c.HandZone) continue;
                    var actor = Enchantment.GetInstance(c, (IPlayable)s, drawn, Cards.FromId("DMF_056e"));
                    CostRules.AddPaymentOverride(drawn, CostPaymentKind.Health, enchantmentId: actor.Id);
                }
            }));
            Register(61440, "DMF_056e", configure: card => card.Power = new Power());
            Register(61136, "DMF_230");
            Register(61950, "YOP_012");
            Register(61222, "DMF_700", new TransformMinionTask(EntityType.ALLMINIONS, 0));
            Register(61157, "DMF_514", configure: card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 3; i++) Shuffle(c, s, "DMF_514t");
                })
            });
            Register(61591, "DMF_514t", configure: card =>
            {
                var summon = new SummonTask("DMF_514t2");
                card.Power = new Power { PowerTask = summon, TopdeckTask = ComplexTask.DrawAfter(summon) };
            });
            Register(61592, "DMF_514t2");
            Register(61885, "DMF_534", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var minion in c.DeckZone.OfType<Minion>().ToArray())
                {
                    int cost = minion.Cost, attack = minion.AttackDamage;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_534e"), (IPlayable)s, minion, cost);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_534e2"), (IPlayable)s, minion, attack);
                }
            }));
            Register(66865, "DMF_534e", configure: card => card.Power = new Power
                { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } });
            void DynamicCost(Card card) => card.Power = new Power
                { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
            Register(66867, "DMF_534e2", configure: DynamicCost);
            Register(61588, "DMF_108e", configure: DynamicCost);
            Register(61587, "DMF_108", new CustomTask((g, c, s, t, stack) =>
            {
                var pool = Cards.RandomPool(g, PoolDestination.Other, s, c).All
                    .Where(card => card.Type == CardType.SPELL).ToLookup(card => card.Cost);
                foreach (var spell in c.DeckZone.OfType<Spell>().ToArray())
                {
                    int cost = spell.Cost;
                    var options = pool[Math.Min(10, cost + 3)].ToArray();
                    if (options.Length == 0) continue;
                    g.OnRandomHappened(true);
                    Generic.ChangeEntityBlock(c, spell, options[g.Random.Next(options.Length)], true);
                    Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_108e"), (IPlayable)s, spell, cost);
                }
            }));
            Register(61842, "DMF_089", new CustomTask((g, c, s, t, stack) =>
            {
                if (c.BoardZone.IsFull) return;
                var options = c.DeckZone.OfType<Minion>().ToArray();
                if (options.Length == 0) return;
                g.OnRandomHappened(true);
                var attacker = options[g.Random.Next(options.Length)];
                c.DeckZone.Remove(attacker);
                Generic.SummonBlock(g, attacker, -1, s);
                if (attacker.Zone != c.BoardZone || attacker.Untouchable) return;
                BlackTemple.BlackTempleCards.ForceAttack(g, attacker, c.Opponent.Hero);
                if (attacker.Zone == c.BoardZone) attacker.Destroy();
            }));
            Register(61944, "YOP_006", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion attacker)) return;
                for (int i = 0; i < 30 && attacker.Zone.Type == Zone.PLAY && !attacker.IsDead && !attacker.ToBeDestroyed && !attacker.Untouchable; i++)
                {
                    var others = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(m => m != attacker && !m.IsDead && !m.ToBeDestroyed).ToArray();
                    if (others.Length == 0) break;
                    g.OnRandomHappened(true);
                    BlackTemple.BlackTempleCards.ForceAttack(g, attacker, others[g.Random.Next(others.Length)]);
                    g.DeathProcessingAndAuraUpdate();
                }
            }), configure: card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));
            Register(61208, "DMF_116", new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion victim) || !(s is Minion copy)) return;
                new TransformCopyTask().ProcessBoardState(g, c, copy, victim, preserveBoardState: true);
                Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_116e"), copy, copy);
                new SilenceTask(EntityType.TARGET).Process(g, c, copy, victim, stack);
            }), configure: card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
                { { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } }));
            Register(63585, "DMF_116e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, false,
                Effects.SetAttack(4), Effects.SetMaxHealth(4)));

            Register(61450, "DMF_058", new CustomTask((g, c, s, t, stack) =>
                RepeatRules.Grant(c, (IPlayable)s, "DMF_058e")));
            Register(61458, "DMF_058e", configure: card =>
            {
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power();
            });
            Register(61702, "DMF_087", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion m && m.Health < 0),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion m && m.Health < 0)
                            c.Opponent.Hero.TakeDamage((IPlayable)s, -m.Health);
                    })
                }
            });
            Register(61617, "DMF_065t", new AddEnchantmentTask("DMF_065e", EntityType.TARGET), configure: PoisonTarget);
            Register(61618, "DMF_065e", configure: card => BlackTemple.BlackTempleCards.ConfigureEnchant(card, false,
                Effects.Attack_N(1), Effects.Health_N(1)));
            Register(61616, "DMF_065", new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var owner in new[] { c, c.Opponent })
                    for (int i = 0; i < 2; i++) Generic.DrawCard(owner, Cards.FromId("DMF_065t"));
            }));
            Register(61955, "YOP_017", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(draw => draw.Controller.NumCardsDrawnThisTurn == 2
                        && draw.Game.IdEntityDic.TryGetValue(draw.Id, out var live)
                        && live.Zone == draw.Controller.HandZone),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t != null && g.IdEntityDic.TryGetValue(t.Id, out var live)
                            && live.Zone == c.Opponent.HandZone)
                            Generic.ChangeEntityBlock(c.Opponent, live, Cards.FromId("DMF_065t"), true);
                    }))
                }
            });
            Register(61187, "DMF_236", configure: card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    FastExecution = true,
                    Condition = new SelfCondition(p => p is Spell original && !original.IsCountered),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(t is Spell original) || original.IsCountered) return;
                        int cost = Math.Max(0, original[GameTag.TAG_LAST_KNOWN_COST_IN_HAND]);
                        original[GameTag.CANT_PLAY] = 1;
                        g.Facts.SpellCountered(original, s);
                        Trigger.InvalidateAll(g);
                        new CastRandomSpellTask(card => card.Cost == cost).Process(g, original.Controller, original, null, new TaskStack());
                    }))
                }
            });

            Register(61273, "DMF_249", new CustomTask((g, c, s, t, stack) =>
            {
                var first = Generic.Draw(c);
                var second = Generic.Draw(c);
                if (first?.Zone == c.HandZone && second?.Zone == c.HandZone)
                {
                    // Track the two physical draws privately, including across saved games.
                    var mark = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("DMF_249e"));
                    mark[PayloadRules.Link] = first.Id;
                    mark[PayloadRules.Value] = second.Id;
                    mark.Power.Trigger.Activate(mark);
                }
            }));
            Register(63537, "DMF_249e", configure: card =>
            {
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                Trigger.SurviveCounteredPlay(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment mark) || t == null) return;
                        const GameTag first = PayloadRules.Link;
                        const GameTag second = PayloadRules.Value;
                        if (mark[first] == t.Id) mark[first] = 0;
                        else if (mark[second] == t.Id) mark[second] = 0;
                        else return;
                        if (mark[first] != 0 || mark[second] != 0) return;
                        mark.Remove();
                        Generic.Draw(c);
                        Generic.Draw(c);
                    })
                }};
            });
            const int WaveMemberTagBase = 0x62000000;
            Register(61130, "DMF_224", new CustomTask((g, c, s, t, stack) =>
            {
                int count = Math.Min(7, c.BoardZone.FreeSpace);
                if (count == 0) return;
                var group = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("DMF_224e"), 0);
                var before = new HashSet<int>(c.BoardZone.Interactable.Select(m => m.Id));
                int spawned = 0;
                for (int i = 0; i < count && !c.BoardZone.IsFull; i++)
                {
                    var token = (Minion)Entity.FromCard(c, Cards.FromId("BT_036t"), new EntityData
                        { [GameTag.CREATOR] = group.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
                    Generic.SummonBlock(g, token, -1, s);
                    spawned++;
                }
                var wave1 = c.BoardZone.Interactable.Where(m => !before.Contains(m.Id) && m[GameTag.CREATOR] == group.Id).ToArray();
                if (wave1.Length == 0)
                {
                    var creator = group.Creator;
                    group.Remove();
                    if (spawned > 0) new SummonTask("BT_036t", 7).Process(g, c, creator, null, stack);
                    return;
                }
                foreach (var m in wave1) group[(GameTag)(WaveMemberTagBase + m.Id)] = 1;
                group[GameTag.TAG_SCRIPT_DATA_NUM_1] = wave1.Length;
                group.Power.Trigger.Activate(group);
            }), configure: Slots);
            Register(61145, "DMF_224e", configure: card =>
            {
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment group) || !(t is Minion token)) return;
                        var memberTag = (GameTag)(WaveMemberTagBase + token.Id);
                        if (group[memberTag] == 0) return;
                        group.NativeTags.Remove(memberTag);
                        if (--group[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return;
                        var creator = group.Creator;
                        group.Remove();
                        new SummonTask("BT_036t", 7).Process(g, c, creator, null, stack);
                    })
                }};
            });

            Register(60445, "DMF_004", new CustomTask(SpinWheel), configure: card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(WheelReady);
            });
            Register(62081, "DMF_004t1", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 1)));
            Register(62083, "DMF_004t2", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 2)));
            Register(62085, "DMF_004t3", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 3)));
            Register(62086, "DMF_004t4", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 4)));
            Register(62087, "DMF_004t5", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 5)));
            Register(62088, "DMF_004t6", new CustomTask((g, c, s, t, stack) => WheelResult(g, c, s, stack, 6)));
            Register(62082, "DMF_004t1e", configure: c => BlackTemple.BlackTempleCards.ConfigureEnchant(c, Effects.SetCost(0), true));
            Register(63035, "DMF_004t5e", configure: c => c.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true }
            });
        }

        private static bool WheelReady(IPlayable p) => PlayerCasts(p.Controller) >= 10;

        private static int PlayerCasts(Controller c) => c.Game.HistoryFacts.Query.Casts().Count(f =>
            f.ControllerId == c.Id && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed);

        private static void SpinWheel(Game g, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (PlayerCasts(c) < 10) return;
            g.OnRandomHappened(true);
            int result = 1 + g.Random.Next(100) / 19;
            // The wheel reads its segment on Yogg's first sub-spell before
            // the automatic spell resolves the actual outcome.
            // The one-based wheel order starts with Hand of Fate. Mysterybox
            // occupies the fourth slot even though it is the first spell token.
            int segment = result == 1 ? 4 : result <= 4 ? result - 1 : result;
            // The wheel actor also reads its destination from the source entity.
            if (g.History && g.PowerHistory?.Enabled == true)
            {
                g.PowerHistory.Add(PowerHistoryBuilder.TagChange(source.Id, GameTag.FX_DATANUM_1, segment));
                using (g.PowerHistory.CardSubSpell("DMF_004", source.Id))
                    g.PowerHistory.SelectEffect(segment);
            }
            var spell = (Spell)Entity.FromCard(c, Cards.FromId("DMF_004t" + result), new EntityData
            {
                [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            Generic.CastAutomaticSpell(c, g, spell, null, 0);
        }

        private static void WheelResult(Game g, Controller c, IEntity s, TaskStack stack, int result)
        {
            bool Active() => !c.Hero.IsDead && !c.Opponent.Hero.IsDead && g.State != State.COMPLETE;
            switch (result)
            {
                case 1:
                    int count = PlayerCasts(c);
                    for (int i = 0; i < count && Active(); i++)
                    {
                        new CastRandomSpellTask().Process(g, c, s, null, new TaskStack());
                        g.DeathProcessingAndAuraUpdate();
                    }
                    break;
                case 2:
                    var spells = RandomCardTask.GetCardList(s, CardType.SPELL, controller: c);
                    for (int i = c.HandZone.FreeSpace; i > 0 && spells.Count > 0; i--)
                    {
                        g.OnRandomHappened(true);
                        var copy = Generic.DrawCard(c, spells[g.Random.Next(spells.Count)]);
                        if (copy?.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_004t1e"), (IPlayable)s, copy);
                    }
                    break;
                case 3:
                    var pool = Cards.RandomPool(g, PoolDestination.Other, s, c).All
                        .Where(card => card.Type == CardType.MINION).ToArray();
                    foreach (var owner in new[] { c, c.Opponent })
                    {
                        for (int i = owner.BoardZone.FreeSpace; i > 0 && pool.Length > 0 && !owner.BoardZone.IsFull; i--)
                        {
                            g.OnRandomHappened(true);
                            var minion = (Minion)Entity.FromCard(owner, pool[g.Random.Next(pool.Length)]);
                            Generic.SummonBlock(g, minion, -1, s);
                        }
                    }
                    foreach (var minion in c.BoardZone.Interactable.ToArray()) Effects.Rush.ApplyTo(minion);
                    break;
                case 4:
                    for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                    {
                        var targets = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                        if (targets.Length == 0) break;
                        g.OnRandomHappened(true);
                        new ControlTask(EntityType.TARGET).Process(g, c, s, targets[g.Random.Next(targets.Length)], stack);
                    }
                    break;
                case 5:
                    g.IdEntityDic.TryGetValue(s[GameTag.CREATOR], out var yogg);
                    var victims = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                        .Where(m => m != yogg && !m.IsDead && !m.ToBeDestroyed).ToArray();
                    int attack = AttributeArithmetic.Clamp(victims.Sum(m => (long)m.AttackDamage));
                    int health = AttributeArithmetic.Clamp(victims.Sum(m => (long)m.Health));
                    foreach (var victim in victims) victim.Destroy();
                    if (yogg is Minion eater && eater.Zone == c.BoardZone && victims.Length != 0)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_004t5e"), (IPlayable)s, eater, attack, health);
                    break;
                case 6:
                    // As with the Dungeon Run rod, cap repeated prevention when neither hero can die.
                    for (int i = 0; i < 60 && Active(); i++)
                    {
                        var pyro = (Spell)Entity.FromCard(c, Cards.FromId("EX1_279"));
                        var target = pyro.GetRandomValidTarget();
                        if (target == null) break;
                        g.OnRandomHappened(true);
                        Generic.CastAutomaticSpell(c, g, pyro, target, 0);
                        g.DeathProcessingAndAuraUpdate();
                    }
                    break;
            }
        }

        private static readonly string[] Pieces = { "DMF_254t3", "DMF_254t4", "DMF_254t5", "DMF_254t7" };

        private static void BreakApart(IPlayable source)
        {
            var c = source.Controller;
            if (source.Zone != c.DeckZone && source.Zone != c.HandZone) return;
            source[ShatterRules.PrivateHandOwner] = c.PlayerId;
            CardStateBoundary.EnrollAttachments(source);
            c.SetasideZone.Add(source.Zone.Remove(source));
            source[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
            if (c.Game.History) c.Game.PowerHistory.Add(new PowerHistoryHideEntity
                { EntityID = source.Id, Zone = Zone.REMOVEDFROMGAME });
            foreach (string part in Pieces) Shuffle(c, source, part);
        }

        private static void Shuffle(Controller c, IEntity source, string id)
        {
            if (c.DeckZone.IsFull) return;
            var card = Entity.FromCard(c, Cards.FromId(id), new EntityData
            {
                [GameTag.ZONE] = (int)Zone.DECK, [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            // Reformation reads the DECK FULL inside its own scope. Body's slot
            // is a ritual, so use Eye's reformation slot for every last piece.
            if (id == "DMF_254")
                Generic.ShuffleIntoDeck(c, source, card, animateGenerated: true, revealGenerated: true,
                    alreadyHidden: false, shuffleEffectCard: "DMF_254t3");
            else Generic.ShuffleIntoDeck(c, source, card);
        }

        private static void Reassemble(Game g, Controller c, IEntity s, IPlayable target, TaskStack stack)
        {
            var missing = new HashSet<Card>(Pieces.Select(id => Cards.FromId(id)), CardIdentity.Comparer);
            foreach (var cast in g.HistoryFacts.Query.Casts())
            {
                if (cast.ControllerId != c.Id || !cast.DefinitionKnown ||
                    cast.Outcome != HistoryCastOutcome.Completed) continue;
                missing.Remove(cast.Definition.ReadDefinition());
            }
            if (missing.Count == 1 && missing.Contains(s.Card)) Shuffle(c, s, "DMF_254");
        }

        private static Card[] SecretPool(Controller c, IEntity s, bool excludeActive = true)
        {
            var pool = RandomCardTask.GetCardList(s, CardType.SPELL, c.HeroClass, controller: c)
                .Where(card => card.IsSecret).ToArray();
            if (pool.Length == 0 && c.HeroClass != s.Card.Class)
                pool = RandomCardTask.GetCardList(s, CardType.SPELL, s.Card.Class, controller: c)
                    .Where(card => card.IsSecret).ToArray();
            return excludeActive ? pool.Where(card => !c.SecretZone.HasSameCard(card)).ToArray() : pool;
        }

        private static ISimpleTask Secrets() => new DiscoverThenContinueTask((g, c, s, stack) =>
        {
            if (c.SecretZone.IsFull) return Array.Empty<Card>();
            var pool = SecretPool(c, s);
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
        }, DiscoverRealRules.PrepareDiscover);

        private static ISimpleTask CastSecret() => new CustomTask((g, c, s, t, stack) =>
        {
            if (stack.Playables.FirstOrDefault() is Spell pick && !c.SecretZone.IsFull &&
                !c.SecretZone.HasSameCard(pick.Card) && Generic.RemoveFromZone(c, pick))
                Generic.CastAutomaticSpell(c, g, pick, null, 0);
        });
    }
}
