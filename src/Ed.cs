// 편집 상태와 동작. 화면 · 명령줄 · 시험이 모두 이 동작을 부른다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NowKit;

namespace EditNow
{
    public sealed partial class Ed
    {
        public static readonly Ed I = new Ed();
        public Project P = new Project(); public readonly History H = new History(); public readonly HashSet<long> Sel = new HashSet<long>(); public string FilePath; public bool Dirty; public IntPtr Player; public Edition Edition = Prefs.Edition;
        long _now; public bool Playing; public double Rate = 1;
        /// <summary>프로젝트가 바뀜 · 고른 것이 바뀜 · 지금 위치가 바뀜 · 알림 글</summary>
        public event Action Changed, SelChanged, NowChanged; public event Action<string> Notice;
        public Ed() { H.Reset(P); SelChanged += Watch; }
        public long Now { get => _now; set { long v = Math.Max(0, Math.Min(value, P.Dur)); if (v == _now) return; _now = v; NowChanged?.Invoke(); } }
        public void Say(string s) => Notice?.Invoke(s);

        // ── 재생기 ──
        public bool OpenPlayer()
        {
            if (Player != IntPtr.Zero) return true; if (!En.Init()) return false; Player = En.en_open(MiniJson.Write(MiniJson.O("fxDir", En.FxDirs, "cacheDir", En.FxCacheDir))); if (Player == IntPtr.Zero) { En.LoadError = En.Error; Kit.Log("재생기: " + En.Error); return false; } ApplyPlayer(); Push(); return true;
        }
        /// <summary>가속 설정이 바뀌어 재생기를 새로 연다</summary>
        public void Reopen() { Pause(); if (Player != IntPtr.Zero) { En.en_close(Player); Player = IntPtr.Zero; } En.Reinit(); OpenPlayer(); long t = _now; Fire(); Seek(t); Reopened?.Invoke(); }
        public event Action Reopened;
        public void ApplyPlayer() { if (Player == IntPtr.Zero) return; En.en_device(Player, Prefs.OutDev); En.en_set(Player, Prefs.Quality, Prefs.UseProxy ? 1 : 0, (float)Prefs.Volume, Prefs.Readers, Prefs.CacheMB); }
        public void Push() { if (Player != IntPtr.Zero && En.en_timeline(Player, ViewJson()) != 0) Kit.Log("타임라인 전달 실패: " + En.Error); if (LoopOn) ApplyLoop(); }
        public void Seek(long t, bool snap = true) { t = Math.Max(0, Math.Min(snap ? P.Snap(t) : t, P.Dur)); if (P.Dur > 0 && t >= P.Dur && !Playing) t = P.Dur; Now = t; if (Player != IntPtr.Zero) En.en_seek(Player, t >= P.Dur && P.Dur > 0 ? P.Dur - P.Frame : t); }
        public void Play(double rate = 1) { if (Player == IntPtr.Zero || P.Dur == 0) return; if (rate > 0 && _now >= P.Dur - P.Frame) { Now = 0; En.en_seek(Player, 0); } _stopAt = _peek = -1; Rate = rate; Playing = true; En.en_play(Player, rate); NowChanged?.Invoke(); }
        public void Pause() { if (!Playing) return; Playing = false; if (Player != IntPtr.Zero) { En.en_pause(Player); En.en_state(Player, out var s); Now = P.Snap(s.Pos); } NowChanged?.Invoke(); }
        public void Toggle() { if (Playing) Pause(); else Play(); }
        /// <summary>화면 타이머가 부른다: 재생 위치를 따라간다</summary>
        /// <summary>엔진의 전체 소리 최고값은 읽는 순간 지워지므로 여기서만 읽어 모아 둔다</summary>
        public float PeakL, PeakR;
        public void Poll() { if (!Playing || Player == IntPtr.Zero) return; En.en_state(Player, out var s); PeakL = Math.Max(PeakL, s.L); PeakR = Math.Max(PeakR, s.R); if (_stopAt > 0 && s.Pos >= _stopAt - P.Frame) { long to = _peek >= 0 ? _peek : _stopAt; _stopAt = _peek = -1; Pause(); Seek(to); return; } if (s.Playing == 0) { Playing = false; Now = s.Pos >= P.Dur - P.Frame * 3 / 2 && Rate > 0 ? P.Dur : s.Pos; NowChanged?.Invoke(); return; } Now = s.Pos; }

        // ── 바꾸기 틀 ──
        /// <summary>프로젝트를 바꾸고 되돌리기에 기록한다. what = 되돌리기 이름</summary>
        public bool Do(string what, Action a, string merge = null)
        {
            if (_batch > 0) { a(); foreach (var t in P.Tracks) t.Sort(); return true; }
            a(); foreach (var t in P.Tracks) t.Sort(); bool c = H.Commit(P, what, merge); if (c) { Dirty = true; Stamp++; } Fire(); if (c) Did?.Invoke(what); return c;
        }
        public long Stamp;
        void Fire() { Sel.RemoveWhere(id => P.Find(id, out _) == null); if (_now > P.Dur) Now = P.Dur; Push(); Changed?.Invoke(); }
        /// <summary>끄는 중: 기록하지 않고 화면만</summary>
        public void Live() { foreach (var t in P.Tracks) t.Sort(); Push(); Changed?.Invoke(); }
        public void Undo() { var p = H.Undo(out string w); if (p == null) return; Swap(p); Say(I18n.F("되돌림: {0}", I18n.T(w))); }
        public void Redo() { var p = H.Redo(out string w); if (p == null) return; Swap(p); Say(I18n.F("다시 함: {0}", I18n.T(w))); }
        void Swap(Project p) { p.Folder = P.Folder; p.RowK = P.RowK; P = p; Dirty = true; Stamp++; Fire(); SelChanged?.Invoke(); }
        public void Select(params long[] ids) { if (Sel.SetEquals(ids)) return; Sel.Clear(); foreach (var i in ids) Sel.Add(i); SelChanged?.Invoke(); }
        public void SelToggle(long id) { if (!Sel.Remove(id)) Sel.Add(id); SelChanged?.Invoke(); }
        public List<Clip> SelClips => P.Tracks.SelectMany(t => t.Clips).Where(c => Sel.Contains(c.Id)).ToList();
        public Clip One => Sel.Count == 1 ? P.Find(Sel.First(), out _) : null;
        public Track TrackOf(Clip c) => P.Tracks.FirstOrDefault(t => t.Clips.Contains(c));

        // ── 파일 ──
        public void New() { P = new Project(); FilePath = null; AfterLoad(); }
        public void Open(string path) { P = Project.Load(path); FilePath = path; AfterLoad(); Recent(path); HealStills(); }
        public void Recover(string auto, string orig) { P = Project.Load(auto); FilePath = orig; P.Folder = orig == null ? null : Path.GetDirectoryName(orig); AfterLoad(); Dirty = true; }
        public int Doc => _doc;
        void AfterLoad() { _doc++; Fresh.Clear(); First = null; Guest = 0; Follow.Clear(); _wId = -1; _les = null; Pause(); H.Reset(P); Sel.Clear(); Dirty = false; Stamp++; _now = 0; var need = P.Needs(); if (need > Edition && need <= EditionInfo.Max) { Edition = need; Prefs.Edition = need; } Seek(0); Fire(); SelChanged?.Invoke(); NowChanged?.Invoke(); MediaSig.Warm(P.Media.Where(m => m.Still == null)); }
        public void Save(string path) { KeepVersion(path); KeepStills(path); P.Save(path); FilePath = path; Dirty = false; Recent(path); Changed?.Invoke(); }
        public static List<string> Recents => Kit.Get("recent", "").Split('|').Where(x => x != "").ToList();
        static void Recent(string p) { p = Path.GetFullPath(p); Kit.Set("recent", string.Join("|", new[] { p }.Concat(Recents.Where(x => !x.Equals(p, StringComparison.OrdinalIgnoreCase))).Take(10))); }

        // ── 미디어 ──
        public static readonly string[] Exts = "mp4 mov m4v mkv webm avi ts m2ts mts mpg mpeg vob wmv flv 3gp ogv mxf y4m gif mp3 m4a aac wav flac ogg opus wma aiff aif ac3 mka png jpg jpeg bmp webp tif tiff avif".Split(' ');
        public static bool CanOpen(string f) => Exts.Contains(Path.GetExtension(f).TrimStart('.').ToLowerInvariant());
        /// <summary>파일을 읽어 미디어로. 이미 있으면 그것을</summary>
        public Media Import(string path, out string error)
        {
            error = null; path = Path.GetFullPath(path); var old = P.Media.FirstOrDefault(m => m.Path.Equals(path, StringComparison.OrdinalIgnoreCase)); if (old != null) return old;
            var n = Media.Probe(path); if (n == null) { error = Path.GetFileName(path) + ": " + (En.Error == "" ? I18n.T("열 수 없는 파일입니다.") : En.Error); return null; } if (Edition == Edition.Cuts && !n.Video) { error = Path.GetFileName(path) + ": " + I18n.T("소리 파일은 Edits 판부터 쓸 수 있습니다."); return null; } if (Edition == Edition.Cuts && n.Kind == "image") { error = Path.GetFileName(path) + ": " + I18n.T("사진은 Edits 판부터 쓸 수 있습니다."); return null; }
            n.Id = P.Media.Count == 0 ? 1 : P.Media.Max(m => m.Id) + 1; P.Media.Add(n); MediaSig.Warm(new[] { n }); if (P.Auto && n.Kind == "video") { if (!MatchUi) UseFormat(n); else if (Prefs.Match < 2) First = n; P.Auto = false; } return n;
        }
        public void UseFormat(Media m) { P.W = Math.Max(16, m.W & ~1); P.H = Math.Max(16, m.H & ~1); double f = m.Fn / (double)m.Fd; if (f >= 1 && f <= 240) { P.Fn = m.Fn; P.Fd = m.Fd; } }
        public Clip NewClip(Media m)
        {
            long d = m.Still != null ? StillLen : m.Kind == "image" ? En.TPS * 5 : m.Dur; d = P.FrameT(Math.Max(1, P.FrameAt(d + P.Frame / 50))); return new Clip { Id = P.NextId++, Type = m.Kind, Media = m.Id, Name = StillName(m), Dur = d };
        }
        /// <summary>여러 파일을 한 번에. at = 본편의 몇 번째 자리에 넣을지 (-1 = 끝, -2 = 미디어에만)</summary>
        public List<string> AddFiles(IEnumerable<string> files, int at = -1, long lead = 0)
        {
            var errs = new List<string>(); var ms = new List<Media>(); foreach (var f in files) { var m = Import(f, out string e); if (m == null) errs.Add(e); else ms.Add(m); } if (ms.Count == 0) return errs;
            Do("가져오기", () => { if (at == -2) return; PutMedia(ms, at, lead); }); return errs;
        }
        public void PutMedia(List<Media> ms, int at, long lead = 0)
        {
            var vis = ms.Where(m => m.Video).Select(NewClip).ToList(); if (lead > 0 && P.Main.Clips.Count == 0 && !P.Main.Lock && vis.Count > 0 && P.Snap(lead) > 0)
            {
                P.Main.Clips.Add(Blank(P.Snap(lead)));
                Pack();
                at = 1;
            }
            if (vis.Count > 0) InsertMain(vis, at < 0 ? P.Main.Clips.Count : at); var au = ms.Where(m => !m.Video).ToList(); foreach (var m in au) PutFree(NewClip(m), lead > 0 ? P.Snap(lead) : _now); Fresh.AddRange(vis.Select(c => c.Id));
            Sel.Clear(); foreach (var c in vis) Sel.Add(c.Id); SelChanged?.Invoke();
        }
        public void RemoveMedia(IEnumerable<Media> ms) { var ids = new HashSet<int>(ms.Select(m => m.Id)); Do("미디어 제거", () => { foreach (var t in P.Tracks) { bool main = t == P.Main; foreach (var c in t.Clips.Where(c => ids.Contains(c.Media)).ToList()) if (main) RemoveMain(c); else t.Clips.Remove(c); } foreach (var q in P.Seqs.Where(q => q != P.Cur)) foreach (var t in q.Tracks) if (t.Clips.RemoveAll(c => ids.Contains(c.Media)) > 0 && t == q.Main) { long z = 0; foreach (var c in t.Clips) { c.Start = z; z += c.Dur; } } foreach (var c in P.Seqs.SelectMany(q => q.Clips)) c.Takes?.RemoveAll(k => ids.Contains(k.Media)); P.Media.RemoveAll(m => ids.Contains(m.Id)); DropRefs(); }); foreach (var m in ms) if (Player != IntPtr.Zero) En.en_forget(Player, m.Path); }

        // ── 본편(빈틈 없는 트랙) ──
        /// <summary>앞에서부터 빈틈없이 붙인다</summary>
        void Pack() { long t = 0; foreach (var c in P.Main.Clips) { c.Start = t; t += c.Dur; } }
        IEnumerable<Track> Others => P.Tracks.Where(t => t != P.Main && !t.Lock);
        /// <summary>본편의 [a, b) 가 사라졌을 때 다른 트랙을 함께 당긴다</summary>
        void ShiftOut(long a, long b) { foreach (var t in Others) { foreach (var c in t.Clips) if (c.Start >= b) c.Start -= b - a; else if (c.Start >= a) c.Start = a; Untangle(t); } foreach (var m in P.Markers.ToList()) if (m.T >= b) m.T -= b - a; else if (m.T >= a) P.Markers.Remove(m); }
        void ShiftIn(long at, long len) { foreach (var t in Others) foreach (var c in t.Clips) if (c.Start >= at) c.Start += len; foreach (var m in P.Markers) if (m.T >= at) m.T += len; }
        static void Untangle(Track t) { t.Sort(); long e = 0; foreach (var c in t.Clips) { if (c.Start < e) c.Start = e; e = c.End; } }
        void InsertMain(List<Clip> cs, int at)
        {
            var m = P.Main.Clips; at = Math.Max(0, Math.Min(at, m.Count)); long pos = at < m.Count ? m[at].Start : P.Main.End, len = cs.Sum(c => c.Dur); if (at < m.Count) ShiftIn(pos, len); m.InsertRange(at, cs); Pack();
        }
        void RemoveMain(Clip c) { long a = c.Start, b = c.End; P.Main.Clips.Remove(c); Pack(); ShiftOut(a, b); }
        /// <summary>본편의 시간 구간을 도려내고 당긴다 (겹친 클립은 잘린다)</summary>
        void CutMain(long a, long b)
        {
            if (b <= a) return; SplitAt(P.Main, a); SplitAt(P.Main, b); P.Main.Clips.RemoveAll(c => c.Start >= a && c.End <= b); Pack(); ShiftOut(a, b);
        }
        Clip SplitAt(Track t, long at)
        {
            var c = t.At(at); if (c == null || at <= c.Start || at >= c.End) return null; long d = at - c.Start; var r = c.Copy(P.NextId++); r.CutHead(d); c.CutTail(c.Dur - d); r.TIn = ""; r.TInDur = 0; r.AIn = r.VIn = 0; r.MIn = 0; c.TOut = ""; c.TOutDur = 0; c.AOut = c.VOut = 0; c.MOut = 0; t.Clips.Insert(t.Clips.IndexOf(c) + 1, r); return r;
        }

        // ── 자르기 동작 ──
        /// <summary>고른 클립이 지금 선에 걸려 있으면 그것만, 아니면 본편 (Edits 부터는 걸린 모든 트랙)</summary>
        public bool Split(bool all = false)
        {
            long at = P.Snap(_now); var ts = P.Tracks.Where(t => !t.Lock && t.At(at) is Clip c && at > c.Start && at < c.End).ToList(); var s = ts.Where(t => Sel.Contains(t.At(at).Id)).ToList(); if (!all) ts = s.Count > 0 ? s : ts.Contains(P.Main) ? new List<Track> { P.Main } : ts; if (ts.Count == 0) { Say(I18n.T("지금 선이 클립 사이에 있어 나눌 것이 없습니다.")); return false; }
            if (LinkSound)
            {
                foreach (var track in ts.ToArray())
                {
                    var pair = SoundPair(track.At(at));
                    if (pair == null) continue;
                    if (pair.Any(x => TrackOf(x).Lock))
                    {
                        Say(I18n.T("연결된 트랙이 잠겨 있습니다."));
                        return false;
                    }
                    foreach (var x in pair)
                        if (!ts.Contains(TrackOf(x))) ts.Insert(0, TrackOf(x));
                }
            }
            Clip last = null; Do("나누기", () => { foreach (var t in ts) last = SplitAt(t, at); }); Select(last.Id); return true;
        }
        Track SelTrackAtNow(long at) { foreach (var t in P.Tracks) if (t != P.Main && !t.Lock) { var c = t.At(at); if (c != null && Sel.Contains(c.Id)) return t; } return P.Main; }
        /// <summary>지금 선 앞쪽을 버린다</summary>
        public bool CutHead()
        {
            long at = P.Snap(_now); var t = SelTrackAtNow(at); if (t == P.Main && MainLocked()) return false; var c = t.At(at); if (c == null || at <= c.Start) { Say(I18n.T("지금 선 앞쪽에 지울 부분이 없습니다.")); return false; } long s = c.Start;
            Do("앞 지우기", () => { if (t == P.Main) CutMain(s, at); else c.CutHead(at - s); }); if (t == P.Main) { Select(P.Main.At(s)?.Id ?? 0); Seek(s); } return true;
        }
        /// <summary>지금 선 뒤쪽을 버린다</summary>
        public bool CutTail()
        {
            long at = P.Snap(_now); var t = SelTrackAtNow(at); if (t == P.Main && MainLocked()) return false; var c = t.At(at); if (c == null || at <= c.Start) { Say(I18n.T("지금 선 뒤쪽에 지울 부분이 없습니다.")); return false; } long e = c.End;
            Do("뒤 지우기", () => { if (t == P.Main) CutMain(at, e); else c.CutTail(e - at); }); Seek(at); return true;
        }
        public bool Delete()
        {
            var cs = SelClips.Where(c => !TrackOf(c).Lock).ToList(); if (cs.Count == 0) return false; long first = cs.Min(c => c.Start); bool main = cs.Any(c => P.Main.Clips.Contains(c)); int ix = main ? P.Main.Clips.FindIndex(c => cs.Contains(c)) : -1;
            Do("지우기", () => { foreach (var c in cs) { var t = TrackOf(c); if (t == null) continue; if (t == P.Main) RemoveMain(c); else t.Clips.Remove(c); } DropEmpty(); });
            if (main && P.Main.Clips.Count > 0) { Select(P.Main.Clips[Math.Min(ix, P.Main.Clips.Count - 1)].Id); Seek(Math.Min(first, P.Dur)); } else Select(); return true;
        }
        /// <summary>비어 버린 덧붙임 트랙은 지운다</summary>
        void DropEmpty() { P.Tracks.RemoveAll(t => t != P.Main && t.Clips.Count == 0 && !t.Lock && t.Name == "" && !t.Dsp.On && t.Vol.V == 1); }
        public void PlaceMain(Clip clip, long start)
        {
            var m = P.Main.Clips;
            int i = m.IndexOf(clip);
            if (P.Main.Lock || i < 0 || IsBlank(clip)) return;
            int gap = i;
            while (gap > 0 && IsBlank(m[gap - 1])) gap--;
            long anchor = gap == 0 ? 0 : m[gap - 1].End;
            start = Math.Max(anchor, P.Snap(start));
            if (start == clip.Start) return;
            Do("본편 클립 이동", () =>
            {
                foreach (var b in m.Skip(gap).Take(i - gap)) Sel.Remove(b.Id);
                m.RemoveRange(gap, i - gap);
                if (start > anchor) m.Insert(gap, Blank(start - anchor));
                Pack();
            });
        }
        /// <summary>본편에서 고른 클립들을 to 번째 자리로 (to 는 옮기기 전 순서 기준의 틈 번호)</summary>
        public void MoveMain(List<long> ids, int to)
        {
            var m = P.Main.Clips; var mv = m.Where(c => ids.Contains(c.Id)).ToList(); if (mv.Count == 0) return; var old = m.ToDictionary(c => c.Id, c => c.Start); var rest = m.Where(c => !mv.Contains(c)).ToList(); int at = m.Take(to).Count(c => !mv.Contains(c));
            Do("순서 바꾸기", () =>
            {
                // 다른 트랙의 클립은 그 아래에 있던 본편 클립을 따라간다
                var tie = Others.SelectMany(t => t.Clips).Select(c => new { c, a = P.Main.At(c.Start) }).ToList(); m.Clear(); m.AddRange(rest); m.InsertRange(at, mv); Pack(); foreach (var x in tie) if (x.a != null) x.c.Start += x.a.Start - old[x.a.Id]; foreach (var t in Others) Untangle(t);
            });
        }
        public void MoveBy(int dir) { if (MainLocked()) return; var m = P.Main.Clips; var ix = m.Select((c, i) => new { c, i }).Where(x => Sel.Contains(x.c.Id)).Select(x => x.i).ToList(); if (ix.Count == 0) return; int to = dir < 0 ? ix.First() - 1 : ix.Last() + 2; if (to < 0 || to > m.Count) return; MoveMain(Sel.ToList(), to); Seek(P.Find(Sel.First(), out _).Start); }
        /// <summary>베낀 것들의 묶음 번호를 새로 매긴다: 베낀 묶음을 골라도 원래 것이 함께 골라지지 않게</summary>
        void OwnGroups(List<Clip> made) { int g = NewGroup(); foreach (var x in made.Where(c => c.Group > 0).GroupBy(c => c.Group).ToList()) { int id = x.Count() > 1 ? g++ : 0; foreach (var c in x) c.Group = id; } }
        bool MainLocked() { if (!P.Main.Lock) return false; Say(I18n.T("본편이 잠겨 있습니다. 트랙 머리의 자물쇠를 눌러 풀어 주세요.")); return true; }
        public void Duplicate()
        {
            var cs = SelClips; if (cs.Count == 0 || cs.Any(P.Main.Clips.Contains) && MainLocked()) return; var made = new List<Clip>(); Do("복제", () => { var ms = P.Main.Clips.Where(cs.Contains).ToList(); var to = new Dictionary<Clip, Clip>(); if (ms.Count > 0) { foreach (var c in ms) { var n = c.Copy(P.NextId++); n.TIn = ""; to[c] = n; made.Add(n); } InsertMain(to.Values.ToList(), P.Main.Clips.IndexOf(ms.Last()) + 1); } foreach (var c in cs.Where(c => !ms.Contains(c))) { var n = c.Copy(P.NextId++); var h = ms.FirstOrDefault(m => m.Start <= c.Start && c.Start < m.End); made.Add(n); PutFree(n, h != null ? to[h].Start + c.Start - h.Start : c.End, TrackOf(c), TrackOf(c).Role); } OwnGroups(made); }); Select(made.Select(c => c.Id).ToArray());
        }
        // 담아 둔 클립은 어느 프로젝트의 어느 파일인지 함께 기억한다 (번호는 프로젝트마다 다르다)
        List<Clip> _clip = new List<Clip>(); readonly HashSet<Clip> _clipMain = new HashSet<Clip>(); readonly Dictionary<int, Media> _clipM = new Dictionary<int, Media>(); int _doc, _clipDoc; public bool HasClipboard => _clip.Count > 0;
        public void Copy() { var cs = SelClips; if (cs.Count == 0) return; _clipMain.Clear(); _clipM.Clear(); _clipDoc = _doc; _clip = cs.Select(c => { var n = c.Copy(0); if (P.Main.Clips.Contains(c)) _clipMain.Add(n); foreach (int id in new[] { c.Media }.Concat(c.Takes?.Select(t => t.Media) ?? new int[0])) { var m = P.Media.FirstOrDefault(x => x.Id == id); if (m != null) _clipM[id] = m; } return n; }).ToList(); Say(I18n.F("클립 {0}개를 복사했습니다.", cs.Count)); }
        /// <summary>담을 때의 파일 번호를 지금 프로젝트의 번호로. 없으면 파일을 더한다</summary>
        int ClipMedia(int id) { if (id < 0 || !_clipM.TryGetValue(id, out var m)) return -1; var o = P.Media.FirstOrDefault(x => x.Id == id && x.Path.Equals(m.Path, StringComparison.OrdinalIgnoreCase)) ?? P.Media.FirstOrDefault(x => x.Path.Equals(m.Path, StringComparison.OrdinalIgnoreCase)); if (o != null) return o.Id; var b = new System.Text.StringBuilder(); m.Write(b); o = EditNow.Media.Read(MiniJson.Parse(b.ToString())); o.Id = P.Media.Count == 0 ? 1 : P.Media.Max(x => x.Id) + 1; o.Bin = ""; if (_clipDoc != _doc) o.Still = null; P.Media.Add(o); return o.Id; }
        public void Paste()
        {
            bool Can(Clip c) => c.Type == "seq" ? _clipDoc == _doc && P.SeqOf(c) is Seq q && !P.Contains(q, P.Cur.Id) : c.Media < 0 || _clipM.ContainsKey(c.Media); var cs = _clip.Where(Can).ToList(); if (cs.Count < _clip.Count) Say(I18n.T(_clipDoc == _doc ? "묶음은 자기 안에 붙여넣을 수 없습니다." : "묶음은 다른 프로젝트에 붙여넣을 수 없습니다. 묶음을 펼친 뒤 복사해 주세요.")); if (cs.Count == 0 || cs.Any(_clipMain.Contains) && MainLocked()) return; var made = new List<Clip>(); long at = P.Snap(_now), b0 = cs.Min(c => c.Start);
            Do("붙여넣기", () => { Clip N(Clip c) { var n = c.Copy(P.NextId++); n.Media = ClipMedia(c.Media); if (n.Takes != null) n.Takes = n.Takes.Select(t => new Take { Media = ClipMedia(t.Media), In = t.In }).Where(t => t.Media >= 0).ToList(); if (_clipDoc != _doc) n.Baked = null; made.Add(n); return n; } var ms = cs.Where(_clipMain.Contains).OrderBy(c => c.Start).ToList(); var to = ms.ToDictionary(c => c, N); if (ms.Count > 0) { SplitAt(P.Main, at); InsertMain(ms.Select(c => to[c]).ToList(), P.Main.Clips.Count(c => c.Start < at)); } foreach (var c in cs.Where(c => !_clipMain.Contains(c)).OrderBy(c => c.Start)) { var h = ms.FirstOrDefault(m => m.Start <= c.Start && c.Start < m.End); PutFree(N(c), h != null ? to[h].Start + c.Start - h.Start : at + c.Start - b0, null, c.Type == "title" && SubTrack != null ? "sub" : ""); } OwnGroups(made); }); Select(made.Select(c => c.Id).ToArray());
        }
        /// <summary>나뉜 채 이어지는 조각들을 다시 하나로</summary>
        public int Join()
        {
            int n = 0; Do("이음매 합치기", () => { foreach (var t in P.Tracks) for (int i = 0; i + 1 < t.Clips.Count;) { var a = t.Clips[i]; var b = t.Clips[i + 1]; if ((Sel.Count < 2 || (Sel.Contains(a.Id) && Sel.Contains(b.Id))) && Through(a, b)) { a.Dur += b.Dur; if (a.Rev) a.In = b.In; a.AOut = b.AOut; a.VOut = b.VOut; a.TOut = b.TOut; a.TOutDur = b.TOutDur; a.MOut = b.MOut; a.MOutD = b.MOutD; t.Clips.RemoveAt(i + 1); n++; } else i++; } }); return n;
        }
        /// <summary>b 가 a 에서 그대로 이어지는 조각인가 (원본 위치 · 속도 · 꾸밈이 같음)</summary>
        public bool Through(Clip a, Clip b)
        {
            if (!a.Timed || a.Type != b.Type || a.Media != b.Media || a.End != b.Start || a.Speed != b.Speed || a.Rev != b.Rev || a.Mute != b.Mute || b.TIn != "" || b.MIn > 0 || a.MOut > 0 || Math.Abs(a.Rev ? b.In + b.SrcLen - a.In : a.In + a.SrcLen - b.In) > En.TPS / 5000 || a.Params.Concat(b.Params).Any(p => p.Animated)) return false; var x = a.Copy(0); var y = b.Copy(0); foreach (var c in new[] { x, y }) { c.Start = c.In = 0; c.Dur = 1; c.AIn = c.AOut = c.VIn = c.VOut = 0; c.TIn = c.TOut = ""; c.TInDur = c.TOutDur = 0; c.MIn = c.MOut = 0; } var s1 = new System.Text.StringBuilder("["); var s2 = new System.Text.StringBuilder("["); x.Write(s1, P, false); y.Write(s2, P, false); return s1.ToString() == s2.ToString();
        }

        /// <summary>가장자리 끌기. head = 앞쪽, d = 늘리거나(+뒤로) 줄이는 시간. 원본 길이를 넘지 않는다. 돌려주는 값 = 실제로 움직인 만큼</summary>
        public long TrimLimit(Clip c, bool head, long d)
        {
            long sd = P.SrcDur(c), min = P.Frame; if (head) { d = Math.Min(d, c.Dur - min); if (c.Timed && sd > 0) { long room = c.Rev ? sd - c.In - c.SrcLen : c.In; d = Math.Max(d, -P.FrameT(P.FrameAt((long)(room / c.Speed) + 1))); } if (TrackOf(c) != P.Main) { var t = TrackOf(c); int i = t.Clips.IndexOf(c); d = Math.Max(d, (i > 0 ? t.Clips[i - 1].End : 0) - c.Start); } }
            else { d = Math.Max(d, min - c.Dur); if (c.Timed && sd > 0) { long room = c.Rev ? c.In : sd - c.In - c.SrcLen; d = Math.Min(d, P.FrameT(P.FrameAt((long)(Math.Max(0, room) / c.Speed) + P.Frame / 50))); } if (TrackOf(c) != P.Main) { var t = TrackOf(c); int i = t.Clips.IndexOf(c); if (i + 1 < t.Clips.Count) d = Math.Min(d, t.Clips[i + 1].Start - c.End); } } return d;
        }
        /// <summary>기록 없이 적용만 (끄는 동안 거듭 부른다 → 부르기 전에 원래 값으로 되돌려 둘 것)</summary>
        public void TrimRaw(Clip c, bool head, long d)
        {
            if (d == 0) return; var t = TrackOf(c); long s = c.Start, e = c.End; if (head) c.CutHead(d); else c.CutTail(-d); if (t != P.Main) return; Pack(); if (head) { if (d > 0) ShiftOut(s, s + d); else ShiftIn(s, -d); } else if (d < 0) ShiftOut(e + d, e); else ShiftIn(e, d);
        }
        public void Trim(Clip c, bool head, long d) { d = TrimLimit(c, head, P.Snap(d)); if (d != 0) Do("길이 바꾸기", () => TrimRaw(c, head, d)); }

        // ── 이동 ──
        public List<long> Edges(bool mainOnly = false) { var s = new SortedSet<long> { 0 }; foreach (var t in P.Tracks) if (!mainOnly || t == P.Main) foreach (var c in t.Clips) { s.Add(c.Start); s.Add(c.End); } foreach (var m in P.Markers) s.Add(m.T); return s.ToList(); }
        public void PrevCut() { Seek(Edges(Edition == Edition.Cuts).Where(t => t < _now).DefaultIfEmpty(0).Last()); }
        public void NextCut() { Seek(Edges(Edition == Edition.Cuts).Where(t => t > _now).DefaultIfEmpty(P.Dur).First()); }
        public void Step(int n) { Pause(); Seek(P.FrameT(P.FrameAt(_now) + n), false); }
        public void Marker() { long t = P.Snap(_now); Do("표시", () => { if (P.Markers.RemoveAll(m => Math.Abs(m.T - t) < P.Frame / 2) == 0) { P.Markers.Add(new Marker { T = t }); P.Markers.Sort((a, b) => a.T.CompareTo(b.T)); } }); }

        // ── 조용한 구간 ──
        /// <summary>본편에서 db 보다 조용한 상태가 min 초 넘게 이어지는 구간들 (앞뒤로 pad 초는 남김)</summary>
        public List<KeyValuePair<long, long>> Silences(double db, double min, double pad, Func<bool> cancel = null)
        {
            var r = new List<KeyValuePair<long, long>>(); int th = Math.Max(1, (int)Math.Round(Math.Pow(10, db / 20) * 127)); long run = -1, end = 0;
            void Close(long at) { if (run >= 0 && at - run >= min * En.TPS) { long a = run == 0 ? 0 : P.Snap(run + (long)(pad * En.TPS)), b = at >= P.Main.End ? at : P.Snap(at - (long)(pad * En.TPS)); if (b - a >= P.Frame * 2) r.Add(new KeyValuePair<long, long>(a, b)); } run = -1; }
            foreach (var c in P.Main.Clips)
            {
                if (cancel != null && cancel()) return null; var m = P.MediaOf(c); if (m == null || !c.Timed) { Close(c.Start); continue; } var w = c.Mute ? null : Cache.WaveNow(m, c.AStream); if (w == null) { if (run < 0) run = c.Start; end = c.End; continue; }
                long cell = En.TPS / 100; int i0 = (int)(c.In / cell), i1 = (int)((c.In + c.SrcLen) / cell); for (int i = i0; i < i1; i++) { bool q = i >= w.N || Math.Max(-w.Lo(i), w.Hi(i)) <= th; int k = c.Rev ? i1 - 1 - (i - i0) : i; if (c.Rev) q = k >= w.N || Math.Max(-w.Lo(k), w.Hi(k)) <= th; long at = c.Start + (long)((i - i0) * cell / c.Speed); if (q) { if (run < 0) run = at; } else Close(at); } end = c.End;
            }
            Close(P.Main.End); return r;
        }
        public void RemoveRanges(List<KeyValuePair<long, long>> rs, string what) { if (MainLocked()) return; Do(what, () => { foreach (var r in rs.OrderByDescending(x => x.Key)) CutMain(r.Key, r.Value); }); Seek(Math.Min(_now, P.Dur)); }

        // ── 덧붙임 트랙 (Edits 부터) ──
        /// <summary>겹치지 않는 자리를 찾아 놓는다. 자리가 없으면 새 트랙</summary>
        public Track PutFree(Clip c, long at, Track want = null, string role = "")
        {
            at = Math.Max(0, P.Snap(at)); bool vid = c.Visual; if (c.Type == "title" && role == "sub") { } var ok = (want != null && want != P.Main && want.Video == vid && !want.Lock ? new[] { want } : new Track[0]).Concat(P.Tracks.Where(t => t != P.Main && t.Video == vid && t.Role == role && !t.Lock)); c.Start = at; var tr = ok.FirstOrDefault(t => !t.Over(at, at + c.Dur).Any(x => x != c));
            if (tr == null) { tr = new Track { Id = P.NextId++, Video = vid, Role = role }; int ix = vid ? (role == "sub" ? P.Tracks.Count(t => t.Video) : P.Tracks.FindLastIndex(t => t.Video && t.Role != "sub") + 1) : P.Tracks.Count; P.Tracks.Insert(ix, tr); } tr.Clips.Add(c); tr.Sort(); return tr;
        }

        // ── 무손실 ──
        /// <summary>지금 타임라인을 다시 인코딩하지 않고 이을 수 있는가. 안 되면 까닭</summary>
        public string WhyNotLossless()
        {
            if (P.Main.Clips.Count == 0) return "타임라인이 비어 있습니다."; if (P.Needs() > Edition.Cuts) return "트랙 · 효과 · 속도처럼 화면을 새로 그려야 하는 편집이 들어 있습니다."; var ms = P.Main.Clips.Select(c => P.MediaOf(c)).Distinct().ToList(); if (ms.Any(m => m == null || m.Missing)) return "원본 파일을 찾을 수 없습니다."; if (P.Main.Clips.Any(c => c.Mute)) return "소리를 끈 클립이 있습니다."; if (P.Main.Hide || P.Main.Mute || P.Main.Vol.V != 1 || P.Main.Vol.Animated || P.Main.Pan.V != 0 || P.Main.Pan.Animated || !P.Main.Solo && P.Tracks.Any(t => t.Solo)) return "트랙의 보이기 · 소리 · 음량을 바꿨습니다."; if (P.Master != 1) return "전체 음량을 바꿨습니다."; if (P.Main.Clips.Any(c => c.AStream > 0)) return "다른 소리 줄기를 고른 클립이 있습니다."; if (ms.Any(m => m.H > 0 && Math.Abs(m.W / (double)m.H / (P.W / (double)P.H) - 1) > .015)) return "프로젝트의 화면 비율이 원본과 다릅니다.";
            var a = ms[0]; foreach (var b in ms.Skip(1)) { if (b.VCodec != a.VCodec) return "영상 코덱이 서로 다른 파일이 섞여 있습니다."; if (b.W != a.W || b.H != a.H || b.Rot != a.Rot) return "해상도가 서로 다른 파일이 섞여 있습니다."; if (b.Pix != a.Pix) return "색 형식이 서로 다른 파일이 섞여 있습니다."; if (b.ACodec != a.ACodec || (b.Audio > 0) != (a.Audio > 0)) return "소리 형식이 서로 다른 파일이 섞여 있습니다."; } return null;
        }
        public List<object> LosslessSegs()
        {
            var r = new List<object>(); Clip last = null; foreach (var c in P.Main.Clips) { if (last != null && last.Media == c.Media && Math.Abs(last.In + last.Dur - c.In) < En.TPS / 5000) { var d = (Dictionary<string, object>)r[r.Count - 1]; d["out"] = (double)(c.In + c.Dur); } else r.Add(MiniJson.O("src", P.MediaOf(c).Path, "in", (double)c.In, "out", (double)(c.In + c.Dur))); last = c; } return r;
        }
    }
}
