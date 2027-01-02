// 자석과 휠.  --uitest 기록.txt 영상 --magnet
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    static partial class UiTest
    {
        static void MagnetUi(string[] f)
        {
            bool fixedOld = Prefs.FixedNow; Kit.Set("hint.snap", null); Kit.Set("hint.wheel", null); for (int i = 0; i < 5; i++) Kit.Set("wheel." + i, null); Prefs.Snap = true; Prefs.SnapLine = true; Prefs.FixedNow = false; Keymap.Use("cutsmith"); Renew(Edition.Acts, new[] { f[0] }); F.MinimumSize = Size.Empty; F.Bounds = new Rectangle(0, 0, 1700, 980); var tl = Find<TimelineView>(F); var nb = Find<NowBar>(F);
            Clip Add(double at, double len, string nm) { var c = new Clip { Id = E.P.NextId++, Type = "color", Color = 0xFF4080C0, Dur = T0(len), Name = nm }; E.Do("t", () => E.PutFree(c, T0(at))); return E.P.Find(c.Id, out _); } var a = Add(3, 2, "가"); var b = Add(8, 2, "나"); E.Do("표시", () => E.P.Markers.Add(new Marker { T = T0(12), Name = "" })); tl.Pps = 50; tl.Look = new[] { T0(8), 0L }; E.Select(); Shot.Pump(400);
            Clip C(Clip c) => E.P.Find(c.Id, out _); int Xs(long t) => tl.CenterX + (int)Math.Round((t - tl.Look[0]) * 50.0 / En.TPS); string Tx(long t) => (t / (double)En.TPS).ToString("0.###"); int off = 0;
            void DragTo(Clip c, long target, int px, Action<int, int> mid = null, bool up = true) { c = C(c); var p = tl.ClipAt(c); int x = p.X, to = x + Xs(target) - Xs(c.Start) + px; off = to; Down(tl, x, p.Y); for (int i = 1; i <= 6; i++) { Move(tl, x + (to - x) * i / 6, p.Y); Shot.Pump(5); } mid?.Invoke(to, p.Y); if (up) { Up(tl, off, p.Y); Shot.Pump(60); } }
            // 단추 · 키
            var bs = nb.SnapR; Ok(bs.Width > 20 && Prefs.Snap, "자석 단추가 보임 " + bs); Shot.Take(F, Log.Path + ".on.png"); Click(nb, bs.X + bs.Width / 2, bs.Y + bs.Height / 2); Ok(!Prefs.Snap, "눌러서 끔"); Seen("off"); Key(Keys.N); Ok(Prefs.Snap, "N 으로 켬");
            // 클립 끌기: 앞 · 뒤 가장자리
            DragTo(b, C(a).End, 6, (x, y) => { Ok(tl.SnapAt == C(a).End && tl.SnapWhat.Contains("가"), "달라붙은 곳을 알려 줌: " + tl.SnapWhat); Seen("line"); }); Ok(C(b).Start == C(a).End, "앞 가장자리가 옆 클립 끝에 " + Tx(C(b).Start)); Ok(Kit.GetBool("hint.snap", false), "처음 한 번 알려 줌"); E.Undo(); Shot.Pump(50);
            DragTo(b, T0(10), -5); Ok(C(b).End == T0(12), "뒤 가장자리가 표시에 " + Tx(C(b).End)); E.Undo(); Shot.Pump(50);
            DragTo(b, C(a).End, 14); Ok(C(b).Start != C(a).End, "멀면 달라붙지 않음 " + Tx(C(b).Start)); E.Undo(); Shot.Pump(50);
            DragTo(b, C(a).End, 4, (x, y) => { Move(tl, x + 7, y); off = x + 7; }); Ok(C(b).Start == C(a).End, "잡은 뒤에는 11px 까지 붙어 있음"); E.Undo(); Shot.Pump(50); DragTo(b, C(a).End, 4, (x, y) => { Move(tl, x + 11, y); off = x + 11; }); Ok(C(b).Start != C(a).End, "더 끌면 놓음 " + Tx(C(b).Start)); E.Undo(); Shot.Pump(50);
            DragTo(b, C(a).End, 5, (x, y) => { Ok(tl.SnapAt >= 0, "Alt 앞: 붙음"); Hold(Keys.Alt); Move(tl, x, y + 1); Ok(tl.SnapAt < 0, "끄는 중에 Alt: 떨어짐"); }, false); { var p = tl.ClipAt(C(a)); Up(tl, off, p.Y); Hold(); Shot.Pump(60); } Ok(C(b).Start != C(a).End, "Alt 로 놓으면 그 자리 그대로 " + Tx(C(b).Start)); E.Undo(); Shot.Pump(50);
            E.Seek(T0(7)); Shot.Pump(60); DragTo(b, T0(7), 5); Ok(C(b).Start == T0(7), "지금 선에 " + Tx(C(b).Start)); E.Undo(); Shot.Pump(50); Prefs.Snap = false; DragTo(b, C(a).End, 5); Ok(C(b).Start != C(a).End, "자석을 끄면 그대로"); E.Undo(); Prefs.Snap = true; Shot.Pump(50);
            E.Label(T0(12), "Intro");
            Shot.Pump(100);
            DragTo(b, T0(10), -10, (x, y) => {
                Ok(tl.SnapAt == T0(12) && tl.SnapWhat == "Intro", "라벨 이름과 끝점 안내");
                Seen("label");
            });
            Ok(C(b).End == T0(12), "라벨에 클립 끝 맞춤");
            E.Undo(); Shot.Pump(60);
            DragTo(b, T0(12), 9);
            Ok(C(b).Start == T0(12), "라벨에 클립 시작 맞춤");
            E.Undo(); Shot.Pump(60);
            E.Undo(); Shot.Pump(60);
            // 여러 개를 함께: 둘째 것의 끝이 표시에
            E.Seek(T0(1)); E.Select(a.Id, b.Id); Shot.Pump(50); { var c = C(a); var p = tl.ClipAt(c); int dx = (int)(2 * 50) + 5; Hold(Keys.Control); Hold(); Down(tl, p.X, p.Y); for (int i = 1; i <= 6; i++) { Move(tl, p.X + dx * i / 6, p.Y); Shot.Pump(5); } Up(tl, p.X + dx, p.Y); Shot.Pump(60); } Ok(C(b).End == T0(12) && C(a).Start == T0(5), $"여러 개: {Tx(C(a).Start)} · {Tx(C(b).End)}"); E.Undo(); E.Select(); Shot.Pump(60);
            // 가장자리 다듬기
            { var c = C(a); E.Select(c.Id); var p = tl.ClipAt(c); int x = Xs(c.End) - 3, dx = Xs(C(b).Start) - Xs(c.End) - 5; Down(tl, x, p.Y + 6); for (int i = 1; i <= 6; i++) { Move(tl, x + dx * i / 6, p.Y + 6); Shot.Pump(5); } Ok(tl.SnapAt == C(b).Start, "다듬기: 옆 클립 시작에 붙음"); Up(tl, x + dx, p.Y + 6); Shot.Pump(60); Ok(C(a).End == C(b).Start, "다듬은 끝 " + Tx(C(a).End)); E.Undo(); Shot.Pump(50); }
            { E.Seek(T0(9)); tl.Look = new[] { T0(8), 0L }; var c = C(b); E.Select(c.Id); var p = tl.ClipAt(c); int x = Xs(c.End) - 3; Down(tl, x, p.Y + 6); for (int i = 1; i <= 6; i++) { Move(tl, x - 46 * i / 6, p.Y + 6); Shot.Pump(5); } Up(tl, x - 46, p.Y + 6); Shot.Pump(60); Ok(C(b).End == T0(9), "끌기 전의 지금 선에 맞춰 다듬기 " + Tx(C(b).End)); E.Undo(); Shot.Pump(50); }
            // 지금 선
            tl.Look = new[] { T0(8), 0L }; E.Seek(T0(2)); { int y = 8; Down(tl, Xs(T0(7)), y); Move(tl, Xs(T0(7)) + 20, y); Move(tl, Xs(T0(8)) - 4, y); Ok(E.Now == T0(8), "지금 선이 이음매에 걸림 " + Tx(E.Now)); Seen("nowline"); Move(tl, Xs(T0(8)) + 9, y); Ok(E.Now != T0(8), "조금 더 가면 풀림 " + Tx(E.Now)); Up(tl, Xs(T0(8)) + 9, y); Prefs.SnapLine = false; Down(tl, Xs(T0(7)), y); Move(tl, Xs(T0(7)) + 20, y); Move(tl, Xs(T0(8)) - 4, y); Ok(E.Now != T0(8), "따로 끌 수 있음"); Up(tl, Xs(T0(8)) - 4, y); Prefs.SnapLine = true; }
            // 본편의 좁은 빈자리
            { E.Seek(T0(4)); E.Split(); E.Seek(T0(6)); E.Split(); var m = E.P.Main.Clips[1]; E.Select(m.Id); E.Seek(T0(4.1)); E.TrimGap(true); int n = E.P.Main.Clips.Count(Ed.IsBlank); var k = E.P.Main.Clips.First(c => c.Start == T0(4.1)); long d0 = E.P.Dur; E.Do("t", () => E.EatGap(k.Id, T0(.2))); Ok(n == 1 && !E.P.Main.Clips.Any(Ed.IsBlank) && E.P.Dur == d0 - T0(.1), "좁은 빈자리를 닫음"); E.Undo(); E.Do("t", () => E.EatGap(k.Id, T0(.05))); Ok(E.P.Main.Clips.Any(Ed.IsBlank), "넓은 빈자리는 둠"); while (E.P.Main.Clips.Count > 1 && E.H.CanUndo) E.Undo(); Shot.Pump(80); }
            // 휠
            void Whl(int n, int x, int y) { SendMessage(tl.Handle, 0x20A, (IntPtr)((n * 120) << 16), L(tl.PointToScreen(new Point(x, y)).X, tl.PointToScreen(new Point(x, y)).Y)); } long V() => tl.Look[0]; int mx = tl.CenterX + 300, my = tl.Height / 2; tl.Pps = 200; tl.Look = new[] { T0(10), 0L }; Shot.Pump(60);
            long v0 = V(); Whl(-1, mx, my); Shot.Pump(40); long s1 = V() - v0; Ok(s1 > 0, "휠: 시간 " + Tx(s1)); v0 = V(); Hold(Keys.Shift); Whl(-1, mx, my); Hold(); Shot.Pump(40); Ok(V() - v0 > s1 * 2, "Shift+휠: 더 크게 " + Tx(V() - v0)); tl.Look = new[] { T0(10), 0L };
            double P0 = tl.Pps; long u0 = V() + (long)((mx - tl.CenterX) / P0 * En.TPS); Hold(Keys.Control); Whl(1, mx, my); Hold(); Shot.Pump(40); long u1 = V() + (long)((mx - tl.CenterX) / tl.Pps * En.TPS); Ok(Math.Abs(tl.Pps / P0 - 1.25) < .01 && Math.Abs(u1 - u0) < En.TPS / 10, $"Ctrl+휠: 마우스 자리를 그대로 두고 {P0:0} → {tl.Pps:0}"); tl.Pps = 200;
            for (int i = 0; i < 9; i++) Add(1 + i * .2, 3, "층" + i); Shot.Pump(100); Ok(tl.ScrollR.Height > 0, "트랙이 넘침"); int y0 = (int)tl.Look[1]; tl.Look = new[] { V(), 60L }; Shot.Pump(40); Hold(Keys.Alt); Whl(-1, mx, my); Hold(); Shot.Pump(40); Ok(tl.Look[1] > 60, "Alt+휠: 트랙 위아래 " + tl.Look[1]); long q1 = tl.Look[1]; Whl(1, 20, my); Shot.Pump(40); Ok(tl.Look[1] < q1, "트랙 이름 위의 휠: 위아래"); double r0 = tl.RowScale; Hold(Keys.Control, Keys.Shift); Whl(1, mx, my); Hold(); Shot.Pump(40); Ok(tl.RowScale > r0, $"Ctrl+Shift+휠: 트랙 높이 {r0:0.00} → {tl.RowScale:0.00}"); tl.RowScale = 1;
            tl.Look = new[] { T0(8), 0L }; Shot.Pump(60); v0 = V(); int w0 = tl.WheelRuns; for (int i = 0; i < 10; i++) Whl(-1, mx, my); int w1 = tl.WheelRuns - w0; Shot.Pump(60); Ok(w1 <= 5 && Math.Abs(V() - v0 - s1 * 10) < En.TPS / 20, $"잇단 휠 열 번을 {w1 + 1}번에, 움직인 만큼은 같음 {Tx(V() - v0)}"); SendMessage(tl.Handle, 0x20E, (IntPtr)(120 << 16), L(300, 300)); Shot.Pump(40); Ok(V() - v0 > s1 * 10, "옆으로 굴리는 휠"); Ok(Kit.GetBool("hint.wheel", false), "처음 한 번 알려 줌");
            TimelineView.WheelSet(3, 2); P0 = tl.Pps; Hold(Keys.Alt); Whl(1, mx, my); Hold(); Shot.Pump(40); Ok(tl.Pps > P0 * 1.2, "바꾼 대로: Alt 가 크게 보기"); TimelineView.WheelSet(2, 4); E.Seek(T0(5)); Hold(Keys.Shift); Whl(-1, mx, my); Hold(); Shot.Pump(40); Ok(E.Now == T0(5) + E.P.Frame, "바꾼 대로: 한 장씩"); TimelineView.WheelSet(2, 6); v0 = V(); Hold(Keys.Shift); Whl(-1, mx, my); Hold(); Ok(V() == v0, "아무것도 안 함"); for (int i = 0; i < 5; i++) Kit.Set("wheel." + i, null);
            var fc = F.ActiveControl; SendMessage(F.Handle, 0x112, (IntPtr)0xF100, IntPtr.Zero); Ok(F.ActiveControl == fc, "Alt 를 떼어도 창 메뉴로 가지 않음");
            // 미리보기 위
            var pv = Find<Preview>(F); var sg = pv.StageC; E.Select(C(b).Id); E.Seek(T0(8.5)); Shot.Pump(200); int pc = pv.ViewPct; var sp = sg.PointToScreen(new Point(sg.Width / 2, sg.Height / 2)); Hold(Keys.Control); SendMessage(sg.Handle, 0x20A, (IntPtr)(120 << 16), L(sp.X, sp.Y)); Hold(); Shot.Pump(60); Ok(pv.ViewPct > pc, $"미리보기 Ctrl+휠: 보기 {pc} → {pv.ViewPct}%"); pv.ViewZoom(0); double z = C(b).Scale.V; Hold(Keys.Alt); SendMessage(sg.Handle, 0x20A, (IntPtr)(120 << 16), L(sp.X, sp.Y)); Hold(); Shot.Pump(60); Ok(C(b).Scale.V > z, "미리보기 Alt+휠: 클립 크기");
            // Cuts 판 · 가운데 선
            Renew(Edition.Cuts, new[] { f[0] }); tl = Find<TimelineView>(F); nb = Find<NowBar>(F); Ok(nb.SnapR.Width > 20, "Cuts 에도 자석 단추"); tl.Pps = 50; E.Seek(T0(5)); E.Split(); Prefs.FixedNow = true; E.Seek(T0(7)); Shot.Pump(200); { int x = tl.CenterX + 200; Down(tl, x, 8); Move(tl, x + 20, 8); Move(tl, x + 96, 8); Ok(E.Now == T0(5), "가운데 선: 필름을 끌어도 이음매에 걸림 " + Tx(E.Now)); Seen("cuts"); Up(tl, x + 96, 8); }
            SettingsPic("look", "set"); I18n.Init("en"); Kit.Set("theme", "light"); Kit.ApplyTheme(); Renew(Edition.Acts, new[] { f[0] }); SettingsPic("look", "set-en"); SettingsPic("keys", "keys-en"); tl = Find<TimelineView>(F); tl.Pps = 50; E.Select(); { var k = new Clip { Id = E.P.NextId++, Type = "color", Color = 0xFF4080C0, Dur = T0(2), Name = "Box" }; E.Do("t", () => E.PutFree(k, T0(6))); Shot.Pump(300); k = E.P.Find(k.Id, out _); E.Seek(k.Start); Shot.Pump(200); var p = tl.ClipAt(k); Down(tl, p.X, p.Y); int go = -(int)(6 * 50) + 4; for (int i = 1; i <= 6; i++) { Move(tl, p.X + go * i / 6, p.Y); Shot.Pump(5); } Seen("en"); Up(tl, p.X + go, p.Y); }
            using (var ks = new KeySheetForm(F)) { ks.StartPosition = FormStartPosition.Manual; ks.Location = new Point(40, 40); ks.Show(); Shot.Pump(500); Shot.Take(ks, Log.Path + ".sheet.png"); ks.Close(); } I18n.Init("ko"); Kit.Set("theme", "dark"); Kit.ApplyTheme(); Renew(Edition.Acts, new[] { f[0] }); Prefs.FixedNow = fixedOld; Keymap.Use("classic"); E.Dirty = false;
        }
        static void SettingsPic(string page, string n) { using (var tm = new Timer { Interval = 900 }) { int k = 0; tm.Tick += (s, e) => { var d = Application.OpenForms.Cast<Form>().LastOrDefault(q => q != F && q.Visible && q.Modal); if (d == null) return; var fl = Deep<FlowLayoutPanel>(d).Where(x => x.Parent is ScrollableControl sc && sc.AutoScroll).OrderByDescending(x => x.Height).FirstOrDefault(); var sp = fl?.Parent as ScrollableControl; if (k > 0) Shot.Take(d, Log.Path + "." + n + k + ".png"); if (k++ < 3) { if (sp != null) sp.AutoScrollPosition = new Point(0, (k - 1) * (sp.Height - 60)); return; } tm.Stop(); d.Close(); }; tm.Start(); F.SettingsDlg(page); } }
        static IEnumerable<T1> Deep<T1>(Control c) where T1 : Control { foreach (Control x in c.Controls) { if (x is T1 t) yield return t; foreach (var y in Deep<T1>(x)) yield return y; } }
    }
}
