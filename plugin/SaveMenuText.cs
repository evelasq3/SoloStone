// Presentation only. Save names, internal reasons, diagnostics and control ids keep their original values.
internal static class SaveMenuText
{
    internal static string Level(string id)
    {
        string key = NpcDifficultyIds.Resolve(id);
        return LocalUiText.Get("difficulty.name." + key, NpcDifficultyIds.Name(key));
    }

    internal static string Summary(string id)
    {
        string key = NpcDifficultyIds.Resolve(id);
        return LocalUiText.Get("difficulty.summary." + key, NpcDifficultyIds.Summary(key));
    }

    internal static string PaceRow(double classXp, double rewards, double track) =>
        LocalUiText.Format("pace.row", "{2}x Rewards Track XP · {0}x class XP · {1}x Arena and adventures", classXp, rewards, track);

    internal static string PaceTip(string id, string summary) =>
        LocalUiText.Format("pace.tip", "{0}", LocalUiText.Get("pace.summary." + id, summary));

    internal static string Unavailable(string reason) =>
        LocalUiText.Format("save.unavailable", " (unavailable: {0})",
            LocalUiText.Get("save.problem." + reason.Replace(' ', '-'), reason));

    internal static string Error(string message)
    {
        switch (message)
        {
            case "A save with that name already exists.": return LocalUiText.Get("save.error.duplicate", message);
            case "Save name must be 1–32 plain characters.": return LocalUiText.Get("save.error.name", message);
            case "Maximum 20 saves reached.": return LocalUiText.Get("save.error.full", message);
            case "Unknown save selection.": return LocalUiText.Get("save.error.unknown", message);
            case "Home is busy.": return LocalUiText.Get("save.error.busy", message);
            case "Finish the pending reward first.": return LocalUiText.Get("save.error.reward", message);
            case "Finish the current match first.": return LocalUiText.Get("save.delete.refused-match", message);
            default: return message;
        }
    }

    internal static string Notice(string reason, string name, bool dropped, string plain, string original)
    {
        string target = name ?? LocalUiText.Get("save.notice.last", "your last save");
        if (dropped) return LocalUiText.Format("save.notice.dropped", original, target);
        switch (reason)
        {
            case "relaunch-unavailable": return LocalUiText.Get("save.notice.relaunch-unavailable", original);
            case "unclean-exit":
            case "open-failed": return LocalUiText.Format("save.notice." + reason, original, target);
            default: return LocalUiText.Format("save.notice.not-opened", original, target,
                LocalUiText.Get("save.notice." + reason, plain));
        }
    }
}
