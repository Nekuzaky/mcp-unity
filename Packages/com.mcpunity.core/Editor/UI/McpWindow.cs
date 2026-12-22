using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace McpUnity
{
    public sealed partial class McpWindow : EditorWindow
    {
        enum Tab { Dashboard, Connect, Tools, Graphics, Activity }
        enum ToolFilter { All, Read, Write, Destructive, Full }

        const float MaxContentWidth = 980f;
        const string StartMenu = "Tools/MCP Unity/Start Server";
        const string StopMenu = "Tools/MCP Unity/Stop Server";
        const string DocsUrl = "https://github.com/Nekuzaky/mcp-unity/tree/main/docs/wiki";
        const string ChangelogUrl = "https://github.com/Nekuzaky/mcp-unity/blob/main/Packages/com.mcpunity.core/CHANGELOG.md";
        const string IssuesUrl = "https://github.com/Nekuzaky/mcp-unity/issues/new/choose";
        const string SponsorUrl = "https://github.com/sponsors/nekuzaky";

        Tab tab;
        ToolFilter filter;
        string search = string.Empty;
        string portText;
        string tunnelUrl = string.Empty;
        string copiedKey;
        double copiedUntil;
        double nextRepaint;
        bool showToken;
        bool errorsOnly;
        Vector2 scroll;
        readonly HashSet<string> expanded = new HashSet<string>();

        [MenuItem("Tools/MCP Unity/Server", false, 0)]
        public static void Open()
        {
            var window = GetWindow<McpWindow>();
            window.titleContent = new GUIContent("MCP Unity");
            window.minSize = new Vector2(520f, 560f);
            window.Show();
        }

        [MenuItem(StartMenu, false, 20)]
        static void StartFromMenu() { McpBootstrap.StartServer(); }

        [MenuItem(StartMenu, true)]
        static bool CanStartFromMenu()
        {
            var running = McpServer.Instance.Running;
            Menu.SetChecked(StartMenu, running);
            return !running;
        }

        [MenuItem(StopMenu, false, 21)]
        static void StopFromMenu() { McpBootstrap.StopServer(); }

        [MenuItem(StopMenu, true)]
        static bool CanStopFromMenu() { return McpServer.Instance.Running; }

        [MenuItem("Tools/MCP Unity/Documentation", false, 40)]
        static void OpenDocs() { Application.OpenURL(DocsUrl); }

        void OnEnable()
        {
            titleContent = new GUIContent("MCP Unity", McpIcons.Logo);
            minSize = new Vector2(520f, 560f);
            portText = McpSettings.Port.ToString();
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            ReleaseTextures();
        }

        void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < nextRepaint) return;
            nextRepaint = now + (tab == Tab.Graphics || AiActivity.Working ? 0.1 : 0.25);
            Repaint();
        }

        void OnGUI()
        {
            EnsureStyles();
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), Bg);

            DrawHeader();
            DrawTabs();

            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.BeginHorizontal();
            GUILayout.Space(16);
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.MaxWidth(MaxContentWidth), GUILayout.ExpandWidth(true));
            GUILayout.Space(14);
            switch (tab)
            {
                case Tab.Dashboard: DrawDashboard(); break;
                case Tab.Connect: DrawConnect(); break;
                case Tab.Tools: DrawTools(); break;
                case Tab.Graphics: DrawGraphics(); break;
                default: DrawActivity(); break;
            }
            GUILayout.Space(8);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.Space(16);
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();

            DrawFooter();
        }

        void DrawHeader()
        {
            var band = GUILayoutUtility.GetRect(1, 3, GUILayout.ExpandWidth(true));
            const int slices = 48;
            var width = band.width / slices;
            for (var i = 0; i < slices; i++)
                EditorGUI.DrawRect(new Rect(band.x + i * width, band.y, width + 1, band.height), Color.Lerp(AccentLight, Accent, i / (float)slices));

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUILayout.Space(16);
            DrawLogo(GUILayoutUtility.GetRect(40, 40, GUILayout.Width(40), GUILayout.Height(40)));
            GUILayout.Space(10);
            GUILayout.BeginVertical();
            GUILayout.Label("MCP Unity", styleTitle);
            GUILayout.Label("v" + McpInfo.Version + "  ·  Unity " + Application.unityVersion, styleDim);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            var server = McpServer.Instance;
            GUILayout.BeginVertical();
            GUILayout.Space(7);
            Pill(server.Running, server.Running ? "Running  ·  :" + server.Port : "Stopped");
            GUILayout.EndVertical();
            GUILayout.Space(16);
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        void DrawTabs()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(10);
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var selected = t == tab;
                if (IconButton(TabIcon(t), TabLabel(t), selected ? styleTabOn : styleTab, selected ? Accent : Dim, selected ? Text : Dim, 32f, -1f, 15f)) { tab = t; scroll = Vector2.zero; }
                if (selected)
                {
                    var r = GUILayoutUtility.GetLastRect();
                    EditorGUI.DrawRect(new Rect(r.x + 10, r.yMax - 2, r.width - 20, 2), Accent);
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            var line = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(line, Border);
        }

        static string TabLabel(Tab t)
        {
            switch (t)
            {
                case Tab.Dashboard: return "Dashboard";
                case Tab.Connect: return "Connect";
                case Tab.Tools: return "Tools";
                case Tab.Graphics: return "Graphics";
                default: return "Activity";
            }
        }

        static string TabIcon(Tab t)
        {
            switch (t)
            {
                case Tab.Dashboard: return "house-door-fill";
                case Tab.Connect: return "plug-fill";
                case Tab.Tools: return "tools";
                case Tab.Graphics: return "speedometer2";
                default: return "activity";
            }
        }

        void DrawFooter()
        {
            var line = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(line, Border);
            GUILayout.BeginHorizontal();
            GUILayout.Space(12);
            if (LinkButton("book", "Docs")) Application.OpenURL(DocsUrl);
            if (LinkButton("file-earmark-text", "Changelog")) Application.OpenURL(ChangelogUrl);
            if (LinkButton("bug-fill", "Report a bug")) Application.OpenURL(IssuesUrl);
            GUILayout.FlexibleSpace();
            if (LinkButton("heart-fill", "Sponsor")) Application.OpenURL(SponsorUrl);
            GUILayout.Space(12);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        void Copy(string key, string text)
        {
            GUIUtility.systemCopyBuffer = text;
            copiedKey = key;
            copiedUntil = EditorApplication.timeSinceStartup + 1.6;
        }

        bool CopyButton(string key, string text, float width = 92f, string label = "Copy")
        {
            var done = copiedKey == key && EditorApplication.timeSinceStartup < copiedUntil;
            var clicked = done
                ? IconButton("check2", string.IsNullOrEmpty(label) ? string.Empty : "Copied", styleButtonGood, Good, Good, 26f, width)
                : IconButton("clipboard", label, styleButton, AccentLight, Text, 26f, width);
            if (clicked) Copy(key, text);
            return clicked;
        }

        string Url() { return "http://127.0.0.1:" + McpSettings.Port + "/mcp"; }

        static string AgeText(TimeSpan span)
        {
            if (span.TotalSeconds < 60) return (int)span.TotalSeconds + " s";
            if (span.TotalMinutes < 60) return (int)span.TotalMinutes + " min";
            return (int)span.TotalHours + " h " + span.Minutes + " min";
        }
    }
}
