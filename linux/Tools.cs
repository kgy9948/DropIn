// 외부 도구 (리눅스): yt-dlp · FFmpeg · Deno.  앱이 받은 것 → 시스템에 있고 충분히 새 것 → 없으면 받자고 함
//  · 공식 GitHub 릴리스에서만 받고, 같은 릴리스의 SHA-256 목록과 맞고 이 컴퓨터에서 정말 켜질 때만 설치. 관리자 권한은 쓰지 않음
//  · 자리: ~/.local/share/DropIn/tools
using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NowKit;

namespace DNCNow
{
    public enum Tool { YtDlp, Ffmpeg, Deno }

    public static class Tools
    {
        public static readonly Tool[] All = { Tool.YtDlp, Tool.Ffmpeg, Tool.Deno };
        public static string Name(Tool t) => t == Tool.YtDlp ? "yt-dlp" : t == Tool.Ffmpeg ? "FFmpeg" : "Deno";
        public static string What(Tool t) => t == Tool.YtDlp ? "링크에서 영상 · 음원을 받습니다 (유튜브 등 1,000곳이 넘는 사이트)" : t == Tool.Ffmpeg ? "형식을 바꾸고, 영상과 소리를 하나로 합칩니다" : "유튜브의 화질 목록을 빠짐없이 읽는 데 필요합니다";
        public static string Licence(Tool t) => t == Tool.YtDlp ? "Unlicense" : t == Tool.Ffmpeg ? "GPL-3.0" : "MIT";
        public static string Home(Tool t) => t == Tool.YtDlp ? "https://github.com/yt-dlp/yt-dlp" : t == Tool.Ffmpeg ? "https://github.com/BtbN/FFmpeg-Builds" : "https://github.com/denoland/deno";
        public static int SizeMb(Tool t) => t == Tool.YtDlp ? 35 : t == Tool.Ffmpeg ? 65 : 45;
        static bool Arm => Kit.Arch == "arm64";

        public static string Root => _root ??= Path.Combine(Kit.Private(Kit.Moved(Kit.DataHome, Kit.Meta.Name)), "tools"); static string _root;
        public static string Cache => Kit.CacheDir;
        static string Dir(Tool t) => Path.Combine(Root, t == Tool.YtDlp ? "yt-dlp" : t == Tool.Ffmpeg ? "ffmpeg" : "deno");
        static string Rel(Tool t) => t == Tool.YtDlp ? Arm ? "yt-dlp_linux_aarch64" : "yt-dlp_linux" : t == Tool.Ffmpeg ? "bin/ffmpeg" : "deno";
        static string Exe(Tool t) => Path.Combine(Dir(t), Rel(t));
        public static bool Managed(Tool t) => File.Exists(Exe(t));

        // ── 시스템에 있는 것: 쓸 만한지 한 번 확인하고, 그 파일이 바뀔 때까지 기억 ──
        sealed class Found { public string Path, Ver, Bad; } static readonly Dictionary<Tool, Found> _sys = new(); static readonly object SysLock = new();
        static Found Sys(Tool t)
        {
            lock (SysLock)
            {
                if (_sys.TryGetValue(t, out var f)) return f; f = null;
                foreach (var n in t == Tool.YtDlp ? new[] { "yt-dlp" } : t == Tool.Ffmpeg ? new[] { "ffmpeg" } : new[] { "deno", "node", "nodejs" })
                {
                    string p = Kit.Which(n); if (p == null) continue; var x = Look(t, n, p); if (f == null || x.Bad == null) f = x; if (f.Bad == null) break;
                }
                return _sys[t] = f;
            }
        }
        static Found Look(Tool t, string n, string p)
        {
            string key = "sys." + n, sig; try { var i = new FileInfo(p); sig = p + "|" + (i.ResolveLinkTarget(true) ?? i).LastWriteTimeUtc.Ticks + "|2"; } catch (IOException) { sig = p; }
            var old = Kit.Get(key).Split('\n'); var x = new Found { Path = p }; if (old.Length == 3 && old[0] == sig) { x.Ver = old[1]; x.Bad = old[2]; } else { Kit.Run(p, new[] { t == Tool.Ffmpeg ? "-version" : "--version" }, out var o, 20000); (x.Ver, x.Bad) = Judge(t, n, p, o ?? ""); Kit.Set(key, sig + "\n" + x.Ver + "\n" + x.Bad); }
            // 사이트가 자주 바뀌므로 두 달이 넘은 yt-dlp 는 쓰지 않음 (날마다 다시 셈)
            if (t == Tool.YtDlp && x.Bad == "" && !(Regex.Match(x.Ver, @"^(\d{4})\.(\d\d)\.(\d\d)") is { Success: true } m && DateTime.TryParse(m.Groups[1].Value + "-" + m.Groups[2].Value + "-" + m.Groups[3].Value, out var d) && (DateTime.UtcNow - d).TotalDays < 60)) x.Bad = "너무 오래됐습니다";
            if (x.Bad == "") x.Bad = null; return x;
        }
        static (string ver, string bad) Judge(Tool t, string n, string p, string o)
        {
            if (t == Tool.YtDlp) { var m = Regex.Match(o, @"\d{4}\.\d\d\.\d\d[\w.]*"); return m.Success ? (m.Value, "") : ("?", "켜지지 않습니다"); }
            if (t == Tool.Deno) { var m = Regex.Match(o, @"(\d+)\.(\d+)\.\d+"); if (!m.Success) return ("?", "켜지지 않습니다"); int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value); return (m.Value, n == "deno" ? a > 2 || a == 2 && b >= 3 ? "" : "너무 오래됐습니다" : a >= 22 ? "" : "너무 오래됐습니다"); }
            {
                var m = Regex.Match(o, @"ffmpeg version n?(?:\d+:)?(\d+)\.(\d+)[\w.\-]*"); string v = m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value : Regex.IsMatch(o, "ffmpeg version") ? "git" : "?"; if (v == "?") return (v, "켜지지 않습니다");
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(p), "ffprobe"))) return (v, "ffprobe 가 없습니다"); if (m.Success && (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)).CompareTo((5, 1)) < 0) return (v, "너무 오래됐습니다");
                // 배포판에 따라 특허 때문에 H.264 등을 뺀 FFmpeg 이 들어 있음
                Kit.Run(p, new[] { "-hide_banner", "-encoders" }, out var e, 20000); Kit.Run(p, new[] { "-hide_banner", "-filters" }, out var fl, 20000);
                var miss = new[] { "libx264", "libx265", "libsvtav1", "libvpx-vp9", "libmp3lame", "libvorbis", "libopus" }.Where(k => !Regex.IsMatch(e ?? "", @"^\s*[VA][\w.]{5}\s+" + Regex.Escape(k) + @"\s", RegexOptions.Multiline)).ToList(); if (!Regex.IsMatch(fl ?? "", @"\szscale\s")) miss.Add("zscale");
                return (v, miss.Count == 0 ? "" : "빠진 기능이 있습니다: " + string.Join(", ", miss));
            }
        }
        /// <summary>시스템에 있지만 쓰지 않는 까닭 (없으면 null)</summary>
        public static (string path, string ver, string why)? Unused(Tool t) => !Managed(t) && Sys(t) is { Bad: not null } f ? (f.Path, f.Ver, f.Bad) : null;
        public static string SysVersion(Tool t) => Managed(t) ? null : Sys(t)?.Ver;
        public static void LookAll() { foreach (var t in All) Sys(t); }
        /// <summary>시스템 꾸러미가 바뀌었을 수 있으니 다시 봄</summary>
        public static void Forget() { lock (SysLock) _sys.Clear(); }

        /// <summary>쓸 실행 파일 (앱이 받은 것 → 시스템의 쓸 만한 것 → 없으면 null)</summary>
        public static string Path_(Tool t) => Managed(t) ? Exe(t) : Sys(t) is { Bad: null } f ? f.Path : null;
        public static string Ffprobe { get { var f = Path_(Tool.Ffmpeg); return f == null ? null : Path.Combine(Path.GetDirectoryName(f), "ffprobe"); } }
        public static bool Have(Tool t) => Path_(t) != null;
        public static List<Tool> Missing => All.Where(t => !Have(t)).ToList();
        public static void Need(params Tool[] ts) { foreach (var t in ts) if (!Have(t)) throw new UserError(I18n.F("{0} 이(가) 필요합니다. '도구' 에서 받아 주세요.", Name(t))); }

        // ── 버전 ──
        static string VerFile(Tool t) => Path.Combine(Dir(t), "dropin-version.txt");
        public static string Version(Tool t) { try { return Managed(t) && File.Exists(VerFile(t)) ? File.ReadAllLines(VerFile(t))[0].Trim() : null; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IndexOutOfRangeException) { return null; } }
        public static string NewVersion(Tool t) { var v = Kit.Get("tool.new." + t); return !string.IsNullOrEmpty(v) && Managed(t) && v != Version(t) ? v : null; }

        // ── 받기 ──
        static HttpClient Http { get { if (_http != null) return _http; var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; h.DefaultRequestHeaders.UserAgent.ParseAdd("DropIn"); return _http = h; } } static HttpClient _http;
        static string YtRepo => Labs.On("nightly") ? "yt-dlp/yt-dlp-nightly-builds" : "yt-dlp/yt-dlp";
        const string Offline = "도구 배포처에 연결하지 못했습니다. 인터넷 연결을 확인하세요.", NoSum = "도구의 확인 값(SHA-256)을 찾지 못했습니다.";
        static async Task<string> Text(string url, CancellationToken ct)
        {
            using var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(30000);
            try { using var r = await Http.GetAsync(url, c.Token).ConfigureAwait(false); r.EnsureSuccessStatusCode(); return await r.Content.ReadAsStringAsync(c.Token).ConfigureAwait(false); } catch (Exception ex) when (!ct.IsCancellationRequested) { throw new UserError(Offline, ex.GetBaseException().Message); }
        }
        /// <summary>releases/latest 가 가리키는 태그 (GitHub API 를 쓰지 않아 요청 한도와 무관)</summary>
        static async Task<string> LatestTag(string repo, CancellationToken ct)
        {
            using var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(30000);
            try { using var r = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Head, "https://github.com/" + repo + "/releases/latest"), c.Token).ConfigureAwait(false); r.EnsureSuccessStatusCode(); var m = Regex.Match(r.RequestMessage.RequestUri.AbsolutePath, @"/releases/tag/([\w.\-]+)$"); if (m.Success) return m.Groups[1].Value; }
            catch (Exception ex) when (!ct.IsCancellationRequested) { throw new UserError(Offline, ex.GetBaseException().Message); }
            throw new UserError("도구의 최신 버전을 찾지 못했습니다.");
        }
        sealed class Pack { public string Ver, Url, Sha; }
        static async Task<Pack> Resolve(Tool t, CancellationToken ct)
        {
            if (t == Tool.YtDlp)
            {
                string f = Rel(t) + ".zip", tag = await LatestTag(YtRepo, ct).ConfigureAwait(false), b = "https://github.com/" + YtRepo + "/releases/download/" + tag + "/"; var m = Regex.Match(await Text(b + "SHA2-256SUMS", ct).ConfigureAwait(false), @"^([0-9a-f]{64})\s+\*?" + Regex.Escape(f) + @"\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                return m.Success ? new Pack { Ver = tag, Url = b + f, Sha = m.Groups[1].Value } : throw new UserError(NoSum);
            }
            if (t == Tool.Deno)
            {
                string tag = await LatestTag("denoland/deno", ct).ConfigureAwait(false), u = "https://github.com/denoland/deno/releases/download/" + tag + "/deno-" + (Arm ? "aarch64" : "x86_64") + "-unknown-linux-gnu.zip"; var m = Regex.Match(await Text(u + ".sha256sum", ct).ConfigureAwait(false), @"\b[0-9a-fA-F]{64}\b");
                return m.Success ? new Pack { Ver = tag.TrimStart('v'), Url = u, Sha = m.Value } : throw new UserError(NoSum);
            }
            // FFmpeg: 정식 가지(n9.1 …) 중 가장 높은 것의 공유 라이브러리 빌드 (ffmpeg 와 ffprobe 가 라이브러리를 함께 써서 작음)
            const string bt = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/";
            var best = Regex.Matches(await Text(bt + "checksums.sha256", ct).ConfigureAwait(false), @"^([0-9a-f]{64})\s+\*?(ffmpeg-n(\d+\.\d+)-latest-linux" + (Arm ? "arm" : "") + @"64-gpl-shared-\3\.tar\.xz)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).OrderByDescending(x => new Version(x.Groups[3].Value)).FirstOrDefault();
            return best != null ? new Pack { Ver = best.Groups[3].Value + " (" + best.Groups[1].Value.Substring(0, 8) + ")", Url = bt + best.Groups[2].Value, Sha = best.Groups[1].Value } : throw new UserError(NoSum);
        }
        static async Task Fetch(string url, string file, Action<double, string> prog, string name, CancellationToken ct)
        {
            try
            {
                using var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false); r.EnsureSuccessStatusCode(); long total = r.Content.Headers.ContentLength ?? 0, got = 0, last = 0; var buf = new byte[1 << 17];
                using var s = await r.Content.ReadAsStreamAsync(ct).ConfigureAwait(false); using var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None);
                while (true)
                {
                    using var c = CancellationTokenSource.CreateLinkedTokenSource(ct); c.CancelAfter(60000); int n; try { n = await s.ReadAsync(buf, c.Token).ConfigureAwait(false); } catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new IOException("timeout"); }   // 60초 동안 한 바이트도 안 오면 멈춘 것으로 봄
                    if (n == 0) break; f.Write(buf, 0, n); got += n; if (Environment.TickCount64 - last > 120) { last = Environment.TickCount64; prog?.Invoke(total > 0 ? (double)got / total : -1, I18n.F("{0} 받는 중… {1} / {2}", name, Kit.Size(got), Kit.Size(total))); }
                }
                if (total > 0 && got != total) throw new IOException("incomplete");
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) == 28) { throw new UserError("저장할 드라이브에 남은 공간이 없습니다.", ex.Message); }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested) { throw new UserError(I18n.F("{0} 을(를) 받지 못했습니다. 인터넷 연결을 확인하고 다시 시도하세요.", name), ex.GetBaseException().Message); }
        }
        static string Sha(string file) { using var f = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(f)); }

        /// <summary>압축 안의 이름 → 설치할 이름 (null = 쓰지 않음)</summary>
        static string Want(Tool t, string n)
        {
            n = n.Replace('\\', '/').TrimStart('.', '/'); if (n.EndsWith('/') || n.Length == 0) return null; if (t != Tool.Ffmpeg) return n; int i = n.IndexOf('/'); if (i < 0) return null; n = n.Substring(i + 1);   // 맨 위 폴더를 벗김
            return n == "LICENSE.txt" || n is "bin/ffmpeg" or "bin/ffprobe" || n.StartsWith("lib/") && Regex.IsMatch(n, @"^lib/[\w.+\-]+\.so[\d.]*$") ? n : null;
        }
        static string Inside(string stage, string rel) { string to = Path.GetFullPath(Path.Combine(stage, rel)); return to.StartsWith(Path.GetFullPath(stage) + "/", StringComparison.Ordinal) ? to : throw new UserError("압축 파일의 경로가 올바르지 않습니다."); }
        static void Unpack(Tool t, string file, string stage, CancellationToken ct)
        {
            if (t != Tool.Ffmpeg)
            {
                using var z = ZipFile.OpenRead(file); foreach (var e in z.Entries) { ct.ThrowIfCancellationRequested(); if (Want(t, e.FullName) is not { } rel) continue; string to = Inside(stage, rel); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (((e.ExternalAttributes >> 16) & 0xF000) == 0xA000) { using var r = new StreamReader(e.Open()); Link(stage, to, r.ReadToEnd()); } else e.ExtractToFile(to, true); } return;
            }
            using var raw = File.OpenRead(file); using var xz = new SharpCompress.Compressors.Xz.XZStream(raw); using var tar = new TarReader(xz);
            while (tar.GetNextEntry() is { } e)
            {
                ct.ThrowIfCancellationRequested(); if (Want(t, e.Name) is not { } rel) continue; string to = Inside(stage, rel); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (e.EntryType == TarEntryType.SymbolicLink) Link(stage, to, e.LinkName); else if (e.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile) e.ExtractToFile(to, true);
            }
        }
        static void Link(string stage, string at, string to) { Inside(stage, Path.GetRelativePath(stage, Path.Combine(Path.GetDirectoryName(at), to))); File.CreateSymbolicLink(at, to); }

        static readonly SemaphoreSlim One = new(1, 1);
        /// <summary>받아서 확인하고 설치 (업데이트도 같은 길)</summary>
        public static async Task Install(Tool t, Action<double, string> prog, CancellationToken ct)
        {
            await One.WaitAsync(ct).ConfigureAwait(false); string name = Name(t), dir = Dir(t), stage = dir + ".new", zip = Path.Combine(Root, t + ".part");
            try
            {
                Directory.CreateDirectory(Root); Pack p;
                for (int tryN = 0; ; tryN++)
                {
                    prog?.Invoke(0, I18n.F("{0} 최신 버전 확인 중…", name)); p = await Resolve(t, ct).ConfigureAwait(false); await Fetch(p.Url, zip, prog, name, ct).ConfigureAwait(false); prog?.Invoke(1, I18n.F("{0} 확인 중… (SHA-256)", name));
                    string got = Sha(zip); if (string.Equals(got, p.Sha, StringComparison.OrdinalIgnoreCase)) break; File.Delete(zip); Kit.Log(name + " SHA-256 불일치: " + got);
                    if (tryN >= 1) throw new UserError(I18n.F("{0} 파일이 배포처의 확인 값(SHA-256)과 달라 설치하지 않았습니다. 잠시 뒤 다시 시도하세요.", name));   // 매일 새로 올라오는 순간일 수 있어 한 번은 다시
                }
                prog?.Invoke(1, I18n.F("{0} 푸는 중…", name)); Files.Drop(stage); Directory.CreateDirectory(stage); Unpack(t, zip, stage, ct); string exe = Path.Combine(stage, Rel(t)); if (!File.Exists(exe)) throw new UserError(I18n.F("{0} 압축 파일에 실행 파일이 없습니다.", name));
                foreach (var x in t == Tool.Ffmpeg ? new[] { exe, Path.Combine(stage, "bin/ffprobe") } : new[] { exe }) File.SetUnixFileMode(x, File.GetUnixFileMode(x) | UnixFileMode.UserExecute | UnixFileMode.UserRead);
                // 정말 켜지는지 (오래된 배포판이면 glibc 가 모자랄 수 있음): 안 되면 쓰던 것을 그대로 둠
                if (Kit.Run(exe, new[] { t == Tool.Ffmpeg ? "-version" : "--version" }, out var said, 60000) != 0) throw new UserError(I18n.F("{0} 이(가) 이 배포판에서 켜지지 않습니다. 배포판의 꾸러미로 설치해 보세요.", name), said?.Trim());
                File.WriteAllText(Path.Combine(stage, "dropin-version.txt"), p.Ver + "\n" + p.Url + "\nsha256 " + p.Sha.ToLowerInvariant() + "\n");
                // 바꿔 끼우기 (옛 것은 새 것이 자리 잡은 뒤에 지움)
                string old = dir + ".old"; Files.Drop(old); if (Directory.Exists(dir)) Directory.Move(dir, old); try { Directory.Move(stage, dir); } catch { if (Directory.Exists(old) && !Directory.Exists(dir)) Directory.Move(old, dir); throw; } Files.Drop(old);
                Kit.Set("tool.new." + t, null); Kit.Log(name + " " + p.Ver + " 설치함");
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) == 28) { throw new UserError("저장할 드라이브에 남은 공간이 없습니다.", ex.Message); }
            finally { try { File.Delete(zip); } catch (IOException) { } Files.Drop(stage); One.Release(); Changed?.Invoke(); }
        }
        public static event Action Changed;

        /// <summary>새 버전 확인 (받지는 않음)</summary>
        public static async Task<bool> Check(CancellationToken ct)
        {
            bool any = false; foreach (var t in All.Where(Managed)) { var p = await Resolve(t, ct).ConfigureAwait(false); bool nu = p.Ver != Version(t); Kit.Set("tool.new." + t, nu ? p.Ver : null); any |= nu; }
            Kit.Set("tool.checked", DateTime.UtcNow.ToString("o")); Changed?.Invoke(); return any;
        }
        public static bool CheckDue => Kit.GetBool("tool.autocheck", true) && (!DateTime.TryParse(Kit.Get("tool.checked"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) || (DateTime.UtcNow - d).TotalHours > 20);
        public static void Remove(Tool t) { Files.Drop(Dir(t)); Changed?.Invoke(); }
    }
}
