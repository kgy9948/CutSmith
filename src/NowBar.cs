// Now 바: 재생 단추가 '지금' 선 바로 위에 있고, 왼쪽은 앞쪽을 · 오른쪽은 뒤쪽을 다루는 단추들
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
    /// <summary>글리프 단추가 놓이는 띠의 공통 부분</summary>
    public abstract class GlyphBar : Control
    {
        protected sealed class Btn { public string Key, Glyph, Tip; public Action Act; public Func<bool> On, Enabled; public Rectangle R; public int W = 34; public Action<Graphics, Rectangle, Color> Draw; public bool Big; }
        protected readonly List<Btn> Btns = new List<Btn>(); Btn _hot, _down; readonly ToolTip _tip = new ToolTip { InitialDelay = 350, ReshowDelay = 80 };
        static Font _gf; static float _gs; public static Font Glyph { get { float s = 11.5f * T.UiScale * T.MonScale; if (_gf == null || _gs != s) { _gf = new Font(MdlName, s); _gs = s; } return _gf; } }
        static string _mdl; public static string MdlName => _mdl ?? (_mdl = new System.Drawing.Text.InstalledFontCollection().Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets");
        protected GlyphBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Font = T.Cur.Font; BackColor = T.Cur.Window; }
        protected override void Dispose(bool d) { if (d) _tip.Dispose(); base.Dispose(d); }
        Btn Hit(Point p) => Btns.FirstOrDefault(b => b.R.Contains(p) && (b.Enabled == null || b.Enabled()));
        protected override void OnMouseMove(MouseEventArgs e) { var h = Btns.FirstOrDefault(b => b.R.Contains(e.Location)); if (h != _hot) { _hot = h; Cursor = h != null ? Cursors.Hand : Cursors.Default; _tip.SetToolTip(this, h == null ? null : Keymap.Fill(h.Key == "in" || h.Key == "out" ? TimelineView.ZoomTip(I18n.T(h.Tip)) : I18n.T(h.Tip))); Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = _down = null; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = Hit(e.Location); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { var h = Hit(e.Location); if (h != null && h == _down && e.Button == MouseButtons.Left) h.Act?.Invoke(); _down = null; Invalidate(); base.OnMouseUp(e); }
        protected void PaintBtn(Graphics g, Btn b)
        {
            var t = T.Cur; bool en = b.Enabled == null || b.Enabled(), on = b.On != null && b.On(); Color fg = !en ? Kit.Mix(t.SubText, BackColor, .55) : on ? t.Accent : t.Text;
            if (b.Big) { using (var br = new SolidBrush(!en ? Kit.Mix(t.Accent, BackColor, .6) : b == _down ? Theme.Darken(t.Accent, .12f) : b == _hot ? t.AccentHover : t.Accent)) g.FillEllipse(br, b.R); fg = t.AccentText; }
            else if (en && (b == _hot || on)) using (var p = Theme.RoundRect(b.R, T.Dpi(8))) using (var br = new SolidBrush(b == _down ? t.Pressed : b == _hot ? t.Hover : Kit.Mix(BackColor, t.Accent, .14))) g.FillPath(br, p);
            if (b.Key == Guide.Hint) using (var hp = Theme.RoundRect(RectangleF.Inflate(b.R, T.Dpi(2), T.Dpi(2)), b.Big ? b.R.Width / 2f : T.Dpi(9))) using (var pn = new Pen(Color.FromArgb(Guide.Calm ? 255 : 130 + (int)(120 * Math.Abs(Math.Sin(Environment.TickCount / 420.0))), Theme.C(0xFFC83C)), T.Dpi(3))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawPath(pn, hp); } if (b.Draw != null) b.Draw(g, b.R, fg); else TextRenderer.DrawText(g, b.Glyph, Glyph, b.R, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        /// <summary>잘라 내기 그림: 가운데 선, 버릴 쪽은 점선 상자</summary>
        protected static void DrawTrim(Graphics g, Rectangle r, Color c, bool head)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; float s = T.Dpi(16), cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, x = cx - s / 2, y = cy - s * .36f, h = s * .72f; float k = head ? cx + s * .08f : cx - s * .08f;
            using (var pen = new Pen(c, T.Dpi(3) / 2f)) using (var dash = new Pen(Color.FromArgb(150, c), T.Dpi(2) / 2f) { DashStyle = DashStyle.Dot }) { var keep = head ? new RectangleF(k, y, x + s - k, h) : new RectangleF(x, y, k - x, h); var cut = head ? new RectangleF(x, y, k - x, h) : new RectangleF(k, y, x + s - k, h); g.DrawRectangle(dash, cut.X, cut.Y, cut.Width, cut.Height); using (var b = new SolidBrush(Color.FromArgb(70, c))) g.FillRectangle(b, keep); g.DrawRectangle(pen, keep.X, keep.Y, keep.Width, keep.Height); g.DrawLine(pen, k, cy - s * .6f, k, cy + s * .6f); }
        }
    }

    public sealed partial class NowBar : GlyphBar
    {
        readonly Ed E; public Func<int> CenterX; public Action<double> ZoomBy; public Action Fit; readonly List<Btn> _left = new List<Btn>(), _right = new List<Btn>(), _tools = new List<Btn>(), _end = new List<Btn>(); Rectangle _vol; bool _volDrag; Btn _play;
        public NowBar(Ed e, Action silence)
        {
            E = e; Dock = DockStyle.Bottom; Height = T.Dpi(56); bool any() => E.P.Dur > 0;
            Btn A(List<Btn> l, string key, string glyph, string tip, Action act, Func<bool> en = null, Func<bool> on = null) { var b = new Btn { Key = key, Glyph = glyph, Tip = tip, Act = act, Enabled = en, On = on }; l.Add(b); Btns.Add(b); return b; }
            _play = new Btn { Key = "play", Tip = "재생 · 멈춤 (Space)", Act = E.Toggle, Enabled = any, Big = true }; _play.Draw = (g, r, c) => { g.SmoothingMode = SmoothingMode.AntiAlias; float s = r.Width * .30f, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f; using (var b = new SolidBrush(c)) if (E.Playing) { g.FillRectangle(b, cx - s * .62f, cy - s * .62f, s * .42f, s * 1.24f); g.FillRectangle(b, cx + s * .2f, cy - s * .62f, s * .42f, s * 1.24f); } else g.FillPolygon(b, new[] { new PointF(cx - s * .46f, cy - s * .7f), new PointF(cx + s * .74f, cy), new PointF(cx - s * .46f, cy + s * .7f) }); }; Btns.Add(_play);
            // 가운데에서 바깥으로
            A(_left, "cuthead", null, "지금 선 앞쪽을 지우기 (Q)", () => E.CutHead(), any).Draw = (g, r, c) => DrawTrim(g, r, c, true); A(_left, "back", "\uE76B", "한 프레임 앞으로 되돌리기 (←)", () => E.Step(-1), any); A(_left, "prev", "\uE892", "이전 이음매 (↑)", E.PrevCut, any);
            A(_right, "cuttail", null, "지금 선 뒤쪽을 지우기 (W)", () => E.CutTail(), any).Draw = (g, r, c) => DrawTrim(g, r, c, false); A(_right, "fwd", "\uE76C", "다음 프레임 (→)", () => E.Step(1), any); A(_right, "next", "\uE893", "다음 이음매 (↓)", E.NextCut, any);
            A(_tools, "undo", "\uE7A7", "되돌리기 (Ctrl+Z) · 오른쪽 단추: 작업 기록", E.Undo, () => E.H.CanUndo); A(_tools, "redo", "\uE7A6", "다시 하기 (Ctrl+Y)", E.Redo, () => E.H.CanRedo); A(_tools, "del", "\uE74D", "고른 클립 지우기 (Delete)", () => E.Delete(), () => E.Sel.Count > 0); A(_tools, "quiet", "\uE74F", "조용한 구간 찾아 지우기", silence, any);
            A(_end, "snap", null, "자석: 가장자리에 달라붙기 켜기 · 끄기 (N)", () => (FindForm() as MainForm)?.SnapKey(), null, () => Prefs.Snap).Draw = DrawMagnet; A(_end, "fit", "\uE9A6", "전체 보기 (Shift+Z)", () => Fit?.Invoke(), any); A(_end, "in", "\uE8A3", "크게 보기 (Ctrl+휠)", () => ZoomBy?.Invoke(1.5)); A(_end, "out", "\uE71F", "작게 보기 (Ctrl+휠)", () => ZoomBy?.Invoke(1 / 1.5)); A(_end, "mute", "\uE767", "미리 듣기 소리 켜기 · 끄기", () => { if (Prefs.Volume > 0) { Kit.Set("volume.last", Prefs.Volume); Prefs.Volume = 0; } else Prefs.Volume = Math.Max(.1, Kit.GetNum("volume.last", 1)); E.ApplyPlayer(); Invalidate(); });
            MakeShot(any); E.NowChanged += Redo; E.Changed += Redo; E.SelChanged += Redo;
        }
        /// <summary>말굽자석. 꺼져 있으면 빗금</summary>
        static void DrawMagnet(Graphics g, Rectangle r, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; float u = T.Dpi(16) / 16f, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, a = 5.2f * u, y0 = cy - 6.5f * u, y1 = cy + 1.2f * u; using (var p = new Pen(c, 3.1f * u)) using (var gp = new GraphicsPath()) { gp.AddLine(cx - a, y0, cx - a, y1); gp.AddArc(cx - a, y1 - a, a * 2, a * 2, 180, -180); gp.AddLine(cx + a, y1, cx + a, y0); g.DrawPath(p, gp); } using (var p = new Pen(T.Cur.Window, 1.3f * u)) { g.DrawLine(p, cx - a - 2 * u, y0 + 3.4f * u, cx - a + 2 * u, y0 + 3.4f * u); g.DrawLine(p, cx + a - 2 * u, y0 + 3.4f * u, cx + a + 2 * u, y0 + 3.4f * u); }
            if (!Prefs.Snap) { using (var p = new Pen(T.Cur.Window, 3.6f * u)) g.DrawLine(p, cx - 8 * u, cy + 7.5f * u, cx + 8 * u, cy - 7.5f * u); using (var p = new Pen(c, 1.5f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, cx - 8 * u, cy + 7.5f * u, cx + 8 * u, cy - 7.5f * u); }
        }
        void Redo() { if (!IsDisposed) Invalidate(); }
        protected override void Dispose(bool d) { E.NowChanged -= Redo; E.Changed -= Redo; E.SelChanged -= Redo; base.Dispose(d); }
        /// <summary>자석 단추의 자리 (시험)</summary>
        public Rectangle SnapR { get { Place(); return _end[0].R; } }
        void Place()
        {
            int cx = CenterX?.Invoke() ?? Width / 2, h = Height, big = T.Dpi(42), w = T.Dpi(34), gap = T.Dpi(2); _play.R = new Rectangle(cx - big / 2, (h - big) / 2, big, big); int x = _play.R.Left - T.Dpi(10); foreach (var b in _left) { x -= w; b.R = new Rectangle(x, (h - w) / 2, w, w); x -= gap; } x = _play.R.Right + T.Dpi(10); foreach (var b in _right) { b.R = new Rectangle(x, (h - w) / 2, w, w); x += w + gap; }
            int lim = _left.Last().R.Left - T.Dpi(8), tw = _tools.Count * (w + gap); x = lim - tw - T.Dpi(14); foreach (var b in _tools) { b.R = new Rectangle(x, (h - w) / 2, w, w); x += w + gap; }
            int vw = T.Dpi(Width >= T.Dpi(1280) ? 76 : Width >= T.Dpi(1080) ? 40 : Width >= T.Dpi(720) ? 36 : 0);   // 자석 단추가 들어온 만큼 소리 막대와 단추 폭에서 덜어, 장면 캡처의 글이 그대로 보이게
            _vol = new Rectangle(Width - T.Dpi(vw > 0 ? 14 : 4) - vw, h / 2 - T.Dpi(9), vw, T.Dpi(18)); x = _vol.Left - T.Dpi(4); int ew = Width >= T.Dpi(1080) ? w : T.Dpi(24); foreach (var b in Enumerable.Reverse(_end)) { x -= ew; b.R = new Rectangle(x, (h - w) / 2, ew, w); x -= Width >= T.Dpi(1080) ? gap : 0; }
            int lt = _right.Last().R.Right; if (x < lt + T.Dpi(12) + w) { foreach (var b in _end.Skip(1).Take(3)) b.R = Rectangle.Empty; x = _end.Last().R.Left; } PlaceShot(lt, x, h);
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (_vol.Contains(e.Location)) { _volDrag = true; SetVol(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_volDrag) SetVol(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _volDrag = false; if (e.Button == MouseButtons.Right && _shot.R.Contains(e.Location) && E.P.Dur > 0) CaptureMenu?.Invoke(this, new Point(_shot.R.Left, _shot.R.Bottom)); if (e.Button == MouseButtons.Right && _tools.Any(b => (b.Key == "undo" || b.Key == "redo") && b.R.Contains(e.Location))) (FindForm() as MainForm)?.HistMenu().Show(this, new Point(e.X, Height)); base.OnMouseUp(e); }
        void SetVol(int x) { Prefs.Volume = Math.Round(Math.Max(0, Math.Min(1, (x - _vol.X) / (double)_vol.Width)), 2); E.ApplyPlayer(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Place(); var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = new Pen(t.Border)) g.DrawLine(p, 0, 0, Width, 0);
            // 재생 단추에서 아래로 이어지는 지금 선
            using (var p = new Pen(t.Accent, T.Dpi(2))) if (Prefs.FixedNow) g.DrawLine(p, _play.R.X + _play.R.Width / 2f, _play.R.Bottom - 2, _play.R.X + _play.R.Width / 2f, Height);
            string a = E.P.Tc(E.Now), b = E.P.Tc(E.P.Dur); var big = t.Header; var sz = TextRenderer.MeasureText(g, a, big, Size, TextFormatFlags.NoPadding); int room = _tools[0].R.Left - T.Dpi(14); if (sz.Width < room) { TextRenderer.DrawText(g, a, big, new Point(T.Dpi(14), (Height - sz.Height) / 2), t.Text, TextFormatFlags.NoPadding); if (sz.Width + T.Dpi(110) < room) TextRenderer.DrawText(g, "/ " + b, t.Small, new Rectangle(T.Dpi(22) + sz.Width, 0, T.Dpi(120), Height + T.Dpi(4)), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
            Btns.First(x => x.Key == "mute").Glyph = Prefs.Volume <= 0 ? "\uE74F" : "\uE767"; foreach (var x in Btns) if (x.R.Width > 0) PaintBtn(g, x);
            if (_vol.Width == 0) return; int y = _vol.Y + _vol.Height / 2, vx = _vol.X + (int)(_vol.Width * Prefs.Volume); using (var p = new Pen(t.Border, T.Dpi(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, _vol.X, y, _vol.Right, y); using (var p = new Pen(t.Accent, T.Dpi(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) if (vx > _vol.X) g.DrawLine(p, _vol.X, y, vx, y); using (var br = new SolidBrush(t.Text)) g.FillEllipse(br, vx - T.Dpi(5), y - T.Dpi(5), T.Dpi(10), T.Dpi(10));
        }
    }
}
