using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;

namespace RavenLink.Tests
{
    public class AuthTests
    {
        static Dictionary<string, string> Headers(params string[] pairs)
        {
            var map = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < pairs.Length; i += 2) map[pairs[i]] = pairs[i + 1];
            return map;
        }

        [TestCase("127.0.0.1:8090", true)]
        [TestCase("localhost:8090", true)]
        [TestCase("LOCALHOST", true)]
        [TestCase("[::1]:8090", true)]
        [TestCase("example.ngrok.app", false)]
        [TestCase("127.0.0.1.evil.com", false)]
        [TestCase("", false)]
        public void RecognizesLoopbackHosts(string host, bool expected)
        {
            Assert.AreEqual(expected, McpAuth.IsLoopbackHost(host));
        }

        [Test]
        public void LocalRequestsNeedNoToken()
        {
            Assert.IsTrue(McpAuth.Check(Headers("host", "127.0.0.1:8090"), string.Empty, "secret").Allowed);
        }

        [Test]
        public void BrowserOriginsAreRefused()
        {
            var verdict = McpAuth.Check(Headers("host", "127.0.0.1:8090", "origin", "https://evil.example"), string.Empty, "secret");
            Assert.IsFalse(verdict.Allowed);
            Assert.AreEqual(403, verdict.Status);
        }

        [Test]
        public void LoopbackOriginsAreAllowed()
        {
            Assert.IsTrue(McpAuth.Check(Headers("host", "localhost:8090", "origin", "http://localhost:6274"), string.Empty, "secret").Allowed);
        }

        [Test]
        public void RemoteRequestsNeedTheToken()
        {
            var remote = Headers("host", "demo.trycloudflare.com");
            Assert.AreEqual(401, McpAuth.Check(remote, string.Empty, "secret").Status);
            Assert.IsTrue(McpAuth.Check(remote, "?token=secret", "secret").Allowed);
            Assert.IsFalse(McpAuth.Check(remote, "?token=wrong", "secret").Allowed);
            remote["authorization"] = "Bearer secret";
            Assert.IsTrue(McpAuth.Check(remote, string.Empty, "secret").Allowed);
        }

        [Test]
        public void ForwardedRequestsAreTreatedAsRemote()
        {
            var forwarded = Headers("host", "127.0.0.1:8090", "x-forwarded-for", "203.0.113.9");
            Assert.IsFalse(McpAuth.Check(forwarded, string.Empty, "secret").Allowed);
        }

        [TestCase("application/json", true)]
        [TestCase("Application/JSON; charset=utf-8", true)]
        [TestCase("text/plain", false)]
        [TestCase("text/plain;charset=UTF-8", false)]
        [TestCase("text/plain; application/json", false)]
        [TestCase("application/x-www-form-urlencoded", false)]
        [TestCase("multipart/form-data; boundary=x", false)]
        [TestCase("", false)]
        public void OnlyJsonCountsAsJson(string contentType, bool expected)
        {
            Assert.AreEqual(expected, McpAuth.IsJsonRequest(Headers("content-type", contentType)));
        }

        [Test]
        public void AMissingContentTypeIsNotJson()
        {
            Assert.IsFalse(McpAuth.IsJsonRequest(Headers("host", "127.0.0.1:8090")));
        }
    }

    public class SettingsThreadingTests
    {
        [Test]
        public void SettingsCanBeReadFromAnotherThread()
        {
            McpSettings.Load();
            var expected = McpSettings.Token;
            string token = null;
            var access = AccessLevel.Full;
            var worker = new System.Threading.Thread(() =>
            {
                token = McpSettings.Token;
                access = McpSettings.Access;
            });
            worker.Start();
            Assert.IsTrue(worker.Join(5000));
            Assert.IsNotEmpty(expected);
            Assert.AreEqual(expected, token);
            Assert.AreEqual(McpSettings.Access, access);
        }

        [Test]
        public void ReadOnlyModeIsVisibleToTheServerThread()
        {
            McpSettings.Load();
            var previous = McpSettings.ReadOnlyMode;
            try
            {
                McpSettings.ReadOnlyMode = true;
                var seen = false;
                var worker = new System.Threading.Thread(() => seen = McpSettings.ReadOnlyMode);
                worker.Start();
                worker.Join(5000);
                Assert.IsTrue(seen);
            }
            finally
            {
                McpSettings.ReadOnlyMode = previous;
            }
        }
    }

    public class ServerTests
    {
        McpServer server;
        int port;

        [SetUp]
        public void SetUp()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            var registry = new ToolRegistry();
            registry.Add(new ToolDefinition { Name = "ping_tool", Description = "p", ReadOnly = true, Handler = a => "pong" });
            server = new McpServer();
            server.Configure(new McpDispatcher(registry, new ImmediateMainThread()), () => "secret");
            Assert.IsTrue(server.Start(port), server.LastError);
        }

        [TearDown]
        public void TearDown()
        {
            server.Stop();
        }

        string Send(string request)
        {
            using (var client = new TcpClient("127.0.0.1", port))
            {
                client.ReceiveTimeout = 5000;
                var stream = client.GetStream();
                var bytes = Encoding.UTF8.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                using (var reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }

        static string Post(string body, string extra = "")
        {
            return "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Type: application/json\r\nConnection: close\r\n" + extra +
                   "Content-Length: " + Encoding.UTF8.GetByteCount(body) + "\r\n\r\n" + body;
        }

        [Test]
        public void SkipsABusyPortAndUsesTheNextOne()
        {
            server.Stop();
            var blocker = new TcpListener(IPAddress.Loopback, 0);
            blocker.Start();
            var busy = ((IPEndPoint)blocker.LocalEndpoint).Port;
            try
            {
                Assert.IsFalse(server.Start(busy));
                Assert.IsTrue(server.StartFirstFree(busy, 10), server.LastError);
                Assert.Greater(server.Port, busy);
                Assert.IsTrue(server.Running);
            }
            finally
            {
                server.Stop();
                blocker.Stop();
            }
        }

        [Test]
        public void AnswersAToolCallOverHttp()
        {
            var response = Send(Post("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"ping_tool\"}}"));
            StringAssert.StartsWith("HTTP/1.1 200", response);
            StringAssert.Contains("pong", response);
        }

        [Test]
        public void NotificationsAnswer202()
        {
            StringAssert.StartsWith("HTTP/1.1 202", Send(Post("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}")));
        }

        [Test]
        public void GetIsNotAllowed()
        {
            StringAssert.StartsWith("HTTP/1.1 405", Send("GET /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n"));
        }

        [Test]
        public void HealthEndpointReportsTheServer()
        {
            var response = Send("GET /health HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");
            StringAssert.StartsWith("HTTP/1.1 200", response);
            StringAssert.Contains(McpInfo.Name, response);
        }

        [Test]
        public void RemoteHostWithoutTokenIsRefused()
        {
            var request = "POST /mcp HTTP/1.1\r\nHost: demo.trycloudflare.com\r\nConnection: close\r\nContent-Length: 2\r\n\r\n{}";
            StringAssert.StartsWith("HTTP/1.1 401", Send(request));
        }

        [TestCase("Content-Type: text/plain;charset=UTF-8\r\n")]
        [TestCase("Content-Type: text/plain\r\n")]
        [TestCase("")]
        public void RequestsAWebPageCanSendWithoutPreflightAreRefused(string contentType)
        {
            var body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"ping_tool\"}}";
            var response = Send("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nOrigin: http://localhost:3000\r\n" + contentType +
                                "Content-Length: " + body.Length + "\r\n\r\n" + body);
            StringAssert.StartsWith("HTTP/1.1 415", response);
            StringAssert.DoesNotContain("pong", response);
        }

        [Test]
        public void ARefusedBodyIsNeverReadAsASecondRequest()
        {
            var hidden = Post("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"ping_tool\"}}");
            var response = Send("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Type: text/plain\r\nContent-Length: " + hidden.Length + "\r\n\r\n" + hidden);
            StringAssert.StartsWith("HTTP/1.1 415", response);
            StringAssert.DoesNotContain("pong", response);
        }

        [Test]
        public void RemoteHostWithTokenIsServed()
        {
            var body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";
            var request = "POST /mcp?token=secret HTTP/1.1\r\nHost: demo.trycloudflare.com\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n" + body;
            StringAssert.StartsWith("HTTP/1.1 200", Send(request));
        }

        [Test]
        public void OversizedBodiesAreRefused()
        {
            var request = "POST /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\nContent-Length: 99999999\r\n\r\n";
            StringAssert.StartsWith("HTTP/1.1 413", Send(request));
        }

        [Test]
        public void ServesSeveralRequestsOnOneConnection()
        {
            using (var client = new TcpClient("127.0.0.1", port))
            {
                client.ReceiveTimeout = 5000;
                var stream = client.GetStream();
                var body = "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";
                var request = Encoding.UTF8.GetBytes("POST /mcp HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Type: application/json\r\nContent-Length: " + body.Length + "\r\n\r\n" + body);
                var buffer = new byte[4096];
                for (var i = 0; i < 3; i++)
                {
                    stream.Write(request, 0, request.Length);
                    var n = stream.Read(buffer, 0, buffer.Length);
                    StringAssert.StartsWith("HTTP/1.1 200", Encoding.UTF8.GetString(buffer, 0, n));
                }
            }
        }
    }
}
