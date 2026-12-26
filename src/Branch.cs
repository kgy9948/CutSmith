// 갈래: 지금 타임라인을 그대로 둔 채 다른 컷을 시험한다. 두 갈래의 다른 곳만 찾아 목록으로 보여 주고, 같은 장면끼리 화면을 나눠 견주며, 마음에 드는 부분만 가져온다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>두 갈래가 다른 곳 하나: 이쪽의 [A0, A1) 과 저쪽의 [B0, B1)</summary>
    public sealed class Hunk { public long A0, A1, B0, B1; }
    public sealed partial class Ed
    {
        // ── 갈래 ──
        int RootOf(Seq q) => q.Of > 0 && P.Seqs.Any(x => x.Id == q.Of) ? q.Of : q.Id;
        /// <summary>같은 타임라인에서 갈라진 것들 (처음 것이 맨 앞)</summary>
        public List<Seq> Family(Seq q) { int r = RootOf(q); return P.Seqs.Where(x => x.Id == r).Concat(P.Seqs.Where(x => x.Of == r && x.Id != r)).ToList(); }
        public string BranchName(Seq q) { var f = Family(q); return f.Count > 1 && q.Name == "" ? I18n.F("갈래 {0}", (char)('A' + Math.Min(25, f.IndexOf(q)))) : SeqName(q); }
        /// <summary>지금 타임라인을 베껴 새 갈래를 만들고 그리로 간다. 원래 것은 그대로 남는다</summary>
        public Seq NewBranch()
        {
            Pause(); var o = P.Cur; long now = _now; Seq q = null; Do("새 갈래", () => { q = CopyOf(o); q.Of = RootOf(o); q.Name = I18n.F("갈래 {0}", (char)('A' + Math.Min(25, Family(o).Count))); q.Now = now; if (o.Name == "" && Family(o).Count == 1) o.Name = I18n.F("갈래 {0}", 'A'); P.Seqs.Add(q); }); OpenSeq(q.Id); return P.Cur;
        }
        Seq CopyOf(Seq o) { var q = new Seq { Id = NewSeqId(), Multi = o.Multi, A = o.A, B = o.B }; foreach (var t in o.Tracks) { var n = Track.Read(MiniJson.Parse(One_(t))); n.Id = P.NextId++; foreach (var c in n.Clips) c.Id = P.NextId++; q.Tracks.Add(n); } foreach (var m in o.Markers) q.Markers.Add(new Marker { T = m.T, Name = m.Name }); return q; }

        // ── 견주기 ──
        sealed class Atom { public long A, D; public string Key; }
        static string SrcKey(Clip c) => c.Timed ? (c.Type == "seq" ? "s" + c.Seq : "m" + c.Media) : null;
        /// <summary>본편을 두 갈래의 자른 자리마다 잘게 나눈다. 같은 장면이 같은 꾸밈으로 있으면 조각의 이름표가 같다</summary>
        List<Atom> Atoms(Seq q, Dictionary<string, SortedSet<long>> cuts)
        {
            var r = new List<Atom>(); var over = q.Tracks.Where(t => t.Video && !t.Hide && t != q.Main).ToList(); foreach (var c in q.Main.Clips)
            {
                var at = new List<long> { 0 }; string k = SrcKey(c); if (k != null) foreach (long s in cuts[k].GetViewBetween(c.In + 1, Math.Max(c.In + 1, c.In + c.SrcLen - 1))) { long d = P.Snap((long)Math.Round((c.Rev ? c.In + c.SrcLen - s : s - c.In) / c.Speed)); if (d >= P.Frame && d <= c.Dur - P.Frame) at.Add(d); } at = at.Distinct().OrderBy(x => x).ToList(); at.Add(c.Dur);
                for (int i = 0; i + 1 < at.Count; i++) { long a = c.Start + at[i], b = c.Start + at[i + 1]; var s = new StringBuilder("["); Piece(c, a, b).Write(s, P, false); foreach (var t in over) foreach (var o in t.Over(a, b)) { s.Append('|'); Piece(o, a, b).Write(s, P, false); } r.Add(new Atom { A = a, D = b - a, Key = s.ToString() }); }
            }
            long e = q.Main.End, z = EndOf(q); if (z > e) { var s = new StringBuilder("+"); foreach (var t in over) foreach (var o in t.Over(e, z)) { s.Append('|'); Piece(o, e, z).Write(s, P, false); } r.Add(new Atom { A = e, D = z - e, Key = s.ToString() }); } return r;
        }
        /// <summary>본편이 끝난 뒤에도 남아 있는 겹친 화면 · 자막까지의 길이</summary>
        static long EndOf(Seq q) => q.Tracks.Where(t => t.Video && !t.Hide).Select(t => t.End).DefaultIfEmpty(0).Max();
        /// <summary>클립에서 [a, b) 에 드는 부분만. 이름 · 번호 · 묶음처럼 화면과 상관없는 것은 비운다</summary>
        Clip Piece(Clip c, long a, long b)
        {
            var k = c.Copy(0); long h = Math.Max(0, a - c.Start), e = Math.Max(0, c.End - b); if (h > 0) { k.MIn = 0; k.CutHead(h); k.TIn = ""; k.TInDur = 0; if (k.VIn > 0) k.VIn = Math.Max(0, k.VIn - h); if (k.AIn > 0) k.AIn = Math.Max(0, k.AIn - h); } if (e > 0) { k.MOut = 0; k.CutTail(e); k.TOut = ""; k.TOutDur = 0; k.VOut = k.AOut = 0; } k.Start = Math.Max(0, c.Start - a); k.In = k.Timed ? (k.In + En.TPS / 400) / (En.TPS / 200) : 0; k.Name = ""; k.Group = k.Tint = 0; k.Takes = null; if (k.Mute) { k.Vol = new P(1); } foreach (var p in k.Params) if (p.Animated && p.K.All(x => Math.Abs(x.V - p.K[0].V) < 1e-9)) { p.V = p.K[0].V; p.K = null; } return k;
        }
        /// <summary>두 타임라인이 다른 곳들. 같은 장면을 짝지은 표(pairs)도 함께: 이쪽 시작 · 저쪽 시작 · 길이</summary>
        public List<Hunk> Diff(Seq mine, Seq other, out List<long[]> pairs)
        {
            // 겹친 화면이 시작하고 끝나는 곳도 나누는 자리로 삼는다
            var cuts = new Dictionary<string, SortedSet<long>>(); foreach (var q in new[] { mine, other }) { void Add(Clip c, params long[] at) { string k = SrcKey(c); if (k == null) return; if (!cuts.TryGetValue(k, out var s)) cuts[k] = s = new SortedSet<long>(); foreach (long x in at) s.Add(x); } foreach (var c in q.Main.Clips) Add(c, c.In, c.In + c.SrcLen); foreach (var o in q.Tracks.Where(t => t.Video && !t.Hide && t != q.Main).SelectMany(t => t.Clips)) foreach (long t in new[] { o.Start, o.End }) { var c = q.Main.At(t); if (c != null && c.Timed) { long d = (long)Math.Round((t - c.Start) * c.Speed); Add(c, c.Rev ? c.In + c.SrcLen - d : c.In + d); } } } var a = Atoms(mine, cuts); var b = Atoms(other, cuts); int n = a.Count, m = b.Count, p = 0, e = 0; while (p < n && p < m && a[p].Key == b[p].Key) p++; while (e < n - p && e < m - p && a[n - 1 - e].Key == b[m - 1 - e].Key) e++;
            var ps = new List<long[]>(); for (int i = 0; i < p; i++) ps.Add(new[] { a[i].A, b[i].A, a[i].D }); int N = n - p - e, M = m - p - e; if ((long)N * M <= 25000000 && N > 0 && M > 0) { var L = new int[N + 1, M + 1]; for (int i = N - 1; i >= 0; i--) for (int j = M - 1; j >= 0; j--) L[i, j] = a[p + i].Key == b[p + j].Key ? L[i + 1, j + 1] + 1 : Math.Max(L[i + 1, j], L[i, j + 1]); for (int i = 0, j = 0; i < N && j < M;) if (a[p + i].Key == b[p + j].Key) { ps.Add(new[] { a[p + i].A, b[p + j].A, a[p + i].D }); i++; j++; } else if (L[i + 1, j] >= L[i, j + 1]) i++; else j++; }
            for (int i = e; i > 0; i--) ps.Add(new[] { a[n - i].A, b[m - i].A, a[n - i].D }); var r = new List<Hunk>(); long x = 0, y = 0; foreach (var q in ps.Concat(new[] { new[] { EndOf(mine), EndOf(other), 0L } })) { if (q[0] > x || q[1] > y) r.Add(new Hunk { A0 = x, A1 = q[0], B0 = y, B1 = q[1] }); x = q[0] + q[2]; y = q[1] + q[2]; } pairs = ps; return r;
        }
        sealed class Span { public long A, B, D; public double R = 1; }   // 이쪽 [A, A+D) 가 저쪽 B 부터 R 배로 흐르는 부분과 같은 장면
        /// <summary>같은 장면끼리 짝지은 표. 다르게 다듬은 곳도 원본의 같은 순간끼리 맞추고, 겹치는 원본이 없으면 앞에서부터 나란히 놓는다</summary>
        List<Span> Spans(Seq mine, Seq other)
        {
            var hs = Diff(mine, other, out var ps); var r = ps.Select(x => new Span { A = x[0], B = x[1], D = x[2] }).ToList(); foreach (var h in hs)
            {
                bool any = false; long done = h.A0; foreach (var c in mine.Main.Over(h.A0, h.A1).ToList()) foreach (var d in other.Main.Over(h.B0, h.B1))
                    {
                        string k = SrcKey(c); if (k == null || k != SrcKey(d) || c.Rev != d.Rev) continue; void Win(Clip x, long t0, long t1, out double lo, out double hi) { double u = (Math.Max(t0, x.Start) - x.Start) * x.Speed, v = (Math.Min(t1, x.End) - x.Start) * x.Speed; if (x.Rev) { lo = x.In + x.SrcLen - v; hi = x.In + x.SrcLen - u; } else { lo = x.In + u; hi = x.In + v; } } Win(c, h.A0, h.A1, out double a0, out double a1); Win(d, h.B0, h.B1, out double b0, out double b1); double s0 = Math.Max(a0, b0), s1 = Math.Min(a1, b1); if (s1 - s0 < P.Frame * c.Speed) continue;
                        long Pos(Clip x) => P.Snap(x.Start + (long)Math.Round((x.Rev ? x.In + x.SrcLen - s1 : s0 - x.In) / x.Speed)); long at = Pos(c), len = P.Snap((long)((s1 - s0) / c.Speed)); if (at < done) { continue; } r.Add(new Span { A = at, B = Pos(d), D = len, R = c.Speed / d.Speed }); done = at + len; any = true;
                    }
                if (!any && h.A1 > h.A0 && h.B1 > h.B0) r.Add(new Span { A = h.A0, B = h.B0, D = Math.Min(h.A1 - h.A0, h.B1 - h.B0) });
            }
            r = r.OrderBy(x => x.A).ToList(); for (int i = 1; i < r.Count; i++) if (r[i].R == 1 && r[i - 1].R == 1 && r[i].A == r[i - 1].A + r[i - 1].D && r[i].B == r[i - 1].B + r[i - 1].D) { r[i - 1].D += r[i].D; r.RemoveAt(i--); } return r;
        }
        /// <summary>이쪽 시각에 해당하는 저쪽 시각</summary>
        long Across(Seq mine, Seq other, long t) { var s = Spans(mine, other); var q = s.LastOrDefault(x => x.A <= t); if (q == null) return s.Count > 0 ? s[0].B : 0; return Math.Min(q.B + (long)((Math.Min(t, q.A + q.D) - q.A) * q.R), other.Dur); }
        /// <summary>다른 갈래의 한 부분을 지금 갈래의 같은 자리에 가져온다. 겹친 화면과 자막도 함께 온다</summary>
        public bool TakePart(Seq other, Hunk h)
        {
            Pause(); if (P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀어 주세요.")); return false; } long at = h.A0; Do("다른 갈래에서 가져오기", () =>
            {
                foreach (var t in Others.Where(t => t.Video).ToList()) { SplitSoft(t, h.A0); SplitSoft(t, h.A1); if (h.A1 > h.A0) t.Clips.RemoveAll(c => c.Start >= h.A0 && c.End <= h.A1); } SplitAt(P.Main, h.A0); CutMain(h.A0, h.A1); var main = new List<Clip>(); var side = new List<KeyValuePair<Track, Clip>>();
                foreach (var t in other.Tracks.Where(t => t.Video)) foreach (var c in t.Over(h.B0, h.B1)) { var k = c.Copy(P.NextId++); bool head = k.Start < h.B0, tail = k.End > h.B1; if (head) { k.CutHead(h.B0 - k.Start); k.TIn = ""; k.TInDur = 0; k.VIn = k.AIn = 0; } if (tail) { k.CutTail(k.End - h.B1); k.TOut = ""; k.TOutDur = 0; k.VOut = k.AOut = 0; } if (t == other.Main) main.Add(k); else side.Add(new KeyValuePair<Track, Clip>(t, k)); }
                if (main.Count > 0) { int i = P.Main.Clips.Count(c => c.Start < at); if (i == P.Main.Clips.Count) ShiftIn(at, main.Sum(c => c.Dur)); InsertMain(main, i); } foreach (var x in side) PutFree(x.Value, at + x.Value.Start - h.B0, null, x.Key.Role); foreach (var t in P.Tracks) Glue(t, at, at + h.B1 - h.B0); DropEmpty();
            }); Seek(at); return true;
        }
        /// <summary>가져온 자리 앞뒤에서 원래 하나였던 클립을 다시 잇는다</summary>
        void Glue(Track t, long a, long b) { for (int i = 0; i + 1 < t.Clips.Count; i++) { var x = t.Clips[i]; var y = t.Clips[i + 1]; if (Math.Abs(x.End - a) > P.Frame / 2 && Math.Abs(x.End - b) > P.Frame / 2 || !Through(x, y)) continue; x.Dur += y.Dur; x.AOut = y.AOut; x.VOut = y.VOut; x.TOut = y.TOut; x.TOutDur = y.TOutDur; t.Clips.RemoveAt(i + 1); i--; } }
        /// <summary>같은 장면을 보고 있는 채로 다른 갈래로 옮겨 간다</summary>
        public bool Hop(Seq to = null) { var f = Family(P.Cur); if (f.Count < 2) { Say(I18n.T("아직 갈래가 없습니다. 갈래 창에서 새 갈래를 만들어 보세요.")); return false; } bool play = Playing; Pause(); if (to == null) to = f[(f.IndexOf(P.Cur) + 1) % f.Count]; if (to == P.Cur) return false; long t = Across(P.Cur, to, Math.Min(_now, Math.Max(0, P.Dur - P.Frame))); int side = ViewSeq == to.Id ? P.Cur.Id : 0; if (ViewSeq > 0) ViewSeq = side; OpenSeq(to.Id); Seek(Math.Min(t, Math.Max(0, P.Dur - P.Frame))); if (play) Play(); return true; }
        /// <summary>미리보기 왼쪽 절반에 겹쳐 볼 다른 갈래 (0 = 안 봄). 결과물에는 들어가지 않는다</summary>
        public int ViewSeq; public void SetViewSeq(int id) { ViewSeq = id; Push(); }
        Track SideBySide() { var o = P.Seqs.FirstOrDefault(q => q.Id == ViewSeq); if (o == null || o == P.Cur || P.Contains(o, P.Cur.Id)) return null; var t = new Track { Id = -79 }; long id = -1000; foreach (var x in Spans(P.Cur, o)) t.Clips.Add(new Clip { Id = id--, Type = "seq", Seq = o.Id, Start = x.A, In = x.B, Dur = x.D, Speed = x.R, Mute = true, Mask = new MaskS { Type = 3, Feather = new P(0) } }); return t; }
    }

    /// <summary>갈래 창: 갈래를 오가고, 다른 곳을 보고, 가져온다</summary>
    public sealed class BranchForm : ThemedForm
    {
        public static BranchForm Open_; protected override bool ShowWithoutActivation => DevShot.On; readonly Ed E; readonly FlowLayoutPanel _top; readonly HunkList _l; readonly TCheck _split; readonly Label _s; public int Other; long _st = -1; int _cur = -1; bool _busy;
        public BranchForm(Ed e, Form owner)
        {
            E = e; Owner = owner; Open_ = this; var t = T.Cur; Text = I18n.T("갈래"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true; ClientSize = new Size(T.Dpi(470), T.Dpi(440)); MinimumSize = new Size(T.Dpi(380), T.Dpi(260)); StartPosition = FormStartPosition.Manual; Location = new Point(owner.Left + T.Dpi(20), owner.Top + T.Dpi(70));
            _top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = t.Window, Padding = new Padding(T.Dpi(10), T.Dpi(6), T.Dpi(6), T.Dpi(2)) }; _split = new TCheck("화면을 나눠 견주기 (왼쪽이 다른 갈래)") { Dock = DockStyle.Fill }; _split.CheckedChanged += (s, a) => { if (!_busy) E.SetViewSeq(_split.Checked ? Other : 0); }; var mid = new Panel { Dock = DockStyle.Top, Height = T.Fh(34), BackColor = t.Window, Padding = new Padding(T.Dpi(12), T.Dpi(2), T.Dpi(8), 0) }; mid.Controls.Add(_split); _s = new Label { Dock = DockStyle.Bottom, Height = T.Fh(42), ForeColor = t.SubText, BackColor = t.Window, Padding = new Padding(T.Dpi(12), T.Dpi(2), T.Dpi(8), 0), Font = t.Small }; _l = new HunkList(E) { Take = h => { var o = Oth(); if (o != null && E.TakePart(o, h)) E.Say(I18n.T("가져왔습니다. 되돌리기로 원래대로 돌아갑니다.")); } };
            Controls.Add(_l); Controls.Add(mid); Controls.Add(_top); Controls.Add(_s); _l.BringToFront(); E.Changed += Up; E.SeqChanged += Up; FormClosed += (s, a) => { E.Changed -= Up; E.SeqChanged -= Up; Open_ = null; if (E.ViewSeq > 0) E.SetViewSeq(0); }; Up();
        }
        Seq Oth() => E.P.Seqs.FirstOrDefault(q => q.Id == Other); public HunkList L => _l; public void Split(bool on) => _split.Checked = on;
        void Up()
        {
            if (IsDisposed || _st == E.Stamp && _cur == E.P.Cur.Id) return; _st = E.Stamp; _cur = E.P.Cur.Id; var f = E.Family(E.P.Cur); if (f.All(q => q.Id != Other) || Other == E.P.Cur.Id) Other = f.FirstOrDefault(q => q != E.P.Cur)?.Id ?? 0; _busy = true; _top.SuspendLayout(); foreach (Control c in _top.Controls.Cast<Control>().ToArray()) { _top.Controls.Remove(c); c.Dispose(); }
            void B(string s, Action a, BtnKind k) { var b = new TButton(s, k) { Margin = new Padding(0, 0, T.Dpi(6), T.Dpi(6)) }; b.Click += (x, y) => BeginInvoke(a); _top.Controls.Add(b); } B("새 갈래", () => { E.NewBranch(); E.Say(I18n.T("지금 편집을 베껴 새 갈래를 만들었습니다. 마음껏 바꿔 보세요. 원래 것은 그대로 있습니다.")); }, BtnKind.Normal); if (f.Count > 1) foreach (var q in f) { var x = q; B(Names.Keep((q == E.P.Cur ? "● " : "") + E.BranchName(q)), () => { if (x != E.P.Cur) E.Hop(x); }, q == E.P.Cur ? BtnKind.Primary : BtnKind.Normal); } _top.ResumeLayout(true);
            _split.Enabled = Other > 0; if (E.ViewSeq > 0 && E.ViewSeq != Other) E.SetViewSeq(_split.Checked ? Other : 0); _split.Checked = E.ViewSeq > 0; _busy = false; var o = Oth(); var hs = o == null ? new List<Hunk>() : E.Diff(E.P.Cur, o, out _); _l.Set(o, hs, f.Count > 1);
            double d = o == null ? 0 : (E.P.Cur.Main.End - o.Main.End) / (double)En.TPS; _s.Text = o == null ? "" : I18n.F("'{0}' 과 다른 곳 {1}군데 · 길이 차이 {2}초", Names.Keep(E.BranchName(o)), hs.Count, (d > 0 ? "+" : "") + d.ToString("0.0")) + "\n" + I18n.T("본편과 겹친 화면 · 자막을 견줍니다. 소리 트랙만 다른 것은 나오지 않습니다.");
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { k = Keymap.Real(ref m, k); if (k == Keys.Escape || Keymap.Is("branch", k)) { Close(); return true; } if (Keymap.Is("undo", k)) { E.Undo(); return true; } if (Keymap.Is("redo", k)) { E.Redo(); return true; } if (Keymap.Is("hop", k)) { E.Hop(); return true; } if (Keymap.Is("play", k)) { E.Toggle(); return true; } return base.ProcessCmdKey(ref m, k); }
    }
    public sealed class HunkList : Control
    {
        readonly Ed E; Seq _o; List<Hunk> _h = new List<Hunk>(); int _sy, _hot = -1; bool _any; public Action<Hunk> Take; public List<Hunk> Items => _h;
        public HunkList(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = T.Cur.Window; Font = T.Cur.Font; Dock = DockStyle.Fill; Cache.Updated += Bg; } protected override void Dispose(bool d) { Cache.Updated -= Bg; base.Dispose(d); } void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Invalidate)); } catch { } }
        public void Set(Seq o, List<Hunk> h, bool any) { _o = o; _h = h; _any = any; Clamp(); Invalidate(); } int RowH => T.Fh(64); void Clamp() => _sy = Math.Max(0, Math.Min(_sy, _h.Count * RowH - Height)); public Rectangle Row(int i) => new Rectangle(T.Dpi(8), i * RowH - _sy, Width - T.Dpi(16), RowH - T.Dpi(4)); public Rectangle Btn(int i) { var r = Row(i); int w = T.Dpi(82); return new Rectangle(r.Right - w - T.Dpi(8), r.Y + (r.Height - T.Fh(28)) / 2, w, T.Fh(28)); } int At(Point p) => Enumerable.Range(0, _h.Count).FirstOrDefault(i => Row(i).Contains(p), -1);
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != _hot) { _hot = h; Invalidate(); } Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; } protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); } protected override void OnMouseWheel(MouseEventArgs e) { _sy -= e.Delta / 2; Clamp(); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { int i = At(e.Location); if (i < 0 || e.Button != MouseButtons.Left) return; if (Btn(i).Contains(e.Location)) { Take?.Invoke(_h[i]); return; } E.Pause(); E.Seek(_h[i].A0); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; if (_h.Count == 0) { TextRenderer.DrawText(g, I18n.T(_any ? "두 갈래가 똑같습니다." : "'새 갈래' 를 누르면 지금 편집을 베낀 타임라인이 하나 더 생깁니다.\n거기서 다르게 잘라 보고, 다른 곳만 골라 서로 가져올 수 있습니다."), t.Font, new Rectangle(T.Dpi(16), T.Dpi(18), Width - T.Dpi(32), Height), t.SubText, TextFormatFlags.WordBreak); return; }
            for (int i = 0; i < _h.Count; i++)
            {
                var r = Row(i); if (r.Bottom < 0 || r.Y > Height) continue; var h = _h[i]; if (i == _hot) using (var p = Theme.RoundRect(r, T.Dpi(8))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); int th = r.Height - T.Dpi(14), tw = th * 16 / 9; Pic(g, E.P.Cur, h.A0, h.A1, new Rectangle(r.X + T.Dpi(6), r.Y + T.Dpi(7), tw, th)); Pic(g, _o, h.B0, h.B1, new Rectangle(r.X + T.Dpi(12) + tw, r.Y + T.Dpi(7), tw, th)); int x = r.X + T.Dpi(22) + tw * 2, w = Btn(i).X - x - T.Dpi(6); string S(long d) => (d / (double)En.TPS).ToString("0.0"); long a = h.A1 - h.A0, q = h.B1 - h.B0;
                TextRenderer.DrawText(g, E.P.Tc(h.A0), t.Bold, new Rectangle(x, r.Y + T.Dpi(8), w, T.Fh(18)), t.Text, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis); TextRenderer.DrawText(g, a == 0 ? I18n.F("저쪽에만 {0}초", S(q)) : q == 0 ? I18n.F("이쪽에만 {0}초", S(a)) : I18n.F("{0}초 ↔ {1}초", S(a), S(q)), t.Small, new Rectangle(x, r.Y + T.Dpi(8) + T.Fh(20), w, T.Fh(18)), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                var bt = Btn(i); using (var p = Theme.RoundRect(bt, T.Dpi(7))) { using (var b = new SolidBrush(Kit.Mix(BackColor, t.Accent, .18))) g.FillPath(b, p); } TextRenderer.DrawText(g, I18n.En ? "Take" : "가져오기", t.Font, bt, t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
        void Pic(Graphics g, Seq q, long a, long b, Rectangle r) { var t = T.Cur; using (var p = Theme.RoundRect(r, T.Dpi(4))) { using (var br = new SolidBrush(Kit.Mix(t.Surface, Color.Black, .4))) g.FillPath(br, p); if (b <= a || q == null) { TextRenderer.DrawText(g, "—", t.Font, r, t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; } var c = q.Main.At(a); var m = c == null ? null : E.P.MediaOf(c); var bm = m == null || m.Missing ? null : Cache.Thumb(m, c.Type == "image" ? 0 : Ed.SrcAt(c, a), r.Height); if (bm == null) return; var st = g.Save(); g.SetClip(p); double k = Math.Max(r.Width / (double)bm.Width, r.Height / (double)bm.Height); int w = (int)(bm.Width * k), h = (int)(bm.Height * k); g.DrawImage(bm, new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h)); g.Restore(st); } }
    }
    static class Pick_ { public static int FirstOrDefault(this IEnumerable<int> l, Func<int, bool> f, int none) { foreach (int i in l) if (f(i)) return i; return none; } }
    public sealed partial class MainForm { void Branches() { if (BranchForm.Open_ != null) { BranchForm.Open_.Close(); return; } if (E.P.Dur == 0) { Note(I18n.T("먼저 영상이나 소리를 타임라인에 넣어 주세요.")); return; } new BranchForm(E, this).Show(); } }
}
