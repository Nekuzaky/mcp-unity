# Security Policy

MCP Unity gives an AI client control of a Unity Editor, so its security model matters. It listens on the loopback interface only, refuses requests from web pages, asks for a token on any request that does not come from your machine, and has a read-only mode. The full model is in [docs/wiki/Security.md](docs/wiki/Security.md).

If you find a way around it, please do not open a public issue. Report it privately through GitHub's **Security → Report a vulnerability** tab on this repository. You will get an acknowledgement within a few days.

Only the latest minor release receives fixes.
