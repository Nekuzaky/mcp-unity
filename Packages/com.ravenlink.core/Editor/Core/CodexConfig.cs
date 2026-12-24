using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
#if UNITY_6000_7_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif
using Debug = UnityEngine.Debug;

namespace RavenLink
{
#if UNITY_6000_7_OR_NEWER
    [NoAutoStaticsCleanup]
#endif
    public static class CodexConfig
    {
        const string Table = "mcp_servers.unity";
        static readonly Regex HeaderLine = new Regex(@"^\s*\[(\[)?\s*([^\[\]]+?)\s*\]\]?\s*(#.*)?$");
        static readonly Regex PairLine = new Regex(@"^\s*([A-Za-z0-9_\-\.""' ]+?)\s*=\s*(.*)$");
        static readonly Regex Quoted = new Regex(@"^\s*(?:""((?:[^""\\]|\\.)*)""|'([^']*)')");
        static readonly Regex Strings = new Regex(@"""(?:[^""\\]|\\.)*""|'[^']*'");
        static readonly Regex Triple = new Regex("\"\"\"|'''");

        sealed class Found
        {
            public int Header = -1;
            public int End = -1;
            public int Url = -1;
            public string UrlValue;
            public bool Odd;
            public bool Nested;
        }

        public static SetupState Inspect(string text, string url)
        {
            var found = Scan(Lines(text));
            if (found.Odd) return SetupState.Unreadable;
            if (found.Header < 0) return SetupState.Missing;
            if (found.UrlValue == url) return SetupState.Current;
            return found.Url < 0 && found.Nested ? SetupState.Unreadable : SetupState.Outdated;
        }

        public static string Upsert(string text, string url)
        {
            Debug.Assert(!string.IsNullOrEmpty(url), "a url is required");
            Debug.Assert(url.IndexOf('"') < 0, "a url never carries quotes");
            if (Inspect(text, url) == SetupState.Unreadable) throw new SetupException("config.toml defines unity in a form RavenLink does not edit.");
            var lines = Lines(text);
            var found = Scan(lines);
            var line = "url = \"" + url + "\"";
            if (found.Header < 0) Append(lines, line);
            else if (found.Url >= 0) lines[found.Url] = line;
            else
            {
                lines.RemoveRange(found.Header + 1, found.End - found.Header - 1);
                lines.InsertRange(found.Header + 1, new[] { line, string.Empty });
            }
            return string.Join(text != null && text.Contains("\r\n") ? "\r\n" : "\n", lines);
        }

        static List<string> Lines(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Split('\n').ToList();
        }

        static void Append(List<string> lines, string urlLine)
        {
            while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0) lines.Add(string.Empty);
            lines.Add("[" + Table + "]");
            lines.Add(urlLine);
            lines.Add(string.Empty);
        }

        static Found Scan(List<string> lines)
        {
            Debug.Assert(lines != null, "lines are required");
            var found = new Found();
            var table = string.Empty;
            var open = 0;
            string quote = null;
            for (var i = 0; i < lines.Count; i++)
            {
                if (quote != null)
                {
                    if (lines[i].Contains(quote)) quote = null;
                    continue;
                }
                var bare = Bare(lines[i], out quote);
                if (open > 0)
                {
                    open += Depth(bare);
                    continue;
                }
                var header = HeaderLine.Match(lines[i]);
                if (header.Success) table = Enter(found, header, i);
                else open = Read(found, table, lines[i], i) ? Depth(bare) : 0;
            }
            if (found.Header >= 0 && found.End < 0) found.End = lines.Count;
            Debug.Assert(found.Header < 0 || found.End > found.Header, "a table ends after its header");
            return found;
        }

        static string Enter(Found found, Match header, int index)
        {
            Debug.Assert(header.Success, "only a header line opens a table");
            Debug.Assert(index >= 0, "a line has a position");
            var name = Normalize(header.Groups[2].Value);
            var array = header.Groups[1].Success;
            if (found.Header >= 0 && found.End < 0) found.End = index;
            if (name == Table && !array) found.Header = index;
            else if (name == Table) found.Odd = true;
            else if (name.StartsWith(Table + "."))
            {
                found.Nested = true;
                if (found.Header < 0) found.Odd = true;
            }
            return name;
        }

        static bool Read(Found found, string table, string line, int index)
        {
            var pair = PairLine.Match(line);
            if (!pair.Success) return false;
            var key = Normalize(pair.Groups[1].Value);
            var value = pair.Groups[2].Value;
            var full = table.Length == 0 ? key : table + "." + key;
            var outside = table != Table && !table.StartsWith(Table + ".");
            if (table == Table && key == "url" && found.Header >= 0)
            {
                var quoted = Quoted.Match(value);
                found.Url = index;
                found.UrlValue = quoted.Success ? quoted.Groups[1].Value + quoted.Groups[2].Value : null;
            }
            else if (outside && (full == Table || full.StartsWith(Table + "."))) found.Odd = true;
            else if (full == "mcp_servers" && value.TrimStart().StartsWith("{")) found.Odd = true;
            Debug.Assert(found.Url < 0 || found.Header >= 0, "a url belongs to a table");
            Debug.Assert(index >= 0, "a line has a position");
            return true;
        }

        static string Bare(string line, out string openQuote)
        {
            Debug.Assert(line != null, "a line is required");
            openQuote = null;
            var text = line;
            var triple = Triple.Match(text);
            if (triple.Success)
            {
                var close = text.IndexOf(triple.Value, triple.Index + 3, System.StringComparison.Ordinal);
                if (close < 0) openQuote = triple.Value;
                text = text.Substring(0, triple.Index) + (close < 0 ? string.Empty : text.Substring(close + 3));
            }
            text = Strings.Replace(text, "\"\"");
            Debug.Assert(text.Length <= line.Length, "stripping never makes a line longer");
            var hash = text.IndexOf('#');
            return hash >= 0 ? text.Substring(0, hash) : text;
        }

        static int Depth(string bare)
        {
            return bare.Count(c => c == '[' || c == '{') - bare.Count(c => c == ']' || c == '}');
        }

        static string Normalize(string key)
        {
            return string.Join(".", key.Split('.').Select(p => p.Trim().Trim('"', '\'')));
        }
    }
}
