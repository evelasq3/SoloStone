using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Conditions;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansMagneticCards
    {
        private static Enchant Stats(params IEffect[] extras) =>
            new Enchant(new IEffect[] {Effects.Attack_N(0),Effects.Health_N(0)}.Concat(extras).ToArray()){UseScriptTag=true};

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Power power) => register(dbf,id,card=>{
                card.Implemented=true; card.ExcludeFromLegacyRandomPools=true; card.Power=power;
            });
            Add(97380,"TTN_087",new Power {PowerTask=new MagneticTask(Race.BEAST)});
            Add(97381,"TTN_087e",new Power {Enchant=Stats(Effects.Rush)});
            Add(97005,"TTN_077",new Power {PowerTask=new MagneticTask()});
            Add(105478,"TTN_077e",new Power {Enchant=Stats(new Effect(GameTag.FREEZE,EffectOperator.SET,1))});
            Add(97739,"TTN_471",new Power {PowerTask=new MagneticTask()});
            Add(101865,"TTN_471e",new Power {Enchant=Stats(new Effect(CombatRules.Cleave,EffectOperator.SET,1))});
            Add(97569,"TTN_700",new Power {PowerTask=new MagneticTask(Race.INVALID,"TTN_700e1"),DeathrattleTask=Containment()});
            Add(98178,"TTN_700e1",new Power {Enchant=Stats(),DeathrattleTask=Containment()});
            Add(97915,"TTN_730",new Power {Trigger=EndCopy()});
            Add(97919,"TTN_730t",new Power {PowerTask=new MagneticTask(Race.INVALID,"TTN_730e2"),Trigger=EndCopy()});
            Add(98679,"TTN_730e2",new Power {Enchant=Stats(),Trigger=EndCopy()});
            Add(97109,"TTN_921",new Power {PowerTask=new MagneticTask(),Trigger=SourceAttack(TriggerType.ATTACK,new AddCardTo("GAME_005",EntityType.HAND))});
            Add(97110,"TTN_921e",new Power {Enchant=Stats(),Trigger=AttachmentAttack(TriggerType.ATTACK,new AddCardTo("GAME_005",EntityType.HAND))});
            Add(98054,"TTN_852",new Power {PowerTask=new MagneticTask(),Trigger=SourceAttack(TriggerType.AFTER_ATTACK,new CustomTask(Noble))});
            Add(98066,"TTN_852e",new Power {Enchant=Stats(),Trigger=AttachmentAttack(TriggerType.AFTER_ATTACK,new CustomTask(Noble))});
            Add(98067,"TTN_852e2",new Power {Enchant=new Enchant(Effects.Attack_N(1),Effects.Health_N(1))});
            Add(98182,"TTN_734",new Power {PowerTask=new MagneticTask(),DeathrattleTask=new CustomTask(MechaLeaper)});
            Add(105049,"TTN_734e",new Power {Enchant=Stats(),DeathrattleTask=new CustomTask(MechaLeaper)});
            Add(101993,"TTN_734e2",new Power {Enchant=new Enchant(Effects.Attack_N(2),Effects.Health_N(2)),DeathrattleTask=new CustomTask(MechaLeaper)});
            Add(98105,"TTN_860",new Power {PowerTask=new CustomTask(Drone)});
        }
        private static ISimpleTask Containment()=>ComplexTask.Create(new RandomMinionTask(GameTag.COST,8),new SummonTask(SummonSide.DEATHRATTLE));
        private static Trigger SourceAttack(TriggerType type,ISimpleTask task)=>new Trigger(type){TriggerSource=TriggerSource.SELF,SingleTask=task};
        private static Trigger AttachmentAttack(TriggerType type,ISimpleTask task)=>new Trigger(type){
            TriggerSource=TriggerSource.FRIENDLY,OwnerCondition=new SelfCondition(OwnHostAttacked),SingleTask=task};
        private static bool OwnHostAttacked(IPlayable source)=>source is Enchantment e && e.Target is Minion host
            && host.Zone==host.Controller.BoardZone && !host.IsSilenced && source.Game.CurrentEventData?.EventSource?.Id==host.Id;
        private static Trigger EndCopy()=>new Trigger(TriggerType.TURN_END){TriggerSource=TriggerSource.FRIENDLY,SingleTask=new CustomTask(LabCopy)};
        private static Minion Host(IEntity source)=>source as Minion ?? (source as Enchantment)?.Target as Minion;
        private static void LabCopy(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var host=Host(s);
            if(host==null || host.Zone!=c.BoardZone || host.IsDead || host.IsSilenced || c.BoardZone.IsFull)return;
            Generic.Copy(c,s,host,Zone.PLAY,zonePosition:host.ZonePosition+1,preserveBoardMinionState:true);
        }
        private static void Noble(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var choices=c.HandZone.OfType<Minion>().ToArray();
            if(choices.Length==0)return;
            var pick=choices[g.Random.Next(choices.Length)];
            Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_852e2"),(IPlayable)s,pick);
        }
        private static void MechaLeaper(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            var host=Host(s);
            var choices=c.BoardZone.Interactable.Where(m=>m!=host&&!m.IsDead&&m.IsRace(Race.MECHANICAL)).ToArray();
            if(choices.Length==0)return;
            var pick=choices[g.Random.Next(choices.Length)];
            Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_734e2"),(IPlayable)s,pick);
        }
        private static void Drone(Game g,Controller c,IEntity s,IPlayable t,TaskStack stack)
        {
            int i=g.Random.Next(8);
            var token=Entity.FromCard(c,Cards.FromId("TTN_719t"+(i==0?"":i.ToString())));
            token[GameTag.DISPLAYED_CREATOR]=s.Id;
            Generic.AddHandPhase(c,token);
        }
    }
}
