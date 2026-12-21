using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace McpUnity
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
            foreach (var method in TypeCache.GetMethodsWithAttribute<McpToolAttribute>())
            {
                try
                {
                    var tool = FromMethod(method);
                    if (registry.TryGet(tool.Name, out _))
                    {
                        Debug.LogError("[MCP Unity] Duplicate tool name '" + tool.Name + "' on " + method.DeclaringType?.Name + "." + method.Name + " ignored.");
                        continue;
                    }
                    registry.Add(tool);
                }
                catch (Exception e)
                {
                    Debug.LogError("[MCP Unity] Cannot register " + method.DeclaringType?.Name + "." + method.Name + ": " + e.Message);
                }
            }
            return registry;
        }

        static string GroupOf(Type type)
        {
            if (type == null || !type.Assembly.GetName().Name.StartsWith("McpUnity.Editor", StringComparison.Ordinal)) return "Project";
            switch (type.Name)
            {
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
            var attr = method.GetCustomAttribute<McpToolAttribute>();
            var handler = (Func<ToolArgs, object>)Delegate.CreateDelegate(typeof(Func<ToolArgs, object>), method);
            var tool = new ToolDefinition
            {
                Name = attr.Name,
                Description = attr.Description,
                ReadOnly = attr.ReadOnly,
                Destructive = attr.Destructive,
                Elevated = attr.Elevated,
                Group = GroupOf(method.DeclaringType),
                Handler = handler
            };
            foreach (var p in method.GetCustomAttributes<McpParamAttribute>())
                tool.Params.Add(new ToolParam { Name = p.Name, Type = p.Type, Description = p.Description, Required = p.Required });
            return tool;
        }
    }
}
