using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public enum SetupState { Missing, Current, Outdated, Unreadable }

    public sealed class SetupException : Exception
    {
        public SetupException(string message) : base(message) { }
    }

    public sealed class SetupPlaces
    {
        public string ProjectRoot;
        public string ProjectName;
        public string ProjectId;
        public string BridgeFile;
        public string Home;
        public string CodexHome;
        public string LocalData;
        public string AppData;
        public string Programs;

        public static SetupPlaces ForThisMachine(string projectRoot)
        {
            Debug.Assert(!string.IsNullOrEmpty(projectRoot), "a project root is required");
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var codex = Environment.GetEnvironmentVariable("CODEX_HOME");
            Debug.Assert(home != null, "the system names a home folder");
            return new SetupPlaces
            {
                ProjectRoot = projectRoot,
                Home = home,
                CodexHome = string.IsNullOrEmpty(codex) ? Path.Combine(home, ".codex") : codex,
                LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            };
        }
    }

    public static class ClientSetup
    {
        public const string ServerName = "unity";

        public static string FileFor(ClientKind kind, SetupPlaces places)
        {
            Debug.Assert(places != null, "places are required");
            Debug.Assert(!string.IsNullOrEmpty(places.ProjectRoot), "a project root is required");
            switch (kind)
            {
                case ClientKind.ClaudeCode: return Path.Combine(places.ProjectRoot, ".mcp.json");
                case ClientKind.Cursor: return Path.Combine(places.ProjectRoot, ".cursor", "mcp.json");
                case ClientKind.VsCode: return Path.Combine(places.ProjectRoot, ".vscode", "mcp.json");
                case ClientKind.ChatGpt: return Path.Combine(places.CodexHome, "config.toml");
                case ClientKind.ClaudeDesktop: return Path.Combine(places.ProjectRoot, "Library", "RavenLink", "ravenlink-unity.mcpb");
                default: throw new SetupException("RavenLink writes no config for this client.");
            }
        }

        public static SetupState Inspect(ClientKind kind, SetupPlaces places, string url)
        {
            Debug.Assert(!string.IsNullOrEmpty(url), "a url is required");
            var file = FileFor(kind, places);
            Debug.Assert(file.Length > 0, "every client has a file");
            try
            {
                if (!File.Exists(file)) return SetupState.Missing;
                if (kind == ClientKind.ClaudeDesktop) return DesktopBundle.UrlOf(file) == url ? SetupState.Current : SetupState.Outdated;
                if (kind == ClientKind.ChatGpt) return CodexConfig.Inspect(File.ReadAllText(file), url);
                return InspectJson(File.ReadAllText(file), Container(kind), url);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                McpLog.Expected("client config", e);
                return SetupState.Unreadable;
            }
        }

        public static void Write(ClientKind kind, SetupPlaces places, string url, bool replace)
        {
            var state = Inspect(kind, places, url);
            var file = FileFor(kind, places);
            if (state == SetupState.Unreadable && kind != ClientKind.ClaudeDesktop) throw new SetupException(file + " has a form RavenLink does not edit.");
            if (state == SetupState.Outdated && !replace) throw new SetupException(file + " already has a different unity entry.");
            if (state == SetupState.Current && kind != ClientKind.ClaudeDesktop) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if (kind == ClientKind.ClaudeDesktop)
            {
                DesktopBundle.Write(file, places.BridgeFile, DesktopBundle.Manifest(places.ProjectName, places.ProjectId, url));
                return;
            }
            var text = File.Exists(file) ? File.ReadAllText(file) : string.Empty;
            if (kind == ClientKind.ChatGpt) SaveKeepingCopy(file, CodexConfig.Upsert(text, url));
            else Save(file, MergeJson(text, Container(kind), Entry(kind, url)));
        }

        public static SetupState InspectJson(string text, string container, string url)
        {
            var root = ReadObject(text);
            if (root == null) return SetupState.Unreadable;
            if (!root.TryGetValue(container, out var list)) return SetupState.Missing;
            if (!(list is Dictionary<string, object> servers)) return SetupState.Unreadable;
            if (!servers.TryGetValue(ServerName, out var found)) return SetupState.Missing;
            if (!(found is Dictionary<string, object> entry)) return SetupState.Unreadable;
            return entry.TryGetValue("url", out var value) && url.Equals(value as string) ? SetupState.Current : SetupState.Outdated;
        }

        public static string MergeJson(string text, string container, Dictionary<string, object> entry)
        {
            var root = ReadObject(text);
            if (root == null) throw new SetupException("The file is not a JSON object.");
            if (!root.TryGetValue(container, out var list)) root[container] = list = new Dictionary<string, object>();
            if (!(list is Dictionary<string, object> servers)) throw new SetupException("'" + container + "' is not an object.");
            if (servers.TryGetValue(ServerName, out var found) && found is Dictionary<string, object> old && old.ContainsKey("url"))
                foreach (var pair in entry) old[pair.Key] = pair.Value;
            else servers[ServerName] = entry;
            return Json.Pretty(Json.Serialize(root)) + "\n";
        }

        public static string Container(ClientKind kind)
        {
            return kind == ClientKind.VsCode ? "servers" : "mcpServers";
        }

        public static Dictionary<string, object> Entry(ClientKind kind, string url)
        {
            var entry = new Dictionary<string, object>();
            if (kind != ClientKind.Cursor) entry["type"] = "http";
            entry["url"] = url;
            return entry;
        }

        public static bool Detected(ClientKind kind, SetupPlaces places)
        {
            Debug.Assert(places != null, "places are required");
            Debug.Assert(places.Home != null, "a home folder is required");
            try
            {
                if (Folders(kind, places).Any(Directory.Exists)) return true;
                var pattern = kind == ClientKind.ClaudeDesktop ? "Claude_*" : kind == ClientKind.ChatGpt ? "OpenAI.ChatGPT*" : null;
                if (pattern == null || string.IsNullOrEmpty(places.LocalData)) return false;
                var packages = Path.Combine(places.LocalData, "Packages");
                return Directory.Exists(packages) && Directory.GetDirectories(packages, pattern).Length > 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                McpLog.Expected("client detection", e);
                return false;
            }
        }

        static string[] Folders(ClientKind kind, SetupPlaces p)
        {
            Debug.Assert(p != null, "places are required");
            Debug.Assert(p.Home != null, "a home folder is required");
            switch (kind)
            {
                case ClientKind.ClaudeCode: return new[] { Path.Combine(p.Home, ".claude") };
                case ClientKind.ClaudeDesktop: return new[] { Path.Combine(p.AppData ?? string.Empty, "Claude"), Path.Combine(p.LocalData ?? string.Empty, "AnthropicClaude"), Path.Combine(p.Home, "Library", "Application Support", "Claude"), "/Applications/Claude.app" };
                case ClientKind.ChatGpt: return new[] { p.CodexHome, "/Applications/ChatGPT.app", "/Applications/Codex.app" };
                case ClientKind.Cursor: return new[] { Path.Combine(p.Home, ".cursor"), Path.Combine(p.LocalData ?? string.Empty, "Programs", "cursor"), "/Applications/Cursor.app" };
                case ClientKind.VsCode: return new[] { Path.Combine(p.Home, ".vscode"), Path.Combine(p.LocalData ?? string.Empty, "Programs", "Microsoft VS Code"), Path.Combine(p.Programs ?? string.Empty, "Microsoft VS Code"), "/Applications/Visual Studio Code.app", "/usr/share/code" };
                default: return new string[0];
            }
        }

        static Dictionary<string, object> ReadObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new Dictionary<string, object>();
            try { return Json.Parse(text) as Dictionary<string, object>; }
            catch (JsonException e)
            {
                McpLog.Expected("client config", e);
                return null;
            }
        }

        static void Save(string file, string text)
        {
            File.WriteAllText(file, text, new UTF8Encoding(false));
        }

        static void SaveKeepingCopy(string file, string text)
        {
            if (File.Exists(file)) File.Copy(file, file + ".ravenlink.bak", true);
            Save(file, text);
        }
    }
}
