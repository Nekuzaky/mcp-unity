using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    enum WindowTab { Dashboard, Connect, Tools, Graphics, Activity }

    [Serializable]
    sealed class WindowState
    {
        public WindowTab Tab;
        public string Search = string.Empty;
        public int Filter;
        public bool ErrorsOnly;
        public string TunnelUrl = string.Empty;
        public bool ShowToken;
        public List<string> Expanded = new List<string>();
    }

    abstract class RavenPage : RavenView
    {
        readonly List<RavenView> parts = new List<RavenView>();

        protected RavenPage()
        {
            AddToClassList("rl-page");
        }

        protected void Part(RavenView part)
        {
            parts.Add(part);
            Add(part);
        }

        public override void Refresh()
        {
            for (var i = 0; i < parts.Count; i++) parts[i].Refresh();
        }
    }

    sealed class HeaderBar : RavenView
    {
        readonly VisualElement pill;
        readonly VisualElement dot;
        readonly Label pillText;
        readonly Button toggle;
        int mode = -1;
        int port = -1;

        public HeaderBar()
        {
            AddToClassList("rl-header");
            Ui.Icon(Ui.Box(this, "rl-logo"), null, Color.white, 26f);
            var column = Ui.Box(this, "rl-grow");
            Ui.Text(column, "RavenLink", "rl-title");
            Ui.Text(column, Application.productName + " · Unity " + Short(Application.unityVersion), "rl-sub");
            pill = Ui.Box(this, "rl-pill");
            dot = Ui.Box(pill, "rl-dot");
            pillText = Ui.Text(pill, string.Empty, "rl-text rl-strong");
            toggle = Ui.Button(this, "rl-btn rl-btn--quiet", "stop-fill", "Stop", Flip);
        }

        static string Short(string version)
        {
            var parts = version.Split('.');
            return parts.Length < 2 ? version : parts[0] + "." + parts[1];
        }

        static void Flip()
        {
            if (McpServer.Instance.Running) McpBootstrap.StopServer();
            else McpBootstrap.StartServer();
        }

        public override void Refresh()
        {
            var server = McpServer.Instance;
            var next = !server.Running ? 0 : EditorApplication.isCompiling ? 2 : 1;
            if (next == mode && server.Port == port) return;
            mode = next;
            port = server.Port;
            pill.EnableInClassList("rl-pill--on", next == 1);
            pill.EnableInClassList("rl-pill--busy", next == 2);
            dot.style.backgroundColor = next == 1 ? Ui.Good : next == 2 ? Ui.Warn : Ui.Bad;
            pillText.text = next == 0 ? "Stopped" : next == 2 ? "Compiling" : "Running · " + port;
            toggle.Q<Label>().text = server.Running ? "Stop" : "Start";
            toggle.Q<Image>().image = McpIcons.Bootstrap(server.Running ? "stop-fill" : "play-fill");
            toggle.EnableInClassList("rl-btn--primary", !server.Running);
        }
    }

    public sealed class McpWindow : EditorWindow
    {
        const long RefreshMilliseconds = 200;
        const string StartMenu = "Tools/RavenLink/Start Server";
        const string StopMenu = "Tools/RavenLink/Stop Server";
        const string Repository = "https://github.com/Nekuzaky/ravenlink";
        const string DocsUrl = Repository + "/tree/main/docs/wiki";
        const string ChangelogUrl = Repository + "/blob/main/Packages/com.ravenlink.core/CHANGELOG.md";
        const string IssuesUrl = Repository + "/issues/new/choose";
        const string SponsorUrl = "https://github.com/sponsors/nekuzaky";

        [SerializeField] WindowState state = new WindowState();
        readonly Button[] tabs = new Button[5];
        HeaderBar header;
        ScrollView scroll;
        RavenView page;
        Connections connections;

        [MenuItem("Tools/RavenLink/Server", false, 0)]
        public static void Open()
        {
            var window = GetWindow<McpWindow>();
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

        [MenuItem("Tools/RavenLink/Documentation", false, 40)]
        static void OpenDocs() { Application.OpenURL(DocsUrl); }

        void OnEnable()
        {
            titleContent = new GUIContent("RavenLink", McpIcons.Logo);
            minSize = new Vector2(520f, 560f);
        }

        void OnFocus()
        {
            connections?.Invalidate();
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            Ui.Theme(root);
            root.AddToClassList("rl-root");
            connections = new Connections();
            header = new HeaderBar();
            root.Add(header);
            BuildTabs(root);
            scroll = new ScrollView();
            scroll.AddToClassList("rl-scroll");
            root.Add(scroll);
            BuildFooter(root);
            OpenTab(state.Tab);
            root.schedule.Execute(Refresh).Every(RefreshMilliseconds);
        }

        void BuildTabs(VisualElement root)
        {
            var bar = Ui.Box(root, "rl-tabs");
            var icons = new[] { "house-door-fill", "plug-fill", "tools", "speedometer2", "activity" };
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = (WindowTab)i;
                tabs[i] = Ui.Button(bar, "rl-tab", icons[i], tab.ToString(), () => OpenTab(tab));
            }
        }

        static void BuildFooter(VisualElement root)
        {
            var bar = Ui.Box(root, "rl-footer");
            Ui.Button(bar, "rl-foot", "book", "Docs", () => Application.OpenURL(DocsUrl));
            Ui.Button(bar, "rl-foot", "file-earmark-text", "Changelog", () => Application.OpenURL(ChangelogUrl));
            Ui.Button(bar, "rl-foot", "bug-fill", "Report a bug", () => Application.OpenURL(IssuesUrl));
            Ui.Box(bar, "rl-grow");
            Ui.Button(bar, "rl-foot", "heart-fill", "Sponsor", () => Application.OpenURL(SponsorUrl));
        }

        internal void OpenTab(WindowTab tab)
        {
            state.Tab = tab;
            for (var i = 0; i < tabs.Length; i++) tabs[i].EnableInClassList("rl-tab--on", i == (int)tab);
            scroll.Clear();
            page = Build(tab);
            scroll.Add(page);
            scroll.scrollOffset = Vector2.zero;
            Refresh();
        }

        RavenView Build(WindowTab tab)
        {
            switch (tab)
            {
                case WindowTab.Connect: return new ConnectPage(connections, state);
                case WindowTab.Tools: return new ToolsPage(state);
                case WindowTab.Graphics: return new GraphicsPage();
                case WindowTab.Activity: return new ActivityPage(state);
                default: return new DashboardPage(connections);
            }
        }

        void Refresh()
        {
            if (header == null || page == null) return;
            header.Refresh();
            page.Refresh();
        }
    }
}
