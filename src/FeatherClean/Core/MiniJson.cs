using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FeatherClean.Core
{
    /// <summary>
    /// 작은 JSON 읽기 도구 — 브라우저 설정(Preferences·Local State·manifest.json·extensions.json)을 읽는 데만 씀.
    /// 결과: Dictionary&lt;string, object&gt; · List&lt;object&gt; · string · double · bool · null
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            if (text == null) return null;
            int i = 0;
            if (text.Length > 0 && text[0] == '﻿') i = 1;
            var v = Value(text, ref i, 0);
            return v;
        }

        public static Dictionary<string, object> Object(string text)
        {
            try { return Parse(text) as Dictionary<string, object>; }
            catch { return null; }
        }

        /// <summary>점으로 이은 경로로 꺼냄 (예: "extensions.settings")</summary>
        public static object Get(object root, string path)
        {
            var cur = root;
            foreach (var part in path.Split('.'))
            {
                var d = cur as Dictionary<string, object>;
                if (d == null) return null;
                if (!d.TryGetValue(part, out cur)) return null;
            }
            return cur;
        }

        public static string Str(object root, string path)
        {
            var v = Get(root, path);
            if (v == null) return null;
            if (v is string) return (string)v;
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            if (v is bool) return (bool)v ? "true" : "false";
            return null;
        }

        public static double? Num(object root, string path)
        {
            var v = Get(root, path);
            if (v is double) return (double)v;
            double d;
            var s = v as string;
            if (s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            return null;
        }

        public static bool? Bool(object root, string path)
        {
            var v = Get(root, path);
            if (v is bool) return (bool)v;
            return null;
        }

        private static void Ws(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        private static object Value(string s, ref int i, int depth)
        {
            if (depth > 200) throw new FormatException("JSON이 너무 깊음");
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON이 끝남");
            char c = s[i];
            switch (c)
            {
                case '{':
                    {
                        i++;
                        var d = new Dictionary<string, object>(StringComparer.Ordinal);
                        Ws(s, ref i);
                        if (i < s.Length && s[i] == '}') { i++; return d; }
                        while (true)
                        {
                            Ws(s, ref i);
                            if (i >= s.Length || s[i] != '"') throw new FormatException("이름이 와야 함 " + i);
                            var key = String(s, ref i);
                            Ws(s, ref i);
                            if (i >= s.Length || s[i] != ':') throw new FormatException(": 가 와야 함 " + i);
                            i++;
                            d[key] = Value(s, ref i, depth + 1);
                            Ws(s, ref i);
                            if (i < s.Length && s[i] == ',') { i++; continue; }
                            if (i < s.Length && s[i] == '}') { i++; return d; }
                            throw new FormatException(", 또는 } 가 와야 함 " + i);
                        }
                    }
                case '[':
                    {
                        i++;
                        var l = new List<object>();
                        Ws(s, ref i);
                        if (i < s.Length && s[i] == ']') { i++; return l; }
                        while (true)
                        {
                            l.Add(Value(s, ref i, depth + 1));
                            Ws(s, ref i);
                            if (i < s.Length && s[i] == ',') { i++; continue; }
                            if (i < s.Length && s[i] == ']') { i++; return l; }
                            throw new FormatException(", 또는 ] 가 와야 함 " + i);
                        }
                    }
                case '"':
                    return String(s, ref i);
                case 't':
                    Expect(s, ref i, "true"); return true;
                case 'f':
                    Expect(s, ref i, "false"); return false;
                case 'n':
                    Expect(s, ref i, "null"); return null;
                default:
                    return Number(s, ref i);
            }
        }

        private static void Expect(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw new FormatException(word + " 가 와야 함 " + i);
            i += word.Length;
        }

        private static string String(string s, ref int i)
        {
            i++; // 여는 따옴표
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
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
                        if (i + 4 > s.Length) throw new FormatException("\\u 가 짧음");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("문자열이 닫히지 않음");
        }

        private static object Number(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == start) throw new FormatException("알 수 없는 글자 " + s[i] + " " + i);
            double d;
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new FormatException("숫자가 아님 " + start);
            return d;
        }
    }
}
