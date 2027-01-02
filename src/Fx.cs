// 효과 · 전환 목록: effects\*.enfx 의 머리글을 읽는다 (사용자가 넣은 것은 설정 폴더의 effects\)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NowKit;

namespace EditNow
{
    public sealed class FxPar { public string Id, Ko, En; public double Min, Max, Def; public bool Color; public string Name => I18n.En ? En : Ko; }
    public sealed class FxDef
    {
        public string Id, Ko, En, Kind = "video", GroupKo = "", GroupEn = "", File; public bool User; public List<FxPar> Pars = new List<FxPar>(); public string Name => I18n.En ? En : Ko; public string Group => I18n.En ? GroupEn : GroupKo;
        static string[] Two(string s) { var p = s.Split('|'); return new[] { p[0].Trim(), (p.Length > 1 ? p[1] : p[0]).Trim() }; }
        static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        public static FxDef Read(string path)
        {
            var d = new FxDef { Id = Path.GetFileNameWithoutExtension(path), File = path }; d.Ko = d.En = d.Id;
            foreach (var l0 in System.IO.File.ReadLines(path)) { string l = l0.TrimStart('\uFEFF'); if (!l.StartsWith("//@")) { if (l.Trim() != "" && !l.StartsWith("//")) break; continue; } int i = l.IndexOf(' '); if (i < 0) continue; string k = l.Substring(3, i - 3), v = l.Substring(i + 1).Trim(); try { switch (k) { case "name": var n = Two(v); d.Ko = n[0]; d.En = n[1]; break; case "kind": d.Kind = v; break; case "group": var g = Two(v); d.GroupKo = g[0]; d.GroupEn = g[1]; break; case "param": { var w = v.Split(new[] { ' ' }, 5, StringSplitOptions.RemoveEmptyEntries); var q = Two(w.Length > 4 ? w[4] : w[0]); d.Pars.Add(new FxPar { Id = w[0], Min = D(w[1]), Max = D(w[2]), Def = D(w[3]), Ko = q[0], En = q[1] }); break; } case "color": { var w = v.Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries); var q = Two(w.Length > 2 ? w[2] : w[0]); d.Pars.Add(new FxPar { Id = w[0], Color = true, Def = Convert.ToInt32(w[1].TrimStart('#'), 16), Ko = q[0], En = q[1] }); break; } } } catch (Exception e) { Kit.Log("효과 머리글 " + path + ": " + e.Message); } }
            return d;
        }
    }
    /// <summary>사용자가 지은 이름(파일 · 프로젝트)은 영어 화면에서도 번역하지 않는다. 공용 번역기가 낱말을 바꿔 버리지 않게 '그대로' 로 등록해 둔다</summary>
    static class Names
    {
#if LINUX
        public const string AutoLang = "자동 (시스템 언어)";
#else
        public const string AutoLang = "자동 (Windows 언어)";
#endif
        /// <summary>동영상 폴더 (없는 시스템이면 홈)</summary>
        public static string Videos { get { string d = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos); return d != "" ? d : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        /// <summary>경로의 파일 이름. Windows 에서 만든 프로젝트를 리눅스에서 열 때 C:\\… 도 알아본다</summary>
        public static string FileOf(string p) { if (string.IsNullOrEmpty(p)) return ""; if (Path.DirectorySeparatorChar == '/' && (p.Length > 2 && p[1] == ':' && p[2] == '\\' || p.StartsWith("\\\\"))) return p.Substring(p.LastIndexOf('\\') + 1); return Path.GetFileName(p); }
        /// <summary>파일 이름에 쓰지 않는 글자: 리눅스에서 만든 이름도 Windows · USB 에서 그대로 쓸 수 있게 어디서나 같다</summary>
        public static readonly char[] Bad = System.Linq.Enumerable.Range(0, 32).Select(i => (char)i).Concat("\"<>|:*?\\/").ToArray();
#if LINUX
        public static string Keep(string s) => I18n.Keep(s);
#else
        static readonly System.Collections.Generic.Dictionary<string, string> _ex = typeof(I18n).GetField("Exact", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as System.Collections.Generic.Dictionary<string, string>; static readonly object _lk = typeof(I18n).GetField("Lock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) ?? new object();
        public static string Keep(string s) { if (I18n.En && _ex != null && !string.IsNullOrEmpty(s)) lock (_lk) if (!_ex.ContainsKey(s)) _ex[s] = s; return s; }
#endif
    }
    public static class FxCat
    {
        static List<FxDef> _all; public static string Builtin => Path.Combine(Kit.ExeDir, "effects"); public static string UserDir => Path.Combine(Kit.DataDir, "effects");
        static readonly object Mu = new object(); public static List<FxDef> All { get { var a = _all; if (a != null) return a; lock (Mu) { if (_all == null) Reload(); return _all; } } } /// <summary>창이 뜬 뒤 뒤에서 미리 읽어 둔다 (처음 효과를 넣을 때 1초쯤 멈추던 것)</summary>
        public static void Warm() { System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { var n = All.Count; } catch { } }); }   // v- 로 시작하는 것은 보기 전용(화면 보조)이라 목록에 넣지 않는다
        public static void Reload() { var l = new List<FxDef>(); foreach (var d in new[] { Builtin, UserDir }) if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*.enfx").OrderBy(x => x)) try { var x = FxDef.Read(f); if (x.Id.StartsWith("v-")) continue; x.User = d == UserDir; if (l.All(y => y.Id != x.Id)) l.Add(x); } catch (Exception e) { Kit.Log("효과 " + f + ": " + e.Message); } _all = l; }
        public static FxDef Get(string id) => All.FirstOrDefault(x => x.Id == id);
        static readonly string[] Ord = { "t-dissolve", "t-black", "t-white", "t-wipe", "t-push", "t-slide", "t-zoom", "t-blur", "t-circle" };
        public static List<FxDef> Transitions => All.Where(x => x.Kind == "transition").OrderBy(x => { int i = Array.IndexOf(Ord, x.Id); return i < 0 ? 99 : i; }).ToList();
        /// <summary>효과 하나를 기본값으로</summary>
        public static FxI Make(string id) { var f = new FxI { Id = id }; var d = Get(id); if (d != null) foreach (var p in d.Pars) if (p.Color) { int c = (int)p.Def; f.Par[p.Id + ".r"] = new P((c >> 16 & 255) / 255.0); f.Par[p.Id + ".g"] = new P((c >> 8 & 255) / 255.0); f.Par[p.Id + ".b"] = new P((c & 255) / 255.0); } else f.Par[p.Id] = new P(p.Def); return f; }
    }
}
