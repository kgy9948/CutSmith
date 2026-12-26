// 글자: 글꼴 고르기(없는 Windows 글꼴은 비슷한 것으로) · 글자마다 빠진 글꼴 채우기 · 줄 나누기 · 말줄임, 그리고 WinForms 의 TextRenderer
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using SkiaSharp;

namespace System.Drawing
{
    static class Txt
    {
        /// <summary>화면 점 밀도 (96 × 배율). 창을 만들기 전에 정해진다</summary>
        public static float Dpi = 96; public const float Asc = 1.06f, Line = 1.33f;   // 줄 높이는 Segoe UI · 맑은 고딕과 같게: 자리는 모두 그 글꼴에 맞춰 짜여 있다
        static string[] _names; public static string[] Names => _names ??= SKFontManager.Default.FontFamilies.Where(n => !string.IsNullOrWhiteSpace(n) && n[0] != '.').Distinct().OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        static HashSet<string> _have; static bool Have(string n) => (_have ??= new HashSet<string>(Names, StringComparer.OrdinalIgnoreCase)).Contains(n); static string Pick(params string[] l) => l.FirstOrDefault(Have);
        static string _ui, _mono, _serif;
        public static string Ui => _ui ??= Pick("Pretendard Variable", "Pretendard", "Noto Sans CJK KR", "Noto Sans KR", "Source Han Sans KR", "Spoqa Han Sans Neo", "NanumBarunGothic", "NanumGothic", "Nanum Gothic", "UnDotum", "Baekmuk Dotum", "Inter", "Ubuntu", "Cantarell", "Noto Sans", "Open Sans", "DejaVu Sans", "Liberation Sans") ?? Names.FirstOrDefault() ?? "sans-serif";
        public static string Mono => _mono ??= Pick("D2Coding", "Noto Sans Mono CJK KR", "NanumGothicCoding", "JetBrains Mono", "Ubuntu Mono", "Noto Sans Mono", "DejaVu Sans Mono", "Liberation Mono") ?? Ui; static string Serif => _serif ??= Pick("Noto Serif CJK KR", "Noto Serif KR", "Source Han Serif KR", "NanumMyeongjo", "Nanum Myeongjo", "UnBatang", "Baekmuk Batang", "Noto Serif", "DejaVu Serif", "Liberation Serif") ?? Ui;
        // Windows 에만 있는 이름 → 비슷한 것. 다른 이름은 아래에서 있는 것 그대로
        static string Map(string n)
        {
            if (string.IsNullOrEmpty(n)) return Ui; if (Have(n)) return n; switch (n) { case "Consolas": case "Courier New": case "Lucida Console": case "Cascadia Mono": case "Cascadia Code": return Pick("Liberation Mono") is { } m && n == "Courier New" ? m : Mono; case "바탕": case "Batang": case "궁서": case "Gungsuh": case "Times New Roman": case "Georgia": case "Cambria": return n == "Times New Roman" && Pick("Liberation Serif", "Tinos") is { } t ? t : Serif; case "Arial": case "Helvetica": return Pick("Liberation Sans", "Arimo") ?? Ui; case "Impact": return Pick("Anton", "League Gothic", "Oswald") ?? Ui; }
            // 받은 글꼴은 놓지 않는다: Skia 는 같은 글꼴에 같은 것을 돌려주므로, 놓으면 쓰고 있던 화면 글꼴까지 사라진다
            var f = SKFontManager.Default.MatchFamily(n); return f != null && string.Equals(f.FamilyName, n, StringComparison.OrdinalIgnoreCase) ? n : Ui;
        }
        static readonly Dictionary<(string, bool, bool), Face> _faces = new(); public static bool IsIcon(string n) => n == "Segoe MDL2 Assets" || n == "Segoe Fluent Icons";
        public static Face Get(string n, bool b, bool i) { lock (_faces) { if (!_faces.TryGetValue((n, b, i), out var f)) _faces[(n, b, i)] = f = new Face(n, b, i); return f; } }

        internal sealed class Face
        {
            public readonly bool Icon, Bold, Italic; public readonly SKTypeface Main; readonly SKFontStyle _st; readonly Dictionary<int, SKTypeface> _sub = new(); readonly Dictionary<(IntPtr, int), SKFont> _fonts = new(); readonly Dictionary<(string, int), float> _w = new();
            public Face(string n, bool b, bool i) { Icon = IsIcon(n); Bold = b; Italic = i; _st = new SKFontStyle(b ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, i ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright); Main = SKFontManager.Default.MatchFamily(Icon ? Ui : Map(n), _st) ?? SKTypeface.Default; }
            SKTypeface For(int cp) { if (cp < 32) return Main; lock (_sub) { if (_sub.TryGetValue(cp, out var t)) return t; t = Main.GetGlyph(cp) != 0 ? Main : SKFontManager.Default.MatchCharacter(Main.FamilyName, _st, new[] { "ko" }, cp) ?? Main; if (t != Main) { var same = _sub.Values.FirstOrDefault(x => x.FamilyName == t.FamilyName && x.FontWeight == t.FontWeight && x != Main); if (same != null && same.GetGlyph(cp) != 0) t = same; } return _sub[cp] = t; } }
            /// <summary>글꼴이 같은 글자끼리 묶기. 붙는 글자(결합 · 변이 선택 · ZWJ)는 앞 글자를 따른다</summary>
            public List<(SKTypeface tf, string s)> Runs(string s)
            {
                var r = new List<(SKTypeface, string)>(); if (string.IsNullOrEmpty(s)) return r; SKTypeface cur = null; int a = 0; bool zwj = false;
                for (int i = 0; i < s.Length;) { int n = char.IsSurrogatePair(s, i) ? 2 : 1, cp = n == 2 ? char.ConvertToUtf32(s, i) : s[i]; bool stick = cur != null && (zwj || cp == 0x200D || cp >= 0xFE00 && cp <= 0xFE0F || cp >= 0x1F3FB && cp <= 0x1F3FF || cp >= 0x300 && cp <= 0x36F || cp == 0x20E3 || cp == ' '); zwj = cp == 0x200D; var t = stick ? cur : For(cp); if (cur != null && t != cur) { r.Add((cur, s.Substring(a, i - a))); a = i; } cur = t; i += n; } r.Add((cur, s.Substring(a))); return r;
            }
            public SKFont F(SKTypeface t, float px) { var k = (t.Handle, (int)Math.Round(px * 64)); lock (_fonts) { if (_fonts.TryGetValue(k, out var f)) return f; f = new SKFont(t, px) { Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.Slight, Subpixel = true, Embolden = Bold && t.FontWeight < 600, SkewX = Italic && !t.IsItalic ? -0.22f : 0 }; if (_fonts.Count > 200) _fonts.Clear(); return _fonts[k] = f; } }
            /// <summary>글꼴에 없는 세모 · 마름모 · 별 같은 표시는 직접 그린다 (글꼴이 몇 개 없는 시스템)</summary>
            bool Mark(char c) { if (c < 0x2190 || c > 0x2BFF || !Mdl.Has(c)) return false; var t = For(c); return t.GetGlyph(c) == 0; } int NextMark(string s, int a) { for (; a < s.Length; a++) if (Mark(s[a])) break; return a; }
            public float Width(string s, float px) { if (string.IsNullOrEmpty(s)) return 0; if (Icon) return px * s.Length; int mk = NextMark(s, 0); if (mk < s.Length) return Width(s.Substring(0, mk), px) + px * .85f + Width(s.Substring(mk + 1), px); var k = (s, (int)Math.Round(px * 64)); lock (_w) if (_w.TryGetValue(k, out float v)) return v; float w = 0; foreach (var (t, x) in Runs(s)) w += F(t, px).MeasureText(x); lock (_w) { if (_w.Count > 6000) _w.Clear(); _w[k] = w; } return w; }
            public void Draw(SKCanvas c, string s, float x, float base_, float px, SKPaint p)
            {
                if (Icon) { foreach (char ch in s) { Mdl.Draw(c, ch, x, base_ - px * Asc + px * (Line - 1) / 2, px, p); x += px; } return; } int mk = NextMark(s, 0); if (mk < s.Length) { string a = s.Substring(0, mk); Draw(c, a, x, base_, px, p); x += Width(a, px); Mdl.Draw(c, s[mk], x, base_ - px * .72f, px * .85f, p); Draw(c, s.Substring(mk + 1), x + px * .85f, base_, px, p); return; } if (s.Length == 0) return; foreach (var (t, z) in Runs(s)) { var f = F(t, px); c.DrawText(z, x, base_, SKTextAlign.Left, f, p); x += f.MeasureText(z); }
            }
        }
        /// <summary>폭에 맞춰 줄 나누기. 폭 0 이면 줄바꿈 문자에서만. 한글 · 한자는 글자 사이에서도 나눈다</summary>
        public static List<string> Wrap(string s, Font f, float w)
        {
            var r = new List<string>(); foreach (var raw in s.Replace("\r", "").Split('\n'))
            {
                if (w <= 0 || f.Face.Width(raw, f.Px) <= w + .5f) { r.Add(raw); continue; } string t = raw;
                while (t.Length > 0)
                {
                    int lo = 1, hi = t.Length; while (lo < hi) { int m = (lo + hi + 1) / 2; if (f.Face.Width(t.Substring(0, m).TrimEnd(), f.Px) <= w + .5f) lo = m; else hi = m - 1; } if (lo >= t.Length) { r.Add(t); break; }
                    int k = lo; bool Cjk(char c) => c >= 0x2E80 && c < 0xD7B0 || c >= 0xF900 && c < 0xFB00 || c >= 0xFF00 && c < 0xFF60; while (k > 0 && !(t[k] == ' ' || t[k - 1] == ' ' || t[k - 1] == '-' && k > 1 || Cjk(t[k]) && !(t[k] >= 0xAC00 && t[k] < 0xD7B0) || Cjk(t[k - 1]) && !(t[k - 1] >= 0xAC00 && t[k - 1] < 0xD7B0))) k--; if (k == 0) { k = lo; if (k < t.Length && char.IsLowSurrogate(t[k]) && k > 1) k--; } r.Add(t.Substring(0, k).TrimEnd()); t = t.Substring(k).TrimStart(' ');
                }
            }
            return r;
        }
        public static string Ellip(string s, Font f, float w, bool path = false)
        {
            if (f.Face.Width(s, f.Px) <= w + .75f) return s; const string e = "…"; if (path) { int c = s.LastIndexOfAny(new[] { '/', '\\' }); if (c > 0) { string tail = s.Substring(c); for (int n = c - 1; n > 0; n--) { string z = s.Substring(0, n) + e + tail; if (f.Face.Width(z, f.Px) <= w) return z; } } }
            int lo = 0, hi = s.Length; while (lo < hi) { int m = (lo + hi + 1) / 2; if (f.Face.Width(s.Substring(0, m) + e, f.Px) <= w) lo = m; else hi = m - 1; } if (lo > 0 && lo < s.Length && char.IsLowSurrogate(s[lo])) lo--; return lo == 0 ? w > f.Px * .6f ? e : "" : s.Substring(0, lo).TrimEnd() + e;
        }
        /// <summary>여러 줄 놓기 (h · v: 0 왼쪽/위 · 1 가운데 · 2 오른쪽/아래)</summary>
        public static void Lines(Graphics g, List<string> l, Font f, SKPaint p, float x, float y, float w, float h, int ha, int va, bool snap)
        {
            float lh = f.Px * Line, th = lh * l.Count, y0 = va == 0 ? y : va == 1 ? y + (h - th) / 2 : y + h - th; p.IsAntialias = true;
            for (int i = 0; i < l.Count; i++) { if (l[i].Length == 0) continue; float lw = f.Face.Width(l[i], f.Px), lx = ha == 0 ? x : ha == 1 ? x + (w - lw) / 2 : x + w - lw, by = y0 + i * lh + f.Px * Asc; if (snap) { by = (float)Math.Round(by); lx = (float)Math.Round(lx); } f.Face.Draw(g.C, l[i], lx, by, f.Px, p); if (f.Underline || f.Strikeout) { float t = Math.Max(1, f.Px / 15); p.Style = SKPaintStyle.Fill; float uy = f.Underline ? by + f.Px * .12f : by - f.Px * .3f; g.C.DrawRect(lx, (float)Math.Round(uy), lw, (float)Math.Round(t), p); } }
        }
        public static void Str(Graphics g, string s, Font f, Brush b, RectangleF r, StringFormat q)
        {
            if (string.IsNullOrEmpty(s)) return; using var p = new SKPaint(); b.Set(p); bool box = r.Width > 0; float pad = q.Tight ? 0 : f.Px / 6; int ha = (int)q.Alignment, va = (int)q.LineAlignment; bool wrap = box && (q.FormatFlags & StringFormatFlags.NoWrap) == 0; var l = Wrap(s, f, wrap ? Math.Max(1, r.Width - pad * 2) : 0);
            if (box && r.Height > 0) { int max = Math.Max(1, (int)((r.Height + f.Px * .3f) / (f.Px * Line))); if (l.Count > max) { l = l.Take(max).ToList(); if (q.Trimming >= StringTrimming.EllipsisCharacter) l[max - 1] = Ellip(l[max - 1] + "…", f, r.Width - pad * 2); } } if (box && q.Trimming >= StringTrimming.EllipsisCharacter) for (int i = 0; i < l.Count; i++) l[i] = Ellip(l[i], f, r.Width - pad * 2);
            if (box) Lines(g, l, f, p, r.X + pad, r.Y, r.Width - pad * 2, r.Height > 0 ? r.Height : 0, ha, r.Height > 0 ? va : 0, false); else { float w = l.Max(x => f.Face.Width(x, f.Px)) + pad * 2, h = l.Count * f.Px * Line; Lines(g, l, f, p, r.X + pad - (ha == 1 ? w / 2 : ha == 2 ? w : 0), r.Y - (va == 1 ? h / 2 : va == 2 ? h : 0), w - pad * 2, h, ha, 0, false); }
        }
    }
}
namespace System.Windows.Forms
{
    [Flags] public enum TextFormatFlags { Default = 0, Left = 0, Top = 0, HorizontalCenter = 1, Right = 2, VerticalCenter = 4, Bottom = 8, WordBreak = 16, SingleLine = 32, ExpandTabs = 64, NoClipping = 256, ExternalLeading = 512, NoPrefix = 2048, Internal = 4096, TextBoxControl = 8192, PathEllipsis = 16384, EndEllipsis = 32768, ModifyString = 65536, WordEllipsis = 262144, HidePrefix = 1048576, PreserveGraphicsClipping = 16777216, PreserveGraphicsTranslateTransform = 33554432, NoPadding = 268435456, LeftAndRightPadding = 536870912, GlyphOverhangPadding = 0 }
    public static class TextRenderer
    {
        static string Amp(string s, TextFormatFlags f) { if (s == null) return ""; if ((f & (TextFormatFlags.NoPrefix)) != 0 || s.IndexOf('&') < 0) return s; var b = new StringBuilder(); for (int i = 0; i < s.Length; i++) { if (s[i] == '&' && i + 1 < s.Length) i++; b.Append(s[i]); } return b.ToString(); }
        static float Pad(Font f, TextFormatFlags k) => (k & TextFormatFlags.NoPadding) != 0 ? 0 : (float)Math.Ceiling(f.Px * Txt.Line / 6);
        public static void DrawText(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags k = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter)
        {
            s = Amp(s, k); if (s.Length == 0 || c.A == 0) return; float pad = Pad(f, k), w = Math.Max(0, r.Width - pad * 2); bool one = (k & (TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl)) == 0, ell = (k & (TextFormatFlags.EndEllipsis | TextFormatFlags.WordEllipsis | TextFormatFlags.PathEllipsis)) != 0; var l = (k & TextFormatFlags.SingleLine) != 0 ? new List<string> { s.Replace("\r", "").Replace('\n', ' ') } : Txt.Wrap(s, f, one ? 0 : Math.Max(1, w)); bool path = (k & TextFormatFlags.PathEllipsis) != 0;
            if (ell && one) for (int i = 0; i < l.Count; i++) l[i] = Txt.Ellip(l[i], f, w, path); else if (ell) { int max = Math.Max(1, (int)((r.Height + f.Px * .3f) / (f.Px * Txt.Line))); if (l.Count > max) { l = l.Take(max).ToList(); l[max - 1] = Txt.Ellip(l[max - 1] + "…", f, w); } }
            int ha = (k & TextFormatFlags.HorizontalCenter) != 0 ? 1 : (k & TextFormatFlags.Right) != 0 ? 2 : 0, va = (k & TextFormatFlags.VerticalCenter) != 0 ? 1 : (k & TextFormatFlags.Bottom) != 0 ? 2 : 0; using var p = new SKPaint { Color = c.Sk() };
            void Go() { bool clip = (k & TextFormatFlags.NoClipping) == 0; if (clip) { g.C.Save(); g.C.ClipRect(new SKRect(r.X, r.Y, r.Right, r.Bottom)); } Txt.Lines(g, l, f, p, r.X + pad, r.Y, w, r.Height, ha, va, true); if (clip) g.C.Restore(); } if ((k & TextFormatFlags.PreserveGraphicsTranslateTransform) != 0) Go(); else g.NoUser(Go);
        }
        public static void DrawText(Graphics g, string s, Font f, Point p, Color c, TextFormatFlags k = TextFormatFlags.Default) { var z = MeasureText(s, f, Size.Empty, k); DrawText(g, s, f, new Rectangle(p.X, p.Y, z.Width + 4, z.Height + 2), c, k & ~(TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis)); }
        public static void DrawText(Graphics g, string s, Font f, Rectangle r, Color c, Color back, TextFormatFlags k) { using (var b = new SolidBrush(back)) g.FillRectangle(b, r); DrawText(g, s, f, r, c, k); }
        public static Size MeasureText(string s, Font f) => MeasureText(s, f, Size.Empty, TextFormatFlags.Default); public static Size MeasureText(string s, Font f, Size a) => MeasureText(s, f, a, TextFormatFlags.Default); public static Size MeasureText(Graphics g, string s, Font f) => MeasureText(s, f); public static Size MeasureText(Graphics g, string s, Font f, Size a) => MeasureText(s, f, a); public static Size MeasureText(Graphics g, string s, Font f, Size a, TextFormatFlags k) => MeasureText(s, f, a, k);
        public static Size MeasureText(string s, Font f, Size a, TextFormatFlags k) { s = Amp(s, k); if (s.Length == 0) return Size.Empty; float pad = Pad(f, k); var l = Txt.Wrap(s, f, (k & TextFormatFlags.WordBreak) != 0 && a.Width > 0 && a.Width < 1000000 ? Math.Max(1, a.Width - pad * 2) : 0); return new Size((int)Math.Ceiling(l.Max(x => f.Face.Width(x, f.Px)) + pad * 2), (int)Math.Ceiling(l.Count * f.Px * Txt.Line)); }
    }
}
