using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
    public sealed class ObjectPaths
    {
        readonly Dictionary<Transform, string> segments = new Dictionary<Transform, string>();

        public string Of(GameObject go)
        {
            Debug.Assert(go != null, "a path needs an object");
            Debug.Assert(go.transform != null, "a GameObject has a transform");
            var parts = new List<string>();
            for (var t = go.transform; t != null; t = t.parent) parts.Add(Segment(t));
            parts.Reverse();
            return string.Join("/", parts);
        }

        string Segment(Transform t)
        {
            if (segments.TryGetValue(t, out var known)) return known;
            Label(t.parent == null ? Roots() : Children(t.parent));
            return segments.TryGetValue(t, out var segment) ? segment : t.name;
        }

        void Label(List<Transform> siblings)
        {
            Debug.Assert(siblings != null, "a sibling list is required");
            var names = siblings.Select(s => s.name).ToList();
            var totals = new Dictionary<string, int>();
            foreach (var name in names) totals[name] = totals.TryGetValue(name, out var count) ? count + 1 : 1;
            var seen = new Dictionary<string, int>();
            for (var i = 0; i < siblings.Count; i++)
            {
                var name = names[i];
                seen.TryGetValue(name, out var index);
                seen[name] = index + 1;
                segments[siblings[i]] = totals[name] > 1 ? name + "[" + index + "]" : name;
            }
            Debug.Assert(siblings.All(segments.ContainsKey), "every sibling got a segment");
        }

        static List<Transform> Roots()
        {
            var roots = new List<Transform>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) roots.AddRange(scene.GetRootGameObjects().Select(r => r.transform));
            }
            return roots;
        }

        static List<Transform> Children(Transform parent)
        {
            var children = new List<Transform>(parent.childCount);
            for (var i = 0; i < parent.childCount; i++) children.Add(parent.GetChild(i));
            return children;
        }

        public static List<GameObject> Matching(string path)
        {
            Debug.Assert(!string.IsNullOrEmpty(path), "a path is required");
            var names = path.Split('/');
            var level = Pick(Roots(), names[0]);
            for (var i = 1; i < names.Length && level.Count > 0; i++)
            {
                var name = names[i];
                level = level.SelectMany(t => Pick(Children(t), name)).ToList();
            }
            var found = level.Select(t => t.gameObject).ToList();
            if (found.Count == 0 && names.Length == 1) found = Targets.AllObjects().Where(g => g.name == path).ToList();
            Debug.Assert(found.All(g => g != null), "matches are live objects");
            return found;
        }

        static List<Transform> Pick(List<Transform> siblings, string segment)
        {
            Debug.Assert(siblings != null, "a sibling list is required");
            Debug.Assert(segment != null, "a path segment is required");
            var exact = siblings.Where(t => t.name == segment).ToList();
            if (exact.Count > 0 || !segment.EndsWith("]", StringComparison.Ordinal)) return exact;
            var open = segment.LastIndexOf('[');
            if (open < 0 || !int.TryParse(segment.Substring(open + 1, segment.Length - open - 2), out var index)) return exact;
            var name = segment.Substring(0, open);
            var named = siblings.Where(t => t.name == name).ToList();
            return index >= 0 && index < named.Count ? new List<Transform> { named[index] } : exact;
        }
    }

#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    static class SessionIds
    {
        public const string Prefix = "Session-";
        const int Capacity = 20000;

        static readonly string Domain = Guid.NewGuid().ToString("N").Substring(0, 6);
        static readonly Dictionary<string, Object> ById = new Dictionary<string, Object>();
        static readonly Dictionary<Object, string> ByObject = new Dictionary<Object, string>();
        static int next;

        public static string Of(Object obj)
        {
            Debug.Assert(obj != null, "an id needs an object");
            Debug.Assert(ById.Count <= Capacity, "the id table stays bounded");
            if (ByObject.TryGetValue(obj, out var known)) return known;
            if (ById.Count >= Capacity) Forget();
            var id = Prefix + Domain + "-" + ++next;
            ById[id] = obj;
            ByObject[obj] = id;
            return id;
        }

        public static Object Find(string id)
        {
            return ById.TryGetValue(id, out var obj) && obj != null ? obj : null;
        }

        static void Forget()
        {
            ById.Clear();
            ByObject.Clear();
        }
    }
}
