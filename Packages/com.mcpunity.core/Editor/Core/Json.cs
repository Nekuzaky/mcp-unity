using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace McpUnity
{
    public sealed class JsonException : Exception
    {
        public JsonException(string message) : base(message) { }
    }

    public static class Json
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new JsonException("empty document");
            var reader = new Reader(text);
            var value = reader.ReadValue(0);
            reader.SkipSpace();
            if (!reader.End) throw new JsonException("unexpected data at " + reader.Position);
            return value;
        }

        public static string Serialize(object value)
        {
            var sb = new StringBuilder(256);
            Write(sb, value, 0);
            return sb.ToString();
        }

        const int MaxDepth = 64;

        static void Write(StringBuilder sb, object value, int depth)
        {
            if (depth > MaxDepth) { sb.Append("null"); return; }
            switch (value)
            {
                case null: sb.Append("null"); return;
                case string s: WriteString(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case float f: WriteNumber(sb, f, true); return;
                case double d: WriteNumber(sb, d, false); return;
                case Enum e: WriteString(sb, e.ToString()); return;
                case IDictionary dict: WriteObject(sb, dict, depth); return;
                case IEnumerable list: WriteArray(sb, list, depth); return;
                case IConvertible c when IsInteger(value):
                    sb.Append(c.ToString(CultureInfo.InvariantCulture));
                    return;
                default: WriteString(sb, value.ToString()); return;
            }
        }

        static bool IsInteger(object v)
        {
            return v is int || v is long || v is short || v is byte || v is sbyte || v is uint || v is ulong || v is ushort;
        }

        static void WriteNumber(StringBuilder sb, double d, bool single)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("null"); return; }
            sb.Append(single ? ((float)d).ToString("R", CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void WriteObject(StringBuilder sb, IDictionary dict, int depth)
        {
            sb.Append('{');
            var first = true;
            foreach (DictionaryEntry entry in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture));
                sb.Append(':');
                Write(sb, entry.Value, depth + 1);
            }
            sb.Append('}');
        }

        static void WriteArray(StringBuilder sb, IEnumerable list, int depth)
        {
            sb.Append('[');
            var first = true;
            foreach (var item in list)
            {
                if (!first) sb.Append(',');
                first = false;
                Write(sb, item, depth + 1);
            }
            sb.Append(']');
        }

        static void WriteString(StringBuilder sb, string s)
        {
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
            readonly string text;
            int pos;

            public Reader(string text) { this.text = text; }

            public bool End => pos >= text.Length;
            public int Position => pos;

            public void SkipSpace()
            {
                while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
            }

            public object ReadValue(int depth)
            {
                if (depth > MaxDepth) throw new JsonException("document nested too deeply");
                SkipSpace();
                if (End) throw new JsonException("unexpected end");
                var c = text[pos];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default: return ReadNumber();
                }
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(text, pos, word, 0, word.Length) != 0) throw new JsonException("unexpected token at " + pos);
                pos += word.Length;
            }

            Dictionary<string, object> ReadObject(int depth)
            {
                var map = new Dictionary<string, object>();
                pos++;
                SkipSpace();
                if (Peek() == '}') { pos++; return map; }
                while (true)
                {
                    SkipSpace();
                    if (Peek() != '"') throw new JsonException("expected a property name at " + pos);
                    var key = ReadString();
                    SkipSpace();
                    if (Peek() != ':') throw new JsonException("expected ':' at " + pos);
                    pos++;
                    map[key] = ReadValue(depth + 1);
                    SkipSpace();
                    var next = Peek();
                    pos++;
                    if (next == '}') return map;
                    if (next != ',') throw new JsonException("expected ',' or '}' at " + (pos - 1));
                }
            }

            List<object> ReadArray(int depth)
            {
                var list = new List<object>();
                pos++;
                SkipSpace();
                if (Peek() == ']') { pos++; return list; }
                while (true)
                {
                    list.Add(ReadValue(depth + 1));
                    SkipSpace();
                    var next = Peek();
                    pos++;
                    if (next == ']') return list;
                    if (next != ',') throw new JsonException("expected ',' or ']' at " + (pos - 1));
                }
            }

            char Peek()
            {
                if (End) throw new JsonException("unexpected end");
                return text[pos];
            }

            string ReadString()
            {
                pos++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw new JsonException("unterminated string");
                    var c = text[pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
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
                        case 'u':
                            if (pos + 4 > text.Length) throw new JsonException("bad unicode escape");
                            sb.Append((char)int.Parse(text.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            pos += 4;
                            break;
                        default: throw new JsonException("bad escape at " + (pos - 1));
                    }
                }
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
