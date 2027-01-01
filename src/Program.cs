// 시작점 · 명령줄 · 화면 찍기(개발용)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    static class Program
    {
        /// <summary>엔진이 그래픽 카드를 여는 동안, 첫 화면에 쓰일 코드를 다른 스레드에서 미리 번역해 둔다</summary>
        static void Warm()
        {
            var f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly; foreach (var t in new[] { typeof(Preview), typeof(PvBar), typeof(Rail), typeof(GlyphBar), typeof(NowBar), typeof(TimelineView), typeof(Splitter2), typeof(MediaList), typeof(Inspector), typeof(MainForm) }) foreach (var m in t.GetMethods(f).Cast<System.Reflection.MethodBase>().Concat(t.GetConstructors(f))) if (!m.IsAbstract && !m.ContainsGenericParameters && !m.IsStatic && (m.Name.StartsWith("On") || m.Name.StartsWith("Paint") || m.Name.StartsWith("Place") || m.Name.StartsWith("Fill") || m.IsConstructor || m.Name == "Build" || m.Name == "BuildLeft" || m.Name == "Rows" || m.Name == "NextCard" || m.Name == "Tabs_")) try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch { }
        }
#if !LINUX   // 리눅스판의 시작점은 linux/Program.cs
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta { Name = "CutSmith", OldNames = new[] { "EditNow" }, Repo = "kgy9948/CutSmith", Brand = Color.FromArgb(0xB6, 0x27, 0x79), BrandDark = Color.FromArgb(0xE0, 0x6D, 0xAF), DescKo = "지금 선 하나로 자르고 잇는 영상 편집기", DescEn = "Video editor built around the Now line", UpdateKo = "CutSmith 가 닫혔다가 다시 열립니다. 먼저 프로젝트를 저장하고, 내보내기나 자막 만들기가 끝난 뒤에 하세요. 프로젝트 · 프록시 · 받아 둔 음성 모델은 그대로입니다.", UpdateEn = "CutSmith closes and opens again. Save your project first, and wait for exports or caption jobs to finish. Projects, proxies and downloaded speech models stay as they are.", Cli = true };
            if (Updater.HandleApplyUpdate(args)) return 0; if (args.Length >= 2 && args[0] == "--shot") return Shot.Run(args); if (args.Length >= 2 && args[0] == "--uitest") return UiTest.Run(args); if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?")) return CliApp.Run(new[] { "help" }); if (args.Length > 0 && CliApp.Is(args[0])) return CliApp.Run(args);
            string file = args.FirstOrDefault(File.Exists); if (file == null && !Kit.SingleInstance()) return 0; if (file != null) { file = Path.GetFullPath(file); Kit.SingleInstance(); } bool first = true;
            System.Threading.ThreadPool.QueueUserWorkItem(_ => { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Keymap).TypeHandle); Warm(); });
            Kit.RunGui(() => { var f = new MainForm(); if (first && file != null) f.Shown += (s, e) => f.BeginInvoke(new Action(() => { if (file.EndsWith(".enow", StringComparison.OrdinalIgnoreCase) || Pack.Is(file)) f.OpenFile(file); else f.AddOnStart(args.Where(File.Exists).ToArray()); })); first = false; return f; }); return 0;
        }
#endif
    }
    public sealed partial class MainForm { public void AddOnStart(string[] f) => Files(f, -1); }

    /// <summary>EditNow 명령줄: 화면 없이 정보 · 자르기 · 잇기 · 프로젝트 내보내기</summary>
    static class CliApp
    {
        static readonly string[] Verbs = { "help", "version", "info", "hw", "cut", "join", "export", "presets", "run", "proxy", "captions", "convert", "pack", "unpack",
#if !LINUX
            "record"
#endif
        };
        public static bool Is(string s) => Verbs.Contains(s);
        static long Time(string s) { double r = 0; foreach (var p in s.Split(':')) r = r * 60 + double.Parse(p, System.Globalization.CultureInfo.InvariantCulture); return (long)Math.Round(r * En.TPS); }
        public static int Run(string[] args)
        {
            Cli.Begin(); I18n.Init(Kit.Get("lang", "auto")); var a = Cli.Parse(args); string v = a.Count > 0 ? a[0] : "help"; if (a.Count > 0) a.RemoveAt(0);
            try
            {
                if (v == "help") { Cli.Out(Help); return 0; } if (v == "version") { Console.WriteLine(Kit.Version); return 0; } if (!En.Init()) { Cli.Err(En.LoadError); return 3; }
                var e = Ed.I; switch (v)
                {
                    case "hw": Cli.JsonOut(Hw.Now()); return 0;
                    case "info": { int rc = 0; foreach (var f in a) { var o = En.Probe(Path.GetFullPath(f)); if (o == null) { Cli.Err(f + ": " + En.Error); rc = 1; } else Cli.JsonOut(o); } return rc; }
                    case "proxy": { var m = Media.Probe(Path.GetFullPath(a[0])); int r = En.Job("proxy", MiniJson.Write(MiniJson.O("src", m.Path, "out", Path.GetFullPath(a[1]), "h", 540)), Prog, out var i); Cli.ProgressEnd(); return Done(r, i, a[1]); }
                    case "cut": { string from = Cli.Opt(a, "--from", "0"), to = Cli.Opt(a, "--to"), o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), mode = Cli.Opt(a, "--mode", "smart"); if (a.Count < 1 || o == null) { Cli.Err(Help); return 2; } e.Edition = Edition.Cuts; var er = e.AddFiles(new[] { a[0] }); if (er.Count > 0) { Cli.Err(er[0]); return 1; } var c = e.P.Main.Clips[0]; long t0 = e.P.Snap(Time(from)), t1 = to == null ? e.P.Media[0].Dur : Time(to); if (t0 >= e.P.Media[0].Dur - e.P.Frame / 2 && t0 > 0 || t1 <= t0) { Cli.Err(I18n.F("자를 구간이 영상 길이({0}) 밖입니다.", MediaList.Dur(e.P.Media[0].Dur))); return 2; } e.Do("cut", () => { c.In = t0; c.Dur = Math.Max(e.P.Frame, e.P.Snap(Math.Min(t1, e.P.Media[0].Dur) - t0)); }); return Export(e, a, o, mode); }
                    case "join": { string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), mode = Cli.Opt(a, "--mode", "smart"); if (a.Count < 2 || o == null) { Cli.Err(Help); return 2; } e.Edition = Edition.Cuts; var er = e.AddFiles(a.Where(x => !x.StartsWith("--"))); if (er.Count > 0) { Cli.Err(string.Join("\n", er)); return 1; } return Export(e, a, o, mode); }
                    case "presets": { Project q = null; if (a.Count > 0) { e.Open(a[0]); q = e.P; } string why = q == null ? null : e.WhyNotLossless(); var l = new List<object>(); foreach (var g in ExPresets.Groups()) foreach (var p in g.Value) if (q == null) l.Add(MiniJson.O("id", p.Id, "name", p.Label, "group", g.Key, "note", p.Said)); else { var pl = ExPlan.Make(p, q, 0, 0, null, why == null ? null : I18n.T(why)); l.Add(MiniJson.O("id", p.Id, "name", p.Label, "w", (double)pl.W, "h", (double)pl.H, "fps", Math.Round(pl.Fps, 3), "kbps", Math.Round(pl.VKbps), "mb", Math.Round(pl.EstMB, 2), "fits", pl.FitsMB && pl.FitsSec, "reshape", pl.Reshape, "result", pl.Line, "lost", pl.Lost.Cast<object>().ToList(), "warn", pl.Warn.Cast<object>().ToList())); } Cli.JsonOut(l); return 0; }
                    case "export": { string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), mode = Cli.Opt(a, "--mode", "encode"); if (a.Count < 1 || o == null) { Cli.Err(Help); return 2; } e.Open(a[0]); var miss = e.LostMedia(); if (miss.Count > 0) { Cli.Err(I18n.F("찾을 수 없는 파일: {0}", string.Join(", ", miss.Select(m => m.Path)))); return 1; } return Export(e, a, o, mode); }
#if !LINUX
                    case "record":
                        {
                            string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), win = Cli.Opt(a, "--window"), cam = Cli.Opt(a, "--cam"), scr = Cli.Opt(a, "--screen"), mic = Cli.Opt(a, "--mic"), snd = Cli.Opt(a, "--sound"); double sec = double.Parse(Cli.Opt(a, "--seconds", "0"), System.Globalization.CultureInfo.InvariantCulture), fps = double.Parse(Cli.Opt(a, "--fps", "60"), System.Globalization.CultureInfo.InvariantCulture); if (o == null || sec <= 0 || (win == null && cam == null && scr == null && mic == null && snd == null)) { Cli.Err(Help); return 2; } o = Path.GetFullPath(o); Rec.Devices(out var mics, out var outs, out var cams); Rec.Dev Pick(List<Rec.Dev> l, string q, string what) { var x = q == "default" ? l.FirstOrDefault() : l.FirstOrDefault(d => d.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0); if (x == null) throw new Exception(I18n.F("{0} 장치를 찾지 못했습니다: {1}", I18n.T(what), q)); return x; }
                            var j = (Dictionary<string, object>)MiniJson.O("kind", "none", "cursor", !a.Remove("--no-cursor")); if (win != null) { var w = RecSrc.Windows().FirstOrDefault(x => x.Title.IndexOf(win, StringComparison.OrdinalIgnoreCase) >= 0); if (w == null) throw new Exception(I18n.F("창을 찾지 못했습니다: {0}", win)); w.Json(j); } else if (cam != null) { j["kind"] = "camera"; j["id"] = Pick(cams, cam, "웹캠").Id; } else if (scr != null) { var l = RecSrc.Screens(); l[Math.Max(0, Math.Min(l.Count - 1, int.Parse(scr) - 1))].Json(j); } bool vid = win != null || cam != null || scr != null; if (snd != null) { j["audio"] = "sys"; j["audioId"] = Pick(outs, snd, "소리").Id; } else if (mic != null && !vid) { j["audio"] = "mic"; j["audioId"] = Pick(mics, mic, "마이크").Id; mic = null; }
                            var rs = new List<Rec>(); try { rs.Add(Rec.Open(j, out string er)); if (er != null) throw new Exception(Rec.Why(er)); if (mic != null) { rs.Add(Rec.Open(MiniJson.O("kind", "none", "audio", "mic", "audioId", Pick(mics, mic, "마이크").Id), out er)); if (er != null) throw new Exception(Rec.Why(er)); } for (int i = 0; i < 100 && vid && (rs[0].Now.Flags & 2) != 0 && (rs[0].Now.Flags & 4) == 0; i++) System.Threading.Thread.Sleep(50); if ((rs[0].Now.Flags & 4) != 0) throw new Exception(Rec.Why(rs[0].Error)); System.Threading.Thread.Sleep(200); double at = Rec.Clock + .05; for (int i = 0; i < rs.Count; i++) { er = rs[i].Go(i == 0 ? o : Path.ChangeExtension(o, null) + " " + I18n.T("마이크") + ".wav", at, MiniJson.O("fn", fps, "vcodec", "h264", "encoder", Prefs.Encoder, "q", 22.0, "speed", 0.0)); if (er != null) throw new Exception(er); } while (Rec.Clock < at + sec) { System.Threading.Thread.Sleep(20); var s = rs[0].Now; Cli.Progress(Rec.Tm(s.Secs)); if (s.Status < 0) break; } Cli.ProgressEnd(); double q = Rec.Clock; foreach (var r in rs) { er = r.Stop(q); if (er != null) throw new Exception(er); Cli.Out(I18n.F("끝났습니다: {0}", r.Out)); Cli.JsonOut(r.Info); } return 0; } finally { foreach (var r in rs) r?.Dispose(); }
                        }
#endif
                    case "captions":
                        {
                            string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), md = Cli.Opt(a, "--model", "turbo"), lang = Cli.Opt(a, "--lang", "auto"), st = Cli.Opt(a, "--style", "normal"); bool cpu = a.Remove("--cpu"), en = a.Remove("--english"); var m = Speech.Models.FirstOrDefault(x => x.Id == md); int si = Array.IndexOf(new[] { "normal", "short", "word", "karaoke" }, st); if (a.Count < 1 || o == null || m == null || si < 0 || !Speech.Langs.Contains(lang)) { Cli.Err(Help); return 2; } e.Edition = Edition.Edits; if (a[0].EndsWith(".enow", StringComparison.OrdinalIgnoreCase)) e.Open(a[0]); else { var er = e.AddFiles(new[] { a[0] }); if (er.Count > 0) { Cli.Err(er[0]); return 1; } }
                            if (!m.Have) { Speech.Download(m, x => Cli.Progress(I18n.T("모델 받는 중") + " " + (x * 100).ToString("0") + "%"), System.Threading.CancellationToken.None).GetAwaiter().GetResult(); Cli.ProgressEnd(); } var w = Speech.Listen(e, new Speech.Opt { M = m, Lang = lang, Style = si, NoGpu = cpu, English = en }, Prog); Cli.ProgressEnd(); var l = Speech.Lines(w, si); e.PutSpeech(l, true, 0, long.MaxValue / 4); Subs.Write(e.P, Path.GetFullPath(o)); Cli.Out(I18n.F("끝났습니다: {0}", o)); Cli.JsonOut(MiniJson.O("captions", l.Count, "language", Speech.LastLang, "device", Speech.LastDevice)); return 0;
                        }
                    case "pack": { string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"); if (a.Count < 1 || o == null) { Cli.Err(Help); return 2; } e.Open(a[0]); return Pack.Make(e.P, Path.GetFullPath(o), (p, i) => true) ? 0 : 1; }
                    case "unpack": { string o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"); if (a.Count < 1) { Cli.Err(Help); return 2; } Cli.Out(Pack.Open(Path.GetFullPath(a[0]), o == null ? Pack.FolderFor(a[0]) : Path.GetFullPath(o), (p, i) => true)); return 0; }
                    case "convert": return Convert_(e, a);
                    case "run": return Script.Run(e, a[0]);
                }
                return 2;
            }
            catch (Exception ex) { Cli.Err(ex is FormatException || ex is ArgumentOutOfRangeException ? I18n.T("명령을 이해하지 못했습니다.") + "\n" + Help : ex.Message); Kit.Log("cli: " + ex); return 1; }
        }
        static bool Prog(double f, string i) { Cli.Progress((f * 100).ToString("0.0") + "%  " + i); return true; }
        static int Done(int r, object info, string o) { if (r == 0) { Cli.Out(I18n.F("끝났습니다: {0}", o)); Cli.JsonOut(info); return 0; } Cli.Err(ExportOpt.Fail(info)); return 1; }
        public static int Export(Ed e, List<string> a, string o, string mode, bool quiet = false)
        {
            string vf = Cli.Opt(a, "--vfr"), vm = Cli.Opt(a, "--min-fps", "10"), eu = Cli.Opt(a, "--up"); if (vf != null && !new[] { "off", "same", "motion", "source", "clips" }.Contains(vf) || eu != null && !new[] { "cpu", "gpu", "ai" }.Contains(eu) || !int.TryParse(vm, out int vmi) || vmi < 1 || vmi > 60) { Cli.Err(Help); return 2; } vf = vf == "same" ? "drop" : vf == "off" ? "" : vf; eu = eu == "gpu" ? "fast" : eu == "cpu" ? "" : eu; if (eu == "ai" && Enh.Why != null) { Cli.Err(Enh.Why); return 1; } string pn = Cli.Opt(a, "--preset"); if (pn != null)
            {
                var ps = ExPresets.Named(pn); if (ps == null) { Cli.Err(I18n.F("그런 프리셋이 없습니다: {0}", pn)); return 2; } ps = ps.Copy(); ps.Encoder = Cli.Opt(a, "--encoder", ps.Encoder == "auto" ? Prefs.Encoder : ps.Encoder); ps.Aspect = Cli.Opt(a, "--aspect", ps.Aspect); if (vf != null) { ps.Vfr = vf; ps.VMin = vmi; } if (eu != null) ps.Up = eu; if (Cli.Flag(a, "--chapters")) ps.Chaps = true; string mx = Cli.Opt(a, "--max-mb"), sj = Cli.Opt(a, "--subject"); if (mx != null) ps.MaxMB = double.Parse(mx, System.Globalization.CultureInfo.InvariantCulture); if (sj != null) { ps.Aspect = "follow"; var z = sj.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); foreach (var c in e.P.Main.Clips.Where(c => c.Type == "video")) { var tp = e.TrackMotion(c, 0, new System.Drawing.RectangleF(z[0], z[1], z[2], z[3]), q => true, out bool lost); Cli.Out("· " + I18n.F("따라간 점 {0}개", tp.Count) + (lost ? " " + I18n.T("(중간에 놓침)") : "")); e.Follow[c.Id] = tp; } } ps.Fix(); string w0 = e.WhyNotLossless(); if (ps.Kind == "cut" && w0 != null) { Cli.Err(I18n.F("원본 그대로 내보낼 수 없는 까닭: {0}", I18n.T(w0))); return 1; } string sa = Cli.Opt(a, "--start"), sb = Cli.Opt(a, "--end"); var pl = ExPlan.Make(ps, e.P, sa == null ? 0 : Time(sa), sb == null ? 0 : Time(sb)); foreach (var x0 in pl.Lost.Concat(pl.Warn)) Cli.Out("· " + x0); o = Path.GetFullPath(o); if (Directory.Exists(o)) o = ExportDialog.FileFor(e, pl, o); if (Cli.Flag(a, "--measure")) { double mm = pl.Measure(e, Prog, e.Follow); Cli.ProgressEnd(); Cli.Out(mm.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)); return mm > 0 ? 0 : 1; } var jb = pl.Job(e, o, e.Follow); int pr = jb.Run(Prog, out var pi); Cli.ProgressEnd(); if (jb.Passes > 0) Cli.Out("· " + I18n.F("용량을 넘어 {0}번 다시 만들었습니다.", jb.Passes)); if (jb.Over) Cli.Err(I18n.F("{0} MB 를 넘었습니다. 길이를 줄여 주세요.", ps.MaxMB)); return Done(pr, pi, o);
            }
            string only = new[] { "--max-mb", "--subject", "--aspect" }.FirstOrDefault(k => Cli.Opt(a, k) != null) ?? new[] { "--measure", "--chapters" }.FirstOrDefault(k => Cli.Flag(a, k)) ?? (eu != null ? "--up" : null); if (only != null) { Cli.Err(I18n.F("{0} 은 --preset 과 함께 써야 합니다.", only)); return 2; }
            o = Path.GetFullPath(o); string N(string k, string d) => Cli.Opt(a, k, d); var x = new ExportOpt { Mode = mode, Out = o, Container = Path.GetExtension(o).TrimStart('.').ToLowerInvariant(), VCodec = N("--codec", "h264"), Encoder = N("--encoder", Prefs.Encoder), Q = int.Parse(N("--quality", "60")), Kbps = int.Parse(N("--kbps", "0")), Speed = int.Parse(N("--speed", "1")), ACodec = N("--audio", "aac"), Ten = Cli.Flag(a, "--10bit"), H = int.Parse(N("--height", "0")) }; if (x.H > 0) x.W = ((int)Math.Round(e.P.W * (double)x.H / e.P.H) + 1) & ~1; if (x.Container == "webm" && x.ACodec == "aac") x.ACodec = "opus"; string f = Cli.Opt(a, "--start"), t = Cli.Opt(a, "--end"); if (f != null) x.Start = Time(f); if (t != null) x.End = Time(t);
            if (mode != "encode") { string why = e.WhyNotLossless(); if (why != null) { Cli.Err(I18n.F("원본 그대로 내보낼 수 없는 까닭: {0}", I18n.T(why))); return 1; } } if (mode != "encode" && !string.IsNullOrEmpty(vf)) { Cli.Err(I18n.T("가변 프레임은 다시 인코딩할 때만 됩니다 (--mode encode).")); return 2; } if (!string.IsNullOrEmpty(vf)) x.More = Enh.Vfr(vf, vmi, 1, vf == "clips" ? Enh.ClipParts(e.P) : null); int r = x.Run(e, Prog, out var info); Cli.ProgressEnd(); return Done(r, info, o);
        }
        /// <summary>파일 변환. 결과는 하나면 -o 파일, 여럿이면 -o 폴더 (없으면 원본 옆). 있는 파일은 덮어쓰지 않는다</summary>
        static int Convert_(Ed e, List<string> a)
        {
            int Bad(string s) { Cli.Err(s); return 2; } string size = Cli.Opt(a, "--size"), fps = Cli.Opt(a, "--fps"), match = Cli.Opt(a, "--match"), fit = Cli.Opt(a, "--fit", "bars"), rate = Cli.Opt(a, "--rate", "nearest"), qual = Cli.Opt(a, "--quality", "high"), pos = Cli.Opt(a, "--position"), o = Cli.Opt(a, "-o") ?? Cli.Opt(a, "--out"), enc = Cli.Opt(a, "--encoder", Prefs.Encoder); string up = Cli.Opt(a, "--up", "cpu"), kind = Cli.Opt(a, "--kind"), clean = Cli.Opt(a, "--clean", "normal"), hud = Cli.Opt(a, "--keep-fixed", "normal"), vfr = Cli.Opt(a, "--vfr", "off"), vmin = Cli.Opt(a, "--min-fps", "10"), box = Cli.Opt(a, "--keep-box"); string parts = ""; if (vfr.StartsWith("parts:")) { parts = vfr.Substring(6); vfr = "parts"; } bool tryIt = Cli.Flag(a, "--test"); bool fast = Cli.Flag(a, "--fast"), dry = Cli.Flag(a, "--dry-run"); var un = a.FirstOrDefault(x => x.StartsWith("--")); if (un != null) return Bad(I18n.F("모르는 옵션입니다: {0}", un)); if (a.Count == 0 || match != null && (size != null || fps != null)) return Bad(Help);
            var s = new ConvSpec { Fit = Array.IndexOf(new[] { "bars", "fill", "stretch", "blur" }, fit), How = 1 + Array.IndexOf(new[] { "nearest", "blend", "motion", "speed", "gpu", "ai" }, rate), Up = up == "gpu" ? "fast" : up == "ai" ? "ai" : "", Kind = kind == "animation" ? "anime" : kind == "clean" ? "faithful" : "natural", Clean = clean == "light" ? 0 : clean == "strong" ? 1 : .5, Hud = hud == "off" ? 0 : hud == "strong" ? 1.6 : 1, Vfr = vfr == "same" ? "drop" : vfr == "motion" ? "motion" : vfr == "source" ? "source" : vfr == "parts" ? "list" : "", Parts = parts, Wash = up == "ai", Quality = Array.IndexOf(new[] { "high", "small", "prores" }, qual), Fast = fast, Encoder = enc }; if (s.Fit < 0 || s.How < 1 || s.Quality < 0 || !new[] { "cpu", "gpu", "ai" }.Contains(up) || kind != null && !new[] { "real", "animation", "clean" }.Contains(kind) || !new[] { "light", "normal", "strong" }.Contains(clean) || !new[] { "off", "normal", "strong" }.Contains(hud) || !new[] { "off", "same", "motion", "source", "parts" }.Contains(vfr) || !double.TryParse(vmin, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.VMin) || !(s.VMin >= 1 && s.VMin <= 240)) return Bad(Help); if (s.Vfr == "list") { var l = Enh.Parts(parts, out string pb); if (pb != null || l.Count == 0) return Bad(pb ?? I18n.T("구간을 이렇게 적어 주세요: 0:00-0:10=60, 1:20-2:00=15")); } if ((s.Up == "fast" || s.How == 5) && !Enh.Fast) { Cli.Err(I18n.T("그래픽카드 방법은 아직 Windows 에만 있습니다. --up ai · --rate ai 를 쓰세요.")); return 2; } if ((s.Up == "ai" || s.How == 6) && Enh.Why != null) { Cli.Err(Enh.Why); return 1; } if (box != null) foreach (var z in box.Split(';')) { var q = z.Split(',').Select(v => double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : -1).ToArray(); if (q.Length != 4 || q.Any(v => v < 0 || v > 1) || q[2] <= q[0] || q[3] <= q[1]) return Bad(I18n.F("칸을 이해하지 못했습니다 (왼쪽,위,오른쪽,아래를 0~1 로): {0}", z)); s.Boxes.AddRange(q); } if (fps != null && !ConvSpec.Rate(fps, out s.Fn, out s.Fd)) return Bad(I18n.F("프레임 속도를 이해하지 못했습니다: {0}", fps)); if (pos != null) { var z = pos.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); s.PX = z[0]; s.PY = z.Length > 1 ? z[1] : 0; }
            if (match != null) { e.Open(match); s = s.To(e.P); } bool dir = o != null && (a.Count > 1 || Directory.Exists(o) || o.EndsWith("/") || o.EndsWith("\\")); int bad = 0;
            foreach (var f0 in a)
            {
                string f = Path.GetFullPath(f0); var m = File.Exists(f) ? Media.Probe(f) : null; if (m == null || m.Kind != "video") { Cli.Err(f0 + ": " + (m != null ? I18n.T("영상 파일이 아닙니다.") : En.Error == "" ? I18n.T("열 수 없는 파일입니다.") : En.Error)); bad++; continue; } var q = s.Copy(); if (size != null && !ConvSpec.Size(size, m, out q.W, out q.H)) return Bad(I18n.F("크기를 이해하지 못했습니다: {0}", size));
                var p = ConvPlan.Make(m, q); if (p.None) { Cli.Out(m.Name + ": " + I18n.F("이미 {0} 입니다. 바꿀 것이 없습니다.", p.Into)); continue; } Cli.Out(m.Name + ": " + p.From + " → " + p.Into); foreach (var n in p.Notes()) Cli.Out("· " + n); if (s.Vfr == "drop") { string rs = ConvPlan.RepeatSaid(p.Repeats(null)); if (rs != "") Cli.Out("· " + rs); } if (tryIt) { var z = p.Try(null); if (z.Err != null) { Cli.Err(z.Err); bad++; } else Cli.Out("· " + I18n.F("이 컴퓨터에서 1초에 {0}장을 만듭니다. 모두 약 {1} 걸리고 파일은 약 {2} 입니다.", z.Fps.ToString("0.0"), ConvPlan.Took(z.Sec), ExPlan.MB(z.MB))); continue; } if (dry) { Cli.Out("· " + I18n.F("약 {0}", ExPlan.MB(p.EstMB))); continue; }
                string d = dir ? Path.GetFullPath(o) : o != null ? Path.GetDirectoryName(Path.GetFullPath(o)) : Path.GetDirectoryName(f), to = o != null && !dir ? Path.GetFullPath(o) : null; if (!Conv.CanWrite(d)) { Cli.Err(I18n.F("이 폴더에는 저장할 수 없습니다: {0}", d)); return 1; } if (to != null && File.Exists(to)) { Cli.Err(I18n.F("이미 있는 파일이라 덮어쓰지 않았습니다: {0}", to)); return 1; } if (to != null) { string x = Path.GetExtension(to).TrimStart('.').ToLowerInvariant(); if (x == "mp4" || x == "mov" || x == "mkv") { if (!(x == "mp4" && p.VCodec == "prores")) p.Cont = x; else { Cli.Err(I18n.T("ProRes 는 .mov 나 .mkv 로 저장해 주세요.")); return 2; } } else return Bad(I18n.T("결과 이름은 .mp4 · .mov · .mkv 로 끝나야 합니다.")); } to = to ?? p.NameIn(d);
                string room = ConvPlan.Room(d, p.EstMB); if (room != null) { Cli.Err(room); return 1; } int r = p.Opt(to).Run(e, Prog, out var info); Cli.ProgressEnd(); if (Done(r, info, to) != 0) bad++;
            }
            return bad > 0 ? 1 : 0;
        }
        static string Help => I18n.En ? HelpEn : HelpKo;
        const string HelpEn = @"CutSmith command line

  CutSmith info <file>…                         file details as JSON
  CutSmith hw                                   hardware acceleration that works on this PC
  CutSmith cut <file> --from 0:10 --to 0:20 -o <output>
  CutSmith join <file> <file>… -o <output>
        --mode smart | key | encode            keep the original (default smart) or re-encode
  CutSmith export <project.enow> -o <output>
        --vfr same | motion | source | clips   variable frame rate (--min-fps 10)   --up cpu | gpu | ai (with --preset, when larger than the project)
        --codec h264 | hevc | av1 | prores     --encoder auto | nvenc | amf | qsv | sw
        --quality 1-100  --kbps N  --speed 0-2  --height N  --10bit  --audio aac | opus | flac | none
        --start time  --end time
        --preset ""YouTube 1080p""  --aspect fit | fill    use an export preset; -o may be a folder
        --max-mb 20  --subject 0.4,0.3,0.2,0.3 (follow: x,y,w,h)  --measure
  CutSmith convert <file>… --size 1920x1080 | 1080p | 4k  --fps 30 | 29.97 | 24000/1001
        --match <project.enow>                 use the size and frame rate of a project instead
        -o <file or folder>                    next to the original if left out; never overwrites
        --fit bars | fill | stretch | blur     when the shape differs   --position -1..1,-1..1 (with fill)
        --rate nearest | blend | motion | speed | gpu | ai   motion (CPU) is slow; speed plays faster or slower, keeping every frame
                                               gpu: in-between frames by the graphics card   ai: by AI, best for big movement
        --up cpu | gpu | ai                    how to enlarge. ai also removes compression marks, even at the same size
        --kind real | animation | clean  --clean light | normal | strong      for --up ai
        --keep-fixed off | normal | strong     keep text and crosshairs that stand still (--rate gpu | ai)
        --keep-box 0.1,0.1,0.3,0.3;…           never touch these areas: left,top,right,bottom from 0 to 1
        --vfr off | same | motion | source | ""parts:0:00-0:10=60,1:20-2:00=15""   variable frame rate
                                               same: leave out repeated pictures   motion: fewer when calm (--min-fps 10)
        --test                                 make a short piece, then say speed, time and size
        --quality high | small | prores  --fast  --encoder auto | nvenc | amf | qsv | sw  --dry-run
  CutSmith pack <project.enow> -o <bundle.enowz>    project and originals in one file, for the phone
  CutSmith unpack <bundle.enowz> [-o <new folder>]
  CutSmith presets [project.enow]               list export presets, or what each would give
  CutSmith captions <file|project.enow> -o <captions.srt|.ass>   speech to captions, on this PC only
        --model base | small | turbo (downloaded once)  --lang auto | ko | en | ja …  --style normal | short | word | karaoke  --english  --cpu
  CutSmith record -o <output.mp4|.wav> --seconds N
        --screen 1 | --window ""title"" | --cam ""name""   --sound default | ""name""   --mic default | ""name""
        --fps 30 | 60  --no-cursor";
        const string HelpKo = @"CutSmith 명령줄

  CutSmith info <파일>…                         파일 정보를 JSON 으로
  CutSmith hw                                   이 PC 에서 되는 하드웨어 가속
  CutSmith cut <파일> --from 0:10 --to 0:20 -o <결과>
  CutSmith join <파일> <파일>… -o <결과>
        --mode smart | key | encode            원본 그대로(기본 smart) 또는 다시 인코딩
  CutSmith export <프로젝트.enow> -o <결과>
        --vfr same | motion | source | clips   가변 프레임 (--min-fps 10)   --up cpu | gpu | ai (--preset 과 함께, 프로젝트보다 크게 만들 때)
        --codec h264 | hevc | av1 | prores     --encoder auto | nvenc | amf | qsv | sw
        --quality 1-100  --kbps N  --speed 0-2  --height N  --10bit  --audio aac | opus | flac | none
        --start 시각  --end 시각
        --preset ""유튜브 1080p""  --aspect fit | fill    내보내기 프리셋으로. -o 는 폴더여도 됩니다
        --max-mb 20  --subject 0.4,0.3,0.2,0.3 (따라갈 곳: x,y,폭,높이)  --measure (용량만 재기)
  CutSmith convert <파일>… --size 1920x1080 | 1080p | 4k  --fps 30 | 29.97 | 24000/1001
        --match <프로젝트.enow>                크기와 프레임 속도를 이 프로젝트에 맞춤
        -o <파일 또는 폴더>                    없으면 원본 옆에. 있는 파일은 덮어쓰지 않습니다
        --fit bars | fill | stretch | blur     모양이 다를 때: 여백 · 채우고 자르기 · 늘리기 · 흐린 배경   --position -1..1,-1..1 (fill 일 때 보일 곳)
        --rate nearest | blend | motion | speed | gpu | ai   motion(CPU)은 오래 걸리고, speed 는 한 장도 버리지 않고 빠르기를 바꿉니다
                                               gpu 는 그래픽카드가, ai 는 AI 가 사이 장면을 만듭니다 (크게 움직일 때는 ai)
        --up cpu | gpu | ai                    크게 만드는 방법. ai 는 압축 얼룩도 지웁니다 (크기가 그대로여도)
        --kind real | animation | clean  --clean light | normal | strong      --up ai 일 때: 담긴 것 · 얼룩 지우기
        --keep-fixed off | normal | strong     멈춰 있는 글자 · 조준점 지키기 (--rate gpu | ai)
        --keep-box 0.1,0.1,0.3,0.3;…           손대지 않을 칸: 왼쪽,위,오른쪽,아래 (0~1)
        --vfr off | same | motion | source | ""parts:0:00-0:10=60,1:20-2:00=15""   가변 프레임
                                               same 은 똑같은 화면 빼기, motion 은 잠잠할 때 느리게 (--min-fps 10)
        --test                                 짧게 만들어 보고 속도 · 시간 · 크기만 알려 줌
        --quality high | small | prores  --fast  --encoder auto | nvenc | amf | qsv | sw  --dry-run (계산만)
  CutSmith pack <프로젝트.enow> -o <묶음.enowz>     프로젝트와 원본을 한 파일로 (휴대폰으로 보낼 때)
  CutSmith unpack <묶음.enowz> [-o <새 폴더>]
  CutSmith presets [프로젝트.enow]              내보내기 프리셋 목록, 또는 저마다 나올 결과
  CutSmith captions <파일|프로젝트.enow> -o <자막.srt|.ass>      말소리를 자막으로 (이 PC 안에서만)
        --model base | small | turbo (처음 한 번 받음)  --lang auto | ko | en | ja …  --style normal | short | word | karaoke  --english  --cpu
  CutSmith record -o <결과.mp4|.wav> --seconds 초
        --screen 1 | --window ""제목"" | --cam ""이름""   --sound default | ""이름""   --mic default | ""이름""
        --fps 30 | 60  --no-cursor";
    }

    /// <summary>시험용: 화면과 같은 편집 동작을 글로 적은 순서대로 한다</summary>
    static partial class Script
    {
        public static int Run(Ed e, string file)
        {
            Kit.Set("sub.style", null); Kit.Set("sub.y", null); e.H.Reset(e.P); int ln = 0, bad = 0; long T(string s) => (long)Math.Round(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture) * En.TPS); foreach (var raw in File.ReadAllLines(file))
            {
                ln++; var w = Cli.Parse(Split(raw)); if (w.Count == 0 || w[0].StartsWith("#")) continue; string c = w[0]; w.RemoveAt(0); var t0 = System.Diagnostics.Stopwatch.StartNew(); try
                {
                    switch (c)
                    {
                        case "new": e.New(); break; case "edition": e.Edition = (Edition)Enum.Parse(typeof(Edition), w[0]); break; case "add": { var er = e.AddFiles(w); foreach (var x in er) { Console.WriteLine("ADD " + x); bad++; } break; } case "now": e.Now = e.P.Snap(T(w[0])); break; case "split": e.Split(w.Count > 0); break; case "head": e.CutHead(); break; case "tail": e.CutTail(); break; case "sel": e.Select(w.Select(i => e.P.Main.Clips[int.Parse(i)].Id).ToArray()); break; case "del": e.Delete(); break; case "move": e.MoveMain(new List<long> { e.P.Main.Clips[int.Parse(w[0])].Id }, int.Parse(w[1])); break; case "dup": e.Duplicate(); break; case "copy": e.Copy(); break; case "paste": e.Paste(); break; case "join": e.Join(); break; case "undo": e.Undo(); break; case "redo": e.Redo(); break; case "trimhead": e.Trim(e.P.Main.Clips[int.Parse(w[0])], true, T(w[1])); break; case "trimtail": e.Trim(e.P.Main.Clips[int.Parse(w[0])], false, T(w[1])); break;
                        case "quiet": e.RemoveRanges(e.Silences(double.Parse(w[0]), double.Parse(w[1]), double.Parse(w[2])), "q"); break; case "save": e.Save(w[0]); break; case "open": e.Open(w[0]); break; case "autosave": AutoSave.Now(e); break; case "recover": { var l = AutoSave.Orphans(); Console.WriteLine("ORPHANS " + l.Count); e.Recover(l[0], AutoSave.OrigOf(l[0])); break; } case "kill": System.Diagnostics.Process.GetCurrentProcess().Kill(); break;
                        case "rate": e.Do("r", () => e.SetRate(int.Parse(w[0]), int.Parse(w[1]))); break; case "export": { string o = w[0], m = w[1]; w.RemoveRange(0, 2); if (CliApp.Export(e, w, o, m) != 0) bad++; break; }
                        case "expect": { string got = Dump(e), want = string.Join(" ", w); bool ok = got == want; if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "FAIL ") + ln + ": " + got + (ok ? "" : "   기대 " + want)); break; }
#if !LINUX
                            case "setupargs": Console.WriteLine("ARGS " + Updater.SetupArgs(w[0], w.Count > 1)); break;
#endif
                            case "why": Console.WriteLine("WHY " + (e.WhyNotLossless() ?? "-")); break;
                        case "time": { var sw = System.Diagnostics.Stopwatch.StartNew(); e.Do("t", () => e.P.Main.Clips[0].Tint++); Console.WriteLine("TIME " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + "ms 클립 " + e.P.Main.Clips.Count); break; } case "splitevery": { double s = double.Parse(w[0], System.Globalization.CultureInfo.InvariantCulture); for (double x = s; x < e.P.Dur / (double)En.TPS; x += s) { e.Now = e.P.Snap((long)(x * En.TPS)); e.Split(); } break; }
                        default: if (!More(e, c, w)) { Console.WriteLine("?? " + c); bad++; } break;
                    }
                }
                catch (Exception ex) { Console.WriteLine("FAIL " + ln + ": " + raw + " → " + ex.Message); bad++; } if (t0.ElapsedMilliseconds > 2500) Console.WriteLine("  느림 " + raw + " " + t0.ElapsedMilliseconds + "ms");
            }
            Console.WriteLine("실패 " + bad + "개"); return bad == 0 ? 0 : 1;
        }
        static bool More(Ed e, string c, List<string> w) { bool r = false; MoreX(e, c, w, ref r); return r; } static partial void MoreX(Ed e, string c, List<string> w, ref bool ok);
        /// <summary>본편을 '파일번호@시작프레임+길이프레임' 으로</summary>
        static string Dump(Ed e) => string.Join(" ", e.P.Main.Clips.Select(c => c.Media + "@" + e.P.FrameAt(c.In + e.P.Frame / 20) + "+" + e.P.FrameAt(c.Dur + e.P.Frame / 20)));
        static string[] Split(string s) { var r = new List<string>(); var b = new System.Text.StringBuilder(); bool q = false, any = false; foreach (char c in s) { if (c == '"') { q = !q; any = true; } else if (c == ' ' && !q) { if (any) r.Add(b.ToString()); b.Clear(); any = false; } else { b.Append(c); any = true; } } if (any) r.Add(b.ToString()); return r.ToArray(); }
    }

    /// <summary>개발용 화면 찍기: --shot 폴더 [프로젝트] [--en] [--edition N]</summary>
    static class Shot
    {
        public static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Rc r, int n); struct Rc { public int L, T, R, B; }
        /// <summary>화면이 아니라 그 창만 찍는다 (다른 창이 위에 있어도 섞이지 않게)</summary>
        public static void Take(Form f, string path) { var r = f.Bounds; DwmGetWindowAttribute(f.Handle, 9, out var q, 16); using (var b = new Bitmap(r.Width, r.Height)) { using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); } var c = Rectangle.Intersect(new Rectangle(q.L - r.X, q.T - r.Y, q.R - q.L, q.B - q.T), new Rectangle(0, 0, b.Width, b.Height)); using (var o = b.Clone(c.Width > 0 ? c : new Rectangle(0, 0, b.Width, b.Height), b.PixelFormat)) o.Save(path); } }
        public static int Run(string[] a)
        {
            DevShot.On = true; string dir = a[1], pj = a.Skip(2).FirstOrDefault(x => !x.StartsWith("--")); Directory.CreateDirectory(dir); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); I18n.Init(a.Contains("--en") ? "en" : "ko"); string suf = a.Contains("--en") ? "-en" : ""; double at = double.Parse(a.FirstOrDefault(x => x.StartsWith("--at="))?.Substring(5) ?? "3", System.Globalization.CultureInfo.InvariantCulture); bool all = a.Contains("--all"); En.Init(); Hw.Now();
            MainForm.ShotTop = a.Contains("--top"); if (pj != null && pj.EndsWith(".enow")) Ed.I.Open(Path.GetFullPath(pj));
            foreach (var th in a.Contains("--dark") ? new[] { "dark" } : new[] { "light", "dark" })
            {
                Kit.Set("theme", th); Kit.ApplyTheme(); var f = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(30, 20) }; f.Show(); Pump(400); if (pj == null) Take(f, Path.Combine(dir, "empty-" + th + suf + ".png")); else { if (pj.EndsWith(".enow")) f.OpenFile(Path.GetFullPath(pj)); else f.AddOnStart(new[] { Path.GetFullPath(pj) }); f.Shot(at); var cva = a.FirstOrDefault(x => x.StartsWith("--cover=")); if (cva != null) { var q = cva.Substring(8).Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var cc = Ed.I.P.Main.At(Ed.I.Now); Ed.I.Select(cc.Id); Ed.I.Cover(cc, new RectangleF(q[0], q[1], q[2], q[3]), null, false); cc.SX.V = q[4]; Ed.I.Refresh(); Pump(300); } int tab = a.Contains("--stills") ? 4 : a.Contains("--fx") ? 3 : a.Contains("--mixer") ? 2 : a.Contains("--subs") ? 1 : 0; f.Tab(tab); Pump(1800); if (tab == 2) { Prefs.Volume = 0; Ed.I.ApplyPlayer(); Ed.I.Play(); Pump(900); } Take(f, Path.Combine(dir, "main-" + (tab == 3 ? "fx-" : tab == 2 ? "mixer-" : tab == 1 ? "subs-" : "") + th + suf + ".png")); }
                if (a.Contains("--tools")) { var m = f.ToolsMenuX(); m.Show(f, new Point(760, 40)); Pump(500); using (var b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, "tools-" + th + suf + ".png")); } m.Close(); Queue.Items.Add(new Queue.Item { Out = "C:\\영상\\여행.mp4", P = 1, State = 2 }); Queue.Items.Add(new Queue.Item { Out = "C:\\영상\\여행 세로.mp4", P = .42, State = 1 }); QueueForm.Show_(f); Pump(300); var qf = Application.OpenForms.OfType<QueueForm>().First(); Take(qf, Path.Combine(dir, "queue-" + th + suf + ".png")); qf.Close(); Queue.Items.Clear(); var sc = new ScopeForm(Ed.I, f); sc.Show(); Pump(700); Take(sc, Path.Combine(dir, "scope-" + th + suf + ".png")); sc.Close(); }
#if !LINUX
                if (a.Contains("--rec")) { var vs = Ed.I.P.Media.Where(x => x.Kind == "video").Select(x => x.Path).ToList(); Rec.TestScr = vs[0]; Rec.TestCam = vs[1 % vs.Count]; Rec.Folder = "C:\\"; Kit.Set("rec.count", true); var rf = new RecForm(Ed.I, f); rf.Show(); rf.Tick_("cam", true); rf.Tick_("mic", true); Pump(1500); Take(rf, Path.Combine(dir, "rec-" + th + suf + ".png")); rf.Close(); var nf = new NarrForm(Ed.I, f); nf.Show(); Pump(500); Take(nf, Path.Combine(dir, "narr-" + th + suf + ".png")); nf.Close(); Kit.Set("rec.dir", null); }
#endif
                if (a.Contains("--seq"))
                {
                    void Sh(string n, Form d, int ms = 900) { d.StartPosition = FormStartPosition.Manual; d.Location = new Point(80, 60); d.Show(f); Pump(ms); Take(d, Path.Combine(dir, n + "-" + th + suf + ".png")); d.Close(); d.Dispose(); }
                    var vm = Ed.I.P.Media.FirstOrDefault(x => x.Kind == "video"); if (vm != null) { var sf = new SourceForm(Ed.I, vm); sf.Set(true, En.TPS * 2); sf.Set(false, En.TPS * 5); Sh("source", sf); } if (Ed.I.P.Main.Clips.Any(c => Ed.I.P.SeqOf(c)?.Multi == true)) Sh("multi", new MultiForm(Ed.I, f), 1500);
                    using (var tm = new Timer { Interval = 900 }) { tm.Tick += (x, y) => { tm.Stop(); var sd = Application.OpenForms.Cast<Form>().LastOrDefault(q => q != f && q.Visible); if (sd != null) { Take(sd, Path.Combine(dir, "speech-" + th + suf + ".png")); sd.Close(); } }; tm.Start(); f.SpeechDlgX(); }
                    Sh("update", new UpdateForm(f, new ReleaseInfo { Ver = new Version(9, 9, 9), Tag = "v9.9.9", SetupSize = 90000000, PortableSize = 90000000, Notes = "### 예시\n\n- 달라진 점이 여기에 나옵니다." }));
                }
                if (all) { void Dlg(string n, Form d, Action pre = null) { d.StartPosition = FormStartPosition.Manual; d.Location = new Point(80, 60); d.Show(f); Pump(500); pre?.Invoke(); Pump(300); Take(d, Path.Combine(dir, n + "-" + th + suf + ".png")); d.Close(); d.Dispose(); } if (pj != null) { Dlg("export", new ExportDialog(Ed.I)); Dlg("export-enc", new ExportDialog(Ed.I, 2)); var xp = new ExportDialog(Ed.I); Dlg("presets", xp, () => { var sp = ExPresets.Get("shorts"); xp.List.Sel = sp.Id; xp.Use(sp); Pump(1500); xp.ShowPath("D:\\영상\\저녁 산책 쇼츠 · 릴스 · 틱톡.mp4"); }); } var s = new SettingsForm(); s.StartPosition = FormStartPosition.Manual; s.Location = new Point(80, 60); s.Show(f); foreach (var k in s.NavKeys()) { s.ShowPage(k); Pump(350); Take(s, Path.Combine(dir, "set-" + k + "-" + th + suf + ".png")); } s.MarkRebuilding(); s.Close(); s.Dispose(); for (int i = 0; i < 2; i++) Dlg("setup" + i, new SetupWizard(i)); }
                f.Close(); f.Dispose(); Pump(200);
            }
            Environment.Exit(0); return 0;
        }
    }
    public sealed partial class MainForm { public static bool ShotTop; public void Shot(double at) { _tl.Fit(); if (at >= 0) { _tl.Pps = Math.Max(_tl.Pps, T.Dpi(70)); E.Seek((long)(at * En.TPS)); var c = (ShotTop ? E.P.Tracks.Where(t => t.Video && t.Role == "" && t != E.P.Main).Select(t => t.At(E.Now)).LastOrDefault(x => x != null) : null) ?? E.P.Main.At(E.Now); if (c != null) E.Select(c.Id); } } }
}
