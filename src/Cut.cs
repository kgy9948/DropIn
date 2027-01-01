// 나눠 담기 (긴 파일 하나 → 제목이 붙은 여러 파일) · 하나로 합치기 · 멀쩡한지 검사
//  나눌 곳은 늘 '0:00 제목' 꼴의 글로 다룸: 챕터 · 조용한 곳 · 같은 길이 · 장면에서 찾은 것도 글로 적어 주고, 사람이 고친 글을 그대로 씀
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using NowKit;

namespace DNCNow
{
    public sealed class Part { public string Title = "", Artist = ""; public double Start, End; }

    public static class Cut
    {
        public const int Max = 500;
        const string Time = @"(?<![\d:.])(?:(\d{1,2}):)?(\d{1,3}):(\d{2})(?:[.,](\d{1,3}))?(?![\d:])";
        static double Sec(Match m) => (m.Groups[1].Success ? int.Parse(m.Groups[1].Value) * 3600 : 0) + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + (m.Groups[4].Success ? double.Parse("0." + m.Groups[4].Value, CultureInfo.InvariantCulture) : 0);

        /// <summary>붙여 넣은 글에서 나눌 곳 읽기: '0:00 제목' · '01. 제목 3:21' · '[3:21] 제목' · '3:21 - 5:02 제목' · CUE. '#' 으로 시작하는 줄은 그 부분을 만들지 않음</summary>
        public static List<Part> Parse(string text, double length)
        {
            text = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            var l = Regex.IsMatch(text, @"^\s*INDEX\s+01\s+\d+:\d\d:\d\d", RegexOptions.Multiline | RegexOptions.IgnoreCase) ? Cue(text) : Lines(text);
            return Tidy(l, length);
        }
        static List<Part> Lines(string text)
        {
            var l = new List<Part>();
            foreach (var raw in text.Split('\n'))
            {
                string s = raw.Trim(); if (s.Length == 0) continue; bool skip = s.StartsWith("#"); if (skip) s = s.TrimStart('#', ' ');
                var ms = Regex.Matches(s, Time); if (ms.Count == 0) continue;
                var p = new Part { Start = Sec(ms[0]) };
                string t;
                // '3:21 - 5:02 제목' 처럼 끝도 적은 것
                if (ms.Count > 1 && Regex.IsMatch(s.Substring(ms[0].Index + ms[0].Length, ms[1].Index - ms[0].Index - ms[0].Length), @"^[\s\])]*[-–—~→][\s\[(]*$")) { p.End = Sec(ms[1]); t = s.Remove(ms[0].Index, ms[1].Index + ms[1].Length - ms[0].Index).Insert(ms[0].Index, " "); }
                else t = s.Remove(ms[0].Index, ms[0].Length).Insert(ms[0].Index, " ");
                t = Regex.Replace(t, @"[\[(（【]\s*[\])）】]", " ");
                t = Regex.Replace(t.Trim(), @"^(?:(?:track\s*)?\d{1,3}\s*[.)\]:](?=\s|\D)|[-–—•*·▶►|]+)\s*", "", RegexOptions.IgnoreCase);
                p.Title = Regex.Replace(t, @"\s{2,}", " ").Trim().Trim('-', '–', '—', '|', '·', ':', '•', ' ');
                if (skip) p.Title = "\u0001";
                l.Add(p);
            }
            return l;
        }
        static List<Part> Cue(string text)
        {
            var l = new List<Part>(); string who = "", title = null, by = null; bool inTrack = false;
            foreach (var raw in text.Split('\n'))
            {
                var m = Regex.Match(raw, @"^\s*(TRACK|TITLE|PERFORMER|INDEX)\s+(.*?)\s*$", RegexOptions.IgnoreCase); if (!m.Success) continue;
                string k = m.Groups[1].Value.ToUpperInvariant(), v = m.Groups[2].Value.Trim().Trim('"');
                if (k == "TRACK") { inTrack = true; title = null; by = null; }
                else if (k == "TITLE") { if (inTrack) title = v; }
                else if (k == "PERFORMER") { if (inTrack) by = v; else who = v; }
                else { var t = Regex.Match(v, @"^01\s+(\d{1,4}):(\d\d):(\d\d)$"); if (t.Success) l.Add(new Part { Title = title ?? "", Artist = by ?? who, Start = int.Parse(t.Groups[1].Value) * 60 + int.Parse(t.Groups[2].Value) + int.Parse(t.Groups[3].Value) / 75.0 }); }
            }
            return l;
        }
        /// <summary>차례대로 놓고, 끝을 안 적은 것은 다음 것의 앞까지로. 파일보다 뒤 · 같은 시간은 뺌</summary>
        public static List<Part> Tidy(List<Part> l, double length)
        {
            if (length <= 0) length = double.MaxValue;
            l = l.Where(p => p.Start >= 0 && p.Start < length - 0.05).OrderBy(p => p.Start).ToList();
            var r = new List<Part>();
            foreach (var p in l) if (r.Count == 0 || p.Start - r[r.Count - 1].Start >= 0.05) r.Add(p);
            for (int i = 0; i < r.Count; i++)
            {
                double next = i + 1 < r.Count ? r[i + 1].Start : length;
                if (r[i].End <= r[i].Start || r[i].End > length) r[i].End = next;
            }
            return r.Where(p => p.Title != "\u0001").ToList();
        }
        /// <summary>나눌 곳을 글로 (0:00 제목)</summary>
        public static string Text(IEnumerable<Part> l) => string.Join("\n", l.Select((p, i) => Stamp(p.Start) + " " + (p.Title.Length > 0 ? p.Title.Replace('\n', ' ') : I18n.F("{0}번째", i + 1))));
        public static string Stamp(double s) { var t = TimeSpan.FromMilliseconds(Math.Round(s * 1000)); return (t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.ToString("mm\\:ss") : t.ToString("m\\:ss")) + (t.Milliseconds > 0 ? "." + t.ToString("fff").TrimEnd('0') : ""); }

        // ── 나눌 곳 찾기 ──
        public static List<Part> Even(double length, double each) { var l = new List<Part>(); if (length <= 0 || each < 1) return l; for (double t = 0; t < length - 1 && l.Count < Max; t += each) l.Add(new Part { Start = t }); return Tidy(l, length); }
        /// <summary>조용한 곳의 가운데에서 나눔 (gap = 이만큼 조용하면, least = 이보다 짧은 조각은 앞에 붙임)</summary>
        public static List<Part> Silence(Media m, double gap, double least, Action<double> prog, CancellationToken ct)
        {
            if (m.Audio == null) throw new UserError("소리가 없는 파일입니다.");
            var at = new List<double>(); double from = -1;
            Scan(m, new[] { "-map", "0:" + m.Audio.Index, "-af", "silencedetect=noise=-38dB:d=" + Fmt.N(gap), "-f", "null", "-" }, l =>
            {
                var s = Regex.Match(l, @"silence_start:\s*(-?[\d.]+)"); if (s.Success) from = Math.Max(0, double.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture));
                var e = Regex.Match(l, @"silence_end:\s*([\d.]+)"); if (e.Success && from >= 0) { double to = double.Parse(e.Groups[1].Value, CultureInfo.InvariantCulture); if (from > 0.5 && to < m.Duration - 0.5) at.Add(to - Math.Min(0.3, (to - from) / 2)); from = -1; }   // 다음 곡이 시작하기 바로 앞에서
            }, prog, ct);
            return Points(at, m.Duration, least);
        }
        /// <summary>화면이 확 바뀌는 곳에서 나눔</summary>
        public static List<Part> Scenes(Media m, double least, Action<double> prog, CancellationToken ct)
        {
            if (m.Video == null) throw new UserError("영상이 없는 파일입니다.");
            var at = new List<double>();
            Scan(m, new[] { "-map", "0:" + m.Video.Index, "-vf", "scale=320:-2,select='gt(scene,0.35)',metadata=print", "-an", "-f", "null", "-" }, l => { var t = Regex.Match(l, @"pts_time:([\d.]+)"); if (t.Success) at.Add(double.Parse(t.Groups[1].Value, CultureInfo.InvariantCulture)); }, prog, ct);
            return Points(at, m.Duration, least);
        }
        static List<Part> Points(List<double> at, double length, double least)
        {
            var l = new List<Part> { new Part() };
            foreach (var t in at.OrderBy(x => x)) if (t - l[l.Count - 1].Start >= least && length - t >= Math.Min(least, 1) && l.Count < Max) l.Add(new Part { Start = t });
            return Tidy(l, length);
        }
        static void Scan(Media m, string[] how, Action<string> line, Action<double> prog, CancellationToken ct)
        {
            var err = new StringBuilder();
            int code = Proc.Run(Tools.Path_(Tool.Ffmpeg), new[] { "-nostdin", "-hide_banner", "-nostats", "-v", "info", "-progress", "pipe:1", "-protocol_whitelist", "file", "-i", m.Path }.Concat(how), null,
                l => { if (l.StartsWith("out_time_us=") && double.TryParse(l.Substring(12), NumberStyles.Any, CultureInfo.InvariantCulture, out var us) && m.Duration > 0) prog?.Invoke(Math.Max(0, Math.Min(1, us / 1e6 / m.Duration))); },
                l => { line(l); lock (err) { if (err.Length > 8000) err.Clear(); err.AppendLine(l); } }, ct);
            if (code != 0) throw new UserError("파일을 끝까지 읽지 못했습니다.", err.ToString());
        }

        // ── 나누기 ──
        static readonly string[] Keep = { "mp3", "ogg", "opus", "flac", "wav", "wma", "ac3", "aiff", "mp4", "mkv", "webm", "mov", "avi", "wmv" };
        /// <summary>'원본 형식 그대로' 일 때 만들 형식</summary>
        public static string SameFmt(Media m)
        {
            string e = (Path.GetExtension(m.Path) ?? "").TrimStart('.').ToLowerInvariant(); string a = m.Audio?.Codec ?? "";
            if (m.Video != null) return Keep.Contains(e) && !Fmt.IsAudio(e) ? e : e == "m4v" ? "mp4" : "mkv";
            if (a == "alac") return "alac"; if (a == "aac") return "m4a"; if (a == "mp3") return "mp3"; if (a == "opus") return "opus"; if (a == "vorbis") return "ogg"; if (a == "wmav2") return "wma"; if (a == "ac3") return "ac3";
            return e == "wav" || e == "aiff" ? e : "flac";   // 잃는 것 없는 형식으로
        }
        /// <summary>작업 폴더 안에 조각 파일들을 만듦. 이름: 01 제목</summary>
        public static List<string> Make(Media m, List<Part> parts, Opt o, string work, Fetch.Report rep, Action<string> detail, CancellationToken ct)
        {
            if (parts.Count == 0) throw new UserError("나눌 곳이 없습니다.");
            if (parts.Count > Max) throw new UserError(I18n.F("한 번에 {0}개까지 나눌 수 있습니다.", Max));
            Directory.CreateDirectory(work); string fmt = o.S("fmt", "same"); if (fmt == "same") fmt = SameFmt(m);
            string album = o.S("album"); if (album.Length == 0) album = m.Tag("album"); if (album.Length == 0) album = m.Tag("title"); if (album.Length == 0) album = Path.GetFileNameWithoutExtension(m.Path);
            string who = o.S("artist"); if (who.Length == 0) who = m.Tag("artist");
            var r = new List<string>(); double all = parts.Sum(p => Math.Max(0.1, Math.Min(p.End, m.Duration > 0 ? m.Duration : p.End) - p.Start)), past = 0; int w = Math.Max(2, parts.Count.ToString().Length);
            for (int i = 0; i < parts.Count; i++)
            {
                ct.ThrowIfCancellationRequested(); var p = parts[i]; double len = Math.Max(0.1, Math.Min(p.End, m.Duration > 0 ? m.Duration : p.End) - p.Start); int n = i + 1;
                string title = p.Title.Length > 0 ? p.Title : I18n.F("{0}번째", n);
                var x = o.Copy().Set("fmt", fmt).Set("start", p.Start).Set("end", p.End < (m.Duration > 0 ? m.Duration : double.MaxValue) - 0.01 && p.End < 1e9 ? (object)p.End : null).Set("nochap", true).Set("cutcopy", o.S("fmt", "same") == "same" && !o.B("exact"))
                    .Set("m.title", title).Set("m.track", n + "/" + parts.Count).Set("m.album", album).Set("m.artist", p.Artist.Length > 0 ? p.Artist : who);
                double was = past;
                r.Add(Conv.Make(m, x, work, n.ToString(new string('0', w)) + " " + Files.Safe(title, 100), (f, sp, eta, st) => rep(Math.Min(0.99, (was + Math.Max(0, f) * len) / all), sp, sp < 0 && f >= 0 ? (all - was - f * len) / -sp : -1, I18n.F("{0} / {1} 나누는 중", n, parts.Count)), i == 0 ? detail : null, ct));
                past += len;
            }
            return r;
        }
        public static List<string> Run(string file, Opt o, string work, string target, Fetch.Report rep, Action<string> detail, CancellationToken ct)
        {
            var m = Media.Probe(file, ct); var l = Parse(o.S("list"), m.Duration);
            var r = Make(m, l, o, work, rep, detail, ct); detail?.Invoke(I18n.F("{0}개로 나눔", r.Count));
            return Files.PublishDir(r, Files.Safe(Path.GetFileNameWithoutExtension(file), 100), target);
        }
        /// <summary>목록 파일 (TXT · CUE) 읽기: UTF-8 이 아니면 옛 한글 부호로</summary>
        public static string ReadList(string file)
        {
            if (new FileInfo(file).Length > 2 * 1024 * 1024) throw new UserError("목록 파일이 너무 큽니다.");
            var b = File.ReadAllBytes(file);
            try { using (var s = new StreamReader(new MemoryStream(b), new UTF8Encoding(false, true), true)) return s.ReadToEnd(); } catch (DecoderFallbackException) { }
#if LINUX
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
            return Encoding.GetEncoding(949).GetString(b);
        }
    }

    /// <summary>여러 파일을 차례대로 이어 하나로. 크기 · 소리 설정이 달라도 맞춰서 다시 인코딩하고, 파일마다 챕터를 넣음</summary>
    public static class Join
    {
        public const int Max = 60;
        public static string Run(Opt o, string work, string target, Fetch.Report rep, Action<string> detail, CancellationToken ct)
        {
            var files = (MiniJson.Arr(o.D.TryGetValue("files", out var v) ? v : null) ?? new List<object>()).OfType<string>().ToList();
            if (files.Count < 2) throw new UserError("합칠 파일을 두 개 이상 고르세요."); if (files.Count > Max) throw new UserError(I18n.F("한 번에 {0}개까지 합칠 수 있습니다.", Max));
            foreach (var f in files) if (!File.Exists(f)) throw new UserError(I18n.F("찾을 수 없음: {0}", Path.GetFileName(f)));
            string fmt = o.S("fmt", "mp3"); if (!Fmt.IsCv(fmt) || fmt == "gif") throw new UserError(I18n.F("모르는 형식입니다: {0}", fmt)); bool audio = Fmt.IsAudio(fmt);
            var ms = files.Select(f => Media.Probe(f, ct)).ToList();
            foreach (var m in ms) { if (audio && m.Audio == null) throw new UserError(I18n.F("소리가 없는 파일이 섞여 있습니다: {0}", Path.GetFileName(m.Path))); if (!audio && m.Video == null) throw new UserError(I18n.F("영상이 없는 파일이 섞여 있습니다: {0}", Path.GetFileName(m.Path))); if (m.Duration <= 0) throw new UserError(I18n.F("길이를 알 수 없는 파일이 섞여 있습니다: {0}", Path.GetFileName(m.Path))); }
            double all = ms.Sum(m => m.Duration); string name = Files.Safe(o.S("name").Length > 0 ? o.S("name") : Path.GetFileNameWithoutExtension(files[0]), 120), dst = Path.Combine(work, name + "." + Fmt.Ext(fmt));
            // 챕터 (파일마다 하나)
            string meta = Path.Combine(work, ".chapters.txt"); var sb = new StringBuilder(";FFMETADATA1\ntitle=" + Esc(name) + "\n"); double at = 0;
            foreach (var m in ms) { string t = m.Tag("title"); sb.Append("[CHAPTER]\nTIMEBASE=1/1000\nSTART=" + (long)(at * 1000) + "\nEND=" + (long)((at + m.Duration) * 1000) + "\ntitle=" + Esc(t.Length > 0 ? t : Path.GetFileNameWithoutExtension(m.Path)) + "\n"); at += m.Duration; }
            File.WriteAllText(meta, sb.ToString(), new UTF8Encoding(false)); bool chap = o.B("chapters") && fmt != "wav" && fmt != "aiff" && fmt != "ac3" && fmt != "avi" && fmt != "flac";

            var hw = !audio && o.S("enc", "auto") != "cpu" ? Hw.Available(ct) : new List<string>();
            for (; ; )
            {
                var a = new List<string> { "-nostdin", "-hide_banner", "-y", "-v", "error", "-progress", "pipe:1", "-stats_period", "0.3" }; var g = new StringBuilder(); string enc = null; bool gpu = false; string codec = null;
                foreach (var m in ms) { a.Add("-protocol_whitelist"); a.Add("file"); a.Add("-i"); a.Add(m.Path); }
                a.Add("-f"); a.Add("ffmetadata"); a.Add("-i"); a.Add(meta);
                int rate = o.I("rate") > 0 ? o.I("rate") : Math.Min(fmt == "opus" || fmt == "webm" ? 48000 : 48000, Math.Max(44100, ms.Where(m => m.Audio != null).Select(m => m.Audio.Rate).DefaultIfEmpty(44100).Max())); if (Fmt.Lossless(fmt) && o.I("rate") == 0) rate = ms.Where(m => m.Audio != null).Max(m => m.Audio.Rate);
                bool mono = o.I("ch") == 1 || o.I("ch") == 0 && ms.All(m => m.Audio == null || m.Audio.Ch == 1), sound = audio || ms.Any(m => m.Audio != null); int w = 0, h = 0; double fps = 30;
                if (!audio)
                {
                    var f0 = ms[0].Video; w = f0.W; h = f0.H; if (f0.Rot % 180 != 0) { int x = w; w = h; h = x; } int lim = o.I("height"); if (lim > 0 && Math.Min(w, h) > lim) { double k = (double)lim / Math.Min(w, h); w = (int)(w * k); h = (int)(h * k); } w = Math.Max(2, w / 2 * 2); h = Math.Max(2, h / 2 * 2);
                    fps = o.I("fps") > 0 ? o.I("fps") : Math.Min(60, ms.Max(m => m.Video.Fps) is double d && d > 1 ? d : 30);
                    string want = o.S("codec", "auto"); codec = fmt == "avi" ? "mpeg4" : fmt == "wmv" ? "wmv2" : fmt == "webm" ? (want == "av1" ? "av1" : "vp9") : want == "auto" ? "h264" : want; enc = hw.FirstOrDefault(x => x.StartsWith(codec + "_")); gpu = enc != null;
                    if (enc == null) enc = codec == "h264" ? "libx264" : codec == "hevc" ? "libx265" : codec == "av1" ? "libsvtav1" : codec == "vp9" ? "libvpx-vp9" : codec;
                }
                for (int i = 0; i < ms.Count; i++)
                {
                    var m = ms[i];
                    if (!audio) g.Append("[" + i + ":" + m.Video.Index + "]" + (m.Hdr ? Conv.Tone + "," : "") + "scale=" + w + ":" + h + ":force_original_aspect_ratio=decrease:flags=lanczos,pad=" + w + ":" + h + ":(ow-iw)/2:(oh-ih)/2,setsar=1,fps=" + Fmt.N(fps) + ",format=yuv420p,setpts=PTS-STARTPTS[v" + i + "];");
                    if (sound) g.Append(m.Audio != null ? "[" + i + ":" + m.Audio.Index + "]aresample=" + rate + ",aformat=sample_fmts=" + (Fmt.Lossless(fmt) ? "s32" : "fltp") + ":channel_layouts=" + (mono ? "mono" : "stereo") + ",asetpts=PTS-STARTPTS[a" + i + "];" : "anullsrc=r=" + rate + ":cl=" + (mono ? "mono" : "stereo") + ",atrim=duration=" + Fmt.N(m.Duration) + ",aformat=sample_fmts=fltp[a" + i + "];");
                }
                for (int i = 0; i < ms.Count; i++) g.Append((audio ? "" : "[v" + i + "]") + (sound ? "[a" + i + "]" : ""));
                g.Append("concat=n=" + ms.Count + ":v=" + (audio ? 0 : 1) + ":a=" + (sound ? 1 : 0) + (audio ? "" : "[vx]") + (sound ? "[ax]" : "")); if (!audio) g.Append(";[vx]format=" + (gpu ? "nv12" : "yuv420p") + (enc.EndsWith("_vaapi") ? ",hwupload" : "") + "[vo]"); if (sound) g.Append(";[ax]" + (o.B("loud") ? "loudnorm=I=-14:TP=-1.5:LRA=11,aresample=" + rate : "anull") + (fmt == "flac" ? ",asetnsamples=n=4096:p=0" : "") + "[ao]");
                a.Add("-filter_complex"); a.Add(g.ToString()); if (!audio) { a.InsertRange(0, Hw.Pre(enc)); a.Add("-map"); a.Add("[vo]"); } if (sound) { a.Add("-map"); a.Add("[ao]"); }
                a.AddRange(new[] { "-map_metadata", ms.Count.ToString(), "-map_chapters", chap ? ms.Count.ToString() : "-1" });
                if (!audio) { a.AddRange(new[] { "-c:v", enc }); a.AddRange(Conv.Quality(enc, Math.Max(0, Math.Min(2, o.I("quality", 1))), w, h, fps)); if (codec == "hevc" && fmt != "mkv") a.AddRange(new[] { "-tag:v", "hvc1" }); }
                if (sound)
                {
                    string ac = audio ? Conv.AudioEncoder(fmt, ms.Any(m => Conv.Deep(m.Audio))) : fmt == "webm" ? "libopus" : fmt == "avi" ? "libmp3lame" : fmt == "wmv" ? "wmav2" : "aac"; a.Add("-c:a"); a.Add(ac);
                    if (!audio || !Fmt.Lossless(fmt)) { a.Add("-b:a"); a.Add((o.I("kbps") > 0 ? o.I("kbps") : fmt == "mp3" ? 256 : fmt == "m4a" ? 256 : 192) + "k"); }
                }
                if (fmt == "mp3") a.AddRange(new[] { "-id3v2_version", "3" }); if (fmt == "m4a" || fmt == "alac") a.AddRange(new[] { "-movflags", "+faststart", "-f", "ipod" }); if (fmt == "mp4" || fmt == "mov") a.AddRange(new[] { "-movflags", "+faststart" }); a.AddRange(new[] { "-max_muxing_queue_size", "4096", dst });
#if !LINUX
                if (a.Sum(x => x.Length + 3) > 32000) throw new UserError("파일 이름과 경로가 너무 길어 한 번에 합칠 수 없습니다. 몇 개씩 나눠 합치세요.");
#endif
                detail?.Invoke(I18n.F("{0}개를 하나로", ms.Count) + (gpu ? " · GPU" : "")); var err = new StringBuilder(); double sec = 0;
                int code = Proc.Run(Tools.Path_(Tool.Ffmpeg), a, work, l =>
                {
                    int e = l.IndexOf('='); if (e < 0) return; string k = l.Substring(0, e), val = l.Substring(e + 1).Trim();
                    if (k == "out_time_us" && double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var us)) sec = Math.Max(sec, us / 1e6);
                    else if (k == "speed" && double.TryParse(val.TrimEnd('x'), NumberStyles.Any, CultureInfo.InvariantCulture, out var sp)) rep(Math.Min(0.99, sec / all), -sp, sp > 0.01 ? Math.Max(0, all - sec) / sp : -1, "합치는 중");
                }, l => { lock (err) if (err.Length < 20000) err.AppendLine(l); }, ct, !audio && !gpu && Kit.GetBool("cv.low", true));
                if (code == 0 && File.Exists(dst) && new FileInfo(dst).Length > 0) return Files.Publish(new[] { dst }, name, target)[0];
                if (Regex.IsMatch(err.ToString(), "No space left", RegexOptions.IgnoreCase)) throw new UserError("저장할 드라이브에 남은 공간이 없습니다.", err.ToString());
                if (gpu) { Kit.Log("GPU 로 합치기 실패 → CPU 로 다시 (코드 " + code + ")"); hw = new List<string>(); continue; }
                throw new UserError(I18n.F("합치지 못했습니다 (코드 {0}). 줄을 두 번 누르면 자세한 내용이 나옵니다.", code), err.ToString());
            }
        }
        static string Esc(string s) => Regex.Replace((s ?? "").Replace('\n', ' ').Replace('\r', ' '), @"[=;#\\]", "\\$0");
    }

    /// <summary>파일을 처음부터 끝까지 풀어 보고 깨진 곳 · 잘린 끝이 있는지 알려 줌 (파일은 읽기만)</summary>
    public static class Check
    {
        public static string Run(string file, Fetch.Report rep, CancellationToken ct)
        {
            var m = Media.Probe(file, ct); var bad = new List<string>(); int n = 0; double sec = 0;
            var a = new List<string> { "-nostdin", "-hide_banner", "-v", "error", "-progress", "pipe:1", "-stats_period", "0.3", "-protocol_whitelist", "file", "-i", m.Path }; if (m.Video != null) { a.Add("-map"); a.Add("0:" + m.Video.Index); } foreach (var s in m.Streams.Where(s => s.Type == "audio")) { a.Add("-map"); a.Add("0:" + s.Index); } a.AddRange(new[] { "-f", "null", "-" });
            int code = Proc.Run(Tools.Path_(Tool.Ffmpeg), a, null, l =>
            {
                int e = l.IndexOf('='); if (e < 0) return; string k = l.Substring(0, e), val = l.Substring(e + 1).Trim();
                if (k == "out_time_us" && double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var us)) sec = Math.Max(sec, us / 1e6);
                else if (k == "speed" && double.TryParse(val.TrimEnd('x'), NumberStyles.Any, CultureInfo.InvariantCulture, out var sp)) rep(m.Duration > 0 ? Math.Min(0.99, sec / m.Duration) : -1, -sp, m.Duration > 0 && sp > 0.01 ? Math.Max(0, m.Duration - sec) / sp : -1, "검사하는 중");
            }, l => { lock (bad) { if (l.Trim().Length == 0 || l.Contains("non monotonically increasing dts")) return; n++; if (bad.Count < 40) bad.Add(l); } }, ct, true);
            string detail = string.Join("\n", bad);
            // 길이를 적어 둔 것보다 한참 일찍 끝나면 잘린 파일
            if (m.Duration > 0 && sec > 0 && m.Duration - sec > Math.Max(2, m.Duration * 0.02)) throw new UserError(I18n.F("끝이 잘린 파일입니다. {0} 이어야 하는데 {1} 까지만 있습니다.", Fmt.Clock(m.Duration), Fmt.Clock(sec)), detail);
            if (code != 0) throw new UserError("끝까지 읽지 못하는 망가진 파일입니다.", detail);
            if (n > 0) throw new UserError(I18n.F("깨진 곳이 있습니다 (알린 것 {0}번). 재생하다 튀거나 멈출 수 있습니다.", n), detail);
            return I18n.F("멀쩡합니다 · {0}", m.Describe());
        }
    }
}
