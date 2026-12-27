using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class BadlandsShamanWarlockProof
{
    [GroupProof("badlands-shaman-warlock")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var beast=Summon(p,"CS2_127");
                var drawn=Entity.FromCard(p,Cards.FromId("CS2_127"),zone:p.DeckZone);
                Play(g,p,"WW_027",beast);
                Core2026Proof.Check(beast.AttackDamage==3&&beast.Health==7&&drawn.Zone==p.HandZone,"Trusty Companion buffs and draws same race");
            }
            foreach(bool met in new[]{false,true})
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                if(met){Play(g,p,"DEEP_002t3");End(g);End(g);}
                Play(g,p,"WW_326");Core2026Proof.Check(p.OverloadOwed==(met?0:2),"Minecart skips proper overload event only after elemental");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var spell=Entity.FromCard(p,Cards.FromId("CS2_029"),zone:p.DeckZone);
                var cactus=(Minion)Play(g,p,"WW_327");
                Core2026Proof.Check(spell.Zone==p.HandZone,"Cactus Cutter draws spell");
                PlayEntity(g,p,spell,p.Opponent.Hero);
                Core2026Proof.Check(cactus.AttackDamage==cactus.Card.ATK+1&&cactus.Health==cactus.Card.Health+2&&cactus.HasTaunt,"Cactus buffs when actual drawn card cast");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var a=Summon(p.Opponent,"CS2_182");var b=Summon(p.Opponent,"CS2_182");var c=Summon(p.Opponent,"CS2_182");
                Play(g,p,"DEEP_032",b);
                Core2026Proof.Check(a.IsFrozen&&b.IsFrozen&&c.IsFrozen&&p.Hero.Damage==3,"Soulfreeze all neighboring characters");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                foreach(var x in p.DeckZone.ToArray()){p.DeckZone.Remove(x);p.SetasideZone.Add(x);}
                var barrel=Entity.FromCard(p,Cards.FromId("WW_044t"),zone:p.DeckZone);
                var wisp=Entity.FromCard(p,Cards.FromId("CS2_231"),zone:p.DeckZone);
                var yeti=Entity.FromCard(p,Cards.FromId("CS2_182"),zone:p.DeckZone);
                var top=Entity.FromCard(p,Cards.FromId("CS2_029"),zone:p.DeckZone);
                Play(g,p,"WW_092");
                var choice=p.Choice.Choices.Single(id=>g.IdEntityDic[id].Card.Id==wisp.Card.Id);
                var restored=Game.LoadSnapshot(g.SaveSnapshot()); PlayerDecisionProof.Answer(restored,choice);
                Core2026Proof.Check(restored.IdEntityDic[wisp.Id].Zone==restored.Player1.HandZone&&restored.IdEntityDic[barrel.Id].Zone==restored.Player1.GraveyardZone
                    &&restored.IdEntityDic[yeti.Id].Zone==restored.Player1.GraveyardZone&&restored.IdEntityDic[top.Id].Zone==restored.Player1.DeckZone
                    &&restored.Player2.Hero.Damage==4,"Fracking private bottom-three decision and destroyed Sludge");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"WW_383");Generic.Draw(p);
                var spell=Entity.FromCard(p,Cards.FromId("CS2_029"),zone:p.DeckZone);
                Generic.Draw(p,spell);
                Core2026Proof.Check(p.HandZone.Count(x=>x.Card.Id=="CS2_029")==2,"Dryscale copies next actual spell after non-spell");
                Generic.Draw(p,Entity.FromCard(p,Cards.FromId("CS2_024"),zone:p.DeckZone));
                Core2026Proof.Check(p.HandZone.Count(x=>x.Card.Id=="CS2_024")==1,"Dryscale consumes once");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                p.Hero.Damage=8;Play(g,p,"WW_080",p.Hero);
                var choice=p.Choice.Choices.First();PlayerDecisionProof.Answer(g,choice);
                Core2026Proof.Check(p.Hero.Damage==3&&p.HandZone.Any(x=>x.Id==choice),"Amphibious Elixir heals, then Discover");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var cheap=Entity.FromCard(p,Cards.FromId("CS2_231"),zone:p.DeckZone);
                var costly=Entity.FromCard(p.Opponent,Cards.FromId("CS2_182"),zone:p.Opponent.DeckZone);
                Kill(g,Summon(p,"WW_399"));
                Core2026Proof.Check(cheap.Zone==p.GraveyardZone&&costly.Zone==p.Opponent.HandZone,"Duelist destroys the lower-cost drawn card");
            }
        }
        System.Console.WriteLine("PASS Badlands Shaman/Warlock cards");
    }
}
