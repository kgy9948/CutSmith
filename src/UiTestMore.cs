// 화면 조작 시험: 키프레임 곡선 · 펜 마스크 · 단축키 바꾸기 · 도구 메뉴 · 내보내기 새 항목 · 화면 보조
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        static void More(string[] f)
        {
            long T(double s) => E.P.Snap((long)(s * En.TPS)); int Dp(int v) => NowKit.UI.T.Dpi(v); E.Pause(); E.New(); E.Edition = Edition.Acts; Prefs.Edition = Edition.Acts; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(400); F.AddOnStart(new[] { f[0] }); Shot.Pump(400); E.Seek(T(6)); E.CutTail(); Clip C() => E.P.Main.Clips[0]; E.Select(C().Id); Shot.Pump(200);
            // 곡선 창
            Key(Keys.F6); Ok(Until(() => CurveForm.Open_ != null, 1000), "F6 으로 곡선 창"); var cf = CurveForm.Open_; var g = cf.G; Shot.Pump(200); void Dbl(int x, int y) { Down(g, x, y); Up(g, x, y); SendMessage(g.Handle, 0x203, (IntPtr)1, L(x, y)); Up(g, x, y); Shot.Pump(60); } int gx = g.Width, gy = g.Height; Dbl(gx / 4, gy / 2); Dbl(gx * 3 / 4, gy / 3); var k = C().Scale.K; Ok(k?.Count == 2 && k[0].T < k[1].T && k[1].V > k[0].V, "두 번 눌러 키프레임 넣기 " + (k == null ? "-" : string.Join(" ", k.Select(q => (q.T / (double)En.TPS).ToString("0.0") + "초=" + q.V.ToString("0.00")))));
            if (k?.Count == 2) { long t0 = k[1].T; double v0 = k[1].V; Drag(g, g.X(k[1].T), g.Y(k[1].V), g.X(k[1].T) - Dp(80), g.Y(k[1].V) + Dp(30)); k = C().Scale.K; Ok(k[1].T < t0 && k[1].V < v0, "점을 끌어 옮기기"); cf.SetEase(2); Ok(C().Scale.K[1].Ease == 2 && C().Scale.K[0].Ease != 2, "고른 점만 빠르기 바꾸기"); Shot.Take(cf, Log.Path + ".curve.png"); cf.DelKey(); Ok(C().Scale.K.Count == 1, "키프레임 지우기"); E.Undo(); E.Undo(); E.Undo(); Ok(C().Scale.K.Count == 2 && C().Scale.K[1].T == t0, "되돌리기"); while (C().Scale.K != null) E.Undo(); } Key(Keys.F6); Shot.Pump(100); Ok(CurveForm.Open_ == null, "F6 으로 닫기");
            // 펜 마스크
            E.Seek(T(1)); E.Do("m", () => C().Mask = new MaskS { Type = 4, W = new P(100), H = new P(100), Pts = new[] { .2, .2, .8, .2, .5, .8 } }); Shot.Pump(300); var pv = Find<Preview>(F); var ins = Find<Inspector>(F); ins.PickPen(C().Id); Shot.Pump(300); var pn = pv.Pen; Ok(pn != null, "모양 그리기 시작"); if (pn != null) { double kk = Math.Min(pv.Width / (double)E.P.W, pv.Height / (double)E.P.H); int w = (int)(E.P.W * kk) & ~1, h = (int)(E.P.H * kk) & ~1, ox = (pv.Width - w) / 2, oy = (pv.Height - h) / 2; Drag(pn, ox + w / 5, oy + h / 5, ox + w / 10, oy + h / 10); Down(pn, ox + w / 2, oy + h / 5 - h / 20); Up(pn, ox + w / 2, oy + h / 5 - h / 20); Shot.Take(F, Log.Path + ".pen.png"); pn.End(true); Shot.Pump(300); var p = C().Mask.Pts; Ok(p.Length == 8 && Math.Abs(p[0] - .1) < .02 && Math.Abs(p[1] - .1) < .02, "점 옮기기와 넣기 " + string.Join(" ", p.Select(q => q.ToString("0.00")))); Ok(pv.Pen == null, "그리기 끝"); }
            // 단축키 바꾸기
            var sp = Keymap.All.First(i => i.Id == "split"); var mk = Keymap.All.First(i => i.Id == "mark"); string lost = KeyEdit.Set(sp, Keys.M); Ok(lost == mk.Name && mk.K != Keys.M, "다른 기능이 쓰던 키를 가져오면 그쪽에서 뺌"); E.Seek(T(3)); E.Select(); int n = E.P.Main.Clips.Count; Key(Keys.S); Ok(E.P.Main.Clips.Count == n, "옛 키는 듣지 않음"); Key(Keys.M); Ok(E.P.Main.Clips.Count == n + 1, "새 키로 나누기"); KeyEdit.Load(); Ok(sp.K == Keys.M, "저장됨"); KeyEdit.Reset(); Ok(sp.K == Keys.S && mk.K == Keys.M && !Keymap.All.Any(KeyEdit.Changed), "처음 상태로"); E.Undo();
            using (var st = new SettingsForm { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { st.Show(F); st.ShowPage("keys"); Shot.Pump(300); var bx = AllOf<KeyEdit.Box>(st).FirstOrDefault(); Ok(bx != null, "설정에 단축키 단추"); Shot.Take(st, Log.Path + ".keys.png"); st.MarkRebuilding(); st.Close(); }
            // 메뉴가 열리고 항목이 겹치지 않음
            E.Select(C().Id); var m = F.ToolsMenuX(); var all = new List<string>(); void Walk(ToolStripItemCollection q) { foreach (ToolStripItem i in q) if (i is ToolStripMenuItem s) { all.Add(s.Text); Walk(s.DropDownItems); } } Walk(m.Items); Ok(all.Count > 120, "도구 메뉴 항목 " + all.Count + "개"); m.Show(F, new Point(700, 40)); Shot.Pump(300); using (var b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Log.Path + ".menu.png"); } Ok(m.Height < Screen.FromControl(F).WorkingArea.Height, "메뉴가 화면 안에 들어감 " + m.Height); m.Close();
            // 화면 보조는 미리보기에만
            E.SetView(1); Shot.Pump(200); Ok(E.ViewJson().Contains("v-guide") && !E.P.ToJson(true).Contains("v-guide") && !E.P.ToJson().Contains("v-guide") && E.P.Tracks.All(t => t.Id > 0), "화면 보조는 결과물에 안 들어감"); E.SetView(0);
            // 내보내기 창
            E.Seek(T(1)); E.AddTitle("시험"); using (var ex = new ExportDialog(E, 2) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { ex.Show(F); Shot.Pump(400); Ok(AllOf<NowKit.UI.TCheck>(ex).Any(c => c.Text == I18n.T("자막을 켜고 끌 수 있는 트랙으로도 담기")), "자막 트랙 항목"); Shot.Take(ex, Log.Path + ".export.png"); ex.Close(); }
            // 저장 기록
            string pf = Log.Path + ".v.enow"; E.Save(pf); int c0 = E.P.Main.Clips.Count; E.Seek(T(2)); E.Select(); E.Split(); System.Threading.Thread.Sleep(1100); E.Save(pf); var vs = E.Versions(); Ok(vs.Count >= 1, "저장 기록 " + vs.Count); E.BackTo(vs[0]); Ok(E.P.Main.Clips.Count == c0, "예전 저장으로"); E.Undo(); Ok(E.P.Main.Clips.Count == c0 + 1, "되돌리면 지금 것으로");
        }
    }
}
