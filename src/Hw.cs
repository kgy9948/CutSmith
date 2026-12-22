// 하드웨어 가속: 실제로 한 장씩 풀고 압축해 본 결과를 기억한다 (GPU · 드라이버 · 앱 버전이 바뀌면 다시 확인)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NowKit;

namespace EditNow
{
    public static class Hw
    {
        public static object Info; public static volatile bool Busy; public static event Action Ready; static string FileP => Path.Combine(Kit.DataDir, "hw.json"); static string _sig;
        static string Sig() { if (_sig != null) return _sig; var o = En.Gpus(); return _sig = Kit.Version + "|" + MiniJson.Write(o); }
        public static void Start(bool force = false)
        {
            if (Busy) return; if (!force && Info == null) try { var o = MiniJson.Parse(File.ReadAllText(FileP)); if (MiniJson.Str(o, "sig") == Sig()) Info = MiniJson.Get(o, "hw"); } catch { }
            if (Info != null && !force) { Ready?.Invoke(); return; } Busy = true; var th = new Thread(() => { Detect(); Busy = false; Ready?.Invoke(); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; th.Start();
        }
        public static object Now() { if (Info == null) { try { var o = MiniJson.Parse(File.ReadAllText(FileP)); if (MiniJson.Str(o, "sig") == Sig()) Info = MiniJson.Get(o, "hw"); } catch { } if (Info == null) Detect(); } return Info; }
        static void Detect() { try { Info = En.Detect(); File.WriteAllText(FileP, MiniJson.Write(MiniJson.O("sig", Sig(), "hw", Info))); } catch (Exception ex) { Kit.Log("가속 확인: " + ex.Message); } }
        public static bool Enc(string codec, string vendor, bool ten = false) => MiniJson.Bool(Info, false, "enc", codec + "_" + vendor + (ten ? "_10" : ""));
        public static bool Dec(string codec, string kind) => MiniJson.Bool(Info, false, "dec", codec + "_" + kind);
        public static bool Va(string codec) => MiniJson.Bool(Info, false, "d3d11va", codec);
        public static readonly string[] Vendors = { "nvenc", "amf", "qsv" };
        public static string Name(string v) => v == "nvenc" ? "NVIDIA NVENC" : v == "amf" ? "AMD AMF (Radeon)" : v == "qsv" ? "Intel Quick Sync" : v == "sw" ? "소프트웨어 (CPU)" : "자동";
        public static List<string> For(string codec, bool ten = false) => Vendors.Where(v => Enc(codec, v, ten)).ToList();
        public static List<KeyValuePair<int, string>> Gpus() => (MiniJson.Arr(MiniJson.Get(Info ?? En.Gpus(), "gpus")) ?? MiniJson.Arr(En.Gpus()) ?? new List<object>()).Select(g => new KeyValuePair<int, string>((int)MiniJson.Num(g, 0, "index"), MiniJson.Str(g, "name"))).ToList();
    }
}
