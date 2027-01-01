// 나눠 담기 · 하나로 합치기 · 검사 · 자주 쓰는 설정 · 이름 규칙 (Windows 판의 MainForm.Cut.cs 와 같은 일)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using NowKit;
using NowKit.UI;
using Pick = NowKit.UI.Files;
using Lab = DNCNow.Labs;

namespace DNCNow
{
    sealed partial class MainWindow
    {
        /// <summary>줄의 영상 · 음원 파일 (받은 것 · 변환한 것 · 변환하려고 넣은 것). 없으면 null</summary>
        static string Media_(Job j) { var f = j.Outputs.FirstOrDefault(x => Fmt.MediaExt.Contains(Path.GetExtension(x)) && File.Exists(x)); return f != null && j.Do != "split" ? f : j.Convert && File.Exists(j.Source) ? j.Source : null; }
        async Task CheckFiles(List<string> fs)
        {
            if (!await Ready(Tool.Ffmpeg)) return; Jobs.Add(fs.Select(f => new Job { Convert = true, Source = f, Title = Path.GetFileName(f), Opt = new Opt().Set("do", "check") }).ToList()); if (Page != "convert") ShowPage("convert");
        }

        // ── 나눠 담기 ──
        async Task SplitFile(string file)
        {
            if (!await Ready(Tool.Ffmpeg)) return; Media m = null; if (!await Dialogs.Progress(this, "나눠 담기", (p, ct) => Task.Run(() => { p(-1, "파일 읽는 중…"); m = Media.Probe(file, ct); }, ct)) || m == null) return;
            await SplitDialog(file, m, m.Chapters.Count > 1 ? Cut.Text(Cut.Tidy(m.Chapters, m.Duration)) : "");
        }
        static readonly string[] SplitAudio = { "same", "mp3", "m4a", "flac", "ogg", "opus", "wav" }, SplitVideo = { "same", "mp4", "mkv", "mp3", "m4a" };
        static string FmtName(string k) => k == "same" ? "원본 형식 그대로" : Fmt.CvAudio.Concat(Fmt.CvVideo).First(z => z.id == k).name;
        async Task SplitDialog(string file, Media m, string text)
        {
            string fmt = "same"; bool exact = false; var list = new TInput(620, null, text, 9) { TextWrapping = Avalonia.Media.TextWrapping.NoWrap }; var say = L.Text("", true);
            void Look() { var l = Cut.Parse(list.Text, m.Duration); say.Text = l.Count == 0 ? I18n.T("아직 나눌 곳이 없습니다. 위에 적거나 아래에서 찾아보세요.") : I18n.F("{0}개를 만듭니다 · 가장 짧은 것 {1} · 가장 긴 것 {2}", l.Count, Fmt.Clock(l.Min(p => p.End - p.Start)), Fmt.Clock(l.Max(p => p.End - p.Start))); say.Foreground = l.Count == 0 || l.Count > Cut.Max ? T.Warn : T.SubText; }
            list.TextChanged += (s, e) => Look(); Look();
            int r = await Dialogs.Custom(this, "나눠 담기", "나눌 곳을 한 줄에 하나씩 '0:00 제목' 처럼 적습니다. 영상 설명에 있는 곡 목록을 그대로 붙여 넣어도 됩니다. '#' 으로 시작하는 줄은 만들지 않습니다.", new[] { "나누기", "취소" }, b =>
            {
                async Task Find(string title, Func<Action<double>, CancellationToken, List<Part>> f)
                {
                    List<Part> l = null; if (!await Dialogs.Progress(b, title, (p, ct) => Task.Run(() => { p(-1, "찾는 중…"); l = f(x => p(x, null), ct); }, ct)) || l == null) return; if (l.Count < 2) await Dialogs.Info(b, "나눌 곳을 찾지 못했습니다."); else list.Text = Cut.Text(l);
                }
                var head = L.Bold(""); head.Text = Path.GetFileName(file) + "  ·  " + m.Describe(); var bs = new List<Control>(); if (m.Chapters.Count > 1) bs.Add(new TButton("파일 안의 챕터", BtnKind.Normal, "list", () => list.Text = Cut.Text(Cut.Tidy(m.Chapters, m.Duration))));
                bs.Add(new TButton("목록 파일…", BtnKind.Normal, "file", async () => { if (await Pick.Open(this, "곡 목록 파일을 고르세요", false, null, ("TXT · CUE", new[] { "*.txt", "*.cue", "*.TXT", "*.CUE" })) is { Length: > 0 } p) try { list.Text = Cut.ReadList(p[0]).Replace("\r\n", "\n"); } catch (Exception ex) when (ex is UserError or IOException or UnauthorizedAccessException) { await Dialogs.Error(b, ex.Message); } }));
                if (m.Audio != null) bs.Add(new TButton("조용한 곳 찾기", BtnKind.Normal, "music", () => _ = Find("조용한 곳 찾기", (p, ct) => Cut.Silence(m, 1.2, 20, p, ct))));
                bs.Add(new TButton("같은 길이로…", BtnKind.Normal, "clock", async () => { var x = await Dialogs.Input(b, "몇 분마다 나눌까요?", "10", "같은 길이로"); if (x == null) return; if (!double.TryParse(x.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var n) || n < 0.1 || n > 1000) { await Dialogs.Info(b, "숫자로 적어 주세요. 예: 10"); return; } list.Text = Cut.Text(Cut.Even(m.Duration, n * 60)); }));
                if (Lab.On("scenes") && m.Video != null) bs.Add(new TButton("장면 찾기", BtnKind.Normal, "video", () => _ = Find("장면 찾기", (p, ct) => Cut.Scenes(m, 5, p, ct))));
                var fs = m.Video != null ? SplitVideo : SplitAudio; var fc = new TCombo(240, fs.Select(k => (object)FmtName(k)).ToArray()) { SelectedIndex = 0 }; TCheck ex1 = null; if (m.Video != null) { ex1 = new TCheck("적은 시간에 꼭 맞게 (영상을 다시 인코딩해서 느림)"); ex1.CheckedChanged += (s, e) => exact = ex1.Checked; }
                fc.SelectedIndexChanged += (s, e) => { if (fc.SelectedIndex < 0) return; fmt = fs[fc.SelectedIndex]; if (ex1 != null) ex1.IsEnabled = fmt == "same"; };
                foreach (var x in new Control[] { head, list, say, L.Row(bs.ToArray()), L.Row(Lbl("만들 형식"), fc), ex1, ex1 == null ? null : L.Text("끄면 화질 그대로 빠르게 자르고, 시작이 적은 시간보다 몇 초 이를 수 있습니다.", true) }) if (x != null) b.Body.Children.Add(x);
                b.FirstFocus = list; b.CanClose = x => { if (x != 0) return true; int n = Cut.Parse(list.Text, m.Duration).Count; if (n == 0) { _ = Dialogs.Info(b, "나눌 곳이 없습니다."); return false; } if (n > Cut.Max) { _ = Dialogs.Info(b, I18n.F("한 번에 {0}개까지 나눌 수 있습니다.", Cut.Max)); return false; } return true; };
            }, 700);
            if (r != 0) return; Jobs.Add(new[] { new Job { Convert = true, Source = file, Title = Path.GetFileName(file), Opt = Opt.Convert().Set("do", "split").Set("list", list.Text ?? "").Set("fmt", fmt).Set("exact", exact).Set("copy", true).Set("codec", "auto").Set("height", 0).Set("fps", 0).Set("targetmb", null).Set("kbps", 0) } }); if (Page != "convert") ShowPage("convert");
        }

        // ── 하나로 합치기 ──
        async Task JoinFiles(List<string> files)
        {
            if (!Shot.On && !await Ready(Tool.Ffmpeg)) return; if (files.Count > Join.Max) { await Dialogs.Info(this, I18n.F("한 번에 {0}개까지 합칠 수 있습니다.", Join.Max)); return; }
            var l = files.ToList(); string fmt = Kit.GetBool("cv.video", false) ? Kit.Get("cv.vfmt", "mp4") : Kit.Get("cv.afmt", "mp3"); if (fmt == "gif") fmt = "mp4"; var list = new TList { Sortable = false, Height = 220 }; list.Col("차례", 60).Col("파일", 460); list.SetRowHeight(30);
            void Fill_(int at) { list.SetRows(l.Select((f, i) => new TRow(f, (i + 1).ToString(), I18n.Keep(Path.GetFileName(f))))); if (at >= 0 && at < list.Rows.Count) list.SelectedRow = list.Rows[at]; }
            void Go(int d) { int i = list.SelectedRow == null ? -1 : list.Rows.ToList().IndexOf(list.SelectedRow); if (i < 0 || i + d < 0 || i + d >= l.Count) return; var x = l[i]; l.RemoveAt(i); l.Insert(i + d, x); Fill_(i + d); }
            list.AddHandler(KeyDownEvent, (s, e) => { if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.Alt) { e.Handled = true; Go(e.Key == Key.Up ? -1 : 1); } }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            var name = new TInput(300, null, Path.GetFileNameWithoutExtension(l[0])); var ks = Fmt.CvAudio.Concat(Fmt.CvVideo.Where(x => x.id != "gif")).ToList(); var fc = new TCombo(190, ks.Select(k => (object)k.name).ToArray()) { SelectedIndex = Math.Max(0, ks.FindIndex(k => k.id == fmt)) }; fc.SelectedIndexChanged += (s, e) => { if (fc.SelectedIndex >= 0) fmt = ks[fc.SelectedIndex].id; }; var chap = new TCheck("파일마다 챕터 넣기 (WAV · FLAC · AVI 에는 넣을 수 없음)") { Checked = true };
            int r = await Dialogs.Custom(this, "하나로 합치기", "위에서부터 차례대로 잇습니다. 크기나 소리 설정이 다르면 첫 파일에 맞춥니다. 원본은 그대로 있습니다.", new[] { "합치기", "취소" }, b => { foreach (var x in new Control[] { list, L.Row(new TButton("위로", BtnKind.Normal, "up", () => Go(-1)), new TButton("아래로", BtnKind.Normal, "down", () => Go(1))), L.Row(Lbl("새 이름"), name), L.Row(Lbl("만들 형식"), fc), chap }) b.Body.Children.Add(x); Fill_(0); }, 620);
            if (r != 0) return; string n = (name.Text ?? "").Trim(); var o = Opt.Convert().Set("do", "join").Set("fmt", fmt).Set("chapters", chap.Checked).Set("name", n).Set("files", l.Cast<object>().ToList()).Set("targetmb", null);
            Jobs.Add(new[] { new Job { Convert = true, Source = l[0], Title = n.Length > 0 ? n : Path.GetFileName(l[0]), Opt = o } }); if (Page != "convert") ShowPage("convert");
        }

        // ── 자주 쓰는 설정 ──
        TButton PresetButton(bool conv)
        {
            TButton bt = null; bt = new TButton("자주 쓰는 설정", BtnKind.Normal, "star", () =>
            {
                var m = new List<(string, string, Action)>(); var all = Presets.List(conv); var mine = all.Where(p => p.Mine).ToList(); foreach (var p in all.Where(p => !p.Mine)) m.Add((p.Name, null, () => { Presets.Use(p); RefreshPage(); })); if (mine.Count > 0) m.Add((null, null, null)); foreach (var p in mine) m.Add((I18n.Keep(p.Name), null, () => { Presets.Use(p); RefreshPage(); })); m.Add((null, null, null));
                m.Add(("지금 설정 저장…", "save", async () => { var n = await Dialogs.Input(this, "이 설정의 이름을 적어 주세요.", "", "지금 설정 저장"); if (!string.IsNullOrWhiteSpace(n)) Presets.Save(conv, n); })); if (mine.Count > 0) m.Add(("저장한 설정 지우기…", "trash", async () => { int i = await Dialogs.Pick(this, "지울 설정을 고르세요.", mine.Select(p => I18n.Keep(p.Name)).ToList(), 0, "저장한 설정 지우기"); if (i >= 0) Presets.Delete(conv, mine[i].Name); })); Menus.Show(bt, m.ToArray());
            }); return bt;
        }

        // ── 이름 규칙 ──
        static Control RuleBox()
        {
            var say = L.Text("", true); var inp = new TInput(500, null, Kit.Get("dl.rule", I18n.En ? "{title}" : Names.Default)); void Look() { var bad = Names.Bad(inp.Text ?? ""); say.Text = bad != null ? I18n.T(bad) : I18n.T("보기") + ": " + Names.Sample(inp.Text); say.Foreground = bad != null ? T.Warn : T.SubText; } inp.TextChanged += (s, e) => { Kit.Set("dl.rule", (inp.Text ?? "").Trim()); Look(); }; Look();
            var chips = Names.Tokens.Select(t => { string k = "{" + (I18n.En ? t.en : t.ko) + "}"; return (Control)new TButton(I18n.Keep(k), BtnKind.Normal, null, () => { int i = Math.Min(inp.CaretIndex, (inp.Text ?? "").Length); inp.Text = (inp.Text ?? "").Insert(i, k); inp.CaretIndex = i + k.Length; inp.Focus(); }); }).ToArray();
            return new StackPanel { Spacing = 6, IsVisible = Kit.Get("dl.name") == Names.Own, Children = { inp, L.Row(chips), L.Text("'/' 를 넣으면 그 앞은 폴더가 됩니다. 예: {올린 사람}/{날짜} {제목}", true), say } };
        }
    }
}
