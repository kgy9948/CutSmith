// 담은 장면으로 만드는 것: 두 장면 비교 · 부분만 움직이기 · 멈춘 인물 제목. 모두 보통 클립들을 묶은 타임라인이라 두 번 눌러 안에서 고칠 수 있고, 미리보기와 결과물이 같다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        static P Keys_(params double[] v) { var p = new P(v[1]) { K = new List<Kf>() }; for (int i = 0; i + 2 < v.Length; i += 3) p.K.Add(new Kf { T = (long)(v[i] * En.TPS), V = v[i + 1], Ease = (int)v[i + 2] }); return p; }
        static Track Put(Seq q, Track t, params Clip[] cs) { if (t == null) { t = new Track { Id = 0 }; q.Tracks.Add(t); } t.Clips.AddRange(cs); return t; }
        Seq OpenMade(string name) { var q = MakeSeq(name); P.Seqs.Add(q); return q; } Track Over_(Seq q, params Clip[] cs) { var t = Put(q, null, cs); t.Id = P.NextId++; return t; }
        /// <summary>만든 타임라인을 지금 자리에 끼운다</summary>
        Clip WedgeSeq(Seq q, long at) { var r = SeqClip(q); r.Mute = true; Wedge(r, at); return r; }
        bool CanWedge(long at) { if (P.Dur <= 0) { Say(I18n.T("먼저 영상이나 소리를 타임라인에 넣어 주세요.")); return false; } if (P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀어 주세요.")); return false; } return true; }

        // ── 두 장면 비교 ──
        public static readonly string[] Compares = { "나란히", "밀어 보기", "번갈아" };
        /// <summary>담은 장면 두 개를 비교하는 클립을 지금 자리에. 0 좌우로 나란히 · 1 선을 밀며 · 2 번갈아</summary>
        public Clip Compare(Media a, Media b, int kind)
        {
            long at = P.Snap(_now); if (!CanWedge(at)) return null; Pause(); long s = En.TPS, d = P.Snap(kind == 1 ? s * 5 : s * 4); Clip r = null;
            Do("두 장면 비교", () =>
            {
                Clip Img(Media m) => new Clip { Id = P.NextId++, Type = "image", Media = m.Id, Name = StillName(m), Dur = d }; var q = OpenMade(I18n.T("비교")); var x = Img(a); var y = Img(b); double lx = .25;
                if (kind == 0) { PutCell(x, new RectangleF(0, 0, .5f, 1), 0); PutCell(y, new RectangleF(.5f, 0, .5f, 1), 0); Put(q, q.Tracks[0], x); Over_(q, y); Over_(q, Line(d, 0)); }
                else if (kind == 1)
                {
                    Put(q, q.Tracks[0], x); y.Mask = new MaskS { Type = 3, Inv = true, Feather = new P(.05) }; double[] go = { 0, 0, 1, .6, 0, 1, 1.7, -36, 1, 3.4, 36, 1, 4.4, 0, 1 }; y.Mask.X = Keys_(go); Over_(q, y); var l = Line(d, 0); l.X = Keys_(go.Select((v, i) => i % 3 == 1 ? v / 100 : v).ToArray()); Over_(q, l);   // 선 왼쪽이 앞 장면, 오른쪽이 뒤 장면
                }
                else { long n = P.Snap(s * 8 / 10); var l = new List<Clip>(); for (long t = 0; t < d; t += n) { var k = Img(l.Count % 2 == 0 ? a : b); k.Start = t; k.Dur = Math.Min(n, d - t); l.Add(k); } Put(q, q.Tracks[0], l.ToArray()); }
                if (kind < 2) { Clip Tag(string t, double px) { var c = new Clip { Id = P.NextId++, Type = "title", Dur = d, Text = new TextS { Text = I18n.T(t), Size = 4.2, Bold = true, OutlineW = 0, Box = 0xB0101014, BoxPad = 1.2, VAlign = 1 } }; c.X.V = px; c.Y.V = -.42; return c; } lx = kind == 0 ? .25 : .42; var t1 = new Track { Id = P.NextId++, Role = "sub" }; t1.Clips.Add(Tag("앞", -lx)); var t2 = new Track { Id = P.NextId++, Role = "sub" }; t2.Clips.Add(Tag("뒤", lx)); q.Tracks.Add(t1); q.Tracks.Add(t2); }
                r = WedgeSeq(q, at);
            }); Select(r.Id); SeqChanged?.Invoke(); return r;
        }
        Clip Line(long d, double x) { var c = new Clip { Id = P.NextId++, Type = "color", Color = 0xFFFFFFFF, Name = I18n.T("선"), Dur = d }; c.Crop[0] = c.Crop[2] = .4985; c.X.V = x == 0 ? .0004 : x; return c; }   // 가운데에 그대로 둔 색 클립은 엔진이 화면 전체를 칠한다

        // ── 부분만 움직이기 ──
        /// <summary>지금 보이는 순간의 값으로 굳힌 클립. at 부터 want 만큼(원본에 여분이 있으면 끝을 지나서도) 움직이는 화면만 남는다</summary>
        Clip Held(Clip c, long at, long want)
        {
            long l = at - c.Start; if (c.Text != null && c.Text.Anim > 0) return null; double o = 1; if (c.VIn > 0 && l < c.VIn) o *= l / (double)c.VIn; if (c.VOut > 0 && c.Dur - l < c.VOut) o *= (c.Dur - l) / (double)c.VOut;
            var k = c.Copy(P.NextId++); foreach (var p in k.Params) if (p.Animated) { p.V = p.At(l); p.K = null; } k.Opacity.V *= o; k.VIn = k.VOut = k.AIn = k.AOut = 0; k.TIn = k.TOut = ""; k.TInDur = k.TOutDur = 0; k.Mute = true; k.Takes = null; if (l > 0) k.CutHead(l); long more = want - k.Dur; if (more > 0) more = Math.Min(more, Room(k)); if (more != 0) k.CutTail(-more); k.Start = 0; return k;
        }
        /// <summary>끝을 지나서 더 늘릴 수 있는 만큼</summary>
        long Room(Clip c) { if (!c.Timed) return long.MaxValue / 4; long sd = P.SrcDur(c); return sd <= 0 ? 0 : P.FrameT(P.FrameAt((long)(Math.Max(0, c.Rev ? c.In : sd - c.In - c.SrcLen) / c.Speed) + P.Frame / 50)); }
        /// <summary>지금 화면은 멈춘 채 pts 안쪽만 loop 초를 되풀이해 움직이는 클립을 끼운다. swing 이면 갔다가 거꾸로 돌아오고, 아니면 끝과 처음을 겹쳐 이음매를 숨긴다</summary>
        public Clip Living(double[] pts, double loop, double total, bool swing)
        {
            long at = P.Snap(_now); if (!CanWedge(at)) return null; Pause(); at = Math.Min(at, P.Dur - P.Frame); if (MidTrans(at)) { Say(I18n.T("화면이 바뀌는 중간에서는 만들 수 없습니다. 지금 선을 조금 옮겨 주세요.")); return null; }
            var cs = P.Tracks.Where(t => t.Video && !t.Hide && !t.Lock).Select(t => new { t, c = t.At(at) }).Where(x => x.c != null).ToList(); var tm = cs.Where(x => x.c.Timed).ToList(); if (tm.Count == 0) { Say(I18n.T("지금 선을 영상 클립 위에 놓아 주세요.")); return null; }
            long have = tm.Min(x => x.c.End - at + Room(x.c)), L = P.Snap((long)(loop * En.TPS)), X = swing ? 0 : P.Snap(Math.Min(En.TPS / 2, L / 3)), D = Math.Max(P.Frame * 2, P.Snap((long)(total * En.TPS))); if (have < L + X) { if (!swing) X = P.Snap(Math.Min(X, have / 4)); L = P.FrameT(P.FrameAt(have - X)); } if (L < En.TPS / 3) { Say(I18n.T("지금 선 뒤에 움직일 장면이 모자랍니다. 조금 앞에서 해 보세요.")); return null; }
            var m = Shoot(LookShot(at, true), out string err); if (m == null) { Say(err); return null; } m.Id = NextMedia; Clip r = null;
            Do("부분만 움직이기", () =>
            {
                P.Media.Add(m); Seq Layer(long from, long len, bool back) { var q = OpenMade(I18n.T("움직이는 층")); foreach (var x in cs) { var k = Held(x.c, at, from + len); if (k == null) continue; if (from > 0) { k.CutHead(from); k.Start = 0; } if (back && k.Timed) k.Rev = !k.Rev; if (x.t == P.Main) Put(q, q.Tracks[0], k); else Over_(q, k); } if (q.Tracks[0].Clips.Count == 0) Put(q, q.Tracks[0], Blank(len)); return q; }
                var a = Layer(0, L, false); var b = swing ? Layer(0, L, true) : X > 0 ? Layer(L, X, false) : null; var o = OpenMade(I18n.T("부분 움직임")); Clip Use(Seq q, long st, long d) => new Clip { Id = P.NextId++, Type = "seq", Seq = q.Id, Name = q.Name, Start = st, Dur = Math.Min(d, D - st), Mute = true }; var soft = new List<Clip>();
                int i = 0; for (long t = 0; t < D; t += L, i++) { Put(o, o.Tracks[0], Use(swing && i % 2 == 1 ? b : a, t, L)); if (!swing && b != null && i > 0) { var k = Use(b, t, X); k.Opacity = new P(1) { K = new List<Kf> { new Kf { V = 1 }, new Kf { T = X, V = 0 } } }; soft.Add(k); } } if (soft.Count > 0) Over_(o, soft.ToArray());
                Over_(o, new Clip { Id = P.NextId++, Type = "image", Media = m.Id, Name = StillName(m), Dur = D, Mask = new MaskS { Type = 4, Inv = true, Smooth = true, Pts = pts, W = new P(100), H = new P(100), Feather = new P(2) } }); r = WedgeSeq(o, at);
            }); Select(r.Id); SeqChanged?.Invoke(); return r;
        }

        // ── 멈춘 인물 제목 ──
        public static readonly string[] Heroes = { "뒤를 흑백으로", "뒤를 흐리게", "뒤를 한 가지 색으로" };
        /// <summary>화면을 멈추고 pts 로 오린 사람만 앞으로 나오게 한 뒤 옆에 이름을 적는다</summary>
        public Clip Hero(double[] pts, string name, string about, int style, double sec, uint color)
        {
            long at = P.Snap(_now); if (!CanWedge(at)) return null; Pause(); at = Math.Min(at, P.Dur - P.Frame); var m = Shoot(LookShot(at, true), out string err); if (m == null) { Say(err); return null; } m.Id = NextMedia; Clip r = null; long D = Math.Max(P.Frame * 4, P.Snap((long)(sec * En.TPS)));
            var xs = pts.Where((v, i) => i % 2 == 0).ToList(); var ys = pts.Where((v, i) => i % 2 == 1).ToList(); double x0 = Math.Max(0, xs.Min()), x1 = Math.Min(1, xs.Max()), cx = (x0 + x1) / 2 - .5, cy = (Math.Max(0, ys.Min()) + Math.Min(1, ys.Max())) / 2 - .5; bool left = x0 >= 1 - x1; double w = Math.Max(.26, (left ? x0 : 1 - x1) - .07), mid = left ? .035 + w / 2 - .5 : .5 - .035 - w / 2;
            Do("멈춘 인물 제목", () =>
            {
                P.Media.Add(m); Clip Img(bool cut) => new Clip { Id = P.NextId++, Type = "image", Media = m.Id, Name = StillName(m), Dur = D, Mask = cut ? new MaskS { Type = 4, Smooth = true, Pts = pts, W = new P(100), H = new P(100), Feather = new P(.4) } : null }; FxI Fx_(string id, params object[] kv) { var f = FxCat.Make(id); for (int i = 0; i < kv.Length; i += 2) if (f.Par.TryGetValue((string)kv[i], out var p)) p.V = Convert.ToDouble(kv[i + 1]); return f; }
                var cq = OpenMade(I18n.T("오린 사람")); Put(cq, cq.Tracks[0], Blank(D)); Over_(cq, Img(true)); var q = OpenMade(name.Trim() == "" ? I18n.T("인물 제목") : name.Trim()); Clip bg; if (style == 2) bg = new Clip { Id = P.NextId++, Type = "color", Color = color, Dur = D }; else { bg = Img(false); bg.Fx.Add(style == 0 ? Fx_("bw") : Fx_("blur", "rad", 34)); bg.Fx.Add(Fx_("color", "exposure", style == 0 ? -80 : -60)); bg.Scale = Keys_(0, 1, 0, sec, 1.05, 0); } Put(q, q.Tracks[0], bg);
                var man = SeqClip(cq); man.Mute = true; man.Fx.Add(Fx_("outline", "wid", 9)); double z = 1.07; man.Scale = Keys_(0, 1, 4, .35, z, 1); man.X = Keys_(0, 0, 4, .35, -cx * (z - 1), 1); man.Y = Keys_(0, 0, 4, .35, -cy * (z - 1), 1); Over_(q, man); var tr = new Track { Id = P.NextId++, Role = "sub" }; q.Tracks.Add(tr); var tr2 = new Track { Id = P.NextId++, Role = "sub" }; q.Tracks.Add(tr2);
                void Say_(Track to, string s, double size, double y, double late, bool box) { if (s.Trim() == "") return; long st = P.Snap((long)(late * En.TPS)); var c = new Clip { Id = P.NextId++, Type = "title", Start = st, Dur = D - st, VIn = En.TPS / 4, Text = new TextS { Text = s.Trim(), Size = size, Bold = !box, OutlineW = 0, ShadowD = box ? 0 : .35, Shadow = 0x80000000, Box = box ? 0xE6FFFFFF : 0, Color = box ? 0xFF16161C : 0xFFFFFFFF, BoxPad = 1.3, VAlign = 1, MaxW = w * 100 } }; c.X = Keys_(0, mid + (left ? -.05 : .05), 4, .4, mid, 1); c.Y.V = y; to.Clips.Add(c); }
                int len = Math.Max(1, name.Trim().Split('\n').Max(Speech.Wide)); double big = Math.Max(5, Math.Min(13, w * 100 * P.W / P.H / (len * .56))); Say_(tr, name, big, -.03, .25, false); Say_(tr2, about, Math.Min(4.4, big * .55), -.03 + big / 100 * .72 + .045, .45, true); r = WedgeSeq(q, at);
            }); Select(r.Id); SeqChanged?.Invoke(); return r;
        }
    }
    public sealed partial class MainForm
    {
        void DoCompare(int kind) { var s = _tray?.Selected ?? new List<Media>(); if (s.Count != 2) s = E.P.Media.Where(m => m.Still != null).Reverse().Take(2).Reverse().ToList(); if (s.Count < 2) { Note(I18n.T("장면을 두 개 담은 뒤에 비교할 수 있습니다.")); return; } if (s[0].Still.At > s[1].Still.At) s.Reverse(); if (E.Compare(s[0], s[1], kind) != null) Note(I18n.T("비교하는 클립을 넣었습니다. 두 번 누르면 안에서 자리와 글자를 고칠 수 있습니다.")); }
        /// <summary>미리보기 위에 모양을 그리게 한다</summary>
        void Outline(string hint, Action<double[]> done) { E.Pause(); long at = E.Now; Note(I18n.T(hint)); _pv.PickPen(null, true, p => { if (p == null) return; if (E.Now != at) E.Seek(at); done(p); }); }
        void DoLiving()
        {
            if (E.P.Dur == 0) return; double loop = Kit.GetNum("live.loop", 2), all = Kit.GetNum("live.all", 6); int way = (int)Kit.GetNum("live.way", 0); E.Pause(); if (Dialogs.Custom(this, "부분만 움직이기", "지금 화면은 사진처럼 멈추고, 그린 자리 안쪽만 계속 움직입니다. 물결 · 연기 · 머리카락처럼 한곳에서 움직이는 것이 잘 어울리고, 카메라가 움직인 장면은 이음매가 보입니다.", new[] { "자리 그리기", "취소" }, box =>
            {
                int w = T.Dpi(420); var a = new Dial("되풀이할 길이", .4, 8, 2, v => v.ToString("0.0") + I18n.T("초"), w, .1) { Value = loop }; a.Set = v => loop = v; box.Body.Controls.Add(a); var b = new Dial("전체 길이", 1, 30, 6, v => v.ToString("0.0") + I18n.T("초"), w, .5) { Value = all }; b.Set = v => all = v; box.Body.Controls.Add(b); var g = new TSegment("이어지게 되풀이", "갔다가 되돌아오기") { SelectedIndex = way, Margin = new Padding(0, T.Dpi(12), 0, 0) }; g.SelectedIndexChanged += (s, e) => way = g.SelectedIndex; box.Body.Controls.Add(g);
            }) != 0) return; Kit.Set("live.loop", loop); Kit.Set("live.all", all); Kit.Set("live.way", way); Outline("움직일 자리를 점으로 찍어 두르고 Enter 를 누르세요.", p => { if (E.Living(p, loop, all, way == 1) != null) Note(I18n.T("움직이는 장면을 끼웠습니다. 재생해 보세요.")); });
        }
        void DoHero()
        {
            if (E.P.Dur == 0) return; string nm = "", ab = ""; int st = (int)Kit.GetNum("hero.style", 0); double sec = Kit.GetNum("hero.sec", 3); uint col = (uint)Kit.GetNum("hero.color", 0xFFB62779); E.Pause(); if (Dialogs.Custom(this, "멈춘 인물 제목", "화면을 멈추고 오려 낸 사람만 앞으로 나오게 한 뒤, 빈 쪽에 이름을 적습니다.", new[] { "사람 오리기", "취소" }, box =>
            {
                int w = T.Dpi(420); TInput In(string h) { box.Body.Controls.Add(new Label { Text = I18n.T(h), AutoSize = true, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(3)) }); var i = new TInput { Width = w }; box.Body.Controls.Add(i); return i; } var a = In("이름"); a.Box.TextChanged += (s, e) => nm = a.Box.Text; var b = In("한 줄 소개 (비워도 됩니다)"); b.Box.TextChanged += (s, e) => ab = b.Box.Text;
                var g = new TSegment(Ed.Heroes) { SelectedIndex = st, Margin = new Padding(0, T.Dpi(12), 0, T.Dpi(4)) }; g.SelectedIndexChanged += (s, e) => st = g.SelectedIndex; box.Body.Controls.Add(g); box.Body.Controls.Add(new Label { Text = I18n.T("뒤에 깔 색 (한 가지 색으로 할 때)"), AutoSize = true, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(6), 0, 0) }); var cb = new ColorBtn(Color.FromArgb((int)col)) { Margin = new Padding(0, T.Dpi(6), 0, T.Dpi(4)) }; cb.Changed += (s, e) => { col = (uint)cb.Value.ToArgb(); g.SelectedIndex = 2; }; box.Body.Controls.Add(cb); var d = new Dial("길이", 1, 10, 3, v => v.ToString("0.0") + I18n.T("초"), w, .5) { Value = sec }; d.Set = v => sec = v; box.Body.Controls.Add(d);
            }) != 0) return; Kit.Set("hero.style", st); Kit.Set("hero.sec", sec); Kit.Set("hero.color", (double)col); if (nm.Trim() == "") { Note(I18n.T("이름을 적어 주세요.")); return; } Outline("사람을 따라 점을 찍어 두르고 Enter 를 누르세요.", p => { if (E.Hero(p, nm, ab, st, sec, col) != null) Note(I18n.T("인물 제목을 끼웠습니다. 두 번 누르면 안에서 글자를 고칠 수 있습니다.")); });
        }
        void SceneTools(ToolStripMenuItem p, Action<ToolStripMenuItem, string, Action, string, bool> A) { bool any = E.P.Dur > 0; int n = E.P.Media.Count(m => m.Still != null); A(p, "부분만 움직이기…", DoLiving, null, any); A(p, "멈춘 인물 제목…", DoHero, null, any); p.DropDownItems.Add(new ToolStripSeparator()); for (int i = 0; i < Ed.Compares.Length; i++) { int q = i; A(p, I18n.T("두 장면 비교") + ": " + I18n.T(Ed.Compares[i]), () => DoCompare(q), null, n > 1); } }
    }
}
