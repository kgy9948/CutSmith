// 개발용 화면 시험: 실제 창에 마우스 · 키 메시지를 보내 편집 결과를 확인한다.  --uitest 결과파일 영상1 영상2 [--classic]
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    static partial class UiTest
    {
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        sealed class Out { public string Path; public void AppendLine(string s) { File.AppendAllText(Path, s + "\r\n"); } } static readonly Out Log = new Out(); static int _bad; static MainForm F; static Ed E => Ed.I;
        static void Ok(bool c, string s) { Log.AppendLine((c ? "ok   " : "FAIL ") + s); if (!c) _bad++; }
        static IntPtr L(int x, int y) => (IntPtr)((y << 16) | (x & 0xFFFF));
        static void Down(Control c, int x, int y) => SendMessage(c.Handle, 0x201, (IntPtr)1, L(x, y)); static void Move(Control c, int x, int y) => SendMessage(c.Handle, 0x200, (IntPtr)1, L(x, y)); static void Up(Control c, int x, int y) => SendMessage(c.Handle, 0x202, IntPtr.Zero, L(x, y));
        static void Click(Control c, int x, int y) { Down(c, x, y); Up(c, x, y); Shot.Pump(30); }
        static void Drag(Control c, int x, int y, int x2, int y2) { Down(c, x, y); for (int i = 1; i <= 8; i++) { Move(c, x + (x2 - x) * i / 8, y + (y2 - y) * i / 8); Shot.Pump(12); } Up(c, x2, y2); Shot.Pump(300); }
        static void Key(Keys k) { F.TestKey(k); Shot.Pump(60); }
        static string Seq() => string.Join(" ", E.P.Main.Clips.Select(c => c.Media + "@" + E.P.FrameAt(c.In + E.P.Frame / 20) + "+" + E.P.FrameAt(c.Dur + E.P.Frame / 20)));
        static void Is(string want, string what) { string g = Seq(); Ok(g == want, what + ": " + g + (g == want ? "" : "   기대 " + want)); }
        static T Find<T>(Control c) where T : Control { foreach (Control x in c.Controls) { if (x is T t) return t; var r = Find<T>(x); if (r != null) return r; } return null; }
        public static int Run(string[] a)
        {
            DevShot.On = true; Log.Path = a[1]; File.WriteAllText(a[1], ""); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); I18n.Init("ko"); Kit.Set("theme", "dark"); Kit.ApplyTheme(); Prefs.FixedNow = !a.Contains("--classic"); Prefs.Volume = 0; Kit.Set("keys.set", "classic"); Prefs.Edition = Edition.Cuts; En.Init(); var files = a.Skip(2).Where(x => !x.StartsWith("--")).Select(Path.GetFullPath).ToArray();
            F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(500);
            try { if (a.Contains("--update")) Update_(); else if (a.Contains("--mem")) Mem(files); else { bool only = a.Contains("--rec") || a.Contains("--seq") || a.Contains("--more") || a.Contains("--still") || a.Contains("--words") || a.Contains("--branch") || a.Contains("--labs") || a.Contains("--keys") || a.Contains("--layout") || a.Contains("--before") || a.Contains("--convert") || a.Contains("--match") || a.Contains("--export") || a.Contains("--guide") || a.Contains("--v13") || a.Contains("--hunt") || a.Contains("--mode") || a.Contains("--v14") || a.Contains("--enh") || a.Contains("--perf") || a.Contains("--magnet"); if (!only) { Cuts(files); Later(files); Acts(files); } if (!only || a.Contains("--seq")) Seqs(files); if (!only || a.Contains("--rec")) Recs(files); if (!only || a.Contains("--more")) More(files); if (a.Contains("--still")) Stills(files); if (a.Contains("--words")) WordsUi(files); if (a.Contains("--branch")) BranchUi(files); if (a.Contains("--labs")) LabsUi(files); if (a.Contains("--keys")) KeysUi(files); if (a.Contains("--before")) Before(files); if (a.Contains("--layout")) LayoutUi(files); if (a.Contains("--match")) MatchUi_(files); if (a.Contains("--convert")) ConvertUi_(files); if (a.Contains("--export")) ExportUi(files); if (a.Contains("--guide")) GuideUi(); if (a.Contains("--v13")) V13(files); if (a.Contains("--hunt")) Hunt(files); if (a.Contains("--mode")) Modes(files); if (a.Contains("--v14")) New14(files); if (a.Contains("--enh")) EnhUi(files); if (a.Contains("--perf")) PerfUi(files); if (a.Contains("--magnet")) MagnetUi(files); } } catch (Exception ex) { Ok(false, "예외 " + ex); }
            Shot.Take(F, a[1] + ".png"); Log.AppendLine("실패 " + _bad + "개"); Environment.Exit(_bad == 0 ? 0 : 1); return 0;
        }
        static partial void Later(string[] f);
        // ── 메모리 측정: 봉우리를 0.1초마다 잰다 (전용 메모리 · GPU 전용 메모리) ──
        static long _ram, _gpu; static volatile bool _stop; static string _inst;
#if LINUX
        static long GpuNow() => 0;
#else
        static long GpuNow() { try { if (_inst == null) { var cat = new System.Diagnostics.PerformanceCounterCategory("GPU Process Memory"); _inst = cat.GetInstanceNames().Where(n => n.StartsWith("pid_" + System.Diagnostics.Process.GetCurrentProcess().Id + "_")).OrderByDescending(n => new System.Diagnostics.PerformanceCounter("GPU Process Memory", "Dedicated Usage", n, true).RawValue).FirstOrDefault(); } return _inst == null ? 0 : new System.Diagnostics.PerformanceCounter("GPU Process Memory", "Dedicated Usage", _inst, true).RawValue; } catch { return 0; } }
#endif
        static void Sampler() { new System.Threading.Thread(() => { while (!_stop) { using (var p = System.Diagnostics.Process.GetCurrentProcess()) _ram = Math.Max(_ram, p.PrivateMemorySize64); _gpu = Math.Max(_gpu, GpuNow()); System.Threading.Thread.Sleep(250); } }) { IsBackground = true }.Start(); }
        static void Step(string n, Action a) { _ram = _gpu = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); a(); double ms = sw.Elapsed.TotalMilliseconds; Shot.Pump(300); long ram; using (var p = System.Diagnostics.Process.GetCurrentProcess()) ram = p.PrivateMemorySize64; if (E.Player == IntPtr.Zero) { Log.AppendLine(n + ": 재생기가 닫혀 있음 (창 " + F.IsDisposed + ")"); Environment.Exit(3); } En.en_state(E.Player, out var st); Log.AppendLine($"{n}: 최고 {_ram >> 20} MB · 지금 {ram >> 20} MB · GPU 최고 {_gpu >> 20} MB (텍스처 {st.Vram >> 20}) · 디코더 {st.Readers} · {ms:0}ms"); }
        static long T0(double s) => E.P.Snap((long)(s * En.TPS));
        static void Mem(string[] f)
        {
            Sampler(); var tl = Find<TimelineView>(F); var rnd = new Random(7); Step("빈 창", () => Shot.Pump(800)); Step("열기", () => { F.AddOnStart(new[] { f[0] }); Shot.Pump(1500); }); long D() => E.P.Dur;
            Step("아무 데나 옮기기 30번", () => { for (int i = 0; i < 30; i++) { E.Seek((long)(rnd.NextDouble() * D())); Shot.Pump(200); } }); int d0 = 0; Step("재생 8초", () => { E.Play(); Shot.Pump(8000); E.Pause(); }); En.en_state(E.Player, out var st); d0 = st.Dropped; Log.AppendLine("  놓친 프레임 " + d0);
            Step("타임라인 크게 · 작게 · 훑기", () => { foreach (double z in new[] { .2, 2, 20, 120 }) { tl.Pps = z; for (int i = 0; i < 6; i++) { E.Seek((long)(rnd.NextDouble() * D())); Shot.Pump(120); } } });
            double cut = 3.6; Step("2000조각으로 나누기", () => { E.Do("t", () => { var c = E.P.Main.Clips[0]; long d = c.Dur, n = E.P.Snap((long)(cut * En.TPS)); var l = new System.Collections.Generic.List<Clip>(); for (long t = 0; t < d; t += n) { var k = c.Copy(E.P.NextId++); k.In = c.In + t; k.Start = t; k.Dur = Math.Min(n, d - t); l.Add(k); } for (int i = l.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var x = l[i]; l[i] = l[j]; l[j] = x; } E.P.Main.Clips.Clear(); long s = 0; foreach (var k in l) { k.Start = s; s += k.Dur; E.P.Main.Clips.Add(k); } }); Shot.Pump(500); }); Log.AppendLine("  클립 " + E.P.Main.Clips.Count + "개");
            Step("편집 50번 (나누기 · 지우기 · 되돌리기)", () => { double worst = 0; for (int i = 0; i < 50; i++) { var sw = System.Diagnostics.Stopwatch.StartNew(); E.Now = E.P.Snap((long)(rnd.NextDouble() * D())); switch (i % 3) { case 0: E.Split(); break; case 1: E.CutTail(); break; default: E.Undo(); break; } Application.DoEvents(); worst = Math.Max(worst, sw.Elapsed.TotalMilliseconds); } Log.AppendLine($"  가장 느린 편집 {worst:0.0}ms"); });
            { var sw = System.Diagnostics.Stopwatch.StartNew(); double T1() { double v = sw.Elapsed.TotalMilliseconds; sw.Restart(); return v; } E.P.Main.Sort(); T1(); string js = E.P.ToJson(true); double a1 = T1(); En.en_timeline(E.Player, js); double a2 = T1(); E.H.Commit(E.P, "x", null); double a3 = T1(); E.LosslessSegs(); double a4 = T1(); E.WhyNotLossless(); double a5 = T1(); E.Live(); double a6 = T1(); F.Refresh(); double a7 = T1(); Log.AppendLine($"  json {a1:0.0} 엔진 {a2:0.0} 기록 {a3:0.0} 구간 {a4:0.0} 까닭 {a5:0.0} Live {a6:0.0} 그리기 {a7:0.0} ms, 크기 {js.Length >> 10}KB"); }
            Step("이음매 많은 재생 8초", () => { E.Seek(E.P.Main.Clips[10].Start); Shot.Pump(300); E.Play(); Shot.Pump(8000); E.Pause(); }); En.en_state(E.Player, out st); Log.AppendLine("  놓친 프레임 " + (st.Dropped - d0)); Step("훑기 40번", () => { tl.Pps = 30; for (int i = 0; i < 40; i++) { E.Seek((long)(rnd.NextDouble() * D())); Shot.Pump(80); } }); Step("쉬는 상태 3초", () => Shot.Pump(3000));
            if (EditionInfo.Max >= Edition.Acts) { E.Edition = Edition.Acts; var m0 = E.P.Media[0]; Step("겹친 4K 두 개 + 효과 3개 + 자막 500개", () => { E.Do("t", () => { for (int q = 0; q < 2; q++) { var c = E.NewClip(m0); c.In = En.TPS * (600 + q * 900); c.Dur = E.P.Snap(En.TPS * 1200); c.Scale.V = .4; c.X.V = q == 0 ? -.25 : .25; E.PutFree(c, 0); } E.P.Main.Clips[0].Fx.Add(FxCat.Make("glow")); E.P.Main.Clips[1].Fx.Add(FxCat.Make("color")); foreach (var c in E.P.Main.Clips.Take(60)) c.Fx.Add(FxCat.Make("grain")); for (int q = 0; q < 500; q++) { var c = new Clip { Id = E.P.NextId++, Type = "title", Dur = En.TPS, Text = Subs.Style }; c.Text.Text = "자막 " + q; c.Y.V = .43; E.PutFree(c, En.TPS * 2L * q, E.SubTrack, "sub"); } }); E.Seek(T0(5)); Shot.Pump(1500); }); En.en_state(E.Player, out st); int d1 = st.Dropped; Step("4K 세 겹 재생 6초", () => { E.Play(); Shot.Pump(6000); E.Pause(); }); En.en_state(E.Player, out st); Log.AppendLine("  놓친 프레임 " + (st.Dropped - d1)); Step("쉬게 하기", () => { En.en_trim(E.Player); GC.Collect(); Shot.Pump(1500); }); } _stop = true; Log.AppendLine("디스크 캐시 " + Kit.Size(Cache.DiskBytes()));
        }
        static void Cuts(string[] f)
        {
            var tl = Find<TimelineView>(F); var nb = Find<NowBar>(F); F.AddOnStart(new[] { f[0], f[1] }); Shot.Pump(600); Is("1@0+600 2@0+360", "두 파일 놓기"); int X(double s) => tl.PixelOf((long)(s * En.TPS)); int mid = tl.MidY; long T(double s) => E.P.Snap((long)(s * En.TPS)); double N() => Math.Round(E.Now / (double)En.TPS, 2);
            Ok(X(0) >= 0 && X(32) <= tl.Width + 1 || Prefs.FixedNow, "처음에 전체가 보임 " + X(0) + ".." + X(32)); tl.Pps = 40; Shot.Pump(50); E.Seek(T(5)); Shot.Pump(500); Key(Keys.S); Log.AppendLine("  지금 " + N()); Is("1@0+150 1@150+450 2@0+360", "S 로 나누기"); E.Seek(T(7)); Shot.Pump(400); Key(Keys.Q); Is("1@0+150 1@210+390 2@0+360", "Q 앞 지우기"); Ok(N() == 5, "앞을 지우면 지금 선이 이음매로 " + N()); E.Seek(T(10)); Shot.Pump(300); Key(Keys.W); Is("1@0+150 1@210+150 2@0+360", "W 뒤 지우기");
            Key(Keys.Control | Keys.Z); Is("1@0+150 1@210+390 2@0+360", "되돌리기"); E.Redo(); Is("1@0+150 1@210+150 2@0+360", "다시 하기");
            // 가위 손잡이
            E.Seek(T(12)); Shot.Pump(500); int bx = X(12), by = T_(12); Click(tl, bx, by); Is("1@0+150 1@210+150 2@0+60 2@60+300", "가위 손잡이로 나누기"); E.Undo(); Shot.Pump(50);
            // 끌어서 순서 바꾸기: 2번 영상을 맨 앞으로
            E.Seek(T(6)); Shot.Pump(600); Drag(tl, X(11), mid, X(1), mid); Is("2@0+360 1@0+150 1@210+150", "끌어서 맨 앞으로"); E.Undo(); Shot.Pump(300);
            // 가장자리 끌기: 첫 클립 끝을 2초 줄이기
            E.Seek(T(6)); Shot.Pump(600); int x0 = X(5) - T__(3); Drag(tl, x0, mid, x0 - (int)(2 * tl.Pps), mid); Is("1@0+90 1@210+150 2@0+360", "끝 끌어 줄이기"); Shot.Pump(400); x0 = X(3) + T__(3); Drag(tl, x0, mid, x0 - (int)(1 * tl.Pps), mid); Is("1@0+90 1@180+180 2@0+360", "앞 끌어 늘리기"); E.Undo(); E.Undo(); Shot.Pump(100); Is("1@0+150 1@210+150 2@0+360", "끌기 두 번 되돌리기");
            // 문지르기 · 필름 지도 · 휠
            E.Seek(T(8)); Shot.Pump(600); if (Prefs.FixedNow) { Drag(tl, 500, tl.Height - T__(38), 500 + (int)(2 * tl.Pps), tl.Height - T__(38)); Ok(Math.Abs(N() - 6) < .06, "빈 곳을 끌어 문지르기 " + N()); } else { Click(tl, X(9), T__(8)); Ok(Math.Abs(N() - 9) < .06, "눈금을 눌러 옮기기 " + N()); }
            Click(tl, tl.Width / 2, tl.Height - T__(12)); Ok(Math.Abs(N() - E.P.Dur / (double)En.TPS / 2) < .1, "필름 지도 가운데 누르기 " + N()); double p0 = tl.Pps; SendMessage(tl.Handle, 0x20A, (IntPtr)((120 << 16) | 8), L(300, 300)); Shot.Pump(50);
            // 재생
            E.Seek(T(1)); Shot.Pump(300); var sw = System.Diagnostics.Stopwatch.StartNew(); Key(Keys.Space); Ok(E.Playing, "Space 로 재생"); Shot.Pump(2000); double adv = E.Now / (double)En.TPS - 1, el = sw.Elapsed.TotalSeconds; Shot.Pump(0); Ok(Math.Abs(adv - el) < .2, $"재생 {adv:0.00}초 / 실제 {el:0.00}초"); Key(Keys.Space); Ok(!E.Playing, "Space 로 멈춤"); double q = N(); Key(Keys.Right); Ok(Math.Abs(N() - q - 1 / 30.0) < .011, "→ 한 프레임 " + q + "→" + N()); Key(Keys.Down); Ok(E.Edges().Contains(E.Now), "↓ 다음 이음매 " + N()); En.en_state(E.Player, out var st); Ok(st.RenderW > 100, "미리보기 " + st.RenderW + "×" + st.RenderH + " 하드웨어 " + st.Hw);
            // 재생 단추 (Now 바 가운데)
            Click(nb, tl.CenterX, nb.Height / 2); Ok(E.Playing, "재생 단추"); Click(nb, tl.CenterX, nb.Height / 2); Ok(!E.Playing, "재생 단추로 멈춤"); Click(tl, X(E.Now / (double)En.TPS) + 30, mid); Ok(E.Sel.Count == 1, "눌러서 고르기"); int n0 = E.P.Main.Clips.Count; Key(Keys.Delete); Ok(E.P.Main.Clips.Count == n0 - 1, "Delete"); E.Undo(); Shot.Pump(200);
            // 화면 다시 만들기(테마)와 상태 유지
            string keep = Seq(); int cnt = E.H.Count; Ok(cnt > 2, "되돌리기 기록 " + cnt); Ok(Seq() == keep, "유지"); var proc = System.Diagnostics.Process.GetCurrentProcess(); proc.Refresh(); Log.AppendLine("메모리 " + (proc.PrivateMemorySize64 >> 20) + " MB");
            int T_(int s) => T__(14); int T__(int v) => NowKit.UI.T.Dpi(v);
        }
    }
    public sealed partial class TimelineView { public int PixelOf(long t) => X(t); public int MidY { get { Rows(); var r = _rows.First(q => q.T == E.P.Main); return r.Y + r.H / 2; } } }
}
