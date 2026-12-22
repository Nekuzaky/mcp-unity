using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    static class BuildTools
    {
        static string ReportPath => Path.Combine(McpPaths.StateDirectory, "build-report.json");

        [McpTool("build_player", "Build a player for the active build target. The build runs after this call returns and blocks the Editor until it ends, so calls made meanwhile wait. Call get_build_report afterwards. Needs Full access.", Elevated = true, Destructive = true)]
        [McpParam("output", "string", "Output path, relative to the project or absolute. Default: Builds/<target>/<product name>.")]
        [McpParam("development", "boolean", "Development build with debugging enabled (default false).")]
        [McpParam("scenes", "array", "Scene asset paths. Default: the enabled scenes of Build Settings.")]
        static object BuildPlayer(ToolArgs a)
        {
            if (EditorApplication.isPlaying) throw new McpToolException("Stop Play Mode before building.");
            if (EditorApplication.isCompiling) throw new McpToolException("Scripts are compiling. Call get_editor_state until compiling is false.");

            var target = EditorUserBuildSettings.activeBuildTarget;
            var scenes = a.List("scenes")?.Select(s => AssetPaths.Normalize(Convert.ToString(s))).ToArray()
                         ?? EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new McpToolException("No scenes to build. Enable scenes in Build Settings or pass 'scenes'.");

            var output = a.Str("output");
            if (string.IsNullOrWhiteSpace(output)) output = "Builds/" + target + "/" + Application.productName + Extension(target);
            var full = Path.IsPathRooted(output) ? output : Path.GetFullPath(Path.Combine(McpPaths.ProjectRoot, output));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = full,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = a.Bool("development") ? BuildOptions.Development : BuildOptions.None
            };

            Write(new Dictionary<string, object> { { "state", "running" }, { "target", target.ToString() }, { "output", full }, { "started", DateTime.Now.ToString("s") } });
            NextUpdate.Run(() => Execute(options));
            return "Build started for " + target + " into " + full + ". The Editor is busy until it finishes: call get_build_report afterwards.";
        }

        static void Execute(BuildPlayerOptions options)
        {
            Debug.Assert(options.scenes != null && options.scenes.Length > 0, "a build has scenes");
            Debug.Assert(!string.IsNullOrEmpty(options.locationPathName), "a build has an output path");
            var started = DateTime.Now;
            try
            {
                var report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => (object)m.content).Take(20).ToList();
                Write(new Dictionary<string, object>
                {
                    { "state", "finished" },
                    { "result", summary.result.ToString() },
                    { "target", options.target.ToString() },
                    { "output", summary.outputPath },
                    { "size_bytes", (long)summary.totalSize },
                    { "seconds", Math.Round(summary.totalTime.TotalSeconds, 1) },
                    { "errors", summary.totalErrors },
                    { "warnings", summary.totalWarnings },
                    { "error_messages", errors },
                    { "finished", DateTime.Now.ToString("s") }
                });
            }
            catch (Exception e)
            {
                Write(new Dictionary<string, object>
                {
                    { "state", "finished" },
                    { "result", "Failed" },
                    { "target", options.target.ToString() },
                    { "error_messages", new List<object> { e.Message } },
                    { "seconds", Math.Round((DateTime.Now - started).TotalSeconds, 1) }
                });
            }
        }

        [McpTool("get_build_report", "Read the result of the last build_player run: state, result, output path, size, duration and errors.", ReadOnly = true)]
        static object GetBuildReport(ToolArgs a)
        {
            if (!File.Exists(ReportPath)) return new Dictionary<string, object> { { "state", "none" } };
            return File.ReadAllText(ReportPath);
        }

        static void Write(Dictionary<string, object> report)
        {
            File.WriteAllText(ReportPath, Json.Serialize(report));
        }

        static string Extension(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64: return ".exe";
                case BuildTarget.Android: return ".apk";
                case BuildTarget.StandaloneOSX: return ".app";
                case BuildTarget.StandaloneLinux64: return ".x86_64";
                default: return string.Empty;
            }
        }
    }
}
