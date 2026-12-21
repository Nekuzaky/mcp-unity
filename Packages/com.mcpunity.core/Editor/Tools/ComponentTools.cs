using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace McpUnity
{
    static class ComponentTools
    {
        [McpTool("add_component", "Add a component to a GameObject.")]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("type", "string", "Component class name (Rigidbody) or full name (UnityEngine.Rigidbody).", true)]
        static object AddComponent(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var type = Targets.ComponentType(a.RequireStr("type"));
            if (type.IsAbstract) throw new McpToolException(type.Name + " is abstract and cannot be added.");
            var added = Undo.AddComponent(go, type);
            if (added == null) throw new McpToolException("Unity refused to add " + type.Name + " to " + go.name + " (missing dependency or duplicate of a unique component).");
            Targets.MarkDirty(go);
            return Targets.Describe(go, true);
        }

        [McpTool("remove_component", "Remove a component from a GameObject.", Destructive = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        [McpParam("type", "string", "Component type name.", true)]
        [McpParam("index", "integer", "Which one when there are several of the same type (default 0).")]
        static object RemoveComponent(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var component = Targets.FindComponent(go, a.RequireStr("type"), a.Int("index"));
            if (component is Transform) throw new McpToolException("The Transform cannot be removed.");
            Undo.DestroyObjectImmediate(component);
            Targets.MarkDirty(go);
            return Targets.Describe(go, true);
        }

        [McpTool("get_properties", "Read the serialized properties of a component, a GameObject or an asset, with the property paths to use in set_properties.", ReadOnly = true)]
        [McpParam("target", "string", "Path or id of a GameObject, or an asset path.", true)]
        [McpParam("component", "string", "Component type name. Omit to read the GameObject or asset itself.")]
        [McpParam("index", "integer", "Which one when there are several of the same type (default 0).")]
        [McpParam("prefix", "string", "Only properties whose path starts with this, e.g. m_LocalPosition.")]
        [McpParam("limit", "integer", "Maximum properties (default 200).")]
        static object GetProperties(ToolArgs a)
        {
            var obj = Subject(a);
            var so = new SerializedObject(obj);
            var rows = PropertyIO.Dump(so, a.Str("prefix"), Mathf.Clamp(a.Int("limit", 200), 1, 2000));
            return new Dictionary<string, object> { { "object", obj.name }, { "type", obj.GetType().Name }, { "properties", rows } };
        }

        [McpTool("set_properties", "Set serialized properties on a component, a GameObject or an asset. Values: numbers, booleans, strings, [x,y,z] vectors, [r,g,b,a] or '#RRGGBB' colors, enum names, asset paths or object paths for references, null to clear.")]
        [McpParam("target", "string", "Path or id of a GameObject, or an asset path.", true)]
        [McpParam("properties", "object", "Map of property path to value, e.g. {\"m_Mass\": 2, \"m_UseGravity\": false}.", true)]
        [McpParam("component", "string", "Component type name. Omit to edit the GameObject or asset itself.")]
        [McpParam("index", "integer", "Which one when there are several of the same type (default 0).")]
        static object SetProperties(ToolArgs a)
        {
            if (!(a.Raw("properties") is Dictionary<string, object> map) || map.Count == 0)
                throw new McpToolException("'properties' must be an object such as {\"m_Mass\": 2}.");

            var obj = Subject(a);
            var so = new SerializedObject(obj);
            var changed = new List<object>();
            foreach (var pair in map)
            {
                var p = so.FindProperty(pair.Key);
                if (p == null) throw new McpToolException("Property '" + pair.Key + "' does not exist on " + obj.GetType().Name + ". Call get_properties to list valid paths.");
                PropertyIO.Write(p, pair.Value);
                changed.Add(pair.Key);
            }
            so.ApplyModifiedProperties();
            Targets.MarkDirty(obj);
            if (!(obj is GameObject) && !(obj is Component)) AssetDatabase.SaveAssetIfDirty(obj);
            return new Dictionary<string, object> { { "object", obj.name }, { "changed", changed } };
        }

        static UnityEngine.Object Subject(ToolArgs a)
        {
            var target = Targets.ResolveObject(a.RequireStr("target"));
            if (!a.Has("component")) return target;
            if (target is GameObject go) return Targets.FindComponent(go, a.Str("component"), a.Int("index"));
            throw new McpToolException("'component' only applies to GameObjects.");
        }

        [McpTool("list_components", "List the components on a GameObject, in order.", ReadOnly = true)]
        [McpParam("target", "string", "Path or id of the GameObject.", true)]
        static object ListComponents(ToolArgs a)
        {
            var go = Targets.Require(a.RequireStr("target"));
            var rows = go.GetComponents<Component>().Where(c => c != null).Select((c, i) => (object)new Dictionary<string, object>
            {
                { "order", i }, { "type", c.GetType().Name }, { "full_name", c.GetType().FullName }
            }).ToList();
            return new Dictionary<string, object> { { "path", Targets.PathOf(go) }, { "components", rows } };
        }
    }
}
