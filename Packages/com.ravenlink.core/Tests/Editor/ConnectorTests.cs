using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;

namespace RavenLink.Tests
{
    static class Sample
    {
        public const string Url = "http://127.0.0.1:8090/mcp?project=0a1b2c3d";
        public const string Other = "http://127.0.0.1:9000/mcp";

        public static string Folder()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ravenlink-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public class ClientSetupTests
    {
        SetupPlaces places;
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Sample.Folder();
            places = new SetupPlaces
            {
                ProjectRoot = Path.Combine(root, "project"),
                ProjectName = "My Game",
                ProjectId = "0a1b2c3d",
                Home = root,
                CodexHome = Path.Combine(root, ".codex"),
                LocalData = root,
                AppData = root,
                Programs = root,
                BridgeFile = Path.Combine(root, "bridge.mjs")
            };
            Directory.CreateDirectory(places.ProjectRoot);
            File.WriteAllText(places.BridgeFile, "export const bridge = 1;\n");
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        [TestCase(ClientKind.ClaudeCode)]
        [TestCase(ClientKind.ClaudeDesktop)]
        [TestCase(ClientKind.ChatGpt)]
        [TestCase(ClientKind.Cursor)]
        [TestCase(ClientKind.VsCode)]
        public void AWrittenConfigReadsBackAsCurrent(ClientKind kind)
        {
            Assert.AreEqual(SetupState.Missing, ClientSetup.Inspect(kind, places, Sample.Url));
            ClientSetup.Write(kind, places, Sample.Url, false);
            Assert.AreEqual(SetupState.Current, ClientSetup.Inspect(kind, places, Sample.Url));
        }

        [TestCase(ClientKind.ClaudeCode)]
        [TestCase(ClientKind.ClaudeDesktop)]
        [TestCase(ClientKind.ChatGpt)]
        [TestCase(ClientKind.Cursor)]
        [TestCase(ClientKind.VsCode)]
        public void AnotherAddressIsOnlyReplacedOnRequest(ClientKind kind)
        {
            ClientSetup.Write(kind, places, Sample.Other, false);
            Assert.AreEqual(SetupState.Outdated, ClientSetup.Inspect(kind, places, Sample.Url));
            Assert.Throws<SetupException>(() => ClientSetup.Write(kind, places, Sample.Url, false));
            ClientSetup.Write(kind, places, Sample.Url, true);
            Assert.AreEqual(SetupState.Current, ClientSetup.Inspect(kind, places, Sample.Url));
        }

        [Test]
        public void OtherServersAndKeysSurviveTheMerge()
        {
            var file = ClientSetup.FileFor(ClientKind.ClaudeCode, places);
            File.WriteAllText(file, "{\"mcpServers\":{\"other\":{\"command\":\"x\",\"args\":[\"{\",\",\"]}},\"extra\":true}");
            ClientSetup.Write(ClientKind.ClaudeCode, places, Sample.Url, false);
            var saved = (Dictionary<string, object>)Json.Parse(File.ReadAllText(file));
            var servers = (Dictionary<string, object>)saved["mcpServers"];
            var args = (List<object>)((Dictionary<string, object>)servers["other"])["args"];
            Assert.AreEqual(",", args[1]);
            Assert.IsTrue(servers.ContainsKey("unity"));
            Assert.AreEqual(true, saved["extra"]);
        }

        [Test]
        public void ExtraKeysOfAnExistingEntryAreKept()
        {
            var merged = ClientSetup.MergeJson("{\"mcpServers\":{\"unity\":{\"url\":\"http://old\",\"headers\":{\"a\":\"b\"}}}}", "mcpServers", ClientSetup.Entry(ClientKind.ClaudeCode, Sample.Url));
            StringAssert.Contains("headers", merged);
            Assert.AreEqual(SetupState.Current, ClientSetup.InspectJson(merged, "mcpServers", Sample.Url));
        }

        [Test]
        public void AStdioEntryIsReplaced()
        {
            var merged = ClientSetup.MergeJson("{\"mcpServers\":{\"unity\":{\"command\":\"node\"}}}", "mcpServers", ClientSetup.Entry(ClientKind.ClaudeCode, Sample.Url));
            StringAssert.DoesNotContain("command", merged);
        }

        [TestCase("[]")]
        [TestCase("{ // a comment\n}")]
        [TestCase("{\"mcpServers\":[]}")]
        [TestCase("{\"mcpServers\":{\"unity\":\"text\"}}")]
        public void AFileRavenLinkCannotReadIsLeftAlone(string content)
        {
            var file = ClientSetup.FileFor(ClientKind.ClaudeCode, places);
            File.WriteAllText(file, content);
            Assert.AreEqual(SetupState.Unreadable, ClientSetup.Inspect(ClientKind.ClaudeCode, places, Sample.Url));
            Assert.Throws<SetupException>(() => ClientSetup.Write(ClientKind.ClaudeCode, places, Sample.Url, true));
            Assert.AreEqual(content, File.ReadAllText(file));
        }

        [Test]
        public void CursorEntriesHaveNoType()
        {
            Assert.IsFalse(ClientSetup.Entry(ClientKind.Cursor, Sample.Url).ContainsKey("type"));
            Assert.AreEqual("http", ClientSetup.Entry(ClientKind.VsCode, Sample.Url)["type"]);
        }

        [Test]
        public void TheCodexFileKeepsACopyOfWhatWasThere()
        {
            var file = ClientSetup.FileFor(ClientKind.ChatGpt, places);
            Directory.CreateDirectory(places.CodexHome);
            File.WriteAllText(file, "model = \"x\"\n");
            ClientSetup.Write(ClientKind.ChatGpt, places, Sample.Url, false);
            Assert.AreEqual("model = \"x\"\n", File.ReadAllText(file + ".ravenlink.bak"));
            StringAssert.StartsWith("model = \"x\"", File.ReadAllText(file));
        }
    }

    public class CodexConfigTests
    {
        [Test]
        public void AppendsATableAfterWhatIsThere()
        {
            var text = CodexConfig.Upsert("model = \"x\"\n\n[mcp_servers.other]\ncommand = \"y\"\n", Sample.Url);
            StringAssert.Contains("command = \"y\"", text);
            StringAssert.EndsWith("\n\n[mcp_servers.unity]\nurl = \"" + Sample.Url + "\"\n", text);
            Assert.AreEqual(SetupState.Current, CodexConfig.Inspect(text, Sample.Url));
        }

        [Test]
        public void OnlyTheAddressLineChanges()
        {
            var text = CodexConfig.Upsert("[mcp_servers.unity]\n# mine\nurl = \"http://old\"\ntool_timeout_sec = 90\n\n[other]\na = 1\n", Sample.Url);
            Assert.AreEqual("[mcp_servers.unity]\n# mine\nurl = \"" + Sample.Url + "\"\ntool_timeout_sec = 90\n\n[other]\na = 1\n", text);
        }

        [Test]
        public void AStdioTableIsRewritten()
        {
            var text = CodexConfig.Upsert("[mcp_servers.unity]\ncommand = \"node\"\nargs = [\n  \"a.mjs\",\n]\n[other]\na = 1\n", Sample.Url);
            StringAssert.DoesNotContain("command", text);
            StringAssert.DoesNotContain("a.mjs", text);
            StringAssert.Contains("[other]\na = 1", text);
            Assert.AreEqual(SetupState.Current, CodexConfig.Inspect(text, Sample.Url));
        }

        [Test]
        public void WindowsLineEndingsStay()
        {
            var text = CodexConfig.Upsert("a = 1\r\n", Sample.Url);
            Assert.AreEqual("a = 1\r\n\r\n[mcp_servers.unity]\r\nurl = \"" + Sample.Url + "\"\r\n", text);
        }

        [Test]
        public void ATableWrittenInsideATextBlockIsNotATable()
        {
            var text = "notes = \"\"\"\n[mcp_servers.unity]\nurl = \"http://old\"\n\"\"\"\n";
            Assert.AreEqual(SetupState.Missing, CodexConfig.Inspect(text, Sample.Url));
        }

        [Test]
        public void QuotedNamesAreRecognised()
        {
            Assert.AreEqual(SetupState.Current, CodexConfig.Inspect("[mcp_servers.\"unity\"]\nurl = '" + Sample.Url + "'\n", Sample.Url));
        }

        [TestCase("mcp_servers = { unity = { url = \"x\" } }")]
        [TestCase("mcp_servers.unity.url = \"x\"")]
        [TestCase("[mcp_servers]\nunity.url = \"x\"")]
        [TestCase("[mcp_servers]\nunity = { url = \"x\" }")]
        [TestCase("[[mcp_servers.unity]]\nurl = \"x\"")]
        [TestCase("[mcp_servers.unity.env]\nA = \"b\"")]
        public void FormsItCannotEditAreRefused(string text)
        {
            Assert.AreEqual(SetupState.Unreadable, CodexConfig.Inspect(text, Sample.Url));
            Assert.Throws<SetupException>(() => CodexConfig.Upsert(text, Sample.Url));
        }
    }

    public class DesktopBundleTests
    {
        string root;

        [SetUp]
        public void SetUp()
        {
            root = Sample.Folder();
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        [Test]
        public void TheBundleCarriesTheBridgeAndTheAddress()
        {
            var bridge = Path.Combine(root, "bridge.mjs");
            var file = Path.Combine(root, "unity.mcpb");
            File.WriteAllText(bridge, "export const bridge = 1;\n");
            DesktopBundle.Write(file, bridge, DesktopBundle.Manifest("My Game", "0a1b2c3d", Sample.Url));
            Assert.AreEqual(Sample.Url, DesktopBundle.UrlOf(file));
            using (var zip = new ZipArchive(File.OpenRead(file), ZipArchiveMode.Read))
            using (var reader = new StreamReader(zip.GetEntry(DesktopBundle.EntryPoint).Open()))
                Assert.AreEqual(File.ReadAllText(bridge), reader.ReadToEnd());
        }

        [Test]
        public void TheManifestNamesTheProject()
        {
            var manifest = (Dictionary<string, object>)Json.Parse(DesktopBundle.Manifest("My Game", "0a1b2c3d", Sample.Url));
            Assert.AreEqual("0.3", manifest["manifest_version"]);
            Assert.AreEqual("ravenlink-0a1b2c3d", manifest["name"]);
            Assert.AreEqual("Unity: My Game", manifest["display_name"]);
            Assert.AreEqual(McpInfo.Version, manifest["version"]);
        }

        [Test]
        public void AMissingBridgeIsReported()
        {
            Assert.Throws<SetupException>(() => DesktopBundle.Write(Path.Combine(root, "unity.mcpb"), null, "{}"));
        }

        [Test]
        public void PrettyPrintingChangesNoValue()
        {
            var compact = "{\"a\":\"x{y},[z]:\\\"q\\\"\",\"b\":[1,{}],\"c\":{},\"d\":\"\\\\\"}";
            var pretty = Json.Pretty(compact);
            StringAssert.Contains("\n", pretty);
            Assert.AreEqual(Json.Serialize(Json.Parse(compact)), Json.Serialize(Json.Parse(pretty)));
        }
    }

    public class ServerMessageTests
    {
        [TestCase("Address already in use.", "Address already in use.")]
        [TestCase("Address already in use.\r\n", "Address already in use.")]
        [TestCase("Address already in use.\r\n\0\0\0", "Address already in use.")]
        [TestCase("", "")]
        public void AnErrorMessageStopsAtTheFirstControlCharacter(string raw, string clean)
        {
            Assert.AreEqual(clean, McpServer.FirstLine(raw));
        }
    }

    public class ClientBookTests
    {
        static readonly DateTime Noon = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [TestCase("claude-code", ClientKind.ClaudeCode)]
        [TestCase("claude-ai", ClientKind.ClaudeDesktop)]
        [TestCase("cursor-vscode", ClientKind.Cursor)]
        [TestCase("Visual Studio Code", ClientKind.VsCode)]
        [TestCase("codex-mcp-client", ClientKind.ChatGpt)]
        [TestCase("ravenlink-bridge claude-ai", ClientKind.ClaudeDesktop)]
        [TestCase("inspector", ClientKind.Other)]
        public void ClientsAreRecognisedByName(string name, ClientKind expected)
        {
            Assert.AreEqual(expected, ClientBook.KindOf(name));
        }

        [Test]
        public void TheBookSurvivesAReload()
        {
            var book = new ClientBook();
            book.Open("claude-code", Noon);
            var copy = new ClientBook();
            copy.Import(book.Export());
            Assert.AreEqual(Noon, copy.LastSeen(ClientKind.ClaudeCode));
            Assert.AreEqual(ClientKind.ClaudeCode, copy.MostRecent());
        }

        [Test]
        public void ADamagedSaveIsIgnored()
        {
            var book = new ClientBook();
            book.Import("{");
            Assert.IsNull(book.LastSeen(ClientKind.ClaudeCode));
        }
    }

    public class ProjectGuardTests
    {
        const string Ping = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"ping\"}";
        McpServer server;
        int port;

        [SetUp]
        public void SetUp()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            server = new McpServer { Project = "My Game", ProjectId = "0a1b2c3d" };
            server.Configure(new McpDispatcher(new ToolRegistry(), new ImmediateMainThread()), () => "secret");
            Assert.IsTrue(server.Start(port), server.LastError);
        }

        [TearDown]
        public void TearDown()
        {
            server.Stop();
        }

        string Post(string path, string body, string extra = "")
        {
            using (var client = new TcpClient("127.0.0.1", port))
            {
                client.ReceiveTimeout = 5000;
                var stream = client.GetStream();
                var request = "POST " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\nContent-Type: application/json\r\nConnection: close\r\n" + extra +
                              "Content-Length: " + Encoding.UTF8.GetByteCount(body) + "\r\n\r\n" + body;
                var bytes = Encoding.UTF8.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                using (var reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }

        [TestCase("/mcp?project=0a1b2c3d", "HTTP/1.1 200")]
        [TestCase("/mcp", "HTTP/1.1 200")]
        [TestCase("/mcp?project=ffffffff", "HTTP/1.1 409")]
        public void OnlyAConfigOfThisProjectIsServed(string path, string status)
        {
            StringAssert.StartsWith(status, Post(path, Ping));
        }

        [Test]
        public void TheRefusalSaysWhichProjectIsOpen()
        {
            var response = Post("/mcp?project=ffffffff", Ping);
            StringAssert.Contains("My Game", response);
            StringAssert.Contains("-32001", response);
        }

        [Test]
        public void InitializeOpensASessionThatLaterCallsKeepAlive()
        {
            var opened = Post("/mcp", "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"claude-code\",\"version\":\"1\"}}}");
            var match = Regex.Match(opened, "Mcp-Session-Id: ([0-9a-f]{32})");
            Assert.IsTrue(match.Success, opened);
            var first = server.Clients.LastSeen(ClientKind.ClaudeCode);
            Assert.IsNotNull(first);
            Thread.Sleep(40);
            Post("/mcp", Ping, "Mcp-Session-Id: " + match.Groups[1].Value + "\r\n");
            Assert.Greater(server.Clients.LastSeen(ClientKind.ClaudeCode).Value, first.Value);
        }

        [Test]
        public void TheBridgeIsRecognisedByItsUserAgent()
        {
            Post("/mcp", Ping, "User-Agent: ravenlink-bridge claude-ai\r\n");
            Assert.IsNotNull(server.Clients.LastSeen(ClientKind.ClaudeDesktop));
        }
    }

    public class WindowTests
    {
        [Test]
        public void EveryPageBuildsAndRefreshes()
        {
            McpSettings.Load();
            var state = new WindowState();
            var connections = new Connections();
            var pages = new RavenView[]
            {
                new HeaderBar(), new DashboardPage(connections), new ConnectPage(connections, state),
                new ToolsPage(state), new ActivityPage(state), new GraphicsPage(), new OverlayPanel()
            };
            foreach (var page in pages)
            {
                page.Refresh();
                page.Refresh();
                Assert.Greater(page.childCount, 0, page.GetType().Name);
            }
            StringAssert.Contains("127.0.0.1", connections.Url);
            foreach (var kind in Connections.Kinds) Assert.IsNotEmpty(connections.Snippet(kind), kind.ToString());
        }
    }
}
