// 1.14 의 창과 메뉴: 박자 · 클립 음량 · 다른 프로젝트 · 메모 · 글자 찾아 바꾸기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>제목과 자막에서 글자를 찾아 바꾼다. 떠 있는 채로 편집을 계속할 수 있다</summary>
    public sealed class FindTextForm : ThemedForm
    {
        public static FindTextForm Open_; readonly Ed E; readonly TInput _a, _b; readonly TCheck _cs, _all; readonly Label _n; readonly Pane _v; readonly TButton _next, _one, _every; List<Ed.TextHit> _h = new List<Ed.TextHit>(); int _ix = -1, _sy; bool _busy;
        sealed class Pane : Panel { public Pane() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); } }
        public TInput Find_ => _a; public TInput By_ => _b; public IReadOnlyList<Ed.TextHit> Hits => _h; public Control Rows => _v; protected override bool ShowWithoutActivation => DevShot.On;
        public FindTextForm(Ed e, Form owner)
        {
            E = e; Owner = owner; var t = T.Cur; Text = I18n.T("글자 찾아 바꾸기"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true; ClientSize = new Size(T.Dpi(440), T.Dpi(470)); MinimumSize = new Size(T.Dpi(360), T.Dpi(360)); StartPosition = FormStartPosition.Manual; var wa = Screen.FromControl(owner).WorkingArea; Location = new Point(Math.Max(wa.X, Math.Min(owner.Left + T.Dpi(90), wa.Right - Width)), Math.Max(wa.Y, Math.Min(owner.Top + T.Dpi(90), wa.Bottom - Height)));
            _a = new TInput(200); _b = new TInput(200); KeyCue.Set(_a.Box, I18n.T("찾을 글자")); KeyCue.Set(_b.Box, I18n.T("바꿀 글자 (비우면 지웁니다)")); _cs = new TCheck("대문자 · 소문자 구분"); _all = new TCheck("모든 타임라인에서"); _n = new Label { AutoSize = false, ForeColor = t.SubText, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft }; _v = new Pane { BackColor = t.Window }; _next = new TButton("다음"); _one = new TButton("바꾸기"); _every = new TButton("모두 바꾸기", BtnKind.Primary); foreach (Control c in new Control[] { _a, _b, _cs, _all, _n, _v, _next, _one, _every }) Controls.Add(c);
            _a.Box.TextChanged += (s, a) => Look(true); _cs.CheckedChanged += (s, a) => Look(true); _all.CheckedChanged += (s, a) => Look(true); _next.Click += (s, a) => Go(_ix + 1); _one.Click += (s, a) => One(); _every.Click += (s, a) => Every(); _v.Paint += Draw; _v.MouseWheel += (s, a) => { _sy = Math.Max(0, Math.Min(Over, _sy - a.Delta / 2)); _v.Invalidate(); }; _v.MouseDown += (s, a) => { _v.Focus(); int i = (a.Y + _sy) / Rh; if (i >= 0 && i < _h.Count) Go(i); }; E.Changed += Re; FormClosed += (s, a) => { E.Changed -= Re; Open_ = null; }; Open_ = this; Look(true); Lay();
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Lay(); }
        void Lay() { if (_every == null) return; int p = T.Dpi(16), w = ClientSize.Width - p * 2, y = Padding.Top + T.Dpi(12); _a.SetBounds(p, y, w, _a.Height); y = _a.Bottom + T.Dpi(8); _b.SetBounds(p, y, w, _b.Height); y = _b.Bottom + T.Dpi(10); _cs.Location = new Point(p, y); _all.Location = _cs.Width + _all.Width + T.Dpi(16) <= w ? new Point(p + _cs.Width + T.Dpi(16), y) : new Point(p, y + _cs.Height + T.Dpi(4)); _all.Visible = E.P.Seqs.Count > 1; y = (_all.Visible ? _all.Bottom : _cs.Bottom) + T.Dpi(6); _n.SetBounds(p, y, w, T.Fh(24)); y = _n.Bottom + T.Dpi(2); int by = ClientSize.Height - T.Dpi(14) - _every.Height; _every.Location = new Point(ClientSize.Width - p - _every.Width, by); _one.Location = new Point(_every.Left - T.Dpi(8) - _one.Width, by); _next.Location = new Point(_one.Left - T.Dpi(8) - _next.Width, by); _v.SetBounds(T.Dpi(8), y, ClientSize.Width - T.Dpi(16), Math.Max(T.Dpi(40), by - T.Dpi(10) - y)); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { Close(); return true; } if (k == Keys.Enter) { if (_b.Box.Focused) One(); else Go(_ix + 1); return true; } return base.ProcessCmdKey(ref m, k); }
        int Rh => T.Fh(46); int Over => Math.Max(0, _h.Count * Rh - _v.Height); void Re() { if (!_busy && !IsDisposed) Look(false); }
        void Look(bool fresh) { var cur = !fresh && _ix >= 0 && _ix < _h.Count ? _h[_ix] : null; _h = E.FindText(_a.Box.Text, _cs.Checked, _all.Checked && E.P.Seqs.Count > 1); _ix = cur == null ? -1 : _h.FindIndex(x => x.C.Id == cur.C.Id && x.At == cur.At); _n.Text = _a.Box.Text == "" ? I18n.T("제목과 자막에서 찾습니다.") : _h.Count == 0 ? I18n.T("찾는 글자가 없습니다.") : I18n.F("{0}곳을 찾았습니다.", _h.Count); _next.Enabled = _one.Enabled = _every.Enabled = _h.Count > 0; _sy = Math.Max(0, Math.Min(_sy, Over)); if (fresh) _sy = 0; _v.Invalidate(); }
        void Go(int i) { if (_h.Count == 0) return; _ix = i >= _h.Count || i < 0 ? 0 : i; var h = _h[_ix]; _busy = true; try { E.Pause(); if (h.Q != E.P.Cur) { E.OpenSeq(h.Q.Id); int id = _ix; _busy = false; Look(false); _busy = true; _ix = Math.Min(id, _h.Count - 1); h = _h[_ix]; } E.Select(h.C.Id); if (E.Now < h.C.Start || E.Now >= h.C.End) E.Seek(h.C.Start + h.C.Dur / 2); } finally { _busy = false; } if ((_ix + 1) * Rh - _sy > _v.Height) _sy = (_ix + 1) * Rh - _v.Height; else if (_ix * Rh < _sy) _sy = _ix * Rh; _v.Invalidate(); }
        void One() { if (_h.Count == 0) return; if (_ix < 0) { Go(0); return; } int i = _ix; var h = _h[i]; _busy = true; try { E.ReplaceText(new List<Ed.TextHit> { h }, _b.Box.Text); } finally { _busy = false; } _ix = -1; Look(false); if (_h.Count > 0) { int n = _h.FindIndex(x => x.C.Id == h.C.Id ? x.At >= h.At + _b.Box.Text.Length : x.C.Start > h.C.Start); Go(n < 0 ? 0 : n); } }
        void Every() { int n; _busy = true; try { n = E.ReplaceText(_h, _b.Box.Text); } finally { _busy = false; } Look(true); _n.Text = I18n.F("{0}곳을 바꿨습니다. 되돌리기로 한 번에 돌아갑니다.", n); }
        void Draw(object o, PaintEventArgs e)
        {
            var g = e.Graphics; var t = T.Cur; g.SmoothingMode = SmoothingMode.AntiAlias; for (int i = Math.Max(0, _sy / Rh); i < _h.Count && i * Rh - _sy < _v.Height; i++)
            {
                var h = _h[i]; var r = new Rectangle(T.Dpi(4), i * Rh - _sy, _v.Width - T.Dpi(12), Rh - T.Dpi(3)); if (i == _ix) using (var p = Theme.RoundRect(r, T.Dpi(7))) using (var b = new SolidBrush(Kit.Mix(t.Window, t.Accent, .2))) g.FillPath(b, p); TextRenderer.DrawText(g, E.P.Tc(h.C.Start) + (h.Q != E.P.Cur ? "  ·  " + E.SeqName(h.Q) : ""), t.Small, new Rectangle(r.X + T.Dpi(8), r.Y + T.Dpi(3), r.Width - T.Dpi(12), T.Fh(16)), t.SubText, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                string s = h.C.Text.Text.Replace('\n', ' '); int a = Math.Max(0, h.At - 18); string pre = (a > 0 ? "…" : "") + s.Substring(a, h.At - a), mid = s.Substring(h.At, h.Len), post = s.Substring(h.At + h.Len); int x = r.X + T.Dpi(8), y = r.Y + T.Fh(20); foreach (var q in new[] { new { z = pre, f = t.Font, c = t.Text }, new { z = mid, f = t.Bold, c = t.Accent }, new { z = post, f = t.Font, c = t.Text } }) { if (q.z == "" || x > r.Right - T.Dpi(20)) continue; TextRenderer.DrawText(g, q.z, q.f, new Rectangle(x, y, r.Right - x - T.Dpi(6), T.Fh(20)), q.c, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix); x += TextRenderer.MeasureText(g, q.z, q.f, new Size(9999, 99), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width; }
            }
            if (Over > 0) { int bh = Math.Max(T.Dpi(28), _v.Height * _v.Height / (Over + _v.Height)), by = (int)((_v.Height - bh) * (_sy / (double)Over)); using (var b = new SolidBrush(Color.FromArgb(120, t.SubText))) g.FillRectangle(b, _v.Width - T.Dpi(6), by, T.Dpi(4), bh); }
        }
    }
    public sealed partial class MainForm
    {
        static Control Line(string s, Control k, int w = 150) { var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, BackColor = Color.Transparent }; p.Controls.Add(new Label { Text = I18n.T(s), AutoSize = false, Width = T.Dpi(w), Height = k.Height, TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.Transparent }, 0, 0); p.Controls.Add(k, 1, 0); return p; }
        static Label Wide(string s, bool dim = true) => new Label { AutoSize = true, MaximumSize = new Size(T.Dpi(490), 0), ForeColor = dim ? T.Cur.SubText : T.Cur.Accent, BackColor = Color.Transparent, Margin = new Padding(T.Dpi(3), T.Dpi(8), 0, T.Dpi(4)), Text = s };
        public void FindText() { if (FindTextForm.Open_ != null) { FindTextForm.Open_.Activate(); return; } var f = new FindTextForm(E, this); f.Show(this); if (!DevShot.On) f.Find_.Box.Focus(); }

        // ── 박자에 맞춰 자르기 ──
        public void BeatDlg()
        {
            E.Pause(); if (E.P.Main.Clips.Count == 0) return; var src = E.BeatSource(); if (src == null) { Note(I18n.T("박자를 찾을 소리가 없습니다. 음악을 먼저 넣어 주세요.")); return; } Ed.BeatMap bm = null; string sn = E.P.MediaOf(src)?.Name ?? src.Name; if (!Busy("박자 찾는 중", p => { p(.3, null); bm = E.FindBeats(src); return true; }, out string er)) { if (er != null) Dialogs.Error(this, er); return; } if (bm.At.Count < 2) { Note(I18n.T("이 소리에서는 박자를 찾지 못했습니다.")); return; }
            int[] ev = { 1, 2, 4, 8 }; TCombo how = null, every = null; Label res = null; int many = E.P.Main.Clips.Count(c => E.Sel.Contains(c.Id)); int r = Dialogs.Custom(this, "박자에 맞춰 자르기", I18n.F("'{0}' 의 박자: {1}", Names.Keep(sn), bm.Bpm > 0 ? I18n.F("약 {0} BPM, 박자 {1}개", bm.Bpm.ToString("0"), bm.At.Count) : I18n.F("빠르기가 일정하지 않아 큰 소리 {0}곳을 씁니다", bm.At.Count)), new[] { "맞추기", "취소" }, box =>
            {
                how = new TCombo(330, Ed.BeatHow.Select(I18n.T).Cast<object>().ToArray()); every = new TCombo(330, ev.Select(n => (object)(n == 1 ? I18n.T("박자마다") : I18n.F("{0}박마다", n) + (n == 4 ? "  (" + I18n.T("보통 한 마디") + ")" : ""))).ToArray()); how.SelectedIndex = E.P.Main.Clips.Count == 1 ? 2 : (int)Math.Min(1, Kit.GetNum("beat.how", 0)); every.SelectedIndex = Math.Max(0, Math.Min(3, (int)Kit.GetNum("beat.every", 2))); res = Wide("");
                void Up() { int h = how.SelectedIndex; long span = E.P.Main.End; int n = bm.At.Where((t, i) => ((i - bm.Strong) % ev[every.SelectedIndex] + ev[every.SelectedIndex]) % ev[every.SelectedIndex] == 0).Count(t => t < span); res.Text = I18n.T(h == 0 ? "클립마다 다음 박자까지만 남깁니다. 원본이 짧으면 더 빠른 박자에서 바뀝니다." : h == 1 ? "이음매를 가까운 박자로 조금씩만 옮깁니다. 차례와 분위기는 그대로입니다." : "본편을 박자마다 나눕니다. 지우거나 순서를 바꾸기 좋습니다.") + "\n" + I18n.F("본편 안의 자리 {0}곳", n) + "  ·  " + (many > 1 ? I18n.F("고른 클립 {0}개에만", many) : I18n.T("본편 전체에")) + "\n" + I18n.T("음악은 움직이지 않고, 위에 얹은 제목은 아래 클립을 따라갑니다."); } how.SelectedIndexChanged += (s, e) => Up(); every.SelectedIndexChanged += (s, e) => Up(); Up(); box.Body.Controls.Add(Line("무엇을", how, 100)); box.Body.Controls.Add(Line("얼마나 자주", every, 100)); box.Body.Controls.Add(res);
            }); if (r != 0) return; Kit.Set("beat.how", how.SelectedIndex); Kit.Set("beat.every", every.SelectedIndex); int got = E.CutToBeat(bm, how.SelectedIndex, ev[every.SelectedIndex]); _tl.Invalidate(); Note(got == 0 ? I18n.T("바꿀 자리가 없습니다.") : I18n.F("이음매 {0}곳을 박자에 맞췄습니다.", got));
        }
        // ── 클립 음량 ──
        public void MatchNeighbor(long id, int direction)
        {
            var c = E.P.Find(id, out _);
            if (c == null || E.One != c || E.TrackOf(c).Lock || c.Mute || !E.P.HasAudio(c)) return;
            var clips = E.TrackOf(c).Clips;
            var other = direction < 0 ? clips.LastOrDefault(x => x.End <= c.Start && !Ed.IsBlank(x)) :
                clips.FirstOrDefault(x => x.Start >= c.End && !Ed.IsBlank(x));
            if (other == null || other.Mute || !E.P.HasAudio(other))
            {
                Note(I18n.T("옆 클립에 사용할 수 있는 소리가 없습니다."));
                return;
            }
            E.Pause();
            Dictionary<long, double> plan = null;
            int held = 0;
            if (!Busy("음량 재는 중", p =>
            {
                double target = E.LufsOf(other, out _);
                if (double.IsNaN(target)) return true;
                if (!p(.5, null)) return false;
                plan = E.LoudPlan(target, f => p(.5 + .5 * f, null), out _, out held);
                return plan != null;
            }, out string error))
            {
                if (error != null) Dialogs.Error(this, error);
                return;
            }
            if (plan == null || !plan.ContainsKey(id) || plan.Count != 1)
            {
                Note(I18n.T("소리가 너무 작거나 짧아 잴 수 없습니다."));
                return;
            }
            E.PutLoud(plan);
            Note(held > 0 ? I18n.F("{0}개는 소리가 넘치지 않게 덜 올렸습니다.", 1) : I18n.F("클립 {0}개의 음량을 맞췄습니다.", 1));
        }
        public void LoudDlg()
        {
            E.Pause(); var cs = E.SelClips.Where(c => E.P.HasAudio(c) && !c.Mute).ToList(); if (cs.Count == 0) { Note(I18n.T("소리가 있는 클립을 먼저 고르세요.")); return; } var names = new List<string> { I18n.T("유튜브 · 스포티파이") + "  −14", I18n.T("팟캐스트") + "  −16", I18n.T("유럽 방송 (EBU R128)") + "  −23", I18n.T("한국 · 미국 방송") + "  −24" }; if (cs.Count > 1) names.Insert(0, I18n.T("고른 클립끼리 비슷하게 (가운데 값에)")); int k = Dialogs.Pick(this, I18n.F("소리가 있는 클립 {0}개의 음량을 하나씩 재서 맞춥니다. 어디에 맞출까요?", cs.Count) + "\n" + I18n.T("소리가 넘치지 않는 데까지만 올립니다."), names, 0, "클립 음량 맞추기 (LUFS)"); if (k < 0) return;
            double to = cs.Count > 1 ? k == 0 ? double.NaN : new[] { -14.0, -16, -23, -24 }[k - 1] : new[] { -14.0, -16, -23, -24 }[k]; Dictionary<long, double> plan = null; int quiet = 0, held = 0; if (!Busy("음량 재는 중", p => (plan = E.LoudPlan(to, f => p(f, null), out quiet, out held)) != null, out string er)) { if (er != null) Dialogs.Error(this, er); return; } int n = plan.Count == 0 ? 0 : E.PutLoud(plan);
            string s = n == 0 ? I18n.T("소리가 너무 작거나 짧아 잴 수 없습니다.") : I18n.F("클립 {0}개의 음량을 맞췄습니다.", n); if (n > 0 && quiet > 0) s += " " + I18n.F("{0}개는 소리가 없어 두었습니다.", quiet); if (held > 0) s += " " + I18n.F("{0}개는 소리가 넘치지 않게 덜 올렸습니다.", held); Note(s);
        }
        // ── 다른 프로젝트에서 ──
        void TakeDlg() { string f; using (var d = new OpenFileDialog { Filter = I18n.T("CutSmith 프로젝트") + "|*.enow", InitialDirectory = Kit.Get("proj.dir", ""), Title = I18n.T("가져올 프로젝트") }) { if (d.ShowDialog(this) != DialogResult.OK) return; f = d.FileName; } TakeDlg(f); }
        public void TakeDlg(string file)
        {
            E.Pause(); Project q; try { q = Project.Load(file); } catch (Exception x) { Dialogs.Error(this, x.Message, "열 수 없음"); return; } var sq = q.Seqs.Where(s => s.Dur > 0).ToList(); int miss = q.Media.Count(m => m.Missing); if (sq.Count == 0 && q.Media.Count == 0) { Note(I18n.T("이 프로젝트는 비어 있습니다.")); return; }
            var ck = new List<TCheck>(); TCombo how = null; int r = Dialogs.Custom(this, "다른 프로젝트에서 가져오기", Names.Keep(Path.GetFileNameWithoutExtension(file)) + "  ·  " + I18n.F("파일 {0}개", q.Media.Count(m => m.Still == null)) + (miss > 0 ? "  ·  " + I18n.F("{0}개는 찾을 수 없음", miss) : ""), new[] { "가져오기", "취소" }, box =>
            {
                how = new TCombo(360, new object[] { I18n.T("클립을 풀어서 끝에 잇기"), I18n.T("묶음 하나로 넣기 (안은 열어서 고침)"), I18n.T("파일만 미디어에 넣기") }) { SelectedIndex = sq.Count == 0 ? 2 : 0 }; box.Body.Controls.Add(Line("어떻게", how, 80)); int no = 0; foreach (var s in sq.Take(12)) { var c = new TCheck(Names.Keep(Ed.SeqTitle(q, s)) + "   " + MediaList.Dur(s.Dur) + "  ·  " + I18n.F("클립 {0}개", s.Clips.Count())) { Checked = s == q.Cur || sq.Count == 1 || (!sq.Contains(q.Cur) && no == 0), Margin = new Padding(T.Dpi(6), T.Dpi(6), 0, 0) }; no++; ck.Add(c); box.Body.Controls.Add(c); }
                how.SelectedIndexChanged += (s, e) => { foreach (var c in ck) c.Enabled = how.SelectedIndex != 2; }; if (q.Fn * (long)E.P.Fd != E.P.Fn * (long)q.Fd) box.Body.Controls.Add(Wide(I18n.F("프레임 속도가 달라({0} → {1} fps) 이음매가 가장 가까운 프레임으로 옮겨집니다.", (q.Fn / (double)q.Fd).ToString("0.##"), (E.P.Fn / (double)E.P.Fd).ToString("0.##")))); if (E.Edition == Edition.Cuts && q.Needs() > Edition.Cuts) box.Body.Controls.Add(Wide(I18n.F("{0} 판의 편집이 들어 있어 판도 함께 바뀝니다.", EditionInfo.Names[(int)q.Needs()])));
            }); if (r != 0) return; var pick = Enumerable.Range(0, ck.Count).Where(i => ck[i].Checked).Select(i => q.Seqs.IndexOf(sq[i])).ToList(); int w = how.SelectedIndex; if (w != 2 && pick.Count == 0) return; bool empty = E.P.Dur == 0 && E.P.Media.Count == 0; if (empty) { E.P.W = q.W; E.P.H = q.H; E.P.Fn = q.Fn; E.P.Fd = q.Fd; E.P.Auto = false; } int n = E.TakeFrom(q, pick, w == 0 ? 1 : w == 1 ? 0 : 2); var need = E.P.Needs(); if (need > E.Edition) SetEdition(need); if (w != 2) _tl.Fit(); Note(w == 2 ? I18n.F("파일 {0}개를 미디어에 넣었습니다.", n) : I18n.F("{0}개를 가져왔습니다.", n));
        }
        // ── 메모 ──
        public void NoteDlg() { var cs = E.SelClips; if (cs.Count == 0) { Note(I18n.T("메모를 붙일 클립을 먼저 고르세요.")); return; } E.Pause(); string s = Dialogs.Input(this, "이 클립의 메모 (나만 봅니다. 내보낸 영상에는 나오지 않습니다)", cs[0].Note, "메모"); if (s != null) E.SetNote(s.Trim()); }
        void NotesList() { var l = E.Notes; if (l.Count == 0) { Note(I18n.T("메모가 있는 클립이 없습니다. 클립을 오른쪽 클릭해 붙일 수 있습니다.")); return; } E.Pause(); int k = Dialogs.Pick(this, "어느 클립으로 갈까요?", l.Select(c => E.P.Tc(c.Start) + "   " + Names.Keep(c.Note)).ToArray(), 0, "메모 목록"); if (k >= 0) { E.Select(l[k].Id); E.Seek(l[k].Start); } }
        // ── 메뉴 ──
        void Menu14(Clip c, ContextMenuStrip m, Func<string, ToolStripMenuItem> Grp, Action<ToolStripMenuItem, string, Action, string, bool> S)
        {
            var nt = Grp("색 · 메모"); S(nt, c.Note == "" ? "메모 붙이기…" : "메모 고치기…", NoteDlg, "Alt+M", true); if (c.Note != "") S(nt, "메모 지우기", () => E.SetNote(""), null, true); nt.DropDownItems.Add(new ToolStripSeparator()); for (int i = 0; i < Ed.TintNames.Length; i++) { int q = i; var it = new ToolStripMenuItem((c.Tint == i ? "● " : "    ") + I18n.T(Ed.TintNames[i])); if (i > 0) it.ForeColor = TimelineView.Hue(i); it.Click += (s, e) => E.SetTint(q); nt.DropDownItems.Add(it); } m.Items.Add(nt); if (E.Edition == Edition.Cuts) return;
            if (E.Sel.Count == 2) { var it = new ToolStripMenuItem(I18n.T("두 클립 서로 자리 바꾸기")); it.Click += (s, e) => E.SwapClips(); m.Items.Add(it); } if (c.Visual && c.Type != "title" && c.Type != "adjust") { var pp = Grp("화면 속 화면"); PipItems(pp, S); m.Items.Add(pp); }
        }
        void PipItems(ToolStripMenuItem p, Action<ToolStripMenuItem, string, Action, string, bool> A) { for (int i = 0; i < Ed.Pips.Length; i++) { if (i >= 6 && E.Edition != Edition.Acts) break; int q = i; A(p, Ed.Pips[i], () => { if (E.Pip(q)) { Preview.Handles = true; _pv.StageC.Invalidate(); } }, null, E.Sel.Count > 0); } }
        public static void SafeItems(ToolStripMenuItem p, Ed e) { for (int i = 0; i < Ed.Safes.Length; i++) { int q = i; var it = new ToolStripMenuItem((e.SafeMode == i ? "● " : "    ") + I18n.T(Ed.Safes[i])); it.Click += (s, a) => e.SetSafe(q); p.DropDownItems.Add(it); } }
        bool Act14(string id) { switch (id) { case "findtext": FindText(); return true; case "beatcut": BeatDlg(); return true; case "swap": E.SwapClips(); return true; case "note": NoteDlg(); return true; case "clipnotes": NotesList(); return true; case "loud": LoudDlg(); return true; case "getproj": TakeDlg(); return true; case "srcfill": { var ms = _list.Selected; if (ms.Count == 0) { Note(I18n.T("왼쪽 미디어에서 넣을 원본을 먼저 고르세요.")); return true; } E.Pause(); E.FillIn(ms[0], 0, ms[0].Dur); return true; } } return false; }
    }
}
