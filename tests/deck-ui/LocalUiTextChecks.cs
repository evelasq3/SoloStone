using System.Text.Json;
using System.Text.RegularExpressions;

internal static class LocalUiTextChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var assembly = typeof(LocalUiText).Assembly;
        const string prefix = "SoloStone.Ui.";
        Dictionary<string, string> Read(string resource)
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            using var json = JsonDocument.Parse(stream);
            return json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
        }

        var english = Read(prefix + "enUS.json");
        string englishHelp = string.Format(english["help.body"], NativeHelpText.DiscordInvite);
        string[] helpLines = englishHelp.Split('\n');
        check(english["help.body"] == NativeHelpText.BodyFormat && englishHelp == NativeHelpText.Body,
            "English Help resource and native fallback match");
        check(englishHelp.Length <= 720 && helpLines.Length <= 14 && helpLines.All(line => line.Length <= 120),
            "English Help fits the 1280x720 popup budget");
        check(englishHelp.Contains("Requires Hearthstone. Blizzard IP & contributors: see Credits."),
            "English Help states client requirement and points to Credits");
        CheckHelpControls(check);
        CheckReportText(check, english);
        CheckCreditsControls(check, english, Read(prefix + "zhCN.json"));
        CheckTrackerText(check);
        var files = assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        check(files.Contains(prefix + "zhCN.json"), "Chinese translations are embedded");
        foreach (string id in GameLanguage.Locales)
            check(files.Contains(prefix + id + ".json"), "Translations embedded for " + id);
        foreach (string file in files)
        {
            var table = Read(file);
            check(english.Keys.ToHashSet().SetEquals(table.Keys), file + " matches English keys");
            foreach (var (key, value) in table)
            {
                check(!string.IsNullOrWhiteSpace(value) && !value.Contains(@"\n"), file + " valid text " + key);
                static IEnumerable<string> Slots(string text) =>
                    Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).OrderBy(v => v);
                check(Slots(value).SequenceEqual(Slots(english[key])), file + " placeholders " + key);
                _ = string.Format(value, new object[Slots(english[key]).Count()]);
            }
        }
        CheckAllLocales(check, id => Read(prefix + id + ".json"));

        string locale = "zhCN";
        LocalUiText.LocaleProvider = () => locale;
        try
        {
            check(LocalUiText.Get("menu.change-profile", "") == "切换存档" && LocalUiText.Get("menu.report-issue", "") == "报告问题",
                "Chinese game menu entries");
            check(LocalUiText.Get("report.title", "") == "报告问题" && LocalUiText.Get("report.export", "") == "导出日志"
                && NativeReportText.BusyHeader == "正在导出日志" && NativeReportText.BusyBody.Contains("Discord")
                && NativeReportText.ReadyHeader == "报告已就绪",
                "Chinese report dialog header and button");
            check(NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("资源管理器")
                && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("剪贴板")
                && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("文件选择器")
                && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("文件位置：")
                && NativeReportText.ExportedReady("/tmp/r.zip", true, false, true).Contains("访达")
                && NativeReportText.ExportedReady("/home/deck/r.zip", false, true, false).Contains("文件管理器")
                && NativeReportText.ExportedReady("/home/deck/r.zip", false, true, false).Contains("未能自动复制"),
                "Chinese report ready popup matches platform and copy state");
            foreach (bool isMacOs in new[] { false, true })
            foreach (bool isWine in new[] { false, true })
            foreach (bool copied in new[] { true, false })
            {
                if (isMacOs && isWine) continue;
                string zhReady = NativeReportText.ExportedReady(new string('a', 160), isMacOs, isWine, copied);
                string[] zhLines = zhReady.Split('\n');
                check(zhReady.Length <= 720 && zhLines.Length <= 14 && zhLines.All(line => line.Length <= 120),
                    $"Chinese ExportedReady fits popup budget ({isMacOs},{isWine},{copied})");
            }
            check(NativeReportText.Body(false, false).Contains("资源管理器") && NativeReportText.Body(true, false).Contains("访达")
                && NativeReportText.Body(false, true).Contains("在文件管理器中显示") && NativeReportText.Body(false, true).Contains("路径")
                && NativeReportText.Body(false, false).Contains(NativeHelpText.DiscordInvite),
                "Chinese report bodies match platform and preserve invite");
            check(LocalUiText.Get("save.choose", "") == "选择存档" && LocalUiText.Get("save.create", "") == "创建存档", "Chinese save headers");
            check(LocalUiText.Get("save.cosmetics", "") == "解锁全部外观" && LocalUiText.Get("save.cards", "") == "解锁当前环境全部卡牌"
                && LocalUiText.Get("save.hint", "").Contains("无法更改"), "Chinese sandbox options and lock warning");
            check(NpcDifficultyIds.All.Select(SaveMenuText.Level).SequenceEqual(new[] { "简单", "中等", "困难", "不公平" })
                && SaveMenuText.Level(NpcDifficultyIds.Unfair) == "不公平"
                && SaveMenuText.Summary(NpcDifficultyIds.Unfair) == "透视隐藏卡牌，无刻意失误"
                && SaveMenuText.Level(NpcDifficultyIds.LegacyExtreme) == "不公平"
                && SaveMenuText.Summary(NpcDifficultyIds.LegacyExtreme) == "透视隐藏卡牌，无刻意失误", "Chinese difficulty rows");
            check(SaveMenuText.Estimate("2.6", "31").Contains("2.6 小时") && SaveMenuText.PaceTip("relaxed-6x", "").Contains("6 倍"), "Chinese pace");
            const string name = "自定义 {0} Save";
            const string created = "2026-01-02T00:00:00Z";
            foreach (bool readable in new[] { true, false })
            {
                string body = NativeSaveDeleteText.Body(name, created, readable, true, "Bronze 3", 0, true, 4);
                check(body.Split('\n').Length == 4 && !body.Contains(@"\n") && body.Contains(name)
                    && body.Contains("2026年1月2日") && body.Contains("无法在游戏内恢复"), "Chinese confirmation preserves the name and uses real line breaks");
                check(readable ? body.Contains("青铜 3") && body.Contains("无限") && body.Contains("套牌数：4")
                    : body.Contains("无法读取") && !body.Contains("青铜"), "Chinese delete details");
            }
            var current = ProfileMenuRules.ManageRow("slot", name, false, true);
            check(current.Id == "save.current:slot" && current.Locked && current.Label == name + "（当前）"
                && ProfileMenuRules.ManageRow("legacy", name, true, false).Label == name + "（无法删除）", "Chinese labels preserve control ids");
            check(NativeSaveDeleteText.Failure("refused-current").Contains("切换存档")
                && NativeSaveDeleteText.Failure("failed:IO") == "无法删除存档：IO", "delete refusal and diagnostic");
            check(SaveMenuText.Unavailable("save file missing") == "（不可用：存档文件缺失）"
                && SaveMenuText.Unavailable("options unreadable").Contains("无法读取设置文件"), "localized unavailable rows");
            check(SaveMenuText.Notice("save-missing", name, false, "", "").Contains("存档文件缺失")
                && SaveMenuText.Notice("save-missing", name, true, "", "").Contains("移除"), "missing and removed saves are distinct");
            var opponentKeys = english.Keys.Where(key => key.StartsWith("picker.opponent-", StringComparison.Ordinal)).ToArray();
            check(opponentKeys.Length >= 25 && opponentKeys.All(key => LocalUiText.Get(key, "") != english[key]),
                "Chinese Casual opponent settings, filter labels and refusals have translations");
            check(LocalUiText.Get("picker.opponent-settings", "") == "对手设置"
                && LocalUiText.Format("picker.opponent-filter-count", "", 3) == "对手套牌数：3"
                && LocalUiText.Get("picker.opponent-invalid-deck", "").Contains("完整"), "Chinese opponent controls format values and deck refusals");
            check(LocalUiText.Get("options.solostone", "") == "SoloStone 设置" && LocalUiText.Get("options.tracker", "") == "记牌器设置"
                && LocalUiText.Get("options.deck-inference", "").Contains("\n") && LocalUiText.Get("options.countdown", "").Contains("\n"),
                "Chinese options titles and two-line labels");
            check(LocalUiText.Format("options.pace", "", LocalUiText.Get("pace.name.standard-2x", "")) == "成长速度：标准"
                && LocalUiText.Format("options.difficulty", "", SaveMenuText.Level("hard")) == "对手难度：困难"
                && LocalUiText.Format("options.language", "", LocalUiText.Get("language.name.zhCN", "")) == "语言：简体中文"
                && LocalUiText.Format("options.restart", "", LocalUiText.Format("options.ui-mode", "", LocalUiText.Get("options.ui-mode.Phone", ""))) == "界面模式：手机（重启生效）",
                "Chinese options values, including a pending restart");
            check(LocalUiText.Get("options.tracker.enable-all", "") == "全部开启" && LocalUiText.Get("options.tracker.disable-all", "") == "全部关闭",
                "Chinese tracker master switch");
            string help = LocalUiText.Format("help.body", "", "invite");
            check(LocalUiText.Get("credits.button", "") == "致谢" && NativeReportText.BarTooltip.Contains("Discord")
                && help.Contains("Discord：invite\n\n")
                && help.StartsWith("SoloStone 是由社区推动的免费项目（github.com/KeyStarr/SoloStone）")
                && help.Contains("应要求退款。\n\n<b>构筑对战</b>") && help.Contains("暴雪知识产权声明与贡献者见「致谢」"),
                "Chinese Help starts with the refund notice, points to Credits for Blizzard IP, and preserves the supplied invite");
            check(LocalUiText.Get("future.key", "fallback") == "fallback", "unknown key fallback");
            foreach (var id in new[] { "xxXX", null, "enUS" })
            {
                locale = id;
                help = LocalUiText.Format("help.body", "", "invite");
                check(LocalUiText.Get("options.tracker", "") == "Tracker Options" && LocalUiText.Format("options.difficulty", "", SaveMenuText.Level("hard")) == "NPC Difficulty: Hard"
                    && help.Contains("Discord: invite") && help.StartsWith("SoloStone is a free, community-driven project (github.com/KeyStarr/SoloStone).")
                    && help.Contains("should ask for a refund.\n\n<b>Constructed</b>"), "English options and Help fallback");
                check(LocalUiText.Get("menu.change-profile", "") == "Change Profile" && LocalUiText.Get("menu.report-issue", "") == "Report Bug",
                    "English game menu fallback");
                check(NativeReportText.Body(false, false).Contains("Explorer") && NativeReportText.Body(true, false).Contains("Finder")
                    && NativeReportText.Body(false, true).Contains("Show the zip in your file manager") && NativeReportText.Body(false, true).Contains("path")
                    && NativeReportText.Body(false, false).Contains(NativeHelpText.DiscordInvite),
                    "English report bodies match platform and preserve invite");
                check(LocalUiText.Get("save.cosmetics", "") == "All cosmetics" && SaveMenuText.Level("medium") == "Medium"
                    && SaveMenuText.Estimate("2.6", "31") == "one meta deck ~2.6 h · half collection ~31 h", "English fallback");
                check(NativeSaveDeleteText.Body("My Save", created, true, false, "Gold 1", 1234, false, 1) ==
                    "Delete \"My Save\"?\nCreated 2 Jan 2026 · Real save\nRank Gold 1 · 1,234 gold · 1 deck\nIt leaves the save list and cannot be restored from the game.",
                    "English delete wording and singular deck");
            }
        }
        finally { LocalUiText.LocaleProvider = null; }
    }

    private static void CheckReportText(Action<bool, string> check, Dictionary<string, string> english)
    {
        foreach (var (key, fallback, args) in new[] {
            ("report.body.windows", NativeReportText.BodyWindowsFormat, new[] { NativeHelpText.DiscordInvite }),
            ("report.body.macos", NativeReportText.BodyMacFormat, new[] { NativeHelpText.DiscordInvite }),
            ("report.body.fallback", NativeReportText.BodyFallbackFormat, new[] { NativeHelpText.DiscordInvite })
        })
        {
            string formatted = string.Format(english[key], args);
            string[] lines = formatted.Split('\n');
            check(english[key] == fallback, key + " matches native fallback");
            check(formatted.Length <= 720 && lines.Length <= 14 && lines.All(line => line.Length <= 120),
                key + " fits the 1280x720 popup budget");
            check(formatted.Contains(NativeHelpText.DiscordInvite) && formatted.Contains("#bug-reports"),
                key + " includes invite and #bug-reports");
        }
        check(english["menu.report-issue"] == "Report Bug" && english["report.title"] == "REPORT A BUG"
            && english["report.busy.title"] == "EXPORTING LOGS" && NativeReportText.BusyHeader == "EXPORTING LOGS"
            && english["report.busy.body"] == NativeReportText.BusyBody
            && english["report.ready.title"] == "REPORT READY" && NativeReportText.ReadyHeader == "REPORT READY"
            && english["report.export"] == "EXPORT LOGS", "English report labels match");
        string[] busyLines = NativeReportText.BusyBody.Split('\n');
        check(NativeReportText.BusyBody.Length <= 720 && busyLines.Length <= 14 && busyLines.All(line => line.Length <= 120),
            "report.busy.body fits the 1280x720 popup budget");
        check(NativeReportText.BugReportsAppUrl.StartsWith("discord://discord.com/channels/", StringComparison.Ordinal)
            && NativeReportText.BugReportsWebUrl.StartsWith("https://discord.com/channels/", StringComparison.Ordinal)
            && NativeReportText.DiscordEnabled, "report Discord URLs point to #bug-reports channel");
        check(NativeReportText.IsPopupId(NativeReportText.PopupId) && NativeReportText.IsPopupId(NativeReportText.BusyPopupId)
            && NativeReportText.IsPopupId(NativeReportText.ResultPopupId)
            && !NativeReportText.IsPopupId(NativeHelpText.PopupId), "report popup ids");
        check(NativeReportText.DialogButtonId(NativeReportText.PopupId, "confirm") == NativeReportText.ExportId
            && NativeReportText.DialogButtonId(NativeReportText.PopupId, "cancel") == NativeReportText.CloseId
            && NativeReportText.DialogButtonId(NativeReportText.PopupId, "okay") == null
            && NativeReportText.DialogButtonId(NativeReportText.BusyPopupId, "confirm") == null
            && NativeReportText.DialogButtonId(NativeReportText.BusyPopupId, "cancel") == null
            && NativeReportText.DialogButtonId(NativeReportText.BusyPopupId, "okay") == null
            && NativeReportText.DialogButtonId(NativeReportText.ResultPopupId, "okay") == NativeReportText.ResultOkId
            && NativeReportText.DialogButtonId(NativeReportText.ResultPopupId, "cancel") == NativeReportText.ResultOkId
            && NativeReportText.DialogButtonId(NativeHelpText.PopupId, "confirm") == null, "report dialog button id mapping");
        check(NativeReportText.IsDialogButtonId(NativeReportText.ExportId) && NativeReportText.IsDialogButtonId(NativeReportText.CloseId)
            && NativeReportText.IsDialogButtonId(NativeReportText.ResultOkId) && !NativeReportText.IsDialogButtonId(NativeReportText.MenuId),
            "report dialog button ids");
        check(NativeReportText.IsControl(NativeReportText.MenuId) && NativeReportText.IsControl(NativeReportText.BarButtonId)
            && NativeReportText.IsControl(NativeReportText.HomeButtonId) && NativeReportText.IsControl(NativeReportText.ExportId)
            && NativeReportText.IsControl(NativeReportText.CloseId) && NativeReportText.IsControl(NativeReportText.ResultOkId)
            && !NativeReportText.IsControl("report.include-save") && !NativeReportText.IsControl("report.save"),
            "report control ids updated to 2-step flow");
        check(NativeReportText.BarTooltip.Contains("Discord"), "English bar bug button tooltip mentions Discord");
        CheckBugButtonIcon(check);
        check(!NativeReportText.DryRun(0) && NativeReportText.DryRun(1), "DryRun lane gating");
        NativeReportText.TestRelease(() => check(NativeReportText.DryRun(0), "DryRun active inside TestRelease"));
        check(!NativeReportText.DryRun(0), "DryRun cleared after TestRelease");
        check(NativeReportText.WrapPath(new string('a', 100)).Split('\n').Select(s => s.Length).SequenceEqual(new[] { 48, 48, 4 }),
            "WrapPath wraps at 48 chars");
        const string sampleWinPath = @"D:\Games\Installed\SoloStone\AppData\reports\bug-reports\SoloStone-report-SR-20261227-201806-nomatch-56fb.zip";
        string wrappedSample = NativeReportText.WrapPath(sampleWinPath);
        string[] sampleLines = wrappedSample.Split('\n');
        check(sampleLines.All(line => line.Length <= 48)
            && string.Concat(sampleLines) == sampleWinPath
            && sampleLines.Take(sampleLines.Length - 1).All(line => line.EndsWith("\\") || line.EndsWith("/") || line.EndsWith("-"))
            && !wrappedSample.Contains("report\ns"),
            "WrapPath breaks cleanly after path separators or dashes");
        string deepUnixPath = string.Concat(Enumerable.Repeat("/" + new string('d', 25), 11)) + "/report.zip";
        string deepReady = NativeReportText.ExportedReady(deepUnixPath, false, true, true);
        string[] deepLines = deepReady.Split('\n');
        check(deepLines.Length <= 14 && deepLines.All(line => line.Length <= 120) && string.Concat(NativeReportText.WrapPath(deepUnixPath).Split('\n')) == deepUnixPath,
            "WrapPath falls back to fixed width on deeply nested paths to stay within 14 lines");
        check(NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("Explorer")
            && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("Tried to open")
            && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("already copied to clipboard")
            && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("file picker")
            && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("Saved at:")
            && NativeReportText.ExportedReady("C:\\r.zip", false, false, true).Contains("C:\\r.zip")
            && NativeReportText.ExportedReady("/tmp/r.zip", true, false, true).Contains("Finder")
            && NativeReportText.ExportedReady("/home/deck/r.zip", false, true, false).Contains("your file manager")
            && NativeReportText.ExportedReady("/home/deck/r.zip", false, true, false).Contains("could not copy")
            && NativeReportText.ExportedReady("/home/deck/r.zip", false, true, false).Contains("#bug-reports"),
            "ExportedReady matches platform and clipboard copy state");
        foreach (bool isMacOs in new[] { false, true })
        foreach (bool isWine in new[] { false, true })
        foreach (bool copied in new[] { true, false })
        {
            if (isMacOs && isWine) continue;
            string readyLong = NativeReportText.ExportedReady(new string('a', 160), isMacOs, isWine, copied);
            string[] readyLines = readyLong.Split('\n');
            check(readyLong.Length <= 720 && readyLines.Length <= 14 && readyLines.All(line => line.Length <= 120),
                $"ExportedReady fits the 1280x720 popup budget ({isMacOs},{isWine},{copied})");
        }
        check(NativeReportText.ExportedFallback("C:\\r.zip", true).Contains("copied")
            && NativeReportText.ExportedFallback("C:\\r.zip", false).Contains("could not copy"),
            "ExportedFallback distinguishes clipboard copy success vs failure");
        check(NativeReportText.EscapeArg("a\\b\"c") == "a\\\\b\\\"c", "EscapeArg escapes backslash and quote");
        check(NativeReportText.UnixDirectory("/home/deck/bug reports/a.zip") == "/home/deck/bug reports"
            && NativeReportText.UnixDirectory("/a.zip") == "/"
            && NativeReportText.UnixDirectory("relative/a.zip") == null
            && NativeReportText.UnixDirectory("") == null, "UnixDirectory handles nested, root, and invalid paths");
        check(NativeReportText.FileUri("/home/deck/my #1? 50%/r.zip") == "file:///home/deck/my%20%231%3F%2050%25/r.zip"
            && NativeReportText.FileUri("C:\\a.zip") == null
            && NativeReportText.FileUri(null) == null, "FileUri percent-encodes segments and rejects non-Unix paths");
        check(NativeReportText.WinePathToUnix(@"Z:\home\deck\r.zip", "/real/path.zip") == "/real/path.zip"
            && NativeReportText.WinePathToUnix(@"Z:\home\deck\r.zip", null) == "/home/deck/r.zip"
            && NativeReportText.WinePathToUnix(@"\??\Z:\home\deck\r.zip", "") == "/home/deck/r.zip"
            && NativeReportText.WinePathToUnix(@"D:\SoloStone\r.zip", @"D:\SoloStone\r.zip") == null,
            "WinePathToUnix converts valid Wine Unix/Z: paths and rejects unusable Windows paths");
        string id = NativeReportText.ReportId(new DateTime(2026, 12, 26, 19, 0, 0, DateTimeKind.Utc), "abc-123");
        check(Regex.IsMatch(id, @"^SR-20261226-190000-abc123-[a-f0-9]{4}$"), "ReportId format: " + id);
    }

    private static void CheckHelpControls(Action<bool, string> check)
    {
        check(NativeHelpText.IsDialogButtonId("help.credits") && NativeHelpText.IsDialogButtonId("help.close")
            && NativeHelpText.DialogButtonId(NativeHelpText.PopupId, "confirm") == NativeHelpText.CreditsId
            && NativeHelpText.DialogButtonId(NativeHelpText.PopupId, "cancel") == NativeHelpText.CloseId
            && !NativeHelpText.IsDialogButtonId("home.help") && !NativeHelpText.IsDialogButtonId("help.close#2"),
            "only Help's exact dialog button ids receive the context exemption");

        var snapshot = new UiSnapshot();
        snapshot.Elements.Add(new UiElement { Id = "help.credits", Type = "Button", Label = NativeHelpText.CreditsLabel, Context = NativeHelpText.Body });
        snapshot.Elements.Add(new UiElement { Id = "help.close", Type = "Button", Label = NativeHelpText.CloseLabel, Context = NativeHelpText.Body });
        snapshot.Elements.Add(new UiElement { Id = "dialog.confirm", Type = "Button", Label = "OK", Context = NativeHelpText.Body });
        UiRules.Finish(snapshot);
        check(snapshot.Find("help.credits").Denied == null && snapshot.Find("help.close").Denied == null,
            "TestControl allows both Help buttons with the anti-scam body as context");
        check(snapshot.Find("dialog.confirm").Denied == "denylist:money", "other dialogs still check their context");

        snapshot.Find("help.credits").Label = "Payment";
        snapshot.Find("help.close").Type = "CheckoutButton";
        UiRules.Finish(snapshot);
        check(snapshot.Find("help.credits").Denied == "denylist:payment" && snapshot.Find("help.close").Denied == "denylist:checkout",
            "Help buttons still check their label and type");
    }

    private static void CheckBugButtonIcon(Action<bool, string> check)
    {
        bool threwNull = false, threwSize = false;
        try { BugButtonIcon.Compose(null); } catch (ArgumentException) { threwNull = true; }
        try { BugButtonIcon.Compose(new byte[16]); } catch (ArgumentException) { threwSize = true; }
        check(threwNull && threwSize, "BugButtonIcon rejects null and wrong-size buffers");

        var buffer = new byte[BugButtonIcon.PixelsWide * BugButtonIcon.PixelsHigh * 4];
        for (int i = 0; i < buffer.Length; i += 4)
        {
            buffer[i] = 100;
            buffer[i + 1] = 120;
            buffer[i + 2] = 140;
            buffer[i + 3] = (byte)(i % 256);
        }
        var before = (byte[])buffer.Clone();
        BugButtonIcon.Compose(buffer);

        int greenPixels = 0, darkPixels = 0, outerChanged = 0, alphaChanged = 0, asymPixels = 0;
        for (int y = 0; y < BugButtonIcon.PixelsHigh; y++)
        {
            float py = (y + 0.5f) / BugButtonIcon.Scale;
            for (int x = 0; x < BugButtonIcon.PixelsWide; x++)
            {
                int at = (y * BugButtonIcon.PixelsWide + x) * 4;
                if (buffer[at + 3] != before[at + 3]) alphaChanged++;
                float px = (x + 0.5f) / BugButtonIcon.Scale;
                float dx = px - BugButtonIcon.GearX, dy = py - BugButtonIcon.GearY;
                float far = MathF.Sqrt(dx * dx + dy * dy);
                if (far > BugButtonIcon.GearRadius + 1f
                    && (buffer[at] != before[at] || buffer[at + 1] != before[at + 1] || buffer[at + 2] != before[at + 2]))
                    outerChanged++;
                if (far < 15f)
                {
                    if (buffer[at + 1] > 150 && buffer[at + 1] > buffer[at] + 25 && buffer[at + 1] > buffer[at + 2] + 40) greenPixels++;
                    else if (buffer[at] < 45 && buffer[at + 1] < 45 && buffer[at + 2] < 45) darkPixels++;
                }
                int mirrorX = (int)MathF.Round(2f * BugButtonIcon.GearX * BugButtonIcon.Scale - 1f - x);
                if (mirrorX >= 0 && mirrorX < BugButtonIcon.PixelsWide && far < 15f)
                {
                    int mAt = (y * BugButtonIcon.PixelsWide + mirrorX) * 4;
                    if (Math.Abs(buffer[at] - buffer[mAt]) > 1 || Math.Abs(buffer[at + 1] - buffer[mAt + 1]) > 1)
                        asymPixels++;
                }
            }
        }
        check(alphaChanged == 0 && outerChanged == 0 && greenPixels > 400 && darkPixels > 200 && asymPixels == 0,
            $"BugButtonIcon draws symmetric emerald beetle inside hole without touching outer frame or alpha (green={greenPixels}, dark={darkPixels}, outer={outerChanged}, alpha={alphaChanged}, asym={asymPixels})");
    }

    // The match trackers' lines: the English wording, then the same lines from the Chinese table.
    private static void CheckTrackerText(Action<bool, string> check)
    {
        check(TrackerText.Deck == "Deck" && TrackerText.Opponent == "Opponent" && TrackerText.UnknownCard == "Unknown card"
            && TrackerText.NoCardsSeen == "No cards seen yet" && TrackerText.Created == "Created", "English tracker labels");
        string[] englishColumns = TrackerText.StatsColumns;
        check(englishColumns.SequenceEqual(new[] { "Mulligan", "Drawn", "Played" }), "English tracker stats columns");
        check(ReferenceEquals(englishColumns, TrackerText.StatsColumns), "English tracker stats columns are cached");
        check(TrackerText.Counts(1, 25) == "1 card in hand  ·  25 in deck" && TrackerText.Counts(4, 0) == "4 cards in hand  ·  0 in deck",
            "English tracker counts");
        check(TrackerText.LeftUnseen(1) == "1 card left unseen" && TrackerText.LeftUnseen(2) == "2 cards left unseen", "English unseen cards");
        check(TrackerText.WinRates(0, "S") == "Win rates start with your next game"
            && TrackerText.WinRates(1, "S") == "Win rates over 1 game (S hides them)"
            && TrackerText.WinRates(12, "S") == "Win rates over 12 games (S hides them)", "English win rate note");
        check(TrackerText.NoGames == "No games yet"
            && TrackerText.Against("Mage", 3, 1) == "vs Mage 3–1" && TrackerText.Against("", 3, 1) == null, "English deck record");
        check(TrackerText.Kept(0, 0) == "Kept: never offered" && TrackerText.Kept(3, 5) == "Kept 3 of 5"
            && TrackerText.MulliganWinRate("63%") == "Mulligan win rate 63%", "English mulligan guide");

        LocalUiText.LocaleProvider = () => "zhCN";
        try
        {
            check(TrackerText.Deck == "套牌" && TrackerText.Opponent == "对手" && TrackerText.UnknownCard == "未知卡牌"
                && TrackerText.NoCardsSeen == "尚未看到卡牌" && TrackerText.Created == "衍生牌", "Chinese tracker labels");
            string[] chineseColumns = TrackerText.StatsColumns;
            check(chineseColumns.SequenceEqual(new[] { "起手", "抽到", "打出" }), "Chinese tracker stats columns");
            check(ReferenceEquals(chineseColumns, TrackerText.StatsColumns) && !ReferenceEquals(chineseColumns, englishColumns),
                "Chinese tracker stats columns refresh on locale switch and are cached");
            check(TrackerText.Counts(1, 25) == "手牌 1 张  ·  牌库 25 张", "Chinese tracker counts");
            check(TrackerText.WinRates(12, "S").Contains("12") && TrackerText.WinRates(12, "S").Contains("S"), "Chinese win rate note keeps its values");
            check(TrackerText.Against("法师", 3, 1) == "对阵法师 3–1" && TrackerText.Kept(3, 5) == "5 次中保留 3 次", "Chinese record and mulligan guide");
        }
        finally { LocalUiText.LocaleProvider = null; }
        check(TrackerText.StatsColumns.SequenceEqual(new[] { "Mulligan", "Drawn", "Played" }), "Tracker stats columns revert after locale switch");
        foreach (string cjk in new[] { "zhCN", "zhTW", "jaJP", "koKR", "thTH" })
            check(TrackerText.NeedsClientFont(cjk), "CJK/Thai locale requests client font: " + cjk);
        foreach (string latin in new[] { null, "", "enUS", "ruRU", "deDE", "frFR" })
            check(!TrackerText.NeedsClientFont(latin), "Latin/Cyrillic locale keeps default IMGUI font: " + (latin ?? "null"));
        CheckOverlayFontState(check);
    }

    private static void CheckOverlayFontState(Action<bool, string> check)
    {
        var state = new OverlayFontState();
        int fetches = 0, sets = 0;
        object skinFont = new object();
        object fontA = new object(), fontB = new object();
        bool liveA = true, liveB = true;

        // Latin/Cyrillic/null locales never fetch or swap GUISkin.font.
        foreach (string latin in new[] { null, "enUS", "ruRU" })
        {
            bool ran = false;
            check(state.Version(latin, () => { fetches++; return fontA; }, _ => true, _ => true, true) == 0,
                "OverlayFontState skips fetch for " + (latin ?? "null"));
            state.WithFont(latin, () => { fetches++; return fontA; }, _ => true, _ => true,
                () => skinFont, f => { sets++; skinFont = f; }, () => ran = true);
            check(ran && fetches == 0 && sets == 0, "OverlayFontState leaves skin font untouched for " + (latin ?? "null"));
        }

        // Borrowing applies inside scope and restores outside, including nested calls and thrown actions.
        object original = skinFont;
        object seenInside = null, seenNested = null;
        int nestedSets = 0;
        state.WithFont("zhCN", () => { fetches++; return fontA; }, f => ReferenceEquals(f, fontA) ? liveA : liveB, _ => true,
            () => skinFont, f => { sets++; skinFont = f; }, () =>
            {
                seenInside = skinFont;
                int before = sets;
                state.WithFont("zhCN", () => { fetches++; return fontB; }, _ => true, _ => true,
                    () => skinFont, f => { sets++; skinFont = f; }, () => seenNested = skinFont);
                nestedSets = sets - before;
            });
        check(fetches == 1 && sets == 2 && nestedSets == 0 && ReferenceEquals(seenInside, fontA)
            && ReferenceEquals(seenNested, fontA) && ReferenceEquals(skinFont, original),
            "OverlayFontState borrows once, skips nested swap, and restores skin font");

        bool threw = false;
        try
        {
            state.WithFont("zhCN", () => fontA, f => ReferenceEquals(f, fontA) ? liveA : liveB, _ => true,
                () => skinFont, f => { sets++; skinFont = f; }, () => throw new InvalidOperationException("boom"));
        }
        catch (InvalidOperationException) { threw = true; }
        check(threw && ReferenceEquals(skinFont, original) && !state.InScope,
            "OverlayFontState restores skin font and depth after exception");

        // Setter mutation followed by throw (as GUISkin.set_font can throw in Apply/SetDefaultFont after writing m_Font).
        bool throwOnApply = true, actionRan = false;
        object seenAfterSetterThrow = null;
        int setterCalls = 0;
        state.WithFont("zhCN", () => fontA, f => ReferenceEquals(f, fontA) ? liveA : liveB, _ => true,
            () => skinFont,
            f =>
            {
                setterCalls++;
                skinFont = f;
                if (throwOnApply) { throwOnApply = false; throw new InvalidOperationException("apply failed"); }
            },
            () => { actionRan = true; seenAfterSetterThrow = skinFont; });
        check(actionRan && setterCalls == 2 && ReferenceEquals(seenAfterSetterThrow, original)
            && ReferenceEquals(skinFont, original) && !state.InScope,
            "OverlayFontState restores skin font immediately if setter mutates then throws");

        // Destroyed-font recovery: drop dead font, handle null/throwing/non-dynamic fallbacks, then advance version.
        liveA = false;
        check(state.Version("zhCN", () => null, f => ReferenceEquals(f, fontA) ? liveA : liveB, _ => true, true) == 0,
            "OverlayFontState returns 0 when re-fetch after destruction yields null");
        check(state.Version("zhCN", () => throw new InvalidOperationException("no font"), _ => true, _ => true, true) == 0,
            "OverlayFontState fails closed when font fetch throws");
        check(state.Version("zhCN", () => fontB, _ => true, _ => false, true) == 0,
            "OverlayFontState rejects non-dynamic font");
        int v2 = state.Version("zhCN", () => fontB, f => ReferenceEquals(f, fontB) ? liveB : liveA, _ => true, true);
        object seenV2 = null;
        state.WithFont("zhCN", () => fontA, f => ReferenceEquals(f, fontB) ? liveB : liveA, _ => true,
            () => skinFont, f => skinFont = f, () => seenV2 = skinFont);
        check(v2 == 2 && ReferenceEquals(seenV2, fontB) && ReferenceEquals(skinFont, original),
            "OverlayFontState advances version and swaps to new live dynamic font after recovery");
    }

    private static void CheckCreditsControls(Action<bool, string> check, Dictionary<string, string> english, Dictionary<string, string> chinese)
    {
        check(english.GetValueOrDefault("help.button") == "About" && NativeHelpText.ButtonLabel == "About"
            && chinese.GetValueOrDefault("help.button") == "关于",
            "HUB About button label is localized in enUS and zhCN");
        check(english.GetValueOrDefault("credits.button") == "Credits" && chinese.GetValueOrDefault("credits.button") == "致谢",
            "Credits button label is localized in enUS and zhCN");
        check(english.GetValueOrDefault("credits.intro.title") == NativeCreditsText.Pages[0].Role
            && english.GetValueOrDefault("credits.intro.body") == NativeCreditsText.Pages[0].Body,
            "English Credits intro resource matches native fallback");
        string chineseIntro = chinese.GetValueOrDefault("credits.intro.body") ?? "";
        check(chinese.GetValueOrDefault("credits.intro.title") == "致谢"
            && chineseIntro.Contains("暴雪娱乐", StringComparison.Ordinal)
            && chineseIntro.Contains("与暴雪娱乐无关", StringComparison.Ordinal)
            && chineseIntro.Contains("离线", StringComparison.Ordinal),
            "Chinese Credits intro localizes Blizzard ownership, non-affiliation, and offline framing");
        string[] expectedRoles = { "CREDITS", "STONESMITHS", "LOREKEEPERS", "BUGBANES", "HEARTHKEEPERS", "DREAMWEAVERS", "MODMANCERS" };
        check(NativeCreditsText.PageCount == expectedRoles.Length, "Credits has seven pages (core credits plus six contributor roles)");
        string intro = NativeCreditsText.PageBody(0);
        foreach (string required in new[] { "Blizzard Entertainment", "belong to Blizzard", "not affiliated", "offline", "community mods" })
            check(intro.Contains(required, StringComparison.Ordinal), "Credits intro page covers: " + required);
        for (int i = 0; i < NativeCreditsText.PageCount; i++)
        {
            var entry = NativeCreditsText.Pages[i];
            check(english.GetValueOrDefault(entry.TitleKey) == entry.Role
                && english.GetValueOrDefault(entry.BodyKey) == entry.Body,
                "English Credits resource matches native fallback on page " + i);
            string header = NativeCreditsText.PageHeader(i);
            string body = NativeCreditsText.PageBody(i);
            string[] lines = body.Split('\n');
            check(header == expectedRoles[i] + " (" + (i + 1) + "/" + expectedRoles.Length + ")", "Credits header matches role and index: " + header);
            check(body.Length <= 900 && lines.Length <= 14 && lines.All(line => line.Length <= 115),
                "Credits page fits popup budget: " + expectedRoles[i]);
            check(!body.Contains("—", StringComparison.Ordinal) && !body.Contains("<@", StringComparison.Ordinal) && !body.Contains("<i>", StringComparison.Ordinal)
                && !body.Any(char.IsSurrogate), "Credits page uses safe plain text without em-dashes, mentions, italics, or surrogate emojis: " + expectedRoles[i]);

            string zhTitle = chinese.GetValueOrDefault(entry.TitleKey) ?? "";
            string zhBody = chinese.GetValueOrDefault(entry.BodyKey) ?? "";
            string[] zhLines = zhBody.Split('\n');
            check(!string.IsNullOrWhiteSpace(zhTitle) && NativeCreditsText.PageHeader(i, zhTitle) == zhTitle + " (" + (i + 1) + "/" + expectedRoles.Length + ")",
                "Chinese Credits title formats cleanly on page " + i);
            check(!string.IsNullOrWhiteSpace(zhBody) && zhBody.Length <= 900 && zhLines.Length <= 14 && zhLines.All(line => line.Length <= 115),
                "Chinese Credits page fits popup budget on page " + i);
            check(!zhBody.Contains("—", StringComparison.Ordinal) && !zhBody.Contains("<@", StringComparison.Ordinal) && !zhBody.Contains("<i>", StringComparison.Ordinal)
                && !zhBody.Any(char.IsSurrogate), "Chinese Credits page uses safe plain text on page " + i);

            bool hasNext = NativeCreditsText.HasNext(i);
            check(hasNext == (i < NativeCreditsText.PageCount - 1), "Credits HasNext matches page position on page " + i);
            string id = NativeCreditsText.PopupId(i);
            check(NativeCreditsText.IsPopupId(id)
                && NativeCreditsText.DialogButtonId(id, "confirm") == (hasNext ? NativeCreditsText.NextId : null)
                && NativeCreditsText.DialogButtonId(id, "cancel") == NativeCreditsText.CloseId
                && NativeCreditsText.DialogButtonId(id, "okay") == null,
                "Credits popup button ids map cleanly: " + id);

            // Each page is checked in its own snapshot for both enUS and zhCN; only pages 0..N-2 have NEXT.
            foreach (string context in new[] { body, zhBody })
            {
                var pageSnap = new UiSnapshot();
                if (hasNext)
                    pageSnap.Elements.Add(new UiElement { Id = NativeCreditsText.NextId, Type = "Button", Label = NativeCreditsText.NextLabel, Context = context });
                pageSnap.Elements.Add(new UiElement { Id = NativeCreditsText.CloseId, Type = "Button", Label = NativeCreditsText.CloseLabel, Context = context });
                UiRules.Finish(pageSnap);
                check(pageSnap.Elements.All(e => e.Denied == null), "TestControl allows Credits dialog buttons without exemption on page " + i);
            }
        }
        check(NativeCreditsText.PageHeader(0, "致谢") == "致谢 (1/7)", "Credits header supports localized role title");
        var hubSnap = new UiSnapshot();
        hubSnap.Elements.Add(new UiElement { Id = NativeReportText.HomeButtonId, Type = "UIBButton", Label = NativeReportText.MenuLabel });
        UiRules.Finish(hubSnap);
        check(hubSnap.Elements.All(e => e.Denied == null), "TestControl allows Phone Report Bug HUB button");

        var barUnverified = new UiSnapshot();
        barUnverified.Elements.Add(new UiElement { Id = NativeReportText.BarButtonId, Type = "BnetBarMenuButton", Label = NativeReportText.MenuLabel });
        UiRules.Finish(barUnverified);
        check(barUnverified.Find(NativeReportText.BarButtonId).Denied == "denylist:bnet",
            "TestControl denies unverified bar.report-bug handle");

        var prevAllowed = UiRules.GameMenuControlAllowed;
        try
        {
            object gearHandle = new object(), bugHandle = new object();
            UiRules.GameMenuControlAllowed = element =>
                (element.Id == UiRules.GameMenuId && ReferenceEquals(element.Handle, gearHandle))
                || (element.Id == NativeReportText.BarButtonId && ReferenceEquals(element.Handle, bugHandle));
            var barSnap = new UiSnapshot();
            barSnap.Elements.Add(new UiElement { Id = NativeReportText.BarButtonId, Type = "BnetBarMenuButton", Label = NativeReportText.MenuLabel, Handle = bugHandle });
            barSnap.Elements.Add(new UiElement { Id = NativeReportText.BarButtonId, Type = "BnetBarMenuButton", Label = "Payment", Handle = bugHandle });
            barSnap.Elements.Add(new UiElement { Id = NativeReportText.BarButtonId, Type = "BnetBarMenuButton", Label = NativeReportText.MenuLabel, Handle = gearHandle });
            UiRules.Finish(barSnap);
            check(barSnap.Elements[0].Denied == null
                && barSnap.Elements[1].Denied == "denylist:payment"
                && barSnap.Elements[2].Denied == "denylist:bnet",
                "TestControl requires exact handle-to-id match and still checks label for bar.report-bug");
        }
        finally { UiRules.GameMenuControlAllowed = prevAllowed; }

        foreach (string badId in new[] { "LOCAL_SOLOSTONE_CREDITS_", "LOCAL_SOLOSTONE_CREDITS_7", "LOCAL_SOLOSTONE_CREDITS_-1",
            "LOCAL_SOLOSTONE_CREDITS_00", "LOCAL_SOLOSTONE_CREDITS_foo", NativeHelpText.PopupId, null })
            check(!NativeCreditsText.IsPopupId(badId) && NativeCreditsText.DialogButtonId(badId, "confirm") == null
                && NativeCreditsText.DialogButtonId(badId, "cancel") == null,
                "invalid or non-credits popup id rejected: " + (badId ?? "<null>"));

        var checkDenied = new UiSnapshot();
        checkDenied.Elements.Add(new UiElement { Id = NativeCreditsText.NextId, Type = "Button", Label = "Payment", Context = NativeCreditsText.PageBody(0) });
        checkDenied.Elements.Add(new UiElement { Id = NativeCreditsText.CloseId, Type = "CheckoutButton", Label = NativeCreditsText.CloseLabel, Context = NativeCreditsText.PageBody(0) });
        UiRules.Finish(checkDenied);
        check(checkDenied.Find(NativeCreditsText.NextId).Denied == "denylist:payment"
            && checkDenied.Find(NativeCreditsText.CloseId).Denied == "denylist:checkout",
            "Credits buttons still check their label and type");

        var checkContextDenied = new UiSnapshot();
        checkContextDenied.Elements.Add(new UiElement { Id = NativeCreditsText.NextId, Type = "Button", Label = NativeCreditsText.NextLabel, Context = "Send payment now" });
        checkContextDenied.Elements.Add(new UiElement { Id = NativeCreditsText.CloseId, Type = "Button", Label = NativeCreditsText.CloseLabel, Context = "Send payment now" });
        UiRules.Finish(checkContextDenied);
        check(checkContextDenied.Find(NativeCreditsText.NextId).Denied == "denylist:payment"
            && checkContextDenied.Find(NativeCreditsText.CloseId).Denied == "denylist:payment",
            "Credits buttons do not bypass denylist context checks");

        CheckCreditsPagination(check);
    }

    private static void CheckAllLocales(Action<bool, string> check, Func<string, Dictionary<string, string>> readLocale)
    {
        var previous = LocalUiText.LocaleProvider;
        try
        {
            string wrappedLongPath = NativeReportText.WrapPath(new string('a', 160));
            foreach (string id in GameLanguage.Locales)
            {
                var table = readLocale(id);
                string help = string.Format(table["help.body"], NativeHelpText.DiscordInvite);
                string[] helpLines = help.Split('\n');
                check(help.Length <= 720 && helpLines.Length <= 14 && helpLines.All(line => line.Length <= 120)
                    && help.Contains("github.com/KeyStarr/SoloStone", StringComparison.Ordinal)
                    && help.Contains(NativeHelpText.DiscordInvite, StringComparison.Ordinal),
                    id + " help.body fits popup budget and preserves repo URL + invite");

                foreach (string key in new[] { "report.body.windows", "report.body.macos", "report.body.fallback" })
                {
                    string body = string.Format(table[key], NativeHelpText.DiscordInvite);
                    string[] lines = body.Split('\n');
                    check(body.Length <= 720 && lines.Length <= 14 && lines.All(line => line.Length <= 120)
                        && body.Contains(NativeHelpText.DiscordInvite, StringComparison.Ordinal)
                        && body.Contains("#bug-reports", StringComparison.Ordinal),
                        id + " " + key + " fits popup budget and preserves invite + #bug-reports");
                }

                string busy = table["report.busy.body"];
                string[] busyLines = busy.Split('\n');
                check(busy.Length <= 720 && busyLines.Length <= 14 && busyLines.All(line => line.Length <= 120)
                    && busy.Contains("Discord", StringComparison.Ordinal),
                    id + " report.busy.body fits popup budget and mentions Discord");

                foreach (string key in new[] { "report.exported.fallback", "report.exported.manual" })
                {
                    string exported = string.Format(table[key], wrappedLongPath);
                    string[] lines = exported.Split('\n');
                    check(exported.Length <= 720 && lines.Length <= 14 && lines.All(line => line.Length <= 120)
                        && exported.Contains("Discord", StringComparison.Ordinal),
                        id + " " + key + " fits popup budget");
                }

                if (id != "enUS")
                {
                    string dateFormat = table["save.delete.date"];
                    check(!dateFormat.Contains("MMM", StringComparison.Ordinal) && !dateFormat.Contains("ddd", StringComparison.Ordinal),
                        id + " save.delete.date avoids English month/weekday names");
                }

                string[] countdownLines = table["options.countdown"].Split('\n');
                string[] inferenceLines = table["options.deck-inference"].Split('\n');
                check(countdownLines.Length == 2 && countdownLines.All(line => !string.IsNullOrWhiteSpace(line))
                    && inferenceLines.Length == 2 && inferenceLines.All(line => !string.IsNullOrWhiteSpace(line)),
                    id + " two-line option labels have exactly two non-empty lines");

                for (int i = 0; i < NativeCreditsText.PageCount; i++)
                {
                    var entry = NativeCreditsText.Pages[i];
                    string title = table[entry.TitleKey];
                    string body = table[entry.BodyKey];
                    string[] lines = body.Split('\n');
                    string header = NativeCreditsText.PageHeader(i, title);
                    check(!string.IsNullOrWhiteSpace(title)
                        && header == title + " (" + (i + 1) + "/" + NativeCreditsText.PageCount + ")",
                        id + " Credits title formats cleanly on page " + i);
                    check(body.Length <= 900 && lines.Length <= 14 && lines.All(line => line.Length <= 115)
                        && !body.Contains("—", StringComparison.Ordinal) && !body.Contains("<@", StringComparison.Ordinal)
                        && !body.Contains("<i>", StringComparison.Ordinal) && !body.Any(char.IsSurrogate),
                        id + " Credits page " + i + " fits budget and uses safe plain text");

                    string styled = NativeCreditsText.FormatForDisplay(i, body);
                    check(i == 0 ? styled == body : styled.Contains("<b>", StringComparison.Ordinal) && styled.Contains("<color=", StringComparison.Ordinal)
                        && styled.Contains("• ", StringComparison.Ordinal)
                        && Regex.Matches(styled, @"<color=[^>]+>").Count == Regex.Matches(styled, @"</color>").Count
                        && Regex.Matches(styled, @"<b>").Count == Regex.Matches(styled, @"</b>").Count,
                        id + " Credits display formatting balances rich-text tags on page " + i);
                    var pageSnap = new UiSnapshot();
                    if (NativeCreditsText.HasNext(i))
                        pageSnap.Elements.Add(new UiElement { Id = NativeCreditsText.NextId, Type = "Button", Label = NativeCreditsText.NextLabel, Context = header + " " + styled });
                    pageSnap.Elements.Add(new UiElement { Id = NativeCreditsText.CloseId, Type = "Button", Label = NativeCreditsText.CloseLabel, Context = header + " " + styled });
                    UiRules.Finish(pageSnap);
                    check(pageSnap.Elements.All(e => e.Denied == null), id + " TestControl allows Credits dialog buttons on page " + i);
                }

                LocalUiText.LocaleProvider = () => id;
                foreach (bool isMacOs in new[] { false, true })
                foreach (bool isWine in new[] { false, true })
                foreach (bool copied in new[] { true, false })
                {
                    if (isMacOs && isWine) continue;
                    string ready = NativeReportText.ExportedReady(new string('a', 160), isMacOs, isWine, copied);
                    string[] lines = ready.Split('\n');
                    check(ready.Length <= 720 && lines.Length <= 14 && lines.All(line => line.Length <= 120),
                        $"{id} ExportedReady fits popup budget ({isMacOs},{isWine},{copied})");
                }

                const string saveName = "Save {0}";
                const string created = "2026-01-02T00:00:00Z";
                foreach (bool readable in new[] { true, false })
                {
                    string del = NativeSaveDeleteText.Body(saveName, created, readable, true, "Bronze 3", 0, true, 4);
                    check(del.Split('\n').Length == 4 && !del.Contains(@"\n") && del.Contains(saveName),
                        id + " save delete confirmation has 4 lines and preserves name (readable=" + readable + ")");
                }

                string[] cols = TrackerText.StatsColumns;
                check(!string.IsNullOrWhiteSpace(TrackerText.Deck) && !string.IsNullOrWhiteSpace(TrackerText.Opponent)
                    && !string.IsNullOrWhiteSpace(TrackerText.UnknownCard) && !string.IsNullOrWhiteSpace(TrackerText.NoCardsSeen)
                    && !string.IsNullOrWhiteSpace(TrackerText.Created) && !string.IsNullOrWhiteSpace(TrackerText.NoGames)
                    && cols.Length == 3 && cols.All(c => !string.IsNullOrWhiteSpace(c))
                    && TrackerText.Counts(1, 25).Contains("1") && TrackerText.Counts(1, 25).Contains("25")
                    && TrackerText.Counts(4, 0).Contains("4") && TrackerText.Counts(4, 0).Contains("0")
                    && TrackerText.LeftUnseen(1).Contains("1") && TrackerText.LeftUnseen(2).Contains("2")
                    && !string.IsNullOrWhiteSpace(TrackerText.WinRates(0, "S"))
                    && TrackerText.WinRates(1, "S").Contains("1") && TrackerText.WinRates(1, "S").Contains("S")
                    && TrackerText.WinRates(12, "S").Contains("12") && TrackerText.WinRates(12, "S").Contains("S")
                    && TrackerText.Against("Mage", 3, 1).Contains("Mage")
                    && TrackerText.Against("Mage", 3, 1).Contains("3") && TrackerText.Against("Mage", 3, 1).Contains("1")
                    && !string.IsNullOrWhiteSpace(TrackerText.Kept(0, 0))
                    && TrackerText.Kept(3, 5).Contains("3") && TrackerText.Kept(3, 5).Contains("5")
                    && TrackerText.MulliganWinRate("63%").Contains("63%"),
                    id + " TrackerText formats cleanly and preserves dynamic values");
            }
        }
        finally { LocalUiText.LocaleProvider = previous; }
    }

    private static void CheckCreditsPagination(Action<bool, string> check)
    {
        var flow = new CreditsPaginationState();
        int token = flow.BeginSession();
        check(!flow.Pending, "new Credits session starts non-pending");

        // TryBeginOpen from About uses the same generation-guarded 50 ms handoff.
        check(flow.TryBeginOpen(100f, out int openToken) && flow.Pending, "TryBeginOpen marks session pending");
        check(flow.CanOpenScheduled(openToken, hubSettled: true, now: 100.05f) && !flow.Pending,
            "TryBeginOpen opens page 0 when HUB is settled");
        check(flow.TryBeginOpen(101f, out int openCancelled) && flow.Pending, "TryBeginOpen queued before cancel");
        flow.Cancel();
        check(!flow.Pending && !flow.CanOpenScheduled(openCancelled, hubSettled: true, now: 101.05f),
            "Cancel invalidates TryBeginOpen callback");
        check(flow.TryBeginOpen(102f, out int openTimeout), "TryBeginOpen queued before timeout");
        flow.Tick(atHome: true, now: 103.2f);
        check(!flow.Pending && !flow.CanOpenScheduled(openTimeout, hubSettled: true, now: 103.25f),
            "timeout invalidates TryBeginOpen callback");
        check(flow.TryBeginOpen(104f, out int openLeftHub), "TryBeginOpen queued before leaving HUB");
        flow.Tick(atHome: false, now: 104.05f);
        check(!flow.Pending && !flow.CanOpenScheduled(openLeftHub, hubSettled: true, now: 104.1f),
            "leaving HUB invalidates TryBeginOpen callback");
        token = flow.BeginSession();
        // Normal step-through 0 -> 6, then final page refuses advance.
        for (int page = 0; page < NativeCreditsText.PageCount - 1; page++)
        {
            check(flow.TryBeginAdvance(token, page, 10f + page, out int nextPage, out int nextToken)
                && nextPage == page + 1 && flow.Pending, "advance starts from page " + page);
            check(!flow.TryBeginAdvance(token, page, 10f + page, out _, out _), "stale generation cannot advance twice");
            check(flow.CanOpenScheduled(nextToken, hubSettled: true, now: 10.05f + page) && !flow.Pending,
                "scheduled callback opens page " + nextPage);
            check(!flow.CanOpenScheduled(nextToken, hubSettled: true, now: 10.06f + page),
                "scheduled callback token cannot fire twice");
            token = nextToken;
        }
        check(!flow.TryBeginAdvance(token, NativeCreditsText.PageCount - 1, 20f, out _, out _) && !flow.Pending,
            "final Credits page refuses further advance");

        // Cancel invalidates a queued callback.
        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 30f, out _, out int cancelledToken) && flow.Pending, "advance queued before cancel");
        flow.Cancel();
        check(!flow.Pending && !flow.CanOpenScheduled(cancelledToken, hubSettled: true, now: 30.05f),
            "Cancel clears pending and invalidates queued callback");

        // Timeout or leaving HUB invalidates a queued callback (via Tick or directly on callback path).
        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 40f, out _, out int timedOutToken), "advance queued before timeout");
        flow.Tick(atHome: true, now: 41.1f);
        check(!flow.Pending && !flow.CanOpenScheduled(timedOutToken, hubSettled: true, now: 41.15f),
            "timeout clears pending and invalidates queued callback");

        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 42f, out _, out int callbackTimeoutToken), "advance queued before callback-first timeout");
        check(!flow.CanOpenScheduled(callbackTimeoutToken, hubSettled: true, now: 43.1f) && !flow.Pending,
            "callback firing after timeout without Tick is rejected and clears pending");
        check(!flow.CanOpenScheduled(callbackTimeoutToken, hubSettled: true, now: 43.2f),
            "callback-timed-out token cannot reopen later");

        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 50f, out _, out int leftHubToken), "advance queued before leaving HUB");
        flow.Tick(atHome: false, now: 50.1f);
        check(!flow.Pending && !flow.CanOpenScheduled(leftHubToken, hubSettled: true, now: 50.15f),
            "leaving HUB clears pending and invalidates queued callback");

        // Unsettled HUB or scene transition rejects opening and consumes token permanently.
        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 60f, out _, out int transitionToken), "advance queued before transition");
        check(!flow.CanOpenScheduled(transitionToken, hubSettled: false, now: 60.05f) && !flow.Pending,
            "unsettled HUB blocks scheduled Credits page");
        check(!flow.CanOpenScheduled(transitionToken, hubSettled: true, now: 60.1f),
            "rejected transition token cannot reopen later");

        // Rejected scheduler call clears pending immediately.
        token = flow.BeginSession();
        check(flow.TryBeginAdvance(token, 0, 70f, out _, out int rejectedToken) && flow.Pending, "advance queued before rejection");
        flow.OnScheduleRejected(rejectedToken);
        check(!flow.Pending && !flow.CanOpenScheduled(rejectedToken, hubSettled: true, now: 70.05f),
            "rejected scheduling clears pending and invalidates token");

        // CanDisplay gates delayed DialogManager async popup loads.
        token = flow.BeginSession();
        check(flow.CanDisplay(token, hubSettled: true), "CanDisplay allows active token on settled HUB");
        check(flow.TryBeginAdvance(token, 0, 80f, out _, out int displayToken)
            && flow.CanOpenScheduled(displayToken, hubSettled: true, now: 80.05f),
            "CanDisplay on settled HUB keeps token valid for advancing");
        check(!flow.CanDisplay(displayToken, hubSettled: false),
            "CanDisplay blocks delayed popup once HUB is no longer settled");
        check(!flow.CanDisplay(displayToken, hubSettled: true) && !flow.TryBeginAdvance(displayToken, 1, 80.1f, out _, out _),
            "blocked CanDisplay cancels the active token");

        int staleDisplayToken = flow.BeginSession();
        int freshDisplayToken = flow.BeginSession();
        check(!flow.CanDisplay(staleDisplayToken, hubSettled: true) && flow.CanDisplay(freshDisplayToken, hubSettled: true),
            "stale CanDisplay token is rejected without invalidating a newer session");
    }
}

// Deck UI checks don't load the shop's native adapter or use its product ids.
internal static class NativeShopPurchase
{
    internal static bool IsLocalPmtId(long id) => throw new NotSupportedException();
}
