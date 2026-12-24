using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public static class DesktopBundle
    {
        public const string EntryPoint = "server/index.mjs";
        public const string ManifestName = "manifest.json";

        public static string Manifest(string projectName, string projectId, string url)
        {
            Debug.Assert(!string.IsNullOrEmpty(url), "a url is required");
            var name = string.IsNullOrEmpty(projectName) ? "Unity" : projectName;
            var config = new Dictionary<string, object>
            {
                { "command", "node" },
                { "args", new List<object> { "${__dirname}/" + EntryPoint } },
                { "env", new Dictionary<string, object> { { "RAVENLINK_URL", url } } }
            };
            var manifest = new Dictionary<string, object>
            {
                { "manifest_version", "0.3" },
                { "name", "ravenlink-" + (string.IsNullOrEmpty(projectId) ? "unity" : projectId) },
                { "display_name", "Unity: " + name },
                { "version", McpInfo.Version },
                { "description", "Drive the " + name + " Unity Editor through RavenLink." },
                { "author", new Dictionary<string, object> { { "name", "Nekuzaky" } } },
                { "server", new Dictionary<string, object> { { "type", "node" }, { "entry_point", EntryPoint }, { "mcp_config", config } } }
            };
            Debug.Assert(manifest.Count >= 5, "the required manifest fields are present");
            return Json.Pretty(Json.Serialize(manifest)) + "\n";
        }

        public static void Write(string file, string bridge, string manifest)
        {
            Debug.Assert(!string.IsNullOrEmpty(manifest), "a manifest is required");
            if (bridge == null || !File.Exists(bridge)) throw new SetupException("The bridge script is missing from the package.");
            using (var stream = new FileStream(file, FileMode.Create))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                Add(zip, ManifestName, manifest);
                Add(zip, EntryPoint, File.ReadAllText(bridge));
            }
        }

        public static string UrlOf(string file)
        {
            Debug.Assert(File.Exists(file), "a bundle is read only when present");
            using (var zip = new ZipArchive(File.OpenRead(file), ZipArchiveMode.Read))
            {
                var entry = zip.GetEntry(ManifestName);
                if (entry == null) throw new InvalidDataException("The bundle has no manifest.");
                using (var reader = new StreamReader(entry.Open()))
                    return Dig(reader.ReadToEnd(), "server", "mcp_config", "env", "RAVENLINK_URL") as string;
            }
        }

        static object Dig(string json, params string[] path)
        {
            Debug.Assert(path.Length > 0, "a path is required");
            object node;
            try { node = Json.Parse(json); }
            catch (JsonException e) { throw new InvalidDataException(e.Message); }
            foreach (var key in path)
            {
                if (!(node is Dictionary<string, object> map) || !map.TryGetValue(key, out node)) return null;
            }
            return node;
        }

        static void Add(ZipArchive zip, string name, string text)
        {
            var bytes = new UTF8Encoding(false).GetBytes(text);
            using (var stream = zip.CreateEntry(name).Open()) stream.Write(bytes, 0, bytes.Length);
        }
    }
}
