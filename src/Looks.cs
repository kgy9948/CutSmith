// 제목 · 이름표 틀 (움직임까지 갖춘 모양), 내 틀, 나타나고 사라지는 움직임
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>제목 틀 하나. Set 은 글을 뺀 모양 · 자리 · 움직임만 정한다</summary>
    public sealed class TitleLook { public string Name, Group, Text; public double Sec = 4; public Action<Clip> Set; }
    public static class TitleLooks
    {
        const uint White = 0xFFFFFFFF, Ink = 0xFF16161C, Coral = 0xFFEE5A6F, Gold = 0xFFFFC94D, Mint = 0xFF43C9A4;
        static void Low(Clip c, double x, double y = .40) { c.Text.VAlign = 2; c.Text.Hold = true; c.X.V = x; c.Y.V = y; }
        static void In(Clip c, int anim, double t, double o = .45) { c.Text.Anim = anim; c.Text.AnimT = t; c.Text.AnimO = o; }
        static void Move(Clip c, int i, double t, int o, double u) { c.MIn = i; c.MInD = (long)(t * En.TPS); c.MOut = o; c.MOutD = (long)(u * En.TPS); }
        public static readonly TitleLook[] All =
        {
            new TitleLook { Name = "차분한 제목", Group = "제목", Text = "오늘의 이야기\n조용히 시작하는 하루", Set = c => { var s = c.Text; s.Size = 9; s.L2 = .42; s.Color3 = 0xFFE4E4EA; s.ShadowD = .35; s.Shadow = 0x80000000; s.LineH = 1.25; In(c, 3, 1.1); } },
            new TitleLook { Name = "밑줄 제목", Group = "제목", Text = "여행의 시작\n첫째 날", Set = c => { var s = c.Text; s.Size = 9; s.L2 = .45; s.Bar = 2; s.BarC = Coral; s.BarW = .8; s.ShadowD = .3; s.Shadow = 0x80000000; In(c, 4, .9); } },
            new TitleLook { Name = "상자 제목", Group = "제목", Text = "꼭 알아 둘 것", Set = c => { var s = c.Text; s.Size = 8; s.Color = Ink; s.Box = 0xF5FFFFFF; s.BoxPad = 2.4; s.BoxR = .16; In(c, 5, .9); } },
            new TitleLook { Name = "왼쪽 세로줄", Group = "제목", Text = "바다로 가는 길\n2026년 여름", Set = c => { var s = c.Text; s.Size = 8.5; s.Align = 0; s.L2 = .45; s.Bar = 1; s.BarC = Gold; s.BarW = .9; s.ShadowD = .3; s.Shadow = 0x80000000; s.Hold = true; c.X.V = -.42; In(c, 4, .9); } },
            new TitleLook { Name = "챕터 번호", Group = "제목", Text = "1\n준비하기", Set = c => { var s = c.Text; s.Size = 15; s.L2 = .38; s.Color = Gold; s.Color3 = White; s.ShadowD = .3; s.Shadow = 0x80000000; s.LineH = 1.1; In(c, 4, .8); } },
            new TitleLook { Name = "영화 제목", Group = "제목", Text = "겨울이 오기 전에", Sec = 5, Set = c => { var s = c.Text; s.Size = 7; s.Bold = false; s.Spacing = 28; s.ShadowD = .2; s.Shadow = 0x70000000; c.VIn = c.VOut = En.TPS * 6 / 5; c.Scale.K = new List<Kf> { new Kf { V = 1, Ease = 0 }, new Kf { T = En.TPS * 5, V = 1.06, Ease = 0 } }; } },
            new TitleLook { Name = "이름 · 세로줄", Group = "이름표", Text = "김하늘\n여행 작가", Set = c => { var s = c.Text; s.Size = 5.2; s.Align = 0; s.L2 = .62; s.Color3 = 0xFFDADAE2; s.Bar = 1; s.BarC = Coral; s.BarW = .6; s.ShadowD = .2; s.Shadow = 0x90000000; Low(c, -.45); In(c, 4, .7); } },
            new TitleLook { Name = "이름 · 흰 상자", Group = "이름표", Text = "김하늘\n여행 작가", Set = c => { var s = c.Text; s.Size = 4.8; s.Align = 0; s.L2 = .62; s.Color = Ink; s.Color3 = 0xFF5A5A66; s.Box = 0xF2FFFFFF; s.BoxPad = 1.5; s.BoxR = .14; Low(c, -.45); In(c, 5, .8); } },
            new TitleLook { Name = "이름 · 어두운 상자", Group = "이름표", Text = "김하늘\n여행 작가", Set = c => { var s = c.Text; s.Size = 4.8; s.Align = 0; s.L2 = .62; s.Color3 = Mint; s.Box = 0xD914141A; s.BoxPad = 1.5; s.BoxR = 0; s.Bar = 1; s.BarC = Mint; s.BarW = .5; Low(c, -.45); In(c, 5, .8); } },
            new TitleLook { Name = "이름 · 둥근 상자", Group = "이름표", Text = "김하늘", Set = c => { var s = c.Text; s.Size = 4.6; s.Align = 0; s.Color = White; s.Box = 0xFFEE5A6F; s.BoxPad = 1.3; s.BoxR = 1; Low(c, -.45); Move(c, 5, .6, 5, .4); } },
            new TitleLook { Name = "이름 · 오른쪽", Group = "이름표", Text = "김하늘\n여행 작가", Set = c => { var s = c.Text; s.Size = 5; s.Align = 2; s.L2 = .62; s.Color3 = Gold; s.ShadowD = .25; s.Shadow = 0xA0000000; Low(c, .45); In(c, 4, .7); } },
            new TitleLook { Name = "장소 · 날짜", Group = "알림", Text = "서울, 한강\n12월 26일 오후 3시", Set = c => { var s = c.Text; s.Size = 4.4; s.Align = 0; s.L2 = .75; s.Color3 = 0xFFE0E0E8; s.ShadowD = .25; s.Shadow = 0xA0000000; s.VAlign = 0; s.Hold = true; c.X.V = -.45; c.Y.V = -.42; s.Anim = 1; s.AnimT = 1.4; c.VOut = En.TPS * 2 / 5; } },
            new TitleLook { Name = "아래 알림 띠", Group = "알림", Text = "잠시 뒤 두 번째 이야기가 이어집니다", Set = c => { var s = c.Text; s.Size = 4.2; s.Box = 0xE614141C; s.BoxPad = 1.4; s.Band = true; s.VAlign = 2; c.Y.V = .47; Move(c, 7, .6, 7, .5); } },
            new TitleLook { Name = "묻고 답하기", Group = "알림", Text = "Q. 하루에 얼마나 걸으세요?", Set = c => { var s = c.Text; s.Size = 5; s.Color = Ink; s.Box = 0xFFFFD84A; s.BoxPad = 1.6; s.BoxR = .5; s.VAlign = 0; c.Y.V = -.42; Move(c, 11, .5, 9, .3); } },
            new TitleLook { Name = "구독 단추", Group = "알림", Text = "구독과 좋아요", Sec = 3, Set = c => { var s = c.Text; s.Size = 4.4; s.Box = 0xFFE53935; s.BoxPad = 1.5; s.BoxR = 1; s.VAlign = 2; c.Y.V = .42; Move(c, 11, .5, 11, .35); } },
            new TitleLook { Name = "인용 · 낱말마다", Group = "인용 · 끝", Text = "천천히 가도 괜찮아,\n멈추지만 않는다면", Sec = 5, Set = c => { var s = c.Text; s.Size = 7; s.Bold = false; s.ShadowD = .3; s.Shadow = 0x90000000; s.LineH = 1.35; In(c, 3, 2.2, .6); } },
            new TitleLook { Name = "마지막 인사", Group = "인용 · 끝", Text = "봐 주셔서 고맙습니다\n다음 영상에서 또 만나요", Sec = 5, Set = c => { var s = c.Text; s.Size = 8; s.L2 = .5; s.Color3 = 0xFFE0E0E8; s.Bar = 2; s.BarC = Mint; s.BarW = .6; s.ShadowD = .3; s.Shadow = 0x80000000; In(c, 4, 1); } },
        };
        /// <summary>앞의 여섯 가지(1.7 부터 있던 것)의 묶음</summary>
        public static readonly string[] OldGroup = { "제목", "이름표", "알림", "인용 · 끝", "인용 · 끝", "알림" };
        public static readonly string[] Groups = { "제목", "이름표", "알림", "인용 · 끝" };
    }
    /// <summary>내가 만든 제목 틀: 클립 하나 또는 여럿을 통째로</summary>
    public sealed class OwnLook
    {
        public string Id = "", Name = ""; public List<string> Clips = new List<string>();
        static List<OwnLook> _l; static string FileP => Path.Combine(Kit.DataDir, "title-looks.json");
        public static List<OwnLook> All { get { if (_l != null) return _l; _l = new List<OwnLook>(); try { if (File.Exists(FileP)) foreach (var o in MiniJson.Arr(MiniJson.Parse(File.ReadAllText(FileP))) ?? new List<object>()) { var k = new OwnLook { Id = MiniJson.Str(o, "id") ?? "", Name = MiniJson.Str(o, "name") ?? "", Clips = (MiniJson.Arr(MiniJson.Get(o, "clips")) ?? new List<object>()).Select(MiniJson.Write).ToList() }; if (k.Id != "" && k.Clips.Count > 0) _l.Add(k); } } catch (Exception x) { Kit.Log("내 제목 틀: " + x.Message); } return _l; } }
        public static void Save() { var s = new StringBuilder("["); foreach (var k in All) { J.Next(s); s.Append('{'); J.Str(s, "id", k.Id); J.Str(s, "name", k.Name); J.Key(s, "clips"); s.Append('[').Append(string.Join(",", k.Clips)).Append("]}"); } string t = FileP + ".tmp"; File.WriteAllText(t, s.Append(']').ToString(), new UTF8Encoding(false)); if (File.Exists(FileP)) File.Replace(t, FileP, null); else File.Move(t, FileP); }
        public static OwnLook Get(string id) => All.FirstOrDefault(k => k.Id == id);
    }
    public sealed partial class Ed
    {
        int _batch;
        /// <summary>여러 동작을 되돌리기 한 번으로 묶는다</summary>
        public bool All(string what, Action a) => Do(what, () => { _batch++; try { a(); } finally { _batch--; } });

        // ── 제목 틀 ──
        /// <summary>자리는 두고, 겹치면 빈 줄로 옮긴다 (길이를 바꾼 뒤)</summary>
        void Resettle(Clip c) { var t = TrackOf(c); if (t == null || t == P.Main || !t.Over(c.Start, c.End).Any(x => x != c)) return; long at = c.Start; t.Clips.Remove(c); PutFree(c, at, null, t.Role); DropEmpty(); }
        static void Bare(Clip c) { string tx = c.Text.Text, fn = c.Text.Font; c.Text = new TextS { Text = tx, Font = fn, Bold = true, OutlineW = 0, Size = 6 }; foreach (var p in new[] { c.X, c.Y, c.Rot }) { p.K = null; p.V = 0; } foreach (var p in new[] { c.Scale, c.SX, c.SY, c.Opacity }) { p.K = null; p.V = 1; } c.VIn = c.VOut = c.MInD = c.MOutD = 0; c.MIn = c.MOut = 0; }
        public Clip AddLook(TitleLook k) { Clip c = null; All("제목 넣기", () => { c = AddTitle(I18n.T(k.Text)); Bare(c); c.Dur = P.Snap((long)(k.Sec * En.TPS)); k.Set(c); FitAnim(c); Resettle(c); }); Select(c.Id); return c; }
        /// <summary>짧은 클립이면 움직임도 짧게</summary>
        static void FitAnim(Clip c) { double d = c.Dur / (double)En.TPS; if (c.Text.Anim > 0) { c.Text.AnimT = Math.Min(c.Text.AnimT, d * .45); c.Text.AnimO = Math.Min(c.Text.AnimO, d * .25); } c.MInD = Math.Min(c.MInD, c.Dur / 3); c.MOutD = Math.Min(c.MOutD, c.Dur / 3); c.VIn = Math.Min(c.VIn, c.Dur / 3); c.VOut = Math.Min(c.VOut, c.Dur / 3); if (c.Scale.K != null) for (int i = 0; i < c.Scale.K.Count; i++) { var q = c.Scale.K[i]; q.T = Math.Min(q.T, c.Dur); c.Scale.K[i] = q; } }
        /// <summary>고른 제목들에 모양 · 자리 · 움직임만 입힌다. 글과 길이는 그대로</summary>
        public int Dress(string key) { var cs = SelClips.Where(c => c.Type == "title").ToList(); if (cs.Count == 0) { Say(I18n.T("모양을 입힐 제목이나 자막을 먼저 고르세요.")); return 0; } All("제목 모양 입히기", () => { foreach (var c in cs) { if (key.StartsWith("u")) { var o = OwnLook.Get(key.Substring(1)); var s = o?.Clips.Select(x => Clip.Read(MiniJson.Parse(x))).FirstOrDefault(x => x.Type == "title"); if (s == null) continue; string tx = c.Text.Text; c.Text = s.Text; c.Text.Text = tx; c.Text.WT = null; c.X = s.X; c.Y = s.Y; c.Rot = s.Rot; c.Scale = s.Scale; c.SX = s.SX; c.SY = s.SY; c.Opacity = s.Opacity; c.VIn = s.VIn; c.VOut = s.VOut; c.MIn = s.MIn; c.MInD = s.MInD; c.MOut = s.MOut; c.MOutD = s.MOutD; FitAnim(c); } else { int k = int.Parse(key); if (k < Titles.Length) { Bare(c); OldLook(c, k); TextAnim(c, OldAnim[k]); } else { Bare(c); TitleLooks.All[k - Titles.Length].Set(c); FitAnim(c); } } } }); return cs.Count; }
        /// <summary>고른 제목 · 도형 · 단색을 내 틀로</summary>
        public OwnLook KeepLook(string name) { var cs = SelClips.Where(c => c.Type == "title" || c.Type == "color").OrderBy(c => c.Start).ToList(); if (cs.All(c => c.Type != "title")) return null; long at = cs.Min(c => c.Start); var k = new OwnLook { Id = Guid.NewGuid().ToString("N").Substring(0, 12), Name = name }; var tr = P.Tracks.ToList(); foreach (var c in cs.OrderBy(c => tr.IndexOf(TrackOf(c)))) { var n = c.Copy(0); n.Start -= at; n.Note = ""; n.Group = 0; var b = new StringBuilder("["); n.Write(b, P, false); k.Clips.Add(b.ToString(1, b.Length - 1)); } OwnLook.All.Add(k); OwnLook.Save(); return k; }
        public List<Clip> AddOwn(string id)
        {
            var k = OwnLook.Get(id); var made = new List<Clip>(); if (k == null) return made; long at = P.Snap(_now); int g = k.Clips.Count > 1 ? NewGroup() : 0;
            Do("제목 넣기", () => { long last = -1; foreach (var x in k.Clips) { var c = Clip.Read(MiniJson.Parse(x)); c.Id = P.NextId++; c.Media = -1; c.Dur = Math.Max(P.Frame, P.Snap(c.Dur)); c.Group = g; long s = at + P.Snap(c.Start); var t = PutFree(c, s, null, k.Clips.Count == 1 ? "sub" : ""); int ix = P.Tracks.IndexOf(t); if (last >= 0 && ix <= last) { t.Clips.Remove(c); var n = new Track { Id = P.NextId++ }; P.Tracks.Insert((int)last + 1, n); n.Clips.Add(c); ix = (int)last + 1; } last = ix; made.Add(c); } DropEmpty(); }); Select(made.Select(c => c.Id).ToArray()); return made;
        }
        // ── 나타나고 사라지는 움직임 ──
        public static readonly string[] MovesIn = { "없음", "왼쪽에서 살짝", "오른쪽에서 살짝", "아래에서 살짝", "위에서 살짝", "왼쪽 밖에서", "오른쪽 밖에서", "아래 밖에서", "위 밖에서", "커지면서", "작아지면서", "튀어나오기", "통통 떨어지기", "돌면서", "옆으로 펼치기" };
        public static readonly string[] MovesOut = { "없음", "왼쪽으로 살짝", "오른쪽으로 살짝", "아래로 살짝", "위로 살짝", "왼쪽 밖으로", "오른쪽 밖으로", "아래 밖으로", "위 밖으로", "작아지며 사라지기", "커지며 사라지기", "쏙 들어가기", "통통 튀어 나가기", "돌며 사라지기", "옆으로 접기" };
        public static void PutMove(Clip c, bool enter, int kind, double sec) { long d = kind == 0 ? 0 : Math.Max(En.TPS / 20, Math.Min(c.Dur, (long)(sec * En.TPS))); if (enter) { c.MIn = kind; c.MInD = d; } else { c.MOut = kind; c.MOutD = d; } }
        /// <summary>고른 클립(없으면 지금 보이는 맨 위 클립)에 움직임을</summary>
        public bool SetMove(bool enter, int kind)
        {
            var cs = SelClips.Where(c => c.Visual && c.Type != "adjust").ToList(); if (cs.Count == 0) { var c = P.Tracks.Where(t => t.Video && !t.Hide).Reverse().Select(t => t.At(_now)).FirstOrDefault(x => x != null && x.Type != "adjust" && !IsBlank(x)); if (c == null) { Say(I18n.T("움직임을 넣을 클립을 먼저 고르세요.")); return false; } cs.Add(c); Select(c.Id); }
            Do(kind == 0 ? "움직임 빼기" : enter ? "나타나는 움직임" : "사라지는 움직임", () => { foreach (var c in cs) PutMove(c, enter, kind, (enter ? c.MInD : c.MOutD) is long d && d > 0 ? d / (double)En.TPS : enter ? .6 : .45); }); return true;
        }
    }
    /// <summary>움직임 그림: 네모가 어디서 어떻게 오는지</summary>
    static class MovePic
    {
        public static void Draw(Graphics g, Rectangle r, int k, bool enter, Color ink, Color faint, Color accent)
        {
            float w = r.Width * .34f, h = r.Height * .36f, cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f; void Box(float x, float y, float s, float a, Color c, bool fill, float sx = 1) { var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(a); var q = new RectangleF(-w * s * sx / 2, -h * s / 2, Math.Max(1, w * s * sx), h * s); using (var p = Theme.RoundRect(q, 3)) if (fill) using (var b = new SolidBrush(c)) g.FillPath(b, p); else using (var pn = new Pen(c, 1.4f) { DashStyle = DashStyle.Dash }) g.DrawPath(pn, p); g.Restore(st); }
            void Arrow(float x0, float y0, float x1, float y1) { if (!enter) { float t = x0; x0 = x1; x1 = t; t = y0; y0 = y1; y1 = t; } using (var p = new Pen(accent, 2f) { EndCap = LineCap.ArrowAnchor, CustomEndCap = new AdjustableArrowCap(3.4f, 3.4f) }) g.DrawLine(p, x0, y0, x1, y1); }
            if (k == 0) { Box(cx, cy, 1, 0, ink, true); return; } float dx = 0, dy = 0; bool far = k >= 5 && k <= 8; int d = (k - 1) % 4; float m = far ? r.Width * .34f : r.Width * .19f, n = far ? r.Height * .36f : r.Height * .24f;
            if (k <= 8) { if (d == 0) dx = -m; else if (d == 1) dx = m; else if (d == 2) dy = n; else dy = -n; Box(cx + dx, cy + dy, 1, 0, faint, false); Box(cx, cy, 1, 0, ink, true); Arrow(cx + dx * 1.05f, cy + dy * 1.05f, cx, cy); return; }
            switch (k) { case 9: Box(cx, cy, 1, 0, ink, true); Box(cx, cy, .55f, 0, accent, false); break; case 10: Box(cx, cy, 1.5f, 0, accent, false); Box(cx, cy, 1, 0, ink, true); break; case 11: Box(cx, cy, 1.25f, 0, accent, false); Box(cx, cy, 1, 0, ink, true); Box(cx, cy, .35f, 0, accent, true); break; case 12: Box(cx, cy + r.Height * .1f, 1, 0, ink, true); Box(cx, cy - r.Height * .2f, 1, 0, faint, false); Arrow(cx, cy - r.Height * .3f, cx, cy + r.Height * .02f); break; case 13: Box(cx, cy, 1, 0, ink, true); Box(cx, cy, 1, -35, accent, false); break; case 14: Box(cx, cy, 1, 0, ink, true); Arrow(cx, cy, cx - w * .75f, cy); Arrow(cx, cy, cx + w * .75f, cy); break; }
        }
    }
    public sealed partial class Inspector
    {
        /// <summary>나타나고 사라지는 움직임. 자르거나 길이를 바꿔도 앞뒤에 붙어 있다</summary>
        void MotionCard(FlowLayoutPanel f, Clip c, string key) => Card(f, key, "나타나고 사라지는 움직임", k =>
        {
            long id = c.Id; KitForm.Full(k, KitForm.Sub("나타날 때")); Cmb(k, id, "나타나는 움직임", Ed.MovesIn, x => x.MIn, (x, i) => Ed.PutMove(x, true, i, x.MInD > 0 ? x.MInD / (double)En.TPS : .6)); if (c.MIn > 0) D(k, id, "나타나는 시간", .1, 3, .6, Sec, x => x.MInD / (double)En.TPS, (x, v) => Ed.PutMove(x, true, x.MIn, v), .1, 1.6);
            KitForm.Full(k, KitForm.Sub("사라질 때")); Cmb(k, id, "사라지는 움직임", Ed.MovesOut, x => x.MOut, (x, i) => Ed.PutMove(x, false, i, x.MOutD > 0 ? x.MOutD / (double)En.TPS : .45)); if (c.MOut > 0) D(k, id, "사라지는 시간", .1, 3, .45, Sec, x => x.MOutD / (double)En.TPS, (x, v) => Ed.PutMove(x, false, x.MOut, v), .1, 1.6);
        });
        /// <summary>둘째 줄과 장식: 틀에서 온 것을 손볼 수 있게</summary>
        void DecoCard(FlowLayoutPanel f, Clip c) => Card(f, "text2", "둘째 줄 · 장식", k =>
        {
            long id = c.Id; Clip C() { var x = E.P.Find(id, out _); return x?.Text == null ? null : x; } void Up(string n, Action<TextS> a) { var x = C(); if (x == null || _busy) return; E.Do(n, () => { foreach (var y in Same(x)) a(y.Text); }, n + id); }
            Control Col(string n, Func<TextS, uint> g, Action<TextS, uint> st) { var b = new ColorBtn(Color.White); b.Changed += (s, e) => { uint v = 0xFF000000 | (uint)b.Value.ToArgb() & 0xFFFFFF; Up(n, t => st(t, v)); }; _live.Add(() => { var x = C(); if (x != null) b.Value = Color.FromArgb((int)(g(x.Text) | 0xFF000000)); }); var p = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, WrapContents = false }; p.Controls.Add(new Label { Text = I18n.T(n), AutoSize = false, Width = T.Dpi(96), Height = T.Dpi(28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0) }); p.Controls.Add(b); KitForm.Full(k, p); return p; }
            D(k, id, "둘째 줄 크기", 20, 200, 100, Pc, x => x.Text.L2 <= 0 ? 100 : x.Text.L2 * 100, (x, v) => { if (x.Text.L2 <= 0) x.Text.Color3 = x.Text.Color; x.Text.L2 = Math.Abs(v - 100) < .5 && x.Text.Color3 == x.Text.Color ? 0 : v / 100; }, 1); Col("둘째 줄 색", t => t.L2 > 0 ? t.Color3 : t.Color, (t, v) => { if (t.L2 <= 0) t.L2 = 1; t.Color3 = v; });
            KitForm.Full(k, KitForm.Sub("장식 줄")); Cmb(k, id, "장식 줄", new[] { "없음", "왼쪽 세로줄", "밑줄" }, x => x.Text.Bar, (x, i) => { x.Text.Bar = i; if (i == 1) x.Text.Align = 0; }); if (c.Text.Bar > 0) { Col("장식 줄 색", t => t.BarC, (t, v) => t.BarC = v); D(k, id, "장식 줄 굵기", .1, 3, .7, v => v.ToString("0.0"), x => x.Text.BarW, (x, v) => x.Text.BarW = v, .1); }
            if (c.Text.Box >> 24 != 0) { D(k, id, "상자 여백", 0, 6, 1, v => v.ToString("0.0"), x => x.Text.BoxPad, (x, v) => x.Text.BoxPad = v, .1); D(k, id, "모서리 둥글게", 0, 100, 0, Pc, x => Math.Max(0, x.Text.BoxR) * 100, (x, v) => x.Text.BoxR = v / 100, 1); Chk(k, id, "상자를 화면 끝까지", x => x.Text.Band, (x, v) => x.Text.Band = v); }
            Chk(k, id, "글이 길어져도 시작 자리 그대로", x => x.Text.Hold, (x, v) => { if (x.Text.Hold == v) return; var pic = new RectangleF(0, 0, E.P.W, E.P.H); long at = x.Start + Lt(x); var a = Preview.BoxOf(E.P, x, at, pic); x.Text.Hold = v; var b = Preview.BoxOf(E.P, x, at, pic); double dx = (a.C.X - b.C.X) / E.P.W; if (x.X.K == null) x.X.V = Math.Round(x.X.V + dx, 5); else x.X.K = x.X.K.Select(q => new Kf { T = q.T, V = q.V + dx, Ease = q.Ease }).ToList(); });
        });
    }
}
