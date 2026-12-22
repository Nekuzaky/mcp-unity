using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    static class Describer
    {
        const int MaxDepth = 4;
        const int MaxItems = 100;
        const int MaxSteps = 100000;

        sealed class Slot
        {
            public object Value;
            public int Depth;
            public List<object> List;
            public int Index;
            public Dictionary<string, object> Map;
            public string Key;

            public void Set(object result)
            {
                if (List != null) List[Index] = result;
                else Map[Key] = result;
            }
        }

        public static object Describe(object value)
        {
            var holder = new List<object> { null };
            var pending = new Stack<Slot>();
            pending.Push(new Slot { Value = value, Depth = 0, List = holder, Index = 0 });
            Debug.Assert(MaxDepth > 0, "the depth cap is positive");
            for (var steps = 0; pending.Count > 0 && steps < MaxSteps; steps++)
            {
                var slot = pending.Pop();
                slot.Set(Convert(slot, pending));
            }
            Debug.Assert(holder.Count == 1, "the holder keeps exactly one result");
            return holder[0];
        }

        static object Convert(Slot slot, Stack<Slot> pending)
        {
            Debug.Assert(slot != null, "a slot is required");
            Debug.Assert(pending != null, "the work stack is required");
            if (TryScalar(slot.Value, out var scalar)) return scalar;
            if (slot.Depth >= MaxDepth) return slot.Value.ToString();
            if (slot.Value is IDictionary dictionary) return ConvertDictionary(dictionary, slot.Depth, pending);
            if (slot.Value is IEnumerable list) return ConvertList(list, slot.Depth, pending);
            return slot.Value.ToString();
        }

        static Dictionary<string, object> ConvertDictionary(IDictionary dictionary, int depth, Stack<Slot> pending)
        {
            var map = new Dictionary<string, object>();
            foreach (DictionaryEntry entry in dictionary)
            {
                if (map.Count >= MaxItems) break;
                var key = System.Convert.ToString(entry.Key);
                map[key] = null;
                pending.Push(new Slot { Value = entry.Value, Depth = depth + 1, Map = map, Key = key });
            }
            return map;
        }

        static List<object> ConvertList(IEnumerable source, int depth, Stack<Slot> pending)
        {
            Debug.Assert(source != null, "a source list is required");
            Debug.Assert(pending != null, "the work stack is required");
            var items = new List<object>();
            foreach (var item in source)
            {
                if (items.Count >= MaxItems)
                {
                    items.Add("...");
                    break;
                }
                items.Add(null);
                pending.Push(new Slot { Value = item, Depth = depth + 1, List = items, Index = items.Count - 1 });
            }
            return items;
        }

        static bool TryScalar(object value, out object result)
        {
            Debug.Assert(MaxItems > 0, "the item cap is positive");
            Debug.Assert(MaxSteps > 0, "the step cap is positive");
            result = value;
            switch (value)
            {
                case null:
                case string _:
                case bool _:
                case int _:
                case long _:
                case float _:
                case double _:
                case short _:
                case byte _:
                case uint _:
                    return true;
                case Enum e: result = e.ToString(); return true;
                case Vector2 v: result = Values.Arr(v); return true;
                case Vector3 v: result = Values.Arr(v); return true;
                case Vector4 v: result = Values.Arr(v); return true;
                case Quaternion q: result = Values.Arr(q); return true;
                case Color c: result = Values.Arr(c); return true;
                case GameObject go: result = new Dictionary<string, object> { { "gameobject", Targets.PathOf(go) }, { "id", Targets.IdOf(go) } }; return true;
                case Component comp: result = new Dictionary<string, object> { { "component", comp.GetType().Name }, { "on", Targets.PathOf(comp.gameObject) } }; return true;
                case UnityEngine.Object obj: result = DescribeObject(obj); return true;
                default: return false;
            }
        }

        static Dictionary<string, object> DescribeObject(UnityEngine.Object obj)
        {
            Debug.Assert(obj != null, "an object is required");
            var path = AssetDatabase.GetAssetPath(obj);
            return new Dictionary<string, object> { { "object", obj.name }, { "type", obj.GetType().Name }, { "asset", string.IsNullOrEmpty(path) ? null : path } };
        }
    }
}
