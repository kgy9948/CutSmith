// 훑기 파일: 키프레임이 드문 영상은 선을 옮길 때마다 앞 키프레임부터 다시 풀어야 해 느리다. 타임라인에 쓰인 부분만 작은 그림으로 뒤에서 만들어 두고
// 선이 움직이는 동안에만 쓴다 (engine\scrub.cpp). 멈춘 화면 · 재생 · 내보내기는 원본 그대로.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using NowKit;

namespace EditNow
{
    public static class Scrub
    {
        public static bool On { get => Kit.GetBool("scrub", true); set { Kit.Set("scrub", value); if (!value) { lock (Mu) { _q.Clear(); foreach (var s in _files.Keys) En.en_scrub(s, ""); _files.Clear(); } } } }
        sealed class Need { public string Path, File; public long A, B, At; }
        static readonly object Mu = new object(); static readonly Dictionary<string, string> _files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); static readonly HashSet<string> _skip = new HashSet<string>();
        static List<Need> _q = new List<Need>(); static Thread _th; static volatile bool _quit, _busy; static volatile string _now; static long _stamp = -1; static string _key = ""; static DateTime _retry;
        /// <summary>만드는 중인 영상과 진행 (0~1)</summary>
        public static string Now => _now; public static double Part; public static bool Busy => _busy;
        const long Room = 20L << 30, Span = En.TPS * 600;   // 지금 선에서 앞뒤 10분까지만 만든다 (두 시간짜리를 통째로 만들지 않게). 선이 멀리 가면 거기서 또 만든다
        static readonly Dictionary<string, long> _near = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        static string _dir; static long Free(string p) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(p))).AvailableFreeSpace; } catch { return 0; } }
        /// <summary>둘 곳. Windows 가 든 드라이브는 피한다: 20 GB 넘게 남은 다른 드라이브(SSD 먼저, 가장 많이 남은 곳)의 'CutSmith Cache', 그런 곳이 없으면 캐시 폴더. 자리가 없으면 null (만들지 않음)</summary>
        public static string Dir
        {
            get
            {
                if (_dir != null) return _dir == "" ? null : _dir; string d = Cache.Dir;
#if !LINUX
                if (!Kit.Portable) try { string sys = Path.GetPathRoot(Environment.SystemDirectory); var b = DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady && !x.Name.Equals(sys, StringComparison.OrdinalIgnoreCase) && x.AvailableFreeSpace >= Room).OrderBy(x => Spins(x.Name)).ThenByDescending(x => x.AvailableFreeSpace).ToList(); foreach (var x in b) { string q = Path.Combine(x.RootDirectory.FullName, "CutSmith Cache"); try { Directory.CreateDirectory(q); string t = Path.Combine(q, ".try"); File.WriteAllText(t, ""); File.Delete(t); d = q; break; } catch { } } } catch { }
#endif
                if (Free(d) < 3L << 30) { _dir = ""; return null; } try { Directory.CreateDirectory(d); } catch { d = Cache.Dir; } return _dir = d;
            }
        }
#if !LINUX
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t); [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint c, int[] i, int ni, byte[] o, int no, out int got, IntPtr ov);
        /// <summary>도는 디스크인가 (찾는 시간이 드는가). 모르면 그렇다고 본다. 관리자 권한은 필요 없다</summary>
        static bool Spins(string root) { try { using (var h = CreateFile(@"\\.\" + root.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { var o = new byte[12]; return h.IsInvalid || !DeviceIoControl(h, 0x2D1400, new[] { 7, 0, 0 }, 12, o, 12, out int n, IntPtr.Zero) || n < 9 || o[8] != 0; } } catch { return true; } }
#endif
        static string FileOf(string path) { string k = Cache.Key(path), d = k == null ? null : Dir; return d == null ? null : Path.Combine(d, k + "_s540.scrub"); }
        /// <summary>화면 타이머가 1초에 두 번쯤 부른다: 지금 타임라인에 필요한 것을 살피고, 모자라면 뒤에서 만든다</summary>
        public static void Tick(Ed e)
        {
            if (!On || _quit || e.Player == IntPtr.Zero) return; var at = e.P.Main.At(e.Now); if (at != null && at.Type == "video") { var m0 = e.P.MediaOf(at); if (m0 != null) { long q = at.In + (long)((e.Now - at.Start) * at.Speed); En.en_scrub_near(m0.Path, q); if (!_near.TryGetValue(m0.Path, out long o) || Math.Abs(q - o) > Span / 4) { _near[m0.Path] = q; _retry = DateTime.MinValue; } } }
            if (_stamp == e.Stamp && _key == e.Doc + "|" + e.P.Media.Count && DateTime.UtcNow < _retry) return; _stamp = e.Stamp; _key = e.Doc + "|" + e.P.Media.Count; _retry = DateTime.UtcNow.AddSeconds(20);
            var r = new Dictionary<string, Need>(StringComparer.OrdinalIgnoreCase); foreach (var c in e.P.Seqs.SelectMany(q => q.Clips).Concat(e.P.Tracks.SelectMany(t => t.Clips)))
            {
                if (c.Type != "video") continue; var m = e.P.MediaOf(c); if (m == null || m.Kind != "video" || m.Missing || _skip.Contains(m.Path) || Cache.ProxyIfReady(m) != null) continue;
                long a = Math.Max(0, c.In - En.TPS * 2), b = Math.Min(m.Dur, c.In + c.SrcLen + En.TPS * 2); if (r.TryGetValue(m.Path, out var n)) { n.A = Math.Min(n.A, a); n.B = Math.Max(n.B, b); } else r[m.Path] = new Need { Path = m.Path, A = a, B = b };
            }
            foreach (var n in r.Values) { n.At = _near.TryGetValue(n.Path, out long q) ? Math.Max(n.A, Math.Min(n.B, q)) : n.A; }
            ThreadPool.QueueUserWorkItem(_ => { try { Plan(r.Values.ToList()); } catch (Exception x) { Kit.Log("훑기 파일: " + x.Message); } });
        }
        static void Plan(List<Need> l)
        {
            lock (Mu)
            {
                if (_quit || !On) return; var q = new List<Need>(); foreach (var n in l)
                {
                    n.File = FileOf(n.Path); if (n.File == null) continue; if (!_files.ContainsKey(n.Path) && File.Exists(n.File) && En.en_scrub(n.Path, n.File) == 0) { _files[n.Path] = n.File; try { File.SetLastWriteTimeUtc(n.File, DateTime.UtcNow); } catch { } }
                    if (En.en_scrub_share(n.Path, Math.Max(n.A, n.At - Span / 2), Math.Min(n.B, n.At + Span / 2)) < .9999) q.Add(n);
                }
                _q = q; if (q.Count == 0) return; if (_th == null) { _th = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "scrub" }; _th.Start(); } Monitor.Pulse(Mu);
            }
        }
        static void Work()
        {
            while (!_quit)
            {
                Need n; lock (Mu) { while (_q.Count == 0 && !_quit) Monitor.Wait(Mu); if (_quit) return; n = _q[0]; _q.RemoveAt(0); _busy = true; _now = n.Path; Part = 0; }
                try
                {
                    double min = (n.B - n.A) / (double)En.TPS / 60; long step = min > 60 ? En.TPS / 16 : min > 20 ? En.TPS / 31 : 0; var j = MiniJson.O("src", n.Path, "out", n.File, "h", 540, "a", n.A, "b", n.B, "step", step, "near", n.At, "span", Span, "rest", .5);
                    int r = En.Job("scrub", MiniJson.Write(j), (p, i) => { Part = p; Cache.Ping(); while ((Cache.Hold || Queue.Running) && !_quit && On) Thread.Sleep(40); return !_quit && On; }, out var info); lock (Mu) { if (r == 0) _files[n.Path] = n.File; else if (r != 1) { _skip.Add(n.Path); if (r < 0) Kit.Log("훑기 파일을 만들지 못함: " + En.Error); } } if (r == 0) Trim();
                }
                catch (Exception x) { Kit.Log("훑기 파일: " + x.Message); lock (Mu) _skip.Add(n.Path); }
                if (!On) En.en_scrub(n.Path, ""); _busy = false; _now = null; Cache.Ping();
            }
        }
        static IEnumerable<FileInfo> Files() { var d = Dir; if (d == null) return new FileInfo[0]; try { return new DirectoryInfo(d).GetFiles("*.scrub"); } catch { return new FileInfo[0]; } }
        /// <summary>디스크 캐시 상한만큼만, 오래 안 쓴 것부터 지운다 (지금 쓰는 것은 둔다)</summary>
        public static void Trim() { try { HashSet<string> use; lock (Mu) use = new HashSet<string>(_files.Values.Concat(_q.Select(x => x.File)), StringComparer.OrdinalIgnoreCase); var fs = Files().OrderBy(f => f.LastWriteTimeUtc).ToList(); long sum = fs.Sum(f => f.Length), cap = (long)Prefs.DiskMB << 20; foreach (var f in fs) { bool old = f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30); if (sum <= cap && !old || use.Contains(f.FullName)) continue; try { long n = f.Length; f.Delete(); sum -= n; } catch { } } } catch { } }
        /// <summary>모두 몇 바이트인지 (설정에 보임)</summary>
        public static long All() => Files().Sum(f => f.Length);
        public static long Bytes() { try { return string.Equals(Dir, Cache.Dir, StringComparison.OrdinalIgnoreCase) ? 0 : Files().Sum(f => f.Length); } catch { return 0; } }
        /// <summary>캐시 비우기: 쓰던 것을 놓고 지운다. 다음에 필요하면 다시 만든다</summary>
        public static void Clear() { lock (Mu) { foreach (var s in _files.Keys) En.en_scrub(s, ""); _files.Clear(); _skip.Clear(); _q.Clear(); } foreach (var f in Files()) try { f.Delete(); } catch { } _stamp = -1; }
        public static void Again() { _quit = false; _th = null; _stamp = -1; }
        public static void Quit() { _quit = true; lock (Mu) { _q.Clear(); Monitor.PulseAll(Mu); } for (int i = 0; i < 60 && _busy; i++) Thread.Sleep(30); }
    }
}
