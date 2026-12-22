using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RavenLink.Tests
{
    public class ProtocolTests
    {
        McpDispatcher dispatcher;
        ToolRegistry registry;

        [SetUp]
        public void SetUp()
        {
            registry = new ToolRegistry();
            var echo = new ToolDefinition
            {
                Name = "echo",
                Description = "Echo",
                ReadOnly = true,
                Handler = a => a.Str("text")
            };
            echo.Params.Add(new ToolParam { Name = "text", Type = "string", Description = "Text", Required = true });
            registry.Add(echo);
            registry.Add(new ToolDefinition { Name = "mutate", Description = "Mutate", Handler = a => "changed" });
            registry.Add(new ToolDefinition { Name = "danger", Description = "Danger", Elevated = true, Handler = a => "ran" });
            registry.Add(new ToolDefinition { Name = "boom", Description = "Boom", ReadOnly = true, Handler = a => throw new McpToolException("nope") });
            registry.Add(new ToolDefinition { Name = "crash", Description = "Crash", ReadOnly = true, Handler = a => throw new System.InvalidOperationException("bad") });
            registry.Add(new ToolDefinition { Name = "data", Description = "Data", ReadOnly = true, Handler = a => new Dictionary<string, object> { { "n", 3 } } });
            dispatcher = new McpDispatcher(registry, new ImmediateMainThread());
        }

        Dictionary<string, object> Call(string json)
        {
            return (Dictionary<string, object>)Json.Parse(dispatcher.Handle(json));
        }

        [Test]
        public void InitializeNegotiatesTheClientProtocol()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-03-26\"}}");
            var result = (Dictionary<string, object>)reply["result"];
            Assert.AreEqual("2025-03-26", result["protocolVersion"]);
            Assert.AreEqual(McpInfo.Name, ((Dictionary<string, object>)result["serverInfo"])["name"]);
        }

        [Test]
        public void InitializeFallsBackToTheLatestProtocol()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"1999-01-01\"}}");
            Assert.AreEqual(McpInfo.Protocols[0], ((Dictionary<string, object>)reply["result"])["protocolVersion"]);
        }

        [Test]
        public void InitializeReportsTheClient()
        {
            string seen = null;
            dispatcher.OnClient = name => seen = name;
            Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"clientInfo\":{\"name\":\"claude-code\",\"version\":\"2.1\"}}}");
            Assert.AreEqual("claude-code 2.1", seen);
        }

        [Test]
        public void NotificationsGetNoReply()
        {
            Assert.IsNull(dispatcher.Handle("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}"));
        }

        [Test]
        public void ListsToolsWithSchemas()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
            var tools = (List<object>)((Dictionary<string, object>)reply["result"])["tools"];
            Assert.AreEqual(6, tools.Count);
            var echo = tools.Cast<Dictionary<string, object>>().First(t => (string)t["name"] == "echo");
            var schema = (Dictionary<string, object>)echo["inputSchema"];
            Assert.AreEqual("object", schema["type"]);
            Assert.AreEqual("text", ((List<object>)schema["required"])[0]);
        }

        [Test]
        public void CallReturnsTextContent()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{\"text\":\"hi\"}}}");
            var result = (Dictionary<string, object>)reply["result"];
            Assert.AreEqual(false, result["isError"]);
            Assert.AreEqual("hi", ((Dictionary<string, object>)((List<object>)result["content"])[0])["text"]);
        }

        [Test]
        public void CallSerializesStructuredResults()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"data\"}}");
            var text = (string)((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)reply["result"])["content"])[0])["text"];
            Assert.AreEqual("{\"n\":3}", text);
        }

        [Test]
        public void MissingRequiredArgumentIsAToolError()
        {
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"echo\",\"arguments\":{}}}");
            var result = (Dictionary<string, object>)reply["result"];
            Assert.AreEqual(true, result["isError"]);
            StringAssert.Contains("text", (string)((Dictionary<string, object>)((List<object>)result["content"])[0])["text"]);
        }

        [Test]
        public void ToolExceptionsBecomeErrorResults()
        {
            var tool = Call("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"tools/call\",\"params\":{\"name\":\"boom\"}}");
            Assert.AreEqual(true, ((Dictionary<string, object>)tool["result"])["isError"]);
            var crash = Call("{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/call\",\"params\":{\"name\":\"crash\"}}");
            Assert.AreEqual(true, ((Dictionary<string, object>)crash["result"])["isError"]);
        }

        [Test]
        public void UnknownToolAndMethodAreProtocolErrors()
        {
            var tool = Call("{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"tools/call\",\"params\":{\"name\":\"missing\"}}");
            Assert.AreEqual(-32602d, ((Dictionary<string, object>)tool["error"])["code"]);
            var method = Call("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"nope\"}");
            Assert.AreEqual(-32601d, ((Dictionary<string, object>)method["error"])["code"]);
        }

        [Test]
        public void MalformedJsonIsAParseError()
        {
            var reply = Call("{oops");
            Assert.AreEqual(-32700d, ((Dictionary<string, object>)reply["error"])["code"]);
        }

        [Test]
        public void ReadOnlyModeRefusesWriteTools()
        {
            dispatcher.Access = () => AccessLevel.ReadOnly;
            var write = Call("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/call\",\"params\":{\"name\":\"mutate\"}}");
            Assert.AreEqual(true, ((Dictionary<string, object>)write["result"])["isError"]);
            var read = Call("{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"tools/call\",\"params\":{\"name\":\"data\"}}");
            Assert.AreEqual(false, ((Dictionary<string, object>)read["result"])["isError"]);
        }

        [Test]
        public void ElevatedToolsNeedFullAccess()
        {
            const string call = "{\"jsonrpc\":\"2.0\",\"id\":20,\"method\":\"tools/call\",\"params\":{\"name\":\"danger\"}}";
            dispatcher.Access = () => AccessLevel.Standard;
            var refused = Call(call);
            Assert.AreEqual(true, ((Dictionary<string, object>)refused["result"])["isError"]);
            StringAssert.Contains("Full access", (string)((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)refused["result"])["content"])[0])["text"]);

            dispatcher.Access = () => AccessLevel.Full;
            var allowed = Call(call);
            Assert.AreEqual(false, ((Dictionary<string, object>)allowed["result"])["isError"]);

            dispatcher.Access = () => AccessLevel.ReadOnly;
            Assert.AreEqual(true, ((Dictionary<string, object>)Call(call)["result"])["isError"]);
        }

        [Test]
        public void StandardAccessAllowsOrdinaryWrites()
        {
            dispatcher.Access = () => AccessLevel.Standard;
            var reply = Call("{\"jsonrpc\":\"2.0\",\"id\":21,\"method\":\"tools/call\",\"params\":{\"name\":\"mutate\"}}");
            Assert.AreEqual(false, ((Dictionary<string, object>)reply["result"])["isError"]);
        }

        [Test]
        public void BatchesReturnOneReplyPerRequest()
        {
            var reply = (List<object>)Json.Parse(dispatcher.Handle("[{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"},{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"},{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"ping\"}]"));
            Assert.AreEqual(2, reply.Count);
        }

        [Test]
        public void ToolCallsAreReported()
        {
            string seen = null;
            dispatcher.OnToolCall = call => seen = call.Name + ":" + call.Ok + ":" + call.Access;
            Call("{\"jsonrpc\":\"2.0\",\"id\":12,\"method\":\"tools/call\",\"params\":{\"name\":\"boom\"}}");
            Assert.AreEqual("boom:False:Standard", seen);
        }
    }
}
