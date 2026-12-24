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
        static GUIStyle glyph;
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
            var previous = GUI.color;
            GUI.color = Color.white;
            pill.Draw(rect, GUIContent.none, false, false, false, false);
            DrawPulse(new Rect(rect.x + 16f, rect.center.y - 5f, 10f, 10f), working);
            var title = working ? "AI  " + AiActivity.Tool : "AI  idle";
            var target = working && !string.IsNullOrEmpty(AiActivity.Target) ? "   >   " + AiActivity.Target : string.Empty;
            GUI.Label(new Rect(rect.x + 36f, rect.y, rect.width - 44f, rect.height), title + target, bigText);
            GUI.color = previous;
        }

        static void DrawPulse(Rect square, bool working)
        {
            if (!working)
            {
                Outline(square, Color.white);
                return;
            }
            var pulse = 0.5f + 0.5f * Mathf.Sin((float)AiActivity.Now * 9f);
            EditorGUI.DrawRect(square, new Color(1f, 1f, 1f, 0.3f + 0.7f * pulse));
        }

        static void Outline(Rect rect, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), color);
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
                var age = AiActivity.Now - feed[i].Time;
                var alpha = Mathf.Clamp01(1f - (float)(age / AiActivity.FeedLifetime));
                if (alpha <= 0f) continue;
                DrawRow(new Rect(first.x, first.y + row * (RowHeight + 4f), first.width, RowHeight), feed[i], alpha);
                row++;
            }
            GUI.color = previous;
        }

        static void DrawRow(Rect rect, AiActivity.FeedItem item, float alpha)
        {
            Debug.Assert(item != null, "a feed row needs an item");
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.9f);
            pill.Draw(rect, GUIContent.none, false, false, false, false);
            var removed = item.Kind == AiActivity.Kind.Delete;
            var badge = new Rect(rect.x + 10f, rect.center.y - 8f, 16f, 16f);
            if (removed) EditorGUI.DrawRect(badge, Color.white);
            else Outline(badge, new Color(1f, 1f, 1f, 0.6f));
            glyph.normal.textColor = removed ? Color.black : Color.white;
            GUI.Label(badge, item.Tool == BatchRun.ToolName ? "#" : AiSceneDrawer.Glyph(item.Kind), glyph);
            var text = item.Tool + (string.IsNullOrEmpty(item.Target) ? string.Empty : "   " + item.Target);
            GUI.Label(new Rect(rect.x + 34f, rect.y, rect.width - 42f, rect.height), text, smallText);
        }

        static void EnsureStyles()
        {
            if (pill != null && background != null) return;
            background = MakeRounded(12, new Color(0f, 0f, 0f, 0.92f), new Color(1f, 1f, 1f, 0.6f));
            pill = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            pill.normal.background = background;
            bigText = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
            bigText.normal.textColor = Color.white;
            smallText = new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            smallText.normal.textColor = Color.white;
            glyph = new GUIStyle(EditorStyles.boldLabel) { fontSize = 11, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(0, 0, 0, 0) };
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
