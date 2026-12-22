using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace RavenLink
{
    public static class PropertyIO
    {
        const int ArrayPreview = 16;

        public static List<object> Dump(SerializedObject so, string prefix, int limit)
        {
            Debug.Assert(so != null, "a serialized object is required");
            Debug.Assert(limit > 0, "the row limit is positive");
            var rows = new List<object>();
            var p = so.GetIterator();
            var enter = true;
            while (p.NextVisible(enter) && rows.Count < limit)
            {
                enter = true;
                if (p.propertyPath == "m_Script") continue;
                if (prefix != null && !p.propertyPath.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var type = p.propertyType;
                if (type == SerializedPropertyType.Generic && !p.isArray) continue;
                if (type == SerializedPropertyType.Generic && p.isArray)
                {
                    rows.Add(Row(p, "array", p.arraySize));
                    if (p.arraySize > ArrayPreview) enter = false;
                    continue;
                }
                rows.Add(Row(p, TypeName(p), Read(p)));
            }
            return rows;
        }

        static Dictionary<string, object> Row(SerializedProperty p, string type, object value)
        {
            return new Dictionary<string, object> { { "path", p.propertyPath }, { "type", type }, { "value", value } };
        }

        static string TypeName(SerializedProperty p)
        {
            return p.propertyType.ToString().ToLowerInvariant();
        }

        public static object Read(SerializedProperty p)
        {
            Debug.Assert(p != null, "a property is required");
            Debug.Assert(p.serializedObject != null, "the property belongs to a serialized object");
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue;
                case SerializedPropertyType.Boolean: return p.boolValue;
                case SerializedPropertyType.Float: return p.floatValue;
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Color: return Values.Arr(p.colorValue);
                case SerializedPropertyType.ObjectReference: return Reference(p.objectReferenceValue);
                case SerializedPropertyType.LayerMask: return p.intValue;
                case SerializedPropertyType.Enum: return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : p.enumValueIndex.ToString();
                case SerializedPropertyType.Vector2: return Values.Arr(p.vector2Value);
                case SerializedPropertyType.Vector3: return Values.Arr(p.vector3Value);
                case SerializedPropertyType.Vector4: return Values.Arr(p.vector4Value);
                case SerializedPropertyType.Quaternion: return Values.Arr(p.quaternionValue);
                case SerializedPropertyType.Rect: { var r = p.rectValue; return new[] { r.x, r.y, r.width, r.height }; }
                case SerializedPropertyType.Vector2Int: { var v = p.vector2IntValue; return new[] { v.x, v.y }; }
                case SerializedPropertyType.Vector3Int: { var v = p.vector3IntValue; return new[] { v.x, v.y, v.z }; }
                case SerializedPropertyType.ArraySize: return p.intValue;
                case SerializedPropertyType.Character: return ((char)p.intValue).ToString();
                case SerializedPropertyType.AnimationCurve: return "<AnimationCurve>";
                case SerializedPropertyType.Gradient: return "<Gradient>";
                default: return "<" + p.propertyType + ">";
            }
        }

        static object Reference(Object obj)
        {
            if (obj == null) return null;
            var path = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(path)) return path;
            if (obj is GameObject go) return Targets.PathOf(go);
            if (obj is Component c) return Targets.PathOf(c.gameObject) + " (" + c.GetType().Name + ")";
            return obj.name;
        }

        public static void Write(SerializedProperty p, object value)
        {
            Debug.Assert(p != null, "a property is required");
            if (p.isArray && p.propertyType == SerializedPropertyType.Generic) WriteArray(p, value);
            else WriteSingle(p, value);
        }

        static void WriteArray(SerializedProperty p, object value)
        {
            Debug.Assert(p.isArray, "WriteArray expects an array property");
            if (!(value is List<object> list)) throw new McpToolException("'" + p.propertyPath + "' is an array: pass a JSON array.");
            p.arraySize = list.Count;
            for (var i = 0; i < list.Count; i++) WriteSingle(p.GetArrayElementAtIndex(i), list[i]);
            Debug.Assert(p.arraySize == list.Count, "the array has the requested size");
        }

        static void WriteSingle(SerializedProperty p, object value)
        {
            Debug.Assert(p != null, "a property is required");
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: p.longValue = (long)Math.Round(Number(value, p)); break;
                case SerializedPropertyType.ArraySize: p.intValue = (int)Math.Round(Number(value, p)); break;
                case SerializedPropertyType.Boolean: p.boolValue = Bool(value, p); break;
                case SerializedPropertyType.Float: p.floatValue = (float)Number(value, p); break;
                case SerializedPropertyType.String: p.stringValue = value == null ? string.Empty : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture); break;
                case SerializedPropertyType.Color: p.colorValue = Values.ToColor(value, p.propertyPath); break;
                case SerializedPropertyType.Enum: p.enumValueIndex = EnumIndex(p, value); break;
                case SerializedPropertyType.LayerMask: p.intValue = Mask(value, p); break;
                case SerializedPropertyType.Vector2: { var l = Floats(value, 2, p); p.vector2Value = new Vector2(l[0], l[1]); break; }
                case SerializedPropertyType.Vector3: { var l = Floats(value, 3, p); p.vector3Value = new Vector3(l[0], l[1], l[2]); break; }
                case SerializedPropertyType.Vector4: { var l = Floats(value, 4, p); p.vector4Value = new Vector4(l[0], l[1], l[2], l[3]); break; }
                case SerializedPropertyType.Vector2Int: { var l = Floats(value, 2, p); p.vector2IntValue = new Vector2Int((int)l[0], (int)l[1]); break; }
                case SerializedPropertyType.Vector3Int: { var l = Floats(value, 3, p); p.vector3IntValue = new Vector3Int((int)l[0], (int)l[1], (int)l[2]); break; }
                case SerializedPropertyType.Rect: { var l = Floats(value, 4, p); p.rectValue = new Rect(l[0], l[1], l[2], l[3]); break; }
                case SerializedPropertyType.Quaternion: p.quaternionValue = ToQuaternion(value, p); break;
                case SerializedPropertyType.ObjectReference: p.objectReferenceValue = ResolveReference(p, value); break;
                default: throw new McpToolException("Properties of type " + p.propertyType + " cannot be set through MCP: " + p.propertyPath);
            }
        }

        static double Number(object v, SerializedProperty p)
        {
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)) return parsed;
            throw new McpToolException("'" + p.propertyPath + "' expects a number.");
        }

        static bool Bool(object v, SerializedProperty p)
        {
            if (v is bool b) return b;
            if (v is double d) return d != 0;
            if (v is string s && bool.TryParse(s, out var parsed)) return parsed;
            throw new McpToolException("'" + p.propertyPath + "' expects true or false.");
        }

        static float[] Floats(object v, int count, SerializedProperty p)
        {
            if (v is List<object> list && list.Count == count) return list.Select(x => Values.F(x, p.propertyPath)).ToArray();
            if (v is Dictionary<string, object> d)
            {
                var keys = new[] { "x", "y", "z", "w" };
                if (count == 4 && d.ContainsKey("width")) keys = new[] { "x", "y", "width", "height" };
                Values.RequireKeys(d, keys.Take(count), p.propertyPath);
                return keys.Take(count).Select(k => d.TryGetValue(k, out var x) ? Values.F(x, p.propertyPath) : 0f).ToArray();
            }
            throw new McpToolException("'" + p.propertyPath + "' expects an array of " + count + " numbers.");
        }

        static Quaternion ToQuaternion(object v, SerializedProperty p)
        {
            if (v is List<object> list && list.Count == 3) return Quaternion.Euler(Values.F(list[0], p.propertyPath), Values.F(list[1], p.propertyPath), Values.F(list[2], p.propertyPath));
            var l = Floats(v, 4, p);
            return new Quaternion(l[0], l[1], l[2], l[3]);
        }

        static int EnumIndex(SerializedProperty p, object v)
        {
            var names = p.enumNames;
            if (v is double d && d >= 0 && d < names.Length) return (int)d;
            var name = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            for (var i = 0; i < names.Length; i++)
                if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            var display = p.enumDisplayNames;
            for (var i = 0; i < display.Length; i++)
                if (string.Equals(display[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            throw new McpToolException("'" + name + "' is not a value of " + p.propertyPath + ". Valid: " + string.Join(", ", names));
        }

        static int Mask(object v, SerializedProperty p)
        {
            Debug.Assert(p != null, "a property is required");
            if (v is double d) return (int)d;
            IEnumerable<string> names = v is List<object> list ? list.Select(x => Convert.ToString(x)) : new[] { Convert.ToString(v) };
            var mask = 0;
            foreach (var n in names)
            {
                var layer = LayerMask.NameToLayer(n);
                if (layer < 0) throw new McpToolException("Unknown layer '" + n + "' for " + p.propertyPath);
                mask |= 1 << layer;
            }
            return mask;
        }

        static Object ResolveReference(SerializedProperty p, object value)
        {
            if (value == null) return null;
            var reference = Convert.ToString(value);
            if (string.IsNullOrEmpty(reference)) return null;

            var assetPath = AssetPaths.LooksLikeAssetPath(reference) ? AssetPaths.Normalize(reference) : null;
            var found = assetPath != null ? AssetDatabase.LoadMainAssetAtPath(assetPath) : Targets.Require(reference);
            if (found == null) throw new McpToolException("Asset not found: " + reference);

            var expected = ExpectedTypeName(p);
            Debug.Assert(found != null, "a resolved reference exists");
            if (expected == null || Fits(found, expected)) return found;
            var part = assetPath != null ? AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath).FirstOrDefault(o => o != null && Fits(o, expected)) : null;
            if (part != null) return part;
            if (found is GameObject go && IsComponentName(expected)) return ComponentOn(go, expected, p);
            if (!TypeCache.GetTypesDerivedFrom<Object>().Any(t => t.Name == expected)) return found;
            throw new McpToolException("'" + reference + "' is a " + found.GetType().Name + ", but " + p.propertyPath + " expects a " + expected + ".");
        }

        static bool Fits(Object obj, string typeName)
        {
            for (var type = obj.GetType(); type != null; type = type.BaseType)
                if (type.Name == typeName) return true;
            return false;
        }

        static bool IsComponentName(string typeName)
        {
            return typeName == "Component" || TypeCache.GetTypesDerivedFrom<Component>().Any(t => t.Name == typeName);
        }

        static Object ComponentOn(GameObject go, string typeName, SerializedProperty p)
        {
            var type = typeName == "Component" ? typeof(Transform) : Targets.ComponentType(typeName);
            var component = go.GetComponent(type);
            if (component == null) throw new McpToolException(go.name + " has no " + typeName + " for " + p.propertyPath);
            return component;
        }

        static string ExpectedTypeName(SerializedProperty p)
        {
            var t = p.type;
            if (t == null || !t.StartsWith("PPtr<", StringComparison.Ordinal) || !t.EndsWith(">", StringComparison.Ordinal)) return null;
            return t.Substring(5, t.Length - 6).TrimStart('$');
        }
    }
}
