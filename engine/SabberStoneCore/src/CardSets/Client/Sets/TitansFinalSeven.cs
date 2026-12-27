using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TitansFinalSeven
    {
        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            CombatRules.CounteredChooseOneSpell = ConsumeDisciple;
            void Add(int dbf,string id,Action<Card> configure)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure(card);
            });
            Add(98328,"TTN_503",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var actor=c.AppliedEnchantments?.FirstOrDefault(e=>e.Card.Id=="TTN_503e");
                if(actor==null)Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_503e"),(IPlayable)s,c,1);
                else actor[GameTag.TAG_SCRIPT_DATA_NUM_1]++;
            }));
            Add(98329,"TTN_503e",card=>
            {
                card.Power.Aura=new Aura(AuraType.CONTROLLER,new Effect(GameTag.CHOOSE_BOTH,EffectOperator.ADD,1));
                Trigger Consume(TriggerType type)=>new Trigger(type)
                {
                    TriggerSource=TriggerSource.FRIENDLY,
                    Condition=new SelfCondition(p=>p.ChooseOne),
                    SingleTask=new CustomTask((g,c,s,t,k)=>ConsumeDisciple(c))
                };
                card.Power.Trigger=new MultiTrigger(Consume(TriggerType.AFTER_PLAY_CARD),Consume(TriggerType.INSPIRE));
            });
            Add(97626,"TTN_718",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var hand=TurnQueueRules.StartingHand(c);
                if(hand.Length==0||c.HandZone.IsFull)return;
                if(hand.Length>1)g.OnRandomHappened(true);
                Generic.DrawCard(c,hand[g.Random.Next(hand.Length)]);
            }));
            Add(98023,"TTN_732",card=>{});
            Add(100980,"TTN_732e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(1),Effects.Health_N(1)));
            Add(98389,"TTN_741",card=>card.Power.Trigger=new Trigger(TriggerType.TURN_START)
            {
                TriggerSource=TriggerSource.FRIENDLY,TriggerActivation=TriggerActivation.HAND,
                SingleTask=new CustomTask(Disguise)
            });
            Add(104876,"TTN_741e",card=>
            {
                card.CopyHandTrigger=true;card.ExpiresOnHandExit=true;
                card.Power.RetainInHeldForm=true;
                card.Power.Enchant=new Enchant(GameTag.SHIFTING_MINION,EffectOperator.SET,1);
                card.Power.Trigger=new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource=TriggerSource.FRIENDLY,
                    SingleTask=new CustomTask(Disguise)
                };
            });
            Add(96910,"TTN_906",card=>card.Power.DeathrattleTask=new CustomTask((g,c,s,t,k)=>
            {
                foreach(var actor in ((Minion)s).AppliedEnchantments?.ToArray()??Array.Empty<Enchantment>())
                {
                    if(actor.Creator is not Minion original||!original.Card.Modular||!original.Card.IsRace(Race.MECHANICAL)
                        ||!actor.Card.IsSameCardAs(MagneticTask.AttachmentFor(original)))continue;
                    if(c.HandZone.IsFull)break;
                    if(original.Zone==original.Controller.SetasideZone)
                    {
                        original.Controller.SetasideZone.Remove(original);
                        if(original.Controller!=c)SwapRules.TransferController(original,c);
                        Generic.AddHandPhase(c,original);
                    }
                    else Generic.DrawCard(c,original.Card);
                }
            }));
            Add(100093,"TTN_955",card=>ChooseOneOptions.Overrides[card.Id]=new[]{"TTN_955A","TTN_955B"});
            Add(100094,"TTN_955A",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                var pool=Cards.RandomPool(g,PoolDestination.Hand,s,c).All.Where(x=>x.Type==CardType.SPELL&&x[GameTag.SPELL_SCHOOL]==4).ToArray();
                if(pool.Length==0)return;
                for(int i=0;i<2&&!c.HandZone.IsFull;i++)
                {
                    if(pool.Length>1)g.OnRandomHappened(true);
                    Generic.DrawCard(c,pool[g.Random.Next(pool.Length)]);
                }
            }));
            // The spell's own Choose One proxy is not in hand: discount only actual held spells.
            Add(101995,"TTN_955Be",card=>card.Power.Enchant=new Enchant(Effects.ReduceCost(1)));
            // Configure the branch after its enchantment is available at execution.
            Add(100095,"TTN_955B",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>
            {
                foreach(var held in c.HandZone.OfType<Spell>().ToArray())
                    Generic.AddEnchantmentBlock(g,Cards.FromId("TTN_955Be"),(IPlayable)s,held);
            }));
            Add(101566,"YOG_529",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Fruit(c,(IPlayable)s,true,true)));
            Add(101569,"YOG_529a",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Fruit(c,(IPlayable)s,true,false)));
            Add(101578,"YOG_529b",card=>card.Power.PowerTask=new CustomTask((g,c,s,t,k)=>Fruit(c,(IPlayable)s,false,true)));
            Add(101581,"YOG_529e",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(0)){UseScriptTag=true,IsOneTurnEffect=true});
        }

        internal static void ConsumeDisciple(Controller c)
        {
            var actor=c.AppliedEnchantments?.FirstOrDefault(e=>e.Card.Id=="TTN_503e");
            if(actor==null)return;
            if(actor[GameTag.TAG_SCRIPT_DATA_NUM_1]>1)actor[GameTag.TAG_SCRIPT_DATA_NUM_1]--;
            else actor.Remove();
        }

        private static void Disguise(Game g,Controller c,IEntity s,IPlayable t,TaskStack k)
        {
            var recurrence=s as Enchantment;
            var card=(recurrence==null?s:recurrence.Target) as IPlayable;
            if(card?.Zone!=c.HandZone||(recurrence==null&&card.AppliedEnchantments?.Any(e=>e.Card.Id=="TTN_741e")==true))return;
            var pool=c.Opponent.DeckZone.ToArray();
            if(pool.Length==0)return;
            if(pool.Length>1)g.OnRandomHappened(true);
            var pick=pool[g.Random.Next(pool.Length)].Card;
            var changed=HandProgressRules.TransformHeld(card,pick,recurrence);
            if(changed!=null&&recurrence==null)HandProgressRules.EnrollHeldForm(changed,"TTN_741e");
        }

        private static void Fruit(Controller c,IPlayable source,bool attack,bool armor)
        {
            int spent=Math.Max(0,c.RemainingMana);
            c.UsedMana=c.BaseMana+c.TemporaryMana-c.OverloadLocked;
            if(attack&&spent>0)Generic.AddEnchantmentBlock(c.Game,Cards.FromId("YOG_529e"),source,c.Hero,spent);
            if(armor&&spent>0)new ArmorTask(spent*2).Process(c.Game,c,source,null);
        }
    }
}
