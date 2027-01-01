// 내보내기: 원본 그대로(키프레임 · 스마트 컷) 또는 다시 인코딩
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>내보내기 설정. 화면과 명령줄이 같이 쓴다</summary>
    public sealed class ExportOpt
    {
        public string Mode = "encode", Out, Container = "mp4", VCodec = "h264", Encoder = "auto", ACodec = "aac"; public bool Ten, Alpha, Subs, Chaps; public double TargetMB; public int Q = 60, Kbps, Speed = 1, W, H, Fn, Fd, AKbps = 192; public long Start, End; public int Crf; public string More = ""; public Project Pj;   // Pj: 비율을 바꾼 사본처럼, 지금 편집 대신 내보낼 프로젝트
        public static readonly string[] Conts = { "mp4", "mkv", "mov", "webm" };
        /// <summary>목표 용량(MB)에서 거꾸로 계산한 영상 비트레이트. 그릇과 오차 몫으로 4% 를 남긴다</summary>
        int Rate(Ed e) { if (TargetMB <= 0) return Kbps; double s = Math.Max(.5, ((End > 0 ? End : (Pj ?? e.P).Dur) - Start) / (double)En.TPS); return (int)Math.Max(60, TargetMB * 8000 * .96 / s - (ACodec == "none" ? 0 : AKbps)); }
        static string SubJson(Project p) { var b = new System.Text.StringBuilder("["); foreach (var c in EditNow.Subs.Of(p)) { J.Next(b); b.Append('{'); J.Int(b, "a", c.Start, -1); J.Int(b, "b", c.End); J.Str(b, "t", c.Text.Text); b.Append('}'); } return b.Append(']').ToString(); }
        /// <summary>표시를 챕터로. 첫 표시 앞은 '시작' 으로 채운다</summary>
        static string ChapJson(Project p, long a, long b) { var l = p.Markers.Where(m => m.T > a - p.Frame / 2 && m.T < b - p.Frame / 2).OrderBy(m => m.T).Select((m, i) => new KeyValuePair<long, string>(Math.Max(a, m.T), m.Name != "" ? m.Name : I18n.F("표시 {0}", i + 1))).ToList(); if (l.Count == 0) return "[]"; if (l[0].Key > a + p.Frame) l.Insert(0, new KeyValuePair<long, string>(a, I18n.T("시작"))); var s = new System.Text.StringBuilder("["); foreach (var x in l) { J.Next(s); s.Append('{'); J.Int(s, "t", x.Key, -1); J.Str(s, "title", x.Value); s.Append('}'); } return s.Append(']').ToString(); }
        public string Json(Ed e) => Mode == "encode"
            ? "{\"timeline\":" + (Pj ?? e.P).ToJson(true) + (Subs ? ",\"subs\":" + SubJson(Pj ?? e.P) : "") + (Chaps ? ",\"chapters\":" + ChapJson(Pj ?? e.P, Start, End > 0 ? End : (Pj ?? e.P).Dur) : "") + "," + MiniJson.Write(MiniJson.O("out", Out, "container", Container, "vcodec", VCodec, "encoder", Encoder, "ten", Ten, "q", Crf > 0 ? (double)Crf : Math.Round(38 - .28 * Q), "kbps", (double)Rate(e), "alpha", Alpha && VCodec == "prores", "speed", (double)Speed, "w", (double)(W > 0 ? W : (Pj ?? e.P).W), "h", (double)(H > 0 ? H : (Pj ?? e.P).H), "fn", (double)(Fn > 0 ? Fn : (Pj ?? e.P).Fn), "fd", (double)(Fd > 0 ? Fd : (Pj ?? e.P).Fd), "acodec", ACodec, "akbps", (double)AKbps, "start", (double)Start, "end", (double)(End > 0 ? End : (Pj ?? e.P).Dur), "cacheDir", En.FxCacheDir, "fxDir", En.FxDirs, "hq", true)).Substring(1).TrimEnd('}') + More + "}"
            : MiniJson.Write(MiniJson.O("segs", e.LosslessSegs(), "mode", Mode, "out", Out, "container", Container));
        public int Run(Ed e, Func<double, string, bool> prog, out object info) { string j = Json(e); int r = En.Job(Mode == "encode" ? "export" : "lossless", j, prog, out info); if (r < 0) Kit.Log("내보내기 실패 " + r + ": " + info); return r; }
        /// <summary>무손실일 때 원본에 맞는 그릇</summary>
        public static string LosslessExt(Ed e) { var m = e.P.MediaOf(e.P.Main.Clips[0]); string x = Path.GetExtension(m.Path).TrimStart('.').ToLowerInvariant(); if (x == "m4v" || x == "3gp") x = "mp4"; if (x == "m2ts" || x == "mts") x = "ts"; return new[] { "mp4", "mkv", "mov", "webm", "ts" }.Contains(x) ? x : "mkv"; }
        public static string Fail(object info) { string s = info as string ?? ""; var ai = Enh.Said(s); if (ai != null) return ai; if (s.Contains("No space left") || s.Contains("(112)")) return I18n.T("저장할 곳에 남은 공간이 없습니다. 자리를 만들거나 다른 폴더를 고르세요. 전에 있던 파일은 그대로입니다."); if (s.Contains("Permission denied") || s.Contains("Read-only")) return I18n.T("이 폴더에는 저장할 수 없습니다. 다른 폴더를 고르세요.") + "\n" + s; return s.StartsWith("INCOMPAT:") ? I18n.F("원본들의 형식이 서로 달라 그대로 이을 수 없습니다 ({0}). '다시 인코딩' 으로 내보내 주세요.", I18n.T(s.Substring(9))) : s; }
    }
    static class BtnX { public static void PerformClickX(this TButton b) { if (b.Enabled) typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(b, new object[] { EventArgs.Empty }); } }
}
