using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEditor;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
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
            public int State;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        const int Queued = 0;
        const int Running = 1;
        const int Abandoned = 2;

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
                if (Interlocked.CompareExchange(ref job.State, Running, Queued) != Queued) continue;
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
                if (Interlocked.CompareExchange(ref job.State, Abandoned, Queued) == Queued)
                    throw new TimeoutException("Unity did not start the request in time, so nothing was changed. The Editor may be busy, compiling or showing a dialog.");
                throw new TimeoutException("Unity is still running this request and may finish it. Check the result before calling it again.");
            }
            if (job.Error != null) throw job.Error;
            return job.Result;
        }
    }
}
