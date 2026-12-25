// 실험 기능 (설정 › LABS 에서 켠다): 방금 한 것 따라 하기 · 비슷한 장면 찾기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public static class Labs { public static bool Follow { get => Kit.GetBool("labs.follow", false); set => Kit.Set("labs.follow", value); } public static bool Alike { get => Kit.GetBool("labs.alike", false); set => Kit.Set("labs.alike", value); } }

    /// <summary>클립 하나에 한 일: 고치기 전과 뒤의 차이</summary>
    public sealed class Lesson { public Dictionary<string, object> Set = new Dictionary<string, object>(); public double Speed; public long Head, Tail; public List<object> FxNew = new List<object>(), AFxNew = new List<object>(); public List<string> FxGone = new List<string>(), AFxGone = new List<string>(); public Dictionary<string, object> Text; public string Name = ""; public long From; }
    public sealed partial class Ed
    {
        long _wId = -1; Clip _wWas; Lesson _les; public Lesson Learned => _les;
        static object Js(Clip c, Project p) { var b = new StringBuilder("["); c.Write(b, p, false); return MiniJson.Arr(MiniJson.Parse(b.Append(']').ToString()))[0]; }
        /// <summary>고른 것이 바뀔 때마다: 방금까지 만지던 클립에 달라진 것이 있으면 배워 둔다</summary>
        public void Watch()
        {
            if (!Labs.Follow) { _wId = -1; _les = null; return; } var one = One; if (one != null && one.Id == _wId) return; if (_wId >= 0) { var now = P.Find(_wId, out _); if (now != null) { var l = Learn(_wWas, now); if (l != null) _les = l; } } if (one == null) { if (Sel.Count == 0) return; _wId = -1; _wWas = null; } else { _wId = one.Id; _wWas = one.Copy(one.Id); }
        }
        static readonly string[] Plain = { "opacity", "x", "y", "scale", "rot", "vol", "pan", "crop", "fit", "blend", "flipH", "flipV", "aIn", "aOut", "vIn", "vOut", "tin", "tout", "mask", "mute", "pitch", "rev", "tint", "color" }, Sound = { "vol", "pan", "aIn", "aOut", "mute", "pitch", "rev", "tint" }, PlainKo = { "불투명도", "자리", "자리", "크기", "회전", "음량", "좌우", "가장자리 잘라 내기", "화면 맞춤", "섞는 방식", "뒤집기", "뒤집기", "소리 페이드", "소리 페이드", "밝아지며 시작", "어두워지며 끝", "전환", "전환", "마스크", "음소거", "목소리 높이", "거꾸로", "색 표시", "색" };
        public Lesson Learn(Clip was, Clip now)
        {
            var a = Js(was, P); var b = Js(now, P); var l = new Lesson { From = now.Id }; var nm = new List<string>(); string W(object o, string k) { var v = MiniJson.Get(o, k); return v == null ? "" : MiniJson.Write(v); } for (int i = 0; i < Plain.Length; i++) if (W(a, Plain[i]) != W(b, Plain[i])) { l.Set[Plain[i]] = MiniJson.Get(b, Plain[i]); nm.Add(I18n.T(PlainKo[i])); }
            void Fx(string key, List<object> add, List<string> gone, string ko) { var x = MiniJson.Arr(MiniJson.Get(a, key)) ?? new List<object>(); var y = MiniJson.Arr(MiniJson.Get(b, key)) ?? new List<object>(); foreach (var f in y) if (x.All(q => MiniJson.Write(q) != MiniJson.Write(f))) add.Add(f); foreach (var f in x) { string id = MiniJson.Str(f, "id"); if (y.All(q => MiniJson.Str(q, "id") != id)) gone.Add(id); } if (add.Count + gone.Count > 0) nm.Add(I18n.T(ko)); } Fx("fx", l.FxNew, l.FxGone, "효과"); Fx("afxl", l.AFxNew, l.AFxGone, "소리 효과");
            if (now.Timed && now.Speed != was.Speed) { l.Speed = now.Speed; nm.Add(now.Speed.ToString("0.##") + "×"); } else if (now.Media == was.Media && now.Rev == was.Rev) { long h = now.Timed && !now.Rev ? (long)((now.In - was.In) / now.Speed) : 0, d = was.Dur - now.Dur - h; var t = TrackOf(now); bool split = t != null && t.Clips.Any(c => c.Id != now.Id && c.Media == now.Media && now.Timed && (Math.Abs(c.In - now.In - now.SrcLen) < P.Frame && c.Start == now.End || Math.Abs(c.In + c.SrcLen - now.In) < P.Frame && c.End == now.Start)); if (!split) { if (h >= P.Frame) { l.Head = P.Snap(h); nm.Add(I18n.F("앞 {0}초 자르기", (h / (double)En.TPS).ToString("0.0"))); } if (d >= P.Frame) { l.Tail = P.Snap(d); nm.Add(I18n.F("뒤 {0}초 자르기", (d / (double)En.TPS).ToString("0.0"))); } } }
            if (now.Text != null && was.Text != null) { var x = (Dictionary<string, object>)MiniJson.Get(a, "text"); var y = (Dictionary<string, object>)MiniJson.Get(b, "text"); var dif = y.Where(k => k.Key != "text" && k.Key != "wt" && (!x.TryGetValue(k.Key, out var v) || MiniJson.Write(v) != MiniJson.Write(k.Value))).ToDictionary(k => k.Key, k => k.Value); if (dif.Count > 0) { l.Text = dif; nm.Add(I18n.T("글자 모양")); } }
            if (nm.Count == 0) return null; l.Name = string.Join(" · ", nm.Distinct()); return l;
        }
        /// <summary>배운 것을 고른 클립들에 똑같이. 이미 있던 다른 효과는 건드리지 않는다. 돌려주는 값: 바뀐 클립 수</summary>
        public int DoLikewise()
        {
            Watch(); var l = _les; if (l == null) { Say(I18n.T("클립 하나를 고쳐 본 뒤, 다른 클립들을 고르고 다시 눌러 주세요.")); return 0; } var to = SelClips.Where(c => c.Id != l.From && !TrackOf(c).Lock).Select(c => c.Id).ToList(); if (to.Count == 0) { Say(I18n.T("따라 할 다른 클립을 골라 주세요.")); return 0; } int n = 0; Do("방금 한 것 따라 하기", () =>
            {
                foreach (long id in to)
                {
                    var c = P.Find(id, out var t); if (c == null) continue; var o = (Dictionary<string, object>)Js(c, P); string was = MiniJson.Write(o); foreach (var k in l.Set) { if (c.Type == "audio" && !Sound.Contains(k.Key) || k.Key == "color" && c.Type != "color" || (k.Key == "tin" || k.Key == "tout") && !c.Visual) continue; if (k.Value == null) o.Remove(k.Key); else o[k.Key] = k.Value; }
                    void Fx(string key, List<object> add, List<string> gone) { var x = (MiniJson.Arr(MiniJson.Get(o, key)) ?? new List<object>()).ToList(); x.RemoveAll(q => gone.Contains(MiniJson.Str(q, "id"))); foreach (var f in add) { int i = x.FindIndex(q => MiniJson.Str(q, "id") == MiniJson.Str(f, "id")); if (i >= 0) x[i] = f; else x.Add(f); } if (x.Count > 0) o[key] = x; else o.Remove(key); } if (c.Visual) Fx("fx", l.FxNew, l.FxGone); if (P.HasAudio(c)) Fx("afxl", l.AFxNew, l.AFxGone);
                    if (l.Text != null && MiniJson.Get(o, "text") is Dictionary<string, object> tx) foreach (var k in l.Text) tx[k.Key] = k.Value; var r = Clip.Read(o); r.AIn = Math.Min(r.AIn, r.Dur); r.AOut = Math.Min(r.AOut, r.Dur); r.VIn = Math.Min(r.VIn, r.Dur); r.VOut = Math.Min(r.VOut, r.Dur); t.Clips[t.Clips.IndexOf(c)] = r; if (r.TIn != "") r.TInDur = Math.Min(r.TInDur, MaxTrans(r)); double sp0 = r.Speed; long d0 = r.Dur; if (l.Speed > 0 && r.Timed) SetSpeed(r, l.Speed); if (l.Head > 0 && r.Dur - l.Head >= P.Frame) TrimRaw(r, true, l.Head); if (l.Tail > 0 && r.Dur - l.Tail >= P.Frame) TrimRaw(r, false, -l.Tail); if (MiniJson.Write(Js(r, P)) != was) n++;
                }
            }); return n;
        }
        // ── 비슷한 장면 ──
        /// <summary>작은 그림의 생김새: 칸마다의 색과 전체 색 분포</summary>
        public static float[] LookOf(byte[] px, int w, int h)
        {
            const int GX = 8, GY = 5; var v = new float[GX * GY * 3 + 24]; var n = new int[GX * GY]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; float b = px[i] / 255f, g = px[i + 1] / 255f, r = px[i + 2] / 255f, Y = .299f * r + .587f * g + .114f * b, u = (b - Y) * .7f, q = (r - Y) * .9f; int c = y * GY / h * GX + x * GX / w; v[c * 3] += Y; v[c * 3 + 1] += u * 1.6f; v[c * 3 + 2] += q * 1.6f; n[c]++; float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), sat = mx - mn; int hb = 120; if (sat < .1f) hb += 12 + Math.Min(11, (int)(Y * 12)); else { float hu = mx == r ? (g - b) / sat : mx == g ? 2 + (b - r) / sat : 4 + (r - g) / sat; if (hu < 0) hu += 6; hb += Math.Min(11, (int)(hu * 2)); } v[hb] += 1; } for (int c = 0; c < GX * GY; c++) for (int k = 0; k < 3; k++) v[c * 3 + k] /= Math.Max(1, n[c]); for (int k = 120; k < 144; k++) v[k] = (float)Math.Sqrt(v[k] / (w * h)) * 2.2f; return v;
        }
        public static double Far(float[] a, float[] b) { double s = 0; for (int i = 0; i < a.Length; i++) { double d = a[i] - b[i]; s += d * d; } return Math.Sqrt(s / 40); }
        public sealed class Like { public Media M; public long T; public double D; }
        static readonly Dictionary<string, KeyValuePair<long[], float[][]>> _looks = new Dictionary<string, KeyValuePair<long[], float[][]>>();
        /// <summary>한 영상의 키프레임마다 생김새를 재어 둔다 (디스크 캐시에 남는다)</summary>
        static bool Looks(Media m, Func<double, bool> go, out long[] ts, out float[][] fs)
        {
            ts = null; fs = null; string k = Cache.Key(m.Path); if (k == null) return true; if (_looks.TryGetValue(k, out var e)) { ts = e.Key; fs = e.Value; return true; } string file = Path.Combine(Cache.Dir, k + ".look"); try { if (File.Exists(file)) using (var r = new BinaryReader(File.OpenRead(file))) { int n = r.ReadInt32(), len = r.ReadInt32(); if (len == 144) { ts = new long[n]; fs = new float[n][]; for (int i = 0; i < n; i++) { ts[i] = r.ReadInt64(); fs[i] = new float[len]; for (int j = 0; j < len; j++) fs[i][j] = r.ReadSByte() / 100f; } _looks[k] = new KeyValuePair<long[], float[][]>(ts, fs); return true; } } } catch { }
            var at = new List<long>(); if (m.Kind == "image") at.Add(0); else { var kf = Cache.KeyframesNow(m) ?? new long[0]; long last = -En.TPS; for (int i = 0; i < kf.Length; i++) if (kf[i] - last >= En.TPS * 7 / 10) { at.Add(kf[i]); last = kf[i]; } if (at.Count == 0) for (long t = 0; t < m.Dur; t += En.TPS * 2) at.Add(t); while (at.Count > 4000) at = at.Where((x, i) => i % 2 == 0).ToList(); }
            var lt = new List<long>(); var lf = new List<float[]>(); IntPtr h = En.en_thumb_open(m.Path); if (h == IntPtr.Zero) return true; try { var buf = new byte[36 * 400 * 4]; for (int i = 0; i < at.Count; i++) { if (!go(i / (double)at.Count)) return false; int w = En.en_thumb_get(h, at[i], 36, buf, buf.Length, m.Kind == "image" ? 1 : 0); if (w > 0) { lt.Add(at[i]); lf.Add(LookOf(buf, w, 36)); } } } finally { En.en_thumb_close(h); }
            ts = lt.ToArray(); fs = lf.ToArray(); try { Directory.CreateDirectory(Cache.Dir); string tmp = file + ".tmp"; using (var w = new BinaryWriter(File.Create(tmp))) { w.Write(ts.Length); w.Write(144); for (int i = 0; i < ts.Length; i++) { w.Write(ts[i]); foreach (float x in fs[i]) w.Write((sbyte)Math.Max(-127, Math.Min(127, Math.Round(x * 100)))); } } if (File.Exists(file)) File.Delete(file); File.Move(tmp, file); } catch { } _looks[k] = new KeyValuePair<long[], float[][]>(ts, fs); return true;
        }
        /// <summary>지금 화면(효과 · 자막을 뺀 원본)과 생김새가 닮은 장면을 프로젝트에 넣은 파일들에서 찾는다</summary>
        public List<Like> Alike(Func<double, string, bool> prog, int max = 24)
        {
            long at = Math.Min(P.Snap(_now), Math.Max(0, P.Dur - P.Frame)); var s = SourceShot(at, PicAt(at)); if (s == null) return new List<Like>(); int src = s.Src; long st = s.SrcT; s.W = Math.Max(16, (int)Math.Round(36.0 * s.W / Math.Max(1, s.H))); s.H = 36; float[] me = null; Render(s, p => { var b = new byte[s.W * s.H * 4]; Marshal.Copy(p, b, 0, b.Length); me = LookOf(b, s.W, s.H); }); if (me == null) return new List<Like>();
            var all = new List<Like>(); var ms = P.Media.Where(m => m.Video && m.Still == null && !m.Missing).ToList(); for (int i = 0; i < ms.Count; i++) { if (!Looks(ms[i], f => prog((i + f) / ms.Count, ms[i].Name), out var ts, out var fs)) return null; if (ts == null) continue; for (int k = 0; k < ts.Length; k++) if (!(ms[i].Id == src && Math.Abs(ts[k] - st) < En.TPS * 3 / 2)) all.Add(new Like { M = ms[i], T = ts[k], D = Far(me, fs[k]) }); }
            var r = new List<Like>(); foreach (var x in all.OrderBy(x => x.D)) { if (x.D > .34 || r.Count >= max) break; if (r.All(y => y.M != x.M || Math.Abs(y.T - x.T) > En.TPS * 2)) r.Add(x); } return r;
        }
    }
    /// <summary>찾은 장면들</summary>
    public sealed class AlikeForm : ThemedForm
    {
        readonly Ed E; readonly List<Ed.Like> _l; int _hot = -1, _sy; readonly Panel _v; protected override bool ShowWithoutActivation => DevShot.On; public Action<Media, long> Use;
        sealed class View : Panel { public View() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); } }
        public AlikeForm(Ed e, Form owner, List<Ed.Like> l) { E = e; _l = l; Owner = owner; Text = I18n.T("비슷한 장면"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true; ClientSize = new Size(T.Dpi(640), T.Dpi(460)); MinimumSize = new Size(T.Dpi(360), T.Dpi(260)); StartPosition = FormStartPosition.CenterParent; _v = new View { Dock = DockStyle.Fill, BackColor = T.Cur.Window }; var s = new Label { Dock = DockStyle.Bottom, Height = T.Fh(28), Text = I18n.T("누르면 원본에서 그 자리를 열어 쓸 부분을 고릅니다."), ForeColor = T.Cur.SubText, BackColor = T.Cur.Window, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(T.Dpi(12), 0, 0, 0) }; Controls.Add(_v); Controls.Add(s); _v.BringToFront(); _v.Paint += Draw; _v.MouseMove += (x, a) => { int h = At(a.Location); if (h != _hot) { _hot = h; _v.Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; _v.Invalidate(); } }; _v.MouseLeave += (x, a) => { _hot = -1; _v.Invalidate(); }; _v.MouseDown += (x, a) => { int h = At(a.Location); if (h >= 0) Use?.Invoke(_l[h].M, _l[h].T); }; _v.MouseWheel += (x, a) => { _sy = Math.Max(0, Math.Min(_sy - a.Delta / 2, Math.Max(0, Cell(_l.Count - 1).Bottom + _sy + T.Dpi(12) - _v.Height))); _v.Invalidate(); }; Cache.Updated += Bg; FormClosed += (x, a) => Cache.Updated -= Bg; KeyDown += (x, a) => { if (a.KeyCode == Keys.Escape) Close(); }; }
        void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(() => _v.Invalidate())); } catch { } } int Cols => Math.Max(2, (_v.Width - T.Dpi(16)) / T.Dpi(200)); Rectangle Cell(int i) { int w = (_v.Width - T.Dpi(16)) / Cols, h = w * 9 / 16 + T.Fh(24); return new Rectangle(T.Dpi(8) + i % Cols * w, T.Dpi(8) + i / Cols * h - _sy, w - T.Dpi(8), h - T.Dpi(6)); } int At(Point p) { for (int i = 0; i < _l.Count; i++) if (Cell(i).Contains(p)) return i; return -1; }
        void Draw(object o, PaintEventArgs e) { var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBilinear; for (int i = 0; i < _l.Count; i++) { var c = Cell(i); if (c.Bottom < 0 || c.Y > _v.Height) continue; var r = new Rectangle(c.X, c.Y, c.Width, c.Height - T.Fh(20)); using (var p = Theme.RoundRect(r, T.Dpi(6))) { using (var b = new SolidBrush(Kit.Mix(t.Surface, Color.Black, .5))) g.FillPath(b, p); var bm = Cache.Thumb(_l[i].M, _l[i].T, Math.Min(180, r.Height)); if (bm != null) { var st = g.Save(); g.SetClip(p); double k = Math.Max(r.Width / (double)bm.Width, r.Height / (double)bm.Height); int w = (int)Math.Ceiling(bm.Width * k), h = (int)Math.Ceiling(bm.Height * k); g.DrawImage(bm, new Rectangle(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h)); g.Restore(st); } if (i == _hot) using (var pn = new Pen(t.Accent, T.Dpi(2))) g.DrawPath(pn, p); } TextRenderer.DrawText(g, MediaList.Dur(_l[i].T) + "  ·  " + _l[i].M.Name, t.Small, new Rectangle(c.X, r.Bottom + T.Dpi(2), c.Width, T.Fh(18)), t.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); } }
    }
    public sealed partial class MainForm
    {
        void Likewise() { if (!Labs.Follow) return; int n = E.DoLikewise(); if (n > 0) Note(I18n.F("클립 {0}개에 똑같이 했습니다: {1}", n, E.Learned.Name)); }
        void FindAlike() { if (E.P.Dur == 0) return; E.Pause(); List<Ed.Like> l = null; if (!Busy("비슷한 장면 찾는 중", p => (l = E.Alike(p)) != null, out string er)) { if (er != null) Dialogs.Error(this, er); return; } if (l.Count == 0) { Note(I18n.T("닮은 장면을 찾지 못했습니다.")); return; } var f = new AlikeForm(E, this, l); f.Use = (m, t) => OpenSource(m, t); f.Show(this); }
        void LabMenu(ContextMenuStrip m) { if (!Labs.Follow && !Labs.Alike) return; m.Items.Add(new ToolStripSeparator()); if (Labs.Follow) { E.Watch(); var l = E.Learned; Add(m, l == null ? I18n.T("방금 한 것 따라 하기") : I18n.F("따라 하기: {0}", l.Name.Length > 40 ? l.Name.Substring(0, 40) + "…" : l.Name), Likewise, Keymap.Text(Keymap.All.First(k => k.Id == "likewise").K), l != null && E.SelClips.Any(c => c.Id != l.From)); } if (Labs.Alike) Add(m, "비슷한 장면 찾기…", FindAlike); }
    }
}
