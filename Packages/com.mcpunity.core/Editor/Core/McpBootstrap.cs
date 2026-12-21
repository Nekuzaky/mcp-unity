using System;
using System.Collections.Generic;
using UnityEditor;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using UnityEngine;

namespace McpUnity
{
    public sealed class CallRecord
    {
        public DateTime Time;
        public string Tool;
        public long Milliseconds;
        public bool Ok;
        public string Note;
    }

    [InitializeOnLoad]
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpBootstrap
    {
        const int LogCapacity = 100;
        static readonly List<CallRecord> Calls = new List<CallRecord>();
        public static int TotalCalls;
        public static int TotalErrors;

        static McpBootstrap()
        {
            McpPaths.Initialize();
            McpAudit.Initialize();
            McpSettings.Load();
            ConsoleBuffer.Attach();
            var dispatcher = new McpDispatcher(McpServer.EnsureRegistry(), EditorMainThread.Instance)
            {
                Access = () => McpSettings.Access,
                OnToolCall = Record
            };
            McpServer.Instance.Configure(dispatcher, () => McpSettings.Token);

            AssemblyReloadEvents.beforeAssemblyReload += () => McpServer.Instance.Stop();
            EditorApplication.quitting += () => McpServer.Instance.Stop();

            if (McpSettings.AutoStart && !Application.isBatchMode)
                EditorApplication.delayCall += () => StartServer();
        }

        public static bool StartServer()
        {
            var ok = McpServer.Instance.Start(McpSettings.Port);
            if (!ok) Debug.LogWarning("[MCP Unity] " + McpServer.Instance.LastError);
            return ok;
        }

        public static void StopServer()
        {
            McpServer.Instance.Stop();
        }

        static void Record(ToolCall call)
        {
            McpAudit.Append(call);
            var tool = call.Name;
            var ms = call.Milliseconds;
            var ok = call.Ok;
            var note = call.Note;
            lock (Calls)
            {
                TotalCalls++;
                if (!ok) TotalErrors++;
                Calls.Add(new CallRecord { Time = DateTime.Now, Tool = tool, Milliseconds = ms, Ok = ok, Note = note });
                if (Calls.Count > LogCapacity) Calls.RemoveAt(0);
            }
        }

        public static CallRecord[] RecentCalls()
        {
            lock (Calls) return Calls.ToArray();
        }

        public static void ClearCalls()
        {
            lock (Calls) Calls.Clear();
        }
    }

#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class ConsoleBuffer
    {
        public sealed class Entry
        {
            public DateTime Time;
            public LogType Type;
            public string Message;
            public string Stack;
        }

        const int Capacity = 500;
        static readonly List<Entry> Entries = new List<Entry>();
        static bool attached;

        public static void Attach()
        {
            if (attached) return;
            attached = true;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            lock (Entries)
            {
                Entries.Add(new Entry { Time = DateTime.Now, Type = type, Message = message, Stack = stack });
                if (Entries.Count > Capacity) Entries.RemoveAt(0);
            }
        }

        public static List<Entry> Snapshot()
        {
            lock (Entries) return new List<Entry>(Entries);
        }

        public static void Clear()
        {
            lock (Entries) Entries.Clear();
        }
    }
}
