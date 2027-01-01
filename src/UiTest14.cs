// 시험: 1.14 의 기능을 진짜 마우스 · 키로 (움직임 · 제목 틀 · 박자 · 음량 · 가져오기 · 메모 · 화면 속 화면 · 바꾸기 · 채우기 · 글자 · 안전 영역)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    static partial class UiTest
    {
        /// <summary>오른쪽 클릭하고, 뜬 메뉴에서 차례로 고른다</summary>
        static bool RightPick(Control c, int x, int y, params string[] path) => MenuPick(() => { SendMessage(c.Handle, 0x204, (IntPtr)2, L(x, y)); SendMessage(c.Handle, 0x205, IntPtr.Zero, L(x, y)); }, path);
        static bool MenuPick(Action open, params string[] path)
        {
            bool hit = false; string Clean(string s) => s.Replace("●", "").Trim(); using (var tm = new Timer { Interval = 250 }) { tm.Tick += (s, e) => { tm.Stop(); foreach (var w in Drops().ToList()) { ToolStripItemCollection its = w.Items; ToolStripItem it = null; bool ok = true; foreach (var p in path) { it = its.Cast<ToolStripItem>().FirstOrDefault(q => Clean(q.Text) == I18n.T(p) || Clean(q.Text).StartsWith(I18n.T(p))); if (it == null) { ok = false; break; } if (it is ToolStripMenuItem mi && mi.HasDropDownItems) { its = mi.DropDownItems; } } if (!ok) continue; hit = it.Enabled; if (it.Enabled) it.PerformClick(); break; } if (!hit) Log.AppendLine("     메뉴 " + string.Join(" / ", Drops().Select(w => string.Join("|", w.Items.Cast<ToolStripItem>().Take(40).Select(q => q.Text))))); foreach (var w in Drops().ToList()) try { w.Close(); } catch { } }; tm.Start(); open(); for (int i = 0; i < 40 && tm.Enabled; i++) Shot.Pump(30); Shot.Pump(150); } return hit;
        }
        static string ClickWav(string f, double bpm, double sec, double lead) { const int R = 48000; int n = (int)(sec * R); var a = new short[n]; int k = 0; for (double t = lead; t < sec - .1; t += 60 / bpm, k++) { int s = (int)(t * R); double fr = k % 4 == 0 ? 90 : 180, am = k % 4 == 0 ? .85 : .5; for (int i = 0; i < R / 11 && s + i < n; i++) a[s + i] = (short)(32000 * am * Math.Exp(-i / (.018 * R)) * Math.Sin(2 * Math.PI * fr * i / R)); } using (var w = new BinaryWriter(File.Create(f))) { w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(R); w.Write(R * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(n * 2); foreach (var x in a) w.Write(x); } return f; }
        static void New14(string[] f)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(Log.Path)); int D(int v) => NowKit.UI.T.Dpi(v); void Part(string n, Action a) { if (!Hunt_(n)) return; Log.AppendLine("— " + n); Dog(); try { a(); } catch (Exception x) { Ok(false, n + " 예외 " + x.Message + "\r\n" + x.StackTrace); } Hold(); } F.ResetLay(); Clip TitleC() => E.P.Tracks.SelectMany(t => t.Clips).LastOrDefault(c => c.Type == "title");
            FxBrowser Br(int kind) { F.Tab(3); Shot.Pump(150); var b = Find<FxBrowser>(F); b.Kind = kind; Shot.Pump(150); return b; } void Cell(FxBrowser b, string id) { var r = b.CellOf(id); Click(b.ListC, r.X + r.Width / 2, r.Y + r.Height / 2); Shot.Pump(200); }
            Part("pack", () => Pack16(f, dir));
            Part("looks", () =>
            {
                try { File.Delete(Path.Combine(Kit.DataDir, "title-looks.json")); } catch { } OwnLook.All.Clear(); Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Seek(T0(2)); int u0 = E.H.Count; var b = Br(2); Until(() => FxPics.Waiting == 0, 15000); Seen("looks"); Cell(b, "13"); var c = E.One; Ok(c?.Type == "title" && c.Text.Hold && c.Text.L2 > 0 && E.H.Count == u0 + 1, "이름표 틀을 눌러 넣기, 되돌리기 한 번 " + (E.H.Count - u0)); var ins = Find<Inspector>(F); Ok(ins.TabNow == "text" && ins.TextBox_ != null, "오른쪽에 글자 탭"); E.Seek(c.Start + T0(2)); Seen("name");
                Type(ins.TextBox_, "박바다\r바다 사진가"); Ok(E.One.Text.Text == "박바다\n바다 사진가", "글 고치기 " + E.One.Text.Text.Replace("\n", "/")); long id = c.Id; tl.Focus(); Click(b.ListC, 5, 2); E.Select(id); Shot.Pump(100); Modal(() => Cell(b, "keep"), "keep", "확인", d => { var t = AllOf<TextBox>(d).First(); Type(t, "우리 채널 이름표"); }); Ok(OwnLook.All.Count == 1 && OwnLook.All[0].Name == "우리 채널 이름표", "내 틀로 저장 " + OwnLook.All.Count); Until(() => FxPics.Waiting == 0, 8000); Seen("own");
                E.New(); F.AddOnStart(new[] { f[0] }); Shot.Pump(300); E.Seek(T0(1)); Cell(b, OwnLook.All[0].Id); Ok(E.One?.Text.Text == "박바다\n바다 사진가" && E.One.Start == T0(1), "다른 프로젝트에서 내 틀 넣기"); E.Seek(T0(7)); E.AddTitle("그냥 자막"); id = E.One.Id; var r = b.CellOf("8"); Ok(RightPick(b.ListC, r.X + 20, r.Y + 20, "고른 제목에 이 모양 입히기") && E.P.Find(id, out _).Text.Box != 0 && E.P.Find(id, out _).Text.Text == "그냥 자막", "오른쪽 클릭으로 모양만 입히기"); E.Undo(); Ok(E.P.Find(id, out _).Text.Box == 0, "되돌리기");
                r = b.CellOf(OwnLook.All[0].Id); Modal(() => RightPick(b.ListC, r.X + 20, r.Y + 20, "틀 지우기"), "dellook", "지우기"); Ok(OwnLook.All.Count == 0, "내 틀 지우기"); E.Seek(T0(12)); E.AddTitle("새 자막"); Ok(!E.One.Text.Fancy, "틀을 쓴 뒤에도 보통 자막은 보통 모양");
            });
            if (Hunt_("hero") && Environment.GetEnvironmentVariable("ONLY") == "hero") Part("hero", () =>   // 설명서 그림
            {
                Renew(Edition.Edits, f); var b = Br(2); Until(() => FxPics.Waiting == 0, 15000); foreach (var (at, k, s) in new[] { (1.0, 7, "바다까지 하루\n걷고 쉬고 다시 걷기"), (6.0, 12, "이도윤\n걷기 모임 길잡이"), (9.5, 18, "잠시 뒤, 노을 이야기가 이어집니다") }) { E.Seek(T0(at)); E.AddTemplate(k); E.Do("t", () => E.One.Text.Text = s); E.SetMove(false, 1); } E.Seek(T0(3)); E.Select(E.SubTrack.Clips[0].Id); Find<Inspector>(F).Show_("text"); Shot.Pump(6000); Seen("hero");
            });
            Part("motion", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Seek(T0(4)); Real(tl, Keys.S); ClickClip(tl, E.P.Main.Clips[1]); var b = Br(4); Seen("moves"); var it = b.ListC; var r = b.CellOf("5"); bool pl = false; Action see = () => pl |= E.Playing; E.NowChanged += see; Click(it, r.X + 20, r.Y + 20); Shot.Pump(300); E.NowChanged -= see; var c = E.P.Main.Clips[1]; Ok(c.MIn == 5 && c.MInD > 0 && pl, "나타나는 움직임을 누르면 바로 한 번 보여 줌"); Until(() => !E.Playing, 4000); Ok(!E.Playing, "보여 준 뒤 멈춤"); var ins = Find<Inspector>(F); Ok(ins.TabNow == "pic", "화면 탭"); var cb = AllOf<TCombo>(ins).Where(x => x.Items.Count == Ed.MovesOut.Length).ToList(); Ok(cb.Count == 2, "오른쪽 카드의 고르기 둘"); if (cb.Count == 2) { for (int i = 0; i < 9; i++) SendMessage(cb[1].Handle, 0x100, (IntPtr)(int)Keys.Down, (IntPtr)1); Shot.Pump(300); Ok(E.P.Main.Clips[1].MOut == 9, "사라지는 움직임을 키로 " + E.P.Main.Clips[1].MOut); }
                Seen("motioncard"); E.Seek(T0(6)); Real(tl, Keys.S); Ok(E.P.Main.Clips.Count == 3 && E.P.Main.Clips[1].MOut == 0 && E.P.Main.Clips[2].MIn == 0 && E.P.Main.Clips[2].MOut == 9, "나누면 앞뒤에만 남음"); string p = Path.Combine(dir, "m14.enow"); E.Save(p); E.Open(p); Ok(E.P.Main.Clips[1].MIn == 5, "저장하고 다시 열기");
            });
            Part("beat", () =>
            {
                string w = ClickWav(Path.Combine(dir, "beat120.wav"), 120, 20, .37); Renew(Edition.Edits, new[] { f[0], f[1], w }); var tl = Find<TimelineView>(F); Ok(E.P.Tracks.Any(t => !t.Video && t.Clips.Count == 1), "음악이 소리 트랙에"); long au = E.P.Tracks.First(t => !t.Video).Clips[0].Start; int u = E.H.Count; Modal(() => Real(tl, Keys.Control | Keys.Alt | Keys.B), "beat", "맞추기"); double lead = au / (double)En.TPS + .37; bool Near(double t) => Math.Abs(((t - lead) / .5) - Math.Round((t - lead) / .5)) < .1; var ends = E.P.Main.Clips.Take(E.P.Main.Clips.Count - 1).Select(c => c.End / (double)En.TPS).ToList(); Ok(E.H.Count == u + 1 && ends.All(Near), "Ctrl+Alt+B: 이음매가 박자에 " + string.Join(" ", ends.Select(x => x.ToString("0.00")))); Seen("beatdone"); Real(tl, Keys.Control | Keys.Z); Ok(E.P.Main.Clips[0].Dur > T0(10), "되돌리기");
            });
            Part("loud", () =>
            {
                Renew(Edition.Edits, new[] { f[0], f[1] }); var tl = Find<TimelineView>(F); E.Do("t", () => E.P.Main.Clips[1].Vol.V = .1); Real(tl, Keys.Control | Keys.A); Modal(() => MenuPick(() => F.ToolsMenuX().Show(F, 10, 40), "소리", "고른 클립 음량을 목표에 맞추기 (LUFS)…"), "loud", "확인"); Shot.Pump(600); double a = E.LufsOf(E.P.Main.Clips[0], out _), b = E.LufsOf(E.P.Main.Clips[1], out _); Ok(Math.Abs(a - b) < 1, "두 클립의 음량이 비슷해짐 " + a.ToString("0.0") + " " + b.ToString("0.0"));
            });
            Part("take", () =>
            {
                string p = Path.Combine(dir, "from.enow"); Renew(Edition.Edits, new[] { f[1] }); E.Seek(T0(2)); E.Split(); E.AddTitle("가져온 제목"); E.Save(p); Renew(Edition.Cuts, new[] { f[0] }); int n = E.P.Main.Clips.Count; Modal(() => F.TakeDlg(p), "take", "가져오기"); Ok(E.P.Main.Clips.Count == n + 2 && TitleC()?.Text.Text == "가져온 제목" && E.Edition == Edition.Edits, "클립을 풀어서 잇고 판도 바뀜 " + E.P.Main.Clips.Count + " " + E.Edition); Seen("taken"); E.Undo(); Ok(E.P.Main.Clips.Count == n, "되돌리기 한 번"); Modal(() => F.TakeDlg(p), "take2", "가져오기", d => { var cb = AllOf<TCombo>(d).First(); SendMessage(cb.Handle, 0x100, (IntPtr)(int)Keys.Down, (IntPtr)1); }); Ok(E.P.Main.Clips.Last().Type == "seq", "묶음 하나로");
            });
            Part("notes", () =>
            {
                Renew(Edition.Cuts, new[] { f[0] }); var tl = Find<TimelineView>(F); E.Seek(T0(5)); Real(tl, Keys.S); ClickClip(tl, E.P.Main.Clips[1]); Modal(() => Real(tl, Keys.Alt | Keys.M), "note", "확인", d => Type(AllOf<TextBox>(d).First(), "여기 음악 낮추기")); Ok(E.P.Main.Clips[1].Note == "여기 음악 낮추기", "Alt+M 으로 메모"); var pt = tl.ClipAt(E.P.Main.Clips[1]); Ok(RightPick(tl, pt.X, pt.Y, "색 · 메모", "주황") && E.P.Main.Clips[1].Tint == 3, "오른쪽 클릭으로 색"); Seen("note"); Ok(E.WhyNotLossless() == null, "메모와 색이 있어도 빠르게 자르기 됨"); Modal(() => MenuPick(() => F.ToolsMenuX().Show(F, 10, 40), "메모 목록…"), "notes", "확인"); Ok(E.One == E.P.Main.Clips[1], "목록에서 그 클립으로");
            });
            Part("pip", () =>
            {
                Renew(Edition.Acts, new[] { f[0], f[1] }); var tl = Find<TimelineView>(F); E.Seek(T0(19)); Shot.Pump(100); ClickClip(tl, E.P.Main.Clips[0]); ClickClip(tl, E.P.Main.Clips[1], Keys.Control); var pt = tl.ClipAt(E.P.Main.Clips[1]); Ok(RightPick(tl, pt.X, pt.Y, "화면 속 화면", "오른쪽 아래 작게"), "메뉴"); var o = E.P.Tracks.Where(t => t.Video && t != E.P.Main).SelectMany(t => t.Clips).FirstOrDefault(); Ok(o != null && o.Start == E.P.Main.Clips[0].Start && o.X.V > .2 && o.Y.V > .2, "위 트랙에 작게 얹힘"); E.Seek(T0(1)); Seen("pip"); Ok(MenuPick(() => F.ToolsMenuX().Show(F, 10, 40), "화면 속 화면", "동그라미 (왼쪽 아래)") && E.One.Mask?.Type == 2 && E.One.X.V < 0, "위 클립 하나만 골라 동그라미로"); Seen("pipring");
                Renew(Edition.Edits, new[] { f[0], f[1] }); tl = Find<TimelineView>(F); string s0 = Seq(); E.Seek(T0(19)); Shot.Pump(100); ClickClip(tl, E.P.Main.Clips[0]); ClickClip(tl, E.P.Main.Clips[1], Keys.Control); pt = tl.ClipAt(E.P.Main.Clips[1]); long d0 = E.P.Dur; Ok(RightPick(tl, pt.X, pt.Y, "두 클립 서로 자리 바꾸기") && Seq() != s0 && E.P.Dur == d0, "서로 자리 바꾸기 " + s0 + " → " + Seq());
            });
            Part("fill", () =>
            {
                Renew(Edition.Edits, new[] { f[0], f[1] }); var tl = Find<TimelineView>(F); long d0 = E.P.Dur; E.Seek(T0(3)); Real(tl, Keys.I); E.Seek(T0(7)); Real(tl, Keys.O); F.Tab(0); var ml = Find<MediaList>(F); ml.Refill(); Shot.Pump(200); var r = ml.CellOf(1); Ok(RightPick(ml, r.X + 20, r.Y + 20, "표시한 구간에 빠르기 맞춰 채우기"), "미디어 오른쪽 클릭"); var c = E.One; Ok(c != null && c.Start == T0(3) && c.Dur == T0(4) && Math.Abs(c.SrcLen - E.P.MediaOf(c).Dur) < E.P.Frame * 4 && E.P.Dur == d0, "표시한 4초를 꼭 채움 " + c?.Speed.ToString("0.00"));
            });
            Part("findtext", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); var tl = Find<TimelineView>(F); foreach (var z in new[] { "봄이 왔다", "봄 바람 그리고 봄 비", "여름" }) { E.AddTitle(z); E.Seek(E.One.End + E.P.Frame * 3); } Real(tl, Keys.Control | Keys.H); var w = FindTextForm.Open_; Ok(w != null, "Ctrl+H 로 창"); Type(w.Find_.Box, "봄"); Ok(w.Hits.Count == 3, "찾은 곳 " + w.Hits.Count); Type(w.By_.Box, "가을"); Shot.Take(w, Log.Path + ".find.png"); int u = E.H.Count; Real(w.Find_.Box, Keys.Enter); Ok(E.One?.Text.Text == "봄이 왔다", "Enter 로 그 글에 감"); var one = AllOf<TButton>(w).First(x => x.Text == I18n.T("바꾸기")); Click(one, 10, 10); Ok(E.H.Count == u + 1 && E.P.Tracks.SelectMany(t => t.Clips).Any(c => c.Text?.Text == "가을이 왔다") && w.Hits.Count == 2, "하나 바꾸고 다음으로 " + w.Hits.Count); Click(AllOf<TButton>(w).First(x => x.Text == I18n.T("모두 바꾸기")), 10, 10); Ok(E.H.Count == u + 2 && E.P.Tracks.SelectMany(t => t.Clips).Any(c => c.Text?.Text == "가을 바람 그리고 가을 비"), "모두 바꾸기는 되돌리기 한 번"); Real(w.Find_.Box, Keys.Escape); Ok(FindTextForm.Open_ == null, "Esc 로 닫기");
            });
            Part("safe", () =>
            {
                Renew(Edition.Edits, new[] { f[0] }); E.Reframe(1080, 1920); E.Seek(T0(2)); Shot.Pump(300); var pv = Find<Preview>(F); { Ok(MenuPick(() => pv.MenuAt(new Point(5, 5)).Show(F, 300, 200), "안전 영역", "유튜브 쇼츠"), "미리보기 메뉴에서"); Shot.Pump(500); Seen("safe"); Ok(E.SafeMode == 1, "켜짐"); } var x = new ExportOpt { Out = Path.Combine(dir, "safe14.mp4"), Encoder = "sw", ACodec = "none", End = E.P.Snap(T0(1)) }; Ok(x.Run(E, (p, i) => true, out _) == 0, "내보내기"); MenuPick(() => F.ToolsMenuX().Show(F, 10, 40), "안전 영역 (미리보기에만)", "없음"); Ok(E.SafeMode == 0, "도구 메뉴에서 끔");
            });
            Part("english", () =>
            {
                I18n.Init("en"); try { foreach (float k in new[] { 1f, 1.5f }) { RenewAt(Edition.Edits, new[] { f[0] }, new Size(k > 1 ? 1920 : 1320, k > 1 ? 1032 : 880), k); E.Seek(T0(2)); var b = Br(2); Until(() => FxPics.Waiting == 0, 15000); Cell(b, "7"); E.Seek(E.One.Start + T0(1)); Ok(Check("en") == "", "영어 " + k + Check("en")); Seen("en" + (int)(k * 100)); b.Kind = 4; Seen("en-moves" + (int)(k * 100)); } Kit.Set("theme", "light"); Kit.ApplyTheme(); F.RebuildHere(); Shot.Pump(300); Br(2); Seen("en-light"); } finally { Kit.Set("theme", "dark"); Kit.ApplyTheme(); I18n.Init("ko"); NowKit.UI.T.UiScale = 1; Kit.ApplyTheme(); Renew(Edition.Edits, new[] { f[0] }); }
            });
        }
    }
}
