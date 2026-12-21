using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Debug = UnityEngine.Debug;

namespace McpUnity
{
    public sealed class McpDispatcher
    {
        readonly ToolRegistry registry;
        readonly IMainThread main;

        public Func<AccessLevel> Access = () => AccessLevel.Standard;
        public Action<ToolCall> OnToolCall;
        public Action<string> OnClient;

        public McpDispatcher(ToolRegistry registry, IMainThread main)
        {
            this.registry = registry;
            this.main = main;
        }

        public int ToolCount => registry.Count;

        public string Handle(string body)
        {
            Debug.Assert(registry != null, "the dispatcher has a registry");
            Debug.Assert(main != null, "the dispatcher has a main thread bridge");
            object parsed;
            try { parsed = Json.Parse(body); }
            catch (JsonException e) { return Json.Serialize(Failure(null, -32700, "Parse error: " + e.Message)); }

            if (parsed is List<object> batch)
            {
                var replies = new List<object>();
                foreach (var item in batch)
                {
                    var reply = HandleOne(item as Dictionary<string, object>);
                    if (reply != null) replies.Add(reply);
                }
                return replies.Count == 0 ? null : Json.Serialize(replies);
            }

            var single = HandleOne(parsed as Dictionary<string, object>);
            return single == null ? null : Json.Serialize(single);
        }

        Dictionary<string, object> HandleOne(Dictionary<string, object> request)
        {
            Debug.Assert(registry != null, "the dispatcher has a registry");
            Debug.Assert(main != null, "the dispatcher has a main thread bridge");
            if (request == null) return Failure(null, -32600, "Invalid request.");
            request.TryGetValue("id", out var id);
            var hasId = request.ContainsKey("id") && id != null;
            if (!request.TryGetValue("method", out var m) || !(m is string method))
                return null;

            var args = request.TryGetValue("params", out var p) ? p as Dictionary<string, object> : null;
            if (!hasId) return null;

            try
            {
                switch (method)
                {
                    case "initialize": return Success(id, Initialize(args));
                    case "ping": return Success(id, new Dictionary<string, object>());
                    case "tools/list": return Success(id, ListTools());
                    case "tools/call": return CallTool(id, args);
                    case "resources/list": return Success(id, new Dictionary<string, object> { { "resources", new List<object>() } });
                    case "resources/templates/list": return Success(id, new Dictionary<string, object> { { "resourceTemplates", new List<object>() } });
                    case "prompts/list": return Success(id, new Dictionary<string, object> { { "prompts", new List<object>() } });
                    default: return Failure(id, -32601, "Method not found: " + method);
                }
            }
            catch (Exception e)
            {
                return Failure(id, -32603, "Internal error: " + e.Message);
            }
        }

        Dictionary<string, object> Initialize(Dictionary<string, object> args)
        {
            Debug.Assert(McpInfo.Protocols.Length > 0, "protocol versions are declared");
            Debug.Assert(registry != null, "the dispatcher has a registry");
            if (args != null && args.TryGetValue("clientInfo", out var info) && info is Dictionary<string, object> client && client.TryGetValue("name", out var clientName))
            {
                var clientVersion = client.TryGetValue("version", out var ver) ? " " + ver : string.Empty;
                OnClient?.Invoke(Convert.ToString(clientName) + clientVersion);
            }
            var requested = args != null && args.TryGetValue("protocolVersion", out var v) ? v as string : null;
            var version = requested != null && McpInfo.Protocols.Contains(requested) ? requested : McpInfo.Protocols[0];
            return new Dictionary<string, object>
            {
                { "protocolVersion", version },
                { "capabilities", new Dictionary<string, object> { { "tools", new Dictionary<string, object> { { "listChanged", false } } } } },
                {
                    "serverInfo", new Dictionary<string, object>
                    {
                        { "name", McpInfo.Name },
                        { "title", McpInfo.Title },
                        { "version", McpInfo.Version }
                    }
                },
                { "instructions", McpInfo.Instructions }
            };
        }

        Dictionary<string, object> ListTools()
        {
            return new Dictionary<string, object> { { "tools", registry.All.Select(t => (object)t.Describe()).ToList() } };
        }

        Dictionary<string, object> CallTool(object id, Dictionary<string, object> args)
        {
            Debug.Assert(id != null, "a call needs a request id");
            Debug.Assert(registry != null, "the dispatcher has a registry");
            var name = args != null && args.TryGetValue("name", out var n) ? n as string : null;
            if (name == null || !registry.TryGet(name, out var tool))
                return Failure(id, -32602, "Unknown tool: " + name);

            var arguments = args.TryGetValue("arguments", out var a) ? a as Dictionary<string, object> : null;
            var watch = Stopwatch.StartNew();
            var level = Access();
            var ok = true;
            string note = null;
            ToolResult result;
            try
            {
                result = Execute(tool, arguments);
            }
            catch (McpToolException e) { ok = false; note = e.Message; result = ToolResult.Text(e.Message); }
            catch (TimeoutException e) { ok = false; note = e.Message; result = ToolResult.Text(e.Message); }
            catch (Exception e) { ok = false; note = e.GetType().Name + ": " + e.Message; result = ToolResult.Text(note); }
            watch.Stop();
            OnToolCall?.Invoke(new ToolCall
            {
                Name = name,
                Milliseconds = watch.ElapsedMilliseconds,
                Ok = ok,
                Note = note,
                Arguments = arguments == null ? string.Empty : Json.Serialize(arguments),
                Access = level
            });

            return Success(id, new Dictionary<string, object>
            {
                { "content", result.Content },
                { "isError", !ok }
            });
        }

        ToolResult Execute(ToolDefinition tool, Dictionary<string, object> arguments)
        {
            var level = Access();
            if (!tool.ReadOnly && level == AccessLevel.ReadOnly)
                throw new McpToolException("Access level is Read-only in the MCP Unity window: '" + tool.Name + "' can change the project and was refused.");
            if (tool.Elevated && level != AccessLevel.Full)
                throw new McpToolException("'" + tool.Name + "' needs Full access (it can run code, build or change packages). Switch the Access level to Full access in Tools > MCP Unity > Server.");

            var toolArgs = new ToolArgs(arguments);
            foreach (var p in tool.Params)
                if (p.Required && !toolArgs.Has(p.Name))
                    throw new McpToolException("Missing required argument '" + p.Name + "'.");

            var isolate = !tool.ReadOnly;
            var raw = main.Invoke(() =>
            {
                if (isolate) UnityEditor.Undo.IncrementCurrentGroup();
                AiActivity.Begin(tool.Name);
                try { return tool.Handler(toolArgs); }
                finally { AiActivity.End(); }
            });
            if (raw is ToolResult tr) return tr;
            if (raw is string s) return ToolResult.Text(s);
            return ToolResult.Text(Json.Serialize(raw));
        }

        static Dictionary<string, object> Success(object id, object result)
        {
            return new Dictionary<string, object> { { "jsonrpc", "2.0" }, { "id", id }, { "result", result } };
        }

        static Dictionary<string, object> Failure(object id, int code, string message)
        {
            return new Dictionary<string, object>
            {
                { "jsonrpc", "2.0" },
                { "id", id },
                { "error", new Dictionary<string, object> { { "code", code }, { "message", message } } }
            };
        }
    }
}
