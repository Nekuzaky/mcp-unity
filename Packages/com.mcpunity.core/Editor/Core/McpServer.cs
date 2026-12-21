using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public sealed class McpServer
    {
        const int MaxHeaderBytes = 16 * 1024;
        const int MaxBodyBytes = 8 * 1024 * 1024;
        const int IdleSeconds = 30;

        public static readonly McpServer Instance = new McpServer();

        readonly object gate = new object();
        readonly List<TcpListener> listeners = new List<TcpListener>();
        McpDispatcher dispatcher;
        Func<string> tokenSource = () => string.Empty;
        volatile bool running;

        public bool Running => running;
        public int Port { get; private set; }
        public DateTime StartedAt { get; private set; }
        public string LastError { get; private set; }
        public int RequestCount;

        public static ToolRegistry Registry { get; private set; }

        public static ToolRegistry EnsureRegistry()
        {
            return Registry ?? (Registry = ToolRegistry.Discover());
        }

        public void Configure(McpDispatcher newDispatcher, Func<string> token)
        {
            dispatcher = newDispatcher;
            tokenSource = token;
        }

        public bool Start(int port)
        {
            lock (gate)
            {
                if (running) return true;
                LastError = null;
                listeners.Clear();
                try
                {
                    var v4 = new TcpListener(IPAddress.Loopback, port);
                    v4.Start();
                    listeners.Add(v4);
                }
                catch (Exception e)
                {
                    LastError = "Cannot listen on 127.0.0.1:" + port + " (" + e.Message + ")";
                    return false;
                }
                try
                {
                    if (Socket.OSSupportsIPv6)
                    {
                        var v6 = new TcpListener(IPAddress.IPv6Loopback, port);
                        v6.Start();
                        listeners.Add(v6);
                    }
                }
                catch (Exception) { }

                Port = port;
                StartedAt = DateTime.Now;
                running = true;
                foreach (var l in listeners)
                {
                    var listener = l;
                    var thread = new Thread(() => AcceptLoop(listener)) { IsBackground = true, Name = "MCP Unity accept" };
                    thread.Start();
                }
                return true;
            }
        }

        public void Stop()
        {
            lock (gate)
            {
                running = false;
                foreach (var l in listeners)
                {
                    try { l.Stop(); } catch (Exception) { }
                }
                listeners.Clear();
            }
        }

        void AcceptLoop(TcpListener listener)
        {
            while (running)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(_ => Serve(client));
            }
        }

        void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = IdleSeconds * 1000;
                    client.SendTimeout = 15000;
                    var stream = client.GetStream();
                    var buffer = new List<byte>(1024);
                    while (running && ServeOne(stream, buffer)) { }
                }
                catch (Exception) { }
            }
        }

        bool ServeOne(NetworkStream stream, List<byte> carry)
        {
            var head = ReadHead(stream, carry);
            if (head == null) return false;

            var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var request = lines[0].Split(' ');
            if (request.Length < 3) { Reply(stream, 400, "Bad Request", null, false); return false; }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 1; i < lines.Length; i++)
            {
                var colon = lines[i].IndexOf(':');
                if (colon > 0) headers[lines[i].Substring(0, colon).Trim().ToLowerInvariant()] = lines[i].Substring(colon + 1).Trim();
            }

            var method = request[0].ToUpperInvariant();
            var target = request[1];
            var qIndex = target.IndexOf('?');
            var path = qIndex >= 0 ? target.Substring(0, qIndex) : target;
            var query = qIndex >= 0 ? target.Substring(qIndex) : string.Empty;
            var keepAlive = !(headers.TryGetValue("connection", out var conn) && conn.Equals("close", StringComparison.OrdinalIgnoreCase));

            var verdict = McpAuth.Check(headers, query, tokenSource());
            if (!verdict.Allowed)
            {
                Reply(stream, verdict.Status, Json.Serialize(new Dictionary<string, object> { { "error", verdict.Message } }), "application/json", false);
                return false;
            }

            if (path == "/health" && method == "GET")
            {
                var info = new Dictionary<string, object>
                {
                    { "name", McpInfo.Name },
                    { "version", McpInfo.Version },
                    { "tools", dispatcher.ToolCount }
                };
                Reply(stream, 200, Json.Serialize(info), "application/json", keepAlive);
                return keepAlive;
            }

            if (path != "/mcp" && path != "/")
            {
                Reply(stream, 404, "{\"error\":\"Use /mcp\"}", "application/json", false);
                return false;
            }

            if (method == "DELETE") { Reply(stream, 200, string.Empty, null, keepAlive); return keepAlive; }
            if (method != "POST")
            {
                Reply(stream, 405, "{\"error\":\"This server answers POST requests on /mcp.\"}", "application/json", false, "Allow: POST, DELETE");
                return false;
            }

            if (headers.TryGetValue("transfer-encoding", out var te) && te.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Reply(stream, 411, "{\"error\":\"Content-Length required.\"}", "application/json", false);
                return false;
            }

            if (!headers.TryGetValue("content-length", out var lengthText) || !int.TryParse(lengthText, out var length) || length < 0 || length > MaxBodyBytes)
            {
                Reply(stream, 413, "{\"error\":\"Invalid or oversized body.\"}", "application/json", false);
                return false;
            }

            if (headers.TryGetValue("expect", out var expect) && expect.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                stream.Write(cont, 0, cont.Length);
            }

            var body = ReadBody(stream, carry, length);
            if (body == null) return false;

            Interlocked.Increment(ref RequestCount);
            string reply;
            try { reply = dispatcher.Handle(Encoding.UTF8.GetString(body)); }
            catch (Exception e)
            {
                Reply(stream, 500, Json.Serialize(new Dictionary<string, object> { { "error", e.Message } }), "application/json", false);
                return false;
            }

            if (reply == null) Reply(stream, 202, string.Empty, null, keepAlive);
            else Reply(stream, 200, reply, "application/json", keepAlive);
            return keepAlive;
        }

        static string ReadHead(NetworkStream stream, List<byte> carry)
        {
            var chunk = new byte[4096];
            while (true)
            {
                var end = IndexOfHeaderEnd(carry);
                if (end >= 0)
                {
                    var head = Encoding.ASCII.GetString(carry.GetRange(0, end).ToArray());
                    carry.RemoveRange(0, end + 4);
                    return head;
                }
                if (carry.Count > MaxHeaderBytes) return null;
                int n;
                try { n = stream.Read(chunk, 0, chunk.Length); }
                catch (IOException) { return null; }
                if (n <= 0) return null;
                for (var i = 0; i < n; i++) carry.Add(chunk[i]);
            }
        }

        static int IndexOfHeaderEnd(List<byte> data)
        {
            for (var i = 0; i + 3 < data.Count; i++)
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10) return i;
            return -1;
        }

        static byte[] ReadBody(NetworkStream stream, List<byte> carry, int length)
        {
            var body = new byte[length];
            var have = Math.Min(length, carry.Count);
            if (have > 0)
            {
                carry.CopyTo(0, body, 0, have);
                carry.RemoveRange(0, have);
            }
            while (have < length)
            {
                int n;
                try { n = stream.Read(body, have, length - have); }
                catch (IOException) { return null; }
                if (n <= 0) return null;
                have += n;
            }
            return body;
        }

        static void Reply(NetworkStream stream, int status, string body, string contentType, bool keepAlive, string extraHeader = null)
        {
            var payload = Encoding.UTF8.GetBytes(body ?? string.Empty);
            var sb = new StringBuilder();
            sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(Reason(status)).Append("\r\n");
            if (contentType != null && payload.Length > 0) sb.Append("Content-Type: ").Append(contentType).Append("; charset=utf-8\r\n");
            sb.Append("Content-Length: ").Append(payload.Length).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            if (extraHeader != null) sb.Append(extraHeader).Append("\r\n");
            sb.Append("Connection: ").Append(keepAlive ? "keep-alive" : "close").Append("\r\n\r\n");
            var head = Encoding.ASCII.GetBytes(sb.ToString());
            var message = new byte[head.Length + payload.Length];
            Buffer.BlockCopy(head, 0, message, 0, head.Length);
            Buffer.BlockCopy(payload, 0, message, head.Length, payload.Length);
            stream.Write(message, 0, message.Length);
            stream.Flush();
        }

        static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 202: return "Accepted";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 411: return "Length Required";
                case 413: return "Payload Too Large";
                default: return "Error";
            }
        }
    }
}
