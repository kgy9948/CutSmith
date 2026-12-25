// 양옆 판의 세로 탭: 그림과 짧은 이름. 접으면 이 줄만 남아 언제든 다시 열 수 있다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed class Rail : Control
    {
        public sealed class Tab { public string Key, Glyph, Name, Tip; public int Badge; public bool Dim; }
        public readonly List<Tab> Tabs = new List<Tab>(); string _sel = ""; int _hot = -1; readonly ToolTip _tip = new ToolTip { InitialDelay = 350 }; public Action<string> Pick; public Action Fold; public bool Folded, RightSide;
        public Rail() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Font = T.Cur.Small; Width = W; TabStop = true; AccessibleRole = AccessibleRole.PageTabList; }
        protected override void Dispose(bool d) { if (d) _tip.Dispose(); base.Dispose(d); }
        public static int W => T.Dpi(58); public string Sel { get => _sel; set { if (_sel == value) return; _sel = value; Invalidate(); } }
        public void Set(IEnumerable<Tab> t) { var l = t.ToList(); if (l.Count == Tabs.Count && l.Zip(Tabs, (a, b) => a.Key == b.Key && a.Badge == b.Badge && a.Dim == b.Dim).All(x => x)) return; Tabs.Clear(); Tabs.AddRange(l); Invalidate(); }
        // 높이가 모자라면 이름을 빼고 그림만
        int FoldH => T.Dpi(34); int CellH => Tabs.Count == 0 ? 1 : Math.Max(T.Dpi(28), Math.Min(T.Fh(54), (Height - FoldH - T.Dpi(8)) / Tabs.Count)); Rectangle Cell(int i) => new Rectangle(T.Dpi(4), T.Dpi(6) + i * CellH, Width - T.Dpi(8), CellH - T.Dpi(3)); Rectangle FoldR => new Rectangle(T.Dpi(4), Height - FoldH, Width - T.Dpi(8), FoldH - T.Dpi(4));
        public Rectangle CellOf(string key) => Cell(Tabs.FindIndex(t => t.Key == key)); int At(Point p) { if (FoldR.Contains(p)) return 99; for (int i = 0; i < Tabs.Count; i++) if (Cell(i).Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != _hot) { _hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; _tip.SetToolTip(this, h == 99 ? I18n.T(Folded ? "펼치기" : "접기") : h < 0 ? null : I18n.T(Tabs[h].Tip ?? Tabs[h].Name)); Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { int i = At(e.Location); if (e.Button == MouseButtons.Left) Hit(i); base.OnMouseDown(e); }
        void Hit(int i) { if (i == 99) Fold?.Invoke(); else if (i >= 0) { if (Folded) { Pick?.Invoke(Tabs[i].Key); Fold?.Invoke(); } else if (Tabs[i].Key == _sel) return; else Pick?.Invoke(Tabs[i].Key); } }
        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || base.IsInputKey(k); protected override void OnKeyDown(KeyEventArgs e) { int i = Tabs.FindIndex(t => t.Key == _sel); if (e.KeyCode == Keys.Down && i + 1 < Tabs.Count) Pick?.Invoke(Tabs[i + 1].Key); else if (e.KeyCode == Keys.Up && i > 0) Pick?.Invoke(Tabs[i - 1].Key); base.OnKeyDown(e); } protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); } protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; var bg = Kit.Mix(t.Window, t.Surface, .55); g.Clear(bg); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = new Pen(t.Border)) g.DrawLine(p, RightSide ? 0 : Width - 1, 0, RightSide ? 0 : Width - 1, Height); bool names = CellH >= T.Fh(40);
            for (int i = 0; i < Tabs.Count; i++)
            {
                var x = Tabs[i]; var r = Cell(i); bool on = x.Key == _sel && !Folded; if (on || i == _hot) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var b = new SolidBrush(on ? Kit.Mix(bg, t.Accent, .20) : t.Hover)) g.FillPath(b, p); if (on && Focused) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var pn = new Pen(t.Accent)) g.DrawPath(pn, p); var fg = on ? t.Accent : x.Dim ? Kit.Mix(t.SubText, bg, .35) : t.Text; int gh = names ? r.Height - T.Fh(18) : r.Height; TextRenderer.DrawText(g, x.Glyph, GlyphBar.Glyph, new Rectangle(r.X, r.Y + (names ? T.Dpi(3) : 0), r.Width, gh), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); if (!RightSide && x.Key == Guide.Hint) using (var hp = Theme.RoundRect(r, T.Dpi(9))) using (var pn = new Pen(Theme.C(0xFFC83C), T.Dpi(3))) g.DrawPath(pn, hp); if (names) TextRenderer.DrawText(g, I18n.T(x.Name), t.Small, new Rectangle(0, r.Bottom - T.Fh(18), Width, T.Fh(16)), fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                if (x.Badge > 0) { string s = x.Badge > 99 ? "99+" : x.Badge.ToString(); int w = Math.Max(T.Dpi(15), TextRenderer.MeasureText(g, s, t.Small, Size.Empty, TextFormatFlags.NoPadding).Width + T.Dpi(6)); var q = new Rectangle(r.X + r.Width / 2 + T.Dpi(5), r.Y + T.Dpi(2), w, T.Dpi(15)); using (var p = Theme.RoundRect(q, q.Height / 2f)) using (var b = new SolidBrush(Kit.Mix(bg, t.Text, .22))) g.FillPath(b, p); TextRenderer.DrawText(g, s, t.Small, q, t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
            }
            var f = FoldR; if (_hot == 99) using (var p = Theme.RoundRect(f, T.Dpi(8))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); float cx = f.X + f.Width / 2f, cy = f.Y + f.Height / 2f, s0 = T.Dpi(4) * (Folded ^ RightSide ? 1 : -1); using (var p = new Pen(t.SubText, T.Dpi(3) / 2f)) g.DrawLines(p, new[] { new PointF(cx - s0 / 2, cy - T.Dpi(5)), new PointF(cx + s0 / 2, cy), new PointF(cx - s0 / 2, cy + T.Dpi(5)) });
        }
    }
    /// <summary>끌어서 크기를 바꾸는 경계. 두 번 누르면 처음 크기</summary>
    public sealed class Splitter2 : Control
    {
        readonly bool _v; bool _hot, _drag; int _at; public Action<int> Moved; public Action Done, Reset; public Splitter2(bool vertical) { _v = vertical; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); SetStyle(ControlStyles.Selectable, false); Cursor = vertical ? Cursors.VSplit : Cursors.HSplit; AccessibleRole = AccessibleRole.Separator; } public static int W => T.Dpi(6);
        int Pos => _v ? Cursor.Position.X : Cursor.Position.Y; Point _scr; int Scr(MouseEventArgs e) { var p = PointToScreen(e.Location); return _v ? p.X : p.Y; }
        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); } protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; if (e.Clicks == 2) { _drag = false; Reset?.Invoke(); return; } _drag = true; _at = Scr(e); Capture = true; } protected override void OnMouseMove(MouseEventArgs e) { if (!_drag) return; int d = Scr(e) - _at; if (d == 0) return; _at += d; Moved?.Invoke(d); } protected override void OnMouseUp(MouseEventArgs e) { if (!_drag) return; _drag = false; Capture = false; Done?.Invoke(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { var t = T.Cur; e.Graphics.Clear(t.Window); int m = _v ? Width / 2 : Height / 2; using (var p = new Pen(_hot || _drag ? t.Accent : t.Border, _hot || _drag ? T.Dpi(2) : 1)) if (_v) e.Graphics.DrawLine(p, m, 0, m, Height); else e.Graphics.DrawLine(p, 0, m, Width, m); }
    }
}
