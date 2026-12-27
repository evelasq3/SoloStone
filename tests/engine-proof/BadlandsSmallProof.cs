using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class BadlandsSmallProof
{
    [GroupProof("badlands-small-cards")]
    internal static void Run()
    {
        foreach (bool history in new[] {false,true})
        {
            foreach (bool fresh in new[] {false,true})
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var spell=Add(p,"WW_325");
                if (!fresh) {End(g); End(g);}
                Core2026Proof.Check(spell.Cost==(fresh?1:3), "Dehydrate conditional cost and expiry");
                var target=Summon(p.Opponent,"CS2_182");
                p.Hero.Damage=7;
                PlayEntity(g,p,spell,target);
                Core2026Proof.Check(target.Damage==4 && p.Hero.Damage==3 && p.UsedMana==(fresh?1:3),"Dehydrate damage, Lifesteal, actual payment");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                Play(g,p,"DEEP_002");
                Core2026Proof.Check(p.BoardZone.Count==1 && new[]{"DEEP_002t","DEEP_002t2","DEEP_002t3"}.Contains(p.BoardZone.First().Card.Id),"Elemental Companion creates one printed token");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var hiffar=Summon(p,"DEEP_002t");
                var spell=Add(p,"CS2_029");
                g.AuraUpdate();
                Core2026Proof.Check(spell.Cost==spell.Card.Cost-1,"Hiffar spell aura");
                Kill(g,hiffar);
                Core2026Proof.Check(spell.Cost==spell.Card.Cost,"Hiffar aura expires");
                Summon(p,"DEEP_002t2");
                Core2026Proof.Check(p.CurrentSpellPower==2,"Luekk printed spell damage two");
                Core2026Proof.Check(Summon(p,"DEEP_002t3").CantBeTargetedBySpells,"Me'sho spell immunity");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var weapon=(Weapon)Play(g,p,"DEEP_014");
                var held=p.HandZone.Count;
                Core2026Proof.Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)) && p.HandZone.Count==held+1 && weapon.Durability==1,"Quick Pick draws after first attack");
                End(g);End(g);held=p.HandZone.Count;
                Core2026Proof.Check(g.Process(HeroAttackTask.Any(p,p.Opponent.Hero)) && p.HandZone.Count==held+1,"Quick Pick draws after final attack");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var gem=Summon(p,"DEEP_023"); var ally=Summon(p,"CS2_182");
                ally.Damage=3; p.Hero.Damage=5; p.Opponent.Hero.Damage=5;
                End(g);
                Core2026Proof.Check(ally.Damage==1 && p.Hero.Damage==3 && p.Opponent.Hero.Damage==5,"Hidden Gem heals all and only friendly characters");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                Summon(p.Opponent,"CS2_182"); Summon(p,"CS2_182");
                Play(g,p,"WW_090");
                Core2026Proof.Check(p.Opponent.BoardZone.Count==0 && p.BoardZone.Count==1 && p.BoardZone.First().Card.Id=="WW_090t","Tumbleweed damages both sides then summons");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                Kill(g,Summon(p,"WW_331"));
                var oil=p.HandZone.Single(c=>c.Card.Id=="WW_331t");
                Summon(p,"DEEP_002t2");
                PlayEntity(g,p,oil,p.Opponent.Hero);
                Core2026Proof.Check(p.Opponent.Hero.Damage==2,"Snake Oil deals zero base plus Spell Damage");
                Kill(g,Summon(p,"WW_332"));
                Core2026Proof.Check(p.Opponent.DeckZone.Count(c=>c.Card.Id=="WW_331t")==2,"Snake Oil Seller shuffles into enemy deck");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var y=Summon(p.Opponent,"CS2_182"); var z=Summon(p.Opponent,"CS2_182");
                var beam=Add(p,"WW_336"); Core2026Proof.Check(beam.Cost==5,"Beam costs one less per enemy minion");
                PlayEntity(g,p,beam); Core2026Proof.Check(y.Damage==3 && z.Damage==3 && p.Opponent.Hero.Damage==3,"Beam damages all enemies");
                var horizon=Add(p,"WW_366"); Core2026Proof.Check(horizon.Cost==10-(p.HandZone.Count-1),"Horizon discounts other cards");
                var hand=p.HandZone.Count; var longarm=(Minion)Play(g,p,"WW_342");
                Core2026Proof.Check(longarm.AttackDamage==1+hand,"Longarm gains Attack for all other cards");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var mountain=(Minion)Play(g,p,"WW_382");
                Core2026Proof.Check(p.OverloadOwed==2 && mountain[GameTag.MEGA_WINDFURY]==1,"Walking Mountain printed Overload two and Mega-Windfury");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                var holy=Entity.FromCard(p,Cards.FromId("CS2_089"),zone:p.DeckZone);
                Core2026Proof.Check(holy.Card[GameTag.SPELL_SCHOOL]==5,"holy fixture");
                Kill(g,Summon(p,"WW_344")); Core2026Proof.Check(holy.Zone==p.HandZone,"Silverwing draws Holy spell");
                var beast=Entity.FromCard(p,Cards.FromId("CS2_127"),zone:p.DeckZone);
                // Opening deck is Wisps; the inserted Beast is the only candidate.
                Play(g,p,"WW_351"); Core2026Proof.Check(beast.Zone==p.HandZone && beast.Cost==System.Math.Max(0,beast.Card.Cost-3),"Cattle Rustler draws and discounts actual Beast");
            }
            {
                var g=HeroDivineShieldProof.NewGame(history); var p=g.Player1;
                Kill(g,Summon(p,"DEEP_005"));
                Core2026Proof.Check(p.BoardZone.Count==2 && p.BoardZone.All(m=>m.Card.Cost<=3 && m.Card[GameTag.DEATHRATTLE]!=0),"Obsidian Revenant deathrattle summons two eligible minions");
            }
        }
        System.Console.WriteLine("PASS Badlands small cards: Dehydrate cost and healing, elemental companion tokens, Quick Pick, Obsidian Revenant");
    }
}
