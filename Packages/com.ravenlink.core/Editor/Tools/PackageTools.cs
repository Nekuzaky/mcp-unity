using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    static class PackageTools
    {
        const string OwnPackage = "com.ravenlink.core";
        static Request pending;
        static string pendingLabel;

        [McpTool("list_packages", "List the packages the project uses, with version, source and whether the project depends on them directly.", ReadOnly = true)]
        [McpParam("filter", "string", "Only packages whose name or display name contains this text.")]
        static object ListPackages(ToolArgs a)
        {
            Debug.Assert(a != null, "tool arguments are required");
            Debug.Assert(McpPaths.ProjectRoot != null, "the project root is known");
            var direct = DirectDependencies();
            var filter = a.Str("filter");
            var rows = PackageInfo.GetAllRegisteredPackages()
                .Where(p => filter == null || p.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || (p.displayName ?? string.Empty).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(p => p.name, StringComparer.Ordinal)
                .Select(p => (object)new Dictionary<string, object>
                {
                    { "name", p.name },
                    { "display_name", p.displayName },
                    { "version", p.version },
                    { "source", p.source.ToString() },
                    { "direct", direct.Contains(p.name) }
                }).ToList();
            return new Dictionary<string, object> { { "count", rows.Count }, { "packages", rows } };
        }

        [McpTool("add_package", "Add a package by name, name@version, git URL or file: path. Unity resolves it in the background and usually recompiles, which restarts this server. Needs Full access.", Elevated = true)]
        [McpParam("id", "string", "For example com.unity.cinemachine, com.unity.cinemachine@3.1.2 or https://github.com/user/repo.git.", true)]
        static object AddPackage(ToolArgs a)
        {
            Begin("add " + a.RequireStr("id"), Client.Add(a.RequireStr("id")));
            return "Adding " + a.RequireStr("id") + ". Call get_editor_state until compiling and updating_assets are false, then list_packages.";
        }

        [McpTool("remove_package", "Remove a package from the project. Unity usually recompiles afterwards. Needs Full access.", Elevated = true, Destructive = true)]
        [McpParam("name", "string", "Package name, for example com.unity.cinemachine.", true)]
        static object RemovePackage(ToolArgs a)
        {
            var name = a.RequireStr("name");
            if (name == OwnPackage) throw new McpToolException("RavenLink cannot remove itself: that would stop this server.");
            Begin("remove " + name, Client.Remove(name));
            return "Removing " + name + ". Call get_editor_state until compiling and updating_assets are false, then list_packages.";
        }

        static void Begin(string label, Request request)
        {
            if (pending != null && !pending.IsCompleted) throw new McpToolException("A package operation is still running: " + pendingLabel);
            pending = request;
            pendingLabel = label;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (pending == null) { EditorApplication.update -= Poll; return; }
            if (!pending.IsCompleted) return;
            if (pending.Status == StatusCode.Failure) Debug.LogError("[RavenLink] Package operation failed (" + pendingLabel + "): " + pending.Error.message);
            else Debug.Log("[RavenLink] Package operation done (" + pendingLabel + ").");
            pending = null;
            EditorApplication.update -= Poll;
        }

        static HashSet<string> DirectDependencies()
        {
            var set = new HashSet<string>();
            Debug.Assert(McpPaths.ProjectRoot != null, "the project root is known");
            try
            {
                var manifest = Path.Combine(McpPaths.ProjectRoot, "Packages", "manifest.json");
                if (Json.Parse(File.ReadAllText(manifest)) is Dictionary<string, object> root &&
                    root.TryGetValue("dependencies", out var deps) && deps is Dictionary<string, object> map)
                    foreach (var key in map.Keys) set.Add(key);
            }
            catch (Exception e) { McpLog.Warn("read manifest.json", e); }
            Debug.Assert(!set.Contains(null), "package names are never null");
            return set;
        }
    }
}
