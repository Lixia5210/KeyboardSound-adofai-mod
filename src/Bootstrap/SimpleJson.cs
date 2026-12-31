using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KeyboardSound.Bootstrap
{
    internal enum JsonKind
    {
        Null,
        Boolean,
        Number,
        String,
        Array,
        Object,
    }

    /// <summary>
    /// Small strict JSON tree used only for GitHub release metadata and
    /// package Info.json. Keeping it in the loader avoids extra dependencies
    /// before the real mod assembly has even been selected.
    /// </summary>
    internal sealed class JsonValue
    {
        private JsonValue(JsonKind kind)
        {
            Kind = kind;
        }

        public JsonKind Kind { get; }
        public string Text { get; private set; }
        public bool Boolean { get; private set; }
        public List<JsonValue> Items { get; private set; }
        public Dictionary<string, JsonValue> Properties { get; private set; }

        public static JsonValue Null()
        {
            return new JsonValue(JsonKind.Null);
        }

        public static JsonValue FromBoolean(bool value)
        {
            return new JsonValue(JsonKind.Boolean) { Boolean = value };
        }

        public static JsonValue FromNumber(string raw)
        {
            return new JsonValue(JsonKind.Number) { Text = raw };
        }

        public static JsonValue FromString(string value)
        {
            return new JsonValue(JsonKind.String) { Text = value };
        }

        public static JsonValue FromArray(List<JsonValue> items)
        {
            return new JsonValue(JsonKind.Array) { Items = items };
        }

        public static JsonValue FromObject(Dictionary<string, JsonValue> properties)
        {
            return new JsonValue(JsonKind.Object) { Properties = properties };
        }

        public JsonValue Property(string name)
        {
            JsonValue value;
            if (Kind != JsonKind.Object || name == null || !Properties.TryGetValue(name, out value))
            {
                throw new FormatException("Missing JSON property: " + name);
            }

            return value;
        }

        public JsonValue OptionalProperty(string name)
        {
            JsonValue value;
            if (Kind == JsonKind.Object && name != null && Properties.TryGetValue(name, out value))
            {
                return value;
            }

            return null;
        }

        public string AsString()
        {
            if (Kind != JsonKind.String || Text == null)
            {
                throw new FormatException("Expected a JSON string.");
            }

            return Text;
        }

        public bool AsBoolean()
        {
            if (Kind != JsonKind.Boolean)
            {
                throw new FormatException("Expected a JSON boolean.");
            }

            return Boolean;
        }

        public long AsInt64()
        {
            long value;
            if (Kind != JsonKind.Number || Text == null ||
                !long.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException("Expected a JSON integer.");
            }

            return value;
        }

        public List<JsonValue> AsArray()
        {
            if (Kind != JsonKind.Array || Items == null)
            {
                throw new FormatException("Expected a JSON array.");
            }

            return Items;
        }
    }

    internal static class SimpleJson
    {
        private const int MaxDepth = 64;

        public static JsonValue Parse(string text)
        {
            if (text == null)
            {
                throw new FormatException("JSON text is null.");
            }

            int index = 0;
            JsonValue value = ParseValue(text, ref index, 0);
            SkipWhitespace(text, ref index);
            if (index != text.Length)
            {
                throw new FormatException("Unexpected trailing JSON content.");
            }

            return value;
        }

        private static JsonValue ParseValue(string text, ref int index, int depth)
        {
            if (depth > MaxDepth)
            {
                throw new FormatException("JSON nesting is too deep.");
            }

            SkipWhitespace(text, ref index);
            if (index >= text.Length)
            {
                throw new FormatException("Unexpected end of JSON.");
            }

            char c = text[index];
            switch (c)
            {
                case '{':
                    return ParseObject(text, ref index, depth + 1);
                case '[':
                    return ParseArray(text, ref index, depth + 1);
                case '"':
                    return JsonValue.FromString(ParseString(text, ref index));
                case 't':
                    Expect(text, ref index, "true");
                    return JsonValue.FromBoolean(true);
                case 'f':
                    Expect(text, ref index, "false");
                    return JsonValue.FromBoolean(false);
                case 'n':
                    Expect(text, ref index, "null");
                    return JsonValue.Null();
                default:
                    if (c == '-' || (c >= '0' && c <= '9'))
                    {
                        return JsonValue.FromNumber(ParseNumber(text, ref index));
                    }

                    throw new FormatException("Unexpected JSON token.");
            }
        }

        private static JsonValue ParseObject(string text, ref int index, int depth)
        {
            index++;
            var properties = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == '}')
            {
                index++;
                return JsonValue.FromObject(properties);
            }

            while (true)
            {
                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != '"')
                {
                    throw new FormatException("Expected a JSON property name.");
                }

                string name = ParseString(text, ref index);
                if (properties.ContainsKey(name))
                {
                    throw new FormatException("Duplicate JSON property: " + name);
                }

                SkipWhitespace(text, ref index);
                if (index >= text.Length || text[index] != ':')
                {
                    throw new FormatException("Expected ':' after JSON property name.");
                }

                index++;
                properties.Add(name, ParseValue(text, ref index, depth));
                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw new FormatException("Unterminated JSON object.");
                }

                if (text[index] == '}')
                {
                    index++;
                    return JsonValue.FromObject(properties);
                }

                if (text[index] != ',')
                {
                    throw new FormatException("Expected ',' or '}' in JSON object.");
                }

                index++;
            }
        }

        private static JsonValue ParseArray(string text, ref int index, int depth)
        {
            index++;
            var items = new List<JsonValue>();
            SkipWhitespace(text, ref index);
            if (index < text.Length && text[index] == ']')
            {
                index++;
                return JsonValue.FromArray(items);
            }

            while (true)
            {
                items.Add(ParseValue(text, ref index, depth));
                SkipWhitespace(text, ref index);
                if (index >= text.Length)
                {
                    throw new FormatException("Unterminated JSON array.");
                }

                if (text[index] == ']')
                {
                    index++;
                    return JsonValue.FromArray(items);
                }

                if (text[index] != ',')
                {
                    throw new FormatException("Expected ',' or ']' in JSON array.");
                }

                index++;
            }
        }

        private static string ParseString(string text, ref int index)
        {
            index++;
            var builder = new StringBuilder();
            while (index < text.Length)
            {
                char c = text[index++];
                if (c == '"')
                {
                    return builder.ToString();
                }

                if (c < 0x20)
                {
                    throw new FormatException("Unescaped control character in JSON string.");
                }

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (index >= text.Length)
                {
                    throw new FormatException("Unterminated JSON escape.");
                }

                char escaped = text[index++];
                switch (escaped)
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (index + 4 > text.Length)
                        {
                            throw new FormatException("Incomplete JSON unicode escape.");
                        }

                        int code;
                        if (!int.TryParse(text.Substring(index, 4), NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture, out code))
                        {
                            throw new FormatException("Invalid JSON unicode escape.");
                        }

                        builder.Append((char)code);
                        index += 4;
                        break;
                    default:
                        throw new FormatException("Invalid JSON escape.");
                }
            }

            throw new FormatException("Unterminated JSON string.");
        }

        private static string ParseNumber(string text, ref int index)
        {
            int start = index;
            if (text[index] == '-')
            {
                index++;
            }

            if (index >= text.Length)
            {
                throw new FormatException("Invalid JSON number.");
            }

            if (text[index] == '0')
            {
                index++;
            }
            else if (text[index] >= '1' && text[index] <= '9')
            {
                while (index < text.Length && text[index] >= '0' && text[index] <= '9')
                {
                    index++;
                }
            }
            else
            {
                throw new FormatException("Invalid JSON number.");
            }

            if (index < text.Length && text[index] == '.')
            {
                index++;
                int fractionStart = index;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9')
                {
                    index++;
                }

                if (index == fractionStart)
                {
                    throw new FormatException("Invalid JSON fraction.");
                }
            }

            if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
            {
                index++;
                if (index < text.Length && (text[index] == '+' || text[index] == '-'))
                {
                    index++;
                }

                int exponentStart = index;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9')
                {
                    index++;
                }

                if (index == exponentStart)
                {
                    throw new FormatException("Invalid JSON exponent.");
                }
            }

            return text.Substring(start, index - start);
        }

        private static void Expect(string text, ref int index, string literal)
        {
            if (index + literal.Length > text.Length ||
                string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
            {
                throw new FormatException("Invalid JSON literal.");
            }

            index += literal.Length;
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            while (index < text.Length)
            {
                char c = text[index];
                if (c != ' ' && c != '\t' && c != '\r' && c != '\n')
                {
                    return;
                }

                index++;
            }
        }
    }
}
