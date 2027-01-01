// 나눌 곳 읽기 · 이름 규칙 · 안쪽 주소 · 대기열 파일이 깨졌을 때
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DNCNow;
using NowKit;

static class Unit
{
    static int ok, bad;
    static void Is(string what, object got, object want) { if (Equals(got?.ToString(), want?.ToString())) ok++; else { bad++; Console.WriteLine("FAIL " + what + "\n  got  " + got + "\n  want " + want); } }
    static string P(string t, double len = 600) => string.Join(" | ", Cut.Parse(t, len).Select(p => Fmt.N(p.Start) + "-" + Fmt.N(p.End) + " " + p.Title + (p.Artist.Length > 0 ? " (" + p.Artist + ")" : "")));
    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Kit.Meta = new AppMeta { Name = "DropIn", Repo = "kgy9948/DropIn" }; Kit.AppRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "home-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(Kit.AppRoot);
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.txt"), ""); I18n.Init("ko");
        Is("test folder only", Kit.DataDir.StartsWith(AppDomain.CurrentDomain.BaseDirectory, StringComparison.OrdinalIgnoreCase), true); if (bad > 0) return 1;

        // ── 나눌 곳 ──
        Is("plain", P("0:00 처음\n3:21 둘째 곡\n9:59 끝"), "0-201 처음 | 201-599 둘째 곡 | 599-600 끝");
        Is("numbered", P("01. 봄 - 0:00\n02. 여름 (1:30)\n3) 가을 [2:45]"), "0-90 봄 | 90-165 여름 | 165-600 가을");
        Is("track", P("Track 1: Intro 0:00\nTRACK 2: Song 1:00"), "0-60 Intro | 60-600 Song");
        Is("bracket + hour", P("[00:00:00] A\n[01:02:03] B", 7200), "0-3723 A | 3723-7200 B");
        Is("range", P("0:10 - 1:00 A\n2:00–3:00 B"), "10-60 A | 120-180 B");
        Is("skip", P("0:00 광고\n# 1:00 잡담\n2:00 본편"), "0-60 광고 | 120-600 본편");
        Is("order, same, too late", P("5:00 B\n0:00 A\n5:00 C\n20:00 D"), "0-300 A | 300-600 B");
        Is("words without times", P("곡 목록\n0:00 A\n좋아요 눌러 주세요\n1:00 B 24/7"), "0-60 A | 60-600 B 24/7");
        Is("decimals", P("0:01.5 A\n1:00,250 B"), "1.5-60.25 A | 60.25-600 B");
        Is("no number eaten", P("0:00 1999 여름\n1:00 7 rings"), "0-60 1999 여름 | 60-600 7 rings");
        Is("numbers 10 digits", P("0:00 010-1234\n99999999:99 x"), "0-600 010-1234");
        Is("empty", P(""), ""); Is("none", P("제목만"), "");
        Is("cue", P("PERFORMER \"밴드\"\r\nTITLE \"앨범\"\r\nFILE \"a.flac\" WAVE\r\n  TRACK 01 AUDIO\r\n    TITLE \"하나\"\r\n    INDEX 01 00:00:00\r\n  TRACK 02 AUDIO\r\n    TITLE \"둘\"\r\n    PERFORMER \"손님\"\r\n    INDEX 00 03:58:00\r\n    INDEX 01 04:00:37\r\n"), "0-240.493 하나 (밴드) | 240.493-600 둘 (손님)");
        Is("round trip", P(Cut.Text(Cut.Parse("0:00 A\n1:02.25 B\n1:00:00 C", 4000)), 4000), "0-62.25 A | 62.25-3600 B | 3600-4000 C");
        Is("even", Cut.Even(600, 240).Count, 3); Is("even long", Cut.Even(1e7, 1).Count, Cut.Max);
        var deep = new string('9', 400) + ":00 x"; Is("long digits", P(deep), "");

        // ── 이름 규칙 ──
        var inf = new Info { Raw = new Dictionary<string, object> { ["title"] = "100% 봄: 산책/길 %(id)s", ["uploader"] = "채널", ["upload_date"] = "20260102", ["id"] = "abc", ["extractor_key"] = "Youtube" } }; var o = new Opt().Set("pltitle", "모음집").Set("plindex", 7);
        string N(string rule, out string f) => Names.Template(rule, inf, o, out f); string fo;
        Is("template escapes", N("{날짜} {제목}", out fo), "2026-01-02 100%% 봄_ 산책_길 %%(id)s");
        Is("english tokens", N("{no} - {title} [{id}]", out fo), "007 - 100%% 봄_ 산책_길 %%(id)s [abc]");
        Is("no resolution known", N("{ID} ({화질})", out fo), "abc"); inf.Raw["height"] = 720.0; Is("resolution", N("{ID} {화질}", out fo), "abc %(height&{}p|)s");
        N("{올린 사람}/{모음}/{번호}", out fo); Is("folder", fo, "채널\\모음집");
        N("../../{올린 사람}/{ID}", out fo); Is("no way up", fo.Contains(".."), false);
        N("C:\\Windows\\{ID}", out fo); Is("no drive", Path.IsPathRooted(fo) || fo.Contains(":"), false);
        inf.Raw.Remove("uploader"); inf.Raw.Remove("upload_date");
        Is("empty pieces", N("{올린 사람} - {ID} ({날짜})", out fo), "abc"); Is("empty in the middle", N("{번호} - {올린 사람} - {ID}", out fo), "007 - abc");
        inf.Raw["title"] = "CON"; Is("reserved", N("{제목}", out fo), "_CON"); inf.Raw["title"] = new string('가', 400); Is("long", N("{제목}", out fo).Length <= 150, true); inf.Raw["title"] = ""; Is("blank title", N("{제목}", out fo).Length > 0, true);
        Is("bad token", Names.Bad("{제목} {x}") != null, true); Is("bad braces", Names.Bad("{제목} {") != null, true); Is("needs a piece", Names.Bad("고정") != null, true); Is("folder only", Names.Bad("{제목}/고정") != null, true); Is("good", Names.Bad("{올린 사람}/{날짜} {제목}"), null);

        // ── 안쪽 주소 ──
        foreach (var u in new[] { "http://127.0.0.1/a", "http://192.168.0.1/reboot", "http://10.1.2.3/", "http://172.20.0.1/", "http://169.254.169.254/latest", "http://[::1]/", "http://[fe80::1]/", "http://[::ffff:192.168.0.1]/", "http://router.local/", "http://nas/", "http://100.100.1.1/", "http://localhost/", "http://printer.lan./x" }) Is("inside " + u, Fetch.Inside(u), true);
        foreach (var u in new[] { "https://example.com/", "http://8.8.8.8/", "https://172.15.0.1/", "https://local.example.com/", "http://[2606:4700::1111]/" }) Is("outside " + u, Fetch.Inside(u), false);
        Is("open video", Fmt.CanOpen("a.MP4"), true); foreach (var x in new[] { "a.exe", "a.mp4.lnk", "a.url", "a.hta", "a", "a.unknown_video" }) Is("open " + x, Fmt.CanOpen(x), false);

        // ── 대기열 파일 ──
        string q = Path.Combine(Kit.DataDir, "queue.json"), keep = Path.Combine(Kit.DataDir, "keep"); Directory.CreateDirectory(keep); File.WriteAllText(Path.Combine(keep, "my.txt"), "x"); string evil = Path.Combine(Kit.DataDir, ".dncnow-00000000"); Directory.CreateDirectory(evil);
        string mine = Path.Combine(Kit.DataDir, ".dncnow-0a1b2c3d"); Directory.CreateDirectory(mine); File.WriteAllText(Path.Combine(mine, ".cookies.txt"), "secret"); File.WriteAllText(Path.Combine(mine, "x.mp4.part"), "data");
        string J(string id, string state, string work, bool cv = false) => "{\"id\":\"" + id + "\",\"convert\":" + (cv ? "true" : "false") + ",\"source\":\"https://example.com/" + id + "\",\"state\":\"" + state + "\",\"work\":" + MiniJson.Write(work) + ",\"opt\":{}}";
        File.WriteAllText(q + ".bak", "[" + J("0a1b2c3d", "Running", mine) + "," + J("11111111", "Running", keep, true) + "," + J("22222222", "Ready", evil) + "," + J("..", "Ready", keep) + "]"); File.WriteAllText(q, "[{\"id\":\"0a1b");
        Jobs.Frozen = true; Jobs.Load();
        Is("broken queue read from the copy", Jobs.List(false).Count + Jobs.List(true).Count, 4); Is("broken one kept", File.Exists(q + ".broken"), true);
        Is("download paused, not failed", Jobs.List(false)[0].State, "Paused"); Is("left over", Jobs.Left, 1); Is("part kept", File.Exists(Path.Combine(mine, "x.mp4.part")), true); Is("cookies of an old version removed", File.Exists(Path.Combine(mine, ".cookies.txt")), false);
        Is("foreign folder untouched", File.Exists(Path.Combine(keep, "my.txt")), true); Is("other job's folder untouched", Directory.Exists(evil), true);
        Jobs.Frozen = false; Jobs.Save(); Jobs.Frozen = true; Is("saved", MiniJson.Arr(MiniJson.Parse(File.ReadAllText(q))).Count, 4);
        string nest = new string('[', 200000); bool threw = false; try { MiniJson.Parse(nest); } catch { threw = true; } Is("deep JSON", threw, true);

        // ── 자주 쓰는 설정 ──
        Kit.Set("dl.height", 720); Kit.Set("dl.audio", false); Presets.Save(false, "내 것"); Kit.Set("dl.height", 360); Kit.Set("dl.subs", true); Presets.Use(Presets.Find(false, "내 것")); Is("preset", Kit.GetNum("dl.height", 0) + " " + Kit.GetBool("dl.subs", false), "720 False");
        Kit.Set("dl.dir", "D:\\x"); Kit.Set("presets", "[{\"name\":\"나쁜 것\",\"conv\":false,\"v\":{\"dl.dir\":\"\\\\\\\\host\\\\x\",\"lab.cookies\":true,\"dl.height\":480}}]"); Presets.Use(Presets.Find(false, "나쁜 것")); Is("preset touches only its own keys", Kit.Get("dl.dir") + Kit.GetBool("lab.cookies", false) + Kit.GetNum("dl.height", 0), "D:\\xFalse480");
        Kit.Set("presets", "{{{"); Is("broken presets", Presets.List(false).Count, 3);
        foreach (bool c in new[] { false, true }) foreach (var p in Presets.List(c)) Presets.Use(p);
        Console.WriteLine(ok + " ok, " + bad + " failed"); return bad > 0 ? 1 : 0;
    }
}
