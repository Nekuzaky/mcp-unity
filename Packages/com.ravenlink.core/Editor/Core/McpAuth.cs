using System;
using System.Collections.Generic;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public static class McpAuth
    {
        public struct Verdict
        {
            public bool Allowed;
            public int Status;
            public string Message;
        }

        public static Verdict Check(IDictionary<string, string> headers, string query, string token)
        {
            headers.TryGetValue("origin", out var origin);
            if (!string.IsNullOrEmpty(origin) && !IsLoopbackOrigin(origin))
                return Deny(403, "Cross-origin requests are not allowed.");

            if (IsLocal(headers)) return Allow();

            if (string.IsNullOrEmpty(token)) return Deny(401, "Remote access needs a token.");
            if (ConstantTimeEquals(BearerToken(headers), token) || ConstantTimeEquals(QueryValue(query, "token"), token)) return Allow();
            return Deny(401, "Missing or invalid token.");
        }

        public static bool IsJsonRequest(IDictionary<string, string> headers)
        {
            Debug.Assert(headers != null, "a request has headers");
            if (!headers.TryGetValue("content-type", out var value) || value == null) return false;
            var end = value.IndexOf(';');
            var media = end >= 0 ? value.Substring(0, end) : value;
            return media.Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsLocal(IDictionary<string, string> headers)
        {
            if (headers.ContainsKey("x-forwarded-for") || headers.ContainsKey("x-forwarded-host") || headers.ContainsKey("forwarded"))
                return false;
            headers.TryGetValue("host", out var host);
            return IsLoopbackHost(host);
        }

        public static bool IsLoopbackHost(string hostHeader)
        {
            Debug.Assert(hostHeader == null || hostHeader.Length < 4096, "host headers are small");
            Debug.Assert(hostHeader == null || hostHeader.IndexOf('\r') < 0, "header values carry no line breaks");
            if (string.IsNullOrEmpty(hostHeader)) return false;
            var host = hostHeader.Trim().ToLowerInvariant();
            if (host.StartsWith("["))
            {
                var end = host.IndexOf(']');
                host = end > 0 ? host.Substring(0, end + 1) : host;
            }
            else
            {
                var colon = host.LastIndexOf(':');
                if (colon >= 0) host = host.Substring(0, colon);
            }
            return host == "localhost" || host == "127.0.0.1" || host == "[::1]";
        }

        static bool IsLoopbackOrigin(string origin)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
            return IsLoopbackHost(uri.Host == "::1" ? "[::1]" : uri.Host);
        }

        static string BearerToken(IDictionary<string, string> headers)
        {
            if (!headers.TryGetValue("authorization", out var value) || value == null) return null;
            const string prefix = "Bearer ";
            return value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? value.Substring(prefix.Length).Trim() : null;
        }

        public static string QueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return null;
            foreach (var pair in query.TrimStart('?').Split('&'))
            {
                var eq = pair.IndexOf('=');
                if (eq > 0 && pair.Substring(0, eq) == key) return Uri.UnescapeDataString(pair.Substring(eq + 1));
            }
            return null;
        }

        static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            var diff = 0;
            for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static Verdict Allow()
        {
            return new Verdict { Allowed = true, Status = 200 };
        }

        static Verdict Deny(int status, string message)
        {
            return new Verdict { Allowed = false, Status = status, Message = message };
        }
    }
}
