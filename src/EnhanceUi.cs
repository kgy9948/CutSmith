// 변환 창의 화질 · 프레임 올리기 · 가변 프레임 부분과, 앞뒤를 견주는 창
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class ConvertForm
    {
        static readonly int[] HowA = { 1, 2, 5, 6, 3, 4 }, HowV = HowA.Where(v => v != 5 || Enh.Fast).ToArray();   // 그래픽카드 길이 없는 곳(리눅스)에서는 고르기에서도 뺀다
        TCombo _how; Control _fitRow, _kindRow, _cleanRow, _guardRow, _hudRow, _boxRow, _vminRow, _vsensRow, _partRow; TCheck _exp; Label _vSaid, _try, _expT; TButton _tryB, _cmpB; TInput _parts; int _tg, _rg; string _rk; string _rs = ""; public TButton TryBtn => _tryB; public TButton CmpBtn => _cmpB; public string Tried => _try.Text; public string VarySaid => _vSaid.Text;
        static readonly string[] UpN = { "CPU — 또렷하게 (Lanczos)", "빠르게 (그래픽카드)", "좋게 (AI)", "CPU — 가장 빠르게 (거칠게)" }, KindN = { "실사 · 게임", "애니 · 그림", "깨끗한 원본 — 있는 그대로 또렷하게" }, CleanN = { "약하게 — 질감을 남김", "보통", "강하게 — 압축이 심할 때" }, GuardN = { "끄기", "보통", "강하게" }, HudN = { "끄기", "보통", "강하게" }, VaryN = { "일정하게 (권장)", "똑같은 화면 빼기", "움직임에 맞춰", "구간마다 직접", "원본의 간격 그대로" };
        static readonly string[] VaryD = { "모든 장면을 같은 간격으로 담습니다. 어느 프로그램에서나 잘 열립니다.", "앞과 똑같은 장면은 빼고 앞 장면을 더 오래 보여 줍니다. 화면 녹화 · 강의 · 애니메이션 파일이 작아지고, 보이는 것과 소리는 그대로입니다.", "움직일 때는 위에서 고른 프레임 속도로, 잠잠할 때는 아래에서 정한 만큼까지 느리게 담습니다.", "구간마다 프레임 속도를 적습니다. 적지 않은 곳은 위에서 고른 속도입니다.", "휴대폰 · 화면 녹화처럼 간격이 들쭉날쭉한 원본의 시각을 그대로 지킵니다. 프레임 속도는 바꾸지 않습니다." };
        // ── 방법을 한 번에 고르기: 두 방법에 걸릴 시간을 이 컴퓨터에서 재서 함께 보여 준다 ──
        static readonly string[] WayV = new[] { "ai", "fast", "" }.Where(v => v != "fast" || Enh.Fast).ToArray(); readonly Dictionary<string, double[]> _cost = new Dictionary<string, double[]>(); TCard _wayC; TSegment _way; Label _wayT; Timer _wt; int _wg; string _wk; bool _wset, _picked; string _slow = ""; TCheck _wash; /// <summary>시험: 두 방법의 시간을 적은 글</summary>
        public string WaySaid => _wayT.Text;
        TCard WayCard()
        {
            _wayC = new TCard(I18n.T("어떻게 올릴까요")); _way = Enh.Fast ? new TSegment("좋게 (AI)", "빠르게 (그래픽카드)", "지금까지의 방식") : new TSegment("좋게 (AI)", "지금까지의 방식"); _way.SelectedIndexChanged += (s, a) => { if (_wset) return; _picked = true; _slow = ""; ConvPlan.Way(S, WayV[_way.SelectedIndex], true, true); Combos(); Up(); }; KitForm.Full(_wayC, _way); _wayT = L.Text("", true, 900); KitForm.Full(_wayC, _wayT); _wt = new Timer { Interval = 700 }; _wt.Tick += (s, a) => { _wt.Stop(); Cost(); }; FormClosed += (s, a) => { _wg++; _wt.Dispose(); }; return _wayC;
        }
        /// <summary>아래 카드의 고르기를 지금 값에 맞춘다</summary>
        void Combos() { _set = true; try { _how.SelectedIndex = Array.IndexOf(HowV, S.How); _upC.SelectedIndex = Math.Max(0, _upC.Items.Cast<object>().ToList().FindIndex(x => (string)x == I18n.T(UpN[S.Up == "ai" ? 2 : S.Up == "fast" ? 1 : S.Fast ? 3 : 0]))); } finally { _set = false; } } TCombo _upC;
        string WayNow() => Plans.Any(p => p.Ai) ? "ai" : Plans.Any(p => p.Gpu) ? "fast" : "";
        bool WayOn => Plans.Any(p => p.Up || p.Clean || p.Rate && p.Fps > p.SFps && p.S.How != 4);
        string CostKey() => string.Join("|", Plans.Select(p => p.M.Path + p.Into + p.A + "-" + p.B + (p.Up || p.Clean) + p.Rate)) + S.Kind + S.Quality + S.Vfr;
        void Ways(Action<Control, bool> V)
        {
            bool on = WayOn; V(_wayC, on); if (!on) { _wg++; _wt.Stop(); _wk = null; return; } _wset = true; _way.SelectedIndex = Array.IndexOf(WayV, WayNow()); _wset = false; string k = CostKey(); string Say(double s) => s > 0 ? I18n.F("약 {0}", ConvPlan.Took(s)) : I18n.T("재지 못함"); _cost.TryGetValue(k, out var c); var l = new List<string>();
            l.Add(Enh.Why != null ? I18n.T("좋게 (AI): 이 컴퓨터에서는 쓸 수 없습니다.") + " " + Enh.Why : I18n.T("좋게 (AI): 압축 얼룩을 지우고 윤곽을 다시 그립니다.") + " " + (c == null || c[0] == 0 ? I18n.T("걸릴 시간을 재는 중…") : Say(c[0]))); if (Enh.Fast) l.Add(I18n.T("빠르게 (그래픽카드): 얼룩은 남지만 금방 끝납니다.") + " " + (c == null || c[1] == 0 ? I18n.T("걸릴 시간을 재는 중…") : Say(c[1]))); if (_slow != "") l.Add(_slow); _wayT.Text = string.Join("\n", l);
            if (c == null && _wk != k) { _wk = k; _wg++; _wt.Stop(); if (IsHandleCreated) _wt.Start(); else _wk = null; }
        }
        /// <summary>첫 파일의 짧은 토막을 두 방법으로 만들어 재고, 나머지는 그림 크기와 장 수로 어림한다. AI 가 영상 길이의 20배를 넘으면, 사람이 직접 고르지 않은 한 그래픽카드 쪽으로</summary>
        void Cost()
        {
            string k = CostKey(); int g = ++_wg; var l = Plans.Where(p => !p.None).ToList(); if (l.Count == 0) return; var c = new double[2]; double m = l.Sum(p => p.Frames * (double)p.W * p.H) / Math.Max(1, l[0].Frames * (double)l[0].W * l[0].H), len = l.Sum(p => p.Sec); Task.Run(() => { for (int i = 1; i >= 0; i--) { if (i == 0 ? Enh.Why != null : !Enh.Fast) { c[i] = -1; continue; } try { var o = l[0].With(i == 0 ? "ai" : "fast").Try((f, x) => g == _wg, true); if (g != _wg) return; c[i] = o.Err == null ? Math.Max(1, o.Sec * m) : -1; } catch (Exception x) { Kit.Log("방법마다 재기: " + x.Message); c[i] = -1; } var now = (double[])c.Clone(); int at = i; try { BeginInvoke(new Action(() => { if (g != _wg || IsDisposed) return; if (_cost.Count > 60) _cost.Clear(); _cost[k] = now; if (at == 0 && TooSlow(now[0], len) && !_picked && WayNow() == "ai") { _slow = I18n.F(Enh.Fast ? "이 컴퓨터에서는 AI 로 약 {0} (영상 길이의 {1}배)이 걸려 그래픽카드 방법을 골라 두었습니다. AI 를 원하면 위에서 고르세요." : "이 컴퓨터에서는 AI 로 약 {0} (영상 길이의 {1}배)이 걸려 지금까지의 방식을 골라 두었습니다. AI 를 원하면 위에서 고르세요.", ConvPlan.Took(now[0]), Math.Round(now[0] / Math.Max(.1, len))); ConvPlan.Way(S, Enh.Fast ? "fast" : "", true, true); Combos(); } Up(); })); } catch (InvalidOperationException) { return; } } });
        }
        public static double SlowTest; static bool TooSlow(double s, double len) => SlowTest > 0 || s > Math.Max(60, len * 20);
        void PicRows(TCard k, Func<IEnumerable<string>, int, Action<int>, int, TCombo> C)
        {
            bool fa = Enh.Fast; if (!fa && S.Up == "fast") S.Up = "ai"; var it = UpN.Where((x, i) => i != 1 || fa).ToList(); int At() => S.Up == "ai" ? 2 : S.Up == "fast" ? 1 : S.Fast ? 3 : 0; _upC = C(it, it.IndexOf(UpN[At()]), i => { int j = Array.IndexOf(UpN, it[i]); S.Up = j == 1 ? "fast" : j == 2 ? "ai" : ""; S.Fast = j == 3; _picked = true; }, 330); KitForm.Row(k, I18n.T("크게 만드는 방법"), _upC); _wash = new TCheck("크기가 그대로여도 얼룩 지우기") { Checked = S.Wash }; _wash.CheckedChanged += (s, a) => { S.Wash = _wash.Checked; Up(); }; KitForm.Full(k, _wash);
            _kindRow = C(KindN, Array.IndexOf(Enh.Kinds, S.Kind), i => S.Kind = Enh.Kinds[i], 330); KitForm.Row(k, I18n.T("담긴 것"), _kindRow); _cleanRow = C(CleanN, (int)Math.Round(S.Clean * 2), i => S.Clean = i / 2.0, 330); KitForm.Row(k, I18n.T("얼룩 지우기"), _cleanRow);
            _exp = new TCheck("자세히") { Checked = false }; _exp.CheckedChanged += (s, a) => Up(); KitForm.Full(k, _exp); _guardRow = C(GuardN, S.Guard >= 1 ? 0 : S.Guard < .03 ? 2 : 1, i => S.Guard = new[] { 1, .04, .02 }[i], 330); KitForm.Row(k, I18n.T("글자 모양 지키기"), _guardRow); _expT = L.Text("", true, 900); KitForm.Full(k, _expT);
        }
        void HudRows(TCard k, Func<IEnumerable<string>, int, Action<int>, int, TCombo> C)
        {
            _hudRow = C(HudN, S.Hud <= 0 ? 0 : S.Hud > 1 ? 2 : 1, i => S.Hud = new[] { 0, 1, 1.6 }[i], 330); KitForm.Row(k, I18n.T("고정된 글자 지키기"), _hudRow); _boxRow = L.Text("", true, 900); KitForm.Full(k, _boxRow);
        }
        TCard VaryCard(Func<IEnumerable<string>, int, Action<int>, int, TCombo> C)
        {
            var k = new TCard(I18n.T("프레임 간격")); KitForm.Row(k, I18n.T("담는 방법"), C(VaryN, Array.IndexOf(Enh.Vfrs, S.Vfr), i => S.Vfr = Enh.Vfrs[i], 330)); _vSaid = L.Text("", true, 900); KitForm.Full(k, _vSaid); var ms = new[] { 1, 5, 10, 15, 24, 30 }; _vminRow = C(ms.Select(v => I18n.F("{0} fps 까지", v)), Math.Max(0, Array.FindIndex(ms, v => v >= S.VMin)), i => S.VMin = ms[i], 200); KitForm.Row(k, I18n.T("가장 느릴 때"), _vminRow); _vsensRow = C(new[] { "큰 움직임만", "보통", "작은 움직임도" }, S.VSens, i => S.VSens = i, 200); KitForm.Row(k, I18n.T("움직임으로 볼 것"), _vsensRow);
            _parts = new TInput(420) { Text = S.Parts }; _parts.Box.TextChanged += (s, a) => { S.Parts = _parts.Text; Up(); }; _partRow = _parts; KitForm.Row(k, I18n.T("구간"), _partRow); return k;
        }
        string VaryBad() { if (S.Vfr != "list") return null; var l = Enh.Parts(S.Parts, out string bad); return bad ?? (l.Count == 0 ? I18n.T("구간을 이렇게 적어 주세요: 0:00-0:10=60, 1:20-2:00=15") : null); }
        string PicSaid() { if (S.Up == "fast") return I18n.T("작은 신경망이 그래픽카드에서 윤곽을 살립니다. 깨끗한 영상이 조금 더 또렷해지고 시간은 거의 더 들지 않습니다. 압축 얼룩은 지우지 않습니다."); if (S.Up == "ai") return I18n.T(S.Kind == "faithful" ? "지어내지 않고 원본에 가장 가깝게 키웁니다. 압축이 거의 없는 깨끗한 영상에 알맞습니다." : "AI 가 압축 얼룩을 지우고 윤곽을 다시 그립니다. 작게 줄여 올린 영상에 가장 좋지만 오래 걸립니다. 크기를 바꾸지 않고 얼룩만 지울 수도 있습니다."); return I18n.T(S.Fast ? "크게 줄이면 가는 선이 조금 거칠어질 수 있습니다." : "Lanczos 로 또렷하게 바꿉니다."); }
        void More(Action<Control, bool> V)
        {
            bool ai = S.Up == "ai", draw = ai && S.Kind != "faithful", fi = Plans.Any(p => p.How == 5 || p.How == 6); V(_wash, ai && S.Kind != "faithful" && !Plans.Any(p => p.Up)); V(_kindRow, ai); V(_cleanRow, ai && S.Kind == "natural"); V(_exp, ai || fi); bool ex = _exp.Checked && (ai || fi); V(_guardRow, ex && draw); V(_expT, ex); if (ex) _expT.Text = string.Join("\n", new[] { ai && S.Kind != "faithful" ? I18n.T("글자 모양 지키기: 다시 그린 그림을 줄였을 때 원본과 많이 다르면 그만큼 되돌립니다.") : null, I18n.F("그래픽카드: {0}", Enh.CardName == "" ? I18n.T("없음") : Enh.CardName), ai ? I18n.F("모델: {0}", S.Kind == "natural" ? "realesr-general-x4v3" : S.Kind == "anime" ? "realesr-animevideov3" : "ArtCNN R8F64") : null, Plans.Any(p => p.How == 6) ? I18n.F("사이 장면 모델: {0}", "RIFE 4.6") : null }.Where(x => x != null));
            V(_hudRow, fi && Enh.Fast); V(_boxRow, fi && S.Boxes.Count > 0); if (S.Boxes.Count > 0) _boxRow.Text = I18n.F("직접 그은 지킬 칸 {0}개", S.Boxes.Count / 4); _vSaid.Text = I18n.T(VaryD[Array.IndexOf(Enh.Vfrs, S.Vfr)]) + (S.Vfr == "drop" && _rs != "" ? "\n" + _rs : "") + (S.Vfr == "" ? "" : "\n" + I18n.T("가변 프레임 파일입니다. 재생은 대부분 잘 되지만, 편집기 몇 가지와 오래된 TV 에서는 소리가 밀리거나 열리지 않을 수 있습니다. 그럴 때는 이 창에서 '일정하게' 로 다시 만드세요."));
            V(_vminRow, S.Vfr == "motion"); V(_vsensRow, S.Vfr == "motion"); V(_partRow, S.Vfr == "list"); Scan(); string k = TryKey(); if (_try.Tag as string != k) { _tg++; _try.Tag = k; _try.Text = ""; }
        }
        /// <summary>'똑같은 화면 빼기' 를 고르면 얻을 것이 있는지 먼저 살펴본다</summary>
        void Scan() { var p = Plans.FirstOrDefault(); if (S.Vfr != "drop" || p == null) { _rg++; _rk = null; _rs = ""; return; } string k = p.M.Path + p.Into; if (_rk == k) return; _rk = k; _rs = I18n.T("똑같은 화면이 얼마나 있는지 살펴보는 중…"); int g = ++_rg; Task.Run(() => { double r = -1; try { r = p.Repeats((f, i) => g == _rg); } catch (Exception x) { Kit.Log("되풀이 살펴보기: " + x.Message); } try { BeginInvoke(new Action(() => { if (g != _rg || IsDisposed) return; _rs = ConvPlan.RepeatSaid(r); Up(); })); } catch (InvalidOperationException) { } }); }
        string TryKey() => string.Join("|", Plans.Select(p => p.M.Path + p.Into + p.A + "-" + p.B)) + S.Up + S.Fast + S.Kind + S.Clean + S.Guard + S.Hud + S.How + S.Vfr + S.VMin + S.VSens + S.Parts + S.Quality + S.Fit;
        void TryRows(TCard r) { var w = Row_(); _cmpB = new TButton("앞뒤 견주어 보기…", BtnKind.Normal, "\uE89A"); _tryB = new TButton("잠깐 만들어 재 보기", BtnKind.Normal, "\uE916"); foreach (var b in new[] { _cmpB, _tryB }) { b.Margin = new Padding(0, T.Dpi(3), T.Dpi(8), T.Dpi(3)); w.Controls.Add(b); } _cmpB.Click += (s, a) => Compare(); _tryB.Click += (s, a) => TryRun(); KitForm.Full(r, w); _try = L.Text("", false, 900); KitForm.Full(r, _try); }
        void Compare() { Up(); var l = Plans.Where(p => !p.None).ToList(); if (l.Count == 0) return; _tg++; using (var f = new CompareForm(l, S.Boxes)) { f.ShowDialog(this); S.Boxes = f.Boxes; } Up(); }
        /// <summary>실제 설정으로 짧게 만들어 보고 속도 · 걸릴 시간 · 크기를 알려 준다</summary>
        public void TryRun()
        {
            _wg++; _wk = null; _wt.Stop(); Up(); _wt.Stop(); var l = Plans.Where(p => !p.None).ToList(); if (l.Count == 0 || !_go.Enabled) return; int g = ++_tg; _try.Text = I18n.T("짧은 토막을 만들어 보는 중…"); _tryB.Enabled = false; Task.Run(() => { TryOut o; try { o = l[0].Try((f, i) => g == _tg); } catch (Exception x) { o = new TryOut { Err = x.Message }; } try { BeginInvoke(new Action(() => { if (IsDisposed) return; _tryB.Enabled = _go.Enabled; _wk = null; if (g != _tg) { Up(); return; } double k = l.Sum(p => p.Frames * (double)p.W * p.H) / Math.Max(1, l[0].Frames * (double)l[0].W * l[0].H); _try.Text = o.Err != null ? (o.Err == "" ? "" : I18n.T("만들어 보지 못했습니다.") + " " + o.Err) : I18n.F("이 컴퓨터에서 1초에 {0}장을 만듭니다. 모두 약 {1} 걸리고 파일은 약 {2} 입니다.", o.Fps.ToString(o.Fps < 10 ? "0.0" : "0"), ConvPlan.Took(o.Sec * k), ExPlan.MB(o.MB * k)); _try.Visible = true; })); } catch (InvalidOperationException) { } });
        }
        /// <summary>'화질 · 프레임 올리기' 로 열 때의 처음 값: 한 단계 큰 크기, 60 fps, 이 컴퓨터에서 되는 가장 좋은 방법</summary>
        public static void RaiseDefaults(Media m) { int s = Math.Min(m.W, m.H); Kit.Set("cv.size", s < 1000 ? "1080p" : s < 2000 ? "2160p" : ""); Kit.Set("cv.fps", m.Fn / (double)Math.Max(1, m.Fd) < 50 ? "60" : ""); string w = Kit.Get("cv.way", "ai"); if (w == "ai" && !Enh.Ai) w = "fast"; if (w == "fast" && !Enh.Fast) w = ""; Kit.Set("cv.up", Array.IndexOf(Enh.Ups, w)); Kit.Set("cv.how", w == "ai" ? 6 : w == "fast" ? 5 : 3); Kit.Set("cv.wash", Math.Min(m.W, m.H) >= 2000); Kit.Set("cv.kind", Enh.Crushed(m) || s < 1000 ? 0 : 2); Kit.Set("cv.vfr", 0); }
    }
    /// <summary>한 장면을 지금까지의 방식(왼쪽)과 새 방식(오른쪽)으로 나란히. 가운데 줄을 끌어 견준다</summary>
    public sealed class CompareForm : ThemedForm
    {
        protected override bool ShowWithoutActivation => DevShot.On; readonly List<ConvPlan> _pl; ConvPlan P; readonly Pane _v; readonly TSlider _t; readonly Label _st; readonly TSegment _z; readonly TCheck _bx; readonly TButton _clr; Bitmap _a, _b; double _sp = .5; Point _off, _m0, _o0; int _g; bool _busy, _again, _drag, _pan; Rectangle _im; RectangleF _nb; public List<double> Boxes; readonly Timer _tm;
        public bool Ready_ => _b != null && !_busy; public string Said => _st.Text; sealed class Pane : Panel { public Pane() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); } }
        public CompareForm(List<ConvPlan> pl, List<double> boxes)
        {
            _pl = pl; P = pl[0]; Boxes = new List<double>(boxes); var t = T.Cur; Text = I18n.T("앞뒤 견주어 보기"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; var wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size(Math.Min(T.Dpi(1040), wa.Width - 40), Math.Min(T.Dpi(720), wa.Height - 60)); MinimumSize = new Size(T.Dpi(560), T.Dpi(400)); bool fi = P.How == 5 || P.How == 6;
            _v = new Pane { Dock = DockStyle.Fill, BackColor = t.Dark ? Color.FromArgb(16, 16, 18) : Color.FromArgb(40, 40, 44), Cursor = Cursors.VSplit }; var ft = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(104), BackColor = Kit.Mix(t.Window, t.Surface, .5) }; _t = new TSlider(0, 1000, 420) { Value = 330, Format = v => MediaList.Dur((long)((P.B - P.A) * (v / 1000.0))) }; _z = new TSegment("화면에 맞춤", "실제 크기"); _z.SelectedIndexChanged += (s, a) => { _off = Point.Empty; _v.Invalidate(); }; _bx = new TCheck("지킬 칸 긋기") { Visible = fi && Enh.Fast }; _bx.CheckedChanged += (s, a) => { _v.Cursor = _bx.Checked ? Cursors.Cross : Cursors.VSplit; Say(); _v.Invalidate(); }; _clr = new TButton("칸 지우기") { Visible = false }; _clr.Click += (s, a) => { Boxes.Clear(); Load_(); }; _st = new Label { AutoSize = false, ForeColor = t.SubText, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true }; var ok = new TButton("닫기", BtnKind.Primary); ok.Click += (s, a) => Close();
            ft.Controls.AddRange(new Control[] { _t, _z, _bx, _clr, _st, ok }); ft.Resize += (s, a) => { int p = T.Dpi(16), y = T.Dpi(12); _t.Location = new Point(p, y); _z.Location = new Point(_t.Right + T.Dpi(16), y); _bx.Location = new Point(_z.Right + T.Dpi(16), y + T.Dpi(4)); _clr.Location = new Point(_bx.Right + T.Dpi(8), y - T.Dpi(2)); ok.Location = new Point(ft.Width - p - ok.Width, ft.Height - ok.Height - T.Dpi(10)); _st.SetBounds(p, ok.Top, ok.Left - p * 2, ok.Height); }; Controls.Add(_v); Controls.Add(ft); _v.BringToFront();
            _tm = new Timer { Interval = 250 }; _tm.Tick += (s, a) => { _tm.Stop(); Load_(); }; _t.ValueChanged += (s, a) => { _tm.Stop(); _tm.Start(); }; _v.Paint += Draw; _v.MouseDown += Down; _v.MouseMove += Move_; _v.MouseUp += Up; KeyDown += (s, a) => { if (a.KeyCode == Keys.Escape) Close(); else if (a.KeyCode == Keys.Left && !_t.Focused) { _sp = Math.Max(0, _sp - .05); _v.Invalidate(); } else if (a.KeyCode == Keys.Right && !_t.Focused) { _sp = Math.Min(1, _sp + .05); _v.Invalidate(); } }; FormClosed += (s, a) => { _g++; _tm.Dispose(); _a?.Dispose(); _b?.Dispose(); }; Shown += (s, a) => Load_(); I18n.Apply(this);
        }
        void Say(string s = null) => _st.Text = s ?? (_busy ? I18n.T("이 장면을 만드는 중…") : _bx.Checked ? I18n.T("움직이면 안 되는 곳(지도 · 점수판 · 로고)에 칸을 그으세요. 그 안은 영상 내내 원본 장면을 그대로 씁니다.") : P.How == 5 || P.How == 6 ? I18n.T("왼쪽은 지금까지의 방식으로 본 앞 장면, 오른쪽은 새로 만든 사이 장면입니다.") : I18n.T("왼쪽은 지금까지의 방식, 오른쪽은 새 방식입니다. 가운데 줄을 끌어 견주세요."));
        /// <summary>한 번에 하나씩. 만드는 동안 시각을 또 옮기면 끝난 뒤 마지막 것만</summary>
        void Load_()
        {
            _clr.Visible = Boxes.Count > 0; if (_busy) { _again = true; return; } _busy = true; Say(); int g = ++_g; var s = P.S.Copy(); s.Boxes = new List<double>(Boxes); var p = ConvPlan.Make(P.M, s, P.Part ? P.A : 0, P.Part ? P.B : 0); p.TempDir = P.TempDir; long at = P.A + (long)((P.B - P.A) * (_t.Value / 1000.0));
            Task.Run(() => { string er = Enh.Shot(p, at, out var a, out var b, out _); try { BeginInvoke(new Action(() => { _busy = false; if (g != _g || IsDisposed) { a?.Dispose(); b?.Dispose(); return; } if (er != null) Say(er); else { _a?.Dispose(); _b?.Dispose(); _a = a; _b = b; Say(); } _v.Invalidate(); if (_again) { _again = false; Load_(); } })); } catch (InvalidOperationException) { a?.Dispose(); b?.Dispose(); } });
        }
        Rectangle Fit() { int w = _b.Width, h = _b.Height, W = _v.Width, H = _v.Height; if (_z.SelectedIndex == 1) { int mx = Math.Max(0, (w - W) / 2), my = Math.Max(0, (h - H) / 2); _off = new Point(Math.Max(-mx, Math.Min(mx, _off.X)), Math.Max(-my, Math.Min(my, _off.Y))); return new Rectangle((W - w) / 2 + _off.X, (H - h) / 2 + _off.Y, w, h); } double k = Math.Min(W / (double)w, H / (double)h); int a = (int)(w * k), b = (int)(h * k); return new Rectangle((W - a) / 2, (H - b) / 2, a, b); }
        void Draw(object o, PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; if (_b == null) { TextRenderer.DrawText(g, _busy ? I18n.T("이 장면을 만드는 중…") : _st.Text, t.Font, _v.ClientRectangle, Color.Gainsboro, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak); return; } _im = Fit(); g.InterpolationMode = _im.Width == _b.Width ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; int x = (int)(_v.Width * _sp);
            g.SetClip(new Rectangle(0, 0, x, _v.Height)); g.DrawImage(_a, _im); g.SetClip(new Rectangle(x, 0, _v.Width - x, _v.Height)); g.DrawImage(_b, _im); g.ResetClip(); using (var p = new Pen(Color.White, T.Dpi(2))) g.DrawLine(p, x, 0, x, _v.Height); g.SmoothingMode = SmoothingMode.AntiAlias; int r = T.Dpi(12); using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x - r, _v.Height / 2 - r, r * 2, r * 2); TextRenderer.DrawText(g, "\uE8AB", GlyphBar.Glyph, new Rectangle(x - r, _v.Height / 2 - r, r * 2, r * 2), Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            void Tag(string s, bool left) { var z = TextRenderer.MeasureText(s, t.Bold); var q = new Rectangle(left ? T.Dpi(12) : _v.Width - z.Width - T.Dpi(28), T.Dpi(12), z.Width + T.Dpi(16), z.Height + T.Dpi(8)); using (var b = new SolidBrush(Color.FromArgb(170, 0, 0, 0))) using (var pa = Theme.RoundRect(q, T.Dpi(6))) g.FillPath(b, pa); TextRenderer.DrawText(g, s, t.Bold, q, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); } Tag(I18n.T("지금까지의 방식"), true); Tag(I18n.T(P.How == 6 || P.S.Up == "ai" ? "새 방식 (AI)" : "새 방식"), false);
            using (var p = new Pen(Color.FromArgb(255, 210, 70), T.Dpi(2))) { for (int i = 0; i + 3 < Boxes.Count; i += 4) g.DrawRectangle(p, At(Boxes[i], Boxes[i + 1], Boxes[i + 2], Boxes[i + 3])); if (_nb.Width > 0) g.DrawRectangle(p, At(_nb.X, _nb.Y, _nb.Right, _nb.Bottom)); }
        }
        Rectangle At(double a, double b, double c, double d) => Rectangle.FromLTRB(_im.X + (int)(a * _im.Width), _im.Y + (int)(b * _im.Height), _im.X + (int)(c * _im.Width), _im.Y + (int)(d * _im.Height));
        void Down(object o, MouseEventArgs e) { _v.Focus(); if (_b == null) return; _m0 = e.Location; _o0 = _off; if (e.Button == MouseButtons.Left && !_bx.Checked && (_z.SelectedIndex == 0 || Math.Abs(e.X - _v.Width * _sp) < T.Dpi(20))) { _drag = true; Move_(o, e); } else if (!_bx.Checked || e.Button != MouseButtons.Left) _pan = true; else _nb = new RectangleF(0, 0, 1e-6f, 0); }
        void Move_(object o, MouseEventArgs e) { if (_drag) { _sp = Math.Max(0, Math.Min(1, e.X / (double)Math.Max(1, _v.Width))); _v.Invalidate(); } else if (_pan) { _off = new Point(_o0.X + e.X - _m0.X, _o0.Y + e.Y - _m0.Y); _v.Invalidate(); } else if (_nb.Width > 0) { float X(int v) => Math.Max(0, Math.Min(1, (v - _im.X) / (float)Math.Max(1, _im.Width))); float Y(int v) => Math.Max(0, Math.Min(1, (v - _im.Y) / (float)Math.Max(1, _im.Height))); float a = X(Math.Min(_m0.X, e.X)), b = Y(Math.Min(_m0.Y, e.Y)); _nb = RectangleF.FromLTRB(a, b, Math.Max(a + 1e-6f, X(Math.Max(_m0.X, e.X))), Y(Math.Max(_m0.Y, e.Y))); _v.Invalidate(); } }
        void Up(object o, MouseEventArgs e) { if (_nb.Width > .01 && _nb.Height > .01 && Boxes.Count < 32) { Boxes.AddRange(new double[] { _nb.X, _nb.Y, _nb.Right, _nb.Bottom }); Load_(); } _nb = RectangleF.Empty; _drag = _pan = false; _v.Invalidate(); }
        /// <summary>시험: 시각(0~1)과 가운데 줄의 자리</summary>
        public void Go(double t, double sp) { _sp = sp; _t.Value = (int)(t * 1000); _v.Invalidate(); }
        public void AddBox(double a, double b, double c, double d) { Boxes.AddRange(new[] { a, b, c, d }); Load_(); }
    }
    public sealed partial class MainForm
    {
        /// <summary>화질 · 프레임 올리기: 변환 창을 알맞은 처음 값으로 연다</summary>
        public void RaiseDlg(IEnumerable<Media> ms, ICollection<Clip> clips = null) { var m = ms.FirstOrDefault(x => x != null && x.Kind == "video"); if (m == null) { Note(I18n.T("영상 클립을 먼저 고르세요.")); return; } if (!m.Missing) ConvertForm.RaiseDefaults(m); ConvertDlg(ms, clips, false); }
        /// <summary>가변 프레임으로 내보낼 때('클립마다 정한 속도') 이 클립을 몇 장으로 담을지. 비우면 정하지 않음</summary>
        void ClipRate(Clip c) { var l = E.Sel.Contains(c.Id) && E.Sel.Count > 1 ? E.SelClips.Where(x => x.Visual).ToList() : new List<Clip> { c }; string t = Dialogs.Input(this, I18n.T("이 클립의 프레임 속도 (비우면 정하지 않음)"), c.Vr > 0 ? c.Vr.ToString("0.###", CultureInfo.InvariantCulture) : ""); if (t == null) return; double v = 0; if (t.Trim() != "") { if (!ConvSpec.Rate(t, out int fn, out int fd)) { Dialogs.Error(this, I18n.T("프레임 속도는 1~240 사이의 수로 적어 주세요.")); return; } v = Math.Round(fn / (double)fd, 3); } E.Do("클립의 프레임 속도", () => { foreach (var x in l) x.Vr = v; }); Note(v > 0 ? I18n.F("클립 {0}개를 {1} fps 로 정했습니다. 내보내기에서 프레임 간격을 '클립마다 정한 속도' 로 고르면 쓰입니다.", l.Count, v.ToString("0.###", CultureInfo.InvariantCulture)) : I18n.T("클립의 프레임 속도를 지웠습니다.")); }
        /// <summary>느린 클립에 사이 장면을 채운다: 느려진 만큼 프레임을 늘린 파일로 바꿔 끼우면 클립의 빠르기는 그대로다</summary>
        public void SmoothSlow(Clip c)
        {
            var m = E.P.MediaOf(c); if (m == null || m.Missing || c.Speed >= .999) return; double f = Math.Min(240, E.P.Fn / (double)E.P.Fd / c.Speed); f = Math.Max(f, m.Fn / (double)Math.Max(1, m.Fd)); ConvSpec.Rate(f.ToString("0.###", CultureInfo.InvariantCulture), out int fn, out int fd); var s = new ConvSpec { Fn = fn, Fd = fd, How = Enh.Ai ? 6 : Enh.Fast ? 5 : 3, Encoder = Prefs.Encoder }; var p = ConvPlan.Make(m, s, Math.Max(0, c.In - En.TPS / 2), Math.Min(m.Dur, c.In + c.SrcLen + En.TPS / 2)); if (p.None) { Note(I18n.T("원본의 프레임이 넉넉해서 이미 부드럽습니다.")); return; } RunConvert(new List<ConvPlan> { p }, new List<long> { c.Id }, Kit.Get("cv.dir", "") is var d && Directory.Exists(d) ? d : "", true);
        }
    }
}
