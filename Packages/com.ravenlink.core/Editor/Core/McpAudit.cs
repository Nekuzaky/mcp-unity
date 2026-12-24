using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public sealed class ToolCall
    {
        public string Name;
        public long Milliseconds;
        public bool Ok;
        public string Note;
        public string Arguments;
        public AccessLevel Access;
        public string Target;
        public UnityEngine.Object Subject;
    }

#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpAudit
    {
        const long MaxBytes = 5 * 1024 * 1024;
        const int MaxArguments = 600;
        static readonly object Gate = new object();
        static volatile string filePath;

        public static void Initialize()
        {
            filePath = Path.Combine(McpPaths.StateDirectory, "audit.jsonl");
        }

        public static string FilePath => filePath;

        public static void Append(ToolCall call)
        {
            Debug.Assert(call != null, "a call record is required");
            Debug.Assert(!string.IsNullOrEmpty(call.Name), "a call has a tool name");
            var path = filePath;
            if (path == null) return;
            var arguments = call.Arguments ?? string.Empty;
            if (arguments.Length > MaxArguments) arguments = arguments.Substring(0, MaxArguments) + "...";
            var line = Json.Serialize(new Dictionary<string, object>
            {
                { "time", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz") },
                { "tool", call.Name },
                { "ok", call.Ok },
                { "ms", call.Milliseconds },
                { "access", call.Access.ToString() },
                { "arguments", arguments },
                { "note", call.Note }
            }) + "\n";
            try
            {
                lock (Gate)
                {
                    if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        var old = path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch (Exception e)
            {
                McpLog.Warn("audit log", e);
            }
        }
    }
}
