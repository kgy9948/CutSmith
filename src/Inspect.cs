// 오른쪽 정보판: 고른 클립과 프로젝트
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Inspector : Panel
    {
        readonly Ed E; readonly Panel _host; Control _page; readonly List<Action> _live = new List<Action>(); string _key; public Action Export; bool _busy;
        public Inspector(Ed e) { E = e; Dock = DockStyle.Right; Width = T.Dpi(296); BackColor = T.Cur.Window; _host = new Panel { Dock = DockStyle.Fill, BackColor = T.Cur.Window }; Controls.Add(_host); E.Changed += Up; E.SelChanged += Up; Cache.Updated += Bg; E.NowChanged += Lv; Build(); }
        protected override void Dispose(bool d) { E.Changed -= Up; E.SelChanged -= Up; Cache.Updated -= Bg; E.NowChanged -= Lv; base.Dispose(d); }
        void Bg() { if (IsHandleCreated && !IsDisposed) try { BeginInvoke(new Action(Lv)); } catch { } }
        void Lv() { if (IsDisposed || _busy || E.Playing) return; _busy = true; foreach (var a in _live) a(); _busy = false; }
        /// <summary>다른 것을 골랐거나 구성이 바뀌었을 때만 새로 만든다</summary>
        string Key() { var c = E.One; return E.Edition + "|" + (E.P.Dur > 0) + "|" + (c == null ? "n" + E.Sel.Count : c.Id + c.Type + ExtraKey(c)); }
        void Up() { if (IsDisposed) return; if (Key() != _key && !_drag) Build(); else Lv(); }
        readonly bool _drag = false;
        public void Build()
        {
            _key = Key(); _live.Clear(); var old = _page; Action<Action> fz = a => { _host.SuspendLayout(); a(); _host.ResumeLayout(true); }; fz(() =>
            {
                var sc = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = T.Cur.Window }; var f = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = T.Cur.Window, Location = new Point(T.Dpi(8), T.Dpi(6)) }; sc.HandleCreated += (s, a) => Native.DarkScroll(sc); sc.Controls.Add(f); Fill(f); int w = Width - T.Dpi(32); foreach (Control c in f.Controls) { if (c is TCard card) card.SetWidth(w); c.Margin = new Padding(0, 0, 0, T.Dpi(8)); } _page = sc; _host.Controls.Add(sc); sc.BringToFront(); if (old != null) { _host.Controls.Remove(old); old.Dispose(); }
            }); Lv();
        }
        Label Val(TCard c, string name, Func<string> get) { var l = new Label { AutoSize = true, MaximumSize = new Size(Width - T.Dpi(64), 0), ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(2), 0, T.Dpi(2)) }; KitForm.Full(c, l); string last = null; _live.Add(() => { string s = (name == null ? "" : I18n.T(name) + "  ") + get(); if (s != last) { last = s; l.Text = s; } }); return l; }
        void Fill(FlowLayoutPanel f)
        {
            var one = E.One; if (one != null)
            {
                long id = one.Id; Clip C() => E.P.Find(id, out _); var c = new TCard(I18n.T("고른 클립")); Val(c, null, () => C()?.Name ?? "").Font = T.Cur.Bold; Val(c, "길이", () => C() is Clip x ? E.P.Tc(x.Dur) : ""); if (one.Timed) Val(c, "원본", () => C() is Clip x ? E.P.Tc(x.In) + " → " + E.P.Tc(x.In + x.SrcLen) : ""); var bs = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = true, MaximumSize = new Size(Width - T.Dpi(56), 0), Margin = new Padding(0, T.Dpi(4), 0, 0) };
                void B(string s, Action a) { var b = new TButton(s) { Margin = new Padding(0, 0, T.Dpi(5), T.Dpi(5)) }; b.Click += (x, y) => { a(); FindForm()?.ActiveControl?.Focus(); }; bs.Controls.Add(b); } if (E.P.Main.Clips.Contains(one)) { B("← 앞으로", () => E.MoveBy(-1)); B("뒤로 →", () => E.MoveBy(1)); } B("복제", E.Duplicate); KitForm.Full(c, bs); f.Controls.Add(c);
                if (E.Edition == Edition.Cuts && one.Type == "video")
                {
                    var k = new TCard(I18n.T("키프레임")); Val(k, null, () => { var x = C(); var m = x == null ? null : E.P.MediaOf(x); var ks = m == null ? null : Cache.Keyframes(m); if (ks == null) return I18n.T("살펴보는 중입니다…"); if (ks.Any(q => Math.Abs(q - x.In) < En.TPS / 2000)) return I18n.T("✓ 시작점이 키프레임입니다. 그대로 옮겨도 정확합니다."); long p = ks.Where(q => q < x.In).DefaultIfEmpty(0).Max(); return I18n.F("시작점보다 {0:0.00}초 앞에 키프레임이 있습니다.", (x.In - p) / (double)En.TPS); });
                    var b1 = new TButton("앞 키프레임으로"); b1.Click += (s, a) => SnapKey(C(), false); var b2 = new TButton("뒤 키프레임으로"); b2.Click += (s, a) => SnapKey(C(), true); var fl = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, MaximumSize = new Size(Width - T.Dpi(56), 0) }; b1.Margin = b2.Margin = new Padding(0, T.Dpi(4), T.Dpi(5), 0); fl.Controls.AddRange(new Control[] { b1, b2 }); KitForm.Full(k, fl); f.Controls.Add(k);
                }
                FillClip(f, one);
            }
            else if (E.Sel.Count > 1) { var c = new TCard(I18n.T("고른 클립")); Val(c, null, () => I18n.F("클립 {0}개 · 모두 {1}", E.Sel.Count, MediaList.Dur(E.SelClips.Sum(x => x.Dur)))); var b = new TButton("이음매 합치기"); b.Click += (s, a) => { int n = E.Join(); E.Say(n == 0 ? I18n.T("그대로 이어지는 조각이 아니라 합칠 수 없습니다.") : I18n.F("이음매 {0}곳을 합쳤습니다.", n)); }; KitForm.Full(c, b); f.Controls.Add(c); }
            if (E.P.Dur > 0)
            {
                var x = new TCard(I18n.T("내보내기")); var l = Val(x, null, () => { var w = E.WhyNotLossless(); return w == null ? I18n.T("✓ 화질 손실 없이 내보낼 수 있습니다.") : I18n.T(w); }); _live.Add(() => l.ForeColor = E.WhyNotLossless() == null ? T.Cur.Good : T.Cur.SubText); if (E.Edition != Edition.Cuts) l.Visible = false; var go = new TButton("내보내기…", BtnKind.Primary, "\uEDE1"); go.Click += (s, a) => Export?.Invoke(); KitForm.Full(x, go); f.Controls.Add(x);
            }
            var p = new TCard(I18n.T("프로젝트")); Val(p, "길이", () => E.P.Tc(E.P.Dur) + " · " + I18n.F("클립 {0}개", E.P.Tracks.Sum(t => t.Clips.Count))); var sizes = new List<Size>(); void Add(int w, int h) { if (w > 0 && !sizes.Contains(new Size(w, h))) sizes.Add(new Size(w, h)); } Add(E.P.W, E.P.H); foreach (var m in E.P.Media.Where(m => m.Kind == "video")) Add(m.W & ~1, m.H & ~1); Add(3840, 2160); Add(1920, 1080); Add(1280, 720); Add(1080, 1920); Add(1080, 1080);
            var cs = new TCombo(150, sizes.Select(s => (object)(s.Width + "×" + s.Height)).ToArray()); cs.SelectedIndexChanged += (s, a) => { if (_busy || cs.SelectedIndex < 0) return; var z = sizes[cs.SelectedIndex]; E.Do("화면 크기", () => { E.P.W = z.Width; E.P.H = z.Height; E.P.Auto = false; }); }; _live.Add(() => { int i = sizes.IndexOf(new Size(E.P.W, E.P.H)); if (i >= 0 && cs.SelectedIndex != i) cs.SelectedIndex = i; }); KitForm.Full(p, KitForm.Sub("화면 크기")); KitForm.Full(p, cs);
            var rates = new List<int[]> { new[] { E.P.Fn, E.P.Fd } }; foreach (var r in new[] { new[] { 24000, 1001 }, new[] { 24, 1 }, new[] { 25, 1 }, new[] { 30000, 1001 }, new[] { 30, 1 }, new[] { 50, 1 }, new[] { 60000, 1001 }, new[] { 60, 1 }, new[] { 120, 1 } }) if (r[0] * (long)E.P.Fd != E.P.Fn * (long)r[1]) rates.Add(r); rates = rates.OrderBy(r => r[0] / (double)r[1]).ToList(); var cr = new TCombo(150, rates.Select(r => (object)((r[0] / (double)r[1]).ToString("0.###") + " fps")).ToArray()); cr.SelectedIndex = rates.FindIndex(r => r[0] == E.P.Fn && r[1] == E.P.Fd);
            cr.SelectedIndexChanged += (s, a) => { if (_busy || cr.SelectedIndex < 0) return; var r = rates[cr.SelectedIndex]; E.Do("프레임 속도", () => E.SetRate(r[0], r[1])); }; _live.Add(() => { int i = rates.FindIndex(r => r[0] == E.P.Fn && r[1] == E.P.Fd); if (i >= 0 && cr.SelectedIndex != i) cr.SelectedIndex = i; }); KitForm.Full(p, KitForm.Sub("프레임 속도")); KitForm.Full(p, cr); f.Controls.Add(p);
        }
        void SnapKey(Clip c, bool next)
        {
            if (c == null) return; var ks = Cache.Keyframes(E.P.MediaOf(c)); if (ks == null) return; long to = next ? ks.Where(k => k > c.In + En.TPS / 1000).DefaultIfEmpty(-1).Min() : ks.Where(k => k < c.In - En.TPS / 1000).DefaultIfEmpty(-1).Max(); if (to < 0 || to >= c.In + c.SrcLen - E.P.Frame) { E.Say(I18n.T("그쪽에는 키프레임이 없습니다.")); return; } long d = to - c.In; E.Do("키프레임에 맞추기", () => { E.TrimRaw(c, true, d); }); E.Seek(c.Start);
        }
        partial void FillClip(FlowLayoutPanel f, Clip c); string ExtraKey(Clip c) => "";
    }
    public sealed partial class Ed { public void SetRate(int fn, int fd) { P.Fn = fn; P.Fd = fd; P.Auto = false; foreach (var t in P.Tracks) foreach (var c in t.Clips) { long e = P.Snap(c.End), s = P.Snap(c.Start); c.Start = s; c.Dur = Math.Max(P.Frame, e - s); } Pack(); foreach (var t in Others) Untangle(t); } }

    static class Native { [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id); public static void DarkScroll(Control c) => SetWindowTheme(c.Handle, T.Cur.Dark ? "DarkMode_Explorer" : "Explorer", null); }

    /// <summary>조용한 구간 찾기</summary>
    public static class SilenceDialog
    {
        public static void Run(Ed e, IWin32Window owner)
        {
            if (e.P.Main.Clips.Count == 0) return; List<KeyValuePair<long, long>> r = null; TSlider db = null, mn = null, pad = null; Label res = null; int gen = 0; var tm = new Timer { Interval = 250 };
            int c = Dialogs.Custom(owner, "조용한 구간 지우기", "말소리 사이의 빈 시간을 찾아 한 번에 잘라 냅니다. 되돌리기로 언제든 되돌릴 수 있습니다.", new[] { "찾은 구간 지우기", "취소" }, box =>
            {
                Control Rw(string s, Control k) { var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, BackColor = Color.Transparent }; p.Controls.Add(new Label { Text = s, AutoSize = false, Width = T.Dpi(150), Height = k.Height, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent }, 0, 0); p.Controls.Add(k, 1, 0); return p; }
                db = new TSlider(-60, -15, 270) { Format = v => v + " dB" }; db.Value = (int)Kit.GetNum("quiet.db", -38); mn = new TSlider(2, 40, 270) { Format = v => (v / 10.0).ToString("0.0") + "s" }; mn.Value = (int)Kit.GetNum("quiet.min", 6); pad = new TSlider(0, 10, 270) { Format = v => (v / 20.0).ToString("0.00") + "s" }; pad.Value = (int)Kit.GetNum("quiet.pad", 2); res = new Label { AutoSize = true, ForeColor = T.Cur.Accent, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(8), 0, 0), Text = I18n.T("찾는 중…") };
                foreach (Control k in new[] { Rw("이보다 작은 소리", db), Rw("이보다 길 때만", mn), Rw("앞뒤로 남길 시간", pad), res }) box.Body.Controls.Add(k); Action go = () => { int g = ++gen; double a = db.Value, b = mn.Value / 10.0, q = pad.Value / 20.0; System.Threading.Tasks.Task.Run(() => { var x = e.Silences(a, b, q, () => g != gen); if (x != null && g == gen) { r = x; try { res.BeginInvoke(new Action(() => res.Text = x.Count == 0 ? I18n.T("조건에 맞는 조용한 구간이 없습니다.") : I18n.F("{0}곳 · 모두 {1} 줄어듭니다.", x.Count, MediaList.Dur(x.Sum(y => y.Value - y.Key))))); } catch { } } }); }; tm.Tick += (s, a) => { tm.Stop(); go(); }; foreach (var k in new[] { db, mn, pad }) k.ValueChanged += (s, a) => { r = null; tm.Stop(); tm.Start(); }; box.Shown += (s, a) => go();
            }); tm.Dispose(); Kit.Set("quiet.db", db.Value); Kit.Set("quiet.min", mn.Value); Kit.Set("quiet.pad", pad.Value); if (c == 0) { if (r == null) r = e.Silences(db.Value, mn.Value / 10.0, pad.Value / 20.0); if (r != null && r.Count > 0) e.RemoveRanges(r, "조용한 구간 지우기"); }
        }
    }
}
