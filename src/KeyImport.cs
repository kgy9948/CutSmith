// 다른 편집기에서 내보낸 단축키 파일 읽기: Premiere Pro .kys · Final Cut Pro .commandset · DaVinci Resolve 글 파일 · Shotcut 설정 · CutSmith .json
// 남이 만든 파일로 여긴다: 크기와 깊이를 정해 두고, 바깥 것을 불러오는 XML 은 읽지 않으며, 정해 둔 이름의 기능과 키만 가져온다
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using NowKit;

namespace EditNow
{
    /// <summary>읽은 결과: 가져올 것 · 여기 없는 기능 · 겹친 키</summary>
    public sealed class KeyImport
    {
        public sealed class Row { public string Name, Id, Other; public Keys K; }
        public string From = "", Kind = ""; public KeySet Set; public readonly List<Row> Taken = new List<Row>(), Missing = new List<Row>(), Clash = new List<Row>(); public int Unread; const int Limit = 4 << 20;
        static Dictionary<string, Dictionary<string, string>> _maps; static Dictionary<string, string> MapOf(string kind) { if (_maps == null) { _maps = new Dictionary<string, Dictionary<string, string>>(); Dictionary<string, string> d = null; using (var r = new StreamReader(typeof(KeyImport).Assembly.GetManifestResourceStream("keys.imports"), Encoding.UTF8)) for (string s; (s = r.ReadLine()) != null;) if (s.StartsWith("@")) _maps[s.Substring(1)] = d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); else if (s != "") { var p = s.Split('\t'); d[p[0]] = p[1]; } } return _maps[kind]; }
        public static KeyImport Open(string path)
        {
            var f = new FileInfo(path); if (f.Length > Limit) throw new InvalidDataException(I18n.T("단축키 파일이 너무 큽니다.")); if (f.Length == 0) throw new InvalidDataException(I18n.T("빈 파일입니다.")); return Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
        }
        public static KeyImport Read(byte[] b, string name)
        {
            name = Regex.Replace(name ?? "", @"[\x00-\x1f]", "").Trim(); if (name.Length > 50) name = name.Substring(0, 50); if (b.Length > Limit) throw new InvalidDataException(I18n.T("단축키 파일이 너무 큽니다.")); if (b.Length > 8 && Encoding.ASCII.GetString(b, 0, 8) == "bplist00") return Final(BPlist.Read(b), name); string s; using (var r = new StreamReader(new MemoryStream(b), new UTF8Encoding(false), true)) s = r.ReadToEnd(); string head = s.TrimStart().Substring(0, Math.Min(600, s.TrimStart().Length));
            if (head.StartsWith("{")) { int d = 0, max = 0; foreach (char c in s) if (c == '{' || c == '[') max = Math.Max(max, ++d); else if (c == '}' || c == ']') d--; if (max > 8) throw new InvalidDataException(I18n.T("CutSmith 단축키 파일이 아닙니다.")); var k = Keymap.Read(s); var o = new KeyImport { From = "CutSmith", Kind = "own", Set = k }; foreach (var i in Keymap.All) foreach (var q in k.Of(i.Id)) o.Taken.Add(new Row { Name = I18n.T(i.Name), Id = i.Id, K = q }); return o; }
            if (head.Contains("<PremiereData")) return Premiere(s, name); if (head.Contains("<plist")) return Final(Plist(s), name); if (Regex.IsMatch(s, @"(?m)^\s*\[shortcuts\]\s*$")) return Shotcut(s, name); if (Regex.IsMatch(s, @"(?m)^[\w.]{3,80} := ")) return Resolve(s, name);
            throw new InvalidDataException(I18n.T("읽을 수 있는 단축키 파일이 아닙니다. Premiere Pro 의 .kys, Final Cut Pro 의 .commandset, DaVinci Resolve 에서 내보낸 글 파일, Shotcut 의 설정 파일, CutSmith 의 단축키 파일을 열 수 있습니다."));
        }
        // ── 파일마다 ──
        static XmlReader Xml(string s) => XmlReader.Create(new StringReader(s), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = Limit, IgnoreComments = true, IgnoreWhitespace = true, IgnoreProcessingInstructions = true });
        static KeyImport Premiere(string s, string name)
        {
            var l = new List<Row>(); int bad = 0; string ctx = "", cmd = null, el = ""; bool c = false, a = false, h = false, plat = true; long vk = 0; try { using (var r = Xml(s)) while (r.Read()) { if (r.Depth > 32) throw new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); if (r.NodeType == XmlNodeType.Element) { el = r.Name; if (el.StartsWith("context.")) ctx = el.Substring(8); else if (el.StartsWith("item.")) { cmd = null; c = a = h = false; vk = 0; } } else if (r.NodeType == XmlNodeType.Text) { string v = r.Value; if (el == "commandname") cmd = v; else if (el == "modifier.ctrl") c = v == "true"; else if (el == "modifier.alt") a = v == "true"; else if (el == "modifier.shift") h = v == "true"; else if (el == "virtualkey") long.TryParse(v, out vk); else if (el == "platform") plat = v != "mac"; } else if (r.NodeType == XmlNodeType.EndElement && r.Name.StartsWith("item.") && cmd != null && (ctx == "global" || ctx == "timeline") && vk != 0) { var k = PremKey(vk); if (k == Keys.None) { bad++; continue; } if (c) k |= Keys.Control; if (a) k |= Keys.Alt; if (h) k |= Keys.Shift; l.Add(new Row { Name = cmd, K = k }); } } } catch (XmlException) { throw new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); }
            var o = Make("premiere", "Premiere Pro", name, l, l.Count > 60); o.Unread = bad; if (!plat) o.From += " (Mac)"; return o;
        }
        static Keys PremKey(long v) { if (v >= 0x80000000L) { long c = v - 0x80000000L; return c > 32 && c < 127 ? Keymap.Parse(((char)c).ToString()) : Keys.None; } if (v >= 7 && v <= 18) return Keys.F1 + (int)(v - 7); switch (v) { case 1: return Keys.Space; case 2: return Keys.Back; case 4: return Keys.Enter; case 35: return Keys.Delete; case 36: return Keys.Home; case 37: return Keys.End; case 38: return Keys.PageUp; case 39: return Keys.PageDown; case 42: return Keys.Left; case 43: return Keys.Right; case 44: return Keys.Up; case 45: return Keys.Down; default: return Keys.None; } }
        /// <summary>애플의 XML 목록: dict · array · string 만 본다</summary>
        static object Plist(string s) { try { using (var r = Xml(s)) { var st = new Stack<object>(); object root = null; string key = null; var keys = new Stack<string>(); int n = 0; void Add(object v) { if (st.Count == 0) { root = root ?? v; return; } if (st.Peek() is Dictionary<string, object> d) { if (key != null) d[key] = v; key = null; } else ((List<object>)st.Peek()).Add(v); } while (r.Read()) { if (++n > 200000 || st.Count > 32) throw new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); if (r.NodeType == XmlNodeType.Element) { bool empty = r.IsEmptyElement; if (r.Name == "dict" || r.Name == "array") { object o = r.Name == "dict" ? (object)new Dictionary<string, object>() : new List<object>(); Add(o); if (!empty) { st.Push(o); keys.Push(key); key = null; } } else if (r.Name == "key" || r.Name == "string") { string nm = r.Name, v = ""; if (!empty) { while (r.Read() && r.NodeType != XmlNodeType.EndElement) v += r.Value; } if (nm == "key") key = v; else Add(v); } } else if (r.NodeType == XmlNodeType.EndElement && (r.Name == "dict" || r.Name == "array") && st.Count > 0) { st.Pop(); key = keys.Pop(); } } return root; } } catch (XmlException) { throw new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); } }
        static KeyImport Final(object root, string name)
        {
            var d = root as Dictionary<string, object>; if (d != null && d.TryGetValue("commands", out var inner) && inner is Dictionary<string, object> q) d = q; if (d == null) throw new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); var main = new List<Row>(); var ctl = new List<Row>(); int bad = 0; foreach (var e in d) foreach (var x in e.Value is List<object> l ? l : new List<object> { e.Value })
                {
                    if (!(x is Dictionary<string, object> k)) continue; string ch = k.TryGetValue("characterString", out var cs) ? cs as string : null, mo = k.TryGetValue("modifiers", out var ms) ? ms as string ?? "" : ""; if (string.IsNullOrEmpty(ch)) continue; var m = mo.Split(' '); bool pad = m.Contains("keypad"); var v = AppleKey(ch, pad); if (v == Keys.None) { bad++; continue; } if (m.Contains("shift")) v |= Keys.Shift; if (m.Contains("option")) v |= Keys.Alt; bool cm = m.Contains("command"), ct = m.Contains("control"); if (cm && ct) { bad++; continue; } if (cm || ct) v |= Keys.Control; (ct ? ctl : main).Add(new Row { Name = e.Key, K = v });
                }
            var have = new HashSet<Keys>(main.Select(r => r.K)); var o = Make("finalcut", "Final Cut Pro", name, main.Concat(ctl.Where(r => !have.Contains(r.K))).ToList(), main.Count > 60); o.Unread = bad; return o;   // Command → Ctrl, Option → Alt. Control 은 겹치지 않을 때만 Ctrl 로
        }
        static Keys AppleKey(string s, bool pad) { switch (s) { case " ": return Keys.Space; case "NSDeleteCharacter": case "\u007f": case "\b": return Keys.Back; case "NSDeleteFunctionKey": case "\uF728": return Keys.Delete; case "NSLeftArrowFunctionKey": case "\uF702": return Keys.Left; case "NSRightArrowFunctionKey": case "\uF703": return Keys.Right; case "NSUpArrowFunctionKey": case "\uF700": return Keys.Up; case "NSDownArrowFunctionKey": case "\uF701": return Keys.Down; case "NSHomeFunctionKey": case "\uF729": return Keys.Home; case "NSEndFunctionKey": case "\uF72B": return Keys.End; case "NSPageUpFunctionKey": case "\uF72C": return Keys.PageUp; case "NSPageDownFunctionKey": case "\uF72D": return Keys.PageDown; case "\r": case "NSEnterCharacter": return Keys.Enter; } var f = Regex.Match(s, @"^NSF(\d{1,2})FunctionKey$"); if (f.Success) return Keymap.Parse("F" + f.Groups[1].Value); if (s.Length != 1) return Keys.None; if (pad && "0123456789+-*/.".Contains(s)) return Keymap.Parse("Num" + s); return Keymap.Parse(s); }
        static KeyImport Resolve(string s, string name)
        {
            var l = new List<Row>(); int bad = 0, n = 0; foreach (var line in s.Split('\n')) { if (++n > 20000) break; var m = Regex.Match(line.TrimEnd('\r'), @"^([\w.]{2,80}) := (.*)$"); if (!m.Success || m.Groups[1].Value.Contains(".")) continue; foreach (var q in m.Groups[2].Value.Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries)) { if (q.Trim() == "") continue; var k = Qt(q); if (k == Keys.None) bad++; else l.Add(new Row { Name = m.Groups[1].Value, K = k }); } } var o = Make("resolve", "DaVinci Resolve", name, l, l.Count > 60); o.Unread = bad; return o;
        }
        static KeyImport Shotcut(string s, string name)
        {
            var l = new List<Row>(); int bad = 0; bool on = false; var gone = new HashSet<string>(); foreach (var raw in s.Split('\n').Take(50000)) { string line = raw.Trim(); if (line.StartsWith("[")) { on = line == "[shortcuts]"; continue; } int e = line.IndexOf('='); if (!on || e < 3 || line.Length > 300) continue; string id = line.Substring(0, e), v = line.Substring(e + 1); if (v.Length > 1 && v[0] == '"' && v[v.Length - 1] == '"') v = v.Substring(1, v.Length - 2); v = v.Replace("\\\"", "\"").Replace("\\\\", "\\"); gone.Add(id); foreach (var q in v.Split(new[] { "||" }, StringSplitOptions.RemoveEmptyEntries)) { var k = Qt(q); if (k == Keys.None) bad++; else l.Add(new Row { Name = id, K = k }); } } var o = Make("shotcut", "Shotcut", name, l, false, gone); o.Unread = bad; return o;   // 바꾼 것만 적혀 있어 나머지는 Shotcut 기본값으로 채운다
        }
        /// <summary>Qt 방식의 키 이름</summary>
        static Keys Qt(string s) { s = s.Trim(); if (s.Length == 0 || s.Length > 60) return Keys.None; bool pad = false; s = Regex.Replace(s, @"\bNum\+(?=.)", m => { pad = true; return ""; }); s = Regex.Replace(s, @"\b(Del|Ins|PgUp|PgDown|PgDn|Return|Meta\+)", m => m.Value == "Del" ? "Delete" : m.Value == "Ins" ? "Insert" : m.Value == "PgUp" ? "PageUp" : m.Value.StartsWith("PgD") ? "PageDown" : m.Value == "Return" ? "Enter" : "?"); s = s.Replace("Deleteete", "Delete").Replace("Insertert", "Insert"); if (pad) { var m = Regex.Match(s, @"^(.*\+)?([0-9+\-*/.])$"); if (!m.Success) return Keys.None; s = m.Groups[1].Value + "Num" + m.Groups[2].Value; } switch (s.Length > 0 ? s[s.Length - 1] : ' ') { case '<': s = s.Substring(0, s.Length - 1) + "Shift+,"; break; case '>': s = s.Substring(0, s.Length - 1) + "Shift+."; break; case '?': s = s.Substring(0, s.Length - 1) + "Shift+/"; break; case '+': if (!pad) s = s.Substring(0, s.Length - 1) + "="; break; } return Keymap.Parse(s); }
        // ── 한 벌로 ──
        static KeyImport Make(string kind, string label, string name, List<Row> l, bool whole, HashSet<string> gone = null)
        {
            if (l.Count == 0 && (gone == null || gone.Count == 0)) throw new InvalidDataException(I18n.T("이 파일에는 가져올 단축키가 없습니다.")); var map = MapOf(kind); var bas = Keymap.SetOf(kind); var o = new KeyImport { From = label, Kind = kind, Set = new KeySet { Name = name == "" ? label : name, Base = kind, Mac = kind == "finalcut" } }; var set = o.Set;
            var used = new Dictionary<Keys, string>(); foreach (var r in l) { if (!map.TryGetValue(r.Name, out var id)) { o.Missing.Add(r); continue; } r.Id = id; if (!Keymap.Usable(r.K)) { o.Unread++; continue; } if (used.TryGetValue(r.K, out var other)) { if (other != id) { r.Other = other; o.Clash.Add(r); } continue; } used[r.K] = id; set.Give(id, r.K); o.Taken.Add(r); }
            var told = new HashSet<string>(l.Select(r => r.Id).Where(x => x != null)); if (gone != null) foreach (var g in gone) if (map.TryGetValue(g, out var id)) told.Add(id);
            // 파일이 말하지 않은 것: 바탕 벌에서, 비어 있는 키만 채운다 (파일이 온전하면 CutSmith 에서 더한 기능만)
            foreach (var i in Keymap.All) { if (told.Contains(i.Id) || whole && !bas.Extra.Contains(i.Id)) continue; foreach (var k in bas.Of(i.Id)) if (!used.ContainsKey(k) && (o.Missing.All(m => m.K != k) || !whole)) { used[k] = i.Id; set.Give(i.Id, k); } } var ord = Keymap.All.Select((x, n) => new { x.Id, n }).ToDictionary(x => x.Id, x => x.n); o.Taken.Sort((x, y) => ord[x.Id] != ord[y.Id] ? ord[x.Id].CompareTo(ord[y.Id]) : ((int)x.K).CompareTo((int)y.K)); o.Missing.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name)); return o;
        }
    }
    /// <summary>애플의 이진 목록 (bplist00). 범위를 벗어난 자리는 읽지 않는다</summary>
    static class BPlist
    {
        public static object Read(byte[] b)
        {
            var bad = new InvalidDataException(I18n.T("파일이 깨져 있어 읽을 수 없습니다.")); int n = b.Length; if (n < 40) throw bad; int os = b[n - 26], rs = b[n - 25]; long U(long at, int len) { if (at < 0 || len < 1 || len > 8 || at + len > n) throw bad; long v = 0; for (int i = 0; i < len; i++) v = v << 8 | b[at + i]; return v; } long cnt = U(n - 24, 8), top = U(n - 16, 8), tab = U(n - 8, 8); if (os < 1 || os > 8 || rs < 1 || rs > 8 || cnt < 1 || cnt > 200000 || top < 0 || top >= cnt || tab < 8 || tab > n - 32 || tab + cnt * os > n) throw bad; int budget = 400000;
            object Get(long ix, int depth) { if (depth > 12 || ix < 0 || ix >= cnt || --budget < 0) throw bad; long p = U(tab + ix * os, os); int t = (int)U(p, 1), k = t >> 4; long len = t & 15; p++; if (len == 15 && (k >= 4 && k <= 6 || k == 10 || k == 13)) { int q = (int)U(p, 1); if (q >> 4 != 1) throw bad; int w = 1 << (q & 15); len = U(p + 1, w); p += 1 + w; } if (len < 0 || len > n) throw bad; switch (k) { case 5: if (p + len > n) throw bad; return Encoding.ASCII.GetString(b, (int)p, (int)len); case 6: if (p + len * 2 > n) throw bad; return Encoding.BigEndianUnicode.GetString(b, (int)p, (int)len * 2); case 10: { var l = new List<object>(); for (long i = 0; i < len; i++) l.Add(Get(U(p + i * rs, rs), depth + 1)); return l; } case 13: { var d = new Dictionary<string, object>(); for (long i = 0; i < len; i++) { var key = Get(U(p + i * rs, rs), depth + 1) as string; if (key != null) d[key] = Get(U(p + (len + i) * rs, rs), depth + 1); } return d; } default: return null; } } return Get(top, 0);
        }
    }
}
