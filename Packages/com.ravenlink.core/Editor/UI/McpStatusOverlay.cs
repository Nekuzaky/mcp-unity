using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    [Overlay(typeof(SceneView), "ravenlink-status", "RavenLink", true)]
    public sealed class McpStatusOverlay : Overlay
    {
        public override VisualElement CreatePanelContent()
        {
            return new OverlayPanel();
        }
    }

    sealed class OverlayPanel : RavenView
    {
        const long RefreshMilliseconds = 250;
        readonly VisualElement dot;
        readonly Label port;
        readonly Image accessIcon;
        readonly Label access;
        readonly Image activityIcon;
        readonly Label activity;
        readonly Label pending;
        readonly RavenSwitch review;
        readonly RavenSwitch show;
        readonly RavenSwitch cinematic;
        readonly RavenSwitch follow;
        (int Port, bool Running) server = (-1, false);
        (int Settings, int Review) shown = (-1, -1);
        (bool Working, string Tool, int Minutes) seen = (false, null, -2);

        public OverlayPanel()
        {
            Ui.Theme(this);
            AddToClassList("rl-overlay");
            var title = Ui.Box(this, "rl-row");
            Ui.Icon(title, null, Color.white, 18f);
            Ui.Text(title, "RavenLink", "rl-text rl-strong rl-grow rl-gap");
            dot = Ui.Box(title, "rl-dot");
            port = Ui.Text(title, string.Empty, "rl-sub");
            access = Line(out accessIcon);
            activity = Line(out activityIcon);
            pending = Ui.Text(this, string.Empty, "rl-text rl-strong rl-warn rl-top");
            Ui.Separator(this);
            review = new RavenSwitch(this, "eye", "Review AI changes", null, () => McpSettings.ReviewChanges, value =>
            {
                if (!McpReview.Pending) McpSettings.ReviewChanges = value;
            });
            show = new RavenSwitch(this, "eye-fill", "Show the AI at work", null, () => AiActivity.Enabled, value => McpSettings.ShowAiActivity = value);
            cinematic = new RavenSwitch(this, "stars", "Cinematic effects", null, () => AiActivity.Cinematic, value => McpSettings.CinematicAi = value);
            follow = new RavenSwitch(this, "crosshair", "Follow with the camera", null, () => AiActivity.Follow, value => McpSettings.FollowAi = value);
            Refresh();
            schedule.Execute(Refresh).Every(RefreshMilliseconds);
        }

        Label Line(out Image icon)
        {
            var row = Ui.Box(this, "rl-row rl-top");
            icon = Ui.Icon(row, "shield-lock-fill", Ui.Good, 13f);
            return Ui.Text(row, string.Empty, "rl-sub rl-grow rl-gap");
        }

        public override void Refresh()
        {
            RefreshServer();
            RefreshSettings();
            RefreshActivity();
        }

        void RefreshServer()
        {
            var instance = McpServer.Instance;
            var next = (instance.Port, instance.Running);
            if (next == server) return;
            server = next;
            dot.style.backgroundColor = instance.Running ? Ui.Good : Ui.Bad;
            port.text = instance.Running ? ":" + instance.Port : "stopped";
        }

        void RefreshSettings()
        {
            var next = (McpSettings.Revision, McpReview.Revision);
            if (next == shown) return;
            shown = next;
            var level = McpSettings.Access;
            var full = level == AccessLevel.Full;
            var only = level == AccessLevel.ReadOnly;
            access.text = full ? "Full access" : only ? "Read-only" : "Standard";
            accessIcon.image = McpIcons.Bootstrap(full ? "unlock-fill" : only ? "lock-fill" : "shield-lock-fill");
            accessIcon.tintColor = full ? Ui.Warn : only ? Ui.AccentLight : Ui.Good;
            Ui.Show(pending, McpReview.Pending);
            if (McpReview.Pending) pending.text = McpReview.PendingCount + " to review at the bottom of the view";
            review.SetEnabled(!McpReview.Pending);
            review.Sync();
            show.Sync();
            cinematic.Sync();
            follow.Sync();
        }

        void RefreshActivity()
        {
            var working = AiActivity.Working;
            var tool = AiActivity.Tool;
            var minutes = working || !AiActivity.HasHistory ? -1 : (int)(AiActivity.SecondsSinceLast / 60.0);
            var next = (working, tool, minutes);
            if (next == seen) return;
            seen = next;
            activityIcon.image = McpIcons.Bootstrap(working ? "lightning-charge-fill" : "crosshair");
            activityIcon.tintColor = working ? Ui.Accent : Ui.Dim;
            if (working) activity.text = "AI working: " + tool;
            else if (AiActivity.HasHistory) activity.text = "Idle, last: " + tool + " " + Ui.Ago(minutes * 60);
            else activity.text = "Waiting for the AI";
        }
    }
}
