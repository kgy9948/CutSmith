// 1.13: 빈자리 닫기 · 두 번 쓴 장면 표시 · 작업 기록 · 따라다니며 가리기 · 챕터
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
        // ── 빈자리 ──
        /// <summary>본편의 빈자리 클립 수</summary>
        public bool CloseGapHere()
        {
            var selected = One == null ? null : TrackOf(One);
            foreach (var t in P.Tracks.Where(x => selected == null || x == selected))
            {
                if (t.Lock) continue;
                if (t == P.Main)
                {
                    var blank = t.At(Now);
                    if (blank == null || !IsBlank(blank)) continue;
                    if (P.Tracks.Any(x => x != t && x.Video && x.Role == "" && x.Over(blank.Start, blank.End).Any())) continue;
                    var pos = blank.Start;
                    Do("빈자리 닫기", () => { Sel.Remove(blank.Id); RemoveMain(blank); });
                    Seek(pos);
                    return true;
                }
                var right = t.Clips.FirstOrDefault(x => x.Start > Now);
                if (right == null || t.At(Now) != null) continue;
                var left = t.Clips.LastOrDefault(x => x.End <= Now);
                if (left == null && selected != t) continue;
                long start = left?.End ?? 0;
                var tail = t.Clips.SkipWhile(x => x != right).ToList();
                if (tail.Any(IsLinked)) continue;
                long delta = right.Start - start;
                Do("빈자리 닫기", () => { foreach (var x in tail) x.Start -= delta; });
                Seek(start);
                return true;
            }
            Say(I18n.T("지금 선에 닫을 수 있는 빈자리가 없습니다."));
            return false;
        }
        public int Blanks => P.Main.Clips.Count(IsBlank);
        /// <summary>본편의 빈자리를 모두 없앤다. 그 위에 겹친 것이 있으면 그 자리는 남긴다. 돌려주는 값: 닫은 수와 남긴 수</summary>
        public int CloseGaps(out int kept)
        {
            var bs = P.Main.Clips.Where(IsBlank).ToList(); var keep = bs.Where(b => P.Tracks.Any(t => t != P.Main && t.Video && t.Role == "" && t.Over(b.Start, b.End).Any())).ToList(); kept = keep.Count; bs = bs.Except(keep).ToList(); if (bs.Count > 0) { Do("빈자리 닫기", () => { foreach (var b in bs) RemoveMain(b); }); Seek(Math.Min(_now, P.Dur)); } return bs.Count;
        }
        /// <summary>덧붙임 트랙의 클립 사이를 앞으로 당겨 붙인다 (첫 클립의 자리는 그대로)</summary>
        public int CloseTrack(Track t) { if (t.Lock || t.Clips.Count < 2) return 0; int n = 0; long id = t.Id; Do("빈자리 닫기", () => { var x = P.Tracks.First(q => q.Id == id); for (int i = 1; i < x.Clips.Count; i++) if (x.Clips[i].Start > x.Clips[i - 1].End) { x.Clips[i].Start = x.Clips[i - 1].End; n++; } }); return n; }

        // ── 두 번 쓴 장면 ──
        long _dupAt = -1; Dictionary<long, List<long[]>> _dup; public static bool ShowDups { get => Kit.GetBool("tl.dups", false); set => Kit.Set("tl.dups", value); }
        /// <summary>같은 원본의 같은 부분을 두 번 넘게 보여 주는 곳: 클립 → 클립 안의 구간들. 두 프레임보다 짧게 겹치는 것은 뺀다</summary>
        public Dictionary<long, List<long[]>> Dups()
        {
            if (_dup != null && _dupAt == Stamp) return _dup; var r = new Dictionary<long, List<long[]>>(); foreach (var g in P.Tracks.Where(t => t.Video && !t.Hide).SelectMany(t => t.Clips).Where(c => c.Type == "video").GroupBy(c => c.Media))
            {
                var l = g.OrderBy(c => c.In).ToList(); for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count && l[j].In < l[i].In + l[i].SrcLen; j++) { long a = l[j].In, b = Math.Min(l[i].In + l[i].SrcLen, l[j].In + l[j].SrcLen); if (b - a <= P.Frame * 2) continue; foreach (var c in new[] { l[i], l[j] }) { long x = (long)((a - c.In) / c.Speed), y = (long)((b - c.In) / c.Speed); if (c.Rev) { long z = c.Dur - y; y = c.Dur - x; x = z; } if (!r.TryGetValue(c.Id, out var q)) r[c.Id] = q = new List<long[]>(); q.Add(new[] { Math.Max(0, x), Math.Min(c.Dur, y) }); } }
            }
            foreach (var k in r.Keys.ToList()) { var o = new List<long[]>(); foreach (var x in r[k].OrderBy(x => x[0])) if (o.Count > 0 && x[0] <= o[o.Count - 1][1]) o[o.Count - 1][1] = Math.Max(o[o.Count - 1][1], x[1]); else o.Add(x); r[k] = o; } _dup = r; _dupAt = Stamp; return r;
        }

        // ── 작업 기록 ──
        /// <summary>여러 단계를 한 번에: 음수는 되돌리기, 양수는 다시 하기</summary>
        public void GoHistory(int d) { var p = H.Go(d, out string w); if (p == null) return; Pause(); Swap(p); Say(w == null ? I18n.T("처음 상태로 돌아갔습니다.") : I18n.F("'{0}' 까지 한 상태입니다.", I18n.T(w))); }

        // ── 가리기 ──
        public static bool IsCover(FxI f) => f.Id == "censor" || f.Id == "censor-blur"; public FxI CoverOf(Clip c) => c?.Fx.LastOrDefault(IsCover);
        /// <summary>고른 곳을 가리는 효과를 만든다. 앞뒤로 따라간 길이 있으면 움직임 점으로</summary>
        public void Cover(Clip c, RectangleF r, List<TrackPt> p, bool blur) => Do("가리기", () => { var f = FxCat.Make(blur ? "censor-blur" : "censor"); f.Par["bw1"].V = Math.Min(100, r.Width * 118); f.Par["bh1"].V = Math.Min(100, r.Height * 118); f.Par["bx"].V = (r.X + r.Width / 2) * 100; f.Par["by"].V = (r.Y + r.Height / 2) * 100; if (blur) f.Par["rad"].V = 70; if (p != null && p.Count > 1) { f.Par["bx"].K = Thin(p, q => q.X * 100, .15); f.Par["by"].K = Thin(p, q => q.Y * 100, .15); } c.Fx.Add(f); });
        /// <summary>놓친 곳부터 다시: from 뒤의 점을 새로 따라간 길로 바꾼다</summary>
        public void CoverAgain(Clip c, FxI f, RectangleF r, List<TrackPt> p) => Do("이어서 가리기", () => { long at = p[0].T; void K(string k, Func<TrackPt, double> v) { var q = f.Par[k]; var l = q.K?.Where(z => z.T < at - P.Frame / 2).ToList() ?? new List<Kf> { new Kf { T = 0, V = q.V } }; if (at > P.Frame && l.Count > 0) { double u = q.At(at - P.Frame); l.RemoveAll(z => Math.Abs(z.T - (at - P.Frame)) < P.Frame / 2); l.Add(new Kf { T = at - P.Frame, V = u }); } l.AddRange(Thin(p, v, .15)); q.K = l; } K("bx", z => z.X * 100); K("by", z => z.Y * 100); f.Par["bw1"].V = Math.Max(f.Par["bw1"].V, Math.Min(100, r.Width * 118)); f.Par["bh1"].V = Math.Max(f.Par["bh1"].V, Math.Min(100, r.Height * 118)); });
        /// <summary>지금 자리에서 앞뒤로 따라간다. lostA · lostB: 놓친 시각 (클립 안), 끝까지 갔으면 -1</summary>
        public List<TrackPt> TrackBoth(Clip c, long at, RectangleF r, Func<double, bool> prog, bool back, out long lostA, out long lostB)
        {
            lostA = lostB = -1; double k = back ? at / (double)Math.Max(1, c.Dur) : 0; var f = TrackMotion(c, at, r, q => prog(k + q * (1 - k)), out bool l1); if (f == null) return null; if (l1) lostB = f.Count > 0 ? f[f.Count - 1].T : at; if (!back || at < P.Frame) return f; var b = TrackMotion(c, at, r, q => prog(q * k), out bool l2, true); if (b == null) return null; if (l2) lostA = b.Count > 0 ? b[b.Count - 1].T : at; b.Reverse(); if (b.Count > 0) b.RemoveAt(b.Count - 1); b.AddRange(f); return b;
        }
    }
    public sealed partial class TimelineView
    {
        /// <summary>두 번 쓴 부분: 클립 아래쪽의 줄무늬 띠</summary>
        void PaintDups(Graphics g, Clip c, Rectangle r) { if (!Ed.ShowDups || !E.Dups().TryGetValue(c.Id, out var l)) return; int h = T.Dpi(6); foreach (var x in l) { int a = Math.Max(r.X, r.X + (int)(x[0] * K)), b = Math.Min(r.Right, r.X + (int)(x[1] * K)); a = Math.Max(a, -10); b = Math.Min(b, Width + 10); if (b - a < 2) continue; var q = new Rectangle(a, r.Bottom - h, b - a, h); using (var br = new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.WideUpwardDiagonal, Color.FromArgb(255, 196, 60), Color.FromArgb(40, 34, 20))) g.FillRectangle(br, q); } }
    }
    public sealed partial class MainForm
    {
        void CloseGaps() { int n = E.CloseGaps(out int k); Note(n == 0 && k == 0 ? I18n.T("본편에 빈자리가 없습니다.") : I18n.F("빈자리 {0}곳을 닫았습니다.", n) + (k > 0 ? " " + I18n.F("위에 겹친 화면이 있는 {0}곳은 남겼습니다.", k) : "")); }
        void ToggleDups() { Ed.ShowDups = !Ed.ShowDups; _tl.Invalidate(); int n = E.Dups().Count; Note(!Ed.ShowDups ? I18n.T("두 번 쓴 장면 표시를 껐습니다.") : n == 0 ? I18n.T("두 번 쓴 장면이 없습니다. 생기면 클립 아래에 줄무늬로 표시합니다.") : I18n.F("클립 {0}개에 같은 장면이 있습니다. 클립 아래의 줄무늬로 표시했습니다.", n)); }
        public ContextMenuStrip HistMenu()
        {
            var m = Menu_(); var u = E.H.Undos; var r = E.H.Redos; void A(string s, int d, bool now) { var it = new ToolStripMenuItem((now ? "● " : "    ") + s) { Enabled = !now }; if (now) it.Font = T.Cur.Bold; it.Click += (x, y) => E.GoHistory(d); m.Items.Add(it); } string N(string s) => I18n.T(s); const int U = 24, R = 10; for (int i = Math.Min(R, r.Count) - 1; i >= 0; i--) A(N(r[i]), i + 1, false); if (r.Count > 0) m.Items.Add(new ToolStripSeparator()); for (int i = 0; i < Math.Min(U, u.Count); i++) A(N(u[i]), -i, i == 0); if (u.Count > U) A(I18n.F("그 앞 {0}단계", u.Count - U), -U, false); A(I18n.T("처음 상태"), -u.Count, u.Count == 0); return m;
        }
        /// <summary>얼굴이나 물건을 가린다: 네모를 그리면 앞뒤로 따라간다</summary>
        public void DoCover(bool blur) => NeedClip(c =>
        {
            long at = E.P.Snap(E.Now); if (at < c.Start || at >= c.End) { AtClip(c); at = E.P.Snap(E.Now); } Note(I18n.T("가릴 곳을 네모로 그리세요. 앞뒤로 따라갑니다.")); _pv.PickZoom(r => CoverAt(c, r, at - c.Start, blur, null), false);
        }, true);
        public void CoverMore(Clip c, FxI f) { if (E.Now < c.Start || E.Now >= c.End) AtClip(c); long at = E.P.Snap(E.Now); Note(I18n.T("지금 화면에서 가릴 곳을 다시 그리세요. 여기부터 뒤를 새로 따라갑니다.")); _pv.PickZoom(r => CoverAt(c, r, at - c.Start, false, f), false); }
        public void CoverAt(Clip c, RectangleF r, long at, bool blur, FxI again)
        {
            List<Ed.TrackPt> p = null; long a = -1, b = -1; bool ok = Busy("움직임 따라가는 중", q => (p = E.TrackBoth(c, at, r, x => q(x, ""), again == null, out a, out b)) != null, out string er); if (!ok) { if (er != null) Dialogs.Error(this, er); return; } if (again != null) { if (p.Count < 2) { Note(I18n.T("따라갈 수 없었습니다. 무늬가 뚜렷한 곳을 골라 보세요.")); return; } E.CoverAgain(c, again, r, p); } else E.Cover(c, r, p, blur); _ins.Show_("pic"); string S(long t) => E.P.Tc(c.Start + t); if (a < 0 && b < 0) { Note(I18n.T("끝까지 가렸습니다. 내보내기 전에 한 번 재생해 확인해 주세요.")); return; } long go = b >= 0 ? b : a; E.Seek(c.Start + go); Note(b >= 0 ? I18n.F("{0} 에서 놓쳤습니다. 그 뒤는 마지막 자리를 가립니다. 오른쪽 '이어서 따라가기' 로 다시 잡아 주세요.", S(b)) : I18n.F("{0} 앞은 놓쳤습니다. 그 앞은 첫 자리를 가립니다. 확인해 주세요.", S(a)));
        }
    }
    public sealed partial class Inspector
    {
        /// <summary>'화면' 탭: 클립에 가리기가 있으면 크기 · 세기 · 이어서 따라가기</summary>
        void CoverCard(FlowLayoutPanel f, Clip c)
        {
            if (!c.Fx.Any(Ed.IsCover) || E.Edition == Edition.Acts && _tab != "pic") return; long id = c.Id; int n = 0; foreach (var fx in c.Fx.Where(Ed.IsCover).ToList()) { int ix = c.Fx.IndexOf(fx); n++; bool blur = fx.Id == "censor-blur"; FxI X(Clip x) => ix < x.Fx.Count && Ed.IsCover(x.Fx[ix]) ? x.Fx[ix] : null; var k = new TCard(I18n.T(blur ? "가리기: 흐리게" : "가리기: 모자이크") + (c.Fx.Count(Ed.IsCover) > 1 ? " " + n : "")); void Pv(string nm, string key, double lo, double hi, double df) => D(k, id, nm, lo, hi, df, Pc, x => X(x)?.Par[key].At(Lt(x)) ?? df, (x, v) => { var q = X(x); if (q != null) q.Par[key].Set(Lt(x), v, E.P.Frame / 2); }); Pv("폭", "bw1", 1, 100, 25); Pv("높이", "bh1", 1, 100, 25); if (blur) Pv("세기", "rad", 1, 100, 70); else Pv("칸 크기", "cell", 4, 120, 28); Row_(k, Bt("이어서 따라가기…", "\uE8B0", () => { var x = E.P.Find(id, out _); if (x != null && X(x) != null) (FindForm() as MainForm)?.CoverMore(x, X(x)); }), Bt("빼기", "\uE74D", () => { var x = E.P.Find(id, out _); if (x != null) { E.Do("가리기 빼기", () => x.Fx.RemoveAt(ix)); BeginInvoke(new Action(Build)); } })); KitForm.Full(k, KitForm.Sub("놓친 곳에서 멈춘 뒤 '이어서 따라가기' 로 다시 잡으세요. 내보내기 전에 끝까지 확인해 주세요.")); f.Controls.Add(k); }
        }
    }
}
