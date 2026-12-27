using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Tasks.PlayerTasks
{
    public sealed class ActivateTitanTask : PlayerTask
    {
        internal long DecisionId { get; }
        public ActivateTitanTask(Controller owner, Minion body, int ability, IPlayable target = null)
        {
            PlayerTaskType = PlayerTaskType.ACTIVATE_TITAN;
            Game = owner.Game; Controller = owner; Source = body; ChooseOne = ability;
            ActionTarget = target; DecisionId = Game.OptionsDecisionId;
        }
        public override bool Process() => TitanRules.Use(Controller,Source as Minion,ChooseOne,ActionTarget);
        public override string FullPrint() => $"ActivateTitanTask => [{Controller.Name}] {Source} ability {ChooseOne}";
    }
}
