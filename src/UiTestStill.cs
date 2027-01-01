// 화면 조작 시험: 장면 캡처 단추 · 메뉴 · 모음 · 다시 찍기와 1.9 의 새 도구
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        static void Renew(Edition ed, string[] f, int w = 0) { E.Pause(); E.New(); E.Edition = ed; Prefs.Edition = ed; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; if (w > 0) F.ClientSize = new Size(w, F.ClientSize.Height); F.Show(); Shot.Pump(400); F.AddOnStart(f); Shot.Pump(400); }
        static void MenuShot(ContextMenuStrip m, string n) { m.Show(F, new Point(500, 200)); Shot.Pump(250); using (var b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Log.Path + "." + n + ".png"); } m.Close(); }
        static void Look_(bool dark, bool en) { Kit.Set("theme", dark ? "dark" : "light"); Kit.ApplyTheme(); I18n.Init(en ? "en" : "ko"); }
        static string Kinds() => string.Join(" ", E.P.Main.Clips.Select(c => (c.Type == "image" ? "i" : c.Type == "seq" ? "s" : "v") + E.P.FrameAt(c.Dur + E.P.Frame / 20)));
        static void Stills(string[] f)
        {
            long T(double s) => E.P.Snap((long)(s * En.TPS)); int Dp(int v) => NowKit.UI.T.Dpi(v); Prefs.StillAt = 0; Prefs.StillLook = true; Prefs.StillSec = 2; Renew(Edition.Edits, new[] { f[0] }); E.Seek(T(6)); E.CutTail(); E.Seek(T(2)); Shot.Pump(300); var bar = Find<NowBar>(F); var tray = Find<StillTray>(F); var tl = Find<TimelineView>(F); var r = bar.ShotR;
            F.Tab(4); Shot.Pump(100); Ok(r.Width > Dp(60) && tray.Items.Count == 0, "장면 캡처 단추가 글과 함께 보임 " + r); Shot.Take(F, Log.Path + ".before.png"); Click(bar, r.X + r.Width / 2, r.Y + r.Height / 2); Shot.Pump(500); Ok(Kinds() == "v60 i60 v120" && E.ShotOf(E.One) != null && E.Now == T(2), "단추 한 번으로 끼움 " + Kinds()); Ok(tray.Items.Count == 1 && tray.Selected.Count == 1, "모음에도 보임"); Shot.Take(F, Log.Path + ".main.png"); Key(Keys.Control | Keys.Z); Ok(Kinds() == "v180" && tray.Items.Count == 0, "되돌리기 한 번");
            var sw = System.Diagnostics.Stopwatch.StartNew(); F.TestKey(Keys.F); Ok(sw.ElapsedMilliseconds < 700, "F 키 " + sw.ElapsedMilliseconds + "ms"); Shot.Pump(300); tl.Fit(); Shot.Pump(200);
            // 가장자리를 끌어 길이 바꾸기 → 다음에도 그 길이
            var c = E.One; double k = tl.Pps / En.TPS; int cx = tl.CenterX, y = tl.Height / 2; int X(long t) => cx + (int)((t - E.Now) * k); E.Seek(T(3)); Shot.Pump(500); Drag(tl, X(c.End) - Dp(3), y, X(c.End) - Dp(3) - (int)(T(1) * k), y); Ok(Math.Abs(E.P.Main.Clips[1].Dur - T(1)) <= E.P.Frame * 4 && Math.Abs(Prefs.StillSec - 1) < .2, "가장자리를 끌면 " + Prefs.StillSec + "초를 기억"); Prefs.StillSec = 1;
            E.Seek(T(.5)); Key(Keys.Shift | Keys.F); Ok(E.TrackOf(E.One) != E.P.Main && E.One.Dur == T(1), "Shift+F 로 겹치기"); int m0 = E.One.Media; long at0 = E.ShotOf(E.One).At; Key(Keys.Control | Keys.Right); Key(Keys.Control | Keys.Right); Key(Keys.Control | Keys.Left); Ok(E.ShotOf(E.One).At == at0 + E.P.Frame && E.P.Media.Count(q => q.Still != null) == 2, "Ctrl+→ → ← 로 다시 찍기"); Key(Keys.Control | Keys.Z); Ok(E.ShotOf(E.One).At == at0, "한꺼번에 되돌리기");
            E.Seek(T(4)); E.GoToShot(E.ShotOf(E.One)); Ok(E.Now == at0, "찍은 자리로"); Shot.Pump(300); var cell = tray.CellOf(0); int n0 = E.P.Main.Clips.Count; E.Seek(T(1)); Down(tray, cell.X + 9, cell.Y + 9); Up(tray, cell.X + 9, cell.Y + 9); SendMessage(tray.Handle, 0x203, (IntPtr)1, L(cell.X + 9, cell.Y + 9)); Up(tray, cell.X + 9, cell.Y + 9); Shot.Pump(300); Ok(E.P.Main.Clips.Count == n0 + 2 && E.P.Media.Count(q => q.Still != null) == 2, "모음에서 두 번 눌러 넣기 " + Kinds()); Key(Keys.Control | Keys.Z);
            using (var b = E.ShotBitmap(true, out var png)) { var d = MainForm.ClipData(b, png); Ok(d.GetDataPresent(DataFormats.Bitmap) && d.GetData("PNG") is MemoryStream ms && ms.Length == png.Length && b.Width == E.P.W, "복사할 자료 (클립보드는 건드리지 않음)"); }
            for (int i = 0; i < 6; i++) { E.Seek(T(.4 + i * .55)); E.Capture(3, i % 2 == 0); } Shot.Pump(700); Ok(tray.Items.Count == 8, "모음에 여러 장"); E.Select(E.P.Main.Clips.First(q => q.Type == "image").Id); Shot.Pump(300); Shot.Take(F, Log.Path + ".tray.png"); MenuShot(F.StillMenuX(), "menu"); tray.Pick(tray.Items[1].Id); MenuShot(F.TrayMenuX(tray.Selected), "traymenu"); foreach (var o in E.P.Media.Where(q => q.Still != null && !E.Used(q)).ToList()) E.RemoveMedia(new[] { o }); Ok(tray.Items.Count == 2, "쓰지 않는 장면 빼기");
            // 밝은 화면 · 영어 · 좁은 창
            string tmp = Log.Path + ".still.enow"; E.Save(tmp); Look_(false, true); Renew(Edition.Acts, new string[0], Dp(980)); F.OpenFile(tmp); E.Edition = Edition.Acts; Shot.Pump(300); E.Select(E.P.Main.Clips.First(q => q.Type == "image").Id); E.Seek(E.One.Start); Shot.Pump(900); bar = Find<NowBar>(F); Ok(bar.ShotR.Width >= Dp(30), "좁은 창에서도 단추 " + bar.ShotR.Width); Shot.Take(F, Log.Path + ".light-en.png"); MenuShot(F.StillMenuX(), "menu-en"); Look_(true, false);
            Renew(Edition.Cuts, new[] { f[0] }); Ok(Find<NowBar>(F).ShotR.Width > Dp(30), "Cuts 판에도 단추"); Shot.Take(F, Log.Path + ".cuts.png");
        }
    }
    static partial class UiTest
    {
        /// <summary>글로 자르기 창: 받아 적은 글을 미리 넣어 두고 고르기 · 지우기 · 되살리기</summary>
        static void WordsUi(string[] f)
        {
            try { Directory.Delete(Path.Combine(Kit.DataDir, "words"), true); } catch { } Renew(Edition.Edits, new[] { f[0] }); E.Seek(T0(14)); E.CutTail(); E.Seek(0); var tx = "안녕하세요. 오늘은 음 새로 산 카메라로 바다를 찍어 보겠습니다. 날씨가 아주 맑아서 어 파도 소리도 잘 들립니다.".Split(' '); var ws = new System.Collections.Generic.List<Speech.Word>(); double at = .5; foreach (var w in tx) { double d = .22 + w.Length * .09; ws.Add(new Speech.Word { S = w, A = (long)(at * En.TPS), B = (long)((at + d) * En.TPS), First = ws.Count == 0 || ws.Last().S.EndsWith(".") }); at += d + (w.EndsWith(".") ? 1.3 : .08); }
            Key(Keys.F5); var wf = WordForm.Open_; Ok(wf != null && wf.V.Dead, "F5 로 글로 자르기 창"); Shot.Pump(200); Shot.Take(wf, Log.Path + ".words0.png"); E.Remember(ws, 0, E.P.Dur); wf.V.Reload(); Shot.Pump(200); var v = wf.V; Ok(v.Tokens.Count(k => k.Kind == 0) == tx.Length && v.Tokens.Count(k => k.Kind == 1) == 2, "글이 보임 " + v.Tokens.Count); var a = v.RectOf(5); var z = v.RectOf(7); Drag(v, a.X + 4, a.Y + 6, z.X + 6, z.Y + 6); Ok(v.Selected.Count == 3 && E.Now == E.P.Snap(v.Tokens[5].A), "끌어서 고르고 그 자리로 감"); Shot.Take(wf, Log.Path + ".words1.png"); long d0 = E.P.Dur; Down(v, a.X + 4, a.Y + 6); Up(v, a.X + 4, a.Y + 6); SendMessage(v.Handle, 0x100, (IntPtr)(int)Keys.Delete, IntPtr.Zero); Shot.Pump(200); Ok(E.P.Dur < d0 && v.Tokens.Count(k => k.Kind == 2) == 1, "Delete 로 잘라 냄"); v.Find("파도 소리", false); Ok(v.Selected.Count == 2, "글에서 찾기 " + v.Selected.Count); v.Mark(Enumerable.Range(0, v.Tokens.Count).Where(i => v.Tokens[i].Kind == 0 && Ed.IsFiller(v.Tokens[i].S))); Ok(v.Selected.Count == 2, "군말 고르기 " + v.Selected.Count); Shot.Pump(100); Shot.Take(wf, Log.Path + ".words2.png"); int cx = v.Tokens.FindIndex(k => k.Kind == 2); v.Select(cx, cx); SendMessage(v.Handle, 0x100, (IntPtr)(int)Keys.Enter, IntPtr.Zero); Shot.Pump(100); Ok(E.P.Dur == d0 && E.P.Main.Clips.Count == 1, "Enter 로 되살림"); E.Undo(); E.Undo(); Ok(E.P.Dur == d0, "되돌리기"); Key(Keys.F5); Ok(WordForm.Open_ == null, "F5 로 닫기");
            Look_(false, true); Renew(Edition.Edits, new[] { f[0] }); E.Remember(ws, 0, E.P.Dur); Key(Keys.F5); Shot.Pump(300); WordForm.Open_.V.Select(3, 4); Shot.Pump(100); Shot.Take(WordForm.Open_, Log.Path + ".words-en.png"); WordForm.Open_.Close(); Look_(true, false);
        }
    }
    static partial class UiTest
    {
        /// <summary>열리는 대화 상자를 찍고 단추 하나를 누른다 (button = 글, 없으면 닫기)</summary>
        static void Modal(Action open, string shot, string button, Action<Form> fill = null) { using (var tm = new Timer { Interval = 500 }) { int n = 0; tm.Tick += (s, e) => { var d = Application.OpenForms.Cast<Form>().LastOrDefault(q => q != F && q.Visible && q.Modal); if (d == null) return; if (n == 0) { n = 1; try { fill?.Invoke(d); } catch (Exception ex) { Ok(false, shot + ": 예외 " + ex); } finally { n = 2; } return; } if (n == 1) return; tm.Stop(); Shot.Take(d, Log.Path + "." + shot + ".png"); var b = button == null ? null : AllOf<NowKit.UI.TButton>(d).FirstOrDefault(x => x.Text == I18n.T(button)); if (b != null) Click(b, b.Width / 2, b.Height / 2); else d.Close(); }; tm.Start(); open(); } Shot.Pump(300); }
        static void BranchUi(string[] f)
        {
            // 부분만 움직이기 · 멈춘 인물 제목: 대화 상자 → 자리 그리기 → 끼움
            Renew(Edition.Acts, new[] { f[0] }); E.Seek(T0(10)); E.CutTail(); E.Seek(T0(2)); Shot.Pump(300); var pv = Find<Preview>(F); void Draw(double[] q) { var pn = pv.Pen; double k = Math.Min(pv.Width / (double)E.P.W, pv.StageH / (double)E.P.H); int w = (int)(E.P.W * k), h = (int)(E.P.H * k), ox = (pv.Width - w) / 2, oy = (pv.StageH - h) / 2; for (int i = 0; i < q.Length; i += 2) Click(pn, ox + (int)(q[i] * w), oy + (int)(q[i + 1] * h)); Shot.Take(F, Log.Path + ".draw.png"); pn.End(true); Shot.Pump(500); }
            Modal(F.LivingX, "living", "자리 그리기"); Ok(pv.Pen != null, "자리 그리기로 넘어감"); if (pv.Pen != null) Draw(new[] { .3, .4, .7, .4, .7, .9, .3, .9 }); Ok(Kinds() == "v60 s180 v240", "부분만 움직이는 장면을 끼움 " + Kinds()); Shot.Take(F, Log.Path + ".livingmain.png"); En.en_state(E.Player, out var s0); E.Play(); Shot.Pump(4500); E.Pause(); En.en_state(E.Player, out var s1); Ok(s1.Dropped - s0.Dropped < 12, "재생하며 놓친 프레임 " + (s1.Dropped - s0.Dropped)); E.Undo(); E.Seek(T0(2)); Modal(F.HeroX, "hero", "사람 오리기", d => { var ins = AllOf<NowKit.UI.TInput>(d).ToList(); ins[0].Box.Text = "김나무"; ins[1].Box.Text = "영상을 만드는 사람"; }); if (pv.Pen != null) Draw(new[] { .62, .95, .6, .6, .68, .25, .75, .15, .82, .25, .9, .6, .88, .95 }); Ok(Kinds() == "v60 s90 v240", "인물 제목을 끼움 " + Kinds()); E.Seek(T0(4)); Shot.Pump(500); Shot.Take(F, Log.Path + ".heromain.png"); E.Undo();
            // 갈래 창
            Key(Keys.F4); var bf = BranchForm.Open_; Ok(bf != null, "F4 로 갈래 창"); Shot.Pump(200); Shot.Take(bf, Log.Path + ".branch0.png"); var nb = AllOf<NowKit.UI.TButton>(bf).First(); Click(nb, 10, 10); Shot.Pump(400); Ok(E.P.Seqs.Count == 2 && E.P.CurIx == 1, "새 갈래"); E.Seek(T0(3)); E.Split(); E.Seek(T0(4)); E.CutHead(); E.Seek(T0(6)); E.Split(); E.Do("x", () => E.P.Main.Clips[2].Fx.Add(FxCat.Make("sepia"))); E.Seek(T0(1)); E.AddTitle("다른 자막"); E.Seek(T0(7)); Shot.Pump(800); Ok(bf.L.Items.Count == 2, "다른 곳 목록 " + bf.L.Items.Count); bf.Split(true); Shot.Pump(600); Ok(E.ViewSeq > 0, "화면 나눠 견주기"); Shot.Take(bf, Log.Path + ".branch1.png"); Shot.Take(F, Log.Path + ".branchmain.png"); var r = bf.L.Row(1); Click(bf.L, r.X + 20, r.Y + 20); Ok(E.Now == bf.L.Items[1].A0, "누르면 그 자리로"); Key(Keys.Shift | Keys.F4); Ok(E.P.CurIx == 0, "Shift+F4 로 바꿔 보기"); Shot.Pump(400); int n0 = bf.L.Items.Count; r = bf.L.Btn(0); Click(bf.L, r.X + 9, r.Y + 9); Shot.Pump(300); Ok(bf.L.Items.Count == n0 - 1 && E.P.Tracks.Any(t => t.Role == "sub" && t.Clips.Count == 1), "가져오기 (자막)"); Key(Keys.F4); Ok(BranchForm.Open_ == null && E.ViewSeq == 0, "닫으면 나눠 보기도 꺼짐");
            string tmp = Log.Path + ".b.enow"; E.Save(tmp); Look_(false, true); Renew(Edition.Acts, new string[0]); F.OpenFile(tmp); Shot.Pump(300); Key(Keys.F4); Shot.Pump(900); Shot.Take(BranchForm.Open_, Log.Path + ".branch-en.png"); BranchForm.Open_.Close(); Modal(F.LivingX, "living-en", null); Modal(F.HeroX, "hero-en", null); Look_(true, false);
        }
    }
    static partial class UiTest
    {
        static void LabsUi(string[] f)
        {
            void Page(string n) { using (var s = new SettingsForm { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { s.Show(F); s.ShowPage("labs"); Shot.Pump(300); Shot.Take(s, Log.Path + "." + n + ".png"); if (n == "labs") foreach (var k in AllOf<NowKit.UI.TCheck>(s).Where(x => x.Visible)) Click(k, 12, k.Height / 2); s.Close(); } }
            Labs.Follow = Labs.Alike = false; Renew(Edition.Acts, new[] { f[0], f[1] }); E.Seek(T0(5)); E.Split(); E.Select(E.P.Main.Clips[0].Id); int Deep() => F.ClipMenuX(E.One).Items.OfType<ToolStripMenuItem>().Sum(i => 1 + i.DropDownItems.Count); int m0 = Deep(); Page("labs"); Ok(Labs.Follow && Labs.Alike, "LABS 에서 켜기"); E.Select(); E.Select(E.P.Main.Clips[0].Id); Ok(Deep() == m0 + 2, "켠 것만 메뉴에"); E.Do("s", () => E.One.Fx.Add(FxCat.Make("sepia"))); E.Select(E.P.Main.Clips.Skip(1).Select(c => c.Id).ToArray()); MenuShot(F.ClipMenuX(E.P.Main.Clips[1]), "clipmenu"); Key(Keys.Control | Keys.Shift | Keys.D); Ok(E.P.Main.Clips.All(c => c.Fx.Any(x => x.Id == "sepia")), "Ctrl+Shift+D 로 따라 하기"); E.Undo(); Ok(E.P.Main.Clips.Count(c => c.Fx.Count > 0) == 1, "한 번에 되돌리기"); E.Seek(T0(1)); var l = E.Alike((p, i) => true); Ok(l != null, "비슷한 장면 " + l.Count); if (l.Count > 0) using (var af = new AlikeForm(E, F, l) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { af.Show(F); Shot.Pump(900); Shot.Take(af, Log.Path + ".alike.png"); af.Close(); }
            Look_(false, true); Renew(Edition.Edits, new[] { f[0] }); Page("labs-en"); Look_(true, false); Labs.Follow = Labs.Alike = false;
        }
    }
    public sealed partial class MainForm { public ContextMenuStrip ClipMenuX(Clip c) => ClipMenu(c); }
    public sealed partial class MainForm { public void LivingX() => DoLiving(); public void HeroX() => DoHero(); }
    public sealed partial class MainForm { public ContextMenuStrip StillMenuX() => StillMenu(); public ContextMenuStrip TrayMenuX(System.Collections.Generic.List<Media> m) => TrayMenu(m); }
}
