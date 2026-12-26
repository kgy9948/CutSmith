    // 리눅스: 합성한 그림을 메모리로 읽어 화면 쪽(Avalonia)에 넘긴다. 소리는 PulseAudio (PipeWire 도 이 이름으로 답한다)
    void (*onFrame)(void*) = nullptr; void* onUser = nullptr; std::mutex muF; std::vector<uint8_t> front; int fw = 0, fh = 0; tick fpos = 0; ComPtr<ID3D11Texture2D> stgF; int stW = 0, stH = 0;
    void draw(const Timeline& t, tick at)
    {
        int W = winW, H = winH; if (W < 2 || H < 2) return; double k = std::min((double)W / t.w, (double)H / t.h); int vw = std::max(2, (int)std::lround(t.w * k)), vh = std::max(2, (int)std::lround(t.h * k)); double q = quality <= 0 ? 1 : quality; int w = std::max(16, (int)std::lround(std::min(vw, t.w) * q)) & ~1, h = std::max(16, (int)std::lround(std::min(vh, t.h) * q)) & ~1;
        std::shared_ptr<GTex> g; { std::lock_guard<std::mutex> l(muComp); comp.backHint = backDir; g = comp.render(t, at, w, h); } rw = w; rh = h; if (!g) return; std::lock_guard<std::recursive_mutex> l(gpu->mu); if (!stgF || stW != w || stH != h) { D3D11_TEXTURE2D_DESC d; g->tex[0]->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; if (FAILED(gpu->dev->CreateTexture2D(&d, nullptr, &stgF))) return; stW = w; stH = h; }
        gpu->ctx->CopyResource(stgF.Get(), g->tex[0].Get()); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(gpu->ctx->Map(stgF.Get(), 0, D3D11_MAP_READ, 0, &m))) return; { std::lock_guard<std::mutex> f(muF); front.resize((size_t)w * h * 4); memcpy(front.data(), m.pData, front.size()); fw = w; fh = h; fpos = at; } gpu->ctx->Unmap(stgF.Get(), 0); if (onFrame) onFrame(onUser);
    }
    struct PaSpec { int format; uint32_t rate; uint8_t channels; }; struct PaAttr { uint32_t maxlength, tlength, prebuf, minreq, fragsize; };
    struct Pa { void* (*open)(const char*, const char*, int, const char*, const char*, const PaSpec*, const void*, const PaAttr*, int*) = nullptr; void (*close)(void*) = nullptr; int (*write)(void*, const void*, size_t, int*) = nullptr; uint64_t (*latency)(void*, int*) = nullptr; int (*flush)(void*, int*) = nullptr; bool ok = false; Pa() { void* h = dlopen("libpulse-simple.so.0", RTLD_NOW | RTLD_LOCAL); if (!h) return; *(void**)&open = dlsym(h, "pa_simple_new"); *(void**)&close = dlsym(h, "pa_simple_free"); *(void**)&write = dlsym(h, "pa_simple_write"); *(void**)&latency = dlsym(h, "pa_simple_get_latency"); *(void**)&flush = dlsym(h, "pa_simple_flush"); ok = open && close && write && latency && flush; } };
    void audioLoop()
    {
        static Pa pa; std::vector<float> buf(480 * 2); void* s = nullptr; int e = 0; auto idle = qpc();
        while (!quit)
        {
            if (!aRun) { { std::unique_lock<std::mutex> l(mu); cv.wait_for(l, std::chrono::milliseconds(s ? 200 : 2000), [&] { return quit || aRun; }); } if (!aRun) { if (s && qpc() - idle > 4) { pa.close(s); s = nullptr; } continue; } }   // 쉬는 동안은 소리 장치를 놓아 준다 (배터리)
            if (!s && pa.ok && !getenv("CS_NOSOUND")) { PaSpec sp{5 /* float32le */, (uint32_t)SR, 2}; PaAttr at{(uint32_t)-1, (uint32_t)(SR / 100 * 8 * 8), (uint32_t)(SR / 100 * 8 * 3), (uint32_t)-1, (uint32_t)-1}; s = pa.open(nullptr, "CutSmith", 1 /* playback */, nullptr, "CutSmith", &sp, nullptr, &at, &e); if (!s) logf("소리 장치 없음 %d", e); }
            if (!s) { if (!clkOn) { clkBase = qpc(); clkOn = true; } int ep = epoch; for (int i = 0; i < 60 && aRun && !quit; i++) { usleep(50000); if (ep != epoch) { ep = epoch; clkBase = qpc(); clkOn = true; } } continue; }
            int ep = epoch; int64_t n = clkTick / TPSMP, n0 = n; bool lost = false; pa.flush(s, &e); aFlush = false;
            while (!quit && aRun && ep == epoch)
            {
                TLP t; { std::lock_guard<std::mutex> l(mu); t = tl; } mix.render(*t, n, 480, buf.data()); float v = outVol; if (v != 1) for (auto& x : buf) x *= v; if (pa.write(s, buf.data(), buf.size() * 4, &e) < 0) { lost = true; break; } n += 480; uint64_t us = pa.latency(s, &e); double now = qpc(); int64_t heard = n - (int64_t)(us * (SR / 1e6)); if (ep == epoch && heard > n0) { clkTick = n0 * TPSMP; clkBase = now - (double)(heard - n0) / SR; clkOn = true; }
            }
            if (!lost) pa.flush(s, &e); idle = qpc(); if (lost) { logf("소리 장치 바뀜 → 다시 연결"); pa.close(s); s = nullptr; if (aRun) { clkTick = clock(); clkBase = qpc(); epoch++; } }
        }
        if (s) pa.close(s);
    }
