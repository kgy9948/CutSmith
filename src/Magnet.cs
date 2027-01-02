// 자석(가장자리에 달라붙기)과 타임라인 위의 휠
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
        /// <summary>다듬은 클립 바로 옆에 남은 아주 좁은 빈자리를 없앤다 (본편). 벌써 기록하는 중에 부른다</summary>
        public void EatGap(long id, long tol) { int i = P.Main.Clips.FindIndex(c => c.Id == id); if (i < 0) return; for (int k = i + 1; k >= i - 1; k -= 2) if (k >= 0 && k < P.Main.Clips.Count && IsBlank(P.Main.Clips[k]) && P.Main.Clips[k].Dur < tol) { P.Main.Clips.RemoveAt(k); Pack(); } }
    }
    public sealed partial class TimelineView
    {
        // ── 자석 ──
        static readonly long[] Edge0 = { 0 }; long _holdS = long.MinValue, _holdO; string _holdW; long _snapAt = -1, _now0; static bool _snapTold;
        /// <summary>지금 달라붙은 곳 (없으면 -1) 과 그 이름</summary>
        public long SnapAt => _snapAt; public string SnapWhat => _snapAt < 0 ? null : _holdW; static bool AltKey => (ModifierKeys & Keys.Alt) != 0; void SnapOff() { _snapAt = -1; _holdS = long.MinValue; _snap = null; }
        /// <summary>t 를 가까운 가장자리로. off: 함께 맞춰 볼 자리들(클립의 앞 · 뒤). 잡은 것은 조금 더 멀어져야 놓는다</summary>
        long Magnet(long t, long[] off, Func<Clip, bool> skip, bool now, int near, int far)
        {
            _snapAt = -1; if (AltKey) { _holdS = long.MinValue; return t; } long tol = (long)(T.Dpi(near) / K), rel = (long)(T.Dpi(far) / K);
            if (_holdS != long.MinValue && Array.IndexOf(off, _holdO) >= 0 && Math.Abs(t + _holdO - _holdS) <= rel) { _snapAt = _holdS; return _holdS - _holdO; }
            _holdS = long.MinValue; long best = tol + 1; foreach (long o in off)
            {
                long x = t + o; void Try(long s, string what) { long d = Math.Abs(s - x); if (d < best) { best = d; _holdS = s; _holdO = o; _holdW = what; } }
                foreach (var tr in E.P.Tracks) if (E.Edition != Edition.Cuts || tr == E.P.Main) foreach (var c in tr.Over(x - tol, x + tol + 1)) if (!skip(c)) { Try(c.Start, "s"); Try(c.End, "e"); }
                Try(0, "처음"); if (E.P.Cur.A >= 0) Try(E.P.Cur.A, "표시한 구간"); if (E.P.Cur.B >= 0) Try(E.P.Cur.B, "표시한 구간"); foreach (var m in E.P.Markers) Try(m.T, string.IsNullOrEmpty(m.Name) ? "표시" : m.Name); if (now) Try(_now0, "지금 선");
            }
            if (_holdS == long.MinValue) return t; if (_holdW == "s" || _holdW == "e") _holdW = NameAt(_holdS, skip); _snapAt = _holdS;
            if (!_snapTold && _drag != Hit.Ruler && _drag != Hit.Empty) { _snapTold = true; if (!Kit.GetBool("hint.snap", false)) { Kit.Set("hint.snap", true); E.Say(Keymap.Fill(I18n.T("가장자리에 달라붙었습니다. Alt 를 누르는 동안은 떨어지고, 자석 단추로 끌 수 있습니다."))); } } return _holdS - _holdO;
        }
        string NameAt(long s, Func<Clip, bool> skip) { foreach (var tr in E.P.Tracks) foreach (var c in tr.Over(s - 1, s + 1)) if (!skip(c) && (c.Start == s || c.End == s) && !Ed.IsBlank(c)) { string n = c.Type == "title" ? (c.Text?.Text ?? "").Replace('\n', ' ') : c.Name; return I18n.F(c.Start == s ? "{0} · 시작" : "{0} · 끝", string.IsNullOrEmpty(n) ? I18n.T("클립") : n.Length > 18 ? n.Substring(0, 17) + "…" : n); } return I18n.T("이음매"); }
        long SnapTo(long t, Clip self, out string what)
        {
            what = null; if (!Prefs.Snap) { _snapAt = -1; return t; } bool trim = self != null && (_drag == Hit.Head || _drag == Hit.Tail), main = trim && E.P.Main.Clips.Contains(self); long from = !trim ? long.MinValue : _drag == Hit.Head ? self.Start : self.End;
            long r = Magnet(t, Edge0, c => c.Id == self?.Id || main && E.P.Main.Clips.Contains(c) || trim && (c.Start == from || c.End == from), !trim || _now0 != from, 8, 12); if (_snapAt >= 0) what = "s"; return r;   // 본편을 다듬으면 뒤가 함께 움직이므로 본편의 이음매는 표적이 아니다
        }
        /// <summary>끄는 클립(여럿이면 모두)의 앞뒤를 함께 맞춰 본다</summary>
        // Named labels take precedence over a nearby seam or held playhead.
        bool SnapLabel(long start, long[] edges, out long result)
        {
            result = start;
            if (!Prefs.Snap || AltKey) return false;
            long best = (long)(T.Dpi(12) / K) + 1;
            Marker hit = null;
            long edge = 0;
            foreach (var marker in E.P.Markers)
            {
                if (string.IsNullOrWhiteSpace(marker.Name)) continue;
                foreach (long offset in edges)
                {
                    if (marker.T < offset) continue;
                    long dist = Math.Abs(start + offset - marker.T);
                    if (dist >= best) continue;
                    hit = marker;
                    edge = offset;
                    best = dist;
                }
            }
            if (hit == null) return false;
            _snapAt = _holdS = hit.T;
            _holdO = edge;
            _holdW = hit.Name;
            result = hit.T - edge;
            return true;
        }

        long SnapClip(long st)
        {
            if (!Prefs.Snap) { _snapAt = -1; return st; } var mv = E.Sel.Count > 1 && E.Sel.Contains(_dClip.Id) ? E.SelClips.Where(c => !E.P.Main.Clips.Contains(c)).Take(30).ToList() : new List<Clip> { _dClip }; var off = new List<long> { 0, _dClip.Dur }; foreach (var c in mv) { off.Add(c.Start - _dClip.Start); off.Add(c.End - _dClip.Start); }
            var edges = off.Distinct().ToArray();
            if (SnapLabel(st, edges, out long label)) return label;
            var ids = new HashSet<long>(mv.Select(c => c.Id)) { _dClip.Id }; return Magnet(st, edges, c => ids.Contains(c.Id), true, 8, 12);
        }
        /// <summary>지금 선을 옮길 때: 이음매 · 표시에 살짝 걸린다</summary>
        long SnapLine(long t) => Prefs.SnapLine ? Magnet(t, Edge0, c => false, false, 5, 7) : t;
        void PaintSnap(Graphics g)
        {
            if (_snapAt < 0 || _drag == Hit.None && !_free && _drop < 0) return; var t = T.Cur; int x = X(_snapAt); var col = Theme.C(0xFFC83C); g.SmoothingMode = SmoothingMode.None; bool line = _drag == Hit.Ruler || _drag == Hit.Empty; using (var p = new Pen(col, T.Dpi(2))) g.DrawLine(p, x, RulerH, x, Height - MapH); string s = _holdW == "처음" || _holdW == "표시한 구간" || _holdW == "표시" || _holdW == "지금 선" ? I18n.T(_holdW) : _holdW;
            var sz = TextRenderer.MeasureText(g, s, t.Small, Size, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); int w = sz.Width + T.Dpi(14), h = sz.Height + T.Dpi(5); var r = new Rectangle(Math.Max(HeadW + 2, Math.Min(Width - w - 2, line ? x + T.Dpi(8) : x - w / 2)), RulerH + T.Dpi(3), w, h); g.SmoothingMode = SmoothingMode.AntiAlias; using (var q = Theme.RoundRect(r, h / 2f)) using (var b = new SolidBrush(col)) g.FillPath(b, q); g.SmoothingMode = SmoothingMode.None; TextRenderer.DrawText(g, s, t.Small, r, Color.FromArgb(40, 30, 0), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        // ── 휠 ──
        /// <summary>휠이 하는 일의 이름. 차례는 저장되는 값과 같다</summary>
        public static readonly string[] WheelDo = { "시간 옮기기", "시간 크게 옮기기", "크게 · 작게 보기", "트랙 위아래로", "한 장씩", "트랙 높이", "아무것도 안 함" };
        public static readonly string[] WheelKey = { "휠", "Ctrl + 휠", "Shift + 휠", "Alt + 휠", "Ctrl + Shift + 휠" };
        static readonly int[] WheelDef = { 0, 2, 1, 3, 5 };
        /// <summary>다른 편집기에서 쓰던 손버릇대로 (이름, 휠 · Ctrl · Shift · Alt · Ctrl+Shift)</summary>
        public static readonly KeyValuePair<string, int[]>[] WheelSets = { new KeyValuePair<string, int[]>("CutSmith", WheelDef), new KeyValuePair<string, int[]>("Premiere Pro", new[] { 0, 3, 5, 2, 6 }), new KeyValuePair<string, int[]>("DaVinci Resolve", new[] { 3, 0, 5, 2, 6 }), new KeyValuePair<string, int[]>("Vegas Pro", new[] { 2, 3, 0, 4, 5 }), new KeyValuePair<string, int[]>("CapCut", new[] { 3, 2, 1, 0, 5 }) };
        public static int WheelOf(int k) { int v = (int)Kit.GetNum("wheel." + k, WheelDef[k]); return v < 0 || v >= WheelDo.Length ? WheelDef[k] : v; } public static void WheelSet(int k, int v) => Kit.Set("wheel." + k, v);
        /// <summary>도움말에 적는 한 줄</summary>
        public static string WheelText => I18n.T("타임라인 위에서") + "   " + string.Join("  ·  ", WheelKey.Select((k, i) => I18n.T(k) + ": " + I18n.T(WheelDo[WheelOf(i)])));
        /// <summary>풍선말의 (Ctrl+휠) 을 지금 정한 키로. 크게 · 작게 보는 휠이 없으면 괄호를 뺀다</summary>
        public static string ZoomTip(string s) { int k = Enumerable.Range(0, 5).Where(i => WheelOf(i) == 2).DefaultIfEmpty(-1).First(); int a = s.IndexOf("(Ctrl+", StringComparison.Ordinal); if (a < 0 || k == 1) return s; return k < 0 ? s.Substring(0, a).TrimEnd() : s.Replace("Ctrl+", new[] { "", "Ctrl+", "Shift+", "Alt+", "Ctrl+Shift+" }[k]); }
        int _whAct = -1, _whX; double _whD, _whF; readonly System.Diagnostics.Stopwatch _whT = System.Diagnostics.Stopwatch.StartNew(); public int WheelRuns;
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (e is HandledMouseEventArgs he) he.Handled = true; var k = ModifierKeys; bool c = (k & Keys.Control) != 0, s = (k & Keys.Shift) != 0, a = (k & Keys.Alt) != 0; int act = WheelOf(c && s ? 4 : c ? 1 : s ? 2 : a ? 3 : 0); if (e.X < HeadW && !c && !a) act = 3;
            if (!Kit.GetBool("hint.wheel", false)) { Kit.Set("hint.wheel", true); E.Say(I18n.F("Ctrl + 휠: {0} · Shift + 휠: {1} · Alt + 휠: {2}. 설정 › 화면에서 바꿀 수 있습니다.", I18n.T(WheelDo[WheelOf(1)]), I18n.T(WheelDo[WheelOf(2)]), I18n.T(WheelDo[WheelOf(3)]))); }
            Wheel(act, e.Delta, e.X);
        }
        /// <summary>잇달아 온 것은 모아 한 번에 (다음 화면 차례에) 한다</summary>
        void Wheel(int act, double d, int x) { if (act != _whAct) { WheelNow(); _whF = 0; } _whAct = act; _whX = x; _whD += d; if (_whT.ElapsedMilliseconds >= 12) WheelNow(); }
        void WheelNow()
        {
            if (_whD == 0) return; double n = _whD / 120; _whD = 0; WheelRuns++; switch (_whAct)
            {
                case 0: case 1: { double px = n * T.Dpi(Prefs.FixedNow ? 70 : 90) * (_whAct == 1 ? 4 : 1); if (Prefs.FixedNow) { E.Pause(); E.Seek(E.Now - (long)(px / K)); } else { _view -= (long)(px / K); Bound(); Invalidate(); } break; }
                case 2: Zoom(Math.Pow(1.25, n), _whX); break;
                case 3: if (_maxY > 0) { _scrollY -= (int)(n * T.Dpi(40)); Rows(); Invalidate(); } break;
                case 4: { _whF += n; int f = (int)_whF; if (f != 0) { _whF -= f; E.Step(-f); } break; }
                case 5: if (E.Edition != Edition.Cuts) { RowScale = _rowK * Math.Pow(1.12, n); RowChanged?.Invoke(_rowK); } break;
            }
            _whT.Restart();
        }
#if !LINUX
        /// <summary>옆으로 굴리는 휠 · 터치패드</summary>
        protected override void WndProc(ref Message m) { if (m.Msg == 0x20E) { int d = (short)((long)m.WParam >> 16); var p = PointToClient(Cursor.Position); Wheel(0, -d, p.X); m.Result = (IntPtr)1; return; } base.WndProc(ref m); }
#endif
    }
}
