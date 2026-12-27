// 변환: 영상의 크기 · 비율 · 프레임 속도를 바꾼 새 파일을 만든다. 프로젝트에 맞추거나 직접 고른 값으로.
// 새 길을 만들지 않는다: 클립 하나짜리 프로젝트를 만들어 내보내기(ExportOpt)에 넘기므로 회전 · 화소 비율 · 들쭉날쭉한 프레임 · HDR 이 앱에서 보이는 그대로 바뀐다
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace EditNow
{
    /// <summary>어떻게 바꿀지. 0 은 원본 그대로</summary>
    public sealed class ConvSpec
    {
        public int W, H, Fn, Fd = 1, Fit, How = 1, Quality; public double PX, PY; public bool Fast; public string Encoder = "auto";   // Fit: 0 여백 · 1 채우고 자르기 · 2 늘리기 · 3 흐린 배경, How: 1 가까운 장면 · 2 섞기 · 3 움직임 보간 · 4 빠르기 바꾸기, Quality: 0 눈으로 구분 안 됨 · 1 작게 · 2 ProRes, PX · PY: 채울 때 보일 곳 (-1 왼쪽/위 ~ 1)
        public ConvSpec Copy() => (ConvSpec)MemberwiseClone(); public ConvSpec To(Project p) { var s = Copy(); s.W = p.W; s.H = p.H; s.Fn = p.Fn; s.Fd = p.Fd; return s; }
        /// <summary>29.97 처럼 적은 값을 방송 규격의 분수로</summary>
        public static bool Rate(string t, out int fn, out int fd)
        {
            fn = 0; fd = 1; t = (t ?? "").Trim().ToLowerInvariant().Replace("fps", "").Trim(); var q = t.Split('/'); if (q.Length == 2 && int.TryParse(q[0], out fn) && int.TryParse(q[1], out fd) && fd > 0 && fn / (double)fd >= 1 && fn / (double)fd <= 240) return true; fn = 0; fd = 1;
            if (!double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || !(v >= 1 && v <= 240)) return false; foreach (int b in new[] { 24, 30, 48, 60, 120, 240 }) if (Math.Abs(v - b * 1000 / 1001.0) < .006) { fn = b * 1000; fd = 1001; return true; } fn = (int)Math.Round(v * 1000); fd = 1000; for (int a = fn, c = fd; ;) { int r = a % c; if (r == 0) { fn /= c; fd /= c; return true; } a = c; c = r; }
        }
        /// <summary>1080p · 1920x1080 · 1920x (높이는 비율대로) 를 읽는다</summary>
        public static bool Size(string t, Media m, out int w, out int h)
        {
            w = h = 0; t = (t ?? "").Trim().ToLowerInvariant().Replace('×', 'x'); double a = m == null || m.H <= 0 ? 16 / 9.0 : m.W / (double)m.H; int E(double v) => Math.Max(16, Math.Min(8192, (int)Math.Round(v / 2) * 2)); if (t == "4k") t = "2160p"; if (t == "vertical") t = "1080x1920"; if (t == "square") t = "1080x1080";
            if (t.EndsWith("p") && int.TryParse(t.TrimEnd('p'), out int s) && s >= 16) { if (a >= 1) { h = E(s); w = E(s * a); } else { w = E(s); h = E(s / a); } return true; }
            var q = t.Split('x'); if (q.Length != 2) return false; int.TryParse(q[0], out int x); int.TryParse(q[1], out int y); if (x < 16 && y < 16 || x > 8192 || y > 8192) return false; w = E(x >= 16 ? x : y * a); h = E(y >= 16 ? y : x / a); return true;
        }
    }
    /// <summary>한 파일을 실제로 어떻게 바꿀지, 무엇이 달라지는지</summary>
    public sealed class ConvPlan
    {
        public Media M; public ConvSpec S; public int W, H, Fn, Fd, How, RW, RH, SFn, SFd; public double K = 1, EstMB; public long A, B, VEnd; public bool Size, Shape, Rate, Uneven, Turn, Hdr, Up, Filter, Ten, Alpha, Part; public string Cont = "mp4", VCodec = "h264";
        public bool None => !Size && !Rate && !Uneven && !Turn && !Hdr; public double Fps => Fn / (double)Fd; public double SFps => SFn / (double)SFd; public double Sec => (B - A) / K / En.TPS; public long Frames => Math.Max(1, (long)Math.Round(Sec * Fps));
        static readonly Dictionary<string, double[]> _x = new Dictionary<string, double[]>(StringComparer.Ordinal);
        /// <summary>화소 비율과 그림이 끝나는 시각 (Media 에는 적지 않는 것)</summary>
        static double[] Extra(Media m) { lock (_x) if (_x.TryGetValue(m.Path, out var r)) return r; var o = En.Probe(m.Path); var q = new[] { MiniJson.Num(MiniJson.Get(o, "video"), 1, "par"), MiniJson.Num(o, 0, "vdur") }; if (o != null) lock (_x) { if (_x.Count > 500) _x.Clear(); _x[m.Path] = q; } return q; }
        public static ConvPlan Make(Media m, ConvSpec s, long a = 0, long b = 0)
        {
            var p = new ConvPlan { M = m, S = s, SFn = Math.Max(1, m.Fn), SFd = Math.Max(1, m.Fd) }; int sw = Math.Max(2, m.W), sh = Math.Max(2, m.H); int Ev(double v) => Math.Max(16, (int)Math.Round(v / 2) * 2); p.W = s.W > 0 ? s.W & ~1 : Ev(sw); p.H = s.H > 0 ? s.H & ~1 : Ev(sh); p.Fn = s.Fn > 0 ? s.Fn : p.SFn; p.Fd = s.Fn > 0 ? Math.Max(1, s.Fd) : p.SFd; var x = Extra(m);
            p.Size = Math.Abs(p.W - sw) > 1 || Math.Abs(p.H - sh) > 1; p.Shape = p.Size && Math.Abs(p.W / (double)p.H / (sw / (double)sh) - 1) > .004; double r = p.Fps / p.SFps; p.Rate = Math.Abs(r - 1) > .0002; p.Uneven = m.Vfr; p.Turn = m.Rot % 360 != 0 || Math.Abs(x[0] - 1) > .001; p.Hdr = m.Hdr;
            string px = m.Pix ?? ""; p.Alpha = px.Contains("yuva") || px.Contains("rgba") || px.Contains("bgra") || px.Contains("argb") || px.Contains("abgr") || px.Contains("gbrap") || px.Contains("ya8") || px.Contains("ya16"); p.How = !p.Rate ? 1 : s.How; if (p.How == 4) { if (r < .1 || r > 60) p.How = 1; else p.K = r; } else if (p.Alpha || p.How != 1 && r < 1 && Math.Abs(1 / r - Math.Round(1 / r)) < 1e-6) p.How = 1;   // 딱 나누어 떨어지게 줄이면 섞거나 만들 장이 없다
            long fr = Math.Max(1, En.TPS * (long)p.SFd / p.SFn); p.VEnd = x[1] > 0 ? Math.Min(m.Dur, (long)x[1]) : m.Dur; p.A = a > 0 ? a / fr * fr : 0; p.B = b > p.A ? Math.Min(b, m.Dur) : 0; p.Part = p.A > 0 || p.B > 0 && p.B < p.VEnd - fr; if (!p.Part || p.B == 0) p.B = p.VEnd; if (p.B <= p.A) { p.A = 0; p.B = p.VEnd; }
            double k = s.Fit == 1 ? Math.Max(p.W / (double)sw, p.H / (double)sh) : Math.Min(p.W / (double)sw, p.H / (double)sh); p.Up = p.Size && (s.Fit == 2 ? p.W > sw * 1.02 || p.H > sh * 1.02 : k > 1.02); p.RW = p.W; p.RH = p.H;
            if (p.Size && !s.Fast) { double cw = s.Fit == 2 ? sw : p.W / k, ch = s.Fit == 2 ? sh : p.H / k; int u = Ev(cw), v = Ev(ch); if (u <= 8192 && v <= 8192 && u * (double)v <= 4e7 && (u != p.W || v != p.H)) { p.RW = u; p.RH = v; } }   // 원본 화소 크기 그대로 그린 다음 Lanczos 로 한 번만 바꾼다
            p.Filter = p.RW != p.W || p.RH != p.H || p.How == 2 || p.How == 3; p.Ten = m.Bits > 8 && p.How != 3; if (p.Alpha || s.Quality == 2) { p.VCodec = "prores"; p.Cont = "mov"; } else if (p.Ten || p.W > 4096 || p.H > 4096) p.VCodec = "hevc";
            double area = p.W * (double)p.H; p.EstMB = p.VCodec == "prores" ? (area * p.Fps / (1920.0 * 1080 * 30) * (p.Alpha ? 330000 : 220000) + 1500) * p.Sec / 8000 : (.08 * Math.Pow(2, (20 - p.Crf) / 6.0) * (p.VCodec == "hevc" ? .62 : 1) * area * p.Fps / 1000 + 256) * p.Sec / 8000; return p;
        }
        int Crf => S.Quality == 1 ? 20 : 14; static string N(double f) => f.ToString("0.###", CultureInfo.InvariantCulture);
        public string From => M.W + "×" + M.H + " · " + Ed.FpsS(SFn, SFd) + " fps"; public string Into => W + "×" + H + " · " + Ed.FpsS(Fn, Fd) + " fps";
        /// <summary>달라지는 것과 알아 둘 것</summary>
        public List<string> Notes()
        {
            var l = new List<string>(); if (Up) l.Add(I18n.T("원본보다 크게 만듭니다. 화면은 커지지만 없던 세부가 생기지는 않습니다.")); if (Turn) l.Add(I18n.T("돌려서 보여 주라는 표시나 화소 비율을 없애고, 보이는 그대로 다시 그립니다.")); if (Uneven) l.Add(I18n.T("들쭉날쭉한 프레임 간격을 고르게 만듭니다.")); if (Hdr) l.Add(I18n.T("HDR 은 일반 색(SDR)으로 바뀝니다.")); if (How == 4) l.Add(I18n.F("한 장도 버리지 않고 {0}배 빠르기로 재생됩니다. 길이 {1} → {2}, 음높이는 그대로입니다.", N(Math.Round(K, 3)), MediaList.Dur(B - A), MediaList.Dur((long)((B - A) / K))));
            if (How == 3 && M.Bits > 8) l.Add(I18n.T("움직임 보간은 8비트로 계산합니다.")); if (Alpha) l.Add(I18n.T("투명한 곳을 지키려고 ProRes 4444 로 만듭니다.")); if (K != 1 && M.Audio > 1) l.Add(I18n.F("소리 트랙 {0}개 가운데 첫 번째만 남습니다.", M.Audio)); return l;
        }

        // ── 만들기 ──
        /// <summary>이 영상 하나만 든 프로젝트</summary>
        Project Stage()
        {
            var p = new Project { W = W, H = H, Fn = How == 2 || How == 3 ? SFn : Fn, Fd = How == 2 || How == 3 ? SFd : Fd, Auto = false, Limiter = false }; var m = Media.Read(MiniJson.Parse(Json(M))); m.Id = 1; p.Media.Add(m); long d = Math.Max(1, (long)Math.Round((B - A) / K)); Clip C(int fit) => new Clip { Id = p.NextId++, Media = 1, In = A, Dur = d, Speed = K, Fit = fit };
            var c = C(S.Fit == 3 ? 0 : S.Fit); if (S.Fit == 1 && Shape) { double k = Math.Max(W / (double)M.W, H / (double)M.H); c.X.V = -Math.Max(-1, Math.Min(1, S.PX)) * Math.Max(0, M.W * k - W) / 2 / W; c.Y.V = -Math.Max(-1, Math.Min(1, S.PY)) * Math.Max(0, M.H * k - H) / 2 / H; }
            if (S.Fit == 3 && Shape) { var g = C(1); g.Mute = true; g.Scale.V = 1.08; var f = FxCat.Make("blur"); f.Par["rad"].V = 60; g.Fx.Add(f); p.Main.Clips.Add(g); var t = new Track { Id = p.NextId++, Video = true }; t.Clips.Add(c); p.Tracks.Add(t); } else p.Main.Clips.Add(c); return p;
        }
        static string Json(Media m) { var s = new StringBuilder("["); m.Write(s); return s.ToString().Substring(1); }
        public ExportOpt Opt(string o)
        {
            var x = new ExportOpt { Pj = Stage(), Out = o, Container = Cont, VCodec = VCodec, Encoder = S.Encoder, Ten = Ten && VCodec == "hevc", Alpha = Alpha, Crf = Crf, AKbps = 256, ACodec = M.Audio == 0 ? "none" : VCodec == "prores" ? "pcm24" : "aac", W = W, H = H, Fn = Fn, Fd = Fd }; var e = new StringBuilder(",\"fresh\":true,\"gop\":" + Math.Max(1, (int)Math.Round(Fps / 2)));
            if (Filter) e.Append(",\"conv\":").Append(MiniJson.Write(MiniJson.O("w", (double)RW, "h", (double)RH, "fn", (double)(How == 2 || How == 3 ? SFn : Fn), "fd", (double)(How == 2 || How == 3 ? SFd : Fd), "mode", How == 2 ? "blend" : How == 3 ? "motion" : "", "lanczos", !S.Fast)));
            if (K == 1 && M.Audio > 0) e.Append(',').Append(MiniJson.Write(MiniJson.O("acopy", M.Path, "acopyIn", (double)A, "acopyDur", (double)((Part ? B : Math.Max(B, M.Dur)) - A))).Trim('{', '}')); x.More = e.ToString(); return x;
        }
        /// <summary>움직임 보간이 이 컴퓨터에서 얼마나 걸릴지 짧은 토막으로 재 본다 (초). 모르면 -1</summary>
        public double Measure(Func<double, string, bool> pr)
        {
            string t = Path.Combine(Path.GetTempPath(), "cutsmith-conv-" + Guid.NewGuid().ToString("N") + "." + Cont); long one = En.TPS * 12L * SFd / SFn; try { var o = Opt(t); o.Encoder = "sw"; o.ACodec = "none"; o.Start = Math.Max(0, Math.Min((B - A) / 3, B - A - one)); o.End = Math.Min(B - A, o.Start + one); var w = System.Diagnostics.Stopwatch.StartNew(); if (o.Run(null, pr, out var i) != 0) return -1; double s = w.Elapsed.TotalSeconds, th = Math.Max(1, MiniJson.Num(i, 1, "threads")), c = RW * (double)RH > 4e6 ? 8 : 24, n = Sec * SFps; return Math.Max(1, n * (c + 7) / c / 19 * s / (th > 1 ? th * .7 : 1)); } finally { try { File.Delete(t); } catch { } }
        }

        // ── 파일 ──
        public string NameIn(string dir) { string b = Path.GetFileNameWithoutExtension(M.Name); if (b.Length > 100) b = b.Substring(0, 100); return Conv.Free(dir, b + " " + W + "x" + H + " " + N(Math.Round(Fps, 3)) + "fps", "." + Cont); }
        /// <summary>저장할 곳에 자리가 있는지. 모자라면 까닭</summary>
        public static string Room(string dir, double mb) { try { var d = new DriveInfo(Path.DirectorySeparatorChar == '/' ? dir : Path.GetPathRoot(Path.GetFullPath(dir))); double have = d.AvailableFreeSpace / 1e6; if (have < mb * 1.05 + 100) return I18n.F("저장할 곳에 자리가 모자랍니다. 약 {0} 가 필요한데 {1} 남았습니다.", ExPlan.MB(mb), ExPlan.MB(have)); } catch (Exception x) when (x is ArgumentException || x is IOException || x is UnauthorizedAccessException) { } return null; }
    }
    public static class Conv
    {
        /// <summary>겹치지 않는 이름. 대기열에서 기다리는 것과도 겹치지 않게</summary>
        public static string Free(string dir, string name, string ext) { foreach (char c in Names.Bad) name = name.Replace(c, ' '); HashSet<string> q; lock (Queue.Items) q = new HashSet<string>(Queue.Items.Where(i => i.State < 2).Select(i => i.Out), StringComparer.OrdinalIgnoreCase); for (int i = 1; ; i++) { string f = Path.Combine(dir, name + (i > 1 ? " (" + i + ")" : "") + ext); if (!File.Exists(f) && !Directory.Exists(f) && !q.Contains(f)) return f; } }
        public static bool CanWrite(string dir) { try { Directory.CreateDirectory(dir); string t = Path.Combine(dir, ".cutsmith-" + Guid.NewGuid().ToString("N")); using (new FileStream(t, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16, FileOptions.DeleteOnClose)) { } return true; } catch { return false; } }
        public static Queue.Item Of(Media m) { lock (Queue.Items) return Queue.Items.FirstOrDefault(i => i.State < 2 && i.Tag == m.Path); }
    }

    public sealed partial class Ed
    {
        /// <summary>변환한 파일로 바꿔 끼운다. 자른 곳 · 효과 · 키프레임은 같은 순간에 남는다. only: 이 클립들만 (null 이면 이 영상을 쓰는 클립 모두). 바꾼 클립 수, 프로젝트에 이 영상이 없으면 -1</summary>
        public int UseConverted(ConvPlan c, string file, ICollection<long> only, out string err)
        {
            err = null; var m = P.Media.FirstOrDefault(x => x.Path.Equals(c.M.Path, StringComparison.OrdinalIgnoreCase)); if (m == null) return -1; var n = Media.Probe(file); if (n == null) { err = En.Error; return -1; } double[] g = c.Shape && c.S.Fit != 2 ? Geo(c) : null; int k = 0;
            Do("변환한 파일로 바꾸기", () =>
            {
                n.Id = P.Media.Max(x => x.Id) + 1; n.Bin = m.Bin; n.Star = m.Star; n.Of = m.Id; n.OfPath = m.Path; n.Cv = new[] { c.K, c.A }.Concat(g ?? new double[0]).ToArray(); P.Media.Insert(P.Media.IndexOf(m) + 1, n);
                Each(q => q.Media == m.Id && (only == null || only.Contains(q.Id)) && (!c.Part || q.In >= c.A - P.Frame && q.In + q.SrcLen <= c.B + P.Frame), q => { Shift(q, n, true); q.Fm = Math.Max(q.Fm, 1); k++; });
                if (only == null && !c.Part) foreach (var q in P.Seqs.SelectMany(s => s.Clips)) if (q.Takes != null) for (int i = 0; i < q.Takes.Count; i++) if (q.Takes[i].Media == m.Id) q.Takes[i] = new Take { Media = n.Id, In = (long)Math.Round((q.Takes[i].In - c.A) / c.K) };
            }); MediaSig.Warm(new[] { n }); return k;
        }
        /// <summary>변환하기 전의 원본으로</summary>
        public int UseOriginal(ICollection<Clip> cs, out string err)
        {
            err = null; int k = 0; string bad = null; Do("원본으로", () => { foreach (var g in cs.Where(c => P.MediaOf(c)?.Cv != null).GroupBy(c => c.Media).ToList()) { var n = P.Media.First(x => x.Id == g.Key); var m = P.Media.FirstOrDefault(x => x.Path.Equals(n.OfPath, StringComparison.OrdinalIgnoreCase)); if (m == null) { m = File.Exists(n.OfPath) ? Media.Probe(n.OfPath) : null; if (m == null) { bad = n.OfPath; continue; } m.Id = P.Media.Max(x => x.Id) + 1; P.Media.Add(m); } var ids = new HashSet<long>(g.Select(c => c.Id)); Each(q => ids.Contains(q.Id) && q.Media == n.Id, q => { Shift(q, n, false); q.Media = m.Id; q.Fm = 0; k++; }); } });
            if (bad != null) err = I18n.F("원본 파일을 찾을 수 없습니다: {0}", bad); return k;
        }
        /// <summary>모든 타임라인의 클립에. 빠르기를 바꾸면 그 타임라인의 뒤쪽이 함께 움직이므로 하나씩 열어 가며 한다</summary>
        void Each(Func<Clip, bool> which, Action<Clip> act) { int cur = P.CurIx; try { for (int i = 0; i < P.Seqs.Count; i++) { P.CurIx = i; foreach (var c in P.Tracks.SelectMany(t => t.Clips).Where(which).ToList()) act(c); } } finally { P.CurIx = cur; } }
        /// <summary>원본의 가로 · 세로 자리(0~1)가 새 화면에서 어디로 가는지: u' = u·k + o</summary>
        static double[] Geo(ConvPlan c) { double k = c.S.Fit == 1 ? Math.Max(c.W / (double)c.M.W, c.H / (double)c.M.H) : Math.Min(c.W / (double)c.M.W, c.H / (double)c.M.H), w = c.M.W * k / c.W, h = c.M.H * k / c.H; return new[] { w, (1 - w) / 2 * (c.S.Fit == 1 ? 1 + c.S.PX : 1), h, (1 - h) / 2 * (c.S.Fit == 1 ? 1 + c.S.PY : 1) }; }
        void Shift(Clip q, Media n, bool to)
        {
            double k = n.Cv[0], a = n.Cv[1]; if (k != 1) SetSpeed(q, to ? q.Speed * k : q.Speed / k); q.In = Math.Max(0, (long)Math.Round(to ? (q.In - a) / k : q.In * k + a)); q.Speed = Math.Round(to ? q.Speed / k : q.Speed * k, 9); q.SrcKeep = 0; if (to) q.Media = n.Id;
            if (n.Cv.Length == 6 && q.Crop.Any(v => v != 0)) { double M(double u, int i) => to ? u * n.Cv[i] + n.Cv[i + 1] : (u - n.Cv[i + 1]) / n.Cv[i]; double C(double v) => Math.Round(Math.Max(0, Math.Min(.98, v)), 6); q.Crop = new[] { C(M(q.Crop[0], 2)), C(M(q.Crop[1], 4)), C(1 - M(1 - q.Crop[2], 2)), C(1 - M(1 - q.Crop[3], 4)) }; }
        }
    }
}
