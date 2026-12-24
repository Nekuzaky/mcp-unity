using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
    public enum ReviewKind { Created, Changed, Deleted }

    [Serializable]
    public struct GhostPart
    {
        public Mesh Mesh;
        public Matrix4x4 Matrix;

        public GhostPart(Mesh mesh, Matrix4x4 matrix)
        {
            Mesh = mesh;
            Matrix = matrix;
        }
    }

    [Serializable]
    public sealed class ReviewChange
    {
        public ReviewKind Kind;
        public GameObject Target;
        public GameObject Origin;
        public string ScenePath;
        public string Name;
        public string Original;
        public Bounds Before;
        public Matrix4x4 Placement;
        public List<GhostPart> Shape;
        public bool Unlisted;
        [NonSerialized] public bool Reverted;

        public bool InEffect => Unlisted || (Kind == ReviewKind.Deleted ? Target == null : Target != null && !Reverted);
    }

#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    [InitializeOnLoad]
    public static class McpReview
    {
        const string DecisionKey = "RavenLink.Review.Last";
        const string SavedKey = "RavenLink.Review.Saved";
        const int MaxParts = 64;
        const int MaxMade = 20000;

        static volatile int count;
        static bool touched;
        static bool stale;
        static (int Base, ReviewChange[] Changes, GameObject[] Made) before;

        public static bool Playing => EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode;
        public static bool Recording { get; private set; }
        public static bool Pending => count > 0;
        public static int PendingCount => count;
        public static int Revision { get; private set; }
        public static IReadOnlyList<ReviewChange> Changes => Listed(ReviewState.instance);
        public static string LastDecision => SessionState.GetString(DecisionKey, string.Empty);

        static McpReview()
        {
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            EditorSceneManager.sceneSaved += OnSaved;
            EditorSceneManager.sceneClosing += OnClosing;
            NextUpdate.Run(Refresh);
        }

        public static void Refresh()
        {
            var state = ReviewState.instance;
            if (!Playing)
                foreach (var change in state.Changes.Where(c => c.Kind == ReviewKind.Changed && !c.Unlisted && c.Target != null))
                    change.Reverted = Signature(change.Target) == change.Original;
            count = Listed(state).Count;
            Revision++;
        }

        public static void Created(GameObject go)
        {
            if (!Recording || go == null) return;
            touched = true;
            var state = Current();
            var known = new HashSet<GameObject>(state.Made);
            foreach (var part in go.GetComponentsInChildren<Transform>(true))
                if (state.Made.Count < MaxMade && known.Add(part.gameObject)) state.Made.Add(part.gameObject);
        }

        public static void WillChange(GameObject go)
        {
            if (!Recording || go == null) return;
            RefuseAsset(go);
            touched = true;
            var state = Current();
            if (state.Made.Contains(go) || Earlier(state, go) != null) return;
            var change = Describe(ReviewKind.Changed, go);
            change.Shape = Capture(go);
            change.Original = Signature(go);
            state.Changes.Add(change);
        }

        public static void WillDelete(GameObject go)
        {
            if (!Recording || go == null) return;
            Debug.Assert(go.transform != null, "a GameObject has a transform");
            RefuseAsset(go);
            touched = true;
            var state = Current();
            var broughtIn = state.Changes
                .Where(c => c.Kind == ReviewKind.Changed && Inside(c.Target, go) && !Inside(c.Origin, go))
                .Select(c => c.Target);
            var gone = Older(new HashSet<GameObject>(state.Made), go).Union(broughtIn).Select(o => Gone(state, o)).ToList();
            state.Changes.RemoveAll(c => c.Kind == ReviewKind.Deleted && gone.Any(g => g.Target == c.Target));
            state.Changes.AddRange(gone);
            Debug.Assert(gone.All(c => c.Kind == ReviewKind.Deleted), "what goes is listed as deleted");
        }

        public static void Accept()
        {
            Refresh();
            if (Pending) Close("accepted");
        }

        public static bool Reject()
        {
            Refresh();
            if (!Pending || Playing) return false;
            var state = ReviewState.instance;
            Debug.Assert(state.BaseGroup >= 0, "pending changes have a starting point");
            var saved = SessionState.GetBool(SavedKey, false);
            Undo.RevertAllDownToGroup(state.BaseGroup);
            if (saved) Debug.LogWarning("[RavenLink] The scene had been saved with the rejected changes: save it again to remove them from the file.");
            Close("rejected");
            Debug.Assert(!Pending, "nothing waits after a rejection");
            return true;
        }

        internal static void Begin()
        {
            Refresh();
            var state = ReviewState.instance;
            before = (state.BaseGroup, state.Changes.ToArray(), state.Made.ToArray());
            stale = !Pending;
            touched = false;
            Recording = true;
        }

        internal static bool End(string unlistedTool)
        {
            Debug.Assert(Recording, "End needs a matching Begin");
            Debug.Assert(unlistedTool == null || unlistedTool.Length > 0, "a tool has a name");
            if (!touched && unlistedTool != null)
            {
                touched = true;
                var scene = SceneManager.GetActiveScene().path;
                Current().Changes.Add(new ReviewChange { Kind = ReviewKind.Changed, Name = unlistedTool, ScenePath = scene, Unlisted = true });
            }
            Recording = false;
            Refresh();
            return touched && Pending;
        }

        internal static void Cancel()
        {
            Debug.Assert(before.Changes != null && before.Made != null, "Cancel needs a matching Begin");
            var state = ReviewState.instance;
            state.BaseGroup = before.Base;
            state.Changes = before.Changes.ToList();
            state.Made = before.Made.ToList();
            Recording = false;
            Refresh();
            Debug.Assert(!Recording, "recording stops with the call");
        }

        public static List<GhostPart> Capture(GameObject go)
        {
            Debug.Assert(go != null, "a shape needs an object");
            var parts = new List<GhostPart>();
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                if (parts.Count >= MaxParts) break;
                var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                    : renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh != null && renderer.enabled) parts.Add(new GhostPart(mesh, renderer.localToWorldMatrix));
            }
            Debug.Assert(parts.Count <= MaxParts, "a shape stays bounded");
            return parts;
        }

        static ReviewState Current()
        {
            var state = ReviewState.instance;
            if (stale) state.Clear();
            stale = false;
            if (state.BaseGroup >= 0) return state;
            state.BaseGroup = Undo.GetCurrentGroup();
            SessionState.SetBool(SavedKey, false);
            return state;
        }

        static List<ReviewChange> Listed(ReviewState state)
        {
            var made = new HashSet<GameObject>(state.Made);
            var created = state.Made
                .Where(o => o != null && (o.transform.parent == null || !made.Contains(o.transform.parent.gameObject)))
                .Select(o => new ReviewChange { Kind = ReviewKind.Created, Target = o, ScenePath = o.scene.path });
            var listed = created.Concat(state.Changes.Where(c => c.InEffect)).ToList();
            foreach (var change in listed.Where(c => c.Target != null)) change.Name = change.Target.name;
            return listed;
        }

        static List<GameObject> Older(HashSet<GameObject> made, GameObject go)
        {
            Debug.Assert(made != null, "the new objects are known");
            Debug.Assert(go != null, "a deletion has an object");
            var found = new List<GameObject>();
            var pending = new Stack<GameObject>();
            pending.Push(go);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                if (!made.Contains(current)) found.Add(current);
                else
                    foreach (Transform child in current.transform) pending.Push(child.gameObject);
            }
            return found;
        }

        static ReviewChange Gone(ReviewState state, GameObject go)
        {
            Debug.Assert(state != null, "the review state exists");
            Debug.Assert(go != null, "a deletion is described before it happens");
            var earlier = Earlier(state, go);
            var change = Describe(ReviewKind.Deleted, go);
            change.Shape = earlier != null ? earlier.Shape : Capture(go);
            if (earlier == null) return change;
            change.Before = earlier.Before;
            change.Placement = earlier.Placement;
            return change;
        }

        static ReviewChange Earlier(ReviewState state, GameObject go)
        {
            return state.Changes.Find(c => c.Kind == ReviewKind.Changed && c.Target == go);
        }

        static bool Inside(GameObject candidate, GameObject root)
        {
            return candidate != null && candidate.transform.IsChildOf(root.transform);
        }

        static void RefuseAsset(GameObject go)
        {
            if (EditorUtility.IsPersistent(go))
                throw new McpToolException("Review mode is on: '" + go.name + "' belongs to a prefab asset, which cannot be reviewed, so nothing was changed.");
        }

        static ReviewChange Describe(ReviewKind kind, GameObject go)
        {
            Debug.Assert(go != null, "a change needs its object");
            Debug.Assert(go.transform != null, "a GameObject has a transform");
            return new ReviewChange
            {
                Kind = kind,
                Target = go,
                Origin = go.transform.parent != null ? go.transform.parent.gameObject : null,
                ScenePath = go.scene.path,
                Name = go.name,
                Before = AiActivity.BoundsOf(go),
                Placement = go.transform.localToWorldMatrix
            };
        }

        static string Signature(GameObject go)
        {
            Debug.Assert(go != null, "a signature needs an object");
            var text = new StringBuilder(EditorJsonUtility.ToJson(go));
            foreach (var component in go.GetComponents<Component>())
            {
                if (component is Transform transform) text.Append(Place(transform));
                else if (component != null) text.Append(EditorJsonUtility.ToJson(component));
            }
            Debug.Assert(text.Length > 0, "an object has a signature");
            return text.ToString();
        }

        static string Place(Transform t)
        {
            Debug.Assert(t != null, "a place needs a transform");
            var parts = new List<IFormattable> { t.localRotation, t.localScale };
            if (t is RectTransform r) parts.AddRange(new IFormattable[] { r.anchoredPosition3D, r.anchorMin, r.anchorMax, r.sizeDelta, r.pivot });
            else parts.Add(t.localPosition);
            var parent = t.parent != null ? t.parent.gameObject.GetHashCode() : 0;
            Debug.Assert(parts.Count >= 3, "a transform has a position, a rotation and a scale");
            return parent + "|" + string.Join("|", parts.Select(p => p.ToString("R", CultureInfo.InvariantCulture)));
        }

        static void Close(string decision)
        {
            ReviewState.instance.Clear();
            SessionState.SetString(DecisionKey, decision);
            Refresh();
            SceneView.RepaintAll();
        }

        static void OnSaved(Scene scene)
        {
            if (!Pending) return;
            SessionState.SetBool(SavedKey, true);
            var open = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path).ToList();
            foreach (var change in ReviewState.instance.Changes.Where(c => !open.Contains(c.ScenePath))) change.ScenePath = scene.path;
        }

        static void OnClosing(Scene scene, bool removing)
        {
            if (Playing) return;
            Debug.Assert(scene.IsValid(), "a closing scene is still there to be looked at");
            if (Changes.Any(c => Within(c, scene)))
            {
                Debug.LogWarning("[RavenLink] A scene closed while AI changes were waiting for review: they can no longer be rejected.");
                Close("closed");
                return;
            }
            var state = ReviewState.instance;
            state.Changes.RemoveAll(c => Within(c, scene));
            state.Made.RemoveAll(o => o != null && o.scene == scene);
            Debug.Assert(state.Made.All(o => o == null || o.scene != scene), "nothing of a closed scene is remembered");
            Refresh();
        }

        static bool Within(ReviewChange change, Scene scene)
        {
            return change.Target != null ? change.Target.scene == scene : change.ScenePath == scene.path;
        }
    }
}
