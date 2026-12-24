using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpIcons
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static string packagePath;

        public static Texture2D Logo => Load("ravenlink_logo");

        public static string PackagePath
        {
            get
            {
                if (packagePath != null) return packagePath;
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpIcons).Assembly);
                packagePath = package != null ? package.assetPath : "Packages/com.ravenlink.core";
                return packagePath;
            }
        }

        public static Texture2D Bootstrap(string name)
        {
            return Load("bs_" + name.Replace('-', '_'));
        }

        static Texture2D Load(string file)
        {
            if (Cache.TryGetValue(file, out var cached) && cached != null) return cached;
            var sub = file.StartsWith("bs_") ? "Glyphs/" : string.Empty;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PackagePath + "/Editor/Icons/" + sub + file + ".png");
            Cache[file] = texture;
            return texture;
        }
    }
}
