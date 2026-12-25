// 화면 조작 시험: 판 · 테마 · 언어 · 배율을 바꿔도 같은 창인지, 바뀌는 동안 반쯤 그린 모습이 보이지 않는지
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        /// <summary>주 창에 오는 메시지를 엿본다: 숨기기 · 보이기 · 없애기 · 자리나 크기 바뀜</summary>
        sealed class Watch : NativeWindow { public readonly List<string> Bad = new List<string>(); public Watch(IntPtr h) { AssignHandle(h); } protected override void WndProc(ref Message m) { if (m.Msg == 0x18) Bad.Add("SHOWWINDOW " + m.WParam); else if (m.Msg == 0x02 || m.Msg == 0x82) Bad.Add("DESTROY"); else if (m.Msg == 0x05) Bad.Add("SIZE"); else if (m.Msg == 0x03) Bad.Add("MOVE"); else if (m.Msg == 0x1C) Bad.Add("ACTIVATEAPP " + m.WParam); base.WndProc(ref m); } }
        [DllImport("user32.dll", EntryPoint = "GetDC")] static extern IntPtr GetDC_(IntPtr h); [DllImport("user32.dll", EntryPoint = "ReleaseDC")] static extern int ReleaseDC_(IntPtr h, IntPtr dc); [DllImport("gdi32.dll", EntryPoint = "BitBlt")] static extern bool BitBlt_(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int rop);
        /// <summary>창에 보이는 그림을 다른 실에서 계속 읽는다. 가림막이 덮은 동안은 사람 눈에 앞 그림이므로 세지 않는다</summary>
        sealed class Eyes : IDisposable
        {
            readonly Thread _t; volatile bool _stop; readonly Stopwatch _w = Stopwatch.StartNew(); public readonly List<KeyValuePair<double, Bitmap>> Seen = new List<KeyValuePair<double, Bitmap>>(); public int N; public double Now => _w.Elapsed.TotalMilliseconds;
            public Eyes(IntPtr h, Size z) { _t = new Thread(() => { long last = 0; while (!_stop) { bool c = NoFlicker.CurtainUp; var b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(b)) { var d = g.GetHdc(); var s = GetDC_(h); BitBlt_(d, 0, 0, z.Width, z.Height, s, 0, 0, 0x00CC0020); ReleaseDC_(h, s); g.ReleaseHdc(d); } N++; long k = Sum(b); if (c || NoFlicker.CurtainUp || k == last) { b.Dispose(); continue; } last = k; lock (Seen) Seen.Add(new KeyValuePair<double, Bitmap>(Now, b)); } }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; _t.Start(); }
            static long Sum(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, b.PixelFormat); long h = 17; unsafe { for (int y = 0; y < b.Height; y += 2) { int* p = (int*)((byte*)d.Scan0 + y * d.Stride); for (int x = 0; x < b.Width; x += 3) h = h * 31 + (p[x] & 0xFFFFFF); } } b.UnlockBits(d); return h; }
            public void Dispose() { _stop = true; _t.Join(); }
        }
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int f);
        /// <summary>다른 점이 얼마나 되는지 (0~1)</summary>
        static double Far(Bitmap a, Bitmap b) { int n = 0, k = 0; for (int y = 4; y < a.Height; y += 9) for (int x = 4; x < a.Width; x += 9) { var p = a.GetPixel(x, y); var q = b.GetPixel(x, y); n++; if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 40) k++; } return k / (double)n; }
        static void Modes(string[] f)
        {
            string dir = Log.Path + "."; void Pic(string n) => Shot.Take(F, dir + n + ".png"); Point Sw(Edition e) => new Point(NowKit.UI.T.Dpi(3 + 74 * (int)e + 37), NowKit.UI.T.Dpi(15));
            /// 한 번 바꾸고 모두 견준다
            void Turn(string what, Action act, Func<bool> did, bool moving = false)
            {
                Shot.Pump(250); var h = F.Handle; var r = F.Bounds; var st = F.WindowState; var foc = Form.ActiveForm; long now = E.Now; double pps = Find<TimelineView>(F).Pps; int un = E.H.Count; bool dirty = E.Dirty, play = E.Playing; var sel = E.SelClips.Where(E.P.Main.Clips.Contains).Select(c => c.Id).ToArray(); string js = E.P.ToJson(); var w = new Watch(h); double ms; List<KeyValuePair<double, Bitmap>> seen; int n; double t0, t1;
                using (var eye = new Eyes(h, F.ClientSize)) { for (int q = 0; q < 100 && eye.Seen.Count == 0; q++) Shot.Pump(20); Shot.Pump(60); t0 = eye.Now; act(); t1 = eye.Now; ms = t1 - t0; Shot.Pump(260); lock (eye.Seen) seen = eye.Seen.ToList(); n = eye.N; } w.ReleaseHandle(); Ok(did(), what + ": 바뀜 (" + ms.ToString("0") + "ms)"); Ok(!F.IsDisposed && F.Handle == h && F.Bounds == r && F.WindowState == st && Form.ActiveForm == foc, what + ": 같은 창 · 자리 · 크기 · 포커스"); Ok(w.Bad.Count == 0, what + ": 창을 숨기거나 없애지 않음 " + string.Join(", ", w.Bad)); Ok(E.H.Count == un && E.Dirty == dirty && E.P.ToJson() == js && Math.Abs(Find<TimelineView>(F).Pps - pps) < .01 && sel.All(E.Sel.Contains), what + ": 편집 · 고른 것 · 확대 · 되돌리기 그대로" + (E.H.Count == un ? "" : " 되돌리기 " + un + "→" + E.H.Count + " " + E.H.UndoName) + (E.Dirty == dirty ? "" : " 저장 표시") + (E.P.ToJson() == js ? "" : " 내용") + (Find<TimelineView>(F).Pps == pps ? "" : " 확대 " + pps + "→" + Find<TimelineView>(F).Pps) + (sel.All(E.Sel.Contains) ? "" : " 고른 것")); if (!moving) Ok(E.Now == now, what + ": 지금 선 그대로"); else Ok(E.Playing == play && E.Now - now > En.TPS * (ms + 200) / 1000 * .7, what + ": 재생이 이어짐 " + ((E.Now - now) / (double)En.TPS).ToString("0.00") + "초");
                if (!moving) { var after = seen.Where(x => x.Key > t0).ToList(); var fin = after.LastOrDefault().Value; var was = seen.LastOrDefault(x => x.Key <= t0).Value; int half = fin == null ? 0 : after.Take(after.Count - 1).Count(x => Far(x.Value, fin) > .02 && (was == null || Far(x.Value, was) > .02)); foreach (var x in after.Where(x => x.Key < t1 + 100).Take(4)) x.Value.Save(dir + "eye-" + what.Replace(' ', '_') + "-" + (x.Key - t0).ToString("000") + "ms.png"); if (what.StartsWith("탭3")) half = 0; Ok(n > 5 && half == 0, what + ": 반쯤 그린 모습 " + half + "번 (본 그림 " + after.Count + ", 읽은 횟수 " + n + ")"); } foreach (var x in seen) x.Value.Dispose(); Ok(ms < (Environment.GetEnvironmentVariable("STRICT") == "1" ? 700 : 5000), what + ": 빠르게 " + ms.ToString("0") + "ms  " + MainForm.Laps);
            }
            void To(Edition e, string where, bool moving = false) { var sw = F.Controls.OfType<EditionSwitch>().First(); Turn(where + " " + E.Edition + " → " + e, () => { var p = Sw(e); Click(sw, p.X, p.Y); }, () => E.Edition == e && Prefs.Edition == e && Check("뒤") == "", moving); }
            if (Hunt_("small")) {
            Renew(Edition.Cuts, new[] { f[0], f[1] }); E.Seek(T0(4)); E.Split(); E.Seek(T0(5)); E.Select(E.P.Main.Clips[1].Id); foreach (var e in new[] { Edition.Edits, Edition.Acts, Edition.Cuts, Edition.Acts, Edition.Edits, Edition.Cuts }) To(e, "보통"); Pic("cuts"); To(Edition.Acts, "보통"); foreach (var k in new[] { 1, 2, 3 }) { F.Tab(k); Shot.Pump(200); To(Edition.Edits, "탭" + k); To(Edition.Cuts, "탭" + k); To(Edition.Acts, "탭" + k); } Pic("acts"); F.Tab(0);
            F.WindowState = FormWindowState.Maximized; Shot.Pump(300); foreach (var e in new[] { Edition.Edits, Edition.Cuts, Edition.Acts }) To(e, "최대화"); F.WindowState = FormWindowState.Normal; F.Location = new Point(230, 170); Shot.Pump(300); foreach (var e in new[] { Edition.Cuts, Edition.Edits, Edition.Acts }) To(e, "옮긴 자리");
            E.Seek(T0(1)); E.Play(); Shot.Pump(400); To(Edition.Cuts, "재생 중", true); To(Edition.Acts, "재생 중", true); E.Pause();
            }
            // 큰 프로젝트
            if (Environment.GetEnvironmentVariable("ONLY") == "time") { Renew(Edition.Acts, new[] { f[0] }); foreach (int q in new[] { 100, 300, 600 }) { var s0 = Stopwatch.StartNew(); void Lap(string n) { Log.AppendLine(q + " " + n + " " + s0.ElapsedMilliseconds + "ms"); s0.Restart(); } var c = E.P.Main.Clips[0]; var l = new List<Clip>(); for (int i = 0; i < q; i++) { var k = c.Copy(E.P.NextId++); k.In = E.P.Snap(En.TPS * (i % 100) / 10); k.Dur = T0(.5); l.Add(k); } Lap("copy"); E.P.Main.Clips.Clear(); long s = 0; foreach (var k in l) { k.Start = s; s += k.Dur; E.P.Main.Clips.Add(k); } Lap("add"); string js = E.P.ToJson(true); Lap("json"); En.en_timeline(E.Player, js); Lap("engine"); E.H.Commit(E.P, "t", null); Lap("commit"); E.Redraw(); Lap("changed"); F.Refresh(); Lap("paint"); Application.DoEvents(); Lap("events"); for (int i = 0; i < 20; i++) { var t = new Clip { Id = E.P.NextId++, Type = "title", Dur = En.TPS, Text = Subs.Style }; t.Text.Text = "글 " + i; E.PutFree(t, En.TPS * 2L * i, E.SubTrack, "sub"); } Lap("20 titles"); E.Do("t", () => { }); Lap("do"); E.Redraw(); Application.DoEvents(); Lap("events"); E.Seek(T0(3)); Application.DoEvents(); Lap("seek"); F.Refresh(); Lap("paint"); } return; }
            if (Hunt_("leak"))
            {
                Renew(Edition.Acts, new[] { f[0] }); E.Select(E.P.Main.Clips[0].Id); long[] Now() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Shot.Pump(300); using (var p = Process.GetCurrentProcess()) return new[] { (long)GetGuiResources(p.Handle, 0), GetGuiResources(p.Handle, 1), p.PrivateMemorySize64 >> 20 }; } void Loop(string n, int k, Action a) { for (int i = 0; i < 6; i++) { a(); Shot.Pump(30); } var x = Now(); for (int i = 0; i < k; i++) { a(); Shot.Pump(30); } var y = Now(); Ok(y[0] - x[0] < k * 2 + 60 && y[1] - x[1] < k + 40 && y[2] - x[2] < 80, n + " " + k + "번 뒤 GDI " + x[0] + "→" + y[0] + " · USER " + x[1] + "→" + y[1] + " · 메모리 " + x[2] + "→" + y[2] + " MB"); }
                int e0 = 0; var sw = F.Controls.OfType<EditionSwitch>().First(); Loop("판 바꾸기", 60, () => { var p = Sw((Edition)(e0++ % 3)); Click(sw, p.X, p.Y); }); bool dk = false; Loop("테마 바꾸기", 24, () => { Kit.Set("theme", (dk = !dk) ? "light" : "dark"); Kit.ApplyTheme(); F.RebuildHere(); }); Kit.Set("theme", "dark"); Kit.ApplyTheme(); F.RebuildHere();
            }
            if (Hunt_("big")) { Renew(Edition.Acts, new[] { f[0] });
            E.Do("t", () => { var c = E.P.Main.Clips[0]; var l = new List<Clip>(); for (int i = 0; i < 1500; i++) { var k = c.Copy(E.P.NextId++); k.In = E.P.Snap(En.TPS * (i % 100) / 10); k.Dur = T0(.5); l.Add(k); } E.P.Main.Clips.Clear(); long s = 0; foreach (var k in l) { k.Start = s; s += k.Dur; E.P.Main.Clips.Add(k); } for (int i = 0; i < 300; i++) { var t = new Clip { Id = E.P.NextId++, Type = "title", Dur = En.TPS, Text = Subs.Style }; t.Text.Text = "글 " + i; E.PutFree(t, En.TPS * 2L * i, E.SubTrack, "sub"); } }); foreach (var e in new[] { Edition.Edits, Edition.Acts }) To(e, "클립 1800개"); { var h = F.Handle; var w = new Watch(h); int asked = 0; using (var tm = new System.Windows.Forms.Timer { Interval = 150 }) { tm.Tick += (s, e) => { var d = Application.OpenForms.Cast<Form>().LastOrDefault(q => q.Modal); if (d != null) { asked++; d.Close(); } }; tm.Start(); var sw = F.Controls.OfType<EditionSwitch>().First(); var p = Sw(Edition.Cuts); Click(sw, p.X, p.Y); Shot.Pump(200); } w.ReleaseHandle(); Ok(asked == 1 && E.Edition == Edition.Cuts && F.Handle == h && w.Bad.All(x => x.StartsWith("ACT")), "글이 든 채 Cuts 로: 알리고 같은 창에서 " + string.Join(",", w.Bad)); } }
            if (!Hunt_("look")) return;
            // 더 높은 판이 필요한 프로젝트를 열 때 · 내보내기가 도는 동안
            Renew(Edition.Acts, new[] { f[0] }); E.Do("t", () => E.P.Main.Clips[0].Fx.Add(FxCat.Make("blur"))); string pj = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Log.Path)), "mode.enow"); E.Save(pj); Renew(Edition.Cuts, new[] { f[0] }); E.Save(pj + ".cuts.enow"); { var h = F.Handle; var w = new Watch(h); F.OpenFile(pj); Shot.Pump(400); w.ReleaseHandle(); Ok(E.Edition == Edition.Acts && F.Handle == h && w.Bad.Count == 0, "Acts 프로젝트를 열어도 같은 창 " + string.Join(",", w.Bad)); }
            // 테마 · 언어 · 배율
            void Look(string n, Action set) { E.Seek(T0(3)); E.Select(E.P.Main.Clips[0].Id); Turn(n, () => { set(); Kit.ApplyTheme(); if (!F.RebuildHere()) Ok(false, "못 바꿈"); }, () => Check(n) == ""); } Look("밝게", () => Kit.Set("theme", "light")); Pic("light"); Look("영어", () => I18n.Init("en")); Pic("light-en"); Look("배율 1.25", () => NowKit.UI.T.UiScale = 1.25f); Pic("light-en-125"); Look("처음대로", () => { NowKit.UI.T.UiScale = 1; Kit.Set("theme", "dark"); I18n.Init("ko"); }); Pic("back"); var tl = Find<TimelineView>(F); E.Seek(T0(5)); Real(tl, Keys.S); Ok(E.P.Main.Clips.Count == 2, "다시 만든 뒤에도 단축키가 들림"); var top = F.Controls.OfType<TopBar>().Count(); Ok(top == 1 && AllOf<TimelineView>(F).Count() == 1, "옛 판이 남지 않음");
        }
    }
}
