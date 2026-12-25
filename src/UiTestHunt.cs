// 화면 조작 시험: 1.13 뒤에 찾은 잘못들. 값을 코드로 넣지 않고 마우스 · 키 · 글자 메시지로만 바꾼다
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
    static partial class UiTest
    {
        /// <summary>포커스가 있는 창에 진짜 키 메시지. 폼의 단축키 처리(ProcessCmdKey)까지 사용자가 누를 때와 같은 길로 간다</summary>
        static void Real(Control c, Keys k) { var hw = c.Handle; var m = new List<Keys>(); foreach (var x in new[] { Keys.Control, Keys.Shift, Keys.Alt }) if ((k & x) != 0) m.Add(x); Hold(m.ToArray()); int up = (k & Keys.Alt) != 0 ? 0x104 : 0x100; PostMessage(hw, up, (IntPtr)(int)(k & Keys.KeyCode), (IntPtr)1); Application.DoEvents(); Hold(m.ToArray()); PostMessage(hw, up + 1, (IntPtr)(int)(k & Keys.KeyCode), (IntPtr)unchecked((int)0xC0000001)); Application.DoEvents(); Hold(); Shot.Pump(60); }
        /// <summary>칸의 글을 모두 골라 지우고 한 글자씩 친다</summary>
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr SendW(IntPtr h, int m, IntPtr w, IntPtr l);
        static void Type(TextBox b, string s) { if (!b.Focused) b.Focus(); SendMessage(b.Handle, 0xB1, IntPtr.Zero, (IntPtr)(-1)); SendMessage(b.Handle, 0x102, (IntPtr)8, (IntPtr)1); foreach (char ch in s) SendW(b.Handle, 0x102, (IntPtr)ch, (IntPtr)1); Shot.Pump(120); }
        static void ClickClip(TimelineView tl, Clip c, params Keys[] mods) { var p = tl.ClipAt(c); Hold(mods); Click(tl, p.X, p.Y); Hold(); }
        static TInput RowIn(Control d, string label) { foreach (var l in AllOf<Label>(d)) if (l.Text == I18n.T(label)) { var k = l.Parent; var t = AllOf<TInput>(k).Where(x => x.Visible).OrderBy(x => Math.Abs(x.PointToScreen(Point.Empty).Y - l.PointToScreen(Point.Empty).Y)).FirstOrDefault(); if (t != null) return t; } return null; }
        static bool Hunt_(string s) { var e = Environment.GetEnvironmentVariable("ONLY"); return string.IsNullOrEmpty(e) || e.Split(',').Contains(s); }
        static void Hunt(string[] f)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(Log.Path)); int D(int v) => NowKit.UI.T.Dpi(v);
            void Part(string n, Action a) { if (!Hunt_(n)) return; Log.AppendLine("— " + n); try { a(); } catch (Exception x) { Ok(false, n + " 예외 " + x.Message + "\r\n" + x.StackTrace); } Hold(); }
            F.ResetLay();
            Part("paste", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Seek(T0(4)); Real(tl, Keys.W); ClickClip(tl, E.P.Main.Clips[0]); Real(tl, Keys.Control | Keys.C); string was = E.P.MediaOf(E.P.Main.Clips[0]).Path; E.Save(Path.Combine(dir, "hunt_a.enow")); Real(tl, Keys.Control | Keys.N); Ok(E.P.Dur == 0, "Ctrl+N 새 프로젝트"); F.AddOnStart(new[] { f[1] }); Shot.Pump(300); Real(tl, Keys.End); Real(tl, Keys.Control | Keys.V); var nw = E.P.Main.Clips.Last(); Ok(E.P.Main.Clips.Count == 2 && E.P.MediaOf(nw)?.Path == was, "다른 프로젝트에 붙여넣어도 같은 영상 " + Path.GetFileName(E.P.MediaOf(nw)?.Path) + " " + E.P.Main.Clips.Count);
                // 본편과 그 위의 글을 함께 붙이면 같은 자리 관계
                Renew(Edition.Edits, new[] { f[0] }); tl = Find<TimelineView>(F); E.Seek(T0(4)); Real(tl, Keys.S); E.Seek(T0(1)); E.AddTitle("하나"); var ti = E.One; ClickClip(tl, E.P.Main.Clips[0]); ClickClip(tl, ti, Keys.Control); Ok(E.Sel.Count == 2, "둘 고르기"); Real(tl, Keys.Control | Keys.C); E.Seek(T0(4)); Real(tl, Keys.Control | Keys.V); Shot.Pump(100); var ts = E.SubTrack.Clips; Ok(ts.Count == 2 && ts[1].Start == T0(5) && E.P.Main.Clips[1].Start == T0(4) && E.P.Main.Clips[1].Dur == T0(4), "붙인 본편 위에 글이 그대로 얹힘 " + string.Join(",", ts.Select(c => c.Start / (double)En.TPS)));
                // 묶은 것을 붙이면 따로 묶임
                Renew(Edition.Edits, new[] { f[0] }); tl = Find<TimelineView>(F); E.Seek(T0(3)); Real(tl, Keys.S); E.Seek(T0(6)); Real(tl, Keys.W); ClickClip(tl, E.P.Main.Clips[0]); ClickClip(tl, E.P.Main.Clips[1], Keys.Control); Real(tl, Keys.Control | Keys.G); Real(tl, Keys.Control | Keys.C); Real(tl, Keys.End); Real(tl, Keys.Control | Keys.V); Ok(E.P.Main.Clips.Count == 4, "네 조각"); E.Select(); ClickClip(tl, E.P.Main.Clips[3]); Ok(E.Sel.Count == 2 && !E.Sel.Contains(E.P.Main.Clips[0].Id), "붙인 묶음만 골라짐 " + E.Sel.Count); Real(tl, Keys.Delete); Ok(E.P.Main.Clips.Count == 2, "원래 것은 남음 " + E.P.Main.Clips.Count);
                // 묶음(중첩)을 자기 안에 붙이기
                E.Select(E.P.Main.Clips[0].Id); Real(tl, Keys.Control | Keys.Shift | Keys.N); var ns = E.One; Ok(ns?.Type == "seq", "중첩"); Real(tl, Keys.Control | Keys.C); E.OpenSeq(ns.Seq); int n0 = E.P.Main.Clips.Count; Real(tl, Keys.Control | Keys.V); Ok(!E.P.Contains(E.P.Cur, E.P.Cur.Id) || E.P.Cur.Clips.All(c => c.Type != "seq"), "자기 자신을 품지 않음 " + n0 + "→" + E.P.Main.Clips.Count);
            });
            Part("lock", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Do("t", () => E.P.Main.Lock = true); string s0 = Seq(); E.Seek(T0(5)); foreach (var k in new[] { Keys.Q, Keys.W, Keys.S }) { Real(tl, k); Ok(Seq() == s0, "잠근 본편은 " + k + " 로 바뀌지 않음 " + Seq()); } E.Select(E.P.Main.Clips[0].Id); Real(tl, Keys.Shift | Keys.Delete); Ok(Seq() == s0, "잠근 본편은 자리 남기고 지우기도 안 됨 " + Seq()); Real(tl, Keys.Delete); Ok(Seq() == s0, "Delete"); E.Seek(T0(2)); Real(tl, Keys.I); E.Seek(T0(4)); Real(tl, Keys.O); E.RangeDelete(true); Ok(Seq() == s0, "구간 지우기 " + Seq());
            });
            Part("rate", () =>
            {
                F.Tab(0);
                Renew(Edition.Edits, new[] { f[0] }); foreach (double z in new[] { 1.1, 2.3, 3.7 }) { E.Seek(T0(z)); E.Split(); } var m = E.Import(f.First(x => x.Contains("s60")), out _); E.Do("t", () => { }); E.ProjectTo(m); int off = E.P.Main.Clips.Count(c => E.P.Snap(c.Start) != c.Start || E.P.Snap(c.Dur) != c.Dur); Ok(off == 0, "프레임 속도를 바꾼 뒤 이음매가 프레임에 맞음 " + off);
                Renew(Edition.Edits, new[] { f[0] }); foreach (double z in new[] { 1.1, 2.3, 3.7 }) { E.Seek(T0(z)); E.Split(); } m = E.Import(f.First(x => x.Contains("s24")), out string er); if (m != null) { E.Do("t", () => { }); Shot.Pump(200); var ml = Find<MediaList>(F); ml.Refill(); var cr = ml.CellOf(1); using (var tm = new Timer { Interval = 300 }) { tm.Tick += (s, e) => { tm.Stop(); foreach (var w in Drops()) foreach (ToolStripItem it in w.Items) if (it.Text == I18n.T("프로젝트 규격을 이 영상에 맞추기")) { it.PerformClick(); w.Close(); return; } foreach (var w in Drops()) w.Close(); Ok(false, "메뉴를 찾지 못함 " + string.Join("|", Drops().Select(w => w.Items.Count + ":" + w.Items[0].Text)) + " " + ml.Visible + ml.Selected.Count + " " + cr); Shot.Take(F, Log.Path + ".menu.png"); }; tm.Start(); SendMessage(ml.Handle, 0x204, (IntPtr)2, L(cr.X + 20, cr.Y + 20)); Shot.Pump(700); } off = E.P.Main.Clips.Count(c => E.P.Snap(c.Start) != c.Start || E.P.Snap(c.Dur) != c.Dur); Ok(E.P.Fn == m.Fn && off == 0, "메뉴로 규격을 바꿔도 이음매가 프레임에 맞음: " + E.P.Fn + "/" + E.P.Fd + " 어긋남 " + off); } else Ok(false, "24fps " + er);
            });
            Part("dial", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); E.Select(E.P.Main.Clips[0].Id); var ins = Find<Inspector>(F); void Dl(string name, string s, Func<Clip, double> get, double want, double tol = .006) { var d = AllOf<Dial>(ins).FirstOrDefault(x => x.Named == name); if (d == null) { Ok(false, "막대 없음 " + name); return; } Click(d, d.Width - D(30), D(6)); var tb = d.Controls.OfType<TextBox>().FirstOrDefault(); if (tb == null) { Ok(false, "칸이 안 열림 " + name); return; } Type(tb, s); if (tb.IsDisposed) Log.AppendLine("     칸이 먼저 닫힘 " + name); else Real(tb, Keys.Enter); double g = get(E.One); Ok(Math.Abs(g - want) <= tol, name + " 에 " + s + " → " + g.ToString("0.###") + (Math.Abs(g - want) <= tol ? "" : "   기대 " + want)); Real(ins, Keys.Control | Keys.Z); }
                ins.Show_("pic"); Shot.Pump(300); Dl("크기", "150", c => c.Scale.V, 1.5); Dl("가로 위치", "-12", c => c.X.V, -.12); Dl("회전", "45", c => c.Rot.V, 45); Dl("불투명도", "0", c => c.Opacity.V, 0); Dl("불투명도", "35", c => c.Opacity.V, .35); Dl("밝아지며 시작", "1.5", c => c.VIn / (double)En.TPS, 1.5);
                ins.Show_("speed"); Shot.Pump(300); Dl("빠르기", "2", c => c.Speed, 2); ins.Show_("sound"); Shot.Pump(300); Dl("음량", "-6", c => c.Vol.V, Inspector.Lin(-6)); Dl("음량", "+3", c => c.Vol.V, Inspector.Lin(3)); ins.Show_("color"); Shot.Pump(300); double Fx(Clip c, string k) => E.ColorFx(c, false)?.Par.TryGetValue(k, out var p) == true ? p.V : 0; Dl(FxCat.Get("color").Pars.First(p => p.Id == "exposure").Name, "0.5", c => Fx(c, "exposure"), 50);
            });
            Part("export", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); foreach (var k in new[] { "ex.last", "ex.preset", "ex.q", "ex.vcodec", "ex.name" }) Kit.Set(k, null); Kit.Set("encoder", "sw"); Kit.Set("ex.more", true); string od = Path.Combine(dir, "hunt_out"); Directory.CreateDirectory(od); Kit.Set("ex.dir", od); E.Seek(T0(3)); E.CutTail(); var d = new ExportDialog(E) { StartPosition = FormStartPosition.Manual, Location = new Point(40, 20) }; d.Show(F); Shot.Pump(400); void Sel(string id) { var r = d.List.RowOf(id); Click(d.List, r.X + r.Width / 2, r.Y + r.Height / 2); Shot.Pump(250); } Sel("yt1080"); var path = AllOf<TInput>(d).First(x => x.Text.Contains(od)); string want = Path.Combine(od, "여행 2026.12.25 v1.2"); Type(path.Box, want + ".mp4"); Ok(d.PathNow == want + ".mp4", "이름 치기"); var sg = AllOf<TSegment>(d).First(x => ItemsOf(x).Contains("MKV")); Click(sg, sg.Width / 2, sg.Height / 2); Shot.Pump(200); Ok(d.PathNow == want + ".mkv", "형식을 바꾸면 확장자만 " + Path.GetFileName(d.PathNow)); path = AllOf<TInput>(d).First(x => x.Text.Contains(od)); Type(path.Box, want); var ck = AllOf<TSegment>(d).First(x => ItemsOf(x).Contains(I18n.T("꼼꼼하게"))); Click(ck, 10, ck.Height / 2); Ok(Path.GetFileName(d.PathNow).StartsWith("여행 2026.12.25 v1.2"), "점이 든 이름이 잘리지 않음 " + Path.GetFileName(d.PathNow));
                Sel("shorts"); Ok(Path.GetFileName(d.PathNow).StartsWith("여행 2026.12.25 v1.2"), "프리셋을 바꿔도 친 이름이 남음 " + Path.GetFileName(d.PathNow)); Sel("yt1080"); void Num(string row, string s, Func<double> get, double w) { var t = RowIn(d, row); if (t == null) { Ok(false, row + " 칸 없음"); return; } Type(t.Box, s); Ok(Math.Abs(get() - w) < .01, row + " 에 " + s + " → " + get()); } Num("비트레이트 (kbps)", "8,000", () => d.Now.Kbps, 8000); Num("비트레이트 (kbps)", "12.000", () => d.Now.Kbps, 12000); Num("용량 제한 (MB)", "1,5", () => d.Now.MaxMB, 1.5); Num("용량 제한 (MB)", "2.5", () => d.Now.MaxMB, 2.5); Num("길이 제한 (초)", "60", () => d.Now.MaxSec, 60); Ok(AllOf<TButton>(d).Any(b => b.Text == I18n.T("처음 값으로") && b.Visible), "숫자를 친 뒤 '처음 값으로' 가 보임"); Shot.Take(d, Log.Path + ".export.png"); d.Close(); Shot.Pump(200);
            });
            Part("mouse", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Seek(T0(5)); Real(tl, Keys.S); E.Seek(T0(5)); Shot.Pump(600); string s0 = Seq(); int h0 = E.H.Count; int x = tl.PixelOf(T0(5)) - D(3), y = tl.MidY; Down(tl, x, y); for (int i = 1; i <= 6; i++) { Move(tl, x - 10 * i, y); Shot.Pump(15); } tl.Capture = false; Shot.Pump(60); Move(tl, x - 200, y); Shot.Pump(60); string s1 = Seq(); Ok(E.H.Count > h0 || s1 == s0, "끄는 중에 마우스를 빼앗겨도 되돌릴 수 있음 " + s1); Move(tl, x - 300, y); Shot.Pump(40); Ok(Seq() == s1, "그 뒤로 마우스를 따라오지 않음 " + Seq()); if (E.H.Count > h0) Real(tl, Keys.Control | Keys.Z); Ok(Seq() == s0, "되돌림 " + Seq());
                E.Seek(T0(5)); Shot.Pump(600); x = tl.PixelOf(T0(5)) - D(3); Down(tl, x, y); for (int i = 1; i <= 6; i++) { Move(tl, x - 10 * i, y); Shot.Pump(15); } Real(tl, Keys.Escape); Up(tl, x - 60, y); Shot.Pump(60); Ok(Seq() == s0 && E.H.Count == h0, "Esc 로 다듬기 취소 " + Seq());
            });
            Part("keys", () =>
            {
                Renew(Edition.Acts, new[] { f[0] }); E.Select(E.P.Main.Clips[0].Id); E.Seek(T0(2)); var tl = Find<TimelineView>(F); var ml = Find<MediaList>(F); var fb = F.Find_.Box.Box; F.Find_.Visible = true; string got = null; MainForm.Ran = id => got = id; string set0 = Keymap.Cur.Id; try
                {
                    foreach (var set in Keymap.Built.ToList())
                    {
                        Keymap.Use(set.Id); int n = 0; string bad = "", typ = ""; foreach (var it in Keymap.All) foreach (var k in it.Ks) { var want = Keymap.Find(k, E.Edition)?.Id; foreach (var c in (k & Keys.Control) != 0 ? new Control[] { tl } : new Control[] { tl, ml }) { c.Focus(); got = null; Real(c, k); n++; if (got != want) bad += " " + c.GetType().Name + ":" + Keymap.Text(k) + "=" + it.Id + "→" + (got ?? "없음"); } if ((k & (Keys.Control | Keys.Alt)) == 0 && ((k & Keys.KeyCode) < Keys.F1 || (k & Keys.KeyCode) > Keys.F24)) { fb.Focus(); got = null; Real(fb, k); if (got != null) typ += " " + Keymap.Text(k) + "→" + got; } }
                        Ok(bad == "", set.Id + ": 키 " + n + "개가 적힌 대로" + bad); Ok(typ == "", set.Id + ": 글을 치는 동안에는 듣지 않음" + typ);
                    }
                }
                finally { MainForm.Ran = null; Keymap.Use(set0); fb.Text = ""; }
            });
            Part("media", () =>
            {
                F.Tab(0); Renew(Edition.Edits, new[] { f[0], f[1] }); var m2 = E.P.Media[1]; E.Select(E.P.Main.Clips[1].Id); E.Nest(); int asked = 0; var ml = Find<MediaList>(F); var cr = ml.CellOf(1); using (var tm = new Timer { Interval = 300 }) { int step = 0; tm.Tick += (s, e) => { if (step == 0) { step = 1; foreach (var w in Drops()) foreach (ToolStripItem it in w.Items) if (it.Text == I18n.T("프로젝트에서 빼기")) { var z = it; F.BeginInvoke(new Action(() => z.PerformClick())); return; } } else { var dg = Application.OpenForms.Cast<Form>().LastOrDefault(q => q.Modal); if (dg != null) { asked++; Shot.Take(dg, Log.Path + ".remove.png"); dg.Close(); } } }; tm.Start(); SendMessage(ml.Handle, 0x204, (IntPtr)2, L(cr.X + 20, cr.Y + 40)); Shot.Pump(1600); } Ok(asked > 0 && E.P.Media.Contains(m2), "다른 타임라인에서 쓰는 파일은 묻고 뺌 (물음 " + asked + ")");
                // 휴대폰 사진: 돌려 찍은 것
                string ph = Path.Combine(dir, "hunt_exif.jpg"); using (var b = new Bitmap(400, 300)) { using (var g = Graphics.FromImage(b)) g.Clear(Color.Magenta); var pi = (System.Drawing.Imaging.PropertyItem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(System.Drawing.Imaging.PropertyItem)); pi.Id = 0x112; pi.Type = 3; pi.Len = 2; pi.Value = new byte[] { 6, 0 }; b.SetPropertyItem(pi); b.Save(ph, System.Drawing.Imaging.ImageFormat.Jpeg); }
                Renew(Edition.Acts, new[] { f[0] }); E.AddFiles(new[] { ph }, -2); var pm = E.P.Media.Last(); Ok(pm.W == 300 && pm.H == 400, "돌려 찍은 사진의 크기 " + pm.W + "×" + pm.H); var pc = E.NewClip(pm); pc.Scale.V = .5; E.Do("넣기", () => E.PutFree(pc, 0)); E.Select(pc.Id); E.Seek(T0(1)); Shot.Pump(300); Fits("돌려 찍은 사진의 손잡이", pc);
            });
        }
        /// <summary>열려 있는 메뉴들</summary>
        static IEnumerable<ToolStripDropDown> Drops() { var c = (System.Collections.IEnumerable)typeof(ToolStripManager).GetProperty("ToolStrips", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null); return c.Cast<object>().Select(o => o is ToolStrip ? o : o?.GetType().GetProperty("Target", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(o)).OfType<ToolStripDropDown>().Where(m => !m.IsDisposed && m.Visible).ToList(); }
        static string[] ItemsOf(TSegment s) => (string[])typeof(TSegment).GetField("_items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(s);
    }
    public sealed partial class TimelineView { /// <summary>시험: 그 클립의 가운데</summary>
        public Point ClipAt(Clip c) { Rows(); var r = _rows.First(q => q.T.Clips.Contains(c)); var b = Rectangle.Intersect(RectOf(r, c), new Rectangle(HeadW, 0, Width - HeadW, Height)); return new Point(b.X + b.Width / 2 + (Math.Abs(b.X + b.Width / 2 - X(E.Now)) < 6 ? b.Width / 4 : 0), r.Y + r.H * 2 / 3); } }
}
