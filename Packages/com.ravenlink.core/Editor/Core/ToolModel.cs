using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class McpToolAttribute : Attribute
    {
        public string Name { get; }
        public string Description { get; }
        public bool ReadOnly { get; set; }
        public bool Destructive { get; set; }
        public bool Elevated { get; set; }
        public bool Undoable { get; set; }

        public McpToolAttribute(string name, string description)
        {
            Name = name;
            Description = description;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class McpParamAttribute : Attribute
    {
        public string Name { get; }
        public string Type { get; }
        public string Description { get; }
        public bool Required { get; }

        public McpParamAttribute(string name, string type, string description, bool required = false)
        {
            Name = name;
            Type = type;
            Description = description;
            Required = required;
        }
    }

    public sealed class McpToolException : Exception
    {
        public McpToolException(string message) : base(message) { }
    }

    public sealed class ToolResult
    {
        public readonly List<object> Content = new List<object>();
        public string Target;
        public string Unlisted;
        public UnityEngine.Object Subject;

        public static ToolResult Text(string text)
        {
            var r = new ToolResult();
            r.AddText(text);
            return r;
        }

        public static ToolResult Image(byte[] data, string mimeType)
        {
            var r = new ToolResult();
            r.AddImage(data, mimeType);
            return r;
        }

        public ToolResult AddText(string text)
        {
            Content.Add(new Dictionary<string, object> { { "type", "text" }, { "text", text ?? string.Empty } });
            return this;
        }

        public ToolResult AddImage(byte[] data, string mimeType)
        {
            Content.Add(new Dictionary<string, object>
            {
                { "type", "image" },
                { "data", Convert.ToBase64String(data) },
                { "mimeType", mimeType }
            });
            return this;
        }
    }

    public sealed class ToolParam
    {
        public string Name;
        public string Type;
        public string Description;
        public bool Required;
    }

    public sealed class ToolDefinition
    {
        public string Name;
        public string Description;
        public bool ReadOnly;
        public bool Destructive;
        public bool Elevated;
        public bool Undoable;
        public string Group = "Project";
        public readonly List<ToolParam> Params = new List<ToolParam>();
        public Func<ToolArgs, object> Handler;

        public Dictionary<string, object> InputSchema()
        {
            Debug.Assert(Params != null, "a tool has a parameter list");
            Debug.Assert(!string.IsNullOrEmpty(Name), "a tool has a name");
            var props = new Dictionary<string, object>();
            var required = new List<object>();
            foreach (var p in Params)
            {
                var prop = new Dictionary<string, object> { { "type", p.Type }, { "description", p.Description } };
                if (p.Type == "array") prop["items"] = new Dictionary<string, object>();
                props[p.Name] = prop;
                if (p.Required) required.Add(p.Name);
            }
            var schema = new Dictionary<string, object> { { "type", "object" }, { "properties", props } };
            if (required.Count > 0) schema["required"] = required;
            return schema;
        }

        public Dictionary<string, object> Describe()
        {
            Debug.Assert(Params != null, "a tool has a parameter list");
            Debug.Assert(!string.IsNullOrEmpty(Name), "a tool has a name");
            return new Dictionary<string, object>
            {
                { "name", Name },
                { "description", Description },
                { "inputSchema", InputSchema() },
                {
                    "annotations", new Dictionary<string, object>
                    {
                        { "readOnlyHint", ReadOnly },
                        { "destructiveHint", Destructive || Elevated },
                        { "openWorldHint", false }
                    }
                }
            };
        }
    }

    public sealed class ToolArgs
    {
        readonly Dictionary<string, object> map;
        public bool InBatch;
        public Func<List<object>, ToolResult> RunSteps;

        public ToolArgs(Dictionary<string, object> map)
        {
            this.map = map ?? new Dictionary<string, object>();
        }

        public bool Has(string key)
        {
            return map.TryGetValue(key, out var v) && v != null;
        }

        public object Raw(string key)
        {
            map.TryGetValue(key, out var v);
            return v;
        }

        public string Str(string key, string fallback = null)
        {
            if (!map.TryGetValue(key, out var v) || v == null) return fallback;
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            return Json.Serialize(v);
        }

        public string RequireStr(string key)
        {
            var s = Str(key);
            if (string.IsNullOrEmpty(s)) throw new McpToolException("Missing required argument '" + key + "'.");
            return s;
        }

        public double Num(string key, double fallback = 0)
        {
            if (!map.TryGetValue(key, out var v) || v == null) return fallback;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            throw new McpToolException("Argument '" + key + "' must be a number.");
        }

        public int Int(string key, int fallback = 0)
        {
            return (int)Math.Round(Num(key, fallback));
        }

        public float Float(string key, float fallback = 0)
        {
            return (float)Num(key, fallback);
        }

        public bool Bool(string key, bool fallback = false)
        {
            if (!map.TryGetValue(key, out var v) || v == null) return fallback;
            if (v is bool b) return b;
            if (v is double d && (d == 0 || d == 1)) return d == 1;
            if (v is string s && bool.TryParse(s, out var parsed)) return parsed;
            throw new McpToolException("Argument '" + key + "' must be true or false.");
        }

        public List<object> List(string key)
        {
            if (!map.TryGetValue(key, out var v) || v == null) return null;
            if (v is List<object> list) return list;
            throw new McpToolException("Argument '" + key + "' must be an array.");
        }

        public Vector3? Vec3(string key)
        {
            if (!Has(key)) return null;
            return Values.ToVector3(Raw(key), key);
        }

        public Color? ColorValue(string key)
        {
            if (!Has(key)) return null;
            return Values.ToColor(Raw(key), key);
        }
    }

    public static class Values
    {
        public static Vector3 ToVector3(object v, string name)
        {
            if (v is List<object> l && l.Count == 3) return new Vector3(F(l[0], name), F(l[1], name), F(l[2], name));
            if (v is Dictionary<string, object> d && d.ContainsKey("x"))
            {
                RequireKeys(d, new[] { "x", "y", "z" }, name);
                return new Vector3(F(d["x"], name), d.ContainsKey("y") ? F(d["y"], name) : 0f, d.ContainsKey("z") ? F(d["z"], name) : 0f);
            }
            throw new McpToolException("Argument '" + name + "' must be [x, y, z] or {x, y, z}.");
        }

        public static void RequireKeys(Dictionary<string, object> map, IEnumerable<string> allowed, string name)
        {
            var known = new HashSet<string>(allowed);
            foreach (var key in map.Keys)
                if (!known.Contains(key)) throw new McpToolException("'" + name + "' has no field called '" + key + "'. Use " + string.Join(", ", known) + ".");
        }

        public static Color ToColor(object v, string name)
        {
            if (v is string s)
            {
                if (ColorUtility.TryParseHtmlString(s, out var c)) return c;
                throw new McpToolException("Argument '" + name + "' is not a color: " + s);
            }
            if (v is List<object> l && (l.Count == 3 || l.Count == 4))
                return new Color(F(l[0], name), F(l[1], name), F(l[2], name), l.Count == 4 ? F(l[3], name) : 1f);
            throw new McpToolException("Argument '" + name + "' must be [r, g, b, a] (0 to 1) or a '#RRGGBB' string.");
        }

        public static float F(object v, string name)
        {
            if (v is double d) return (float)d;
            if (v is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return f;
            throw new McpToolException("Argument '" + name + "' contains a value that is not a number.");
        }

        public static float[] Arr(Vector2 v) { return new[] { v.x, v.y }; }
        public static float[] Arr(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        public static float[] Arr(Vector4 v) { return new[] { v.x, v.y, v.z, v.w }; }
        public static float[] Arr(Quaternion q) { return new[] { q.x, q.y, q.z, q.w }; }
        public static float[] Arr(Color c) { return new[] { c.r, c.g, c.b, c.a }; }
    }
}
