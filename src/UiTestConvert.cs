// 화면 조작 시험: 변환 창, 대기열, 끝난 뒤 바꿔 끼우기, 원본으로
using System;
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
        /// <summary>대기열이 끝나고 바꿔 끼울 때까지</summary>
        static void WaitQ(int sec = 60) { for (int i = 0; i < sec * 10 && Queue.Running; i++) Shot.Pump(100); Shot.Pump(400); }
        static void ConvertUi_(string[] f)
        {
            string F_(string s) => f.First(x => Path.GetFileName(x) == s); string dir = Path.GetDirectoryName(Log.Path), o = Path.Combine(dir, "cv"); if (Directory.Exists(o)) Directory.Delete(o, true); Directory.CreateDirectory(o); foreach (var k in new[] { "fit", "how", "q", "fast", "match", "size", "fps", "w", "h", "f" }) Kit.Set("cv." + k, null); Kit.Set("cv.up", 0); Kit.Set("cv.how", 1); Kit.Set("cv.vfr", 0); Kit.Set("cv.dir", o); Kit.Set("encoder", "sw"); Prefs.Match = 3; TCombo Cb(Form d, string item) => AllOf<TCombo>(d).First(c => c.Items.Cast<object>().Any(i => (string)i == I18n.T(item))); void Put(Form d, string item) { var c = Cb(d, item); c.SelectedIndex = c.Items.Cast<object>().ToList().FindIndex(i => (string)i == I18n.T(item)); Shot.Pump(60); }
            Renew(Edition.Acts, new[] { F_("s60.mp4") }); E.Do("p", () => { E.P.W = 1280; E.P.H = 720; E.SetRate(30, 1); }); E.Seek(T0(2)); E.Split(); E.Seek(T0(4)); E.Split(); F.AddOnStart(new[] { F_("tall.mp4") }); Shot.Pump(400); var c0 = E.P.Main.Clips[1]; E.Do("k", () => { c0.Opacity.Set(0, 1, 0); c0.Opacity.K = new System.Collections.Generic.List<Kf> { new Kf { T = 0, V = .2 }, new Kf { T = T0(1), V = 1 } }; }); string s0 = Seq(); int u0 = E.H.Count; var m0 = E.P.MediaOf(c0);
            // 미디어 목록에서 프로젝트에 맞추기
            Modal(() => F.ConvertDlg(new[] { m0 }, null, true), "match", I18n.T("변환 시작"), d => { var q = (ConvertForm)d; Ok(q.Plans.Count == 1 && q.Plans[0].Into == "1280×720 · 30 fps" && q.GoBtn.Enabled && q.Sum.Contains("320×180 · 60 fps"), "프로젝트에 맞추기 " + q.Sum.Replace("\n", " ")); }); Ok(Queue.Items.Count > 0 && Conv.Of(m0) != null, "대기열에 들어감"); Shot.Pump(300); Seen("busy"); WaitQ(); c0 = E.P.Main.Clips[1]; var m1 = E.P.MediaOf(c0); Ok(m1.Cv != null && m1.W == 1280 && m1.Fn == 30 && Seq().Replace("3@", "1@") == s0 && E.H.Count == u0 + 1 && c0.Opacity.K.Count == 2, "끝나면 바꿔 끼움 (되돌리기 한 번) " + Seq()); Ok(E.P.Main.Clips[3].Media == 2 && File.Exists(m0.Path), "다른 영상과 원본 파일은 그대로"); E.Select(c0.Id); E.Seek(c0.Start + E.P.Frame * 3); Find<Inspector>(F).Show_("pic"); Seen("after"); Ok(AllOf<TButton>(F).Any(b => b.Text == I18n.T("원본으로")), "원본으로 단추");
            F.ToOriginal(E.P.Main.Clips.Take(3).ToList()); Ok(Seq() == s0, "원본으로 " + Seq()); Key(Keys.Control | Keys.Z); Key(Keys.Control | Keys.Z); Ok(Seq() == s0 && E.P.Media.All(m => m.Cv == null), "되돌리기로도 원본");
            // 고른 클립 하나만, 다른 비율, 직접 고르기
            var t1 = E.P.Main.Clips[3]; E.Select(t1.Id); Modal(() => F.ConvertDlg(new[] { E.P.MediaOf(t1) }, new[] { t1 }, false), "own", I18n.T("변환 시작"), d => { var q = (ConvertForm)d; Put(d, "정사각형 1080×1080"); Put(d, "채우고 자르기"); Put(d, "120 fps"); Put(d, "움직임 보간 (CPU)"); q.S.PY = -1; q.Up(); for (int i = 0; i < 150 && !q.Est.Contains(I18n.En ? "this computer" : "이 컴퓨터에서"); i++) Shot.Pump(100); Ok(q.Est.Contains("이 컴퓨터에서"), "걸릴 시간: " + q.Est); Ok(q.Plans[0].W == 1080 && q.Plans[0].H == 1080 && q.Plans[0].How == 3, "직접 고르기 " + q.Plans[0].Into); }); WaitQ(120); t1 = E.P.Main.Clips[3]; Ok(E.P.MediaOf(t1).Cv?.Length == 6 && E.P.MediaOf(t1).W == 1080 && E.P.MediaOf(t1).Fn == 120, "세로 영상을 정사각형으로 " + E.SpecOf(E.P.MediaOf(t1)));
            // 바꿀 것이 없음 · 직접 적기 · 취소
            Modal(() => F.ConvertDlg(new[] { m0 }, null, false), "none", null, d => { var q = (ConvertForm)d; Put(d, "원본 그대로"); foreach (var c in AllOf<TCombo>(d).Where(c => c.Items.Cast<object>().Any(i => (string)i == "60 fps"))) c.SelectedIndex = 0; Shot.Pump(60); var sg = AllOf<TSegment>(d).First(); sg.SelectedIndex = 0; Shot.Pump(60); int l0 = AllOf<Label>(d).Count(x => x.Visible && x.Text == I18n.T("프레임 속도")); sg.SelectedIndex = 1; Shot.Pump(60); Ok(l0 == 0 && AllOf<Label>(d).Count(x => x.Visible && x.Text == I18n.T("프레임 속도")) == 1, "줄을 감췄다 다시 보이면 이름도 함께"); Ok(!q.GoBtn.Enabled && q.Plans[0].None, "바꿀 것이 없음 " + q.Sum.Replace("\n", " ")); }); int qn = Queue.Items.Count; Ok(!Queue.Running, "취소하면 아무 일도 없음");
            F.RunConvert(new System.Collections.Generic.List<ConvPlan> { ConvPlan.Make(m0, new ConvSpec { W = 3840, H = 2160, Fn = 120, How = 3, Encoder = "sw" }) }, null, o, true); for (int i = 0; i < 50 && Conv.Of(m0)?.State != 1; i++) Shot.Pump(50); Shot.Pump(1500); var it = Conv.Of(m0); if (it != null) Queue.Stop(it); var sw = System.Diagnostics.Stopwatch.StartNew(); WaitQ(30); Ok(it != null && it.State == 4 && !File.Exists(it.Out) && !Directory.GetFiles(o).Any(x => x.Contains("enpart")) && E.P.MediaOf(E.P.Main.Clips[0]).Id == m0.Id, "멈추면 파일도 조각도 남지 않음 " + sw.ElapsedMilliseconds + "ms");
            // 묻는 창에서 · 끝나기 전에 프로젝트를 닫음 · 파일 변환
            Modal(() => F.MatchClipX(E.P.Main.Clips[0]), "ask", null); F.RunConvert(new System.Collections.Generic.List<ConvPlan> { ConvPlan.Make(m0, new ConvSpec { Fn = 24, Encoder = "sw" }) }, null, o, true); E.New(); WaitQ(); Ok(E.P.Media.Count == 0 && Directory.GetFiles(o).Any(x => x.Contains("24fps")), "도중에 다른 프로젝트를 열면 파일만 남기고 바꾸지 않음"); Modal(F.ConvertFiles, "files", null, d => { var q = (ConvertForm)d; q.AddFiles(new[] { F_("s60.mp4"), F_("s24.mp4"), F_("small.mp4") }); Shot.Pump(100); Ok(q.Plans.Count == 3, "파일 변환: 프로젝트 없이 " + q.Plans.Count); });
            Look_(false, true); Renew(Edition.Edits, new[] { F_("s60.mp4") }); Modal(() => F.ConvertDlg(E.P.Media, null, false), "en", null, d => { Put(d, "세로 1080×1920"); Put(d, "채우고 자르기"); Put(d, "29.97 fps"); Put(d, "빠르기 바꾸기"); }); T.UiScale = 1.5f; Kit.ApplyTheme(); Renew(Edition.Edits, new[] { F_("s60.mp4") }); Modal(() => F.ConvertDlg(E.P.Media, E.P.Main.Clips, false), "en150", null, d => { Put(d, "직접 적기"); foreach (var c in AllOf<TCombo>(d).Where(c => c.Items.Cast<object>().Any(i => (string)i == "60 fps"))) c.SelectedIndex = c.Items.Count - 1; }); T.UiScale = 1; Look_(true, false); Prefs.Match = 0; Kit.Set("cv.dir", null); E.Fresh.Clear();
        }
    }
}
