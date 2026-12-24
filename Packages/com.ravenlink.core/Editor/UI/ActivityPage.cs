using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    static class CallRows
    {
        public static string IconOf(CallRecord call)
        {
            if (!call.Ok) return "exclamation-triangle-fill";
            if (call.Tool == BatchRun.ToolName) return "boxes";
            switch (AiActivity.KindOf(call.Tool))
            {
                case AiActivity.Kind.Create: return "stars";
                case AiActivity.Kind.Edit: return "arrow-left-right";
                case AiActivity.Kind.Property: return "wrench-adjustable";
                case AiActivity.Kind.Delete: return "x-circle-fill";
                default: return "activity";
            }
        }

        public static List<CallRow> Pool(VisualElement parent, int size, bool detailed)
        {
            var rows = new List<CallRow>(size);
            for (var i = 0; i < size; i++)
            {
                var row = new CallRow(detailed);
                row.Bind(null);
                rows.Add(row);
                parent.Add(row);
            }
            return rows;
        }
    }

    sealed class CallRow : VisualElement
    {
        readonly Image kind;
        readonly Label tool;
        readonly Label target;
        readonly Label duration;
        readonly Label clock;
        readonly Label note;
        CallRecord call;

        public CallRow(bool detailed)
        {
            AddToClassList("rl-feed-row");
            var line = Ui.Box(this, "rl-row");
            kind = Ui.Icon(line, "activity", 12f);
            kind.AddToClassList("rl-kind");
            tool = Ui.Text(line, string.Empty, "rl-call");
            target = Ui.Text(line, string.Empty, "rl-sub rl-object");
            duration = Ui.Text(line, string.Empty, "rl-sub rl-gap");
            if (detailed)
            {
                clock = Ui.Text(line, string.Empty, "rl-sub rl-gap");
                note = Ui.Text(this, string.Empty, "rl-sub");
            }
            RegisterCallback<ClickEvent>(_ => Frame());
        }

        public void Bind(CallRecord value)
        {
            call = value;
            Ui.Show(this, value != null);
            if (value == null) return;
            kind.image = McpIcons.Bootstrap(CallRows.IconOf(value));
            tool.text = value.Tool;
            tool.EnableInClassList("rl-alert", !value.Ok);
            target.text = value.Target ?? string.Empty;
            duration.text = value.Milliseconds + " ms";
            var framed = value.Subject != null;
            EnableInClassList("rl-feed-row--link", framed);
            tooltip = framed ? "Show it in the Scene view" : string.Empty;
            if (note == null) return;
            clock.text = value.Time.ToString("HH:mm:ss");
            var failed = !value.Ok && !string.IsNullOrEmpty(value.Note);
            note.text = failed ? value.Note : string.Empty;
            Ui.Show(note, failed);
        }

        public void Enter()
        {
            AddToClassList("rl-feed-row--enter");
            schedule.Execute(() => RemoveFromClassList("rl-feed-row--enter")).StartingIn(30);
        }

        void Frame()
        {
            var subject = call != null ? call.Subject as GameObject : null;
            if (subject == null) return;
            Selection.activeGameObject = subject;
            EditorGUIUtility.PingObject(subject);
            var view = SceneView.lastActiveSceneView;
            if (view == null) return;
            var bounds = AiActivity.BoundsOf(subject);
            bounds.Expand(Mathf.Max(3f, bounds.size.magnitude * 1.5f));
            view.Frame(bounds, false);
        }
    }

    sealed class FeedCard : RavenView
    {
        readonly List<CallRow> rows;
        readonly Label empty;
        int revision = -1;
        int total = McpBootstrap.TotalCalls;

        public FeedCard(int size)
        {
            var card = Ui.Card(this, "activity", "Activity");
            empty = Ui.Text(card, "Nothing yet. Ask your AI to do something.", "rl-sub rl-top");
            rows = CallRows.Pool(card, size, false);
        }

        public override void Refresh()
        {
            if (McpBootstrap.Revision == revision) return;
            revision = McpBootstrap.Revision;
            var calls = McpBootstrap.RecentCalls();
            var fresh = McpBootstrap.TotalCalls - total;
            total = McpBootstrap.TotalCalls;
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].Bind(i < calls.Length ? calls[calls.Length - 1 - i] : null);
                if (i < fresh) rows[i].Enter();
            }
            Ui.Show(empty, calls.Length == 0);
        }
    }

    sealed class ActivityPage : RavenPage
    {
        public ActivityPage(WindowState state)
        {
            Part(new StatsCard());
            Part(new CallGraph());
            Part(new CallList(state));
        }
    }

    sealed class StatsCard : RavenView
    {
        readonly Label requests;
        readonly Label calls;
        readonly Label errors;
        readonly Label average;
        (int Requests, int Revision) shown = (-1, -1);

        public StatsCard()
        {
            AddToClassList("rl-stats");
            requests = Ui.Stat(this, "Requests");
            calls = Ui.Stat(this, "Tool calls");
            errors = Ui.Stat(this, "Errors");
            average = Ui.Stat(this, "Avg time");
        }

        public override void Refresh()
        {
            var next = (McpServer.Instance.RequestCount, McpBootstrap.Revision);
            if (next == shown) return;
            shown = next;
            var recent = McpBootstrap.RecentCalls();
            requests.text = next.RequestCount.ToString();
            calls.text = McpBootstrap.TotalCalls.ToString();
            errors.text = McpBootstrap.TotalErrors.ToString();
            errors.EnableInClassList("rl-alert", McpBootstrap.TotalErrors > 0);
            average.text = (recent.Length == 0 ? 0 : (int)recent.Average(c => c.Milliseconds)) + " ms";
        }
    }

    sealed class CallGraph : RavenView
    {
        const int Buckets = 24;
        const double BucketSeconds = 5.0;
        const float Tallest = 46f;
        readonly VisualElement[] ok = new VisualElement[Buckets];
        readonly VisualElement[] failed = new VisualElement[Buckets];
        readonly int[] good = new int[Buckets];
        readonly int[] bad = new int[Buckets];
        CallRecord[] calls;
        int revision = -1;
        double next;

        public CallGraph()
        {
            var card = Ui.Card(this, "bar-chart-fill", "Calls per 5 seconds");
            var graph = Ui.Box(card, "rl-graph");
            for (var i = 0; i < Buckets; i++)
            {
                var bar = Ui.Box(graph, "rl-bar");
                failed[i] = Ui.Box(bar, "rl-bar-failed");
                ok[i] = Ui.Box(bar, "rl-bar-ok");
            }
        }

        public override void Refresh()
        {
            var changed = McpBootstrap.Revision != revision;
            var now = EditorApplication.timeSinceStartup;
            if (!changed && now < next) return;
            next = now + 1.0;
            if (changed)
            {
                revision = McpBootstrap.Revision;
                calls = McpBootstrap.RecentCalls();
            }
            Count();
            Draw();
        }

        void Count()
        {
            for (var i = 0; i < Buckets; i++) good[i] = bad[i] = 0;
            var now = System.DateTime.Now;
            for (var i = 0; i < calls.Length; i++)
            {
                var index = Buckets - 1 - (int)((now - calls[i].Time).TotalSeconds / BucketSeconds);
                if (index < 0 || index >= Buckets) continue;
                if (calls[i].Ok) good[index]++;
                else bad[index]++;
            }
        }

        void Draw()
        {
            var peak = 1;
            for (var i = 0; i < Buckets; i++) peak = Mathf.Max(peak, good[i] + bad[i]);
            for (var i = 0; i < Buckets; i++)
            {
                var sum = good[i] + bad[i];
                var height = sum == 0 ? 0f : Mathf.Max(4f, Tallest * sum / peak);
                var passed = sum == 0 ? 2f : height * good[i] / sum;
                ok[i].EnableInClassList("rl-bar-idle", sum == 0);
                ok[i].style.height = passed;
                failed[i].style.height = sum == 0 ? 0f : height - passed;
                Ui.Show(failed[i], bad[i] > 0);
            }
        }
    }

    sealed class CallList : RavenView
    {
        const int Shown = 60;
        readonly WindowState state;
        readonly Button errorsOnly;
        readonly Label empty;
        readonly VisualElement card;
        readonly List<CallRow> rows;
        int revision = -1;

        public CallList(WindowState state)
        {
            this.state = state;
            var bar = Ui.Box(this, "rl-row");
            bar.style.marginBottom = 8f;
            bar.style.marginLeft = 4f;
            bar.style.marginRight = 4f;
            errorsOnly = Ui.Button(bar, "rl-seg", "x-circle-fill", "Errors only", () =>
            {
                state.ErrorsOnly = !state.ErrorsOnly;
                revision = -1;
                Refresh();
            });
            Ui.Box(bar, "rl-grow");
            Ui.Button(bar, "rl-btn rl-btn--quiet", "journal-text", "Audit log", AccessCard.RevealAudit);
            Ui.Button(bar, "rl-btn rl-btn--quiet rl-gap", "eraser-fill", "Clear", McpBootstrap.ClearCalls);
            empty = Ui.Text(this, string.Empty, "rl-sub rl-caption");
            card = Ui.Box(this, "rl-card");
            rows = CallRows.Pool(card, Shown, true);
        }

        public override void Refresh()
        {
            if (McpBootstrap.Revision == revision) return;
            revision = McpBootstrap.Revision;
            errorsOnly.EnableInClassList("rl-seg--on", state.ErrorsOnly);
            var calls = McpBootstrap.RecentCalls();
            var listed = calls.Where(c => !state.ErrorsOnly || !c.Ok).Reverse().Take(Shown).ToList();
            for (var i = 0; i < rows.Count; i++) rows[i].Bind(i < listed.Count ? listed[i] : null);
            empty.text = calls.Length == 0 ? "Nothing yet. Ask your AI to do something." : "No errors.";
            Ui.Show(empty, listed.Count == 0);
            Ui.Show(card, listed.Count > 0);
        }
    }
}
