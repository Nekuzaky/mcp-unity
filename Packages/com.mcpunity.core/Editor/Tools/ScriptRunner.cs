using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Assemblies;
#endif

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    static class ScriptRunner
    {
        const int CompileTimeoutMilliseconds = 90000;
        const string HostType = "McpScriptHost";
        static string compilerHost;
        static string compilerDll;
        static int counter;

        public static ToolResult Run(string code, List<string> usings)
        {
            foreach (var u in usings)
                if (!Regex.IsMatch(u, @"^[A-Za-z_][A-Za-z0-9_.]*$")) throw new McpToolException("Not a namespace: " + u);

            var id = ++counter;
            var directory = Path.Combine(McpPaths.StateDirectory, "scripts");
            Directory.CreateDirectory(directory);
            var source = Path.Combine(directory, "script" + id + ".cs");
            var response = Path.Combine(directory, "script" + id + ".rsp");
            var output = Path.Combine(directory, "script" + id + ".dll");

            try
            {
                File.WriteAllText(source, Wrap(code, usings), new UTF8Encoding(false));
                File.WriteAllText(response, ResponseFile(source, output), new UTF8Encoding(false));
                Compile(response);

                var assembly = LoadCompiled(output);
                var method = assembly.GetType(HostType).GetMethod("Run", BindingFlags.Public | BindingFlags.Static);
                var logsBefore = ConsoleBuffer.Snapshot().Count;
                var watch = Stopwatch.StartNew();
                object value;
                try { value = method.Invoke(null, null); }
                catch (TargetInvocationException e) { throw Failure(e.InnerException ?? e); }
                watch.Stop();

                var logs = ConsoleBuffer.Snapshot().Skip(logsBefore).Take(50).Select(l => (object)(l.Type + ": " + l.Message)).ToList();
                return ToolResult.Text(Json.Serialize(new Dictionary<string, object>
                {
                    { "result", Describer.Describe(value) },
                    { "run_ms", watch.ElapsedMilliseconds },
                    { "logs", logs }
                }));
            }
            finally
            {
                TryDelete(source);
                TryDelete(response);
                TryDelete(output);
            }
        }

        static McpToolException Failure(Exception e)
        {
            var stack = (e.StackTrace ?? string.Empty).Split('\n').Take(4).Select(l => l.Trim());
            return new McpToolException("The script threw " + e.GetType().Name + ": " + e.Message + "\n" + string.Join("\n", stack));
        }

        static string Wrap(string code, List<string> usings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using System.IO;");
            sb.AppendLine("using System.Linq;");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using UnityEditor;");
            foreach (var u in usings) sb.AppendLine("using " + u + ";");
            sb.AppendLine("public static class " + HostType);
            sb.AppendLine("{");
            sb.AppendLine("    public static object Run()");
            sb.AppendLine("    {");
            sb.AppendLine("#line 1");
            sb.AppendLine(code);
            sb.AppendLine("#line hidden");
            sb.AppendLine("        return null;");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        static string ResponseFile(string source, string output)
        {
            var sb = new StringBuilder();
            sb.AppendLine("-nologo");
            sb.AppendLine("-noconfig");
            sb.AppendLine("-nostdlib");
            sb.AppendLine("-target:library");
            sb.AppendLine("-langversion:9");
            sb.AppendLine("-debug-");
            sb.AppendLine("-nowarn:CS0162,CS0168,CS0219,CS8321,CS1701,CS1702");
            sb.AppendLine("-out:\"" + output + "\"");
            foreach (var path in ReferencePaths())
                sb.AppendLine("-r:\"" + path + "\"");
            sb.AppendLine("\"" + source + "\"");
            return sb.ToString();
        }

        static Assembly LoadCompiled(string dll)
        {
            var bytes = File.ReadAllBytes(dll);
#if UNITY_6000_7_OR_NEWER
            return CurrentAssemblies.LoadFromBytes(bytes);
#else
            return Assembly.Load(bytes);
#endif
        }

        static List<string> ReferencePaths()
        {
            var paths = new List<string>();
#if UNITY_6000_7_OR_NEWER
            foreach (var assembly in CurrentAssemblies.GetLoadedAssemblies())
            {
                if (assembly.IsDynamic) continue;
                var path = assembly.GetLoadedAssemblyPath();
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) paths.Add(path);
            }
#else
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location) || !File.Exists(assembly.Location)) continue;
                paths.Add(assembly.Location);
            }
#endif
            return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static void Compile(string response)
        {
            LocateCompiler();
            var info = new ProcessStartInfo
            {
                FileName = compilerHost,
                Arguments = "\"" + compilerDll + "\" @\"" + response + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            info.EnvironmentVariables["DOTNET_CLI_UI_LANGUAGE"] = "en";
            info.EnvironmentVariables["VSLANG"] = "1033";
            info.EnvironmentVariables["DOTNET_NOLOGO"] = "1";
            info.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

            using (var process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(CompileTimeoutMilliseconds))
                {
                    try { process.Kill(); } catch (Exception) { }
                    throw new McpToolException("The compiler did not finish in time.");
                }
                var text = stdout.Result + stderr.Result;
                if (process.ExitCode == 0) return;
                throw new McpToolException("Compile failed:\n" + FormatErrors(text));
            }
        }

        static string FormatErrors(string text)
        {
            var lines = new List<string>();
            foreach (var raw in text.Split('\n'))
            {
                var m = Regex.Match(raw, @"\((\d+),(\d+)\):\s*error\s+(CS\d+):\s*(.*)");
                if (m.Success) lines.Add("line " + m.Groups[1].Value + ", col " + m.Groups[2].Value + ": " + m.Groups[3].Value + " " + m.Groups[4].Value.Trim());
                else if (raw.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) lines.Add(raw.Trim());
                if (lines.Count >= 12) break;
            }
            return lines.Count > 0 ? string.Join("\n", lines) : text.Trim();
        }

        static void LocateCompiler()
        {
            if (compilerDll != null && File.Exists(compilerDll)) return;
            var contents = EditorApplication.applicationContentsPath;
            var windows = Application.platform == RuntimePlatform.WindowsEditor;
            var exe = windows ? ".exe" : string.Empty;

            string dll = null;
            var legacy = Path.Combine(contents, "DotNetSdkRoslyn", "csc.dll");
            if (File.Exists(legacy)) dll = legacy;
            var sdk = Path.Combine(contents, "DotNetSdk", "sdk");
            if (dll == null && Directory.Exists(sdk))
            {
                foreach (var version in Directory.GetDirectories(sdk).OrderByDescending(d => d, StringComparer.Ordinal))
                {
                    var candidate = Path.Combine(version, "Roslyn", "bincore", "csc.dll");
                    if (File.Exists(candidate)) { dll = candidate; break; }
                }
            }
            if (dll == null) throw new McpToolException("The C# compiler that ships with Unity was not found under " + contents + ".");

            string host = null;
            foreach (var candidate in new[] { Path.Combine(contents, "NetCoreRuntime", "dotnet" + exe), Path.Combine(contents, "DotNetSdk", "dotnet" + exe) })
                if (File.Exists(candidate)) { host = candidate; break; }
            compilerHost = host ?? "dotnet";
            compilerDll = dll;
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
        }
    }

    static class Describer
    {
        const int MaxDepth = 4;
        const int MaxItems = 100;

        public static object Describe(object value, int depth = 0)
        {
            switch (value)
            {
                case null: return null;
                case string _:
                case bool _:
                case int _:
                case long _:
                case float _:
                case double _:
                case short _:
                case byte _:
                case uint _:
                    return value;
                case Enum e: return e.ToString();
                case Vector2 v: return Values.Arr(v);
                case Vector3 v: return Values.Arr(v);
                case Vector4 v: return Values.Arr(v);
                case Quaternion q: return Values.Arr(q);
                case Color c: return Values.Arr(c);
                case GameObject go: return new Dictionary<string, object> { { "gameobject", Targets.PathOf(go) }, { "id", Targets.IdOf(go) } };
                case Component comp: return new Dictionary<string, object> { { "component", comp.GetType().Name }, { "on", Targets.PathOf(comp.gameObject) } };
                case UnityEngine.Object obj:
                {
                    var path = AssetDatabase.GetAssetPath(obj);
                    return new Dictionary<string, object> { { "object", obj.name }, { "type", obj.GetType().Name }, { "asset", string.IsNullOrEmpty(path) ? null : path } };
                }
            }

            if (depth >= MaxDepth) return value.ToString();
            if (value is System.Collections.IDictionary dict)
            {
                var map = new Dictionary<string, object>();
                foreach (System.Collections.DictionaryEntry entry in dict)
                {
                    if (map.Count >= MaxItems) break;
                    map[Convert.ToString(entry.Key)] = Describe(entry.Value, depth + 1);
                }
                return map;
            }
            if (value is System.Collections.IEnumerable list)
            {
                var items = new List<object>();
                foreach (var item in list)
                {
                    if (items.Count >= MaxItems) { items.Add("..."); break; }
                    items.Add(Describe(item, depth + 1));
                }
                return items;
            }
            return value.ToString();
        }
    }
}
