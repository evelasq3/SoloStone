using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild.Nathria
{
    internal static partial class NathriaCards
    {
        private static void ApplyRogue(Action<int, string, Action<Card>> register)
        {
            // MAW_018 Perjury: Secret: When your turn starts, Discover and cast a Secret from another class.
            var perjuryDiscover = StateTaskList.Suspendable("client/MAW_018/v1",
                new DiscoverThenContinueTask((g, c, s, k) =>
                {
                    var pool = Cards.RandomPool(g, PoolDestination.Other, s, c).All
                        .Where(x => x.IsSecret && x.Class != c.HeroClass && x.Class != CardClass.NEUTRAL
                            && !c.SecretZone.Any(existing => existing.Card.IsSameCardAs(x))).ToArray();
                    return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
                }, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen == null || c.SecretZone.IsFull) return;
                    var secret = (Spell)Entity.FromCard(c, chosen.Card, new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Generic.CastSpell(c, g, secret, null, 0);
                }));
            R(register, 79607, "MAW_018", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                        perjuryDiscover.Process(g, c, s, t, k)))
                }
            });

            // MAW_019 / MAW_019e2 Murder Accusation: Choose a minion. Destroy it after another enemy minion dies.
            RegisterAccusation(register, 79608, "MAW_019", 79611, "MAW_019e2", TriggerType.DEATH,
                (g, e, t) => t is Minion dead && dead.Id != e.Target.Id && dead.Controller.PlayerId != e.ScriptTag1);

            // MAW_020 Scribbling Stenographer: Rush. Costs (1) less for each card you've played this turn.
            R(register, 79612, "MAW_020", card => card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn)
            });

            // REV_750 / REV_750t2 Sinstone Graveyard (Location): Summon a @/@ Ghost (+1/+1 per other card played this turn).
            R(register, 82369, "REV_750", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.None,
                        RequiresFreeSlot = true,
                        ClearsSlotBeforeFinalEffect = true,
                        Task = new CustomTask((g, c, s, t, k) =>
                        {
                            if (c.BoardZone.IsFull) return;
                            bool playedThisTurn = g.HistoryFacts.Query.Plays(g.HistoryFacts.Query.ThisTurn)
                                .Any(f => f.EntityId == s.Id);
                            int stats = 1 + Math.Max(0, c.NumCardsPlayedThisTurn - (playedThisTurn ? 1 : 0));
                            var ghost = (Minion)Entity.FromCard(c, Cards.FromId("REV_750t2"), new EntityData
                            {
                                [GameTag.CREATOR] = s.Id,
                                [GameTag.DISPLAYED_CREATOR] = s.Id
                            });
                            ghost.AttackDamage = stats;
                            ghost.BaseHealth = stats;
                            Generic.SummonBlock(g, ghost, -1, s);
                        })
                    }
                };
            });
            R(register, 82371, "REV_750t2");

            // REV_825 Double Cross: Secret: When your opponent spends all their Mana, draw two cards.
            R(register, 77148, "REV_825", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.LAST_MANA_SPENT)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Secret(new DrawTask(2))
                }
            });

            // REV_826 Private Eye: Battlecry: Cast a Secret from your deck. Combo: Cast 2 instead.
            ISimpleTask CastSecretsFromDeck(int count) => new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < count && !c.SecretZone.IsFull; i++)
                {
                    var pool = c.DeckZone.OfType<Spell>()
                        .Where(sp => sp.Card.IsSecret && !c.SecretZone.Any(existing => existing.Card.IsSameCardAs(sp.Card))).ToArray();
                    var picked = Pick(g, pool);
                    if (picked == null) break;
                    c.DeckZone.Remove(picked);
                    Generic.CastSpell(c, g, picked, null, 0);
                }
            });
            R(register, 77149, "REV_826", card => card.Power = new Power
            {
                PowerTask = CastSecretsFromDeck(1),
                ComboTask = CastSecretsFromDeck(2)
            });

            // REV_827 / REV_827t Sticky Situation: Secret: After opponent casts a spell, summon a 3/4 Spider with Stealth.
            R(register, 77150, "REV_827", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(secret => !secret.Controller.BoardZone.IsFull),
                    SingleTask = ComplexTask.Secret(new SummonTask("REV_827t", SummonSide.SPELL))
                }
            });
            R(register, 77153, "REV_827t");

            // REV_828 / REV_828t / REV_828e Kidnap: Secret: After opponent plays a minion, stuff it in a 0/4 Sack.
            R(register, 77151, "REV_828", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(secret => !secret.Controller.BoardZone.IsFull),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                    {
                        var kidnapped = t as Minion ?? g.CurrentEventData?.EventSource as Minion;
                        if (kidnapped == null || kidnapped.Zone != kidnapped.Controller.BoardZone || kidnapped.IsDead) return;
                        var kidnappedCard = kidnapped.Card;
                        Generic.RemoveMinionFromGame(kidnapped);
                        var sack = SummonId(g, c, s, "REV_828t");
                        if (sack != null)
                        {
                            var stored = PayloadRules.StoreCard(sack, KidnapPayloadKey, kidnappedCard, PayloadPolicy.Copy | PayloadPolicy.ShowAll);
                            Generic.AddEnchantmentBlock(g, Cards.FromId("REV_828e"), s as IPlayable, sack, num1: stored.Id);
                        }
                    }))
                }
            });
            R(register, 79617, "REV_828t");
            R(register, 77154, "REV_828e", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var host = (s as Enchantment)?.Target ?? s;
                var stored = PayloadRules.Entries(host, KidnapPayloadKey).FirstOrDefault();
                if (stored != null) AddHandCard(c.Opponent, host, stored.Card);
            })));

            // REV_829 / REV_829e Halkias: Stealth. Deathrattle: Store Halkias's soul inside a friendly Secret.
            R(register, 77152, "REV_829", card => SetDeath(card, new CustomTask((g, c, s, t, k) =>
            {
                var secret = Pick(g, c.SecretZone.OfType<Spell>().Where(sp => sp.Card.IsSecret));
                if (secret == null) return;
                PayloadRules.StoreCard(secret, HalkiasSoulKey, Cards.FromId("REV_829"), 0);
                Buff(g, s, c, "REV_829e");
            })));
            R(register, 79614, "REV_829e", card => SetTrigger(card, TriggerType.SECRET_REVEALED, TriggerSource.FRIENDLY,
                new CustomTask((g, c, s, t, k) =>
                {
                    if (!(s is Enchantment e) || t == null) return;
                    var souls = PayloadRules.Entries(t, HalkiasSoulKey);
                    if (souls.Length == 0) return;
                    PayloadRules.Remove(souls[0]);
                    SummonId(g, c, e, "REV_829");
                    e.Remove();
                })));

            // REV_938 / REV_938t Door of Shadows: Draw a spell. Infuse (2): Add a Temporary copy of it to your hand.
            InfuseRules.Register("REV_938", "REV_938t", 2);
            R(register, 77556, "REV_938", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
                DrawWhere(g, c, e => e is Spell))));
            R(register, 80814, "REV_938t", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                var drawn = DrawWhere(g, c, e => e is Spell);
                if (drawn == null) return;
                var copy = AddHandCard(c, s, drawn.Card);
                if (copy != null) TemporaryRules.Make(copy);
            })));

            // REV_939 / REV_939e Serrated Bone Spike: Deal $3 damage to a minion. If it dies, your next card this turn costs (2) less.
            R(register, 77557, "REV_939", card =>
            {
                Target(card, minion: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m) || !Alive(m)) return;
                    new DamageTask(3, EntityType.TARGET, true).Process(g, c, s, m, k);
                    if (m.IsDead || m.ToBeDestroyed || m.Health <= 0)
                        CostRules.AddNextCardRule(c, reduction: 2, expiryTurn: g.Turn);
                }));
            });

            // REV_940 / REV_940t Necrolord Draka: Battlecry: Equip a @/3 Dagger (+1 Attack per other card played this turn, up to 10).
            R(register, 77558, "REV_940", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                int bonus = Math.Min(10, Math.Max(0, c.NumCardsPlayedThisTurn - 1));
                var dagger = (Weapon)Entity.FromCard(c, Cards.FromId("REV_940t"), new EntityData
                {
                    [GameTag.CREATOR] = s.Id,
                    [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                dagger.AttackDamage = 1 + bonus;
                c.Hero.AddWeapon(dagger);
            })));
            R(register, 79769, "REV_940t");

            // REV_959 Ghastly Gravedigger: Battlecry: If you control a Secret, choose a card in opponent's hand to shuffle into their deck.
            R(register, 78275, "REV_959", card =>
            {
                SecretRules.GlowsWithSecret(card);
                SetPower(card, new DecisionBattlecryTask("client/REV_959/v1",
                    new DiscoverThenContinueTask((g, c, s, k) =>
                    {
                        if (!SecretRules.Controls(c) || c.Opponent.HandZone.Count == 0) return Array.Empty<Card>();
                        foreach (var old in PayloadRules.Entries(c, OwnHandSampleKey)) PayloadRules.Remove(old);
                        var picked = PickDistinct(g, c.Opponent.HandZone.ToArray(), 3);
                        foreach (var e in picked)
                        {
                            var entry = PayloadRules.StoreCard(c, OwnHandSampleKey, e.Card, 0);
                            entry[PayloadRules.Link] = e.Id;
                        }
                        return picked.Select(e => e.Card).ToArray();
                    }, BindOwnHandOffer),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var real = ResolveBoundEntity(g, k.Playables?.LastOrDefault());
                        if (real != null && real.Zone == c.Opponent.HandZone)
                            Generic.ShuffleIntoDeck(c.Opponent, s, c.Opponent.HandZone.Remove(real));
                    })));
            });
        }

        private static void ApplyShaman(Action<int, string, Action<Card>> register)
        {
            // MAW_003 / MAW_003t Totemic Evidence: Choose a basic Totem and summon it. Infuse (3 Totems): Summon all 4 instead.
            InfuseRules.Register("MAW_003", "MAW_003t", 3, filter: m => m.Card.IsRace(Race.TOTEM));
            R(register, 79542, "MAW_003", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new DecisionSpellTask("client/MAW_003/v1",
                    new DiscoverThenContinueTask("CS2_050", "CS2_051", "CS2_052", "NEW1_009"),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var chosen = k.Playables?.LastOrDefault();
                        if (chosen != null) SummonCard(g, c, s, chosen.Card);
                    })));
            });
            R(register, 79545, "MAW_003t", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    foreach (var id in BasicTotems) SummonId(g, c, s, id);
                }));
            });

            // MAW_005 / MAW_005t Framester: Shuffle 3 'Framed' cards into opponent's deck. When drawn, they Overload for (2).
            R(register, 77033, "MAW_005", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(c.Opponent, s, Entity.FromCard(c.Opponent, Cards.FromId("MAW_005t"), new EntityData
                    {
                        [GameTag.CREATOR] = s.Id,
                        [GameTag.DISPLAYED_CREATOR] = s.Id
                    }));
            })));
            ISimpleTask framedOverload = new CustomTask((g, c, s, t, k) =>
            {
                c.OverloadOwed += 2;
                c.OverloadThisGame += 2;
                g.TriggerManager.OnOverloadTrigger((IPlayable)s, 2);
            });
            R(register, 86229, "MAW_005t", card =>
            {
                card.Overload = 0;
                card.Power = new Power
                {
                    PowerTask = framedOverload,
                    TopdeckTask = ComplexTask.DrawAfter(framedOverload)
                };
            });

            // MAW_030 Torghast Custodian: Battlecry: For each enemy minion, randomly gain Rush, Divine Shield, or Windfury.
            R(register, 79774, "MAW_030", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                if (!(s is Minion custodian) || !Alive(custodian)) return;
                int enemies = EnemyBoard(c).Length;
                for (int i = 0; i < enemies; i++)
                {
                    var missing = new List<int>();
                    if (!custodian.IsRush) missing.Add(0);
                    if (!custodian.HasDivineShield) missing.Add(1);
                    if (!custodian.HasWindfury) missing.Add(2);
                    if (missing.Count == 0) break;
                    g.OnRandomHappened(true);
                    switch (missing[g.Random.Next(missing.Count)])
                    {
                        case 0: GainRush(custodian); break;
                        case 1: custodian.HasDivineShield = true; break;
                        default: custodian.HasWindfury = true; break;
                    }
                }
            })));

            // REV_517 Criminal Lineup: Choose a friendly minion. Summon 3 copies of it. Overload: (2)
            R(register, 79531, "REV_517", card =>
            {
                Target(card, minion: true, friendly: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (!(t is Minion m) || !Alive(m)) return;
                    for (int i = 0; i < 3 && !c.BoardZone.IsFull; i++)
                        Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true);
                }));
            });

            // REV_838 Gigantotem: Costs (1) less for each Totem you've summoned this game.
            R(register, 78525, "REV_838", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p =>
                        p.Game.HistoryFacts.Query.Summons().Count(f =>
                            f.ControllerId == p.Controller.Id && f.DefinitionKnown && f.Definition.ReadDefinition().IsRace(Race.TOTEM)))
                };
            });

            // REV_917 Carving Chisel: After your hero attacks, summon a random basic Totem.
            R(register, 76970, "REV_917", card => SetTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((g, c, s, t, k) => SummonRandomBasicTotem(g, c, s))));

            // REV_920 / REV_920t Convincing Disguise: Transform a friendly minion into one that costs (2) more. Infuse (4): All friendly minions.
            InfuseRules.Register("REV_920", "REV_920t", 4);
            R(register, 76975, "REV_920", card =>
            {
                Target(card, minion: true, friendly: true);
                SetPower(card, new CustomTask((g, c, s, t, k) =>
                {
                    if (t is Minion m) CostShift(g, c, s, m, 2);
                }));
            });
            R(register, 79460, "REV_920t", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var m in FriendlyBoard(c)) CostShift(g, c, s, m, 2);
            })));

            // REV_921 / REV_921e / REV_921t The Stonewright: Battlecry: For the rest of the game, your Totems have +2 Attack.
            R(register, 76977, "REV_921", card => SetPower(card, new AddEnchantmentTask("REV_921e", EntityType.CONTROLLER)));
            R(register, 76978, "REV_921e", card => card.Power = new Power
            {
                Aura = new MultiAura(
                    new Aura(AuraType.BOARD, "REV_921t") { Condition = new SelfCondition(IsTotem) },
                    new Aura(AuraType.HAND, "REV_921t") { Condition = new SelfCondition(IsTotem) })
            });
            R(register, 95896, "REV_921t", card => SetEnchant(card, Effects.Attack_N(2)));

            // REV_923 Muck Pools (Location): Transform a friendly minion into one that costs (1) more.
            R(register, 76981, "REV_923", card => card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (c, target) => target is Minion m && m.Controller == c,
                    Task = new CustomTask((g, c, s, t, k) =>
                    {
                        if (t is Minion m) CostShift(g, c, s, m, 1);
                    })
                }
            });

            // REV_924 Primordial Wave: Transform enemy minions into ones that cost (1) less and friendly minions into ones that cost (1) more.
            R(register, 76982, "REV_924", card => SetPower(card, new CustomTask((g, c, s, t, k) =>
            {
                foreach (var foe in EnemyBoard(c)) CostShift(g, c.Opponent, s, foe, -1);
                foreach (var ally in FriendlyBoard(c)) CostShift(g, c, s, ally, 1);
            })));

            // REV_925 Baroness Vashj: If this would transform into a minion, summon that minion instead.
            TransformRules.Register("REV_925", (vashj, intended) =>
            {
                SummonCard(vashj.Game, vashj.Controller, vashj, intended);
                return null;
            });
            R(register, 76985, "REV_925", card => card.Power = new Power());

            // REV_935 / REV_935t Party Favor Totem: At end of turn, summon a random basic Totem. Infuse (2): Summon two instead.
            ISimpleTask PartyTotems(int count) => new CustomTask((g, c, s, t, k) =>
            {
                for (int i = 0; i < count; i++)
                    SummonRandomBasicTotem(g, c, s, s is Minion me ? me.ZonePosition + 1 : -1);
            });
            InfuseRules.Register("REV_935", "REV_935t", 2);
            R(register, 77366, "REV_935", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY, PartyTotems(1)));
            R(register, 78524, "REV_935t", card => SetTrigger(card, TriggerType.TURN_END, TriggerSource.FRIENDLY, PartyTotems(2)));

            // REV_936 / REV_936t Crud Caretaker: Battlecry: Summon a 3/5 Elemental with Taunt.
            R(register, 77428, "REV_936", card => SetPower(card, new SummonTask("REV_936t", SummonSide.RIGHT)));
            R(register, 79529, "REV_936t");
        }
    }
}
