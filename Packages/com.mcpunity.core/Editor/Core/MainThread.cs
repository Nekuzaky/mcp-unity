using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEditor;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace McpUnity
{
    public interface IMainThread
    {
        object Invoke(Func<object> work);
    }

    public sealed class ImmediateMainThread : IMainThread
    {
        public object Invoke(Func<object> work)
        {
            return work();
        }
    }

#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public sealed class EditorMainThread : IMainThread
    {
        sealed class Job
        {
            public Func<object> Work;
            public object Result;
            public Exception Error;
            public volatile bool Abandoned;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        public static readonly EditorMainThread Instance = new EditorMainThread();
        public static int TimeoutMilliseconds = 60000;

        static readonly ConcurrentQueue<Job> Queue = new ConcurrentQueue<Job>();
        static int mainThreadId;

        [InitializeOnLoadMethod]
        static void Hook()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
        }

        static void Pump()
        {
            var budget = 32;
            while (budget-- > 0 && Queue.TryDequeue(out var job))
            {
                if (job.Abandoned) continue;
                try { job.Result = job.Work(); }
                catch (Exception e) { job.Error = e; }
                job.Done.Set();
            }
        }

        public object Invoke(Func<object> work)
        {
            if (Thread.CurrentThread.ManagedThreadId == mainThreadId) return work();
            var job = new Job { Work = work };
            Queue.Enqueue(job);
            if (!job.Done.Wait(TimeoutMilliseconds))
            {
                job.Abandoned = true;
                throw new TimeoutException("Unity did not run the request in time. The Editor may be busy, compiling or showing a dialog.");
            }
            if (job.Error != null) throw job.Error;
            return job.Result;
        }
    }
}
