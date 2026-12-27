using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansAbilitiesWave1
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power=null)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=power??new Power();
                if(card[GameTag.TITAN]>0)card.Entourage=TitanRules.Catalog(id);
            });
            void Ability(int dbf,string id,Action<Game,Controller,IEntity,IPlayable,TaskStack> run)
                =>Add(dbf,id,new Power{PowerTask=new CustomTask(run)});
            Add(96671,"TTN_903");
            Ability(96707,"TTN_903t",EonarDraw);Ability(96708,"TTN_903t2",EonarHeal);Ability(96709,"TTN_903t3",EonarMana);Add(97457,"TTN_903t4");
            Add(97495,"TTN_092",new Power{PowerTask=new WeaponTask("TTN_092t")});
            Add(97496,"TTN_092t");Add(97524,"TTN_092e2t");
            Add(97522,"TTN_092e",new Power{Trigger=AfterHeroAttack(new DrawTask(1))});
            Add(97523,"TTN_092e2",new Power{Trigger=AfterHeroAttack(new SummonTask("TTN_092e2t"))});
            Add(97525,"TTN_092e3",new Power{Enchant=new Enchant(Effects.Attack_N(2)),
                Aura=new Aura(AuraType.HERO,new Effect(GameTag.IMMUNE_WHILE_ATTACKING,EffectOperator.ADD,1))});
            Ability(97519,"TTN_092t1",AggramarDraw);Ability(97520,"TTN_092t2",AggramarSummon);Ability(97521,"TTN_092t3",AggramarImmune);
            Add(96710,"TTN_415");Add(101999,"TTN_415e",new Power{Enchant=new Enchant(Effects.Immune){IsOneTurnEffect=true}});
            // Existing Titanographer Osk definitions supply these enchantments.
            Ability(96715,"TTN_415t",KhazDraw);Ability(96720,"TTN_415t2",KhazAttack);Ability(96722,"TTN_415t3",KhazArmor);
            Add(97642,"TTN_721");
            Ability(97643,"TTN_721t",PrimeDamage);Ability(97645,"TTN_721t1",PrimeDraw);Ability(97646,"TTN_721t2",PrimeDefense);
        }
        private static void Ancient(Game g,Controller c,IEntity source)=>new SummonTask("TTN_903t4").Process(g,c,source,null,new TaskStack());
        private static void EonarDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            while(!c.HandZone.IsFull&&!c.DeckZone.IsEmpty&&g.State==State.RUNNING)
            { int hand=c.HandZone.Count,deck=c.DeckZone.Count;Generic.Draw(c);if(hand==c.HandZone.Count&&deck==c.DeckZone.Count)break; }
            Ancient(g,c,s);
        }
        private static void EonarHeal(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        { c.Hero.TakeFullHeal((IPlayable)s);Ancient(g,c,s); }
        private static void EonarMana(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        { c.UsedMana=0;Ancient(g,c,s); }
        private static Trigger AfterHeroAttack(ISimpleTask task)=>new Trigger(TriggerType.AFTER_ATTACK){TriggerSource=TriggerSource.HERO,SingleTask=task};
        private static void UpgradeWeapon(Game g,Controller c,IEntity s,string id)
        { var weapon=c.Hero.Weapon;if(weapon==null)return;Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)s,weapon);
            if(id!="TTN_092e3")weapon[GameTag.TRIGGER_VISUAL]=1; }
        private static void AggramarDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>UpgradeWeapon(g,c,s,"TTN_092e");
        private static void AggramarSummon(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>UpgradeWeapon(g,c,s,"TTN_092e2");
        private static void AggramarImmune(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>UpgradeWeapon(g,c,s,"TTN_092e3");
        private static void BuffBody(Game g,IEntity source,IEntity target,string id)=>Generic.AddEnchantmentBlock(g,Cards.FromId(id),(IPlayable)source,target);
        private static void KhazStrike(Game g,Controller c,IEntity source)
        {
            BuffBody(g,source,source,"TTN_415e");
            var enemies=c.Opponent.BoardZone.Interactable.Where(m=>!m.IsDead&&!m.ToBeDestroyed).ToArray();
            if(enemies.Length==0)return;
            var target=enemies[g.Random.Next(enemies.Length)];g.OnRandomHappened(true);
            new AttackTask(EntityType.SOURCE,EntityType.TARGET).Process(g,c,source,target,new TaskStack());
        }
        private static void KhazDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            BuffBody(g,s,s,"TTN_415te");var cards=c.DeckZone.Where(card=>card.Card.Type==CardType.WEAPON).ToArray();
            if(cards.Length!=0){var chosen=cards[g.Random.Next(cards.Length)];g.OnRandomHappened(true);Generic.Draw(c,chosen);}
            KhazStrike(g,c,s);
        }
        private static void KhazAttack(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {BuffBody(g,s,s,"TTN_415t2e");Effects.Attack_N(5).ApplyTo(c.Hero,true);KhazStrike(g,c,s);}
        private static void KhazArmor(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {BuffBody(g,s,s,"TTN_415t2e2");c.Hero.GainArmor((IPlayable)s,5);KhazStrike(g,c,s);}
        private static void Repeat(Game g,Controller c,IEntity source,Action<Minion> apply)
        {
            var others=c.BoardZone.Interactable.Where(m=>m.Id!=source.Id&&!m.IsDead&&!m.ToBeDestroyed).ToArray();
            var ally=others.Length==0?null:others[g.Random.Next(others.Length)];if(ally!=null)g.OnRandomHappened(true);
            apply((Minion)source);if(ally!=null&&ally.Zone==c.BoardZone&&!ally.ToBeDestroyed&&!ally.IsDead)apply(ally);
        }
        private static void PrimeDamage(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Repeat(g,c,s,m=>
        {
            BuffBody(g,s,m,"TTN_721te");
            var enemies=c.Opponent.BoardZone.Interactable.Where(x=>!x.IsDead&&!x.ToBeDestroyed).Cast<ICharacter>()
                .Concat(new ICharacter[]{c.Opponent.Hero}).ToArray();
            var target=enemies[g.Random.Next(enemies.Length)];g.OnRandomHappened(true);target.TakeDamage(m,4);
        });
        private static void PrimeDraw(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Repeat(g,c,s,m=>{BuffBody(g,s,m,"TTN_721t1e");Generic.Draw(c);});
        private static void PrimeDefense(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)=>Repeat(g,c,s,m=>{BuffBody(g,s,m,"TTN_721t2e2");});
    }
}
