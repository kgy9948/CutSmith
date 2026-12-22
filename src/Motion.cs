// 부드러운 확대 · 이동: 미리보기에서 네모를 그리면 그곳으로 미끄러져 들어간다 (위치 · 크기 키프레임)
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
    public sealed partial class Ed
    {
        public static double MoveSec { get => Kit.GetNum("move.sec", 1); set => Kit.Set("move.sec", Math.Round(value, 2)); }
        static IEnumerable<P> Moves(Clip c) => new[] { c.Scale, c.X, c.Y, c.Rot };
        public static bool Moving(Clip c) => Moves(c).Any(p => p.Animated);
        /// <summary>움직임 점들의 시각 (클립 안)</summary>
        public static List<long> MoveKeys(Clip c) => Moves(c).Where(p => p.Animated).SelectMany(p => p.K.Select(k => k.T)).Distinct().OrderBy(t => t).ToList();
        static void Key(P p, long t, double v, long tol) { if (p.K == null) p.K = new List<Kf>(); p.K.RemoveAll(k => Math.Abs(k.T - t) <= tol); p.K.Add(new Kf { T = t, V = v, Ease = 1 }); p.K.Sort((a, b) => a.T.CompareTo(b.T)); }
        /// <summary>t0 에서 지금 모습을 잡아 두고, sec 초 동안 (s, x, y) 로 부드럽게 옮긴다. 그 사이에 있던 점은 지운다</summary>
        public void MoveTo(Clip c, long at, double sec, double s, double x, double y)
        {
            long tol = P.Frame / 2, t0 = Math.Max(0, Math.Min(P.Snap(at) - c.Start, c.Dur - P.Frame)), t1 = Math.Min(c.Dur, t0 + Math.Max(P.Frame, P.Snap((long)(sec * En.TPS)))); double s0 = c.Scale.At(t0), x0 = c.X.At(t0), y0 = c.Y.At(t0);
            Do("부드럽게 확대", () => { foreach (var q in new[] { new { p = c.Scale, a = s0, b = s }, new { p = c.X, a = x0, b = x }, new { p = c.Y, a = y0, b = y } }) { q.p.K?.RemoveAll(k => k.T > t0 && k.T < t1 + tol); Key(q.p, t0, q.a, tol); Key(q.p, t1, Math.Round(q.b, 5), tol); } });
        }
        /// <summary>지금 화면에서 고른 네모(0~1)가 화면을 가득 채우도록</summary>
        public void ZoomTo(Clip c, long at, double sec, RectangleF r) { long t = Math.Max(0, Math.Min(P.Snap(at) - c.Start, c.Dur)); double k = 1 / Math.Max(.05, Math.Max(r.Width, r.Height)), cx = r.X + r.Width / 2 - .5, cy = r.Y + r.Height / 2 - .5; MoveTo(c, at, sec, c.Scale.At(t) * k, (c.X.At(t) - cx) * k, (c.Y.At(t) - cy) * k); }
        public void ClearMoves(Clip c) => Do("움직임 지우기", () => { long t = _now - c.Start; foreach (var p in Moves(c)) if (p.Animated) { p.V = p.K[0].V; p.K = null; } });
        public void MoveKey(Clip c) => Do("움직임 점", () => { long t = Math.Max(0, Math.Min(P.Snap(_now) - c.Start, c.Dur)), tol = P.Frame / 2; if (MoveKeys(c).Any(k => Math.Abs(k - t) <= tol)) { foreach (var p in Moves(c)) if (p.Animated) { double v = p.At(t); p.K.RemoveAll(k => Math.Abs(k.T - t) <= tol); if (p.K.Count == 0) { p.K = null; p.V = v; } } } else foreach (var p in new[] { c.Scale, c.X, c.Y }) Key(p, t, p.At(t), tol); });
    }
    /// <summary>미리보기 위에 떠서 확대할 네모를 고르는 판 (비율은 화면과 같게)</summary>
    sealed class ZoomPick : Control
    {
        readonly Bitmap _b; Point _a; Rectangle _r; bool _d; public Action<RectangleF> Done; Rectangle _v; public bool Aspect = true;
        public ZoomPick(Bitmap b, Rectangle view) { _b = b; _v = view; Cursor = Cursors.Cross; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); }
        protected override void Dispose(bool d) { if (d) _b?.Dispose(); base.Dispose(d); }
        void End(RectangleF r) { var f = Done; Done = null; f?.Invoke(r); }
        protected override bool IsInputKey(Keys k) => k == Keys.Escape || base.IsInputKey(k); protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) End(RectangleF.Empty); } protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); if (!_d && !DevShot.On) End(RectangleF.Empty); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) { End(RectangleF.Empty); return; } _d = true; _a = new Point(Math.Max(_v.X, Math.Min(_v.Right, e.X)), Math.Max(_v.Y, Math.Min(_v.Bottom, e.Y))); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_d) return; if (!Aspect) { int X = Math.Max(_v.X, Math.Min(_v.Right, e.X)), Y = Math.Max(_v.Y, Math.Min(_v.Bottom, e.Y)); _r = Rectangle.FromLTRB(Math.Min(X, _a.X), Math.Min(Y, _a.Y), Math.Max(X, _a.X), Math.Max(Y, _a.Y)); Invalidate(); return; } double asp = _v.Width / (double)_v.Height; int sx = e.X < _a.X ? -1 : 1, sy = e.Y < _a.Y ? -1 : 1; double w = Math.Max(Math.Abs(e.X - _a.X), Math.Abs(e.Y - _a.Y) * asp); w = Math.Min(w, Math.Min(sx > 0 ? _v.Right - _a.X : _a.X - _v.X, (sy > 0 ? _v.Bottom - _a.Y : _a.Y - _v.Y) * asp)); int W = (int)w, H = (int)(w / asp); _r = new Rectangle(sx > 0 ? _a.X : _a.X - W, sy > 0 ? _a.Y : _a.Y - H, W, H); Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) { _d = false; if (_r.Width < T.Dpi(Aspect ? 24 : 10) || _r.Height < T.Dpi(8)) { _r = Rectangle.Empty; Invalidate(); return; } End(new RectangleF((_r.X - _v.X) / (float)_v.Width, (_r.Y - _v.Y) / (float)_v.Height, _r.Width / (float)_v.Width, _r.Height / (float)_v.Height)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Color.Black); if (_b != null) g.DrawImage(_b, _v); using (var rg = new Region(_v)) { if (_r.Width > 0) rg.Exclude(_r); using (var b = new SolidBrush(Color.FromArgb(130, 0, 0, 0))) g.FillRegion(b, rg); } if (_r.Width > 0) using (var p = new Pen(T.Cur.Accent, T.Dpi(2))) g.DrawRectangle(p, _r);
            string s = I18n.T(Aspect ? "확대할 곳을 네모로 그리세요 (Esc 취소)" : "따라갈 곳을 네모로 그리세요 (Esc 취소)"); var z = TextRenderer.MeasureText(s, T.Cur.Font); var q = new Rectangle((Width - z.Width) / 2 - T.Dpi(12), T.Dpi(12), z.Width + T.Dpi(24), z.Height + T.Dpi(12)); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(q, q.Height / 2f)) using (var b = new SolidBrush(Color.FromArgb(215, 20, 20, 24))) g.FillPath(b, p); TextRenderer.DrawText(g, s, T.Cur.Font, q, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
    public sealed partial class Preview
    {
        /// <summary>지금 화면에서 네모를 고르게 한다</summary>
        public void PickZoom(Action<RectangleF> done, bool aspect = true)
        {
            if (E.P.Dur == 0 || E.Player == IntPtr.Zero) return; E.Pause(); double k = Math.Min(Width / (double)E.P.W, Height / (double)E.P.H); int w = Math.Max(16, (int)(E.P.W * k)) & ~1, h = Math.Max(16, (int)(E.P.H * k)) & ~1; var b = MainForm.Frame(E, E.Now, w, h); ZoomPick z = null; z = new ZoomPick(b, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h)) { Dock = DockStyle.Fill, Aspect = aspect, Done = r => { BeginInvoke(new Action(() => { Controls.Remove(z); z.Dispose(); if (r.Width > 0) done(r); })); } }; Controls.Add(z); z.BringToFront(); z.Focus();
        }
    }
    public sealed partial class Inspector
    {
        public Action<Action<RectangleF>> PickZoom; public Action<long> PickPen;
        void MoveCard(FlowLayoutPanel f, long id) => Card(f, "move", "부드러운 확대 · 이동", k =>
        {
            Clip C() => E.P.Find(id, out _); bool Here(Clip c) { if (c == null) return false; if (E.Now < c.Start || E.Now >= c.End) { E.Say(I18n.T("지금 선을 이 클립 위에 놓아 주세요.")); return false; } return true; }
            TButton B(string s, string ic, Action<Clip> a, BtnKind kd = BtnKind.Normal) { var b = new TButton(s, kd, ic) { AutoWidth = false, Width = InW, Margin = new Padding(0, 0, 0, T.Dpi(5)) }; b.Click += (x, y) => { var c = C(); if (Here(c)) a(c); }; KitForm.Full(k, b); return b; }
            B("확대할 곳 그리기", "\uE71E", c => PickZoom?.Invoke(r => { var x = C(); if (x != null) { E.ZoomTo(x, E.Now, Ed.MoveSec, r); E.Say(I18n.T("지금 선부터 그 자리로 부드럽게 확대합니다.")); } }), BtnKind.Primary); B("원래 크기로 돌아오기", "\uE71F", c => E.MoveTo(c, E.Now, Ed.MoveSec, 1, 0, 0));
            var d = new Dial("움직이는 시간", .1, 8, 1, Sec, InW, .1, 1.8) { Value = Ed.MoveSec }; d.Set = v => Ed.MoveSec = v; KitForm.Full(k, d); B("천천히 다가가기 (클립 내내)", "\uE8A3", c => E.MoveTo(c, c.Start, c.Dur / (double)En.TPS, c.Scale.At(0) * 1.18, c.X.At(0) * 1.18, c.Y.At(0) * 1.18));
            var nav = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = false }; TButton N(string s, Action<Clip> a) { var b = new TButton(s) { Margin = new Padding(0, 0, T.Dpi(5), 0) }; b.Click += (x, y) => { var c = C(); if (c != null) a(c); }; nav.Controls.Add(b); return b; }
            N("◀", c => { var t = Ed.MoveKeys(c).Where(q => q + c.Start < E.Now - E.P.Frame / 2).DefaultIfEmpty(-1).Last(); if (t >= 0) E.Seek(c.Start + t); }); var dot = N("◆", c => { if (Here(c)) E.MoveKey(c); }); N("▶", c => { var t = Ed.MoveKeys(c).Where(q => q + c.Start > E.Now + E.P.Frame / 2).DefaultIfEmpty(-1).First(); if (t >= 0) E.Seek(Math.Min(c.Start + t, c.End - E.P.Frame)); }); N("지우기", E.ClearMoves); KitForm.Full(k, nav); var l = KitForm.Sub(""); l.MaximumSize = new Size(InW, 0); KitForm.Full(k, l);
            _live.Add(() => { var c = C(); if (c == null) return; var ks = Ed.MoveKeys(c); long t = E.Now - c.Start; dot.Text = ks.Any(q => Math.Abs(q - t) <= E.P.Frame / 2) ? "◆" : "◇"; string s = ks.Count == 0 ? I18n.T("◇ 는 지금 선에 움직임 점을 넣습니다. 점이 있으면 크기 · 위치를 바꿀 때마다 그 자리에 점이 생기고 사이는 부드럽게 이어집니다.") : I18n.F("움직임 점 {0}개", ks.Count); if (l.Text != s) l.Text = s; });
        });
    }
}
