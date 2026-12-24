using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    sealed class Connections
    {
        const double ReadSeconds = 4.0;
        readonly SetupPlaces places;
        readonly SetupState[] states = new SetupState[6];
        readonly DateTime[] stamps = new DateTime[6];
        readonly bool[] detected = new bool[6];
        double nextRead;
        int port = -1;

        public static readonly ClientKind[] Kinds = { ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.ChatGpt, ClientKind.Cursor, ClientKind.VsCode };

        public int Revision { get; private set; }
        public string Url { get; private set; }

        public Connections()
        {
            places = SetupPlaces.ForThisMachine(McpPaths.ProjectRoot);
            places.ProjectName = Application.productName;
            places.ProjectId = McpServer.Instance.ProjectId;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpServer).Assembly);
            if (package != null) places.BridgeFile = Path.Combine(package.resolvedPath, "Bridge~", "ravenlink-bridge.mjs");
            foreach (var kind in Kinds) detected[(int)kind] = ClientSetup.Detected(kind, places);
            Poll();
        }

        public static string Name(ClientKind kind)
        {
            switch (kind)
            {
                case ClientKind.ClaudeCode: return "Claude Code";
                case ClientKind.ClaudeDesktop: return "Claude Desktop";
                case ClientKind.ChatGpt: return "ChatGPT / Codex";
                case ClientKind.Cursor: return "Cursor";
                case ClientKind.VsCode: return "VS Code";
                default: return "Your AI";
            }
        }

        public static string Icon(ClientKind kind)
        {
            switch (kind)
            {
                case ClientKind.ClaudeCode: return "terminal-fill";
                case ClientKind.ClaudeDesktop: return "display";
                case ClientKind.ChatGpt: return "chat-dots-fill";
                case ClientKind.Cursor: return "cursor-fill";
                case ClientKind.VsCode: return "code-square";
                default: return "robot";
            }
        }

        public SetupState State(ClientKind kind) => states[(int)kind];

        public bool Detected(ClientKind kind) => detected[(int)kind];

        public void Invalidate()
        {
            nextRead = 0;
        }

        public void Poll()
        {
            var server = McpServer.Instance;
            var now = EditorApplication.timeSinceStartup;
            if (now < nextRead && (!server.Running || server.Port == port)) return;
            nextRead = now + ReadSeconds;
            var current = server.Running ? server.Port : McpSettings.Port;
            var moved = current != port;
            if (moved) BuildUrl(current);
            var changed = moved;
            foreach (var kind in Kinds) changed |= Read(kind, moved);
            if (changed) Revision++;
        }

        void BuildUrl(int value)
        {
            port = value;
            var url = "http://127.0.0.1:" + port + "/mcp";
            Url = string.IsNullOrEmpty(places.ProjectId) ? url : url + "?project=" + places.ProjectId;
        }

        bool Read(ClientKind kind, bool force)
        {
            var i = (int)kind;
            var stamp = File.GetLastWriteTimeUtc(ClientSetup.FileFor(kind, places));
            if (!force && stamp == stamps[i]) return false;
            stamps[i] = stamp;
            var state = ClientSetup.Inspect(kind, places, Url);
            var changed = state != states[i];
            states[i] = state;
            return changed;
        }

        public string Connect(ClientKind kind, out bool done)
        {
            done = false;
            nextRead = 0;
            Poll();
            var state = states[(int)kind];
            var file = ClientSetup.FileFor(kind, places);
            if (state == SetupState.Unreadable && kind != ClientKind.ClaudeDesktop)
            {
                GUIUtility.systemCopyBuffer = Snippet(kind);
                return file + " has a form RavenLink does not edit, so it was left alone. The snippet is in your clipboard.";
            }
            if (!Allowed(kind, state, file)) return "Nothing changed.";
            try { ClientSetup.Write(kind, places, Url, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SetupException)
            {
                return "Not written: " + e.Message;
            }
            if (kind == ClientKind.ClaudeDesktop) EditorUtility.OpenWithDefaultApp(file);
            stamps[(int)kind] = default;
            nextRead = 0;
            Poll();
            done = true;
            return Next(kind);
        }

        static bool Allowed(ClientKind kind, SetupState state, string file)
        {
            if (state == SetupState.Current) return true;
            if (kind == ClientKind.ChatGpt)
                return EditorUtility.DisplayDialog("RavenLink", "Add the Unity server to " + file + "?\n\nCodex and ChatGPT desktop use this file for every project. A copy of the current file is kept next to it.", "Add", "Cancel");
            if (state != SetupState.Outdated || kind == ClientKind.ClaudeDesktop) return true;
            return EditorUtility.DisplayDialog("RavenLink", file + " already has a \"unity\" server that points somewhere else. Replace it?", "Replace", "Cancel");
        }

        static string Next(ClientKind kind)
        {
            switch (kind)
            {
                case ClientKind.ClaudeCode: return "Written to .mcp.json. Start Claude Code in this folder and approve the server when it asks.";
                case ClientKind.ClaudeDesktop: return "Confirm the install in Claude Desktop. If nothing opens, double-click Library/RavenLink/ravenlink-unity.mcpb.";
                case ClientKind.ChatGpt: return "Added to config.toml. Restart ChatGPT or Codex.";
                case ClientKind.Cursor: return "Written to .cursor/mcp.json. Open this folder in Cursor and enable the server if asked.";
                default: return "Written to .vscode/mcp.json. Open this folder in VS Code and allow the server if asked.";
            }
        }

        public string Snippet(ClientKind kind)
        {
            switch (kind)
            {
                case ClientKind.ClaudeCode: return "claude mcp add --transport http unity \"" + Url + "\"";
                case ClientKind.ClaudeDesktop: return "{ \"mcpServers\": { \"unity\": { \"command\": \"node\", \"args\": [\"" + (places.BridgeFile ?? "Bridge~/ravenlink-bridge.mjs").Replace('\\', '/') + "\"], \"env\": { \"RAVENLINK_URL\": \"" + Url + "\" } } } }";
                case ClientKind.ChatGpt: return "[mcp_servers.unity]\nurl = \"" + Url + "\"";
                default: return ClientSetup.MergeJson(string.Empty, ClientSetup.Container(kind), ClientSetup.Entry(kind, Url)).TrimEnd();
            }
        }

        public static string Blurb(ClientKind kind)
        {
            switch (kind)
            {
                case ClientKind.ClaudeCode: return "Connect writes .mcp.json at the project root, shared with your team. By hand, run once:";
                case ClientKind.ClaudeDesktop: return "Connect builds an extension with the bridge inside and opens it in Claude Desktop. By hand, add this to claude_desktop_config.json (the path changes when the package updates):";
                case ClientKind.ChatGpt: return "ChatGPT desktop and Codex share config.toml in your .codex folder. By hand, paste:";
                case ClientKind.Cursor: return "Connect writes .cursor/mcp.json in the project. By hand:";
                default: return "Connect writes .vscode/mcp.json in the project. By hand:";
            }
        }
    }

    sealed class ClientCard : RavenView
    {
        readonly ClientKind kind;
        readonly Connections connections;
        readonly bool detailed;
        readonly Label status;
        readonly Image check;
        readonly Button action;
        readonly Label message;
        readonly TextField code;
        (int Minutes, int Revision, bool Running) shown = (-2, -1, false);
        bool celebrating;

        public ClientCard(ClientKind kind, Connections connections, bool detailed)
        {
            this.kind = kind;
            this.connections = connections;
            this.detailed = detailed;
            var card = Ui.Box(this, "rl-card");
            var head = Ui.Box(card, "rl-client-head");
            Ui.Icon(head, Connections.Icon(kind), Ui.AccentLight, 17f);
            var column = Ui.Box(head, "rl-grow rl-gap");
            Ui.Text(column, Connections.Name(kind), "rl-text rl-strong");
            status = Ui.Text(column, string.Empty, "rl-sub");
            check = Ui.Icon(head, "check-circle-fill", Ui.Good, 16f);
            action = Ui.Button(head, "rl-btn", null, "Connect", Connect);
            if (detailed) code = Detail(card);
            message = Ui.Text(card, string.Empty, "rl-sub rl-top");
            Ui.Show(message, false);
        }

        TextField Detail(VisualElement card)
        {
            Ui.Text(card, Connections.Blurb(kind), "rl-sub rl-top");
            var field = new TextField { multiline = true, isReadOnly = true };
            field.AddToClassList("rl-code");
            card.Add(field);
            var row = Ui.Box(card, "rl-row rl-top");
            Ui.Box(row, "rl-grow");
            Ui.Copy(row, () => connections.Snippet(kind), "Copy");
            return field;
        }

        void Connect()
        {
            var text = connections.Connect(kind, out var done);
            message.text = text;
            Ui.Show(message, true);
            if (!done) return;
            shown = (-2, -1, false);
            Refresh();
            Celebrate();
        }

        void Celebrate()
        {
            celebrating = true;
            action.Q<Label>().text = "Done";
            action.AddToClassList("rl-btn--done");
            action.AddToClassList("rl-btn--pop");
            Ui.Show(action, true);
            action.schedule.Execute(() => action.RemoveFromClassList("rl-btn--pop")).StartingIn(160);
            action.schedule.Execute(() =>
            {
                celebrating = false;
                action.RemoveFromClassList("rl-btn--done");
                shown = (-2, -1, false);
                Refresh();
            }).StartingIn(1600);
        }

        public override void Refresh()
        {
            var seen = McpServer.Instance.Clients.LastSeen(kind);
            var minutes = seen.HasValue ? (int)(DateTime.UtcNow - seen.Value).TotalMinutes : -1;
            var next = (minutes, connections.Revision, McpServer.Instance.Running);
            if (celebrating || next == shown) return;
            shown = next;
            if (code != null) code.SetValueWithoutNotify(connections.Snippet(kind));
            Describe(minutes, next.Running);
        }

        void Describe(int minutes, bool running)
        {
            var config = connections.State(kind);
            var recent = running && minutes >= 0 && minutes < 10;
            var found = connections.Detected(kind);
            string text;
            string button = null;
            if (recent) text = "Connected · " + Ui.Ago(minutes * 60);
            else if (config == SetupState.Outdated)
            {
                text = "Points to another address";
                button = "Update";
            }
            else if (minutes >= 0) text = "Seen " + Ui.Ago(minutes * 60);
            else if (config == SetupState.Current) text = kind == ClientKind.ClaudeDesktop ? "Extension built, not seen yet" : "Set up, not seen yet";
            else
            {
                text = found ? "Not connected" : "Not detected";
                button = found ? "Connect" : detailed ? "Set up" : null;
            }
            status.text = text;
            if (recent) Ui.Show(message, false);
            Ui.Show(check, recent);
            Ui.Show(action, button != null);
            if (button != null) action.Q<Label>().text = button;
            EnableInClassList("rl-client--off", !found && minutes < 0 && config != SetupState.Current);
        }
    }

    sealed class ClientGrid : RavenView
    {
        readonly Connections connections;
        readonly List<ClientCard> cards = new List<ClientCard>();

        public ClientGrid(Connections connections)
        {
            this.connections = connections;
            AddToClassList("rl-grid");
            foreach (var kind in Connections.Kinds)
            {
                var card = new ClientCard(kind, connections, false);
                card.AddToClassList("rl-cell");
                cards.Add(card);
                Add(card);
            }
        }

        public override void Refresh()
        {
            connections.Poll();
            for (var i = 0; i < cards.Count; i++) cards[i].Refresh();
        }
    }
}
