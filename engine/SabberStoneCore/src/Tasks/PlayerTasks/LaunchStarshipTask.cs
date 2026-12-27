using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
    /// <summary>Launch the controller's building Starship (power option with GDB_905 launch ability sub-option).</summary>
    public sealed class LaunchStarshipTask : PlayerTask
    {
        internal long DecisionId { get; }

        public LaunchStarshipTask(Controller controller, Minion starship)
        {
            PlayerTaskType = PlayerTaskType.LAUNCH_STARSHIP;
            Game = controller.Game;
            Controller = controller;
            Source = starship;
            DecisionId = Game.OptionsDecisionId;
        }

        public static LaunchStarshipTask Any(Controller controller, Minion starship) =>
            new LaunchStarshipTask(controller, starship);

        public override bool Process() => StarshipRules.Launch(Controller, Source as Minion, free: false);

        public override string FullPrint() => $"LaunchStarshipTask => [{Controller.Name}] launch {Source}";
    }
}
