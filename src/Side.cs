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
            var g = e.Graphics; var t = T.Cur; if (_l.Count == 0) { TextRenderer.DrawText(g, (Keymap.Of("title") == "" ? "" : I18n.F("{0} 를 누르면 지금 선에 자막이 들어갑니다.", Keymap.Of("title")) + "\n") + I18n.T("SRT · ASS 파일은 창에 끌어다 놓으세요."), t.Font, new Rectangle(T.Dpi(14), T.Dpi(20), Width - T.Dpi(28), Height), t.SubText, TextFormatFlags.WordBreak); return; }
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
        Rail _rail; Panel _subP, _pages; Mixer _mix; FxBrowser _fxb; Control _medP; MediaFind _find; public MediaFind Find_ => _find; OfferPane _off; static int _tab; static readonly string[] TabKey = { "media", "subs", "mixer", "fx", "stills", "creator" };
        partial void BuildLeft()
        {
            TButton Bt(string s, string gl, Action a, BtnKind k = BtnKind.Normal) { var b = new TButton(s, k, gl) { AutoWidth = false, Margin = new Padding(0) }; b.Click += (x, y) => { a(); _tl.Focus(); }; return b; }
            var imp = Bt("가져오기", "\uE8B5", ImportDlg); var gr = Bt("", MediaList.Grid ? "\uE8FD" : "\uF0E2", () => { }); gr.AccessibleName = I18n.T("격자 · 목록 바꾸기"); gr.Click += (s, e) => { MediaList.Grid = !MediaList.Grid; gr.Icon = MediaList.Grid ? "\uE8FD" : "\uF0E2"; gr.Invalidate(); _list.Invalidate(); }; var head = new Panel { Dock = DockStyle.Top, Height = T.Dpi(48), BackColor = T.Cur.Window }; head.Controls.Add(imp); head.Controls.Add(gr); head.Resize += (s, e) => { gr.SetBounds(head.Width - T.Dpi(10) - T.Dpi(38), T.Dpi(8), T.Dpi(38), T.Dpi(34)); imp.SetBounds(T.Dpi(10), T.Dpi(8), gr.Left - T.Dpi(16), T.Dpi(34)); }; var med = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window }; _find = new MediaFind(E, _list); _list.Filled = () => _find.Sync(); med.Controls.Add(_list); med.Controls.Add(_find); med.Controls.Add(head); _list.BringToFront(); _medP = med; _tray = new StillTray(E) { Menu = TrayMenu, Visible = false }; _off = new OfferPane { Visible = false, Switch = SetEdition };
            _subP = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window, Visible = false }; var sl = new SubList(E) { Edit = () => { _ins.Show_("text"); _ins.TextBox_?.Focus(); } }; var sh = new Panel { Dock = DockStyle.Top, Height = T.Dpi(90), BackColor = T.Cur.Window }; var a0 = Bt("말소리로 자막 만들기", "\uE720", SpeechDlg, BtnKind.Primary); sh.Controls.Add(a0); var a1 = Bt("자막 넣기", "\uE710", AddTitle); var a2 = Bt("", "\uE712", () => { }); a2.Click += (s, e) => SubMenu().Show(a2, new Point(0, a2.Height)); sh.Controls.Add(a1); sh.Controls.Add(a2); sh.Resize += (s, e) => { a0.SetBounds(T.Dpi(10), T.Dpi(8), sh.Width - T.Dpi(20), T.Dpi(34)); a2.SetBounds(sh.Width - T.Dpi(10) - T.Dpi(40), T.Dpi(50), T.Dpi(40), T.Dpi(34)); a1.SetBounds(T.Dpi(10), T.Dpi(50), a2.Left - T.Dpi(16), T.Dpi(34)); }; _subP.Controls.Add(sl); _subP.Controls.Add(sh); sl.BringToFront(); _mix = new Mixer(E) { Visible = false };
            _pages = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window }; foreach (Control c in new Control[] { med, _tray, _subP, _mix, _off }) _pages.Controls.Add(c); _rail = new Rail { Dock = DockStyle.Left, Pick = k => Tab(Array.IndexOf(TabKey, k)), Fold = () => ToggleSide(true) }; _left.Controls.Add(_pages); _left.Controls.Add(_rail); _pages.BringToFront(); RailTabs(); E.Changed -= RailTabs; E.Changed += RailTabs; Tab(_tab);
        }
        CreatorPane _creator;
        void RailTabs() { if (IsDisposed) return; bool cuts = E.Edition == Edition.Cuts; Rail.Tab A(int i, string g, string n, int badge = 0, bool dim = false) => new Rail.Tab { Key = TabKey[i], Glyph = g, Name = n, Badge = badge, Dim = dim }; _rail.Set(new[] { A(0, "\uE8B7", "미디어"), A(5, "\uE790", "만들기", 0, cuts), A(4, "\uE722", "장면", E.P.Media.Count(m => m.Still != null)), A(3, "\uE794", "효과", 0, cuts), A(1, "\uE8D2", "자막", 0, cuts), A(2, "\uE9E9", "믹서", 0, cuts) }); }
        void PlaceLeft() { _rail.Dock = Lay.Swap ? DockStyle.Right : DockStyle.Left; _rail.RightSide = Lay.Swap; }
        public void Tab(int i)
        {
            if (i < 0 || i >= TabKey.Length) i = 0; _tab = i; bool cuts = E.Edition == Edition.Cuts, no = cuts && i != 0 && i != 4; if (i == 5 && !no && _creator == null)
            {
                _creator = new CreatorPane(E, () => { _list.Bin = null; _list.Show = ""; _find.Box.Box.Clear(); _find.AllKinds(); Tab(0); });
                _pages.Controls.Add(_creator);
            }
            if (_creator != null) _creator.Visible = i == 5 && !no;
            if (no) _off.Say(Edition.Edits, i == 5 ? "배경과 교정 이미지는 Edits 판부터 쓸 수 있습니다." : i == 3 ? "전환과 글자 모양, 그리고 화면 · 소리 효과입니다." : i == 1 ? "자막을 넣고 고치고, 말소리를 받아 적는 기능입니다." : "트랙마다 음량과 좌우를 맞추는 기능입니다."); _medP.Visible = i == 0; _tray.Visible = i == 4; _subP.Visible = i == 1 && !no; _mix.Visible = i == 2 && !no; if (i == 3 && !no && _fxb == null) { _fxb = new FxBrowser(E) { Visible = false, Switch = SetEdition, Added = k => { if (!_ins.IsFold) _ins.Show_(k != "move" ? k : E.One?.Type == "title" ? "text" : "pic"); } }; _pages.Controls.Add(_fxb); I18n.Apply(_fxb); } if (_fxb != null) _fxb.Visible = i == 3; _off.Visible = no; _rail.Sel = TabKey[i];
        }
        /// <summary>판이 바뀐 뒤: 효과 목록의 묶음과 안내를 다시</summary>
        void SideEdition() { RailTabs(); _fxb?.Again(); Tab(_tab); }
        /// <summary>단축키로 부른 탭: 접혀 있으면 펼친다</summary>
        void TabKeyed(int i) { Tab(i); if (_rail.Folded) ToggleSide(true); }
        void TrackDsp(Track t)
        {
            var o = t.Dsp.Copy(); long id = t.Id; Track F() => E.P.Tracks.First(x => x.Id == id); int r = Dialogs.Custom(this, TimelineView.NameOf(E.P, t), "재생하면서 바꾸면 바로 들립니다.", new[] { "적용", "취소" }, box =>
            {
                int w = T.Dpi(420); void Dl(string n, double a, double b, double df, Func<double, string> f, Func<Dsp, double> g, Action<Dsp, double> s, double st = .5) { var d = new Dial(n, a, b, df, f, w, st) { Value = g(F().Dsp) }; d.Set = v => { var q = F().Dsp; s(q, v); q.On = true; E.Live(); }; box.Body.Controls.Add(d); } string db(double v) => (v > 0 ? "+" : "") + v.ToString("0.0") + " dB"; string pc(double v) => v.ToString("0") + "%";
                Dl("저음", -18, 18, 0, db, q => q.Low, (q, v) => q.Low = v); Dl("중음", -18, 18, 0, db, q => q.Mid, (q, v) => q.Mid = v); Dl("중음 위치", 200, 6000, 1000, v => v.ToString("0") + " Hz", q => q.MidF, (q, v) => q.MidF = v, 10); Dl("고음", -18, 18, 0, db, q => q.High, (q, v) => q.High = v); Dl("컴프레서", 0, 100, 0, pc, q => q.Comp, (q, v) => q.Comp = v, 1); Dl("작은 소리 끊기", 0, 100, 0, pc, q => q.Gate, (q, v) => q.Gate = v, 1);
            }); var now = F().Dsp.Copy(); F().Dsp = o; if (r == 0) { now.On = now.Low != 0 || now.Mid != 0 || now.High != 0 || now.Comp != 0 || now.Gate != 0; E.Do("트랙 소리 다듬기", () => F().Dsp = now); } else E.Live();
        }
        void AddTitle() { E.Pause(); E.AddTitle(); Tab(1); _ins.Show_("text"); BeginInvoke(new Action(() => { var b = _ins.TextBox_; if (b != null && !b.IsDisposed) { b.Focus(); b.SelectAll(); } })); }
        ContextMenuStrip SubMenu() { var m = Menu_(); Add(m, "말소리로 자막 만들기…", SpeechDlg); Add(m, "자막 파일 불러오기…", SubImport); Add(m, "제목 · 이름표 틀…", () => { Tab(3); if (_fxb != null) _fxb.Kind = 2; }); Add(m, "글자 찾아 바꾸기…", FindText, "Ctrl+H", E.P.Dur > 0); Add(m, "글로 자르기 (낱말을 지우면 영상도)…", WordCut, "F5"); Add(m, "고른 자막만큼 영상 잘라 내기", CutSubs, null, E.SelClips.Any(c => c.Type == "title")); bool any = Subs.Of(E.P).Count > 0; Add(m, "SRT 로 저장…", () => SubExport("srt"), null, any); Add(m, "ASS 로 저장 (모양 포함)…", () => SubExport("ass"), null, any); if (Speech.Models.Any(x => x.Have)) { m.Items.Add(new ToolStripSeparator()); Add(m, "받아 둔 음성 모델 지우기", DropModels); } return m; }
        void SubImport() { using (var d = new OpenFileDialog { Filter = I18n.T("자막") + "|*.srt;*.ass;*.ssa;*.vtt", Multiselect = true, InitialDirectory = Prefs.LastDir }) if (d.ShowDialog(this) == DialogResult.OK) AddSubs(d.FileNames); }
        void SubExport(string x) { using (var d = new SaveFileDialog { Filter = x.ToUpperInvariant() + "|*." + x, FileName = Path.GetFileNameWithoutExtension(E.FilePath ?? E.P.MediaOf(E.P.Main.Clips.FirstOrDefault() ?? new Clip())?.Path ?? I18n.T("자막")) + "." + x, InitialDirectory = Prefs.LastDir }) if (d.ShowDialog(this) == DialogResult.OK) try { Subs.Write(E.P, d.FileName); Note(I18n.T("저장했습니다.")); } catch (Exception e) { Dialogs.Error(this, e.Message, "저장하지 못했습니다"); } }
        void AddSubs(IEnumerable<string> fs) { int n = 0; foreach (var f in fs) try { n += E.AddSubs(Subs.Read(f)); } catch (Exception e) { Dialogs.Error(this, Path.GetFileName(f) + "\n" + e.Message, "가져오지 못한 파일"); } if (n > 0) { Note(I18n.F("자막 {0}개를 불러왔습니다.", n)); Tab(1); } }
        partial void SpecialX(List<string> l, int at, ref bool done) { var s = l.Where(Subs.Is).ToList(); if (s.Count == 0) return; if (E.Edition == Edition.Cuts) { Dialogs.Info(this, I18n.T("자막은 Edits 판부터 쓸 수 있습니다. 창 위쪽에서 판을 바꾼 뒤 다시 놓아 주세요.")); l.RemoveAll(Subs.Is); done = l.Count == 0; return; } AddSubs(s); l.RemoveAll(Subs.Is); done = l.Count == 0; }
        ContextMenuStrip ClipMenu(Clip c)
        {
            var m = Menu_(); bool main = E.P.Main.Clips.Contains(c), cuts = E.Edition == Edition.Cuts; long at = E.P.Snap(E.Now); bool on = at > c.Start && at < c.End; Add(m, "지금 선에서 나누기", () => E.Split(), "S", on); Add(m, "지금 선 앞쪽 지우기", () => E.CutHead(), "Q", on); Add(m, "지금 선 뒤쪽 지우기", () => E.CutTail(), "W", on); m.Items.Add(new ToolStripSeparator()); if (c.Visual && c.Type != "adjust" && !Ed.IsBlank(c)) { Add(m, cuts ? "영상 확대 · 이동 (Edits 판)…" : "확대 · 이동", () => ZoomClip(c)); if (!cuts && c.Type != "title") Add(m, "천천히 확대…", () => { AtClip(c); _pv.Ken(); }); } if (c.Type == "title") Add(m, "글 고치기", () => { AtClip(c); _pv.Edit(); }); if (!cuts) Add(m, "장면 캡처", () => CaptureNow(Prefs.StillAt), "F"); m.Items.Add(new ToolStripSeparator()); Add(m, "복사", E.Copy, "Ctrl+C"); Add(m, "복제", E.Duplicate, "Ctrl+D"); Add(m, "지우기", () => E.Delete(), "Delete"); m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem Grp(string n) { var i = new ToolStripMenuItem(I18n.T(n)); var d = (ToolStripDropDownMenu)i.DropDown; d.ShowImageMargin = false; d.Renderer = m.Renderer; d.Font = m.Font; return i; } void S(ToolStripMenuItem p, string n, Action a, string k = null, bool en = true) => SubItem(p, n, a, k, en); void End(ToolStripMenuItem p) { if (p.DropDownItems.Count > 0) m.Items.Add(p); }
            var label = Grp("라벨");
            S(label, "라벨 추가 · 이름 변경", () => NameLabel(E.Now), Keymap.Of("labelname"));
            bool canAlign = E.P.Markers.Count > 0 && !E.TrackOf(c).Lock && !Ed.IsBlank(c);
            S(label, "클립 시작을 라벨에 맞추기", () => PickLabel(c, false), null, canAlign);
            S(label, "클립 끝을 라벨에 맞추기", () => PickLabel(c, true), null, canAlign);
            m.Items.Add(label);
            Menu14(c, m, Grp, S); var od = Grp("순서 · 이음매"); if (main) { S(od, "앞으로 옮기기", () => E.MoveBy(-1), "Alt+←"); S(od, "뒤로 옮기기", () => E.MoveBy(1), "Alt+→"); } S(od, "이음매 합치기", () => E.Join(), "J"); if (!cuts) { if (c.Visual && c.Type != "title") S(od, "여기에 겹쳐 바꾸기 넣기", () => E.SetTrans(c, "t-dissolve", En.TPS * 3 / 4)); if (c.TIn != "") S(od, "전환 빼기", () => E.SetTrans(c, "", 0)); if (main) S(od, "위에 겹치는 트랙으로 올리기", () => E.MoveFree(c, c.Start, null)); else if (c.Visual && E.TrackOf(c).Role == "") S(od, "본편으로 내리기", () => E.ToMain(c, E.P.Main.Clips.Count(x => x.Start + x.Dur / 2 < c.Start))); } End(od);
            if (!cuts)
            {
                var so = Grp("소리"); if (c.Type == "video" && E.P.MediaOf(c)?.Audio > 0 && !c.Mute) S(so, "소리 떼어 내기", () => E.DetachAudio(c)); if (E.P.HasAudio(c)) { S(so, c.Mute ? "소리 켜기" : "소리 끄기", () => E.Do("소리 끄기", () => c.Mute = !c.Mute)); S(so, "음량 맞추기 (-1 dB)", () => Note(I18n.F("클립 {0}개의 음량을 맞췄습니다.", E.Loudness(-1)))); } End(so); var tk = Grp("테이크 · 카메라"); if (c.Takes != null && c.Takes.Count > 0) S(tk, I18n.F("다음 테이크 (모두 {0}개)", c.Takes.Count + 1), () => E.NextTake(c), "Shift+T"); if (c.Type == "seq") { S(tk, "안에 든 타임라인 열기", () => E.OpenSeq(c.Seq)); if (E.P.SeqOf(c)?.Multi == true) { var cams = E.P.SeqOf(c).Cams; for (int q = 0; q < cams.Count && q < 9; q++) { int z = q; S(tk, (c.Angle == z ? "● " : "    ") + I18n.F("카메라 {0} 보기", q + 1), () => E.Do("카메라 바꾸기", () => c.Angle = z)); } for (int q = 0; q < cams.Count && q < 9; q++) { int z = q; S(tk, (c.AAngle == z ? "● " : "    ") + I18n.F("소리는 카메라 {0}", q + 1), () => E.Do("멀티캠 소리", () => { foreach (var x in E.P.Main.Clips.Where(x => x.Type == "seq" && x.Seq == c.Seq)) x.AAngle = z; })); } } } End(tk);
                var lk = Grp("꾸밈"); if (E.HasClipboard) S(lk, "꾸밈만 붙여넣기 (효과 · 색 · 위치)", E.PasteLook, "Ctrl+Alt+V"); if (c.Type == "video") { S(lk, "가리기: 모자이크 (따라다님)…", () => DoCover(false)); S(lk, "가리기: 흐리게 (따라다님)…", () => DoCover(true)); } S(lk, "크기 · 위치 원래대로", () => E.ResetLook(c), null, c.Visual); if (c.Media >= 0 && (c.Type == "video" || c.Type == "image" || c.Type == "audio")) S(lk, "영상 바꾸기… (꾸밈 유지)", () => Swap_(c)); if (c.Type == "video" && Ed.OddOf(E.P, E.P.MediaOf(c)) != 0) S(lk, "프로젝트에 맞추기…", () => MatchClip(c)); if (c.Type == "video" && E.P.MediaOf(c)?.Kind == "video") { S(lk, "크기 · 프레임 변환…", () => ConvClipDlg(c)); if (ConvClips(c).Any(x => E.P.MediaOf(x)?.Cv != null)) S(lk, "변환하기 전의 원본으로", () => ToOriginal(ConvClips(c))); } LabMenu(lk, S); End(lk);
            }
            if (cuts && E.P.MediaOf(c)?.Kind == "video") { Add(m, "화질 · 프레임 올리기…", () => { var l = ConvClips(c); RaiseDlg(l.Select(x => E.P.MediaOf(x)), l); }); if (c.Speed < .999) Add(m, "느린 장면 부드럽게 (사이 장면 만들기)", () => SmoothSlow(c)); Add(m, "크기 · 프레임 변환…", () => ConvClipDlg(c)); Add(m, "이 클립의 프레임 속도 (가변으로 내보낼 때)…", () => ClipRate(c)); } if (cuts && E.P.MediaOf(c)?.Cv != null) Add(m, "변환하기 전의 원본으로", () => ToOriginal(ConvClips(c)));
            var pv = E.SelClips.Where(x => x.Type == "video").Concat(new[] { c }).Select(x => E.P.MediaOf(x)).Where(x => x != null && x.Kind == "video" && !x.Missing).Distinct().ToList(); if (pv.Any(v => Cache.ProxyState(v) != null && Cache.ProxyState(v).Error == null)) Add(m, "프록시 만들기 멈춤", () => pv.ForEach(Cache.CancelProxy)); else if (pv.Any(v => Cache.ProxyOf(v) == null)) Add(m, "프록시 만들기 (가벼운 미리보기)", () => pv.ForEach(Cache.MakeProxy));
            var pc = Grp("장면 · 사진"); if (E.ShotOf(c) is Still sh) { S(pc, "찍은 자리로 가기", () => GoShot(sh)); S(pc, "앞 프레임으로 다시 찍기", () => E.Retake(c, -1), "Ctrl+←"); S(pc, "뒤 프레임으로 다시 찍기", () => E.Retake(c, 1), "Ctrl+→"); } S(pc, "지금 화면을 사진으로 저장…", Snapshot, "Ctrl+Shift+E"); S(pc, "지금 화면을 클립보드로 복사", CopyShot, "Ctrl+Shift+C"); End(pc); return m;
        }
        void AtClip(Clip c) { E.Pause(); E.Select(c.Id); if (E.Now < c.Start || E.Now >= c.End) E.Seek(c.Start); }
        /// <summary>그 클립을 고르고 화면의 손잡이와 오른쪽 '화면' 탭을 연다</summary>
        void ZoomClip(Clip c) { AtClip(c); if (E.Edition == Edition.Cuts) { ToEdits(); return; } Preview.Handles = true; _ins.Show_("pic"); _pv.StageC.Invalidate(); E.Say(I18n.T("미리보기에서 끌어 옮기고, 모서리로 키우고, 바깥에서 돌립니다.")); }
        /// <summary>확대 · 이동은 Edits 부터. 그 자리에서 바꾸겠는지 묻는다</summary>
        bool ToEdits() { if (E.Edition != Edition.Cuts) return true; if (!Dialogs.Confirm(this, "영상을 확대하고 옮기는 기능은 Edits 판에 있습니다. 지금 편집은 그대로 이어지고, 언제든 위쪽에서 Cuts 로 돌아올 수 있습니다.", "Edits 로 바꾸기", "취소", false, "확대 · 이동")) return false; Preview.Handles = true; Kit.Set("ins.tab.video", "pic"); SetEdition(Edition.Edits); return true; }
        ContextMenuStrip TrackMenu(Track t) { var m = Menu_(); bool main = t == E.P.Main; if (t.Role != "sub") { Add(m, "이 트랙 크게 보기", () => _tl.SetRow(t, _tl.RowOf(t) * 1.6)); Add(m, "이 트랙 작게 보기", () => _tl.SetRow(t, _tl.RowOf(t) / 1.6)); if (!main) Add(m, "이 트랙의 빈자리 닫기", () => Note(I18n.F("빈자리 {0}곳을 닫았습니다.", E.CloseTrack(t))), null, !t.Lock && t.Clips.Count > 1); Add(m, "트랙 높이 모두 처음대로", () => { E.P.RowK.Clear(); _tl.RowScale = 1; _tl.RowChanged?.Invoke(1); }, null, E.P.RowK.Count > 0 || _tl.RowScale != 1); m.Items.Add(new ToolStripSeparator()); } Add(m, "트랙 이름 바꾸기…", () => { string s = Dialogs.Input(this, "트랙 이름", t.Name); if (s != null) E.Do("트랙 이름", () => t.Name = s.Trim()); }, null, !main); Add(m, "위로", () => E.MoveTrack(t, t.Video ? 1 : -1), null, !main); Add(m, "아래로", () => E.MoveTrack(t, t.Video ? -1 : 1), null, !main); if (E.Edition == Edition.Acts && t.Role != "sub") Add(m, "트랙 소리 다듬기 (EQ · 컴프레서)…", () => TrackDsp(t)); m.Items.Add(new ToolStripSeparator()); Add(m, "트랙의 클립 모두 고르기", () => E.Select(t.Clips.Select(c => c.Id).ToArray())); Add(m, "트랙 지우기", () => E.RemoveTrack(t), null, !main); return m; }
        partial void SeqKeys(string id, ref bool done); partial void RunExtra(string id) { bool sk = false; SeqKeys(id, ref sk); if (sk) return; if (id == "curve") { CurveForm.Toggle(E, this); return; }
#if !LINUX
            if (id == "narr") { Narrate(); return; } if (id == "rec") { Record(); return; }
#endif
            switch (id) { case "title": AddTitle(); break; case "splitall": E.Split(true); break; case "trans": { var c = E.SeamClip(); if (c != null) { E.SetTrans(c, "t-dissolve", En.TPS * 3 / 4); Note(I18n.T("겹쳐 바꾸기를 넣었습니다.")); } break; } case "tab1": TabKeyed(0); break; case "tab2": TabKeyed(1); break; case "tab3": TabKeyed(2); break; case "tab4": TabKeyed(3); break; case "look": E.PasteLook(); break; case "freeze": E.Freeze(Prefs.StillSec); break; case "slipl": NeedClip(c => E.Slip(c, -E.P.Frame)); break; case "slipr": NeedClip(c => E.Slip(c, E.P.Frame)); break; case "rolll": NeedClip(c => E.Roll(c, -E.P.Frame)); break; case "rollr": NeedClip(c => E.Roll(c, E.P.Frame)); break; case "group": E.Group(); break; case "ungroup": E.Ungroup(); break; case "scope": if (ScopeForm.Open_ == null) { if (E.P.Dur > 0) new ScopeForm(E, this).Show(); } else ScopeForm.Open_.Close(); break; } }
    }
}
