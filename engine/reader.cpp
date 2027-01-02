// 영상 읽기: 하드웨어(D3D11VA · 제조사 디코더) 또는 소프트웨어 디코드 → GPU 텍스처. 프레임은 필요한 만큼만 갖고 있는다.
#include "en.h"
/// 규격(레벨)이 정한 참조 화면 수. FFmpeg 은 늘 16장을 잡는데, 4K 는 6장이면 되어 GPU 메모리가 절반으로 준다
static int dpbOf(const AVCodecContext* c)
{
    int64_t w = std::max(1, c->coded_width), h = std::max(1, c->coded_height);
    if (c->codec_id == AV_CODEC_ID_H264)
    {
        int l = c->level; int64_t m = l >= 60 ? 696320 : l >= 51 ? 184320 : l >= 50 ? 110400 : l >= 42 ? 34816 : l >= 40 ? 32768 : l >= 32 ? 20480 : 0; if (!m) return 16; return (int)std::min<int64_t>(16, std::max<int64_t>(m / ((w + 15) / 16 * ((h + 15) / 16)), c->refs));
    }
    if (c->codec_id == AV_CODEC_ID_HEVC)
    {
        int l = c->level; int64_t m = l >= 180 ? 35651584 : l >= 150 ? 8912896 : l >= 120 ? 2228224 : l >= 93 ? 983040 : 0, a = w * h; if (!m) return 16; return a <= m / 4 ? 16 : a <= m / 2 ? 12 : a <= m * 3 / 4 ? 8 : 6;
    }
    return 0;
}
static AVPixelFormat pickHw(AVCodecContext* c, const AVPixelFormat* f)
{
    for (auto* p = f; *p != AV_PIX_FMT_NONE; p++) if (*p == AV_PIX_FMT_D3D11)
    {
        auto* rd = (VideoReader*)c->opaque; int n = rd && !rd->fullPool ? dpbOf(c) : 0; av_buffer_unref(&c->hw_frames_ctx);
        if (n > 0) { AVBufferRef* r = nullptr; if (avcodec_get_hw_frames_parameters(c, c->hw_device_ctx, AV_PIX_FMT_D3D11, &r) >= 0) { auto* fc = (AVHWFramesContext*)r->data; int want = n + 5; if (fc->initial_pool_size > want) { fc->initial_pool_size = want; if (av_hwframe_ctx_init(r) >= 0) { c->hw_frames_ctx = r; r = nullptr; } } } av_buffer_unref(&r); }
        return *p;
    }
    for (auto* p = f; *p != AV_PIX_FMT_NONE; p++) { auto* d = av_pix_fmt_desc_get(*p); if (d && !(d->flags & AV_PIX_FMT_FLAG_HWACCEL)) return *p; } return f[0];
}
static AVPixelFormat pickSw(AVCodecContext*, const AVPixelFormat* f) { for (auto* p = f; *p != AV_PIX_FMT_NONE; p++) { auto* d = av_pix_fmt_desc_get(*p); if (d && !(d->flags & AV_PIX_FMT_FLAG_HWACCEL)) return *p; } return f[0]; }
VideoReader::~VideoReader() { closeDec(); av_packet_free(&pkt); av_frame_free(&frm); av_frame_free(&skipped); sws_freeContext(sws); if (fmt) { avformat_close_input(&fmt); gCnt.readers--; } }
void VideoReader::closeDec() { if (dec) avcodec_free_context(&dec); }
bool isImagePath(const std::string& p)
{
    size_t d = p.rfind('.'); if (d == std::string::npos) return false; std::string e = p.substr(d + 1); for (auto& c : e) c = (char)tolower(c);
    static const char* k[] = {"png", "jpg", "jpeg", "bmp", "webp", "tif", "tiff", "tga", "jfif"}; for (auto* x : k) if (e == x) return true; return false;
}
/// MPEG-TS · PS 는 색인이 없어 시각으로 어림해 찾는다: 키프레임이 아닌 자리에 떨어진다
bool seekGuess(const AVFormatContext* f) { return f->iformat && strstr(f->iformat->name, "mpeg"); }
/// 어림해 찾는 형식에서는 ts 이하의 키프레임이 실제로 나올 때까지 앞으로 물러난다. 없으면 파일의 맨 앞
int seekKey(AVFormatContext* f, int si, int64_t ts, bool sure)
{
    auto* st = f->streams[si]; if (!seekGuess(f) && sure)
    {
        // 색인은 푸는 때(dts)로 찾는다. 열린 묶음(HEVC)에서는 ts 보다 뒤에 보일 키프레임을 주기도 해, 그 앞의 프레임을 못 푼다 → 하나 더 앞 키프레임으로
        int64_t at = ts; AVPacket* p = av_packet_alloc(); int r = 0; for (int n = 0; n < 8; n++)
        {
            r = av_seek_frame(f, si, at, AVSEEK_FLAG_BACKWARD); if (r < 0) break; bool late = false; int64_t low = at; for (int i = 0; i < 2000 && av_read_frame(f, p) >= 0; i++) { bool mine = p->stream_index == si; if (mine) { late = p->pts != AV_NOPTS_VALUE && p->pts > ts && p->flags & AV_PKT_FLAG_KEY; low = std::min(at, p->dts != AV_NOPTS_VALUE ? p->dts : p->pts) - 1; } av_packet_unref(p); if (mine) break; }
            r = av_seek_frame(f, si, at, AVSEEK_FLAG_BACKWARD); if (!late) break; int i0 = av_index_search_timestamp(st, low, AVSEEK_FLAG_BACKWARD); if (i0 < 0 && avformat_index_get_entries_count(st) > 0) break; at = low;
        }
        av_packet_free(&p); if (r >= 0) return 1;
    }
    if (!seekGuess(f)) { int r = av_seek_frame(f, si, ts, AVSEEK_FLAG_BACKWARD); if (r < 0) r = avformat_seek_file(f, si, INT64_MIN, ts, INT64_MAX, 0); if (r < 0) r = av_seek_frame(f, -1, 0, AVSEEK_FLAG_BYTE); return r >= 0; }
    int64_t one = std::max<int64_t>(1, av_rescale_q(1, {1, 1}, st->time_base)), s0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale_q(f->start_time, {1, AV_TIME_BASE}, st->time_base); AVPacket* p = av_packet_alloc(); int ok = 0;
    for (int back : {0, 1, 3, 10, 30, 120, -1})
    {
        int64_t at = ts - back * one; bool head = back < 0 || at <= s0; auto go = [&] { return av_seek_frame(f, head ? -1 : si, head ? 0 : at, head ? AVSEEK_FLAG_BYTE : AVSEEK_FLAG_BACKWARD) >= 0; }; if (!go()) { if (head) break; continue; }
        bool key = false; while (!key && av_read_frame(f, p) >= 0) { bool past = false; if (p->stream_index == si) { int64_t t = p->pts != AV_NOPTS_VALUE ? p->pts : p->dts; past = t != AV_NOPTS_VALUE && t > ts + one; key = p->flags & AV_PKT_FLAG_KEY && (t == AV_NOPTS_VALUE || t <= ts); } av_packet_unref(p); if (past) break; }
        if (key || head) { ok = go() ? key ? 2 : 1 : 0; break; }
    }
    av_packet_free(&p); return ok;
}
bool VideoReader::ensure(GpuP g, const std::string& p) { std::lock_guard<std::mutex> l(mu); if (state == 0) state = open(g, p) ? 1 : 2; return state == 1; }
bool VideoReader::open(GpuP g, const std::string& p, bool forceSw)
{
    gpu = g; path = p; int r = avformat_open_input(&fmt, p.c_str(), nullptr, nullptr);
    if (r < 0) { openErr = averr(r); setErr("열 수 없음: %s (%s)", p.c_str(), openErr.c_str()); return false; }
    gCnt.readers++;
    if ((r = avformat_find_stream_info(fmt, nullptr)) < 0) { openErr = averr(r); return false; }
    for (unsigned i = 0; i < fmt->nb_streams; i++) if (fmt->streams[i]->codecpar->codec_type == AVMEDIA_TYPE_VIDEO && !(fmt->streams[i]->disposition & AV_DISPOSITION_ATTACHED_PIC)) { si = i; break; }
    if (si < 0) { openErr = "no video"; return false; }
    for (unsigned i = 0; i < fmt->nb_streams; i++) if ((int)i != si) fmt->streams[i]->discard = AVDISCARD_ALL;
    st = fmt->streams[si]; startT = fmt->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(fmt->start_time, TPS, AV_TIME_BASE);
    if (p.size() > 12 && p.compare(p.size() - 12, 12, ".enproxy.mkv") == 0) startT = 0;   // 프록시는 원본의 상대 시각을 그대로 담고 있다
    AVRational fr = av_guess_frame_rate(fmt, st, nullptr); frameDur = fr.num > 0 && fr.den > 0 ? av_rescale(TPS, fr.den, fr.num) : TPS / 30;
    auto* cp = st->codecpar; par = cp->sample_aspect_ratio.num > 0 && cp->sample_aspect_ratio.den > 0 ? av_q2d(cp->sample_aspect_ratio) : 1;
    for (int i = 0; i < cp->nb_coded_side_data; i++) if (cp->coded_side_data[i].type == AV_PKT_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)cp->coded_side_data[i].data); if (!std::isnan(a)) rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; }
    pkt = av_packet_alloc(); frm = av_frame_alloc(); if (seekGuess(fmt)) needKey = 600;   // 중간부터 녹화된 파일
    return openDec(forceSw || gOpts.decode == 1 || gpu->warp);
}
bool VideoReader::openDec(bool sw)
{
    closeDec(); auto* cp = st->codecpar; const AVCodec* c = nullptr; hw = false; hwName = "sw"; swOnly = sw;
    if (!sw && gOpts.decode >= 2)
    {
        const char* suf = gOpts.decode == 2 ? "cuvid" : gOpts.decode == 3 ? "qsv" : "amf"; std::string n = std::string(avcodec_get_name(cp->codec_id)) + "_" + suf;
        if ((c = avcodec_find_decoder_by_name(n.c_str())))
        {
            dec = avcodec_alloc_context3(c); avcodec_parameters_to_context(dec, cp); dec->pkt_timebase = st->time_base; dec->get_format = pickSw;
            if (avcodec_open2(dec, c, nullptr) >= 0) { hwName = suf; draining = false; return true; }
            logf("%s 사용 불가 → 자동", n.c_str()); avcodec_free_context(&dec);
        }
    }
    c = nullptr;
    if (!sw && gpu->avdev) { void* it = nullptr; const AVCodec* k; while ((k = av_codec_iterate(&it))) if (av_codec_is_decoder(k) && k->id == cp->codec_id && !(k->capabilities & AV_CODEC_CAP_HARDWARE)) { bool ok = false; for (int i = 0; auto* h = avcodec_get_hw_config(k, i); i++) if (h->device_type == AV_HWDEVICE_TYPE_D3D11VA && h->methods & AV_CODEC_HW_CONFIG_METHOD_HW_DEVICE_CTX) ok = true; if (ok) { c = k; break; } } }
    bool d3d = c != nullptr; if (!c) c = avcodec_find_decoder(cp->codec_id);
    if (!c) { openErr = std::string("decoder ") + avcodec_get_name(cp->codec_id); return false; }
    dec = avcodec_alloc_context3(c); avcodec_parameters_to_context(dec, cp); dec->pkt_timebase = st->time_base;
    dec->opaque = this; if (d3d) { dec->hw_device_ctx = av_buffer_ref(gpu->avdev); dec->get_format = pickHw; dec->thread_count = 1; dec->extra_hw_frames = 2; hw = true; hwName = "d3d11va"; }
    else { int n = gOpts.threads > 0 ? gOpts.threads : std::min(8, (int)std::thread::hardware_concurrency()); if ((int64_t)cp->width * cp->height > 2600 * 1500) n = std::min(n, 6); dec->thread_count = n; dec->get_format = pickSw; }
    int r = avcodec_open2(dec, c, nullptr); if (r < 0) { openErr = averr(r); if (d3d) return openDec(true); return false; }
    draining = false; return true;
}
static int cspOf(const AVFrame* f) { switch (f->colorspace) { case AVCOL_SPC_BT709: return 1; case AVCOL_SPC_BT2020_NCL: case AVCOL_SPC_BT2020_CL: return 2; case AVCOL_SPC_BT470BG: case AVCOL_SPC_SMPTE170M: case AVCOL_SPC_FCC: return 0; default: return f->height >= 720 || f->width >= 1280 ? 1 : 0; } }
FrameP VideoReader::upload(AVFrame* f)
{
    auto o = std::make_shared<GFrame>(); o->w = f->width; o->h = f->height; o->csp = cspOf(f); o->full = f->color_range == AVCOL_RANGE_JPEG; o->trc = f->color_trc == AVCOL_TRC_SMPTE2084 ? 1 : f->color_trc == AVCOL_TRC_ARIB_STD_B67 ? 2 : 0;
#ifndef __linux__
    if (f->format == AV_PIX_FMT_D3D11)
    {
        auto* t = (ID3D11Texture2D*)f->data[0]; UINT slice = (UINT)(intptr_t)f->data[1]; D3D11_TEXTURE2D_DESC d; t->GetDesc(&d);
        o->g = gpu->get(0, d.Format, d.Width, d.Height); if (!o->g) return nullptr;
        { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->CopySubresourceRegion(o->g->tex[0].Get(), 0, 0, 0, 0, t, slice, nullptr); }
        o->layout = 1; o->scale = d.Format == DXGI_FORMAT_P010 ? 65535.f / (1023 * 64) : 1; o->cw = o->chh = 2; gCnt.hwFrames++; return o;
    }
#endif
    auto* pd = av_pix_fmt_desc_get((AVPixelFormat)f->format); AVFrame* use = f; AVFrame* conv = nullptr;
    int bits = pd->comp[0].depth; bool yuv = !(pd->flags & (AV_PIX_FMT_FLAG_RGB | AV_PIX_FMT_FLAG_ALPHA | AV_PIX_FMT_FLAG_BE | AV_PIX_FMT_FLAG_PAL)) && pd->nb_components == 3 && pd->flags & AV_PIX_FMT_FLAG_PLANAR && (bits == 8 || pd->comp[0].step == 2);
    if (f->format == AV_PIX_FMT_YUVJ420P || f->format == AV_PIX_FMT_YUVJ422P || f->format == AV_PIX_FMT_YUVJ444P) o->full = true;
    if (!yuv)
    {
        bool rgb = pd->flags & (AV_PIX_FMT_FLAG_RGB | AV_PIX_FMT_FLAG_ALPHA | AV_PIX_FMT_FLAG_PAL); AVPixelFormat to = rgb ? AV_PIX_FMT_BGRA : bits > 8 ? AV_PIX_FMT_YUV444P10LE : AV_PIX_FMT_YUV444P;
        sws = sws_getCachedContext(sws, f->width, f->height, (AVPixelFormat)f->format, f->width, f->height, to, SWS_BILINEAR | SWS_ACCURATE_RND | SWS_FULL_CHR_H_INT, nullptr, nullptr, nullptr); if (!sws) return nullptr;
        if (rgb) sws_setColorspaceDetails(sws, sws_getCoefficients(o->csp == 1 ? SWS_CS_ITU709 : o->csp == 2 ? SWS_CS_BT2020 : SWS_CS_ITU601), o->full, sws_getCoefficients(SWS_CS_ITU709), 1, 0, 1 << 16, 1 << 16);
        conv = av_frame_alloc(); conv->format = to; conv->width = f->width; conv->height = f->height; av_frame_get_buffer(conv, 0); sws_scale(sws, f->data, f->linesize, 0, f->height, conv->data, conv->linesize); use = conv; pd = av_pix_fmt_desc_get(to); bits = pd->comp[0].depth;
        if (rgb) { FrameP r = loadRgba(*gpu, conv->data[0], conv->linesize[0], f->width, f->height, false); if (r) { r->trc = o->trc; r->csp = o->csp; } av_frame_free(&conv); return r; }
    }
    bool two = pd->comp[1].plane == pd->comp[2].plane; int F = bits > 8 ? DXGI_FORMAT_R16_UNORM : DXGI_FORMAT_R8_UNORM; o->cw = 1 << pd->log2_chroma_w; o->chh = 1 << pd->log2_chroma_h;
    o->g = gpu->get((two ? 4 : 2) | o->cw << 4 | o->chh << 8, F, use->width, use->height); if (!o->g) { av_frame_free(&conv); return nullptr; }
    o->layout = two ? 1 : 2; o->scale = bits > 8 ? 65535.f / (((1 << bits) - 1) << pd->comp[0].shift) : 1;
    { std::lock_guard<std::recursive_mutex> l(gpu->mu); int cw = AV_CEIL_RSHIFT(use->width, pd->log2_chroma_w), ch = AV_CEIL_RSHIFT(use->height, pd->log2_chroma_h), b = bits > 8 ? 2 : 1;
      for (int i = 0; i < (two ? 2 : 3); i++) { D3D11_BOX bx{0, 0, 0, (UINT)(i ? cw : use->width), (UINT)(i ? ch : use->height), 1}; gpu->ctx->UpdateSubresource(o->g->tex[i].Get(), 0, &bx, use->data[i], use->linesize[i], 0); } (void)b; }
    av_frame_free(&conv); return o;
}
/// 다음 프레임. want 보다 한참 앞의 프레임은 GPU 로 올리지 않고 넘긴다 (마지막에 넘긴 것은 skipped 에)
FrameP VideoReader::decode(tick want)
{
    int errs = 0;
    for (;;)
    {
        int r = avcodec_receive_frame(dec, frm);
        if (r == 0)
        {
            if (hw && !gotAny && frm->format != AV_PIX_FMT_D3D11) { logf("%s: 하드웨어 디코드 미지원 형식 → 소프트웨어", path.c_str()); av_frame_unref(frm); if (!openDec(true)) return nullptr; av_seek_frame(fmt, si, st->start_time == AV_NOPTS_VALUE ? 0 : st->start_time, AVSEEK_FLAG_BACKWARD); return want > TPS / 2 && seek(want) ? decode(want) : decode(want); }
            gotAny = true; gCnt.decoded++;
            int64_t ts = frm->best_effort_timestamp; tick p = ts == AV_NOPTS_VALUE ? genPts : av_rescale_q(ts, st->time_base, TB_TICK) - startT; tick d = frm->duration > 0 ? av_rescale_q(frm->duration, st->time_base, TB_TICK) : frameDur; if (d <= 0 || d > TPS * 10) d = frameDur; genPts = p + d;
            if (p + d + TPS / 1000 < want) { if (!skipped) skipped = av_frame_alloc(); av_frame_unref(skipped); av_frame_move_ref(skipped, frm); skipped->opaque = nullptr; skipped->pts = p; skipped->duration = d; if (int us = paceUs) std::this_thread::sleep_for(std::chrono::microseconds(us)); if (lim && lim->cut()) { part = true; return nullptr; } continue; }
            FrameP o = upload(frm); av_frame_unref(frm); if (!o) return nullptr; o->pts = p; o->dur = d; return o;
        }
        if (r == AVERROR_EOF) { eof = true; return nullptr; }
        if (r == AVERROR(ENOMEM) && hw && !fullPool) { logf("%s: 화면 버퍼를 늘려 다시 연다", path.c_str()); fullPool = true; if (!openDec(false) || !seek(std::max<tick>(want, 0))) return nullptr; continue; }
        if (r != AVERROR(EAGAIN)) { logf("decode: %s", averr(r).c_str()); if (hw && !gotAny) { if (!openDec(true)) return nullptr; if (!seek(std::max<tick>(want, 0))) return nullptr; continue; } if (r != AVERROR_INVALIDDATA || ++errs > 400) { eof = true; return nullptr; } }   // 깨진 조각 하나 때문에 화면이 거기서 멈추지 않게
        for (;;)
        {
            r = av_read_frame(fmt, pkt);
            if (r < 0) { if (r != AVERROR_EOF) logf("read: %s", averr(r).c_str()); if (draining) { eof = true; return nullptr; } avcodec_send_packet(dec, nullptr); draining = true; break; }
            if (pkt->stream_index != si) { av_packet_unref(pkt); continue; }
            if (needKey > 0) { if (!(pkt->flags & AV_PKT_FLAG_KEY)) { needKey--; av_packet_unref(pkt); continue; } needKey = 0; }   // 키프레임 앞의 조각을 넣으면 하드웨어 디코더가 실패로 본다
            int64_t ts = pkt->pts != AV_NOPTS_VALUE ? pkt->pts : pkt->dts; bool far_ = ts != AV_NOPTS_VALUE && av_rescale_q(ts, st->time_base, TB_TICK) - startT + 3 * frameDur < want;
            dec->skip_frame = far_ ? AVDISCARD_NONREF : AVDISCARD_DEFAULT;
            r = avcodec_send_packet(dec, pkt); if (r == AVERROR(ENOMEM) && hw && !fullPool) { av_packet_unref(pkt); logf("%s: 화면 버퍼를 늘려 다시 연다", path.c_str()); fullPool = true; if (!openDec(false) || !seek(std::max<tick>(want, 0))) return nullptr; continue; } if (r < 0) logf("send: %s", averr(r).c_str()); av_packet_unref(pkt);
            if (r < 0 && r != AVERROR(EAGAIN) && hw && !gotAny) { logf("%s: 하드웨어 디코드 실패(%s) → 소프트웨어", path.c_str(), averr(r).c_str()); if (!openDec(true) || !seek(std::max<tick>(want, 0))) return nullptr; }
            break;
        }
    }
}
/// t 를 보여 주려면 앞 키프레임부터 몇 장을 풀어야 하나 (색인이 없으면 넉넉히)
int64_t VideoReader::framesTo(tick t)
{
    int64_t ts = av_rescale_q(t + startT, TB_TICK, st->time_base); int i = av_index_search_timestamp(st, ts, AVSEEK_FLAG_BACKWARD); const AVIndexEntry* e = i >= 0 ? avformat_index_get_entry(st, i) : nullptr; return e ? std::max<int64_t>(1, (t + startT - av_rescale_q(e->timestamp, st->time_base, TB_TICK)) / std::max<tick>(1, frameDur) + 4) : 120;
}
bool VideoReader::seek(tick t)
{
    gCnt.seeks++; int64_t ts = av_rescale_q(std::max<tick>(0, t) + startT, TB_TICK, st->time_base);
    int k = seekKey(fmt, si, ts, false); needKey = k == 2 && seekGuess(fmt) ? 3000 : 0;
    avcodec_flush_buffers(dec); draining = eof = false; cur = next = nullptr; hist.clear(); histBytes = 0; if (skipped) av_frame_unref(skipped); genPts = 0; return k > 0;
}
void VideoReader::keep(FrameP f, bool back)
{
    if (!hist.empty() && f->pts > hist.back()->pts + std::max(hist.back()->dur, frameDur) * 8 / 5) { hist.clear(); histBytes = 0; }   // 건너뛴 자리가 있으면 이어진 기록이 아니다
    hist.push_back(f); histBytes += f->g->bytes; size_t cap = back ? gOpts.frameCache : std::min<size_t>(gOpts.frameCache, f->g->bytes * 4);
    while (hist.size() > 1 && histBytes > cap) { histBytes -= hist.front()->g->bytes; hist.pop_front(); }
}
/// 오래 풀지 않고 t 의 그림을 줄 수 있나 (다른 스레드가 쓰는 중이면 아니라고 한다)
bool VideoReader::has(tick t)
{
    std::unique_lock<std::mutex> l(mu, std::try_to_lock); if (!l || state != 1 || !dec || !cur) return false; const tick eps = TPS / 1000; if (!hist.empty() && t + eps >= hist.front()->pts && t <= cur->pts) return true; if (t + eps < cur->pts) return false; return eof || t <= cur->pts + 8 * frameDur || (next && t < next->pts);
}
/// [a, b) 의 그림을 차례로 (훑기 파일 만들기). 이어지는 구간이면 다시 찾지 않는다
bool VideoReader::scan(tick a, tick b, const std::function<int(FrameP)>& fn)
{
    std::lock_guard<std::mutex> l(mu); if (!dec) return false; FrameP f; if (scanEnd == a && next) f = next; else if (!seek(a)) return false; next = nullptr; scanEnd = -1;
    for (;;) { if (!f) f = decode(a); if (!f) return true; if (f->pts >= b) { next = f; scanEnd = b; return true; } if (fn(f)) return false; f = nullptr; }
}
FrameP VideoReader::at(tick t, bool back, const Lim* lm)
{
    std::lock_guard<std::mutex> l(mu); lim = lm; part = false; struct Off { const Lim*& p; ~Off() { p = nullptr; } } off{lim}; if (state == 2 || !dec) return nullptr; if (t < 0) t = 0; const tick eps = TPS / 1000;
    if (!hist.empty() && t + eps < hist.back()->pts) for (auto it = hist.rbegin(); it != hist.rend(); ++it) if ((*it)->pts <= t + eps) return *it;
    bool sk = !cur && !eof && t > 2 * frameDur; if (cur && t + eps < cur->pts) sk = true;
    if (cur && !eof && t > cur->pts + TPS / 4)   // 멀리 앞으로: 그 사이에 키프레임이 있으면 건너뛰는 편이 빠르다
    {
        int64_t ts = av_rescale_q(t + startT, TB_TICK, st->time_base); int i = av_index_search_timestamp(st, ts, AVSEEK_FLAG_BACKWARD); const AVIndexEntry* e = i >= 0 ? avformat_index_get_entry(st, i) : nullptr;
        if (e) sk = av_rescale_q(e->timestamp, st->time_base, TB_TICK) - startT > cur->pts + 4 * frameDur; else sk = t > cur->pts + 3 * TPS;
    }
    size_t fb = cur ? cur->g->bytes : (size_t)st->codecpar->width * st->codecpar->height * 3 / 2; int win = back ? (int)std::max<size_t>(4, std::min<size_t>(48, gOpts.frameCache / std::max<size_t>(1, fb))) : 0;
    tick want = t - win * frameDur;
    if (sk || (!cur && !next))
    {
        static const tick backoff[] = {0, TPS / 5, TPS, 4 * TPS, 15 * TPS};
        for (int a = 0; a < 5; a++)
        {
            if (sk || a) seek(want - backoff[a]);
            next = decode(want); if (part && lim && lim->drop) return nullptr;
            if (!next && skipped && skipped->buf[0]) { tick p = skipped->pts, d = skipped->duration; next = upload(skipped); if (next) { next->pts = p; next->dur = d; } av_frame_unref(skipped); }
            if (!next) { if (a < 4 && t > 0) { sk = true; continue; } return nullptr; }
            if (next->pts <= want + eps || want <= 0) break;
            if (skipped && skipped->buf[0]) { FrameP f = next; tick p = skipped->pts, d = skipped->duration; FrameP s = upload(skipped); av_frame_unref(skipped); if (s) { s->pts = p; s->dur = d; cur = s; keep(s, back); next = f; } break; }
            if (want - backoff[a] <= 0) break;   // 파일의 첫 프레임이 이미 늦게 시작
            sk = true;
        }
        if (!cur) { cur = next; keep(cur, back); next = nullptr; }
    }
    // 다음 프레임이 t 이하인 동안 앞으로
    for (;;)
    {
        if (!next && !eof && !part) { if (lim && lim->cut()) { part = true; break; } next = decode(back ? want : t); if (part && lim && lim->drop) return cur; }
        if (!next && skipped && skipped->buf[0]) { tick p = skipped->pts, d = skipped->duration; if (!cur || p > cur->pts) { FrameP s = upload(skipped); if (s) { s->pts = p; s->dur = d; cur = s; keep(s, back); } } av_frame_unref(skipped); }
        if (!next) break;
        if (next->pts > t + eps)
        {
            if (skipped && skipped->buf[0]) { tick p = skipped->pts, d = skipped->duration; if (p > cur->pts) { FrameP s = upload(skipped); if (s) { s->pts = p; s->dur = d; cur = s; keep(s, back); } } av_frame_unref(skipped); }
            break;
        }
        if (skipped) av_frame_unref(skipped);
        cur = next; keep(cur, back); next = nullptr;
    }
    if (part && cur && cur->pts + std::max(cur->dur, frameDur) > t) part = false;   // 시간은 다 되었지만 이미 그 그림
    if (back) for (auto it = hist.rbegin(); it != hist.rend(); ++it) if ((*it)->pts <= t + eps) return *it;
    return cur;
}
std::shared_ptr<VideoReader> ReaderPool::peek(int64_t clip, const std::string& path) { std::lock_guard<std::mutex> l(mu); for (auto& i : items) if (i.first == clip && i.second->path == path) { i.second->used = clock; return i.second; } return nullptr; }
std::shared_ptr<VideoReader> ReaderPool::get(int64_t clip, const std::string& path, tick want)
{
    std::list<std::shared_ptr<VideoReader>> dead; std::shared_ptr<VideoReader> r;
    {
        std::lock_guard<std::mutex> l(mu); auto b = bad.find(path); if (b != bad.end()) return nullptr;
        for (auto it = items.begin(); it != items.end(); ++it) if (it->first == clip && it->second->path == path) { r = it->second; items.splice(items.begin(), items, it); break; }
        if (!r) for (auto it = items.begin(); it != items.end(); ++it)
        {
            auto& v = it->second; if (v->path != path || v->used >= clock || v->state != 1) continue;   // 같은 파일을 이어서 읽던 리더를 물려받는다 (나눈 클립 사이에서 다시 찾지 않도록)
            std::unique_lock<std::mutex> tl(v->mu, std::try_to_lock); if (!tl) continue; tick p = v->pos();
            if (want >= p - TPS / 100 && want < p + TPS / 2) { it->first = clip; r = v; items.splice(items.begin(), items, it); break; }
        }
        if (!r)   // 이어지지 않아도 쉬고 있는 같은 파일의 리더가 있으면 물려받는다 (긴 파일을 다시 여는 시간 · 메모리를 아낀다)
        {
            auto best = items.end(); for (auto it = items.begin(); it != items.end(); ++it) { auto& v = it->second; if (v->path == path && v->used < clock && v->state == 1 && (best == items.end() || v->used < best->second->used)) best = it; }
            if (best != items.end()) { best->first = clip; r = best->second; items.splice(items.begin(), items, best); }
        }
        if (!r) { r = std::make_shared<VideoReader>(); r->path = path; items.emplace_front(clip, r); }
        r->used = clock;
        for (auto it = items.end(); items.size() > 2 && it != items.begin(); ) { --it; if (it->second->used + 90 < clock && it->second != r) { dead.push_back(it->second); it = items.erase(it); } }   // 한참 안 쓴 것은 놓아 준다
        for (auto it = items.end(); (int)items.size() > cap && it != items.begin(); ) { --it; if (it->second->used < clock && it->second != r) { dead.push_back(it->second); it = items.erase(it); } }
    }
    dead.clear();
    if (!r->ensure(gpu, path)) { std::lock_guard<std::mutex> l(mu); bad[path] = 1; items.remove_if([&](auto& x) { return x.second == r; }); return nullptr; }
    return r;
}
void ReaderPool::clear() { std::list<std::pair<int64_t, std::shared_ptr<VideoReader>>> d; { std::lock_guard<std::mutex> l(mu); d.swap(items); bad.clear(); } }
void ReaderPool::drop(const std::string& p) { std::list<std::shared_ptr<VideoReader>> d; std::lock_guard<std::mutex> l(mu); for (auto it = items.begin(); it != items.end();) if (it->second->path == p) { d.push_back(it->second); it = items.erase(it); } else ++it; bad.erase(p); }
FrameP loadRgba(Gpu& gpu, const uint8_t* p, int stride, int w, int h, bool premul)
{
    auto o = std::make_shared<GFrame>(); o->g = gpu.get(0, DXGI_FORMAT_B8G8R8A8_UNORM, w, h); if (!o->g) return nullptr; o->layout = 3; o->w = w; o->h = h; o->premul = premul;
    std::lock_guard<std::recursive_mutex> l(gpu.mu); gpu.ctx->UpdateSubresource(o->g->tex[0].Get(), 0, nullptr, p, stride, 0); return o;
}
FrameP loadImage(Gpu& gpu, const std::string& path, int maxDim)
{
    AVFormatContext* f = nullptr; AVCodecContext* d = nullptr; AVPacket* pk = av_packet_alloc(); AVFrame* fr = av_frame_alloc(); FrameP out; SwsContext* s = nullptr;
    do
    {
        int r = avformat_open_input(&f, path.c_str(), nullptr, nullptr); if (r < 0) { setErr("사진을 열 수 없음: %s", averr(r).c_str()); break; } avformat_find_stream_info(f, nullptr);
        int i = av_find_best_stream(f, AVMEDIA_TYPE_VIDEO, -1, -1, nullptr, 0); if (i < 0) break; const AVCodec* c = avcodec_find_decoder(f->streams[i]->codecpar->codec_id); if (!c) break;
        d = avcodec_alloc_context3(c); avcodec_parameters_to_context(d, f->streams[i]->codecpar); d->thread_count = 1; if (avcodec_open2(d, c, nullptr) < 0) break;
        bool got = false; while (!got) { r = av_read_frame(f, pk); if (r >= 0 && pk->stream_index != i) { av_packet_unref(pk); continue; } avcodec_send_packet(d, r < 0 ? nullptr : pk); av_packet_unref(pk); int q = avcodec_receive_frame(d, fr); if (q == 0) got = true; else if (r < 0) break; }
        if (!got) { setErr("사진을 읽을 수 없음"); break; }
        int w = fr->width, h = fr->height; double k = std::min(1.0, (double)maxDim / std::max(w, h)); int W = std::max(1, (int)std::lround(w * k)), H = std::max(1, (int)std::lround(h * k));
        s = sws_getContext(w, h, (AVPixelFormat)fr->format, W, H, AV_PIX_FMT_BGRA, k < 1 ? SWS_AREA : SWS_BICUBIC | SWS_ACCURATE_RND | SWS_FULL_CHR_H_INT, nullptr, nullptr, nullptr); if (!s) break;
        bool full = fr->color_range == AVCOL_RANGE_JPEG || fr->format == AV_PIX_FMT_YUVJ420P || fr->format == AV_PIX_FMT_YUVJ422P || fr->format == AV_PIX_FMT_YUVJ444P; sws_setColorspaceDetails(s, sws_getCoefficients(fr->colorspace == AVCOL_SPC_BT709 ? SWS_CS_ITU709 : SWS_CS_ITU601), full, sws_getCoefficients(SWS_CS_ITU709), 1, 0, 1 << 16, 1 << 16);
        std::vector<uint8_t> buf((size_t)W * H * 4 + 64); uint8_t* dp[4] = {buf.data()}; int ls[4] = {W * 4}; sws_scale(s, fr->data, fr->linesize, 0, h, dp, ls);
        // EXIF 회전
        int rot = 0; for (int q = 0; q < fr->nb_side_data; q++) if (fr->side_data[q]->type == AV_FRAME_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)fr->side_data[q]->data); if (!std::isnan(a)) rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; }
        if (rot) { std::vector<uint8_t> o2((size_t)W * H * 4); int nw = rot == 180 ? W : H, nh = rot == 180 ? H : W; auto* a = (uint32_t*)buf.data(); auto* b = (uint32_t*)o2.data(); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int X = rot == 90 ? H - 1 - y : rot == 180 ? W - 1 - x : y, Y = rot == 90 ? x : rot == 180 ? H - 1 - y : W - 1 - x; b[(size_t)Y * nw + X] = a[(size_t)y * W + x]; } out = loadRgba(gpu, o2.data(), nw * 4, nw, nh, false); }
        else out = loadRgba(gpu, buf.data(), W * 4, W, H, false);
    } while (false);
    sws_freeContext(s); avcodec_free_context(&d); if (f) avformat_close_input(&f); av_packet_free(&pk); av_frame_free(&fr); return out;
}
