using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class AiActivity
    {
        public enum Kind { Create, Edit, Property, Delete, Other }

        public sealed class Mark
        {
            public GameObject Target;
            public string Tool;
            public string Name;
            public double Start;
            public Kind Kind;
            public bool Ghost;
            public Bounds GhostBounds;
        }

        public sealed class FeedItem
        {
            public string Tool;
            public string Target;
            public Kind Kind;
            public double Time;
        }

        public sealed class TrailPoint
        {
            public Vector3 Position;
            public double Time;
            public Kind Kind;
        }

        public const double Lifetime = 6.0;
        public const double FeedLifetime = 9.0;
        public const double TrailLifetime = 7.0;
        const int MaxMarks = 32;
        const int MaxFeed = 6;
        const int MaxTrail = 24;
        const double WorkingGrace = 1.2;
        const double NewObjectWindow = 1.5;

        static readonly Stopwatch Clock = Stopwatch.StartNew();
        static readonly List<Mark> MarkList = new List<Mark>();
        static readonly List<FeedItem> FeedList = new List<FeedItem>();
        static readonly List<TrailPoint> TrailList = new List<TrailPoint>();
        static int depth;
        static string currentTool;
        static string currentTarget;
        static GameObject currentObject;
        static string lastTool;
        static double lastEnd = -100.0;
        static volatile string lastClient;
        static long lastClientTicks;

        public static double Now => Clock.Elapsed.TotalSeconds;

        public static bool Enabled = true;
        public static bool Cinematic = true;
        public static bool Follow;

        public static IReadOnlyList<Mark> Marks => MarkList;
        public static IReadOnlyList<FeedItem> Feed => FeedList;
        public static IReadOnlyList<TrailPoint> Trail => TrailList;
        public static bool Busy => depth > 0;
        public static bool Working => depth > 0 || Now - lastEnd < WorkingGrace;
        public static string Tool => depth > 0 ? currentTool : lastTool;
        public static string Target => currentTarget;
        public static GameObject TargetObject => currentObject;
        public static double SecondsSinceLast => Now - lastEnd;
        public static bool HasHistory => lastTool != null;
        public static string LastClient => lastClient;
        public static double SecondsSinceClient => lastClientTicks == 0 ? double.MaxValue : (DateTime.UtcNow.Ticks - lastClientTicks) / (double)TimeSpan.TicksPerSecond;

        public static Kind KindOf(string tool)
        {
            Debug.Assert(tool != null, "a tool name is required");
            if (tool.StartsWith("delete_", StringComparison.Ordinal) || tool.StartsWith("remove_", StringComparison.Ordinal)) return Kind.Delete;
            if (tool.StartsWith("create_", StringComparison.Ordinal) || tool.StartsWith("instantiate_", StringComparison.Ordinal) ||
                tool.StartsWith("duplicate_", StringComparison.Ordinal) || tool == "add_component") return Kind.Create;
            if (tool == "set_transform" || tool == "set_parent" || tool == "update_gameobject") return Kind.Edit;
            if (tool == "set_properties") return Kind.Property;
            Debug.Assert(tool.Length > 0, "tool names are never empty");
            return Kind.Other;
        }

        public static void NoteClient(string name)
        {
            lastClient = name;
            lastClientTicks = DateTime.UtcNow.Ticks;
        }

        public static void Begin(string tool)
        {
            Debug.Assert(!string.IsNullOrEmpty(tool), "a call has a tool name");
            Debug.Assert(depth >= 0, "call depth is never negative");
            if (depth == 0)
            {
                currentTarget = null;
                currentObject = null;
            }
            depth++;
            currentTool = tool;
        }

        public static void End()
        {
            Debug.Assert(depth > 0, "End needs a matching Begin");
            depth = Mathf.Max(0, depth - 1);
            lastTool = currentTool;
            lastEnd = Now;
            if (depth == 0) RecordFeed();
        }

        public static string Switch(string tool)
        {
            Debug.Assert(depth > 0, "only a running call can switch tools");
            var previous = currentTool;
            currentTool = tool;
            return previous;
        }

        public static void Summarise(string target)
        {
            currentTarget = target;
        }

        static void RecordFeed()
        {
            Debug.Assert(currentTool != null, "a finished call has a tool");
            FeedList.Add(new FeedItem { Tool = currentTool, Target = currentTarget, Kind = KindOf(currentTool), Time = Now });
            if (FeedList.Count > MaxFeed) FeedList.RemoveAt(0);
        }

        public static void Touch(UnityEngine.Object target)
        {
            Debug.Assert(depth >= 0, "call depth is never negative");
            Debug.Assert(MarkList.Count <= MaxMarks + 1, "the mark list stays bounded");
            if (depth == 0 || target == null) return;
            var go = target as GameObject;
            if (go == null && target is Component component) go = component.gameObject;
            if (go == null || !go.scene.IsValid()) return;

            Remember(go);
            if (!Enabled) return;
            var kind = KindOf(currentTool);
            var mark = FindMark(go);
            if (mark == null)
            {
                mark = new Mark { Target = go, Kind = Kind.Other };
                MarkList.Add(mark);
                if (MarkList.Count > MaxMarks) MarkList.RemoveAt(0);
            }
            var stillNew = mark.Kind == Kind.Create && kind == Kind.Property && Now - mark.Start < NewObjectWindow;
            if (stillNew) kind = Kind.Create;
            else mark.Tool = currentTool;
            mark.Name = go.name;
            mark.Kind = kind;
            mark.Start = Now;
            AddTrail(BoundsOf(go).center, kind);
            Frame(go);
        }

        public static void TouchGhost(GameObject go)
        {
            Debug.Assert(go != null, "a ghost needs the object being removed");
            Debug.Assert(depth >= 0, "call depth is never negative");
            if (depth == 0 || go == null) return;
            Remember(go);
            if (!Enabled) return;
            var bounds = BoundsOf(go);
            MarkList.Add(new Mark { Tool = currentTool, Name = go.name, Start = Now, Kind = Kind.Delete, Ghost = true, GhostBounds = bounds });
            if (MarkList.Count > MaxMarks) MarkList.RemoveAt(0);
            AddTrail(bounds.center, Kind.Delete);
        }

        static void Remember(GameObject go)
        {
            if (currentTarget != null) return;
            currentTarget = go.name;
            currentObject = go;
        }

        static Mark FindMark(GameObject go)
        {
            for (var i = 0; i < MarkList.Count; i++)
                if (!MarkList[i].Ghost && MarkList[i].Target == go) return MarkList[i];
            return null;
        }

        static void AddTrail(Vector3 position, Kind kind)
        {
            Debug.Assert(TrailList.Count <= MaxTrail + 1, "the trail stays bounded");
            TrailList.Add(new TrailPoint { Position = position, Time = Now, Kind = kind });
            if (TrailList.Count > MaxTrail) TrailList.RemoveAt(0);
        }

        public static void Prune()
        {
            Debug.Assert(MarkList != null && FeedList != null && TrailList != null, "the activity lists exist");
            Debug.Assert(Lifetime > 0 && FeedLifetime > 0 && TrailLifetime > 0, "lifetimes are positive");
            var now = Now;
            for (var i = MarkList.Count - 1; i >= 0; i--)
            {
                var gone = !MarkList[i].Ghost && MarkList[i].Target == null;
                if (gone || now - MarkList[i].Start > Lifetime) MarkList.RemoveAt(i);
            }
            for (var i = FeedList.Count - 1; i >= 0; i--)
                if (now - FeedList[i].Time > FeedLifetime) FeedList.RemoveAt(i);
            for (var i = TrailList.Count - 1; i >= 0; i--)
                if (now - TrailList[i].Time > TrailLifetime) TrailList.RemoveAt(i);
        }

        public static bool HasVisuals => MarkList.Count > 0 || TrailList.Count > 0 || FeedList.Count > 0;

        public static Bounds BoundsOf(GameObject go)
        {
            Debug.Assert(go != null, "bounds need an object");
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
