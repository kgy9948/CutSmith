// Edits 판의 클립 조절판: 글자 · 위치와 크기 · 색 · 속도 · 소리 · 전환
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>색 고르기 단추</summary>
    public sealed class ColorBtn : Control
    {
        Color _c; public event EventHandler Changed; public Color Value { get => _c; set { if (_c == value) return; _c = value; Invalidate(); } }
        public ColorBtn(Color c, int w = 46) { _c = c; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Size = new Size(T.Dpi(w), T.Dpi(26)); Cursor = Cursors.Hand; Margin = new Padding(0, 0, T.Dpi(6), 0); }
        protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; g.Clear(T.BackOf(Parent)); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), T.Dpi(6))) using (var b = new SolidBrush(_c)) using (var n = new Pen(T.Cur.Border)) { g.FillPath(b, p); g.DrawPath(n, p); } }
        protected override void OnClick(EventArgs e) { using (var d = new ColorDialog { Color = _c, FullOpen = true, AnyColor = true }) if (d.ShowDialog(FindForm()) == DialogResult.OK) { Value = Color.FromArgb(255, d.Color); Changed?.Invoke(this, EventArgs.Empty); } base.OnClick(e); }
    }
    /// <summary>이름 · 값 · 막대가 한 덩어리인 조절 막대. 두 번 누르면 기본값</summary>
    public sealed class Dial : Control
    {
        readonly string _n; public string Named => _n; readonly double _a, _b, _d, _step; readonly Func<double, string> _f; double _v; bool _drag, _hot; public Action<double> Set; readonly double _pow; int _ks; public Action KeyClick; public int KeyState { get => _ks; set { if (_ks != value) { _ks = value; Invalidate(); } } } Rectangle KeyR => new Rectangle(Width - T.Dpi(16), T.Dpi(1), T.Dpi(16), T.Fh(18));
        public Dial(string name, double a, double b, double def, Func<double, string> f, int w, double step = 1, double pow = 1) { _n = name; _a = a; _b = b; _d = def; _f = f; _step = step; _pow = pow; _v = def; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); Font = T.Cur.Font; Size = new Size(w, T.Fh(36)); Margin = new Padding(0, 0, 0, T.Dpi(3)); Cursor = Cursors.Hand; }
        public double Value { get => _v; set { if (_drag || Math.Abs(value - _v) < 1e-9) return; _v = value; Invalidate(); } }
        /// <summary>값을 눌러 숫자로 적는다</summary>
        void Type_()
        {
            bool Num(string z, out double q) { q = 0; var m = System.Text.RegularExpressions.Regex.Match(z, @"[-+−]?\d+(\.\d+)?"); return m.Success && double.TryParse(m.Value.Replace("+", "").Replace('−', '-'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out q); } double k = 1, shown; if (!Num(_f(_v), out shown)) shown = _v; double far = Math.Abs(_b) > Math.Abs(_a) ? _b : _a; if (Num(_f(far), out double fs) && Math.Abs(fs) > 1e-6) { k = far / fs; k = k > 50 ? 100 : k < .02 ? .01 : 1; } var tb = new TextBox { Text = shown.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), BorderStyle = BorderStyle.FixedSingle, BackColor = T.Cur.Input, ForeColor = T.Cur.InputText, TextAlign = HorizontalAlignment.Right, Bounds = new Rectangle(Width - T.Dpi(70), 0, T.Dpi(68), T.Fh(20)) }; bool done = false; void End(bool ok) { if (done) return; done = true; if (ok && double.TryParse(tb.Text.Replace(',', '.').Trim('%', '°', ' ', '×'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)) Put(v * k); Controls.Remove(tb); tb.Dispose(); Invalidate(); } tb.KeyDown += (a, e) => { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; End(e.KeyCode == Keys.Enter); } }; tb.LostFocus += (a, e) => End(true); Controls.Add(tb); tb.Focus(); tb.SelectAll();
        }
        double U => Math.Pow(Math.Max(0, Math.Min(1, (_v - _a) / (_b - _a))), 1 / _pow); int BarY => Height - T.Dpi(9);
        void To(int x) { double u = Math.Max(0, Math.Min(1, (x - T.Dpi(6)) / (double)Math.Max(1, Width - T.Dpi(12)))); double v = _a + Math.Pow(u, _pow) * (_b - _a); if (Math.Abs(v - _d) < (_b - _a) * .012 && (ModifierKeys & Keys.Alt) == 0) v = _d; Put(v); }
        void Put(double v, double st = 0) { if (st <= 0) st = _step; v = Math.Max(_a, Math.Min(_b, Math.Round(v / st) * st)); if (v == _v) return; _v = v; Invalidate(); Set?.Invoke(v); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (KeyClick != null && e.Button == MouseButtons.Left && KeyR.Contains(e.Location)) { KeyClick(); return; } if (e.Button == MouseButtons.Left && e.Clicks == 1 && e.Y < T.Fh(19) && e.X > Width - T.Dpi(KeyClick != null ? 74 : 56)) { Type_(); return; } if (e.Button == MouseButtons.Left) { if (e.Clicks == 2) { _drag = false; Put(_d); } else { _drag = true; To(e.X); } } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) To(e.X); else if (!_hot) { _hot = true; Invalidate(); } base.OnMouseMove(e); } protected override void OnMouseUp(MouseEventArgs e) { _drag = false; base.OnMouseUp(e); } protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { var mk = ModifierKeys; if (Focused || (mk & Keys.Control) != 0) { bool big = (mk & Keys.Shift) != 0, fine = (mk & Keys.Alt) != 0; double st = fine ? _step / 10 : _step; Put(_v + Math.Sign(e.Delta) * st * (big ? 10 : fine ? 1 : _b - _a > 60 * _step ? 2 : 1), st); ((HandledMouseEventArgs)e).Handled = true; } base.OnMouseWheel(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.Clear(T.BackOf(Parent)); int h = T.Fh(20); if (KeyClick != null) TextRenderer.DrawText(g, _ks == 2 ? "◆" : _ks == 1 ? "◈" : "◇", t.Font, KeyR, _ks > 0 ? Theme.C(0xE8B93A) : Kit.Mix(t.SubText, T.BackOf(Parent), .3), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); TextRenderer.DrawText(g, _f(_v), t.Font, new Rectangle(0, 0, Width - (KeyClick != null ? T.Dpi(20) : 0), h), _v == _d ? t.SubText : t.Accent, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); TextRenderer.DrawText(g, I18n.T(_n), t.Font, new Rectangle(0, 0, Width - T.Dpi(64), h), t.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float x0 = T.Dpi(6), x1 = Width - T.Dpi(6), y = BarY, x = x0 + (float)U * (x1 - x0); double du = Math.Pow(Math.Max(0, Math.Min(1, (_d - _a) / (_b - _a))), 1 / _pow); float dx = x0 + (float)du * (x1 - x0);
            using (var p = new Pen(t.Dark ? t.Border : Kit.Mix(t.InputBorder, t.Window, .3), T.Dpi(4)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round }) g.DrawLine(p, x0, y, x1, y); if (Math.Abs(x - dx) > 1) using (var p = new Pen(t.Accent, T.Dpi(4))) g.DrawLine(p, dx, y, x, y); float r = T.Dpi(_drag || _hot ? 7 : 6); using (var b = new SolidBrush(t.Dark ? Color.FromArgb(236, 236, 240) : Color.White)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2); using (var p = new Pen(t.Border)) g.DrawEllipse(p, x - r, y - r, r * 2, r * 2);
        }
    }

    public sealed partial class Inspector
    {
        string ExtraKey(Clip c) => E.Edition == Edition.Cuts ? "" : "|" + (int)E.OddOf(c) + "|" + (E.TrackOf(c)?.Role) + (E.ShotOf(c) != null) + (E.TrackOf(c)?.Prev(c) != null) + (c.TIn != "") + E.Edition + (c.Text?.Anim ?? 0) + (c.Mask?.Type ?? 0) + c.Stretched + "|" + string.Join(",", c.Fx.Where(x => x.Id != "color").Select(x => x.Id + x.On)) + "|" + string.Join(",", c.AFx.Select(x => x.Id + x.On)); public static readonly HashSet<string> Folded = new HashSet<string>((Kit.Get("ins.fold", "crop") ?? "").Split(','));
        int InW => Width - Rail.W - T.Dpi(62);
        /// <summary>클립 값 하나를 다루는 막대. 끄는 동안의 변경은 되돌리기 한 번으로 묶인다</summary>
        Dial D(TCard c, long id, string name, double a, double b, double def, Func<double, string> f, Func<Clip, double> get, Action<Clip, double> set, double step = 1, double pow = 1)
        {
            var d = new Dial(name, a, b, def, f, InW, step, pow); d.Set = v => { var x = E.P.Find(id, out var tr); if (x == null || _busy || tr.Lock) return; E.Do(name, () => { foreach (var y in Same(x)) set(y, v); }, name + id); }; _live.Add(() => { var x = E.P.Find(id, out _); if (x != null) d.Value = get(x); }); KitForm.Full(c, d); return d;
        }
        /// <summary>여러 개를 골랐다면 같은 종류에 함께</summary>
        IEnumerable<Clip> Same(Clip x) => E.Sel.Contains(x.Id) && E.Sel.Count > 1 ? E.SelClips.Where(c => c.Type == x.Type) : new[] { x };
        TCheck Chk(TCard c, long id, string name, Func<Clip, bool> get, Action<Clip, bool> set) { var k = new TCheck(name); k.CheckedChanged += (s, e) => { var x = E.P.Find(id, out _); if (x == null || _busy || get(x) == k.Checked) return; E.Do(name, () => { foreach (var y in Same(x)) set(y, k.Checked); }); }; _live.Add(() => { var x = E.P.Find(id, out _); if (x != null && k.Checked != get(x)) k.Checked = get(x); }); KitForm.Full(c, k); return k; }
        TCombo Cmb(TCard c, long id, string name, string[] items, Func<Clip, int> get, Action<Clip, int> set) { var k = new TCombo((int)(InW / T.Dpi(100) * 100.0), items.Select(s => (object)I18n.T(s)).ToArray()); k.Width = InW; k.SelectedIndexChanged += (s, e) => { var x = E.P.Find(id, out _); if (x == null || _busy || k.SelectedIndex < 0 || get(x) == k.SelectedIndex) return; E.Do(name, () => { foreach (var y in Same(x)) set(y, k.SelectedIndex); }); }; _live.Add(() => { var x = E.P.Find(id, out _); if (x != null && k.SelectedIndex != get(x)) k.SelectedIndex = get(x); }); KitForm.Full(c, k); return k; }
        long Lt(Clip c) => Math.Max(0, Math.Min(c.Dur, E.Now - c.Start)); static string Pc(double v) => v.ToString("0") + "%"; static string Sg(double v) => v > 0 ? "+" + v.ToString("0") : v.ToString("0"); static string Sec(double v) => v.ToString("0.0") + I18n.T("초");
        public static double Db(double v) => v <= .001 ? -60 : 20 * Math.Log10(v); public static double Lin(double db) => db <= -60 ? 0 : Math.Pow(10, db / 20); public static string DbS(double v) => v <= -60 ? "-∞" : (v > 0 ? "+" : "") + v.ToString("0.0") + " dB";
        /// <summary>접을 수 있는 카드</summary>
        TCard Card(FlowLayoutPanel f, string key, string title, Action<TCard> fill) { if (TabOf.TryGetValue(key, out var tb) && tb != _tab) return null; bool fold = Folded.Contains(key); string ti = (fold ? "▸ " : "▾ ") + I18n.T(title); if (InW > T.Dpi(60)) for (string s0 = ti; TextRenderer.MeasureText(ti, T.Cur.CardTitle, Size.Empty, TextFormatFlags.NoPadding).Width > InW + T.Dpi(12) && s0.Length > 4;) { s0 = s0.Substring(0, s0.Length - 1); ti = s0.TrimEnd(' ', ',', '·') + "…"; } var c = new TCard(ti); if (!fold) fill(c); c.Cursor = Cursors.Hand; c.MouseClick += (s, e) => { if (e.Y > T.Fh(42)) return; if (!Folded.Remove(key)) Folded.Add(key); Kit.Set("ins.fold", string.Join(",", Folded)); BeginInvoke(new Action(Build)); }; f.Controls.Add(c); return c; }
        partial void FillClip(FlowLayoutPanel f, Clip c)
        {
            if (E.Edition == Edition.Cuts) return; long id = c.Id; var tr = E.TrackOf(c); bool sub = c.Type == "title";
            if (sub) { TextCard(f, id); MotionCard(f, c, "motionT"); DecoCard(f, c); } if (_tab == "pic") { ConvCard(f, c); OddCard(f, c); if (c.Visual && !sub) CoverCard(f, c); }
            if (c.Visual && c.Type != "adjust") Card(f, "trans", "전환", k =>
            {
                var ts = FxCat.Transitions; var ids = new[] { "" }.Concat(ts.Select(t => t.Id)).ToList(); bool seam = tr.Prev(c) != null; KitForm.Full(k, KitForm.Sub(seam ? "앞 클립과의 이음매" : "나타날 때")); Cmb(k, id, "전환", new[] { "없음" }.Concat(ts.Select(t => t.Name)).ToArray(), x => Math.Max(0, ids.IndexOf(x.TIn)), (x, i) => { x.TIn = ids[i]; x.TInDur = i == 0 ? 0 : Math.Min(x.TInDur > 0 ? x.TInDur : E.P.Snap(En.TPS * 3 / 4), E.MaxTrans(x)); });
                if (c.TIn != "") D(k, id, "전환 길이", .1, 5, .8, Sec, x => x.TInDur / (double)En.TPS, (x, v) => x.TInDur = Math.Max(E.P.Frame * 2, Math.Min(E.P.Snap((long)(v * En.TPS)), E.MaxTrans(x))), .1, 1.6); if (c.TIn != "") { KitForm.Full(k, KitForm.Sub("전환 빠르기")); Cmb(k, id, "전환 빠르기", Ed.TransEase, x => x.TInEase, (x, i) => x.TInEase = i); }
                if (tr.Clips.IndexOf(c) == tr.Clips.Count - 1 || tr.Clips[tr.Clips.IndexOf(c) + 1].Start > c.End) { KitForm.Full(k, KitForm.Sub("사라질 때")); Cmb(k, id, "끝 전환", new[] { "없음" }.Concat(ts.Select(t => t.Name)).ToArray(), x => Math.Max(0, ids.IndexOf(x.TOut)), (x, i) => { x.TOut = ids[i]; x.TOutDur = i == 0 ? 0 : Math.Min(E.P.Snap(En.TPS * 3 / 4), x.Dur); }); if (c.TOut != "") { KitForm.Full(k, KitForm.Sub("끝 전환 빠르기")); Cmb(k, id, "끝 전환 빠르기", Ed.TransEase, x => x.TOutEase, (x, i) => x.TOutEase = i); } }
            });
            if (c.Visual && c.Type != "adjust") Card(f, "pos", "크기 · 위치 · 회전", k =>
            {
                Row_(k, sub ? new[] { Bt("원래대로", "\uE72C", () => { var x = E.P.Find(id, out _); if (x != null) E.ResetLook(x); }) } : new[] { new IcoBtn(0, "화면에 맞추기 (여백)", () => FitTo(id, 0)), new IcoBtn(1, "화면 가득 채우기 (가장자리 잘림)", () => FitTo(id, 1)), new IcoBtn(5, "원본 크기", () => FitTo(id, 3)), new IcoBtn(2, "좌우 뒤집기", () => { var x = E.P.Find(id, out _); if (x != null) E.Do("좌우 뒤집기", () => { bool v = !x.FlipH; foreach (var y in Same(x)) y.FlipH = v; }); }), new IcoBtn(3, "상하 뒤집기", () => { var x = E.P.Find(id, out _); if (x != null) E.Do("상하 뒤집기", () => { bool v = !x.FlipV; foreach (var y in Same(x)) y.FlipV = v; }); }), (Control)new IcoBtn(6, "원래대로", () => { var x = E.P.Find(id, out _); if (x != null) E.ResetLook(x); }) });
                if (!sub) Keyed(D(k, id, "크기", 5, 400, 100, Pc, x => x.Scale.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.Scale, Lt(x), v / 100), 1, 2), id, x => x.Scale);
                if (!sub)
                {
                    bool free = c.Stretched || Kit.GetBool("ins.free", false); if (free) { Keyed(D(k, id, "가로 늘리기", 5, 400, 100, Pc, x => x.SX.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.SX, Lt(x), v / 100), 1, 2), id, x => x.SX); Keyed(D(k, id, "세로 늘리기", 5, 400, 100, Pc, x => x.SY.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.SY, Lt(x), v / 100), 1, 2), id, x => x.SY); }
                    var fr = new TCheck("가로 · 세로 따로") { Checked = free }; fr.CheckedChanged += (s, e) => { Kit.Set("ins.free", fr.Checked); var x = E.P.Find(id, out _); if (!fr.Checked && x != null && x.Stretched) E.Do("비율 되돌리기", () => { foreach (var y in Same(x)) { y.SX = new P(1); y.SY = new P(1); } }); BeginInvoke(new Action(Build)); }; KitForm.Full(k, fr);
                }
                Keyed(D(k, id, "가로 위치", -100, 100, 0, Sg, x => x.X.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.X, Lt(x), v / 100)), id, x => x.X); Keyed(D(k, id, "세로 위치", -100, 100, 0, Sg, x => x.Y.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.Y, Lt(x), v / 100)), id, x => x.Y); Keyed(D(k, id, "회전", -180, 180, 0, v => v.ToString("0") + "°", x => x.Rot.At(Lt(x)), (x, v) => E.PutVal(x, x.Rot, Lt(x), v)), id, x => x.Rot); KitForm.Full(k, KitForm.Sub(sub ? "미리보기에서 끌어 옮기고, 모서리로 키우고, 두 번 눌러 글을 고칩니다." : "미리보기에서 끌어 옮기고, 모서리로 키우고, 변 가운데로 한쪽만 늘리고, 바깥에서 돌립니다."));
            });
            if (c.Visual && !sub && c.Type != "adjust") { MotionCard(f, c, "motion"); MoveCard(f, id); } if (E.Edition != Edition.Cuts && _tab == "pic") StillCard(f, id);
            if (c.Visual && c.Type != "adjust") Card(f, "show", "나타나기 · 투명도", k =>
            {
                Keyed(D(k, id, "불투명도", 0, 100, 100, Pc, x => x.Opacity.At(Lt(x)) * 100, (x, v) => E.PutVal(x, x.Opacity, Lt(x), v / 100)), id, x => x.Opacity); D(k, id, "밝아지며 시작", 0, 5, 0, Sec, x => x.VIn / (double)En.TPS, (x, v) => x.VIn = Math.Min(x.Dur, (long)(v * En.TPS)), .1); D(k, id, "어두워지며 끝", 0, 5, 0, Sec, x => x.VOut / (double)En.TPS, (x, v) => x.VOut = Math.Min(x.Dur, (long)(v * En.TPS)), .1); if (!sub && c.Type != "color") Cmb(k, id, "화면 맞춤", new[] { "화면에 맞추기", "화면 가득 채우기", "늘여서 채우기", "원본 크기" }, x => x.Fit, (x, i) => x.Fit = i);
            });
            if (c.Visual && !sub && c.Type != "color" && c.Type != "adjust") Card(f, "crop", "가장자리 잘라 내기", k => { string[] n = { "왼쪽", "위", "오른쪽", "아래" }; for (int i = 0; i < 4; i++) { int q = i; D(k, id, n[i], 0, 90, 0, Pc, x => x.Crop[q] * 100, (x, v) => x.Crop[q] = Math.Min(v / 100, .95 - x.Crop[(q + 2) % 4])); } });
            if (c.Visual && !sub) Card(f, "color", "색", k =>
            {
                var d = FxCat.Get("color"); if (d == null) return; foreach (var p in d.Pars) { string pid = p.Id; var q = p; D(k, id, p.Name, p.Min, p.Max, p.Def, v => q.Id == "exposure" ? (v > 0 ? "+" : "") + (v / 100).ToString("0.00") : Sg(v), x => E.ColorFx(x, false)?.Par.TryGetValue(pid, out var y) == true ? y.At(Lt(x)) : q.Def, (x, v) => { var fx = E.ColorFx(x, true); if (!fx.Par.TryGetValue(pid, out var y)) fx.Par[pid] = y = new P(q.Def); y.Set(Lt(x), v, E.P.Frame / 2); if (fx.Par.All(z => !z.Value.Animated && z.Value.V == (d.Pars.FirstOrDefault(r => r.Id == z.Key)?.Def ?? 0))) x.Fx.Remove(fx); }); }
                var rs = new TButton("색 되돌리기"); rs.Click += (s, e) => { var x = E.P.Find(id, out _); if (x != null) E.Do("색 되돌리기", () => { foreach (var y in Same(x)) y.Fx.RemoveAll(z => z.Id == "color"); }); }; KitForm.Full(k, rs);
            });
            if (c.Timed) Card(f, "speed", "속도", k =>
            {
                D(k, id, "빠르기", .1, 8, 1, v => v.ToString("0.00") + "×", x => x.Speed, (x, v) => E.SetSpeed(x, v), .05, 2.6); var fl = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, MaximumSize = new Size(InW, 0) }; foreach (double v in new[] { .25, .5, 1, 2, 4 }) { var b = new TButton(v + "×") { Margin = new Padding(0, 0, T.Dpi(4), T.Dpi(4)) }; b.Click += (s, e) => { var x = E.P.Find(id, out _); if (x != null) E.Do("빠르기", () => { foreach (var y in Same(x).ToList()) E.SetSpeed(y, v); }); }; fl.Controls.Add(b); } KitForm.Full(k, fl); Chk(k, id, "거꾸로 재생", x => x.Rev, (x, v) => x.Rev = v); if (E.P.HasAudio(c)) Chk(k, id, "목소리 높이 그대로", x => x.Pitch, (x, v) => x.Pitch = v);
            });
            ActsCards(f, c); if (E.P.HasAudio(c)) Card(f, "audio", "소리", k =>
            {
                Keyed(D(k, id, "음량", -60, 12, 0, DbS, x => Math.Max(-60, Db(x.Vol.At(Lt(x)))), (x, v) => x.Vol.Set(Lt(x), Lin(v), E.P.Frame / 2), .5, .5), id, x => x.Vol); Keyed(D(k, id, "좌우", -100, 100, 0, v => v == 0 ? I18n.T("가운데") : Sg(v), x => x.Pan.At(Lt(x)) * 100, (x, v) => x.Pan.Set(Lt(x), v / 100, E.P.Frame / 2)), id, x => x.Pan); D(k, id, "점점 크게", 0, 10, 0, Sec, x => x.AIn / (double)En.TPS, (x, v) => x.AIn = Math.Min(x.Dur, (long)(v * En.TPS)), .1, 1.6); D(k, id, "점점 작게", 0, 10, 0, Sec, x => x.AOut / (double)En.TPS, (x, v) => x.AOut = Math.Min(x.Dur, (long)(v * En.TPS)), .1, 1.6); Chk(k, id, "소리 끄기", x => x.Mute, (x, v) => x.Mute = v);
                var reset = new TButton("소리 초기화…"); reset.Click += (s,e) => ResetMenu(reset); KitForm.Full(k,reset);
                var link = new TCheck("분리 소리 연동") { Checked = Ed.LinkSound };
                link.CheckedChanged += (s, e) => Ed.LinkSound = link.Checked;
                KitForm.Full(k, link);
                var media = E.P.MediaOf(c);
                int na = media?.Audio ?? 0;
                if (na > 0 && media.SoundInfo.Length > 0) KitForm.Full(k, KitForm.Sub(media.SoundInfo));
                if (na > 1)
                {
                    var split = new TButton("소리 줄기별로 나누기") { Enabled = !c.Mute && !E.TrackOf(c).Lock };
                    split.Click += (s, e) => { var x = E.P.Find(id, out _); if (x != null) E.SplitStreams(x); };
                    KitForm.Full(k, split);
                }
                foreach (int dir in new[] { -1, 1 })
                {
                    var match = new TButton(dir < 0 ? "앞 클립에 음량 맞추기" : "뒤 클립에 음량 맞추기");
                    match.Click += (s, e) => (FindForm() as MainForm)?.MatchNeighbor(id, dir);
                    KitForm.Full(k, match);
                }
                if (na > 1) Cmb(k, id, "소리 줄기", Enumerable.Range(1, na).Select(i => media.StreamLabel(i - 1)).ToArray(), x => Math.Max(0, x.AStream), (x, i) => x.AStream = i); { var lb = new TButton("음량을 목표에 맞추기 (LUFS)…"); lb.Click += (s, e) => Run?.Invoke("loud"); KitForm.Full(k, lb); } if (c.Type == "video") { var b = new TButton("소리 떼어 내기"); b.Click += (s, e) => { var x = E.P.Find(id, out _); if (x != null) E.DetachAudio(x); }; KitForm.Full(k, b); }
            });
        }
        void FitTo(long id, int fit) { var x = E.P.Find(id, out _); if (x == null) return; foreach (var y in Same(x).ToList()) E.Fit_(y, fit); }
        static string[] _fonts; static string[] Fonts { get { if (_fonts == null) using (var f = new InstalledFontCollection()) _fonts = f.Families.Select(x => x.Name).Where(x => x != "").ToArray(); return _fonts; } }
        public TextBox TextBox_;
        void TextCard(FlowLayoutPanel f, long id) => Card(f, "text", "자막", k =>
        {
            Clip C() { var x = E.P.Find(id, out _); return x?.Text == null ? null : x; } void Up(string n, Action<TextS> a) { var x = C(); if (x == null || _busy) return; E.Do(n, () => { foreach (var y in Same(x)) a(y.Text); }, n + id); Subs.Style = x.Text; }
            var tb = new TextBox { Multiline = true, AcceptsReturn = true, BorderStyle = BorderStyle.FixedSingle, BackColor = T.Cur.Input, ForeColor = T.Cur.InputText, Font = T.Cur.Font, Width = InW, Height = T.Fh(66), ScrollBars = ScrollBars.None }; TextBox_ = tb; tb.TextChanged += (s, e) => { var x = C(); if (x == null || _busy) return; string v = tb.Text.Replace("\r\n", "\n"); if (v != x.Text.Text) E.Do("자막 고치기", () => x.Text.Text = v, "tx" + id); }; _live.Add(() => { var x = C(); if (x != null && !tb.Focused) { string v = x.Text.Text.Replace("\n", "\r\n"); if (tb.Text != v) tb.Text = v; } }); KitForm.Full(k, tb);
            var fn = Fonts.ToList(); var cf = new TCombo(100, fn.Cast<object>().ToArray()) { Width = InW }; cf.SelectedIndexChanged += (s, e) => { if (cf.SelectedIndex >= 0) Up("글꼴", t => t.Font = fn[cf.SelectedIndex]); }; _live.Add(() => { var x = C(); if (x == null) return; int i = fn.IndexOf(x.Text.Font); if (i < 0) i = fn.FindIndex(q => q == "Malgun Gothic" && x.Text.Font == "맑은 고딕" || q == "맑은 고딕" && x.Text.Font == "Malgun Gothic"); if (cf.SelectedIndex != i) cf.SelectedIndex = i; }); KitForm.Full(k, cf);
            void Ds(string n, double a, double b, double d, Func<double, string> fmt, Func<TextS, double> g, Action<TextS, double> st, double step = .1, double pow = 1) => D(k, id, n, a, b, d, fmt, x => g(x.Text), (x, v) => { st(x.Text, v); Subs.Style = x.Text; }, step, pow); Ds("글자 크기", 1, 30, 5.2, v => v.ToString("0.0"), t => t.Size, (t, v) => t.Size = v, .1, 2);
            ColorBtn Cb(Func<TextS, uint> g, Action<TextS, uint> st, string n) { var b = new ColorBtn(Color.White); b.Changed += (s, e) => { uint rgb = (uint)b.Value.ToArgb() & 0xFFFFFF; Up(n, t => { uint al = g(t) & 0xFF000000; st(t, (al == 0 ? 0xFF000000 : al) | rgb); }); }; _live.Add(() => { var x = C(); if (x != null) b.Value = Color.FromArgb((int)(g(x.Text) | 0xFF000000)); }); return b; }
            Control Rw(string n, params Control[] cs) { var p = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = false }; p.Controls.Add(new Label { Text = I18n.T(n), AutoSize = false, Width = Math.Max(T.Dpi(56), new[] { n, "글자색", "외곽선" }.Max(z => TextRenderer.MeasureText(I18n.T(z), T.Cur.Font).Width)), Height = T.Dpi(28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0) }); p.Controls.AddRange(cs); KitForm.Full(k, p); return p; }
            var bd = new TCheck("굵게"); bd.CheckedChanged += (s, e) => Up("굵게", t => t.Bold = bd.Checked); _live.Add(() => { var x = C(); if (x != null && bd.Checked != x.Text.Bold) bd.Checked = x.Text.Bold; }); Rw("글자색", Cb(t => t.Color, (t, v) => t.Color = v, "글자색"), bd); Rw("외곽선", Cb(t => t.Outline, (t, v) => t.Outline = v, "외곽선")); Ds("외곽선 굵기", 0, 3, .35, v => v.ToString("0.00"), t => t.OutlineW, (t, v) => t.OutlineW = v, .05); Ds("그림자", 0, 3, 0, v => v.ToString("0.00"), t => t.ShadowD, (t, v) => { t.ShadowD = v; if (t.Shadow >> 24 == 0) t.Shadow = 0xA0000000; }, .05);
            Ds("배경 상자", 0, 100, 0, Pc, t => Math.Round((t.Box >> 24) / 2.55), (t, v) => t.Box = (uint)Math.Round(v * 2.55) << 24 | t.Box & 0xFFFFFF, 1); Ds("줄 간격", .8, 2.5, 1.2, v => v.ToString("0.00"), t => t.LineH, (t, v) => t.LineH = v, .05);
            KitForm.Full(k, KitForm.Sub("움직임")); var am = new TCombo(100, Ed.Anims.Select(a => (object)I18n.T(a)).ToArray()) { Width = InW, SelectedIndex = -1 }; am.SelectedIndexChanged += (s, e) => { var x = C(); if (x != null && !_busy && am.SelectedIndex >= 0) { int q = am.SelectedIndex; foreach (var y in Same(x).ToList()) E.TextAnim(y, q); } }; _live.Add(() => { var x = C(); if (x == null) return; int a = x.Text.Anim, i = a == 1 ? 4 : a == 2 ? 5 : a >= 3 ? a + 6 : x.Scale.Animated || x.X.Animated || x.Y.Animated || x.Rot.Animated ? -1 : x.VIn > 0 && x.VOut > 0 ? 1 : x.VIn + x.VOut > 0 ? -1 : 0; if (am.SelectedIndex != i) am.SelectedIndex = i; }); KitForm.Full(k, am); if (C()?.Text.Anim == 2) Rw("차오를 색", Cb(t => t.Color2, (t, v) => t.Color2 = v, "차오를 색"));
            var al = new TSegment("왼쪽", "가운데", "오른쪽"); al.SelectedIndexChanged += (s, e) => Up("정렬", t => t.Align = al.SelectedIndex); _live.Add(() => { var x = C(); if (x != null && al.SelectedIndex != x.Text.Align) al.SelectedIndex = x.Text.Align; }); KitForm.Full(k, al);
            var ps = new TSegment("위", "가운데", "아래"); ps.SelectedIndexChanged += (s, e) => { var x = C(); if (x == null || _busy) return; int v = ps.SelectedIndex; E.Do("자막 위치", () => { foreach (var y in Same(x)) { y.Text.VAlign = v; y.X = new P(0); y.Y = new P(v == 0 ? -.43 : v == 1 ? 0 : .43); } }); Subs.Style = x.Text; }; _live.Add(() => { var x = C(); if (x != null && ps.SelectedIndex != x.Text.VAlign) ps.SelectedIndex = x.Text.VAlign; }); KitForm.Full(k, ps);
            var all = new TButton("모든 자막에 적용"); all.Click += (s, e) => { var x = C(); if (x == null) return; Subs.Style = x.Text; if (x.Text.VAlign != 1) Subs.StyleY = Math.Abs(x.Y.V); E.StyleAll(x); E.Say(I18n.T("모양과 위치를 모든 자막에 적용했습니다.")); }; KitForm.Full(k, all);
        });
    }
}
