using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static void ApplyHunter(Action<int, string, Action<Card>> register)
        {
            // MAW_009 / MAW_009t / MAW_009e Shadehound: Whenever this attacks, give your other Beasts +2/+2. Infuse (3 Beasts): Gain Rush.
            Power ShadehoundPower() => new Power
            {
                Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        foreach (var beast in FriendlyBoard(c).Where(m => m.Id != s.Id && m.Card.IsRace(Race.BEAST)))
                            Buff(g, s, beast, "MAW_009e");
                    })
                }
            };
            InfuseRules.Register("MAW_009", "MAW_009t", 3, filter: m => m.Card.IsRace(Race.BEAST));
            R(register, 79552, "MAW_009", card => card.Power = ShadehoundPower());
            R(register, 79554, "MAW_009t", card => card.Power = ShadehoundPower());
            R(register, 79553, "MAW_009e", card => SetEnchant(card, Effects.AttackHealth_N(2)));

            // MAW_010 / MAW_010t Motion Denied: Secret: After your opponent plays three cards in a turn, deal $6 damage to enemy hero.
            R(register, 79555, "MAW_010", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(secret => secret.Controller.Opponent.NumCardsPlayedThisTurn == 3),
                    SingleTask = ComplexTask.Secret(new DamageTask(6, EntityType.OP_HERO, true))
                }
            });
            R(register, 79785, "MAW_010t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(secret => secret.Controller.Opponent.NumCardsPlayedThisTurn == 3),
                    SingleTask = ComplexTask.Secret(new DamageTask(9, EntityType.OP_HERO, true))
                }
            });

            // MAW_011 / MAW_011e Defense Attorney Nathanos: Battlecry: Discover a friendly Deathrattle minion that died this game. Gain its Deathrattle and trigger it.
            R(register, 79556, "MAW_011", card =>
            {
                card.ConsumesHistory = true;
                SetPower(card, new DecisionBattlecryTask("client/MAW_011/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        foreach (var old in PayloadRules.Entries(c, NathanosDeathKey)) PayloadRules.Remove(old);
                        var deaths = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id).ToArray();
                        var distinctByCard = new List<MinionDiedFact>();
                        var seen = new HashSet<Card>(CardIdentity.Comparer);
                        foreach (var death in deaths)
                        {
                            var def = death.Definition.ReadDefinition();
                            if (seen.Add(def)) distinctByCard.Add(death);
                        }
                        var picked = PickDistinct(g, distinctByCard, 3);
                        foreach (var death in picked)
                        {
                            var entry = PayloadRules.StoreCard(c, NathanosDeathKey, death.Definition.ReadDefinition(), 0);
                            entry[PayloadRules.Link] = checked((int)death.Incarnation);
                        }
                        return picked.Select(d => d.Definition.ReadDefinition()).ToArray();
                    }, (source, offer) =>
                    {
                        DiscoverRealRules.PrepareDiscover(source, offer);
                        var entries = PayloadRules.Entries(source.Controller, NathanosDeathKey);
                        if (entries.Length > 0)
                        {
                            offer[PayloadRules.Link] = entries[0][PayloadRules.Link];
                            PayloadRules.Remove(entries[0]);
                        }
                    }),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen == null || !(s is Minion nathanos) || !Alive(nathanos)) return;
                        int incarnation = chosen[PayloadRules.Link];
                        var death = g.HistoryFacts.Query.FriendlyDeathrattles(c.Id)
                            .FirstOrDefault(d => checked((int)d.Incarnation) == incarnation);
                        if (death == null) return;
                        var before = nathanos.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
                        PayloadRules.GainDeath(nathanos, death, "MAW_011e");
                        foreach (var gained in nathanos.AppliedEnchantments?.Except(before).ToArray() ?? Array.Empty<Enchantment>())
                        {
                            var task = gained.Power?.DeathrattleTask;
                            if (task != null)
                                g.TaskQueue.Enqueue(in task, nathanos.Controller, nathanos, gained, triggerKeyword: (int)GameTag.DEATHRATTLE);
                        }
                    })));
            });
            R(register, 79994, "MAW_011e", card => card.Power = new Power());

            // REV_350 / REV_350t / REV_350t2 / REV_350e Frenzied Fangs: Summon two 2/1 Bats. Infuse (3): Give them +1/+2.
            InfuseRules.Register("REV_350", "REV_350t2", 3);
            R(register, 78264, "REV_350", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new SummonTask("REV_350t", 2, SummonSide.SPELL));
            });
            R(register, 79832, "REV_350t2", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var bat = SummonId(g, c, s, "REV_350t");
                        if (bat != null) Buff(g, s, bat, "REV_350e");
                    }
                }));
            });
            R(register, 78265, "REV_350t");
            R(register, 78266, "REV_350e", card => SetEnchant(card, Effects.Attack_N(1), Effects.Health_N(2)));

            // REV_352 / REV_352t Stonebound Gargon: Rush. Infuse (3): Also damages the minions next to whomever this attacks.
            InfuseRules.Register("REV_352", "REV_352t", 3);
            R(register, 78268, "REV_352", card => card.Power = new Power());
            R(register, 78269, "REV_352t", card => card.Tags[CombatRules.Cleave] = 1);

            // REV_353 / REV_353t / REV_353t2 Huntsman Altimor + Gargon Companions (REV_353t3/t4/t5)
            string[] gargons = { "REV_353t3", "REV_353t4", "REV_353t5" };
            ISimpleTask SummonGargons(int count) => new CustomTask((g, c, s, t, k) =>
            {
                foreach (var id in PickDistinct(g, gargons, count)) SummonId(g, c, s, id);
            });
            InfuseRules.Register("REV_353", "REV_353t", 4, secondStageOffset: 4);
            InfuseRules.Register("REV_353t", "REV_353t2", 4);
            R(register, 78270, "REV_353", card => SetPower(card, SummonGargons(1)));
            R(register, 78271, "REV_353t", card => SetPower(card, SummonGargons(2)));
            R(register, 78272, "REV_353t2", card => SetPower(card, SummonGargons(3)));
            R(register, 79799, "REV_353t3");
            R(register, 79800, "REV_353t4", card => card.Power = new Power
            {
                Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "REV_353t4e")
            });
            R(register, 79802, "REV_353t4e", card => SetEnchant(card, Effects.Attack_N(1)));
            R(register, 79801, "REV_353t5");

            // REV_356 Batty Guest: Deathrattle: Summon a 2/1 Bat.
            R(register, 78273, "REV_356", card => SetDeath(card, new SummonTask("REV_350t", SummonSide.DEATHRATTLE)));

            // Wildseed tokens + Dormant conditions + Stagpoint Wildbow
            R(register, 78407, "REV_360te", card => card.Power = new Power());
            R(register, 78409, "REV_360t1e", card => card.Power = new Power());
            R(register, 78413, "REV_360t2e", card => card.Power = new Power());
            R(register, 78502, "REV_360t4");
            R(register, 78406, "REV_360t", card =>
            {
                card.Power = new Power();
                card.Dormant = new DormantDefinition(1, "REV_360te");
            });
            R(register, 78408, "REV_360t1", card =>
            {
                card.Power = new Power();
                card.Dormant = new DormantDefinition(2, "REV_360t1e");
            });
            R(register, 78410, "REV_360t2", card =>
            {
                card.Power = new Power();
                card.Dormant = new DormantDefinition(3, "REV_360t2e", onAwaken: new WeaponTask("REV_360t4"));
            });

            // REV_360 Spirit Poacher: Battlecry: Summon a random Dormant Wildseed.
            R(register, 78412, "REV_360", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var seed = Pick(g, Wildseeds);
                if (seed != null) SummonId(g, c, s, seed, s is Minion me ? me.ZonePosition + 1 : -1);
            })));

            // REV_361 Wild Spirits: Summon two different Dormant Wildseeds. Make your Wildseeds awaken 1 turn sooner.
            R(register, 78416, "REV_361", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var seed in PickDistinct(g, Wildseeds, 2))
                        SummonId(g, c, s, seed);
                    // untouchable-ok: Wild Spirits intentionally accelerates dormant Wildseeds.
                    var dormantSeeds = c.BoardZone.Slots.OfType<Minion>().Where(m => m.IsDormant && Wildseeds.Any(id => m.Card.IsSameCardAs(Cards.FromId(id)))).ToArray();
                    foreach (var seed in dormantSeeds)
                        DormantRules.Accelerate(seed, 1);
                }));
            });

            // REV_362 / REV_362e Castle Kennels (Location): Give a friendly minion +2 Attack. If it's a Beast, give it Rush.
            R(register, 78418, "REV_362", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (!(t is Minion m) || !Alive(m)) return;
                        Buff(g, s, m, "REV_362e");
                        if (m.Card.IsRace(Race.BEAST)) GainRush(m);
                    })
                }
            });
            R(register, 84928, "REV_362e", card => SetEnchant(card, Effects.Attack_N(2)));

            // REV_363 Ara'lon: Battlecry: Summon one of each Dormant Wildseed.
            R(register, 78419, "REV_363", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var seed in Wildseeds) SummonId(g, c, s, seed);
            })));

            // REV_364 Stag Charge: Deal $3 damage. Summon a random Dormant Wildseed.
            R(register, 78420, "REV_364", card =>
            {
                Target(card);
                SetPower(card, ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var seed = Pick(g, Wildseeds);
                        if (seed != null) SummonId(g, c, s, seed);
                    })));
            });

            // REV_369 Collateral Damage: Deal $6 damage to three random enemy minions. Excess damage hits the enemy hero.
            R(register, 84345, "REV_369", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                int amount = SpellDamageRules.Amount((IPlayable)s, 6);
                var victims = PickDistinct(g, EnemyBoard(c), 3);
                if (victims.Length == 0) return;
                var excesses = new int[victims.Length];
                int? artificers = s is Spell && victims.Length > 1 ? SpellDamageRules.CountMoargArtificers(g) : null;
                using (g.History ? g.PowerHistory.DamageWave(victims.Length) : null)
                {
                    for (int i = 0; i < victims.Length; i++)
                    {
                        var victim = victims[i];
                        if (!Alive(victim)) continue;
                        int hpBefore = victim.Health;
                        bool shielded = victim.HasDivineShield;
                        int dealt = victim.TakeDamage((IPlayable)s, amount, waveArtificers: artificers);
                        if (!shielded && dealt > 0) excesses[i] = Math.Max(0, dealt - hpBefore);
                    }
                }
                for (int i = 0; i < excesses.Length; i++)
                    if (excesses[i] > 0)
                        new DamageTask(excesses[i], EntityType.OP_HERO, false).Process(g, c, s, null, k);
            })));
        }

        private static void ApplyMage(Action<int, string, Action<Card>> register)
        {
            // MAW_006 Objection!: Secret: When your opponent plays a minion, Counter it.
            R(register, 79548, "MAW_006", card =>
            {
                SecretRules.DeclareMinionCounterSecret(card);
                card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.PLAY_MINION)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                    {
                        var played = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                        if (played != null) SecretRules.CounterMinion(played);
                    }))
                }
            };
            });

            // MAW_013 Life Sentence: Remove a minion from the game.
            R(register, 79596, "MAW_013", card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m && m.Zone == m.Controller.BoardZone)
                        Generic.RemoveMinionFromGame(m);
                }));
            });

            // MAW_101 Contract Conjurer: Costs (3) less for each Secret you control.
            R(register, 84351, "MAW_101", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 3 * p.Controller.SecretZone.Count)
            });

            // REV_000 Suspicious Alchemist: Battlecry: Discover a spell. If your opponent guesses your choice, they get a copy.
            R(register, 75866, "REV_000", card => card.Power = SuspiciousBattlecry("client/REV_000/v1",
                (g, c, s) => Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                    .Where(x => x.Type == CardType.SPELL && (x.Class == c.HeroClass || x.Class == CardClass.NEUTRAL)).ToArray()));

            // REV_504 / REV_504e Solid Alibi: Until your next turn, your hero can only take 1 damage at a time.
            R(register, 77642, "REV_504", card => SetPower(card, new AddEnchantmentTask("REV_504e", EntityType.HERO)));
            R(register, 79146, "REV_504e", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.PREDAMAGE)
                    {
                        TriggerSource = TriggerSource.HERO,
                        FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 1),
                        SingleTask = new CustomTask((g, c, s, t, k) =>
                        {
                            if (g.CurrentEventData != null && g.CurrentEventData.EventNumber > 1)
                                g.CurrentEventData.EventNumber = 1;
                        })
                    },
                    new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = RemoveEnchantmentTask.Task
                    })
            });

            // REV_513 Chatty Bartender: At the end of your turn, if you control a Secret, deal 2 damage to all enemies.
            R(register, 78371, "REV_513", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (SecretRules.Controls(c))
                        new DamageTask(2, EntityType.ENEMIES, false).Process(g, c, s, null, k);
                })));

            // REV_514 Kel'Thuzad, the Inevitable: Battlecry: Resurrect your Volatile Skeletons. Any that can't fit instantly explode!
            R(register, 78394, "REV_514", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                int count = FriendlyDeadMinions(g, c, d => d.Name == "Volatile Skeleton").Length;
                for (int i = 0; i < count; i++)
                {
                    if (!c.BoardZone.IsFull)
                        SummonId(g, c, s, "REV_845");
                    else
                    {
                        var victim = Pick(g, EnemyChars(c));
                        if (victim != null) new DamageTask(2, EntityType.TARGET, false).Process(g, c, s, victim, k);
                    }
                }
            })));

            // REV_515 / REV_515e Orion, Mansion Manager: After a friendly Secret is revealed, cast a different Mage Secret and gain +2/+2.
            R(register, 78397, "REV_515", card => SetTrigger(card, TriggerType.SECRET_REVEALED, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Minion orion) || !Alive(orion)) return;
                    if (!c.SecretZone.IsFull)
                    {
                        var pool = Cards.RandomPool(g, PoolDestination.Other, s, c).All
                            .Where(x => x.IsSecret && x.Class == CardClass.MAGE
                                && (t == null || !x.IsSameCardAs(t.Card))
                                && !c.SecretZone.Any(existing => existing.Card.IsSameCardAs(x))).ToArray();
                        var chosen = Pick(g, pool);
                        if (chosen != null)
                        {
                            var secret = (Spell)Entity.FromCard(c, chosen, new EntityData
                            {
                                [GameTag.CREATOR] = s.Id,
                                [GameTag.DISPLAYED_CREATOR] = s.Id
                            });
                            Generic.CastSpell(c, g, secret, null, 0);
                        }
                    }
                    Buff(g, s, orion, "REV_515e");
                })));
            R(register, 95829, "REV_515e", card => SetEnchant(card, Effects.AttackHealth_N(2)));

            // REV_516 Vengeful Visage: Secret: After an enemy minion attacks your hero, summon a copy of it to attack the enemy hero.
            R(register, 78508, "REV_516", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    OwnerCondition = new SelfCondition(secret =>
                        secret.Game.CurrentEventData?.EventTarget is Hero h && h.Controller == secret.Controller
                        && !secret.Controller.BoardZone.IsFull),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                    {
                        var attacker = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                        if (attacker == null || c.BoardZone.IsFull) return;
                        if (Generic.Copy(c, s, attacker, Zone.PLAY) is Minion copy && Alive(copy))
                            ForcedAttack(copy, c.Opponent.Hero);
                    }))
                }
            });

            // REV_601 / REV_601t Frozen Touch: Deal $3 damage. Infuse (3): Add a Frozen Touch to your hand.
            InfuseRules.Register("REV_601", "REV_601t", 3);
            R(register, 84354, "REV_601", card =>
            {
                Target(card);
                SetPower(card, new DamageTask(3, EntityType.TARGET, true));
            });
            R(register, 84355, "REV_601t", card =>
            {
                Target(card);
                SetPower(card, ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask((g, c, s, t, k) => AddHandCard(c, s, Cards.FromId("REV_601")))));
            });

            // REV_602 Nightcloak Sanctum (Location): Freeze a minion. Summon a 2/2 Volatile Skeleton.
            R(register, 84356, "REV_602", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    ClearsSlotBeforeFinalEffect = true,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m && Alive(m)) m.IsFrozen = true;
                        SummonId(g, c, s, "REV_845");
                    })
                }
            });

            // REV_840 Deathborne: Deal $2 damage to all minions. Summon a 2/2 Volatile Skeleton for each killed.
            R(register, 79482, "REV_840", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var all = AllBoard(g);
                int dmg = SpellDamageRules.Amount((IPlayable)s, 2);
                int? artificers = s is Spell && all.Length > 1 ? SpellDamageRules.CountMoargArtificers(g) : null;
                using (g.History ? g.PowerHistory.DamageWave(all.Length) : null)
                {
                    foreach (var m in all) m.TakeDamage((IPlayable)s, dmg, waveArtificers: artificers);
                }
                int killed = all.Count(m => m.IsDead || m.ToBeDestroyed || m.Health <= 0);
                g.DeathProcessingAndAuraUpdate();
                for (int i = 0; i < killed; i++) SummonId(g, c, s, "REV_845");
            })));
        }
    }
}
