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
        // 담은 장면은 아래 캡처 모음에 따로 보인다
        List<Media> _ms; List<Media> Ms => _ms ?? (_ms = E.P.Media.Where(m => m.Still == null).ToList()); void Re() { _ms = null; if (!IsDisposed) Invalidate(); } void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Invalidate)); } catch { } }
        public static bool Grid { get => Kit.GetBool("media.grid", true); set => Kit.Set("media.grid", value); }
        int Cols => Grid ? Math.Max(1, (Width - T.Dpi(12)) / T.Dpi(110)) : 1; int CellW => (Width - T.Dpi(12)) / Cols; int ThumbH => Grid ? (CellW - T.Dpi(12)) * 9 / 16 : T.Dpi(50); int RowH => Grid ? ThumbH + T.Fh(42) : T.Dpi(62); int RowsN => (Ms.Count + Cols - 1) / Cols; int Total => RowsN * RowH + T.Dpi(8); double _su = -1;
        public Rectangle CellOf(int i) => new Rectangle(T.Dpi(6) + i % Cols * CellW, T.Dpi(4) + i / Cols * RowH - _sy, CellW - T.Dpi(3), RowH - T.Dpi(4)); Rectangle PicOf(Rectangle r) => Grid ? new Rectangle(r.X + T.Dpi(4), r.Y + T.Dpi(4), r.Width - T.Dpi(8), ThumbH) : new Rectangle(r.X + T.Dpi(6), r.Y + T.Dpi(6), (r.Height - T.Dpi(12)) * 16 / 9, r.Height - T.Dpi(12)); public Rectangle PlusOf(int i) { var p = PicOf(CellOf(i)); int s = T.Dpi(24); return new Rectangle(p.Right - s - T.Dpi(3), p.Bottom - s - T.Dpi(5), s, s); }
        int IndexAt(Point p) { for (int i = 0; i < Ms.Count; i++) if (CellOf(i).Contains(p)) return i; return -1; }
        public List<Media> Selected => Ms.Where(m => _sel.Contains(m.Id)).ToList();
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); int i = IndexAt(e.Location); if (i >= 0 && e.Button == MouseButtons.Left && e.Clicks == 1 && PlusOf(i).Contains(e.Location) && !Ms[i].Missing) { Append(new List<Media> { Ms[i] }); return; } if (i >= 0) { int id = Ms[i].Id; if ((ModifierKeys & Keys.Control) != 0) { if (!_sel.Remove(id)) _sel.Add(id); } else if (!_sel.Contains(id)) { _sel.Clear(); _sel.Add(id); } } else _sel.Clear(); _d0 = e.Location; _down = i >= 0 && e.Button == MouseButtons.Left; Invalidate(); if (e.Button == MouseButtons.Right) Menu(e.Location); else if (i < 0 && Ms.Count == 0) Import?.Invoke(); base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (_down && Math.Abs(e.X - _d0.X) + Math.Abs(e.Y - _d0.Y) > T.Dpi(6)) { _down = false; DoDragDrop(new DataObject("CutSmith.Media", Selected.Select(m => m.Id).ToArray()), DragDropEffects.Copy); return; } int h = IndexAt(e.Location); double su = -1; if (h >= 0 && Ms[h].Kind == "video") { var pr = PicOf(CellOf(h)); if (pr.Contains(e.Location)) su = Math.Floor((e.X - pr.X) * 16.0 / Math.Max(1, pr.Width)) / 16; } if (h != _hot || su != _su) { _hot = h; _su = su; Invalidate(); } Cursor = Ms.Count == 0 ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; base.OnMouseUp(e); } protected override void OnMouseLeave(EventArgs e) { _hot = -1; _su = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { int i = IndexAt(e.Location); if (i >= 0 && !PlusOf(i).Contains(e.Location)) Append(new List<Media> { Ms[i] }); base.OnMouseDoubleClick(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { _sy = Math.Max(0, Math.Min(Math.Max(0, Total - Height), _sy - e.Delta / 2)); Invalidate(); }
        protected override void OnDragEnter(DragEventArgs e) { bool f = e.Data.GetDataPresent(DataFormats.FileDrop); e.Effect = f ? DragDropEffects.Copy : DragDropEffects.None; _drop = f; Invalidate(); base.OnDragEnter(e); } protected override void OnDragLeave(EventArgs e) { _drop = false; Invalidate(); base.OnDragLeave(e); }
        protected override void OnDragDrop(DragEventArgs e) { _drop = false; Invalidate(); if (e.Data.GetData(DataFormats.FileDrop) is string[] f) FilesDropped?.Invoke(f); base.OnDragDrop(e); }
        void Append(List<Media> ms) => E.Do("이어 붙이기", () => E.PutMedia(ms, -1));
        void Menu(Point p)
        {
            var ms = Selected; var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font }; void A(string s, Action a, bool en = true) { var it = new ToolStripMenuItem(I18n.T(s)) { Enabled = en }; it.Click += (x, y) => a(); m.Items.Add(it); }
            A("파일 가져오기…", () => Import?.Invoke()); if (ms.Count > 0)
            {
                m.Items.Add(new ToolStripSeparator()); if (E.Edition != Edition.Cuts && ms.Count == 1) A("원본에서 골라 넣기…", () => (FindForm() as MainForm)?.OpenSource(ms[0])); if (E.Edition != Edition.Cuts && ms.Count == 1 && E.One?.Type == "video" && ms[0].Kind == "video") A("고른 클립의 다른 테이크로 담기", () => E.AddTake(E.One, ms[0])); A("끝에 이어 붙이기", () => Append(ms)); A("지금 선 자리에 넣기", () => E.Do("넣기", () => { long at = E.P.Snap(E.Now); int i = E.P.Main.Clips.Count(c => c.Start + c.Dur / 2 < at); E.PutMedia(ms, i); })); if (ms.Count == 1 && ms[0].Kind == "video") A("프로젝트 규격을 이 영상에 맞추기", () => E.Do("프로젝트 규격", () => E.UseFormat(ms[0]))); m.Items.Add(new ToolStripSeparator());
                var vs = ms.Where(x => x.Kind == "video").ToList(); if (vs.Any(v => Cache.ProxyState(v)?.Error == null && Cache.ProxyState(v) != null)) A("프록시 만들기 멈춤", () => vs.ForEach(Cache.CancelProxy)); else if (vs.Any(v => Cache.ProxyOf(v) == null)) A("프록시 만들기 (가벼운 미리보기)", () => vs.ForEach(Cache.MakeProxy)); if (vs.Any(v => Cache.ProxyOf(v) != null)) A("프록시 지우기", () => { vs.ForEach(Cache.DeleteProxy); });
                A("탐색기에서 보기", () => Kit.Reveal(ms[0].Path)); if (ms.Count == 1 && ms[0].Missing) A("파일 다시 연결…", () => Relink(ms[0])); m.Items.Add(new ToolStripSeparator()); A("프로젝트에서 빼기", () => { int n = E.P.Tracks.SelectMany(t => t.Clips).Count(c => ms.Any(x => x.Id == c.Media)); if (n == 0 || Dialogs.Confirm(FindForm(), I18n.F("타임라인의 클립 {0}개도 함께 사라집니다. 원본 파일은 지우지 않습니다.", n), "빼기")) E.RemoveMedia(ms); });
            }
            m.Show(this, p);
        }
        public void Relink(Media m) { using (var d = new OpenFileDialog { Title = I18n.T("파일 다시 연결"), FileName = m.Name }) if (d.ShowDialog(FindForm()) == DialogResult.OK) { var n = Media.Probe(d.FileName); if (n == null) { Dialogs.Error(FindForm(), "열 수 없는 파일입니다."); return; } E.Do("파일 다시 연결", () => { int id = m.Id; int i = E.P.Media.FindIndex(x => x.Id == id); n.Id = id; E.P.Media[i] = n; }); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; _sy = Math.Max(0, Math.Min(_sy, Math.Max(0, Total - Height))); int w = Width;
            if (Ms.Count == 0) { var r = new Rectangle(T.Dpi(12), T.Dpi(8), w - T.Dpi(24), Math.Max(T.Dpi(120), Height - T.Dpi(20))); using (var p = new Pen(_drop ? t.Accent : t.Border, T.Dpi(2)) { DashStyle = DashStyle.Dash }) using (var pa = Theme.RoundRect(r, T.Dpi(12))) { if (_drop) using (var bb = new SolidBrush(Kit.Mix(t.Window, t.Accent, .12))) g.FillPath(bb, pa); g.DrawPath(p, pa); } int cy = r.Y + r.Height / 2; using (var gf = new Font(GlyphBar.MdlName, 24 * T.UiScale * T.MonScale)) TextRenderer.DrawText(g, "\uE8B5", gf, new Rectangle(r.X, cy - T.Dpi(70), r.Width, T.Dpi(48)), _drop ? t.Accent : t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); TextRenderer.DrawText(g, I18n.T("영상 · 사진 · 소리를\n여기에 놓거나 누르세요"), t.Font, new Rectangle(r.X + T.Dpi(6), cy - T.Dpi(10), r.Width - T.Dpi(12), T.Fh(60)), t.Text, TextFormatFlags.HorizontalCenter); return; }
            for (int i = 0; i < Ms.Count; i++)
            {
                var r = CellOf(i); if (r.Y > Height || r.Bottom < 0) continue; var m = Ms[i]; bool s = _sel.Contains(m.Id); if (s || i == _hot) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var b = new SolidBrush(s ? Kit.Mix(t.Window, t.Accent, .22) : t.Hover)) g.FillPath(b, p);
                var tr = PicOf(r); int th = tr.Height, tw = tr.Width; bool sc = i == _hot && _su >= 0; using (var p = Theme.RoundRect(tr, T.Dpi(5))) { using (var b = new SolidBrush(Kit.Mix(t.Surface, Color.Black, .5))) g.FillPath(b, p); var st = g.Save(); g.SetClip(p, CombineMode.Intersect); long at = m.Kind == "image" ? 0 : Math.Min(m.Dur / 5, En.TPS * 10); var bm = m.Missing || !m.Video ? null : (sc ? Cache.Thumb(m, (long)(_su * m.Dur), th) : null) ?? Cache.Thumb(m, at, th); if (bm != null) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; double k = Math.Max(tw / (double)bm.Width, th / (double)bm.Height); if (bm.Width < bm.Height) k = th / (double)bm.Height; int bw = (int)Math.Ceiling(bm.Width * k), bh = (int)Math.Ceiling(bm.Height * k); g.DrawImage(bm, new Rectangle(tr.X + (tw - bw) / 2, tr.Y + (th - bh) / 2, bw, bh)); } else TextRenderer.DrawText(g, m.Missing ? "\uE783" : m.Kind == "audio" ? "\uE8D6" : "\uE714", GlyphBar.Glyph, tr, m.Missing ? t.Danger : Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); if (sc) using (var pn = new Pen(t.Accent, T.Dpi(2))) { int sx = tr.X + (int)(_su * tw); g.DrawLine(pn, sx, tr.Y, sx, tr.Bottom); } using (var b = new SolidBrush(TimelineView.Tint(new Clip { Media = m.Id, Type = m.Kind }))) g.FillRectangle(b, tr.X, tr.Bottom - T.Dpi(3), tw, T.Dpi(3)); g.Restore(st); }
                if (Grid && m.Dur > 0) { string d = Dur(m.Dur); var z = TextRenderer.MeasureText(g, d, t.Small, Size.Empty, TextFormatFlags.NoPadding); var q = new Rectangle(tr.X + T.Dpi(4), tr.Y + T.Dpi(4), z.Width + T.Dpi(6), z.Height); using (var b = new SolidBrush(Color.FromArgb(170, 0, 0, 0))) g.FillRectangle(b, q); TextRenderer.DrawText(g, d, t.Small, q, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
                if (i == _hot && !m.Missing) { var q = PlusOf(i); using (var b = new SolidBrush(t.Accent)) g.FillEllipse(b, q); using (var pn = new Pen(t.AccentText, T.Dpi(2))) { float cx = q.X + q.Width / 2f, cy = q.Y + q.Height / 2f, l = q.Width * .24f; g.DrawLine(pn, cx - l, cy, cx + l, cy); g.DrawLine(pn, cx, cy - l, cx, cy + l); } }
                int x = Grid ? tr.X + T.Dpi(2) : tr.Right + T.Dpi(9), y1 = Grid ? tr.Bottom + T.Dpi(3) : r.Y + T.Dpi(8), rw = r.Right - x - T.Dpi(5); TextRenderer.DrawText(g, m.Name, Grid ? t.Small : t.Font, new Rectangle(x, y1, rw, T.Fh(18)), m.Missing ? t.Danger : t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                var pj = Cache.ProxyState(m); string sub = m.Missing ? I18n.T("파일을 찾을 수 없음") : pj != null ? (pj.Error != null ? I18n.T("프록시 실패") : I18n.F("프록시 만드는 중 {0}%", (int)(pj.P * 100))) : (m.Dur > 0 && !Grid ? Dur(m.Dur) + " · " : "") + (m.Video ? m.H + "p" + (m.Kind == "image" ? "" : " " + (m.Fn / (double)m.Fd).ToString("0.##")) : m.ACodec.ToUpperInvariant()) + (Cache.ProxyOf(m) != null ? " · " + I18n.T("프록시") : ""); TextRenderer.DrawText(g, sub, t.Small, new Rectangle(x, y1 + T.Fh(Grid ? 17 : 19), rw, T.Fh(16)), t.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); if (pj != null && pj.Error == null) using (var b = new SolidBrush(t.Accent)) g.FillRectangle(b, x, r.Bottom - T.Dpi(3), (int)(rw * pj.P), T.Dpi(2));
            }
            if (Total > Height) { int bh = Math.Max(T.Dpi(24), Height * Height / Total), by = (int)((Height - bh) * (_sy / (double)(Total - Height))); using (var b = new SolidBrush(Color.FromArgb(90, t.SubText))) g.FillRectangle(b, w - T.Dpi(5), by, T.Dpi(3), bh); }
        }
        public static string Dur(long t) { long s = (long)Math.Round(t / (double)En.TPS); return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}"; }
    }
}
