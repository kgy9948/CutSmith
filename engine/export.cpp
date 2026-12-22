// 내보내기: 합성 → (GPU 안에서) YUV → 하드웨어 또는 소프트웨어 인코더 → 파일. 메모리는 프레임 몇 장 분만 쓴다.
#include "en.h"
thread_local std::string gInfo;
std::string outPart(const std::string& o) { size_t d = o.rfind('.'); return (d == std::string::npos ? o : o.substr(0, d)) + ".enpart" + (d == std::string::npos ? "" : o.substr(d)); }
bool outDone(const std::string& p, const std::string& o) { if (MoveFileExW(wide(p).c_str(), wide(o).c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return true; setErr("파일을 옮길 수 없음 (%lu)", GetLastError()); return false; }
std::vector<std::string> encoderOrder(const std::string& codec, const std::string& want, UINT vendor)
{
    std::vector<std::string> r; auto hw = [&](const char* s) { std::string n = codec + "_" + s; if (std::find(r.begin(), r.end(), n) == r.end()) r.push_back(n); }; std::string sw = codec == "h264" ? "libx264" : codec == "hevc" ? "libx265" : codec == "av1" ? "libsvtav1" : codec == "prores" ? "prores_ks" : codec;
    if (codec == "prores") return {sw}; if (want == "nvenc" || want == "amf" || want == "qsv") hw(want.c_str());
    if (want == "auto" || want.empty()) { if (vendor == 0x10DE) hw("nvenc"); if (vendor == 0x1002) hw("amf"); if (vendor == 0x8086) hw("qsv"); hw("nvenc"); hw("qsv"); hw("amf"); }
    r.push_back(sw); return r;
}
AVCodecContext* openVideoEnc(const std::string& name, int w, int h, AVRational fps, AVRational tb, const J& o, bool ten, bool global, GpuP gpu, bool d3d)
{
    const AVCodec* c = avcodec_find_encoder_by_name(name.c_str()); if (!c) { setErr("인코더 없음: %s", name.c_str()); return nullptr; }
    AVCodecContext* e = avcodec_alloc_context3(c); e->width = w; e->height = h; e->time_base = tb; e->framerate = fps; e->sample_aspect_ratio = {1, 1}; e->colorspace = AVCOL_SPC_BT709; e->color_primaries = AVCOL_PRI_BT709; e->color_trc = AVCOL_TRC_BT709; e->color_range = AVCOL_RANGE_MPEG; e->chroma_sample_location = AVCHROMA_LOC_LEFT;
    double f = av_q2d(fps); e->gop_size = std::max(1, (int)o.num("gop", std::lround(f * 2))); int q = (int)o.num("q", 20); int64_t br = (int64_t)(o.num("kbps", 0) * 1000); bool sw = name.compare(0, 3, "lib") == 0, prores = name == "prores_ks"; int speed = (int)o.num("speed", 1);   // 0 빠르게 · 1 보통 · 2 화질
    AVDictionary* d = nullptr; auto S = [&](const char* k, const std::string& v) { av_dict_set(&d, k, v.c_str(), 0); }; auto I = [&](const char* k, int64_t v) { av_dict_set_int(&d, k, v, 0); };
    e->pix_fmt = prores ? AV_PIX_FMT_YUV422P10LE : sw ? (ten ? AV_PIX_FMT_YUV420P10LE : AV_PIX_FMT_YUV420P) : ten ? AV_PIX_FMT_P010LE : AV_PIX_FMT_NV12;
    if (br > 0) { e->bit_rate = br; e->rc_max_rate = br * 3 / 2; e->rc_buffer_size = (int)std::min<int64_t>(INT_MAX, br * 2); }
    if (name == "libx264") { S("preset", speed == 0 ? "veryfast" : speed == 2 ? "slow" : "medium"); if (!br) I("crf", q); }
    else if (name == "libx265") { S("preset", speed == 0 ? "ultrafast" : speed == 2 ? "medium" : "fast"); if (!br) I("crf", q + 2); S("x265-params", "log-level=none"); }
    else if (name == "libsvtav1") { I("preset", speed == 0 ? 9 : speed == 2 ? 6 : 8); if (!br) I("crf", std::min(63, q * 3 / 2 + 2)); }
    else if (prores) { I("profile", (int)o.num("prores", 3)); S("vendor", "apl0"); }
    else if (name.find("_nvenc") != std::string::npos) { S("preset", speed == 0 ? "p3" : speed == 2 ? "p6" : "p5"); S("tune", "hq"); S("rc", "vbr"); if (!br) { I("cq", name[0] == 'a' ? q * 3 / 2 + 2 : q); e->bit_rate = 0; } I("spatial-aq", 1); }
    else if (name.find("_amf") != std::string::npos) { S("usage", "transcoding"); S("quality", speed == 0 ? "speed" : speed == 2 ? "quality" : "balanced"); if (!br) { S("rc", "cqp"); int k = name[0] == 'a' ? q * 5 : q; I("qp_i", k); I("qp_p", k + (name[0] == 'a' ? 10 : 2)); if (name[1] == '2') I("qp_b", k + 4); } else S("rc", "vbr_peak"); if (name[0] == 'h' && name[1] == 'e') S("header_insertion_mode", "gop"); }
    else if (name.find("_qsv") != std::string::npos) { S("preset", speed == 0 ? "veryfast" : speed == 2 ? "slow" : "medium"); if (!br) e->global_quality = q + 2; }
    if (name == "hevc_amf" || name == "libx265" || name == "hevc_nvenc" || name == "hevc_qsv") e->codec_tag = MKTAG('h', 'v', 'c', '1');
    if (ten && c->id == AV_CODEC_ID_HEVC) { e->profile = AV_PROFILE_HEVC_MAIN_10; if (name == "hevc_amf") S("profile", "main10"); }
    if (global) e->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
    if (d3d && !sw)
    {
        AVBufferRef* fr = av_hwframe_ctx_alloc(gpu->avdev); auto* fc = (AVHWFramesContext*)fr->data; fc->format = AV_PIX_FMT_D3D11; fc->sw_format = e->pix_fmt; fc->width = w; fc->height = h; ((AVD3D11VAFramesContext*)fc->hwctx)->BindFlags = D3D11_BIND_RENDER_TARGET; int r = av_hwframe_ctx_init(fr);
        if (r < 0) { setErr("GPU 프레임 풀: %s", averr(r).c_str()); av_buffer_unref(&fr); av_dict_free(&d); avcodec_free_context(&e); return nullptr; } e->pix_fmt = AV_PIX_FMT_D3D11; e->hw_frames_ctx = fr; e->hw_device_ctx = av_buffer_ref(gpu->avdev);
    }
    int r = avcodec_open2(e, c, &d); av_dict_free(&d); if (r < 0) { setErr("%s: %s", name.c_str(), averr(r).c_str()); avcodec_free_context(&e); return nullptr; } return e;
}
/// 그림 한 장을 인코더에 넣을 수 있는 AVFrame 으로 (D3D11 그대로, 또는 읽어 와서)
struct FrameMaker
{
    GpuP gpu; Compositor* comp; int w, h; bool ten, d3d; AVCodecContext* enc; ComPtr<ID3D11Texture2D> rtTex, stg[3]; ComPtr<ID3D11RenderTargetView> ry, ruv; int64_t wr = 0, rd = 0; int64_t ptsQ[3] = {}; AVFrame* pool = nullptr;
    ~FrameMaker() { av_frame_free(&pool); }
    bool rtvs(ID3D11Texture2D* t, UINT slice, UINT arr, ComPtr<ID3D11RenderTargetView>& y, ComPtr<ID3D11RenderTargetView>& uv) { D3D11_RENDER_TARGET_VIEW_DESC d{}; if (arr > 1) { d.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2DARRAY; d.Texture2DArray.FirstArraySlice = slice; d.Texture2DArray.ArraySize = 1; } else d.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D; d.Format = ten ? DXGI_FORMAT_R16_UNORM : DXGI_FORMAT_R8_UNORM; HRESULT hr = gpu->dev->CreateRenderTargetView(t, &d, &y); if (SUCCEEDED(hr)) { d.Format = ten ? DXGI_FORMAT_R16G16_UNORM : DXGI_FORMAT_R8G8_UNORM; hr = gpu->dev->CreateRenderTargetView(t, &d, &uv); } if (FAILED(hr)) setErr("YUV 렌더 대상 %s", hrStr(hr).c_str()); return SUCCEEDED(hr); }
    bool init()
    {
        if (d3d) return true; D3D11_TEXTURE2D_DESC d{(UINT)w, (UINT)h, 1, 1, ten ? DXGI_FORMAT_P010 : DXGI_FORMAT_NV12, {1, 0}, D3D11_USAGE_DEFAULT, D3D11_BIND_RENDER_TARGET, 0, 0}; HRESULT hr = gpu->dev->CreateTexture2D(&d, nullptr, &rtTex); if (FAILED(hr)) { setErr("YUV 텍스처 %s", hrStr(hr).c_str()); return false; }
        if (!rtvs(rtTex.Get(), 0, 1, ry, ruv)) return false; d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; for (auto& s : stg) if (FAILED(gpu->dev->CreateTexture2D(&d, nullptr, &s))) return false; return true;
    }
    AVFrame* push(GTex& t, int64_t pts)   // 읽어 오는 방식은 두 장 늦게 나온다 (GPU 를 기다리지 않도록)
    {
        if (d3d)
        {
            AVFrame* f = av_frame_alloc(); int r = av_hwframe_get_buffer(enc->hw_frames_ctx, f, 0); if (r < 0) { setErr("GPU 프레임: %s", averr(r).c_str()); av_frame_free(&f); return nullptr; }
            auto* tx = (ID3D11Texture2D*)f->data[0]; D3D11_TEXTURE2D_DESC d; tx->GetDesc(&d); ComPtr<ID3D11RenderTargetView> y, uv; if (!rtvs(tx, (UINT)(intptr_t)f->data[1], d.ArraySize, y, uv)) { av_frame_free(&f); return nullptr; }
            comp->toYuv(t, y.Get(), uv.Get(), w, h, ten); { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->Flush(); } f->pts = pts; return f;
        }
        comp->toYuv(t, ry.Get(), ruv.Get(), w, h, ten); { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->CopyResource(stg[wr % 3].Get(), rtTex.Get()); gpu->ctx->Flush(); } ptsQ[wr % 3] = pts; wr++; return wr - rd >= 3 ? pull() : nullptr;
    }
    AVFrame* pull()
    {
        if (d3d || rd >= wr) return nullptr; int i = (int)(rd++ % 3); D3D11_MAPPED_SUBRESOURCE m; std::lock_guard<std::recursive_mutex> l(gpu->mu); if (FAILED(gpu->ctx->Map(stg[i].Get(), 0, D3D11_MAP_READ, 0, &m))) return nullptr;
        AVFrame* f = av_frame_alloc(); f->format = enc->pix_fmt; f->width = w; f->height = h; f->pts = ptsQ[i]; av_frame_get_buffer(f, 0); const uint8_t *Y = (uint8_t*)m.pData, *C = Y + (size_t)m.RowPitch * h; int b = ten ? 2 : 1;
        if (enc->pix_fmt == AV_PIX_FMT_NV12 || enc->pix_fmt == AV_PIX_FMT_P010LE) { av_image_copy_plane(f->data[0], f->linesize[0], Y, m.RowPitch, w * b, h); av_image_copy_plane(f->data[1], f->linesize[1], C, m.RowPitch, w * b, h / 2); }
        else if (!ten) { av_image_copy_plane(f->data[0], f->linesize[0], Y, m.RowPitch, w, h); for (int y = 0; y < h / 2; y++) { const uint8_t* s = C + (size_t)y * m.RowPitch; uint8_t *u = f->data[1] + (size_t)y * f->linesize[1], *v = f->data[2] + (size_t)y * f->linesize[2]; for (int x = 0; x < w / 2; x++) { u[x] = s[x * 2]; v[x] = s[x * 2 + 1]; } } }
        else { bool p422 = enc->pix_fmt == AV_PIX_FMT_YUV422P10LE; for (int y = 0; y < h; y++) { auto* s = (const uint16_t*)(Y + (size_t)y * m.RowPitch); auto* o = (uint16_t*)(f->data[0] + (size_t)y * f->linesize[0]); for (int x = 0; x < w; x++) o[x] = s[x] >> 6; } for (int y = 0; y < (p422 ? h : h / 2); y++) { auto* s = (const uint16_t*)(C + (size_t)(p422 ? y / 2 : y) * m.RowPitch); auto *u = (uint16_t*)(f->data[1] + (size_t)y * f->linesize[1]), *v = (uint16_t*)(f->data[2] + (size_t)y * f->linesize[2]); for (int x = 0; x < w / 2; x++) { u[x] = s[x * 2] >> 6; v[x] = s[x * 2 + 1] >> 6; } } }
        gpu->ctx->Unmap(stg[i].Get(), 0); return f;
    }
};
static int drain(AVCodecContext* e, AVFrame* f, AVFormatContext* o, AVStream* st, AVPacket* p, int64_t durTb)
{
    int r = avcodec_send_frame(e, f); if (r < 0 && r != AVERROR_EOF) return r; while ((r = avcodec_receive_packet(e, p)) >= 0) { p->stream_index = st->index; if (durTb > 0 && p->duration <= 0) p->duration = durTb; av_packet_rescale_ts(p, e->time_base, st->time_base); r = av_interleaved_write_frame(o, p); if (r < 0) return r; } return r == AVERROR(EAGAIN) || r == AVERROR_EOF ? 0 : r;
}
static const char* fmtOf(const std::string& c) { return c == "mkv" ? "matroska" : c == "webm" ? "webm" : c == "mov" ? "mov" : c == "m4a" ? "ipod" : c == "mp3" ? "mp3" : c == "wav" ? "wav" : c == "flac" ? "flac" : c == "ogg" || c == "opus" ? "ogg" : "mp4"; }
// 한 인코더로 한 번. 0 = 끝, 1 = 취소, <0 = 실패 (*early 면 다음 인코더로 다시 해 볼 만함)
static int runOnce(const J& job, const Timeline& tl, const std::string& vname, bool d3d, bool ten, GpuP gpu, const std::string& part, ProgressFn cb, void* user, bool& early)
{
    early = true; std::string cont = job.str("container", "mp4"); bool video = !vname.empty(); std::string ac = job.str("acodec", "aac"); bool audio = ac != "none"; int w = (int)job.num("w", tl.w) & ~1, h = (int)job.num("h", tl.h) & ~1; AVRational fps{(int)job.num("fn", tl.fn), (int)job.num("fd", tl.fd)}; tick T0 = job.tk("start"), T1 = job.tk("end", tl.dur); if (T1 <= T0) T1 = tl.dur; tick dur = T1 - T0; if (dur <= 0) { setErr("내보낼 구간이 비어 있음"); early = false; return -1; }
    int64_t N = std::max<int64_t>(1, av_rescale_rnd(dur, fps.num, TPS * fps.den, AV_ROUND_NEAR_INF)), A = av_rescale(dur, SR, TPS); AVFormatContext* o = nullptr; AVCodecContext *ve = nullptr, *ae = nullptr; AVStream *vs = nullptr, *as = nullptr; AVPacket* pk = av_packet_alloc(); SwrContext* swr = nullptr; AVFrame* af = nullptr; int ret = -1; std::unique_ptr<Compositor> comp; Mixer mix; FrameMaker fm{};
    do
    {
        int r = avformat_alloc_output_context2(&o, nullptr, fmtOf(cont), part.c_str()); if (r < 0) { setErr("형식 %s: %s", cont.c_str(), averr(r).c_str()); early = false; break; } bool gh = o->oformat->flags & AVFMT_GLOBALHEADER;
        if (video)
        {
            comp = std::make_unique<Compositor>(); comp->depth = ten ? 10 : 8; comp->hq = job.b("hq"); comp->fxDir = job.str("fxDir"); comp->cacheDir = job.str("cacheDir"); if (!comp->init(gpu)) break; ve = openVideoEnc(vname, w, h, fps, av_inv_q(fps), job, ten || vname == "prores_ks", gh, gpu, d3d); if (!ve) break;
            vs = avformat_new_stream(o, nullptr); vs->time_base = ve->time_base; vs->avg_frame_rate = fps; avcodec_parameters_from_context(vs->codecpar, ve); fm.gpu = gpu; fm.comp = comp.get(); fm.w = w; fm.h = h; fm.ten = ten || vname == "prores_ks"; fm.d3d = d3d; fm.enc = ve; if (!fm.init()) break;
        }
        if (audio)
        {
            const char* an = ac == "mp3" ? "libmp3lame" : ac == "opus" ? "libopus" : ac == "flac" ? "flac" : ac == "pcm" ? "pcm_s16le" : ac == "pcm24" ? "pcm_s24le" : "aac"; const AVCodec* c = avcodec_find_encoder_by_name(an); if (!c) { setErr("인코더 없음: %s", an); early = false; break; }
            ae = avcodec_alloc_context3(c); ae->sample_rate = SR; AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO; av_channel_layout_copy(&ae->ch_layout, &st); const void* sf = nullptr; int nsf = 0; avcodec_get_supported_config(nullptr, c, AV_CODEC_CONFIG_SAMPLE_FORMAT, 0, &sf, &nsf); ae->sample_fmt = nsf ? ((const AVSampleFormat*)sf)[0] : AV_SAMPLE_FMT_FLTP; ae->bit_rate = (int64_t)(job.num("akbps", 192) * 1000); ae->time_base = {1, SR}; if (gh) ae->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
            if ((r = avcodec_open2(ae, c, nullptr)) < 0) { setErr("%s: %s", an, averr(r).c_str()); early = false; break; } as = avformat_new_stream(o, nullptr); as->time_base = ae->time_base; avcodec_parameters_from_context(as->codecpar, ae); swr_alloc_set_opts2(&swr, &st, ae->sample_fmt, SR, &st, AV_SAMPLE_FMT_FLT, SR, 0, nullptr); swr_init(swr);
        }
        for (auto& m : job["meta"].o) if (!m.second.s.empty()) av_dict_set(&o->metadata, m.first.c_str(), m.second.s.c_str(), 0);
        auto& ch = job["chapters"].a; if (!ch.empty()) { o->chapters = (AVChapter**)av_calloc(ch.size(), sizeof(void*)); for (size_t i = 0; i < ch.size(); i++) { tick a = ch[i].tk("t") - T0, b = i + 1 < ch.size() ? ch[i + 1].tk("t") - T0 : dur; if (a < 0 || a >= dur || b <= a) continue; auto* c = (AVChapter*)av_mallocz(sizeof(AVChapter)); c->id = i; c->time_base = {1, 1000}; c->start = av_rescale(a, 1000, TPS); c->end = av_rescale(std::min(b, dur), 1000, TPS); av_dict_set(&c->metadata, "title", ch[i].str("title").c_str(), 0); o->chapters[o->nb_chapters++] = c; } }
        if ((r = avio_open(&o->pb, part.c_str(), AVIO_FLAG_WRITE)) < 0) { setErr("파일을 만들 수 없음: %s", averr(r).c_str()); early = false; break; }
        AVDictionary* mo = nullptr; if (cont == "mp4" || cont == "mov" || cont == "m4a") av_dict_set(&mo, "movflags", "+faststart", 0); r = avformat_write_header(o, &mo); av_dict_free(&mo); if (r < 0) { setErr("머리말: %s", averr(r).c_str()); break; }
        int fs = ae ? (ae->frame_size > 0 ? ae->frame_size : 1024) : 0; std::vector<float> ab((size_t)fs * 2); int64_t apos = 0, a0 = T0 / TPSMP; bool cancel = false, bad = false;
        auto pushAudio = [&](tick until) { while (ae && apos < A && apos * TPSMP <= until) { int n = (int)std::min<int64_t>(fs, A - apos); mix.render(tl, a0 + apos, n, ab.data()); af = av_frame_alloc(); af->format = ae->sample_fmt; av_channel_layout_copy(&af->ch_layout, &ae->ch_layout); af->sample_rate = SR; af->nb_samples = n; av_frame_get_buffer(af, 0); const uint8_t* ip = (uint8_t*)ab.data(); swr_convert(swr, af->extended_data, n, &ip, n); af->pts = apos; apos += n; int q = drain(ae, af, o, as, pk, 0); av_frame_free(&af); if (q < 0) { setErr("소리 인코딩: %s", averr(q).c_str()); return false; } } return true; };
        LARGE_INTEGER qf, q0, q1; QueryPerformanceFrequency(&qf); QueryPerformanceCounter(&q0); int64_t last = -1;
        auto prog = [&](int64_t i) { QueryPerformanceCounter(&q1); double s = (double)(q1.QuadPart - q0.QuadPart) / qf.QuadPart; if ((int64_t)(s * 5) == last) return false; last = (int64_t)(s * 5); char b[96]; snprintf(b, sizeof b, "%s%s|%.1f", vname.c_str(), d3d ? "+gpu" : "", s > 0 ? i / s : 0); return cb && cb(video ? (double)i / N : (double)apos / std::max<int64_t>(1, A), b, user) != 0; };
        if (!video) { while (apos < A) { if (!pushAudio(apos * TPSMP + TPS / 2)) { bad = true; break; } if (prog(0)) { cancel = true; break; } } }
        else for (int64_t i = 0; i < N; i++)
        {
            tick t = T0 + av_rescale(i, TPS * fps.den, fps.num); auto g = comp->render(tl, std::min(t, std::max<tick>(0, tl.dur - 1)), w, h); if (!g) { bad = true; break; } comp->useProxy = false; AVFrame* f = fm.push(*g, i); if (!f && d3d) { bad = true; break; }
            if (f) { if (f->pts == 0) f->pict_type = AV_PICTURE_TYPE_NONE; r = drain(ve, f, o, vs, pk, 1); av_frame_free(&f); if (r < 0) { setErr("%s: %s", vname.c_str(), averr(r).c_str()); bad = true; break; } }
            if (!pushAudio(t - T0)) { bad = true; early = false; break; } if (i > 60) early = false; if (prog(i + 1)) { cancel = true; break; }
        }
        if (!cancel && !bad) { while (AVFrame* f = fm.gpu ? fm.pull() : nullptr) { r = drain(ve, f, o, vs, pk, 1); av_frame_free(&f); if (r < 0) { bad = true; setErr("%s: %s", vname.c_str(), averr(r).c_str()); break; } } if (!bad && !pushAudio(INT64_MAX)) bad = true; }
        if (!cancel && !bad) { if (ve && (r = drain(ve, nullptr, o, vs, pk, 1)) < 0) bad = true; if (ae && (r = drain(ae, nullptr, o, as, pk, 0)) < 0) bad = true; if (!bad && (r = av_write_trailer(o)) < 0) bad = true; if (bad) setErr("마무리: %s", averr(r).c_str()); }
        if (cancel) { ret = 1; early = false; break; } if (bad) break; QueryPerformanceCounter(&q1); double s = (double)(q1.QuadPart - q0.QuadPart) / qf.QuadPart; char b[256]; snprintf(b, sizeof b, "{\"encoder\":\"%s\",\"zeroCopy\":%s,\"frames\":%lld,\"seconds\":%.3f,\"fps\":%.1f,\"gpu\":", vname.c_str(), d3d ? "true" : "false", (long long)(video ? N : 0), s, video && s > 0 ? N / s : 0); gInfo = b + jesc(gpu ? gpu->name : "") + "}"; ret = 0;
    } while (false);
    av_packet_free(&pk); swr_free(&swr); avcodec_free_context(&ve); avcodec_free_context(&ae); if (o) { avio_closep(&o->pb); avformat_free_context(o); } return ret;
}
int exportTimeline(const J& job, ProgressFn cb, void* user)
{
    auto tl = Timeline::parse(job["timeline"]); if (!tl) return -1; std::string out = job.str("out"), part = outPart(out), vc = job.str("vcodec", "h264"); bool ten = job.b("ten"); int r = -1; bool early = true; std::string first;
    if (vc == "none") { r = runOnce(job, *tl, "", false, false, nullptr, part, cb, user, early); }
    else
    {
        auto gpu = Gpu::create(gOpts.adapter, job.b("warp")); if (!gpu) return -1; gpu->poolCap = 128u << 20; bool done = false;
        for (auto& n : encoderOrder(vc, job.str("encoder", "auto"), gpu->vendor))
        {
            bool sw = n.compare(0, 3, "lib") == 0 || n == "prores_ks"; UINT need = n.find("nvenc") != std::string::npos ? 0x10DE : n.find("amf") != std::string::npos ? 0x1002 : 0;   // 그리는 GPU 와 인코더가 같은 회사일 때만 GPU 안에서 바로 넘긴다. QSV 는 시스템 메모리로
            for (int z = !sw && gpu->avdev && need && gpu->vendor == need && !job.b("noZeroCopy") ? 1 : 0; z >= 0; z--) { r = runOnce(job, *tl, n, z == 1, ten, gpu, part, cb, user, early); if (r >= 0 || !early) { done = true; break; } logf("내보내기: %s%s 실패 → 다음 (%s)", n.c_str(), z ? " (GPU 직결)" : "", lastErr().c_str()); if (first.empty()) first = lastErr(); }
            if (done) break;
        }
        if (r < 0 && !first.empty() && early) setErr("%s", first.c_str());
    }
    if (r != 0) { DeleteFileW(wide(part).c_str()); return r; } return outDone(part, out) ? 0 : -1;
}
int makeProxy(const J& job, ProgressFn cb, void* user)
{
    std::string src = job.str("src"), out = job.str("out"), part = outPart(out); int H = (int)job.num("h", 540); auto gpu = Gpu::create(gOpts.adapter, false); if (!gpu) return -1; Compositor comp; if (!comp.init(gpu)) return -1; int ret = -1;
    for (int attempt = 0; attempt < 6 && ret < 0; attempt++)
    {
        VideoReader rd; if (!rd.open(gpu, src)) { setErr("%s", rd.openErr.c_str()); return -1; } rd.state = 1; auto* cp = rd.st->codecpar; double sw = cp->width * rd.par, sh = cp->height; if (rd.rot % 180) std::swap(sw, sh); int h = std::min(H, (int)sh) & ~1, w = std::max(2, (int)std::lround(sw * h / sh)) & ~1; auto order = encoderOrder("h264", job.str("encoder", "auto"), gpu->vendor); if (attempt >= (int)order.size()) break; std::string n = order[attempt]; bool d3d = gpu->avdev && ((n == "h264_amf" && gpu->vendor == 0x1002) || (n == "h264_nvenc" && gpu->vendor == 0x10DE));
        J o; o.t = J::OBJ; auto num = [&](const char* k, double v) { J x; x.t = J::NUM; x.d = v; o.o.push_back({k, x}); }; num("q", 24); num("speed", 0); num("gop", 12); AVRational fr{(int)std::lround(1000.0 * TPS / rd.frameDur), 1000}, tb{1, 90000};
        AVCodecContext* e = openVideoEnc(n, w, h, fr, tb, o, false, true, gpu, d3d); if (!e) continue; AVFormatContext* f = nullptr; avformat_alloc_output_context2(&f, nullptr, "matroska", part.c_str()); AVStream* st = avformat_new_stream(f, nullptr); st->time_base = tb; avcodec_parameters_from_context(st->codecpar, e); AVPacket* pk = av_packet_alloc(); f->avoid_negative_ts = AVFMT_AVOID_NEG_TS_DISABLED; bool ok = avio_open(&f->pb, part.c_str(), AVIO_FLAG_WRITE) >= 0 && avformat_write_header(f, nullptr) >= 0; bool cancel = false; double total = f && rd.fmt->duration > 0 ? (double)rd.fmt->duration / AV_TIME_BASE : 1;
        FrameMaker fm{}; fm.gpu = gpu; fm.comp = &comp; fm.w = w; fm.h = h; fm.ten = false; fm.d3d = d3d; fm.enc = e; ok = ok && fm.init(); Clip c; c.opacity.v = 1; c.scale.v = 1; c.fit = 2; int64_t cnt = 0, lastPts = INT64_MIN; int r = 0;
        while (ok) { FrameP g = rd.nextFrame(); if (!g) break; int64_t p = av_rescale_q(g->pts, TB_TICK, tb); if (p <= lastPts) p = lastPts + 1; lastPts = p; auto t = comp.place(g, rd.rot, rd.par, c, 0, w, h, h, nullptr); if (!t) { ok = false; break; } AVFrame* a = fm.push(*t, p); if (a) { r = drain(e, a, f, st, pk, 0); av_frame_free(&a); if (r < 0) { ok = false; break; } } else if (d3d) { ok = false; break; } if (++cnt % 30 == 0 && cb && cb(std::min(1.0, sec(g->pts) / total), n.c_str(), user)) { cancel = true; break; } }
        while (ok && !cancel) { AVFrame* a = fm.pull(); if (!a) break; r = drain(e, a, f, st, pk, 0); av_frame_free(&a); if (r < 0) ok = false; } if (ok && !cancel) ok = cnt > 0 && drain(e, nullptr, f, st, pk, 0) >= 0 && av_write_trailer(f) >= 0;
        av_packet_free(&pk); avcodec_free_context(&e); avio_closep(&f->pb); avformat_free_context(f); if (cancel) { ret = 1; break; } if (ok) { ret = 0; gInfo = "{\"encoder\":\"" + n + "\",\"frames\":" + std::to_string(cnt) + "}"; }
    }
    if (ret != 0) { DeleteFileW(wide(part).c_str()); return ret; } return outDone(part, out) ? 0 : -1;
}
// ── 하드웨어 감지: 실제로 몇 장 인코딩하고, 그 결과를 제조사 디코더로 풀어 본다 ──
static bool tryEnc(const std::string& n, bool ten, std::vector<AVPacket*>* keep, AVCodecParameters* par)
{
    J o; o.t = J::OBJ; int w = 1280, h = 720; AVCodecContext* e = openVideoEnc(n, w, h, {30, 1}, {1, 30}, o, ten, keep != nullptr, nullptr, false); if (!e) return false; int got = 0; AVPacket* p = av_packet_alloc();
    auto rx = [&] { while (avcodec_receive_packet(e, p) >= 0) { got++; if (keep) keep->push_back(av_packet_clone(p)); av_packet_unref(p); } }; bool bad = false;
    for (int i = 0; i < 12 && !bad; i++) { AVFrame* f = av_frame_alloc(); f->format = e->pix_fmt; f->width = w; f->height = h; f->pts = i; av_frame_get_buffer(f, 0); int planes = av_pix_fmt_count_planes(e->pix_fmt); for (int k = 0; k < planes; k++) { int rows = k ? h / 2 : h; for (int y = 0; y < rows; y++) memset(f->data[k] + (size_t)y * f->linesize[k], ten && planes == 3 ? 1 : 64 + (y + i * 8) % 64, std::abs(f->linesize[k])); } int r = avcodec_send_frame(e, f); av_frame_free(&f); if (r < 0) bad = true; rx(); }
    if (!bad) { avcodec_send_frame(e, nullptr); rx(); } if (par) avcodec_parameters_from_context(par, e); av_packet_free(&p); avcodec_free_context(&e); return got > 0 && !bad;
}
static bool tryDec(const char* name, const std::vector<AVPacket*>& pk, const AVCodecParameters* par)
{
    const AVCodec* c = avcodec_find_decoder_by_name(name); if (!c || pk.empty()) return false; AVCodecContext* d = avcodec_alloc_context3(c); avcodec_parameters_to_context(d, par); d->pkt_timebase = {1, 30}; d->get_format = [](AVCodecContext*, const AVPixelFormat* f) { for (auto* p = f; *p != AV_PIX_FMT_NONE; p++) if (!(av_pix_fmt_desc_get(*p)->flags & AV_PIX_FMT_FLAG_HWACCEL)) return *p; return f[0]; };
    bool ok = false; if (avcodec_open2(d, c, nullptr) >= 0) { AVFrame* f = av_frame_alloc(); for (size_t i = 0; i <= pk.size() && !ok; i++) { avcodec_send_packet(d, i < pk.size() ? pk[i] : nullptr); while (avcodec_receive_frame(d, f) >= 0) { ok = f->width == 1280 && f->data[0]; av_frame_unref(f); } } av_frame_free(&f); } avcodec_free_context(&d); return ok;
}
std::string detectHw(const J&)
{
    std::string r = "{\"gpus\":" + gpuList() + ",\"enc\":{"; const char* codecs[] = {"h264", "hevc", "av1"}; const char* v[] = {"nvenc", "amf", "qsv"}; bool first = true; std::map<std::string, std::vector<AVPacket*>> streams; std::map<std::string, AVCodecParameters*> pars; std::mutex mu; std::map<std::string, bool> res; std::vector<std::thread> th;
    for (auto* x : v) for (auto* c : codecs) th.emplace_back([&, x, c] { { std::string n = std::string(c) + "_" + x; bool ok = tryEnc(n, false, nullptr, nullptr); bool t10 = ok && c[0] != 'h' ? tryEnc(n, true, nullptr, nullptr) : ok && !strcmp(c, "hevc") && tryEnc(n, true, nullptr, nullptr); std::lock_guard<std::mutex> l(mu); res[n] = ok; res[n + "_10"] = t10; } });
    for (auto& t : th) t.join(); for (auto& k : res) { r += (first ? "\"" : ",\"") + k.first + "\":" + (k.second ? "true" : "false"); first = false; } r += "},\"dec\":{"; first = true;
    std::map<std::string, bool> dr; th.clear();
    for (auto* c : codecs) th.emplace_back([&, c] { auto* p = avcodec_parameters_alloc(); std::vector<AVPacket*> k; bool ok = tryEnc(encoderOrder(c, "sw", 0).back(), false, &k, p); for (auto* s : {"cuvid", "amf", "qsv"}) { std::string n = std::string(c) + "_" + s; bool d = ok && tryDec(n.c_str(), k, p); std::lock_guard<std::mutex> l(mu); dr[n] = d; } for (auto*& q : k) av_packet_free(&q); avcodec_parameters_free(&p); });
    for (auto& t : th) t.join(); for (auto& k : dr) { r += (first ? "\"" : ",\"") + k.first + "\":" + (k.second ? "true" : "false"); first = false; }
    r += "},\"d3d11va\":{"; first = true; auto g = Gpu::create(gOpts.adapter, false); ComPtr<ID3D11VideoDevice> vd; if (g && !g->warp && SUCCEEDED(g->dev.As(&vd)))
    {
        struct { const char* n; GUID g; DXGI_FORMAT f; } P[] = {{"h264", {0x1b81be68, 0xa0c7, 0x11d3, {0xb9, 0x84, 0, 0xc0, 0x4f, 0x2e, 0x73, 0xc5}}, DXGI_FORMAT_NV12}, {"hevc", {0x5b11d51b, 0x2f4c, 0x4452, {0xbc, 0xc3, 0x09, 0xf2, 0xa1, 0x16, 0x0c, 0xc0}}, DXGI_FORMAT_NV12}, {"hevc_10", {0x107af0e0, 0xef1a, 0x4d19, {0xab, 0xa8, 0x67, 0xa1, 0x63, 0x07, 0x3d, 0x13}}, DXGI_FORMAT_P010}, {"vp9", {0x463707f8, 0xa1d0, 0x4585, {0x87, 0x6d, 0x83, 0xaa, 0x6d, 0x60, 0xb8, 0x9e}}, DXGI_FORMAT_NV12}, {"av1", {0xb8be4ccb, 0xcf53, 0x46ba, {0x8d, 0x59, 0xd6, 0xb8, 0xa6, 0xda, 0x5d, 0x2a}}, DXGI_FORMAT_NV12}};
        for (auto& p : P) { BOOL ok = FALSE; vd->CheckVideoDecoderFormat(&p.g, p.f, &ok); r += (first ? "\"" : ",\"") + std::string(p.n) + "\":" + (ok ? "true" : "false"); first = false; }
    }
    return r + "}}";
}
