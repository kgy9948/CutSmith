// 편집할 때의 빠르기: 마우스 · 글쇠를 넣고 그림이 나올 때까지, 그리고 화면 스레드가 멈춘 시간.  --uitest 기록.txt 영상 --perf
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        [DllImport("CutSmith.Engine.dll", EntryPoint = "en_shown")] static extern int Shown0(IntPtr h, out long pos, out double at, out long kind);
        static void PerfUi(string[] f)
        {
            var old = Prefs.FixedNow; Renew(Edition.Acts, new[] { f[0] }); F.MinimumSize = Size.Empty; F.Bounds = new Rectangle(0, 0, 1920, 1040); var c = E.P.Main.Clips[0]; E.Do("t", () => c.VOut = Math.Min(c.Dur / 2, En.TPS * 130)); E.Select(c.Id); var tl = Find<TimelineView>(F); tl.Pps = 15.5; Shot.Pump(1500);
            bool made = true; var w0 = Stopwatch.StartNew(); if (Environment.GetEnvironmentVariable("WAITSCRUB") is string ws) { while (w0.Elapsed.TotalSeconds < double.Parse(ws) && !ScrubReady(c)) Shot.Pump(100); made = ScrubReady(c); Log.AppendLine("작은 그림 준비 " + made + " " + w0.Elapsed.TotalSeconds.ToString("0.0") + "초"); }
            var hand = new List<double>(); var first = new List<double>(); var exact = new List<double>(); double stall = 0; var clk = Stopwatch.StartNew(); double Ms() => clk.Elapsed.TotalMilliseconds; int N() => Shown0(E.Player, out _, out _, out _); long Pos() { Shown0(E.Player, out long p, out _, out _); return p; }
            void Beat() { double a = Ms(); Application.DoEvents(); stall = Math.Max(stall, Ms() - a); } void Rest(double ms) { double e = Ms() + ms; while (Ms() < e) { Beat(); System.Threading.Thread.Sleep(1); } }
            void Say(string n) { string Q(List<double> v) { if (v.Count == 0) return "-"; v.Sort(); return v[v.Count / 2].ToString("0") + "/" + v[(int)((v.Count - 1) * .95)].ToString("0") + "/" + v.Last().ToString("0"); } Log.AppendLine($"{n,-34} 처리 {Q(hand),-12} 첫 그림 {Q(first),-12} 그 장 {Q(exact),-12} 가장 긴 멈춤 {stall:0} ms"); hand.Clear(); first.Clear(); exact.Clear(); stall = 0; }
            void Act(Action a, bool want = true) { int n = N(); double t = Ms(); a(); hand.Add(Ms() - t); stall = Math.Max(stall, Ms() - t); bool got = false; while (Ms() - t < 1500) { Beat(); if (!got && N() != n) { got = true; first.Add(Ms() - t); if (!want) break; } if (got && Pos() == (E.Now >= E.P.Dur ? E.P.Dur - E.P.Frame : E.Now)) { exact.Add(Ms() - t); break; } System.Threading.Thread.Sleep(1); } Rest(8); }
            int y = tl.Height / 2, ry = 10; var rnd = new Random(3); E.Seek(Tp(100)); Rest(400); Say("(준비)");
            foreach (bool fix in new[] { true, false })
            {
                Prefs.FixedNow = fix; E.Seek(Tp(100)); tl.Look = new[] { E.Now, 0L }; Rest(500); stall = 0; string nm = fix ? "가운데 선: " : "움직이는 선: ";
                foreach (int dir in new[] { 1, -1 }) foreach (int px in new[] { 3, 14 }) { int x = tl.CenterX + 260 * (fix ? dir : -dir), x0 = x, mv = 0; Down(tl, x, ry); int n0 = N(); double t0 = Ms(); for (int i = 0; i < 110; i++) { mv += px * dir * (fix ? -1 : 1); if (Math.Abs(mv) > 480) { Up(tl, x + mv, ry); mv = 0; x = x0; Down(tl, x, ry); } double t = Ms(); Move(tl, x + mv, ry); tl.Update(); hand.Add(Ms() - t); stall = Math.Max(stall, Ms() - t); while (Ms() < t0 + (i + 1) * 9) { Beat(); System.Threading.Thread.Sleep(1); } } double el = (Ms() - t0) / 1000; int n1 = N(); double te = Ms(); while (Ms() - te < 1500 && Pos() != E.Now) { Beat(); System.Threading.Thread.Sleep(1); } double r = Ms() - te; Up(tl, x + mv, ry); Log.AppendLine($"  {nm}{(dir > 0 ? "앞으로" : "뒤로")} {px}px/번: 그림 {(n1 - n0) / el:0} 장/초, 멎은 뒤 {r:0} ms"); Say(nm + "끌기"); Rest(300); stall = 0; }
                if (!fix) { for (int i = 0; i < 25; i++) { int x = rnd.Next(150, tl.Width - 40); Act(() => { Down(tl, x, ry); Up(tl, x, ry); }); } Say(nm + "눌러 옮기기"); }
            }
            Prefs.FixedNow = true; E.Seek(Tp(120)); Rest(300); stall = 0; for (int i = 0; i < 40; i++) Act(() => F.TestKey(Keys.Right)); Say("→ 한 장씩"); for (int i = 0; i < 70; i++) Act(() => F.TestKey(Keys.Left)); Say("← 한 장씩");
            for (int i = 0; i < 12; i++) Act(() => E.Seek((long)(rnd.NextDouble() * (E.P.Dur - En.TPS)))); Say("아무 데로");
            for (int i = 0; i < 30; i++) { int k = i; Act(() => { c = E.P.Main.Clips[0]; c.Scale.V = 1 + k * .01; E.Live(); }, false); } Say("크기 밀개"); for (int i = 0; i < 30; i++) { int k = i; Act(() => { c.Opacity.V = 1 - k * .01; E.Live(); }, false); } Say("진하기 밀개"); E.Do("t", () => { c.Scale.V = 1; c.Opacity.V = 1; });
            E.Select(c.Id); Act(() => E.Do("효과", () => c.Fx.Add(FxCat.Make("glow"))), false); Say("효과 넣기"); Act(() => E.Undo(), false); Say("되돌리기");
            E.Seek(Tp(60)); Rest(300); stall = 0; Act(() => F.TestKey(Keys.S), false); Say("나누기"); Act(() => E.Undo(), false); Say("나누기 되돌리기"); for (int i = 0; i < 8; i++) { E.Seek(Tp(40 + i * 20)); Rest(250); stall = 0; Act(() => F.TestKey(Keys.S), false); } Say("나누기 여덟 번");
            E.Seek(E.P.Main.Clips[2].Start + Tp(3)); Rest(400); stall = 0; { var k = E.P.Main.Clips[2]; int x = tl.CenterX - (int)(3 * 15.5); Down(tl, x + 2, y); for (int i = 1; i <= 50; i++) { int q = i; Act(() => Move(tl, x + 2 + q, y), false); } Up(tl, x + 52, y); Say("끝 다듬기"); Rest(300); stall = 0; E.Undo(); Rest(200); }
            { var k = E.P.Main.Clips[2]; E.Seek(k.Start + Tp(5)); Rest(300); stall = 0; int x = tl.CenterX; Down(tl, x, y); for (int i = 1; i <= 40; i++) { double t = Ms(); Move(tl, x + i * 8, y); tl.Update(); hand.Add(Ms() - t); Rest(8); } Up(tl, x + 320, y); Say("클립 끌기"); Rest(200); stall = 0; E.Undo(); Rest(200); }
            for (int i = 0; i < 30; i++) { double t = Ms(); tl.Zoom(i < 15 ? 1.25 : .8, tl.CenterX + 200); tl.Update(); hand.Add(Ms() - t); Rest(8); } Say("타임라인 확대 · 축소"); Rest(800); stall = 0;
            foreach (var ed in new[] { Edition.Edits, Edition.Acts, Edition.Edits, Edition.Acts }) { double t = Ms(); F.EditionX(ed); hand.Add(Ms() - t); Rest(500); } Say("판 바꾸기");
            foreach (int st in new[] { 5, 90, 200 }) { E.Seek(Tp(st)); Rest(700); stall = 0; En.en_state(E.Player, out var a0); int n = N(); double t = Ms(); E.Play(); while (N() == n && Ms() - t < 2000) { Beat(); System.Threading.Thread.Sleep(1); } first.Add(Ms() - t); long p0 = Pos(); while (Pos() == p0 && Ms() - t < 2000) { Beat(); System.Threading.Thread.Sleep(1); } exact.Add(Ms() - t); int n2 = N(); double t2 = Ms(); Rest(4000); double fps = (N() - n2) / (Ms() - t2) * 1000; E.Pause(); En.en_state(E.Player, out var a1); Log.AppendLine($"  재생 {st}초부터: {fps:0.0} 장/초, 놓친 그림 {a1.Dropped - a0.Dropped}"); } Say("재생 시작(첫 그림 · 움직임)");
            Prefs.FixedNow = old; E.Dirty = false;
            using (var m = F.ClipMenuX(E.P.Main.Clips[0])) { Ok(m.Items.Cast<ToolStripItem>().Any(i => i.Text.StartsWith("프록시 만들기")), "클립 메뉴에 프록시 만들기"); MenuShot(m, "clipmenu"); }
            void Mem(string n) { using (var st = new SettingsForm { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { st.Show(F); st.ShowPage("mem"); Shot.Pump(500); Shot.Take(st, Log.Path + "." + n + "1.png"); foreach (var sc in AllOf<ScrollableControl>(st).Where(x => x.VerticalScroll.Visible)) sc.AutoScrollPosition = new Point(0, 330); Shot.Pump(200); Shot.Take(st, Log.Path + "." + n + "2.png"); } }
            Mem("mem"); I18n.Init("en"); Kit.Set("theme", "light"); Kit.ApplyTheme(); Renew(Edition.Acts, new[] { f[0] }); Mem("mem-en"); I18n.Init("ko"); Kit.Set("theme", "dark"); Kit.ApplyTheme(); Renew(Edition.Acts, new[] { f[0] }); E.Dirty = false;
        }
        static long Tp(double s) => E.P.Snap((long)(s * En.TPS));
    }
    public sealed partial class MainForm { public void EditionX(Edition e) => SetEdition(e); }
    static partial class UiTest { static bool ScrubReady(Clip c) => En.en_scrub_share(E.P.MediaOf(c).Path, c.In, c.In + c.SrcLen) >= .999; }
}
