using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    sealed class BatchRun
    {
        public const string ToolName = "run_batch";
        public const int MaxSteps = 100;
        public static int BudgetMilliseconds = 45000;

        sealed class Step
        {
            public ToolDefinition Tool;
            public ToolArgs Args;
            public Dictionary<string, object> Arguments;
        }

        readonly ToolRegistry registry;
        readonly AccessLevel level;
        readonly Action<ToolCall> report;
        readonly List<ToolCall> records = new List<ToolCall>();
        readonly List<object> images = new List<object>();

        public BatchRun(ToolRegistry registry, AccessLevel level, Action<ToolCall> report)
        {
            this.registry = registry;
            this.level = level;
            this.report = report;
        }

        public ToolResult Run(List<object> requested)
        {
            var steps = Plan(requested);
            Debug.Assert(steps.Count > 0 && steps.Count <= MaxSteps, "a plan stays within its limits");
            var group = Undo.GetCurrentGroup();
            var results = new List<object>(steps.Count);
            var watch = Stopwatch.StartNew();
            try
            {
                for (var i = 0; i < steps.Count; i++)
                {
                    if (watch.ElapsedMilliseconds > BudgetMilliseconds) throw OutOfTime(i, steps.Count);
                    results.Add(Execute(steps[i], i, steps.Count));
                }
            }
            catch (McpToolException)
            {
                foreach (var record in records.Where(r => r.Ok)) record.Note += ", undone";
                throw;
            }
            finally
            {
                foreach (var record in records) report?.Invoke(record);
            }
            var count = steps.Count + (steps.Count == 1 ? " step" : " steps");
            Undo.SetCurrentGroupName("RavenLink: " + count);
            Undo.CollapseUndoOperations(group);
            AiActivity.Summarise(count);
            return Reply(steps, results);
        }

        List<Step> Plan(List<object> requested)
        {
            if (requested == null || requested.Count == 0) throw new McpToolException("'steps' is empty: give at least one {\"tool\": ..., \"args\": {...}}.");
            if (requested.Count > MaxSteps) throw new McpToolException("A batch takes at most " + MaxSteps + " steps, not " + requested.Count + ". Split it.");
            var steps = new List<Step>(requested.Count);
            for (var i = 0; i < requested.Count; i++)
            {
                try { steps.Add(Parse(requested[i])); }
                catch (McpToolException e) { throw new McpToolException("Batch not started. Step " + (i + 1) + " of " + requested.Count + ": " + e.Message); }
            }
            Debug.Assert(steps.Count == requested.Count, "every requested step is planned");
            return steps;
        }

        Step Parse(object requested)
        {
            if (!(requested is Dictionary<string, object> map)) throw new McpToolException("a step looks like {\"tool\": \"create_gameobject\", \"args\": {\"name\": \"A\"}}.");
            Values.RequireKeys(map, new[] { "tool", "args" }, "step");
            var name = map.TryGetValue("tool", out var t) ? t as string : null;
            if (name == ToolName) throw new McpToolException("a batch cannot contain another batch.");
            if (!registry.TryGet(name, out var tool)) throw new McpToolException("unknown tool: " + name + ".");
            if (!tool.ReadOnly && !tool.Undoable) throw new McpToolException("'" + name + "' cannot be undone, so it cannot be part of a batch. Call it on its own.");
            McpDispatcher.RefuseByAccess(tool, level);
            map.TryGetValue("args", out var raw);
            if (raw != null && !(raw is Dictionary<string, object>)) throw new McpToolException("'args' must be an object.");
            var arguments = raw as Dictionary<string, object>;
            var args = new ToolArgs(arguments) { InBatch = true };
            McpDispatcher.CheckArguments(tool, arguments, args);
            return new Step { Tool = tool, Args = args, Arguments = arguments };
        }

        object Execute(Step step, int index, int total)
        {
            Debug.Assert(step != null && step.Tool.Handler != null, "a step has a handler");
            Debug.Assert(index >= 0 && index < total, "a step belongs to the batch");
            var record = new ToolCall
            {
                Name = step.Tool.Name,
                Arguments = step.Arguments == null ? string.Empty : Json.Serialize(step.Arguments),
                Access = level,
                Ok = true,
                Note = ToolName + " " + (index + 1) + "/" + total
            };
            records.Add(record);
            var watch = Stopwatch.StartNew();
            var outer = AiActivity.Switch(step.Tool.Name);
            try
            {
                return Keep(step.Tool.Handler(step.Args));
            }
            catch (Exception e)
            {
                record.Ok = false;
                record.Note += ": " + e.Message;
                throw new McpToolException("Step " + (index + 1) + " of " + total + " (" + step.Tool.Name + ") failed, so the whole batch was undone: " + e.Message);
            }
            finally
            {
                record.Milliseconds = watch.ElapsedMilliseconds;
                AiActivity.Switch(outer);
            }
        }

        static McpToolException OutOfTime(int done, int total)
        {
            return new McpToolException("The batch ran out of time after " + done + " of " + total + " steps, so it was undone. Send smaller batches.");
        }

        object Keep(object raw)
        {
            if (!(raw is ToolResult result)) return raw;
            var texts = new List<object>();
            foreach (var item in result.Content)
            {
                if (item is Dictionary<string, object> block && block.TryGetValue("text", out var text)) texts.Add(text);
                else images.Add(item);
            }
            if (texts.Count == 1) return texts[0];
            return texts.Count > 1 ? (object)texts : "image " + images.Count;
        }

        ToolResult Reply(List<Step> steps, List<object> results)
        {
            var reply = ToolResult.Text(Json.Serialize(new Dictionary<string, object> { { "steps", steps.Count }, { "results", results } }));
            reply.Content.AddRange(images);
            if (steps.Any(s => !s.Tool.ReadOnly && s.Tool.Group == "Project")) reply.Unlisted = ToolName;
            return reply;
        }
    }
}
