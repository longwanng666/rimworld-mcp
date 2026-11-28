using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Verse;

namespace RimWorldMcp
{
    internal sealed class PendingRequest
    {
        public string Id;
        public string Tool;
        public JsonObject Args;
        public string Response;
        public volatile bool Canceled;
        public readonly ManualResetEvent Done = new ManualResetEvent(false);
    }

    public static class McpServer
    {
        public const int Port = 47821;
        public const string Build = "0.19.0";
        public static bool Started
        {
            get { return started; }
        }
        private const int MaxLineLength = 64 * 1024;
        private static readonly ConcurrentQueue<PendingRequest> Queue = new ConcurrentQueue<PendingRequest>();
        private static TcpListener listener;
        private static Thread acceptThread;
        private static volatile bool started;

        public static void Start()
        {
            if (started)
            {
                return;
            }
            started = true;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, Port);
                listener.Start(8);
                acceptThread = new Thread(AcceptLoop);
                acceptThread.IsBackground = true;
                acceptThread.Name = "RimWorldMCP-Accept";
                acceptThread.Start();
                Log.Message("[RimWorldMCP] listening on 127.0.0.1:" + Port);
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] listener failed: " + ex);
            }
        }

        private static void AcceptLoop()
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch (Exception ex)
                {
                    if (ex is SocketException || ex is ObjectDisposedException)
                    {
                        Log.Warning("[RimWorldMCP] accept stopped: " + ex.Message);
                        return;
                    }
                    Log.Error("[RimWorldMCP] accept error: " + ex);
                    continue;
                }

                var worker = new Thread(() => HandleClient(client));
                worker.IsBackground = true;
                worker.Name = "RimWorldMCP-Client";
                worker.Start();
            }
        }

        private static void HandleClient(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, new UTF8Encoding(false), false, 4096, true))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true))
                {
                    writer.NewLine = "\n";
                    writer.AutoFlush = true;
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length > MaxLineLength)
                        {
                            writer.WriteLine(ErrorResponse(null, "请求过大（上限 64KB）"));
                            continue;
                        }
                        if (line.Trim().Length == 0)
                        {
                            continue;
                        }
                        ProcessLine(line, writer);
                    }
                }
            }
            catch (IOException)
            {
                // 客户端正常断开，保持安静。
            }
            catch (ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] client error: " + ex);
            }
            finally
            {
                try
                {
                    client.Close();
                }
                catch
                {
                }
            }
        }

        private static void ProcessLine(string line, StreamWriter writer)
        {
            string id = null;
            PendingRequest request = null;
            try
            {
                var obj = Json.Parse(line) as JsonObject;
                if (obj == null)
                {
                    writer.WriteLine(ErrorResponse(null, "请求必须是 JSON 对象"));
                    return;
                }
                id = obj.GetString("id");
                string tool = obj.GetString("tool");
                if (string.IsNullOrEmpty(tool))
                {
                    writer.WriteLine(ErrorResponse(id, "缺少 tool"));
                    return;
                }
                request = new PendingRequest
                {
                    Id = id,
                    Tool = tool,
                    Args = obj["args"] as JsonObject ?? new JsonObject()
                };
                Queue.Enqueue(request);
                if (!request.Done.WaitOne(10000))
                {
                    request.Canceled = true;
                    writer.WriteLine(ErrorResponse(id, "执行超时（主线程 10 秒未处理）"));
                    return;
                }
                writer.WriteLine(request.Response ?? ErrorResponse(id, "空响应"));
            }
            catch (FormatException ex)
            {
                writer.WriteLine(ErrorResponse(id, "JSON 解析失败：" + ex.Message));
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] request failed: " + ex);
                writer.WriteLine(ErrorResponse(id, "服务器异常：" + ex.Message));
            }
        }

        // 只在主线程调用：Root_Play.Update 的 Harmony Postfix。
        public static void Pump()
        {
            if (!started)
            {
                return;
            }
            PendingRequest request;
            while (Queue.TryDequeue(out request))
            {
                if (request.Canceled)
                {
                    request.Done.Set();
                    continue;
                }
                try
                {
                    Log.Message("[RimWorldMCP] executing " + request.Tool);
                    string text = CommandExecutor.Execute(request.Tool, request.Args);
                    request.Response = SuccessResponse(request.Id, text);
                }
                catch (UserError ex)
                {
                    request.Response = ErrorResponse(request.Id, ex.Message);
                }
                catch (Exception ex)
                {
                    Log.Error("[RimWorldMCP] command '" + request.Tool + "' failed: " + ex);
                    request.Response = ErrorResponse(request.Id, "执行失败：" + ex.GetType().Name);
                }
                finally
                {
                    request.Done.Set();
                }
            }
        }

        private static string SuccessResponse(string id, string text)
        {
            return "{\"id\":" + Json.Escape(id) + ",\"ok\":true,\"build\":\"" + Build + "\",\"text\":" + Json.Escape(text) + "}";
        }

        private static string ErrorResponse(string id, string message)
        {
            return "{\"id\":" + Json.Escape(id) + ",\"ok\":false,\"build\":\"" + Build + "\",\"error\":" + Json.Escape(message) + "}";
        }
    }
}
