using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    [Overlay(typeof(SceneView), "ravenlink-status", "RavenLink", true)]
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
            var width = GUILayout.Width(214f);
            DrawTitle(width);
            DrawAccess(width);
            DrawActivity(width);
            DrawReview(width);
            DrawToggles(width);
        }

        static void DrawTitle(GUILayoutOption width)
        {
            var server = McpServer.Instance;
            GUILayout.BeginHorizontal(width);
            var logo = McpIcons.Logo;
            var logoRect = GUILayoutUtility.GetRect(18f, 18f, GUILayout.Width(18f), GUILayout.Height(18f));
            if (logo != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(logoRect, logo, ScaleMode.ScaleToFit);
            GUILayout.Label("RavenLink", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            var statusRect = GUILayoutUtility.GetRect(12f, 18f, GUILayout.Width(12f), GUILayout.Height(18f));
            Icon(new Rect(statusRect.x, statusRect.y + 5f, 8f, 8f), "circle-fill", server.Running ? Good : Bad);
            GUILayout.Label(server.Running ? ":" + server.Port : "stopped", EditorStyles.miniLabel);
            GUILayout.EndHorizontal();
        }

        static void DrawAccess(GUILayoutOption width)
        {
            var level = McpSettings.Access;
            var color = level == AccessLevel.Full ? Warn : level == AccessLevel.ReadOnly ? AccentLight : Good;
            GUILayout.BeginHorizontal(width);
            var lockRect = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f), GUILayout.Height(16f));
            Icon(new Rect(lockRect.x, lockRect.y + 1f, 13f, 13f), level == AccessLevel.Full ? "unlock-fill" : level == AccessLevel.ReadOnly ? "lock-fill" : "shield-lock-fill", color);
            GUILayout.Label(level == AccessLevel.Full ? "Full access" : level == AccessLevel.ReadOnly ? "Read-only" : "Standard", EditorStyles.miniLabel);
            GUILayout.EndHorizontal();
        }

        static void DrawActivity(GUILayoutOption width)
        {
            var working = AiActivity.Working;
            var pulse = working ? 0.55f + 0.45f * Mathf.Sin((float)EditorApplication.timeSinceStartup * 9f) : 1f;
            var tint = working ? new Color(Accent.r, Accent.g, Accent.b, pulse) : new Color(0.62f, 0.63f, 0.68f, 1f);
            GUILayout.BeginHorizontal(width);
            var bolt = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f), GUILayout.Height(16f));
            Icon(new Rect(bolt.x, bolt.y + 1f, 13f, 13f), working ? "lightning-charge-fill" : "crosshair", tint);
            GUILayout.Label(Describe(working), EditorStyles.miniLabel);
            GUILayout.EndHorizontal();
        }

        static void DrawReview(GUILayoutOption width)
        {
            if (McpReview.Pending) GUILayout.Label(McpReview.Changes.Count + " to review at the bottom of the view", EditorStyles.miniBoldLabel, width);
            using (new EditorGUI.DisabledScope(McpReview.Pending))
            {
                var wanted = GUILayout.Toggle(McpSettings.ReviewChanges, " Review AI changes", EditorStyles.miniButton, width);
                if (wanted != McpSettings.ReviewChanges) McpSettings.ReviewChanges = wanted;
            }
        }

        static void DrawToggles(GUILayoutOption width)
        {
            Debug.Assert(width != null, "toggles need a width");
            EditorGUI.BeginChangeCheck();
            var show = GUILayout.Toggle(McpSettings.ShowAiActivity, " Show the AI at work", EditorStyles.miniButton, width);
            var cinematic = GUILayout.Toggle(McpSettings.CinematicAi, " Cinematic effects", EditorStyles.miniButton, width);
            var follow = GUILayout.Toggle(McpSettings.FollowAi, " Follow with the camera", EditorStyles.miniButton, width);
            if (!EditorGUI.EndChangeCheck()) return;
            McpSettings.ShowAiActivity = show;
            McpSettings.CinematicAi = cinematic;
            McpSettings.FollowAi = follow;
        }

        static string Describe(bool working)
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

        static void Icon(Rect rect, string name, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = McpIcons.Bootstrap(name);
            if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        }
    }
}
