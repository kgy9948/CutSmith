// Windows 판의 화면 소스가 직접 부르는 몇 안 되는 Win32 함수. 뜻이 있는 것은 화면 쪽(linux/app/Wf/Native.cs)에 넘기고 나머지는 "된 셈" 으로
#include <cstdint>
#include <cstddef>
#define X extern "C" __attribute__((visibility("default")))
typedef intptr_t H; typedef H (*Msg)(H h, int m, H w, const char16_t* l); typedef int (*Pos)(H h, int x, int y, int cx, int cy, unsigned f); static Msg gMsg; static Pos gPos; static uint8_t gKey[256];
X void wf_host(Msg m, Pos p) { gMsg = m; gPos = p; } X void wf_key(int k, int down) { gKey[k & 255] = down ? 1 : 0; }
X int SetKeyboardState(const uint8_t* k) { for (int i = 0; i < 256; i++) gKey[i] = k[i] >> 7; if (gMsg) gMsg(0, 0x7001, (k[16] ? 1 : 0) | (k[17] ? 2 : 0) | (k[18] ? 4 : 0), 0); return 1; }
X short GetKeyState(int k) { return gKey[k & 255] ? (short)0x8000 : 0; }
X H SendMessageW(H h, int m, H w, const char16_t* l) { return gMsg ? gMsg(h, m, w, l) : 0; } X H SendMessage(H h, int m, H w, const char16_t* l) { return SendMessageW(h, m, w, l); }
X int PostMessage(H h, int m, H w, H l) { if (gMsg) gMsg(h, m | 0x10000, w, (const char16_t*)l); return 1; }
X H BeginDeferWindowPos(int) { return 1; } X H DeferWindowPos(H d, H h, H, int x, int y, int cx, int cy, unsigned f) { if (gPos) gPos(h, x, y, cx, cy, f); return d; } X int EndDeferWindowPos(H) { return 1; } X int SetWindowPos(H, H, int, int, int, int, unsigned) { return 1; }
X int DwmSetWindowAttribute(H, int, void*, int) { return 0; } X int DwmGetWindowAttribute(H, int, void*, int) { return -1; } X int DwmExtendFrameIntoClientArea(H, void*) { return 0; } X int SetWindowTheme(H, const void*, const void*) { return 0; } X int GetSystemMetrics(int) { return 0; } X int IsZoomed(H) { return 0; } X int IsIconic(H) { return 0; } X H DefWindowProc(H, int, H, H) { return 0; } X unsigned GetDpiForWindow(H) { return 0; } X int GetWindowRect(H, void*) { return 0; } X unsigned ImmGetVirtualKey(H) { return 0; } X unsigned MapVirtualKeyEx(unsigned, unsigned, H) { return 0; } X H GetKeyboardLayout(unsigned) { return 0; } X int PrintWindow(H, H, unsigned) { return 0; } X H LoadLibraryEx(const void*, H, unsigned) { return 1; }
