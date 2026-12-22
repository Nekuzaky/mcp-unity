using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    static class AssetTools
    {
        const int MaxWriteBytes = 2 * 1024 * 1024;

        const int MaxFolderDepth = 64;

        public static void EnsureFolder(string folder)
        {
            folder = AssetPaths.Writable(folder);
            var missing = new Stack<string>();
            var current = folder;
            for (var depth = 0; depth < MaxFolderDepth && !AssetDatabase.IsValidFolder(current); depth++)
            {
                missing.Push(current);
                var parent = Path.GetDirectoryName(current)?.Replace('\\', '/');
                if (string.IsNullOrEmpty(parent) || parent == current) throw new McpToolException("Cannot create folder " + folder);
                current = parent;
            }
            if (!AssetDatabase.IsValidFolder(current)) throw new McpToolException("Folder path is too deep: " + folder);
            CreateFolders(missing);
            Debug.Assert(AssetDatabase.IsValidFolder(folder), "the folder exists after creation");
        }

        static void CreateFolders(Stack<string> missing)
        {
            Debug.Assert(missing != null, "a folder list is required");
            while (missing.Count > 0)
            {
                var next = missing.Pop();
                var parent = Path.GetDirectoryName(next).Replace('\\', '/');
                var created = AssetDatabase.CreateFolder(parent, Path.GetFileName(next));
                if (string.IsNullOrEmpty(created)) throw new McpToolException("Could not create folder " + next);
            }
        }

        public static void RefuseToReplace(string path, bool overwrite)
        {
            if (overwrite || AssetDatabase.GetMainAssetTypeAtPath(path) == null && !File.Exists(AssetPaths.ToDiskPath(path))) return;
            throw new McpToolException(path + " already exists. Pass overwrite: true to replace it, or choose another path.");
        }

        [McpTool("find_assets", "Search project assets with the Project window syntax, e.g. 't:Material Red' or 't:Prefab l:Enemy'.", ReadOnly = true)]
        [McpParam("filter", "string", "AssetDatabase search filter.", true)]
        [McpParam("folders", "array", "Folders to search in, e.g. [\"Assets/Prefabs\"]. Default: the whole project.")]
        [McpParam("limit", "integer", "Maximum results (default 50).")]
        static object FindAssets(ToolArgs a)
        {
            var folders = a.List("folders")?.Select(f => AssetPaths.Normalize(Convert.ToString(f))).ToArray();
            var guids = folders != null && folders.Length > 0
                ? AssetDatabase.FindAssets(a.RequireStr("filter"), folders)
                : AssetDatabase.FindAssets(a.RequireStr("filter"));
            var limit = Mathf.Clamp(a.Int("limit", 50), 1, 1000);
            var rows = guids.Take(limit).Select(g =>
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                return (object)new Dictionary<string, object> { { "path", path }, { "type", AssetDatabase.GetMainAssetTypeAtPath(path)?.Name } };
            }).ToList();
            return new Dictionary<string, object> { { "total", guids.Length }, { "assets", rows } };
        }

        [McpTool("read_text_asset", "Read a text asset such as a C# script, shader, JSON, markdown or a YAML scene.", ReadOnly = true)]
        [McpParam("path", "string", "Asset path.", true)]
        [McpParam("max_chars", "integer", "Truncate after this many characters (default 100000).")]
        static object ReadTextAsset(ToolArgs a)
        {
            var path = AssetPaths.Normalize(a.RequireStr("path"));
            var disk = AssetPaths.ToDiskPath(path);
            if (!File.Exists(disk)) throw new McpToolException("File not found: " + path);
            var text = File.ReadAllText(disk);
            var max = Mathf.Clamp(a.Int("max_chars", 100000), 100, 1000000);
            if (text.Length <= max) return text;
            return text.Substring(0, max) + "\n[truncated: " + (text.Length - max) + " more characters]";
        }

        [McpTool("write_text_asset", "Create a text asset (script, shader, JSON...), or replace one with overwrite: true. Creates missing folders and imports the file. Writing a .cs file triggers a recompile and restarts this server.", Destructive = true)]
        [McpParam("path", "string", "Asset path, e.g. Assets/Scripts/Player.cs.", true)]
        [McpParam("content", "string", "Full file content.", true)]
        [McpParam("overwrite", "boolean", "Replace the file if it already exists (default false).")]
        static object WriteTextAsset(ToolArgs a)
        {
            var path = AssetPaths.Writable(a.RequireStr("path"));
            var content = a.Str("content", string.Empty);
            if (Encoding.UTF8.GetByteCount(content) > MaxWriteBytes) throw new McpToolException("Content is larger than 2 MB.");
            var disk = AssetPaths.ToDiskPath(path);
            var existed = File.Exists(disk);
            if (existed && File.ReadAllText(disk) == content) return path + " already has this content.";
            RefuseToReplace(path, a.Bool("overwrite"));
            Directory.CreateDirectory(Path.GetDirectoryName(disk));
            File.WriteAllText(disk, content, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
            var note = path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? " Scripts will recompile and the server may restart: call get_editor_state until compiling is false, then get_console_logs with level error." : string.Empty;
            return (existed ? "Updated " : "Created ") + path + "." + note;
        }

        [McpTool("create_folder", "Create a folder in the project, including missing parents.")]
        [McpParam("path", "string", "Folder path, e.g. Assets/Prefabs/Enemies.", true)]
        static object CreateFolder(ToolArgs a)
        {
            var path = AssetPaths.Writable(a.RequireStr("path"));
            EnsureFolder(path);
            return "Folder ready: " + path;
        }

        [McpTool("move_asset", "Move or rename an asset.")]
        [McpParam("from", "string", "Current asset path.", true)]
        [McpParam("to", "string", "New asset path.", true)]
        static object MoveAsset(ToolArgs a)
        {
            var from = AssetPaths.Writable(a.RequireStr("from"));
            var to = AssetPaths.Writable(a.RequireStr("to"));
            EnsureFolder(Path.GetDirectoryName(to).Replace('\\', '/'));
            var error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new McpToolException(error);
            return "Moved " + from + " to " + to;
        }

        [McpTool("delete_asset", "Move an asset to the operating system trash.", Destructive = true)]
        [McpParam("path", "string", "Asset path.", true)]
        static object DeleteAsset(ToolArgs a)
        {
            var path = AssetPaths.Writable(a.RequireStr("path"));
            if (path == "Assets") throw new McpToolException("The Assets folder cannot be deleted.");
            if (!AssetDatabase.MoveAssetToTrash(path)) throw new McpToolException("Could not delete " + path);
            return "Moved to trash: " + path;
        }

        [McpTool("refresh_assets", "Import changed files from disk and start compiling scripts if needed.")]
        static object RefreshAssets(ToolArgs a)
        {
            AssetDatabase.Refresh();
            return new Dictionary<string, object> { { "compiling", EditorApplication.isCompiling } };
        }

        [McpTool("create_material", "Create a material asset with the project's default shader or a named one.")]
        [McpParam("path", "string", "Asset path ending in .mat.", true)]
        [McpParam("shader", "string", "Shader name, e.g. Universal Render Pipeline/Lit. Default: the render pipeline's default.")]
        [McpParam("color", "array", "[r, g, b, a] or '#RRGGBB'.")]
        [McpParam("overwrite", "boolean", "Replace the material if it already exists (default false).")]
        static object CreateMaterial(ToolArgs a)
        {
            var path = AssetPaths.Writable(a.RequireStr("path"));
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) throw new McpToolException("A material path must end with .mat.");
            RefuseToReplace(path, a.Bool("overwrite"));
            Shader shader;
            if (a.Has("shader"))
            {
                shader = Shader.Find(a.Str("shader"));
                if (shader == null) throw new McpToolException("Shader not found: " + a.Str("shader"));
            }
            else
            {
                var pipeline = GraphicsSettings.currentRenderPipeline;
                shader = pipeline != null && pipeline.defaultMaterial != null ? pipeline.defaultMaterial.shader : Shader.Find("Standard");
            }
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var material = new Material(shader);
            if (a.ColorValue("color") is Color c) material.color = c;
            AssetDatabase.CreateAsset(material, path);
            return new Dictionary<string, object> { { "path", path }, { "shader", shader.name } };
        }

        [McpTool("instantiate_prefab", "Place a prefab instance in the open scene.", Undoable = true)]
        [McpParam("path", "string", "Prefab asset path.", true)]
        [McpParam("parent", "string", "Path or id of the parent.")]
        [McpParam("position", "array", "[x, y, z] local position.")]
        static object InstantiatePrefab(ToolArgs a)
        {
            var path = AssetPaths.Normalize(a.RequireStr("path"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new McpToolException("Prefab not found: " + path);
            var parent = a.Has("parent") ? Targets.Require(a.Str("parent")).transform : null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(instance, "MCP instantiate " + prefab.name);
            if (a.Vec3("position") is Vector3 p) instance.transform.localPosition = p;
            McpReview.Created(instance);
            Targets.MarkDirty(instance);
            return Targets.Describe(instance, true);
        }

        [McpTool("create_prefab", "Save a scene GameObject as a prefab asset and connect it.")]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("path", "string", "Prefab asset path ending in .prefab.", true)]
        [McpParam("overwrite", "boolean", "Replace the prefab if it already exists (default false).")]
        static object CreatePrefab(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var path = AssetPaths.Writable(a.RequireStr("path"));
            if (!path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) throw new McpToolException("A prefab path must end with .prefab.");
            RefuseToReplace(path, a.Bool("overwrite"));
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction);
            if (saved == null) throw new McpToolException("Could not create the prefab at " + path);
            return "Created " + path;
        }
    }
}
