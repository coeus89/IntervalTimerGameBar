using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>
    /// Minimal JSON reader for overlay build-order payloads. Avoids a serializer dependency so
    /// netstandard2.0 / C# 7.3 stays consumable by classic UWP (.NET Native).
    /// Objects become <see cref="Dictionary{TKey,TValue}"/>, arrays become <see cref="List{T}"/>,
    /// integers become <see cref="long"/>, and other numbers become <see cref="double"/>.
    /// </summary>
    internal static class BuildOrderJson
    {
        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("JSON is empty.");
            var reader = new Reader(json);
            var value = reader.ParseValue();
            reader.SkipWs();
            if (!reader.End) throw new FormatException("Unexpected trailing data in JSON.");
            return value;
        }

        public static Dictionary<string, object> AsObject(object value)
        {
            return value as Dictionary<string, object>;
        }

        public static List<object> AsArray(object value)
        {
            return value as List<object>;
        }

        public static string AsString(object value)
        {
            if (value == null) return null;
            var s = value as string;
            if (s != null) return s;
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        public static bool TryGetInt(object value, out int number)
        {
            number = 0;
            if (value == null) return false;
            if (value is int)
            {
                number = (int)value;
                return true;
            }
            if (value is long)
            {
                var l = (long)value;
                if (l < int.MinValue || l > int.MaxValue) return false;
                number = (int)l;
                return true;
            }
            if (value is double)
            {
                var d = (double)value;
                if (d < int.MinValue || d > int.MaxValue) return false;
                if (Math.Abs(d - Math.Round(d)) > 0.0000001) return false;
                number = (int)Math.Round(d);
                return true;
            }
            var text = value as string;
            if (text != null)
                return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
            return false;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) { _s = s; }

            public bool End { get { return _i >= _s.Length; } }

            public void SkipWs()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            public object ParseValue()
            {
                SkipWs();
                var c = Peek();
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') return ExpectLiteral("true", true);
                if (c == 'f') return ExpectLiteral("false", false);
                if (c == 'n')
                {
                    ExpectLiteral("null", null);
                    return null;
                }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw new FormatException("Unexpected token in JSON.");
            }

            private Dictionary<string, object> ParseObject()
            {
                var map = new Dictionary<string, object>();
                Expect('{');
                SkipWs();
                if (Peek() == '}')
                {
                    _i++;
                    return map;
                }

                while (true)
                {
                    SkipWs();
                    var key = ParseString();
                    SkipWs();
                    Expect(':');
                    var value = ParseValue();
                    map[key] = value;
                    SkipWs();
                    var c = Peek();
                    if (c == ',')
                    {
                        _i++;
                        continue;
                    }
                    if (c == '}')
                    {
                        _i++;
                        break;
                    }
                    throw new FormatException("Expected ',' or '}' in JSON.");
                }
                return map;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                Expect('[');
                SkipWs();
                if (Peek() == ']')
                {
                    _i++;
                    return list;
                }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWs();
                    var c = Peek();
                    if (c == ',')
                    {
                        _i++;
                        continue;
                    }
                    if (c == ']')
                    {
                        _i++;
                        break;
                    }
                    throw new FormatException("Expected ',' or ']' in JSON.");
                }
                return list;
            }

            private object ParseNumber()
            {
                var start = _i;
                if (Peek() == '-') _i++;
                if (!IsDigit(Peek())) throw new FormatException("Invalid number in JSON.");
                while (IsDigit(Peek())) _i++;

                var isFloat = false;
                if (Peek() == '.')
                {
                    isFloat = true;
                    _i++;
                    if (!IsDigit(Peek())) throw new FormatException("Invalid number in JSON.");
                    while (IsDigit(Peek())) _i++;
                }
                if (Peek() == 'e' || Peek() == 'E')
                {
                    isFloat = true;
                    _i++;
                    if (Peek() == '+' || Peek() == '-') _i++;
                    if (!IsDigit(Peek())) throw new FormatException("Invalid number in JSON.");
                    while (IsDigit(Peek())) _i++;
                }

                var token = _s.Substring(start, _i - start);
                long asLong;
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out asLong))
                    return asLong;
                double asDouble;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out asDouble))
                    return asDouble;
                throw new FormatException("Invalid number in JSON.");
            }

            private string ParseString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (_i >= _s.Length) break;
                    var esc = _s[_i++];
                    switch (esc)
                    {
                        case '"':
                        case '\\':
                        case '/': sb.Append(esc); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("Bad unicode escape in JSON.");
                            var hex = _s.Substring(_i, 4);
                            _i += 4;
                            int code;
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw new FormatException("Bad unicode escape in JSON.");
                            sb.Append((char)code);
                            break;
                        default:
                            throw new FormatException("Bad escape in JSON.");
                    }
                }
                throw new FormatException("Unterminated string in JSON.");
            }

            private object ExpectLiteral(string literal, object value)
            {
                if (_i + literal.Length > _s.Length || string.CompareOrdinal(_s, _i, literal, 0, literal.Length) != 0)
                    throw new FormatException("Unexpected token in JSON.");
                _i += literal.Length;
                return value;
            }

            private void Expect(char c)
            {
                if (Peek() != c) throw new FormatException("Expected '" + c + "' in JSON.");
                _i++;
            }

            private char Peek() { return _i < _s.Length ? _s[_i] : '\0'; }

            private static bool IsDigit(char c) { return c >= '0' && c <= '9'; }
        }
    }
}
