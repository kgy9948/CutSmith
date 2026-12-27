// 시험용 명령: 장면 캡처와 1.9 에서 더한 도구
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NowKit;

namespace EditNow
{
    static partial class Script
    {
        static bool Newer(Ed e, string c, List<string> w)
        {
            double D(string s) => double.Parse(s, CultureInfo.InvariantCulture); long T(string s) => e.P.Snap((long)Math.Round(D(s) * En.TPS)); Clip Any(string s) { var q = s.Split(':'); return q.Length == 1 ? e.P.Main.Clips[int.Parse(s)] : e.P.Tracks.Where(x => x != e.P.Main).ToList()[int.Parse(q[0])].Clips[int.Parse(q[1])]; } var ss = e.P.Media.Where(m => m.Still != null).ToList(); void Must(bool ok, string what) { if (!ok) throw new Exception(what); }
            switch (c)
            {
                // still 자리(0~3) look|src [초]
                case "still": { if (w.Count > 2) Prefs.StillSec = D(w[2]); e.Select(); var sw = System.Diagnostics.Stopwatch.StartNew(); var m = e.Capture(int.Parse(w[0]), w[1] == "look"); Must(m != null, "still"); Console.WriteLine("STILL " + m.W + "x" + m.H + " " + (new FileInfo(m.Path).Length >> 10) + "KB " + sw.ElapsedMilliseconds + "ms"); return true; }
                case "stillsel": Prefs.StillSec = D(w[2]); Must(e.Capture(int.Parse(w[0]), w[1] == "look") != null, "still"); return true;   // 고른 클립을 그대로 둔 채
                case "usestill": Must(e.UseStill(ss[int.Parse(w[0])], int.Parse(w[1])) != null, "use"); return true;
                case "retake": Must(e.Retake(Any(w[0]), int.Parse(w[1])) == (w.Count < 3), "retake"); return true;
                case "goshot": { bool r = e.GoToShot(ss[int.Parse(w[0])].Still); Must(e.P.FrameAt(e.Now + e.P.Frame / 20) == int.Parse(w[1]) && r == (w.Count < 3), "goshot " + e.P.FrameAt(e.Now + e.P.Frame / 20) + " " + r); return true; }
                // 프레임 매치: proj 폭 높이 fn fd · matchp 클립(프로젝트를 그 영상에) · matchc 클립 맞춤 방법 · odd 기대값…
                case "proj": e.Do("p", () => { e.P.W = int.Parse(w[0]); e.P.H = int.Parse(w[1]); e.P.Fn = int.Parse(w[2]); e.P.Fd = int.Parse(w[3]); e.P.Auto = false; }); return true;
                case "matchp": e.ProjectTo(e.P.MediaOf(Any(w[0])), new[] { Any(w[0]).Id }); Console.WriteLine("SPEC " + e.Spec + " 옮긴 곳 " + e.RateMoved + " " + e.RateMax.ToString("0.00")); return true;
                case "matchc": { var k = Any(w[0]); int how = int.Parse(w[2]); e.ClipTo(new[] { k }, int.Parse(w[1]), how == 4 ? 4 : 1); if (how == 2 || how == 3) { var cp = e.MatchPlan(e.P.MediaOf(k), how); string to = cp.NameIn(Ed.MadeDir); Must(cp.Opt(to).Run(e, (p, i) => true, out var inf) == 0, inf as string ?? "conv"); Must(e.UseConverted(cp, to, new[] { k.Id }, out string er) == 1, er ?? "swap"); } return true; }
                case "odd": { string got = string.Join(" ", e.P.Main.Clips.Select(k => (int)e.OddOf(k))); Must(got == string.Join(" ", w), "odd " + got); return true; }
                case "spec": Must(e.Spec.Replace(" ", "") == w[0], e.Spec); return true; case "fmt": Console.WriteLine("FMT " + string.Join(" | ", e.P.Media.Select(k => e.SpecOf(k)))); return true;
                case "times": Console.WriteLine("TIMES " + string.Join(" ", e.P.Seqs.SelectMany(q => q.Clips).Select(k => (k.Start / (double)En.TPS).ToString("0.00000", CultureInfo.InvariantCulture)))); return true;
                case "stills": Must(ss.Count == int.Parse(w[0]) && ss.All(m => !m.Missing), "stills " + ss.Count + " " + ss.Count(m => m.Missing)); return true;
                case "stillsin": Must(ss.All(m => Path.GetFullPath(m.Path).StartsWith(Path.GetFullPath(w[0]), StringComparison.OrdinalIgnoreCase)), ss.Count == 0 ? "-" : ss[0].Path); return true;
                case "undos": Must(e.H.Count == int.Parse(w[0]), "undos " + e.H.Count); return true;
                case "seek": e.Now = e.P.FrameT(long.Parse(w[0])); return true;   // 프레임 번호로
                case "png": { e.OpenPlayer(); e.Push(); using (var b = MainForm.Frame(e, e.Now, e.P.W, e.P.H)) b.Save(w[0]); return true; }   // 미리보기가 그리는 것
                case "shotpng": { using (var b = e.ShotBitmap(w[1] == "look", out var f)) File.WriteAllBytes(w[0], f); return true; }
                case "lock": { var t = w[0] == "main" ? e.P.Main : e.P.Tracks.Where(x => x != e.P.Main).ToList()[int.Parse(w[0])]; e.Do("l", () => t.Lock = !t.Lock); return true; }
                case "view": e.OpenPlayer(); e.SetView(int.Parse(w[0])); return true;
                case "rmfile": File.Delete(ss[int.Parse(w[0])].Path); return true;
                case "proxyuse": { var m = e.P.Media[int.Parse(w[0])]; Cache.MakeProxy(m); while (Cache.ProxyState(m) != null && Cache.ProxyState(m).Error == null && Cache.ProxyOf(m) == null) System.Threading.Thread.Sleep(50); Must(Cache.ProxyOf(m) != null, "proxy"); Prefs.UseProxy = true; e.OpenPlayer(); e.ApplyPlayer(); e.Push(); return true; }
                case "compare": Must(e.Compare(ss[int.Parse(w[0])], ss[int.Parse(w[1])], int.Parse(w[2])) != null, "compare"); return true;
                case "living": Must(e.Living(w.Skip(3).Select(D).ToArray(), D(w[0]), D(w[1]), w[2] == "1") != null, "living"); return true;
                case "hero": Must(e.Hero(w.Skip(3).Select(D).ToArray(), w[0].Replace("_", " "), w[1].Replace("_", " "), int.Parse(w[2]), 3, 0xFFB62779) != null, "hero"); return true;
                // wordset 낱말@시작-끝 …  (타임라인 초). 받아 적은 것처럼 기억시킨다
                case "wordset": Console.WriteLine("WORDS " + e.Remember(w.Select((q, i) => { var z = q.Split('@', '-'); return new Speech.Word { S = z[0].Replace('_', ' '), A = (long)(D(z[1]) * En.TPS), B = (long)(D(z[2]) * En.TPS), First = i == 0 }; }).ToList(), 0, e.P.Dur)); return true;
                case "words": { string got = string.Join(" ", e.Script_().Select(t => t.Kind == 0 ? t.S : t.Kind == 1 ? "(" + t.S + ")" : "-" + t.S)), want = string.Join(" ", w); Must(got == want, got + "   기대 " + want); return true; }
                case "wordcut": Must(e.CutTokens(e.Script_(), w.Select(int.Parse)) > 0, "wordcut"); return true; case "wordback": Must(e.BringBack(e.Script_(), w.Select(int.Parse)) > 0, "wordback"); return true;
                case "branch": e.NewBranch(); return true; case "hop": Must(e.Hop() == (w.Count == 0 || w[0] != "no"), "hop"); if (w.Count > 0 && w[0] != "no") Must(e.P.FrameAt(e.Now + e.P.Frame / 20) == int.Parse(w[0]), "hop " + e.P.FrameAt(e.Now + e.P.Frame / 20)); return true;
                case "diff": { var o = e.Family(e.P.Cur).First(q => q != e.P.Cur); long F(long t) => e.P.FrameAt(t + e.P.Frame / 20); string got = string.Join(" ", e.Diff(e.P.Cur, o, out _).Select(h => F(h.A0) + "-" + F(h.A1) + ":" + F(h.B0) + "-" + F(h.B1))), want = string.Join(" ", w); Must(got == want, got + "   기대 " + want); return true; }
                case "takepart": { var o = e.Family(e.P.Cur).First(q => q != e.P.Cur); Must(e.TakePart(o, e.Diff(e.P.Cur, o, out _)[int.Parse(w[0])]), "take"); return true; }
                case "viewseq": e.OpenPlayer(); e.SetViewSeq(w[0] == "0" ? 0 : e.Family(e.P.Cur).First(q => q != e.P.Cur).Id); return true;
                case "labs": Labs.Follow = w.Contains("follow"); Labs.Alike = w.Contains("alike"); return true; case "likewise": { int n = e.DoLikewise(); Console.WriteLine("LIKE " + n + " " + e.Learned?.Name); Must(n == int.Parse(w[0]), "likewise " + n); return true; }
                case "alike": { e.OpenPlayer(); var l = e.Alike((p, i) => true); Console.WriteLine("ALIKE " + string.Join(" ", l.Select(x => e.P.Media.IndexOf(x.M) + ":" + (x.T / (double)En.TPS).ToString("0.0", CultureInfo.InvariantCulture) + ":" + x.D.ToString("0.000", CultureInfo.InvariantCulture)))); return true; }
                default: return false;
            }
        }
    }
}
