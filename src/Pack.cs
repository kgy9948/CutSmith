// 휴대폰과 주고받는 묶음 (.enowz): zip 안에 project.enow · bundle.json(미디어 번호 → 파일) · media/ …  설명: docs/PROJECT-FORMAT.md
// 남이 만든 파일로 다룬다: zip 안의 이름을 경로로 쓰지 않고, 개수 · 크기 · 남은 공간을 지킨다.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    public static class Pack
    {
        const int MaxEntries = 3000; const long MaxJson = 16L << 20, Reserve = 200L << 20;
        public static bool Is(string f) => f != null && f.EndsWith(".enowz", StringComparison.OrdinalIgnoreCase);
        /// <summary>프로젝트 파일 안의 이름으로 쓸 수 있게: 경로 · 제어 문자 · 파일 이름에 못 쓰는 글자를 뺀다</summary>
        public static string Safe(string n)
        {
            n = new string((n ?? "").Substring(Math.Max((n ?? "").LastIndexOf('/'), (n ?? "").LastIndexOf('\\')) + 1).Select(c => c < 32 || c == 127 || "<>:\"|?*".IndexOf(c) >= 0 ? '_' : c).ToArray()).Trim(' ', '.'); if (n.Length > 100) { string e = Path.GetExtension(n); n = n.Substring(0, 90) + (e.Length < 8 ? e : ""); }
            return n == "" || Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase) ? "_" + n : n;
        }
        /// <summary>프로젝트와 쓰는 원본을 묶는다. 프로젝트 안의 원래 경로는 그대로 두어, 고쳐서 돌아왔을 때 이 PC 의 원본에 바로 이어진다</summary>
        public static bool Make(Project p, string to, Func<double, string, bool> prog)
        {
            var used = new HashSet<int>(p.Seqs.SelectMany(x => x.Clips).SelectMany(c => new[] { c.Media }.Concat(c.Takes?.Select(k => k.Media) ?? new int[0]))); var ms = p.Media.Where(m => used.Contains(m.Id) && !m.Missing).ToList(); long tot = Math.Max(1, ms.Sum(m => new FileInfo(m.Path).Length)), done = 0; var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var map = new Dictionary<string, object>(); string tmp = to + ".tmp"; bool ok = false;
            foreach (var m in ms) MediaSig.Of(m.Path);
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write)) using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    foreach (var m in ms) { string n = Safe(m.Name); for (int i = 2; !names.Add(n); i++) n = Path.GetFileNameWithoutExtension(Safe(m.Name)) + "-" + i + Path.GetExtension(Safe(m.Name)); map[m.Id.ToString()] = "media/" + n; }
                    void Text(string n, string s) { using (var o = z.CreateEntry(n, CompressionLevel.Fastest).Open()) { var b = new UTF8Encoding(false).GetBytes(s); o.Write(b, 0, b.Length); } } Text("project.enow", p.ToJson(false, true)); Text("bundle.json", MiniJson.Write(MiniJson.O("cutsmith-bundle", 1.0, "media", map)));
                    var buf = new byte[1 << 20]; foreach (var m in ms) using (var a = new FileStream(m.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var o = z.CreateEntry((string)map[m.Id.ToString()], CompressionLevel.NoCompression).Open()) { int k; while ((k = a.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, k); done += k; if (!prog(Math.Min(1, done / (double)tot), "")) return false; } }
                }
                if (File.Exists(to)) File.Delete(to); File.Move(tmp, to); return ok = true;
            }
            finally { if (!ok) try { File.Delete(tmp); } catch (IOException) { } }
        }
        static string Broken => I18n.T("묶음 파일이 깨져 있어 열 수 없습니다.");
        /// <summary>dir(새 폴더)에 풀고 그 안의 프로젝트 파일 경로를 돌려준다. 멈추면 null. 실패하면 푼 것을 지운다. 원래 자리에 같은 원본이 있으면 그것을 쓰고, 묶음의 사본은 꺼내지 않는다</summary>
        public static string Open(string zip, string dir, Func<double, string, bool> prog)
        {
            bool ok = false, made = !Directory.Exists(dir); var got = new List<string>(); string md = Path.Combine(dir, "media"), file = Path.Combine(dir, Safe(Path.GetFileNameWithoutExtension(zip)) + ".enow");
            try
            {
                using (var z = Zip(zip))
                {
                    if (z.Entries.Count > MaxEntries) throw new InvalidDataException(I18n.T("묶음 안의 파일이 너무 많습니다.")); string N(ZipArchiveEntry e) => e.FullName.Replace('\\', '/'); int Depth(ZipArchiveEntry e) => N(e).Count(c => c == '/'); var all = z.Entries.Where(e => !N(e).EndsWith("/") && !N(e).StartsWith("__MACOSX/")).ToList();
                    var pe = all.Where(e => N(e).EndsWith(".enow", StringComparison.OrdinalIgnoreCase) && Depth(e) <= 1).OrderBy(e => N(e).EndsWith("project.enow", StringComparison.OrdinalIgnoreCase) ? 0 : 1).FirstOrDefault(); if (pe == null) throw new InvalidDataException(I18n.T("이 파일 안에 CutSmith 프로젝트가 없습니다."));
                    var p = Project.FromJson(Text(pe)); object map = null; var be = all.FirstOrDefault(e => e.Name == "bundle.json" && Depth(e) <= 1); if (be != null) try { map = MiniJson.Get(MiniJson.Parse(Text(be)), "media"); } catch (Exception) { }
                    var job = new List<KeyValuePair<Media, ZipArchiveEntry>>(); foreach (var m in p.Media)
                    {
                        string w = MiniJson.Str(map, m.Id.ToString())?.Replace('\\', '/'); var e = w != null ? all.FirstOrDefault(x => N(x) == w || N(x).EndsWith("/" + w)) : all.FirstOrDefault(x => x.Name.Equals(m.Name, StringComparison.OrdinalIgnoreCase)); if (e == null || !Ed.CanOpen(e.Name)) continue;
                        bool here = false; try { here = Path.IsPathRooted(m.Path) && !m.Path.StartsWith("\\\\") && !m.Path.StartsWith("//") && File.Exists(m.Path) && new FileInfo(m.Path).Length == e.Length; } catch (Exception) { } if (!here) job.Add(new KeyValuePair<Media, ZipArchiveEntry>(m, e));
                    }
                    long need = job.Sum(j => j.Value.Length), done = 0; if (job.Any(j => j.Value.Length < 0) || need > Free(dir) - Reserve) throw new IOException(I18n.F("공간이 모자랍니다. 묶음을 풀려면 {0}MB 가 필요합니다.", need >> 20)); Directory.CreateDirectory(dir); if (job.Count > 0) Directory.CreateDirectory(md); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var buf = new byte[1 << 20];
                    foreach (var j in job)
                    {
                        string n = Safe(j.Value.Name); for (int i = 2; !names.Add(n); i++) n = Path.GetFileNameWithoutExtension(Safe(j.Value.Name)) + "-" + i + Path.GetExtension(Safe(j.Value.Name)); string to = Path.Combine(md, n); if (Path.GetDirectoryName(Path.GetFullPath(to)) != Path.GetFullPath(md).TrimEnd('\\', '/')) throw new InvalidDataException(Broken);
                        long left = j.Value.Length; using (var a = j.Value.Open()) { got.Add(to); using (var b = new FileStream(to, FileMode.CreateNew)) { int k; while ((k = a.Read(buf, 0, buf.Length)) > 0) { if ((left -= k) < 0) throw new InvalidDataException(Broken); b.Write(buf, 0, k); done += k; if (!prog(Math.Min(1, done / (double)Math.Max(1, need)), "")) return null; } } } if (left != 0) throw new InvalidDataException(Broken); j.Key.Path = to;
                    }
                    got.Add(file); p.Save(file); ok = true; return file;
                }
            }
            catch (InvalidDataException e) when (e.Message != Broken && e.InnerException == null && e.TargetSite?.DeclaringType?.Namespace?.StartsWith("System") == true) { throw new InvalidDataException(Broken, e); }
            finally { if (!ok) { foreach (var f in got) try { File.Delete(f); } catch (IOException) { } if (made) try { if (Directory.Exists(md)) Directory.Delete(md); if (Directory.Exists(dir)) Directory.Delete(dir); } catch (IOException) { } } }
        }
        static ZipArchive Zip(string f) { var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read); try { return new ZipArchive(s, ZipArchiveMode.Read); } catch (Exception e) { s.Dispose(); throw new InvalidDataException(Broken, e); } }
        static long Free(string dir) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace; } catch (Exception) { return long.MaxValue; } }   // 네트워크 자리는 물어볼 수 없다
        static string Text(ZipArchiveEntry e) { using (var s = e.Open()) using (var m = new MemoryStream()) { var b = new byte[65536]; int k; while ((k = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, k); if (m.Length > MaxJson) throw new InvalidDataException(I18n.T("프로젝트 파일이 너무 큽니다.")); } return Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length).TrimStart('\uFEFF'); } }
        /// <summary>묶음 옆의, 아직 없는 폴더 이름</summary>
        public static string FolderFor(string zip) { string b = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(zip)), Safe(Path.GetFileNameWithoutExtension(zip))), d = b; for (int i = 2; Directory.Exists(d) || File.Exists(d); i++) d = b + " " + i; return d; }
    }
    public sealed partial class MainForm
    {
        /// <summary>묶음을 옆 폴더에 풀고 그 프로젝트를 연다</summary>
        void OpenPack(string zip) { if (!Leave()) return; string f = null; if (Busy("묶음 푸는 중", p => (f = Pack.Open(zip, Pack.FolderFor(zip), p)) != null, out string err)) { E.Dirty = false; OpenFile(f); } else if (err != null) Dialogs.Error(this, err, "열 수 없음"); }
        void MakePack() { if (E.P.Dur == 0) return; string f; using (var d = new SaveFileDialog { Filter = I18n.T("CutSmith 묶음") + "|*.enowz", InitialDirectory = Kit.Get("proj.dir", ""), FileName = Path.GetFileNameWithoutExtension(E.FilePath ?? "CutSmith") + ".enowz", Title = I18n.T("휴대폰으로 보낼 묶음 만들기") }) { if (d.ShowDialog(this) != DialogResult.OK) return; f = d.FileName; } bool ok = Busy("휴대폰으로 보낼 묶음 만들기", p => Pack.Make(E.P, f, p), out string e); Fin(f, ok, e); }
    }
}
