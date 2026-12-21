using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    [InitializeOnLoad]
    static class AiSceneDrawer
    {
        static readonly Color Accent = new Color32(0x5b, 0x8f, 0xd6, 255);
        static readonly Color AccentLight = new Color32(0xa9, 0xc8, 0xf2, 255);
        const double RepaintSpacing = 0.04;
        static double lastRepaint;
        static GUIStyle label;
        static Texture2D labelBackground;

        static AiSceneDrawer()
        {
            SceneView.duringSceneGui += Draw;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!AiActivity.Enabled || AiActivity.Marks.Count == 0) return;
            var now = EditorApplication.timeSinceStartup;
            if (now - lastRepaint < RepaintSpacing) return;
            lastRepaint = now;
            AiActivity.Prune();
            SceneView.RepaintAll();
        }

        static void Draw(SceneView view)
        {
            if (!AiActivity.Enabled || Event.current.type != EventType.Repaint) return;
            var marks = AiActivity.Marks;
            if (marks.Count == 0) return;

            var now = AiActivity.Now;
            var previousColor = Handles.color;
            var previousTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;

            for (var i = 0; i < marks.Count; i++)
            {
                var mark = marks[i];
                if (mark.Target == null) continue;
                var age = now - mark.Start;
                var fade = age < 3.5 ? 1f : Mathf.Clamp01((float)(1.0 - (age - 3.5) / (AiActivity.Lifetime - 3.5)));
                if (fade <= 0f) continue;

                var bounds = AiActivity.BoundsOf(mark.Target);
                var pulse = age < 0.8 ? (float)(1.0 - age / 0.8) : 0f;
                var size = bounds.size * (1.04f + pulse * 0.4f);

                Handles.color = new Color(Accent.r, Accent.g, Accent.b, fade * (0.55f + pulse * 0.45f));
                Handles.DrawWireCube(bounds.center, size);
                Handles.color = new Color(AccentLight.r, AccentLight.g, AccentLight.b, fade * 0.9f);
                Corners(bounds.center, bounds.size * 1.04f);

                EnsureStyle();
                label.normal.textColor = new Color(AccentLight.r, AccentLight.g, AccentLight.b, fade);
                Handles.Label(bounds.center + Vector3.up * (bounds.extents.y + 0.12f * HandleUtility.GetHandleSize(bounds.center)), "AI  " + mark.Tool, label);
            }

            Handles.color = previousColor;
            Handles.zTest = previousTest;
        }

        static void Corners(Vector3 center, Vector3 size)
        {
            var half = size * 0.5f;
            var arm = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.22f;
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sy = -1; sy <= 1; sy += 2)
            for (var sz = -1; sz <= 1; sz += 2)
            {
                var corner = center + new Vector3(half.x * sx, half.y * sy, half.z * sz);
                Handles.DrawLine(corner, corner - new Vector3(arm * sx, 0f, 0f), 2f);
                Handles.DrawLine(corner, corner - new Vector3(0f, arm * sy, 0f), 2f);
                Handles.DrawLine(corner, corner - new Vector3(0f, 0f, arm * sz), 2f);
            }
        }

        static void EnsureStyle()
        {
            if (labelBackground == null)
            {
                labelBackground = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                labelBackground.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.11f, 0.82f));
                labelBackground.Apply();
                label = null;
            }
            if (label != null) return;
            label = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 3, 3)
            };
            label.normal.background = labelBackground;
        }
    }

    [Overlay(typeof(SceneView), "mcp-unity-status", "MCP Unity", true)]
    public sealed class McpStatusOverlay : IMGUIOverlay
    {
        static readonly Color Good = new Color32(0x5f, 0xd0, 0x8a, 255);
        static readonly Color Bad = new Color32(0xe5, 0x6b, 0x6b, 255);
        static readonly Color Warn = new Color32(0xe6, 0xb9, 0x56, 255);
        static readonly Color Accent = new Color32(0x5b, 0x8f, 0xd6, 255);
        static readonly Color AccentLight = new Color32(0xa9, 0xc8, 0xf2, 255);
        double nextRepaint;

        public override void OnCreated()
        {
            EditorApplication.update += Tick;
        }

        public override void OnWillBeDestroyed()
        {
            EditorApplication.update -= Tick;
        }

        void Tick()
        {
            if (!displayed) return;
            var now = EditorApplication.timeSinceStartup;
            if (now < nextRepaint) return;
            nextRepaint = now + (AiActivity.Working ? 0.08 : 0.5);
            rootVisualElement?.Query<IMGUIContainer>().ForEach(c => c.MarkDirtyRepaint());
        }

        public override void OnGUI()
        {
            var server = McpServer.Instance;
            var width = GUILayout.Width(214f);

            GUILayout.BeginHorizontal(width);
            Dot(new Rect(0, 0, 0, 0), Color.clear);
            var logo = McpIcons.Logo;
            var logoRect = GUILayoutUtility.GetRect(18f, 18f, GUILayout.Width(18f), GUILayout.Height(18f));
            if (logo != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(logoRect, logo, ScaleMode.ScaleToFit);
            GUILayout.Label("MCP Unity", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            var statusRect = GUILayoutUtility.GetRect(12f, 18f, GUILayout.Width(12f), GUILayout.Height(18f));
            Dot(new Rect(statusRect.x, statusRect.y + 5f, 8f, 8f), server.Running ? Good : Bad);
            GUILayout.Label(server.Running ? ":" + server.Port : "stopped", EditorStyles.miniLabel);
            GUILayout.EndHorizontal();

            var level = McpSettings.Access;
            var levelColor = level == AccessLevel.Full ? Warn : level == AccessLevel.ReadOnly ? AccentLight : Good;
            GUILayout.BeginHorizontal(width);
            var lockRect = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f), GUILayout.Height(16f));
            Icon(new Rect(lockRect.x, lockRect.y + 1f, 13f, 13f), level == AccessLevel.Full ? "unlock-fill" : level == AccessLevel.ReadOnly ? "lock-fill" : "shield-lock-fill", levelColor);
            GUILayout.Label(level == AccessLevel.Full ? "Full access" : level == AccessLevel.ReadOnly ? "Read-only" : "Standard", EditorStyles.miniLabel);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal(width);
            var working = AiActivity.Working;
            var pulse = working ? 0.55f + 0.45f * Mathf.Sin((float)EditorApplication.timeSinceStartup * 9f) : 1f;
            var tint = working ? new Color(Accent.r, Accent.g, Accent.b, pulse) : new Color(0.62f, 0.63f, 0.68f, 1f);
            var bolt = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f), GUILayout.Height(16f));
            Icon(new Rect(bolt.x, bolt.y + 1f, 13f, 13f), working ? "lightning-charge-fill" : "crosshair", tint);
            GUILayout.Label(Activity(working), EditorStyles.miniLabel);
            GUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            var show = GUILayout.Toggle(McpSettings.ShowAiActivity, " Show the AI at work", EditorStyles.miniButtonLeft, width);
            var follow = GUILayout.Toggle(McpSettings.FollowAi, " Follow with the camera", EditorStyles.miniButtonRight, width);
            if (EditorGUI.EndChangeCheck())
            {
                McpSettings.ShowAiActivity = show;
                McpSettings.FollowAi = follow;
            }
        }

        static string Activity(bool working)
        {
            if (working) return "AI working: " + AiActivity.Tool;
            if (AiActivity.HasHistory) return "Idle, last: " + AiActivity.Tool + " " + Ago(AiActivity.SecondsSinceLast);
            return "Waiting for the AI";
        }

        static string Ago(double seconds)
        {
            if (seconds < 60) return (int)seconds + " s ago";
            if (seconds < 3600) return (int)(seconds / 60) + " min ago";
            return (int)(seconds / 3600) + " h ago";
        }

        static void Dot(Rect rect, Color color)
        {
            if (rect.width <= 0f) return;
            Icon(rect, "circle-fill", color);
        }

        static void Icon(Rect rect, string name, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = McpIcons.Bootstrap(name);
            if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        }
    }
}
