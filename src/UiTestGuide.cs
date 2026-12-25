// 화면 조작 시험: 처음 안내 — 샘플 만들기, 따라 하기 전체, 멈추고 잇기, 샘플 남기기, 팁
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
        static void GuideUi()
        {
            string sd = Sample.Dir; if (Directory.Exists(sd)) foreach (var x in Directory.GetFiles(sd)) File.Delete(x); Kit.Set("guide.at", null); Kit.Set("tips", null); Kit.Set("tips.seen", null); Prefs.Volume = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); bool mk = Sample.Make((p, i) => true, out string er); Ok(mk && Sample.Have, "샘플 만들기 " + sw.Elapsed.TotalSeconds.ToString("0.0") + "초, " + (Directory.GetFiles(sd).Sum(x => new FileInfo(x).Length) >> 10) + " KB " + er); Ok(Directory.GetFiles(sd).Length == 5, "만들다 남은 파일 없음 " + Directory.GetFiles(sd).Length); foreach (int i in new[] { 0, 1, 2, 3 }) { var m = Media.Probe(Sample.Of(i)); Ok(m != null && m.Audio > 0 && Math.Abs(m.Dur / (double)En.TPS - (i < 3 ? 7 : 20.5)) < .3, Sample.Files[i] + " " + m?.Info()); }
            // 따라 하기: 판마다 처음부터 끝까지 직접 해 본다
            foreach (var ed in new[] { Edition.Edits, Edition.Cuts })
            {
                Renew(ed, new string[0]); Ok(F.OpenGuest(2), "따라 하기 열기 " + ed); Shot.Pump(500); var tl = Find<TimelineView>(F); var co = F.CoachC; var bar = Find<NowBar>(F); Ok(co.Visible && Guide.On && E.P.Main.Clips.Count == 3 && F.Boxes[2].Height > co.Height + 150, "안내 띠가 보이고 미리보기가 남음 " + co.Height); int n = Guide.Steps(E).Count; Ok(n == (ed == Edition.Cuts ? 6 : 9), "단계 " + n); var seen = new List<string>(); for (int guard = 0; guard < 12 && Guide.On && !Guide.Ended; guard++)
                {
                    var s = Guide.Now; seen.Add(s.Id); int at = Guide.At; Ok(!Guide.Good && co.BodyNow.Length > 10 && !co.BodyNow.Contains("{"), "  " + (at + 1) + ". " + co.TitleNow + " — " + co.BodyNow); if (ed == Edition.Edits && (s.Id == "split" || s.Id == "zoom" || s.Id == "title")) Seen("step-" + s.Id); double k = tl.Pps / En.TPS;
                    switch (s.Id)
                    {
                        case "play": Click(bar, tl.CenterX, bar.Height / 2); Shot.Pump(300); break; case "now": Drag(tl, tl.CenterX + 200, 18, tl.CenterX + 60, 18); break; case "split": Click(tl, tl.CenterX, 14); break; case "del": E.Select(E.P.Main.Clips[1].Id); Key(Keys.Delete); break; case "order": E.Select(E.P.Main.Clips[0].Id); Key(Keys.Alt | Keys.Right); break;
                        case "zoom": { var pv = Find<Preview>(F); var b = pv.CurBox; var c = b.At(.5, .5); Drag(pv.StageC, (int)c.X - 2, (int)c.Y - 2, (int)c.X - 80, (int)c.Y - 45); break; } case "still": Click(bar, bar.ShotR.X + 12, bar.ShotR.Y + 12); break; case "title": F.Tab(3); Find<FxBrowser>(F).Kind = 2; Shot.Pump(100); Find<FxBrowser>(F).ClickId("0"); break; case "export": Modal(F.ExportDlg, "guide-export", null); break;
                    }
                    for (int i = 0; i < 100 && Guide.At == at && !Guide.Ended; i++) Shot.Pump(100); Ok(Guide.At == at + 1 || Guide.Ended, "     했더니 다음으로 " + s.Id);
                }
                Ok(Guide.Ended && seen.Count == n, "끝까지 " + string.Join(" ", seen)); Seen("done-" + ed); co.Leave(); Shot.Pump(200); Ok(!Guide.On && !co.Visible && E.P.Dur == 0 && E.Guest == 0 && Guide.Saved < 0, "닫으면 빈 프로젝트");
            }
            // 건너뛰기 · 멈추고 잇기 · 창을 다시 만들어도
            Renew(Edition.Edits, new string[0]); F.OpenGuest(2); Shot.Pump(300); F.CoachC.Skip(); F.CoachC.Skip(); F.CoachC.Skip(); Shot.Pump(200); Ok(Guide.At == 3 && Guide.Now.Id == "del", "건너뛰기"); F.CoachC.Leave(); Shot.Pump(200); Ok(!Guide.On && Guide.Saved == 3, "그만하면 자리를 기억"); F.OpenGuest(2, Guide.Saved); Shot.Pump(300); Ok(Guide.Now.Id == "del" && E.P.Main.Clips.Count >= 2, "이어서 하기"); var t0 = E.P; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(600); Ok(Guide.On && F.CoachC.Visible && E.P == t0, "창을 다시 만들어도 이어짐"); while (Guide.On && !Guide.Ended) F.CoachC.Skip(); Ok(Guide.Ended, "모두 건너뛰어도 끝남"); F.CoachC.Leave();
            // 샘플: 묻지 않고 떠나기, 고치면 남길 수 있게
            F.OpenGuest(1); Shot.Pump(500); Ok(E.Guest == 1 && !E.Dirty && !E.H.CanUndo && E.P.Tracks.Count >= 4 && E.P.Media.Any(m => m.Still != null) && E.P.Main.Clips.Count(c => c.TIn != "") == 2, "샘플: 트랙 " + E.P.Tracks.Count + ", 길이 " + E.P.Tc(E.P.Dur)); using (var sky = MainForm.Frame(E, T0(4), 320, 180)) { var px = sky.GetPixel(6, 6); Ok(px.B > 100, "하늘이 그려짐 " + px); } E.Seek(T0(1.5)); Seen("sample1"); E.Seek(T0(14)); Seen("sample2"); Ok(F.LeaveX(), "손대지 않았으면 묻지 않고 떠남"); string keep = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Log.Path)), "ui_keep"); if (Directory.Exists(keep)) Directory.Delete(keep, true); Directory.CreateDirectory(keep); E.Seek(T0(4)); E.Split(); Ok(E.Dirty && E.Guest == 1, "고친 샘플"); Ok(F.KeepGuest(Path.Combine(keep, "여행.enow")) && E.Guest == 0 && E.FilePath.EndsWith("여행.enow") && E.P.Media.All(m => Path.GetFullPath(m.Path).StartsWith(Path.GetFullPath(keep)) && File.Exists(m.Path)) && E.P.Main.Clips.Count == 4, "내 프로젝트로 남기기: 영상까지 그 폴더에"); int xr = new ExportOpt { Pj = E.P, Out = Path.Combine(keep, "o.mp4"), Encoder = "sw", H = 360, W = 640, Speed = 0 }.Run(E, (a, i) => true, out var xi); var pm = xr == 0 ? Media.Probe(Path.Combine(keep, "o.mp4")) : null; Ok(xr == 0 && pm.Audio == 1 && Math.Abs(pm.Dur - E.P.Dur) < En.TPS / 10, "샘플 내보내기 " + pm?.Info());
            // 팁: 처음 한 번만, 끌 수 있음, 쓰던 사람에게는 없음
            Renew(Edition.Edits, new string[0]); F.OpenGuest(1); Shot.Pump(300); MainForm.TipTest = true; E.Seek(T0(2)); E.Split(); Shot.Pump(300); Ok(!F.CoachC.Visible, "쓰던 사람에게는 팁이 없음"); Tips.On = true; E.Seek(T0(3)); E.Split(); Shot.Pump(300); Ok(F.CoachC.Visible && F.CoachC.Tip != null, "처음 쓰는 도구의 팁: " + F.CoachC.Tip); Seen("tip"); F.CoachC.Skip(); E.Seek(T0(4)); E.Split(); Shot.Pump(300); Ok(!F.CoachC.Visible, "두 번째부터는 안 나옴"); E.Select(E.P.Main.Clips[0].Id); E.MoveBy(1); Shot.Pump(300); Ok(F.CoachC.Visible, "다른 도구는 나옴"); F.CoachC.Leave(); Shot.Pump(100); Ok(!Tips.On && !F.CoachC.Visible, "모두 끄기"); MainForm.TipTest = false; Kit.Set("tips", null); Kit.Set("tips.seen", null);
            // 고르기 창
            foreach (var z in new[] { 0, 1 }) using (var w = new SetupWizard(z) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { w.Show(F); Shot.Pump(500); Shot.Take(w, Log.Path + ".wizard" + z + ".png"); if (z == 1) { var cs = AllOf<StartCard>(w).ToList(); Ok(cs.Count == 4 && w.ActiveControl == cs[0], "고를 것 네 가지, 첫 단추에 포커스"); SendMessage(cs[1].Handle, 0x100, (IntPtr)(int)Keys.Enter, IntPtr.Zero); Shot.Pump(100); Ok(w.Pick == 2, "자판으로 고르기 " + w.Pick); } else w.Close(); } Guide.Saved = 4; using (var w = new SetupWizard(1, true) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { w.Show(F); Shot.Pump(300); Ok(AllOf<StartCard>(w).Count() == 5, "멈춘 따라 하기가 있으면 이어서 하기도"); Shot.Take(w, Log.Path + ".again.png"); w.Close(); } Guide.Saved = -1;
            // 영어 · 밝은 화면 · 좁은 창
            Look_(false, true); Renew(Edition.Edits, new string[0], NowKit.UI.T.Dpi(980)); F.ClientSize = new Size(NowKit.UI.T.Dpi(980), NowKit.UI.T.Dpi(620)); F.OpenGuest(2, 5); Shot.Pump(600); Ok(F.Boxes[2].Height >= NowKit.UI.T.Dpi(190), "좁은 창 " + F.Boxes[2] + " 띠 " + F.CoachC.Height); Seen("en"); F.CoachC.Leave(); using (var w = new SetupWizard(1) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { w.Show(F); Shot.Pump(300); Shot.Take(w, Log.Path + ".wizard-en.png"); w.Close(); } Look_(true, false); Kit.Set("guide.at", null);
        }
    }
    public sealed partial class MainForm { public bool LeaveX() => Leave(); }
}
