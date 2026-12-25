// 개발용 화면 시험 — Acts: 효과 넣기 · 순서 · 키프레임 · 색 고르기 · 조정 레이어
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    static partial class UiTest
    {
        static void Acts(string[] f)
        {
            if (EditionInfo.Max < Edition.Acts) return; int D(int v) => NowKit.UI.T.Dpi(v); long T(double s) => E.P.Snap((long)(s * En.TPS)); E.Pause(); E.New(); E.Edition = Edition.Acts; Prefs.Edition = Edition.Acts; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(400); F.AddOnStart(new[] { f[0] }); Shot.Pump(500);
            var ins = Find<Inspector>(F); var c = E.P.Main.Clips[0]; E.Select(c.Id); E.Seek(T(1)); Dial Dl(string n) => AllOf<Dial>(ins).FirstOrDefault(d => (string)typeof(Dial).GetField("_n", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(d) == n); Clip C() => E.P.Main.Clips[0];
            F.Tab(3); Shot.Pump(200); var fb = Find<FxBrowser>(F); Ok(fb != null && fb.Visible, "효과 탭"); fb.Find("흐리게"); Shot.Pump(100); Ok(fb.Names.Contains("흐리게") && !fb.Names.Contains("눈"), "효과 찾기 " + fb.Names.Count); fb.Pick("흐리게"); Shot.Pump(300); Ok(C().Fx.Count == 1 && C().Fx[0].Id == "blur", "눌러서 효과 넣기"); fb.Find("반전"); fb.Pick("반전"); Shot.Pump(300); Ok(string.Join(",", C().Fx.Select(x => x.Id)) == "blur,invert", "효과 쌓기");
            var up = AllOf<Label>(ins).Where(l => l.AccessibleName == I18n.T("효과 위로")).Last(); typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(up, new object[] { EventArgs.Empty }); Shot.Pump(300); Ok(string.Join(",", C().Fx.Select(x => x.Id)) == "invert,blur", "효과 순서 바꾸기"); E.Undo(); Shot.Pump(300);
            // 키프레임: 1초에 넣고 3초에서 값을 바꾸면 두 개
            var d0 = Dl("세기"); Click(d0, d0.Width - D(8), D(8)); Shot.Pump(100); Ok(C().Fx[0].Par["rad"].K?.Count == 1, "◇ 눌러 키프레임"); E.Seek(T(3)); Shot.Pump(300); d0 = Dl("세기"); Drag(d0, d0.Width / 5, d0.Height - D(9), d0.Width * 4 / 5, d0.Height - D(9)); var ks = C().Fx[0].Par["rad"]; Ok(ks.K?.Count == 2 && ks.K[1].V > 60 && Math.Abs(ks.K[0].V - 15) < .01, "값을 바꾸면 키프레임이 생김 " + string.Join(" ", ks.K.Select(k => (k.T / (double)En.TPS).ToString("0.0") + "초=" + k.V))); E.Seek(T(2)); Shot.Pump(200); Ok(Math.Abs(Dl("세기").Value - ks.At(T(2))) < .5, "사이 값이 막대에 보임 " + Dl("세기").Value.ToString("0.0"));
            // 색 고르기
            E.Select(C().Id); Ok(ins.TabNow == "fx", "효과를 넣으면 오른쪽도 효과 탭 " + ins.TabNow); E.AddFx("chroma"); Shot.Pump(300); long id = C().Id; Color got = Color.Empty; var pv = Find<Preview>(F); pv.PickColor(q => got = q, id); Shot.Pump(300); var cp = AllOf<ColorPick>(pv).First(); Down(cp, cp.Width / 4, cp.Height / 2); Shot.Pump(300); Ok(got.G > 150 && got.R < 90, "화면에서 색 고르기 " + got.R + "," + got.G + "," + got.B); Ok(C().Fx.All(x => x.On), "고른 뒤 효과가 다시 켜짐");
            // 조정 레이어 · 꾸밈 붙여넣기 · 소리 효과
            E.Seek(T(2)); int nt = E.P.Tracks.Count; fb.Find("조정"); fb.ClickId("adjust"); Shot.Pump(200); Ok(E.P.Tracks.Count == nt + 1 && E.One?.Type == "adjust", "조정 레이어"); E.Seek(T(10)); E.Select(); E.Split(); E.Select(E.P.Main.Clips[0].Id); E.Copy(); E.Select(E.P.Main.Clips[1].Id); E.Do("x", () => E.P.Main.Clips[1].Fx.Clear()); E.PasteLook(); Ok(E.P.Main.Clips[1].Fx.Count == 3, "꾸밈만 붙여넣기 " + E.P.Main.Clips[1].Fx.Count); E.AddAFx("reverb"); ins.Show_("sound"); Shot.Pump(300); Ok(E.P.Main.Clips[1].AFx.Count == 1 && Dl("공간 크기") != null, "소리 효과 넣기"); E.Undo(); Shot.Pump(200); Ok(E.P.Main.Clips[1].AFx.Count == 0, "되돌리기"); fb.Find("");
        }
    }
    public sealed partial class FxBrowser { public System.Collections.Generic.List<string> Names => _it.Where(i => i.Head == null).Select(i => i.Name).ToList(); public void Find(string s) { _find.Box.Text = s; } public void Pick(string n) => Use(_it.First(i => i.Head == null && i.Name == n)); public void ClickId(string n) => Use(_it.First(i => i.Id == n)); }
}
