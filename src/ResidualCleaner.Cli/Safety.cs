using System.Text;
using ResidualCleaner.Core.Data;
using ResidualCleaner.Core.Models;
using ResidualCleaner.Core.Services;

namespace ResidualCleaner.Cli;

/// <summary>命令行的公共小工具：路径安全判定、命令拆分、文本对齐。</summary>
public static class Safety
{
    private static readonly string[] UserDataMarkers =
    {
        "\\Documents\\", "\\Desktop\\", "\\Downloads\\", "\\Pictures\\",
        "WeChat Files", "xwechat_files", "\\Tencent\\QQ\\Users", "360UserData",
    };

    public static bool IsUserData(CleanItem item)
    {
        var path = item.Target.Replace('/', '\\');
        return UserDataMarkers.Any(m => path.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>把 "app.exe /arg \"a b\"" 拆成可执行文件与参数数组（不走 cmd /c，避免引号被二次解释）。</summary>
    public static (string File, string[] Args) SplitCommand(string command)
    {
        var text = command.Trim();
        if (text.Length == 0) return ("", Array.Empty<string>());
        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            if (end < 0) return (text.Trim('"'), Array.Empty<string>());
            var file = text.Substring(1, end - 1);
            return (file, Tokenize(text[(end + 1)..]));
        }

        var parts = Tokenize(text).ToList();
        if (parts.Count == 0) return ("", Array.Empty<string>());
        // 处理不带引号但含空格的路径：优先整体当文件名，其次取第一个词
        if (!File.Exists(parts[0]) && parts.Count > 1)
        {
            var joined = string.Join(' ', parts);
            if (File.Exists(joined)) return (joined, Array.Empty<string>());
        }
        return (parts[0], parts.Skip(1).ToArray());
    }

    public static string[] Tokenize(string text)
    {
        var list = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var ch in text)
        {
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (current.Length > 0) { list.Add(current.ToString()); current.Clear(); }
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0) list.Add(current.ToString());
        return list.ToArray();
    }

    public static string Pad(string text, int width)
    {
        var visual = 0;
        foreach (var ch in text) visual += ch > 0x7F ? 2 : 1;
        if (visual > width)
        {
            var builder = new StringBuilder();
            var used = 0;
            foreach (var ch in text)
            {
                var w = ch > 0x7F ? 2 : 1;
                if (used + w > width - 2) break;
                builder.Append(ch);
                used += w;
            }
            return builder.Append('…').ToString() + new string(' ', Math.Max(0, width - used - 2));
        }
        return text + new string(' ', Math.Max(0, width - visual));
    }

    public static string Size(long bytes) => bytes > 0 ? AppPaths.HumanSize(bytes) : "-";

    public static List<AppDefinition> Apps()
    {
        var list = AppCatalog.Apps();
        try { RuleLibrary.LoadLocal(); RuleLibrary.Apply(list); } catch { /* 规则库坏了不影响主流程 */ }
        return list;
    }

    public static bool MatchBrand(AppDefinition app, string brand)
    {
        var b = app.Brand.Length > 0 ? app.Brand : AppCatalog.BrandOf(app);
        return brand.ToLowerInvariant() switch
        {
            "360" => b is "360",
            "2345" => b is "2345",
            "tn" or "tencent" or "腾讯" => b is "tn" or "腾讯",
            "ks" or "kingsoft" or "金山" => b is "ks" or "金山",
            _ => b.Equals(brand, StringComparison.OrdinalIgnoreCase),
        };
    }

    /// <summary>数据目录：设置了 RC_DATA 就落在 U 盘，实现绿色便携。</summary>
    public static string DataDir()
    {
        var custom = Environment.GetEnvironmentVariable("RC_DATA");
        return string.IsNullOrWhiteSpace(custom) ? AppPaths.LogDir : Environment.ExpandEnvironmentVariables(custom);
    }
}
