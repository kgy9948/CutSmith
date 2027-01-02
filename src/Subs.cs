// 자막: SRT · VTT · ASS/SSA 읽기와 SRT · ASS 쓰기
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NowKit;

namespace EditNow
{
    public sealed class SubLine { public long A, B; public TextS S; public double X, Y = .43; }
    public static class Subs
    {
        public static readonly string[] Exts = { ".srt", ".vtt", ".ass", ".ssa" }; public static bool Is(string f) => Exts.Contains(Path.GetExtension(f).ToLowerInvariant());
        const double Cell = 1.33;   // ASS 의 글자 크기는 줄 높이 기준, EditNow 는 글자(em) 기준
        /// <summary>마지막으로 고른 자막 모양 (새 자막의 기본)</summary>
        public static TextS Style { get { var s = Kit.Get("sub.style", ""); if (s != "") try { return TextS.Read(MiniJson.Parse(s)); } catch { } return new TextS { Size = 5.2, OutlineW = .35, Bold = true, VAlign = 2, Align = 1, MaxW = 88, Outline = 0xE6000000 }; } set { if (value.Fancy) return; var c = value.Copy(); c.Text = ""; var b = new StringBuilder("["); c.Write(b); Kit.Set("sub.style", b.ToString(1, b.Length - 1)); } }
        public static double StyleY { get => Kit.GetNum("sub.y", .43); set => Kit.Set("sub.y", Math.Round(value, 4)); }
        static string ReadText(string f)
        {
            var b = File.ReadAllBytes(f); if (b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB) return Encoding.UTF8.GetString(b, 3, b.Length - 3); if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2); if (b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b); } catch { return Encoding.GetEncoding(949).GetString(b); }   // 옛 한국어 자막
        }
        static long Tm(string s) { s = s.Trim().Replace(',', '.'); var p = s.Split(':'); double r = 0; foreach (var x in p) r = r * 60 + double.Parse(x, CultureInfo.InvariantCulture); return (long)Math.Round(r * En.TPS); }
        public static List<SubLine> Read(string f)
        {
            string t = ReadText(f).Replace("\r\n", "\n").Replace('\r', '\n'); var l = Path.GetExtension(f).ToLowerInvariant() is ".ass" or ".ssa" || t.Contains("[Script Info]") ? Ass(t) : Srt(t); l = l.Where(x => x.B > x.A && x.S.Text.Trim() != "").OrderBy(x => x.A).ToList(); if (l.Count == 0) throw new InvalidDataException(I18n.T("자막을 찾을 수 없습니다.")); return l;
        }
        static readonly Regex Arrow = new Regex(@"^\s*((?:\d+:)?\d+:\d+[.,]\d+)\s*-->\s*((?:\d+:)?\d+:\d+[.,]\d+)");
        static List<SubLine> Srt(string t)
        {
            var r = new List<SubLine>(); var ls = t.Split('\n'); for (int i = 0; i < ls.Length; i++) { var m = Arrow.Match(ls[i]); if (!m.Success) continue; var b = new List<string>(); int k = i + 1; for (; k < ls.Length && ls[k].Trim() != "" && !Arrow.IsMatch(ls[k]); k++) b.Add(ls[k]); if (k < ls.Length && Arrow.IsMatch(ls[k]) && b.Count > 0 && Regex.IsMatch(b.Last(), @"^\d+$")) b.RemoveAt(b.Count - 1); i = k - 1; var s = Style; string x = string.Join("\n", b); if (x.Contains("{\\an8}")) s.VAlign = 0; if (Regex.IsMatch(x, @"^\s*<i>.*</i>\s*$", RegexOptions.Singleline)) s.Italic = true; x = Regex.Replace(x, @"\{\\[^}]*\}|</?[a-zA-Z][^>]*>", ""); s.Text = x.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&nbsp;", " ").Replace("&amp;", "&").Trim(); r.Add(new SubLine { A = Tm(m.Groups[1].Value), B = Tm(m.Groups[2].Value), S = s, Y = s.VAlign == 0 ? -StyleY : StyleY }); } return r;
        }
        static uint Col(string s) { s = s.Trim().Trim('&', 'H', 'h'); uint v; if (!uint.TryParse(s, NumberStyles.HexNumber, null, out v)) return 0xFFFFFFFF; uint a = 255 - (v >> 24), b = v >> 16 & 255, g = v >> 8 & 255, r = v & 255; return a << 24 | r << 16 | g << 8 | b; }
        static List<SubLine> Ass(string t)
        {
            double rx = 384, ry = 288; var st = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase); string[] fs = null, fe = null; string sec = ""; bool ssa = t.IndexOf("[V4 Styles]", StringComparison.OrdinalIgnoreCase) >= 0; var r = new List<SubLine>(); double D(string s, double d) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
            foreach (var raw in t.Split('\n'))
            {
                string l = raw.Trim(); if (l.StartsWith("[")) { sec = l.ToLowerInvariant(); continue; } int c = l.IndexOf(':'); if (c < 0 || l.StartsWith(";")) continue; string k = l.Substring(0, c).Trim(), v = l.Substring(c + 1).Trim();
                if (k == "PlayResX") rx = D(v, rx); else if (k == "PlayResY") ry = D(v, ry); else if (k == "Format") { var f = v.Split(',').Select(x => x.Trim()).ToArray(); if (sec.Contains("styles")) fs = f; else if (sec.Contains("events")) fe = f; }
                else if (k == "Style" && fs != null) { var p = v.Split(','); var d = new Dictionary<string, string>(); for (int i = 0; i < fs.Length && i < p.Length; i++) d[fs[i]] = p[i].Trim(); if (d.ContainsKey("Name")) st[d["Name"].TrimStart('*')] = d; }
                else if (k == "Dialogue" && fe != null)
                {
                    var p = v.Split(new[] { ',' }, fe.Length); string G(string n) { int i = Array.IndexOf(fe, n); return i >= 0 && i < p.Length ? p[i] : ""; } string x = G("Text"); if (Regex.IsMatch(x, @"\\p[1-9]")) continue; Dictionary<string, string> sd; if (!st.TryGetValue(G("Style").Trim().TrimStart('*'), out sd)) sd = st.Values.FirstOrDefault() ?? new Dictionary<string, string>(); string S(string n, string d) => sd.TryGetValue(n, out var q) ? q : d;
                    var s = new TextS { Font = S("Fontname", "맑은 고딕").TrimStart('@'), Size = Math.Round(D(S("Fontsize", "18"), 18) / ry * 100 / Cell, 3), Bold = S("Bold", "0") != "0", Italic = S("Italic", "0") != "0", Color = Col(S("PrimaryColour", "&H00FFFFFF")), Outline = Col(S("OutlineColour", "&H00000000")), OutlineW = Math.Round(D(S("Outline", "2"), 2) / ry * 100, 3), ShadowD = Math.Round(D(S("Shadow", "0"), 0) / ry * 100, 3), Shadow = Col(S("BackColour", "&H80000000")), MaxW = 90 }; if (S("BorderStyle", "1") == "3") { s.Box = s.Outline; s.BoxPad = Math.Max(.4, s.OutlineW); s.OutlineW = 0; }
                    int an = (int)D(S("Alignment", "2"), 2); if (ssa) an = an > 8 ? an - 8 + 3 : an > 4 ? an - 4 + 6 : an; var mm = Regex.Match(x, @"\\an([1-9])"); if (mm.Success) an = int.Parse(mm.Groups[1].Value); s.Align = (an - 1) % 3; s.VAlign = an >= 7 ? 0 : an >= 4 ? 1 : 2; double mv = D(G("MarginV"), 0); if (mv == 0) mv = D(S("MarginV", "10"), 10); double mh = D(S(s.Align == 0 ? "MarginL" : "MarginR", "10"), 10); var o = new SubLine { A = Tm(G("Start")), B = Tm(G("End")), S = s, X = 0, Y = s.VAlign == 2 ? .5 - mv / ry : s.VAlign == 0 ? -.5 + mv / ry : 0 };
                    mm = Regex.Match(x, @"\\(?:pos|move)\(\s*([-\d.]+)\s*,\s*([-\d.]+)"); if (mm.Success) { o.X = D(mm.Groups[1].Value, 0) / rx - .5; o.Y = D(mm.Groups[2].Value, 0) / ry - .5; } mm = Regex.Match(x, @"^\{[^}]*\\(?:1?c)&H([0-9A-Fa-f]+)&"); if (mm.Success) s.Color = 0xFF000000 | Col(mm.Groups[1].Value) & 0xFFFFFF; mm = Regex.Match(x, @"^\{[^}]*\\fs([\d.]+)"); if (mm.Success) s.Size = Math.Round(D(mm.Groups[1].Value, 18) / ry * 100 / Cell, 3); if (Regex.IsMatch(x, @"^\{[^}]*\\b1")) s.Bold = true; if (Regex.IsMatch(x, @"^\{[^}]*\\i1")) s.Italic = true;
                    s.Text = Regex.Replace(x, @"\{[^}]*\}", "").Replace("\\N", "\n").Replace("\\n", "\n").Replace("\\h", " ").Trim(); r.Add(o);
                }
            }
            return r;
        }
        static string St(long t, char dec, int digits) { long ms = (long)Math.Round(t / (En.TPS / 1000.0)); if (digits == 2) { long cs = (long)Math.Round(ms / 10.0); return $"{cs / 360000}:{cs / 6000 % 60:00}:{cs / 100 % 60:00}{dec}{cs % 100:00}"; } return $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00}{dec}{ms % 1000:000}"; }
        public static List<Clip> Of(Project p) => p.Tracks.Where(t => t.Video && !t.Hide).SelectMany(t => t.Clips).Where(c => c.Type == "title" && !string.IsNullOrWhiteSpace(c.Text?.Text)).OrderBy(c => c.Start).ToList();
        static string AssCol(uint c) => "&H" + (255 - (c >> 24)).ToString("X2") + (c & 255).ToString("X2") + (c >> 8 & 255).ToString("X2") + (c >> 16 & 255).ToString("X2");
        public static void Write(Project p, string f)
        {
            var cs = Of(p); var b = new StringBuilder(); string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            if (f.EndsWith(".srt", StringComparison.OrdinalIgnoreCase)) { int n = 1; foreach (var c in cs) b.Append(n++).Append("\r\n").Append(St(c.Start, ',', 3)).Append(" --> ").Append(St(c.End, ',', 3)).Append("\r\n").Append(c.Text.Text.Trim().Replace("\n", "\r\n")).Append("\r\n\r\n"); }
            else
            {
                double ry = p.H, rx = p.W; b.Append($"[Script Info]\r\n; CutSmith {Kit.Version}\r\nScriptType: v4.00+\r\nPlayResX: {p.W}\r\nPlayResY: {p.H}\r\nWrapStyle: 0\r\nScaledBorderAndShadow: yes\r\nYCbCr Matrix: TV.709\r\n\r\n[V4+ Styles]\r\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\r\n"); var names = new Dictionary<string, string>(); var ev = new StringBuilder();
                foreach (var c in cs)
                {
                    var s = c.Text; int an = (s.VAlign == 0 ? 7 : s.VAlign == 1 ? 4 : 1) + s.Align; bool box = s.Box >> 24 != 0; string st = $"{s.Font.Replace(',', ' ')},{N(s.Size / 100 * ry * Cell)},{AssCol(s.Color)},&H000000FF,{AssCol(box ? s.Box : s.Outline)},{AssCol(s.Shadow)},{(s.Bold ? -1 : 0)},{(s.Italic ? -1 : 0)},0,0,100,100,0,0,{(box ? 3 : 1)},{N((box ? s.BoxPad : s.Outline >> 24 == 0 ? 0 : s.OutlineW) / 100 * ry)},{N(s.ShadowD / 100 * ry)},{an},{N(rx * .05)},{N(rx * .05)},{N(ry * .05)},1"; if (!names.TryGetValue(st, out var nm)) { nm = names.Count == 0 ? "Default" : "Style" + names.Count; names[st] = nm; b.Append("Style: ").Append(nm).Append(',').Append(st).Append("\r\n"); }
                    ev.Append($"Dialogue: 0,{St(c.Start, '.', 2)},{St(c.End, '.', 2)},{nm},,0,0,0,,{{\\pos({N((c.X.V + .5) * rx)},{N((c.Y.V + .5) * ry)})}}").Append(s.Text.Trim().Replace("\n", "\\N")).Append("\r\n");
                }
                b.Append("\r\n[Events]\r\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\r\n").Append(ev);
            }
            File.WriteAllText(f, b.ToString(), new UTF8Encoding(true));
        }
    }
    public sealed partial class Ed
    {
        public Track SubTrack => P.Tracks.FirstOrDefault(t => t.Role == "sub");
        public int AddSubs(List<SubLine> l, long offset = 0) { var made = new List<long>(); Do("자막 불러오기", () => { foreach (var s in l) { long a = P.Snap(s.A + offset), b = Math.Max(a + P.Frame, P.Snap(s.B + offset)); var c = new Clip { Id = P.NextId++, Type = "title", Name = "", Dur = b - a, Text = s.S }; c.X.V = Math.Round(s.X, 4); c.Y.V = Math.Round(s.Y, 4); PutFree(c, a, SubTrack, "sub"); made.Add(c.Id); } }); if (Edition < Edition.Edits) Edition = Edition.Edits; return made.Count; }
        /// <summary>지금 선에 새 자막</summary>
        public Clip AddTitle(string text = null)
        {
            var s = Subs.Style; s.Text = text ?? I18n.T("자막을 입력하세요"); var c = new Clip { Id = P.NextId++, Type = "title", Dur = P.Snap(En.TPS * 5 / 2), Text = s }; c.Y.V = s.VAlign == 0 ? -Math.Abs(Subs.StyleY) : s.VAlign == 1 ? 0 : Math.Abs(Subs.StyleY); long at = P.Snap(_now); var t = SubTrack; if (t != null) { var nx = t.Clips.FirstOrDefault(x => x.Start > at); if (nx != null && t.At(at) == null && nx.Start - at >= P.Frame * 8) c.Dur = Math.Min(c.Dur, nx.Start - at); } Do("자막 넣기", () => PutFree(c, at, t, "sub")); Select(c.Id); return c;
        }
        /// <summary>모양 · 위치를 모든 자막에</summary>
        public void StyleAll(Clip from) => Do("모든 자막에 적용", () => { foreach (var c in P.Tracks.SelectMany(t => t.Clips).Where(c => c.Type == "title" && c != from)) { string x = c.Text.Text; var wt = c.Text.WT; c.Text = from.Text.Copy(); c.Text.Text = x; c.Text.WT = wt; c.X = from.X.Copy(); c.Y = from.Y.Copy(); c.MIn = from.MIn; c.MInD = from.MInD; c.MOut = from.MOut; c.MOutD = from.MOutD; } });
        // ── 속도 · 소리 떼기 · 전환 ──
        public void SetSpeed(Clip c, double speed)
        {
            speed = Math.Max(.1, Math.Min(60, speed)); if (!c.Timed || Math.Abs(speed - c.Speed) < 1e-9) return; var t = TrackOf(c); long src = c.SrcLen, old = c.End; if (c.SrcKeep > 0 && Math.Abs(src - c.SrcKeep) <= P.Frame * 2 * Math.Max(1, c.Speed)) src = c.SrcKeep; else c.SrcKeep = src; bool main = t == P.Main; long s = c.Start, dur0 = c.Dur; c.Speed = speed; c.Dur = Math.Max(P.Frame, P.FrameT(P.FrameAt((long)(src / speed) + P.Frame / 50))); if (c.Dur != dur0) foreach (var p in c.Params) if (p.K != null) for (int q = 0; q < p.K.Count; q++) { var kf = p.K[q]; kf.T = (long)Math.Round(kf.T * (double)c.Dur / dur0); p.K[q] = kf; } if (main) { Pack(); if (c.End < old) ShiftOut(c.End, old); else if (c.End > old) ShiftIn(old, c.End - old); } else { int i = t.Clips.IndexOf(c); if (i + 1 < t.Clips.Count && t.Clips[i + 1].Start < c.End) { long d = c.End - t.Clips[i + 1].Start; for (int k = i + 1; k < t.Clips.Count; k++) t.Clips[k].Start += d; } }
        }
        public void SplitStreams(Clip c)
        {
            var m = P.MediaOf(c);
            if (m == null || m.Audio < 2 || TrackOf(c).Lock || c.Mute) return;
            Do("소리 줄기별로 나누기", () =>
            {
                for (int i = 0; i < m.Audio; i++)
                {
                    var a = c.Copy(P.NextId++);
                    a.Type = "audio";
                    a.Name = m.StreamLabel(i);
                    a.AStream = i;
                    a.Fx.Clear();
                    a.TIn = a.TOut = "";
                    a.Mask = null;
                    PutFree(a, c.Start);
                }
                c.Mute = true;
            });
        }
        public void DetachAudio(Clip c) { var m = P.MediaOf(c); if (c.Type != "video" || m == null || m.Audio == 0 || c.Mute) return; Do("소리 떼어 내기", () => { var a = c.Copy(P.NextId++); a.Type = "audio"; a.Fx.Clear(); a.TIn = a.TOut = ""; a.Mask = null; c.Mute = true; PutFree(a, c.Start); }); }
        /// <summary>전환을 놓을 자리: 고른 클립의 앞 이음매, 없으면 지금 선에서 가장 가까운 본편 이음매</summary>
        public Clip SeamClip() { var o = One; if (o != null && o.Visual && TrackOf(o).Role != "sub") return o; var m = P.Main.Clips; return m.Count == 0 ? null : m.OrderBy(c => Math.Abs(c.Start - _now)).First(); }
        public long MaxTrans(Clip c) { var t = TrackOf(c); var p = t?.Prev(c); return P.Snap(p == null ? c.Dur : Math.Min(p.Dur, c.Dur)); }
        public bool SetTrans(Clip c, string id, long dur) { if (c == null) return false; Do(id == "" ? "전환 빼기" : "전환 넣기", () => { c.TIn = id; c.TInDur = id == "" ? 0 : Math.Max(P.Frame * 2, Math.Min(P.Snap(dur), MaxTrans(c))); }); return true; }
        public FxI ColorFx(Clip c, bool make) { var f = c.Fx.FirstOrDefault(x => x.Id == "color"); if (f == null && make) { f = FxCat.Make("color"); c.Fx.Insert(0, f); } return f; }
    }
}
