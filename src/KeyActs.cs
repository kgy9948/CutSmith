// 1.10 에서 단축키로 쓸 수 있게 한 편집 기본기: 빈자리 남기는 다듬기 · 이음매 당기기 · 밀기 · 구간과 표시 오가기 · 되풀이 재생 · 원본에서 바로 넣기
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;

namespace EditNow
{
    public sealed partial class Ed
    {
        public bool LoopOn; long _stopAt = -1;
        public void ToggleLoop() { LoopOn = !LoopOn; ApplyLoop(); Say(I18n.T(LoopOn ? (Range(out _, out _) ? "표시한 구간을 되풀이해 재생합니다." : "처음부터 끝까지 되풀이해 재생합니다.") : "되풀이 재생을 껐습니다.")); }
        void ApplyLoop() { if (Player == IntPtr.Zero) return; long a = 0, b = P.Dur; if (LoopOn) Range(out a, out b); En.en_loop(Player, LoopOn ? a : 0, LoopOn ? b : 0); }
        /// <summary>표시한 구간만 재생하고 끝에서 멈춘다</summary>
        public void PlayRange() { if (!Range(out long a, out long b)) { Say(I18n.T("시작 · 끝 표시로 구간을 먼저 정하세요.")); return; } Pause(); Seek(a); Play(); _stopAt = b; }
        public void StepSec(int dir) { Pause(); Seek(_now + dir * En.TPS); }
        /// <summary>지금 선 앞(뒤)을 지우되 뒤를 당기지 않고 빈자리로 둔다</summary>
        public bool TrimGap(bool head) { long at = P.Snap(_now); var t = SelTrackAtNow(at); var c = t.At(at); if (c == null || at <= c.Start || t.Lock) { Say(I18n.T(head ? "지금 선 앞쪽에 지울 부분이 없습니다." : "지금 선 뒤쪽에 지울 부분이 없습니다.")); return false; } Do(head ? "앞 비우기" : "뒤 비우기", () => { if (t == P.Main) BlankMain(head ? c.Start : at, head ? at : c.End); else if (head) c.CutHead(at - c.Start); else c.CutTail(c.End - at); }); Seek(at); return true; }
        /// <summary>고른 클립(없으면 본편)의 가장 가까운 이음매를 지금 선까지 옮긴다. 전체 길이는 그대로</summary>
        public bool RollToNow() { long at = P.Snap(_now); var o = One; var t = o != null && !IsBlank(o) ? TrackOf(o) : P.Main; if (t.Lock) return false; var b = t.Clips.Where((c, i) => i > 0 && t.Clips[i - 1].End == c.Start && c.Start != at).OrderBy(c => Math.Abs(c.Start - at)).FirstOrDefault(); if (b == null || !Roll(b, at - b.Start)) { Say(I18n.T("지금 선까지 옮길 수 있는 이음매가 없습니다.")); return false; } return true; }
        /// <summary>고른 클립을 n 프레임 민다. 본편의 클립은 양옆이 그만큼 늘고 준다</summary>
        public bool Nudge(int n) { var cs = SelClips; if (cs.Count == 0) { Say(I18n.T("클립을 먼저 고르세요.")); return false; } var m = cs.Where(P.Main.Clips.Contains).ToList(); if (m.Count == 1 && cs.Count == 1) return Slide(m[0], n * P.Frame); if (m.Count > 0) { Say(I18n.T("본편의 클립은 하나씩만 밀 수 있습니다.")); return false; } if (cs.Any(c => TrackOf(c).Lock)) return false; if (!MoveTogether(n * P.Frame)) { Say(I18n.T("옆 클립에 막혀 더 밀 수 없습니다.")); return false; } return true; }
        public void MarkRange() { long t = P.Snap(_now); if (P.Cur.A < 0 || P.Cur.B >= 0 || t <= P.Cur.A) { Do("시작 표시", () => { P.Cur.A = t; P.Cur.B = -1; }); Say(I18n.T("구간의 시작을 표시했습니다. 끝에서 한 번 더 누르세요.")); } else MarkOut(); }
        public void MarkClip() { var c = One ?? P.Main.At(P.Snap(_now)); if (c == null) return; Do("구간 표시", () => { P.Cur.A = c.Start; P.Cur.B = c.End; }); }
        public void ClearMark(bool a) => Do("표시 지우기", () => { if (a) P.Cur.A = -1; else P.Cur.B = -1; });
        public void GoMark(bool a) { long t = a ? P.Cur.A : P.Cur.B; if (t >= 0) { Pause(); Seek(t); } }
        public void NextMarker(int dir) { var l = P.Markers.Select(m => m.T).OrderBy(t => t).ToList(); long at = dir > 0 ? l.Where(t => t > _now + P.Frame / 2).DefaultIfEmpty(-1).First() : l.Where(t => t < _now - P.Frame / 2).DefaultIfEmpty(-1).Last(); if (at < 0) { Say(I18n.T("그쪽에는 표시가 없습니다.")); return; } Pause(); Seek(at); }
        public void SelectNow() { long at = P.Snap(_now); var c = P.Main.At(at) ?? P.Tracks.Where(t => !t.Lock).Select(t => t.At(at)).FirstOrDefault(x => x != null); if (c != null) Select(c.Id); }
        public void SelectNext(int dir) { var o = One; var t = o == null ? P.Main : TrackOf(o); if (t.Clips.Count == 0) return; int i = o == null ? t.Clips.IndexOf(t.At(P.Snap(_now)) ?? t.Clips[0]) : t.Clips.IndexOf(o) + dir; if (i < 0 || i >= t.Clips.Count) return; Pause(); Select(t.Clips[i].Id); Seek(t.Clips[i].Start); }
        public void Louder(double db) { var cs = SelClips.Where(c => P.HasAudio(c)).ToList(); if (cs.Count == 0) { Say(I18n.T("소리가 있는 클립을 먼저 고르세요.")); return; } double k = Math.Pow(10, db / 20); Do("음량", () => { foreach (var c in cs) { c.Vol.V = Math.Round(Math.Min(16, c.Vol.V * k), 4); if (c.Vol.K != null) for (int i = 0; i < c.Vol.K.Count; i++) { var f = c.Vol.K[i]; f.V = Math.Round(Math.Min(16, f.V * k), 4); c.Vol.K[i] = f; } } }, "vol1"); if (cs.Count == 1) Say(I18n.F("음량 {0}", Inspector.DbS(Math.Round(Inspector.Db(cs[0].Vol.V), 1)))); }
    }
    public sealed partial class MainForm
    {
        public void SnapKey() { Prefs.Snap = !Prefs.Snap; _bar.Invalidate(); Note(I18n.T(Prefs.Snap ? "자석을 켰습니다. 가장자리에 달라붙습니다." : "자석을 껐습니다.")); }
        /// <summary>1.10 에서 더한 기능. 모르는 이름이면 false</summary>
        bool KeyAct(string id)
        {
            switch (id)
            {
                case "slowrev": E.Play(-.5); break; case "slow": E.Play(.5); break; case "fastrev": E.Play(-4); break; case "fast": E.Play(4); break; case "playrange": E.PlayRange(); break; case "loop": E.ToggleLoop(); break; case "back5": E.Step(-5); break; case "fwd5": E.Step(5); break; case "back10f": E.Step(-10); break; case "fwd10f": E.Step(10); break;
                case "headgap": E.TrimGap(true); break; case "tailgap": E.TrimGap(false); break; case "rolltonow": E.RollToNow(); break; case "nudgel": E.Nudge(-1); break; case "nudger": E.Nudge(1); break; case "nudgel5": E.Nudge(-5); break; case "nudger5": E.Nudge(5); break; case "nudgel10": E.Nudge(-10); break; case "nudger10": E.Nudge(10); break; case "snap": SnapKey(); break;
                case "range": E.MarkRange(); break; case "markclip": E.MarkClip(); break; case "goin": E.GoMark(true); break; case "goout": E.GoMark(false); break; case "clearin": E.ClearMark(true); break; case "clearout": E.ClearMark(false); break; case "rangedel": E.RangeDelete(true); break; case "rangelift": E.RangeDelete(false); break; case "nextmark": E.NextMarker(1); break; case "prevmark": E.NextMarker(-1); break;
                case "srcins": PutPicked(0); break; case "srcover": PutPicked(1); break; case "srcend": PutPicked(2); break; case "srcup": PutPicked(3); break; case "selnone": E.Select(); break; case "selnow": E.SelectNow(); break; case "selprev": E.SelectNext(-1); break; case "selnext": E.SelectNext(1); break; case "unnest": NeedClip(c => { if (c.Type == "seq") E.Unnest(c); }); break; case "detach": NeedClip(c => E.DetachAudio(c)); break; case "volup": E.Louder(1); break; case "voldn": E.Louder(-1); break; case "newseq": E.AddSeq(); break;
                case "keys": SettingsDlg("keys"); break; case "sheet": KeySheetForm.Toggle(this); break; case "handles": _pv.ToggleHandles(); break; case "sideL": ToggleSide(true); break; case "sideR": ToggleSide(false); break; case "lay0": ResetLay(); break; case "popout": PopOut(_popF == null); break; case "ken": _pv.Ken(); break; case "quick": QuickExport(); break; case "history": HistMenu().Show(_bar, new System.Drawing.Point(_bar.Width / 4, _bar.Height)); break; case "gapnow": E.CloseGapHere(); break; case "gaps": CloseGaps(); break; case "cover": DoCover(false); break; case "viewfit": _pv.ViewZoom(_pv.ViewFit ? 1 : 0); break; default: return Act14(id);
            }
            return true;
        }
        /// <summary>미디어 선반에서 고른 원본을 통째로 넣는다. 일부만 쓰려면 원본에서 골라 넣기 창에서 같은 키를 쓴다</summary>
        void PutPicked(int mode) { var ms = _list.Selected; if (ms.Count == 0) { Note(I18n.T("왼쪽 미디어에서 넣을 원본을 먼저 고르세요.")); return; } E.Pause(); foreach (var m in mode == 0 ? Enumerable.Reverse(ms) : ms) { long at = E.Now; E.PutSource(m, 0, m.Kind == "image" ? E.NewClip(m).Dur : m.Dur, mode); if (mode == 0) E.Seek(at); } }
    }
}
