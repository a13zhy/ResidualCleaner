using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ResidualCleaner.Core.Services;

namespace ResidualCleaner.Cli;

/// <summary>够用就好的 HTTP/1.1 收发：只在局域网里传一小段 JSON，不依赖 http.sys、不需要 URL ACL。</summary>
public static class MiniHttp
{
    public sealed record Request(string Method, string Path, Dictionary<string, string> Headers, string Body);
    public sealed record Response(int Code, string Body);

    public static Request ReadRequest(NetworkStream stream)
    {
        var buffer = new MemoryStream();
        var one = new byte[1];
        var headerEnd = -1;
        while (buffer.Length < 65536)
        {
            var read = stream.Read(one, 0, 1);
            if (read <= 0) break;
            buffer.WriteByte(one[0]);
            var arr = buffer.GetBuffer();
            var len = (int)buffer.Length;
            if (len >= 4 && arr[len - 4] == '\r' && arr[len - 3] == '\n' && arr[len - 2] == '\r' && arr[len - 1] == '\n')
            {
                headerEnd = len;
                break;
            }
        }
        if (headerEnd < 0) return new Request("", "", new(), "");

        var headerText = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, headerEnd);
        var lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var first = lines[0].Split(' ');
        var method = first.Length > 0 ? first[0] : "";
        var path = first.Length > 1 ? first[1] : "/";
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var idx = line.IndexOf(':');
            if (idx <= 0) continue;
            headers[line[..idx].Trim()] = line[(idx + 1)..].Trim();
        }

        var length = headers.TryGetValue("Content-Length", out var raw) && int.TryParse(raw, out var n) ? n : 0;
        var body = new byte[length];
        var got = 0;
        while (got < length)
        {
            var read = stream.Read(body, got, length - got);
            if (read <= 0) break;
            got += read;
        }
        return new Request(method.ToUpperInvariant(), path, headers, Encoding.UTF8.GetString(body, 0, got));
    }

    public static void WriteResponse(NetworkStream stream, int code, string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        var reason = code switch { 200 => "OK", 400 => "Bad Request", 401 => "Unauthorized", 404 => "Not Found", 500 => "Internal Server Error", _ => "OK" };
        var head = $"HTTP/1.1 {code} {reason}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
        var headBytes = Encoding.ASCII.GetBytes(head);
        stream.Write(headBytes, 0, headBytes.Length);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    public static (string Status, string Body) Call(string host, int port, string method, string path, string body, string token, int timeoutMs = 30000)
    {
        var text = "";
        using var client = new TcpClient();
        var connect = client.ConnectAsync(host, port);
        if (!connect.Wait(timeoutMs)) throw new TimeoutException($"连接 {host}:{port} 超时");
        client.ReceiveTimeout = timeoutMs;
        using var stream = client.GetStream();
        var bodyBytes = Encoding.UTF8.GetBytes(body ?? "");
        var head = new StringBuilder();
        head.Append($"{method} {path} HTTP/1.1\r\nHost: {host}:{port}\r\nContent-Type: application/json; charset=utf-8\r\n");
        head.Append($"Content-Length: {bodyBytes.Length}\r\nX-RC-Token: {token}\r\nConnection: close\r\n\r\n");
        var headBytes = Encoding.ASCII.GetBytes(head.ToString());
        stream.Write(headBytes, 0, headBytes.Length);
        if (bodyBytes.Length > 0) stream.Write(bodyBytes, 0, bodyBytes.Length);
        stream.Flush();

        using var reader = new StreamReader(stream, Encoding.UTF8);
        text = reader.ReadToEnd();
        var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        if (split < 0) return ("", text);
        var statusLine = text[..text.IndexOf("\r\n", StringComparison.Ordinal)];
        return (statusLine, text[(split + 4)..]);
    }
}

public static class Agent
{
    public const int UdpPort = 8736;
    public static string NewToken() => Guid.NewGuid().ToString("N")[..8];

    public static int Serve(int port, string token, bool allowWrite, bool once)
    {
        var listener = new TcpListener(IPAddress.Any, port);
        try { listener.Start(); }
        catch (Exception ex)
        {
            Console.WriteLine($"端口 {port} 起不来：{ex.Message}");
            return 1;
        }

        var udp = StartDiscovery(port, allowWrite, token);
        Console.WriteLine($"局域网接收端已启动：http://{LocalIp()}:{port}");
        Console.WriteLine($"令牌：{token}   写入：{(allowWrite ? "允许（会真删）" : "只读（一律预览）")}");
        Console.WriteLine("按 Ctrl+C 停止。别的机器上执行：rc push --targets=本机IP --plan=xx.json --token=" + token);

        var stop = false;
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };

        while (!stop)
        {
            if (!listener.Pending())
            {
                Thread.Sleep(120);
                continue;
            }
            var client = listener.AcceptTcpClient();
            ThreadPool.QueueUserWorkItem(_ => Handle(client, token, allowWrite));
            if (once)
            {
                Thread.Sleep(5000);
                break;
            }
        }

        udp?.Dispose();
        listener.Stop();
        return 0;
    }

    private static void Handle(TcpClient client, string token, bool allowWrite)
    {
        try
        {
            using (client)
            {
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 15000;
                var stream = client.GetStream();
                var request = MiniHttp.ReadRequest(stream);
                var path = request.Path.Split('?')[0].ToLowerInvariant();

                if (request.Method == "GET" && (path == "/ping" || path == "/"))
                {
                    var ping = new JsonObject
                    {
                        ["ok"] = true,
                        ["agent"] = "rc",
                        ["host"] = Environment.MachineName,
                        ["ip"] = LocalIp(),
                        ["version"] = AppPaths.AppVersion,
                        ["allowWrite"] = allowWrite,
                    };
                    MiniHttp.WriteResponse(stream, 200, ping.ToJsonString());
                    return;
                }

                if (request.Method == "GET" && path == "/inventory")
                {
                    var givenInv = request.Headers.GetValueOrDefault("X-RC-Token") ?? "";
                    if (!string.Equals(givenInv, token, StringComparison.Ordinal))
                    {
                        MiniHttp.WriteResponse(stream, 401, "{\"ok\":false,\"error\":\"令牌不对\"}");
                        return;
                    }
                    var entries = new Scanner().UninstallEntries();
                    var apps = new JsonArray();
                    foreach (var e in entries.OrderBy(e => e.Name).Take(200))
                        apps.Add(new JsonObject { ["name"] = e.Name, ["version"] = e.Version, ["location"] = e.InstallLocation });
                    var inv = new JsonObject
                    {
                        ["ok"] = true,
                        ["host"] = Environment.MachineName,
                        ["ip"] = LocalIp(),
                        ["user"] = Environment.UserName,
                        ["admin"] = PlanRunner.IsAdmin(),
                        ["os"] = Environment.OSVersion.VersionString,
                        ["version"] = AppPaths.AppVersion,
                        ["allowWrite"] = allowWrite,
                        ["apps"] = apps,
                    };
                    MiniHttp.WriteResponse(stream, 200, inv.ToJsonString());
                    return;
                }

                if (request.Method == "POST" && path == "/run")
                {
                    var given = request.Headers.GetValueOrDefault("X-RC-Token") ?? "";
                    if (!string.Equals(given, token, StringComparison.Ordinal))
                    {
                        MiniHttp.WriteResponse(stream, 401, "{\"ok\":false,\"error\":\"令牌不对\"}");
                        return;
                    }
                    var result = PlanRunner.Run(request.Body, allowWrite, echo: false);
                    MiniHttp.WriteResponse(stream, 200, JsonSerializer.Serialize(result, PlanRunner.JsonWrite));
                    return;
                }

                MiniHttp.WriteResponse(stream, 404, "{\"ok\":false,\"error\":\"没有这个接口\"}");
            }
        }
        catch (Exception ex)
        {
            try { client.Close(); } catch { }
            Console.WriteLine("处理请求出错：" + ex.Message);
        }
    }

    private sealed class UdpListener : IDisposable
    {
        private readonly UdpClient _udp;
        private volatile bool _alive = true;

        public UdpListener(UdpClient udp, int port, bool allowWrite)
        {
            _udp = udp;
            new Thread(() =>
            {
                var endpoint = new IPEndPoint(IPAddress.Any, 0);
                while (_alive)
                {
                    try
                    {
                        var data = _udp.Receive(ref endpoint);
                        var text = Encoding.UTF8.GetString(data);
                        if (!text.StartsWith("RC_DISCOVER", StringComparison.Ordinal)) continue;
                        var reply = new JsonObject
                        {
                            ["agent"] = "rc",
                            ["host"] = Environment.MachineName,
                            ["port"] = port,
                            ["allowWrite"] = allowWrite,
                            ["version"] = AppPaths.AppVersion,
                        }.ToJsonString();
                        var bytes = Encoding.UTF8.GetBytes(reply);
                        _udp.Send(bytes, bytes.Length, endpoint);
                    }
                    catch
                    {
                        if (!_alive) break;
                        Thread.Sleep(100);
                    }
                }
            }) { IsBackground = true, Name = "rc-discover" }.Start();
        }

        public void Dispose()
        {
            _alive = false;
            try { _udp.Close(); } catch { }
        }
    }

    private static UdpListener? StartDiscovery(int port, bool allowWrite, string token)
    {
        try
        {
            var udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, UdpPort));
            return new UdpListener(udp, port, allowWrite);
        }
        catch (Exception ex)
        {
            Console.WriteLine("UDP 自动发现没起来（不影响指定 IP 的推送）：" + ex.Message);
            return null;
        }
    }

    public static string LocalIp()
    {
        try
        {
            foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName()))
                if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)) return ip.ToString();
        }
        catch { }
        return "127.0.0.1";
    }
}

public static class Discovery
{
    public sealed record Peer(string Host, string Ip, int Port, bool AllowWrite, string Version);

    public static List<Peer> Find(int seconds, int port)
    {
        var peers = new List<Peer>();
        using var udp = new UdpClient();
        udp.EnableBroadcast = true;
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
        var payload = Encoding.UTF8.GetBytes("RC_DISCOVER:1");
        udp.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, Agent.UdpPort));

        var deadline = DateTime.Now.AddSeconds(Math.Clamp(seconds, 1, 20));
        var seen = new HashSet<string>();
        while (DateTime.Now < deadline)
        {
            if (!udp.Client.Poll(400_000, SelectMode.SelectRead)) continue;
            var remote = new IPEndPoint(IPAddress.Any, 0);
            var data = udp.Receive(ref remote);
            try
            {
                var node = JsonNode.Parse(Encoding.UTF8.GetString(data));
                if (node == null) continue;
                var host = node["host"]?.GetValue<string>() ?? "";
                var p = node["port"]?.GetValue<int>() ?? port;
                var key = $"{remote.Address}:{p}";
                if (!seen.Add(key)) continue;
                peers.Add(new Peer(host, remote.Address.ToString(), p, node["allowWrite"]?.GetValue<bool>() ?? false, node["version"]?.GetValue<string>() ?? ""));
            }
            catch { }
        }
        return peers;
    }
}
