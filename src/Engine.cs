// EditNow 엔진(engine\EditNow.Engine.dll, C++) 연결
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using NowKit;

namespace EditNow
{
    public static class En
    {
        public const long TPS = 705600000;
        const string D = "CutSmith.Engine.dll";
        const UnmanagedType U8 = (UnmanagedType)48;   // LPUTF8Str
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Progress(double frac, IntPtr info, IntPtr user);
        [StructLayout(LayoutKind.Sequential)] public struct State { public int Playing, Hw, Warp, RenderW, RenderH, Dropped; public long Pos; public float Fps, L, R; public long Vram; public int Readers; }

        [DllImport(D)] static extern int en_init([MarshalAs(UnmanagedType.LPWStr)] string log, [MarshalAs(U8)] string opts);
        [DllImport(D)] static extern IntPtr en_error();
        [DllImport(D)] static extern IntPtr en_info();
        [DllImport(D)] public static extern IntPtr en_open([MarshalAs(U8)] string opts);
#if LINUX
        [DllImport(D, EntryPoint = "en_attach")] static extern void en_attach0(IntPtr h, IntPtr hwnd, int w, int hh, uint back); [DllImport(D, EntryPoint = "en_close")] static extern void en_close0(IntPtr h);
        /// <summary>리눅스: 엔진은 메모리에 그리고, 컨트롤이 그것을 제 자리에 얹는다</summary>
        public static void en_attach(IntPtr h, IntPtr hwnd, int w, int hh, uint back) { System.Windows.Forms.Video.Bind(h, hwnd, w, hh); en_attach0(h, hwnd, w, hh, back); } public static void en_close(IntPtr h) { System.Windows.Forms.Video.Drop(h); en_close0(h); }
#else
        [DllImport(D)] public static extern void en_close(IntPtr h);
        [DllImport(D)] public static extern void en_attach(IntPtr h, IntPtr hwnd, int w, int hh, uint back);
#endif
        [DllImport(D)] public static extern int en_timeline(IntPtr h, [MarshalAs(U8)] string json);
        [DllImport(D)] public static extern void en_seek(IntPtr h, long t);
        [DllImport(D)] public static extern int en_scrub([MarshalAs(U8)] string src, [MarshalAs(U8)] string file); [DllImport(D)] public static extern void en_scrub_near([MarshalAs(U8)] string src, long t); [DllImport(D)] public static extern double en_scrub_share([MarshalAs(U8)] string src, long a, long b); [DllImport(D)] public static extern int en_shown(IntPtr h, out long pos, out double at, out int kind);
        [DllImport(D)] public static extern void en_play(IntPtr h, double rate);
        [DllImport(D)] public static extern void en_pause(IntPtr h);
        [DllImport(D)] public static extern void en_loop(IntPtr h, long a, long b);
        [DllImport(D)] public static extern void en_set(IntPtr h, double quality, int proxy, float volume, int readers, int cacheMB);
        [DllImport(D)] public static extern void en_state(IntPtr h, out State s);
        [DllImport(D)] public static extern int en_levels(IntPtr h, [Out] long[] ids, [Out] float[] lr, int cap);
        [DllImport(D)] public static extern void en_trim(IntPtr h); [DllImport(D)] public static extern void en_device(IntPtr h, [MarshalAs(U8)] string id);
        [DllImport(D)] public static extern int en_frame(IntPtr h, long t, int w, int hh, IntPtr bgra);
        [DllImport(D)] public static extern int en_shot(IntPtr h, [MarshalAs(U8)] string json, long t, int w, int hh, IntPtr bgra);
        [DllImport(D)] static extern IntPtr en_fxerror(IntPtr h, [MarshalAs(U8)] string id);
        [DllImport(D)] public static extern void en_fxreload(IntPtr h);
        [DllImport(D)] public static extern void en_forget(IntPtr h, [MarshalAs(U8)] string path);
        [DllImport(D)] static extern int en_probe([MarshalAs(U8)] string path, byte[] buf, int cap);
        [DllImport(D)] static extern int en_detect(byte[] buf, int cap);
        [DllImport(D)] static extern int en_gpus(byte[] buf, int cap);
        [DllImport(D)] static extern int en_ai(byte[] buf, int cap);
        [DllImport(D)] public static extern int en_wave([MarshalAs(U8)] string path, int stream, [MarshalAs(U8)] string outp, Progress cb, IntPtr u);
        [DllImport(D)] public static extern int en_keyframes([MarshalAs(U8)] string path, [Out] long[] buf, int cap, Progress cb, IntPtr u);
        [DllImport(D)] static extern int en_job([MarshalAs(U8)] string kind, [MarshalAs(U8)] string json, Progress cb, IntPtr u);
        [DllImport(D)] public static extern int en_measure([MarshalAs(U8)] string json, long a, long b, out float peak, out float rms);
        [DllImport(D)] public static extern int en_text_size([MarshalAs(U8)] string json, int w, int h, int[] size);
        [DllImport(D)] public static extern int en_lufs([MarshalAs(U8)] string json, long a, long b, out double integ, out double shortMax, out double peak);
        [DllImport(D)] public static extern IntPtr en_thumb_open([MarshalAs(U8)] string path);
        [DllImport(D)] public static extern void en_thumb_close(IntPtr h);
        [DllImport(D)] public static extern int en_thumb_get(IntPtr h, long t, int height, byte[] bgra, int cap, int exact);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string p, IntPtr r, uint f);

        public static string EngineDir => Path.Combine(Kit.ExeDir, "engine");
        public static string LoadError;
        static bool _ok;
        /// <summary>엔진을 불러온다. 실패하면 LoadError 에 까닭</summary>
        public static bool Init()
        {
            if (_ok) return true;
            Environment.SetEnvironmentVariable("SVT_LOG", "1"); string p = Path.Combine(EngineDir, D);
            if (LoadLibraryEx(p, IntPtr.Zero, 8) == IntPtr.Zero) { LoadError = "engine\\" + D + " (" + new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message + ")"; Kit.Log("엔진: " + LoadError); return false; }
            Directory.CreateDirectory(Kit.DataDir); Reinit();
#if LINUX
            TextDraw.Start();
#endif
            
            return _ok = true;
        }
        /// <summary>가속 · 캐시 설정을 엔진에 다시 알린다 (재생기는 다시 열어야 적용)</summary>
        public static void Reinit()
        {
            en_init(Path.Combine(Kit.DataDir, "engine.log"), MiniJson.Write(MiniJson.O("decode", Prefs.Decode, "adapter", Prefs.Adapter, "readers", Prefs.Readers, "cacheMB", Prefs.CacheMB)));
        }
        public static string FxDirs => Path.Combine(Kit.ExeDir, "effects") + "|" + UserFxDir;
        public static string FxCacheDir { get { string d = Path.Combine(Cache.Dir, "fx"); try { Directory.CreateDirectory(d); } catch { } return d; } }
        public static string UserFxDir => Path.Combine(Kit.DataDir, "effects");

        public static string Str(IntPtr p) { if (p == IntPtr.Zero) return ""; int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b); }
        public static string Error => Str(en_error()); public static string InfoText => Str(en_info());
        public static string FxError(IntPtr h, string id) => Str(en_fxerror(h, id));
        delegate int Fill(byte[] b, int cap);
        static object Json(Fill f) { var b = new byte[65536]; int n = f(b, b.Length); if (n < 0) { b = new byte[-n]; n = f(b, b.Length); } return n <= 0 ? null : MiniJson.Parse(Encoding.UTF8.GetString(b, 0, n)); }
        public static object Probe(string path) => Json((b, c) => en_probe(path, b, c));
        public static object Detect() => Json(en_detect);
        public static object Gpus() => Json(en_gpus); public static object Ai() => Json(en_ai);

        /// <summary>긴 작업. 돌려주는 값: 0 끝 · 1 취소 · 음수 실패. info = 결과 JSON 또는 오류 글</summary>
        public static int Job(string kind, string json, Func<double, string, bool> progress, out object info)
        {
            Progress cb = (f, i, u) => { try { return progress != null && !progress(f, Str(i)) ? 1 : 0; } catch { return 1; } };
            int r = en_job(kind, json, cb, IntPtr.Zero); GC.KeepAlive(cb);
            info = r == 0 ? MiniJson.Parse(Str(en_info())) : Error; return r;
        }
    }

    /// <summary>설정 값 (Kit 설정 파일)</summary>
    public static class Prefs
    {
        public static int Decode { get => (int)Kit.GetNum("decode", 0); set => Kit.Set("decode", value); }
        /// <summary>프로젝트와 다른 영상: 0 묻기 · 1 프로젝트를 영상에 · 2 영상을 프로젝트에 · 3 맞추지 않기</summary>
        public static int Match { get => Math.Max(0, Math.Min(3, (int)Kit.GetNum("match", 0))); set => Kit.Set("match", value); } public static int MatchFit { get => (int)Kit.GetNum("match.fit", 0); set => Kit.Set("match.fit", value); } public static int MatchHow { get => (int)Kit.GetNum("match.how", 1); set => Kit.Set("match.how", value); }
        public static int Adapter { get => (int)Kit.GetNum("adapter", -1); set => Kit.Set("adapter", value); }
        public static string Encoder { get => Kit.Get("encoder", "auto"); set => Kit.Set("encoder", value); }
        static double RamGB { get { try { return 
#if LINUX
            GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0;
#else
            new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824.0;
#endif
         } catch { return 8; } } }
        /// <summary>프레임 캐시 상한(MB). 기본은 PC 메모리에 맞춰 128~384</summary>
        public static int CacheMB { get => (int)Kit.GetNum("cache.mb", RamGB < 7 ? 128 : RamGB < 15 ? 256 : 384); set => Kit.Set("cache.mb", value); }
        public static int Readers { get => (int)Kit.GetNum("cache.readers", RamGB < 7 ? 3 : 5); set => Kit.Set("cache.readers", value); }
        public static int ThumbMB { get => (int)Kit.GetNum("cache.thumb", 32); set => Kit.Set("cache.thumb", value); }
        public static int DiskMB { get => (int)Kit.GetNum("cache.disk", 4096); set => Kit.Set("cache.disk", value); }
        public static double Quality { get => Kit.GetNum("preview.quality", 1); set => Kit.Set("preview.quality", value); }
        public static bool UseProxy { get => Kit.GetBool("proxy.use", true); set => Kit.Set("proxy.use", value); }
        public static int ProxyAuto { get => (int)Kit.GetNum("proxy.auto", 0); set => Kit.Set("proxy.auto", value); }   // 0 안 함 · N = 세로 N 넘으면
        public static int ProxyH { get => (int)Kit.GetNum("proxy.h", 540); set => Kit.Set("proxy.h", value); }
        public static double Volume { get => Kit.GetNum("volume", 1); set => Kit.Set("volume", value); }
        /// <summary>담은 장면을 놓는 길이(초) · 놓는 자리 · 보이는 그대로인지. 마지막에 쓴 대로</summary>
        public static double StillSec { get => Math.Max(.04, Math.Min(600, Kit.GetNum("still.sec", 2))); set => Kit.Set("still.sec", Math.Round(value, 3)); } public static int StillAt { get => Math.Max(0, Math.Min(3, (int)Kit.GetNum("still.at", 0))); set => Kit.Set("still.at", value); } public static bool StillLook { get => Kit.GetBool("still.look", true); set => Kit.Set("still.look", value); }
        public static bool FixedNow { get => Kit.GetBool("now.fixed", true); set => Kit.Set("now.fixed", value); }
        public static bool Snap { get => Kit.GetBool("snap", true); set => Kit.Set("snap", value); } public static bool SnapLine { get => Kit.GetBool("snap.line", true); set => Kit.Set("snap.line", value); }
        public static int AutoSaveSec { get => (int)Kit.GetNum("autosave", 20); set => Kit.Set("autosave", value); }
        public static Edition Edition { get => (Edition)Math.Max(0, Math.Min((int)EditionInfo.Max, (int)Kit.GetNum("edition", 0))); set => Kit.Set("edition", (int)value); }
        public static string OutDev { get => Kit.Get("out.dev", ""); set => Kit.Set("out.dev", value); }
        public static string LastDir { get => Kit.Get("lastdir", ""); set => Kit.Set("lastdir", value); }
    }

    public enum Edition { Cuts, Edits, Acts }
    public static class EditionInfo
    {
        /// <summary>지금 버전에 들어 있는 가장 높은 판</summary>
        public const Edition Max = Edition.Acts;
        public static readonly string[] Names = { "Cuts", "Edits", "Acts" };
        public static readonly string[] Desc = { "자르고 잇기", "트랙 · 자막 · 소리", "효과 · 합성 · 소리 효과" };
    }
}
