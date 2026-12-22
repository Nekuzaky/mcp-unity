using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace RavenLink
{
    public sealed partial class McpWindow
    {
        const double GraphicsRefreshSeconds = 1.5;
        Dictionary<string, object> gpuInfo;
        Dictionary<string, object> pipelineInfo;
        double nextGraphicsRefresh;
        Vector3[] graphPoints;

        void RefreshGraphicsInfo()
        {
            var now = EditorApplication.timeSinceStartup;
            if (gpuInfo != null && now < nextGraphicsRefresh) return;
            nextGraphicsRefresh = now + GraphicsRefreshSeconds;
            gpuInfo = GraphicsStats.Gpu();
            pipelineInfo = GraphicsStats.Pipeline();
        }

        static string Text0(Dictionary<string, object> map, string key)
        {
            return map.TryGetValue(key, out var value) ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) : "-";
        }

        static string Compact(long value)
        {
            if (value >= 1000000) return (value / 1000000.0).ToString("0.0") + "M";
            if (value >= 10000) return (value / 1000.0).ToString("0.0") + "k";
            return value.ToString();
        }

        static string Megabytes(long bytes)
        {
            return (bytes / 1048576.0).ToString("0.0") + " MB";
        }

        void DrawGraphics()
        {
            RefreshGraphicsInfo();
            DrawFrameCard();
            DrawRenderStatsCard();
            DrawGpuCard();
            DrawPipelineCard();
            DrawMemoryCard();
            DrawSystemCard();
        }

        void DrawFrameCard()
        {
            BeginCard();
            IconLabel("speedometer2", "Frame", styleH2, AccentLight);
            GUILayout.Space(8);
            var average = GraphicsStats.AverageFrameMilliseconds;
            GUILayout.BeginHorizontal();
            Stat("speedometer2", "Editor frame", average.ToString("0.0") + " ms");
            GUILayout.Space(8);
            Stat("activity", "Editor FPS", average > 0f ? (1000f / average).ToString("0") : "-");
            GUILayout.Space(8);
            Stat("memory", "Allocated", Megabytes(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()));
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            DrawFrameGraph(70f);
            GUILayout.Space(2);
            GUILayout.Label("Editor frame time over the last seconds. Guides at 16.7 ms (60 FPS) and 33.3 ms (30 FPS).", styleDim);
            EndCard();
        }

        void DrawRenderStatsCard()
        {
            BeginCard();
            IconLabel("layers-fill", "Render stats", styleH2, AccentLight);
            GUILayout.Label("Counted by Unity for the last frame the Game view drew. Open the Game view or enter Play Mode for live values.", styleDim);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            Stat("layers-fill", "Draw calls", Compact(UnityStats.drawCalls));
            GUILayout.Space(8);
            Stat("hammer", "SetPass calls", Compact(UnityStats.setPassCalls));
            GUILayout.Space(8);
            Stat("bounding-box", "Shadow casters", Compact(UnityStats.shadowCasters));
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            Stat("box-seam-fill", "Triangles", Compact(UnityStats.triangles));
            GUILayout.Space(8);
            Stat("crosshair", "Vertices", Compact(UnityStats.vertices));
            GUILayout.Space(8);
            Stat("palette-fill", "Texture memory", Megabytes(UnityStats.usedTextureMemorySize));
            GUILayout.EndHorizontal();
            EndCard();
        }

        void DrawGpuCard()
        {
            BeginCard(styleCardTight);
            IconLabel("gpu-card", "GPU and graphics API", styleH2, AccentLight);
            GUILayout.Space(4);
            InfoRow("gpu-card", "GPU", Text0(gpuInfo, "name"));
            InfoRow("hdd-fill", "Video memory", Text0(gpuInfo, "memory_mb") + " MB");
            InfoRow("controller", "API", Text0(gpuInfo, "api") + "  " + Text0(gpuInfo, "api_version"));
            InfoRow("layers-fill", "Shader level", Text0(gpuInfo, "shader_level"));
            InfoRow("palette-fill", "Max texture", Text0(gpuInfo, "max_texture_size") + " px");
            InfoRow("cpu", "Compute shaders", Text0(gpuInfo, "compute_shaders") == "True" ? "Supported" : "No");
            InfoRow("lightning-charge-fill", "Ray tracing", Text0(gpuInfo, "ray_tracing") == "True" ? "Supported" : "No");
            EndCard();
        }

        void DrawPipelineCard()
        {
            BeginCard(styleCardTight);
            IconLabel("camera-video-fill", "Pipeline and quality", styleH2, AccentLight);
            GUILayout.Space(4);
            InfoRow("film", "Render pipeline", Text0(pipelineInfo, "render_pipeline") + "  (" + Text0(pipelineInfo, "pipeline_type") + ")");
            InfoRow("gear-fill", "Quality level", Text0(pipelineInfo, "quality_level"));
            InfoRow("palette-fill", "Color space", Text0(pipelineInfo, "color_space"));
            InfoRow("display", "Game view", Text0(pipelineInfo, "game_view"));
            InfoRow("eye-fill", "Anti-aliasing", Text0(pipelineInfo, "anti_aliasing") + "x");
            InfoRow("bounding-box", "Shadows", Text0(pipelineInfo, "shadows") + ", " + Text0(pipelineInfo, "shadow_resolution") + ", " + Text0(pipelineInfo, "shadow_distance") + " m");
            InfoRow("activity", "VSync", Text0(pipelineInfo, "vsync") == "0" ? "Off" : "On");
            EndCard();
        }

        void DrawMemoryCard()
        {
            BeginCard();
            IconLabel("memory", "Memory", styleH2, AccentLight);
            GUILayout.Space(8);
            var reserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            MemoryBar("Unity allocated", UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), reserved);
            MemoryBar("Mono heap in use", UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong(), UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong());
            MemoryBar("Graphics driver", UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver(), Math.Max(1L, SystemInfo.graphicsMemorySize * 1048576L));
            EndCard();
        }

        void DrawSystemCard()
        {
            BeginCard(styleCardTight);
            IconLabel("cpu", "System", styleH2, AccentLight);
            GUILayout.Space(4);
            InfoRow("cpu", "CPU", SystemInfo.processorType);
            InfoRow("layers-fill", "Cores", SystemInfo.processorCount.ToString());
            InfoRow("memory", "RAM", (SystemInfo.systemMemorySize / 1024.0).ToString("0.0") + " GB");
            InfoRow("display", "OS", SystemInfo.operatingSystem);
            EndCard();
        }

        void MemoryBar(string label, long used, long total)
        {
            var fraction = total > 0 ? Mathf.Clamp01((float)((double)used / total)) : 0f;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, styleBody, GUILayout.Width(130));
            GUILayout.FlexibleSpace();
            GUILayout.Label(Megabytes(used) + " / " + Megabytes(total), styleDim);
            GUILayout.EndHorizontal();
            var rect = GUILayoutUtility.GetRect(1f, 8f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color32(0x12, 0x14, 0x1a, 255));
            var fill = new Rect(rect.x, rect.y, rect.width * fraction, rect.height);
            EditorGUI.DrawRect(fill, fraction > 0.85f ? Bad : fraction > 0.65f ? Warn : Accent);
            GUILayout.Space(8);
        }

        void DrawFrameGraph(float height)
        {
            var rect = GUILayoutUtility.GetRect(1f, height, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(rect, new Color32(0x12, 0x14, 0x1a, 255));

            var count = GraphicsStats.SampleCount;
            var scale = 50f;
            for (var i = 0; i < count; i++) scale = Mathf.Max(scale, GraphicsStats.SampleAt(i));
            DrawGuide(rect, 16.7f, scale);
            DrawGuide(rect, 33.3f, scale);
            if (count < 2) return;

            if (graphPoints == null || graphPoints.Length != GraphicsStats.HistoryLength) graphPoints = new Vector3[GraphicsStats.HistoryLength];
            for (var i = 0; i < count; i++)
            {
                var x = rect.x + rect.width * i / (GraphicsStats.HistoryLength - 1f);
                var y = rect.yMax - 3f - (rect.height - 6f) * Mathf.Clamp01(GraphicsStats.SampleAt(i) / scale);
                graphPoints[i] = new Vector3(x, y, 0f);
            }
            var previous = Handles.color;
            Handles.color = Accent;
            Handles.DrawAAPolyLine(2f, count, graphPoints);
            Handles.color = previous;
        }

        static void DrawGuide(Rect rect, float milliseconds, float scale)
        {
            if (milliseconds >= scale) return;
            var y = rect.yMax - 3f - (rect.height - 6f) * (milliseconds / scale);
            EditorGUI.DrawRect(new Rect(rect.x, y, rect.width, 1f), new Color(1f, 1f, 1f, 0.07f));
        }

        void DrawLiveCard()
        {
            var working = AiActivity.Working;
            BeginCard(working ? styleFullCard : styleCard);
            var pulse = working ? 0.6f + 0.4f * Mathf.Sin((float)EditorApplication.timeSinceStartup * 9f) : 1f;
            var tint = working ? new Color(AccentLight.r, AccentLight.g, AccentLight.b, pulse) : Dim;
            GUILayout.BeginHorizontal();
            IconLabel(working ? "lightning-charge-fill" : "crosshair", working ? "AI is working" : "Waiting for the AI", styleH2, tint);
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(AiActivity.LastClient))
                GUILayout.Label(AiActivity.LastClient + "  ·  " + AgeText(TimeSpan.FromSeconds(AiActivity.SecondsSinceClient)) + " ago", styleDim);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            if (working) GUILayout.Label(AiActivity.Tool, styleToolName);
            else if (AiActivity.HasHistory) GUILayout.Label("Last call: " + AiActivity.Tool + ", " + AgeText(TimeSpan.FromSeconds(AiActivity.SecondsSinceLast)) + " ago", styleDim);
            else GUILayout.Label("Connect a client in the Connect tab, then ask it to do something.", styleDim);
            GUILayout.Space(6);
            Separator();
            EditorGUI.BeginChangeCheck();
            var show = Switch(McpSettings.ShowAiActivity, "eye-fill", "Show the AI at work", "Highlights what the AI touches in the Scene view.");
            if (EditorGUI.EndChangeCheck()) McpSettings.ShowAiActivity = show;
            Separator();
            EditorGUI.BeginChangeCheck();
            var cinematic = Switch(McpSettings.CinematicAi, "stars", "Cinematic effects", "Trail, scan and a live HUD in the Scene view.");
            if (EditorGUI.EndChangeCheck()) McpSettings.CinematicAi = cinematic;
            Separator();
            EditorGUI.BeginChangeCheck();
            var follow = Switch(McpSettings.FollowAi, "camera-video-fill", "Follow with the camera", "The Scene view frames each object the AI changes.");
            if (EditorGUI.EndChangeCheck()) McpSettings.FollowAi = follow;
            EndCard();
        }
    }
}
