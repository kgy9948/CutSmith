// 같은 창 안에서 바꾸기: 판(Cuts · Edits · Acts)을 바꾸거나 테마 · 언어 · 배율이 달라져도 창은 닫히지 않는다. 자리 · 크기 · 최대화 · 포커스 · 재생이 그대로다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace EditNow
{
    public sealed partial class Ed
    {
        /// <summary>프로젝트는 그대로이고 보이는 것만 달라졌을 때 (엔진에는 넘기지 않아 재생이 끊기지 않는다)</summary>
        public void Redraw() => Changed?.Invoke();
    }
    public sealed partial class MainForm
    {
        /// <summary>설정 창에서 테마 · 언어를 바꾸면 다시 만든 뒤 이 쪽을 연다</summary>
        public static string Reopen; bool _late;
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        /// <summary>시험: 어디서 시간이 갔는지</summary>
        public static string Laps = "";
        /// <summary>판을 바꾼다: 화면의 판들은 모두 E.Edition 을 보고 그리므로 배치와 탭만 다시 맞춘다</summary>
        void ApplyEdition()
        {
            _ed0 = E.Edition; if (IsDisposed) return; if (E.Edition == Edition.Cuts && E.SelClips.Any(c => !E.P.Main.Clips.Contains(c))) E.Select(E.SelClips.Where(E.P.Main.Clips.Contains).Select(c => c.Id).ToArray());   // 보이지 않게 된 클립이 골라진 채 남지 않게
            var foc = ActiveControl; CloseTools(); var sw = System.Diagnostics.Stopwatch.StartNew(); long a = 0, b = 0, c0 = 0; NoFlicker.Freeze(this, () => { SideEdition(); a = sw.ElapsedMilliseconds; E.Redraw(); b = sw.ElapsedMilliseconds; Place(); _ins.Fitted(); c0 = sw.ElapsedMilliseconds; }); Laps = "옆 " + a + " · 판 " + (b - a) + " · 배치 " + (c0 - b) + " · 그리기 " + (sw.ElapsedMilliseconds - c0); if (foc == null || foc.IsDisposed || !foc.Visible) ActiveControl = _tl;
        }
        /// <summary>미리보기 위에 떠 있던 도구를 거둔다 (고친 글은 남기고, 그리던 것은 그만둔다)</summary>
        void CloseTools() { if (_pv.EditBox != null) _pv.EndEdit(true); _pv.Cancel(); _tl.CancelDrag(); _pv.KenP?.End(false); _pv.Pen?.End(false); }
        /// <summary>창은 두고 안에 든 것만 새 테마 · 언어 · 배율로 다시 만든다</summary>
        public bool RebuildHere()
        {
            if (IsDisposed || !IsHandleCreated) return false;
#if LINUX
            if (OwnedForms.Any(f => f.Modal)) { _late = true; return true; }
#else
            if (OwnedForms.Any(f => f.Modal || f is RecForm r && r.Recording || f is NarrForm n && n.Recording)) { _late = true; return true; }   // 내보내기 · 진행 창이 떠 있거나 녹화 중이면 끝난 뒤에
#endif
            _late = false; bool pop = _popF != null; if (pop) PopOut(false); foreach (var f in OwnedForms) if (!f.IsDisposed) f.Close(); var look = _tl.Look; var zoom = _pv.Look; bool said = _note.Visible; string say = _note.Text; CloseTools(); T.DpiScale = T.FormScale(this);
            NoFlicker.Freeze(this, () =>
            {
                SuspendLayout(); var old = Controls.Cast<Control>().ToArray(); var t = T.Cur; BackColor = t.Window; ForeColor = t.Text; Font = t.Font; Padding = new Padding(0, TitleH, 0, 0); var wa = Screen.FromControl(this).WorkingArea; MinimumSize = new Size(Math.Min(T.Dpi(980), wa.Width - 40), Math.Min(T.Dpi(620), wa.Height - 40)); int dark = t.Dark ? 1 : 0; try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
                _fxb = null; LoadLay(); foreach (var c in old) c.Visible = false; Parts(); foreach (var c in old) { Controls.Remove(c); c.Dispose(); } ResumeLayout(false); PlaceTop(); _ins.RailLeft(Lay.Swap); PlaceLeft(); _tl.RowScale = Lay.RowV / 100.0; _tl.RowChanged = v => { Lay.RowV = (int)Math.Round(v * 100); SaveLay(); }; I18n.Apply(this); Place(); _tl.Look = look; _pv.Look = zoom; _pv.Attach(); OnEd(); ActiveControl = _tl;
            });
            if (pop) PopOut(true); if (said) Note(say); if (Kit.GetNum("setup.step", -1) >= 0) BeginInvoke(new Action(Welcome)); else if (Reopen != null) { string p = Reopen; Reopen = null; if (!DevShot.On) BeginInvoke(new Action(() => SettingsDlg(p))); } return true;
        }
        /// <summary>처음 설정 · 되살리기 · 고른 시작</summary>
        void Welcome() { SetupWizard.FirstRun(this); if (IsDisposed || Kit.GetNum("setup.step", -1) >= 0) return; int pick = SetupWizard.Pending; SetupWizard.Pending = 0; AutoSave.Offer(this); if (pick > 0 && !IsDisposed) StartWith(pick); }
    }
}
