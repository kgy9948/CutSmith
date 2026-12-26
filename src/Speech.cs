// 말소리 자동 자막: whisper.cpp(별도 프로세스, Vulkan 또는 CPU)로 이 PC 안에서만 알아듣는다. 모델은 처음 쓸 때 공식 배포처에서 한 번 받는다
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public static class Speech
    {
        public sealed class Model { public string Id, File, Name, Sha, Dtw; public long Size; public bool Have { get { try { var f = new FileInfo(Path.Combine(Dir, File)); return f.Exists && f.Length == Size; } catch { return false; } } } }
        public static readonly Model[] Models = {
            new Model { Id = "base", File = "ggml-base.bin", Name = "빠름 — 또렷한 말소리에", Size = 147951465, Sha = "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe" },
            new Model { Id = "small", File = "ggml-small-q5_1.bin", Name = "보통", Size = 190085487, Sha = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb" },
            new Model { Id = "turbo", Dtw = "large.v3.turbo", File = "ggml-large-v3-turbo-q5_0.bin", Name = "정확함 — 가장 잘 알아들음", Size = 574041195, Sha = "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2" } };
        public const string Site = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";
        public static readonly string[] Langs = { "auto", "ko", "en", "ja", "zh", "es", "fr", "de", "pt", "ru", "vi", "th", "id" }; public static readonly string[] LangNames = { "자동으로 알아내기", "한국어", "English", "日本語", "中文", "Español", "Français", "Deutsch", "Português", "Русский", "Tiếng Việt", "ไทย", "Bahasa Indonesia" };
#if LINUX
        /// <summary>두 벌 가운데 이 CPU 가 되는 빠른 것</summary>
        static readonly bool Fast = System.Runtime.Intrinsics.X86.Avx2.IsSupported && System.Runtime.Intrinsics.X86.Fma.IsSupported || System.Runtime.Intrinsics.Arm.Dp.IsSupported;
        public static string Dir => Path.Combine(Kit.Private(Path.Combine(Kit.DataHome, "CutSmith")), "models"); static string Exe => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "whisper", Fast ? "whisper-cli-fast" : "whisper-cli-base");
#else
        public static string Dir => Path.Combine(Kit.DataDir, "models"); static string Exe => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "whisper", "whisper-cli.exe");
#endif
        public static bool Ready => File.Exists(Exe);

        /// <summary>모델 받기: 끊기면 이어 받고, 크기와 SHA-256 이 맞을 때만 쓴다</summary>
        public static async Task Download(Model m, Action<double> p, CancellationToken ct)
        {
            Directory.CreateDirectory(Dir); string to = Path.Combine(Dir, m.File), part = to + ".part"; long have = File.Exists(part) ? new FileInfo(part).Length : 0; if (have > m.Size) { File.Delete(part); have = 0; }
            var dr = new DriveInfo(Path.DirectorySeparatorChar == '/' ? Path.GetFullPath(Dir) : Path.GetPathRoot(Path.GetFullPath(Dir))); if (dr.AvailableFreeSpace < m.Size - have + (64 << 20)) throw new IOException(I18n.T("디스크에 빈 자리가 모자랍니다."));
            if (have < m.Size) using (var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
                {
                    h.DefaultRequestHeaders.UserAgent.ParseAdd("CutSmith/" + Kit.Version); var q = new HttpRequestMessage(HttpMethod.Get, Site + m.File); if (have > 0) q.Headers.Range = new RangeHeaderValue(have, null);
                    using (var r = await h.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false)) { r.EnsureSuccessStatusCode(); if ((int)r.StatusCode != 206) have = 0; using (var s = await r.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var f = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20)) { var b = new byte[1 << 18]; int n; while ((n = await Read(s, b, ct).ConfigureAwait(false)) > 0) { f.Write(b, 0, n); have += n; p(have / (double)m.Size * .97); if (have > m.Size) break; } } }
                }
            ct.ThrowIfCancellationRequested(); string sha; using (var a = SHA256.Create()) using (var f = File.OpenRead(part)) sha = string.Concat(a.ComputeHash(f).Select(x => x.ToString("x2"))); if (sha != m.Sha) { File.Delete(part); throw new IOException(I18n.T("받은 모델이 원본과 다릅니다. 다시 받아 주세요.")); } if (File.Exists(to)) File.Delete(to); File.Move(part, to); p(1);
        }
        /// <summary>30초 동안 아무것도 오지 않으면 끊긴 것으로 본다</summary>
        static async Task<int> Read(Stream s, byte[] b, CancellationToken ct) { using (var c = CancellationTokenSource.CreateLinkedTokenSource(ct)) { var t = s.ReadAsync(b, 0, b.Length, c.Token); if (await Task.WhenAny(t, Task.Delay(30000, ct)).ConfigureAwait(false) != t) { ct.ThrowIfCancellationRequested(); c.Cancel(); throw new IOException(I18n.T("인터넷 연결이 끊겼습니다. 다시 누르면 이어서 받습니다.")); } return await t.ConfigureAwait(false); } }

        public sealed class Word { public long A, B; public string S; public bool First; }   // First: 쉬었다가 다시 말하기 시작한 낱말
        public sealed class Opt { public Model M; public string Lang = "auto"; public int Scope, Style; public bool NoGpu, English; }   // Scope: 0 전체 · 1 본편 소리만 · 2 표시한 구간 / Style: 0 보통 · 1 짧게 · 2 낱말마다
        public static string LastLang = "", LastDevice = "";
        /// <summary>타임라인의 말소리를 글로. 시각은 타임라인 시각. p 가 false 를 돌려주면 멈춘다(결과 null)</summary>
        public static List<Word> Listen(Ed e, Opt o, Func<double, string, bool> p)
        {
            if (!Ready) throw new FileNotFoundException(I18n.T("음성 인식 부품이 없습니다. CutSmith 를 다시 설치해 주세요.")); long a = 0, b = e.P.Dur; if (o.Scope == 2 && !e.Range(out a, out b)) { a = 0; b = e.P.Dur; } Directory.CreateDirectory(Dir); string id = "job-" + Guid.NewGuid().ToString("N").Substring(0, 8), snd = id + ".flac", dir = Dir;
            try
            {
                var q = Project.FromJson(e.P.ToJson()); q.Folder = e.P.Folder; if (o.Scope == 1) foreach (var t in q.Tracks) if (t != q.Main) t.Mute = true; string job = "{\"timeline\":" + q.ToJson(true) + "," + MiniJson.Write(MiniJson.O("out", Path.Combine(dir, snd), "container", "flac", "vcodec", "none", "acodec", "flac", "start", (double)a, "end", (double)b)).Substring(1); int r = En.Job("export", job, (x, i) => p(x * .15, "소리 모으는 중"), out var info); if (r == 1) return null; if (r != 0) throw new Exception(ExportOpt.Fail(info));
                if (!File.Exists(Path.Combine(dir, "vad.bin"))) File.Copy(Path.Combine(Path.GetDirectoryName(Exe), "vad.bin"), Path.Combine(dir, "vad.bin")); string err; int rc = Run(o, dir, id, snd, p, false, out err, out var map); if (rc == 1) return null; if (rc != 0 && !o.NoGpu) { Kit.Log("whisper gpu 실패 → cpu: " + err); rc = Run(o, dir, id, snd, p, true, out err, out map); if (rc == 1) return null; } if (rc != 0) throw new Exception(I18n.T("말소리를 알아듣는 중에 멈췄습니다.") + "\n" + err);
                string js = Path.Combine(dir, id + ".json"); return File.Exists(js) ? Words(File.ReadAllText(js, Encoding.GetEncoding(28591)), map, a) : new List<Word>();
            }
            finally { foreach (var x in new[] { snd, id + ".json" }) try { File.Delete(Path.Combine(dir, x)); } catch { } }
        }
        static int Run(Opt o, string dir, string id, string snd, Func<double, string, bool> p, bool cpu, out string err, out List<double[]> map)
        {
            // 한글 경로를 그대로 넘기면 깨질 수 있어, 모델 폴더에서 상대 이름으로만 부른다
            int th = Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2)); string args = $"-m {o.M.File} -f {snd} -of {id} -ojf -l {o.Lang}{(o.English ? " -tr" : "")} -t {th} --vad -vm vad.bin -vsd 250 -vp 60 -sns -mc 0 -pp" + (o.M.Dtw != null ? " -nfa -dtw " + o.M.Dtw : "")   // 큰 모델은 정밀 정렬이, 작은 모델은 기본 시각이 더 정확하다 (잰 값: 시험 tests/t_speech.py long)
                + (cpu || o.NoGpu ? " -ng" : ""); var mp = new List<double[]>(); var tail = new Queue<string>(); double prog = 0; string lang = "", dev = "CPU"; var ci = CultureInfo.InvariantCulture; var rx = new Regex(@"orig_start: ([\d.]+), orig_end: ([\d.]+), vad_start: ([\d.]+), vad_end: ([\d.]+)");
            using (var pr = new Process { StartInfo = new ProcessStartInfo(Exe, args) { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true } })
            {
                pr.OutputDataReceived += (s, x) => { }; pr.ErrorDataReceived += (s, x) => { string l = x.Data; if (string.IsNullOrWhiteSpace(l)) return; lock (tail) { tail.Enqueue(l); while (tail.Count > 6) tail.Dequeue(); var m = rx.Match(l); if (m.Success) mp.Add(Enumerable.Range(1, 4).Select(i => double.Parse(m.Groups[i].Value, ci)).ToArray()); m = Regex.Match(l, @"progress\s*=\s*(\d+)%"); if (m.Success) prog = int.Parse(m.Groups[1].Value) / 100.0; m = Regex.Match(l, @"language: (\w+)"); if (m.Success) lang = m.Groups[1].Value; m = Regex.Match(l, @"^ggml_vulkan: 0 = (.+?) \("); if (m.Success && !cpu && !o.NoGpu) dev = m.Groups[1].Value; } };
                pr.Start(); try { pr.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } pr.BeginErrorReadLine(); pr.BeginOutputReadLine(); while (!pr.WaitForExit(120)) if (!p(.15 + prog * .85, "말소리 알아듣는 중")) { try { pr.Kill(); pr.WaitForExit(3000); } catch { } err = null; map = mp; return 1; } pr.WaitForExit(); lock (tail) { err = string.Join("\n", tail); map = mp; } LastLang = o.Lang == "auto" ? lang : o.Lang; LastDevice = dev; return pr.ExitCode == 0 ? 0 : -1;
            }
        }
        /// <summary>JSON 의 글 조각(UTF-8 이 글자 가운데서 끊길 수 있어 바이트로 이어 붙인다)을 낱말로. map: 말 없는 곳을 뺀 시각 → 원래 시각</summary>
        public static List<Word> Words(string latin, List<double[]> map, long off)
        {
            var o = MiniJson.Parse(latin); string lang = MiniJson.Str(MiniJson.Get(o, "result"), "language") ?? ""; bool nosp = lang == "ja" || lang == "zh" || lang == "th" || lang == "yue"; var l1 = Encoding.GetEncoding(28591); var strict = new UTF8Encoding(false, true); var r = new List<Word>(); var buf = new List<byte>(); double a = 0, b = 0; map.Sort((x, y) => x[2].CompareTo(y[2]));
            var raw = new List<Tuple<double, double, string>>(); void Flush() { if (buf.Count == 0) return; string s = Encoding.UTF8.GetString(buf.ToArray()).Replace("\uFFFD", ""); buf.Clear(); if (s.Trim() != "") raw.Add(Tuple.Create(a, b, s)); }
            foreach (var s in MiniJson.Arr(MiniJson.Get(o, "transcription")) ?? new List<object>())
            {
                // 낱말 시각은 정밀 정렬(DTW) 값을 쓰되, 이 토막의 대략 시각에서 크게 벗어나면(가끔 튄다) 대략 시각으로
                var toks = (MiniJson.Arr(MiniJson.Get(s, "tokens")) ?? new List<object>()).Where(k => { string t = MiniJson.Str(k, "text") ?? ""; return !t.StartsWith("[_") && !t.StartsWith("<|"); }).ToList(); if (toks.Count == 0) continue; double Fr(object k) => MiniJson.Num(k, 0, "offsets", "from") / 1000.0; double To(object k) => MiniJson.Num(k, 0, "offsets", "to") / 1000.0; double Dt(object k) => MiniJson.Num(k, -1, "t_dtw") / 100.0 - .2; double lo = Fr(toks[0]) - 5, hi = To(toks[toks.Count - 1]) + 5, pv = double.MinValue; bool dtw = true; foreach (var k in toks) { double q = Dt(k); if (q < -.2 || q < lo || q > hi || q < pv - .05) { dtw = false; break; } pv = q; }
                for (int ti = 0; ti < toks.Count; ti++)
                {
                    var k = toks[ti];
                    string t = MiniJson.Str(k, "text") ?? ""; if (t.StartsWith("[_") || t.StartsWith("<|")) continue; var by = l1.GetBytes(t); double ta = dtw ? Math.Max(0, Dt(k)) : Fr(k), tb = dtw ? (ti + 1 < toks.Count ? Math.Max(ta, Dt(toks[ti + 1])) : ta + .4) : To(k); bool cut = buf.Count > 0 && (by.Length > 0 && by[0] == ' '); if (!cut && nosp && buf.Count > 0) try { string w = strict.GetString(buf.ToArray()), n = Encoding.UTF8.GetString(by); cut = w.Trim() != "" && !IsPunct(n); } catch { }
                    if (cut) Flush(); if (buf.Count == 0) a = ta; buf.AddRange(by); b = tb;
                }
            }
            Flush(); if (raw.Count == 0) return r;
            // 말 토막(말 없는 곳으로 나뉜 것)마다 어느 낱말에서 시작하는지: 문장이 시작하는 낱말이 1초 안에 있으면 그것, 없으면 시각으로
            var st = new int[Math.Max(1, map.Count)]; bool Ends(string s) => Regex.IsMatch(s.TrimEnd(), @"[.?!。？！…]$"); for (int i = 1; i < map.Count; i++) { double v = map[i][2]; int best = -1; double bd = 1.0; for (int k = Math.Max(1, st[i - 1]); k < raw.Count; k++) if (Ends(raw[k - 1].Item3) && Math.Abs(raw[k].Item1 - v) < bd) { bd = Math.Abs(raw[k].Item1 - v); best = k; } if (best < 0) { best = raw.FindIndex(q => q.Item1 >= v - .06); if (best < 0) best = raw.Count; } st[i] = Math.Max(st[i - 1], best); }
            int g = 0; for (int k = 0; k < raw.Count; k++)
            {
                double x = raw[k].Item1, y = raw[k].Item2; bool first = k == 0; if (map.Count > 0) { int g0 = g; while (g + 1 < map.Count && st[g + 1] <= k) g++; first = k == 0 || g != g0; var m = map[g]; x = Math.Min(m[1] - .05, Math.Max(m[0], m[0] + x - m[2])); if (first && x - m[0] < 1) x = m[0]; y = Math.Min(m[1], Math.Max(x + .05, m[0] + y - m[2])); }
                r.Add(new Word { A = off + (long)(x * En.TPS), B = off + (long)(Math.Max(y, x + .05) * En.TPS), S = raw[k].Item3, First = first });
            }
            for (int i = 1; i < r.Count; i++) { if (r[i].A < r[i - 1].A) r[i].A = r[i - 1].A; if (r[i - 1].B > r[i].A) r[i - 1].B = Math.Max(r[i - 1].A, r[i].A); if (r[i].B < r[i].A) r[i].B = r[i].A; } return Clean(r);
        }
        static bool IsPunct(string s) { s = s.Trim(); return s.Length > 0 && s.All(c => char.IsPunctuation(c) || c == '…'); }
        /// <summary>[음악] (박수) 처럼 말이 아닌 설명을 뺀다</summary>
        static List<Word> Clean(List<Word> w) { var r = new List<Word>(); char close = '\0'; foreach (var x in w) { string s = x.S.Trim(); if (close != '\0') { if (s.EndsWith(close.ToString()) || s.TrimEnd('.').EndsWith(close.ToString())) close = '\0'; continue; } char f = s[0]; if (f == '[' || f == '(' || f == '♪' || f == '*') { char c = f == '[' ? ']' : f == '(' ? ')' : f; if (!(s.Length > 1 && s.TrimEnd('.').EndsWith(c.ToString()))) close = c; continue; } r.Add(x); } return r; }
        public static int Wide(string s) { int n = 0; foreach (char c in s) n += c >= 0x1100 && (c < 0x1200 || c > 0x2E80) ? 2 : 1; return n; }
        /// <summary>낱말을 자막 한 줄씩으로: 문장 끝과 쉬는 곳에서 나누고, 긴 문장은 고르게 나눈다</summary>
        public static List<SubLine> Lines(List<Word> w, int style)
        {
            var g = new List<List<Word>>(); if (style == 2) g = w.Select(x => new List<Word> { x }).ToList(); else
            {
                var ph = new List<List<Word>>(); foreach (var x in w) { var c = ph.LastOrDefault(); var pv = c?.Last(); if (c == null || x.First || x.A - pv.B > En.TPS * 7 / 10 || Regex.IsMatch(pv.S.TrimEnd(), @"[.?!。？！…]$") && !Regex.IsMatch(pv.S, @"\d\.$")) ph.Add(new List<Word> { x }); else c.Add(x); }
                for (int i = 1; i < ph.Count; i++) { var a = ph[i - 1]; bool gap = ph[i][0].A - a.Last().B > En.TPS * 12 / 10; if (!gap && ph[i][0].First && !Regex.IsMatch(a.Last().S.TrimEnd(), @"[.?!。？！…]$") && Wide(Txt(a)) + Wide(Txt(ph[i])) <= (style == 1 ? 18 : 40)) { a.AddRange(ph[i]); ph.RemoveAt(i--); } }   // 숨만 쉬고 이어지는 짧은 토막은 붙인다
                int max = style == 1 ? 18 : 40; foreach (var p in ph) { int tot = Wide(Txt(p)); int n = Math.Max(1, (int)Math.Ceiling(tot / (double)max)); List<List<Word>> best = null; for (; n <= p.Count; n++) { best = Even(p, n, tot); if (best.All(l => Wide(Txt(l)) <= max + 4 && l.Last().B - l[0].A <= En.TPS * 7)) break; } g.AddRange(best ?? new List<List<Word>> { p }); }
            }
            var r = new List<SubLine>(); for (int i = 0; i < g.Count; i++) { string s = Txt(g[i]); if (style == 1 || style == 2) s = s.TrimEnd('.', ',', '。', '、'); if (s == "") continue; var st = Subs.Style; st.Text = s; st.WT = null; if (style == 3) { st.Anim = 2; st.WT = new List<double[]>(); string acc = ""; foreach (var x in g[i]) { acc += x.S; int n = Math.Min(s.Length, Regex.Replace(acc, @"\s+", " ").Trim().Length); st.WT.Add(new[] { n, Math.Max(0, (x.A - g[i][0].A) / (double)En.TPS) }); } st.WT[st.WT.Count - 1][0] = s.Length; } long a = g[i][0].A, b = g[i].Last().B + En.TPS / 5; if (b - a < En.TPS * (style == 2 ? 2 : 7) / 10) b = a + En.TPS * (style == 2 ? 2 : 7) / 10; r.Add(new SubLine { A = a, B = b, S = st, Y = st.VAlign == 0 ? -Math.Abs(Subs.StyleY) : st.VAlign == 1 ? 0 : Math.Abs(Subs.StyleY) }); }
            for (int i = 1; i < r.Count; i++) if (r[i].A - r[i - 1].B < En.TPS * 3 / 10) r[i - 1].B = Math.Max(r[i - 1].A + En.TPS / 30, r[i].A); return r;
        }
        static string Txt(List<Word> l) => Regex.Replace(string.Concat(l.Select(x => x.S)), @"\s+", " ").Trim();
        static List<List<Word>> Even(List<Word> p, int n, int tot) { var r = new List<List<Word>>(); var c = new List<Word>(); double goal = tot / (double)n; int used = 0; foreach (var x in p) { int cw = Wide(Txt(c)), ww = Wide(x.S); bool comma = c.Count > 0 && Regex.IsMatch(c.Last().S.TrimEnd(), "[,、，]$"); if (c.Count > 0 && r.Count < n - 1 && (cw + ww / 2.0 > goal || comma && cw > goal * .6)) { r.Add(c); used += cw; c = new List<Word>(); goal = (tot - used) / (double)(n - r.Count); } c.Add(x); } if (c.Count > 0) r.Add(c); return r; }
    }

    public sealed partial class Ed
    {
        public int PutSpeech(List<SubLine> l, bool clear, long a, long b) { int n = 0; if (l.Count == 0) return 0; Do("말소리로 자막 만들기", () => { if (clear) foreach (var t in P.Tracks.Where(t => t.Role == "sub")) t.Clips.RemoveAll(c => c.Type == "title" && c.Start < b && c.End > a); foreach (var s in l) { long x = P.Snap(s.A), y = Math.Max(x + P.Frame, P.Snap(s.B)); var c = new Clip { Id = P.NextId++, Type = "title", Name = "", Dur = y - x, Text = s.S }; c.X.V = s.X; c.Y.V = Math.Round(s.Y, 4); PutFree(c, x, SubTrack, "sub"); n++; } DropEmpty(); }); if (Edition < Edition.Edits) Edition = Edition.Edits; return n; }
        /// <summary>글로 자르기: 고른 자막이 나오는 동안의 영상을 통째로 잘라 내고 뒤를 당긴다</summary>
        public int CutBySubs() { var cs = SelClips.Where(c => c.Type == "title").OrderByDescending(c => c.Start).ToList(); if (cs.Count == 0) return 0; Do("자막이 나오는 동안을 영상에서 잘라 내기", () => { foreach (var c in cs) { long a = c.Start, b = c.End; TrackOf(c).Clips.Remove(c); CutMain(Math.Min(a, P.Main.End), Math.Min(b, P.Main.End)); } DropEmpty(); }); Select(); Seek(Math.Min(_now, P.Dur)); return cs.Count; }
    }
    public sealed partial class MainForm
    {
        public void SpeechDlgX() => SpeechDlg();
        void SpeechDlg()
        {
            E.Pause(); if (E.P.Dur == 0) { Note(I18n.T("먼저 영상이나 소리를 타임라인에 넣어 주세요.")); return; } if (!Speech.Ready) { Dialogs.Error(this, "음성 인식 부품이 없습니다. CutSmith 를 다시 설치해 주세요."); return; } int mi = Math.Max(0, Array.FindIndex(Speech.Models, m => m.Id == Kit.Get("sp.model", "turbo"))), li = Math.Max(0, Array.IndexOf(Speech.Langs, Kit.Get("sp.lang", "auto"))), sc = E.Range(out long a, out long b) ? 2 : 0, st = 0, dl = 0; int.TryParse(Kit.Get("sp.style", "0"), out st); bool eng = false, clear = true, has = Subs.Of(E.P).Count > 0, range = sc == 2;
            int r = Dialogs.Custom(this, "말소리로 자막 만들기", "이 PC 안에서만 알아듣습니다. 영상이나 소리를 인터넷으로 보내지 않습니다.", new[] { "만들기", "취소" }, box =>
            {
                int w = T.Dpi(420); void H(string s) => box.Body.Controls.Add(new Label { Text = I18n.T(s), AutoSize = true, ForeColor = T.Cur.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(8), 0, T.Dpi(3)) }); TCombo C(string h, string[] it, int v, Action<int> set) { H(h); var c = new TCombo(100, it.Cast<object>().ToArray()) { Width = w }; c.SelectedIndex = Math.Min(v, it.Length - 1); c.SelectedIndexChanged += (s, e) => { if (c.SelectedIndex >= 0) set(c.SelectedIndex); }; box.Body.Controls.Add(c); return c; }
                C("알아듣는 정도", Speech.Models.Select(m => I18n.T(m.Name) + "  ·  " + (m.Have ? I18n.T("받아 둠") : I18n.F("처음 한 번 {0} MB 받기", m.Size / 1000000))).ToArray(), mi, i => mi = i); C("말하는 언어", Speech.LangNames.Select((x, i) => i == 0 ? I18n.T(x) : Names.Keep(x)).ToArray(), li, i => li = i);
                C("들을 소리", new[] { "들리는 소리 모두", "본편 소리만 (배경 음악 트랙은 빼고)" }.Concat(range ? new[] { "표시한 구간만 (I–O)" } : new string[0]).Select(I18n.T).ToArray(), sc, i => sc = i); C("자막 모양", new[] { "보통 — 한 줄에 한 문장쯤", "짧게 — 쇼츠처럼 두세 낱말씩", "낱말마다 하나씩", "노래방 — 말하는 낱말부터 색이 참" }.Select(I18n.T).ToArray(), st, i => st = i); var tr = new TCheck("영어로 옮겨 적기 (빠름 · 보통 모델만)") { Checked = eng, Margin = new Padding(0, T.Dpi(12), 0, 0) }; tr.CheckedChanged += (s, e) => eng = tr.Checked; box.Body.Controls.Add(tr);
                if (has) { var k = new TCheck("같은 자리의 지금 자막은 지우기") { Checked = true, Margin = new Padding(0, T.Dpi(12), 0, 0) }; k.CheckedChanged += (s, e) => clear = k.Checked; box.Body.Controls.Add(k); }
            }); if (r != 0) return;
            if (eng && mi == 2) mi = 1; Kit.Set("sp.model", Speech.Models[mi].Id); Kit.Set("sp.lang", Speech.Langs[li]); Kit.Set("sp.style", st.ToString()); var md = Speech.Models[mi]; string err = null; if (!GetModel(md)) return; 
            var o = new Speech.Opt { M = md, Lang = Speech.Langs[li], Scope = sc, Style = st, English = eng }; List<SubLine> l = null; var sw = Stopwatch.StartNew(); bool ok = Busy("말소리 알아듣는 중", p => { var w = Speech.Listen(E, o, p); if (w == null) return false; l = Speech.Lines(w, st); return true; }, out err); if (!ok) { if (err != null) Dialogs.Error(this, err, "자막을 만들지 못했습니다"); return; } if (l.Count == 0) { Note(I18n.T("말소리를 찾지 못했습니다.")); return; }
            if (sc != 2) { a = 0; b = E.P.Dur; } dl = E.PutSpeech(l, clear, a, b); Tab(1); Note(I18n.F("자막 {0}개를 만들었습니다. 틀린 글은 자막 목록에서 고치세요.", dl));
        }
        bool GetModel(Speech.Model md) { if (md.Have) return true; string err = null; Dialogs.Progress(this, I18n.F("음성 모델 받는 중 ({0} MB)", md.Size / 1000000), async (rep, ct) => { try { await Task.Run(() => Speech.Download(md, x => rep(x, (x * 100).ToString("0") + "%"), ct)); } catch (OperationCanceledException) { } catch (Exception x) { err = x.GetBaseException().Message; } }); if (err != null) Dialogs.Error(this, err, "받지 못했습니다"); return md.Have; }
        /// <summary>군말 지우기: 받아 적은 낱말에서 찾아 확인한 뒤 잘라 낸다</summary>
        void FillerDlg()
        {
            E.Pause(); if (!Speech.Ready) { Dialogs.Error(this, "음성 인식 부품이 없습니다. CutSmith 를 다시 설치해 주세요."); return; } var md = Speech.Models.FirstOrDefault(m => m.Id == Kit.Get("sp.model", "turbo")) ?? Speech.Models[2]; if (!Dialogs.Confirm(this, I18n.T("말소리를 받아 적은 뒤 '음…', '어…' 와 바로 되풀이한 낱말을 찾아 영상에서 잘라 냅니다. 받아 적기가 군말을 빼고 적으면 찾지 못할 수 있습니다."), "찾기", "취소", false, "군말 지우기") || !GetModel(md)) return; List<Speech.Word> w = null; if (!Busy("말소리 알아듣는 중", p => (w = Speech.Listen(E, new Speech.Opt { M = md, Lang = Kit.Get("sp.lang", "auto") }, p)) != null, out string err)) { if (err != null) Dialogs.Error(this, err); return; }
            var r = Ed.Fillers(w, out var what); if (r.Count == 0) { Note(I18n.T("지울 군말을 찾지 못했습니다.")); return; } int k = Dialogs.Choose(this, I18n.F("군말 {0}곳을 찾았습니다: {1}", r.Count, string.Join(", ", what.Take(14)) + (what.Count > 14 ? " …" : "")), "잘라 내기", "표시만 하기", "취소"); if (k == 0) Note(I18n.F("{0}곳을 잘라 냈습니다.", E.CutRanges(r, "군말 지우기"))); else if (k == 1) { E.MarkRanges(r, "군말"); Note(I18n.F("{0}곳에 표시했습니다.", r.Count)); }
        }
        void CutSubs() { int n = E.CutBySubs(); Note(n == 0 ? I18n.T("잘라 낼 자막을 먼저 고르세요.") : I18n.F("자막 {0}개만큼 영상을 잘라 냈습니다.", n)); }
        void DropModels() { long n = 0; foreach (var m in Speech.Models) foreach (var x in new[] { m.File, m.File + ".part" }) try { var f = new FileInfo(Path.Combine(Speech.Dir, x)); if (f.Exists) { n += f.Length; f.Delete(); } } catch { } Note(I18n.F("{0} MB 를 비웠습니다.", n / 1000000)); }
    }
}
