using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class BadlandsMageProof
{
    [GroupProof("badlands-mage-elementals")]
    internal static void Run()
    {
        foreach(bool history in new[]{false,true})
        {
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var mantle=Add(p,"DEEP_004");
                Play(g,p,"CS2_023");
                Core2026Proof.Check(mantle.Cost==4,"Mantle counts paid spell after entry");
                End(g);End(g);
                Core2026Proof.Check(g.CloneExact(history:history).IdEntityDic[mantle.Id].Card.Id=="DEEP_004" && mantle.Cost==4,"Mantle persists");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"DEEP_000");
                Summon(p,"CS2_231");Summon(p,"CS2_182");
                End(g);End(g);
                Core2026Proof.Check(p.BoardZone.Count(m=>m.Card.Id=="CS2_182")==2 && p.SecretZone.Count==0,"Ward copies highest-cost minion on own turn");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"WW_422");End(g);
                Play(g,p.Opponent,"CS2_182");
                Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="CS2_182" && x.Cost==0)&&p.SecretZone.Count==0,"Vein copies freshly entered enemy card");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"DEEP_002t2");
                End(g);End(g);
                var giant=Add(p,"WW_025");Core2026Proof.Check(giant.Cost==giant.Card.Cost-1,"one elemental turn");
                Play(g,p,"DEEP_002t3");Core2026Proof.Check(giant.Cost==giant.Card.Cost-2,"current elemental turn counts");
                Play(g,p,"WW_424");
                Core2026Proof.Check(p.BoardZone.Count(m=>m.Card.Id=="WW_424")==3,"Surger excludes own play and copies twice");
                End(g);End(g);End(g);End(g);
                Core2026Proof.Check(giant.Cost==giant.Card.Cost,"blank turn breaks streak");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Summon(p,"WW_430");
                var spell=Add(p,"CS2_029");g.AuraUpdate();Core2026Proof.Check(spell.Cost==1,"Tae floor one");
                Core2026Proof.Check(p.HandZone.Any(x=>x.Card.Id=="CS2_231" && x.Cost==0),"starting cards unaffected");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                var elemental=Entity.FromCard(p,Cards.FromId("DEEP_002t3"),zone:p.DeckZone);
                Play(g,p,"WW_429");
                var copies=p.HandZone.OfType<Minion>().Where(x=>x.Card.Id=="DEEP_002t3").ToArray();
                Core2026Proof.Check(copies.Length==2 && copies.Contains(elemental) && copies.All(x=>x.Cost==2&&x.AttackDamage==2&&x.Health==2),"Mes'Adune creates two correctly sized halves");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history);var p=g.Player1;
                Play(g,p,"WW_427");
                Core2026Proof.Check(p.Opponent.Hero.Damage==10 && p.BoardZone.Count==1 && p.BoardZone.First().Card.Cost==10,"Sunset Volley splits and summons");
            }
        }
        System.Console.WriteLine("PASS Badlands Mage and elemental streak cards");
    }
}
