using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    [InitializeOnLoad]
    static class AiSceneDrawer
    {
        const double RepaintSpacing = 0.033;
        const double ScanSeconds = 0.9;
        const double PopSeconds = 0.35;
        const double CursorTravel = 0.3;
        const double CursorSeconds = 2.5;
        const int MaxLabels = 5;

        static readonly Color AccentLight = new Color32(0xa9, 0xc8, 0xf2, 255);
        static readonly Vector3[] Corners = new Vector3[8];
        static readonly Vector3[] Face = new Vector3[4];
        static readonly Vector3[] Loop = new Vector3[5];
        static readonly Vector3[] Pair = new Vector3[2];
        static readonly int[][] Faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
        static readonly int[][] Loops = { new[] { 0, 1, 5, 4, 0 }, new[] { 2, 3, 7, 6, 2 } };
        static readonly int[][] Pillars = { new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 } };
        static double lastRepaint;
        static GUIStyle label;
        static Texture2D labelBackground;

        static AiSceneDrawer()
        {
            SceneView.duringSceneGui += OnScene;
            EditorApplication.update += Tick;
        }

        public static Color KindColor(AiActivity.Kind kind)
        {
            switch (kind)
            {
                case AiActivity.Kind.Create: return new Color32(0x5f, 0xd0, 0x8a, 255);
                case AiActivity.Kind.Edit: return new Color32(0x5b, 0x8f, 0xd6, 255);
                case AiActivity.Kind.Property: return new Color32(0xe6, 0xb9, 0x56, 255);
                case AiActivity.Kind.Delete: return new Color32(0xe5, 0x6b, 0x6b, 255);
                default: return AccentLight;
            }
        }

        static void Tick()
        {
            if (!AiActivity.Enabled || !AiActivity.HasVisuals) return;
            var now = AiActivity.Now;
            if (now - lastRepaint < RepaintSpacing) return;
            lastRepaint = now;
            AiActivity.Prune();
            SceneView.RepaintAll();
        }

        static void OnScene(SceneView view)
        {
            Debug.Assert(view != null, "the Scene view is required");
            if (!AiActivity.Enabled || Event.current.type != EventType.Repaint) return;
            var previousColor = Handles.color;
            var previousTest = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            var now = AiActivity.Now;
            var marks = AiActivity.Marks;
            for (var i = 0; i < marks.Count; i++) DrawMark(marks[i], now, NewerThan(marks, i) < MaxLabels);
            if (AiActivity.Cinematic)
            {
                DrawTrail(now);
                DrawCursor(view, now);
            }
            Handles.color = previousColor;
            Handles.zTest = previousTest;
            AiSceneHud.Draw(view);
        }

        static float Fade(double age)
        {
            return age < 3.5 ? 1f : Mathf.Clamp01((float)(1.0 - (age - 3.5) / (AiActivity.Lifetime - 3.5)));
        }

        static float Pop(double age)
        {
            if (age >= PopSeconds) return 1f;
            var t = 1f - (float)(age / PopSeconds);
            return 1f + 0.5f * t * t;
        }

        static int NewerThan(System.Collections.Generic.IReadOnlyList<AiActivity.Mark> marks, int index)
        {
            var newer = 0;
            for (var i = 0; i < marks.Count; i++)
                if (marks[i].Start > marks[index].Start) newer++;
            return newer;
        }

        static void DrawMark(AiActivity.Mark mark, double now, bool labelled)
        {
            Debug.Assert(mark != null, "a mark is required");
            if (!mark.Ghost && mark.Target == null) return;
            var age = now - mark.Start;
            var fade = Fade(age);
            if (fade <= 0f) return;
            var bounds = mark.Ghost ? mark.GhostBounds : AiActivity.BoundsOf(mark.Target);
            var color = KindColor(mark.Kind);
            var scale = mark.Ghost ? 1f - 0.45f * Mathf.Clamp01((float)(age / 1.2)) : Pop(age) * 1.04f;
            var size = bounds.size * scale;
            FillCorners(bounds.center, size);
            var pulse = 0.5f + 0.5f * Mathf.Sin((float)age * 7f);
            DrawFaces(color, fade * (0.05f + 0.1f * pulse));
            DrawEdges(color, fade);
            if (AiActivity.Cinematic && !mark.Ghost) DrawScan(bounds, color, age, fade);
            DrawBrackets(bounds.center, size, age, fade);
            if (labelled) DrawLabel(bounds, mark, fade);
        }

        static void FillCorners(Vector3 center, Vector3 size)
        {
            Debug.Assert(Corners.Length == 8, "a box has eight corners");
            var half = size * 0.5f;
            for (var i = 0; i < 8; i++)
                Corners[i] = center + new Vector3((i & 4) != 0 ? half.x : -half.x, (i & 2) != 0 ? half.y : -half.y, (i & 1) != 0 ? half.z : -half.z);
        }

        static void DrawFaces(Color color, float alpha)
        {
            Debug.Assert(Faces.Length == 6, "a box has six faces");
            Handles.color = new Color(color.r, color.g, color.b, alpha);
            for (var f = 0; f < Faces.Length; f++)
            {
                for (var k = 0; k < 4; k++) Face[k] = Corners[Faces[f][k]];
                Handles.DrawAAConvexPolygon(Face);
            }
        }

        static void DrawEdges(Color color, float fade)
        {
            Debug.Assert(Loops.Length == 2 && Pillars.Length == 4, "a box has twelve edges");
            for (var pass = 0; pass < 2; pass++)
            {
                Handles.color = new Color(color.r, color.g, color.b, pass == 0 ? 0.16f * fade : 0.95f * fade);
                var width = pass == 0 ? 8f : 2.5f;
                for (var l = 0; l < Loops.Length; l++)
                {
                    for (var k = 0; k < 5; k++) Loop[k] = Corners[Loops[l][k]];
                    Handles.DrawAAPolyLine(width, Loop);
                }
                for (var p = 0; p < Pillars.Length; p++)
                {
                    Pair[0] = Corners[Pillars[p][0]];
                    Pair[1] = Corners[Pillars[p][1]];
                    Handles.DrawAAPolyLine(width, Pair);
                }
            }
        }

        static void DrawScan(Bounds bounds, Color color, double age, float fade)
        {
            if (age >= ScanSeconds) return;
            var t = (float)(age / ScanSeconds);
            var up = t < 0.5f ? t * 2f : 2f - t * 2f;
            var y = bounds.min.y + bounds.size.y * up;
            var hx = bounds.extents.x * 1.06f;
            var hz = bounds.extents.z * 1.06f;
            var c = bounds.center;
            Loop[0] = new Vector3(c.x - hx, y, c.z - hz);
            Loop[1] = new Vector3(c.x + hx, y, c.z - hz);
            Loop[2] = new Vector3(c.x + hx, y, c.z + hz);
            Loop[3] = new Vector3(c.x - hx, y, c.z + hz);
            Loop[4] = Loop[0];
            Handles.color = new Color(AccentLight.r, AccentLight.g, AccentLight.b, 0.22f * fade);
            for (var k = 0; k < 4; k++) Face[k] = Loop[k];
            Handles.DrawAAConvexPolygon(Face);
            Handles.color = new Color(color.r, color.g, color.b, fade);
            Handles.DrawAAPolyLine(4f, Loop);
        }

        static void DrawBrackets(Vector3 center, Vector3 size, double age, float fade)
        {
            Debug.Assert(size.x >= 0f && size.y >= 0f && size.z >= 0f, "sizes are never negative");
            var grow = Mathf.Clamp01((float)(age / PopSeconds));
            var arm = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * (0.1f + 0.14f * grow);
            Handles.color = new Color(AccentLight.r, AccentLight.g, AccentLight.b, 0.9f * fade);
            var half = size * 0.5f;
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

        static string Glyph(AiActivity.Kind kind)
        {
            switch (kind)
            {
                case AiActivity.Kind.Create: return "+";
                case AiActivity.Kind.Delete: return "x";
                case AiActivity.Kind.Other: return "-";
                default: return "~";
            }
        }

        static void DrawLabel(Bounds bounds, AiActivity.Mark mark, float fade)
        {
            Debug.Assert(mark != null, "a label needs a mark");
            EnsureStyle();
            label.normal.textColor = KindColor(mark.Kind);
            var top = new Vector3(bounds.center.x, bounds.max.y + 0.14f * HandleUtility.GetHandleSize(bounds.center), bounds.center.z);
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade * fade * fade);
            Handles.Label(top, Glyph(mark.Kind) + " " + mark.Tool + "  " + mark.Name, label);
            GUI.color = previous;
        }

        static void DrawTrail(double now)
        {
            var trail = AiActivity.Trail;
            for (var i = 1; i < trail.Count; i++)
            {
                var age = now - trail[i].Time;
                var alpha = Mathf.Clamp01(1f - (float)(age / AiActivity.TrailLifetime));
                if (alpha <= 0f) continue;
                var color = KindColor(trail[i].Kind);
                Pair[0] = trail[i - 1].Position;
                Pair[1] = i == trail.Count - 1 ? CursorPosition(now) : trail[i].Position;
                Handles.color = new Color(color.r, color.g, color.b, 0.18f * alpha);
                Handles.DrawAAPolyLine(9f, Pair);
                Handles.color = new Color(color.r, color.g, color.b, 0.9f * alpha);
                Handles.DrawAAPolyLine(3f, Pair);
            }
        }

        static Vector3 CursorPosition(double now)
        {
            var trail = AiActivity.Trail;
            Debug.Assert(trail.Count > 0, "a cursor needs a trail");
            var last = trail[trail.Count - 1];
            var previous = trail.Count > 1 ? trail[trail.Count - 2] : last;
            var t = Mathf.Clamp01((float)((now - last.Time) / CursorTravel));
            var eased = 1f - (1f - t) * (1f - t) * (1f - t);
            return Vector3.Lerp(previous.Position, last.Position, eased);
        }

        static void DrawCursor(SceneView view, double now)
        {
            var trail = AiActivity.Trail;
            if (trail.Count == 0 || view.camera == null) return;
            var last = trail[trail.Count - 1];
            var since = now - last.Time;
            if (since > CursorSeconds) return;
            var position = CursorPosition(now);
            var fade = 1f - Mathf.Clamp01((float)((since - 1.8) / (CursorSeconds - 1.8)));
            var color = KindColor(last.Kind);
            var forward = view.camera.transform.forward;
            var radius = HandleUtility.GetHandleSize(position) * 0.06f;
            Handles.color = new Color(color.r, color.g, color.b, 0.22f * fade);
            Handles.DrawSolidDisc(position, forward, radius * 2.8f);
            Handles.color = new Color(1f, 1f, 1f, 0.95f * fade);
            Handles.DrawSolidDisc(position, forward, radius);
            Handles.color = new Color(color.r, color.g, color.b, 0.9f * fade);
            Handles.DrawWireDisc(position, forward, radius * (2.2f + 0.4f * Mathf.Sin((float)now * 10f)), 2.5f);
        }

        static void EnsureStyle()
        {
            if (labelBackground == null)
            {
                labelBackground = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                labelBackground.SetPixel(0, 0, new Color(0.08f, 0.09f, 0.11f, 0.85f));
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
}
