// 개발용 화면 시험 — Edits: 자막 · 믹서 · 조절 막대 · 끌어서 트랙 옮기기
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
        static System.Collections.Generic.IEnumerable<T> AllOf<T>(Control c) where T : Control { foreach (Control x in c.Controls) { if (x is T t) yield return t; foreach (var y in AllOf<T>(x)) yield return y; } }
        static partial void Later(string[] f)
        {
            if (EditionInfo.Max < Edition.Edits) return; Kit.Set("sub.style", null); E.Pause(); E.New(); E.Edition = Edition.Edits; Prefs.Edition = Edition.Edits; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(400); F.AddOnStart(new[] { f[0], f[1] }); Shot.Pump(500);
            var tl = Find<TimelineView>(F); var ins = Find<Inspector>(F); int D(int v) => NowKit.UI.T.Dpi(v); int X(double s) => tl.PixelOf((long)(s * En.TPS)); long T(double s) => E.P.Snap((long)(s * En.TPS)); tl.Pps = 30; E.Seek(T(4)); Shot.Pump(600);
            Key(Keys.T); Shot.Pump(300); var tb = ins.TextBox_; Ok(E.SubTrack?.Clips.Count == 1 && tb != null && !tb.IsDisposed, "T 로 자막 넣기"); tb.Text = "안녕하세요\r\n두 번째 줄"; Shot.Pump(100); Ok(E.SubTrack.Clips[0].Text.Text == "안녕하세요\n두 번째 줄", "자막 글 고치기"); Ok(E.SubTrack.Clips[0].Start == T(4), "자막은 지금 선에서 시작"); int h0 = E.H.Count; tb.Text = "안녕하세요!"; tb.Text = "안녕하세요!!"; Ok(E.H.Count == h0, "이어 쓴 글은 한 번에 되돌림");
            // 조절 막대: 글자 크기
            Dial Dl(string n) => AllOf<Dial>(ins).FirstOrDefault(d => (string)typeof(Dial).GetField("_n", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(d) == n); var sz = Dl("글자 크기"); double s0 = E.SubTrack.Clips[0].Text.Size; Drag(sz, sz.Width / 3, sz.Height - D(9), sz.Width * 3 / 4, sz.Height - D(9)); Ok(E.SubTrack.Clips[0].Text.Size > s0 + 3, "글자 크기 막대 " + s0 + " → " + E.SubTrack.Clips[0].Text.Size); int h1 = E.H.Count; E.Undo(); Shot.Pump(50); Ok(Math.Abs(E.SubTrack.Clips[0].Text.Size - s0) < .01, "막대 끌기는 되돌리기 한 번"); E.Redo();
            // 본편 클립을 위 트랙으로 끌어 올리기
            E.Seek(T(18)); Shot.Pump(700); var main = E.P.Main; int my = tl.MidY; var c2 = main.Clips[1]; int up = tl.RowY(main) - D(20); Drag(tl, X(22), my, X(10), D(50)); Ok(main.Clips.Count == 1 && E.P.Tracks.Count(t => t.Video && t.Role == "" && t != main) == 1, "위로 끌어 겹치는 트랙 " + string.Join(" ", E.P.Tracks.Select(t => t.Role + (t.Video ? "V" : "A") + t.Clips.Count))); var ov = E.P.Tracks.First(t => t.Video && t.Role == "" && t != main); Ok(Math.Abs(ov.Clips[0].Start / (double)En.TPS - 8) < 1.2, "놓은 시각 " + ov.Clips[0].Start / (double)En.TPS); Shot.Pump(200);
            // 겹친 화면을 미리보기에서 끌기
            E.Select(ov.Clips[0].Id); E.Seek(ov.Clips[0].Start + T(1)); Shot.Pump(500); var sf = AllOf<Control>(Find<Preview>(F)).First(); Drag(sf, sf.Width / 2, sf.Height / 2, sf.Width / 2 + 120, sf.Height / 2 + 50); Ok(ov.Clips[0].X.V > .08 && ov.Clips[0].Y.V > .06, "미리보기에서 끌기 " + ov.Clips[0].X.V + ", " + ov.Clips[0].Y.V); var sc = Dl("크기"); Drag(sc, D(6) + (int)((sc.Width - D(12)) * .49), sc.Height - D(9), sc.Width / 4, sc.Height - D(9)); Ok(ov.Clips[0].Scale.V < .6, "크기 막대 " + ov.Clips[0].Scale.V);
            // 믹서
            F.Tab(2); Shot.Pump(200); var mx = Find<Mixer>(F); Drag(mx, mx.Width / 2, NowKit.UI.T.Fh(26) + D(15), D(60), NowKit.UI.T.Fh(26) + D(15)); double v = main.Vol.V; Ok(v < .7 && v > 0, "믹서 음량 " + Inspector.DbS(Inspector.Db(v))); E.Undo(); E.P.Tracks.ForEach(q => q.Mute = false); main = E.P.Main; Ok(main.Vol.V == 1, "믹서 되돌리기"); E.Seek(T(1)); Shot.Pump(300); Key(Keys.Space); float mxl = 0; long np0 = E.Now; string tr1 = ""; for (int i = 0; i < 90; i++) { Shot.Pump(25); mxl = Math.Max(mxl, Levels.L); if (i % 15 == 0) tr1 += (E.Now / (double)En.TPS).ToString("0.00") + ":" + mxl.ToString("0.000") + " "; } Ok(mxl > .3, "레벨 미터 최고 " + mxl.ToString("0.000") + " 재생 " + E.Playing + " " + tr1); Key(Keys.Space);
            // 트랙 머리: 소리 끄기 · 잠그기
            Shot.Pump(300); int hy = tl.RowY(main) + D(80) - D(13); Click(tl, D(6) + D(33), hy); Ok(main.Mute, "본편 소리 끄기"); E.Undo(); main = E.P.Main; Click(tl, D(6) + D(55), hy); Ok(E.P.Main.Lock, "본편 잠그기"); int n = E.P.Main.Clips.Count; E.Seek(T(3)); Key(Keys.S); Ok(E.P.Main.Clips.Count == n, "잠근 트랙은 나뉘지 않음"); E.Undo();
            // 확대할 곳 그리기
            { E.Seek(T(1)); E.Select(E.P.Main.Clips[0].Id); Shot.Pump(300); long zid = E.P.Main.Clips[0].Id; var pv = Find<Preview>(F); pv.PickZoom(r => E.ZoomTo(E.P.Find(zid, out _), E.Now, 1, r)); Shot.Pump(300); var zp = AllOf<ZoomPick>(pv).First(); int cw = zp.Width / 2, ch = zp.Height / 2; Drag(zp, cw, ch, cw + zp.Width / 4, ch + D(60)); Shot.Pump(300); var z = E.P.Find(zid, out _); Ok(Ed.MoveKeys(z).Count == 2 && z.Scale.At(T(2)) > 2 && z.Scale.At(T(1)) == 1, "네모를 그려 부드럽게 확대 ×" + z.Scale.At(T(2)).ToString("0.00")); Ok(!AllOf<ZoomPick>(pv).Any(), "고르기 판 닫힘"); E.Undo(); }
            // 전환
            Shot.Pump(100); E.Seek(T(3)); E.Select(); Key(Keys.S); Ok(E.P.Main.Clips.Count == 2, "나누기 " + E.P.Main.Clips.Count); Key(Keys.D); Ok(E.P.Main.Clips.Any(c => c.TIn == "t-dissolve"), "D 로 겹쳐 바꾸기"); E.Seek(T(3)); Shot.Pump(400); En.en_state(E.Player, out var st); Ok(st.RenderW > 0, "전환 미리보기 디코더 " + st.Readers); F.Tab(1); Shot.Pump(300);
        }
    }
    public sealed partial class TimelineView { public int RowY(Track t) { Rows(); return _rows.First(r => r.T.Id == t.Id).Y; } }
}
