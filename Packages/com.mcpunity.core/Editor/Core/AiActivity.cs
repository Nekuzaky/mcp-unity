using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class AiActivity
    {
        public sealed class Mark
        {
            public GameObject Target;
            public string Tool;
            public double Start;
        }

        public const double Lifetime = 6.0;
        const int MaxMarks = 32;
        const double WorkingGrace = 1.2;

        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static readonly List<Mark> MarkList = new List<Mark>();
        static int depth;
        static string currentTool;
        static string lastTool;
        static double lastEnd = -100.0;
        static volatile string lastClient;
        static long lastClientTicks;

        public static double Now => Clock.Elapsed.TotalSeconds;

        public static bool Enabled = true;
        public static bool Follow;

        public static IReadOnlyList<Mark> Marks => MarkList;
        public static bool Busy => depth > 0;
        public static bool Working => depth > 0 || Now - lastEnd < WorkingGrace;
        public static string Tool => depth > 0 ? currentTool : lastTool;
        public static double SecondsSinceLast => Now - lastEnd;
        public static bool HasHistory => lastTool != null;
        public static string LastClient => lastClient;
        public static double SecondsSinceClient => lastClientTicks == 0 ? double.MaxValue : (DateTime.UtcNow.Ticks - lastClientTicks) / (double)TimeSpan.TicksPerSecond;

        public static void NoteClient(string name)
        {
            lastClient = name;
            lastClientTicks = DateTime.UtcNow.Ticks;
        }

        public static void Begin(string tool)
        {
            depth++;
            currentTool = tool;
        }

        public static void End()
        {
            depth = Mathf.Max(0, depth - 1);
            lastTool = currentTool;
            lastEnd = Now;
        }

        public static void Touch(UnityEngine.Object target)
        {
            Debug.Assert(depth >= 0, "call depth is never negative");
            Debug.Assert(MarkList.Count <= MaxMarks + 1, "the mark list stays bounded");
            if (!Enabled || depth == 0 || target == null) return;
            var go = target as GameObject;
            if (go == null && target is Component component) go = component.gameObject;
            if (go == null || !go.scene.IsValid()) return;

            var now = Now;
            for (var i = 0; i < MarkList.Count; i++)
            {
                if (MarkList[i].Target != go) continue;
                MarkList[i].Start = now;
                MarkList[i].Tool = currentTool;
                Frame(go);
                return;
            }
            MarkList.Add(new Mark { Target = go, Tool = currentTool, Start = now });
            if (MarkList.Count > MaxMarks) MarkList.RemoveAt(0);
            Frame(go);
        }

        public static void Prune()
        {
            var now = Now;
            for (var i = MarkList.Count - 1; i >= 0; i--)
                if (MarkList[i].Target == null || now - MarkList[i].Start > Lifetime) MarkList.RemoveAt(i);
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                return bounds;
            }
            return new Bounds(go.transform.position, Vector3.one * 0.6f);
        }

        static void Frame(GameObject go)
        {
            if (!Follow) return;
            var view = SceneView.lastActiveSceneView;
            if (view == null) return;
            var bounds = BoundsOf(go);
            bounds.Expand(Mathf.Max(3f, bounds.size.magnitude * 1.5f));
            view.Frame(bounds, false);
        }
    }
}
