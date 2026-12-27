using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class TitansRegistration
    {
        internal static void Apply()
        {
            TitanRules.Register("TTN_075", new[] { "TTN_075t", "TTN_075t2", "TTN_075t3" });
            TitanRules.Register("TTN_092", new[] { "TTN_092t1", "TTN_092t2", "TTN_092t3" });
            TitanRules.Register("TTN_415", new[] { "TTN_415t", "TTN_415t2", "TTN_415t3" });
            TitanRules.Register("TTN_429", new[] { "TTN_429t", "TTN_429t2", "TTN_429t3" });
            TitanRules.Register("TTN_721", new[] { "TTN_721t", "TTN_721t1", "TTN_721t2" });
            TitanRules.Register("TTN_737", new[] { "TTN_737t", "TTN_737t1", "TTN_737t3" });
            TitanRules.Register("TTN_800", new[] { "TTN_800t", "TTN_800t2", "TTN_800t3" });
            TitanRules.Register("TTN_858", new[] { "TTN_858t1", "TTN_858t2", "TTN_858t3" });
            TitanRules.Register("TTN_862", new[] { "TTN_862t1", "TTN_862t2", "TTN_862t3" });
            TitanRules.Register("TTN_903", new[] { "TTN_903t", "TTN_903t2", "TTN_903t3" });
            TitanRules.Register("TTN_960", new[] { "TTN_960t2", "TTN_960t3", "TTN_960t4" }, TitansAbilitiesWave4.HasPortal);
            TitanRules.Register("YOG_516", new[] { "YOG_516t", "YOG_516t2", "YOG_516t3" });

            TitanRules.RegisterTargets("TTN_075t", (owner, body) =>
                TitanRules.Minions(owner).Cast<ICharacter>()
                    .Concat(TitanRules.Minions(owner.Opponent))
                    .Concat(new ICharacter[] { owner.Hero, owner.Opponent.Hero })
                    .Where(t => t.Id != body.Id && TitanRules.ValidCharacter(owner, t))
                    .Cast<IPlayable>());
            TitanRules.RegisterTargets("TTN_429t", (owner, body) =>
                TitanRules.Minions(owner).Concat(TitanRules.Minions(owner.Opponent))
                    .Where(m => m[GameTag.TITAN] == 0 && TitanRules.ValidCharacter(owner, m)));
            TitanRules.RegisterTargets("TTN_429t2", (owner, body) =>
                TitanRules.Minions(owner.Opponent).Where(m => TitanRules.ValidCharacter(owner, m)));
            TitanRules.RegisterTargets("TTN_737t", (owner, body) =>
                TitanRules.Minions(owner.Opponent).Where(m => TitanRules.ValidCharacter(owner, m)));
            TitanRules.RegisterTargets("TTN_800t2", (owner, body) =>
                TitanRules.Minions(owner).Concat(TitanRules.Minions(owner.Opponent))
                    .Where(m => m.Id != body.Id && TitanRules.ValidCharacter(owner, m)));
            TitanRules.RegisterTargets("YOG_516t", (owner, body) =>
                owner.BoardZone.IsFull
                    ? Array.Empty<IPlayable>()
                    : TitanRules.Minions(owner.Opponent).Where(m => TitanRules.ValidCharacter(owner, m)));
        }
    }
}
