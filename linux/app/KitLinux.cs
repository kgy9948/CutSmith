global using NowKit.Wf;
// 킷(리눅스)의 알맹이(../Kit/Core) 위에, Windows 판의 화면 소스가 기대하는 나머지 이름들
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit.UI;

namespace NowKit
{
    public interface IRebuildHere { bool RebuildHere(); } public interface IUpdateHost { string UpdateBlock { get; } void QuitForUpdate(); }
    public sealed class AutoStartSpec { } public sealed class AutoState { } static class AutoStart { public static AutoState Demo; public static void Edit(Form f, AutoState s) { } }
    public sealed partial class AppMeta { public AutoStartSpec Auto; }
    public static partial class Kit
    {
        public static bool Portable => false; public static bool Relaunching; public static bool SystemDark => Dark(); public static Func<bool> Dark = () => false;
        public static string[] ThemeChoices => new[] { "auto", "light", "dark" }; public static string ThemeLabel(string k) => k == "auto" ? "자동 (시스템을 따라감)" : k == "light" ? "심플 라이트" : k == "dark" ? "심플 다크" : k;
        public static void ApplyTheme()
        {
            string p = Get("theme", "auto"); var t = (p == "light" || p == "dark" ? Theme.All[p == "light" ? 0 : 1] : SystemDark ? Theme.All[1] : Theme.All[0]).Clone(); bool own = !Meta.BrandDark.IsEmpty; var c = own && t.Dark ? Meta.BrandDark : Meta.Brand;
            t.Accent = own ? c : t.Dark ? Mix(c, Color.White, 0.08) : Mix(c, Color.Black, 0.06); t.AccentHover = Mix(t.Accent, Color.White, 0.12); t.SidebarSel = t.Dark ? t.SidebarSel : Mix(c, Color.White, 0.88); t.SidebarSelText = t.Dark ? Color.White : Mix(c, Color.Black, 0.15); t.AccentText = own ? t.Dark ? Color.FromArgb(0x10, 0x11, 0x14) : Color.White : Luma(t.Accent) > 0.62 ? Color.Black : Color.White; T.Cur = t;
        }
        public static bool SingleInstance() => true; public static bool RelaunchElevated(string a, bool w = false) => false;
    }
    public static partial class I18n
    {
        static readonly ConditionalWeakTable<object, object> Hooked = new(); [ThreadStatic] static bool _busy;
        public static void Apply(Control c) { if (!En || c == null || Hooked.TryGetValue(c, out _)) return; Hooked.Add(c, null); Fix(c); c.TextChanged += (s, e) => Fix((Control)s); c.ControlAdded += (s, e) => Apply(e.Control); if (c.ContextMenuStrip != null) Apply(c.ContextMenuStrip); if (c is ToolStrip ts) HookStrip(ts); foreach (Control k in c.Controls) Apply(k); }
        static void Fix(Control c) { if (_busy || c is TextBoxBase || c is ToolStrip) return; string t = c.Text; if (string.IsNullOrEmpty(t) || !Hangul.IsMatch(t)) return; string n = T(t); if (n == t) return; _busy = true; try { c.Text = n; } finally { _busy = false; } }
        public static void HookStrip(ToolStrip ts) { if (!En || ts == null) return; if (!Hooked.TryGetValue(ts, out _)) Hooked.Add(ts, null); Items(ts.Items); if (ts is ToolStripDropDown dd) dd.Opening += (s, e) => Items(((ToolStrip)s).Items); }
        static void Items(ToolStripItemCollection l) { foreach (ToolStripItem i in l) { if (!string.IsNullOrEmpty(i.Text) && Hangul.IsMatch(i.Text)) i.Text = T(i.Text); if (!string.IsNullOrEmpty(i.ToolTipText) && Hangul.IsMatch(i.ToolTipText)) i.ToolTipText = T(i.ToolTipText); if (i is ToolStripDropDownItem d && d.HasDropDownItems) Items(d.DropDownItems); } }
    }
    public static partial class Support { public static Action<Form> Report; public static void BugReport(Form f) => Report?.Invoke(f); public static Control Buttons(Form f) { var r = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = Padding.Empty }; var b = new TButton("문제 신고", BtnKind.Normal, "\uE783"); b.Click += (s, e) => BugReport(f); r.Controls.Add(b); return r; } }
}
namespace NowKit
{
    /// <summary>Windows 판의 깜빡임 막기: 리눅스에서는 창 하나를 한 번에 그리므로 그냥 부른다</summary>
    public static class NoFlicker { public static void Freeze(Control c, Action a, Form f = null) => a(); public static void CloakUntilPainted(Form f) { } public static void CurtainUp(Form f) { } public static void ShowSmooth(Form f, Action a) => a(); public static void WhenRevealed(Form f, Action a) => f.BeginInvoke(a); public static void HideForGood(Form f) { } public static void KeepTrayIcon() { } }
    static class DevFlicker { public static bool OnScreen; public static void Run(string dir, string[] only, Func<Form> make) { } }
}
namespace NowKit.UI
{
    /// <summary>부팅 애니메이션은 바깥(리눅스 킷의 BootCover)이 창 위에 얹는다</summary>
    public static class NowBoot { public static Func<bool> Load, Quiet; public static Action<bool> Save; public static Action<Form> Cover; public static bool Available => Kit.Meta.Boot != null; public static bool Wanted { get => Kit.GetBool("boot.anim", true); set => Kit.Set("boot.anim", value); } static bool _done; public static void Play(Form f) { if (_done) return; _done = true; Cover?.Invoke(f); } }
}
namespace NowKit
{
    /// <summary>업데이트: 확인 · 받기 · 갈아 끼우기는 리눅스 킷이, 창은 여기서</summary>
    public sealed class UpdateForm : ThemedForm
    {
        readonly ThemedForm _main; readonly Label _head, _sub, _st; readonly TextBox _notes; readonly TProgress _bar; readonly TButton _go, _skip, _close; readonly CancellationTokenSource _cts = new(); ReleaseInfo _r; bool _work; static UpdateForm _open;
        public static void Open(ThemedForm main) { if (_open != null && !_open.IsDisposed) { _open.Activate(); return; } using var f = new UpdateForm(main, null); _open = f; try { f.ShowDialog(main); } finally { _open = null; } }
        public UpdateForm(ThemedForm main, ReleaseInfo demo)
        {
            _main = main; T.DpiScale = T.FormScale(this); var t = T.Cur; Text = I18n.T("업데이트"); ShowMinMax = false; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true; var wa = Screen.FromControl(main ?? (Control)this).WorkingArea; ClientSize = new Size(T.Dpi(560), Math.Min(T.Dpi(470), wa.Height - 40)); Padding = new Padding(T.Dpi(22), TitleH + T.Dpi(8), T.Dpi(22), T.Dpi(16));
            var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, BackColor = t.Window, WrapContents = false }; _go = new TButton("지금 업데이트", BtnKind.Primary) { Enabled = false }; _skip = new TButton("이 버전 건너뛰기") { Enabled = false }; _close = new TButton("닫기"); row.Controls.Add(_go); row.Controls.Add(_close); row.Controls.Add(_skip);
            _bar = new TProgress(200) { Dock = DockStyle.Bottom, Visible = false }; _st = new Label { Dock = DockStyle.Bottom, AutoSize = false, Height = T.Fh(44), ForeColor = t.SubText, BackColor = t.Window, Font = t.Small }; _notes = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = t.Window, ForeColor = t.Text, Font = t.Font }; _sub = new Label { Dock = DockStyle.Top, AutoSize = false, Height = T.Fh(46), ForeColor = t.SubText, BackColor = t.Window, Font = t.Small, Text = I18n.En ? Kit.Meta.UpdateEn : Kit.Meta.UpdateKo }; _head = new Label { Dock = DockStyle.Top, AutoSize = false, Height = T.Fh(34), ForeColor = t.Text, BackColor = t.Window, Font = t.Header, Text = I18n.T("새 버전이 있는지 보는 중…") };
            Controls.Add(_notes); Controls.Add(_sub); Controls.Add(_head); Controls.Add(_st); Controls.Add(_bar); Controls.Add(row); _close.Click += (s, e) => Close(); _skip.Click += (s, e) => { Updater.Skip(_r); Close(); }; _go.Click += async (s, e) => await Go(); KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); }; FormClosing += (s, e) => _cts.Cancel(); Shown += async (s, e) => { if (demo != null) Fill(demo); else await Look(); };
        }
        async Task Look() { try { var r = await Updater.LatestAsync(Kit.Meta.Repo, Kit.Meta.AssetPrefix ?? Kit.Meta.Name, Updater.AssetPattern); if (IsDisposed) return; if (r?.Ver == null) { _head.Text = I18n.T("새 버전을 확인하지 못했습니다"); _st.Text = Kit.Why(new Exception(r?.Error ?? Updater.LastError ?? "")); return; } if (r.Ver <= Updater.Current || r.Match(Updater.AssetPattern) == null) { _head.Text = I18n.F("최신 버전입니다 (v{0})", Kit.Version); _sub.Text = ""; return; } Fill(r); } catch (Exception ex) { if (IsDisposed) return; _head.Text = I18n.T("새 버전을 확인하지 못했습니다"); _st.Text = Kit.Why(ex); } }
        void Fill(ReleaseInfo r) { _r = r; _head.Text = I18n.F("새 버전 v{0}", r.VerText); _notes.Text = Plain(r.Notes ?? "").Replace("\n", "\r\n"); string b = (_main as IUpdateHost)?.UpdateBlock; _go.Enabled = b == null; _skip.Enabled = true; if (b != null) _st.Text = I18n.T(b); else if (Updater.IsPackage) _st.Text = I18n.T("꾸러미로 설치돼 있어 암호를 묻는 창이 나옵니다."); }
        /// <summary>변경 내역에서 지금 언어의 부분만, 표시 없이</summary>
        static string Plain(string md) { var p = Regex.Split(md.Replace("\r", ""), @"\n-{3,}\n"); if (p.Length > 1) md = I18n.En ? p[1] : p[0]; return Regex.Replace(Regex.Replace(md, @"(?m)^#+\s*", ""), @"\*\*|`", "").Trim(); }
        async Task Go()
        {
            if (_work || _r == null) return; _work = true; _go.Enabled = _skip.Enabled = false; _bar.Visible = true; try { if (Updater.Pending?.Ver != _r.Ver || Updater.PendingFile == null) { _st.Text = I18n.T("받는 중…"); var pr = new Cli.Direct(v => { try { BeginInvoke(new Action(() => _bar.Value = v)); } catch { } }); await Updater.FetchAsync(_r, pr, _cts.Token); } if (IsDisposed) return; _st.Text = I18n.T("설치하는 중…"); string er = await Updater.InstallAsync(() => BeginInvoke(new Action(() => { Close(); (_main as IUpdateHost)?.QuitForUpdate(); }))); if (er != null && !IsDisposed) { _st.Text = I18n.T(er) + (Updater.PackageCommand is { } c && !Updater.CanElevate ? "\n" + c : ""); _go.Enabled = true; } }
            catch (OperationCanceledException) { } catch (Exception ex) { Kit.Log("업데이트: " + ex); if (!IsDisposed) { _st.Text = Kit.Why(ex); _go.Enabled = true; } } _work = false; if (!IsDisposed) _bar.Visible = false;
        }
    }
}
/// <summary>바깥(리눅스 킷의 이름이 같은 것과 헷갈리는 곳)에서 앱의 테마 · 대화 상자에 닿는 길</summary>
public static class NowKitUi { public static Action<Form> Report { set => NowKit.Support.Report = value; } public static Theme Cur => T.Cur; public static void Error(string s) => NowKit.Wf.Dialogs.Error(null, s); public static bool Confirm(Form f, string s) => NowKit.Wf.Dialogs.Confirm(f, s, "바꾸기"); public static Action<Form> Cover { set => NowBoot.Cover = value; } }
