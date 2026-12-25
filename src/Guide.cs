// 처음 안내: 시작 고르기 · 진짜 창에서 하나씩 따라 하기 · 처음 쓰는 도구의 한 줄 팁
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>따라 하기의 단계와 지금 어디인지. 창을 다시 만들어도(테마 · 배율) 이어진다</summary>
    public static class Guide
    {
        public sealed class Step { public string Id, Title, Hint; public Func<string> Body; public Edition Min; public Func<Ed, Snap, bool> Done; } public sealed class Snap { public int Clips, Stills, Titles; public long Now; public string Order; public bool Exported; }
        static string K(string id) => Keymap.Of(id); static string Or(string id, string with, string without) => K(id) == "" ? I18n.T(without) : I18n.F(with, K(id)); static int Ti(Ed e) => e.P.Tracks.SelectMany(t => t.Clips).Count(c => c.Type == "title"); static string Ord(Ed e) => string.Join(",", e.P.Main.Clips.Select(c => c.Id));
        static readonly Step[] All = {
            new Step { Id = "play", Title = "재생해 보세요", Hint = "play", Body = () => Or("play", "가운데 ▶ 단추나 {0} 를 누르세요. 한 번 더 누르면 멈춥니다.", "가운데 ▶ 단추를 누르세요. 한 번 더 누르면 멈춥니다."), Done = (e, s) => e.Playing },
            new Step { Id = "now", Title = "'지금' 선을 옮겨 보세요", Hint = "line", Body = () => K("fwd1") == "" ? I18n.T("타임라인 위쪽의 시간 눈금을 옆으로 끄세요. 가운데 분홍 선이 '지금' 입니다.") : I18n.F("타임라인 위쪽의 시간 눈금을 옆으로 끌거나 {0} · {1} 를 누르세요. 가운데 분홍 선이 '지금' 입니다.", K("back1"), K("fwd1")), Done = (e, s) => !e.Playing && Math.Abs(e.Now - s.Now) >= En.TPS / 2 },
            new Step { Id = "split", Title = "여기서 나눠 보세요", Hint = "blade", Body = () => Or("split", "지금 선 위의 가위나 {0} 를 누르면 그 자리에서 둘로 나뉩니다.", "지금 선 위의 가위를 누르면 그 자리에서 둘로 나뉩니다."), Done = (e, s) => e.P.Main.Clips.Count > s.Clips },
            new Step { Id = "del", Title = "필요 없는 조각을 지워 보세요", Hint = "del", Body = () => Or("del", "조각을 누른 뒤 휴지통이나 {0} 를 누르세요. 빈자리는 저절로 당겨집니다.", "조각을 누른 뒤 휴지통을 누르세요. 빈자리는 저절로 당겨집니다."), Done = (e, s) => e.P.Main.Clips.Count < s.Clips },
            new Step { Id = "order", Title = "순서를 바꿔 보세요", Hint = "clips", Body = () => Or("mvr", "조각을 끌어 다른 조각 사이에 놓거나, 고른 뒤 {0} 를 누르세요.", "조각을 끌어 다른 조각 사이에 놓으세요."), Done = (e, s) => e.P.Main.Clips.Count == s.Clips && Ord(e) != s.Order },
            new Step { Id = "zoom", Title = "화면을 키우거나 옮겨 보세요", Hint = "", Min = Edition.Edits, Body = () => I18n.T("조각을 고르면 미리보기에 손잡이가 나옵니다. 모서리를 끌면 커지고, 안쪽을 끌면 옮겨집니다."), Done = (e, s) => e.P.Main.Clips.Any(c => c.Scale.V != 1 || c.X.V != 0 || c.Y.V != 0 || Ed.Moving(c)) },
            new Step { Id = "still", Title = "장면을 담아 보세요", Hint = "shot", Min = Edition.Edits, Body = () => Or("still", "'캡처' 단추나 {0} 를 누르면 지금 화면이 멈춘 장면으로 타임라인에 들어갑니다.", "'캡처' 단추를 누르면 지금 화면이 멈춘 장면으로 타임라인에 들어갑니다."), Done = (e, s) => e.P.Media.Count(m => m.Still != null) > s.Stills },
            new Step { Id = "title", Title = "제목을 넣어 보세요", Hint = "fx", Min = Edition.Edits, Body = () => Or("title", "왼쪽 효과 탭 › 글자에서 고르거나 {0} 를 누르세요. 미리보기에서 두 번 누르면 글을 고칩니다.", "왼쪽 효과 탭 › 글자에서 고르세요. 미리보기에서 두 번 누르면 글을 고칩니다."), Done = (e, s) => Ti(e) > s.Titles },
            new Step { Id = "export", Title = "내보내기를 열어 보세요", Hint = "export", Body = () => Or("export", "내보내기 단추나 {0} 를 누르고 왼쪽에서 어디에 쓸지 고르세요. 구경만 하고 닫아도 됩니다.", "내보내기 단추를 누르고 왼쪽에서 어디에 쓸지 고르세요. 구경만 하고 닫아도 됩니다."), Done = (e, s) => s.Exported } };
        public static List<Step> Steps(Ed e) => All.Where(s => s.Min <= e.Edition).ToList(); public static int At = -1; public static Snap From; public static bool Good; static DateTime _good; public static bool On => At >= 0; public static bool Ended; public static string Hint => On && !Good && !Ended ? Cur?.Hint ?? "" : ""; static Step Cur { get { var l = Steps(Ed.I); return At >= 0 && At < l.Count ? l[At] : null; } } public static Step Now => Cur;
        public static int Saved { get => (int)Kit.GetNum("guide.at", -1); set { if (value < 0) Kit.Set("guide.at", null); else Kit.Set("guide.at", value); } }
        public static void Mark(Ed e) => From = new Snap { Clips = e.P.Main.Clips.Count, Stills = e.P.Media.Count(m => m.Still != null), Titles = Ti(e), Now = e.Now, Order = Ord(e) };
        public static void Begin(Ed e, int at) { At = Math.Max(0, Math.Min(Steps(e).Count - 1, at)); Ended = Good = false; Saved = At; Ready(e); }
        /// <summary>그 단계를 할 수 있는 상태로: 조각이 모자라면 나눠 두고, 지금 선을 조각 가운데로</summary>
        static void Ready(Ed e) { var s = Cur; if (s == null) return; if ((s.Id == "del" || s.Id == "order") && e.P.Main.Clips.Count < 2 && e.P.Dur > 0) { e.Seek(e.P.Dur / 2); e.Split(); } if ((s.Id == "split" || s.Id == "zoom" || s.Id == "still" || s.Id == "title") && e.P.Dur > 0) { if (e.Now >= e.P.Dur - En.TPS / 2 || s.Id == "split" && e.P.Main.At(e.Now) is Clip c0 && (e.Now - c0.Start < En.TPS / 3 || c0.End - e.Now < En.TPS / 3)) { var c = e.P.Main.At(Math.Min(e.Now, e.P.Dur - e.P.Frame)); if (c != null) e.Seek(c.Start + c.Dur / 2); } } if (s.Id == "zoom") { var c = e.P.Main.At(e.Now); if (c != null) e.Select(c.Id); Preview.Handles = true; } Mark(e); }
        public static void Next(Ed e) { Good = false; if (At + 1 >= Steps(e).Count) { Ended = true; Saved = -1; return; } At++; Saved = At; Ready(e); }
        public static void Stop(bool keep) { if (!keep) Saved = -1; At = -1; Ended = Good = false; }
        /// <summary>했는지 살핀다. 했으면 잠깐 칭찬하고 다음으로. 바뀌었으면 true</summary>
        public static bool Poll(Ed e) { if (!On || Ended) return false; if (Good) { if (Cur?.Id == "play" && e.Playing && (DateTime.UtcNow - _good).TotalSeconds < 6) return false; if ((DateTime.UtcNow - _good).TotalMilliseconds < (Calm ? 500 : 1100)) return false; if (Cur?.Id == "play") e.Pause(); Next(e); return true; } var s = Cur; if (s == null || From == null || !s.Done(e, From)) return false; Good = true; _good = DateTime.UtcNow; return true; }
        /// <summary>움직이는 효과를 껐는지 (Windows 설정 또는 앱의 부팅 애니메이션 끄기)</summary>
        public static bool Calm { get { try { return !SystemInformation.IsMenuAnimationEnabled || !Kit.GetBool("boot.anim", true); } catch { return true; } } }
    }
    /// <summary>처음 쓰는 도구에 한 번씩만 나오는 한 줄. 처음 시작한 사람에게만 켜지고, 언제든 모두 끌 수 있다</summary>
    public static class Tips
    {
        public static bool On { get => Kit.GetBool("tips", false); set => Kit.Set("tips", value); }
        static readonly Dictionary<string, Func<string>> _t = new Dictionary<string, Func<string>> { ["나누기"] = () => K("head") == "" ? I18n.T("나눈 자리의 가장자리를 끌면 길이가 바뀝니다.") : I18n.F("한쪽을 통째로 버리려면 {0} · {1} 가 더 빠릅니다.", K("head"), K("tail")), ["장면 캡처"] = () => I18n.T("담은 장면의 가장자리를 끌면 길이가 바뀌고, 다음에도 그 길이로 들어갑니다."), ["크기"] = () => I18n.T("화면을 두 번 누르면 크기와 위치가 원래대로 돌아옵니다."), ["옮기기"] = () => I18n.T("Alt 를 누른 채 끌면 달라붙지 않고, 방향키로는 1점씩 옮겨집니다."), ["제목 넣기"] = () => I18n.T("미리보기의 글자를 두 번 누르면 그 자리에서 고칠 수 있습니다."), ["전환 넣기"] = () => I18n.T("전환의 길이와 빠르기는 오른쪽 '전환' 탭에서 바꿉니다."), ["효과 넣기"] = () => I18n.T("효과는 위에서부터 차례로 들어갑니다. 오른쪽에서 순서를 바꿀 수 있습니다."), ["천천히 확대"] = () => I18n.T("처음과 끝 네모는 단추를 다시 누르면 고칠 수 있습니다."), ["빠르기"] = () => I18n.T("'목소리 높이 그대로' 를 끄면 소리의 높이도 함께 바뀝니다."), ["순서 바꾸기"] = () => I18n.T("위에 겹쳐 둔 자막과 화면도 아래 조각을 따라 움직입니다."), ["조용한 구간 지우기"] = () => I18n.T("너무 많이 잘렸다면 되돌린 뒤 '앞뒤로 남길 시간' 을 늘려 보세요.") }; static string K(string id) => Keymap.Of(id);
        public static IEnumerable<string> Names => _t.Keys; public static string For(string did) { if (!On || did == null || !_t.TryGetValue(did, out var f)) return null; var seen = new HashSet<string>(Kit.Get("tips.seen", "").Split('|')); if (!seen.Add(did)) return null; Kit.Set("tips.seen", string.Join("|", seen.Where(x => x != ""))); return f(); }
    }
    /// <summary>미리보기 위에 붙는 안내 띠 (따라 하기와 팁이 같이 쓴다). 화면을 가리지 않고 그만큼 미리보기를 줄인다</summary>
    public sealed class Coach : Control
    {
        readonly Ed E; readonly TButton _a, _b, _c; string _tip; DateTime _till; public Action Changed, Own, Show_, NoTips; public Action<bool> Quit; public string Tip => _tip; public string TitleNow { get; private set; } = ""; public string BodyNow { get; private set; } = "";
        public Coach(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Dock = DockStyle.Top; Visible = false; BackColor = Kit.Mix(T.Cur.Window, T.Cur.Accent, .16); _a = new TButton("건너뛰기") { Visible = false }; _b = new TButton("그만하기") { Visible = false }; _c = new TButton("") { Visible = false }; Controls.AddRange(new Control[] { _a, _b, _c }); _a.Click += (s, a) => A(); _b.Click += (s, a) => B(); _c.Click += (s, a) => { if (Guide.Ended) { Guide.Stop(false); Upd(); Show_?.Invoke(); } }; }
        void A() { if (_tip != null) { _tip = null; Upd(); return; } if (Guide.Ended) { Guide.Stop(false); Upd(); Own?.Invoke(); return; } Guide.Next(E); Upd(); } void B() { if (_tip != null) { _tip = null; Tips.On = false; Upd(); NoTips?.Invoke(); return; } bool end = Guide.Ended; Guide.Stop(!end); Upd(); Quit?.Invoke(end); }
        public void Skip() => A(); public void Leave() => B(); public void Say(string s) { _tip = s; _till = DateTime.UtcNow.AddSeconds(Math.Max(7, s.Length / 9.0)); Upd(); }
        public void Tick() { if (Guide.Poll(E)) Upd(); if (_tip != null && DateTime.UtcNow > _till) { _tip = null; Upd(); } }
        /// <summary>지금 보여 줄 것에 맞춰 글과 단추를 바꾼다</summary>
        public void Upd()
        {
            bool g = Guide.On; if (!g && _tip == null) { if (Visible) { Visible = false; Changed?.Invoke(); } return; } if (g) _tip = null; var s = Guide.Now; if (g && Guide.Ended) { TitleNow = I18n.T("다 해 봤습니다"); BodyNow = I18n.T("이것으로 충분합니다. 나머지는 필요할 때 하나씩 알려 드립니다."); } else if (g) { TitleNow = Guide.Good ? "✓ " + I18n.T("잘했습니다") : I18n.T(s.Title); BodyNow = s.Body(); } else { TitleNow = ""; BodyNow = _tip; }
            void Bt(TButton b, string t, BtnKind k, bool on) { b.Kind = k; b.Text = I18n.T(t); b.Fit(); b.Visible = on; } if (g && Guide.Ended) { Bt(_a, "내 영상으로 시작", BtnKind.Primary, true); Bt(_c, "샘플 보기", BtnKind.Normal, true); Bt(_b, "닫기", BtnKind.Normal, true); } else if (g) { Bt(_a, "건너뛰기", BtnKind.Normal, true); Bt(_c, "", BtnKind.Normal, false); Bt(_b, "그만하기", BtnKind.Normal, true); } else { Bt(_a, "알겠습니다", BtnKind.Normal, true); Bt(_c, "", BtnKind.Normal, false); Bt(_b, "팁 모두 끄기", BtnKind.Normal, true); }
            bool was = Visible; int h = Height; Visible = true; Lay(); if (!was || h != Height) Changed?.Invoke(); AccessibleName = TitleNow + ". " + BodyNow; Invalidate();
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (Visible) Lay(); } int _tw; void Lay() { int x = Width - T.Dpi(12); bool narrow = Width < T.Dpi(620); var bs = new[] { _b, _c, _a }.Where(b => b.Visible).ToList(); int bw = bs.Sum(b => b.Width + T.Dpi(6)); _tw = Math.Max(T.Dpi(120), (narrow ? Width : Width - bw) - T.Dpi(34)); int th = TextRenderer.MeasureText(BodyNow, T.Cur.Font, new Size(_tw, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + (TitleNow == "" ? 0 : T.Fh(26)); int hh = th + T.Dpi(20) + (narrow ? T.Fh(38) : 0); hh = Math.Max(hh, T.Fh(46)); if (Height != hh) Height = hh; foreach (var b in bs) { x -= b.Width; b.Location = new Point(x, narrow ? Height - b.Height - T.Dpi(7) : (Height - b.Height) / 2); x -= T.Dpi(6); } }
        protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; var t = T.Cur; using (var b = new SolidBrush(t.Accent)) g.FillRectangle(b, 0, 0, T.Dpi(4), Height); int y = T.Dpi(10), x = T.Dpi(18); if (TitleNow != "") { string no = Guide.On && !Guide.Ended ? (Guide.At + 1) + " / " + Guide.Steps(E).Count + "   " : ""; TextRenderer.DrawText(g, no + TitleNow, t.CardTitle, new Rectangle(x, y - T.Dpi(2), _tw, T.Fh(24)), Guide.Good ? t.Good : t.Text, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter); y += T.Fh(26); } TextRenderer.DrawText(g, BodyNow, t.Font, new Rectangle(x, TitleNow == "" && Height > T.Fh(60) == false ? (Height - T.Fh(20)) / 2 : y, _tw, Height - y), t.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding); using (var p = new Pen(t.Border)) g.DrawLine(p, 0, Height - 1, Width, Height - 1); }
    }
    /// <summary>시작 고르기의 큰 단추</summary>
    public sealed class StartCard : Control
    {
        readonly string _g, _h, _d; bool _hot; public StartCard(string glyph, string head, string desc, Action a) { _g = glyph; _h = head; _d = desc; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Height = T.Fh(84); Tag = "full"; Margin = new Padding(0, 0, 0, T.Dpi(10)); Text = head; AccessibleName = I18n.T(head) + ". " + I18n.T(desc); AccessibleRole = AccessibleRole.PushButton; Click += (s, e) => a(); } protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); } protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); } protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); } protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); } protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); } protected override bool IsInputKey(Keys k) => k == Keys.Enter || base.IsInputKey(k); protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); } base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; var t = T.Cur; var bg = T.BackOf(Parent); g.Clear(bg); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new RectangleF(1, 1, Width - 2.5f, Height - 2.5f), T.Dpi(12))) { using (var b = new SolidBrush(_hot ? Kit.Mix(t.Surface, t.Accent, .14) : t.Surface)) g.FillPath(b, p); using (var pn = new Pen(Focused || _hot ? t.Accent : t.Border, Focused ? T.Dpi(2) : 1)) g.DrawPath(pn, p); } using (var f = new Font(GlyphBar.MdlName, 20 * T.UiScale * T.MonScale)) TextRenderer.DrawText(g, _g, f, new Rectangle(T.Dpi(10), 0, T.Dpi(60), Height), t.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); TextRenderer.DrawText(g, I18n.T(_h), t.CardTitle, new Rectangle(T.Dpi(78), T.Dpi(12), Width - T.Dpi(92), T.Fh(24)), t.Text, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis); TextRenderer.DrawText(g, I18n.T(_d), t.Font, new Rectangle(T.Dpi(78), T.Fh(38), Width - T.Dpi(92), Height - T.Fh(40)), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis); }
    }
    public sealed partial class MainForm
    {
        Coach _co; Timer _coT; public Coach CoachC => _co;
        void MakeCoach() { _co = new Coach(E) { Changed = () => { Place(); _mid.PerformLayout(); }, Own = () => { if (Leave()) { E.New(); ImportDlg(); } }, Show_ = () => OpenGuest(1), NoTips = () => Note(I18n.T("팁을 모두 껐습니다. 설정 › 정보에서 다시 켤 수 있습니다.")), Quit = end => { if (!end) Note(I18n.T("따라 하기를 멈췄습니다. 설정 › 정보의 '처음 안내' 에서 이어서 할 수 있습니다.")); if (E.Guest == 2) E.New(); } }; _mid.Controls.Add(_co); _co.SendToBack(); E.Did += OnDid; _coT = new Timer { Interval = 120 }; int n = 0; _coT.Tick += (s, e) => { if (IsDisposed) return; _co.Tick(); if (Guide.On && ++n % (Guide.Calm ? 10 : 3) == 0) { _bar.Invalidate(); _tl.Invalidate(); _rail.Invalidate(); _top.Invalidate(); } }; _coT.Start(); FormClosed += (s, e) => { _coT.Dispose(); E.Did -= OnDid; }; if (Guide.On) { if (E.Guest != 2) Guide.Stop(true); _co.Upd(); } }
        void OnDid(string w) { if (Guide.On || DevShot.On && !TipTest) return; var s = Tips.For(w); if (s != null) BeginInvoke(new Action(() => { if (!IsDisposed && !Guide.On) _co.Say(s); })); } public static bool TipTest;
        /// <summary>고른 대로 시작: 1 따라 하기 · 2 샘플 · 3 내 영상 · 4 빈 화면</summary>
        public void StartWith(int pick) { if (pick == 3) { if (E.P.Dur == 0 || Leave()) { if (E.P.Dur > 0) E.New(); ImportDlg(); } } else if (pick == 1) OpenGuest(2); else if (pick == 2) OpenGuest(1); }
        /// <summary>샘플(1)이나 따라 하기(2)를 연다. 처음이면 이 PC 에서 만드느라 몇 초 걸린다</summary>
        public bool OpenGuest(int kind, int at = -1)
        {
            if (!Leave()) return false; if (!Sample.Have) { string er = null; bool ok = Dialogs.Progress(this, "샘플 영상을 만드는 중 (처음 한 번)", (rep, ct) => Task.Run(() => { Sample.Make((p, s) => { rep(p, (p * 100).ToString("0") + "%"); return !ct.IsCancellationRequested; }, out er); })); if (!Sample.Have) { if (er != null) Dialogs.Error(this, er, "샘플을 만들지 못했습니다"); return false; } } if (kind == 1) { Guide.Stop(Guide.Saved >= 0); Sample.Show(E); Note(I18n.T("샘플입니다. 마음껏 바꿔 보세요. 남기고 싶으면 저장을 누르세요.")); } else { Sample.Lesson(E); Guide.Begin(E, at >= 0 ? at : 0); } _tl.Fit(); _co.Upd(); return true;
        }
        /// <summary>샘플을 내 프로젝트로: 쓰인 영상까지 고른 폴더로 복사한다</summary>
        public bool KeepGuest(string file = null) { if (file == null) using (var d = new SaveFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow", InitialDirectory = Kit.Get("proj.dir", ""), FileName = I18n.T("내 샘플") + ".enow", Title = I18n.T("내 프로젝트로 남기기") }) { if (d.ShowDialog(this) != DialogResult.OK) return false; file = d.FileName; } string n = System.IO.Path.GetFileNameWithoutExtension(file), dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file), n), f = null; string er = null; bool ok = Busy("내 프로젝트로 남기는 중", p => (f = Outs.CollectTo(E.P, dir, n, p)) != null, out er); if (!ok || f == null) { if (er != null) Dialogs.Error(this, er, "저장하지 못했습니다"); return false; } Kit.Set("proj.dir", System.IO.Path.GetDirectoryName(file)); E.Open(f); Note(I18n.F("'{0}' 폴더에 영상과 함께 남겼습니다.", n)); return true; }
        /// <summary>처음 안내를 다시: 시작 고르기만</summary>
        public void GuideAgain() { E.Pause(); int p; using (var w = new SetupWizard(1, true)) { w.ShowDialog(this); p = w.Pick; } if (p == 5) { int at = Guide.Saved; OpenGuest(2, at); } else StartWith(p); }
    }
}
