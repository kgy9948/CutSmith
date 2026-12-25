// 프레임 매치: 프로젝트와 크기 · 비율 · 프레임 속도 · 색(HDR)이 다른 영상이 들어올 때 무엇을 무엇에 맞출지
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        [Flags] public enum Odd { None = 0, Size = 1, Shape = 2, Rate = 4, Uneven = 8, Small = 16, Hdr = 32 }
        /// <summary>화면에서 가져오는 중 (명령줄 · 시험은 예전처럼 첫 영상의 규격을 바로 따른다)</summary>
        public bool MatchUi; public Media First; public readonly List<long> Fresh = new List<long>();
        static double Fps(int n, int d) => n / (double)Math.Max(1, d);
        /// <summary>영상이 프로젝트와 다른 점</summary>
        public static Odd OddOf(Project p, Media m)
        {
            if (m == null || m.Kind != "video" || m.W <= 0 || m.H <= 0) return Odd.None; Odd o = 0; if (Math.Abs(m.W - p.W) > 1 || Math.Abs(m.H - p.H) > 1) o |= Odd.Size; if (Math.Abs(m.W / (double)m.H / (p.W / (double)p.H) - 1) > .015) o |= Odd.Shape; if (Math.Min(m.W / (double)p.W, m.H / (double)p.H) < .67) o |= Odd.Small; double a = Fps(m.Fn, m.Fd), b = Fps(p.Fn, p.Fd), k = Math.Max(a, b) / Math.Min(a, b); if (Math.Abs(k - 1) > .0002) { o |= Odd.Rate; if (Math.Abs(k - Math.Round(k)) > .002) o |= Odd.Uneven; } if (m.Hdr) o |= Odd.Hdr; return o;
        }
        /// <summary>클립에 아직 남은 다른 점. 맞추기로 했거나 그대로 두기로 한 것은 빼고, 저절로 문제없이 되는 것(같은 비율의 더 큰 영상, 딱 떨어지는 프레임 속도)도 뺀다</summary>
        public Odd OddOf(Clip c)
        {
            if (c.Type != "video" || c.Fm != 0) return Odd.None; var o = OddOf(P, P.MediaOf(c)); if (o == 0) return o; if (c.Fit == 1 || c.Fit == 2 || c.Crop.Any(v => v != 0) || c.Scale.Animated || c.Scale.V != 1 || c.Stretched || c.X.V != 0 || c.Y.V != 0) o &= ~(Odd.Shape | Odd.Small); if (c.Speed != 1) o &= ~(Odd.Rate | Odd.Uneven); return o & (Odd.Shape | Odd.Uneven | Odd.Small | Odd.Hdr);
        }
        public List<Clip> OddClips => P.Seqs.SelectMany(q => q.Clips).Where(c => OddOf(c) != 0).ToList();
        public static string FpsS(int n, int d) => Fps(n, d).ToString("0.###"); public string SpecOf(Media m) => m.W + "×" + m.H + " · " + FpsS(m.Fn, m.Fd) + " fps" + (m.Vfr ? " (" + I18n.T("간격이 고르지 않음") + ")" : "") + (m.Hdr ? " · HDR" : ""); public string Spec => P.W + "×" + P.H + " · " + FpsS(P.Fn, P.Fd) + " fps";
        /// <summary>무엇이 다르고 어떻게 보이는지 한 줄씩</summary>
        public List<string> OddLines(Media m, Odd o)
        {
            var l = new List<string>(); string a = FpsS(m.Fn, m.Fd), b = FpsS(P.Fn, P.Fd); if ((o & Odd.Shape) != 0) l.Add(I18n.F("비율이 달라 옆이나 위아래에 여백이 생깁니다 ({0}×{1}).", m.W, m.H)); if ((o & Odd.Small) != 0) l.Add(I18n.F("프로젝트보다 작은 영상이라 키우면 흐려 보입니다 ({0}×{1}).", m.W, m.H)); if ((o & Odd.Uneven) != 0) l.Add(I18n.F("{0} fps 영상이라 {1} fps 에서는 움직임이 조금 고르지 않습니다.", a, b)); else if ((o & Odd.Rate) != 0) l.Add(I18n.F("{0} fps 영상입니다. {1} fps 와 딱 떨어져 움직임이 고릅니다.", a, b)); if ((o & Odd.Hdr) != 0) l.Add(I18n.T("HDR 영상입니다. CutSmith 는 일반 색(SDR)으로 바꿔 보여 주고 내보냅니다.")); return l;
        }

        /// <summary>마지막 SetRate 에서 자리가 바뀐 곳의 수와 가장 큰 차이(밀리초)</summary>
        public int RateMoved; public double RateMax;
        /// <summary>프레임 속도를 바꾼다. 모든 타임라인의 이음매를 같은 시각에 가장 가까운 프레임으로 옮긴다 (한 프레임보다 적게)</summary>
        public void SetRate(int fn, int fd)
        {
            P.Fn = fn; P.Fd = fd; P.Auto = false; var at = new HashSet<long>(); double max = 0; long S(long t) { long s = P.Snap(t); double d = Math.Abs(s - t) * 1000.0 / En.TPS; if (d > .05) { at.Add(t); max = Math.Max(max, d); } return s; }
            foreach (var q in P.Seqs)
            {
                var main = q.Main; foreach (var t in q.Tracks) { foreach (var c in t.Clips) { long e = S(c.End), s = S(c.Start); c.Start = s; c.Dur = Math.Max(P.Frame, e - s); if (c.TInDur > 0) c.TInDur = Math.Max(P.Frame * 2, P.Snap(c.TInDur)); if (c.TOutDur > 0) c.TOutDur = Math.Max(P.Frame * 2, P.Snap(c.TOutDur)); } if (t == main) { long z = 0; foreach (var c in t.Clips) { c.Start = z; z = P.Snap(z + c.Dur); c.Dur = z - c.Start; } } else Untangle(t); } foreach (var m in q.Markers) m.T = P.Snap(m.T); if (q.A >= 0) q.A = P.Snap(q.A); if (q.B >= 0) q.B = P.Snap(q.B);
            }
            RateMoved = at.Count; RateMax = max;
        }
        public string RateNote() => RateMoved == 0 ? I18n.F("프레임 속도를 {0} fps 로 바꿨습니다. 이음매는 모두 같은 시각에 있습니다.", FpsS(P.Fn, P.Fd)) : I18n.F("프레임 속도를 {0} fps 로 바꿨습니다. {1}곳이 가장 가까운 프레임으로 옮겨졌습니다 (가장 많이 {2}밀리초, 한 프레임보다 적음).", FpsS(P.Fn, P.Fd), RateMoved, RateMax.ToString("0.#"));
        /// <summary>프로젝트의 크기와 프레임 속도를 이 영상에 맞춘다. fresh: 방금 통째로 넣은 클립은 새 간격으로 길이를 다시 잰다</summary>
        public void ProjectTo(Media m, ICollection<long> fresh = null) => Do("프로젝트를 영상에 맞추기", () =>
        {
            int w = P.W, h = P.H, fn = P.Fn, fd = P.Fd; UseFormat(m); int nf = P.Fn, nd = P.Fd; P.Fn = fn; P.Fd = fd; SetRate(nf, nd); if (fresh == null) return; foreach (var c in P.Main.Clips.Where(c => fresh.Contains(c.Id) && c.In == 0 && c.Speed == 1 && c.Type == "video")) { var x = P.MediaOf(c); if (x != null) c.Dur = P.FrameT(Math.Max(1, P.FrameAt(x.Dur + P.Frame / 50))); } Pack();
        });
        /// <summary>영상을 프로젝트에 맞춘다. fit: 0 맞춤 · 1 채움 · 3 원본 크기, how: 1 가까운 장면 · 4 한 장씩 그대로(빠르기가 바뀜). 섞기와 보간(2 · 3)은 새 파일을 만드는 MatchBake 로</summary>
        public void ClipTo(ICollection<Clip> cs, int fit, int how) => Do("영상을 프로젝트에 맞추기", () => { foreach (var c in cs) { var m = P.MediaOf(c); if (m == null) continue; var o = OddOf(P, m); if ((o & (Odd.Shape | Odd.Small | Odd.Size)) != 0) c.Fit = fit; if ((o & Odd.Rate) != 0 && how == 4) SetSpeed(c, Fps(P.Fn, P.Fd) / Fps(m.Fn, m.Fd)); c.Fm = Math.Max(1, how); } });
        public void KeepAsIs(ICollection<Clip> cs) => Do("그대로 두기", () => { foreach (var c in cs) c.Fm = 16; });
        /// <summary>프레임을 프로젝트에 맞춰 새로 만드는 방법</summary>
        public BakeKind MatchKind(int how) { string f = P.Fn + "/" + P.Fd; return how == 2 ? new BakeKind { Id = "blend", Name = "프레임 섞기", Desc = "", Vf = "framerate=fps=" + f + ":interp_start=0:interp_end=255:scene=8" } : new BakeKind { Id = "interp", Name = "움직임 보간", Desc = "", Vf = "minterpolate=fps=" + f + ":mi_mode=mci:mc_mode=aobmc:me_mode=bidir:vsbmc=1" }; }
        /// <summary>섞기 · 보간한 새 파일로 바꿔 끼운다. HDR 은 색이 바뀔 수 있어 하지 않는다</summary>
        public bool MatchBake(Clip c, int how, Func<double, string, bool> prog, out string err) { err = null; var m = P.MediaOf(c); if (m == null || m.Hdr) { err = I18n.T("HDR 영상은 프레임을 새로 만들지 않습니다."); return false; } var k = MatchKind(how); if (!Bake(c.Id, k, prog, out err)) return false; BakeDone(c.Id, k); Do(k.Name, () => { var x = P.Find(c.Id, out _); if (x != null) x.Fm = how; }); return true; }
    }
    public sealed partial class MainForm
    {
        bool _asking; public static Func<Ed, Media, int> MatchTest;   // 시험: 묻는 대신 고를 것 (0 프로젝트를 · 1 영상을 · 2 그대로)
        int _matchDoc; readonly Dictionary<int, int[]> _matchMem = new Dictionary<int, int[]>();
        /// <summary>새로 들어온 클립을 살핀다. 첫 영상이면 프로젝트가 따라가고, 그 뒤로는 정해 둔 대로 하거나 묻는다</summary>
        void MatchFresh()
        {
            if (_asking || IsDisposed || E.Fresh.Count == 0 && E.First == null) return; if (_matchDoc != E.Doc) { _matchDoc = E.Doc; _matchMem.Clear(); } var ids = E.Fresh.ToList(); E.Fresh.Clear(); var first = E.First; E.First = null; if (first != null) { var o = Ed.OddOf(E.P, first); if ((o & (Ed.Odd.Size | Ed.Odd.Rate)) != 0) { E.ProjectTo(first, ids); _tl.Fit(); Note(I18n.F("프로젝트를 첫 영상에 맞췄습니다: {0}. 되돌리기로 취소할 수 있습니다.", E.Spec) + ((o & Ed.Odd.Hdr) != 0 ? " " + I18n.T("HDR 영상은 일반 색(SDR)으로 보여 줍니다.") : "")); } }
            var cs = ids.Select(i => E.P.Find(i, out _)).Where(c => c != null && c.Fm == 0 && E.OddOf(c) != 0 && E.P.MediaOf(c) != null).ToList(); foreach (var c in cs.Where(c => _matchMem.ContainsKey(c.Media)).ToList()) { var r = _matchMem[c.Media]; if (r[0] == 2) E.KeepAsIs(new[] { c }); else E.ClipTo(new[] { c }, r[1], r[2] == 4 ? 4 : 1); cs.Remove(c); } if (first != null) cs.RemoveAll(c => c.Media == first.Id && (E.OddOf(c) & ~Ed.Odd.Hdr) == 0); if (cs.Count == 0 || Prefs.Match == 3) return;
            if (Prefs.Match == 1) { E.ProjectTo(E.P.MediaOf(cs[0]), ids); Note(I18n.F("프로젝트를 영상에 맞췄습니다: {0}.", E.Spec)); return; } if (Prefs.Match == 2) { MatchApply(cs, 1, Prefs.MatchFit, Prefs.MatchHow); return; } if (DevShot.On && MatchTest == null) return; _asking = true; try { MatchAsk(cs, ids); } finally { _asking = false; }
        }
        /// <summary>고른 대로: 0 프로젝트를 영상에 · 1 영상을 프로젝트에 · 2 그대로</summary>
        void MatchApply(List<Clip> cs, int what, int fit, int how, ICollection<long> fresh = null)
        {
            foreach (var c in cs) _matchMem[c.Media] = new[] { what, fit, how }; if (what == 0) { E.ProjectTo(E.P.MediaOf(cs[0]), fresh); Note(E.RateMoved > 0 ? E.RateNote() : I18n.F("프로젝트를 영상에 맞췄습니다: {0}.", E.Spec)); return; } if (what == 2) { E.KeepAsIs(cs); return; } E.ClipTo(cs, fit, how == 4 ? 4 : 1); if (how != 2 && how != 3) { Note(I18n.F("영상 {0}개를 프로젝트에 맞췄습니다.", cs.Count)); return; }
            int n = 0, skip = 0; string er = null; foreach (var c in cs) { var m = E.P.MediaOf(c); if (m == null || (Ed.OddOf(E.P, m) & Ed.Odd.Rate) == 0) continue; if (m.Hdr) { skip++; continue; } if (!Busy(E.MatchKind(how).Name, p => E.MatchBake(c, how, p, out er), out string e2)) { if ((er ?? e2) != null) Dialogs.Error(this, er ?? e2); break; } n++; } Note(I18n.F("클립 {0}개의 프레임을 새로 만들어 맞췄습니다.", n) + (skip > 0 ? " " + I18n.F("HDR 영상 {0}개는 그대로 두었습니다.", skip) : ""));
        }
        static readonly string[] MatchFits = { "맞춤 (여백이 생길 수 있음)", "채우기 (가장자리가 잘릴 수 있음)", "원본 크기" }, MatchHows = { "가까운 장면 고르기 — 길이와 소리 그대로", "장면 섞기 — 부드럽지만 겹쳐 보일 수 있음, 새 파일", "움직임 보간 — 가장 부드럽지만 오래 걸림, 새 파일", "한 장도 버리지 않기 — 빠르기와 소리 길이가 바뀜 (음높이는 그대로)" }; static readonly int[] FitV = { 0, 1, 3 }, HowV = { 1, 2, 3, 4 };
        void MatchAsk(List<Clip> cs, ICollection<long> fresh)
        {
            var m = E.P.MediaOf(cs[0]); var o = Ed.OddOf(E.P, m); int pick = 1, fit = Math.Max(0, Array.IndexOf(FitV, Prefs.MatchFit)), how = Math.Max(0, Array.IndexOf(HowV, Prefs.MatchHow)); bool keep = false; if (MatchTest != null) { MatchApply(cs, MatchTest(E, m), FitV[fit], HowV[how], fresh); return; } E.Pause(); int others = cs.Select(c => c.Media).Distinct().Count() - 1; bool shape = (o & (Ed.Odd.Shape | Ed.Odd.Size)) != 0, rate = (o & Ed.Odd.Rate) != 0, hdrOnly = (o & ~Ed.Odd.Hdr) == 0; if (hdrOnly) { E.KeepAsIs(cs); Note(I18n.T("HDR 영상은 일반 색(SDR)으로 보여 줍니다.")); return; }
            int k = Dialogs.Custom(this, "프로젝트와 다른 영상입니다", I18n.F("프로젝트: {0}", E.Spec) + "\n" + I18n.F("영상: {0}", E.SpecOf(m)) + (others > 0 ? "\n" + I18n.F("다른 영상 {0}개도 함께 정합니다.", others) : ""), new[] { "이렇게 하기", "나중에" }, b =>
            {
                TCheck R(int i, string s, string d) { var r = new TCheck(s, true, "match") { Checked = pick == i }; r.CheckedChanged += (x, y) => { if (r.Checked) pick = i; }; b.Body.Controls.Add(r); var l = L.Text(d, true, 500); l.Margin = new Padding(T.Dpi(28), 0, 0, T.Dpi(8)); b.Body.Controls.Add(l); return r; } R(0, "프로젝트를 영상에 맞추기", I18n.F("프로젝트가 {0}×{1} · {2} fps 로 바뀝니다. 이미 자른 곳은 같은 시각에 남습니다.", m.W, m.H, Ed.FpsS(m.Fn, m.Fd)));
                R(1, "영상을 프로젝트에 맞추기", "프로젝트는 그대로 두고 이 영상만 아래처럼 맞춥니다."); if (shape) { var cb = new TCombo(420, MatchFits.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = fit, Margin = new Padding(T.Dpi(28), 0, 0, T.Dpi(6)) }; cb.SelectedIndexChanged += (x, y) => fit = Math.Max(0, cb.SelectedIndex); b.Body.Controls.Add(cb); } if (rate) { var ch = new TCombo(420, MatchHows.Take(m.Hdr ? 1 : 4).Concat(m.Hdr ? new[] { MatchHows[3] } : new string[0]).Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = m.Hdr ? 0 : how, Margin = new Padding(T.Dpi(28), 0, 0, T.Dpi(10)) }; ch.SelectedIndexChanged += (x, y) => how = m.Hdr && ch.SelectedIndex == 1 ? 3 : Math.Max(0, ch.SelectedIndex); if (m.Hdr) how = 0; b.Body.Controls.Add(ch); }
                R(2, "그대로 두기", "아무것도 바꾸지 않습니다. 영상 전체가 보이고, 남는 곳은 여백입니다."); if ((o & Ed.Odd.Hdr) != 0) b.Body.Controls.Add(L.Text(I18n.T("HDR 영상은 일반 색(SDR)으로 보여 줍니다."), true, 520)); var kp = new TCheck("다음부터 이렇게 (설정 › 화면에서 바꿀 수 있습니다)"); kp.CheckedChanged += (x, y) => keep = kp.Checked; b.Body.Controls.Add(kp);
            }, 600); if (k != 0) return; Prefs.MatchFit = FitV[fit]; Prefs.MatchHow = HowV[how]; if (keep) Prefs.Match = pick + 1; MatchApply(cs, pick, FitV[fit], HowV[how], fresh);
        }
        /// <summary>한 클립을 다시 맞추기 (오른쪽 판 · 클립 메뉴)</summary>
        void MatchClip(Clip c) { E.Do("맞춤 다시 정하기", () => c.Fm = 0); _matchMem.Remove(c.Media); _asking = true; try { MatchAsk(new List<Clip> { c }, null); } finally { _asking = false; } }
        /// <summary>맞지 않는 클립 목록. 줄을 누르면 그 자리로 가고, 한꺼번에 맞출 수 있다</summary>
        public void OddList()
        {
            E.Pause(); var l = E.OddClips; if (l.Count == 0) { Note(I18n.T("프로젝트와 맞지 않는 클립이 없습니다.")); return; } int fit = Math.Max(0, Array.IndexOf(FitV, Prefs.MatchFit)), how = Math.Max(0, Array.IndexOf(HowV, Prefs.MatchHow)); long go = 0; int k = Dialogs.Custom(this, "맞지 않는 클립", I18n.F("프로젝트: {0}", E.Spec) + "\n" + I18n.F("맞지 않는 클립 {0}개", l.Count), new[] { "모두 맞추기", "모두 그대로 두기", "닫기" }, b => { foreach (var c in l.Take(12)) { var m = E.P.MediaOf(c); long id = c.Id; var t = new TButton(Names.Keep(E.P.Tc(c.Start) + "   " + (c.Name.Length > 40 ? c.Name.Substring(0, 40) + "…" : c.Name))) { Margin = new Padding(0, 0, 0, T.Dpi(2)) }; t.Click += (x, y) => { go = id; b.Close(); }; b.Body.Controls.Add(t); var s = L.Text(string.Join(" ", E.OddLines(m, E.OddOf(c))), true, 520); s.Margin = new Padding(T.Dpi(8), 0, 0, T.Dpi(8)); b.Body.Controls.Add(s); } if (l.Count > 12) b.Body.Controls.Add(L.Text(I18n.F("… 그 밖에 {0}개", l.Count - 12), true, 500)); var cb = new TCombo(480, MatchFits.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = fit }; cb.SelectedIndexChanged += (x, y) => fit = Math.Max(0, cb.SelectedIndex); var ch = new TCombo(480, MatchHows.Select(x => (object)I18n.T(x)).ToArray()) { SelectedIndex = how }; ch.SelectedIndexChanged += (x, y) => how = Math.Max(0, ch.SelectedIndex); b.Body.Controls.Add(cb); b.Body.Controls.Add(ch); }, 600);
            if (go != 0) { var c = E.P.Find(go, out _); if (c != null) { E.Select(go); E.Seek(c.Start); _ins.Show_("pic"); } else Note(I18n.T("다른 타임라인에 있는 클립입니다.")); return; } if (k == 0) { l = l.Where(c => E.P.Find(c.Id, out _) != null).ToList(); if (l.Count > 0) MatchApply(l, 1, FitV[fit], HowV[how]); } else if (k == 1) E.KeepAsIs(l);
        }
    }
    public sealed partial class Inspector
    {
        /// <summary>프로젝트와 다른 점이 남아 있으면 화면 탭 맨 위에</summary>
        void OddCard(FlowLayoutPanel f, Clip c) { var o = E.OddOf(c); if (o == 0) return; var m = E.P.MediaOf(c); var k = new TCard(I18n.T("프로젝트와 다른 영상")); foreach (var s in E.OddLines(m, o)) KitForm.Full(k, KitForm.Sub(s)); Row_(k, Bt("맞추기…", "\uE9A6", () => Run?.Invoke("match"), BtnKind.Primary), Bt("그대로 두기", null, () => { var x = E.P.Find(c.Id, out _); if (x != null) E.KeepAsIs(new[] { x }); })); f.Controls.Add(k); }
        /// <summary>프로젝트 탭: 다른 규격의 영상이 들어올 때 할 일과 맞지 않는 클립</summary>
        void MatchCard(FlowLayoutPanel f)
        {
            var k = new TCard(I18n.T("프레임 매치")); var n = E.OddClips.Count; if (n > 0) { var b = new TButton(I18n.F("맞지 않는 클립 {0}개 보기", n), BtnKind.Normal, "\uE7BA") { AutoWidth = false, Width = InW }; b.Click += (s, e) => Run?.Invoke("oddlist"); KitForm.Full(k, b); } KitForm.Full(k, KitForm.Sub("다른 규격의 영상이 들어오면")); KitForm.Full(k, MatchCombo(InW)); KitForm.Full(k, KitForm.Sub("프로젝트의 색은 일반 색(SDR)입니다. HDR 영상은 바꿔서 보여 줍니다.")); f.Controls.Add(k);
        }
        public static TCombo MatchCombo(int w) { var cb = new TCombo(200, "묻기", "늘 프로젝트를 영상에 맞추기", "늘 영상을 프로젝트에 맞추기", "맞추지 않기") { SelectedIndex = Prefs.Match }; if (w > 0) cb.Width = w; cb.SelectedIndexChanged += (s, e) => { if (cb.SelectedIndex >= 0) Prefs.Match = cb.SelectedIndex; }; return cb; }
    }
}
