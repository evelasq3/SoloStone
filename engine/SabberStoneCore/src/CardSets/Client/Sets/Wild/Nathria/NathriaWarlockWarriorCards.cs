using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static void ApplyWarlock(Action<int, string, Action<Card>> register)
        {
            // MAW_000 Imp-oster: Battlecry: Choose a friendly Imp. Transform into a copy of it.
            R(register, 79537, "MAW_000", card =>
            {
                Target(card, minion: true, optional: true, friendly: true, nonSelf: true, race: Race.DEMON);
                card.SourceTargetingPredicate = (_, chosen) => IsImp(chosen);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (s is Minion me && t is Minion imp && imp.Id != me.Id && Alive(me) && Alive(imp) && IsImp(imp))
                        new TransformCopyTask().Process(g, c, s, imp, k);
                }));
            });

            // MAW_001 / MAW_001e2 Arson Accusation: Choose a minion. Destroy it after your hero takes damage.
            RegisterAccusation(register, 79538, "MAW_001", 79610, "MAW_001e2", TriggerType.TAKE_DAMAGE,
                (g, e, t) => t is Hero h && h.Controller.PlayerId == e.ScriptTag1);

            // MAW_002 / MAW_002e Habeas Corpses: Discover a friendly minion to resurrect and give it Rush. It dies at end of turn.
            R(register, 79540, "MAW_002", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new DecisionSpellTask("client/MAW_002/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                        PickDistinct(g, DistinctCards(FriendlyDeadMinions(g, c)), 3),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen == null) return;
                        var m = SummonCard(g, c, s, chosen.Card);
                        if (m != null)
                        {
                            GainRush(m);
                            Buff(g, s, m, "MAW_002e");
                        }
                    })));
            });
            R(register, 79541, "MAW_002e", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.ALL,
                new DestroyTask(EntityType.TARGET), eitherTurn: true));

            // REV_239 Suffocating Shadows: When you play or discard this, destroy a random enemy minion.
            ISimpleTask destroyRandomEnemy = new CustomTask((g, c, s, t, k) =>
            {
                var victim = Pick(g, EnemyBoard(c));
                if (victim != null) victim.Destroy();
            });
            R(register, 76922, "REV_239", card => card.Power = new Power
            {
                PowerTask = destroyRandomEnemy,
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = destroyRandomEnemy
                }
            });

            // REV_240 / REV_240e Tome Tampering: Shuffle 1-Cost copies of cards in your hand into your deck, then discard your hand.
            R(register, 76921, "REV_240", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var hand = c.HandZone.Where(e => e.Id != s.Id).ToArray();
                foreach (var entry in hand)
                {
                    var copy = Entity.FromCard(c, entry.Card, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Generic.ShuffleIntoDeck(c, s, copy);
                    Buff(g, s, copy, "REV_240e");
                }
                foreach (var entry in hand)
                    if (entry.Zone == c.HandZone) Generic.DiscardBlock(c, entry);
            })));
            R(register, 79462, "REV_240e", card => SetEnchant(card, Effects.SetCost(1)));

            // REV_242 Flustered Librarian: Has +1 Attack for each Imp you control.
            R(register, 77057, "REV_242", card => card.Power = new Power
            {
                Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                    p => FriendlyBoard(p.Controller).Count(m => m.Id != p.Id && IsImp(m)))
            });

            // REV_244 / REV_244t Mischievous Imp: Battlecry: Summon a copy of this. Infuse (3): Summon two copies instead.
            InfuseRules.Register("REV_244", "REV_244t", 3);
            R(register, 77056, "REV_244", card => SetPower(card, new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT)));
            R(register, 78361, "REV_244t", card => SetPower(card, ComplexTask.Create(
                new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT),
                new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT))));

            // REV_245 Impending Catastrophe: Draw a card. Repeat for each Imp you control.
            R(register, 77055, "REV_245", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                int draws = 1 + FriendlyBoard(c).Count(IsImp);
                for (int i = 0; i < draws; i++) Generic.Draw(c);
            })));

            // REV_371 / REV_371e Vile Library (Location): Give a friendly minion +1/+1. Repeat for each Imp you control.
            R(register, 79147, "REV_371", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(t is Minion m) || !Alive(m)) return;
                        int count = 1 + FriendlyBoard(c).Count(IsImp);
                        for (int i = 0; i < count; i++) Buff(g, s, m, "REV_371e");
                    })
                }
            });
            R(register, 79434, "REV_371e", card => SetEnchant(card, Effects.AttackHealth_N(1)));

            // REV_372 / REV_372t Shadow Waltz: Summon a 3/5 Shadow with Taunt. If a minion died this turn, summon another.
            static bool MinionDiedThisTurn(IPlayable card) =>
                card.Game.HistoryFacts.Query.Deaths(card.Game.HistoryFacts.Query.ThisTurn).Any();
            R(register, 79108, "REV_372", card =>
            {
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                card.PoweredUpWhen(MinionDiedThisTurn);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    SummonId(g, c, s, "REV_372t");
                    if (MinionDiedThisTurn((IPlayable)s)) SummonId(g, c, s, "REV_372t");
                }));
            });
            R(register, 79109, "REV_372t");

            // REV_373 / REV_373t / REV_373e Lady Darkvein: Summon two 2/1 Shades. Each gains a Deathrattle to cast your last Shadow spell.
            R(register, 79111, "REV_373", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    var lastShadow = g.HistoryFacts.Query.Casts()
                        .Where(f => f.ControllerId == c.Id && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown
                            && f.Definition.ReadDefinition()[GameTag.SPELL_SCHOOL] == SchoolShadow)
                        .Select(f => f.Definition.ReadDefinition())
                        .LastOrDefault();
                    for (int i = 0; i < 2; i++)
                    {
                        var shade = SummonId(g, c, s, "REV_373t");
                        if (shade != null && lastShadow != null)
                        {
                            var stored = PayloadRules.StoreCard(shade, DarkveinSpellKey, lastShadow, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_373e"), s as IPlayable, shade, num1: stored.Id);
                        }
                    }
                }));
            });
            R(register, 79311, "REV_373t");
            R(register, 79320, "REV_373e", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var host = (s as Enchantment)?.Target ?? s;
                var stored = PayloadRules.Entries(host, DarkveinSpellKey).FirstOrDefault();
                if (stored == null) return;
                var spell = Entity.FromCard(c, stored.Card, new EntityData
                {
                    [GameTag.CREATOR] = host.Id,
                    [GameTag.DISPLAYED_CREATOR] = host.Id
                });
                AutoPlayRules.Play(spell, host);
            })));

            // REV_374 / REV_374e Shadowborn: Deathrattle: Reduce Cost of highest Cost Shadow spell in hand by (3).
            R(register, 79142, "REV_374", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var shadows = c.HandZone.Where(e => e is Spell && e.Card[GameTag.SPELL_SCHOOL] == SchoolShadow).ToArray();
                if (shadows.Length == 0) return;
                int maxCost = shadows.Max(e => e.Cost);
                var chosen = Pick(g, shadows.Where(e => e.Cost == maxCost));
                if (chosen != null) Buff(g, s, chosen, "REV_374e");
            })));
            R(register, 79573, "REV_374e", card => SetEnchant(card, Effects.ReduceCost(3)));

            // REV_835 / REV_835t / REV_835e Imp King Rafaam: Resurrect four friendly Imps. Infuse (5): Give your Imps +2/+2.
            ISimpleTask RafaamTask(bool infused) => new CustomTask((g, c, s, t, k) =>
            {
                var deadImps = FriendlyDeadMinions(g, c, IsImp);
                foreach (var imp in PickDistinct(g, deadImps, 4))
                    SummonCard(g, c, s, imp);
                if (infused)
                {
                    foreach (var imp in FriendlyBoard(c).Where(IsImp))
                        Buff(g, s, imp, "REV_835e");
                }
            });
            InfuseRules.Register("REV_835", "REV_835t", 5);
            R(register, 78363, "REV_835", card => { card.ConsumesHistory = true; SetPower(card, RafaamTask(false)); });
            R(register, 78367, "REV_835t", card => { card.ConsumesHistory = true; SetPower(card, RafaamTask(true)); });
            R(register, 78368, "REV_835e", card => SetEnchant(card, Effects.AttackHealth_N(2)));
        }

        private static void ApplyWarrior(Action<int, string, Action<Card>> register)
        {
            // MAW_027 Call to the Stand: Your opponent summons a random minion from their hand.
            R(register, 79770, "MAW_027", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (c.Opponent.BoardZone.IsFull) return;
                var picked = Pick(g, c.Opponent.HandZone.OfType<Minion>());
                if (picked == null) return;
                c.Opponent.HandZone.Remove(picked);
                Generic.SummonBlock(g, picked, -1, s);
            })));

            // MAW_028 / MAW_028e2 Mawsworn Bailiff: Taunt. Battlecry: If you have 4 or more Armor, gain +4/+4.
            static bool FourArmor(IPlayable card) => card.Controller.Hero.Armor >= 4;
            R(register, 79771, "MAW_028", card =>
            {
                card.PoweredUpWhen(FourArmor);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (c.Hero.Armor >= 4) Buff(g, s, s, "MAW_028e2");
                }));
            });
            R(register, 86899, "MAW_028e2", card => SetEnchant(card, Effects.AttackHealth_N(4)));

            // MAW_029 / MAW_029e2 Weapons Expert: Battlecry: If you have a weapon equipped, give it +1/+1. Otherwise, draw a weapon.
            static bool HasWeapon(IPlayable card) => card.Controller.Hero.Weapon != null;
            R(register, 79772, "MAW_029", card =>
            {
                card.PoweredUpWhen(HasWeapon);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (c.Hero.Weapon is Weapon w) Buff(g, s, w, "MAW_029e2");
                    else DrawWhere(g, c, e => e is Weapon);
                }));
            });
            R(register, 86221, "MAW_029e2", card => SetEnchant(card, Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // REV_006 Suspicious Pirate: Battlecry: Discover a weapon. If opponent guesses, they get a copy.
            R(register, 75910, "REV_006", card => card.Power = SuspiciousBattlecry("client/REV_006/v1",
                (g, c, s) => Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                    .Where(x => x.Type == CardType.WEAPON && (x.Class == c.HeroClass || x.Class == CardClass.NEUTRAL)).ToArray()));

            // REV_316 / REV_316t Remornia, Living Blade: Rush. After this attacks, equip it.
            R(register, 77704, "REV_316", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.SELF,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion me) || !Alive(me)) return;
                    int intrinsicAtk = Math.Max(0, me.AttackDamage - (me.AuraEffects?.ATK ?? 0));
                    int intrinsicMaxHp = Math.Max(1, me.BaseHealth - (me.AuraEffects?.Health ?? 0));
                    int carriedDamage = Math.Min(Math.Max(0, me.Damage), intrinsicMaxHp - 1);
                    c.BoardZone.Remove(me);
                    c.SetasideZone.Add(me);
                    var blade = (Weapon)Entity.FromCard(c, Cards.FromId("REV_316t"), new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    blade.AttackDamage = intrinsicAtk;
                    blade.Durability = intrinsicMaxHp;
                    if (carriedDamage > 0) blade[GameTag.DAMAGE] = carriedDamage;
                    c.Hero.AddWeapon(blade);
                    if (blade.ActivatedTrigger == null) blade.Power?.Trigger?.Activate(blade);
                })));
            R(register, 77705, "REV_316t", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Weapon blade) || c.Hero.Weapon != blade || blade.Durability <= 0 || c.BoardZone.IsFull) return;
                    int intrinsicAtk = Math.Max(0, blade.AttackDamage - (blade.AuraEffects?.ATK ?? 0));
                    int maxDur = Math.Max(1, blade[GameTag.DURABILITY]);
                    int carriedDamage = Math.Min(Math.Max(0, blade.Damage), maxDur - 1);
                    blade.Destroy();
                    var remornia = (Minion)Entity.FromCard(c, Cards.FromId("REV_316"), new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    remornia.AttackDamage = intrinsicAtk;
                    remornia.BaseHealth = maxDur;
                    if (carriedDamage > 0) remornia.InitDamage(carriedDamage);
                    Generic.SummonBlock(g, remornia, -1, s);
                })));

            // REV_332 / REV_332e Anima Extractor: Whenever a friendly minion takes damage, give a random minion in your hand +1/+1.
            R(register, 78142, "REV_332", card => SetTrigger(card, TriggerType.TAKE_DAMAGE, TriggerSource.MINIONS,
                new CustomTask((g, c, s, t, k) =>
                {
                    var picked = Pick(g, c.HandZone.OfType<Minion>());
                    if (picked != null) Buff(g, s, picked, "REV_332e");
                })));
            R(register, 79988, "REV_332e", card => SetEnchant(card, Effects.AttackHealth_N(1)));

            // REV_334 / REV_334t / REV_334e Burden of Pride: Summon three 1/3 Jailers with Taunt. If 20 or less Health, +1/+1.
            static bool LowHealth(IPlayable card) => card.Controller.Hero.Health <= 20;
            R(register, 78222, "REV_334", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                card.PoweredUpWhen(LowHealth);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    bool low = c.Hero.Health <= 20;
                    for (int i = 0; i < 3; i++)
                    {
                        var jailer = SummonId(g, c, s, "REV_334t");
                        if (jailer != null && low) Buff(g, s, jailer, "REV_334e");
                    }
                }));
            });
            R(register, 78241, "REV_334t");
            R(register, 78243, "REV_334e", card => SetEnchant(card, Effects.AttackHealth_N(1)));

            // REV_337 / REV_337e Riot!: Your minions can't be reduced below 1 Health this turn. They each attack a random enemy minion.
            R(register, 78262, "REV_337", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var fighters = FriendlyBoard(c);
                foreach (var m in fighters) Buff(g, s, m, "REV_337e");
                foreach (var m in fighters)
                {
                    if (!Alive(m)) continue;
                    var foe = Pick(g, EnemyBoard(c));
                    if (foe == null) break;
                    ForcedAttack(m, foe);
                }
            })));
            R(register, 86103, "REV_337e", card => card.Power = new Power
            {
                Enchant = new Enchant(GameTag.HEALTH_MINIMUM, EffectOperator.SET, 1) { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Enchantment e && e.Target is Minion m && g.CurrentEventData != null && g.CurrentEventData.EventNumber >= m.Health)
                            g.CurrentEventData.EventNumber = Math.Max(0, m.Health - 1);
                    })
                }
            });

            // REV_930 / REV_930e Crazed Wretch: Has +2 Attack and Charge while damaged.
            R(register, 77244, "REV_930", card => card.Power = new Power
            {
                Aura = new EnrageEffect(AuraType.SELF, "REV_930e")
            });
            R(register, 77295, "REV_930e", card => SetEnchant(card,
                Effects.Attack_N(2), new Effect(GameTag.CHARGE, EffectOperator.SET, 1)));

            // REV_931 Conqueror's Banner: Reveal a card from each player's deck, three times. Draw any of yours that cost more.
            R(register, 77296, "REV_931", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var mine = Pick(g, c.DeckZone);
                    if (mine == null) break;
                    var theirs = Pick(g, c.Opponent.DeckZone);
                    bool won = mine.Cost > (theirs?.Cost ?? -1);
                    IPlayable winner = won ? mine : theirs;
                    if (g.History)
                    {
                        g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.JOUST, s.Id, "", 0, 0));
                        var info = new List<int> { mine.Id };
                        mine[GameTag.REVEALED] = 1;
                        if (theirs != null)
                        {
                            info.Add(theirs.Id);
                            theirs[GameTag.REVEALED] = 1;
                        }
                        g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(mine));
                        if (theirs != null) g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(theirs));
                        g.PowerHistory.Add(new PowerHistoryMetaData
                        {
                            Type = MetaDataType.JOUST,
                            Data = winner?.Id ?? 0,
                            Info = info
                        });
                        g.PowerHistory.Add(PowerHistoryBuilder.HideEntity(mine));
                        mine[GameTag.REVEALED] = 0;
                        if (theirs != null)
                        {
                            g.PowerHistory.Add(PowerHistoryBuilder.HideEntity(theirs));
                            theirs[GameTag.REVEALED] = 0;
                        }
                        g.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                    }
                    if (won) Generic.Draw(c, mine);
                }
            })));

            // REV_933 / REV_933t / REV_933e / REV_933e2 Imbued Axe: After hero attacks, give damaged minions +1/+2. Infuse (2): +2/+2.
            ISimpleTask BuffDamaged(string enchantId) => new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in FriendlyBoard(c).Where(x => x.Damage > 0)) Buff(g, s, m, enchantId);
            });
            InfuseRules.Register("REV_933", "REV_933t", 2);
            R(register, 77311, "REV_933", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO, BuffDamaged("REV_933e")));
            R(register, 83537, "REV_933t", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO, BuffDamaged("REV_933e2")));
            R(register, 77312, "REV_933e", card => SetEnchant(card, Effects.Attack_N(1), Effects.Health_N(2)));
            R(register, 83538, "REV_933e2", card => SetEnchant(card, Effects.AttackHealth_N(2)));

            // REV_934 / REV_934e Decimator Olgra: Battlecry: Gain +1/+1 for each damaged minion, then attack all enemies.
            R(register, 77313, "REV_934", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion olgra) || !Alive(olgra)) return;
                int damaged = AllBoard(g).Count(m => m.Id != olgra.Id && m.Damage > 0);
                if (damaged > 0) Buff(g, s, olgra, "REV_934e", num1: damaged, num2: damaged);
                foreach (var enemy in ShuffleOrder(g, EnemyChars(c)))
                {
                    if (!Alive(olgra)) break;
                    ForcedAttack(olgra, enemy);
                }
            })));
            R(register, 87082, "REV_934e", card => card.Power = new Power
            {
                Enchant = Enchants.Enchants.AddAttackHealthScriptTag
            });

            // REV_990 Sanguine Depths (Location): reuse native SanguineDepths.Configure (REV_990e already registered in LocationCards).
            register(82313, "REV_990", SanguineDepths.Configure);
        }
    }
}
