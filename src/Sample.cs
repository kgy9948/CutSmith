// 샘플: 이 PC 에서 우리 코드로 그리고 소리도 합성한 짧은 영상 세 개와 음악. 남의 그림 · 음악 · 글꼴을 쓰지 않고 설치 파일도 커지지 않는다
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NowKit;

namespace EditNow
{
    public static class Sample
    {
        public static string Dir => Path.Combine(Kit.DataDir, "sample"); const string Ver = "1"; public static readonly string[] Files = { "hill.mp4", "sea.mp4", "night.mp4", "music.m4a" }; public static string Of(int i) => Path.Combine(Dir, Files[i]);
        public static bool Have { get { try { return File.Exists(Path.Combine(Dir, "ok-" + Ver)) && Files.All(f => File.Exists(Path.Combine(Dir, f))); } catch { return false; } } }
        const int SR = 48000;
        static void Wav(string f, double sec, Func<double, int, double> s) { int n = (int)(sec * SR); using (var w = new BinaryWriter(File.Create(f))) { w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 4); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(SR); w.Write(SR * 4); w.Write((short)4); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(n * 4); for (int i = 0; i < n; i++) { double t = i / (double)SR, e = Math.Min(1, Math.Min(t / .15, (sec - t) / .15)); for (int c = 0; c < 2; c++) w.Write((short)(Math.Max(-1, Math.Min(1, s(t, c) * e)) * 30000)); } } }
        static double Pluck(double t, double hz) => t < 0 || t > 1.8 ? 0 : (Math.Sin(2 * Math.PI * hz * t) + .35 * Math.Sin(4 * Math.PI * hz * t) + .12 * Math.Sin(6 * Math.PI * hz * t)) * Math.Exp(-3.2 * t) * Math.Min(1, t * 200);
        /// <summary>잔잔한 되풀이 가락 (직접 지은 것)</summary>
        static double Tune(double t, int ch) { double[][] ch4 = { new[] { 261.63, 329.63, 392.0, 493.88 }, new[] { 220.0, 261.63, 329.63, 392.0 }, new[] { 174.61, 220.0, 261.63, 349.23 }, new[] { 196.0, 246.94, 293.66, 392.0 } }; double v = 0, st = .32; int k = (int)(t / st); for (int i = Math.Max(0, k - 5); i <= k; i++) { var c = ch4[i / 8 % 4]; int[] or = { 0, 2, 1, 3, 2, 1, 3, 2 }; v += Pluck(t - i * st, c[or[i % 8]]) * ((i + ch) % 2 == 0 ? .20 : .13); if (i % 8 == 0) v += Pluck(t - i * st, c[0] / 2) * .22; } return v; }
        sealed class Noise { uint _s = 7; double _a, _b; public double Low(double k) { _s = _s * 1664525 + 1013904223; double x = _s / 2147483648.0 - 1; _a += (x - _a) * k; _b += (_a - _b) * k; return _b; } }
        /// <summary>도형 하나를 한 트랙에. pos: 시간(초)과 가로 · 세로(%)</summary>
        static void Put(Project p, int kind, double w, double h, int rgb, double sec, double[] pos, double ang = 0, double round = 15, double op = 1, double[] ops = null)
        {
            var f = FxCat.Make("shape"); double asp = p.H / (double)p.W; f.Par["kindn"].V = kind; f.Par["szw"].V = w; f.Par["szh"].V = h; f.Par["ang"].V = ang; f.Par["rnd"].V = round; f.Par["shcol.r"].V = (rgb >> 16 & 255) / 255.0; f.Par["shcol.g"].V = (rgb >> 8 & 255) / 255.0; f.Par["shcol.b"].V = (rgb & 255) / 255.0; if (pos.Length > 3) foreach (var z in new[] { 1, 2 }) f.Par[z == 1 ? "cenx" : "ceny"].K = Enumerable.Range(0, pos.Length / 3).Select(i => new Kf { T = p.Snap((long)(pos[i * 3] * En.TPS)), V = pos[i * 3 + z], Ease = 1 }).ToList(); else { f.Par["cenx"].V = pos[1]; f.Par["ceny"].V = pos[2]; }
            var c = new Clip { Id = p.NextId++, Type = "color", Color = 0, Dur = p.Snap((long)(sec * En.TPS)) }; c.Fx.Add(f); c.Opacity.V = op; if (ops != null) c.Opacity.K = Enumerable.Range(0, ops.Length / 2).Select(i => new Kf { T = p.Snap((long)(ops[i * 2] * En.TPS)), V = ops[i * 2 + 1], Ease = 1 }).ToList(); var t = new Track { Id = p.NextId++, Video = true }; t.Clips.Add(c); p.Tracks.Add(t);
        }
        static Project Scene(int k, double sec, string wav)
        {
            var p = new Project { W = 1280, H = 720, Fn = 30, Fd = 1, Auto = false }; var bg = new Clip { Id = p.NextId++, Type = "color", Color = 0, Dur = p.Snap((long)(sec * En.TPS)) }; var g = FxCat.Make("gradient"); void Col(string n, int c) { g.Par[n + ".r"].V = (c >> 16 & 255) / 255.0; g.Par[n + ".g"].V = (c >> 8 & 255) / 255.0; g.Par[n + ".b"].V = (c & 255) / 255.0; } Col("gc1", new[] { 0x4F9BE8, 0x34306E, 0x0B1030 }[k]); Col("gc2", new[] { 0xDDF2FF, 0xFFA066, 0x34336A }[k]); bg.Fx.Add(g); p.Main.Clips.Add(bg);
            if (k == 0) { Put(p, 1, 9, 16, 0xFFE58A, sec, new double[] { 0, 28, -28, sec, 34, -34 }); foreach (var q in new[] { new[] { -30.0, -30, 16 }, new[] { 6.0, -36, 12 } }) Put(p, 0, q[2], 7, 0xFFFFFF, sec, new[] { 0, q[0], q[1], sec, q[0] + 12, q[1] }, 0, 100, .85); Put(p, 1, 90, 90, 0x7CC48A, sec, new double[] { 0, -30, 62 }); Put(p, 1, 100, 84, 0x4E9E68, sec, new double[] { 0, 30, 66 }); Put(p, 1, 9, 19, 0xE8505B, sec, new double[] { 0, -24, 16, sec, 16, -18 }); Put(p, 0, 2.6, 4, 0x8A5A36, sec, new double[] { 0, -24, 29, sec, 16, -5 }); }
            else if (k == 1) { Put(p, 1, 15, 27, 0xFFE9B8, sec, new double[] { 0, 8, 2, sec, 8, 10 }); Put(p, 0, 110, 60, 0x2A4C86, sec, new double[] { 0, 0, 40 }, 0, 0); for (int i = 0; i < 3; i++) Put(p, 1, 130, 22, new[] { 0x32599A, 0x274779, 0x1D365F }[i], sec, new double[] { 0, i % 2 == 0 ? -8 : 8, 22 + i * 14, sec / 2, i % 2 == 0 ? 8 : -8, 23 + i * 14, sec, i % 2 == 0 ? -8 : 8, 22 + i * 14 }); Put(p, 2, 9, 22, 0xFFFFFF, sec, new double[] { 0, -30, -2, sec / 2, -4, 0, sec, 22, -2 }); Put(p, 0, 15, 5, 0xE8505B, sec, new double[] { 0, -30, 12, sec / 2, -4, 14, sec, 22, 12 }, 0, 60); }
            else { Put(p, 1, 9, 16, 0xFFF6D8, sec, new double[] { 0, -26, -24, sec, -20, -28 }); var r = new Random(4); for (int i = 0; i < 7; i++) { double a = r.NextDouble() * .5; Put(p, 3, 1.6 + r.NextDouble() * 1.4, 3 + r.NextDouble() * 2.4, 0xFFFFFF, sec, new[] { 0, -44 + i * 14 + r.NextDouble() * 6, -42 + r.NextDouble() * 36 }, 0, 0, 1, new[] { 0, .3, 1 + a, 1, 2.4 + a, .3, 3.8 + a, 1, sec, .4 }); } int[] hs = { 34, 52, 26, 44, 60, 30, 48 }; for (int i = 0; i < hs.Length; i++) Put(p, 0, 13, hs[i], i % 2 == 0 ? 0x171A3C : 0x20244E, sec, new double[] { 0, -44 + i * 14.6, 50 - hs[i] / 2.0 }, 0, 4); for (int i = 0; i < 6; i++) Put(p, 0, 2, 3.2, 0xFFD27A, sec, new double[] { 0, -42 + i * 15.5, 34 - i * 5 % 13 }, 0, 10, 1, new[] { 0, .2, .6 + i * .5, 1, sec, 1 }); }
            var m = Media.Probe(wav); m.Id = 1; p.Media.Add(m); var at = new Track { Id = p.NextId++, Video = false }; at.Clips.Add(new Clip { Id = p.NextId++, Type = "audio", Media = 1, Dur = p.Snap((long)(sec * En.TPS)) }); p.Tracks.Add(at); return p;
        }
        /// <summary>처음 쓸 때 한 번 만든다 (몇 초). 멈추면 만들다 만 것을 지운다</summary>
        public static bool Make(Func<double, string, bool> prog, out string err)
        {
            err = null; if (Have) return true; Directory.CreateDirectory(Dir);
#if LINUX
            // 그래픽 카드가 없는 노트북에서는 만드는 데 1분 가까이 걸리므로, 같은 것을 미리 만들어 넣어 두었다
            string ready = Path.Combine(AppContext.BaseDirectory, "sample"); try { if (Files.All(f => File.Exists(Path.Combine(ready, f)))) { foreach (var f in Files) File.Copy(Path.Combine(ready, f), Path.Combine(Dir, f), true); File.WriteAllText(Path.Combine(Dir, "ok-" + Ver), ""); return true; } } catch (IOException x) { err = x.Message; return false; }
#endif
            var tmp = new List<string>(); string W(string n) { string f = Path.Combine(Dir, n); tmp.Add(f); return f; } const double S = 7; try
            {
                var n1 = new Noise(); var n2 = new Noise(); string[] w = { W("a.wav"), W("b.wav"), W("c.wav"), W("m.wav") }; Wav(w[0], S, (t, c) => { double v = .05 * n1.Low(.08) * 3; for (int i = 0; i < 9; i++) { double q = t - (.5 + i * .72 + i % 3 * .11); if (q > 0 && q < .11) v += .12 * Math.Sin(2 * Math.PI * (2600 + 9000 * q - 30000 * q * q) * q) * Math.Sin(Math.PI * q / .11); } return v; }); Wav(w[1], S, (t, c) => n2.Low(.05) * (1.2 + 1.1 * Math.Sin(2 * Math.PI * t / 3.5 - 1.2 + c * .4))); Wav(w[2], S, (t, c) => .045 * Math.Sin(2 * Math.PI * 4300 * t) * Math.Max(0, Math.Sin(2 * Math.PI * 14 * t)) * (t * 1.4 % 1 < .5 ? 1 : 0) * (c == 0 ? 1 : .6)); if (!prog(.08, "")) return false; Wav(w[3], 20.48, Tune);
                for (int i = 0; i < 3; i++) { var p = Scene(i, S, w[i]); var o = new ExportOpt { Pj = p, Out = Of(i), Encoder = "auto", Q = 72, AKbps = 128, Speed = 0 }; int z = i; int r = o.Run(null, (q, s) => prog(.12 + (z + q) * .28, s), out var info); if (r != 0) { err = r < 0 ? info as string : null; return false; } } var mp = new Project { Auto = false }; var mm = Media.Probe(w[3]); mm.Id = 1; mp.Media.Add(mm); var tk = new Track { Id = 9, Video = false }; tk.Clips.Add(new Clip { Id = 8, Type = "audio", Media = 1, Dur = mm.Dur }); mp.Tracks.Add(tk); if (En.Job("export", Outs.AudioJob(mp, Of(3), "aac", 128), prog, out var i2) != 0) { err = i2 as string; return false; } File.WriteAllText(Path.Combine(Dir, "ok-" + Ver), ""); return true;
            }
            catch (Exception x) { err = x.Message; Kit.Log("샘플: " + x); return false; }
            finally { foreach (var f in tmp) try { File.Delete(f); } catch { } if (!File.Exists(Path.Combine(Dir, "ok-" + Ver))) foreach (var f in Files) try { File.Delete(Path.Combine(Dir, f)); } catch { } }
        }
        static readonly string[][] Names_ = { new[] { "언덕", "Hills" }, new[] { "바다", "Sea" }, new[] { "밤", "Night" }, new[] { "음악", "Music" } }; static string N(int i) => Names_[i][I18n.En ? 1 : 0];
        /// <summary>따라 하기용: 순서가 뒤섞인 조각 셋</summary>
        public static void Lesson(Ed e) { e.New(); e.P.W = 1280; e.P.H = 720; e.P.Fn = 30; e.P.Fd = 1; e.P.Auto = false; e.Do("샘플", () => { foreach (int i in new[] { 1, 0, 2 }) { var m = e.Import(Of(i), out _); var c = e.NewClip(m); c.Dur = e.P.Snap(En.TPS * 6); c.Name = N(i); c.Start = e.P.Main.End; e.P.Main.Clips.Add(c); } }); Settle(e, 2); }
        /// <summary>가지고 놀 작은 완성품: 전환 · 제목 · 겹친 장면 · 천천히 확대 · 음악</summary>
        public static void Show(Ed e)
        {
            e.New(); e.P.W = 1280; e.P.H = 720; e.P.Fn = 30; e.P.Fd = 1; e.P.Auto = false; e.Do("샘플", () => { for (int i = 0; i < 3; i++) { var m = e.Import(Of(i), out _); var c = e.NewClip(m); c.Dur = e.P.Snap(En.TPS * 6); c.Name = N(i); c.Start = e.P.Main.End; e.P.Main.Clips.Add(c); } }); if (e.Edition == Edition.Cuts) { Settle(e, 1); return; }
            var cs = e.P.Main.Clips; long s = En.TPS; e.SetTrans(cs[1], "t-dissolve", s); e.SetTrans(cs[2], "t-slide", s * 3 / 4); e.KenBurns(cs[2], new System.Drawing.RectangleF(0, 0, 1, 1), new System.Drawing.RectangleF(.1f, .04f, .82f, .82f)); e.Now = e.P.Snap(s / 2); var t = e.AddTemplate(0); e.Do("t", () => { t.Text.Text = I18n.En ? "One small trip" : "작은 여행"; t.Dur = e.P.Snap(s * 3); }); e.Now = e.P.Snap(s * 8); var b = e.AddTemplate(1); e.Do("t", () => { b.Text.Text = I18n.En ? "By the sea" : "바다 옆에서"; b.Dur = e.P.Snap(s * 3); }); e.Now = e.P.Snap(s * 3); e.Select(); var shot = e.Capture(3, true); if (shot != null) e.Do("t", () => { var c = e.NewClip(shot); c.Dur = e.P.Snap(s * 3); c.Scale.V = .34; c.X.V = .27; c.Y.V = -.24; c.Rot.V = 5; c.VIn = c.VOut = e.P.Snap(s / 2); e.PutFree(c, e.P.Snap(s * 13)); }); e.Do("t", () => { var m = e.Import(Of(3), out _); if (m == null) return; var c = e.NewClip(m); c.Name = N(3); c.Dur = e.P.Dur; c.AIn = s / 2; c.AOut = s * 2; c.Vol.V = .7; e.PutFree(c, 0); e.P.Markers.Add(new Marker { T = e.P.Snap(s * 6), Name = N(1) }); }); Settle(e, 1);
        }
        static void Settle(Ed e, int guest) { e.H.Reset(e.P); e.Dirty = false; e.FilePath = null; e.Guest = guest; e.GuestAt = e.Stamp; e.Fresh.Clear(); e.First = null; e.Select(); e.Seek(0); e.Refresh(); }
    }
    public sealed partial class Ed
    {
        /// <summary>0 내 프로젝트 · 1 샘플 · 2 따라 하기. 샘플은 손대지 않았으면 저장을 묻지 않는다</summary>
        public int Guest; public long GuestAt; public void Refresh() => Fire(); public event Action<string> Did;
    }
}
