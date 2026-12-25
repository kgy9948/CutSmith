// 창의 배치: 양옆 판 · 미리보기 · 타임라인의 크기와 자리. 모니터 크기마다 따로 기억하고, 만들어 둔 배치와 내 배치를 고를 수 있다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>배치 하나. 폭은 배율과 무관한 값(96 dpi), Tl 은 창 높이에서 타임라인이 차지하는 비율(만분율, 0 = 알아서)</summary>
    public sealed class LaySet
    {
        public int L = 302, R = 322, Tl, RowV = 100; public bool Swap, Below, TallL, TallR = true, HideL, HideR, Pop;
        static int C(double v, int a, int b) => (int)Math.Max(a, Math.Min(b, v)); public LaySet Copy() => (LaySet)MemberwiseClone();
        public string Write() => MiniJson.Write(MiniJson.O("l", (double)L, "r", (double)R, "tl", (double)Tl, "row", (double)RowV, "swap", Swap, "below", Below, "tallL", TallL, "tallR", TallR, "hideL", HideL, "hideR", HideR, "pop", Pop));
        public static LaySet Read(string s) { try { var o = MiniJson.Parse(s); double N(string k, double d) => MiniJson.Num(o, d, k); bool B(string k, bool d = false) => MiniJson.Bool(o, d, k); return o == null ? null : new LaySet { L = C(N("l", 302), 200, 900), R = C(N("r", 322), 220, 900), Tl = N("tl", 0) <= 0 ? 0 : C(N("tl", 0), 1200, 8000), RowV = C(N("row", 100), 60, 300), Swap = B("swap"), Below = B("below"), TallL = B("tallL"), TallR = B("tallR", true), HideL = B("hideL"), HideR = B("hideR"), Pop = B("pop") }; } catch { return null; } }
        public static readonly KeyValuePair<string, LaySet>[] Ready = { new KeyValuePair<string, LaySet>("기본", new LaySet()), new KeyValuePair<string, LaySet>("넓은 미리 보기", new LaySet { L = 260, R = 290, Tl = 2700, HideL = true, TallR = false }), new KeyValuePair<string, LaySet>("긴 타임라인", new LaySet { L = 270, R = 300, Tl = 5600, RowV = 130, TallR = false }), new KeyValuePair<string, LaySet>("색 · 소리", new LaySet { L = 270, R = 430, TallR = true, HideL = true }), new KeyValuePair<string, LaySet>("세로 영상", new LaySet { L = 300, R = 330, TallL = true, TallR = true, Tl = 2800 }), new KeyValuePair<string, LaySet>("작은 화면", new LaySet { L = 250, R = 280, Tl = 3300, HideL = true, RowV = 80, TallR = true }) };
        public static Dictionary<string, LaySet> Mine { get { var d = new Dictionary<string, LaySet>(); var o = MiniJson.Obj(MiniJson.Parse(Kit.Get("lay.mine", "{}"))); if (o != null) foreach (var x in o) if (x.Value is string s && Read(s) is LaySet l) d[x.Key] = l; return d; } }
        public static void KeepMine(Dictionary<string, LaySet> d) { var o = new Dictionary<string, object>(); foreach (var x in d) o[x.Key] = x.Value.Write(); Kit.Set("lay.mine", MiniJson.Write(o)); }
    }
    public sealed partial class MainForm
    {
        public LaySet Lay = new LaySet(); string _layKey; Splitter2 _spA, _spB, _spT; Panel _mid; Label _popNote; PopForm _popF; bool _placing;
        [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int n); [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr h, IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint f); [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr h);
        /// <summary>모니터 크기와 배율마다 따로</summary>
        string KeyNow() { var b = Screen.FromControl(this).Bounds; return "lay." + b.Width + "x" + b.Height + "@" + Math.Round(T.DpiScale * 100); }
        void LoadLay() { _layKey = KeyNow(); Lay = LaySet.Read(Kit.Get(_layKey, "")) ?? LaySet.Read(Kit.Get("lay.last", "")) ?? new LaySet(); }
        void SaveLay() { if (_layKey == null) return; string s = Lay.Write(); Kit.Set(_layKey, s); Kit.Set("lay.last", s); }
        /// <summary>다른 모니터로 옮겼으면 그 모니터에서 쓰던 배치로</summary>
        protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); if (_mid != null && KeyNow() != _layKey) { LoadLay(); Relay(); } }
        void MakeLay(Panel mid)
        {
            _mid = mid; foreach (Control c in new Control[] { _left, _ins, _bar, _tl, mid }) c.Dock = DockStyle.None; _spA = new Splitter2(true); _spB = new Splitter2(true); _spT = new Splitter2(false); Controls.Add(_spA); Controls.Add(_spB); Controls.Add(_spT); foreach (var s in new[] { _spA, _spB, _spT }) { s.BringToFront(); s.Done = () => { SaveLay(); _ins.Fitted(); }; }
            _spA.Moved = d => Side(!Lay.Swap, d); _spB.Moved = d => Side(Lay.Swap, -d); _spT.Moved = d => { int h = Area.Height; Lay.Tl = Math.Max(1200, Math.Min(8000, (int)Math.Round((_tlH - d) * 10000.0 / Math.Max(1, h)))); Place(); }; _spA.Reset = () => { if (Lay.Swap) Lay.R = new LaySet().R; else Lay.L = new LaySet().L; Place(); SaveLay(); _ins.Fitted(); }; _spB.Reset = () => { if (Lay.Swap) Lay.L = new LaySet().L; else Lay.R = new LaySet().R; Place(); SaveLay(); _ins.Fitted(); }; _spT.Reset = () => { Lay.Tl = 0; Place(); SaveLay(); };
            _popNote = new Label { Text = I18n.T("미리보기를 따로 띄웠습니다.\n여기를 누르면 돌아옵니다."), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = T.Cur.SubText, BackColor = T.Cur.Window, Visible = false, Cursor = Cursors.Hand }; _popNote.Click += (s, e) => PopOut(false); mid.Controls.Add(_popNote);
        }
        void Side(bool media, int d) { int v = (int)Math.Round(d / T.DpiScale); if (v == 0) v = Math.Sign(d); if (media) Lay.L = Math.Max(200, Math.Min(900, _wL + v)); else Lay.R = Math.Max(220, Math.Min(900, _wR + v)); Place(); }
        Rectangle Area => new Rectangle(Padding.Left, TitleH, Math.Max(1, ClientSize.Width - Padding.Horizontal), Math.Max(1, ClientSize.Height - TitleH - Padding.Bottom)); int _tlH, _wL, _wR; public Rectangle[] Boxes => new[] { _left.Bounds, _ins.Bounds, _mid.Bounds, _bar.Bounds, _tl.Bounds };
        /// <summary>지금 배치대로 판들을 한꺼번에 놓는다. 창이 작으면 판을 줄이되 쓸 수 있는 크기 아래로는 줄이지 않고, 그래도 모자라면 접어 둔다</summary>
        void Place()
        {
            if (_mid == null || _placing || ClientSize.Width < 50 || WindowState == FormWindowState.Minimized) return; _placing = true; try
            {
                var a = Area; int rail = Rail.W, sp = Splitter2.W, minMid = T.Dpi(380), bar = _bar.Height; bool fl = Lay.HideL, fr = Lay.HideR; int minL = rail + T.Dpi(170), minR = rail + T.Dpi(200); int wl = fl ? rail : Math.Max(minL, T.Dpi(Lay.L)), wr = fr ? rail : Math.Max(minR, T.Dpi(Lay.R));
                int over = wl + wr + sp * 2 + minMid - a.Width; if (over > 0 && !fr) { int d = Math.Min(over, wr - minR); wr -= d; over -= d; } if (over > 0 && !fl) { int d = Math.Min(over, wl - minL); wl -= d; over -= d; } if (over > 0 && !fl) { over -= wl - rail; wl = rail; fl = true; } if (over > 0 && !fr) { wr = rail; fr = true; } _wL = (int)Math.Round(wl / T.DpiScale); _wR = (int)Math.Round(wr / T.DpiScale); _rail.Folded = fl; _ins.SetFold(fr); _rail.Invalidate();
                int minTop = T.Dpi(200) + (_co != null && _co.Visible ? _co.Height : 0), minTl = T.Dpi(136), th = Lay.Tl > 0 ? (int)Math.Round(a.Height * (double)Lay.Tl / 10000) : E.Edition == Edition.Cuts ? T.Dpi(184) : Math.Max(T.Dpi(250), (int)(ClientSize.Height * .36)); if (Lay.Pop) th = Math.Max(th, a.Height * 6 / 10); th = Math.Max(minTl, Math.Min(th, a.Height - bar - sp - minTop)); _tlH = th; int topH = a.Height - th - bar - sp, by = a.Y + topH + sp;
                // 판마다: 위만 · 아래까지 · 아래만(미디어를 타임라인 옆에)
                bool swap = Lay.Swap; bool below = Lay.Below && !fl; int xl = swap ? a.Right - wl : a.X, xr = swap ? a.X : a.Right - wr; bool fullL = Lay.TallL && !below, fullR = Lay.TallR; var rl = below ? new Rectangle(xl, by, wl, a.Bottom - by) : new Rectangle(xl, a.Y, wl, fullL ? a.Height : topH); var rr = new Rectangle(xr, a.Y, wr, fullR ? a.Height : topH);
                int pl = a.X, pr = a.Right, tl = a.X, tr = a.Right; void Cut(bool left, int w, bool top, bool bottom) { if (top) { if (left) pl += w + sp; else pr -= w + sp; } if (bottom) { if (left) tl += w + sp; else tr -= w + sp; } } Cut(!swap, wl, !below, below || fullL); Cut(swap, wr, true, fullR);
                var ra = new Dictionary<Control, Rectangle> { [_left] = rl, [_ins] = rr, [_mid] = new Rectangle(pl, a.Y, pr - pl, topH), [_bar] = new Rectangle(tl, by, tr - tl, bar), [_tl] = new Rectangle(tl, by + bar, tr - tl, th), [_spT] = new Rectangle(tl, a.Y + topH, tr - tl, sp) }; var lft = swap ? rr : rl; var rgt = swap ? rl : rr; ra[_spA] = new Rectangle(lft.Right, lft.Y, sp, lft.Height); ra[_spB] = new Rectangle(rgt.X - sp, rgt.Y, sp, rgt.Height); _spA.Enabled = !(swap ? fr : fl); _spB.Enabled = !(swap ? fl : fr);
                if (!IsHandleCreated) { foreach (var x in ra) x.Key.Bounds = x.Value; return; } var h = BeginDeferWindowPos(ra.Count); foreach (var x in ra) if (h != IntPtr.Zero && x.Key.Bounds != x.Value) h = DeferWindowPos(h, x.Key.Handle, IntPtr.Zero, x.Value.X, x.Value.Y, x.Value.Width, x.Value.Height, 0x0014 | 0x0200); if (h == IntPtr.Zero || !EndDeferWindowPos(h)) foreach (var x in ra) x.Key.Bounds = x.Value;
            }
            finally { _placing = false; } _ins.Fitted();
        }
        /// <summary>배치를 통째로 바꾼 뒤</summary>
        void Relay() { _rail.RightSide = Lay.Swap; _ins.RailLeft(Lay.Swap); PlaceLeft(); Place(); _tl.RowScale = Lay.RowV / 100.0; if (Lay.Pop != (_popF != null)) PopOut(Lay.Pop); _ins.Fitted(); foreach (Control c in Controls) c.Invalidate(true); }
        public void UseLay(LaySet l) { bool pop = Lay.Pop; Lay = l.Copy(); Relay(); SaveLay(); }
        public void ResetLay() { UseLay(new LaySet()); Note(I18n.T("처음 배치로 되돌렸습니다.")); }
        public void ToggleSide(bool media) { if (media) Lay.HideL = !_rail.Folded; else Lay.HideR = !_ins.IsFold; Relay(); SaveLay(); }
        /// <summary>미리보기를 따로 띄우거나 되돌린다. 모니터가 둘이면 다른 모니터에 크게</summary>
        public void PopOut(bool on)
        {
            if (on == (_popF != null)) return; Lay.Pop = on; if (on) { _popF = new PopForm(this); _popF.FormClosed += (s, e) => { if (_popF == null) return; _popF = null; Lay.Pop = false; if (IsDisposed || Disposing || _rebuild || _closing) return; Back(); }; _pv.Parent = _popF; _popNote.Visible = true; _popNote.BringToFront(); _popF.Show(this); _pv.Attach(); Place(); ActiveControl = _tl; } else { var f = _popF; _popF = null; Back(); f.Close(); } SaveLay(); void Back() { _pv.Parent = _mid; _popNote.Visible = false; _note.BringToFront(); Place(); _pv.Attach(); ActiveControl = _tl; SaveLay(); }
        }
        bool _closing; public PopForm Popped => _popF; public void PopKey(ref Message m, Keys k, ref bool done) => done = ProcessCmdKey(ref m, k);
        ToolStripDropDown _layD; public LayView LayMenu(Control at, Point p) { _layD?.Dispose(); var v = new LayView(this); var d = _layD = new ToolStripDropDown { Padding = Padding.Empty, Margin = Padding.Empty, BackColor = T.Cur.Surface, AutoSize = true }; d.Items.Add(new ToolStripControlHost(v) { Padding = Padding.Empty, Margin = Padding.Empty, AutoSize = false, Size = v.Size }); v.Close = () => d.Close(); d.Show(at, p); return v; }
    }
    /// <summary>따로 띄운 미리보기 창</summary>
    public sealed class PopForm : ThemedForm
    {
        readonly MainForm _m; protected override bool ShowWithoutActivation => DevShot.On; public PopForm(MainForm m) { _m = m; Text = I18n.T("미리보기"); Subtitle = "CutSmith"; try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowInTaskbar = false; KeyPreview = true; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(T.Dpi(360), T.Dpi(260)); var here = Screen.FromControl(m); var other = Screen.AllScreens.FirstOrDefault(s => !s.Equals(here)); var wa = (other ?? here).WorkingArea; Bounds = other != null && !DevShot.On ? new Rectangle(wa.X + wa.Width / 12, wa.Y + wa.Height / 12, wa.Width * 10 / 12, wa.Height * 10 / 12) : new Rectangle(wa.X + wa.Width / 3, wa.Y + wa.Height / 8, wa.Width * 6 / 10, wa.Height * 6 / 10); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { bool d = false; _m.PopKey(ref m, k, ref d); return d || base.ProcessCmdKey(ref m, k); }
    }
    /// <summary>배치 고르기: 그림으로 보여 주는 배치들과 켜고 끄는 것들</summary>
    public sealed class LayView : Control
    {
        readonly MainForm M; readonly List<KeyValuePair<string, LaySet>> _l; readonly int _built; int _hot = -1; public Action Close; readonly string[] _tg = { "왼쪽 판 보이기", "오른쪽 판 보이기", "양쪽 판 서로 바꾸기", "미디어를 타임라인 옆에", "미디어 판을 아래까지", "정보 판을 아래까지", "미리보기 따로 띄우기" }; const int Cols = 3;
        public LayView(MainForm m) { M = m; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); BackColor = T.Cur.Surface; Font = T.Cur.Font; _l = LaySet.Ready.ToList(); _built = _l.Count; _l.AddRange(LaySet.Mine); Size = new Size(T.Dpi(24) + Cols * CW, TopY + _tg.Length * RH + T.Dpi(8) + RH * 2 + T.Dpi(8)); }
        static int CW => T.Dpi(118); static int CH => T.Fh(86); static int RH => T.Fh(30); int TopY => T.Dpi(12) + (_l.Count + Cols - 1) / Cols * CH + T.Dpi(6); Rectangle Cell(int i) => new Rectangle(T.Dpi(12) + i % Cols * CW, T.Dpi(10) + i / Cols * CH, CW - T.Dpi(6), CH - T.Dpi(6)); Rectangle Line(int i) => new Rectangle(T.Dpi(8), TopY + i * RH + (i >= _tg.Length ? T.Dpi(8) : 0), Width - T.Dpi(16), RH);
        int At(Point p) { for (int i = 0; i < _l.Count; i++) if (Cell(i).Contains(p)) return i; for (int i = 0; i < _tg.Length + 2; i++) if (Line(i).Contains(p)) return 100 + i; return -1; } bool On(int i) { var a = M.Lay; return i == 0 ? !a.HideL : i == 1 ? !a.HideR : i == 2 ? a.Swap : i == 3 ? a.Below : i == 4 ? a.TallL : i == 5 ? a.TallR : a.Pop; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != _hot) { _hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); }
        public void Do(int i) { if (i < 0) return; if (i < 100) { M.UseLay(_l[i].Value); Close?.Invoke(); return; } i -= 100; if (i < _tg.Length) { var a = M.Lay.Copy(); if (i == 0) a.HideL = !a.HideL; else if (i == 1) a.HideR = !a.HideR; else if (i == 2) a.Swap = !a.Swap; else if (i == 3) a.Below = !a.Below; else if (i == 4) a.TallL = !a.TallL; else if (i == 5) a.TallR = !a.TallR; else a.Pop = !a.Pop; M.UseLay(a); Invalidate(); } else if (i == _tg.Length) { Close?.Invoke(); string n = Dialogs.Input(M, "이 배치의 이름", I18n.F("내 배치 {0}", LaySet.Mine.Count + 1)); if (string.IsNullOrWhiteSpace(n)) return; var d = LaySet.Mine; d[n.Trim().Length > 40 ? n.Trim().Substring(0, 40) : n.Trim()] = M.Lay.Copy(); LaySet.KeepMine(d); } else { M.ResetLay(); Close?.Invoke(); } }
        protected override void OnMouseDown(MouseEventArgs e) { int i = At(e.Location); if (e.Button == MouseButtons.Right) { if (i >= _built && i < 100) { Close?.Invoke(); if (Dialogs.Confirm(M, I18n.F("'{0}' 배치를 지울까요?", _l[i].Key), "지우기")) { var d = LaySet.Mine; d.Remove(_l[i].Key); LaySet.KeepMine(d); } } return; } Do(i); }
        /// <summary>배치를 작은 그림으로</summary>
        public static void Mini(Graphics g, Rectangle r, LaySet s, Color line, Color fill, Color ac) { int w = r.Width, h = r.Height, wl = s.HideL ? 3 : w * s.L / 1500 + 2, wr = s.HideR ? 3 : w * s.R / 1500 + 2, th = h * (s.Tl > 0 ? s.Tl / 10 + 40 : 400) / 1000, top = h - th; bool below = s.Below && !s.HideL; var L = new Rectangle(s.Swap ? r.Right - wl : r.X, below ? r.Y + top : r.Y, wl, below ? th : s.TallL ? h : top); var R = new Rectangle(s.Swap ? r.X : r.Right - wr, r.Y, wr, s.TallR ? h : top); int tl = r.X, tr = r.Right; void Cut(bool left, int q) { if (left) tl += q; else tr -= q; } if (below || s.TallL) Cut(!s.Swap, wl); if (s.TallR) Cut(s.Swap, wr); using (var p = new Pen(line)) using (var b = new SolidBrush(fill)) using (var b2 = new SolidBrush(ac)) { g.FillRectangle(b2, tl + 1, r.Y + top + 1, tr - tl - 2, th - 2); g.FillRectangle(b, L.X + 1, L.Y + 1, L.Width - 2, L.Height - 2); g.FillRectangle(b, R.X + 1, R.Y + 1, R.Width - 2, R.Height - 2); g.DrawRectangle(p, r.X, r.Y, w - 1, h - 1); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; for (int i = 0; i < _l.Count; i++) { var r = Cell(i); if (i == _hot) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); var m = new Rectangle(r.X + T.Dpi(10), r.Y + T.Dpi(7), r.Width - T.Dpi(20), r.Height - T.Fh(30)); g.SmoothingMode = SmoothingMode.None; Mini(g, m, _l[i].Value, t.SubText, Kit.Mix(t.Surface, t.Text, .28), Kit.Mix(t.Surface, t.Accent, .45)); g.SmoothingMode = SmoothingMode.AntiAlias; TextRenderer.DrawText(g, i < _built ? I18n.T(_l[i].Key) : Names.Keep(_l[i].Key), t.Small, new Rectangle(r.X, r.Bottom - T.Fh(21), r.Width, T.Fh(18)), t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); }
            string[] key = { Keymap.Of("sideL"), Keymap.Of("sideR"), "", "", "", "", Keymap.Of("popout"), "", Keymap.Of("lay0") }; for (int i = 0; i < _tg.Length + 2; i++) { var r = Line(i); if (i == _tg.Length) using (var p = new Pen(t.Border)) g.DrawLine(p, r.X, r.Y - T.Dpi(4), r.Right, r.Y - T.Dpi(4)); if (_hot == 100 + i) using (var p = Theme.RoundRect(r, T.Dpi(6))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); if (i < _tg.Length && On(i)) TextRenderer.DrawText(g, "\uE73E", GlyphBar.Glyph, new Rectangle(r.X, r.Y, T.Dpi(28), r.Height), t.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); TextRenderer.DrawText(g, I18n.T(i < _tg.Length ? _tg[i] : i == _tg.Length ? "지금 배치 저장…" : "처음 배치로"), t.Font, new Rectangle(r.X + T.Dpi(30), r.Y, r.Width - T.Dpi(34), r.Height), t.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); TextRenderer.DrawText(g, key[i], t.Small, new Rectangle(r.X, r.Y, r.Width - T.Dpi(8), r.Height), t.SubText, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
        }
    }
}
