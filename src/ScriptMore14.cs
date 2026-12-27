// 시험용 명령: 1.14 의 기능
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NowKit;

namespace EditNow
{
    static partial class Script
    {
        /// <summary>모르는 명령이면 false</summary>
        static bool More14(Ed e, string c, List<string> w, Func<string, Clip> Any)
        {
            double D(string s) => double.Parse(s, CultureInfo.InvariantCulture); string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture); switch (c)
            {
                case "look": { var k = e.AddTemplate(int.Parse(w[0])); if (w.Count > 1) e.Do("t", () => k.Text.Text = w[1].Replace("\\n", "\n")); return true; }
                case "conv": { var k = w[0] == "all" ? null : Any(w[0]); var md = k == null ? e.P.Media[0] : e.P.MediaOf(k); var sp = new ConvSpec { Fit = int.Parse(w[3]), How = int.Parse(w[4]), Encoder = "sw" }; if (w[1] == "match") sp = sp.To(e.P); else { if (w[1] != "-") ConvSpec.Size(w[1], md, out sp.W, out sp.H); if (w[2] != "-") ConvSpec.Rate(w[2], out sp.Fn, out sp.Fd); } long a = w.Count > 6 ? (long)(D(w[6]) * En.TPS) : 0, b = w.Count > 7 ? (long)(D(w[7]) * En.TPS) : 0; var cp = ConvPlan.Make(md, sp, a, b); string to = cp.NameIn(System.IO.Path.GetFullPath(w[5])); int r = cp.Opt(to).Run(e, (p, i) => true, out var inf); if (r != 0) throw new Exception(inf as string); Console.WriteLine("CONV " + e.UseConverted(cp, to, k == null ? null : new[] { k.Id }, out _) + " " + MiniJson.Write(inf)); return true; }
                case "orig": Console.WriteLine("ORIG " + e.UseOriginal(e.P.Seqs.SelectMany(q => q.Clips).ToList(), out string oe) + " " + oe); return true;
                case "clips": Console.WriteLine("CLIPS " + string.Join(" ", e.P.Seqs.SelectMany(q => q.Clips).Select(x => F(x.Start / (double)En.TPS) + ":" + F(x.Dur / (double)En.TPS) + ":" + F(x.In / (double)En.TPS) + ":" + x.Speed.ToString("0.####", CultureInfo.InvariantCulture) + ":" + x.Media + ":" + string.Join(",", x.Opacity.K?.Select(q => F(q.T / (double)En.TPS)) ?? new string[0])))); return true;
                case "looks": Console.WriteLine("LOOKS " + (Ed.Titles.Length + TitleLooks.All.Length)); return true;
                case "dress": Console.WriteLine("DRESS " + e.Dress(w[0])); return true; case "keep": { var k = e.KeepLook(w[0]); Console.WriteLine("KEEP " + (k == null ? "-" : k.Clips.Count.ToString())); return true; } case "own": Console.WriteLine("OWN " + e.AddOwn(OwnLook.All.First(x => x.Name == w[0]).Id).Count); return true;
                case "motion": e.Do("m", () => Ed.PutMove(Any(w[0]), w[1] == "in", int.Parse(w[2]), D(w[3]))); return true;
                case "beatmap": { var b = e.FindBeats(e.BeatSource()); Console.WriteLine("BEATS " + F(b.Bpm) + " " + b.Strong + " " + b.At.Count + " " + string.Join(" ", b.At.Take(12).Select(t => F(t / (double)En.TPS)))); return true; }
                case "tobeat": Console.WriteLine("TOBEAT " + e.CutToBeat(e.FindBeats(e.BeatSource()), int.Parse(w[0]), int.Parse(w[1]))); return true;
                case "cliplufs": Console.WriteLine("CLIPLUFS " + string.Join(" ", w.Select(x => F(e.LufsOf(Any(x), out _))))); return true;
                case "loudto": { var p = e.LoudPlan(w[0] == "mid" ? double.NaN : D(w[0]), f => true, out int q, out int h); Console.WriteLine("LOUD " + e.PutLoud(p) + " " + q + " " + h); return true; }
                case "takefrom": { var q = Project.Load(w[0]); Console.WriteLine("TAKE " + e.TakeFrom(q, w.Skip(2).Select(int.Parse).ToList(), int.Parse(w[1]))); return true; }
                case "pip": Console.WriteLine("PIP " + e.Pip(int.Parse(w[0]))); return true; case "swap": Console.WriteLine("SWAP " + e.SwapClips()); return true; case "safe": e.OpenPlayer(); e.SetSafe(int.Parse(w[0])); return true;
                case "fill": { var k = e.FillIn(e.P.Media.First(m => m.Id == int.Parse(w[0])), (long)(D(w[1]) * En.TPS), (long)(D(w[2]) * En.TPS)); Console.WriteLine("FILL " + (k == null ? "-" : k.Speed.ToString("0.###", CultureInfo.InvariantCulture))); return true; }
                case "findrep": Console.WriteLine("REPLACED " + e.ReplaceText(e.FindText(w[0], w.Contains("--cs"), w.Contains("--all")), w[1])); return true; case "clipnote": e.SetNote(w[0]); return true; case "tint": e.SetTint(int.Parse(w[0])); return true; case "notes": Console.WriteLine("NOTES " + string.Join("|", e.Notes.Select(x => x.Note))); return true;
                case "selany": e.Select(w.Select(x => Any(x).Id).ToArray()); return true; case "texts": Console.WriteLine("TEXTS " + string.Join("|", e.P.Seqs.SelectMany(q => q.Clips).Where(x => x.Type == "title").Select(x => x.Text.Text.Replace("\n", "/") + (x.Text.Timed ? "*" + string.Join(",", x.Text.WT.Select(z => z[0])) : "")))); return true;
                case "undocount": Console.WriteLine("UNDOS " + e.H.Count); return true; case "ver": Console.WriteLine("VER " + MiniJson.Num(MiniJson.Parse(e.P.ToJson()), 0, "enow") + " " + e.P.Needs()); return true;
            }
            return false;
        }
    }
}
