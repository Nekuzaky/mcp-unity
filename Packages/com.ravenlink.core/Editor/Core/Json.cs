using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Debug = UnityEngine.Debug;

namespace RavenLink
{
    public sealed class JsonException : Exception
    {
        public JsonException(string message) : base(message) { }
    }

    public static class Json
    {
        const int MaxDepth = 64;
        const long MaxSteps = 50000000;

        public static object Parse(string text)
        {
            Debug.Assert(text != null, "Json.Parse needs a string");
            if (string.IsNullOrWhiteSpace(text)) throw new JsonException("empty document");
            var reader = new Reader(text);
            var value = reader.ReadDocument();
            reader.SkipSpace();
            if (!reader.End) throw new JsonException("unexpected data at " + reader.Position);
            Debug.Assert(reader.End, "the parser must consume the whole document");
            return value;
        }

        public static string Serialize(object value)
        {
            var sb = new StringBuilder(256);
            var stack = new List<Frame>();
            WriteValue(sb, value, stack);
            WriteContainers(sb, stack);
            Debug.Assert(stack.Count == 0, "every container must be closed");
            Debug.Assert(sb.Length > 0, "a value always writes something");
            return sb.ToString();
        }

        sealed class Frame
        {
            public IEnumerator Items;
            public IDictionaryEnumerator Entries;
            public bool Started;
        }

        public static string Pretty(string compact)
        {
            Debug.Assert(!string.IsNullOrEmpty(compact), "compact JSON is required");
            var sb = new StringBuilder(compact.Length * 2);
            var depth = 0;
            var quoted = false;
            for (var i = 0; i < compact.Length; i++)
            {
                var c = compact[i];
                if (quoted)
                {
                    sb.Append(c);
                    if (c == '\\') sb.Append(compact[++i]);
                    else if (c == '"') quoted = false;
                }
                else if ((c == '{' || c == '[') && compact[i + 1] != '}' && compact[i + 1] != ']') Break(sb.Append(c), ++depth);
                else if (c == '{' || c == '[') sb.Append(c).Append(compact[++i]);
                else if (c == '}' || c == ']') Break(sb, --depth).Append(c);
                else if (c == ',') Break(sb.Append(c), depth);
                else if (c == ':') sb.Append(": ");
                else
                {
                    sb.Append(c);
                    quoted = c == '"';
                }
            }
            Debug.Assert(depth == 0, "every bracket is closed");
            return sb.ToString();
        }

        static StringBuilder Break(StringBuilder sb, int depth)
        {
            return sb.Append('\n').Append(' ', depth * 2);
        }

        static void WriteValue(StringBuilder sb, object value, List<Frame> stack)
        {
            Debug.Assert(sb != null && stack != null, "writer state is required");
            Debug.Assert(stack.Count <= MaxDepth, "the stack never exceeds the depth limit");
            switch (value)
            {
                case null: sb.Append("null"); return;
                case string s: WriteString(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case float f: WriteNumber(sb, f, true); return;
                case double d: WriteNumber(sb, d, false); return;
                case Enum e: WriteString(sb, e.ToString()); return;
                case IDictionary dict: OpenContainer(sb, stack, new Frame { Entries = dict.GetEnumerator() }, '{'); return;
                case IEnumerable list: OpenContainer(sb, stack, new Frame { Items = list.GetEnumerator() }, '['); return;
                case IConvertible c when IsInteger(value): sb.Append(c.ToString(CultureInfo.InvariantCulture)); return;
                default: WriteString(sb, value.ToString()); return;
            }
        }

        static void OpenContainer(StringBuilder sb, List<Frame> stack, Frame frame, char bracket)
        {
            Debug.Assert(frame != null, "a container needs a frame");
            Debug.Assert(bracket == '{' || bracket == '[', "unknown bracket");
            if (stack.Count >= MaxDepth)
            {
                sb.Append("null");
                return;
            }
            sb.Append(bracket);
            stack.Add(frame);
        }

        static void WriteContainers(StringBuilder sb, List<Frame> stack)
        {
            Debug.Assert(sb != null, "writer needs a builder");
            for (long step = 0; stack.Count > 0; step++)
            {
                if (step > MaxSteps) throw new JsonException("document too large");
                var top = stack[stack.Count - 1];
                if (!(top.Entries != null ? top.Entries.MoveNext() : top.Items.MoveNext()))
                {
                    sb.Append(top.Entries != null ? '}' : ']');
                    stack.RemoveAt(stack.Count - 1);
                    continue;
                }
                if (top.Started) sb.Append(',');
                top.Started = true;
                if (top.Entries == null)
                {
                    WriteValue(sb, top.Items.Current, stack);
                    continue;
                }
                WriteString(sb, Convert.ToString(top.Entries.Key, CultureInfo.InvariantCulture));
                sb.Append(':');
                WriteValue(sb, top.Entries.Value, stack);
            }
        }

        static bool IsInteger(object v)
        {
            return v is int || v is long || v is short || v is byte || v is sbyte || v is uint || v is ulong || v is ushort;
        }

        static void WriteNumber(StringBuilder sb, double d, bool single)
        {
            Debug.Assert(sb != null, "writer needs a builder");
            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                sb.Append("null");
                return;
            }
            sb.Append(single ? ((float)d).ToString("R", CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteString(StringBuilder sb, string s)
        {
            Debug.Assert(sb != null, "writer needs a builder");
            Debug.Assert(s != null, "strings are never null here");
            sb.Append('"');
            for (var i = 0; i < s.Length; i++)
            {
                var c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        sealed class Reader
        {
            sealed class Open
            {
                public Dictionary<string, object> Map;
                public List<object> List;
                public string Key;
            }

            readonly string text;
            int pos;

            public Reader(string text)
            {
                Debug.Assert(text != null, "the reader needs text");
                this.text = text;
            }

            public bool End => pos >= text.Length;
            public int Position => pos;

            public void SkipSpace()
            {
                Debug.Assert(pos >= 0, "position is never negative");
                while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
            }

            public object ReadDocument()
            {
                Debug.Assert(pos == 0, "a document is read from its start");
                var stack = new List<Open>();
                object current = null;
                var needValue = true;
                var limit = (long)text.Length * 2 + 4;
                for (long step = 0; step < limit; step++)
                {
                    if (needValue)
                    {
                        if (!ReadValueStart(stack, out current)) continue;
                        needValue = false;
                    }
                    if (stack.Count == 0) return current;
                    needValue = AfterValue(stack, ref current);
                }
                throw new JsonException("document too complex");
            }

            bool ReadValueStart(List<Open> stack, out object current)
            {
                Debug.Assert(stack != null, "the parse stack is required");
                SkipSpace();
                var c = Peek();
                if (c == '{') return OpenObject(stack, out current);
                if (c == '[') return OpenArray(stack, out current);
                current = ReadScalar();
                return true;
            }

            bool OpenObject(List<Open> stack, out object current)
            {
                Debug.Assert(stack != null, "the parse stack is required");
                Debug.Assert(text[pos] == '{', "an object starts with a brace");
                EnsureDepth(stack);
                pos++;
                SkipSpace();
                var frame = new Open { Map = new Dictionary<string, object>() };
                if (Peek() == '}')
                {
                    pos++;
                    current = frame.Map;
                    return true;
                }
                frame.Key = ReadKey();
                stack.Add(frame);
                current = null;
                return false;
            }

            bool OpenArray(List<Open> stack, out object current)
            {
                Debug.Assert(stack != null, "the parse stack is required");
                Debug.Assert(text[pos] == '[', "an array starts with a bracket");
                EnsureDepth(stack);
                pos++;
                SkipSpace();
                var frame = new Open { List = new List<object>() };
                if (Peek() == ']')
                {
                    pos++;
                    current = frame.List;
                    return true;
                }
                stack.Add(frame);
                current = null;
                return false;
            }

            bool AfterValue(List<Open> stack, ref object current)
            {
                Debug.Assert(stack.Count > 0, "a value needs an open container");
                var top = stack[stack.Count - 1];
                if (top.Map != null) top.Map[top.Key] = current;
                else top.List.Add(current);
                SkipSpace();
                var next = Peek();
                pos++;
                var closing = top.Map != null ? '}' : ']';
                if (next == closing)
                {
                    current = top.Map != null ? (object)top.Map : top.List;
                    stack.RemoveAt(stack.Count - 1);
                    return false;
                }
                if (next != ',') throw new JsonException("expected ',' or '" + closing + "' at " + (pos - 1));
                if (top.Map != null) top.Key = ReadKey();
                return true;
            }

            static void EnsureDepth(List<Open> stack)
            {
                if (stack.Count >= MaxDepth) throw new JsonException("document nested too deeply");
                Debug.Assert(stack.Count < MaxDepth, "depth stays within the limit");
            }

            string ReadKey()
            {
                SkipSpace();
                if (Peek() != '"') throw new JsonException("expected a property name at " + pos);
                var key = ReadString();
                SkipSpace();
                if (Peek() != ':') throw new JsonException("expected ':' at " + pos);
                pos++;
                return key;
            }

            char Peek()
            {
                if (End) throw new JsonException("unexpected end");
                return text[pos];
            }

            object ReadScalar()
            {
                Debug.Assert(!End, "a scalar needs input");
                switch (Peek())
                {
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ReadNumber();
                }
            }

            void Expect(string word)
            {
                Debug.Assert(!string.IsNullOrEmpty(word), "a literal is required");
                if (string.CompareOrdinal(text, pos, word, 0, word.Length) != 0) throw new JsonException("unexpected token at " + pos);
                pos += word.Length;
            }

            string ReadString()
            {
                Debug.Assert(text[pos] == '"', "a string starts with a quote");
                pos++;
                var sb = new StringBuilder();
                while (pos < text.Length)
                {
                    var c = text[pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    ReadEscape(sb);
                }
                throw new JsonException("unterminated string");
            }

            void ReadEscape(StringBuilder sb)
            {
                Debug.Assert(sb != null, "an escape writes to a builder");
                if (End) throw new JsonException("unterminated escape");
                var e = text[pos++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u': ReadUnicode(sb); break;
                    default: throw new JsonException("bad escape at " + (pos - 1));
                }
            }

            void ReadUnicode(StringBuilder sb)
            {
                if (pos + 4 > text.Length) throw new JsonException("bad unicode escape");
                sb.Append((char)int.Parse(text.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                pos += 4;
                Debug.Assert(pos <= text.Length, "the escape stays inside the text");
            }

            double ReadNumber()
            {
                var start = pos;
                while (pos < text.Length && "+-0123456789.eE".IndexOf(text[pos]) >= 0) pos++;
                if (start == pos) throw new JsonException("unexpected character at " + pos);
                if (!double.TryParse(text.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw new JsonException("bad number at " + start);
                return d;
            }
        }
    }
}
