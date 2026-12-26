// 1.14 의 편집 도구: 박자에 맞추기 · 클립 음량(LUFS) · 다른 프로젝트에서 가져오기 · 메모 · 화면 속 화면 · 서로 바꾸기 · 채워 넣기 · 글자 찾아 바꾸기 · 안전 영역
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace EditNow
{
    public sealed partial class Ed
    {
        // ── 잠깐 보여 주기 ──
        long _peek = -1;
        /// <summary>a 부터 b 까지 한 번 재생하고, 사라지는 쪽이면 a 로 돌아온다</summary>
        public void Glance(long a, long b) { if (P.Dur == 0) return; Pause(); Seek(a); Play(); _stopAt = Math.Min(P.Snap(b), P.Dur); _peek = b >= P.Dur || P.Tracks.Any(t => t.Clips.Any(c => c.End == b)) ? a : -1; }

        // ── 박자 ──
        public sealed class BeatMap { public List<long> At = new List<long>(); public double Bpm; public int Strong; }   // At: 타임라인 시각, Bpm 0 = 빠르기가 일정하지 않아 큰 소리마다, Strong: 센 박의 자리 (4 박 가운데)
        /// <summary>박자를 찾을 소리: 고른 소리 클립 → 소리 트랙에서 가장 긴 것 → 본편에서 가장 긴 것</summary>
        public Clip BeatSource() { bool Ok(Clip c) => c.Timed && c.Type != "seq" && !c.Mute && !c.Rev && P.HasAudio(c); return SelClips.FirstOrDefault(c => c.Type == "audio" && Ok(c)) ?? P.Tracks.Where(t => !t.Video && !t.Mute).SelectMany(t => t.Clips).Where(Ok).OrderByDescending(c => c.Dur).FirstOrDefault() ?? P.Main.Clips.Where(Ok).OrderByDescending(c => c.Dur).FirstOrDefault(); }
        /// <summary>소리가 커지는 때를 모아 빠르기(BPM)를 재고 박자의 자리를 정한다. 일정한 빠르기가 없으면 큰 소리마다</summary>
        public BeatMap FindBeats(Clip c)
        {
            var r = new BeatMap(); var m = P.MediaOf(c); var w = m == null ? null : Cache.WaveNow(m, c.AStream); if (w == null || c.Rev) return r; const int HZ = 100; long cell = En.TPS / HZ; int i0 = (int)(c.In / cell), i1 = Math.Min(w.N, (int)((c.In + c.SrcLen) / cell)), n = i1 - i0; if (n < HZ) return r;
            var fl = new double[n]; double pk = 0; for (int i = 0; i < n; i++) { double v = Math.Max(-w.Lo(i0 + i), w.Hi(i0 + i)) / 127.0; fl[i] = Math.Max(0, v - pk); pk = Math.Max(v, pk * .93); } var s = new double[n]; for (int i = 0; i < n; i++) s[i] = fl[i] + .5 * ((i > 0 ? fl[i - 1] : 0) + (i + 1 < n ? fl[i + 1] : 0)); long T(double i) => P.Snap(c.Start + (long)(i * cell / c.Speed)); double avg = s.Average(); if (avg <= 0) return r;
            // 빠르기: 60~180 BPM 에서 제 모습과 가장 잘 겹치는 간격
            double best = 0, lag = 0; for (double l = HZ * 60 / 180.0; l <= HZ; l += .1) { double q = 0; for (int k = 1; k <= 4; k++) { double d = l * k; int a = (int)d; double u = d - a, z = 0; int e = n - a - 1; if (e < HZ) break; for (int i = 0; i < e; i++) z += s[i] * (s[i + a] * (1 - u) + s[i + a + 1] * u); q += z / e / k; } q *= Math.Exp(-.5 * Math.Pow(Math.Log(HZ * 60 / l / 120, 2) / .9, 2)); if (q > best) { best = q; lag = l; } }
            if (lag > 0 && n > lag * 6)
            {
                double ph = 0, bs = -1; for (double p = 0; p < lag; p += .5) { double q = 0; int k = 0; for (double t = p; t < n - 1; t += lag, k++) q += s[(int)Math.Round(t)]; q /= Math.Max(1, k); if (q > bs) { bs = q; ph = p; } }
                var at = new List<double>(); double off = ph; int hit = 0; for (double t = ph; t < n; t += lag) { int a = Math.Max(0, (int)(t - 5)), b = Math.Min(n - 1, (int)(t + 5)), x = -1; double mx = avg * 2; for (int i = a; i <= b; i++) if (s[i] > mx) { mx = s[i]; x = i; } if (x >= 0) { t += (x - t) * .35; hit++; } at.Add(t); }
                if (at.Count >= 6 && hit >= at.Count * .5) { r.Bpm = HZ * 60 / ((at[at.Count - 1] - at[0]) / (at.Count - 1)) * c.Speed; double sb = -1; for (int k = 0; k < 4; k++) { double q = 0; int z = 0; for (int i = k; i < at.Count; i += 4, z++) q += fl[Math.Max(0, Math.Min(n - 1, (int)Math.Round(at[i])))] + (at[i] >= 1 ? fl[(int)Math.Round(at[i]) - 1 < n ? Math.Max(0, (int)Math.Round(at[i]) - 1) : n - 1] : 0); q /= Math.Max(1, z); if (q > sb * 1.02) { sb = q; r.Strong = k; } } r.At = at.Select(T).Distinct().ToList(); return r; }
            }
            double last = -9; for (int i = 1; i < n - 1; i++) { int a = Math.Max(0, i - 75), b = Math.Min(n, i + 75); double av = 0; for (int k = a; k < b; k++) av += fl[k]; av /= b - a; if (fl[i] > av * 4 + .03 && fl[i] >= fl[i - 1] && fl[i] >= fl[i + 1] && i / (double)HZ - last >= .22) { last = i / (double)HZ; r.At.Add(T(i)); } } r.At = r.At.Distinct().ToList(); return r;
        }
        /// <summary>본편의 길이가 바뀌는 일: 소리 트랙은 두고, 위에 얹은 화면 · 제목은 그 아래 본편 클립을 따라간다</summary>
        void KeepSound(Action a)
        {
            var old = P.Main.Clips.ToDictionary(c => c, c => c.Start); var tie = P.Tracks.Where(t => t != P.Main && t.Video && !t.Lock).SelectMany(t => t.Clips).Select(c => new { c, h = P.Main.At(c.Start) }).ToList(); a(); Pack(); foreach (var x in tie) if (x.h != null && old.TryGetValue(x.h, out long s)) x.c.Start = Math.Max(0, x.c.Start + x.h.Start - s); foreach (var t in P.Tracks.Where(t => t != P.Main && t.Video && !t.Lock)) Untangle(t);
        }
        public static readonly string[] BeatHow = { "클립마다 박자에 맞춰 길이를 바꾸기", "지금 이음매를 가장 가까운 박자로 옮기기", "박자마다 나누기" };
        /// <summary>how 는 BeatHow 의 차례. every: 몇 박마다. 돌려주는 값: 박자에 놓인 이음매 수</summary>
        public int CutToBeat(BeatMap b, int how, int every)
        {
            if (MainLocked()) return 0; every = Math.Max(1, every); var bt = b.At.Where((t, i) => ((i - b.Strong) % every + every) % every == 0).ToList(); var all = b.At; if (bt.Count == 0) return 0; int n = 0; var pick = Sel.Count > 1 ? new HashSet<long>(P.Main.Clips.Where(c => Sel.Contains(c.Id)).Select(c => c.Id)) : null; if (pick != null && pick.Count < 2) pick = null; long min = Math.Max(P.Frame * 2, En.TPS / 5), half = bt.Count > 1 ? (bt[bt.Count - 1] - bt[0]) / (bt.Count - 1) / 2 : 0;
            if (how == 2) { Do("박자마다 나누기", () => { foreach (long t in bt) { var c = P.Main.At(t); if (c == null || t <= c.Start || (Sel.Count > 0 && P.Main.Clips.Any(x => Sel.Contains(x.Id)) && !Sel.Contains(c.Id))) continue; var r = SplitAt(P.Main, t); if (r != null) { n++; if (Sel.Contains(c.Id)) Sel.Add(r.Id); } } }); SelChanged?.Invoke(); return n; }
            Do("박자에 맞추기", () => KeepSound(() =>
            {
                long pos = 0; foreach (var c in P.Main.Clips.ToList())
                {
                    c.Start = pos; if (pick != null && !pick.Contains(c.Id)) { pos = c.End; continue; } long want = 0; if (how == 0) { want = bt.FirstOrDefault(t => t >= pos + Math.Max(min, half)); } else { long e = pos + c.Dur; want = bt.Where(t => t > pos + min).OrderBy(t => Math.Abs(t - e)).FirstOrDefault(); } if (want == 0) { pos = c.End; continue; }
                    long d = want - c.End, can = TailRoom(c); if (d > can) { var fit = (how == 0 ? all : bt).Where(t => t > pos + min && t <= c.End + can).ToList(); if (fit.Count == 0) { pos = c.End; continue; } d = fit.Last() - c.End; } if (d != 0) { if (d > 0) c.CutTail(-d); else c.CutTail(-d); if (c.TOutDur > c.Dur) c.TOutDur = c.Dur; } if (all.Contains(pos + c.Dur)) n++; pos = c.End;
                }
            })); return n;
        }
        /// <summary>뒤로 얼마나 더 늘릴 수 있나</summary>
        long TailRoom(Clip c) { long sd = P.SrcDur(c); if (!c.Timed || sd <= 0) return long.MaxValue / 4; return P.FrameT(P.FrameAt((long)(Math.Max(0, c.Rev ? c.In : sd - c.In - c.SrcLen) / c.Speed) + P.Frame / 50)); }

        // ── 클립 음량 ──
        /// <summary>이 클립만 틀었을 때의 음량 (LUFS). 너무 짧거나 조용하면 NaN</summary>
        public double LufsOf(Clip c, out double peak) { var q = Project.FromJson(P.ToJson()); q.Limiter = false; q.Master = 1; var s = new Seq { Id = q.Seqs.Max(x => x.Id) + 1 }; var t = new Track { Id = q.NextId++ }; s.Tracks.Add(t); var k = c.Copy(q.NextId++); k.Start = 0; k.Mute = false; k.AIn = k.AOut = 0; k.TIn = k.TOut = ""; if (k.Type == "audio") { t.Video = true; s.Tracks.Add(new Track { Id = q.NextId++, Video = false, Clips = new List<Clip> { k } }); } else t.Clips.Add(k); q.Seqs.Add(s); q.CurIx = q.Seqs.Count - 1; int r = En.en_lufs(q.ToJson(true), 0, k.Dur, out double i, out _, out peak); return r != 0 || i < -70 ? double.NaN : i; }
        /// <summary>클립마다 필요한 만큼(dB). target 이 NaN 이면 고른 것들의 가운데 값에. 최고값은 -1 dB 를, 음량은 +12 dB 를 넘지 않는다</summary>
        public Dictionary<long, double> LoudPlan(double target, Func<double, bool> prog, out int quiet, out int held)
        {
            quiet = held = 0; var cs = SelClips.Where(c => P.HasAudio(c) && !c.Mute).ToList(); var l = new List<double[]>(); var r = new Dictionary<long, double>(); int n = 0; foreach (var c in cs) { double i = LufsOf(c, out double pk); l.Add(new[] { i, pk }); if (!prog(++n / (double)cs.Count)) return null; } var ok = l.Where(x => !double.IsNaN(x[0])).Select(x => x[0]).OrderBy(x => x).ToList(); if (ok.Count == 0) { quiet = cs.Count; return r; } if (double.IsNaN(target)) target = ok[ok.Count / 2];
            for (int k = 0; k < cs.Count; k++) { if (double.IsNaN(l[k][0])) { quiet++; continue; } double g = target - l[k][0], top = -1 - l[k][1], v = cs[k].Vol.Animated ? cs[k].Vol.K.Max(x => x.V) : cs[k].Vol.V, room = 12 - Inspector.Db(Math.Max(.0001, v)); double z = Math.Min(g, Math.Min(Math.Max(top, Math.Min(g, 0)), room)); if (z < g - .15) held++; r[cs[k].Id] = z; } return r;
        }
        public int PutLoud(Dictionary<long, double> plan) { int n = 0; Do("클립 음량 맞추기", () => { foreach (var x in plan) { var c = P.Find(x.Key, out _); if (c == null) continue; double k = Math.Pow(10, x.Value / 20); if (c.Vol.K != null) for (int i = 0; i < c.Vol.K.Count; i++) { var q = c.Vol.K[i]; q.V = Math.Round(q.V * k, 4); c.Vol.K[i] = q; } c.Vol.V = Math.Round(c.Vol.V * k, 4); n++; } }); return n; }

        // ── 다른 프로젝트에서 ──
        /// <summary>how 0: 타임라인을 묶음 하나로 · 1: 풀어서 본편 끝에 잇기 · 2: 파일만. pick: 가져올 타임라인 차례</summary>
        public int TakeFrom(Project q, List<int> pick, int how)
        {
            int n = 0; Do("다른 프로젝트에서 가져오기", () =>
            {
                var mm = new Dictionary<int, int>(); int nm = P.Media.Select(m => m.Id).DefaultIfEmpty(0).Max() + 1; int Med(int id) { if (id < 0) return -1; if (mm.TryGetValue(id, out int z)) return z; var m = q.Media.FirstOrDefault(x => x.Id == id); if (m == null) return -1; var o = P.Media.FirstOrDefault(x => x.Path.Equals(m.Path, StringComparison.OrdinalIgnoreCase)); if (o == null) { var b = new StringBuilder("["); m.Write(b); o = EditNow.Media.Read(MiniJson.Parse(b.ToString(1, b.Length - 1))); o.Id = nm++; o.Still = null; P.Media.Add(o); } return mm[id] = o.Id; }
                if (how == 2) { int c0 = P.Media.Count; foreach (var m in q.Media.Where(m => m.Still == null)) Med(m.Id); n = P.Media.Count - c0; return; }
                var sm = new Dictionary<int, Seq>(); int ns = P.Seqs.Max(x => x.Id) + 1, g0 = P.Seqs.SelectMany(s => s.Clips).Select(c => c.Group).DefaultIfEmpty(0).Max(); Seq Sq(Seq s) { if (sm.TryGetValue(s.Id, out var z)) return z; z = new Seq { Id = ns++, Name = SeqTitle(q, s), Multi = s.Multi }; sm[s.Id] = z; foreach (var t in s.Tracks) z.Tracks.Add(Tk(t)); if (!z.Tracks.Any(t => t.Video && t.Role == "")) z.Tracks.Insert(0, new Track { Id = P.NextId++ }); foreach (var m in s.Markers) z.Markers.Add(new Marker { T = P.Snap(m.T), Name = m.Name }); Even(z); P.Seqs.Add(z); return z; }
                Track Tk(Track t) { var k = new Track { Id = P.NextId++, Video = t.Video, Mute = t.Mute, Hide = t.Hide, Lock = false, Name = t.Name, Role = t.Role, Vol = t.Vol.Copy(), Pan = t.Pan.Copy(), Dsp = t.Dsp.Copy() }; foreach (var c in t.Clips) k.Clips.Add(Cl(c)); return k; }
                Clip Cl(Clip c) { var k = c.Copy(P.NextId++); k.Media = Med(c.Media); if (k.Group > 0) k.Group += g0; if (k.Takes != null) k.Takes = k.Takes.Select(x => new Take { Media = Med(x.Media), In = x.In }).Where(x => x.Media >= 0).ToList(); if (k.Type == "seq") { var s = q.SeqOf(c); if (s != null) k.Seq = Sq(s).Id; else { k.Type = "color"; k.Color = 0; } } if (k.Baked != null) { var s = q.Seqs.FirstOrDefault(x => x.Id == k.Baked[0]); if (s != null) k.Baked[0] = Sq(s).Id; else k.Baked = null; } return k; }
                void Even(Seq z) { foreach (var t in z.Tracks) { t.Sort(); long e = 0; foreach (var c in t.Clips) { long a = P.Snap(c.Start), b = Math.Max(a + P.Frame, P.Snap(c.End)); if (t == z.Main || a < e) { b += e - a; a = e; } c.Start = a; c.Dur = b - a; e = b; } } }
                var made = new List<long>(); foreach (int i in pick)
                {
                    var s = q.Seqs[i]; if (how == 0) { var z = Sq(s); if (z.Dur < P.Frame) continue; var c = SeqClip(z); InsertMain(new List<Clip> { c }, P.Main.Clips.Count); made.Add(c.Id); n++; continue; }
                    var tmp = new Seq { Id = -1 }; foreach (var t in s.Tracks) { var k = Tk(t); if (t.Hide || t.Mute && !t.Video) continue; if (t.Mute) foreach (var c in k.Clips) c.Mute = true; if (!t.Vol.Animated && t.Vol.V != 1) foreach (var c in k.Clips) { if (c.Vol.K != null) for (int x = 0; x < c.Vol.K.Count; x++) { var v = c.Vol.K[x]; v.V *= t.Vol.V; c.Vol.K[x] = v; } c.Vol.V *= t.Vol.V; } tmp.Tracks.Add(k); } if (!tmp.Tracks.Any(t => t.Video && t.Role == "")) tmp.Tracks.Insert(0, new Track { Id = P.NextId++ }); Even(tmp); long at = P.Dur; if (P.Main.End < at && tmp.Main.Clips.Count > 0) P.Main.Clips.Add(Blank(at - P.Main.End)); Pack(); var mc = tmp.Main.Clips.ToList(); P.Main.Clips.AddRange(mc); Pack(); foreach (var c in mc) made.Add(c.Id); foreach (var t in tmp.Tracks.Where(t => t != tmp.Main)) { Track same = null; foreach (var c in t.Clips.ToList()) { same = PutFree(c, at + c.Start, same, t.Role); made.Add(c.Id); } } foreach (var m in s.Markers) P.Markers.Add(new Marker { T = P.Snap(at + m.T), Name = m.Name }); n += made.Count;
                }
                Sel.Clear(); foreach (long x in made) Sel.Add(x);
            }); SelChanged?.Invoke(); SeqChanged?.Invoke(); MediaSig.Warm(P.Media.Where(m => m.Still == null)); return n;
        }
        public static string SeqTitle(Project q, Seq s) => s.Name != "" ? s.Name : (q.Folder == null || q.Seqs.IndexOf(s) > 0 ? I18n.T("타임라인") + " " + (q.Seqs.IndexOf(s) + 1) : I18n.T("타임라인") + " 1");

        // ── 메모와 색 ──
        public static readonly string[] TintNames = { "자동", "파랑", "초록", "주황", "보라", "빨강", "연두", "하늘", "밤색" };
        public void SetTint(int k) { var cs = SelClips; if (cs.Count > 0) Do("클립 색", () => { foreach (var c in cs) c.Tint = k; }); }
        public void SetNote(string s) { var cs = SelClips; if (cs.Count > 0) Do(s == "" ? "메모 지우기" : "메모", () => { foreach (var c in cs) c.Note = s; }); }
        public List<Clip> Notes => P.Tracks.SelectMany(t => t.Clips).Where(c => c.Note != "").OrderBy(c => c.Start).ToList();

        // ── 화면 속 화면 ──
        public static readonly string[] Pips = { "오른쪽 아래 작게", "왼쪽 아래 작게", "오른쪽 위 작게", "왼쪽 위 작게", "발표: 화면 크게 + 옆에 사람", "뉴스: 왼쪽 크게 + 오른쪽 위 작게", "동그라미 (오른쪽 아래)", "동그라미 (왼쪽 아래)" };
        /// <summary>고른 클립을 위에 작게 얹는다. 둘을 고르면 본편(또는 앞의 것)이 바탕이 된다</summary>
        public bool Pip(int k)
        {
            var cs = SelClips.Where(c => c.Visual && c.Type != "title" && c.Type != "adjust").OrderByDescending(c => TrackOf(c) == P.Main).ThenBy(c => c.Start).ToList(); if (cs.Count == 0 || cs.Count == 1 && TrackOf(cs[0]) == P.Main || cs.Count > 2) { Say(I18n.T("바탕이 될 클립과 작게 얹을 클립, 두 개를 고르세요. 이미 위 트랙에 있는 클립이면 하나만 골라도 됩니다.")); return false; }
            var top = cs[cs.Count - 1]; var bg = cs.Count == 2 ? cs[0] : P.Main.At(top.Start); Do("화면 속 화면", () =>
            {
                if (cs.Count == 2) { bool main = TrackOf(top) == P.Main; if (main) { RemoveMain(top); top.TIn = top.TOut = ""; PutFree(top, bg.Start); } else if (top.Start < bg.Start || top.Start >= bg.End) { TrackOf(top).Clips.Remove(top); PutFree(top, bg.Start); } }
                double a = P.W / (double)P.H, mx = .03, my = mx * a; if (my > .06) my = .06; void Cell(Clip c, double x, double y, double w, double h) => PutCell(c, new RectangleF((float)x, (float)y, (float)w, (float)h), 0); if (k < 4) { double w = a >= 1 ? .28 : .42, h = a >= 1 ? .28 : .42 * a * 9 / 16; if (a >= 1) h = w * a * 9 / 16; Cell(top, k % 2 == 0 ? 1 - mx - w : mx, k < 2 ? 1 - my - h : my, w, h); }
                else if (k == 4) { if (bg != null) { if (a >= 1) { Cell(bg, .02, .145, .71, .71); Cell(top, .75, .28, .23, .44); } else { Cell(bg, 0, .05, 1, .55); Cell(top, .1, .63, .8, .32); } } else Cell(top, .75, .28, .23, .44); }
                else if (k == 5) { if (a >= 1) { if (bg != null) Cell(bg, 0, 0, .68, 1); Cell(top, .70, .06, .28, .28 * a * 9 / 16); } else { if (bg != null) Cell(bg, 0, .34, 1, .66); Cell(top, .3, .03, .66, .28); } }
                else { double w = a >= 1 ? .20 : .34, h = w * a; Cell(top, k == 6 ? 1 - mx - w : mx, 1 - my - h, w, h); }
                bool ring = k >= 6; if (ring) { double w = top.Scale.V; float cx = (float)(top.X.V * 100), cy = (float)(top.Y.V * 100); double cw = a >= 1 ? 20 : 34; top.Mask = new MaskS { Type = 2, X = new P(cx), Y = new P(cy), W = new P(cw), H = new P(cw * a), Feather = new P(1) }; } else if (top.Mask?.Type == 2) top.Mask = null; DropEmpty();
            }); Select(top.Id); return true;
        }

        // ── 서로 바꾸기 ──
        /// <summary>고른 두 클립의 자리를 맞바꾼다. 길이는 저마다 그대로, 본편이면 위에 얹은 것도 따라간다</summary>
        public bool SwapClips()
        {
            var cs = SelClips.OrderBy(c => c.Start).ToList(); if (cs.Count != 2) { Say(I18n.T("자리를 바꿀 클립 두 개를 고르세요.")); return false; } var a = cs[0]; var b = cs[1]; var ta = TrackOf(a); var tb = TrackOf(b); if (ta.Lock || tb.Lock) { Say(I18n.T("잠긴 트랙의 클립은 옮길 수 없습니다.")); return false; } if (ta.Video != tb.Video) { Say(I18n.T("화면 클립과 소리 클립은 서로 바꿀 수 없습니다.")); return false; }
            Do("서로 자리 바꾸기", () =>
            {
                if (ta == P.Main && tb == P.Main) { KeepSound(() => { var m = P.Main.Clips; int i = m.IndexOf(a), j = m.IndexOf(b); m[i] = b; m[j] = a; long z = 0; foreach (var c in m) { c.Start = z; z += c.Dur; } }); return; }
                if (ta != P.Main && tb != P.Main) { long sa = a.Start, sb = b.Start; ta.Clips.Remove(a); tb.Clips.Remove(b); if (ta == tb && a.End <= sb && !ta.Clips.Any(c => c.Start >= sa && c.Start < sb)) { long gap = sb - a.Start - a.Dur; PutFree(b, sa, ta, ta.Role); PutFree(a, sa + b.Dur + gap, ta, ta.Role); } else { PutFree(b, sa, ta, ta.Role); PutFree(a, sb, tb, tb.Role); } DropEmpty(); return; }
                var mc = ta == P.Main ? a : b; var oc = ta == P.Main ? b : a; var ot = TrackOf(oc); int ix = P.Main.Clips.IndexOf(mc); long at = oc.Start; ot.Clips.Remove(oc); long d = oc.Dur - mc.Dur, end = mc.End; P.Main.Clips[ix] = oc; oc.TIn = oc.TOut = mc.TIn = mc.TOut = ""; foreach (var t in Others) foreach (var c in t.Clips) if (c.Start >= end) c.Start += d; if (at >= end) at += d; Pack(); PutFree(mc, at, ot, ot.Role); foreach (var t in Others) Untangle(t); DropEmpty();
            }); Seek(Math.Min(_now, P.Dur)); return true;
        }

        // ── 채워 넣기 ──
        /// <summary>원본의 [a, b) 를 표시한 구간(없으면 고른 클립의 자리)에 빠르기를 맞춰 꼭 채운다</summary>
        public Clip FillIn(Media m, long a, long b)
        {
            var one = One; bool range = Range(out long x, out long y); if (!range) { if (one == null || TrackOf(one).Lock) { Say(I18n.T("채울 자리를 시작 · 끝 표시로 정하거나, 바꿀 클립을 하나 고르세요.")); return null; } x = one.Start; y = one.End; } if (m.Kind == "image") b = a + y - x; if (b - a < En.TPS / 100) return null; double sp = m.Kind == "image" ? 1 : (b - a) / (double)(y - x); if (sp < .1 || sp > 60) { Say(I18n.F("길이가 너무 달라 채울 수 없습니다. {0}배 빠르기가 필요합니다.", sp.ToString("0.##"))); return null; } bool main = range ? m.Video : TrackOf(one) == P.Main; if (main && MainLocked()) return null; Clip c = null;
            Do("빠르기 맞춰 채워 넣기", () =>
            {
                c = NewClip(m); c.In = m.Kind == "image" ? 0 : a; c.Speed = sp; c.Dur = y - x; if (sp > 4) c.Mute = true; if (!range && TrackOf(one) is Track t && t != P.Main) { t.Clips.Remove(one); if (t.Video == c.Visual) { c.Start = x; t.Clips.Add(c); } else PutFree(c, x); DropEmpty(); }
                else if (!main) PutFree(c, x); else { if (y > P.Main.End) { P.Main.Clips.Add(Blank(y - P.Main.End)); Pack(); } SplitAt(P.Main, x); SplitAt(P.Main, y); int i = P.Main.Clips.Count(z => z.Start < x); P.Main.Clips.RemoveAll(z => z.Start >= x && z.End <= y); P.Main.Clips.Insert(i, c); Pack(); } P.Cur.A = P.Cur.B = -1; Fresh.Add(c.Id);
            }); Select(c.Id); Seek(x); return c;
        }

        // ── 글자 찾아 바꾸기 ──
        public sealed class TextHit { public Seq Q; public Clip C; public int At, Len; }
        public List<TextHit> FindText(string what, bool cs, bool every) { var r = new List<TextHit>(); if (string.IsNullOrEmpty(what)) return r; var how = cs ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase; foreach (var q in every ? P.Seqs : new List<Seq> { P.Cur }) foreach (var c in q.Tracks.Where(t => t.Video).SelectMany(t => t.Clips).Where(c => c.Type == "title" && c.Text != null).OrderBy(c => c.Start)) for (int i = 0; (i = c.Text.Text.IndexOf(what, i, how)) >= 0; i += what.Length) r.Add(new TextHit { Q = q, C = c, At = i, Len = what.Length }); return r; }
        /// <summary>찾은 자리들을 바꾼다. 낱말 노래방의 때는 글자 수를 따라 옮긴다</summary>
        public int ReplaceText(List<TextHit> hs, string by) { by = by ?? ""; if (hs.Count == 0) return 0; Do("글자 바꾸기", () => { foreach (var g in hs.GroupBy(h => h.C)) { var s = g.Key.Text; bool wt = s.Timed; foreach (var h in g.OrderByDescending(h => h.At)) { s.Text = s.Text.Remove(h.At, h.Len).Insert(h.At, by); int d = by.Length - h.Len; if (wt) foreach (var w in s.WT) if (w[0] >= h.At + h.Len) w[0] += d; else if (w[0] > h.At) w[0] = h.At + Math.Min(by.Length, w[0] - h.At); } if (wt) { double last = 0; s.WT.RemoveAll(w => { bool bad = w[0] <= last; if (!bad) last = w[0]; return bad; }); if (s.WT.Count == 0 || s.WT[s.WT.Count - 1][0] != s.Text.Length) s.WT = null; } } }); return hs.Count; }

        // ── 안전 영역 ──
        public static readonly string[] Safes = { "없음", "유튜브 쇼츠", "인스타그램 릴스", "틱톡 (어림)", "TV 방송 (화면 끝 5%)" };
        // 왼쪽 · 위 · 오른쪽 · 아래 (화면의 몫). 쇼츠: Google 광고 도움말의 1080×1920 그림 (48 · 288 · 192 · 672 px), 릴스: Meta 광고 안내 (옆 6% · 위 14% · 아래 35%), 틱톡: 공개된 수치가 없어 어림
        static readonly double[][] SafeAt = { null, new[] { .044, .15, .178, .35 }, new[] { .06, .14, .06, .35 }, new[] { .055, .07, .12, .2 }, new[] { .05, .05, .05, .05 } };
        public int SafeMode; public void SetSafe(int k) { SafeMode = k; Push(); if (k > 0 && k < 4 && P.W >= P.H) Say(I18n.T("이 안전 영역은 세로 화면(9:16)에 맞춘 것입니다. 지금 프로젝트는 가로 화면입니다.")); }
        /// <summary>앱 화면에 가려지는 곳을 어둡게 칠한 그림 (미리보기에만 얹는다)</summary>
        string SafePng()
        {
            var z = SafeAt[SafeMode]; int w = Math.Min(1920, P.W), h = (int)Math.Round(w * (double)P.H / P.W); if (h > 1920) { h = 1920; w = (int)Math.Round(h * (double)P.W / P.H); } string f = Path.Combine(Cache.Dir, "safe-" + SafeMode + "-" + w + "x" + h + (I18n.En ? "-en" : "") + "-2.png"); if (File.Exists(f)) return f; var r = RectangleF.FromLTRB((float)(z[0] * w), (float)(z[1] * h), (float)((1 - z[2]) * w), (float)((1 - z[3]) * h)); float u = Math.Min(w, h) / 100f;
            using (var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; using (var o = new GraphicsPath()) { o.AddRectangle(new RectangleF(0, 0, w, h)); o.AddRectangle(r); using (var br = new SolidBrush(Color.FromArgb(105, 10, 10, 16))) g.FillPath(br, o); } using (var pn = new Pen(Color.FromArgb(230, 255, 201, 77), Math.Max(1.5f, u * .35f)) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pn, r.X, r.Y, r.Width, r.Height); using (var ft = new Font("Malgun Gothic", Math.Max(9, u * 2.6f), FontStyle.Bold, GraphicsUnit.Pixel)) using (var br = new SolidBrush(Color.FromArgb(235, 255, 201, 77))) { var z1 = g.MeasureString(I18n.T(Safes[SafeMode]), ft); using (var bk = new SolidBrush(Color.FromArgb(170, 10, 10, 16))) g.FillRectangle(bk, r.X + u, r.Y + u, z1.Width + u, z1.Height + u * .6f); g.DrawString(I18n.T(Safes[SafeMode]), ft, br, r.X + u * 1.5f, r.Y + u * 1.3f); } } string t = f + ".tmp"; b.Save(t, System.Drawing.Imaging.ImageFormat.Png); try { File.Move(t, f); } catch (IOException) { } } return f;
        }
    }
}
