// 자막 · 제목: 글자는 화면 쪽(C#, Skia)이 그려 준다. 배치와 움직임의 규칙은 Windows 판의 engine/text.cpp 와 같다 (linux/TextDraw.cs)
#include "../../engine/en.h"
typedef int (*TextFn)(const char* json, int W, int H, int measure, int* size, uint8_t** px); static std::atomic<TextFn> gText{nullptr};
extern "C" __declspec(dllexport) void en_text_host(TextFn f) { gText = f; }
extern "C" __declspec(dllexport) uint8_t* en_text_alloc(int n) { return (uint8_t*)malloc(n); }
static std::string js(const TextStyle& s)
{
    char b[900]; snprintf(b, sizeof b, "{\"size\":%.6g,\"color\":%u,\"outline\":%u,\"box\":%u,\"shadow\":%u,\"outlineW\":%.6g,\"shadowD\":%.6g,\"spacing\":%.6g,\"lineH\":%.6g,\"bold\":%d,\"italic\":%d,\"align\":%d,\"boxPad\":%.6g,\"maxW\":%.6g,\"anim\":%d,\"color2\":%u,\"vis\":%d,\"l2\":%.6g,\"prog\":%.6g,\"barW\":%.6g,\"boxR\":%.6g,\"color3\":%u,\"barC\":%u,\"bar\":%d,\"band\":%d,\"fancy\":%d,", s.size, s.color, s.outline, s.box, s.shadow, s.outlineW, s.shadowD, s.spacing, s.lineH, s.bold, s.italic, s.align, s.boxPad, s.maxW, s.anim, s.color2, s.vis, s.l2, s.prog, s.barW, s.boxR, s.color3, s.barC, s.bar, s.band, s.fancy()); return std::string(b) + "\"font\":" + jesc(s.font) + ",\"text\":" + jesc(s.text) + "}";
}
void measureText(const TextStyle& s, int H, int W, int* size) { size[0] = size[1] = 0; if (auto f = gText.load()) { uint8_t* p = nullptr; f(js(s).c_str(), W, H, 1, size, &p); } }
FrameP renderText(Gpu& gpu, const TextStyle& s, int H, int W) { auto f = gText.load(); if (!f) return nullptr; int z[2] = {0, 0}; uint8_t* p = nullptr; if (f(js(s).c_str(), W, H, 0, z, &p) != 0 || !p) return nullptr; auto r = loadRgba(gpu, p, z[0] * 4, z[0], z[1], true); free(p); return r; }
