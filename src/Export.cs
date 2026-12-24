// 내보내기: 원본 그대로(키프레임 · 스마트 컷) 또는 다시 인코딩
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>내보내기 설정. 화면과 명령줄이 같이 쓴다</summary>
    public sealed class ExportOpt
    {
        public string Mode = "encode", Out, Container = "mp4", VCodec = "h264", Encoder = "auto", ACodec = "aac"; public bool Ten, Alpha, Subs; public double TargetMB; public int Q = 60, Kbps, Speed = 1, W, H, Fn, Fd, AKbps = 192; public long Start, End;
        public static readonly string[] Conts = { "mp4", "mkv", "mov", "webm" };
        /// <summary>목표 용량(MB)에서 거꾸로 계산한 영상 비트레이트. 그릇과 오차 몫으로 4% 를 남긴다</summary>
        int Rate(Ed e) { if (TargetMB <= 0) return Kbps; double s = Math.Max(.5, ((End > 0 ? End : e.P.Dur) - Start) / (double)En.TPS); return (int)Math.Max(60, TargetMB * 8000 * .96 / s - (ACodec == "none" ? 0 : AKbps)); }
        static string SubJson(Ed e) { var b = new System.Text.StringBuilder("["); foreach (var c in EditNow.Subs.Of(e.P)) { J.Next(b); b.Append('{'); J.Int(b, "a", c.Start, -1); J.Int(b, "b", c.End); J.Str(b, "t", c.Text.Text); b.Append('}'); } return b.Append(']').ToString(); }
        public string Json(Ed e) => Mode == "encode"
            ? "{\"timeline\":" + e.P.ToJson(true) + (Subs ? ",\"subs\":" + SubJson(e) : "") + "," + MiniJson.Write(MiniJson.O("out", Out, "container", Container, "vcodec", VCodec, "encoder", Encoder, "ten", Ten, "q", Math.Round(38 - .28 * Q), "kbps", (double)Rate(e), "alpha", Alpha && VCodec == "prores", "speed", (double)Speed, "w", (double)(W > 0 ? W : e.P.W), "h", (double)(H > 0 ? H : e.P.H), "fn", (double)(Fn > 0 ? Fn : e.P.Fn), "fd", (double)(Fd > 0 ? Fd : e.P.Fd), "acodec", ACodec, "akbps", (double)AKbps, "start", (double)Start, "end", (double)(End > 0 ? End : e.P.Dur), "cacheDir", En.FxCacheDir, "fxDir", En.FxDirs, "hq", true)).Substring(1)
            : MiniJson.Write(MiniJson.O("segs", e.LosslessSegs(), "mode", Mode, "out", Out, "container", Container));
        public int Run(Ed e, Func<double, string, bool> prog, out object info) { string j = Json(e); int r = En.Job(Mode == "encode" ? "export" : "lossless", j, prog, out info); if (r < 0) Kit.Log("내보내기 실패 " + r + ": " + info); return r; }
        /// <summary>무손실일 때 원본에 맞는 그릇</summary>
        public static string LosslessExt(Ed e) { var m = e.P.MediaOf(e.P.Main.Clips[0]); string x = Path.GetExtension(m.Path).TrimStart('.').ToLowerInvariant(); if (x == "m4v" || x == "3gp") x = "mp4"; if (x == "m2ts" || x == "mts") x = "ts"; return new[] { "mp4", "mkv", "mov", "webm", "ts" }.Contains(x) ? x : "mkv"; }
        public static string Fail(object info) { string s = info as string ?? ""; return s.StartsWith("INCOMPAT:") ? I18n.F("원본들의 형식이 서로 달라 그대로 이을 수 없습니다 ({0}). '다시 인코딩' 으로 내보내 주세요.", I18n.T(s.Substring(9))) : s; }
    }
    public sealed class ExportDialog : ThemedForm
    {
        protected override bool ShowWithoutActivation => DevShot.On;
        readonly Ed E; readonly Panel _host; readonly TButton _go, _cancel; readonly TInput _path; readonly TProgress _bar; readonly Label _st; int _mode; string _why; bool _run, _stop; readonly ExportOpt O = new ExportOpt(); TCombo _enc; Label _est;
        static readonly int[] Sizes = { 0, 2160, 1440, 1080, 720, 480 };
        public ExportDialog(Ed e, int forceMode = -1)
        {
            E = e; var t = T.Cur; Text = I18n.T("내보내기"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(T.Dpi(700), wa.Width - 40), Math.Min(T.Dpi(660), wa.Height - 40)); MinimumSize = new Size(T.Dpi(560), T.Dpi(420));
            _why = E.WhyNotLossless(); O.VCodec = Kit.Get("ex.vcodec", "h264"); O.Container = Kit.Get("ex.cont", "mp4"); O.Encoder = Kit.Get("ex.enc", Prefs.Encoder); O.Q = (int)Kit.GetNum("ex.q", 60); O.Speed = (int)Kit.GetNum("ex.speed", 1); O.ACodec = Kit.Get("ex.acodec", "aac"); O.Ten = Kit.GetBool("ex.ten", false); _mode = forceMode >= 0 ? forceMode : _why == null ? Math.Min(1, (int)Kit.GetNum("ex.mode", 1)) : 2; if (_why != null) _mode = 2;
            var foot = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(126), BackColor = Kit.Mix(t.Window, t.Surface, .5) }; _path = new TInput(400) { Text = DefaultPath() }; var br = new TButton("찾아보기…"); _go = new TButton("내보내기", BtnKind.Primary, "\uEDE1"); _qb = new TButton("대기열에 넣기"); _qb.Click += (s, a) => ToQueue(); _cancel = new TButton("닫기"); _bar = new TProgress(300) { Visible = false }; _st = new Label { AutoSize = false, ForeColor = t.SubText, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            foot.Controls.AddRange(new Control[] { _path, br, _go, _cancel, _qb, _bar, _st }); foot.Resize += (s, a) => { int p = T.Dpi(24); br.Location = new Point(foot.Width - p - br.Width, T.Dpi(12)); _path.SetBounds(p, T.Dpi(12), br.Left - p - T.Dpi(8), _path.Height); _go.Location = new Point(foot.Width - p - _go.Width, foot.Height - _go.Height - T.Dpi(14)); _cancel.Location = new Point(_go.Left - T.Dpi(8) - _cancel.Width, _go.Top); _qb.Location = new Point(_cancel.Left - T.Dpi(8) - _qb.Width, _go.Top); _bar.SetBounds(p, T.Dpi(56), foot.Width - p * 2, _bar.Height); _st.SetBounds(p, _go.Top, _qb.Left - p - T.Dpi(8), _go.Height); };
            br.Click += (s, a) => { using (var d = new SaveFileDialog { FileName = Path.GetFileName(_path.Text), InitialDirectory = SafeDir(_path.Text), Filter = Cont().ToUpperInvariant() + "|*." + Cont(), OverwritePrompt = false }) if (d.ShowDialog(this) == DialogResult.OK) _path.Text = d.FileName; }; _go.Click += (s, a) => Go(); _cancel.Click += (s, a) => { if (_run) { _stop = true; _cancel.Enabled = false; } else Close(); };
            _host = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; Controls.Add(_host); Controls.Add(foot); Build(); FormClosing += (s, a) => { if (_run) { a.Cancel = true; _stop = true; } }; Hw.Ready += OnHw; Cache.Updated += OnKf; FormClosed += (s, a) => { Hw.Ready -= OnHw; Cache.Updated -= OnKf; }; Hw.Start(); KeyDown += (s, a) => { if (a.KeyCode == Keys.Escape) _cancel.PerformClickX(); };
        }
        void OnHw() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => { if (!_run) Rebuild(); })); } catch { } }
        volatile bool _wait; void OnKf() { if (_wait && Cache.Busy == "") { _wait = false; OnHw(); } }
        static string SafeDir(string p) { try { return Path.GetDirectoryName(p); } catch { return ""; } }
        string Cont() => _mode == 2 ? O.Container : ExportOpt.LosslessExt(E);
        string DefaultPath()
        {
            string dir = Kit.Get("ex.dir", ""), name = E.FilePath != null ? Path.GetFileNameWithoutExtension(E.FilePath) : Path.GetFileNameWithoutExtension(E.P.MediaOf(E.P.Main.Clips.FirstOrDefault() ?? E.P.Tracks.SelectMany(t => t.Clips).First())?.Path ?? "CutSmith"); if (dir == "" || !Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); return Free(Path.Combine(dir, name + I18n.T("_편집") + "." + Cont()));
        }
        static string Free(string p) { string b = Path.Combine(Path.GetDirectoryName(p), Path.GetFileNameWithoutExtension(p)), x = Path.GetExtension(p); for (int i = 2; File.Exists(p); i++) p = b + " (" + i + ")" + x; return p; }
        void FixExt() { try { _path.Text = Path.ChangeExtension(_path.Text, Cont()); } catch { } }
        void Rebuild() => NoFlickerX(Build);
        void NoFlickerX(Action a) { _host.SuspendLayout(); a(); _host.ResumeLayout(true); }
        void Build()
        {
            foreach (Control c in _host.Controls.Cast<Control>().ToArray()) { _host.Controls.Remove(c); c.Dispose(); } var page = KitForm.CardHost(f =>
            {
                var how = new TCard("방식"); void R(int i, string s, string d) { var r = new TCheck(s, true, "mode") { Checked = _mode == i, Enabled = i == 2 || _why == null }; r.CheckedChanged += (x, y) => { if (r.Checked && _mode != i) { _mode = i; if (i < 2) Kit.Set("ex.mode", i); FixExt(); BeginInvoke(new Action(Rebuild)); } }; KitForm.Full(how, r); KitForm.Full(how, KitForm.Sub(d)); }
                R(1, "원본 화질 그대로 (스마트 컷)", "자른 자리 앞뒤 몇 장만 새로 압축하고 나머지는 그대로 옮깁니다. 프레임 단위로 정확합니다."); R(0, "원본 화질 그대로 (키프레임 컷)", "아무것도 새로 압축하지 않아 가장 빠릅니다. 시작점이 바로 앞 키프레임으로 당겨질 수 있습니다."); R(2, "다시 인코딩", "형식 · 크기 · 용량을 바꾸거나, 화면을 새로 그려야 하는 편집일 때"); if (_why != null) KitForm.Full(how, L.Color_(I18n.F("원본 그대로 내보낼 수 없는 까닭: {0}", I18n.T(_why)), T.Cur.Warn)); f.Controls.Add(how);
                if (_mode < 2) { var ls = E.LosslessSegs(); var c = new TCard("결과"); int kf = 0, n = 0; bool wait = false; _wait = false; foreach (var s in ls) { var m = E.P.Media.First(x => x.Path == MiniJson.Str(s, "src")); var ks = Cache.Keyframes(m); if (ks == null) { wait = true; continue; } n++; long i0 = (long)MiniJson.Num(s, 0, "in"); if (ks.Any(k => Math.Abs(k - i0) < En.TPS / 2000)) kf++; } _wait = wait; KitForm.Full(c, L.Text(I18n.F("구간 {0}개 · 길이 {1} · 형식 {2}", ls.Count, MediaList.Dur(E.P.Main.End), Cont().ToUpperInvariant()))); KitForm.Full(c, KitForm.Sub(wait ? "키프레임을 살펴보는 중입니다…" : I18n.F("시작점이 키프레임에 딱 맞는 구간 {0} / {1}", kf, n))); f.Controls.Add(c); return; }
                var pr = new TCard("빠른 설정"); var pn = new[] { "직접 고르기", "유튜브 1080p", "유튜브 4K", "쇼츠 · 릴스 · 틱톡 (세로 1080×1920)", "인스타그램 정사각형 (1080×1080)", "디스코드 10 MB 이하", "카카오톡 · 문자 (작게)", "편집용 원본 (ProRes)" }; var pc = new TCombo(300, pn.Select(x => (object)I18n.T(x)).ToArray()); pc.SelectedIndex = _preset; pc.SelectedIndexChanged += (s, a) => { _preset = pc.SelectedIndex; Preset(_preset); FixExt(); BeginInvoke(new Action(Rebuild)); }; KitForm.Row(pr, "용도", pc); if ((_preset == 3 && E.P.W >= E.P.H) || (_preset == 4 && E.P.W != E.P.H)) KitForm.Full(pr, L.Color_(I18n.T("지금 프로젝트의 화면 비율이 달라 위아래에 검은 띠가 생깁니다. 도구 › 화면에서 비율을 먼저 바꾸면 화면이 가득 찹니다."), T.Cur.Warn)); f.Controls.Add(pr);
                var fm = new TCard("영상"); var cs = new[] { "h264", "hevc", "av1", "prores" }; var cd = new TCombo(300, "H.264 — 어디서나 재생", "HEVC (H.265) — 같은 화질에 더 작게", "AV1 — 가장 작게", "ProRes 422 HQ — 편집용 원본"); cd.SelectedIndex = Math.Max(0, Array.IndexOf(cs, O.VCodec)); cd.SelectedIndexChanged += (s, a) => { O.VCodec = cs[cd.SelectedIndex]; Kit.Set("ex.vcodec", O.VCodec); if (O.VCodec == "prores") O.Container = "mov"; else if (O.Container == "mov" || (O.Container == "webm" && O.VCodec != "av1")) O.Container = "mp4"; FixExt(); BeginInvoke(new Action(Rebuild)); }; KitForm.Row(fm, "코덱", cd);
                if (O.VCodec != "prores") { var es = new List<string> { "auto" }; es.AddRange(Hw.For(O.VCodec, O.Ten)); es.Add("sw"); _enc = new TCombo(300, es.Select(v => (object)(v == "auto" ? I18n.F("자동 ({0})", I18n.T(Hw.Name(es.Count > 2 ? es[1] : "sw"))) : I18n.T(Hw.Name(v)))).ToArray()); _enc.SelectedIndex = Math.Max(0, es.IndexOf(O.Encoder)); if (es.IndexOf(O.Encoder) < 0) O.Encoder = "auto"; _enc.SelectedIndexChanged += (s, a) => { O.Encoder = es[_enc.SelectedIndex]; Kit.Set("ex.enc", O.Encoder); }; KitForm.Row(fm, "압축 장치", _enc); if (Hw.Info == null) KitForm.Full(fm, KitForm.Sub("이 PC 에서 쓸 수 있는 하드웨어 가속을 확인하는 중입니다…")); else if (es.Count == 2) KitForm.Full(fm, KitForm.Sub("이 코덱을 압축할 수 있는 GPU 가 없어 CPU 로 처리합니다.")); }
                var ss = Sizes.Where(h => h == 0 || h < E.P.H).ToList(); var sz = new TCombo(300, ss.Select(h => (object)(h == 0 ? I18n.F("프로젝트 그대로 ({0}×{1})", E.P.W, E.P.H) : WH(h).Width + "×" + h)).ToArray()); sz.SelectedIndex = Math.Max(0, ss.IndexOf(O.H)); sz.SelectedIndexChanged += (s, a) => { int h = ss[sz.SelectedIndex]; O.H = h; O.W = h == 0 ? 0 : WH(h).Width; Est(); }; KitForm.Row(fm, "크기", sz);
                if (O.VCodec == "prores") { var al = new TCheck("투명 배경 (ProRes 4444)") { Checked = O.Alpha }; al.CheckedChanged += (s, a) => O.Alpha = al.Checked; KitForm.Full(fm, al); } else O.Alpha = false; if (O.VCodec != "prores")
                {
                    var tg = new TInput(110) { Text = O.TargetMB > 0 ? O.TargetMB.ToString("0.#") : "" }; tg.TextChanged += (s, a) => { double.TryParse(tg.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double mb); O.TargetMB = mb > 0 ? mb : 0; }; KitForm.Row(fm, "목표 용량 (MB)", L.Row(tg, L.Text(I18n.T("비워 두면 화질로 정합니다"), true)));
                    Func<int, string> qf = v => v >= 85 ? v + " · " + I18n.T("거의 원본") : v >= 55 ? v + " · " + I18n.T("좋음") : v >= 30 ? v + " · " + I18n.T("보통") : v + " · " + I18n.T("작은 용량"); var q = new TSlider(1, 100, 300) { Format = v => "", Margin = new Padding(0) }; var ql = L.Text(qf(1)); q.ValueChanged += (a, b) => ql.Text = qf(q.Value); q.Value = O.Q; q.ValueChanged += (s, a) => { O.Q = q.Value; Kit.Set("ex.q", O.Q); }; KitForm.Row(fm, "화질", L.Row(q, ql)); var sp = new TSegment("빠르게", "보통", "꼼꼼하게") { SelectedIndex = O.Speed }; sp.SelectedIndexChanged += (s, a) => { O.Speed = sp.SelectedIndex; Kit.Set("ex.speed", O.Speed); }; KitForm.Row(fm, "압축 방식", sp);
                    if (O.VCodec != "h264") { var tb = new TCheck("10비트 색 (부드러운 그러데이션)") { Checked = O.Ten }; tb.CheckedChanged += (s, a) => { O.Ten = tb.Checked; Kit.Set("ex.ten", O.Ten); BeginInvoke(new Action(Rebuild)); }; KitForm.Full(fm, tb); } else O.Ten = false;
                }
                if (E.Range(out long ra, out long rb)) { O.Start = _range ? ra : 0; O.End = _range ? rb : 0; var rc = new TCheck(I18n.F("표시한 구간만 ({0} → {1})", E.P.Tc(ra), E.P.Tc(rb))) { Checked = _range }; rc.CheckedChanged += (s, a) => { _range = rc.Checked; O.Start = _range ? ra : 0; O.End = _range ? rb : 0; }; KitForm.Full(fm, rc); } else O.Start = O.End = 0;
                f.Controls.Add(fm); var au = new TCard("소리 · 파일 형식"); var acs = O.VCodec == "prores" ? new[] { "pcm24", "aac", "none" } : O.Container == "webm" ? new[] { "opus", "none" } : new[] { "aac", "opus", "flac", "none" }; if (!acs.Contains(O.ACodec)) O.ACodec = acs[0]; var ac = new TCombo(300, acs.Select(a => (object)(a == "none" ? I18n.T("소리 없음") : a == "pcm24" ? "PCM 24bit" : a == "flac" ? "FLAC (" + I18n.T("무손실") + ")" : a.ToUpperInvariant() + " 192 kbps")).ToArray()); ac.SelectedIndex = Array.IndexOf(acs, O.ACodec); ac.SelectedIndexChanged += (s, a) => { O.ACodec = acs[ac.SelectedIndex]; Kit.Set("ex.acodec", O.ACodec); }; KitForm.Row(au, "소리", ac);
                var ct = O.VCodec == "prores" ? new[] { "mov", "mkv" } : O.VCodec == "av1" ? new[] { "mp4", "mkv", "webm" } : new[] { "mp4", "mkv", "mov" }; if (!ct.Contains(O.Container)) O.Container = ct[0]; var cc = new TSegment(ct.Select(x => x.ToUpperInvariant()).ToArray()) { SelectedIndex = Array.IndexOf(ct, O.Container) }; cc.SelectedIndexChanged += (s, a) => { O.Container = ct[cc.SelectedIndex]; if (O.VCodec != "prores") Kit.Set("ex.cont", O.Container); FixExt(); BeginInvoke(new Action(Rebuild)); }; KitForm.Row(au, "파일", cc); if (Subs.Of(E.P).Count > 0) { var sc = new TCheck("자막을 켜고 끌 수 있는 트랙으로도 담기") { Checked = O.Subs }; sc.CheckedChanged += (s, a) => O.Subs = sc.Checked; KitForm.Full(au, sc); } f.Controls.Add(au); _est = KitForm.Sub(""); Est();
            }); page.HandleCreated += (a, b) => Native.DarkScroll(page); _host.Controls.Add(page); page.PerformLayout(); if (page.Tag is Action r2) r2(); if (IsHandleCreated) I18n.Apply(page);
        }
        bool _range = true; int _preset;
        void Preset(int k)
        {
            O.Kbps = 0; O.TargetMB = 0; O.W = O.H = 0; O.Ten = false; O.Speed = 1; if (k == 0) return; O.VCodec = "h264"; O.Container = "mp4"; O.ACodec = "aac"; O.AKbps = 192; double s = Math.Max(.5, E.P.Dur / (double)En.TPS); void Sz(int h) { if (E.P.H > h) { O.H = h; O.W = WH(h).Width; } }
            switch (k) { case 1: Sz(1080); O.Q = 72; O.AKbps = 256; break; case 2: O.Q = 74; O.AKbps = 256; break; case 3: O.W = 1080; O.H = 1920; O.Q = 72; break; case 4: O.W = O.H = 1080; O.Q = 70; break; case 5: { double kb = 8.9 * 8192 / s - 100; Sz(kb > 2500 ? 1080 : kb > 900 ? 720 : 480); O.Kbps = (int)Math.Max(120, Math.Min(12000, kb)); O.AKbps = 96; break; } case 6: Sz(720); O.Q = 42; O.AKbps = 128; break; case 7: O.VCodec = "prores"; O.Container = "mov"; O.ACodec = "pcm24"; break; }
        }
        void Est() { }
        Size WH(int h) => new Size(((int)Math.Round(E.P.W * (double)h / E.P.H) + 1) & ~1, h);
        /// <summary>저장할 이름을 확인한다. 안 되면 null</summary>
        string Check()
        {
            string p = _path.Text.Trim(); if (p == "") return null; try { p = Path.GetFullPath(p); if (!p.EndsWith("." + Cont(), StringComparison.OrdinalIgnoreCase)) p += "." + Cont(); Directory.CreateDirectory(Path.GetDirectoryName(p)); } catch (Exception ex) { Dialogs.Error(this, ex.Message); return null; }
            if (E.P.Media.Any(m => m.Path.Equals(p, StringComparison.OrdinalIgnoreCase))) { Dialogs.Error(this, "편집 중인 원본 파일 위에는 저장할 수 없습니다. 다른 이름을 골라 주세요."); return null; } if (File.Exists(p) && !Dialogs.Confirm(this, I18n.F("'{0}' 이(가) 이미 있습니다. 바꿀까요?", Path.GetFileName(p)), "바꾸기")) return null; if (E.P.Media.Any(m => m.Missing && E.P.Tracks.Any(t => t.Clips.Any(c => c.Media == m.Id)))) { Dialogs.Error(this, "찾을 수 없는 원본 파일이 있습니다. 미디어 선반에서 다시 연결해 주세요."); return null; }
            if (Queue.Items.Any(q => q.State < 2 && q.Out.Equals(p, StringComparison.OrdinalIgnoreCase))) { Dialogs.Error(this, "같은 이름의 파일이 이미 대기열에 있습니다."); return null; } return p;
        }
        TButton _qb; void ToQueue() { string p = Check(); if (p == null) return; O.Out = p; O.Mode = _mode == 2 ? "encode" : _mode == 1 ? "smart" : "key"; Kit.Set("ex.dir", Path.GetDirectoryName(p)); Queue.Add(_mode == 2 ? "export" : "lossless", O.Json(E), p); var o = Owner; Close(); E.Say(I18n.F("대기열에 넣었습니다: {0}", Path.GetFileName(p))); if (o != null) QueueForm.Show_(o); }
        async void Go()
        {
            string p = Check(); if (p == null) return;
            O.Out = p; O.Mode = _mode == 2 ? "encode" : _mode == 1 ? "smart" : "key"; Kit.Set("ex.dir", Path.GetDirectoryName(p)); E.Pause(); if (E.Player != IntPtr.Zero) En.en_trim(E.Player); _run = true; _stop = false; _go.Enabled = _path.Enabled = _host.Enabled = false; _cancel.Text = "멈추기"; _bar.Visible = true; _bar.Value = 0; var sw = Stopwatch.StartNew(); double f = 0; string inf = ""; object info = null; var tm = new Timer { Interval = 150 }; tm.Tick += (s, a) => { _bar.Value = f; var x = inf.Split('|'); double left = f > .01 ? sw.Elapsed.TotalSeconds * (1 - f) / f : 0; _st.Text = (f * 100).ToString("0") + "%" + (x.Length > 1 ? " · " + x[1] + " fps · " + x[0] : "") + (left > 1 ? " · " + I18n.F("{0} 남음", MediaList.Dur((long)(left * En.TPS))) : ""); }; tm.Start();
            int r = await Task.Run(() => { var x = O.Run(E, (q, i) => { f = q; inf = i ?? ""; return !_stop; }, out var o); info = o; return x; }); tm.Dispose(); _run = false; _go.Enabled = _path.Enabled = _host.Enabled = true; _cancel.Enabled = true; _cancel.Text = "닫기"; _bar.Visible = false; _st.Text = "";
            if (r == 0) { string d = I18n.F("{0} · {1} 만에 끝났습니다.", Kit.Size(new FileInfo(p).Length), MediaList.Dur(sw.ElapsedMilliseconds * En.TPS / 1000 + En.TPS / 2)); if (O.Mode == "encode") d += "\n" + I18n.F("압축 장치: {0}", MiniJson.Str(info, "encoder")); else d += "\n" + I18n.F("그대로 옮긴 프레임 {0} · 새로 압축한 프레임 {1}", MiniJson.Num(info, 0, "copied"), MiniJson.Num(info, 0, "encoded")); int c = Dialogs.Choose(this, I18n.T("내보내기를 마쳤습니다.") + "\n\n" + Path.GetFileName(p) + "\n" + d, "폴더 열기", "재생", "닫기"); if (c == 0) Kit.Reveal(p); else if (c == 1) Kit.Open(p); Close(); }
            else if (r < 0) Dialogs.Error(this, I18n.T("내보내지 못했습니다.") + "\n\n" + ExportOpt.Fail(info)); else _st.Text = I18n.T("멈췄습니다.");
        }
    }
    static class BtnX { public static void PerformClickX(this TButton b) { if (b.Enabled) typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(b, new object[] { EventArgs.Empty }); } }
}
