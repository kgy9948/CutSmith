// 녹음 · 녹화: 화면(Windows Graphics Capture) · 웹캠(Media Foundation) · 마이크와 컴퓨터 소리(WASAPI)
// 하나의 Rec 이 영상 하나와 소리 하나를 파일 하나로 쓴다. 여러 개를 같은 QPC 시각에 시작하면 서로 맞는다
#include "maker.h"
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Metadata.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <d3d10.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <audioclient.h>
#include <mmdeviceapi.h>
#include <endpointvolume.h>
#include <functiondiscoverykeys_devpkey.h>
#include <dwmapi.h>
#include <timeapi.h>
#define API extern "C" __declspec(dllexport)
namespace wgc = winrt::Windows::Graphics::Capture; namespace wdx = winrt::Windows::Graphics::DirectX;
static double qnow() { static double f = [] { LARGE_INTEGER x; QueryPerformanceFrequency(&x); return (double)x.QuadPart; }(); LARGE_INTEGER c; QueryPerformanceCounter(&c); return c.QuadPart / f; }
/// Media Foundation 이 없는 Windows(N 판)에서도 나머지는 되도록, 있는지 보고 쓴다 (build.cmd 의 /DELAYLOAD 와 짝)
static bool mfOk() { static bool ok = LoadLibraryW(L"mfplat.dll") && LoadLibraryW(L"mfreadwrite.dll") && LoadLibraryW(L"mf.dll"); return ok; }
struct RecState { int status, w, h, dropped, flags; float l, r; double secs; int64_t frames, bytes; };   // status: 0 준비 · 1 녹화 · 2 잠깐 멈춤 · -1 실패. flags: 1 = 잡던 창이 닫힘, 2 = 아직 화면이 오지 않음

// ── 소리 잡기 ──
struct Packet { double q; std::vector<float> s; };
struct AudioCap
{
    std::string id; bool loop = false; std::thread th; std::atomic<bool> quit{false}, ok{false}, failed{false}; std::mutex mu; std::deque<Packet> pk; std::atomic<float> l{0}, r{0}; bool keep = false; float gain = 1; std::string err;
    ~AudioCap() { quit = true; if (th.joinable()) th.join(); }
    void start() { th = std::thread([this] { CoInitializeEx(nullptr, COINIT_MULTITHREADED); while (!quit) { run(); if (!quit) { failed = !ok; ok = false; for (int i = 0; i < 10 && !quit; i++) Sleep(50); } } CoUninitialize(); }); }
    void run()
    {
        ComPtr<IMMDeviceEnumerator> en; ComPtr<IMMDevice> dv; ComPtr<IAudioClient> ac; ComPtr<IAudioCaptureClient> cc; HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&en));
        if (SUCCEEDED(hr)) hr = id.empty() || id == "default" ? en->GetDefaultAudioEndpoint(loop ? eRender : eCapture, eConsole, &dv) : en->GetDevice(wide(id).c_str(), &dv); if (SUCCEEDED(hr)) hr = dv->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, (void**)ac.GetAddressOf());
        WAVEFORMATEX wf{WAVE_FORMAT_IEEE_FLOAT, 2, SR, SR * 8, 8, 32, 0}; if (SUCCEEDED(hr)) hr = ac->Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY | (loop ? AUDCLNT_STREAMFLAGS_LOOPBACK : 0), 2000000, 0, &wf, nullptr);
        if (SUCCEEDED(hr)) hr = ac->GetService(IID_PPV_ARGS(&cc)); if (SUCCEEDED(hr)) hr = ac->Start(); if (FAILED(hr)) { std::lock_guard<std::mutex> g(mu); err = hr == E_ACCESSDENIED ? "denied" : hrStr(hr); logf("소리 잡기 %s", hrStr(hr).c_str()); return; } ok = true; failed = false;
        while (!quit)
        {
            UINT32 n = 0; if (FAILED(cc->GetNextPacketSize(&n))) break; if (!n) { Sleep(5); continue; } BYTE* d; UINT32 fr; DWORD fl; UINT64 dp, qp; if (FAILED(cc->GetBuffer(&d, &fr, &fl, &dp, &qp))) break;
            Packet p; p.q = fl & AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR ? qnow() - (double)fr / SR : qp / 1e7; p.s.assign((size_t)fr * 2, 0.f); if (!(fl & AUDCLNT_BUFFERFLAGS_SILENT)) memcpy(p.s.data(), d, (size_t)fr * 8); cc->ReleaseBuffer(fr);
            float a = 0, b = 0; for (UINT32 i = 0; i < fr; i++) { float &x = p.s[i * 2], &y = p.s[i * 2 + 1]; x *= gain; y *= gain; a = std::max(a, std::fabs(x)); b = std::max(b, std::fabs(y)); } if (a > l) l = a; if (b > r) r = b;
            std::lock_guard<std::mutex> g(mu); pk.push_back(std::move(p)); while (!pk.empty() && (keep ? pk.size() > 6000 : pk.front().q < qnow() - 0.5)) pk.pop_front();
        }
        ac->Stop();
    }
};
// ── 화면 · 창 ──
struct ScreenCap
{
    GpuP gpu; wgc::GraphicsCaptureItem item{nullptr}; wgc::Direct3D11CaptureFramePool pool{nullptr}; wgc::GraphicsCaptureSession ses{nullptr}; winrt::Windows::Graphics::DirectX::Direct3D11::IDirect3DDevice dev{nullptr}; winrt::event_token tok{}; winrt::Windows::Graphics::SizeInt32 size{}; RECT crop{}; std::mutex mu; FrameP last; std::atomic<bool> closed{false}, dead{false}; std::atomic<int64_t> got{0}; HWND win = nullptr;
    ~ScreenCap() { dead = true; try { if (pool) { pool.FrameArrived(tok); } if (ses) ses.Close(); if (pool) pool.Close(); } catch (...) { } std::lock_guard<std::mutex> l(mu); last = nullptr; }
    bool open(GpuP g, HMONITOR m, HWND w, RECT c, bool cursor)
    {
        gpu = g; crop = c; win = w; try
        {
            if (!wgc::GraphicsCaptureSession::IsSupported()) { setErr("이 Windows 에서는 화면을 녹화할 수 없습니다. Windows 10 1903 이상이 필요합니다."); return false; }
            auto f = winrt::get_activation_factory<wgc::GraphicsCaptureItem, IGraphicsCaptureItemInterop>(); HRESULT hr = w ? f->CreateForWindow(w, winrt::guid_of<ABI::Windows::Graphics::Capture::IGraphicsCaptureItem>(), winrt::put_abi(item)) : f->CreateForMonitor(m, winrt::guid_of<ABI::Windows::Graphics::Capture::IGraphicsCaptureItem>(), winrt::put_abi(item)); if (FAILED(hr) || !item) { setErr("이 화면이나 창은 녹화할 수 없습니다. (%s)", hrStr(hr).c_str()); return false; }
            ComPtr<IDXGIDevice> dd; g->dev.As(&dd); winrt::com_ptr<::IInspectable> in; winrt::check_hresult(CreateDirect3D11DeviceFromDXGIDevice(dd.Get(), in.put())); dev = in.as<winrt::Windows::Graphics::DirectX::Direct3D11::IDirect3DDevice>(); size = item.Size(); size.Width = std::max(size.Width, 2); size.Height = std::max(size.Height, 2);
            pool = wgc::Direct3D11CaptureFramePool::CreateFreeThreaded(dev, wdx::DirectXPixelFormat::B8G8R8A8UIntNormalized, 3, size); ses = pool.CreateCaptureSession(item); try { ses.IsCursorCaptureEnabled(cursor); } catch (...) { } try { if (winrt::Windows::Foundation::Metadata::ApiInformation::IsPropertyPresent(L"Windows.Graphics.Capture.GraphicsCaptureSession", L"IsBorderRequired")) ses.IsBorderRequired(false); } catch (...) { }
            item.Closed([this](auto&&, auto&&) { closed = true; }); tok = pool.FrameArrived([this](wgc::Direct3D11CaptureFramePool const& p, auto&&) { if (!dead) try { frame(p); } catch (...) { } }); ses.StartCapture(); return true;
        }
        catch (winrt::hresult_error const& e) { setErr("화면 잡기 %s", hrStr(e.code()).c_str()); return false; }
    }
    void frame(wgc::Direct3D11CaptureFramePool const& p)
    {
        auto f = p.TryGetNextFrame(); if (!f) return; auto cs = f.ContentSize(); auto acc = f.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>(); ComPtr<ID3D11Texture2D> tx; if (FAILED(acc->GetInterface(IID_PPV_ARGS(&tx)))) return; D3D11_TEXTURE2D_DESC d; tx->GetDesc(&d);
        int W = std::min((int)d.Width, cs.Width), H = std::min((int)d.Height, cs.Height); RECT c = crop; if (c.right <= c.left || c.bottom <= c.top) c = {0, 0, W, H}; c.left = std::max(0L, c.left); c.top = std::max(0L, c.top); c.right = std::min<LONG>(W, c.right); c.bottom = std::min<LONG>(H, c.bottom); int w = c.right - c.left, h = c.bottom - c.top;
        if (w > 1 && h > 1) { auto g = gpu->get(0, DXGI_FORMAT_B8G8R8A8_UNORM, w, h); if (g) { D3D11_BOX b{(UINT)c.left, (UINT)c.top, 0, (UINT)c.right, (UINT)c.bottom, 1}; { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->CopySubresourceRegion(g->tex[0].Get(), 0, 0, 0, 0, tx.Get(), 0, &b); } auto o = std::make_shared<GFrame>(); o->g = g; o->layout = 3; o->w = w; o->h = h; o->premul = true; std::lock_guard<std::mutex> l(mu); last = o; got++; } }
        f.Close(); if (cs.Width != size.Width || cs.Height != size.Height) { size = cs; if (size.Width > 0 && size.Height > 0) p.Recreate(dev, wdx::DirectXPixelFormat::B8G8R8A8UIntNormalized, 3, size); }
    }
};
// ── 웹캠 (시험에서는 영상 파일도 같은 길로) ──
struct CamCap
{
    GpuP gpu; std::thread th; std::atomic<bool> quit{false}, failed{false}; std::mutex mu; FrameP last; std::atomic<int64_t> got{0}; std::string id, file, err; int wantW = 1280, wantH = 720, wantF = 30; bool mirror = false; std::atomic<int> w{0}, h{0};
    ~CamCap() { quit = true; if (th.joinable()) th.join(); }
    void start() { th = std::thread([this] { if (!mfOk()) { fail("Media Foundation", E_NOTIMPL); return; } CoInitializeEx(nullptr, COINIT_MULTITHREADED); MFStartup(MF_VERSION, MFSTARTUP_LITE); try { run(); } catch (...) { failed = true; } MFShutdown(); CoUninitialize(); }); }
    void fail(const char* what, HRESULT hr) { std::lock_guard<std::mutex> l(mu); err = hr == E_ACCESSDENIED ? "denied" : hr == (HRESULT)0xC00D3704 || hr == (HRESULT)0xC00D3EA2 ? "busy" : std::string(what) + " " + hrStr(hr); failed = true; logf("웹캠 %s %s", what, hrStr(hr).c_str()); }
    void run()
    {
        ComPtr<IMFMediaSource> ms; ComPtr<IMFSourceReader> sr; ComPtr<IMFAttributes> at; MFCreateAttributes(&at, 3); at->SetUINT32(MF_SOURCE_READER_ENABLE_ADVANCED_VIDEO_PROCESSING, TRUE); HRESULT hr;
        if (!file.empty()) hr = MFCreateSourceReaderFromURL(wide(file).c_str(), at.Get(), &sr);
        else { ComPtr<IMFAttributes> a; MFCreateAttributes(&a, 2); a->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID); a->SetString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK, wide(id).c_str()); hr = MFCreateDeviceSource(a.Get(), &ms); if (SUCCEEDED(hr)) hr = MFCreateSourceReaderFromMediaSource(ms.Get(), at.Get(), &sr); }
        if (FAILED(hr)) { fail("열기", hr); if (ms) ms->Shutdown(); return; } const DWORD V = (DWORD)MF_SOURCE_READER_FIRST_VIDEO_STREAM; sr->SetStreamSelection((DWORD)MF_SOURCE_READER_ALL_STREAMS, FALSE); sr->SetStreamSelection(V, TRUE);
        // 고른 크기에 가장 가깝고 초당 장수가 충분한 형식
        double best = 1e18; ComPtr<IMFMediaType> pick; for (DWORD i = 0; i < 400; i++) { ComPtr<IMFMediaType> t; if (FAILED(sr->GetNativeMediaType(V, i, &t))) break; UINT32 a = 0, b = 0, n = 0, d = 1; MFGetAttributeSize(t.Get(), MF_MT_FRAME_SIZE, &a, &b); MFGetAttributeRatio(t.Get(), MF_MT_FRAME_RATE, &n, &d); double f = d ? (double)n / d : 0, s = std::fabs((double)a - wantW) + std::fabs((double)b - wantH) * 2 + (f + 0.5 < wantF ? (wantF - f) * 60 : (f - wantF) * 0.5); GUID g{}; t->GetGUID(MF_MT_SUBTYPE, &g); if (g == MFVideoFormat_NV12 || g == MFVideoFormat_YUY2) s -= 0.2; if (s < best) { best = s; pick = t; } } if (pick && file.empty()) sr->SetCurrentMediaType(V, nullptr, pick.Get());
        ComPtr<IMFMediaType> out; MFCreateMediaType(&out); out->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video); out->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32); hr = sr->SetCurrentMediaType(V, nullptr, out.Get()); if (FAILED(hr)) { fail("형식", hr); if (ms) ms->Shutdown(); return; }
        UINT32 W = 0, H = 0; auto dims = [&] { ComPtr<IMFMediaType> c; sr->GetCurrentMediaType(V, &c); MFGetAttributeSize(c.Get(), MF_MT_FRAME_SIZE, &W, &H); w = (int)W; h = (int)H; }; dims(); std::vector<uint32_t> px; double q0 = -1; LONGLONG t0 = 0;
        while (!quit)
        {
            DWORD fl = 0; LONGLONG ts = 0; ComPtr<IMFSample> s; hr = sr->ReadSample(V, 0, nullptr, &fl, &ts, &s); if (FAILED(hr)) { fail("읽기", hr); break; } if (fl & MF_SOURCE_READERF_ENDOFSTREAM) break; if (fl & MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) dims(); if (!s || !W || !H) continue;
            if (!file.empty()) { if (q0 < 0) { q0 = qnow(); t0 = ts; } while (!quit && qnow() - q0 < (ts - t0) / 1e7) Sleep(1); }
            ComPtr<IMFMediaBuffer> b; if (FAILED(s->ConvertToContiguousBuffer(&b))) continue; BYTE* p; DWORD n; if (FAILED(b->Lock(&p, nullptr, &n))) continue; if (n >= (DWORD)W * H * 4) { px.resize((size_t)W * H); auto* a = (const uint32_t*)p; if (mirror) for (UINT32 y = 0; y < H; y++) for (UINT32 x = 0; x < W; x++) px[(size_t)y * W + x] = a[(size_t)y * W + (W - 1 - x)] | 0xFF000000; else for (size_t i = 0; i < px.size(); i++) px[i] = a[i] | 0xFF000000; } b->Unlock(); if (px.size() != (size_t)W * H) continue;
            auto g = gpu->get(0, DXGI_FORMAT_B8G8R8A8_UNORM, W, H); if (!g) continue; { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->UpdateSubresource(g->tex[0].Get(), 0, nullptr, px.data(), W * 4, 0); } auto o = std::make_shared<GFrame>(); o->g = g; o->layout = 3; o->w = W; o->h = H; o->premul = true; std::lock_guard<std::mutex> l(mu); last = o; got++;
        }
        sr.Reset(); if (ms) ms->Shutdown();
    }
};
// ── 파일로 쓰기 ──
struct Rec
{
    GpuP gpu; Compositor comp; std::unique_ptr<ScreenCap> sc; std::unique_ptr<CamCap> cam; std::unique_ptr<AudioCap> au; std::thread th; std::atomic<bool> quit{false}; std::atomic<int> status{0}; std::mutex mu; std::string err;
    HWND hwnd = nullptr; int pw = 0, ph = 0; uint32_t back = 0xFF101014; ComPtr<IDXGISwapChain1> chain; int cw = 0, ch = 0; HWND cwnd = nullptr;
    struct Seg { double a, b, m; }; std::vector<Seg> segs; double stopQ = 0; std::atomic<bool> stopping{false}, done{false}; int fn = 30, fd = 1, W = 0, H = 0; std::string out, part, encName; std::atomic<int64_t> frames{0}, bytes{0}; std::atomic<int> dropped{0}; int64_t lastN = -1;
    AVFormatContext* fo = nullptr; AVCodecContext *ve = nullptr, *ae = nullptr; AVStream *vs = nullptr, *as = nullptr; AVPacket* pk = nullptr; SwrContext *sr1 = nullptr, *sr2 = nullptr; FrameMaker fm{}; std::vector<float> fifo; int64_t apos = 0, made = 0; bool wrote = false; double drift = 0, flushQ = 0; int driftN = 0;
    ~Rec() { quit = true; if (th.joinable()) th.join(); sc.reset(); cam.reset(); au.reset(); closeFile(); if (!part.empty() && !done) DeleteFileW(wide(part).c_str()); }
    bool open(const J& o)
    {
        std::string k = o.str("kind", "none"); if (k != "none")
        {
            gpu = Gpu::create(gOpts.adapter, false); if (!gpu) return false; gpu->poolCap = 96u << 20; ComPtr<ID3D10Multithread> mt; if (SUCCEEDED(gpu->dev.As(&mt))) mt->SetMultithreadProtected(TRUE); if (!comp.init(gpu)) return false; RECT c{}; auto& a = o["crop"].a; if (a.size() == 4) c = {(LONG)a[0].d, (LONG)a[1].d, (LONG)(a[0].d + a[2].d), (LONG)(a[1].d + a[3].d)};
            if (k == "monitor") { POINT p{(LONG)o.num("x"), (LONG)o.num("y")}; sc = std::make_unique<ScreenCap>(); if (!sc->open(gpu, MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST), nullptr, c, o.b("cursor", true))) return false; }
            else if (k == "window") { sc = std::make_unique<ScreenCap>(); if (!sc->open(gpu, nullptr, (HWND)(intptr_t)(int64_t)o.num("hwnd"), c, o.b("cursor", true))) return false; }
            else { cam = std::make_unique<CamCap>(); cam->gpu = gpu; cam->id = o.str("id"); cam->file = o.str("file"); cam->wantW = (int)o.num("w", 1280); cam->wantH = (int)o.num("h", 720); cam->wantF = (int)o.num("fps", 30); cam->mirror = o.b("mirror"); cam->start(); }
        }
        std::string ak = o.str("audio", "none"); if (ak != "none") { au = std::make_unique<AudioCap>(); au->loop = ak == "sys"; au->id = o.str("audioId"); au->gain = (float)o.num("gain", 1); au->start(); } th = std::thread([this] { loop(); }); return true;
    }
    FrameP latest() { if (sc) { std::lock_guard<std::mutex> l(sc->mu); return sc->last; } if (cam) { std::lock_guard<std::mutex> l(cam->mu); return cam->last; } return nullptr; }
    double mediaAt(double q) { double r = -1; for (auto& s : segs) if (q >= s.a) r = s.m + (s.b > 0 ? std::min(q, s.b) : q) - s.a; return r; }   // 멈춘 동안은 흐르지 않는다
    double endM() { return segs.empty() ? 0 : segs.back().m + std::max(0.0, (segs.back().b > 0 ? segs.back().b : stopping ? stopQ : qnow()) - segs.back().a); }
    int go(const J& o, double q)
    {
        std::lock_guard<std::mutex> l(mu); if (fo) { setErr("이미 녹화 중"); return -1; } out = o.str("out"); part = outPart(out); fn = std::max(1, (int)o.num("fn", 30)); fd = std::max(1, (int)o.num("fd", 1)); std::string ext = out.substr(out.rfind('.') + 1); bool video = sc || cam; int r;
        if (video) { FrameP f = latest(); if (!f) { setErr("아직 화면이 들어오지 않습니다."); return -1; } W = (int)o.num("w", 0); H = (int)o.num("h", 0); if (W < 2 || H < 2) { W = f->w; H = f->h; } double k = std::min(1.0, std::min(7680.0 / W, 4320.0 / H)); W = std::max(64, (int)(W * k)) & ~1; H = std::max(64, (int)(H * k)) & ~1; }
        const char* cf = ext == "wav" ? "wav" : ext == "mkv" ? "matroska" : ext == "flac" ? "flac" : "mp4"; if ((r = avformat_alloc_output_context2(&fo, nullptr, cf, part.c_str())) < 0) { setErr("형식 %s", averr(r).c_str()); return -1; } bool gh = fo->oformat->flags & AVFMT_GLOBALHEADER; pk = av_packet_alloc();
        if (video)
        {
            J lo = o; { J y; y.t = J::BOOL; y.d = 1; lo.o.push_back({"live", y}); } bool okv = false; std::string vc = o.str("vcodec", "h264"); for (auto& n : encoderOrder(vc, o.str("encoder", "auto"), gpu->vendor))
            {
                bool sw = n.compare(0, 3, "lib") == 0; UINT need = n.find("nvenc") != std::string::npos ? 0x10DE : n.find("amf") != std::string::npos ? 0x1002 : 0; for (int z = !sw && gpu->avdev && need && gpu->vendor == need ? 1 : 0; z >= 0 && !okv; z--) { ve = openVideoEnc(n, W, H, {fn, fd}, {fd, fn}, lo, false, gh, gpu, z == 1); if (!ve) continue; fm = FrameMaker{}; fm.gpu = gpu; fm.comp = &comp; fm.w = W; fm.h = H; fm.ten = false; fm.d3d = z == 1; fm.enc = ve; if (!fm.init()) { avcodec_free_context(&ve); continue; } okv = true; encName = n; } if (okv) break;
            }
            if (!okv) { closeFile(); return -1; } vs = avformat_new_stream(fo, nullptr); vs->time_base = ve->time_base; vs->avg_frame_rate = {fn, fd}; avcodec_parameters_from_context(vs->codecpar, ve);
        }
        if (au)
        {
            const char* an = !strcmp(cf, "wav") ? "pcm_s24le" : !strcmp(cf, "flac") ? "flac" : "aac"; const AVCodec* c = avcodec_find_encoder_by_name(an); ae = avcodec_alloc_context3(c); ae->sample_rate = SR; AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO; av_channel_layout_copy(&ae->ch_layout, &st); const void* sf = nullptr; int nsf = 0; avcodec_get_supported_config(nullptr, c, AV_CODEC_CONFIG_SAMPLE_FORMAT, 0, &sf, &nsf); ae->sample_fmt = nsf ? ((const AVSampleFormat*)sf)[0] : AV_SAMPLE_FMT_FLTP; ae->bit_rate = 256000; ae->time_base = {1, SR}; if (gh) ae->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
            if ((r = avcodec_open2(ae, c, nullptr)) < 0) { setErr("%s: %s", an, averr(r).c_str()); closeFile(); return -1; } as = avformat_new_stream(fo, nullptr); as->time_base = ae->time_base; avcodec_parameters_from_context(as->codecpar, ae); swr_alloc_set_opts2(&sr1, &st, AV_SAMPLE_FMT_FLT, SR, &st, AV_SAMPLE_FMT_FLT, SR, 0, nullptr); av_opt_set_int(sr1, "swr_flags", SWR_FLAG_RESAMPLE, 0); swr_init(sr1); swr_alloc_set_opts2(&sr2, &st, ae->sample_fmt, SR, &st, AV_SAMPLE_FMT_FLT, SR, 0, nullptr); swr_init(sr2);
        }
        if ((r = avio_open(&fo->pb, part.c_str(), AVIO_FLAG_WRITE)) < 0) { setErr("파일을 만들 수 없음: %s", averr(r).c_str()); closeFile(); return -1; } AVDictionary* mo = nullptr; if (!strcmp(cf, "mp4")) av_dict_set(&mo, "movflags", "+hybrid_fragmented+frag_keyframe", 0); if (!strcmp(cf, "wav")) av_dict_set(&mo, "rf64", "auto", 0); r = avformat_write_header(fo, &mo); av_dict_free(&mo); if (r < 0) { setErr("머리말: %s", averr(r).c_str()); closeFile(); return -1; }
        wrote = true; segs.clear(); segs.push_back({q > 0 ? q : qnow(), 0, 0}); lastN = -1; apos = made = 0; fifo.clear(); frames = 0; dropped = 0; stopping = false; if (au) { std::lock_guard<std::mutex> g(au->mu); au->keep = true; } status = 1; return 0;
    }
    void pause(bool on, double q) { std::lock_guard<std::mutex> l(mu); if (!fo || segs.empty() || stopping) return; if (q <= 0) q = qnow(); auto& s = segs.back(); if (on && s.b <= 0) { s.b = std::max(q, s.a); status = 2; } else if (!on && s.b > 0) { segs.push_back({q, 0, s.m + s.b - s.a}); status = 1; } }
    /// 끝: 마지막 소리가 올 때까지 잠깐 기다렸다가 파일을 닫는다
    int stop(double q)
    {
        { std::lock_guard<std::mutex> l(mu); if (!fo) { setErr("%s", err.empty() ? "녹화 중이 아님" : err.c_str()); return -1; } stopQ = q > 0 ? q : qnow(); auto& s = segs.back(); if (s.b <= 0) s.b = std::max(stopQ, s.a); stopping = true; } double end = segs.back().m + segs.back().b - segs.back().a; if (au) while (qnow() < stopQ + 0.35) Sleep(10);
        std::lock_guard<std::mutex> l(mu); if (status < 0) { setErr("%s", err.c_str()); return -1; } bool ok = true; if (ae) ok = audio(true, end) && ok; if (ve) { ok = video(end, true) && ok; while (AVFrame* f = fm.pull()) { if (drain(ve, f, fo, vs, pk, 1) < 0) ok = false; av_frame_free(&f); } if (drain(ve, nullptr, fo, vs, pk, 1) < 0) ok = false; } if (ae && drain(ae, nullptr, fo, as, pk, 0) < 0) ok = false; int r = av_write_trailer(fo); if (r < 0) { setErr("마무리: %s", averr(r).c_str()); ok = false; }
        wrote = false; char b[400]; snprintf(b, sizeof b, "{\"seconds\":%.6f,\"start\":%.6f,\"frames\":%lld,\"dropped\":%d,\"w\":%d,\"h\":%d,\"fps\":%.3f,\"encoder\":\"%s\",\"zeroCopy\":%s,\"out\":", end, segs.front().a, (long long)frames, (int)dropped, W, H, (double)fn / fd, encName.c_str(), fm.d3d ? "true" : "false"); closeFile(); { if (au) { std::lock_guard<std::mutex> g(au->mu); au->keep = false; } } status = 0; if (!ok) return -1; if (!outDone(part, out)) return -1; done = true; part.clear(); gInfo = b + jesc(out) + "}"; return 0;
    }
    void closeFile() { if (fo && wrote) av_write_trailer(fo); wrote = false; fm = FrameMaker{}; av_packet_free(&pk); swr_free(&sr1); swr_free(&sr2); avcodec_free_context(&ve); avcodec_free_context(&ae); if (fo) { avio_closep(&fo->pb); avformat_free_context(fo); fo = nullptr; } vs = as = nullptr; }
    void bad(const std::string& e) { err = e; status = -1; logf("녹화 실패: %s", e.c_str()); }
    // 소리: 장치가 준 시각대로 놓는다. 비면 무음으로 채우고, 장치 시계가 조금 다르면 아주 조금씩 늘이거나 줄인다
    bool put(const float* s, int n)
    {
        std::vector<float> o((size_t)(n + 4096) * 2); const uint8_t* ip = (const uint8_t*)s; uint8_t* op = (uint8_t*)o.data(); int k = swr_convert(sr1, &op, n + 4096, n ? &ip : nullptr, n); if (k > 0) { fifo.insert(fifo.end(), o.begin(), o.begin() + (size_t)k * 2); made += k; }
        int fs = ae->frame_size > 0 ? ae->frame_size : 1024; size_t i = 0; while (fifo.size() - i >= (size_t)fs * 2) { if (!enc(fifo.data() + i, fs)) return false; i += (size_t)fs * 2; } fifo.erase(fifo.begin(), fifo.begin() + i); return true;
    }
    bool enc(const float* s, int n) { AVFrame* f = av_frame_alloc(); f->format = ae->sample_fmt; av_channel_layout_copy(&f->ch_layout, &ae->ch_layout); f->sample_rate = SR; f->nb_samples = n; av_frame_get_buffer(f, 0); const uint8_t* ip = (const uint8_t*)s; swr_convert(sr2, f->extended_data, n, &ip, n); f->pts = apos; apos += n; int r = drain(ae, f, fo, as, pk, 0); av_frame_free(&f); if (r < 0) { bad(averr(r)); return false; } return true; }
    int64_t atS() { return made + swr_get_delay(sr1, SR); }
    bool silence(int64_t n) { std::vector<float> z(4800 * 2, 0.f); while (n > 0) { int k = (int)std::min<int64_t>(n, 4800); if (!put(z.data(), k)) return false; n -= k; } return true; }
    bool audio(bool last, double end)
    {
        std::deque<Packet> q; { std::lock_guard<std::mutex> g(au->mu); double lim = qnow() - 0.06; while (!au->pk.empty() && (last || au->pk.front().q + au->pk.front().s.size() / 2 / (double)SR <= lim)) { q.push_back(std::move(au->pk.front())); au->pk.pop_front(); } }   // 방금 온 것은 잠깐 둔다: 그사이 멈추거나 끝내면 그 시각에 맞춰 자른다
        for (auto& p : q)
        {
            int n = (int)p.s.size() / 2; for (auto& s : segs)
            {
                double b = s.b > 0 ? s.b : 1e18; int i0 = (int)std::ceil((s.a - p.q) * SR - 1e-6), i1 = b > 1e17 ? n : (int)std::floor((b - p.q) * SR); i0 = std::max(0, i0); i1 = std::min(n, i1); if (i1 <= i0) continue; int64_t at = (int64_t)std::llround((s.m + p.q - s.a) * SR) + i0, cur = atS(); double df = (double)(at - cur);
                if (df > SR * 0.06) { if (!silence(at - cur)) return false; drift = 0; driftN = 0; } else if (df < -SR * 0.12) { int skip = (int)std::min<double>(i1 - i0, -df); i0 += skip; if (i0 >= i1) continue; drift = 0; driftN = 0; }
                else { drift = driftN ? drift * 0.97 + df * 0.03 : df; if (++driftN > 150) { driftN = 100; int c = std::fabs(drift) > SR * 0.002 ? (int)std::max(-120.0, std::min(120.0, drift)) : 0; swr_set_compensation(sr1, c, SR); } } if (!put(p.s.data() + (size_t)i0 * 2, i1 - i0)) return false;
            }
        }
        int64_t want = (int64_t)((last ? end : endM() - 0.3) * SR); if (atS() < want && !silence(want - atS())) return false;
        if (last) { if (!put(nullptr, 0)) return false; int64_t left = (int64_t)std::llround(end * SR) - apos; int have = (int)(fifo.size() / 2); if (left > have) { fifo.resize((size_t)left * 2, 0.f); have = (int)left; } int fs = ae->frame_size > 0 ? ae->frame_size : 1024; size_t i = 0; while (left > 0) { int n = (int)std::min<int64_t>(left, fs); if (!enc(fifo.data() + i, n)) return false; i += (size_t)n * 2; left -= n; } fifo.clear(); } return true;
    }
    bool video(double m, bool last)
    {
        int64_t n = (int64_t)std::floor(m * fn / fd + 1e-6); if (last) n = std::max<int64_t>(0, (int64_t)std::llround(m * fn / fd) - 1); if (n <= lastN) return true; if (lastN >= 0 && n > lastN + 1) dropped += (int)(n - lastN - 1); FrameP f = latest(); if (!f) return true; Clip c; c.opacity.v = 1; c.scale.v = 1; auto g = comp.place(f, 0, 1, c, 0, W, H, H, nullptr); if (!g) { bad(lastErr()); return false; }
        AVFrame* a = fm.push(*g, n); if (!a && fm.d3d) { bad(lastErr()); return false; } if (a) { int r = drain(ve, a, fo, vs, pk, 1); av_frame_free(&a); if (r < 0) { bad(averr(r)); return false; } } lastN = n; frames++; return true;
    }
    void preview()
    {
        HWND h = hwnd; int w = pw, hh = ph; if (!h || w < 2 || hh < 2 || !gpu) return; FrameP f = latest(); std::lock_guard<std::recursive_mutex> g(gpu->mu); if (h != cwnd) { chain.Reset(); cwnd = h; cw = ch = 0; } if (chain && (w != cw || hh != ch)) { gpu->ctx->ClearState(); if (FAILED(chain->ResizeBuffers(2, w, hh, DXGI_FORMAT_UNKNOWN, 0))) chain.Reset(); cw = w; ch = hh; }
        if (!chain) { ComPtr<IDXGIDevice> dd; gpu->dev.As(&dd); ComPtr<IDXGIAdapter> ad; dd->GetAdapter(&ad); ComPtr<IDXGIFactory2> fa; ad->GetParent(IID_PPV_ARGS(&fa)); DXGI_SWAP_CHAIN_DESC1 d{}; d.Width = w; d.Height = hh; d.Format = DXGI_FORMAT_B8G8R8A8_UNORM; d.SampleDesc.Count = 1; d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT; d.BufferCount = 2; d.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD; d.Scaling = DXGI_SCALING_NONE; if (FAILED(fa->CreateSwapChainForHwnd(gpu->dev.Get(), h, &d, nullptr, nullptr, &chain))) return; fa->MakeWindowAssociation(h, DXGI_MWA_NO_ALT_ENTER | DXGI_MWA_NO_WINDOW_CHANGES); cw = w; ch = hh; }
        ComPtr<ID3D11Texture2D> bb; if (FAILED(chain->GetBuffer(0, IID_PPV_ARGS(&bb)))) return; ComPtr<ID3D11RenderTargetView> rt; gpu->dev->CreateRenderTargetView(bb.Get(), nullptr, &rt); float bg[4] = {(back >> 16 & 255) / 255.f, (back >> 8 & 255) / 255.f, (back & 255) / 255.f, 1}; gpu->ctx->ClearRenderTargetView(rt.Get(), bg);
        if (f) { double k = std::min((double)w / f->w, (double)hh / f->h); int vw = std::max(2, (int)(f->w * k)), vh = std::max(2, (int)(f->h * k)); Clip c; c.opacity.v = 1; c.scale.v = 1; auto t = comp.place(f, 0, 1, c, 0, vw, vh, vh, nullptr); if (t) { RECT r{(w - vw) / 2, (hh - vh) / 2, (w - vw) / 2 + vw, (hh - vh) / 2 + vh}; comp.copyTo(*t, rt.Get(), w, hh, r, back); } } chain->Present(0, 0);
    }
    void loop()
    {
        CoInitializeEx(nullptr, COINIT_MULTITHREADED); timeBeginPeriod(1); SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_ABOVE_NORMAL); double pv = 0;
        while (!quit)
        {
            { std::lock_guard<std::mutex> l(mu); if (fo && !stopping && status == 1) { double m = mediaAt(qnow()); if (ve && m >= 0) video(m, false); if (ae && status == 1) audio(false, 0); if (fo->pb) { bytes = avio_tell(fo->pb); if (qnow() - flushQ > 1) { flushQ = qnow(); avio_flush(fo->pb); } } } } double q = qnow(); if (q - pv > (status == 1 ? 1.0 / 20 : 1.0 / 30)) { pv = q; preview(); }
            double w = 5; if (ve && status == 1 && !segs.empty()) { double m = mediaAt(qnow()); w = m < 0 ? 1 : std::min(10.0, ((double)(lastN + 1) * fd / fn - m) * 1000); } if (w > 0.5) Sleep((DWORD)std::max(1.0, w));
        }
        timeEndPeriod(1); CoUninitialize();
    }
};
#pragma comment(lib, "avcodec.lib")
/// 마이크 · 스피커 · 카메라 이름표 (장치를 켜지 않는다)
static std::string devices()
{
    std::string r = "{"; ComPtr<IMMDeviceEnumerator> en; CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&en));
    for (int k = 0; k < 2; k++)
    {
        r += k ? ",\"outs\":[" : "\"mics\":["; ComPtr<IMMDeviceCollection> c; ComPtr<IMMDevice> df; LPWSTR did = nullptr; std::wstring def; if (en) { if (SUCCEEDED(en->GetDefaultAudioEndpoint(k ? eRender : eCapture, eConsole, &df)) && SUCCEEDED(df->GetId(&did))) { def = did; CoTaskMemFree(did); } en->EnumAudioEndpoints(k ? eRender : eCapture, DEVICE_STATE_ACTIVE, &c); } UINT n = 0; if (c) c->GetCount(&n); bool first = true;
        for (UINT i = 0; i < n; i++) { ComPtr<IMMDevice> d; c->Item(i, &d); LPWSTR id = nullptr; if (FAILED(d->GetId(&id))) continue; ComPtr<IPropertyStore> ps; PROPVARIANT v; PropVariantInit(&v); std::string nm; if (SUCCEEDED(d->OpenPropertyStore(STGM_READ, &ps)) && SUCCEEDED(ps->GetValue(PKEY_Device_FriendlyName, &v)) && v.vt == VT_LPWSTR) nm = utf8(v.pwszVal); PropVariantClear(&v); r += std::string(first ? "" : ",") + "{\"id\":" + jesc(utf8(id)) + ",\"name\":" + jesc(nm) + ",\"def\":" + (def == id ? "true" : "false"); ComPtr<IAudioEndpointVolume> ev; BOOL mt = FALSE; float lv = 1; if (SUCCEEDED(d->Activate(__uuidof(IAudioEndpointVolume), CLSCTX_ALL, nullptr, (void**)ev.GetAddressOf()))) { ev->GetMute(&mt); ev->GetMasterVolumeLevelScalar(&lv); } char vb[64]; snprintf(vb, sizeof vb, ",\"mute\":%s,\"vol\":%.3f}", mt ? "true" : "false", lv); r += vb; first = false; CoTaskMemFree(id); } r += "]";
    }
    r += ",\"cams\":["; if (!mfOk()) return r + "]}"; MFStartup(MF_VERSION, MFSTARTUP_LITE); ComPtr<IMFAttributes> a; MFCreateAttributes(&a, 1); a->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID); IMFActivate** l = nullptr; UINT32 n = 0; bool first = true; if (SUCCEEDED(MFEnumDeviceSources(a.Get(), &l, &n))) { for (UINT32 i = 0; i < n; i++) { WCHAR *nm = nullptr, *id = nullptr; UINT32 z; l[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME, &nm, &z); l[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK, &id, &z); if (id) { r += std::string(first ? "" : ",") + "{\"id\":" + jesc(utf8(id)) + ",\"name\":" + jesc(nm ? utf8(nm) : "") + "}"; first = false; } CoTaskMemFree(nm); CoTaskMemFree(id); l[i]->Release(); } CoTaskMemFree(l); } MFShutdown(); return r + "]}";
}
API int __stdcall en_devices(char* out, int cap) { std::string s; std::thread t([&] { CoInitializeEx(nullptr, COINIT_MULTITHREADED); s = devices(); CoUninitialize(); }); t.join(); int n = (int)s.size(); if (n + 1 > cap) return -(n + 1); memcpy(out, s.c_str(), n + 1); return n; }
API double __stdcall en_now() { return qnow(); }
API void* __stdcall en_rec_open(const char* json) { J o; if (!J::parse(json, o)) return nullptr; auto r = std::make_unique<Rec>(); if (!r->open(o)) return nullptr; return r.release(); }
API void __stdcall en_rec_close(void* h) { delete (Rec*)h; }
API void __stdcall en_rec_attach(void* h, HWND w, int cx, int cy, uint32_t back) { auto& r = *(Rec*)h; if (r.gpu) { std::lock_guard<std::recursive_mutex> l(r.gpu->mu); r.pw = cx; r.ph = cy; r.back = back; r.hwnd = w; if (!w) { r.chain.Reset(); r.cwnd = nullptr; } } }
API int __stdcall en_rec_go(void* h, const char* json, double q) { J o; if (!J::parse(json, o)) return -1; return ((Rec*)h)->go(o, q); }
API void __stdcall en_rec_pause(void* h, int on, double q) { ((Rec*)h)->pause(on != 0, q); }
API int __stdcall en_rec_stop(void* h, double q) { return ((Rec*)h)->stop(q); }
API void __stdcall en_rec_state(void* h, RecState* s)
{
    auto& r = *(Rec*)h; memset(s, 0, sizeof *s); s->status = r.status; FrameP f = r.latest(); s->w = f ? f->w : 0; s->h = f ? f->h : 0; s->frames = r.frames; s->dropped = r.dropped; s->bytes = r.bytes; if (r.sc && r.sc->closed) s->flags |= 1; if ((r.sc || r.cam) && !f) s->flags |= 2; if (r.cam && r.cam->failed) s->flags |= 4; if (r.au) { s->l = r.au->l.exchange(0); s->r = r.au->r.exchange(0); if (r.au->failed) s->flags |= 8; } { std::lock_guard<std::mutex> l(r.mu); s->secs = r.endM(); }
}
API const char* __stdcall en_rec_error(void* h) { static thread_local std::string e; auto& r = *(Rec*)h; e.clear(); if (r.cam) { std::lock_guard<std::mutex> l(r.cam->mu); e = r.cam->err; } if (e.empty() && r.au) { std::lock_guard<std::mutex> l(r.au->mu); e = r.au->err; } if (e.empty()) e = r.err; return e.c_str(); }
