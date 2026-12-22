// 왼쪽 선반의 Edits 쪽: 자막 목록 · 볼륨 믹서
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>시간순 자막 목록. 누르면 그 자리로 가고, 지금 자막이 밝게 보인다</summary>
    public sealed class SubList : Control
    {
        readonly Ed E; int _sy, _hot = -1; long _cur = -1; List<Clip> _l = new List<Clip>(); public Action Edit;
        public SubList(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = T.Cur.Window; Font = T.Cur.Font; Dock = DockStyle.Fill; E.Changed += Re; E.SelChanged += Inv; E.NowChanged += Nw; Re(); }
        protected override void Dispose(bool d) { E.Changed -= Re; E.SelChanged -= Inv; E.NowChanged -= Nw; base.Dispose(d); }
        void Inv() { if (!IsDisposed) Invalidate(); } void Re() { if (IsDisposed) return; _l = E.P.Tracks.Where(t => t.Video).SelectMany(t => t.Clips).Where(c => c.Type == "title").OrderBy(c => c.Start).ToList(); Clamp(); Invalidate(); }
        void Nw() { if (!Visible || IsDisposed) return; long id = _l.LastOrDefault(c => c.Start <= E.Now && c.End > E.Now)?.Id ?? -1; if (id == _cur) return; _cur = id; if (E.Playing && id >= 0) { int i = _l.FindIndex(c => c.Id == id); if (i * RowH < _sy || (i + 1) * RowH > _sy + Height) { _sy = i * RowH - Height / 3; Clamp(); } } Invalidate(); }
        int RowH => T.Fh(50); void Clamp() => _sy = Math.Max(0, Math.Min(_sy, _l.Count * RowH - Height)); int At(int y) { int i = (y + _sy) / RowH; return i >= 0 && i < _l.Count ? i : -1; }
        protected override void OnMouseWheel(MouseEventArgs e) { _sy -= e.Delta / 2; Clamp(); Invalidate(); } protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Y); if (h != _hot) { _hot = h; Invalidate(); } } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); int i = At(e.Y); if (i < 0) return; var c = _l[i]; E.Pause(); if (ModifierKeys == Keys.Control) E.SelToggle(c.Id); else if (ModifierKeys == Keys.Shift && E.Sel.Count > 0) { int j = _l.FindIndex(x => E.Sel.Contains(x.Id)); if (j >= 0) E.Select(_l.Skip(Math.Min(i, j)).Take(Math.Abs(i - j) + 1).Select(x => x.Id).ToArray()); } else E.Select(c.Id); E.Seek(c.Start); if (e.Clicks == 2) Edit?.Invoke(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; if (_l.Count == 0) { TextRenderer.DrawText(g, I18n.T("T 를 누르면 지금 선에 자막이 들어갑니다.\nSRT · ASS 파일은 창에 끌어다 놓으세요."), t.Font, new Rectangle(T.Dpi(14), T.Dpi(20), Width - T.Dpi(28), Height), t.SubText, TextFormatFlags.WordBreak); return; }
            for (int i = Math.Max(0, _sy / RowH); i < _l.Count && i * RowH - _sy < Height; i++)
            {
                var c = _l[i]; var r = new Rectangle(T.Dpi(8), i * RowH - _sy, Width - T.Dpi(16), RowH - T.Dpi(3)); bool sel = E.Sel.Contains(c.Id); if (sel || i == _hot || c.Id == _cur) using (var p = Theme.RoundRect(r, T.Dpi(7))) using (var b = new SolidBrush(sel ? Kit.Mix(BackColor, t.Accent, .22) : c.Id == _cur ? Kit.Mix(BackColor, t.Accent, .10) : t.Hover)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, p); }
                TextRenderer.DrawText(g, E.P.Tc(c.Start) + "  ·  " + (c.Dur / (double)En.TPS).ToString("0.0") + I18n.T("초"), t.Small, new Rectangle(r.X + T.Dpi(8), r.Y + T.Dpi(4), r.Width - T.Dpi(12), T.Fh(16)), c.Id == _cur ? t.Accent : t.SubText, TextFormatFlags.NoPadding); TextRenderer.DrawText(g, (c.Text?.Text ?? "").Replace('\n', ' '), t.Font, new Rectangle(r.X + T.Dpi(8), r.Y + T.Fh(21), r.Width - T.Dpi(14), T.Fh(22)), t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }
    }
    /// <summary>볼륨 믹서: 트랙마다 음량 막대 위에 실제 소리 크기가 겹쳐 보인다</summary>
    public sealed class Mixer : Control
    {
        readonly Ed E; int _sy; long _drag = -1; bool _pan; int _x0; double _v0; const double Lo = -60, Hi = 12;
        public Mixer(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = T.Cur.Window; Font = T.Cur.Font; Dock = DockStyle.Fill; E.Changed += Inv; Levels.Tick += Lv; }
        protected override void Dispose(bool d) { E.Changed -= Inv; Levels.Tick -= Lv; base.Dispose(d); } void Inv() { if (!IsDisposed) Invalidate(); } void Lv() { if (Visible && !IsDisposed) Invalidate(); }
        List<Track> Ts => E.P.Tracks.Where(t => t.Role != "sub" && (!t.Video || t == E.P.Main || t.Clips.Any(c => E.P.HasAudio(c)))).ToList(); int RowH => T.Fh(82);
        // -1 = 전체
        Rectangle Row(int i) => new Rectangle(T.Dpi(10), T.Dpi(6) + i * RowH - _sy, Width - T.Dpi(20), RowH - T.Dpi(8)); Rectangle Fad(Rectangle r) => new Rectangle(r.X + T.Dpi(10), r.Y + T.Fh(26), r.Width - T.Dpi(20), T.Dpi(18)); Rectangle Pan(Rectangle r) => new Rectangle(r.X + T.Dpi(10) + (r.Width - T.Dpi(20)) / 2 - T.Dpi(48), r.Y + T.Fh(50), T.Dpi(96), T.Dpi(16)); Rectangle Mb(Rectangle r) => new Rectangle(r.X + T.Dpi(8), r.Y + T.Fh(48), T.Dpi(24), T.Dpi(22)); Rectangle Sb(Rectangle r) => new Rectangle(r.X + T.Dpi(34), r.Y + T.Fh(48), T.Dpi(24), T.Dpi(22));
        static double UofDb(double d) => Math.Pow(Math.Max(0, (d - Lo) / (Hi - Lo)), 2); static double DbofU(double u) => Lo + Math.Sqrt(Math.Max(0, Math.Min(1, u))) * (Hi - Lo);
        double Vol(long id) => id < 0 ? E.P.Master : E.P.Tracks.First(t => t.Id == id).Vol.At(E.Now); void SetVol(long id, double v) => E.Do("음량", () => { if (id < 0) E.P.Master = v; else E.P.Tracks.First(t => t.Id == id).Vol.Set(E.Now, v, E.P.Frame / 2); }, "mv" + id); void SetPan(long id, double v) => E.Do("좌우", () => E.P.Tracks.First(t => t.Id == id).Pan.Set(E.Now, v, E.P.Frame / 2), "mp" + id);
        protected override void OnMouseDown(MouseEventArgs e)
        {
            var ts = Ts; for (int i = 0; i <= ts.Count; i++)
            {
                var r = Row(i); long id = i < ts.Count ? ts[i].Id : -1; if (!r.Contains(e.Location)) continue; if (Fad(r).Contains(e.Location) || new Rectangle(r.X, r.Y, r.Width, T.Fh(24)).Contains(e.Location)) { if (e.Clicks == 2) { SetVol(id, 1); return; } if (!Fad(r).Contains(e.Location)) return; _drag = id; _pan = false; Capture = true; _act = true; Slide(e.X, r); return; }
                if (id < 0) { if (Mb(r).Contains(e.Location)) E.Do("소리 넘침 막기", () => E.P.Limiter = !E.P.Limiter); return; } var t = ts[i]; if (Mb(r).Contains(e.Location)) E.Do("트랙 소리", () => t.Mute = !t.Mute); else if (Sb(r).Contains(e.Location)) E.Do("이 트랙만 듣기", () => t.Solo = !t.Solo); else if (Pan(r).Contains(e.Location)) { if (e.Clicks == 2) { SetPan(id, 0); return; } _drag = id; _pan = true; _act = true; _x0 = e.X; _v0 = t.Pan.At(E.Now); }
            }
        }
        bool _act; void Slide(int x, Rectangle r) { var f = Fad(r); double d = DbofU((x - f.X) / (double)f.Width); if (Math.Abs(d) < .7 && (ModifierKeys & Keys.Alt) == 0) d = 0; SetVol(_drag, Inspector.Lin(Math.Round(d, 1))); }
        protected override void OnMouseMove(MouseEventArgs e) { if (!_act) return; int i = _drag < 0 ? Ts.Count : Ts.FindIndex(t => t.Id == _drag); if (i < 0) return; if (_pan) { double v = Math.Max(-1, Math.Min(1, _v0 + (e.X - _x0) / (double)T.Dpi(48))); if (Math.Abs(v) < .05) v = 0; SetPan(_drag, Math.Round(v, 2)); } else Slide(e.X, Row(i)); }
        protected override void OnMouseUp(MouseEventArgs e) { _act = false; } protected override void OnMouseWheel(MouseEventArgs e) { _sy = Math.Max(0, Math.Min(Math.Max(0, (Ts.Count + 1) * RowH + T.Dpi(12) - Height), _sy - e.Delta / 2)); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; var ts = Ts; for (int i = 0; i <= ts.Count; i++)
            {
                var r = Row(i); if (r.Bottom < 0 || r.Y > Height) continue; bool ms = i == ts.Count; var k = ms ? null : ts[i]; using (var p = Theme.RoundRect(r, T.Dpi(10))) using (var b = new SolidBrush(ms ? Kit.Mix(t.Surface, t.Accent, .10) : t.Surface)) g.FillPath(b, p); double v = Vol(ms ? -1 : k.Id), db = Inspector.Db(v); bool dead = !ms && (k.Mute || (E.P.Tracks.Any(x => x.Solo) && !k.Solo)); var fg = dead ? t.SubText : t.Text;
                TextRenderer.DrawText(g, ms ? I18n.T("전체") : TimelineView.NameOf(E.P, k), t.Bold, new Rectangle(r.X + T.Dpi(10), r.Y + T.Dpi(4), r.Width / 2, T.Fh(20)), fg, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter); TextRenderer.DrawText(g, Inspector.DbS(Math.Round(db, 1)), t.Font, new Rectangle(r.X, r.Y + T.Dpi(4), r.Width - T.Dpi(10), T.Fh(20)), v == 1 ? t.SubText : t.Accent, TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
                var f = Fad(r); var lv = ms ? new[] { Levels.L, Levels.R } : Levels.Of(k.Id); for (int c = 0; c < 2; c++) Levels.Paint(g, new RectangleF(f.X, f.Y + T.Dpi(4) + c * T.Dpi(6), f.Width, T.Dpi(4)), lv[c], false); float zx = f.X + (float)UofDb(0) * f.Width; using (var p = new Pen(Color.FromArgb(120, t.SubText))) g.DrawLine(p, zx, f.Y, zx, f.Bottom);
                float x = f.X + (float)UofDb(Math.Max(Lo, db)) * f.Width; var kn = new RectangleF(x - T.Dpi(5), f.Y - T.Dpi(1), T.Dpi(10), f.Height + T.Dpi(2)); using (var p = Theme.RoundRect(kn, T.Dpi(4))) using (var b = new SolidBrush(dead ? t.SubText : t.Accent)) g.FillPath(b, p); using (var p = new Pen(t.AccentText, T.Dpi(3) / 2f)) g.DrawLine(p, x, kn.Y + T.Dpi(5), x, kn.Bottom - T.Dpi(5));
                void B(Rectangle q, string s, bool on, Color col) { if (on) using (var p = Theme.RoundRect(q, T.Dpi(5))) using (var b = new SolidBrush(Kit.Mix(t.Surface, col, .28))) g.FillPath(b, p); TextRenderer.DrawText(g, s, GlyphBar.Glyph, q, on ? col : t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
                if (ms) { B(Mb(r), "\uE72E", E.P.Limiter, t.Accent); var q = Mb(r); TextRenderer.DrawText(g, I18n.T("소리 넘침 막기"), t.Small, new Rectangle(q.Right + T.Dpi(4), q.Y, r.Width, q.Height), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); continue; }
                B(Mb(r), k.Mute ? "\uE74F" : "\uE767", k.Mute, t.Warn); B(Sb(r), "\uE7F6", k.Solo, t.Accent); var pr = Pan(r); double pv = k.Pan.At(E.Now); float cy = pr.Y + pr.Height / 2f, cx = pr.X + pr.Width / 2f; using (var p = new Pen(Kit.Mix(t.Surface, t.Text, .25), T.Dpi(2))) g.DrawLine(p, pr.X, cy, pr.Right, cy); using (var b = new SolidBrush(pv == 0 ? t.SubText : t.Accent)) g.FillEllipse(b, cx + (float)pv * pr.Width / 2 - T.Dpi(5), cy - T.Dpi(5), T.Dpi(10), T.Dpi(10)); TextRenderer.DrawText(g, pv == 0 ? I18n.T("가운데") : (pv < 0 ? I18n.T("왼쪽") : I18n.T("오른쪽")) + " " + Math.Abs(pv * 100).ToString("0"), t.Small, new Rectangle(pr.Right + T.Dpi(8), pr.Y - T.Dpi(2), r.Right - pr.Right - T.Dpi(10), pr.Height + T.Dpi(4)), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    public sealed partial class MainForm
    {
        TSegment _tabs; Panel _subP; Mixer _mix; FxBrowser _fxb; Control _medP; static int _tab;
        partial void BuildLeft()
        {
            TButton Bt(string s, string gl, Action a, BtnKind k = BtnKind.Normal) { var b = new TButton(s, k, gl) { AutoWidth = false, Margin = new Padding(0) }; b.Click += (x, y) => { a(); _tl.Focus(); }; return b; }
            var imp = Bt("가져오기", "\uE8B5", ImportDlg); var head = new Panel { Dock = DockStyle.Top, Height = T.Dpi(48), BackColor = T.Cur.Window }; head.Controls.Add(imp); head.Resize += (s, e) => imp.SetBounds(T.Dpi(12), T.Dpi(8), head.Width - T.Dpi(24), T.Dpi(34)); var med = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window }; med.Controls.Add(_list); med.Controls.Add(head); _list.BringToFront(); _medP = med; _left.Controls.Add(med); if (E.Edition == Edition.Cuts) return;
            _left.Width = T.Dpi(272); _subP = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window, Visible = false }; var sl = new SubList(E) { Edit = () => _ins.TextBox_?.Focus() }; var sh = new Panel { Dock = DockStyle.Top, Height = T.Dpi(90), BackColor = T.Cur.Window }; var a0 = Bt("말소리로 자막 만들기", "\uE720", SpeechDlg, BtnKind.Primary); sh.Controls.Add(a0); var a1 = Bt("자막 넣기", "\uE710", AddTitle); var a2 = Bt("", "\uE712", () => { }); a2.Click += (s, e) => SubMenu().Show(a2, new Point(0, a2.Height)); sh.Controls.Add(a1); sh.Controls.Add(a2); sh.Resize += (s, e) => { a0.SetBounds(T.Dpi(12), T.Dpi(8), sh.Width - T.Dpi(24), T.Dpi(34)); a2.SetBounds(sh.Width - T.Dpi(12) - T.Dpi(40), T.Dpi(50), T.Dpi(40), T.Dpi(34)); a1.SetBounds(T.Dpi(12), T.Dpi(50), a2.Left - T.Dpi(18), T.Dpi(34)); }; _subP.Controls.Add(sl); _subP.Controls.Add(sh); sl.BringToFront(); _mix = new Mixer(E) { Visible = false };
            _left.Controls.Add(_subP); _left.Controls.Add(_mix); bool acts = E.Edition == Edition.Acts; if (acts) { _left.Width = T.Dpi(292); _fxb = new FxBrowser(E) { Visible = false }; _left.Controls.Add(_fxb); } _tabs = acts ? new TSegment("미디어", "효과", "자막", "믹서") : new TSegment("미디어", "자막", "믹서"); _left.Width = Math.Max(_left.Width, TabW(acts) + T.Dpi(20)); var th = new Panel { Dock = DockStyle.Top, Height = T.Dpi(46), BackColor = T.Cur.Window }; th.Controls.Add(_tabs); th.Resize += (s, e) => _tabs.Location = new Point(Math.Max(0, (th.Width - _tabs.Width) / 2), T.Dpi(8)); _tabs.SelectedIndexChanged += (s, e) => { int i = _tabs.SelectedIndex; Tab(_fxb == null ? i : i == 0 ? 0 : i == 1 ? 3 : i - 1); }; _left.Controls.Add(th); foreach (Control c in new Control[] { med, _subP, _mix, _fxb }) c?.BringToFront(); Tab(_tab);
        }
        static int TabW(bool acts) { using (var s = acts ? new TSegment("미디어", "효과", "자막", "믹서") : new TSegment("미디어", "자막", "믹서")) return s.Width; }
        public void Tab(int i) { if (i == 3 && _fxb == null) i = 0; _tab = i; if (_tabs == null) return; int q = _fxb == null ? i : i == 0 ? 0 : i == 3 ? 1 : i + 1; if (_tabs.SelectedIndex != q) { _tabs.SelectedIndex = q; return; } if (_fxb != null) _fxb.Visible = i == 3; _medP.Visible = i == 0; _subP.Visible = i == 1; _mix.Visible = i == 2; }
        void TrackDsp(Track t)
        {
            var o = t.Dsp.Copy(); long id = t.Id; Track F() => E.P.Tracks.First(x => x.Id == id); int r = Dialogs.Custom(this, TimelineView.NameOf(E.P, t), "재생하면서 바꾸면 바로 들립니다.", new[] { "적용", "취소" }, box =>
            {
                int w = T.Dpi(420); void Dl(string n, double a, double b, double df, Func<double, string> f, Func<Dsp, double> g, Action<Dsp, double> s, double st = .5) { var d = new Dial(n, a, b, df, f, w, st) { Value = g(F().Dsp) }; d.Set = v => { var q = F().Dsp; s(q, v); q.On = true; E.Live(); }; box.Body.Controls.Add(d); } string db(double v) => (v > 0 ? "+" : "") + v.ToString("0.0") + " dB"; string pc(double v) => v.ToString("0") + "%";
                Dl("저음", -18, 18, 0, db, q => q.Low, (q, v) => q.Low = v); Dl("중음", -18, 18, 0, db, q => q.Mid, (q, v) => q.Mid = v); Dl("중음 위치", 200, 6000, 1000, v => v.ToString("0") + " Hz", q => q.MidF, (q, v) => q.MidF = v, 10); Dl("고음", -18, 18, 0, db, q => q.High, (q, v) => q.High = v); Dl("컴프레서", 0, 100, 0, pc, q => q.Comp, (q, v) => q.Comp = v, 1); Dl("작은 소리 끊기", 0, 100, 0, pc, q => q.Gate, (q, v) => q.Gate = v, 1);
            }); var now = F().Dsp.Copy(); F().Dsp = o; if (r == 0) { now.On = now.Low != 0 || now.Mid != 0 || now.High != 0 || now.Comp != 0 || now.Gate != 0; E.Do("트랙 소리 다듬기", () => F().Dsp = now); } else E.Live();
        }
        void AddTitle() { E.Pause(); E.AddTitle(); Tab(1); BeginInvoke(new Action(() => { var b = _ins.TextBox_; if (b != null && !b.IsDisposed) { b.Focus(); b.SelectAll(); } })); }
        ContextMenuStrip SubMenu() { var m = Menu_(); Add(m, "말소리로 자막 만들기…", SpeechDlg); Add(m, "자막 파일 불러오기…", SubImport); Add(m, "고른 자막만큼 영상 잘라 내기 (글로 자르기)", CutSubs, null, E.SelClips.Any(c => c.Type == "title")); bool any = Subs.Of(E.P).Count > 0; Add(m, "SRT 로 저장…", () => SubExport("srt"), null, any); Add(m, "ASS 로 저장 (모양 포함)…", () => SubExport("ass"), null, any); if (Speech.Models.Any(x => x.Have)) { m.Items.Add(new ToolStripSeparator()); Add(m, "받아 둔 음성 모델 지우기", DropModels); } return m; }
        void SubImport() { using (var d = new OpenFileDialog { Filter = I18n.T("자막") + "|*.srt;*.ass;*.ssa;*.vtt", Multiselect = true, InitialDirectory = Prefs.LastDir }) if (d.ShowDialog(this) == DialogResult.OK) AddSubs(d.FileNames); }
        void SubExport(string x) { using (var d = new SaveFileDialog { Filter = x.ToUpperInvariant() + "|*." + x, FileName = Path.GetFileNameWithoutExtension(E.FilePath ?? E.P.MediaOf(E.P.Main.Clips.FirstOrDefault() ?? new Clip())?.Path ?? I18n.T("자막")) + "." + x, InitialDirectory = Prefs.LastDir }) if (d.ShowDialog(this) == DialogResult.OK) try { Subs.Write(E.P, d.FileName); Note(I18n.T("저장했습니다.")); } catch (Exception e) { Dialogs.Error(this, e.Message, "저장하지 못했습니다"); } }
        void AddSubs(IEnumerable<string> fs) { int n = 0; foreach (var f in fs) try { n += E.AddSubs(Subs.Read(f)); } catch (Exception e) { Dialogs.Error(this, Path.GetFileName(f) + "\n" + e.Message, "가져오지 못한 파일"); } if (n > 0) { Note(I18n.F("자막 {0}개를 불러왔습니다.", n)); Tab(1); } }
        partial void SpecialX(List<string> l, int at, ref bool done) { var s = l.Where(Subs.Is).ToList(); if (s.Count == 0) return; if (E.Edition == Edition.Cuts) { Dialogs.Info(this, I18n.T("자막은 Edits 판부터 쓸 수 있습니다. 창 위쪽에서 판을 바꾼 뒤 다시 놓아 주세요.")); l.RemoveAll(Subs.Is); done = l.Count == 0; return; } AddSubs(s); l.RemoveAll(Subs.Is); done = l.Count == 0; }
        partial void MenuExtra(ContextMenuStrip m, Clip c)
        {
            if (E.Edition == Edition.Cuts) return; m.Items.Add(new ToolStripSeparator()); if (E.HasClipboard) Add(m, "꾸밈만 붙여넣기 (효과 · 색 · 위치)", E.PasteLook, "Ctrl+Alt+V"); if (c.Type == "video" && E.P.MediaOf(c)?.Audio > 0 && !c.Mute) Add(m, "소리 떼어 내기", () => E.DetachAudio(c)); if (c.Visual && c.Type != "title") Add(m, "여기에 겹쳐 바꾸기 넣기", () => E.SetTrans(c, "t-dissolve", En.TPS * 3 / 4)); if (c.Type == "seq") { Add(m, "안에 든 타임라인 열기", () => E.OpenSeq(c.Seq)); if (E.P.SeqOf(c)?.Multi == true) { var cams = E.P.SeqOf(c).Cams; for (int q = 0; q < cams.Count && q < 9; q++) { int z = q; Add(m, I18n.F("카메라 {0} 보기", q + 1), () => E.Do("카메라 바꾸기", () => c.Angle = z), c.Angle == z ? "●" : null); } for (int q = 0; q < cams.Count && q < 9; q++) { int z = q; Add(m, I18n.F("소리는 카메라 {0}", q + 1), () => E.Do("멀티캠 소리", () => { foreach (var x in E.P.Main.Clips.Where(x => x.Type == "seq" && x.Seq == c.Seq)) x.AAngle = z; }), c.AAngle == z ? "●" : null); } } } if (c.Takes != null && c.Takes.Count > 0) Add(m, I18n.F("다음 테이크 (모두 {0}개)", c.Takes.Count + 1), () => E.NextTake(c), "Shift+T"); if (c.TIn != "") Add(m, "전환 빼기", () => E.SetTrans(c, "", 0)); if (E.P.Main.Clips.Contains(c)) Add(m, "위에 겹치는 트랙으로 올리기", () => E.MoveFree(c, c.Start, null)); else if (c.Visual && E.TrackOf(c).Role == "") Add(m, "본편으로 내리기", () => E.ToMain(c, E.P.Main.Clips.Count(x => x.Start + x.Dur / 2 < c.Start)));
        }
        ContextMenuStrip TrackMenu(Track t) { var m = Menu_(); bool main = t == E.P.Main; Add(m, "트랙 이름 바꾸기…", () => { string s = Dialogs.Input(this, "트랙 이름", t.Name); if (s != null) E.Do("트랙 이름", () => t.Name = s.Trim()); }, null, !main); Add(m, "위로", () => E.MoveTrack(t, t.Video ? 1 : -1), null, !main); Add(m, "아래로", () => E.MoveTrack(t, t.Video ? -1 : 1), null, !main); if (E.Edition == Edition.Acts && t.Role != "sub") Add(m, "트랙 소리 다듬기 (EQ · 컴프레서)…", () => TrackDsp(t)); m.Items.Add(new ToolStripSeparator()); Add(m, "트랙의 클립 모두 고르기", () => E.Select(t.Clips.Select(c => c.Id).ToArray())); Add(m, "트랙 지우기", () => E.RemoveTrack(t), null, !main); return m; }
        partial void SeqKeys(string id, ref bool done); partial void RunExtra(string id) { bool sk = false; SeqKeys(id, ref sk); if (sk) return; if (id == "narr") { Narrate(); return; } if (id == "rec") { Record(); return; } switch (id) { case "title": AddTitle(); break; case "splitall": E.Split(true); break; case "trans": { var c = E.SeamClip(); if (c != null) { E.SetTrans(c, "t-dissolve", En.TPS * 3 / 4); Note(I18n.T("겹쳐 바꾸기를 넣었습니다.")); } break; } case "tab1": Tab(0); break; case "tab2": Tab(1); break; case "tab3": Tab(2); break; case "tab4": Tab(3); break; case "look": E.PasteLook(); break; case "freeze": E.Freeze(2); break; case "slipl": NeedClip(c => E.Slip(c, -E.P.Frame)); break; case "slipr": NeedClip(c => E.Slip(c, E.P.Frame)); break; case "rolll": NeedClip(c => E.Roll(c, -E.P.Frame)); break; case "rollr": NeedClip(c => E.Roll(c, E.P.Frame)); break; case "group": E.Group(); break; case "ungroup": E.Ungroup(); break; case "scope": if (ScopeForm.Open_ == null) { if (E.P.Dur > 0) new ScopeForm(E, this).Show(); } else ScopeForm.Open_.Close(); break; } }
    }
}
