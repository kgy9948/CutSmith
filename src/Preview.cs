// 가운데 미리보기: 엔진이 그리는 화면, 보기 확대 · 이동, 고른 클립을 화면에서 바로 옮기고 키우고 돌리는 손잡이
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
    /// <summary>엔진이 그리는 화면. 빈 프로젝트일 때만 안내 글을 우리가 그린다</summary>
    public sealed partial class Preview : Control
    {
        readonly Ed E; readonly Surface _s; readonly Stage _v; readonly PvBar _b; Form _full; static IntPtr _at; public Action Import; public Action<string[]> FilesDropped; public Action<string> Run; public Func<bool> NeedEdits;
        sealed class Surface : Control { public Surface() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.Selectable, true); } protected override void OnPaintBackground(PaintEventArgs e) { } protected override void OnPaint(PaintEventArgs e) { } }
        /// <summary>그림이 놓이는 판. 그림 바깥(여백)도 같은 마우스 동작을 받는다</summary>
        sealed class Stage : Control { public Action<PaintEventArgs> Draw; public Stage() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); } protected override void OnPaint(PaintEventArgs e) => Draw?.Invoke(e); protected override bool IsInputKey(Keys k) => true; }
        public Preview(Ed e)
        {
            E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Back; Dock = DockStyle.Fill; _v = new Stage { Dock = DockStyle.Fill, AllowDrop = true, BackColor = Back, Draw = Guide }; _s = new Surface { Visible = false, AllowDrop = true, Bounds = new Rectangle(0, 0, 64, 36) }; _v.Controls.Add(_s); _b = new PvBar(this, e) { Dock = DockStyle.Bottom }; Controls.Add(_v); Controls.Add(_b); _v.BringToFront(); _v.Resize += (s, a) => PlaceView(); _s.Resize += (s, a) => Attach(); _s.HandleCreated += (s, a) => Attach();
            _ov = new Overlay(this) { Visible = false }; _v.Controls.Add(_ov); _ov.BringToFront(); foreach (Control c in new Control[] { _v, _s, _ov }) { var k = c; c.MouseDown += (s, a) => Md(Pt(k, a), a); c.MouseMove += (s, a) => Mm(Pt(k, a), a); c.MouseUp += (s, a) => Mu(Pt(k, a), a); c.MouseWheel += (s, a) => Wheel(Pt(k, a), a); c.MouseDoubleClick += (s, a) => Dbl(Pt(k, a), a); c.MouseCaptureChanged += (s, a) => { if (_down && Dragging && !k.Capture && !_v.Capture && !_s.Capture && !_ov.Capture) Cancel(); }; c.MouseLeave += (s, a) => { if (_g == Grip.None) SetHot(Grip.None, -1); }; }
            foreach (Control c in new Control[] { _v, _s }) { c.DragEnter += (s, a) => a.Effect = a.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; c.DragDrop += (s, a) => { if (a.Data.GetData(DataFormats.FileDrop) is string[] f) FilesDropped?.Invoke(f); }; }
            _v.LostFocus += (s, a) => { if (_g == Grip.None) Arm(false); }; E.Changed += Sync; E.SelChanged += Marks; E.NowChanged += Marks; E.Reopened += Attach; Sync();
        }
        Point Pt(Control c, MouseEventArgs a) => c == _v ? a.Location : new Point(a.X + c.Left, a.Y + c.Top);
        static Color Back => T.Cur.Dark ? Color.FromArgb(14, 14, 18) : Color.FromArgb(226, 228, 234);
        protected override void Dispose(bool d) { if (d) { E.Changed -= Sync; E.SelChanged -= Marks; E.NowChanged -= Marks; E.Reopened -= Attach; if (E.Player != IntPtr.Zero && _s.IsHandleCreated && _at == _s.Handle) { En.en_attach(E.Player, IntPtr.Zero, 0, 0, 0); _at = IntPtr.Zero; } } base.Dispose(d); }
        int _pw, _ph; void Sync() { if (IsDisposed) return; bool v = E.P.Dur > 0 && E.Player != IntPtr.Zero; if (_pw != E.P.W || _ph != E.P.H) { _pw = E.P.W; _ph = E.P.H; PlaceView(); } if (_s.Visible != v) { _s.Visible = v; PlaceView(); Attach(); } _v.Cursor = E.P.Dur == 0 ? Cursors.Hand : Cursors.Default; if (!v) _v.Invalidate(); Marks(); }
        public void Attach() { if (E.Player == IntPtr.Zero || !_s.IsHandleCreated || !_s.Visible) return; _at = _s.Handle; En.en_attach(E.Player, _s.Handle, Math.Max(2, _s.Width), Math.Max(2, _s.Height), (uint)(_full != null ? Color.Black : Back).ToArgb()); }
        /// <summary>전체 화면으로 보기 · 돌아오기</summary>
        public void Full()
        {
            if (E.P.Dur == 0) return; if (_full != null) { var f = _full; _full = null; Home(); f.Close(); return; } _full = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.FromControl(this).Bounds, BackColor = Color.Black, ShowInTaskbar = false, KeyPreview = true, Owner = FindForm() }; _full.KeyDown += (s, a) => { if (a.KeyCode == Keys.Escape || a.KeyCode == Keys.F11) { a.Handled = true; Full(); } else if (Keymap.Is("play", a.KeyData)) E.Toggle(); else if (Keymap.Is("back1", a.KeyData)) E.Step(-1); else if (Keymap.Is("fwd1", a.KeyData)) E.Step(1); else if (Keymap.Is("full", a.KeyData)) { a.Handled = true; Full(); } }; _full.FormClosing += (s, a) => { if (_full != null) { _full = null; Home(); } }; _ov.Visible = false; _full.Show(); _s.Parent = _full; _s.Dock = DockStyle.Fill; Attach(); _full.Activate(); void Home() { _s.Dock = DockStyle.None; _s.Parent = _v; _s.SendToBack(); PlaceView(); Attach(); Marks(); }
        }

        // ── 보기 확대 · 이동 (영상은 그대로, 보는 크기만) ──
        double _zoom; PointF _pan = new PointF(.5f, .5f); int Pad => T.Dpi(14); double FitK => Math.Max(.01, Math.Min((_v.Width - Pad * 2) / (double)E.P.W, (_v.Height - Pad * 2) / (double)E.P.H)); double Kv => _zoom <= 0 ? FitK : _zoom; public bool ViewFit => _zoom <= 0; public int ViewPct => (int)Math.Round(Kv * 100); public Rectangle PicR => _s.Bounds; public int StageH => _v.Height; public Control StageC => _v; public Control BarC => _b;
        /// <summary>보기 확대와 자리</summary>
        public double[] Look { get => new[] { _zoom, _pan.X, _pan.Y }; set { _zoom = value[0]; _pan = new PointF((float)value[1], (float)value[2]); PlaceView(); } }
        void PlaceView()
        {
            if (_full != null || _v.Width < 8 || _v.Height < 8) return; double k = Kv; int w = Math.Max(2, (int)Math.Round(E.P.W * k)), h = Math.Max(2, (int)Math.Round(E.P.H * k)); int P(int v, int s, ref float pan) { if (s <= v - Pad * 2 + 2) { pan = .5f; return (v - s) / 2; } double lo = (v / 2.0 - Pad) / s, c = Math.Max(lo, Math.Min(1 - lo, pan)); pan = (float)c; return (int)Math.Round(v / 2.0 - c * s); } float px = _pan.X, py = _pan.Y; var r = new Rectangle(P(_v.Width, w, ref px), P(_v.Height, h, ref py), w, h); _pan = new PointF(px, py); if (_s.Bounds != r) _s.Bounds = r; if (_ov.Bounds != _v.ClientRectangle) _ov.Bounds = _v.ClientRectangle; Marks(); _b.Invalidate();
        }
        /// <summary>k = 화면 1점에 프로젝트 1점이면 1. 0 이면 화면에 맞춤. at 은 그 자리를 붙든 채</summary>
        public void ViewZoom(double k, Point? at = null) { double f = FitK, max = Math.Max(f, Math.Min(8, 4096.0 / Math.Max(E.P.W, E.P.H))); if (k > 0) { k = Math.Max(Math.Min(f, .1), Math.Min(max, k)); if (Math.Abs(k / f - 1) < .04) k = 0; } if (at is Point p && _s.Width > 0) { double u = (p.X - _s.Left) / (double)_s.Width, v = (p.Y - _s.Top) / (double)_s.Height, k2 = k <= 0 ? f : k; _pan = new PointF((float)(u + (_v.Width / 2.0 - p.X) / (E.P.W * k2)), (float)(v + (_v.Height / 2.0 - p.Y) / (E.P.H * k2))); } _zoom = k; PlaceView(); }
        void Wheel(Point p, MouseEventArgs a) { if (E.P.Dur == 0) return; if ((ModifierKeys & Keys.Control) != 0) { SizeWheel(a.Delta); return; } ViewZoom(Kv * Math.Pow(1.18, a.Delta / 120.0), p); }

        // ── 고른 클립의 네모 ──
        /// <summary>판 위의 네모: 가운데 · 크기 · 각도(도)</summary>
        public struct Bx { public PointF C; public double W, H, A; public PointF At(double u, double v) { double a = A * Math.PI / 180, x = u * W, y = v * H; return new PointF((float)(C.X + x * Math.Cos(a) - y * Math.Sin(a)), (float)(C.Y + x * Math.Sin(a) + y * Math.Cos(a))); } public PointF[] Quad => new[] { At(-.5, -.5), At(.5, -.5), At(.5, .5), At(-.5, .5) }; public PointF Local(PointF p) { double a = -A * Math.PI / 180, x = p.X - C.X, y = p.Y - C.Y; return new PointF((float)(x * Math.Cos(a) - y * Math.Sin(a)), (float)(x * Math.Sin(a) + y * Math.Cos(a))); } public bool Has(PointF p, double m = 0) { var q = Local(p); return Math.Abs(q.X) <= W / 2 + m && Math.Abs(q.Y) <= H / 2 + m; } public SizeF Ext { get { double a = A * Math.PI / 180, c = Math.Abs(Math.Cos(a)), s = Math.Abs(Math.Sin(a)); return new SizeF((float)(W * c + H * s), (float)(W * s + H * c)); } } }
        public static long Lt(Clip c, long now) => Math.Max(0, Math.Min(c.Dur, now - c.Start));
        /// <summary>엔진이 그리는 자리와 같은 셈 (자르기 · 화면 맞춤 · 크기 · 회전)</summary>
        public static Bx BoxOf(Project P, Clip c, long now, RectangleF pic)
        {
            long t = Lt(c, now); double w = pic.Width, h = pic.Height, sw = P.W, sh = P.H, cw = 1, ch = 1; int fit = c.Fit; var m = P.MediaOf(c); if (c.Type == "title") { var z = TextBox(P, c.Text); sw = z.Width * w / P.W; sh = z.Height * h / P.H; fit = 4; } else { if (m != null && c.Type != "seq") { sw = Math.Max(1, m.W); sh = Math.Max(1, m.H); } cw = Math.Max(.01, 1 - c.Crop[0] - c.Crop[2]); ch = Math.Max(.01, 1 - c.Crop[1] - c.Crop[3]); }
            double k = fit == 1 ? Math.Max(w / (sw * cw), h / (sh * ch)) : fit == 3 ? h / P.H : fit == 4 ? 1 : Math.Min(w / (sw * cw), h / (sh * ch)), bw = sw * k * cw, bh = sh * k * ch; if (fit == 2) { bw = w; bh = h; } double s = Math.Max(.0001, c.Scale.At(t)); var b = new Bx { W = bw * s * Math.Max(.0001, c.SX.At(t)), H = bh * s * Math.Max(.0001, c.SY.At(t)), A = c.Rot.At(t), C = new PointF((float)(pic.X + w * (.5 + c.X.At(t))), (float)(pic.Y + h * (.5 + c.Y.At(t)))) }; if (c.Type == "title" && (c.Text.VAlign != 1 || c.Text.Hold)) b.C = b.At(!c.Text.Hold || c.Text.Align == 1 ? 0 : c.Text.Align == 0 ? .5 : -.5, c.Text.VAlign == 1 ? 0 : c.Text.VAlign == 0 ? .5 : -.5); return b;
        }
        static string _tk; static SizeF _tz; static readonly Bitmap _tb = new Bitmap(1, 1);
        /// <summary>글자가 차지하는 크기 (프로젝트의 점)</summary>
        static SizeF TextBox(Project P, TextS s) { if (s.Fancy) return FancyBox(P, s); string k = P.W + "|" + P.H + "|" + s.Font + "|" + s.Size + "|" + s.Bold + s.Italic + "|" + s.LineH + "|" + s.OutlineW + "|" + s.ShadowD + "|" + (s.Box >> 24) + "|" + s.BoxPad + "|" + s.MaxW + "|" + s.Spacing + "|" + s.Text; if (k == _tk) return _tz; float px = (float)Math.Max(4, s.Size / 100 * P.H), mw = (float)Math.Max(px, P.W * s.MaxW / 100); double ow = s.Outline >> 24 != 0 ? s.OutlineW / 100 * P.H : 0, sd = s.Shadow >> 24 != 0 ? s.ShadowD / 100 * P.H : 0, bp = s.Box >> 24 != 0 ? s.BoxPad / 100 * P.H : 0, pad = Math.Ceiling(Math.Max(Math.Max(ow * 1.5, bp), 2) + sd + px * .12); SizeF z; using (var g = Graphics.FromImage(_tb)) using (var ff = Fam(s.Font)) using (var f = new Font(ff, px, (s.Bold ? FontStyle.Bold : 0) | (s.Italic ? FontStyle.Italic : 0), GraphicsUnit.Pixel)) using (var sf = new StringFormat(StringFormat.GenericTypographic)) { g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; var q = g.MeasureString(s.Text == "" ? " " : s.Text, f, new SizeF(mw, 1e6f), sf, out _, out int lines); double lh = f.GetHeight(g) * (s.LineH > 0 ? s.LineH / 1.2 : 1); z = new SizeF((float)(q.Width + s.Spacing / 100 * px * Math.Max(0, s.Text.Length - 1) + pad * 2), (float)(lh * Math.Max(1, lines) + pad * 2)); } _tk = k; return _tz = z; }
        static string _fk; static SizeF _fz;
        /// <summary>꾸민 제목은 엔진이 잰 크기를 그대로 쓴다</summary>
        static SizeF FancyBox(Project P, TextS s) { var b = new System.Text.StringBuilder("["); s.Write(b); string j = b.ToString(1, b.Length - 1), k = P.W + "|" + P.H + "|" + j; if (k == _fk) return _fz; var z = new int[2]; if (En.en_text_size(j, P.W, P.H, z) != 0) return new SizeF(P.W * .3f, P.H * .1f); if (s.Band) z[0] = Math.Min(z[0], P.W); _fk = k; return _fz = new SizeF(z[0], z[1]); }
        static FontFamily Fam(string n) { try { return new FontFamily(n); } catch { return new FontFamily("Malgun Gothic"); } }
        bool Shown(Clip c) => c != null && c.Visual && c.Type != "adjust" && c.Start <= E.Now && c.End > E.Now && E.TrackOf(c) is Track t && !t.Hide; long NowC => E.P.Dur > 0 && E.Now >= E.P.Dur ? E.P.Dur - E.P.Frame : E.Now;
        /// <summary>손잡이를 붙일 클립</summary>
        public Clip Cur { get { if (E.Edition == Edition.Cuts || E.P.Dur == 0) return null; var c = E.One; return Shown(c) && !Ed.IsBlank(c) && !E.TrackOf(c).Lock ? c : null; } }
        /// <summary>그 자리에 보이는 클립들, 위에 있는 것부터</summary>
        public List<Clip> Layers(Point p) => E.P.Tracks.Where(t => t.Video && !t.Hide && !t.Lock).Reverse().Select(t => t.At(E.Now)).Where(c => Shown(c) && !Ed.IsBlank(c) && BoxOf(E.P, c, E.Now, PicR).Has(p)).ToList();

        void Guide(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; using (var b = new SolidBrush(Back)) g.FillRectangle(b, _v.ClientRectangle); if (E.P.Dur > 0 && E.Player != IntPtr.Zero) return; string h = E.Player == IntPtr.Zero ? "미리보기를 시작할 수 없습니다" : "여기에 영상을 놓으면 바로 자를 수 있어요", s = E.Player == IntPtr.Zero ? (En.LoadError ?? "") : "가운데 '지금' 선에 자를 곳을 맞추고 S 키 또는 가위를 누르세요"; int cy = _v.Height / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias; int w = Math.Min(T.Dpi(300), _v.Width - T.Dpi(40)), fh = T.Dpi(54); var fr = new Rectangle((_v.Width - w) / 2, cy - T.Dpi(84), w, fh); using (var p = Theme.RoundRect(fr, T.Dpi(8))) using (var b = new SolidBrush(Kit.Mix(Back, t.Text, .10))) { g.FillPath(b, p); for (int i = 0; i < 14; i++) using (var hb = new SolidBrush(Back)) { int x = fr.X + T.Dpi(8) + i * (w - T.Dpi(10)) / 14; g.FillRectangle(hb, x, fr.Y + T.Dpi(5), T.Dpi(8), T.Dpi(5)); g.FillRectangle(hb, x, fr.Bottom - T.Dpi(10), T.Dpi(8), T.Dpi(5)); } } using (var p = new Pen(t.Accent, T.Dpi(2))) g.DrawLine(p, _v.Width / 2, fr.Y - T.Dpi(12), _v.Width / 2, fr.Bottom + T.Dpi(12));
            TextRenderer.DrawText(g, I18n.T(h), t.Header, new Rectangle(0, cy, _v.Width, T.Fh(36)), t.Text, TextFormatFlags.HorizontalCenter); TextRenderer.DrawText(g, s == "" || E.Player == IntPtr.Zero ? s : I18n.F("가운데 '지금' 선에 자를 곳을 맞추고 {0} 키 또는 가위를 누르세요", Keymap.Of("split")), t.Font, new Rectangle(T.Dpi(16), cy + T.Fh(38), _v.Width - T.Dpi(32), T.Fh(60)), t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }
    }
}
