// 글로 자르기: 받아 적은 말을 글처럼 놓고, 낱말을 지우면 영상도 잘린다. 낱말은 원본 파일의 시각으로 기억하므로 클립을 옮기거나 잘라도 글이 따라오고, 지운 낱말은 줄이 그어진 채 남아 다시 살릴 수 있다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>원본 파일마다 받아 적은 낱말 (원본 시각). 앱 자료 폴더에 작은 글 파일로 남아 프로젝트를 다시 열어도 그대로 쓴다</summary>
    public static class WordBook
    {
        public sealed class W { public long A, B; public string S; public bool First; }
        static readonly Dictionary<string, List<W>> _b = new Dictionary<string, List<W>>(); static string FileOf(string key) => Path.Combine(Kit.DataDir, "words", key + ".txt");
        public static List<W> Of(Media m) { if (m == null || m.Audio == 0) return Empty; string k = Cache.Key(m.Path); if (k == null) return Empty; if (_b.TryGetValue(k, out var l)) return l; l = new List<W>(); try { if (File.Exists(FileOf(k))) foreach (var s in File.ReadAllLines(FileOf(k), Encoding.UTF8)) { var q = s.Split(new[] { '\t' }, 4); if (q.Length == 4) l.Add(new W { A = long.Parse(q[0], CultureInfo.InvariantCulture), B = long.Parse(q[1], CultureInfo.InvariantCulture), First = q[2] == "1", S = q[3] }); } } catch (Exception e) { Kit.Log("받아 적은 글: " + e.Message); l.Clear(); } return _b[k] = l; } static readonly List<W> Empty = new List<W>();
        /// <summary>[a, b) 에서 새로 받아 적은 낱말로 바꾼다</summary>
        public static void Set(Media m, long a, long b, IEnumerable<W> ws) { string k = Cache.Key(m.Path); if (k == null) return; var l = Of(m).Where(w => (w.A + w.B) / 2 < a || (w.A + w.B) / 2 >= b).Concat(ws).OrderBy(w => w.A).ToList(); _b[k] = l; try { Directory.CreateDirectory(Path.GetDirectoryName(FileOf(k))); File.WriteAllLines(FileOf(k), l.Select(w => w.A.ToString(CultureInfo.InvariantCulture) + "\t" + w.B.ToString(CultureInfo.InvariantCulture) + "\t" + (w.First ? "1" : "0") + "\t" + Regex.Replace(w.S, @"[\t\r\n]", " ")), new UTF8Encoding(false)); } catch (Exception e) { Kit.Log("받아 적은 글: " + e.Message); } }
    }
    /// <summary>화면에 놓이는 토막: 낱말, 쉬는 곳, 잘려 나간 낱말</summary>
    public sealed class Token { public int Kind; public string S; public long A, B; public bool Para; public Media M; public long Sa, Sb; public long Left; }   // Kind 0 낱말 · 1 쉬는 곳 · 2 잘린 낱말 / A · B 타임라인, Sa · Sb 원본 시각 / Left: 잘린 낱말 바로 앞 클립

    public sealed partial class Ed
    {
        bool Audible(Clip c) => c != null && !c.Mute && P.HasAudio(c);
        /// <summary>타임라인의 한 순간에 들리는 말이 어느 원본의 몇 초인지</summary>
        bool Heard(Seq q, long t, int cam, out Media m, out long src, int depth = 0)
        {
            m = null; src = 0; if (q == null || depth > 8) return false; var ts = cam >= 0 && cam < q.Cams.Count ? new List<Track> { q.Cams[cam] } : q.Tracks.Where(x => !x.Mute).OrderByDescending(x => x == q.Main).ToList(); foreach (var tr in ts) { var c = tr.At(t); if (!Audible(c)) continue; long s = SrcAt(c, t); if (c.Type == "seq") { if (Heard(P.SeqOf(c), s, c.AAngle, out m, out src, depth + 1)) return true; continue; } if (c.Rev) continue; m = P.MediaOf(c); src = s; if (m != null) return true; } return false;
        }
        /// <summary>받아 적은 낱말(타임라인 시각)을 원본마다 나눠 기억한다. [a, b) 는 들은 구간</summary>
        public int Remember(List<Speech.Word> ws, long a, long b)
        {
            var got = new Dictionary<int, List<WordBook.W>>(); foreach (var w in ws) { if (!Heard(P.Cur, (w.A + w.B) / 2, -1, out var m, out long s)) continue; double sp = 1; var c = P.Main.At((w.A + w.B) / 2); if (c != null && c.Type != "seq" && c.Media == m.Id) sp = c.Speed; long half = (long)((w.B - w.A) * sp / 2); if (!got.TryGetValue(m.Id, out var l)) got[m.Id] = l = new List<WordBook.W>(); l.Add(new WordBook.W { A = Math.Max(0, s - half), B = s + half, S = w.S.Trim(), First = w.First }); }
            foreach (var m in P.Media.Where(x => x.Audio > 0)) { var l = got.TryGetValue(m.Id, out var g) ? g : new List<WordBook.W>(); foreach (var r in Reach(P.Cur, m.Id, a, b, 0)) WordBook.Set(m, r.Key, r.Value, l.Where(w => (w.A + w.B) / 2 >= r.Key && (w.A + w.B) / 2 < r.Value)); } return got.Values.Sum(l => l.Count);
        }
        /// <summary>[a, b) 에서 들리는 원본의 구간들</summary>
        IEnumerable<KeyValuePair<long, long>> Reach(Seq q, int media, long a, long b, int depth) { if (q == null || depth > 8) yield break; foreach (var c in q.Tracks.SelectMany(t => t.Over(a, b))) { if (!Audible(c) || c.Rev) continue; long x = SrcAt(c, Math.Max(a, c.Start)), y = SrcAt(c, Math.Min(b, c.End)); if (c.Type == "seq") foreach (var r in Reach(P.SeqOf(c), media, x, y, depth + 1)) yield return r; else if (c.Media == media) yield return new KeyValuePair<long, long>(x, y); } }

        /// <summary>쉬는 곳으로 보여 줄 가장 짧은 틈</summary>
        const long Rest = En.TPS * 7 / 10;
        void Gather(Seq q, long a, long b, Func<long, long> map, int cam, List<Token> to, int depth)
        {
            if (q == null || depth > 8) return; var ts = cam >= 0 && cam < q.Cams.Count ? new List<Track> { q.Cams[cam] } : q.Tracks.Where(t => !t.Mute).ToList(); foreach (var t in ts) foreach (var c in t.Over(a, b))
                {
                    if (!Audible(c) || c.Rev) continue; long x = Math.Max(a, c.Start), y = Math.Min(b, c.End), sx = SrcAt(c, x), sy = SrcAt(c, y); long Back(long s) => map(c.Start + (long)((s - c.In) / c.Speed)); if (c.Type == "seq") { Gather(P.SeqOf(c), sx, sy, Back, c.AAngle, to, depth + 1); continue; } var m = P.MediaOf(c); var l = WordBook.Of(m); int i = l.Count == 0 ? 0 : Lower(l, sx - En.TPS * 3); for (; i < l.Count && l[i].A < sy; i++) { var w = l[i]; long mid = (w.A + w.B) / 2; if (mid < sx || mid >= sy) continue; to.Add(new Token { S = w.S, A = Back(Math.Max(w.A, sx)), B = Back(Math.Min(w.B, sy)), Para = w.First, M = m, Sa = w.A, Sb = w.B }); }
                }
        }
        static int Lower(List<WordBook.W> l, long a) { int lo = 0, hi = l.Count; while (lo < hi) { int m = (lo + hi) / 2; if (l[m].A < a) lo = m + 1; else hi = m; } return lo; }
        /// <summary>지금 타임라인을 글로: 낱말, 쉬는 곳, 클립 사이에서 잘려 나간 낱말</summary>
        public List<Token> Script_()
        {
            var ws = new List<Token>(); Gather(P.Cur, 0, P.Dur, t => t, -1, ws, 0); ws = ws.OrderBy(w => w.A).ThenBy(w => w.Sa).ToList(); for (int i = 1; i < ws.Count; i++) if (ws[i].M == ws[i - 1].M && ws[i].Sa == ws[i - 1].Sa && Math.Abs(ws[i].A - ws[i - 1].A) < En.TPS / 20) ws.RemoveAt(i--);   // 소리를 떼어 낸 클립이 겹쳐 같은 말이 두 번 나올 때
            var cut = new List<Token>(); var mc = P.Main.Clips; for (int i = 0; i + 1 < mc.Count; i++) { if (!Gap(mc[i], mc[i + 1], out long a, out long b)) continue; var m = P.MediaOf(mc[i]); foreach (var w in WordBook.Of(m)) { long mid = (w.A + w.B) / 2; if (mid >= a && mid < b) cut.Add(new Token { Kind = 2, S = w.S, A = mc[i].End, B = mc[i].End, Para = w.First, M = m, Sa = w.A, Sb = w.B, Left = mc[i].Id }); } }
            var r = new List<Token>(); int k = 0; Token last = null; foreach (var w in ws) { while (k < cut.Count && cut[k].A <= w.A + En.TPS / 50) r.Add(cut[k++]); long from = last?.B ?? 0; if (w.A - from >= Rest) r.Add(new Token { Kind = 1, S = ((w.A - from) / (double)En.TPS).ToString("0.0", CultureInfo.InvariantCulture), A = from, B = w.A, M = w.M }); r.Add(w); last = w; } while (k < cut.Count) r.Add(cut[k++]); return r;
        }
        /// <summary>두 클립 사이에서 같은 원본의 가운데가 잘려 나갔는가 (60초까지)</summary>
        bool Gap(Clip x, Clip y, out long a, out long b) { a = b = 0; if (x.Type != "video" || y.Type != "video" || x.Media != y.Media || x.Rev || y.Rev || x.Speed != y.Speed || x.Mute || y.Mute) return false; a = x.In + x.SrcLen; b = y.In; return b - a > En.TPS / 30 && b - a < En.TPS * 60; }
        /// <summary>자를 자리를 앞뒤 60ms 안에서 가장 조용한 곳으로 옮긴다. 낱말이 반쯤 잘리거나 딸깍 소리가 나지 않게</summary>
        long Quiet(long t, long lo, long hi) { if (!Heard(P.Cur, Math.Min(t, Math.Max(0, P.Dur - 1)), -1, out var m, out long s)) return t; var w = Cache.WaveNow(m); if (w == null) return t; long cell = En.TPS / 100, best = t; double bv = 1e9; for (int d = -6; d <= 6; d++) { long at = t + d * cell; int i = (int)((s + d * cell) / cell); if (at < lo || at > hi || i < 0 || i >= w.N) continue; double v = Math.Max(-w.Lo(i), w.Hi(i)) + Math.Abs(d) * .25; if (v < bv) { bv = v; best = at; } } return best; }
        /// <summary>고른 토막들이 차지하는 시간. 이어진 것은 하나로 묶고, 쉬는 곳은 조금 남긴다</summary>
        public List<KeyValuePair<long, long>> SpansOf(List<Token> all, IEnumerable<int> pick)
        {
            var r = new List<KeyValuePair<long, long>>(); var l = pick.Where(i => i >= 0 && i < all.Count && all[i].Kind < 2).OrderBy(i => i).ToList(); var live = Enumerable.Range(0, all.Count).Where(i => all[i].Kind < 2).ToList(); for (int q = 0; q < l.Count;)
            {
                int z = q, p0 = live.IndexOf(l[q]); while (z + 1 < l.Count && live.IndexOf(l[z + 1]) == p0 + (z + 1 - q)) z++; var f = all[l[q]]; var e = all[l[z]]; long lo = p0 > 0 ? all[live[p0 - 1]].B : 0; int p1 = live.IndexOf(l[z]); var nx = p1 + 1 < live.Count ? all[live[p1 + 1]] : null; long a = f.A, b = nx == null ? e.B : nx.Kind == 1 ? Math.Min(nx.B, e.B + En.TPS / 20) : Math.Max(e.B, nx.A); if (f.Kind == 1) a = Math.Min(f.B, f.A + En.TPS * 12 / 100); if (e.Kind == 1) b = Math.Max(a, e.B - En.TPS * 8 / 100);
                a = P.Snap(Quiet(a, Math.Max(lo, a - En.TPS / 16), a + En.TPS / 16)); b = P.Snap(Quiet(b, b - En.TPS / 16, nx == null ? P.Dur : b + En.TPS / 16)); if (b - a >= P.Frame) r.Add(new KeyValuePair<long, long>(a, b)); q = z + 1;
            }
            return r;
        }
        /// <summary>고른 낱말과 쉬는 곳을 영상에서 잘라 낸다</summary>
        public int CutTokens(List<Token> all, IEnumerable<int> pick) { Pause(); if (P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀어 주세요.")); return 0; } var r = SpansOf(all, pick); long end = P.Main.End; r = r.Where(x => x.Key < end).Select(x => new KeyValuePair<long, long>(x.Key, Math.Min(x.Value, end))).ToList(); if (r.Count == 0) return 0; long to = r[0].Key; RemoveRanges(r, "글로 자르기"); Seek(Math.Min(to, P.Dur)); return r.Count; }
        /// <summary>잘려 나간 낱말을 되살린다. 그 낱말이 있던 부분의 영상과 소리가 제자리로 돌아온다</summary>
        public int BringBack(List<Token> all, IEnumerable<int> pick)
        {
            Pause(); if (P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀어 주세요.")); return 0; } var l = pick.Where(i => i >= 0 && i < all.Count && all[i].Kind == 2).OrderBy(i => i).ToList(); if (l.Count == 0) return 0; int n = 0; long at = 0; Do("낱말 되살리기", () =>
            {
                foreach (var g in l.GroupBy(i => all[i].Left).Reverse())
                {
                    var x = P.Find(g.Key, out _); int ix = P.Main.Clips.IndexOf(x); if (x == null || ix < 0 || ix + 1 >= P.Main.Clips.Count || !Gap(x, P.Main.Clips[ix + 1], out long a, out long b)) continue; var y = P.Main.Clips[ix + 1]; var all0 = Enumerable.Range(0, all.Count).Where(i => all[i].Kind == 2 && all[i].Left == g.Key).ToList(); var sel = g.ToList(); long pos = x.End; int put = ix + 1;
                    for (int q = 0; q < sel.Count;) { int z = q; while (z + 1 < sel.Count && all0.IndexOf(sel[z + 1]) == all0.IndexOf(sel[z]) + 1) z++; int i0 = all0.IndexOf(sel[q]), i1 = all0.IndexOf(sel[z]); long sa = i0 == 0 ? a : Math.Max(a, all[sel[q]].Sa), sb = i1 == all0.Count - 1 ? b : Math.Min(b, all[all0[i1 + 1]].Sa); long d = Math.Max(P.Frame, P.Snap((long)((sb - sa) / x.Speed))); var c = x.Copy(P.NextId++); foreach (var p in c.Params) if (p.Animated) { p.V = p.At(x.Dur); p.K = null; } c.In = sa; c.Dur = d; if (c.In + c.SrcLen > b && i1 == all0.Count - 1) c.Dur = Math.Max(P.Frame, P.FrameT(P.FrameAt((long)((b - sa) / x.Speed) + P.Frame / 50))); c.TIn = c.TOut = ""; c.TInDur = c.TOutDur = 0; c.AIn = c.AOut = c.VIn = c.VOut = 0; c.MIn = c.MOut = 0; InsertMain(new List<Clip> { c }, put++); n += z - q + 1; if (at == 0) at = c.Start; q = z + 1; }
                    var ends = P.Main.Clips; for (int i = Math.Max(0, ix); i + 1 < ends.Count && i <= put;) { var u = ends[i]; var v = ends[i + 1]; if (Through(u, v)) { u.Dur += v.Dur; u.AOut = v.AOut; u.VOut = v.VOut; u.TOut = v.TOut; u.TOutDur = v.TOutDur; ends.RemoveAt(i + 1); put--; } else i++; }
                }
            }); if (n > 0) Seek(at); return n;
        }
        static readonly Regex Mark = new Regex(@"[^\w가-힣]"); public static bool IsFiller(string s) { s = Mark.Replace(s, "").ToLowerInvariant(); return s != "" && Filler.Contains(s); }
    }

    /// <summary>글을 보여 주고 고르는 판</summary>
    public sealed class WordView : Control
    {
        readonly Ed E; List<Token> _t = new List<Token>(); Rectangle[] _r = new Rectangle[0]; readonly List<KeyValuePair<int, long>> _para = new List<KeyValuePair<int, long>>(); int _sy, _h, _a = -1, _z = -1, _cur = -1, _hot = -1; bool _drag; HashSet<int> _marks = new HashSet<int>(); string _find = ""; long _stamp = -1; int _w;
        public WordView(Ed e) { E = e; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = T.Cur.Window; Font = new Font(T.Cur.Font.FontFamily, T.Cur.Font.Size * 1.12f); Cursor = Cursors.IBeam; Dock = DockStyle.Fill; E.Changed += Re; E.NowChanged += Nw; Re(); }
        protected override void Dispose(bool d) { E.Changed -= Re; E.NowChanged -= Nw; if (d) Font.Dispose(); base.Dispose(d); }
        public List<Token> Tokens => _t; public Action Picked; public bool Dead => _t.Count == 0;
        public List<int> Selected => _marks.Count > 0 ? _marks.OrderBy(x => x).ToList() : _a < 0 ? new List<int>() : Enumerable.Range(Math.Min(_a, _z), Math.Abs(_a - _z) + 1).Where(i => i < _t.Count).ToList();
        public void Select(int a, int z) { _marks.Clear(); _a = a; _z = z; Show_(z); Invalidate(); Picked?.Invoke(); } public void Mark(IEnumerable<int> l) { _marks = new HashSet<int>(l); if (_marks.Count > 0) Show_(_marks.Min()); Invalidate(); Picked?.Invoke(); }
        void Re() { if (IsDisposed || E.Stamp == _stamp && _t.Count > 0) return; _stamp = E.Stamp; Reload(); } public void Reload() { _t = E.Script_(); _marks.Clear(); if (_a >= _t.Count) _a = _z = _t.Count - 1; else if (_a != _z) _z = _a = Math.Min(_a, _z); _w = 0; Nw(); Invalidate(); Picked?.Invoke(); }
        void Nw() { if (IsDisposed) return; int c = -1; for (int i = 0; i < _t.Count; i++) if (_t[i].Kind < 2 && _t[i].A <= E.Now && _t[i].B > E.Now) { c = i; break; } if (c == _cur) return; _cur = c; if (E.Playing && c >= 0) Show_(c); Invalidate(); }
        void Show_(int i) { if (i < 0) return; Lay(); if (i >= _r.Length) return; var r = _r[i]; if (r.Y - _sy < 0) _sy = r.Y - T.Dpi(10); else if (r.Bottom - _sy > Height) _sy = r.Bottom - Height + T.Dpi(30); Clamp(); } void Clamp() => _sy = Math.Max(0, Math.Min(_sy, _h - Height + T.Dpi(16)));
        int Row => T.Fh(30); int Left_ => T.Dpi(76);
        void Lay()
        {
            if (_w == Width && _r.Length == _t.Count) return; _w = Width; _r = new Rectangle[_t.Count]; _para.Clear(); int x = Left_, y = T.Dpi(10), row = Row, right = Width - T.Dpi(22); string said = ""; using (var g = CreateGraphics()) for (int i = 0; i < _t.Count; i++)
                {
                    var t = _t[i]; bool para = i == 0 || t.Kind == 0 && t.Para && Regex.IsMatch(said, @"[.?!。？！…]$") || t.Kind == 0 && _t[i - 1].Kind == 1 && _t[i - 1].B - _t[i - 1].A > En.TPS * 3 / 2 || t.Kind != 2 && _t[i - 1].M != t.M && t.M != null; if (t.Kind != 1) said = t.S; if (para) { if (i > 0) { y += row + T.Dpi(6); x = Left_; } _para.Add(new KeyValuePair<int, long>(y, t.A)); }
                    int w = TextRenderer.MeasureText(g, t.S, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + T.Dpi(t.Kind == 1 ? 22 : 8); if (x + w > right && x > Left_) { x = Left_; y += row; } _r[i] = new Rectangle(x, y, w, row - T.Dpi(3)); x += w;
                }
            _h = y + row; Clamp();
        }
        int At(Point p) { Lay(); p.Y += _sy; int best = -1; double bd = 1e9; for (int i = 0; i < _r.Length; i++) { var r = _r[i]; if (r.Contains(p)) return i; if (p.Y < r.Y || p.Y > r.Bottom + T.Dpi(3)) continue; double d = p.X < r.X ? r.X - p.X : p.X - r.Right; if (d < bd) { bd = d; best = i; } } return best; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); int i = At(e.Location); if (i < 0 || e.Button != MouseButtons.Left) return; _marks.Clear(); if ((ModifierKeys & Keys.Shift) != 0 && _a >= 0) _z = i; else { _a = _z = i; E.Pause(); E.Seek(_t[i].A); } _drag = true; Invalidate(); Picked?.Invoke(); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) { int i = At(e.Location); if (i >= 0 && i != _z) { _z = i; Invalidate(); Picked?.Invoke(); } if (e.Y < 0 || e.Y > Height) { _sy += e.Y < 0 ? -T.Dpi(12) : T.Dpi(12); Clamp(); } } else { Lay(); var p = new Point(e.X, e.Y + _sy); int h = Array.FindIndex(_r, r => r.Contains(p)); if (h != _hot) { _hot = h; Invalidate(); } } }
        protected override void OnMouseUp(MouseEventArgs e) => _drag = false; protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { int i = At(e.Location); if (i < 0) return; int a = i, z = i; while (a > 0 && !Regex.IsMatch(_t[a - 1].S, @"[.?!。？！…]$") && !(_t[a - 1].Kind == 1)) a--; while (z + 1 < _t.Count && !Regex.IsMatch(_t[z].S, @"[.?!。？！…]$") && _t[z + 1].Kind != 1) z++; _drag = false; Select(a, z); }   // 한 문장
        protected override void OnMouseWheel(MouseEventArgs e) { _sy -= e.Delta / 2; Clamp(); Invalidate(); } protected override bool IsInputKey(Keys k) => true;
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int n = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0; if (n != 0 && _t.Count > 0) { int i = Math.Max(0, Math.Min(_t.Count - 1, (_z < 0 ? 0 : _z) + n)); if (e.Shift) { _z = i; Show_(i); Invalidate(); Picked?.Invoke(); } else { Select(i, i); E.Pause(); E.Seek(_t[i].A); } e.Handled = true; }
            else if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back) { Cut(); e.Handled = true; } else if (e.KeyCode == Keys.Insert || e.KeyCode == Keys.Enter) { Back_(); e.Handled = true; } else if (e.Control && e.KeyCode == Keys.A) { Select(0, _t.Count - 1); e.Handled = true; } else if (Keymap.Is("play", e.KeyData)) { E.Toggle(); e.Handled = true; } base.OnKeyDown(e);
        }
        public void Cut() { var s = Selected; if (s.Count == 0) return; int at = s.Min(); int n = E.CutTokens(_t, s); if (n > 0) { _a = _z = Math.Min(at, _t.Count - 1); Show_(_a); Invalidate(); Picked?.Invoke(); } } public void Back_() { var s = Selected; if (s.Count == 0) return; int at = s.Min(); if (E.BringBack(_t, s) > 0) { _a = _z = Math.Min(at, _t.Count - 1); Show_(_a); Invalidate(); Picked?.Invoke(); } }
        /// <summary>글에서 찾아 다음 것을 고른다</summary>
        public bool Find(string s, bool next) { _find = Ed_(s); if (_find == "") { Invalidate(); return false; } int from = next ? Math.Max(_a, _z) + 1 : Math.Max(0, Math.Min(_a, _z)); for (int k = 0; k < _t.Count; k++) { int i = (from + k) % _t.Count; string acc = ""; for (int j = i; j < _t.Count && acc.Length < _find.Length + 20; j++) { if (_t[j].Kind == 1) continue; acc += Ed_(_t[j].S); if (j == i && acc == "") break; if (acc.StartsWith(_find) || j == i && acc.Contains(_find)) { Select(i, j); E.Pause(); E.Seek(_t[i].A); return true; } if (!_find.StartsWith(acc)) break; } } Invalidate(); return false; }
        static string Ed_(string s) => Regex.Replace(s ?? "", @"[^\w가-힣]", "").ToLowerInvariant();
        public Rectangle RectOf(int i) { Lay(); var r = _r[i]; r.Y -= _sy; return r; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Lay(); var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; if (_t.Count == 0) { TextRenderer.DrawText(g, I18n.T("'받아 적기' 를 누르면 말소리가 글로 나옵니다.\n낱말을 끌어 고르고 Delete 를 누르면 그만큼 영상이 잘립니다."), t.Font, new Rectangle(T.Dpi(24), T.Dpi(24), Width - T.Dpi(48), Height), t.SubText, TextFormatFlags.WordBreak); return; }
            foreach (var p in _para) if (p.Key + Row > _sy && p.Key < _sy + Height) TextRenderer.DrawText(g, MediaList.Dur(p.Value), t.Small, new Rectangle(T.Dpi(12), p.Key - _sy, Left_ - T.Dpi(20), Row - T.Dpi(3)), t.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            int lo = Math.Min(_a, _z), hi = Math.Max(_a, _z); for (int i = 0; i < _t.Count; i++)
            {
                var r = _r[i]; r.Y -= _sy; if (r.Bottom < 0) continue; if (r.Y > Height) break; var k = _t[i]; bool sel = _marks.Count > 0 ? _marks.Contains(i) : _a >= 0 && i >= lo && i <= hi; if (sel) { using (var b = new SolidBrush(Kit.Mix(BackColor, t.Accent, .30))) g.FillRectangle(b, r); } else if (i == _cur) using (var pa = Theme.RoundRect(r, T.Dpi(5))) using (var b = new SolidBrush(Kit.Mix(BackColor, t.Accent, .16))) g.FillPath(b, pa); else if (i == _hot) using (var pa = Theme.RoundRect(r, T.Dpi(5))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, pa);
                if (k.Kind == 1) { var q = new Rectangle(r.X + T.Dpi(3), r.Y + T.Dpi(4), r.Width - T.Dpi(6), r.Height - T.Dpi(8)); using (var pa = Theme.RoundRect(q, q.Height / 2f)) using (var pn = new Pen(Kit.Mix(BackColor, t.Text, .25))) g.DrawPath(pn, pa); TextRenderer.DrawText(g, "⏸ " + k.S, t.Small, q, t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); continue; }
                bool fil = k.Kind == 0 && Ed.IsFiller(k.S); var col = k.Kind == 2 ? Kit.Mix(t.SubText, BackColor, .25) : fil ? t.Warn : t.Text; TextRenderer.DrawText(g, k.S, Font, r, col, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); if (k.Kind == 2) using (var pn = new Pen(col, T.Dpi(3) / 2f)) g.DrawLine(pn, r.X + T.Dpi(3), r.Y + r.Height / 2f, r.Right - T.Dpi(3), r.Y + r.Height / 2f);
            }
            if (_h > Height) { int bh = Math.Max(T.Dpi(24), Height * Height / _h), by = (int)((Height - bh) * (_sy / (double)Math.Max(1, _h - Height + T.Dpi(16)))); using (var b = new SolidBrush(Color.FromArgb(90, t.SubText))) g.FillRectangle(b, Width - T.Dpi(6), by, T.Dpi(4), bh); }
        }
    }
    /// <summary>글로 자르기 창</summary>
    public sealed class WordForm : ThemedForm
    {
        public static WordForm Open_; readonly Ed E; public readonly WordView V; readonly TInput _q; readonly Label _l; readonly TButton _go, _cut, _back, _fill, _rest; protected override bool ShowWithoutActivation => DevShot.On; public Action Listen;
        public WordForm(Ed e, Form owner, Action listen)
        {
            E = e; Owner = owner; Open_ = this; Listen = listen; var t = T.Cur; Text = I18n.T("글로 자르기"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true; MinimumSize = new Size(T.Dpi(440), T.Dpi(320)); ClientSize = new Size(T.Dpi(680), T.Dpi(520)); StartPosition = FormStartPosition.Manual; var wa = Screen.FromControl(owner).WorkingArea; Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, owner.Right - Width - T.Dpi(20))), Math.Max(wa.Top, owner.Top + T.Dpi(60)));
            V = new WordView(e); var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = t.Window, Padding = new Padding(T.Dpi(10), T.Dpi(6), T.Dpi(6), T.Dpi(2)) }; TButton B(string s, Action a, BtnKind k = BtnKind.Normal) { var b = new TButton(s, k) { Margin = new Padding(0, 0, T.Dpi(6), T.Dpi(6)) }; b.Click += (x, y) => { a(); V.Focus(); }; bar.Controls.Add(b); return b; }
            _go = B(V.Dead ? "받아 적기" : "다시 받아 적기", () => Listen?.Invoke(), V.Dead ? BtnKind.Primary : BtnKind.Normal); _cut = B("잘라 내기 (Delete)", V.Cut); _back = B("되살리기 (Enter)", V.Back_); _fill = B("군말 고르기", () => V.Mark(Enumerable.Range(0, V.Tokens.Count).Where(i => V.Tokens[i].Kind == 0 && Ed.IsFiller(V.Tokens[i].S)))); _rest = B("긴 침묵 고르기", () => V.Mark(Enumerable.Range(0, V.Tokens.Count).Where(i => V.Tokens[i].Kind == 1))); _q = new TInput { Width = T.Dpi(150), Margin = new Padding(0, 0, 0, T.Dpi(6)) }; Cue(_q.Box, I18n.T("글에서 찾기")); _q.Box.TextChanged += (s, a) => V.Find(_q.Box.Text, false); _q.Box.KeyDown += (s, a) => { if (a.KeyCode == Keys.Enter) { V.Find(_q.Box.Text, true); a.SuppressKeyPress = true; } }; bar.Controls.Add(_q);
            _l = new Label { Dock = DockStyle.Bottom, Height = T.Fh(28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = t.SubText, BackColor = t.Window, Padding = new Padding(T.Dpi(12), 0, 0, 0) }; Controls.Add(V); Controls.Add(bar); Controls.Add(_l); V.BringToFront(); V.Picked = Up; Up(); FormClosed += (s, a) => Open_ = null; Shown += (s, a) => V.Focus();
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l); static void Cue(TextBox b, string s) { b.HandleCreated += (x, y) => SendMessage(b.Handle, 0x1501, (IntPtr)1, s); if (b.IsHandleCreated) SendMessage(b.Handle, 0x1501, (IntPtr)1, s); }
        void Up() { if (IsDisposed || _l == null) return; var s = V.Selected; var ts = V.Tokens; int live = s.Count(i => ts[i].Kind < 2), dead = s.Count - live; if (!V.Dead && _go.Kind == BtnKind.Primary) { _go.Kind = BtnKind.Normal; _go.Text = I18n.T("다시 받아 적기"); _go.Fit(); _go.Invalidate(); } _cut.Enabled = live > 0; _back.Enabled = dead > 0; _fill.Enabled = ts.Any(k => k.Kind == 0 && Ed.IsFiller(k.S)); _rest.Enabled = ts.Any(k => k.Kind == 1); double sec = live == 0 || live > 4000 ? 0 : E.SpansOf(ts, s).Sum(x => x.Value - x.Key) / (double)En.TPS; _l.Text = V.Dead ? "" : live > 0 ? I18n.F("{0}개 고름 · {1}초가 잘립니다", live, sec.ToString("0.0")) : dead > 0 ? I18n.F("잘려 나간 낱말 {0}개 · 되살릴 수 있습니다", dead) : I18n.F("낱말 {0}개 · 줄이 그어진 낱말은 이미 잘려 나간 것입니다", ts.Count(k => k.Kind != 1)); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (!_q.Box.Focused) k = Keymap.Real(ref m, k); if (!_q.Box.Focused && Keymap.Is("undo", k)) { E.Undo(); return true; } if (!_q.Box.Focused && Keymap.Is("redo", k)) { E.Redo(); return true; } if (Keymap.Is("words", k) && (k & Keys.KeyCode) >= Keys.F1) { Close(); return true; } if (k == (Keys.Control | Keys.F)) { _q.Box.Focus(); _q.Box.SelectAll(); return true; } if (k == Keys.Escape) { if (_q.Box.Focused) V.Focus(); else Close(); return true; } return base.ProcessCmdKey(ref m, k); }
    }
    public sealed partial class MainForm
    {
        void WordCut() { if (WordForm.Open_ != null) { WordForm.Open_.Close(); return; } if (E.P.Dur == 0) { Note(I18n.T("먼저 영상이나 소리를 타임라인에 넣어 주세요.")); return; } new WordForm(E, this, WordListen).Show(); }
        /// <summary>말소리를 받아 적어 글로 자르기 창에 채운다</summary>
        void WordListen()
        {
            E.Pause(); if (!Speech.Ready) { Dialogs.Error(this, "음성 인식 부품이 없습니다. CutSmith 를 다시 설치해 주세요."); return; } int mi = Math.Max(0, Array.FindIndex(Speech.Models, m => m.Id == Kit.Get("sp.model", "turbo"))), li = Math.Max(0, Array.IndexOf(Speech.Langs, Kit.Get("sp.lang", "auto"))); if (Dialogs.Custom(this, "받아 적기", "이 PC 안에서만 알아듣습니다. 영상이나 소리를 인터넷으로 보내지 않습니다.", new[] { "받아 적기", "취소" }, box =>
            {
                int w = T.Dpi(420); void C(string h, string[] it, int v, Action<int> set) { box.Body.Controls.Add(new Label { Text = I18n.T(h), AutoSize = true, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(8), 0, T.Dpi(3)) }); var c = new TCombo(100, it.Cast<object>().ToArray()) { Width = w }; c.SelectedIndex = v; c.SelectedIndexChanged += (s, e) => { if (c.SelectedIndex >= 0) set(c.SelectedIndex); }; box.Body.Controls.Add(c); } C("알아듣는 정도", Speech.Models.Select(m => I18n.T(m.Name) + "  ·  " + (m.Have ? I18n.T("받아 둠") : I18n.F("처음 한 번 {0} MB 받기", m.Size / 1000000))).ToArray(), mi, i => mi = i); C("말하는 언어", Speech.LangNames.Select((x, i) => i == 0 ? I18n.T(x) : Names.Keep(x)).ToArray(), li, i => li = i);
            }) != 0) return; Kit.Set("sp.model", Speech.Models[mi].Id); Kit.Set("sp.lang", Speech.Langs[li]); if (!GetModel(Speech.Models[mi])) return; List<Speech.Word> ws = null; bool main = E.P.Main.Clips.Any(c => !c.Mute && E.P.HasAudio(c)); if (!Busy("말소리 알아듣는 중", p => (ws = Speech.Listen(E, new Speech.Opt { M = Speech.Models[mi], Lang = Speech.Langs[li], Scope = main ? 1 : 0 }, p)) != null, out string err)) { if (err != null) Dialogs.Error(this, err); return; }
            int n = E.Remember(ws, 0, E.P.Dur); WordForm.Open_?.V.Reload(); Note(n == 0 ? I18n.T("말소리를 찾지 못했습니다.") : I18n.F("낱말 {0}개를 받아 적었습니다.", n));
        }
    }
}
