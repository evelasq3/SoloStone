// SPDX-License-Identifier: AGPL-3.0-only
// Shared with the Dalaran Heist board effects adapted from OpenHS Server.
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    internal static class BoardRotationRules
    {
        internal static void RotateMinions(Controller c, IEntity source, bool thisWay)
        {
            var mine = thisWay ? c.BoardZone.FirstInteractable : c.BoardZone.LastInteractable;
            var theirs = thisWay ? c.Opponent.BoardZone.LastInteractable : c.Opponent.BoardZone.FirstInteractable;
            var moves = new List<(Minion Minion, int Position)>();
            if (mine != null) moves.Add((mine, thisWay ? 0 : int.MaxValue));
            if (theirs != null) moves.Add((theirs, thisWay ? int.MaxValue : 0));
            SwitchSides(moves, source);
        }

        internal static void SwitchSides(List<(Minion Minion, int Position)> moves, IEntity source)
        {
            var transfers = moves.Select(move => (move.Minion, move.Position, Destination: move.Minion.Controller.Opponent)).ToArray();
            var dormant = transfers.Select(move => DormantRules.PreserveControl(move.Minion)).ToArray();
            var history = transfers.Select(move =>
                move.Destination.BoardZone.IsFull && !transfers.Any(other => other.Minion.Controller == move.Destination)
                    ? null : move.Minion.Game.Facts.ControlTransfer(move.Minion, source)).ToArray();
            try
            {
                foreach (var move in transfers) move.Minion.Controller.BoardZone.Remove(move.Minion);
                transfers.FirstOrDefault().Minion?.Game.AuraUpdate();
                foreach (var move in transfers)
                {
                    var minion = move.Minion;
                    var owner = move.Destination;
                    minion.Controller = owner;
                    minion[GameTag.CONTROLLER] = owner.PlayerId;
                    if (owner.BoardZone.IsFull)
                    {
                        minion.AttackableByRush = false;
                        minion.Game.RushMinions.RemoveAll(id => id == minion.Id);
                        owner.GraveyardZone.Add(minion);
                        continue;
                    }
                    owner.BoardZone.Add(minion, Math.Min(move.Position, owner.BoardZone.SlotCount), applyEntrySetters: false, preserveAge: true);
                    bool activeTurn = owner == minion.Game.CurrentPlayer && !minion.IsDormant
                        && minion.NumAttacksThisTurn < CombatRules.AttackLimit(minion);
                    bool rushOnly = activeTurn && minion.IsRush && !minion.HasCharge;
                    minion.IsExhausted = !activeTurn || (!minion.HasCharge && !minion.IsRush);
                    minion.AttackableByRush = rushOnly;
                    minion.Game.RushMinions.RemoveAll(id => id == minion.Id);
                    if (rushOnly && !minion.Game.RushMinions.Contains(minion.Id)) minion.Game.RushMinions.Add(minion.Id);
                }
            }
            finally
            {
                for (int i = history.Length - 1; i >= 0; i--) history[i]?.Dispose();
                for (int i = dormant.Length - 1; i >= 0; i--) dormant[i]?.Dispose();
            }
            transfers.FirstOrDefault().Destination?.Game.AuraUpdate();
        }
    }
}
