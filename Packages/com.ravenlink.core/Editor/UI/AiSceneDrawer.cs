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
        const float Rim = 4f;
        const int MaxLabels = 5;
        const int MaxDashes = 24;

        static readonly Vector3[] Corners = new Vector3[8];
        static readonly Vector3[] Face = new Vector3[4];
        static readonly Vector3[] Loop = new Vector3[5];
        static readonly Vector3[] Pair = new Vector3[2];
        static readonly int[][] Faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
        static readonly int[][] Edges = { new[] { 0, 1 }, new[] { 1, 5 }, new[] { 5, 4 }, new[] { 4, 0 }, new[] { 2, 3 }, new[] { 3, 7 }, new[] { 7, 6 }, new[] { 6, 2 }, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 } };
        static double lastRepaint;
        static GUIStyle tag;
        static GUIStyle invertedTag;
        static Texture2D tagBackground;
        static Texture2D invertedBackground;

        static AiSceneDrawer()
        {
            SceneView.duringSceneGui += OnScene;
            EditorApplication.update += Tick;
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
            var scale = mark.Ghost ? 1f - 0.45f * Mathf.Clamp01((float)(age / 1.2)) : Pop(age) * 1.04f;
            var size = bounds.size * scale;
            FillCorners(bounds.center, size);
            var pulse = 0.5f + 0.5f * Mathf.Sin((float)age * 7f);
            DrawFaces(Tone(mark.Ghost ? Color.black : Color.white, fade * (0.05f + 0.1f * pulse)));
            DrawEdges(fade, mark.Ghost);
            if (!mark.Ghost)
            {
                if (AiActivity.Cinematic) DrawScan(bounds, age, fade);
                DrawBrackets(bounds.center, size, age, fade);
            }
            if (labelled) DrawLabel(bounds, mark, fade);
        }

        public static void Box(Bounds bounds, float fade, bool dashed)
        {
            FillCorners(bounds.center, bounds.size);
            DrawEdges(fade, dashed);
        }

        public static void Link(Vector3 from, Vector3 to, float fade)
        {
            for (var pass = 0; pass < 2; pass++) Segment(from, to, Pen(pass, 1.5f, fade), true);
        }

        static void FillCorners(Vector3 center, Vector3 size)
        {
            Debug.Assert(Corners.Length == 8, "a box has eight corners");
            var half = size * 0.5f;
            for (var i = 0; i < 8; i++)
                Corners[i] = center + new Vector3((i & 4) != 0 ? half.x : -half.x, (i & 2) != 0 ? half.y : -half.y, (i & 1) != 0 ? half.z : -half.z);
        }

        static void DrawFaces(Color color)
        {
            Debug.Assert(Faces.Length == 6, "a box has six faces");
            Handles.color = color;
            for (var f = 0; f < Faces.Length; f++)
            {
                for (var k = 0; k < 4; k++) Face[k] = Corners[Faces[f][k]];
                Handles.DrawAAConvexPolygon(Face);
            }
        }

        static void DrawEdges(float fade, bool dashed)
        {
            Debug.Assert(Edges.Length == 12, "a box has twelve edges");
            for (var pass = 0; pass < 2; pass++)
            {
                var width = Pen(pass, 2f, fade);
                for (var e = 0; e < Edges.Length; e++) Segment(Corners[Edges[e][0]], Corners[Edges[e][1]], width, dashed);
            }
        }

        static float Pen(int pass, float width, float fade)
        {
            Handles.color = pass == 0 ? Tone(Color.black, 0.9f * fade) : Tone(Color.white, fade);
            return pass == 0 ? width + Rim : width;
        }

        static void Segment(Vector3 from, Vector3 to, float width, bool dashed)
        {
            var dashes = dashed ? Dashes(from, to) : 1;
            var steps = dashes * 2f - 1f;
            for (var i = 0; i < dashes; i++)
            {
                Pair[0] = Vector3.Lerp(from, to, i * 2f / steps);
                Pair[1] = Vector3.Lerp(from, to, (i * 2f + 1f) / steps);
                Handles.DrawAAPolyLine(width, Pair);
            }
        }

        static int Dashes(Vector3 from, Vector3 to)
        {
            var length = HandleUtility.GetHandleSize((from + to) * 0.5f) * 0.1f;
            return Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(from, to) / (length * 2f)), 2, MaxDashes);
        }

        static Color Tone(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }

        static void DrawScan(Bounds bounds, double age, float fade)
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
            Handles.color = Tone(Color.white, 0.2f * fade);
            for (var k = 0; k < 4; k++) Face[k] = Loop[k];
            Handles.DrawAAConvexPolygon(Face);
            for (var pass = 0; pass < 2; pass++) Handles.DrawAAPolyLine(Pen(pass, 3f, fade), Loop);
        }

        static void DrawBrackets(Vector3 center, Vector3 size, double age, float fade)
        {
            Debug.Assert(size.x >= 0f && size.y >= 0f && size.z >= 0f, "sizes are never negative");
            var grow = Mathf.Clamp01((float)(age / PopSeconds));
            var arm = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * (0.1f + 0.14f * grow);
            var half = size * 0.5f;
            for (var pass = 0; pass < 2; pass++)
            {
                var width = Pen(pass, 3.5f, fade);
                for (var i = 0; i < 8; i++)
                {
                    var side = new Vector3((i & 4) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 1) != 0 ? 1f : -1f);
                    var corner = center + Vector3.Scale(half, side);
                    Segment(corner, corner - new Vector3(arm * side.x, 0f, 0f), width, false);
                    Segment(corner, corner - new Vector3(0f, arm * side.y, 0f), width, false);
                    Segment(corner, corner - new Vector3(0f, 0f, arm * side.z), width, false);
                }
            }
        }

        public static string Glyph(AiActivity.Kind kind)
        {
            switch (kind)
            {
                case AiActivity.Kind.Create: return "+";
                case AiActivity.Kind.Delete: return "x";
                case AiActivity.Kind.Edit: return "~";
                case AiActivity.Kind.Property: return "=";
                default: return "·";
            }
        }

        static void DrawLabel(Bounds bounds, AiActivity.Mark mark, float fade)
        {
            Debug.Assert(mark != null, "a label needs a mark");
            var top = new Vector3(bounds.center.x, bounds.max.y + 0.14f * HandleUtility.GetHandleSize(bounds.center), bounds.center.z);
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade * fade * fade);
            Handles.Label(top, Glyph(mark.Kind) + " " + mark.Tool + "  " + mark.Name, Tag(mark.Kind == AiActivity.Kind.Delete));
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
                var from = trail[i - 1].Position;
                var to = i == trail.Count - 1 ? CursorPosition(now) : trail[i].Position;
                for (var pass = 0; pass < 2; pass++) Segment(from, to, Pen(pass, 2.5f, alpha), trail[i].Kind == AiActivity.Kind.Delete);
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
            var since = now - trail[trail.Count - 1].Time;
            if (since > CursorSeconds) return;
            var position = CursorPosition(now);
            var fade = 1f - Mathf.Clamp01((float)((since - 1.8) / (CursorSeconds - 1.8)));
            var forward = view.camera.transform.forward;
            var radius = HandleUtility.GetHandleSize(position) * 0.06f;
            Handles.color = Tone(Color.black, 0.45f * fade);
            Handles.DrawSolidDisc(position, forward, radius * 2.8f);
            Handles.color = Tone(Color.white, fade);
            Handles.DrawSolidDisc(position, forward, radius);
            var ring = radius * (2.2f + 0.4f * Mathf.Sin((float)now * 10f));
            for (var pass = 0; pass < 2; pass++)
            {
                var width = Pen(pass, 2f, fade);
                Handles.DrawWireDisc(position, forward, ring, width);
            }
        }

        public static GUIStyle Tag(bool inverted)
        {
            EnsureStyle();
            return inverted ? invertedTag : tag;
        }

        static void EnsureStyle()
        {
            if (tag != null && invertedTag != null && tagBackground != null && invertedBackground != null) return;
            tagBackground = AiSceneHud.MakeRounded(6, new Color(0f, 0f, 0f, 0.9f), Color.white);
            invertedBackground = AiSceneHud.MakeRounded(6, Color.white, Color.black);
            tag = TagStyle(tagBackground, Color.white);
            invertedTag = TagStyle(invertedBackground, Color.black);
        }

        static GUIStyle TagStyle(Texture2D background, Color text)
        {
            var style = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 3, 3),
                border = new RectOffset(6, 6, 6, 6)
            };
            style.normal.background = background;
            style.normal.textColor = text;
            return style;
        }
    }
}
