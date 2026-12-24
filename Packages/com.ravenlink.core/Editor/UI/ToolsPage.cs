using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace RavenLink
{
    sealed class ToolsPage : RavenPage
    {
        public ToolsPage(WindowState state)
        {
            Part(new ToolList(state));
        }
    }

    sealed class ToolList : RavenView
    {
        readonly WindowState state;
        readonly List<ToolDefinition> tools;
        readonly Button[] filters = new Button[5];
        readonly VisualElement banner;
        readonly VisualElement list;
        int revision = -1;

        public ToolList(WindowState state)
        {
            this.state = state;
            tools = McpServer.EnsureRegistry().All.ToList();
            var search = Ui.Box(this, "rl-row rl-card");
            Ui.Icon(search, "search", 14f).AddToClassList("rl-icon--muted");
            var field = new TextField { value = state.Search };
            field.AddToClassList("rl-field");
            field.AddToClassList("rl-grow");
            field.AddToClassList("rl-gap");
            field.RegisterValueChangedCallback(change =>
            {
                state.Search = change.newValue;
                Fill();
            });
            search.Add(field);
            Filters(Ui.Box(this, "rl-wrap"));
            banner = Ui.Box(this, "rl-card rl-card--warn");
            Ui.Text(banner, "Access level is Read-only: write tools are refused.", "rl-text rl-strong");
            list = Ui.Box(this, null);
        }

        void Filters(VisualElement row)
        {
            row.style.marginLeft = 4f;
            var labels = new[]
            {
                "All " + tools.Count,
                "Read " + tools.Count(t => t.ReadOnly),
                "Write " + tools.Count(t => !t.ReadOnly && !t.Destructive && !t.Elevated),
                "Destructive " + tools.Count(t => t.Destructive && !t.Elevated),
                "Full " + tools.Count(t => t.Elevated)
            };
            for (var i = 0; i < filters.Length; i++)
            {
                var value = i;
                filters[i] = Ui.Button(row, "rl-seg", null, labels[i], () =>
                {
                    state.Filter = value;
                    Fill();
                });
            }
        }

        bool Matches(ToolDefinition tool)
        {
            switch (state.Filter)
            {
                case 1: if (!tool.ReadOnly) return false; break;
                case 2: if (tool.ReadOnly || tool.Destructive || tool.Elevated) return false; break;
                case 3: if (!tool.Destructive || tool.Elevated) return false; break;
                case 4: if (!tool.Elevated) return false; break;
            }
            if (string.IsNullOrWhiteSpace(state.Search)) return true;
            return tool.Name.IndexOf(state.Search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   tool.Description.IndexOf(state.Search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool Allowed(ToolDefinition tool)
        {
            var level = McpSettings.Access;
            if (!tool.ReadOnly && level == AccessLevel.ReadOnly) return false;
            return !tool.Elevated || level == AccessLevel.Full;
        }

        static int Order(string group)
        {
            var order = new[] { "Scene", "Components", "Assets", "Editor", "Performance", "Execution", "Build", "Tests", "Packages" };
            var index = Array.FindIndex(order, group.Contains);
            return index < 0 ? order.Length : index;
        }

        static string Icon(string group)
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

        void Fill()
        {
            for (var i = 0; i < filters.Length; i++) filters[i].EnableInClassList("rl-seg--on", i == state.Filter);
            list.Clear();
            var shown = tools.Where(Matches).ToList();
            if (shown.Count == 0) Ui.Text(list, "No tool matches.", "rl-sub rl-caption");
            foreach (var group in shown.GroupBy(t => t.Group).OrderBy(g => Order(g.Key)))
            {
                var head = Ui.Box(list, "rl-row");
                head.style.marginLeft = 6f;
                head.style.marginBottom = 4f;
                Ui.Icon(head, Icon(group.Key), 14f);
                Ui.Text(head, group.Key, "rl-heading");
                Ui.Text(head, group.Count().ToString(), "rl-sub rl-gap");
                var card = Ui.Box(list, "rl-card");
                foreach (var tool in group) Row(card, tool);
            }
        }

        void Row(VisualElement card, ToolDefinition tool)
        {
            VisualElement detail = null;
            Image chevron = null;
            var row = Ui.Button(card, "rl-tool-row", null, null, () =>
            {
                var open = !state.Expanded.Remove(tool.Name);
                if (open) state.Expanded.Add(tool.Name);
                Ui.Show(detail, open);
                chevron.image = McpIcons.Bootstrap(open ? "chevron-down" : "chevron-right");
            });
            var expanded = state.Expanded.Contains(tool.Name);
            chevron = Ui.Icon(row, expanded ? "chevron-down" : "chevron-right", 11f);
            chevron.AddToClassList("rl-icon--muted");
            var locked = !Allowed(tool);
            Ui.Text(row, tool.Name, locked ? "rl-tool-name rl-tool-name--locked" : "rl-tool-name");
            if (locked) Ui.Icon(row, "lock-fill", 12f).AddToClassList("rl-icon--muted");
            var kind = tool.Elevated ? "full" : tool.ReadOnly ? "read" : tool.Destructive ? "danger" : "write";
            Ui.Text(row, kind.ToUpperInvariant(), "rl-badge rl-badge--" + kind);
            detail = Detail(card, tool);
            Ui.Show(detail, expanded);
        }

        static VisualElement Detail(VisualElement card, ToolDefinition tool)
        {
            var detail = Ui.Box(card, "rl-tool-detail");
            Ui.Text(detail, tool.Description, "rl-text");
            if (tool.Params.Count == 0) Ui.Text(detail, "No arguments.", "rl-sub rl-top");
            foreach (var p in tool.Params)
            {
                var line = Ui.Box(detail, "rl-row rl-top");
                Ui.Text(line, p.Name, "rl-text rl-strong");
                Ui.Text(line, p.Type + (p.Required ? " · required" : string.Empty), "rl-sub rl-gap");
                Ui.Text(detail, p.Description, "rl-sub");
            }
            return detail;
        }

        public override void Refresh()
        {
            if (McpSettings.Revision == revision) return;
            revision = McpSettings.Revision;
            Ui.Show(banner, McpSettings.Access == AccessLevel.ReadOnly);
            Fill();
        }
    }
}
