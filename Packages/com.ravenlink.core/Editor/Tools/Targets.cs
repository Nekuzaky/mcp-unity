using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace RavenLink
{
    public static class Targets
    {
        public static List<GameObject> AllObjects(bool includeInactive = true)
        {
            var result = new List<GameObject>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects()) Collect(root, includeInactive, result);
            }
            return result;
        }

        public static List<GameObject> Walk(GameObject root, bool includeInactive)
        {
            var result = new List<GameObject>();
            Collect(root, includeInactive, result);
            return result;
        }

        static void Collect(GameObject root, bool includeInactive, List<GameObject> into)
        {
            Debug.Assert(root != null, "a walk starts from an object");
            Debug.Assert(into != null, "a walk needs a result list");
            var pending = new Stack<Transform>();
            pending.Push(root.transform);
            while (pending.Count > 0)
            {
                var current = pending.Pop();
                if (!includeInactive && !current.gameObject.activeInHierarchy) continue;
                into.Add(current.gameObject);
                for (var i = current.childCount - 1; i >= 0; i--) pending.Push(current.GetChild(i));
            }
        }

        public static string PathOf(GameObject go)
        {
            return new ObjectPaths().Of(go);
        }

        public static string IdOf(Object obj)
        {
            if (obj == null) return null;
            var id = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            var saved = !id.assetGUID.Empty() && (id.targetObjectId != 0 || id.targetPrefabId != 0);
            return saved ? id.ToString() : SessionIds.Of(obj);
        }

        public static GameObject Find(string reference)
        {
            Debug.Assert(reference == null || reference.Length < 4096, "references are small");
            Debug.Assert(SceneManager.sceneCount >= 0, "the scene count is never negative");
            if (string.IsNullOrEmpty(reference)) return null;
            if (reference.StartsWith(SessionIds.Prefix, StringComparison.Ordinal)) return AsGameObject(SessionIds.Find(reference));
            if (reference.StartsWith("GlobalObjectId_", StringComparison.Ordinal))
                return GlobalObjectId.TryParse(reference, out var gid) ? AsGameObject(GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid)) : null;

            var path = reference.Trim('/');
            if (path.Length == 0) return null;
            var matches = ObjectPaths.Matching(path);
            if (matches.Count > 1) throw Ambiguous(reference, matches);
            return matches.Count == 1 ? matches[0] : null;
        }

        static GameObject AsGameObject(Object obj)
        {
            if (obj is GameObject go) return go;
            return obj is Component c ? c.gameObject : null;
        }

        static McpToolException Ambiguous(string reference, List<GameObject> matches)
        {
            var paths = new ObjectPaths();
            var choices = matches.Take(8).Select(g => paths.Of(g) + " (id " + IdOf(g) + ", scene " + g.scene.name + ")");
            var more = matches.Count > 8 ? ", and " + (matches.Count - 8) + " more" : string.Empty;
            return new McpToolException("'" + reference + "' matches " + matches.Count + " objects: " + string.Join("; ", choices) + more + ". Use one of these paths or ids.");
        }

        public static GameObject Require(string reference)
        {
            var go = Find(reference);
            if (go == null) throw new McpToolException("GameObject not found: '" + reference + "'. Use get_hierarchy or find_gameobjects to get a valid path or id.");
            return go;
        }

        public static Object ResolveObject(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return null;
            if (AssetPaths.LooksLikeAssetPath(reference))
            {
                var path = AssetPaths.Normalize(reference);
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null) throw new McpToolException("Asset not found: " + path);
                return asset;
            }
            return Require(reference);
        }

        public static Dictionary<string, object> Describe(GameObject go, bool components = false, ObjectPaths paths = null)
        {
            Debug.Assert(go != null, "a GameObject is required");
            Debug.Assert(go.transform != null, "a GameObject has a transform");
            var d = new Dictionary<string, object>
            {
                { "name", go.name },
                { "path", (paths ?? new ObjectPaths()).Of(go) },
                { "id", IdOf(go) },
                { "active", go.activeSelf },
                { "tag", go.tag },
                { "layer", LayerMask.LayerToName(go.layer) }
            };
            if (components)
                d["components"] = go.GetComponents<Component>().Where(c => c != null).Select(c => (object)c.GetType().Name).ToList();
            return d;
        }

        public static Type ComponentType(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new McpToolException("A component type name is required.");
            var all = TypeCache.GetTypesDerivedFrom<Component>();
            var exact = all.Where(t => t.FullName == name).ToList();
            if (exact.Count == 1) return exact[0];
            var byName = all.Where(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) && !t.IsAbstract).ToList();
            if (byName.Count == 1) return byName[0];
            if (byName.Count > 1)
            {
                var unity = byName.Where(t => t.Namespace != null && t.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal)).ToList();
                if (unity.Count == 1) return unity[0];
                throw new McpToolException("Component type '" + name + "' is ambiguous: " + string.Join(", ", byName.Select(t => t.FullName)) + ". Use the full name.");
            }
            throw new McpToolException("Component type not found: '" + name + "'. Use the class name (Rigidbody) or its full name (UnityEngine.Rigidbody).");
        }

        public static Component FindComponent(GameObject go, string typeName, int index)
        {
            var type = ComponentType(typeName);
            var found = go.GetComponents(type);
            if (found.Length == 0) throw new McpToolException(go.name + " has no " + type.Name + " component.");
            if (index < 0 || index >= found.Length) throw new McpToolException(go.name + " has " + found.Length + " " + type.Name + " components; index " + index + " is out of range.");
            return found[index];
        }

        public static void MarkDirty(Object obj)
        {
            if (obj == null) return;
            AiActivity.Touch(obj);
            EditorUtility.SetDirty(obj);
            if (obj is GameObject go) DirtyScene(go.scene);
            else if (obj is Component c) DirtyScene(c.gameObject.scene);
        }

        public static void DirtyScene(Scene scene)
        {
            if (scene.IsValid() && !Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }
    }

    public static class AssetPaths
    {
        public static bool LooksLikeAssetPath(string s)
        {
            return s.StartsWith("Assets/", StringComparison.Ordinal) || s.StartsWith("Packages/", StringComparison.Ordinal) || s == "Assets";
        }

        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new McpToolException("An asset path is required.");
            var p = path.Replace('\\', '/').Trim();
            if (p.Contains("..") || p.Contains("//") || p.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0)
                throw new McpToolException("Invalid asset path: " + path);
            if (!LooksLikeAssetPath(p)) throw new McpToolException("Asset paths must start with 'Assets/' or 'Packages/': " + path);
            return p.TrimEnd('/');
        }

        public static string Writable(string path)
        {
            var p = Normalize(path);
            if (p.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(p);
                if (info == null || info.source != UnityEditor.PackageManager.PackageSource.Embedded && info.source != UnityEditor.PackageManager.PackageSource.Local)
                    throw new McpToolException("Only the Assets folder and embedded or local packages can be written: " + p);
            }
            return p;
        }

        public static string ToDiskPath(string assetPath)
        {
            var root = System.IO.Path.GetDirectoryName(Application.dataPath);
            var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, assetPath));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new McpToolException("Path escapes the project: " + assetPath);
            return full;
        }
    }
}
