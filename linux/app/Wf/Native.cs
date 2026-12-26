using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace System.Windows.Forms
{
    /// <summary>엔진(libcutsmith.so)과, 화면 소스가 부르는 몇 안 되는 Win32 이름을 이어 준다</summary>
    public static unsafe class Native
    {
        static IntPtr _h; public static string Dir = Path.Combine(AppContext.BaseDirectory, "engine"); static readonly string[] Ours = { "CutSmith.Engine.dll", "user32.dll", "dwmapi.dll", "uxtheme.dll", "imm32.dll", "kernel32", "kernel32.dll", "wf" };
        [DllImport("wf")] static extern void wf_host(delegate* unmanaged<IntPtr, int, IntPtr, char*, IntPtr> m, delegate* unmanaged<IntPtr, int, int, int, int, uint, int> p); [DllImport("wf")] static extern void wf_key(int k, int down); static bool _ok;
        public static string Why; public static bool Start()
        {
            if (_ok) return true; System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance); NativeLibrary.SetDllImportResolver(typeof(Native).Assembly, (n, a, p) => Ours.Contains(n) ? _h : IntPtr.Zero); try { _h = NativeLibrary.Load(Path.Combine(Dir, OperatingSystem.IsWindows() ? "CutSmith.Engine.dll" : "libcutsmith.so")); if (!OperatingSystem.IsWindows()) wf_host(&Msg, &Pos); return _ok = true; } catch (Exception ex) { Why = ex.Message; return false; }
        }
        public static void Key(Keys k, bool down) { if (_ok && !OperatingSystem.IsWindows()) wf_key((int)(k & Keys.KeyCode), down ? 1 : 0); }
        internal static Control Find(IntPtr h) { Control Go(Control c) { if (c.RawHandle == h) return c; foreach (var k in c.Controls.L) if (Go(k) is { } r) return r; return null; } foreach (var f in Form.All) if (Go(f) is { } r) return r; return null; }
        [UnmanagedCallersOnly] static IntPtr Msg(IntPtr h, int m, IntPtr w, char* l) { try { if (m == 0x7001) { long k = (long)w; Control.ModifierKeys = ((k & 1) != 0 ? Keys.Shift : 0) | ((k & 2) != 0 ? Keys.Control : 0) | ((k & 4) != 0 ? Keys.Alt : 0); return IntPtr.Zero; } if ((m & 0x10000) != 0) { long lp = (long)l; int mm = m & 0xFFFF; var pc = Find(h); if (pc != null) Avalonia.Threading.Dispatcher.UIThread.Post(() => { try { if (!pc.IsDisposed) Fake(pc, mm, (long)w, lp, true); } catch (Exception ex) { Application.Threw(ex); } }); return IntPtr.Zero; } if (m == 0x1501 && l != null) { string s = new string(l); if (Find(h) is TextBox t) t.PlaceholderText = s; else Later.Add((h, s)); } else if (m >= 0xB1 && m < 0x210 && Find(h) is { } c) return (IntPtr)Fake(c, m, (long)w, (long)l); } catch { } return IntPtr.Zero; } /// <summary>화면 시험(UiTest)이 보내는 마우스 · 키 메시지를 진짜 입력과 같은 길로</summary>
        static long Fake(Control c, int m, long w, long l, bool posted = false)
        {
            var v = c.Host; if (v == null) return 0; Timer.Awake(); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF); if (m == 0xB1 && c is TextBoxBase t) { t.Select((int)w, (int)(l < 0 || l > 1 << 30 ? t.TextLength : l) - (int)w); return 0; } if (m is 0x100 && !posted) { c.JustKey((Keys)w | Control.ModifierKeys); return 0; } if (m is 0x100 or 0x104) { if (!Control.KeyDownTo(c, (Keys)w | Control.ModifierKeys, out v.NoText) && c is TextBoxBase tb && (Control.ModifierKeys & (Keys.Control | Keys.Alt)) == 0) { long ch = w is >= 65 and <= 90 ? w + 32 : w is 32 or 13 or 8 ? w : 0; if (w == 46) { if (tb.SelectionLength == 0) tb.Select(tb.SelectionStart, 1); tb.SelectedText = ""; } else if (ch > 0) Fake(c, 0x102, ch, 0); } return 0; } if (m is 0x101 or 0x105) { Control.KeyUpTo(c, (Keys)w); return 0; } if (m == 0x102) { if (c is TextBoxBase b) { if (Control.CharTo(c, (char)w)) { } else if (w == 8) { if (b.SelectionLength == 0 && b.SelectionStart > 0) b.Select(b.SelectionStart - 1, 1); b.SelectedText = ""; } else if (w >= 32 || w == 13) b.SelectedText = w == 13 ? b.Multiline ? "\r\n" : "" : ((char)w).ToString(); } else Control.CharTo(c, (char)w); return 0; }
            var o = c.PointToScreen(new Point(m == 0x20A ? 0 : x, m == 0x20A ? 0 : y)); if (m == 0x20A) { o = new Point(x, y); var q = c.PointToClient(o); Cursor.Pos = o; v.FakeWheel(c, q, (short)(w >> 16)); return 0; } Cursor.Pos = o; v.FakeMouse(c, m, new Point(x, y), (int)w); return 0;
        }
        internal static readonly System.Collections.Generic.List<(IntPtr, string)> Later = new();
        [UnmanagedCallersOnly] static int Pos(IntPtr h, int x, int y, int cx, int cy, uint f) { try { var c = Find(h); if (c != null) c.SetBounds((f & 2) != 0 ? c.Left : x, (f & 2) != 0 ? c.Top : y, (f & 1) != 0 ? c.Width : cx, (f & 1) != 0 ? c.Height : cy); } catch (Exception ex) { Application.Threw(ex, true); } return 1; }
    }
}
