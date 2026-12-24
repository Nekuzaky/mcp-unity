using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public enum ClientKind { ClaudeCode, ClaudeDesktop, ChatGpt, Cursor, VsCode, Other }

    public sealed class ClientBook
    {
        sealed class Entry
        {
            public string Id;
            public string Name;
            public ClientKind Kind;
            public DateTime Seen;
        }

        const int Capacity = 32;
        readonly List<Entry> entries = new List<Entry>();
        volatile int revision;

        public int Revision => revision;

        public static ClientKind KindOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return ClientKind.Other;
            var text = name.ToLowerInvariant();
            if (text.Contains("claude-code")) return ClientKind.ClaudeCode;
            if (text.Contains("claude-ai") || text.Contains("claude desktop") || text.Contains("claude-desktop")) return ClientKind.ClaudeDesktop;
            if (text.Contains("cursor")) return ClientKind.Cursor;
            if (text.Contains("visual studio code") || text.Contains("visual-studio-code") || text.Contains("vscode")) return ClientKind.VsCode;
            if (text.Contains("codex") || text.Contains("chatgpt") || text.Contains("openai")) return ClientKind.ChatGpt;
            return ClientKind.Other;
        }

        public string Open(string name, DateTime now)
        {
            Debug.Assert(!string.IsNullOrEmpty(name), "a session needs a client name");
            Debug.Assert(entries != null, "the book exists");
            var entry = new Entry { Id = NewId(), Name = name, Kind = KindOf(name), Seen = now };
            Add(entry);
            return entry.Id;
        }

        public void Touch(string id, string agent, DateTime now)
        {
            Debug.Assert(entries != null, "the book exists");
            Debug.Assert(now.Kind == DateTimeKind.Utc, "times are kept in UTC");
            var kind = KindOf(agent);
            lock (entries)
            {
                var entry = entries.FirstOrDefault(e => id != null && e.Id == id) ??
                            entries.LastOrDefault(e => kind != ClientKind.Other && e.Kind == kind);
                if (entry != null)
                {
                    entry.Seen = now;
                    revision++;
                    return;
                }
            }
            if (kind != ClientKind.Other) Add(new Entry { Id = NewId(), Name = agent, Kind = kind, Seen = now });
        }

        public DateTime? LastSeen(ClientKind kind)
        {
            DateTime? latest = null;
            lock (entries)
                foreach (var e in entries)
                    if (e.Kind == kind && (latest == null || e.Seen > latest)) latest = e.Seen;
            return latest;
        }

        public ClientKind MostRecent()
        {
            Debug.Assert(entries != null, "the book exists");
            var kind = ClientKind.Other;
            var latest = DateTime.MinValue;
            lock (entries)
                foreach (var e in entries)
                    if (e.Seen > latest)
                    {
                        latest = e.Seen;
                        kind = e.Kind;
                    }
            Debug.Assert(latest != DateTime.MinValue || kind == ClientKind.Other, "no client means no kind");
            return kind;
        }

        public string Export()
        {
            lock (entries)
                return Json.Serialize(entries.Select(e => (object)new Dictionary<string, object>
                {
                    { "id", e.Id },
                    { "name", e.Name },
                    { "seen", e.Seen.Ticks.ToString(CultureInfo.InvariantCulture) }
                }).ToList());
        }

        public void Import(string saved)
        {
            Debug.Assert(entries != null, "the book exists");
            if (string.IsNullOrEmpty(saved)) return;
            object parsed;
            try { parsed = Json.Parse(saved); }
            catch (JsonException e)
            {
                McpLog.Expected("saved clients", e);
                return;
            }
            var list = parsed as List<object>;
            Debug.Assert(list != null, "clients are saved as a list");
            if (list == null) return;
            foreach (var item in list.OfType<Dictionary<string, object>>()) Restore(item);
        }

        void Restore(Dictionary<string, object> item)
        {
            if (!item.TryGetValue("id", out var id) || !item.TryGetValue("name", out var name) || !item.TryGetValue("seen", out var seen)) return;
            if (!long.TryParse(seen as string, out var ticks)) return;
            Add(new Entry { Id = id as string, Name = name as string, Kind = KindOf(name as string), Seen = new DateTime(ticks, DateTimeKind.Utc) });
        }

        void Add(Entry entry)
        {
            lock (entries)
            {
                entries.Add(entry);
                if (entries.Count > Capacity) entries.RemoveAt(0);
                revision++;
            }
        }

        static string NewId()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
