// 왼쪽 미디어 선반과 가운데 미리보기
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
    /// <summary>프로젝트에 넣은 파일들. 두 번 누르면 끝에 이어 붙이고, 끌어다 원하는 자리에 놓는다</summary>
    public sealed class MediaList : Control
    {
        readonly Ed E; int _sy, _hot = -1; readonly HashSet<int> _sel = new HashSet<int>(); Point _d0; bool _down; public Action Import; public Action<string[]> FilesDropped; bool _drop;
        public MediaList(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = T.Cur.Window; Font = T.Cur.Font; Dock = DockStyle.Fill; AllowDrop = true; E.Changed += Re; Cache.Updated += Bg; Cache.ProxyChanged += Bg; }
        protected override void Dispose(bool d) { E.Changed -= Re; Cache.Updated -= Bg; Cache.ProxyChanged -= Bg; base.Dispose(d); }
        void Re() { if (!IsDisposed) Invalidate(); } void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Invalidate)); } catch { } }
        int RowH => T.Dpi(62); int Total => E.P.Media.Count * RowH + T.Dpi(8);
        int IndexAt(Point p) { int i = (p.Y + _sy - T.Dpi(4)) / RowH; return p.Y + _sy >= T.Dpi(4) && i >= 0 && i < E.P.Media.Count ? i : -1; }
        public List<Media> Selected => E.P.Media.Where(m => _sel.Contains(m.Id)).ToList();
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); int i = IndexAt(e.Location); if (i >= 0) { int id = E.P.Media[i].Id; if ((ModifierKeys & Keys.Control) != 0) { if (!_sel.Remove(id)) _sel.Add(id); } else if (!_sel.Contains(id)) { _sel.Clear(); _sel.Add(id); } } else _sel.Clear(); _d0 = e.Location; _down = i >= 0 && e.Button == MouseButtons.Left; Invalidate(); if (e.Button == MouseButtons.Right) Menu(e.Location); else if (i < 0 && E.P.Media.Count == 0) Import?.Invoke(); base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (_down && Math.Abs(e.X - _d0.X) + Math.Abs(e.Y - _d0.Y) > T.Dpi(6)) { _down = false; DoDragDrop(new DataObject("EditNow.Media", Selected.Select(m => m.Id).ToArray()), DragDropEffects.Copy); return; } int h = IndexAt(e.Location); if (h != _hot) { _hot = h; Invalidate(); } Cursor = E.P.Media.Count == 0 ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; base.OnMouseUp(e); } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { int i = IndexAt(e.Location); if (i >= 0) Append(new List<Media> { E.P.Media[i] }); base.OnMouseDoubleClick(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { _sy = Math.Max(0, Math.Min(Math.Max(0, Total - Height), _sy - e.Delta / 2)); Invalidate(); }
        protected override void OnDragEnter(DragEventArgs e) { bool f = e.Data.GetDataPresent(DataFormats.FileDrop); e.Effect = f ? DragDropEffects.Copy : DragDropEffects.None; _drop = f; Invalidate(); base.OnDragEnter(e); } protected override void OnDragLeave(EventArgs e) { _drop = false; Invalidate(); base.OnDragLeave(e); }
        protected override void OnDragDrop(DragEventArgs e) { _drop = false; Invalidate(); if (e.Data.GetData(DataFormats.FileDrop) is string[] f) FilesDropped?.Invoke(f); base.OnDragDrop(e); }
        void Append(List<Media> ms) => E.Do("이어 붙이기", () => E.PutMedia(ms, -1));
        void Menu(Point p)
        {
            var ms = Selected; var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font }; void A(string s, Action a, bool en = true) { var it = new ToolStripMenuItem(I18n.T(s)) { Enabled = en }; it.Click += (x, y) => a(); m.Items.Add(it); }
            A("파일 가져오기…", () => Import?.Invoke()); if (ms.Count > 0)
            {
                m.Items.Add(new ToolStripSeparator()); A("끝에 이어 붙이기", () => Append(ms)); A("지금 선 자리에 넣기", () => E.Do("넣기", () => { long at = E.P.Snap(E.Now); int i = E.P.Main.Clips.Count(c => c.Start + c.Dur / 2 < at); E.PutMedia(ms, i); })); if (ms.Count == 1 && ms[0].Kind == "video") A("프로젝트 규격을 이 영상에 맞추기", () => E.Do("프로젝트 규격", () => E.UseFormat(ms[0]))); m.Items.Add(new ToolStripSeparator());
                var vs = ms.Where(x => x.Kind == "video").ToList(); if (vs.Any(v => Cache.ProxyState(v)?.Error == null && Cache.ProxyState(v) != null)) A("프록시 만들기 멈춤", () => vs.ForEach(Cache.CancelProxy)); else if (vs.Any(v => Cache.ProxyOf(v) == null)) A("프록시 만들기 (가벼운 미리보기)", () => vs.ForEach(Cache.MakeProxy)); if (vs.Any(v => Cache.ProxyOf(v) != null)) A("프록시 지우기", () => { vs.ForEach(Cache.DeleteProxy); });
                A("탐색기에서 보기", () => Kit.Reveal(ms[0].Path)); if (ms.Count == 1 && ms[0].Missing) A("파일 다시 연결…", () => Relink(ms[0])); m.Items.Add(new ToolStripSeparator()); A("프로젝트에서 빼기", () => { int n = E.P.Tracks.SelectMany(t => t.Clips).Count(c => ms.Any(x => x.Id == c.Media)); if (n == 0 || Dialogs.Confirm(FindForm(), I18n.F("타임라인의 클립 {0}개도 함께 사라집니다. 원본 파일은 지우지 않습니다.", n), "빼기")) E.RemoveMedia(ms); });
            }
            m.Show(this, p);
        }
        public void Relink(Media m) { using (var d = new OpenFileDialog { Title = I18n.T("파일 다시 연결"), FileName = m.Name }) if (d.ShowDialog(FindForm()) == DialogResult.OK) { var n = Media.Probe(d.FileName); if (n == null) { Dialogs.Error(FindForm(), "열 수 없는 파일입니다."); return; } E.Do("파일 다시 연결", () => { int id = m.Id; int i = E.P.Media.FindIndex(x => x.Id == id); n.Id = id; E.P.Media[i] = n; }); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; _sy = Math.Max(0, Math.Min(_sy, Math.Max(0, Total - Height))); int w = Width;
            if (E.P.Media.Count == 0) { var r = new Rectangle(T.Dpi(14), T.Dpi(8), w - T.Dpi(28), Math.Min(T.Dpi(170), Height - T.Dpi(20))); using (var p = new Pen(_drop ? t.Accent : t.Border, T.Dpi(2)) { DashStyle = DashStyle.Dash }) using (var pa = Theme.RoundRect(r, T.Dpi(10))) g.DrawPath(p, pa); TextRenderer.DrawText(g, "\uE8B5", new Font(GlyphBar.MdlName, 20 * T.UiScale * T.MonScale), new Rectangle(r.X, r.Y + T.Dpi(18), r.Width, r.Height / 3), t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); TextRenderer.DrawText(g, I18n.T("영상을 끌어다 놓거나\n눌러서 고르세요"), t.Font, new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2 - T.Dpi(10)), t.SubText, TextFormatFlags.HorizontalCenter); return; }
            for (int i = 0; i < E.P.Media.Count; i++)
            {
                int y = T.Dpi(4) + i * RowH - _sy; if (y > Height || y + RowH < 0) continue; var m = E.P.Media[i]; var r = new Rectangle(T.Dpi(8), y, w - T.Dpi(16), RowH - T.Dpi(4)); bool s = _sel.Contains(m.Id); if (s || i == _hot) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var b = new SolidBrush(s ? Kit.Mix(t.Window, t.Accent, .22) : t.Hover)) g.FillPath(b, p);
                int th = r.Height - T.Dpi(12), tw = th * 16 / 9; var tr = new Rectangle(r.X + T.Dpi(6), r.Y + T.Dpi(6), tw, th); using (var p = Theme.RoundRect(tr, T.Dpi(4))) { using (var b = new SolidBrush(Kit.Mix(t.Surface, Color.Black, .5))) g.FillPath(b, p); var st = g.Save(); g.SetClip(p); var bm = m.Missing ? null : m.Video ? Cache.Thumb(m, m.Kind == "image" ? 0 : Math.Min(m.Dur / 5, En.TPS * 10), th) : null; if (bm != null) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; double k = Math.Max(tw / (double)bm.Width, th / (double)bm.Height); if (bm.Width < bm.Height) k = th / (double)bm.Height; int bw = (int)(bm.Width * k), bh = (int)(bm.Height * k); g.DrawImage(bm, new Rectangle(tr.X + (tw - bw) / 2, tr.Y + (th - bh) / 2, bw, bh)); } else TextRenderer.DrawText(g, m.Missing ? "\uE783" : m.Kind == "audio" ? "\uE8D6" : "\uE714", GlyphBar.Glyph, tr, m.Missing ? t.Danger : Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); g.Restore(st); }
                using (var b = new SolidBrush(TimelineView.Tint(new Clip { Media = m.Id, Type = m.Kind }))) g.FillRectangle(b, tr.X, tr.Bottom - T.Dpi(3), tw, T.Dpi(3)); int x = tr.Right + T.Dpi(9), rw = r.Right - x - T.Dpi(6); TextRenderer.DrawText(g, m.Name, t.Font, new Rectangle(x, r.Y + T.Dpi(8), rw, T.Fh(18)), m.Missing ? t.Danger : t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                var pj = Cache.ProxyState(m); string sub = m.Missing ? I18n.T("파일을 찾을 수 없음") : pj != null ? (pj.Error != null ? I18n.T("프록시 실패") : I18n.F("프록시 만드는 중 {0}%", (int)(pj.P * 100))) : (m.Dur > 0 ? Dur(m.Dur) + " · " : "") + (m.Video ? m.H + "p" + (m.Kind == "image" ? "" : " " + (m.Fn / (double)m.Fd).ToString("0.##")) : m.ACodec.ToUpperInvariant()) + (Cache.ProxyOf(m) != null ? " · " + I18n.T("프록시") : ""); TextRenderer.DrawText(g, sub, t.Small, new Rectangle(x, r.Y + T.Dpi(9) + T.Fh(18), rw, T.Fh(16)), t.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); if (pj != null && pj.Error == null) using (var b = new SolidBrush(t.Accent)) g.FillRectangle(b, x, r.Bottom - T.Dpi(4), (int)(rw * pj.P), T.Dpi(2));
            }
            if (Total > Height) { int bh = Math.Max(T.Dpi(24), Height * Height / Total), by = (int)((Height - bh) * (_sy / (double)(Total - Height))); using (var b = new SolidBrush(Color.FromArgb(90, t.SubText))) g.FillRectangle(b, w - T.Dpi(5), by, T.Dpi(3), bh); }
        }
        public static string Dur(long t) { long s = (long)Math.Round(t / (double)En.TPS); return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}"; }
    }

    /// <summary>엔진이 그리는 화면. 빈 프로젝트일 때만 안내 글을 우리가 그린다</summary>
    public sealed class Preview : Control
    {
        readonly Ed E; readonly Surface _s; Form _full; static IntPtr _at; public Action Import; public Action<string[]> FilesDropped;
        sealed class Surface : Control { public Surface() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.Selectable, true); } protected override void OnPaintBackground(PaintEventArgs e) { } protected override void OnPaint(PaintEventArgs e) { } }
        public Preview(Ed e)
        {
            E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Back; Dock = DockStyle.Fill; AllowDrop = true; _s = new Surface { Dock = DockStyle.Fill, Visible = false, AllowDrop = true }; Controls.Add(_s); _s.Resize += (s, a) => Attach(); _s.HandleCreated += (s, a) => Attach(); _s.MouseDown += (s, a) => { Focus(); if (a.Button == MouseButtons.Left && a.Clicks == 1) E.Toggle(); }; _s.DoubleClick += (s, a) => Full(); foreach (Control c in new Control[] { this, _s }) { c.DragEnter += (s, a) => a.Effect = a.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; c.DragDrop += (s, a) => { if (a.Data.GetData(DataFormats.FileDrop) is string[] f) FilesDropped?.Invoke(f); }; }
            Click += (s, a) => { if (E.P.Dur == 0) Import?.Invoke(); }; E.Changed += Sync; E.Reopened += Attach; Sync();
        }
        static Color Back => T.Cur.Dark ? Color.FromArgb(14, 14, 18) : Color.FromArgb(226, 228, 234);
        protected override void Dispose(bool d) { if (d) { E.Changed -= Sync; E.Reopened -= Attach; if (E.Player != IntPtr.Zero && _s.IsHandleCreated && _at == _s.Handle) { En.en_attach(E.Player, IntPtr.Zero, 0, 0, 0); _at = IntPtr.Zero; } } base.Dispose(d); }
        void Sync() { if (IsDisposed) return; bool v = E.P.Dur > 0 && E.Player != IntPtr.Zero; if (_s.Visible != v) { _s.Visible = v; Attach(); } Cursor = E.P.Dur == 0 ? Cursors.Hand : Cursors.Default; if (!v) Invalidate(); }
        public void Attach() { if (E.Player == IntPtr.Zero || !_s.IsHandleCreated || !_s.Visible) return; _at = _s.Handle; En.en_attach(E.Player, _s.Handle, Math.Max(2, _s.Width), Math.Max(2, _s.Height), (uint)(_full != null ? Color.Black : Back).ToArgb()); }
        /// <summary>전체 화면으로 보기 · 돌아오기</summary>
        public void Full()
        {
            if (E.P.Dur == 0) return; if (_full != null) { var f = _full; _full = null; _s.Parent = this; f.Close(); Attach(); return; } _full = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Screen.FromControl(this).Bounds, BackColor = Color.Black, ShowInTaskbar = false, KeyPreview = true, Owner = FindForm() }; _full.KeyDown += (s, a) => { if (a.KeyCode == Keys.Escape || a.KeyCode == Keys.F11) { a.Handled = true; Full(); } else if (a.KeyCode == Keys.Space) E.Toggle(); else if (a.KeyCode == Keys.Left) E.Step(-1); else if (a.KeyCode == Keys.Right) E.Step(1); }; _full.FormClosing += (s, a) => { if (_full != null) { _full = null; _s.Parent = this; Attach(); } }; _full.Show(); _s.Parent = _full; Attach(); _full.Activate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; using (var b = new SolidBrush(Back)) g.FillRectangle(b, ClientRectangle); if (E.P.Dur > 0 && E.Player != IntPtr.Zero) return; string h = E.Player == IntPtr.Zero ? "미리보기를 시작할 수 없습니다" : "여기에 영상을 놓으면 바로 자를 수 있어요", s = E.Player == IntPtr.Zero ? (En.LoadError ?? "") : "가운데 '지금' 선에 자를 곳을 맞추고 S 키 또는 가위를 누르세요"; int cy = Height / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias; int w = Math.Min(T.Dpi(300), Width - T.Dpi(40)), fh = T.Dpi(54); var fr = new Rectangle((Width - w) / 2, cy - T.Dpi(84), w, fh); using (var p = Theme.RoundRect(fr, T.Dpi(8))) using (var b = new SolidBrush(Kit.Mix(Back, t.Text, .10))) { g.FillPath(b, p); for (int i = 0; i < 14; i++) using (var hb = new SolidBrush(Back)) { int x = fr.X + T.Dpi(8) + i * (w - T.Dpi(10)) / 14; g.FillRectangle(hb, x, fr.Y + T.Dpi(5), T.Dpi(8), T.Dpi(5)); g.FillRectangle(hb, x, fr.Bottom - T.Dpi(10), T.Dpi(8), T.Dpi(5)); } } using (var p = new Pen(t.Accent, T.Dpi(2))) g.DrawLine(p, Width / 2, fr.Y - T.Dpi(12), Width / 2, fr.Bottom + T.Dpi(12));
            TextRenderer.DrawText(g, I18n.T(h), t.Header, new Rectangle(0, cy, Width, T.Fh(36)), t.Text, TextFormatFlags.HorizontalCenter); TextRenderer.DrawText(g, I18n.T(s), t.Font, new Rectangle(T.Dpi(16), cy + T.Fh(38), Width - T.Dpi(32), T.Fh(60)), t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }
    }
}
