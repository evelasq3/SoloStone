using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    /// <summary>Native TITANS/mini-set cards with self-contained effects; not admitted to Wild until the set is complete.</summary>
    internal static class TitansCardWaveOne
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) => register(dbf, id, card => {
                card.Implemented = true; card.ExcludeFromLegacyRandomPools = true; configure?.Invoke(card);
            });
            void Play(int dbf, string id, ISimpleTask effect, params PlayReq[] reqs) =>
                Add(dbf,id,card => { card.Power = new Power { PowerTask = effect }; if (reqs.Length > 0) card.SetPlayRequirements(reqs.ToDictionary(x=>x,x=>0)); });
            void Death(int dbf, string id, ISimpleTask effect) => Add(dbf,id,card => card.Power = new Power { DeathrattleTask = effect });
            void Watch(int dbf, string id, TriggerType type, TriggerSource filter, ISimpleTask effect) =>
                Add(dbf,id,card => card.Power = new Power { Trigger = new Trigger(type) { TriggerSource = filter, SingleTask = effect } });
            void Enchant(int dbf, string id, params IEffect[] effects) => Add(dbf,id,card=>card.Power=new Power { Enchant = new Enchant(effects) });

            Add(97570,"TTN_710"); Add(98029,"TTN_931");
            Play(97215,"TTN_922",new CustomTask(GearShift));
            Play(97096,"TTN_081",new AddCardTo("TTN_081t",EntityType.HAND,3));
            Add(97097,"TTN_081t");
            Add(97726,"TTN_724"); Add(101596,"TTN_724t");
            Enchant(97727,"TTN_724e",Effects.ReduceCost(2));
            Add(97853,"TTN_729", card=>card.Power=new Power()); // Native Forge action dispatches post-Forge reaction.
            Play(98560,"TTN_752",new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<3;i++) QuestRules.AddPlayerEffect(c,(IPlayable)s,"TTN_752e");
            }));
            Add(98561,"TTN_752e",card=>card.Power=new Power());
            Enchant(98562,"TTN_752e1",Effects.SetAttackHealth(8));
            Play(97397,"TTN_456",ComplexTask.Create(new RandomTask(1,EntityType.OP_MINIONS),new DamageTask(2,EntityType.STACK)));
            Play(97462,"TTN_458",SplitHits.Inline(5,ComplexTask.Create(new RandomTask(1,EntityType.OP_MINIONS),new DamageTask(1,EntityType.STACK)),true));
            Play(97464,"TTN_458t",SplitHits.Inline(5,ComplexTask.Create(new RandomTask(1,EntityType.OP_MINIONS),new DamageTask(1,EntityType.STACK)),true));
            Watch(97680,"TTN_467",TriggerType.ATTACK,TriggerSource.HERO,new ArmorTask(4));
            Play(97687,"TTN_468",new CustomTask(SteamGuardian));
            Enchant(105240,"TTN_468e",Effects.ReduceCost(1));
            Play(97700,"TTN_470",new SummonTask("TTN_470t",5));
            Death(97069,"TTN_470t",new CustomTask(TrialByFire));
            Enchant(102007,"TTN_470e",Effects.Attack_N(1),Effects.Health_N(1));
            Watch(98143,"TTN_479",TriggerType.AFTER_SUMMON,TriggerSource.FRIENDLY,new CustomTask(FlameRevenant));
            Enchant(104890,"TTN_479e",Effects.Attack_N(1),Effects.Health_N(1));
            Play(98248,"TTN_483",new CustomTask(Serenity));
            Enchant(98250,"TTN_483e",Effects.Attack_N(-2));
            Play(97671,"TTN_722",ComplexTask.Create(new AddEnchantmentTask("TTN_833e1",EntityType.HERO),new SummonTask("TTN_833t")));
            Add(97672,"TTN_833e1",card=>card.Power=new Power { Enchant = new Enchant(Effects.Attack_N(3)){ IsOneTurnEffect=true }});
            Add(97673,"TTN_833t");
            Play(97358,"TTN_832",new DamageTask(4,EntityType.HERO));
            Watch(97473,"TTN_833",TriggerType.TURN_END,TriggerSource.FRIENDLY,new CustomTask(DiscipleDiscount));
            Enchant(97480,"TTN_833e",Effects.ReduceCost(1));
            Play(97474,"TTN_835",new CustomTask(Thorim));
            Play(98565,"TTN_753",new DamageTask(5,EntityType.TARGET,true),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Play(98566,"TTN_753t",ComplexTask.Create(new DamageTask(5,EntityType.TARGET,true),
                SplitHits.Inline(5,ComplexTask.Create(new RandomTask(1,EntityType.OP_MINIONS),new DamageTask(1,EntityType.STACK)),true,true)),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET);
            Play(97052,"TTN_803",new CustomTask(Smelt));
            Enchant(97063,"TTN_803e",Effects.Attack_N(3),Effects.Health_N(3));
            Watch(97053,"TTN_812",TriggerType.AFTER_ATTACK,TriggerSource.SELF,new AddCardTo("TTN_812t",EntityType.HAND));
            Add(97054,"TTN_812t");
            Add(97479,"TTN_843",EredarDeceptor.Configure);
            Add(98469,"TTN_866",MythicalTerror.Configure);
            Death(98330,"TTN_861",new SummonTask("TTN_862t4",2,SummonSide.DEATHRATTLE));
            Play(98468,"TTN_865",new DrawTask(2));
            Play(98471,"TTN_865t",new CustomTask(WeightOfTheWorld));
            Play(98055,"TTN_853",new CustomTask(JudgeUnworthy),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET,PlayReq.REQ_ENEMY_TARGET);
            Enchant(98068,"TTN_853e",Effects.SetMaxHealth(1));
            Watch(100984,"TTN_907",TriggerType.TURN_END,TriggerSource.FRIENDLY,new CustomTask(AstralSerpent));
            Play(98403,"TTN_742",new CustomTask(Projectionist),PlayReq.REQ_TARGET_IF_AVAILABLE,PlayReq.REQ_MINION_TARGET,PlayReq.REQ_FRIENDLY_TARGET);
            Add(101685,"YOG_403",card=>card.Power=new Power { PowerTask=new SummonTask("TTN_950t2"),DeathrattleTask=new SummonTask("TTN_950t2",SummonSide.DEATHRATTLE)});
            Add(99806,"TTN_950t2");
            Play(100875,"YOG_502",new CustomTask(Sanitize));
            Play(100876,"YOG_502t",ComplexTask.Create(new ArmorTask(3),new CustomTask(Sanitize)));
            Play(100989,"YOG_505",new CustomTask(BestialMadness));
            Enchant(100990,"YOG_505e",Effects.Attack_N(1));
            Death(100992,"YOG_506",new CustomTask(Frostwing));
            Add(100994,"YOG_506t");
            Play(101006,"YOG_509",new CustomTask(KeepersStrength),PlayReq.REQ_TARGET_TO_PLAY,PlayReq.REQ_MINION_TARGET,PlayReq.REQ_FRIENDLY_TARGET);
            Enchant(101007,"YOG_509e",Effects.Attack_N(2),Effects.Health_N(2));
            Play(101112,"YOG_525",new CustomTask(Muscle));
            Play(101113,"YOG_525t",new CustomTask(Muscle));
            Enchant(101864,"YOG_525e",Effects.Attack_N(1),Effects.Health_N(1));
            Enchant(108375,"YOG_525e1",Effects.Attack_N(2),Effects.Health_N(2));
            Play(101513,"YOG_301",new CustomTask(EncroachingInsanity));
        }

        private static void GearShift(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var left = c.HandZone.Take(2).ToArray();
            foreach (var card in left) { if(c.DeckZone.IsFull)break; Generic.ShuffleIntoDeck(c,s,c.HandZone.Remove(card)); }
            new DrawTask(3).Process(g,c,s,t,stack);
        }
        private static void TrialByFire(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach (var m in c.BoardZone.Interactable.Where(m=>m.Id!=s.Id && m.Card.Id=="TTN_470t" && !m.IsDead).ToArray())
                Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_470e"),(IPlayable)s,m);
        }
        private static void FlameRevenant(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is Minion m && m.Controller==c && m.Card.IsRace(Race.ELEMENTAL) && m.Zone==c.BoardZone)
                Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_479e"),(IPlayable)s,m);
        }
        private static void SteamGuardian(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new EffectContext(g,c.Id,s.Id,stack:stack).DrawWhere(p=>p.Card.Type==CardType.SPELL);
            var choices=c.HandZone.Where(p=>p.Card.Type==CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL]==2).ToArray();
            var pick=Pick(g,choices); if(pick!=null) Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_468e"),(IPlayable)s,pick);
        }
        private static T Pick<T>(Game g,T[] cards) where T:class
        {
            if(cards.Length==0)return null; if(cards.Length==1)return cards[0];
            var i=g.Random.Next(cards.Length);g.OnRandomHappened(true);return cards[i];
        }
        private static void Serenity(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach(var m in c.Opponent.BoardZone.Interactable.ToArray())
            {
                Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_483e"),(IPlayable)s,m);
                if(m.AttackDamage<=0)m.ToBeDestroyed=true;
            }
        }
        private static void DiscipleDiscount(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pick=Pick(g,c.HandZone.Where(x=>x.Card.HasOverload).ToArray());
            if(pick!=null)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_833e"),(IPlayable)s,pick);
        }
        private static void Thorim(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int locked=c.OverloadLocked;c.OverloadLocked=0;
            new DrawTask(locked).Process(g,c,s,t,stack);
        }
        private static void Smelt(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            void Buff(){ var pick=Pick(g,c.HandZone.OfType<Minion>().ToArray());
                if(pick!=null)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_803e"),(IPlayable)s,pick); }
            Buff(); if(c.Hero.Armor>=3){c.Hero.Armor-=3;Buff();}
        }
        private static void WeightOfTheWorld(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int difference=Math.Max(0,c.Opponent.HandZone.Count-c.HandZone.Count);
            new DrawTask(difference+2).Process(g,c,s,t,stack);
        }
        private static void JudgeUnworthy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if(t is Minion m) { Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_853e"),(IPlayable)s,m); new DamageTask(1,EntityType.ENEMIES,true).Process(g,c,s,t,stack); }
        }
        private static void AstralSerpent(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if(s is Minion m && m.NumAttacksThisTurn==0)new DrawTask(2).Process(g,c,s,t,stack);
        }
        private static void Projectionist(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if(t is Minion m && m.Zone==c.BoardZone && m.Controller==c)
                Generic.Copy(c,s,m,Zone.HAND,initialize:copy=>TemporaryRules.Make(copy));
        }
        private static void Sanitize(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
            => new DamageTask(c.Hero.Armor,EntityType.ALLMINIONS).Process(g,c,s,t,stack);
        private static void BestialMadness(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            foreach(var m in c.HandZone.OfType<Minion>().Concat(c.DeckZone.OfType<Minion>()).Concat(c.BoardZone.Interactable).ToArray())
                Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_505e"),(IPlayable)s,m);
        }
        private static void Frostwing(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int attack=DeathContextRules.AttackAtDeath((IPlayable)s);
            var m=(Minion)Entity.FromCard(c,Cards.FromId("YOG_506t"));
            m.AttackDamage=attack;m.BaseHealth=attack;
            Generic.SummonBlock(g,m,EffectContext.DeathrattlePosition(c,s),null);
        }
        private static void KeepersStrength(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if(!(t is Minion chosen))return;
            Generic.AddEnchantmentBlock(g,Cards.FromId("YOG_509e"),(IPlayable)s,chosen);
            var others=c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).Where(m=>m.Id!=chosen.Id).Select(m=>m.Id).ToArray();
            new EffectContext(g,c.Id,s.Id,stack:stack).DamageBatch(others,chosen.AttackDamage);
        }
        private static void Muscle(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            string id=s.Card.Id=="YOG_525t"?"YOG_525e1":"YOG_525e";
            foreach(var m in c.HandZone.OfType<Minion>().ToArray())Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,m);
        }
        private static void EncroachingInsanity(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for(int i=0;i<2;i++){Generic.ApplyFatigue(c.Hero);Generic.ApplyFatigue(c.Opponent.Hero);}
        }
    }
}
