using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace DNCNow
{
    static partial class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "DropIn", OldNames = new[] { "DNCNow" }, Repo = "kgy9948/DropIn", Brand = Color.FromArgb(0xD1, 0x36, 0x4A), BrandDark = Color.FromArgb(0xDF, 0x74, 0x82),
                DescKo = "영상 · 음원 다운로드와 변환", DescEn = "Download and convert video and audio",
                UpdateKo = "DropIn 창이 닫혔다가 다시 열립니다. 받기나 변환이 끝난 뒤에 하세요. 받아 둔 도구(yt-dlp · FFmpeg · Deno)는 그대로 씁니다.",
                UpdateEn = "The DropIn window closes and reopens. Do this after downloads and conversions finish. The tools you already have (yt-dlp, FFmpeg, Deno) are kept.",
                NeedsAdmin = false, ExtraThemes = false, Cli = true,
            };
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { if (Jobs.List(false).Count == 0) MainForm.Demo(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && args[0] == "--unregister")
            {
                // 제거할 때: 앱이 받은 도구 · 캐시 (%LOCALAPPDATA%\NAMU.LABS\DNCNow) 만 지움. 받은 영상은 그대로
                if (!Kit.Portable) Files.Drop(Path.GetDirectoryName(Tools.Root));
                return 0;
            }
            if (args.Length > 0 && (!args[0].StartsWith("--") || args[0] == "--help")) return CliMain(args);
            if (!Kit.SingleInstance()) return 0;
            Jobs.Load();
            Kit.RunGui(() => new MainForm());
            Jobs.Shutdown();
            return 0;
        }

        static string Notices() => MainForm.Notices();
        // ═══════════ CLI ═══════════
        static int CliMain(string[] argv)
        {
            Cli.Begin(); I18n.Init(Kit.Get("lang", "auto"));
            var a = Cli.Parse(argv);
            if (a.Count == 0) { Help(); return 0; }
            string cmd = a[0].ToLowerInvariant(); a.RemoveAt(0);
            var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (s, e) => { e.Cancel = true; cts.Cancel(); };
            try
            {
                if (Command(cmd, a, cts.Token) is int r) return r;
                switch (cmd)
                {
                    case "version": Cli.Out("DropIn " + Kit.Version); return 0;
                    case "help": case "--help": Help(); return 0;
                    default: Cli.Err(I18n.F("알 수 없는 명령: {0}", cmd)); Help(); return 2;
                }
            }
            catch (OperationCanceledException) { Cli.ProgressEnd(); Cli.Err("취소했습니다"); return 130; }
            catch (UserError ex) { Cli.ProgressEnd(); Cli.Err(ex.Message); if (!string.IsNullOrEmpty(ex.Detail)) Console.Error.WriteLine("  " + ex.Detail.Trim().Replace("\n", "\n  ")); return 1; }
            catch (Exception ex) { Cli.ProgressEnd(); Cli.Err(ex.GetBaseException().Message); return 1; }
        }
    }
}
