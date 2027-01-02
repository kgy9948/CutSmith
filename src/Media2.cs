// 미디어 관리: 옮긴 파일 다시 연결(내용으로 확인) · 꾸밈을 남기고 영상 바꾸기 · 찾기 · 별 · 폴더 · 안 쓴 것
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    /// <summary>파일의 지문: 크기와 앞 · 가운데 · 뒤 64 KB 의 해시. 이름이 바뀌어도 같은 파일인지 안다</summary>
    public static class MediaSig
    {
        static readonly ConcurrentDictionary<string, string> _d = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase); public static string Known(string p) => _d.TryGetValue(p, out var s) ? s : "";
        public static string Of(string p) { if (_d.TryGetValue(p, out var k)) return k; try { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var h = SHA256.Create()) { long n = f.Length; var b = new byte[65536]; foreach (long at in new[] { 0, Math.Max(0, n / 2 - 32768), Math.Max(0, n - 65536) }) { f.Position = at; int q = 0, r; while (q < b.Length && (r = f.Read(b, q, b.Length - q)) > 0) q += r; h.TransformBlock(b, 0, q, null, 0); } h.TransformFinalBlock(b, 0, 0); return _d[p] = n + "-" + BitConverter.ToString(h.Hash, 0, 10).Replace("-", "").ToLowerInvariant(); } } catch { return ""; } }
        /// <summary>뒤에서 천천히 지문을 떠 둔다</summary>
        public static void Warm(IEnumerable<Media> ms) { var l = ms.Where(m => Known(m.Path) == "").Select(m => m.Path).ToList(); if (l.Count > 0) Task.Run(() => { foreach (var p in l) Of(p); }); }
        public static long SizeOf(string sig) { int i = sig.IndexOf('-'); return i > 0 && long.TryParse(sig.Substring(0, i), out long n) ? n : -1; }
    }
    public sealed class Found { public Media M; public string Path; public int Sure; public Media New; public bool Use; public bool Exact => Sure == 3 && System.IO.Path.GetFileName(Path).Equals(M.Name, StringComparison.OrdinalIgnoreCase); }   // Sure: 3 내용이 같음 · 2 이름과 규격이 같음 · 1 이름만 같음 · 0 못 찾음
    public sealed partial class Ed
    {
        /// <summary>사라진 파일을 폴더 안에서 찾는다. 지문이 있으면 이름이 달라도 찾고, 없으면 이름과 규격을 견준다</summary>
        public static List<Found> FindMoved(List<Media> miss, IEnumerable<string> roots, Func<int, bool> prog)
        {
            var o = miss.Select(m => new Found { M = m }).ToList(); var names = o.ToLookup(f => f.M.Name, StringComparer.OrdinalIgnoreCase); var sizes = o.Where(f => f.M.Sig != "").ToLookup(f => MediaSig.SizeOf(f.M.Sig)); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); int n = 0; var st = new Stack<string>(roots.Where(Directory.Exists).Reverse()); while (st.Count > 0 && n < 400000)
            {
                if (o.All(f => f.Exact)) break; string d = st.Pop(); if (!seen.Add(Path.GetFullPath(d).TrimEnd('\\'))) continue; try { foreach (var s in new DirectoryInfo(d).EnumerateDirectories()) if ((s.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0) st.Push(s.FullName); } catch { }
                try { foreach (var f in new DirectoryInfo(d).EnumerateFiles()) { if (++n % 200 == 0 && !prog(n)) return null; var c = names[f.Name].Concat(sizes[f.Length]).Distinct().Where(x => !x.Exact).ToList(); if (c.Count == 0 || !CanOpen(f.Name)) continue; foreach (var x in c) { bool nm = f.Name.Equals(x.M.Name, StringComparison.OrdinalIgnoreCase); if (x.Sure == 3 && !nm) continue; if (x.M.Sig != "" && MediaSig.SizeOf(x.M.Sig) == f.Length && MediaSig.Of(f.FullName) == x.M.Sig) { x.Path = f.FullName; x.Sure = 3; x.New = null; continue; } if (!nm || x.Sure >= 2) continue; var p = Media.Probe(f.FullName); if (p == null || p.Kind != x.M.Kind) continue; bool same = Math.Abs(p.Dur - x.M.Dur) < TPS_ / 10 && p.W == x.M.W && p.H == x.M.H && x.M.Sig == ""; int sure = same ? 2 : 1; if (sure > x.Sure) { x.Path = f.FullName; x.Sure = sure; x.New = p; } } } } catch { }
            }
            foreach (var x in o) x.Use = x.Sure >= 2; return o;
        }
        const long TPS_ = En.TPS;
        /// <summary>찾은 것을 한 번에 잇는다 (되돌리기 한 번)</summary>
        public int Reconnect(IEnumerable<Found> l) { int n = 0; Do("파일 다시 연결", () => { foreach (var f in l.Where(x => x.Use && x.Path != null)) { var m = f.New ?? Media.Probe(f.Path); int i = P.Media.FindIndex(x => x.Id == f.M.Id); if (m == null || i < 0) continue; var old = P.Media[i]; m.Id = old.Id; m.Star = old.Star; m.Bin = old.Bin; m.Still = old.Still; m.Sig = ""; P.Media[i] = m; n++; } }); return n; }
        /// <summary>둘러볼 곳: 프로젝트 폴더, 다른 원본이 있는 폴더, 사라진 폴더의 살아 있는 윗자리</summary>
        public List<string> Nearby() { var l = new List<string>(); void A(string d) { if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && !l.Contains(d, StringComparer.OrdinalIgnoreCase)) l.Add(d); } A(P.Folder); foreach (var m in P.Media) try { string d = Path.GetDirectoryName(m.Path); if (!m.Missing) { A(d); continue; } string u = Path.GetDirectoryName(d); if (u != null && Path.GetPathRoot(u) != u) A(u); } catch { } return l; }

        // ── 영상 바꾸기 ──
        /// <summary>자리 · 길이 · 효과 · 움직임은 그대로 두고 원본만 바꾼다. 새 원본이 짧으면 클립이 짧아진다. 돌려주는 값: 짧아진 만큼</summary>
        public long Replace(Clip c, Media m)
        {
            long cut = 0; Do("영상 바꾸기", () =>
            {
                var o = P.MediaOf(c); bool alike = o != null && o.Kind == m.Kind && o.Dur > 0 && Math.Abs(o.Dur - m.Dur) < o.Dur / 50 + TPS_ / 10; if (!P.Media.Contains(m)) P.Media.Add(m); c.Media = m.Id; c.Name = StillName(m); c.Seq = 0; c.Angle = c.AAngle = -1; c.Baked = null; c.Fm = 0; if (c.AStream >= m.Audio) c.AStream = -1; if (c.Type != "audio" || m.Video) c.Type = m.Kind; if (m.Kind == "image") { c.Speed = 1; c.Rev = false; c.In = 0; return; } if (!alike) c.In = 0; long need = c.SrcLen; if (c.In + need > m.Dur) c.In = Math.Max(0, m.Dur - need); if (need <= m.Dur + P.Frame) return; long d = P.FrameT(Math.Max(1, P.FrameAt((long)(m.Dur / c.Speed) + P.Frame / 50))); cut = c.Dur - d; if (cut > 0) TrimRaw(c, false, -cut);
            }); return cut;
        }
        public bool CanReplace(Clip c, Media m) => c != null && m != null && !m.Missing && (c.Type == "video" || c.Type == "image" || c.Type == "audio" || c.Type == "seq") && (c.Type == "audio" ? m.Audio > 0 : m.Video);
        /// <summary>내보낼 타임라인(안에 든 것까지)이 쓰는데 찾을 수 없는 파일</summary>
        public List<Media> LostMedia() { var ids = new HashSet<int>(); void Dig(Seq q, int d) { if (q == null || d > 12) return; foreach (var c in q.Clips) { if (c.Type == "seq") Dig(P.SeqOf(c), d + 1); else ids.Add(c.Media); } } Dig(P.Cur, 0); return P.Media.Where(m => ids.Contains(m.Id) && m.Missing).ToList(); }
        /// <summary>어느 타임라인에서도 쓰지 않는 파일</summary>
        public HashSet<int> UsedMedia() { var h = new HashSet<int>(); foreach (var c in P.Seqs.SelectMany(q => q.Clips)) { h.Add(c.Media); if (c.Takes != null) foreach (var t in c.Takes) h.Add(t.Media); } return h; }
    }
    /// <summary>찾지 못한 파일 목록과 찾기</summary>
    public sealed class RelinkForm : ThemedForm
    {
        protected override bool ShowWithoutActivation => DevShot.On; readonly Ed E; public List<Found> L; readonly Panel _h; readonly TButton _go, _dir; readonly Label _s; bool _busy, _stop;
        public RelinkForm(Ed e)
        {
            E = e; var t = T.Cur; Text = I18n.T("파일 다시 연결"); try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { } ShowMinMax = false; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; ClientSize = new Size(T.Dpi(640), T.Dpi(480)); MinimumSize = new Size(T.Dpi(520), T.Dpi(320)); L = E.P.Media.Where(m => m.Missing).Select(m => new Found { M = m }).ToList();
            var f = new Panel { Dock = DockStyle.Bottom, Height = T.Fh(62), BackColor = Kit.Mix(t.Window, t.Surface, .5) }; _go = new TButton("연결하기", BtnKind.Primary); _dir = new TButton("폴더에서 찾기…", BtnKind.Normal, "\uE8B7"); var no = new TButton("나중에"); _s = new Label { AutoSize = false, ForeColor = t.SubText, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = Color.Transparent }; f.Controls.AddRange(new Control[] { _go, _dir, no, _s }); f.Resize += (s, a) => { int y = (f.Height - _go.Height) / 2, x = f.Width - T.Dpi(18); foreach (var b in new[] { _go, no, _dir }) { x -= b.Width; b.Location = new Point(x, y); x -= T.Dpi(8); } _s.SetBounds(T.Dpi(18), y, Math.Max(10, x - T.Dpi(18)), _go.Height); };
            _h = new Panel { Dock = DockStyle.Fill, BackColor = t.Window }; Controls.Add(_h); Controls.Add(f); _h.BringToFront(); no.Click += (s, a) => Close(); _go.Click += (s, a) => { E.Reconnect(L); Close(); }; _dir.Click += (s, a) => { using (var d = new FolderBrowserDialog { Description = I18n.T("파일이 있을 만한 폴더. 안쪽 폴더까지 찾습니다") }) if (d.ShowDialog(this) == DialogResult.OK) Find(new[] { d.SelectedPath }); }; KeyDown += (s, a) => { if (a.KeyCode == Keys.Escape) Close(); }; FormClosing += (s, a) => _stop = true; Show_(); Shown += (s, a) => Find(E.Nearby());
        }
        public bool Busy => _busy; public async void Find(IEnumerable<string> roots)
        {
            if (_busy) return; _busy = true; _dir.Enabled = false; var rs = roots.ToList(); var miss = L.Where(x => x.Sure < 2).Select(x => x.M).ToList(); var r = await Task.Run(() => Ed.FindMoved(miss, rs, n => { try { BeginInvoke(new Action(() => _s.Text = I18n.F("찾는 중… 파일 {0}개", n))); } catch { } return !_stop; })); _busy = false; if (IsDisposed) return; _dir.Enabled = true; if (r != null) foreach (var x in r.Where(x => x.Sure > 0)) { int i = L.FindIndex(q => q.M.Id == x.M.Id); if (i >= 0 && x.Sure > L[i].Sure) L[i] = x; } _s.Text = I18n.F("{1}개 가운데 {0}개를 찾았습니다.", L.Count(x => x.Sure > 0), L.Count); Show_();
        }
        void Show_()
        {
            foreach (Control c in _h.Controls.Cast<Control>().ToArray()) { _h.Controls.Remove(c); c.Dispose(); } _go.Enabled = L.Any(x => x.Use); var page = KitForm.CardHost(f => { foreach (var g in L.OrderBy(x => x.Sure)) { var x = g; var c = new TCard(x.M.Name, x.Path == null ? x.M.Path : null); if (x.Path != null) { var ck = new TCheck(x.Sure == 3 ? "같은 파일입니다 (내용을 확인함)" : x.Sure == 2 ? "이름 · 길이 · 크기가 같습니다" : "이름만 같습니다. 다른 영상일 수 있습니다") { Checked = x.Use }; ck.CheckedChanged += (s, a) => { x.Use = ck.Checked; _go.Enabled = L.Any(q => q.Use); }; KitForm.Full(c, ck); KitForm.Full(c, KitForm.Sub(Names.Keep(x.Path))); } var b = new TButton("직접 고르기…"); b.Click += (s, a) => { using (var d = new OpenFileDialog { Title = I18n.T("파일 다시 연결"), FileName = x.M.Name }) if (d.ShowDialog(this) == DialogResult.OK) { var n = Media.Probe(d.FileName); if (n == null) { Dialogs.Error(this, "열 수 없는 파일입니다."); return; } x.Path = d.FileName; x.New = n; x.Use = true; x.Sure = x.M.Sig != "" && MediaSig.Of(d.FileName) == x.M.Sig ? 3 : Math.Abs(n.Dur - x.M.Dur) < En.TPS / 10 && n.W == x.M.W && n.H == x.M.H ? 2 : 1; BeginInvoke(new Action(Show_)); } }; KitForm.Full(c, b); f.Controls.Add(c); } }); page.HandleCreated += (a, b) => Native.DarkScroll(page); _h.Controls.Add(page); page.PerformLayout(); if (page.Tag is Action r) r(); if (IsHandleCreated) I18n.Apply(page);
        }
    }
    public sealed partial class MainForm
    {
        public void RelinkAll() { if (E.P.Media.All(m => !m.Missing)) { Note(I18n.T("찾지 못한 파일이 없습니다.")); return; } E.Pause(); int n = E.P.Media.Count(m => m.Missing); using (var f = new RelinkForm(E)) f.ShowDialog(this); int k = E.P.Media.Count(m => m.Missing); if (k < n) Note(k == 0 ? I18n.F("파일 {0}개를 모두 다시 연결했습니다.", n) : I18n.F("파일 {0}개를 연결했습니다. {1}개가 남았습니다.", n - k, k)); }
        /// <summary>고른 클립의 영상을 바꾼다. m 이 없으면 파일을 고른다</summary>
        public void Swap_(Clip c, Media m = null) { E.Pause(); if (m == null) { using (var d = new OpenFileDialog { Title = I18n.T("바꿔 끼울 파일"), InitialDirectory = Prefs.LastDir }) { if (d.ShowDialog(this) != DialogResult.OK) return; m = E.Import(d.FileName, out string er); if (m == null) { Dialogs.Error(this, er, "가져오지 못한 파일"); return; } } } if (!E.CanReplace(c, m)) { Note(I18n.T("이 클립에는 넣을 수 없는 파일입니다.")); return; } long cut = E.Replace(c, m); Note(cut > 0 ? I18n.F("바꿨습니다. 새 영상이 짧아 클립이 {0}초 짧아졌습니다.", (cut / (double)En.TPS).ToString("0.0")) : I18n.T("바꿨습니다. 자리 · 길이 · 꾸밈은 그대로입니다.")); }
    }
    /// <summary>미디어 위의 찾기 줄: 이름으로 찾고, 단추로 거르기 · 정렬 · 폴더</summary>
    public sealed class MediaFind : Panel
    {
        readonly Ed E; public readonly TInput Box; readonly TButton _b; readonly MediaList _l;
        readonly TCombo kinds = new TCombo(160, new [] { "모든 미디어", "영상", "소리", "이미지", "생성 샘플", "사용 중", "미사용" }.Select(s => I18n.T(s)).ToArray());
        public void AllKinds() { kinds.SelectedIndex = 0; }
        public MediaFind(Ed e, MediaList l) { E = e; _l = l; Dock = DockStyle.Top; Height = T.Fh(40) + kinds.Height + T.Dpi(6);
            Controls.Add(kinds); kinds.SelectedIndex = 0;
            kinds.SelectedIndexChanged += (s,a) => { _l.Category = kinds.SelectedIndex; _l.Refill(); }; BackColor = T.Cur.Window; Box = new TInput(120); KeyCue.Set(Box.Box, I18n.T("이름으로 찾기")); _b = new TButton("", BtnKind.Normal, "\uE71C") { AutoWidth = false, Width = T.Dpi(38), AccessibleName = I18n.T("거르기 · 정렬 · 폴더") }; Controls.Add(Box); Controls.Add(_b); Resize += (s, a) => { kinds.SetBounds(T.Dpi(10), T.Fh(40), Math.Max(40, Width - T.Dpi(20)), kinds.Height); _b.Location = new Point(Width - T.Dpi(10) - _b.Width, T.Dpi(2)); Box.SetBounds(T.Dpi(10), T.Dpi(2), Math.Max(40, _b.Left - T.Dpi(16)), Box.Height); }; Box.Box.TextChanged += (s, a) => { _l.Query = Box.Text; }; _b.Click += (s, a) => Menu().Show(_b, new Point(0, _b.Height)); Sync(); }
        public void Sync() { bool on = E.P.Media.Any(m => m.Still == null) || _l.Category != 0 || Box.Text != "" || _l.Show != "" || _l.Bin != null; if (Visible != on) Visible = on; _b.Kind = _l.Show != "" || _l.Bin != null ? BtnKind.Primary : BtnKind.Normal; _b.Invalidate(); }
        public ContextMenuStrip Menu()
        {
            var m = new ContextMenuStrip { Renderer = new TMenuRenderer(), Font = T.Cur.Font, ShowImageMargin = false }; void A(string s, bool on, Action a, bool raw = false) { var it = new ToolStripMenuItem((on ? "● " : "    ") + (raw ? Names.Keep(s.Replace("&", "&&")) : I18n.T(s))); it.Click += (x, y) => { a(); Sync(); }; m.Items.Add(it); } var ms = E.P.Media.Where(x => x.Still == null).ToList(); var used = E.UsedMedia(); A("모두 보기", _l.Show == "" && _l.Bin == null, () => { _l.Bin = null; _l.Show = ""; AllKinds(); }); A(I18n.F("별표한 것 ({0})", ms.Count(x => x.Star)), _l.Show == "star", () => _l.Show = "star", true); A(I18n.F("아직 안 쓴 것 ({0})", ms.Count(x => !used.Contains(x.Id))), _l.Show == "unused", () => _l.Show = "unused", true); int ms_ = ms.Count(x => x.Missing); if (ms_ > 0) A(I18n.F("찾지 못한 것 ({0})", ms_), _l.Show == "missing", () => _l.Show = "missing", true); var bins = ms.Select(x => x.Bin).Where(x => x != "").Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList(); if (bins.Count > 0) { m.Items.Add(new ToolStripSeparator()); foreach (var b in bins) { var z = b; A("📁 " + b + "  (" + ms.Count(x => x.Bin == b) + ")", _l.Bin == b, () => { _l.Show = ""; _l.Bin = z; }, true); } } m.Items.Add(new ToolStripSeparator()); string[] so = { "넣은 차례", "이름 차례", "긴 것부터", "찍은 때 차례" }; for (int i = 0; i < so.Length; i++) { int z = i; A(so[i], MediaList.Sort == i, () => { MediaList.Sort = z; _l.Refill(); }); } if (ms_ > 0) { m.Items.Add(new ToolStripSeparator()); A("찾지 못한 파일 다시 연결…", false, () => (FindForm() as MainForm)?.RelinkAll()); } return m;
        }
    }
}
