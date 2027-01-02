// 디스크 캐시와 백그라운드 작업: 썸네일 · 파형 · 키프레임 · 프록시. 메모리에는 상한만큼만 남기고 나머지는 디스크에서 다시 읽는다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using NowKit;

namespace EditNow
{
    public static class Cache
    {
        /// <summary>재생 중에는 뒤에서 하는 분석(파형 · 키프레임)을 잠깐 멈춰 디스크와 CPU 를 양보한다</summary>
        public static volatile bool Hold; static void Wait() { while (Hold && !_quit) Thread.Sleep(60); }
#if LINUX
        static string AppRoot => Kit.CacheDir;
#else
        static string AppRoot => Kit.Moved(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Kit.Meta.Name);
#endif
        public static string Dir { get { if (_dir == null) { _dir = Kit.Portable ? Path.Combine(Kit.DataDir, "cache") : Path.Combine(AppRoot, "cache"); try { Directory.CreateDirectory(_dir); } catch (Exception ex) { Kit.Log("캐시 폴더: " + ex.Message); } } return _dir; } }
        static string _dir;
        /// <summary>새로 준비된 것이 있음 (백그라운드 스레드에서 부름)</summary>
        public static event Action Updated;
        static readonly object Mu = new object();
        static readonly Dictionary<string, string> _keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>파일이 바뀌면 달라지는 열쇠 (경로 · 크기 · 고친 시각)</summary>
        public static string Key(string path)
        {
            lock (Mu) if (_keys.TryGetValue(path, out var k)) return k;
            string s; try { var f = new FileInfo(path); s = path.ToLowerInvariant() + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks; } catch { return null; }
            using (var m = MD5.Create()) s = string.Concat(m.ComputeHash(Encoding.UTF8.GetBytes(s)).Take(10).Select(b => b.ToString("x2"))); lock (Mu) _keys[path] = s; return s;
        }
        public static void Forget(string path) { lock (Mu) { _keys.Remove(path); _proxy.Clear(); } }

        // ── 썸네일 ──
        struct TKey : IEquatable<TKey> { public string K; public int H; public long T; public bool Equals(TKey o) => T == o.T && H == o.H && K == o.K; public override bool Equals(object o) => o is TKey t && Equals(t); public override int GetHashCode() => (K.GetHashCode() * 31 + H) * 31 + T.GetHashCode(); }
        sealed class TItem { public TKey Key; public Bitmap B; public int Bytes; }
        sealed class Req { public TKey Key; public string Path; public bool Exact; }
        static readonly Dictionary<TKey, LinkedListNode<TItem>> _mem = new Dictionary<TKey, LinkedListNode<TItem>>(); static readonly LinkedList<TItem> _lru = new LinkedList<TItem>(); static long _memBytes;
        static readonly LinkedList<Req> _want = new LinkedList<Req>(); static readonly HashSet<TKey> _pend = new HashSet<TKey>(); static readonly Dictionary<TKey, int> _fail = new Dictionary<TKey, int>(); static readonly List<Thread> _tw = new List<Thread>();
        public static long ThumbBytes { get { lock (_mem) return _memBytes; } }
        /// <summary>t(원본 시간) 근처의 작은 그림. 없으면 만들기를 부탁하고 null. 돌려준 그림은 그리는 동안만 쓴다(UI 스레드)</summary>
        public static Bitmap Thumb(Media m, long t, int h, bool exact = false)
        {
            string k = Key(m.Path); if (k == null || !m.Video) return null; var key = new TKey { K = k, H = h, T = exact ? t : t | 1L << 62 };
            lock (_mem)
            {
                if (_mem.TryGetValue(key, out var n)) { if (_lru.First != n) { _lru.Remove(n); _lru.AddFirst(n); } return n.Value.B; }
                if (_fail.TryGetValue(key, out int f) && f >= 2) return null;
                if (_pend.Add(key)) { { var rq = new Req { Key = key, Path = m.Path, Exact = exact }; if (exact) { var at = _want.First; while (at != null && !at.Value.Exact) at = at.Next; if (at == null) _want.AddLast(rq); else _want.AddBefore(at, rq); } else _want.AddFirst(rq); } /* 빨리 되는 것(키프레임)부터 보여 주고 정확한 것으로 바꾼다 */ while (_want.Count > 300) { _pend.Remove(_want.Last.Value.Key); _want.RemoveLast(); } Monitor.Pulse(_mem); }
                while (_tw.Count < 2) { var th = new Thread(ThumbWorker) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "thumbs" }; _tw.Add(th); th.Start(); }
            }
            return null;
        }
        /// <summary>아직 만들지 못한 자리에 잠깐 쓸 그림: 같은 영상의 가장 가까운 때, 다른 크기라도. 확대나 판을 바꿀 때 회색 칸이 번쩍이지 않게</summary>
        public static Bitmap Near(Media m, long t)
        {
            string k = Key(m.Path); if (k == null) return null; lock (_mem) { Bitmap b = null; long best = long.MaxValue; int n = 0; for (var x = _lru.First; x != null && n < 500; x = x.Next, n++) { if (x.Value.Key.K != k) continue; long d = Math.Abs((x.Value.Key.T & ~(1L << 62)) - t); if (d < best) { best = d; b = x.Value.B; } } return b; }
        }
        static readonly Dictionary<string, Pack> _packs = new Dictionary<string, Pack>();
        static Pack PackOf(string k, int h) { string f = Path.Combine(Dir, k + "_" + h + ".thm"); lock (_packs) { if (!_packs.TryGetValue(f, out var p)) { if (_packs.Count > 64) _packs.Clear(); _packs[f] = p = new Pack(f); } return p; } }
        /// <summary>한 영상의 썸네일을 한 파일에 이어 붙여 둔다 (파일 수천 개를 만들지 않도록)</summary>
        sealed class Pack
        {
            readonly string _f; readonly Dictionary<long, KeyValuePair<long, int>> _ix = new Dictionary<long, KeyValuePair<long, int>>();
            public Pack(string f)
            {
                _f = f; try { if (!File.Exists(f)) return; File.SetLastWriteTimeUtc(f, DateTime.UtcNow); using (var r = new BinaryReader(File.Open(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) { long n = r.BaseStream.Length, p = 0; while (p + 12 <= n) { r.BaseStream.Position = p; long t = r.ReadInt64(); int len = r.ReadInt32(); if (len <= 0 || p + 12 + len > n) break; _ix[t] = new KeyValuePair<long, int>(p + 12, len); p += 12 + len; } } } catch { _ix.Clear(); }
            }
            public byte[] Get(long t) { lock (this) { if (!_ix.TryGetValue(t, out var e)) return null; try { using (var s = File.Open(_f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { s.Position = e.Key; var b = new byte[e.Value]; int n = 0; while (n < b.Length) { int r = s.Read(b, n, b.Length - n); if (r <= 0) return null; n += r; } return b; } } catch { return null; } } }
            public void Put(long t, byte[] b) { lock (this) { if (_ix.ContainsKey(t)) return; try { using (var s = File.Open(_f, FileMode.Append, FileAccess.Write, FileShare.Read)) { long p = s.Position; s.Write(BitConverter.GetBytes(t), 0, 8); s.Write(BitConverter.GetBytes(b.Length), 0, 4); s.Write(b, 0, b.Length); _ix[t] = new KeyValuePair<long, int>(p + 12, b.Length); } } catch { } } }
        }
        static readonly ImageCodecInfo Jpg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
        static void ThumbWorker()
        {
            IntPtr dec = IntPtr.Zero; string open = null; byte[] buf = null;
            while (true)
            {
                Req q = null;
                lock (_mem) { if (_want.Count == 0 && dec != IntPtr.Zero) Monitor.Wait(_mem, 3000); if (_want.Count > 0) { q = _want.First.Value; _want.RemoveFirst(); } }
                if (q == null) { if (dec != IntPtr.Zero) { En.en_thumb_close(dec); dec = IntPtr.Zero; open = null; buf = null; } lock (_mem) while (_want.Count == 0) Monitor.Wait(_mem); continue; }   // 쉬면 디코더와 버퍼를 놓아 준다
                Bitmap bm = null; long t = q.Key.T & ~(1L << 62); int h = q.Key.H;
                try
                {
                    var pack = PackOf(q.Key.K, h); var jb = pack.Get(q.Key.T);
                    if (jb != null) using (var im = Image.FromStream(new MemoryStream(jb))) { bm = new Bitmap(im.Width, im.Height, PixelFormat.Format32bppPArgb); bm.SetResolution(96, 96); using (var g = Graphics.FromImage(bm)) g.DrawImage(im, new Rectangle(0, 0, bm.Width, bm.Height)); }
                    if (bm == null)
                    {
                        if (open != q.Path) { if (dec != IntPtr.Zero) En.en_thumb_close(dec); dec = En.en_thumb_open(q.Path); open = q.Path; }
                        if (dec != IntPtr.Zero)
                        {
                            int cap = h * h * 4 * 5; if (buf == null || buf.Length < cap) buf = new byte[cap]; int w = En.en_thumb_get(dec, t, h, buf, buf.Length, q.Exact ? 1 : 0);
                            if (w > 0)
                            {
                                bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb); bm.SetResolution(96, 96); var d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); for (int y = 0; y < h; y++) Marshal.Copy(buf, y * w * 4, d.Scan0 + y * d.Stride, w * 4); bm.UnlockBits(d);
                                using (var ms = new MemoryStream()) using (var ep = new EncoderParameters(1)) { ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 82L); bm.Save(ms, Jpg, ep); pack.Put(q.Key.T, ms.ToArray()); }
                            }
                        }
                    }
                }
                catch (Exception ex) { Kit.Log("썸네일: " + ex.Message); }
                lock (_mem)
                {
                    _pend.Remove(q.Key); if (bm == null) { _fail.TryGetValue(q.Key, out int f); _fail[q.Key] = f + 1; }
                    else if (!_mem.ContainsKey(q.Key)) { var it = new TItem { Key = q.Key, B = bm, Bytes = bm.Width * bm.Height * 4 }; _mem[q.Key] = _lru.AddFirst(it); _memBytes += it.Bytes; }
                }
                Notify();
            }
        }
        /// <summary>UI 스레드에서: 상한을 넘은 썸네일을 버린다 (그리는 중인 그림을 다른 스레드가 버리지 않도록)</summary>
        public static void TrimThumbs(long cap = -1)
        {
            if (cap < 0) cap = (long)Prefs.ThumbMB << 20; lock (_mem) while (_memBytes > cap && _lru.Last != null) { var n = _lru.Last; _lru.RemoveLast(); _mem.Remove(n.Value.Key); _memBytes -= n.Value.Bytes; n.Value.B.Dispose(); }
        }
        public static void Ping() => Notify(); static int _nt; static void Notify() { if (Interlocked.Exchange(ref _nt, 1) == 1) return; ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(40); Interlocked.Exchange(ref _nt, 0); Updated?.Invoke(); }); }

        // ── 파형 · 키프레임 (한 줄로 차례차례) ──
        static readonly LinkedList<KeyValuePair<string, Action>> _jobs = new LinkedList<KeyValuePair<string, Action>>(); static readonly HashSet<string> _jobKeys = new HashSet<string>(); static Thread _jw; public static volatile string Busy = ""; public static volatile int BusyPct; static volatile bool _quit;
        static void Enqueue(string key, Action a, bool first = false)
        {
            lock (_jobs) { if (!_jobKeys.Add(key)) return; var e = new KeyValuePair<string, Action>(key, a); if (first) _jobs.AddFirst(e); else _jobs.AddLast(e); Monitor.Pulse(_jobs); if (_jw == null) { _jw = new Thread(JobWorker) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "analyze" }; _jw.Start(); } }
        }
        static void JobWorker()
        {
            while (true)
            {
                KeyValuePair<string, Action> j; lock (_jobs) { while (_jobs.Count == 0) Monitor.Wait(_jobs); j = _jobs.First.Value; _jobs.RemoveFirst(); }
                try { j.Value(); } catch (Exception ex) { Kit.Log("분석: " + ex.Message); } Busy = ""; lock (_jobs) _jobKeys.Remove(j.Key); Notify();
            }
        }
        static En.Progress Prog(string what) { Busy = what; BusyPct = 0; return (f, i, u) => { BusyPct = (int)(f * 100); Wait(); return _quit ? 1 : 0; }; }
        public sealed class Wave { public byte[] D; public int N; public long Used; public sbyte Lo(int i) => (sbyte)D[16 + i * 2]; public sbyte Hi(int i) => (sbyte)D[17 + i * 2]; }
        static readonly Dictionary<string, Wave> _wave = new Dictionary<string, Wave>(); static readonly HashSet<string> _bad = new HashSet<string>(); static long _tick;
        /// <summary>1초에 100칸, 칸마다 최소 · 최대. 아직 없으면 null</summary>
        public static Wave WaveOf(Media m, int stream = -1)
        {
            if (m.Audio == 0) return null; string k = Key(m.Path); if (k == null) return null; k += "_a" + stream;
            lock (_wave) { if (_wave.TryGetValue(k, out var w)) { w.Used = ++_tick; return w; } if (_bad.Contains(k)) return null; }
            string f = Path.Combine(Dir, k + ".wv"), p = m.Path;
            Enqueue(k, () => { if (!File.Exists(f)) { var cb = Prog(p); int r = En.en_wave(p, stream, f, cb, IntPtr.Zero); GC.KeepAlive(cb); if (r != 0) { lock (_wave) _bad.Add(k); return; } } LoadWave(k, f); }, File.Exists(f)); return null;
        }
        static void LoadWave(string k, string f) { var w = new Wave { D = File.ReadAllBytes(f) }; try { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); } catch { } w.N = (w.D.Length - 16) / 2; lock (_wave) { w.Used = ++_tick; _wave[k] = w; long sum = _wave.Values.Sum(x => (long)x.D.Length); foreach (var o in _wave.OrderBy(x => x.Value.Used).ToList()) { if (sum <= 24 << 20 || o.Value == w) break; sum -= o.Value.D.Length; _wave.Remove(o.Key); } } }
        /// <summary>지금 스레드에서 끝까지 (조용한 구간 찾기 · 명령줄)</summary>
        public static Wave WaveNow(Media m, int stream = -1)
        {
            string k = Key(m.Path); if (k == null || m.Audio == 0) return null; k += "_a" + stream; lock (_wave) if (_wave.TryGetValue(k, out var w)) return w; string f = Path.Combine(Dir, k + ".wv"); if (!File.Exists(f)) { En.Progress cb = (a, b, c) => 0; if (En.en_wave(m.Path, stream, f, cb, IntPtr.Zero) != 0) return null; GC.KeepAlive(cb); }
            LoadWave(k, f); lock (_wave) return _wave.TryGetValue(k, out var x) ? x : null;
        }
        static readonly Dictionary<string, long[]> _kf = new Dictionary<string, long[]>();
        public static long[] Keyframes(Media m) { string k = Key(m.Path); if (k == null || m.Kind != "video") return null; lock (_kf) if (_kf.TryGetValue(k, out var v)) return v; var md = m; Enqueue(k + "k", () => KeyframesNow(md)); return null; }
        /// <summary>이미 살펴봤나 (새로 부탁하지 않음)</summary>
        public static bool KnowsKeyframes(Media m) { string k = Key(m.Path); if (k == null || m.Kind != "video") return false; lock (_kf) return _kf.ContainsKey(k); }
        public static long[] KeyframesNow(Media m)
        {
            string k = Key(m.Path); if (k == null) return new long[0]; lock (_kf) if (_kf.TryGetValue(k, out var v)) return v; string f = Path.Combine(Dir, k + ".kf"); long[] a;
            if (File.Exists(f)) { var b = File.ReadAllBytes(f); a = new long[b.Length / 8]; Buffer.BlockCopy(b, 0, a, 0, a.Length * 8); try { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); } catch { } }
            else { a = new long[200000]; var cb = Prog(m.Path); int n = En.en_keyframes(m.Path, a, a.Length, cb, IntPtr.Zero); GC.KeepAlive(cb); if (n < 0) { if (!_quit) lock (_kf) _kf[k] = new long[0]; return new long[0]; } Array.Resize(ref a, Math.Min(n, a.Length)); var b = new byte[a.Length * 8]; Buffer.BlockCopy(a, 0, b, 0, b.Length); File.WriteAllBytes(f, b); }
            lock (_kf) _kf[k] = a; return a;
        }

        // ── 프록시 ──
        public sealed class ProxyJob { public string Path; public double P; public bool Cancel; public string Error; }
        static readonly Dictionary<string, string> _proxy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); static readonly List<ProxyJob> _pq = new List<ProxyJob>(); static Thread _pw;
        public static event Action ProxyChanged;
        static string ProxyFile(string path) { string k = Key(path); return k == null ? null : Path.Combine(Dir, k + "_p" + Prefs.ProxyH + ".enproxy.mkv"); }
        /// <summary>쓸 수 있는 프록시 경로 (없거나 끄면 null)</summary>
        public static string ProxyIfReady(Media m) { if (!Prefs.UseProxy || m == null || m.Kind != "video") return null; return ProxyOf(m); }
        public static string ProxyOf(Media m) { lock (Mu) if (_proxy.TryGetValue(m.Path, out var p)) return p; string f = ProxyFile(m.Path); if (f != null && !File.Exists(f)) f = null; lock (Mu) _proxy[m.Path] = f; return f; }
        public static ProxyJob ProxyState(Media m) { lock (_pq) return _pq.FirstOrDefault(j => string.Equals(j.Path, m.Path, StringComparison.OrdinalIgnoreCase)); }
        public static void MakeProxy(Media m)
        {
            if (m.Kind != "video" || ProxyOf(m) != null) return; lock (_pq) { _pq.RemoveAll(j => j.Path == m.Path && j.Error != null); if (_pq.Any(j => j.Path == m.Path)) return; _pq.Add(new ProxyJob { Path = m.Path }); Monitor.Pulse(_pq); if (_pw == null) { _pw = new Thread(ProxyWorker) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "proxy" }; _pw.Start(); } } ProxyChanged?.Invoke();
        }
        public static void CancelProxy(Media m) { lock (_pq) { var j = _pq.FirstOrDefault(x => x.Path == m.Path); if (j != null) j.Cancel = true; } ProxyChanged?.Invoke(); }
        public static void DeleteProxy(Media m) { string p = ProxyOf(m); lock (Mu) _proxy.Remove(m.Path); if (p != null) try { File.Delete(p); } catch { } ProxyChanged?.Invoke(); }
        static void ProxyWorker()
        {
            while (true)
            {
                ProxyJob j; lock (_pq) { while ((j = _pq.FirstOrDefault(x => x.Error == null)) == null) Monitor.Wait(_pq); }
                string f = ProxyFile(j.Path); int r = j.Cancel || f == null ? 1 : En.Job("proxy", MiniJson.Write(MiniJson.O("src", j.Path, "out", f, "h", Prefs.ProxyH, "encoder", Prefs.Encoder)), (p, i) => { j.P = p; Notify(); return !j.Cancel && !_quit; }, out var info);
                lock (_pq) { if (r == 0 || r == 1) _pq.Remove(j); else { j.Error = En.Error; Kit.Log("프록시 실패 " + j.Path + ": " + j.Error); } } lock (Mu) _proxy.Remove(j.Path); ProxyChanged?.Invoke();
            }
        }
        public static bool ProxyBusy { get { lock (_pq) return _pq.Any(j => j.Error == null); } }

        // ── 정리 ──
        public static long DiskBytes() { try { return new DirectoryInfo(Dir).GetFiles().Sum(f => f.Length) + Scrub.Bytes(); } catch { return 0; } }
        public static void Clear() { Scrub.Clear(); lock (_packs) _packs.Clear(); foreach (var f in Directory.GetFiles(Dir)) try { File.Delete(f); } catch { } lock (Mu) _proxy.Clear(); lock (_wave) _wave.Clear(); lock (_kf) _kf.Clear(); ProxyChanged?.Invoke(); }
        /// <summary>상한을 넘으면 오래 안 쓴 것부터 지운다</summary>
        public static void TrimDisk(IEnumerable<string> keep = null)
        {
            try
            {
                var ks = new HashSet<string>((keep ?? new string[0]).Select(Key).Where(k => k != null)); var fs = new DirectoryInfo(Dir).GetFiles().OrderBy(f => f.LastWriteTimeUtc).ToList(); long sum = fs.Sum(f => f.Length), cap = (long)Prefs.DiskMB << 20;
                foreach (var f in fs) { if (f.Name.EndsWith(".enpart") || f.Name.EndsWith(".part")) { if (f.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-6)) f.Delete(); continue; } if (sum <= cap) continue; if (ks.Contains(f.Name.Split('_', '.')[0])) continue; sum -= f.Length; try { f.Delete(); } catch { } }
            }
            catch (Exception ex) { Kit.Log("캐시 정리: " + ex.Message); }
        }
        /// <summary>같은 프로세스에서 창을 다시 만들 때 (시험)</summary>
        public static void Again() { _quit = false; }
        public static void Quit() { _quit = true; lock (_pq) foreach (var j in _pq) j.Cancel = true; for (int i = 0; i < 40 && (Busy != "" || ProxyBusy); i++) Thread.Sleep(50); }
    }
}
