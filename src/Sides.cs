// 양옆 판: 오른쪽은 고른 것에 필요한 것부터 탭으로, 왼쪽은 넣을 것들. 판(Cuts · Edits · Acts)에 없는 기능은 어디 있는지 말하고 그 자리에서 바꿀 수 있게 한다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>고른 클립의 이름 줄: 이름과 길이, 자주 쓰는 단추</summary>
    public sealed class ClipHead : GlyphBar
    {
        readonly Ed E; public ClipHead(Ed e) { E = e; Dock = DockStyle.Top; Height = T.Fh(54); void A(string k, string g, string tip, Action a, Func<bool> en) => Btns.Add(new Btn { Key = k, Glyph = g, Tip = tip, Act = a, Enabled = en }); bool main() => E.One != null && E.P.Main.Clips.Contains(E.One) && E.P.Main.Clips.Count > 1; A("mvl", "\uE76B", "순서를 앞으로 (Alt+←)", () => E.MoveBy(-1), main); A("mvr", "\uE76C", "순서를 뒤로 (Alt+→)", () => E.MoveBy(1), main); A("dup", "\uE8C8", "복제 (Ctrl+D)", E.Duplicate, () => E.One != null); A("del", "\uE74D", "지우기 (Delete)", () => E.Delete(), () => E.Sel.Count > 0); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; int s = T.Dpi(28), x = Width - T.Dpi(8); foreach (var b in Enumerable.Reverse(Btns)) { x -= s; b.R = new Rectangle(x, (Height - s) / 2, s, s); } var c = E.One; if (c == null) return; foreach (var b in Btns) PaintBtn(g, b); int w = x - T.Dpi(16); TextRenderer.DrawText(g, Names.Keep(c.Type == "title" ? (c.Text?.Text ?? "").Replace("\n", " ") : c.Name), t.Bold, new Rectangle(T.Dpi(12), T.Dpi(6), w, T.Fh(20)), t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, E.P.Tc(c.Dur) + (c.Speed != 1 ? "  ·  " + c.Speed.ToString("0.##") + "×" : ""), t.Small, new Rectangle(T.Dpi(12), T.Fh(28), w, T.Fh(18)), t.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter); using (var p = new Pen(t.Border)) g.DrawLine(p, T.Dpi(8), Height - 1, Width - T.Dpi(8), Height - 1);
        }
    }
    public sealed partial class Inspector
    {
        Rail _r; ClipHead _hd; Panel _ft; string _tab = "proj"; int _builtW; public bool IsFold => _r.Folded; public Rail Rail_ => _r; public Action Fold; public Action<string> Run; public Action<Edition> ToEd; public string TabNow => _tab;
        static readonly Dictionary<string, string> TabOf = new Dictionary<string, string> { ["text"] = "text", ["text2"] = "text", ["motionT"] = "text", ["motion"] = "pic", ["still"] = "pic", ["move"] = "pic", ["pos"] = "pic", ["crop"] = "pic", ["show"] = "pic", ["trans"] = "trans", ["color"] = "color", ["solid"] = "color", ["speed"] = "speed", ["audio"] = "sound", ["afx"] = "sound", ["fx"] = "fx", ["blend"] = "fx", ["key"] = "info" };
        void MakeSides()
        {
            _r = new Rail { Dock = DockStyle.Right, RightSide = true, Pick = k => { _tab = k; var c = E.One; if (c != null && k != "proj") Kit.Set("ins.tab." + Kind(c), k); Build(); }, Fold = () => Fold?.Invoke() }; _hd = new ClipHead(E) { Visible = false }; _ft = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(54), BackColor = T.Cur.Window }; var go = new TButton("내보내기…", BtnKind.Primary, "\uEDE1") { AutoWidth = false }; go.Click += (s, a) => Export?.Invoke(); _ft.Controls.Add(go); _ft.Resize += (s, a) => go.SetBounds(T.Dpi(10), T.Dpi(9), _ft.Width - T.Dpi(20), T.Fh(36)); Controls.Add(_ft); Controls.Add(_hd); Controls.Add(_r); _host.BringToFront(); _r.SendToBack();
        }
        static string Kind(Clip c) => c.Type == "title" ? "title" : c.Type == "audio" ? "audio" : "video"; public void RailLeft(bool left) { _r.RightSide = !left; _r.Dock = left ? DockStyle.Left : DockStyle.Right; _r.Invalidate(); } public void SetFold(bool on) { if (_r.Folded == on && _host.Visible == !on) return; _r.Folded = on; _host.Visible = !on; if (on) _builtW = 0; Heads(); _r.Invalidate(); }
        void Heads() { bool one = E.One != null && !IsFold && _tab != "proj"; if (_hd.Visible != one) _hd.Visible = one; _hd.Invalidate(); bool ex = E.P.Dur > 0 && !IsFold; if (_ft.Visible != ex) _ft.Visible = ex; }
        List<Rail.Tab> Tabs_(Clip c)
        {
            var l = new List<Rail.Tab>(); void A(string k, string g, string n, bool dim = false, string tip = null) => l.Add(new Rail.Tab { Key = k, Glyph = g, Name = n, Dim = dim, Tip = tip }); if (c != null) { bool cuts = E.Edition == Edition.Cuts, v = c.Visual && c.Type != "adjust", au = E.P.HasAudio(c); if (cuts) A("info", "\uE946", "정보"); if (c.Type == "title") A("text", "\uE8D2", "글자"); if (v) A("pic", "\uE7C2", "화면", cuts, "화면: 크기 · 위치 · 회전"); if (c.Timed) A("speed", "\uEC4A", "속도", cuts); if (au) A("sound", "\uE767", "소리", cuts); if (c.Visual && c.Type != "title") A("color", "\uE790", "색", cuts); if (c.Visual) A("fx", "\uE794", "효과", E.Edition != Edition.Acts); if (v) A("trans", "\uE8AB", "전환", cuts); }
            A("proj", "\uE7C3", "프로젝트"); return l;
        }
        void PickTab() { var c = E.One; var ts = Tabs_(c); _r.Set(ts); if (c == null) _tab = "proj"; else { string want = _forId == c.Id ? _tab : Kit.Get("ins.tab." + Kind(c), ""); if (ts.All(t => t.Key != want)) want = ts[0].Key; if (_forId != c.Id && ts.First(t => t.Key == want).Dim) want = ts[0].Key; _tab = want; } _forId = c?.Id ?? 0; _r.Sel = _tab; }
        long _forId; public void Show_(string tab) { if (IsFold) Fold?.Invoke(); if (Tabs_(E.One).All(t => t.Key != tab)) return; _tab = tab; _forId = E.One?.Id ?? 0; Build(); }
        /// <summary>폭이 달라졌으면 카드와 막대를 새 폭으로</summary>
        public void Fitted() { if (_builtW != Width && !IsFold && !IsDisposed) Build(); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_page == null || IsFold || _builtW == Width || _builtW == 0) return; int a = _builtW - Rail.W - T.Dpi(62), b = InW; if (b < T.Dpi(100)) return; _builtW = Width; _host.SuspendLayout(); void Walk(Control c) { foreach (Control x in c.Controls) { if (x is TCard k) k.SetWidth(PageW); else if (Math.Abs(x.Width - a) <= 1 && !x.AutoSize) x.Width = b; if (!(x is Dial)) Walk(x); } } Walk(_page); if (_next != null) Walk(_next); _host.ResumeLayout(true); }
        int PageW => Width - Rail.W - T.Dpi(28);
        /// <summary>이 판에 없는 기능: 어디에 있는지와 바로 바꾸기</summary>
        void Offer(FlowLayoutPanel f, Edition need, string what) { var c = new TCard(I18n.F("{0} 판에 있습니다", EditionInfo.Names[(int)need])); KitForm.Full(c, KitForm.Sub(what)); KitForm.Full(c, KitForm.Sub("지금 편집은 그대로 이어지고, 언제든 위쪽에서 돌아올 수 있습니다.")); var b = new TButton(I18n.F("{0} 로 바꾸기", EditionInfo.Names[(int)need]), BtnKind.Primary); b.Click += (s, e) => { Kit.Set("ins.tab." + (E.One == null ? "video" : Kind(E.One)), _tab); ToEd?.Invoke(need); }; KitForm.Full(c, b); f.Controls.Add(c); }
        static readonly Dictionary<string, string> Why = new Dictionary<string, string> { ["pic"] = "영상을 확대하고 옮기고 돌리는 기능입니다. 미리보기에서 바로 끌어도 됩니다.", ["speed"] = "빠르게 · 느리게 · 거꾸로 재생하는 기능입니다.", ["sound"] = "음량과 점점 크게 · 작게, 소리 떼어 내기입니다.", ["color"] = "밝기 · 대비 · 색감을 다듬는 기능입니다.", ["trans"] = "클립과 클립을 겹쳐 바꾸는 기능입니다.", ["fx"] = "흐리게 · 모자이크 · 빛 같은 효과와 섞기 · 마스크입니다." };
        /// <summary>단추 한 줄 (그림과 짧은 이름)</summary>
        void Row_(TCard k, params Control[] cs) { var p = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = true, MaximumSize = new Size(InW + T.Dpi(6), 0) }; foreach (var c in cs) { c.Margin = new Padding(0, 0, T.Dpi(4), T.Dpi(5)); p.Controls.Add(c); } KitForm.Full(k, p); }
        TButton Bt(string s, string ic, Action a, BtnKind kd = BtnKind.Normal) { var b = new TButton(s, kd, ic); b.Click += (x, y) => a(); return b; }
        /// <summary>아무것도 고르지 않았을 때: 다음에 해 볼 것</summary>
        void NextCard(FlowLayoutPanel f)
        {
            var c = new TCard(I18n.T("다음에 할 일")); bool ed = E.Edition != Edition.Cuts; void B(string s, string ic, string id) { var b = new TButton(s, BtnKind.Normal, ic) { AutoWidth = false, Width = InW }; b.Click += (x, y) => Run?.Invoke(id); KitForm.Full(c, b); } if (E.P.Dur == 0) { KitForm.Full(c, KitForm.Sub("영상을 창에 끌어다 놓거나 가져오세요.")); B("영상 가져오기", "\uE8B5", "import");
#if !LINUX
            B("화면 · 웹캠 녹화", "\uE7C8", "rec");
#endif
            } else { KitForm.Full(c, KitForm.Sub("클립을 누르면 크기 · 속도 · 소리 · 색을 바꿀 수 있습니다.")); B("조용한 구간 지우기", "\uE74F", "quiet"); B("장면 캡처", "\uE722", "still"); if (ed) { B("말소리로 자막 만들기", "\uE720", "speech"); B("제목 넣기", "\uE8D2", "title"); } }
            f.Controls.Add(c);
        }
    }

    /// <summary>효과 · 전환 · 글자 모양의 작은 그림. 처음 보일 때 엔진으로 한 장씩 그려 파일로 남겨 둔다</summary>
    public static class FxPics
    {
        public const int W = 192, H = 108; static readonly Dictionary<string, Bitmap> _m = new Dictionary<string, Bitmap>(); static readonly LinkedList<string> _q = new LinkedList<string>(); static Thread _t; public static event Action Ready; static string Dir => Path.Combine(Kit.DataDir, "cache", "fxpic-" + Kit.Version);
        public static Bitmap Get(string key) { if (I18n.En) key += "|en"; lock (_m) { if (_m.TryGetValue(key, out var b)) { if (b == null && _q.Remove(key)) _q.AddFirst(key); return b; } _m[key] = null; _q.AddFirst(key); if (_t == null) { _t = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "fxpics" }; _t.Start(); } return null; } }
        static string FileOf(string key) => Path.Combine(Dir, string.Concat(key.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_')) + ".png"); public static int Waiting { get { lock (_m) return _q.Count; } }
        /// <summary>견본 그림: 하늘과 언덕 (0 낮 · 1 저녁)</summary>
        public static string Sample(int k)
        {
            string f = Path.Combine(Dir, "sample" + k + ".png"); if (File.Exists(f)) return f; Directory.CreateDirectory(Dir); using (var b = new Bitmap(384, 216)) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; var r = new Rectangle(0, 0, 384, 216); if (k == 2) { using (var br = new LinearGradientBrush(r, Color.FromArgb(62, 72, 104), Color.FromArgb(30, 32, 48), 60)) g.FillRectangle(br, r); using (var br = new SolidBrush(Color.FromArgb(26, 255, 255, 255))) { g.FillEllipse(br, 250, -90, 230, 230); g.FillEllipse(br, -80, 120, 200, 200); } b.Save(f); return f; } using (var br = new LinearGradientBrush(r, k == 0 ? Color.FromArgb(70, 150, 235) : Color.FromArgb(58, 34, 92), k == 0 ? Color.FromArgb(200, 232, 255) : Color.FromArgb(250, 150, 90), 90)) g.FillRectangle(br, r); using (var br = new SolidBrush(k == 0 ? Color.FromArgb(255, 238, 150) : Color.FromArgb(255, 214, 160))) g.FillEllipse(br, k == 0 ? 280 : 60, k == 0 ? 24 : 84, 52, 52); void Hill(Color c, params int[] p) { using (var br = new SolidBrush(c)) g.FillClosedCurve(br, Enumerable.Range(0, p.Length / 2).Select(i => new Point(p[i * 2], p[i * 2 + 1])).ToArray(), FillMode.Winding, .4f); } Hill(k == 0 ? Color.FromArgb(96, 160, 110) : Color.FromArgb(96, 58, 110), -30, 230, -20, 150, 90, 112, 200, 158, 260, 240); Hill(k == 0 ? Color.FromArgb(58, 124, 78) : Color.FromArgb(60, 34, 78), 120, 240, 190, 160, 300, 126, 420, 170, 410, 240); using (var br = new SolidBrush(k == 0 ? Color.FromArgb(226, 74, 74) : Color.FromArgb(246, 200, 90))) g.FillEllipse(br, 168, 46, 54, 64); using (var p = new Pen(Color.FromArgb(70, 50, 40), 2)) { g.DrawLine(p, 186, 108, 190, 126); g.DrawLine(p, 204, 108, 200, 126); } using (var br = new SolidBrush(Color.FromArgb(120, 80, 50))) g.FillRectangle(br, 188, 126, 14, 11); } b.Save(f); } return f;
        }
        static Project Make(string key)
        {
            key = key.Split('|')[0]; int c = key.IndexOf(':'); string kind = key.Substring(0, c), id = key.Substring(c + 1); var e = new Ed { Edition = Edition.Acts }; var p = e.P; p.W = 384; p.H = 216; p.Fn = 30; p.Auto = false; Media M(int k) { var m = new Media { Id = k + 1, Path = Sample(k), Kind = "image", Video = true, W = 384, H = 216 }; p.Media.Add(m); return m; } Clip Cl(Media m, long at, long d) { var x = new Clip { Id = p.NextId++, Type = "image", Media = m.Id, Start = at, Dur = d }; p.Main.Clips.Add(x); return x; } var a = M(0); long s = En.TPS;
            if (kind == "t") { Cl(a, 0, s * 2); var x = Cl(M(1), s * 2, s * 2); x.TIn = id; x.TInDur = s; } else { bool tt = kind == "title" || kind == "own"; var x = Cl(tt ? M(2) : a, 0, s * 4); if (kind == "fx") x.Fx.Add(FxCat.Make(id)); else if (kind == "title") e.AddTemplate(int.Parse(id)); else if (kind == "own") e.AddOwn(id.Split('-')[0]); if (tt) foreach (var q in p.Tracks.SelectMany(t => t.Clips).Where(q => q.Type == "title")) { double z = Math.Max(1, Math.Min(1.75, 16 / Math.Max(1, q.Text.Size))); q.Text.Size *= z; q.Text.BoxPad *= z; q.Text.BarW *= z; } } return p;
        }
        static void Work()
        {
            IntPtr h = IntPtr.Zero; try { int idle = 0; while (true) { string k; lock (_m) { k = _q.First?.Value; if (k != null) _q.RemoveFirst(); else if (idle++ > 40) { _t = null; return; } } if (k == null) { Thread.Sleep(50); continue; } idle = 0; Bitmap b = null; string f = FileOf(k); try { if (File.Exists(f)) using (var x = new Bitmap(f)) b = new Bitmap(x); else { Directory.CreateDirectory(Dir); if (h == IntPtr.Zero) h = En.en_open(MiniJson.Write(MiniJson.O("fxDir", En.FxDirs, "cacheDir", En.FxCacheDir))); if (h != IntPtr.Zero && En.en_timeline(h, Make(k).ToJson(true)) == 0) { b = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppRgb); var d = b.LockBits(new Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); int r = En.en_frame(h, En.TPS * 2, W, H, d.Scan0); b.UnlockBits(d); if (r == 0) b.Save(f); else { b.Dispose(); b = null; } } } } catch (Exception x) { Kit.Log("견본 " + k + ": " + x.Message); } lock (_m) _m[k] = b; Ready?.Invoke(); } }
            finally { if (h != IntPtr.Zero) En.en_close(h); }
        }
    }
    /// <summary>왼쪽 판에서 이 판(Cuts · Edits)에 없는 탭을 눌렀을 때</summary>
    public sealed class OfferPane : Panel
    {
        readonly Label _l; readonly TButton _b; public Action<Edition> Switch; Edition _need; public OfferPane() { Dock = DockStyle.Fill; BackColor = T.Cur.Window; _l = new Label { AutoSize = false, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, TextAlign = ContentAlignment.TopLeft }; _b = new TButton("바꾸기", BtnKind.Primary); _b.Click += (s, e) => Switch?.Invoke(_need); Controls.Add(_l); Controls.Add(_b); }
        public void Say(Edition need, string what) { _need = need; _l.Text = I18n.T(what) + "\n\n" + I18n.F("{0} 판에 있습니다. 지금 편집은 그대로 이어집니다.", EditionInfo.Names[(int)need]); _b.Text = I18n.F("{0} 로 바꾸기", EditionInfo.Names[(int)need]); _b.Fit(); OnResize(EventArgs.Empty); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_l == null) return; int w = Math.Max(40, Width - T.Dpi(28)); int h = TextRenderer.MeasureText(_l.Text, _l.Font, new Size(w, 9999), TextFormatFlags.WordBreak).Height + T.Dpi(8); _l.SetBounds(T.Dpi(14), T.Dpi(18), w, h); _b.Location = new Point(T.Dpi(14), _l.Bottom + T.Dpi(10)); }
    }
    /// <summary>그림만 있는 작은 단추 (맞춤 · 채움 · 뒤집기)</summary>
    public sealed class IcoBtn : Control
    {
        readonly int _k; bool _hot; readonly ToolTip _tip = new ToolTip { InitialDelay = 300 }; public IcoBtn(int k, string tip, Action a) { _k = k; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Size = new Size(T.Dpi(29), T.Fh(29)); Cursor = Cursors.Hand; AccessibleName = I18n.T(tip); _tip.SetToolTip(this, I18n.T(tip)); Click += (s, e) => a(); } protected override void Dispose(bool d) { if (d) _tip.Dispose(); base.Dispose(d); }
        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); } protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { var g = e.Graphics; var t = T.Cur; var bg = T.BackOf(Parent); g.Clear(bg); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Theme.RoundRect(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), T.Dpi(7))) { using (var b = new SolidBrush(_hot ? t.Hover : Kit.Mix(bg, t.Text, .05))) g.FillPath(b, p); using (var pn = new Pen(t.Border)) g.DrawPath(pn, p); } if (_k == 6) TextRenderer.DrawText(g, "\uE72C", GlyphBar.Glyph, ClientRectangle, t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); else if (_k == 5) TextRenderer.DrawText(g, "1:1", t.Small, ClientRectangle, t.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); else PvBar.Ico(g, ClientRectangle, t.Text, _k); }
    }
}
