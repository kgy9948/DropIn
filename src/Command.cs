// 명령줄 (Windows · 리눅스 같은 코드)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NowKit;

namespace DNCNow
{
    static partial class Program
    {
        /// <summary>DropIn 의 명령. 모르는 명령이면 null</summary>
        static int? Command(string cmd, List<string> a, CancellationToken ct)
        {
            switch (cmd)
            {
                case "get": case "download": return Get(a, ct);
                case "convert": case "cv": return ConvertCmd(a, ct);
                case "split": return SplitCmd(a, ct);
                case "join": return JoinCmd(a, ct);
                case "check": return CheckCmd(a, ct);
                case "info": return InfoCmd(a, ct);
                case "tools": return ToolsCmd(a, ct);
                case "formats":
                    Cli.Out(I18n.T("받기 · 영상") + ": " + string.Join(" ", Fmt.DlVideo.Select(x => x.id))); Cli.Out(I18n.T("받기 · 음원") + ": " + string.Join(" ", Fmt.DlAudio.Select(x => x.id)));
                    Cli.Out(I18n.T("변환 · 영상") + ": " + string.Join(" ", Fmt.CvVideo.Select(x => x.id))); Cli.Out(I18n.T("변환 · 음원") + ": " + string.Join(" ", Fmt.CvAudio.Select(x => x.id))); return 0;
                case "notices": Console.WriteLine(Notices()); return 0;
            }
            return null;
        }
        static void Help()
        {
            Cli.Out("DropIn " + Kit.Version + " — " + (I18n.En ? Kit.Meta.DescEn : Kit.Meta.DescKo));
            foreach (var (u, d) in new[] {
                ("dropin get <링크>... [-f mp4|mkv|webm|orig] [--res 1080] [-o 폴더] [--playlist]", "영상 받기"),
                ("dropin get <링크>... -a mp3|m4a|ogg|opus|flac|wav [-b 320] [-o 폴더]", "음원 받기"),
                ("   … [--split | --split-only] [--name \"{날짜} {제목}\"]", "받은 뒤 챕터마다 나누기 · 파일 이름 규칙"),
                ("dropin convert <파일>... -f mp3|mp4|wav|ogg|… [-b 192] [--res 720] [--from 0:10] [--to 1:20] [-o 폴더]", "변환 (원본은 그대로)"),
                ("dropin split <파일> [--list 목록.txt|목록.cue | --silence 초 | --every 분] [-f mp3] [-o 폴더]", "긴 파일을 나눠 담기 (아무것도 안 주면 파일 안의 챕터대로)"),
                ("dropin join <파일>... -f mp3|mp4|… [--name 이름] [-o 폴더]", "차례대로 이어 하나로 (파일마다 챕터)"),
                ("dropin check <파일>...", "깨진 곳 · 잘린 끝이 있는지 검사"),
                ("dropin info <링크> [--json]", "제목 · 길이 · 받을 수 있는 형식"),
                ("dropin tools [install|update]", "도구 상태 · 받기 · 업데이트"),
                ("dropin formats", "쓸 수 있는 형식") }) { Cli.Out("  " + I18n.T(u)); Cli.Out("      " + I18n.T(d)); }
            Cli.Out("내가 만들었거나, 받아도 된다고 허락받은 콘텐츠만 받으세요. 저작권 보호(DRM)가 걸린 것은 받지 않습니다.");
        }
        static Fetch.Report Rep(string name) => (f, sp, eta, st) => Cli.Progress(I18n.T(st) + (f >= 0 ? " " + (f * 100).ToString("0") + "%" : "") + (sp > 0 ? " " + Kit.Size(sp) + "/s" : "") + "  " + name);

        static int Get(List<string> a, CancellationToken ct)
        {
            var o = Opt.Download();
            string af = Cli.Opt(a, "-a"), vf = Cli.Opt(a, "-f"), q = Cli.Opt(a, "--res"), kb = Cli.Opt(a, "-b"), dir = Cli.Opt(a, "-o");
            bool pl = Cli.Flag(a, "--playlist");
            if (af != null) { if (!Fmt.DlAudio.Any(x => x.id == af)) throw new UserError(I18n.F("모르는 형식입니다: {0}", af)); o.Set("audio", true).Set("afmt", af); }
            else { o.Set("audio", false); if (vf != null) { if (!Fmt.DlVideo.Any(x => x.id == vf)) throw new UserError(I18n.F("모르는 형식입니다: {0}", vf)); o.Set("vfmt", vf); } }
            if (q != null) o.Set("height", int.Parse(q.TrimEnd('p'))); if (kb != null) o.Set("kbps", int.Parse(kb.TrimEnd('k')));
            bool only = Cli.Flag(a, "--split-only"); if (Cli.Flag(a, "--split") || only) o.Set("split", true).Set("splitonly", only);
            string rule = Cli.Opt(a, "--name"); if (rule != null) { if (Names.Bad(rule) is string why) throw new UserError(why); o.Set("rule", rule); }
            o.Set("dir", dir != null ? Path.GetFullPath(dir) : Environment.CurrentDirectory);
            var urls = a.SelectMany(Fetch.Urls).ToList();
            if (urls.Count == 0) throw new UserError("올바른 링크가 아닙니다. https:// 로 시작하는 주소를 붙여 넣으세요.");
            Tools.Need(Tool.YtDlp, Tool.Ffmpeg);
            int bad = 0; var res = new List<object>();
            var todo = new Queue<Job>(urls.Select(u => new Job { Source = u, Opt = o.Copy() }));
            while (todo.Count > 0)
            {
                var j = todo.Dequeue(); string work = Files.Work(j.Target, j.Id);
                try
                {
                    var inf = Fetch.Read(j.Source, pl && !j.Opt.B("single"), work, ct);
                    if (inf.IsPlaylist && inf.Entries != null)
                    {
                        if (!pl && inf.Entries.Count > 1) throw new UserError(I18n.F("재생목록입니다 ({0}개). 모두 받으려면 --playlist 를 붙이세요.", inf.Entries.Count));
                        foreach (var e in inf.Entries) todo.Enqueue(new Job { Source = e.Url, Opt = o.Copy().Set("single", true).Set("pltitle", inf.Entries.Count > 1 ? inf.Title : null).Set("plindex", inf.Entries.Count > 1 ? (object)(double)e.Index : null) });
                        continue;
                    }
                    if (inf.IsPlaylist) j.Opt.Set("multi", true).Set("pltitle", inf.Title);
                    var outs = Fetch.Download(j.Opt, inf, j.Source, work, j.Target, Rep(inf.Title), null, ct);
                    Cli.ProgressEnd(); res.AddRange(outs); if (!Cli.Json) foreach (var f in outs) Console.WriteLine("→ " + f);
                }
                catch (UserError ex) when (todo.Count > 0 || bad > 0) { bad++; Cli.ProgressEnd(); Cli.Err("! " + I18n.T(ex.Message)); }
                finally { Files.Drop(work); }
            }
            if (Cli.Json) Cli.JsonOut(res);
            return bad > 0 ? 3 : 0;
        }
        static int ConvertCmd(List<string> a, CancellationToken ct)
        {
            string f = Cli.Opt(a, "-f"), kb = Cli.Opt(a, "-b"), q = Cli.Opt(a, "--res"), dir = Cli.Opt(a, "-o"), from = Cli.Opt(a, "--from"), to = Cli.Opt(a, "--to"), codec = Cli.Opt(a, "--codec"), mb = Cli.Opt(a, "--mb");
            bool cpu = Cli.Flag(a, "--cpu"), re = Cli.Flag(a, "--reencode"), loud = Cli.Flag(a, "--loud");
            if (f == null || a.Count == 0) throw new UserError("변환할 파일과 형식을 주세요. 예: dropin convert 노래.flac -f mp3");
            if (!Fmt.IsCv(f)) throw new UserError(I18n.F("모르는 형식입니다: {0}", f));
            var o = new Opt().Set("fmt", f).Set("quality", 1).Set("copy", !re).Set("codec", codec ?? "auto").Set("enc", cpu ? "cpu" : "auto").Set("dir", dir != null ? Path.GetFullPath(dir) : "");
            if (kb != null) o.Set("kbps", int.Parse(kb.TrimEnd('k'))); if (q != null) o.Set("height", int.Parse(q.TrimEnd('p')));
            if (from != null) o.Set("start", Fmt.Time(from)); if (to != null) o.Set("end", Fmt.Time(to)); if (loud) o.Set("loud", true); if (mb != null) o.Set("targetmb", int.Parse(mb));
            Tools.Need(Tool.Ffmpeg);
            int bad = 0; var res = new List<object>();
            foreach (var x in a)
            {
                var j = new Job { Convert = true, Source = Path.GetFullPath(x), Opt = o }; string work = null, note = "";
                try
                {
                    if (!File.Exists(j.Source)) throw new UserError(I18n.F("찾을 수 없음: {0}", x));
                    work = Files.Work(j.Target, j.Id);
                    var r = Conv.Run(j.Source, o, work, j.Target, Rep(Path.GetFileName(x)), d => note = d, ct);
                    Cli.ProgressEnd(); res.Add(r); if (!Cli.Json) Console.WriteLine("→ " + r + "  [" + note + "]");
                }
                catch (UserError ex) { bad++; Cli.ProgressEnd(); Cli.Err("! " + I18n.T(ex.Message)); if (!string.IsNullOrEmpty(ex.Detail)) Console.Error.WriteLine("  " + ex.Detail.Trim()); }
                finally { Files.Drop(work); }
            }
            if (Cli.Json) Cli.JsonOut(res);
            return bad > 0 ? 3 : 0;
        }
        static Opt Out_(List<string> a, string def)
        {
            string f = Cli.Opt(a, "-f") ?? def, kb = Cli.Opt(a, "-b"), dir = Cli.Opt(a, "-o"); if (f == null || f != "same" && (!Fmt.IsCv(f) || f == "gif")) throw new UserError(I18n.F("모르는 형식입니다: {0}", f ?? "-"));
            var o = new Opt().Set("fmt", f).Set("quality", 1).Set("copy", true).Set("codec", "auto").Set("enc", Cli.Flag(a, "--cpu") ? "cpu" : "auto").Set("dir", dir != null ? Path.GetFullPath(dir) : ""); if (kb != null) o.Set("kbps", int.Parse(kb.TrimEnd('k'))); return o;
        }
        static double Number(string s, double min, double max) => double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) && d >= min && d <= max ? d : throw new UserError(I18n.F("{0} 부터 {1} 까지의 숫자를 주세요.", min, max));
        static int SplitCmd(List<string> a, CancellationToken ct)
        {
            string list = Cli.Opt(a, "--list"), sil = Cli.Opt(a, "--silence"), ev = Cli.Opt(a, "--every"); bool show = Cli.Flag(a, "--show"); var o = Out_(a, "same").Set("do", "split");
            if (a.Count != 1) throw new UserError("나눌 파일 하나를 주세요. 예: dropin split 공연.m4a --list 곡목록.txt");
            Tools.Need(Tool.Ffmpeg); var j = new Job { Convert = true, Source = Path.GetFullPath(a[0]), Opt = o }; string work = null;
            try
            {
                var m = Media.Probe(j.Source, ct);
                string t = list != null ? Cut.ReadList(list) : Cut.Text(sil != null ? Cut.Silence(m, Number(sil, 0.2, 60), 20, null, ct) : ev != null ? Cut.Even(m.Duration, Number(ev, 0.1, 1000) * 60) : Cut.Tidy(m.Chapters, m.Duration));
                var l = Cut.Parse(t, m.Duration); if (l.Count == 0) throw new UserError("나눌 곳이 없습니다.");
                if (show) { if (Cli.Json) Cli.JsonOut(l.Select(p => (object)new Dictionary<string, object> { ["title"] = p.Title, ["start"] = p.Start, ["end"] = p.End }).ToList()); else Console.WriteLine(Cut.Text(l)); return 0; }
                work = Files.Work(j.Target, j.Id); var r = Cut.Run(j.Source, o.Set("list", t), work, j.Target, Rep(Path.GetFileName(a[0])), null, ct); Cli.ProgressEnd();
                if (Cli.Json) Cli.JsonOut(r.Cast<object>().ToList()); else foreach (var f in r) Console.WriteLine("→ " + f); return 0;
            }
            finally { Files.Drop(work); }
        }
        static int JoinCmd(List<string> a, CancellationToken ct)
        {
            string name = Cli.Opt(a, "--name"); var o = Out_(a, null).Set("do", "join").Set("chapters", !Cli.Flag(a, "--no-chapters")).Set("name", name ?? ""); if (a.Count < 2) throw new UserError("합칠 파일을 두 개 이상 고르세요.");
            Tools.Need(Tool.Ffmpeg); var l = a.Select(Path.GetFullPath).ToList(); o.Set("files", l.Cast<object>().ToList()); var j = new Job { Convert = true, Source = l[0], Opt = o }; string work = Files.Work(j.Target, j.Id);
            try { var r = Join.Run(o, work, j.Target, Rep(Path.GetFileName(l[0])), null, ct); Cli.ProgressEnd(); if (Cli.Json) Cli.JsonOut(r); else Console.WriteLine("→ " + r); return 0; } finally { Files.Drop(work); }
        }
        static int CheckCmd(List<string> a, CancellationToken ct)
        {
            if (a.Count == 0) throw new UserError("검사할 파일을 주세요."); Tools.Need(Tool.Ffmpeg); int bad = 0; var res = new List<object>();
            foreach (var x in a)
            {
                string say; bool ok = true; try { say = Check.Run(Path.GetFullPath(x), Rep(Path.GetFileName(x)), ct); } catch (UserError ex) { ok = false; bad++; say = I18n.T(ex.Message); }
                Cli.ProgressEnd(); if (Cli.Json) res.Add(new Dictionary<string, object> { ["file"] = x, ["ok"] = ok, ["result"] = say }); else Console.WriteLine((ok ? "○ " : "✕ ") + x + "  —  " + say);
            }
            if (Cli.Json) Cli.JsonOut(res); return bad > 0 ? 3 : 0;
        }
        static int InfoCmd(List<string> a, CancellationToken ct)
        {
            if (a.Count != 1) throw new UserError("링크 하나를 주세요.");
            string work = Files.Work(Path.GetTempPath(), Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                var i = Fetch.Read(a[0], false, work, ct);
                if (Cli.Json) { Console.WriteLine(i.Json); return 0; }
                Console.WriteLine(i.Title); Console.WriteLine(i.Site + " · " + i.Who + " · " + Fmt.Clock(i.Duration));
                if (i.IsPlaylist) { foreach (var e in i.Entries ?? new List<Entry>()) Console.WriteLine("  " + e.Index + ". " + e.Title); return 0; }
                Cli.Table(new[] { "ID", "형식", "화질", "코덱", "크기" }, i.Formats.Select(f => (IList<string>)new[] { MiniJson.Str(f, "format_id"), MiniJson.Str(f, "ext"), MiniJson.Num(f, 0, "height") > 0 ? MiniJson.Num(f, 0, "height") + "p" : "-", Fetch.Codec(MiniJson.Str(f, "vcodec")) + " " + Fetch.Codec(MiniJson.Str(f, "acodec")), MiniJson.Num(f, 0, "filesize") > 0 ? Kit.Size(MiniJson.Num(f, 0, "filesize")) : "" }));
                return 0;
            }
            finally { Files.Drop(work); }
        }
#if LINUX
        static string Why(Tool t) => Tools.Unused(t) is { } u ? " — " + I18n.F("시스템의 {0} 은 쓰지 않습니다 — {1}", u.path + " " + u.ver, I18n.T(u.why)) : "";
#else
        static string Why(Tool t) => "";
#endif
        static int ToolsCmd(List<string> a, CancellationToken ct)
        {
            string s = a.Count > 0 ? a[0].ToLowerInvariant() : "status";
            if (s == "install" || s == "update")
            {
                var ts = s == "install" ? Tools.Missing : new List<Tool>();
                if (s == "update") { Tools.Check(ct).GetAwaiter().GetResult(); ts = Tools.All.Where(t => Tools.NewVersion(t) != null || !Tools.Have(t)).ToList(); }
                foreach (var t in ts) { Tools.Install(t, (f, m) => Cli.Progress(m), ct).GetAwaiter().GetResult(); Cli.ProgressEnd(); }
            }
            foreach (var t in Tools.All) Cli.Out(Tools.Name(t) + ": " + (Tools.Managed(t) ? Tools.Version(t) : Tools.Path_(t) != null ? I18n.T("PC 에 있는 것") + " (" + Tools.Path_(t) + ")" : I18n.T("없음") + Why(t)));
            return Tools.Missing.Count > 0 ? 1 : 0;
        }
    }
}
