// DropIn — 리눅스. 명령줄은 ../src/Command.cs (Windows 판과 같은 코드)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NowKit;
using NowKit.UI;

namespace DNCNow
{
    static partial class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 3 && args[0] == Child.Verb) return Child.Exec(args);
            var meta = new AppMeta
            {
                Name = "DropIn", OldNames = new[] { "DNCNow" }, Repo = "kgy9948/DropIn", Brand = System.Drawing.Color.FromArgb(0xD1, 0x36, 0x4A), BrandDark = System.Drawing.Color.FromArgb(0xDF, 0x74, 0x82), DescKo = "영상 · 음원 다운로드와 변환", DescEn = "Download and convert video and audio",
                UpdateKo = "DropIn 창이 닫혔다가 다시 열립니다. 받기나 변환이 끝난 뒤에 하세요. 받아 둔 도구(yt-dlp · FFmpeg · Deno)는 그대로 씁니다.", UpdateEn = "The DropIn window closes and reopens. Do this after downloads and conversions finish. The tools you already have (yt-dlp, FFmpeg, Deno) are kept.",
                Categories = "AudioVideo;Network;", Boot = () => (BootScene.Light, BootScene.Dark, BootScene.Ms, BootScene.Parts),
            };
            return NowApp.Run(args, meta, () => { if (Shot.On) Demo.Fill(); else Jobs.Load(); return new MainWindow(); }, (cmd, a) =>
            {
                var cts = new CancellationTokenSource(); Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); }; using var term = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, c => { c.Cancel = true; cts.Cancel(); });
                try { return Command(cmd, a, cts.Token); } catch (UserError ex) { Cli.ProgressEnd(); Cli.Err(ex.Message); if (!string.IsNullOrEmpty(ex.Detail)) Console.Error.WriteLine("  " + ex.Detail.Trim().Replace("\n", "\n  ")); return 1; }
            }, Help);
        }
        static string Notices() { using var s = typeof(Program).Assembly.GetManifestResourceStream("THIRD-PARTY.txt"); return s == null ? "" : new StreamReader(s, Encoding.UTF8).ReadToEnd(); }
    }

    /// <summary>(검수용) --shot 의 지어낸 자료</summary>
    static class Demo
    {
        public static void Fill()
        {
            Jobs.Frozen = true; if (Jobs.List(false).Count > 0) return; const string m = "/home/me/Videos/";
            Jobs.Add(new[]
            {
                new Job { Source = "https://example.com/1", Title = "예시 영상 · Sample clip 1", Site = "Youtube", Detail = "MP4 1080p H.264", State = JobState.Done, Outputs = { m + "Sample clip 1.mp4" } }, new Job { Source = "https://example.com/2", Title = "예시 영상 · Sample clip 2", Site = "Vimeo", State = JobState.Failed, Error = "비공개 영상입니다." },
                new Job { Source = "https://example.com/5", Title = "예시 강의 · Sample lecture", Site = "Vimeo", Detail = "MP4 720p H.264", State = JobState.Paused, Frac = 0.41 }, new Job { Source = "https://example.com/3", Title = "예시 음원 · Sample song", Site = "Soundcloud", Detail = "MP3 320k", State = JobState.Waiting }, new Job { Source = "https://example.com/4", Title = "예시 영상 · Sample clip 3", Site = "Youtube", Detail = "MP4 2160p AV1", State = JobState.Running, Stage = "받는 중", Frac = 0.62, Speed = 11.4 * 1048576, Eta = 48 },
                new Job { Convert = true, Source = m + "concert.flac", Title = "concert.flac", Detail = "OGG (Vorbis)", State = JobState.Done, Outputs = { m + "concert.ogg" } }, new Job { Convert = true, Source = m + "travel.mov", Title = "travel.mov", Detail = "H.264 · GPU", State = JobState.Running, Stage = "변환 중", Frac = 0.37, Speed = -6.2, Eta = 73 }, new Job { Convert = true, Source = m + "talk.wav", Title = "talk.wav", Detail = "PCM_S16LE 48kHz · 3:21", State = JobState.Ready },
            });
        }
    }
}
