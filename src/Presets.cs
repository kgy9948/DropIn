// 자주 쓰는 설정: 받기 · 변환 화면에서 고른 것을 이름 붙여 두었다가 한 번에 꺼내 씀
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace DNCNow
{
    public sealed class Preset { public string Name; public bool Conv, Mine; public Dictionary<string, object> V; }

    public static class Presets
    {
        static readonly string[] DlKeys = { "dl.audio", "dl.vfmt", "dl.afmt", "dl.height", "dl.kbps", "dl.h264", "dl.tags", "dl.cover", "dl.thumbfile", "dl.subs", "dl.autosubs", "dl.sublangs", "dl.subembed", "dl.name", "dl.rule", "dl.split", "dl.splitonly" };
        static readonly string[] CvKeys = { "cv.video", "cv.afmt", "cv.vfmt", "cv.quality", "cv.kbps", "cv.height", "cv.fps", "cv.codec", "cv.enc", "cv.copy", "cv.rate", "cv.ch" };
        static string[] Keys(bool conv) => conv ? CvKeys : DlKeys;
        static Preset P(bool conv, string name, params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1] is int n ? (double)n : kv[i + 1]; return new Preset { Name = name, Conv = conv, V = d }; }
        /// <summary>처음부터 들어 있는 것</summary>
        static readonly Preset[] Built =
        {
            P(false, "어디서나 재생 (MP4 1080p H.264)", "dl.audio", false, "dl.vfmt", "mp4", "dl.height", 1080, "dl.h264", true),
            P(false, "용량 아끼기 (MP4 480p)", "dl.audio", false, "dl.vfmt", "mp4", "dl.height", 480, "dl.h264", false),
            P(false, "음악 모으기 (M4A · 표지 · 곡 정보)", "dl.audio", true, "dl.afmt", "m4a", "dl.kbps", 0, "dl.tags", true, "dl.cover", true),
            P(true, "자동차 · USB 스피커 (MP3 192 kbps)", "cv.video", false, "cv.afmt", "mp3", "cv.kbps", 192, "cv.rate", 44100, "cv.ch", 2),
            P(true, "오래된 TV (MP4 1080p · 30장)", "cv.video", true, "cv.vfmt", "mp4", "cv.codec", "h264", "cv.height", 1080, "cv.fps", 30, "cv.quality", 1, "cv.kbps", 192, "cv.ch", 2, "cv.rate", 48000, "cv.copy", false),
            P(true, "휴대폰으로 보내기 (MP4 720p · 작게)", "cv.video", true, "cv.vfmt", "mp4", "cv.codec", "h264", "cv.height", 720, "cv.fps", 30, "cv.quality", 2, "cv.kbps", 128, "cv.ch", 0, "cv.rate", 0, "cv.copy", false),
            P(true, "편집용 소리 (WAV 48 kHz)", "cv.video", false, "cv.afmt", "wav", "cv.kbps", 0, "cv.rate", 48000, "cv.ch", 0),
        };
        static List<object> Raw { get { try { return MiniJson.Arr(MiniJson.Parse(Kit.Get("presets", "[]"))) ?? new List<object>(); } catch { return new List<object>(); } } }
        public static List<Preset> List(bool conv) => Built.Where(p => p.Conv == conv).Concat(Raw.Select(MiniJson.Obj).Where(d => d != null && MiniJson.Bool(d, false, "conv") == conv && MiniJson.Str(d, "name") != null).Select(d => new Preset { Name = MiniJson.Str(d, "name"), Conv = conv, Mine = true, V = MiniJson.Obj(MiniJson.Get(d, "v")) ?? new Dictionary<string, object>() })).ToList();
        public static Preset Find(bool conv, string name) => List(conv).LastOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase) || !p.Mine && string.Equals(I18n.T(p.Name), name, StringComparison.CurrentCultureIgnoreCase));
        /// <summary>지금 화면의 설정을 이름 붙여 저장 (같은 이름이면 바꿈)</summary>
        public static void Save(bool conv, string name)
        {
            name = (name ?? "").Trim(); if (name.Length == 0) return; if (name.Length > 60) name = name.Substring(0, 60);
            var v = new Dictionary<string, object>(); foreach (var k in Keys(conv)) { var x = Kit.GetRaw(k); if (x is string || x is bool || x is double) v[k] = x; else if (x is int i) v[k] = (double)i; }
            Put(Raw.Where(x => !Is(x, conv, name)).Concat(new object[] { new Dictionary<string, object> { ["name"] = name, ["conv"] = conv, ["v"] = v } }));
        }
        public static void Delete(bool conv, string name) => Put(Raw.Where(x => !Is(x, conv, name)));
        static bool Is(object x, bool conv, string name) { var d = MiniJson.Obj(x); return d != null && MiniJson.Bool(d, false, "conv") == conv && string.Equals(MiniJson.Str(d, "name"), name, StringComparison.CurrentCultureIgnoreCase); }
        static void Put(IEnumerable<object> l) => Kit.Set("presets", MiniJson.Write(l.ToList()));
        /// <summary>화면의 설정을 이것으로. 내가 저장한 것은 그때 그대로 (그때 안 건드린 것은 처음 값), 들어 있던 것은 적힌 것만 바꿈</summary>
        public static void Use(Preset p) { foreach (var k in Keys(p.Conv)) if (p.V.TryGetValue(k, out var v) && (v is string || v is bool || v is double)) Kit.Set(k, v); else if (p.Mine) Kit.Set(k, null); }
    }
}
