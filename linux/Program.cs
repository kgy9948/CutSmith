// CutSmith 리눅스판의 시작점: 킷이 창 · 명령줄 · 한 번만 켜기를 맡고, 창 안은 Windows 판과 같은 소스(MainForm)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia.Threading;
using NowKit;
using NowKit.UI;
using W = System.Windows.Forms;

namespace CutSmith
{
    static class Program
    {
        [DllImport("libc")] static extern int setenv(string k, string v, int over);
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Contains("--software") || Environment.GetEnvironmentVariable("NOW_SOFTWARE") == "1") try { setenv("CS_CPU", "1", 1); } catch (DllNotFoundException) { }   // 엔진도 그래픽 카드를 쓰지 않게
            W.Native.Start(); W.Application.Log = Kit.Log; NowApp.Single = !a.Any(File.Exists); string[] raw = a;
            return NowApp.Run(a, new AppMeta
            {
                Name = "CutSmith", OldNames = new[] { "EditNow" }, Repo = "kgy9948/CutSmith", Brand = Color.FromArgb(0xB6, 0x27, 0x79), BrandDark = Color.FromArgb(0xE0, 0x6D, 0xAF), DescKo = "지금 선 하나로 자르고 잇는 영상 편집기", DescEn = "Video editor built around the Now line", UpdateKo = "CutSmith 가 닫혔다가 다시 열립니다. 먼저 프로젝트를 저장하고, 내보내기나 자막 만들기가 끝난 뒤에 하세요. 프로젝트 · 프록시 · 받아 둔 음성 모델은 그대로입니다.", UpdateEn = "CutSmith closes and opens again. Save your project first, and wait for exports or caption jobs to finish. Projects, proxies and downloaded speech models stay as they are.", Categories = "AudioVideo;Video;AudioVideoEditing;", Mime = "application/x-cutsmith;", CanAutostart = false, Boot = () => (BootScene.Light, BootScene.Dark, BootScene.Ms, BootScene.Parts),
            }, Window, (cmd, rest) => EditNow.CliApp.Is(cmd) && cmd != "version" && cmd != "help" ? EditNow.CliApp.Run(raw) : null, () => EditNow.CliApp.Run(new[] { "help" }));
        }

        static Avalonia.Controls.Window Window()
        {
            W.Application.Begin(); W.Application.Quit = NowApp.Exit; using (var s = typeof(NowKit.Kit).Assembly.GetManifestResourceStream("app.png")) { var m = new MemoryStream(); s.CopyTo(m); System.Drawing.Icon.SetApp(m.ToArray()); }
            Kit.Dark = () => SystemTheme.Dark; Kit.ApplyTheme(); W.Menus_.Use(() => { var t = NowKitUi.Cur; return new[] { t.Dark ? t.Surface2 : t.Surface, t.Border, t.Text, t.SubText, t.Dark ? Color.FromArgb(0x3A, 0x3D, 0x48) : t.Hover }; });
            W.Outside.Files = Pick; W.Outside.Say = s => _ = Dialogs.Info(NowApp.Main, s); W.Application.ThreadException += (s, e) => { Kit.Log("오류: " + e.Exception); NowKitUi.Error(I18n.T("예상하지 못한 오류가 났습니다.") + "\n\n" + Kit.Why(e.Exception)); }; System.Drawing.Printing.PrintDocument.Out = Kit.Open; NowKitUi.Report = f => _ = Support.BugReport(f?.NativeWin);
#if NOWUITEST
            if (NowApp.Args.Length > 1 && NowApp.Args[0] == "--uitest") { Dispatcher.UIThread.Post(() => { int r = 9; try { r = EditNow.UiTest.Run(NowApp.Args); } catch (Exception ex) { Console.WriteLine("시험이 멈춤: " + ex); } Environment.Exit(r); }, DispatcherPriority.Background); return new Avalonia.Controls.Window { Width = 40, Height = 40, ShowActivated = false }; }
#endif
            var args = NowApp.Args; var main = new EditNow.MainForm(); string file = args.FirstOrDefault(File.Exists); if (file != null) main.Shown += (s, e) => main.BeginInvoke(new Action(() => { if (file.EndsWith(".enow", StringComparison.OrdinalIgnoreCase) || EditNow.Pack.Is(file)) main.OpenFile(Path.GetFullPath(file)); else main.AddOnStart(args.Where(File.Exists).Select(Path.GetFullPath).ToArray()); }));
            bool wait = false; Kit.RebuildRequested += () => { if (wait) return; wait = true; Dispatcher.UIThread.Post(() => { wait = false; I18n.Init(Kit.Get("lang", "auto")); Kit.ApplyTheme(); T.Apply(); main.RebuildHere(); main.NativeWin?.Edge(); }); }; SystemTheme.Changed = () => { if (Kit.Get("theme", "auto") == "auto" && Kit.SystemDark != NowKitUi.Cur.Dark) Kit.RequestRebuild(); };
            var wa = W.Screen.PrimaryScreen.WorkingArea; if (wa.Width < 1500 * main.DeviceDpi / 96 || wa.Height < 850 * main.DeviceDpi / 96) main.WindowState = W.FormWindowState.Maximized;   // 작은 화면(1366×768 노트북)에서는 가득
            var win = main.Prepare(); NowBoot.Over(win, win.Layer);   // 첫 그림부터 덮여 있게, 보이기 전에
            win.Closed += (s, e) => { W.Application.OnExit(); if (Updater.Pending != null && Updater.AutoInstall && !_quit) { _quit = true; Updater.ApplyPending(false); } }; return win;
        }
        static bool _quit;
        static string[] Pick(W.Form f, W.FileDialog d)
        {
            var types = d.Types().Select(t => (t.name, Wide(t.pat))).ToArray(); if (d.FilterIndex > 1 && d.FilterIndex <= types.Length) types = new[] { types[d.FilterIndex - 1] }.Concat(types.Where((_, i) => i != d.FilterIndex - 1)).ToArray(); var w = f?.NativeWin; string dir = Directory.Exists(d.InitialDirectory) ? d.InitialDirectory : null;
            if (d.Kind == 2) { var r = W.Outside.Wait(() => Files.Folder(w, d.Title ?? "폴더 고르기", dir)); return r == null ? null : new[] { r }; } if (d.Kind == 0) return W.Outside.Wait(() => Files.Open(w, d.Title ?? "열기", d.Many, dir, types));
            var s = W.Outside.Wait(() => Files.Save(w, d.Title ?? "저장", d.FileName, dir, types)); if (s == null) return null; string ext = (d.DefaultExt ?? "").TrimStart('.'); if (ext.Length == 0 && types.Length > 0) ext = types[0].Item2.Select(p => p.TrimStart('*', '.')).FirstOrDefault(p => p.Length > 0 && !p.Contains('*')) ?? ""; if (d.AddExtension && ext.Length > 0 && !Path.HasExtension(s)) { s += "." + ext; if (File.Exists(s) && !NowKitUi.Confirm(f, I18n.F("{0} 이(가) 이미 있습니다. 바꿀까요?", Path.GetFileName(s)))) return null; } return new[] { s };
        }
        /// <summary>리눅스의 파일 고르기는 대소문자를 가린다: *.mp4 → *.mp4 · *.MP4</summary>
        static string[] Wide(string[] p) => p.SelectMany(x => new[] { x, x.ToUpperInvariant() }).Distinct().ToArray();
    }
}
