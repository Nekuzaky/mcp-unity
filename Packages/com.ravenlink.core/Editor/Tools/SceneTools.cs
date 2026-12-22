using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    static class SceneTools
    {
        [McpTool("get_hierarchy", "List the GameObjects of the open scenes as a tree: name, path, id, active state and children.", ReadOnly = true)]
        [McpParam("root", "string", "Path or id of the GameObject to start from. Omit for all open scenes.")]
        [McpParam("depth", "integer", "How many levels to descend (default 3).")]
        [McpParam("include_components", "boolean", "Also list the component types of each object (default false).")]
        [McpParam("max_nodes", "integer", "Stop after this many objects (default 300).")]
        static object GetHierarchy(ToolArgs a)
        {
            Debug.Assert(a != null, "tool arguments are required");
            var depth = Mathf.Clamp(a.Int("depth", 3), 0, 32);
            var comps = a.Bool("include_components");
            var budget = new[] { Mathf.Clamp(a.Int("max_nodes", 300), 1, 5000) };
            var nodes = new List<object>();
            var paths = new ObjectPaths();

            if (a.Has("root"))
            {
                nodes.Add(Node(Targets.Require(a.Str("root")), depth, comps, budget, paths));
            }
            else
            {
                for (var i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (!scene.isLoaded) continue;
                    var roots = scene.GetRootGameObjects().TakeWhile(_ => budget[0] > 0).Select(r => (object)Node(r, depth, comps, budget, paths)).ToList();
                    nodes.Add(new Dictionary<string, object> { { "scene", scene.name }, { "path", scene.path }, { "dirty", scene.isDirty }, { "roots", roots } });
                }
            }

            return new Dictionary<string, object> { { "nodes", nodes }, { "truncated", budget[0] <= 0 } };
        }

        sealed class TreeWork
        {
            public GameObject Go;
            public List<object> Into;
            public int Depth;
        }

        static Dictionary<string, object> Node(GameObject root, int depth, bool comps, int[] budget, ObjectPaths paths)
        {
            Debug.Assert(root != null, "a hierarchy node needs an object");
            Debug.Assert(budget != null && budget.Length == 1 && budget[0] > 0, "the node budget must be positive");
            var roots = new List<object>();
            var pending = new Stack<TreeWork>();
            pending.Push(new TreeWork { Go = root, Into = roots, Depth = depth });
            while (pending.Count > 0)
            {
                var work = pending.Pop();
                if (budget[0] <= 0) continue;
                budget[0]--;
                var node = Targets.Describe(work.Go, comps, paths);
                work.Into.Add(node);
                ExpandNode(work, node, comps, budget, pending);
            }
            return (Dictionary<string, object>)roots[0];
        }

        static void ExpandNode(TreeWork work, Dictionary<string, object> node, bool comps, int[] budget, Stack<TreeWork> pending)
        {
            Debug.Assert(node != null, "expanding needs a node");
            Debug.Assert(pending != null, "expanding needs the work stack");
            var transform = work.Go.transform;
            var count = transform.childCount;
            if (count == 0) return;
            if (work.Depth <= 0 || budget[0] <= 0)
            {
                node["children_count"] = count;
                return;
            }
            var children = new List<object>();
            node["children"] = children;
            for (var i = count - 1; i >= 0; i--)
                pending.Push(new TreeWork { Go = transform.GetChild(i).gameObject, Into = children, Depth = work.Depth - 1 });
        }

        [McpTool("find_gameobjects", "Find GameObjects in the open scenes by name, tag or component type.", ReadOnly = true)]
        [McpParam("name", "string", "Case-insensitive part of the name.")]
        [McpParam("tag", "string", "Exact tag.")]
        [McpParam("component", "string", "Component type name, e.g. Rigidbody or UnityEngine.UI.Button.")]
        [McpParam("active_only", "boolean", "Skip inactive objects (default false).")]
        [McpParam("limit", "integer", "Maximum results (default 50).")]
        static object FindGameObjects(ToolArgs a)
        {
            var name = a.Str("name");
            var tag = a.Str("tag");
            var type = a.Has("component") ? Targets.ComponentType(a.Str("component")) : null;
            var limit = Mathf.Clamp(a.Int("limit", 50), 1, 1000);
            Debug.Assert(limit >= 1 && limit <= 1000, "limit was clamped");
            Debug.Assert(a != null, "tool arguments are required");

            var results = new List<object>();
            var paths = new ObjectPaths();
            foreach (var go in Targets.AllObjects(!a.Bool("active_only")))
            {
                if (name != null && go.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (tag != null && !go.CompareTag(tag)) continue;
                if (type != null && go.GetComponent(type) == null) continue;
                results.Add(Targets.Describe(go, true, paths));
                if (results.Count >= limit) break;
            }
            return new Dictionary<string, object> { { "count", results.Count }, { "objects", results } };
        }

        [McpTool("create_gameobject", "Create a GameObject, empty or from a primitive, with optional parent, transform and components.", Undoable = true)]
        [McpParam("name", "string", "Name of the new object.", true)]
        [McpParam("primitive", "string", "Cube, Sphere, Capsule, Cylinder, Plane or Quad. Omit for an empty object.")]
        [McpParam("parent", "string", "Path or id of the parent.")]
        [McpParam("position", "array", "[x, y, z] local position.")]
        [McpParam("rotation", "array", "[x, y, z] local euler angles in degrees.")]
        [McpParam("scale", "array", "[x, y, z] local scale.")]
        [McpParam("components", "array", "Component type names to add, e.g. [\"Rigidbody\", \"AudioSource\"].")]
        static object CreateGameObject(ToolArgs a)
        {
            GameObject go;
            var name = a.RequireStr("name");
            var primitive = a.Str("primitive");
            if (string.IsNullOrEmpty(primitive) || primitive.Equals("empty", StringComparison.OrdinalIgnoreCase))
                go = new GameObject(name);
            else if (Enum.TryParse(primitive, true, out PrimitiveType kind))
            {
                go = GameObject.CreatePrimitive(kind);
                go.name = name;
            }
            else throw new McpToolException("Unknown primitive '" + primitive + "'. Use Cube, Sphere, Capsule, Cylinder, Plane or Quad.");

            Undo.RegisterCreatedObjectUndo(go, "MCP create " + go.name);
            if (a.Has("parent")) Undo.SetTransformParent(go.transform, Targets.Require(a.Str("parent")).transform, "MCP parent");
            if (a.Vec3("position") is Vector3 p) go.transform.localPosition = p;
            if (a.Vec3("rotation") is Vector3 r) go.transform.localEulerAngles = r;
            if (a.Vec3("scale") is Vector3 s) go.transform.localScale = s;

            var list = a.List("components");
            if (list != null)
                foreach (var item in list) Undo.AddComponent(go, Targets.ComponentType(Convert.ToString(item)));

            McpReview.Created(go);
            Targets.MarkDirty(go);
            return Targets.Describe(go, true);
        }

        [McpTool("delete_gameobject", "Delete a GameObject and its children from the scene. Undoable in the Editor.", Destructive = true, Undoable = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        static object DeleteGameObject(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var path = Targets.PathOf(go);
            var scene = go.scene;
            AiActivity.TouchGhost(go);
            McpReview.WillDelete(go);
            Undo.DestroyObjectImmediate(go);
            if (go != null) throw new McpToolException("Unity refused to delete " + path + ". The Console says why.");
            Targets.DirtyScene(scene);
            return "Deleted " + path;
        }

        [McpTool("duplicate_gameobject", "Duplicate a GameObject with its children.", Undoable = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("name", "string", "Name of the copy. Default: the original name.")]
        static object DuplicateGameObject(ToolArgs a)
        {
            var source = Targets.Require(a.RequireStr("target"));
            var copy = UnityEngine.Object.Instantiate(source, source.transform.parent);
            copy.name = a.Str("name", source.name);
            Undo.RegisterCreatedObjectUndo(copy, "MCP duplicate " + source.name);
            McpReview.Created(copy);
            Targets.MarkDirty(copy);
            return Targets.Describe(copy, true);
        }

        [McpTool("update_gameobject", "Change the name, active state, tag, layer or static flag of a GameObject.", Undoable = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("name", "string", "New name.")]
        [McpParam("active", "boolean", "Active state.")]
        [McpParam("tag", "string", "Tag (must exist).")]
        [McpParam("layer", "string", "Layer name (must exist).")]
        [McpParam("static", "boolean", "Mark as static or not.")]
        static object UpdateGameObject(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            if (a.Has("tag") && !UnityEditorInternal.InternalEditorUtility.tags.Contains(a.Str("tag")))
                throw new McpToolException("Tag '" + a.Str("tag") + "' is not defined in the Tag Manager. Defined tags: " + string.Join(", ", UnityEditorInternal.InternalEditorUtility.tags) + ".");
            McpReview.WillChange(go);
            Undo.RecordObject(go, "MCP update " + go.name);
            if (a.Has("name")) go.name = a.Str("name");
            if (a.Has("active")) go.SetActive(a.Bool("active"));
            if (a.Has("tag")) go.tag = a.Str("tag");
            if (a.Has("layer"))
            {
                var layer = LayerMask.NameToLayer(a.Str("layer"));
                if (layer < 0) throw new McpToolException("Layer '" + a.Str("layer") + "' is not defined.");
                go.layer = layer;
            }
            if (a.Has("static")) GameObjectUtility.SetStaticEditorFlags(go, a.Bool("static") ? (StaticEditorFlags)(-1) : 0);
            Targets.MarkDirty(go);
            return Targets.Describe(go, true);
        }

        [McpTool("set_transform", "Set position, rotation (euler degrees) and scale of a GameObject. Only the given values change.", Undoable = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("position", "array", "[x, y, z]")]
        [McpParam("rotation", "array", "[x, y, z] euler angles in degrees.")]
        [McpParam("scale", "array", "[x, y, z] local scale.")]
        [McpParam("space", "string", "'local' (default) or 'world' for position and rotation.")]
        static object SetTransform(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var t = go.transform;
            var world = string.Equals(a.Str("space", "local"), "world", StringComparison.OrdinalIgnoreCase);
            McpReview.WillChange(go);
            Undo.RecordObject(t, "MCP transform " + go.name);
            if (a.Vec3("position") is Vector3 p) { if (world) t.position = p; else t.localPosition = p; }
            if (a.Vec3("rotation") is Vector3 r) { if (world) t.eulerAngles = r; else t.localEulerAngles = r; }
            if (a.Vec3("scale") is Vector3 s) t.localScale = s;
            Targets.MarkDirty(go);
            return new Dictionary<string, object>
            {
                { "path", Targets.PathOf(go) },
                { "position", Values.Arr(t.position) },
                { "localPosition", Values.Arr(t.localPosition) },
                { "eulerAngles", Values.Arr(t.eulerAngles) },
                { "localScale", Values.Arr(t.localScale) }
            };
        }

        [McpTool("set_parent", "Reparent a GameObject. Omit parent to move it to the scene root.", Undoable = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("parent", "string", "Path or id of the new parent.")]
        [McpParam("keep_world", "boolean", "Keep the world position (default true).")]
        static object SetParent(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var parent = a.Has("parent") ? Targets.Require(a.Str("parent")) : null;
            if (parent != null && parent.transform.IsChildOf(go.transform))
                throw new McpToolException("A GameObject cannot become a child of itself or of its own children.");
            var keep = a.Bool("keep_world", true);
            McpReview.WillChange(go);
            var wanted = parent != null ? parent.transform : null;
            Undo.SetTransformParent(go.transform, wanted, "MCP reparent " + go.name);
            if (go.transform.parent != wanted) throw new McpToolException("Unity refused to move " + go.name + ". Objects inside a prefab instance cannot be reparented.");
            if (!keep) go.transform.localPosition = Vector3.zero;
            Targets.MarkDirty(go);
            return Targets.Describe(go);
        }

        [McpTool("list_scenes", "List the open scenes and the scenes in the build settings.", ReadOnly = true)]
        static object ListScenes(ToolArgs a)
        {
            Debug.Assert(a != null, "tool arguments are required");
            Debug.Assert(SceneManager.sceneCount >= 0, "the scene count is never negative");
            var open = new List<object>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                open.Add(new Dictionary<string, object>
                {
                    { "name", s.name }, { "path", s.path }, { "loaded", s.isLoaded }, { "dirty", s.isDirty },
                    { "active", s == SceneManager.GetActiveScene() }
                });
            }
            var build = EditorBuildSettings.scenes.Select(s => (object)new Dictionary<string, object> { { "path", s.path }, { "enabled", s.enabled } }).ToList();
            return new Dictionary<string, object> { { "open", open }, { "build", build } };
        }

        [McpTool("open_scene", "Open a scene asset. Refuses to discard unsaved changes unless told to.")]
        [McpParam("path", "string", "Scene asset path, e.g. Assets/Scenes/Main.unity.", true)]
        [McpParam("additive", "boolean", "Open next to the current scenes (default false).")]
        [McpParam("discard_changes", "boolean", "Allow replacing scenes with unsaved changes (default false).")]
        static object OpenScene(ToolArgs a)
        {
            if (Application.isPlaying) throw new McpToolException("Stop Play Mode before opening a scene.");
            var path = AssetPaths.Normalize(a.RequireStr("path"));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) throw new McpToolException("Scene not found: " + path);
            var additive = a.Bool("additive");
            if (!additive && !a.Bool("discard_changes") && Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new McpToolException("The open scenes have unsaved changes. Call save_scene first, or pass discard_changes: true.");
            var scene = EditorSceneManager.OpenScene(path, additive ? OpenSceneMode.Additive : OpenSceneMode.Single);
            return new Dictionary<string, object> { { "name", scene.name }, { "path", scene.path } };
        }

        [McpTool("save_scene", "Save the open scenes, or only the active one.")]
        [McpParam("active_only", "boolean", "Save only the active scene (default false).")]
        static object SaveScene(ToolArgs a)
        {
            if (Application.isPlaying) throw new McpToolException("Scenes cannot be saved in Play Mode.");
            var ok = a.Bool("active_only") ? EditorSceneManager.SaveScene(SceneManager.GetActiveScene()) : EditorSceneManager.SaveOpenScenes();
            if (!ok) throw new McpToolException("Saving failed. Untitled scenes need a path: use create_scene first.");
            return "Saved.";
        }

        [McpTool("create_scene", "Create a new scene and save it at a path.")]
        [McpParam("path", "string", "Where to save, e.g. Assets/Scenes/Level1.unity.", true)]
        [McpParam("empty", "boolean", "Create without the default camera and light (default false).")]
        [McpParam("discard_changes", "boolean", "Allow replacing scenes with unsaved changes (default false).")]
        [McpParam("overwrite", "boolean", "Replace a scene that already exists at this path (default false).")]
        static object CreateScene(ToolArgs a)
        {
            if (Application.isPlaying) throw new McpToolException("Stop Play Mode before creating a scene.");
            var path = AssetPaths.Writable(a.RequireStr("path"));
            if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) throw new McpToolException("A scene path must end with .unity.");
            AssetTools.RefuseToReplace(path, a.Bool("overwrite"));
            if (!a.Bool("discard_changes") && Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new McpToolException("The open scenes have unsaved changes. Call save_scene first, or pass discard_changes: true.");
            AssetTools.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(a.Bool("empty") ? NewSceneSetup.EmptyScene : NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new McpToolException("Could not save the scene at " + path);
            return new Dictionary<string, object> { { "name", scene.name }, { "path", path } };
        }
    }
}
