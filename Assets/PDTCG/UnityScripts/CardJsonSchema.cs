using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

/// <summary>
/// 카드 JSON 스키마 검사 (런타임/에디터 공용).
/// JsonUtility는 모르는 키와 맞지 않는 값 타입을 조용히 무시하므로, 원본 JSON을 직접 읽어서
///  - 문법 오류(줄/열 표시)
///  - 알 수 없는 키(오타: "혹시 'dp'?")와 값 타입 오류
/// 를 찾는다. 키 목록은 CardJson/EvolveJson/EffectJson의 필드에서 리플렉션으로 얻으므로 스키마가 바뀌어도 따로 고칠 필요가 없다.
/// </summary>
public static class CardJsonSchema
{
    /// <summary>JSON 텍스트를 Dictionary&lt;string,object&gt; / List&lt;object&gt; / string / double / bool / null 트리로 읽는다. 문법 오류면 Exception.</summary>
    public static object ParseRaw(string text) { return new MiniJson(text).Parse(); }

    /// <summary>카드 하나(객체 노드)의 키와 값 타입을 CardJson 스키마와 비교한다. 문제가 없으면 빈 목록.</summary>
    public static List<string> CheckKeys(object cardNode)
    {
        var errs = new List<string>();
        Check(cardNode, typeof(CardJson), "", errs);
        return errs;
    }

    static void Check(object node, Type schema, string path, List<string> errs)
    {
        var obj = node as Dictionary<string, object>;
        if (obj == null) { errs.Add((path == "" ? "카드" : path) + " 는 객체({})여야 합니다"); return; }
        var fields = new Dictionary<string, FieldInfo>();
        foreach (var f in schema.GetFields(BindingFlags.Public | BindingFlags.Instance)) fields[f.Name] = f;
        foreach (var kv in obj)
        {
            string p = path == "" ? kv.Key : path + "." + kv.Key;
            FieldInfo fi;
            if (!fields.TryGetValue(kv.Key, out fi))
            {
                errs.Add("알 수 없는 키 '" + p + "'" + Suggest(kv.Key, fields.Keys) + " - 이 키는 무시되어 값이 적용되지 않습니다");
                continue;
            }
            CheckValue(kv.Value, fi.FieldType, p, errs);
        }
    }

    static void CheckValue(object v, Type t, string p, List<string> errs)
    {
        if (v == null) return;
        if (t == typeof(int))
        {
            if (!(v is double) || Math.Floor((double)v) != (double)v) errs.Add(p + " 는 정수여야 합니다 (값: " + v + ")");
        }
        else if (t == typeof(bool))
        {
            if (!(v is bool)) errs.Add(p + " 는 true/false 여야 합니다 (값: " + v + ")");
        }
        else if (t == typeof(string))
        {
            if (!(v is string)) errs.Add(p + " 는 문자열(\"...\")이어야 합니다 (값: " + v + ")");
        }
        else if (t.IsArray)
        {
            var list = v as List<object>;
            if (list == null) { errs.Add(p + " 는 배열([])이어야 합니다"); return; }
            var et = t.GetElementType();
            for (int i = 0; i < list.Count; i++)
            {
                string ep = p + "[" + i + "]";
                if (et.IsClass && et != typeof(string)) Check(list[i], et, ep, errs);
                else CheckValue(list[i], et, ep, errs);
            }
        }
    }

    static string Suggest(string key, IEnumerable<string> candidates)
    {
        string best = null; int bestD = 3;
        foreach (var c in candidates)
        {
            int d = Distance(key.ToLowerInvariant(), c.ToLowerInvariant());
            if (d < bestD) { bestD = d; best = c; }
        }
        return best == null ? "" : " (혹시 '" + best + "'?)";
    }

    static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    // ---------- 아주 작은 JSON 파서 ----------
    sealed class MiniJson
    {
        readonly string s;
        int i;
        public MiniJson(string text) { s = text ?? ""; }

        public object Parse()
        {
            Ws();
            var v = Val();
            Ws();
            if (i < s.Length) throw Fail("JSON 끝에 불필요한 내용이 있습니다");
            return v;
        }

        Exception Fail(string msg)
        {
            int line = 1, col = 1;
            for (int k = 0; k < i && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
            return new Exception(msg + " (" + line + "행 " + col + "열)");
        }

        void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        bool Peek(char c) { return i < s.Length && s[i] == c; }
        void Expect(char c) { if (!Peek(c)) throw Fail("'" + c + "' 가 필요합니다"); i++; }
        bool Lit(string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) == 0) { i += w.Length; return true; }
            return false;
        }

        object Val()
        {
            Ws();
            if (i >= s.Length) throw Fail("값이 없습니다");
            char c = s[i];
            if (c == '{') return Obj();
            if (c == '[') return Arr();
            if (c == '"') return Str();
            if (Lit("true")) return true;
            if (Lit("false")) return false;
            if (Lit("null")) return null;
            return Num();
        }

        object Obj()
        {
            i++;
            var d = new Dictionary<string, object>();
            Ws();
            if (Peek('}')) { i++; return d; }
            while (true)
            {
                Ws();
                if (!Peek('"')) throw Fail("키는 큰따옴표(\")로 감싼 문자열이어야 합니다");
                string k = Str();
                Ws(); Expect(':');
                var v = Val();
                if (d.ContainsKey(k)) throw Fail("같은 키 '" + k + "' 가 두 번 나옵니다");
                d[k] = v;
                Ws();
                if (Peek(',')) { i++; continue; }
                if (Peek('}')) { i++; return d; }
                throw Fail("',' 또는 '}' 가 필요합니다");
            }
        }

        object Arr()
        {
            i++;
            var l = new List<object>();
            Ws();
            if (Peek(']')) { i++; return l; }
            while (true)
            {
                l.Add(Val());
                Ws();
                if (Peek(',')) { i++; continue; }
                if (Peek(']')) { i++; return l; }
                throw Fail("',' 또는 ']' 가 필요합니다");
            }
        }

        string Str()
        {
            i++;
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
                        if (i + 4 > s.Length) throw Fail("잘못된 \\u 이스케이프");
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: throw Fail("알 수 없는 이스케이프 \\" + e);
                }
            }
            throw Fail("문자열이 닫히지 않았습니다");
        }

        object Num()
        {
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            double d;
            if (i == st || !double.TryParse(s.Substring(st, i - st), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
                throw Fail("값을 읽을 수 없습니다");
            return d;
        }
    }
}
