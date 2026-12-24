using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    sealed class DashboardPage : RavenPage
    {
        public DashboardPage(Connections connections)
        {
            Part(new ServerErrorCard());
            Part(new LinkStrip());
            Part(new ReviewCard());
            Part(new ClientGrid(connections));
            Part(new FeedCard(5));
            Part(new SceneCard());
            Part(new AccessCard());
            Part(new ServerCard(connections));
        }
    }

    sealed class ServerErrorCard : RavenView
    {
        readonly Label message;
        string shown = string.Empty;

        public ServerErrorCard()
        {
            var card = Ui.Box(this, "rl-card rl-card--bad");
            var line = Ui.Box(card, "rl-row");
            Ui.Icon(line, "exclamation-triangle-fill", 14f);
            message = Ui.Text(line, string.Empty, "rl-text rl-strong rl-grow rl-gap");
            Ui.Text(card, "Another program or Unity project probably uses this port. Change it below, then press Start.", "rl-sub rl-top");
            Ui.Show(this, false);
        }

        public override void Refresh()
        {
            var error = McpServer.Instance.Running ? null : McpServer.Instance.LastError;
            if (error == shown) return;
            shown = error;
            message.text = error ?? string.Empty;
            Ui.Show(this, !string.IsNullOrEmpty(error));
        }
    }

    sealed class LinkTrack : VisualElement
    {
        const float Dash = 5f;
        bool broken;

        public LinkTrack()
        {
            AddToClassList("rl-track");
            generateVisualContent += Draw;
        }

        public void Set(bool isBroken, bool lit)
        {
            broken = isBroken;
            EnableInClassList("rl-track--lit", lit);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var width = contentRect.width;
            var height = contentRect.height;
            if (width <= 0f || height <= 0f) return;
            var painter = context.painter2D;
            painter.lineWidth = height;
            painter.strokeColor = resolvedStyle.color;
            painter.BeginPath();
            var step = broken ? Dash * 2f : width;
            var length = broken ? Dash : width;
            for (var x = 0f; x < width; x += step)
            {
                painter.MoveTo(new Vector2(x, height * 0.5f));
                painter.LineTo(new Vector2(Mathf.Min(x + length, width), height * 0.5f));
            }
            painter.Stroke();
        }
    }

    sealed class LinkStrip : RavenView
    {
        readonly Label client;
        readonly Image clientIcon;
        readonly Label caption;
        readonly LinkTrack track;
        readonly VisualElement packet;
        IVisualElementScheduledItem hide;
        ClientKind kind = (ClientKind)(-1);
        int revision = McpBootstrap.Revision;
        string last;
        string tool;
        bool working = true;
        bool running = true;

        public LinkStrip()
        {
            var strip = Ui.Box(this, "rl-link");
            var from = Ui.Box(strip, "rl-node");
            clientIcon = Ui.Icon(from, "robot", 15f);
            client = Ui.Text(from, string.Empty, "rl-text rl-gap");
            track = new LinkTrack();
            strip.Add(track);
            packet = Ui.Box(track, "rl-packet");
            var unity = Ui.Box(strip, "rl-node");
            Ui.Icon(unity, "box-seam-fill", 15f);
            Ui.Text(unity, "Unity", "rl-text rl-gap");
            caption = Ui.Text(this, string.Empty, "rl-sub rl-caption");
            var calls = McpBootstrap.RecentCalls();
            if (calls.Length > 0) last = Summary(calls[calls.Length - 1]);
        }

        static string Summary(CallRecord call)
        {
            return string.IsNullOrEmpty(call.Target) ? call.Tool : call.Tool + " · " + call.Target;
        }

        public override void Refresh()
        {
            var recent = McpServer.Instance.Clients.MostRecent();
            if (recent != kind) Name(recent);
            var arrived = McpBootstrap.Revision != revision;
            if (arrived) Receive();
            var busy = AiActivity.Working;
            var up = McpServer.Instance.Running;
            if (!arrived && busy == working && up == running && ReferenceEquals(AiActivity.Tool, tool)) return;
            if (up != running) track.Set(!up, false);
            working = busy;
            running = up;
            tool = AiActivity.Tool;
            caption.text = !up ? "Server stopped" : busy ? "AI is working · " + tool : last ?? "Waiting for the AI";
        }

        void Name(ClientKind value)
        {
            kind = value;
            client.text = Connections.Name(value);
            clientIcon.image = McpIcons.Bootstrap(Connections.Icon(value));
        }

        void Receive()
        {
            revision = McpBootstrap.Revision;
            var calls = McpBootstrap.RecentCalls();
            if (calls.Length == 0)
            {
                last = null;
                return;
            }
            var call = calls[calls.Length - 1];
            last = Summary(call);
            Send(!call.Ok);
        }

        void Send(bool failed)
        {
            hide?.Pause();
            packet.RemoveFromClassList("rl-packet--moving");
            packet.style.translate = new Translate(0f, 0f);
            packet.EnableInClassList("rl-packet--failed", failed);
            packet.style.opacity = 1f;
            track.Set(false, true);
            packet.schedule.Execute(() =>
            {
                packet.AddToClassList("rl-packet--moving");
                packet.style.translate = new Translate(Mathf.Max(0f, track.resolvedStyle.width - 10f), 0f);
            }).StartingIn(30);
            hide = packet.schedule.Execute(() =>
            {
                packet.style.opacity = 0f;
                track.Set(!McpServer.Instance.Running, false);
            }).StartingIn(750);
        }
    }

    sealed class ReviewCard : RavenView
    {
        const int Listed = 8;
        readonly VisualElement card;
        readonly RavenSwitch toggle;
        readonly Label hint;
        readonly VisualElement pending;
        readonly Label decision;
        (int Review, int Settings, bool Playing) shown = (-1, -1, false);

        public ReviewCard()
        {
            card = Ui.Box(this, "rl-card");
            toggle = new RavenSwitch(card, "eye", "Review AI changes", null, () => McpSettings.ReviewChanges, value =>
            {
                if (!McpReview.Pending) McpSettings.ReviewChanges = value;
            });
            hint = Ui.Text(card, string.Empty, "rl-sub");
            pending = Ui.Box(card, null);
            decision = Ui.Text(card, string.Empty, "rl-sub rl-top");
        }

        public override void Refresh()
        {
            var next = (McpReview.Revision, McpSettings.Revision, McpReview.Playing);
            if (next == shown) return;
            shown = next;
            var waiting = McpReview.Pending;
            card.EnableInClassList("rl-card--warn", waiting);
            toggle.Sync();
            toggle.SetEnabled(!waiting);
            hint.text = waiting ? "Accept or reject before turning this off." : "Scene changes wait for your Accept or Reject.";
            pending.Clear();
            if (waiting) List();
            var last = waiting ? string.Empty : McpReview.LastDecision;
            decision.text = last.Length > 0 ? "Last review: " + last : string.Empty;
            Ui.Show(decision, last.Length > 0);
        }

        void List()
        {
            Ui.Separator(pending);
            var changes = McpReview.Changes;
            foreach (var change in changes.Take(Listed)) Row(change);
            if (changes.Count > Listed) Ui.Text(pending, "and " + (changes.Count - Listed) + " more", "rl-sub");
            var playing = McpReview.Playing;
            var buttons = Ui.Box(pending, "rl-row rl-top");
            Ui.Button(buttons, "rl-btn rl-btn--danger", "x-circle-fill", "Reject", ReviewDrawer.AskToReject).SetEnabled(!playing);
            var accept = Ui.Button(buttons, "rl-btn rl-btn--primary rl-gap", "check2-circle", "Accept", () => McpReview.Accept());
            accept.SetEnabled(!playing);
            Ui.Text(pending, playing ? "Stop Play Mode to decide." : "The changes are already in the scene, unsaved by the AI. Reject puts the scene back.", "rl-sub rl-top");
        }

        void Row(ReviewChange change)
        {
            var created = change.Kind == ReviewKind.Created;
            var deleted = change.Kind == ReviewKind.Deleted;
            var row = Ui.Box(pending, "rl-row rl-top");
            Ui.Icon(row, created ? "stars" : deleted ? "x-circle-fill" : "crosshair", 13f);
            Ui.Text(row, (created ? "New: " : deleted ? "Deleted: " : "Changed: ") + change.Name, "rl-text rl-gap");
        }
    }

    sealed class SceneCard : RavenView
    {
        readonly RavenSwitch show;
        readonly RavenSwitch cinematic;
        readonly RavenSwitch follow;
        int revision = -1;

        public SceneCard()
        {
            var card = Ui.Card(this, "camera-video-fill", "In the Scene view");
            show = new RavenSwitch(card, "eye-fill", "Show the AI at work", "Highlights what the AI touches.", () => AiActivity.Enabled, value => McpSettings.ShowAiActivity = value);
            cinematic = new RavenSwitch(card, "stars", "Cinematic effects", "Trail, scan and a live HUD.", () => AiActivity.Cinematic, value => McpSettings.CinematicAi = value);
            follow = new RavenSwitch(card, "crosshair", "Follow with the camera", "Frames each object the AI changes.", () => AiActivity.Follow, value => McpSettings.FollowAi = value);
        }

        public override void Refresh()
        {
            if (McpSettings.Revision == revision) return;
            revision = McpSettings.Revision;
            show.Sync();
            cinematic.Sync();
            follow.Sync();
        }
    }

    sealed class AccessCard : RavenView
    {
        readonly VisualElement card;
        readonly Button[] levels = new Button[3];
        readonly Image warning;
        readonly Label description;
        int revision = -1;

        public AccessCard()
        {
            card = Ui.Card(this, "shield-lock-fill", "Access level");
            var row = Ui.Box(card, "rl-wrap rl-top");
            var icons = new[] { "lock-fill", "shield-lock-fill", "unlock-fill" };
            var names = new[] { "Read-only", "Standard", "Full access" };
            for (var i = 0; i < levels.Length; i++)
            {
                var level = (AccessLevel)i;
                levels[i] = Ui.Button(row, "rl-seg", icons[i], names[i], () => Choose(level));
            }
            var line = Ui.Box(card, "rl-row rl-top");
            warning = Ui.Icon(line, "exclamation-triangle-fill", 16f);
            warning.style.marginRight = 8f;
            description = Ui.Text(line, string.Empty, "rl-text rl-grow");
            Ui.Separator(card);
            var audit = Ui.Box(card, "rl-row");
            Ui.Icon(audit, "journal-text", 14f);
            Ui.Text(audit, "Every call is recorded, with its arguments and result.", "rl-sub rl-grow rl-gap");
            Ui.Button(audit, "rl-btn rl-btn--quiet rl-gap", "box-arrow-up-right", "Audit log", RevealAudit);
        }

        static void Choose(AccessLevel value)
        {
            if (value == AccessLevel.Full && McpSettings.Access != AccessLevel.Full &&
                !EditorUtility.DisplayDialog("Full access", "With Full access the AI can run C# code in this Editor, build players, run tests and add or remove packages. Treat it like handing over your keyboard, and make sure the project is committed.\n\nEnable Full access?", "Enable Full access", "Cancel"))
                return;
            McpSettings.Access = value;
        }

        public static void RevealAudit()
        {
            var path = McpAudit.FilePath;
            if (path == null) return;
            EditorUtility.RevealInFinder(System.IO.File.Exists(path) ? path : System.IO.Path.GetDirectoryName(path));
        }

        public static string Describe(AccessLevel level)
        {
            switch (level)
            {
                case AccessLevel.ReadOnly: return "Look, don't touch. The AI can read scenes, assets and the Console, search and take screenshots.";
                case AccessLevel.Standard: return "Edit scenes, objects, components and assets. No code execution, builds, tests or package changes.";
                default: return "Everything. The AI can run C# in the Editor, build players, run tests and add or remove packages. Treat it like handing over your keyboard.";
            }
        }

        public override void Refresh()
        {
            if (McpSettings.Revision == revision) return;
            revision = McpSettings.Revision;
            var current = McpSettings.Access;
            card.EnableInClassList("rl-card--warn", current == AccessLevel.Full);
            for (var i = 0; i < levels.Length; i++) levels[i].EnableInClassList("rl-seg--on", i == (int)current);
            Ui.Show(warning, current == AccessLevel.Full);
            description.text = Describe(current);
        }
    }

    sealed class ServerCard : RavenView
    {
        readonly Connections connections;
        readonly TextField url;
        readonly TextField port;
        readonly Label range;
        readonly Button apply;
        readonly RavenSwitch autoStart;
        (int Settings, int Connections) shown = (-1, -1);

        public ServerCard(Connections connections)
        {
            this.connections = connections;
            var card = Ui.Card(this, "ethernet", "Server");
            var address = Ui.Box(card, "rl-row rl-top");
            url = new TextField { isReadOnly = true };
            url.AddToClassList("rl-field");
            url.AddToClassList("rl-grow");
            address.Add(url);
            Ui.Copy(address, () => connections.Url, "Copy").AddToClassList("rl-gap");
            var row = Ui.Box(card, "rl-row rl-top");
            Ui.Text(row, "Port", "rl-text");
            port = new TextField { maxLength = 5 };
            port.AddToClassList("rl-field");
            port.AddToClassList("rl-gap");
            port.style.width = 72f;
            port.RegisterValueChangedCallback(change => Check(change.newValue));
            row.Add(port);
            apply = Ui.Button(row, "rl-btn rl-btn--quiet rl-gap", "check2", "Apply", Apply);
            range = Ui.Text(row, "1024 to 65535", "rl-sub rl-gap");
            autoStart = new RavenSwitch(card, "rocket-takeoff-fill", "Start with the Editor", "Launch the server whenever this project opens.", () => McpSettings.AutoStart, value => McpSettings.AutoStart = value);
        }

        void Check(string text)
        {
            var valid = int.TryParse(text, out var value) && value >= 1024 && value <= 65535;
            apply.SetEnabled(valid && value != McpSettings.Port);
            range.text = valid ? "1024 to 65535" : "Use a port from 1024 to 65535";
        }

        void Apply()
        {
            if (!int.TryParse(port.value, out var value) || value < 1024 || value > 65535) return;
            McpSettings.Port = value;
            if (McpServer.Instance.Running)
            {
                McpBootstrap.StopServer();
                McpBootstrap.StartServer();
            }
            connections.Invalidate();
        }

        public override void Refresh()
        {
            connections.Poll();
            var next = (McpSettings.Revision, connections.Revision);
            if (next == shown) return;
            shown = next;
            url.SetValueWithoutNotify(connections.Url);
            port.SetValueWithoutNotify(McpSettings.Port.ToString());
            Check(port.value);
            autoStart.Sync();
        }
    }
}
