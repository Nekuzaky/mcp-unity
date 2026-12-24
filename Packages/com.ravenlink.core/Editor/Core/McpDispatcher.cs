using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public sealed class Exchange
    {
        public string Client;
    }

    public sealed class McpDispatcher
    {
        readonly ToolRegistry registry;
        readonly IMainThread main;

        public Func<AccessLevel> Access = () => AccessLevel.Standard;
        public Func<bool> Reviewing = () => false;
        public Action<ToolCall> OnToolCall;
        public Action<ToolCall> OnStep;
        public Action<string> OnClient;

        public McpDispatcher(ToolRegistry registry, IMainThread main)
        {
            this.registry = registry;
            this.main = main;
        }

        public int ToolCount => registry.Count;

        public string Handle(string body, Exchange exchange = null)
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
                    var reply = HandleOne(item as Dictionary<string, object>, exchange);
                    if (reply != null) replies.Add(reply);
                }
                return replies.Count == 0 ? null : Json.Serialize(replies);
            }

            var single = HandleOne(parsed as Dictionary<string, object>, exchange);
            return single == null ? null : Json.Serialize(single);
        }

        Dictionary<string, object> HandleOne(Dictionary<string, object> request, Exchange exchange)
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
                    case "initialize": return Success(id, Initialize(args, exchange));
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

        Dictionary<string, object> Initialize(Dictionary<string, object> args, Exchange exchange)
        {
            Debug.Assert(McpInfo.Protocols.Length > 0, "protocol versions are declared");
            Debug.Assert(registry != null, "the dispatcher has a registry");
            if (args != null && args.TryGetValue("clientInfo", out var info) && info is Dictionary<string, object> client && client.TryGetValue("name", out var clientName))
            {
                var clientVersion = client.TryGetValue("version", out var ver) ? " " + ver : string.Empty;
                OnClient?.Invoke(Convert.ToString(clientName) + clientVersion);
                if (exchange != null) exchange.Client = Convert.ToString(clientName);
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
            {
                OnToolCall?.Invoke(new ToolCall { Name = string.IsNullOrEmpty(name) ? "?" : name, Ok = false, Note = "Unknown tool.", Arguments = string.Empty, Access = Access() });
                return Failure(id, -32602, "Unknown tool: " + name);
            }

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
                Access = level,
                Target = result.Target ?? Hint(arguments),
                Subject = result.Subject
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
            RefuseByAccess(tool, level);
            if (!tool.ReadOnly) RefuseWhatReviewCannotCover(tool, Reviewing() || McpReview.Pending);

            var toolArgs = new ToolArgs(arguments);
            CheckArguments(tool, arguments, toolArgs);
            if (tool.Name == BatchRun.ToolName) toolArgs.RunSteps = new BatchRun(registry, level, OnStep).Run;
            return (ToolResult)main.Invoke(() => RunOnMainThread(tool, toolArgs));
        }

        internal static void RefuseByAccess(ToolDefinition tool, AccessLevel level)
        {
            if (!tool.ReadOnly && level == AccessLevel.ReadOnly)
                throw new McpToolException("Access level is Read-only in the RavenLink window: '" + tool.Name + "' can change the project and was refused.");
            if (tool.Elevated && level != AccessLevel.Full)
                throw new McpToolException("'" + tool.Name + "' needs Full access (it can run code, build or change packages). Switch the Access level to Full access in Tools > RavenLink > Server.");
        }

        static void RefuseWhatReviewCannotCover(ToolDefinition tool, bool reviewing)
        {
            if (reviewing && !tool.Undoable)
                throw new McpToolException("Review mode is on: '" + tool.Name + "' cannot be undone, so it was refused and nothing was done. Ask the user to accept or reject what is pending, then to turn off 'Review AI changes' in RavenLink if this step is needed.");
        }

        bool UnderReview()
        {
            if (Reviewing()) return true;
            McpReview.Refresh();
            return McpReview.Pending;
        }

        internal static void CheckArguments(ToolDefinition tool, Dictionary<string, object> arguments, ToolArgs toolArgs)
        {
            foreach (var p in tool.Params)
                if (p.Required && !toolArgs.Has(p.Name))
                    throw new McpToolException("Missing required argument '" + p.Name + "'.");
            if (arguments == null) return;
            foreach (var pair in arguments)
                if (pair.Value != null && tool.Params.All(p => p.Name != pair.Key))
                    throw new McpToolException("'" + tool.Name + "' has no argument called '" + pair.Key + "'. Nothing was done. It takes: " + (tool.Params.Count == 0 ? "nothing" : string.Join(", ", tool.Params.Select(p => p.Name))) + ".");
        }

        ToolResult RunOnMainThread(ToolDefinition tool, ToolArgs toolArgs)
        {
            Debug.Assert(tool != null && tool.Handler != null, "a tool has a handler");
            Debug.Assert(toolArgs != null, "tool arguments are required");
            var reviewed = !tool.ReadOnly && UnderReview();
            RefuseWhatReviewCannotCover(tool, reviewed);
            if (reviewed && UnityEngine.Application.isPlaying)
                throw new McpToolException("Review mode is on: stop Play Mode first. Changes made while playing are discarded, so there would be nothing to review.");
            var group = 0;
            if (!tool.ReadOnly)
            {
                UnityEditor.Undo.IncrementCurrentGroup();
                group = UnityEditor.Undo.GetCurrentGroup();
            }
            if (reviewed) McpReview.Begin();
            AiActivity.Begin(tool.Name);
            try
            {
                var result = Finish(tool, Wrap(tool.Handler(toolArgs)), reviewed);
                result.Target = AiActivity.Target;
                result.Subject = AiActivity.TargetObject;
                return result;
            }
            catch (Exception)
            {
                if (tool.Undoable && !tool.ReadOnly) UnityEditor.Undo.RevertAllDownToGroup(group);
                if (reviewed) McpReview.Cancel();
                throw;
            }
            finally
            {
                AiActivity.End();
            }
        }

        static ToolResult Finish(ToolDefinition tool, ToolResult result, bool reviewed)
        {
            Debug.Assert(result != null, "a tool call has a result");
            var pending = reviewed && McpReview.End(result.Unlisted ?? (tool.Group == "Project" ? tool.Name : null));
            if (pending) result.AddText("Pending review: the user has not accepted this change yet.");
            if (tool.Undoable && UnityEngine.Application.isPlaying) result.AddText("Play Mode is running: this change is lost when Play Mode stops.");
            Debug.Assert(!McpReview.Recording, "recording stops with the call");
            return result;
        }

        static string Hint(Dictionary<string, object> arguments)
        {
            if (arguments == null) return null;
            foreach (var key in new[] { "target", "name", "path" })
                if (arguments.TryGetValue(key, out var value) && value is string text && text.Length > 0) return text;
            return null;
        }

        static ToolResult Wrap(object raw)
        {
            if (raw is ToolResult result) return result;
            return ToolResult.Text(raw is string text ? text : Json.Serialize(raw));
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
