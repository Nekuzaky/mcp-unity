using System;
using System.Security.Cryptography;
using UnityEditor;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using UnityEngine;

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class McpSettings
    {
        public const int DefaultPort = 8090;

        static volatile string cachedToken;
        static volatile int cachedAccess = (int)AccessLevel.Standard;
        static volatile bool cachedReview;

        public static int Revision { get; private set; }

        public static void Load()
        {
            if (EditorPrefs.HasKey(Key("access"))) cachedAccess = EditorPrefs.GetInt(Key("access"), (int)AccessLevel.Standard);
            else cachedAccess = EditorPrefs.GetBool(Key("readonly"), false) ? (int)AccessLevel.ReadOnly : (int)AccessLevel.Standard;
            var stored = EditorPrefs.GetString(Key("token"), string.Empty);
            if (string.IsNullOrEmpty(stored))
            {
                stored = NewToken();
                EditorPrefs.SetString(Key("token"), stored);
            }
            cachedToken = stored;
            cachedReview = EditorPrefs.GetBool(Key("review"), false);
            Debug.Assert(!string.IsNullOrEmpty(cachedToken), "a token exists after loading");
            Debug.Assert(cachedAccess >= 0, "an access level is never negative");
        }

        static string Key(string name)
        {
            return "RavenLink." + Fingerprint(Application.dataPath) + "." + name;
        }

        static string Fingerprint(string text)
        {
            var hash = 2166136261u;
            foreach (var c in text)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return hash.ToString("x8");
        }

        public static int Port
        {
            get => EditorPrefs.GetInt(Key("port"), DefaultPort);
            set
            {
                EditorPrefs.SetInt(Key("port"), Mathf.Clamp(value, 1024, 65535));
                Revision++;
            }
        }

        public static bool AutoStart
        {
            get => EditorPrefs.GetBool(Key("autostart"), true);
            set
            {
                EditorPrefs.SetBool(Key("autostart"), value);
                Revision++;
            }
        }

        public static bool ShowAiActivity
        {
            get => EditorPrefs.GetBool(Key("aiscene"), true);
            set
            {
                EditorPrefs.SetBool(Key("aiscene"), value);
                AiActivity.Enabled = value;
                Revision++;
            }
        }

        public static bool CinematicAi
        {
            get => EditorPrefs.GetBool(Key("aicine"), true);
            set
            {
                EditorPrefs.SetBool(Key("aicine"), value);
                AiActivity.Cinematic = value;
                Revision++;
            }
        }

        public static bool FollowAi
        {
            get => EditorPrefs.GetBool(Key("aifollow"), false);
            set
            {
                EditorPrefs.SetBool(Key("aifollow"), value);
                AiActivity.Follow = value;
                Revision++;
            }
        }

        public static bool ReviewChanges
        {
            get => cachedReview;
            set
            {
                EditorPrefs.SetBool(Key("review"), value);
                cachedReview = value;
                Revision++;
            }
        }

        public static AccessLevel Access
        {
            get => (AccessLevel)cachedAccess;
            set
            {
                EditorPrefs.SetInt(Key("access"), (int)value);
                cachedAccess = (int)value;
                Revision++;
            }
        }

        public static bool ReadOnlyMode
        {
            get => Access == AccessLevel.ReadOnly;
            set
            {
                if (value) Access = AccessLevel.ReadOnly;
                else if (Access == AccessLevel.ReadOnly) Access = AccessLevel.Standard;
            }
        }

        public static string Token => cachedToken ?? string.Empty;

        public static void RegenerateToken()
        {
            var token = NewToken();
            EditorPrefs.SetString(Key("token"), token);
            cachedToken = token;
            Revision++;
        }

        static string NewToken()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }
    }
}
