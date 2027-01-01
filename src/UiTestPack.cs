// 시험: 휴대폰과 주고받는 묶음을 창에서 (열기 · 메뉴 · 깨진 묶음)
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    static partial class UiTest
    {
        static void Pack16(string[] f, string dir)
        {
            string src = Path.Combine(dir, "pack-src"), zip = Path.Combine(dir, "여행 묶음.enowz"), to = Path.Combine(dir, "여행 묶음"); foreach (var d in new[] { src, to }) if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(src); string v = Path.Combine(src, "산.mp4"); File.Copy(f[0], v);
            Renew(Edition.Edits, new[] { v }); E.Seek(T0(3)); E.Split(); E.AddTitle("휴대폰으로"); string a = E.P.ToJson(); Ok(Pack.Make(E.P, zip, (p, i) => true) && File.Exists(zip), "묶음 만들기"); E.Dirty = false; E.New(); En.en_forget(E.Player, v); Until(() => { try { File.Delete(v); return true; } catch (IOException) { return false; } }, 10000); Ok(!File.Exists(v), "원본을 치움");
            F.OpenFile(zip); Shot.Pump(600); Ok(E.FilePath == Path.Combine(to, "여행 묶음.enow") && E.P.Main.Clips.Count == 2 && E.P.Media.All(m => !m.Missing && m.Path.StartsWith(to)), "창에서 묶음을 열면 옆 폴더에 풀고 이어짐 " + E.FilePath); Ok(E.P.Tracks.SelectMany(t => t.Clips).Any(c => c.Text?.Text == "휴대폰으로"), "글자도 그대로"); Seen("pack");
            string shot = Log.Path + ".packmenu.png"; bool has = false; using (var tm = new Timer { Interval = 300 }) { tm.Tick += (s, e) => { tm.Stop(); foreach (var w in Drops().ToList()) { var it = w.Items.Cast<ToolStripItem>().FirstOrDefault(q => q.Text == I18n.T("휴대폰으로 보낼 묶음 만들기…")); if (it == null) continue; has = it.Enabled; using (var b = new System.Drawing.Bitmap(w.Width, w.Height)) { w.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, w.Width, w.Height)); b.Save(shot); } w.Close(); } }; tm.Start(); typeof(MainForm).GetMethod("OpenMenu", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(F, null); Shot.Pump(900); } Ok(has, "프로젝트 메뉴에 묶음 만들기");
            File.WriteAllText(Path.Combine(dir, "bad.enowz"), "PK nope"); string was = E.FilePath; Modal(() => F.OpenFile(Path.Combine(dir, "bad.enowz")), "packbad", "확인"); Ok(E.FilePath == was && !Directory.Exists(Path.Combine(dir, "bad")), "깨진 묶음은 까닭을 알리고 열려 있던 것을 지킴");
        }
    }
}
