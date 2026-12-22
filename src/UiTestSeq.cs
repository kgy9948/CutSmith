// 화면 조작 시험: 여러 타임라인 · 멀티캠 창 · 원본에서 골라 넣기 · 시작/끝 표시 · 업데이트 창
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        /// <summary>업데이트 창에서 '지금 업데이트' 를 눌러 실제 릴리스를 받아 설치한다 (버전을 낮춰 만든 무설치판으로만 시험)</summary>
        static void Update_()
        {
            using (var tm = new Timer { Interval = 500 }) { int n = 0; tm.Tick += (s, e) => { var u = Application.OpenForms.OfType<UpdateForm>().FirstOrDefault(); if (u == null) return; if (n == 0) Log.AppendLine(string.Join(" | ", AllOf<Label>(u).Select(l => l.Text).Concat(AllOf<NowKit.UI.TButton>(u).Select(q => "[" + q.Text + " " + q.Visible + q.Enabled + "]")))); var b = AllOf<NowKit.UI.TButton>(u).FirstOrDefault(x => x.Visible && x.Enabled && x.Text == I18n.T("지금 업데이트")); if (n == 0 && b != null) { n = 1; Ok(true, "새 버전이 보임"); Shot.Take(u, Log.Path + ".png"); Click(b, b.Width / 2, b.Height / 2); } if (n > 0 && n++ % 4 == 0) Log.AppendLine(string.Join(" | ", AllOf<Label>(u).Where(l => l.Visible).Select(l => l.Text))); }; tm.Start(); F.UpdateDlg(); } if (!F.IsDisposed) Application.Run(); Log.AppendLine("끝"); Environment.Exit(0);
        }
        static void Seqs(string[] f)
        {
            long T(double s) => E.P.Snap((long)(s * En.TPS)); E.Pause(); E.New(); E.Edition = Edition.Edits; Prefs.Edition = Edition.Edits; F.Close(); F.Dispose(); F = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(60, 40) }; F.Show(); Shot.Pump(400); F.AddOnStart(new[] { f[0] }); Shot.Pump(400); var tl = Find<TimelineView>(F); string A() => string.Join(" ", E.P.Main.Clips.Select(c => c.Angle + "+" + E.P.FrameAt(c.Dur + E.P.Frame / 20)));
            E.Seek(T(6)); E.CutTail(); E.Seek(T(1)); Key(Keys.I); E.Seek(T(3)); Key(Keys.O); Ok(E.P.Cur.A == T(1) && E.P.Cur.B == T(3), "I · O 로 표시"); Ok(E.RangeDelete(true) && E.P.Dur == T(4), "표시한 구간 지우고 당기기"); Key(Keys.Control | Keys.Z); Ok(E.P.Dur == T(6) && E.P.Cur.A == T(1), "되돌리면 표시도 돌아옴"); Key(Keys.Shift | Keys.X); Ok(E.P.Cur.A < 0, "표시 지우기");
            // 원본에서 골라 넣기 창
            var m = E.P.Media[0]; using (var s = new SourceForm(E, m) { StartPosition = FormStartPosition.Manual, Location = new Point(80, 60) }) { s.Show(F); Shot.Pump(500); var v = Find<MiniPlayer>(s); v.Seek(T(8)); Shot.Pump(200); s.TestKey(Keys.I); v.Seek(T(9)); Shot.Pump(200); s.TestKey(Keys.O); E.Seek(T(2)); s.TestKey(Keys.Oemcomma); Shot.Pump(200); Is("1@0+60 1@240+30 1@60+120", "원본 8~9초를 2초 자리에"); s.TestKey(Keys.Space); Shot.Pump(600); long p1 = v.Pos; Shot.Pump(400); Ok(v.Pos > p1 && v.Playing, "원본 창 재생"); s.Close(); } Key(Keys.Control | Keys.Z);
            // 묶기 · 안으로 들어가기 · 나오기
            E.Select(E.P.Main.Clips[0].Id); Key(Keys.Control | Keys.Shift | Keys.N); Ok(E.P.Seqs.Count == 2 && E.P.Main.Clips[0].Type == "seq", "Ctrl+Shift+N 으로 묶기"); long q = E.P.Main.Clips[0].Id; E.OpenSeq(E.P.Main.Clips[0].Seq); Shot.Pump(200); Ok(E.P.CurIx == 1 && E.P.Main.Clips[0].Type == "video", "안에 든 타임라인 열기"); E.OpenSeq(E.P.Seqs[0].Id); Ok(E.P.Main.Clips[0].Id == q, "돌아오기"); Key(Keys.Control | Keys.Z); Ok(E.P.Seqs.Count == 1, "묶기 되돌리기");
            // 멀티캠: 두 영상을 겹쳐 놓고 숫자 키와 창 누르기로 바꾸기
            E.PutAt(new System.Collections.Generic.List<Media> { m }, 0, null); var o = E.P.Tracks.First(t => t != E.P.Main && t.Clips.Count > 0).Clips[0]; E.Do("x", () => o.Dur = T(6)); E.Select(E.P.Main.Clips[0].Id, o.Id); E.MakeMulti(); Ok(A() == "0+180", "멀티캠 만들기 " + A()); E.Seek(T(2)); Key(Keys.D2); Ok(A() == "0+60 1+120", "2 키로 카메라 2 " + A()); E.Seek(T(4)); Shot.Pump(100); Key(Keys.F8); Shot.Pump(900); var w = MultiForm.Open_; Ok(w != null, "F8 로 멀티캠 창"); if (w != null) { var v = Find<MiniPlayer>(w); Ok(w.CamAt(new Point(v.Width / 4, v.Height / 4)) == 0 && w.CamAt(new Point(v.Width * 3 / 4, v.Height / 4)) == 1, "창 위 자리 → 카메라 번호"); Click(v, v.Width / 4, v.Height / 4); Shot.Pump(200); Ok(A() == "0+60 1+60 0+60", "창을 눌러 카메라 1 " + A()); E.Seek(0); E.Play(); Shot.Pump(2600); Ok(Math.Abs(v.Pos - E.Now) < En.TPS / 4, "재생하면 창도 따라감 " + ((v.Pos - E.Now) * 1000 / En.TPS) + "ms"); E.Pause(); En.en_state(E.Player, out var st); Ok(st.Dropped < 10, "멀티캠 재생 놓침 " + st.Dropped); Shot.Take(w, Log.Path + ".multi.png"); Key(Keys.F8); Shot.Pump(200); Ok(MultiForm.Open_ == null, "F8 로 닫기"); }
            // 업데이트 창 · 막는 까닭
            Ok(((IUpdateHost)F).UpdateBlock != null, "저장 안 한 편집이 있으면 업데이트를 막음"); string tmp = Log.Path + ".enow"; E.Save(tmp); Ok(((IUpdateHost)F).UpdateBlock == null, "저장하면 업데이트할 수 있음"); E.Open(tmp); Ok(A() == "0+60 1+60 0+60" && E.P.Seqs.Count == 2, "저장하고 다시 열어도 그대로");
        }
    }
}
