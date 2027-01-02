// 여러 트랙 (Edits 부터): 트랙 머리 · 자유 배치 · 전환과 페이드 표시 · 소리 크기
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
    /// <summary>엔진이 잰 트랙별 소리 크기 (화면 타이머가 새로 고친다)</summary>
    public static class Levels
    {
        static readonly long[] _id = new long[64]; static readonly float[] _lr = new float[128]; static readonly Dictionary<long, float[]> _v = new Dictionary<long, float[]>(); public static float L, R; public static event Action Tick; static bool _quiet = true;
        public static void Poll(Ed e)
        {
            if (e.Player == IntPtr.Zero || e.Edition == Edition.Cuts) return; if (!e.Playing && _quiet) return; int n = e.Playing ? En.en_levels(e.Player, _id, _lr, 64) : 0; foreach (var k in _v.Values) { k[0] *= .86f; k[1] *= .86f; } for (int i = 0; i < n; i++) { if (!_v.TryGetValue(_id[i], out var x)) _v[_id[i]] = x = new float[2]; x[0] = Math.Max(x[0], _lr[i * 2]); x[1] = Math.Max(x[1], _lr[i * 2 + 1]); }
            L *= .86f; R *= .86f; if (e.Playing) { L = Math.Max(L, e.PeakL); R = Math.Max(R, e.PeakR); } e.PeakL = e.PeakR = 0; _quiet = !e.Playing && L < .001f && R < .001f && _v.Values.All(x => x[0] < .001f && x[1] < .001f); if (_quiet) { L = R = 0; foreach (var k in _v.Values) k[0] = k[1] = 0; } Tick?.Invoke();
        }
        public static float[] Of(long id) => _v.TryGetValue(id, out var x) ? x : Zero; static readonly float[] Zero = new float[2];
        /// <summary>크기를 막대 길이(0~1)로: -60dB … +6dB</summary>
        public static float Bar(float v) => v < .001f ? 0 : Math.Min(1, (float)((20 * Math.Log10(v) + 60) / 66));
        public static void Paint(Graphics g, RectangleF r, float v, bool vert) { var t = T.Cur; using (var b = new SolidBrush(Kit.Mix(t.Window, t.Text, .10))) g.FillRectangle(b, r); float u = Bar(v); if (u <= 0) return; void Seg(float a, float z, Color c) { z = Math.Min(z, u); if (z <= a) return; using (var b = new SolidBrush(c)) if (vert) g.FillRectangle(b, r.X, r.Bottom - r.Height * z, r.Width, r.Height * (z - a)); else g.FillRectangle(b, r.X + r.Width * a, r.Y, r.Width * (z - a), r.Height); } Seg(0, 42 / 66f, t.Good); Seg(42 / 66f, 57 / 66f, t.Warn); Seg(57 / 66f, 1, t.Danger); }
    }
    public sealed partial class TimelineView
    {
        public static string NameOf(Project p, Track t) { if (t == p.Main) return I18n.T("본편"); if (t.Name != "") return t.Name; if (t.Role == "sub") { int k = p.Tracks.Where(x => x.Role == "sub").ToList().IndexOf(t); return I18n.T("자막") + (k > 0 ? " " + (k + 1) : ""); } var l = p.Tracks.Where(x => x.Video == t.Video && x.Role == "" && x != p.Main).ToList(); return I18n.T(t.Video ? "겹침" : "소리") + " " + (l.IndexOf(t) + 1); }
        Rectangle[] HeadBtns(Row r) { int s = T.Dpi(22), y = r.H >= T.Dpi(40) ? r.Y + r.H - s - T.Dpi(2) : r.Y + (r.H - s) / 2, x = T.Dpi(6); if (r.H < T.Dpi(40)) x = HeadW - T.Dpi(10) - s * 2; return r.T.Role == "sub" ? new[] { new Rectangle(x, y, s, s), Rectangle.Empty, new Rectangle(x + s, y, s, s) } : new[] { new Rectangle(x, y, s, s), new Rectangle(x + s, y, s, s), new Rectangle(x + s * 2, y, s, s) }; }
        void PaintHeads(Graphics g)
        {
            var t = T.Cur; g.SetClip(new Rectangle(0, 0, HeadW, Height - MapH)); using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, 0, 0, HeadW, Height - MapH); void Top() { using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, 0, 0, HeadW - 1, RulerH); PaintSeq(g); } using (var p = new Pen(t.Border)) g.DrawLine(p, HeadW - 1, 0, HeadW - 1, Height - MapH);
            foreach (var r in _rows)
            {
                using (var b = new SolidBrush(Kit.Mix(t.Window, t.Text, t.Dark ? .05 : .035))) g.FillRectangle(b, 0, r.Y, HeadW - T.Dpi(8), r.H); var c = r.T == E.P.Main ? t.Accent : r.T.Role == "sub" ? Theme.C(0xD9A441) : r.T.Video ? Theme.C(0x5B8DEF) : Theme.C(0x43B89C); using (var b = new SolidBrush(c)) g.FillRectangle(b, 0, r.Y, T.Dpi(3), r.H); bool tall = r.H >= T.Dpi(40);
                TextRenderer.DrawText(g, NameOf(E.P, r.T), t.Small, new Rectangle(T.Dpi(9), tall ? r.Y + T.Dpi(3) : r.Y, HeadW - T.Dpi(tall ? 22 : 62), tall ? T.Fh(16) : r.H), t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter); var bs = HeadBtns(r);
                void Gl(Rectangle q, string s, bool on, Color col) { if (!q.IsEmpty) TextRenderer.DrawText(g, s, GlyphBar.Glyph, q, on ? col : Kit.Mix(t.SubText, BackColor, .25), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
                if (r.T.Video) Gl(bs[0], r.T.Hide ? "\uED1A" : "\uE890", r.T.Hide, t.Warn); else Gl(bs[0], "\uE7F6", r.T.Solo, t.Accent); Gl(bs[1], r.T.Mute ? "\uE74F" : "\uE767", r.T.Mute, t.Warn); Gl(bs[2], r.T.Lock ? "\uE72E" : "\uE785", r.T.Lock, t.Warn); if (r.T.Role != "sub") { var lv = Levels.Of(r.T.Id); Levels.Paint(g, new RectangleF(HeadW - T.Dpi(17), r.Y + T.Dpi(4), T.Dpi(3), r.H - T.Dpi(8)), lv[0], true); Levels.Paint(g, new RectangleF(HeadW - T.Dpi(13), r.Y + T.Dpi(4), T.Dpi(3), r.H - T.Dpi(8)), lv[1], true); }
            }
            Top(); g.ResetClip();
        }
        void HeadClick(Row r, Point p) { if (p.Y < RulerH) { SeqMenu?.Invoke(); return; } if (r == null) return; var bs = HeadBtns(r); long id = r.T.Id; Track F() => E.P.Tracks.First(x => x.Id == id); if (bs[0].Contains(p)) { if (r.T.Video) E.Do("트랙 보이기", () => F().Hide = !F().Hide); else E.Do("이 트랙만 듣기", () => F().Solo = !F().Solo); } else if (bs[1].Contains(p)) E.Do("트랙 소리", () => F().Mute = !F().Mute); else if (bs[2].Contains(p)) E.Do("트랙 잠그기", () => F().Lock = !F().Lock); }
        public Func<Track, ContextMenuStrip> TrackMenu;
        partial void PaintExtra(Graphics g, Row row, Clip c, Rectangle r, Rectangle vis)
        {
            if (E.Edition == Edition.Cuts) return; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; int W(long d) => (int)(d * K); if (Fades(c, r) && !row.T.Lock) foreach (bool hd in new[] { true, false }) { var fp = FadeP(c, r, hd); var q = new Rectangle(fp.X - T.Dpi(4), fp.Y - T.Dpi(4), T.Dpi(8), T.Dpi(8)); using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, q); using (var p = new Pen(Color.FromArgb(40, 40, 48), T.Dpi(3) / 2f)) g.DrawEllipse(p, q); }
            PaintDups(g, c, r);
            void Tri(int w, bool head, bool aud) { if (w < 2) return; w = Math.Min(w, r.Width); int y0 = aud && c.Visual ? r.Y + r.Height * 2 / 3 : r.Y, y1 = !aud && c.Type == "video" ? r.Y + r.Height * 2 / 3 : r.Bottom; using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillPolygon(b, head ? new[] { new Point(r.X, y0), new Point(r.X + w, y0), new Point(r.X, y1) } : new[] { new Point(r.Right, y0), new Point(r.Right - w, y0), new Point(r.Right, y1) }); using (var p = new Pen(Color.FromArgb(200, 255, 255, 255), T.Dpi(1))) if (head) g.DrawLine(p, r.X, y1, r.X + w, y0); else g.DrawLine(p, r.Right - w, y0, r.Right, y1); }
            if (E.Edition == Edition.Acts && (c.Fx.Any(x => x.On) || c.AFx.Any(x => x.On)) && r.Width > T.Dpi(40)) { var q = new Rectangle(Math.Min(r.Right, Width) - T.Dpi(22), r.Y + (row.T == E.P.Main ? T.Dpi(10) : T.Dpi(2)), T.Dpi(20), T.Fh(15)); using (var b = new SolidBrush(Color.FromArgb(210, Theme.C(0xC56BD6)))) g.FillRectangle(b, q); TextRenderer.DrawText(g, "fx", T.Cur.Small, q, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping); }
            if (E.Edition == Edition.Acts) { var ks = c.Fx.SelectMany(x => x.Par.Values).Concat(c.Mask != null ? c.Mask.All : new P[0]).Concat(new[] { c.Vol, c.Pan, c.Opacity }).Where(q => q.Animated).SelectMany(q => q.K.Select(z => z.T)).Distinct(); using (var b = new SolidBrush(Color.FromArgb(230, 150, 235))) foreach (var z in ks) { int x = r.X + W(z), y = r.Y + r.Height * 3 / 5 + T.Dpi(9), h = T.Dpi(3); g.FillPolygon(b, new[] { new Point(x - h, y), new Point(x, y - h), new Point(x + h, y), new Point(x, y + h) }); } }
            if (Ed.Moving(c)) using (var b = new SolidBrush(Color.FromArgb(255, 214, 90))) using (var pn = new Pen(Color.FromArgb(170, 0, 0, 0))) foreach (var q in Ed.MoveKeys(c)) { int x = r.X + W(q), y = r.Y + r.Height * 3 / 5, h = T.Dpi(5); var pg = new[] { new Point(x - h, y), new Point(x, y - h), new Point(x + h, y), new Point(x, y + h) }; g.FillPolygon(b, pg); g.DrawPolygon(pn, pg); }
            Tri(W(c.VIn), true, false); Tri(W(c.VOut), false, false); if (c.Type != "title") { Tri(W(c.AIn), true, true); Tri(W(c.AOut), false, true); }
            var nx = row.T.Clips.IndexOf(c) is int i && i + 1 < row.T.Clips.Count && row.T.Clips[i + 1].Start == c.End ? row.T.Clips[i + 1] : null; bool prev = i > 0 && row.T.Clips[i - 1].End == c.Start;
            void Tr(int x, int w) { if (w < 2) return; var q = new Rectangle(x, r.Y + r.Height / 2 - T.Dpi(9), w, T.Dpi(18)); using (var b = new SolidBrush(Color.FromArgb(190, Theme.C(0xC56BD6)))) g.FillRectangle(b, q); using (var p = new Pen(Color.White, T.Dpi(3) / 2f)) { if (w > T.Dpi(14)) { int m = q.X + q.Width / 2, h = T.Dpi(4); if (x + w >= r.Right && nx != null) m = r.Right; else if (x <= r.X && prev) m = r.X; g.DrawLine(p, m - h, q.Y + T.Dpi(5), m + h, q.Bottom - T.Dpi(5)); g.DrawLine(p, m - h, q.Bottom - T.Dpi(5), m + h, q.Y + T.Dpi(5)); } } }
            if (c.TIn != "") { int w = W(prev ? c.TInDur / 2 : c.TInDur); Tr(r.X, w); } if (nx != null && nx.TIn != "") { int w = W(nx.TInDur / 2); Tr(r.Right - w + 1, w); } if (c.TOut != "" && nx == null) { int w = W(c.TOutDur); Tr(r.Right - w, w); } g.SmoothingMode = SmoothingMode.None;
        }
        // ── 밖에서 끌어다 놓기: 본편이 아닌 자리는 그 시각에 자유롭게 ──
        bool FreeDrop(Point p, List<Media> ms) { if (E.Edition == Edition.Cuts || E.P.Dur == 0) return false; var row = _rows.FirstOrDefault(r => p.Y >= r.Y && p.Y < r.Y + r.H); bool aud = ms.Count > 0 && ms.All(m => !m.Video); if (row != null && row.T == E.P.Main && !aud) return false; if (row == null && !aud && p.Y >= RulerH && _rows.Count > 0 && p.Y > _rows.First(r => r.T == E.P.Main).Y) return false; _dropTrack = row != null && row.T != E.P.Main && !row.T.Lock && row.T.Role == "" ? row.T : null; _now0 = E.Now; _dropT = Math.Max(0, E.P.Snap(ms.Count == 1 && ms[0].Dur > 0 && Prefs.Snap ? Magnet(At(p.X), new[] { 0, ms[0].Dur }, c => false, true, 8, 12) : SnapTo(At(p.X), null, out _snap))); return true; }
    }
    public sealed partial class Ed
    {
        public void ToMain(Clip c, int at) { Do("본편으로", () => { TrackOf(c)?.Clips.Remove(c); InsertMain(new List<Clip> { c }, at); DropEmpty(); }); }
        public void MoveFree(Clip c, long at, Track to) { var from = TrackOf(c); Do("옮기기", () => { if (from == P.Main) { long len = c.Dur; RemoveMain(c); } else from.Clips.Remove(c); PutFree(c, at, to, from.Role); DropEmpty(); }); Select(c.Id); }
        /// <summary>미디어를 정한 시각의 덧붙임 트랙에 차례로</summary>
        public void PutAt(List<Media> ms, long at, Track to) { var made = new List<long>(); Do("넣기", () => { foreach (var m in ms) { var c = NewClip(m); PutFree(c, at, to); at += c.Dur; made.Add(c.Id); } Fresh.AddRange(made); }); Select(made.ToArray()); }
        public void RemoveTrack(Track t) { if (t == P.Main) return; Do("트랙 지우기", () => P.Tracks.Remove(t)); }
        /// <summary>겹치는 순서 바꾸기 (위로 = 더 앞에 보임)</summary>
        public void MoveTrack(Track t, int dir) { var l = P.Tracks.Where(x => x.Video == t.Video && x != P.Main).ToList(); int i = l.IndexOf(t), j = i + dir; if (i < 0 || j < 0 || j >= l.Count) return; int a = P.Tracks.IndexOf(t), b = P.Tracks.IndexOf(l[j]); Do("트랙 순서", () => { var x = P.Tracks[a]; P.Tracks[a] = P.Tracks[b]; P.Tracks[b] = x; }); }
    }
}
