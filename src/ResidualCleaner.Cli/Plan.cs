using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ResidualCleaner.Core.Models;
using ResidualCleaner.Core.Services;

namespace ResidualCleaner.Cli;

public sealed class PlanDoc
{
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
    public int Version { get; set; } = 1;
    public bool ContinueOnError { get; set; } = true;
    public string Report { get; set; } = "";
    public List<PlanStep> Steps { get; set; } = new();
}

public sealed class PlanStep
{
    public string Type { get; set; } = "";
    public string App { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Name { get; set; } = "";
    public string Action { get; set; } = "";
    [JsonPropertyName("run")]
    public string RunText { get; set; } = "";    public string Out { get; set; } = "";
    public bool Size { get; set; }
    public bool Silent { get; set; }
    public bool AllowUserData { get; set; }
    public bool Confirm { get; set; }
    public int Timeout { get; set; } = 120;
    public int Seconds { get; set; }
}

public sealed class StepResult
{
    public string Type { get; set; } = "";
    public string Status { get; set; } = "ok";
    public string Detail { get; set; } = "";
    public int Count { get; set; }
    public long Freed { get; set; }
    public List<string> Log { get; set; } = new();
}

public sealed class RunResult
{
    public bool Ok { get; set; }
    public string Host { get; set; } = "";
    public string Plan { get; set; } = "";
    public string Started { get; set; } = "";
    public string Finished { get; set; } = "";
    public long Freed { get; set; }
    public string Report { get; set; } = "";
    public List<StepResult> Steps { get; set; } = new();
}

public static class PlanRunner
{
    public static readonly JsonSerializerOptions JsonRead = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly JsonSerializerOptions JsonWrite = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static bool IsAdmin()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static RunResult Run(string planJson, bool allowWrite, bool echo, Action<string>? sink = null)
    {
        PlanDoc plan;
        try
        {
            plan = JsonSerializer.Deserialize<PlanDoc>(planJson, JsonRead) ?? throw new FormatException("计划内容为空");
        }
        catch (Exception ex)
        {
            var bad = new RunResult { Ok = false, Host = Environment.MachineName, Started = Now(), Finished = Now() };
            bad.Steps.Add(new StepResult { Type = "plan", Status = "fail", Detail = "计划文件解析失败：" + ex.Message });
            return bad;
        }
        return Run(plan, allowWrite, echo, sink);
    }

    public static RunResult Run(PlanDoc plan, bool allowWrite, bool echo = true, Action<string>? sink = null)
    {
        var result = new RunResult
        {
            Host = Environment.MachineName,
            Plan = plan.Name,
            Started = Now(),
            Ok = true,
        };
        void Out(string line)
        {
            sink?.Invoke(line);
            if (echo) Console.WriteLine(line);
        }

        foreach (var step in plan.Steps)
        {
            var r = Execute(step, allowWrite, Out);
            result.Steps.Add(r);
            result.Freed += r.Freed;
            if (r.Status == "fail" && !plan.ContinueOnError)
            {
                result.Ok = false;
                result.Steps.Add(new StepResult { Type = "plan", Status = "skip", Detail = "遇到失败，按计划设置中止后续步骤。" });
                break;
            }
            if (r.Status == "fail") result.Ok = false;
        }

        result.Finished = Now();
        if (!string.IsNullOrWhiteSpace(plan.Report))
        {
            try { result.Report = WriteCsv(result, plan.Report); }
            catch (Exception ex) { result.Steps.Add(new StepResult { Type = "report", Status = "fail", Detail = ex.Message }); }
        }
        return result;
    }

    private static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    private static StepResult Execute(PlanStep step, bool allowWrite, Action<string> outLine)
    {
        var type = (step.Type ?? "").Trim().ToLowerInvariant();
        var r = new StepResult { Type = type };
        void L(string s) { r.Log.Add(s); outLine("  " + s); }

        try
        {
            switch (type)
            {
                case "info":
                {
                    L($"主机 {Environment.MachineName} · 用户 {Environment.UserName} · 管理员 {IsAdmin()}");
                    L($"系统 {Environment.OSVersion.VersionString} · .NET {Environment.Version} · 版本 {AppPaths.AppVersion}");
                    L($"数据目录 {Safety.DataDir()}");
                    r.Status = "ok";
                    r.Detail = "本机信息";
                    break;
                }

                case "scan":
                {
                    var brand = step.Brand.Trim();
                    var apps = Safety.Apps().Where(a => brand.Length == 0 || Safety.MatchBrand(a, brand)).ToList();
                    if (step.App.Length > 0)
                        apps = apps.Where(a => a.Key.Equals(step.App, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (apps.Count == 0) { r.Status = "skip"; r.Detail = "没有匹配到清单里的软件"; break; }

                    var scanner = new Scanner();
                    long total = 0;
                    var found = 0;
                    foreach (var app in apps)
                    {
                        List<CleanItem> items;
                        try { items = scanner.ScanApp(app, step.Size); }
                        catch (Exception ex) { L($"{app.Name} 扫描失败：{ex.Message}"); continue; }
                        if (items.Count == 0) continue;
                        found++;
                        var size = items.Sum(i => i.Size);
                        total += size;
                        L($"{app.Name}：{items.Count} 项{(size > 0 ? "，" + Safety.Size(size) : "")}");
                    }
                    r.Count = found;
                    r.Status = "ok";
                    r.Detail = found == 0 ? "本机没有检测到清单内的软件残留" : $"命中 {found} 款{(total > 0 ? "，合计 " + Safety.Size(total) : "")}";
                    break;
                }

                case "clean":
                {
                    var key = step.App.Trim();
                    if (key.Length == 0) { r.Status = "skip"; r.Detail = "缺少 app 键名"; break; }
                    var app = Safety.Apps().FirstOrDefault(a => a.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
                    if (app == null) { r.Status = "skip"; r.Detail = $"清单里没有 {key}"; break; }

                    var scanner = new Scanner();
                    var before = scanner.ScanApp(app, true);
                    if (before.Count == 0) { r.Status = "skip"; r.Detail = $"{app.Name} 没有检测到残留"; break; }

                    var sensitive = before.Where(Safety.IsUserData).ToList();
                    var target = before.Where(i => !Safety.IsUserData(i) || step.AllowUserData).ToList();
                    L($"{app.Name} 残留 {before.Count} 项，合计 {Safety.Size(before.Sum(i => i.Size))}；其中用户数据 {sensitive.Count} 项");

                    if (!step.AllowUserData && sensitive.Count > 0)
                        L("用户数据目录默认不动，需要动就在这一步加 \"allowUserData\": true");
                    if (!allowWrite || !step.Confirm)
                    {
                        r.Status = "would";
                        r.Detail = $"预览：将清理 {target.Count} 项 / {Safety.Size(target.Sum(i => i.Size))}（需 --confirm 且允许写入）";
                        break;
                    }

                    var engine = new CleanerEngine(line => L(line));
                    var engineResult = engine.CleanItems(target);
                    r.Freed = engineResult.Freed;
                    r.Count = target.Count;
                    r.Status = engineResult.Fail > 0 ? "fail" : "ok";
                    r.Detail = $"清理 {engineResult.Ok} 成功 / {engineResult.Fail} 失败，释放 {Safety.Size(engineResult.Freed)}，待重启 {engineResult.Pending}";
                    break;
                }

                case "uninstall":
                {
                    var entries = new Scanner().UninstallEntries();
                    var wanted = step.Name.Length > 0 ? step.Name : step.App;
                    var hit = entries.Where(e => e.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                                              || e.Key.Equals(wanted, StringComparison.OrdinalIgnoreCase)
                                              || e.RegPath.Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (hit.Count == 0) { r.Status = "skip"; r.Detail = $"没有找到卸载项 {wanted}"; break; }

                    var entry = hit.OrderByDescending(e => e.Name.Length).First();
                    var vals = RegistryService.ReadValues(entry.RegPath);
                    var quiet = vals.GetValueOrDefault("QuietUninstallString") ?? "";
                    var command = step.Silent && quiet.Length > 0 ? quiet : entry.UninstallString;
                    L($"卸载项 {entry.Name} {entry.Version} → {command}");
                    if (command.Length == 0) { r.Status = "skip"; r.Detail = "该条目没有卸载命令"; break; }
                    if (!allowWrite || !step.Confirm)
                    {
                        r.Status = "would";
                        r.Detail = $"预览：将执行 {entry.Name} 的卸载命令（需 --confirm 且允许写入）";
                        break;
                    }

                    var (file, args) = Safety.SplitCommand(command);
                    var (code, output) = ProcessService.Run(file, args, step.Timeout > 0 ? step.Timeout : 120);
                    r.Status = code == 0 ? "ok" : "fail";
                    r.Detail = $"卸载命令退出码 {code}" + (output.Length > 0 ? "：" + FirstLine(output) : "");
                    break;
                }

                case "kill":
                {
                    var target = step.Name.Length > 0 ? step.Name : step.App;
                    if (target.Length == 0) { r.Status = "skip"; r.Detail = "缺少进程名"; break; }
                    if (!allowWrite || !step.Confirm) { r.Status = "would"; r.Detail = $"预览：结束进程 {target}"; break; }
                    var (ok, detail) = ProcessService.KillProcess(target);
                    r.Status = ok ? "ok" : "fail";
                    r.Detail = detail;
                    break;
                }

                case "service":
                {
                    var target = step.Name.Length > 0 ? step.Name : step.App;
                    var action = step.Action.Length > 0 ? step.Action : "stop";
                    if (target.Length == 0) { r.Status = "skip"; r.Detail = "缺少服务名"; break; }
                    if (!allowWrite || !step.Confirm) { r.Status = "would"; r.Detail = $"预览：{action} 服务 {target}"; break; }
                    var (ok, detail) = action.Equals("delete", StringComparison.OrdinalIgnoreCase)
                        ? ProcessService.DeleteService(target)
                        : ProcessService.StopService(target);
                    r.Status = ok ? "ok" : "fail";
                    r.Detail = detail;
                    break;
                }

                case "task":
                {
                    var target = step.Name.Length > 0 ? step.Name : step.App;
                    if (target.Length == 0) { r.Status = "skip"; r.Detail = "缺少计划任务名"; break; }
                    if (!allowWrite || !step.Confirm) { r.Status = "would"; r.Detail = $"预览：删除计划任务 {target}"; break; }
                    var list = ProcessService.ListTasks();
                    var matches = list.Where(t => target.Contains('*')
                        ? t.Contains(target.Trim('*'), StringComparison.OrdinalIgnoreCase)
                        : t.Contains(target, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (matches.Count == 0) { r.Status = "skip"; r.Detail = "没有匹配的计划任务"; break; }
                    var failed = 0;
                    foreach (var m in matches)
                    {
                        var (ok, detail) = ProcessService.DeleteTask(m);
                        if (!ok) { failed++; L($"{m} 删除失败：{detail}"); } else L($"已删除 {m}");
                    }
                    r.Count = matches.Count;
                    r.Status = failed > 0 ? "fail" : "ok";
                    r.Detail = $"计划任务 {matches.Count} 个，失败 {failed} 个";
                    break;
                }

                case "cmd":
                {
                    var command = step.RunText.Length > 0 ? step.RunText : step.Name;
                    if (command.Trim().Length == 0) { r.Status = "skip"; r.Detail = "缺少命令"; break; }
                    L(command);
                    if (!allowWrite || !step.Confirm) { r.Status = "would"; r.Detail = "预览：将执行上面的命令"; break; }
                    var (file, args) = Safety.SplitCommand(command);
                    var (code, output) = ProcessService.Run(file, args, step.Timeout > 0 ? step.Timeout : 60);
                    foreach (var line in output.Split('\n').Where(l => l.Trim().Length > 0).Take(6)) L(line.Trim());
                    r.Status = code == 0 ? "ok" : "fail";
                    r.Detail = $"退出码 {code}";
                    break;
                }

                case "wait":
                {
                    var seconds = Math.Clamp(step.Seconds, 0, 600);
                    if (seconds > 0 && allowWrite) Thread.Sleep(seconds * 1000);
                    r.Status = "ok";
                    r.Detail = $"等待 {seconds} 秒";
                    break;
                }

                default:
                    r.Status = "skip";
                    r.Detail = $"不认识的步骤类型 {type}";
                    break;
            }
        }
        catch (Exception ex)
        {
            r.Status = "fail";
            r.Detail = ex.Message;
        }
        return r;
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
        return line.Trim().Length > 120 ? line.Trim()[..120] + "…" : line.Trim();
    }

    public static string WriteCsv(RunResult result, string template)
    {
        var path = Expand(template, result);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var exists = File.Exists(path);
        var sb = new StringBuilder();
        if (!exists) sb.AppendLine("主机,计划,开始,步骤,状态,条目,释放字节,说明");
        foreach (var s in result.Steps)
            sb.AppendLine(string.Join(',', Csv(result.Host), Csv(result.Plan), Csv(result.Started), Csv(s.Type), Csv(s.Status),
                s.Count.ToString(), s.Freed.ToString(), Csv(s.Detail.Replace("\r", " ").Replace("\n", " "))));
        File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static string Expand(string template, RunResult result) =>
        template.Replace("{host}", result.Host, StringComparison.OrdinalIgnoreCase)
                .Replace("{date}", DateTime.Now.ToString("yyyyMMdd"), StringComparison.OrdinalIgnoreCase)
                .Replace("{time}", DateTime.Now.ToString("HHmmss"), StringComparison.OrdinalIgnoreCase)
                .Replace("%RC_REPORT%", Path.Combine(Safety.DataDir(), "reports"), StringComparison.OrdinalIgnoreCase)
                .Replace('/', '\\');

    private static string Csv(string value) =>
        value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

    public static string Template() => """
    {
      "name": "示例：清掉 360 全家桶",
      "note": "先跑一遍预览看清单，确认没问题再加 --confirm 真正执行",
      "continueOnError": true,
      "report": "%RC_REPORT%\\{host}-{date}.csv",
      "steps": [
        { "type": "info" },
        { "type": "scan", "brand": "360", "size": true },
        { "type": "clean", "app": "360safe", "confirm": true },
        { "type": "uninstall", "name": "360压缩", "silent": true, "confirm": true },
        { "type": "kill", "name": "360tray.exe", "confirm": true },
        { "type": "service", "name": "360rp", "action": "stop", "confirm": true },
        { "type": "task", "name": "360*", "action": "delete", "confirm": true },
        { "type": "cmd", "run": "ipconfig /flushdns", "confirm": true, "timeout": 30 }
      ]
    }
    """;
}
