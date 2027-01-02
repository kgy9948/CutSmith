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

    public sealed partial class MainForm : ThemedForm, IUpdateHost, IRebuildHere
    {
        readonly Ed E = Ed.I; TopBar _top; EditionSwitch _sw; NowBar _bar; TimelineView _tl; MediaList _list; Preview _pv; Inspector _ins; Panel _left; Label _note; readonly Timer _tick = new Timer { Interval = 15 }; DateTime _noteAt; bool _rebuild; int _idle;
        static Rectangle _bounds;
        public MainForm()
        {
            Cache.Again(); Scrub.Again();
            Keymap.Load(); _ed0 = E.Edition; T.DpiScale = T.FormScale(this); var t = T.Cur; Text = "CutSmith"; try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(T.Dpi(1320), wa.Width - 40), Math.Min(T.Dpi(840), wa.Height - 40)); MinimumSize = new Size(Math.Min(T.Dpi(980), wa.Width - 40), Math.Min(T.Dpi(620), wa.Height - 40)); StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; AllowDrop = true;
            Padding = new Padding(0, TitleH, 0, 0); LoadLay(); if (!_bounds.IsEmpty) { StartPosition = FormStartPosition.Manual; Bounds = _bounds; } SuspendLayout(); E.OpenPlayer();
            Parts(); ResumeLayout(false); PlaceTop(); _ins.RailLeft(Lay.Swap); PlaceLeft(); _tl.RowScale = Lay.RowV / 100.0; _tl.RowChanged = v => { Lay.RowV = (int)Math.Round(v * 100); SaveLay(); }; Place();
            E.Changed += OnEd; E.SelChanged += OnSel; E.Notice += Note; Updater.StateChanged += OnUpd; Kit.RebuildRequested += OnRebuild; FormClosed += (s, e) => { E.Changed -= OnEd; E.SelChanged -= OnSel; E.Notice -= Note; Updater.StateChanged -= OnUpd; Kit.RebuildRequested -= OnRebuild; _tick.Dispose(); _coT?.Dispose(); E.Did -= OnDid; E.Changed -= RailTabs; }; OnEd(); _tick.Tick += (s, e) => Tick(); _tick.Start();
            Shown += (s, e) => { NowBoot.Play(this); if (KeyNow() != _layKey) { LoadLay(); Relay(); } if (Lay.Pop) PopOut(true); Moved_(); };
            Shown += async (s, e) => { _pv.Attach(); FxCat.Warm(); await System.Threading.Tasks.Task.Delay(300); if (IsDisposed) return; if (E.Player == IntPtr.Zero && !DevShot.On) Dialogs.Error(this, I18n.T("영상 엔진을 시작하지 못했습니다.") + "\n\n" + (En.LoadError ?? "")); if (!DevShot.On) Welcome(); await System.Threading.Tasks.Task.Delay(1500); if (IsDisposed || DevShot.On) return; Hw.Start(); Cache.TrimDisk(E.P.Media.Select(m => m.Path)); Ed.SweepStills(); await Updater.CheckAsync(false); };
        }
        /// <summary>창 안의 것을 모두 만든다. 처음 한 번, 그리고 테마 · 언어 · 배율이 바뀌었을 때 같은 창 안에서 다시 (InPlace.cs)</summary>
        void Parts()
        {
            var t = T.Cur; _pv = new Preview(E) { Import = ImportDlg, FilesDropped = f => Files(f, -1), NeedEdits = ToEdits }; _tl = new TimelineView(E) { Dock = DockStyle.Bottom, FilesDropped = Files, DropFirst = Files, ClipMenu = ClipMenu, TrackMenu = TrackMenu, SeqMenu = SeqMenu }; _bar = new NowBar(E, () => SilenceDialog.Run(E, this)) { CenterX = () => _tl.CenterX, ZoomBy = f => _tl.Zoom(f), Fit = () => _tl.Fit(), Capture = () => CaptureNow(Prefs.StillAt), CaptureMenu = (c, p) => StillMenu().Show(c, p) }; _ins = new Inspector(E) { Export = ExportDlg, GoShot = GoShot, PickPen = PenOf, PickZoom = a => _pv.PickZoom(a), PickColor = (a, c) => _pv.PickColor(a, c), Fold = () => ToggleSide(false), ToEd = SetEdition, Run = SideRun }; ((PvBar)_pv.BarC).Pop = () => PopOut(_popF == null);
            _list = new MediaList(E) { Import = ImportDlg, FilesDropped = f => Files(f, -2) }; _left = new Panel { Dock = DockStyle.Left, Width = T.Dpi(248), BackColor = t.Window }; BuildLeft();
            _note = new Label { AutoSize = true, BackColor = Kit.Mix(t.Surface, t.Text, .12), ForeColor = t.Text, Padding = new Padding(T.Dpi(12), T.Dpi(7), T.Dpi(12), T.Dpi(7)), Visible = false };
            var mid = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; mid.Controls.Add(_pv); mid.Controls.Add(_note); _note.BringToFront(); Controls.Add(mid); Controls.Add(_ins); Controls.Add(_left); Controls.Add(_bar); Controls.Add(_tl); MakeLay(mid); MakeCoach();
            _top = new TopBar(); _top.Add("open", "\uE8E5", "프로젝트 열기 (Ctrl+O)", OpenMenu); _top.Add("save", "\uE74E", "프로젝트 저장 (Ctrl+S)", () => Save(false));
#if !LINUX
            _top.Add("rec", "\uE7C8", "화면 · 웹캠 녹화 (Shift+F7)", Record);
#endif
            _top.Add("tools", "\uE90F", "도구", () => ToolsMenu().Show(_top, new Point(0, _top.Height))); _top.Add("export", "\uEDE1", "내보내기 (Ctrl+E)", ExportDlg, () => E.P.Dur > 0); _top.Add("layout", "\uE90D", "배치 바꾸기 (판 크기 · 자리 · 미리보기 따로 띄우기)", () => LayMenu(_top, new Point(_top.Width - T.Dpi(68), _top.Height))); _top.Add("set", "\uE713", "설정", SettingsDlg); Controls.Add(_top); _sw = new EditionSwitch(E) { Pick = SetEdition, Visible = EditionInfo.Max > Edition.Cuts }; Controls.Add(_sw); _top.BringToFront(); _sw.BringToFront();
        }
        void OnRebuild() { }
        partial void BuildLeft();
        /// <summary>1.10 까지 쓰던 사람에게 한 번만: 무엇이 어디로 갔는지</summary>
        void Moved_() { if (Kit.GetBool("lay.told", false)) return; Kit.Set("lay.told", true); if (!DevShot.On && Kit.GetBool("setup.done", false)) Note(I18n.T("양옆 판이 탭으로 바뀌었습니다. 크기 · 위치는 오른쪽 '화면' 탭과 미리보기에, 담은 장면은 왼쪽 '장면' 탭에 있습니다. 경계를 끌면 크기가 바뀝니다.")); }
        void SideRun(string id) { if (id == "quiet") SilenceDialog.Run(E, this); else if (id == "speech") SpeechDlg(); else if (id == "ken") _pv.Ken(); else if (id == "match") { if (E.One != null) MatchClip(E.One); } else if (id == "convert") { if (E.One != null) ConvClipDlg(E.One, true); } else if (id == "oddlist") OddList(); else Run(id); }
        void PlaceTop() { if (_top == null) return; _top.Fit(TitleH); _top.Location = new Point(ClientSize.Width - T.Dpi(46) * 3 - _top.Width - T.Dpi(8), 0); _sw.Location = new Point(Math.Max(T.Dpi(8), Math.Min((ClientSize.Width - _sw.Width) / 2, _top.Left - _sw.Width - T.Dpi(8))), (TitleH - _sw.Height) / 2); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); PlaceTop(); Place(); }
        protected override bool HandlesDpi => true;
        protected override void OnMonitorDpi(int dpi, bool atOpen) { float ms = dpi / (float)T.SystemDpi; if (Math.Abs(ms - T.MonScale) < .01f) return; T.MonScale = ms; Kit.RequestRebuild(); }
        Edition _ed0; void OnEd() { if (IsHandleCreated && !_asking && !_rebuild && (E.Fresh.Count > 0 || E.First != null)) BeginInvoke(new Action(MatchFresh)); if (E.Edition != _ed0 && IsHandleCreated && !_rebuild) { _ed0 = E.Edition; BeginInvoke(new Action(ApplyEdition)); }   // 더 높은 판의 프로젝트를 열었다 → 화면을 그 판으로
            string s = (E.FilePath != null ? Path.GetFileNameWithoutExtension(E.FilePath) : I18n.T(E.Guest == 1 ? "샘플" : E.Guest == 2 ? "따라 하기" : "새 프로젝트")) + (E.Dirty && E.Guest != 2 ? " •" : ""); if (E.FilePath != null) Names.Keep("CutSmith  ·  " + s); if (s != Subtitle) { Subtitle = s; Invalidate(new Rectangle(0, 0, ClientSize.Width, TitleH)); } _top?.Invalidate(); }
        void OnSel() { }
#if !LINUX
        /// <summary>Alt 를 눌렀다 떼면 창 메뉴로 포커스가 가 버리는 것을 막는다 (Alt + 휠 · Alt 로 끌기). Alt+Space 는 그대로</summary>
        protected override void WndProc(ref Message m) { if (m.Msg == 0x112 && ((long)m.WParam & 0xFFF0) == 0xF100 && m.LParam == IntPtr.Zero) return; base.WndProc(ref m); }
#endif
        void Note(string s) { if (InvokeRequired) { BeginInvoke(new Action(() => Note(s))); return; } _note.MaximumSize = new Size(Math.Max(T.Dpi(200), _note.Parent.Width - T.Dpi(24)), 0); _note.Text = s; _note.Visible = true; _note.Location = new Point((_note.Parent.Width - _note.Width) / 2, _note.Parent.Height - _note.Height - (_popF == null ? _pv.BarC.Height : 0) - T.Dpi(12)); _noteAt = DateTime.UtcNow.AddSeconds(Math.Max(2, s.Length / 14.0)); }
        // 재생이 계속 끊기면 한 번만 프록시를 권한다
        int _hv0; DateTime _hvAt; bool _hvSaid;
        void HeavyHint() { if (_hvSaid || !E.Playing || E.Rate != 1) { _hvAt = DateTime.MinValue; return; } if (_hvAt == DateTime.MinValue) { _hvAt = DateTime.UtcNow; En.en_state(E.Player, out var a); _hv0 = a.Dropped; return; } double s = (DateTime.UtcNow - _hvAt).TotalSeconds; if (s < 3) return; En.en_state(E.Player, out var b); E.PeakL = Math.Max(E.PeakL, b.L); E.PeakR = Math.Max(E.PeakR, b.R); int d = b.Dropped - _hv0; _hv0 = b.Dropped; _hvAt = DateTime.UtcNow; if (d > s * E.P.Fn / E.P.Fd * .3 && E.P.Media.Any(m => m.Kind == "video" && m.H > Prefs.ProxyH && Cache.ProxyOf(m) == null)) { _hvSaid = true; Note(I18n.T("이 PC 에는 무거운 화면이라 끊깁니다. 미디어 목록에서 오른쪽 클릭 › 프록시 만들기를 하면 부드러워집니다. 결과물은 원본으로 만듭니다.")); } }
        int _scT; void Tick()
        {
            if (_late && _idle % 20 == 0) RebuildHere(); E.Poll(); HeavyHint(); Cache.Hold = E.Playing; if (++_scT % 20 == 0) Scrub.Tick(E); Levels.Poll(E); _tl.Tick(); if (_note.Visible && DateTime.UtcNow > _noteAt) _note.Visible = false; if (E.Playing || !ContainsFocus) { if (E.Playing) _idle = 0; } if (++_idle == 60 * 45 && E.Player != IntPtr.Zero && !E.Playing) En.en_trim(E.Player);   // 45초 쉬면 디코더와 텍스처를 놓아 준다
            if (_idle % 60 == 0) AutoSave.Tick(E);
        }
        void OnUpd() { if (InvokeRequired) { try { BeginInvoke(new Action(OnUpd)); } catch { } return; } if (IsDisposed || Updater.Pending == null) return; Note(I18n.F(Updater.AutoInstall ? "새 버전 v{0} 를 받아 두었습니다. 창을 닫으면 설치됩니다." : "새 버전 v{0} 를 받아 두었습니다. 도구 › 업데이트에서 설치할 수 있습니다.", Updater.Pending.VerText)); }
        /// <summary>지금 업데이트하면 안 되는 이유</summary>
        public string UpdateBlock => Queue.Running ? "내보내기 대기열이 끝난 뒤에 업데이트하세요." : E.Dirty && (E.P.Media.Count > 0 || E.P.Dur > 0) ? "저장하지 않은 편집이 있습니다. 프로젝트를 저장한 뒤 업데이트하세요." : null;
        public void QuitForUpdate() => Application.Exit(); public void UpdateDlg() { E.Pause(); UpdateForm.Open(this); }

        // ── 파일 ──
        public void ImportDlg() { using (var d = new OpenFileDialog { Multiselect = true, Title = I18n.T("파일 가져오기"), InitialDirectory = Prefs.LastDir, Filter = I18n.T("영상 · 소리 · 사진") + "|" + string.Join(";", Ed.Exts.Select(x => "*." + x)) + "|" + I18n.T("모든 파일") + "|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) { Prefs.LastDir = Path.GetDirectoryName(d.FileName); Files(d.FileNames, -1); } }
        void Files(string[] fs, int at) => Files(fs, at, 0);
        void Files(string[] fs, int at, long lead)
        {
            var pj = fs.FirstOrDefault(f => f.EndsWith(".enow", StringComparison.OrdinalIgnoreCase) || Pack.Is(f)); if (pj != null) { OpenFile(pj); return; } var l = fs.SelectMany(f => Directory.Exists(f) ? Directory.GetFiles(f).Where(Ed.CanOpen).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase) : (IEnumerable<string>)new[] { f }).ToList(); if (Special(l, at)) return; UseWaitCursor = true; List<string> er; bool first = E.P.Dur == 0; E.MatchUi = true; try { er = E.AddFiles(l, at, lead); } finally { E.MatchUi = false; UseWaitCursor = false; } if (first && E.P.Dur > 0) { _tl.Fit(); E.Seek(lead); } if (er.Count > 0) Dialogs.Error(this, string.Join("\n", er.Take(8)) + (er.Count > 8 ? "\n… " + (er.Count - 8) : ""), "가져오지 못한 파일");
            if (Prefs.ProxyAuto > 0) foreach (var m in E.P.Media.Where(m => m.Kind == "video" && m.H >= Prefs.ProxyAuto)) Cache.MakeProxy(m);
        }
        bool Special(List<string> l, int at) { bool r = false; SpecialX(l, at, ref r); return r; } partial void SpecialX(List<string> l, int at, ref bool done);
        /// <summary>닫으면 사라질 편집이 있는지 (따라 하기는 빼고)</summary>
        bool Unsaved => E.Guest != 2 && E.Dirty && (E.P.Media.Count > 0 || E.P.Dur > 0);
        new bool Leave() { if (E.Guest == 2 || E.Guest == 1 && !E.Dirty) return true; if (E.Guest == 1) { int k = Dialogs.Choose(this, "샘플을 고쳤습니다. 내 프로젝트로 남길까요?", "남기기", "버리기", "취소"); return k == 0 ? KeepGuest() : k == 1; } if (!E.Dirty || (E.P.Media.Count == 0 && E.P.Dur == 0)) return true; int c = Dialogs.Choose(this, "저장하지 않은 편집이 있습니다. 저장할까요?", "저장", "저장 안 함", "취소"); return c == 0 ? Save(false) : c == 1; }
        public void OpenFile(string p) { if (Pack.Is(p)) { OpenPack(p); return; } if (!Leave()) return; try { E.Open(p); _tl.Fit(); int n = E.P.Media.Count(m => m.Missing); if (n > 0) { Note(I18n.F("찾을 수 없는 파일이 {0}개 있습니다. 미디어 선반에서 다시 연결하세요.", n)); if (!DevShot.On) BeginInvoke(new Action(RelinkAll)); } } catch (Exception ex) { var old = Ed.VersionsOf(p); if (old.Count == 0) { Dialogs.Error(this, ex.Message, "열 수 없음"); return; } if (Dialogs.Choose(this, ex.Message + "\n\n" + I18n.F("CutSmith 가 남겨 둔 앞의 저장({0})으로 열까요?", File.GetLastWriteTime(old[0]).ToString("g")), "그것으로 열기", "취소") != 0) return; try { E.Recover(old[0], p); _tl.Fit(); } catch (Exception x) { Dialogs.Error(this, x.Message, "열 수 없음"); } } }
        void OpenMenu()
        {
            var m = Menu_(); Add(m, "새 프로젝트", () => { if (Leave()) E.New(); }, "Ctrl+N"); Add(m, "프로젝트 열기…", OpenDlg, "Ctrl+O"); Add(m, "다른 이름으로 저장…", () => Save(true), "Ctrl+Shift+S"); Add(m, "휴대폰으로 보낼 묶음 만들기…", MakePack); var rs = Ed.Recents.Where(File.Exists).ToList(); if (rs.Count > 0) { m.Items.Add(new ToolStripSeparator()); foreach (var r in rs) { var it = new ToolStripMenuItem(Names.Keep(Path.GetFileNameWithoutExtension(r)).Replace("&", "&&")) { ToolTipText = r }; string p = r; it.Click += (s, e) => OpenFile(p); m.Items.Add(it); } } m.Items.Add(new ToolStripSeparator()); Add(m, "다른 프로젝트에서 가져오기…", TakeDlg); Add(m, "샘플 타임라인 열기", () => OpenGuest(1)); Add(m, "따라 하기 (2~3분)", () => OpenGuest(2, Math.Max(0, Guide.Saved))); m.Show(_top, new Point(0, _top.Height));
        }
        void OpenDlg() { using (var d = new OpenFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow;*.enowz", InitialDirectory = Kit.Get("proj.dir", "") }) if (d.ShowDialog(this) == DialogResult.OK) { Kit.Set("proj.dir", Path.GetDirectoryName(d.FileName)); OpenFile(d.FileName); } }
        bool Save(bool ask)
        {
            if (E.Guest > 0) return KeepGuest(); string p = E.FilePath; if (ask || p == null) using (var d = new SaveFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow", InitialDirectory = Kit.Get("proj.dir", ""), FileName = p != null ? Path.GetFileName(p) : Path.GetFileNameWithoutExtension(E.P.Media.FirstOrDefault()?.Path ?? I18n.T("새 프로젝트")) + ".enow" }) { if (d.ShowDialog(this) != DialogResult.OK) return false; p = d.FileName; Kit.Set("proj.dir", Path.GetDirectoryName(p)); }
            try { E.Save(p); AutoSave.Clear(); Note(I18n.T("저장했습니다.")); return true; } catch (Exception ex) { Dialogs.Error(this, ex.Message, "저장하지 못했습니다"); return false; }
        }
        public void ExportDlg() { if (E.P.Dur == 0) return; E.Pause(); using (var d = new ExportDialog(E)) d.ShowDialog(this); if (Guide.On && Guide.From != null) Guide.From.Exported = true; }
        public void SettingsDlg() => SettingsDlg(null);
        public void SettingsDlg(string page) { E.Pause(); using (var d = new SettingsForm()) { if (page != null) d.Shown += (s, a) => d.ShowPage(page); d.StartPosition = FormStartPosition.CenterParent; d.ShowDialog(this); } if (IsDisposed) return; E.ApplyPlayer(); E.Push(); _tl.Invalidate(); _bar.Invalidate(); }
        void SetEdition(Edition e)
        {
            if (e == E.Edition) return; var need = E.P.Needs(); if (e < need) { Dialogs.Info(this, I18n.F("이 프로젝트에는 {0} 판의 편집이 들어 있어 더 낮은 판으로 바꾸면 화면에 보이지 않습니다. 편집은 그대로 남습니다.", EditionInfo.Names[(int)need])); } E.Edition = e; Prefs.Edition = e; _ed0 = e; ApplyEdition();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_rebuild && e.CloseReason == CloseReason.UserClosing && !DevShot.On) { if (Queue.Running && !Dialogs.Confirm(this, "내보내기 대기열이 아직 끝나지 않았습니다. 닫으면 멈춥니다. 닫을까요?", "닫기")) { e.Cancel = true; return; } if (!Leave()) { e.Cancel = true; return; } } base.OnFormClosing(e); if (e.Cancel) return; if (e.CloseReason == CloseReason.WindowsShutDown && !_rebuild) { if (Unsaved) AutoSave.Now(E); return; }   // 다른 앱이 종료를 막으면 계속 써야 하므로 여기서는 담아 두기만
            _closing = true; if (_rebuild) return; _tick.Stop(); E.Pause(); if (e.CloseReason != CloseReason.UserClosing && Unsaved && !DevShot.On) AutoSave.Now(E); else AutoSave.Clear(); Queue.Quit(); Scrub.Quit(); Cache.Quit(); if (E.Player != IntPtr.Zero) { En.en_close(E.Player); E.Player = IntPtr.Zero; } if (e.CloseReason == CloseReason.UserClosing && !Kit.Relaunching && Updater.Pending != null && Updater.AutoInstall && !DevShot.On) Updater.ApplyPending(false);
        }

        // ── 메뉴 ──
        static ContextMenuStrip Menu_() => new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font, ShowImageMargin = false };
        /// <summary>key 는 1.9 때의 키 글자로 적는다. 화면에는 지금 고른 벌의 키가 나온다</summary>
        static void Add(ContextMenuStrip m, string s, Action a, string key = null, bool en = true) { var it = new ToolStripMenuItem(I18n.T(s)) { Enabled = en, ShortcutKeyDisplayString = Keymap.Shown(key) }; it.Click += (x, y) => a(); m.Items.Add(it); }
        public static Bitmap Frame(Ed e, long t, int w, int h) { var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb); var d = b.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); int r = En.en_frame(e.Player, Math.Min(t, Math.Max(0, e.P.Dur - e.P.Frame)), w, h, d.Scan0); b.UnlockBits(d); if (r == 0) return b; b.Dispose(); return null; }

        // ── 단축키 ──
        /// <summary>시험: 사용자의 포커스 · 키보드와 무관하게 단축키를 넣는다</summary>
        public void TestIme(int scan, Keys mods = Keys.None) { var m = Message.Create(Handle, 0x100, (IntPtr)0xE5, (IntPtr)(scan << 16 | 1)); ProcessCmdKey(ref m, Keys.ProcessKey | mods); }   // 한글이 켜진 채 누른 글자 키
        public void TestKey(Keys k) { var m = Message.Create(Handle, 0x100, (IntPtr)(int)(k & Keys.KeyCode), IntPtr.Zero); ProcessCmdKey(ref m, k); }
        protected override bool ShowWithoutActivation => DevShot.On || base.ShowWithoutActivation;
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            bool typing = ActiveCtl(this) is TextBox || _pv.EditBox != null; _idle = 0; if (!typing) k = Keymap.Real(ref msg, k); if (_pv.KenP != null && (k == Keys.Escape || k == Keys.Enter)) { _pv.KenP.End(k == Keys.Enter); return true; } if (k == Keys.Escape && _tl.CancelDrag()) return true; if (!typing && _pv.Key_(k)) return true; if (typing && (k & (Keys.Control | Keys.Alt)) == 0 && (k & Keys.KeyCode) < Keys.F1) return base.ProcessCmdKey(ref msg, k); if (typing && (k == (Keys.Control | Keys.C) || k == (Keys.Control | Keys.V) || k == (Keys.Control | Keys.X) || k == (Keys.Control | Keys.A) || k == (Keys.Control | Keys.Z) || k == (Keys.Control | Keys.Y))) return base.ProcessCmdKey(ref msg, k);
            if (!typing && CamKey(k)) return true; var hit = Keymap.Find(k, E.Edition); if (hit != null && (!typing || Keymap.WhileTyping(hit, k))) { Run(hit.Id); return true; } return base.ProcessCmdKey(ref msg, k);
        }
        static Control ActiveCtl(ContainerControl c) { Control a = c.ActiveControl; while (a is ContainerControl x && x.ActiveControl != null) a = x.ActiveControl; if (a is TInput i && i.Box.Focused) return i.Box; return a != null && !(a is TextBox) ? Find(a) ?? a : a; }
        static Control Find(Control c) { foreach (Control x in c.Controls) { if (x is TextBox && x.Focused) return x; var r = Find(x); if (r != null) return r; } return null; }
        /// <summary>시험: 무엇이 불렸는지만 본다</summary>
        public static Action<string> Ran;
        public void Run(string id)
        {
            if (Ran != null) { Ran(id); return; }
            switch (id)
            {
                case "play": E.Toggle(); break; case "back1": E.Step(-1); break; case "fwd1": E.Step(1); break; case "back10": E.Step(-(int)Math.Round(E.P.Fn / (double)E.P.Fd)); break; case "fwd10": E.Step((int)Math.Round(E.P.Fn / (double)E.P.Fd)); break; case "prev": E.PrevCut(); break; case "next": E.NextCut(); break; case "home": E.Seek(0); break; case "end": E.Seek(E.P.Dur); break;
                case "rev": E.Play(E.Playing && E.Rate < 0 ? Math.Max(-4, E.Rate * 2) : -1); break; case "stop": E.Pause(); break; case "ff": E.Play(E.Playing && E.Rate > 0 ? Math.Min(4, E.Rate * 2) : 1); break;
                case "split": E.Split(); break; case "head": E.CutHead(); break; case "tail": E.CutTail(); break; case "del": E.Delete(); break; case "join": { int n = E.Join(); E.Say(n == 0 ? I18n.T("그대로 이어지는 조각이 아니라 합칠 수 없습니다.") : I18n.F("이음매 {0}곳을 합쳤습니다.", n)); break; }
                case "dup": E.Duplicate(); break; case "copy": E.Copy(); break; case "paste": E.Paste(); break; case "cut": E.Copy(); E.Delete(); break; case "all": E.Select(E.P.Tracks.Where(t => E.Edition != Edition.Cuts || t == E.P.Main).SelectMany(t => t.Clips).Select(c => c.Id).ToArray()); break; case "mvl": E.MoveBy(-1); break; case "mvr": E.MoveBy(1); break; case "labelname": NameLabel(E.Now); break; case "mark": E.Marker(); break;
                case "undo": E.Undo(); break; case "redo": E.Redo(); break; case "new": if (Leave()) E.New(); break; case "open": OpenDlg(); break; case "save": Save(false); break; case "saveas": Save(true); break; case "import": ImportDlg(); break; case "export": ExportDlg(); break; case "shot": Snapshot(); break; case "words": WordCut(); break; case "likewise": Likewise(); break; case "branch": Branches(); break; case "hop": E.Hop(); break; case "still": case "stillover": case "stillcopy": case "stillprev": case "stillnext": StillKey(id); break;
                case "zin": _tl.Zoom(1.5); break; case "zout": _tl.Zoom(1 / 1.5); break; case "fit": _tl.Fit(); break; case "full": _pv.Full(); break; case "set": SettingsDlg(null); break; default: if (!KeyAct(id)) RunExtra(id); break;
            }
        }
        partial void RunExtra(string id);
    }
    /// <summary>자동 저장과 비정상 종료 뒤 복구</summary>
    public static class AutoSave
    {
        static string Dir => Path.Combine(Kit.DataDir, "autosave"); static readonly string Me = System.Diagnostics.Process.GetCurrentProcess().Id.ToString(); static string FileP => Path.Combine(Dir, Me + ".enow"); static long _saved = -1; static DateTime _at = DateTime.UtcNow;
        public static void Tick(Ed e) { if (e.Guest == 2 || !e.Dirty || e.Stamp == _saved || Prefs.AutoSaveSec <= 0 || (DateTime.UtcNow - _at).TotalSeconds < Prefs.AutoSaveSec) return; Now(e); }
        public static void Now(Ed e) { try { Directory.CreateDirectory(Dir); string t = FileP + ".tmp"; File.WriteAllText(t, e.P.ToJson(false, true)); if (File.Exists(FileP)) File.Delete(FileP); File.Move(t, FileP); File.WriteAllText(FileP + ".path", e.FilePath ?? ""); _saved = e.Stamp; _at = DateTime.UtcNow; } catch (Exception ex) { Kit.Log("자동 저장: " + ex.Message); } }
        public static void Clear() { _saved = -1; foreach (var f in new[] { FileP, FileP + ".path" }) try { File.Delete(f); } catch { } }
        public static IEnumerable<string> Files() { try { return Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.enow") : new string[0]; } catch { return new string[0]; } }
        /// <summary>주인 프로세스가 사라진 자동 저장들 (최근 것부터)</summary>
        public static List<string> Orphans() { try { if (!Directory.Exists(Dir)) return new List<string>(); return Directory.GetFiles(Dir, "*.enow").Where(f => { int id; if (!int.TryParse(Path.GetFileNameWithoutExtension(f), out id)) return true; if (id.ToString() == Me) return false; try { using (var p = System.Diagnostics.Process.GetProcessById(id)) return !p.ProcessName.StartsWith("CutSmith", StringComparison.OrdinalIgnoreCase); } catch { return true; } }).OrderByDescending(File.GetLastWriteTimeUtc).ToList(); } catch { return new List<string>(); } }
        public static string OrigOf(string f) { try { string s = File.ReadAllText(f + ".path").Trim(); return s == "" ? null : s; } catch { return null; } }
        static bool _asked;
        public static void Offer(IWin32Window owner)
        {
            if (_asked) return; _asked = true; if (Ed.I.Dirty && Ed.I.P.Media.Count > 0) return;   // 영상을 열며 켰다: 다음에 켤 때 묻는다
            try { if (File.Exists(FileP)) foreach (var x in new[] { "", ".path" }) File.Move(FileP + x, Path.Combine(Dir, "x" + DateTime.UtcNow.Ticks + ".enow" + x)); } catch { }   // 번호가 같은 옛 프로세스의 것
            // 창이 여러 개였으면 하나씩 묻는다. 고르지 않은 것은 지우지 않는다
            var l = Orphans(); for (int i = 0; i < l.Count; i++)
            {
                string f = l[i], o = OrigOf(f); int left = l.Count - i - 1, c = Dialogs.Choose(owner, I18n.F("지난번에 CutSmith 가 갑자기 꺼져 저장하지 못한 편집이 있습니다.\n\n{0} · {1}", o == null ? I18n.T("새 프로젝트") : Path.GetFileName(o), File.GetLastWriteTime(f).ToString("g")) + (left > 0 ? "\n\n" + I18n.F("이것 말고도 {0}개가 더 있습니다. 하나를 되살리면 나머지는 다음에 켤 때 다시 묻습니다.", left) : ""), "되살리기", "버리기"); if (c < 0) return;
                if (c == 0) try { Ed.I.Recover(f, o); Now(Ed.I); } catch (Exception ex) { Dialogs.Error(owner, ex.Message); continue; } foreach (var y in new[] { f, f + ".path" }) try { File.Delete(y); } catch { } if (c == 0) return;
            }
        }
    }
}
