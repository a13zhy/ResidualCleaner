using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ResidualCleaner.Core.Services;

namespace ResidualCleaner.Cli;

public sealed class TargetResult
{
    public string Target { get; set; } = "";
    public string Host { get; set; } = "";
    public bool Ok { get; set; }
    public int Steps { get; set; }
    public int Done { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
    public long Freed { get; set; }
    public long Ms { get; set; }
    public string Error { get; set; } = "";
}

public sealed class ProbeResult
{
    public string Target { get; set; } = "";
    public string Host { get; set; } = "";
    public string Ip { get; set; } = "";
    public string Os { get; set; } = "";
    public string User { get; set; } = "";
    public bool Admin { get; set; }
    public bool AllowWrite { get; set; }
    public string Version { get; set; } = "";
    public int Apps { get; set; }
    public long Ms { get; set; }
    public string Error { get; set; } = "";
}

public static class Pusher
{
    public static List<string> LoadTargets(string spec, string? file)
    {
        var list = new List<string>();
        if (!string.IsNullOrWhiteSpace(spec))
            list.AddRange(spec.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
            list.AddRange(File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")));
        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static List<TargetResult> Push(IEnumerable<string> targets, string planJson, string token, int defaultPort, int parallel, bool echo)
    {
        var results = new List<TargetResult>();
        var gate = new SemaphoreSlim(Math.Clamp(parallel, 1, 32));
        var bag = new System.Collections.Concurrent.ConcurrentBag<TargetResult>();
        var tasks = targets.Select(target => Task.Run(() =>
        {
            gate.Wait();
            try
            {
                var r = PushOne(target, planJson, token, defaultPort);
                bag.Add(r);
                if (echo)
                {
                    var flag = r.Ok ? "OK" : "失败";
                    Console.WriteLine($"  {Safety.Pad(r.Target, 20)}{Safety.Pad(flag, 6)}" +
                        $"成功 {r.Done} 跳过 {r.Skipped} 失败 {r.Failed} 释放 {Safety.Size(r.Freed)} {r.Ms}ms" +
                        (r.Error.Length > 0 ? " · " + r.Error : ""));
                }
            }
            finally { gate.Release(); }
        })).ToList();
        Task.WaitAll(tasks.ToArray());
        results.AddRange(bag);
        return results.OrderBy(r => r.Target, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static List<ProbeResult> Probe(IEnumerable<string> targets, string token, int defaultPort, int parallel)
    {
        var bag = new System.Collections.Concurrent.ConcurrentBag<ProbeResult>();
        var gate = new SemaphoreSlim(Math.Clamp(parallel, 1, 32));
        var tasks = targets.Select(target => Task.Run(() =>
        {
            gate.Wait();
            try { bag.Add(ProbeOne(target, token, defaultPort)); }
            finally { gate.Release(); }
        })).ToList();
        Task.WaitAll(tasks.ToArray());
        return bag.OrderBy(r => r.Target, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static ProbeResult ProbeOne(string target, string token, int defaultPort)
    {
        var result = new ProbeResult { Target = target };
        var watch = Stopwatch.StartNew();
        try
        {
            var (host, port) = Split(target, defaultPort);
            var (status, body) = MiniHttp.Call(host, port, "GET", "/inventory", "", token, 15_000);
            result.Ms = watch.ElapsedMilliseconds;
            if (!status.Contains("200"))
            {
                result.Error = status.Length > 0 ? status : "没有响应";
                return result;
            }
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            result.Host = Str(root, "host");
            result.Ip = Str(root, "ip");
            result.Os = Str(root, "os");
            result.User = Str(root, "user");
            result.Version = Str(root, "version");
            result.Admin = root.TryGetProperty("admin", out var admin) && admin.ValueKind == JsonValueKind.True;
            result.AllowWrite = root.TryGetProperty("allowWrite", out var aw) && aw.ValueKind == JsonValueKind.True;
            result.Apps = root.TryGetProperty("apps", out var apps) && apps.ValueKind == JsonValueKind.Array ? apps.GetArrayLength() : 0;
        }
        catch (Exception ex)
        {
            result.Ms = watch.ElapsedMilliseconds;
            result.Error = ex.Message;
        }
        return result;
    }

    private static (string Host, int Port) Split(string target, int defaultPort)
    {
        var colon = target.LastIndexOf(':');
        if (colon > 0 && int.TryParse(target[(colon + 1)..], out var p)) return (target[..colon], p);
        return (target, defaultPort);
    }

    private static string Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    public static TargetResult PushOne(string target, string planJson, string token, int defaultPort)
    {
        var result = new TargetResult { Target = target };
        var watch = Stopwatch.StartNew();
        try
        {
            var host = target;
            var port = defaultPort;
            var colon = target.LastIndexOf(':');
            if (colon > 0 && int.TryParse(target[(colon + 1)..], out var p))
            {
                host = target[..colon];
                port = p;
            }

            var (status, body) = MiniHttp.Call(host, port, "POST", "/run", planJson, token, 600_000);
            result.Ms = watch.ElapsedMilliseconds;
            if (!status.Contains("200"))
            {
                result.Ok = false;
                result.Error = status.Length > 0 ? status : "没有响应";
                return result;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            result.Host = root.TryGetProperty("host", out var h) ? h.GetString() ?? "" : "";
            result.Ok = root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
            if (!result.Ok && root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
                result.Error = err.GetString() ?? "";
            result.Freed = root.TryGetProperty("freed", out var f) && f.TryGetInt64(out var freed) ? freed : 0;
            if (root.TryGetProperty("steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
            {
                foreach (var step in steps.EnumerateArray())
                {
                    result.Steps++;
                    var st = step.TryGetProperty("status", out var s) ? s.GetString() ?? "" : "";
                    if (st == "ok" || st == "would") result.Done++;
                    else if (st == "skip") result.Skipped++;
                    else result.Failed++;
                }
            }
        }
        catch (Exception ex)
        {
            result.Ms = watch.ElapsedMilliseconds;
            result.Ok = false;
            result.Error = ex.Message;
        }
        return result;
    }

    public static string AggregateCsv(List<TargetResult> results, string? path = null)
    {
        path ??= Path.Combine(Safety.DataDir(), "reports", $"push-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var sb = new StringBuilder();
        sb.AppendLine("目标,主机,结果,步骤,成功,跳过,失败,释放字节,耗时毫秒,说明");
        foreach (var r in results)
            sb.AppendLine(string.Join(',', Q(r.Target), Q(r.Host), r.Ok ? "OK" : "FAIL", r.Steps.ToString(),
                r.Done.ToString(), r.Skipped.ToString(), r.Failed.ToString(), r.Freed.ToString(), r.Ms.ToString(), Q(r.Error)));
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    private static string Q(string v) => v.Contains(',') || v.Contains('"') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
}

public static class Scheduler
{
    public static (bool Ok, string Detail) Create(string name, string exe, string planPath, string at, bool daily, bool confirm)
    {
        if (string.IsNullOrWhiteSpace(name)) name = "RC-" + Path.GetFileNameWithoutExtension(planPath);
        if (!TimeSpan.TryParse(at, out var clock) || clock.TotalHours >= 24)
            return (false, "时间要写成 HH:mm，例如 03:30");

        var start = daily
            ? DateTime.Today.Add(clock)
            : (DateTime.Today.Add(clock) > DateTime.Now ? DateTime.Today.Add(clock) : DateTime.Today.AddDays(1).Add(clock));
        var arguments = $"plan run \"{planPath}\"" + (confirm ? " --confirm" : "");
        var xml = $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Description>残留清理者计划任务：{Path.GetFileName(planPath)}</Description>
          </RegistrationInfo>
          <Triggers>
            {(daily ? $@"<CalendarTrigger>
              <StartBoundary>{start:yyyy-MM-ddTHH:mm:ss}</StartBoundary>
              <Enabled>true</Enabled>
              <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
            </CalendarTrigger>" : $@"<TimeTrigger>
              <StartBoundary>{start:yyyy-MM-ddTHH:mm:ss}</StartBoundary>
              <Enabled>true</Enabled>
            </TimeTrigger>")}
          </Triggers>
          <Principals>
            <Principal id="Author">
              <UserId>{System.Security.Principal.WindowsIdentity.GetCurrent().Name}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT4H</ExecutionTimeLimit>
            <Enabled>true</Enabled>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>{System.Security.SecurityElement.Escape(exe)}</Command>
              <Arguments>{System.Security.SecurityElement.Escape(arguments)}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;

        var temp = Path.Combine(Path.GetTempPath(), $"rc-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(temp, xml, Encoding.Unicode);
            var (code, output) = ProcessService.Run("schtasks.exe", new[] { "/Create", "/F", "/TN", name, "/XML", temp }, 60);
            var detail = output.Length > 0 ? output : $"退出码 {code}";
            return (code == 0, detail.Trim());
        }
        finally
        {
            try { File.Delete(temp); } catch { }
        }
    }

    public static (bool Ok, string Detail) Delete(string name)
    {
        var (code, output) = ProcessService.Run("schtasks.exe", new[] { "/Delete", "/F", "/TN", name }, 30);
        return (code == 0, output.Length > 0 ? output : $"退出码 {code}");
    }
}
