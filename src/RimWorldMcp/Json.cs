using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RimWorldMcp
{
    internal sealed class JsonObject : Dictionary<string, object>
    {
        public string GetString(string key, string fallback = null)
        {
            object value;
            if (!TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public int GetInt(string key, int fallback)
        {
            object value;
            if (!TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            if (value is long)
            {
                return checked((int)(long)value);
            }
            if (value is double)
            {
                return (int)(double)value;
            }
            int parsed;
            if (int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public bool GetBool(string key, bool fallback)
        {
            object value;
            if (!TryGetValue(key, out value) || value == null)
            {
                return fallback;
            }
            if (value is bool)
            {
                return (bool)value;
            }
            bool parsed;
            return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out parsed) ? parsed : fallback;
        }
    }

    internal static class Json
    {
        public static object Parse(string text)
        {
            if (text == null)
            {
                throw new FormatException("空请求");
            }
            var parser = new Parser(text);
            object value = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.AtEnd)
            {
                throw new FormatException("JSON 末尾有多余字符");
            }
            return value;
        }

        public static string Escape(string value)
        {
            if (value == null)
            {
                return "null";
            }
            var sb = new StringBuilder(value.Length + 16);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private sealed class Parser
        {
            private readonly string text;
            private int index;

            public Parser(string text)
            {
                this.text = text;
                if (this.text.Length > 0 && this.text[0] == '\uFEFF')
                {
                    index = 1;
                }
            }

            public bool AtEnd
            {
                get { return index >= text.Length; }
            }

            public void SkipWhitespace()
            {
                while (index < text.Length && char.IsWhiteSpace(text[index]))
                {
                    index++;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (AtEnd)
                {
                    throw new FormatException("JSON 不完整");
                }
                char c = text[index];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        throw new FormatException("无法识别的 JSON 值");
                }
            }

            private JsonObject ParseObject()
            {
                var result = new JsonObject();
                index++;
                SkipWhitespace();
                if (!AtEnd && text[index] == '}')
                {
                    index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || text[index] != '"')
                    {
                        throw new FormatException("JSON 对象缺少键");
                    }
                    string key = ParseString();
                    SkipWhitespace();
                    if (AtEnd || text[index] != ':')
                    {
                        throw new FormatException("JSON 对象缺少冒号");
                    }
                    index++;
                    result[key] = ParseValue();
                    SkipWhitespace();
                    if (AtEnd)
                    {
                        throw new FormatException("JSON 对象未结束");
                    }
                    if (text[index] == ',')
                    {
                        index++;
                        continue;
                    }
                    if (text[index] == '}')
                    {
                        index++;
                        return result;
                    }
                    throw new FormatException("JSON 对象缺少逗号或右括号");
                }
            }

            private List<object> ParseArray()
            {
                var result = new List<object>();
                index++;
                SkipWhitespace();
                if (!AtEnd && text[index] == ']')
                {
                    index++;
                    return result;
                }
                while (true)
                {
                    result.Add(ParseValue());
                    SkipWhitespace();
                    if (AtEnd)
                    {
                        throw new FormatException("JSON 数组未结束");
                    }
                    if (text[index] == ',')
                    {
                        index++;
                        continue;
                    }
                    if (text[index] == ']')
                    {
                        index++;
                        return result;
                    }
                    throw new FormatException("JSON 数组缺少逗号或右括号");
                }
            }

            private string ParseString()
            {
                index++;
                var sb = new StringBuilder();
                while (index < text.Length)
                {
                    char c = text[index++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (index >= text.Length)
                    {
                        throw new FormatException("JSON 字符串转义不完整");
                    }
                    char e = text[index++];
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
                            if (index + 4 > text.Length)
                            {
                                throw new FormatException("JSON Unicode 转义不完整");
                            }
                            string hex = text.Substring(index, 4);
                            int code;
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            {
                                throw new FormatException("JSON Unicode 转义非法");
                            }
                            sb.Append((char)code);
                            index += 4;
                            break;
                        default:
                            throw new FormatException("JSON 字符串转义非法");
                    }
                }
                throw new FormatException("JSON 字符串未结束");
            }

            private object ParseNumber()
            {
                int start = index;
                while (index < text.Length)
                {
                    char c = text[index];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                    {
                        index++;
                    }
                    else
                    {
                        break;
                    }
                }
                string raw = text.Substring(start, index - start);
                long integer;
                if (raw.IndexOfAny(new[] { '.', 'e', 'E' }) < 0 &&
                    long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer))
                {
                    return integer;
                }
                double number;
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    return number;
                }
                throw new FormatException("JSON 数字非法");
            }

            private void Expect(string literal)
            {
                if (index + literal.Length > text.Length ||
                    string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
                {
                    throw new FormatException("JSON 字面量非法");
                }
                index += literal.Length;
            }
        }
    }
}
