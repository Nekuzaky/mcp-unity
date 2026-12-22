using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    static class TestTools
    {
        static string ResultPath => Path.Combine(McpPaths.StateDirectory, "test-results.json");
        static TestRunnerApi api;
        static Callbacks callbacks;

        [McpTool("run_tests", "Start the Unity Test Runner. It runs in the background: call get_test_results to follow it. Play Mode tests enter Play Mode and restart this server. Needs Full access, because tests run project code.", Elevated = true)]
        [McpParam("mode", "string", "editmode (default) or playmode.")]
        [McpParam("filter", "string", "Regular expression matched against full test names, for example MyGame\\.Combat.")]
        [McpParam("assembly", "string", "Only tests of this test assembly, for example MyGame.Tests.")]
        static object RunTests(ToolArgs a)
        {
            if (EditorApplication.isCompiling) throw new McpToolException("Scripts are compiling. Call get_editor_state until compiling is false.");
            if (EditorApplication.isPlaying) throw new McpToolException("Stop Play Mode before running tests.");

            var mode = a.Str("mode", "editmode").ToLowerInvariant();
            if (mode != "editmode" && mode != "playmode") throw new McpToolException("mode must be editmode or playmode.");
            var filter = new Filter { testMode = mode == "playmode" ? TestMode.PlayMode : TestMode.EditMode };
            if (a.Has("filter")) filter.groupNames = new[] { a.Str("filter") };
            if (a.Has("assembly")) filter.assemblyNames = new[] { a.Str("assembly") };

            Write(new Dictionary<string, object> { { "state", "running" }, { "mode", mode }, { "started", DateTime.Now.ToString("s") }, { "failures", new List<object>() } });
            Attach();
            api.Execute(new ExecutionSettings(filter));
            return "Tests started (" + mode + "). Call get_test_results.";
        }

        [McpTool("get_test_results", "Read the state and result of the last run_tests: running or finished, totals and the failed tests with their messages.", ReadOnly = true)]
        static object GetTestResults(ToolArgs a)
        {
            if (!File.Exists(ResultPath)) return new Dictionary<string, object> { { "state", "none" } };
            return File.ReadAllText(ResultPath);
        }

        [InitializeOnLoadMethod]
        static void Reattach()
        {
            try
            {
                if (!File.Exists(ResultPath)) return;
                if (Json.Parse(File.ReadAllText(ResultPath)) is Dictionary<string, object> state && Convert.ToString(state["state"]) == "running") Attach();
            }
            catch (Exception e) { McpLog.Warn("reattach test callbacks", e); }
        }

        static void Attach()
        {
            if (api == null) api = ScriptableObject.CreateInstance<TestRunnerApi>();
            if (callbacks != null) api.UnregisterCallbacks(callbacks);
            callbacks = new Callbacks();
            api.RegisterCallbacks(callbacks);
        }

        static void Write(Dictionary<string, object> state)
        {
            File.WriteAllText(ResultPath, Json.Serialize(state));
        }

        sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                Debug.Assert(result != null, "a test result is required");
                Debug.Assert(result.FullName != null, "tests have names");
                if (result.HasChildren || result.TestStatus != TestStatus.Failed) return;
                try
                {
                    var state = Json.Parse(File.ReadAllText(ResultPath)) as Dictionary<string, object>;
                    if (state == null || !(state["failures"] is List<object> failures) || failures.Count >= 30) return;
                    var message = result.Message ?? string.Empty;
                    failures.Add(new Dictionary<string, object> { { "test", result.FullName }, { "message", message.Length > 400 ? message.Substring(0, 400) : message } });
                    Write(state);
                }
                catch (Exception e) { McpLog.Warn("record a failed test", e); }
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Debug.Assert(result != null, "a run result is required");
                Debug.Assert(result.PassCount >= 0, "pass count is never negative");
                try
                {
                    var state = File.Exists(ResultPath) ? Json.Parse(File.ReadAllText(ResultPath)) as Dictionary<string, object> : new Dictionary<string, object>();
                    state["state"] = "finished";
                    state["result"] = result.TestStatus.ToString();
                    state["passed"] = result.PassCount;
                    state["failed"] = result.FailCount;
                    state["skipped"] = result.SkipCount;
                    state["inconclusive"] = result.InconclusiveCount;
                    state["seconds"] = Math.Round(result.Duration, 2);
                    state["finished"] = DateTime.Now.ToString("s");
                    Write(state);
                }
                catch (Exception e) { McpLog.Warn("record the test run result", e); }
            }
        }
    }
}
