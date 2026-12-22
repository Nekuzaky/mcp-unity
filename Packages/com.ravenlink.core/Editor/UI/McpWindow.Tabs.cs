using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RavenLink
{
    public sealed partial class McpWindow
    {
        void BeginCard(GUIStyle style = null)
        {
            GUILayout.BeginVertical(style ?? styleCard);
        }

        void EndCard()
        {
            GUILayout.EndVertical();
            GUILayout.Space(10);
        }

        void DrawDashboard()
        {
            var server = McpServer.Instance;
            DrawHeroCard(server);
            DrawServerError(server);
            DrawReviewCard();
            var calls = McpBootstrap.RecentCalls();
            DrawStatsRow(server, calls);
            DrawLiveCard();
            DrawActivityCard(calls);
            DrawAccessCard();
            DrawSettingsCard(server);
            DrawEditorCard();
        }

        void DrawHeroCard(McpServer server)
        {
            BeginCard();
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            IconLabel(server.Running ? "check-circle-fill" : "x-circle-fill", server.Running ? "Server running" : "Server stopped", styleTitle, server.Running ? Good : Bad, 22f);
            GUILayout.Space(2);
            GUILayout.Label(server.Running
                ? "Up for " + AgeText(DateTime.Now - server.StartedAt) + ". Your AI can reach this Editor."
                : "Start the server to let Claude, ChatGPT or any MCP client in.", styleDim);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical();
            GUILayout.Space(4);
            if (server.Running)
            {
                if (IconButton("stop-fill", "Stop", styleButtonDanger, Bad, Text, 30f, 96f)) McpBootstrap.StopServer();
            }
            else if (IconButton("play-fill", "Start", styleButtonPrimary, Color.white, Color.white, 30f, 96f))
            {
                McpBootstrap.StartServer();
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            var linkRect = GUILayoutUtility.GetRect(20f, 26f, GUILayout.Width(20f), GUILayout.Height(26f));
            DrawIcon(new Rect(linkRect.x, linkRect.y + 5f, 16f, 16f), "link-45deg", Dim);
            CodeBox(Url());
            CopyButton("url", Url(), 92f);
            GUILayout.EndHorizontal();
            EndCard();
        }

        void DrawServerError(McpServer server)
        {
            if (!string.IsNullOrEmpty(server.LastError))
            {
                BeginCard(styleWarnCard);
                IconText("exclamation-triangle-fill", server.LastError, styleBody, Bad);
                GUILayout.Space(4);
                GUILayout.Label("Another program or Unity project probably uses this port. Change it below, then press Start.", styleDim);
                EndCard();
            }
        }

        void DrawStatsRow(McpServer server, CallRecord[] calls)
        {
            var average = calls.Length == 0 ? 0 : (int)calls.Average(c => c.Milliseconds);
            GUILayout.BeginHorizontal();
            Stat("arrow-left-right", "Requests", server.RequestCount.ToString());
            GUILayout.Space(8);
            Stat("wrench", "Tool calls", McpBootstrap.TotalCalls.ToString());
            GUILayout.Space(8);
            Stat("x-circle-fill", "Errors", McpBootstrap.TotalErrors.ToString(), McpBootstrap.TotalErrors > 0 ? Bad : Text);
            GUILayout.Space(8);
            Stat("lightning-charge-fill", "Avg time", average + " ms");
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        void DrawActivityCard(CallRecord[] calls)
        {
            BeginCard();
            IconLabel("bar-chart-fill", "Activity, last 2 minutes", styleH2, AccentLight);
            GUILayout.Space(8);
            DrawActivityGraph(calls, 54f);
            EndCard();
        }

        void DrawSettingsCard(McpServer server)
        {
            BeginCard();
            EditorGUI.BeginChangeCheck();
            var auto = Switch(McpSettings.AutoStart, "rocket-takeoff-fill", "Start with the Editor", "Launch the server whenever this project opens.");
            if (EditorGUI.EndChangeCheck()) McpSettings.AutoStart = auto;
            Separator();
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            IconLabel("ethernet", "Port", styleH2, AccentLight, 16f, 90f);
            if (GUI.GetNameOfFocusedControl() != "mcp-port") portText = McpSettings.Port.ToString();
            GUI.SetNextControlName("mcp-port");
            portText = GUILayout.TextField(portText, 5, styleField, GUILayout.Width(80), GUILayout.Height(26));
            GUILayout.Space(8);
            var valid = int.TryParse(portText, out var port) && port >= 1024 && port <= 65535;
            GUI.enabled = valid && port != McpSettings.Port;
            if (IconButton("check2", "Apply", styleButton, Good, Text, 26f, 84f))
            {
                McpSettings.Port = port;
                if (server.Running) { McpBootstrap.StopServer(); McpBootstrap.StartServer(); }
            }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.Label(valid ? "1024 to 65535" : "Use a port from 1024 to 65535", styleDim);
            GUILayout.EndHorizontal();
            EndCard();
        }

        void DrawEditorCard()
        {
            BeginCard(styleCardTight);
            IconLabel("controller", "Editor", styleH2, AccentLight);
            GUILayout.Space(4);
            InfoRow("folder2", "Project", Application.productName);
            InfoRow("cpu", "Unity", Application.unityVersion);
            InfoRow(EditorApplication.isPlaying ? "play-fill" : "stop-fill", "Play Mode", EditorApplication.isPlaying ? (EditorApplication.isPaused ? "Paused" : "Playing") : "Stopped");
            InfoRow("gear-fill", "Compiling", EditorApplication.isCompiling ? "Yes, the server restarts when it ends" : "No");
            EndCard();
        }

        void DrawAccessCard()
        {
            var level = McpSettings.Access;
            BeginCard(level == AccessLevel.Full ? styleFullCard : styleCard);
            IconLabel(level == AccessLevel.Full ? "unlock-fill" : "shield-lock-fill", "Access level", styleH2, level == AccessLevel.Full ? Warn : AccentLight);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            AccessButton(AccessLevel.ReadOnly, "lock-fill", "Read-only");
            AccessButton(AccessLevel.Standard, "shield-lock-fill", "Standard");
            AccessButton(AccessLevel.Full, "unlock-fill", "Full access");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label(AccessDescription(level), styleBody);
            GUILayout.Space(8);
            Separator();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            IconLabel("journal-text", "Audit log", styleH2, AccentLight, 16f, 110f);
            GUILayout.Label("Every call is recorded, with its arguments and result.", styleDim);
            GUILayout.FlexibleSpace();
            if (IconButton("box-arrow-up-right", "Open", styleButton, AccentLight, Text, 24f, 76f)) RevealAudit();
            GUILayout.EndHorizontal();
            EndCard();
        }

        void AccessButton(AccessLevel value, string icon, string label)
        {
            var on = McpSettings.Access == value;
            var tint = on ? (value == AccessLevel.Full ? Warn : AccentLight) : Dim;
            if (IconButton(icon, label, on ? styleSegmentOn : styleSegment, tint, tint, 28f))
            {
                if (value == AccessLevel.Full && !on &&
                    !EditorUtility.DisplayDialog("Full access", "With Full access the AI can run C# code in this Editor, build players, run tests and add or remove packages. Treat it like handing over your keyboard, and make sure the project is committed.\n\nEnable Full access?", "Enable Full access", "Cancel"))
                    return;
                McpSettings.Access = value;
            }
            GUILayout.Space(4);
        }

        static string AccessDescription(AccessLevel level)
        {
            switch (level)
            {
                case AccessLevel.ReadOnly: return "Look, don't touch. The AI can read scenes, assets and the Console, search and take screenshots.";
                case AccessLevel.Standard: return "Edit scenes, objects, components and assets. No code execution, builds, tests or package changes.";
                default: return "Everything. The AI can run C# in the Editor, build players, run tests and add or remove packages. Treat it like handing over your keyboard.";
            }
        }

        static void RevealAudit()
        {
            var path = McpAudit.FilePath;
            if (path != null && System.IO.File.Exists(path)) EditorUtility.RevealInFinder(path);
            else if (path != null) EditorUtility.RevealInFinder(System.IO.Path.GetDirectoryName(path));
        }

        void Stat(string icon, string label, string value, Color? color = null)
        {
            GUILayout.BeginVertical(styleStat, GUILayout.ExpandWidth(true));
            IconLabel(icon, label, styleDim, Dim, 13f);
            GUILayout.Space(2);
            GUILayout.Label(value, color.HasValue ? styleStatValueBad : styleStatValue);
            GUILayout.EndVertical();
        }

        void InfoRow(string icon, string label, string value)
        {
            GUILayout.BeginHorizontal();
            IconLabel(icon, label, styleDim, Dim, 13f, 130f);
            GUILayout.Label(value, styleBody);
            GUILayout.EndHorizontal();
            GUILayout.Space(2);
        }

        void Separator()
        {
            var r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(r, Border);
        }

        void DrawActivityGraph(CallRecord[] calls, float height)
        {
            const int buckets = 24;
            const double bucketSeconds = 5.0;
            var ok = new int[buckets];
            var failed = new int[buckets];
            var now = DateTime.Now;
            foreach (var c in calls)
            {
                var index = buckets - 1 - (int)((now - c.Time).TotalSeconds / bucketSeconds);
                if (index < 0 || index >= buckets) continue;
                if (c.Ok) ok[index]++; else failed[index]++;
            }

            var rect = GUILayoutUtility.GetRect(1, height, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color32(0x12, 0x14, 0x1a, 255));
            var peak = 1;
            for (var i = 0; i < buckets; i++) peak = Mathf.Max(peak, ok[i] + failed[i]);

            var slot = rect.width / buckets;
            for (var i = 0; i < buckets; i++)
            {
                var total = ok[i] + failed[i];
                var baseline = rect.yMax - 2;
                if (total == 0)
                {
                    EditorGUI.DrawRect(new Rect(rect.x + i * slot + 2, baseline - 2, slot - 4, 2), new Color32(0x26, 0x2a, 0x33, 255));
                    continue;
                }
                var h = Mathf.Max(4f, (rect.height - 8f) * total / peak);
                var okH = h * ok[i] / total;
                EditorGUI.DrawRect(new Rect(rect.x + i * slot + 2, baseline - okH, slot - 4, okH), Accent);
                EditorGUI.DrawRect(new Rect(rect.x + i * slot + 2, baseline - h, slot - 4, h - okH), Bad);
            }
        }

        void DrawConnect()
        {
            GUILayout.Label("Pick your AI. Each card has what to paste.", styleDim);
            GUILayout.Space(10);

            ClientCard("robot", "Claude Code", "Terminal. Run once, then ask away.", "claude", "claude mcp add --transport http unity " + Url(), () =>
            {
                if (IconButton("file-earmark-code", "Write .mcp.json in the project, shared with your team", styleButton, AccentLight, Text, 26f)) WriteProjectConfig();
            });

            ClientCard("display", "Claude Desktop", "Uses the bundled Node bridge. Add to claude_desktop_config.json.", "desktop", BridgeConfig(), null);

            ClientCard("cursor-fill", "Cursor", "Put this in .cursor/mcp.json.", "cursor", "{ \"mcpServers\": { \"unity\": { \"url\": \"" + Url() + "\" } } }", null);

            ClientCard("code-square", "VS Code", "Put this in .vscode/mcp.json.", "vscode", "{ \"servers\": { \"unity\": { \"type\": \"http\", \"url\": \"" + Url() + "\" } } }", null);

            DrawChatGpt();
        }

        void ClientCard(string icon, string name, string blurb, string key, string text, Action extra)
        {
            BeginCard();
            GUILayout.BeginHorizontal();
            IconLabel(icon, name, styleH2, AccentLight);
            GUILayout.FlexibleSpace();
            CopyButton(key, text);
            GUILayout.EndHorizontal();
            GUILayout.Label(blurb, styleDim);
            GUILayout.Space(4);
            CodeBox(text);
            if (extra != null)
            {
                GUILayout.Space(4);
                extra();
            }
            EndCard();
        }

        void DrawChatGpt()
        {
            var token = McpSettings.Token;
            BeginCard();
            IconLabel("chat-dots-fill", "ChatGPT", styleH2, AccentLight);
            GUILayout.Label("ChatGPT lives in the cloud, so it needs a public HTTPS address that forwards to this Editor. Requests that come through a tunnel are only answered with the token.", styleDim);
            GUILayout.Space(8);

            GUILayout.Label("<b>1.</b>  Open a tunnel", styleBody);
            GUILayout.BeginHorizontal();
            CodeBox("cloudflared tunnel --url http://127.0.0.1:" + McpSettings.Port);
            CopyButton("tunnel", "cloudflared tunnel --url http://127.0.0.1:" + McpSettings.Port, 92f);
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            GUILayout.Label("<b>2.</b>  Paste the address it prints", styleBody);
            tunnelUrl = GUILayout.TextField(tunnelUrl, styleField, GUILayout.Height(26));
            GUILayout.Space(6);

            GUILayout.Label("<b>3.</b>  Token", styleBody);
            GUILayout.BeginHorizontal();
            GUILayout.Label(showToken ? token : new string('•', 24), styleMono, GUILayout.Height(26));
            if (IconButton(showToken ? "eye-slash-fill" : "eye-fill", string.Empty, styleButton, AccentLight, Text, 26f, 36f)) showToken = !showToken;
            CopyButton("token", token, 36f, string.Empty);
            if (IconButton("arrow-repeat", string.Empty, styleButton, AccentLight, Text, 26f, 36f) &&
                EditorUtility.DisplayDialog("RavenLink", "Create a new token? Connectors using the old one stop working.", "New token", "Cancel"))
                McpSettings.RegenerateToken();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            GUILayout.Label("<b>4.</b>  Add this URL as a custom MCP connector in ChatGPT, with no other authentication", styleBody);
            var final = ConnectorUrl(token);
            CodeBox(showToken ? final : final.Replace(token, "••••••••"));
            GUILayout.BeginHorizontal();
            GUI.enabled = !string.IsNullOrWhiteSpace(tunnelUrl);
            CopyButton("connector", final, 190f, "Copy connector URL");
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            if (McpSettings.Access == AccessLevel.Full)
            {
                IconText("exclamation-triangle-fill", "Full access is on: whoever has this URL can run code in your Editor. Switch to Standard or Read-only on the Dashboard before opening a tunnel.", styleBody, Bad);
                GUILayout.Space(6);
            }
            IconText("shield-lock-fill", "The token is part of the URL, so treat the URL like a password. Turn on read-only mode if the AI only needs to look, make a new token afterwards and close the tunnel.", styleDim, Warn);
            EndCard();
        }

        string ConnectorUrl(string token)
        {
            var host = string.IsNullOrWhiteSpace(tunnelUrl) ? "https://YOUR-TUNNEL" : tunnelUrl.Trim().TrimEnd('/');
            if (host.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase)) host = host.Substring(0, host.Length - 4);
            return host + "/mcp?token=" + token;
        }

        string BridgeConfig()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpServer).Assembly);
            var bridge = package != null ? Path.Combine(package.resolvedPath, "Bridge~", "ravenlink-bridge.mjs").Replace('\\', '/') : "Bridge~/ravenlink-bridge.mjs";
            return "{ \"mcpServers\": { \"unity\": { \"command\": \"node\", \"args\": [\"" + bridge + "\"], \"env\": { \"RAVENLINK_URL\": \"" + Url() + "\" } } } }";
        }

        void WriteProjectConfig()
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            var file = Path.Combine(root, ".mcp.json");
            var json = "{\n  \"mcpServers\": {\n    \"unity\": {\n      \"type\": \"http\",\n      \"url\": \"" + Url() + "\"\n    }\n  }\n}\n";
            if (File.Exists(file))
            {
                GUIUtility.systemCopyBuffer = json;
                EditorUtility.DisplayDialog("RavenLink", ".mcp.json already exists, so it was left alone. The snippet is in your clipboard.", "OK");
                return;
            }
            File.WriteAllText(file, json);
            EditorUtility.DisplayDialog("RavenLink", "Wrote " + file, "OK");
        }

        void DrawTools()
        {
            var registry = McpServer.EnsureRegistry();
            var all = registry.All.ToList();

            GUILayout.BeginHorizontal();
            var searchRect = GUILayoutUtility.GetRect(20f, 26f, GUILayout.Width(20f), GUILayout.Height(26f));
            DrawIcon(new Rect(searchRect.x, searchRect.y + 5f, 16f, 16f), "search", Dim);
            search = GUILayout.TextField(search, styleField, GUILayout.Height(26));
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            FilterButton(ToolFilter.All, null, "All " + all.Count);
            FilterButton(ToolFilter.Read, "eye", "Read " + all.Count(t => t.ReadOnly));
            FilterButton(ToolFilter.Write, "wrench", "Write " + all.Count(t => !t.ReadOnly && !t.Destructive && !t.Elevated));
            FilterButton(ToolFilter.Destructive, "exclamation-triangle-fill", "Destructive " + all.Count(t => t.Destructive && !t.Elevated));
            FilterButton(ToolFilter.Full, "unlock-fill", "Full " + all.Count(t => t.Elevated));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(10);

            if (McpSettings.ReadOnlyMode)
            {
                BeginCard(styleCardTight);
                IconText("lock-fill", "Access level is Read-only: write tools are refused.", styleBody, Warn);
                EndCard();
            }

            var shown = all.Where(Matches).ToList();
            if (shown.Count == 0)
            {
                IconText("emoji-neutral", "No tool matches.", styleDim, Dim);
                return;
            }

            foreach (var group in shown.GroupBy(t => t.Group).OrderBy(g => GroupOrder(g.Key)))
            {
                IconLabel(GroupIcon(group.Key), group.Key + "   <color=#9ba1ae>" + group.Count() + "</color>", styleH2, AccentLight);
                GUILayout.Space(6);
                BeginCard(styleCardTight);
                var first = true;
                foreach (var tool in group)
                {
                    if (!first) Separator();
                    first = false;
                    DrawToolRow(tool);
                }
                EndCard();
            }
        }

        static bool Allowed(ToolDefinition tool)
        {
            var level = McpSettings.Access;
            if (!tool.ReadOnly && level == AccessLevel.ReadOnly) return false;
            if (tool.Elevated && level != AccessLevel.Full) return false;
            return true;
        }

        static int GroupOrder(string group)
        {
            if (group.Contains("Scene")) return 0;
            if (group.Contains("Components")) return 1;
            if (group.Contains("Assets")) return 2;
            if (group.Contains("Editor")) return 3;
            if (group.Contains("Performance")) return 4;
            if (group.Contains("Execution")) return 5;
            if (group.Contains("Build")) return 6;
            if (group.Contains("Tests")) return 7;
            if (group.Contains("Packages")) return 8;
            return 9;
        }

        static string GroupIcon(string group)
        {
            switch (group)
            {
                case "Scene": return "film";
                case "Components": return "puzzle-fill";
                case "Assets": return "box-seam-fill";
                case "Editor": return "wrench-adjustable";
                case "Performance": return "speedometer2";
                case "Execution": return "terminal-fill";
                case "Build": return "hammer";
                case "Tests": return "check2-circle";
                case "Packages": return "boxes";
                default: return "stars";
            }
        }

        void FilterButton(ToolFilter value, string icon, string label)
        {
            var on = filter == value;
            if (IconButton(icon, label, on ? styleSegmentOn : styleSegment, on ? AccentLight : Dim, on ? AccentLight : Dim, 24f)) filter = value;
            GUILayout.Space(4);
        }

        bool Matches(ToolDefinition tool)
        {
            switch (filter)
            {
                case ToolFilter.Read: if (!tool.ReadOnly) return false; break;
                case ToolFilter.Write: if (tool.ReadOnly || tool.Destructive || tool.Elevated) return false; break;
                case ToolFilter.Destructive: if (!tool.Destructive || tool.Elevated) return false; break;
                case ToolFilter.Full: if (!tool.Elevated) return false; break;
            }
            if (string.IsNullOrWhiteSpace(search)) return true;
            return tool.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   tool.Description.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void DrawToolRow(ToolDefinition tool)
        {
            var open = expanded.Contains(tool.Name);
            var row = GUILayoutUtility.GetRect(1, 26, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
            {
                if (open) expanded.Remove(tool.Name); else expanded.Add(tool.Name);
                Event.current.Use();
                Repaint();
            }
            if (Event.current.type == EventType.Repaint && row.Contains(Event.current.mousePosition))
                EditorGUI.DrawRect(row, new Color(1f, 1f, 1f, 0.03f));
            EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);

            DrawIcon(new Rect(row.x, row.y + 6, 12, 12), open ? "chevron-down" : "chevron-right", Dim);
            var locked = !Allowed(tool);
            GUI.Label(new Rect(row.x + 16, row.y + 4, row.width - 130, 18), tool.Name, locked ? styleToolNameDim : styleToolName);
            var badge = tool.Elevated ? "FULL" : tool.ReadOnly ? "READ" : tool.Destructive ? "DANGER" : "WRITE";
            var badgeStyle = tool.Elevated ? styleBadgeFull : tool.ReadOnly ? styleBadgeRead : tool.Destructive ? styleBadgeDanger : styleBadgeWrite;
            GUI.Label(new Rect(row.xMax - 72, row.y + 4, 66, 18), badge, badgeStyle);
            if (locked) DrawIcon(new Rect(row.xMax - 94, row.y + 6, 13, 13), "lock-fill", Dim);

            if (!open) return;
            GUILayout.BeginHorizontal();
            GUILayout.Space(16);
            GUILayout.BeginVertical();
            GUILayout.Label(tool.Description, styleBody);
            GUILayout.Space(4);
            if (tool.Params.Count == 0) GUILayout.Label("No arguments.", styleDim);
            foreach (var p in tool.Params)
                GUILayout.Label("<color=#e6b956>" + p.Name + "</color>  <color=#9ba1ae>" + p.Type + (p.Required ? " · required" : string.Empty) + "</color>\n" + p.Description, styleDim);
            GUILayout.Space(6);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        void DrawActivity()
        {
            var calls = McpBootstrap.RecentCalls();

            BeginCard();
            IconLabel("bar-chart-fill", "Calls per 5 seconds", styleH2, AccentLight);
            GUILayout.Space(8);
            DrawActivityGraph(calls, 64f);
            EndCard();

            GUILayout.BeginHorizontal();
            if (IconButton("x-circle-fill", "Errors only", errorsOnly ? styleSegmentOn : styleSegment, Bad, errorsOnly ? AccentLight : Dim, 24f)) errorsOnly = !errorsOnly;
            GUILayout.FlexibleSpace();
            if (IconButton("journal-text", "Audit log", styleButton, AccentLight, Text, 24f)) RevealAudit();
            GUILayout.Space(4);
            if (IconButton("eraser-fill", "Clear", styleButton, AccentLight, Text, 24f)) McpBootstrap.ClearCalls();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            var shown = calls.Where(c => !errorsOnly || !c.Ok).Reverse().Take(60).ToList();
            if (shown.Count == 0)
            {
                IconText(calls.Length == 0 ? "emoji-neutral" : "check-circle-fill", calls.Length == 0 ? "Nothing yet. Ask your AI to do something." : "No errors.", styleDim, calls.Length == 0 ? Dim : Good);
                return;
            }

            BeginCard(styleCardTight);
            var first = true;
            foreach (var c in shown)
            {
                if (!first) Separator();
                first = false;
                GUILayout.Space(3);
                GUILayout.BeginHorizontal();
                var statusRect = GUILayoutUtility.GetRect(22f, 18f, GUILayout.Width(22f), GUILayout.Height(18f));
                DrawIcon(new Rect(statusRect.x, statusRect.y + 1f, 16f, 16f), c.Ok ? "check-circle-fill" : "x-circle-fill", c.Ok ? Good : Bad);
                GUILayout.Label(c.Tool, c.Ok ? styleToolName : styleToolNameBad);
                GUILayout.FlexibleSpace();
                GUILayout.Label(c.Milliseconds + " ms", styleDim, GUILayout.Width(60));
                GUILayout.Label(c.Time.ToString("HH:mm:ss"), styleDim, GUILayout.Width(58));
                GUILayout.EndHorizontal();
                if (!c.Ok && !string.IsNullOrEmpty(c.Note)) GUILayout.Label("      " + c.Note, styleDim);
                GUILayout.Space(3);
            }
            EndCard();
        }

        GUIStyle styleSegmentToggle(bool on)
        {
            return on ? styleSegmentOn : styleSegment;
        }
    }
}
