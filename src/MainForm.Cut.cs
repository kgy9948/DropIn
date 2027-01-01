// 나눠 담기 · 하나로 합치기 · 검사 · 자주 쓰는 설정 · 이름 규칙의 창
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace DNCNow
{
    partial class MainForm
    {
        /// <summary>줄의 영상 · 음원 파일 (받은 것 · 변환한 것 · 변환하려고 넣은 것). 없으면 null</summary>
        static string Media_(Job j)
        {
            var f = j.Outputs.FirstOrDefault(x => Fmt.MediaExt.Contains(Path.GetExtension(x)) && File.Exists(x)); if (f != null && j.Do != "split") return f;
            return j.Convert && File.Exists(j.Source) ? j.Source : null;
        }
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        /// <summary>여러 줄 칸: 어두운 테마면 스크롤 막대도 어둡게</summary>
        static TextBox Area(TextBox x) { x.HandleCreated += (s, e) => SetWindowTheme(x.Handle, T.Cur.Dark ? "DarkMode_Explorer" : "Explorer", null); return x; }
        static Control Gap(Control c) { c.Margin = new Padding(c.Margin.Left, T.Dpi(8), c.Margin.Right, 0); return c; }
        void CheckFiles(List<string> fs)
        {
            if (!Ready(Tool.Ffmpeg)) return;
            Jobs.Add(fs.Select(f => new Job { Convert = true, Source = f, Title = Path.GetFileName(f), Opt = new Opt().Set("do", "check") }).ToList());
            if (Page != "convert") ShowPage("convert");
        }

        // ── 나눠 담기 ──
        void SplitFile(string file)
        {
            if (!Ready(Tool.Ffmpeg)) return; Media m = null;
            if (!Dialogs.Progress(this, "나눠 담기", (p, ct) => Task.Run(() => { p(-1, "파일 읽는 중…"); m = Media.Probe(file, ct); }, ct)) || m == null) return;
            SplitDialog(file, m, m.Chapters.Count > 1 ? Cut.Text(Cut.Tidy(m.Chapters, m.Duration)) : "");
        }
        static readonly string[] SplitAudio = { "same", "mp3", "m4a", "flac", "ogg", "opus", "wav" }, SplitVideo = { "same", "mp4", "mkv", "mp3", "m4a" };
        void SplitDialog(string file, Media m, string text)
        {
            TextBox list = null; var t = T.Cur; string fmt = "same"; bool exact = false;
            int r = Dialogs.Custom(this, "나눠 담기", "나눌 곳을 한 줄에 하나씩 '0:00 제목' 처럼 적습니다. 영상 설명에 있는 곡 목록을 그대로 붙여 넣어도 됩니다. '#' 으로 시작하는 줄은 만들지 않습니다.", new[] { "나누기", "취소" }, b =>
            {
                b.Body.Controls.Add(new Label { Text = I18n.Exactly(Path.GetFileName(file)) + "  ·  " + m.Describe(), AutoSize = true, Font = t.Bold, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(8)) });
                list = Area(new TextBox { Multiline = true, AcceptsReturn = true, WordWrap = false, ScrollBars = ScrollBars.Both, BorderStyle = BorderStyle.FixedSingle, BackColor = t.Input, ForeColor = t.InputText, Font = t.Font, Width = T.Dpi(620), Height = T.Dpi(230), MaxLength = 200000, Text = text.Replace("\n", "\r\n"), Name = "parts" });
                var say = new Label { AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(6)), Name = "say" };
                Action look = () =>
                {
                    var l = Cut.Parse(list.Text, m.Duration);
                    say.Text = l.Count == 0 ? I18n.T("아직 나눌 곳이 없습니다. 위에 적거나 아래에서 찾아보세요.") : I18n.F("{0}개를 만듭니다 · 가장 짧은 것 {1} · 가장 긴 것 {2}", l.Count, Fmt.Clock(l.Min(p => p.End - p.Start)), Fmt.Clock(l.Max(p => p.End - p.Start)));
                    say.ForeColor = l.Count == 0 || l.Count > Cut.Max ? t.Warn : t.SubText;
                };
                list.TextChanged += (s, e) => look();
                Action<string, Func<Action<double>, System.Threading.CancellationToken, List<Part>>> find = (title, f) =>
                {
                    List<Part> l = null; if (!Dialogs.Progress(b, title, (p, ct) => Task.Run(() => { p(-1, "찾는 중…"); l = f(x => p(x, null), ct); }, ct)) || l == null) return;
                    if (l.Count < 2) Dialogs.Info(b, "나눌 곳을 찾지 못했습니다."); else list.Text = Cut.Text(l).Replace("\n", "\r\n");
                };
                var bs = new List<Control>();
                if (m.Chapters.Count > 1) { var c = new TButton("파일 안의 챕터", BtnKind.Normal, "\uE8FD"); c.Click += (s, e) => list.Text = Cut.Text(Cut.Tidy(m.Chapters, m.Duration)).Replace("\n", "\r\n"); bs.Add(c); }
                var fl = new TButton("목록 파일…", BtnKind.Normal, "\uE8E5"); fl.Click += (s, e) => { using (var d = new OpenFileDialog { Filter = "TXT · CUE|*.txt;*.cue", Title = I18n.T("곡 목록 파일을 고르세요") }) if (d.ShowDialog(b) == DialogResult.OK) try { list.Text = Cut.ReadList(d.FileName).Replace("\r\n", "\n").Replace("\n", "\r\n"); } catch (Exception ex) { Dialogs.Error(b, ex.Message); } }; bs.Add(fl);
                if (m.Audio != null) { var q = new TButton("조용한 곳 찾기", BtnKind.Normal, "\uE74F"); q.Click += (s, e) => find("조용한 곳 찾기", (p, ct) => Cut.Silence(m, 1.2, 20, p, ct)); bs.Add(q); }
                var ev = new TButton("같은 길이로…", BtnKind.Normal, "\uE916"); ev.Click += (s, e) => { var x = Dialogs.Input(b, "몇 분마다 나눌까요?", "10", "같은 길이로"); if (x == null) return; if (!double.TryParse(x.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var n) || n < 0.1 || n > 1000) { Dialogs.Info(b, "숫자로 적어 주세요. 예: 10"); return; } list.Text = Cut.Text(Cut.Even(m.Duration, n * 60)).Replace("\n", "\r\n"); }; bs.Add(ev);
                if (Labs.On("scenes") && m.Video != null) { var sc = new TButton("장면 찾기", BtnKind.Normal, "\uE8B2"); sc.Click += (s, e) => find("장면 찾기", (p, ct) => Cut.Scenes(m, 5, p, ct)); bs.Add(sc); }
                b.Body.Controls.Add(list); b.Body.Controls.Add(say); b.Body.Controls.Add(L.Row(bs.ToArray()));
                var fs = m.Video != null ? SplitVideo : SplitAudio; var fc = new TCombo(240, fs.Select(k => (object)I18n.T(k == "same" ? "원본 형식 그대로" : (Fmt.CvAudio.Concat(Fmt.CvVideo).First(z => z.id == k).name))).ToArray()) { SelectedIndex = 0 };
                TCheck ex1 = null; if (m.Video != null) { ex1 = new TCheck("적은 시간에 꼭 맞게 (영상을 다시 인코딩해서 느림)"); ex1.CheckedChanged += (s, e) => exact = ex1.Checked; }
                fc.SelectedIndexChanged += (s, e) => { fmt = fs[fc.SelectedIndex]; if (ex1 != null) ex1.Enabled = fmt == "same"; };
                b.Body.Controls.Add(Gap(L.Row(Lbl("만들 형식"), fc))); if (ex1 != null) { b.Body.Controls.Add(ex1); b.Body.Controls.Add(Lbl("끄면 화질 그대로 빠르게 자르고, 시작이 적은 시간보다 몇 초 이를 수 있습니다.")); }
                b.CanClose = x => { if (x != 0) return true; int n = Cut.Parse(list.Text, m.Duration).Count; if (n == 0) { Dialogs.Info(b, "나눌 곳이 없습니다."); return false; } if (n > Cut.Max) { Dialogs.Info(b, I18n.F("한 번에 {0}개까지 나눌 수 있습니다.", Cut.Max)); return false; } return true; };
                look(); b.Shown += (s, e) => { list.Focus(); list.Select(0, 0); };
            }, 680);
            if (r != 0) return;
            Jobs.Add(new[] { new Job { Convert = true, Source = file, Title = Path.GetFileName(file), Opt = Opt.Convert().Set("do", "split").Set("list", list.Text.Replace("\r\n", "\n")).Set("fmt", fmt).Set("exact", exact).Set("copy", true).Set("codec", "auto").Set("height", 0).Set("fps", 0).Set("targetmb", null).Set("kbps", 0) } });
            if (Page != "convert") ShowPage("convert");
        }

        // ── 하나로 합치기 ──
        void JoinFiles(List<string> files)
        {
            if (!DevShot.On && !Ready(Tool.Ffmpeg)) return; if (files.Count > Join.Max) { Dialogs.Info(this, I18n.F("한 번에 {0}개까지 합칠 수 있습니다.", Join.Max)); return; }
            var l = files.ToList(); TList list = null; TInput name = null; TCheck chap = null; string fmt = Kit.GetBool("cv.video", false) ? Kit.Get("cv.vfmt", "mp4") : Kit.Get("cv.afmt", "mp3"); if (fmt == "gif") fmt = "mp4";
            int r = Dialogs.Custom(this, "하나로 합치기", "위에서부터 차례대로 잇습니다. 크기나 소리 설정이 다르면 첫 파일에 맞춥니다. 원본은 그대로 있습니다.", new[] { "합치기", "취소" }, b =>
            {
                list = new TList { Sortable = false, Width = T.Dpi(560), Height = T.Dpi(220) }; list.Col("차례", 60).Col("파일", 460); list.SetRowHeight(30);
                Action<int> fill = at => { list.SetRows(l.Select((f, i) => new TRow(f, (i + 1).ToString(), Path.GetFileName(f)))); list.SelectedIndices.Clear(); if (at >= 0 && at < l.Count) list.SelectedIndices.Add(at); };
                Action<int> move = d => { int i = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1; if (i < 0 || i + d < 0 || i + d >= l.Count) return; var x = l[i]; l.RemoveAt(i); l.Insert(i + d, x); fill(i + d); };
                var up = new TButton("위로", BtnKind.Normal, "\uE70E"); up.Click += (s, e) => move(-1); var dn = new TButton("아래로", BtnKind.Normal, "\uE70D"); dn.Click += (s, e) => move(1);
                list.KeyDown += (s, e) => { if (e.Alt && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) { e.Handled = true; move(e.KeyCode == Keys.Up ? -1 : 1); } };
                b.Body.Controls.Add(list); b.Body.Controls.Add(Gap(L.Row(up, dn)));
                name = new TInput(300); name.Text = Path.GetFileNameWithoutExtension(l[0]); var ks = Fmt.CvAudio.Concat(Fmt.CvVideo.Where(x => x.id != "gif")).ToList();
                var fc = new TCombo(190, ks.Select(k => (object)I18n.T(k.name)).ToArray()) { SelectedIndex = Math.Max(0, ks.FindIndex(k => k.id == fmt)) }; fc.SelectedIndexChanged += (s, e) => fmt = ks[fc.SelectedIndex].id;
                b.Body.Controls.Add(Gap(L.Row(Lbl("새 이름"), name))); b.Body.Controls.Add(Gap(L.Row(Lbl("만들 형식"), fc))); chap = new TCheck("파일마다 챕터 넣기 (WAV · FLAC · AVI 에는 넣을 수 없음)") { Checked = true }; b.Body.Controls.Add(chap); fill(0);
            }, 620);
            if (r != 0) return;
            var o = Opt.Convert().Set("do", "join").Set("fmt", fmt).Set("chapters", chap.Checked).Set("name", name.Text.Trim()).Set("files", l.Cast<object>().ToList()).Set("targetmb", null);
            Jobs.Add(new[] { new Job { Convert = true, Source = l[0], Title = name.Text.Trim().Length > 0 ? name.Text.Trim() : Path.GetFileName(l[0]), Opt = o } });
            if (Page != "convert") ShowPage("convert");
        }

        // ── 자주 쓰는 설정 ──
        TButton PresetButton(bool conv)
        {
            var bt = new TButton("자주 쓰는 설정", BtnKind.Normal, "\uE734") { Name = "preset" };
            bt.Click += (s, e) =>
            {
                var m = new ContextMenuStrip(); var all = Presets.List(conv);
                foreach (var p in all.Where(p => !p.Mine)) { var x = p; m.Items.Add(p.Name).Click += (a, c) => { Presets.Use(x); RefreshPage(); }; }
                var mine = all.Where(p => p.Mine).ToList(); if (mine.Count > 0) m.Items.Add(new ToolStripSeparator());
                foreach (var p in mine) { var x = p; m.Items.Add(p.Name.Replace("&", "&&")).Click += (a, c) => { Presets.Use(x); RefreshPage(); }; }
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("지금 설정 저장…").Click += (a, c) => { var n = Dialogs.Input(this, "이 설정의 이름을 적어 주세요.", "", "지금 설정 저장"); if (!string.IsNullOrWhiteSpace(n)) Presets.Save(conv, n); };
                if (mine.Count > 0) m.Items.Add("저장한 설정 지우기…").Click += (a, c) => { int i = Dialogs.Pick(this, "지울 설정을 고르세요.", mine.Select(p => p.Name).ToList(), 0, "저장한 설정 지우기"); if (i >= 0) Presets.Delete(conv, mine[i].Name); };
                I18n.HookStrip(m); m.Renderer = new TMenuRenderer(); m.Show(bt, 0, bt.Height);
            };
            return bt;
        }

        // ── 이름 규칙 ──
        Control RuleBox(Dialogs.Box b)
        {
            var t = T.Cur; var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent, Margin = Padding.Empty, Visible = Kit.Get("dl.name") == Names.Own };
            var inp = new TInput(500) { Name = "rule" }; inp.Text = Kit.Get("dl.rule", I18n.En ? "{title}" : Names.Default);
            var say = new Label { AutoSize = true, MaximumSize = new Size(T.Dpi(500), 0), BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(2), 0, T.Dpi(6)) };
            Action look = () => { var bad = Names.Bad(inp.Text); say.Text = bad != null ? I18n.T(bad) : I18n.T("보기") + ": " + I18n.Exactly(Names.Sample(inp.Text)); say.ForeColor = bad != null ? t.Warn : t.SubText; };
            inp.Box.TextChanged += (s, e) => { Kit.Set("dl.rule", inp.Text.Trim()); look(); };
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(T.Dpi(510), 0), BackColor = Color.Transparent, Margin = Padding.Empty };
            foreach (var (ko, en) in Names.Tokens) { string k = "{" + (I18n.En ? en : ko) + "}"; var c = new TButton(k, BtnKind.Normal) { Margin = new Padding(0, 0, T.Dpi(4), T.Dpi(4)) }; c.Click += (s, e) => { int i = inp.Box.SelectionStart; inp.Box.Text = inp.Box.Text.Insert(i, k); inp.Box.SelectionStart = i + k.Length; inp.Box.Focus(); }; row.Controls.Add(c); }
            inp.Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(6)); box.Controls.Add(inp); box.Controls.Add(row); box.Controls.Add(new Label { Text = "'/' 를 넣으면 그 앞은 폴더가 됩니다. 예: {올린 사람}/{날짜} {제목}", AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent }); box.Controls.Add(say); look(); return box;
        }
    }
}
