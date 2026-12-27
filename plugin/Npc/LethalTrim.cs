using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

// The lethal search keeps the first winning line it finds, with every card it happened to try on the way: a heal on an enemy
// minion, removal on an own one, or a draw that changes the hand and so ends the proven plan before the win. This leaves out each
// played card and hero power the win does not need. A shorter line has to pass the same samples as the first one.
internal sealed class LethalTrim : INodeJob
{
    internal const int Nodes = 512;
    private readonly FairBotState state;
    private int at, nodes;
    private LethalJob check;
    private BotAction[] shorter;
    // Always a proven win.
    internal IReadOnlyList<BotAction> Line { get; private set; }
    public bool IsDone { get; private set; }

    internal LethalTrim(FairBotState state, IReadOnlyList<BotAction> line)
    {
        this.state = state; Line = line; at = line.Count;
        // With a Secret in play a step can be there to test for it.
        if (state.Facts.OpponentSecretCount > 0 || line.Any(a => a.Type == PlayerTaskType.CHOOSE)) IsDone = true;
        else Next();
    }
    private void Next()
    {
        check = null;
        while (--at >= 0) {
            if (Line[at].Type != PlayerTaskType.PLAY_CARD && Line[at].Type != PlayerTaskType.HERO_POWER) continue;
            shorter = Line.Where((a, i) => i != at).ToArray();
            if (shorter.Length > 0) { check = LethalJob.Verify(state, shorter, Nodes); return; }
        }
        IsDone = true;
    }
    public void StepNode()
    {
        if (IsDone) return;
        if (nodes++ >= Nodes) { IsDone = true; return; }
        check.StepNode();
        if (!check.IsDone) return;
        if (check.Result.Outcome == LethalOutcome.Found) Line = shorter;
        Next();
    }
}
