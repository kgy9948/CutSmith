// 미리보기 재생기와 C API
#include "en.h"
#ifdef __linux__
#include <dlfcn.h>
#include <time.h>
#else
#include <audioclient.h>
#include <mmdeviceapi.h>
#include <timeapi.h>
#include <psapi.h>
#pragma comment(lib, "winmm.lib")
#pragma comment(lib, "avcodec.lib")
#pragma comment(lib, "avformat.lib")
#pragma comment(lib, "avutil.lib")
#pragma comment(lib, "avfilter.lib")
#pragma comment(lib, "swresample.lib")
#pragma comment(lib, "swscale.lib")
#endif
#define API extern "C" __declspec(dllexport)
#ifdef __linux__
static double qpc() { timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec + t.tv_nsec / 1e9; }
#else
static double qpc() { static LARGE_INTEGER f = [] { LARGE_INTEGER x; QueryPerformanceFrequency(&x); return x; }(); LARGE_INTEGER c; QueryPerformanceCounter(&c); return (double)c.QuadPart / f.QuadPart; }
#endif
#ifndef __linux__
typedef ComPtr<IDXGISwapChain1> SwapP;
#else
struct SwapP {};
#endif
struct State { int playing, hw, warp, renderW, renderH, dropped; int64_t pos; float fps, l, r; int64_t vram; int readers; };
struct Player
{
    GpuP gpu; Compositor comp; Mixer mix; SwapP sc; HWND hwnd = nullptr; std::atomic<int> winW{0}, winH{0}; int scW = 0, scH = 0; std::atomic<uint32_t> back{0xFF101014};
    std::mutex mu; std::condition_variable cv; TLP tl = std::make_shared<Timeline>(); std::atomic<bool> quit{false}, playing{false}, dirty{false}, aRun{false}, aFlush{false}; std::atomic<int64_t> pos{0}; double rate = 1, quality = 1; tick loopA = 0, loopB = 0; float outVol = 1; bool backDir = false; std::atomic<int> epoch{0};
    std::atomic<double> clkBase{0}; std::atomic<int64_t> clkTick{0}; std::atomic<bool> clkOn{false}; std::thread thR, thA, thP; std::atomic<int> dropped{0}, rw{0}, rh{0}; std::atomic<float> fps{0}; std::atomic<int64_t> prepAt{-1}; std::condition_variable cvP; std::mutex muP; std::string devId; std::atomic<bool> devDirty{false};
    // 선을 옮기는 동안: 30 ms 안에 줄 수 있는 그림(훑기 파일이 있으면 그 장)을 먼저 보이고, 잠깐 멈추면 원본의 그 장으로 바꾼다. 새 자리가 오면 하던 것은 그만둔다
    int mv = 0; bool keepOld = false, wasSmall = false, wasRough = false, small1 = false; Lim lm, pl; int stage = 0; std::atomic<bool> settled{false}; std::atomic<int64_t> settleAt{-1}; const Lim* lmUse = nullptr; std::atomic<int> gen{0}; double exactAt = 0; std::atomic<int64_t> shPos{-1}; std::atomic<int> shN{0}, shKind{0}; std::atomic<double> shAt{0};
    std::shared_ptr<GTex> compose(const Timeline& t, tick at, int w, int h) { std::lock_guard<std::mutex> l(muComp); comp.backHint = backDir; comp.moving = mv; comp.lim = lmUse; comp.rough = comp.mini = false; auto g = comp.render(t, at, w, h); comp.moving = 0; comp.lim = nullptr; wasRough = comp.rough; wasSmall = comp.mini; return g; }
    void shown(tick at) { shKind = wasSmall ? 2 : wasRough ? 1 : 0; shAt = qpc(); shPos = at; shN++; }
    std::mutex muComp;   // comp 는 렌더 스레드와 스냅샷이 나눠 쓴다
    bool init(const J& o)
    {
        gpu = Gpu::create(gOpts.adapter, o.b("warp")); if (!gpu) return false; gpu->poolCap = std::max<size_t>(64u << 20, gOpts.frameCache / 4); comp.fxDir = o.str("fxDir"); comp.cacheDir = o.str("cacheDir"); if (!comp.init(gpu)) return false; thR = std::thread([this] { renderLoop(); }); thA = std::thread([this] { audioLoop(); }); thP = std::thread([this] { prepLoop(); }); return true;
    }
    ~Player() { quit = true; cv.notify_all(); cvP.notify_all(); if (thR.joinable()) thR.join(); if (thA.joinable()) thA.join(); if (thP.joinable()) thP.join(); }
    tick clock() { if (!clkOn) return clkTick; return clkTick + (tick)((qpc() - clkBase) * rate * TPS); }
    void prepLoop() { while (!quit) { std::unique_lock<std::mutex> l(muP); cvP.wait_for(l, std::chrono::milliseconds(300), [&] { return quit || prepAt >= 0 || settleAt >= 0; }); if (quit) break; int g = gen; tick st = settleAt.exchange(-1), t = prepAt.exchange(-1); l.unlock(); if (st >= 0) { TLP c; { std::lock_guard<std::mutex> q(mu); c = tl; } Lim sl{0, 1e300, &gen, g, true}; gLive++; comp.settle(*c, st, backDir, &sl, 0); gLive--; if (g == gen) { { std::lock_guard<std::mutex> q(mu); settled = true; } cv.notify_all(); } } if (t < 0) continue; TLP cur; { std::lock_guard<std::mutex> g(mu); cur = tl; } pl = Lim{0, 1e300, playing ? nullptr : &gen, g}; comp.prepLim = &pl; comp.prepare(*cur, t, playing && rate > 0); } }
#ifdef __linux__
#include "../linux/engine/player.h"
#else
    void ensureSc()
    {
        int w = winW, h = winH; if (!hwnd || w < 2 || h < 2) return; if (sc && w == scW && h == scH) return; std::lock_guard<std::recursive_mutex> g(gpu->mu); gpu->ctx->ClearState(); HRESULT hr;
        if (sc) { hr = sc->ResizeBuffers(2, w, h, DXGI_FORMAT_UNKNOWN, 0); if (FAILED(hr)) { logf("ResizeBuffers %s", hrStr(hr).c_str()); sc.Reset(); } }
        if (!sc) { ComPtr<IDXGIDevice> dd; gpu->dev.As(&dd); ComPtr<IDXGIAdapter> ad; dd->GetAdapter(&ad); ComPtr<IDXGIFactory2> f; ad->GetParent(IID_PPV_ARGS(&f)); DXGI_SWAP_CHAIN_DESC1 d{}; d.Width = w; d.Height = h; d.Format = DXGI_FORMAT_B8G8R8A8_UNORM; d.SampleDesc.Count = 1; d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT; d.BufferCount = 2; d.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD; d.Scaling = DXGI_SCALING_NONE; hr = f->CreateSwapChainForHwnd(gpu->dev.Get(), hwnd, &d, nullptr, nullptr, &sc); if (FAILED(hr)) { d.SwapEffect = DXGI_SWAP_EFFECT_DISCARD; d.Scaling = DXGI_SCALING_STRETCH; d.BufferCount = 1; hr = f->CreateSwapChainForHwnd(gpu->dev.Get(), hwnd, &d, nullptr, nullptr, &sc); } if (FAILED(hr)) { setErr("스왑 체인 %s", hrStr(hr).c_str()); return; } f->MakeWindowAssociation(hwnd, DXGI_MWA_NO_ALT_ENTER | DXGI_MWA_NO_WINDOW_CHANGES); }
        scW = w; scH = h;
    }
    void draw(const Timeline& t, tick at)
    {
        ensureSc(); if (!sc) return; double k = std::min((double)scW / t.w, (double)scH / t.h); int vw = std::max(2, (int)std::lround(t.w * k)), vh = std::max(2, (int)std::lround(t.h * k)); double q = quality <= 0 ? 1 : quality; int w = std::max(16, (int)std::lround(std::min(vw, t.w) * q)) & ~1, h = std::max(16, (int)std::lround(std::min(vh, t.h) * q)) & ~1;
        auto g = compose(t, at, w, h); rw = w; rh = h; if (wasRough && keepOld) return; ComPtr<ID3D11Texture2D> bb; { std::lock_guard<std::recursive_mutex> l(gpu->mu); if (FAILED(sc->GetBuffer(0, IID_PPV_ARGS(&bb)))) return; } ComPtr<ID3D11RenderTargetView> rt; gpu->dev->CreateRenderTargetView(bb.Get(), nullptr, &rt); RECT r{(scW - vw) / 2, (scH - vh) / 2, (scW - vw) / 2 + vw, (scH - vh) / 2 + vh}; if (g) comp.copyTo(*g, rt.Get(), scW, scH, r, back);
        std::lock_guard<std::recursive_mutex> l(gpu->mu); HRESULT hr = sc->Present(0, 0); if (hr == DXGI_ERROR_DEVICE_REMOVED || hr == DXGI_ERROR_DEVICE_RESET) logf("GPU 장치가 사라짐 %s", hrStr(gpu->dev->GetDeviceRemovedReason()).c_str()); shown(at);
    }
#endif
    void renderLoop()
    {
#ifdef __linux__
        int64_t last = -1; double fT = qpc(); int fN = 0; bool was = false;
#else
        CoInitializeEx(nullptr, COINIT_MULTITHREADED); timeBeginPeriod(1); SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_ABOVE_NORMAL); int64_t last = -1; double fT = qpc(); int fN = 0; bool was = false;
#endif
        while (!quit)
        {
            TLP t; { std::unique_lock<std::mutex> l(mu); if (!playing && !dirty && !settled) { was = false; fps = 0; auto go = [&] { return quit || playing || dirty || settled; }; if (exactAt > 0) cv.wait_for(l, std::chrono::duration<double>(std::max(0.0, exactAt - nowS())), go); else cv.wait(l, go); } if (quit) break; t = tl; }
            if (playing)
            {
                if (!was) { was = true; last = -1; fT = qpc(); fN = 0; } tick c = clock(); if (loopB > loopA && c >= loopB) { seekPlay(loopA); last = -1; continue; }
                if (rate > 0 ? c >= t->dur : c <= 0) { playing = false; aRun = false; clkOn = false; pos = rate > 0 ? std::max<tick>(0, t->dur - t->frameT(1)) : 0; clkTick = pos.load(); dirty = true; continue; }
                int64_t n = t->frameAt(c + TPS / 2000); if (n == last && !dirty) { double w = sec(t->frameT(n + 1) - c) / std::max(0.05, std::fabs(rate)); Sleep((DWORD)std::max(1.0, std::min(8.0, w * 1000 - 1))); continue; }
                if (last >= 0 && rate > 0 && n > last + 1) dropped += (int)(n - last - 1); last = n; dirty = settled = false; stage = 0; exactAt = 0; pos = t->frameT(n); backDir = rate < 0; mv = rate > 0 ? 2 : 0; lmUse = nullptr; keepOld = false; draw(*t, pos); prepAt = pos.load(); cvP.notify_one(); fN++; double q = qpc(); if (q - fT > 0.5) { fps = (float)(fN / (q - fT)); fT = q; fN = 0; }
            }
            else
            {
                double n0 = nowS(); gLive++; bool go = dirty, redo = false; if (go) { dirty = false; settled = false; } else if (settled) { settled = false; redo = true; } int g = gen; tick at = pos;   // 표시를 먼저 내리고 자리를 읽는다 (그 사이에 온 자리를 놓치지 않게)
                if (go || redo) { mv = 1; keepOld = redo; lm = Lim{0, n0 + 0.03}; lmUse = &lm; draw(*t, at); if (!wasRough) { stage = 0; exactAt = 0; } else if (redo) { stage = 3; exactAt = n0; } else { small1 = wasSmall; stage = small1 ? 1 : 3; exactAt = nowS() + (small1 ? 0.045 : 0); } }
                else if (stage == 1) { stage = 2; settleAt = at; cvP.notify_one(); exactAt = nowS() + 4; }   // 정확한 장은 다른 스레드가 푼다. 그동안 새 자리가 오면 작은 그림으로 바로 답한다
                else { mv = 0; keepOld = small1; lm = Lim{n0 + 0.04, 1e300, &gen, g, keepOld}; lmUse = &lm; draw(*t, at); exactAt = wasRough ? nowS() + (dirty ? 0 : 0.01) : 0; }
                gLive--; if (!exactAt) { prepAt = at; cvP.notify_one(); }
            }
        }
#ifndef __linux__
        timeEndPeriod(1); CoUninitialize();
#endif
    }
    void seekPlay(tick t) { clkTick = t; pos = t; clkOn = false; aFlush = true; epoch++; if (std::fabs(rate - 1) > 1e-6 || !aRun) { clkBase = qpc(); clkOn = true; } }
    // ── 소리 출력. 재생 시계는 소리 장치의 시계를 따른다 ──
#ifndef __linux__
    void audioLoop()
    {
        CoInitializeEx(nullptr, COINIT_MULTITHREADED); std::vector<float> buf(4800 * 2);
        while (!quit)
        {
            if (!aRun) { std::unique_lock<std::mutex> l(mu); cv.wait_for(l, std::chrono::milliseconds(200), [&] { return quit || aRun; }); if (!aRun) continue; }
            ComPtr<IMMDeviceEnumerator> en; ComPtr<IMMDevice> dv; ComPtr<IAudioClient> ac; ComPtr<IAudioRenderClient> rc; ComPtr<IAudioClock> ck; UINT32 bf = 0; UINT64 fr = 1; HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&en));
            std::string want; { std::lock_guard<std::mutex> l(mu); want = devId; } devDirty = false; if (SUCCEEDED(hr) && !want.empty()) en->GetDevice(wide(want).c_str(), &dv); if (dv) { DWORD ds = 0; if (FAILED(dv->GetState(&ds)) || ds != DEVICE_STATE_ACTIVE) dv.Reset(); } if (SUCCEEDED(hr) && !dv) hr = en->GetDefaultAudioEndpoint(eRender, eConsole, &dv); if (SUCCEEDED(hr)) hr = dv->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, (void**)ac.GetAddressOf()); WAVEFORMATEX wf{WAVE_FORMAT_IEEE_FLOAT, 2, SR, SR * 8, 8, 32, 0};
            if (SUCCEEDED(hr)) hr = ac->Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY, 1500000, 0, &wf, nullptr); if (SUCCEEDED(hr)) hr = ac->GetBufferSize(&bf); if (SUCCEEDED(hr)) hr = ac->GetService(IID_PPV_ARGS(&rc)); if (SUCCEEDED(hr)) hr = ac->GetService(IID_PPV_ARGS(&ck)); if (SUCCEEDED(hr)) ck->GetFrequency(&fr);
            if (FAILED(hr)) { logf("소리 장치 없음 %s", hrStr(hr).c_str()); if (!clkOn) { clkBase = qpc(); clkOn = true; } for (int i = 0; i < 20 && aRun && !quit; i++) Sleep(50); continue; }
            bool started = false; int64_t s = 0, s0 = 0; UINT64 p0 = 0; double t0 = 0; int ep = -1; bool lost = false;
            while (!quit && aRun && !lost)
            {
                if (devDirty) { lost = true; break; } if (ep != epoch) { ep = epoch; if (started) { ac->Stop(); ac->Reset(); } started = false; s = s0 = clkTick / TPSMP; aFlush = false; p0 = 0; }
                TLP t; { std::lock_guard<std::mutex> l(mu); t = tl; } UINT32 pad = 0; if (FAILED(ac->GetCurrentPadding(&pad))) { lost = true; break; } UINT32 room = bf - pad; bool wrote = false;
                while (room >= 480 && aRun && ep == epoch) { UINT32 n = std::min<UINT32>(room, 960); mix.render(*t, s, n, buf.data()); float v = outVol; if (v != 1) for (UINT32 i = 0; i < n * 2; i++) buf[i] *= v; BYTE* d; if (FAILED(rc->GetBuffer(n, &d))) { lost = true; break; } memcpy(d, buf.data(), (size_t)n * 8); rc->ReleaseBuffer(n, 0); s += n; room -= n; wrote = true; }
                if (!started && ep == epoch) { t0 = qpc(); if (FAILED(ac->Start())) lost = true; started = true; }
                UINT64 p = 0, q = 0; if (ep == epoch && SUCCEEDED(ck->GetPosition(&p, &q)) && p > 0) 
                {
                    // 곧바로 멈췄다 다시 틀면 장치가 잠깐 앞 재생의 위치를 그대로 알려 준다: 튼 지 지난 시간보다 더 들려줬을 수는 없으므로 믿지 않고 기다린다
                    double now = qpc(), el = now - t0, at = q / 1e7, played = (double)(p - p0) / fr; if (at > now + 0.01 || at < now - 0.5) at = now; if (played > el + 0.05) { if (el > 0.15) p0 = p - std::min<UINT64>(p, (UINT64)(el * fr)); } else { clkTick = s0 * TPSMP; clkBase = at - played; clkOn = true; }
                } (void)wrote; Sleep(10);
            }
            ac->Stop(); if (lost) logf("소리 장치 바뀜 → 다시 연결"); if (lost && aRun) { clkTick = clock(); clkBase = qpc(); epoch++; }
        }
        CoUninitialize();
    }
#endif
    void play(double r) { std::lock_guard<std::mutex> l(mu); if (playing) stopLocked(); rate = r; tick p = pos; if (r > 0 && p >= tl->dur - tl->frameT(1)) p = 0; if (r < 0 && p <= 0) return; if (tl->dur <= 0) return; clkTick = p; pos = p; clkOn = false; epoch++; if (std::fabs(r - 1) < 1e-6) aRun = true; else { clkBase = qpc(); clkOn = true; } gen++; playing = true; cv.notify_all(); }
    void stopLocked() { if (!playing) return; playing = false; dirty = true; aRun = false; clkOn = false; clkTick = pos.load(); mix.mL = mix.mR = 0; }
    void pause() { std::lock_guard<std::mutex> l(mu); stopLocked(); }
    void seek(tick t) { std::lock_guard<std::mutex> l(mu); t = std::max<tick>(0, std::min(t, tl->dur)); gen++; if (playing) seekPlay(t); else { backDir = t < pos && pos - t < TPS * 2; pos = t; clkTick = t; dirty = true; } cv.notify_all(); }
};
#ifdef __linux__
API int en_init(const char16_t* log, const char* opts)
{
    if (log) { std::string p; for (; *log; log++) { uint32_t c = *log; if (c >= 0xD800 && c < 0xDC00 && log[1]) c = 0x10000 + ((c - 0xD800) << 10) + (*++log - 0xDC00); if (c < 0x80) p += (char)c; else if (c < 0x800) { p += (char)(0xC0 | c >> 6); p += (char)(0x80 | (c & 63)); } else if (c < 0x10000) { p += (char)(0xE0 | c >> 12); p += (char)(0x80 | (c >> 6 & 63)); p += (char)(0x80 | (c & 63)); } else { p += (char)(0xF0 | c >> 18); p += (char)(0x80 | (c >> 12 & 63)); p += (char)(0x80 | (c >> 6 & 63)); p += (char)(0x80 | (c & 63)); } } gLogPath = p; } setenv("SVT_LOG", "1", 1); av_log_set_level(AV_LOG_QUIET); J o; if (opts && J::parse(opts, o)) { gOpts.maxReaders = std::max(2, (int)o.num("readers", 6)); gOpts.frameCache = (size_t)std::max(64.0, o.num("cacheMB", 256)) << 20; gOpts.threads = (int)o.num("threads", 0); if (o.b("cpu")) setenv("CS_CPU", "1", 1); } return avcodec_version() >> 16;
}
#else
API int __stdcall en_init(const wchar_t* log, const char* opts)
{
    if (log) gLogPath = log; if (HMODULE c = LoadLibraryW(L"msvcrt.dll")) if (auto pe = (int(__cdecl*)(const char*))GetProcAddress(c, "_putenv")) pe("SVT_LOG=1");   // SVT-AV1 의 안내 글을 끈다 (FFmpeg 이 쓰는 CRT 의 환경 변수)
    av_log_set_level(AV_LOG_QUIET); J o; if (opts && J::parse(opts, o)) { gOpts.decode = (int)o.num("decode", 0); gOpts.adapter = (int)o.num("adapter", -1); gOpts.maxReaders = std::max(2, (int)o.num("readers", 6)); gOpts.frameCache = (size_t)std::max(64.0, o.num("cacheMB", 256)) << 20; gOpts.threads = (int)o.num("threads", 0); } return avcodec_version() >> 16;
}
#endif
API const char* __stdcall en_error() { return lastErr().c_str(); }
API const char* __stdcall en_info() { return gInfo.c_str(); }
API void* __stdcall en_open(const char* opts) { J o; J::parse(opts ? opts : "{}", o); auto p = std::make_unique<Player>(); if (!p->init(o)) return nullptr; return p.release(); }
API void __stdcall en_close(void* h) { delete (Player*)h; }
#ifdef __linux__
/// 보여 줄 자리의 크기(px). 새 그림이 생기면 en_onframe 의 fn(user) 를 부르고(아무 스레드), en_take 로 가져간다
API void en_attach(void* h, void*, int cx, int cy, uint32_t) { auto& p = *(Player*)h; { std::lock_guard<std::mutex> l(p.mu); p.winW = cx; p.winH = cy; p.dirty = true; } p.cv.notify_all(); }
API void en_onframe(void* h, void (*fn)(void*), void* user) { auto& p = *(Player*)h; std::lock_guard<std::mutex> l(p.muF); p.onUser = user; p.onFrame = fn; }
API int en_take(void* h, uint8_t* out, int cap, int* w, int* hh, int64_t* pos) { auto& p = *(Player*)h; std::lock_guard<std::mutex> l(p.muF); *w = p.fw; *hh = p.fh; *pos = p.fpos; int n = p.fw * p.fh * 4; if (n == 0 || n > cap) return -n; memcpy(out, p.front.data(), n); return n; }
#else
API void __stdcall en_attach(void* h, HWND w, int cx, int cy, uint32_t back) { auto& p = *(Player*)h; { std::lock_guard<std::mutex> l(p.mu); if (p.hwnd != w) { std::lock_guard<std::recursive_mutex> g(p.gpu->mu); p.sc.Reset(); p.scW = p.scH = 0; p.hwnd = w; } p.winW = cx; p.winH = cy; p.back = back; p.dirty = true; } p.cv.notify_all(); }
#endif
API int __stdcall en_timeline(void* h, const char* json) { auto& p = *(Player*)h; auto t = Timeline::parse(json); if (!t) return -1; { std::lock_guard<std::mutex> l(p.mu); p.tl = t; if (!p.playing && p.pos > t->dur) p.pos = t->dur; p.gen++; p.dirty = true; } p.cv.notify_all(); return 0; }
API void __stdcall en_seek(void* h, int64_t t) { if (h) ((Player*)h)->seek(t); }
API void __stdcall en_play(void* h, double rate) { if (!h) return; ((Player*)h)->play(rate); }
API void __stdcall en_pause(void* h) { if (!h) return; ((Player*)h)->pause(); }
API void __stdcall en_loop(void* h, int64_t a, int64_t b) { if (!h) return; auto& p = *(Player*)h; p.loopA = a; p.loopB = b; }
API void __stdcall en_set(void* h, double quality, int proxy, float volume, int readers, int cacheMB)
{
    if (!h) return;
    auto& p = *(Player*)h; { std::lock_guard<std::mutex> l(p.muComp); p.quality = quality; p.comp.useProxy = proxy != 0; p.outVol = volume; if (readers > 0) p.comp.pool->cap = gOpts.maxReaders = std::max(2, readers); if (cacheMB > 0) { gOpts.frameCache = (size_t)cacheMB << 20; p.gpu->poolCap = std::max<size_t>(64u << 20, gOpts.frameCache / 4); } } { std::lock_guard<std::mutex> l(p.mu); p.dirty = true; } p.cv.notify_all();
}
API void __stdcall en_state(void* h, State* s)
{
    if (!h) { memset(s, 0, sizeof *s); return; }
    auto& p = *(Player*)h; s->playing = p.playing; s->pos = p.pos; s->warp = p.gpu->warp; s->renderW = p.rw; s->renderH = p.rh; s->dropped = p.dropped; s->fps = p.fps; { std::lock_guard<std::mutex> l(p.mix.lvMu); s->l = p.mix.mL; s->r = p.mix.mR; p.mix.mL = p.mix.mR = 0; } s->vram = gCnt.vram; s->readers = gCnt.readers; s->hw = gCnt.hwFrames > 0;
}
/// 마지막으로 내보인 그림: 몇 번째인지를 돌려준다. kind: 0 정확한 원본 · 1 푸는 중인 앞 그림 · 2 훑기 그림
API int __stdcall en_shown(void* h, int64_t* pos, double* at, int* kind) { if (!h) return 0; auto& p = *(Player*)h; *pos = p.shPos; *at = p.shAt; *kind = p.shKind; return p.shN; }
/// 훑기 파일을 쓴다 (file 이 비면 그만 쓴다) · 지금 보는 자리(가까운 데부터 만든다) · [a, b) 가운데 만든 몫
API int __stdcall en_scrub(const char* src, const char* file) { return scrubUse(src, file ? file : "") ? 0 : -1; }
API void __stdcall en_scrub_near(const char* src, int64_t t) { scrubNear(src, t); }
API double __stdcall en_scrub_share(const char* src, int64_t a, int64_t b) { return scrubShare(src, a, b); }
/// 소리 나가는 장치 (빈 글이면 Windows 기본 장치). 없어진 장치면 기본 장치로
API void __stdcall en_device(void* h, const char* id) { if (!h) return; auto& p = *(Player*)h; std::lock_guard<std::mutex> l(p.mu); if (p.devId != id) { p.devId = id; p.devDirty = true; } }
/// 지금(QPC 초)과 그때 들리고 있는 타임라인 시각. 재생 중이 아니면 0 을 돌려준다
API int __stdcall en_clock(void* h, double* q, int64_t* t) { if (!h) return 0; auto& p = *(Player*)h; *q = qpc(); *t = p.clock(); return p.playing && p.clkOn ? 1 : 0; }
API int __stdcall en_levels(void* h, int64_t* ids, float* lr, int cap) { auto& p = *(Player*)h; std::lock_guard<std::mutex> l(p.mix.lvMu); int n = 0; for (auto& k : p.mix.levels) { if (n >= cap) break; ids[n] = k.first; lr[n * 2] = k.second.first; lr[n * 2 + 1] = k.second.second; n++; k.second = {0, 0}; } return n; }
/// 쉬는 동안 디코더와 텍스처를 놓아 준다
API void __stdcall en_trim(void* h) { if (!h) return; auto& p = *(Player*)h; if (p.playing) return; std::lock_guard<std::mutex> l(p.muComp); p.comp.pool->clear(); p.comp.stills.clear(); p.comp.stillBytes = 0; p.gpu->trim(); }
/// 한 장을 BGRA 로. 프록시가 아니라 원본으로 그린다
static int grab(Player& p, const Timeline& tl, int64_t t, int w, int hh, uint8_t* out, int mv = 0)
{
    std::lock_guard<std::mutex> lc(p.muComp); p.comp.moving = mv; p.comp.lim = nullptr; struct Mv { int& m; ~Mv() { m = 0; } } mz{p.comp.moving}; int d0 = p.comp.depth; bool hq = p.comp.hq, px = p.comp.useProxy, bk = p.comp.backHint; p.comp.depth = 8; p.comp.hq = false; p.comp.useProxy = false; p.comp.backHint = false; auto g = p.comp.render(tl, t, w, hh); p.comp.depth = d0; p.comp.hq = hq; p.comp.useProxy = px; p.comp.backHint = bk; if (!g) return -1;
    D3D11_TEXTURE2D_DESC d; g->tex[0]->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; ComPtr<ID3D11Texture2D> s; if (FAILED(p.gpu->dev->CreateTexture2D(&d, nullptr, &s))) return -1; std::lock_guard<std::recursive_mutex> l(p.gpu->mu); p.gpu->ctx->CopyResource(s.Get(), g->tex[0].Get()); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(p.gpu->ctx->Map(s.Get(), 0, D3D11_MAP_READ, 0, &m))) return -1; for (int y = 0; y < hh; y++) memcpy(out + (size_t)y * w * 4, (uint8_t*)m.pData + (size_t)y * m.RowPitch, (size_t)w * 4); p.gpu->ctx->Unmap(s.Get(), 0); return 0;
}
/// 재생기에 있는 타임라인의 한 장
API int __stdcall en_frame(void* h, int64_t t, int w, int hh, uint8_t* out) { if (!h) return -1; auto& p = *(Player*)h; TLP tl; { std::lock_guard<std::mutex> l(p.mu); tl = p.tl; } return grab(p, *tl, t, w, hh, out); }
/// 선을 옮기는 동안 보일 그림 (시험)
API int __stdcall en_moving(void* h, int64_t t, int w, int hh, uint8_t* out) { if (!h) return -1; auto& p = *(Player*)h; TLP tl; { std::lock_guard<std::mutex> l(p.mu); tl = p.tl; } return grab(p, *tl, t, w, hh, out, 1); }
/// 따로 준 타임라인의 한 장 (장면 캡처). 재생기의 화면은 건드리지 않고, 열려 있는 디코더와 셰이더를 그대로 써서 바로 나온다
API int __stdcall en_shot(void* h, const char* json, int64_t t, int w, int hh, uint8_t* out) { if (!h || w < 1 || hh < 1 || w > 16384 || hh > 16384) return -1; auto tl = Timeline::parse(json); if (!tl) return -1; return grab(*(Player*)h, *tl, t, w, hh, out); }
API const char* __stdcall en_fxerror(void* h, const char* id) { static thread_local std::string r; auto& p = *(Player*)h; std::lock_guard<std::mutex> l(p.muComp); auto it = p.comp.fxs.find(id); r = it == p.comp.fxs.end() ? "" : it->second->err; return r.c_str(); }
API void __stdcall en_fxreload(void* h) { auto& p = *(Player*)h; { std::lock_guard<std::mutex> l(p.muComp); p.comp.fxs.clear(); p.comp.luts.clear(); } { std::lock_guard<std::mutex> l(p.mu); p.dirty = true; } p.cv.notify_all(); }
API void __stdcall en_forget(void* h, const char* path) { auto& p = *(Player*)h; p.comp.pool->drop(path); }
static int ret(const std::string& s, char* out, int cap) { int n = (int)s.size(); if (n + 1 > cap) return -(n + 1); memcpy(out, s.c_str(), n + 1); return n; }
API int __stdcall en_probe(const char* path, char* out, int cap) { std::string s = probeJson(path); return s.empty() ? 0 : ret(s, out, cap); }
API int __stdcall en_detect(char* out, int cap) { return ret(detectHw(J()), out, cap); }
API int __stdcall en_ai(char* out, int cap) { return ret(aiInfo(), out, cap); }
API int __stdcall en_gpus(char* out, int cap) { return ret(gpuList(), out, cap); }
API int __stdcall en_wave(const char* path, int stream, const char* out, ProgressFn cb, void* u) { return waveFile(path, stream, out, cb, u); }
/// 꾸민 글자가 차지하는 크기(px)
API int __stdcall en_text_size(const char* json, int w, int h, int* out) { J j; out[0] = out[1] = 0; if (!J::parse(json, j)) return -1; TextStyle s; readText(j, s); measureText(s, h, w, out); return out[0] > 0 ? 0 : -1; }
API int __stdcall en_keyframes(const char* path, int64_t* out, int cap, ProgressFn cb, void* u) { std::vector<tick> v; int r = keyframes(path, v, cb, u); if (r) return r < 0 ? r : -9; int n = std::min(cap, (int)v.size()); if (n) memcpy(out, v.data(), (size_t)n * 8); return n; }
API int __stdcall en_job(const char* kind, const char* json, ProgressFn cb, void* u)
{
    J j; if (!J::parse(json, j)) return -1; gInfo.clear(); std::string k = kind; CoInitializeEx(nullptr, COINIT_MULTITHREADED); int r = -1; try { r = k == "export" ? exportTimeline(j, cb, u) : k == "shot" ? enhanceShot(j) : k == "repeat" ? repeatShare(j, cb, u) : k == "lossless" ? losslessCut(j, cb, u) : k == "proxy" ? makeProxy(j, cb, u) : k == "scrub" ? makeScrub(j, cb, u) : k == "bake" ? bakeFile(j, cb, u) : k == "scenes" ? findScenes(j, cb, u) : k == "visual" ? visualFile(j, cb, u) : -1; } catch (const std::exception& e) { setErr("%s", e.what()); } CoUninitialize(); return r;
}
/// 소리만 섞어서 최대 · 평균 크기를 잰다 (음량 맞추기)
API int __stdcall en_measure(const char* json, int64_t a, int64_t b, float* peak, float* rms) { auto t = Timeline::parse(json); if (!t) return -1; Mixer m; std::vector<float> f(9600 * 2); double s = 0; float p = 0; int64_t n = 0; t->limiter = false; for (int64_t x = a / TPSMP; x < b / TPSMP; x += 9600) { int c = (int)std::min<int64_t>(9600, b / TPSMP - x); m.render(*t, x, c, f.data()); for (int i = 0; i < c * 2; i++) { p = std::max(p, std::fabs(f[i])); s += (double)f[i] * f[i]; } n += c * 2; } *peak = p; *rms = n ? (float)std::sqrt(s / n) : 0; return 0; }
/// 방송 음량(ITU-R BS.1770 · EBU R128): 전체 LUFS, 3초 최대, 표본 사이까지 본 최고값(dBTP 어림)
API int __stdcall en_lufs(const char* json, int64_t a, int64_t b, double* integ, double* shortMax, double* peak)
{
    auto t = Timeline::parse(json); if (!t) return -1; Mixer m; struct BQ { double b0, b1, b2, a1, a2, z1 = 0, z2 = 0; double run(double x) { double y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; return y; } };
    BQ s1[2], s2[2]; for (int c = 0; c < 2; c++) { s1[c] = {1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585}; s2[c] = {1.0, -2.0, 1.0, -1.99004745483398, 0.99007225036621}; }
    std::vector<float> f(4800 * 2); std::vector<double> bl; double pk = 0, p1[2] = {}, p2[2] = {}, p3[2] = {}; for (int64_t x = a / TPSMP; x + 4800 <= b / TPSMP; x += 4800) { m.render(*t, x, 4800, f.data()); double e = 0; for (int i = 0; i < 4800; i++) for (int c = 0; c < 2; c++) { double v = f[i * 2 + c]; for (int k = 1; k < 4; k++) { double u = k / 4.0, A = p3[c], B = p2[c], C = p1[c], D = v, w = B + 0.5 * u * (C - A + u * (2 * A - 5 * B + 4 * C - D + u * (3 * (B - C) + D - A))); pk = std::max(pk, std::fabs(w)); } p3[c] = p2[c]; p2[c] = p1[c]; p1[c] = v; pk = std::max(pk, std::fabs(v)); double y = s2[c].run(s1[c].run(v)); e += y * y; } bl.push_back(e / 4800); }
    auto L = [](double z) { return z > 1e-12 ? -0.691 + 10 * std::log10(z) : -120.0; }; std::vector<double> g; for (size_t i = 0; i + 4 <= bl.size(); i++) g.push_back((bl[i] + bl[i + 1] + bl[i + 2] + bl[i + 3]) / 4); auto mean = [&](double gate) { double s = 0; int n = 0; for (double z : g) if (L(z) > gate) { s += z; n++; } return n ? s / n : 0; }; double z1 = mean(-70); *integ = z1 > 0 ? L(mean(std::max(-70.0, L(z1) - 10))) : -120; *shortMax = -120; double w = 0; for (size_t i = 0; i < bl.size(); i++) { w += bl[i]; if (i >= 30) w -= bl[i - 30]; if (i >= 29) *shortMax = std::max(*shortMax, L(w / 30)); } *peak = pk > 0 ? 20 * std::log10(pk) : -120; return 0;
}
#ifndef __linux__
BOOL APIENTRY DllMain(HMODULE m, DWORD r, LPVOID) { if (r == DLL_PROCESS_ATTACH) DisableThreadLibraryCalls(m); return TRUE; }
#endif
