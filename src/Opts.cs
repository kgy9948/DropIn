// 받기 · 변환 옵션과 저장된 기본값
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NowKit;

namespace DNCNow
{
    public static class Fmt
    {
        /// <summary>영상 · 음원 파일의 꼬리 (폴더를 넣을 때 고르는 것, 앱에서 바로 열어도 되는 것)</summary>
        public static readonly HashSet<string> MediaExt = new HashSet<string>(("mp4 m4v mkv webm mov avi wmv flv ts mts m2ts mpg mpeg vob 3gp 3g2 ogv asf rm rmvb divx f4v mxf y4m gif " +
            "mp3 m4a aac wav wave ogg oga opus flac wma aif aiff aifc alac ape wv tta ac3 eac3 dts mka amr au caf mp2 mpc dsf dff m4b spx tak").Split(' ').Select(x => "." + x), StringComparer.OrdinalIgnoreCase);
        static readonly string[] SideExt = { ".jpg", ".jpeg", ".png", ".webp", ".srt", ".vtt" };
        /// <summary>바로 열어도 되는 파일인지: 받은 것이 프로그램 · 바로 가기 같은 것이면 열지 않고 폴더에서 보여 줌</summary>
        public static bool CanOpen(string f) { var e = Path.GetExtension(f) ?? ""; return MediaExt.Contains(e) || SideExt.Contains(e.ToLowerInvariant()); }
        public static readonly int[] Heights = { 0, 4320, 2160, 1440, 1080, 720, 480, 360 };
        public static string HeightName(int h) => h == 0 ? "최고 화질" : h == 4320 ? "8K (4320p)" : h == 2160 ? "4K (2160p)" : h + "p";
        public static readonly (string id, string name)[] DlVideo = { ("mp4", "MP4"), ("mkv", "MKV"), ("webm", "WebM"), ("orig", "원본 형식 그대로") };
        public static readonly (string id, string name)[] DlAudio = { ("mp3", "MP3"), ("m4a", "M4A (AAC)"), ("ogg", "OGG (Vorbis)"), ("opus", "Opus"), ("flac", "FLAC"), ("wav", "WAV"), ("orig", "원본 형식 그대로") };
        public static readonly (int k, string name)[] Rates = { (0, "최고 음질"), (320, "320 kbps"), (256, "256 kbps"), (192, "192 kbps"), (128, "128 kbps"), (96, "96 kbps") };
        public static readonly (string id, string name)[] CvAudio = { ("mp3", "MP3"), ("m4a", "M4A (AAC)"), ("wav", "WAV"), ("ogg", "OGG (Vorbis)"), ("flac", "FLAC"), ("opus", "Opus"), ("alac", "ALAC (M4A)"), ("aiff", "AIFF"), ("wma", "WMA"), ("ac3", "AC-3") };
        public static readonly (string id, string name)[] CvVideo = { ("mp4", "MP4"), ("mkv", "MKV"), ("webm", "WebM"), ("mov", "MOV"), ("avi", "AVI"), ("wmv", "WMV"), ("gif", "GIF (움직이는 그림)") };
        public static bool IsAudio(string f) => CvAudio.Any(x => x.id == f);
        public static bool IsCv(string f) => IsAudio(f) || CvVideo.Any(x => x.id == f);
        public static string Ext(string f) => f == "alac" ? "m4a" : f;
        public static bool Lossless(string f) => f == "wav" || f == "flac" || f == "alac" || f == "aiff";
        public static readonly (string id, string tpl, string name)[] Names =
        {
#if LINUX
            // 리눅스의 이름은 255바이트까지 (한글 한 자가 3바이트): 받는 중에 붙는 꼬리까지 들어가게 바이트로 자름
            ("title", "%(title).180B", "제목"),
            ("title-id", "%(title).140B [%(id).40B]", "제목 [영상 ID]"),
            ("who-title", "%(uploader,channel,creator|).60B - %(title).120B", "올린 사람 - 제목"),
            ("date-title", "%(upload_date>%Y-%m-%d,release_date>%Y-%m-%d|)s %(title).160B", "날짜 제목"),
#else
            ("title", "%(title).120s", "제목"),
            ("title-id", "%(title).110s [%(id).40s]", "제목 [영상 ID]"),
            ("who-title", "%(uploader,channel,creator|).40s - %(title).90s", "올린 사람 - 제목"),
            ("date-title", "%(upload_date>%Y-%m-%d,release_date>%Y-%m-%d|)s %(title).100s", "날짜 제목"),
#endif
        };

        /// <summary>"90" · "1:30" · "1:02:03.5" → 초. 비었으면 null</summary>
        public static double? Time(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return null;
            if (!Regex.IsMatch(s, @"^(\d{1,3}:){0,2}\d{1,6}(\.\d{1,3})?$")) throw new UserError("시간은 90, 1:30, 1:02:03 처럼 적어 주세요.");
            double v = 0;
            foreach (var p in s.Split(':')) v = v * 60 + double.Parse(p, CultureInfo.InvariantCulture);
            return v;
        }
        public static string Clock(double sec)
        {
            if (sec < 0 || double.IsNaN(sec) || double.IsInfinity(sec) || sec > 359999) return "";
            var t = TimeSpan.FromSeconds(Math.Round(sec));
            return t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.ToString(@"mm\:ss") : t.ToString(@"m\:ss");
        }
        public static string N(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>평면 옵션 묶음 (JSON 으로 그대로 저장)</summary>
    public sealed class Opt
    {
        public readonly Dictionary<string, object> D;
        public Opt(Dictionary<string, object> d = null) { D = d ?? new Dictionary<string, object>(); }
        public Opt Copy() => new Opt(new Dictionary<string, object>(D));
        public string S(string k, string def = "") => D.TryGetValue(k, out var v) && v is string s ? s : def;
        public bool B(string k) => D.TryGetValue(k, out var v) && v is bool b && b;
        public int I(string k, int def = 0) => D.TryGetValue(k, out var v) && v is double d ? (int)d : def;
        public double? N(string k) => D.TryGetValue(k, out var v) && v is double d ? d : (double?)null;
        public Opt Set(string k, object v) { if (v is int i) v = (double)i; if (v == null) D.Remove(k); else D[k] = v; return this; }

        // ── 저장된 기본값 → 이번 작업의 옵션 ──
        public static Opt Download()
        {
            var o = new Opt();
            bool audio = Kit.GetBool("dl.audio", false);
            o.Set("audio", audio).Set("vfmt", Kit.Get("dl.vfmt", "mp4")).Set("afmt", Kit.Get("dl.afmt", "mp3")).Set("height", (int)Kit.GetNum("dl.height", 0)).Set("kbps", (int)Kit.GetNum("dl.kbps", 0))
             .Set("h264", Kit.GetBool("dl.h264", false)).Set("playlist", Kit.GetBool("dl.playlist", false)).Set("plfolder", Kit.GetBool("dl.plfolder", true))
             .Set("tags", Kit.GetBool("dl.tags", true)).Set("cover", Kit.GetBool("dl.cover", true)).Set("thumbfile", Kit.GetBool("dl.thumbfile", false))
             .Set("subs", Kit.GetBool("dl.subs", false)).Set("autosubs", Kit.GetBool("dl.autosubs", false)).Set("sublangs", Kit.Get("dl.sublangs", "ko,en")).Set("subembed", Kit.GetBool("dl.subembed", true))
             .Set("name", Kit.Get("dl.name", "title")).Set("dir", DlDir);
            if (Kit.Get("dl.name") == Names.Own) o.Set("rule", Kit.Get("dl.rule", Names.Default));
            if (Kit.GetBool("dl.split", false)) o.Set("split", true).Set("splitonly", Kit.GetBool("dl.splitonly", false));
            if (Labs.On("sponsor")) o.Set("sponsor", true);
            if (Labs.On("skipdone")) o.Set("skipdone", true);
            return o;
        }
        /// <summary>옛 이름으로 받던 폴더가 있으면 계속 그곳에 (받은 것이 둘로 나뉘지 않게)</summary>
        static string Home { get { string old = Path.Combine(Files.Downloads, "DNCNow"); return Directory.Exists(old) ? old : Path.Combine(Files.Downloads, "DropIn"); } }
        public static string DlDir { get { var d = Kit.Get("dl.dir"); return string.IsNullOrEmpty(d) ? Home : d; } set => Kit.Set("dl.dir", value); }
        /// <summary>비어 있으면 원본 옆</summary>
        public static string CvDir { get => Kit.Get("cv.dir"); set => Kit.Set("cv.dir", value); }
        public static Opt Convert()
        {
            var o = new Opt();
            o.Set("fmt", Kit.GetBool("cv.video", false) ? Kit.Get("cv.vfmt", "mp4") : Kit.Get("cv.afmt", "mp3"))
             .Set("quality", (int)Kit.GetNum("cv.quality", 1)).Set("kbps", (int)Kit.GetNum("cv.kbps", 0)).Set("height", (int)Kit.GetNum("cv.height", 0)).Set("fps", (int)Kit.GetNum("cv.fps", 0))
             .Set("codec", Kit.Get("cv.codec", "auto")).Set("enc", Kit.Get("cv.enc", "auto")).Set("copy", Kit.GetBool("cv.copy", true))
             .Set("rate", (int)Kit.GetNum("cv.rate", 0)).Set("ch", (int)Kit.GetNum("cv.ch", 0)).Set("dir", CvDir);
            if (Labs.On("loud")) o.Set("loud", true);
            if (Labs.On("target") && Kit.GetNum("cv.targetmb", 0) > 0) o.Set("targetmb", (int)Kit.GetNum("cv.targetmb", 0));
            return o;
        }
    }

    public static class Labs
    {
        public static readonly (string key, string name, string desc, string risk)[] All =
        {
            ("clip", "복사한 링크 알아채기", "DropIn 이 켜져 있을 때 링크를 복사하면 받기 화면에 띄워 줍니다. 저절로 받지는 않습니다.", "켜 둔 동안 클립보드의 글자에서 링크만 확인합니다. 저장하거나 보내지 않습니다."),
            ("section", "일부 구간만 받기", "받기 › 자세히 에서 시작 · 끝 시간을 정해 그 부분만 받습니다.", "자르는 곳을 다시 인코딩해서 느릴 수 있고, 사이트에 따라 안 될 수 있습니다. 자막은 시간이 맞지 않을 수 있습니다."),
            ("sponsor", "광고 구간 빼고 받기 (SponsorBlock)", "유튜브 영상 속 협찬 · 자기 홍보 · 구독 부탁 구간을 이용자들이 모은 목록을 보고 잘라 냅니다.", "영상 ID 의 해시 일부를 외부 서비스(sponsor.ajay.app)에 보냅니다. 목록이 틀리면 필요한 부분이 잘릴 수 있습니다."),
            ("cookies", "로그인 쿠키 파일 쓰기", "내 계정으로만 볼 수 있는 영상을 받을 때, 브라우저에서 내보낸 cookies.txt 를 씁니다.", "쿠키 파일은 로그인과 같은 힘이 있습니다. 남에게 주지 마세요. 사이트가 계정을 제한할 수 있습니다."),
            ("skipdone", "재생목록에서 이미 받은 것 건너뛰기", "전에 받은 영상을 기억해 두고, 같은 재생목록을 다시 넣으면 새 영상만 받습니다.", "파일을 지웠어도 받은 것으로 기억합니다. 기억은 아래에서 지울 수 있습니다."),
            ("target", "목표 크기에 맞춰 변환", "변환 › 자세히 에서 정한 크기(MB)를 넘지 않게 화질을 자동으로 맞춥니다. MP4 · MKV · MOV 만.", "두 번 인코딩해서 오래 걸리고, 목표가 너무 작으면 화질이 크게 떨어집니다."),
            ("loud", "소리 크기 고르게 맞추기", "변환할 때 소리 크기를 -14 LUFS (유튜브 · 음악 앱과 비슷한 크기)로 맞춥니다.", "소리를 항상 다시 인코딩합니다. 음악의 셈여림이 조금 달라질 수 있습니다."),
            ("scenes", "장면마다 나누기", "변환 › 나눠 담기 에서 화면이 확 바뀌는 곳을 찾아 나눌 곳을 적어 줍니다. 적힌 시간은 고칠 수 있습니다.", "빠르게 움직이는 영상이나 번쩍이는 곳도 장면이 바뀐 것으로 볼 수 있고, 천천히 바뀌는 장면은 놓칩니다."),
            ("nightly", "yt-dlp 미리보기 판 쓰기", "정식 판이 아직 고치지 못한 사이트를 먼저 고친 판(nightly)을 씁니다. 켜거나 끈 뒤 '도구' 에서 업데이트하세요.", "덜 시험된 판이라 다른 사이트가 안 될 수 있습니다."),
        };
        public static bool On(string k) => Kit.GetBool("lab." + k, false);
        public static void Set(string k, bool v) => Kit.Set("lab." + k, v ? (object)true : null);
    }
}
