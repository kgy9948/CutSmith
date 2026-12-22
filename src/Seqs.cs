// 여러 타임라인 · 중첩 · 멀티캠 · 3점 편집(원본에서 골라 넣기) · 슬라이드 · 대체 테이크
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        // ── 타임라인 ──
        public string SeqName(Seq q) => q.Name != "" ? q.Name : I18n.T(q.Multi ? "멀티캠" : "타임라인") + " " + (P.Seqs.IndexOf(q) + 1);
        int NewSeqId() => P.Seqs.Max(q => q.Id) + 1; Seq MakeSeq(string name, bool multi = false) { var q = new Seq { Id = NewSeqId(), Name = name, Multi = multi }; q.Tracks.Add(new Track { Id = P.NextId++, Name = "본편" }); return q; }
        /// <summary>다른 타임라인을 연다</summary>
        public void OpenSeq(int id) { int i = P.Seqs.FindIndex(q => q.Id == id); if (i < 0 || i == P.CurIx) return; Pause(); P.Cur.Now = _now; P.CurIx = i; Sel.Clear(); long t = P.Cur.Now; _now = 0; Fire(); SelChanged?.Invoke(); Seek(Math.Min(t, P.Dur)); NowChanged?.Invoke(); SeqChanged?.Invoke(); }
        public event Action SeqChanged;
        public void AddSeq() { Seq q = null; Do("타임라인 추가", () => { q = MakeSeq(""); P.Seqs.Add(q); }); OpenSeq(q.Id); }
        public void CopySeq() { Seq q = null; Do("타임라인 복제", () => { var o = P.Cur; q = new Seq { Id = NewSeqId(), Name = SeqName(o) + " " + I18n.T("복사본"), Multi = o.Multi }; foreach (var t in o.Tracks) { var n = Track.Read(MiniJson.Parse(One_(t))); n.Id = P.NextId++; foreach (var c in n.Clips) c.Id = P.NextId++; q.Tracks.Add(n); } foreach (var m in o.Markers) q.Markers.Add(new Marker { T = m.T, Name = m.Name }); P.Seqs.Add(q); }); OpenSeq(q.Id); } string One_(Track t) { var b = new System.Text.StringBuilder("["); t.Write(b, P, false, t.Mute); return b.ToString(1, b.Length - 1); }
        public bool DropSeq() { var q = P.Cur; if (P.Seqs.Count < 2) return false; if (P.Seqs.Any(x => x != q && x.Clips.Any(c => c.Type == "seq" && c.Seq == q.Id))) { Say(I18n.T("다른 타임라인 안에서 쓰고 있어 지울 수 없습니다.")); return false; } int to = P.Seqs.First(x => x != q).Id; OpenSeq(to); Do("타임라인 지우기", () => { P.Seqs.Remove(q); P.CurIx = Math.Max(0, P.Seqs.FindIndex(x => x.Id == to)); }); SeqChanged?.Invoke(); return true; }
        public Clip SeqClip(Seq q) => new Clip { Id = P.NextId++, Type = "seq", Seq = q.Id, Name = SeqName(q), Dur = Math.Max(P.Frame, P.Snap(q.Dur)) };
        /// <summary>다른 타임라인을 지금 선 자리에 클립으로</summary>
        public bool InsertSeq(Seq q) { if (q.Dur <= 0 || P.Contains(q, P.Cur.Id)) { Say(I18n.T("자기 자신을 품는 타임라인은 넣을 수 없습니다.")); return false; } long at = P.Snap(_now); Clip c = null; Do("타임라인 넣기", () => { c = SeqClip(q); SplitAt(P.Main, at); InsertMain(new List<Clip> { c }, P.Main.Clips.Count(x => x.Start < at)); }); Select(c.Id); return true; }
        /// <summary>비어 있는 자리를 지키는 투명 클립</summary>
        Clip Blank(long d) => new Clip { Id = P.NextId++, Type = "color", Color = 0, Dur = d, Name = I18n.T("빈자리") }; public static bool IsBlank(Clip c) => c.Type == "color" && c.Color >> 24 == 0 && c.Fx.Count == 0;
        /// <summary>고른 클립들을 새 타임라인으로 묶어 클립 하나로 바꾼다</summary>
        public Clip Nest()
        {
            var cs = SelClips; if (cs.Count == 0) return null; var main = P.Main.Clips.Where(cs.Contains).ToList(); if (main.Count > 0) { int i0 = P.Main.Clips.IndexOf(main.First()), i1 = P.Main.Clips.IndexOf(main.Last()); main = P.Main.Clips.Skip(i0).Take(i1 - i0 + 1).ToList(); cs = cs.Union(main).ToList(); } long a = main.Count > 0 ? main[0].Start : cs.Min(c => c.Start), b = main.Count > 0 ? main.Last().End : cs.Max(c => c.End); Clip r = null;
            Do("하나로 묶기 (중첩)", () =>
            {
                var q = MakeSeq(""); P.Seqs.Add(q); var qm = q.Tracks[0]; foreach (var t in P.Tracks.ToList()) { var l = t.Clips.Where(cs.Contains).ToList(); if (l.Count == 0) continue; Track to; if (t == P.Main) to = qm; else { to = new Track { Id = P.NextId++, Video = t.Video, Role = t.Role, Name = t.Name, Vol = t.Vol.Copy(), Pan = t.Pan.Copy(), Dsp = t.Dsp.Copy() }; q.Tracks.Add(to); } foreach (var c in l) { t.Clips.Remove(c); c.Start -= a; if (c.Start < 0) { c.CutHead(-c.Start); } to.Clips.Add(c); } to.Sort(); }
                if (qm.Clips.Count == 0) { var bl = Blank(b - a); qm.Clips.Add(bl); } if (qm.Clips[0].TIn != "" && main.Count > 0) { qm.Clips[0].TIn = ""; } r = SeqClip(q); r.Dur = b - a; if (main.Count > 0) { r.Start = a; P.Main.Clips.Add(r); P.Main.Sort(); Pack(); } else PutFree(r, a); DropEmpty();
            }); Select(r.Id); SeqChanged?.Invoke(); return r;
        }
        /// <summary>묶은 것을 다시 풀어 놓는다</summary>
        public bool Unnest(Clip c)
        {
            var q = P.SeqOf(c); var t = TrackOf(c); if (q == null || t != P.Main || c.Speed != 1 || c.Rev) { Say(I18n.T("본편에 있고 빠르기를 바꾸지 않은 묶음만 풀 수 있습니다.")); return false; } long a = c.In, b = c.In + c.Dur, at = c.Start; var made = new List<long>();
            Do("묶음 펼치기", () => { int ix = P.Main.Clips.IndexOf(c); P.Main.Clips.Remove(c); int k = 0; var cams = q.Cams; foreach (var s in q.Tracks) { if (c.Angle >= 0 && s.Video && cams.IndexOf(s) != c.Angle) continue; foreach (var o in s.Clips.Where(x => x.End > a && x.Start < b)) { var n = o.Copy(P.NextId++); if (n.Start < a) n.CutHead(a - n.Start); if (n.End > b) n.CutTail(n.End - b); long off = n.Start - a; made.Add(n.Id); if (s == q.Main || c.Angle >= 0 && s.Video) P.Main.Clips.Insert(ix + k++, n); else PutFree(n, at + off, null, s.Role); } } Pack(); }); Select(made.ToArray()); return true;
        }
        // ── 멀티캠 ──
        /// <summary>겹쳐 놓은 영상들을 카메라로 하는 멀티캠 클립 하나를 만든다</summary>
        public Clip MakeMulti()
        {
            var cs = SelClips.Where(c => c.Type == "video" || c.Type == "seq").OrderByDescending(c => TrackOf(c) == P.Main).ThenBy(c => P.Tracks.IndexOf(TrackOf(c))).ToList(); if (cs.Count < 2) { Say(I18n.T("함께 찍은 영상 클립을 두 개 이상 고르세요. 시작 시각은 '본편 소리에 자동으로 맞추기' 로 맞출 수 있습니다.")); return null; } long a = cs.Min(c => c.Start), b = cs.Max(c => c.End); var m = cs.FirstOrDefault(c => TrackOf(c) == P.Main); int ix = m != null ? P.Main.Clips.IndexOf(m) : P.Main.Clips.Count(c => c.Start < a); Clip r = null;
            Do("멀티캠 만들기", () => { var q = MakeSeq("", true); P.Seqs.Add(q); bool first = true; foreach (var c in cs) { TrackOf(c).Clips.Remove(c); var t = first ? q.Tracks[0] : new Track { Id = P.NextId++ }; if (!first) q.Tracks.Add(t); t.Name = I18n.T("카메라") + " " + (q.Cams.Count); c.Start -= a; c.TIn = c.TOut = ""; c.Scale = new P(1); c.X = new P(0); c.Y = new P(0); if (first && c.Start > 0) { var bl = Blank(c.Start); t.Clips.Add(bl); } t.Clips.Add(c); first = false; } r = SeqClip(q); r.Dur = P.Snap(b - a); r.Angle = 0; r.AAngle = 0; P.Main.Clips.Insert(Math.Min(ix, P.Main.Clips.Count), r); Pack(); DropEmpty(); }); Select(r.Id); SeqChanged?.Invoke(); return r;
        }
        public Clip MultiAt(long t) { var c = P.Main.At(t); return c != null && P.SeqOf(c) is Seq q && q.Multi ? c : null; }
        /// <summary>지금부터 n 번 카메라로 (클립 가운데면 나누고 뒤쪽만)</summary>
        public bool SetAngle(int n) { long at = P.Snap(_now); var c = MultiAt(at); if (c == null || n < 0 || n >= P.SeqOf(c).Cams.Count) return false; if (c.Angle == n) return true; Do("카메라 바꾸기", () => { if (at > c.Start) { var pv = c; c = SplitAt(P.Main, at) ?? c; } c.Angle = n; int i = P.Main.Clips.IndexOf(c); void Glue(int k) { if (k < 1 || k >= P.Main.Clips.Count) return; var x = P.Main.Clips[k - 1]; var y = P.Main.Clips[k]; if (x.Type == "seq" && y.Type == "seq" && x.Angle == y.Angle && Through(x, y)) { x.Dur += y.Dur; P.Main.Clips.RemoveAt(k); } } Glue(i + 1); Glue(i); }); return true; }
        // ── 시작 · 끝 표시와 3점 편집 ──
        public void MarkIn() { long t = P.Snap(_now); Do("시작 표시", () => { P.Cur.A = t; if (P.Cur.B >= 0 && P.Cur.B <= t) P.Cur.B = -1; }); } public void MarkOut() { long t = P.Snap(_now); Do("끝 표시", () => { P.Cur.B = t; if (P.Cur.A >= t) P.Cur.A = -1; }); } public void MarkClear() => Do("표시 지우기", () => P.Cur.A = P.Cur.B = -1);
        public bool Range(out long a, out long b) { a = P.Cur.A >= 0 ? P.Cur.A : 0; b = P.Cur.B >= 0 ? Math.Min(P.Cur.B, P.Dur) : P.Dur; return (P.Cur.A >= 0 || P.Cur.B >= 0) && b > a; }
        /// <summary>표시한 구간을 모든 트랙에서 지운다. ripple 이면 뒤를 당기고, 아니면 빈자리로 남긴다</summary>
        public bool RangeDelete(bool ripple) { if (!Range(out long a, out long b)) { Say(I18n.T("I 와 O 로 구간을 먼저 표시하세요.")); return false; } Do(ripple ? "구간 지우고 당기기" : "구간 비우기", () => { foreach (var t in P.Tracks.Where(t => !t.Lock)) { SplitAt(t, a); SplitAt(t, b); if (t != P.Main) t.Clips.RemoveAll(c => c.Start >= a && c.End <= b); } if (ripple) CutMain(a, Math.Min(b, P.Main.End)); else BlankMain(a, Math.Min(b, P.Main.End)); if (ripple && b > P.Main.End && P.Main.End < a) ShiftOut(a, b); P.Cur.A = P.Cur.B = -1; DropEmpty(); }); Seek(Math.Min(a, P.Dur)); return true; }
        void BlankMain(long a, long b) { if (b <= a) return; SplitAt(P.Main, a); SplitAt(P.Main, b); int i = P.Main.Clips.FindIndex(c => c.Start >= a); P.Main.Clips.RemoveAll(c => c.Start >= a && c.End <= b); if (i < 0) i = P.Main.Clips.Count; P.Main.Clips.Insert(Math.Min(i, P.Main.Clips.Count), Blank(b - a)); Pack(); }
        /// <summary>고른 클립을 지우되 자리는 남긴다</summary>
        public void Lift() { var cs = SelClips; if (cs.Count == 0) return; Do("빈자리 남기고 지우기", () => { foreach (var c in cs) { var t = TrackOf(c); if (t == P.Main) { int i = t.Clips.IndexOf(c); t.Clips[i] = Blank(c.Dur); } else t.Clips.Remove(c); } Pack(); DropEmpty(); }); Select(); }
        /// <summary>원본의 [a, b) 를 넣는다. 0 끼워 넣기 · 1 덮어쓰기 · 2 끝에 잇기 · 3 위에 겹치기. 타임라인에 시작 · 끝 표시가 둘 다 있으면 그 길이에 맞춘다(3점 편집)</summary>
        public Clip PutSource(Media m, long a, long b, int mode)
        {
            long at = P.Cur.A >= 0 ? P.Cur.A : P.Snap(_now), len = Math.Max(P.Frame, P.FrameT(P.FrameAt(Math.Max(0, b - a) + P.Frame / 50))); if (P.Cur.A >= 0 && P.Cur.B > P.Cur.A) len = m.Kind == "image" ? P.Cur.B - P.Cur.A : Math.Min(P.Cur.B - P.Cur.A, P.FrameT(P.FrameAt(m.Dur - a + P.Frame / 50))); else if (P.Cur.A < 0 && P.Cur.B >= 0) at = Math.Max(0, P.Cur.B - len); Clip c = null; if (!m.Video && mode < 3) mode = 3;
            Do(new[] { "끼워 넣기", "덮어쓰기", "끝에 잇기", "위에 겹치기" }[mode], () =>
            {
                c = NewClip(m); c.In = m.Kind == "image" ? 0 : a; c.Dur = len; if (mode == 3) { PutFree(c, at); } else if (mode == 2) InsertMain(new List<Clip> { c }, P.Main.Clips.Count);
                else { if (at > P.Main.End) P.Main.Clips.Add(Blank(at - P.Main.End)); Pack(); if (mode == 0) { foreach (var t in Others.ToList()) SplitAt(t, at); SplitAt(P.Main, at); InsertMain(new List<Clip> { c }, P.Main.Clips.Count(x => x.Start < at)); } else { long e = at + len; SplitAt(P.Main, at); SplitAt(P.Main, e); int i = P.Main.Clips.Count(x => x.Start < at); P.Main.Clips.RemoveAll(x => x.Start >= at && x.End <= e); P.Main.Clips.Insert(i, c); Pack(); } } P.Cur.A = P.Cur.B = -1;
            }); Select(c.Id); Seek(Math.Min(c.End, P.Dur)); return c;
        }
        /// <summary>클립은 그대로 두고 자리만 앞뒤로. 양옆 클립이 그만큼 늘고 준다 (슬라이드)</summary>
        public bool Slide(Clip c, long d)
        {
            var t = TrackOf(c); int i = t.Clips.IndexOf(c); if (i <= 0 || i + 1 >= t.Clips.Count) { Say(I18n.T("양옆에 붙은 클립이 있어야 합니다.")); return false; } var p = t.Clips[i - 1]; var n = t.Clips[i + 1]; if (p.End != c.Start || n.Start != c.End) return false; d = P.Snap(d); long Tail(Clip x) { long sd = P.SrcDur(x); return !x.Timed || sd <= 0 ? long.MaxValue / 4 : P.FrameT(P.FrameAt((long)(Math.Max(0, x.Rev ? x.In : sd - x.In - x.SrcLen) / x.Speed) + P.Frame / 50)); } long Head(Clip x) { long sd = P.SrcDur(x); return !x.Timed || sd <= 0 ? long.MaxValue / 4 : P.FrameT(P.FrameAt((long)(Math.Max(0, x.Rev ? sd - x.In - x.SrcLen : x.In) / x.Speed) + P.Frame / 50)); }
            d = d > 0 ? Math.Min(d, Math.Min(Tail(p), n.Dur - P.Frame)) : -Math.Min(-d, Math.Min(Head(n), p.Dur - P.Frame)); if (d == 0) return false; Do("자리 옮기기 (슬라이드)", () => { p.CutTail(-d); c.Start += d; n.CutHead(d); }, "slide" + c.Id); return true;
        }
        // ── 대체 테이크 ──
        public void AddTake(Clip c, Media m, long at = 0) => Do("테이크 더하기", () => { if (c.Takes == null) c.Takes = new List<Take>(); c.Takes.Add(new Take { Media = m.Id, In = at }); });
        /// <summary>고른 클립들을 첫 클립의 테이크로 겹쳐 담는다</summary>
        public int StackTakes() { var cs = SelClips.Where(c => c.Type == "video").OrderBy(c => c.Start).ToList(); if (cs.Count < 2) { Say(I18n.T("같은 장면을 찍은 영상 클립을 두 개 이상 고르세요.")); return 0; } var f = cs[0]; Do("테이크로 모으기", () => { if (f.Takes == null) f.Takes = new List<Take>(); foreach (var c in cs.Skip(1)) { f.Takes.Add(new Take { Media = c.Media, In = c.In }); if (c.Takes != null) f.Takes.AddRange(c.Takes); var t = TrackOf(c); if (t == P.Main) RemoveMain(c); else t.Clips.Remove(c); } DropEmpty(); }); Select(f.Id); return f.Takes.Count + 1; }
        /// <summary>다음 테이크로 바꾼다. 자리와 길이는 그대로</summary>
        public bool NextTake(Clip c) { if (c.Takes == null || c.Takes.Count == 0) { Say(I18n.T("이 클립에는 다른 테이크가 없습니다.")); return false; } var k = c.Takes[0]; var m = P.Media.FirstOrDefault(x => x.Id == k.Media); if (m == null) return false; Do("테이크 바꾸기", () => { c.Takes.RemoveAt(0); c.Takes.Add(new Take { Media = c.Media, In = c.In }); c.Media = m.Id; c.Name = m.Name; c.AStream = -1; c.In = Math.Max(0, Math.Min(k.In, m.Dur - c.SrcLen)); if (c.In + c.SrcLen > m.Dur + P.Frame) c.Speed = Math.Max(.05, m.Dur / (double)c.Dur); }); Say(I18n.F("테이크: {0}", m.Name)); return true; }
    }

    /// <summary>따로 도는 작은 재생기 (원본 고르기 · 멀티캠 창)</summary>
    public sealed class MiniPlayer : Control
    {
        public readonly IntPtr H; public MiniPlayer() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); H = En.Init() ? En.en_open(MiniJson.Write(MiniJson.O("fxDir", En.FxDirs, "cacheDir", En.FxCacheDir))) : IntPtr.Zero; } protected override void OnPaintBackground(PaintEventArgs e) { } protected override void OnPaint(PaintEventArgs e) { }
        void At() { if (H != IntPtr.Zero && IsHandleCreated && !_gone) En.en_attach(H, Handle, Math.Max(2, Width), Math.Max(2, Height), 0xFF0E0E12); } bool _gone; protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); At(); } protected override void OnResize(EventArgs e) { base.OnResize(e); At(); } protected override void Dispose(bool d) { if (d && !_gone) { _gone = true; if (H != IntPtr.Zero) En.en_close(H); } base.Dispose(d); }
        public void Load(string json) { if (H != IntPtr.Zero) En.en_timeline(H, json); } public void Vol(double v) { if (H != IntPtr.Zero) En.en_set(H, 1, Prefs.UseProxy ? 1 : 0, (float)v, 0, 0); } public long Pos { get { En.en_state(H, out var s); return s.Pos; } } public bool Playing { get { En.en_state(H, out var s); return s.Playing != 0; } } public void Seek(long t) => En.en_seek(H, t); public void Play(double r = 1) => En.en_play(H, r); public void Pause() => En.en_pause(H);
    }
    /// <summary>원본에서 쓸 부분을 골라 넣는 창 (I 시작 · O 끝)</summary>
    public sealed class SourceForm : ThemedForm
    {
        readonly Ed E; readonly Media M; readonly MiniPlayer V = new MiniPlayer(); readonly Bar B; readonly Timer _t = new Timer { Interval = 33 }; readonly Label _l; long _a, _b; protected override bool ShowWithoutActivation => DevShot.On; long Len => M.Kind == "image" ? En.TPS * 5 : M.Dur;
        sealed class Bar : Control { public Func<long> Len, Pos, A, Z; public Action<long> Go; public Action<bool, long> Mark; int _d; public Bar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; } int X(long t) => T.Dpi(10) + (int)((Width - T.Dpi(20)) * (t / (double)Math.Max(1, Len()))); long At(int x) => (long)(Math.Max(0, Math.Min(1, (x - T.Dpi(10)) / (double)Math.Max(1, Width - T.Dpi(20)))) * Len()); protected override void OnMouseDown(MouseEventArgs e) { _d = Math.Abs(e.X - X(A())) < T.Dpi(6) && e.Y < Height / 2 ? 1 : Math.Abs(e.X - X(Z())) < T.Dpi(6) && e.Y < Height / 2 ? 2 : 3; OnMouseMove(e); } protected override void OnMouseMove(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; if (_d == 3) Go(At(e.X)); else if (_d > 0) { Mark(_d == 1, At(e.X)); Go(At(e.X)); } Invalidate(); } protected override void OnMouseUp(MouseEventArgs e) => _d = 0; protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; var t = T.Cur; g.Clear(t.Window); int y = Height / 2, h = T.Dpi(8); using (var b = new SolidBrush(Kit.Mix(t.Window, t.Text, .14))) g.FillRectangle(b, X(0), y, X(Len()) - X(0), h); using (var b = new SolidBrush(Kit.Mix(t.Window, t.Accent, .75))) g.FillRectangle(b, X(A()), y, X(Z()) - X(A()), h); using (var b = new SolidBrush(t.Accent)) { foreach (int x in new[] { X(A()), X(Z()) }) g.FillRectangle(b, x - T.Dpi(2), y - T.Dpi(8), T.Dpi(4), h + T.Dpi(10)); } using (var b = new SolidBrush(t.Text)) g.FillRectangle(b, X(Pos()) - 1, y - T.Dpi(4), T.Dpi(2), h + T.Dpi(8)); } }
        public SourceForm(Ed e, Media m)
        {
            E = e; M = m; var t = T.Cur; Text = Names.Keep(m.Name); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true; StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(T.Dpi(820), T.Dpi(600)); var q = new Project { W = E.P.W, H = E.P.H, Fn = E.P.Fn, Fd = E.P.Fd }; q.Media.Add(m); q.Main.Clips.Add(new Clip { Id = q.NextId++, Type = m.Kind, Media = m.Id, Dur = Len }); V.Load(q.ToJson(true)); V.Vol(DevShot.On ? 0 : Prefs.Volume); _b = Len; long now = E.P.Cur.A; B = new Bar { Dock = DockStyle.Top, Height = T.Dpi(40), Len = () => Len, Pos = () => V.Pos, A = () => _a, Z = () => _b, Go = x => { V.Pause(); V.Seek(E.P.Snap(x)); }, Mark = Set };
            var ft = new Panel { Dock = DockStyle.Bottom, Height = T.Dpi(132), BackColor = t.Window }; var fl = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = t.Window, Padding = new Padding(T.Dpi(10), T.Dpi(2), 0, 0) }; void A_(string s, Action a, BtnKind k = BtnKind.Normal) { var b = new TButton(s, k) { Margin = new Padding(0, 0, T.Dpi(6), 0) }; b.Click += (x, y) => { a(); B.Invalidate(); V.Focus(); }; fl.Controls.Add(b); } A_("재생 · 멈춤", Tog); A_("시작 (I)", () => Set(true, V.Pos)); A_("끝 (O)", () => Set(false, V.Pos)); A_("끼워 넣기", () => Put(0), BtnKind.Primary); A_("덮어쓰기", () => Put(1)); A_("끝에 잇기", () => Put(2)); A_("위에 겹치기", () => Put(3)); _l = new Label { Dock = DockStyle.Bottom, Height = T.Dpi(30), TextAlign = ContentAlignment.MiddleLeft, ForeColor = t.SubText, BackColor = t.Window, Padding = new Padding(T.Dpi(12), 0, 0, 0) }; ft.Controls.Add(fl); ft.Controls.Add(B); ft.Controls.Add(_l); V.Dock = DockStyle.Fill; Controls.Add(V); Controls.Add(ft); V.BringToFront(); V.MouseDown += (s, a) => Tog(); _t.Tick += (s, a) => { B.Invalidate(); _l.Text = E.P.Tc(V.Pos) + "   ·   " + I18n.T("고른 길이") + " " + E.P.Tc(_b - _a) + (E.P.Cur.A >= 0 && E.P.Cur.B > E.P.Cur.A ? "   ·   " + I18n.F("타임라인에 표시한 {0} 에 맞춰 들어갑니다", E.P.Tc(E.P.Cur.B - E.P.Cur.A)) : ""); }; _t.Start(); FormClosed += (s, a) => _t.Dispose();
        }
        void Tog() { if (V.Playing) V.Pause(); else V.Play(); } public void Set(bool a, long t) { t = E.P.Snap(t); if (a) { _a = Math.Max(0, Math.Min(t, Len - E.P.Frame)); if (_b <= _a) _b = Len; } else { _b = Math.Min(Len, Math.Max(t, E.P.Frame)); if (_a >= _b) _a = 0; } B?.Invalidate(); } public void Put(int m) { V.Pause(); E.PutSource(M, _a, _b, m); E.Say(I18n.T("타임라인에 넣었습니다.")); }
        public void TestKey(Keys k) { var m = new Message(); ProcessCmdKey(ref m, k); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { switch (k) { case Keys.Space: Tog(); return true; case Keys.I: Set(true, V.Pos); return true; case Keys.O: Set(false, V.Pos); return true; case Keys.Left: V.Pause(); V.Seek(Math.Max(0, V.Pos - E.P.Frame)); return true; case Keys.Right: V.Pause(); V.Seek(V.Pos + E.P.Frame); return true; case Keys.Oemcomma: case Keys.Enter: Put(0); return true; case Keys.OemPeriod: Put(1); return true; case Keys.Escape: Close(); return true; } return base.ProcessCmdKey(ref m, k); }
    }
    /// <summary>멀티캠 창: 모든 카메라를 한꺼번에 보고 눌러서 바꾼다</summary>
    public sealed class MultiForm : ThemedForm
    {
        readonly Ed E; readonly MiniPlayer V = new MiniPlayer(); readonly Timer _t = new Timer { Interval = 40 }; long _st = -1, _at = -1; bool _pl; public static MultiForm Open_; protected override bool ShowWithoutActivation => true;
        public MultiForm(Ed e, Form owner) { E = e; Owner = owner; Text = I18n.T("멀티캠 — 숫자 키나 화면을 눌러 카메라를 바꿉니다"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; ClientSize = new Size(T.Dpi(560), T.Dpi(350)); StartPosition = FormStartPosition.Manual; Location = new Point(owner.Left + T.Dpi(20), owner.Top + T.Dpi(70)); V.Dock = DockStyle.Fill; V.Cursor = Cursors.Hand; V.Vol(0); Controls.Add(V); V.MouseDown += (s, a) => Hit(a.Location); _t.Tick += (s, a) => Up(); _t.Start(); FormClosed += (s, a) => { _t.Dispose(); Open_ = null; }; Open_ = this; }
        /// <summary>누른 자리의 카메라 번호 (0부터)</summary>
        public int CamAt(Point p) { var c = E.MultiAt(E.Now) ?? E.MultiAt(Math.Max(0, E.Now - E.P.Frame)); if (c == null) return -1; int n = E.P.SeqOf(c).Cams.Count, k = 1; while (k * k < n) k++; double s = Math.Min(V.Width / (double)E.P.W, V.Height / (double)E.P.H), w = E.P.W * s, h = E.P.H * s, x = (p.X - (V.Width - w) / 2) / w, y = (p.Y - (V.Height - h) / 2) / h; if (x < 0 || y < 0 || x >= 1 || y >= 1) return -1; int i = (int)(y * k) * k + (int)(x * k); return i < n ? i : -1; } void Hit(Point p) { int i = CamAt(p); if (i >= 0) E.SetAngle(i); }
        void Up() { if (V.H == IntPtr.Zero) return; if (_st != E.Stamp) { _st = E.Stamp; var q = Project.FromJson(E.P.ToJson()); q.Folder = E.P.Folder; q.Tracks.RemoveAll(t => t != q.Main); foreach (var c in q.Main.Clips) if (q.SeqOf(c)?.Multi == true) { c.AAngle = c.Angle; c.Angle = -2; c.Fx.Clear(); c.TIn = c.TOut = ""; c.Scale = new P(1); c.X = new P(0); c.Y = new P(0); c.Mute = true; } V.Load(q.ToJson(true)); _at = -1; } if (E.Playing) { if (!_pl) { _pl = true; V.Seek(E.Now); V.Play(E.Rate); } else if (Math.Abs(V.Pos - E.Now) > En.TPS / 6) V.Seek(E.Now); } else { if (_pl) { _pl = false; V.Pause(); _at = -1; } if (_at != E.Now) { _at = E.Now; V.Seek(Math.Min(E.Now, Math.Max(0, E.P.Dur - E.P.Frame))); } } }
    }
    public sealed partial class TimelineView
    {
        public Action SeqMenu; Rectangle SeqR => new Rectangle(T.Dpi(4), T.Dpi(2), HeadW - T.Dpi(12), RulerH - T.Dpi(5));
        void PaintSeq(Graphics g) { var t = T.Cur; using (var p = Theme.RoundRect(SeqR, T.Dpi(6))) using (var b = new SolidBrush(Kit.Mix(BackColor, P_().Count > 1 ? t.Accent : t.Text, .13))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, p); g.SmoothingMode = SmoothingMode.None; } TextRenderer.DrawText(g, E.SeqName(E.P.Cur) + " ▾", t.Small, SeqR, t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); } List<Seq> P_() => E.P.Seqs;
        void PaintMarks(Graphics g) { var q = E.P.Cur; if (q.A < 0 && q.B < 0) return; int a = X(q.A >= 0 ? q.A : 0), b = X(q.B >= 0 ? q.B : E.P.Dur); using (var br = new SolidBrush(Color.FromArgb(60, T.Cur.Accent))) g.FillRectangle(br, a, 0, Math.Max(1, b - a), RulerH); using (var p = new Pen(T.Cur.Accent, T.Dpi(2))) { if (q.A >= 0) { g.DrawLine(p, a, T.Dpi(2), a, RulerH - 1); g.DrawLine(p, a, T.Dpi(3), a + T.Dpi(6), T.Dpi(3)); } if (q.B >= 0) { g.DrawLine(p, b, T.Dpi(2), b, RulerH - 1); g.DrawLine(p, b - T.Dpi(6), T.Dpi(3), b, T.Dpi(3)); } } }
    }
    public sealed partial class MainForm
    {
        void SeqMenu()
        {
            var m = Menu_(); foreach (var q in E.P.Seqs) { var x = q; var it = new ToolStripMenuItem((x == E.P.Cur ? "● " : "    ") + Names.Keep(E.SeqName(x)) + "   " + MediaList.Dur(x.Dur)); it.Click += (s, e) => E.OpenSeq(x.Id); m.Items.Add(it); } m.Items.Add(new ToolStripSeparator()); Add(m, "새 타임라인", E.AddSeq); Add(m, "이 타임라인 복제", E.CopySeq); Add(m, "이름 바꾸기…", () => { string s = Dialogs.Input(this, "타임라인 이름", E.SeqName(E.P.Cur)); if (s != null) E.Do("타임라인 이름", () => E.P.Cur.Name = s.Trim()); }); Add(m, "지우기", () => E.DropSeq(), null, E.P.Seqs.Count > 1); if (E.P.Seqs.Count > 1) { m.Items.Add(new ToolStripSeparator()); foreach (var q in E.P.Seqs.Where(q => q != E.P.Cur && q.Dur > 0 && !E.P.Contains(q, E.P.Cur.Id))) { var x = q; var it = new ToolStripMenuItem(I18n.F("지금 선에 넣기: {0}", E.SeqName(x))); it.Click += (s, e) => E.InsertSeq(x); m.Items.Add(it); } } m.Show(_tl, new Point(T.Dpi(4), T.Dpi(26)));
        }
        public void OpenSource(Media m) { E.Pause(); using (var f = new SourceForm(E, m)) f.ShowDialog(this); }
        void MultiView() { if (MultiForm.Open_ != null) { MultiForm.Open_.Close(); return; } if (E.MultiAt(E.Now) == null && !E.P.Main.Clips.Any(c => E.P.SeqOf(c)?.Multi == true)) { Note(I18n.T("먼저 '멀티캠 만들기' 로 카메라들을 묶어 주세요.")); return; } new MultiForm(E, this).Show(); }
        bool CamKey(Keys k) { int n = k >= Keys.D1 && k <= Keys.D9 ? k - Keys.D1 : k >= Keys.NumPad1 && k <= Keys.NumPad9 ? k - Keys.NumPad1 : -1; return n >= 0 && E.Edition != Edition.Cuts && E.SetAngle(n); }
        void SeqTools(ToolStripMenuItem p, Action<ToolStripMenuItem, string, Action, string, bool> A) { bool any = E.P.Dur > 0; int n = E.Sel.Count; p.DropDownItems.Add(new ToolStripSeparator()); A(p, "자리 옮기기 한 프레임 앞으로 (슬라이드)", () => NeedClip(c => E.Slide(c, -E.P.Frame)), "Ctrl+Alt+,", any); A(p, "자리 옮기기 한 프레임 뒤로 (슬라이드)", () => NeedClip(c => E.Slide(c, E.P.Frame)), "Ctrl+Alt+.", any); A(p, "빈자리 남기고 지우기", E.Lift, "Shift+Delete", n > 0); A(p, "표시한 구간 지우고 당기기 (I–O)", () => E.RangeDelete(true), null, E.Range(out _, out _)); A(p, "표시한 구간 비우기 (I–O)", () => E.RangeDelete(false), null, E.Range(out _, out _)); A(p, "시작 · 끝 표시 지우기", E.MarkClear, "Shift+X", E.P.Cur.A >= 0 || E.P.Cur.B >= 0); p.DropDownItems.Add(new ToolStripSeparator()); A(p, "하나로 묶기 (중첩)", () => E.Nest(), "Ctrl+Shift+N", n > 0); A(p, "묶음 펼치기", () => NeedClip(c => E.Unnest(c)), null, E.One?.Type == "seq"); A(p, "멀티캠 만들기", () => { if (E.MakeMulti() != null) MultiView(); }, null, n > 1); A(p, "멀티캠 창", MultiView, "F8", any); A(p, "테이크로 모으기", () => { int k = E.StackTakes(); if (k > 0) Note(I18n.F("테이크 {0}개를 담았습니다. Shift+T 로 바꿔 보세요.", k)); }, null, n > 1); A(p, "다음 테이크", () => NeedClip(c => E.NextTake(c)), "Shift+T", any); }
        partial void SeqKeys(string id, ref bool done) { done = true; switch (id) { case "in": E.MarkIn(); break; case "out": E.MarkOut(); break; case "marks0": E.MarkClear(); break; case "slidel": NeedClip(c => E.Slide(c, -E.P.Frame)); break; case "slider": NeedClip(c => E.Slide(c, E.P.Frame)); break; case "lift": E.Lift(); break; case "nest": E.Nest(); break; case "multi": MultiView(); break; case "take": NeedClip(c => E.NextTake(c)); break; default: done = false; break; } }
    }
}
