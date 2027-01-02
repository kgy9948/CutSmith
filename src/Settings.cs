// 설정 창과 처음 실행 설정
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
    public sealed partial class SettingsForm : KitForm
    {
        protected override bool ShowWithoutActivation => DevShot.On;
        bool _reopen;
        public SettingsForm() : base(860, 660)
        {
            Text = I18n.T("설정"); ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; Content.ControlAdded += (s, e) => { var c = e.Control; c.HandleCreated += (a, b) => Native.DarkScroll(c); if (c.IsHandleCreated) Native.DarkScroll(c); }; AddPage("look", "화면", "\uE790", Look); AddPage("hw", "하드웨어 가속", "\uE950", Hard); AddPage("mem", "미리보기 · 메모리", "\uE9D9", Mem); AddPage("keys", "단축키", "\uE765", Keys_); AddPage("labs", "LABS", "\uE945", Labs_); AddPage("about", "정보", "\uE946", About);
            FormClosed += (s, e) => { Hw.Ready -= OnHw; if (_reopen) Ed.I.Reopen(); }; Hw.Ready += OnHw; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }
        void OnHw() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => { if (Page == "hw") RefreshPage(); })); } catch { } }
        void Re() { MainForm.Reopen = Page; MarkRebuilding(); Close(); Kit.RequestRebuild(); }
        public static void Combo(TCard c, string label, string[] names, int sel, Action<int> set, int w = 280) { var k = new TCombo(w, names.Select(n => (object)I18n.T(n)).ToArray()); k.SelectedIndex = Math.Max(0, sel); k.SelectedIndexChanged += (s, e) => set(k.SelectedIndex); Row(c, label, k); }
        void Look(FlowLayoutPanel f)
        {
            Header(f, "화면"); var c = new TCard("모양"); var ts = new[] { "auto", "light", "dark" }; Combo(c, "테마", ts.Select(Kit.ThemeLabel).ToArray(), Array.IndexOf(ts, Kit.Get("theme", "auto")), i => { Kit.Set("theme", ts[i]); Re(); }); var ls = new[] { "auto", "ko", "en" }; Combo(c, "언어", new[] { Names.AutoLang, "한국어", "English" }, Array.IndexOf(ls, Kit.Get("lang", "auto")), i => { Kit.Set("lang", ls[i]); Re(); }); var bt = BootCheck(); if (bt != null) Full(c, bt); f.Controls.Add(c);
            var t = new TCard("타임라인"); Combo(t, "지금 선", new[] { "가운데에 고정 (필름이 움직임)", "선이 움직임" }, Prefs.FixedNow ? 0 : 1, i => Prefs.FixedNow = i == 0); var sn = new TCheck("자석: 가장자리에 달라붙기 (Alt 를 누르면 잠깐 끔)") { Checked = Prefs.Snap }; sn.CheckedChanged += (s, e) => Prefs.Snap = sn.Checked; Full(t, sn); var sl = new TCheck("지금 선도 이음매 · 표시에 살짝 걸리기") { Checked = Prefs.SnapLine }; sl.CheckedChanged += (s, e) => Prefs.SnapLine = sl.Checked; Full(t, sl); f.Controls.Add(t);
            var wc = new TCard("타임라인 위의 휠", "트랙 이름 위에서는 늘 위아래로 움직입니다"); var wa = TimelineView.WheelDo; var wcs = new List<TCombo>(); var wsN = new[] { I18n.T("직접 고름") }.Concat(TimelineView.WheelSets.Select(x => x.Key == "CutSmith" ? x.Key : I18n.F("{0} 처럼", x.Key))).ToArray(); bool wb = false; int WsAt() => 1 + Array.FindIndex(TimelineView.WheelSets, x => x.Value.Select((v, i) => TimelineView.WheelOf(i) == v).All(b => b));
            var ws = new TCombo(280, wsN.Cast<object>().ToArray()) { SelectedIndex = WsAt() }; ws.SelectedIndexChanged += (s, e) => { if (wb || ws.SelectedIndex < 1) return; wb = true; var v = TimelineView.WheelSets[ws.SelectedIndex - 1].Value; for (int i = 0; i < v.Length; i++) { TimelineView.WheelSet(i, v[i]); wcs[i].SelectedIndex = v[i]; } wb = false; }; Row(wc, "한꺼번에 고르기", ws);
            for (int i = 0; i < TimelineView.WheelKey.Length; i++) { int q = i; var cb = new TCombo(280, wa.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = TimelineView.WheelOf(i) }; cb.SelectedIndexChanged += (s, e) => { if (wb || cb.SelectedIndex < 0) return; TimelineView.WheelSet(q, cb.SelectedIndex); wb = true; ws.SelectedIndex = WsAt(); wb = false; }; wcs.Add(cb); Row(wc, TimelineView.WheelKey[i], cb); } f.Controls.Add(wc);
            var mt = new TCard("프레임 매치", "프로젝트와 크기 · 비율 · 프레임 속도가 다른 영상이 들어올 때"); Row(mt, "할 일", Inspector.MatchCombo(0)); f.Controls.Add(mt);
            var a = new TCard("자동 저장"); var secs = new[] { 10, 20, 60, 180, 0 }; Combo(a, "편집 중 저장 간격", new[] { "10초", "20초", "1분", "3분", "끄기" }, Array.IndexOf(secs, Prefs.AutoSaveSec), i => Prefs.AutoSaveSec = secs[i]); Full(a, Sub("앱이 갑자기 꺼져도 다음에 켤 때 되살릴 수 있습니다. 원래 프로젝트 파일은 직접 저장할 때만 바뀝니다.")); f.Controls.Add(a);
        }
        void Hard(FlowLayoutPanel f)
        {
            Header(f, "하드웨어 가속", "실제로 한 장씩 풀고 압축해 본 결과입니다. 안 되는 장치는 자동으로 소프트웨어가 대신합니다."); var c = new TCard("쓸 장치"); var ds = new List<int> { 0, 1 }; var dn = new List<string> {
#if LINUX
                "소프트웨어 (CPU)" }; ds.Remove(1);
#else
                "자동 (GPU — Quick Sync · Radeon · NVIDIA 공용)", "소프트웨어 (CPU)" };
#endif
            if (Hw.Dec("h264", "cuvid")) { ds.Add(2); dn.Add("NVIDIA NVDEC (전용 디코더)"); } if (Hw.Dec("h264", "qsv")) { ds.Add(3); dn.Add("Intel Quick Sync (전용 디코더)"); } if (Hw.Dec("h264", "amf")) { ds.Add(4); dn.Add("AMD AMF (전용 디코더)"); }
            Combo(c, "영상 풀기", dn.ToArray(), ds.IndexOf(Prefs.Decode), i => { Prefs.Decode = ds[i]; _reopen = true; }, 360); var es = new List<string> { "auto" }; es.AddRange(Hw.Vendors.Where(v => new[] { "h264", "hevc", "av1" }.Any(k => Hw.Enc(k, v)))); es.Add("sw"); Combo(c, "압축하기 (기본값)", es.Select(Hw.Name).ToArray(), es.IndexOf(Prefs.Encoder), i => { Prefs.Encoder = es[i]; Kit.Set("ex.enc", es[i]); }, 360);
            var gs = Hw.Gpus(); if (gs.Count > 1) { var gi = new List<int> { -1 }; gi.AddRange(gs.Select(g => g.Key)); Combo(c, "그래픽 장치", new[] { "자동" }.Concat(gs.Select(g => g.Value)).ToArray(), gi.IndexOf(Prefs.Adapter), i => { Prefs.Adapter = gi[i]; _reopen = true; }, 360); } else if (gs.Count == 1) Row(c, "그래픽 장치", L.Text(gs[0].Value)); f.Controls.Add(c);
            var r = new TCard("확인한 결과"); if (Hw.Info == null) Full(r, Sub("이 PC 에서 쓸 수 있는 하드웨어 가속을 확인하는 중입니다…")); else
            {
                string Mark(bool b) => b ? "✓" : "—"; var g = new TableLayoutPanel { AutoSize = true, ColumnCount = 5, BackColor = Color.Transparent }; void Cell(string s, bool head = false, bool good = false) => g.Controls.Add(new Label { Text = I18n.T(s), AutoSize = true, Font = head ? T.Cur.Bold : T.Cur.Font, ForeColor = good ? T.Cur.Good : head ? T.Cur.Text : T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(3), T.Dpi(26), T.Dpi(3)) }); foreach (var h in new[] { "", "H.264", "HEVC", "HEVC 10bit", "AV1" }) Cell(h, true);
#if !LINUX
                Cell("풀기 (GPU)", true); foreach (var k in new[] { "h264", "hevc", "hevc_10", "av1" }) Cell(Mark(Hw.Va(k)), false, Hw.Va(k));
#endif
                foreach (var v in Hw.Vendors) { Cell(I18n.F("압축 · {0}", Hw.Name(v)), true); foreach (var k in new[] { "h264", "hevc", "hevc!", "av1" }) { bool b = Hw.Enc(k.TrimEnd('!'), v, k.EndsWith("!")); Cell(Mark(b), false, b); } } Full(r, g);
            }
            var again = new TButton("다시 확인", BtnKind.Normal, "\uE72C") { Enabled = !Hw.Busy }; again.Click += (s, e) => { again.Enabled = false; Hw.Start(true); }; Full(r, again); f.Controls.Add(r);
        }
        void Mem(FlowLayoutPanel f)
        {
            Header(f, "미리보기 · 메모리", "프레임은 필요한 만큼만 풀어 정해 둔 양까지만 남깁니다."); var c = new TCard("미리보기"); var qs = new[] { 1, .5, .25 }; Combo(c, "화질", new[] { "창 크기 그대로", "절반 (가볍게)", "¼ (아주 가볍게)" }, Array.IndexOf(qs, Prefs.Quality), i => Prefs.Quality = qs[i]);
#if !LINUX
            Rec.Devices(out _, out var od, out _); if (od.Count > 0) Combo(c, "소리 나가는 장치", new[] { "Windows 기본 장치" }.Concat(od.Select(x => x.Name)).ToArray(), 1 + od.FindIndex(x => x.Id == Prefs.OutDev), i => Prefs.OutDev = i == 0 ? "" : od[i - 1].Id);
#endif
            f.Controls.Add(c);
            var p = new TCard("프록시", "큰 영상을 작게 만들어 두고 편집할 때만 씁니다. 내보낼 때는 항상 원본을 씁니다"); var use = new TCheck("만들어 둔 프록시로 미리보기") { Checked = Prefs.UseProxy }; use.CheckedChanged += (s, e) => { Prefs.UseProxy = use.Checked; }; Full(p, use); var scr = new TCheck("선을 옮길 때 쓸 작은 그림을 미리 만들기") { Checked = Scrub.On }; scr.CheckedChanged += (s, e) => { Scrub.On = scr.Checked; }; Full(p, scr); Full(p, Sub("타임라인에 쓴 부분만 뒤에서 조용히 만듭니다. 선을 멈추면 원본 화면으로 바뀝니다")); if (Scrub.Dir != null) { string ScT() => I18n.F("작은 그림 {0} · {1}", Kit.Size(Scrub.All()), Scrub.Dir); var st = L.Text(ScT()); st.UseMnemonic = false; var so = new TButton("폴더 열기"); so.Click += (s, e) => Kit.Open(Scrub.Dir); var sd = new TButton("지우기"); sd.Click += (s, e) => { Scrub.Clear(); st.Text = ScT(); }; Full(p, st); Full(p, L.Row(so, sd)); } var au = new[] { 0, 2160, 1440, 1080 }; Combo(p, "자동으로 만들기", new[] { "안 함", "4K 이상", "1440p 이상", "1080p 이상" }, Array.IndexOf(au, Prefs.ProxyAuto), i => Prefs.ProxyAuto = au[i]); var hs = new[] { 360, 540, 720 }; Combo(p, "프록시 크기", hs.Select(h => h + "p").ToArray(), Array.IndexOf(hs, Prefs.ProxyH), i => { Prefs.ProxyH = hs[i]; Cache.Forget(""); }); f.Controls.Add(p);
            var m = new TCard("메모리 상한"); void Pick(string n, int[] v, Func<int> get, Action<int> set, string unit) { var l = v.ToList(); if (!l.Contains(get())) { l.Add(get()); l.Sort(); } Combo(m, n, l.Select(x => x + unit).ToArray(), l.IndexOf(get()), i => set(l[i]), 160); } Pick("풀어 둔 프레임", new[] { 128, 256, 384, 512, 1024, 2048 }, () => Prefs.CacheMB, v => Prefs.CacheMB = v, " MB"); Pick("동시에 여는 영상", new[] { 2, 3, 4, 5, 6, 8, 12 }, () => Prefs.Readers, v => Prefs.Readers = v, ""); Pick("타임라인 썸네일", new[] { 16, 32, 64, 128 }, () => Prefs.ThumbMB, v => Prefs.ThumbMB = v, " MB"); var now = Sub(""); 
#if LINUX
            long ws = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
#else
            long ws = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64;
#endif
            now.Text = I18n.F("지금 CutSmith 가 쓰는 메모리 {0}", Kit.Size(ws)); Full(m, now); f.Controls.Add(m);
            var d = new TCard("디스크 캐시", "썸네일 · 파형 · 프록시. 선을 옮길 때 쓰는 그림도 따로 이만큼까지만 둡니다"); var gb = new[] { 1024, 4096, 10240, 20480, 51200 }; Combo(d, "상한", gb.Select(x => x / 1024 + " GB").ToArray(), Array.IndexOf(gb, Prefs.DiskMB), i => { Prefs.DiskMB = gb[i]; Cache.TrimDisk(Ed.I.P.Media.Select(x => x.Path)); }, 160); var sz = L.Text(I18n.F("지금 {0}", Kit.Size(Cache.DiskBytes()))); var op = new TButton("폴더 열기"); op.Click += (s, e) => Kit.Open(Cache.Dir); var cl = new TButton("비우기"); cl.Click += (s, e) => { Cache.Clear(); sz.Text = I18n.F("지금 {0}", Kit.Size(Cache.DiskBytes())); }; Full(d, L.Row(sz, op, cl)); f.Controls.Add(d);
        }
        void Labs_(FlowLayoutPanel f)
        {
            Header(f, "LABS", "아직 다듬는 중인 기능입니다. 언제든 끌 수 있고, 꺼 두면 메모리도 쓰지 않습니다."); void One(string name, string what, bool on, Action<bool> set) { var c = new TCard(name); var k = new TCheck("사용하기") { Checked = on }; k.CheckedChanged += (s, e) => set(k.Checked); Full(c, k); Full(c, Sub(what)); f.Controls.Add(c); }
            One("방금 한 것 따라 하기", I18n.F("클립 하나를 고친 뒤 다른 클립들을 고르고 {0} 를 누르면 효과 · 색 · 빠르기 · 자르기 같은 것을 똑같이 합니다. 나누기와 자리 옮기기는 따라 하지 않습니다.", Keymap.Of("likewise") == "" ? I18n.T("오른쪽 클릭 메뉴의 따라 하기") : Keymap.Of("likewise")), Labs.Follow, v => Labs.Follow = v);
            One("비슷한 장면 찾기", "클립을 오른쪽 클릭하면 나오는 메뉴에서, 지금 화면과 색과 구도가 닮은 장면을 넣어 둔 파일들에서 찾습니다. 무엇이 찍혔는지는 알지 못하고, 원본을 듬성듬성 살펴보므로 짧은 장면은 놓칠 수 있습니다.", Labs.Alike, v => Labs.Alike = v);
        }
        void About(FlowLayoutPanel f)
        {
            Header(f, "정보", "CutSmith v" + Kit.Version); var up = new TCard("업데이트", "GitHub 릴리스에서 새 버전을 확인합니다"); var auto = new TCheck("자동으로 확인 (하루 한 번)") { Checked = Updater.AutoCheck }; auto.CheckedChanged += (s, e) => Kit.Set("update.auto", auto.Checked); var inst = new TCheck("받아 둔 새 버전을 창을 닫을 때 자동 설치") { Checked = Updater.AutoInstall }; inst.CheckedChanged += (s, e) => Kit.Set("update.install", inst.Checked); var st = L.Text(I18n.F("지금 버전 v{0}", Kit.Version), true); var ck = new TButton("지금 확인", BtnKind.Normal, "\uE72C"); ck.Click += (s, e) => UpdateForm.Open((Owner as MainForm) ?? (ThemedForm)this); Full(up, auto); Full(up, inst); Full(up, KitForm.RelaunchCheck()); Full(up, L.Row(ck, st)); f.Controls.Add(up);
            var a = new TCard("CutSmith"); Full(a, L.Text(I18n.En ? Kit.Meta.DescEn : Kit.Meta.DescKo)); var gd = new TButton("처음 안내 다시…", BtnKind.Normal, "\uE82D"); gd.Click += (s, e) => { var m = Owner as MainForm; Close(); m?.BeginInvoke(new Action(m.GuideAgain)); }; Full(a, gd); var tp = new TCheck("처음 쓰는 도구에 한 줄 팁 보이기") { Checked = Tips.On }; tp.CheckedChanged += (s, e) => { Tips.On = tp.Checked; if (tp.Checked) Kit.Set("tips.seen", null); }; Full(a, tp); Full(a, Sub("NAMU.LABS · Now 시리즈 · GPL-3.0-or-later\nFFmpeg · x264 · x265 · SVT-AV1 · dav1d · Opus · LAME 을 함께 씁니다. 전체 소스와 라이선스는 GitHub 에 있습니다.")); Full(a, Sub(I18n.F("설정 · 기록 위치: {0}", Kit.DataDir))); var gh = new TButton("GitHub"); gh.Click += (s, e) => Kit.Open("https://github.com/" + Kit.Meta.Repo); var we = new TButton("웹사이트"); we.Click += (s, e) => Kit.Open("https://kgy9948.github.io/CutSmith/"); var da = new TButton("설정 폴더 열기"); da.Click += (s, e) => Kit.Open(Kit.DataDir); var wz = new TButton("처음 설정 다시"); wz.Click += (s, e) => { using (var w = new SetupWizard()) w.ShowDialog(this); if (SetupWizard.Changed) Re(); }; Full(a, L.Row(gh, we, da, wz)); Full(a, Support.Buttons(this)); f.Controls.Add(a);
        }
    }

    /// <summary>처음 실행: 꼭 필요한 것 하나 → 어떻게 시작할지. 옛 설정이 없는 진짜 처음에만 나온다</summary>
    public sealed class SetupWizard : ThemedForm
    {
        protected override bool ShowWithoutActivation => DevShot.On;
        static readonly string[] Steps = { "반갑습니다", "어떻게 시작할까요?" }, Descs = { "그대로 넘어가도 괜찮습니다. 모두 나중에 바꿀 수 있습니다.", "" }; bool quick; int _step; readonly bool _again; public static bool Changed, NeedRebuild; readonly Panel _host; readonly Label _no, _ti, _de; readonly TButton _back, _next; public int RestartAt = -1, Pick; public static int Pending;
        public static void FirstRun(Form owner)
        {
            int at = (int)Kit.GetNum("setup.step", -1); if (Kit.GetBool("setup.done", false) && at < 0) return; if (at < 0) { Kit.Set("tips", true); Kit.Set("lay.told", true); } Kit.Set("setup.done", true); Kit.Set("setup.step", null); using (var w = new SetupWizard(Math.Max(0, at))) { w.ShowDialog(owner); if (w.RestartAt >= 0) { Kit.Set("setup.step", w.RestartAt); Kit.RequestRebuild(); return; } Pending = w.Pick; if (NeedRebuild) { NeedRebuild = false; Kit.RequestRebuild(); } }
        }
        /// <summary>again: 나중에 다시 연 것 (시작 고르기만)</summary>
        public SetupWizard(int step = 0, bool again = false)
        {
            _step = Math.Min(step, Steps.Length - 1); _again = again; Changed = false; T.DpiScale = T.FormScale(this); var t = T.Cur; Padding = new Padding(0, TitleH, 0, 0); Text = I18n.T(again ? "처음 안내" : "CutSmith 처음 설정"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(T.Dpi(680), wa.Width - 40), Math.Min(T.Dpi(620), wa.Height - 40)); var head = new Panel { Dock = DockStyle.Top, Height = T.Fh(104), BackColor = t.Window }; Label Lb(Font f, Color c, int y) => new Label { AutoSize = true, Font = f, ForeColor = c, BackColor = Color.Transparent, Location = new Point(T.Dpi(28), T.Fh(y)) }; _no = Lb(t.Small, t.Accent, 8); _ti = Lb(t.Header, t.Text, 28); _de = Lb(t.Font, t.SubText, 66); head.Controls.AddRange(new Control[] { _no, _ti, _de });
            var foot = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(62), BackColor = Kit.Mix(t.Window, t.Surface, .5) }; _back = new TButton("이전"); _next = new TButton("다음", BtnKind.Primary); foot.Controls.Add(_back); foot.Controls.Add(_next); foot.Resize += (s, e) => Foot(foot); _back.Click += (s, e) => { if (quick) quick = false; else _step--; Build(); }; _next.Click += (s, e) => Next(); _host = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; Controls.Add(_host); Controls.Add(foot); Controls.Add(head); Build(); Shown += (s, e) => Hw.Start(); KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }
        void Foot(Panel f) { _next.Location = new Point(f.Width - T.Dpi(28) - _next.Width, (f.Height - _next.Height) / 2); _back.Location = new Point((_next.Visible ? _next.Left - T.Dpi(8) : f.Width - T.Dpi(28)) - _back.Width, _next.Top); }
        void Next() { if (_step == Steps.Length - 1) Close(); else { _step++; Build(); } } void Restart() { Changed = true; RestartAt = _step; Close(); } public void Go(int s) { _step = Math.Min(s, Steps.Length - 1); Build(); } void Choose(int p) { Pick = p; Close(); }
        void Build()
        {
            foreach (Control c in _host.Controls.Cast<Control>().ToArray()) { _host.Controls.Remove(c); c.Dispose(); } _no.Text = _again ? "" : I18n.F("{0} / {1} 단계", _step + 1, Steps.Length); _ti.Text = I18n.T(Steps[_step]); _de.Text = Descs[_step] == "" ? I18n.T(_again ? "언제든 여기로 다시 올 수 있습니다." : "이 화면은 한 번만 나옵니다. 설정 › 정보에서 다시 볼 수 있습니다.") : I18n.T(Descs[_step]); _back.Visible = quick || (_step > 0 && !_again); _next.Visible = _step < Steps.Length - 1; Control first = null; var page = KitForm.CardHost(f =>
            {
                if (_step == 0)
                {
                    var w = new TCard("무엇을 하려고 하나요?", "창 위쪽에서 언제든 바꿀 수 있습니다. 프로젝트는 그대로 이어집니다"); for (int q = 0; q <= (int)EditionInfo.Max; q++) { int e0 = q; var r = new TCheck(EditionInfo.Names[q] + "  —  " + I18n.T(EditionInfo.Desc[q]), true, "ed") { Checked = (int)Prefs.Edition == q }; r.CheckedChanged += (s, e) => { if (r.Checked && (int)Prefs.Edition != e0) { Prefs.Edition = (Edition)e0; Ed.I.Edition = (Edition)e0; Changed = true; NeedRebuild = true; } }; KitForm.Full(w, r); } if (EditionInfo.Max > Edition.Cuts) f.Controls.Add(w);
                    var c = new TCard("모양과 단축키"); var ts = new[] { "auto", "light", "dark" }; SettingsForm.Combo(c, "테마", ts.Select(Kit.ThemeLabel).ToArray(), Array.IndexOf(ts, Kit.Get("theme", "auto")), i => { Kit.Set("theme", ts[i]); Restart(); }); var ls = new[] { "auto", "ko", "en" }; SettingsForm.Combo(c, "언어", new[] { Names.AutoLang, "한국어", "English" }, Array.IndexOf(ls, Kit.Get("lang", "auto")), i => { Kit.Set("lang", ls[i]); Restart(); }); var ks = Keymap.Sets.ToList(); SettingsForm.Combo(c, "쓸 단축키", ks.Select(x => Names.Keep(x.Label)).ToArray(), ks.IndexOf(Keymap.Cur), i => { Keymap.Use(ks[i].Id); BeginInvoke(new Action(Build)); }); KitForm.Full(c, KitForm.Sub("쓰던 편집기가 있으면 그 단축키를 그대로 고르세요.")); if (Keymap.Cur.Id == "cutsmith") KitForm.Full(c, new KeyIdea()); f.Controls.Add(c);
                }
                else { void S(string g, string h, string d, int p) { var k = new StartCard(g, h, d, () => Choose(p)); f.Controls.Add(k); if (first == null) first = k; } if (!quick)
                    {
                        S("\uE82D", "영상 편집이 처음", "준비된 영상으로 자르기부터 내보내기까지 직접 해 봅니다.", 1);
                        var tour = new StartCard("\uE8A9", "이 프로그램이 처음", "화면 구성과 단축키를 알아보고 샘플을 열어 봅니다.", () => { quick = true; Build(); });
                        f.Controls.Add(tour);
                        S("\uE72A", "넘기기", "따라 하기 없이 편집기로 이동합니다.", 4);
                        if (Guide.Saved > 0) S("\uE72A", "하던 따라 하기 이어서", "멈춘 단계부터 다시 합니다.", 5);
                        return;
                    }
                    _ti.Text = I18n.T("이 프로그램이 처음");
                    _de.Text = I18n.T("샘플을 열거나 내 영상으로 시작하세요.");
                    var card = new TCard("편집 화면 둘러보기");
                    KitForm.Full(card, KitForm.Sub("왼쪽 미디어에서 가져온 파일을 아래 타임라인으로 끌어 놓으세요."));
                    KitForm.Full(card, KitForm.Sub("클립을 선택하면 오른쪽에서 화면과 소리를 조절할 수 있습니다."));
                    KitForm.Full(card, KitForm.Sub(I18n.F("재생선을 옮겨 나누기  {0}   ·   완성한 영상은 내보내기로 저장합니다.", Keymap.Of("split"))));
                    f.Controls.Add(card);
                    S("\uE8A9", "샘플 타임라인 열어 보기", "전환 · 제목 · 음악이 들어간 작은 완성품입니다. 마음껏 만져 보세요.", 2); S("\uE8B5", "내 영상으로 바로 시작", "가지고 있는 영상을 골라 엽니다.", 3); S("\uE7C3", "빈 화면", "아무것도 열지 않습니다.", 4); }
            }); page.HandleCreated += (a, b) => Native.DarkScroll(page); _host.Controls.Add(page); page.PerformLayout(); if (page.Tag is Action r2) r2(); if (_next.Parent is Panel p2) Foot(p2); if (IsHandleCreated) I18n.Apply(page); if (first != null) ActiveControl = first;
        }
    }
}
