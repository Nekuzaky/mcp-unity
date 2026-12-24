using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RavenLink
{
    sealed class ConnectPage : RavenPage
    {
        public ConnectPage(Connections connections, WindowState state)
        {
            Ui.Text(this, "Connect writes the client's config for this project. Each card also shows what to paste.", "rl-sub rl-caption");
            foreach (var kind in Connections.Kinds) Part(new ClientCard(kind, connections, true));
            Part(new TunnelCard(connections, state));
        }
    }

    sealed class TunnelCard : RavenView
    {
        readonly Connections connections;
        readonly WindowState state;
        readonly TextField command;
        readonly TextField token;
        readonly TextField address;
        readonly Button copy;
        readonly VisualElement full;
        (int Settings, int Connections) shown = (-1, -1);

        public TunnelCard(Connections connections, WindowState state)
        {
            this.connections = connections;
            this.state = state;
            var card = Ui.Card(this, "chat-dots-fill", "ChatGPT in the browser");
            Ui.Text(card, "ChatGPT on the web runs in the cloud, so it needs a public HTTPS address that forwards to this Editor. Requests that come through a tunnel are only answered with the token.", "rl-sub rl-top");
            Ui.Text(card, "1.  Open a tunnel", "rl-text rl-top");
            command = Code(card);
            Ui.Copy(command.parent, () => Command(), "Copy").AddToClassList("rl-gap");
            Ui.Text(card, "2.  Paste the address it prints", "rl-text rl-top");
            Tunnel(card);
            Ui.Text(card, "3.  Token", "rl-text rl-top");
            token = Code(card);
            Ui.Button(token.parent, "rl-btn rl-btn--quiet rl-gap", "eye-fill", null, Reveal);
            Ui.Copy(token.parent, () => McpSettings.Token, null).AddToClassList("rl-gap");
            Ui.Button(token.parent, "rl-btn rl-btn--quiet rl-gap", "arrow-repeat", null, Regenerate);
            Ui.Text(card, "4.  Add this URL as a custom MCP connector in ChatGPT, with no other authentication", "rl-text rl-top");
            address = Code(card);
            copy = Ui.Copy(address.parent, () => Address(McpSettings.Token), "Copy URL");
            copy.AddToClassList("rl-gap");
            full = Ui.Box(card, "rl-card rl-card--bad rl-top");
            Ui.Text(full, "Full access is on: whoever has this URL can run code in your Editor. Switch to Standard or Read-only on the Dashboard before opening a tunnel.", "rl-text rl-strong");
            Ui.Text(card, "The token is part of the URL, so treat the URL like a password. Use read-only access if the AI only needs to look, make a new token afterwards and close the tunnel.", "rl-sub rl-top");
        }

        static TextField Code(VisualElement card)
        {
            var row = Ui.Box(card, "rl-row");
            var field = new TextField { isReadOnly = true };
            field.AddToClassList("rl-code");
            field.AddToClassList("rl-grow");
            row.Add(field);
            return field;
        }

        void Tunnel(VisualElement card)
        {
            var field = new TextField { value = state.TunnelUrl };
            field.AddToClassList("rl-field");
            field.RegisterValueChangedCallback(change =>
            {
                state.TunnelUrl = change.newValue;
                shown = (-1, -1);
                Refresh();
            });
            card.Add(field);
        }

        static string Command()
        {
            return "cloudflared tunnel --url http://127.0.0.1:" + McpSettings.Port;
        }

        string Address(string secret)
        {
            var host = string.IsNullOrWhiteSpace(state.TunnelUrl) ? "https://YOUR-TUNNEL" : state.TunnelUrl.Trim().TrimEnd('/');
            if (host.EndsWith("/mcp", StringComparison.OrdinalIgnoreCase)) host = host.Substring(0, host.Length - 4);
            return host + "/mcp?token=" + secret;
        }

        void Reveal()
        {
            state.ShowToken = !state.ShowToken;
            shown = (-1, -1);
            Refresh();
        }

        static void Regenerate()
        {
            if (EditorUtility.DisplayDialog("RavenLink", "Create a new token? Connectors using the old one stop working.", "New token", "Cancel"))
                McpSettings.RegenerateToken();
        }

        public override void Refresh()
        {
            var next = (McpSettings.Revision, connections.Revision);
            if (next == shown) return;
            shown = next;
            var secret = state.ShowToken ? McpSettings.Token : new string('•', 24);
            command.SetValueWithoutNotify(Command());
            token.SetValueWithoutNotify(secret);
            address.SetValueWithoutNotify(Address(state.ShowToken ? McpSettings.Token : "••••••••"));
            copy.SetEnabled(!string.IsNullOrWhiteSpace(state.TunnelUrl));
            Ui.Show(full, McpSettings.Access == AccessLevel.Full);
        }
    }
}
