using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SabberStoneCore.Loader
{
    internal static class CampaignJson
    {
        internal static object Parse(string text, string file)
        {
            if (text == null) throw Error(file, "$", "content is null");
            var parser = new Parser(text, file);
            parser.SkipWhitespace();
            if (parser.AtEnd) throw Error(file, "$", "file is empty");
            object value = parser.ReadValue("$");
            parser.SkipWhitespace();
            if (!parser.AtEnd) throw Error(file, "$", $"unexpected trailing character '{parser.Peek}' at offset {parser.Pos}");
            return value;
        }

        internal static InvalidDataException Error(string file, string path, string reason) =>
            new InvalidDataException($"{file}: {path}: {reason}");

        internal static Dictionary<string, object> ExpectObject(object value, string file, string path)
        {
            if (value is Dictionary<string, object> obj) return obj;
            throw Error(file, path, $"expected JSON object, got {Describe(value)}");
        }

        internal static List<object> ExpectArray(object value, string file, string path)
        {
            if (value is List<object> arr) return arr;
            throw Error(file, path, $"expected JSON array, got {Describe(value)}");
        }

        internal static string ExpectString(object value, string file, string path)
        {
            if (value is string s) return s;
            throw Error(file, path, $"expected string, got {Describe(value)}");
        }

        internal static string RequireNonEmptyString(Dictionary<string, object> obj, string key, string file, string path)
        {
            string fieldPath = Join(path, key);
            if (!obj.TryGetValue(key, out object value)) throw Error(file, fieldPath, "missing required field");
            string s = ExpectString(value, file, fieldPath);
            if (string.IsNullOrWhiteSpace(s)) throw Error(file, fieldPath, "must not be empty");
            return s;
        }

        internal static string OptionalNonEmptyString(Dictionary<string, object> obj, string key, string file, string path)
        {
            if (!obj.TryGetValue(key, out object value)) return null;
            string fieldPath = Join(path, key);
            if (value == null) throw Error(file, fieldPath, "must be a string, not null");
            string s = ExpectString(value, file, fieldPath);
            if (string.IsNullOrWhiteSpace(s)) throw Error(file, fieldPath, "must not be empty");
            return s;
        }

        internal static int RequireInt(Dictionary<string, object> obj, string key, string file, string path)
        {
            string fieldPath = Join(path, key);
            if (!obj.TryGetValue(key, out object value)) throw Error(file, fieldPath, "missing required field");
            return ExpectInt(value, file, fieldPath);
        }

        internal static int ExpectInt(object value, string file, string path)
        {
            if (value is JsonNumber num)
            {
                if (!num.IsInteger) throw Error(file, path, $"expected integer, got {num.Raw}");
                if (!int.TryParse(num.Raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int result))
                    throw Error(file, path, $"integer out of range: {num.Raw}");
                return result;
            }
            throw Error(file, path, $"expected integer, got {Describe(value)}");
        }

        internal static List<object> RequireArray(Dictionary<string, object> obj, string key, string file, string path)
        {
            string fieldPath = Join(path, key);
            if (!obj.TryGetValue(key, out object value)) throw Error(file, fieldPath, "missing required field");
            return ExpectArray(value, file, fieldPath);
        }

        internal static List<string> RequireStringArray(Dictionary<string, object> obj, string key, string file, string path)
        {
            string fieldPath = Join(path, key);
            var arr = RequireArray(obj, key, file, path);
            var result = new List<string>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                string itemPath = $"{fieldPath}[{i}]";
                string s = ExpectString(arr[i], file, itemPath);
                if (string.IsNullOrWhiteSpace(s)) throw Error(file, itemPath, "must not be empty");
                result.Add(s);
            }
            return result;
        }

        internal static List<string> OptionalStringArray(Dictionary<string, object> obj, string key, string file, string path) =>
            obj.ContainsKey(key) ? RequireStringArray(obj, key, file, path) : null;

        internal static void RejectUnknownFields(Dictionary<string, object> obj, string file, string path, HashSet<string> allowed)
        {
            foreach (string key in obj.Keys)
            {
                if (!allowed.Contains(key))
                    throw Error(file, Join(path, key), $"unknown field '{key}'");
            }
        }

        internal static void RequireSchemaVersion(Dictionary<string, object> obj, string file)
        {
            int version = RequireInt(obj, "schemaVersion", file, "$");
            if (version != 1) throw Error(file, "$.schemaVersion", $"unsupported schemaVersion {version} (expected 1)");
        }

        internal static string Join(string path, string key) => path == "$" ? "$." + key : path + "." + key;

        private static string Describe(object value)
        {
            if (value == null) return "null";
            if (value is bool) return "boolean";
            if (value is JsonNumber n) return n.IsInteger ? "integer" : "number";
            if (value is string) return "string";
            if (value is List<object>) return "array";
            if (value is Dictionary<string, object>) return "object";
            return value.GetType().Name;
        }

        internal sealed class JsonNumber
        {
            public string Raw { get; }
            public bool IsInteger { get; }
            public JsonNumber(string raw, bool isInteger) { Raw = raw; IsInteger = isInteger; }
        }

        private struct Parser
        {
            private readonly string _s;
            private readonly string _file;
            public int Pos;
            public bool AtEnd => Pos >= _s.Length;
            public char Peek => _s[Pos];

            public Parser(string s, string file)
            {
                _s = s;
                _file = file;
                Pos = s.Length > 0 && s[0] == '\uFEFF' ? 1 : 0;
            }

            public void SkipWhitespace()
            {
                while (Pos < _s.Length)
                {
                    char c = _s[Pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n') Pos++;
                    else break;
                }
            }

            public object ReadValue(string path)
            {
                SkipWhitespace();
                if (AtEnd) throw Error(_file, path, "unexpected end of JSON");
                char c = _s[Pos];
                if (c == '{') return ReadObject(path);
                if (c == '[') return ReadArray(path);
                if (c == '"') return ReadString(path);
                if (c == 't') return ReadLiteral("true", true, path);
                if (c == 'f') return ReadLiteral("false", false, path);
                if (c == 'n') return ReadLiteral("null", null, path);
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber(path);
                if (c == '/' && Pos + 1 < _s.Length && (_s[Pos + 1] == '/' || _s[Pos + 1] == '*'))
                    throw Error(_file, path, "comments are not allowed in JSON");
                throw Error(_file, path, $"unexpected character '{c}' at offset {Pos}");
            }

            private Dictionary<string, object> ReadObject(string path)
            {
                Pos++;
                var obj = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();
                if (!AtEnd && _s[Pos] == '}') { Pos++; return obj; }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd) throw Error(_file, path, "unterminated object");
                    if (_s[Pos] != '"')
                    {
                        if (_s[Pos] == '}') throw Error(_file, path, "trailing comma is not allowed in JSON");
                        throw Error(_file, path, $"expected quoted object key, got '{_s[Pos]}'");
                    }
                    string key = ReadString(path);
                    string fieldPath = Join(path, key);
                    if (obj.ContainsKey(key)) throw Error(_file, fieldPath, $"duplicate object key '{key}'");
                    SkipWhitespace();
                    if (AtEnd || _s[Pos] != ':') throw Error(_file, fieldPath, "expected ':' after object key");
                    Pos++;
                    object value = ReadValue(fieldPath);
                    obj.Add(key, value);
                    SkipWhitespace();
                    if (AtEnd) throw Error(_file, path, "unterminated object");
                    if (_s[Pos] == ',') { Pos++; continue; }
                    if (_s[Pos] == '}') { Pos++; return obj; }
                    throw Error(_file, path, $"expected ',' or '}}', got '{_s[Pos]}'");
                }
            }

            private List<object> ReadArray(string path)
            {
                Pos++;
                var arr = new List<object>();
                SkipWhitespace();
                if (!AtEnd && _s[Pos] == ']') { Pos++; return arr; }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd) throw Error(_file, path, "unterminated array");
                    if (_s[Pos] == ']') throw Error(_file, path, "trailing comma is not allowed in JSON");
                    string itemPath = $"{path}[{arr.Count}]";
                    arr.Add(ReadValue(itemPath));
                    SkipWhitespace();
                    if (AtEnd) throw Error(_file, path, "unterminated array");
                    if (_s[Pos] == ',') { Pos++; continue; }
                    if (_s[Pos] == ']') { Pos++; return arr; }
                    throw Error(_file, path, $"expected ',' or ']', got '{_s[Pos]}'");
                }
            }

            private string ReadString(string path)
            {
                Pos++;
                var sb = new StringBuilder();
                while (Pos < _s.Length)
                {
                    char c = _s[Pos++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) throw Error(_file, path, $"unescaped control character 0x{(int)c:x2} in string");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw Error(_file, path, "unterminated escape sequence");
                    char esc = _s[Pos++];
                    switch (esc)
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
                            int code = ReadHex4(path);
                            if (code >= 0xD800 && code <= 0xDBFF)
                            {
                                if (Pos + 1 < _s.Length && _s[Pos] == '\\' && _s[Pos + 1] == 'u')
                                {
                                    Pos += 2;
                                    int low = ReadHex4(path);
                                    if (low < 0xDC00 || low > 0xDFFF)
                                        throw Error(_file, path, "invalid low surrogate escape");
                                    sb.Append((char)code);
                                    sb.Append((char)low);
                                }
                                else throw Error(_file, path, "unpaired high surrogate escape");
                            }
                            else if (code >= 0xDC00 && code <= 0xDFFF)
                                throw Error(_file, path, "unpaired low surrogate escape");
                            else sb.Append((char)code);
                            break;
                        default:
                            throw Error(_file, path, $"invalid escape sequence '\\{esc}'");
                    }
                }
                throw Error(_file, path, "unterminated string");
            }

            private int ReadHex4(string path)
            {
                if (Pos + 4 > _s.Length) throw Error(_file, path, "truncated \\u escape");
                int result = 0;
                for (int i = 0; i < 4; i++)
                {
                    char h = _s[Pos++];
                    int d = h >= '0' && h <= '9' ? h - '0'
                        : h >= 'a' && h <= 'f' ? h - 'a' + 10
                        : h >= 'A' && h <= 'F' ? h - 'A' + 10
                        : -1;
                    if (d < 0) throw Error(_file, path, $"invalid hex digit '{h}' in \\u escape");
                    result = (result << 4) | d;
                }
                return result;
            }

            private object ReadLiteral(string literal, object value, string path)
            {
                if (Pos + literal.Length > _s.Length || string.CompareOrdinal(_s, Pos, literal, 0, literal.Length) != 0)
                    throw Error(_file, path, $"invalid literal at offset {Pos}");
                Pos += literal.Length;
                return value;
            }

            private JsonNumber ReadNumber(string path)
            {
                int start = Pos;
                if (_s[Pos] == '-') Pos++;
                if (AtEnd) throw Error(_file, path, "invalid number");
                if (_s[Pos] == '0') Pos++;
                else if (_s[Pos] >= '1' && _s[Pos] <= '9')
                {
                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++;
                }
                else throw Error(_file, path, "invalid number");

                bool isInteger = true;
                if (Pos < _s.Length && _s[Pos] == '.')
                {
                    isInteger = false;
                    Pos++;
                    if (AtEnd || _s[Pos] < '0' || _s[Pos] > '9') throw Error(_file, path, "invalid fractional number");
                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++;
                }
                if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
                {
                    isInteger = false;
                    Pos++;
                    if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-')) Pos++;
                    if (AtEnd || _s[Pos] < '0' || _s[Pos] > '9') throw Error(_file, path, "invalid exponent in number");
                    while (Pos < _s.Length && _s[Pos] >= '0' && _s[Pos] <= '9') Pos++;
                }
                return new JsonNumber(_s.Substring(start, Pos - start), isInteger);
            }
        }
    }
}
