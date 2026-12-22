// 화면 조작 시험: 내레이션 · 녹화. 사용자의 화면 · 카메라 · 마이크는 켜지 않고, 파일과 쓰이지 않는 가상 스피커로 대신한다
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
        static bool Until(Func<bool> f, int ms) { var e = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < e) { if (f()) return true; Shot.Pump(30); } return f(); }
        static void Recs(string[] f)
        {
            Rec.TestCam = f[0]; Rec.TestOut = "Steam Streaming Speakers"; Rec.Folder = Path.GetDirectoryName(Path.GetFullPath(Log.Path)) + "\\rec"; Directory.CreateDirectory(Rec.Folder + ""); Rec.Folder = Path.GetDirectoryName(Path.GetFullPath(Log.Path)) + "\\rec"; Kit.Set("rec.count", false); Kit.Set("rec.lag", 0.0); Kit.Set("rec.gain", 0.0); Kit.Set("rec.mute", false);
            long T(double s) => E.P.Snap((long)(s * En.TPS)); E.Pause(); E.New(); E.Edition = Edition.Edits; Prefs.Edition = Edition.Edits; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(400); F.AddOnStart(new[] { f[0] }); Shot.Pump(400); Rec.Devices(out var mi, out var ou, out var ca); Ok(mi.Count == 1 && ca.Count == 1, "시험 장치만 보임"); if (ou.Count == 0) { Log.AppendLine("건너뜀: 가상 스피커 없음"); return; }
            // 내레이션: 재생음을 가상 스피커로 내보내고 그것을 '마이크' 로 녹음 → 원본과 같은 자리에 놓여야 한다
            Prefs.OutDev = ou[0].Id; Prefs.Volume = 1; E.ApplyPlayer(); E.Seek(T(3)); Shot.Pump(200); Key(Keys.F7); Ok(Until(() => NarrForm.Open_ != null, 1000), "F7 로 내레이션 창"); var n = NarrForm.Open_; Shot.Pump(500); n.Toggle(); Ok(n.Recording && E.Playing, "녹음하며 재생"); Shot.Pump(1500); Shot.Take(n, Log.Path + ".narr.png"); Shot.Pump(1600); n.Toggle(); Shot.Pump(300);
            var tr = E.P.Tracks.FirstOrDefault(t => t.Name == "내레이션"); Ok(tr != null && tr.Clips.Count == 1 && !E.Playing, "내레이션 트랙"); if (tr != null) { var c = tr.Clips[0]; Ok(c.Start == T(3) && Math.Abs(c.Dur / (double)En.TPS - 3.1) < .5, "지금 선 자리에 " + (c.Start / (double)En.TPS).ToString("0.00") + "초부터 " + (c.Dur / (double)En.TPS).ToString("0.00") + "초"); Log.AppendLine("NARR " + E.P.MediaOf(c).Path + "\t" + (c.Start - c.In) / (double)En.TPS); }
            // 재생을 멈추면 녹음도 끝난다
            E.Seek(T(8)); n.Toggle(); Shot.Pump(1500); E.Pause(); Ok(Until(() => !n.Recording, 1000), "재생을 멈추면 녹음도 끝"); Shot.Pump(300); Ok(E.P.Tracks.First(t => t.Name == "내레이션").Clips.Count == 2, "같은 트랙에 이어 놓기"); E.Undo(); Ok(E.P.Tracks.First(t => t.Name == "내레이션").Clips.Count == 1, "되돌리기"); Shot.Pump(3400); Ok(n.Status.Contains("소리가 들어오지 않습니다"), "마이크가 조용하면 알림"); n.Close(); Shot.Pump(200); Ok(NarrForm.Open_ == null, "창 닫기"); Prefs.Volume = 0; Prefs.OutDev = ""; E.ApplyPlayer();
            // 화면 + 웹캠 + 마이크 녹화
            E.New(); Shot.Pump(200); Key(Keys.Shift | Keys.F7); Ok(Until(() => RecForm.Open_ != null, 1000), "Shift+F7 로 녹화 창"); var r = RecForm.Open_; Shot.Pump(700); Ok(r.Cam_ == null && r.Mic_ == null, "웹캠과 마이크는 켤 때까지 꺼져 있음"); r.Tick_("cam", true); r.Tick_("mic", true); Ok(Until(() => r.Cam_ != null && r.Cam_.Now.W == 1280 && r.Screen_.Now.W == 1280, 4000), "미리보기"); Shot.Pump(300); Shot.Take(r, Log.Path + ".rec.png"); r.Toggle(); Ok(r.Recording && r.Bar != null, "녹화 시작"); Shot.Pump(1200); Shot.Take(r.Bar, Log.Path + ".bar.png"); r.PauseIt(); double s0 = r.Screen_.Now.Secs; Shot.Pump(700); Ok(Math.Abs(r.Screen_.Now.Secs - s0) < .05, "잠깐 멈춤"); r.PauseIt(); Shot.Pump(900); r.Toggle(); Shot.Pump(600);
            Ok(!r.Recording && r.Bar == null, "녹화 끝"); var mc = E.P.Main.Clips; var ov = E.P.Tracks.Where(t => t != E.P.Main && t.Video).SelectMany(t => t.Clips).ToList(); var au = E.P.Tracks.Where(t => !t.Video).SelectMany(t => t.Clips).ToList(); Ok(mc.Count == 1 && ov.Count == 1 && au.Count == 1, $"화면 · 웹캠 · 마이크가 나란히 {mc.Count} {ov.Count} {au.Count}"); if (mc.Count == 1 && ov.Count == 1 && au.Count == 1) { Ok(ov[0].Start == mc[0].Start && au[0].Start == mc[0].Start && Math.Abs(ov[0].Dur - mc[0].Dur) < En.TPS / 10 && Math.Abs(au[0].Dur - mc[0].Dur) < En.TPS / 10, "길이가 같음 " + string.Join(" ", new[] { mc[0], ov[0], au[0] }.Select(c => (c.Dur / (double)En.TPS).ToString("0.00")))); Ok(ov[0].Scale.V < .3 && ov[0].X.V > .3, "웹캠은 오른쪽 아래 작게"); } Ok(E.P.W == 1280 && E.P.H == 720, "프로젝트 크기는 화면에 맞춤 " + E.P.W + "×" + E.P.H); Shot.Pump(600); Shot.Take(F, Log.Path + ".after.png"); E.Undo(); Ok(E.P.Main.Clips.Count == 0, "한 번에 되돌리기"); r.Tick_("cam", false); r.Tick_("mic", false); Shot.Pump(500); Rec.TestHide = true; r.Toggle(); Shot.Pump(300); Ok(!r.Visible && F.WindowState == FormWindowState.Minimized && r.Bar.Visible, "녹화하는 동안 숨음"); Shot.Pump(900); r.Toggle(); Shot.Pump(500); Rec.TestHide = false; Ok(r.Visible && F.WindowState == FormWindowState.Normal && E.P.Main.Clips.Count == 1 && E.P.Tracks.Count(t => t.Clips.Count > 0) == 1, "끝나면 창이 돌아오고 화면만 들어감");
            Rectangle? got = null; bool cb = false; RegionPick.Pick(x => { got = x; cb = true; }); Shot.Pump(200); var ov2 = Application.OpenForms.OfType<RegionPick>().First(); var sb = ov2.Bounds; Drag(ov2, 100, 120, 420, 300); Shot.Pump(200); Ok(cb && got == new Rectangle(sb.X + 100, sb.Y + 120, 320, 180) && !Application.OpenForms.OfType<RegionPick>().Any(), "네모로 고르기 " + got); cb = false; RegionPick.Pick(x => { got = x; cb = true; }); Shot.Pump(100); ov2 = Application.OpenForms.OfType<RegionPick>().First(); Drag(ov2, 10, 10, 30, 30); Ok(!cb, "너무 작은 네모는 받지 않음"); typeof(Control).GetMethod("OnMouseDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ov2, new object[] { new MouseEventArgs(MouseButtons.Right, 1, 5, 5, 0) }); Ok(cb && got == null, "오른쪽 클릭으로 그만두기"); r.Close(); Shot.Pump(200); Ok(RecForm.Open_ == null, "녹화 창 닫기");
        }
    }
}
