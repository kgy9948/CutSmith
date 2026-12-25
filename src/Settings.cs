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
    public sealed class SettingsForm : KitForm
    {
        protected override bool ShowWithoutActivation => DevShot.On;
        bool _reopen;
        static System.Collections.Generic.IEnumerable<KeyEdit.Box> AllKeys(Control c) { foreach (Control x in c.Controls) { if (x is KeyEdit.Box b) yield return b; foreach (var y in AllKeys(x)) yield return y; } }
        public SettingsForm() : base(860, 660)
        {
            Text = I18n.T("설정"); ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; Content.ControlAdded += (s, e) => { var c = e.Control; c.HandleCreated += (a, b) => Native.DarkScroll(c); if (c.IsHandleCreated) Native.DarkScroll(c); }; AddPage("look", "화면", "\uE790", Look); AddPage("hw", "하드웨어 가속", "\uE950", Hard); AddPage("mem", "미리보기 · 메모리", "\uE9D9", Mem); AddPage("keys", "단축키", "\uE765", Keys_); AddPage("labs", "LABS", "\uE945", Labs_); AddPage("about", "정보", "\uE946", About);
            FormClosed += (s, e) => { Hw.Ready -= OnHw; if (_reopen) Ed.I.Reopen(); }; Hw.Ready += OnHw; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }
        void OnHw() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => { if (Page == "hw") RefreshPage(); })); } catch { } }
        void Re() { MarkRebuilding(); Close(); Kit.RequestRebuild(); }
        public static void Combo(TCard c, string label, string[] names, int sel, Action<int> set, int w = 280) { var k = new TCombo(w, names.Select(n => (object)I18n.T(n)).ToArray()); k.SelectedIndex = Math.Max(0, sel); k.SelectedIndexChanged += (s, e) => set(k.SelectedIndex); Row(c, label, k); }
        void Look(FlowLayoutPanel f)
        {
            Header(f, "화면"); var c = new TCard("모양"); var ts = new[] { "auto", "light", "dark" }; Combo(c, "테마", ts.Select(Kit.ThemeLabel).ToArray(), Array.IndexOf(ts, Kit.Get("theme", "auto")), i => { Kit.Set("theme", ts[i]); Re(); }); var ls = new[] { "auto", "ko", "en" }; Combo(c, "언어", new[] { "자동 (Windows 언어)", "한국어", "English" }, Array.IndexOf(ls, Kit.Get("lang", "auto")), i => { Kit.Set("lang", ls[i]); Re(); }); var bt = BootCheck(); if (bt != null) Full(c, bt); f.Controls.Add(c);
            var t = new TCard("타임라인"); Combo(t, "지금 선", new[] { "가운데에 고정 (필름이 움직임)", "선이 움직임" }, Prefs.FixedNow ? 0 : 1, i => Prefs.FixedNow = i == 0); var sn = new TCheck("가장자리에 달라붙기 (Alt 를 누르면 잠깐 끔)") { Checked = Prefs.Snap }; sn.CheckedChanged += (s, e) => Prefs.Snap = sn.Checked; Full(t, sn); f.Controls.Add(t);
            var a = new TCard("자동 저장"); var secs = new[] { 10, 20, 60, 180, 0 }; Combo(a, "편집 중 저장 간격", new[] { "10초", "20초", "1분", "3분", "끄기" }, Array.IndexOf(secs, Prefs.AutoSaveSec), i => Prefs.AutoSaveSec = secs[i]); Full(a, Sub("앱이 갑자기 꺼져도 다음에 켤 때 되살릴 수 있습니다. 원래 프로젝트 파일은 직접 저장할 때만 바뀝니다.")); f.Controls.Add(a);
        }
        void Hard(FlowLayoutPanel f)
        {
            Header(f, "하드웨어 가속", "실제로 한 장씩 풀고 압축해 본 결과입니다. 안 되는 장치는 자동으로 소프트웨어가 대신합니다."); var c = new TCard("쓸 장치"); var ds = new List<int> { 0, 1 }; var dn = new List<string> { "자동 (GPU — Quick Sync · Radeon · NVIDIA 공용)", "소프트웨어 (CPU)" }; if (Hw.Dec("h264", "cuvid")) { ds.Add(2); dn.Add("NVIDIA NVDEC (전용 디코더)"); } if (Hw.Dec("h264", "qsv")) { ds.Add(3); dn.Add("Intel Quick Sync (전용 디코더)"); } if (Hw.Dec("h264", "amf")) { ds.Add(4); dn.Add("AMD AMF (전용 디코더)"); }
            Combo(c, "영상 풀기", dn.ToArray(), ds.IndexOf(Prefs.Decode), i => { Prefs.Decode = ds[i]; _reopen = true; }, 360); var es = new List<string> { "auto" }; es.AddRange(Hw.Vendors.Where(v => new[] { "h264", "hevc", "av1" }.Any(k => Hw.Enc(k, v)))); es.Add("sw"); Combo(c, "압축하기 (기본값)", es.Select(Hw.Name).ToArray(), es.IndexOf(Prefs.Encoder), i => { Prefs.Encoder = es[i]; Kit.Set("ex.enc", es[i]); }, 360);
            var gs = Hw.Gpus(); if (gs.Count > 1) { var gi = new List<int> { -1 }; gi.AddRange(gs.Select(g => g.Key)); Combo(c, "그래픽 장치", new[] { "자동" }.Concat(gs.Select(g => g.Value)).ToArray(), gi.IndexOf(Prefs.Adapter), i => { Prefs.Adapter = gi[i]; _reopen = true; }, 360); } else if (gs.Count == 1) Row(c, "그래픽 장치", L.Text(gs[0].Value)); f.Controls.Add(c);
            var r = new TCard("확인한 결과"); if (Hw.Info == null) Full(r, Sub("이 PC 에서 쓸 수 있는 하드웨어 가속을 확인하는 중입니다…")); else
            {
                string Mark(bool b) => b ? "✓" : "—"; var g = new TableLayoutPanel { AutoSize = true, ColumnCount = 5, BackColor = Color.Transparent }; void Cell(string s, bool head = false, bool good = false) => g.Controls.Add(new Label { Text = I18n.T(s), AutoSize = true, Font = head ? T.Cur.Bold : T.Cur.Font, ForeColor = good ? T.Cur.Good : head ? T.Cur.Text : T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(3), T.Dpi(26), T.Dpi(3)) }); foreach (var h in new[] { "", "H.264", "HEVC", "HEVC 10bit", "AV1" }) Cell(h, true);
                Cell("풀기 (GPU)", true); foreach (var k in new[] { "h264", "hevc", "hevc_10", "av1" }) Cell(Mark(Hw.Va(k)), false, Hw.Va(k)); foreach (var v in Hw.Vendors) { Cell(I18n.F("압축 · {0}", Hw.Name(v)), true); foreach (var k in new[] { "h264", "hevc", "hevc!", "av1" }) { bool b = Hw.Enc(k.TrimEnd('!'), v, k.EndsWith("!")); Cell(Mark(b), false, b); } } Full(r, g);
            }
            var again = new TButton("다시 확인", BtnKind.Normal, "\uE72C") { Enabled = !Hw.Busy }; again.Click += (s, e) => { again.Enabled = false; Hw.Start(true); }; Full(r, again); f.Controls.Add(r);
        }
        void Mem(FlowLayoutPanel f)
        {
            Header(f, "미리보기 · 메모리", "프레임은 필요한 만큼만 풀어 정해 둔 양까지만 남깁니다."); var c = new TCard("미리보기"); var qs = new[] { 1, .5, .25 }; Combo(c, "화질", new[] { "창 크기 그대로", "절반 (가볍게)", "¼ (아주 가볍게)" }, Array.IndexOf(qs, Prefs.Quality), i => Prefs.Quality = qs[i]); Rec.Devices(out _, out var od, out _); if (od.Count > 0) Combo(c, "소리 나가는 장치", new[] { "Windows 기본 장치" }.Concat(od.Select(x => x.Name)).ToArray(), 1 + od.FindIndex(x => x.Id == Prefs.OutDev), i => Prefs.OutDev = i == 0 ? "" : od[i - 1].Id); f.Controls.Add(c);
            var p = new TCard("프록시", "큰 영상을 작게 만들어 두고 편집할 때만 씁니다. 내보낼 때는 항상 원본을 씁니다"); var use = new TCheck("만들어 둔 프록시로 미리보기") { Checked = Prefs.UseProxy }; use.CheckedChanged += (s, e) => { Prefs.UseProxy = use.Checked; }; Full(p, use); var au = new[] { 0, 2160, 1440, 1080 }; Combo(p, "자동으로 만들기", new[] { "안 함", "4K 이상", "1440p 이상", "1080p 이상" }, Array.IndexOf(au, Prefs.ProxyAuto), i => Prefs.ProxyAuto = au[i]); var hs = new[] { 360, 540, 720 }; Combo(p, "프록시 크기", hs.Select(h => h + "p").ToArray(), Array.IndexOf(hs, Prefs.ProxyH), i => { Prefs.ProxyH = hs[i]; Cache.Forget(""); }); f.Controls.Add(p);
            var m = new TCard("메모리 상한"); void Pick(string n, int[] v, Func<int> get, Action<int> set, string unit) { var l = v.ToList(); if (!l.Contains(get())) { l.Add(get()); l.Sort(); } Combo(m, n, l.Select(x => x + unit).ToArray(), l.IndexOf(get()), i => set(l[i]), 160); } Pick("풀어 둔 프레임", new[] { 128, 256, 384, 512, 1024, 2048 }, () => Prefs.CacheMB, v => Prefs.CacheMB = v, " MB"); Pick("동시에 여는 영상", new[] { 2, 3, 4, 5, 6, 8, 12 }, () => Prefs.Readers, v => Prefs.Readers = v, ""); Pick("타임라인 썸네일", new[] { 16, 32, 64, 128 }, () => Prefs.ThumbMB, v => Prefs.ThumbMB = v, " MB"); var now = Sub(""); long ws = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64; now.Text = I18n.F("지금 CutSmith 가 쓰는 메모리 {0}", Kit.Size(ws)); Full(m, now); f.Controls.Add(m);
            var d = new TCard("디스크 캐시", "썸네일 · 파형 · 프록시"); var gb = new[] { 1024, 4096, 10240, 20480, 51200 }; Combo(d, "상한", gb.Select(x => x / 1024 + " GB").ToArray(), Array.IndexOf(gb, Prefs.DiskMB), i => { Prefs.DiskMB = gb[i]; Cache.TrimDisk(Ed.I.P.Media.Select(x => x.Path)); }, 160); var sz = L.Text(I18n.F("지금 {0}", Kit.Size(Cache.DiskBytes()))); var op = new TButton("폴더 열기"); op.Click += (s, e) => Kit.Open(Cache.Dir); var cl = new TButton("비우기"); cl.Click += (s, e) => { Cache.Clear(); sz.Text = I18n.F("지금 {0}", Kit.Size(Cache.DiskBytes())); }; Full(d, L.Row(sz, op, cl)); f.Controls.Add(d);
        }
        void Keys_(FlowLayoutPanel f)
        {
            Header(f, "단축키", "키를 누르고 새 키를 누르면 바뀝니다. Backspace 는 비우기, Esc 는 그만두기입니다."); var rk = new TButton("처음 상태로") { Margin = new Padding(T.Dpi(3), 0, 0, T.Dpi(10)) }; rk.Click += (s, e) => { KeyEdit.Reset(); foreach (var o in AllKeys(f)) o.Invalidate(); }; f.Controls.Add(rk); foreach (var g in Keymap.All.Where(k => k.Min <= EditionInfo.Max).GroupBy(k => k.Group)) { var c = new TCard(g.Key); var tb = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, BackColor = Color.Transparent }; foreach (var k in g) { var kb = new KeyEdit.Box(k) { Margin = new Padding(0, 0, T.Dpi(10), 0) }; kb.Done = () => { foreach (var o in AllKeys(f)) o.Invalidate(); }; tb.Controls.Add(kb); tb.Controls.Add(new Label { Text = I18n.T(k.Name), AutoSize = true, ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(2), 0, T.Dpi(2)) }); } Full(c, tb); f.Controls.Add(c); }
        }
        void Labs_(FlowLayoutPanel f)
        {
            Header(f, "LABS", "아직 다듬는 중인 기능입니다. 언제든 끌 수 있고, 꺼 두면 메모리도 쓰지 않습니다."); void One(string name, string what, bool on, Action<bool> set) { var c = new TCard(name); var k = new TCheck("사용하기") { Checked = on }; k.CheckedChanged += (s, e) => set(k.Checked); Full(c, k); Full(c, Sub(what)); f.Controls.Add(c); }
            One("방금 한 것 따라 하기", I18n.F("클립 하나를 고친 뒤 다른 클립들을 고르고 {0} 를 누르면 효과 · 색 · 빠르기 · 자르기 같은 것을 똑같이 합니다. 나누기와 자리 옮기기는 따라 하지 않습니다.", Keymap.Text(Keymap.All.First(k => k.Id == "likewise").K)), Labs.Follow, v => Labs.Follow = v);
            One("비슷한 장면 찾기", "클립을 오른쪽 클릭하면 나오는 메뉴에서, 지금 화면과 색과 구도가 닮은 장면을 넣어 둔 파일들에서 찾습니다. 무엇이 찍혔는지는 알지 못하고, 원본을 듬성듬성 살펴보므로 짧은 장면은 놓칠 수 있습니다.", Labs.Alike, v => Labs.Alike = v);
        }
        void About(FlowLayoutPanel f)
        {
            Header(f, "정보", "CutSmith v" + Kit.Version); var up = new TCard("업데이트", "GitHub 릴리스에서 새 버전을 확인합니다"); var auto = new TCheck("자동으로 확인 (하루 한 번)") { Checked = Updater.AutoCheck }; auto.CheckedChanged += (s, e) => Kit.Set("update.auto", auto.Checked); var inst = new TCheck("받아 둔 새 버전을 창을 닫을 때 자동 설치") { Checked = Updater.AutoInstall }; inst.CheckedChanged += (s, e) => Kit.Set("update.install", inst.Checked); var st = L.Text(I18n.F("지금 버전 v{0}", Kit.Version), true); var ck = new TButton("지금 확인", BtnKind.Normal, "\uE72C"); ck.Click += (s, e) => UpdateForm.Open((Owner as MainForm) ?? (ThemedForm)this); Full(up, auto); Full(up, inst); Full(up, KitForm.RelaunchCheck()); Full(up, L.Row(ck, st)); f.Controls.Add(up);
            var a = new TCard("CutSmith"); Full(a, L.Text(I18n.En ? Kit.Meta.DescEn : Kit.Meta.DescKo)); Full(a, Sub("NAMU.LABS · Now 시리즈 · GPL-3.0-or-later\nFFmpeg · x264 · x265 · SVT-AV1 · dav1d · Opus · LAME 을 함께 씁니다. 전체 소스와 라이선스는 GitHub 에 있습니다.")); Full(a, Sub(I18n.F("설정 · 기록 위치: {0}", Kit.DataDir))); var gh = new TButton("GitHub"); gh.Click += (s, e) => Kit.Open("https://github.com/" + Kit.Meta.Repo); var we = new TButton("웹사이트"); we.Click += (s, e) => Kit.Open("https://kgy9948.github.io/CutSmith/"); var da = new TButton("설정 폴더 열기"); da.Click += (s, e) => Kit.Open(Kit.DataDir); var wz = new TButton("처음 설정 다시"); wz.Click += (s, e) => { using (var w = new SetupWizard()) w.ShowDialog(this); if (SetupWizard.Changed) Re(); }; Full(a, L.Row(gh, we, da, wz)); Full(a, Support.Buttons(this)); f.Controls.Add(a);
        }
    }

    /// <summary>처음 실행 설정: 모양 → 가속 · 메모리 → 시작</summary>
    public sealed class SetupWizard : ThemedForm
    {
        protected override bool ShowWithoutActivation => DevShot.On;
        static readonly string[] Steps = { "모양", "속도와 메모리", "준비 완료" }, Descs = { "CutSmith 에 오신 것을 환영합니다. 그대로 넘어가도 괜찮습니다.", "이 PC 에서 되는 가속을 확인해 알맞게 맞춰 둡니다.", "다 됐습니다. 고른 것은 설정에서 언제든 바꿀 수 있습니다." }; int _step; public static bool Changed, NeedRebuild; readonly Panel _host; readonly Label _no, _ti, _de; readonly TButton _back, _next; public int RestartAt = -1;
        public static void FirstRun(Form owner)
        {
            int at = (int)Kit.GetNum("setup.step", -1); if (Kit.GetBool("setup.done", false) && at < 0) return; Kit.Set("setup.done", true); Kit.Set("setup.step", null); using (var w = new SetupWizard(Math.Max(0, at))) { w.ShowDialog(owner); if (w.RestartAt < 0 && NeedRebuild) { NeedRebuild = false; Kit.RequestRebuild(); } if (w.RestartAt >= 0) { Kit.Set("setup.step", w.RestartAt); Kit.RequestRebuild(); } }
        }
        public SetupWizard(int step = 0)
        {
            _step = step; Changed = false; T.DpiScale = T.FormScale(this); var t = T.Cur; Text = I18n.T("CutSmith 처음 설정"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; ClientSize = new Size(T.Dpi(680), T.Dpi(620)); var head = new Panel { Dock = DockStyle.Top, Height = T.Fh(104), BackColor = t.Window }; Label Lb(Font f, Color c, int y) => new Label { AutoSize = true, Font = f, ForeColor = c, BackColor = Color.Transparent, Location = new Point(T.Dpi(28), T.Fh(y)) }; _no = Lb(t.Small, t.Accent, 8); _ti = Lb(t.Header, t.Text, 28); _de = Lb(t.Font, t.SubText, 66); head.Controls.AddRange(new Control[] { _no, _ti, _de });
            var foot = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(62), BackColor = Kit.Mix(t.Window, t.Surface, .5) }; _back = new TButton("이전"); _next = new TButton("다음", BtnKind.Primary); foot.Controls.Add(_back); foot.Controls.Add(_next); foot.Resize += (s, e) => Foot(foot); _back.Click += (s, e) => { _step--; Build(); }; _next.Click += (s, e) => Next(); _host = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; Controls.Add(_host); Controls.Add(foot); Controls.Add(head); Build(); Hw.Ready += OnHw; if (step == 1) Shown += (s, e) => Hw.Start(); FormClosed += (s, e) => Hw.Ready -= OnHw; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }
        void OnHw() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => { if (_step == 1) Build(); })); } catch { } }
        void Foot(Panel f) { _next.Location = new Point(f.Width - T.Dpi(28) - _next.Width, (f.Height - _next.Height) / 2); _back.Location = new Point(_next.Left - T.Dpi(8) - _back.Width, _next.Top); }
        void Next() { if (_step == Steps.Length - 1) Close(); else { _step++; Build(); if (_step == 1) Hw.Start(); } }
        void Restart() { Changed = true; RestartAt = _step; Close(); }
        public void Go(int s) { _step = s; Build(); if (s == 1) Hw.Start(); }
        void Build()
        {
            foreach (Control c in _host.Controls.Cast<Control>().ToArray()) { _host.Controls.Remove(c); c.Dispose(); } _no.Text = I18n.F("{0} / {1} 단계", _step + 1, Steps.Length); _ti.Text = I18n.T(Steps[_step]); _de.Text = I18n.T(Descs[_step]); _back.Visible = _step > 0; _next.Text = _step == Steps.Length - 1 ? "시작하기" : "다음"; var page = KitForm.CardHost(f =>
            {
                if (_step == 0) { var w = new TCard("무엇을 하려고 하나요?", "창 위쪽에서 언제든 바꿀 수 있습니다. 프로젝트는 그대로 이어집니다"); for (int q = 0; q <= (int)EditionInfo.Max; q++) { int e0 = q; var r = new TCheck(EditionInfo.Names[q] + "  —  " + I18n.T(EditionInfo.Desc[q]), true, "ed") { Checked = (int)Prefs.Edition == q }; r.CheckedChanged += (s, e) => { if (r.Checked && (int)Prefs.Edition != e0) { Prefs.Edition = (Edition)e0; Ed.I.Edition = (Edition)e0; Changed = true; NeedRebuild = true; } }; KitForm.Full(w, r); } if (EditionInfo.Max > Edition.Cuts) f.Controls.Add(w); var c = new TCard("모양"); var ts = new[] { "auto", "light", "dark" }; SettingsForm.Combo(c, "테마", ts.Select(Kit.ThemeLabel).ToArray(), Array.IndexOf(ts, Kit.Get("theme", "auto")), i => { Kit.Set("theme", ts[i]); Restart(); }); var ls = new[] { "auto", "ko", "en" }; SettingsForm.Combo(c, "언어", new[] { "자동 (Windows 언어)", "한국어", "English" }, Array.IndexOf(ls, Kit.Get("lang", "auto")), i => { Kit.Set("lang", ls[i]); Restart(); }); f.Controls.Add(c); var n = new TCard("타임라인"); SettingsForm.Combo(n, "지금 선", new[] { "가운데에 고정 (필름이 움직임)", "선이 움직임" }, Prefs.FixedNow ? 0 : 1, i => Prefs.FixedNow = i == 0); KitForm.Full(n, KitForm.Sub("가운데 고정이면 자를 곳이 늘 화면 한가운데에 있어 눈과 마우스를 옮기지 않아도 됩니다.")); f.Controls.Add(n); }
                else if (_step == 1) { var c = new TCard("하드웨어 가속"); if (Hw.Info == null) KitForm.Full(c, KitForm.Sub(Hw.Failed ? "확인하지 못했습니다. CPU 로 처리하며, 설정 › 하드웨어 가속에서 다시 확인할 수 있습니다." : "이 PC 에서 쓸 수 있는 하드웨어 가속을 확인하는 중입니다…")); else { var en = Hw.Vendors.Where(v => Hw.Enc("h264", v)).Select(Hw.Name).ToList(); KitForm.Full(c, L.Text((Hw.Va("h264") ? "✓ " : "— ") + I18n.T("영상 풀기") + ": " + (Hw.Va("h264") ? string.Join(" · ", new[] { "h264", "hevc", "hevc_10", "vp9", "av1" }.Where(Hw.Va).Select(x => x.ToUpperInvariant().Replace("_10", " 10bit"))) : I18n.T("소프트웨어 (CPU)")))); KitForm.Full(c, L.Text((en.Count > 0 ? "✓ " : "— ") + I18n.T("압축하기") + ": " + (en.Count > 0 ? string.Join(" · ", en) : I18n.T("소프트웨어 (CPU)")))); } f.Controls.Add(c); var m = new TCard("큰 영상"); var au = new[] { 0, 2160, 1080 }; SettingsForm.Combo(m, "프록시 자동 만들기", new[] { "안 함", "4K 이상", "1080p 이상" }, Array.IndexOf(au, Prefs.ProxyAuto), i => Prefs.ProxyAuto = au[i]); KitForm.Full(m, KitForm.Sub("PC 가 느리면 4K 영상을 작은 사본(프록시)으로 편집하고, 내보낼 때만 원본을 씁니다.")); f.Controls.Add(m); }
                else { var c = new TCard("이렇게 시작하세요"); foreach (var s in new[] { "1. 영상 파일을 창에 끌어다 놓습니다.", "2. 가운데 '지금' 선에 자를 곳을 맞추고 S (나누기) · Q (앞 지우기) · W (뒤 지우기) 를 누릅니다.", "3. 클립을 끌어 순서를 바꾸고, 오른쪽 위 내보내기를 누릅니다. 자르기만 했다면 화질 손실이 없습니다." }) KitForm.Full(c, L.Text(I18n.T(s), false, 560)); f.Controls.Add(c); }
            }); page.HandleCreated += (a, b) => Native.DarkScroll(page); _host.Controls.Add(page); page.PerformLayout(); if (page.Tag is Action r) r(); if (_next.Parent is Panel p) Foot(p); if (IsHandleCreated) I18n.Apply(page);
        }
    }
}
