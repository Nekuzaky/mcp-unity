using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpIcons
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static string root;

        public static Texture2D Logo => Load("mcp_logo");

        public static Texture2D Bootstrap(string name)
        {
            return Load("bs_" + name.Replace('-', '_'));
        }

        static Texture2D Load(string file)
        {
            if (Cache.TryGetValue(file, out var cached) && cached != null) return cached;
            if (root == null)
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpIcons).Assembly);
                var baseFolder = package != null ? package.assetPath : "Packages/com.mcpunity.core";
                root = baseFolder + "/Editor/Icons/";
            }
            var sub = file.StartsWith("bs_") ? "Glyphs/" : string.Empty;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + sub + file + ".png");
            Cache[file] = texture;
            return texture;
        }
    }
}
