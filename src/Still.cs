// 장면 캡처: 지금 화면을 한 장 담아 타임라인에 바로 쓴다. 담은 장면은 어느 원본의 어느 순간인지 기억해서 앞뒤 프레임으로 다시 찍고, 찍은 자리로 돌아갈 수 있다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NowKit;

namespace EditNow
{
    /// <summary>담은 장면이 어디서 왔는지. Tr 은 그 순간을 다시 그리는 데 필요한 만큼의 트랙들(프로젝트 형식)이라, 타임라인을 고친 뒤에도 같은 장면을 다시 찍을 수 있다</summary>
    public sealed class Still
    {
        public bool Look = true; public int W, H, Src = -1, Seq = 1; public long T, At, SrcT = -1, Mid; public string Tr = "";   // Look: 보이는 그대로 · 아니면 원본 장면. T: Tr 안의 시각, At: 찍은 타임라인 시각, Mid: 처음 찍은 T (앞뒤 프레임으로 다시 찍은 것만), Src · SrcT: 원본과 그 안의 시각
        public void Write(StringBuilder s) { s.Append('{'); J.Bool(s, "look", Look, true); J.Int(s, "w", W); J.Int(s, "h", H); J.Int(s, "src", Src, -1); J.Int(s, "seq", Seq, 1); J.Int(s, "t", T); J.Int(s, "at", At); J.Int(s, "srct", SrcT, -1); J.Int(s, "mid", Mid); J.Str(s, "tr", Tr); s.Append('}'); }
        public static Still Read(object o) => o == null ? null : new Still { Look = MiniJson.Bool(o, true, "look"), W = (int)MiniJson.Num(o, 0, "w"), H = (int)MiniJson.Num(o, 0, "h"), Src = (int)MiniJson.Num(o, -1, "src"), Seq = (int)MiniJson.Num(o, 1, "seq"), T = (long)MiniJson.Num(o, 0, "t"), At = (long)MiniJson.Num(o, 0, "at"), SrcT = (long)MiniJson.Num(o, -1, "srct"), Mid = (long)MiniJson.Num(o, 0, "mid"), Tr = MiniJson.Str(o, "tr") ?? "" };
        public Still Copy() => (Still)MemberwiseClone();
        /// <summary>Tr 이 가리키는 미디어 · 타임라인 번호들</summary>
        public IEnumerable<int> Refs(string key) => Regex.Matches(Tr, "\"" + key + "\":(\\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).Distinct();
    }
    /// <summary>BGRA 화면을 24비트 PNG 로. Windows 기본 저장보다 파일이 20~30% 작고 화질 손실이 없다</summary>
    public static unsafe class Png
    {
        static readonly uint[] Crc = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();
        static void Chunk(Stream f, string id, byte[] d, int n) { var h = new byte[8]; for (int i = 0; i < 4; i++) { h[i] = (byte)(n >> (24 - i * 8)); h[4 + i] = (byte)id[i]; } uint c = ~0u; for (int i = 4; i < 8; i++) c = Crc[(c ^ h[i]) & 255] ^ (c >> 8); for (int i = 0; i < n; i++) c = Crc[(c ^ d[i]) & 255] ^ (c >> 8); c = ~c; f.Write(h, 0, 8); f.Write(d, 0, n); f.Write(new[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c }, 0, 4); }
        static int Paeth(int a, int b, int c) { int p = a + b - c, x = Math.Abs(p - a), y = Math.Abs(p - b), z = Math.Abs(p - c); return x <= y && x <= z ? a : y <= z ? b : c; }
        static int Cost(int v) { v = (sbyte)v; return v < 0 ? -v : v; }
        public static void Write(Stream f, IntPtr bgra, int w, int h)
        {
            int n = w * 3; var o = new byte[(long)(n + 1) * h]; byte* src = (byte*)bgra;
            Parallel.For(0, h, () => new[] { new byte[n + 3], new byte[n + 3] }, (y, st, rows) =>
            {
                byte[] cur = rows[0], up = rows[1]; void Load(byte[] to, int r) { byte* p = src + (long)r * w * 4; for (int i = 0, q = 3; i < w; i++, q += 3) { to[q] = p[i * 4 + 2]; to[q + 1] = p[i * 4 + 1]; to[q + 2] = p[i * 4]; } } Load(cur, y); if (y > 0) Load(up, y - 1); else Array.Clear(up, 0, up.Length);
                long s1 = 0, s2 = 0, s4 = 0; for (int i = 0; i < n; i++) { int v = cur[i + 3], a = cur[i], b = up[i + 3]; s1 += Cost(v - a); s2 += Cost(v - b); s4 += Cost(v - Paeth(a, b, up[i])); }
                int k = s4 < s1 && s4 < s2 ? 4 : s1 <= s2 ? 1 : 2; long at = (long)y * (n + 1); o[at++] = (byte)k; for (int i = 0; i < n; i++) { int v = cur[i + 3]; o[at + i] = (byte)(k == 1 ? v - cur[i] : k == 2 ? v - up[i + 3] : v - Paeth(cur[i], up[i + 3], up[i])); } return rows;
            }, rows => { });
            uint A = 1, B = 0; for (int i = 0; i < o.Length;) { int e = Math.Min(o.Length, i + 3800); for (; i < e; i++) { A += o[i]; B += A; } A %= 65521; B %= 65521; }
            using (var m = new MemoryStream()) { m.WriteByte(0x78); m.WriteByte(0x01); using (var z = new DeflateStream(m, CompressionLevel.Fastest, true)) z.Write(o, 0, o.Length); uint d = B << 16 | A; for (int k = 24; k >= 0; k -= 8) m.WriteByte((byte)(d >> k)); f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8); var hd = new byte[13]; for (int i = 0; i < 4; i++) { hd[i] = (byte)(w >> (24 - i * 8)); hd[4 + i] = (byte)(h >> (24 - i * 8)); } hd[8] = 8; hd[9] = 2; Chunk(f, "IHDR", hd, 13); Chunk(f, "sRGB", new byte[1], 1); Chunk(f, "IDAT", m.GetBuffer(), (int)m.Length); Chunk(f, "IEND", new byte[0], 0); }
        }
    }

    public sealed partial class Ed
    {
        // ── 한 장 그리기 ──
        /// <summary>recipe 가 말하는 한 장을 그려 use 에 넘긴다 (BGRA, 줄 간격 = 너비 × 4). 미리보기 화질 · 프록시 · 화면 보조와 상관없이 내보낼 때와 같은 그림이다</summary>
        bool Render(Still s, Action<IntPtr> use)
        {
            string js = ShotJson(s); if (js == null || s.W < 1 || s.H < 1 || !OpenPlayer()) return false; var b = Marshal.AllocHGlobal(new IntPtr((long)s.W * s.H * 4)); try { if (En.en_shot(Player, js, s.T, s.W, s.H, b) != 0) return false; use(b); return true; } finally { Marshal.FreeHGlobal(b); }
        }
        /// <summary>기억해 둔 트랙들로 작은 타임라인을 만든다. 원본이 사라졌으면 null</summary>
        string ShotJson(Still s) { var q = ShotProject(s); return q?.ToJson(true); }
        Project ShotProject(Still s)
        {
            if (string.IsNullOrEmpty(s.Tr)) return null; var o = MiniJson.Arr(MiniJson.Parse(s.Tr)); if (o == null) return null; var q = new Project { W = s.W, H = s.H, Fn = P.Fn, Fd = P.Fd, Bg = P.Bg }; q.Media = P.Media; q.Seqs.Clear(); q.Seqs.Add(new Seq { Id = P.Seqs.Max(x => x.Id) + 1 }); q.Seqs.AddRange(P.Seqs); foreach (var t in o) q.Seqs[0].Tracks.Add(Track.Read(t));
            bool Whole(Seq x, int depth) => depth > 10 || x.Clips.All(c => c.Type == "seq" ? q.SeqOf(c) is Seq y && Whole(y, depth + 1) : c.Media < 0 || q.MediaOf(c) is Media m && !m.Missing); return Whole(q.Seqs[0], 0) ? q : null;
        }
        static string TrackJson(IEnumerable<Track> ts, Project p) { var b = new StringBuilder("["); foreach (var t in ts) { J.Next(b); t.Write(b, p, false, false); } return b.Append(']').ToString(); }
        /// <summary>타임라인 시각에 클립이 읽는 원본 시각 (엔진의 계산과 같다)</summary>
        public static long SrcAt(Clip c, long at) { double l = (at - c.Start) * c.Speed; return Math.Max(0, c.In + (long)Math.Round(c.Rev ? c.Dur * c.Speed - l - En.TPS / 400 : l, MidpointRounding.AwayFromZero)); }
        static bool Pic(Clip c) => c != null && (c.Type == "video" || c.Type == "image" || c.Type == "seq");
        /// <summary>지금 선에서 '원본 장면' 이 될 클립: 고른 것 → 본편 → 가장 위에 보이는 것</summary>
        Clip PicAt(long at) { var c = P.Tracks.Where(t => t.Video).Select(t => t.At(at)).FirstOrDefault(x => Pic(x) && Sel.Contains(x.Id)); if (c != null) return c; c = P.Main.At(at); return Pic(c) ? c : P.Tracks.Where(t => t.Video && !t.Hide).Reverse().Select(t => t.At(at)).FirstOrDefault(Pic); }
        const long Around = En.TPS * 3;
        /// <summary>보이는 그대로: 이 순간 앞뒤 3초의 트랙을 모두 기억한다. noLock 이면 잠근 트랙은 뺀다 (끼울 때 움직이지 않고 그 위에 그대로 있으므로)</summary>
        Still LookShot(long at, bool noLock)
        {
            var ts = new List<Track>(); foreach (var t in P.Tracks) { if (!t.Video || t.Hide || noLock && t.Lock) continue; var l = t.Over(at - Around, at + Around).ToList(); if (l.Count > 0) ts.Add(new Track { Id = t.Id, Role = t.Role, Clips = l }); } var s = new Still { Look = true, W = P.W, H = P.H, T = at, At = at, Seq = P.Cur.Id, Tr = TrackJson(ts, P) }; Origin(s, ts.SelectMany(t => t.Clips)); return s;
        }
        /// <summary>원본 장면: 효과 · 자막 없이 원본 크기 그대로. 멀티캠은 보이는 카메라의 원본, 묶음은 묶음 안의 화면</summary>
        Still SourceShot(long at, Clip c, int depth = 0)
        {
            if (!Pic(c)) return null; long st = c.Type == "image" ? 0 : SrcAt(c, at); Clip k; int w, h; if (c.Type == "seq")
            {
                var q = P.SeqOf(c); if (q == null) return null; st = Math.Min(st, Math.Max(0, q.Dur - P.Frame)); if (c.Angle >= 0 && c.Angle < q.Cams.Count && depth < 8) { var i = q.Cams[c.Angle].At(st); if (Pic(i)) { var r = SourceShot(st, i, depth + 1); if (r != null) { r.At = at; return r; } } } k = new Clip { Id = c.Id, Type = "seq", Seq = c.Seq, Angle = c.Angle, Dur = Math.Max(P.Frame, q.Dur) }; w = P.W; h = P.H;
            }
            else { var m = P.MediaOf(c); if (m == null || m.Missing) return null; k = new Clip { Id = c.Id, Type = c.Type, Media = m.Id, Dur = c.Type == "image" ? En.TPS : Math.Max(P.Frame, m.Dur), Fit = 2 }; w = m.W; h = m.H; }
            var s = new Still { Look = false, W = w, H = h, T = st, At = at, Seq = P.Cur.Id }; var t = new Track { Id = 1 }; t.Clips.Add(k); s.Tr = TrackJson(new[] { t }, P); Origin(s, t.Clips); return s;
        }
        /// <summary>이 장면이 어느 원본의 몇 초인지 적어 둔다 (찍은 자리로 돌아갈 때 쓴다)</summary>
        static void Origin(Still s, IEnumerable<Clip> cs) { var c = cs.FirstOrDefault(x => x.Type == "video" && x.Start <= s.T && x.End > s.T); s.Src = c?.Media ?? -1; s.SrcT = c == null ? -1 : SrcAt(c, s.T); }

        // ── 파일 ──
        /// <summary>담은 장면을 두는 곳: 저장한 프로젝트면 그 옆의 '이름.stills', 아니면 앱 자료 폴더 (저장할 때 옮겨 담는다)</summary>
        public static string LooseStills => Path.Combine(Kit.DataDir, "stills"); string StillDir => FilePath == null ? LooseStills : StillDirOf(FilePath);
        static string StillDirOf(string proj) { proj = Path.GetFullPath(proj); return Path.Combine(Path.GetDirectoryName(proj), Path.GetFileNameWithoutExtension(proj) + ".stills"); }
        /// <summary>한 장을 그려 PNG 로 담고 미디어로 만든다 (프로젝트에 넣는 것은 부른 쪽이)</summary>
        Media Shoot(Still s, out string err)
        {
            err = null; string file = null; bool ok; try
            {
                ok = Render(s, b => { string name = "still-" + P.Tc(s.At).Replace(':', '-') + "-" + DateTime.Now.ToString("yyMMddHHmmssfff") + ".png"; foreach (string d in new[] { StillDir, LooseStills }) try { Directory.CreateDirectory(d); string f = Path.Combine(d, name); using (var m = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20)) Png.Write(m, b, s.W, s.H); file = f; break; } catch (Exception e) when (d != LooseStills && (e is IOException || e is UnauthorizedAccessException)) { Kit.Log("장면 담기: " + e.Message); } });   // 읽기만 되는 폴더의 프로젝트면 앱 자료 폴더에
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is OutOfMemoryException) { err = e.Message; return null; }
            if (!ok || file == null) { err = I18n.T("이 순간의 화면을 그리지 못했습니다."); return null; } return new Media { Path = file, Kind = "image", Video = true, W = s.W, H = s.H, VCodec = "png", Pix = "rgb24", Format = "png_pipe", Still = s };
        }
        int NextMedia => P.Media.Count == 0 ? 1 : P.Media.Max(m => m.Id) + 1;
        /// <summary>저장할 때: 앱 자료 폴더나 다른 프로젝트 옆에 있는 장면을 이 프로젝트 옆으로 옮겨 담는다. 프로젝트 폴더를 통째로 옮겨도 따라가게</summary>
        void KeepStills(string proj)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(proj)), to = StillDirOf(proj); bool any = false; foreach (var m in P.Media) { if (m.Still == null || m.Missing || Path.GetFullPath(m.Path).StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue; try { Directory.CreateDirectory(to); string f = Path.Combine(to, m.Name); if (!File.Exists(f) || new FileInfo(f).Length != new FileInfo(m.Path).Length) File.Copy(m.Path, f, true); m.Path = f; any = true; } catch (Exception e) { Kit.Log("장면 옮기기: " + e.Message); } }
            if (any) { H.Amend(P); Push(); }
        }
        /// <summary>파일이 사라진 장면을 원본에서 다시 찍는다. 돌려주는 값: 되살린 수</summary>
        public int HealStills() { int n = 0; foreach (var m in P.Media.Where(m => m.Still != null && m.Missing).ToList()) { var k = Shoot(m.Still, out _); if (k == null) continue; m.Path = k.Path; n++; } if (n > 0) { H.Amend(P); Push(); Changed?.Invoke(); } return n; }
        /// <summary>저장하지 않은 프로젝트가 남긴 오래된 장면을 치운다 (30일). 되살릴 수 있는 자동 저장이 쓰는 것은 남긴다</summary>
        public static void SweepStills() { try { if (!Directory.Exists(LooseStills)) return; var old = Directory.GetFiles(LooseStills, "still-*.png").Where(f => (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalDays > 30).ToList(); if (old.Count == 0) return; var used = AutoSave.Files().Concat(Recents).Where(File.Exists).Select(File.ReadAllText).ToList(); foreach (var f in old) if (!used.Any(x => x.Contains(Path.GetFileName(f)))) File.Delete(f); } catch (Exception e) { Kit.Log("장면 치우기: " + e.Message); } }

        // ── 담기 ──
        public static readonly string[] Places = { "지금 자리에 끼우기", "위에 겹치기", "이 클립 끝에 잇기", "모음에만 담기" };
        /// <summary>지금 선의 화면을 담아 place 대로 놓는다. 되돌리기 한 번. 담은 장면의 미디어를 돌려준다</summary>
        public Media Capture(int place, bool look)
        {
            Pause(); if (P.Dur <= 0) { Say(I18n.T("먼저 영상이나 소리를 타임라인에 넣어 주세요.")); return null; } if (place != 1 && place != 3 && P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀거나 '위에 겹치기' 로 담아 주세요.")); return null; }
            long now = P.Snap(_now), at = Math.Min(now, Math.Max(0, P.Dur - P.Frame)); Still s; if (look) s = LookShot(at, place == 0 || place == 2); else { s = SourceShot(at, PicAt(at)); if (s == null) { Say(I18n.T("지금 선에 영상이나 사진이 없습니다.")); return null; } }
            var m = Shoot(s, out string err); if (m == null) { Say(err); return null; } m.Id = NextMedia; Clip c = null; bool cut = place == 0 && MidTrans(now); Do("장면 캡처", () => { P.Media.Add(m); if (place < 3) c = PlaceStill(m, place, now); }); if (c != null) Select(c.Id); string sec = c == null ? "" : (c.Dur / (double)En.TPS).ToString("0.##");
            Say(place == 3 ? I18n.T("장면을 캡처 모음에 담았습니다.") : place == 1 ? I18n.F("장면을 {0}초 겹쳤습니다. 화면만 멈추고 소리는 이어집니다.", sec) : cut ? I18n.F("장면을 {0}초 끼웠습니다. 화면이 바뀌는 중간이라 전환이 여기서 끊깁니다.", sec) : I18n.F("장면을 {0}초 넣었습니다. 가장자리를 끌면 길이가 바뀌고 다음에도 그 길이로 들어갑니다.", sec)); return m;
        }
        bool MidTrans(long at) { var c = P.Main.At(at); if (c == null || at <= c.Start) return false; int i = P.Main.Clips.IndexOf(c); var n = i + 1 < P.Main.Clips.Count ? P.Main.Clips[i + 1] : null; return c.TIn != "" && at < c.Start + c.TInDur / 2 || n != null && n.TIn != "" && at >= n.Start - n.TInDur / 2; }
        /// <summary>담아 둔 장면을 놓는다 (Do 안에서 부른다)</summary>
        Clip PlaceStill(Media m, int place, long at)
        {
            var c = new Clip { Id = P.NextId++, Type = "image", Media = m.Id, Name = StillName(m), Dur = StillLen }; if (place == 1) { long left = P.Dur - at; if (left > P.Frame && left < c.Dur) c.Dur = left; Cover(c, at); return c; }
            if (place == 2) { var t = SelClips.FirstOrDefault(P.Main.Clips.Contains) ?? P.Main.At(at) ?? P.Main.Clips.LastOrDefault(); at = t?.End ?? 0; } Wedge(c, at); return c;
        }
        public static string StillName(Media m) => m.Still == null ? m.Name : I18n.T("장면") + " " + new Project { Fn = 30 }.Tc(m.Still.At).Substring(0, 8);
        public long StillLen => Math.Max(P.Frame, P.Snap((long)(Prefs.StillSec * En.TPS)));
        /// <summary>본편의 at 을 벌려 끼운다. 겹친 화면 · 자막은 그 자리에서 나뉘어 함께 밀리고, 이어지는 음악은 끊기지 않는다. 본편에서 떼어 낸 소리는 화면과 함께 밀린다</summary>
        void Wedge(Clip n, long at)
        {
            if (at > P.Main.End) P.Main.Clips.Add(Blank(at - P.Main.End)); Pack(); var under = P.Main.At(at); foreach (var t in Others.ToList()) { var c = t.At(at); if (c == null || c.Start >= at) continue; if (t.Video || under != null && under.Media >= 0 && c.Media == under.Media) SplitSoft(t, at); }
            SplitSoft(P.Main, at); int i = P.Main.Clips.Count(x => x.Start < at); if (i == P.Main.Clips.Count) ShiftIn(at, n.Dur); InsertMain(new List<Clip> { n }, i);
        }
        /// <summary>나눈 티가 나지 않게 나눈다: 서서히 밝아지거나 커지던 것은 그 값에서 이어지고, 한 글자씩 나타나던 자막은 처음부터 다시 나타나지 않는다</summary>
        void SplitSoft(Track t, long at)
        {
            var c = t.At(at); if (c == null || at <= c.Start) return; long d = at - c.Start, left = c.Dur - d, vi = c.VIn, vo = c.VOut, ai = c.AIn, ao = c.AOut; var x = c.Text; if (x == null || x.Anim == 0 || x.Timed) SplitAt(t, at); else SplitTyped(t, at, c, x); var r = t.At(at); if (r == null || r == c) return;
            void Ramp(P p, long len, double a, double b, long from, long to) { if (p.Animated || len <= 0) return; double v = p.V; p.K = new List<Kf> { new Kf { T = from, V = v * a }, new Kf { T = to, V = v * b } }; }   // 이미 움직이는 값이면 그대로 둔다
            if (d < vi) Ramp(r.Opacity, vi, d / (double)vi, 1, 0, vi - d); if (left < vo) Ramp(c.Opacity, vo, 1, left / (double)vo, c.Dur + left - vo, c.Dur); if (d < ai) Ramp(r.Vol, ai, d / (double)ai, 1, 0, ai - d); if (left < ao) Ramp(c.Vol, ao, 1, left / (double)ao, c.Dur + left - ao, c.Dur);
        }
        void SplitTyped(Track t, long at, Clip c, TextS x) { double sec = c.Dur / (double)En.TPS, all = x.AnimT > 0 ? x.AnimT : Math.Max(.05, sec * (x.Anim == 2 ? .92 : .6)), done = (at - c.Start) / (double)En.TPS; var r = SplitAt(t, at); if (r == null) return; x.AnimT = all; if (done >= all) { if (x.Anim == 2) r.Text.Color = x.Color2; r.Text.Anim = 0; r.Text.AnimT = 0; } else r.Text.AnimT = all; }
        /// <summary>그동안 보이는 모든 트랙보다 위에 놓는다</summary>
        void Cover(Clip n, long at)
        {
            n.Start = at; var vs = P.Tracks.Where(t => t.Video).ToList(); int top = vs.FindLastIndex(t => !t.Hide && t.Over(at, n.End).Any()); var to = vs.Skip(top + 1).FirstOrDefault(t => t != P.Main && !t.Lock && !t.Hide && t.Role == ""); if (to == null) { to = new Track { Id = P.NextId++ }; P.Tracks.Insert(P.Tracks.FindLastIndex(t => t.Video) + 1, to); } to.Clips.Add(n); to.Sort();
        }
        /// <summary>모음에 있는 장면을 지금 자리에</summary>
        public Clip UseStill(Media m, int place) { if (place == 3) place = 0; if (place != 1 && P.Main.Lock) { Say(I18n.T("본편 트랙이 잠겨 있습니다. 잠금을 풀거나 '위에 겹치기' 로 담아 주세요.")); return null; } Pause(); Clip c = null; Do("장면 넣기", () => c = PlaceStill(m, place, P.Snap(_now))); Select(c.Id); return c; }

        // ── 다시 찍기 · 찍은 자리로 ──
        public Still ShotOf(Clip c) => c?.Type == "image" ? P.MediaOf(c)?.Still : null;
        /// <summary>담은 장면을 n 프레임 앞(-) · 뒤(+) 순간으로 다시 찍는다. 자리와 길이, 꾸밈은 그대로</summary>
        public bool Retake(Clip c, int n)
        {
            var m = P.MediaOf(c); var s0 = ShotOf(c); if (s0 == null) { Say(I18n.T("캡처한 장면을 먼저 고르세요.")); return false; } var q = ShotProject(s0); if (q == null) { Say(I18n.T("원본이 없어 다시 찍을 수 없습니다.")); return false; }
            var s = s0.Copy(); if (s.Look && s.Mid == 0) s.Mid = s.T; var src = s.Look ? null : P.Media.FirstOrDefault(x => x.Id == s.Src); long step = src != null ? (long)Math.Round((decimal)n * En.TPS * src.Fd / src.Fn) : P.FrameT(P.FrameAt(s.T) + n) - s.T; s.T += step; s.At = Math.Max(0, s.At + (s.Look ? step : 0)); long end = q.Seqs[0].Tracks.Max(t => t.End);
            if (s.T < 0 || s.T >= end || s.Look && Math.Abs(s.T - s.Mid) > Around - En.TPS / 2) { Say(I18n.T("여기까지만 옮길 수 있습니다. 더 먼 장면은 그 자리에서 새로 담아 주세요.")); return false; }
            Origin(s, q.Seqs[0].Clips); var k = Shoot(s, out string err); if (k == null) { Say(err); return false; } k.Id = NextMedia;
            Do("장면 다시 찍기", () => { P.Media.Add(k); if (c.Name == StillName(m)) c.Name = StillName(k); c.Media = k.Id; if (!UsesMedia(m.Id)) P.Media.Remove(m); DropRefs(); }, "retake" + c.Id); return true;
        }
        bool UsesMedia(int id) => P.Seqs.SelectMany(q => q.Clips).Any(c => c.Media == id || c.Takes != null && c.Takes.Any(t => t.Media == id));
        /// <summary>빠진 미디어 · 타임라인을 가리키는 기억은 지운다. 그 번호를 나중에 다른 파일이 받으면 엉뚱한 장면이 찍히기 때문이다</summary>
        void DropRefs() { var ms = new HashSet<int>(P.Media.Select(m => m.Id)); var qs = new HashSet<int>(P.Seqs.Select(q => q.Id)); foreach (var m in P.Media) if (m.Still != null) { if (m.Still.Src >= 0 && !ms.Contains(m.Still.Src)) { m.Still = m.Still.Copy(); m.Still.Src = -1; } if (m.Still.Refs("media").Any(i => !ms.Contains(i)) || m.Still.Refs("seq").Any(i => !qs.Contains(i))) { m.Still = m.Still.Copy(); m.Still.Tr = ""; } } }
        /// <summary>이 장면을 찍은 순간으로 간다. 그 뒤에 자르고 옮겼어도 원본의 같은 순간을 찾아간다. 원본이 타임라인에 없으면 찍을 때의 시각으로 가고 false</summary>
        public bool GoToShot(Still s)
        {
            Pause(); if (P.Seqs.Any(q => q.Id == s.Seq)) OpenSeq(s.Seq); long best = -1, eps = En.TPS / 1000; var m = P.Media.FirstOrDefault(x => x.Id == s.Src); if (m != null && s.SrcT >= 0) foreach (var c in P.Tracks.Where(t => t.Video).SelectMany(t => t.Clips))
                {
                    if (c.Type != "video" || c.Media != s.Src || s.SrcT < c.In - eps || s.SrcT >= c.In + c.SrcLen - eps) continue; double d = c.Rev ? c.In + c.SrcLen - s.SrcT : s.SrcT - c.In; long n = P.FrameAt(c.Start + (long)(d / c.Speed)); long Ix(long t) => (long)Math.Floor((t + eps) * (double)m.Fn / m.Fd / En.TPS);
                    long at = new[] { n, n - 1, n + 1 }.Select(P.FrameT).Where(t => t >= c.Start && t < c.End).OrderBy(t => Math.Abs(Ix(SrcAt(c, t)) - Ix(s.SrcT))).DefaultIfEmpty(c.Start).First(); if (best < 0 || Math.Abs(at - s.At) < Math.Abs(best - s.At)) best = at;   // 원본의 같은 프레임이 나오는 자리
                }
            Seek(best >= 0 ? best : s.At); return best >= 0;
        }

        // ── 복사 · 파일로 ──
        /// <summary>지금 화면 한 장. look 이 아니면 원본 장면</summary>
        public Bitmap ShotBitmap(bool look, out byte[] png)
        {
            Bitmap b = null; byte[] f = null; long at = Math.Min(P.Snap(_now), Math.Max(0, P.Dur - P.Frame)); var s = look ? LookShot(at, false) : SourceShot(at, PicAt(at)); if (s != null) Render(s, p => { b = new Bitmap(s.W, s.H, PixelFormat.Format24bppRgb); using (var v = new Bitmap(s.W, s.H, s.W * 4, PixelFormat.Format32bppRgb, p)) using (var g = Graphics.FromImage(b)) g.DrawImageUnscaled(v, 0, 0); using (var m = new MemoryStream()) { Png.Write(m, p, s.W, s.H); f = m.ToArray(); } }); png = f; return b;
        }
    }
}
