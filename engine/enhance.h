// 화질 · 프레임 올리기. 그래픽 카드 길: Direct3D 11 계산 셰이더 (2배 신경망 · Lanczos · 움직임 보상). AI 길: CutSmith.AI.dll (Vulkan). 둘 다 회사를 가리지 않는다
#pragma once
#include "en.h"
#include <chrono>
#include "upcheck.h"
#ifdef __linux__
#include <dlfcn.h>
#else
#include "fastnet.h"
#endif
typedef std::shared_ptr<GTex> GP;
inline uint16_t halfOf(float f) { union { float f; uint32_t u; } v{f}; uint32_t s = v.u >> 16 & 0x8000; int e = (int)(v.u >> 23 & 255) - 112; uint32_t m = v.u & 0x7FFFFF; if (e <= 0) return (uint16_t)(e < -10 ? s : s | (m | 0x800000) >> (14 - e)); return (uint16_t)(e >= 31 ? s | 0x7BFF : s | e << 10 | m >> 13); }
inline float halfF(uint16_t h) { int e = h >> 10 & 31, m = h & 1023; return (h & 0x8000 ? -1.f : 1.f) * (e ? std::ldexp(1 + m / 1024.f, e - 15) : std::ldexp(m / 1024.f, -14)); }
struct AiApi
{
    int (*info)(char*, int) = nullptr; void* (*open)(const char*, const char*, int, float, float, float, int, int, int, char*, int) = nullptr; int (*up)(void*, const uint8_t*, int, int, int, uint8_t*, int, char*, int) = nullptr; int (*between)(void*, int64_t, const uint8_t*, int64_t, const uint8_t*, int, int, int, float, uint8_t*, int, double*, const uint8_t*, char*, int) = nullptr; void (*close)(void*) = nullptr; int (*reset)() = nullptr; std::string dir;
    /// 없으면 nullptr (파일이 없거나 Vulkan 이 없는 것과는 다름: 그것은 info 가 [] 로 알린다)
    static AiApi* get()
    {
        static AiApi a; static std::once_flag f; static bool ok = false; std::call_once(f, [] {
#ifdef __linux__
            Dl_info di; if (!dladdr((void*)&AiApi::get, &di)) return; std::string d = di.dli_fname; d = d.substr(0, d.rfind('/')); void* h = dlopen((d + "/libcutsmithai.so").c_str(), RTLD_NOW | RTLD_LOCAL); if (!h) return; auto S = [&](const char* n) { return dlsym(h, n); };
#else
            HMODULE me = nullptr; GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)&AiApi::get, &me); wchar_t w[1024]; GetModuleFileNameW(me, w, 1024); std::wstring p = w; p = p.substr(0, p.rfind(L'\\')); std::string d = utf8(p.c_str()); HMODULE h = LoadLibraryExW((p + L"\\CutSmith.AI.dll").c_str(), nullptr, LOAD_WITH_ALTERED_SEARCH_PATH); if (!h) return; auto S = [&](const char* n) { return (void*)GetProcAddress(h, n); };
#endif
            a.dir = d + SEP_A + "ai"; *(void**)&a.info = S("ai_info"); *(void**)&a.open = S("ai_open"); *(void**)&a.up = S("ai_up"); *(void**)&a.between = S("ai_between"); *(void**)&a.close = S("ai_close"); *(void**)&a.reset = S("ai_reset"); ok = a.info && a.open && a.up && a.between && a.close && a.reset; }); return ok ? &a : nullptr;
    }
#ifdef __linux__
    static constexpr const char* SEP_A = "/";
#else
    static constexpr const char* SEP_A = "\\";
#endif
};
struct Diff { double mean = 0, cell = 0, fine = 0, scene = 0, moving = 0; bool same() const { return mean < 0.35 && fine < 3.0; } };   // 0~255 로. mean: 전체 평균 차이, cell: 32×18 칸 가운데 가장 큰 평균, fine: 4×4 점 묶음 가운데 가장 큰 평균, scene: 칸 평균끼리의 차이, moving: 움직이는 칸의 비율
static Diff cpuDiff(const uint8_t* a, const uint8_t* b, int w, int h, int stride, int by, int step);
struct Enhancer
{
    GpuP g; Compositor* c = nullptr; std::string up, kind, fi, cs_; float clean = .5f, strength = 1, guard = .04f; bool deep = false; void *hUp = nullptr, *hFi = nullptr; int k = 2; double tUp = 0, tFi = 0; double resid = 0, bad = 0; int64_t nUp = 0, nFi = 0, nDoubt = 0; std::vector<uint8_t> ba, bo; int64_t ida = -1, idb = -1; size_t szA = 0;
    ~Enhancer() { if (hUp) AiApi::get()->close(hUp); if (hFi) AiApi::get()->close(hFi); }
    DXGI_FORMAT F() const { return deep ? DXGI_FORMAT_R16G16B16A16_FLOAT : DXGI_FORMAT_B8G8R8A8_UNORM; }
    static double now() { return std::chrono::duration<double>(std::chrono::steady_clock::now().time_since_epoch()).count(); }
    void* openAi(const char* kd, int sc) { auto* a = AiApi::get(); if (!a) { setErr("AI_MISSING"); return nullptr; } unsigned dev = 0;
#ifndef __linux__
        DXGI_ADAPTER_DESC1 d{}; if (g->adapter) g->adapter->GetDesc1(&d); dev = d.DeviceId;
#endif
        char e[256] = ""; void* h = a->open(a->dir.c_str(), kd, sc, clean, strength, guard, deep, g->vendor, dev, e, 256); if (!h) setErr(strstr(e, "missing") ? "AI_MISSING" : strstr(e, "Vulkan") ? "AI_NOGPU" : "AI: %s", e); return h; }
    /// 결과 코드를 사람이 읽을 까닭으로 (C# 에서 옮겨 적는다)
    bool aiErr(int r, const char* e, void*& h) { if (r == -3) { AiApi::get()->close(h); h = nullptr; setErr("AI_LOST"); } else if (r == -2) setErr("AI_MEMORY"); else setErr("AI: %s", e); return false; }
    bool init(GpuP gp, Compositor* comp, const J& o, bool d) { g = gp; c = comp; deep = d; up = o.str("up"); kind = o.str("kind", "natural"); clean = (float)o.num("clean", .5); strength = (float)o.num("strength", 1); guard = (float)o.num("guard", .04); fi = o.str("fi"); keep = (float)o.num("hud", 1); for (auto& x : o["boxes"].a) if (boxes.size() < 32) boxes.push_back((float)x.d); boxes.resize(boxes.size() / 4 * 4); return true; }
    /// 그림을 메모리로. 줄 사이 빈칸 없이
    bool read(GTex& t, std::vector<uint8_t>& o)
    {
        D3D11_TEXTURE2D_DESC d; t.tex[0]->GetDesc(&d); if (d.Format != F() || d.Width != (UINT)t.w || d.Height != (UINT)t.h) { setErr("AI_FORMAT"); return false; }
        int b = deep ? 8 : 4; d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.MiscFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; if (!stg || sd.Width != d.Width || sd.Height != d.Height || sd.Format != d.Format) { stg.Reset(); if (FAILED(g->dev->CreateTexture2D(&d, nullptr, &stg))) { setErr("AI_MEMORY"); return false; } sd = d; }
        std::lock_guard<std::recursive_mutex> l(g->mu); g->ctx->CopyResource(stg.Get(), t.tex[0].Get()); D3D11_MAPPED_SUBRESOURCE m; HRESULT hr = g->ctx->Map(stg.Get(), 0, D3D11_MAP_READ, 0, &m); if (FAILED(hr)) { setErr("AI_LOST"); return false; } o.resize((size_t)d.Width * d.Height * b); for (UINT y = 0; y < d.Height; y++) memcpy(o.data() + (size_t)y * d.Width * b, (uint8_t*)m.pData + (size_t)y * m.RowPitch, (size_t)d.Width * b); g->ctx->Unmap(stg.Get(), 0); return true;
    }
    GP write(const std::vector<uint8_t>& s, int w, int h) { auto t = g->get(0, F(), w, h); if (!t) return nullptr; std::lock_guard<std::recursive_mutex> l(g->mu); g->ctx->UpdateSubresource(t->tex[0].Get(), 0, nullptr, s.data(), w * (deep ? 8 : 4), 0); return t; }
    ComPtr<ID3D11Texture2D> stg; D3D11_TEXTURE2D_DESC sd{};
    GP same(GP t) { D3D11_TEXTURE2D_DESC d; t->tex[0]->GetDesc(&d); return d.Format == F() ? t : nullptr; }
    GP upscale(GP in, int W, int H)
    {
        if (!in) return nullptr; double t0 = now(); GP r = in; double z = std::max(W / (double)in->w, H / (double)in->h); if (up.empty() || z <= 1.001 && (up != "ai" || z < .9 || kind == "faithful")) { if (in->w == W && in->h == H) return in; r = resize(in, W, H); tUp += now() - t0; nUp++; return r; }
        if (up == "ai")
        {
            int want = z > 2.6 && kind != "faithful" ? 4 : 2; if (!hUp) { k = want; hUp = openAi(kind.c_str(), k); if (!hUp) return nullptr; }
            for (int pass = 0; pass < (kind == "faithful" && z > 2.6 ? 2 : 1); pass++) { int w = r->w, h = r->h, b = deep ? 8 : 4; if (!read(*r, ba)) return nullptr; bo.resize((size_t)w * k * h * k * b); char e[256] = ""; int q = AiApi::get()->up(hUp, ba.data(), w * b, w, h, bo.data(), w * k * b, e, 256); if (q == -3) { aiErr(q, e, hUp); AiApi::get()->reset(); hUp = openAi(kind.c_str(), k); if (!hUp) return nullptr; q = AiApi::get()->up(hUp, ba.data(), w * b, w, h, bo.data(), w * k * b, e, 256); } if (q) { aiErr(q, e, hUp); return nullptr; }
                if (!upValid(ba.data(), bo.data(), w, h, k, deep)) {
                    ++nDoubt;
                    r = in;
                    break; // Use the normal final resize from the original frame.
                }
                r = write(bo, w * k, h * k); if (!r) return nullptr; }
        }
#ifndef __linux__
        else { r = net2(r); if (r && z > 2.6) r = net2(r); }
#endif
        if (!r) return nullptr; if (r->w != W || r->h != H) r = resize(r, W, H); tUp += now() - t0; nUp++; return r;
    }
    /// 두 장 사이 (0 < t < 1). 번호가 같으면 이미 올려 둔 것을 다시 쓴다
    GP between(GP a, int64_t ia, GP b, int64_t ib, float t, const Diff& z)
    {
        double t0 = now(); GP r, a0 = a, b0 = b; bool hud = hudOn; if (hud) { a = hudClean(a); b = hudClean(b); if (!a || !b) return nullptr; ia += 1ll << 40; ib += 1ll << 41; }
        if (fi == "ai")
        {
            if (!hFi) { hFi = openAi("between", 0); if (!hFi) return nullptr; ida = idb = -1; } int by = deep ? 8 : 4, w = a->w, h = a->h; if (ida != ia) { if (idb == ia) { fa.swap(fb); ida = ia; idb = -1; } else { if (!read(*a, fa)) return nullptr; ida = ia; } }
            if (idb != ib) { if (!read(*b, fb)) return nullptr; idb = ib; } if (hud && !hudRead(fixed_)) return nullptr; bo.resize((size_t)w * h * by); char e[256] = ""; double rs = 0; int q = AiApi::get()->between(hFi, ia, fa.data(), ib, fb.data(), w * by, w, h, t, bo.data(), w * by, &rs, hud ? fixed_.data() : nullptr, e, 256); if (q == -3) { aiErr(q, e, hFi); AiApi::get()->reset(); hFi = openAi("between", 0); if (!hFi) return nullptr; q = AiApi::get()->between(hFi, ia, fa.data(), ib, fb.data(), w * by, w, h, t, bo.data(), w * by, &rs, hud ? fixed_.data() : nullptr, e, 256); } if (q) { aiErr(q, e, hFi); return nullptr; }
            resid = rs; bad = rs / 40; r = write(bo, w, h);
        }
#ifndef __linux__
        else r = motion(a, ia, b, ib, t);
#endif
        if (!r) return nullptr; static bool dbg = getenv("CS_TIME") != nullptr; if (dbg) fprintf(stderr, "between %lld-%lld %.2f resid %.2f bad %.2f move %.1f %.2f%s\n", (long long)ia, (long long)ib, t, resid, bad, z.mean, z.moving, hud ? " hud" : "");
        if (resid > (fi == "ai" ? 15 : 7.5)) { nDoubt++; r = t < .5f ? a0 : b0; } else if (hud || !boxes.empty()) r = hudBack(a0, b0, r, t);   // 앞뒤가 맞지 않으면 뭉갠 그림을 만드느니 가까운 장면을 그대로 쓴다
        tFi += now() - t0; nFi++; return r;
    }
    std::vector<uint8_t> fa, fb, fixed_;
#include "enhance_gpu.h"
};
