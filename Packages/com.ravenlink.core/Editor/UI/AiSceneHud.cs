using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    static class AiSceneHud
    {
        const float IslandWidth = 430f;
        const float IslandHeight = 40f;
        const float RowHeight = 28f;
        const float RowWidth = 360f;
        const int MaxRows = 4;

        static GUIStyle pill;
        static GUIStyle bigText;
        static GUIStyle smallText;
        static Texture2D background;

        public static void Draw(SceneView view)
        {
            Debug.Assert(view != null, "the HUD needs a Scene view");
            if (!AiActivity.Cinematic || Event.current.type != EventType.Repaint) return;
            var working = AiActivity.Working;
            if (!working && AiActivity.Feed.Count == 0) return;

            EnsureStyles();
            Handles.BeginGUI();
            var left = (view.position.width - IslandWidth) * 0.5f;
            DrawIsland(new Rect(left, 16f, IslandWidth, IslandHeight), working);
            DrawFeed(new Rect((view.position.width - RowWidth) * 0.5f, 16f + IslandHeight + 8f, RowWidth, RowHeight));
            Handles.EndGUI();
        }

        static void DrawIsland(Rect rect, bool working)
        {
            Debug.Assert(rect.width > 0f, "the island has a width");
            var kind = AiActivity.HasHistory ? AiActivity.KindOf(AiActivity.Tool) : AiActivity.Kind.Other;
            var color = AiSceneDrawer.KindColor(kind);
            var previous = GUI.color;
            GUI.color = Color.white;
            pill.Draw(rect, GUIContent.none, false, false, false, false);
            var pulse = working ? 0.5f + 0.5f * Mathf.Sin((float)AiActivity.Now * 9f) : 0.35f;
            EditorGUI.DrawRect(new Rect(rect.x + 16f, rect.center.y - 5f, 10f, 10f), new Color(color.r, color.g, color.b, 0.35f + 0.65f * pulse));
            var title = working ? "AI  " + AiActivity.Tool : "AI  idle";
            var target = working && !string.IsNullOrEmpty(AiActivity.Target) ? "   >   " + AiActivity.Target : string.Empty;
            GUI.Label(new Rect(rect.x + 36f, rect.y, rect.width - 44f, rect.height), title + target, bigText);
            GUI.color = previous;
        }

        static void DrawFeed(Rect first)
        {
            Debug.Assert(first.width > 0f, "a feed row has a width");
            var feed = AiActivity.Feed;
            var previous = GUI.color;
            var skip = AiActivity.Busy ? 0 : 1;
            var row = 0;
            for (var i = feed.Count - 1 - skip; i >= 0 && row < MaxRows; i--)
            {
                var item = feed[i];
                var age = AiActivity.Now - item.Time;
                var alpha = Mathf.Clamp01(1f - (float)(age / AiActivity.FeedLifetime));
                if (alpha <= 0f) continue;
                var rect = new Rect(first.x, first.y + row * (RowHeight + 4f), first.width, RowHeight);
                GUI.color = new Color(1f, 1f, 1f, alpha * 0.9f);
                pill.Draw(rect, GUIContent.none, false, false, false, false);
                var kindColor = AiSceneDrawer.KindColor(item.Kind);
                EditorGUI.DrawRect(new Rect(rect.x + 12f, rect.y + 7f, 3f, RowHeight - 14f), new Color(kindColor.r, kindColor.g, kindColor.b, alpha));
                var text = item.Tool + (string.IsNullOrEmpty(item.Target) ? string.Empty : "   " + item.Target);
                smallText.normal.textColor = new Color(0.82f, 0.86f, 0.93f, alpha);
                GUI.Label(new Rect(rect.x + 24f, rect.y, rect.width - 32f, rect.height), text, smallText);
                row++;
            }
            GUI.color = previous;
        }

        static void EnsureStyles()
        {
            if (pill != null && background != null) return;
            background = MakeRounded(12, new Color(0.075f, 0.082f, 0.102f, 0.92f), new Color(0.25f, 0.28f, 0.34f, 0.9f));
            pill = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            pill.normal.background = background;
            bigText = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            bigText.normal.textColor = Color.white;
            smallText = new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        }

        public static Texture2D MakeRounded(int radius, Color fill, Color border)
        {
            Debug.Assert(radius > 0, "a radius is required");
            var size = radius * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = x + 0.5f;
                    var py = y + 0.5f;
                    var dx = px - Mathf.Clamp(px, radius, size - radius);
                    var dy = py - Mathf.Clamp(py, radius, size - radius);
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var outer = Mathf.Clamp01(radius - dist + 0.5f);
                    var inner = Mathf.Clamp01(radius - 1f - dist + 0.5f);
                    var c = Color.Lerp(border, fill, inner);
                    c.a *= outer;
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
