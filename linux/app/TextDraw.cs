// 자막 · 제목 글자 그리기: engine/text.cpp (DirectWrite) 와 같은 배치 · 움직임을 HarfBuzz + Skia 로. 엔진이 en_text_host 로 부른다 (여러 스레드)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using HarfBuzzSharp;
using NowKit;
using SkiaSharp;

namespace EditNow
{
    static unsafe class TextDraw
    {
        [DllImport("CutSmith.Engine.dll")] static extern void en_text_host(delegate* unmanaged<byte*, int, int, int, int*, byte**, int> f); [DllImport("CutSmith.Engine.dll")] static extern IntPtr en_text_alloc(int n); static bool _on;
        public static void Start() { if (_on || OperatingSystem.IsWindows()) return; _on = true; en_text_host(&Call); }
        [UnmanagedCallersOnly] static int Call(byte* json, int W, int H, int measure, int* size, byte** px)
        {
            try { int n = 0; while (json[n] != 0) n++; var j = MiniJson.Obj(MiniJson.Parse(System.Text.Encoding.UTF8.GetString(json, n))); using var b = Draw(new Style(j), W, H, measure != 0, out var z); size[0] = z.Width; size[1] = z.Height; if (measure != 0) return 0; if (b == null) return -1; int len = b.Width * b.Height * 4; var p = en_text_alloc(len); System.Buffer.MemoryCopy((void*)b.GetPixels(), (void*)p, len, len); *px = (byte*)p; return 0; }
            catch (Exception ex) { Kit.Log("글자 그리기: " + ex); return -1; }
        }
        sealed class Style
        {
            public string Text, Font; public float Size, OutW, ShD, Spacing, LineH, BoxPad, MaxW, L2, Prog, BarW, BoxR; public uint Color, Outline, Box, Shadow, Color2, Color3, BarC; public bool Bold, Italic, Band, Fancy; public int Align, Anim, Vis, Bar;
            public Style(Dictionary<string, object> j) { float F(string k) => j.TryGetValue(k, out var v) && v is double d ? (float)d : 0; uint U(string k) => j.TryGetValue(k, out var v) && v is double d ? (uint)d : 0; Text = j.TryGetValue("text", out var t) ? t as string ?? "" : ""; Font = j.TryGetValue("font", out t) ? t as string ?? "" : ""; Size = F("size"); OutW = F("outlineW"); ShD = F("shadowD"); Spacing = F("spacing"); LineH = F("lineH"); BoxPad = F("boxPad"); MaxW = F("maxW"); L2 = F("l2"); Prog = F("prog"); BarW = F("barW"); BoxR = F("boxR"); Color = U("color"); Outline = U("outline"); Box = U("box"); Shadow = U("shadow"); Color2 = U("color2"); Color3 = U("color3"); BarC = U("barC"); Bold = F("bold") != 0; Italic = F("italic") != 0; Band = F("band") != 0; Fancy = F("fancy") != 0; Align = (int)F("align"); Anim = (int)F("anim"); Vis = (int)F("vis"); Bar = (int)F("bar"); }
        }
        static SKColor C(uint c, float a = 1) => new SKColor((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)Math.Round((c >> 24) * Math.Clamp(a, 0, 1)));
        // ── 글자 모양 잡기 ──
        struct G { public ushort Id; public float X, Y; public int At; public SKTypeface Tf; } sealed class Ln { public List<G> G = new(); public float W; }
        static readonly ConcurrentDictionary<IntPtr, HarfBuzzSharp.Font> _hb = new(); static readonly object _sh = new();
        /// <summary>DirectWrite 의 기본처럼 글자쌍 간격은 줄이지 않는다</summary>
        static readonly Feature[] NoKern = { new Feature(new Tag('k', 'e', 'r', 'n'), 0, 0, uint.MaxValue) };
        static HarfBuzzSharp.Font Hb(SKTypeface t) => _hb.GetOrAdd(t.Handle, _ => { using var s = t.OpenStream(out int ix); var d = new byte[s.Length]; s.Read(d, d.Length); var m = Marshal.AllocHGlobal(d.Length); Marshal.Copy(d, 0, m, d.Length); var bl = new Blob(m, d.Length, MemoryMode.ReadOnly); var fc = new Face(bl, (uint)ix); fc.UnitsPerEm = t.UnitsPerEm; var f = new HarfBuzzSharp.Font(fc); f.SetScale(t.UnitsPerEm, t.UnitsPerEm); f.SetFunctionsOpenType(); return f; });
        static Ln Shape(Txt.Face f, string s, float px, float spacing)
        {
            var l = new Ln(); int at = 0; lock (_sh) foreach (var (tf, z) in f.Runs(s))
            {
                var hf = Hb(tf); float k = px / tf.UnitsPerEm; using var b = new HarfBuzzSharp.Buffer(); b.AddUtf16(z); b.GuessSegmentProperties(); hf.Shape(b, NoKern); var inf = b.GlyphInfos; var pos = b.GlyphPositions; int last = -1;
                for (int i = 0; i < inf.Length; i++) { int c = at + (int)inf[i].Cluster; l.G.Add(new G { Id = (ushort)inf[i].Codepoint, X = l.W + pos[i].XOffset * k, Y = -pos[i].YOffset * k, At = c, Tf = tf }); l.W += pos[i].XAdvance * k; if (spacing != 0 && c != last) l.W += spacing; last = c; } at += z.Length;
            }
            return l;
        }
        /// <summary>글꼴의 (줄 높이, 기준선) 배수. 없는 글꼴을 대신할 때는 맑은 고딕의 값이라 Windows 에서 만든 것과 줄 자리가 같다</summary>
        static (float h, float b) Met(Txt.Face f, string name) { if (f.Main.FamilyName != name) return (1.33008f, 1.08789f); var m = f.F(f.Main, 100).Metrics; return ((-m.Ascent + m.Descent + m.Leading) / 100, -m.Ascent / 100); }
        static void Put(SKCanvas c, Txt.Face f, Ln l, float x, float y, float px, SKPaint p, int from = 0, int to = int.MaxValue)
        {
            for (int i = 0; i < l.G.Count;) { int e = i; while (e < l.G.Count && l.G[e].Tf == l.G[i].Tf) e++; var ids = new List<ushort>(); var ps = new List<SKPoint>(); for (int k = i; k < e; k++) if (l.G[k].At >= from && l.G[k].At < to) { ids.Add(l.G[k].Id); ps.Add(new SKPoint(l.G[k].X, l.G[k].Y)); } if (ids.Count > 0) { using var fo = new SKFont(l.G[i].Tf, px) { Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.None, Subpixel = true, Embolden = f.Bold && l.G[i].Tf.FontWeight < 600, SkewX = f.Italic && !l.G[i].Tf.IsItalic ? -0.22f : 0 }; using var bb = new SKTextBlobBuilder(); bb.AddPositionedRun(ids.ToArray(), fo, ps.ToArray()); using var bl = bb.Build(); if (bl != null) c.DrawText(bl, x, y, p); } i = e; }
        }
        static string Trim(string s) => s.TrimEnd(' ', '\t', '\r');
        /// <summary>폭에 맞춰 나눈 줄: (글, 원래 글에서의 자리)</summary>
        static List<(string s, int at)> Wrap(Txt.Face f, string s, float px, float spacing, float w)
        {
            var r = new List<(string, int)>(); int a = 0; while (a <= s.Length)
            {
                int e = s.IndexOf('\n', a); if (e < 0) e = s.Length; int p = a; do { var sh = Shape(f, s.Substring(p, e - p), px, spacing); int cut = e; if (sh.W > w + .01f && e - p > 1) { int lim = e; foreach (var g in sh.G) { float right = g.X; if (right > w) { lim = p + g.At; break; } } bool Fit(int q) => Shape(f, Trim(s.Substring(p, q - p)), px, spacing).W <= w + .01f; int best = -1; for (int q = Math.Min(e, lim + 1); q > p; q--) if (Brk(s, q) && Fit(q)) { best = q; break; } if (best < 0) { best = Math.Max(p + 1, lim - 1); while (best > p + 1 && !Fit(best)) best--; if (best < e && char.IsLowSurrogate(s[best]) && best > p + 1) best--; } cut = best; } r.Add((Trim(s.Substring(p, cut - p)), p)); p = cut; while (p < e && s[p] == ' ') p++; } while (p < e); a = e + 1;
            }
            return r;
        }
        static bool Brk(string s, int q) { if (q >= s.Length) return true; char a = s[q - 1], b = s[q]; if (b == ' ') return false; if (a == ' ' || a == '-' || a == '\t') return true; bool Id(char c) => c >= 0x2E80 && c < 0xA4D0 || c >= 0xAC00 && c < 0xD7B0 || c >= 0xF900 && c < 0xFB00 || c >= 0xFF00 && c < 0xFF60; if (!Id(a) && !Id(b)) return false; return "!),.:;?]}¢°·’”†‡›℃∶、。〃〆〕〗〞﹚﹜！＂％＇），．：；？］｝～".IndexOf(b) < 0 && "([{£¥‘“〈《「『【〔〖〝﹙﹛＄（．［｛￡￥".IndexOf(a) < 0; }
        // ── 그리기 ──
        static SKBitmap Draw(Style s, int W, int H, bool measure, out Size z)
        {
            z = Size.Empty; string tx = s.Text.Length == 0 ? " " : s.Text.Replace("\r", ""); string fn = s.Font.Length == 0 ? "Malgun Gothic" : s.Font; var f = Txt.Get(fn, s.Bold, s.Italic); var (mh, mb) = Met(f, fn); float px = Math.Max(4f, s.Size / 100 * H), mw = Math.Max(px, W * s.MaxW / 100), ow = s.Outline >> 24 != 0 ? s.OutW / 100 * H : 0, sd = s.Shadow >> 24 != 0 ? s.ShD / 100 * H : 0, bp = s.Box >> 24 != 0 ? s.BoxPad / 100 * H : 0; if (s.Fancy || measure) return Fancy(s, W, H, measure, tx, f, mh, mb, px, mw, ow, sd, bp, out z);
            float sp = s.Spacing / 100 * px, k = s.LineH > 0 ? s.LineH / 1.2f : 1, lh = mh * px * k, bl = mb * px * k; var ls = Wrap(f, tx, px, sp, mw).Select(q => (l: Shape(f, q.s, px, sp), q.at)).ToList(); float tw = ls.Max(q => q.l.W), th = ls.Count * lh, pad = (float)Math.Ceiling(Math.Max(Math.Max(ow * 1.5f, bp), 2f) + sd + px * 0.12f); int w = Math.Min(16384, (int)Math.Ceiling(tw + pad * 2)), h = Math.Min(16384, (int)Math.Ceiling(th + pad * 2)); w += w & 1; h += h & 1; z = new Size(w, h);
            var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul)); b.Erase(SKColors.Transparent); using var c = new SKCanvas(b); using var p = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round }; if (s.Box >> 24 != 0) { p.Color = C(s.Box); c.DrawRoundRect(new SKRect(pad - bp, pad - bp, pad + tw + bp, pad + th + bp), bp * 0.5f, bp * 0.5f, p); }
            int vis = s.Anim != 0 && s.Vis >= 0 ? s.Vis : -1, hide = s.Anim == 1 && vis >= 0 ? vis : int.MaxValue; void All(SKPaint q, float d, int from, int to) { for (int i = 0; i < ls.Count; i++) { var (l, at) = ls[i]; float x = pad + (s.Align == 0 ? 0 : s.Align == 2 ? tw - l.W : (tw - l.W) / 2); Put(c, f, l, x + d, pad + i * lh + bl + d, px, q, from == int.MinValue ? int.MinValue : from - at, to == int.MaxValue ? to : to - at); } }
            if (sd > 0) { p.Color = C(s.Shadow); if (ow > 0) { p.Style = SKPaintStyle.StrokeAndFill; p.StrokeWidth = ow * 2; } All(p, sd, int.MinValue, hide); } if (ow > 0) { p.Color = C(s.Outline); p.Style = SKPaintStyle.StrokeAndFill; p.StrokeWidth = ow * 2; All(p, 0, int.MinValue, hide); } p.Style = SKPaintStyle.Fill; if (s.Anim == 2 && vis > 0) { p.Color = C(s.Color2); All(p, 0, int.MinValue, vis); p.Color = C(s.Color); All(p, 0, vis, int.MaxValue); } else { p.Color = C(s.Color); All(p, 0, int.MinValue, hide); } c.Flush(); return b;
        }
        sealed class Bit { public Ln T; public float X, Y, W, H, P; public int Line, C0; public bool First; public string Z; } struct Row { public float W, H, Y; }
        static SKBitmap Fancy(Style s, int W, int H, bool measure, string tx, Txt.Face f, float mh, float mb, float px, float mw, float ow, float sd, float bp, out Size z)
        {
            float bw = s.Bar != 0 ? Math.Max(1f, s.BarW / 100 * H) : 0, bg = s.Bar != 0 ? bw + px * 0.22f : 0; Ln Lay(string q, float p) => Shape(f, q, p, s.Spacing / 100 * p); var bits = new List<Bit>(); var lines = new List<Row>(); float y = 0; int at = 0; bool head = true, words = s.Anim == 3;
            while (at <= tx.Length)
            {
                int e = tx.IndexOf('\n', at); if (e < 0) e = tx.Length; string para = tx.Substring(at, e - at); if (para.Length == 0) para = " "; float p = head || s.L2 <= 0 ? px : Math.Max(3f, px * s.L2);
                foreach (var (q0, o) in Wrap(f, para, p, s.Spacing / 100 * p, mw))
                {
                    string q = q0.Length == 0 ? " " : q0; var one = Lay(q, p); float m = mh * p, lh = m * (s.LineH > 0 ? s.LineH / 1.2f : 1); int li = lines.Count; if (!words) bits.Add(new Bit { T = one, X = 0, Y = y + (lh - m) / 2, W = one.W, H = m, Line = li, First = head, Z = q, C0 = at + o, P = p }); else for (int a = 0; a < q.Length;) { while (a < q.Length && q[a] == ' ') a++; int b2 = a; while (b2 < q.Length && q[b2] != ' ') b2++; if (b2 == a) break; float hx = one.G.Where(g => g.At >= a).Select(g => g.X).DefaultIfEmpty(0).First(); var w1 = Lay(q.Substring(a, b2 - a), p); bits.Add(new Bit { T = w1, X = hx, Y = y + (lh - m) / 2, W = w1.W, H = m, Line = li, First = head, Z = q.Substring(a, b2 - a), P = p }); a = b2; }
                    lines.Add(new Row { W = one.W, H = lh, Y = y }); y += lh;
                }
                if (head && s.L2 > 0 && s.Bar == 2) y += bg * 1.6f; head = false; at = e + 1;
            }
            float tw = lines.Max(l => l.W), th = y, under = 0; bool mid = s.Bar == 2 && s.L2 > 0 && lines.Count > 1; if (s.Bar == 2 && !mid) th += bg; float left = s.Bar == 1 ? bg + px * 0.12f : 0, pad = (float)Math.Ceiling(Math.Max(Math.Max(ow * 1.5f, bp), 2f) + sd + px * 0.12f), cw = tw + left; int w = Math.Min(16384, (int)Math.Ceiling(cw + pad * 2)), h = Math.Min(16384, (int)Math.Ceiling(th + pad * 2)); if (s.Band && bp > 0) w = Math.Min(16384, Math.Max(w, W * 2)); w += w & 1; h += h & 1; float x0 = (w - cw) / 2 + left, y0 = pad; z = new Size(w, h); if (measure) return null;
            if (mid) { foreach (var b in bits) if (b.First) under = Math.Max(under, lines[b.Line].Y + lines[b.Line].H); under += bg * 0.3f; } else under = y + bg * 0.35f; float g_ = s.Prog < 0 ? 1 : s.Prog; float Ease(float v) { v = 1 - Math.Clamp(v, 0, 1); return 1 - v * v * v; } bool open = s.Anim == 5; float deco = s.Prog < 0 ? 1 : Ease(g_ / (open ? 0.5f : 0.6f)), tg = !open || s.Prog < 0 ? g_ : Math.Max(0f, (g_ - 0.3f) / 0.7f); int N = Math.Max(1, words ? bits.Count : lines.Count); float lap = words ? Math.Min(0.5f, 2.2f / N) : 0.45f;
            var bm = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul)); bm.Erase(SKColors.Transparent); using var c = new SKCanvas(bm); using var pt = new SKPaint { IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
            if (s.Box >> 24 != 0) { float bx0 = s.Band ? 0 : x0 - left - bp, bx1 = s.Band ? w : x0 + tw + bp, k = open ? deco : 1, wd = (bx1 - bx0) * k, sx = s.Align == 0 ? bx0 : s.Align == 2 ? bx1 - wd : (bx0 + bx1 - wd) / 2, r = s.BoxR < 0 ? bp * 0.5f : Math.Min((th + bp * 2) / 2, Math.Min(wd / 2, (th + bp * 2) / 2 * s.BoxR)), al = open || s.Anim < 3 || s.Prog < 0 ? 1 : Ease(g_ * 3); if (wd > 0.5f) { pt.Color = C(s.Box, al); var rr = new SKRect(sx, y0 - bp, sx + wd, y0 + th + bp); if (s.Band) c.DrawRect(rr, pt); else c.DrawRoundRect(rr, r, r, pt); } }
            if (s.Bar == 1) { float q = th * deco; pt.Color = C(s.BarC); c.DrawRoundRect(new SKRect(x0 - left, y0 + (th - q) / 2, x0 - left + bw, y0 + (th + q) / 2), bw * 0.3f, bw * 0.3f, pt); } if (s.Bar == 2) { float q = tw * deco, l = s.Align == 0 ? x0 : s.Align == 2 ? x0 + tw - q : x0 + (tw - q) / 2; pt.Color = C(s.BarC); c.DrawRoundRect(new SKRect(l, y0 + under, l + q, y0 + under + bw), bw * 0.3f, bw * 0.3f, pt); }
            for (int i = 0; i < bits.Count; i++)
            {
                var q = bits[i]; var l = lines[q.Line]; int hi = 0, stop = int.MaxValue; if (s.Anim is 1 or 2 && s.Vis >= 0) { int v = s.Vis - q.C0; if (s.Anim == 1) { if (v <= 0) continue; if (v < q.Z.Length) stop = v; } else if (v > 0) hi = v; } int n = words ? i : q.Line; float p = s.Anim < 3 || s.Prog < 0 ? 1 : Ease(tg * (1 + (N - 1) * lap) - n * lap); if (p <= 0) continue; float ox = x0 + (s.Align == 0 ? 0 : s.Align == 2 ? tw - l.W : (tw - l.W) / 2) + q.X, oy = y0 + q.Y + mb * q.P, al = words ? p : Math.Min(1f, p * 1.5f), dy = (1 - p) * (words ? l.H * 0.45f : l.H * 1.02f), m = ow + 1; bool clip = !words && p < 1;
                if (clip) { c.Save(); c.ClipRect(new SKRect(0, y0 + l.Y - m, w, y0 + l.Y + l.H + m + sd)); } void Out(uint col, float wd, float d) { pt.Color = C(col, al); if (wd > 0) { pt.Style = SKPaintStyle.StrokeAndFill; pt.StrokeWidth = wd; } Put(c, f, q.T, ox + d, oy + dy + d, q.P, pt, int.MinValue, stop); pt.Style = SKPaintStyle.Fill; } if (sd > 0) Out(s.Shadow, ow * 2, sd); if (ow > 0) Out(s.Outline, ow * 2, 0); uint main = q.First || s.L2 <= 0 ? s.Color : s.Color3; if (hi > 0) { pt.Color = C(s.Color2, 1); Put(c, f, q.T, ox, oy + dy, q.P, pt, int.MinValue, hi); pt.Color = C(main, al); Put(c, f, q.T, ox, oy + dy, q.P, pt, hi, stop); } else { pt.Color = C(main, al); Put(c, f, q.T, ox, oy + dy, q.P, pt, int.MinValue, stop); } if (clip) c.Restore();
            }
            c.Flush(); return bm;
        }
    }
}
