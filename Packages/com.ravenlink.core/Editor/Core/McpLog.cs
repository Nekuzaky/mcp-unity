using System;
using System.Threading;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpLog
    {
        static readonly object Gate = new object();
        static int ignored;
        static string lastIssue;
        static string lastWarned;

        public static int IgnoredCount => Volatile.Read(ref ignored);

        public static string LastIssue
        {
            get
            {
                lock (Gate) return lastIssue;
            }
        }

        public static void Expected(string where, Exception error)
        {
            Debug.Assert(!string.IsNullOrEmpty(where), "an expected issue needs a place");
            Debug.Assert(error != null, "an expected issue needs its exception");
            Interlocked.Increment(ref ignored);
            lock (Gate) lastIssue = where + ": " + error.Message;
        }

        public static void Warn(string where, Exception error)
        {
            Debug.Assert(!string.IsNullOrEmpty(where), "a warning needs a place");
            Debug.Assert(error != null, "a warning needs its exception");
            var message = where + ": " + error.Message;
            var first = false;
            Interlocked.Increment(ref ignored);
            lock (Gate)
            {
                lastIssue = message;
                if (lastWarned != message)
                {
                    lastWarned = message;
                    first = true;
                }
            }
            if (first) Debug.LogWarning("[RavenLink] " + message);
        }
    }
}
