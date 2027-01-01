// 화질 · 프레임 올리기와 가변 프레임: 이 컴퓨터에서 되는 것, 엔진에 넘길 값, 한 장면 견주기, 잠깐 만들어 재 보기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using NowKit;

namespace EditNow
{
    public static class Enh
    {
        static object _info; static readonly object _l = new object();
        /// <summary>엔진이 알려 준 것 (처음 한 번만 물어본다: 그래픽 장치를 여는 데 잠깐 걸린다)</summary>
        public static object Info { get { lock (_l) return _info ?? (_info = En.Ai() ?? new Dictionary<string, object>()); } }
        static string Gpu(string k) { var l = MiniJson.Arr(MiniJson.Get(Info, "gpus")); return l == null || l.Count == 0 ? null : MiniJson.Str(l[0], k); }
        public static bool Lib => MiniJson.Bool(Info, false, "lib"); public static bool Models => (MiniJson.Arr(MiniJson.Get(Info, "missing"))?.Count ?? 9) == 0; public static bool Card => Gpu("name") != null;
        /// <summary>그래픽 카드 길 (Direct3D). 리눅스판에는 없다. 그래픽 카드가 없으면 Windows 가 CPU 로 흉내 내므로 느려도 된다</summary>
        public static bool Fast => MiniJson.Bool(Info, false, "fast"); public static bool Ai => Test != 1 && Lib && Models && Card; public static string CardName => Gpu("name") ?? "";
        /// <summary>시험: 1 = AI 를 못 쓰는 컴퓨터인 척</summary>
        public static int Test;
        /// <summary>AI 를 쓸 수 없는 까닭. 되면 null</summary>
        public static string Why => Ai ? null : Test == 1 || !Lib || !Models ? I18n.T("AI 파일(engine 폴더의 CutSmith.AI.dll 과 ai)이 없습니다. CutSmith 를 다시 설치하면 생깁니다.") : I18n.T("Vulkan 을 쓸 수 있는 그래픽 카드를 찾지 못했습니다. 그래픽 드라이버가 오래되었거나 원격 · 가상 컴퓨터일 수 있습니다.");
        /// <summary>엔진이 준 까닭(짧은 표시)을 사람이 읽을 말로</summary>
        public static string Said(string s) => s == null ? null : s.StartsWith("AI_MEMORY") ? I18n.T("그래픽 메모리가 모자랍니다. 그래픽 카드를 쓰는 다른 프로그램(게임 · 브라우저)을 닫거나, 크기를 줄이거나, 다른 방법을 골라 주세요.") : s.StartsWith("AI_LOST") ? I18n.T("작업 도중 그래픽 카드가 응답하지 않아 멈췄습니다. 만들던 파일은 지웠고 원본은 그대로입니다. 다시 해 보고, 또 그러면 다른 방법을 골라 주세요.") : s.StartsWith("AI_MISSING") ? I18n.T("AI 파일(engine 폴더의 CutSmith.AI.dll 과 ai)이 없습니다. CutSmith 를 다시 설치하면 생깁니다.") : s.StartsWith("AI_NOGPU") ? I18n.T("Vulkan 을 쓸 수 있는 그래픽 카드를 찾지 못했습니다. 그래픽 드라이버가 오래되었거나 원격 · 가상 컴퓨터일 수 있습니다.") : null;
        public static readonly string[] Ups = { "", "fast", "ai" }, Kinds = { "natural", "anime", "faithful" }, Vfrs = { "", "drop", "motion", "list", "source" };
        /// <summary>고른 세기(0 약하게 · .5 보통 · 1 강하게)를 모델의 값으로. 세게 지울수록 벽 · 나무 · 피부의 질감이 그림처럼 뭉개지므로 보통도 약한 쪽에 둔다 (견준 값은 docs/AI.md)</summary>
        public static double Level(double c) => c < .25 ? 0 : c < .75 ? .25 : .8;
        /// <summary>압축이 심한 영상인가: 한 점에 쓴 비트 수로 어림한다</summary>
        public static bool Crushed(Media m) { try { double s = m.Dur / (double)En.TPS, px = m.W * (double)m.H * m.Fn / Math.Max(1, m.Fd); return s > 0 && px > 0 && new FileInfo(m.Path).Length * 8.0 / s / px < .12; } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException || x is ArgumentException) { return false; } }
        /// <summary>구간마다 정한 속도: 0:00-0:10=60, 1:20-2:00=15</summary>
        public static List<double[]> Parts(string t, out string bad)
        {
            bad = null; var l = new List<double[]>(); foreach (var x in (t ?? "").Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { string q = x.Trim(); if (q == "") continue; int e = q.LastIndexOf('='), d = q.IndexOf('-'); double a, b; if (e < 0 || d < 0 || d > e || (a = Sec(q.Substring(0, d))) < 0 || (b = Sec(q.Substring(d + 1, e - d - 1))) <= a || !ConvSpec.Rate(q.Substring(e + 1), out int fn, out int fd)) { bad = I18n.F("이 구간을 이해하지 못했습니다: {0}", q); return l; } l.Add(new[] { a, b, fn, fd }); }
            l.Sort((a, b) => a[0].CompareTo(b[0])); for (int i = 1; i < l.Count; i++) if (l[i][0] < l[i - 1][1] - 1e-6) { bad = I18n.T("구간이 서로 겹칩니다."); break; } return l;
        }
        static double Sec(string t) { double s = 0; foreach (var p in t.Trim().Split(':')) { if (!double.TryParse(p.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)) return -1; s = s * 60 + v; } return s; }
        /// <summary>클립마다 정한 프레임 속도를 구간으로. 위 트랙이 먼저</summary>
        public static List<double[]> ClipParts(Project p) { var l = new List<double[]>(); foreach (var c in p.Tracks.Where(t => t.Video && !t.Hide).Reverse().SelectMany(t => t.Clips).Where(c => c.Vr > 0)) { double a = c.Start / (double)En.TPS, b = (c.Start + c.Dur) / (double)En.TPS; if (l.Any(x => x[0] < b - 1e-6 && x[1] > a + 1e-6)) continue; ConvSpec.Rate(c.Vr.ToString(CultureInfo.InvariantCulture), out int fn, out int fd); l.Add(new[] { a, b, fn, fd }); } return l; }
        /// <summary>엔진에 넘길 "vfr" 조각. k: 시간을 나누는 빠르기 (변환에서 빠르기를 바꿀 때), off: 구간의 처음(초)</summary>
        public static string Vfr(string mode, double min, int sens, List<double[]> parts, double k = 1, double off = 0)
        {
            if (string.IsNullOrEmpty(mode)) return ""; var c = CultureInfo.InvariantCulture; var s = new StringBuilder(",\"vfr\":{\"mode\":\"" + (mode == "clips" ? "list" : mode) + "\",\"min\":" + min.ToString(c) + ",\"sens\":" + sens); if (parts != null) { s.Append(",\"list\":["); bool first = true; foreach (var x in parts) { double a = Math.Max(0, (x[0] - off) / k), b = (x[1] - off) / k; if (b <= 0) continue; if (!first) s.Append(','); first = false; s.Append("{\"a\":" + ((long)(a * En.TPS)).ToString(c) + ",\"b\":" + ((long)(b * En.TPS)).ToString(c) + ",\"fn\":" + (int)x[2] + ",\"fd\":" + (int)x[3] + "}"); } s.Append(']'); } return s.Append('}').ToString();
        }
        /// <summary>한 장면을 지금까지의 방식과 새 방식으로. 실패하면 까닭</summary>
        public static string Shot(ConvPlan p, long at, out Bitmap before, out Bitmap after, out object info)
        {
            before = after = null; info = null; string t; try { t = Conv.Temp(p.TempDir, p.M.Path, ".raw", p.W * (double)p.H * 8 / 1e6); } catch (IOException x) { return x.Message; } try
            {
                var o = p.Opt(t); o.More += ",\"at\":" + Math.Max(0, (long)((at - p.A) / p.K)).ToString(CultureInfo.InvariantCulture); string j = o.Json(null); if (En.Job("shot", j, null, out info) != 0) return Said(info as string) ?? info as string ?? I18n.T("견줄 그림을 만들지 못했습니다."); int w = (int)MiniJson.Num(info, 0, "w"), h = (int)MiniJson.Num(info, 0, "h"); var d = File.ReadAllBytes(t); if (w < 2 || h < 2 || d.Length != w * (long)h * 8) return I18n.T("견줄 그림을 만들지 못했습니다."); before = Bmp(d, 0, w, h); after = Bmp(d, w * h * 4, w, h); return null;
            }
            catch (Exception x) when (x is IOException || x is OutOfMemoryException || x is UnauthorizedAccessException) { info = null; return x.Message; } finally { try { File.Delete(t); } catch { } }
        }
        static Bitmap Bmp(byte[] d, int at, int w, int h) { var b = new Bitmap(w, h, PixelFormat.Format32bppRgb); var k = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat); for (int y = 0; y < h; y++) Marshal.Copy(d, at + y * w * 4, k.Scan0 + y * k.Stride, w * 4); b.UnlockBits(k); return b; }
    }
    /// <summary>잠깐 만들어 본 결과: 초당 장 수 · 전체에 걸릴 시간(초) · 파일 크기(MB)</summary>
    public sealed class TryOut { public double Fps, Sec, MB; public long Written, Frames; public string Err; }
    public sealed partial class ConvPlan
    {
        /// <summary>가운데쯤의 짧은 토막을 실제 설정 그대로 두 번(짧게 · 길게) 만들어, 준비하는 시간과 만드는 시간을 나누어 잰다</summary>
        static readonly HashSet<string> Warm = new HashSet<string>();
        public TryOut Try(Func<double, string, bool> pr, bool quick = false)
        {
            var r = new TryOut(); long len = (long)((B - A) / K), fr = En.TPS * (long)Fd / Fn; double area = W * (double)H; int n2 = S.Up == "ai" ? (area > 4e6 ? 16 : 30) : How == 3 ? 24 : 90; if (quick) n2 = Math.Max(8, n2 / 3); int n1 = Math.Max(4, n2 / 5); double T(int n, out long by, out object inf, out int rc)
            {
                string t = Conv.Temp(TempDir, M.Path, "." + Cont, Math.Max(20, W * (double)H * n * 1.5 / 1e6 / 4)); by = 0; try { var o = Opt(t); o.ACodec = "none"; o.More = NoCopy(o.More); long d = Math.Min(len, fr * n); o.Start = Math.Max(0, Math.Min(len * 2 / 5, len - d)) / fr * fr; o.End = Math.Min(len, o.Start + d); var w = System.Diagnostics.Stopwatch.StartNew(); rc = o.Run(null, pr, out inf); double s = w.Elapsed.TotalSeconds; if (rc == 0) by = new FileInfo(t).Length; return s; } finally { try { File.Delete(t); } catch { } }
            }
            long total = Math.Max(1, len / fr); if (total <= n2 * 2) { n2 = (int)Math.Max(2, total / 2); n1 = Math.Max(1, n2 / 3); }
            // 처음 한 번은 모델 · 셰이더를 올리느라 더 걸린다. 그것이 짧은 쪽에 섞이면 한 장에 걸리는 시간이 거의 0 으로 나오므로, 한 번 헛돌린 뒤 잰다
            if (Ai || Gpu) { string wk = S.Up + S.How + S.Kind + W + "x" + H + M.Path; bool cold; lock (Warm) cold = !Warm.Contains(wk); if (cold) { T(n1, out _, out var iw, out int rcw); if (rcw != 0) { r.Err = rcw == 1 ? "" : ExportOpt.Fail(iw); return r; } lock (Warm) Warm.Add(wk); } }
            double a = T(n1, out _, out var i0, out int rc0); if (rc0 != 0) { r.Err = rc0 == 1 ? "" : ExportOpt.Fail(i0); return r; } double b; long bytes; object i1;
            // 두 토막의 차이가 몇 초는 되어야 잠깐의 끊김에 흔들리지 않는다. 셰이더는 뒤쪽 장면에서 처음 쓰이기도 하므로 마지막 길이는 두 번 만들어 빠른 쪽을 쓴다
            bool Far(double x) => x - a > (quick ? 1 : 2.5) || n2 >= total / 2 || n2 >= 300;
            for (; ; n2 = (int)Math.Min(Math.Max(n2 + 1, total / 2), n2 * 3L)) { b = T(n2, out bytes, out i1, out int rc1); if (rc1 == 0 && (Ai || Gpu) && Far(b)) b = Math.Min(b, T(n2, out bytes, out i1, out rc1)); if (rc1 != 0) { r.Err = rc1 == 1 ? "" : ExportOpt.Fail(i1); return r; } if (Far(b)) break; }
            double per = (b - a) / Math.Max(1, n2 - n1); if (per < b / n2 * .3) per = b / n2; double start = Math.Max(0, a - per * n1); r.Frames = total; r.Fps = 1 / per; r.Sec = start + per * total; r.Written = (long)MiniJson.Num(i1, n2, "written"); r.MB = bytes / 1e6 * total / n2 + Sec * 256 / 8000; return r;
        }
        /// <summary>똑같은 화면이 차지하는 비율(0~1). 모르면 -1. 영상 곳곳의 짧은 토막을 훑는다</summary>
        public double Repeats(Func<double, string, bool> pr) { var q = Copy_(); var o = q.Opt("none.mp4"); o.W = Math.Min(W, 1280) & ~1; o.H = (int)Math.Round(H * (o.W / (double)W) / 2) * 2; if (En.Job("repeat", o.Json(null), pr, out var i) != 0) return -1; double n = MiniJson.Num(i, 0, "checked"); return n < 1 ? 0 : MiniJson.Num(i, 0, "repeated") / n; }
        ConvPlan Copy_() { var s = S.Copy(); s.Vfr = s.Up = ""; s.How = 1; s.Fn = 0; return Make(M, s, Part ? A : 0, Part ? B : 0); }
        /// <summary>빼서 얻는 것을 말로</summary>
        public static string RepeatSaid(double r) => r < 0 ? "" : r < .02 ? I18n.T("살펴보니 이 영상에는 똑같은 화면이 거의 없습니다. 이 방법으로는 파일이 줄지 않습니다.") : r < .15 ? I18n.F("살펴보니 똑같은 화면이 약 {0}% 입니다. 조금만 줄어듭니다.", Math.Round(r * 100)) : I18n.F("살펴보니 똑같은 화면이 약 {0}% 입니다.", Math.Round(r * 100));
        static string NoCopy(string m) { int i = m.IndexOf(",\"acopy\":", StringComparison.Ordinal); if (i < 0) return m; int j = m.IndexOf(",\"vfr\":", i, StringComparison.Ordinal); return m.Substring(0, i) + (j < 0 ? "" : m.Substring(j)); }
        /// <summary>같은 결과를 다른 방법으로: ai · fast · "" (지금까지의 방식)</summary>
        public ConvPlan With(string way) { var s = S.Copy(); Way(s, way, Up || Clean, Rate); var q = Make(M, s, Part ? A : 0, Part ? B : 0); q.TempDir = TempDir; return q; }
        /// <summary>화질과 프레임의 방법을 한꺼번에</summary>
        public static void Way(ConvSpec s, string way, bool up, bool rate) { if (way == "fast" && !Enh.Fast) way = ""; s.Up = way; if (way != "") s.Fast = false; s.How = way == "ai" ? 6 : way == "fast" ? 5 : 3; }
        /// <summary>몇 초 걸릴지를 말로</summary>
        public static string Took(double s) => s < 90 ? I18n.F("{0}초", Math.Max(1, Math.Ceiling(s / 5) * 5)) : s < 5400 ? I18n.F("{0}분", Math.Ceiling(s / 60)) : I18n.F("{0}시간", (s / 3600).ToString("0.#"));
    }
}
