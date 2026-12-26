#include "en.h"
#ifdef __linux__
GpuP Gpu::create(int, bool cpu)
{
    auto g = std::make_shared<Gpu>(); std::string e; if (!glDevice(cpu || getenv("CS_CPU"), &g->dev, &g->ctx, g->name, g->warp, e)) { setErr("OpenGL 을 쓸 수 없습니다 (%s).", e.c_str()); return nullptr; } g->vendor = g->name.find("NVIDIA") != std::string::npos ? 0x10DE : 0; return g;
}
std::string gpuList() { auto g = Gpu::create(-1, false); return g && !g->warp ? "[{\"index\":0,\"vendor\":" + std::to_string(g->vendor) + ",\"name\":" + jesc(g->name) + "}]" : "[]"; }
#else
static void lk(void* c) { ((Gpu*)c)->mu.lock(); }
static void ul(void* c) { ((Gpu*)c)->mu.unlock(); }
GpuP Gpu::create(int idx, bool forceWarp)
{
    auto g = std::make_shared<Gpu>(); ComPtr<IDXGIFactory6> f6; ComPtr<IDXGIFactory1> f1;
    CreateDXGIFactory1(IID_PPV_ARGS(&f1)); f1.As(&f6);
    if (!forceWarp && f1)
    {
        if (idx >= 0) f1->EnumAdapters1(idx, &g->adapter);
        else if (f6) f6->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, IID_PPV_ARGS(&g->adapter));
        else f1->EnumAdapters1(0, &g->adapter);
    }
    DXGI_ADAPTER_DESC1 ad{}; if (g->adapter) { g->adapter->GetDesc1(&ad); if (ad.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) g->adapter.Reset(); }
    D3D_FEATURE_LEVEL fl[] = {D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0}, got; HRESULT hr = E_FAIL;
    if (g->adapter)
    {
        for (UINT flags : {(UINT)(D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_VIDEO_SUPPORT), (UINT)D3D11_CREATE_DEVICE_BGRA_SUPPORT})
            if (SUCCEEDED(hr = D3D11CreateDevice(g->adapter.Get(), D3D_DRIVER_TYPE_UNKNOWN, nullptr, flags, fl, 2, D3D11_SDK_VERSION, &g->dev, &got, &g->ctx))) break;
        g->vendor = ad.VendorId; g->name = utf8(ad.Description);
    }
    if (FAILED(hr))
    {
        g->warp = true; g->vendor = 0; g->name = "WARP"; g->adapter.Reset();
        hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT, fl, 2, D3D11_SDK_VERSION, &g->dev, &got, &g->ctx);
        if (FAILED(hr)) { setErr("D3D11 device %s", hrStr(hr).c_str()); return nullptr; }
    }
    ComPtr<ID3D11Multithread> mt; if (SUCCEEDED(g->ctx.As(&mt))) mt->SetMultithreadProtected(TRUE);
    ComPtr<IDXGIDevice1> dd; if (SUCCEEDED(g->dev.As(&dd))) dd->SetMaximumFrameLatency(1);
    ComPtr<ID3D11VideoDevice> vd;
    if (!g->warp && SUCCEEDED(g->dev.As(&vd)))
    {
        g->avdev = av_hwdevice_ctx_alloc(AV_HWDEVICE_TYPE_D3D11VA);
        auto* hd = (AVHWDeviceContext*)g->avdev->data; auto* d = (AVD3D11VADeviceContext*)hd->hwctx;
        d->device = g->dev.Get(); d->device->AddRef(); d->lock = lk; d->unlock = ul; d->lock_ctx = g.get();
        int r = av_hwdevice_ctx_init(g->avdev); if (r < 0) { logf("hwdevice: %s", averr(r).c_str()); av_buffer_unref(&g->avdev); }
    }
    return g;
}
#endif
Gpu::~Gpu() { { std::lock_guard<std::mutex> l(poolMu); for (auto& p : pool) gCnt.vram -= (int64_t)p->bytes; pool.clear(); } if (avdev) av_buffer_unref(&avdev); }
void Gpu::trim() { std::lock_guard<std::mutex> l(poolMu); for (auto& p : pool) { gCnt.vram -= (int64_t)p->bytes; live -= p->bytes; } pool.clear(); pooled = 0; }
static size_t bpp(int f) { switch (f) { case DXGI_FORMAT_R8_UNORM: return 1; case DXGI_FORMAT_R16_UNORM: case DXGI_FORMAT_R8G8_UNORM: return 2; case DXGI_FORMAT_R16G16B16A16_FLOAT: return 8; default: return 4; } }
// kind: 0 = 샘플용 한 장(NV12/P010/RGBA) · 1 = 렌더 대상 RGBA · 2 = Y,U,V 세 장 · 4 = Y,UV 두 장. (색차 비율은 kind 의 위쪽 비트: cw<<4 | ch<<8)
std::shared_ptr<GTex> Gpu::get(int kind, int fmt, int w, int h)
{
    std::shared_ptr<GTex> t;
    {
        std::lock_guard<std::mutex> l(poolMu);
        for (auto it = pool.begin(); it != pool.end(); ++it) if ((*it)->kind == kind && (*it)->fmt == fmt && (*it)->w == w && (*it)->h == h) { t = *it; pooled -= t->bytes; pool.erase(it); break; }
    }
    if (!t)
    {
        t = std::make_shared<GTex>(); t->kind = kind; t->fmt = fmt; t->w = w; t->h = h; int k = kind & 15, cw = std::max(1, kind >> 4 & 15), ch = std::max(1, kind >> 8 & 15);
        auto mk = [&](int i, int W, int H, int F, UINT bind) { D3D11_TEXTURE2D_DESC d{(UINT)W, (UINT)H, 1, 1, (DXGI_FORMAT)F, {1, 0}, D3D11_USAGE_DEFAULT, bind, 0, 0}; HRESULT hr = dev->CreateTexture2D(&d, nullptr, &t->tex[i]); if (FAILED(hr)) { setErr("CreateTexture2D %dx%d fmt %d %s", W, H, F, hrStr(hr).c_str()); return false; } return true; };
        auto sv = [&](int s, int i, int F) { D3D11_SHADER_RESOURCE_VIEW_DESC d{}; d.Format = (DXGI_FORMAT)F; d.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2D; d.Texture2D.MipLevels = 1; HRESULT hr = dev->CreateShaderResourceView(t->tex[i].Get(), &d, &t->srv[s]); if (FAILED(hr)) setErr("SRV %d %s", F, hrStr(hr).c_str()); return SUCCEEDED(hr); };
        bool ok = false;
        if (k == 0)
        {
            ok = mk(0, w, h, fmt, D3D11_BIND_SHADER_RESOURCE); bool p10 = fmt == DXGI_FORMAT_P010 || fmt == DXGI_FORMAT_P016;
            if (ok && (fmt == DXGI_FORMAT_NV12 || p10)) { ok = sv(0, 0, p10 ? DXGI_FORMAT_R16_UNORM : DXGI_FORMAT_R8_UNORM) && sv(1, 0, p10 ? DXGI_FORMAT_R16G16_UNORM : DXGI_FORMAT_R8G8_UNORM); t->bytes = (size_t)w * h * 3 / 2 * (p10 ? 2 : 1); }
            else { ok = ok && sv(0, 0, fmt); t->bytes = (size_t)w * h * bpp(fmt); }
        }
        else if (k == 1) { ok = mk(0, w, h, fmt, D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET) && sv(0, 0, fmt) && SUCCEEDED(dev->CreateRenderTargetView(t->tex[0].Get(), nullptr, &t->rtv[0])); t->bytes = (size_t)w * h * bpp(fmt); }
        else
        {
            int c = (w + cw - 1) / cw, r = (h + ch - 1) / ch, f2 = fmt == DXGI_FORMAT_R16_UNORM ? DXGI_FORMAT_R16G16_UNORM : DXGI_FORMAT_R8G8_UNORM; size_t b = bpp(fmt);
            ok = mk(0, w, h, fmt, D3D11_BIND_SHADER_RESOURCE) && sv(0, 0, fmt);
            if (k == 4) ok = ok && mk(1, c, r, f2, D3D11_BIND_SHADER_RESOURCE) && sv(1, 1, f2);
            else ok = ok && mk(1, c, r, fmt, D3D11_BIND_SHADER_RESOURCE) && sv(1, 1, fmt) && mk(2, c, r, fmt, D3D11_BIND_SHADER_RESOURCE) && sv(2, 2, fmt);
            t->bytes = b * w * h + 2 * b * c * r;
        }
        if (!ok) return nullptr;
        { std::lock_guard<std::mutex> l(poolMu); live += t->bytes; } gCnt.vram += (int64_t)t->bytes;
    }
    // 다 쓰면 풀로 돌려보낸다 (풀은 상한이 있고, 넘치면 오래된 것부터 버림)
    std::weak_ptr<Gpu> self = weak_from_this();
    auto* raw = t.get();
    return std::shared_ptr<GTex>(raw, [keep = t, self](GTex*) mutable
    {
        auto g = self.lock(); if (!g) { gCnt.vram -= (int64_t)keep->bytes; return; }
        std::list<std::shared_ptr<GTex>> dead; std::lock_guard<std::mutex> l(g->poolMu);
        g->pool.push_front(keep); g->pooled += keep->bytes; keep.reset();
        while (g->pooled > g->poolCap && !g->pool.empty()) { auto d = g->pool.back(); g->pool.pop_back(); g->pooled -= d->bytes; g->live -= d->bytes; gCnt.vram -= (int64_t)d->bytes; dead.push_back(d); }
    });
}
#ifndef __linux__
std::string gpuList()
{
    ComPtr<IDXGIFactory1> f; CreateDXGIFactory1(IID_PPV_ARGS(&f)); std::string r = "["; ComPtr<IDXGIAdapter1> a;
    for (UINT i = 0; f && f->EnumAdapters1(i, a.ReleaseAndGetAddressOf()) == S_OK; i++)
    {
        DXGI_ADAPTER_DESC1 d; a->GetDesc1(&d); if (d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) continue;
        LARGE_INTEGER v{}; a->CheckInterfaceSupport(__uuidof(IDXGIDevice), &v);
        char b[256]; snprintf(b, sizeof b, "%s{\"index\":%u,\"vendor\":%u,\"device\":%u,\"vram\":%llu,\"driver\":\"%d.%d.%d.%d\",\"name\":", r.size() > 1 ? "," : "", i, d.VendorId, d.DeviceId, (unsigned long long)d.DedicatedVideoMemory, HIWORD(v.HighPart), LOWORD(v.HighPart), HIWORD(v.LowPart), LOWORD(v.LowPart));
        r += b + jesc(utf8(d.Description)) + "}";
    }
    return r + "]";
}
#endif
