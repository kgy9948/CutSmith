// 주 화면: 왼쪽 선반 · 가운데 미리보기 · 오른쪽 정보판, 아래 Now 바와 타임라인
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>제목 표시줄에 얹는 단추들</summary>
    public sealed class TopBar : GlyphBar
    {
        public TopBar() { BackColor = T.Cur.TitleBar; }
        public int Add(string key, string glyph, string tip, Action a, Func<bool> en = null) { Btns.Add(new Btn { Key = key, Glyph = glyph, Tip = tip, Act = a, Enabled = en }); return Btns.Count; }
        public void Fit(int h) { int w = T.Dpi(32); for (int i = 0; i < Btns.Count; i++) Btns[i].R = new Rectangle(i * (w + T.Dpi(2)), (h - T.Dpi(30)) / 2, w, T.Dpi(30)); Size = new Size(Btns.Count * (w + T.Dpi(2)), h); }
        protected override void OnPaint(PaintEventArgs e) { foreach (var b in Btns) PaintBtn(e.Graphics, b); }
    }
    /// <summary>Cuts · Edits · Acts 를 오가는 스위치</summary>
    public sealed class EditionSwitch : Control
    {
        readonly Ed E; int _hot = -1; public Action<Edition> Pick; static readonly int[] Cols = { 0x43B89C, 0x5B8DEF, 0xC56BD6 };
        public EditionSwitch(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); BackColor = T.Cur.TitleBar; Cursor = Cursors.Hand; Size = new Size(T.Dpi(74) * ((int)EditionInfo.Max + 1) + T.Dpi(6), T.Dpi(30)); }
        int At(int x) => Math.Max(0, Math.Min((int)EditionInfo.Max, (x - T.Dpi(3)) / T.Dpi(74)));
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.X); if (h != _hot) { _hot = h; Invalidate(); } } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); } protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Pick?.Invoke((Edition)At(e.X)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new RectangleF(.5f, .5f, Width - 1, Height - 1), Height / 2f)) using (var b = new SolidBrush(Kit.Mix(t.TitleBar, t.Text, .08))) g.FillPath(b, p);
            for (int i = 0; i <= (int)EditionInfo.Max; i++) { var r = new Rectangle(T.Dpi(3) + i * T.Dpi(74), T.Dpi(3), T.Dpi(74), Height - T.Dpi(6)); bool on = (int)E.Edition == i; if (on) using (var p = Theme.RoundRect(r, r.Height / 2f)) using (var b = new SolidBrush(Theme.C(Cols[i]))) g.FillPath(b, p); TextRenderer.DrawText(g, EditionInfo.Names[i], on ? t.Bold : t.Font, r, on ? Color.White : i == _hot ? t.Text : t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
        }
    }

    public sealed partial class MainForm : ThemedForm, IUpdateHost
    {
        readonly Ed E = Ed.I; readonly TopBar _top; readonly EditionSwitch _sw; readonly NowBar _bar; readonly TimelineView _tl; readonly MediaList _list; readonly Preview _pv; readonly Inspector _ins; readonly Panel _left; readonly Label _note; readonly Timer _tick = new Timer { Interval = 15 }; DateTime _noteAt; bool _rebuild; int _idle;
        static Rectangle _bounds;
        public MainForm()
        {
            KeyEdit.Load(); _ed0 = E.Edition; T.DpiScale = T.FormScale(this); var t = T.Cur; Text = "CutSmith"; try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(T.Dpi(1320), wa.Width - 40), Math.Min(T.Dpi(840), wa.Height - 40)); MinimumSize = new Size(Math.Min(T.Dpi(980), wa.Width - 40), Math.Min(T.Dpi(620), wa.Height - 40)); StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; AllowDrop = true;
            if (!_bounds.IsEmpty) { StartPosition = FormStartPosition.Manual; Bounds = _bounds; } SuspendLayout(); E.OpenPlayer();
            _pv = new Preview(E) { Import = ImportDlg, FilesDropped = f => Files(f, -1) }; _tl = new TimelineView(E) { Dock = DockStyle.Bottom, FilesDropped = Files, ClipMenu = ClipMenu, TrackMenu = TrackMenu, SeqMenu = SeqMenu }; _bar = new NowBar(E, () => SilenceDialog.Run(E, this)) { CenterX = () => _tl.CenterX, ZoomBy = f => _tl.Zoom(f), Fit = () => _tl.Fit(), Capture = () => CaptureNow(Prefs.StillAt), CaptureMenu = (c, p) => StillMenu().Show(c, p) }; _ins = new Inspector(E) { Export = ExportDlg, GoShot = GoShot, PickPen = PenOf, PickZoom = a => _pv.PickZoom(a), PickColor = (a, c) => _pv.PickColor(a, c) };
            _list = new MediaList(E) { Import = ImportDlg, FilesDropped = f => Files(f, -2) }; _left = new Panel { Dock = DockStyle.Left, Width = T.Dpi(248), BackColor = t.Window }; BuildLeft();
            _note = new Label { AutoSize = true, BackColor = Kit.Mix(t.Surface, t.Text, .12), ForeColor = t.Text, Padding = new Padding(T.Dpi(12), T.Dpi(7), T.Dpi(12), T.Dpi(7)), Visible = false };
            var mid = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; mid.Controls.Add(_pv); mid.Controls.Add(_note); _note.BringToFront(); Controls.Add(mid); Controls.Add(_ins); Controls.Add(_left); Controls.Add(_bar); Controls.Add(_tl); LayoutTl();
            _top = new TopBar(); _top.Add("open", "\uE8E5", "프로젝트 열기 (Ctrl+O)", OpenMenu); _top.Add("save", "\uE74E", "프로젝트 저장 (Ctrl+S)", () => Save(false)); _top.Add("rec", "\uE7C8", "화면 · 웹캠 녹화 (Shift+F7)", Record); _top.Add("tools", "\uE90F", "도구", () => ToolsMenu().Show(_top, new Point(0, _top.Height))); _top.Add("export", "\uEDE1", "내보내기 (Ctrl+E)", ExportDlg, () => E.P.Dur > 0); _top.Add("set", "\uE713", "설정", SettingsDlg); Controls.Add(_top); _sw = new EditionSwitch(E) { Pick = SetEdition, Visible = EditionInfo.Max > Edition.Cuts }; Controls.Add(_sw); _top.BringToFront(); _sw.BringToFront(); ResumeLayout(false); PlaceTop();
            E.Changed += OnEd; E.SelChanged += OnSel; E.Notice += Note; Updater.StateChanged += OnUpd; Kit.RebuildRequested += OnRebuild; FormClosed += (s, e) => { E.Changed -= OnEd; E.SelChanged -= OnSel; E.Notice -= Note; Updater.StateChanged -= OnUpd; Kit.RebuildRequested -= OnRebuild; _tick.Dispose(); }; OnEd(); _tick.Tick += (s, e) => Tick(); _tick.Start();
            Shown += (s, e) => NowBoot.Play(this);
            Shown += async (s, e) => { _pv.Attach(); await System.Threading.Tasks.Task.Delay(300); if (IsDisposed) return; if (E.Player == IntPtr.Zero && !DevShot.On) Dialogs.Error(this, I18n.T("영상 엔진을 시작하지 못했습니다.") + "\n\n" + (En.LoadError ?? "")); if (!DevShot.On) { SetupWizard.FirstRun(this); AutoSave.Offer(this); } await System.Threading.Tasks.Task.Delay(1500); if (IsDisposed || DevShot.On) return; Hw.Start(); Cache.TrimDisk(E.P.Media.Select(m => m.Path)); Ed.SweepStills(); await Updater.CheckAsync(false); };
        }
        void OnRebuild() { _rebuild = true; _bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; }
        partial void BuildLeft();
        void LayoutTl() { if (_tl == null) return; int h = E.Edition == Edition.Cuts ? T.Dpi(184) : Math.Max(T.Dpi(250), (int)(ClientSize.Height * .36)); if (_tl.Height != h) _tl.Height = h; }
        void PlaceTop() { if (_top == null) return; _top.Fit(TitleH); _top.Location = new Point(ClientSize.Width - T.Dpi(46) * 3 - _top.Width - T.Dpi(8), 0); _sw.Location = new Point((ClientSize.Width - _sw.Width) / 2, (TitleH - _sw.Height) / 2); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); PlaceTop(); LayoutTl(); }
        protected override bool HandlesDpi => true;
        protected override void OnMonitorDpi(int dpi, bool atOpen) { float ms = dpi / (float)T.SystemDpi; if (Math.Abs(ms - T.MonScale) < .01f) return; T.MonScale = ms; Kit.RequestRebuild(); }
        Edition _ed0; void OnEd() { if (E.Edition != _ed0 && IsHandleCreated && !_rebuild) { _ed0 = E.Edition; BeginInvoke(new Action(() => Kit.RequestRebuild())); }   // 더 높은 판의 프로젝트를 열었다 → 화면을 그 판으로
            string s = (E.FilePath != null ? Path.GetFileNameWithoutExtension(E.FilePath) : I18n.T("새 프로젝트")) + (E.Dirty ? " •" : ""); if (E.FilePath != null) Names.Keep("CutSmith  ·  " + s); if (s != Subtitle) { Subtitle = s; Invalidate(new Rectangle(0, 0, ClientSize.Width, TitleH)); } _top?.Invalidate(); LayoutTl(); }
        void OnSel() { }
        void Note(string s) { if (InvokeRequired) { BeginInvoke(new Action(() => Note(s))); return; } _note.Text = s; _note.Visible = true; _note.Location = new Point((_note.Parent.Width - _note.Width) / 2, _note.Parent.Height - _note.Height - T.Dpi(14)); _noteAt = DateTime.UtcNow.AddSeconds(Math.Max(2, s.Length / 14.0)); }
        // 재생이 계속 끊기면 한 번만 프록시를 권한다
        int _hv0; DateTime _hvAt; bool _hvSaid;
        void HeavyHint() { if (_hvSaid || !E.Playing || E.Rate != 1) { _hvAt = DateTime.MinValue; return; } if (_hvAt == DateTime.MinValue) { _hvAt = DateTime.UtcNow; En.en_state(E.Player, out var a); _hv0 = a.Dropped; return; } double s = (DateTime.UtcNow - _hvAt).TotalSeconds; if (s < 3) return; En.en_state(E.Player, out var b); E.PeakL = Math.Max(E.PeakL, b.L); E.PeakR = Math.Max(E.PeakR, b.R); int d = b.Dropped - _hv0; _hv0 = b.Dropped; _hvAt = DateTime.UtcNow; if (d > s * E.P.Fn / E.P.Fd * .3 && E.P.Media.Any(m => m.Kind == "video" && m.H > Prefs.ProxyH && Cache.ProxyOf(m) == null)) { _hvSaid = true; Note(I18n.T("이 PC 에는 무거운 화면이라 끊깁니다. 미디어 목록에서 오른쪽 클릭 › 프록시 만들기를 하면 부드러워집니다. 결과물은 원본으로 만듭니다.")); } }
        void Tick()
        {
            E.Poll(); HeavyHint(); Cache.Hold = E.Playing; Levels.Poll(E); _tl.Tick(); if (_note.Visible && DateTime.UtcNow > _noteAt) _note.Visible = false; if (E.Playing || !ContainsFocus) { if (E.Playing) _idle = 0; } if (++_idle == 60 * 45 && E.Player != IntPtr.Zero && !E.Playing) En.en_trim(E.Player);   // 45초 쉬면 디코더와 텍스처를 놓아 준다
            if (_idle % 60 == 0) AutoSave.Tick(E);
        }
        void OnUpd() { if (InvokeRequired) { try { BeginInvoke(new Action(OnUpd)); } catch { } return; } if (IsDisposed || Updater.Pending == null) return; Note(I18n.F(Updater.AutoInstall ? "새 버전 v{0} 를 받아 두었습니다. 창을 닫으면 설치됩니다." : "새 버전 v{0} 를 받아 두었습니다. 도구 › 업데이트에서 설치할 수 있습니다.", Updater.Pending.VerText)); }
        /// <summary>지금 업데이트하면 안 되는 이유</summary>
        public string UpdateBlock => Queue.Running ? "내보내기 대기열이 끝난 뒤에 업데이트하세요." : E.Dirty && (E.P.Media.Count > 0 || E.P.Dur > 0) ? "저장하지 않은 편집이 있습니다. 프로젝트를 저장한 뒤 업데이트하세요." : null;
        public void QuitForUpdate() => Application.Exit(); public void UpdateDlg() { E.Pause(); UpdateForm.Open(this); }

        // ── 파일 ──
        public void ImportDlg() { using (var d = new OpenFileDialog { Multiselect = true, Title = I18n.T("파일 가져오기"), InitialDirectory = Prefs.LastDir, Filter = I18n.T("영상 · 소리 · 사진") + "|" + string.Join(";", Ed.Exts.Select(x => "*." + x)) + "|" + I18n.T("모든 파일") + "|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) { Prefs.LastDir = Path.GetDirectoryName(d.FileName); Files(d.FileNames, -1); } }
        void Files(string[] fs, int at)
        {
            var pj = fs.FirstOrDefault(f => f.EndsWith(".enow", StringComparison.OrdinalIgnoreCase)); if (pj != null) { OpenFile(pj); return; } var l = fs.SelectMany(f => Directory.Exists(f) ? Directory.GetFiles(f).Where(Ed.CanOpen).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase) : (IEnumerable<string>)new[] { f }).ToList(); if (Special(l, at)) return; UseWaitCursor = true; List<string> er; bool first = E.P.Dur == 0; try { er = E.AddFiles(l, at); } finally { UseWaitCursor = false; } if (first && E.P.Dur > 0) { _tl.Fit(); E.Seek(0); } if (er.Count > 0) Dialogs.Error(this, string.Join("\n", er.Take(8)) + (er.Count > 8 ? "\n… " + (er.Count - 8) : ""), "가져오지 못한 파일");
            if (Prefs.ProxyAuto > 0) foreach (var m in E.P.Media.Where(m => m.Kind == "video" && m.H >= Prefs.ProxyAuto)) Cache.MakeProxy(m);
        }
        bool Special(List<string> l, int at) { bool r = false; SpecialX(l, at, ref r); return r; } partial void SpecialX(List<string> l, int at, ref bool done);
        new bool Leave() { if (!E.Dirty || (E.P.Media.Count == 0 && E.P.Dur == 0)) return true; int c = Dialogs.Choose(this, "저장하지 않은 편집이 있습니다. 저장할까요?", "저장", "저장 안 함", "취소"); return c == 0 ? Save(false) : c == 1; }
        public void OpenFile(string p) { if (!Leave()) return; try { E.Open(p); _tl.Fit(); int n = E.P.Media.Count(m => m.Missing); if (n > 0) Note(I18n.F("찾을 수 없는 파일이 {0}개 있습니다. 미디어 선반에서 다시 연결하세요.", n)); } catch (Exception ex) { Dialogs.Error(this, ex.Message, "열 수 없음"); } }
        void OpenMenu()
        {
            var m = Menu_(); Add(m, "새 프로젝트", () => { if (Leave()) E.New(); }, "Ctrl+N"); Add(m, "프로젝트 열기…", OpenDlg, "Ctrl+O"); Add(m, "다른 이름으로 저장…", () => Save(true), "Ctrl+Shift+S"); var rs = Ed.Recents.Where(File.Exists).ToList(); if (rs.Count > 0) { m.Items.Add(new ToolStripSeparator()); foreach (var r in rs) { var it = new ToolStripMenuItem(Names.Keep(Path.GetFileNameWithoutExtension(r)).Replace("&", "&&")) { ToolTipText = r }; string p = r; it.Click += (s, e) => OpenFile(p); m.Items.Add(it); } } m.Show(_top, new Point(0, _top.Height));
        }
        void OpenDlg() { using (var d = new OpenFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow", InitialDirectory = Kit.Get("proj.dir", "") }) if (d.ShowDialog(this) == DialogResult.OK) { Kit.Set("proj.dir", Path.GetDirectoryName(d.FileName)); OpenFile(d.FileName); } }
        bool Save(bool ask)
        {
            string p = E.FilePath; if (ask || p == null) using (var d = new SaveFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow", InitialDirectory = Kit.Get("proj.dir", ""), FileName = p != null ? Path.GetFileName(p) : Path.GetFileNameWithoutExtension(E.P.Media.FirstOrDefault()?.Path ?? I18n.T("새 프로젝트")) + ".enow" }) { if (d.ShowDialog(this) != DialogResult.OK) return false; p = d.FileName; Kit.Set("proj.dir", Path.GetDirectoryName(p)); }
            try { E.Save(p); AutoSave.Clear(); Note(I18n.T("저장했습니다.")); return true; } catch (Exception ex) { Dialogs.Error(this, ex.Message, "저장하지 못했습니다"); return false; }
        }
        public void ExportDlg() { if (E.P.Dur == 0) return; E.Pause(); using (var d = new ExportDialog(E)) d.ShowDialog(this); }
        public void SettingsDlg() { E.Pause(); using (var d = new SettingsForm()) { d.StartPosition = FormStartPosition.CenterParent; d.ShowDialog(this); } if (IsDisposed) return; E.ApplyPlayer(); E.Push(); _tl.Invalidate(); _bar.Invalidate(); }
        void SetEdition(Edition e)
        {
            if (e == E.Edition) return; var need = E.P.Needs(); if (e < need) { Dialogs.Info(this, I18n.F("이 프로젝트에는 {0} 판의 편집이 들어 있어 더 낮은 판으로 바꾸면 화면에 보이지 않습니다. 편집은 그대로 남습니다.", EditionInfo.Names[(int)need])); } E.Edition = e; Prefs.Edition = e; _bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; Kit.RequestRebuild();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_rebuild && e.CloseReason == CloseReason.UserClosing && !DevShot.On) { if (Queue.Running && !Dialogs.Confirm(this, "내보내기 대기열이 아직 끝나지 않았습니다. 닫으면 멈춥니다. 닫을까요?", "닫기")) { e.Cancel = true; return; } if (!Leave()) { e.Cancel = true; return; } } base.OnFormClosing(e); if (_rebuild || e.Cancel) return; _tick.Stop(); E.Pause(); AutoSave.Clear(); Cache.Quit(); if (E.Player != IntPtr.Zero) { En.en_close(E.Player); E.Player = IntPtr.Zero; } if (e.CloseReason == CloseReason.UserClosing && !Kit.Relaunching && Updater.Pending != null && Updater.AutoInstall && !DevShot.On) Updater.ApplyPending(false);
        }

        // ── 메뉴 ──
        static ContextMenuStrip Menu_() => new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font, ShowImageMargin = false };
        static void Add(ContextMenuStrip m, string s, Action a, string key = null, bool en = true) { var it = new ToolStripMenuItem(I18n.T(s)) { Enabled = en, ShortcutKeyDisplayString = key }; it.Click += (x, y) => a(); m.Items.Add(it); }
        ContextMenuStrip ClipMenu(Clip c)
        {
            var m = Menu_(); bool main = E.P.Main.Clips.Contains(c); long at = E.P.Snap(E.Now); bool on = at > c.Start && at < c.End; Add(m, "지금 선에서 나누기", () => E.Split(), "S", on); Add(m, "지금 선 앞쪽 지우기", () => E.CutHead(), "Q", on); Add(m, "지금 선 뒤쪽 지우기", () => E.CutTail(), "W", on); m.Items.Add(new ToolStripSeparator()); if (main) { Add(m, "앞으로 옮기기", () => E.MoveBy(-1), "Alt+←"); Add(m, "뒤로 옮기기", () => E.MoveBy(1), "Alt+→"); } Add(m, "복제", E.Duplicate, "Ctrl+D"); Add(m, "복사", E.Copy, "Ctrl+C"); Add(m, "이음매 합치기", () => E.Join(), "J"); MenuExtra(m, c); if (E.Edition != Edition.Cuts) LabMenu(m); m.Items.Add(new ToolStripSeparator()); if (E.Edition != Edition.Cuts) { Add(m, "장면 캡처", () => CaptureNow(Prefs.StillAt), Keymap.Text(Keymap.All.First(k => k.Id == "still").K)); if (E.ShotOf(c) is Still sh) Add(m, "찍은 자리로 가기", () => GoShot(sh)); } Add(m, "지금 화면을 사진으로 저장…", Snapshot, "Ctrl+Shift+E"); Add(m, "지우기", () => E.Delete(), "Delete"); return m;
        }
        partial void MenuExtra(ContextMenuStrip m, Clip c);
        public static Bitmap Frame(Ed e, long t, int w, int h) { var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb); var d = b.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); int r = En.en_frame(e.Player, Math.Min(t, Math.Max(0, e.P.Dur - e.P.Frame)), w, h, d.Scan0); b.UnlockBits(d); if (r == 0) return b; b.Dispose(); return null; }

        // ── 단축키 ──
        /// <summary>시험: 사용자의 포커스 · 키보드와 무관하게 단축키를 넣는다</summary>
        public void TestKey(Keys k) { var m = Message.Create(Handle, 0x100, (IntPtr)(int)(k & Keys.KeyCode), IntPtr.Zero); ProcessCmdKey(ref m, k); }
        protected override bool ShowWithoutActivation => DevShot.On || base.ShowWithoutActivation;
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            bool typing = ActiveCtl(this) is TextBox; _idle = 0; if (typing && (k & (Keys.Control | Keys.Alt)) == 0 && k != Keys.F11) return base.ProcessCmdKey(ref msg, k); if (typing && (k == (Keys.Control | Keys.C) || k == (Keys.Control | Keys.V) || k == (Keys.Control | Keys.X) || k == (Keys.Control | Keys.A) || k == (Keys.Control | Keys.Z) || k == (Keys.Control | Keys.Y))) return base.ProcessCmdKey(ref msg, k);
            if (!typing && CamKey(k)) return true; foreach (var x in Keymap.All) if (x.Min <= E.Edition && (x.K == k || x.K2 == k)) { Run(x.Id); return true; } return base.ProcessCmdKey(ref msg, k);
        }
        static Control ActiveCtl(ContainerControl c) { Control a = c.ActiveControl; while (a is ContainerControl x && x.ActiveControl != null) a = x.ActiveControl; if (a is TInput i && i.Box.Focused) return i.Box; return a != null && !(a is TextBox) ? Find(a) ?? a : a; }
        static Control Find(Control c) { foreach (Control x in c.Controls) { if (x is TextBox && x.Focused) return x; var r = Find(x); if (r != null) return r; } return null; }
        public void Run(string id)
        {
            switch (id)
            {
                case "play": E.Toggle(); break; case "back1": E.Step(-1); break; case "fwd1": E.Step(1); break; case "back10": E.Step(-(int)Math.Round(E.P.Fn / (double)E.P.Fd)); break; case "fwd10": E.Step((int)Math.Round(E.P.Fn / (double)E.P.Fd)); break; case "prev": E.PrevCut(); break; case "next": E.NextCut(); break; case "home": E.Seek(0); break; case "end": E.Seek(E.P.Dur); break;
                case "rev": E.Play(E.Playing && E.Rate < 0 ? Math.Max(-4, E.Rate * 2) : -1); break; case "stop": E.Pause(); break; case "ff": E.Play(E.Playing && E.Rate > 0 ? Math.Min(4, E.Rate * 2) : 1); break;
                case "split": E.Split(); break; case "head": E.CutHead(); break; case "tail": E.CutTail(); break; case "del": E.Delete(); break; case "join": { int n = E.Join(); E.Say(n == 0 ? I18n.T("그대로 이어지는 조각이 아니라 합칠 수 없습니다.") : I18n.F("이음매 {0}곳을 합쳤습니다.", n)); break; }
                case "dup": E.Duplicate(); break; case "copy": E.Copy(); break; case "paste": E.Paste(); break; case "cut": E.Copy(); E.Delete(); break; case "all": E.Select(E.P.Tracks.Where(t => E.Edition != Edition.Cuts || t == E.P.Main).SelectMany(t => t.Clips).Select(c => c.Id).ToArray()); break; case "mvl": E.MoveBy(-1); break; case "mvr": E.MoveBy(1); break; case "mark": E.Marker(); break;
                case "undo": E.Undo(); break; case "redo": E.Redo(); break; case "new": if (Leave()) E.New(); break; case "open": OpenDlg(); break; case "save": Save(false); break; case "saveas": Save(true); break; case "import": ImportDlg(); break; case "export": ExportDlg(); break; case "shot": Snapshot(); break; case "words": WordCut(); break; case "likewise": Likewise(); break; case "branch": Branches(); break; case "hop": E.Hop(); break; case "still": case "stillover": case "stillcopy": case "stillprev": case "stillnext": StillKey(id); break;
                case "zin": _tl.Zoom(1.5); break; case "zout": _tl.Zoom(1 / 1.5); break; case "fit": _tl.Fit(); break; case "full": _pv.Full(); break; case "set": SettingsDlg(); break; default: RunExtra(id); break;
            }
        }
        partial void RunExtra(string id);
    }
    /// <summary>단축키 표 (설정 화면에도 그대로 보여 준다)</summary>
    public static class Keymap
    {
        public sealed class Item { public string Id, Name, Group; public Keys K, K2, D, D2; public Edition Min; }
        static Item I(string g, string id, string n, Keys k, Keys k2 = Keys.None, Edition min = Edition.Cuts) => new Item { Group = g, Id = id, Name = n, K = k, K2 = k2, D = k, D2 = k2, Min = min };
        const Keys C = Keys.Control, S = Keys.Shift, A = Keys.Alt;
        public static readonly List<Item> All = new List<Item>
        {
            I("보기", "play", "재생 · 멈춤", Keys.Space), I("보기", "back1", "한 프레임 뒤로", Keys.Left), I("보기", "fwd1", "한 프레임 앞으로", Keys.Right), I("보기", "back10", "1초 뒤로", S | Keys.Left), I("보기", "fwd10", "1초 앞으로", S | Keys.Right), I("보기", "prev", "이전 이음매", Keys.Up), I("보기", "next", "다음 이음매", Keys.Down), I("보기", "home", "맨 앞", Keys.Home), I("보기", "end", "맨 끝", Keys.End), I("보기", "rev", "거꾸로 재생 (다시 누르면 더 빠르게)", Keys.H), I("보기", "stop", "멈춤", Keys.K), I("보기", "ff", "재생 (다시 누르면 더 빠르게)", Keys.L), I("보기", "full", "전체 화면", Keys.F11),
            I("자르기", "split", "지금 선에서 나누기", Keys.S, C | Keys.B), I("자르기", "head", "지금 선 앞쪽 지우기", Keys.Q), I("자르기", "tail", "지금 선 뒤쪽 지우기", Keys.W), I("자르기", "del", "고른 클립 지우기", Keys.Delete, Keys.Back), I("자르기", "join", "이음매 합치기", Keys.J), I("자르기", "mvl", "앞으로 옮기기", A | Keys.Left), I("자르기", "mvr", "뒤로 옮기기", A | Keys.Right), I("자르기", "mark", "표시 넣기 · 빼기", Keys.M),
            I("장면 캡처", "still", "지금 화면을 담아 타임라인에 넣기", Keys.F), I("장면 캡처", "stillover", "지금 화면을 담아 위에 겹치기", S | Keys.F, Keys.None, Edition.Edits), I("장면 캡처", "stillprev", "고른 장면을 앞 프레임으로 다시 찍기", C | Keys.Left, Keys.None, Edition.Edits), I("장면 캡처", "stillnext", "고른 장면을 뒤 프레임으로 다시 찍기", C | Keys.Right, Keys.None, Edition.Edits), I("장면 캡처", "stillcopy", "지금 화면을 클립보드로 복사", C | S | Keys.C),
            I("편집", "undo", "되돌리기", C | Keys.Z), I("편집", "redo", "다시 하기", C | Keys.Y, C | S | Keys.Z), I("편집", "copy", "복사", C | Keys.C), I("편집", "cut", "잘라내기", C | Keys.X), I("편집", "paste", "지금 선에 붙여넣기", C | Keys.V), I("편집", "dup", "복제", C | Keys.D), I("편집", "all", "모두 고르기", C | Keys.A),
            I("Edits", "title", "지금 선에 자막 넣기", Keys.T, Keys.None, Edition.Edits), I("Edits", "trans", "가까운 이음매에 겹쳐 바꾸기", Keys.D, Keys.None, Edition.Edits), I("Edits", "splitall", "모든 트랙 나누기", S | Keys.S, Keys.None, Edition.Edits), I("Edits", "tab1", "미디어 보기", C | Keys.D1, Keys.None, Edition.Edits), I("Edits", "tab2", "자막 보기", C | Keys.D2, Keys.None, Edition.Edits), I("Edits", "tab3", "믹서 보기", C | Keys.D3, Keys.None, Edition.Edits), I("Edits", "curve", "키프레임 곡선", Keys.F6, Keys.None, Edition.Edits), I("Edits", "narr", "내레이션 녹음", Keys.F7, Keys.None, Edition.Edits), I("Edits", "rec", "화면 · 웹캠 녹화", S | Keys.F7, Keys.None, Edition.Edits), I("Edits", "in", "시작 표시", Keys.I, Keys.None, Edition.Edits), I("Edits", "out", "끝 표시", Keys.O, Keys.None, Edition.Edits), I("Edits", "marks0", "시작 · 끝 표시 지우기", S | Keys.X, Keys.None, Edition.Edits), I("Edits", "slidel", "자리 옮기기 한 프레임 앞으로 (슬라이드)", C | A | Keys.Oemcomma, Keys.None, Edition.Edits), I("Edits", "slider", "자리 옮기기 한 프레임 뒤로 (슬라이드)", C | A | Keys.OemPeriod, Keys.None, Edition.Edits), I("LABS", "likewise", "방금 한 것 따라 하기", C | S | Keys.D, Keys.None, Edition.Edits), I("Edits", "branch", "갈래 (다른 컷 시험하기)", Keys.F4, Keys.None, Edition.Edits), I("Edits", "hop", "같은 장면에서 다른 갈래로 바꿔 보기", S | Keys.F4, Keys.None, Edition.Edits), I("Edits", "words", "글로 자르기", Keys.F5, Keys.None, Edition.Edits), I("Edits", "lift", "빈자리 남기고 지우기", S | Keys.Delete, Keys.None, Edition.Edits), I("Edits", "nest", "하나로 묶기 (중첩)", C | S | Keys.N, Keys.None, Edition.Edits), I("Edits", "multi", "멀티캠 창", Keys.F8, Keys.None, Edition.Edits), I("Edits", "take", "다음 테이크", S | Keys.T, Keys.None, Edition.Edits), I("Edits", "freeze", "고른 클립만 멈추기 (정지 화면)", Keys.None, Keys.None, Edition.Edits), I("Edits", "slipl", "내용 한 프레임 앞으로 (슬립)", A | Keys.Oemcomma, Keys.None, Edition.Edits), I("Edits", "slipr", "내용 한 프레임 뒤로 (슬립)", A | Keys.OemPeriod, Keys.None, Edition.Edits), I("Edits", "rolll", "이음매 한 프레임 앞으로 (롤)", C | Keys.Oemcomma, Keys.None, Edition.Edits), I("Edits", "rollr", "이음매 한 프레임 뒤로 (롤)", C | Keys.OemPeriod, Keys.None, Edition.Edits), I("Edits", "group", "묶기", C | Keys.G, Keys.None, Edition.Edits), I("Edits", "ungroup", "묶음 풀기", C | S | Keys.G, Keys.None, Edition.Edits), I("화면", "scope", "스코프 (화면 분석)", Keys.F9), I("Edits", "look", "꾸밈만 붙여넣기 (효과 · 색 · 위치)", C | A | Keys.V, Keys.None, Edition.Edits), I("Acts", "tab4", "효과 보기", C | Keys.D4, Keys.None, Edition.Acts),
            I("파일", "new", "새 프로젝트", C | Keys.N), I("파일", "open", "프로젝트 열기", C | Keys.O), I("파일", "save", "프로젝트 저장", C | Keys.S), I("파일", "saveas", "다른 이름으로 저장", C | S | Keys.S), I("파일", "import", "파일 가져오기", C | Keys.I), I("파일", "export", "내보내기", C | Keys.E), I("파일", "shot", "지금 화면을 사진으로 저장", C | S | Keys.E),
            I("화면", "zin", "크게 보기", Keys.Oemplus, Keys.Add), I("화면", "zout", "작게 보기", Keys.OemMinus, Keys.Subtract), I("화면", "fit", "전체 보기", S | Keys.Z), I("화면", "set", "설정", C | Keys.Oemcomma),
        };
        public static string Text(Keys k) { if (k == Keys.None) return ""; string s = ((k & C) != 0 ? "Ctrl+" : "") + ((k & S) != 0 ? "Shift+" : "") + ((k & A) != 0 ? "Alt+" : ""); var c = k & Keys.KeyCode; return s + (c == Keys.Left ? "←" : c == Keys.Right ? "→" : c == Keys.Up ? "↑" : c == Keys.Down ? "↓" : c == Keys.Oemplus || c == Keys.Add ? "+" : c == Keys.OemMinus || c == Keys.Subtract ? "-" : c == Keys.Oemcomma ? "," : c == Keys.Back ? "Backspace" : c.ToString()); }
    }

    /// <summary>자동 저장과 비정상 종료 뒤 복구</summary>
    public static class AutoSave
    {
        static string Dir => Path.Combine(Kit.DataDir, "autosave"); static readonly string Me = System.Diagnostics.Process.GetCurrentProcess().Id.ToString(); static string FileP => Path.Combine(Dir, Me + ".enow"); static long _saved = -1; static DateTime _at = DateTime.UtcNow;
        public static void Tick(Ed e) { if (!e.Dirty || e.Stamp == _saved || Prefs.AutoSaveSec <= 0 || (DateTime.UtcNow - _at).TotalSeconds < Prefs.AutoSaveSec) return; Now(e); }
        public static void Now(Ed e) { try { Directory.CreateDirectory(Dir); string t = FileP + ".tmp"; File.WriteAllText(t, e.P.ToJson()); if (File.Exists(FileP)) File.Delete(FileP); File.Move(t, FileP); File.WriteAllText(FileP + ".path", e.FilePath ?? ""); _saved = e.Stamp; _at = DateTime.UtcNow; } catch (Exception ex) { Kit.Log("자동 저장: " + ex.Message); } }
        public static void Clear() { _saved = -1; foreach (var f in new[] { FileP, FileP + ".path" }) try { File.Delete(f); } catch { } }
        public static IEnumerable<string> Files() { try { return Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.enow") : new string[0]; } catch { return new string[0]; } }
        /// <summary>주인 프로세스가 사라진 자동 저장들 (최근 것부터)</summary>
        public static List<string> Orphans() { try { if (!Directory.Exists(Dir)) return new List<string>(); return Directory.GetFiles(Dir, "*.enow").Where(f => { int id; if (!int.TryParse(Path.GetFileNameWithoutExtension(f), out id)) return true; if (id.ToString() == Me) return false; try { using (var p = System.Diagnostics.Process.GetProcessById(id)) return !p.ProcessName.StartsWith("CutSmith", StringComparison.OrdinalIgnoreCase); } catch { return true; } }).OrderByDescending(File.GetLastWriteTimeUtc).ToList(); } catch { return new List<string>(); } }
        public static string OrigOf(string f) { try { string s = File.ReadAllText(f + ".path").Trim(); return s == "" ? null : s; } catch { return null; } }
        static bool _asked;
        public static void Offer(IWin32Window owner)
        {
            if (_asked) return; _asked = true; var l = Orphans(); if (l.Count == 0) return; string f = l[0], o = OrigOf(f); int c = Dialogs.Choose(owner, I18n.F("지난번에 CutSmith 가 갑자기 꺼져 저장하지 못한 편집이 있습니다.\n\n{0} · {1}", o == null ? I18n.T("새 프로젝트") : Path.GetFileName(o), File.GetLastWriteTime(f).ToString("g")), "되살리기", "버리기"); if (c < 0) return;
            if (c == 0) try { Ed.I.Recover(f, o); Now(Ed.I); } catch (Exception ex) { Dialogs.Error(owner, ex.Message); return; } foreach (var x in l) foreach (var y in new[] { x, x + ".path" }) try { File.Delete(y); } catch { }
        }
    }
}
