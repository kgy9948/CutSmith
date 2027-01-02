// 타임라인: 가운데 '지금' 선 밑으로 필름이 지나간다 (설정에서 움직이는 선으로 바꿀 수 있음). 맨 아래는 전체를 한눈에 보는 필름 지도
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
    public sealed partial class TimelineView : Control
    {
        readonly Ed E; double _pps = 60; long _view; bool _hold;   // _view = 화면 가운데의 시간, _hold = 끄는 동안 따라가지 않음
        public Func<Clip, ContextMenuStrip> ClipMenu; public Action ZoomChanged; int _scrollY;
        enum Hit { None, Ruler, Empty, Clip, Head, Tail, Blade, Map, TrackHead, FadeIn, FadeOut, RowEdge, VBar }
        sealed class Row { public Track T; public int Y, H; }
        readonly List<Row> _rows = new List<Row>(); Hit _hot; Clip _hotClip; Hit _drag; Clip _dClip; Point _d0; long _t0; bool _moved, _multi; int _drop = -1; bool _placeMain; long _dropT; Track _dropTrack; bool _dropNew; string _snap; long _trimD; int _sx;
        public TimelineView(Ed e)
        {
            E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Font = T.Cur.Font; BackColor = T.Cur.Window; AllowDrop = true; _view = e.Now; _pps = Kit.GetNum("zoom", 60);
            E.Changed += OnEd; E.SelChanged += OnEd; E.NowChanged += OnNow; Cache.Updated += OnCache;
        }
        protected override void Dispose(bool d) { E.Changed -= OnEd; E.SelChanged -= OnEd; E.NowChanged -= OnNow; Cache.Updated -= OnCache; base.Dispose(d); }
        void OnEd() { if (!IsDisposed) Invalidate(); }
        void OnNow() { if (IsDisposed) return; if (!Prefs.FixedNow && !_hold && _drag == Hit.None) { int x = X(E.Now); if (x > Width - T.Dpi(24) || x < HeadW) { if (E.Playing) _view = E.Now + (long)((Width - HeadW) / 2.0 / _pps * En.TPS) - T0(30); } } Invalidate(); }
        long T0(int px) => (long)(T.Dpi(px) / _pps * En.TPS);
        void OnCache() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Invalidate)); } catch { } }

        // ── 자리 ──
        public int HeadW => E.Edition == Edition.Cuts ? 0 : T.Dpi(112);
        public int CenterX => HeadW + (Width - HeadW) / 2;
        int RulerH => T.Dpi(E.P.Markers.Any(m => !string.IsNullOrWhiteSpace(m.Name)) ? 48 : 28);
        int MapH => T.Dpi(26);
        double K => _pps / En.TPS;
        int X(long t) => CenterX + (int)Math.Round((t - _view) * K);
        long At(int x) => _view + (long)((x - CenterX) / K);
        public double Pps { get => _pps; set { _pps = Math.Max(MinPps, Math.Min(T.Dpi(24) * E.P.Fn / (double)E.P.Fd, value)); Kit.Set("zoom", Math.Round(_pps, 4)); ZoomChanged?.Invoke(); Invalidate(); } }
        double MinPps => Math.Min(30, Math.Max(.0005, (Width - HeadW) * .5 / Math.Max(1, E.P.Dur / (double)En.TPS)));
        public void Zoom(double f, int atX = -1) { if (Prefs.FixedNow || atX < 0) { if (!Prefs.FixedNow) _view = E.Now; Pps = _pps * f; return; } long t = At(atX); Pps = _pps * f; _view = t - (long)((atX - CenterX) / K); Bound(); }
        /// <summary>보던 자리와 세로 굴림 (창 안을 다시 만들 때 이어 준다)</summary>
        public long[] Look { get => new[] { _view, (long)_scrollY }; set { _view = value[0]; _scrollY = (int)value[1]; Invalidate(); } }
        public void Fit() { if (E.P.Dur == 0) return; Pps = (Width - HeadW) * (Prefs.FixedNow ? .94 : .96) / (E.P.Dur / (double)En.TPS); if (!Prefs.FixedNow) _view = E.P.Dur / 2; else if (Prefs.FixedNow) { } Invalidate(); }
        void Bound() { if (Prefs.FixedNow) return; long half = (long)((Width - HeadW) / 2.0 / K), pad = T0(24); long lo = half - pad, hi = Math.Max(lo, E.P.Dur - half + (long)(half * .5)); _view = Math.Max(lo, Math.Min(hi, _view)); }
        /// <summary>화면 타이머에서: 지금 선까지 미끄러져 간다. 그릴 것이 있으면 true</summary>
        public void Tick()
        {
            if (_whD != 0) WheelNow();
            if (_hold || !Prefs.FixedNow) { if (_auto != 0) AutoScroll(); return; } if (_view == E.Now) return; double d = (E.Now - _view) * K; if (E.Playing || _drag == Hit.Empty || _drag == Hit.Ruler || _drag == Hit.Map || Math.Abs(d) < 1.2 || Math.Abs(d) > Width * 3) _view = E.Now; else _view += (long)((E.Now - _view) * .34); Invalidate();
        }
        int _auto; void AutoScroll() { _view += (long)(_auto / K); if (!Prefs.FixedNow) Bound(); else _view = Math.Max(0, Math.Min(E.P.Dur, _view)); OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, _mp.X, _mp.Y, 0)); Invalidate(); }
        Point _mp;

        /// <summary>트랙 높이 배율. 트랙 머리 아래 경계를 끌면 그 트랙만, Shift 를 누르면 모두 바뀐다</summary>
        public double RowScale { get => _rowK; set { _rowK = Math.Max(.6, Math.Min(3, value)); Invalidate(); } } double _rowK = 1; public Action<double> RowChanged; public double RowOf(Track t) => E.P.RowK.TryGetValue(t.Id, out double k) ? k : 1; public void SetRow(Track t, double k) { k = Math.Max(.5 / _rowK, Math.Min(5, k)); if (Math.Abs(k - 1) < .03) E.P.RowK.Remove(t.Id); else E.P.RowK[t.Id] = Math.Round(k, 3); Invalidate(); } int RowH(Track t, bool cuts) => cuts ? Math.Min(T.Dpi(220), Math.Max(T.Dpi(104), Height - RulerH - MapH - T.Dpi(24))) : t.Role == "sub" ? T.Dpi(28) : (int)((t == E.P.Main ? T.Dpi(80) : t.Video ? T.Dpi(50) : T.Dpi(42)) * _rowK * RowOf(t));
        void Rows()
        {
            _rows.Clear(); bool cuts = E.Edition == Edition.Cuts; var ord = cuts ? new List<Track> { E.P.Main } : E.P.Tracks.Where(t => t.Video).Reverse().Concat(E.P.Tracks.Where(t => !t.Video)).ToList(); int gap = T.Dpi(4), tot = 0; foreach (var t in ord) tot += RowH(t, cuts) + gap; int area = Height - RulerH - MapH; _maxY = Math.Max(0, tot + T.Dpi(8) - area); _scrollY = Math.Max(0, Math.Min(_maxY, _scrollY)); int y = RulerH + (tot < area ? (area - tot) / 2 : T.Dpi(4)) - _scrollY;
            foreach (var t in ord) { int h = RowH(t, cuts); _rows.Add(new Row { T = t, Y = y, H = h }); y += h + gap; }
        }
        int _maxY; Rectangle VBarR { get { int a = RulerH, h = Height - RulerH - MapH; int bh = Math.Max(T.Dpi(30), h * h / Math.Max(1, h + _maxY)); return new Rectangle(Width - T.Dpi(11), a + (int)((h - bh) * (_scrollY / (double)Math.Max(1, _maxY))), T.Dpi(9), bh); } } public Rectangle ScrollR { get { Rows(); return _maxY > 0 ? VBarR : Rectangle.Empty; } } public int RowsBottom { get { Rows(); return _rows.Count == 0 ? 0 : _rows.Last().Y + _rows.Last().H; } }
        // 밝아지고 어두워지는 길이: 클립 위 모서리의 동그란 손잡이 (소리 클립은 점점 크게 · 작게)
        bool Fades(Clip c, Rectangle q) => E.Edition != Edition.Cuts && c.Type != "adjust" && !Ed.IsBlank(c) && q.Width > T.Dpi(46) && q.Height > T.Dpi(34) && (E.Sel.Contains(c.Id) || c == _hotClip); static long Fd(Clip c, bool head) => c.Visual ? head ? c.VIn : c.VOut : head ? c.AIn : c.AOut; static void SetFd(Clip c, bool head, long v) { if (c.Visual) { if (head) c.VIn = v; else c.VOut = v; } else if (head) c.AIn = v; else c.AOut = v; }
        Point FadeP(Clip c, Rectangle q, bool head) { int d = Math.Max(T.Dpi(13), (int)(Fd(c, head) * K)); return new Point(head ? q.Left + Math.Min(d, q.Width - T.Dpi(10)) : q.Right - Math.Min(d, q.Width - T.Dpi(10)), q.Y + T.Dpi(6)); } public Point FadeGrip(Clip c, bool head) { Rows(); var row = _rows.First(z => z.T.Clips.Contains(c)); return FadeP(c, RectOf(row, c), head); }
        Rectangle RectOf(Row r, Clip c) { int a = X(c.Start), b = X(c.End); return new Rectangle(a, r.Y, Math.Max(2, b - a), r.H); }
        Rectangle BladeR { get { int x = X(E.Now), w = T.Dpi(26); return new Rectangle(x - w / 2, T.Dpi(1), w, T.Dpi(24)); } }
        Hit HitTest(Point p, out Clip c, out Row row)
        {
            c = null; row = null; if (p.Y >= Height - MapH) return Hit.Map; if (E.P.Dur > 0 && BladeR.Contains(p) && p.X >= HeadW) return Hit.Blade; if (p.Y < RulerH) return p.X < HeadW ? Hit.TrackHead : Hit.Ruler; row = _rows.FirstOrDefault(r => p.Y >= r.Y && p.Y < r.Y + r.H); if (_maxY > 0 && p.X >= Width - T.Dpi(12)) return Hit.VBar; if (p.X < HeadW && E.Edition != Edition.Cuts && _rows.Any(z => z.T.Role != "sub" && Math.Abs(p.Y - (z.Y + z.H + T.Dpi(1))) <= T.Dpi(3))) { row = _rows.First(z => z.T.Role != "sub" && Math.Abs(p.Y - (z.Y + z.H + T.Dpi(1))) <= T.Dpi(3)); return Hit.RowEdge; } if (p.X < HeadW) return Hit.TrackHead; if (row == null) return Hit.Empty;
            long t = At(p.X); int edge = T.Dpi(7); Clip best = null; foreach (var k in row.T.Over(t - (long)(edge / K), t + (long)(edge / K) + 1)) { var r = RectOf(row, k); if (p.X >= r.Left - 1 && p.X <= r.Right) { best = k; break; } } if (best == null) return Hit.Empty; c = best; var q = RectOf(row, c); if (row.T.Lock) return Hit.Clip; if (Fades(c, q)) foreach (bool hd in new[] { true, false }) { var fp = FadeP(c, q, hd); if (Math.Abs(p.X - fp.X) <= T.Dpi(6) && Math.Abs(p.Y - fp.Y) <= T.Dpi(6)) return hd ? Hit.FadeIn : Hit.FadeOut; } int ed = Math.Min(edge, Math.Max(2, q.Width / 4)); return p.X < q.Left + ed ? Hit.Head : p.X > q.Right - ed ? Hit.Tail : Hit.Clip;
        }

        // ── 마우스 ──
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); Rows(); if (e.Button == MouseButtons.Right && CancelDrag()) return; var h = HitTest(e.Location, out var c, out var row); _d0 = e.Location; _sx = e.X; _moved = false; _dClip = c; _drop = -1; SnapOff(); _now0 = E.Now;
            if (e.Button == MouseButtons.Right && e.Y < RulerH && e.X >= HeadW)
            {
                var hit = E.P.Markers.Where(m => Math.Abs(X(m.T) - e.X) <= T.Dpi(7))
                    .OrderBy(m => Math.Abs(X(m.T) - e.X)).FirstOrDefault();
                if (hit == null && e.Y >= T.Dpi(22))
                {
                    var prior = E.P.Markers.Where(m => X(m.T) < e.X).OrderByDescending(m => m.T).FirstOrDefault();
                    if (prior != null && !string.IsNullOrWhiteSpace(prior.Name) &&
                        e.X - X(prior.T) <= T.Dpi(7) + Math.Min(T.Dpi(210), TextRenderer.MeasureText(prior.Name, T.Cur.Small).Width))
                        hit = prior;
                }
                (FindForm() as MainForm)?.NameLabel(hit?.T ?? Math.Max(0, At(e.X)));
                return;
            }
            if (e.Button == MouseButtons.Right) { if (h == Hit.TrackHead) { if (row != null) TrackMenu?.Invoke(row.T)?.Show(this, e.Location); return; } if (c != null) { if (!E.Sel.Contains(c.Id)) E.Select(c.Id); ClipMenu?.Invoke(c)?.Show(this, e.Location); } return; }
            if (e.Button == MouseButtons.Middle) { _drag = Hit.Empty; _t0 = Prefs.FixedNow ? E.Now : _view; return; } if (e.Button != MouseButtons.Left) return;
            _drag = h; _multi = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0; Capture = true;
            switch (h)
            {
                case Hit.TrackHead: _drag = Hit.None; HeadClick(row, e.Location); break;
                case Hit.RowEdge: _rkT = row.T; _rkAll = (ModifierKeys & Keys.Shift) != 0; _rk0 = _rkAll ? _rowK : RowOf(row.T); if (e.Clicks == 2) { if (_rkAll) { E.P.RowK.Clear(); RowScale = 1; RowChanged?.Invoke(1); } else SetRow(row.T, 1); _drag = Hit.None; } break;
                case Hit.VBar: _sy0 = _scrollY; break;
                case Hit.FadeIn: case Hit.FadeOut: E.Pause(); _undo = E.P.ToJson(); if (!E.Sel.Contains(c.Id)) E.Select(c.Id); if (e.Clicks == 2) { _drag = Hit.None; E.Do(h == Hit.FadeIn ? "밝아지며 시작" : "어두워지며 끝", () => SetFd(c, h == Hit.FadeIn, 0)); } break;
                case Hit.Map: E.Pause(); MapTo(e.X); break;
                case Hit.Ruler: case Hit.Empty: E.Pause(); _t0 = Prefs.FixedNow ? E.Now : _view; if (!Prefs.FixedNow && h == Hit.Ruler) E.Seek(SnapLine(At(e.X))); break;
                case Hit.Head: case Hit.Tail: E.Pause(); if (!E.Sel.Contains(c.Id)) E.Select(c.Id); _undo = E.P.ToJson(); _trimD = 0; _hold = true; break;
                case Hit.Clip: if (_multi) E.SelToggle(c.Id); else if (!E.Sel.Contains(c.Id)) { E.Select(c.Id); if ((ModifierKeys & Keys.Alt) == 0) E.Mates(); } break;
            }
            base.OnMouseDown(e);
        }
        /// <summary>끌던 것을 없던 일로 (Esc, 또는 끄는 중에 다른 창이 마우스를 가져갔을 때). 끄는 중이 아니면 false</summary>
        public bool CancelDrag()
        {
            var d = _drag; if (d == Hit.None) return false; _drag = Hit.None; Capture = false; _auto = 0; _hold = false; _hv = _v0 = long.MinValue; SnapOff(); _drop = -1; _dropTrack = null; _dropNew = false; Cursor = Cursors.Default;
            if (_moved && (d == Hit.Head || d == Hit.Tail || d == Hit.FadeIn || d == Hit.FadeOut) && _undo != null) { var p = Project.FromJson(_undo); p.Folder = E.P.Folder; p.RowK = E.P.RowK; E.P = p; E.Live(); E.Seek(E.Now); } else if (d == Hit.RowEdge) { if (_rkAll) RowScale = _rk0; else SetRow(_rkT, _rk0); } Invalidate(); return _moved;
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (_drag != Hit.None && !Capture) CancelDrag(); base.OnMouseCaptureChanged(e); }
        string _undo; double _rk0; Track _rkT; bool _rkAll; int _sy0;
        void MapTo(int x) { double u = (x - T.Dpi(10)) / (double)Math.Max(1, Width - T.Dpi(20)); E.Seek((long)(Math.Max(0, Math.Min(1, u)) * E.P.Dur)); if (!Prefs.FixedNow) { _view = E.Now; Bound(); } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag == Hit.None)
            {
                Rows(); var h = HitTest(e.Location, out var c, out var hr); if (h != _hot || c != _hotClip) { _hot = h; _hotClip = c; Cursor = h == Hit.Head || h == Hit.Tail ? Cursors.VSplit : h == Hit.RowEdge ? Cursors.HSplit : h == Hit.FadeIn || h == Hit.FadeOut ? Cursors.SizeWE : h == Hit.Blade || h == Hit.Map || h == Hit.TrackHead ? Cursors.Hand : h == Hit.Ruler ? (Prefs.FixedNow ? Cursors.SizeWE : Cursors.Hand) : Cursors.Default; Invalidate(); } base.OnMouseMove(e); return;
            }
            _mp = e.Location; if (!_moved && Math.Abs(e.X - _d0.X) + Math.Abs(e.Y - _d0.Y) < T.Dpi(4)) return; _moved = true; long dt = (long)((e.X - _d0.X) / K);
            switch (_drag)
            {
                case Hit.Map: MapTo(e.X); break;
                case Hit.RowEdge: { double h0 = (_rkT == E.P.Main ? 80 : _rkT.Video ? 50 : 42) * T.DpiScale; if (_rkAll) RowScale = _rk0 + (e.Y - _d0.Y) / h0; else SetRow(_rkT, _rk0 + (e.Y - _d0.Y) / (h0 * _rowK)); break; }
                case Hit.VBar: { int h = Height - RulerH - MapH; _scrollY = _sy0 + (int)((e.Y - _d0.Y) * (double)(_maxY + h) / Math.Max(1, h)); Rows(); Invalidate(); break; }
                case Hit.FadeIn: case Hit.FadeOut: { var c = E.P.Find(_dClip.Id, out var tr); if (c == null) break; var q = RectOf(_rows.First(z => z.T == tr), c); bool hd = _drag == Hit.FadeIn; long d = (long)((hd ? e.X - q.Left : q.Right - e.X) / K); d = E.P.Snap(Math.Max(0, Math.Min(c.Dur - Fd(c, !hd), d))); if (d < En.TPS / 15) d = 0; SetFd(c, hd, d); E.Live(); break; }
                case Hit.Ruler: E.Seek(SnapLine(Prefs.FixedNow ? _t0 - dt : At(e.X))); break;
                case Hit.Empty: if (Prefs.FixedNow) E.Seek(SnapLine(_t0 - dt)); else { _view = _t0 - dt; Bound(); Invalidate(); } break;
                case Hit.Head: case Hit.Tail: DragTrim(e.X); break;
                case Hit.Clip: DragClip(e.Location); break;
            }
            base.OnMouseMove(e);
        }
        void DragTrim(int x)
        {
            // 매번 끌기 전 상태에서 다시 계산한다
            var p = Project.FromJson(_undo); p.Folder = E.P.Folder; p.RowK = E.P.RowK; E.P = p; var c = p.Find(_dClip.Id, out var tr); if (c == null) return; bool head = _drag == Hit.Head; long d = (long)((x - _d0.X) / K), edge = head ? c.Start : c.End; d = SnapTo(edge + d, c, out _snap) - edge; d = E.TrimLimit(c, head, p.Snap(edge + d) - edge); _trimD = d;
            long shown; bool main = tr == p.Main; if (d != 0) E.TrimRaw(c, head, d); shown = head ? c.Start : c.End - p.Frame; if (head && main) _view = _holdView(d); _dClip = c; E.Live(); E.Seek(Math.Max(0, shown));
        }
        long _hv = long.MinValue; long _holdView(long d) { if (_hv == long.MinValue) _hv = _view; return _hv - d; }   // 앞을 줄여도 잡은 가장자리가 마우스를 따라오게
        void DragClip(Point p)
        {
            var tr = E.TrackOf(_dClip); if (tr == null || tr.Lock) return; if (!E.Sel.Contains(_dClip.Id)) E.Select(_dClip.Id); _hold = true; _auto = p.X > Width - T.Dpi(40) ? T.Dpi(12) : p.X < HeadW + T.Dpi(40) ? -T.Dpi(12) : 0; Cursor = Cursors.SizeAll; Rows();
            var row = _rows.FirstOrDefault(r => p.Y >= r.Y && p.Y < r.Y + r.H); _placeMain = false; bool vis = _dClip.Visual; _dropTrack = null; _dropNew = false; _drop = -1; long len = _dClip.Dur, st = _dClip.Start + (long)((p.X - _d0.X) / K) + (_view - _view0());
            if (E.Edition == Edition.Cuts || (row != null && row.T == E.P.Main && vis)) { var m = E.P.Main.Clips; long t = At(p.X);
                int ix = m.IndexOf(_dClip);
                if (ix >= 0 && !Ed.IsBlank(_dClip) && E.Sel.Count <= 1)
                {
                    int before = ix - 1, after = ix + 1;
                    while (before >= 0 && Ed.IsBlank(m[before])) before--;
                    while (after < m.Count && Ed.IsBlank(m[after])) after++;
                    // Reorder only after crossing a neighbor's midpoint.
                    if (E.IsLinked(_dClip) || ((before < 0 || t > m[before].Start + m[before].Dur / 2) &&
                        (after == m.Count || t < m[after].Start + m[after].Dur / 2)))
                    {
                        _placeMain = true;
                        _drop = ix;
                        _dropT = Math.Max(before < 0 ? 0 : m[before].End, E.P.Snap(SnapClip(st)));
                        return;
                    }
                }
                int i = 0; while (i < m.Count && t > m[i].Start + m[i].Dur / 2) i++; _drop = i; _dropT = i < m.Count ? m[i].Start : E.P.Main.End; }
            else { long a = SnapClip(st); _dropT = Math.Max(0, E.P.Snap(a)); if (row != null && row.T.Video == vis && !row.T.Lock && !row.T.Over(_dropT, _dropT + len).Any(c => c != _dClip && !E.Sel.Contains(c.Id))) _dropTrack = row.T; else _dropNew = true; }
            Invalidate();
        }
        long _v0 = long.MinValue; long _view0() { if (_v0 == long.MinValue) _v0 = _view; return _v0; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_drag == Hit.None) { base.OnMouseUp(e); return; } var d = _drag; _drag = Hit.None; Capture = false; _auto = 0; _hold = false; _hv = _v0 = long.MinValue; bool al = AltKey; SnapOff();
            if (e.Button == MouseButtons.Left) switch (d)
            {
                case Hit.Blade: if (!_moved) E.Split(); break;
                case Hit.RowEdge: if (_moved && _rkAll) RowChanged?.Invoke(_rowK); break;
                case Hit.FadeIn: case Hit.FadeOut: if (_moved) E.Do(d == Hit.FadeIn ? "밝아지며 시작" : "어두워지며 끝", () => { }); break;
                case Hit.Ruler: case Hit.Empty: if (!_moved) { if (d == Hit.Empty) E.Select(); if (e.X >= HeadW && (d == Hit.Ruler || Prefs.FixedNow)) E.Seek(At(e.X)); } break;
                case Hit.Head: case Hit.Tail:
                    if (_trimD != 0) { var after = E.P; var before = Project.FromJson(_undo); E.P = after; E.Do("길이 바꾸기", () => { if (Prefs.Snap && !al) E.EatGap(_dClip.Id, (long)(T.Dpi(8) / K)); }); E.KeepLen(E.P.Find(_dClip.Id, out _)); }
                    break;
                case Hit.Clip:
                    if (!_moved) { if (!_multi) { E.Select(_dClip.Id); if ((ModifierKeys & Keys.Alt) == 0) E.Mates(); } }
                    else if (Ed.LinkSound && E.Sel.Count <= 1 && E.MoveLinked(_dClip, _dropT)) { E.Seek(_dClip.Start); }
                    else if (_drop >= 0) { var ids = E.P.Main.Clips.Where(c => E.Sel.Contains(c.Id)).Select(c => c.Id).ToList(); if (E.P.Main.Clips.Contains(_dClip)) { if (_placeMain) E.PlaceMain(_dClip, _dropT); else E.MoveMain(ids, _drop); E.Seek(E.P.Find(_dClip.Id, out _).Start); } else E.ToMain(_dClip, _drop); }
                    else if (E.Sel.Count > 1 && E.Sel.Contains(_dClip.Id) && E.TrackOf(_dClip) != E.P.Main && E.MoveTogether(_dropT - _dClip.Start)) { }
                    else if (_dropTrack != null || _dropNew) E.MoveFree(_dClip, _dropT, _dropNew ? null : _dropTrack);
                    break;
            }
            _drop = -1; _dropTrack = null; _dropNew = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseUp(e);
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { Rows(); var h = HitTest(e.Location, out var c, out _); if (c != null && h == Hit.Clip) { if (c.Type == "seq" && E.Edition != Edition.Cuts) { E.OpenSeq(c.Seq); return; } E.Select(c.Id); E.Seek(c.Start); } base.OnMouseDoubleClick(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = Hit.None; _hotClip = null; Invalidate(); base.OnMouseLeave(e); }
        // ── 끌어다 놓기 ──
        protected override void OnDragEnter(DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent("CutSmith.Media") ? DragDropEffects.Copy : DragDropEffects.None; base.OnDragEnter(e); }
        List<Media> DragMs(DragEventArgs e) => e.Data.GetData("CutSmith.Media") is int[] ids ? ids.Select(i => E.P.Media.FirstOrDefault(m => m.Id == i)).Where(m => m != null).ToList() : e.Data.GetData(DataFormats.FileDrop) is string[] fs ? fs.Select(f => new Media { Path = f, Video = !AudExt.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()) }).ToList() : new List<Media>();
        static readonly HashSet<string> AudExt = new HashSet<string>(".mp3 .m4a .aac .wav .flac .ogg .opus .wma .aiff .aif .ac3 .mka".Split(' ')); bool _free; Clip _swap;
        protected override void OnDragOver(DragEventArgs e) { var p = PointToClient(new Point(e.X, e.Y)); Rows(); _swap = null; if ((e.KeyState & 32) != 0 && E.Edition != Edition.Cuts) { HitTest(p, out var hc, out _); var dm = DragMs(e); if (hc != null && dm.Count == 1 && !E.TrackOf(hc).Lock && (hc.Type == "audio" || dm[0].Video)) { _swap = hc; _free = false; _drop = -1; e.Effect = DragDropEffects.Copy; Invalidate(); return; } } if (_free = FreeDrop(p, DragMs(e))) { _drop = -1; e.Effect = DragDropEffects.Copy; Invalidate(); return; } long t = At(p.X); var m = E.P.Main.Clips; int i = 0; while (i < m.Count && t > m[i].Start + m[i].Dur / 2) i++; _drop = i; _dropT = i < m.Count ? m[i].Start : E.P.Main.End; if (m.Count == 0)
            {
                SnapOff();
                var media = DragMs(e);
                long length = media.Count == 1 ? (media[0].Kind == "image" ? 5*En.TPS : media[0].Dur) : 0;
                if (SnapLabel(t, length > 0 ? new[] { 0L, E.P.Snap(length) } : Edge0, out long snapped)) t = snapped;
                _dropT = Math.Max(0, E.P.Snap(t));
            } e.Effect = DragDropEffects.Copy; Invalidate(); base.OnDragOver(e); }
        protected override void OnDragLeave(EventArgs e) { _drop = -1; _free = false; _swap = null; _dropTrack = null; SnapOff(); Invalidate(); base.OnDragLeave(e); }
        public Action<string[], int> FilesDropped; public Action<string[], int, long> DropFirst;
        protected override void OnDragDrop(DragEventArgs e)
        {
            long lead = E.P.Main.Clips.Count == 0 ? _dropT : 0; int at = _drop; _drop = -1; Invalidate(); if (_swap != null) { var sc = E.P.Find(_swap.Id, out _); _swap = null; var one = DragMs(e).FirstOrDefault(); if (sc == null || one == null) return; if (one.Id == 0 && !E.P.Media.Contains(one)) { one = E.Import(one.Path, out string er); if (one == null) { E.Say(er); return; } } (FindForm() as MainForm)?.Swap_(sc, one); return; } if (_free) { _free = false; SnapOff(); long t0 = _dropT; var tk = _dropTrack; _dropTrack = null; var l = e.Data.GetData("CutSmith.Media") is int[] ? DragMs(e) : null; if (l == null && e.Data.GetData(DataFormats.FileDrop) is string[] fq) { if (fq.Any(f => !Ed.CanOpen(f))) { FilesDropped?.Invoke(fq, -2); return; } var had = new HashSet<int>(E.P.Media.Select(m => m.Id)); FilesDropped?.Invoke(fq, -2); l = fq.Select(f => E.P.Media.FirstOrDefault(m => m.Path.Equals(f, StringComparison.OrdinalIgnoreCase))).Where(m => m != null).ToList(); } if (l != null && l.Count > 0) E.PutAt(l, t0, tk); return; } if (e.Data.GetData("CutSmith.Media") is int[] ids) { var ms = ids.Select(i => E.P.Media.FirstOrDefault(m => m.Id == i)).Where(m => m != null).ToList(); if (ms.Count > 0) E.Do("넣기", () => E.PutMedia(ms, at, lead)); } else if (e.Data.GetData(DataFormats.FileDrop) is string[] fs) { if (lead > 0 && DropFirst != null) DropFirst(fs, at, lead); else FilesDropped?.Invoke(fs, at); } base.OnDragDrop(e);
        }

        // ── 그리기 ──
        static readonly double[] Steps = { .1, .25, .5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1800, 3600, 7200 };
        protected override void OnPaint(PaintEventArgs e)
        {
            Rows(); var g = e.Graphics; var t = T.Cur; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.HighSpeed; Cache.TrimThumbs(); int now = X(E.Now); var film = new Rectangle(HeadW, RulerH, Width - HeadW, Height - RulerH - MapH); using (var b = new SolidBrush(Kit.Mix(t.Window, t.Dark ? Color.Black : t.Text, t.Dark ? .28 : .05))) g.FillRectangle(b, film);
            g.SetClip(new Rectangle(HeadW, 0, Width - HeadW, Height - MapH)); PaintRuler(g); PaintMarks(g);
            if (E.P.Dur == 0) { TextRenderer.DrawText(g, I18n.T("영상 파일을 여기로 끌어다 놓으세요"), t.CardTitle, film, t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
            else { g.SetClip(film); long a = At(HeadW), b = At(Width) + 1; foreach (var r in _rows) { if (r.Y > Height - MapH || r.Y + r.H < RulerH) continue; if (r.T != E.P.Main || E.Edition != Edition.Cuts) using (var br = new SolidBrush(Kit.Mix(t.Window, t.Text, t.Dark ? .05 : .035))) g.FillRectangle(br, HeadW, r.Y, Width - HeadW, r.H); foreach (var c in r.T.Over(a, b)) PaintClip(g, r, c); } }
            if (_free) { var r = _dropTrack != null ? _rows.FirstOrDefault(q => q.T == _dropTrack) : null; using (var br = new SolidBrush(Color.FromArgb(110, t.Accent))) g.FillRectangle(br, X(_dropT), r?.Y ?? Math.Max(RulerH, Math.Min(Height - MapH - T.Dpi(40), PointToClient(Cursor.Position).Y - T.Dpi(20))), T.Dpi(120), r?.H ?? T.Dpi(40)); }
            if (_drop >= 0) { int x = X(_dropT); var r = _rows.First(q => q.T == E.P.Main); using (var br = new SolidBrush(t.Accent)) { g.FillRectangle(br, x - T.Dpi(2), r.Y - T.Dpi(6), T.Dpi(4), r.H + T.Dpi(12)); g.FillEllipse(br, x - T.Dpi(6), r.Y - T.Dpi(12), T.Dpi(12), T.Dpi(12)); } }
            else if ((_dropTrack != null || _dropNew) && _dClip != null) { var r = _dropTrack != null ? _rows.First(q => q.T == _dropTrack) : null; int w = (int)(_dClip.Dur * K), h = r?.H ?? T.Dpi(40), y = r?.Y ?? Math.Max(RulerH, Math.Min(Height - MapH - h, _mp.Y - h / 2)); using (var br = new SolidBrush(Color.FromArgb(90, t.Accent))) g.FillRectangle(br, X(_dropT), y, w, h); using (var p = new Pen(t.Accent, 2) { DashStyle = _dropNew ? DashStyle.Dash : DashStyle.Solid }) g.DrawRectangle(p, X(_dropT), y, w, h); }
            PaintSnap(g); g.SetClip(new Rectangle(HeadW, 0, Width - HeadW, E.P.Dur == 0 ? RulerH + T.Dpi(8) : Height - MapH)); PaintNow(g, now); g.ResetClip(); if (HeadW > 0) PaintHeads(g); PaintMap(g); PaintHint(g); if (_swap != null) { var rw = _rows.FirstOrDefault(z => z.T.Clips.Any(y => y.Id == _swap.Id)); if (rw != null) { var q = RectOf(rw, _swap); using (var bb = new SolidBrush(Color.FromArgb(120, T.Cur.Accent))) g.FillRectangle(bb, q); TextRenderer.DrawText(g, I18n.T("영상만 바꾸기"), T.Cur.Bold, q, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis); } } if (_maxY > 0) { var vb = VBarR; g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new Rectangle(vb.X + T.Dpi(2), vb.Y, T.Dpi(5), vb.Height), T.Dpi(2))) using (var br = new SolidBrush(Color.FromArgb(_drag == Hit.VBar || _hot == Hit.VBar ? 210 : 120, t.SubText))) g.FillPath(br, p); } base.OnPaint(e);
        }
        /// <summary>따라 하기에서 눌러 볼 곳</summary>
        void PaintHint(Graphics g)
        {
            string h = Guide.Hint; if (h != "line" && h != "blade" && h != "clips") return; g.SmoothingMode = SmoothingMode.AntiAlias; int al = Guide.Calm ? 255 : 130 + (int)(120 * Math.Abs(Math.Sin(Environment.TickCount / 420.0))); using (var p = new Pen(Color.FromArgb(al, Theme.C(0xFFC83C)), T.Dpi(3))) { if (h == "blade") { var r = BladeR; r.Inflate(T.Dpi(5), T.Dpi(4)); g.DrawEllipse(p, r); } else { var row = _rows.FirstOrDefault(r => r.T == E.P.Main); if (row == null) return; int y = RulerH / 2, x = X(E.Now), d = T.Dpi(46), s = T.Dpi(8); if (h == "clips") y = row.Y + row.H / 2; p.StartCap = p.EndCap = LineCap.Round; foreach (int k in new[] { -1, 1 }) { int a = x + k * T.Dpi(22), b = x + k * (T.Dpi(22) + d); g.DrawLine(p, a, y, b, y); g.DrawLine(p, b, y, b - k * s, y - s); g.DrawLine(p, b, y, b - k * s, y + s); } } }
        }
        void PaintRuler(Graphics g)
        {
            var t = T.Cur; double step = Steps.FirstOrDefault(s => s * _pps >= T.Dpi(72)); if (step == 0) step = Steps.Last(); double fps = E.P.Fn / (double)E.P.Fd; bool fr = _pps / fps >= T.Dpi(9); long a = Math.Max(0, At(HeadW)), b = Math.Min(E.P.Dur == 0 ? En.TPS * 60 : E.P.Dur + En.TPS * 3600, At(Width)); int sub = step >= 1 ? 5 : 1;
            using (var p = new Pen(t.Border)) using (var p2 = new Pen(Kit.Mix(t.Border, t.Window, .3)))
            {
                if (fr) for (long n = E.P.FrameAt(a); E.P.FrameT(n) <= b; n++) { int x = X(E.P.FrameT(n)); g.DrawLine(p2, x, RulerH - T.Dpi(4), x, RulerH - 1); }
                for (long i = (long)(a / (double)En.TPS / step * sub); i * step / sub <= b / (double)En.TPS; i++) { double s = i * step / sub; int x = X((long)(s * En.TPS)); bool maj = i % sub == 0; g.DrawLine(maj ? p : p2, x, RulerH - T.Dpi(maj ? 8 : 4), x, RulerH - 1); if (maj) TextRenderer.DrawText(g, Sec(s, step), t.Small, new Point(x + T.Dpi(4), T.Dpi(6)), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping); }
            }
            var visible = E.P.Markers.Where(m => m.T >= a && m.T <= b).OrderBy(m => m.T).ToList();
            for (int i = 0; i < visible.Count; ++i)
            {
                var m = visible[i];
                int x = X(m.T);
                int right = i+1 < visible.Count ? X(visible[i+1].T) : Width;
                if (!string.IsNullOrWhiteSpace(m.Name) && right-x > T.Dpi(24))
                    TextRenderer.DrawText(g, m.Name, t.Small,
                        new Rectangle(x+T.Dpi(7), T.Dpi(22), Math.Min(T.Dpi(210),right-x-T.Dpi(14)), T.Dpi(20)),
                        t.Warn, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);
                using (var br = new SolidBrush(t.Warn)) g.FillPolygon(br, new[] { new Point(x - T.Dpi(5), RulerH - T.Dpi(12)), new Point(x + T.Dpi(5), RulerH - T.Dpi(12)), new Point(x, RulerH - T.Dpi(2)) }); }
        }
        static string Sec(double s, double step) { int h = (int)(s / 3600), m = (int)(s / 60) % 60; double x = s - h * 3600 - m * 60; string f = step < 1 ? x.ToString("00.0#", System.Globalization.CultureInfo.InvariantCulture) : ((int)Math.Round(x)).ToString("00"); return h > 0 ? h + ":" + m.ToString("00") + ":" + f : m + ":" + f; }
        static readonly int[] Hues = { 0x5B8DEF, 0x43B89C, 0xE29A4A, 0xC56BD6, 0xE06C75, 0x7FB347, 0x4FB3D9, 0xB08D57 };
        public static Color Hue(int k) => Theme.C(Hues[(k - 1) % Hues.Length]);
        public static Color Tint(Clip c) => c.Tint > 0 ? Theme.C(Hues[(c.Tint - 1) % Hues.Length]) : c.Type == "title" ? Theme.C(0xD9A441) : c.Type == "audio" ? Theme.C(0x43B89C) : c.Type == "adjust" ? Theme.C(0xC56BD6) : c.Type == "seq" ? Theme.C(c.Angle >= 0 ? Hues[c.Angle % Hues.Length] : 0x4FB3D9) : Ed.IsBlank(c) ? Color.FromArgb(120, 120, 128) : Theme.C(Hues[Math.Max(0, c.Media) % Hues.Length]);
        void PaintClip(Graphics g, Row row, Clip c)
        {
            var t = T.Cur; var r = RectOf(row, c); if (r.Right < HeadW || r.Left > Width) return; bool main = row.T == E.P.Main, sel = E.Sel.Contains(c.Id); var m = E.P.MediaOf(c); var col = Tint(c); int gap = r.Width > T.Dpi(8) ? 1 : 0; r.Width -= gap; var vis = Rectangle.Intersect(r, new Rectangle(HeadW - T.Dpi(12), r.Y, Width - HeadW + T.Dpi(24), r.H())); if (vis.Width <= 0) return;
            int rad = Math.Min(T.Dpi(7), r.Width / 3); var st = g.Save(); using (var path = Theme.RoundRect(new RectangleF(Math.Max(r.X, -4000), r.Y, Math.Min(r.Right, Width + 4000) - Math.Max(r.X, -4000), r.Height), Math.Max(1, rad)))
            {
                var inner = c.Type == "seq" ? E.P.SeqOf(c) : null; bool film = inner != null || c.Visual && m != null && m.Video; using (var b = new SolidBrush(Kit.Mix(t.Surface, col, film ? .30 : .62))) g.FillPath(b, path); if (rad >= T.Dpi(3)) g.SetClip(path, CombineMode.Intersect); else g.SetClip(r, CombineMode.Intersect);
                int hasA = c.Type == "audio" ? 2 : (inner != null || m != null && m.Audio > 0) && !c.Mute ? 1 : 0; int wh = hasA == 2 ? r.Height - T.Dpi(14) : hasA == 1 ? (int)(r.Height * (main ? .36 : .30)) : 0; int hole = film && main ? T.Dpi(8) : 0; var fr = new Rectangle(r.X, r.Y + hole, r.Width, r.Height - wh - hole);
                if (inner != null) PaintInner(g, c, inner, fr, vis, false); else if (film && m.Missing) { using (var hb = new HatchBrush(HatchStyle.WideUpwardDiagonal, t.Danger, Kit.Mix(t.Danger, Color.Black, .5))) g.FillRectangle(hb, fr); } else if (film) PaintFilm(g, c, m, fr, vis);
                if (hole > 0) { using (var b = new SolidBrush(Color.FromArgb(24, 24, 28))) g.FillRectangle(b, vis.X, r.Y, vis.Width, hole); int step = T.Dpi(12), hw = T.Dpi(6), hh = T.Dpi(4); using (var b = new SolidBrush(Color.FromArgb(120, 235, 235, 240))) for (int x = r.X + T.Dpi(4) + Math.Max(0, (vis.X - r.X) / step * step); x < vis.Right; x += step) g.FillRectangle(b, x, r.Y + (hole - hh) / 2, hw, hh); }
                if (wh > 0 && inner != null) PaintInner(g, c, inner, new Rectangle(r.X, r.Bottom - wh, r.Width, wh), vis, true); else if (wh > 0) PaintWave(g, c, m, new Rectangle(r.X, r.Bottom - wh, r.Width, wh), vis, col);
                PaintExtra(g, row, c, r, vis); if (r.Width > T.Dpi(44) && c.Type == "video" && (E.Edition == Edition.Cuts || E.OddOf(c) == 0) && E.P.MediaOf(c)?.Cv != null) TextRenderer.DrawText(g, "\uE9A6", GlyphBar.Glyph, new Rectangle(Math.Min(r.Right, Width) - T.Dpi(25), r.Bottom - T.Dpi(22), T.Dpi(20), T.Dpi(18)), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping); if (E.Edition != Edition.Cuts && r.Width > T.Dpi(44) && E.OddOf(c) != 0) { var q = new Rectangle(Math.Min(r.Right, Width) - T.Dpi(24), r.Bottom - T.Dpi(21), T.Dpi(17), T.Dpi(17)); g.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(Color.FromArgb(225, t.Warn))) g.FillEllipse(b, q); TextRenderer.DrawText(g, "≠", t.Bold, q, Color.FromArgb(30, 24, 10), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping); }
                int tx = Math.Max(r.X, HeadW) + T.Dpi(6), tw = r.Right - tx - T.Dpi(4); if (tw > T.Dpi(28)) { string nm = c.Type == "title" ? (c.Text?.Text ?? "").Replace('\n', ' ') : m != null && m.Missing ? "⚠ " + m.Name + "" : c.Type == "seq" ? "⧉ " + (E.P.SeqOf(c) is Seq sq ? E.SeqName(sq) : c.Name) + (c.Angle >= 0 ? "  ·  " + I18n.T("카메라") + " " + (c.Angle + 1) : "") : Ed.IsBlank(c) ? I18n.T("빈자리") : c.Takes != null && c.Takes.Count > 0 ? "[" + (c.Takes.Count + 1) + "] " + c.Name : c.Name; if (E.Edition != Edition.Cuts && c.Speed != 1) nm = c.Speed.ToString("0.##") + "× " + nm; if (c.Note != "") nm = "✎ " + c.Note.Replace('\n', ' ') + "   ·   " + nm; bool shade = film; var tr = new Rectangle(tx, r.Y + hole + T.Dpi(3), tw, T.Fh(15)); if (shade) { var sz = TextRenderer.MeasureText(g, nm, t.Small, tr.Size, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding); using (var b = new SolidBrush(Color.FromArgb(130, 0, 0, 0))) g.FillRectangle(b, tx - T.Dpi(3), tr.Y - 1, Math.Min(tw, sz.Width) + T.Dpi(6), tr.Height); } TextRenderer.DrawText(g, nm, t.Small, tr, shade ? Color.White : Theme.Mix(t.Text, col, .1f), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.NoPrefix); }
                g.Restore(st); g.SmoothingMode = SmoothingMode.AntiAlias; if (sel) using (var p = new Pen(t.Accent, T.Dpi(3))) g.DrawPath(p, path); else if (c == _hotClip && _drag == Hit.None) using (var p = new Pen(Color.FromArgb(150, t.Text), 1)) g.DrawPath(p, path);
                if (sel && r.Width > T.Dpi(20) && !row.T.Lock) using (var p = new Pen(Color.White, T.Dpi(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) using (var b = new SolidBrush(t.Accent)) foreach (int x in new[] { r.X, r.Right - T.Dpi(8) }) { g.FillRectangle(b, x, r.Y + rad, T.Dpi(8), r.Height - rad * 2); g.DrawLine(p, x + T.Dpi(4), r.Y + r.Height / 2 - T.Dpi(7), x + T.Dpi(4), r.Y + r.Height / 2 + T.Dpi(7)); }
                g.SmoothingMode = SmoothingMode.None;
            }
        }
        /// <summary>묶음(중첩 · 멀티캠) 클립: 안에 든 클립들의 그림과 파형을 제자리에</summary>
        void PaintInner(Graphics g, Clip c, Seq q, Rectangle r, Rectangle vis, bool wave)
        {
            var cams = q.Cams; int a = wave ? c.AAngle : c.Angle; var tr = a >= 0 && a < cams.Count ? cams[a] : q.Main.Clips.Any(o => !Ed.IsBlank(o)) ? q.Main : cams.FirstOrDefault(x => x.Clips.Count > 0) ?? q.Main; var sv = g.Save(); g.IntersectClip(Rectangle.Intersect(r, vis)); long end = c.In + c.SrcLen; double k = _pps / c.Speed / En.TPS;
            foreach (var o in tr.Clips) { if (o.End <= c.In || o.Start >= end) continue; var x = o.Copy(o.Id); x.Speed = Math.Max(.01, o.Speed * c.Speed); x.Dur = (long)(o.Dur / c.Speed); int l = r.X + (int)(((c.Rev ? end - o.End : o.Start - c.In)) * k), w = Math.Max(1, (int)(o.Dur * k)); if (c.Rev) x.Rev = !x.Rev; var ir = new Rectangle(l, r.Y, w - (w > 3 ? 1 : 0), r.Height); var iv = Rectangle.Intersect(ir, vis); if (iv.Width <= 0) continue; var m = E.P.MediaOf(o); if (wave) { if (m != null && m.Audio > 0 && !o.Mute) PaintWave(g, x, m, ir, iv, Tint(o)); } else if (m != null && m.Video && !m.Missing) PaintFilm(g, x, m, ir, iv); else using (var b = new SolidBrush(Kit.Mix(T.Cur.Surface, Tint(o), .5))) g.FillRectangle(b, iv); } g.Restore(sv);
        }
        void PaintFilm(Graphics g, Clip c, Media m, Rectangle fr, Rectangle vis)
        {
            int h = Math.Max(T.Dpi(24), fr.Height), w = Math.Max(8, (int)Math.Round(m.W * (double)h / Math.Max(1, m.H))); double srcPer = c.Timed ? w / _pps * c.Speed : 0; double iv = .1; foreach (var s in Steps) if (s <= srcPer * 1.01) iv = s; bool exact = iv <= 1 && m.H <= 1200; long q = (long)(iv * En.TPS);
            for (int i = Math.Max(0, (vis.X - fr.X) / w); fr.X + (long)i * w < vis.Right && i * (long)w < fr.Width; i++) { long off = (long)(i * (double)w / _pps * c.Speed * En.TPS); long st = c.Timed ? (c.Rev ? c.In + c.SrcLen - off : c.In + off) : 0; st = Math.Max(0, st / q * q); var b = Cache.Thumb(m, st, h, exact) ?? (exact ? Cache.Thumb(m, st, h) : null); if (b != null) g.DrawImageUnscaled(b, fr.X + i * w, fr.Y); else if ((b = Cache.Near(m, st)) != null) g.DrawImage(b, new Rectangle(fr.X + i * w, fr.Y, w, h)); }
        }
        PointF[] _poly = new PointF[0];
        void PaintWave(Graphics g, Clip c, Media m, Rectangle r, Rectangle vis, Color col)
        {
            var t = T.Cur; using (var b = new SolidBrush(Kit.Mix(t.Surface, col, .22))) g.FillRectangle(b, vis.X, r.Y, vis.Width, r.Height); if (m == null) return; var w = Cache.WaveOf(m, c.AStream); if (w == null || w.N == 0) return; int x0 = Math.Max(r.X, vis.X), x1 = Math.Min(r.Right, vis.Right), n = x1 - x0; if (n < 2) return; if (_poly.Length != n * 2) _poly = new PointF[n * 2];
            double per = 100 / _pps * c.Speed, bas = c.In / (En.TPS / 100.0), len = c.SrcLen / (En.TPS / 100.0); float mid = r.Y + r.Height / 2f, amp = (r.Height - T.Dpi(4)) / 2f / 127f; float vol = (float)Math.Min(4, c.Vol.V);
            for (int i = 0; i < n; i++) { double p = (x0 + i - r.X) * per; if (c.Rev) p = len - p - per; int a = (int)(bas + p), z = Math.Max(a + 1, (int)(bas + p + per)); int lo = 0, hi = 0; for (int k = Math.Max(0, a); k < z && k < w.N; k++) { int l = w.Lo(k), u = w.Hi(k); if (l < lo) lo = l; if (u > hi) hi = u; } _poly[i] = new PointF(x0 + i, mid - Math.Min(127, hi * vol) * amp - .5f); _poly[n * 2 - 1 - i] = new PointF(x0 + i, mid - Math.Max(-127, lo * vol) * amp + .5f); }
            using (var b = new SolidBrush(Kit.Mix(col, t.Dark ? Color.White : Color.Black, .22))) g.FillPolygon(b, _poly);
        }
        partial void PaintExtra(Graphics g, Row row, Clip c, Rectangle r, Rectangle vis);
        void PaintNow(Graphics g, int x)
        {
            var t = T.Cur; if (x < HeadW - 20 || x > Width + 20) return; g.SmoothingMode = SmoothingMode.AntiAlias; if (Prefs.FixedNow || E.P.Dur > 0) using (var p = new Pen(t.Accent, T.Dpi(2))) g.DrawLine(p, x, Prefs.FixedNow ? 0 : RulerH - T.Dpi(6), x, Height - MapH); if (E.P.Dur == 0) { g.SmoothingMode = SmoothingMode.None; return; }
            var b = BladeR; bool hot = _hot == Hit.Blade && _drag == Hit.None; using (var path = Theme.RoundRect(b, b.Height / 2f)) using (var br = new SolidBrush(hot ? t.AccentHover : t.Accent)) g.FillPath(br, path); TextRenderer.DrawText(g, "\uE8C6", GlyphBar.Glyph, b, t.AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); g.SmoothingMode = SmoothingMode.None;
        }
        /// <summary>필름 지도: 전체를 한 줄로, 지금 보이는 범위와 지금 선</summary>
        void PaintMap(Graphics g)
        {
            var t = T.Cur; int y = Height - MapH, pad = T.Dpi(10), w = Width - pad * 2, h = MapH - T.Dpi(12), ty = y + T.Dpi(6); using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, 0, y, Width, MapH); using (var p = new Pen(t.Border)) g.DrawLine(p, 0, y, Width, y); long dur = E.P.Dur; if (dur <= 0) return; double k = w / (double)dur; int last = int.MinValue; Color lc = Color.Empty;
            foreach (var c in E.P.Main.Clips) { int a = pad + (int)(c.Start * k), z = pad + (int)(c.End * k); if (z <= last) continue; a = Math.Max(a, last == int.MinValue ? a : last); var col = E.Sel.Contains(c.Id) ? t.Accent : Kit.Mix(BackColor, Tint(c), .62); using (var b = new SolidBrush(col)) g.FillRectangle(b, a, ty, Math.Max(1, z - a - (z - a > 3 ? 1 : 0)), h); last = z; }
            if (E.Edition != Edition.Cuts) foreach (var tr in E.P.Tracks) if (tr != E.P.Main) foreach (var c in tr.Clips) using (var b = new SolidBrush(Color.FromArgb(200, Tint(c)))) g.FillRectangle(b, pad + (int)(c.Start * k), tr.Video ? ty - T.Dpi(2) : ty + h, Math.Max(1, (int)(c.Dur * k)), T.Dpi(2));
            long va = Math.Max(0, At(HeadW)), vb = Math.Min(dur, At(Width)); if (vb > va && (va > 0 || vb < dur)) using (var p = new Pen(Color.FromArgb(210, t.Text), T.Dpi(1))) using (var path = Theme.RoundRect(new RectangleF(pad + (int)(va * k), ty - T.Dpi(3), Math.Max(T.Dpi(6), (int)((vb - va) * k)), h + T.Dpi(6)), T.Dpi(3))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawPath(p, path); g.SmoothingMode = SmoothingMode.None; } using (var b = new SolidBrush(t.Accent)) g.FillRectangle(b, pad + (int)(E.Now * k) - T.Dpi(1), y + 2, T.Dpi(2), MapH - 4);
        }
    }
    static class RectX { public static int H(this Rectangle r) => r.Height; }
}
