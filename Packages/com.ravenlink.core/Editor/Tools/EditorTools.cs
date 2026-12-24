using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    static class EditorTools
    {
        static readonly string[] BlockedMenus = { "File/Quit", "File/Exit" };

        [McpTool("get_editor_state", "Report Unity version, project, play and compile state, active scene and selection. Call this when a request fails or after writing scripts.", ReadOnly = true)]
        static object GetEditorState(ToolArgs a)
        {
            Debug.Assert(a != null, "tool arguments are required");
            Debug.Assert(McpInfo.Version != null, "the server version is known");
            var scene = SceneManager.GetActiveScene();
            return new Dictionary<string, object>
            {
                { "unity_version", Application.unityVersion },
                { "project", Application.productName },
                { "project_path", System.IO.Path.GetDirectoryName(Application.dataPath) },
                { "platform", EditorUserBuildSettings.activeBuildTarget.ToString() },
                { "playing", EditorApplication.isPlaying },
                { "paused", EditorApplication.isPaused },
                { "compiling", EditorApplication.isCompiling },
                { "updating_assets", EditorApplication.isUpdating },
                { "script_compilation_failed", EditorUtility.scriptCompilationFailed },
                { "review", ReviewState() },
                { "active_scene", new Dictionary<string, object> { { "name", scene.name }, { "path", scene.path }, { "dirty", scene.isDirty } } },
                { "selection", Selection.gameObjects.Select(g => Targets.PathOf(g)).ToList() },
                { "server_version", McpInfo.Version },
                { "ignored_errors", McpLog.IgnoredCount },
                { "last_issue", McpLog.LastIssue }
            };
        }

        static Dictionary<string, object> ReviewState()
        {
            return new Dictionary<string, object>
            {
                { "enabled", McpSettings.ReviewChanges },
                { "pending", McpReview.Changes.Count },
                { "last_decision", McpReview.LastDecision }
            };
        }

        [McpTool("play_mode", "Enter, leave, pause or step Play Mode. Entering Play Mode can reload scripts and restart this server: wait and call get_editor_state.")]
        [McpParam("action", "string", "play, stop, pause, resume or step.", true)]
        static object PlayMode(ToolArgs a)
        {
            switch (a.RequireStr("action").ToLowerInvariant())
            {
                case "play": EditorApplication.isPlaying = true; break;
                case "stop": EditorApplication.isPlaying = false; break;
                case "pause": EditorApplication.isPaused = true; break;
                case "resume": EditorApplication.isPaused = false; break;
                case "step": EditorApplication.Step(); break;
                default: throw new McpToolException("action must be play, stop, pause, resume or step.");
            }
            return "Requested. The Editor switches on its next tick: call get_editor_state to see where it is.";
        }

        [McpTool("get_console_logs", "Read recent Console messages captured since the Editor last reloaded scripts.", ReadOnly = true)]
        [McpParam("count", "integer", "How many of the latest entries (default 50).")]
        [McpParam("level", "string", "all (default), error, warning or log.")]
        [McpParam("contains", "string", "Only messages containing this text.")]
        [McpParam("include_stack", "boolean", "Include stack traces (default false).")]
        static object GetConsoleLogs(ToolArgs a)
        {
            Debug.Assert(a != null, "tool arguments are required");
            Debug.Assert(ConsoleBuffer.Snapshot() != null, "the console buffer exists");
            var level = a.Str("level", "all").ToLowerInvariant();
            var contains = a.Str("contains");
            var stacks = a.Bool("include_stack");
            var entries = ConsoleBuffer.Snapshot().Where(e =>
            {
                if (contains != null && e.Message.IndexOf(contains, StringComparison.OrdinalIgnoreCase) < 0) return false;
                switch (level)
                {
                    case "error": return e.Type == LogType.Error || e.Type == LogType.Exception || e.Type == LogType.Assert;
                    case "warning": return e.Type == LogType.Warning;
                    case "log": return e.Type == LogType.Log;
                    default: return true;
                }
            }).ToList();

            var count = Mathf.Clamp(a.Int("count", 50), 1, 500);
            var rows = entries.Skip(Math.Max(0, entries.Count - count)).Select(e =>
            {
                var row = new Dictionary<string, object>
                {
                    { "time", e.Time.ToString("HH:mm:ss.fff") },
                    { "type", e.Type.ToString() },
                    { "message", e.Message }
                };
                if (stacks) row["stack"] = e.Stack;
                return (object)row;
            }).ToList();
            return new Dictionary<string, object> { { "matched", entries.Count }, { "entries", rows } };
        }

        [McpTool("clear_console", "Clear the Unity Console and the captured log buffer.")]
        static object ClearConsole(ToolArgs a)
        {
            ConsoleBuffer.Clear();
            var type = Type.GetType("UnityEditor.LogEntries, UnityEditor.dll");
            type?.GetMethod("Clear")?.Invoke(null, null);
            return "Console cleared.";
        }

        [McpTool("execute_menu_item", "Run an Editor menu item by its path, e.g. 'Assets/Refresh' or 'GameObject/Align With View'.")]
        [McpParam("path", "string", "Menu path.", true)]
        static object ExecuteMenuItem(ToolArgs a)
        {
            var path = a.RequireStr("path");
            if (BlockedMenus.Any(b => path.StartsWith(b, StringComparison.OrdinalIgnoreCase))) throw new McpToolException("This menu item is blocked.");
            if (!EditorApplication.ExecuteMenuItem(path)) throw new McpToolException("Menu item not found or disabled: " + path);
            return "Executed " + path;
        }

        [McpTool("get_selection", "Return the GameObjects currently selected in the Editor.", ReadOnly = true)]
        static object GetSelection(ToolArgs a)
        {
            return new Dictionary<string, object> { { "objects", Selection.gameObjects.Select(g => (object)Targets.Describe(g)).ToList() } };
        }

        [McpTool("set_selection", "Select GameObjects in the Editor, or assets by path.", Undoable = true)]
        [McpParam("targets", "array", "Paths or ids of GameObjects, or asset paths. Empty to clear.", true)]
        static object SetSelection(ToolArgs a)
        {
            var list = a.List("targets") ?? new List<object>();
            var objects = list.Select(t => Targets.ResolveObject(Convert.ToString(t))).Where(o => o != null).ToArray();
            Selection.objects = objects;
            return "Selected " + objects.Length + " object(s).";
        }

        [McpTool("run_batch", "Run up to 100 tool calls in one request, in order: one round trip, one undo step, one line in the activity list. All or nothing: if a step fails, the earlier ones are undone. Only read-only and reviewable tools can be steps. A later step can address what an earlier one created by its name or path.", Destructive = true, Undoable = true)]
        [McpParam("steps", "array", "The calls, e.g. [{\"tool\": \"create_gameobject\", \"args\": {\"name\": \"Step_01\", \"primitive\": \"Cube\"}}].", true)]
        static object RunBatch(ToolArgs a)
        {
            if (a.RunSteps == null) throw new McpToolException("run_batch only runs through the RavenLink server.");
            return a.RunSteps(a.List("steps"));
        }

        [McpTool("undo", "Undo or redo the last Editor action.")]
        [McpParam("action", "string", "undo (default) or redo.")]
        static object UndoRedo(ToolArgs a)
        {
            if (string.Equals(a.Str("action", "undo"), "redo", StringComparison.OrdinalIgnoreCase)) Undo.PerformRedo();
            else Undo.PerformUndo();
            return "Done. Current group: " + Undo.GetCurrentGroupName();
        }

        [McpTool("screenshot", "Render the scene to an image. Returns a PNG you can look at.", ReadOnly = true)]
        [McpParam("source", "string", "'game' for the main camera (default), 'scene' for the Scene view, or a Camera GameObject name.")]
        [McpParam("width", "integer", "Pixels, 64 to 2048 (default 960).")]
        [McpParam("height", "integer", "Pixels, 64 to 2048 (default 540).")]
        static object Screenshot(ToolArgs a)
        {
            var width = Mathf.Clamp(a.Int("width", 960), 64, 2048);
            var height = Mathf.Clamp(a.Int("height", 540), 64, 2048);
            Debug.Assert(width >= 64 && width <= 2048, "width was clamped");
            Debug.Assert(a != null, "tool arguments are required");
            var camera = PickCamera(a.Str("source", "game"));

            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                return ToolResult.Image(texture.EncodeToPNG(), "image/png");
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        static Camera PickCamera(string source)
        {
            if (string.Equals(source, "scene", StringComparison.OrdinalIgnoreCase))
            {
                var view = SceneView.lastActiveSceneView;
                if (view == null || view.camera == null) throw new McpToolException("No Scene view is open. Open one from Window > General > Scene.");
                return view.camera;
            }
            if (string.Equals(source, "game", StringComparison.OrdinalIgnoreCase))
            {
                var main = Camera.main;
                if (main != null) return main;
                var any = Targets.AllObjects(false).Select(g => g.GetComponent<Camera>()).FirstOrDefault(c => c != null && c.enabled);
                if (any == null) throw new McpToolException("The open scenes have no enabled camera.");
                return any;
            }
            var go = Targets.Require(source);
            var cam = go.GetComponent<Camera>();
            if (cam == null) throw new McpToolException(go.name + " has no Camera component.");
            return cam;
        }
    }
}
