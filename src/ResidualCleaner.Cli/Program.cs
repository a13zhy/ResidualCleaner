using System.Text.Json;
using System.Text.Json.Nodes;
using ResidualCleaner.Core.Models;
using ResidualCleaner.Core.Services;

namespace ResidualCleaner.Cli;

internal static class Program
{
    private static string[] _argv = Array.Empty<string>();

    private static bool Has(string flag) => _argv.Any(a => string.Equals(a, "--" + flag, StringComparison.OrdinalIgnoreCase));
    private static string Opt(string name) =>
        _argv.Where(a => a.StartsWith("--" + name + "=", StringComparison.OrdinalIgnoreCase))
             .Select(a => a[(name.Length + 3)..]).FirstOrDefault() ?? "";
    private static string Arg(int index) => _argv.Length > index ? _argv[index] : "";

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        _argv = args;
        var command = (args.FirstOrDefault() ?? "help").ToLowerInvariant();
        try
        {
            return command switch
            {
                "help" or "--help" or "-h" or "/?" => Help(),
                "version" or "-v" or "--version" => Version(),
                "list" or "entries" => ListApps(),
                "scan" => Scan(),
                "clean" => Clean(),
                "uninstall" => Uninstall(),
                "plan" => Plan(Arg(1).ToLowerInvariant()),
                "agent" or "serve" => Serve(),
                "push" => Push(),
                "probe" or "inventory" => Probe(),
                "discover" or "find" => Discover(),
                "sched" or "schedule" => Sched(),
                "q" or "quarantine" => Quarantine(),
                "rules" => Rules(),
                _ => Fail($"未知命令 {command}，运行 rc help 查看用法。"),
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine("出错了：" + ex.Message);
            return 3;
        }
    }

    private static int Help()
    {
        Console.WriteLine($"""
        残留清理者 · 命令行 {AppPaths.AppVersion}

        本机操作
          rc version                                   版本、路径、是否管理员
          rc list [--json] [--brand=360]               列出注册表里的目标软件卸载项
          rc scan [--brand=360] [--size] [--json]      扫描本机残留
          rc clean --app=<key> [--yes] [--json]        清理残留（默认只预览）
          rc uninstall --name=<名称> [--silent] [--yes] 调用软件自带卸载器
          rc q [--restore=<id>] [--purge]              隔离区
          rc rules [--update]                          规则库

        计划任务（把一串动作写成 JSON 一次跑完）
          rc plan new [--out=plan.json]                生成示例计划
          rc plan run plan.json [--confirm] [--json]   执行；不带 --confirm 一律预览

        局域网批量
          rc agent [--port=8737] [--token=xxxx] [--allow-write]
                                                       本机开局域网接收端
          rc discover [--seconds=3]                    广播找局域网里的接收端
          rc probe --targets=192.168.1.5 --token=xxxx   巡检对方：系统、管理员、软件数
          rc push --targets=192.168.1.5,192.168.1.7 --plan=plan.json --token=xxxx
          rc push --targets-file=hosts.txt --plan=plan.json --token=xxxx [--parallel=4]

        定时
          rc sched --plan=plan.json --at=03:30 [--daily] [--name=RC-任务名]
          rc sched --delete --name=RC-任务名

        示例
          rc scan --brand=360 --size
          rc plan run plans\01-清360.json
          rc agent --allow-write
          rc push --targets=192.168.1.20 --plan=plans\01-清360.json --token=abcd1234 --confirm
        """);
        return 0;
    }

    private static int Version()
    {
        Console.WriteLine($"残留清理者 命令行 {AppPaths.AppVersion}");
        Console.WriteLine($"程序       {Environment.ProcessPath}");
        Console.WriteLine($"数据目录   {Safety.DataDir()}");
        Console.WriteLine($"管理员     {(PlanRunner.IsAdmin() ? "是" : "否（改系统需要管理员）")}");
        Console.WriteLine($".NET       {Environment.Version} · {Environment.OSVersion.VersionString}");
        return 0;
    }

    private static int ListApps()
    {
        var brand = Opt("brand");
        var entries = new Scanner().UninstallEntries();
        if (brand.Length > 0)
        {
            var keywords = brand.ToLowerInvariant() switch
            {
                "360" => new[] { "360", "奇虎", "qhsafe" },
                "2345" => new[] { "2345" },
                "tn" => new[] { "腾讯", "qq", "tencent" },
                _ => new[] { brand },
            };
            entries = entries.Where(e => keywords.Any(k => e.Name.Contains(k, StringComparison.OrdinalIgnoreCase)
                                                       || e.Publisher.Contains(k, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        if (Has("json"))
        {
            var arr = new JsonArray();
            foreach (var e in entries)
                arr.Add(new JsonObject
                {
                    ["key"] = e.Key,
                    ["name"] = e.Name,
                    ["version"] = e.Version,
                    ["publisher"] = e.Publisher,
                    ["location"] = e.InstallLocation,
                    ["uninstall"] = e.UninstallString,
                    ["sizeKb"] = e.SizeKb,
                });
            Console.WriteLine(new JsonObject { ["count"] = entries.Count, ["apps"] = arr }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        if (entries.Count == 0) return Fail("注册表里没有找到相关卸载项。");
        Console.WriteLine(Safety.Pad("名称", 30) + Safety.Pad("版本", 14) + "安装位置");
        foreach (var e in entries.OrderBy(e => e.Name))
            Console.WriteLine(Safety.Pad(e.Name, 30) + Safety.Pad(e.Version, 14) + e.InstallLocation);
        Console.WriteLine($"\n共 {entries.Count} 项");
        return 0;
    }

    private static int Scan()
    {
        var brand = Opt("brand");
        var withSize = Has("size");
        var apps = Safety.Apps().Where(a => brand.Length == 0 || Safety.MatchBrand(a, brand)).ToList();
        if (apps.Count == 0) return Fail("没有匹配的软件，--brand 可选 360 / 2345 / tn / ks。");

        var scanner = new Scanner();
        var found = 0;
        long total = 0;
        var results = new List<(AppDefinition App, List<CleanItem> Items)>();

        if (!Has("json")) Console.WriteLine(Safety.Pad("软件", 26) + Safety.Pad("品牌", 8) + Safety.Pad("条目", 6) + "占用");
        foreach (var app in apps)
        {
            List<CleanItem> items;
            try { items = scanner.ScanApp(app, withSize); }
            catch (Exception ex)
            {
                if (!Has("json")) Console.WriteLine(Safety.Pad(app.Name, 26) + "扫描失败：" + ex.Message);
                continue;
            }
            if (items.Count == 0) continue;
            found++;
            var size = items.Sum(i => i.Size);
            total += size;
            results.Add((app, items));
            if (!Has("json"))
                Console.WriteLine(Safety.Pad(app.Name, 26) + Safety.Pad(app.Brand.Length > 0 ? app.Brand : Core.Data.AppCatalog.BrandOf(app), 8)
                    + Safety.Pad(items.Count.ToString(), 6) + Safety.Size(size));
        }

        if (Has("json"))
        {
            var arr = new JsonArray();
            foreach (var (app, items) in results)
                arr.Add(new JsonObject
                {
                    ["key"] = app.Key,
                    ["name"] = app.Name,
                    ["brand"] = app.Brand.Length > 0 ? app.Brand : Core.Data.AppCatalog.BrandOf(app),
                    ["count"] = items.Count,
                    ["size"] = items.Sum(i => i.Size),
                    ["items"] = new JsonArray(items.Take(200).Select(i => (JsonNode)new JsonObject
                    {
                        ["kind"] = i.Kind,
                        ["target"] = i.Target,
                        ["size"] = i.Size,
                        ["label"] = i.Label,
                    }).ToArray()),
                });
            Console.WriteLine(new JsonObject
            {
                ["host"] = Environment.MachineName,
                ["version"] = AppPaths.AppVersion,
                ["found"] = found,
                ["size"] = total,
                ["apps"] = arr,
            }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        Console.WriteLine($"\n命中 {found} 款，合计 {Safety.Size(total)}（{Environment.OSVersion.VersionString}）");
        if (!withSize) Console.WriteLine("提示：加 --size 会统计目录体积，速度慢一些。");
        return 0;
    }

    private static int Clean()
    {
        var key = Opt("app");
        if (key.Length == 0) return Fail("缺少 --app=<key>，可先用 rc scan 查看键名。");
        var apps = Safety.Apps();
        var app = apps.FirstOrDefault(a => string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase));
        if (app == null) return Fail($"清单里没有 {key}，可用键名：" + string.Join(", ", apps.Select(a => a.Key)));

        var scanner = new Scanner();
        var before = scanner.ScanApp(app, true);
        if (before.Count == 0) return Fail($"{app.Name} 没有检测到残留。");

        var sensitive = before.Where(Safety.IsUserData).ToList();
        var target = before.Where(i => !Safety.IsUserData(i)).ToList();
        var allowUserData = Has("allow-user-data");
        if (allowUserData) target = before.ToList();

        Console.WriteLine($"{app.Name} 残留 {before.Count} 项，合计 {Safety.Size(before.Sum(i => i.Size))}");
        foreach (var item in before)
            Console.WriteLine("  " + Safety.Pad(item.KindLabel, 8) + Safety.Pad(item.Label, 66) + Safety.Pad(item.SizeText, 10) + (Safety.IsUserData(item) ? "含用户数据" : ""));

        if (sensitive.Count > 0 && !allowUserData)
        {
            Console.WriteLine($"\n其中 {sensitive.Count} 项位于用户数据目录（聊天记录、文档等），默认不清理。");
            Console.WriteLine("确认要一并删除请加 --allow-user-data。");
        }

        if (!Has("yes"))
        {
            Console.WriteLine("\n以上为预览。确认清理请加 --yes，文件会先进入隔离区，7 天内可还原。");
            return 0;
        }

        if (target.Count == 0) return Fail("没有可清理的条目（剩下的都属于用户数据）。");

        var engine = new CleanerEngine(msg => Console.WriteLine("  " + msg));
        var result = engine.CleanItems(target);
        var after = scanner.ScanApp(app, true);
        var report = ReportService.Build(new[] { app }, target, after, result);

        if (Has("json"))
        {
            Console.WriteLine(new JsonObject
            {
                ["app"] = app.Name,
                ["ok"] = result.Ok,
                ["fail"] = result.Fail,
                ["freed"] = result.Freed,
                ["pending"] = result.Pending,
                ["report"] = report.Html,
            }.ToJsonString());
            return result.Fail > 0 ? 2 : 0;
        }

        Console.WriteLine($"\n清理完成：成功 {result.Ok}，失败 {result.Fail}，释放 {Safety.Size(result.Freed)}，待重启删除 {result.Pending}");
        Console.WriteLine($"报告：{report.Html}");
        Console.WriteLine("还原：rc q --restore=<id>");
        return result.Fail > 0 ? 2 : 0;
    }

    private static int Uninstall()
    {
        var wanted = Opt("name").Length > 0 ? Opt("name") : Opt("app");
        if (wanted.Length == 0) return Fail("缺少 --name=<软件名>，可先用 rc list 看名字。");

        var entries = new Scanner().UninstallEntries();
        var hit = entries.Where(e => e.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                                  || e.Key.Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (hit.Count == 0) return Fail($"没有找到包含「{wanted}」的卸载项。");
        if (hit.Count > 1 && !Has("yes"))
        {
            Console.WriteLine("匹配到多个，加 --name 精确一点：");
            foreach (var e in hit) Console.WriteLine("  " + e.Name + " " + e.Version + " → " + e.InstallLocation);
            return 1;
        }

        var entry = hit.OrderByDescending(e => e.Name.Length).First();
        var vals = RegistryService.ReadValues(entry.RegPath);
        var quiet = vals.GetValueOrDefault("QuietUninstallString") ?? "";
        var command = Has("silent") && quiet.Length > 0 ? quiet : entry.UninstallString;
        Console.WriteLine($"{entry.Name} {entry.Version}");
        Console.WriteLine($"命令：{command}");
        if (command.Length == 0) return Fail("该条目没有 UninstallString，只能手动卸。");
        if (!Has("yes")) { Console.WriteLine("\n以上为预览，加 --yes 才会真的执行。"); return 0; }

        var (file, cmdArgs) = Safety.SplitCommand(command);
        var (code, output) = ProcessService.Run(file, cmdArgs, 900);
        Console.WriteLine($"退出码 {code}" + (output.Length > 0 ? "：" + output.Split('\n').First() : ""));
        return code == 0 ? 0 : 2;
    }

    private static int Plan(string sub)
    {
        switch (sub)
        {
            case "new":
            {
                var outPath = Opt("out").Length > 0 ? Opt("out") : Path.Combine(Environment.CurrentDirectory, "plan.json");
                if (File.Exists(outPath) && !Has("force")) return Fail($"{outPath} 已存在，加 --force 覆盖。");
                File.WriteAllText(outPath, PlanRunner.Template(), System.Text.Encoding.UTF8);
                Console.WriteLine("已生成：" + outPath);
                Console.WriteLine("先 rc plan run \"" + outPath + "\" 预览，确认后加 --confirm。");
                return 0;
            }
            case "run":
            {
                var file = Opt("file").Length > 0 ? Opt("file") : Arg(2);
                if (file.Length == 0) file = Opt("plan");
                if (file.Length == 0) return Fail("用法：rc plan run <计划文件> [--confirm]");
                if (!File.Exists(file)) return Fail("找不到计划文件：" + file);
                var json = File.ReadAllText(file);
                var allowWrite = Has("confirm");
                var result = PlanRunner.Run(json, allowWrite, echo: !Has("json"));
                if (Has("json"))
                    Console.WriteLine(JsonSerializer.Serialize(result, PlanRunner.JsonWrite));
                else
                {
                    Console.WriteLine();
                    Console.WriteLine($"{(result.Ok ? "完成" : "有失败")}：{result.Steps.Count(s => s.Status is "ok" or "would")} 步有效，"
                        + $"{result.Steps.Count(s => s.Status == "skip")} 跳过，{result.Steps.Count(s => s.Status == "fail")} 失败，"
                        + $"释放 {Safety.Size(result.Freed)}");
                    if (!allowWrite) Console.WriteLine("提示：这次只是预览。确认后加 --confirm 才会真删。");
                    if (result.Report.Length > 0) Console.WriteLine("汇总：" + result.Report);
                }
                return result.Ok ? 0 : 2;
            }
            default:
                Console.WriteLine("用法：rc plan run <计划文件> [--confirm]  |  rc plan new [--out=plan.json]");
                return 1;
        }
    }

    private static int Serve()
    {
        var portRaw = Opt("port");
        var port = int.TryParse(portRaw, out var p) ? p : 8737;
        var token = Opt("token");
        if (token.Length == 0) token = Agent.NewToken();
        var allowWrite = Has("allow-write");
        return Agent.Serve(port, token, allowWrite, Has("once"));
    }

    private static int Push()
    {
        var planPath = Opt("plan");
        if (planPath.Length == 0) return Fail("缺少 --plan=<计划文件>");
        if (!File.Exists(planPath)) return Fail("找不到计划文件：" + planPath);
        var targets = Pusher.LoadTargets(Opt("targets"), Opt("targets-file").Length > 0 ? Opt("targets-file") : null);
        if (targets.Count == 0) return Fail("缺少 --targets=ip,ip 或 --targets-file=hosts.txt");

        var token = Opt("token");
        var port = int.TryParse(Opt("port"), out var p) ? p : 8737;
        var parallel = int.TryParse(Opt("parallel"), out var n) ? n : 4;
        var planJson = File.ReadAllText(planPath);

        Console.WriteLine($"推送 {Path.GetFileName(planPath)} → {targets.Count} 台（并发 {parallel}，端口 {port}）");
        var results = Pusher.Push(targets, planJson, token, port, parallel, echo: !Has("json"));

        if (Has("json"))
        {
            Console.WriteLine(JsonSerializer.Serialize(results, PlanRunner.JsonWrite));
            return results.All(r => r.Ok) ? 0 : 2;
        }

        var csv = Pusher.AggregateCsv(results);
        Console.WriteLine();
        Console.WriteLine($"成功 {results.Count(r => r.Ok)} 台 / 失败 {results.Count(r => !r.Ok)} 台，汇总：{csv}");
        return results.All(r => r.Ok) ? 0 : 2;
    }

    private static int Probe()
    {
        var targets = Pusher.LoadTargets(Opt("targets"), Opt("targets-file").Length > 0 ? Opt("targets-file") : null);
        if (targets.Count == 0) return Fail("缺少 --targets=ip,ip 或 --targets-file=hosts.txt");
        var token = Opt("token");
        var port = int.TryParse(Opt("port"), out var p) ? p : 8737;
        var parallel = int.TryParse(Opt("parallel"), out var n) ? n : 8;

        Console.WriteLine($"巡检 {targets.Count} 台（端口 {port}）…");
        var results = Pusher.Probe(targets, token, port, parallel);

        if (Has("json"))
        {
            Console.WriteLine(JsonSerializer.Serialize(results, PlanRunner.JsonWrite));
            return results.All(r => r.Error.Length == 0) ? 0 : 2;
        }

        Console.WriteLine(Safety.Pad("目标", 18) + Safety.Pad("主机", 18) + Safety.Pad("管理员", 8) + Safety.Pad("写入", 8) + Safety.Pad("软件数", 8) + "说明");
        foreach (var r in results)
        {
            var note = r.Error.Length > 0 ? r.Error : r.Version;
            Console.WriteLine(Safety.Pad(r.Target, 18) + Safety.Pad(r.Host, 18) + Safety.Pad(r.Admin ? "是" : "否", 8)
                + Safety.Pad(r.AllowWrite ? "允许" : "只读", 8) + Safety.Pad(r.Apps.ToString(), 8) + note);
        }
        var bad = results.Count(r => r.Error.Length > 0);
        Console.WriteLine($"\n在线 {results.Count - bad} 台，连不上 {bad} 台。");
        return bad == 0 ? 0 : 2;
    }

    private static int Discover()    {
        var seconds = int.TryParse(Opt("seconds"), out var s) ? s : 3;
        var port = int.TryParse(Opt("port"), out var p) ? p : 8737;
        Console.WriteLine($"广播找接收端（{seconds} 秒）…");
        var peers = Discovery.Find(seconds, port);
        if (peers.Count == 0) return Fail("没找到。确认对方跑了 rc agent，且在同一网段、防火墙放行 8736/8737。");

        if (Has("json"))
        {
            var arr = new JsonArray();
            foreach (var peer in peers)
                arr.Add(new JsonObject { ["host"] = peer.Host, ["ip"] = peer.Ip, ["port"] = peer.Port, ["allowWrite"] = peer.AllowWrite, ["version"] = peer.Version });
            Console.WriteLine(arr.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }

        Console.WriteLine(Safety.Pad("主机", 24) + Safety.Pad("地址", 18) + Safety.Pad("端口", 8) + "写入");
        foreach (var peer in peers)
            Console.WriteLine(Safety.Pad(peer.Host, 24) + Safety.Pad(peer.Ip, 18) + Safety.Pad(peer.Port.ToString(), 8) + (peer.AllowWrite ? "允许" : "只读"));
        Console.WriteLine($"\n共 {peers.Count} 台。推送：rc push --targets={string.Join(',', peers.Select(x => x.Ip))} --plan=xx.json --token=令牌");
        return 0;
    }

    private static int Sched()
    {
        if (Has("delete"))
        {
            var delName = Opt("name");
            if (delName.Length == 0) return Fail("缺少 --name=<任务名>");
            var (delOk, delDetail) = Scheduler.Delete(delName);
            Console.WriteLine((delOk ? "已删除：" : "删除失败：") + delDetail);
            return delOk ? 0 : 2;
        }

        var plan = Opt("plan");
        if (plan.Length == 0) return Fail("缺少 --plan=<计划文件>");
        var full = Path.GetFullPath(plan);
        if (!File.Exists(full)) return Fail("找不到计划文件：" + full);
        var at = Opt("at");
        if (at.Length == 0) return Fail("缺少 --at=HH:mm，例如 --at=03:30");
        var exe = Environment.ProcessPath ?? "";
        var name = Opt("name");
        var (created, detail) = Scheduler.Create(name, exe, full, at, Has("daily"), Has("confirm"));
        Console.WriteLine((created ? "已创建定时任务：" : "创建失败：") + detail);
        if (created)
        {
            Console.WriteLine($@"触发 {at}{(Has("daily") ? "（每天）" : "（一次）")} · 命令 {exe} plan run ""{full}""" + (Has("confirm") ? " --confirm" : ""));
            if (exe.StartsWith(@"\\") || (exe.Length > 1 && exe[1] == ':' && !DriveInfo.GetDrives().Any(d => d.Name.StartsWith(exe[..2], StringComparison.OrdinalIgnoreCase) && d.DriveType == DriveType.Fixed)))
                Console.WriteLine("注意：程序在可移动盘上，拔掉 U 盘后任务会失败；建议把计划文件复制到本机再建任务。");
        }
        return created ? 0 : 2;
    }

    private static int Quarantine()
    {
        if (Has("purge"))
        {
            var removed = QuarantineService.PurgeExpired(Console.WriteLine);
            Console.WriteLine($"已清理过期条目 {removed} 个。");
            return 0;
        }

        var entries = QuarantineService.All();
        var restore = Opt("restore");
        if (restore.Length > 0)
        {
            var hit = entries.FirstOrDefault(e => e.Id.StartsWith(restore, StringComparison.OrdinalIgnoreCase));
            if (hit == null) return Fail("没有找到该隔离条目。");
            var (ok, detail) = QuarantineService.Restore(hit);
            return ok ? 0 : Fail("还原失败：" + detail);
        }

        if (entries.Count == 0) { Console.WriteLine("隔离区为空。"); return 0; }
        Console.WriteLine(Safety.Pad("ID", 10) + Safety.Pad("类型", 8) + Safety.Pad("时间", 14) + Safety.Pad("大小", 10) + Safety.Pad("剩余", 8) + "原路径");
        foreach (var e in entries.OrderByDescending(e => e.Time))
            Console.WriteLine(Safety.Pad(e.Id[..Math.Min(8, e.Id.Length)], 10) + Safety.Pad(e.KindText, 8) + Safety.Pad(e.TimeText, 14) + Safety.Pad(e.SizeText, 10) + Safety.Pad(e.ExpireText, 8) + e.Origin);
        Console.WriteLine($"\n共 {entries.Count} 项，占用 {Safety.Size(QuarantineService.TotalSize())}，保留 {QuarantineService.KeepDays} 天。");
        return 0;
    }

    private static int Rules()
    {
        Safety.Apps();
        if (Has("update"))
        {
            var (updated, message) = RuleLibrary.RefreshAsync().GetAwaiter().GetResult();
            Console.WriteLine((updated ? "已更新：" : "未更新：") + message);
        }
        Console.WriteLine($"规则库 v{RuleLibrary.Version}，附加特征 {RuleLibrary.ExtraCount} 条，远端 {RuleLibrary.RemoteUrl}");
        return 0;
    }

    private static int Fail(string message)
    {
        Console.WriteLine(message);
        return 1;
    }
}
