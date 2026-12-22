using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class GraphicsStats
    {
        public const int HistoryLength = 180;
        const double MinimumSpacing = 0.05;
        static readonly float[] History = new float[HistoryLength];
        static int head;
        static int count;
        static double lastSample;
        static bool hooked;

        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            EditorApplication.update += Sample;
        }

        static void Sample()
        {
            var now = EditorApplication.timeSinceStartup;
            if (lastSample == 0) { lastSample = now; return; }
            var delta = now - lastSample;
            if (delta < MinimumSpacing) return;
            lastSample = now;
            History[head] = (float)(delta * 1000.0);
            head = (head + 1) % HistoryLength;
            if (count < HistoryLength) count++;
        }

        public static int SampleCount => count;

        public static float SampleAt(int index)
        {
            return History[(head - count + index + HistoryLength * 2) % HistoryLength];
        }

        public static float AverageFrameMilliseconds
        {
            get
            {
                if (count == 0) return 0f;
                var sum = 0f;
                for (var i = 0; i < count; i++) sum += SampleAt(i);
                return sum / count;
            }
        }

        public static Dictionary<string, object> Snapshot(bool includeScene)
        {
            Debug.Assert(count <= HistoryLength, "the history never exceeds its ring");
            Debug.Assert(head >= 0 && head < HistoryLength, "the ring head stays inside the ring");
            var snapshot = new Dictionary<string, object>
            {
                { "frame", Frame() },
                { "render_stats", RenderStats() },
                { "gpu", Gpu() },
                { "pipeline", Pipeline() },
                { "memory", MemoryInfo() },
                { "system", SystemData() }
            };
            if (includeScene) snapshot["scene"] = SceneCounts();
            return snapshot;
        }

        static Dictionary<string, object> Frame()
        {
            var average = AverageFrameMilliseconds;
            return new Dictionary<string, object>
            {
                { "editor_frame_ms", Math.Round(average, 2) },
                { "editor_fps", average > 0 ? Math.Round(1000.0 / average, 1) : 0 },
                { "playing", Application.isPlaying }
            };
        }

        static Dictionary<string, object> RenderStats()
        {
            Debug.Assert(UnityStats.drawCalls >= 0, "draw calls are never negative");
            Debug.Assert(UnityStats.triangles >= 0, "triangles are never negative");
            return new Dictionary<string, object>
            {
                { "note", "Counted by Unity for the last frame the Game view drew. Open the Game view, or enter Play Mode, for live values." },
                { "draw_calls", UnityStats.drawCalls },
                { "set_pass_calls", UnityStats.setPassCalls },
                { "triangles", UnityStats.triangles },
                { "vertices", UnityStats.vertices },
                { "shadow_casters", UnityStats.shadowCasters },
                { "render_textures", UnityStats.renderTextureCount },
                { "render_texture_mb", Math.Round(UnityStats.renderTextureBytes / 1048576.0, 1) },
                { "used_textures", UnityStats.usedTextureCount },
                { "used_texture_mb", Math.Round(UnityStats.usedTextureMemorySize / 1048576.0, 1) }
            };
        }

        public static Dictionary<string, object> Gpu()
        {
            Debug.Assert(SystemInfo.graphicsDeviceName != null, "the GPU has a name");
            Debug.Assert(SystemInfo.graphicsMemorySize >= 0, "video memory is never negative");
            return new Dictionary<string, object>
            {
                { "name", SystemInfo.graphicsDeviceName },
                { "vendor", SystemInfo.graphicsDeviceVendor },
                { "api", SystemInfo.graphicsDeviceType.ToString() },
                { "api_version", SystemInfo.graphicsDeviceVersion },
                { "memory_mb", SystemInfo.graphicsMemorySize },
                { "shader_level", SystemInfo.graphicsShaderLevel },
                { "max_texture_size", SystemInfo.maxTextureSize },
                { "compute_shaders", SystemInfo.supportsComputeShaders },
                { "ray_tracing", SystemInfo.supportsRayTracing },
                { "instancing", SystemInfo.supportsInstancing }
            };
        }

        public static Dictionary<string, object> Pipeline()
        {
            Debug.Assert(QualitySettings.names != null && QualitySettings.names.Length > 0, "quality levels exist");
            Debug.Assert(QualitySettings.GetQualityLevel() >= 0, "a quality level is selected");
            var asset = GraphicsSettings.currentRenderPipeline;
            var size = Handles.GetMainGameViewSize();
            var levels = QualitySettings.names;
            var level = QualitySettings.GetQualityLevel();
            return new Dictionary<string, object>
            {
                { "render_pipeline", asset != null ? asset.name : "Built-in" },
                { "pipeline_type", asset != null ? asset.GetType().Name : "Built-in" },
                { "quality_level", level >= 0 && level < levels.Length ? levels[level] : level.ToString() },
                { "color_space", QualitySettings.activeColorSpace.ToString() },
                { "anti_aliasing", QualitySettings.antiAliasing },
                { "vsync", QualitySettings.vSyncCount },
                { "shadows", QualitySettings.shadows.ToString() },
                { "shadow_distance", QualitySettings.shadowDistance },
                { "shadow_resolution", QualitySettings.shadowResolution.ToString() },
                { "pixel_light_count", QualitySettings.pixelLightCount },
                { "anisotropic_filtering", QualitySettings.anisotropicFiltering.ToString() },
                { "lod_bias", QualitySettings.lodBias },
                { "game_view", Math.Round(size.x) + " x " + Math.Round(size.y) }
            };
        }

        static Dictionary<string, object> MemoryInfo()
        {
            return new Dictionary<string, object>
            {
                { "allocated_mb", Mb(Profiler.GetTotalAllocatedMemoryLong()) },
                { "reserved_mb", Mb(Profiler.GetTotalReservedMemoryLong()) },
                { "mono_used_mb", Mb(Profiler.GetMonoUsedSizeLong()) },
                { "mono_heap_mb", Mb(Profiler.GetMonoHeapSizeLong()) },
                { "graphics_driver_mb", Mb(Profiler.GetAllocatedMemoryForGraphicsDriver()) }
            };
        }

        static Dictionary<string, object> SystemData()
        {
            return new Dictionary<string, object>
            {
                { "cpu", SystemInfo.processorType },
                { "cores", SystemInfo.processorCount },
                { "ram_mb", SystemInfo.systemMemorySize },
                { "os", SystemInfo.operatingSystem }
            };
        }

        public static double Mb(long bytes)
        {
            return Math.Round(bytes / 1048576.0, 1);
        }

        static Dictionary<string, object> SceneCounts()
        {
            Debug.Assert(Application.isEditor, "scene counts use editor APIs");
            Debug.Assert(Targets.AllObjects(true) != null, "the scene walk returns a list");
            const int Limit = 50000;
            var objects = 0;
            var renderers = 0;
            var colliders = 0;
            var rigidbodies = 0;
            var cameras = 0;
            var particles = 0;
            var canvases = 0;
            var audio = 0;
            long vertices = 0;
            long triangles = 0;
            var lights = new Dictionary<string, object>();

            foreach (var go in Targets.AllObjects(true))
            {
                if (++objects > Limit) break;
                if (go.GetComponent<Renderer>() != null) renderers++;
                if (go.GetComponent<Collider>() != null) colliders++;
                if (go.GetComponent<Rigidbody>() != null) rigidbodies++;
                if (go.GetComponent<Camera>() != null) cameras++;
                if (go.GetComponent<ParticleSystem>() != null) particles++;
                if (go.GetComponent<Canvas>() != null) canvases++;
                if (go.GetComponent<AudioSource>() != null) audio++;
                var light = go.GetComponent<Light>();
                if (light != null)
                {
                    var key = light.type.ToString();
                    lights[key] = lights.TryGetValue(key, out var n) ? (int)n + 1 : 1;
                }

                Mesh mesh = null;
                var filter = go.GetComponent<MeshFilter>();
                if (filter != null) mesh = filter.sharedMesh;
                else if (go.TryGetComponent<SkinnedMeshRenderer>(out var skinned)) mesh = skinned.sharedMesh;
                if (mesh == null) continue;
                vertices += mesh.vertexCount;
                for (var i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }

            return new Dictionary<string, object>
            {
                { "game_objects", objects },
                { "renderers", renderers },
                { "mesh_vertices", vertices },
                { "mesh_triangles", triangles },
                { "colliders", colliders },
                { "rigidbodies", rigidbodies },
                { "cameras", cameras },
                { "lights", lights },
                { "particle_systems", particles },
                { "canvases", canvases },
                { "audio_sources", audio },
                { "truncated", objects > Limit }
            };
        }
    }
}
