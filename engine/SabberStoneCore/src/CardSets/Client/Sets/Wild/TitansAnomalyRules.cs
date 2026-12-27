using System;
using System.Linq;
using System.Collections.Generic;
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

namespace SabberStoneCore.Actions
{
    /// <summary>Constructed Fall of Ulduar anomalies. Select one before mulligan; activate only after mulligan.</summary>
    public static class TitansAnomalyRules
    {
        public const GameTag Revealed = (GameTag)3182;
        internal const GameTag Active = (GameTag)34950;
        private const GameTag TwistedTurn=(GameTag)34951;
        public static bool IsInternalTag(GameTag tag)=>tag==Active||tag==TwistedTurn;
        private static readonly (string Id,int Dbf)[] Table = {
            ("TTN_002t1",95096),("TTN_002t11",95098),("TTN_002t14",95085),("TTN_002t15",95087),
            ("TTN_002t20",95222),("TTN_002t21",95224),("TTN_002t22",95225),("TTN_002t24",95226),
            ("TTN_002t29",98121),("TTN_002t30",98122),("TTN_002t32",98134),("TTN_002t35",98140),
            ("TTN_002t36",98543),("TTN_002t41",101720),("TTN_002t43",101723),("TTN_002t44",101740),
            ("TTN_002t45",101799),("TTN_002t5",95106),("TTN_002t50",105444),("TTN_002t9",95108)
        };
        internal static IReadOnlyList<int> Anomalies=>Array.AsReadOnly(Table.Select(x=>x.Dbf).ToArray());
        // Patch 28.2 removed Unimaginable Horrors from the ordinary pool; the original public definition remains
        // implemented for explicit historical scenario staging. All other choices remain equally likely.
        private static readonly int[] PinnedPool=Table.Where(x=>x.Dbf!=98121).Select(x=>x.Dbf).ToArray();
        internal static IReadOnlyList<int> RolledAnomalies=>Array.AsReadOnly(PinnedPool);
        private static readonly string[] BasicPowers={"CS1h_001","CS2_017","CS2_034","CS2_049","CS2_056","CS2_083b","CS2_101","CS2_102","DS1h_292","HERO_10bp","HERO_11bp"};

        internal static void Apply(Action<int,string,Action<Card>> register)
        {
            void Add(int dbf,string id,Action<Card> configure=null)=>register(dbf,id,card=>
            {
                card.Implemented=true;card.ExcludeFromLegacyRandomPools=true;card.Power=new Power();configure?.Invoke(card);
            });
            Add(101841,"YOG_530",card=>StartOfGameRules.Declare(card,source=>Activate(source.Game),owner=>Roll(owner.Game)));
            // The selected anomaly identity itself is revealed through the game's ANOMALY1 tag, not cast as a spell.
            foreach(var entry in Table) Add(entry.Dbf,entry.Id);
            Add(95114,"TTN_002t15e",card=>card.Power.Trigger=EndTurn(new DrawTask(),p=>p.Controller.RemainingMana>0));
            Add(103122,"TTN_002t20e",card=>card.Power.Trigger=EndTurn(new AddCardTo("GAME_005",EntityType.HAND),p=>p.Controller.RemainingMana>0));
            Add(103542,"TTN_002t21e",card=>card.Power.Trigger=new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource=TriggerSource.FRIENDLY,
                Condition=new SelfCondition(p=>p.Controller==p.Game.CurrentPlayer&&p.Controller.NumCardsPlayedThisTurn==1),
                SingleTask=new CustomTask((g,c,s,t,k)=>{if(t!=null)ShuffleFirst(c,t);})
            });
            Add(103551,"TTN_002t29e",card=>card.Power.Trigger=new Trigger(TriggerType.TURN_START)
            {
                TriggerSource=TriggerSource.FRIENDLY,
                RemoveAfterTriggered=true,
                SingleTask=StateTaskList.Suspendable("wild/TTN_002t29/hero-power/v1",
                    new DiscoverThenContinueTask((g,c,s,k)=>
                    {
                        var options=BasicPowers.Select(Cards.FromId).Where(p=>!p.IsSameCardAs(c.Hero.HeroPower.Card)).ToList();
                        var picked=DiscoverRealRules.Take(options,3,g).ToArray();
                        if(picked.Length>1)g.OnRandomHappened(true);
                        return picked;
                    }),
                    new CustomTask((g,c,s,t,k)=>
                    {
                        var chosen=k.Playables?.LastOrDefault();
                        if(chosen!=null)new ReplaceHeroPower(chosen.Card).Process(g,c,s,t,k);
                        if(s is Enchantment actor)actor.Remove();
                    }))
            });
            Add(105445,"TTN_002t30e",card=>card.Power.Trigger=EndTurn(new CustomTask((g,c,s,t,k)=>
            {
                var values=c.BoardZone.Interactable.Where(m=>!m.IsDead&&!m.ToBeDestroyed).ToArray();
                if(values.Length==0)return;
                if(values.Length>1)g.OnRandomHappened(true);
                Effects.Health_N(1).ApplyTo(values[g.Random.Next(values.Length)]);
            })));
            Add(103543,"TTN_002t41e",card=>card.Power.Trigger=new Trigger(TriggerType.TURN_START)
            {
                TriggerSource=TriggerSource.FRIENDLY,
                SingleTask=new AddEnchantmentTask("TTN_002t41e1",EntityType.HERO)
            });
            Add(103544,"TTN_002t41e1",card=>card.Power.Enchant=new Enchant(Effects.Attack_N(1)){IsOneTurnEffect=true});
            Add(101724,"TTN_002t43e",card=>card.Power.Aura=new Aura(AuraType.HAND,Effects.ReduceCost(1))
            {
                Restless=true,Condition=new SelfCondition(p=>p is Minion&&p.Game.CurrentPlayer==p.Controller&&p.Controller.NumMinionsPlayedThisTurn==0)
            });
            Add(101741,"TTN_002t44e"); // Drawing policy reads the selected, active anomaly at the native draw boundary.
            Add(103545,"TTN_002t45e1",card=>card.Power.Aura=new Aura(AuraType.HAND,Effects.ReduceCost(1))
            {
                Restless=true,Condition=new SelfCondition(p=>p is Spell&&p.Game.CurrentPlayer==p.Controller&&
                    !p.Game.HistoryFacts.Query.Casts().Any(f=>f.ControllerId==p.Controller.Id&&f.Turn==p.Game.Turn))
            });
            Add(95117,"TTN_002t9e",card=>card.Power.Aura=new Aura(AuraType.HEROPOWER,Effects.ReduceCost(1)));
        }

        private static Trigger EndTurn(ISimpleTask task,Func<IPlayable,bool> condition=null)=>new Trigger(TriggerType.TURN_END)
        {
            TriggerSource=TriggerSource.FRIENDLY,
            OwnerCondition=condition==null?null:new SelfCondition(condition),SingleTask=task
        };

        private static bool Roll(Game game)
        {
            // Official patch 28.2: one starting Cho'gall gives 50%; two starting copies guarantee one anomaly.
            // The retired launch-event anomaly is deliberately not injected into ordinary matches.
            if(game[Revealed]!=0)return false;
            int copies=game.Player1.DeckCards.Concat(game.Player2.DeckCards).Count(c=>c.Id=="YOG_530");
            if(copies<2)
            {
                game.OnRandomHappened(true);
                if(game.Random.Next(2)!=0)return false;
            }
            game.OnRandomHappened(true);
            game[Revealed]=PinnedPool[game.Random.Next(PinnedPool.Length)];
            if(game.History)game.PowerHistory.Add(PowerHistoryBuilder.TagChange(game.Id,Revealed,game[Revealed]));
            return true;
        }

        internal static void BeforeOpening(Game game)
        {
            if(game[Revealed]!=98140)return;
            foreach(var card in game.IdEntityDic.Values.OfType<IPlayable>().Where(p=>Golden(game,p.Card)).ToArray())
                card[GameTag.PREMIUM]=1;
        }

        internal static bool Golden(Game game,Card definition)=>game!=null&&game[Revealed]==98140&&
            definition.Type is CardType.SPELL or CardType.MINION or CardType.WEAPON or CardType.LOCATION or CardType.HERO;

        internal static void Activate(Game game)
        {
            int id=game[Revealed];
            if(game[Active]!=0||!Table.Any(x=>x.Dbf==id))return;
            game[Active]=id;
            var players=new[]{game.FirstPlayer,game.FirstPlayer.Opponent};
            if(id==95225)
            {
                var hands=players.Select(p=>p.HandZone.ToArray()).ToArray();
                for(int i=0;i<2;i++)
                    foreach(var card in DiscoverRealRules.Take(hands[1-i].ToList(),2,game))
                        if(!players[i].HandZone.IsFull)Generic.Copy(players[i],players[i].Hero,card,Zone.HAND);
                return;
            }
            foreach(var p in players)
            {
                void Grant(string effect)=>Generic.AddEnchantmentBlock(game,Cards.FromId(effect),p.Hero,p);
                switch(id)
                {
                    case 95096:
                        string upgraded=p.Hero.HeroPower.Card.Id switch{"HERO_10bp"=>"HERO_10bp2","HERO_11bp"=>"HERO_11bp2",_=>null};
                        if(upgraded!=null)new ReplaceHeroPower(Cards.FromId(upgraded)).Process(game,p,p.Hero,null);
                        else SpecificTask.JusticarTrueheart.Process(game,p,p.Hero,null,new TaskStack());
                        break;
                    case 95098: Generic.ChangeManaCrystal(p,1,false);break;
                    case 95085: Generic.DrawCard(p,Cards.FromId("OG_134"));break;
                    case 95087: Grant("TTN_002t15e");break;
                    case 95222: Grant("TTN_002t20e");break;
                    case 95224: Grant("TTN_002t21e");break;
                    case 95226: p.Hero.BaseHealth+=5;break;
                    case 98121: Grant("TTN_002t29e");break;
                    case 98122: Grant("TTN_002t30e");break;
                    case 98134: foreach(var card in p.HandZone.ToArray())Effects.ReduceCost(1).ApplyTo(card);break;
                    case 98140: foreach(var card in p.HandZone.Concat(p.DeckZone))card[GameTag.PREMIUM]=1;break;
                    case 98543: Generic.DrawCard(p,Cards.FromId("OG_123"));Generic.DrawCard(p,Cards.FromId("OG_123"));break;
                    case 101720: Grant("TTN_002t41e");break;
                    case 101723: Grant("TTN_002t43e");break;
                    case 101740: Grant("TTN_002t44e");break;
                    case 101799: Grant("TTN_002t45e1");break;
                    case 95106: Generic.Draw(p);Generic.Draw(p);break;
                    case 105444: Generic.DrawCard(p,Cards.FromId("TTN_922"));break;
                    case 95108: Grant("TTN_002t9e");break;
                    default:throw new InvalidOperationException("Unimplemented anomaly "+id);
                }
            }
        }

        internal static void ShuffleFirst(Controller owner,IPlayable card)
        {
            if(owner.Game[Active]!=95224||owner.Game.CurrentPlayer!=owner||owner.NumCardsPlayedThisTurn!=1||owner[TwistedTurn]==owner.Game.Turn)return;
            owner[TwistedTurn]=owner.Game.Turn;
            var play=owner.Game.HistoryFacts.Query.Plays().FirstOrDefault(f=>f.ControllerId==owner.Id&&f.Turn==owner.Game.Turn);
            if(!owner.DeckZone.IsFull&&play?.DefinitionKnown==true)
                Generic.ShuffleIntoDeck(owner,card,Entity.FromCard(owner,play.Definition.ReadDefinition()),true);
        }
        internal static IPlayable AffordableDraw(Controller owner,IPlayable selected)
        {
            if(selected!=null||owner.Game[Active]!=101740||owner.Game.CurrentPlayer!=owner||owner.NumCardsDrawnThisTurn!=0)return selected;
            // 28.2: preserve the actual top card if already affordable. Only expensive tops trigger a random alternate.
            if(owner.DeckZone.IsEmpty)return null;
            // In random-draw scenarios choose the ordinary provisional draw once; deterministic decks retain their top.
            var top=owner.DeckZone.DrawWithRandom?owner.DeckZone[owner.DeckZone.NextDrawIndex()]:owner.DeckZone.TopCard;
            if(top!=null&&CanAfford(owner,top))return top;
            var candidates=owner.DeckZone.Where(card=>CanAfford(owner,card)).ToArray();
            if(candidates.Length==0)return top;
            if(candidates.Length>1)owner.Game.OnRandomHappened(true);
            return candidates[owner.Game.Random.Next(candidates.Length)];
        }
                internal static bool CanAfford(Controller owner,IPlayable card)
        {
            if(card is Unknown)return false;
            var game=owner.Game;
            // Evaluate actual native hand pricing in an isolated graph: discounts, taxes, floors and alternate
            // payment all depend on hand residence (even those implemented outside ordinary Aura/CostState).
            // Do not perform a draw: Draw/Topdeck reactions cannot manufacture affordability for the candidate.
            var detached=game.CloneDetached(((long)game.Turn<<32)^(uint)card.Id);
            detached[Active]=0;
            var player=owner==game.Player1?detached.Player1:detached.Player2;
            if(!detached.IdEntityDic.TryGetValue(card.Id,out var hypothetical)||hypothetical.Zone!=player.DeckZone)return false;
            if(player.HandZone.IsFull)player[GameTag.MAXHANDSIZE]=player.HandZone.Count+1;
            using var handState=player.HandZone.DeferCardStateEntry();
            using var handEntry=detached.Facts.HandEntry(hypothetical,HistoryHandEntryKind.Draw,Zone.DECK);
            player.DeckZone.Remove(hypothetical);
            Generic.AddHandPhase(player,hypothetical);
            detached.AuraUpdate();
            return hypothetical.Zone==player.HandZone&&CostRules.CanPay(player,CostRules.Quote(player,hypothetical));
        }
    }
}
