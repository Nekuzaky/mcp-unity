using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public sealed class ToolRegistry
    {
        readonly Dictionary<string, ToolDefinition> tools = new Dictionary<string, ToolDefinition>();

        public IEnumerable<ToolDefinition> All => tools.Values.OrderBy(t => t.Name, StringComparer.Ordinal);
        public int Count => tools.Count;

        public void Add(ToolDefinition tool)
        {
            if (tool == null || string.IsNullOrEmpty(tool.Name) || tool.Handler == null)
                throw new ArgumentException("A tool needs a name and a handler.");
            tools[tool.Name] = tool;
        }

        public bool TryGet(string name, out ToolDefinition tool)
        {
            return tools.TryGetValue(name ?? string.Empty, out tool);
        }

        public static ToolRegistry Discover()
        {
            var registry = new ToolRegistry();
            Debug.Assert(TypeCache.GetMethodsWithAttribute<McpToolAttribute>().Count >= 0, "TypeCache is available");
            foreach (var method in TypeCache.GetMethodsWithAttribute<McpToolAttribute>())
            {
                try
                {
                    var tool = FromMethod(method);
                    if (registry.TryGet(tool.Name, out _))
                    {
                        Debug.LogError("[RavenLink] Duplicate tool name '" + tool.Name + "' on " + method.DeclaringType?.Name + "." + method.Name + " ignored.");
                        continue;
                    }
                    registry.Add(tool);
                }
                catch (Exception e)
                {
                    Debug.LogError("[RavenLink] Cannot register " + method.DeclaringType?.Name + "." + method.Name + ": " + e.Message);
                }
            }
            Debug.Assert(registry.Count > 0, "the package ships tools");
            return registry;
        }

        static string GroupOf(Type type)
        {
            Debug.Assert(type == null || type.Name != null, "a type has a name");
            Debug.Assert(typeof(ToolRegistry).Assembly.GetName().Name.StartsWith("RavenLink.Editor"), "the registry lives in the package assembly");
            if (type == null || !type.Assembly.GetName().Name.StartsWith("RavenLink.Editor", StringComparison.Ordinal)) return "Project";
            switch (type.Name)
            {
                case "StatsTools": return "Performance";
                case "ExecutionTools": return "Execution";
                case "BuildTools": return "Build";
                case "TestTools": return "Tests";
                case "PackageTools": return "Packages";
                case "SceneTools": return "Scene";
                case "ComponentTools": return "Components";
                case "AssetTools": return "Assets";
                case "EditorTools": return "Editor";
                default: return "Project";
            }
        }

        static ToolDefinition FromMethod(MethodInfo method)
        {
            Debug.Assert(method != null, "a tool method is required");
            Debug.Assert(method.IsStatic, "tool methods are static");
            var attr = method.GetCustomAttribute<McpToolAttribute>();
            var handler = (Func<ToolArgs, object>)Delegate.CreateDelegate(typeof(Func<ToolArgs, object>), method);
            var tool = new ToolDefinition
            {
                Name = attr.Name,
                Description = attr.Description,
                ReadOnly = attr.ReadOnly,
                Destructive = attr.Destructive,
                Elevated = attr.Elevated,
                Undoable = attr.Undoable,
                Group = GroupOf(method.DeclaringType),
                Handler = handler
            };
            foreach (var p in method.GetCustomAttributes<McpParamAttribute>())
                tool.Params.Add(new ToolParam { Name = p.Name, Type = p.Type, Description = p.Description, Required = p.Required });
            return tool;
        }
    }
}
