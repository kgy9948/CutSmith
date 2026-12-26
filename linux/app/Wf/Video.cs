// 엔진이 그린 미리보기를 컨트롤 자리에. Windows 판은 창 핸들에 바로 그리지만, 여기서는 메모리로 받아 우리 그림에 얹는다
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using SkiaSharp;

namespace System.Windows.Forms
{
    public sealed unsafe class Video
    {
        [DllImport("CutSmith.Engine.dll")] static extern void en_onframe(IntPtr h, delegate* unmanaged<IntPtr, void> f, IntPtr user); [DllImport("CutSmith.Engine.dll")] static extern int en_take(IntPtr h, IntPtr buf, int cap, int* w, int* hh, long* pos);
        static readonly Dictionary<IntPtr, Video> All = new(); static readonly object L = new(); IntPtr _p; Control _c; SKBitmap _b; volatile bool _asked;
        public static void Bind(IntPtr player, IntPtr hwnd, int w, int h) { Video v; lock (L) { if (!All.TryGetValue(player, out v)) All[player] = v = new Video { _p = player }; } var c = hwnd == IntPtr.Zero ? null : Native.Find(hwnd); if (v._c != c) { if (v._c != null) v._c.Picture = null; v._c = c; if (c != null) c.Picture = v; } en_onframe(player, c == null ? null : &Came, player); } public static void Drop(IntPtr player) { lock (L) { if (!All.Remove(player, out var v)) return; en_onframe(player, null, IntPtr.Zero); if (v._c != null) v._c.Picture = null; v._p = IntPtr.Zero; } }
        [UnmanagedCallersOnly] static void Came(IntPtr user) { Video v; lock (L) if (!All.TryGetValue(user, out v)) return; if (v._asked) return; v._asked = true; Dispatcher.UIThread.Post(v.Take, DispatcherPriority.Render); }
        void Take() { _asked = false; Timer.Awake(); if (_p == IntPtr.Zero || _c == null || _c.IsDisposed) return; int w = 0, h = 0; long pos; int n = _b == null ? 0 : _b.ByteCount, r = en_take(_p, _b?.GetPixels() ?? IntPtr.Zero, n, &w, &h, &pos); if (r <= 0 || _b == null || _b.Width != w || _b.Height != h) { if (w < 1 || h < 1) return; _b?.Dispose(); _b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque)); if (en_take(_p, _b.GetPixels(), _b.ByteCount, &w, &h, &pos) <= 0) return; } _b.NotifyPixelsChanged(); _c.Invalidate(); _c.Update(); }
        internal void Paint(SKCanvas c, Size z) { if (_b == null) return; bool same = _b.Width == z.Width && _b.Height == z.Height; using var im = SKImage.FromPixels(_b.PeekPixels()); double k = Math.Min((double)z.Width / _b.Width, (double)z.Height / _b.Height); float w = same ? z.Width : (float)(_b.Width * k), h = same ? z.Height : (float)(_b.Height * k), x = (z.Width - w) / 2, y = (z.Height - h) / 2; if (Math.Abs(w - z.Width) < 3) { x = 0; w = z.Width; } if (Math.Abs(h - z.Height) < 3) { y = 0; h = z.Height; } c.DrawImage(im, new SKRect(0, 0, _b.Width, _b.Height), new SKRect(x, y, x + w, y + h), new SKSamplingOptions(same ? SKFilterMode.Nearest : SKFilterMode.Linear)); }
    }
}
