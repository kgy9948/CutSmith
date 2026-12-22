// Acts 판: 효과 사슬 · 마스크 · 섞기 · 조정 레이어 · 키프레임
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        /// <summary>조정 레이어(아래 모든 화면에 효과) 또는 단색 배경</summary>
        public Clip AddLayer(string type, long at, long dur, uint color) { var c = new Clip { Id = P.NextId++, Type = type, Dur = Math.Max(P.Frame, P.Snap(dur)), Color = color, Name = I18n.T(type == "adjust" ? "조정 레이어" : "단색") }; Do(type == "adjust" ? "조정 레이어 넣기" : "단색 넣기", () => PutFree(c, at)); Select(c.Id); return c; }
        public void AddFx(string id) { var cs = SelClips.Where(c => c.Visual).ToList(); if (cs.Count == 0) { var c = P.Tracks.Where(t => t.Video && !t.Hide && t.Role == "").Reverse().Select(t => t.At(_now)).FirstOrDefault(c => c != null); if (c == null) { Say(I18n.T("효과를 넣을 클립을 먼저 고르세요.")); return; } cs.Add(c); Select(c.Id); } Do("효과 넣기", () => { foreach (var c in cs) c.Fx.Add(FxCat.Make(id)); }); }
        public void AddAFx(string id) { var cs = SelClips.Where(c => P.HasAudio(c)).ToList(); if (cs.Count == 0) { var c = P.Tracks.Select(t => t.At(_now)).FirstOrDefault(c => c != null && (P.HasAudio(c))); if (c == null) { Say(I18n.T("소리가 있는 클립을 먼저 고르세요.")); return; } cs.Add(c); Select(c.Id); } Do("소리 효과 넣기", () => { foreach (var c in cs) c.AFx.Add(AudioFx.Make(id)); }); }
        /// <summary>복사해 둔 클립의 꾸밈(효과 · 색 · 위치 · 소리)만 고른 클립에</summary>
        public void PasteLook() { var s = _clip.FirstOrDefault(); var cs = SelClips; if (s == null || cs.Count == 0) return; Do("꾸밈 붙여넣기", () => { foreach (var c in cs) { var n = s.Copy(0); if (c.Visual && s.Visual) { c.Fx = n.Fx; c.Mask = n.Mask; c.Blend = n.Blend; c.Opacity = n.Opacity; if (c.Type != "title") { c.Scale = n.Scale; c.X = n.X; c.Y = n.Y; c.Rot = n.Rot; c.Crop = n.Crop; c.Fit = n.Fit; c.FlipH = n.FlipH; c.FlipV = n.FlipV; } else if (s.Type == "title") { string t = c.Text.Text; c.Text = n.Text; c.Text.Text = t; c.X = n.X; c.Y = n.Y; } } c.AFx = n.AFx; c.Vol = n.Vol; c.Pan = n.Pan; } }); }
    }
    /// <summary>효과 고르기: 찾기 · 갈래 · 이름. 누르면 고른 클립에 들어간다</summary>
    public sealed partial class FxBrowser : Control
    {
        readonly Ed E; readonly TInput _find; readonly TSegment _kind; readonly List _l; sealed class It { public string Head, Id, Name; public int Kind; public bool User; } readonly List<It> _it = new List<It>();
        sealed class List : Control { public List() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); } }
        int _sy, _hot = -1; public ContextMenuStrip More;
        public FxBrowser(Ed e)
        {
            E = e; BackColor = T.Cur.Window; Dock = DockStyle.Fill; _find = new TInput(200); _kind = new TSegment("화면", "소리") { SelectedIndex = 0 }; _l = new List { BackColor = T.Cur.Window, Font = T.Cur.Font, Cursor = Cursors.Hand }; Controls.Add(_l); Controls.Add(_find); Controls.Add(_kind); _find.Box.TextChanged += (s, a) => { _sy = 0; Load_(); }; _kind.SelectedIndexChanged += (s, a) => { _sy = 0; Load_(); }; _l.Paint += Draw; _l.MouseWheel += (s, a) => { _sy -= a.Delta / 2; Clamp(); _l.Invalidate(); }; _l.MouseMove += (s, a) => { int h = At(a.Y); if (h != _hot) { _hot = h; _l.Invalidate(); } }; _l.MouseLeave += (s, a) => { _hot = -1; _l.Invalidate(); }; _l.MouseDown += (s, a) => { _l.Focus(); int i = At(a.Y); if (i < 0 || _it[i].Head != null) return; if (a.Button == MouseButtons.Left) Use(_it[i]); }; Load_();
        }
        void Use(It i) { if (i.Kind == 0) E.AddFx(i.Id); else if (i.Kind == 1) E.AddAFx(i.Id); else E.AddLayer(i.Id, E.Now, En.TPS * 5, i.Id == "color" ? 0xFF1E1E28 : 0); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_l == null) return; int p = T.Dpi(12); _kind.Location = new Point(Math.Max(0, (Width - _kind.Width) / 2), T.Dpi(6)); _find.SetBounds(p, _kind.Bottom + T.Dpi(8), Width - p * 2, _find.Height); int y = _find.Bottom + T.Dpi(6); _l.SetBounds(0, y, Width, Math.Max(10, Height - y)); }
        public void Load_()
        {
            _it.Clear(); string q = _find.Box.Text.Trim(); bool M(params string[] s) => q == "" || s.Any(x => x != null && x.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0); string g = null; void H(string s) { if (g != s) { g = s; _it.Add(new It { Head = s }); } }
            if (_kind.SelectedIndex == 0) { if (M("조정 레이어", "Adjustment")) { H(I18n.T("층")); _it.Add(new It { Id = "adjust", Name = I18n.T("조정 레이어 (아래 전체에 효과)"), Kind = 2 }); } if (M("단색", "Solid")) { H(I18n.T("층")); _it.Add(new It { Id = "color", Name = I18n.T("단색 배경"), Kind = 2 }); } string[] ord = { "키", "흐리게 · 선명하게", "색", "스타일", "변형", "빛 · 입자", "테두리 · 가리기" }; foreach (var f in FxCat.All.Where(f => f.Kind == "video").OrderBy(f => { int i = Array.IndexOf(ord, f.GroupKo); return i < 0 ? 99 : i; })) if (M(f.Ko, f.En, f.Id, f.GroupKo)) { H(f.User ? I18n.T("내가 넣은 효과") : f.Group); _it.Add(new It { Id = f.Id, Name = f.Name, User = f.User }); } }
            else foreach (var f in AudioFx.All) if (M(f.Ko, f.En, f.Id, f.GKo)) { H(f.Group); _it.Add(new It { Id = f.Id, Name = f.Name, Kind = 1 }); } Clamp(); _l.Invalidate();
        }
        int H1 => T.Fh(30); void Clamp() => _sy = Math.Max(0, Math.Min(_sy, _it.Count * H1 - _l.Height + T.Dpi(6))); int At(int y) { int i = (y + _sy) / H1; return i >= 0 && i < _it.Count ? i : -1; }
        void Draw(object o, PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; if (_it.Count == 0) TextRenderer.DrawText(g, I18n.T("찾는 효과가 없습니다."), t.Font, new Rectangle(0, T.Dpi(20), _l.Width, T.Fh(30)), t.SubText, TextFormatFlags.HorizontalCenter);
            for (int i = Math.Max(0, _sy / H1); i < _it.Count && i * H1 - _sy < _l.Height; i++) { var x = _it[i]; var r = new Rectangle(T.Dpi(8), i * H1 - _sy, _l.Width - T.Dpi(16), H1 - T.Dpi(2)); if (x.Head != null) { TextRenderer.DrawText(g, x.Head, t.Small, new Rectangle(r.X + T.Dpi(6), r.Y, r.Width, r.Height - T.Dpi(2)), t.Accent, TextFormatFlags.Bottom | TextFormatFlags.NoPadding); continue; } if (i == _hot) { using (var p = Theme.RoundRect(r, T.Dpi(7))) using (var b = new SolidBrush(t.Hover)) g.FillPath(b, p); TextRenderer.DrawText(g, "\uE710", GlyphBar.Glyph, new Rectangle(r.Right - T.Dpi(30), r.Y, T.Dpi(28), r.Height), t.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); } TextRenderer.DrawText(g, x.Name, t.Font, new Rectangle(r.X + T.Dpi(14), r.Y, r.Width - T.Dpi(44), r.Height), t.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis); }
        }
    }
    public sealed partial class Inspector
    {
        static readonly string[] Blends = { "보통", "곱하기", "스크린", "오버레이", "더하기", "어둡게", "밝게", "차이", "소프트 라이트", "하드 라이트", "색 닷지", "색 번", "선형 번", "제외", "빼기 (섞기)", "나누기 (섞기)", "색상", "채도", "색", "광도" };
        static readonly HashSet<string> Switch = new HashSet<string> { "viewkey", "inv", "blue", "radial", "mono", "only", "vert", "flip", "round1" };   // 0 · 1 만 있는 값은 켜고 끄기로
        /// <summary>키프레임을 넣을 수 있게 만든다 (Acts)</summary>
        void Keyed(Dial d, long id, Func<Clip, P> pf)
        {
            if (E.Edition < Edition.Acts) return; Clip C() => E.P.Find(id, out _); P V() { var c = C(); return c == null ? null : pf(c); } long tol() => E.P.Frame / 2; int Ix(P p, long t) => p?.K == null ? -1 : p.K.FindIndex(k => Math.Abs(k.T - t) <= tol());
            void Tog() { var c = C(); var p = V(); if (c == null || p == null) return; if (E.Now < c.Start || E.Now > c.End) { E.Say(I18n.T("지금 선을 이 클립 위에 놓아 주세요.")); return; } long t = Lt(c); E.Do("키프레임", () => { int i = Ix(p, t); if (i >= 0) { double v = p.K[i].V; p.K.RemoveAt(i); if (p.K.Count == 0) { p.K = null; p.V = v; } } else { if (p.K == null) p.K = new List<Kf>(); p.K.Add(new Kf { T = t, V = p.At(t), Ease = 1 }); p.K.Sort((a, b) => a.T.CompareTo(b.T)); } }); }
            d.KeyClick = Tog; _live.Add(() => { var c = C(); var p = V(); d.KeyState = p == null ? 0 : Ix(p, Lt(c)) >= 0 ? 2 : p.Animated ? 1 : 0; });
            var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font, ShowImageMargin = false }; m.Opening += (s, e) =>
            {
                m.Items.Clear(); e.Cancel = false; var c = C(); var p = V(); if (p == null) return; void A(string n, Action a, bool en = true, bool ck = false) { var it = new ToolStripMenuItem(I18n.T(n)) { Enabled = en, Checked = ck }; it.Click += (x, y) => a(); m.Items.Add(it); } long t = Lt(c); int ix = Ix(p, t), seg = p.K == null ? -1 : p.K.FindLastIndex(k => k.T <= t + tol()); A(ix >= 0 ? "키프레임 빼기" : "키프레임 넣기", Tog); A("앞 키프레임으로", () => { var k = p.K.Where(q => q.T < t - tol()).ToList(); if (k.Count > 0) E.Seek(c.Start + k.Last().T); }, p.Animated); A("다음 키프레임으로", () => { var k = p.K.Where(q => q.T > t + tol()).ToList(); if (k.Count > 0) E.Seek(c.Start + k[0].T); }, p.Animated); m.Items.Add(new ToolStripSeparator()); string[] es = { "일정하게", "부드럽게", "멈췄다 바뀜", "점점 빠르게", "점점 느리게" }; int[] ord = { 1, 0, 3, 4, 2 }; foreach (int q in ord) { int z = q; A(es[q], () => E.Do("키프레임 모양", () => { var k = p.K[seg]; k.Ease = z; p.K[seg] = k; }), seg >= 0, seg >= 0 && p.K[seg].Ease == z); } m.Items.Add(new ToolStripSeparator()); A("키프레임 모두 지우기", () => E.Do("키프레임 모두 지우기", () => { p.V = p.At(t); p.K = null; }), p.Animated);
            }; m.Items.Add("-"); d.ContextMenuStrip = m;
        }
        void ActsCards(FlowLayoutPanel f, Clip c)
        {
            if (E.Edition < Edition.Acts) return; long id = c.Id; Clip C() => E.P.Find(id, out _);
            if (c.Visual) Card(f, "fx", "효과", k =>
            {
                var fx = c.Fx.Where(x => x.Id != "color").ToList(); if (fx.Count == 0) KitForm.Full(k, KitForm.Sub("왼쪽 효과 탭에서 누르면 여기에 쌓입니다. 위에서부터 차례로 적용됩니다.")); foreach (var x in fx) { int ix = c.Fx.IndexOf(x); var d = FxCat.Get(x.Id); Stack(k, d?.Name ?? x.Id, x.On, () => C()?.Fx, ix); if (d == null) { KitForm.Full(k, KitForm.Sub("이 효과 파일을 찾을 수 없습니다.")); continue; } if (!x.On) continue; string er = E.Player == IntPtr.Zero ? "" : En.FxError(E.Player, x.Id); if (er != "") { var l = KitForm.Sub(er); l.MaximumSize = new Size(InW, 0); l.ForeColor = T.Cur.Danger; KitForm.Full(k, l); }
                    if (x.Id == "lut") { var b = new TButton(x.File == null ? I18n.T("LUT 파일 고르기 (.cube)…") : Names.Keep(Path.GetFileName(x.File)), BtnKind.Normal, "\uE8E5"); b.Click += (s, e) => { using (var o = new OpenFileDialog { Filter = "LUT|*.cube" }) if (o.ShowDialog(FindForm()) == DialogResult.OK) { var q = C(); if (q != null) { E.Do("LUT", () => q.Fx[ix].File = o.FileName); Build(); } } }; KitForm.Full(k, b); }
                    foreach (var p in d.Pars) Par(k, id, ix, p, a => a.Fx); }
            });
            if (c.Visual) Card(f, "blend", "섞기 · 마스크", k =>
            {
                if (c.Type != "adjust") { KitForm.Full(k, KitForm.Sub("섞는 방식")); Cmb(k, id, "섞는 방식", Blends, x => x.Blend, (x, i) => x.Blend = i); } KitForm.Full(k, KitForm.Sub("마스크")); Cmb(k, id, "마스크", new[] { "없음", "네모", "동그라미", "반으로 나누기", "펜으로 그리기" }, x => x.Mask?.Type ?? 0, (x, i) => { if (i == 0) x.Mask = null; else { bool pen = x.Mask?.Type == 4; if (x.Mask == null) x.Mask = new MaskS(); x.Mask.Type = i; if (i == 4 && !pen) { x.Mask.W = new P(100); x.Mask.H = new P(100); x.Mask.X = new P(0); x.Mask.Y = new P(0); x.Mask.Feather = new P(1); if (x.Mask.Pts == null) x.Mask.Pts = new[] { .3, .25, .7, .25, .8, .6, .5, .85, .2, .6 }; } else if (i != 4 && pen) { x.Mask.W = new P(50); x.Mask.H = new P(50); } } }); if (c.Type != "adjust" && E.TrackOf(c)?.Role != "sub") { KitForm.Full(k, KitForm.Sub("위 트랙을 틀로 쓰기 (매트)")); Cmb(k, id, "매트", Ed.Mattes, x => x.Matte, (x, i) => x.Matte = i); } if ((c.Mask?.Type ?? 0) == 0) return; if (c.Mask.Type == 4) { var pb = new TButton("모양 그리기 · 고치기", BtnKind.Normal, "\uE70F") { AutoWidth = false, Width = InW }; pb.Click += (s, e) => PickPen?.Invoke(id); KitForm.Full(k, pb); Chk(k, id, "곡선으로 부드럽게", x => x.Mask?.Smooth ?? false, (x, v) => { if (x.Mask != null) x.Mask.Smooth = v; }); }
                Chk(k, id, "바깥쪽 남기기", x => x.Mask?.Inv ?? false, (x, v) => { if (x.Mask != null) x.Mask.Inv = v; }); void M(string n, double a, double b, double df, Func<double, string> fm, Func<MaskS, P> g) { var d = D(k, id, n, a, b, df, fm, x => x.Mask == null ? df : g(x.Mask).At(Lt(x)), (x, v) => { if (x.Mask != null) g(x.Mask).Set(Lt(x), v, E.P.Frame / 2); }); Keyed(d, id, x => x.Mask == null ? null : g(x.Mask)); } M("마스크 가로", -100, 100, 0, Sg, q => q.X); M("마스크 세로", -100, 100, 0, Sg, q => q.Y); M("마스크 폭", 1, 200, c.Mask.Type == 4 ? 100 : 50, Pc, q => q.W); M("마스크 높이", 1, 200, c.Mask.Type == 4 ? 100 : 50, Pc, q => q.H); M("마스크 회전", -180, 180, 0, v => v.ToString("0") + "°", q => q.Rot); M("가장자리 부드럽게", 0, 100, 5, Pc, q => q.Feather); if (c.Mask.Type == 1) M("모서리 둥글게", 0, 100, 0, Pc, q => q.Round);
            });
            if (E.P.HasAudio(c)) Card(f, "afx", "소리 효과", k => { if (c.AFx.Count == 0) KitForm.Full(k, KitForm.Sub("왼쪽 효과 탭 › 소리에서 고르면 여기에 쌓입니다.")); for (int i = 0; i < c.AFx.Count; i++) { var x = c.AFx[i]; var d = AudioFx.Get(x.Id); Stack(k, d?.Name ?? x.Id, x.On, () => C()?.AFx, i); if (d != null && x.On) foreach (var p in d.Pars) Par(k, id, i, p, a => a.AFx, false); } });
            if (c.Type == "color") Card(f, "solid", "단색", k => { var b = new ColorBtn(Color.FromArgb((int)(c.Color | 0xFF000000)), 90); b.Changed += (s, e) => { var x = C(); if (x != null) E.Do("색", () => x.Color = 0xFF000000 | (uint)b.Value.ToArgb() & 0xFFFFFF); }; KitForm.Full(k, b); });
        }
        /// <summary>효과 하나의 머리 줄: 켜고 끄기 · 위아래 · 빼기</summary>
        void Stack(TCard k, string name, bool on, Func<List<FxI>> l, int ix)
        {
            var p = new Panel { Width = InW, Height = T.Fh(30), BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, 0) }; var ck = new TCheck(name) { Checked = on, Location = new Point(0, T.Dpi(3)) }; ck.CheckedChanged += (s, e) => { var q = l(); if (q == null || ix >= q.Count || q[ix].On == ck.Checked) return; E.Do("효과 켜고 끄기", () => q[ix].On = ck.Checked); BeginInvoke(new Action(Build)); };
            int x0 = InW; void B(string g, string tip, Action<List<FxI>> a) { x0 -= T.Dpi(24); var b = new Label { Text = g, Font = GlyphBar.Glyph, AutoSize = false, Size = new Size(T.Dpi(24), T.Fh(28)), Location = new Point(x0, 0), TextAlign = ContentAlignment.MiddleCenter, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, Cursor = Cursors.Hand, AccessibleName = I18n.T(tip) }; b.MouseEnter += (s, e) => b.ForeColor = T.Cur.Accent; b.MouseLeave += (s, e) => b.ForeColor = T.Cur.SubText; b.Click += (s, e) => { var q = l(); if (q == null || ix >= q.Count) return; E.Do(tip, () => a(q)); BeginInvoke(new Action(Build)); }; p.Controls.Add(b); b.BringToFront(); }
            B("\uE711", "효과 빼기", q => q.RemoveAt(ix)); B("\uE74B", "효과 아래로", q => { if (ix + 1 < q.Count) { var t = q[ix]; q[ix] = q[ix + 1]; q[ix + 1] = t; } }); B("\uE74A", "효과 위로", q => { if (ix > 0) { var t = q[ix]; q[ix] = q[ix - 1]; q[ix - 1] = t; } }); p.Controls.Add(ck); ck.Visible = true; KitForm.Full(k, p);
        }
        void Par(TCard k, long id, int ix, FxPar p, Func<Clip, List<FxI>> l, bool keys = true)
        {
            Clip C() => E.P.Find(id, out _); FxI F(Clip x) { var q = l(x); return ix < q.Count ? q[ix] : null; } P G(Clip x, string n, double df) { var f = F(x); if (f == null) return null; if (!f.Par.TryGetValue(n, out var v)) f.Par[n] = v = new P(df); return v; }
            if (p.Color) { var pn = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = false }; pn.Controls.Add(new Label { Text = p.Name, AutoSize = false, Width = T.Dpi(120), Height = T.Dpi(28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0) }); var b = new ColorBtn(Color.White, 60); int c0 = (int)p.Def; double Q(Clip x, string s, int sh) => G(x, p.Id + s, (c0 >> sh & 255) / 255.0)?.V ?? 0; b.Changed += (s, e) => { var x = C(); if (x == null) return; E.Do(p.Name, () => { G(x, p.Id + ".r", 0).V = b.Value.R / 255.0; G(x, p.Id + ".g", 0).V = b.Value.G / 255.0; G(x, p.Id + ".b", 0).V = b.Value.B / 255.0; }); }; _live.Add(() => { var x = C(); if (x != null && F(x) != null) b.Value = Color.FromArgb((int)Math.Round(Q(x, ".r", 16) * 255), (int)Math.Round(Q(x, ".g", 8) * 255), (int)Math.Round(Q(x, ".b", 0) * 255)); }); pn.Controls.Add(b); if (p.Id == "keycol" || p.Id == "tgt") { var pk = new TButton("", BtnKind.Normal, "\uEF3C") { Margin = new Padding(0) }; pk.Click += (s, e) => PickColor?.Invoke(q => { b.Value = q; var x = C(); if (x != null) E.Do(p.Name, () => { G(x, p.Id + ".r", 0).V = q.R / 255.0; G(x, p.Id + ".g", 0).V = q.G / 255.0; G(x, p.Id + ".b", 0).V = q.B / 255.0; }); }, id); pn.Controls.Add(pk); } KitForm.Full(k, pn); return; }
            if (Switch.Contains(p.Id) && p.Min == 0 && p.Max == 1) { var ck = new TCheck(p.Name); ck.CheckedChanged += (s, e) => { var x = C(); var v = x == null ? null : G(x, p.Id, p.Def); if (_busy || v == null || (v.V > .5) == ck.Checked) return; E.Do(p.Name, () => v.V = ck.Checked ? 1 : 0); }; _live.Add(() => { var x = C(); var v = x == null ? null : G(x, p.Id, p.Def); if (v != null && ck.Checked != v.V > .5) ck.Checked = v.V > .5; }); KitForm.Full(k, ck); return; }
            double st = p.Max - p.Min <= 5 ? .05 : p.Max - p.Min <= 30 ? .1 : 1; var d = new Dial(p.Name, p.Min, p.Max, p.Def, v => st < 1 ? v.ToString("0.##") : v.ToString("0"), InW, st); d.Set = v => { var x = C(); if (x == null || _busy || F(x) == null) return; E.Do(p.Name, () => { foreach (var y in Same(x)) { var f = F(y); if (f != null && f.Id == F(x).Id) G(y, p.Id, p.Def).Set(Lt(y), v, E.P.Frame / 2); } }, p.Id + ix + "@" + id); }; _live.Add(() => { var x = C(); var v = x == null ? null : G(x, p.Id, p.Def); if (v != null) d.Value = v.At(Lt(x)); }); if (keys) Keyed(d, id, x => G(x, p.Id, p.Def)); KitForm.Full(k, d);
        }
        public Action<Action<Color>, long> PickColor;
    }
    sealed class ColorPick : Control
    {
        readonly Bitmap _b; Rectangle _v; Point _m = new Point(-999, 0); public Action<Color?> Done; public ColorPick(Bitmap b, Rectangle v) { _b = b; _v = v; Cursor = Cursors.Cross; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); } protected override void Dispose(bool d) { if (d) _b?.Dispose(); base.Dispose(d); }
        Color? At(Point p) { if (_b == null || !_v.Contains(p)) return null; int r = 0, g = 0, b = 0, n = 0; for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) { int X = p.X - _v.X + x, Y = p.Y - _v.Y + y; if (X < 0 || Y < 0 || X >= _b.Width || Y >= _b.Height) continue; var c = _b.GetPixel(X, Y); r += c.R; g += c.G; b += c.B; n++; } return Color.FromArgb(r / n, g / n, b / n); }
        void End(Color? c) { var f = Done; Done = null; f?.Invoke(c); } protected override bool IsInputKey(Keys k) => k == Keys.Escape || base.IsInputKey(k); protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) End(null); } protected override void OnMouseMove(MouseEventArgs e) { _m = e.Location; Invalidate(); } protected override void OnMouseDown(MouseEventArgs e) { End(e.Button == MouseButtons.Left ? At(e.Location) : null); }
        protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; g.Clear(Color.Black); if (_b != null) g.DrawImageUnscaled(_b, _v.Location); var c = At(_m); if (c != null) { g.SmoothingMode = SmoothingMode.AntiAlias; var r = new Rectangle(_m.X + T.Dpi(14), _m.Y - T.Dpi(48), T.Dpi(40), T.Dpi(40)); using (var b = new SolidBrush(c.Value)) g.FillEllipse(b, r); using (var p = new Pen(Color.White, T.Dpi(3))) g.DrawEllipse(p, r); } TextRenderer.DrawText(g, I18n.T("화면에서 지울 색을 누르세요 (Esc 취소)"), T.Cur.Font, new Rectangle(0, T.Dpi(12), Width, T.Fh(26)), Color.White, Color.FromArgb(20, 20, 24), TextFormatFlags.HorizontalCenter); }
    }
    public sealed partial class Preview
    {
        /// <summary>지금 화면(그 클립의 효과를 끈 상태)에서 색을 고르게 한다</summary>
        public void PickColor(Action<Color> done, long clip)
        {
            if (E.P.Dur == 0 || E.Player == IntPtr.Zero) return; E.Pause(); double k = Math.Min(Width / (double)E.P.W, Height / (double)E.P.H); int w = Math.Max(16, (int)(E.P.W * k)) & ~1, h = Math.Max(16, (int)(E.P.H * k)) & ~1; var c = E.P.Find(clip, out _); var on = c?.Fx.Select(f => f.On).ToList(); if (c != null) { foreach (var f in c.Fx) f.On = false; E.Push(); } Bitmap b; try { b = MainForm.Frame(E, E.Now, w, h); } finally { if (c != null) { for (int i = 0; i < on.Count; i++) c.Fx[i].On = on[i]; E.Push(); } }
            ColorPick z = null; z = new ColorPick(b, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h)) { Dock = DockStyle.Fill, Done = r => BeginInvoke(new Action(() => { Controls.Remove(z); z.Dispose(); if (r != null) done(r.Value); })) }; Controls.Add(z); z.BringToFront(); z.Focus();
        }
    }
}
