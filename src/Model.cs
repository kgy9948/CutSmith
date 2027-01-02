// 프로젝트 모델 (.enow). 세 판이 같은 파일을 쓴다. 시간은 모두 틱(1초 = 705,600,000).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NowKit;

namespace EditNow
{
    public struct Kf { public long T; public double V; public int Ease; }
    /// <summary>값 하나 또는 키프레임</summary>
    public sealed class P
    {
        public double V; public List<Kf> K;
        public P(double v) { V = v; }
        public bool Animated => K != null && K.Count > 0;
        public double At(long t)
        {
            if (!Animated) return V; if (t <= K[0].T) return K[0].V; if (t >= K[K.Count - 1].T) return K[K.Count - 1].V;
            int i = 1; while (K[i].T <= t) i++; var a = K[i - 1]; var b = K[i]; double u = (t - a.T) / (double)Math.Max(1, b.T - a.T);
            switch (a.Ease) { case 1: u = u * u * (3 - 2 * u); break; case 2: u = 0; break; case 3: u *= u; break; case 4: u = 1 - (1 - u) * (1 - u); break; }
            return a.V + (b.V - a.V) * u;
        }
        /// <summary>키프레임이 있으면 그 자리에 키프레임을, 없으면 값 자체를 바꾼다</summary>
        public void Set(long t, double v, long tol)
        {
            if (!Animated) { V = v; return; }
            int i = K.FindIndex(k => Math.Abs(k.T - t) <= tol); if (i >= 0) { var k = K[i]; k.V = v; K[i] = k; } else { int ease = 1; K.Add(new Kf { T = t, V = v, Ease = ease }); K.Sort((a, b) => a.T.CompareTo(b.T)); }
        }
        public P Copy() => new P(V) { K = K == null ? null : new List<Kf>(K) };
        /// <summary>앞을 잘라 냈을 때 키프레임을 당긴다</summary>
        public void Shift(long d) { if (K != null) for (int i = 0; i < K.Count; i++) { var k = K[i]; k.T += d; K[i] = k; } }
        public void Write(StringBuilder s, string key, double def)
        {
            if (!Animated) { if (V != def) J.Num(s, key, V); return; }
            J.Key(s, key); s.Append('['); for (int i = 0; i < K.Count; i++) { if (i > 0) s.Append(','); s.Append('[').Append(K[i].T).Append(',').Append(K[i].V.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(K[i].Ease).Append(']'); } s.Append(']');
        }
        public static P Read(object o, string key, double def)
        {
            var v = MiniJson.Get(o, key); if (v is double d) return new P(d); var p = new P(def);
            if (v is List<object> l && l.Count > 0) { p.K = l.OfType<List<object>>().Where(x => x.Count >= 2).Select(x => new Kf { T = (long)(double)x[0], V = (double)x[1], Ease = x.Count > 2 ? (int)(double)x[2] : 0 }).ToList(); if (p.K.Count > 0) p.V = p.K[0].V; }
            return p;
        }
    }
    /// <summary>작은 JSON 쓰기 도우미 (기본값은 적지 않아 큰 프로젝트도 가볍다)</summary>
    static class J
    {
        public static void Key(StringBuilder s, string k) { char c = s[s.Length - 1]; if (c != '{' && c != '[') s.Append(','); s.Append('"').Append(k).Append("\":"); }
        public static void Num(StringBuilder s, string k, double v) { Key(s, k); s.Append(v.ToString("R", CultureInfo.InvariantCulture)); }
        public static void Int(StringBuilder s, string k, long v, long def = 0) { if (v == def) return; Key(s, k); s.Append(v); }
        public static void Bool(StringBuilder s, string k, bool v, bool def = false) { if (v == def) return; Key(s, k); s.Append(v ? "true" : "false"); }
        public static void Str(StringBuilder s, string k, string v, string def = "") { if ((v ?? "") == def) return; Key(s, k); Quote(s, v); }
        public static void Quote(StringBuilder s, string v) { s.Append('"'); foreach (char c in v ?? "") { if (c == '"' || c == '\\') s.Append('\\').Append(c); else if (c == '\n') s.Append("\\n"); else if (c == '\r') { } else if (c < 32) s.Append("\\u").Append(((int)c).ToString("x4")); else s.Append(c); } s.Append('"'); }
        public static void Next(StringBuilder s) { char c = s[s.Length - 1]; if (c == '}' || c == ']') s.Append(','); }
    }

    public sealed class Media
    {
        public int Id; public string Path = "", Kind = "video"; public long Dur; public int W, H, Fn = 30, Fd = 1, Audio, Bits = 8, Rot; public bool Video, Hdr, Vfr; public string VCodec = "", Pix = "", ACodec = "", Format = "", Bin = "", Sig = ""; public bool Star; public double Kbps; public int Of; public string OfPath = ""; public double[] Cv; public Still Still;   // Still: 타임라인에서 담은 장면이면 어디서 왔는지
        public string Name => Names.FileOf(Path);
        public bool Missing => !File.Exists(Path);
        public string Info() => Video ? (Kind == "image" ? W + "×" + H : W + "×" + H + " · " + (Fn / (double)Fd).ToString("0.##") + "fps · " + VCodec.ToUpperInvariant() + (Bits > 8 ? " " + Bits + "bit" : "") + (Hdr ? " HDR" : "")) : ACodec.ToUpperInvariant();
        public string Channels = "";
        public string SoundInfo => (Audio > 1 ? I18n.F("{0}개 줄기", Audio) : "") + (Channels == "" ? "" : (Audio > 1 ? " · " : "") + Channels + " ch");
        public string StreamLabel(int i)
        {
            var n = Channels.Split('+');
            return I18n.F("소리 줄기 {0}", i + 1) + (i < n.Length && n[i] != "" ? " · " + n[i] + " ch" : "");
        }
        public static Media Probe(string path)
        {
            var o = En.Probe(path); if (o == null) return null; var m = new Media { Path = path, Dur = (long)MiniJson.Num(o, 0, "dur"), Format = MiniJson.Str(o, "format") ?? "", Kbps = MiniJson.Num(o, 0, "kbps") };
            var v = MiniJson.Get(o, "video"); var a = MiniJson.Arr(MiniJson.Get(o, "audio")); m.Audio = a?.Count ?? 0; if (m.Audio > 0) m.Channels = string.Join("+", a.Select(x => (int)MiniJson.Num(x, 0, "ch")).Select(n => n > 0 ? n.ToString() : "?"));
            if (m.Audio > 0) m.ACodec = MiniJson.Str(a[0], "codec") ?? "";
            if (v != null)
            {
                m.Video = true; int w = (int)MiniJson.Num(v, 0, "w"), h = (int)MiniJson.Num(v, 0, "h"); m.Rot = (int)MiniJson.Num(v, 0, "rot"); double par = MiniJson.Num(v, 1, "par"); w = (int)Math.Round(w * par); if (m.Rot % 180 != 0) { int x = w; w = h; h = x; } m.W = w; m.H = h;
                m.Fn = Math.Max(1, (int)MiniJson.Num(v, 30, "fn")); m.Fd = Math.Max(1, (int)MiniJson.Num(v, 1, "fd")); m.VCodec = MiniJson.Str(v, "codec") ?? ""; m.Pix = MiniJson.Str(v, "pix") ?? ""; m.Bits = (int)MiniJson.Num(v, 8, "bits"); m.Hdr = MiniJson.Bool(v, false, "hdr"); m.Vfr = MiniJson.Bool(v, false, "vfr"); if (m.Vfr) { double av = MiniJson.Num(v, 0, "avgFps"); double rf = m.Fn / (double)m.Fd; if (av > 5 && !(rf <= 125 && rf >= av * .98 && new[] { 23.976, 24, 25, 29.97, 30, 48, 50, 59.94, 60, 90, 120 }.Any(z => Math.Abs(rf / z - 1) < .0005))) { int[] std = { 24, 25, 30, 48, 50, 60, 90, 120, 240 }; m.Fn = std.OrderBy(z => Math.Abs(Math.Log(z / av))).First(); m.Fd = 1; } }
            }
            m.Kind = MiniJson.Bool(o, false, "image") ? "image" : m.Video ? "video" : m.Audio > 0 ? "audio" : null; if (m.Kind == null) return null; if (m.Kind == "image") { m.Dur = 0; m.Audio = 0; } else if (m.Dur <= 0) return null; return m;
        }
        public void Write(StringBuilder s, bool view = false) { s.Append('{'); J.Int(s, "id", Id, -1); J.Str(s, "path", Path); J.Str(s, "bin", Bin); J.Bool(s, "star", Star); J.Str(s, "sig", view && MediaSig.Known(Path) != "" ? MediaSig.Known(Path) : Sig); J.Str(s, "kind", Kind, "video"); J.Int(s, "dur", Dur); J.Int(s, "w", W); J.Int(s, "h", H); J.Int(s, "fn", Fn, 30); J.Int(s, "fd", Fd, 1); J.Int(s, "audio", Audio); J.Int(s, "bits", Bits, 8); J.Int(s, "rot", Rot); J.Bool(s, "video", Video); J.Bool(s, "hdr", Hdr); J.Bool(s, "vfr", Vfr); J.Str(s, "vc", VCodec); J.Str(s, "pix", Pix); J.Str(s, "ac", ACodec); J.Str(s, "channels", Channels); J.Str(s, "fmt", Format); if (Kbps > 0) J.Num(s, "kbps", Math.Round(Kbps)); if (Cv != null) { J.Int(s, "of", Of); J.Str(s, "ofp", OfPath); J.Key(s, "cv"); s.Append('[').Append(string.Join(",", Cv.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))).Append(']'); } if (Still != null) { J.Key(s, "still"); Still.Write(s); } s.Append('}'); }
        public static Media Read(object o) => new Media { Bin = MiniJson.Str(o, "bin") ?? "", Star = MiniJson.Bool(o, false, "star"), Sig = MiniJson.Str(o, "sig") ?? "", Id = (int)MiniJson.Num(o, 0, "id"), Path = MiniJson.Str(o, "path") ?? "", Kind = MiniJson.Str(o, "kind") ?? "video", Dur = (long)MiniJson.Num(o, 0, "dur"), W = (int)MiniJson.Num(o, 0, "w"), H = (int)MiniJson.Num(o, 0, "h"), Fn = (int)MiniJson.Num(o, 30, "fn"), Fd = (int)MiniJson.Num(o, 1, "fd"), Audio = (int)MiniJson.Num(o, 0, "audio"), Bits = (int)MiniJson.Num(o, 8, "bits"), Rot = (int)MiniJson.Num(o, 0, "rot"), Video = MiniJson.Bool(o, false, "video"), Hdr = MiniJson.Bool(o, false, "hdr"), Vfr = MiniJson.Bool(o, false, "vfr"), VCodec = MiniJson.Str(o, "vc") ?? "", Pix = MiniJson.Str(o, "pix") ?? "", Channels = MiniJson.Str(o, "channels") ?? "", ACodec = MiniJson.Str(o, "ac") ?? "", Format = MiniJson.Str(o, "fmt") ?? "", Kbps = MiniJson.Num(o, 0, "kbps"), Still = Still.Read(MiniJson.Get(o, "still")), Of = (int)MiniJson.Num(o, 0, "of"), OfPath = MiniJson.Str(o, "ofp") ?? "", Cv = MiniJson.Arr(MiniJson.Get(o, "cv")) is List<object> cv && (cv.Count == 2 || cv.Count == 6) && cv.All(v => v is double) && (double)cv[0] > 0 ? cv.Select(v => (double)v).ToArray() : null };
    }

    public sealed class FxI
    {
        public string Id; public bool On = true; public Dictionary<string, P> Par = new Dictionary<string, P>(); public string File;
        public FxI Copy() { var f = new FxI { Id = Id, On = On, File = File }; foreach (var k in Par) f.Par[k.Key] = k.Value.Copy(); return f; }
        public void Write(StringBuilder s) { s.Append('{'); J.Str(s, "id", Id); J.Bool(s, "on", On, true); J.Key(s, "p"); s.Append('{'); foreach (var k in Par) k.Value.Write(s, k.Key, double.NaN); J.Str(s, "file", File); s.Append("}}"); }
        public static FxI Read(object o) { var f = new FxI { Id = MiniJson.Str(o, "id") ?? "", On = MiniJson.Bool(o, true, "on") }; var p = MiniJson.Obj(MiniJson.Get(o, "p")); if (p != null) foreach (var k in p) if (k.Value is string x) f.File = x; else f.Par[k.Key] = P.Read(p, k.Key, 0); return f; }
    }
    public sealed class TextS
    {
        public string Text = "", Font = "맑은 고딕"; public double Size = 6, OutlineW = 0.4, ShadowD = 0, Spacing = 0, LineH = 1.2, BoxPad = 1, MaxW = 90; public uint Color = 0xFFFFFFFF, Outline = 0xFF000000, Box = 0, Shadow = 0; public bool Bold, Italic; public int Align = 1, VAlign = 1, Anim; public double AnimT; public uint Color2 = 0xFFFFD84A; public List<double[]> WT; public double L2, BarW = .7, BoxR = -1, AnimO; public uint Color3 = 0xFFFFFFFF, BarC = 0xFFFFFFFF; public int Bar; public bool Band, Hold;   // L2: 둘째 줄부터의 크기 (첫 줄의 몇 배, 0 = 같음) · Bar: 1 왼쪽 세로줄, 2 밑줄 · Band: 상자를 화면 폭 끝까지 · Hold: 자리가 글의 왼쪽(오른쪽) 끝 · AnimO: 사라지는 데 걸리는 초 · WT: 낱말마다 {그 낱말까지의 글자 수, 시작 초} (노래방)
       
        public TextS Copy() { var t = (TextS)MemberwiseClone(); t.WT = WT?.Select(x => (double[])x.Clone()).ToList(); return t; }
        public bool Fancy => L2 > 0 || Bar > 0 || Band || BoxR >= 0 || Anim >= 3 || Hold;
        public bool Timed => WT != null && WT.Count > 0 && WT[WT.Count - 1][0] == Text.Length;
        public void Write(StringBuilder s) { s.Append('{'); J.Str(s, "text", Text); J.Str(s, "font", Font, "\0"); J.Num(s, "size", Size); J.Num(s, "outlineW", OutlineW); J.Num(s, "shadowD", ShadowD); J.Num(s, "spacing", Spacing); J.Num(s, "lineH", LineH); J.Num(s, "boxPad", BoxPad); J.Num(s, "maxW", MaxW); J.Int(s, "color", Color, -1); J.Int(s, "outline", Outline, -1); J.Int(s, "box", Box, -1); J.Int(s, "shadow", Shadow, -1); J.Bool(s, "bold", Bold); J.Bool(s, "italic", Italic); J.Int(s, "align", Align, -1); J.Int(s, "valign", VAlign, -1); if (Anim != 0) { J.Int(s, "anim", Anim); if (AnimT > 0) J.Num(s, "animT", AnimT); J.Int(s, "color2", Color2, -1); if (AnimO > 0) J.Num(s, "animO", AnimO); } if (L2 > 0) { J.Num(s, "l2", L2); J.Int(s, "color3", Color3, -1); } if (Bar > 0) { J.Int(s, "bar", Bar); J.Int(s, "barC", BarC, -1); J.Num(s, "barW", BarW); } if (BoxR >= 0) J.Num(s, "boxR", BoxR); J.Bool(s, "band", Band); J.Bool(s, "hold", Hold); if (Timed) { J.Key(s, "wt"); s.Append('['); foreach (var w in WT) { J.Next(s); s.Append('[').Append((int)w[0]).Append(',').Append(Math.Round(w[1], 3).ToString("R", CultureInfo.InvariantCulture)).Append(']'); } s.Append(']'); } s.Append('}'); }
        public static TextS Read(object o) { double N(string k, double d) => MiniJson.Num(o, d, k); return new TextS { Text = MiniJson.Str(o, "text") ?? "", Font = MiniJson.Str(o, "font") ?? "맑은 고딕", Size = N("size", 6), OutlineW = N("outlineW", .4), ShadowD = N("shadowD", 0), Spacing = N("spacing", 0), LineH = N("lineH", 1.2), BoxPad = N("boxPad", 1), MaxW = N("maxW", 90), Color = (uint)N("color", 0xFFFFFFFF), Outline = (uint)N("outline", 0xFF000000), Box = (uint)N("box", 0), Shadow = (uint)N("shadow", 0), Bold = MiniJson.Bool(o, false, "bold"), Italic = MiniJson.Bool(o, false, "italic"), Align = (int)N("align", 1), VAlign = (int)N("valign", 1), Anim = (int)N("anim", 0), AnimT = N("animT", 0), Color2 = (uint)N("color2", 0xFFFFD84A), AnimO = N("animO", 0), L2 = N("l2", 0), Color3 = (uint)N("color3", N("color", 0xFFFFFFFF)), Bar = (int)N("bar", 0), BarC = (uint)N("barC", 0xFFFFFFFF), BarW = N("barW", .7), BoxR = N("boxR", -1), Band = MiniJson.Bool(o, false, "band"), Hold = MiniJson.Bool(o, false, "hold"), WT = MiniJson.Arr(MiniJson.Get(o, "wt"))?.Select(x => MiniJson.Arr(x).Select(y => (double)y).ToArray()).ToList() }; }
    }
    public sealed class MaskS
    {
        public int Type; public bool Inv; public P X = new P(0), Y = new P(0), W = new P(50), H = new P(50), Rot = new P(0), Feather = new P(5), Round = new P(0); public double[] Pts; public bool Smooth;   // Pts: 펜으로 찍은 점 (화면 0~1 의 x, y 를 차례로)
        public MaskS Copy() => new MaskS { Type = Type, Inv = Inv, X = X.Copy(), Y = Y.Copy(), W = W.Copy(), H = H.Copy(), Rot = Rot.Copy(), Feather = Feather.Copy(), Round = Round.Copy(), Pts = (double[])Pts?.Clone(), Smooth = Smooth };
        public IEnumerable<P> All => new[] { X, Y, W, H, Rot, Feather, Round };
        public void Write(StringBuilder s, bool eng = false) { s.Append('{'); J.Int(s, "type", Type, -1); J.Bool(s, "inv", Inv); X.Write(s, "x", 0); Y.Write(s, "y", 0); W.Write(s, "w", 50); H.Write(s, "h", 50); Rot.Write(s, "rot", 0); Feather.Write(s, "feather", 5); Round.Write(s, "round", 0); if (Type == 4 && Pts != null) { J.Bool(s, "smooth", Smooth); J.Key(s, "pts"); s.Append('[').Append(string.Join(",", (eng ? Curve() : Pts).Select(v => Math.Round(v, 5).ToString("R", CultureInfo.InvariantCulture)))).Append(']'); } s.Append('}'); }
        /// <summary>부드럽게를 켜면 점 사이를 곡선(Catmull-Rom)으로 채운다. 엔진은 64점까지 받는다</summary>
        public double[] Curve() { int n = Pts.Length / 2; if (!Smooth || n < 3) return Pts.Take(128).ToArray(); int k = Math.Max(1, 64 / n); var r = new List<double>(); for (int i = 0; i < n; i++) for (int j = 0; j < k; j++) { double t = j / (double)k; for (int d = 0; d < 2; d++) { double A = Pts[(i + n - 1) % n * 2 + d], B = Pts[i * 2 + d], C = Pts[(i + 1) % n * 2 + d], D = Pts[(i + 2) % n * 2 + d]; r.Add(B + .5 * t * (C - A + t * (2 * A - 5 * B + 4 * C - D + t * (3 * (B - C) + D - A)))); } } return r.Take(128).ToArray(); }
        public static MaskS Read(object o) => new MaskS { Type = (int)MiniJson.Num(o, 0, "type"), Inv = MiniJson.Bool(o, false, "inv"), X = P.Read(o, "x", 0), Y = P.Read(o, "y", 0), W = P.Read(o, "w", 50), H = P.Read(o, "h", 50), Rot = P.Read(o, "rot", 0), Feather = P.Read(o, "feather", 5), Round = P.Read(o, "round", 0), Smooth = MiniJson.Bool(o, false, "smooth"), Pts = MiniJson.Arr(MiniJson.Get(o, "pts"))?.Select(x => (double)x).ToArray() };
    }

    public sealed class Clip
    {
        public long Id; public string Type = "video", Name = ""; public int Media = -1; public long Start, Dur, In, SrcKeep;   // SrcKeep: 빠르기를 거듭 바꿔도 원본 길이가 줄지 않게 기억 (저장하지 않음), Vr: 가변 프레임으로 내보낼 때 이 클립의 프레임 속도 (0 = 정하지 않음)
         public double Speed = 1, Vr; public bool Rev, Mute, Pitch = true; public int AStream = -1;
        public P Opacity = new P(1), X = new P(0), Y = new P(0), Scale = new P(1), SX = new P(1), SY = new P(1), Rot = new P(0), Vol = new P(1), Pan = new P(0); public double[] Crop = new double[4]; public int Fit, Blend, Group, Matte, TInEase, TOutEase, Fm;   // Fm: 프로젝트와 다른 프레임을 어떻게 다루기로 했는지 (0 안 정함 · 1 가까운 장면 · 2 섞기 · 3 보간 · 4 하나씩 · 16 그대로 두기)
        public int Seq, Angle = -1, AAngle = -1;   // Seq: 안에 든 타임라인 번호, Angle: 멀티캠에서 보여 줄 카메라, AAngle: 들려줄 카메라
        public int[] Baked; public long BakedIn; public double BakedSpeed = 1; public bool BakedRev;   // 미리 렌더링한 묶음: 원래 타임라인 번호 · 카메라
        public List<Take> Takes;   // 대체 테이크 (지금 것은 Media · In)
        public bool FlipH, FlipV; public long AIn, AOut, VIn, VOut;
        public string TIn = "", TOut = ""; public long TInDur, TOutDur; public List<FxI> Fx = new List<FxI>(), AFx = new List<FxI>(); public uint Color = 0xFF000000; public TextS Text; public MaskS Mask; public int Tint; public string Note = ""; public int MIn, MOut; public long MInD, MOutD;   // Note: 나만 보는 메모, MIn · MOut: 나타나고 사라지는 움직임
        public long End => Start + Dur;
        public long SrcLen => (long)Math.Round(Dur * Speed);
        public bool Timed => Type == "video" || Type == "audio" || Type == "seq";    // 원본 길이에 묶이는 종류
        public bool Visual => Type != "audio"; public bool Stretched => SX.Animated || SY.Animated || SX.V != 1 || SY.V != 1;   // 가로와 세로를 따로 늘렸는지
        /// <summary>클립 안에서 흐르는 시간에 매인 값들 (자르면 같이 당긴다)</summary>
        public IEnumerable<P> Params { get { yield return Opacity; yield return X; yield return Y; yield return Scale; yield return SX; yield return SY; yield return Rot; yield return Vol; yield return Pan; foreach (var f in Fx) foreach (var p in f.Par.Values) yield return p; if (Mask != null) foreach (var p in Mask.All) yield return p; } }
        public Clip Copy(long id)
        {
            var c = (Clip)MemberwiseClone(); c.Id = id; c.Opacity = Opacity.Copy(); c.X = X.Copy(); c.Y = Y.Copy(); c.Scale = Scale.Copy(); c.SX = SX.Copy(); c.SY = SY.Copy(); c.Rot = Rot.Copy(); c.Vol = Vol.Copy(); c.Pan = Pan.Copy(); c.Crop = (double[])Crop.Clone(); c.Fx = Fx.Select(f => f.Copy()).ToList(); c.AFx = AFx.Select(f => f.Copy()).ToList(); c.Text = Text?.Copy(); c.Mask = Mask?.Copy(); c.Takes = Takes == null ? null : new List<Take>(Takes); return c;
        }
        /// <summary>앞쪽을 d 만큼 잘라 낸다 (음수 = 늘리기). Start 는 그대로 두지 않고 함께 민다</summary>
        public void CutHead(long d) { if (Timed && !Rev) In = Math.Max(0, In + (long)Math.Round(d * Speed)); Start += d; Dur -= d; foreach (var p in Params) p.Shift(-d); if (Text?.WT != null) foreach (var w in Text.WT) w[1] -= d / (double)En.TPS; }
        public void CutTail(long d) { if (Timed && Rev) In = Math.Max(0, In + (long)Math.Round(d * Speed)); Dur -= d; }
        public void Write(StringBuilder s, Project pr, bool eng)
        {
            s.Append('{'); J.Int(s, "id", Id, -1); J.Str(s, "type", Type, "video"); J.Int(s, "start", Start); J.Int(s, "dur", Dur); J.Int(s, "in", In);
            if (eng) { var m = pr.MediaOf(this); if (m != null) { J.Str(s, "src", m.Path); if (m.Kind == "video") { string px = Cache.ProxyIfReady(m); if (px != null) J.Str(s, "proxy", px); if (m.Vfr) J.Int(s, "vo", (long)(Math.Min(pr.Frame * Speed, En.TPS * (double)m.Fd / m.Fn) / 2)); } J.Bool(s, "audio", m.Audio > 0, true); } string af = AudioFx.Chain(AFx); J.Str(s, "afx", af); }
            else { J.Str(s, "name", Name); J.Int(s, "media", Media, -1); J.Int(s, "tint", Tint); J.Str(s, "note", Note); J.Int(s, "grp", Group); J.Int(s, "fm", Fm); if (Vr > 0) J.Num(s, "vr", Vr); if (Baked != null) { J.Key(s, "baked"); s.Append('[').Append(string.Join(",", Baked)).Append(',').Append(BakedIn).Append(',').Append(BakedSpeed.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(BakedRev ? 1 : 0).Append(']'); } if (Takes != null && Takes.Count > 0) { J.Key(s, "takes"); s.Append('['); foreach (var t in Takes) { J.Next(s); s.Append("{\"m\":").Append(t.Media).Append(",\"in\":").Append(t.In).Append('}'); } s.Append(']'); } if (AFx.Count > 0) { J.Key(s, "afxl"); s.Append('['); foreach (var f in AFx) { J.Next(s); f.Write(s); } s.Append(']'); } }
            if (Type == "seq") { J.Int(s, "seq", Seq, -1); J.Int(s, "angle", Angle, -1); J.Int(s, "aangle", AAngle, -1); } if (Speed != 1) J.Num(s, "speed", Speed); J.Bool(s, "rev", Rev); J.Bool(s, "mute", Mute); J.Bool(s, "pitch", Pitch, true); J.Int(s, "as", AStream, -1);
            Opacity.Write(s, "opacity", 1); X.Write(s, "x", 0); Y.Write(s, "y", 0); Scale.Write(s, "scale", 1); SX.Write(s, "sx", 1); SY.Write(s, "sy", 1); Rot.Write(s, "rot", 0); Vol.Write(s, "vol", 1); Pan.Write(s, "pan", 0);
            if (Crop.Any(v => v != 0)) { J.Key(s, "crop"); s.Append('[').Append(string.Join(",", Crop.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))).Append(']'); }
            J.Int(s, "fit", Fit); J.Int(s, "blend", Blend); J.Int(s, "matte", Matte); J.Bool(s, "flipH", FlipH); J.Bool(s, "flipV", FlipV); J.Int(s, "aIn", AIn); J.Int(s, "aOut", AOut); J.Int(s, "vIn", VIn); J.Int(s, "vOut", VOut); void Mv(string k, int id, long d) { if (id > 0 && d > 0) { J.Key(s, k); s.Append('[').Append(id).Append(',').Append(d).Append(']'); } } Mv("mi", MIn, MInD); Mv("mo", MOut, MOutD);
            void Tr(string k, string id, long d, int e) { if (string.IsNullOrEmpty(id) || d <= 0) return; J.Key(s, k); s.Append('{'); J.Str(s, "id", id); J.Int(s, "dur", d); J.Int(s, "ease", e); s.Append('}'); } Tr("tin", TIn, TInDur, TInEase); Tr("tout", TOut, TOutDur, TOutEase);
            if (Fx.Count > 0) { J.Key(s, "fx"); s.Append('['); foreach (var f in Fx) { J.Next(s); f.Write(s); } s.Append(']'); }
            if (Type == "color") J.Int(s, "color", Color, -1); if (Text != null) { J.Key(s, "text"); Text.Write(s); } if (Mask != null && Mask.Type > 0) { J.Key(s, "mask"); Mask.Write(s, eng); } s.Append('}');
        }
        public static Clip Read(object o)
        {
            double N(string k, double d = 0) => MiniJson.Num(o, d, k); bool B(string k, bool d = false) => MiniJson.Bool(o, d, k); string S(string k) => MiniJson.Str(o, k);
            var c = new Clip { Id = (long)N("id"), Type = S("type") ?? "video", Name = S("name") ?? "", Media = (int)N("media", -1), Start = (long)N("start"), Dur = (long)N("dur"), In = (long)N("in"), Speed = N("speed", 1), Rev = B("rev"), Mute = B("mute"), Pitch = B("pitch", true), AStream = (int)N("as", -1), Tint = (int)N("tint"), Group = (int)N("grp"), Opacity = P.Read(o, "opacity", 1), X = P.Read(o, "x", 0), Y = P.Read(o, "y", 0), Scale = P.Read(o, "scale", 1), SX = P.Read(o, "sx", 1), SY = P.Read(o, "sy", 1), Rot = P.Read(o, "rot", 0), Vol = P.Read(o, "vol", 1), Pan = P.Read(o, "pan", 0), Fit = (int)N("fit"), Blend = (int)N("blend"), Matte = (int)N("matte"), FlipH = B("flipH"), FlipV = B("flipV"), AIn = (long)N("aIn"), AOut = (long)N("aOut"), VIn = (long)N("vIn"), VOut = (long)N("vOut"), Color = (uint)N("color", 0xFF000000) };
            void Mv(string k, out int id, out long d) { var a = MiniJson.Arr(MiniJson.Get(o, k)); bool ok = a != null && a.Count == 2; id = ok ? (int)(double)a[0] : 0; d = ok ? (long)(double)a[1] : 0; } Mv("mi", out c.MIn, out c.MInD); Mv("mo", out c.MOut, out c.MOutD); c.Note = S("note") ?? "";
            c.Fm = (int)N("fm"); c.Vr = N("vr"); if (!(c.Vr >= 1 && c.Vr <= 240)) c.Vr = 0; c.Seq = (int)N("seq"); c.Angle = (int)N("angle", -1); c.AAngle = (int)N("aangle", -1); var tk = MiniJson.Arr(MiniJson.Get(o, "takes")); if (tk != null) c.Takes = tk.Select(q => new Take { Media = (int)MiniJson.Num(q, -1, "m"), In = (long)MiniJson.Num(q, 0, "in") }).ToList();
            var bk = MiniJson.Arr(MiniJson.Get(o, "baked")); if (bk != null && bk.Count == 6) { c.Baked = bk.Take(3).Select(x => (int)(double)x).ToArray(); c.BakedIn = (long)(double)bk[3]; c.BakedSpeed = (double)bk[4]; c.BakedRev = (double)bk[5] != 0; } var cr = MiniJson.Arr(MiniJson.Get(o, "crop")); if (cr != null) for (int i = 0; i < 4 && i < cr.Count; i++) c.Crop[i] = (double)cr[i];
            c.TIn = MiniJson.Str(o, "tin", "id") ?? ""; c.TInDur = (long)MiniJson.Num(o, 0, "tin", "dur"); c.TOut = MiniJson.Str(o, "tout", "id") ?? ""; c.TOutDur = (long)MiniJson.Num(o, 0, "tout", "dur"); c.TInEase = (int)MiniJson.Num(o, 0, "tin", "ease"); c.TOutEase = (int)MiniJson.Num(o, 0, "tout", "ease");
            foreach (var f in MiniJson.Arr(MiniJson.Get(o, "fx")) ?? new List<object>()) c.Fx.Add(FxI.Read(f)); foreach (var f in MiniJson.Arr(MiniJson.Get(o, "afxl")) ?? new List<object>()) c.AFx.Add(FxI.Read(f));
            var x = MiniJson.Get(o, "text"); if (x != null) c.Text = TextS.Read(x); var m = MiniJson.Get(o, "mask"); if (m != null) c.Mask = MaskS.Read(m); return c;
        }
    }
    public sealed class Dsp { public bool On; public double Low, Mid, High, MidF = 1000, Comp, Gate; public Dsp Copy() => (Dsp)MemberwiseClone(); }
    public sealed class Track
    {
        public long Id; public bool Video = true, Mute, Hide, Lock, Solo; public string Name = ""; public P Vol = new P(1), Pan = new P(0); public Dsp Dsp = new Dsp(); public List<Clip> Clips = new List<Clip>();
        public string Role = "";   // "" 보통 · "sub" 자막
        public long End => Clips.Count == 0 ? 0 : Clips[Clips.Count - 1].End;
        public void Sort() => Clips.Sort((a, b) => a.Start.CompareTo(b.Start));
        /// <summary>[a, b) 와 겹치는 클립</summary>
        public IEnumerable<Clip> Over(long a, long b) { int i = First(a); for (; i < Clips.Count && Clips[i].Start < b; i++) if (Clips[i].End > a) yield return Clips[i]; }
        int First(long t) { int lo = 0, hi = Clips.Count; while (lo < hi) { int m = (lo + hi) / 2; if (Clips[m].End <= t) lo = m + 1; else hi = m; } return lo; }
        public Clip At(long t) { int i = First(t); return i < Clips.Count && Clips[i].Start <= t ? Clips[i] : null; }
        public Clip Prev(Clip c) { int i = Clips.IndexOf(c); return i > 0 && Clips[i - 1].End == c.Start ? Clips[i - 1] : null; }
        public void Write(StringBuilder s, Project p, bool eng, bool muted)
        {
            s.Append('{'); J.Int(s, "id", Id, -1); J.Bool(s, "video", Video, true); J.Bool(s, "mute", eng ? muted : Mute); J.Bool(s, "hide", Hide); Vol.Write(s, "vol", 1); Pan.Write(s, "pan", 0); if (!eng) { J.Bool(s, "lock", Lock); J.Bool(s, "solo", Solo); J.Str(s, "name", Name); J.Str(s, "role", Role); }
            if (Dsp.On || (!eng && (Dsp.Low != 0 || Dsp.Mid != 0 || Dsp.High != 0 || Dsp.Comp != 0 || Dsp.Gate != 0))) { J.Key(s, "dsp"); s.Append('{'); J.Key(s, "on"); s.Append(Dsp.On ? "true" : "false"); J.Num(s, "low", Dsp.Low); J.Num(s, "mid", Dsp.Mid); J.Num(s, "high", Dsp.High); J.Num(s, "midF", Dsp.MidF); J.Num(s, "comp", Dsp.Comp); J.Num(s, "gate", Dsp.Gate); s.Append('}'); }
            J.Key(s, "clips"); s.Append('['); foreach (var c in Clips) { J.Next(s); c.Write(s, p, eng); } s.Append("]}");
        }
        public static Track Read(object o)
        {
            var t = new Track { Id = (long)MiniJson.Num(o, 0, "id"), Video = MiniJson.Bool(o, true, "video"), Mute = MiniJson.Bool(o, false, "mute"), Hide = MiniJson.Bool(o, false, "hide"), Lock = MiniJson.Bool(o, false, "lock"), Solo = MiniJson.Bool(o, false, "solo"), Name = MiniJson.Str(o, "name") ?? "", Role = MiniJson.Str(o, "role") ?? "", Vol = P.Read(o, "vol", 1), Pan = P.Read(o, "pan", 0) };
            var d = MiniJson.Get(o, "dsp"); if (d != null) t.Dsp = new Dsp { On = MiniJson.Bool(d, false, "on"), Low = MiniJson.Num(d, 0, "low"), Mid = MiniJson.Num(d, 0, "mid"), High = MiniJson.Num(d, 0, "high"), MidF = MiniJson.Num(d, 1000, "midF"), Comp = MiniJson.Num(d, 0, "comp"), Gate = MiniJson.Num(d, 0, "gate") };
            foreach (var c in MiniJson.Arr(MiniJson.Get(o, "clips")) ?? new List<object>()) t.Clips.Add(Clip.Read(c)); t.Sort(); return t;
        }
    }
    public struct Take { public int Media; public long In; }
    /// <summary>타임라인 하나. 프로젝트는 여러 개를 갖고, 하나를 다른 것 안에 클립처럼 넣을 수 있다</summary>
    public sealed class Seq
    {
        public int Id, Of; public string Name = ""; public bool Multi; public long A = -1, B = -1, Now; public List<Track> Tracks = new List<Track>(); public List<Marker> Markers = new List<Marker>();   // A · B: 시작 · 끝 표시, Of: 갈라져 나온 타임라인 번호
        public long Dur { get { long d = 0; foreach (var t in Tracks) d = Math.Max(d, t.End); return d; } } public IEnumerable<Clip> Clips => Tracks.SelectMany(t => t.Clips); public Track Main => Tracks.First(t => t.Video && t.Role == ""); public List<Track> Cams => Tracks.Where(t => t.Video).ToList();
        public void Write(StringBuilder s, Project p, bool eng) { bool solo = Tracks.Any(t => t.Solo); J.Key(s, "tracks"); s.Append('['); foreach (var t in Tracks) { J.Next(s); t.Write(s, p, eng, t.Mute || (solo && !t.Solo)); } s.Append(']'); if (eng) return; J.Key(s, "markers"); s.Append('['); foreach (var m in Markers) { J.Next(s); s.Append('{'); J.Int(s, "t", m.T, -1); J.Str(s, "name", m.Name); s.Append('}'); } s.Append(']'); J.Str(s, "sname", Name); J.Bool(s, "multi", Multi); J.Int(s, "of", Of); J.Int(s, "a", A, -1); J.Int(s, "b", B, -1); }
        public static Seq Read(object o, int id) { var q = new Seq { Id = id, Name = MiniJson.Str(o, "sname") ?? "", Multi = MiniJson.Bool(o, false, "multi"), Of = (int)MiniJson.Num(o, 0, "of"), A = (long)MiniJson.Num(o, -1, "a"), B = (long)MiniJson.Num(o, -1, "b") }; foreach (var m in MiniJson.Arr(MiniJson.Get(o, "markers")) ?? new List<object>()) q.Markers.Add(new Marker { T = (long)MiniJson.Num(m, 0, "t"), Name = MiniJson.Str(m, "name") ?? "" }); foreach (var t in MiniJson.Arr(MiniJson.Get(o, "tracks")) ?? new List<object>()) q.Tracks.Add(Track.Read(t)); if (!q.Tracks.Any(t => t.Video && t.Role == "")) q.Tracks.Insert(0, new Track { Id = 0, Name = "본편" }); return q; }
    }
    public sealed class Marker { public long T; public string Name = ""; }

    public sealed class Project
    {
        public const int FileVersion = 5;   // 2: 타임라인이 여러 개 (하나뿐이면 1 로 적어 옛 판에서도 열린다)
       
        public int W = 1920, H = 1080, Fn = 30, Fd = 1; public uint Bg = 0xFF000000; public double Master = 1; public bool Limiter = true, Auto = true;   // Auto: 첫 영상에 맞춰 규격을 정함
        public List<Media> Media = new List<Media>(); public List<Seq> Seqs = new List<Seq>(); public int CurIx; public Seq Cur => Seqs[Math.Max(0, Math.Min(CurIx, Seqs.Count - 1))]; public List<Track> Tracks { get => Cur.Tracks; set => Cur.Tracks = value; } public List<Marker> Markers => Cur.Markers; public long NextId = 1; public string Folder, ExPreset = "";   // ExPreset: 이 프로젝트의 기본 내보내기 프리셋
       
        public Project() { Seqs.Add(new Seq { Id = 1 }); Tracks.Add(new Track { Id = NextId++, Name = "본편" }); }
        public Seq SeqOf(Clip c) => c.Type == "seq" ? Seqs.FirstOrDefault(q => q.Id == c.Seq) : null;
        /// <summary>원본의 길이 (영상 · 소리 파일 또는 안에 든 타임라인). 모르면 0</summary>
        public long SrcDur(Clip c) => c.Type == "seq" ? SeqOf(c)?.Dur ?? 0 : MediaOf(c)?.Dur ?? 0;
        public bool HasAudio(Clip c) => c.Type == "audio" || (c.Type == "seq" && SeqOf(c) != null) || (MediaOf(c)?.Audio ?? 0) > 0;
        /// <summary>a 안에 b 가 (여러 겹 아래라도) 들어 있는가</summary>
        public bool Contains(Seq a, int b, int depth = 0) => a != null && depth < 12 && (a.Id == b || a.Clips.Where(c => c.Type == "seq").Any(c => Contains(SeqOf(c), b, depth + 1)));
        public Track Main => Tracks.First(t => t.Video && t.Role == "");
        public long Dur { get { long d = 0; foreach (var t in Tracks) d = Math.Max(d, t.End); return d; } }
        public Media MediaOf(Clip c) => c.Media < 0 ? null : Media.FirstOrDefault(m => m.Id == c.Media);
        public long FrameT(long n) => (long)((decimal)n * En.TPS * Fd / Fn);
        public long FrameAt(long t) => (long)Math.Floor((decimal)t * Fn / ((decimal)En.TPS * Fd) + 0.0001m);
        public long Snap(long t) => FrameT((long)Math.Round((decimal)t * Fn / ((decimal)En.TPS * Fd)));
        public long Frame => FrameT(1);
        public Clip Find(long id, out Track tr) { foreach (var t in Tracks) foreach (var c in t.Clips) if (c.Id == id) { tr = t; return c; } tr = null; return null; }
        public string Tc(long t) { double f = Fn / (double)Fd; int fi = (int)Math.Round(f); long n = FrameAt(Math.Max(0, t)), s = (long)Math.Floor(Math.Max(0, t) / (double)En.TPS + 1e-6), ff = Math.Max(0, Math.Min(fi - 1, n - (long)Math.Ceiling(s * f - 1e-6))); return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}:{ff:00}"; }

        public Dictionary<long, double> RowK = new Dictionary<long, double>();   // 트랙마다 정한 높이 배율. 보는 방식이라 되돌리기에는 들어가지 않는다
        public string ToJson(bool eng = false, bool view = false)
        {
            var s = new StringBuilder(4096); s.Append('{'); if (!eng) { J.Int(s, "enow", Seqs.Any(q => q.Clips.Any(c => c.MIn > 0 || c.MOut > 0 || c.Text?.Fancy == true)) ? 5 : Seqs.Any(q => q.Clips.Any(c => c.Stretched)) ? 4 : Seqs.Any(q => q.Clips.Any(c => c.Matte > 0 || c.Baked != null || c.Mask?.Type == 4 || c.Text?.Timed == true || c.Fx.Any(f => f.Id == "shape" || f.Id == "gradient" || f.Id == "grid-bg"))) ? 3 : Seqs.Count > 1 || Seqs.Any(q => q.A >= 0 || q.B >= 0) ? 2 : 1);   // 5: 나타나고 사라지는 움직임 · 꾸민 제목, 4: 가로 · 세로 따로 늘리기, 3: 매트 · 펜 마스크 · 도형 · 낱말 노래방 · 미리 렌더링
            J.Str(s, "app", "CutSmith " + Kit.Version); J.Int(s, "next", NextId); J.Bool(s, "auto", Auto, true); J.Str(s, "expreset", ExPreset); if (view && RowK.Count > 0) { J.Key(s, "rows"); s.Append('[').Append(string.Join(",", RowK.Select(k => k.Key + "," + k.Value.ToString("0.###", CultureInfo.InvariantCulture)))).Append(']'); } }
            J.Int(s, "w", W); J.Int(s, "h", H); J.Int(s, "fn", Fn); J.Int(s, "fd", Fd); J.Int(s, "bg", Bg, -1); if (Master != 1) J.Num(s, "master", Master); J.Bool(s, "limiter", Limiter, true);
            if (!eng) { J.Key(s, "media"); s.Append('['); foreach (var m in Media) { J.Next(s); m.Write(s, view); } s.Append(']'); }
            if (eng) { Cur.Write(s, this, true); var need = new List<Seq>(); void Dig(Seq q) { foreach (var c in q.Clips) { var x = SeqOf(c); if (x != null && !need.Contains(x)) { need.Add(x); Dig(x); } } } Dig(Cur); if (need.Count > 0) { J.Key(s, "seqs"); s.Append('['); foreach (var q in need) { J.Next(s); s.Append('{'); J.Int(s, "id", q.Id, -1); q.Write(s, this, true); s.Append('}'); } s.Append(']'); } }
            else { Seqs[0].Write(s, this, false); J.Int(s, "sid", Seqs[0].Id, 1); J.Int(s, "cur", CurIx); if (Seqs.Count > 1) { J.Key(s, "seqs"); s.Append('['); foreach (var q in Seqs.Skip(1)) { J.Next(s); s.Append('{'); J.Int(s, "id", q.Id, -1); q.Write(s, this, false); s.Append('}'); } s.Append(']'); } }
            s.Append('}'); return s.ToString();
        }
        public static Project FromJson(string json)
        {
            object o = null; try { o = MiniJson.Parse(json); } catch (Exception) { throw new InvalidDataException(I18n.T("프로젝트 파일이 깨져 있어 읽을 수 없습니다.")); } if (o == null || MiniJson.Num(o, 0, "enow") < 1) throw new InvalidDataException(I18n.T("CutSmith 프로젝트 파일이 아닙니다.")); if (MiniJson.Num(o, 0, "enow") > FileVersion) throw new InvalidDataException(I18n.T("더 새로운 CutSmith 에서 만든 프로젝트입니다. 앱을 업데이트해 주세요."));
            var p = new Project { W = (int)MiniJson.Num(o, 1920, "w"), H = (int)MiniJson.Num(o, 1080, "h"), Fn = (int)MiniJson.Num(o, 30, "fn"), Fd = (int)MiniJson.Num(o, 1, "fd"), Bg = (uint)MiniJson.Num(o, 0xFF000000, "bg"), Master = MiniJson.Num(o, 1, "master"), Limiter = MiniJson.Bool(o, true, "limiter"), Auto = MiniJson.Bool(o, true, "auto"), ExPreset = MiniJson.Str(o, "expreset") ?? "" }; var rk = MiniJson.Arr(MiniJson.Get(o, "rows")); if (rk != null) for (int i = 0; i + 1 < rk.Count && i < 400; i += 2) if (rk[i] is double ka && rk[i + 1] is double kb) p.RowK[(long)ka] = Math.Max(.5, Math.Min(5, kb));
            if (p.Fn < 1 || p.Fd < 1 || p.Fn / (double)p.Fd > 1000) { p.Fn = 30; p.Fd = 1; } p.W = Math.Max(16, Math.Min(16384, p.W)); p.H = Math.Max(16, Math.Min(16384, p.H));
            foreach (var m in MiniJson.Arr(MiniJson.Get(o, "media")) ?? new List<object>()) p.Media.Add(EditNow.Media.Read(m));
            p.Seqs.Clear(); p.Seqs.Add(Seq.Read(o, (int)MiniJson.Num(o, 1, "sid"))); foreach (var q in MiniJson.Arr(MiniJson.Get(o, "seqs")) ?? new List<object>()) p.Seqs.Add(Seq.Read(q, (int)MiniJson.Num(q, 0, "id"))); p.CurIx = Math.Max(0, Math.Min(p.Seqs.Count - 1, (int)MiniJson.Num(o, 0, "cur")));
            p.NextId = Math.Max((long)MiniJson.Num(o, 1, "next"), 1 + p.Seqs.SelectMany(q => q.Tracks).SelectMany(t => t.Clips.Select(c => c.Id).Concat(new[] { t.Id })).DefaultIfEmpty(0).Max()); return p;
        }
        public void Save(string path)
        {
            // 옆에 다 쓴 뒤 바꿔치기: 저장 중에 꺼져도 원래 파일은 남는다
#if LINUX
            string real = path; try { real = File.ResolveLinkTarget(path, true)?.FullName ?? path; } catch (IOException) { } string tmp = real + ".tmp";   // 링크로 이어 둔 파일은 원본 자리에 쓰고, 디스크까지 보낸 뒤 바꿔 끼운다
            try { using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { var b = new UTF8Encoding(false).GetBytes(ToJson(false, true)); fs.Write(b, 0, b.Length); fs.Flush(true); } if (File.Exists(real)) File.SetUnixFileMode(tmp, File.GetUnixFileMode(real)); File.Move(tmp, real, true); } catch { try { File.Delete(tmp); } catch (IOException) { } throw; }
            Folder = System.IO.Path.GetDirectoryName(path);
#else
            string tmp = path + ".tmp"; File.WriteAllText(tmp, ToJson(false, true), new UTF8Encoding(false)); if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path); Folder = System.IO.Path.GetDirectoryName(path);
#endif
        }
        /// <summary>폴더째 옮겼거나 다른 시스템(Windows ↔ 리눅스, USB)에서 만든 프로젝트의 원본 찾기: 프로젝트 바로 옆 · 하위 폴더, 그다음 위 폴더들에서 원래 경로의 끝부분이 같은 것(크기까지 맞을 때만)</summary>
        static string Moved(string dir, string path, string sig)
        {
            var w = (path ?? "").Split('/', '\\'); long size = long.TryParse((sig ?? "").Split('-')[0], out long z) ? z : -1; string at = System.IO.Path.GetFullPath(string.IsNullOrEmpty(dir) ? "." : dir);
            for (int up = 0; up < 4 && !string.IsNullOrEmpty(at); up++, at = System.IO.Path.GetDirectoryName(at)) for (int k = 1; k < 5 && k < w.Length; k++) { string f = System.IO.Path.Combine(new[] { at }.Concat(w.Skip(w.Length - k)).ToArray()); try { if (File.Exists(f) && (up == 0 && k < 3 || size >= 0 && new FileInfo(f).Length == size)) return f; } catch { } }
            return null;
        }
        public static Project Load(string path)
        {
            var p = FromJson(File.ReadAllText(path)); p.Folder = System.IO.Path.GetDirectoryName(path);
            foreach (var m in p.Media.Where(m => m.Missing)) m.Path = Moved(p.Folder, m.Path, m.Sig) ?? m.Path;
            foreach (var c in p.Tracks.Concat(p.Seqs.SelectMany(q => q.Tracks)).SelectMany(t => t.Clips)) foreach (var x in c.Fx) if (!string.IsNullOrEmpty(x.File) && !File.Exists(x.File)) x.File = Moved(p.Folder, x.File, null) ?? x.File;
            return p;
        }
        /// <summary>이 프로젝트를 다루는 데 필요한 가장 낮은 판</summary>
        public Edition Needs()
        {
            var cs = Seqs.SelectMany(q => q.Clips).ToList();
            if (cs.Any(c => c.Fx.Any(f => f.Id != "color" && !Ed.IsCover(f)) || c.AFx.Count > 0 || (c.Mask?.Type ?? 0) > 0 || (c.Blend > 0 || c.Matte > 0) || c.Type == "adjust" || c.Params.Except(c.Fx.Where(Ed.IsCover).SelectMany(f => f.Par.Values)).Any(p => p.Animated && p != c.Scale && p != c.SX && p != c.SY && p != c.X && p != c.Y && p != c.Rot && p != c.Opacity)) || Seqs.Any(q => q.Tracks.Any(t => t.Dsp.On))) return Edition.Acts;
            if (Seqs.Count > 1 || cs.Any(c => c.Type == "seq") || Tracks.Count(t => t.Clips.Count > 0) > 1 || cs.Any(c => c.Type != "video" || c.FlipH || c.FlipV || c.Pan.V != 0 || c.Speed != 1 || c.Rev || c.TIn != "" || c.TOut != "" || c.Fx.Count > 0 || c.Vol.V != 1 || c.AIn + c.AOut + c.VIn + c.VOut + c.MIn + c.MOut > 0 || c.Scale.V != 1 || c.Stretched || c.Params.Any(p => p.Animated) || c.X.V != 0 || c.Y.V != 0 || c.Rot.V != 0 || c.Opacity.V != 1 || c.Crop.Any(v => v != 0))) return Edition.Edits; return Edition.Cuts;
        }
    }

    /// <summary>되돌리기: 바뀔 때마다 프로젝트 전체를 압축해 쌓는다 (클립 수천 개도 수십 KB)</summary>
    public sealed class History
    {
        sealed class Snap { public byte[] Z; public string What; }
        readonly List<Snap> _u = new List<Snap>(), _r = new List<Snap>(); byte[] _cur; long _bytes; const long Cap = 32 << 20;
        static byte[] Zip(string s) { using (var m = new MemoryStream()) { using (var g = new DeflateStream(m, CompressionLevel.Fastest, true)) { var b = Encoding.UTF8.GetBytes(s); g.Write(b, 0, b.Length); } return m.ToArray(); } }
        static string Unzip(byte[] z) { using (var g = new DeflateStream(new MemoryStream(z), CompressionMode.Decompress)) using (var r = new StreamReader(g, Encoding.UTF8)) return r.ReadToEnd(); }
        /// <summary>지금 상태를 되돌리기 단계 없이 고쳐 적는다 (파일 자리만 바뀐 때)</summary>
        public void Amend(Project p) { _cur = Zip(p.ToJson()); _mergeKey = null; }
        public void Reset(Project p) { _u.Clear(); _r.Clear(); _bytes = 0; _cur = Zip(p.ToJson()); }
        public bool CanUndo => _u.Count > 0; public bool CanRedo => _r.Count > 0; public string UndoName => CanUndo ? _u[_u.Count - 1].What : null; public string RedoName => CanRedo ? _r[_r.Count - 1].What : null; public int Count => _u.Count;
        /// <summary>단계 이름들. 가까운 것부터</summary>
        public List<string> Undos => Enumerable.Reverse(_u).Select(s => s.What).ToList(); public List<string> Redos => Enumerable.Reverse(_r).Select(s => s.What).ToList();
        /// <summary>d 단계만큼 옮긴다. what: 옮긴 뒤 마지막으로 한 일 (처음이면 null)</summary>
        public Project Go(int d, out string what) { what = null; bool any = false; for (; d < 0 && _u.Count > 0; d++) { var s = _u[_u.Count - 1]; _u.RemoveAt(_u.Count - 1); _bytes -= s.Z.Length; _r.Add(new Snap { Z = _cur, What = s.What }); _cur = s.Z; any = true; } for (; d > 0 && _r.Count > 0; d--) { var s = _r[_r.Count - 1]; _r.RemoveAt(_r.Count - 1); _u.Add(new Snap { Z = _cur, What = s.What }); _bytes += _cur.Length; _cur = s.Z; any = true; } what = UndoName; _mergeKey = null; return any ? Project.FromJson(Unzip(_cur)) : null; }
        string _mergeKey; DateTime _mergeAt;
        /// <summary>방금 한 변경을 기록. merge 가 같으면(슬라이더를 끄는 중 등) 1.2초 안에서는 한 번으로 묶는다</summary>
        public bool Commit(Project p, string what, string merge = null)
        {
            var z = Zip(p.ToJson()); if (_cur != null && z.Length == _cur.Length && z.SequenceEqual(_cur)) return false; bool same = merge != null && merge == _mergeKey && (DateTime.UtcNow - _mergeAt).TotalSeconds < 1.2 && _u.Count > 0; _mergeKey = merge; _mergeAt = DateTime.UtcNow;
            if (!same) { _u.Add(new Snap { Z = _cur, What = what }); _bytes += _cur.Length; while (_u.Count > 1 && (_bytes > Cap || _u.Count > 500)) { _bytes -= _u[0].Z.Length; _u.RemoveAt(0); } } _r.Clear(); _cur = z; return true;
        }
        public Project Undo(out string what) { what = null; if (!CanUndo) return null; var s = _u[_u.Count - 1]; _u.RemoveAt(_u.Count - 1); _bytes -= s.Z.Length; _r.Add(new Snap { Z = _cur, What = s.What }); _cur = s.Z; what = s.What; _mergeKey = null; return Project.FromJson(Unzip(_cur)); }
        public Project Redo(out string what) { what = null; if (!CanRedo) return null; var s = _r[_r.Count - 1]; _r.RemoveAt(_r.Count - 1); _u.Add(new Snap { Z = _cur, What = s.What }); _bytes += _cur.Length; _cur = s.Z; what = s.What; _mergeKey = null; return Project.FromJson(Unzip(_cur)); }
    }
}
