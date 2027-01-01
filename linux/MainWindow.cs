// 창: 받기 · 변환 · 도구 · 실험실 · 설정. Windows 판(../src/MainForm*.cs)과 같은 구성 · 같은 말
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using NowKit;
using NowKit.UI;
using Pick = NowKit.UI.Files;
using Lab = DNCNow.Labs;

namespace DNCNow
{
    sealed partial class MainWindow : KitWindow
    {
        string _url = "", _clipSeen; Action _refresh; bool _queued, _choosing; ClipWatch _clip;
        public MainWindow() : base(1100, 740)
        {
            AddFillPage("download", "받기", "download", Download); AddFillPage("convert", "변환", "refresh", ConvertPage); AddPage("tools", "도구", "package", ToolsPage); ExtraSettings = More; AddSep(); AddPage("labs", "실험실", "flask", LabsPage); AddSettingsPage();
            DragDrop.SetAllowDrop(this, true); AddHandler(DragDrop.DragOverEvent, (s, e) => { e.DragEffects = Body.IsEnabled && (e.DataTransfer.Contains(DataFormat.File) || e.DataTransfer.Contains(DataFormat.Text)) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }); AddHandler(DragDrop.DropEvent, Dropped);
            if (!Shot.On) { _ = Task.Run(Tools.LookAll); Jobs.Moved += Soon; Tools.Changed += () => Dispatcher.UIThread.Post(() => { if (Page == "tools") RefreshPage(); }); Jobs.AllDone += Done; Closing += (s, e) => { if (!e.Cancel) { _clip?.Dispose(); Jobs.Shutdown(); } }; }
            Shot.Scenes["choose"] = w => { _ = Choose(new Job { Source = "https://example.com/list", ChoiceTitle = "Sample playlist", Choices = Enumerable.Range(1, 12).Select(i => new Entry { Index = i, Title = "Sample track " + i, Duration = 150 + i * 7, Url = "https://example.com/" + i }).ToList() }); return Task.CompletedTask; };
            Shot.Scenes["split"] = w => { _ = SplitDialog("/home/me/Videos/live.flac", new Media { Path = "/home/me/Videos/live.flac", Duration = 2712, Streams = { new Media.St { Type = "audio", Codec = "flac", Rate = 44100, Ch = 2 } } }, I18n.En ? "0:00 Opening\n4:12 First song\n9:03 Second song\n# 14:20 Talking\n16:45 Third song\n22:10 Encore" : "0:00 여는 곡\n4:12 첫 번째 노래\n9:03 두 번째 노래\n# 14:20 말하는 시간\n16:45 세 번째 노래\n22:10 앙코르"); return Task.CompletedTask; };
            Shot.Scenes["join"] = w => { _ = JoinFiles(new List<string> { "/home/me/Videos/day 1.mp4", "/home/me/Videos/day 2.mp4", "/home/me/Videos/day 3.mov" }); return Task.CompletedTask; }; Shot.Scenes["rule"] = w => { Kit.Set("dl.name", Names.Own); Kit.Set("dl.rule", I18n.En ? "{by}/{date} {title}" : "{올린 사람}/{날짜} {제목}"); _ = DownloadMore(); return Task.CompletedTask; };
            Shot.Scenes["dlmore"] = w => { _ = DownloadMore(); return Task.CompletedTask; }; Shot.Scenes["cvmore"] = w => { _ = ConvertMore(); return Task.CompletedTask; };
        }
        protected override void OnLeavePage(string key) => _refresh = null;
        protected override bool MustAsk => Jobs.ActiveCount > 0;
        protected override Task<bool> AskLeave() => Dialogs.Confirm(this, I18n.F("작업 {0}개가 아직 끝나지 않았습니다. 멈추고 끝낼까요?\n\n받던 것은 다음에 '이어받기' 로 이어서 받을 수 있습니다.", Jobs.ActiveCount), "끝내기", "계속하기");
        public override string UpdateBlock => Jobs.ActiveCount > 0 ? I18n.F("작업 {0}개가 끝나지 않았습니다", Jobs.ActiveCount) : null;
        protected override async Task OnReady()
        {
            Take(NowApp.Args); ClipOn(); await Task.Run(Tools.LookAll); ToolBanner(); LeftBanner(); AskChoices();
            if (Tools.CheckDue) { try { await Task.Run(() => Tools.Check(CancellationToken.None)); } catch (UserError ex) { Kit.Log("도구 확인 실패: " + ex.Detail); } if (Jobs.Left == 0) ToolBanner(); }
        }
        /// <summary>지난번에 받다가 꺼져 멈춘 것이 있으면 이어받을지 물어봄 (저절로 받지는 않음)</summary>
        void LeftBanner()
        {
            if (Jobs.Left == 0 || !Tools.Have(Tool.YtDlp) || Updater.Pending != null) return;
            Banner(I18n.F("지난번에 받다가 멈춘 것이 {0}개 있습니다.", Jobs.Left), ("이어받기", () => { Jobs.Left = 0; Banner(null); if (Page != "download") ShowPage("download"); foreach (var j in Jobs.List(false).Where(j => j.State == JobState.Paused)) Jobs.Resume(j); }, true), ("나중에", () => { Jobs.Left = 0; Banner(null); }, false));
        }
        public override void OnSecondInstance(string cwd, string[] args) => Take(args, cwd);
        void Take(string[] args, string cwd = null)
        {
            var u = args.Where(a => a.StartsWith("http://") || a.StartsWith("https://")).SelectMany(Fetch.Urls).ToList(); if (u.Count > 0) { ShowPage("download"); _ = AddUrls(u); return; }
            var f = args.Where(a => !a.StartsWith("--")).Select(a => { try { return a.StartsWith("file://") ? new Uri(a).LocalPath : Path.GetFullPath(a, cwd ?? Environment.CurrentDirectory); } catch (Exception ex) when (ex is UriFormatException or ArgumentException) { return null; } }).Where(p => p != null && (File.Exists(p) || Directory.Exists(p))).ToArray(); if (f.Length > 0) { ShowPage("convert"); AddFiles(f); }
        }
        void Dropped(object s, DragEventArgs e)
        {
            e.Handled = true; if (!Body.IsEnabled) return; var f = e.DataTransfer.TryGetFiles()?.Select(x => x.Path is { IsAbsoluteUri: true, IsFile: true } u ? u.LocalPath : null).Where(x => x != null).ToArray();
            if (f?.Length > 0) { Dispatcher.UIThread.Post(() => { if (Page != "convert") ShowPage("convert"); AddFiles(f); }); return; } var l = Fetch.Urls(e.DataTransfer.TryGetText()); if (l.Count > 0) Dispatcher.UIThread.Post(() => { if (Page != "download") ShowPage("download"); _ = AddUrls(l); });
        }

        // ── 갱신: 바뀌었다고 할 때만, 1초에 네 번까지 ──
        void Soon() { if (_queued) return; _queued = true; Dispatcher.UIThread.Post(async () => { await Task.Delay(250); _queued = false; if (!IsVisible || WindowState == WindowState.Minimized) return; _refresh?.Invoke(); Badges(); AskChoices(); }); }
        void Badges() { foreach (bool c in new[] { false, true }) { int n = Jobs.List(c).Count(j => j.Active); Badge(c ? "convert" : "download", n > 0 ? n.ToString() : null); } }
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (e.Property == WindowStateProperty) Soon(); }
        void Done() => Dispatcher.UIThread.Post(() => { if (IsActive || !Kit.GetBool("notify", true)) return; int bad = Jobs.List(false).Concat(Jobs.List(true)).Count(j => j.State == JobState.Failed); _ = Task.Run(() => Notify.Send("DropIn", bad > 0 ? I18n.F("다 끝났습니다. 실패한 것이 {0}개 있습니다.", bad) : I18n.T("받기 · 변환이 다 끝났습니다."))); });

        // ── 공용 조각 ──
        static TextBlock Lbl(string s) => new() { Text = I18n.T(s), Foreground = T.SubText, FontSize = T.FontSize, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        static TextBlock Raw(string s, bool sub = false) { var t = L.Text("", sub); t.Text = s; return t; }
        static TCombo Combo<TK>(double w, IList<TK> keys, Func<TK, string> name, string key, TK def, Action changed = null)
        {
            var c = new TCombo(w, keys.Select(k => (object)name(k)).ToArray()); TK cur = def is int d ? (TK)(object)(int)Kit.GetNum(key, d) : (TK)(object)Kit.Get(key, def as string); c.SelectedIndex = Math.Max(0, keys.IndexOf(cur));
            c.SelectedIndexChanged += (s, e) => { if (c.SelectedIndex < 0) return; Kit.Set(key, keys[c.SelectedIndex] is int i ? (double)i : keys[c.SelectedIndex]); changed?.Invoke(); }; return c;
        }
        static TCheck Check(string text, string key, bool def, Action changed = null) { var c = new TCheck(text) { Checked = Kit.GetBool(key, def) }; c.CheckedChanged += (s, e) => { Kit.Set(key, c.Checked); changed?.Invoke(); }; return c; }
        static TInput In(double w, string hint, string value, Action<string> set, int lines = 1) { var i = new TInput(w, hint, value, lines); i.TextChanged += (s, e) => set(i.Text ?? ""); return i; }
        void OpenDir(string d) { try { Directory.CreateDirectory(d); Kit.Open(d); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _ = Dialogs.Error(this, I18n.T("폴더를 열지 못했습니다: ") + Kit.Why(ex)); } }
        static Control Rights() { var t = L.Text("내가 만들었거나, 받아도 된다고 허락받은 콘텐츠만 받으세요. 저작권 보호(DRM)가 걸린 것은 받지 않습니다.", true); t.Foreground = T.Warn; return t; }

        // ───────────── 목록 (받기 · 변환 공용) ─────────────
        (Control body, TList list, Control[] tools) JobList(bool convert)
        {
            var list = new TList { Sortable = false, EmptyText = convert ? "파일을 추가하거나 이 창에 끌어다 놓으세요." : "링크를 붙여 넣고 '받기' 를 누르세요. 여러 개도 한 번에 넣을 수 있습니다." }; list.Col(convert ? "파일" : "제목", 280).Col("상태", 170).Col("속도", 90, 1).Col("남은 시간", 80, 1).Col(convert ? "형식" : "형식 · 화질", 150).Col("결과", 200); list.SetRowHeight(34);
            list.SizeChanged += (s, e) => { double rest = e.NewSize.Width - 500, w = Math.Max(150, rest * 0.55); list.SetWidth(0, w); list.SetWidth(5, Math.Max(120, rest - w)); }; List<Job> Sel() => list.SelectedRows.Select(r => (Job)r.Tag).ToList(); var status = L.Text("", true); status.Margin = new Thickness(0, 6, 0, 0); DockPanel.SetDock(status, Dock.Bottom);
            var cancel = new TButton("취소", BtnKind.Normal, "close", () => { var x = Sel(); foreach (var j in (x.Count > 0 ? x : Jobs.List(convert)).Where(j => j.Active)) Jobs.Cancel(j); }); var retry = new TButton("다시 시도", BtnKind.Normal, "refresh", () => { var x = Sel(); foreach (var j in (x.Count > 0 ? x : Jobs.List(convert)).Where(j => j.State == JobState.Failed || j.State == JobState.Cancelled && x.Count > 0)) Jobs.Retry(j); });
            bool resume = false; var pause = new TButton("잠시 멈춤", BtnKind.Normal, "pause"); pause.Click += (s, e) => { var x = Sel(); foreach (var j in (x.Count > 0 ? x : Jobs.List(false)).ToList()) if (resume) Jobs.Resume(j); else Jobs.Pause(j); };
            void Turn(List<Job> js, int active, int held) { var pick = Sel().Where(j => j.State == JobState.Paused || j.Active).ToList(); bool to = pick.Count > 0 ? pick.All(j => j.State == JobState.Paused) : active == 0 && held > 0; if (to != resume) { resume = to; pause.Text = to ? "이어받기" : "잠시 멈춤"; pause.Icon = to ? "play" : "pause"; } pause.IsEnabled = active + held > 0; }
            var clear = new TButton("끝난 것 지우기", BtnKind.Normal, "trash", () => Jobs.Remove(Jobs.List(convert).Where(j => j.State is JobState.Done or JobState.Cancelled)));
            list.RowActivated += r => Open((Job)r.Tag); list.KeyDown += (s, e) => { if (e.Key == Key.Delete) { e.Handled = true; Jobs.Remove(Sel().Where(j => !j.Active)); } }; Menus.Context(list, () => Sel() is { Count: > 0 } l ? RowMenu(l) : null);
            _refresh = () =>
            {
                var js = Order(Jobs.List(convert));
                if (list.Rows.Count == js.Count && js.Select((j, i) => ReferenceEquals(list.Rows[i].Tag, j)).All(x => x)) { for (int i = 0; i < js.Count; i++) Fill(list.Rows[i], js[i]); list.RefreshRows(); }
                else { var was = Sel(); list.SetRows(js.Select(j => Fill(new TRow(j, new string[6]), j))); if (was.Count == 1 && list.Rows.FirstOrDefault(r => r.Tag == was[0]) is { } k) list.SelectedRow = k; }
                int run = js.Count(j => j.State == JobState.Running), wait = js.Count(j => j.State == JobState.Waiting), done = js.Count(j => j.State == JobState.Done), bad = js.Count(j => j.State == JobState.Failed);
                status.Text = js.Count == 0 ? "" : I18n.F("진행 {0} · 대기 {1} · 끝남 {2} · 실패 {3}", run, wait, done, bad); int held = js.Count(j => j.State == JobState.Paused); if (held > 0) status.Text += " · " + I18n.F("멈춤 {0}", held); Turn(js, run + wait, held); cancel.IsEnabled = run + wait + held > 0; retry.IsEnabled = js.Any(j => j.State is JobState.Failed or JobState.Cancelled); clear.IsEnabled = js.Any(j => j.State is JobState.Done or JobState.Cancelled);
            };
            if (!convert) list.SelectionChanged += () => { var js = Jobs.List(false); Turn(js, js.Count(j => j.Active), js.Count(j => j.State == JobState.Paused)); };
            _refresh(); return (new DockPanel { Children = { status, list } }, list, convert ? new Control[] { cancel, retry, clear } : new Control[] { cancel, pause, retry, clear });
        }
        /// <summary>받는 중 → 기다리는 것(받을 차례대로) → 나머지(새것부터)</summary>
        static List<Job> Order(List<Job> all) => all.Where(j => j.State == JobState.Running).Concat(all.Where(j => j.State == JobState.Waiting)).Concat(Enumerable.Reverse(all.Where(j => !j.Active))).ToList();
        static TRow Fill(TRow r, Job j)
        {
            var c = r.Cells; bool run = j.State == JobState.Running; c[0] = I18n.Keep(j.Title.Length > 0 ? j.Title : j.Convert ? Path.GetFileName(j.Source) : j.Source);
            c[1] = run ? I18n.T(j.Stage) + (j.Frac > 0.001 ? "  " + (j.Frac * 100).ToString("0") + "%" : "") : I18n.T(j.Choices != null ? "고르기를 기다림" : j.State == JobState.Ready ? "준비됨" : j.State == JobState.Waiting ? "기다리는 중" : j.State == JobState.Done ? "끝남" : j.State == JobState.Failed ? "실패" : j.State == JobState.Paused ? "멈춰 둠" : "취소함") + (j.State == JobState.Paused && j.Frac > 0.001 ? "  " + (j.Frac * 100).ToString("0") + "%" : "");
            c[2] = run && j.Speed > 0 ? Kit.Size(j.Speed) + "/s" : run && j.Speed < 0 ? (-j.Speed).ToString("0.0") + "x" : ""; c[3] = run && j.Eta >= 0 ? Fmt.Clock(j.Eta) : ""; c[4] = I18n.T(j.Detail);
            c[5] = I18n.Keep(j.Choices != null ? I18n.T("두 번 눌러서 고르세요") : j.State == JobState.Failed ? I18n.T(j.Error).Replace("\n", " ") : j.State == JobState.Done && j.Outputs.Count > 0 ? Tilde(j.Do == "split" ? Path.GetDirectoryName(j.Outputs[0]) : j.Outputs[0]) : j.Convert ? "" : j.Site); r.Fore = j.State == JobState.Failed ? T.Danger : j.State == JobState.Done ? T.Good : j.State == JobState.Cancelled ? T.SubText : null; return r;
        }
        void Open(Job j)
        {
            if (j.Choices != null) { _ = Choose(j); return; } if (j.State == JobState.Failed) { _ = ShowError(j); return; } if (j.Do == "check") { _ = Dialogs.Info(this, j.Detail); return; } if (j.Outputs.Count > 0) { if (File.Exists(j.Outputs[0])) { if (j.Do == "split") Kit.Open(Path.GetDirectoryName(j.Outputs[0])); else OpenFile(j.Outputs[0]); } else _ = Dialogs.Info(this, "파일을 찾지 못했습니다. 옮겼거나 지웠을 수 있습니다."); }
        }
        /// <summary>영상 · 음원 · 그림 · 자막만 바로 열고, 다른 것은 폴더에서 보여 줌</summary>
        static void OpenFile(string f) { if (Fmt.CanOpen(f)) Kit.Open(f); else Kit.Reveal(f); }
        async Task ShowError(Job j) { if (await Dialogs.Custom(this, "오류 자세히", j.Error, new[] { "다시 시도", "닫기" }, b => { if (!string.IsNullOrWhiteSpace(j.ErrorDetail)) b.Body.Children.Add(new ScrollViewer { MaxHeight = 180, Content = L.Mono(j.ErrorDetail) }); }, 600) == 0) Jobs.Retry(j); }
        (string, string, Action)[] RowMenu(List<Job> js)
        {
            var j = js[0]; string f = j.Outputs.FirstOrDefault(File.Exists); var m = new List<(string, string, Action)>(); if (js.Count == 1 && f != null) { m.Add(("열기", "play", () => OpenFile(f))); m.Add(("폴더에서 보기", "folder", () => Kit.Reveal(f))); } if (j.Choices != null) m.Add(("재생목록에서 고르기…", "list", () => _ = Choose(j)));
            if (js.Any(x => x.Outputs.Any(File.Exists))) m.Add(("변환하기…", "refresh", () => { var fs = js.SelectMany(x => x.Outputs.Where(File.Exists).Take(1)).ToArray(); ShowPage("convert"); AddFiles(fs); }));
            var have = js.Select(Media_).Where(x => x != null).Distinct().ToList(); if (have.Count == 1) m.Add(("나눠 담기…", "split", () => _ = SplitFile(have[0]))); if (have.Count > 1 && have.Count <= Join.Max) m.Add(("하나로 합치기…", "compress", () => _ = JoinFiles(have))); if (have.Count > 0) m.Add(("멀쩡한지 검사", "check", () => _ = CheckFiles(have)));
            if (js.Any(x => x.State == JobState.Waiting)) { m.Add(("먼저 하기", "up", () => Jobs.Move(js, true))); m.Add(("맨 나중에 하기", "down", () => Jobs.Move(js, false))); }
            if (!j.Convert && js.Any(x => x.Active)) m.Add(("잠시 멈춤", "pause", () => { foreach (var x in js) Jobs.Pause(x); })); if (js.Any(x => x.State == JobState.Paused)) m.Add(("이어받기", "play", () => { foreach (var x in js) Jobs.Resume(x); }));
            if (js.Any(x => x.Active || x.State == JobState.Paused)) m.Add(("취소", "close", () => { foreach (var x in js) Jobs.Cancel(x); }));
            if (js.Any(x => x.State is JobState.Failed or JobState.Cancelled)) m.Add(("다시 시도", "refresh", () => { foreach (var x in js.Where(x => x.State is JobState.Failed or JobState.Cancelled)) Jobs.Retry(x); })); if (js.Count == 1 && j.State == JobState.Failed) m.Add(("오류 자세히…", "info", () => _ = ShowError(j)));
            if (!j.Convert) m.Add(("링크 복사", "copy", () => _ = NowApp.Copy(_clipSeen = string.Join("\n", js.Select(x => x.Source))))); m.Add(("목록에서 지우기", "trash", () => Jobs.Remove(js))); return m.ToArray();
        }

        // ───────────── 받기 ─────────────
        Control Download()
        {
            var (body, _, tools) = JobList(false); var url = In(540, "링크를 붙여 넣으세요 (여러 줄도 됩니다)", _url, t => _url = t, 2);
            void Start() { var u = Fetch.Urls(url.Text); if (u.Count == 0) { _ = Dialogs.Info(this, (url.Text ?? "").Trim().Length == 0 ? "먼저 링크를 붙여 넣으세요." : "올바른 링크가 아닙니다. https:// 로 시작하는 주소를 붙여 넣으세요."); return; } _ = Go(u); async Task Go(List<string> l) { if (await AddUrls(l)) url.Text = ""; } }
            url.AddHandler(KeyDownEvent, (s, e) => { if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None) { e.Handled = true; Start(); } }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            var paste = new TButton("붙여넣기", BtnKind.Normal, "copy", async () => { string x = await ReadClip(); if (string.IsNullOrWhiteSpace(x)) return; url.Text = ((url.Text ?? "").Trim().Length > 0 ? url.Text.TrimEnd() + "\n" : "") + x.Trim(); url.CaretIndex = url.Text.Length; url.Focus(); }); var line = new List<Control> { new TButton("받기", BtnKind.Primary, "download", Start), paste };
            var o = new List<Control>(); bool audio = Kit.GetBool("dl.audio", false); var seg = new TSegment("영상", "음원") { SelectedIndex = audio ? 1 : 0 }; seg.SelectedIndexChanged += (s, e) => { Kit.Set("dl.audio", seg.SelectedIndex == 1); Later(); }; o.Add(seg);
            if (audio) { o.Add(Combo(150, Fmt.DlAudio.Select(x => x.id).ToList(), k => Fmt.DlAudio.First(x => x.id == k).name, "dl.afmt", "mp3", Later)); string f = Kit.Get("dl.afmt", "mp3"); if (!Fmt.Lossless(f) && f != "orig") o.Add(Combo(130, Fmt.Rates.Select(x => x.k).ToList(), k => Fmt.Rates.First(x => x.k == k).name, "dl.kbps", 0)); }
            else { o.Add(Combo(140, Fmt.Heights, Fmt.HeightName, "dl.height", 0)); o.Add(Combo(150, Fmt.DlVideo.Select(x => x.id).ToList(), k => Fmt.DlVideo.First(x => x.id == k).name, "dl.vfmt", "mp4")); }
            o.Add(new TButton(SectionOn ? "자세히… (구간 켜짐)" : "자세히…", BtnKind.Normal, "settings", async () => { await DownloadMore(); RefreshPage(); })); o.Add(PresetButton(false)); o.Add(new TButton("정보 · 형식 고르기", BtnKind.Normal, "info", async () => { var u = Fetch.Urls(url.Text); if (u.Count != 1) { await Dialogs.Info(this, "링크 하나를 넣고 누르세요."); return; } if (await ShowInfo(u[0])) url.Text = ""; })); o.Add(Check("재생목록 전체", "dl.playlist", false));
            var top = new StackPanel { Spacing = 8, Children = { L.Row(new Control[] { url }.Concat(line).ToArray()), L.Row(o.ToArray()), L.Row(Lbl("저장 위치"), Raw(Tilde(Opt.DlDir)), new TButton("바꾸기…", BtnKind.Normal, "folder", async () => { if (await Pick.Folder(this, "저장 위치", Opt.DlDir) is { } d) { if (!Nix.CanWrite(d)) { await Dialogs.Error(this, "저장 위치에 쓸 수 없습니다. 다른 폴더를 고르세요."); return; } Opt.DlDir = d; RefreshPage(); } }), new TButton("폴더 열기", BtnKind.Ghost, null, () => OpenDir(Opt.DlDir))), L.Row(tools) } };
            return FillPage("받기", "유튜브를 비롯해 yt-dlp 가 지원하는 1,000곳이 넘는 사이트의 링크를 받습니다. 받아도 되는 콘텐츠만 받으세요.", body, top);
        }
        void Later() => Dispatcher.UIThread.Post(RefreshPage);
        async Task<bool> AddUrls(List<string> urls, Action<Opt> tweak = null, Info info = null)
        {
            try { SectionTimes(new Opt()); } catch (UserError ex) { await Dialogs.Info(this, ex.Message); return false; } if (!await Ready(Tool.YtDlp, Tool.Ffmpeg)) return false;
            if (!Tools.Have(Tool.Deno) && urls.Any(u => Fetch.Host(u).EndsWith("youtube.com") || Fetch.Host(u) == "youtu.be")) await Ready(Tool.Deno);   // 없어도 받을 수는 있음 (화질이 빠질 수 있음)
            var again = urls.Where(u => Jobs.Had(u, Kit.GetBool("dl.audio", false))).ToList();
            if (again.Count > 0 && info == null)
            {
                bool all = again.Count == urls.Count; int w = await Dialogs.Custom(this, null, I18n.F(urls.Count == 1 ? "이미 받았거나 목록에 있는 링크입니다." : "{0}개 가운데 {1}개는 이미 받았거나 목록에 있습니다.", urls.Count, again.Count), all ? new[] { "그래도 받기", "취소" } : new[] { "새것만 받기", "모두 받기", "취소" }, _ => { }, 460);
                if (all ? w != 0 : w != 0 && w != 1) return false; if (!all && w == 0) urls = urls.Except(again).ToList();
            }
            Jobs.Add(urls.Select(u => { var o = Opt.Download(); SectionTimes(o); tweak?.Invoke(o); return new Job { Source = u, Opt = o, Info = info, Title = info?.Title ?? "", Site = info?.Site ?? Fetch.Host(u) }; }).ToList()); return true;
        }
        static TextBlock Hd(string s) { var t = L.Bold(s); t.Margin = new Thickness(0, 8, 0, 0); return t; }
        Task DownloadMore() => Dialogs.Custom(this, "받기 자세히", "여기서 바꾼 것은 다음에 넣는 링크부터 적용됩니다.", new[] { "닫기" }, b =>
        {
            var c = b.Body.Children; var rule = RuleBox(); c.Add(Hd("파일")); c.Add(L.Row(Lbl("파일 이름"), Combo(240, Fmt.Names.Select(x => x.id).Concat(new[] { Names.Own }).ToList(), k => k == Names.Own ? "내가 정한 규칙" : Fmt.Names.First(x => x.id == k).name, "dl.name", "title", () => rule.IsVisible = Kit.Get("dl.name") == Names.Own))); c.Add(rule); c.Add(Check("제목 · 올린 사람 · 챕터 정보를 파일에 넣기", "dl.tags", true)); c.Add(Check("표지 그림을 파일에 넣기 (MP4 · MKV · MP3 · M4A · OGG · Opus · FLAC)", "dl.cover", true)); c.Add(Check("표지 그림을 따로 저장 (JPG)", "dl.thumbfile", false)); c.Add(Check("재생목록은 제목으로 폴더를 만들어 담기", "dl.plfolder", true));
            var drop = Check("나눈 뒤 통째 파일은 남기지 않기", "dl.splitonly", false); drop.IsEnabled = Kit.GetBool("dl.split", false); c.Add(Hd("나눠 담기")); c.Add(Check("챕터가 있으면 챕터마다 파일로 나누기 (공연 · 앨범 · 강의)", "dl.split", false, () => drop.IsEnabled = Kit.GetBool("dl.split", false))); c.Add(drop);
            c.Add(Hd("영상")); c.Add(Check("H.264 를 먼저 고르기 (오래된 기기용, 유튜브는 1080p 까지)", "dl.h264", false)); c.Add(Check("자막 받기", "dl.subs", false)); c.Add(L.Row(Lbl("자막 언어 (쉼표로 나눔)"), In(160, null, Kit.Get("dl.sublangs", "ko,en"), t => Kit.Set("dl.sublangs", t.Trim())))); c.Add(Check("자동으로 만든 자막도", "dl.autosubs", false)); c.Add(Check("자막을 영상 안에 넣기 (끄면 SRT 파일로)", "dl.subembed", true));
            if (Lab.On("section")) { c.Add(Hd("일부 구간만 받기")); c.Add(Times("dl.")); } b.CanClose = _ => Fine(b, () => { SectionTimes(new Opt()); if (Kit.Get("dl.name") == Names.Own && Names.Bad(Kit.Get("dl.rule", Names.Default)) is { } why) throw new UserError(why); });
        }, 560);
        static Control Times(string k) => L.Row(Lbl("시작"), In(90, null, Kit.Get(k + "start"), t => Kit.Set(k + "start", t.Trim())), Lbl("끝"), In(90, null, Kit.Get(k + "end"), t => Kit.Set(k + "end", t.Trim())), Lbl("예: 1:30 (비우면 처음 · 끝까지)"));
        static bool Fine(Dialogs.Box b, Action a) { try { a(); return true; } catch (UserError ex) { _ = Dialogs.Info(b, ex.Message); return false; } }
        static bool SectionOn => Lab.On("section") && (Kit.Get("dl.start").Length > 0 || Kit.Get("dl.end").Length > 0);
        static void SectionTimes(Opt o) { if (Lab.On("section")) SetTimes(o, "dl."); }
        static void SetTimes(Opt o, string k) { double? s = Fmt.Time(Kit.Get(k + "start")), e = Fmt.Time(Kit.Get(k + "end")); if (s != null && e != null && e <= s) throw new UserError("끝 시간은 시작 시간보다 뒤여야 합니다."); if (s != null) o.Set("start", s); if (e != null) o.Set("end", e); }

        // ── 재생목록 고르기 ──
        void AskChoices() { if (_choosing || Page != "download" || !Body.IsEnabled) return; var j = Jobs.List(false).FirstOrDefault(x => x.Choices != null && !x.Opt.B("asked")); if (j != null) _ = Choose(j); }
        async Task Choose(Job j)
        {
            if (_choosing) return; _choosing = true;
            try
            {
                j.Opt.Set("asked", true); var es = j.Choices; var l = new TList { Checks = true, Sortable = false, Height = 340 }; l.Col("번호", 60).Col("길이", 80, 1).Col("제목", 440); l.SetRowHeight(28); l.SetRows(es.Select(e => new TRow(e, e.Index.ToString(), Fmt.Clock(e.Duration), I18n.Keep(e.Title)) { Checked = true }));
                if (await Dialogs.Custom(this, "재생목록에서 고르기", "받지 않을 것은 체크를 끄세요.", new[] { "고른 것 받기", "취소" }, b => { b.Body.Children.Add(L.Row(new TButton("모두 고르기", BtnKind.Normal, null, () => l.CheckAll(true)), new TButton("모두 빼기", BtnKind.Normal, null, () => l.CheckAll(false)), Lbl(I18n.F("{0}개", es.Count)))); b.Body.Children.Add(l); }, 700) != 0) return;
                var pick = l.CheckedRows.Select(x => (Entry)x.Tag).ToList(); if (pick.Count == 0) return; Jobs.Expand(j, j.ChoiceTitle ?? "", pick); Jobs.Remove(new[] { j });
            }
            finally { _choosing = false; }
        }

        // ── 정보 · 형식 직접 고르기 ──
        async Task<bool> ShowInfo(string url)
        {
            if (!await Ready(Tool.YtDlp, Tool.Ffmpeg)) return false; Info inf = null; string work = Path.Combine(Kit.CacheDir, "work-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(work); bool ok;
            try { ok = await Dialogs.Progress(this, "정보 읽기", (p, ct) => Task.Run(() => { p(-1, "정보 읽는 중…"); inf = Fetch.Read(url, false, work, ct); }, ct)); } finally { Files.Drop(work); } if (!ok || inf == null) return false;
            if (inf.IsPlaylist) return await Dialogs.Confirm(this, I18n.F("재생목록입니다 ({0}개). 고르러 갈까요?", inf.Entries?.Count ?? 0), "고르기", "취소") && await AddUrls(new List<string> { url }, null, inf);
            string pick = null; bool onlyAudio = false; bool Has(Dictionary<string, object> f, string k) => (MiniJson.Str(f, k) ?? "") != "none"; var l = new TList { Checks = true, Sortable = false, Height = 320 }; l.Col("종류", 105).Col("화질", 100).Col("코덱", 120).Col("비트레이트", 80, 1).Col("크기", 80, 1).Col("비고", 150); l.SetRowHeight(28);
            l.SetRows(inf.Formats.Where(f => MiniJson.Str(f, "ext") != "mhtml").Reverse().Select(f =>
            {
                bool v = Has(f, "vcodec"), a = Has(f, "acodec"); double sz = MiniJson.Num(f, 0, "filesize"), br = MiniJson.Num(f, 0, "tbr"), h = MiniJson.Num(f, 0, "height"), fps = MiniJson.Num(f, 0, "fps"); bool ap = sz <= 0; if (ap) sz = MiniJson.Num(f, 0, "filesize_approx");
                return new TRow(f, I18n.T(v && a ? "영상+소리" : v ? "영상만" : "소리만"), v ? (h > 0 ? h + "p" + (fps > 30 ? " " + fps.ToString("0") + "fps" : "") : "") + ((MiniJson.Str(f, "dynamic_range") ?? "SDR") != "SDR" ? " HDR" : "") : (MiniJson.Num(f, 0, "asr") / 1000).ToString("0.#") + " kHz", string.Join(" + ", new[] { v ? Fetch.Codec(MiniJson.Str(f, "vcodec")) : "", a ? Fetch.Codec(MiniJson.Str(f, "acodec")) : "" }.Where(x => x.Length > 0)), br > 0 ? br.ToString("0") + "k" : "", sz > 0 ? (ap ? "~" : "") + Kit.Size(sz) : "", string.Join(" · ", new[] { "ext", "format_note", "format_id" }.Select(k => MiniJson.Str(f, k) ?? "").Where(x => x.Length > 0)));
            }));
            int r = await Dialogs.Custom(this, "정보 · 형식 고르기", "아무것도 고르지 않으면 지금 설정대로 받습니다. 영상 하나와 소리 하나까지 고를 수 있습니다.", new[] { "받기", "닫기" }, b =>
            {
                var t = L.Bold(""); t.Text = inf.Title; b.Body.Children.Add(t); b.Body.Children.Add(Raw(string.Join(" · ", new[] { inf.Site, Fmt.Clock(inf.Duration) }.Where(x => x.Length > 0)), true)); b.Body.Children.Add(l);
                b.CanClose = x =>
                {
                    if (x != 0) return true; var c = l.CheckedRows.Select(y => (Dictionary<string, object>)y.Tag).ToList(); pick = null; if (c.Count == 0) return true; var vs = c.Where(f => Has(f, "vcodec")).ToList(); var au = c.Where(f => !Has(f, "vcodec")).ToList();
                    if (vs.Count > 1 || au.Count > 1 || vs.Count == 1 && au.Count == 1 && Has(vs[0], "acodec")) { _ = Dialogs.Info(b, "영상 하나와 소리 하나까지만 고를 수 있습니다."); return false; } onlyAudio = vs.Count == 0; pick = string.Join("+", vs.Concat(au).Select(f => MiniJson.Str(f, "format_id"))); if (vs.Count == 1 && au.Count == 0 && !Has(vs[0], "acodec")) pick += "+ba/" + pick; return true;
                };
            }, 760);
            return r == 0 && await AddUrls(new List<string> { url }, o => { if (pick != null) o.Set("format", pick).Set("audio", onlyAudio); }, inf);
        }

        // ───────────── 변환 ─────────────
        static HashSet<string> MediaExt => Fmt.MediaExt;
        static readonly int[] CvHeights = { 0, 2160, 1440, 1080, 720, 480, 360 }, CvFps = { 0, 60, 30, 24, 15 }, CvRates = { 0, 48000, 44100, 32000, 22050, 96000 };
        Control ConvertPage()
        {
            var (body, list, tools) = JobList(true); var o = new List<Control>(); bool video = Kit.GetBool("cv.video", false); var seg = new TSegment("음원으로", "영상으로") { SelectedIndex = video ? 1 : 0 }; seg.SelectedIndexChanged += (s, e) => { Kit.Set("cv.video", seg.SelectedIndex == 1); Later(); }; o.Add(seg);
            if (!video) { string f = Kit.Get("cv.afmt", "mp3"); o.Add(Combo(170, Fmt.CvAudio.Select(x => x.id).ToList(), k => Fmt.CvAudio.First(x => x.id == k).name, "cv.afmt", "mp3", Later)); if (!Fmt.Lossless(f)) o.Add(Combo(140, Fmt.Rates.Select(x => x.k).ToList(), k => Fmt.Rates.First(x => x.k == k).name, "cv.kbps", 0)); }
            else { string f = Kit.Get("cv.vfmt", "mp4"); o.Add(Combo(190, Fmt.CvVideo.Select(x => x.id).ToList(), k => Fmt.CvVideo.First(x => x.id == k).name, "cv.vfmt", "mp4", Later)); o.Add(Combo(140, CvHeights, h => h == 0 ? (f == "gif" ? "480p" : "원본 크기") : Fmt.HeightName(h), "cv.height", 0)); if (f != "gif") o.Add(Combo(150, new[] { 0, 1, 2 }, q => q == 0 ? "화질 높게" : q == 1 ? "화질 보통" : "크기 작게", "cv.quality", 1)); }
            o.Add(new TButton(Kit.Get("cv.start").Length > 0 || Kit.Get("cv.end").Length > 0 ? "자세히… (구간 켜짐)" : "자세히…", BtnKind.Normal, "settings", async () => { await ConvertMore(); RefreshPage(); })); o.Add(PresetButton(true));
            List<string> Picked() { var x = list.SelectedRows.Select(r => (Job)r.Tag).ToList(); if (x.Count == 0) x = Jobs.List(true).Where(j => j.State == JobState.Ready).ToList(); return x.Select(Media_).Where(f => f != null).Distinct().ToList(); }
            var top = new StackPanel { Spacing = 8, Children = {
                L.Row(new TButton("변환 시작", BtnKind.Primary, "play", () => _ = StartConvert(list.SelectedRows.Select(r => (Job)r.Tag).ToList())), new TButton("파일 추가…", BtnKind.Normal, "file", async () => { if (await Pick.Open(this, "변환할 파일을 고르세요", true, null, ("영상 · 음원", MediaExt.SelectMany(x => new[] { "*" + x, "*" + x.ToUpperInvariant() }).ToArray()), ("모든 파일", new[] { "*" })) is { Length: > 0 } f) AddFiles(f); }), new TButton("폴더 추가…", BtnKind.Normal, "folder", async () => { if (await Pick.Folder(this, "폴더 추가…", Opt.DlDir) is { } d) AddFiles(new[] { d }); }),
                    new TButton("나눠 담기…", BtnKind.Normal, "split", () => { var f = Picked(); _ = f.Count == 1 ? SplitFile(f[0]) : Dialogs.Info(this, "나눌 파일 하나를 추가하거나 목록에서 고르고 누르세요."); }), new TButton("하나로 합치기…", BtnKind.Normal, "compress", () => { var f = Picked(); _ = f.Count > 1 ? JoinFiles(f) : Dialogs.Info(this, "합칠 파일을 두 개 이상 추가하거나 목록에서 고르고 누르세요."); })), L.Row(o.ToArray()),
                L.Row(Lbl("저장 위치"), Opt.CvDir.Length == 0 ? L.Text("원본 파일 옆") : Raw(Tilde(Opt.CvDir)), new TButton("바꾸기…", BtnKind.Normal, "folder", async () => { if (await Pick.Folder(this, "저장 위치", Opt.CvDir.Length > 0 ? Opt.CvDir : Opt.DlDir) is { } d) { Opt.CvDir = d; RefreshPage(); } }), Opt.CvDir.Length > 0 ? new TButton("원본 옆에", BtnKind.Ghost, null, () => { Opt.CvDir = ""; RefreshPage(); }) : null), L.Row(tools) } };
            return FillPage("변환", "가진 파일이나 받은 파일을 다른 형식으로 바꿉니다. 원본은 그대로 두고 새 파일을 만듭니다.", body, top);
        }
        void AddFiles(string[] paths) => _ = AddFilesAsync(paths);
        async Task AddFilesAsync(string[] paths)
        {
            string bad = null; var files = await Task.Run(() =>
            {
                var l = new List<string>(); var o = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0, MaxRecursionDepth = 40 };
                foreach (var p in paths) if (File.Exists(p)) l.Add(Path.GetFullPath(p)); else if (Directory.Exists(p)) try { l.AddRange(new DirectoryInfo(p).EnumerateFiles("*", o).Where(f => f.LinkTarget == null && MediaExt.Contains(f.Extension) && !f.FullName.Contains("/.dncnow-")).Select(f => f.FullName).Take(5000).OrderBy(f => f, Comparer<string>.Create(TList.Natural))); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { bad = Kit.Why(ex); } return l;
            });
            if (bad != null) await Dialogs.Error(this, I18n.T("폴더를 읽지 못했습니다: ") + bad); var have = Jobs.List(true).Where(j => j.State == JobState.Ready).Select(j => j.Source).ToHashSet(); var js = files.Where(have.Add).Select(f => new Job { Convert = true, Source = f, Title = Path.GetFileName(f), State = JobState.Ready }).ToList();
            if (js.Count == 0) { if (files.Count == 0) await Dialogs.Info(this, "영상이나 음원 파일이 없습니다."); return; } Jobs.Add(js);
            if (Tools.Have(Tool.Ffmpeg)) _ = Task.Run(() => { foreach (var j in js.Take(500)) { if (j.State != JobState.Ready) continue; try { j.Detail = Media.Probe(j.Source, CancellationToken.None).Describe(); } catch (UserError ex) { j.Detail = ex.Message; } catch (Exception ex) { Kit.Log("정보 읽기: " + ex.Message); } j.Touch(); } });   // 크기 · 코덱 · 길이를 뒤에서 채움
        }
        async Task StartConvert(List<Job> sel)
        {
            var js = Jobs.List(true).Where(j => j.State == JobState.Ready).ToList(); if (sel.Any(j => j.State == JobState.Ready)) js = js.Where(sel.Contains).ToList(); if (js.Count == 0) { await Dialogs.Info(this, "먼저 변환할 파일을 추가하세요."); return; } if (!await Ready(Tool.Ffmpeg)) return;
            Opt o; try { o = Opt.Convert(); SetTimes(o, "cv."); } catch (UserError ex) { await Dialogs.Info(this, ex.Message); return; } foreach (var j in js) j.Opt = o.Copy(); foreach (var j in js) Jobs.Retry(j);
        }
        Task ConvertMore()
        {
            bool video = Kit.GetBool("cv.video", false); string f = Kit.Get("cv.vfmt", "mp4"); return Dialogs.Custom(this, "변환 자세히", "여기서 바꾼 것은 다음에 시작하는 변환부터 적용됩니다.", new[] { "닫기" }, b =>
            {
                var c = b.Body.Children; c.Add(Check("바꿀 필요가 없으면 다시 압축하지 않고 그대로 옮기기 (빠르고 화질 그대로)", "cv.copy", true));
                if (video && f != "gif") { c.Add(Hd("영상")); if (f is "mp4" or "mkv" or "mov") c.Add(L.Row(Lbl("영상 코덱"), Combo(220, new[] { "auto", "h264", "hevc", "av1" }, x => x == "auto" ? "자동 (H.264)" : x == "h264" ? "H.264" : x == "hevc" ? "HEVC (H.265)" : "AV1", "cv.codec", "auto"))); c.Add(L.Row(Lbl("인코딩"), Combo(300, new[] { "auto", "cpu" }, x => x == "auto" ? "GPU 를 쓰고, 안 되면 CPU" : "CPU 만 (느리지만 크기가 작음)", "cv.enc", "auto"))); }
                if (video) c.Add(L.Row(Lbl("초당 장면 수"), Combo(150, CvFps, x => x == 0 ? (f == "gif" ? "15" : "원본대로") : x.ToString(), "cv.fps", 0)));
                if (!video || f != "gif") { c.Add(Hd("소리")); if (video) c.Add(L.Row(Lbl("음질"), Combo(150, Fmt.Rates.Select(x => x.k).ToList(), k => k == 0 ? "자동" : Fmt.Rates.First(x => x.k == k).name, "cv.kbps", 0))); c.Add(L.Row(Lbl("샘플 레이트"), Combo(150, CvRates, x => x == 0 ? "원본대로" : (x / 1000.0).ToString("0.###") + " kHz", "cv.rate", 0))); c.Add(L.Row(Lbl("채널"), Combo(150, new[] { 0, 2, 1 }, x => x == 0 ? "원본대로" : x == 2 ? "스테레오" : "모노", "cv.ch", 0))); }
                c.Add(Hd("일부만 변환")); c.Add(Times("cv.")); if (Lab.On("target") && video && f is "mp4" or "mkv" or "mov") { c.Add(Hd("목표 크기")); var mb = new TNumber(0, 100000, (decimal)Kit.GetNum("cv.targetmb", 0)); mb.ValueChanged += (s, e) => Kit.Set("cv.targetmb", (double)mb.Value); c.Add(L.Row(mb, Lbl("MB (0 = 쓰지 않음)"))); }
                if (Lab.On("loud")) c.Add(L.Text("실험실의 '소리 크기 고르게 맞추기' 가 켜져 있습니다.", true)); b.CanClose = _ => Fine(b, () => SetTimes(new Opt(), "cv."));
            }, 600);
        }

        // ───────────── 도구 ─────────────
        void ToolBanner()
        {
            if (Updater.Pending != null) return; var miss = Tools.Missing; if (miss.Count > 0) { Banner(I18n.F("처음 한 번 필요한 도구를 받아야 합니다: {0}", string.Join(", ", miss.Select(Tools.Name))), ("도구 받기", () => _ = InstallTools(miss), true)); return; }
            var nu = Tools.All.Where(t => t != Tool.Ffmpeg && Tools.NewVersion(t) != null).ToList(); if (nu.Count > 0) Banner(I18n.F("도구 새 버전이 있습니다: {0}", string.Join(", ", nu.Select(t => Tools.Name(t) + " " + Tools.NewVersion(t)))), ("업데이트", () => _ = InstallTools(nu), true), ("나중에", () => Banner(null), false)); else Banner(null);
        }
        async Task<bool> InstallTools(IList<Tool> ts)
        {
            if (Jobs.RunningCount > 0) { await Dialogs.Info(this, "받기나 변환이 끝난 뒤에 도구를 바꿀 수 있습니다."); return false; } Jobs.Frozen = true; bool ok;   // 바꿔 끼우는 동안 새 작업을 시작하지 않음
            try { ok = await Dialogs.Progress(this, "도구 받기", (p, ct) => Task.Run(async () => { foreach (var t in ts) await Tools.Install(t, p, ct); }, ct)); } finally { Jobs.Frozen = false; } ToolBanner(); Jobs.Pump(); return ok;
        }
        /// <summary>도구가 없으면 물어보고 받음</summary>
        async Task<bool> Ready(params Tool[] need)
        {
            var miss = await Task.Run(() => need.Where(t => !Tools.Have(t)).ToList()); if (miss.Count == 0) return true;
            return await Dialogs.Confirm(this, I18n.F("이 일을 하려면 도구를 받아야 합니다: {0} (약 {1} MB)\n\n공식 GitHub 배포처에서 받아 SHA-256 값을 확인한 뒤 설치합니다.", string.Join(", ", miss.Select(Tools.Name)), miss.Sum(Tools.SizeMb)), "받기", "취소") && await InstallTools(miss) && need.All(Tools.Have);
        }
        void ToolsPage(StackPanel f)
        {
            Header(f, "도구", "DropIn 은 이름난 오픈소스 도구로 받고 바꿉니다. 공식 GitHub 배포처에서만 받고, SHA-256 값이 맞을 때만 설치합니다.");
            foreach (var x in Tools.All)
            {
                var c = new TCard(Tools.Name(x), Tools.What(x)); string ver = Tools.Version(x), nu = Tools.NewVersion(x), path = Tools.Path_(x); bool mine = Tools.Managed(x);
                c.Full(L.Color_(mine ? I18n.F("설치됨: {0}", ver ?? "?") + (nu != null ? " → " + I18n.F("새 버전 {0}", nu) : "") : path != null ? I18n.F("시스템에 있는 것을 쓰는 중: {0}", Path.GetFileName(path) + " " + Tools.SysVersion(x)) : "아직 없음", mine || path != null ? T.Good : T.Warn, true)); if (path != null) c.Full(Raw(Tilde(path), true));
                if (Tools.Unused(x) is { } un) c.Full(Raw(I18n.F("시스템의 {0} 은 쓰지 않습니다 — {1}", un.path + " " + un.ver, I18n.T(un.why)), true));
                c.Full(L.Row(new TButton(mine ? (nu != null ? "업데이트" : "다시 받기") : I18n.F("받기 ({0} MB)", Tools.SizeMb(x)), !Tools.Have(x) || nu != null ? BtnKind.Primary : BtnKind.Normal, "download", async () => { await InstallTools(new[] { x }); RefreshPage(); }), new TButton("배포처", BtnKind.Normal, "external", () => Kit.Open(Tools.Home(x))),
                    mine ? new TButton("지우기", BtnKind.Normal, "trash", async () => { if (Jobs.RunningCount > 0) { await Dialogs.Info(this, "받기나 변환이 끝난 뒤에 도구를 바꿀 수 있습니다."); return; } if (await Dialogs.Confirm(this, I18n.F("{0} 을(를) 지울까요? 필요하면 다시 받을 수 있습니다.", Tools.Name(x)), "지우기", danger: true)) { Tools.Remove(x); ToolBanner(); } }) : null, L.Text(I18n.T("라이선스") + ": " + Tools.Licence(x), true))); f.Children.Add(c);
            }
            f.Children.Add(new TCard("새 버전", "사이트는 자주 바뀝니다. 갑자기 받아지지 않으면 yt-dlp 부터 업데이트하세요.").Full(Check("하루에 한 번 새 버전 확인 (받기 전에 물어봄)", "tool.autocheck", true), L.Row(new TButton("지금 확인", BtnKind.Normal, "refresh", async () =>
            {
                Tools.Forget(); await Task.Run(Tools.LookAll); if (!Tools.All.Any(Tools.Managed)) { RefreshPage(); await Dialogs.Info(this, "DropIn 이 받은 도구가 아직 없습니다."); return; } bool any = false; if (!await Dialogs.Progress(this, "새 버전 확인", async (p, ct) => { p(-1, "확인 중…"); any = await Tools.Check(ct); })) return; RefreshPage(); if (any) ToolBanner(); else await Dialogs.Info(this, "모두 최신 버전입니다.");
            }))));
            f.Children.Add(new TCard("오픈소스 고지").Full(L.Text("도구마다 자기 라이선스가 있습니다. DropIn 은 도구를 고치지 않고 따로 실행만 합니다.", true), new TButton("고지 보기", BtnKind.Normal, "file", () => _ = NowApp.ShowNotices(this))));
        }

        // ───────────── 실험실 · 설정 ─────────────
        void LabsPage(StackPanel f)
        {
            Header(f, "실험실", "아직 다듬는 중인 기능입니다. 모두 기본으로 꺼져 있고, 꺼 두면 DropIn 동작에 아무 영향이 없습니다.");
            foreach (var (key, name, desc, risk) in Lab.All)
            {
                var c = new TCard(); var on = new TCheck(name) { Checked = Lab.On(key) }; on.CheckedChanged += (s, e) => { Lab.Set(key, on.Checked); if (key == "clip") ClipOn(); if (key is "cookies" or "skipdone") Later(); }; var r = L.Text(risk, true); r.Foreground = T.Warn; c.Full(on, L.Text(desc), r);
                if (key == "clip" && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 }) c.Full(L.Text("Wayland 에서는 데스크톱에 따라 이 창이 앞에 있을 때만 복사한 것을 알 수 있습니다. '붙여넣기' 단추는 언제나 됩니다.", true));
                if (key == "cookies" && Lab.On(key)) c.Full(L.Row(Raw(Tilde(Kit.Get("dl.cookies"))), new TButton("파일 고르기…", BtnKind.Normal, null, async () => { if (await Pick.Open(this, "쿠키 파일을 고르세요", false, null, ("cookies.txt", new[] { "*.txt" })) is { Length: > 0 } p) { Kit.Set("dl.cookies", p[0]); RefreshPage(); } }), new TButton("비우기", BtnKind.Ghost, null, () => { Kit.Set("dl.cookies", null); RefreshPage(); })));
                if (key == "skipdone" && Lab.On(key)) c.Full(L.Row(new TButton("기억 지우기", BtnKind.Normal, null, () => { Archive.Clear(); RefreshPage(); }), Lbl(I18n.F("{0}개 기억함", Archive.Load().Count)))); f.Children.Add(c);
            }
        }
        void More(StackPanel f)
        {
            f.Children.Add(new TCard("받기").Row("동시에 받기", Combo(160, new[] { 1, 2, 3, 4, 5 }, n => I18n.F("{0}개", n), "dl.parallel", 2, Jobs.Pump)).Row("한 파일을 나눠 받기", Combo(160, new[] { 1, 2, 4, 8, 16 }, n => n == 1 ? "나누지 않음" : I18n.F("{0}조각", n), "dl.fragments", 4)).Row("속도 제한", Combo(160, new[] { 0, 1, 2, 5, 10, 20, 50 }, n => n == 0 ? "없음" : n + " MB/s", "dl.limit", 0)));
            f.Children.Add(new TCard("변환").Row("동시에 변환", Combo(160, new[] { 1, 2, 3, 4 }, n => I18n.F("{0}개", n), "cv.parallel", 1, Jobs.Pump)).Full(Check("CPU 로 영상을 인코딩할 때 다른 프로그램에 양보하기 (낮은 우선순위)", "cv.low", true)));
            f.Children.Add(new TCard("알림 · 기록").Full(Check("다 끝나면 알림 보내기 (다른 창을 쓰고 있을 때)", "notify", true), new TButton("받기 · 변환 기록 모두 지우기", BtnKind.Normal, "trash", () => { foreach (bool b in new[] { false, true }) Jobs.Remove(Jobs.List(b).Where(j => !j.Active && j.State != JobState.Paused)); _ = Dialogs.Info(this, "기록을 지웠습니다. 받은 파일과 잠시 멈춘 것은 그대로 있습니다."); }), Rights()));
        }
        string _first; public override IEnumerable<WizardStep> WizardSteps()
        {
            yield return Wizard.Look(); yield return new WizardStep("저장 위치", "링크를 붙여 넣으면 영상 · 음원을 받고, 가진 파일은 다른 형식으로 바꿔 줍니다.", p => { _first ??= Opt.DlDir; var d = Raw(Tilde(_first), true); p.Children.Add(new TCard().Row("저장 위치", L.Row(d, new TButton("바꾸기…", BtnKind.Normal, "folder", async () => { if (await Pick.Folder(this, "저장 위치", _first) is { } x && Nix.CanWrite(x)) { _first = x; d.Text = Tilde(x); } }))).Full(Rights())); }, () => { if (_first != null && _first != Opt.DlDir) Opt.DlDir = _first; return Task.FromResult<string>(null); });
            yield return new WizardStep("필요한 도구", "쓸 만한 것이 이미 시스템에 있으면 그것을 씁니다. 없는 것은 시작한 뒤 창 위의 '도구 받기' 로 한 번에 받습니다.", p => { var c = new TCard(); foreach (var x in Tools.All) c.Full(L.Split(L.Stack(L.Bold(Tools.Name(x)), L.Text(Tools.What(x), true)), Tools.Have(x) ? L.Chip("있음", T.Good) : L.Chip(I18n.F("받기 ({0} MB)", Tools.SizeMb(x)), T.Warn))); p.Children.Add(c.Full(L.Text("각각 공식 GitHub 배포처에서 받고, SHA-256 값이 맞을 때만 설치합니다.", true))); });
            yield return Wizard.System_();
        }

        // ── 🧪 복사한 링크 알아채기 ──
        async Task<string> ReadClip() { try { return Clipboard == null ? null : await Clipboard.TryGetTextAsync(); } catch (Exception ex) { Kit.Log("클립보드 읽기: " + ex.Message); return null; } }
        void ClipOn()
        {
            if (Shot.On || !Lab.On("clip")) { _clip?.Dispose(); _clip = null; return; }
            _clip ??= new ClipWatch(() => Dispatcher.UIThread.Post(async () =>
            {
                await Task.Delay(120); if (IsActive) return; string text = await ReadClip(); if (text == null || text.Length > 2000 || text == _clipSeen) return; _clipSeen = text; var u = Fetch.Urls(text); if (u.Count == 0 || text.Trim().Contains(' ')) return;
                Banner(I18n.F("복사한 링크: {0}", u.Count == 1 ? Fetch.Host(u[0]) : I18n.F("{0}개", u.Count)), ("받기", () => { Banner(null); if (Page != "download") ShowPage("download"); _ = AddUrls(u); }, true), ("닫기", () => Banner(null), false));
            }));
        }
    }
}
