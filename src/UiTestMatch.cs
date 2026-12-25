// 화면 조작 시험: 프레임 매치 — 첫 영상, 묻는 창, 기억, 표시, 목록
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
        static void MatchUi_(string[] f)
        {
            string F_(string s) => f.First(x => Path.GetFileName(x) == s); Prefs.Match = 0; Prefs.MatchFit = 1; Prefs.MatchHow = 1; MainForm.MatchTest = null; Renew(Edition.Acts, new string[0]); Ok(E.Spec.StartsWith("1920×1080 · 30"), "빈 프로젝트 " + E.Spec); int h0 = E.H.Count; F.AddOnStart(new[] { F_("s60.mp4") }); Shot.Pump(500); Ok(E.Spec == "320×180 · 60 fps" && E.H.Count == h0 + 2 && E.P.FrameAt(E.P.Main.Clips[0].Dur + E.P.Frame / 20) == 360, "첫 영상은 묻지 않고 프로젝트가 따라감 " + E.Spec); Key(Keys.Control | Keys.Z); Ok(E.Spec.StartsWith("1920×1080 · 30") && E.P.Main.Clips.Count == 1, "되돌리기는 규격만 되돌림"); E.Redo();
            // 묻기: 프로젝트를 영상에
            int asked = 0; MainForm.MatchTest = (e, m) => { asked++; return 0; }; E.Seek(T0(2)); E.Split(); F.AddOnStart(new[] { F_("s25.mp4") }); Shot.Pump(500); Ok(asked == 1 && E.Spec == "320×180 · 25 fps", "프로젝트를 영상에 " + E.Spec); Key(Keys.Control | Keys.Z); Ok(E.Spec == "320×180 · 60 fps" && E.P.Main.Clips.Count == 3, "되돌리기"); MainForm.MatchTest = (e, m) => { asked++; return 1; }; var fr = E.P.Main.Clips[2]; Ok(E.OddOf(fr) == Ed.Odd.Uneven, "남은 표시 " + E.OddOf(fr)); E.Select(fr.Id); E.Seek(fr.Start + E.P.Frame * 9); Find<Inspector>(F).Show_("pic"); Seen("odd"); F.MatchClipX(fr); Shot.Pump(200); fr = E.P.Main.Clips[2]; Ok(fr.Fm == 1 && E.OddOf(fr) == 0 && E.Spec == "320×180 · 60 fps", "영상을 프로젝트에"); int a0 = asked; F.AddOnStart(new[] { F_("s25.mp4") }); Shot.Pump(400); Ok(asked == a0 && E.P.Main.Clips.Last().Fm == 1, "같은 영상은 다시 묻지 않음");
            MainForm.MatchTest = (e, m) => { asked++; return 2; }; F.AddOnStart(new[] { F_("tall.mp4") }); Shot.Pump(400); Ok(asked == a0 + 1 && E.P.Main.Clips.Last().Fm == 16 && E.P.Main.Clips.Last().Fit == 0, "그대로 두기"); MainForm.MatchTest = null; Prefs.Match = 2; Prefs.MatchFit = 1; F.AddOnStart(new[] { F_("small.mp4") }); Shot.Pump(400); Ok(E.P.Main.Clips.Last().Fm == 1 && E.P.Main.Clips.Last().Fit == 1, "늘 영상을 프로젝트에"); Prefs.Match = 3; F.AddOnStart(new[] { F_("s24.mp4") }); Shot.Pump(300); Ok(E.P.Main.Clips.Last().Fm == 0 && E.OddClips.Count == 1, "맞추지 않기 " + E.OddClips.Count);
            // 창과 목록
            Prefs.Match = 0; E.Do("t", () => { foreach (var c in E.P.Main.Clips) c.Fm = 0; }); Modal(F.OddList, "oddlist", null); Ok(E.OddClips.Count > 3, "맞지 않는 클립 " + E.OddClips.Count); Modal(() => F.MatchClipX(E.P.Main.Clips.First(c => E.P.MediaOf(c).H > E.P.MediaOf(c).W)), "ask", null); Look_(false, true); Renew(Edition.Edits, new[] { F_("s60.mp4") }); F.AddOnStart(new[] { F_("s25.mp4") }); Shot.Pump(400); Modal(() => F.MatchClipX(E.P.Main.Clips[1]), "ask-en", null); E.Select(); Shot.Pump(200); Seen("proj-en"); Look_(true, false); E.Fresh.Clear();
        }
    }
    public sealed partial class MainForm { public void MatchClipX(Clip c) => MatchClip(c); }
}
