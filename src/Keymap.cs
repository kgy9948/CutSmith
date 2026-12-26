// 단축키: 기능 표(Keys\actions.tsv)와 여러 벌의 키(Keys\sets.tsv, 내가 만든 것). 화면의 메뉴 · 풍선말은 모두 지금 고른 벌의 키를 보여 준다
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NowKit;

namespace EditNow
{
    /// <summary>키 한 벌</summary>
    public sealed class KeySet
    {
        public string Id = "", Name = "", Base = "", Source = "", File; public bool Mac; public readonly Dictionary<string, List<Keys>> Map = new Dictionary<string, List<Keys>>(); public readonly HashSet<string> Extra = new HashSet<string>(); public readonly List<Lack> Lacks = new List<Lack>();
        /// <summary>그 편집기에는 있지만 CutSmith 에는 없는 기능</summary>
        public sealed class Lack { public List<Keys> Ks; public string Ko, En; public string Name => I18n.En ? En : Ko; }
        public bool Own => File != null; public List<Keys> Of(string id) => Map.TryGetValue(id, out var l) ? l : None_; static readonly List<Keys> None_ = new List<Keys>();
        /// <summary>이 키를 쓰는 기능들 (판에 따라 갈리는 것이 있어 여럿일 수 있다)</summary>
        public IEnumerable<string> Using(Keys k) => Keymap.All.Where(i => Of(i.Id).Contains(k)).Select(i => i.Id);
        public KeySet Copy(string id, string name) { var s = new KeySet { Id = id, Name = name, Base = Own && Base != "" ? Base : Id, Source = Source, Mac = Mac }; foreach (var m in Map) s.Map[m.Key] = new List<Keys>(m.Value); return s; }
        public string Label => Own ? Names.Keep(Name) : I18n.T(Name);
        /// <summary>한 벌 안에서 키 하나를 정한다. 다른 기능이 쓰던 키면 그쪽에서 뺀다. 돌려주는 값: 키를 빼앗긴 기능</summary>
        public List<string> Give(string id, Keys k, int slot = -1) { var lost = Using(k).Where(x => x != id).ToList(); foreach (var x in lost) Map[x].Remove(k); if (!Map.TryGetValue(id, out var l)) Map[id] = l = new List<Keys>(); if (l.Contains(k)) return lost; if (slot >= 0 && slot < l.Count) l[slot] = k; else l.Add(k); return lost; }
    }
    public static class Keymap
    {
        public sealed class Item { public string Id, Name, Group, Short, ShortEn; public Edition Min; public List<Keys> Ks => Cur.Of(Id); public Keys K => Ks.Count > 0 ? Ks[0] : Keys.None; public string Label => I18n.En ? ShortEn : Short; }
        public static readonly List<Item> All = new List<Item>(); static readonly Dictionary<string, Item> _by = new Dictionary<string, Item>(); static readonly List<KeySet> _built = new List<KeySet>(), _own = new List<KeySet>(); static KeySet _cur; static bool _more; static readonly Dictionary<string, string> _old = new Dictionary<string, string>();   // _old: 1.9 까지의 키 글자 → 기능
        public static event Action Changed;
        static IEnumerable<string[]> Rows(string res) { using (var r = new StreamReader(typeof(Keymap).Assembly.GetManifestResourceStream(res), Encoding.UTF8)) for (string s; (s = r.ReadLine()) != null;) if (s != "") yield return s.Split('\t'); }
        static Keymap()
        {
            var a = new KeySet { Id = "cutsmith", Name = "CutSmith" }; var b = new KeySet { Id = "classic", Name = "지금까지 쓰던 것 (1.9)" }; foreach (var p in Rows("keys.actions"))
            {
#if LINUX
                if (p[0] == "rec" || p[0] == "narr") continue;   // 녹화는 아직 Windows 판에만
#endif
                var i = new Item { Id = p[0], Group = p[1], Min = p[2] == "Cuts" ? Edition.Cuts : p[2] == "Edits" ? Edition.Edits : Edition.Acts, Name = p[3], Short = p[4], ShortEn = p[5] }; All.Add(i); _by[i.Id] = i; b.Map[i.Id] = List(p[6]); a.Map[i.Id] = List(p[7]); foreach (var k in b.Map[i.Id]) if (!_old.ContainsKey(Text(k))) _old[Text(k)] = i.Id; } _built.Add(a); _built.Add(b);
        }
        /// <summary>다른 편집기의 벌은 처음 필요할 때 읽는다</summary>
        static void More() { if (_more) return; _more = true; KeySet s = null; foreach (var p in Rows("keys.sets")) if (p[0][0] == '@') { s = new KeySet { Id = p[0].Substring(1), Name = p[1], Source = p[2], Mac = p[3] == "1" }; _built.Add(s); } else if (p[0] == "-") s.Lacks.Add(new KeySet.Lack { Ks = List(p[1]), Ko = p[2], En = p[3] }); else { string id = p[0].TrimStart('+'); s.Map[id] = List(p[1]); if (p[0][0] == '+') s.Extra.Add(id); } }
        public static List<KeySet> Built { get { More(); return _built; } } public static List<KeySet> Owns => _own; public static IEnumerable<KeySet> Sets => Built.Concat(_own);
        public static KeySet Cur => _cur ?? _built[1]; public static Item Get(string id) => _by.TryGetValue(id, out var i) ? i : null;
        public static KeySet SetOf(string id) => _built.FirstOrDefault(s => s.Id == id) ?? _own.FirstOrDefault(s => s.Id == id) ?? Built.FirstOrDefault(s => s.Id == id);

        // ── 고르기 · 보관 ──
        public static string Dir => Path.Combine(Kit.DataDir, "keys");
        /// <summary>쓰던 벌을 불러온다. 1.9 까지 쓰던 사람은 하던 대로, 키를 바꿔 썼다면 그것을 '내 단축키' 로 옮긴다. 새로 쓰는 사람은 CutSmith 벌로 시작하고 처음 설정에서 고른다</summary>
        public static void Load()
        {
            _own.Clear(); try { if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, "*.json").OrderBy(x => x)) try { var s = Read(File.ReadAllText(f, Encoding.UTF8)); s.File = f; s.Id = "my:" + Path.GetFileNameWithoutExtension(f); _own.Add(s); } catch (Exception e) { Kit.Log("단축키 " + Path.GetFileName(f) + ": " + e.Message); } } catch (Exception e) { Kit.Log("단축키: " + e.Message); }
            string id = Kit.Get("keys.set", ""); if (id == "") { bool had = Kit.GetBool("setup.done", false); var ch = new List<KeyValuePair<string, int>>(); foreach (var i in All) { string v = Kit.Get("key." + i.Id, ""); if (v != "" && int.TryParse(v, out int k)) ch.Add(new KeyValuePair<string, int>(i.Id, k)); } id = had || ch.Count > 0 ? "classic" : "cutsmith"; if (ch.Count > 0) { var s = _built[1].Copy("", I18n.T("내 단축키")); foreach (var c in ch) s.Map[c.Key] = c.Value == 0 ? new List<Keys>() : new List<Keys> { (Keys)c.Value }; Keep(s); id = s.Id; } Kit.Set("keys.set", id); }
            _cur = SetOf(id) ?? _built[1]; _look = null;
        }
        public static void Use(string id) { _cur = SetOf(id) ?? _built[1]; Kit.Set("keys.set", _cur.Id); _look = null; Changed?.Invoke(); }
        /// <summary>내 벌을 파일로 남긴다. 처음이면 이름에서 파일 이름을 만든다</summary>
        public static void Keep(KeySet s)
        {
            Directory.CreateDirectory(Dir); if (s.File == null) { string n = Regex.Replace(s.Name, @"[^\w가-힣 .-]", "").Trim(' ', '.'); if (n == "") n = "keys"; if (n.Length > 60) n = n.Substring(0, 60); string f = Path.Combine(Dir, n + ".json"); for (int i = 2; File.Exists(f); i++) f = Path.Combine(Dir, n + " " + i + ".json"); s.File = f; s.Id = "my:" + Path.GetFileNameWithoutExtension(f); _own.Add(s); } string t = s.File + ".tmp"; File.WriteAllText(t, Write(s), new UTF8Encoding(false)); if (File.Exists(s.File)) File.Replace(t, s.File, null); else File.Move(t, s.File); _look = null; Changed?.Invoke();
        }
        public static void Drop(KeySet s) { if (!s.Own) return; try { File.Delete(s.File); } catch (Exception e) { Kit.Log("단축키 지우기: " + e.Message); } _own.Remove(s); if (_cur == s) Use(SetOf(s.Base) != null && s.Base != "" ? s.Base : "classic"); else Changed?.Invoke(); }
        /// <summary>기능 하나를 바탕이 된 벌의 키로 되돌린다. 바탕을 모르면(가져온 파일) 비운다</summary>
        public static void Restore(KeySet s, string id) { var b = SetOf(s.Base); s.Map[id] = new List<Keys>(); if (b != null) foreach (var k in b.Of(id)) s.Give(id, k); Keep(s); }
        public static string Write(KeySet s) { var b = new StringBuilder("{\r\n  \"cutsmith-keys\": 1,\r\n  \"name\": "); J.Quote(b, s.Name); b.Append(",\r\n  \"base\": "); J.Quote(b, s.Base); b.Append(",\r\n  \"keys\": {"); bool first = true; foreach (var i in All) { var l = s.Of(i.Id); b.Append(first ? "\r\n" : ",\r\n").Append("    "); first = false; J.Quote(b, i.Id); b.Append(": ["); for (int n = 0; n < l.Count; n++) { if (n > 0) b.Append(", "); J.Quote(b, Plain(l[n])); } b.Append(']'); } return b.Append("\r\n  }\r\n}\r\n").ToString(); }
        /// <summary>내 벌 파일을 읽는다. 모르는 기능과 알 수 없는 키는 건너뛰고, 같은 키가 두 번 나오면 앞의 것만 쓴다</summary>
        public static KeySet Read(string json) { if (json.Length > 1 << 20) throw new InvalidDataException(I18n.T("단축키 파일이 너무 큽니다.")); var o = MiniJson.Parse(json); var m = MiniJson.Obj(MiniJson.Get(o, "keys")); if (MiniJson.Num(o, 0, "cutsmith-keys") < 1 || m == null) throw new InvalidDataException(I18n.T("CutSmith 단축키 파일이 아닙니다.")); string n = Regex.Replace(MiniJson.Str(o, "name") ?? "", @"[\x00-\x1f]", "").Trim(); var s = new KeySet { Name = n == "" ? I18n.T("내 단축키") : n.Length > 60 ? n.Substring(0, 60) : n, Base = MiniJson.Str(o, "base") ?? "" }; bool old = s.Base == "classic"; foreach (var i in All) { if (!m.TryGetValue(i.Id, out var v)) continue; var l = new List<Keys>(); s.Map[i.Id] = l; foreach (var q in (MiniJson.Arr(v) ?? new List<object>()).OfType<string>().Take(8)) { var k = Parse(q); if (k != Keys.None && !l.Contains(k) && s.Using(k).All(x => x == i.Id || old && x == "rolll" && i.Id == "set")) l.Add(k); } } return s; }

        // ── 찾기 ──
        static Dictionary<Keys, List<Item>> _look;
        public static Item Find(Keys k, Edition e) { if (_look == null) { _look = new Dictionary<Keys, List<Item>>(); foreach (var i in All) foreach (var x in i.Ks) { if (!_look.TryGetValue(x, out var l)) _look[x] = l = new List<Item>(); l.Add(i); } } return _look.TryGetValue(k, out var f) ? f.FirstOrDefault(i => i.Min <= e) : null; }
        public static bool Is(string id, Keys k) => Cur.Of(id).Contains(k);
        /// <summary>글자를 적는 중에도 듣는 것: 파일과 창에 관한 것만, Ctrl 이나 기능 키로 눌렀을 때만</summary>
        public static bool WhileTyping(Item i, Keys k) { var c = k & Keys.KeyCode; return (i.Group == "파일" || i.Id == "set" || i.Id == "keys" || i.Id == "sheet" || i.Id == "full") && ((k & Keys.Control) != 0 && c != Keys.Left && c != Keys.Right && c != Keys.Back && c != Keys.Delete || c >= Keys.F1 && c <= Keys.F24); }

        // ── 한글 입력 ──
        [DllImport("imm32.dll")] static extern uint ImmGetVirtualKey(IntPtr h); [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint c, uint t, IntPtr l); [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint t);
        /// <summary>한글이 켜져 있으면 글자 키가 '입력기가 처리함' 으로 온다. 실제로 누른 키를 되찾는다</summary>
        public static Keys Real(ref Message m, Keys k) { if ((k & Keys.KeyCode) != Keys.ProcessKey) return k; uint v = ImmGetVirtualKey(m.HWnd); if (v == 0 || v == (uint)Keys.ProcessKey) { long lp = m.LParam.ToInt64(); uint sc = (uint)(lp >> 16) & 0xFF; if ((lp & 1 << 24) != 0) sc |= 0xE000; v = MapVirtualKeyEx(sc, 3, GetKeyboardLayout(0)); } return v == 0 ? k : k & Keys.Modifiers | (Keys)v; }

        // ── 키 이름 ──
        const Keys C = Keys.Control, S = Keys.Shift, A = Keys.Alt; static readonly Dictionary<string, Keys> _name = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase) { { "Space", Keys.Space }, { "Left", Keys.Left }, { "Right", Keys.Right }, { "Up", Keys.Up }, { "Down", Keys.Down }, { "Home", Keys.Home }, { "End", Keys.End }, { "PageUp", Keys.PageUp }, { "PageDown", Keys.PageDown }, { "Insert", Keys.Insert }, { "Delete", Keys.Delete }, { "Backspace", Keys.Back }, { "Enter", Keys.Enter }, { "Esc", Keys.Escape }, { "Tab", Keys.Tab }, { ",", Keys.Oemcomma }, { ".", Keys.OemPeriod }, { ";", Keys.OemSemicolon }, { "'", Keys.OemQuotes }, { "[", Keys.OemOpenBrackets }, { "]", Keys.OemCloseBrackets }, { "\\", Keys.OemPipe }, { "/", Keys.OemQuestion }, { "`", Keys.Oemtilde }, { "-", Keys.OemMinus }, { "=", Keys.Oemplus }, { "Num+", Keys.Add }, { "Num-", Keys.Subtract }, { "Num*", Keys.Multiply }, { "Num/", Keys.Divide }, { "Num.", Keys.Decimal } };
        static readonly Dictionary<Keys, string> _back = _name.ToDictionary(x => x.Value, x => x.Key);
        static readonly string[] Bar = { " / " }; static List<Keys> List(string s) { var l = new List<Keys>(2); if (s == "") return l; foreach (var x in s.Split(Bar, StringSplitOptions.RemoveEmptyEntries)) { var k = Parse(x); if (k != Keys.None) l.Add(k); } return l; }
        /// <summary>"Ctrl+Shift+K" 를 키로. 모르는 이름이면 None</summary>
        public static Keys Parse(string s) { if (string.IsNullOrEmpty(s) || s.Length > 40) return Keys.None; Keys m = 0; s = s.Trim(); for (; ; ) { if (s.StartsWith("Ctrl+", StringComparison.OrdinalIgnoreCase) && s.Length > 5) { m |= C; s = s.Substring(5); } else if (s.StartsWith("Shift+", StringComparison.OrdinalIgnoreCase) && s.Length > 6) { m |= S; s = s.Substring(6); } else if (s.StartsWith("Alt+", StringComparison.OrdinalIgnoreCase) && s.Length > 4) { m |= A; s = s.Substring(4); } else break; } if (_name.TryGetValue(s, out var k)) return m | k; if (s.Length == 1) { char c = char.ToUpperInvariant(s[0]); if (c >= 'A' && c <= 'Z') return m | (Keys)c; if (c >= '0' && c <= '9') return m | Keys.D0 + (c - '0'); } if (s.Length == 4 && s.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && char.IsDigit(s[3])) return m | Keys.NumPad0 + (s[3] - '0'); if ((s[0] == 'F' || s[0] == 'f') && int.TryParse(s.Substring(1), out int f) && f >= 1 && f <= 24) return m | Keys.F1 + (f - 1); return Keys.None; }
        /// <summary>파일에 적는 이름</summary>
        public static string Plain(Keys k) { var c = k & Keys.KeyCode; if (c == Keys.None) return ""; string s = _back.TryGetValue(c, out var n) ? n : c >= Keys.A && c <= Keys.Z ? c.ToString() : c >= Keys.D0 && c <= Keys.D9 ? ((char)c).ToString() : c >= Keys.NumPad0 && c <= Keys.NumPad9 ? "Num" + (c - Keys.NumPad0) : c >= Keys.F1 && c <= Keys.F24 ? "F" + (c - Keys.F1 + 1) : null; return s == null ? "" : ((k & C) != 0 ? "Ctrl+" : "") + ((k & A) != 0 ? "Alt+" : "") + ((k & S) != 0 ? "Shift+" : "") + s; }
        /// <summary>화면에 보이는 이름</summary>
        public static string Text(Keys k) { string s = Plain(k); if (s == "") return ""; var c = k & Keys.KeyCode; string t = c == Keys.Left ? "←" : c == Keys.Right ? "→" : c == Keys.Up ? "↑" : c == Keys.Down ? "↓" : null; return t == null ? s : s.Substring(0, s.Length - _back[c].Length) + t; }
        public static bool Usable(Keys k) { var c = k & Keys.KeyCode; return Plain(k) != "" && c != Keys.Escape && c != Keys.Tab && k != (A | Keys.F4) && k != (A | Keys.Space) && k != (C | Keys.Escape); }

        // ── 글 속의 키 ──
        /// <summary>기능의 지금 키 (없으면 빈 글)</summary>
        public static string Of(string id) => Text(Get(id)?.K ?? Keys.None);
        /// <summary>1.9 때의 키 글자로 적어 둔 메뉴 항목을 지금 키로 바꾼다</summary>
        public static string Shown(string old) { if (string.IsNullOrEmpty(old)) return null; old = old == "Ctrl+Shift+V" ? old : Same(old); return _old.TryGetValue(old, out var id) ? Of(id) : old; }
        static string Same(string s) { var k = Parse(s.Replace("←", "Left").Replace("→", "Right").Replace("↑", "Up").Replace("↓", "Down")); return k == Keys.None ? s : Text(k); }
        /// <summary>"되돌리기 (Ctrl+Z)" 의 괄호 안을 지금 키로. 키가 없으면 괄호째 뺀다</summary>
        public static string Fill(string s) => string.IsNullOrEmpty(s) ? s : Regex.Replace(s, @" ?\(([^()가-힣]{1,20})\)", m => { if (!_old.TryGetValue(Same(m.Groups[1].Value), out var id)) return m.Value; string t = Of(id); return t == "" ? "" : (m.Value[0] == ' ' ? " (" : "(") + t + ")"; });
    }
}
