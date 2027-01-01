// 파일 이름 규칙: {제목} {올린 사람} {날짜} … 조각으로 내가 정함. '/' 앞은 폴더가 됨
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NowKit;

namespace DNCNow
{
    public static class Names
    {
        public const string Own = "own", Default = "{제목}";
        /// <summary>조각: 한국어 · 영어 어느 쪽으로 적어도 됨</summary>
        public static readonly (string ko, string en)[] Tokens = { ("제목", "title"), ("올린 사람", "by"), ("날짜", "date"), ("번호", "no"), ("모음", "list"), ("사이트", "site"), ("화질", "res"), ("ID", "id") };
        static string Key(string t) { t = t.Trim(); foreach (var (ko, en) in Tokens) if (string.Equals(t, ko, StringComparison.OrdinalIgnoreCase) || string.Equals(t, en, StringComparison.OrdinalIgnoreCase)) return en; return null; }

        /// <summary>규칙에 잘못이 있으면 알려 줄 말, 괜찮으면 null</summary>
        public static string Bad(string rule)
        {
            if (string.IsNullOrWhiteSpace(rule)) return "이름 규칙이 비어 있습니다.";
            if (rule.Length > 200) return "이름 규칙이 너무 깁니다.";
            foreach (Match m in Regex.Matches(rule, @"\{([^{}]*)\}")) if (Key(m.Groups[1].Value) == null) return I18n.F("모르는 조각입니다: {0}", m.Value);
            string left = Regex.Replace(rule, @"\{[^{}]*\}", ""); if (left.IndexOfAny(new[] { '{', '}' }) >= 0) return "괄호 { } 의 짝이 맞지 않습니다.";
            string last = rule.Replace('\\', '/').Split('/').Last(); if (!Regex.Matches(last, @"\{([^{}]*)\}").Cast<Match>().Any(m => new[] { "title", "id", "no" }.Contains(Key(m.Groups[1].Value)))) return "파일 이름에는 {제목} · {번호} · {ID} 중 하나가 있어야 합니다.";
            return null;
        }

        /// <summary>조각을 채운 이름. 빈 조각 옆에 남는 줄표 · 괄호는 치움</summary>
        public static string Fill(string rule, Func<string, string> value)
        {
            string s = Regex.Replace(rule, @"\{([^{}]*)\}", m => { var v = (value(Key(m.Groups[1].Value) ?? "") ?? "").Trim(); return v.Length == 0 ? "\u0001" : v; });
            s = Regex.Replace(s, @"[(\[]\s*\u0001\s*[)\]]", "\u0001");
            s = Regex.Replace(s, @"\u0001[\s\-–—_·,.]*|[\s\-–—_·,]*\u0001", " ");
            return Regex.Replace(s, @"\s{2,}", " ").Trim().Trim('-', '_', '·', ',', ' ');
        }

        /// <summary>받을 때 쓸 이름 틀 (yt-dlp 의 -o 에 넣을 글. 꼬리는 뺌). folder = '/' 앞부분으로 만든 폴더</summary>
        public static string Template(string rule, Info inf, Opt o, out string folder)
        {
            folder = ""; if (Bad(rule) != null) rule = Default;
            const string res = "\uE0F7";   // 화질은 받을 형식이 정해진 뒤에야 알 수 있으므로 yt-dlp 가 채움
            Func<string, string> v = k => Value(k, inf, o, res);
            var p = rule.Replace('\\', '/').Split('/').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            folder = string.Join(System.IO.Path.DirectorySeparatorChar.ToString(), p.Take(p.Count - 1).Select(x => Fill(x, k => k == "res" ? "" : v(k))).Where(x => x.Length > 0).Select(x => Files.Safe(x, 80)).Take(4));
            string n = Fill(p.Last(), v); if (n.Replace(res, "").Trim().Length == 0) n = inf.Id.Length > 0 ? inf.Id : "video";
            n = Files.Safe(n, 150); while (Encoding.UTF8.GetByteCount(n) > MaxBytes && n.Length > 1) n = n.Substring(0, n.Length - (char.IsLowSurrogate(n[n.Length - 1]) ? 2 : 1)).TrimEnd();
            return n.Replace("%", "%%").Replace(res, "%(height&{}p|)s");
        }
#if LINUX
        const int MaxBytes = 190;
#else
        const int MaxBytes = 450;
#endif
        static string Value(string k, Info inf, Opt o, string res)
        {
            switch (k)
            {
                case "title": return inf.Title;
                case "by": return inf.Who;
                case "date": var d = MiniJson.Str(inf.Raw, "upload_date") ?? MiniJson.Str(inf.Raw, "release_date") ?? ""; return d.Length == 8 && d.All(char.IsDigit) ? d.Substring(0, 4) + "-" + d.Substring(4, 2) + "-" + d.Substring(6) : "";
                case "no": return o.I("plindex") > 0 ? o.I("plindex").ToString("000") : "";
                case "list": return o.S("pltitle");
                case "site": return inf.Site;
                case "id": return inf.Id;
                case "res": return o.B("audio") || !(MiniJson.Num(inf.Raw, 0, "height") > 0 || inf.Formats.Any(f => MiniJson.Num(f, 0, "height") > 0)) ? "" : res;
            }
            return "";
        }
        /// <summary>보기: 지어낸 영상으로 채운 이름</summary>
        public static string Sample(string rule)
        {
            string v(string k) => k == "title" ? I18n.T("봄날의 산책") : k == "by" ? I18n.T("나무 채널") : k == "date" ? "2027-01-02" : k == "no" ? "003" : k == "list" ? I18n.T("산책 모음") : k == "site" ? "Youtube" : k == "res" ? "1080p" : "a1B2c3D4";
            return string.Join("  ›  ", rule.Replace('\\', '/').Split('/').Where(x => x.Trim().Length > 0).Select(x => Files.Safe(Fill(x, v), 150))) + ".mp4";
        }
    }
}
