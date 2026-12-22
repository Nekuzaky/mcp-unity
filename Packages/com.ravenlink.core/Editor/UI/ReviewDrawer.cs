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
        static GUIStyle tag;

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
            var tint = AiSceneDrawer.KindColor(change.Kind == ReviewKind.Created ? AiActivity.Kind.Create : AiActivity.Kind.Property);
            if (change.Kind == ReviewKind.Created) DrawShape(McpReview.Capture(target), Faded(tint, 0.28f));
            if (moved) DrawBefore(change, bounds);
            Handles.color = Faded(tint, 0.95f);
            Handles.DrawWireCube(bounds.center, bounds.size * 1.03f);
            Label(bounds, (change.Kind == ReviewKind.Created ? "new  " : moved ? "moved  " : "changed  ") + target.name, tint);
        }

        static void DrawBefore(ReviewChange change, Bounds now)
        {
            var tint = AiSceneDrawer.KindColor(AiActivity.Kind.Edit);
            DrawShape(change.Shape, Faded(tint, 0.55f));
            Handles.color = Faded(tint, 0.9f);
            Handles.DrawWireCube(change.Before.center, change.Before.size);
            Handles.DrawDottedLine(change.Before.center, now.center, 4f);
        }

        static void DrawGone(ReviewChange change)
        {
            var tint = AiSceneDrawer.KindColor(AiActivity.Kind.Delete);
            if (change.Before.size == Vector3.zero) return;
            DrawShape(change.Shape, Faded(tint, 0.55f));
            Handles.color = Faded(tint, 0.95f);
            Handles.DrawWireCube(change.Before.center, change.Before.size * 1.03f);
            Label(change.Before, "deleted  " + change.Name, tint);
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

        static Color Faded(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        static void Label(Bounds bounds, string text, Color color)
        {
            tag.normal.textColor = color;
            var lift = 0.18f * HandleUtility.GetHandleSize(bounds.center);
            Handles.Label(new Vector3(bounds.center.x, bounds.max.y + lift, bounds.center.z), text, tag);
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
            panelBackground = AiSceneHud.MakeRounded(12, new Color(0.075f, 0.082f, 0.102f, 0.95f), new Color32(0x5b, 0x8f, 0xd6, 255));
            acceptBackground = AiSceneHud.MakeRounded(8, new Color32(0x5f, 0xd0, 0x8a, 255), new Color32(0x5f, 0xd0, 0x8a, 255));
            rejectBackground = AiSceneHud.MakeRounded(8, new Color32(0x2a, 0x1b, 0x20, 255), new Color32(0xe5, 0x6b, 0x6b, 255));
            panel = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            panel.normal.background = panelBackground;
            title = Text(14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            detail = Text(12, FontStyle.Normal, new Color(0.75f, 0.8f, 0.9f), TextAnchor.MiddleLeft);
            accept = Button(acceptBackground, new Color32(0x0d, 0x1f, 0x14, 255));
            reject = Button(rejectBackground, new Color32(0xf0, 0x90, 0x90, 255));
            tag = Text(11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            tag.padding = new RectOffset(8, 8, 3, 3);
            tag.normal.background = panelBackground;
            tag.border = new RectOffset(12, 12, 12, 12);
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
