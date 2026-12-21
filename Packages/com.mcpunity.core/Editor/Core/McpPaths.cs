using System.IO;
using UnityEngine;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace McpUnity
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpPaths
    {
        static volatile string root;

        public static void Initialize()
        {
            root = Path.GetDirectoryName(Application.dataPath);
        }

        public static string ProjectRoot => root ?? Path.GetDirectoryName(Application.dataPath);

        public static string StateDirectory
        {
            get
            {
                var directory = Path.Combine(ProjectRoot, "Library", "McpUnity");
                Directory.CreateDirectory(directory);
                return directory;
            }
        }
    }
}
