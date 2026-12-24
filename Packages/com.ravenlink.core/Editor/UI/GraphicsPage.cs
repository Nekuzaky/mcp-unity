using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace RavenLink
{
    sealed class GraphicsPage : RavenPage
    {
        public GraphicsPage()
        {
            Part(new FrameCard());
            Part(new RenderCard());
            Part(new DeviceCards());
            Part(new MemoryCard());
            SystemCard();
        }

        void SystemCard()
        {
            var card = Ui.Card(this, "cpu", "System");
            Ui.Info(card, "CPU").text = SystemInfo.processorType;
            Ui.Info(card, "Cores").text = SystemInfo.processorCount.ToString();
            Ui.Info(card, "RAM").text = (SystemInfo.systemMemorySize / 1024.0).ToString("0.0") + " GB";
            Ui.Info(card, "OS").text = SystemInfo.operatingSystem;
        }

        public static string Compact(long value)
        {
            if (value >= 1000000) return (value / 1000000.0).ToString("0.0") + "M";
            if (value >= 10000) return (value / 1000.0).ToString("0.0") + "k";
            return value.ToString();
        }

        public static string Megabytes(long bytes)
        {
            return (bytes / 1048576.0).ToString("0.0") + " MB";
        }
    }

    abstract class TimedView : RavenView
    {
        readonly double seconds;
        double next;

        protected TimedView(double seconds)
        {
            this.seconds = seconds;
        }

        public override void Refresh()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < next) return;
            next = now + seconds;
            Read();
        }

        protected abstract void Read();
    }

    sealed class FrameGraph : VisualElement
    {
        public FrameGraph()
        {
            AddToClassList("rl-frame-graph");
            generateVisualContent += Draw;
        }

        static void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            var rect = context.visualElement.contentRect;
            var count = GraphicsStats.SampleCount;
            var scale = 50f;
            for (var i = 0; i < count; i++) scale = Mathf.Max(scale, GraphicsStats.SampleAt(i));
            var ink = context.visualElement.resolvedStyle.color;
            painter.lineWidth = 1f;
            painter.strokeColor = new Color(ink.r, ink.g, ink.b, 0.16f);
            Guide(painter, rect, 16.7f / scale);
            Guide(painter, rect, 33.3f / scale);
            if (count < 2) return;
            painter.lineWidth = 1.5f;
            painter.strokeColor = ink;
            painter.BeginPath();
            for (var i = 0; i < count; i++)
            {
                var x = rect.width * i / (GraphicsStats.HistoryLength - 1f);
                var point = new Vector2(x, Height(rect, GraphicsStats.SampleAt(i) / scale));
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }
            painter.Stroke();
        }

        static float Height(Rect rect, float fraction)
        {
            return rect.height - 3f - (rect.height - 6f) * Mathf.Clamp01(fraction);
        }

        static void Guide(Painter2D painter, Rect rect, float fraction)
        {
            if (fraction >= 1f) return;
            var y = Height(rect, fraction);
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, y));
            painter.LineTo(new Vector2(rect.width, y));
            painter.Stroke();
        }
    }

    sealed class FrameCard : TimedView
    {
        readonly Label frame;
        readonly Label rate;
        readonly Label allocated;
        readonly FrameGraph graph;

        public FrameCard() : base(0.25)
        {
            var card = Ui.Card(this, "speedometer2", "Frame");
            var row = Ui.Box(card, "rl-stats rl-top");
            frame = Ui.Stat(row, "Editor frame");
            rate = Ui.Stat(row, "Editor FPS");
            allocated = Ui.Stat(row, "Allocated");
            graph = new FrameGraph();
            card.Add(graph);
            Ui.Text(card, "Editor frame time over the last seconds. Guides at 16.7 ms (60 FPS) and 33.3 ms (30 FPS).", "rl-sub rl-top");
        }

        protected override void Read()
        {
            var average = GraphicsStats.AverageFrameMilliseconds;
            Ui.Set(frame, average.ToString("0.0") + " ms");
            Ui.Set(rate, average > 0f ? (1000f / average).ToString("0") : "-");
            Ui.Set(allocated, GraphicsPage.Megabytes(Profiler.GetTotalAllocatedMemoryLong()));
            graph.MarkDirtyRepaint();
        }
    }

    sealed class RenderCard : TimedView
    {
        readonly Label[] values = new Label[6];

        public RenderCard() : base(0.5)
        {
            var card = Ui.Card(this, "layers-fill", "Render stats");
            Ui.Text(card, "Counted by Unity for the last frame the Game view drew. Open the Game view or enter Play Mode for live values.", "rl-sub rl-top");
            var first = Ui.Box(card, "rl-stats rl-top");
            var second = Ui.Box(card, "rl-stats");
            var names = new[] { "Draw calls", "SetPass calls", "Shadow casters", "Triangles", "Vertices", "Texture memory" };
            for (var i = 0; i < values.Length; i++) values[i] = Ui.Stat(i < 3 ? first : second, names[i]);
        }

        protected override void Read()
        {
            Ui.Set(values[0], GraphicsPage.Compact(UnityStats.drawCalls));
            Ui.Set(values[1], GraphicsPage.Compact(UnityStats.setPassCalls));
            Ui.Set(values[2], GraphicsPage.Compact(UnityStats.shadowCasters));
            Ui.Set(values[3], GraphicsPage.Compact(UnityStats.triangles));
            Ui.Set(values[4], GraphicsPage.Compact(UnityStats.vertices));
            Ui.Set(values[5], GraphicsPage.Megabytes(UnityStats.usedTextureMemorySize));
        }
    }

    sealed class DeviceCards : TimedView
    {
        static readonly string[] GpuRows = { "GPU", "Video memory", "API", "Shader level", "Max texture", "Compute shaders", "Ray tracing" };
        static readonly string[] PipelineRows = { "Render pipeline", "Quality level", "Color space", "Game view", "Anti-aliasing", "Shadows", "VSync" };
        readonly Label[] gpu;
        readonly Label[] pipeline;

        public DeviceCards() : base(1.5)
        {
            gpu = Rows(Ui.Card(this, "gpu-card", "GPU and graphics API"), GpuRows);
            pipeline = Rows(Ui.Card(this, "camera-video-fill", "Pipeline and quality"), PipelineRows);
        }

        static Label[] Rows(VisualElement card, string[] names)
        {
            var values = new Label[names.Length];
            for (var i = 0; i < names.Length; i++) values[i] = Ui.Info(card, names[i]);
            return values;
        }

        static string Value(Dictionary<string, object> map, string key)
        {
            return map.TryGetValue(key, out var value) ? Convert.ToString(value, CultureInfo.InvariantCulture) : "-";
        }

        static void Fill(Label[] labels, params string[] values)
        {
            for (var i = 0; i < labels.Length; i++) Ui.Set(labels[i], values[i]);
        }

        protected override void Read()
        {
            var device = GraphicsStats.Gpu();
            var quality = GraphicsStats.Pipeline();
            Fill(gpu,
                Value(device, "name"),
                Value(device, "memory_mb") + " MB",
                Value(device, "api") + "  " + Value(device, "api_version"),
                Value(device, "shader_level"),
                Value(device, "max_texture_size") + " px",
                Value(device, "compute_shaders") == "True" ? "Supported" : "No",
                Value(device, "ray_tracing") == "True" ? "Supported" : "No");
            Fill(pipeline,
                Value(quality, "render_pipeline") + "  (" + Value(quality, "pipeline_type") + ")",
                Value(quality, "quality_level"),
                Value(quality, "color_space"),
                Value(quality, "game_view"),
                Value(quality, "anti_aliasing") + "x",
                Value(quality, "shadows") + ", " + Value(quality, "shadow_resolution") + ", " + Value(quality, "shadow_distance") + " m",
                Value(quality, "vsync") == "0" ? "Off" : "On");
        }
    }

    sealed class MemoryCard : TimedView
    {
        readonly Label[] amounts = new Label[3];
        readonly VisualElement[] fills = new VisualElement[3];

        public MemoryCard() : base(0.5)
        {
            var card = Ui.Card(this, "memory", "Memory");
            var names = new[] { "Unity allocated", "Mono heap in use", "Graphics driver" };
            for (var i = 0; i < names.Length; i++)
            {
                var row = Ui.Box(card, "rl-row rl-top");
                Ui.Text(row, names[i], "rl-text rl-grow");
                amounts[i] = Ui.Text(row, "-", "rl-sub");
                fills[i] = Ui.Box(Ui.Box(card, "rl-meter"), "rl-meter-fill");
            }
        }

        void Meter(int index, long used, long total)
        {
            var fraction = total > 0 ? Mathf.Clamp01((float)((double)used / total)) : 0f;
            Ui.Set(amounts[index], GraphicsPage.Megabytes(used) + " / " + GraphicsPage.Megabytes(total));
            fills[index].style.width = Length.Percent(fraction * 100f);
            amounts[index].EnableInClassList("rl-strong", fraction > 0.65f);
            amounts[index].EnableInClassList("rl-alert", fraction > 0.85f);
        }

        protected override void Read()
        {
            Meter(0, Profiler.GetTotalAllocatedMemoryLong(), Profiler.GetTotalReservedMemoryLong());
            Meter(1, Profiler.GetMonoUsedSizeLong(), Profiler.GetMonoHeapSizeLong());
            Meter(2, Profiler.GetAllocatedMemoryForGraphicsDriver(), Math.Max(1L, SystemInfo.graphicsMemorySize * 1048576L));
        }
    }
}
