// 시험용 명령: 트랙 · 자막 · 소리 · 전환 · 색
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NowKit;

namespace EditNow
{
    static partial class Script
    {
        static partial void MoreX(Ed e, string c, List<string> w, ref bool ok)
        {
            ok = true; double D(string s) => double.Parse(s, CultureInfo.InvariantCulture); long T(string s) => e.P.Snap((long)Math.Round(D(s) * En.TPS)); Clip M(string s) => e.P.Main.Clips[int.Parse(s)]; Clip O(string s) { var q = s.Split(':'); var t = e.P.Tracks.Where(x => x != e.P.Main).ToList()[int.Parse(q[0])]; return t.Clips[int.Parse(q[1])]; } Clip Any(string s) => s.Contains(":") ? O(s) : M(s);
            switch (c)
            {
                case "subs": Console.WriteLine("SUBS " + e.AddSubs(Subs.Read(w[0]))); break; case "subout": Subs.Write(e.P, w[0]); break; case "title": { var t = e.AddTitle(w[0].Replace("\\n", "\n")); if (w.Count > 1) t.Dur = T(w[1]); e.Push(); break; }
                case "speed": e.Do("s", () => e.SetSpeed(Any(w[0]), D(w[1]))); break; case "rev": e.Do("r", () => Any(w[0]).Rev = true); break; case "trans": e.SetTrans(Any(w[0]), w[1], T(w[2])); break; case "vol": e.Do("v", () => Any(w[0]).Vol.V = Inspector.Lin(D(w[1]))); break; case "fade": e.Do("f", () => { var x = Any(w[0]); x.AIn = T(w[1]); x.AOut = T(w[2]); }); break; case "vfade": e.Do("f", () => { var x = Any(w[0]); x.VIn = T(w[1]); x.VOut = T(w[2]); }); break; case "mute": e.Do("m", () => Any(w[0]).Mute = true); break; case "detach": e.DetachAudio(Any(w[0])); break;
                case "color": e.Do("c", () => { var f = e.ColorFx(Any(w[0]), true); for (int i = 1; i + 1 < w.Count; i += 2) f.Par[w[i]].V = D(w[i + 1]); }); break; case "pos": e.Do("p", () => { var x = Any(w[0]); x.Scale.V = D(w[1]); x.X.V = D(w[2]); x.Y.V = D(w[3]); }); break; case "opacity": e.Do("o", () => Any(w[0]).Opacity.V = D(w[1])); break;
                case "put": { var m = e.Import(w[0], out string er); if (m == null) throw new Exception(er); e.PutAt(new List<Media> { m }, T(w[1]), null); break; } case "len": e.Do("l", () => { var x = Any(w[0]); long d = T(w[1]); if (e.TrackOf(x) == e.P.Main) e.TrimRaw(x, false, d - x.Dur); else x.Dur = d; }); break; case "lift": e.MoveFree(M(w[0]), M(w[0]).Start, null); break; case "drop": e.ToMain(O(w[0]), int.Parse(w[1])); break;
                case "zoom": e.ZoomTo(Any(w[0]), T(w[1]), D(w[2]), new System.Drawing.RectangleF((float)D(w[3]), (float)D(w[4]), (float)D(w[5]), (float)D(w[5]))); break; case "zoomout": e.MoveTo(Any(w[0]), T(w[1]), D(w[2]), 1, 0, 0); break; case "crop": e.Do("c", () => { var x = Any(w[0]); for (int i = 0; i < 4; i++) x.Crop[i] = D(w[i + 1]); }); break;
                case "track": { var t = w[0] == "main" ? e.P.Main : e.P.Tracks.Where(x => x != e.P.Main).ToList()[int.Parse(w[0])]; e.Do("t", () => { if (w[1] == "vol") t.Vol.V = Inspector.Lin(D(w[2])); else if (w[1] == "pan") t.Pan.V = D(w[2]); else if (w[1] == "mute") t.Mute = true; else if (w[1] == "solo") t.Solo = true; else if (w[1] == "hide") t.Hide = true; else throw new Exception(w[1]); }); break; } case "master": e.Do("t", () => e.P.Master = Inspector.Lin(D(w[0]))); break;
                case "tracks": { string got = string.Join(" ", e.P.Tracks.Select(t => (t == e.P.Main ? "M" : t.Role == "sub" ? "S" : t.Video ? "V" : "A") + "[" + string.Join(",", t.Clips.Select(x => e.P.FrameAt(x.Start + e.P.Frame / 20) + "+" + e.P.FrameAt(x.Dur + e.P.Frame / 20))) + "]")), want = string.Join(" ", w); if (got != want) throw new Exception(got + "   기대 " + want); Console.WriteLine("ok   " + got); break; }
                case "needs": if (e.P.Needs().ToString() != w[0]) throw new Exception("" + e.P.Needs()); break; case "fxcheck": foreach (var f in FxCat.All) { string er = Shade(f.Id); Console.WriteLine((er == "" ? "ok   " : "FAIL ") + f.Id + " " + f.Name + " " + er); if (er != "") throw new Exception(er); } break;
                default: ok = false; break;
            }
        }
        /// <summary>효과가 이 GPU 에서 컴파일되는지: 한 장을 그려 보고 오류 글을 읽는다</summary>
        static string Shade(string id)
        {
            var p = new Project { W = 64, H = 64 }; var k = new Clip { Id = p.NextId++, Type = "color", Color = 0xFF808080, Dur = En.TPS }; if (FxCat.Get(id).Kind == "transition") { k.TIn = id; k.TInDur = En.TPS; } else k.Fx.Add(FxCat.Make(id)); p.Main.Clips.Add(k); IntPtr h = En.en_open(MiniJson.Write(MiniJson.O("fxDir", En.FxDirs))); if (h == IntPtr.Zero) return En.Error; var g = System.Runtime.InteropServices.Marshal.AllocHGlobal(64 * 64 * 4); try { En.en_timeline(h, p.ToJson(true)); int r = En.en_frame(h, En.TPS / 2, 64, 64, g); return r != 0 ? "그리기 실패 " + r : En.FxError(h, id); } finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(g); En.en_close(h); }
        }
    }
}
