// 외부 도구 실행 (리눅스): 인자는 하나씩 그대로 (셸을 거치지 않음), 취소하면 자식까지 함께 끝냄. 앱이 갑자기 꺼지면 도구도 함께 꺼짐 (Child)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using NowKit;

namespace DNCNow
{
    /// <summary>사용자에게 그대로 보여 줄 오류 (한국어 원문 → 화면에서 번역)</summary>
    public sealed class UserError : Exception { public readonly string Detail; public UserError(string msg, string detail = null) : base(msg) { Detail = detail; } }

    public static class Proc
    {
        /// <summary>도구를 켜 줄 우리 실행 파일 (dotnet 으로 돌리는 시험 때는 없음)</summary>
        static readonly string Self = Path.GetFileName(Environment.ProcessPath) == Kit.Meta.Cmd ? Environment.ProcessPath : null;
        /// <summary>실행하고 끝날 때까지 기다림. 취소하면 자식까지 끝내고 OperationCanceledException</summary>
        public static int Run(string exe, IEnumerable<string> args, string cwd, Action<string> onOut, Action<string> onErr, CancellationToken ct, bool low = false)
        {
            ct.ThrowIfCancellationRequested(); var l = args.ToList(); if (l.Any(a => a.IndexOf('\0') >= 0)) throw new UserError("이름에 쓸 수 없는 글자가 있습니다.");
            var psi = Self != null ? Kit.Psi(Self, new[] { Child.Verb, Environment.ProcessId.ToString(), low ? "10" : "0", exe }.Concat(l)) : Kit.Psi(exe, l); psi.WorkingDirectory = cwd ?? Path.GetDirectoryName(exe);
            psi.RedirectStandardInput = psi.RedirectStandardOutput = psi.RedirectStandardError = true; psi.StandardOutputEncoding = psi.StandardErrorEncoding = new UTF8Encoding(false); var env = psi.Environment;
            env["PYTHONUTF8"] = "1"; env["PYTHONIOENCODING"] = "utf-8"; env["YTDLP_NO_PLUGINS"] = "1"; env["NO_COLOR"] = "1"; env["DENO_NO_UPDATE_CHECK"] = "1"; env["LC_NUMERIC"] = "C"; foreach (var k in new[] { "PYTHONPATH", "PYTHONHOME", "PYTHONSTARTUP" }) env.Remove(k);
            // 앱이 받은 FFmpeg 도 배포판마다 다른 자리의 그래픽 드라이버를 찾게
            if (!env.ContainsKey("LIBVA_DRIVERS_PATH")) env["LIBVA_DRIVERS_PATH"] = "/usr/lib/x86_64-linux-gnu/dri:/usr/lib/aarch64-linux-gnu/dri:/usr/lib64/dri:/usr/lib/dri";
            using var p = new Process { StartInfo = psi }; p.OutputDataReceived += (s, e) => { if (e.Data != null) onOut?.Invoke(e.Data); }; p.ErrorDataReceived += (s, e) => { if (e.Data != null) onErr?.Invoke(e.Data); };
            p.Start(); try { p.StandardInput.Close(); } catch (IOException) { } p.BeginOutputReadLine(); p.BeginErrorReadLine();
            using (ct.Register(() => { try { p.Kill(true); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { } })) p.WaitForExit();
            ct.ThrowIfCancellationRequested(); return p.ExitCode;
        }
        /// <summary>출력 전체 받기</summary>
        public static int Capture(string exe, IEnumerable<string> args, string cwd, out string output, out string error, CancellationToken ct)
        {
            var o = new StringBuilder(); var er = new StringBuilder(); int c = Run(exe, args, cwd, l => { lock (o) o.AppendLine(l); }, l => { lock (er) er.AppendLine(l); }, ct); lock (o) output = o.ToString(); lock (er) error = er.ToString(); return c;
        }
    }

    /// <summary>도구로 바뀌기 직전의 우리 프로세스: '부모가 죽으면 나도 끝' 을 걸고 그 자리에서 도구로 바뀜 (Windows 판의 작업 개체와 같은 구실)</summary>
    static unsafe class Child
    {
        public const string Verb = "--tool";
        [DllImport("libc")] static extern int prctl(int op, ulong a, ulong b, ulong c, ulong d); [DllImport("libc")] static extern int getppid(); [DllImport("libc")] static extern int nice(int n); [DllImport("libc")] static extern IntPtr signal(int s, IntPtr h); [DllImport("libc", SetLastError = true)] static extern int execv(byte* path, byte** argv);
        static byte* C(string s) { var b = Encoding.UTF8.GetBytes(s); var p = (byte*)NativeMemory.Alloc((nuint)b.Length + 1); b.CopyTo(new Span<byte>(p, b.Length)); p[b.Length] = 0; return p; }
        /// <summary>--tool 부모 양보 실행파일 인자…</summary>
        public static int Exec(string[] a)
        {
            prctl(1, 9, 0, 0, 0); if (getppid() != int.Parse(a[1])) return 1; if (a[2] != "0") nice(int.Parse(a[2])); signal(13, IntPtr.Zero); int n = a.Length - 3; var v = (byte**)NativeMemory.Alloc((nuint)(n + 1) * (nuint)sizeof(byte*)); for (int i = 0; i < n; i++) v[i] = C(a[i + 3]); v[n] = null;
            execv(v[0], v); Console.Error.WriteLine(a[3] + ": " + Marshal.GetLastPInvokeErrorMessage()); return 127;
        }
    }

    public static class Files
    {
        /// <summary>읽고 쓸 권한이 있는 장치 파일인지</summary>
        public static bool CanUse(string p) { try { using var h = File.OpenHandle(p, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite); return true; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException) { return false; } }
        /// <summary>데스크톱이 정한 다운로드 폴더 (한글 리눅스는 '다운로드')</summary>
        public static string Downloads
        {
            get
            {
                try
                {
                    string f = Path.Combine(Kit.ConfigHome, "user-dirs.dirs");
                    if (File.Exists(f)) foreach (var l in File.ReadLines(f)) if (l.TrimStart().StartsWith("XDG_DOWNLOAD_DIR=")) { string v = l.Substring(l.IndexOf('=') + 1).Trim().Trim('"').Replace("$HOME", Kit.Home).TrimEnd('/'); if (v.StartsWith('/') && v != Kit.Home.TrimEnd('/')) return v; }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                return Path.Combine(Kit.Home, "Downloads");
            }
        }
        static readonly Dictionary<string, bool> _strict = new();
        /// <summary>그 폴더의 디스크가 Windows 이름만 받는지 (USB 의 vfat · exfat, NTFS, 공유 폴더). 리눅스 디스크면 'a:b?' 같은 이름도 그대로 씀</summary>
        public static bool Strict(string dir)
        {
            string d = Path.GetFullPath(dir); while (d != null && !Directory.Exists(d)) d = Path.GetDirectoryName(d); if (d == null) return false; lock (_strict) if (_strict.TryGetValue(d, out var k)) return k; bool s = true;
            try
            {
                string f = new DriveInfo(d).DriveFormat ?? ""; s = f.ToLowerInvariant() is "msdos" or "vfat" or "exfat" or "ntfs" or "ntfs3" or "fuseblk" or "cifs" or "smb" or "smb2" or "smb3" or "v9fs" or "9p";
                if (!s) { string t = Path.Combine(d, ".dropin:?" + Guid.NewGuid().ToString("N").Substring(0, 6)); File.WriteAllBytes(t, Array.Empty<byte>()); s = !File.Exists(t); File.Delete(t); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            lock (_strict) _strict[d] = s; return s;
        }
        public static string Safe(string name, int max = 120)
        {
            // 폴더 이름은 어느 디스크로 옮겨도 되게 늘 Windows 규칙까지 지킴
            var s = new string((name ?? "").Select(c => c < 32 || c == 127 || "/\\:*?\"<>|".IndexOf(c) >= 0 ? '_' : c).ToArray()).Trim().TrimEnd('.', ' '); if (s.Length > max) s = s.Substring(0, char.IsHighSurrogate(s[max - 1]) ? max - 1 : max);
            while (Encoding.UTF8.GetByteCount(s) > 200) s = s.Substring(0, s.Length - (char.IsLowSurrogate(s[^1]) ? 2 : 1)); s = s.TrimEnd('.', ' '); string b = s.Split('.')[0].ToUpperInvariant();
            return s.Length == 0 || b is "CON" or "PRN" or "AUX" or "NUL" || b.Length == 4 && (b.StartsWith("COM") || b.StartsWith("LPT")) && char.IsDigit(b[3]) ? "_" + s : s;
        }
        public static void Drop(string dir) { if (string.IsNullOrEmpty(dir)) return; for (int i = 0; i < 6; i++) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(150); } } }
        /// <summary>받을 폴더 안에 숨긴 작업 폴더를 만듦 (같은 디스크라 끝나면 옮기기가 즉시, 취소하면 통째로 지움)</summary>
        public static string Work(string target, string id)
        {
            string d = Path.Combine(target, ".dncnow-" + id); try { Directory.CreateDirectory(d); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ArgumentException or NotSupportedException) { throw new UserError((ex.HResult & 0xFFFF) == 28 ? "저장할 드라이브에 남은 공간이 없습니다." : "저장 위치에 쓸 수 없습니다. 다른 폴더를 고르세요.", ex.Message); } return d;
        }
        /// <summary>그 폴더에 더 쓸 수 있는 크기 (모르면 -1)</summary>
        public static double Free(string dir) { try { return new DriveInfo(dir).AvailableFreeSpace; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return -1; } }
        /// <summary>여러 파일을 새 폴더 하나에 담아 저장 위치로. 같은 이름의 폴더가 있으면 번호를 붙임</summary>
        public static List<string> PublishDir(IList<string> files, string name, string target)
        {
            lock (MoveLock)
            {
                Directory.CreateDirectory(target); string d = Path.Combine(target, name); for (int n = 2; Nix.Stat(d) != null; n++) d = Path.Combine(target, name + " (" + n + ")");
                Directory.CreateDirectory(d); var r = new List<string>(); foreach (var f in files) { var to = Path.Combine(d, Path.GetFileName(f)); File.Move(f, to); r.Add(to); } return r;
            }
        }
        static readonly object MoveLock = new();
        /// <summary>작업 폴더의 결과를 저장 위치로. 같은 이름이 있으면 전부 같은 번호를 붙임 (덮어쓰지 않음: 다른 프로그램이 그 사이에 만들어도)</summary>
        public static List<string> Publish(IList<string> files, string mainBase, string target)
        {
            lock (MoveLock)
            {
                Directory.CreateDirectory(target); int k = 1; var r = new List<string>();
                string Name(string f, int n)
                {
                    string fn = Path.GetFileName(f); if (n == 1) return Path.Combine(target, fn); string tag = " (" + n + ")", stem = fn.StartsWith(mainBase, StringComparison.Ordinal) ? mainBase : Path.GetFileNameWithoutExtension(fn), ext = fn.Substring(stem.Length);
                    while (Encoding.UTF8.GetByteCount(stem + tag + ext) > 250 && stem.Length > 1) stem = stem.Substring(0, stem.Length - (char.IsLowSurrogate(stem[^1]) ? 2 : 1)); return Path.Combine(target, stem + tag + ext);
                }
                bool Taken(string p) => Nix.Stat(p) != null;
                while (files.Any(f => Taken(Name(f, k)))) k++;
                foreach (var f in files) { int n = k; while (!Nix.RenameNew(f, Name(f, n))) n++; r.Add(Name(f, n)); } return r;
            }
        }
    }
}
