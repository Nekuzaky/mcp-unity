using System;
using System.Collections.Generic;
using UnityEditor;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public sealed class CallRecord
    {
        public DateTime Time;
        public string Tool;
        public long Milliseconds;
        public bool Ok;
        public string Note;
        public string Target;
        public UnityEngine.Object Subject;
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
        public static int Revision;
        const string ClientsKey = "RavenLink.clients";

        static McpBootstrap()
        {
            Debug.Assert(McpServer.Instance != null, "the server singleton exists");
            Debug.Assert(EditorMainThread.Instance != null, "the main thread bridge exists");
            McpPaths.Initialize();
            McpAudit.Initialize();
            McpSettings.Load();
            AiActivity.Enabled = McpSettings.ShowAiActivity;
            AiActivity.Follow = McpSettings.FollowAi;
            AiActivity.Cinematic = McpSettings.CinematicAi;
            GraphicsStats.Hook();
            ConsoleBuffer.Attach();
            var dispatcher = new McpDispatcher(McpServer.EnsureRegistry(), EditorMainThread.Instance)
            {
                Access = () => McpSettings.Access,
                Reviewing = () => McpSettings.ReviewChanges,
                OnToolCall = Record,
                OnStep = McpAudit.Append,
                OnClient = NoteClient
            };
            McpServer.Instance.Configure(dispatcher, () => McpSettings.Token);
            McpServer.Instance.Project = Application.productName;
            McpServer.Instance.ProjectId = PlayerSettings.productGUID.ToString("N").Substring(0, 8);
            McpServer.Instance.Clients.Import(SessionState.GetString(ClientsKey, string.Empty));

            AssemblyReloadEvents.beforeAssemblyReload += () => McpServer.Instance.Stop();
            AssemblyReloadEvents.beforeAssemblyReload += () => SessionState.SetString(ClientsKey, McpServer.Instance.Clients.Export());
            EditorApplication.quitting += () => McpServer.Instance.Stop();

            if (McpSettings.AutoStart && !Application.isBatchMode)
                NextUpdate.Run(() => StartServer());
        }

        public static bool StartServer()
        {
            Debug.Assert(McpSettings.Port >= 1024, "the configured port is in the user range");
            Debug.Assert(McpServer.Instance != null, "the server singleton exists");
            var wanted = McpSettings.Port;
            var ok = McpServer.Instance.StartFirstFree(wanted, 20);
            if (!ok)
            {
                Debug.LogWarning("[RavenLink] No free port from " + wanted + " to " + (wanted + 19) + ". " + McpServer.Instance.LastError);
                return false;
            }
            if (McpServer.Instance.Port != wanted)
            {
                McpSettings.Port = McpServer.Instance.Port;
                Debug.Log("[RavenLink] Port " + wanted + " is used by another program or Unity project, listening on " + McpServer.Instance.Port + " instead. The Connect tab shows the matching URL.");
            }
            return true;
        }

        public static void StopServer()
        {
            McpServer.Instance.Stop();
        }

        static void NoteClient(string name)
        {
            var known = AiActivity.LastClient;
            var recent = AiActivity.SecondsSinceClient < 120.0;
            AiActivity.NoteClient(name);
            if (known != name || !recent) Debug.Log("[RavenLink] Client connected: " + name);
        }

        static void Record(ToolCall call)
        {
            Debug.Assert(call != null, "a call record is required");
            Debug.Assert(!string.IsNullOrEmpty(call.Name), "a call has a tool name");
            McpAudit.Append(call);
            var tool = call.Name;
            var ms = call.Milliseconds;
            var ok = call.Ok;
            var note = call.Note;
            var target = call.Target;
            var subject = call.Subject;
            lock (Calls)
            {
                TotalCalls++;
                Revision++;
                if (!ok) TotalErrors++;
                Calls.Add(new CallRecord { Time = DateTime.Now, Tool = tool, Milliseconds = ms, Ok = ok, Note = note, Target = target, Subject = subject });
                if (Calls.Count > LogCapacity) Calls.RemoveAt(0);
            }
        }

        public static CallRecord[] RecentCalls()
        {
            lock (Calls) return Calls.ToArray();
        }

        public static void ClearCalls()
        {
            lock (Calls)
            {
                Calls.Clear();
                Revision++;
            }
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
        static long total;

        public static long Mark
        {
            get
            {
                lock (Entries) return total;
            }
        }

        public static void Attach()
        {
            if (attached) return;
            attached = true;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            Add(message, stack, type);
        }

        public static void Add(string message, string stack, LogType type)
        {
            lock (Entries)
            {
                total++;
                Entries.Add(new Entry { Time = DateTime.Now, Type = type, Message = message, Stack = stack });
                if (Entries.Count > Capacity) Entries.RemoveAt(0);
            }
        }

        public static List<Entry> Since(long mark)
        {
            lock (Entries)
            {
                var fresh = (int)Math.Max(0, Math.Min(total - mark, Entries.Count));
                return Entries.GetRange(Entries.Count - fresh, fresh);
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
