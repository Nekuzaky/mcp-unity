using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public sealed class McpServer
    {
        const int MaxHeaderBytes = 16 * 1024;
        const int MaxBodyBytes = 8 * 1024 * 1024;
        const int MaxRequestsPerConnection = 1000;
        const int IdleSeconds = 30;
        const string Json200 = "application/json";

        public static readonly McpServer Instance = new McpServer();

        sealed class HttpRequest
        {
            public string Method;
            public string Path;
            public string Query;
            public bool KeepAlive;
            public Dictionary<string, string> Headers;
        }

        readonly object gate = new object();
        readonly List<TcpListener> listeners = new List<TcpListener>();
        McpDispatcher dispatcher;
        Func<string> tokenSource = () => string.Empty;
        volatile bool running;

        public bool Running => running;
        public int Port { get; private set; }
        public DateTime StartedAt { get; private set; }
        public string LastError { get; private set; }
        public string Project { get; set; } = string.Empty;
        public string ProjectId { get; set; } = string.Empty;
        public ClientBook Clients { get; } = new ClientBook();
        public int RequestCount;

        public static ToolRegistry Registry { get; private set; }

        public static ToolRegistry EnsureRegistry()
        {
            return Registry ?? (Registry = ToolRegistry.Discover());
        }

        public void Configure(McpDispatcher newDispatcher, Func<string> token)
        {
            Debug.Assert(newDispatcher != null, "the server needs a dispatcher");
            Debug.Assert(token != null, "the server needs a token source");
            dispatcher = newDispatcher;
            tokenSource = token;
        }

        public bool Start(int port)
        {
            Debug.Assert(port > 0 && port <= 65535, "port out of range");
            lock (gate)
            {
                if (running) return true;
                LastError = null;
                listeners.Clear();
                if (!StartLoopback(port)) return false;
                TryStartIPv6(port);
                Port = port;
                StartedAt = DateTime.Now;
                running = true;
                SpawnAcceptors();
                Debug.Assert(listeners.Count >= 1, "at least the IPv4 listener runs");
                return true;
            }
        }

        bool StartLoopback(int port)
        {
            Debug.Assert(port > 0 && port <= 65535, "port out of range");
            Debug.Assert(listeners != null, "the listener list exists");
            try
            {
                var v4 = new TcpListener(IPAddress.Loopback, port);
                v4.Start();
                listeners.Add(v4);
                return true;
            }
            catch (Exception e)
            {
                LastError = "Cannot listen on 127.0.0.1:" + port + " (" + FirstLine(e.Message) + ")";
                McpLog.Expected("IPv4 listener", e);
                return false;
            }
        }

        internal static string FirstLine(string text)
        {
            var end = 0;
            while (end < text.Length && !char.IsControl(text[end])) end++;
            return text.Substring(0, end).Trim();
        }

        void TryStartIPv6(int port)
        {
            Debug.Assert(port > 0 && port <= 65535, "port out of range");
            Debug.Assert(listeners != null, "the listener list exists");
            if (!Socket.OSSupportsIPv6) return;
            try
            {
                var v6 = new TcpListener(IPAddress.IPv6Loopback, port);
                v6.Start();
                listeners.Add(v6);
            }
            catch (Exception e)
            {
                McpLog.Expected("IPv6 listener", e);
            }
        }

        void SpawnAcceptors()
        {
            Debug.Assert(running, "acceptors start after the server is marked running");
            foreach (var l in listeners)
            {
                var listener = l;
                var thread = new Thread(() => AcceptLoop(listener)) { IsBackground = true, Name = "RavenLink accept" };
                thread.Start();
            }
        }

        public bool StartFirstFree(int preferred, int attempts)
        {
            Debug.Assert(attempts > 0, "at least one attempt");
            Debug.Assert(preferred > 0, "a preferred port is required");
            for (var i = 0; i < attempts && preferred + i <= 65535; i++)
                if (Start(preferred + i)) return true;
            return false;
        }

        public void Stop()
        {
            Debug.Assert(listeners != null, "the listener list exists");
            Debug.Assert(gate != null, "the server lock exists");
            lock (gate)
            {
                running = false;
                foreach (var l in listeners)
                {
                    try { l.Stop(); }
                    catch (Exception e) { McpLog.Expected("listener stop", e); }
                }
                listeners.Clear();
            }
        }

        void AcceptLoop(TcpListener listener)
        {
            Debug.Assert(listeners.Count <= 2, "at most an IPv4 and an IPv6 listener");
            Debug.Assert(listener != null, "an acceptor needs a listener");
            while (running)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception e)
                {
                    McpLog.Expected("accept", e);
                    return;
                }
                ThreadPool.QueueUserWorkItem(_ => Serve(client));
            }
        }

        void Serve(TcpClient client)
        {
            Debug.Assert(dispatcher != null, "the server is configured before it serves");
            Debug.Assert(client != null, "a connection needs a client");
            using (client)
            {
                try
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = IdleSeconds * 1000;
                    client.SendTimeout = 15000;
                    var stream = client.GetStream();
                    var buffer = new List<byte>(1024);
                    for (var served = 0; served < MaxRequestsPerConnection && running; served++)
                        if (!ServeOne(stream, buffer)) break;
                }
                catch (Exception e)
                {
                    McpLog.Expected("connection", e);
                }
            }
        }

        bool ServeOne(NetworkStream stream, List<byte> carry)
        {
            Debug.Assert(carry != null, "a request needs the read buffer");
            Debug.Assert(stream != null, "a request needs a stream");
            var head = ReadHead(stream, carry);
            if (head == null) return false;
            var request = ParseRequest(head);
            if (request == null)
            {
                Reply(stream, 400, "Bad Request", null, false);
                return false;
            }
            if (!Authorize(stream, request)) return false;
            return Route(stream, request, carry);
        }

        static HttpRequest ParseRequest(string head)
        {
            Debug.Assert(head.Length <= MaxHeaderBytes, "the head is bounded");
            Debug.Assert(head != null, "a head is required");
            var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var parts = lines[0].Split(' ');
            if (parts.Length < 3) return null;

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 1; i < lines.Length; i++)
            {
                var colon = lines[i].IndexOf(':');
                if (colon > 0) headers[lines[i].Substring(0, colon).Trim().ToLowerInvariant()] = lines[i].Substring(colon + 1).Trim();
            }

            var target = parts[1];
            var q = target.IndexOf('?');
            return new HttpRequest
            {
                Method = parts[0].ToUpperInvariant(),
                Path = q >= 0 ? target.Substring(0, q) : target,
                Query = q >= 0 ? target.Substring(q) : string.Empty,
                Headers = headers,
                KeepAlive = !(headers.TryGetValue("connection", out var connection) && connection.Equals("close", StringComparison.OrdinalIgnoreCase))
            };
        }

        bool Authorize(NetworkStream stream, HttpRequest request)
        {
            Debug.Assert(request != null, "authorization needs a request");
            var verdict = McpAuth.Check(request.Headers, request.Query, tokenSource());
            if (verdict.Allowed) return true;
            Reply(stream, verdict.Status, ErrorBody(verdict.Message), Json200, false);
            return false;
        }

        bool Route(NetworkStream stream, HttpRequest request, List<byte> carry)
        {
            Debug.Assert(stream != null && carry != null, "routing needs a stream and a buffer");
            Debug.Assert(request.Method != null, "a request has a method");
            if (request.Path == "/health" && request.Method == "GET") return Health(stream, request);
            if (request.Path != "/mcp" && request.Path != "/")
            {
                Reply(stream, 404, ErrorBody("Use /mcp"), Json200, false);
                return false;
            }
            if (request.Method == "DELETE")
            {
                Reply(stream, 200, string.Empty, null, request.KeepAlive);
                return request.KeepAlive;
            }
            if (request.Method == "POST") return Post(stream, request, carry);
            Reply(stream, 405, ErrorBody("This server answers POST requests on /mcp."), Json200, false, "Allow: POST, DELETE");
            return false;
        }

        bool Health(NetworkStream stream, HttpRequest request)
        {
            Debug.Assert(stream != null, "health needs a stream");
            Debug.Assert(dispatcher != null, "health needs the dispatcher");
            var info = new Dictionary<string, object>
            {
                { "name", McpInfo.Name },
                { "version", McpInfo.Version },
                { "project", Project },
                { "project_id", ProjectId },
                { "tools", dispatcher.ToolCount },
                { "ignored_errors", McpLog.IgnoredCount }
            };
            Reply(stream, 200, Json.Serialize(info), Json200, request.KeepAlive);
            return request.KeepAlive;
        }

        bool Post(NetworkStream stream, HttpRequest request, List<byte> carry)
        {
            Debug.Assert(stream != null && request != null, "a post needs a stream and a request");
            Debug.Assert(carry != null, "a post needs the read buffer");
            if (request.Headers.TryGetValue("transfer-encoding", out var encoding) && encoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Reply(stream, 411, ErrorBody("Content-Length required."), Json200, false);
                return false;
            }
            if (!request.Headers.TryGetValue("content-length", out var lengthText) || !int.TryParse(lengthText, out var length) || length < 0 || length > MaxBodyBytes)
            {
                Reply(stream, 413, ErrorBody("Invalid or oversized body."), Json200, false);
                return false;
            }
            if (request.Headers.TryGetValue("expect", out var expect) && expect.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                stream.Write(cont, 0, cont.Length);
            }
            var body = ReadBody(stream, carry, length);
            if (body == null) return false;
            if (McpAuth.IsJsonRequest(request.Headers)) return Dispatch(stream, request, body);
            Reply(stream, 415, ErrorBody("Send Content-Type: application/json."), Json200, false);
            return false;
        }

        bool Dispatch(NetworkStream stream, HttpRequest request, byte[] body)
        {
            Debug.Assert(request != null && stream != null, "dispatch needs a request and a stream");
            Debug.Assert(body != null, "dispatch needs a body");
            if (!SameProject(stream, request)) return request.KeepAlive;
            Interlocked.Increment(ref RequestCount);
            string reply;
            var exchange = new Exchange();
            try { reply = dispatcher.Handle(Encoding.UTF8.GetString(body), exchange); }
            catch (Exception e)
            {
                McpLog.Warn("dispatch", e);
                Reply(stream, 500, ErrorBody(e.Message), Json200, false);
                return false;
            }
            var session = Track(request, exchange);
            if (reply == null) Reply(stream, 202, string.Empty, null, request.KeepAlive);
            else Reply(stream, 200, reply, Json200, request.KeepAlive, session);
            return request.KeepAlive;
        }

        bool SameProject(NetworkStream stream, HttpRequest request)
        {
            Debug.Assert(stream != null && request != null, "a project check needs a request");
            Debug.Assert(ProjectId != null, "the project id is never null");
            var wanted = McpAuth.QueryValue(request.Query, "project");
            if (wanted == null || ProjectId.Length == 0 || string.Equals(wanted, ProjectId, StringComparison.OrdinalIgnoreCase)) return true;
            var message = "This config belongs to another Unity project. The Editor on this port has '" + Project + "' open. " +
                          "Open the project the config belongs to, or press Connect in the RavenLink window of this one.";
            var error = new Dictionary<string, object> { { "code", -32001 }, { "message", message } };
            var payload = new Dictionary<string, object> { { "jsonrpc", "2.0" }, { "id", null }, { "error", error } };
            Reply(stream, 409, Json.Serialize(payload), Json200, request.KeepAlive);
            return false;
        }

        string Track(HttpRequest request, Exchange exchange)
        {
            Debug.Assert(request != null && exchange != null, "tracking needs a request");
            Debug.Assert(Clients != null, "the client book exists");
            if (!string.IsNullOrEmpty(exchange.Client)) return "Mcp-Session-Id: " + Clients.Open(exchange.Client, DateTime.UtcNow);
            request.Headers.TryGetValue("mcp-session-id", out var id);
            request.Headers.TryGetValue("user-agent", out var agent);
            Clients.Touch(id, agent, DateTime.UtcNow);
            return null;
        }

        static string ErrorBody(string message)
        {
            return Json.Serialize(new Dictionary<string, object> { { "error", message } });
        }

        static string ReadHead(NetworkStream stream, List<byte> carry)
        {
            Debug.Assert(MaxHeaderBytes >= 4096, "the header limit fits a read chunk");
            Debug.Assert(stream != null && carry != null, "reading needs a stream and a buffer");
            var chunk = new byte[4096];
            while (carry.Count <= MaxHeaderBytes)
            {
                var end = IndexOfHeaderEnd(carry);
                if (end >= 0)
                {
                    var head = Encoding.ASCII.GetString(carry.GetRange(0, end).ToArray());
                    carry.RemoveRange(0, end + 4);
                    return head;
                }
                int n;
                try { n = stream.Read(chunk, 0, chunk.Length); }
                catch (IOException e)
                {
                    McpLog.Expected("read head", e);
                    return null;
                }
                if (n <= 0) return null;
                for (var i = 0; i < n; i++) carry.Add(chunk[i]);
            }
            return null;
        }

        static int IndexOfHeaderEnd(List<byte> data)
        {
            Debug.Assert(data != null, "a buffer is required");
            for (var i = 0; i + 3 < data.Count; i++)
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10) return i;
            return -1;
        }

        static byte[] ReadBody(NetworkStream stream, List<byte> carry, int length)
        {
            Debug.Assert(stream != null && carry != null, "reading a body needs a stream and a buffer");
            Debug.Assert(length >= 0 && length <= MaxBodyBytes, "length was validated");
            var body = new byte[length];
            var have = Math.Min(length, carry.Count);
            if (have > 0)
            {
                carry.CopyTo(0, body, 0, have);
                carry.RemoveRange(0, have);
            }
            for (var reads = 0; have < length && reads <= length; reads++)
            {
                int n;
                try { n = stream.Read(body, have, length - have); }
                catch (IOException e)
                {
                    McpLog.Expected("read body", e);
                    return null;
                }
                if (n <= 0) return null;
                have += n;
            }
            return have == length ? body : null;
        }

        static void Reply(NetworkStream stream, int status, string body, string contentType, bool keepAlive, string extraHeader = null)
        {
            Debug.Assert(stream != null, "a reply needs a stream");
            Debug.Assert(status >= 100 && status < 600, "status out of range");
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
            Debug.Assert(status < 600, "status out of range");
            Debug.Assert(status >= 100, "status out of range");
            switch (status)
            {
                case 200: return "OK";
                case 202: return "Accepted";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 409: return "Conflict";
                case 411: return "Length Required";
                case 413: return "Payload Too Large";
                case 415: return "Unsupported Media Type";
                default: return "Error";
            }
        }
    }
}
