// 장면 캡처의 화면: Now 바 단추와 메뉴 · 캡처 모음 · 고른 장면의 조절판
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>캡처 모음: 이 프로젝트에서 담은 장면들. 끌어다 타임라인에 놓거나 두 번 눌러 지금 자리에 넣는다. 담은 것이 없으면 자리를 차지하지 않는다</summary>
    public sealed class StillTray : Control
    {
        readonly Ed E; List<Media> _l = new List<Media>(); readonly HashSet<int> _sel = new HashSet<int>(); int _sy, _hot = -1; Point _d0; bool _down; readonly ToolTip _tip = new ToolTip { InitialDelay = 500 }; public Func<List<Media>, ContextMenuStrip> Menu;
        public StillTray(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = T.Cur.Window; Font = T.Cur.Font; Dock = DockStyle.Bottom; E.Changed += Re; E.SelChanged += Re; Cache.Updated += Bg; Re(); }
        protected override void Dispose(bool d) { E.Changed -= Re; E.SelChanged -= Re; Cache.Updated -= Bg; if (d) _tip.Dispose(); base.Dispose(d); }
        void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Invalidate)); } catch { } }
        public List<Media> Items => _l; public List<Media> Selected => _l.Where(m => _sel.Contains(m.Id)).ToList(); public void Pick(params int[] ids) { _sel.Clear(); foreach (int i in ids) _sel.Add(i); Invalidate(); }
        const int Cols = 3; int Head => T.Fh(28); int CellW => Math.Max(T.Dpi(40), (Width - T.Dpi(16)) / Cols); int CellH => CellW * 9 / 16 + T.Dpi(6); int RowsN => (_l.Count + Cols - 1) / Cols;
        void Re()
        {
            if (IsDisposed) return; int n0 = _l.Count; _l = E.P.Media.Where(m => m.Still != null).ToList(); _sel.RemoveWhere(i => _l.All(m => m.Id != i)); var c = E.ShotOf(E.One); if (c != null && E.One.Media is int id && !_sel.Contains(id)) { _sel.Clear(); _sel.Add(id); }
            Size_(); if (_l.Count > n0) { _sy = int.MaxValue; Clamp(); } Invalidate();
        }
        void Size_() { int h = _l.Count == 0 ? 0 : Head + Math.Min(2, RowsN) * CellH + T.Dpi(8); if (Height != h) Height = h; Visible = h > 0; Clamp(); } protected override void OnResize(EventArgs e) { base.OnResize(e); if (_l.Count > 0) Size_(); }
        void Clamp() => _sy = Math.Max(0, Math.Min(_sy, RowsN * CellH + T.Dpi(8) - (Height - Head))); Rectangle Cell(int i) => new Rectangle(T.Dpi(8) + i % Cols * CellW, Head + i / Cols * CellH - _sy, CellW - T.Dpi(5), CellH - T.Dpi(5)); int At(Point p) { if (p.Y < Head) return -1; for (int i = 0; i < _l.Count; i++) if (Cell(i).Contains(p)) return i; return -1; }
        public Rectangle CellOf(int i) => Cell(i);
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); int i = At(e.Location); if (i >= 0) { int id = _l[i].Id; if ((ModifierKeys & Keys.Control) != 0) { if (!_sel.Remove(id)) _sel.Add(id); } else if (!_sel.Contains(id)) { _sel.Clear(); _sel.Add(id); } } else _sel.Clear(); _d0 = e.Location; _down = i >= 0 && e.Button == MouseButtons.Left; Invalidate(); if (e.Button == MouseButtons.Right && i >= 0) Menu?.Invoke(Selected)?.Show(this, e.Location); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_down && Math.Abs(e.X - _d0.X) + Math.Abs(e.Y - _d0.Y) > T.Dpi(6)) { _down = false; DoDragDrop(new DataObject("CutSmith.Media", Selected.Select(m => m.Id).ToArray()), DragDropEffects.Copy); return; } int h = At(e.Location); if (h != _hot) { _hot = h; _tip.SetToolTip(this, h < 0 ? null : Ed.StillName(_l[h]) + "\n" + I18n.T("끌어다 놓거나 두 번 눌러 지금 자리에 넣습니다")); Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; base.OnMouseUp(e); } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); } protected override void OnMouseDoubleClick(MouseEventArgs e) { int i = At(e.Location); if (i >= 0 && e.Button == MouseButtons.Left) E.UseStill(_l[i], Prefs.StillAt); base.OnMouseDoubleClick(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { _sy -= e.Delta / 3; Clamp(); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; using (var p = new Pen(t.Border)) g.DrawLine(p, T.Dpi(8), 0, Width - T.Dpi(8), 0); TextRenderer.DrawText(g, I18n.T("캡처 모음") + "  " + _l.Count, t.Small, new Rectangle(T.Dpi(12), T.Dpi(2), Width - T.Dpi(20), Head), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); g.SetClip(new Rectangle(0, Head, Width, Height - Head)); g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            for (int i = 0; i < _l.Count; i++)
            {
                var r = Cell(i); if (r.Bottom < Head || r.Y > Height) continue; var m = _l[i]; bool on = _sel.Contains(m.Id); using (var p = Theme.RoundRect(r, T.Dpi(5)))
                {
                    using (var b = new SolidBrush(Kit.Mix(t.Surface, Color.Black, .5))) g.FillPath(b, p); var st = g.Save(); g.SetClip(p, CombineMode.Intersect); var bm = m.Missing ? null : Cache.Thumb(m, 0, r.Height); if (bm != null) { double k = Math.Max(r.Width / (double)bm.Width, r.Height / (double)bm.Height); int w = (int)Math.Ceiling(bm.Width * k), h = (int)Math.Ceiling(bm.Height * k); g.DrawImage(bm, new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h)); } else TextRenderer.DrawText(g, m.Missing ? "\uE783" : "\uE722", GlyphBar.Glyph, r, m.Missing ? t.Danger : Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    g.Restore(st); if (on) using (var pn = new Pen(t.Accent, T.Dpi(2))) g.DrawPath(pn, p); else if (i == _hot) using (var pn = new Pen(Color.FromArgb(150, t.Text))) g.DrawPath(pn, p);
                }
            }
            int tot = RowsN * CellH, vis = Height - Head - T.Dpi(8); if (tot > vis + 2) { g.SmoothingMode = SmoothingMode.None; int bh = Math.Max(T.Dpi(16), vis * vis / tot), by = Head + (int)((vis - bh) * (_sy / (double)Math.Max(1, tot - vis))); using (var b = new SolidBrush(Color.FromArgb(90, t.SubText))) g.FillRectangle(b, Width - T.Dpi(5), by, T.Dpi(3), bh); }
        }
    }

    public sealed partial class NowBar
    {
        Btn _shot, _shotMore; public Action Capture; public Action<Control, Point> CaptureMenu;
        void MakeShot(Func<bool> any)
        {
            _shot = new Btn { Key = "shot", Tip = "지금 화면을 담아 타임라인에 넣기 (F) · 오른쪽 클릭하면 놓을 자리와 담을 화면을 고릅니다", Act = () => Capture?.Invoke(), Enabled = any }; _shot.Draw = (g, r, c) =>
            {
                bool wide = r.Width > T.Dpi(40); var t = T.Cur; if (wide) { g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), T.Dpi(8))) using (var pn = new Pen(Kit.Mix(BackColor, t.Text, .18))) g.DrawPath(pn, p); }
                TextRenderer.DrawText(g, "\uE722", Glyph, new Rectangle(r.X, r.Y, T.Dpi(34), r.Height), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); if (wide) TextRenderer.DrawText(g, I18n.T("장면 캡처"), t.Font, new Rectangle(r.X + T.Dpi(32), r.Y, r.Width - T.Dpi(34), r.Height), c, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            _shotMore = new Btn { Key = "shotmore", Tip = "캡처한 장면을 놓을 자리와 담을 화면 고르기", Enabled = any, Act = () => CaptureMenu?.Invoke(this, new Point(_shotMore.R.Left, _shotMore.R.Bottom)) }; _shotMore.Draw = (g, r, c) => { g.SmoothingMode = SmoothingMode.AntiAlias; float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, s = T.Dpi(4); using (var p = new Pen(c, T.Dpi(3) / 2f)) g.DrawLines(p, new[] { new PointF(x - s, y - s / 2), new PointF(x, y + s / 2), new PointF(x + s, y - s / 2) }); }; Btns.Add(_shot); Btns.Add(_shotMore);
        }
        /// <summary>오른쪽 이동 단추와 보기 단추 사이에. 자리가 모자라면 글 → 화살표 순서로 줄인다</summary>
        void PlaceShot(int left, int right, int h)
        {
            int w = T.Dpi(34), more = T.Dpi(18), full = T.Dpi(40) + TextRenderer.MeasureText(I18n.T("장면 캡처"), T.Cur.Font, Size.Empty, TextFormatFlags.NoPadding).Width, x = left + T.Dpi(12), room = right - x - T.Dpi(8); int sw = room >= full + more ? full : w; _shot.R = room >= w ? new Rectangle(x, (h - w) / 2, sw, w) : Rectangle.Empty; _shotMore.R = room >= sw + more ? new Rectangle(x + sw, (h - w) / 2, more, w) : Rectangle.Empty;
        }
        public Rectangle ShotR => _shot.R;
    }

    public sealed partial class MainForm
    {
        StillTray _tray;
        /// <summary>담아서 넣는다. 자르기 판이면 사진을 쓸 수 있는 판으로 바꿀지 먼저 묻는다</summary>
        public void CaptureNow(int place)
        {
            if (E.P.Dur == 0) return; if (E.Edition == Edition.Cuts && place != 3) { E.Pause(); int k = Dialogs.Choose(this, "Cuts 판은 원본을 그대로 잇는 곳이라 사진을 타임라인에 넣을 수 없습니다. Edits 판으로 바꾸면 지금 편집을 그대로 이어서 장면을 넣습니다.", "Edits 로 바꾸고 넣기", "사진으로 저장", "취소"); if (k == 1) Snapshot(); if (k != 0) return; E.Edition = Prefs.Edition = Edition.Edits; } E.Capture(place, Prefs.StillLook);
        }
        void PickPlace(int i) { Prefs.StillAt = i; CaptureNow(i); }
        ContextMenuStrip StillMenu()
        {
            var m = Menu_(); string key = Keymap.Text(Keymap.All.First(k => k.Id == "still").K), over = Keymap.Text(Keymap.All.First(k => k.Id == "stillover").K); string[] why = { " — 화면과 소리가 함께 멈춤", " — 화면만 멈추고 소리는 이어짐", "", "" }; for (int i = 0; i < 4; i++) { int q = i; Add(m, I18n.T(Ed.Places[i]) + (why[i] == "" ? "" : I18n.T(why[i])), () => PickPlace(q), Prefs.StillAt == i ? key : i == 1 ? over : null); }
            m.Items.Add(new ToolStripSeparator()); for (int i = 0; i < 2; i++) { bool look = i == 0; Add(m, (Prefs.StillLook == look ? "● " : "    ") + I18n.T(look ? "보이는 그대로 (자막 · 효과까지)" : "원본 장면만 (효과 없이 원본 크기로)"), () => Prefs.StillLook = look); }
            m.Items.Add(new ToolStripSeparator()); var len = new ToolStripMenuItem(I18n.F("길이: {0}초", Prefs.StillSec.ToString("0.##"))); ((ToolStripDropDownMenu)len.DropDown).ShowImageMargin = false; len.DropDown.Renderer = m.Renderer; len.DropDown.Font = m.Font; foreach (double s in new[] { .5, 1, 2, 3, 5, 10 }) { double v = s; var it = new ToolStripMenuItem((Prefs.StillSec == s ? "● " : "    ") + I18n.F("{0}초", s.ToString("0.#"))); it.Click += (x, y) => Prefs.StillSec = v; len.DropDownItems.Add(it); } m.Items.Add(len); if (E.Edition != Edition.Cuts) { var mk = new ToolStripMenuItem(I18n.T("이 장면으로 만들기")); ((ToolStripDropDownMenu)mk.DropDown).ShowImageMargin = false; mk.DropDown.Renderer = m.Renderer; mk.DropDown.Font = m.Font; SceneTools(mk, SubItem); m.Items.Add(mk); }
            m.Items.Add(new ToolStripSeparator()); Add(m, "지금 화면을 클립보드로 복사", () => CopyShot(), Keymap.Text(Keymap.All.First(k => k.Id == "stillcopy").K)); Add(m, "지금 화면을 사진으로 저장…", () => Snapshot(Prefs.StillLook), "Ctrl+Shift+E"); return m;
        }
        ContextMenuStrip TrayMenu(List<Media> ms)
        {
            if (ms.Count == 0) return null; var m = Menu_(); var a = ms[0]; if (ms.Count == 1 && E.Edition != Edition.Cuts) { for (int i = 0; i < 3; i++) { int q = i; Add(m, Ed.Places[i], () => E.UseStill(a, q)); } m.Items.Add(new ToolStripSeparator()); }
            if (ms.Count == 1) { Add(m, "찍은 자리로 가기", () => GoShot(a.Still)); Add(m, "사진 파일로 저장…", () => SaveStill(a), null, !a.Missing); Add(m, "탐색기에서 보기", () => Kit.Reveal(a.Path), null, !a.Missing); m.Items.Add(new ToolStripSeparator()); }
            else if (ms.Count == 2 && E.Edition != Edition.Cuts) { for (int i = 0; i < Ed.Compares.Length; i++) { int q = i; Add(m, I18n.T("두 장면 비교") + ": " + I18n.T(Ed.Compares[i]), () => DoCompare(q)); } m.Items.Add(new ToolStripSeparator()); }
            Add(m, "프로젝트에서 빼기", () => DropStills(ms)); var un = E.P.Media.Where(x => x.Still != null && !E.Used(x)).ToList(); if (un.Count > 0) Add(m, I18n.F("타임라인에서 쓰지 않는 장면 {0}장 빼기", un.Count), () => DropStills(un)); return m;
        }
        static void SubItem(ToolStripMenuItem p, string n, Action a, string k, bool en) { var i = new ToolStripMenuItem(I18n.T(n)) { Enabled = en, ShortcutKeyDisplayString = k }; i.Click += (s, e) => a(); p.DropDownItems.Add(i); }
        void DropStills(List<Media> ms) { int n = E.P.Seqs.SelectMany(q => q.Clips).Count(c => ms.Any(x => x.Id == c.Media)); if (n == 0 || Dialogs.Confirm(this, I18n.F("타임라인에 넣은 장면 {0}개도 함께 사라집니다. 되돌리기로 되살릴 수 있습니다.", n), "빼기")) E.RemoveMedia(ms); }
        void SaveStill(Media a) { using (var d = new SaveFileDialog { Filter = "PNG|*.png", FileName = Ed.StillName(a).Replace(':', '-') + ".png", InitialDirectory = Kit.Get("shot.dir", "") }) if (d.ShowDialog(this) == DialogResult.OK) try { Kit.Set("shot.dir", Path.GetDirectoryName(d.FileName)); File.Copy(a.Path, d.FileName, true); Note(I18n.T("저장했습니다.")); } catch (Exception x) { Dialogs.Error(this, x.Message, "저장하지 못했습니다"); } }
        void GoShot(Still s) { if (!E.GoToShot(s)) Note(I18n.T("찍은 장면이 지금 타임라인에 없어 찍을 때의 시각으로 왔습니다.")); }
        /// <summary>다른 프로그램에 붙일 수 있게: 보통 그림과 PNG 를 함께</summary>
        public static DataObject ClipData(Bitmap b, byte[] png) { var d = new DataObject(); d.SetImage(b); d.SetData("PNG", false, new MemoryStream(png)); return d; }
        void CopyShot() { if (E.P.Dur == 0) return; E.Pause(); using (var b = E.ShotBitmap(Prefs.StillLook, out var png)) { if (b == null) { Note(I18n.T("이 순간의 화면을 그리지 못했습니다.")); return; } try { Clipboard.SetDataObject(ClipData(b, png), true, 5, 100); Note(I18n.F("지금 화면을 복사했습니다 ({0}×{1}).", b.Width, b.Height)); } catch (Exception x) { Note(I18n.T("클립보드를 다른 프로그램이 쓰고 있어 복사하지 못했습니다.")); Kit.Log("복사: " + x.Message); } } }
        void Snapshot() => Snapshot(true);
        void Snapshot(bool look)
        {
            if (E.P.Dur == 0) return; E.Pause(); using (var d = new SaveFileDialog { Filter = "PNG|*.png|JPEG|*.jpg", FileName = Path.GetFileNameWithoutExtension(E.FilePath ?? "CutSmith") + "_" + E.P.Tc(E.Now).Replace(':', '-') + ".png", InitialDirectory = Kit.Get("shot.dir", "") }) if (d.ShowDialog(this) == DialogResult.OK) try
                    {
                        Kit.Set("shot.dir", Path.GetDirectoryName(d.FileName)); using (var b = E.ShotBitmap(look, out var png)) { if (b == null) { Note(I18n.T("이 순간의 화면을 그리지 못했습니다.")); return; } if (d.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L); b.Save(d.FileName, ImageCodecInfo.GetImageEncoders().First(x => x.MimeType == "image/jpeg"), q); } else File.WriteAllBytes(d.FileName, png); } Note(I18n.T("저장했습니다."));
                    }
                    catch (Exception x) { Dialogs.Error(this, x.Message, "저장하지 못했습니다"); }
        }
        bool StillKey(string id) { switch (id) { case "still": CaptureNow(Prefs.StillAt); break; case "stillover": CaptureNow(1); break; case "stillcopy": CopyShot(); break; case "stillprev": case "stillnext": E.Retake(E.One, id == "stillprev" ? -1 : 1); break; default: return false; } return true; }
    }
    public sealed partial class Inspector
    {
        public Action<Still> GoShot;
        void StillCard(FlowLayoutPanel f, long id)
        {
            var s0 = E.ShotOf(E.P.Find(id, out _)); if (s0 == null) return; Clip C() => E.P.Find(id, out _); var c = new TCard(I18n.T("캡처한 장면")); Val(c, null, () => E.ShotOf(C()) is Still s ? E.P.Tc(s.At) + "  ·  " + I18n.T(s.Look ? "보이는 그대로" : "원본 장면") + "\n" + s.W + "×" + s.H : ""); var bs = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = true, MaximumSize = new Size(Width - T.Dpi(56), 0), Margin = new Padding(0, T.Dpi(4), 0, 0) };
            void B(string n, Action a) { var b = new TButton(n) { Margin = new Padding(0, 0, T.Dpi(5), T.Dpi(5)) }; b.Click += (x, y) => { a(); FindForm()?.ActiveControl?.Focus(); }; bs.Controls.Add(b); } B("◀ 앞 프레임", () => E.Retake(C(), -1)); B("뒤 프레임 ▶", () => E.Retake(C(), 1)); B("찍은 자리로", () => { if (E.ShotOf(C()) is Still s) GoShot?.Invoke(s); }); KitForm.Full(c, bs); KitForm.Full(c, KitForm.Sub(I18n.F("{0} · {1} 로도 한 프레임씩 다시 찍습니다.", Keymap.Text(Keymap.All.First(k => k.Id == "stillprev").K), Keymap.Text(Keymap.All.First(k => k.Id == "stillnext").K)))); f.Controls.Add(c);
        }
    }
    public sealed partial class Ed
    {
        public bool Used(Media m) => UsesMedia(m.Id);
        /// <summary>담은 장면의 가장자리를 끌면 그 길이를 다음에도 쓴다</summary>
        public void KeepLen(Clip c) { if (ShotOf(c) != null) Prefs.StillSec = c.Dur / (double)En.TPS; }
    }
}
