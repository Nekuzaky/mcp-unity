using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    [InitializeOnLoad]
    static class ReviewDrawer
    {
        public const string HologramShader = "Hidden/RavenLink/Hologram";
        const int MaxDrawn = 60;
        const float PanelWidth = 440f;
        const float PanelHeight = 112f;

        static Material hologram;
        static Texture2D panelBackground;
        static Texture2D acceptBackground;
        static Texture2D rejectBackground;
        static GUIStyle panel;
        static GUIStyle title;
        static GUIStyle detail;
        static GUIStyle accept;
        static GUIStyle reject;

        static ReviewDrawer()
        {
            SceneView.duringSceneGui += OnScene;
        }

        static void OnScene(SceneView view)
        {
            if (!McpReview.Pending) return;
            EnsureStyles();
            if (Event.current.type == EventType.Repaint) DrawChanges();
            DrawPanel(view);
        }

        static void DrawChanges()
        {
            var color = Handles.color;
            var test = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            var changes = McpReview.Changes;
            for (var i = Mathf.Max(0, changes.Count - MaxDrawn); i < changes.Count; i++) Draw(changes[i]);
            Handles.color = color;
            Handles.zTest = test;
        }

        static void Draw(ReviewChange change)
        {
            var target = change.Target;
            if (change.Kind == ReviewKind.Deleted)
            {
                DrawGone(change);
                return;
            }
            if (target == null) return;
            var bounds = AiActivity.BoundsOf(target);
            var moved = change.Kind == ReviewKind.Changed && !change.Unlisted && target.transform.localToWorldMatrix != change.Placement;
            var created = change.Kind == ReviewKind.Created;
            if (created) DrawShape(McpReview.Capture(target), new Color(1f, 1f, 1f, 0.28f));
            if (moved) DrawBefore(change, bounds);
            AiSceneDrawer.Box(new Bounds(bounds.center, bounds.size * 1.03f), 1f, false);
            Label(bounds, (created ? "+ new  " : moved ? "~ moved  " : "= changed  ") + target.name, false);
        }

        static void DrawBefore(ReviewChange change, Bounds now)
        {
            DrawShape(change.Shape, new Color(0.6f, 0.6f, 0.6f, 0.5f));
            AiSceneDrawer.Box(change.Before, 0.8f, true);
            AiSceneDrawer.Link(change.Before.center, now.center, 1f);
        }

        static void DrawGone(ReviewChange change)
        {
            if (change.Before.size == Vector3.zero) return;
            DrawShape(change.Shape, new Color(0.05f, 0.05f, 0.05f, 0.55f));
            AiSceneDrawer.Box(new Bounds(change.Before.center, change.Before.size * 1.03f), 1f, true);
            Label(change.Before, "x deleted  " + change.Name, true);
        }

        static void DrawShape(List<GhostPart> shape, Color color)
        {
            if (hologram == null)
            {
                var shader = Shader.Find(HologramShader);
                if (shader == null) return;
                hologram = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (shape == null) return;
            hologram.SetColor("_Color", color);
            if (!hologram.SetPass(0)) return;
            foreach (var part in shape)
                for (var s = 0; part.Mesh != null && s < part.Mesh.subMeshCount; s++) Graphics.DrawMeshNow(part.Mesh, part.Matrix, s);
        }

        static void Label(Bounds bounds, string text, bool removed)
        {
            var lift = 0.18f * HandleUtility.GetHandleSize(bounds.center);
            Handles.Label(new Vector3(bounds.center.x, bounds.max.y + lift, bounds.center.z), text, AiSceneDrawer.Tag(removed));
        }

        static void DrawPanel(SceneView view)
        {
            var scale = EditorGUIUtility.pixelsPerPoint;
            var width = view.camera != null ? view.camera.pixelWidth / scale : view.position.width;
            var height = view.camera != null ? view.camera.pixelHeight / scale : view.position.height;
            var rect = new Rect((width - PanelWidth) * 0.5f, height - PanelHeight - 14f, PanelWidth, PanelHeight);
            Handles.BeginGUI();
            GUI.Box(rect, GUIContent.none, panel);
            GUI.Label(new Rect(rect.x + 18f, rect.y + 10f, rect.width - 36f, 22f), "AI changes waiting for you", title);
            GUI.Label(new Rect(rect.x + 18f, rect.y + 34f, rect.width - 36f, 18f), Summary(), detail);
            DrawButtons(rect);
            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition)) Event.current.Use();
            Handles.EndGUI();
        }

        static void DrawButtons(Rect rect)
        {
            var playing = McpReview.Playing;
            var half = (rect.width - 46f) * 0.5f;
            var left = new Rect(rect.x + 18f, rect.yMax - 48f, half, 34f);
            var right = new Rect(left.xMax + 10f, left.y, half, 34f);
            using (new EditorGUI.DisabledScope(playing))
            {
                if (GUI.Button(left, "Reject", reject)) AskToReject();
                if (GUI.Button(right, playing ? "Stop Play Mode to decide" : "Accept", accept)) McpReview.Accept();
            }
        }

        public static void AskToReject()
        {
            NextUpdate.Run(() =>
            {
                var sure = EditorUtility.DisplayDialog("Reject the AI's changes?",
                    "Everything done in this Editor since the first pending change is undone, including your own edits. This cannot be redone.",
                    "Reject", "Keep reviewing");
                if (sure) McpReview.Reject();
            });
        }

        public static string Summary()
        {
            var changes = McpReview.Changes;
            var parts = new[]
            {
                Counted(changes.Count(c => c.Kind == ReviewKind.Created), "new"),
                Counted(changes.Count(c => c.Kind == ReviewKind.Changed), "changed"),
                Counted(changes.Count(c => c.Kind == ReviewKind.Deleted), "deleted")
            };
            var names = string.Join(", ", changes.Select(c => c.Name).Distinct().Take(3));
            return string.Join("  ·  ", parts.Where(p => p != null)) + "     " + names + (changes.Count > 3 ? "…" : string.Empty);
        }

        static string Counted(int count, string word)
        {
            return count == 0 ? null : count + " " + word;
        }

        static void EnsureStyles()
        {
            if (panel != null && panelBackground != null && acceptBackground != null) return;
            panelBackground = AiSceneHud.MakeRounded(12, new Color(0f, 0f, 0f, 0.95f), Color.white);
            acceptBackground = AiSceneHud.MakeRounded(8, Color.white, Color.white);
            rejectBackground = AiSceneHud.MakeRounded(8, Color.black, Color.white);
            panel = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            panel.normal.background = panelBackground;
            title = Text(14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            detail = Text(12, FontStyle.Normal, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleLeft);
            accept = Button(acceptBackground, Color.black);
            reject = Button(rejectBackground, Color.white);
        }

        static GUIStyle Text(int size, FontStyle weight, Color color, TextAnchor anchor)
        {
            var style = new GUIStyle(EditorStyles.label) { fontSize = size, fontStyle = weight, alignment = anchor, clipping = TextClipping.Clip };
            style.normal.textColor = color;
            return style;
        }

        static GUIStyle Button(Texture2D background, Color color)
        {
            var style = new GUIStyle { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = new RectOffset(8, 8, 8, 8) };
            style.normal.background = background;
            style.normal.textColor = color;
            style.hover.background = background;
            style.hover.textColor = color;
            style.active.background = background;
            style.active.textColor = color;
            return style;
        }
    }
}
